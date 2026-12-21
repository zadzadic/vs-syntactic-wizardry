using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Server;
using Vintagestory.API.Datastructures;
using ProtoBuf;
namespace SyntacticWizardry.Game;
public sealed class Spellbook:Item {
 public override void OnHeldInteractStart(ItemSlot slot,EntityAgent byEntity,BlockSelection blockSel,EntitySelection entitySel,bool firstEvent,ref EnumHandHandling handHandling){
  if(!byEntity.Controls.CtrlKey)return;
  handHandling=EnumHandHandling.PreventDefault;
  if(firstEvent&&byEntity is EntityPlayer ep&&ep.Player is IServerPlayer p)api.ModLoader.GetModSystem<SpellbookRuntime>().Open(p,slot);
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
 readonly SpellbookInventory inv;readonly Action closed;
 public override string ToggleKeyCombinationCode=>null!;
 public override bool UnregisterOnClose=>true;
 public SpellbookDialog(ICoreClientAPI api,SpellbookInventory inv,Action closed):base(api){
 this.inv=inv;this.closed=closed;
 var grid=ElementStdBounds.SlotGrid(EnumDialogArea.None,20,45,5,2);
 SingleComposer=api.Gui.CreateCompo("sw-spellbook",ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle)).AddShadedDialogBG(ElementBounds.Fixed(0,0,grid.fixedWidth+40,grid.fixedHeight+65)).AddDialogTitleBar("Spellbook",()=>TryClose()).AddItemSlotGrid(inv,packet=>api.Network.SendPacketClient(packet),5,Enumerable.Range(0,10).ToArray(),grid,"book-grid").Compose();
 }
 public override void OnGuiOpened(){base.OnGuiOpened();var packet=capi.World.Player.InventoryManager.OpenInventory(inv);if(packet!=null)capi.Network.SendPacketClient(packet);}
 public override void OnGuiClosed(){capi.World.Player.InventoryManager.CloseInventoryAndSync(inv);closed();base.OnGuiClosed();}
}
public sealed class SpellbookRuntime:ModSystem {
 const string Key="swbookcontents";
 ICoreServerAPI server=null!;ICoreClientAPI client=null!;IServerNetworkChannel snet=null!;IClientNetworkChannel cnet=null!;
 sealed record Session(IServerPlayer Player,ItemSlot Slot,ItemStack Stack,SpellbookInventory Inventory,string Id);
 readonly Dictionary<string,Session> sessions=new();SpellbookDialog? dialog;string current="";long tick;
 public override void StartServerSide(ICoreServerAPI api){server=api;snet=api.Network.RegisterChannel("sw-book").RegisterMessageType<StorageOpen>().RegisterMessageType<StorageClose>().SetMessageHandler<StorageClose>((p,m)=>api.Event.EnqueueMainThreadTask(()=>{if(sessions.TryGetValue(p.PlayerUID,out var s)&&s.Id==m.Session)Close(p);},"sw-book-close"));api.Event.PlayerDisconnect+=Close;tick=api.Event.RegisterGameTickListener(_=>{foreach(var s in sessions.Values.ToArray())if(!Valid(s))Close(s.Player);},100);}
 public override void StartClientSide(ICoreClientAPI api){client=api;cnet=api.Network.RegisterChannel("sw-book").RegisterMessageType<StorageOpen>().RegisterMessageType<StorageClose>().SetMessageHandler<StorageOpen>(m=>api.Event.EnqueueMainThreadTask(()=>Receive(m),"sw-book-open")).SetMessageHandler<StorageClose>(m=>api.Event.EnqueueMainThreadTask(()=>{if(current==m.Session)dialog?.TryClose();},"sw-book-close"));}
 static bool Valid(Session s)=>s.Player.Entity.Alive&&ReferenceEquals(s.Player.InventoryManager.ActiveHotbarSlot,s.Slot)&&ReferenceEquals(s.Slot.Itemstack,s.Stack);
 internal void Open(IServerPlayer p,ItemSlot slot){
 if(slot!=p.InventoryManager.ActiveHotbarSlot||slot.Itemstack?.Collectible is not Spellbook)return;
 if(sessions.ContainsKey(p.PlayerUID))return;
 string id=Guid.NewGuid().ToString("N");var inv=new SpellbookInventory("swbook-"+id,server){Viewer=p.PlayerUID};
 var stack=slot.Itemstack;inv.Restore(stack.Attributes.GetBytes(Key)??Array.Empty<byte>());
 var s=new Session(p,slot,stack,inv,id);sessions[p.PlayerUID]=s;inv.Valid=()=>Valid(s);
 inv.SlotModified+=_=>{stack.Attributes.SetBytes(Key,inv.Snapshot());if(ReferenceEquals(slot.Itemstack,stack))slot.MarkDirty();};
 inv.OnInventoryClosed+=_=>End(s);
 p.InventoryManager.Inventories[inv.InventoryID]=inv;
 snet.SendPacket(new StorageOpen{Session=id,InventoryId=inv.InventoryID,Capacity=10,Contents=inv.Snapshot()},p);p.InventoryManager.OpenInventory(inv);
 }
 void End(Session s){if(!sessions.Remove(s.Player.PlayerUID))return;s.Inventory.PutLocked=s.Inventory.TakeLocked=true;s.Inventory.Viewer="";if(s.Player.ConnectionState==EnumClientState.Playing)snet.SendPacket(new StorageClose{Session=s.Id},s.Player);}
 void Close(IServerPlayer p){if(sessions.TryGetValue(p.PlayerUID,out var s)){p.InventoryManager.CloseInventory(s.Inventory);End(s);}}
 void Receive(StorageOpen m){if(m.Capacity!=10||!m.InventoryId.StartsWith("swbook-"))return;dialog?.TryClose();dialog?.Dispose();var inv=new SpellbookInventory(m.InventoryId,client){Viewer=client.World.Player.PlayerUID};inv.Restore(m.Contents);client.World.Player.InventoryManager.Inventories[inv.InventoryID]=inv;current=m.Session;dialog=new SpellbookDialog(client,inv,()=>cnet.SendPacket(new StorageClose{Session=m.Session}));dialog.TryOpen();}
 public override void Dispose(){if(server!=null){foreach(var s in sessions.Values.ToArray())Close(s.Player);server.Event.PlayerDisconnect-=Close;server.Event.UnregisterGameTickListener(tick);}dialog?.TryClose();dialog?.Dispose();base.Dispose();}
}
