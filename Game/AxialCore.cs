using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Client;
namespace SyntacticWizardry.Game;
public sealed class AxialCore : BlockEntity {
 public override void Initialize(ICoreAPI api) {
  base.Initialize(api);
  if(api is not ICoreClientAPI capi)return;
  var anim=GetBehavior<Vintagestory.GameContent.BEBehaviorAnimatable>()?.animUtil;
  if(anim!=null){
   anim.InitializeAnimator("axialcore",null,null,new Vec3f(0,0,0));
   anim.StartAnimation(new AnimationMetaData{Animation="xidle",Code="xidle",AnimationSpeed=1});
  }
 }
}

public sealed class BlockAxialCore : Block {
 private AxialResearchDialog? dialog;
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
