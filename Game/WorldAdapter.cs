using System.Numerics;
using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
namespace SyntacticWizardry.Game;
internal sealed class WorldAdapter(ICoreAPI api,IPlayer player,bool includeOwner=false,Action<SyntacticWizardry.Core.ExecutionContext,Definition>? channel=null,long selectedTarget=0):ISpellWorld {
 internal long SelectedTarget=>selectedTarget;
 private EntityPlayer Owner=>player.Entity;
 private static Vector3 V(Vec3d p)=>new((float)p.X,(float)p.Y,(float)p.Z);
 public ShapeResolution Root(){var p=Owner.Pos.XYZ.Add(Owner.LocalEyePos);var end=Owner.Pos.GetViewVector();return new(V(p),new Vector3(end.X,end.Y,end.Z),Vector3.UnitY,null,new HashSet<Voxel>(),null);}
 // Touch always resolves from the caster's eyes, with a fixed five-metre reach.
 public ShapeResolution? Touch(ShapeResolution parent,TargetMode mode)=>DeliveryTrace.Trace(api,player,Root(),mode,DeliveryRules.TouchReach,true,false)?.Resolution;
 public ShapeResolution? MissilePreview(ShapeResolution parent,bool inward)=>DeliveryTrace.Trace(api,player,parent,TargetMode.All,DeliveryRules.MissileRange,false,inward)?.Resolution;
 public bool LaunchMissile(SyntacticWizardry.Core.ExecutionContext context,Action<ShapeResolution> impact)=>api.ModLoader.GetModSystem<DeliveryRuntime>().Launch(player,context,impact);
 public ShapeResolution? ChainPreview(ShapeResolution parent,bool inward)=>DeliveryTrace.Trace(api,player,parent,TargetMode.All,DeliveryRules.MissileRange,false,inward)?.Resolution;
 public bool LaunchChain(SyntacticWizardry.Core.ExecutionContext context,int potence,bool inward,Action<ShapeResolution> impact)=>api.ModLoader.GetModSystem<DeliveryRuntime>().LaunchChain(player,context,potence,inward,impact);
 public ShapeResolution? RunePreview(ShapeResolution parent){
  var hit=Trace(parent,TargetMode.Blocks,false,RuneRules.Range,_=>false);
  if(hit==null||hit.SurfaceNormal is not Vector3 normal||normal.Y<=.5f)return null;
  var cell=SpatialGeometry.CellAt(hit.Origin);
  return hit with{Forward=normal,Up=Vector3.UnitY,SurfaceNormal=normal,Voxels=new HashSet<Voxel>{cell},DirectEntity=null,Policy=VectorPolicy.SurfaceNormal};
 }
 public bool PlaceRune(SyntacticWizardry.Core.ExecutionContext context,ShapeResolution placement)=>api.ModLoader.GetModSystem<RuneRuntime>().Place(player,context,placement);
 public void MissileImpact(Spell spell,IReadOnlySet<Voxel> voxels,int hits)=>api.ModLoader.GetModSystem<WizardryMod>().Delivered(player,spell,voxels,hits);
 public bool IsLiving(long id)=>api.World.GetEntityById(id) is EntityAgent e&&e.Alive&&(includeOwner||e.EntityId!=Owner.EntityId);
 public bool CanDamage(long id)=>IsLiving(id)&&CanAttack(api.World.GetEntityById(id));
 public bool CanMove(long id)=>CanDamage(id);
 public bool CanRestore(long id)=>IsLiving(id);
 private bool CanAttack(Entity e)=>e is EntityPlayer?player.HasPrivilege("attackplayers")&&api.World.Config.GetBool("allowPvP",true):player.HasPrivilege("attackcreatures");
 public ShapeResolution? Trace(ShapeResolution parent,TargetMode mode,bool inward,double range,System.Func<long,bool> accepts){
  var p=parent.Origin;var d=Vector3.Normalize(parent.Forward);var start=new Vec3d(p.X,p.Y,p.Z);var end=new Vec3d(p.X+d.X*range,p.Y+d.Y*range,p.Z+d.Z*range);
  BlockSelection? block=null;EntitySelection? entity=null;
  api.World.RayTraceForSelection(start,end,ref block,ref entity,null,e=>mode!=TargetMode.Blocks&&e.EntityId!=Owner.EntityId&&accepts(e.EntityId));
  if(entity?.Entity!=null&&mode!=TargetMode.Blocks){var hit=entity.Entity.Pos.XYZ;return new(V(hit),d,Vector3.UnitY,null,new HashSet<Voxel>(),entity.Entity.EntityId);}
  if(block==null||mode==TargetMode.Entities)return null;
  var b=block.Position;var n=block.Face.Normali;var normal=new Vector3(n.X,n.Y,n.Z)*(inward?-1:1);var origin=new Vector3(b.X+.5f,b.Y+.5f,b.Z+.5f)+(inward?Vector3.Zero:normal);
  return new(origin,normal,Math.Abs(normal.Y)>.5?-Vector3.UnitZ:Vector3.UnitY,normal,new HashSet<Voxel>{new(b.X,b.Y,b.Z)},null){BlockOrigin=new(new(b.X,b.Y,b.Z),new Vector3(n.X,n.Y,n.Z),TemporaryBlockRuntime.ReadMaterial(api,Owner.Pos.Dimension,new(b.X,b.Y,b.Z)))};
 }
 public IEnumerable<long> LivingIn(IReadOnlySet<Voxel> voxels){
  if(voxels.Count==0)yield break;
  int minX=voxels.Min(v=>v.X),maxX=voxels.Max(v=>v.X),minY=voxels.Min(v=>v.Y),maxY=voxels.Max(v=>v.Y),minZ=voxels.Min(v=>v.Z),maxZ=voxels.Max(v=>v.Z);
  var center=new Vec3d((minX+maxX+1)*.5,(minY+maxY+1)*.5,(minZ+maxZ+1)*.5);
  float radius=(float)Math.Sqrt(Math.Pow((maxX-minX+1)*.5,2)+Math.Pow((maxZ-minZ+1)*.5,2))+4;
  float vertical=(maxY-minY+1)*.5f+4;
  foreach(var e in api.World.GetEntitiesAround(center,radius,vertical)){
   if(!IsLiving(e.EntityId))continue;var p=e.Pos;var b=e.CollisionBox;bool hit=false;
   int x0=Math.Max(minX,(int)Math.Floor(p.X+b.X1)),x1=Math.Min(maxX,(int)Math.Ceiling(p.X+b.X2)-1);
   int y0=Math.Max(minY,(int)Math.Floor(p.Y+b.Y1)),y1=Math.Min(maxY,(int)Math.Ceiling(p.Y+b.Y2)-1);
   int z0=Math.Max(minZ,(int)Math.Floor(p.Z+b.Z1)),z1=Math.Min(maxZ,(int)Math.Ceiling(p.Z+b.Z2)-1);
   for(int y=y0;y<=y1&&!hit;y++)for(int z=z0;z<=z1&&!hit;z++)for(int x=x0;x<=x1&&!hit;x++)hit=voxels.Contains(new Voxel(x,y,z));
   if(hit)yield return e.EntityId;
  }
 }
 public int TemporaryBlock(BlockOrigin source,IReadOnlySet<Voxel> voxels,int milliseconds)=>api.ModLoader.GetModSystem<TemporaryBlockRuntime>().Place(player,source,voxels,milliseconds);
 public int Dig(IReadOnlySet<Voxel> voxels,int potence,DigMode mode)=>new DigRuntime(api).Apply(player,Owner.Pos.Dimension,voxels,potence,mode);
 public bool Damage(long id,int amount){if(!CanDamage(id))return false;var e=api.World.GetEntityById(id);return e.ReceiveDamage(new DamageSource{Source=EnumDamageSource.Player,SourceEntity=Owner,CauseEntity=Owner,Type=EnumDamageType.BluntAttack,DamageTier=0},amount);}
 public bool Restore(long id,float amount){
  if(!CanRestore(id))return false;var e=api.World.GetEntityById(id);var health=e.GetBehavior<EntityBehaviorHealth>();
  if(health==null||health.Health>=health.MaxHealth)return false;
  return e.ReceiveDamage(new DamageSource{Source=EnumDamageSource.Internal,Type=EnumDamageType.Heal},amount);
 }
 public int RestoreBlocks(IReadOnlySet<Voxel> voxels){
  int count=0;
  foreach(var v in voxels){var p=new BlockPos(v.X,v.Y,v.Z,Owner.Pos.Dimension);var b=api.World.BlockAccessor.GetBlock(p);
   if(b.Code?.Domain!="game"||!b.Code.Path.StartsWith("crackedstonebricks-",StringComparison.Ordinal)||api.World.Claims.TestAccess(player,p,EnumBlockAccessFlags.BuildOrBreak)!=EnumWorldAccessResponse.Granted)continue;
   var repaired=api.World.GetBlock(new AssetLocation("game",b.Code.Path.Replace("crackedstonebricks-","stonebricks-")));
   if(repaired==null)continue;api.World.BlockAccessor.ExchangeBlock(repaired.Id,p);count++;
  }return count;
 }
 public int Move(ShapeResolution area,TargetMode mode,bool pull,int potence,int milliseconds=0)=>api.ModLoader.GetModSystem<EffectsRuntime>().Move(this,player,area,mode,pull,potence,milliseconds);
 public int Light(ShapeResolution area,float seconds)=>api.ModLoader.GetModSystem<EffectsRuntime>().Light(player,area,seconds);

 public bool CanSiphon(long id,bool send)=>send?CanRestore(id):CanDamage(id);
 public float Siphon(long id,SiphonResource resource,bool send,int potence){
  if(!Owner.Alive||!CanSiphon(id,send))return 0;
  return api.ModLoader.GetModSystem<EffectsRuntime>().TravelMagic.Siphon(Owner,api.World.GetEntityById(id),resource,send,potence);
 }
 public int Mark(ShapeResolution area)=>api.ModLoader.GetModSystem<EffectsRuntime>().TravelMagic.Mark(player.PlayerUID,Owner.Pos.Dimension,area)?1:0;
 public bool CanTeleport(long id)=>CanMove(id);
 public int Teleport(ShapeResolution area,TeleportMode mode,int potence,bool caster)=>api.ModLoader.GetModSystem<EffectsRuntime>().TravelMagic.Teleport(player,area,mode,potence,caster);

 public bool IsPlayer(long id)=>api.World.GetEntityById(id) is EntityPlayer e&&e.Alive&&e.EntityId!=Owner.EntityId;
 public int Protection(ShapeResolution area,ProtectionKind kind,int potence,float seconds,bool caster)=>api.ModLoader.GetModSystem<SupportRuntime>().Protection(player,area,kind,potence,seconds,caster);
 public int Flight(ShapeResolution area,int potence,float seconds,bool caster)=>api.ModLoader.GetModSystem<SupportRuntime>().Flight(player,area,potence,seconds,caster);
 public void Channel(SyntacticWizardry.Core.ExecutionContext context,Definition effect)=>channel?.Invoke(context,effect);
 public void Sustain(SyntacticWizardry.Core.ExecutionContext context,Definition effect)=>api.ModLoader.GetModSystem<EffectsRuntime>().Sustain(player,context,effect);
 public int Gravity(ShapeResolution area,bool repel,int potence,bool blocks,bool caster,int milliseconds=0)=>api.ModLoader.GetModSystem<EffectsRuntime>().Gravity(this,player,area,repel,potence,blocks,caster,milliseconds);
 public int Alter(ShapeResolution area,AlterAbility ability,int potence,int milliseconds,bool caster)=>api.ModLoader.GetModSystem<AlterRuntime>().Apply(player,area,ability,potence,milliseconds,caster);
 public int Storage(ShapeResolution area,int potence,bool caster)=>api.ModLoader.GetModSystem<StorageRuntime>().Open(player,area,potence,caster);

}
