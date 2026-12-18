using System.Numerics;
using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
namespace SyntacticWizardry.Game;
public sealed class DeliveryRuntime:ModSystem {
 private ICoreServerAPI server=null!;private long listener;
 private sealed class Flight(string id,IPlayer owner,EntitySpellMissile entity,SyntacticWizardry.Core.ExecutionContext context,Action<ShapeResolution> impact){
  public string Id=id;public IPlayer Owner=owner;public Entity Caster=owner.Entity;public EntitySpellMissile Entity=entity;public SyntacticWizardry.Core.ExecutionContext Context=context;public Action<ShapeResolution> Impact=impact;
  public Vector3 Direction=SpatialGeometry.Unit(context.Parent.Forward,Vector3.UnitZ);public float Remaining=DeliveryRules.MissileRange;public long Last,Deadline;
  public bool InitialHoming;public bool Chain;public int Extra;public bool Inward;public long Home,LastTarget;public readonly HashSet<long> Struck=new();
 }
 private readonly Dictionary<string,Flight> flights=new();
 public override void Start(ICoreAPI api)=>api.RegisterEntity("WizardryMissile",typeof(EntitySpellMissile));
 public override void StartServerSide(ICoreServerAPI api){server=api;listener=api.Event.RegisterGameTickListener(Tick,20);api.Event.PlayerDisconnect+=Disconnect;}
 internal bool Owns(EntitySpellMissile entity)=>flights.ContainsKey(entity.Attributes.GetString("swMissile",""));
 internal bool Launch(IPlayer owner,SyntacticWizardry.Core.ExecutionContext context,Action<ShapeResolution> impact)=>StartFlight(owner,context,impact,false,0,false);
 internal bool LaunchChain(IPlayer owner,SyntacticWizardry.Core.ExecutionContext context,int potence,bool inward,Action<ShapeResolution> impact)=>StartFlight(owner,context,impact,true,ChainRules.ExtraTargets(potence),inward);
 private bool StartFlight(IPlayer owner,SyntacticWizardry.Core.ExecutionContext context,Action<ShapeResolution> impact,bool chain,int extra,bool inward){
  if(server==null||!owner.Entity.Alive)return false;
  string kind=chain?"Chain":"Missile";
  if(flights.Count>=128||flights.Values.Count(f=>f.Owner.PlayerUID==owner.PlayerUID)>=16){if(owner is IServerPlayer player)player.SendMessage(0,$"{kind}: limit of 16 per caster and 128 per server.",EnumChatType.Notification);return false;}
  var e=(EntitySpellMissile)server.World.ClassRegistry.CreateEntity(server.World.GetEntityType(new AssetLocation("syntacticwizardry:missile")));
  var p=context.Parent.Origin;e.Pos.SetPos(p.X,p.Y,p.Z);e.Pos.Dimension=owner.Entity.Pos.Dimension;
  string id=Guid.NewGuid().ToString("N");e.Attributes.SetString("swMissile",id);
  var f=new Flight(id,owner,e,context,impact){Chain=chain,Extra=extra,Inward=inward,Last=server.World.ElapsedMilliseconds,Deadline=server.World.ElapsedMilliseconds+5000};
  if(HomingRules.Attached(context.Spell,context.Cell)){f.InitialHoming=true;f.Home=Acquire(f,p);}
  flights.Add(id,f);try{server.World.SpawnEntity(e);}catch{flights.Remove(id);throw;}return true;
 }
 private bool Loaded(Flight f,Vector3 from,Vector3 to){
  float distance=Vector3.Distance(from,to);int steps=Math.Max(1,(int)Math.Ceiling(distance/.25f));
  for(int i=0;i<=steps;i++){var p=Vector3.Lerp(from,to,i/(float)steps);var b=new BlockPos((int)Math.Floor(p.X),(int)Math.Floor(p.Y),(int)Math.Floor(p.Z),f.Entity.Pos.Dimension);if(!server.World.BlockAccessor.IsValidPos(b)||server.World.BlockAccessor.GetChunkAtBlockPos(b)==null)return false;}return true;
 }
 private void Remove(Flight f){flights.Remove(f.Id);if(f.Entity.Alive)f.Entity.Die(EnumDespawnReason.Removed);}
 private void Disconnect(IServerPlayer player){foreach(var f in flights.Values.Where(f=>f.Owner.PlayerUID==player.PlayerUID).ToArray())Remove(f);}
 private static Vector3 Center(Entity e){
  var b=e.SelectionBox??e.CollisionBox;
  if(b==null)return new((float)e.Pos.X,(float)e.Pos.Y,(float)e.Pos.Z);
  return new((float)(e.Pos.X+(b.X1+b.X2)*.5),(float)(e.Pos.Y+(b.Y1+b.Y2)*.5),(float)(e.Pos.Z+(b.Z1+b.Z2)*.5));
 }
 private bool ValidTarget(Flight f,Entity? e)=>e is EntityAgent agent&&agent.Alive&&agent.IsInteractable&&agent.EntityId!=f.Caster.EntityId&&agent.Pos.Dimension==f.Entity.Pos.Dimension&&(agent.SelectionBox??agent.CollisionBox)!=null&&f.Context.AcceptsContinuation(agent.EntityId);
 private long Acquire(Flight f,Vector3 origin){
  long selected=(f.Context.World as WorldAdapter)?.SelectedTarget??0;
  if(selected!=0&&ValidTarget(f,server.World.GetEntityById(selected)))return selected;
  double offset=f.Caster.Pos.InternalY-f.Caster.Pos.Y;
  return HomingRules.Choose(origin,DeliveryRules.MissileRange,server.World.GetEntitiesAround(new Vec3d(origin.X,origin.Y+offset,origin.Z),DeliveryRules.MissileRange+4,DeliveryRules.MissileRange+4).Where(e=>e is not EntityPlayer&&ValidTarget(f,e)).Select(e=>(e.EntityId,Center(e))));
 }
 private long NextTarget(Flight f,Vector3 origin,long exclude){
  double offset=f.Caster.Pos.InternalY-f.Caster.Pos.Y;
  var center=new Vec3d(origin.X,origin.Y+offset,origin.Z);
  var candidates=new List<ChainCandidate>();
  foreach(var entity in server.World.GetEntitiesAround(center,ChainRules.HopRange+4,16)){
   if(entity is not EntityAgent agent||!agent.Alive||agent.EntityId==f.Owner.Entity.EntityId||agent.EntityId==exclude||agent.Pos.Dimension!=f.Entity.Pos.Dimension||!agent.IsInteractable)continue;
   if((agent.SelectionBox??agent.CollisionBox)==null)continue;
   candidates.Add(new(agent.EntityId,Center(agent)));
  }
  return ChainRules.Choose(origin,candidates,f.Struck)?.Id??0;
 }
 private void HandleHit(Flight f,DeliveryHit hit,long now){
  var direct=hit.Resolution.DirectEntity is long id?server.World.GetEntityById(id):null;
  var origin=direct!=null?Center(direct):hit.Resolution.Origin;
  if(direct!=null){f.Struck.Add(direct.EntityId);f.LastTarget=direct.EntityId;}
  f.Entity.Pos.SetPos(hit.Point.X,hit.Point.Y,hit.Point.Z);f.Entity.Pos.Motion.Set(0,0,0);
  f.Impact(hit.Resolution);
  if(f.Chain&&direct!=null&&f.Extra>0){
   long next=NextTarget(f,origin,direct.EntityId);
   if(next!=0){f.Extra--;f.InitialHoming=false;f.Home=next;f.Last=now;f.Deadline=now+5000;return;}
  }
  Remove(f);
 }
 private bool TickHome(Flight f,long now){
  var target=server.World.GetEntityById(f.Home);
  if(target is not EntityAgent agent||!agent.Alive||agent.Pos.Dimension!=f.Entity.Pos.Dimension||f.InitialHoming&&!ValidTarget(f,agent)){if(f.InitialHoming){f.Home=0;return true;}Remove(f);return false;}
  var from=new Vector3((float)f.Entity.Pos.X,(float)f.Entity.Pos.Y,(float)f.Entity.Pos.Z);
  var targetCenter=Center(agent);var delta=targetCenter-from;float length=delta.Length();
  float step=Math.Min(length,(now-f.Last)*.001f*DeliveryRules.MissileSpeed);if(f.InitialHoming)step=Math.Min(step,f.Remaining);f.Last=now;if(step<=0)return true;
  var direction=length>1e-4f?delta/length:SpatialGeometry.Unit(f.Direction,Vector3.UnitZ);
  var to=from+direction*step;
  var hit=DeliveryTrace.Trace(server,f.Owner,f.Context.Parent with {Origin=from,Forward=direction},TargetMode.All,step+1e-4f,false,f.Chain?f.Inward:new MissileDefinition().Value(f.Context.Cell,"impact_direction")==1,f.LastTarget);
  if(hit==null&&length<=step+1e-3f)hit=new(DeliveryRules.Entity(targetCenter,direction,agent.EntityId),targetCenter);
  if(!Loaded(f,from,hit?.Point??to)){Remove(f);return false;}
  if(hit!=null){HandleHit(f,hit,now);return true;}
  if(f.InitialHoming){f.Remaining-=step;if(f.Remaining<=.0001f){Remove(f);return false;}}f.Direction=direction;f.Entity.Pos.SetPos(to.X,to.Y,to.Z);f.Entity.Pos.Motion.Set(direction.X*DeliveryRules.MissileSpeed/60,direction.Y*DeliveryRules.MissileSpeed/60,direction.Z*DeliveryRules.MissileSpeed/60);
  return true;
 }
 private void Tick(float dt){
  long now=server.World.ElapsedMilliseconds;
  foreach(var f in flights.Values.ToArray()){
   var e=f.Entity;
   if(!e.Alive||!f.Caster.Alive||!ReferenceEquals(f.Owner.Entity,f.Caster)||f.Caster.Pos.Dimension!=e.Pos.Dimension||now>=f.Deadline||f.Owner is IServerPlayer player&&player.ConnectionState!=EnumClientState.Playing){Remove(f);continue;}
   try{
    if(f.Home!=0){TickHome(f,now);continue;}
    float distance=Math.Min(f.Remaining,(now-f.Last)*.001f*DeliveryRules.MissileSpeed);f.Last=now;if(distance<=0)continue;
    var from=new Vector3((float)e.Pos.X,(float)e.Pos.Y,(float)e.Pos.Z);var to=from+f.Direction*distance;
    bool inward=f.Chain?f.Inward:new MissileDefinition().Value(f.Context.Cell,"impact_direction")==1;
    var hit=DeliveryTrace.Trace(server,f.Owner,f.Context.Parent with {Origin=from,Forward=f.Direction},TargetMode.All,distance,false,inward);
    if(!Loaded(f,from,hit?.Point??to)){Remove(f);continue;}
    if(hit!=null){HandleHit(f,hit,now);continue;}
    e.Pos.SetPos(to.X,to.Y,to.Z);e.Pos.Motion.Set(f.Direction.X*DeliveryRules.MissileSpeed/60,f.Direction.Y*DeliveryRules.MissileSpeed/60,f.Direction.Z*DeliveryRules.MissileSpeed/60);f.Remaining-=distance;
    if(f.Remaining<=.0001f)Remove(f);
   }catch(Exception ex){Remove(f);server.Logger.Error("Missile stopped: {0}",ex);}
  }
 }
 public override void Dispose(){if(server!=null){server.Event.UnregisterGameTickListener(listener);server.Event.PlayerDisconnect-=Disconnect;foreach(var f in flights.Values.ToArray())Remove(f);}flights.Clear();base.Dispose();}
}
