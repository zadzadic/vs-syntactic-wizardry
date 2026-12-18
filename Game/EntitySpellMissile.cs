using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
namespace SyntacticWizardry.Game;
// The server controller sweeps each travel segment. No passive physics or contact damage.
public sealed class EntitySpellMissile:Entity {
 public override bool IsInteractable=>false;
 public override bool ApplyGravity=>false;
 public override void OnGameTick(float dt){
  base.OnGameTick(dt);
  if(Api.Side==EnumAppSide.Server&&!Api.ModLoader.GetModSystem<DeliveryRuntime>().Owns(this))Die(EnumDespawnReason.Removed);
 }
}
