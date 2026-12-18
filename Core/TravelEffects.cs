using System.Numerics;
namespace SyntacticWizardry.Core;
public enum SiphonResource { Health, Mana }
public enum TeleportMode { Directional, Blink, Home, Recall }
public sealed record RecallMark(int Dimension,int X,int Y,int Z);
public sealed class SiphonDefinition:Definition {
 public override string Id=>"siphon";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("potence",1,10,1),new("siphon_resource",0,1,0,new[]{"Health","Mana"}),new("siphon_mode",0,1,0,new[]{"Drain","Send"})};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.IsLiving(id);
 public override int Apply(ExecutionContext c){
  bool send=Value(c.Cell,"siphon_mode")==1;
  var ids=c.Parent.DirectEntity is long id?new[]{id}:c.World.LivingIn(c.Parent.Voxels);
  return ids.Distinct().Count(x=>c.World.CanSiphon(x,send)&&c.World.Siphon(x,(SiphonResource)Value(c.Cell,"siphon_resource"),send,Value(c.Cell,"potence"))>0);
 }
}
public sealed class MarkDefinition:Definition {
 public override string Id=>"mark";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=Array.Empty<Property>();
 public override float Cost(Cell c)=>3;
 public override int Apply(ExecutionContext c)=>c.Parent.DirectEntity==null?c.World.Mark(c.Parent):0;
}
public sealed class TeleportDefinition:Definition {
 public override string Id=>"teleport";public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("potence",1,10,1),new("teleport_mode",0,3,0,new[]{"Directional","Blink","Home","Recall"})};
 public override float Cost(Cell c)=>3*Value(c,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.CanTeleport(id);
 public override int Apply(ExecutionContext c){
  bool caster=SupportRules.Caster(c);
  return c.World.Teleport(c.Parent,(TeleportMode)Value(c.Cell,"teleport_mode"),Value(c.Cell,"potence"),caster);
 }
}
public static class SiphonRules {
 public static float RequestedDamage(int potence)=>1+Math.Clamp(potence,1,10);
 public static float Gain(float actualLoss,SiphonResource resource)=>float.IsFinite(actualLoss)?Math.Max(0,actualLoss)*(resource==SiphonResource.Mana?.25f:.5f):0;
}
public static class MarkRules {
 public static Voxel? Surface(ShapeResolution area,Func<Voxel,bool> occupied){
  if(area.DirectEntity!=null)return null;
  var best=area.Voxels.Where(occupied).OrderBy(v=>Vector3.DistanceSquared(SpatialGeometry.Center(v),area.Origin)).ThenBy(v=>v.X).ThenBy(v=>v.Y).ThenBy(v=>v.Z).FirstOrDefault();
  if(best!=null)return best;
  if(area.SurfaceNormal is not Vector3 normal||normal.LengthSquared()<1e-8)return null;
  var frame=SpatialGeometry.CellAt(area.Origin);var abs=Vector3.Abs(normal);
  var behind=abs.X>=abs.Y&&abs.X>=abs.Z?new Voxel(frame.X-Math.Sign(normal.X),frame.Y,frame.Z):abs.Y>=abs.X&&abs.Y>=abs.Z?new Voxel(frame.X,frame.Y-Math.Sign(normal.Y),frame.Z):new Voxel(frame.X,frame.Y,frame.Z-Math.Sign(normal.Z));
  if(occupied(behind))return behind;return occupied(frame)?frame:null;
 }
}
public static class TeleportRules {
 public static int Range(int potence)=>10*Math.Clamp(potence,1,10);
 public static int DirectionalRange(int potence)=>Math.Clamp(potence,1,10);
 public static bool CanTraverse(IEnumerable<(bool Public,bool Granted)>? claims)=>claims==null||claims.All(c=>c.Public||c.Granted);
 public static IEnumerable<Vector3> DirectionalOffsets(Vector3 direction,int potence){
  if(direction.LengthSquared()<1e-8)yield break;
  var unit=Vector3.Normalize(direction);for(int distance=DirectionalRange(potence);distance>=1;distance--)yield return unit*distance;
 }
 public static IEnumerable<Vector3> BlinkOffsets(int potence,Random random){
  int radius=Range(potence);
  for(int attempt=0;attempt<128;attempt++){
   int x=random.Next(-radius,radius+1),y=random.Next(-radius,radius+1),z=random.Next(-radius,radius+1);
   int square=x*x+y*y+z*z;if(square==0||square>radius*radius)continue;yield return new(x,y,z);
  }
 }
 public static IEnumerable<Voxel> GroundOffsets(int radius)=>
  (from y in Enumerable.Range(-radius,2*radius+1) from z in Enumerable.Range(-radius,2*radius+1) from x in Enumerable.Range(-radius,2*radius+1) where x*x+y*y+z*z<=radius*radius orderby x*x+y*y+z*z,y,z,x select new Voxel(x,y,z));
}
