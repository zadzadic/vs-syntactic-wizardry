namespace SyntacticWizardry.Core;
public enum ProtectionKind { All,Fire,Frost,Force,Physical,Arcane,Entropic,Holy }
public static class SupportRules {
 public static bool Caster(ExecutionContext c)=>!c.Spell.Cells.Any(cell=>cell.Row<c.Cell.Row&&DeliveryRules.IsDelivery(cell.Id));
 public static float ProtectedDamage(float amount,ProtectionKind kind,int potence,ProtectionKind incoming){
  if(amount<=0)return amount;
  if(kind!=ProtectionKind.All&&kind!=incoming)return amount;
  float reduction=Math.Min(1,Math.Clamp(potence,1,10)*(kind==ProtectionKind.All?.1f:.2f));return Math.Max(0,amount*(1-reduction));
 }
 public static float FlightDamage(float amount,int potence,bool fall,bool crash){
  if(potence>=7&&(fall||crash))return 0;
  if(potence==6&&crash)return amount*.5f;
  if(fall&&potence is >=1 and <=3)return amount*(1-Math.Min(.8f,(potence+4)*.12f));
  return amount;
 }
 public static int StorageCapacity(int potence)=>10*Math.Clamp(potence,1,10);
 public static int StoragePages(int capacity)=>(capacity+49)/50;
}
public sealed class ProtectionDefinition:Definition {
 public override string Id=>"protection";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("potence",1,10,1),new("protection_kind",0,5,0,new[]{"All","Fire","Frost","Force","Physical","Entropic"}),new("duration",1,60,30)};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.IsLiving(id);
 public override int Apply(ExecutionContext c)=>c.World.Protection(c.Parent,Value(c.Cell,"protection_kind")==5?ProtectionKind.Entropic:(ProtectionKind)Value(c.Cell,"protection_kind"),Value(c.Cell,"potence"),DurationRules.Seconds(c,Value(c.Cell,"duration")),SupportRules.Caster(c));
}
public sealed class FlightDefinition:Definition {
 public override string Id=>"flight";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("potence",1,8,1),new Property("duration",1,60,30)};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.IsPlayer(id);
 public override int Apply(ExecutionContext c)=>c.World.Flight(c.Parent,Value(c.Cell,"potence"),DurationRules.Seconds(c,Value(c.Cell,"duration")),SupportRules.Caster(c));
}
public sealed class StorageDefinition:Definition {
 public override string Id=>"storage";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("potence",1,10,1)};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.IsPlayer(id);
 public override int Apply(ExecutionContext c)=>c.World.Storage(c.Parent,Value(c.Cell,"potence"),SupportRules.Caster(c));
}
