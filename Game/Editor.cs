using SyntacticWizardry.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
namespace SyntacticWizardry.Game;
internal sealed class Editor:GuiDialog {
 private Spell spell;private State state;private readonly Action<Request> send;private int selected;private string name;private bool rebuilding;
 private readonly Dictionary<int,ElementBounds> slots=new();
 private readonly Dictionary<string,ElementBounds> palette=new();
 private string? dragged;private int source=-1,drop=-1,startX,startY;private bool moving;
 private GuiComposer? ghost;
 public override string ToggleKeyCombinationCode=>null!;
 public override bool UnregisterOnClose=>true;
 internal bool IsScribing=>state.Scribe;
 public Editor(ICoreClientAPI api,State s,Action<Request> send):base(api){state=s;this.send=send;try{spell=WizardryMod.Engine.Decode(s.SpellJson);}catch{spell=new Spell{Name="Untitled"};}name=spell.Name;Build();}
 private static ElementBounds B(double x,double y,double w,double h)=>ElementBounds.Fixed(x,y,w,h);
 private static string Title(string id)=>id=="temporary_block"?"Temp. Block":id=="storage"?"Storage":char.ToUpperInvariant(id[0])+id.Substring(1);
 private Cell? Current=>spell.Cells.FirstOrDefault(c=>c.Row*5+c.Column==selected);
 private int SlotAt(int x,int y)=>slots.FirstOrDefault(p=>p.Value.PointInside(x,y),new KeyValuePair<int,ElementBounds>(-1,null!)).Key;
 private bool Select(int i){selected=i;Build();return true;}
 private void CancelDrag(){dragged=null;source=drop=-1;moving=false;ghost?.Dispose();ghost=null;}
 public override void OnMouseDown(MouseEvent args){
  if(args.Button==EnumMouseButton.Left){
   var entry=palette.FirstOrDefault(p=>p.Value.PointInside(args.X,args.Y));
   int slot=SlotAt(args.X,args.Y);
   var cell=spell.Cells.FirstOrDefault(c=>c.Row*5+c.Column==slot);
   if(entry.Key!=null||cell!=null){dragged=entry.Key??cell!.Id;source=entry.Key!=null?-1:slot;startX=args.X;startY=args.Y;args.Handled=true;return;}
  }
  base.OnMouseDown(args);
 }
 public override void OnMouseMove(MouseEvent args){
  if(dragged==null){base.OnMouseMove(args);return;}
  if(!moving&&Math.Abs(args.X-startX)+Math.Abs(args.Y-startY)>6){
   moving=true;
   // A compact preview must not use the shaded dialog background: its title-bar
   // offset and native blur region can extend beyond this small drawing surface.
   var icon=ComponentIcons.Has(dragged);
   var size=icon?48:145;
   ghost=capi.Gui.CreateCompo("sw-drag",B(0,0,size,48)).AddDialogBG(B(0,0,size,48),false);
   if(icon)ComponentIcons.Add(ghost,dragged,B(5,5,38,38));
   else ghost.AddStaticText(ComponentIcons.Name(dragged),CairoFont.WhiteSmallText(),B(8,10,130,26));
   ghost.Compose();
  }
  int next=SlotAt(args.X,args.Y);if(moving&&next!=drop){drop=next;Build();}args.Handled=true;
 }
 public override void OnMouseUp(MouseEvent args){
  if(dragged==null||args.Button!=EnumMouseButton.Left){base.OnMouseUp(args);return;}
  int target=SlotAt(args.X,args.Y);
  if(moving&&target>=0&&target!=source){
   var existing=spell.Cells.FirstOrDefault(c=>c.Row*5+c.Column==target);
   if(source>=0){
    var cell=spell.Cells.First(c=>c.Row*5+c.Column==source);
    if(existing!=null){existing.Row=source/5;existing.Column=source%5;}
    cell.Row=target/5;cell.Column=target%5;
   }else{
    if(existing!=null)spell.Cells.Remove(existing);
    spell.Cells.Add(new Cell{Row=target/5,Column=target%5,Id=dragged});
   }
   selected=target;
  }else if(!moving&&source>=0)selected=source;
  CancelDrag();Build();args.Handled=true;
 }
 public override void OnRenderGUI(float dt){
  base.OnRenderGUI(dt);
  if(ghost!=null){ghost.Bounds.fixedX=capi.Input.MouseX/RuntimeEnv.GUIScale+14;ghost.Bounds.fixedY=capi.Input.MouseY/RuntimeEnv.GUIScale+14;ghost.Bounds.CalcWorldBounds();ghost.Render(dt);}
 }
 public override void OnGuiClosed(){CancelDrag();base.OnGuiClosed();}
 public override void Dispose(){CancelDrag();base.Dispose();}
 private void Build(){
  if(rebuilding)return;rebuilding=true;
  try{
   SingleComposer?.Dispose();slots.Clear();palette.Clear();
   var tips=new List<(string Text,ElementBounds Bounds)>();
   var font=CairoFont.WhiteSmallText();var bounds=ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
   var c=capi.Gui.CreateCompo("sw-editor",bounds).AddShadedDialogBG(B(0,0,1000,680)).AddDialogTitleBar("Syntactic Wizardry — Spell Creation",()=>TryClose());
   c.AddStaticText("Spell name",font,B(22,45,105,25)).AddTextInput(B(130,42,455,30),v=>name=v,null,"name");
   c.AddInset(B(606,88,2,480),1).AddInset(B(20,580,960,2),1);
   c.AddStaticText("SPELL GRID",font,B(22,90,560,26)).AddStaticText("Drag components here. Click a cell to edit its settings.",font,B(22,120,565,28));
   for(int i=0;i<25;i++){
    int n=i;var cell=spell.Cells.FirstOrDefault(x=>x.Row*5+x.Column==n);
    var b=B(22+(i%5)*115,162+(i/5)*65,107,55);slots[n]=b;
    bool icon=cell!=null&&ComponentIcons.Has(cell.Id);
    c.AddSmallButton(icon?"":cell==null?"Empty":ComponentIcons.Name(cell.Id),()=>Select(n),b);
    if(icon)ComponentIcons.Add(c,cell!.Id,B(b.fixedX+34,b.fixedY+8,39,39));
    if(cell!=null)tips.Add((ComponentIcons.Name(cell.Id),B(b.fixedX,b.fixedY,b.fixedWidth,b.fixedHeight)));
    if(n==selected||(moving&&drop==n))ComponentIcons.Highlight(c,B(b.fixedX,b.fixedY,b.fixedWidth,b.fixedHeight),moving&&drop==n);
   }
   c.AddStaticText("COMPONENTS",font,B(630,90,340,26)).AddStaticText("Drag a component onto a grid cell.",font,B(630,120,350,28));
   int k=0;foreach(var definition in WizardryMod.Registry.All.Where(d=>!state.Scribe||Research.Rank(capi.World.Player.Entity.WatchedAttributes,d.Id)>0)){
    var id=definition.Id;int index=k++;var b=B(630+(index%7)*49,162+(index/7)*49,45,45);palette[id]=b;
    bool icon=ComponentIcons.Has(id);
    c.AddSmallButton(icon?"":Title(id),()=>true,b);
    if(icon)ComponentIcons.Add(c,id,B(b.fixedX+5,b.fixedY+5,35,35));
    tips.Add((ComponentIcons.Name(id)+(definition.Kind==ComponentKind.Modifier?" (Modifier)":""),B(b.fixedX,b.fixedY,b.fixedWidth,b.fixedHeight)));
   }
   c.AddInset(B(630,393,340,2),1);
   var current=Current;
   c.AddStaticText(current==null?$"CELL {selected/5+1}, {selected%5+1} — Empty":$"CELL {selected/5+1}, {selected%5+1} — {(current.Id=="temporary_block"?"Temporary Block":Title(current.Id))}",font,B(630,405,340,28));
   if(current!=null&&WizardryMod.Registry.TryGet(current.Id,out var def)){
    int y=def is TemporaryBlockDefinition?434:440;foreach(var prop in def.Properties){if(def is TemporaryBlockDefinition temp&&!temp.Visible(current,prop.Id))continue;var p=prop;int val=def.Value(current,p.Id);string label=p.Options!=null?p.Options[val-p.Minimum]:val.ToString();
     string caption=p.Id switch{"target_type"=>"Target selection","impact_direction"=>"Impact direction","sphere_mode"=>"Mode","damage_kind"=>"Damage kind","move_mode"=>"Direction","gravity_mode"=>"Mode","dig_mode"=>"Drops","block_interaction"=>"Block interaction","duration"=>"Duration (seconds)","siphon_resource"=>"Resource","siphon_mode"=>"Transfer","teleport_mode"=>"Mode","protection_kind"=>"Protection",_=>Title(p.Id)};
     c.AddStaticText(caption+": "+label,font,B(630,y,245,27));
     c.AddSmallButton("−",()=>{current.Settings[p.Id]=Math.Max(p.Minimum,def.Value(current,p.Id)-1);Build();return true;},B(885,y,35,27));
     c.AddSmallButton("+",()=>{current.Settings[p.Id]=Math.Min(p.Maximum,def.Value(current,p.Id)+1);Build();return true;},B(930,y,35,27));y+=def is TemporaryBlockDefinition?28:42;
    }
   }else c.AddStaticText("Drop a component into this cell to begin.",font,B(630,440,340,55));
   if(current?.Id=="flight"){
    int p=WizardryMod.Registry["flight"].Value(current,"potence");string hint=p<=3?"Reduces fall damage":p==4?"Slow falling":p<=7?"Jump while falling to glide; Sneak to stop":"Free flight";
    c.AddStaticText(hint,font,B(630,525,340,43));
   }
   if(current?.Id=="dig"){
    int p=WizardryMod.Registry["dig"].Value(current,"potence");string hint=p==1?"Untiered blocks (dirt, sand, gravel)":p==2?"Wood and untiered blocks":$"Rock and ores through tier {p-2}";
    c.AddStaticText(hint,font,B(630,535,340,35));
   }
   if(current?.Id=="missile")c.AddStaticText("Delivery: 16-block projectile; effects begin on impact.",font,B(630,492,340,65));
   if(current?.Id=="chain")c.AddStaticText("Chain: Missile that jumps to the nearest creature within 5 m; Potence costs extra targets.",font,B(630,492,340,65));
   if(current?.Id=="touch")c.AddStaticText("Delivery: touch a block or creature within 2 metres.",font,B(630,492,340,65));
   if(current?.Id=="rune")c.AddStaticText("Rune: target a block top within 30 m; casts the spell below when a creature steps on it.",font,B(630,492,340,65));
   if(current?.Id is "duration" or "channel")c.AddStaticText("Modifier: place right of a Shape or Effect in the same row.",font,B(630,492,340,65));
   if(current?.Id=="storage")c.AddStaticText("Dimensional Storage: "+SupportRules.StorageCapacity(WizardryMod.Registry["storage"].Value(current,"potence"))+" slots",font,B(630,492,340,50));
   c.AddSmallButton("Clear selected cell",()=>{spell.Cells.RemoveAll(x=>x.Row*5+x.Column==selected);Build();return true;},B(22,501,220,32));
   c.AddStaticText(WizardryMod.Engine.Validate(spell)??$"Spell cost: {Research.Cost(capi.World.Player.Entity.WatchedAttributes,spell):0.##} Mana",font,B(22,595,700,30));
   c.AddStaticText($"Mana: {state.Mana:0.##}/{state.MaxMana:0.##}",font,B(760,595,215,30));
   c.AddSmallButton(state.Scribe?"Scribe Spell":"Save to wand",Save,B(22,636,160,32));c.AddSmallButton("Reset",()=>{CancelDrag();spell=new Spell{Name="Untitled"};name=spell.Name;Build();return true;},B(200,636,110,32));c.AddSmallButton("Close",()=>{TryClose();return true;},B(865,636,110,32));
   foreach(var tip in tips)c.AddAutoSizeHoverText(tip.Text,font,250,tip.Bounds);
   SingleComposer=c.Compose();SingleComposer.GetTextInput("name").SetValue(name);
  }finally{rebuilding=false;}
 }
 private bool Save(){spell.Name=name.Trim();if(WizardryMod.Engine.Validate(spell)!=null){Build();return true;}send(new Request{Action=state.Scribe?"scribe":"save",SpellJson=Engine.Encode(spell),Revision=state.Revision});return true;}
 public void Update(State s){state=s;if(s.Message=="Written spell saved to wand."||s.Message=="Spell scribed."){TryClose();return;}Build();}
}

