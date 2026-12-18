using SyntacticWizardry.Core;
using Vintagestory.API.Client;
namespace SyntacticWizardry.Game;
internal sealed class StorageDialog:GuiDialog {
 private readonly DimensionalInventory inventory;private readonly string owner;private readonly Action closed;private int page;
 public override string ToggleKeyCombinationCode=>null!;
 public override bool UnregisterOnClose=>true;
 internal StorageDialog(ICoreClientAPI api,DimensionalInventory inventory,string owner,Action closed):base(api){this.inventory=inventory;this.owner=owner;this.closed=closed;Build();}
 private static ElementBounds B(double x,double y,double w,double h)=>ElementBounds.Fixed(x,y,w,h);
 private void Build(){
  SingleComposer?.Dispose();int first=page*50,count=Math.Min(50,inventory.Capacity-first),rows=(count+9)/10;
  var grid=ElementStdBounds.SlotGrid(EnumDialogArea.None,20,85,10,rows);double width=Math.Max(540,grid.fixedWidth+40),height=grid.fixedHeight+155;
  var bounds=ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
  var c=capi.Gui.CreateCompo("sw-dimensional-storage",bounds).AddShadedDialogBG(B(0,0,width,height)).AddDialogTitleBar("Dimensional Storage",()=>TryClose());
  c.AddStaticText(owner+$" — {inventory.Capacity} slots",CairoFont.WhiteSmallText(),B(20,43,width-40,26));
  c.AddItemSlotGrid(inventory,packet=>capi.Network.SendPacketClient(packet),10,Enumerable.Range(first,count).ToArray(),grid,"storage-grid");
  int pages=SupportRules.StoragePages(inventory.Capacity);
  c.AddSmallButton("Previous",()=>{if(page>0){page--;Build();}return true;},B(20,height-50,110,30));
  c.AddStaticText($"Page {page+1} / {pages}",CairoFont.WhiteSmallText(),B(145,height-47,160,27));
  c.AddSmallButton("Next",()=>{if(page+1<pages){page++;Build();}return true;},B(width-130,height-50,110,30));SingleComposer=c.Compose();
 }
 public override void OnGuiOpened(){base.OnGuiOpened();var packet=capi.World.Player.InventoryManager.OpenInventory(inventory);if(packet!=null)capi.Network.SendPacketClient(packet);}
 public override void OnGuiClosed(){capi.World.Player.InventoryManager.CloseInventoryAndSync(inventory);closed();base.OnGuiClosed();}
}
