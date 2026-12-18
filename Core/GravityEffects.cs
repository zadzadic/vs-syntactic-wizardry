using System.Numerics;
namespace SyntacticWizardry.Core;
public static class GravityRules {
 public static int EffectivePotence(int potence,float height)=>Math.Clamp(Math.Clamp(potence,1,10)+2-(int)Math.Ceiling(height),0,10);
 public static Vector3 Direction(Vector3 center,Vector3 position,bool repel){var delta=repel?position-center:center-position;return delta.LengthSquared()>1e-8?Vector3.Normalize(delta):Vector3.Zero;}
 // Velocity is expressed in cells per 50 ms tick; native actor motion uses one third of this unit.
 public static Vector3 Motion(Vector3 velocity,Vector3 direction,int effectivePotence,bool living){
  int p=Math.Clamp(effectivePotence,0,10);if(p==0)return velocity;
  Vector3 constrained;
  if(living&&p>=5)constrained=Vector3.Zero;
  else {var permitted=direction*Math.Max(0,Vector3.Dot(velocity,direction));constrained=permitted+(velocity-permitted)*(1-Math.Min(1,p*.2f));}
  return constrained+(p>=6?direction*(.08f*Math.Min(1,(p-5)*.2f)):Vector3.Zero);
 }
}
public sealed class GravityDefinition:Definition {
 public override string Id=>"gravity";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("potence",1,10,1),new("gravity_mode",0,1,0,new[]{"Attract","Repel"}),new("block_interaction",0,1,0,new[]{"Off","On"})};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.CanMove(id);
 public override int Apply(ExecutionContext c)=>c.World.Gravity(c.Parent,Value(c.Cell,"gravity_mode")==1,Value(c.Cell,"potence"),Value(c.Cell,"block_interaction")==1,SupportRules.Caster(c),c.DurationMilliseconds);
}
