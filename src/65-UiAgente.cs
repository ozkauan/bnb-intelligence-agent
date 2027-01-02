using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class Figure {public string Label,Value,Note;public Color? Tint;public string Tip;public Figure(string label,string value,Color? tint=null,string note=null,string tip=null){Label=label;Value=value;Tint=tint;Note=note;Tip=tip;}}
 // Figures side by side, without boxes. The first ones (Lead) can be larger and are followed by a thin line.
 // It breaks into more rows when the window is narrow, and a note that does not fit beside its value goes under it.
 public sealed class FigureStrip:Surface {
  List<Figure> items=new List<Figure>();readonly int min;public int Lead,First=28;public bool Rule=true;bool under;int columns=1,head,lead;
  public FigureStrip(int width=132){min=width;Dock=DockStyle.Top;BackColor=Theme.Bg;Height=Theme.S(64);}
  public void Set(params Figure[] list){bool same=list.Length==items.Count&&list.Select((f,i)=>f.Label==items[i].Label&&f.Value==items[i].Value&&f.Tint==items[i].Tint&&f.Note==items[i].Note).All(x=>x);items=list.ToList();Fit();if(!same)Invalidate();}
  internal string NoteOf(string label){return items.Where(f=>f.Label==label).Select(f=>f.Note).FirstOrDefault();}
  bool Main(int i){return i==0&&First>20;}
  Font Big(int i){return Theme.Ui(Main(i)?First:Math.Min(First,20),true);}
  int Wide(int i){var f=items[i];int note=f.Note==null?0:Draw.Width(f.Note,Theme.Ui(12)),label=Draw.Width(f.Label,Theme.Ui(12));if(Main(i)&&note>0){label+=Theme.S(8)+note;note=0;}return Math.Max(Math.Max(label,Draw.Width(f.Value,Big(i))),note)+Theme.S(28);}
  int Step{get{return Theme.S(under?64:48);}}
  bool Beside{get{return Lead>0&&items.Count>Lead&&columns>=items.Count-Lead&&lead>0;}}
  int Cell{get{int room=Width-2*Theme.S(Theme.Gutter)-(Beside?lead+Theme.S(24):0);return Math.Max(1,room/columns);}}
  void Fit(){
   int rest=items.Count-Lead,room=Width-2*Theme.S(Theme.Gutter);lead=0;head=0;columns=1;under=false;if(items.Count==0||room<=0)return;
   if(Lead>0){for(int i=0;i<Lead&&i<items.Count;i++)lead+=Wide(i);head=Theme.S(84);int side=rest==0?0:(room-lead-Theme.S(24))/rest;if(rest==0||side>=Theme.S(min)||items.Skip(Lead).All(f=>Math.Max(Math.Max(Draw.Width(f.Label,Theme.Ui(12)),Draw.Width(f.Note??"",Theme.Ui(12))),Draw.Width(f.Value,Theme.Ui(15,true)))+Theme.S(12)<=side)){columns=Math.Max(1,rest);under=true;if(Height!=head)Height=head;return;}}
   int c=Math.Max(1,Math.Min(rest,room/Theme.S(min))),rows=(rest+c-1)/c;columns=(rest+rows-1)/rows;if(Lead>0)lead=-Math.Abs(lead);int cell=room/columns;
   for(int i=Lead;i<items.Count;i++){var f=items[i];if(f.Note!=null&&Draw.Width(f.Value,Theme.Ui(16,true))+Theme.S(10)+Draw.Width(f.Note,Theme.Ui(12))>cell-Theme.S(12))under=true;}
   int h=head+rows*Step+Theme.S(16);if(h!=Height)Height=h;
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);Fit();}
  static bool Empty(string v){return v==Fmt.None||v=="0"||v=="$0.00";}
  protected override void Render(Graphics g){
   int gut=Theme.S(Theme.Gutter),x=gut;
   for(int i=0;i<Lead&&i<items.Count;i++){
    var f=items[i];int w=Wide(i),top=Theme.S(Main(i)?15:12),line=Theme.S(Main(i)?36:27);Draw.Text(g,f.Label,Theme.Ui(12),new Rectangle(x,top,w,Theme.S(17)),Theme.Text3);
    Draw.Text(g,f.Value,Big(i),new Rectangle(x,top+Theme.S(Main(i)?18:17),w,line),f.Tint??(Empty(f.Value)?Theme.Text3:Theme.Text));if(f.Note!=null&&!Main(i))Draw.Text(g,f.Note,Theme.Ui(12),new Rectangle(x,Theme.S(57),w,Theme.S(17)),Theme.Text3);
    // Under the largest number there is no room, so its note goes beside the name. It is a warning about the number.
    if(f.Note!=null&&Main(i)){int lw=Draw.Width(f.Label,Theme.Ui(12))+Theme.S(8);Draw.Text(g,f.Note,Theme.Ui(12),new Rectangle(x+lw,top,w-lw,Theme.S(17)),Theme.Amber);}
    string tip=f.Tip;if(tip!=null)Hit(new Rectangle(x,0,w,head),"f"+i,null,tip);x+=w;
   }
   bool beside=Beside;if(beside){Draw.LineV(g,x,Theme.S(20),Theme.S(48),Theme.BorderStrong);x+=Theme.S(24);}else x=gut;
   int cell=Cell,from=beside?0:head;
   for(int i=Lead;i<items.Count;i++){
    var f=items[i];int n=i-Lead,cx=x+n%columns*cell,cy=from+(beside?0:n/columns*Step),iw=cell-Theme.S(10),y=cy+Theme.S(12);double size=beside?15:16;
    Draw.Text(g,f.Label,Theme.Ui(12),new Rectangle(cx,y,iw,Theme.S(17)),Theme.Text3);y+=Theme.S(beside?19:18);int vw=under?iw:Math.Min(iw,Draw.Width(f.Value,Theme.Ui(size,true))+2);
    Draw.Text(g,f.Value,Theme.Ui(size,true),new Rectangle(cx,y,vw,Theme.S(23)),f.Tint??(Empty(f.Value)?Theme.Text3:Theme.Text));
    if(f.Note!=null){if(under)Draw.Text(g,f.Note,Theme.Ui(12),new Rectangle(cx,y+Theme.S(beside?24:22),iw,Theme.S(17)),Theme.Text3);else Draw.Text(g,f.Note,Theme.Ui(12),new Rectangle(cx+vw+Theme.S(6),y+Theme.S(1),Math.Max(0,iw-vw-Theme.S(6)),Theme.S(23)),Theme.Text3);}
    if(f.Tip!=null)Hit(new Rectangle(cx,cy,cell,beside?head:Step),"f"+i,null,f.Tip);
   }
   if(Rule)Draw.LineH(g,0,Height-1,Width,Theme.Border);
  }
 }

 // Page taller than the window: it scrolls instead of cutting its last blocks.
 // A bar exists only while something does not fit. Left on, Windows keeps a bar that each axis asks for because of the other one.
 public sealed class ScrollPage:Panel {
  readonly Control inner;int least;
  public ScrollPage(Control body,int height){inner=body;least=height;Dock=DockStyle.Fill;BackColor=Theme.Bg;Margin=new Padding(0);AutoScroll=true;body.Dock=DockStyle.None;Controls.Add(body);Theme.DarkScroll(this);}
  // The content gives way to a bar before the bar appears. Later, Windows would ask for the other bar too and keep it.
  public void Least(int height){if(least==height)return;least=height;PerformLayout();}
  protected override void OnLayout(LayoutEventArgs e){
   if(inner!=null&&ClientSize.Width>0){int h=Theme.S(least);bool scrolls=h>Height;int fit=Width-(scrolls?SystemInformation.VerticalScrollBarWidth:0);if(inner.Width>fit)inner.Width=fit;var size=new Size(0,scrolls?h:0);if(AutoScrollMinSize!=size)AutoScrollMinSize=size;if(AutoScroll!=scrolls)AutoScroll=scrolls;}
   base.OnLayout(e);if(inner==null||ClientSize.Width<=0)return;int bar=Theme.S(least)>Height?SystemInformation.VerticalScrollBarWidth:0;var at=new Rectangle(0,AutoScrollPosition.Y,Width-bar,Math.Max(ClientSize.Height,Theme.S(least)));if(inner.Bounds!=at)inner.Bounds=at;
  }
  // The page never jumps to the control that takes the focus: every part of it is reached by scrolling.
  protected override Point ScrollToControl(Control c){return c is Surface||c==inner?DisplayRectangle.Location:base.ScrollToControl(c);}
 }

 // Table with more columns than the window can show: below its least width it scrolls sideways instead of cutting the names and numbers.
 public sealed class WidePage:Panel {
  readonly Control inner;readonly int least;
  public WidePage(Control body,int width){inner=body;least=width;Dock=DockStyle.Fill;BackColor=Theme.Panel;Margin=new Padding(0);AutoScroll=true;body.Dock=DockStyle.None;Controls.Add(body);Theme.DarkScroll(this);}
  protected override void OnLayout(LayoutEventArgs e){
   if(inner==null||Width<=0){base.OnLayout(e);return;}int w=Theme.S(least);bool scrolls=w>Width;int fit=Math.Max(1,Height-(scrolls?SystemInformation.HorizontalScrollBarHeight:0));if(inner.Height>fit)inner.Height=fit;var size=new Size(scrolls?w:0,0);if(AutoScrollMinSize!=size)AutoScrollMinSize=size;if(AutoScroll!=scrolls)AutoScroll=scrolls;base.OnLayout(e);
   var at=new Rectangle(AutoScrollPosition.X,0,Math.Max(Width,w),fit);if(inner.Bounds!=at)inner.Bounds=at;
  }
  protected override Point ScrollToControl(Control c){return DisplayRectangle.Location;}
 }

 // Button with one line under it that says what it does.
 public sealed class Command:Panel {
  string note;public readonly ActionButton Act;
  public Command(ActionButton b,string text){Act=b;note=text;DoubleBuffered=true;BackColor=Theme.Bg;b.Margin=new Padding(0);b.Location=new Point(0,0);Controls.Add(b);Margin=Theme.Pad(0,0,24,0);Measure();}
  void Measure(){Size=new Size(Math.Max(Act.Width,Draw.Width(note,Theme.Ui(12))+Theme.S(4)),Theme.S(56));}
  public string Note{get{return note;}set{if(note==value)return;note=value;Measure();Invalidate();}}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Draw.Text(e.Graphics,note,Theme.Ui(12),new Rectangle(Theme.S(2),Theme.S(37),Width,Theme.S(18)),Theme.Text3);}
 }

 // How much of each risk limit is in use. A limit without a known value says ND instead of showing an empty bar.
 public sealed class Gauge {public string Name,Text;public double? Percent;public Func<Tip> Tip;}
 public sealed class GaugePanel:Surface {
  List<Gauge> items=new List<Gauge>();readonly string title;string note="";public GaugePanel(string name){title=name;Dock=DockStyle.Fill;}
  public void Set(string text,params Gauge[] list){bool same=text==note&&list.Length==items.Count&&list.Select((x,i)=>x.Text==items[i].Text&&x.Percent==items[i].Percent).All(x=>x);note=text;items=list.ToList();if(!same)Invalidate();}
  protected override void Render(Graphics g){
   int pad=Theme.S(Theme.Gutter),y=Theme.S(16),w=Width-2*pad;Draw.Text(g,title,Theme.Ui(13,true),new Rectangle(pad,y,w/2,Theme.S(20)),Theme.Text);Draw.Text(g,note,Theme.Ui(12),new Rectangle(pad+w/2,y,w-w/2,Theme.S(20)),Theme.Text3,2);
   int gap=Theme.S(34),cw=(w-gap)/2,step=Math.Min(Theme.S(45),Math.Max(Theme.S(32),(Height-y-Theme.S(24))/2));y+=Theme.S(28);
   for(int i=0;i<items.Count;i++){
    var x=items[i];var r=new Rectangle(pad+i%2*(cw+gap),y+i/2*step,cw,step-Theme.S(4));if(r.Y+Theme.S(24)>Height)break;var tint=!x.Percent.HasValue?Theme.Text3:x.Percent>=100?Theme.Red:x.Percent>=70?Theme.Amber:Theme.Text2;
    // "5.01 de 15.00": the value in use is stronger than the limit.
    int cut=x.Text.IndexOf(" de ",StringComparison.Ordinal);string now=cut<0?x.Text:x.Text.Substring(0,cut),rest=cut<0?"":x.Text.Substring(cut);int rw=rest.Length==0?0:Draw.Width(rest,Theme.Ui(12.5));
    Draw.Text(g,x.Name,Theme.Ui(12.5),new Rectangle(r.X,r.Y,r.Width/2,Theme.S(18)),Theme.Text2);Draw.Text(g,rest,Theme.Ui(12.5),new Rectangle(r.Right-rw,r.Y,rw+1,Theme.S(18)),Theme.Text3);Draw.Text(g,now,Theme.Ui(12.5,true),new Rectangle(r.X+r.Width/4,r.Y,r.Width-r.Width/4-rw,Theme.S(18)),x.Percent>=70?tint:now==Fmt.None?Theme.Text3:Theme.Text,2);
    Draw.Bar(g,new Rectangle(r.X,r.Y+Theme.S(21),r.Width,Theme.S(4)),x.Percent.HasValue?Math.Max(0,Math.Min(100,x.Percent.Value)):(double?)null,tint);Hit(r,"g"+i,null,x.Tip);
   }
  }
 }

 public sealed class PipeStage {public string Name;public int Count;public bool Waiting;public string Note;public List<KeyValuePair<string,int>> Reasons=new List<KeyValuePair<string,int>>();}
 // The engine's real steps, in the real order, with how many tokens are left and why the others stopped.
 public sealed class Pipeline:Surface {
  List<PipeStage> stages=new List<PipeStage>();public string Title="",Note="";public Action<PipeStage> Open;
  public Pipeline(){Dock=DockStyle.Fill;}
  public void Set(string title,string note,List<PipeStage> list){string a=Key(Title,Note,stages),b=Key(title,note,list);Title=title;Note=note;stages=list;if(a!=b)Invalidate();}
  static string Key(string a,string b,List<PipeStage> s){return a+b+string.Join("|",s.Select(x=>x.Name+x.Count+x.Note+string.Join(",",x.Reasons.Select(r=>r.Key+r.Value))));}
  protected override void Render(Graphics g){
   int pad=Theme.S(Theme.Gutter),head=Theme.S(44);Draw.Text(g,Title,Theme.Ui(13,true),new Rectangle(pad,0,Width/2,head),Theme.Text);Draw.Text(g,Note,Theme.Ui(12),new Rectangle(Width/2,0,Width/2-pad,head),Theme.Text3,2);if(stages.Count==0)return;
   int n=stages.Count,gap=Theme.S(14),w=(Width-2*pad-gap*(n-1))/n,tall=Math.Min(Theme.S(46),Math.Max(Theme.S(12),(Height-head)/5)),first=Math.Max(1,stages[0].Count);
   for(int i=0;i<n;i++){
    var s=stages[i];int x=pad+i*(w+gap),y=head+Theme.S(4);var r=new Rectangle(x-gap/2,head,w+gap,Height-head-Theme.S(4));if(Open!=null&&Hot("p"+i))Draw.Fill(g,r,Theme.BgAlt);
    Draw.Text(g,s.Name,Theme.Ui(12.5),new Rectangle(x,y,w,Theme.S(18)),Theme.Text2);Draw.Text(g,s.Count.ToString(),Theme.Ui(20,true),new Rectangle(x,y+Theme.S(19),w,Theme.S(28)),s.Count==0?Theme.Text3:Theme.Text);y+=Theme.S(50);
    // The height is the part of the first stage that got here. The stages that only wait are not part of that sum.
    if(!s.Waiting){int bar=Math.Max(1,(int)Math.Round((double)tall*s.Count/first));Draw.Fill(g,new Rectangle(x,y+tall-bar,w,bar),s.Count==0?Theme.BorderStrong:Theme.Track);}else Draw.LineH(g,x,y+tall-1,w,Theme.BorderStrong);y+=tall+Theme.S(8);
    int stopped=s.Reasons.Sum(q=>q.Value);if(stopped>0){if(y+Theme.S(16)<=r.Bottom)Draw.Text(g,stopped+(stopped==1?" parado":" parados"),Theme.Ui(12,true),new Rectangle(x,y,w,Theme.S(17)),Theme.Text);y+=Theme.S(17);foreach(var q in s.Reasons.Take(3)){string text=q.Value+" "+q.Key;int th=Math.Min(Theme.S(33),Draw.WrapHeight(text,Theme.Ui(12),w));if(y+th>r.Bottom)break;Draw.Wrap(g,text,Theme.Ui(12),new Rectangle(x,y,w,th+1),Theme.Text3);y+=th+Theme.S(1);}}
    else if(y+Theme.S(16)<=r.Bottom)Draw.Wrap(g,s.Note??"ninguém parou",Theme.Ui(12),new Rectangle(x,y,w,r.Bottom-y),Theme.Text3);
    Hit(r,"p"+i,Open==null?(Action)null:()=>Open(s),()=>{var tip=new Tip(s.Name+"  "+s.Count,s.Note);foreach(var q in s.Reasons.Take(8))tip.Row(q.Value+" tokens",q.Key);return tip;});
   }
  }
 }

 public sealed class AgentEvent {public string Chain=Chains.Bsc;public DateTime Time;public string Text,Symbol,Address,Icon,Detail;public Color Tint;}
 public sealed class Timeline:Surface {
  readonly Scroller scroll;readonly Func<IList<AgentEvent>> source;public Action<string> Open;public string Title="Linha do tempo de decisões";public Predicate<AgentEvent> Only;public bool Bare;public string EmptyText="Nenhum evento registrado nesta sessão.";
  public Timeline(Func<IList<AgentEvent>> rows){source=rows;Dock=DockStyle.Fill;scroll=new Scroller(this);}
  protected override void Render(Graphics g){
   int gut=Theme.S(Theme.Gutter),title=Bare?0:Theme.S(40),head=title+Theme.S(30),h=Theme.S(32),name=gut+Theme.S(84),what=name+Theme.S(170);var rows=source();var list=Only==null?rows:rows.Where(r=>Only(r)).ToList();scroll.View=new Rectangle(0,head,Width,Math.Max(1,Height-head));scroll.Content=list.Count*h;scroll.Clamp();
   for(int i=scroll.Offset/h;i<list.Count&&i*h<scroll.Offset+scroll.View.Height;i++){
    var e=list[list.Count-1-i];int y=head+i*h-scroll.Offset;var r=new Rectangle(0,y,Width,h);if(Hot("e"+i))Draw.Fill(g,r,Theme.BgAlt);Draw.LineH(g,0,r.Bottom-1,Width,Theme.Border);Draw.Text(g,e.Time.ToLocalTime().ToString("HH:mm:ss"),Theme.Ui(13),new Rectangle(gut,y,Theme.S(80),h-1),Theme.Text3);
    if(!string.IsNullOrEmpty(e.Symbol)){int sw=Math.Min(what-name-Theme.S(12),Draw.Width(e.Symbol,Theme.Ui(13,true))+2);Draw.Text(g,e.Symbol,Theme.Ui(13,true),new Rectangle(name,y,sw,h-1),Theme.Text);if(PublicApi.IsAddress(e.Address)&&name+sw+Theme.S(74)<what)Draw.Text(g,e.Address.Substring(0,6)+"…"+e.Address.Substring(e.Address.Length-4),Theme.Ui(12.5),new Rectangle(name+sw+Theme.S(5),y,what-name-sw,h-1),Theme.Text3);}else Draw.Text(g,"Agente",Theme.Ui(13),new Rectangle(name,y,Theme.S(150),h-1),Theme.Text2);
    Icons.Paint(g,e.Icon??"info",what,y+(h-Theme.S(14))/2,14,e.Tint);int x=what+Theme.S(20),tw=Math.Min(Width-x-gut,Draw.Width(e.Text,Theme.Ui(13))+2);Draw.Text(g,e.Text,Theme.Ui(13),new Rectangle(x,y,tw,h-1),Theme.Text);x+=tw+Theme.S(10);if(e.Detail!=null&&Width-x-gut>Theme.S(80))Draw.Text(g,e.Detail,Theme.Ui(12.5),new Rectangle(x,y,Width-x-gut,h-1),Theme.Text3);
    string a=e.Address;Hit(r,"e"+i,a==null||Open==null?(Action)null:()=>Open(a),()=>new Tip((e.Symbol==null?"":e.Symbol+"  ")+e.Text,e.Detail).Row("Horário",e.Time.ToLocalTime().ToString("dd/MM HH:mm:ss")));
   }
   Hits.RemoveAll(z=>z.Box.Bottom<=head);Draw.Fill(g,new Rectangle(0,0,Width,head),Theme.Panel);if(!Bare){Draw.Text(g,Title,Theme.Ui(13,true),new Rectangle(gut,0,Width/2,title),Theme.Text);Draw.Text(g,list.Count+(list.Count==1?" evento":" eventos"),Theme.Ui(12),new Rectangle(Width/2,0,Width/2-gut,title),Theme.Text3,2);}
   Draw.Text(g,"Horário",Theme.Ui(12),new Rectangle(gut,title,Theme.S(80),head-title),Theme.Text3);Draw.Text(g,"Token ou fonte",Theme.Ui(12),new Rectangle(name,title,Theme.S(160),head-title),Theme.Text3);Draw.Text(g,"Decisão",Theme.Ui(12),new Rectangle(what,title,Theme.S(160),head-title),Theme.Text3);Draw.LineH(g,0,head-1,Width,Theme.Border);
   if(list.Count==0)Draw.Wrap(g,EmptyText,Theme.Ui(13),new Rectangle(gut,head+Theme.S(12),Width-2*gut,Theme.S(60)),Theme.Text3);scroll.Paint(g);
  }
  protected override void OnMouseMove(MouseEventArgs e){if(!scroll.Move(e.Location))base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){if(scroll.Down(e.Location)){DownId=null;return;}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(!scroll.Up())base.OnMouseUp(e);}
  protected override void OnMouseWheel(MouseEventArgs e){if(scroll.Max==0){base.OnMouseWheel(e);return;}scroll.Wheel(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
 }

 // State of the agent, with the times of its cycle.
 public sealed class StatePanel:Surface {
  AgentStatus state=new AgentStatus();List<string> blocks=new List<string>();Figure[] facts=new Figure[0];
  public StatePanel(){Dock=DockStyle.Fill;}
  static string Key(IEnumerable<Figure> f){return string.Join("|",f.Select(x=>x.Label+x.Value+x.Note));}
  public void Set(AgentStatus s,List<string> reasons,params Figure[] list){bool same=s.Signature==state.Signature&&Key(list)==Key(facts)&&reasons.SequenceEqual(blocks);state=s;blocks=reasons;facts=list;if(!same)Invalidate();}
  protected override void Render(Graphics g){
   int gut=Theme.S(Theme.Gutter),x=gut+Theme.S(41),w=Width-x-gut;Icons.Paint(g,state.Icon,gut,Theme.S(22),26,state.Tint);
   Draw.Text(g,state.Label,Theme.Ui(24,true),new Rectangle(x,Theme.S(14),w,Theme.S(34)),state.Tint);Draw.Text(g,state.Detail,Theme.Ui(13),new Rectangle(x,Theme.S(47),w,Theme.S(20)),Theme.Text2);int y=Theme.S(80);
   if(blocks.Count>0){string text="Novas entradas bloqueadas: "+string.Join("; ",blocks);Icons.Paint(g,"ban",gut,y,14,Theme.Amber);Draw.Wrap(g,text,Theme.Ui(12.5),new Rectangle(gut+Theme.S(21),y-Theme.S(1),Width-2*gut-Theme.S(21),Theme.S(34)),Theme.Amber);y+=Theme.S(36);}
   int cx=gut;foreach(var f in facts){
    int left=Width-gut-cx,nw=f.Note==null?0:Draw.Width(f.Note,Theme.Ui(13,true))+Theme.S(6),vw=Draw.Width(f.Value,Theme.Ui(13,true))+2,need=Math.Max(Draw.Width(f.Label,Theme.Ui(12))+2,vw+nw);if(left<Theme.S(60))break;if(need>left){vw=Math.Max(Theme.S(30),left-nw);need=left;}
    Draw.Text(g,f.Label,Theme.Ui(12),new Rectangle(cx,y,need,Theme.S(17)),Theme.Text3);Draw.Text(g,f.Value,Theme.Ui(13,true),new Rectangle(cx,y+Theme.S(17),vw,Theme.S(20)),f.Tint??Theme.Text);if(f.Note!=null)Draw.Text(g,f.Note,Theme.Ui(13,true),new Rectangle(cx+vw+Theme.S(4),y+Theme.S(17),nw,Theme.S(20)),Theme.Focus);
    if(f.Tip!=null)Hit(new Rectangle(cx,y,need,Theme.S(38)),"s"+f.Label,null,f.Tip);cx+=need+Theme.S(32);
   }
  }
 }
}
