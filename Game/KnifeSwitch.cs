using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.API.Datastructures;
namespace SyntacticWizardry.Game;

public sealed class BlockKnifeSwitch : Block {
 private Block? ItemBlock(IWorldAccessor world) => world.GetBlock(new AssetLocation(Code.Domain, "switch-" + Variant["rock"]));

 public override bool TryPlaceBlock(IWorldAccessor world,IPlayer byPlayer,ItemStack itemstack,BlockSelection blockSel,ref string failureCode) {
  string face=blockSel.Face.Code;
  string rock=Variant["rock"];
  string path=face=="up" ? "switch-"+rock : "switchmounted-"+face+"-"+rock;
  if(world.GetBlock(new AssetLocation(Code.Domain,path)) is not BlockKnifeSwitch target) {
   failureCode="notplaceable"; return false;
  }
  var supportPos=blockSel.Position.AddCopy(blockSel.Face.Opposite);
  var support=world.BlockAccessor.GetBlock(supportPos);
  if(!support.CanAttachBlockAt(world.BlockAccessor,target,supportPos,blockSel.Face)) {
   failureCode="requiresolidground"; return false;
  }
  return target.PlaceVariant(world,byPlayer,itemstack,blockSel,ref failureCode);
 }
 private bool PlaceVariant(IWorldAccessor world,IPlayer byPlayer,ItemStack itemstack,BlockSelection blockSel,ref string failureCode)
  => base.TryPlaceBlock(world,byPlayer,itemstack,blockSel,ref failureCode);

 public override ItemStack OnPickBlock(IWorldAccessor world,BlockPos pos) {
  var item=ItemBlock(world);
  return item==null ? base.OnPickBlock(world,pos) : new ItemStack(item);
 }

 public override bool OnBlockInteractStart(IWorldAccessor world,IPlayer byPlayer,BlockSelection blockSel) {
  if(world.Api.Side==EnumAppSide.Server && world.BlockAccessor.GetBlockEntity(blockSel.Position) is KnifeSwitch sw) sw.Toggle();
  return true;
 }
}
public sealed class KnifeSwitch : BlockEntity {
 bool opened;
 const int LastFrame=13;
 Vintagestory.GameContent.BEBehaviorAnimatable? behavior;
 public override void Initialize(ICoreAPI api) {
  base.Initialize(api);
  if(api is ICoreClientAPI) {
   behavior=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>();
   behavior?.animUtil?.InitializeAnimator(Block.Code.ToString(),null,null,new Vec3f(0,0,0));
   if(opened) Play(true);
  }
 }
 public void Toggle(){opened=!opened;MarkDirty(true);}
 void Play(bool loaded=false){
  var anim=behavior?.animUtil;
  if(anim==null)return;
  var previousCode=opened?"close":"open";
  var previous=anim.animator?.GetAnimationState(previousCode);
  // Reverse from the matching pose even when clicked midway through movement.
  float frame=loaded ? LastFrame : previous?.Active==true ? GameMath.Clamp(LastFrame-previous.CurrentFrame,0,LastFrame) : 0;
  anim.StopAnimation(previousCode);
  var code=opened?"open":"close";
  anim.StartAnimation(new AnimationMetaData{
   Animation=code,Code=code,AnimationSpeed=2,
   // A mechanical lever must not blend from its unanimated (closed) pose.
   EaseInSpeed=10000, EaseOutSpeed=10000,StartFrameOnce=frame
  });
 }
 public override void ToTreeAttributes(ITreeAttribute tree){base.ToTreeAttributes(tree);tree.SetBool("opened",opened);}
 public override void FromTreeAttributes(ITreeAttribute tree,IWorldAccessor world){base.FromTreeAttributes(tree,world);bool next=tree.GetBool("opened");if(next!=opened){opened=next;Play();}}
}
