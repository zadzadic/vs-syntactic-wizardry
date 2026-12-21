using System.Numerics;
using System.Text.Json;
namespace SyntacticWizardry.Core;
public enum ComponentKind { Shape, Effect, Modifier }
public enum TargetMode { Blocks, Entities, All }
public enum VectorPolicy { Forward, Radial, SurfaceNormal }
public record Property(string Id, int Minimum, int Maximum, int Default, string[]? Options = null);
public sealed class Cell { public int Row {get;set;} public int Column {get;set;} public string Id {get;set;}=""; public Dictionary<string,int> Settings {get;set;}=new(); }
public sealed class Spell { public int Schema {get;set;}=1; public string Name {get;set;}="Untitled"; public List<Cell> Cells {get;set;}=new(); }
public record Voxel(int X,int Y,int Z);
public record ShapeResolution(Vector3 Origin,Vector3 Forward,Vector3 Up,Vector3? SurfaceNormal,IReadOnlySet<Voxel> Voxels,long? DirectEntity,VectorPolicy Policy=VectorPolicy.Forward) { public BlockOrigin? BlockOrigin {get;init;} }
public interface ISpellWorld {
 ShapeResolution? Trace(ShapeResolution parent, TargetMode mode, bool inward, double range, Func<long,bool> accepts);
 ShapeResolution? Touch(ShapeResolution parent,TargetMode mode)=>null;
 ShapeResolution? MissilePreview(ShapeResolution parent,bool inward)=>Trace(parent,TargetMode.All,inward,DeliveryRules.MissileRange,IsLiving);
 bool LaunchMissile(ExecutionContext context,Action<ShapeResolution> impact)=>false;
 ShapeResolution? ChainPreview(ShapeResolution parent,bool inward)=>Trace(parent,TargetMode.All,inward,DeliveryRules.MissileRange,IsLiving);
 bool LaunchChain(ExecutionContext context,int potence,bool inward,Action<ShapeResolution> impact)=>false;
 ShapeResolution? RunePreview(ShapeResolution parent)=>null;
 bool PlaceRune(ExecutionContext context,ShapeResolution placement)=>false;
 void MissileImpact(Spell spell,IReadOnlySet<Voxel> voxels,int hits){}
 bool IsLiving(long id);
 IEnumerable<long> LivingIn(IReadOnlySet<Voxel> voxels);
 bool Damage(long id,int amount);
 int TemporaryBlock(BlockOrigin source,IReadOnlySet<Voxel> voxels,int milliseconds)=>0;
 int Dig(IReadOnlySet<Voxel> voxels,int potence,DigMode mode)=>0;
 bool CanDamage(long id)=>IsLiving(id);
 bool CanRestore(long id)=>IsLiving(id);
 bool CanMove(long id)=>IsLiving(id);
 bool Restore(long id,float amount)=>false;
 int RestoreBlocks(IReadOnlySet<Voxel> voxels)=>0;
 int Move(ShapeResolution area,TargetMode mode,bool pull,int potence,int milliseconds=0)=>0;
 int Light(ShapeResolution area,float seconds)=>0;
 bool CanSiphon(long id,bool send)=>send?CanRestore(id):CanDamage(id);
 float Siphon(long id,SiphonResource resource,bool send,int potence)=>0;
 int Mark(ShapeResolution area)=>0;
 bool CanTeleport(long id)=>CanMove(id);
 int Teleport(ShapeResolution area,TeleportMode mode,int potence,bool caster)=>0;
 bool IsPlayer(long id)=>false;
 int Protection(ShapeResolution area,ProtectionKind kind,int potence,float seconds,bool caster)=>0;
 int Flight(ShapeResolution area,int potence,float seconds,bool caster)=>0;
 int Gravity(ShapeResolution area,bool repel,int potence,bool blocks,bool caster,int milliseconds=0)=>0;
 void Channel(ExecutionContext context,Definition effect){}
 void Sustain(ExecutionContext context,Definition effect){}
 int Alter(ShapeResolution area,AlterAbility ability,int potence,int milliseconds,bool caster)=>0;
 int Storage(ShapeResolution area,int potence,bool caster)=>0;
}
public record ExecutionContext(ISpellWorld World,Spell Spell,Cell Cell,ShapeResolution Parent,Func<long,bool> AcceptsContinuation,int DurationMilliseconds=0,bool Replaying=false);
public abstract class Definition {
 public abstract string Id {get;} public abstract ComponentKind Kind {get;}
 public abstract IReadOnlyList<Property> Properties {get;}
 public int Value(Cell cell,string key) { var p=Properties.First(x=>x.Id==key); return cell.Settings.GetValueOrDefault(key,p.Default); }
 public abstract float Cost(Cell cell);
 public virtual bool Accepts(ISpellWorld world,long id)=>false;
 public virtual ShapeResolution? Resolve(ExecutionContext context)=>throw new NotSupportedException();
 public virtual int Apply(ExecutionContext context)=>throw new NotSupportedException();
}
public sealed class TargetDefinition : Definition {
 public override string Id=>"target"; public override ComponentKind Kind=>ComponentKind.Shape;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("target_type",0,2,0,new[]{"Blocks","Entities","All"}),new("impact_direction",0,1,1,new[]{"Outward","Inward"})};
 public override float Cost(Cell cell)=>3;
 public override ShapeResolution? Resolve(ExecutionContext c)=>c.World.Trace(c.Parent,(TargetMode)Value(c.Cell,"target_type"),Value(c.Cell,"impact_direction")==1,64,c.AcceptsContinuation);
}
public sealed class DamageDefinition : Definition {
 public override string Id=>"damage"; public override ComponentKind Kind=>ComponentKind.Effect;
 public override IReadOnlyList<Property> Properties {get;}=new Property[]{new("potence",1,10,1),new("damage_kind",3,3,3,new[]{"Physical"})};
 public override float Cost(Cell cell)=>3*Value(cell,"potence");
 public override bool Accepts(ISpellWorld w,long id)=>w.CanDamage(id);
 public override int Apply(ExecutionContext c) {
  var ids=c.Parent.DirectEntity is long id?new[]{id}:c.World.LivingIn(c.Parent.Voxels);
  return ids.Distinct().Count(x=>Accepts(c.World,x)&&c.World.Damage(x,Value(c.Cell,"potence")));
 }
}
public sealed class Registry {
 private readonly Dictionary<string,Definition> definitions=new(StringComparer.Ordinal);
 public Registry(){Register(new TargetDefinition());Register(new SphereDefinition());Register(new BoxDefinition());Register(new CircleDefinition());Register(new ConeDefinition());Register(new TriangleDefinition());Register(new FloatingDefinition());Register(new DamageDefinition());Register(new RestoreDefinition());Register(new MoveDefinition());Register(new LightDefinition());Register(new SiphonDefinition());Register(new MarkDefinition());Register(new TeleportDefinition());Register(new ProtectionDefinition());Register(new FlightDefinition());Register(new StorageDefinition());Register(new GravityDefinition());Register(new DurationDefinition());Register(new MissileDefinition());Register(new ChainDefinition());Register(new TouchDefinition());Register(new RuneDefinition());Register(new DigDefinition());Register(new TemporaryBlockDefinition());Register(new AlterDefinition());Register(new ChannelDefinition());Register(new HomingDefinition());}
 public void Register(Definition d)=>definitions.Add(d.Id,d);
 public bool TryGet(string id,out Definition d)=>definitions.TryGetValue(id,out d!);
 public Definition this[string id]=>definitions[id];
 public IEnumerable<Definition> All=>definitions.Values;
}
public sealed class Engine(Registry registry) {
 public const int Rows=5,Columns=5, MaxJson=8192;
 public static Spell Starter()=>new(){Name="Target Damage",Cells=new(){new(){Row=0,Column=0,Id="target",Settings=new(){{"target_type",1}}},new(){Row=1,Column=0,Id="damage"}}};
 public string? Validate(Spell? spell){
  if(spell is null||spell.Schema!=1||spell.Name is null||spell.Name.Length is <1 or >48||spell.Name.Any(char.IsControl)||spell.Cells is null||spell.Cells.Count is <1 or >25)return "Invalid spell format.";
  var positions=new HashSet<(int,int)>();
  foreach(var c in spell.Cells){if(c is null||c.Id is null||c.Row<0||c.Row>=Rows||c.Column<0||c.Column>=Columns||!positions.Add((c.Row,c.Column))||!registry.TryGet(c.Id,out var d)||c.Settings is null)return "Invalid cell.";
   foreach(var p in c.Settings){var def=d.Properties.FirstOrDefault(x=>x.Id==p.Key);if(def is null||p.Value<def.Minimum||p.Value>def.Maximum)return "Invalid property.";}}
  var rows=spell.Cells.GroupBy(c=>c.Row).OrderBy(g=>g.Key).ToArray();
  var first=rows[0].Where(c=>registry[c.Id].Kind!=ComponentKind.Modifier).ToArray();
  if(rows[0].Key!=0||first.Length==0||first.Any(c=>registry[c.Id].Kind!=ComponentKind.Shape&&c.Id is not ("teleport" or "protection" or "flight" or "storage" or "gravity" or "alter")))return "Start with a Shape, or a caster utility effect.";
  int inherited=0;
  for(int i=0;i<rows.Length;i++){
   if(rows[i].Key!=i)return "Rows must be contiguous.";
   var main=rows[i].Where(c=>registry[c.Id].Kind!=ComponentKind.Modifier).OrderBy(c=>c.Column).ToArray();
   if(main.Length==0)return "A Modifier needs a Shape or Effect to its left in the same row.";
   if(main.Select(c=>registry[c.Id].Kind).Distinct().Count()!=1)return "Do not mix Shapes and Effects in a row in this build.";
   if(registry[main[0].Id].Kind==ComponentKind.Shape&&main.Length!=1)return "One Shape per row in this build.";
   foreach(var modifier in rows[i].Where(c=>registry[c.Id].Kind==ComponentKind.Modifier)){
    var owner=rows[i].Where(c=>c.Column<modifier.Column&&registry[c.Id].Kind!=ComponentKind.Modifier).OrderByDescending(c=>c.Column).FirstOrDefault();
    if(owner==null)return "Place modifiers to the right of a Shape or Effect."; if(modifier.Id=="homing"&&owner.Id is not ("missile" or "chain"))return "Homing requires Missile or Chain."; if(rows[i].Count(c=>c.Id==modifier.Id&&c.Column>owner.Column&&!main.Any(m=>m.Column>owner.Column&&m.Column<c.Column))>1)return "Duplicate modifier."; if(modifier.Id=="channel"&&spell.Cells.Any(c=>c.Id=="rune"))return "Channel cannot be used with Rune.";
   }
   if(registry[main[0].Id].Kind==ComponentKind.Shape){int attached=DurationRules.Attached(registry,spell,main[0]);if(attached>0)inherited=attached;}
   else foreach(var effect in main)if((DurationRules.Attached(registry,spell,effect)>0||inherited>0)&&!DurationRules.Supports(effect.Id))return "Duration supports Dig, Gravity, Damage, Restore, Move, Siphon, Light, Protection, Flight, Temporary Block and Alter.";
  }
  if(rows[^1].All(c=>registry[c.Id].Kind!=ComponentKind.Effect))return "Last row must contain Effects.";
  return null;
 }
 public int OutlineMilliseconds(Spell spell){
  int inherited=0,lifetime=0;
  foreach(var row in spell.Cells.GroupBy(c=>c.Row).OrderBy(g=>g.Key))foreach(var cell in row.Where(c=>registry[c.Id].Kind!=ComponentKind.Modifier)){
   int attached=DurationRules.Attached(registry,spell,cell);
   if(registry[cell.Id].Kind==ComponentKind.Shape){if(attached>0)inherited=attached;}
   else {int duration=attached>0?attached:inherited;lifetime=Math.Max(lifetime,duration>0?duration:4000);}
  }
  return Math.Max(1,lifetime);
 }
 private static readonly Registry PricingRegistry=new();
 public static float BaseComponentCost(Cell c)=>(c.Id switch {
  "touch"=>1f, "target"=>3f, "missile"=>3f, "chain"=>5f, "rune"=>5f, "floating"=>3f,
  "sphere"=>9f, "box"=>9f, "circle"=>7f, "cone"=>7f, "triangle"=>7f,
  "damage"=>4f, "restore"=>8f, "move"=>4f, "light"=>c.Settings.GetValueOrDefault("potence",1)==2?10f:1f,
  "siphon"=>5f, "mark"=>1f, "teleport"=>13f, "protection"=>8f, "flight"=>13f, "storage"=>5f,
  "gravity"=>8f, "dig"=>3f, "temporary_block"=>3f, "alter"=>5f, "duration"=>3f, "channel"=>3f, "homing"=>5f,
  _=>1f
 })+(PricingRegistry.TryGet(c.Id,out var definition)&&definition.Properties.Any(p=>p.Id=="potence")?0.33f*definition.Value(c,"potence"):0f);
 public float Cost(Spell spell,float multiplier=1)=>spell.Cells.Sum(BaseComponentCost)*multiplier;
 public static string Encode(Spell s)=>JsonSerializer.Serialize(s);
 public Spell Decode(string json){if(string.IsNullOrEmpty(json)||json.Length>MaxJson)throw new FormatException("Spell data too large or empty.");var s=JsonSerializer.Deserialize<Spell>(json,new JsonSerializerOptions{MaxDepth=12});var error=Validate(s);if(error!=null)throw new FormatException(error);return s!;}
 public int Execute(ISpellWorld world,Spell spell,ShapeResolution root,Action<ShapeResolution>? observeArea=null,bool applyEffects=true,int startRow=0,int inheritedDuration=0){var error=Validate(spell);if(error!=null)throw new ArgumentException(error);int hits=0;
  void Row(int row,ShapeResolution parent,int inherited){var cells=spell.Cells.Where(c=>c.Row==row&&registry[c.Id].Kind!=ComponentKind.Modifier).OrderBy(c=>c.Column).ToArray();if(cells.Length==0)return;bool shape=false;
   bool Accept(long id){var next=spell.Cells.Where(c=>c.Row==row+1&&registry[c.Id].Kind==ComponentKind.Effect).ToArray();return next.Length==0||next.Any(c=>registry[c.Id].Accepts(world,id));}
   foreach(var c in cells){var d=registry[c.Id];int attached=DurationRules.Attached(registry,spell,c);int duration=attached>0?attached:inherited;var ctx=new ExecutionContext(world,spell,c,parent,Accept,duration);
    if(d.Kind==ComponentKind.Shape){
     shape=true;
     if(d is RuneDefinition&&applyEffects){
      var frozen=DurationRules.Freeze(ctx,this);
      var placement=d.Resolve(ctx);
      if(placement!=null&&world.PlaceRune(frozen,placement))hits++;
     }else if(d is ChainDefinition&&applyEffects){
      var frozen=DurationRules.Freeze(ctx,this);
      int potence=d.Value(ctx.Cell,"potence");bool inward=d.Value(ctx.Cell,"impact_direction")==1;
      if(world.LaunchChain(frozen,potence,inward,resolved=>{
       var areas=new HashSet<Voxel>();int delivered=Execute(world,frozen.Spell,resolved,r=>areas.UnionWith(r.Voxels),true,row+1,duration);world.MissileImpact(frozen.Spell,areas,delivered);
      }))hits++;
     }else if(d is MissileDefinition&&applyEffects){
      var frozen=DurationRules.Freeze(ctx,this);
      if(world.LaunchMissile(frozen,resolved=>{
       var areas=new HashSet<Voxel>();int delivered=Execute(world,frozen.Spell,resolved,r=>areas.UnionWith(r.Voxels),true,row+1,duration);world.MissileImpact(frozen.Spell,areas,delivered);
      }))hits++;
     }else {var resolved=d.Resolve(ctx);if(resolved!=null)Row(row+1,resolved,duration);}
    }
    else if(d.Kind==ComponentKind.Effect){
     if(parent.DirectEntity==null&&parent.Voxels.Count>0)observeArea?.Invoke(parent);
     if(applyEffects){hits+=d.Apply(ctx);if(ChannelRules.Applies(spell,c))world.Channel(ctx,d);else if(duration>0&&DurationRules.Repeats(d.Id))world.Sustain(ctx,d);}
    }
   }
   if(!shape)Row(row+1,parent,inherited);
  } Row(startRow,root,inheritedDuration);return hits;
 }
}
