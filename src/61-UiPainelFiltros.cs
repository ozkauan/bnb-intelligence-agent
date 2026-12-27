using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Small window without title bar that closes when it loses the focus.
 public class Popover:Form {
  bool closing;
  public Popover(int width,int height){
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;BackColor=Theme.Panel;ForeColor=Theme.Text;Font=Theme.Ui(13);Size=new Size(Theme.S(width),Theme.S(height));KeyPreview=true;Padding=new Padding(1);
   Deactivate+=delegate{if(!closing&&OwnedForms.Length==0&&!Sticky)Close();};FormClosing+=delegate{closing=true;};
  }
  protected bool Sticky; // a menu or question opened from here must not close it
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.DrawRectangle(Theme.Pen(Theme.BorderStrong),0,0,Width-1,Height-1);}
  protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,k);}
  public void Place(Control near,Rectangle at){
   var p=near.PointToScreen(new Point(at.Right-Width,at.Bottom+Theme.S(4)));var s=Screen.FromControl(near).WorkingArea;Location=new Point(Math.Max(s.X+4,Math.Min(p.X,s.Right-Width-4)),Math.Max(s.Y+4,Math.Min(p.Y,s.Bottom-Height-4)));
  }
  // Asks for a short text. Null = cancelled.
  public static string Ask(IWin32Window owner,string title,string value){
   using(var f=new Dialog(title,360,132)){var box=new TextField(328);box.Text=value;box.Location=new Point(Theme.S(16),Theme.S(16));string result=null;Action ok=delegate{result=box.Text.Trim();f.DialogResult=DialogResult.OK;};
    var save=new ActionButton("Salvar",ok,Tone.Primary);save.Location=new Point(f.ClientSize.Width-save.Width-Theme.S(16),Theme.S(60));var cancel=new ActionButton("Cancelar",delegate{f.DialogResult=DialogResult.Cancel;});cancel.Location=new Point(save.Left-cancel.Width-Theme.S(8),save.Top);f.AcceptButton=save;f.CancelButton=cancel;
    f.Controls.Add(box);f.Controls.Add(cancel);f.Controls.Add(save);f.ClientSize=new Size(f.ClientSize.Width,save.Bottom+Theme.S(16));return f.ShowDialog(owner)==DialogResult.OK&&!string.IsNullOrEmpty(result)?result:null;}
  }
 }
 public class Dialog:Form {
  public Dialog(string title,int width,int height){Text=title;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(Theme.S(width),Theme.S(height));BackColor=Theme.Panel;ForeColor=Theme.Text;Font=Theme.Ui(13);StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=ShowInTaskbar=false;}
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Theme.DarkTitle(this);}
 }

 // Filters of one list, with presets. Changes only what is shown.
 public sealed class FilterPanel:Popover {
  readonly MainForm host;readonly ColumnPrefs target;readonly Action apply;readonly SectionTabs tabs;readonly Panel body;readonly Surface top;string group="Mercado";bool filling;
  sealed class Bar:Surface {public Action<Graphics,Bar> Draws;public void Pick(Rectangle box,Action click){Hit(box,"pick",click);}protected override void Render(Graphics g){Draws(g,this);}
   public void Button(Graphics g,int x,string icon,string id,Action click,string tip,bool enabled=true){var box=new Rectangle(x,Theme.S(8),Theme.S(26),Theme.S(26));if(enabled&&Hot(id))Draw.Box(g,box,Theme.Hover,null,4);Icons.Paint(g,icon,x+Theme.S(6),Theme.S(14),14,enabled?Theme.Text2:Theme.BorderStrong);if(enabled)Hit(box,id,click,tip);}
   public void Choice(Graphics g,Rectangle box,string text,bool on,string id,Action click){Draw.Box(g,box,on?Theme.Mix(Theme.Blue,Theme.Panel,.25):Hot(id)?Theme.Hover:Theme.BgAlt,on?Theme.Blue:Theme.Border,4);Draw.Text(g,text,Theme.Ui(12,on),box,on?Theme.Text:Theme.Text2,1);Hit(box,id,click);}
  }
  FilterPanel(MainForm owner,ColumnPrefs prefs,Action changed):base(400,468){
   host=owner;target=prefs;apply=changed;
   var bar=new Bar{Dock=DockStyle.Top,Height=Theme.S(42),BackColor=Theme.BgAlt};bar.Draws=Presets;top=bar;
   tabs=new SectionTabs("Mercado","Segurança","Inteligência","Estado"){BackColor=Theme.Panel};tabs.Badge=i=>{int n=CountIn(tabs.Items[i]);return n==0?null:n.ToString();};tabs.Picked=i=>{group=tabs.Items[i];Fill();};
   body=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Panel};var foot=new Bar{Dock=DockStyle.Bottom,Height=Theme.S(44),BackColor=Theme.BgAlt};foot.Draws=Foot;
   Controls.Add(body);Controls.Add(tabs);Controls.Add(top);Controls.Add(foot);Fill();
  }
  public static FilterPanel Open(MainForm owner,ColumnPrefs prefs,Control near,Action changed){var f=new FilterPanel(owner,prefs,changed);f.Place(near,new Rectangle(near.Width-Theme.S(40),0,Theme.S(40),Theme.S(40)));f.Show(owner);return f;}
  int CountIn(string g){var f=target.Filter;int n=f.Min.Keys.Union(f.Max.Keys).Count(k=>FilterFields.Number(k).Group==g);return g=="Segurança"?n+f.Flags.Count:g=="Inteligência"?n+(f.Strategy.Length>0?1:0)+(f.Structure.Length>0?1:0):g=="Estado"?f.States.Count:n;}
  void Changed(){target.Preset="";foreach(var p in host.Prefs.Presets)if(Same(p.Filter,target.Filter))target.Preset=p.Name;apply();foreach(Control c in Controls)c.Invalidate(true);}
  static bool Same(VisualFilter a,VisualFilter b){return a.Active==b.Active&&a.Min.All(x=>b.Min.ContainsKey(x.Key)&&b.Min[x.Key]==x.Value)&&a.Max.All(x=>b.Max.ContainsKey(x.Key)&&b.Max[x.Key]==x.Value)&&a.Min.Count==b.Min.Count&&a.Flags.All(x=>b.Flags.ContainsKey(x.Key)&&b.Flags[x.Key]==x.Value)&&a.States.All(b.States.Contains)&&a.States.Count==b.States.Count&&a.Strategy==b.Strategy&&a.Structure==b.Structure;}
  void Presets(Graphics g,Bar bar){
   var all=host.Prefs.Presets;var current=all.FirstOrDefault(p=>p.Name==target.Preset);bool fixedOne=current==null||current.Name=="Todos";string name=target.Preset.Length==0?"Personalizado":target.Preset;
   var box=new Rectangle(Theme.S(12),Theme.S(7),Theme.S(200),Theme.S(28));Draw.Box(g,box,bar.BackColor==Theme.BgAlt?Theme.Panel:Theme.BgAlt,Theme.Border);Draw.Text(g,"Preset",Theme.Ui(12),new Rectangle(box.X+Theme.S(9),box.Y,Theme.S(50),box.Height),Theme.Text3);Draw.Text(g,name,Theme.Ui(13,true),new Rectangle(box.X+Theme.S(52),box.Y,box.Width-Theme.S(74),box.Height),Theme.Text);Icons.Paint(g,"chevron-down",box.Right-Theme.S(20),box.Y+Theme.S(8),12,Theme.Text2);
   AddPick(bar,box,all);int x=Theme.S(224);
   bar.Button(g,x,"save","save",delegate{string n=AskName("Salvar preset",fixedOne?"":current.Name);if(n==null)return;var old=all.FirstOrDefault(p=>p.Name==n);if(n=="Todos")throw new Exception("O preset Todos não pode ser alterado. Use outro nome.");if(old==null)all.Add(old=new FilterPreset{Name=n});old.Filter=target.Filter.Copy();target.Preset=n;Done();},"Salvar os filtros atuais como preset");
   bar.Button(g,x+Theme.S(28),"pencil","ren",delegate{string n=AskName("Renomear preset",current.Name);if(n==null||n==current.Name)return;if(all.Any(p=>p.Name==n))throw new Exception("Já existe um preset com esse nome.");foreach(var c in host.Prefs.Columns.Concat(new[]{host.Prefs.Radar}))if(c.Preset==current.Name)c.Preset=n;current.Name=n;Done();},"Renomear",!fixedOne);
   bar.Button(g,x+Theme.S(56),"copy","dup",delegate{string n=(current==null?"Personalizado":current.Name)+" cópia";while(all.Any(p=>p.Name==n))n+=" 2";all.Add(new FilterPreset{Name=n,Filter=target.Filter.Copy()});target.Preset=n;Done();},"Duplicar");
   bar.Button(g,x+Theme.S(84),"trash-2","del",delegate{all.Remove(current);target.Preset="";Done();},"Excluir este preset",!fixedOne);
   bar.Button(g,x+Theme.S(112),"rotate-ccw","res",delegate{foreach(var d in FilterPreset.Defaults()){all.RemoveAll(p=>p.Name==d.Name);all.Insert(Math.Min(all.Count,FilterPreset.Defaults().FindIndex(q=>q.Name==d.Name)),d);}Done();},"Restaurar os três presets padrão. Os seus continuam.");
  }
  void AddPick(Bar bar,Rectangle box,List<FilterPreset> all){bar.Pick(box,()=>{Sticky=true;var m=Ui.Menu(all.Select((p,i)=>(ToolStripItem)Ui.Item((i<3?"P"+(i+1)+"  ":"")+p.Name,()=>{target.Preset=p.Name;target.Filter=p.Filter.Copy();Done();Fill();},p.Name==target.Preset)).ToArray());m.Closed+=delegate{Sticky=false;};Ui.Drop(bar,m,box);});}
  string AskName(string title,string value){Sticky=true;try{string n=Popover.Ask(this,title,value);return n!=null&&n.Length>28?n.Substring(0,28):n;}finally{Sticky=false;}}
  void Done(){host.SavePrefs();apply();foreach(Control c in Controls)c.Invalidate(true);}
  void Foot(Graphics g,Bar bar){
   int n=target.Filter.Active;Draw.Text(g,"Só muda a lista. Um dado ND não passa em filtro ativo.",Theme.Ui(11),new Rectangle(Theme.S(12),0,Theme.S(280),bar.Height),Theme.Text3);
   string text=n==0?"Sem filtros":"Limpar "+n;int w=Theme.S(86);bar.Choice(g,new Rectangle(bar.Width-w-Theme.S(12),Theme.S(8),w,Theme.S(28)),text,false,"clear",()=>{target.Filter=new VisualFilter();Changed();Fill();});
  }
  void Fill(){
   if(filling)return;filling=true;body.SuspendLayout();foreach(Control c in body.Controls.Cast<Control>().ToArray()){body.Controls.Remove(c);c.Dispose();}int y=Theme.S(10);
   if(group!="Estado"){
    foreach(var n in FilterFields.Numbers.Where(n=>n.Group==group)){
     var field=n;var label=new Label{Text=n.Label+(n.Unit.Length>0?"  "+n.Unit:""),AutoSize=false,Bounds=new Rectangle(Theme.S(14),y,Theme.S(166),Theme.S(30)),TextAlign=ContentAlignment.MiddleLeft,ForeColor=Theme.Text2,Font=Theme.Ui(12.5)};body.Controls.Add(label);
     Range(field,target.Filter.Min,"mín.",Theme.S(184),y);Range(field,target.Filter.Max,"máx.",Theme.S(286),y);y+=Theme.S(35);}
    var extra=new Bar{Bounds=new Rectangle(0,y,body.Width,Math.Max(10,body.Height-y)),Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom};extra.Draws=group=="Segurança"?(Action<Graphics,Bar>)Checks:group=="Inteligência"?(Action<Graphics,Bar>)Setups:delegate{};body.Controls.Add(extra);
   }else{var states=new Bar{Dock=DockStyle.Fill};states.Draws=States;body.Controls.Add(states);}
   body.ResumeLayout();filling=false;
  }
  void Range(NumberFilter n,Dictionary<string,double> map,string hint,int x,int y){
   double v;var box=new TextField(96,hint);box.Location=new Point(x,y);box.Height=Theme.S(28);if(map.TryGetValue(n.Key,out v))box.Text=v.ToString("0.####",CultureInfo.InvariantCulture);box.Box.TextAlign=HorizontalAlignment.Right;box.Box.AccessibleName=n.Label+" "+hint;body.Controls.Add(box);
   box.Box.TextChanged+=delegate{double q;string text=box.Text.Trim();bool ok=TryNumber(text,out q);if(text.Length==0||ok){var live=object.ReferenceEquals(hint,"mín.")?target.Filter.Min:target.Filter.Max;if(ok)live[n.Key]=q;else live.Remove(n.Key);Changed();}box.Box.ForeColor=text.Length==0||ok?Theme.Text:Theme.Red;};
  }
  // Accepts 10000, 10k, 1.5M and 1,5M.
  public static bool TryNumber(string text,out double value){
   value=0;text=(text??"").Trim().ToLowerInvariant().Replace(" ","").Replace("$","");double scale=1;if(text.EndsWith("k",StringComparison.Ordinal)){scale=1e3;text=text.Substring(0,text.Length-1);}else if(text.EndsWith("m",StringComparison.Ordinal)){scale=1e6;text=text.Substring(0,text.Length-1);}
   if(!double.TryParse(text.Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value)||!Fmt.Known(value))return false;value*=scale;return true;
  }
  void Checks(Graphics g,Bar bar){
   int y=Theme.S(4);foreach(var c in FilterFields.Checks){var k=c.Key;bool v;bool has=target.Filter.Flags.TryGetValue(k,out v);Draw.Text(g,c.Label,Theme.Ui(12.5),new Rectangle(Theme.S(14),y,Theme.S(110),Theme.S(26)),Theme.Text2);int x=Theme.S(124),w=Theme.S(84);
    bar.Choice(g,new Rectangle(x,y,Theme.S(66),Theme.S(26)),"Qualquer",!has,k+"0",()=>{target.Filter.Flags.Remove(k);Changed();});x+=Theme.S(70);bar.Choice(g,new Rectangle(x,y,Theme.S(98),Theme.S(26)),c.No,has&&!v,k+"1",()=>{target.Filter.Flags[k]=false;Changed();});x+=Theme.S(102);bar.Choice(g,new Rectangle(x,y,w,Theme.S(26)),c.Yes,has&&v,k+"2",()=>{target.Filter.Flags[k]=true;Changed();});y+=Theme.S(32);}
  }
  void Setups(Graphics g,Bar bar){
   int y=Theme.S(6);y=Wrap(g,bar,"Estratégia que o token atende",new[]{""}.Concat(MainForm.SetupNames).ToArray(),target.Filter.Strategy,s=>target.Filter.Strategy=s,y);Wrap(g,bar,"Estrutura gráfica recente",new[]{""}.Concat(FilterFields.Structures).ToArray(),target.Filter.Structure,s=>target.Filter.Structure=s,y+Theme.S(6));
  }
  int Wrap(Graphics g,Bar bar,string title,string[] options,string current,Action<string> set,int y){
   Draw.Text(g,title,Theme.Ui(11.5),new Rectangle(Theme.S(14),y,Theme.S(300),Theme.S(18)),Theme.Text3);y+=Theme.S(22);int x=Theme.S(14);
   foreach(var o in options){string value=o,text=o.Length==0?"Qualquer":o;int w=Draw.Width(text,Theme.Ui(12,true))+Theme.S(18);if(x+w>bar.Width-Theme.S(12)){x=Theme.S(14);y+=Theme.S(30);}bar.Choice(g,new Rectangle(x,y,w,Theme.S(26)),text,o==current,title+o,()=>{set(value);Changed();});x+=w+Theme.S(6);}return y+Theme.S(30);
  }
  void States(Graphics g,Bar bar){
   Draw.Text(g,"Mostrar tokens em qualquer um destes estados",Theme.Ui(11.5),new Rectangle(Theme.S(14),Theme.S(10),Theme.S(340),Theme.S(18)),Theme.Text3);int y=Theme.S(36);
   foreach(var s in FilterFields.States){string name=s;bool on=target.Filter.States.Contains(s);bar.Choice(g,new Rectangle(Theme.S(14),y,Theme.S(180),Theme.S(28)),s,on,"s"+s,()=>{if(!target.Filter.States.Remove(name))target.Filter.States.Add(name);Changed();});Draw.Text(g,Hint(s),Theme.Ui(11.5),new Rectangle(Theme.S(206),y,bar.Width-Theme.S(218),Theme.S(28)),Theme.Text3);y+=Theme.S(35);}
  }
  static string Hint(string s){switch(s){case "Novos pares":return "Pool de até 24 horas";case "Migrados":return "Confirmado no contrato";case "Em observação":return "Acompanhados pelo agente";case "Elegíveis":return "Passaram em todas as regras";case "Rejeitados":return "Barrados por alguma regra";case "Comprados":return "Posição simulada aberta";default:return "Marcados por você";}}
 }
}
