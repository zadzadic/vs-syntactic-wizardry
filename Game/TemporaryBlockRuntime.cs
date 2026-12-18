using SyntacticWizardry.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace SyntacticWizardry.Game;

public sealed class TemporaryBlockRuntime:ModSystem {
 private ICoreServerAPI? server;
 private long listener;
 private ICoreClientAPI? client;
 private readonly object textureLock=new();
 private readonly Dictionary<string,MaterialTextures> textures=new();
 private readonly Dictionary<string,List<TemporaryBlockEntity>> pending=new();
 private static readonly string[] Faces={"north","east","south","west","up","down"};
 internal Shape? Cube {get;private set;}
 public override void StartClientSide(ICoreClientAPI api)=>client=api;
 private readonly HashSet<TemporaryBlockEntity> active=new();
 public override void Start(ICoreAPI api){
  api.RegisterBlockClass("WizardryTemporaryBlock",typeof(TemporaryMagicBlock));
  api.RegisterBlockEntityClass("WizardryTemporaryBlock",typeof(TemporaryBlockEntity));
 }
 public override void StartServerSide(ICoreServerAPI api){
  server=api;listener=api.Event.RegisterGameTickListener(Tick,100);
 }
 internal MaterialTextures? Texture(string code){lock(textureLock)return textures.GetValueOrDefault(code);}
 internal void Prepare(TemporaryBlockEntity entity){
  if(client==null||string.IsNullOrEmpty(entity.Material))return;
  string code=entity.Material;
  lock(textureLock){
   if(textures.ContainsKey(code))return;
   if(pending.TryGetValue(code,out var waiting)){waiting.Add(entity);return;}
   pending[code]=new(){entity};
  }
  client.Event.EnqueueMainThreadTask(()=>Bake(code),"sw-temporary-material");
 }
 private void Bake(string code){
  if(client==null)return;
  Cube??=Shape.TryGet(client,new AssetLocation("syntacticwizardry:shapes/block/temporaryblock.json"));
  var atlas=client.BlockTextureAtlas;
  var faces=new Dictionary<string,TextureAtlasPosition>();
  var source=client.World.GetBlock(new AssetLocation(code));
  try{
   if(source?.Textures!=null&&source.Textures.Count>0){
    foreach(string face in Faces){
     var keys=face=="up"?new[]{face,"top","all","side"}:face=="down"?new[]{face,"bottom","all","side"}:new[]{face,"side","all"};
     CompositeTexture texture=keys.Select(k=>source.Textures.TryGetValue(k,out var v)?v:null).FirstOrDefault(t=>t!=null)??source.Textures.First().Value;
     var name=texture.Baked?.BakedName??texture.Base;
     // Keep the original atlas entry intact. Generate one alpha-reduced copy
     // per composed texture, shared by every temporary cube using it.
     string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name.ToString()))).ToLowerInvariant();
     var cacheKey=new AssetLocation("syntacticwizardry","temporary/"+hash);
     if(atlas.GetOrInsertTexture(cacheKey,out _,out var position,()=>{
      var bitmap=atlas.LoadCompositeBitmap(new AssetLocationAndSource(name));
      if(bitmap==null)return null!;
      try{
       // Copy the pixels explicitly: never modify the original/shared bitmap,
       // and preserve the source alpha rather than using a texture overlay.
       int[] pixels=bitmap.Pixels.Select(p=>(p&0x00ffffff)|((int)(((uint)p>>24)*115/255)<<24)).ToArray();
       return new BakedBitmap{Width=bitmap.Width,Height=bitmap.Height,TexturePixels=pixels};
      }
      finally{(bitmap as IDisposable)?.Dispose();}
     })&&position!=null)faces[face]=position;
    }
   }
  }catch(Exception e){client.Logger.Warning("Temporary Block texture {0}: {1}",code,e.Message);}
  List<TemporaryBlockEntity> redraw;
  lock(textureLock){
   textures[code]=new MaterialTextures(atlas.Size,faces,faces.Values.FirstOrDefault()??atlas.UnknownTexturePosition);
   if(!pending.Remove(code,out var waiting))return;
   redraw=waiting;
  }
  foreach(var be in redraw)if(client.World.BlockAccessor.GetBlockEntity(be.Pos)==be)client.World.BlockAccessor.MarkBlockDirty(be.Pos);
 }
 internal sealed class MaterialTextures(Size2i size,Dictionary<string,TextureAtlasPosition> faces,TextureAtlasPosition fallback):ITexPositionSource {
  public Size2i AtlasSize=>size;
  public TextureAtlasPosition this[string textureCode]=>faces.GetValueOrDefault(textureCode,fallback);
 }
 internal void Track(TemporaryBlockEntity block)=>active.Add(block);
 internal void Forget(TemporaryBlockEntity block)=>active.Remove(block);
 internal static string? ReadMaterial(ICoreAPI api,int dimension,Voxel cell){
  var access=api.World.BlockAccessor;var pos=new BlockPos(cell.X,cell.Y,cell.Z,dimension);
  if(!access.IsValidPos(pos)||access.GetChunkAtBlockPos(pos)==null)return null;
  var original=access.GetBlock(pos,BlockLayersAccess.Solid);
  if(original.Id==0||original.IsLiquid()||original.Code==null)return null;
  return original is TemporaryMagicBlock?(access.GetBlockEntity(pos) as TemporaryBlockEntity)?.Material:original.Code.ToShortString();
 }
 internal int Place(IPlayer owner,BlockOrigin source,IReadOnlySet<Voxel> voxels,int milliseconds){
  if(server==null||!owner.Entity.Alive)return 0;
  var access=server.World.BlockAccessor;int dimension=owner.Entity.Pos.Dimension;
  string? material=source.MaterialCode??ReadMaterial(server,dimension,source.Cell);
  if(string.IsNullOrEmpty(material))return 0;
  var magic=server.World.GetBlock(new AssetLocation("syntacticwizardry:temporaryblock"));
  if(magic==null||magic.Id==0)return 0;
  long expiry=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+milliseconds;
  int placed=0;
  foreach(var v in voxels.OrderBy(v=>v.Y).ThenBy(v=>v.X).ThenBy(v=>v.Z)){
   var p=new BlockPos(v.X,v.Y,v.Z,dimension);
   if(!access.IsValidPos(p)||access.GetChunkAtBlockPos(p)==null||access.GetBlock(p).Id!=0)continue;
   if(server.World.Claims.TestAccess(owner,p,EnumBlockAccessFlags.BuildOrBreak)!=EnumWorldAccessResponse.Granted)continue;
   // This is a separate inert block type, not a clone of the original block's
   // inventory, drops, ticking behavior, fluid, gravity, or block entity.
   access.SetBlock(magic.Id,p);
   if(access.GetBlockEntity(p) is not TemporaryBlockEntity be){
    if(access.GetBlock(p,BlockLayersAccess.Solid).Id==magic.Id)access.SetBlock(0,p,BlockLayersAccess.Solid);
    continue;
   }
   be.Configure(material,expiry);placed++;
  }
  return placed;
 }
 private void Tick(float dt){
  if(server==null)return;
  long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
  var access=server.World.BlockAccessor;
  foreach(var be in active.ToArray()){
   if(be.ExpiresAt>now)continue;
   var pos=be.Pos;
   if(access.GetChunkAtBlockPos(pos)==null){active.Remove(be);continue;}
   // Identity check: never erase a replacement block, even another spell's block.
   if(ReferenceEquals(access.GetBlockEntity(pos),be)&&access.GetBlock(pos,BlockLayersAccess.Solid) is TemporaryMagicBlock){
    access.SetBlock(0,pos,BlockLayersAccess.Solid);
    access.TriggerNeighbourBlockUpdate(pos);
   }
   active.Remove(be);
  }
 }
 public override void Dispose(){
  if(server!=null)server.Event.UnregisterGameTickListener(listener);
  active.Clear();lock(textureLock){textures.Clear();pending.Clear();}base.Dispose();
 }
}

public sealed class TemporaryMagicBlock:Block {
 public override float GetResistance(IBlockAccessor blockAccessor,BlockPos pos)=>-1;
 public override ItemStack[] GetDrops(IWorldAccessor world,BlockPos pos,IPlayer byPlayer,float dropQuantityMultiplier=1f)=>Array.Empty<ItemStack>();
 public override ItemStack OnPickBlock(IWorldAccessor world,BlockPos pos)=>null!;
 public override bool TryPlaceBlock(IWorldAccessor world,IPlayer byPlayer,ItemStack itemstack,BlockSelection blockSel,ref string failureCode){
  failureCode="temporaryblock";return false;
 }
}

public sealed class TemporaryBlockEntity:BlockEntity {
 private string material="";
 internal string Material=>material;
 internal long ExpiresAt {get;private set;}
 public override void Initialize(ICoreAPI api){
  base.Initialize(api);
  if(api.Side==EnumAppSide.Server)api.ModLoader.GetModSystem<TemporaryBlockRuntime>().Track(this);
  else api.ModLoader.GetModSystem<TemporaryBlockRuntime>().Prepare(this);
 }
 internal void Configure(string source,long expires){
  material=source;ExpiresAt=expires;MarkDirty(true);
 }
 public override void ToTreeAttributes(ITreeAttribute tree){
  base.ToTreeAttributes(tree);tree.SetString("swMaterial",material);tree.SetLong("swExpires",ExpiresAt);
 }
 public override void FromTreeAttributes(ITreeAttribute tree,IWorldAccessor worldAccessForResolve){
  base.FromTreeAttributes(tree,worldAccessForResolve);string old=material;
  material=tree.GetString("swMaterial","");ExpiresAt=tree.GetLong("swExpires");
  if(Api?.Side==EnumAppSide.Client&&old!=material){Api.ModLoader.GetModSystem<TemporaryBlockRuntime>().Prepare(this);Api.World.BlockAccessor.MarkBlockDirty(Pos);}
 }
 public override void OnBlockRemoved(){
  if(Api?.Side==EnumAppSide.Server)Api.ModLoader.GetModSystem<TemporaryBlockRuntime>().Forget(this);
  base.OnBlockRemoved();
 }
 public override void OnBlockUnloaded(){
  if(Api?.Side==EnumAppSide.Server)Api.ModLoader.GetModSystem<TemporaryBlockRuntime>().Forget(this);
  base.OnBlockUnloaded();
 }

 // The texture cache is prepared on the main client thread. The chunk
 // tesselator only reads completed atlas positions and builds its own mesh.
 public override bool OnTesselation(ITerrainMeshPool mesher,ITesselatorAPI tessThreadTesselator){
  if(Api is not ICoreClientAPI client)return true;
  string code=material;if(string.IsNullOrEmpty(code))return false;
  var runtime=client.ModLoader.GetModSystem<TemporaryBlockRuntime>();
  var tex=runtime.Texture(code);
  if(tex==null)return false;
  var cube=runtime.Cube;
  if(cube==null)return false;
  tessThreadTesselator.TesselateShape("temporary block",cube,out var mesh,tex);
  mesh.RenderPassCount=0;
  for(int i=0;i<mesh.VerticesCount/mesh.VerticesPerFace;i++)mesh.AddRenderPass((short)EnumChunkRenderPass.Transparent);
  mesher.AddMeshData(mesh);
  return true;
 }
}
