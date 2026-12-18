namespace SyntacticWizardry.Core;
public sealed class ChannelDefinition:Definition {
 public override string Id=>"channel";public override ComponentKind Kind=>ComponentKind.Modifier;
 public override IReadOnlyList<Property> Properties=>Array.Empty<Property>();
 public override float Cost(Cell cell)=>0;
}
public static class ChannelRules {
 public static bool Attached(Spell spell,Cell owner)=>spell.Cells.Where(c=>c.Row==owner.Row&&c.Column>owner.Column).OrderBy(c=>c.Column).TakeWhile(c=>c.Id is "duration" or "channel" or "homing").Any(c=>c.Id=="channel");
 public static bool Applies(Spell spell,Cell effect)=>Attached(spell,effect)||spell.Cells.Any(c=>c.Row<effect.Row&&Attached(spell,c)&&new Registry()[c.Id].Kind==ComponentKind.Shape);
}
