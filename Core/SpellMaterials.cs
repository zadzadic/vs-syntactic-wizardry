namespace SyntacticWizardry.Core;
public record MaterialRequirement(string Name,string[] Codes,int Quantity);
public static class SpellMaterials {
 private static readonly Dictionary<string,(string Name,string[] Codes)[]> Materials=new(){
  ["target"]=new[]{("Clear quartz",new[]{"game:clearquartz"})},
  ["touch"]=new[]{("Copper plate",new[]{"game:metalplate-copper"})},
  ["missile"]=new[]{("Copper arrowhead",new[]{"game:arrowhead-copper"})},
  ["chain"]=new[]{("Copper chain",new[]{"game:metalchain-copper"})},
  ["rune"]=new[]{("Charcoal",new[]{"game:charcoal"})},
  ["floating"]=new[]{("Feather",new[]{"game:feather"})},
  ["sphere"]=new[]{("Glass",new[]{"game:glass-plain"})},
  ["box"]=new[]{("Red brick (or any other fired brick)",new[]{"game:burnedbrick-red","game:burnedbrick-brown","game:burnedbrick-fire","game:burnedbrick-black","game:burnedbrick-cream","game:burnedbrick-gray","game:burnedbrick-orange","game:burnedbrick-tan","game:burnedbrick-clinker"})},
  ["circle"]=new[]{("Copper rod",new[]{"game:rod-copper"})},
  ["cone"]=new[]{("Tin bronze plate",new[]{"game:metalplate-tinbronze"})},
  ["triangle"]=new[]{("Flint",new[]{"game:flint"})},
  ["damage"]=new[]{("Obsidian stone",new[]{"game:stone-obsidian"})},
  ["restore"]=new[]{("Honey",new[]{"game:honeyportion"})},
  ["move"]=new[]{("Wooden axle",new[]{"game:woodenaxle-ns","game:woodenaxle-we","game:woodenaxle-ud"})},
  ["light"]=new[]{("Powdered sulfur",new[]{"game:powder-sulfur"})},
  ["siphon"]=new[]{("Resin",new[]{"game:resin"})},
  ["mark"]=new[]{("Rough lapis lazuli",new[]{"game:ore-lapislazuli"})},
  ["teleport"]=new[]{("Temporal gear",new[]{"game:gear-temporal"})},
  ["protection"]=new[]{("Tin bronze plate",new[]{"game:metalplate-tinbronze"})},
  ["flight"]=new[]{("Feather",new[]{"game:feather"}),("Temporal gear",new[]{"game:gear-temporal"})},
  ["storage"]=new[]{("Temporal gear",new[]{"game:gear-temporal"}),("Linen (Normal stitches)",new[]{"game:linen-normal-down","game:linen-normal-up","game:linen-normal-north","game:linen-normal-east","game:linen-normal-south","game:linen-normal-west"})},
  ["gravity"]=new[]{("Lead ingot",new[]{"game:ingot-lead"})},
  ["temporary_block"]=new[]{("Fire clay",new[]{"game:clay-fire"})},
  ["alter"]=new[]{("Silver plate",new[]{"game:metalplate-silver"})},
  ["duration"]=new[]{("Beeswax",new[]{"game:beeswax"})},
  ["channel"]=new[]{("Copper rod",new[]{"game:rod-copper"})},
  ["homing"]=new[]{("Nugget (Magnetite)",new[]{"game:nugget-magnetite"})}
 };
 // Normalize persisted requirements without changing their order or paid quantities.
 public static MaterialRequirement Normalize(MaterialRequirement requirement){
  var key=requirement.Name switch {
   "Clear quartz"=>"target",
   "Copper chain"=>"chain",
   "Glass"=>"sphere",
   "Clay brick" or "Red brick (or any other fired brick)"=>"box",
   "Obsidian" or "Obsidian stone"=>"damage",
   "Wooden axle"=>"move",
   "Sulfur" or "Powdered sulfur"=>"light",
   "Lapis lazuli" or "Rough lapis lazuli"=>"mark",
   "Linen" or "Linen (Normal stitches)"=>"storage",
   "Magnetite" or "Nugget (Magnetite)"=>"homing",
   _=>null
  };
  if(requirement.Name=="Bronze pickaxe (any alloy)")
   return requirement with {Name="Tin bronze pickaxe / Bismuth bronze pickaxe / Black bronze pickaxe",Codes=new[]{"game:pickaxe-tinbronze","game:pickaxe-bismuthbronze","game:pickaxe-blackbronze"}};
  if(key==null)return requirement;
  var material=Materials[key][key=="storage"?1:0];
  return requirement with {Name=material.Name,Codes=material.Codes};
 }
 public static MaterialRequirement[] Calculate(Registry registry,Spell spell){
  var result=new Dictionary<string,MaterialRequirement>(StringComparer.Ordinal);
  void Add(string name,string[] codes,int quantity=1){
   if(quantity<=0)return;
   if(result.TryGetValue(name,out var old))result[name]=old with{Quantity=old.Quantity+quantity};
   else result.Add(name,new(name,codes,quantity));
  }
  foreach(var cell in spell.Cells){
   var d=registry[cell.Id];
   int p=d.Properties.Any(x=>x.Id=="potence")?Math.Abs(d.Value(cell,"potence")):0;
   if(cell.Id=="dig"){
    if(p<=3)Add("Copper pickaxe",new[]{"game:pickaxe-copper"});
    else if(p<=6)Add("Tin bronze pickaxe / Bismuth bronze pickaxe / Black bronze pickaxe",new[]{"game:pickaxe-tinbronze","game:pickaxe-bismuthbronze","game:pickaxe-blackbronze"});
    else if(p<=9)Add("Iron pickaxe",new[]{"game:pickaxe-iron"});
    else Add("Steel pickaxe",new[]{"game:pickaxe-steel"});
    continue;
   }
   if(!Materials.TryGetValue(cell.Id,out var materials))throw new FormatException("No material definition for "+cell.Id);
   foreach(var m in materials)Add(m.Name,m.Codes);
   Add("Rusty gear",new[]{"game:gear-rusty"},p);
  }
  return result.Values.OrderBy(x=>x.Name,StringComparer.Ordinal).ToArray();
 }
}
