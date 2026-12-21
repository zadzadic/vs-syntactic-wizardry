using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Server;
using Vintagestory.API.Datastructures;
using ProtoBuf;
using SyntacticWizardry.Core;
namespace SyntacticWizardry.Game;
public sealed class Spellbook:Item {
 // Each collectible instance (colour) caches its own posed meshes. Never
 // replace the game's held transform: v0.94 already aligned that to the hand.
 readonly Dictionary<int,MultiTextureMeshRef> posedMeshes=new();
 bool poseFailed;
 public override void OnBeforeRender(ICoreClientAPI capi,ItemStack itemstack,EnumItemRenderTarget target,ref ItemRenderInfo renderinfo){
  base.OnBeforeRender(capi,itemstack,target,ref renderinfo);
  if(poseFailed||target is not (EnumItemRenderTarget.HandTp or EnumItemRenderTarget.HandTpOff or EnumItemRenderTarget.HandFp))return;
  int frame=capi.ModLoader.GetModSystem<SpellbookRuntime>().VisualFrame(itemstack);
  if(frame==0)return;
  try{
   if(!posedMeshes.TryGetValue(frame,out var meshRef)){
    // Load a private copy. Static per-frame tessellation keeps the original
    // vertex textures and cover children, without mutating the shared shape.
    var pose=Vintagestory.API.Common.Shape.TryGet(capi,new AssetLocation("syntacticwizardry:shapes/item/spellbook.json"));
    var front=pose?.GetElementByName("cover front",StringComparison.OrdinalIgnoreCase);
    if(pose==null||front==null)throw new InvalidOperationException("Spellbook front cover not found");
    pose.Animations=Array.Empty<Animation>();
    front.RotationY=SpellbookMotion.Angle(frame);
    capi.Tesselator.TesselateShape(this,pose,out var mesh,null,null,null);
    meshRef=capi.Render.UploadMultiTextureMesh(mesh);
    posedMeshes[frame]=meshRef;
   }
   renderinfo.ModelRef=meshRef;
  }catch(Exception e){
   poseFailed=true;
   capi.Logger.Error("[Wizardry] Spellbook pose rendering failed: {0}",e);
  }
 }
 public override void OnUnloaded(ICoreAPI api){
  foreach(var mesh in posedMeshes.Values)mesh.Dispose();
  posedMeshes.Clear();poseFailed=false;
  base.OnUnloaded(api);
 }

 public override void OnHeldInteractStart(ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel,bool firstEvent,ref EnumHandHandling handHandling){
  handHandling=EnumHandHandling.PreventDefault;
  if(byEntity is not EntityPlayer ep||ep.Player is not IServerPlayer p)return;
  var runtime=api.ModLoader.GetModSystem<SpellbookRuntime>();
  if(byEntity.Controls.CtrlKey){if(firstEvent)runtime.Open(p,slot);return;}
  api.ModLoader.GetModSystem<WizardryMod>().Cast(p,slot,entitySel?.Entity?.EntityId??0,firstEvent);
 }
 public override bool OnHeldInteractStep(float secondsUsed,ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel){
  if(byEntity.Controls.CtrlKey)return false;
  if(byEntity is EntityPlayer ep&&ep.Player is IServerPlayer p)return api.ModLoader.GetModSystem<WizardryMod>().StepChannel(p,slot);
  return api.ModLoader.GetModSystem<SpellbookRuntime>().SelectedSpell(slot.Itemstack)?.Attributes.GetString("syntacticwizardryspell","").Contains("\"channel\"")==true;
 }
 public override void OnHeldInteractStop(float secondsUsed,ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel){
  if(byEntity is EntityPlayer ep&&ep.Player is IServerPlayer p)api.ModLoader.GetModSystem<WizardryMod>().StopChannel(p);
 }
 public override bool OnHeldInteractCancel(float secondsUsed,ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel,EnumItemUseCancelReason cancelReason){
  OnHeldInteractStop(secondsUsed,slot,byEntity,blockSel,entitySel);return true;
 }
}
internal sealed class SpellbookSlot:ItemSlot {
 public SpellbookSlot(InventoryBase inv):base(inv){}
 public override bool CanHold(ItemSlot sourceSlot)=>sourceSlot.Itemstack?.Collectible is WrittenSpell&&base.CanHold(sourceSlot);
 public override bool CanTakeFrom(ItemSlot sourceSlot,EnumMergePriority priority=EnumMergePriority.AutoMerge)=>sourceSlot.Itemstack?.Collectible is WrittenSpell&&base.CanTakeFrom(sourceSlot,priority);
}
internal sealed class SpellbookInventory:InventoryGeneric {
 internal string Viewer="";
 internal Func<bool> Valid=()=>true;
 public SpellbookInventory(string id,ICoreAPI api):base(10,id,api,(i,inv)=>new SpellbookSlot(inv)){}
 public override bool CanPlayerAccess(IPlayer player,Vintagestory.API.Common.Entities.EntityPos position)=>player.PlayerUID==Viewer&&player.Entity.Alive&&Valid();
 internal byte[] Snapshot(){var t=new TreeAttribute();ToTreeAttributes(t);return t.ToBytes();}
 internal void Restore(byte[] bytes){if(bytes.Length==0)return;FromTreeAttributes(TreeAttribute.CreateFromBytes(bytes));ResolveBlocksOrItems();}
}
internal sealed class SpellbookDialog:GuiDialog {
 readonly SpellbookInventory inv;readonly Action closed;readonly Action<int> cycle;internal int ActiveSlot;
 public override string ToggleKeyCombinationCode=>null!;
 public override bool UnregisterOnClose=>true;
 public SpellbookDialog(ICoreClientAPI api,SpellbookInventory inv,int selected,Action<int> cycle,Action closed):base(api){
 this.inv=inv;this.closed=closed;this.cycle=cycle;ActiveSlot=SpellbookSelectionRules.Normalize(selected);
 var grid=ElementStdBounds.SlotGrid(EnumDialogArea.None,20,45,5,2);
 SingleComposer=api.Gui.CreateCompo("sw-spellbook",ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle)).AddShadedDialogBG(ElementBounds.Fixed(0,0,grid.fixedWidth+40,grid.fixedHeight+65)).AddDialogTitleBar("Spellbook",()=>TryClose()).AddItemSlotGrid(inv,packet=>api.Network.SendPacketClient(packet),5,Enumerable.Range(0,10).ToArray(),grid,"book-grid").Compose();
 }
 public override void OnKeyDown(KeyEvent args){
  if(!args.Handled&&!args.CtrlPressed&&!args.ShiftPressed&&!args.AltPressed){
   if(args.KeyCode==(int)GlKeys.BracketLeft||args.KeyCode==(int)GlKeys.BracketRight){
    cycle(args.KeyCode==(int)GlKeys.BracketLeft?-1:1);args.Handled=true;return;
   }
  }
  base.OnKeyDown(args);
 }
 public override void OnRenderGUI(float deltaTime){
  base.OnRenderGUI(deltaTime);
  if(!IsOpened())return;
  var bounds=SingleComposer.GetSlotGrid("book-grid").SlotBounds;
  if(bounds==null||ActiveSlot>=bounds.Length)return;
  var b=bounds[ActiveSlot];
  float t=Math.Max(2f,2f*Vintagestory.API.Config.RuntimeEnv.GUIScale);
  float x=(float)b.renderX,y=(float)b.renderY,w=(float)b.OuterWidth,h=(float)b.OuterHeight;
  int color=unchecked((int)0xffffcc55);
  capi.Render.RenderRectangle(x,y,52,w,t,color);
  capi.Render.RenderRectangle(x,y+h-t,52,w,t,color);
  capi.Render.RenderRectangle(x,y,52,t,h,color);
  capi.Render.RenderRectangle(x+w-t,y,52,t,h,color);
 }
 public override void OnGuiOpened(){base.OnGuiOpened();var packet=capi.World.Player.InventoryManager.OpenInventory(inv);if(packet!=null)capi.Network.SendPacketClient(packet);}
 public override void OnGuiClosed(){capi.World.Player.InventoryManager.CloseInventoryAndSync(inv);closed();base.OnGuiClosed();}
}
[ProtoContract] public sealed class SpellbookVisual {
 [ProtoMember(1)] public string BookId {get;set;}="";
 [ProtoMember(2)] public bool Open {get;set;}
 [ProtoMember(3)] public bool Instant {get;set;}
}
[ProtoContract] public sealed class SpellbookSelection {
 [ProtoMember(1)] public int Delta {get;set;}
 [ProtoMember(2)] public int Index {get;set;}
 [ProtoMember(3)] public string Session {get;set;}="";
}
public sealed class SpellbookRuntime:ModSystem {
 const string Key="swbookcontents",VisualKey="swbookvisualid",ActiveKey="swbookactiveslot";
 ICoreServerAPI server=null!;ICoreClientAPI client=null!;IServerNetworkChannel snet=null!;IClientNetworkChannel cnet=null!;
 sealed record Session(IServerPlayer Player,ItemSlot Slot,ItemStack Stack,SpellbookInventory Inventory,string Id,string BookId);
 readonly Dictionary<string,Session> sessions=new();
 // Open books have an infinite deadline while their inventory is open,
 // followed by a 15-second idle period. Only the identity persists on the stack.
 readonly Dictionary<string,long> openBooks=new();
 readonly Dictionary<string,SpellbookMotion> clientMotion=new();
 SpellbookDialog? dialog;string current="";long tick,clientTick;

 public override void StartServerSide(ICoreServerAPI api){
  server=api;
  snet=api.Network.RegisterChannel("sw-book").RegisterMessageType<StorageOpen>().RegisterMessageType<StorageClose>().RegisterMessageType<SpellbookVisual>().RegisterMessageType<SpellbookSelection>()
   .SetMessageHandler<StorageClose>((p,m)=>api.Event.EnqueueMainThreadTask(()=>{if(sessions.TryGetValue(p.PlayerUID,out var s)&&s.Id==m.Session)Close(p);},"sw-book-close"))
   .SetMessageHandler<SpellbookSelection>((p,m)=>api.Event.EnqueueMainThreadTask(()=>Cycle(p,m),"sw-book-select"));
  api.Event.PlayerDisconnect+=Close;
  api.Event.PlayerNowPlaying+=SyncVisuals;
  tick=api.Event.RegisterGameTickListener(_=>ServerTick(),100);
 }
 public override void StartClientSide(ICoreClientAPI api){
  client=api;
  cnet=api.Network.RegisterChannel("sw-book").RegisterMessageType<StorageOpen>().RegisterMessageType<StorageClose>().RegisterMessageType<SpellbookVisual>().RegisterMessageType<SpellbookSelection>()
   .SetMessageHandler<StorageOpen>(m=>api.Event.EnqueueMainThreadTask(()=>Receive(m),"sw-book-open"))
   .SetMessageHandler<StorageClose>(m=>api.Event.EnqueueMainThreadTask(()=>{if(current==m.Session)dialog?.TryClose();},"sw-book-close"))
   .SetMessageHandler<SpellbookVisual>(m=>api.Event.EnqueueMainThreadTask(()=>ReceiveVisual(m),"sw-book-visual"))
   .SetMessageHandler<SpellbookSelection>(m=>api.Event.EnqueueMainThreadTask(()=>{
    if(dialog?.IsOpened()==true&&current==m.Session)dialog.ActiveSlot=SpellbookSelectionRules.Normalize(m.Index);
   },"sw-book-selection"));
  api.Input.RegisterHotKey("sw-book-prev","Spellbook: previous spell",GlKeys.BracketLeft,HotkeyType.CharacterControls);
  api.Input.RegisterHotKey("sw-book-next","Spellbook: next spell",GlKeys.BracketRight,HotkeyType.CharacterControls);
  api.Input.SetHotKeyHandler("sw-book-prev",_=>CycleHeld(-1));
  api.Input.SetHotKeyHandler("sw-book-next",_=>CycleHeld(1));
  clientTick=api.Event.RegisterGameTickListener(_=>{
   long now=client.World.ElapsedMilliseconds;
   foreach(var (id,motion) in clientMotion.ToArray())
    if(!motion.Opening&&motion.Fraction(now)==0f)clientMotion.Remove(id);
  },1000);
 }
 internal static int Active(ItemStack stack)=>SpellbookSelectionRules.Normalize(stack.Attributes.GetInt(ActiveKey,0));
 internal ItemStack? SelectedSpell(ItemStack? stack){
  if(stack?.Collectible is not Spellbook)return null;
  var bytes=stack.Attributes.GetBytes(Key);
  if(bytes==null||bytes.Length==0)return null;
  var inv=new SpellbookInventory("swbook-read",server!=null?(ICoreAPI)server:client);
  inv.Restore(bytes);
  var spell=inv[Active(stack)].Itemstack;
  return spell?.Collectible is WrittenSpell?spell:null;
 }
 internal bool CanCast(IServerPlayer p)=>!sessions.ContainsKey(p.PlayerUID);
 bool CycleHeld(int delta){
  if(dialog?.IsOpened()==true)return false; // The dialog handles its own bracket events.
  if(client.World.Player?.InventoryManager.ActiveHotbarSlot.Itemstack?.Collectible is not Spellbook)return false;
  cnet.SendPacket(new SpellbookSelection{Delta=delta});return true;
 }
 void Cycle(IServerPlayer p,SpellbookSelection m){
  if(!p.Entity.Alive||m.Delta is not (-1 or 1))return;
  var slot=p.InventoryManager.ActiveHotbarSlot;
  if(slot.Itemstack?.Collectible is not Spellbook)return;
  var stack=slot.Itemstack;
  if(sessions.TryGetValue(p.PlayerUID,out var s)){
   if(!Valid(s)||s.Id!=m.Session)return;
  }else if(!string.IsNullOrEmpty(m.Session))return;
  int selected=SpellbookSelectionRules.Cycle(Active(stack),m.Delta);
  server.ModLoader.GetModSystem<WizardryMod>().StopChannel(p);
  stack.Attributes.SetInt(ActiveKey,selected);slot.MarkDirty();
  snet.SendPacket(new SpellbookSelection{Index=selected,Session=s?.Id??""},p);
  if(s==null){
   var spell=SelectedSpell(stack);
   p.SendMessage(0,$"Spellbook {selected+1}/10: "+(spell==null?"Empty":spell.Collectible.GetHeldItemName(spell)),EnumChatType.Notification);
  }
 }
 internal void CastVisual(IServerPlayer p,ItemSlot slot){
  if(slot.Itemstack?.Collectible is not Spellbook||slot!=p.InventoryManager.ActiveHotbarSlot)return;
  var stack=slot.Itemstack;string id=stack.Attributes.GetString(VisualKey,"");
  if(!Guid.TryParseExact(id,"N",out _)||sessions.Values.Any(other=>other.BookId==id)){
   id=Guid.NewGuid().ToString("N");stack.Attributes.SetString(VisualKey,id);slot.MarkDirty();
  }
  bool alreadyOpen=openBooks.ContainsKey(id);
  openBooks[id]=SpellbookMotion.IdleDeadline(server.World.ElapsedMilliseconds);
  if(!alreadyOpen)snet.BroadcastPacket(new SpellbookVisual{BookId=id,Open=true});
 }
 static bool Valid(Session s)=>s.Player.Entity.Alive&&ReferenceEquals(s.Player.InventoryManager.ActiveHotbarSlot,s.Slot)&&ReferenceEquals(s.Slot.Itemstack,s.Stack);
 void ServerTick(){
  foreach(var s in sessions.Values.ToArray())if(!Valid(s))Close(s.Player);
  long now=server.World.ElapsedMilliseconds;
  foreach(var (id,deadline) in openBooks.ToArray()){
   if(deadline>now)continue;
   openBooks.Remove(id);
   snet.BroadcastPacket(new SpellbookVisual{BookId=id,Open=false});
  }
 }
 void SyncVisuals(IServerPlayer player){
  foreach(var id in openBooks.Keys)
   snet.SendPacket(new SpellbookVisual{BookId=id,Open=true,Instant=true},player);
 }
 void ReceiveVisual(SpellbookVisual m){
  if(!Guid.TryParseExact(m.BookId,"N",out _))return;
  long now=client.World.ElapsedMilliseconds;
  if(!clientMotion.TryGetValue(m.BookId,out var motion))motion=new SpellbookMotion(0,false,now);
  clientMotion[m.BookId]=motion.Retarget(m.Open,now,m.Instant);
 }
 internal int VisualFrame(ItemStack stack){
  string id=stack.Attributes.GetString(VisualKey,"");
  return id.Length>0&&clientMotion.TryGetValue(id,out var motion)?motion.Frame(client.World.ElapsedMilliseconds):0;
 }
 internal void Open(IServerPlayer p,ItemSlot slot){
  if(slot!=p.InventoryManager.ActiveHotbarSlot||slot.Itemstack?.Collectible is not Spellbook)return;
  if(sessions.ContainsKey(p.PlayerUID))return;
  server.ModLoader.GetModSystem<WizardryMod>().StopChannel(p);
  string id=Guid.NewGuid().ToString("N");var inv=new SpellbookInventory("swbook-"+id,server){Viewer=p.PlayerUID};
  var stack=slot.Itemstack;inv.Restore(stack.Attributes.GetBytes(Key)??Array.Empty<byte>());
  string bookId=stack.Attributes.GetString(VisualKey,"");
  // A cloned book must not drive another player's live animation.
  if(!Guid.TryParseExact(bookId,"N",out _)||sessions.Values.Any(other=>other.BookId==bookId)){
   bookId=Guid.NewGuid().ToString("N");
   stack.Attributes.SetString(VisualKey,bookId);slot.MarkDirty();
  }
  var s=new Session(p,slot,stack,inv,id,bookId);sessions[p.PlayerUID]=s;inv.Valid=()=>Valid(s);
  inv.SlotModified+=_=>{stack.Attributes.SetBytes(Key,inv.Snapshot());if(ReferenceEquals(slot.Itemstack,stack))slot.MarkDirty();};
  inv.OnInventoryClosed+=_=>End(s);
  p.InventoryManager.Inventories[inv.InventoryID]=inv;
  snet.SendPacket(new StorageOpen{Session=id,InventoryId=inv.InventoryID,Capacity=10,Contents=inv.Snapshot(),ActiveSlot=Active(stack)},p);p.InventoryManager.OpenInventory(inv);
  if(sessions.TryGetValue(p.PlayerUID,out var active)&&active.Id==id){
   openBooks[bookId]=long.MaxValue;
   snet.BroadcastPacket(new SpellbookVisual{BookId=bookId,Open=true});
  }
 }
 void End(Session s){
  if(!sessions.TryGetValue(s.Player.PlayerUID,out var active)||active.Id!=s.Id)return;
  sessions.Remove(s.Player.PlayerUID);
  if(openBooks.ContainsKey(s.BookId))openBooks[s.BookId]=SpellbookMotion.IdleDeadline(server.World.ElapsedMilliseconds);
  s.Inventory.PutLocked=s.Inventory.TakeLocked=true;s.Inventory.Viewer="";
  if(s.Player.ConnectionState==EnumClientState.Playing)snet.SendPacket(new StorageClose{Session=s.Id},s.Player);
 }
 void Close(IServerPlayer p){if(sessions.TryGetValue(p.PlayerUID,out var s)){p.InventoryManager.CloseInventory(s.Inventory);End(s);}}
 void Receive(StorageOpen m){
  if(m.Capacity!=10||!m.InventoryId.StartsWith("swbook-"))return;
  dialog?.TryClose();dialog?.Dispose();
  var inv=new SpellbookInventory(m.InventoryId,client){Viewer=client.World.Player.PlayerUID};inv.Restore(m.Contents);
  client.World.Player.InventoryManager.Inventories[inv.InventoryID]=inv;current=m.Session;
  dialog=new SpellbookDialog(client,inv,m.ActiveSlot,delta=>cnet.SendPacket(new SpellbookSelection{Session=m.Session,Delta=delta}),()=>cnet.SendPacket(new StorageClose{Session=m.Session}));
  if(!dialog.TryOpen())cnet.SendPacket(new StorageClose{Session=m.Session});
 }
 public override void Dispose(){
  if(server!=null){
   foreach(var s in sessions.Values.ToArray())Close(s.Player);
   server.Event.PlayerDisconnect-=Close;server.Event.PlayerNowPlaying-=SyncVisuals;
   server.Event.UnregisterGameTickListener(tick);openBooks.Clear();
  }
  if(client!=null){client.Event.UnregisterGameTickListener(clientTick);clientMotion.Clear();}
  dialog?.TryClose();dialog?.Dispose();base.Dispose();
 }
}
