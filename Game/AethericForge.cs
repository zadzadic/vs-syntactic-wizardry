using SyntacticWizardry.Core;
using System.Text.Json;
using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace SyntacticWizardry.Game;

public sealed class BlockAethericForge : Block
{
    // Server-side synchronous swaps and teardown must not recursively remove
    // other parts of the same machine.
    [ThreadStatic] private static int internalChange;
    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        PlacedPriorityInteract=true;
    }
    internal string Part => Code.Path.Split('-')[1];
    internal string Facing => Code.Path.Split('-')[2];
    internal bool Single => Part == "cauldron" || Part == "lit";
    private int Index => Part == "left" ? 0 : Part == "right" ? 2 : 1;
    private static BlockFacing Right(string facing) => facing switch
    {
        "north" => BlockFacing.EAST, "east" => BlockFacing.SOUTH,
        "south" => BlockFacing.WEST, _ => BlockFacing.NORTH
    };

    internal static BlockPos At(BlockPos root, string facing, int index)
    {
        var p = root.Copy();
        for (int i = 0; i < index; i++) p = p.AddCopy(Right(facing));
        return p;
    }

    private BlockPos Root(BlockPos pos)
    {
        if (Single) return pos.Copy();
        var p = pos.Copy();
        for (int i = 0; i < Index; i++) p = p.AddCopy(Right(Facing).Opposite);
        return p;
    }

    private static BlockAethericForge? Find(IWorldAccessor world, string part, string facing) =>
        world.GetBlock(new AssetLocation("syntacticwizardry", $"aethericforge-{part}-{facing}")) as BlockAethericForge;

    private static bool Matches(Block block, string facing, int index) =>
        block is BlockAethericForge forge && forge.Facing == facing && forge.Index == index;

    internal static bool Complete(IWorldAccessor world, BlockPos root, string facing)
    {
        for (int i = 0; i < 3; i++)
            if (!Matches(world.BlockAccessor.GetBlock(At(root,facing,i)),facing,i)) return false;
        return true;
    }

    internal static void SetSpiral(IWorldAccessor world, BlockPos root, string facing, bool active)
    {
        if (world.Side != EnumAppSide.Server || !Complete(world, root, facing)) return;
        var pos = At(root, facing, 1);
        var target = Find(world, active ? "active" : "middle", facing);
        if (target == null || world.BlockAccessor.GetBlock(pos).Id == target.Id) return;
        internalChange++;
        try { world.BlockAccessor.SetBlock(target.Id, pos); }
        finally { internalChange--; }
    }

    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
    {
        if (Single) return base.TryPlaceBlock(world,byPlayer,itemstack,blockSel,ref failureCode);
        string facing = SuggestedHVOrientation(byPlayer,blockSel)[0].Opposite.Code;
        string[] names = { "left", "middle", "right" };
        var parts = names.Select(n => Find(world,n,facing)).ToArray();
        if (parts.Any(b => b == null)) { failureCode = "notplaceable"; return false; }
        var selections = Enumerable.Range(0,3).Select(i => new BlockSelection {
            Position = At(blockSel.Position,facing,i), Face = BlockFacing.UP
        }).ToArray();
        for (int i=0;i<3;i++)
        {
            if (!world.Claims.TryAccess(byPlayer,selections[i].Position,EnumBlockAccessFlags.BuildOrBreak)
                || !parts[i]!.CanPlaceBlock(world,byPlayer,selections[i],ref failureCode)) return false;
        }
        // Validate the entire footprint before the first block is placed.
        for(int i=0;i<3;i++) parts[i]!.DoPlaceBlock(world,byPlayer,selections[i],itemstack);
        return true;
    }

    public override void OnBlockRemoved(IWorldAccessor world, BlockPos pos)
    {
        if (!Single && world.Side == EnumAppSide.Server && internalChange == 0)
        {
            var root = Root(pos);
            internalChange++;
            try
            {
                for (int i=0;i<3;i++)
                {
                    if (i==Index) continue;
                    var other = At(root,Facing,i);
                    if(Matches(world.BlockAccessor.GetBlock(other),Facing,i)) world.BlockAccessor.SetBlock(0,other);
                }
            }
            finally { internalChange--; }
        }
        base.OnBlockRemoved(world,pos);
    }

    public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos) =>
        new ItemStack(Find(world,"cauldron","north")!);

    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier=1f) =>
        new[] { OnPickBlock(world,pos) };

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (world.Side != EnumAppSide.Server) return true;
        var root=Root(blockSel.Position);
        if ((!Single && !Complete(world,root,Facing)) || world.BlockAccessor.GetBlockEntity(root) is not AethericForge forge)
            return true;
        // Interactions affect the common controller; protect all three positions.
        for(int i=0;i<(Single?1:3);i++)
            if(!world.Claims.TryAccess(byPlayer,At(root,Facing,i),EnumBlockAccessFlags.Use)) return true;

        if (Single) forge.Interact(byPlayer);
        else if (Part=="left") forge.Interact(byPlayer);
        else if (Part=="right") forge.TakeOutput(byPlayer);
        else if (byPlayer is IServerPlayer player)
            player.SendMessage(0,forge.InteractionInfo,EnumChatType.Notification);
        return true;
    }

    public override string GetPlacedBlockInfo(IWorldAccessor world, BlockPos pos, IPlayer forPlayer)
    {
        if(world.BlockAccessor.GetBlockEntity(Root(pos)) is not AethericForge forge)
            return base.GetPlacedBlockInfo(world,pos,forPlayer);
        if (Single) return forge.InteractionInfo;
        return Part switch {
            "left" => forge.InputInfo + "\nShift-right-click to insert; right-click to inspect.",
            "right" => forge.OutputInfo,
            _ => forge.IsActive ? "Active — awaiting Magic Schema" : "Inactive — feed the chute"
        };
    }
}

// One controller owns all stored ingredients and the single output slot.
public sealed class AethericForge : BlockEntity
{
    private ItemStack? rusty, temporal, output, schema;
    private int ingredientIndex, ingredientPaid;
    private bool activationLocked;
    private MaterialRequirement[] requirements=Array.Empty<MaterialRequirement>();
    internal string NextIngredient => ingredientIndex>=requirements.Length ? "All ingredients supplied." : $"Required: {requirements[ingredientIndex].Quantity-ingredientPaid} × {requirements[ingredientIndex].Name}";
    internal string InteractionInfo => output!=null ? "Spell ready. Right-click with an empty hand to collect." : schema!=null ? NextIngredient : IsActive ? "Shift-right-click with a Magic Schema." : "Shift-right-click with a rusty or temporal gear to activate.";
    private bool spiralStarted;
    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if(api.Side==EnumAppSide.Client && Block is BlockAethericForge b && b.Single) RegisterGameTickListener(UpdateSpiral,100);
        if(api.Side==EnumAppSide.Server)RegisterGameTickListener(AbsorbDropped,100);
    }
    private void UpdateSpiral(float dt)
    {
        var block=Api.World.BlockAccessor.GetBlock(Pos) as BlockAethericForge;
        var animator=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>()?.animUtil;
        if(animator==null || block==null) return;
        bool active=block.Part=="lit";
        if(active==spiralStarted) return;
        if(active) {
            animator.InitializeAnimator(block.Code.ToString(),null,null,new Vec3f(0,0,0));
            animator.StartAnimation(new AnimationMetaData{Animation="forgespiral",Code="forgespiral",AnimationSpeed=1});
        } else animator.StopAnimation("forgespiral");
        spiralStarted=active;
    }
    internal bool IsActive => (rusty?.StackSize??0)+(temporal?.StackSize??0)>0;
    internal string InputInfo => $"Rusty gears: {rusty?.StackSize??0}\nTemporal gears: {temporal?.StackSize??0}";
    internal string OutputInfo => output == null ? "Output: empty (1 slot)" : "Output: "+output.GetName();

    private void StateChanged()
    {
        MarkDirty();
        if(Block is BlockAethericForge block && Api?.Side==EnumAppSide.Server)
            {
            if (block.Single)
            {
                var target=Api.World.GetBlock(new AssetLocation("syntacticwizardry", IsActive ? "aethericforge-lit-north" : "aethericforge-cauldron-north"));
                if(target!=null && target.Id!=block.Id) Api.World.BlockAccessor.ExchangeBlock(target.Id,Pos);
                MarkDirty(true);
            }
            else BlockAethericForge.SetSpiral(Api.World,Pos,block.Facing,IsActive);
        }
    }

    internal void Interact(IPlayer player){
        if(Api?.Side!=EnumAppSide.Server)return;
        if(player.Entity.Controls.Sneak && !player.InventoryManager.ActiveHotbarSlot.Empty){Feed(player);return;}
        if(output!=null && player.InventoryManager.ActiveHotbarSlot.Empty){TakeOutput(player);return;}
        if(player.Entity.Controls.Sneak && !activationLocked && schema==null && output==null){Feed(player);return;}
        if(player is IServerPlayer sp)sp.SendMessage(0,InteractionInfo,EnumChatType.Notification);
    }
    private int AcceptedCount(ItemStack stack){
        if(schema==null || output!=null || ingredientIndex>=requirements.Length)return 0;
        var req=requirements[ingredientIndex];
        return req.Codes.Contains(stack.Collectible.Code.ToString(),StringComparer.Ordinal)?Math.Min(stack.StackSize,req.Quantity-ingredientPaid):0;
    }
    private void CreditIngredient(int count){
        if(count<=0)return;
        ingredientPaid+=count;
        if(ingredientPaid>=requirements[ingredientIndex].Quantity){ingredientIndex++;ingredientPaid=0;}
        if(ingredientIndex>=requirements.Length)FinishSpell();
        MarkDirty(true);
    }
    private void AbsorbDropped(float dt){
        if(schema==null || output!=null || Block is not BlockAethericForge b || !b.Single)return;
        var center=Pos.ToVec3d().Add(.5,.48,.5);
        foreach(var entity in Api.World.GetEntitiesAround(center,1f,1f,e=>e is EntityItem)){
            if(entity is not EntityItem item || !item.Alive || item.Pos.Dimension!=Pos.dimension || item.Itemstack==null)continue;
            var p=item.Pos;
            if(p.X<Pos.X || p.X>=Pos.X+1 || p.Z<Pos.Z || p.Z>=Pos.Z+1 || p.Y<Pos.Y+.40 || p.Y>Pos.Y+.65)continue;
            int count=AcceptedCount(item.Itemstack);
            if(count<=0)continue;
            item.Itemstack.StackSize-=count;
            if(item.Itemstack.StackSize<=0)item.Die();
            else item.WatchedAttributes.MarkPathDirty("itemstack");
            CreditIngredient(count);
        }
    }
    internal void Feed(IPlayer player)
    {
        if(Api?.Side!=EnumAppSide.Server) return;
        var slot=player.InventoryManager.ActiveHotbarSlot;
        void Tell(string message){if(player is IServerPlayer sp)sp.SendMessage(0,message,EnumChatType.Notification);}
        if(output!=null){if(slot.Empty)TakeOutput(player);else Tell(InteractionInfo);return;}
        if(schema!=null){
            if(!slot.Empty){
                int count=AcceptedCount(slot.Itemstack!);
                if(count>0){var taken=slot.TakeOut(count);if(taken!=null){slot.MarkDirty();CreditIngredient(taken.StackSize);}}
            }
            if(ingredientIndex>=requirements.Length)FinishSpell();
            Tell(InteractionInfo);return;
        }
        if(!slot.Empty && slot.Itemstack!.Collectible.Code.ToString()=="syntacticwizardry:magicschema"){
            if(!IsActive){Tell("Activate the forge with a gear first.");return;}
            try{
                var spell=WizardryMod.Engine.Decode(slot.Itemstack.Attributes.GetString("syntacticwizardryspell",""));
                var bill=SpellMaterials.Calculate(WizardryMod.Registry,spell);
                schema=slot.TakeOut(1);
                if(schema==null)return;
                requirements=bill;ingredientIndex=ingredientPaid=0;activationLocked=true;
                slot.MarkDirty();MarkDirty(true);if(requirements.Length==0)FinishSpell();Tell(InteractionInfo);
            }catch(Exception e) when(e is FormatException or JsonException){Tell("Invalid Magic Schema.");}
            return;
        }
        if(slot.Empty)
        {
            if(activationLocked){Tell(InteractionInfo);return;}
            // Recover a gear when no spell recipe exists yet; no resource loss.
            if(rusty!=null) ReturnOne(ref rusty,player);
            else if(temporal!=null) ReturnOne(ref temporal,player);
            return;
        }
        string code=slot.Itemstack!.Collectible.Code.ToString();
        if(code=="game:gear-rusty") Insert(ref rusty,slot);
        else if(code=="game:gear-temporal") Insert(ref temporal,slot);
        else if(player is IServerPlayer serverPlayer)
            serverPlayer.SendMessage(0,"The forge currently accepts rusty and temporal gears.",EnumChatType.Notification);
    }

    private void FinishSpell(){
        if(schema==null || ingredientIndex<requirements.Length || output!=null)return;
        var item=Api.World.GetItem(new AssetLocation("syntacticwizardry:writtenspell"));if(item==null)return;
        var finished=new ItemStack(item);finished.Attributes.SetString("syntacticwizardryspell",schema.Attributes.GetString("syntacticwizardryspell",""));
        if(!TryDepositFinishedSpell(finished))return;
        schema=null;requirements=Array.Empty<MaterialRequirement>();ingredientIndex=ingredientPaid=0;
        // Consume one activation gear only after the output has been deposited.
        if(rusty?.StackSize>0)rusty.StackSize--;else if(temporal?.StackSize>0)temporal.StackSize--;
        // Return surplus gears from older saves without keeping the forge lit.
        foreach(var surplus in new[]{rusty,temporal})if(surplus?.StackSize>0)Api.World.SpawnItemEntity(surplus.Clone(),Pos.ToVec3d().Add(.5,1,.5));
        rusty=temporal=null;activationLocked=false;StateChanged();MarkDirty(true);
    }
    private void Insert(ref ItemStack? stored,ItemSlot source)
    {
        if(IsActive) return;
        ItemStack one=source.TakeOut(1);
        if(one==null || one.StackSize!=1) return;
        if(stored==null)stored=one;
        else stored.StackSize++;
        source.MarkDirty();
        StateChanged();
    }

    private void ReturnOne(ref ItemStack? stored,IPlayer player)
    {
        if(stored==null)return;
        var one=stored.Clone();one.StackSize=1;
        if(!player.InventoryManager.TryGiveItemstack(one,true)) return;
        stored.StackSize--;
        if(stored.StackSize<=0)stored=null;
        StateChanged();
    }

    // Future spell creation hands the completed item to the single, read-only
    // output slot. It must not consume ingredients if this method returns false.
    internal bool TryDepositFinishedSpell(ItemStack spell)
    {
        if(Api?.Side!=EnumAppSide.Server || !IsActive || output!=null || spell.StackSize!=1
           || Block is not BlockAethericForge block || (!block.Single && !BlockAethericForge.Complete(Api.World,Pos,block.Facing))) return false;
        output=spell.Clone();
        MarkDirty();
        return true;
    }
    internal void TakeOutput(IPlayer player)
    {
        if(Api?.Side!=EnumAppSide.Server || output==null)return;
        if(player.InventoryManager.TryGiveItemstack(output.Clone(),true))
        {output=null;activationLocked=false;MarkDirty(true);}
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        if(rusty!=null)tree.SetItemstack("rusty",rusty);else tree.RemoveAttribute("rusty");
        if(temporal!=null)tree.SetItemstack("temporal",temporal);else tree.RemoveAttribute("temporal");
        if(output!=null)tree.SetItemstack("output",output);else tree.RemoveAttribute("output");
        if(schema!=null)tree.SetItemstack("schema",schema);else tree.RemoveAttribute("schema");
        tree.SetBool("activationLocked",activationLocked);tree.SetString("requirements",JsonSerializer.Serialize(requirements));tree.SetInt("ingredientIndex",ingredientIndex);tree.SetInt("ingredientPaid",ingredientPaid);
    }
    public override void FromTreeAttributes(ITreeAttribute tree,IWorldAccessor world)
    {
        base.FromTreeAttributes(tree,world);
        rusty=tree.GetItemstack("rusty");temporal=tree.GetItemstack("temporal");output=tree.GetItemstack("output");
        rusty?.ResolveBlockOrItem(world);temporal?.ResolveBlockOrItem(world);output?.ResolveBlockOrItem(world);
        schema=tree.GetItemstack("schema");schema?.ResolveBlockOrItem(world);activationLocked=tree.GetBool("activationLocked")||schema!=null||output!=null;
        try{requirements=JsonSerializer.Deserialize<MaterialRequirement[]>(tree.GetString("requirements","[]"))??Array.Empty<MaterialRequirement>();}catch(JsonException){requirements=Array.Empty<MaterialRequirement>();}
        requirements=requirements.Select(req=>req.Name switch {
            "Clear quartz"=>req with { Codes=new[]{"game:clearquartz"} },
            "Sulfur" or "Powdered sulfur"=>req with { Name="Powdered sulfur", Codes=new[]{"game:powder-sulfur"} },
            _=>req
        }).ToArray();
        ingredientIndex=Math.Clamp(tree.GetInt("ingredientIndex"),0,requirements.Length);ingredientPaid=ingredientIndex<requirements.Length?Math.Clamp(tree.GetInt("ingredientPaid"),0,requirements[ingredientIndex].Quantity):0;
    }
    public override void OnBlockRemoved()
    {
        if(Api?.Side==EnumAppSide.Server)
        {
            foreach(var stack in new[]{rusty,temporal,output,schema})
                if(stack?.StackSize>0)Api.World.SpawnItemEntity(stack.Clone(),Pos.ToVec3d().Add(.5,.5,.5));
            rusty=temporal=output=schema=null;
        }
        base.OnBlockRemoved();
    }
}

public sealed class ForgeSpiral : BlockEntity
{
    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if(api is not ICoreClientAPI)return;
        var animator=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>()?.animUtil;
        if(animator==null)return;
        animator.InitializeAnimator(Block.Code.ToString(),null,null,new Vec3f(0,0,0));
        animator.StartAnimation(new AnimationMetaData{Animation="forgespiral",Code="forgespiral",AnimationSpeed=1});
    }
}
