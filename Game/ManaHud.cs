using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;
internal sealed class ManaHud(ICoreClientAPI api):IRenderer {
 public double RenderOrder=>0.95;
 public int RenderRange=>0;
 public void OnRenderFrame(float dt,EnumRenderStage stage){
  var a=api.World.Player?.Entity?.WatchedAttributes;
  if(a==null||!a.GetBool("syntacticwizardrymanaunlocked"))return;
  float max=a.GetFloat("syntacticwizardrymaxmana");
  if(max<=0)return;
  float ratio=Math.Clamp(a.GetFloat("syntacticwizardrymana")/max,0,1);
  float x=12,y=(api.Render.FrameHeight-144)/2f;
  void Rect(float px,float py,float width,float height,float r,float g,float b){if(height>0)api.Render.RenderRectangle(px,py,0,width,height,unchecked((int)0xff000000) | ((int)(r*255)<<16) | ((int)(g*255)<<8) | (int)(b*255));}
  Rect(x,y,16,144,.18f,.13f,.10f);
  Rect(x+1,y+1,14,142,.56f,.48f,.36f);
  Rect(x+3,y+3,10,138,.12f,.07f,.16f);
  float h=138*ratio;
  Rect(x+3,y+141-h,10,h,.48f,.18f,.65f);
  Rect(x+3,y+141-h,2,h,.70f,.39f,.85f);
  Rect(x+11,y+141-h,2,h,.30f,.10f,.43f);
 }
 public void Dispose(){}
}
