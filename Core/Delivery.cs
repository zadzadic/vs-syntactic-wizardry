using System.Numerics;
namespace SyntacticWizardry.Core;
public sealed class TouchDefinition:Definition {
 public override string Id=>"touch";public override ComponentKind Kind=>ComponentKind.Shape;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("target_type",0,1,0,new[]{"Blocks","Entities"})};
 public override float Cost(Cell cell)=>3;
 public override ShapeResolution? Resolve(ExecutionContext c)=>c.World.Touch(c.Parent,(TargetMode)Value(c.Cell,"target_type"));
}
public sealed class MissileDefinition:Definition {
 public override string Id=>"missile";public override ComponentKind Kind=>ComponentKind.Shape;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("impact_direction",0,1,1,new[]{"Outward","Inward"})};
 public override float Cost(Cell cell)=>3;
 public override ShapeResolution? Resolve(ExecutionContext c)=>c.World.MissilePreview(c.Parent,Value(c.Cell,"impact_direction")==1);
}
public sealed record DeliveryHit(ShapeResolution Resolution,Vector3 Point);
public static class DeliveryRules {
 public const float TouchReach=5,MissileRange=16,MissileSpeed=30;
 public static bool IsDelivery(string id)=>id is "target" or "touch" or "missile" or "chain" or "rune";
 public static ShapeResolution Entity(Vector3 point,Vector3 direction,long id)=>new(point,SpatialGeometry.Unit(direction,Vector3.UnitZ),Vector3.UnitY,null,new HashSet<Voxel>(),id);
 public static ShapeResolution Block(Vector3 point,Vector3 direction,Voxel cell,Vector3 outward,bool touch,bool inward){
  var normal=SpatialGeometry.Unit(outward,Vector3.UnitY);var forward=touch?SpatialGeometry.Unit(direction,Vector3.UnitZ):inward?-normal:normal;
  var frame=!touch&&!inward?new Voxel(cell.X+(int)normal.X,cell.Y+(int)normal.Y,cell.Z+(int)normal.Z):cell;
  var surface=touch?normal:forward;var up=Math.Abs(surface.Y)>.5?-Vector3.UnitZ:Vector3.UnitY;
  return new(touch?point:SpatialGeometry.Center(frame),forward,up,surface,new HashSet<Voxel>{frame},null){BlockOrigin=new(cell,normal)};
 }
 // Slab intersection returns distance along a normalized ray, including starts inside a hull.
 public static double? Intersect(Vector3 start,Vector3 direction,double length,MoveBox box){
  double lo=0,hi=length;
  foreach(var axis in new[]{(Start:(double)start.X,Direction:(double)direction.X,Low:box.X1,High:box.X2),(start.Y,(double)direction.Y,box.Y1,box.Y2),(start.Z,(double)direction.Z,box.Z1,box.Z2)}){
   if(Math.Abs(axis.Direction)<1e-10){if(axis.Start<axis.Low||axis.Start>axis.High)return null;continue;}
   double a=(axis.Low-axis.Start)/axis.Direction,b=(axis.High-axis.Start)/axis.Direction;if(a>b)(a,b)=(b,a);lo=Math.Max(lo,a);hi=Math.Min(hi,b);if(lo>hi)return null;
  }
  return lo<=length?lo:null;
 }
}
