using SyntacticWizardry.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;

// Native entity persistence and synchronization also retain lights across world reloads.
public sealed class EntityMagicLight:Entity,IPointLight {
 private readonly Vec3d lightPos=new();
 Vec3f IPointLight.Color {get;}=new(10,9,7);
 Vec3d IPointLight.Pos=>lightPos;
 public override bool IsInteractable=>WatchedAttributes.GetBool("swPermanent");
 public override bool ReceiveDamage(DamageSource damageSource,float damage){if(WatchedAttributes.GetBool("swPermanent")&&damage>0&&Api.Side==EnumAppSide.Server){Die(EnumDespawnReason.Removed);return true;}return false;}
 public override bool ApplyGravity=>false;
 public override void Initialize(EntityProperties properties,ICoreAPI api,long chunkIndex){
  base.Initialize(properties,api,chunkIndex);lightPos.Set(Pos.X,Pos.Y,Pos.Z);
  if(api is ICoreClientAPI client){client.Render.AddPointLight(this);if(Code.Path=="magiclightpermanent")client.ModLoader.GetModSystem<MagicLightVisualSystem>().Track(this);}
 }
 public override void OnGameTick(float dt){
  base.OnGameTick(dt);
  long target=WatchedAttributes.GetLong("swTarget");
  if(target!=0){
   var e=World.GetEntityById(target);
   if(e!=null&&e.Alive){Pos.SetPos(e.Pos.X,e.Pos.Y+e.CollisionBox.Y2*.5,e.Pos.Z);Pos.Dimension=e.Pos.Dimension;}
   else if(Api.Side==EnumAppSide.Server){Die(EnumDespawnReason.Removed);return;}
  }
  lightPos.Set(Pos.X,Pos.Y,Pos.Z);
  if(Api.Side==EnumAppSide.Server&&!WatchedAttributes.GetBool("swPermanent")){float remaining=Attributes.GetFloat("swRemaining",30)-dt;Attributes.SetFloat("swRemaining",remaining);if(remaining<=0)Die(EnumDespawnReason.Removed);}
 }
 public override void OnEntityDespawn(EntityDespawnData reason){if(Api is ICoreClientAPI client){client.Render.RemovePointLight(this);client.ModLoader.GetModSystem<MagicLightVisualSystem>().Untrack(this);}base.OnEntityDespawn(reason);}
}
