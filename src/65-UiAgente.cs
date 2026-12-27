using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class Figure {public string Label,Value,Note;public Color? Tint;public string Tip;public Figure(string label,string value,Color? tint=null,string note=null,string tip=null){Label=label;Value=value;Tint=tint;Note=note;Tip=tip;}}
 // Row of figures. It breaks into more rows when the window is narrow.
 public sealed class FigureStrip:Surface {
  List<Figure> items=new List<Figure>();readonly int min;public FigureStrip(int width=132){min=width;Dock=DockStyle.Top;BackColor=Theme.Bg;Height=Theme.S(64);}
  public void Set(params Figure[] list){bool same=list.Length==items.Count&&list.Select((f,i)=>f.Value==items[i].Value&&f.Tint==items[i].Tint&&f.Note==items[i].Note).All(x=>x);items=list.ToList();Fit();if(!same)Invalidate();}
  int Columns{get{if(items.Count==0)return 1;int c=Math.Max(1,Math.Min(items.Count,(Width+Theme.S(6))/Theme.S(min+6))),rows=(items.Count+c-1)/c;return (items.Count+rows-1)/rows;}}
  void Fit(){int c=Columns,rows=Math.Max(1,(items.Count+c-1)/c),h=rows*Theme.S(64);if(h!=Height)Height=h;}
  protected override void OnResize(EventArgs e){base.OnResize(e);Fit();}
  protected override void Render(Graphics g){int c=Columns,gap=Theme.S(6),w=(Width-gap*(c-1))/c,h=Theme.S(58);for(int i=0;i<items.Count;i++){var f=items[i];var r=new Rectangle(i%c*(w+gap),i/c*Theme.S(64),w,h);Draw.Box(g,r,Theme.Panel,Theme.Border);int x=r.X+Theme.S(12),iw=w-Theme.S(20);Draw.Text(g,f.Label,Theme.Ui(11.5),new Rectangle(x,r.Y+Theme.S(8),iw,Theme.S(16)),Theme.Text3);int vw=Math.Min(iw,Draw.Width(f.Value,Theme.Ui(18,true))+2);Draw.Text(g,f.Value,Theme.Ui(18,true),new Rectangle(x,r.Y+Theme.S(25),vw,Theme.S(25)),f.Value==Fmt.None?Theme.Text3:f.Tint??Theme.Text);if(f.Note!=null&&Draw.Width(f.Note,Theme.Ui(11.5))<=iw-vw-Theme.S(8))Draw.Text(g,f.Note,Theme.Ui(11.5),new Rectangle(x+vw+Theme.S(8),r.Y+Theme.S(28),Math.Max(0,iw-vw-Theme.S(8)),Theme.S(22)),Theme.Text3);if(f.Tip!=null)Hit(r,"f"+i,null,f.Tip);}}
 }

 // How much of each risk limit is in use. A limit without a known value says ND instead of showing an empty bar.
 public sealed class Gauge {public string Name,Text;public double? Percent;public Func<Tip> Tip;}
 public sealed class GaugePanel:Surface {
  List<Gauge> items=new List<Gauge>();readonly string title;string note="";public GaugePanel(string name){title=name;Dock=DockStyle.Fill;}
  public void Set(string text,params Gauge[] list){bool same=text==note&&list.Length==items.Count&&list.Select((x,i)=>x.Text==items[i].Text&&x.Percent==items[i].Percent).All(x=>x);note=text;items=list.ToList();if(!same)Invalidate();}
  protected override void Render(Graphics g){
   int pad=Theme.S(14),y=Theme.S(6),w=Width-2*pad;Draw.Text(g,title,Theme.Ui(13,true),new Rectangle(pad,y,w/2,Theme.S(20)),Theme.Text);Draw.Text(g,note,Theme.Ui(11.5),new Rectangle(pad+w/2,y,w-w/2,Theme.S(20)),Theme.Text3,2);
   int cols=2,gap=Theme.S(20),cw=(w-gap)/cols;y+=Theme.S(26);
   for(int i=0;i<items.Count;i++){var x=items[i];var r=new Rectangle(pad+i%cols*(cw+gap),y+i/cols*Theme.S(34),cw,Theme.S(30));if(r.Bottom>Height)break;var tint=!x.Percent.HasValue?Theme.Text3:x.Percent>=100?Theme.Red:x.Percent>=70?Theme.Amber:Theme.Green;
    Draw.Text(g,x.Name,Theme.Ui(12),new Rectangle(r.X,r.Y,r.Width/2,Theme.S(18)),Theme.Text2);Draw.Text(g,x.Text,Theme.Ui(12,true),new Rectangle(r.X+r.Width/3,r.Y,r.Width-r.Width/3,Theme.S(18)),x.Percent>=70?tint:Theme.Text,2);Draw.Bar(g,new Rectangle(r.X,r.Y+Theme.S(21),r.Width,Theme.S(4)),x.Percent.HasValue?Math.Max(0,Math.Min(100,x.Percent.Value)):(double?)null,tint);Hit(r,"g"+i,null,x.Tip);}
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
   int pad=Theme.S(12),head=Theme.S(36);Draw.Text(g,Title,Theme.Ui(13,true),new Rectangle(pad,0,Width/2,head),Theme.Text);Draw.Text(g,Note,Theme.Ui(11.5),new Rectangle(Width/2,0,Width/2-pad,head),Theme.Text3,2);if(stages.Count==0)return;
   int n=stages.Count,gap=Theme.S(4),w=(Width-2*pad-gap*(n-1))/n,y=head,h=Height-head-pad;int first=Math.Max(1,stages[0].Count);
   for(int i=0;i<n;i++){var s=stages[i];var r=new Rectangle(pad+i*(w+gap),y,w,h);bool stop=s.Count==0;Draw.Box(g,r,Hot("p"+i)?Theme.Hover:Theme.Card,Theme.Border);int x=r.X+Theme.S(9),iw=w-Theme.S(16);
    Draw.Text(g,s.Name,Theme.Ui(11.5),new Rectangle(x,r.Y+Theme.S(7),iw,Theme.S(16)),Theme.Text2);Draw.Text(g,s.Count.ToString(),Theme.Ui(20,true),new Rectangle(x,r.Y+Theme.S(23),iw,Theme.S(26)),stop?Theme.Text3:s.Waiting?Theme.Gold:Theme.Text);
    if(!s.Waiting)Draw.Bar(g,new Rectangle(x,r.Y+Theme.S(53),iw,Theme.S(4)),100.0*s.Count/first,Theme.Green);int ty=r.Y+Theme.S(64);
    if(s.Reasons.Count>0&&ty+Theme.S(30)<r.Bottom){Draw.Text(g,s.Reasons.Sum(q=>q.Value)+(s.Reasons.Sum(q=>q.Value)==1?" parado":" parados"),Theme.Ui(11,true),new Rectangle(x,ty,iw,Theme.S(15)),Theme.Amber);ty+=Theme.S(17);foreach(var q in s.Reasons.Take(3)){string text=q.Value+"  "+q.Key;int th=Math.Min(Theme.S(30),Draw.WrapHeight(text,Theme.Ui(11),iw));if(ty+th>r.Bottom-Theme.S(4))break;Draw.Wrap(g,text,Theme.Ui(11),new Rectangle(x,ty,iw,th+1),Theme.Text3);ty+=th+Theme.S(3);}}
    else if(s.Note!=null&&ty+Theme.S(16)<r.Bottom)Draw.Wrap(g,s.Note,Theme.Ui(11),new Rectangle(x,ty,iw,r.Bottom-ty-4),Theme.Text3);
    Hit(r,"p"+i,Open==null?(Action)null:()=>Open(s),()=>{var tip=new Tip(s.Name+"  "+s.Count,s.Note);foreach(var q in s.Reasons.Take(8))tip.Row(q.Value+" tokens",q.Key);return tip;});}
  }
 }

 public sealed class AgentEvent {public DateTime Time;public string Text,Symbol,Address,Icon,Detail;public Color Tint;}
 public sealed class Timeline:Surface {
  readonly Scroller scroll;readonly Func<IList<AgentEvent>> source;public Action<string> Open;public string Title="Linha do tempo de decisões";public Predicate<AgentEvent> Only;public string EmptyText="Nenhum evento registrado nesta sessão.";
  public Timeline(Func<IList<AgentEvent>> rows){source=rows;Dock=DockStyle.Fill;scroll=new Scroller(this);}
  protected override void Render(Graphics g){
   int head=Theme.S(36),h=Theme.S(26);var rows=source();var list=Only==null?rows:rows.Where(r=>Only(r)).ToList();scroll.View=new Rectangle(0,head,Width,Math.Max(1,Height-head));scroll.Content=list.Count*h;scroll.Clamp();
   for(int i=scroll.Offset/h;i<list.Count&&i*h<scroll.Offset+scroll.View.Height;i++){var e=list[list.Count-1-i];int y=head+i*h-scroll.Offset;var r=new Rectangle(0,y,Width,h);if(Hot("e"+i))Draw.Fill(g,r,Theme.Hover);Draw.Text(g,e.Time.ToLocalTime().ToString("HH:mm:ss"),Theme.Ui(12),new Rectangle(Theme.S(12),y,Theme.S(58),h),Theme.Text3);Draw.LineV(g,Theme.S(83),y,h,Theme.Border);Draw.Dot(g,Theme.S(80),y+h/2-Theme.S(3),Theme.S(7),e.Tint);int x=Theme.S(98);if(!string.IsNullOrEmpty(e.Symbol)){int sw=Math.Min(Theme.S(120),Draw.Width(e.Symbol,Theme.Ui(12.5,true))+2);Draw.Text(g,e.Symbol,Theme.Ui(12.5,true),new Rectangle(x,y,sw,h),Theme.Text);x+=sw+Theme.S(8);}Draw.Text(g,e.Text,Theme.Ui(12.5),new Rectangle(x,y,Width-x-Theme.S(12),h),Theme.Text2);
    string a=e.Address;Hit(r,"e"+i,a==null||Open==null?(Action)null:()=>Open(a),()=>new Tip((e.Symbol==null?"":e.Symbol+"  ")+e.Text,e.Detail).Row("Horário",e.Time.ToLocalTime().ToString("dd/MM HH:mm:ss")));}
   Hits.RemoveAll(z=>z.Box.Bottom<=head);Draw.Fill(g,new Rectangle(0,0,Width,head),Theme.Panel);Draw.Text(g,Title,Theme.Ui(13,true),new Rectangle(Theme.S(12),0,Width/2,head),Theme.Text);Draw.Text(g,list.Count+(list.Count==1?" evento":" eventos"),Theme.Ui(11.5),new Rectangle(Width/2,0,Width/2-Theme.S(14),head),Theme.Text3,2);Draw.LineH(g,0,head-1,Width,Theme.Border);if(list.Count==0)Draw.Wrap(g,EmptyText,Theme.Ui(12.5),new Rectangle(Theme.S(12),head+Theme.S(12),Width-Theme.S(24),Theme.S(60)),Theme.Text3);scroll.Paint(g);
  }
  protected override void OnMouseMove(MouseEventArgs e){if(!scroll.Move(e.Location))base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){if(scroll.Down(e.Location)){DownId=null;return;}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(!scroll.Up())base.OnMouseUp(e);}
  protected override void OnMouseWheel(MouseEventArgs e){scroll.Wheel(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
 }

 // Big state line of the control center.
 public sealed class StatePanel:Surface {
  AgentStatus state=new AgentStatus();List<string> blocks=new List<string>();string info="";
  public StatePanel(){Dock=DockStyle.Fill;}
  public void Set(AgentStatus s,List<string> reasons,string line){bool same=s.Signature==state.Signature&&line==info&&reasons.SequenceEqual(blocks);state=s;blocks=reasons;info=line;if(!same)Invalidate();}
  protected override void Render(Graphics g){
   int pad=Theme.S(14);Draw.Fill(g,new Rectangle(0,0,Theme.S(3),Height),state.Tint);var c=new Rectangle(pad,Theme.S(12),Theme.S(36),Theme.S(36));Draw.Box(g,c,Theme.Mix(state.Tint,Theme.Panel,.16),null,18);Icons.Paint(g,state.Icon,c.X+Theme.S(10),c.Y+Theme.S(10),16,state.Tint);int x=c.Right+Theme.S(12),w=Width-x-pad;
   Draw.Text(g,state.Label,Theme.Ui(18,true),new Rectangle(x,Theme.S(8),w,Theme.S(24)),state.Tint);Draw.Text(g,state.Detail,Theme.Ui(12.5),new Rectangle(x,Theme.S(31),w,Theme.S(18)),Theme.Text2);Draw.Text(g,info,Theme.Ui(11.5),new Rectangle(x,Theme.S(50),w,Theme.S(16)),Theme.Text3);
   if(blocks.Count>0){string text="Novas entradas bloqueadas: "+string.Join("; ",blocks);Icons.Paint(g,"ban",x,Theme.S(70),13,Theme.Amber);Draw.Wrap(g,text,Theme.Ui(12),new Rectangle(x+Theme.S(19),Theme.S(69),w-Theme.S(19),Height-Theme.S(70)),Theme.Amber);}
  }
 }
}
