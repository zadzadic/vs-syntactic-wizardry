namespace SyntacticWizardry.Core;
public static class RuneRules {
 public const float Range=30;
 public static bool Occupies(Voxel cell,MoveBox box)=>
  box.X1<cell.X+1&&box.X2>cell.X&&box.Y1<cell.Y+1&&box.Y2>cell.Y&&box.Z1<cell.Z+1&&box.Z2>cell.Z;
}
public sealed class RuneDefinition:Definition {
 public override string Id=>"rune";
 public override ComponentKind Kind=>ComponentKind.Shape;
 public override IReadOnlyList<Property> Properties{get;}=Array.Empty<Property>();
 public override float Cost(Cell cell)=>3;
 public override ShapeResolution? Resolve(ExecutionContext c)=>c.World.RunePreview(c.Parent);
}
