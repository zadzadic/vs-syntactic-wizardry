namespace SyntacticWizardry.Core;
public sealed class DurationDefinition:Definition {
 public override string Id=>"duration";public override ComponentKind Kind=>ComponentKind.Modifier;
 public override IReadOnlyList<Property> Properties {get;}=new[]{new Property("duration",1,60,30)};
 public override float Cost(Cell cell)=>0;
}
public static class DurationRules {
 public static bool Repeats(string id)=>id is "dig" or "gravity" or "damage" or "restore" or "move" or "siphon" or "light" or "protection" or "flight";
 public static bool Supports(string id)=>Repeats(id)||id is "temporary_block" or "alter";
 public static ExecutionContext Freeze(ExecutionContext c,Engine engine){
  var spell=engine.Decode(Engine.Encode(c.Spell));var cell=spell.Cells.Single(x=>x.Row==c.Cell.Row&&x.Column==c.Cell.Column);
  return c with {Spell=spell,Cell=cell,Parent=c.Parent with {Voxels=new HashSet<Voxel>(c.Parent.Voxels)},Replaying=true};
 }
 public static float Seconds(ExecutionContext c,int fallback)=>c.DurationMilliseconds>0?c.DurationMilliseconds/1000f:fallback;
 public static int Attached(Registry registry,Spell spell,Cell owner){
  var next=spell.Cells.Where(c=>c.Row==owner.Row&&c.Column>owner.Column).OrderBy(c=>c.Column).TakeWhile(c=>c.Id is "duration" or "channel" or "homing").FirstOrDefault(c=>c.Id=="duration");
  return next?.Id=="duration"?registry["duration"].Value(next,"duration")*1000:0;
 }
}
// Replays a field once per server tick. Missed ticks are skipped, never delivered in a burst.
public sealed class DurationQueue {
 private sealed record Field(string Owner,long End,Action<int> Replay,Func<bool> Alive){public long Next;}
 private readonly List<Field> fields=new();
 public int Count=>fields.Count;
 public bool Add(string owner,long now,int milliseconds,Action<int> replay,Func<bool> alive){
  if(milliseconds<=0||milliseconds>60000||fields.Count>=128||fields.Count(f=>f.Owner==owner)>=16)return false;
  fields.Add(new(owner,now+milliseconds,replay,alive){Next=now+50});return true;
 }
 public void Tick(long now){
  foreach(var f in fields.ToArray()){
   if(!fields.Contains(f))continue;
   if(now>=f.End||!f.Alive()){fields.Remove(f);continue;}
   if(now<f.Next)continue;f.Next=now+50;f.Replay((int)(f.End-now));
  }
 }
 public void Cancel(string owner)=>fields.RemoveAll(f=>f.Owner==owner);
 public void Clear()=>fields.Clear();
}
