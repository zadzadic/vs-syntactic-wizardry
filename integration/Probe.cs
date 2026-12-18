using SyntacticWizardry.Game;
using SyntacticWizardry.Core;
using System.Numerics;
using System.Reflection;
using Vintagestory.API.Server;
using Vintagestory.API.MathTools;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
public class Probe:ModSystem {
 public override void Start(ICoreAPI api){api.RegisterEntity("ProbeActor",typeof(EntityAgent));}
 public override void StartServerSide(Vintagestory.API.Server.ICoreServerAPI api){
  api.ChatCommands.Create("swtouchreach").RequiresPrivilege("controlserver").HandleWith(_=>{
   void Check(bool value,string message){if(!value)throw new Exception("SW Touch reach: "+message);}
   const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   var p=api.World.DefaultSpawnPosition.AsBlockPos.Add(18,20,18);p.Y=Math.Min(220,p.Y);api.WorldManager.LoadChunkColumn(p.X>>5,p.Z>>5,true);
   var dirt=api.World.GetBlock(new AssetLocation("game:soil-low-none"));api.World.BlockAccessor.SetBlock(0,p.UpCopy());api.World.BlockAccessor.SetBlock(0,p.AddCopy(0,2,0));api.World.BlockAccessor.SetBlock(0,p.AddCopy(0,3,0));api.World.BlockAccessor.SetBlock(dirt.Id,p);
   var native=api.World.GetType().Assembly;object New(string name)=>Activator.CreateInstance(native.GetType("Vintagestory.Server."+name));void Field(object o,string name,object value)=>o.GetType().GetField(name,all).SetValue(o,value);
   var entity=new EntityPlayer{World=api.World,Api=api,EntityId=-9944};entity.Pos.SetPos(p.X+.5,p.Y+1,p.Z+.5);entity.LocalEyePos.Y=1.7;entity.Pos.Pitch=-GameMath.PI/2;
   var wd=New("ServerWorldPlayerData");Field(wd,"PlayerUID","touch-reach-player");Field(wd,"connected",true);Field(wd,"Entityplayer",entity);Field(wd,"GameMode",EnumGameMode.Creative);var sd=New("ServerPlayerData");Field(sd,"PlayerUID","touch-reach-player");Field(sd,"RoleCode","crplayer");var player=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(native.GetType("Vintagestory.Server.ServerPlayer"));Field(player,"server",api.World);Field(player,"worlddata",wd);Field(player,"serverdata",sd);var user=(IServerPlayer)player;
   var adapter=(ISpellWorld)Activator.CreateInstance(typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.WorldAdapter"),all,null,new object[]{api,user},null);var root=new ShapeResolution(Vector3.Zero,Vector3.UnitZ,Vector3.UnitY,null,new HashSet<Voxel>(),null);
   Check(adapter.Touch(root,TargetMode.Blocks)?.Voxels.Contains(new Voxel(p.X,p.Y,p.Z))==true,"ground reachable 1.7 metres below eyes");
   var spell=new Spell{Name="Touch Dig below",Cells=new(){new(){Row=0,Id="touch"},new(){Row=1,Id="dig"}}};Check(new Engine(new Registry()).Execute(adapter,spell,root)==1&&api.World.BlockAccessor.GetBlock(p).Id==0,"Touch + Dig removes the ground beneath standing player");
   api.World.BlockAccessor.SetBlock(dirt.Id,p);entity.Pos.Y=p.Y+1.5;Check(adapter.Touch(root,TargetMode.Blocks)==null,"ground 2.2 metres below eyes is out of reach");
   api.Logger.Notification("SW TOUCH REACH PASSED: ground contact at 1.7 metres, complete downward Touch + Dig, rejection beyond 2 metres");return TextCommandResult.Success("Touch reach checks passed");
  });
  api.ChatCommands.Create("swdig").RequiresPrivilege("controlserver").HandleWith(_=>{
   void Check(bool value,string message){if(!value)throw new Exception("SW Dig: "+message);}
   const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   var p=api.World.DefaultSpawnPosition.AsBlockPos.Add(12,20,12);p.Y=Math.Min(220,p.Y);api.WorldManager.LoadChunkColumn(p.X>>5,p.Z>>5,true);
   Block Find(string code){var block=api.World.GetBlock(new AssetLocation("game:"+code));Check(block!=null&&block.Id!=0,"native block "+code);return block;}
   var dirt=Find("soil-low-none");var wood=Find("log-grown-oak-ud");var rock=Find("rock-granite");var copper=Find("ore-poor-nativecopper-granite");var iron=Find("ore-poor-hematite-granite");var nickel=Find("ore-poor-pentlandite-peridotite");var chromite=Find("ore-poor-chromite-peridotite");var support=Find("stonebricks-granite");
   for(int x=-2;x<=2;x++)for(int y=-2;y<=2;y++)for(int z=-2;z<=2;z++)api.World.BlockAccessor.SetBlock(support.Id,p.AddCopy(x,y,z));
   var type=typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.DigRuntime");
   object Runtime(bool allow)=>Activator.CreateInstance(type,all,null,new object[]{api,(System.Func<IPlayer,BlockPos,bool>)((owner,pos)=>allow)},null);
   var runtime=Runtime(true);var apply=type.GetMethod("Apply",all);var area=new HashSet<Voxel>{new(p.X,p.Y,p.Z)};
   ItemStack[] Run(Block block,int potence,DigMode mode,int expected,IPlayer owner=null){
    api.World.BlockAccessor.SetBlock(block.Id,p);var before=api.World.LoadedEntities.Keys.ToHashSet();
    int count=(int)apply.Invoke(runtime,new object[]{owner,p.dimension,area,potence,mode});Check(count==expected,block.Code+" count at potence "+potence);
    var entities=api.World.LoadedEntities.Values.OfType<EntityItem>().Where(e=>!before.Contains(e.EntityId)&&e.Alive).ToArray();var drops=entities.Select(e=>e.Itemstack.Clone()).ToArray();foreach(var e in entities)e.Die(EnumDespawnReason.Removed);
    Check(expected==0?api.World.BlockAccessor.GetBlock(p).Id==block.Id:api.World.BlockAccessor.GetBlock(p).Id==0,"removed only eligible target");if(expected==0)Check(drops.Length==0,"blocked cast drops nothing");return drops;
   }
   Check(Run(dirt,1,DigMode.Standard,1).Any(d=>d.Class==EnumItemClass.Block),"untiered dirt drops normally");
   Run(wood,1,DigMode.Standard,0);Check(Run(wood,2,DigMode.Standard,1).Any(d=>d.Collectible.Code.Path.StartsWith("log-placed-oak")),"wood unlocks at two with ordinary log drops");
   Run(rock,2,DigMode.Standard,0);Check(Run(rock,3,DigMode.Standard,1).Any(d=>d.Class==EnumItemClass.Item&&d.Collectible.Code.Path=="stone-granite"),"standard granite produces native stone fragments");
   var feather=Run(rock,3,DigMode.Feather,1);Check(feather.Length==1&&feather[0].Block?.Id==rock.Id&&feather[0].StackSize==1,"Feather produces exactly one intact granite block");
   Run(copper,2,DigMode.Standard,0);Check(Run(copper,3,DigMode.Standard,1).Any(d=>d.Class==EnumItemClass.Item&&d.Collectible.Code.Path.Contains("nativecopper")),"first ore tier unlocks at three");
   foreach(var pair in new[]{(Block:iron,Potence:4),(Block:nickel,Potence:5),(Block:chromite,Potence:6)}){Run(pair.Block,pair.Potence-1,DigMode.Standard,0);Check(Run(pair.Block,pair.Potence,DigMode.Standard,1).Length>0,"next native ore tier unlocks correctly");}
   feather=Run(copper,3,DigMode.Feather,1);Check(feather.Length==1&&feather[0].Block?.Id==copper.Id,"Feather retains exact ore variant");
   api.World.BlockAccessor.SetBlock(rock.Id,p);Check((int)apply.Invoke(Runtime(false),new object[]{null,p.dimension,area,10,DigMode.Feather})==0&&api.World.BlockAccessor.GetBlock(p).Id==rock.Id,"denied editing cannot break blocks");
   var chest=Find("chest-east");api.World.BlockAccessor.SetBlock(chest.Id,p);var be=api.World.BlockAccessor.GetBlockEntity(p);Check(be!=null,"native chest block entity");be.GetType().GetField("type",all).SetValue(be,"golden");var inventory=(InventoryBase)be.GetType().GetProperty("Inventory",all).GetValue(be);inventory[0].Itemstack=new ItemStack(support,7);
   var beforeChest=api.World.LoadedEntities.Keys.ToHashSet();Check((int)apply.Invoke(runtime,new object[]{null,p.dimension,area,2,DigMode.Feather})==1,"Feather chest break");var chestDrops=api.World.LoadedEntities.Values.OfType<EntityItem>().Where(e=>!beforeChest.Contains(e.EntityId)&&e.Alive).ToArray();Check(chestDrops.Where(e=>e.Itemstack.Block?.Id==support.Id).Sum(e=>e.Itemstack.StackSize)==7,"container contents spill exactly once");Check(chestDrops.Count(e=>e.Itemstack.Block?.Id==chest.Id&&e.Itemstack.Attributes.GetString("type")=="golden")==1,"Feather retains chest subtype");foreach(var e in chestDrops)e.Die(EnumDespawnReason.Removed);
   var native=api.World.GetType().Assembly;object New(string name)=>Activator.CreateInstance(native.GetType("Vintagestory.Server."+name));void Field(object o,string name,object value)=>o.GetType().GetField(name,all).SetValue(o,value);
   var entity=new EntityPlayer{World=api.World,Api=api,EntityId=-9933};var wd=New("ServerWorldPlayerData");Field(wd,"PlayerUID","dig-player");Field(wd,"connected",true);Field(wd,"Entityplayer",entity);Field(wd,"GameMode",EnumGameMode.Creative);var sd=New("ServerPlayerData");Field(sd,"PlayerUID","dig-player");Field(sd,"RoleCode","crplayer");var player=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(native.GetType("Vintagestory.Server.ServerPlayer"));Field(player,"server",api.World);Field(player,"worlddata",wd);Field(player,"serverdata",sd);var user=(IServerPlayer)player;
   Check(Run(rock,3,DigMode.Standard,1,user).Any(d=>d.Class==EnumItemClass.Item&&d.Collectible.Code.Path=="stone-granite"),"Creative Standard retains mining drops");
   api.World.BlockAccessor.SetBlock(rock.Id,p);var reinforcement=api.ModLoader.GetModSystem("Vintagestory.GameContent.ModSystemBlockReinforcement");Check(reinforcement!=null,"native reinforcement system");Check((bool)reinforcement.GetType().GetMethod("StrengthenBlock").Invoke(reinforcement,new object[]{p,user,10,0}),"create native reinforced block");
   try{Check((int)apply.Invoke(runtime,new object[]{user,p.dimension,area,3,DigMode.Feather})==0&&api.World.BlockAccessor.GetBlock(p).Id==rock.Id,"Feather honors native reinforcement veto");}finally{reinforcement.GetType().GetMethod("ClearReinforcement").Invoke(reinforcement,new object[]{p});}
   var production=Activator.CreateInstance(type,all,null,new object[]{api,null},null);api.World.BlockAccessor.SetBlock(dirt.Id,p);
   bool Deny(IServerPlayer who,BlockSelection selection,out string claimant){claimant="Dig integration denial";return false;}api.Event.CanPlaceOrBreakBlock+=Deny;try{Check((int)apply.Invoke(production,new object[]{user,p.dimension,area,10,DigMode.Standard})==0&&api.World.BlockAccessor.GetBlock(p).Id==dirt.Id,"production claim/build access denial");}finally{api.Event.CanPlaceOrBreakBlock-=Deny;}
   api.Logger.Notification("SW DIG PASSED: native dirt/wood/rock/ore tier progression; Standard fragments and ore drops; Feather exact block and ore variants; container contents/subtype retained without duplication; Creative drops, build denial and native reinforcement veto");return TextCommandResult.Success("Dig native checks passed");
  });
  api.ChatCommands.Create("swdelivery").RequiresPrivilege("controlserver").HandleWith(_=>{
   bool failed=false;void Check(bool value,string message){if(!value){failed=true;api.Logger.Error("SW Delivery FAILED: "+message);}}
   void Later(int ms,Action action)=>api.Event.RegisterCallback(dt=>{try{action();}catch(Exception ex){failed=true;api.Logger.Error("SW Delivery exception: "+ex);}},ms);
   const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   var p=api.World.DefaultSpawnPosition.AsBlockPos.Add(4,20,8);p.Y=Math.Min(220,p.Y);
   var stone=api.World.GetBlock(new AssetLocation("game:stonebricks-granite"));
   for(int x=-2;x<23;x++)for(int z=-2;z<3;z++)for(int y=0;y<8;y++)api.World.BlockAccessor.SetBlock(0,p.AddCopy(x,y,z));
   var actor=api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("swprobe:actor")));actor.Pos.SetPos(p.X+1.5,p.Y,p.Z+.5);api.World.SpawnEntity(actor);var health=actor.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>();
   var native=api.World.GetType().Assembly;object New(string name)=>Activator.CreateInstance(native.GetType("Vintagestory.Server."+name));
   void Field(object o,string name,object value)=>o.GetType().GetField(name,all).SetValue(o,value);
   var entity=new EntityPlayer{World=api.World,Api=api,EntityId=-9922};entity.Pos.SetPos(p.X+.5,p.Y+1.5,p.Z+.5);entity.Pos.Yaw=GameMath.PI*1.5f;entity.WatchedAttributes.SetString("playerUID","delivery-player");
   var wd=New("ServerWorldPlayerData");Field(wd,"PlayerUID","delivery-player");Field(wd,"connected",true);Field(wd,"Entityplayer",entity);Field(wd,"GameMode",EnumGameMode.Survival);
   var sd=New("ServerPlayerData");Field(sd,"PlayerUID","delivery-player");Field(sd,"RoleCode","suplayer");
   var user=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(native.GetType("Vintagestory.Server.ServerPlayer"));Field(user,"server",api.World);Field(user,"worlddata",wd);Field(user,"serverdata",sd);
   var connected=Activator.CreateInstance(native.GetType("Vintagestory.Server.ConnectedClient"),new object[]{9997});Field(connected,"worlddata",wd);Field(connected,"clientStateOnServer",EnumClientState.Playing);Field(user,"client",connected);var player=(IServerPlayer)user;
   var adapter=(ISpellWorld)Activator.CreateInstance(typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.WorldAdapter"),all,null,new object[]{api,player},null);
   var shape=api.Assets.Get(new AssetLocation("syntacticwizardry:shapes/entity/missile.json")).ToObject<Shape>();Check(shape.Elements.Length==1,"native projectile shape asset parses");
   var registry=new Registry();var engine=new Engine(registry);var root=new ShapeResolution(new Vector3(p.X+.5f,p.Y+1.5f,p.Z+.5f),Vector3.UnitX,Vector3.UnitY,null,new HashSet<Voxel>(),null);
   Spell Plan(string first)=>new(){Name="Delivery probe",Cells=new(){new(){Row=0,Id=first,Settings=first=="touch"?new(){{"target_type",1}}:new()},new(){Row=1,Id="restore"}}};
   void Reset(){health.Health=50;actor.SetActivityRunning("invulnerable",0);actor.Pos.Motion.Set(0,0,0);}
   var delivery=api.ModLoader.GetModSystem<DeliveryRuntime>();var flights=(System.Collections.IDictionary)typeof(DeliveryRuntime).GetField("flights",all).GetValue(delivery);
   Later(1200,()=>{
    Check(adapter.Touch(root,TargetMode.Entities)?.DirectEntity==actor.EntityId,"Touch acquires creature inside 2-metre reach");
    Reset();Check(engine.Execute(adapter,Plan("touch"),root)==1&&health.Health>50.5f,"Touch immediately delivers native healing");
    actor.Pos.SetPos(p.X+3.5,p.Y,p.Z+.5);Check(adapter.Touch(root,TargetMode.Entities)==null,"Touch rejects creature outside 2-metre reach");
    api.World.BlockAccessor.SetBlock(stone.Id,p.AddCopy(1,1,0));Check(adapter.Touch(root,TargetMode.Blocks)?.Voxels.Contains(new Voxel(p.X+1,p.Y+1,p.Z))==true,"Touch selects a contacted block");Check(adapter.Touch(root,TargetMode.Entities)==null,"Touch cannot hit through solid block");api.World.BlockAccessor.SetBlock(0,p.AddCopy(1,1,0));
    actor.Pos.SetPos(p.X+5.5,p.Y,p.Z+.5);Reset();Check(engine.Execute(adapter,Plan("missile"),root)==1&&Math.Abs(health.Health-50)<.1f&&flights.Count==1,"Missile is a real delayed entity, not immediate healing");
   });
   Later(1850,()=>{
    Check(health.Health>50.5f&&flights.Count==0,"Missile hits living target exactly once");Reset();api.World.BlockAccessor.SetBlock(stone.Id,p.AddCopy(3,1,0));engine.Execute(adapter,Plan("missile"),root);
   });
   Later(2400,()=>{
    Check(Math.Abs(health.Health-50)<.1f&&flights.Count==0,"solid wall consumes Missile before creature behind it (health="+health.Health+", flights="+flights.Count+")");actor.Pos.SetPos(p.X+4.8,p.Y,p.Z+.5);Reset();
    var field=new Spell{Name="delivered field",Cells=new(){new(){Row=0,Id="missile"},new(){Row=1,Id="sphere"},new(){Row=2,Id="gravity",Settings=new(){{"potence",10},{"gravity_mode",1}}},new(){Row=2,Column=1,Id="duration",Settings=new(){{"duration",1}}}}};
    engine.Execute(adapter,field,root);Check(actor.Pos.Motion.Length()==0,"Gravity waits for Missile impact");
   });
   Later(2900,()=>{Check(actor.Pos.Motion.X>0,"Missile impact delivers Sphere and sustained Gravity to creature, not caster");});
   Later(3900,()=>{
    var queue=(DurationQueue)typeof(EffectsRuntime).GetField("durations",all).GetValue(api.ModLoader.GetModSystem<EffectsRuntime>());Check(queue.Count==0,"delivered Duration expires from impact time");api.World.BlockAccessor.SetBlock(0,p.AddCopy(3,1,0));actor.Pos.SetPos(p.X+19,p.Y,p.Z+.5);Reset();engine.Execute(adapter,Plan("missile"),root);
   });
   Later(4700,()=>{Check(flights.Count==0&&Math.Abs(health.Health-50)<.1f,"Missile expires at sixteen blocks without hitting distant creature (health="+health.Health+", flights="+flights.Count+")");engine.Execute(adapter,Plan("missile"),root);typeof(DeliveryRuntime).GetMethod("Disconnect",all).Invoke(delivery,new object[]{player});Check(flights.Count==0,"disconnect removes pending projectile");actor.Die(EnumDespawnReason.Removed);if(!failed)api.Logger.Notification("SW DELIVERY PASSED: native melee Touch/contact/occlusion and healing; delayed Missile entity hit, wall impact, Sphere + Gravity + Duration continuation, range expiry and disconnect cleanup");});
   return TextCommandResult.Success("Delivery native tests started");
  });
  api.ChatCommands.Create("swduration").RequiresPrivilege("controlserver").HandleWith(_=>{
   bool failed=false;void Check(bool value,string message){if(!value){failed=true;api.Logger.Error("SW Duration FAILED: "+message);}}
   const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   var p=api.World.DefaultSpawnPosition.AsBlockPos.Add(8,20,8);p.Y=Math.Min(220,p.Y);
   api.WorldManager.LoadChunkColumn(p.X>>5,p.Z>>5,true);
   for(int x=-5;x<9;x++)for(int z=-4;z<5;z++)for(int y=-2;y<9;y++)api.World.BlockAccessor.SetBlock(0,p.AddCopy(x,y,z));
   var actor=api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("swprobe:actor")));actor.Pos.SetPos(p.X+8,p.Y,p.Z+.5);api.World.SpawnEntity(actor);
   var native=api.World.GetType().Assembly;object New(string name)=>Activator.CreateInstance(native.GetType("Vintagestory.Server."+name));
   void Field(object o,string name,object value)=>o.GetType().GetField(name,all).SetValue(o,value);
   var entity=new EntityPlayer{World=api.World,Api=api,EntityId=-9911};entity.Pos.SetPos(p.X-4,p.Y,p.Z);entity.WatchedAttributes.SetString("playerUID","duration-player");
   var wd=New("ServerWorldPlayerData");Field(wd,"PlayerUID","duration-player");Field(wd,"connected",true);Field(wd,"Entityplayer",entity);Field(wd,"GameMode",EnumGameMode.Survival);
   var sd=New("ServerPlayerData");Field(sd,"PlayerUID","duration-player");Field(sd,"RoleCode","suplayer");
   var user=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(native.GetType("Vintagestory.Server.ServerPlayer"));Field(user,"server",api.World);Field(user,"worlddata",wd);Field(user,"serverdata",sd);
   var connected=Activator.CreateInstance(native.GetType("Vintagestory.Server.ConnectedClient"),new object[]{9998});Field(connected,"worlddata",wd);Field(connected,"clientStateOnServer",EnumClientState.Playing);Field(user,"client",connected);
   var player=(IServerPlayer)user;Check(player.ConnectionState==EnumClientState.Playing&&player.HasPrivilege("attackcreatures"),"native owner state and privileges");
   var adapter=(ISpellWorld)Activator.CreateInstance(typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.WorldAdapter"),all,null,new object[]{api,player},null);
   var spell=new Spell{Name="Duration probe",Cells=new(){new(){Row=0,Id="target"},new(){Row=1,Id="sphere"},new(){Row=2,Id="gravity",Settings=new(){{"potence",10},{"gravity_mode",1}}},new(){Row=2,Column=1,Id="duration",Settings=new(){{"duration",3}}}}};
   var center=new Vector3(p.X+.5f,p.Y+.5f,p.Z+.5f);var voxels=SpatialGeometry.Sphere(center,3,3,0);var area=new ShapeResolution(center,Vector3.UnitX,Vector3.UnitY,null,voxels,null);
   var definition=new Registry()["gravity"];var context=new SyntacticWizardry.Core.ExecutionContext(adapter,spell,spell.Cells[2],area,_=>true,3000);
   Check(definition.Apply(context)==0,"initially empty field");adapter.Sustain(context,definition);
   var effects=api.ModLoader.GetModSystem<EffectsRuntime>();var queue=(DurationQueue)typeof(EffectsRuntime).GetField("durations",all).GetValue(effects);Check(queue.Count==1,"native field registered despite no initial hits");
   var savedVoxels=new HashSet<Voxel>(voxels);Check(savedVoxels.All(v=>api.World.BlockAccessor.GetChunkAtBlockPos(new BlockPos(v.X,v.Y,v.Z,p.dimension))!=null),"field chunks loaded before registration");spell.Cells[2].Settings["gravity_mode"]=0;voxels.Clear();
   api.Event.RegisterCallback(dt=>{actor.Pos.SetPos(p.X+1.5,p.Y,p.Z+.5);actor.Pos.Motion.Set(0,0,0);},200);
   api.Event.RegisterCallback(dt=>{
    Check(actor.Pos.Motion.X>0,"late entrant repeatedly repelled using frozen shape and settings (queue="+queue.Count+", alive="+entity.Alive+", connected="+player.ConnectionState+", target="+adapter.CanMove(actor.EntityId)+", living="+adapter.LivingIn(savedVoxels).Count()+", motion="+actor.Pos.Motion+")");actor.Pos.SetPos(p.X+8,p.Y,p.Z+.5);actor.Pos.Motion.Set(0,0,0);
   },1200);
   api.Event.RegisterCallback(dt=>{Check(actor.Pos.Motion.Length()==0,"leaving shape stops force");actor.Pos.SetPos(p.X+1.5,p.Y,p.Z+.5);},1800);
   api.Event.RegisterCallback(dt=>{Check(actor.Pos.Motion.X>0,"reentering field restores force");},2400);
   api.Event.RegisterCallback(dt=>{actor.Pos.Motion.Set(0,0,0);},3150);
   api.Event.RegisterCallback(dt=>{
    Check(queue.Count==0&&actor.Pos.Motion.Length()==0,"field stops at three-second deadline");
    adapter.Sustain(context,definition);Check(queue.Count==1,"register cancellation probe");typeof(EffectsRuntime).GetMethod("DisconnectDuration",all).Invoke(effects,new object[]{player});Check(queue.Count==0,"disconnect removes field immediately");
    actor.Die(EnumDespawnReason.Removed);if(!failed)api.Logger.Notification("SW DURATION PASSED: native empty field, late entry, fixed shape/settings after edits, exit/reentry, repeated Gravity, exact expiry and disconnect cleanup");
   },3450);
   return TextCommandResult.Success("Duration native field tests started");
  });
  api.ChatCommands.Create("swgravity").RequiresPrivilege("controlserver").HandleWith(_=>{
   void Check(bool value,string message){if(!value)throw new Exception("SW gravity: "+message);}
   const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   var p=api.World.DefaultSpawnPosition.AsBlockPos.Add(0,20,16);p.Y=Math.Min(220,p.Y);var block=api.World.GetBlock(new AssetLocation("game:stonebricks-granite"));
   for(int x=-2;x<8;x++)for(int z=-1;z<7;z++)for(int y=-2;y<8;y++)api.World.BlockAccessor.SetBlock(0,p.AddCopy(x,y,z));
   for(int y=-2;y<8;y++)api.World.BlockAccessor.SetBlock(block.Id,p.AddCopy(3,y,4));
   var runtimeType=typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.MoveRuntime");
   var runtime=Activator.CreateInstance(runtimeType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{api,(System.Func<string,BlockPos,bool>)((owner,pos)=>true),(System.Func<string,bool>)(owner=>true),(System.Func<string,Entity,bool>)((owner,e)=>true)},null);
   var effects=api.ModLoader.GetModSystem<EffectsRuntime>();var field=typeof(EffectsRuntime).GetField("Blocks",BindingFlags.Instance|BindingFlags.NonPublic);var previous=field.GetValue(effects);field.SetValue(effects,runtime);
   var launch=runtimeType.GetMethods(BindingFlags.Instance|BindingFlags.NonPublic).First(m=>m.Name=="Launch"&&m.GetParameters().Length==8);
   int Launch(int z,bool repel,Vector3 center,string owner="gravity-owner",int milliseconds=0){var pos=p.AddCopy(0,0,z);api.World.BlockAccessor.SetBlock(block.Id,pos);var area=new ShapeResolution(center,Vector3.UnitX,Vector3.UnitY,null,new HashSet<Voxel>{new(pos.X,pos.Y,pos.Z)},null);return (int)launch.Invoke(runtime,new object[]{owner,p.dimension,area,false,10,center,repel,milliseconds});}
   Check(Launch(0,false,new Vector3(p.X+3.5f,p.Y+.5f,p.Z+.5f))==1,"Attract launch");
   Check(Launch(4,true,new Vector3(p.X-2,p.Y+.5f,p.Z+4.5f))==1,"Repel launch");
   Check(Launch(8,true,new Vector3(p.X-2,p.Y+.5f,p.Z+8.5f),"gravity-short",1000)==1,"timed block launch");
   var groups=(System.Collections.IDictionary)runtimeType.GetField("groups",all).GetValue(runtime);
   var shortGroup=groups.Values.Cast<object>().Single(g=>(string)g.GetType().GetField("Owner",all).GetValue(g)=="gravity-short");
   var members=(System.Collections.IList)shortGroup.GetType().GetField("Members",all).GetValue(shortGroup);var member=members[0];var timedBody=(EntityMovedBlock)member.GetType().GetField("Entity",all).GetValue(member);
   Check(timedBody.Attributes.GetInt("swGravityTicks")==20,"remaining Duration converted to block lifetime");
   var actor=api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("swprobe:actor")));actor.Pos.SetPos(p.X+1.6,p.Y-1,p.Z+4.5);api.World.SpawnEntity(actor);
   var drive=typeof(EffectsRuntime).GetMethod("ApplyGravityMotion",BindingFlags.Static|BindingFlags.NonPublic);actor.Pos.Motion.Set(1,1,1);drive.Invoke(null,new object[]{actor,Vector3.UnitX,6});Check(Math.Abs(actor.Pos.Motion.X-.016/3)<1e-6&&actor.Pos.Motion.Y==0,"native actor force units and immobilization");actor.Pos.Motion.Set(0,0,0);
   api.Event.RegisterCallback(dt=>{
    try{
     var bodies=api.World.GetEntitiesAround(p.ToVec3d(),15,15).OfType<EntityMovedBlock>().Where(e=>e.Alive&&e.Attributes.GetString("swOwner")=="gravity-owner").ToArray();
     Check(bodies.Length==1,"Attract consumes only the body reaching center; Repel survives");var body=bodies[0];
     Check(body.Pos.X>p.X+.5&&body.Pos.X<p.X+3,"Repel moves but cannot cross solid wall");
     Check(body.Attributes.GetBool("swGravityBlock")&&body.Attributes.GetBool("swGravityRepel"),"Gravity mode persisted on native block body");
     Check(actor.Pos.X>p.X+1.6,"midair block contact pushes actor");Check(actor.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>().Health==100,"Gravity contact never deals impact damage");
     Check(!timedBody.Attributes.GetBool("swGravityBlock")&&timedBody.Attributes.GetBool("swGravityNoImpact"),"timed block released from field while retaining no-impact rule");if(timedBody.Alive)timedBody.Die(EnumDespawnReason.Removed);
     api.Logger.Notification("SW GRAVITY PASSED: native force units, Attract center consumption, Repel terrain clipping, airborne contacts without damage, persisted body mode; one-second Duration releases block with no impact damage");
     foreach(var b in bodies)b.Die(EnumDespawnReason.Removed);actor.Die(EnumDespawnReason.Removed);
    }finally{field.SetValue(effects,previous);}
   },3500);
   return TextCommandResult.Success("Gravity tests started");
  });
  api.ChatCommands.Create("swsupport").RequiresPrivilege("controlserver").HandleWith(_=>{
   void Check(bool value,string message){if(!value)throw new Exception("SW support: "+message);}
   var p=api.World.DefaultSpawnPosition.AsBlockPos.Add(0,12,24);
   var actor=api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("swprobe:actor")));actor.Pos.SetPos(p);api.World.SpawnEntity(actor);
   var health=actor.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>();
   var support=api.ModLoader.GetModSystem<SupportRuntime>();const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   object Call(object instance,string method,params object[] values)=>instance.GetType().GetMethod(method,all).Invoke(instance,values);
   void Hit(EnumDamageType type,float amount){actor.SetActivityRunning("invulnerable",0);actor.ReceiveDamage(new DamageSource{Source=EnumDamageSource.Internal,Type=type,KnockbackStrength=0},amount);}
   Check((bool)Call(support,"ApplyProtection",actor,ProtectionKind.Physical,2,1f),"apply typed protection");health.Health=100;Hit(EnumDamageType.BluntAttack,10);Check(Math.Abs(health.Health-94)<.001,"native damage hook must reduce physical damage forty percent");
   health.Health=50;Hit(EnumDamageType.Heal,10);Check(Math.Abs(health.Health-60)<.001,"protection must not reduce healing");Hit(EnumDamageType.Fire,10);Check(Math.Abs(health.Health-50)<.001,"typed protection must not reduce other damage");
   Call(support,"ApplyProtection",actor,ProtectionKind.All,10,1f);Hit(EnumDamageType.Fire,10);Check(Math.Abs(health.Health-50)<.001,"All ten must provide immunity");
   var storage=api.ModLoader.GetModSystem<StorageRuntime>();string owner="support-storage-test";
   var first=(InventoryBase)Call(storage,"CreateInventory",owner,"swstorage-test-first");var stone=api.World.GetBlock(new AssetLocation("game:stonebricks-granite"));first[0].Itemstack=new ItemStack(stone,7);first[95].Itemstack=new ItemStack(stone,3);
   first.GetType().GetField("Capacity",all).SetValue(first,10);Call(storage,"SaveInventory",owner,first);Check(first.Count==10,"lower storage potence exposes only ten slots");
   bool hidden=false;try{var slot=first[95];}catch(ArgumentOutOfRangeException){hidden=true;}Check(hidden,"hidden slot must not be addressable by a low-capacity view");
   var second=(InventoryBase)Call(storage,"CreateInventory",owner,"swstorage-test-second");Check(second.Count==100&&second[95].StackSize==3&&second[0].StackSize==7,"high slots survive a low-capacity save and native item resolution");
   second.OnOwningEntityDeath(p.ToVec3d());Check(second[95].StackSize==3&&second[0].StackSize==7,"storage must not drop on death");Call(storage,"SaveInventory",owner,second);Call(storage,"Load");
   var third=(InventoryBase)Call(storage,"CreateInventory",owner,"swstorage-test-third");Check(third[95].StackSize==3&&third[0].StackSize==7,"storage persists in world save data");
   api.Logger.Notification("SW STORAGE PASSED: native inventory persistence, high-slot preservation, capacity enforcement and death retention");
   var native=api.World.GetType().Assembly;object New(string name)=>Activator.CreateInstance(native.GetType("Vintagestory.Server."+name));
   void Field(object instance,string name,object value)=>instance.GetType().GetField(name,all).SetValue(instance,value);
   var entity=new EntityPlayer{World=api.World,Api=api,EntityId=-9001};entity.WatchedAttributes.SetString("playerUID","support-player");
   var worldData=New("ServerWorldPlayerData");Field(worldData,"PlayerUID","support-player");Field(worldData,"connected",true);Field(worldData,"Entityplayer",entity);Field(worldData,"GameMode",EnumGameMode.Survival);
   var serverData=New("ServerPlayerData");Field(serverData,"PlayerUID","support-player");Field(serverData,"RoleCode","suplayer");
   var player=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(native.GetType("Vintagestory.Server.ServerPlayer"));Field(player,"server",api.World);Field(player,"worlddata",worldData);Field(player,"serverdata",serverData);
   var connected=Activator.CreateInstance(native.GetType("Vintagestory.Server.ConnectedClient"),new object[]{9999});Field(connected,"worlddata",worldData);Field(player,"client",connected);
   var user=(IServerPlayer)player;user.WorldData.FreeMove=false;user.WorldData.NoClip=false;
   Check((bool)Call(support,"ApplyFlightTo",entity,user,8,1f)&&user.WorldData.FreeMove,"Flight eight enables native flight");Check(!user.WorldData.NoClip&&user.WorldData.CurrentGameMode==EnumGameMode.Survival,"Flight must not grant noclip or change game mode");
   Call(support,"ApplyFlightTo",entity,user,4,1f);Check(!user.WorldData.FreeMove,"lowering Flight tier restores previous flight state");Call(support,"ApplyFlightTo",entity,user,8,1f);
   api.Event.RegisterCallback(dt=>{
    Check(!user.WorldData.FreeMove&&entity.WatchedAttributes.GetInt("swFlightPotence")==0,"flight expires and restores native movement state");
    user.WorldData.FreeMove=true;Call(support,"ApplyFlightTo",entity,user,8,1f);Call(support,"Disconnect",user);Check(user.WorldData.FreeMove,"disconnect preserves preexisting flight");
    user.WorldData.FreeMove=false;Call(support,"ApplyFlightTo",entity,user,8,1f);Call(support,"Disconnect",user);Check(!user.WorldData.FreeMove,"disconnect removes spell-granted flight");
    health.Health=100;Hit(EnumDamageType.BluntAttack,10);Check(Math.Abs(health.Health-90)<.001,"protection expires in native damage handling");actor.Die(EnumDespawnReason.Removed);
    api.Logger.Notification("SW SUPPORT PASSED: native Protection damage/healing/expiry; native Flight grant/tier change/expiry/disconnect restoration without noclip; 100-slot Storage persistence, hidden-slot preservation, capacity enforcement and death retention");
   },1400);
   return TextCommandResult.Success("SW support tests started");
  });
  api.ChatCommands.Create("swdirectional").RequiresPrivilege("controlserver").HandleWith(_=>{
   var p=api.World.DefaultSpawnPosition.AsBlockPos;p.Y=Math.Min(220,p.Y+20);p.Z+=16;
   var block=api.World.GetBlock(new AssetLocation("game:stonebricks-granite"));
   for(int x=-2;x<12;x++)for(int z=-1;z<2;z++)for(int y=0;y<8;y++)api.World.BlockAccessor.SetBlock(y==0?block.Id:0,p.AddCopy(x,y,z));
   var actor=api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("swprobe:actor")));actor.Pos.SetPos(p.X+.5,p.Y+1,p.Z+.5);api.World.SpawnEntity(actor);
   var native=api.World.GetType().Assembly;const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   object New(string name)=>Activator.CreateInstance(native.GetType("Vintagestory.Server."+name));
   void Field(object instance,string name,object value)=>instance.GetType().GetField(name,all).SetValue(instance,value);
   var worldData=New("ServerWorldPlayerData");Field(worldData,"PlayerUID","landing-test");Field(worldData,"connected",true);Field(worldData,"GameMode",EnumGameMode.Creative);Field(worldData,"Entityplayer",new EntityPlayer{World=api.World,Api=api});
   var serverData=New("ServerPlayerData");Field(serverData,"PlayerUID","landing-test");Field(serverData,"RoleCode","crplayer");
   var player=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(native.GetType("Vintagestory.Server.ServerPlayer"));Field(player,"server",api.World);Field(player,"worlddata",worldData);Field(player,"serverdata",serverData);
   var user=(IServerPlayer)player;
   void Check(bool value,string message){if(!value)throw new Exception("SW Directional: "+message);}
   bool DenyEdits(IServerPlayer who,BlockSelection selection,out string claimant){claimant="integration block-edit denial";return false;}
   api.Event.CanPlaceOrBreakBlock+=DenyEdits;
   Check(api.World.Claims.TestAccess(user,p,EnumBlockAccessFlags.Traverse)!=EnumWorldAccessResponse.Granted,"old traversal call should incorrectly consult block-edit denial");
   var type=typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.TravelRuntime");
   var traversal=type.GetMethod("HasTraversalAccess",BindingFlags.Static|BindingFlags.NonPublic);
   Check((bool)traversal.Invoke(null,new object[]{user,null}),"production null claim lookup must be accepted");
   Check((bool)traversal.Invoke(null,new object[]{user,new[]{new LandClaim{AllowTraverseEveryone=true}}}),"public claim allows traversal");
   Check(!(bool)traversal.Invoke(null,new object[]{user,new[]{new LandClaim{ProtectionLevel=int.MaxValue,OwnedByPlayerUid="someone-else"}}}),"restricted claim must remain blocked");
   bool Enter(string owner,BlockPos pos)=>(bool)traversal.Invoke(null,new object[]{user,null});
   var runtime=Activator.CreateInstance(type,all,null,new object[]{api,(System.Func<string,BlockPos,bool>)Enter},null);
   var area=new ShapeResolution(new Vector3(p.X+.5f,p.Y+1,p.Z+.5f),Vector3.UnitX,Vector3.UnitY,null,new HashSet<Voxel>(),null);
   Check((bool)type.GetMethod("Request",all).Invoke(runtime,new object[]{"landing-test",actor,actor,area,TeleportMode.Directional,8}),"self teleport request");
   api.Event.RegisterCallback(dt=>{
    api.Event.CanPlaceOrBreakBlock-=DenyEdits;
    Check(Math.Abs(actor.Pos.X-(p.X+8.5))<.001&&Math.Abs(actor.Pos.Y-(p.Y+1))<.001,"Potence eight must move exactly eight cells across flat ground");
    actor.Die(EnumDespawnReason.Removed);((IDisposable)runtime).Dispose();
    api.Logger.Notification("SW DIRECTIONAL PASSED: null claims accepted by production helper, restricted claim denied; self teleport moved exactly eight cells through null-claim validation despite block-edit denial");
   },1000);
   return TextCommandResult.Success("SW Directional regression started");
  });
  api.ChatCommands.Create("swtravel").RequiresPrivilege("controlserver").HandleWith(_=>{
   var p=api.World.DefaultSpawnPosition.AsBlockPos;p.Y=Math.Min(220,p.Y+20);p.Z+=8;
   var block=api.World.GetBlock(new AssetLocation("game:stonebricks-granite"));
   for(int x=-5;x<22;x++)for(int z=-3;z<4;z++)for(int y=0;y<8;y++)api.World.BlockAccessor.SetBlock(y==0?block.Id:0,p.AddCopy(x,y,z));
   Entity Actor(double x){var e=api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("swprobe:actor")));e.Pos.SetPos(x,p.Y+1,p.Z+.5);api.World.SpawnEntity(e);return e;}
   var caster=Actor(p.X-3);var target=Actor(p.X+3);
   var ch=caster.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>();var th=target.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>();ch.Health=50;th.Health=80;
   var type=typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.TravelRuntime");
   var runtime=Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{api,(System.Func<string,BlockPos,bool>)((owner,pos)=>true)},null);
   object Call(string method,params object[] values)=>type.GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(runtime,values);
   void Check(bool value,string message){if(!value)throw new Exception("SW travel: "+message);}
   float drained=(float)Call("Siphon",caster,target,SiphonResource.Health,false,3);
   Check(drained==4&&th.Health==76&&ch.Health==52,"Drain health conversion");
   float sent=(float)Call("Siphon",caster,target,SiphonResource.Health,true,3);
   Check(sent==4&&ch.Health==48&&th.Health==78,"Send health conversion");
   target.SetActivityRunning("invulnerable",0);
   Call("Siphon",caster,target,SiphonResource.Mana,false,3);
   Check(caster.WatchedAttributes.GetFloat("syntacticwizardrymana")==1,"Mana conversion from actual damage");
   target.SetActivityRunning("invulnerable",10000);float before=ch.Health;
   Check((float)Call("Siphon",caster,target,SiphonResource.Health,false,3)==0&&ch.Health==before,"immunity must not create healing");
   target.SetActivityRunning("invulnerable",0);
   var area=new ShapeResolution(new Vector3(p.X+.5f,p.Y+.5f,p.Z+.5f),Vector3.UnitX,Vector3.UnitY,Vector3.UnitY,new HashSet<Voxel>{new(p.X,p.Y,p.Z)},null);
   Check((bool)Call("Mark","travel-test",p.dimension,area),"Mark surface");
   var saved=(RecallMark)Call("GetMark","travel-test");Check(saved.X==p.X&&saved.Y==p.Y+1&&saved.Z==p.Z,"Mark above surface");
   Call("Load");Check((RecallMark)Call("GetMark","travel-test")==saved,"saved world mark round trip");
   var destination=new EntityPos(p.X+.5,p.Y+1,p.Z+.5);api.World.BlockAccessor.SetBlock(block.Id,p.AddCopy(0,3,0));
   Check(!(bool)Call("CanFit","travel-test",target,destination,false),"full body must reject low ceiling");
   api.World.BlockAccessor.SetBlock(0,p.AddCopy(0,3,0));Check((bool)Call("CanFit","travel-test",target,destination,false),"clear body space accepted");
   target.Pos.Motion.Set(1,2,3);
   Check((bool)Call("Request","travel-test",caster,target,area,TeleportMode.Recall,1),"Recall scheduled");
   api.Event.RegisterCallback(dt=>{
    Check(Math.Abs(target.Pos.X-destination.X)<.001&&Math.Abs(target.Pos.Y-destination.Y)<.001&&Math.Abs(target.Pos.Z-destination.Z)<.001,"Recall destination");
    Check(target.Pos.Motion.Length()<.001,"Recall clears momentum");
    Check((bool)Call("Request","travel-test",caster,target,area,TeleportMode.Directional,8),"Directional scheduled");
    api.Event.RegisterCallback(dt2=>{
     Check(Math.Abs(target.Pos.X-(p.X+8.5))<.001,"Directional potence range");
     Check(!(bool)Call("Request","travel-test",caster,target,area,TeleportMode.Home,1),"Home rejects non-player");
     caster.Die(EnumDespawnReason.Removed);target.Die(EnumDespawnReason.Removed);((IDisposable)runtime).Dispose();
     var main=typeof(EffectsRuntime).GetField("TravelMagic",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(api.ModLoader.GetModSystem<EffectsRuntime>());type.GetMethod("Load",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(main,null);
     api.Logger.Notification("SW TRAVEL PASSED: Siphon Drain/Send/Mana/immunity, persistent Mark, clear and blocked body fit, Recall, Directional range and momentum reset");
    },800);
   },800);
   return TextCommandResult.Success("SW travel test started");
  });
  api.ChatCommands.Create("swphysics").RequiresPrivilege("controlserver").HandleWith(_=>{
   var p=api.World.DefaultSpawnPosition.AsBlockPos;p.Y=Math.Min(220,p.Y+20);
   var block=api.World.GetBlock(new AssetLocation("game:stonebricks-granite"));
   for(int x=-1;x<40;x++)for(int z=-1;z<4;z++)for(int y=-10;y<3;y++)api.World.BlockAccessor.SetBlock(y==-10?block.Id:0,p.AddCopy(x,y,z));
   for(int y=-9;y<3;y++)api.World.BlockAccessor.SetBlock(block.Id,p.AddCopy(3,y,0));
   api.World.BlockAccessor.SetBlock(block.Id,p);api.World.BlockAccessor.SetBlock(block.Id,p.AddCopy(0,0,1));
   var runtimeType=typeof(EffectsRuntime).Assembly.GetType("SyntacticWizardry.Game.MoveRuntime");
   var runtime=Activator.CreateInstance(runtimeType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{api,(System.Func<string,BlockPos,bool>)((owner,pos)=>true),(System.Func<string,bool>)(owner=>true),(System.Func<string,Entity,bool>)((owner,e)=>true)},null);
   var effects=api.ModLoader.GetModSystem<EffectsRuntime>();var field=typeof(EffectsRuntime).GetField("Blocks",BindingFlags.Instance|BindingFlags.NonPublic);var previous=field.GetValue(effects);field.SetValue(effects,runtime);
   var voxels=new HashSet<Voxel>{new(p.X,p.Y,p.Z),new(p.X,p.Y,p.Z+1)};
   var area=new ShapeResolution(new Vector3(p.X+.5f,p.Y+.5f,p.Z+.5f),Vector3.UnitX,Vector3.UnitY,null,voxels,null);
   int count=(int)runtimeType.GetMethods(BindingFlags.Instance|BindingFlags.NonPublic).First(m=>m.Name=="Launch"&&m.GetParameters().Length==8).Invoke(runtime,new object[]{"smoke-owner",p.dimension,area,false,10,null,false,0});
   var actor=api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("swprobe:actor")));
   actor.Pos.SetPos(p.X+18,p.Y-5,p.Z+1.5);api.World.SpawnEntity(actor);
   if(count!=2)throw new Exception("Did not launch both rigid members: "+count);
   api.Event.RegisterCallback(dt=>{
    field.SetValue(effects,previous);
    var found=new List<BlockPos>();for(int x=-1;x<40;x++)for(int z=0;z<2;z++)for(int y=-9;y<3;y++)if(api.World.BlockAccessor.GetBlock(p.AddCopy(x,y,z)).Id==block.Id&&!(x==3&&z==0))found.Add(p.AddCopy(x,y,z));
    if(found.Count!=2||!found.Any(v=>v.X>p.X+3))throw new Exception("Rigid move settlement failed: "+string.Join(";",found.Select(v=>v.ToString())));
    if(actor.Pos.X<=p.X+18||actor.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>().Health>=100)throw new Exception("Late airborne collision did not push and damage actor: "+actor.Pos+" health="+actor.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>().Health);
    api.Logger.Notification("SW AIR CONTACT PASSED: actor beyond the nominal 15-block assistance distance was pushed and damaged while block was still airborne");
    actor.Die(EnumDespawnReason.Removed);
    api.Logger.Notification("SW PHYSICS PASSED: both moved blocks conserved, unobstructed member passed wall and settled: "+string.Join(";",found.Select(v=>v.ToString())));
   },4000);
   return TextCommandResult.Success("SW rigid movement test launched");
  });
  api.ChatCommands.Create("swsmoke").RequiresPrivilege("controlserver").HandleWith(_=>{
   var p=api.World.DefaultSpawnPosition.AsBlockPos.Add(0,5,0);
   var light=(EntityMagicLight)api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("syntacticwizardry:magiclight")));
   light.Pos.SetPos(p);light.Attributes.SetFloat("swRemaining",.2f);api.World.SpawnEntity(light);
   var block=api.World.GetBlock(new AssetLocation("game:stonebricks-granite"));
   var moved=new EntityMovedBlock(block,p);
   moved.Attributes.SetString("swGroup","probe");moved.Attributes.SetInt("swCount",1);api.World.SpawnEntity(moved);
   moved.OnGameTick(.05f);
   using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){moved.ToBytes(writer,false);if(stream.Length==0)throw new Exception("Empty moved block snapshot");}
   moved.Die(EnumDespawnReason.Removed);
   api.Event.RegisterCallback(dt=>{if(light.Alive)throw new Exception("Light did not expire");api.Logger.Notification("SW SMOKE PASSED: entity registration, moved-block initialization/serialization and light expiry");},1000);
   return TextCommandResult.Success("SW smoke entities spawned");
  });
 }
}
