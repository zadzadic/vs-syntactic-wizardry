using Vintagestory.API.Client;
using Vintagestory.API.Config;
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
  float scale=RuntimeEnv.GUIScale;
  float width=24*scale,height=Math.Min(288*scale,api.Render.FrameHeight*.8f);
  float x=16*scale,y=(api.Render.FrameHeight-height)/2f;
  void Rect(float px,float py,float w,float h,float r,float g,float b){
   if(w>0&&h>0)api.Render.RenderRectangle(px,py,0,w,h,unchecked((int)0xff000000)|((int)(Math.Clamp(r,0,1)*255)<<16)|((int)(Math.Clamp(g,0,1)*255)<<8)|(int)(Math.Clamp(b,0,1)*255));
  }
  // Recessed charcoal track and soft bevel, matching the native statbar palette.
  Rect(x+scale,y,width-2*scale,height,.10f,.10f,.10f);
  Rect(x,y+scale,width,height-2*scale,.10f,.10f,.10f);
  Rect(x+scale,y+scale,width-2*scale,height-2*scale,.15f,.15f,.15f);
  Rect(x+scale,y+scale,scale,height-2*scale,.075f,.075f,.075f);
  Rect(x+width-2*scale,y+scale,scale,height-2*scale,.27f,.27f,.27f);
  Rect(x+scale,y+height-2*scale,width-2*scale,scale,.27f,.27f,.27f);
  float inner=height-4*scale,h=inner*ratio,top=y+height-2*scale-h;
  if(h>0){
   // Layered shading approximates the native blurred colored edge and emboss.
   for(int i=0;i<20;i++){
    float t=i/19f,edge=Math.Min(t,1-t);
    float shade=.48f+.52f*Math.Min(1,edge*7);
    shade*=1.08f-.22f*t;
    Rect(x+2*scale+i*(width-4*scale)/20,top,(width-4*scale)/20+.05f,h,.61f*shade,.30f*shade,.79f*shade);
   }
   Rect(x+3*scale,top,width-6*scale,Math.Min(scale,h),.37f,.18f,.49f);
   Rect(x+3*scale,y+height-3*scale,width-6*scale,Math.Min(scale,h),.30f,.14f,.41f);
  }
  int segments=Math.Clamp((int)(max/10),1,50);
  for(int i=1;i<segments;i++){
   float yy=y+2*scale+inner*i/segments;
   bool filled=yy>=top;
   Rect(x+2*scale,yy,width-4*scale,2.2f*scale,filled?.23f:.075f,filled?.11f:.075f,filled?.30f:.075f);
  }
 }
 public void Dispose(){}
}
