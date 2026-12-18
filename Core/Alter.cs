namespace SyntacticWizardry.Core;
public enum AlterAbility { Strength,Speed,Dexterity,Stamina }
public static class AlterRules {
 public static bool Overrides(int current,int incoming)=>Math.Abs(incoming)>=Math.Abs(current);
 public static int Lifetime(int duration)=>30000+Math.Clamp(duration,0,60000);
 public static float ArmorAdjustment(string stat,float value,int potence)=>(stat=="hungerrate"?Math.Max(0,value):Math.Min(0,value))*(-potence*.1f);
 public static IReadOnlyDictionary<string,float> Bonuses(AlterAbility ability,int potence){
  float p=Math.Clamp(potence,-10,10)*.1f;
  return ability switch{
   AlterAbility.Strength=>new Dictionary<string,float>{{"meleeWeaponsDamage",p},{"miningSpeedMul",p},{"jumpHeightMul",Math.Max(-1,3*p)}},
   AlterAbility.Speed=>new Dictionary<string,float>{{"walkspeed",p},{"healingeffectivness",p}},
   AlterAbility.Dexterity=>new Dictionary<string,float>{{"rangedWeaponsDamage",p},{"rangedWeaponsSpeed",p},{"bowDrawingStrength",p}},
   _=>new Dictionary<string,float>{{"mechanicalsDamage",p}}
  };
 }
}
public sealed class AlterDefinition:Definition {
 public override string Id=>"alter";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("ability",0,3,0,new[]{"Strength","Speed","Dexterity","Stamina"}),new Property("potence",-10,10,1)};
 public override float Cost(Cell c)=>1;
 public override bool Accepts(ISpellWorld w,long id)=>w.IsLiving(id);
 public override int Apply(ExecutionContext c)=>c.World.Alter(c.Parent,(AlterAbility)Value(c.Cell,"ability"),Value(c.Cell,"potence"),AlterRules.Lifetime(c.DurationMilliseconds),!c.Spell.Cells.Any(x=>x.Row<c.Cell.Row&&new Registry().TryGet(x.Id,out var d)&&d.Kind==ComponentKind.Shape));
}
