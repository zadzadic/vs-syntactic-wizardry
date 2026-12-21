using System.Numerics;
using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
namespace SyntacticWizardry.Game;
internal sealed class MoveRuntime(ICoreServerAPI api,System.Func<string,BlockPos,bool>? canEdit=null,System.Func<string,bool>? ownerOnline=null,System.Func<string,Entity,bool>? canPush=null) {
 private sealed class Member(EntityMovedBlock entity){public EntityMovedBlock Entity=entity;public Vector3? Fixed;}
 private sealed class Group(string id,string owner,int dimension,int potence){
  public string Id=id,Owner=owner;public int Dimension=dimension,Potence=potence,Ticks,Rest,GravityTicks=1200;
  public bool Gravity,Repel,NoImpact;public Vector3 Center;
  public Vector3 Offset,Velocity,DriveDirection;public float Remaining;public List<Member> Members=new();public List<Member> Stopped=new();public int Expected;
 }
 private readonly Dictionary<string,Group> groups=new();
 private readonly CollisionTester collisions=new();
 private static readonly Cuboidf UnitBox=new(-.499f,.001f,-.499f,.499f,.999f,.499f);
 internal void Register(EntityMovedBlock entity){
  var a=entity.Attributes;string id=a.GetString("swGroup","");if(id.Length==0)return;
  if(!groups.TryGetValue(id,out var g)){
   g=new(id,a.GetString("swOwner",""),entity.Pos.Dimension,a.GetInt("swPotence",1));
   g.GravityTicks=a.GetInt("swGravityTicks",1200);g.Gravity=a.GetBool("swGravityBlock");g.NoImpact=a.GetBool("swGravityNoImpact")||g.Gravity;g.Repel=a.GetBool("swGravityRepel");g.Center=Read(a,"swGravityCenter");
   g.Expected=a.GetInt("swCount",1);g.Offset=Read(a,"swOffset");g.Velocity=Read(a,"swVelocity");g.Ticks=a.GetInt("swTicks");g.DriveDirection=Read(a,"swDriveDirection");g.Remaining=a.GetFloat("swMoveRemaining");groups.Add(id,g);
  }
  if(g.Members.Any(m=>m.Entity.EntityId==entity.EntityId))return;
  var member=new Member(entity){Fixed=a.GetBool("swFixed")?Read(a,"swFixedOffset"):null};g.Members.Add(member);if(member.Fixed!=null)g.Stopped.Add(member);
 }
 internal void Unregister(EntityMovedBlock entity){
  string id=entity.Attributes.GetString("swGroup","");if(groups.TryGetValue(id,out var g)){g.Members.RemoveAll(m=>m.Entity.EntityId==entity.EntityId);g.Stopped.RemoveAll(m=>m.Entity.EntityId==entity.EntityId);if(g.Members.Count==0)groups.Remove(id);}
 }
 private static Vector3 Read(ITreeAttribute a,string key)=>new((float)a.GetDouble(key+"X"),(float)a.GetDouble(key+"Y"),(float)a.GetDouble(key+"Z"));
 private static void Write(ITreeAttribute a,string key,Vector3 v){a.SetDouble(key+"X",v.X);a.SetDouble(key+"Y",v.Y);a.SetDouble(key+"Z",v.Z);}
 internal int Launch(IPlayer owner,ShapeResolution area,bool pull,int potence)=>Launch(owner.PlayerUID,owner.Entity.Pos.Dimension,area,pull,potence);
 internal int LaunchGravity(IPlayer owner,ShapeResolution area,bool repel,int potence,int milliseconds=0){
  var candidates=area.Voxels.Where(v=>{var p=new BlockPos(v.X,v.Y,v.Z,owner.Entity.Pos.Dimension);return Editable(owner.PlayerUID,p)&&Eligible(api.World.BlockAccessor.GetBlock(p),p,potence);}).ToArray();
  if(candidates.Length>512||groups.Values.Sum(g=>g.Members.Count)+candidates.Length>2048){
   if(owner is IServerPlayer player)player.SendMessage(0,"Gravity: up to 512 blocks and 2048 airborne blocks at once.",EnumChatType.Notification);return 0;
  }
  int count=0;
  foreach(var v in candidates)count+=Launch(owner.PlayerUID,owner.Entity.Pos.Dimension,area with {Voxels=new HashSet<Voxel>{v}},false,potence,area.Origin,repel,milliseconds);
  return count;
 }
 internal int Launch(string ownerId,int dimension,ShapeResolution area,bool pull,int potence,Vector3? gravityCenter=null,bool repel=false,int milliseconds=0){
  var chosen=new List<(BlockPos Pos,Block Block,TreeAttribute? Data,string? Class)>();
  foreach(var v in area.Voxels){
   var p=new BlockPos(v.X,v.Y,v.Z,dimension);if(!Editable(ownerId,p))continue;
   var b=api.World.BlockAccessor.GetBlock(p);if(!Eligible(b,p,potence))continue;
   var be=api.World.BlockAccessor.GetBlockEntity(p);TreeAttribute? data=null;string? cls=null;
   if(be!=null){data=new();be.ToTreeAttributes(data);cls=api.World.ClassRegistry.GetBlockEntityClass(be.GetType());}
   chosen.Add((p,b,data,cls));
  }
  if(chosen.Count==0)return 0;
  if(chosen.Count>512||groups.Values.Sum(g=>g.Members.Count)+chosen.Count>2048){
   if(api.World.PlayerByUid(ownerId) is IServerPlayer player)player.SendMessage(0,"Move: up to 512 blocks per cast and 2048 airborne blocks at once.",EnumChatType.Notification);return 0;
  }
  var center=new Vector3((float)chosen.Average(x=>x.Pos.X+.5),(float)chosen.Average(x=>x.Pos.Y+.5),(float)chosen.Average(x=>x.Pos.Z+.5));
  var velocity=MoveRules.Direction(area,center,pull)*(float)MoveRules.BlockImpulse(potence);
  string id=Guid.NewGuid().ToString("N");
  // Capture the complete occupancy and block-entity data before removing any member.
  foreach(var x in chosen)api.World.BlockAccessor.SetBlock(0,x.Pos);
  try{
   foreach(var x in chosen){
    var entity=new EntityMovedBlock(x.Block,x.Pos){blockEntityAttributes=x.Data,blockEntityClass=x.Class!};
    entity.Pos.Y=x.Pos.Y;entity.Pos.Dimension=x.Pos.dimension;
    var a=entity.Attributes;if(gravityCenter is Vector3 field){a.SetInt("swGravityTicks",milliseconds>0?Math.Max(1,(milliseconds+49)/50):1200);a.SetBool("swGravityBlock",true);a.SetBool("swGravityNoImpact",true);a.SetBool("swGravityRepel",repel);Write(a,"swGravityCenter",field);velocity=Vector3.Zero;}a.SetString("swGroup",id);a.SetString("swOwner",ownerId);a.SetInt("swPotence",potence);a.SetInt("swCount",chosen.Count);Write(a,"swVelocity",velocity);if(gravityCenter==null){Write(a,"swDriveDirection",Vector3.Normalize(velocity));a.SetFloat("swMoveRemaining",(float)MoveRules.Distance(potence));}
    api.World.SpawnEntity(entity);
   }
  }catch{
   if(groups.Remove(id,out var partial))foreach(var m in partial.Members)m.Entity.Die(EnumDespawnReason.Removed);
   foreach(var x in chosen){api.World.BlockAccessor.SetBlock(x.Block.Id,x.Pos);if(x.Data!=null)api.World.BlockAccessor.GetBlockEntity(x.Pos)?.FromTreeAttributes(x.Data,api.World);}
   throw;
  }
  foreach(var x in chosen){api.World.BlockAccessor.MarkBlockDirty(x.Pos);api.World.BlockAccessor.TriggerNeighbourBlockUpdate(x.Pos);}
  return chosen.Count;
 }
 private bool Editable(string ownerId,BlockPos p){
  if(!api.World.BlockAccessor.IsValidPos(p)||api.World.BlockAccessor.GetChunkAtBlockPos(p)==null)return false;
  if(canEdit!=null)return canEdit(ownerId,p);
  var owner=api.World.PlayerByUid(ownerId);return owner!=null&&api.World.Claims.TestAccess(owner,p,EnumBlockAccessFlags.BuildOrBreak)==EnumWorldAccessResponse.Granted;
 }
 private bool Eligible(Block b,BlockPos p,int potence){
  if(b.Id==0||b.BlockMaterial is EnumBlockMaterial.Mantle or EnumBlockMaterial.Meta||b.IsLiquid()||b.GetResistance(api.World.BlockAccessor,p)<0||b.GetRequiredMiningTier(api.World,p)>Math.Clamp(potence,1,5))return false;
  if(potence==1&&b.BlockMaterial is not (EnumBlockMaterial.Soil or EnumBlockMaterial.Sand or EnumBlockMaterial.Gravel or EnumBlockMaterial.Snow))return false;
  // Full solid voxels have an unambiguous moving hull. Doors, multi-part and partial blocks stay in place.
  var boxes=b.GetCollisionBoxes(api.World.BlockAccessor,p);
  return boxes?.Length==1&&boxes[0].X1<=.001&&boxes[0].Y1<=.001&&boxes[0].Z1<=.001&&boxes[0].X2>=.999&&boxes[0].Y2>=.999&&boxes[0].Z2>=.999&&b.GetType().Name!="BlockMultiblock";
 }
 private static MoveBox Box(Member m,Vector3 offset){var p=m.Entity.initialPos;return new(p.X+offset.X+.001,p.Y+offset.Y+.001,p.Z+offset.Z+.001,p.X+offset.X+.999,p.Y+offset.Y+.999,p.Z+offset.Z+.999);}
 private static MoveBox Box(Entity e){var p=e.Pos;var b=e.CollisionBox;return new(p.X+b.X1,p.Y+b.Y1,p.Z+b.Z1,p.X+b.X2,p.Y+b.Y2,p.Z+b.Z2);}
 private bool CanOccupy(Group g,Member member,Vector3 offset){
  var p=member.Entity.initialPos;var position=new Vec3d(p.X+.5+offset.X,p.Y+offset.Y,p.Z+.5+offset.Z);
  var target=new BlockPos((int)Math.Floor(position.X),(int)Math.Floor(position.Y),(int)Math.Floor(position.Z),g.Dimension);
  if(!Editable(g.Owner,target))return false;
  position.Y+=p.InternalY-p.Y;
  if(collisions.IsColliding(api.World.BlockAccessor,UnitBox,position,false))return false;
  var box=Box(member,offset);
  if(g.Gravity&&groups.Values.Where(other=>other!=g&&other.Dimension==g.Dimension).SelectMany(other=>other.Members.Select(m=>(Member:m,Offset:m.Fixed??other.Offset))).Any(other=>box.Intersects(Box(other.Member,other.Offset))))return false;
  return !g.Stopped.Any(m=>m!=member&&m.Fixed is Vector3 fixedOffset&&box.Intersects(Box(m,fixedOffset)));
 }
 internal void Tick(){
  foreach(var g in groups.Values.ToArray()){
   g.Members.RemoveAll(m=>!m.Entity.Alive);
   if(g.Members.Count==0){groups.Remove(g.Id);continue;}
   if(g.Members.Count!=g.Expected)continue;
   // An offline owner's blocks stay preserved rather than bypassing claim checks.
   if(!(ownerOnline?.Invoke(g.Owner)??(api.World.PlayerByUid(g.Owner)!=null)))continue;
   if(g.Gravity){TickGravity(g);continue;}
   var before=g.Offset;bool driven=g.Remaining>1e-5f;var requested=driven?g.DriveDirection*Math.Min(g.Remaining,(float)MoveRules.BlockImpulse(g.Potence)):g.Velocity;var actual=Vector3.Zero;
   foreach(int axis in new[]{1,0,2}){
    float amount=axis==0?requested.X:axis==1?requested.Y:requested.Z;float moved=0;
    while(Math.Abs(amount-moved)>1e-5){
     float step=MathF.CopySign(Math.Min(.25f,Math.Abs(amount-moved)),amount-moved);
     Vector3 delta=axis==0?new(step,0,0):axis==1?new(0,step,0):new(0,0,step);
     Vector3 start=before+actual;bool hasActive=false;
     // Floor contact clips downward movement for the group without freezing its horizontal axes.
     if(axis==1&&step<0){
      var active=g.Members.Where(m=>m.Fixed==null).ToArray();
      if(active.Length==0)break;
      if(active.Any(m=>!CanOccupy(g,m,start+delta))){
       float lo=0,hi=1;
       for(int j=0;j<12;j++){float mid=(lo+hi)*.5f;if(active.All(m=>CanOccupy(g,m,start+delta*mid)))lo=mid;else hi=mid;}
       var clipped=delta*lo;Contacts(g,start,clipped);actual+=clipped;moved+=step*lo;
       break;
      }
     }
     foreach(var m in g.Members.Where(m=>m.Fixed==null).ToArray()){
      hasActive=true;
      if(CanOccupy(g,m,start+delta))continue;
      // Stop at contact; stationary members immediately obstruct following layers.
      float lo=0,hi=1;for(int j=0;j<10;j++){float mid=(lo+hi)*.5f;if(CanOccupy(g,m,start+delta*mid))lo=mid;else hi=mid;}
      m.Fixed=start+delta*lo;g.Stopped.Add(m);
     }
     if(!hasActive||g.Members.All(m=>m.Fixed!=null))break;
     // A newly stopped member may obstruct another member on this very step.
     if(g.Members.Any(m=>m.Fixed==null&&!CanOccupy(g,m,start+delta)))continue;
     Contacts(g,start,delta);
     actual+=delta;moved+=step;
    }
   }
   g.Offset=before+actual;g.Ticks++;
   if(driven){float progress=Math.Max(0,Vector3.Dot(actual,g.DriveDirection));g.Remaining=Math.Max(0,g.Remaining-progress);if(progress<1e-5f||g.Members.All(m=>m.Fixed!=null))g.Remaining=0;}
   // Assistance ending never removes momentum or disables airborne contacts.
   g.Velocity=new((Math.Abs(actual.X-requested.X)>1e-4?0:requested.X)*.98f,((Math.Abs(actual.Y-requested.Y)>1e-4?0:requested.Y)-.04f)*.98f,(Math.Abs(actual.Z-requested.Z)>1e-4?0:requested.Z)*.98f);
   if(driven)g.Velocity=g.Remaining>1e-5f?g.DriveDirection*Math.Min(g.Remaining,(float)MoveRules.BlockImpulse(g.Potence)):Vector3.Zero;
   Contacts(g,g.Offset,Vector3.Zero);
   foreach(var m in g.Members){var p=m.Entity.initialPos;var o=m.Fixed??g.Offset;m.Entity.Pos.SetPos(p.X+.5+o.X,p.Y+o.Y,p.Z+.5+o.Z);m.Entity.Pos.Motion.Set(g.Velocity.X/3,g.Velocity.Y/3,g.Velocity.Z/3);Save(g,m);}
   bool stopped=actual.LengthSquared()<.0016f;g.Rest=stopped?g.Rest+1:0;
   if(g.Members.All(m=>m.Fixed!=null)||g.Rest>=4||g.Ticks>=20*g.Potence+600)Finish(g);
  }
 }
 private void TickGravity(Group g){
  var member=g.Members[0];var entity=member.Entity;
  bool AtCenter(){var box=Box(member,g.Offset);return !g.Repel&&g.Center.X>=box.X1-.02&&g.Center.X<=box.X2+.02&&g.Center.Y>=box.Y1-.02&&g.Center.Y<=box.Y2+.02&&g.Center.Z>=box.Z1-.02&&g.Center.Z<=box.Z2+.02;}
  bool Consume(){
   if(!AtCenter())return false;
   var p=new BlockPos((int)Math.Floor(entity.initialPos.X+g.Offset.X),(int)Math.Floor(entity.initialPos.Y+g.Offset.Y),(int)Math.Floor(entity.initialPos.Z+g.Offset.Z),g.Dimension);
   if(!Editable(g.Owner,p)||api.World.BlockAccessor.GetBlock(p).Id!=0)return false;
   api.World.BlockAccessor.SetBlock(entity.Block.Id,p);
   if(entity.blockEntityAttributes is TreeAttribute data){data.SetInt("posx",p.X);data.SetInt("posy",p.Y);data.SetInt("posz",p.Z);api.World.BlockAccessor.GetBlockEntity(p)?.FromTreeAttributes(data,api.World);}
   api.World.BlockAccessor.BreakBlock(p,api.World.PlayerByUid(g.Owner));
   groups.Remove(g.Id);entity.Die(EnumDespawnReason.Removed);return true;
  }
  if(Consume())return;
  var origin=entity.initialPos;var center=new Vector3(origin.X+.5f,origin.Y+.5f,origin.Z+.5f)+g.Offset;
  var direction=GravityRules.Direction(g.Center,center,g.Repel);
  var requested=GravityRules.Motion(g.Velocity,direction,GravityRules.EffectivePotence(g.Potence,1),false);
  var actual=Vector3.Zero;
  foreach(int axis in new[]{1,0,2}){
   float amount=axis==0?requested.X:axis==1?requested.Y:requested.Z;float moved=0;
   while(Math.Abs(amount-moved)>1e-5){
    float step=MathF.CopySign(Math.Min(.125f,Math.Abs(amount-moved)),amount-moved);
    var delta=axis==0?new Vector3(step,0,0):axis==1?new Vector3(0,step,0):new Vector3(0,0,step);
    if(!CanOccupy(g,member,g.Offset+actual+delta))break;
    Contacts(g,g.Offset+actual,delta);actual+=delta;moved+=step;
   }
  }
  g.Offset+=actual;g.Ticks++;
  g.Velocity=new Vector3(Math.Abs(actual.X-requested.X)>1e-4?0:requested.X,Math.Abs(actual.Y-requested.Y)>1e-4?0:requested.Y,Math.Abs(actual.Z-requested.Z)>1e-4?0:requested.Z)*.98f;
  entity.Pos.SetPos(origin.X+.5+g.Offset.X,origin.Y+g.Offset.Y,origin.Z+.5+g.Offset.Z);entity.Pos.Motion.Set(g.Velocity.X/3,g.Velocity.Y/3,g.Velocity.Z/3);Save(g,member);
  if(Consume())return;
  // After sixty seconds release the body into ordinary collision-preserving settlement.
  if(g.Ticks>=g.GravityTicks){g.Gravity=false;g.Velocity=Vector3.Zero;Save(g,member);}
 }
 private void Contacts(Group g,Vector3 start,Vector3 delta){
  // Query each swept voxel, not the area's enclosing cuboid: empty holes remain empty.
  var pushed=new HashSet<long>();
  foreach(var m in g.Members){
   var offset=m.Fixed??start;var motion=m.Fixed==null?delta:Vector3.Zero;var box=Box(m,offset);
   var center=new Vec3d((box.X1+box.X2)*.5,(box.Y1+box.Y2)*.5,(box.Z1+box.Z2)*.5);
   foreach(var e in api.World.GetEntitiesAround(center,2+motion.Length(),3+motion.Length())){
    if(e is not EntityAgent||!e.Alive||e.Pos.Dimension!=g.Dimension||e.CollisionBox==null||!CanPush(g,e))continue;
    var target=Box(e);if(!MoveCollision.Sweeps(box,motion,target)&&!box.Intersects(target))continue;
    if(!pushed.Add(e.EntityId))continue;
    var shift=motion;
    if(box.Intersects(target)&&shift.LengthSquared()<1e-8){
     var options=new[]{new Vector3((float)(box.X1-target.X2-.002),0,0),new Vector3((float)(box.X2-target.X1+.002),0,0),new Vector3(0,(float)(box.Y2-target.Y1+.002),0),new Vector3(0,0,(float)(box.Z1-target.Z2-.002)),new Vector3(0,0,(float)(box.Z2-target.Z1+.002))};
     shift=options.OrderBy(x=>x.LengthSquared()).First();
    }
    Push(e,shift);
    if(!g.NoImpact&&g.Potence>=6&&api.World.ElapsedMilliseconds>=e.Attributes.GetLong("swImpactUntil")){
     e.Attributes.SetLong("swImpactUntil",api.World.ElapsedMilliseconds+500);
     e.ReceiveDamage(new DamageSource{Source=EnumDamageSource.Block,Type=EnumDamageType.Crushing,SourceBlock=m.Entity.Block,SourcePos=center,KnockbackStrength=0},Math.Max(0,m.Entity.Block.Resistance)+g.Potence*.5f);
    }
   }
  }
 }
 private bool CanPush(Group g,Entity e){
  if(canPush!=null)return canPush(g.Owner,e);
  var owner=api.World.PlayerByUid(g.Owner);if(owner==null)return false;
  return e is EntityPlayer?(e.EntityId==owner.Entity.EntityId||owner.HasPrivilege("attackplayers")&&api.World.Config.GetBool("allowPvP",true)):owner.HasPrivilege("attackcreatures");
 }
 private void Push(Entity e,Vector3 shift){
  if(shift.LengthSquared()<1e-10)return;
  var old=e.Pos.Motion.Clone();var next=e.Pos.XYZ;
  e.Pos.Motion.Set(shift.X,shift.Y,shift.Z);
  // Native terrain clipping is applied to carried/pushed actors, including in mid-air.
  collisions.ApplyTerrainCollision(e,e.Pos,1,ref next,0,1);e.Pos.Motion.Set(old);
  e.Pos.SetPos(next);e.IsTeleport=e is EntityPlayer;
 }
 private static void Save(Group g,Member m){
  var a=m.Entity.Attributes;a.SetInt("swGravityTicks",g.GravityTicks);a.SetBool("swGravityBlock",g.Gravity);a.SetBool("swGravityNoImpact",g.NoImpact);a.SetBool("swGravityRepel",g.Repel);Write(a,"swGravityCenter",g.Center);a.SetString("swGroup",g.Id);a.SetString("swOwner",g.Owner);a.SetInt("swPotence",g.Potence);a.SetInt("swTicks",g.Ticks);a.SetInt("swCount",g.Members.Count);Write(a,"swOffset",g.Offset);Write(a,"swVelocity",g.Velocity);Write(a,"swDriveDirection",g.DriveDirection);a.SetFloat("swMoveRemaining",g.Remaining);a.SetBool("swFixed",m.Fixed!=null);if(m.Fixed is Vector3 f)Write(a,"swFixedOffset",f);
 }
 private void Finish(Group g){
  var active=g.Members.Where(m=>m.Fixed==null).ToArray();
  var offset=new Vector3((float)Math.Round(g.Offset.X),(float)Math.Round(g.Offset.Y),(float)Math.Round(g.Offset.Z));
  bool placed=active.Length==0||Place(g,active,offset);
  if(!placed){g.Velocity=Vector3.Zero;g.Rest=0;return;}
  groups.Remove(g.Id);
  // Terrain-stopped members fall independently after the main structure settles.
  foreach(var m in g.Members.Where(m=>m.Fixed!=null).OrderBy(m=>m.Entity.initialPos.Y).ToArray()){
   var stop=m.Fixed!.Value;
   if(Place(g,new[]{m},new((float)Math.Round(stop.X),(float)Math.Round(stop.Y),(float)Math.Round(stop.Z))))continue;
   string id=Guid.NewGuid().ToString("N");var detached=new Group(id,g.Owner,g.Dimension,g.Potence){Offset=stop,Velocity=Vector3.Zero,Expected=1};m.Fixed=null;detached.Members.Add(m);groups[id]=detached;Save(detached,m);
  }
 }
 private bool Place(Group g,IReadOnlyList<Member> members,Vector3 offset){
  var targets=members.Select(m=>new BlockPos(m.Entity.initialPos.X+(int)offset.X,m.Entity.initialPos.Y+(int)offset.Y,m.Entity.initialPos.Z+(int)offset.Z,g.Dimension)).ToArray();
  for(int i=0;i<targets.Length;i++){
   var p=targets[i];if(!Editable(g.Owner,p))return false;
   var block=api.World.BlockAccessor.GetBlock(p);if(block.Id!=0&&!block.IsLiquid())return false;
   var box=new MoveBox(p.X,p.Y,p.Z,p.X+1,p.Y+1,p.Z+1);
   if(api.World.GetEntitiesAround(new Vec3d(p.X+.5,p.Y+.5,p.Z+.5),2,3).Any(e=>e is EntityAgent&&e.Alive&&e.Pos.Dimension==g.Dimension&&box.Intersects(Box(e))))return false;
  }
  // Settlement requires terrain support. A member stopped against a wall while
  // airborne must keep falling, rather than becoming a levitating world block.
  bool supported=false;
  foreach(var p in targets){var below=new Vec3d(p.X+.5,p.InternalY-.02,p.Z+.5);if(collisions.IsColliding(api.World.BlockAccessor,UnitBox,below,false)){supported=true;break;}}
  if(!supported)return false;
  // Place every member before notifying neighbors or restoring block-entity contents.
  for(int i=0;i<targets.Length;i++)api.World.BlockAccessor.SetBlock(members[i].Entity.Block.Id,targets[i]);
  for(int i=0;i<targets.Length;i++){
   var m=members[i];var data=m.Entity.blockEntityAttributes;var p=targets[i];
   if(data!=null){data.SetInt("posx",p.X);data.SetInt("posy",p.Y);data.SetInt("posz",p.Z);api.World.BlockAccessor.GetBlockEntity(p)?.FromTreeAttributes(data,api.World);}
   api.World.BlockAccessor.MarkBlockDirty(p);m.Entity.Die(EnumDespawnReason.Removed);
  }
  foreach(var p in targets)api.World.BlockAccessor.TriggerNeighbourBlockUpdate(p);
  return true;
 }
}
