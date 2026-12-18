using SyntacticWizardry.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
namespace SyntacticWizardry.Game;
public sealed class SupportRuntime:ModSystem {
 private const string Ward="swProtection",Wings="swFlight";
 private ICoreServerAPI? server;private ICoreClientAPI? client;private long tick,clientTick;private float syncAccum;private int lastClientPotence;
 private readonly Dictionary<long,IServerPlayer> flightPlayers=new();
 private readonly Dictionary<long,(Entity Entity,EntityBehaviorHealth Health,OnDamagedDelegate Handler)> hooked=new();
 private readonly Dictionary<long,Entity> active=new();
 public override void StartServerSide(ICoreServerAPI api){
  server=api;api.Event.OnEntityLoaded+=Attach;api.Event.OnEntitySpawn+=Attach;api.Event.OnEntityDespawn+=Despawn;api.Event.OnEntityDeath+=Death;api.Event.PlayerDisconnect+=Disconnect;tick=api.Event.RegisterGameTickListener(Tick,50);
 }
 public override void StartClientSide(ICoreClientAPI api){client=api;clientTick=api.Event.RegisterGameTickListener(_=>{
  var e=api.World.Player?.Entity;if(e?.Alive!=true)return;int p=e.WatchedAttributes.GetInt("swFlightPotence");if(lastClientPotence is >=5 and <=7&&p is not (>=5 and <=7))e.Controls.Gliding=false;lastClientPotence=p;Motion(e,p,false);
 },20);}
 private void Attach(Entity entity){
  if(entity is not EntityAgent)return;
  if(entity.Properties?.Server?.Behaviors!=null&&!hooked.ContainsKey(entity.EntityId)&&entity.GetBehavior<EntityBehaviorHealth>() is { } health){
   OnDamagedDelegate handler=(amount,source)=>Reduce(entity,source,amount);health.onDamaged+=handler;hooked[entity.EntityId]=(entity,health,handler);
  }
  if(entity.Attributes.GetTreeAttribute(Ward)?.GetFloat("remaining")>0||entity.Attributes.GetTreeAttribute(Wings)?.GetFloat("remaining")>0)active[entity.EntityId]=entity;
 }
 private void Despawn(Entity entity,EntityDespawnData reason){if(hooked.Remove(entity.EntityId,out var hook))hook.Health.onDamaged-=hook.Handler;active.Remove(entity.EntityId);}
 private void Death(Entity entity,DamageSource source){ClearFlight(entity);entity.Attributes.RemoveAttribute(Ward);active.Remove(entity.EntityId);}
 private void Disconnect(IServerPlayer player){flightPlayers[player.Entity.EntityId]=player;ClearFlight(player.Entity,false);}
 private IEnumerable<Entity> Targets(IPlayer owner,ShapeResolution area,bool caster){
  if(caster){yield return owner.Entity;yield break;}
  var adapter=new WorldAdapter(server!,owner);var ids=area.DirectEntity is long direct?new[]{direct}:adapter.LivingIn(area.Voxels);
  foreach(long id in ids.Distinct())if(server!.World.GetEntityById(id) is EntityAgent e&&e.Alive)yield return e;
 }
 internal int Protection(IPlayer owner,ShapeResolution area,ProtectionKind kind,int potence,float seconds,bool caster){int count=0;foreach(var e in Targets(owner,area,caster))if(ApplyProtection(e,kind,potence,seconds))count++;return count;}
 internal bool ApplyProtection(Entity entity,ProtectionKind kind,int potence,float seconds){
  if(!entity.Alive||entity.GetBehavior<EntityBehaviorHealth>()==null)return false;
  Attach(entity);var data=new TreeAttribute();data.SetInt("kind",(int)kind);data.SetInt("potence",Math.Clamp(potence,1,10));data.SetFloat("remaining",Math.Clamp(seconds,.001f,60));entity.Attributes[Ward]=data;active[entity.EntityId]=entity;return true;
 }
 internal int Flight(IPlayer owner,ShapeResolution area,int potence,float seconds,bool caster){int count=0;foreach(var e in Targets(owner,area,caster))if(e is EntityPlayer p&&ApplyFlight(p,potence,seconds))count++;return count;}
 internal bool ApplyFlight(EntityPlayer entity,int potence,float seconds){
  if(!entity.Alive||entity.Player is not IServerPlayer player)return false;
  return ApplyFlightTo(entity,player,potence,seconds);
 }
 internal bool ApplyFlightTo(EntityPlayer entity,IServerPlayer player,int potence,float seconds){
  if(!entity.Alive)return false;flightPlayers[entity.EntityId]=player;
  bool previousFreeMove=player.WorldData.FreeMove;Attach(entity);int p=Math.Clamp(potence,1,8);var old=entity.Attributes.GetTreeAttribute(Wings);
  bool wasGranted=old?.GetBool("granted")==true;bool original=wasGranted?old!.GetBool("original"):player.WorldData.FreeMove;
  if(wasGranted&&p!=8)player.WorldData.FreeMove=original;
  var data=new TreeAttribute();data.SetInt("potence",p);data.SetFloat("remaining",Math.Clamp(seconds,.001f,60));
  if(p==8){data.SetBool("original",original);data.SetBool("granted",true);player.WorldData.FreeMove=true;}
  entity.Attributes[Wings]=data;entity.WatchedAttributes.SetInt("swFlightPotence",p);active[entity.EntityId]=entity;if(previousFreeMove!=player.WorldData.FreeMove)Sync(player);return true;
 }
 private static void Sync(IServerPlayer player){if(player.ConnectionState==EnumClientState.Playing)player.BroadcastPlayerData();}
 private void ClearFlight(Entity entity,bool sync=true){
  var data=entity.Attributes.GetTreeAttribute(Wings);
  if(entity is EntityPlayer e&&(flightPlayers.GetValueOrDefault(e.EntityId)??e.Player as IServerPlayer) is { } player){
   if(data?.GetBool("granted")==true)player.WorldData.FreeMove=player.WorldData.CurrentGameMode==EnumGameMode.Spectator||data.GetBool("original");
   if(data!=null&&data.GetInt("potence") is >=5 and <=7)e.ServerControls.Gliding=false;
  }
  entity.Attributes.RemoveAttribute(Wings);entity.WatchedAttributes.SetInt("swFlightPotence",0);
  var known=flightPlayers.GetValueOrDefault(entity.EntityId)??(entity as EntityPlayer)?.Player as IServerPlayer;flightPlayers.Remove(entity.EntityId);
  if(data!=null&&sync&&known!=null)Sync(known);
 }
 internal float Reduce(Entity entity,DamageSource source,float amount){
  if(source.Type==EnumDamageType.Heal||amount<=0)return amount;
  var ward=entity.Attributes.GetTreeAttribute(Ward);
  if(ward?.GetFloat("remaining")>0)amount=SupportRules.ProtectedDamage(amount,(ProtectionKind)ward.GetInt("kind"),ward.GetInt("potence"),Classify(source));
  var flight=entity.Attributes.GetTreeAttribute(Wings);
  if(flight?.GetFloat("remaining")>0){bool fall=source.Type==EnumDamageType.Gravity||source.Source==EnumDamageSource.Fall;bool crash=source.Type==EnumDamageType.Crushing&&entity is EntityAgent e&&e.ServerControls.Gliding;amount=SupportRules.FlightDamage(amount,flight.GetInt("potence"),fall,crash);}
  return amount;
 }
 private static ProtectionKind Classify(DamageSource source){
  if(source.Source==EnumDamageSource.Explosion||source.Type==EnumDamageType.Electricity)return ProtectionKind.Force;
  return source.Type switch{
   EnumDamageType.Fire or EnumDamageType.Heat=>ProtectionKind.Fire,
   EnumDamageType.Frost=>ProtectionKind.Frost,
   EnumDamageType.Poison or EnumDamageType.Hunger or EnumDamageType.Acid or EnumDamageType.Suffocation=>ProtectionKind.Entropic,
   EnumDamageType.Gravity or EnumDamageType.BluntAttack or EnumDamageType.SlashingAttack or EnumDamageType.PiercingAttack or EnumDamageType.Crushing or EnumDamageType.Injury=>ProtectionKind.Physical,
   _=>ProtectionKind.All
  };
 }
 private static void Motion(EntityPlayer e,int p,bool serverSide){
  var controls=serverSide?e.ServerControls:e.Controls;
  if(p==4){if(e.Pos.Motion.Y<-.04)e.Pos.Motion.Y=-.04;e.PositionBeforeFalling.Set(e.Pos.X,e.Pos.InternalY,e.Pos.Z);}
  if(p is >=5 and <=7&&!e.OnGround&&!e.FeetInLiquid&&!controls.IsClimbing){
   if(controls.Sneak)controls.Gliding=false;else if(controls.Jump&&e.Pos.Motion.Y<0)controls.Gliding=true;
  }
 }
 private void Tick(float dt){
  syncAccum+=dt;bool sync=syncAccum>=1;if(sync)syncAccum=0;
  foreach(var entry in active.ToArray()){
   var e=entry.Value;if(!e.Alive){ClearFlight(e);e.Attributes.RemoveAttribute(Ward);active.Remove(entry.Key);continue;}
   var ward=e.Attributes.GetTreeAttribute(Ward);if(ward!=null){float left=ward.GetFloat("remaining")-dt;ward.SetFloat("remaining",left);if(left<=0)e.Attributes.RemoveAttribute(Ward);}
   var wings=e.Attributes.GetTreeAttribute(Wings);
   if(wings!=null){float left=wings.GetFloat("remaining")-dt;wings.SetFloat("remaining",left);if(left<=0)ClearFlight(e);else if(e is EntityPlayer ep){
    int p=wings.GetInt("potence");Motion(ep,p,true);if(p==8&&ep.Player is IServerPlayer player&&!player.WorldData.FreeMove){player.WorldData.FreeMove=true;Sync(player);}
    if(sync)ep.WatchedAttributes.SetInt("swFlightPotence",p);
   }}
   if(e.Attributes.GetTreeAttribute(Ward)==null&&e.Attributes.GetTreeAttribute(Wings)==null)active.Remove(entry.Key);
  }
 }
 public override void Dispose(){
  if(server!=null){server.Event.UnregisterGameTickListener(tick);server.Event.OnEntityLoaded-=Attach;server.Event.OnEntitySpawn-=Attach;server.Event.OnEntityDespawn-=Despawn;server.Event.OnEntityDeath-=Death;server.Event.PlayerDisconnect-=Disconnect;}
  if(client!=null)client.Event.UnregisterGameTickListener(clientTick);
  foreach(var e in active.Values.ToArray())ClearFlight(e,false);foreach(var hook in hooked.Values)hook.Health.onDamaged-=hook.Handler;active.Clear();hooked.Clear();flightPlayers.Clear();base.Dispose();
 }
}
