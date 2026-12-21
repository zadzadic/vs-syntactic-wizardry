namespace SyntacticWizardry.Core;
public record MaterialRequirement(string Name,string[] Codes,int Quantity);
public static class SpellMaterials {
 private static readonly Dictionary<string,(string Name,string[] Codes)[]> Materials=new(){
  ["target"]=new[]{("Clear quartz",new[]{"game:clearquartz"})},
  ["touch"]=new[]{("Copper plate",new[]{"game:metalplate-copper"})},
  ["missile"]=new[]{("Copper arrowhead",new[]{"game:arrowhead-copper"})},
  ["chain"]=new[]{("Copper chain",new[]{"game:chain-copper","game:metalchain-copper"})},
  ["rune"]=new[]{("Charcoal",new[]{"game:charcoal"})},
  ["floating"]=new[]{("Feather",new[]{"game:feather"})},
  ["sphere"]=new[]{("Glass",new[]{"game:glass-plain","game:glass"})},
  ["box"]=new[]{("Clay brick",new[]{"game:claybrick-burned","game:claybrick-fired","game:claybrick"})},
  ["circle"]=new[]{("Copper rod",new[]{"game:rod-copper"})},
  ["cone"]=new[]{("Tin bronze plate",new[]{"game:metalplate-tinbronze"})},
  ["triangle"]=new[]{("Flint",new[]{"game:flint"})},
  ["damage"]=new[]{("Obsidian",new[]{"game:stone-obsidian"})},
  ["restore"]=new[]{("Honey",new[]{"game:honeyportion"})},
  ["move"]=new[]{("Wooden axle",new[]{"game:woodenaxle","game:woodenaxle-ns","game:woodenaxle-ew","game:woodenaxle-ud"})},
  ["light"]=new[]{("Powdered sulfur",new[]{"game:powdered-sulfur"})},
  ["siphon"]=new[]{("Resin",new[]{"game:resin"})},
  ["mark"]=new[]{("Lapis lazuli",new[]{"game:gem-lapislazuli","game:lapislazuli","game:ore-lapislazuli"})},
  ["teleport"]=new[]{("Temporal gear",new[]{"game:gear-temporal"})},
  ["protection"]=new[]{("Tin bronze plate",new[]{"game:metalplate-tinbronze"})},
  ["flight"]=new[]{("Feather",new[]{"game:feather"}),("Temporal gear",new[]{"game:gear-temporal"})},
  ["storage"]=new[]{("Temporal gear",new[]{"game:gear-temporal"}),("Linen",new[]{"game:linen-normal","game:linen"})},
  ["gravity"]=new[]{("Lead ingot",new[]{"game:ingot-lead"})},
  ["temporary_block"]=new[]{("Fire clay",new[]{"game:clay-fire"})},
  ["alter"]=new[]{("Silver plate",new[]{"game:metalplate-silver"})},
  ["duration"]=new[]{("Beeswax",new[]{"game:beeswax"})},
  ["channel"]=new[]{("Copper rod",new[]{"game:rod-copper"})},
  ["homing"]=new[]{("Magnetite",new[]{"game:ore-magnetite","game:nugget-magnetite"})}
 };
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
    else if(p<=6)Add("Bronze pickaxe (any alloy)",new[]{"game:pickaxe-tinbronze","game:pickaxe-bismuthbronze","game:pickaxe-blackbronze"});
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
