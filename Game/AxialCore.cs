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
   dialog = new AxialResearchDialog(capi,blockSel.Position);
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
 private readonly BlockPos corePosition;
 private readonly WizardryMod mod;
 private readonly Dictionary<string,ElementBounds> researchButtons=new();
 private string? pressedNode;
 private string feedback="";
 private int seenFeedback;
 internal AxialResearchDialog(ICoreClientAPI api,BlockPos pos):base(api){
  corePosition=pos.Copy();
  mod=api.ModLoader.GetModSystem<WizardryMod>();
  seenFeedback=mod.ResearchFeedbackVersion;
  Build();
 }
 private string? NodeAt(int x,int y)=>researchButtons.FirstOrDefault(b=>b.Value.PointInside(x,y)).Key;
 private bool ClickResearch(string id){
  feedback="Researching "+ComponentIcons.Name(id)+"...";
  tabChanged=true;
  mod.RequestResearch(id,corePosition);
  return true;
 }
 // Use the entire research tile, including the status caption, as a hit target.
 // Handle the click before native hover/icon overlays; the server decides eligibility.
 public override void OnMouseDown(MouseEvent args){
  if(args.Button==EnumMouseButton.Left){
   pressedNode=NodeAt(args.X,args.Y);
   if(pressedNode!=null){args.Handled=true;return;}
  }
  base.OnMouseDown(args);
 }
 public override void OnMouseUp(MouseEvent args){
  if(args.Button==EnumMouseButton.Left&&pressedNode!=null){
   string id=pressedNode;pressedNode=null;
   if(NodeAt(args.X,args.Y)==id)ClickResearch(id);
   args.Handled=true;return;
  }
  base.OnMouseUp(args);
 }
 private string Snapshot(){var a=capi.World.Player.Entity.WatchedAttributes;return $"{Research.Level(a)}/{Research.Lore(a)}/{Research.Insight(a)}:"+string.Join(",",Research.Nodes.Select(n=>n.Id+":"+Research.Rank(a,n.Id)));}
 public override void OnRenderGUI(float dt){
  if(seenFeedback!=mod.ResearchFeedbackVersion){
   seenFeedback=mod.ResearchFeedbackVersion;feedback=mod.ResearchFeedback;tabChanged=true;
  }
  if(tabChanged||snapshot!=Snapshot()){tabChanged=false;Build();}
  base.OnRenderGUI(dt);
 }
 private void Build(){
  snapshot=Snapshot();var a=capi.World.Player.Entity.WatchedAttributes;
  SingleComposer?.Dispose();researchButtons.Clear();
  var bounds=ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
  // Keep the 1300-unit target on large screens, and fit smaller GUI scales.
  double width=Math.Min(1300,Math.Max(600,capi.Render.FrameWidth/(double)Vintagestory.API.Config.RuntimeEnv.GUIScale-40));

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
  if(feedback.Length>0)c.AddStaticText(feedback,CairoFont.WhiteSmallText(),ElementBounds.Fixed(20,120,width-40,22));
  // A left-to-right tree: depth determines the column, and each parent
  // is centered between its first and last child. Ordering follows Research.Nodes.
  var nodes=Research.Nodes.Where(n=>n.Branch==activeTab).ToArray();
  var byId=nodes.ToDictionary(n=>n.Id,StringComparer.Ordinal);
  var children=nodes.ToLookup(n=>n.Parent,StringComparer.Ordinal);
  var layout=new Dictionary<string,(int Depth,double Row)>();
  int leaves=0;
  double Place(Research.Node node,int depth){
   var kids=children[node.Id].ToArray();
   double row;
   if(kids.Length==0)row=leaves++;
   else{
    var rows=kids.Select(child=>Place(child,depth+1)).ToArray();
    row=(rows[0]+rows[rows.Length-1])/2;
   }
   layout[node.Id]=(depth,row);
   return row;
  }
  foreach(var root in nodes.Where(n=>!byId.ContainsKey(n.Parent)))Place(root,0);
  int maxDepth=layout.Values.Max(v=>v.Depth);
  double cardWidth=Math.Min(150,(width-48-20*maxDepth)/(maxDepth+1));
  double columnStep=maxDepth==0?0:(width-48-cardWidth)/maxDepth;
  const double buttonHeight=40,lineWidth=5,iconSize=30;
  double leafStep=leaves<=1?0:Math.Min(84,440.0/(leaves-1));
  double centerY=382-(leaves-1)*leafStep/2;
  double X(string id)=>24+layout[id].Depth*columnStep;
  double Y(string id)=>centerY+layout[id].Row*leafStep;
  // GUI-native static insets make the lines part of the composed background.
  // This avoids new render-stage calls or changes to world/atlas textures.
  void HLine(double startX,double endX,double y){
   if(endX>startX)c.AddInset(ElementBounds.Fixed(startX,y-lineWidth/2,endX-startX,lineWidth),1,0.35f);
  }
  void VLine(double x,double startY,double endY){
   if(endY>startY)c.AddInset(ElementBounds.Fixed(x-lineWidth/2,startY,lineWidth,endY-startY),1,0.35f);
  }
  foreach(var parent in nodes){
   var kids=children[parent.Id].ToArray();
   if(kids.Length==0)continue;
   double parentRight=X(parent.Id)+cardWidth,parentY=Y(parent.Id);
   double joint=(parentRight+X(kids[0].Id))/2;
   HLine(parentRight,joint+lineWidth/2,parentY);
   VLine(joint,Math.Min(parentY,kids.Min(child=>Y(child.Id))),Math.Max(parentY,kids.Max(child=>Y(child.Id))));
   foreach(var child in kids)HLine(joint-lineWidth/2,X(child.Id),Y(child.Id));
  }
  foreach(var n in nodes){
   double x=X(n.Id), y=Y(n.Id)-buttonHeight/2;
   bool known=Research.Known(a,n),buy=Research.CanBuy(a,n);
   var parent=Research.Nodes.FirstOrDefault(p=>p.Id==n.Parent);
   int rank=Research.Rank(a,n.Id);
   string status=rank==8?"Lv 8 (-70%)":known?$"Lv {rank} (-{(rank-1)*10}%)":buy?"Unlock (1 Insight)":"Locked";
   string detail=known?(rank==8?"Mastered":"Upgrade: 1 Insight"):parent!=null?"Requires: "+parent.Name:"Unlock: 1 Insight";
   bool icon=ComponentIcons.Has(n.Id);
   string label=icon?"":n.Id=="block_interaction"?"Block Interact.":n.Name;
   c.AddSmallButton(label,()=>ClickResearch(n.Id),ElementBounds.Fixed(x,y,cardWidth,buttonHeight));
   if(icon)ComponentIcons.Add(c,n.Id,ElementBounds.Fixed(x+(cardWidth-iconSize)/2,y+(buttonHeight-iconSize)/2,iconSize,iconSize),!known&&!buy);
   string shortStatus=known?(cardWidth<100?$"Lv {rank}":status):buy?(cardWidth<130?"Unlock (1)":status):"Locked";
   c.AddStaticText(shortStatus,CairoFont.WhiteSmallText(),EnumTextOrientation.Center,ElementBounds.Fixed(x,y+buttonHeight+2,cardWidth,18));
   var tileBounds=ElementBounds.Fixed(x,y,cardWidth,buttonHeight+20);
   researchButtons[n.Id]=tileBounds;
   tips.Add((n.Name+" — "+status+"\n"+detail,tileBounds));
  }
  foreach(var tip in tips)c.AddAutoSizeHoverText(tip.Text,CairoFont.WhiteSmallText(),250,tip.Bounds);
  SingleComposer=c.Compose();
 }
}

