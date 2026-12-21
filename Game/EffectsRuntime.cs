using System.Numerics;
using SyntacticWizardry.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;
public sealed class EffectsRuntime:ModSystem {
 internal MoveRuntime Blocks=null!;
 internal TravelRuntime TravelMagic=null!;
 private ICoreServerAPI? server;private ICoreClientAPI? client;private long serverTick,clientTick;
 private sealed class Travel(Entity entity,Vector3 dir,int potence){public Entity Entity=entity;public Vector3 Direction=dir;public double Remaining=MoveRules.Distance(potence);public Vec3d Last=entity.Pos.XYZ;public int Blocked;public long End=long.MaxValue;}
 private readonly Dictionary<long,Travel> travel=new();
 private readonly DurationQueue durations=new();
 public override void Start(ICoreAPI api){api.RegisterEntity("WizardryMovedBlock",typeof(EntityMovedBlock));api.RegisterEntity("WizardryLight",typeof(EntityMagicLight));}
 public override void StartServerSide(ICoreServerAPI api){server=api;api.Event.PlayerDisconnect+=DisconnectDuration;Blocks=new MoveRuntime(api);TravelMagic=new TravelRuntime(api);api.Event.SaveGameLoaded+=TravelMagic.Load;api.Event.GameWorldSave+=TravelMagic.Save;serverTick=api.Event.RegisterGameTickListener(Tick,50);}
 public override void StartClientSide(ICoreClientAPI api){
  client=api;clientTick=api.Event.RegisterGameTickListener(_=>{
   var e=api.World.Player?.Entity;if(e==null)return;
   long gravity=e.WatchedAttributes.GetLong("swGravityToken");
   if(gravity!=0&&gravity!=lastGravity){lastGravity=gravity;ApplyGravityMotion(e,new Vector3((float)e.WatchedAttributes.GetDouble("swGravityX"),(float)e.WatchedAttributes.GetDouble("swGravityY"),(float)e.WatchedAttributes.GetDouble("swGravityZ")),e.WatchedAttributes.GetInt("swGravityPotence"));}
   long until=e.WatchedAttributes.GetLong("swMoveUntil");
   if(until<=0)return;
   // Server publishes a short lease; derive local lifetime on receipt, not from clock synchronization.
   if(until!=lastLease){lastLease=until;leaseEnd=api.World.ElapsedMilliseconds+150;}
   if(api.World.ElapsedMilliseconds>leaseEnd)return;
   var dir=new Vector3((float)e.WatchedAttributes.GetDouble("swMoveX"),(float)e.WatchedAttributes.GetDouble("swMoveY"),(float)e.WatchedAttributes.GetDouble("swMoveZ"));
   Drive(e,dir,e.WatchedAttributes.GetDouble("swMoveSpeed"));
  },20);
 }
 private long lastLease,leaseEnd,lastGravity;
 internal static void ApplyGravityMotion(Entity e,Vector3 direction,int potence){
  var m=e.Pos.Motion;var result=GravityRules.Motion(new Vector3((float)m.X*3,(float)m.Y*3,(float)m.Z*3),direction,potence,true);m.Set(result.X/3,result.Y/3,result.Z/3);
 }
 internal int Gravity(WorldAdapter world,IPlayer owner,ShapeResolution area,bool repel,int potence,bool blocks,bool caster,int milliseconds=0){
  if(server==null)return 0;int count=0;
  var ids=caster?new[]{owner.Entity.EntityId}:area.DirectEntity is long id?new[]{id}:world.LivingIn(area.Voxels);
  foreach(long target in ids.Distinct()){
   if(target!=owner.Entity.EntityId&&!world.CanMove(target))continue;var e=server.World.GetEntityById(target);if(e==null||!e.Alive||e.Pos.Dimension!=owner.Entity.Pos.Dimension)continue;
   var position=new Vector3((float)e.Pos.X,(float)e.Pos.Y,(float)e.Pos.Z);var direction=GravityRules.Direction(area.Origin,position,repel);int effective=GravityRules.EffectivePotence(potence,e.CollisionBox.YSize);
   ApplyGravityMotion(e,direction,effective);
   if(e is EntityPlayer){var a=e.WatchedAttributes;a.SetDouble("swGravityX",direction.X);a.SetDouble("swGravityY",direction.Y);a.SetDouble("swGravityZ",direction.Z);a.SetInt("swGravityPotence",effective);a.SetLong("swGravityToken",a.GetLong("swGravityToken")+1);}
   count++;
  }
  if(blocks&&area.DirectEntity==null)count+=Blocks.LaunchGravity(owner,area,repel,potence,milliseconds);return count;
 }
 private void DisconnectDuration(IServerPlayer player)=>durations.Cancel(player.PlayerUID);
 internal void Sustain(IPlayer owner,SyntacticWizardry.Core.ExecutionContext context,Definition effect){
  if(server==null)return;
  // Own the plan and occupancy: editing a wand after casting cannot mutate a live field.
  var replay=DurationRules.Freeze(context,WizardryMod.Engine);var area=replay.Parent;var caster=owner.Entity;int dimension=caster.Pos.Dimension;
  var chunks=area.Voxels.GroupBy(v=>(v.X>>5,v.Y>>5,v.Z>>5)).Select(g=>{var v=g.First();return new BlockPos(v.X,v.Y,v.Z,dimension);}).ToArray();
  bool Alive()=>caster.Alive&&ReferenceEquals(owner.Entity,caster)&&caster.Pos.Dimension==dimension&&(owner is not IServerPlayer player||player.ConnectionState==EnumClientState.Playing)&&chunks.All(p=>server.World.BlockAccessor.GetChunkAtBlockPos(p)!=null);
  if(!durations.Add(owner.PlayerUID,server.World.ElapsedMilliseconds,context.DurationMilliseconds,left=>{
   try{effect.Apply(replay with {DurationMilliseconds=left});}
   catch(Exception ex){durations.Cancel(owner.PlayerUID);server.Logger.Error("Duration field stopped: {0}",ex);}
  },Alive)&&owner is IServerPlayer p)p.SendMessage(0,"Duration: limit of 16 active effects per caster or 128 per server.",EnumChatType.Notification);
 }
 private static void Drive(Entity e,Vector3 d,double desired){
  var m=e.Pos.Motion;double along=m.X*d.X+m.Y*d.Y+m.Z*d.Z;
  double correction=Math.Max(0,desired-along);m.Add(d.X*correction,d.Y*correction,d.Z*correction);
 }
 private void Tick(float dt){
  durations.Tick(server!.World.ElapsedMilliseconds);
  Blocks.Tick();
  foreach(var pair in travel.ToArray()){
   var m=pair.Value;var e=m.Entity;
   if(!e.Alive){travel.Remove(pair.Key);continue;}
   var now=e.Pos.XYZ;double projected=(now.X-m.Last.X)*m.Direction.X+(now.Y-m.Last.Y)*m.Direction.Y+(now.Z-m.Last.Z)*m.Direction.Z;
   m.Remaining=Math.Max(0,m.Remaining-Math.Max(0,projected));m.Blocked=projected<=.025?m.Blocked+1:0;m.Last=now;
   if(server!.World.ElapsedMilliseconds>=m.End||m.Remaining<=.025||m.Blocked>=3){travel.Remove(pair.Key);e.WatchedAttributes.SetLong("swMoveUntil",0);continue;}
   double speed=Math.Min(1.0,m.Remaining/3);Drive(e,m.Direction,speed);Publish(e,m.Direction,speed);
  }
 }
 internal void CancelTravel(Entity e){travel.Remove(e.EntityId);e.WatchedAttributes.SetLong("swMoveUntil",0);}
 private void Publish(Entity e,Vector3 direction,double speed){
  if(e is not EntityPlayer)return;
  e.WatchedAttributes.SetDouble("swMoveX",direction.X);e.WatchedAttributes.SetDouble("swMoveY",direction.Y);e.WatchedAttributes.SetDouble("swMoveZ",direction.Z);e.WatchedAttributes.SetDouble("swMoveSpeed",speed);e.WatchedAttributes.SetLong("swMoveUntil",server!.World.ElapsedMilliseconds);
 }
 internal int Move(WorldAdapter world,IPlayer owner,ShapeResolution area,TargetMode mode,bool pull,int potence,int milliseconds=0){
  int count=0;if(mode!=TargetMode.Blocks){
   var ids=area.DirectEntity is long id?new[]{id}:world.LivingIn(area.Voxels);
   foreach(long target in ids.Distinct()){
    if(!world.CanMove(target))continue;var e=server!.World.GetEntityById(target);
    var dir=MoveRules.Direction(area,new Vector3((float)e.Pos.X,(float)e.Pos.Y,(float)e.Pos.Z),pull);
    travel[target]=new Travel(e,dir,potence){End=milliseconds>0?server.World.ElapsedMilliseconds+milliseconds:long.MaxValue};Drive(e,dir,1.0);Publish(e,dir,1.0);count++;
   }
  }
  if(mode!=TargetMode.Entities&&area.DirectEntity==null)count+=Blocks.Launch(owner,area,pull,potence);
  return count;
 }
 internal int Light(IPlayer owner,ShapeResolution area,float seconds){
  if(server==null)return 0;
  Vec3d? point=null;long follow=0;
  if(area.DirectEntity is long id){var target=server.World.GetEntityById(id);if(target?.Alive!=true)return 0;point=target.Pos.XYZ.Add(0,target.CollisionBox.Y2*.5,0);follow=id;}
  else{
   var origin=SpatialGeometry.CellAt(area.Origin);var candidates=new List<Voxel>{origin};
   if(area.SurfaceNormal is Vector3 normal)foreach(var v in area.Voxels.Take(1))candidates.Add(new(v.X+(int)Math.Round(normal.X),v.Y+(int)Math.Round(normal.Y),v.Z+(int)Math.Round(normal.Z)));
   if(area.SurfaceNormal is Vector3 opposite)foreach(var v in area.Voxels.Take(1))candidates.Add(new(v.X-(int)Math.Round(opposite.X),v.Y-(int)Math.Round(opposite.Y),v.Z-(int)Math.Round(opposite.Z)));
   candidates.AddRange(area.Voxels);
   foreach(var v in candidates){var p=new BlockPos(v.X,v.Y,v.Z,owner.Entity.Pos.Dimension);if(!server.World.BlockAccessor.IsValidPos(p)||server.World.BlockAccessor.GetChunkAtBlockPos(p)==null)continue;var b=server.World.BlockAccessor.GetBlock(p);if(b.Id!=0&&!b.IsLiquid()&&b.Replaceable<6000)continue;point=new(v.X+.5,v.Y+.5,v.Z+.5);break;}
  }
  if(point==null)return 0;
  bool permanent=seconds<0;if(permanent)follow=0;
  // Recasting renews a nearby matching light instead of accumulating invisible emitters.
  foreach(var e in server.World.GetEntitiesAround(point,1,1))if(e is EntityMagicLight&&e.Pos.Dimension==owner.Entity.Pos.Dimension&&e.WatchedAttributes.GetLong("swTarget")==follow&&e.WatchedAttributes.GetBool("swPermanent")==permanent){e.Attributes.SetFloat("swRemaining",seconds);return 1;}
  var light=(EntityMagicLight)server.World.ClassRegistry.CreateEntity(server.World.GetEntityType(new AssetLocation(permanent?"syntacticwizardry:magiclightpermanent":"syntacticwizardry:magiclight")));
  light.Pos.SetPos(point);light.Pos.Dimension=owner.Entity.Pos.Dimension;light.WatchedAttributes.SetLong("swTarget",follow);light.WatchedAttributes.SetBool("swPermanent",permanent);light.Attributes.SetFloat("swRemaining",seconds);server.World.SpawnEntity(light);return 1;
 }
 public override void Dispose(){if(server!=null){server.Event.PlayerDisconnect-=DisconnectDuration;durations.Clear();server.Event.UnregisterGameTickListener(serverTick);server.Event.SaveGameLoaded-=TravelMagic.Load;server.Event.GameWorldSave-=TravelMagic.Save;TravelMagic.Dispose();}if(client!=null)client.Event.UnregisterGameTickListener(clientTick);travel.Clear();base.Dispose();}
}
