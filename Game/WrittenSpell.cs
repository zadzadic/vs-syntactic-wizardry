using Vintagestory.API.Common;
using System.Text;
using System.Text.Json;
namespace SyntacticWizardry.Game;
public sealed class WrittenSpell:WizardryWand {
 public override string GetHeldItemName(ItemStack stack){
  try{return WizardryMod.Engine.Decode(stack.Attributes.GetString("syntacticwizardryspell","")).Name;}
  catch(Exception e) when(e is FormatException or JsonException){return base.GetHeldItemName(stack);}
 }
 public override void GetHeldItemInfo(ItemSlot slot,StringBuilder dsc,IWorldAccessor world,bool withDebugInfo){
  base.GetHeldItemInfo(slot,dsc,world,withDebugInfo);
  dsc.AppendLine("Reusable spell. Right-click to cast.");
 }
}
