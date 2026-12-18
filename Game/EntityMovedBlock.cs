using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
namespace SyntacticWizardry.Game;

// Reuse the game's falling-block serialization, meshes and block-entity snapshots.
// MoveRuntime supplies rigid motion; server passive physics would move members twice.
public sealed class EntityMovedBlock:EntityBlockFalling {
 public EntityMovedBlock() { }
 public EntityMovedBlock(Block block,BlockPos origin):base(block,null,origin,null!,0,false,0){Code=new AssetLocation("syntacticwizardry:movedblock");DoRemoveBlock=false;InitialBlockRemoved=true;}
 public override void Initialize(EntityProperties properties,ICoreAPI api,long chunkIndex){
  base.Initialize(properties,api,chunkIndex);InitialBlockRemoved=true;DoRender=true;
  if(api.Side==EnumAppSide.Server)api.ModLoader.GetModSystem<EffectsRuntime>().Blocks.Register(this);
 }
 public override void OnGameTick(float dt){
  if(Api.Side==EnumAppSide.Client)foreach(var behavior in SidedProperties.Behaviors)behavior.OnGameTick(dt);
 }
 public override void OnEntityDespawn(EntityDespawnData reason){if(Api.Side==EnumAppSide.Server)Api.ModLoader.GetModSystem<EffectsRuntime>().Blocks.Unregister(this);base.OnEntityDespawn(reason);}
 public override void OnFallToGround(double motionY) { }
}
