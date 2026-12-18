using SyntacticWizardry.Core;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Datastructures;
namespace SyntacticWizardry.Game;
internal sealed class DigRuntime(ICoreAPI api,System.Func<IPlayer?,BlockPos,bool>? canEdit=null) {
 internal int Apply(IPlayer? player,int dimension,IReadOnlySet<Voxel> voxels,int potence,DigMode mode){
  if(api.Side!=EnumAppSide.Server||player==null&&canEdit==null||potence<1||potence>10||mode is not (DigMode.Standard or DigMode.Feather))return 0;
  int count=0;
  // Stable order makes repeated fields predictable; recheck every block at execution time.
  foreach(var v in voxels.OrderBy(v=>v.Y).ThenBy(v=>v.X).ThenBy(v=>v.Z)){
   var p=new BlockPos(v.X,v.Y,v.Z,dimension);var access=api.World.BlockAccessor;
   if(!access.IsValidPos(p)||access.GetChunkAtBlockPos(p)==null)continue;
   var b=access.GetBlock(p);if(!Eligible(b,p,potence))continue;
   if(!(canEdit?.Invoke(player,p)??(player!=null&&api.World.Claims.TestAccess(player,p,EnumBlockAccessFlags.BuildOrBreak)==EnumWorldAccessResponse.Granted)))continue;
   if(mode==DigMode.Standard){
    // Native break hooks retain ordinary drops, block-entity cleanup and neighbor behavior.
    // Creative casts still receive the same mining drops as Survival casts.
    bool creative=player?.WorldData.CurrentGameMode==EnumGameMode.Creative;
    var drops=creative?b.GetDrops(api.World,p,player):null;
    access.BreakBlock(p,player);
    if(access.GetBlock(p).Id==b.Id)continue;
    if(drops!=null)foreach(var stack in drops)if(stack?.StackSize>0)api.World.SpawnItemEntity(stack.Clone(),p.ToVec3d().Add(.5,.5,.5));
   }else{
    // Bypass mining-drop generation entirely: exactly one item of this block variant.
    bool reinforced=false;
    foreach(var behavior in b.BlockBehaviors){
     bool nativeReinforcement=false;for(Type? type=behavior.GetType();type!=null;type=type.BaseType)if(type.Name=="BlockBehaviorReinforcable"){nativeReinforcement=true;break;}
     if(!nativeReinforcement)continue;
     // Native reinforcement consumes strength and may veto a mining attempt.
     EnumHandling handling=EnumHandling.PassThrough;behavior.OnBlockBroken(api.World,p,player,1,ref handling);
     if(handling is EnumHandling.PreventDefault or EnumHandling.PreventSubsequent){reinforced=true;break;}
    }
    if(reinforced)continue;
    var intact=new ItemStack(b);
    // Keep common block subtypes without packing an inventory that is about to spill.
    var picked=b.OnPickBlock(api.World,p);
    if(picked?.Class==EnumItemClass.Block)foreach(string key in new[]{"type","wood","rock"})if(picked.Attributes[key] is StringAttribute value)intact.Attributes[key]=value.Clone();
    access.GetBlockEntity(p)?.OnBlockBroken(player);
    b.SpawnBlockBrokenParticles(p);
    access.SetBlock(0,p);access.MarkBlockDirty(p);
    api.World.SpawnItemEntity(intact,p.ToVec3d().Add(.5,.5,.5));
    access.TriggerNeighbourBlockUpdate(p);
   }
   count++;
  }
  return count;
 }
 internal bool Eligible(Block b,BlockPos p,int potence){
  if(b.Id==0||b.IsLiquid()||b.BlockMaterial is EnumBlockMaterial.Air or EnumBlockMaterial.Mantle or EnumBlockMaterial.Meta or EnumBlockMaterial.Water or EnumBlockMaterial.Lava||b.GetResistance(api.World.BlockAccessor,p)<0)return false;
  var material=b.BlockMaterial switch{EnumBlockMaterial.Wood=>DigMaterial.Wood,EnumBlockMaterial.Stone or EnumBlockMaterial.Ore or EnumBlockMaterial.Brick=>DigMaterial.Rock,_=>DigMaterial.Other};
  return DigRules.CanBreak(potence,b.GetRequiredMiningTier(api.World,p),material);
 }
}
