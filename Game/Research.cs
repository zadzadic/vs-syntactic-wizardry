using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
namespace SyntacticWizardry.Game;
internal static class Research {
 internal record Node(string Id,string Name,string Parent,int Branch);
 internal static readonly Node[] Nodes={
 new("touch","Touch","",0),new("floating","Floating","touch",0),new("target","Target","floating",0),new("missile","Missile","touch",0),new("sphere","Sphere","missile",0),new("box","Box","missile",0),new("cone","Cone","missile",0),new("circle","Circle","sphere",0),new("triangle","Triangle","cone",0),new("chain","Chain","missile",0),new("rune","Rune","touch",0),
 new("light","Light","",1),new("move","Move","light",1),new("gravity","Gravity","move",1),new("flight","Flight","move",1),new("storage","Dimensional Storage","flight",1),new("teleport","Teleportation","storage",1),new("temporary_block","Temporary Block","storage",1),new("mark","Mark","teleport",1),new("damage","Damage","light",1),new("dig","Dig","damage",1),new("protection","Protection","dig",1),new("alter","Alter","damage",1),new("restore","Restore","alter",1),new("siphon","Siphon","restore",1),
 new("block_interaction","Block Interaction","",2),new("duration","Duration","block_interaction",2),new("ricochet","Ricochet","duration",2),new("exclude_caster","Exclude Caster","duration",2),new("homing","Homing","duration",2),new("range","Range","block_interaction",2),new("channel","Channel","range",2),new("stream","Stream","range",2),new("piercing","Piercing","range",2),new("split","Split","piercing",2)};
 internal const string Prefix="syntacticwizardry";
 internal static int Level(ITreeAttribute a)=>a.GetInt(Prefix+"level");
 internal static float Lore(ITreeAttribute a)=>a.GetFloat(Prefix+"lore",a.GetInt(Prefix+"lore"));
 internal static int Insight(ITreeAttribute a)=>a.GetInt(Prefix+"insight");
 internal static int Needed(ITreeAttribute a)=>100*(Level(a)+1);
 internal static int Rank(ITreeAttribute a,string id){
  int initial=id=="touch"||id=="light"?1:0;
  if(a.GetBool(Prefix+"research"+id))initial=1;
  return Math.Clamp(a.GetInt(Prefix+"rank"+id,initial),0,8);
 }
 internal static bool Known(ITreeAttribute a,Node n)=>Rank(a,n.Id)>0;
 internal static bool CanBuy(ITreeAttribute a,Node n)=>Insight(a)>0&&Rank(a,n.Id)<8&&(Known(a,n)||n.Parent==""||Nodes.Any(p=>p.Id==n.Parent&&Known(a,p)));
 internal static float Cost(ITreeAttribute a,SyntacticWizardry.Core.Spell spell)=>spell.Cells.Sum(c=>(c.Id=="light"&&c.Settings.GetValueOrDefault("potence",1)==2?10f:1f)*(1f-0.1f*Math.Max(0,Rank(a,c.Id)-1)));
 internal static bool Allowed(ITreeAttribute a,SyntacticWizardry.Core.Spell spell)=>spell.Cells.All(c=>Rank(a,c.Id)>0);
}
