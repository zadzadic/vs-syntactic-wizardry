using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.API.Datastructures;
using System.Security.Cryptography;
using System.Text;
namespace SyntacticWizardry.Game;
internal static class BookLore {
 private static WizardryMod? mod;
 private const string PatchId="syntacticwizardry.booklore";
 internal static void Install(WizardryMod owner){
  mod=owner;
  var type=AccessTools.TypeByName("Vintagestory.GameContent.ItemBook");
  var method=type==null?null:AccessTools.Method(type,"OnHeldInteractStart");
  var harmony=new Harmony(PatchId);
  if(method!=null)harmony.Patch(method,postfix:new HarmonyMethod(typeof(BookLore),nameof(Read)));
  var random=AccessTools.TypeByName("Vintagestory.GameContent.ItemRandomLore");
  var randomMethod=random==null?null:AccessTools.DeclaredMethod(random,"OnHeldInteractStart");
  if(randomMethod!=null)harmony.Patch(randomMethod,postfix:new HarmonyMethod(typeof(BookLore),nameof(ReadRandom)));
 }
 internal static void Uninstall(WizardryMod owner){if(mod!=owner)return;new Harmony(PatchId).UnpatchAll(PatchId);mod=null;}
 public static void Read(ItemSlot __0,EntityAgent __1,bool __4,ref EnumHandHandling __5){if(__0.Itemstack?.Collectible.GetType().FullName=="Vintagestory.GameContent.ItemRandomLore")return;Award(__0,__1,__5,false);}
 public static void ReadRandom(ItemSlot __0,EntityAgent __1,ref EnumHandHandling __5){Award(__0,__1,__5,true);}
 private static void Award(ItemSlot slot,EntityAgent byEntity,EnumHandHandling handling,bool random){
  if(mod==null||byEntity.World.Side!=EnumAppSide.Server||byEntity is not EntityPlayer ep||ep.Player is not IServerPlayer p||(!random&&byEntity.Controls.ShiftKey)||handling!=EnumHandHandling.PreventDefault||slot.Itemstack is not ItemStack stack)return;
  var a=p.Entity.WatchedAttributes;if(!a.GetBool("syntacticwizardrymanaunlocked"))return;
  if(stack.Collectible.Attributes?["editable"].AsBool(false)==true&&byEntity.LeftHandItemSlot?.Itemstack?.Collectible.Attributes?["writingTool"].AsBool(false)==true&&!stack.Attributes.HasAttribute("signedby"))return;
  string content=stack.Attributes["textCodes"] is StringArrayAttribute codes?string.Join("\n",codes.value):stack.Attributes.GetString("text","");
  if(random&&!stack.Attributes.HasAttribute("discoveryCode"))return;
  if(string.IsNullOrWhiteSpace(content))return;
  string hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content.Replace("\r","").Trim())));
  const string key="syntacticwizardryreadbooks";
  var read=a.GetTreeAttribute(key);
  if(read==null){read=new TreeAttribute();a[key]=read;}
  if(read.HasAttribute(hash))return;
  read.SetBool(hash,true);a.MarkPathDirty(key);mod.GrantLore(p,100);
 }
}
