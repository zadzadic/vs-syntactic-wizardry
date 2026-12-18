using System.Numerics;
namespace SyntacticWizardry.Core;
public sealed class HomingDefinition:Definition {
 public override string Id=>"homing";public override ComponentKind Kind=>ComponentKind.Modifier;
 public override IReadOnlyList<Property> Properties=>Array.Empty<Property>();
 public override float Cost(Cell cell)=>1;
}
public static class HomingRules {
 public static bool Attached(Spell spell,Cell owner)=>spell.Cells.Where(c=>c.Row==owner.Row&&c.Column>owner.Column).OrderBy(c=>c.Column).TakeWhile(c=>c.Id is "duration" or "channel" or "homing").Any(c=>c.Id=="homing");
 public static long Choose(Vector3 origin,float range,IEnumerable<(long Id,Vector3 Position)> candidates)=>candidates.Where(c=>Vector3.DistanceSquared(origin,c.Position)<=range*range).OrderBy(c=>Vector3.DistanceSquared(origin,c.Position)).ThenBy(c=>c.Id).Select(c=>c.Id).FirstOrDefault();
}
