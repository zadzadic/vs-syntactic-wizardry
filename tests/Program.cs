using SyntacticWizardry.Core;
using System.Numerics;
var engine=new Engine(new Registry());var spell=Engine.Starter();void Check(bool b,string m){if(!b)throw new Exception(m);}
Check(SpellbookSelectionRules.Cycle(0,-1)==9&&SpellbookSelectionRules.Cycle(9,1)==0,"spellbook selection wraps both directions");
Check(SpellbookSelectionRules.Cycle(4,1)==5&&SpellbookSelectionRules.Cycle(4,-1)==3&&SpellbookSelectionRules.Normalize(-100)==0&&SpellbookSelectionRules.Normalize(100)==9,"spellbook selection normalizes and moves one slot");
var motion=new SpellbookMotion(0,false,1000).Retarget(true,1000);
Check(motion.Frame(1000)==0&&motion.Frame(1300)==16&&motion.Frame(1600)==32,"spellbook opens smoothly in 600 ms");
Check(motion.Frame(60000)==32,"spellbook stays open until close signal");
var closing=motion.Retarget(false,16000);
Check(closing.Frame(16000)==32&&closing.Frame(16300)==16&&closing.Frame(16600)==0,"spellbook closes smoothly");
var reopen=closing.Retarget(true,16300);
Check(reopen.Frame(16300)==closing.Frame(16300)&&reopen.Frame(16600)==32,"spellbook reverses smoothly on reopen");
Check(SpellbookMotion.IdleDeadline(1000)==16000&&SpellbookMotion.Angle(32)==170f,"spellbook idle delay and hinge angle");
Check(motion.Retarget(true,2000)==motion&&motion.Retarget(true,2000,true).Frame(2000)==32,"duplicate and initial sync packets");
Check(CastingRules.CooldownMilliseconds(60000)==1000,"legacy cast cooldown capped to one second");
Check(CastingRules.CooldownMilliseconds(500)==500&&CastingRules.CooldownMilliseconds(-1)==0,"shorter cast cooldown retained; negative clamped");
Check(!CastingRules.Ready(1999,2000)&&CastingRules.Ready(2000,2000),"cast allowed at one-second boundary");
Check(CastingRules.CanStart(true,true)&&!CastingRules.CanStart(false,true)&&CastingRules.CanStart(false,false),"native repeat casts only ordinary spells");
Check(engine.Validate(spell)==null,"starter valid");Check(Math.Abs(engine.Cost(spell)-7.33f)<0.001f,"wand cost");Check(engine.Decode(Engine.Encode(spell)).Cells.Count==2,"round trip");var world=new Fake();var root=new ShapeResolution(Vector3.Zero,Vector3.UnitZ,Vector3.UnitY,null,new HashSet<Voxel>(),null);Check(engine.Execute(world,spell,root)==1&&world.Amount==1,"hit");world.Miss=true;Check(engine.Execute(world,spell,root)==0,"miss stops continuation");spell.Cells[1].Settings["potence"]=11;Check(engine.Validate(spell)!=null,"reject bad potency");spell.Cells[1].Settings.Clear();spell.Cells[1].Row=2;Check(engine.Validate(spell)!=null,"reject gap");var reg=new Registry();Check(Math.Abs(Engine.BaseComponentCost(new Cell{Id="restore"})-8.33f)<0.001f&&Math.Abs(Engine.BaseComponentCost(new Cell{Id="light",Settings=new(){{"potence",2}}})-10.66f)<0.001f&&Engine.BaseComponentCost(new Cell{Id="channel"})==3,"revised mana prices");Check(Math.Abs(Engine.BaseComponentCost(new Cell{Id="damage",Settings=new(){{"potence",10}}})-7.3f)<0.001f,"potence surcharge");
var homingSpell=new Spell{Name="Homing",Cells=new(){new(){Row=0,Id="missile"},new(){Row=0,Column=1,Id="homing"},new(){Row=1,Id="damage"}}};
Check(engine.Validate(homingSpell)==null&&HomingRules.Attached(homingSpell,homingSpell.Cells[0]),"homing missile validates");
Check(reg["homing"].Cost(homingSpell.Cells[1])==1,"homing cost");
homingSpell.Cells[0].Id="chain";Check(engine.Validate(homingSpell)==null,"homing chain validates");
homingSpell.Cells[0].Id="target";Check(engine.Validate(homingSpell)!=null,"homing target rejected");
Check(HomingRules.Choose(Vector3.Zero,16,new[]{(2L,new Vector3(3,0,0)),(1L,new Vector3(2,0,0)),(3L,new Vector3(17,0,0))})==1,"nearest homing target");
var center=new Vector3(.5f);
Check(SpatialGeometry.Sphere(center,1,1,0).Count==7,"sphere r1");
Check(SpatialGeometry.Sphere(center,1,1,1).Count==6&&SpatialGeometry.Sphere(center,1,1,2).Count==6,"hemispheres");
Check(SpatialGeometry.Box(center,Vector3.UnitZ,Vector3.UnitY,2,3,4).Count==24,"box dimensions");
Check(SpatialGeometry.Box(center,Vector3.UnitY,Vector3.UnitY,2,3,4).Count==24,"vertical box");
Check(SpatialGeometry.Cone(center,Vector3.UnitZ,3,3,3).Count==14,"cone layers");
Check(SpatialGeometry.Circle(center,Vector3.UnitZ,Vector3.UnitY,2).Count==13,"circle disk");
Check(SpatialGeometry.Triangle(center,Vector3.UnitZ,Vector3.UnitY,5,3).Count==9,"triangle rows");
Check(SpatialGeometry.CellAt(new Vector3(-.1f,-1.1f,-2.1f))==new Voxel(-1,-2,-3),"negative coordinates");
world.Miss=false;world.Area=true;
foreach(var id in new[]{"sphere","box","cone","circle","triangle","floating"}){
 var s=new Spell{Name=id,Cells=new(){new(){Row=0,Id=id},new(){Row=1,Id="damage"}}};
 Check(engine.Validate(s)==null,id+" validates");Check(engine.Execute(world,s,root)==1,id+" area hit");Check(world.LastVoxels>0,id+" occupied voxels");
}
var chain=new Spell{Name="chain",Cells=new(){new(){Row=0,Id="target",Settings=new(){{"target_type",1}}},new(){Row=1,Id="floating",Settings=new(){{"distance",3}}},new(){Row=2,Id="sphere"},new(){Row=3,Id="damage"}}};
Check(engine.Execute(world,chain,root)==1&&world.LastVoxels==7,"chained shape clears direct entity and resolves area");
var fc=new Cell{Id="floating",Settings=new(){{"distance",3}}};
var fp=reg["floating"].Resolve(new SyntacticWizardry.Core.ExecutionContext(world,chain,fc,root,_=>true));
Check(fp!.Origin==new Vector3(0,0,3)&&fp.Policy==VectorPolicy.Radial&&fp.DirectEntity==null,"floating frame");
Check(reg["sphere"].Cost(new Cell{Id="sphere"})==7,"sphere canonical cost");
Check(engine.Decode(Engine.Encode(chain)).Cells.Count==4,"new spell serialization");
var cube=new HashSet<Voxel>{new(0,0,0)};
Check(AreaBoundary.Edges(cube).Count==12,"single voxel has twelve unique boundary edges");
var solid=new HashSet<Voxel>();for(int y=0;y<3;y++)for(int z=0;z<3;z++)for(int x=0;x<3;x++)solid.Add(new(x,y,z));
var boundary=AreaBoundary.Edges(solid);
Check(boundary.All(e=>new[]{e.Start.X==0&&e.End.X==0,e.Start.X==3&&e.End.X==3,e.Start.Y==0&&e.End.Y==0,e.Start.Y==3&&e.End.Y==3,e.Start.Z==0&&e.End.Z==0,e.Start.Z==3&&e.End.Z==3}.Any(b=>b)),"solid interior edges are absent");
Check(AreaBoundary.Edges(new HashSet<Voxel>()).Count==0,"empty area has no edges");
var visible=new HashSet<Voxel>();int before=world.Amount;
Check(engine.Execute(world,chain,root,r=>visible.UnionWith(r.Voxels),applyEffects:false)==0&&world.Amount==before&&visible.Count==7,"preview resolves actual area without applying damage");
world.Miss=true;visible.Clear();engine.Execute(world,chain,root,r=>visible.UnionWith(r.Voxels),applyEffects:false);
Check(visible.Count==0,"miss clears preview area");
// Utility effects use the existing shape resolution and remain inert in previews.
world.Miss=false;world.AllowDamage=false;
var healing=new Spell{Name="healing",Cells=new(){new(){Row=0,Id="target",Settings=new(){{"target_type",1}}},new(){Row=1,Id="restore",Settings=new(){{"potence",5}}}}};
Check(engine.Execute(world,healing,root)==1&&world.Healed==3,"Restore heals without requiring attack permission");
Check(engine.Execute(world,Engine.Starter(),root)==0,"Damage still requires attack permission");
world.AllowDamage=true;
foreach(var id in new[]{"restore","move","light"}){
 var utility=new Spell{Name=id,Cells=new(){new(){Row=0,Id="sphere"},new(){Row=1,Id=id}}};
 Check(engine.Validate(utility)==null&&engine.Decode(Engine.Encode(utility)).Cells[1].Id==id,id+" validates and serializes");
 int changed=world.UtilityCalls;engine.Execute(world,utility,root,applyEffects:false);
 Check(world.UtilityCalls==changed,id+" preview has no effects");
 Check(engine.Execute(world,utility,root)>0,id+" executes in an area");
}
Check(world.MoveMode==TargetMode.All&&!world.Pull&&world.MovePotence==1,"Move defaults to all targets and Push");
var moveCell=new Cell{Id="move",Settings=new(){{"target_type",1},{"move_mode",1},{"potence",7}}};
reg["move"].Apply(new SyntacticWizardry.Core.ExecutionContext(world,spell,moveCell,root,_=>true));
Check(world.MoveMode==TargetMode.Entities&&world.Pull&&world.MovePotence==7,"Move sends target selection, Pull and potence");
Check(world.LightSeconds==30,"Light defaults to thirty seconds");
var directional=root with{Origin=new Vector3(3,4,5),Forward=Vector3.UnitX};
Check(MoveRules.Direction(directional,Vector3.Zero,false)==Vector3.UnitX&&MoveRules.Direction(directional,Vector3.Zero,true)==-Vector3.UnitX,"forward push and pull");
var radial=directional with{Policy=VectorPolicy.Radial};
Check(MoveRules.Direction(radial,new Vector3(3,6,5),false)==Vector3.UnitY,"radial area motion");
Check(MoveRules.Direction(radial with{DirectEntity=1},new Vector3(3,6,5),false)==Vector3.UnitX,"direct entity uses inherited direction");
Check(MoveRules.Direction(radial,radial.Origin,false)==Vector3.UnitX,"radial center uses forward fallback");
Check(MoveRules.Distance(4)==8&&MoveRules.BlockImpulse(4)==1.2,"Move distance and block impulse match reference");
var movingBox=new MoveBox(0,0,0,1,1,1);
Check(MoveCollision.Sweeps(movingBox,new Vector3(10,0,0),new MoveBox(5,0,0,6,1,1)),"fast airborne block cannot tunnel through an actor");
Check(!MoveCollision.Sweeps(movingBox,new Vector3(4,4,0),new MoveBox(0,4,0,1,5,1)),"diagonal enclosing-box near miss is rejected");
Check(MoveCollision.Sweeps(movingBox,Vector3.Zero,new MoveBox(.5,.5,.5,1.5,1.5,1.5)),"stationary airborne overlap remains collidable");
Check(MoveCollision.Sweeps(movingBox,new Vector3(0,-10,0),new MoveBox(0,-5,0,1,-4,1)),"falling block remains collidable after launch");
Check(!MoveCollision.Sweeps(movingBox,new Vector3(10,0,0),new MoveBox(5,2,0,6,3,1)),"airborne near miss causes no contact");
Check(!MoveCollision.Sweeps(movingBox,Vector3.Zero,new MoveBox(1,0,0,2,1,1)),"touching faces alone are not penetration");
// Siphon ratios use actual damage, including complete immunity.
Check(SiphonRules.RequestedDamage(3)==4&&SiphonRules.Gain(4,SiphonResource.Health)==2&&SiphonRules.Gain(4,SiphonResource.Mana)==1,"Siphon conversion matches reference");
Check(SiphonRules.Gain(0,SiphonResource.Health)==0&&SiphonRules.Gain(-1,SiphonResource.Mana)==0&&SiphonRules.Gain(float.NaN,SiphonResource.Health)==0,"blocked or invalid damage creates no resources");
world.Miss=false;world.Area=true;world.AllowDamage=false;
var siphon=new Spell{Name="siphon",Cells=new(){new(){Row=0,Id="target",Settings=new(){{"target_type",1}}},new(){Row=1,Id="siphon"}}};
Check(engine.Execute(world,siphon,root)==0,"Drain requires attack permission");
siphon.Cells[1].Settings["siphon_mode"]=1;siphon.Cells[1].Settings["siphon_resource"]=1;
Check(engine.Execute(world,siphon,root)==1&&world.SiphonSend&&world.SiphonResource==SiphonResource.Mana,"Send can replenish a friendly target without attack permission");
world.AllowDamage=true;
foreach(var id in new[]{"siphon","mark","teleport"}){
 var s=new Spell{Name=id,Cells=new(){new(){Row=0,Id="sphere"},new(){Row=1,Id=id}}};
 Check(engine.Validate(s)==null&&engine.Decode(Engine.Encode(s)).Cells[1].Id==id,id+" validates and serializes");
 int beforeCalls=world.UtilityCalls;engine.Execute(world,s,root,applyEffects:false);Check(world.UtilityCalls==beforeCalls,id+" preview has no side effects");
}
var surfaceArea=root with{Origin=new Vector3(1.5f,.5f,.5f),Voxels=new HashSet<Voxel>{new(0,0,0),new(1,0,0),new(2,0,0)}};
Check(MarkRules.Surface(surfaceArea,v=>v.X!=1)==new Voxel(0,0,0),"Mark finds the nearest occupied surface with stable ties");
Check(MarkRules.Surface(surfaceArea with{DirectEntity=1},_=>true)==null,"Mark rejects direct entity targets");
Check(MarkRules.Surface(root,_=>false)==null,"Mark in empty space fails");
var outward=root with{Origin=new Vector3(.5f,1.5f,.5f),SurfaceNormal=Vector3.UnitY};
Check(MarkRules.Surface(outward,v=>v==new Voxel(0,0,0))==new Voxel(0,0,0),"Mark can recover the surface behind an outward frame");
var mark=new RecallMark(2,100,51,-40);Check(System.Text.Json.JsonSerializer.Deserialize<RecallMark>(System.Text.Json.JsonSerializer.Serialize(mark))==mark,"Recall mark position and dimension persist");
var standalone=new Spell{Name="self recall",Cells=new(){new(){Row=0,Id="teleport",Settings=new(){{"teleport_mode",3}}}}};
Check(engine.Validate(standalone)==null&&engine.Execute(world,standalone,root)==1&&world.TeleportCaster&&world.TeleportMode==TeleportMode.Recall,"lone Teleport defaults to caster");
var areaTeleport=new Spell{Name="self",Cells=new(){new(){Row=0,Id="sphere"},new(){Row=1,Id="teleport"}}};
engine.Execute(world,areaTeleport,root);Check(world.TeleportCaster,"without Target, area chain Teleport defaults to caster");
var selectedTeleport=new Spell{Name="selected",Cells=new(){new(){Row=0,Id="target"},new(){Row=1,Id="teleport"}}};
engine.Execute(world,selectedTeleport,root);Check(!world.TeleportCaster,"explicit Target teleports selected entities");
world.Miss=true;int calls=world.UtilityCalls;Check(engine.Execute(world,selectedTeleport,root)==0&&world.UtilityCalls==calls,"a missed Target never falls back to the caster");
world.Miss=false;
var offsets=TeleportRules.DirectionalOffsets(Vector3.UnitX,2).ToArray();Check(offsets.Length==2&&offsets[0]==new Vector3(2,0,0)&&offsets[^1]==Vector3.UnitX,"Directional tries farthest destination first");
Check(!TeleportRules.DirectionalOffsets(Vector3.Zero,1).Any(),"zero direction has no candidates");
var blinks=TeleportRules.BlinkOffsets(2,new Random(42)).ToArray();Check(blinks.Length>0&&blinks.Length<=128&&blinks.All(v=>v.LengthSquared()>0&&v.LengthSquared()<=400),"Blink remains within the potence sphere");
Check(blinks.SequenceEqual(TeleportRules.BlinkOffsets(2,new Random(42))),"Blink candidates reproducible for testing");
Check(TeleportRules.GroundOffsets(3).First()==new Voxel(0,0,0),"Home tries its center before neighboring cells");
Check(TeleportRules.DirectionalOffsets(Vector3.UnitX,8).First()==new Vector3(8,0,0),"Directional potence eight is eight cells, not eighty");
Check(TeleportRules.CanTraverse(null),"null claims mean unclaimed space, not a validation exception");
Check(TeleportRules.CanTraverse(Array.Empty<(bool,bool)>()),"unclaimed space needs no block-edit permission");
Check(TeleportRules.CanTraverse(new[]{(true,false)}),"public traversal does not require build permission");
Check(TeleportRules.CanTraverse(new[]{(false,true)}),"an owner's explicit traversal grant is accepted");
Check(!TeleportRules.CanTraverse(new[]{(true,false),(false,false)}),"a restricted overlapping claim still denies teleport entry");
// Beneficial utility effects follow the same no-Target caster default.
foreach(string id in new[]{"protection","flight","storage","gravity"}){
 var alone=new Spell{Name=id,Cells=new(){new(){Row=0,Id=id}}};
 Check(engine.Validate(alone)==null&&engine.Decode(Engine.Encode(alone)).Cells[0].Id==id,id+" alone validates and round trips");
 int unchanged=world.UtilityCalls;engine.Execute(world,alone,root,applyEffects:false);Check(world.UtilityCalls==unchanged,id+" preview cannot grant abilities or open storage");
 Check(engine.Execute(world,alone,root)==1&&world.SupportCaster,id+" defaults to caster");
 var targeted=new Spell{Name=id,Cells=new(){new(){Row=0,Id="target"},new(){Row=1,Id=id}}};
 engine.Execute(world,targeted,root);Check(!world.SupportCaster,id+" with Target uses selected recipient");
 world.Miss=true;unchanged=world.UtilityCalls;Check(engine.Execute(world,targeted,root)==0&&world.UtilityCalls==unchanged,id+" misses never fall back to caster");world.Miss=false;
}
Check(Math.Abs(SupportRules.ProtectedDamage(10,ProtectionKind.All,3,ProtectionKind.Fire)-7)<.0001,"All protection reduces ten percent per potence");
Check(SupportRules.ProtectedDamage(10,ProtectionKind.Physical,5,ProtectionKind.Physical)==0,"typed protection grants immunity at potence five");
Check(SupportRules.ProtectedDamage(10,ProtectionKind.Fire,5,ProtectionKind.Frost)==10,"typed protection leaves other damage unchanged");
Check(Math.Abs(SupportRules.FlightDamage(10,1,true,false)-4)<.0001,"Flight one reduces fall damage sixty percent");
Check(Math.Abs(SupportRules.FlightDamage(10,3,true,false)-2)<.0001,"Flight three fall reduction capped at eighty percent");
Check(SupportRules.FlightDamage(10,6,false,true)==5&&SupportRules.FlightDamage(10,7,true,false)==0&&SupportRules.FlightDamage(10,8,false,true)==0,"higher Flight tiers protect against falls and impacts");
Check(SupportRules.FlightDamage(10,8,false,false)==10,"Flight does not reduce unrelated damage");
Check(SupportRules.StorageCapacity(1)==10&&SupportRules.StorageCapacity(10)==100&&SupportRules.StoragePages(60)==2,"Storage capacity and pagination");
var invalidFlight=new Spell{Name="invalid",Cells=new(){new(){Row=0,Id="flight",Settings=new(){{"potence",9}}}}};Check(engine.Validate(invalidFlight)!=null,"Flight potence is bounded at eight");
var entropicSpell=new Spell{Name="entropic",Cells=new(){new(){Row=0,Id="protection",Settings=new(){{"protection_kind",5}}}}};engine.Execute(world,entropicSpell,root);Check(world.LastProtectionKind==ProtectionKind.Entropic,"native protection menu maps Entropic correctly");
Check(GravityRules.EffectivePotence(6,1)==7&&GravityRules.EffectivePotence(6,2)==6&&GravityRules.EffectivePotence(6,3)==5,"Gravity potence scales with entity height");
Check(GravityRules.EffectivePotence(10,1)==10&&GravityRules.EffectivePotence(1,8)==0,"Gravity effective potence bounded");
Check(GravityRules.Direction(Vector3.Zero,Vector3.UnitX,false)==-Vector3.UnitX&&GravityRules.Direction(Vector3.Zero,Vector3.UnitX,true)==Vector3.UnitX,"Gravity Attract and Repel reverse radial direction");
Check(GravityRules.Direction(Vector3.Zero,Vector3.Zero,false)==Vector3.Zero,"Gravity center has no arbitrary direction");
var suppressed=GravityRules.Motion(new Vector3(-1,1,0),Vector3.UnitX,2,true);
Check(Vector3.Distance(suppressed,new Vector3(-.6f,.6f,0))<1e-5,"low Gravity suppresses opposed and sideways motion");
Check(GravityRules.Motion(Vector3.UnitX,Vector3.UnitX,2,true)==Vector3.UnitX,"low Gravity preserves movement along field");
Check(GravityRules.Motion(Vector3.One,Vector3.UnitX,5,true)==Vector3.Zero,"Gravity five immobilizes living targets");
Check(Vector3.Distance(GravityRules.Motion(Vector3.One,Vector3.UnitX,6,true),new Vector3(.016f,0,0))<1e-5,"Gravity six begins active force");
Check(Vector3.Distance(GravityRules.Motion(Vector3.Zero,Vector3.UnitX,10,false),new Vector3(.08f,0,0))<1e-5,"Gravity ten applies full block force");
Check(GravityRules.Motion(Vector3.UnitX,Vector3.UnitX,5,false)==Vector3.UnitX,"detached blocks preserve forward momentum at five");
// A Modifier attaches to the nearest component on its left, and snapshots the resolved field.
var timed=new Spell{Name="field",Cells=new(){new(){Row=0,Id="target"},new(){Row=1,Id="sphere"},new(){Row=2,Id="damage"},new(){Row=2,Column=1,Id="duration",Settings=new(){{"duration",2}}}}};
Check(reg["duration"].Kind==ComponentKind.Modifier&&engine.Validate(timed)==null,"Duration is an attached Modifier component");
Check(engine.Decode(Engine.Encode(timed)).Cells.Last().Settings["duration"]==2,"Modifier round trip");
var timedWorld=new Fake{Area=false};Check(engine.Execute(timedWorld,timed,root)==0&&timedWorld.Queue.Count==1,"empty field remains active");
int traces=timedWorld.Traces;timedWorld.Area=true;timedWorld.Queue.Tick(50);Check(timedWorld.Amount==1&&timedWorld.Traces==traces,"late entrant affected without recasting Target or moving shape");
timed.Cells[2].Settings["potence"]=10;timedWorld.Queue.Tick(100);Check(timedWorld.Amount==2,"editing wand does not change a live field");
timedWorld.Area=false;timedWorld.Queue.Tick(150);Check(timedWorld.Amount==2,"leaving exact shape ends repeated hits");
timedWorld.Area=true;timedWorld.Queue.Tick(1999);Check(timedWorld.Amount==3,"lag skips missed ticks without a damage burst");timedWorld.Queue.Tick(2000);Check(timedWorld.Queue.Count==0&&timedWorld.Amount==3,"field expires exactly at selected duration");
Check(engine.OutlineMilliseconds(timed)==2000,"cast outline follows effect lifetime");
var previewWorld=new Fake();engine.Execute(previewWorld,timed,root,applyEffects:false);Check(previewWorld.Queue.Count==0&&previewWorld.Amount==0,"Duration preview neither schedules nor applies effects");
var missedWorld=new Fake{Miss=true};engine.Execute(missedWorld,timed,root);Check(missedWorld.Queue.Count==0,"missed Target cannot create a Duration field");
var inherited=new Spell{Name="shape duration",Cells=new(){new(){Row=0,Id="sphere"},new(){Row=0,Column=1,Id="duration",Settings=new(){{"duration",5}}},new(){Row=1,Id="gravity"},new(){Row=1,Column=1,Id="duration",Settings=new(){{"duration",1}}},new(){Row=1,Column=2,Id="restore"}}};
Check(engine.OutlineMilliseconds(inherited)==5000,"outline follows longest inherited effect");
var inheritanceWorld=new Fake();Check(engine.Validate(inherited)==null,"Duration attaches to Shape or Effect");engine.Execute(inheritanceWorld,inherited,root);Check(inheritanceWorld.Durations.SequenceEqual(new[]{1000,5000}),"effect duration overrides shape duration locally; neighboring effect inherits shape duration");
var orphan=new Spell{Name="orphan",Cells=new(){new(){Row=0,Id="duration"}}};Check(engine.Validate(orphan)!=null,"reject orphan Modifier");
var leading=new Spell{Name="leading",Cells=new(){new(){Row=0,Id="duration"},new(){Row=0,Column=1,Id="gravity"}}};Check(engine.Validate(leading)!=null,"reject Modifier left of owner");
var duplicate=new Spell{Name="duplicate",Cells=new(){new(){Row=0,Id="gravity"},new(){Row=0,Column=1,Id="duration"},new(){Row=0,Column=2,Id="duration"}}};Check(engine.Validate(duplicate)!=null,"reject duplicate attached Duration");
var unsupported=new Spell{Name="unsupported",Cells=new(){new(){Row=0,Id="storage"},new(){Row=0,Column=1,Id="duration"}}};Check(engine.Validate(unsupported)!=null,"Duration cannot repeatedly open storage");
var lightDuration=new Spell{Name="light duration",Cells=new(){new(){Row=0,Id="sphere"},new(){Row=1,Id="light",Settings=new(){{"duration",30}}},new(){Row=1,Column=1,Id="duration",Settings=new(){{"duration",2}}}}};var lightWorld=new Fake();engine.Execute(lightWorld,lightDuration,root);Check(lightWorld.LightSeconds==2,"Modifier overrides legacy embedded lifetime");lightWorld.Queue.Tick(1950);Check(Math.Abs(lightWorld.LightSeconds-.05f)<.001,"stateful effects receive remaining lifetime instead of restarting full duration");
var lifetime=new DurationQueue();int replayCount=0;bool ownerAlive=true;lifetime.Add("owner",0,1000,_=>replayCount++,()=>ownerAlive);ownerAlive=false;lifetime.Tick(50);Check(lifetime.Count==0&&replayCount==0,"dead owner cancels fields");
lifetime.Add("one",0,1000,_=>replayCount++,()=>true);lifetime.Add("two",0,1000,_=>replayCount++,()=>true);lifetime.Cancel("one");lifetime.Tick(50);Check(lifetime.Count==1&&replayCount==1,"disconnect cancels only that caster's fields");
// Delivery shapes stop the row chain until a contact has actually happened.
Check(reg["touch"].Kind==ComponentKind.Shape&&reg["touch"].Properties.All(p=>p.Id!="range"),"Touch is a melee delivery with no range property");
var touchSpell=new Spell{Name="touch",Cells=new(){new(){Row=0,Id="touch",Settings=new(){{"target_type",1}}},new(){Row=1,Id="damage"}}};var contactWorld=new Fake();Check(engine.Execute(contactWorld,touchSpell,root)==1&&contactWorld.Amount==1,"Touch resolves melee contact");contactWorld.TouchContact=false;Check(engine.Execute(contactWorld,touchSpell,root)==0&&contactWorld.Amount==1,"Touch stops chain without melee contact");
var missileSpell=new Spell{Name="missile",Cells=new(){new(){Row=0,Id="missile"},new(){Row=1,Id="damage"}}};
var missileWorld=new Fake();Check(engine.Execute(missileWorld,missileSpell,root)==1&&missileWorld.Amount==0&&missileWorld.Pending.Count==1,"Missile launches without applying its effects early");
missileSpell.Cells[1].Settings["potence"]=10;missileWorld.Pending[0](DeliveryRules.Entity(new Vector3(3,0,0),Vector3.UnitX,1));Check(missileWorld.Amount==1&&missileWorld.DeliveredHits==1,"Missile impact executes a frozen continuation");
var missilePreview=new Fake();engine.Execute(missilePreview,missileSpell,root,applyEffects:false);Check(missilePreview.Pending.Count==0&&missilePreview.Amount==0,"Missile preview never spawns or damages");
var chainSpell=new Spell{Name="chain",Cells=new(){new(){Row=0,Id="chain",Settings=new(){{"potence",3}}},new(){Row=1,Id="damage",Settings=new(){{"potence",2}}}}};
Check(reg["chain"].Kind==ComponentKind.Shape&&reg["chain"].Value(new Cell{Id="chain"},"potence")==1&&reg["chain"].Cost(new Cell{Id="chain",Settings=new(){{"potence",3}}})==9,"Chain has potence 1..10 and costs per potence");
Check(engine.Validate(chainSpell)==null&&engine.Decode(Engine.Encode(chainSpell)).Cells.Count==2,"Chain spell validates and serializes");
Check(DeliveryRules.IsDelivery("chain"),"Chain is an explicit delivery");
var chainPreview=new Fake();engine.Execute(chainPreview,chainSpell,root,applyEffects:false);Check(chainPreview.ChainCalls==0&&chainPreview.Amount==0,"Chain preview never launches or damages");
var chainWorld=new Fake();Check(engine.Execute(chainWorld,chainSpell,root)==1&&chainWorld.ChainCalls==1&&chainWorld.Amount==0&&chainWorld.ChainPotence==3&&chainWorld.ChainSpell!=null&&chainWorld.ChainHit!=null,"Chain cast launches a frozen delivery");
chainWorld.ChainHit!(DeliveryRules.Entity(new Vector3(4,0,0),Vector3.UnitX,1));Check(chainWorld.Amount==2,"Chain impact applies its stored continuation");
var chainOrigin=Vector3.Zero;
Check(ChainRules.Choose(chainOrigin,new[]{new ChainCandidate(1,new Vector3(1,0,0)),new ChainCandidate(2,new Vector3(4,0,0))},new HashSet<long>{1})?.Id==2,"Chain prioritizes creatures it has not struck first");
Check(ChainRules.Choose(chainOrigin,new[]{new ChainCandidate(1,new Vector3(4,0,0)),new ChainCandidate(2,new Vector3(2,0,0))},new HashSet<long>())?.Id==2,"Chain chooses the nearest eligible target");
Check(ChainRules.Choose(chainOrigin,new[]{new ChainCandidate(1,new Vector3(6,0,0))},new HashSet<long>())==null,"Chain ignores targets beyond five metres");
Check(ChainRules.ExtraTargets(4)==4,"Chain potence determines extra targets");
var persistentMissile=new Spell{Name="missile field",Cells=new(){new(){Row=0,Id="missile"},new(){Row=0,Column=1,Id="duration",Settings=new(){{"duration",2}}},new(){Row=1,Id="sphere"},new(){Row=2,Id="gravity"}}};var deliveredWorld=new Fake();engine.Execute(deliveredWorld,persistentMissile,root);Check(deliveredWorld.Queue.Count==0,"Duration starts at impact, not while projectile travels");deliveredWorld.Pending[0](DeliveryRules.Entity(new Vector3(3,0,0),Vector3.UnitX,1));Check(deliveredWorld.Queue.Count==1&&deliveredWorld.Durations.Single()==2000&&deliveredWorld.DeliveredVoxels==7&&!deliveredWorld.SupportCaster,"Missile impact delivers exact area, inherited Duration, and selected recipients");
var runeSpell=new Spell{Name="rune",Cells=new(){new(){Row=0,Id="rune"},new(){Row=1,Id="damage",Settings=new(){{"potence",3}}}}};
Check(reg["rune"].Kind==ComponentKind.Shape&&reg["rune"].Properties.Count==0&&reg["rune"].Cost(new Cell{Id="rune"})==3&&RuneRules.Range==30,"Rune has no settings, costs 3 and has a 30-metre range");
Check(engine.Validate(runeSpell)==null&&engine.Decode(Engine.Encode(runeSpell)).Cells.Count==2,"Rune spell validates and serializes");
Check(DeliveryRules.IsDelivery("rune"),"Rune is an explicit delivery shape");
var runePreview=new Fake();engine.Execute(runePreview,runeSpell,root,applyEffects:false);Check(runePreview.RunePlacements==0&&runePreview.Amount==0,"Rune preview never places a rune or applies effects");
var runeWorld=new Fake();Check(engine.Execute(runeWorld,runeSpell,root)==1&&runeWorld.RunePlacements==1&&runeWorld.Amount==0&&runeWorld.PlacedContext!=null&&runeWorld.PlacedPlacement!=null,"Rune cast places its effects without applying them immediately");
Check(runeWorld.PlacedContext!.Spell.Name=="rune"&&runeWorld.PlacedPlacement!.Voxels.Count==1,"Rune stores the frozen spell and placement cell");
var frozenRune=runeWorld.PlacedContext!.Spell;var runeRow=runeWorld.PlacedContext.Cell.Row;var runeTrigger=runeWorld.PlacedPlacement! with{DirectEntity=1};
Check(engine.Execute(runeWorld,frozenRune,runeTrigger,startRow:runeRow+1)==1&&runeWorld.Amount==3,"An entity walking on the rune triggers the stored spell");
Check(RuneRules.Occupies(new Voxel(1,2,3),new MoveBox(.5,2.1,3.5,1.5,3.9,4.5))&&!RuneRules.Occupies(new Voxel(1,2,3),new MoveBox(2,2,3,3,3,4)),"Rune triggers only when a body overlaps its cell");
foreach(string delivery in new[]{"touch","missile"})foreach(string effect in new[]{"gravity","protection","flight","storage","teleport"}){
 var plan=new Spell{Name="recipient",Cells=new(){new(){Row=0,Id=delivery},new(){Row=1,Id=effect}}};var recipientWorld=new Fake();engine.Execute(recipientWorld,plan,root);if(delivery=="missile")recipientWorld.Pending.Single()(DeliveryRules.Entity(Vector3.One,Vector3.UnitX,1));Check(effect=="teleport"?!recipientWorld.TeleportCaster:!recipientWorld.SupportCaster,delivery+" selects recipient for "+effect);
}
Check(DeliveryRules.Intersect(Vector3.Zero,Vector3.UnitX,4,new MoveBox(3,-1,-1,4,1,1))==3,"swept missile intersects thin/far hull between frames");
Check(DeliveryRules.Intersect(Vector3.Zero,Vector3.UnitX,2,new MoveBox(3,-1,-1,4,1,1))==null,"contact outside travel budget is rejected");
Check(DeliveryRules.Intersect(Vector3.Zero,Vector3.UnitX,4,new MoveBox(1,1,-1,2,2,1))==null,"parallel ray outside hull misses");
Check(DeliveryRules.Intersect(Vector3.Zero,Vector3.UnitX,4,new MoveBox(-1,-1,-1,1,1,1))==0,"ray beginning in hull hits immediately");
var inwardImpact=DeliveryRules.Block(new Vector3(3,1.3f,.5f),Vector3.UnitX,new Voxel(3,1,0),-Vector3.UnitX,false,true);var outwardImpact=DeliveryRules.Block(new Vector3(3,1.3f,.5f),Vector3.UnitX,new Voxel(3,1,0),-Vector3.UnitX,false,false);Check(inwardImpact.Voxels.Contains(new Voxel(3,1,0))&&inwardImpact.Forward==Vector3.UnitX&&outwardImpact.Voxels.Contains(new Voxel(2,1,0))&&outwardImpact.Forward==-Vector3.UnitX,"Missile block impact frames respect Inward and Outward");
var touched=DeliveryRules.Block(new Vector3(3,1.3f,.5f),Vector3.UnitX,new Voxel(3,1,0),-Vector3.UnitX,true,false);Check(touched.Origin==new Vector3(3,1.3f,.5f)&&touched.Forward==Vector3.UnitX&&touched.Voxels.Contains(new Voxel(3,1,0)),"Touch preserves contact point, cast direction and selected block");
// Dig levels follow the user-facing tiers, with VS's native wood/rock tier offset.
Check(DigRules.CanBreak(1,0,DigMaterial.Other),"Dig one breaks untiered dirt");
Check(!DigRules.CanBreak(1,1,DigMaterial.Wood)&&DigRules.CanBreak(2,1,DigMaterial.Wood),"wood begins at Dig two");
Check(!DigRules.CanBreak(2,2,DigMaterial.Rock)&&DigRules.CanBreak(3,2,DigMaterial.Rock),"rock and first ores begin at Dig three");
for(int p=3;p<=10;p++){Check(DigRules.CanBreak(p,p-1,DigMaterial.Rock),"each Dig level unlocks its ore tier");Check(!DigRules.CanBreak(p-1,p-1,DigMaterial.Rock),"lower Dig cannot break the next ore tier");}
Check(!DigRules.CanBreak(1,0,DigMaterial.Rock)&&!DigRules.CanBreak(1,0,DigMaterial.Wood),"untiered rock and wood retain material gates");
Check(!DigRules.CanBreak(10,-1,DigMaterial.Other),"negative native tiers stay unbreakable");
var digCell=new Cell{Row=1,Id="dig"};Check(reg["dig"].Value(digCell,"dig_mode")==0&&reg["dig"].Value(digCell,"potence")==1,"Dig defaults to Standard at potence one");
var digSpell=new Spell{Name="dig",Cells=new(){new(){Row=0,Id="sphere"},digCell}};var digWorld=new Fake();Check(engine.Validate(digSpell)==null&&engine.Execute(digWorld,digSpell,root)==7&&digWorld.DigCalls==1&&digWorld.DugVoxels==7&&digWorld.DigMode==DigMode.Standard,"Dig uses exact resolved shape");
digCell.Settings=new(){{"dig_mode",1},{"potence",3}};engine.Execute(digWorld,digSpell,root);Check(digWorld.DigMode==DigMode.Feather&&digWorld.DigPotence==3,"Feather and potence forwarded unchanged");Check(engine.Decode(Engine.Encode(digSpell)).Cells[1].Settings["dig_mode"]==1,"Feather serializes on the wand");
int digs=digWorld.DigCalls;engine.Execute(digWorld,digSpell,root,applyEffects:false);Check(digWorld.DigCalls==digs,"aiming cannot dig or drop items");
var noContact=new Spell{Name="no blocks",Cells=new(){new(){Row=0,Id="touch",Settings=new(){{"target_type",1}}},new(){Row=1,Id="dig"}}};Check(engine.Execute(digWorld,noContact,root)==0&&digWorld.DigCalls==digs,"direct creature contact cannot dig terrain");
digSpell.Cells.Add(new(){Row=1,Column=1,Id="duration",Settings=new(){{"duration",2}}});Check(engine.Validate(digSpell)==null,"Duration can sustain Dig in a fixed shape");engine.Execute(digWorld,digSpell,root);int once=digWorld.DigCalls;digWorld.Queue.Tick(50);Check(digWorld.DigCalls==once+1,"Duration reapplies Dig for newly placed blocks");
var deliveredDig=new Spell{Name="missile dig",Cells=new(){new(){Row=0,Id="missile"},new(){Row=1,Id="dig",Settings=new(){{"potence",3},{"dig_mode",1}}}}};var digDelivery=new Fake();engine.Execute(digDelivery,deliveredDig,root);Check(digDelivery.DigCalls==0,"Missile Dig waits for impact");digDelivery.Pending.Single()(DeliveryRules.Block(new Vector3(3,0,0),Vector3.UnitX,new Voxel(3,0,0),-Vector3.UnitX,false,true));Check(digDelivery.DigCalls==1&&digDelivery.DigMode==DigMode.Feather&&digDelivery.DugVoxels==1,"Missile impact delivers Feather Dig");
// Temporary block geometry, contact inheritance, editor settings and one-shot Duration.
var temp=(TemporaryBlockDefinition)reg["temporary_block"];
var sourceBlock=new BlockOrigin(new Voxel(10,10,10),Vector3.UnitY);
var tempCell=new Cell{Id="temporary_block",Row=1,Settings=new(){{"width",3},{"height",3},{"length",3}}};
var fullBox=temp.Volume(tempCell,sourceBlock);
Check(fullBox.Count==27&&fullBox.Min(v=>v.Y)==11&&fullBox.Max(v=>v.Y)==13,"temporary box projects from touched face");
Check(!fullBox.Contains(sourceBlock.Cell),"temporary box never includes its origin block");
tempCell.Settings["fill"]=1;
Check(temp.Volume(tempCell,sourceBlock).Count==26&&!temp.Volume(tempCell,sourceBlock).Contains(new(10,12,10)),"hollow box omits only interior");
tempCell.Settings["form"]=1;tempCell.Settings["radius"]=3;
Check(!temp.Visible(tempCell,"height")&&temp.Visible(tempCell,"radius"),"Dome hides box dimensions");
var shell=temp.Volume(tempCell,sourceBlock);
Check(!shell.Contains(new(10,11,10))&&shell.Contains(new(13,11,10))&&shell.Contains(new(10,14,10))&&shell.All(v=>v.Y>=11),"hollow dome has rim, roof, open bottom and no lower half");
tempCell.Settings["fill"]=0;
Check(temp.Volume(tempCell,sourceBlock).Contains(new(10,11,10)),"full dome includes the base");
Check(TemporaryBlockRules.Volume(new(new(0,0,0),-Vector3.UnitX),TemporaryForm.Box,TemporaryFill.Full,2,4,5,1).Count==40,"box dimensions are exact for even sizes");
Check(TemporaryBlockRules.Lifetime(0)==10000&&TemporaryBlockRules.Lifetime(2000)==12000,"duration adds to default, not replaces");
var tempSpell=new Spell{Name="Temporary Dome",Cells=new(){new(){Row=0,Id="missile"},tempCell,new(){Row=1,Column=1,Id="duration",Settings=new(){{"duration",2}}}}};
Check(engine.Validate(tempSpell)==null&&DurationRules.Supports("temporary_block")&&!DurationRules.Repeats("temporary_block"),"temporary block accepts Duration without repeating");
var tempWorld=new Fake();engine.Execute(tempWorld,tempSpell,root);
Check(tempWorld.TempCalls==0,"missile has not yet hit");
tempWorld.Pending.Single()(DeliveryRules.Block(new Vector3(3,0,0),Vector3.UnitX,new Voxel(3,0,0),-Vector3.UnitX,false,false));
Check(tempWorld.TempCalls==1&&tempWorld.TempMilliseconds==12000&&tempWorld.TempSource?.Cell==new Voxel(3,0,0)&&tempWorld.Queue.Count==0,"outward missile retains origin and adds Duration once");
var entityTemp=new Fake();engine.Execute(entityTemp,tempSpell,root);
entityTemp.Pending.Single()(DeliveryRules.Entity(Vector3.Zero,Vector3.UnitX,1));
Check(entityTemp.TempCalls==0,"entity-only contact has no source block");
tempCell.Settings["radius"]=11;Check(engine.Validate(tempSpell)!=null,"reject radius outside 1–10");tempCell.Settings["radius"]=3;
// Constant electric arc geometry: fixed ends, bounded offsets, deterministic
// midpoint displacement, interpolation and wraparound.
var arcFirst = ElectricArcGeometry.Path(0);
Check(arcFirst.Length == 33, "arc has 32 segments");
Check(!arcFirst.SequenceEqual(ElectricArcGeometry.Path(ElectricArcGeometry.FramesPerShape)), "arc restrikes change shape");
for (int f = 0; f < ElectricArcGeometry.FrameCount; f++) {
 var arc = ElectricArcGeometry.Path(f);
 Check(arc[0] == 0 && arc[^1] == 0, "arc endpoints remain fixed");
 Check(arc.All(x => float.IsFinite(x) && Math.Abs(x) < .4f), "arc displacement bounded");
 Check(arc.SequenceEqual(ElectricArcGeometry.Path(f)), "arc deterministic");
}
var arcNext = ElectricArcGeometry.Path(ElectricArcGeometry.FramesPerShape);
var arcMid = ElectricArcGeometry.Path(2);
Check(arcMid.Zip(arcFirst.Zip(arcNext,(a,b)=>(a+b)*.5f),(a,b)=>Math.Abs(a-b)<.00001f).All(x=>x),"arc smooth interpolation midpoint");
Check(arcFirst.SequenceEqual(ElectricArcGeometry.Path(ElectricArcGeometry.FrameCount)),"arc closes loop");
Check(ElectricArcGeometry.FrameAt(0,0)==0 && ElectricArcGeometry.FrameAt(.07,0)==4,"arc animation at 15 shapes per second");
// Saved Forge recipes keep their position and quantities when names/codes are repaired.
var legacyMaterials=new[]{
 new MaterialRequirement("Clay brick",new[]{"game:claybrick-burned"},3),
 new MaterialRequirement("Linen",new[]{"game:linen-normal"},2),
 new MaterialRequirement("Magnetite",new[]{"game:ore-magnetite"},1),
 new MaterialRequirement("Lapis lazuli",new[]{"game:gem-lapislazuli"},4),
 new MaterialRequirement("Obsidian",new[]{"game:stone-obsidian"},5),
 new MaterialRequirement("Wooden axle",new[]{"game:woodenaxle-ew"},6),
 new MaterialRequirement("Sulfur",new[]{"game:ore-sulfur"},7),
 new MaterialRequirement("Bronze pickaxe (any alloy)",new[]{"game:pickaxe-tinbronze"},1)
};
var repairedMaterials=legacyMaterials.Select(SpellMaterials.Normalize).ToArray();
Check(repairedMaterials.Select(m=>m.Quantity).SequenceEqual(legacyMaterials.Select(m=>m.Quantity)),"saved material quantities and order survive repair");
Check(repairedMaterials[0].Codes.Contains("game:burnedbrick-red")&&repairedMaterials[0].Codes.Contains("game:burnedbrick-fire"),"fired brick variants replace invalid aliases");
Check(repairedMaterials[1].Name=="Linen (Normal stitches)"&&repairedMaterials[1].Codes.Contains("game:linen-normal-down"),"saved linen resolves to the craftable block");
Check(repairedMaterials[2].Name=="Nugget (Magnetite)"&&repairedMaterials[2].Codes.SequenceEqual(new[]{"game:nugget-magnetite"}),"Homing names the accepted magnetite nugget");
Check(repairedMaterials[3].Name=="Rough lapis lazuli"&&repairedMaterials[3].Codes.SequenceEqual(new[]{"game:ore-lapislazuli"}),"lapis uses its actual game name and code");
Check(repairedMaterials[4].Name=="Obsidian stone","obsidian uses its actual game name");
Check(repairedMaterials[5].Codes.Contains("game:woodenaxle-we")&&!repairedMaterials[5].Codes.Contains("game:woodenaxle-ew"),"axle east-west orientation is we");
Check(repairedMaterials[6].Name=="Powdered sulfur"&&repairedMaterials[6].Codes.SequenceEqual(new[]{"game:powder-sulfur"}),"previous sulfur repair remains supported");
foreach(var material in repairedMaterials){var again=SpellMaterials.Normalize(material);Check(again.Name==material.Name&&again.Quantity==material.Quantity&&again.Codes.SequenceEqual(material.Codes),"material repair is idempotent");}
var materialRegistry=new Registry();
var combinedBill=SpellMaterials.Calculate(materialRegistry,new Spell{Cells=new(){new(){Id="damage",Settings=new(){{"potence",3}}},new(){Id="damage",Settings=new(){{"potence",2}}},new(){Id="storage",Settings=new(){{"potence",1}}}}});
Check(combinedBill.Single(m=>m.Name=="Obsidian stone").Quantity==2&&combinedBill.Single(m=>m.Name=="Rusty gear").Quantity==6,"renaming preserves material aggregation and Potence costs");
foreach(var definition in materialRegistry.All){
 var bill=SpellMaterials.Calculate(materialRegistry,new Spell{Cells=new(){new(){Id=definition.Id}}});
 foreach(var material in bill){var normalized=SpellMaterials.Normalize(material);Check(normalized.Name==material.Name&&normalized.Codes.SequenceEqual(material.Codes),"new recipes already use canonical material names and codes");}
}
Console.WriteLine("Core tests passed");
class Fake:ISpellWorld {
 public int TempCalls,TempMilliseconds; public BlockOrigin? TempSource;
 public int TemporaryBlock(BlockOrigin source,IReadOnlySet<Voxel> voxels,int milliseconds){TempCalls++;TempMilliseconds=milliseconds;TempSource=source;return voxels.Count;}
 public int DigCalls,DugVoxels,DigPotence;public DigMode DigMode;
 public int Dig(IReadOnlySet<Voxel> voxels,int potence,DigMode mode){DigCalls++;DugVoxels=voxels.Count;DigPotence=potence;DigMode=mode;return voxels.Count;}

 public bool TouchContact=true;public List<Action<ShapeResolution>> Pending=new();public int DeliveredHits,DeliveredVoxels;
 public ShapeResolution? Touch(ShapeResolution p,TargetMode mode)=>TouchContact&&!Miss?p with {DirectEntity=1}:null;
 public bool LaunchMissile(SyntacticWizardry.Core.ExecutionContext context,Action<ShapeResolution> impact){Pending.Add(impact);return true;}
 public int ChainCalls,ChainPotence;public bool ChainInward;public Spell? ChainSpell;public Action<ShapeResolution>? ChainHit;
 public ShapeResolution? ChainPreview(ShapeResolution p,bool inward)=>Miss?null:p with{DirectEntity=1};
 public bool LaunchChain(SyntacticWizardry.Core.ExecutionContext context,int potence,bool inward,Action<ShapeResolution> impact){ChainCalls++;ChainPotence=potence;ChainInward=inward;ChainSpell=context.Spell;ChainHit=impact;return true;}
 public int RunePlacements;public SyntacticWizardry.Core.ExecutionContext? PlacedContext;public ShapeResolution? PlacedPlacement;
 public ShapeResolution? RunePreview(ShapeResolution p)=>Miss?null:new ShapeResolution(new Vector3(0,1.5f,0),Vector3.UnitY,Vector3.UnitY,Vector3.UnitY,new HashSet<Voxel>{new(0,1,0)},null,VectorPolicy.SurfaceNormal);
 public bool PlaceRune(SyntacticWizardry.Core.ExecutionContext context,ShapeResolution placement){RunePlacements++;PlacedContext=context;PlacedPlacement=placement;return true;}
 public void MissileImpact(Spell spell,IReadOnlySet<Voxel> voxels,int hits){DeliveredHits=hits;DeliveredVoxels=voxels.Count;}

 public DurationQueue Queue=new();public List<int> Durations=new();public int Traces;
 public void Sustain(SyntacticWizardry.Core.ExecutionContext context,Definition effect){var frozen=DurationRules.Freeze(context,new Engine(new Registry()));Durations.Add(context.DurationMilliseconds);Queue.Add("fake",0,context.DurationMilliseconds,left=>effect.Apply(frozen with {DurationMilliseconds=left}),()=>true);}
public bool AllowDamage=true;public float Healed;public int UtilityCalls;public TargetMode MoveMode;public bool Pull;public int MovePotence;public float LightSeconds;public bool SiphonSend,TeleportCaster;public SiphonResource SiphonResource;public TeleportMode TeleportMode;
 public float Siphon(long id,SiphonResource resource,bool send,int potence){SiphonResource=resource;SiphonSend=send;UtilityCalls++;return 1;}
 public int Mark(ShapeResolution area){UtilityCalls++;return 1;}
 public int Teleport(ShapeResolution area,TeleportMode mode,int potence,bool caster){TeleportMode=mode;TeleportCaster=caster;UtilityCalls++;return 1;}
 public bool SupportCaster;public ProtectionKind LastProtectionKind;
 public bool IsPlayer(long id)=>id==1;
 public int Protection(ShapeResolution area,ProtectionKind kind,int potence,float seconds,bool caster){LastProtectionKind=kind;SupportCaster=caster;UtilityCalls++;return 1;}
 public int Flight(ShapeResolution area,int potence,float seconds,bool caster){SupportCaster=caster;UtilityCalls++;return 1;}
 public int Gravity(ShapeResolution area,bool repel,int potence,bool blocks,bool caster,int milliseconds=0){SupportCaster=caster;UtilityCalls++;return 1;}
 public int Storage(ShapeResolution area,int potence,bool caster){SupportCaster=caster;UtilityCalls++;return 1;}
 public bool CanDamage(long id)=>AllowDamage&&IsLiving(id);
 public bool Restore(long id,float amount){Healed=amount;UtilityCalls++;return true;}
 public int Move(ShapeResolution area,TargetMode mode,bool pull,int potence,int milliseconds=0){MoveMode=mode;Pull=pull;MovePotence=potence;UtilityCalls++;return 1;}
 public int Light(ShapeResolution area,float seconds){LightSeconds=seconds;UtilityCalls++;return 1;}
 public bool Miss;public int Amount;public bool Area;public int LastVoxels;public bool IsLiving(long id)=>id==1;public bool Damage(long id,int amount){Amount+=amount;return true;}public IEnumerable<long> LivingIn(IReadOnlySet<Voxel> v){LastVoxels=v.Count;return Area&&v.Count>0?new long[]{1}:Array.Empty<long>();}public ShapeResolution? Trace(ShapeResolution p,TargetMode m,bool i,double r,Func<long,bool>a){Traces++;return Miss||!a(1)?null:p with{DirectEntity=1};}}
