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
 }
 private readonly Dictionary<string,Flight> flights=new();
 public override void Start(ICoreAPI api)=>api.RegisterEntity("WizardryMissile",typeof(EntitySpellMissile));
 public override void StartServerSide(ICoreServerAPI api){server=api;listener=api.Event.RegisterGameTickListener(Tick,20);api.Event.PlayerDisconnect+=Disconnect;}
 internal bool Owns(EntitySpellMissile entity)=>flights.ContainsKey(entity.Attributes.GetString("swMissile",""));
 internal bool Launch(IPlayer owner,SyntacticWizardry.Core.ExecutionContext context,Action<ShapeResolution> impact){
  if(server==null||!owner.Entity.Alive)return false;
  if(flights.Count>=128||flights.Values.Count(f=>f.Owner.PlayerUID==owner.PlayerUID)>=16){if(owner is IServerPlayer player)player.SendMessage(0,"Missile: limit of 16 per caster and 128 per server.",EnumChatType.Notification);return false;}
  var e=(EntitySpellMissile)server.World.ClassRegistry.CreateEntity(server.World.GetEntityType(new AssetLocation("syntacticwizardry:missile")));
  var p=context.Parent.Origin;e.Pos.SetPos(p.X,p.Y,p.Z);e.Pos.Dimension=owner.Entity.Pos.Dimension;
  string id=Guid.NewGuid().ToString("N");e.Attributes.SetString("swMissile",id);
  var f=new Flight(id,owner,e,context,impact){Last=server.World.ElapsedMilliseconds,Deadline=server.World.ElapsedMilliseconds+5000};
  flights.Add(id,f);try{server.World.SpawnEntity(e);}catch{flights.Remove(id);throw;}return true;
 }
 private bool Loaded(Flight f,Vector3 from,Vector3 to){
  float distance=Vector3.Distance(from,to);int steps=Math.Max(1,(int)Math.Ceiling(distance/.25f));
  for(int i=0;i<=steps;i++){var p=Vector3.Lerp(from,to,i/(float)steps);var b=new BlockPos((int)Math.Floor(p.X),(int)Math.Floor(p.Y),(int)Math.Floor(p.Z),f.Entity.Pos.Dimension);if(!server.World.BlockAccessor.IsValidPos(b)||server.World.BlockAccessor.GetChunkAtBlockPos(b)==null)return false;}return true;
 }
 private void Remove(Flight f){flights.Remove(f.Id);if(f.Entity.Alive)f.Entity.Die(EnumDespawnReason.Removed);}
 private void Disconnect(IServerPlayer player){foreach(var f in flights.Values.Where(f=>f.Owner.PlayerUID==player.PlayerUID).ToArray())Remove(f);}
 private void Tick(float dt){
  long now=server.World.ElapsedMilliseconds;
  foreach(var f in flights.Values.ToArray()){
   var e=f.Entity;
   if(!e.Alive||!f.Caster.Alive||!ReferenceEquals(f.Owner.Entity,f.Caster)||f.Caster.Pos.Dimension!=e.Pos.Dimension||now>=f.Deadline||f.Owner is IServerPlayer player&&player.ConnectionState!=EnumClientState.Playing){Remove(f);continue;}
   float distance=Math.Min(f.Remaining,(now-f.Last)*.001f*DeliveryRules.MissileSpeed);f.Last=now;if(distance<=0)continue;
   var from=new Vector3((float)e.Pos.X,(float)e.Pos.Y,(float)e.Pos.Z);var to=from+f.Direction*distance;
   try{
    var hit=DeliveryTrace.Trace(server,f.Owner,f.Context.Parent with {Origin=from,Forward=f.Direction},TargetMode.All,distance,false,new MissileDefinition().Value(f.Context.Cell,"impact_direction")==1);
    if(!Loaded(f,from,hit?.Point??to)){Remove(f);continue;}
    if(hit!=null){e.Pos.SetPos(hit.Point.X,hit.Point.Y,hit.Point.Z);Remove(f);f.Impact(hit.Resolution);continue;}
    e.Pos.SetPos(to.X,to.Y,to.Z);e.Pos.Motion.Set(f.Direction.X*DeliveryRules.MissileSpeed/60,f.Direction.Y*DeliveryRules.MissileSpeed/60,f.Direction.Z*DeliveryRules.MissileSpeed/60);f.Remaining-=distance;
    if(f.Remaining<=.0001f)Remove(f);
   }catch(Exception ex){Remove(f);server.Logger.Error("Missile stopped: {0}",ex);}
  }
 }
 public override void Dispose(){if(server!=null){server.Event.UnregisterGameTickListener(listener);server.Event.PlayerDisconnect-=Disconnect;foreach(var f in flights.Values.ToArray())Remove(f);}flights.Clear();base.Dispose();}
}
