namespace SyntacticWizardry.Core;

// Unit grid edges belonging to exposed voxel faces; internal faces are omitted.
public static class AreaBoundary {
 public readonly record struct Edge(Voxel Start,Voxel End);
 public static HashSet<Edge> Edges(IReadOnlySet<Voxel> voxels){
  var edges=new HashSet<Edge>();
  void Add(Voxel a,Voxel b){bool ordered=a.X<b.X||a.X==b.X&&(a.Y<b.Y||a.Y==b.Y&&a.Z<b.Z);edges.Add(ordered?new(a,b):new(b,a));}
  foreach(var v in voxels)for(int axis=0;axis<3;axis++)for(int side=0;side<2;side++){
   int[] n={v.X,v.Y,v.Z};n[axis]+=side==0?-1:1;
   if(voxels.Contains(new(n[0],n[1],n[2])))continue;
   int u=(axis+1)%3,w=(axis+2)%3;
   Voxel Corner(int a,int b){int[] p={v.X,v.Y,v.Z};p[axis]+=side;p[u]+=a;p[w]+=b;return new(p[0],p[1],p[2]);}
   Add(Corner(0,0),Corner(1,0));Add(Corner(1,0),Corner(1,1));Add(Corner(1,1),Corner(0,1));Add(Corner(0,1),Corner(0,0));
  }
  return edges;
 }
}
