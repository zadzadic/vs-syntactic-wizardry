using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
namespace SyntacticWizardry.Game;
public sealed class BlockDesk : Block {
 string Wood => Variant["wood"];
 string Part => Code.Path.Split('-')[1];
 string Facing => Code.Path.Split('-')[2];
 Block? Find(IWorldAccessor world,string part,string facing) => world.GetBlock(new AssetLocation(Code.Domain,$"desk-{part}-{facing}-{Wood}"));
 static BlockFacing Right(string facing) => facing switch {"north"=>BlockFacing.EAST,"east"=>BlockFacing.SOUTH,"south"=>BlockFacing.WEST,_=>BlockFacing.NORTH};
 public override bool TryPlaceBlock(IWorldAccessor world,IPlayer byPlayer,ItemStack itemstack,BlockSelection blockSel,ref string failureCode) {
  string facing=SuggestedHVOrientation(byPlayer,blockSel)[0].Opposite.Code;
  var second=new BlockSelection {Position=blockSel.Position.AddCopy(Right(facing)),Face=BlockFacing.UP};
  if(!world.Claims.TryAccess(byPlayer,blockSel.Position,EnumBlockAccessFlags.BuildOrBreak)||!world.Claims.TryAccess(byPlayer,second.Position,EnumBlockAccessFlags.BuildOrBreak))return false;
  if(!CanPlaceBlock(world,byPlayer,blockSel,ref failureCode)||!CanPlaceBlock(world,byPlayer,second,ref failureCode))return false;
  var left=Find(world,"left",facing);var right=Find(world,"right",facing);
  if(left==null||right==null)return false;
  left.DoPlaceBlock(world,byPlayer,blockSel,itemstack);
  right.DoPlaceBlock(world,byPlayer,second,itemstack);
  return true;
 }
 public override void OnBlockRemoved(IWorldAccessor world,BlockPos pos){
  var otherPos=pos.AddCopy(Part=="left"?Right(Facing):Right(Facing).Opposite);
  var other=Find(world,Part=="left"?"right":"left",Facing);
  if(other!=null&&world.BlockAccessor.GetBlock(otherPos).BlockId==other.BlockId)world.BlockAccessor.SetBlock(0,otherPos);
  base.OnBlockRemoved(world,pos);
 }
 public override ItemStack OnPickBlock(IWorldAccessor world,BlockPos pos)=>new ItemStack(Find(world,"left","north")!);
 public override ItemStack[] GetDrops(IWorldAccessor world,BlockPos pos,IPlayer byPlayer,float dropQuantityMultiplier=1f)=>new[]{OnPickBlock(world,pos)};
}
