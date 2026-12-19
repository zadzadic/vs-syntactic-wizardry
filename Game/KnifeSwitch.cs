using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.API.Datastructures;
namespace SyntacticWizardry.Game;
public sealed class BlockKnifeSwitch : Block {
 public override bool OnBlockInteractStart(IWorldAccessor world,IPlayer byPlayer,BlockSelection blockSel) {
  if(world.Api.Side==EnumAppSide.Server && world.BlockAccessor.GetBlockEntity(blockSel.Position) is KnifeSwitch sw) sw.Toggle();
  return true;
 }
}
public sealed class KnifeSwitch : BlockEntity {
 bool opened;
 Vintagestory.GameContent.BEBehaviorAnimatable? behavior;
 public override void Initialize(ICoreAPI api) {
  base.Initialize(api);
  if(api is ICoreClientAPI) {
   behavior=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>();
   behavior?.animUtil?.InitializeAnimator(Block.Code.ToString(),null,null,new Vec3f(0,0,0));
   if(opened) Play();
  }
 }
 public void Toggle(){opened=!opened;MarkDirty(true);}
 void Play(){
  var anim=behavior?.animUtil;
  if(anim==null)return;
  anim.StopAnimation(opened?"close":"open");
  var code=opened?"open":"close";
  anim.StartAnimation(new AnimationMetaData{Animation=code,Code=code,AnimationSpeed=2});
 }
 public override void ToTreeAttributes(ITreeAttribute tree){base.ToTreeAttributes(tree);tree.SetBool("opened",opened);}
 public override void FromTreeAttributes(ITreeAttribute tree,IWorldAccessor world){base.FromTreeAttributes(tree,world);bool next=tree.GetBool("opened");if(next!=opened){opened=next;Play();}}
}
