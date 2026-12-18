using System.Numerics;
using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;
internal static class DeliveryTrace {
 internal static DeliveryHit? Trace(ICoreAPI api,IPlayer owner,ShapeResolution parent,TargetMode mode,float range,bool touch,bool inward,long ignoreEntity=0){
  var start=parent.Origin;var direction=SpatialGeometry.Unit(parent.Forward,Vector3.UnitZ);var end=start+direction*range;
  double dimensionOffset=owner.Entity.Pos.InternalY-owner.Entity.Pos.Y;
  BlockSelection? block=null;EntitySelection? unused=null;
  api.World.RayTraceForSelection(new Vec3d(start.X,start.Y+dimensionOffset,start.Z),new Vec3d(end.X,end.Y+dimensionOffset,end.Z),ref block,ref unused,(p,b)=>!b.IsLiquid()&&b.GetCollisionBoxes(api.World.BlockAccessor,p)?.Length>0,_=>false);
  DeliveryHit? hit=null;double best=range+1e-5;
  if(block!=null){
   var b=block.Position;var p=block.HitPosition;int localY=b.Y-(b.dimension==0?(int)dimensionOffset:0);var point=new Vector3((float)(b.X+p.X),(float)(localY+p.Y),(float)(b.Z+p.Z));
   // Block ray positions use internal Y in dimensions; spell frames use local Y.
   best=Vector3.Distance(start,point);if(best>range+1e-4)return null;
   var n=block.Face.Normali;var voxel=new Voxel(b.X,localY,b.Z);
   var resolution=DeliveryRules.Block(point,direction,voxel,new Vector3(n.X,n.Y,n.Z),touch,inward);
   hit=new(resolution with{BlockOrigin=new(voxel,new Vector3(n.X,n.Y,n.Z),TemporaryBlockRuntime.ReadMaterial(api,owner.Entity.Pos.Dimension,voxel))},point);
  }
  if(mode!=TargetMode.Blocks){
   var mid=(start+end)*.5f;float horizontal=Vector2.Distance(new(start.X,start.Z),new(end.X,end.Z))*.5f+4;
   foreach(var e in api.World.GetEntitiesAround(new Vec3d(mid.X,mid.Y+dimensionOffset,mid.Z),horizontal,Math.Abs(end.Y-start.Y)*.5f+32)){
    if(e is not EntityAgent||!e.Alive||e.EntityId==owner.Entity.EntityId||e.EntityId==ignoreEntity||e.Pos.Dimension!=owner.Entity.Pos.Dimension||!e.IsInteractable)continue;
    var p=e.Pos;var b=e.SelectionBox??e.CollisionBox;if(b==null)continue;
    var distance=DeliveryRules.Intersect(start,direction,range,new MoveBox(p.X+b.X1,p.Y+b.Y1,p.Z+b.Z1,p.X+b.X2,p.Y+b.Y2,p.Z+b.Z2));
    if(distance==null||distance.Value>=best-1e-6)continue;
    var point=start+direction*(float)distance.Value;best=distance.Value;hit=new(DeliveryRules.Entity(point,direction,e.EntityId),point);
   }
  }
  return touch&&mode==TargetMode.Entities&&hit?.Resolution.DirectEntity==null?null:hit;
 }
}
