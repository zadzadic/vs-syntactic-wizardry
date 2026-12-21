using System.Numerics;
namespace SyntacticWizardry.Core;
public sealed class RestoreDefinition:Definition {
 public override string Id=>"restore";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("potence",1,10,1)};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.CanRestore(id);
 public override int Apply(ExecutionContext c){
  var ids=c.Parent.DirectEntity is long id?new[]{id}:c.World.LivingIn(c.Parent.Voxels);
  return ids.Distinct().Count(x=>Accepts(c.World,x)&&c.World.Restore(x,.5f+.5f*Value(c.Cell,"potence")))+c.World.RestoreBlocks(c.Parent.Voxels);
 }
}
public sealed class MoveDefinition:Definition {
 public override string Id=>"move";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("potence",1,10,1),new("target_type",0,2,2,new[]{"Blocks","Entities","All"}),new("move_mode",0,1,0,new[]{"Push","Pull"})};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.CanMove(id);
 public override int Apply(ExecutionContext c)=>c.World.Move(c.Parent,(TargetMode)Value(c.Cell,"target_type"),Value(c.Cell,"move_mode")==1,Value(c.Cell,"potence"),c.DurationMilliseconds);
}
public sealed class LightDefinition:Definition {
 public override string Id=>"light";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("duration",1,60,30),new Property("potence",1,2,1)};
 public override float Cost(Cell c)=>Value(c,"potence")==2?10:1;
 public override bool Accepts(ISpellWorld w,long id)=>w.IsLiving(id);
 public override int Apply(ExecutionContext c)=>c.World.Light(c.Parent,Value(c.Cell,"potence")==2?-1:DurationRules.Seconds(c,Value(c.Cell,"duration")));
}
public static class MoveRules {
 public static Vector3 Direction(ShapeResolution area,Vector3 target,bool pull){
  var v=area.DirectEntity!=null?area.Forward:area.Policy switch{VectorPolicy.Radial=>target-area.Origin,VectorPolicy.SurfaceNormal=>area.SurfaceNormal??area.Forward,_=>area.Forward};
  v=SpatialGeometry.Unit(v,SpatialGeometry.Unit(area.Forward,Vector3.UnitY));return pull?-v:v;
 }
 public static double Distance(int potence)=>1.5*Math.Clamp(potence,1,10);
 public static double BlockImpulse(int potence)=>.15*Math.Clamp(potence,1,10);
}
