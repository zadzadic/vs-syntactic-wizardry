using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;
public sealed class MagicLightVisualSystem:ModSystem,IRenderer {
 private ICoreClientAPI api=null!;
 private readonly HashSet<EntityMagicLight> lights=new();
 private MeshRef? quad;
 private IShaderProgram? shader;
 private bool tried;
 private readonly Matrixf matrix=new();
 public double RenderOrder=>0.8;
 public int RenderRange=>64;
 public override void StartClientSide(ICoreClientAPI client){api=client;api.Event.ReloadShader+=Reload;api.Event.RegisterRenderer(this,EnumRenderStage.AfterBlit,"sw-light-orb");}
 private bool Reload(){shader=null;tried=false;return true;}
 internal void Track(EntityMagicLight light){lock(lights)lights.Add(light);}
 internal void Untrack(EntityMagicLight light){lock(lights)lights.Remove(light);}
 private IShaderProgram? Shader(){
  if(shader!=null&&!shader.Disposed&&!shader.LoadError)return shader;
  if(tried)return null;tried=true;
  var p=api.Shader.NewShaderProgram();p.AssetDomain="syntacticwizardry";
  p.VertexShader=api.Shader.NewShader(EnumShaderType.VertexShader);p.FragmentShader=api.Shader.NewShader(EnumShaderType.FragmentShader);
  api.Shader.RegisterFileShaderProgram("swlightorb",p);
  if(!p.Compile()){api.Logger.Warning("Permanent Light orb shader failed.");return null;}return shader=p;
 }
 public void OnRenderFrame(float dt,EnumRenderStage stage){
  if(api.World.Player?.Entity==null)return;
  EntityMagicLight[] snapshot;lock(lights)snapshot=lights.ToArray();
  if(snapshot.Length==0)return;
  var viewer=api.World.Player.Entity.Pos;var program=Shader();if(program==null)return;
  quad??=api.Render.UploadMesh(QuadMeshUtil.GetQuad());
  api.Render.GLDepthMask(false);api.Render.GlToggleBlend(true);
  try{
   program.Use();program.UniformMatrix("projectionMatrix",api.Render.CurrentProjectionMatrix);
   foreach(var light in snapshot){
    if(!light.Alive||light.Pos.Dimension!=viewer.Dimension)continue;
    float x=(float)(light.Pos.X-viewer.X),y=(float)(light.Pos.Y+.425-viewer.Y),z=(float)(light.Pos.Z-viewer.Z);
    if(x*x+y*y+z*z>RenderRange*RenderRange)continue;
    float pulse=.5f+.5f*MathF.Sin((float)(api.World.ElapsedMilliseconds%3000)*MathF.Tau/3000f);
    matrix.Identity();matrix.Translate(x,y,z);matrix.ReverseMul(api.Render.CameraMatrixOriginf);
    var m=matrix.Values;m[0]=1;m[1]=0;m[2]=0;m[4]=0;m[5]=1;m[6]=0;m[8]=0;m[9]=0;m[10]=1;
    float size=.36f+.045f*pulse;matrix.Scale(size,size,size);
    program.UniformMatrix("modelViewMatrix",m);program.Uniform("pulse",pulse);api.Render.RenderMesh(quad);
   }
  }finally{program.Stop();api.Render.GLDepthMask(true);api.Render.GlToggleBlend(false);}
 }
 public override void Dispose(){if(api!=null){api.Event.ReloadShader-=Reload;api.Event.UnregisterRenderer(this,EnumRenderStage.AfterBlit);}quad?.Dispose();lock(lights)lights.Clear();base.Dispose();}
}
