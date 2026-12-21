using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Server;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;
public sealed class Settings {public float MaxMana {get;set;}=50;public float InitialMana {get;set;}=50;public float RegenPerSecond {get;set;}=0.25f;public int CooldownMs {get;set;}=CastingRules.MaximumCooldownMilliseconds;}
public sealed class WizardryMod:ModSystem {
 internal static readonly Registry Registry=new(); internal static readonly Engine Engine=new(Registry);
 private const string Key="syntacticwizardry"; private ICoreServerAPI server=null!;private ICoreClientAPI client=null!;private IServerNetworkChannel snet=null!;private IClientNetworkChannel cnet=null!;private Settings config=new();private readonly Dictionary<string,long> nextCast=new();private readonly Dictionary<string,long> nextRequest=new();private AreaRenderer? areaRenderer;private ManaHud? manaHud;private Editor? editor;private bool openPending;private long tick;
 public override void Start(ICoreAPI api){api.RegisterBlockClass("WizardryAethericForge",typeof(BlockAethericForge));api.RegisterBlockEntityClass("WizardryAethericForge",typeof(AethericForge));api.RegisterBlockEntityClass("WizardryForgeSpiral",typeof(ForgeSpiral));api.RegisterBlockClass("WizardryDesk",typeof(BlockDesk));api.RegisterBlockEntityClass("WizardryScribingDesk",typeof(ScribingDesk));api.RegisterBlockClass("WizardryKnifeSwitch",typeof(BlockKnifeSwitch));api.RegisterBlockEntityClass("WizardryKnifeSwitch",typeof(KnifeSwitch));api.RegisterItemClass("WizardryMagicSchema",typeof(MagicSchema));api.RegisterItemClass("WizardryWrittenSpell",typeof(WrittenSpell));api.RegisterItemClass("WizardrySpellbook",typeof(Spellbook));api.RegisterItemClass("WizardryWand",typeof(WizardryWand));api.RegisterBlockClass("WizardryBlockAxialCore",typeof(BlockAxialCore));api.RegisterBlockEntityClass("WizardryAxialCore",typeof(AxialCore));}
 public override void StartServerSide(ICoreServerAPI api){server=api;RegisterProgressionCommands(api);BookLore.Install(this);config=api.LoadModConfig<Settings>("syntacticwizardry.json")??new();config.MaxMana=float.IsFinite(config.MaxMana)?Math.Clamp(config.MaxMana,1,10000):50;config.InitialMana=float.IsFinite(config.InitialMana)?Math.Clamp(config.InitialMana,0,config.MaxMana):50;config.RegenPerSecond=float.IsFinite(config.RegenPerSecond)?Math.Clamp(config.RegenPerSecond,0,100):.25f;config.CooldownMs=CastingRules.CooldownMilliseconds(config.CooldownMs);api.StoreModConfig(config,"syntacticwizardry.json");snet=api.Network.RegisterChannel(Key).RegisterMessageType<Request>().RegisterMessageType<State>().RegisterMessageType<AreaOutline>().SetMessageHandler<Request>((p,r)=>api.Event.EnqueueMainThreadTask(()=>Handle(p,r),"sw-request"));api.Event.PlayerJoin+=Join;api.Event.PlayerDisconnect+=Disconnect;tick=api.Event.RegisterGameTickListener(Regen,1000);}
 public override void StartClientSide(ICoreClientAPI api){client=api;manaHud=new ManaHud(api);api.Event.RegisterRenderer(manaHud,EnumRenderStage.Ortho,"sw-mana");areaRenderer=new AreaRenderer(api,Registry,Engine);api.Event.RegisterRenderer(areaRenderer,EnumRenderStage.AfterFinalComposition,"sw-area-outline");cnet=api.Network.RegisterChannel(Key).RegisterMessageType<Request>().RegisterMessageType<State>().RegisterMessageType<AreaOutline>().SetMessageHandler<State>(s=>api.Event.EnqueueMainThreadTask(()=>Receive(s),"sw-state")).SetMessageHandler<AreaOutline>(s=>api.Event.EnqueueMainThreadTask(()=>areaRenderer?.ShowCast(s.Voxels,s.LifetimeMs),"sw-outline"));api.Input.RegisterHotKey("sw-editor","Syntactic Wizardry: spell editor",GlKeys.J,HotkeyType.GUIOrOtherControls);api.Input.SetHotKeyHandler("sw-editor",_=>{if(editor?.IsOpened()==true){editor.TryClose();return true;}openPending=true;cnet.SendPacket(new Request{Action="load"});return true;});}
 private sealed class ChannelSession(ItemSlot slot,ItemStack stack,int dimension,long next){public readonly ItemSlot Slot=slot;public readonly ItemStack Stack=stack;public readonly int Dimension=dimension;public long Next=next;public readonly List<Action> Refresh=new();}
 private readonly Dictionary<string,ChannelSession> channels=new();
 internal void StopChannel(IServerPlayer p)=>channels.Remove(p.PlayerUID);
 internal bool StepChannel(IServerPlayer p,ItemSlot slot){if(!channels.TryGetValue(p.PlayerUID,out var s))return false;if(!p.Entity.Alive||slot!=Slot(p)||slot!=s.Slot||!ReferenceEquals(slot.Itemstack,s.Stack)||p.Entity.Pos.Dimension!=s.Dimension){StopChannel(p);return false;}long now=server.World.ElapsedMilliseconds;if(now<s.Next||s.Refresh.Count==0)return true;bool creative=p.WorldData.CurrentGameMode==EnumGameMode.Creative;float channelCost=Core.Engine.BaseComponentCost(new Core.Cell{Id="channel"})*(1f-0.1f*Math.Max(0,Research.Rank(p.Entity.WatchedAttributes,"channel")-1));if(!creative&&Mana(p)<channelCost){StopChannel(p);return false;}if(!creative){SetMana(p,Mana(p)-channelCost);GrantLore(p,channelCost);}s.Next=now+1000;if(slot.Itemstack?.Collectible is Spellbook)server.ModLoader.GetModSystem<SpellbookRuntime>().CastVisual(p,slot);foreach(var refresh in s.Refresh.ToArray())refresh();return true;}

 private void RegisterProgressionCommands(ICoreServerAPI api){
  var root=api.ChatCommands.GetOrCreate("sw").RequiresPrivilege(Privilege.controlserver);
  root.BeginSubCommand("lore").RequiresPrivilege(Privilege.controlserver).RequiresPlayer().WithArgs(api.ChatCommands.Parsers.Int("amount")).HandleWith(args=>AdjustProgression(args,"lore",(int)args[0])).EndSubCommand();
  root.BeginSubCommand("insight").RequiresPrivilege(Privilege.controlserver).RequiresPlayer().WithArgs(api.ChatCommands.Parsers.Int("amount")).HandleWith(args=>AdjustProgression(args,"insight",(int)args[0])).EndSubCommand();
  root.BeginSubCommand("levelup").RequiresPrivilege(Privilege.controlserver).RequiresPlayer().HandleWith(args=>AdjustProgression(args,"levelup",1)).EndSubCommand();
 }
 private TextCommandResult AdjustProgression(TextCommandCallingArgs args,string kind,int amount){
  if(args.Caller.Player is not IServerPlayer p)return TextCommandResult.Error("Player required.");
  var a=p.Entity.WatchedAttributes;
  if(!a.GetBool(UnlockKey))return TextCommandResult.Error("Place an Axial Core to unlock Mana first.");
  if(kind=="lore"){
   if(amount>0)GrantLore(p,amount);
   else {a.SetFloat(Key+"lore",Math.Max(0,Research.Lore(a)+amount));a.MarkPathDirty(Key+"lore");}
  }else if(kind=="insight"){
   a.SetInt(Key+"insight",(int)Math.Clamp((long)Research.Insight(a)+amount,0L,int.MaxValue));a.MarkPathDirty(Key+"insight");
  }else{
   a.SetInt(Key+"level",Research.Level(a)+1);a.SetInt(Key+"insight",(int)Math.Min(int.MaxValue,(long)Research.Insight(a)+1));a.MarkPathDirty(Key+"level");a.MarkPathDirty(Key+"insight");Ensure(p);
  }
  return TextCommandResult.Success($"Level {Research.Level(a)}; Lore {Research.Lore(a):0.##}/{Research.Needed(a)}; Insight {Research.Insight(a)}.");
 }
 private void Join(IServerPlayer p){Ensure(p);}
 private void Disconnect(IServerPlayer p){StopChannel(p);nextCast.Remove(p.PlayerUID);nextRequest.Remove(p.PlayerUID);scribing.Remove(p.PlayerUID);researchCore.Remove(p.PlayerUID);}
 private const string UnlockKey=Key+"manaunlocked", MaxKey=Key+"maxmana";
 private float MaxMana(IServerPlayer p)=>p.Entity.WatchedAttributes.GetBool(UnlockKey)?50+10f*Research.Level(p.Entity.WatchedAttributes):0;
 internal void UnlockMana(IServerPlayer p){var a=p.Entity.WatchedAttributes;if(a.GetBool(UnlockKey))return;a.SetBool(UnlockKey,true);a.MarkPathDirty(UnlockKey);Ensure(p);SetMana(p,50);}
 private void Ensure(IServerPlayer p){var a=p.Entity.WatchedAttributes;float max=MaxMana(p);if(a.GetFloat(MaxKey,-1)!=max){a.SetFloat(MaxKey,max);a.MarkPathDirty(MaxKey);}if(!a.HasAttribute(Key+"mana")||max==0&&a.GetFloat(Key+"mana")!=0){a.SetFloat(Key+"mana",0);a.MarkPathDirty(Key+"mana");}}
 private float Mana(IServerPlayer p){Ensure(p);return Math.Clamp(p.Entity.WatchedAttributes.GetFloat(Key+"mana"),0,MaxMana(p));}
 private void SetMana(IServerPlayer p,float value){var a=p.Entity.WatchedAttributes;float next=Math.Clamp(value,0,MaxMana(p));if(a.GetFloat(Key+"mana")==next)return;a.SetFloat(Key+"mana",next);a.MarkPathDirty(Key+"mana");}
 internal float AddMana(Vintagestory.API.Common.Entities.Entity recipient,float amount){
  if(!float.IsFinite(amount)||amount<=0||!recipient.Alive)return 0;
  if(recipient is EntityPlayer ep&&ep.Player is IServerPlayer p){float before=Mana(p);SetMana(p,before+amount);return Mana(p)-before;}
  var a=recipient.WatchedAttributes;float old=Math.Clamp(a.GetFloat(Key+"mana"),0,config.MaxMana);float next=Math.Clamp(old+amount,0,config.MaxMana);a.SetFloat(Key+"mana",next);a.MarkPathDirty(Key+"mana");return next-old;
 }
 private void Regen(float dt){foreach(var p in server.World.AllOnlinePlayers.OfType<IServerPlayer>())if(p.Entity.Alive)SetMana(p,Mana(p)+MathF.Floor(MaxMana(p)/100f)+(p.Entity.WatchedAttributes.GetFloat("intoxication")>0f||p.Entity.WatchedAttributes.GetFloat("psychedelic")>0f?2f:0f));}
 private static ItemSlot Slot(IServerPlayer p)=>p.InventoryManager.ActiveHotbarSlot;
 private static bool IsWand(ItemSlot s)=>s.Itemstack?.Collectible is WizardryWand and not WrittenSpell;
 private static long Rev(ItemSlot s)=>s.Itemstack?.Attributes.GetLong(Key+"revision")??0;
 private static string Read(ItemSlot s)=>s.Itemstack?.Attributes.GetString(Key+"spell")??"";
 private void Reply(IServerPlayer p,string message){var slot=Slot(p);snet.SendPacket(new State{SpellJson=IsWand(slot)?Read(slot):"",Revision=IsWand(slot)?Rev(slot):0,Mana=Mana(p),MaxMana=MaxMana(p),Message=message},p);}
 private readonly Dictionary<string,ScribingDesk> scribing=new();
 internal void RequestDesk(BlockPos pos)=>cnet.SendPacket(new Request{Action="desk-interact",DeskPosition=new[]{pos.X,pos.Y,pos.Z,pos.dimension}});
 private bool NearDeskPart(IServerPlayer p,BlockPos pos){
  var e=p.Entity.Pos;var access=server.World.BlockAccessor;
  if(pos.dimension!=e.Dimension||!access.IsValidPos(pos)||access.GetChunkAtBlockPos(pos)==null)return false;
  double dx=e.X-Math.Clamp(e.X,(double)pos.X,pos.X+1.0);
  double dy=e.Y-Math.Clamp(e.Y,(double)pos.Y,pos.Y+1.0);
  double dz=e.Z-Math.Clamp(e.Z,(double)pos.Z,pos.Z+1.0);
  return dx*dx+dy*dy+dz*dz<25;
 }
 private bool DeskParts(IServerPlayer p,BlockPos root,out BlockPos other){
  other=root;
  var access=server.World.BlockAccessor;
  if(!access.IsValidPos(root)||access.GetChunkAtBlockPos(root)==null||
     access.GetBlock(root) is not BlockDesk left||left.Part!="left")return false;
  other=left.Other(root);
  return access.IsValidPos(other)&&access.GetChunkAtBlockPos(other)!=null&&
   access.GetBlock(other) is BlockDesk right&&right.Part=="right"&&right.Facing==left.Facing&&right.Root(other).Equals(root)&&
   (NearDeskPart(p,root)||NearDeskPart(p,other));
 }
 private void DeskNotice(IServerPlayer p,string message)=>p.SendMessage(0,message,EnumChatType.Notification);
 private void HandleDesk(IServerPlayer p,Request r){
  var coords=r.DeskPosition;
  if(coords==null||coords.Length!=4||coords[3]!=p.Entity.Pos.Dimension){DeskNotice(p,"Invalid Antique Desk selection.");return;}
  var pos=new BlockPos(coords[0],coords[1],coords[2],coords[3]);
  var access=server.World.BlockAccessor;
  if(!NearDeskPart(p,pos)||access.GetBlock(pos) is not BlockDesk part){DeskNotice(p,"Antique Desk unavailable. Move closer.");return;}
  var root=part.Root(pos);
  if(!DeskParts(p,root,out var other)||access.GetBlockEntity(root) is not ScribingDesk desk){DeskNotice(p,"Antique Desk incomplete or unavailable.");return;}
  if(!server.World.Claims.TryAccess(p,root,EnumBlockAccessFlags.Use)||!server.World.Claims.TryAccess(p,other,EnumBlockAccessFlags.Use)){DeskNotice(p,"You do not have permission to use this Antique Desk.");return;}
  desk.Interact(p,part.Part=="left");
 }
 internal void OpenScribe(IServerPlayer p,ScribingDesk desk){scribing[p.PlayerUID]=desk;snet.SendPacket(new State{Scribe=true,Message="Scribing editor loaded.",Mana=Mana(p),MaxMana=MaxMana(p)},p);}
 private void HandleScribe(IServerPlayer p,Request r){
  string message="Desk unavailable.";
  if(scribing.TryGetValue(p.PlayerUID,out var desk)&&desk.Pos.dimension==p.Entity.Pos.Dimension&&DeskParts(p,desk.Pos,out var other)&&
     ReferenceEquals(server.World.BlockAccessor.GetBlockEntity(desk.Pos),desk)&&
     server.World.Claims.TryAccess(p,desk.Pos,EnumBlockAccessFlags.Use)&&server.World.Claims.TryAccess(p,other,EnumBlockAccessFlags.Use)){
   try{var spell=Engine.Decode(r.SpellJson);message=!Research.Allowed(p.Entity.WatchedAttributes,spell)?"Spell contains locked components.":desk.Scribe(p,Engine.Encode(spell))?"Spell scribed.":"Missing materials or inventory space.";}catch(Exception ex) when(ex is FormatException or System.Text.Json.JsonException){message="Invalid spell: "+ex.Message;}
  }
  snet.SendPacket(new State{Scribe=true,Message=message,Mana=Mana(p),MaxMana=MaxMana(p)},p);
 }
 internal int ResearchFeedbackVersion {get;private set;}
 internal string ResearchFeedback {get;private set;}="";
 internal void RequestResearch(string id,BlockPos pos)=>cnet.SendPacket(new Request{Action="research",SpellJson=id,ResearchPosition=new[]{pos.X,pos.Y,pos.Z,pos.dimension}});
 private readonly Dictionary<string,BlockPos> researchCore=new();
 internal void OpenResearch(IServerPlayer p,BlockPos pos)=>researchCore[p.PlayerUID]=pos.Copy();
 private void ResearchReply(IServerPlayer p,string message)=>snet.SendPacket(new State{Research=true,Message=message},p);
 // Research does not use a block entity's state. Validate the placed block
 // itself, in the player's dimension, including its two-block-high volume.
 private static double ResearchDistanceSquared(IServerPlayer p,BlockPos pos){
  var e=p.Entity.Pos;
  double dx=e.X-Math.Clamp(e.X,(double)pos.X,pos.X+1.0);
  double dy=e.Y-Math.Clamp(e.Y,(double)pos.Y,pos.Y+2.0);
  double dz=e.Z-Math.Clamp(e.Z,(double)pos.Z,pos.Z+1.0);
  return dx*dx+dy*dy+dz*dz;
 }
 private BlockPos? FindResearchCore(IServerPlayer p,Request request){
  var e=p.Entity.Pos;
  var access=server.World.BlockAccessor;
  bool Valid(BlockPos pos)=>pos.dimension==e.Dimension&&ResearchDistanceSquared(p,pos)<25
    &&access.IsValidPos(pos)&&access.GetChunkAtBlockPos(pos)!=null&&access.GetBlock(pos) is BlockAxialCore;
  // Prefer the position captured by the server, not a client-supplied position.
  // A selection on the upper half can point one block above the actual base.
  BlockPos? Resolve(BlockPos? pos){
   if(pos==null||pos.dimension!=e.Dimension||ResearchDistanceSquared(p,pos)>=25)return null;
   if(Valid(pos))return pos;
   var below=pos.DownCopy();
   return Valid(below)?below:null;
  }
  if(researchCore.TryGetValue(p.PlayerUID,out var opened)){
   var recorded=Resolve(opened);
   if(recorded!=null)return recorded;
  }
  var coords=request.ResearchPosition;
  if(coords!=null&&coords.Length==4&&coords[3]==e.Dimension){
   var selected=Resolve(new BlockPos(coords[0],coords[1],coords[2],coords[3]));
   if(selected!=null)return selected;
  }
  // Recover from stale or missing selection coordinates using only loaded
  // nearby blocks. The closest real Core must still pass the claim check.
  int x=(int)Math.Floor(e.X),y=(int)Math.Floor(e.Y),z=(int)Math.Floor(e.Z);
  BlockPos? nearest=null;
  double distance=25;
  for(int dx=-5;dx<=5;dx++)for(int dy=-6;dy<=5;dy++)for(int dz=-5;dz<=5;dz++){
   var candidate=new BlockPos(x+dx,y+dy,z+dz,e.Dimension);
   double d=ResearchDistanceSquared(p,candidate);
   if(d>=distance||!Valid(candidate))continue;
   nearest=candidate;distance=d;
  }
  return nearest;
 }
 private void BuyResearch(IServerPlayer p,Request request){
  var a=p.Entity.WatchedAttributes;
  string id=request.SpellJson;
  if(!a.GetBool(UnlockKey)){ResearchReply(p,"Place an Axial Core to unlock Mana first.");return;}
  BlockPos? pos=FindResearchCore(p,request);
  if(pos==null){
   ResearchReply(p,"No Axial Core found within 5 metres. Move closer and reopen the interface.");return;
  }
  if(!server.World.Claims.TryAccess(p,pos,EnumBlockAccessFlags.Use)){ResearchReply(p,"You do not have permission to use this Axial Core.");return;}
  var n=Research.Nodes.FirstOrDefault(x=>x.Id==id);
  if(n==null){ResearchReply(p,"Unknown research component.");return;}
  int rank=Research.Rank(a,id);
  if(rank>=8){ResearchReply(p,n.Name+" is already mastered.");return;}
  if(Research.Insight(a)<=0){ResearchReply(p,"Not enough Insight (1 required).");return;}
  if(!Research.CanBuy(a,n)){
   var parent=Research.Nodes.FirstOrDefault(x=>x.Id==n.Parent);
   ResearchReply(p,"Unlock "+(parent?.Name??"the prerequisite")+" first.");return;
  }
  a.SetInt(Key+"insight",Research.Insight(a)-1);a.MarkPathDirty(Key+"insight");
  a.SetInt(Key+"rank"+id,rank+1);a.MarkPathDirty(Key+"rank"+id);
  ResearchReply(p,n.Name+" — Level "+(rank+1)+" (1 Insight spent).");
 }
 internal void GrantLore(IServerPlayer p,float amount){var a=p.Entity.WatchedAttributes;if(amount<=0||!a.GetBool(UnlockKey))return;float lore=Research.Lore(a)+amount;int level=Research.Level(a),insight=Research.Insight(a);while(lore>=100*(level+1)){lore-=100*(level+1);level++;insight++;}a.SetFloat(Key+"lore",lore);a.SetInt(Key+"level",level);a.SetInt(Key+"insight",insight);foreach(var k in new[]{"lore","level","insight"})a.MarkPathDirty(Key+k);Ensure(p);}
 private void Handle(IServerPlayer p,Request r){if(p.Entity==null||!p.Entity.Alive)return;long now=server.World.ElapsedMilliseconds;if(nextRequest.GetValueOrDefault(p.PlayerUID)>now){if(r.Action=="research")ResearchReply(p,"Please wait before researching again.");return;}nextRequest[p.PlayerUID]=now+150;if(r.Action=="desk-interact"){HandleDesk(p,r);return;}if(r.Action=="scribe"){HandleScribe(p,r);return;}if(r.Action=="research"){BuyResearch(p,r);return;}var slot=Slot(p);if(!IsWand(slot)){Reply(p,"Hold a Wizardry Wand first.");return;}if(r.Action=="load"){Reply(p,"Editor loaded.");return;}if(r.Action!="save")return;if(r.Revision!=Rev(slot)){Reply(p,"Wand changed; reopen editor.");return;}try{var spell=Engine.Decode(r.SpellJson);slot.Itemstack!.Attributes.SetString(Key+"spell",Engine.Encode(spell));slot.Itemstack.Attributes.SetLong(Key+"revision",Rev(slot)+1);slot.MarkDirty();Reply(p,"Written spell saved to wand.");}catch(Exception ex) when(ex is FormatException or System.Text.Json.JsonException){Reply(p,"Invalid spell: "+ex.Message);}}
 public void Cast(IServerPlayer p,ItemSlot slot,long selectedTarget=0,bool firstEvent=true){if(!p.Entity.Alive||slot!=Slot(p))return;var books=server.ModLoader.GetModSystem<SpellbookRuntime>();bool fromBook=slot.Itemstack?.Collectible is Spellbook;if(!fromBook&&slot.Itemstack?.Collectible is not WizardryWand)return;if(fromBook&&!books.CanCast(p))return;long now=server.World.ElapsedMilliseconds;if(!CastingRules.Ready(now,nextCast.GetValueOrDefault(p.PlayerUID)))return;var source=fromBook?books.SelectedSpell(slot.Itemstack):slot.Itemstack;if(source==null){if(firstEvent&&fromBook)Reply(p,"Active Spellbook slot is empty.");return;}Spell spell;try{spell=Engine.Decode(source.Attributes.GetString(Key+"spell",""));}catch(Exception ex) when(ex is FormatException or System.Text.Json.JsonException){Reply(p,"No valid spell. Press J to create one.");return;}bool hasChannel=spell.Cells.Any(c=>c.Id=="channel");if(!CastingRules.CanStart(firstEvent,hasChannel))return;bool creative=p.WorldData.CurrentGameMode==EnumGameMode.Creative;float cost=creative?0:Research.Cost(p.Entity.WatchedAttributes,spell);if(!creative&&Mana(p)<cost){Reply(p,$"Not enough Mana: need {cost:0.##}.");return;}nextCast[p.PlayerUID]=now+config.CooldownMs;if(fromBook)books.CastVisual(p,slot);if(!creative){SetMana(p,Mana(p)-cost);GrantLore(p,cost);}StopChannel(p);ChannelSession? session=null;if(hasChannel){session=new(slot,slot.Itemstack!,p.Entity.Pos.Dimension,now+1000);channels[p.PlayerUID]=session;}var world=new WorldAdapter(server,p,false,(ctx,effect)=>{if(session==null||!channels.TryGetValue(p.PlayerUID,out var current)||!ReferenceEquals(current,session)||session.Refresh.Count>=25)return;var frozen=DurationRules.Freeze(ctx,Engine);session.Refresh.Add(()=>effect.Apply(frozen));},selectedTarget);var area=new HashSet<Voxel>();int hits=Engine.Execute(world,spell,world.Root(),r=>area.UnionWith(r.Voxels));snet.SendPacket(new AreaOutline{LifetimeMs=Engine.OutlineMilliseconds(spell),Voxels=area.SelectMany(v=>new[]{v.X,v.Y,v.Z}).ToArray()},p);server.World.PlaySoundAt(new AssetLocation("game:sounds/effect/collect"),p.Entity,null,false,16,0.6f);string result=spell.Cells.Any(c=>c.Id=="missile")?$"{hits} delivery launched":spell.Cells.Any(c=>c.Id=="chain")?$"{hits} chain launched":spell.Cells.Any(c=>c.Id=="rune")?(hits>0?$"{hits} rune(s) placed":"Rune placement failed; aim at a block top within 30 m"):$"{hits} hit(s)";Reply(p,creative?$"{spell.Name}: {result}, Creative cast.":$"{spell.Name}: {result}, {cost:0.##} Mana.");}
 internal void Delivered(IPlayer owner,Spell spell,IReadOnlySet<Voxel> area,int hits){
  if(owner is not IServerPlayer player||player.ConnectionState!=EnumClientState.Playing||!ReferenceEquals(server.World.PlayerByUid(player.PlayerUID),player))return;
  if(area.Count>0)snet.SendPacket(new AreaOutline{LifetimeMs=Engine.OutlineMilliseconds(spell),Voxels=area.SelectMany(v=>new[]{v.X,v.Y,v.Z}).ToArray()},player);
 }
 private void Receive(State s){if(s.Research){ResearchFeedback=s.Message;ResearchFeedbackVersion++;client.ShowChatMessage("[Wizardry] "+s.Message);return;}client.ShowChatMessage($"[Wizardry] {s.Message} Mana {s.Mana:0.##}/{s.MaxMana:0.##}");if(s.Scribe&&s.Message=="Scribing editor loaded."){openPending=false;editor?.TryClose();editor?.Dispose();editor=new Editor(client,s,r=>cnet.SendPacket(r));editor.TryOpen();return;}if(openPending){openPending=false;if(s.Message!="Editor loaded.")return;editor?.Dispose();editor=new Editor(client,s,r=>cnet.SendPacket(r));editor.TryOpen();}else if(editor?.IsOpened()==true&&editor.IsScribing==s.Scribe)editor.Update(s);}
 public override void Dispose(){if(server!=null){server.Event.PlayerJoin-=Join;server.Event.PlayerDisconnect-=Disconnect;server.Event.UnregisterGameTickListener(tick);}if(client!=null&&areaRenderer!=null)client.Event.UnregisterRenderer(areaRenderer,EnumRenderStage.AfterFinalComposition);if(client!=null&&manaHud!=null)client.Event.UnregisterRenderer(manaHud,EnumRenderStage.Ortho);BookLore.Uninstall(this);manaHud?.Dispose();areaRenderer?.Dispose();editor?.Dispose();base.Dispose();}
}
public class WizardryWand:Item {
 public override bool OnHeldInteractStep(float secondsUsed,ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel){if(byEntity.World.Side==EnumAppSide.Server&&byEntity is EntityPlayer ep&&ep.Player is IServerPlayer p)return api.ModLoader.GetModSystem<WizardryMod>().StepChannel(p,slot);return slot.Itemstack?.Attributes.GetString("syntacticwizardryspell","").Contains("\"channel\"")==true;}
 public override void OnHeldInteractStop(float secondsUsed,ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel){if(byEntity.World.Side==EnumAppSide.Server&&byEntity is EntityPlayer ep&&ep.Player is IServerPlayer p)api.ModLoader.GetModSystem<WizardryMod>().StopChannel(p);}
 public override bool OnHeldInteractCancel(float secondsUsed,ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel,EnumItemUseCancelReason cancelReason){OnHeldInteractStop(secondsUsed,slot,byEntity,blockSel,entitySel);return true;}
 public override void OnHeldInteractStart(ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel,bool firstEvent,ref EnumHandHandling handHandling){handHandling=EnumHandHandling.PreventDefault;if(byEntity.World.Side==EnumAppSide.Server&&byEntity is EntityPlayer ep&&ep.Player is IServerPlayer p)api.ModLoader.GetModSystem<WizardryMod>().Cast(p,slot,entitySel?.Entity?.EntityId??0,firstEvent);}
}
