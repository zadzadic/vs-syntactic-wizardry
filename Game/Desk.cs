using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;
public sealed class BlockDesk : Block {
 public override void OnLoaded(ICoreAPI api){base.OnLoaded(api);PlacedPriorityInteract=true;}
 string Wood => Variant["wood"];
 internal BlockPos Root(BlockPos pos)=>Part=="left"?pos.Copy():pos.AddCopy(Right(Facing).Opposite);
 internal BlockPos Other(BlockPos root)=>root.AddCopy(Right(Facing));
 internal string Part => Code.Path.Split('-')[1];
 internal string Facing => Code.Path.Split('-')[2];
 Block? Find(IWorldAccessor world,string part,string facing) => world.GetBlock(new AssetLocation(Code.Domain,$"desk-{part}-{facing}-{Wood}"));
 static BlockFacing Right(string facing) => facing switch {"north"=>BlockFacing.EAST,"east"=>BlockFacing.SOUTH,"south"=>BlockFacing.WEST,_=>BlockFacing.NORTH};
 public override bool TryPlaceBlock(IWorldAccessor world,IPlayer byPlayer,ItemStack itemstack,BlockSelection blockSel,ref string failureCode) {
  string facing=SuggestedHVOrientation(byPlayer,blockSel)[0].Opposite.Code;
  var second=new BlockSelection {Position=blockSel.Position.AddCopy(Right(facing)),Face=BlockFacing.UP};
  if(!world.Claims.TryAccess(byPlayer,blockSel.Position,EnumBlockAccessFlags.BuildOrBreak)||!world.Claims.TryAccess(byPlayer,second.Position,EnumBlockAccessFlags.BuildOrBreak))return false;
  if(!CanPlaceBlock(world,byPlayer,blockSel,ref failureCode)||!CanPlaceBlock(world,byPlayer,second,ref failureCode))return false;
  var left=Find(world,"left",facing);var right=Find(world,"right",facing);
  if(left==null||right==null)return false;
  left.DoPlaceBlock(world,byPlayer,blockSel,itemstack);
  right.DoPlaceBlock(world,byPlayer,second,itemstack);
  return true;
 }
 public override void OnBlockRemoved(IWorldAccessor world,BlockPos pos){
  var otherPos=pos.AddCopy(Part=="left"?Right(Facing):Right(Facing).Opposite);
  var other=Find(world,Part=="left"?"right":"left",Facing);
  if(other!=null&&world.BlockAccessor.GetBlock(otherPos).BlockId==other.BlockId)world.BlockAccessor.SetBlock(0,otherPos);
  base.OnBlockRemoved(world,pos);
 }
 public override bool OnBlockInteractStart(IWorldAccessor world,IPlayer byPlayer,BlockSelection sel){
  // The client sends one explicit interaction. The corresponding vanilla
  // server event must not process it a second time (inventory transfers).
  if(world.Api is ICoreClientAPI capi&&byPlayer.PlayerUID==capi.World.Player.PlayerUID)
   capi.ModLoader.GetModSystem<WizardryMod>().RequestDesk(sel.Position);
  return true;
 }
 public override string GetPlacedBlockInfo(IWorldAccessor world,BlockPos pos,IPlayer player)=>world.BlockAccessor.GetBlockEntity(Root(pos)) is ScribingDesk desk?desk.Info:base.GetPlacedBlockInfo(world,pos,player);
 public override ItemStack OnPickBlock(IWorldAccessor world,BlockPos pos)=>new ItemStack(Find(world,"left","north")!);
 public override ItemStack[] GetDrops(IWorldAccessor world,BlockPos pos,IPlayer byPlayer,float dropQuantityMultiplier=1f)=>new[]{OnPickBlock(world,pos)};
}

public sealed class ScribingDesk:BlockEntity {
 private ItemStack? parchment,ink;
 private sealed class DeskTextures(ICoreClientAPI capi, Shape? shape, Item? item):ITexPositionSource {
  public Size2i AtlasSize=>capi.BlockTextureAtlas.Size;
  public TextureAtlasPosition this[string code] {
   get {
    AssetLocation? path=null;
    if(item?.Textures!=null && (item.Textures.TryGetValue(code,out var tex)||item.Textures.TryGetValue("all",out tex)))path=tex?.Baked?.BakedName;
    if(path==null)shape?.Textures?.TryGetValue(code,out path);
    path??=new AssetLocation(code);
    var atlas=capi.BlockTextureAtlas;
    if(atlas[path] is TextureAtlasPosition existing)return existing;
    return atlas.GetOrInsertTexture(path,out _,out var pos,null)?pos:atlas.UnknownTexturePosition;
   }
  }
 }
 public override bool OnTesselation(ITerrainMeshPool mesher,ITesselatorAPI tess){
  if(Api is not ICoreClientAPI capi || Block is not BlockDesk desk)return base.OnTesselation(mesher,tess);
  int count=Math.Clamp(parchment?.StackSize??0,0,64);
  var inkItem=ink?.Item;
  float angle=desk.Facing switch {"east"=>-GameMath.PIHALF,"south"=>GameMath.PI,"west"=>GameMath.PIHALF,_=>0f};
  var center=new Vec3f(.5f,0,.5f);
  if(count>0){
   var shape=Shape.TryGet(capi,new AssetLocation("syntacticwizardry:shapes/item/parchmentpile.json"));
   if(shape!=null){
    tess.TesselateShape("desk parchment",shape,out var mesh,new DeskTextures(capi,shape,null),null,0,0,0,count);
    mesh.Rotate(center,0,angle,0).Translate(0,1,0);
    mesher.AddMeshData(mesh);
   }
  }
  if(inkItem!=null){
   var shape=inkItem.Shape?.Base==null?null:capi.TesselatorManager.GetCachedShape(inkItem.Shape.Base);
   tess.TesselateItem(inkItem,out var mesh,new DeskTextures(capi,shape,inkItem));
   if(mesh!=null){
    var transform=inkItem.Attributes?["groundStorageTransform"].AsObject<ModelTransform>();
    if(transform!=null){transform.EnsureDefaultValues();mesh.ModelTransform(transform);}
    mesh.Rotate(center,0,angle,0);
    var other=desk.Other(Pos);
    mesh.Translate(other.X-Pos.X,1,other.Z-Pos.Z);
    mesher.AddMeshData(mesh);
   }
  }
  return base.OnTesselation(mesher,tess);
 }
 internal bool Ready=>parchment?.StackSize>0&&ink!=null;
 internal string Info=>$"Parchment: {parchment?.StackSize??0}\nQuill and ink: {(ink==null?"missing":"present")}";
 internal void Interact(IServerPlayer p,bool left){
  var slot=p.InventoryManager.ActiveHotbarSlot;
  string code=slot.Itemstack?.Collectible.Code.ToString()??"";
  if(code=="game:paper-parchment" && slot.Itemstack!.Attributes.GetString("text","")=="" && slot.Itemstack.Attributes.GetString("title","")==""){
   int count=Math.Min(slot.Itemstack.StackSize,slot.Itemstack.Collectible.MaxStackSize-(parchment?.StackSize??0));
   if(count>0){var taken=slot.TakeOut(count);if(parchment==null)parchment=taken;else parchment.StackSize+=count;slot.MarkDirty();MarkDirty(true);p.SendMessage(0,"Parchment placed on the Antique Desk.",EnumChatType.Notification);}
   else p.SendMessage(0,"The Desk already has a full stack of parchment.",EnumChatType.Notification);return;
  }
  if(code=="game:quillandink"||code=="game:inkandquill"||code=="game:quill"){
   if(ink==null){ink=slot.TakeOut(1);slot.MarkDirty();MarkDirty(true);p.SendMessage(0,"Ink and quill placed on the Antique Desk.",EnumChatType.Notification);}
   else p.SendMessage(0,"The Desk already has ink and quill.",EnumChatType.Notification);return;
  }
  if(slot.Empty&&p.Entity.Controls.Sneak){
   var stack=left?parchment:ink;
   if(stack!=null&&p.InventoryManager.TryGiveItemstack(stack.Clone(),true)){if(left)parchment=null;else ink=null;MarkDirty(true);}return;
  }
  if(Ready)Api.ModLoader.GetModSystem<WizardryMod>().OpenScribe(p,this);
  else p.SendMessage(0,"Place blank parchment and quill and ink on the Antique Desk first.",EnumChatType.Notification);
 }
 internal bool Scribe(IServerPlayer p,string json){
  if(!Ready)return false;
  var item=Api.World.GetItem(new AssetLocation("syntacticwizardry:magicschema"));if(item==null)return false;
  var stack=new ItemStack(item);stack.Attributes.SetString("syntacticwizardryspell",json);
  MagicSchema.StoreRequirements(stack,WizardryMod.Engine.Decode(json));
  if(!p.InventoryManager.TryGiveItemstack(stack,true))return false;
  parchment!.StackSize--;if(parchment.StackSize==0)parchment=null;MarkDirty(true);return true;
 }
 public override void ToTreeAttributes(ITreeAttribute t){base.ToTreeAttributes(t);if(parchment!=null)t.SetItemstack("parchment",parchment);else t.RemoveAttribute("parchment");if(ink!=null)t.SetItemstack("ink",ink);else t.RemoveAttribute("ink");}
 public override void FromTreeAttributes(ITreeAttribute t,IWorldAccessor w){base.FromTreeAttributes(t,w);parchment=t.GetItemstack("parchment");ink=t.GetItemstack("ink");parchment?.ResolveBlockOrItem(w);ink?.ResolveBlockOrItem(w);if(w.Side==EnumAppSide.Client&&Api!=null)Api.World.BlockAccessor.MarkBlockDirty(Pos);}
 public override void OnBlockRemoved(){if(Api?.Side==EnumAppSide.Server)foreach(var s in new[]{parchment,ink})if(s!=null)Api.World.SpawnItemEntity(s,Pos.ToVec3d().Add(.5,1,.5));parchment=ink=null;base.OnBlockRemoved();}
}
