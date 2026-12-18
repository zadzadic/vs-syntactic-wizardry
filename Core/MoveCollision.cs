using System.Numerics;
namespace SyntacticWizardry.Core;
public readonly record struct MoveBox(double X1,double Y1,double Z1,double X2,double Y2,double Z2) {
 public bool Intersects(MoveBox b)=>X1<b.X2&&X2>b.X1&&Y1<b.Y2&&Y2>b.Y1&&Z1<b.Z2&&Z2>b.Z1;
 public MoveBox Translate(Vector3 p)=>new(X1+p.X,Y1+p.Y,Z1+p.Z,X2+p.X,Y2+p.Y,Z2+p.Z);
}
public static class MoveCollision {
 // Continuous slab sweep. Unlike an enclosing AABB, this rejects diagonal near misses.
 public static bool Sweeps(MoveBox moving,Vector3 delta,MoveBox target){
  double enter=0,exit=1;
  bool Axis(double a,double b,double c,double d,double speed){
   if(Math.Abs(speed)<1e-10)return a<d&&b>c;
   double t0=(c-b)/speed,t1=(d-a)/speed;if(t0>t1)(t0,t1)=(t1,t0);
   enter=Math.Max(enter,t0);exit=Math.Min(exit,t1);return enter<exit;
  }
  return Axis(moving.X1,moving.X2,target.X1,target.X2,delta.X)&&Axis(moving.Y1,moving.Y2,target.Y1,target.Y2,delta.Y)&&Axis(moving.Z1,moving.Z2,target.Z1,target.Z2,delta.Z)&&exit>0&&enter<1;
 }
}
