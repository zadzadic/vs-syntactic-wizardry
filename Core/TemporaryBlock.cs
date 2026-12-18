using System.Numerics;
namespace SyntacticWizardry.Core;

// Origin is the actual struck block, not the delivery frame (which can point into air).
public sealed record BlockOrigin(Voxel Cell,Vector3 Outward,string? MaterialCode=null);
public enum TemporaryForm { Box, Dome }
public enum TemporaryFill { Full, Hollow }

public sealed class TemporaryBlockDefinition:Definition {
 public override string Id=>"temporary_block";
 public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{
  new("form",0,1,0,new[]{"Box","Dome"}),new("fill",0,1,0,new[]{"Full","Hollow"}),
  new("height",1,10,1),new("width",1,10,1),new("length",1,10,1),new("radius",1,10,1)};
 public bool Visible(Cell c,string property)=>Value(c,"form")==0?property!="radius":property is not ("height" or "width" or "length");
 public HashSet<Voxel> Volume(Cell c,BlockOrigin source)=>TemporaryBlockRules.Volume(source,(TemporaryForm)Value(c,"form"),(TemporaryFill)Value(c,"fill"),Value(c,"width"),Value(c,"height"),Value(c,"length"),Value(c,"radius"));
 public override float Cost(Cell c)=>3+(float)Math.Ceiling(Volume(c,new(new(0,0,0),Vector3.UnitY)).Count/64d);
 public override int Apply(ExecutionContext c)=>c.Parent.BlockOrigin is { } source
  ?c.World.TemporaryBlock(source,Volume(c.Cell,source),TemporaryBlockRules.Lifetime(c.DurationMilliseconds)):0;
}

public static class TemporaryBlockRules {
 public const int BaseMilliseconds=10000;
 public static int Lifetime(int duration)=>BaseMilliseconds+Math.Clamp(duration,0,60000);
 private static readonly Voxel[] Neighbors={new(1,0,0),new(-1,0,0),new(0,1,0),new(0,-1,0),new(0,0,1),new(0,0,-1)};
 private static Voxel Add(Voxel a,Voxel b)=>new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
 private static Voxel Axis(Vector3 v) {
  var a=Vector3.Abs(v);
  return a.Y>=a.X&&a.Y>=a.Z?new(0,v.Y<0?-1:1,0):a.X>=a.Z?new(v.X<0?-1:1,0,0):new(0,0,v.Z<0?-1:1);
 }
 public static HashSet<Voxel> Volume(BlockOrigin source,TemporaryForm form,TemporaryFill fill,int width,int height,int length,int radius) {
  width=Math.Clamp(width,1,10);height=Math.Clamp(height,1,10);length=Math.Clamp(length,1,10);radius=Math.Clamp(radius,1,10);
  var normal=Axis(source.Outward);var baseCell=Add(source.Cell,normal);
  var result=new HashSet<Voxel>();
  if(form==TemporaryForm.Box){
   var f=new Vector3(normal.X,normal.Y,normal.Z);
   var (r,u,_)=SpatialGeometry.Frame(f,Math.Abs(f.Y)>.5f?-Vector3.UnitZ:Vector3.UnitY);
   var center=SpatialGeometry.Center(baseCell);
   for(int z=0;z<length;z++)for(int y=0;y<height;y++)for(int x=0;x<width;x++){
    if(fill==TemporaryFill.Hollow&&x>0&&x<width-1&&y>0&&y<height-1&&z>0&&z<length-1)continue;
    result.Add(SpatialGeometry.CellAt(center+r*(x-(width-1)/2)+u*(y-(height-1)/2)+f*z));
   }
  }else{
   var all=new HashSet<Voxel>();
   for(int y=0;y<=radius;y++)for(int z=-radius;z<=radius;z++)for(int x=-radius;x<=radius;x++)
    if(x*x+y*y+z*z<=radius*radius)all.Add(new(x,y,z));
   foreach(var v in all){
    // Ignore the missing neighbor underneath the equator: no flat floor.
    if(fill==TemporaryFill.Full||Neighbors.Any(n=>(v.Y>0||n.Y>=0)&&!all.Contains(Add(v,n))))result.Add(Add(baseCell,v));
   }
  }
  return result;
 }
}
