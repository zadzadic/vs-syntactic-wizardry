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
  if(world.Api.Side==EnumAppSide.Server && byPlayer is Vintagestory.API.Server.IServerPlayer sp)world.Api.ModLoader.GetModSystem<WizardryMod>().OpenResearch(sp,blockSel.Position);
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
 private string snapshot="";
 private int activeTab;
 private bool tabChanged;
 internal AxialResearchDialog(ICoreClientAPI api):base(api){Build();}
 private string Snapshot(){var a=capi.World.Player.Entity.WatchedAttributes;return $"{Research.Level(a)}/{Research.Lore(a)}/{Research.Insight(a)}:"+string.Join(",",Research.Nodes.Select(n=>n.Id+":"+Research.Rank(a,n.Id)));}
 public override void OnRenderGUI(float dt){if(tabChanged||snapshot!=Snapshot()){tabChanged=false;Build();}base.OnRenderGUI(dt);}
 private void Build(){
  snapshot=Snapshot();var a=capi.World.Player.Entity.WatchedAttributes;
  SingleComposer?.Dispose();
  var bounds=ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
  // Keep the 1300-unit target on large screens, and fit smaller GUI scales.
  double width=Math.Min(1300,Math.Max(600,capi.Render.FrameWidth/(double)Vintagestory.API.Config.RuntimeEnv.GUIScale-40));
  int columns=width>=950?4:3;
  double gap=14,cardWidth=(width-40-(columns-1)*gap)/columns;
  var c=capi.Gui.CreateCompo("sw-axial-research",bounds)
   .AddShadedDialogBG(ElementBounds.Fixed(0,0,width,650))
   .AddDialogTitleBar("Axial Core — Research",()=>TryClose())
   .AddStaticText($"Magic Level: {Research.Level(a)}     Lore: {Research.Lore(a):0.##} / {Research.Needed(a)}     Insight: {Research.Insight(a)}",CairoFont.WhiteSmallText(),ElementBounds.Fixed(20,45,width-40,30));
  var tips=new List<(string Text,ElementBounds Bounds)>();
  string[] titles={"Shapes","Effects","Modifiers"};
  double tabWidth=(width-60)/3;
  for(int branch=0;branch<3;branch++){
   int tab=branch;
   string label=activeTab==branch?"[ "+titles[branch]+" ]":titles[branch];
   c.AddSmallButton(label,()=>{if(tab!=activeTab){activeTab=tab;tabChanged=true;}return true;},ElementBounds.Fixed(20+branch*(tabWidth+10),82,tabWidth,36));
  }
  int index=0;
  foreach(var n in Research.Nodes.Where(n=>n.Branch==activeTab)){
   double x=20+(index%columns)*(cardWidth+gap), y=138+(index/columns)*98;
   index++;
   bool known=Research.Known(a,n),buy=Research.CanBuy(a,n);
   var parent=Research.Nodes.FirstOrDefault(p=>p.Id==n.Parent);
   int rank=Research.Rank(a,n.Id);
   string status=rank==8?"Lv 8 (-70%)":known?$"Lv {rank} (-{(rank-1)*10}%)":buy?"Unlock (1 Insight)":"Locked";
   bool icon=ComponentIcons.Has(n.Id);
   c.AddSmallButton(icon?"":n.Name,()=>{if(buy)capi.ModLoader.GetModSystem<WizardryMod>().RequestResearch(n.Id);return true;},ElementBounds.Fixed(x,y,cardWidth,52));
   if(icon)ComponentIcons.Add(c,n.Id,ElementBounds.Fixed(x+(cardWidth-44)/2,y+4,44,44),!known&&!buy);
   tips.Add((n.Name+" — "+status,ElementBounds.Fixed(x,y,cardWidth,52)));
   c.AddStaticText(status,CairoFont.WhiteSmallText(),ElementBounds.Fixed(x+6,y+53,cardWidth-12,20));
   if(known)c.AddStaticText(rank==8?"Mastered":"Upgrade: 1 Insight",CairoFont.WhiteSmallText(),ElementBounds.Fixed(x+6,y+73,cardWidth-12,18));
   else if(parent!=null){
    if(ComponentIcons.Has(parent.Id)){
     c.AddStaticText("Requires:",CairoFont.WhiteSmallText(),ElementBounds.Fixed(x+6,y+73,80,18));
     ComponentIcons.Add(c,parent.Id,ElementBounds.Fixed(x+89,y+73,18,18));
     tips.Add(("Requires: "+parent.Name,ElementBounds.Fixed(x+6,y+73,104,18)));
    }else c.AddStaticText("Requires: "+parent.Name,CairoFont.WhiteSmallText(),ElementBounds.Fixed(x+6,y+73,cardWidth-12,18));
   }
  }
  foreach(var tip in tips)c.AddAutoSizeHoverText(tip.Text,CairoFont.WhiteSmallText(),250,tip.Bounds);
  SingleComposer=c.Compose();
 }
}

