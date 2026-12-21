using System.Text;
using System.Text.Json;
using Vintagestory.API.Common;
using SyntacticWizardry.Core;
namespace SyntacticWizardry.Game;
public sealed class MagicSchema:Item {
 const string RequirementsKey="syntacticwizardrymaterials";
 internal static void StoreRequirements(ItemStack stack,Spell spell){
  stack.Attributes.SetString(RequirementsKey,JsonSerializer.Serialize(SpellMaterials.Calculate(WizardryMod.Registry,spell)));
 }
 public override string GetHeldItemName(ItemStack stack){
  try{return base.GetHeldItemName(stack)+": "+WizardryMod.Engine.Decode(stack.Attributes.GetString("syntacticwizardryspell","")).Name;}
  catch(Exception e) when(e is FormatException or JsonException){return base.GetHeldItemName(stack);}
 }
 public override void GetHeldItemInfo(ItemSlot slot,StringBuilder dsc,IWorldAccessor world,bool withDebugInfo){
  base.GetHeldItemInfo(slot,dsc,world,withDebugInfo);
  if(slot.Itemstack is not ItemStack stack)return;
  try{
   var spell=WizardryMod.Engine.Decode(stack.Attributes.GetString("syntacticwizardryspell",""));
   var saved=stack.Attributes.GetString(RequirementsKey,"");
   var materials=string.IsNullOrEmpty(saved)?SpellMaterials.Calculate(WizardryMod.Registry,spell):JsonSerializer.Deserialize<MaterialRequirement[]>(saved);
   dsc.AppendLine("Spell: "+spell.Name);
   dsc.AppendLine("Required materials:");
   foreach(var m in (materials??Array.Empty<MaterialRequirement>()).Select(SpellMaterials.Normalize))dsc.AppendLine($"{m.Quantity} × {m.Name}");
  }catch(Exception e) when(e is FormatException or JsonException){dsc.AppendLine("No valid spell data.");}
 }
}
