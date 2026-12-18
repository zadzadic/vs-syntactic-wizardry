using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
namespace SyntacticWizardry.Game;
public sealed class AlterRuntime:ModSystem {
 private ICoreServerAPI server=null!;private long tick;
 private sealed record Active(Entity Entity,AlterAbility Ability,int Potence,long End);
 private readonly Dictionary<(long,AlterAbility),Active> active=new();
 private const string ArmorCode="swAlterArmor";
 private static string Code(AlterAbility a)=>"swAlter"+a;
 public override void StartServerSide(ICoreServerAPI api){server=api;tick=api.Event.RegisterGameTickListener(Tick,50);api.Event.OnEntityDeath+=Death;api.Event.OnEntityDespawn+=Despawn;api.Event.PlayerDisconnect+=Disconnect;}
 internal int Apply(IPlayer owner,ShapeResolution area,AlterAbility ability,int potence,int milliseconds,bool caster){
  if(potence==0)return 0;
  var ids=caster?new[]{owner.Entity.EntityId}:area.DirectEntity is long direct?new[]{direct}:new WorldAdapter(server,owner,true).LivingIn(area.Voxels);
  int count=0;
  foreach(long id in ids.Distinct()){
   if(server.World.GetEntityById(id) is not EntityAgent e||!e.Alive)continue;
   if(potence<0&&id!=owner.Entity.EntityId&&!(e is EntityPlayer?owner.HasPrivilege("attackplayers")&&server.World.Config.GetBool("allowPvP",true):owner.HasPrivilege("attackcreatures")))continue;
   var key=(id,ability);if(active.TryGetValue(key,out var old)&&!AlterRules.Overrides(old.Potence,potence))continue;
   active[key]=new(e,ability,potence,server.World.ElapsedMilliseconds+milliseconds);
   foreach(var stat in AlterRules.Bonuses(ability,potence))e.Stats.Set(stat.Key,Code(ability),stat.Value);
   if(ability==AlterAbility.Stamina)Armor(e,potence);
   SyncSpeed(e);count++;
  }return count;
 }
 private static void SyncSpeed(Entity e){if(e is EntityPlayer p)p.walkSpeed=Math.Max(0,e.Stats.GetBlended("walkspeed"));}
 private static void Armor(Entity e,int potence){
  foreach(var stat in e.Stats.ToArray()){
   float source=stat.Value.ValuesByKey.TryGetValue("wearablemod",out var wearable)?wearable.Value:0;
   float adjustment=AlterRules.ArmorAdjustment(stat.Key,source,potence);
   bool exists=stat.Value.ValuesByKey.TryGetValue(ArmorCode,out var current);
   if(adjustment==0){if(exists)e.Stats.Remove(stat.Key,ArmorCode);}
   else if(!exists||Math.Abs(current.Value-adjustment)>.00001f)e.Stats.Set(stat.Key,ArmorCode,adjustment);
  }
 }
 private void Clear(Active a){foreach(var stat in a.Entity.Stats.ToArray()){if(stat.Value.ValuesByKey.ContainsKey(Code(a.Ability)))a.Entity.Stats.Remove(stat.Key,Code(a.Ability));if(a.Ability==AlterAbility.Stamina&&stat.Value.ValuesByKey.ContainsKey(ArmorCode))a.Entity.Stats.Remove(stat.Key,ArmorCode);}SyncSpeed(a.Entity);active.Remove((a.Entity.EntityId,a.Ability));}
 private void Tick(float dt){foreach(var a in active.Values.ToArray()){if(!a.Entity.Alive||server.World.ElapsedMilliseconds>=a.End)Clear(a);else{if(a.Ability==AlterAbility.Stamina)Armor(a.Entity,a.Potence);SyncSpeed(a.Entity);}}}
 private void ClearEntity(Entity e){foreach(var a in active.Values.Where(x=>x.Entity.EntityId==e.EntityId).ToArray())Clear(a);}
 private void Death(Entity e,DamageSource source)=>ClearEntity(e);
 private void Despawn(Entity e,EntityDespawnData reason)=>ClearEntity(e);
 private void Disconnect(IServerPlayer p)=>ClearEntity(p.Entity);
 public override void Dispose(){if(server!=null){server.Event.UnregisterGameTickListener(tick);server.Event.OnEntityDeath-=Death;server.Event.OnEntityDespawn-=Despawn;server.Event.PlayerDisconnect-=Disconnect;}foreach(var a in active.Values.ToArray())Clear(a);base.Dispose();}
}
