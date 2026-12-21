using System.Text.Json;
using ProtoBuf;
using SyntacticWizardry.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
namespace SyntacticWizardry.Game;
[ProtoContract] public sealed class StorageOpen {
 [ProtoMember(1)] public string Session {get;set;}="";
 [ProtoMember(2)] public string InventoryId {get;set;}="";
 [ProtoMember(3)] public string OwnerName {get;set;}="";
 [ProtoMember(4)] public int Capacity {get;set;}
 [ProtoMember(5)] public byte[] Contents {get;set;}=Array.Empty<byte>();
 [ProtoMember(6)] public int ActiveSlot {get;set;}
}
[ProtoContract] public sealed class StorageClose { [ProtoMember(1)] public string Session {get;set;}=""; }
internal sealed class DimensionalInventory:InventoryGeneric {
 internal int Capacity=100;internal string Viewer="";
 public DimensionalInventory(string id,ICoreAPI api):base(100,id,api){PutLocked=TakeLocked=true;}
 public override int Count=>Math.Min(Capacity,slots?.Length??0);
 public override bool CanPlayerAccess(IPlayer player,Vintagestory.API.Common.Entities.EntityPos position)=>player.PlayerUID==Viewer&&player.Entity.Alive;
 public override void OnOwningEntityDeath(Vec3d pos) { }
 public override void ResolveBlocksOrItems(){int cap=Capacity;Capacity=100;try{base.ResolveBlocksOrItems();}finally{Capacity=cap;}}
 internal byte[] Snapshot(){var tree=new TreeAttribute();ToTreeAttributes(tree);return tree.ToBytes();}
 internal void Restore(byte[] bytes){var tree=TreeAttribute.CreateFromBytes(bytes);if(tree.GetInt("qslots") is <0 or >100)throw new FormatException("Invalid dimensional inventory size");FromTreeAttributes(tree);ResolveBlocksOrItems();}
}
public sealed class StorageRuntime:ModSystem {
 private const string SaveKey="syntacticwizardry.storage.v1";
 private ICoreServerAPI? server;private ICoreClientAPI? client;private IServerNetworkChannel? snet;private IClientNetworkChannel? cnet;
 private Dictionary<string,byte[]> saved=new(StringComparer.Ordinal);
 private sealed record Session(string Id,string Owner,IServerPlayer Viewer,DimensionalInventory Inventory);
 private readonly Dictionary<string,Session> viewers=new();private readonly Dictionary<string,Session> owners=new();
 private StorageDialog? dialog;private string clientSession="";
 public override void StartServerSide(ICoreServerAPI api){
  server=api;snet=api.Network.RegisterChannel("sw-storage").RegisterMessageType<StorageOpen>().RegisterMessageType<StorageClose>().SetMessageHandler<StorageClose>((p,m)=>api.Event.EnqueueMainThreadTask(()=>{if(viewers.TryGetValue(p.PlayerUID,out var s)&&s.Id==m.Session)Close(p);},"sw-storage-close"));
  api.Event.SaveGameLoaded+=Load;api.Event.GameWorldSave+=Save;api.Event.PlayerDisconnect+=Close;api.Event.OnEntityDeath+=Death;
 }
 public override void StartClientSide(ICoreClientAPI api){
  client=api;cnet=api.Network.RegisterChannel("sw-storage").RegisterMessageType<StorageOpen>().RegisterMessageType<StorageClose>().SetMessageHandler<StorageOpen>(m=>api.Event.EnqueueMainThreadTask(()=>Receive(m),"sw-storage-open")).SetMessageHandler<StorageClose>(m=>api.Event.EnqueueMainThreadTask(()=>{if(clientSession==m.Session){dialog?.TryClose();clientSession="";}},"sw-storage-server-close"));
 }
 internal void Load(){saved.Clear();var data=server!.WorldManager.SaveGame.GetData(SaveKey);if(data==null||data.Length==0)return;try{saved=JsonSerializer.Deserialize<Dictionary<string,byte[]>>(data)??new();}catch(JsonException e){server.Logger.Error("Could not load Dimensional Storage: {0}",e);}}
 internal void Save()=>server!.WorldManager.SaveGame.StoreData(SaveKey,JsonSerializer.SerializeToUtf8Bytes(saved));
 internal DimensionalInventory CreateInventory(string owner,string id){
  var inv=new DimensionalInventory(id,server!);
  if(saved.TryGetValue(owner,out var data))inv.Restore(data);
  inv.SlotModified+=_=>SaveInventory(owner,inv);
  inv.OnInventoryClosed+=p=>{if(viewers.TryGetValue(p.PlayerUID,out var s)&&ReferenceEquals(s.Inventory,inv))End(s);};
  return inv;
 }
 internal void SaveInventory(string owner,DimensionalInventory inventory){saved[owner]=inventory.Snapshot();Save();}
 internal int Open(IPlayer caller,ShapeResolution area,int potence,bool caster){
  if(caller is not IServerPlayer viewer||!viewer.Entity.Alive)return 0;
  IPlayer? target=caster?caller:area.DirectEntity is long id&&(server!.World.GetEntityById(id) is EntityPlayer e)&&e.Alive?e.Player:null;
  if(target==null){viewer.SendMessage(0,"[Wizardry] Storage needs a player target, or no Target to open your own store.",EnumChatType.Notification);return 0;}
  int capacity=SupportRules.StorageCapacity(potence);
  if(owners.TryGetValue(target.PlayerUID,out var existing)&&existing.Viewer.PlayerUID!=viewer.PlayerUID){viewer.SendMessage(0,"[Wizardry] That dimensional store is already open.",EnumChatType.Notification);return 0;}
  if(viewers.TryGetValue(viewer.PlayerUID,out var current)&&current.Owner==target.PlayerUID&&current.Inventory.Capacity==capacity)return 1;
  Close(viewer);
  string sessionId=Guid.NewGuid().ToString("N");var inv=CreateInventory(target.PlayerUID,"swstorage-"+sessionId);inv.Capacity=capacity;inv.Viewer=viewer.PlayerUID;inv.PutLocked=inv.TakeLocked=false;
  var session=new Session(sessionId,target.PlayerUID,viewer,inv);viewers[viewer.PlayerUID]=session;owners[target.PlayerUID]=session;
  viewer.InventoryManager.Inventories[inv.InventoryID]=inv;
  snet!.SendPacket(new StorageOpen{Session=sessionId,InventoryId=inv.InventoryID,OwnerName=target.PlayerName,Capacity=capacity,Contents=inv.Snapshot()},viewer);
  viewer.InventoryManager.OpenInventory(inv);return 1;
 }
 private void End(Session session){
  if(!viewers.TryGetValue(session.Viewer.PlayerUID,out var active)||active.Id!=session.Id)return;
  SaveInventory(session.Owner,session.Inventory);viewers.Remove(session.Viewer.PlayerUID);owners.Remove(session.Owner);session.Inventory.Viewer="";session.Inventory.PutLocked=session.Inventory.TakeLocked=true;if(session.Viewer.ConnectionState==EnumClientState.Playing)snet!.SendPacket(new StorageClose{Session=session.Id},session.Viewer);
 }
 private void Close(IServerPlayer player){if(viewers.TryGetValue(player.PlayerUID,out var s)){player.InventoryManager.CloseInventory(s.Inventory);End(s);}}
 private void Death(Vintagestory.API.Common.Entities.Entity entity,DamageSource source){if(entity is EntityPlayer e&&e.Player is IServerPlayer player)Close(player);}
 private void Receive(StorageOpen message){
  if(message.Capacity is <10 or >100||message.Capacity%10!=0||message.Contents.Length>2_000_000||!message.InventoryId.StartsWith("swstorage-",StringComparison.Ordinal))return;
  dialog?.TryClose();dialog?.Dispose();
  var inv=new DimensionalInventory(message.InventoryId,client!){Capacity=message.Capacity,Viewer=client!.World.Player.PlayerUID,PutLocked=false,TakeLocked=false};inv.Restore(message.Contents);
  client.World.Player.InventoryManager.Inventories[inv.InventoryID]=inv;
  clientSession=message.Session;dialog=new StorageDialog(client,inv,message.OwnerName,()=>cnet!.SendPacket(new StorageClose{Session=message.Session}));dialog.TryOpen();
 }
 public override void Dispose(){
  dialog?.TryClose();dialog?.Dispose();
  if(server!=null){foreach(var session in viewers.Values.ToArray())Close(session.Viewer);server.Event.SaveGameLoaded-=Load;server.Event.GameWorldSave-=Save;server.Event.PlayerDisconnect-=Close;server.Event.OnEntityDeath-=Death;}
  base.Dispose();
 }
}
