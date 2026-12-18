using System.Numerics;
using System.Text.Json;
using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
namespace SyntacticWizardry.Game;
internal sealed class TravelRuntime(ICoreServerAPI api,System.Func<string,BlockPos,bool>? mayEnter=null):IDisposable {
 private const string SaveKey="syntacticwizardry.recallmarks.v1";
 private readonly Dictionary<string,RecallMark> marks=new(StringComparer.Ordinal);
 private readonly HashSet<long> pending=new();
 private readonly HashSet<long> timers=new();
 private readonly CollisionTester collisions=new();
 private bool disposed;
 internal void Load(){
  marks.Clear();var data=api.WorldManager.SaveGame.GetData(SaveKey);if(data==null||data.Length==0)return;
  try{var saved=JsonSerializer.Deserialize<Dictionary<string,RecallMark>>(data);if(saved!=null)foreach(var entry in saved)if(!string.IsNullOrEmpty(entry.Key)&&entry.Value!=null)marks[entry.Key]=entry.Value;}
  catch(JsonException error){api.Logger.Warning("Could not read Wizardry Recall marks: {0}",error.Message);}
 }
 internal void Save(){if(!disposed)api.WorldManager.SaveGame.StoreData(SaveKey,JsonSerializer.SerializeToUtf8Bytes(marks));}
 internal RecallMark? GetMark(string owner)=>marks.GetValueOrDefault(owner);
 internal bool Mark(string owner,int dimension,ShapeResolution area){
  var hit=MarkRules.Surface(area,v=>{var p=new BlockPos(v.X,v.Y,v.Z,dimension);return api.World.BlockAccessor.IsValidPos(p)&&api.World.BlockAccessor.GetChunkAtBlockPos(p)!=null&&api.World.BlockAccessor.GetBlock(p).Id!=0;});
  if(hit==null){Notify(owner,"Mark needs a block surface.");return false;}
  var mark=new RecallMark(dimension,hit.X,hit.Y+1,hit.Z);var destination=new BlockPos(mark.X,mark.Y,mark.Z,dimension);
  if(!api.World.BlockAccessor.IsValidPos(destination)){Notify(owner,"That surface is outside the world.");return false;}
  marks[owner]=mark;Save();Notify(owner,$"Mark saved above the surface at {mark.X}, {mark.Y}, {mark.Z}.");return true;
 }
 internal float Siphon(Entity caster,Entity target,SiphonResource resource,bool send,int potence){
  if(!caster.Alive||!target.Alive||caster.EntityId==target.EntityId)return 0;
  var victim=send?caster:target;var recipient=send?target:caster;
  var health=victim.GetBehavior<EntityBehaviorHealth>();if(health==null)return 0;
  float before=health.Health;
  bool applied=victim.ReceiveDamage(new DamageSource{Source=EnumDamageSource.Player,SourceEntity=caster,CauseEntity=caster,Type=EnumDamageType.BluntAttack,KnockbackStrength=0},SiphonRules.RequestedDamage(potence));
  float actual=applied?Math.Max(0,before-health.Health):0;float gain=SiphonRules.Gain(actual,resource);
  if(gain<=0)return 0;
  if(resource==SiphonResource.Mana)api.ModLoader.GetModSystem<WizardryMod>().AddMana(recipient,gain);
  else if(recipient.Alive)recipient.ReceiveDamage(new DamageSource{Source=EnumDamageSource.Internal,Type=EnumDamageType.Heal},gain);
  return actual;
 }
 internal int Teleport(IPlayer owner,ShapeResolution area,TeleportMode mode,int potence,bool caster){
  if(!owner.Entity.Alive)return 0;
  var adapter=new WorldAdapter(api,owner);
  var ids=caster?new[]{owner.Entity.EntityId}:area.DirectEntity is long direct?new[]{direct}:adapter.LivingIn(area.Voxels);
  int count=0;
  foreach(long id in ids.Distinct().ToArray()){
   if(!caster&&!adapter.CanTeleport(id))continue;
   var target=api.World.GetEntityById(id);if(target==null||!target.Alive)continue;
   if(Request(owner.PlayerUID,owner.Entity,target,area,mode,potence))count++;
  }
  return count;
 }
 // Exposed internally for integration tests without inventing a network player.
 internal bool Request(string owner,Entity caster,Entity target,ShapeResolution area,TeleportMode mode,int potence){
  if(disposed||!caster.Alive||!target.Alive||target.Teleporting||pending.Contains(target.EntityId))return false;
  var candidates=Candidates(owner,caster,target,area,mode,potence).Where(p=>WithinWorld(target,p)).ToList();
  if(candidates.Count==0)return false;
  var needed=new HashSet<(int X,int Z,int Dimension)>();
  foreach(var candidate in candidates){
   var b=target.CollisionBox;
   for(int x=(int)Math.Floor((candidate.X+b.X1)/32);x<=(int)Math.Floor((candidate.X+b.X2)/32);x++)
    for(int z=(int)Math.Floor((candidate.Z+b.Z1)/32);z<=(int)Math.Floor((candidate.Z+b.Z2)/32);z++)needed.Add((x,z,candidate.Dimension));
  }
  pending.Add(target.EntityId);
  long timeout=0;timeout=api.Event.RegisterCallback(_=>{timers.Remove(timeout);if(pending.Remove(target.EntityId))Notify(owner,"Teleport timed out while loading its destination.");},10000);timers.Add(timeout);
  bool completed=false;int remaining=needed.Count;
  void Finish(){
   if(disposed||completed||!pending.Contains(target.EntityId))return;
   completed=true;
   try{
   if(!caster.Alive||!target.Alive){Release();return;}
   EntityPos? destination=null;string? reason=null;
   foreach(var candidate in candidates){var rejection=CheckFit(owner,target,candidate,mode==TeleportMode.Home);if(rejection==null){destination=candidate;break;}reason??=rejection;}
   if(destination==null){Release();Notify(owner,"Teleport blocked: "+(reason??"no clear destination")+".");return;}
   if(target is EntityAgent agent&&agent.MountedOn!=null&&!agent.TryUnmount()){Release();Notify(owner,"Cannot Teleport while mounted.");return;}
   api.ModLoader.GetModSystem<EffectsRuntime>().CancelTravel(target);
   // Native teleport handles player chunk synchronization and dimension coordinates.
   target.TeleportTo(destination,()=>{
    target.Pos.Motion.Set(0,0,0);target.PositionBeforeFalling.Set(target.Pos.X,target.Pos.InternalY,target.Pos.Z);Release();
   });
   }catch(Exception error){Release();api.Logger.Error("Wizardry Teleport destination check failed: {0}",error);Notify(owner,"Teleport failed while checking its destination; details are in the server log.");}
  }
  void Release(){pending.Remove(target.EntityId);timers.Remove(timeout);api.Event.UnregisterCallback(timeout);}
  void Ready(){api.Event.EnqueueMainThreadTask(()=>{if(--remaining==0)Finish();},"sw-teleport-loaded");}
  try{
   foreach(var column in needed){
    if(column.Dimension==0)api.WorldManager.LoadChunkColumnPriority(column.X,column.Z,new ChunkLoadOptions{OnLoaded=Ready});
    else{api.WorldManager.LoadChunkColumnForDimension(column.X,column.Z,column.Dimension);Ready();}
   }
  }catch(Exception error){completed=true;Release();api.Logger.Warning("Wizardry Teleport could not load its destination: {0}",error.Message);Notify(owner,"Teleport could not load its destination.");return false;}
  if(remaining==0)Finish();
  return true;
 }
 private List<EntityPos> Candidates(string owner,Entity caster,Entity target,ShapeResolution area,TeleportMode mode,int potence){
  EntityPos At(double x,double y,double z,int dimension)=>new EntityPos(x,y,z,target.Pos.Yaw,target.Pos.Pitch,target.Pos.Roll){Dimension=dimension};
  if(mode==TeleportMode.Recall){
   var mark=GetMark(owner);if(mark==null){Notify(owner,"No Mark saved. Cast Mark on a surface first.");return new();}
   return new(){At(mark.X+.5,mark.Y,mark.Z+.5,mark.Dimension)};
  }
  if(mode==TeleportMode.Home){
   if(target is not EntityPlayer ep||ep.Player is not IServerPlayer player){Notify(owner,"Home only works on players.");return new();}
   var result=new List<EntityPos>();var spawn=player.GetSpawnPosition(false);
   if(spawn!=null)result.AddRange(TeleportRules.GroundOffsets(3).Select(v=>At(Math.Floor(spawn.X)+v.X+.5,Math.Floor(spawn.Y)+v.Y,Math.Floor(spawn.Z)+v.Z+.5,spawn.Dimension)));
   var worldSpawn=api.World.DefaultSpawnPosition;
   result.AddRange(TeleportRules.GroundOffsets(10).Select(v=>At(Math.Floor(worldSpawn.X)+v.X+.5,Math.Floor(worldSpawn.Y)+v.Y,Math.Floor(worldSpawn.Z)+v.Z+.5,worldSpawn.Dimension)));
   return result.DistinctBy(p=>(p.X,p.Y,p.Z,p.Dimension)).ToList();
  }
  var direction=area.Forward;
  if(direction.LengthSquared()<1e-8){var look=caster.Pos.GetViewVector();direction=new(look.X,look.Y,look.Z);}
  var offsets=mode==TeleportMode.Blink?TeleportRules.BlinkOffsets(potence,api.World.Rand):TeleportRules.DirectionalOffsets(direction,potence);
  return offsets.Select(v=>At(target.Pos.X+v.X,target.Pos.Y+v.Y,target.Pos.Z+v.Z,target.Pos.Dimension)).ToList();
 }
 private bool WithinWorld(Entity target,EntityPos p){
  var b=target.CollisionBox;if(b==null)return false;
  var lo=new BlockPos((int)Math.Floor(p.X+b.X1),(int)Math.Floor(p.Y+b.Y1),(int)Math.Floor(p.Z+b.Z1),p.Dimension);
  var hi=new BlockPos((int)Math.Ceiling(p.X+b.X2)-1,(int)Math.Ceiling(p.Y+b.Y2)-1,(int)Math.Ceiling(p.Z+b.Z2)-1,p.Dimension);
  return api.World.BlockAccessor.IsValidPos(lo)&&api.World.BlockAccessor.IsValidPos(hi);
 }
 internal static bool HasTraversalAccess(IPlayer player,IEnumerable<LandClaim>? claims)=>
  TeleportRules.CanTraverse(claims?.Select(claim=>(claim.AllowTraverseEveryone,!claim.AllowTraverseEveryone&&claim.TestPlayerAccess(player,EnumBlockAccessFlags.Traverse)!=EnumPlayerAccessResult.Denied)));
 internal bool CanFit(string owner,Entity target,EntityPos destination,bool ground=false)=>CheckFit(owner,target,destination,ground)==null;
 private string? CheckFit(string owner,Entity target,EntityPos destination,bool ground){
  if(target.CollisionBox==null)return "the target has no collision bounds";
  var b=target.CollisionBox;
  int x0=(int)Math.Floor(destination.X+b.X1),x1=(int)Math.Ceiling(destination.X+b.X2)-1;
  int y0=(int)Math.Floor(destination.Y+b.Y1),y1=(int)Math.Ceiling(destination.Y+b.Y2)-1;
  int z0=(int)Math.Floor(destination.Z+b.Z1),z1=(int)Math.Ceiling(destination.Z+b.Z2)-1;
  var player=api.World.PlayerByUid(owner);
  for(int x=x0;x<=x1;x++)for(int y=y0;y<=y1;y++)for(int z=z0;z<=z1;z++){
   var p=new BlockPos(x,y,z,destination.Dimension);
   if(!api.World.BlockAccessor.IsValidPos(p))return "the destination is outside the world";
   if(api.World.BlockAccessor.GetChunkAtBlockPos(p)==null)return "the destination has not loaded";
   if(mayEnter!=null){if(!mayEnter(owner,p))return "entry is denied at the destination";}
   else{
    if(player==null)return "the caster is no longer available";
    // TestAccess accepts only Use / BuildOrBreak in VS 1.22; Traverse is routed
    // through block editing and can reject a perfectly walkable destination.
    var claims=api.World.Claims.Get(p);
    if(!HasTraversalAccess(player,claims))return "the destination claim denies entry";
   }
  }
  var position=new Vec3d(destination.X,destination.InternalY,destination.Z);
  if(collisions.IsColliding(api.World.BlockAccessor,b,position,false))return "the destination intersects solid terrain";
  if(ground){var below=position.AddCopy(0,-.05,0);if(!collisions.IsColliding(api.World.BlockAccessor,b,below,false))return "there is no supporting ground";}
  var box=new MoveBox(destination.X+b.X1,destination.Y+b.Y1,destination.Z+b.Z1,destination.X+b.X2,destination.Y+b.Y2,destination.Z+b.Z2);
  foreach(var other in api.World.GetEntitiesAround(new Vec3d(destination.X,destination.Y,destination.Z),Math.Max(4,b.Width+4),Math.Max(4,b.Height+4))){
   if(other.EntityId==target.EntityId||other is not EntityAgent||!other.Alive||other.Pos.Dimension!=destination.Dimension||other.CollisionBox==null)continue;
   var p=other.Pos;var q=other.CollisionBox;
   if(box.Intersects(new(p.X+q.X1,p.Y+q.Y1,p.Z+q.Z1,p.X+q.X2,p.Y+q.Y2,p.Z+q.Z2)))return "another creature occupies the destination";
  }
  return null;
 }
 private void Notify(string owner,string message){if(api.World.PlayerByUid(owner) is IServerPlayer player)player.SendMessage(0,"[Wizardry] "+message,EnumChatType.Notification);}
 public void Dispose(){disposed=true;foreach(long timer in timers)api.Event.UnregisterCallback(timer);timers.Clear();pending.Clear();}
}
