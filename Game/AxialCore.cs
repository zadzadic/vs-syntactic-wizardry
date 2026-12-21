using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Client;
namespace SyntacticWizardry.Game;
public sealed class AxialCore : BlockEntity {
 public override void Initialize(ICoreAPI api) {
  base.Initialize(api);
  if(api is not ICoreClientAPI capi)return;
  capi.ModLoader.GetModSystem<DimensionalAnchorSystem>().TrackAxialCore(Pos);
  var anim=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>()?.animUtil;
  if(anim!=null){
   anim.InitializeAnimator(Block.Code.ToString(),null,null,new Vec3f(0,0,0));
   anim.StartAnimation(new AnimationMetaData{Animation="xidle",Code="xidle",AnimationSpeed=1});
  }
 }
 private void UntrackTendril() {
  if(Api is ICoreClientAPI capi) capi.ModLoader.GetModSystem<DimensionalAnchorSystem>().UntrackAxialCore(Pos);
 }
 public override void OnBlockRemoved() { UntrackTendril(); base.OnBlockRemoved(); }
 public override void OnBlockUnloaded() { UntrackTendril(); base.OnBlockUnloaded(); }
}

public sealed class BlockAxialCore : Block {
 private AxialResearchDialog? dialog;
 public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode) {
  // The original model's front plane faces north; choose the cardinal side
  // nearest to the player. Keep original ID for north-facing and old saves.
  var pos=byPlayer.Entity.Pos;
  double dx=pos.X-(blockSel.Position.X+0.5), dz=pos.Z-(blockSel.Position.Z+0.5);
  string facing=System.Math.Abs(dx)>System.Math.Abs(dz) ? (dx>0?"east":"west") : (dz>0?"south":"north");
  string path=facing=="north" ? "axialcore" : "axialcore-"+facing;
  if(world.GetBlock(new AssetLocation(Code.Domain,path)) is not BlockAxialCore target) {
   failureCode="notplaceable"; return false;
  }
  bool placed=target.PlaceVariant(world,byPlayer,itemstack,blockSel,ref failureCode);
  if(placed&&byPlayer is Vintagestory.API.Server.IServerPlayer player&&world.Side==EnumAppSide.Server)world.Api.ModLoader.GetModSystem<WizardryMod>().UnlockMana(player);
  return placed;
 }
 private bool PlaceVariant(IWorldAccessor world,IPlayer byPlayer,ItemStack itemstack,BlockSelection blockSel,ref string failureCode)
  => base.TryPlaceBlock(world,byPlayer,itemstack,blockSel,ref failureCode);
 public override ItemStack OnPickBlock(IWorldAccessor world,BlockPos pos) {
  var item=world.GetBlock(new AssetLocation(Code.Domain,"axialcore"));
  return item==null ? base.OnPickBlock(world,pos) : new ItemStack(item);
 }

 public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel) {
  if(world.Api is ICoreClientAPI capi && byPlayer.PlayerUID == capi.World.Player.PlayerUID) {
   if(dialog?.IsOpened() == true) return true;
   dialog = new AxialResearchDialog(capi);
   dialog.TryOpen();
  }
  return true;
 }
}
internal sealed class AxialResearchDialog : GuiDialog {
 public override string ToggleKeyCombinationCode => null!;
 public override bool UnregisterOnClose => true;
 internal AxialResearchDialog(ICoreClientAPI api):base(api) {
  var bounds=ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
  SingleComposer=api.Gui.CreateCompo("sw-axial-research",bounds)
   .AddShadedDialogBG(ElementBounds.Fixed(0,0,640,390))
   .AddDialogTitleBar("Axial Core — Research",()=>TryClose())
   .AddStaticText("Available research",CairoFont.WhiteSmallText(),ElementBounds.Fixed(20,48,240,30))
   .AddStaticText("No research available.",CairoFont.WhiteSmallText(),ElementBounds.Fixed(20,90,240,30))
   .AddStaticText("Research details",CairoFont.WhiteSmallText(),ElementBounds.Fixed(280,48,340,30))
   .AddStaticText("Select a research entry to view its details.",CairoFont.WhiteSmallText(),ElementBounds.Fixed(280,90,340,60))
   .Compose();
 }
}
