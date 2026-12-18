using SyntacticWizardry.Core;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;
namespace SyntacticWizardry.Game;

internal sealed class AreaRenderer(ICoreClientAPI api,Registry registry,Engine engine):IRenderer {
 private sealed class Outline:IDisposable {
  private readonly WireframeCube mesh=new();
  private readonly Voxel origin;
  public Outline(ICoreClientAPI api,IReadOnlySet<Voxel> voxels){
   origin=voxels.First();var edges=AreaBoundary.Edges(voxels);int count=edges.Count*2;
   var data=new MeshData(count,count,false,false,true,true);data.SetMode(EnumDrawMode.Lines);
   foreach(var edge in edges)foreach(var p in new[]{edge.Start,edge.End}){
    data.AddVertexSkipTex(p.X-origin.X,p.Y-origin.Y,p.Z-origin.Z,unchecked((int)0xffffffff));data.AddIndex(data.VerticesCount-1);
   }
   data.Flags=Enumerable.Repeat(1<<8,data.VerticesCount).ToArray();mesh.modelRef=api.Render.UploadMesh(data);
  }
  public void Render(ICoreClientAPI api,Vec4f color)=>mesh.Render(api,origin.X,origin.Y,origin.Z,1,1,1,1.6f,color);
  public void Dispose()=>mesh.Dispose();
 }
 private Outline? aimed,cast;
 private HashSet<Voxel> lastAim=new();
 private long nextPreview,castUntil;
 public double RenderOrder=>.9;
 public int RenderRange=>128;
 public void ShowCast(int[] coordinates,int lifetimeMs=4000){
  cast?.Dispose();cast=null;
  if(coordinates.Length%3!=0||coordinates.Length>150000)return;
  var voxels=new HashSet<Voxel>();for(int i=0;i<coordinates.Length;i+=3)voxels.Add(new(coordinates[i],coordinates[i+1],coordinates[i+2]));
  if(voxels.Count>0){cast=new Outline(api,voxels);castUntil=api.World.ElapsedMilliseconds+Math.Clamp(lifetimeMs,1,60000);}
 }
 private void UpdatePreview(){
  var voxels=new HashSet<Voxel>();var player=api.World.Player;
  if(player?.Entity?.Alive==true&&player.InventoryManager.ActiveHotbarSlot.Itemstack?.Collectible is WizardryWand){
   string json=player.InventoryManager.ActiveHotbarSlot.Itemstack.Attributes.GetString("syntacticwizardryspell","");
   try{
    var spell=engine.Decode(json);
    if(spell.Cells.Any(c=>registry[c.Id] is AreaDefinition or RuneDefinition)){
     var world=new WorldAdapter(api,player);engine.Execute(world,spell,world.Root(),r=>voxels.UnionWith(r.Voxels),applyEffects:false);
    }
   }catch(Exception ex) when(ex is FormatException or System.Text.Json.JsonException) { }
  }
  if(lastAim.SetEquals(voxels))return;
  aimed?.Dispose();aimed=null;lastAim=voxels;
  if(voxels.Count>0)aimed=new Outline(api,voxels);
 }
 public void OnRenderFrame(float dt,EnumRenderStage stage){
  if(api.World.Player?.Entity==null)return;
  long now=api.World.ElapsedMilliseconds;
  if(now>=nextPreview){nextPreview=now+100;UpdatePreview();}
  if(cast!=null&&now>=castUntil){cast.Dispose();cast=null;}
  var previous=api.Render.CurrentActiveShader;
  previous?.Stop();
  try{aimed?.Render(api,new Vec4f(.25f,.9f,1f,.85f));cast?.Render(api,new Vec4f(1f,.8f,.3f,.9f));}
  finally{previous?.Use();}
 }
 public void Dispose(){aimed?.Dispose();cast?.Dispose();aimed=cast=null;}
}
