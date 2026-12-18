namespace SyntacticWizardry.Core;
public enum DigMode { Standard,Feather }
public enum DigMaterial { Other,Wood,Rock }
public static class DigRules {
 // VS's first pickaxe/ore tier is 2. Spell levels add one to the native tier.
 public static int RequiredPotence(int nativeTier,DigMaterial material)=>Math.Max(Math.Max(0,nativeTier)+1,material==DigMaterial.Rock?3:material==DigMaterial.Wood?2:1);
 public static bool CanBreak(int potence,int nativeTier,DigMaterial material)=>potence>=1&&potence<=10&&nativeTier>=0&&potence>=RequiredPotence(nativeTier,material);
}
public sealed class DigDefinition:Definition {
 public override string Id=>"dig";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("potence",1,10,1),new("dig_mode",0,1,0,new[]{"Standard","Feather"})};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override int Apply(ExecutionContext c)=>c.Parent.DirectEntity!=null?0:c.World.Dig(c.Parent.Voxels,Value(c.Cell,"potence"),(DigMode)Value(c.Cell,"dig_mode"));
}
