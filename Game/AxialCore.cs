using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Client;
namespace SyntacticWizardry.Game;
public sealed class AxialCore : BlockEntity {
 private CoreRiftRenderer? renderer;
 public override void Initialize(ICoreAPI api) {
  base.Initialize(api);
  if(api is not ICoreClientAPI capi)return;
  var anim=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>()?.animUtil;
  if(anim!=null){
   anim.InitializeAnimator("axialcore",null,null,new Vec3f(0,0,0));
   anim.StartAnimation(new AnimationMetaData{Animation="xidle",Code="xidle",AnimationSpeed=1});
  }
  renderer=new CoreRiftRenderer(capi,Pos);
 }
 public override void OnBlockRemoved(){renderer?.Dispose();renderer=null;base.OnBlockRemoved();}
 public override void OnBlockUnloaded(){renderer?.Dispose();renderer=null;base.OnBlockUnloaded();}
}
internal sealed class CoreRiftRenderer : IRenderer {
 private readonly ICoreClientAPI capi;
 private readonly BlockPos pos;
 private readonly MeshRef mesh;
 private readonly Matrixf matrix=new();
 private float elapsed;
 private IShaderProgram? shader;
 private bool LoadShader(){
  shader=capi.Shader.GetProgramByName("rift");
  if(shader!=null)return true;
  shader=capi.Shader.NewShaderProgram();
  shader.VertexShader=capi.Shader.NewShader(EnumShaderType.VertexShader);
  shader.FragmentShader=capi.Shader.NewShader(EnumShaderType.FragmentShader);
  capi.Shader.RegisterFileShaderProgram("rift",shader);
  bool ok=shader.Compile();
  capi.Logger.Notification("Axial Core Rift shader compile: "+ok);
  if(!ok)shader=null;
  return ok;
 }
 public double RenderOrder=>0.06;
 public int RenderRange=>64;
 public CoreRiftRenderer(ICoreClientAPI api,BlockPos position){
  capi=api;pos=position.Copy();
  mesh=capi.Render.UploadMesh(CupMesh());
  capi.Event.RegisterRenderer(this,EnumRenderStage.AfterBlit,"axialcorerift");
  capi.Event.ReloadShader+=LoadShader;
  LoadShader();
  capi.Logger.Notification("Axial Core renderer initialized at "+pos);
 }
 private static MeshData CupMesh(){
  const int n=48,rings=12;
  var xyz=new float[(rings+1)*(n+1)*3];
  var uv=new float[(rings+1)*(n+1)*2];
  var indices=new int[rings*n*6];
  for(int j=0;j<=rings;j++)for(int i=0;i<=n;i++){
   float r=j/(float)rings,a=i*(float)(2*Math.PI/n);
   int k=j*(n+1)+i;
   float x=r*(float)Math.Cos(a),y=r*(float)Math.Sin(a);
   xyz[k*3]=x*.103125f;xyz[k*3+1]=y*.103125f;xyz[k*3+2]=.05f*r*r;
   uv[k*2]=.5f+.5f*x;uv[k*2+1]=.5f+.5f*y;
  }
  int p=0;
  for(int j=0;j<rings;j++)for(int i=0;i<n;i++){
   int a=j*(n+1)+i,b=a+n+1;
   indices[p++]=a;indices[p++]=b;indices[p++]=b+1;
   indices[p++]=a;indices[p++]=b+1;indices[p++]=a+1;
  }
  return new MeshData{xyz=xyz,Uv=uv,Indices=indices,VerticesCount=xyz.Length/3,IndicesCount=indices.Length};
 }
 public void OnRenderFrame(float dt,EnumRenderStage stage){
  elapsed+=dt;
  var player=capi.World.Player.Entity.Pos;
  float dx=(float)(pos.X+.5-player.X),dy=(float)(pos.Y+1.65-player.Y),dz=(float)(pos.Z+.5-player.Z);
  if(dx*dx+dy*dy+dz*dz>64*64)return;
  var prog=shader;
  if(prog==null)return;
  capi.Render.GLDepthMask(false);
  capi.Render.GlDisableCullFace();
  prog.Use();
  try{
   prog.Uniform("rgbaFogIn",capi.Render.FogColor);
   prog.Uniform("fogMinIn",capi.Render.FogMin);
   prog.Uniform("fogDensityIn",capi.Render.FogDensity);
   prog.Uniform("rgbaAmbientIn",capi.Render.AmbientColor);
   prog.Uniform("rgbaLightIn",new Vec4f(1,1,1,1));
   prog.BindTexture2D("primaryFb",capi.Render.FrameBuffers[(int)EnumFrameBuffer.Primary].ColorTextureIds[0],0);
   prog.BindTexture2D("depthTex",capi.Render.FrameBuffers[(int)EnumFrameBuffer.Primary].DepthTextureId,1);
   prog.UniformMatrix("projectionMatrix",capi.Render.CurrentProjectionMatrix);
   prog.Uniform("counter",elapsed);
   prog.Uniform("counterSmooth",200+100*(float)Math.Sin(elapsed/24));
   prog.Uniform("invFrameSize",1f/capi.Render.FrameWidth,1f/capi.Render.FrameHeight);
   float bob=.5f/16*(float)Math.Sin(elapsed*Math.PI/4);
   Draw(prog,dx,dy+bob,dz+.031f,1,1,0);
  }finally{prog.Stop();capi.Render.GLDepthMask(true);capi.Render.GlEnableCullFace();}
 }
 private void Draw(IShaderProgram prog,float x,float y,float z,float sx,float sy,int index){
  matrix.Identity();matrix.Translate(x,y,z);matrix.ReverseMul(capi.Render.CameraMatrixOriginf);
  matrix.Scale(sx,sy,1);
  prog.UniformMatrix("modelViewMatrix",matrix.Values);
  prog.Uniform("worldPos",new Vec4f(x,y,z,0));
  prog.Uniform("riftIndex",index);
  capi.Render.RenderMesh(mesh);
 }
 public void Dispose(){capi.Event.UnregisterRenderer(this,EnumRenderStage.AfterBlit);capi.Event.ReloadShader-=LoadShader;mesh.Dispose();}
}
