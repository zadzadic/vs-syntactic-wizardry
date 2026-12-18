using System.Numerics;
namespace SyntacticWizardry.Core;
public readonly record struct ChainCandidate(long Id,Vector3 Position);
public static class ChainRules {
 public const float HopRange=5;
 public static int ExtraTargets(int potence)=>Math.Clamp(potence,1,10);
 public static ChainCandidate? Choose(Vector3 origin,IEnumerable<ChainCandidate> candidates,IReadOnlySet<long> struck){
  ChainCandidate? best=null;int bestPriority=0;double bestDistance=0;
  foreach(var candidate in candidates){
   double dx=candidate.Position.X-origin.X,dy=candidate.Position.Y-origin.Y,dz=candidate.Position.Z-origin.Z;
   double distance=dx*dx+dy*dy+dz*dz;
   if(distance>HopRange*HopRange+1e-6)continue;
   int priority=struck.Contains(candidate.Id)?1:0;
   if(best==null||priority<bestPriority||priority==bestPriority&&(distance<bestDistance-1e-9||Math.Abs(distance-bestDistance)<=1e-9&&candidate.Id<best.Value.Id)){
    best=candidate;bestPriority=priority;bestDistance=distance;
   }
  }
  return best;
 }
}
public sealed class ChainDefinition:Definition {
 public override string Id=>"chain";
 public override ComponentKind Kind=>ComponentKind.Shape;
 public override IReadOnlyList<Property> Properties{get;}=new Property[]{new("potence",1,10,1),new("impact_direction",0,1,1,new[]{"Outward","Inward"})};
 public override float Cost(Cell cell)=>3*Value(cell,"potence");
 public override ShapeResolution? Resolve(ExecutionContext c)=>c.World.ChainPreview(c.Parent,Value(c.Cell,"impact_direction")==1);
}
