using System.Numerics;
using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
namespace SyntacticWizardry.Game;
public sealed class RuneRuntime:ModSystem {
 private ICoreServerAPI server=null!;private long listener;
 private readonly Dictionary<long,EntityRune> runes=new();
 public override void Start(ICoreAPI api)=>api.RegisterEntity("WizardryRune",typeof(EntityRune));
 public override void StartServerSide(ICoreServerAPI api){server=api;listener=api.Event.RegisterGameTickListener(Tick,50);}
 internal void Register(EntityRune rune){if(server!=null)runes[rune.EntityId]=rune;}
 internal void Unregister(EntityRune rune)=>runes.Remove(rune.EntityId);
 internal bool Owns(EntityRune rune)=>runes.TryGetValue(rune.EntityId,out var active)&&ReferenceEquals(active,rune);
 internal bool Place(IPlayer owner,SyntacticWizardry.Core.ExecutionContext context,ShapeResolution placement){
  if(server==null||!owner.Entity.Alive)return false;
  string uid=owner.PlayerUID;
  if(runes.Count>=128||runes.Values.Count(r=>r.Attributes.GetString("swOwner","")==uid)>=16){Notify(owner,"Rune: limit of 16 per caster and 128 per server.");return false;}
  var frozen=DurationRules.Freeze(context,WizardryMod.Engine);
  int row=frozen.Cell.Row;
  int inherited=DurationRules.Attached(WizardryMod.Registry,frozen.Spell,frozen.Cell);
  var type=server.World.GetEntityType(new AssetLocation("syntacticwizardry:rune"));
  if(type==null)return false;
  var rune=(EntityRune)server.World.ClassRegistry.CreateEntity(type);
  var normal=placement.SurfaceNormal??Vector3.UnitY;
  var surface=placement.Origin-normal*.5f;
  rune.Pos.SetPos(surface.X,surface.Y,surface.Z);
  rune.Pos.Dimension=owner.Entity.Pos.Dimension;
  var a=rune.Attributes;
  a.SetString("swOwner",uid);
  a.SetString("swSpell",Engine.Encode(frozen.Spell));
  a.SetInt("swRow",row);
  a.SetInt("swInherited",inherited);
  var cell=placement.Voxels.Count>0?placement.Voxels.First():SpatialGeometry.CellAt(placement.Origin);
  a.SetInt("swVX",cell.X);a.SetInt("swVY",cell.Y);a.SetInt("swVZ",cell.Z);
  a.SetDouble("swOX",placement.Origin.X);a.SetDouble("swOY",placement.Origin.Y);a.SetDouble("swOZ",placement.Origin.Z);
  a.SetDouble("swFX",placement.Forward.X);a.SetDouble("swFY",placement.Forward.Y);a.SetDouble("swFZ",placement.Forward.Z);
  a.SetDouble("swUX",placement.Up.X);a.SetDouble("swUY",placement.Up.Y);a.SetDouble("swUZ",placement.Up.Z);
  a.SetDouble("swNX",normal.X);a.SetDouble("swNY",normal.Y);a.SetDouble("swNZ",normal.Z);
  a.SetInt("swPolicy",(int)placement.Policy);
  a.SetLong("swArm",server.World.ElapsedMilliseconds+250);
  try{server.World.SpawnEntity(rune);}catch{runes.Remove(rune.EntityId);return false;}
  return true;
 }
 private void Tick(float dt){
  if(server==null)return;
  long now=server.World.ElapsedMilliseconds;
  foreach(var rune in runes.Values.ToArray()){
   if(!rune.Alive){runes.Remove(rune.EntityId);continue;}
   if(now<rune.Attributes.GetLong("swArm"))continue;
   string uid=rune.Attributes.GetString("swOwner","");
   if(server.World.PlayerByUid(uid) is not IServerPlayer owner||owner.ConnectionState!=EnumClientState.Playing||!owner.Entity.Alive||owner.Entity.Pos.Dimension!=rune.Pos.Dimension)continue;
   var cell=new Voxel(rune.Attributes.GetInt("swVX"),rune.Attributes.GetInt("swVY"),rune.Attributes.GetInt("swVZ"));
   EntityAgent? target=null;
   foreach(var entity in server.World.GetEntitiesAround(new Vec3d(cell.X+.5,cell.Y+.5,cell.Z+.5),1.5f,2f)){
    if(entity is not EntityAgent agent||!agent.Alive||agent.Pos.Dimension!=rune.Pos.Dimension)continue;
    var p=agent.Pos;var b=agent.CollisionBox;if(b==null)continue;
    var box=new MoveBox(p.X+b.X1,p.Y+b.Y1,p.Z+b.Z1,p.X+b.X2,p.Y+b.Y2,p.Z+b.Z2);
    if(RuneRules.Occupies(cell,box)){target=agent;break;}
   }
   if(target==null)continue;
   try{Activate(owner,rune,target);}
   catch(Exception ex){server.Logger.Error("Rune stopped: {0}",ex);}
   rune.Die(EnumDespawnReason.Removed);
  }
 }
 private void Activate(IServerPlayer owner,EntityRune rune,EntityAgent target){
  var a=rune.Attributes;Spell spell;
  try{spell=WizardryMod.Engine.Decode(a.GetString("swSpell",""));}
  catch(Exception ex) when(ex is FormatException or System.Text.Json.JsonException){server.Logger.Warning("Removed invalid Wizardry rune: {0}",ex.Message);return;}
  var origin=new Vector3((float)a.GetDouble("swOX"),(float)a.GetDouble("swOY"),(float)a.GetDouble("swOZ"));
  var forward=new Vector3((float)a.GetDouble("swFX"),(float)a.GetDouble("swFY"),(float)a.GetDouble("swFZ"));
  var up=new Vector3((float)a.GetDouble("swUX"),(float)a.GetDouble("swUY"),(float)a.GetDouble("swUZ"));
  var normal=new Vector3((float)a.GetDouble("swNX"),(float)a.GetDouble("swNY"),(float)a.GetDouble("swNZ"));
  var cell=new Voxel(a.GetInt("swVX"),a.GetInt("swVY"),a.GetInt("swVZ"));
  var placement=new ShapeResolution(origin,forward,up,normal,new HashSet<Voxel>{cell},target.EntityId,(VectorPolicy)a.GetInt("swPolicy")){BlockOrigin=new(new(cell.X,cell.Y-1,cell.Z),Vector3.UnitY,TemporaryBlockRuntime.ReadMaterial(server,rune.Pos.Dimension,new(cell.X,cell.Y-1,cell.Z)))};
  var world=new WorldAdapter(server,owner,true);
  var area=new HashSet<Voxel>();
  int hits=WizardryMod.Engine.Execute(world,spell,placement,r=>area.UnionWith(r.Voxels),true,a.GetInt("swRow")+1,a.GetInt("swInherited"));
  if(area.Count>0)server.ModLoader.GetModSystem<WizardryMod>().Delivered(owner,spell,area,hits);
 }
 private static void Notify(IPlayer owner,string message){if(owner is IServerPlayer player)player.SendMessage(0,message,EnumChatType.Notification);}
 public override void Dispose(){if(server!=null)server.Event.UnregisterGameTickListener(listener);runes.Clear();base.Dispose();}
}
