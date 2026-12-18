using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
namespace SyntacticWizardry.Game;
// Server RuneRuntime activates the stored spell; the entity carries the rune data across reloads.
public sealed class EntityRune:Entity {
 public override bool IsInteractable=>false;
 public override bool ApplyGravity=>false;
 public override void Initialize(EntityProperties properties,ICoreAPI api,long chunkIndex){
  base.Initialize(properties,api,chunkIndex);
  if(api.Side==EnumAppSide.Server)api.ModLoader.GetModSystem<RuneRuntime>().Register(this);
 }
 public override void OnGameTick(float dt){
  base.OnGameTick(dt);
  if(Api.Side==EnumAppSide.Server&&!Api.ModLoader.GetModSystem<RuneRuntime>().Owns(this))Die(EnumDespawnReason.Removed);
 }
 public override void OnEntityDespawn(EntityDespawnData reason){
  if(Api.Side==EnumAppSide.Server)Api.ModLoader.GetModSystem<RuneRuntime>().Unregister(this);
  base.OnEntityDespawn(reason);
 }
}
