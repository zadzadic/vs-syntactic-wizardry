using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Client;
namespace SyntacticWizardry.Game;
public sealed class AxialCore : BlockEntity {
 public override void Initialize(ICoreAPI api) {
  base.Initialize(api);
  if(api.Side!=EnumAppSide.Client)return;
  var behavior=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>();
  var AnimUtil=behavior?.animUtil;
  if(AnimUtil==null)return;
  AnimUtil.InitializeAnimator("axialcore",null,null,new Vec3f(0,0,0));
  AnimUtil.StartAnimation(new AnimationMetaData{Animation="xidle",Code="xidle",AnimationSpeed=1});
  RegisterGameTickListener(Emit,50);
 }
 private float elapsed;
 private void Emit(float dt) {
  elapsed+=dt;
  double phase=elapsed*Math.PI/4, angle=Math.Sin(phase)*Math.PI/18;
  double bob=.5*Math.Sin(phase);
  for(int side=-1;side<=1;side+=2){
   double x=side*(9.45/Math.Sqrt(2)),y=-9.45/Math.Sqrt(2);
   double ex=8+x*Math.Cos(angle)-y*Math.Sin(angle),ey=26.4+bob+x*Math.Sin(angle)+y*Math.Cos(angle);
   double px=8+side*.65,py=6.35;
   for(int i=1;i<=5;i++){
    double t=i/5.0;
    double nx=(8+side*.65)*(1-t)+ex*t,ny=6.35*(1-t)+ey*t;
    if(i<5){nx+=(Api.World.Rand.NextDouble()-.5)*.8;ny+=(Api.World.Rand.NextDouble()-.5)*.6;}
    for(int j=0;j<=10;j++){
     double u=j/10.0;
     var p=new Vec3d(Pos.X+(px+(nx-px)*u)/16,Pos.Y+(py+(ny-py)*u)/16,Pos.Z+.5);
     var particles=new SimpleParticleProperties(1,1,ColorUtil.ToRgba(210,155,65,240),p,p,new Vec3f(),new Vec3f(),.09f,0,.035f,.065f,EnumParticleModel.Quad);
     particles.VertexFlags=255;
     Api.World.SpawnParticles(particles);
    }
    px=nx;py=ny;
   }
  }
 }
}
