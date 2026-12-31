using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Now = the last price, which is a line across the chart with its value on an ivory label. The other levels are dotted, with the name on the left and the price on the axis.
 public sealed class ChartLevel {public double Price;public string Label;public Color Tint;public bool Dash=true;}
 public sealed class ChartMark {public DateTime Time;public double Price;public bool Buy;public string Text;}

 // Candles of 1 minute, the only interval the current source delivers for these pools.
 // The horizontal axis is real time: a minute without trades stays empty and is never filled in.
 public sealed class CandleChart:Surface {
  Candle[] bars=new Candle[0];string key;double span=60,end;bool follow=true;Point mouse=new Point(-1,-1);Point grab;double grabEnd;bool dragging;
  public List<ChartLevel> Levels=new List<ChartLevel>();public List<ChartMark> Marks=new List<ChartMark>();public double? Last,Supply;public string Caption="",EmptyText="Sem candles";public bool MarketCap;
  public CandleChart(){Dock=DockStyle.Fill;SetStyle(ControlStyles.Selectable,true);AccessibleName="Gráfico de candles";}
  public int Missing{get;private set;}
  public void Set(string id,Candle[] data){
   data=(data??new Candle[0]).Where(c=>c!=null&&c.Low>0&&c.High>=c.Low).GroupBy(c=>c.Time).Select(g=>g.First()).OrderBy(c=>c.Time).ToArray();
   bool other=id!=key;key=id;bars=data;Missing=data.Length<2?0:(int)((data.Last().Time-data[0].Time)/60)+1-data.Length;if(other){follow=true;span=Math.Max(20,Math.Min(120,Total));Marks.Clear();}
   if(follow)end=Total+1;Invalidate();
  }
  double Total{get{return bars.Length==0?0:(bars.Last().Time-bars[0].Time)/60+1;}}
  public void Fit(){follow=true;span=Math.Max(20,Total+2);end=Total+1;Invalidate();}
  double Unit{get{return MarketCap&&Supply.HasValue?Supply.Value:1;}}
  string Money(double v){return MarketCap&&Supply.HasValue?Fmt.Usd(v*Unit):Fmt.Price(v);}
  protected override void Render(Graphics g){
   if(bars.Length<2){Icons.Paint(g,"chart-candlestick",Width/2-Theme.S(12),Height/2-Theme.S(34),24,Theme.BorderStrong);TextRenderer.DrawText(g,EmptyText,Theme.Ui(13),new Rectangle(Theme.S(20),Height/2,Math.Max(10,Width-Theme.S(40)),Theme.S(60)),Theme.Text3,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);return;}
   int axis=Theme.S(82),foot=Theme.S(24),top=Theme.S(30),w=Math.Max(10,Width-axis),h=Math.Max(10,Height-foot-top),vol=h/5,price=h-vol-Theme.S(6);long t0=bars[0].Time;double from=end-span;Func<double,float> X=m=>(float)((m-from)/span*w);
   var seen=bars.Where(c=>{double m=(c.Time-t0)/60.0;return m>=from-1&&m<=end;}).ToArray();if(seen.Length==0){Draw.Text(g,"Sem candles neste trecho. Duplo clique volta ao fim.",Theme.Ui(13),new Rectangle(0,0,w,Height),Theme.Text3,1);return;}
   double hi=seen.Max(c=>c.High),lo=seen.Min(c=>c.Low),room=hi-lo;if(Last.HasValue&&follow){hi=Math.Max(hi,Last.Value);lo=Math.Min(lo,Last.Value);}
   foreach(var l in Levels)if(l.Price<hi+room*1.2&&l.Price>lo-room*1.2){hi=Math.Max(hi,l.Price);lo=Math.Min(lo,l.Price);}
   if(hi<=lo){hi*=1.01;lo*=.99;}double pad=(hi-lo)*.07;hi+=pad;lo=Math.Max(0,lo-pad);Func<double,int> Y=p=>top+(int)((hi-p)/(hi-lo)*price);
   // The tag of a level never covers another one: tags too close to each other are spread, and the axis gives up the number under them.
   var tags=Levels.Where(l=>l.Price<=hi&&l.Price>=lo).Select(l=>l.Price).Concat(Last.HasValue&&Last<=hi&&Last>=lo?new[]{Last.Value}:new double[0]).Distinct().OrderByDescending(p=>p).ToArray();var spots=new Dictionary<double,int>();int gapY=Theme.S(21),floor=top+price+vol-Theme.S(8);
   for(int i=0;i<tags.Length;i++){int y=Y(tags[i]);if(i>0)y=Math.Max(y,spots[tags[i-1]]+gapY);spots[tags[i]]=y;}for(int i=tags.Length-1;i>=0;i--){int most=i==tags.Length-1?floor:spots[tags[i+1]]-gapY;if(spots[tags[i]]>most)spots[tags[i]]=most;}
   int rows=Math.Max(2,price/Theme.S(48));for(int i=0;i<=rows;i++){double p=lo+(hi-lo)*i/rows;int y=Y(p);Draw.LineH(g,0,y,w,Theme.Border);if(!spots.Values.Any(v=>Math.Abs(v-y)<Theme.S(17)))Draw.Text(g,Money(p),Theme.Ui(12),new Rectangle(w+Theme.S(9),y-Theme.S(8),axis-Theme.S(10),Theme.S(16)),Theme.Text3);}
   int step=new[]{1,2,5,10,15,30,60,120,240}.FirstOrDefault(s=>s/span*w>=Theme.S(64));if(step==0)step=480;
   for(double m=Math.Ceiling(from/step)*step;m<=end;m+=step){int x=(int)X(m);if(x<0||x>w-Theme.S(30))continue;Draw.LineV(g,x,top,h,Theme.Border);Draw.Text(g,Local(t0+(long)(m*60)).ToString("HH:mm"),Theme.Ui(12),new Rectangle(x-Theme.S(20),Height-foot,Theme.S(40),foot),Theme.Text3,1);}
   var clip=g.Save();g.SetClip(new Rectangle(0,0,w,Height-foot));
   double top5=seen.Max(c=>c.Volume);float body=Math.Max(1f,(float)(w/span*.66));
   foreach(var c in seen){float x=X((c.Time-t0)/60.0+.5);var ink=c.Close>=c.Open?Theme.Green:Theme.Red;int yh=Y(c.High),yl=Y(c.Low),yo=Y(c.Open),yc=Y(c.Close);g.FillRectangle(Theme.Brush(ink),(int)x,yh,1,Math.Max(1,yl-yh));g.FillRectangle(Theme.Brush(ink),x-body/2,Math.Min(yo,yc),body,Math.Max(1,Math.Abs(yo-yc)));
    if(top5>0){int vh=(int)(c.Volume/top5*vol);g.FillRectangle(Theme.Brush(Theme.Mix(ink,Theme.Panel,.35)),x-body/2,top+h-vh,body,vh);}}
   double sum=0,total=0;var vwap=new List<PointF>();foreach(var c in bars){sum+=(c.High+c.Low+c.Close)/3*c.Volume;total+=c.Volume;double m=(c.Time-t0)/60.0+.5;if(total>0&&m>=from-1&&m<=end+1)vwap.Add(new PointF(X(m),Y(sum/total)));}
   var smooth=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;if(vwap.Count>1)g.DrawLines(Theme.Pen(Theme.Blue,14),vwap.ToArray());
   foreach(var k in Marks){double m=(k.Time.ToUniversalTime()+WorldClock.Shift-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;m=(m-t0)/60;if(m<from||m>end)continue;float x=X(m);int y=Y(k.Price),s=Theme.S(6);g.FillPolygon(Theme.Brush(k.Buy?Theme.Green:Theme.Red),k.Buy?new[]{new PointF(x,y+2),new PointF(x-s,y+s+4),new PointF(x+s,y+s+4)}:new[]{new PointF(x,y-2),new PointF(x-s,y-s-4),new PointF(x+s,y-s-4)});}
   g.SmoothingMode=smooth;g.Restore(clip);
   foreach(var l in Levels)Level(g,Y,spots,l.Price,l.Label,l.Tint,w,axis,l.Dash,hi,lo);if(Last.HasValue)Level(g,Y,spots,Last.Value,null,Theme.Text3,w,axis,false,hi,lo);
   Candle at=null;if(mouse.X>=0&&mouse.X<w&&mouse.Y>top&&mouse.Y<Height-foot&&!dragging){double m=from+(double)mouse.X/w*span;at=bars.FirstOrDefault(c=>(c.Time-t0)/60==(long)Math.Floor(m));Draw.LineV(g,mouse.X,top,h,Theme.Text3);g.DrawLine(Theme.Pen(Theme.Text3,10,true),0,mouse.Y,w,mouse.Y);
    if(mouse.Y<top+price){double p=hi-(mouse.Y-top)*(hi-lo)/price;Tag(g,Money(p),mouse.Y,w,axis,Theme.BorderStrong,Theme.Text);}
    string when=Local(t0+(long)Math.Floor(m)*60).ToString("dd/MM HH:mm");int tw=Draw.Width(when,Theme.Ui(11))+Theme.S(12);int tx=Math.Max(0,Math.Min(w-tw,mouse.X-tw/2));Draw.Box(g,new Rectangle(tx,Height-foot+2,tw,foot-4),Theme.BorderStrong,null,3);Draw.Text(g,when,Theme.Ui(11),new Rectangle(tx,Height-foot+2,tw,foot-4),Theme.Text,1);
    if(at==null)Draw.Text(g,Caption+"   Sem negócio registrado neste minuto",Theme.Ui(12),new Rectangle(Theme.S(Theme.Gutter),0,w,top),Theme.Text3);}
   if(at==null&&(mouse.X<0||mouse.X>=w||mouse.Y<=top||mouse.Y>=Height-foot))at=seen.Last();
   if(at!=null){int x=Theme.S(Theme.Gutter);x=Word(g,Caption,x,top,Theme.Text2,w)+Theme.S(12);var ink=at.Close>=at.Open?Theme.Green:Theme.Red;foreach(var p in new[]{new{K="A",V=Money(at.Open)},new{K="M",V=Money(at.High)},new{K="m",V=Money(at.Low)},new{K="F",V=Money(at.Close)},new{K="Vol",V=Fmt.Usd(at.Volume)},new{K="",V=Fmt.Change((at.Close/at.Open-1)*100)}}){if(p.K.Length>0)x=Word(g,p.K,x,top,Theme.Text3,w)+Theme.S(4);x=Word(g,p.V,x,top,p.K.Length==0?ink:Theme.Text,w)+Theme.S(10);}
    if(x<w-Theme.S(110)){Draw.Fill(g,new Rectangle(x+Theme.S(6),top/2-1,Theme.S(12),2),Theme.Blue);Draw.Text(g,"VWAP",Theme.Ui(11),new Rectangle(x+Theme.S(22),0,Theme.S(50),top),Theme.Text3);}}
  }
  static int Word(Graphics g,string s,int x,int h,Color c,int limit){int w=Draw.Width(s,Theme.Ui(12));if(x+w>limit)return limit;Draw.Text(g,s,Theme.Ui(12),new Rectangle(x,0,w+2,h),c);return x+w;}
  static DateTime Local(long unix){return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(unix).ToLocalTime();}
  void Level(Graphics g,Func<double,int> Y,Dictionary<double,int> spots,double price,string label,Color tint,int w,int axis,bool dash,double hi,double lo){
   if(price>hi||price<lo)return;int y=Y(price),spot=spots.ContainsKey(price)?spots[price]:y;bool now=label==null;if(dash)using(var pen=new Pen(tint,Math.Max(1f,Theme.Scale))){pen.DashPattern=new[]{1f,4f};g.DrawLine(pen,0,y,w,y);}else Draw.LineH(g,0,y,w,tint);
   if(now){Tag(g,Money(price),spot,w,axis,Theme.Ivory,Theme.OnGold);return;}Tag(g,Money(price),spot,w,axis,Theme.Panel,tint);int lw=Draw.Width(label,Theme.Ui(12))+Theme.S(6);var box=new Rectangle(Theme.S(Theme.Gutter-4),y-Theme.S(17)<Theme.S(30)?y+Theme.S(2):y-Theme.S(17),lw,Theme.S(16));Draw.Fill(g,box,Theme.Panel);Draw.Text(g,label,Theme.Ui(12),box,tint);
  }
  static void Tag(Graphics g,string text,int y,int w,int axis,Color back,Color ink){var box=new Rectangle(w+Theme.S(3),y-Theme.S(10),axis-Theme.S(6),Theme.S(20));Draw.Box(g,box,back,null,5);Draw.Text(g,text,Theme.Ui(12),new Rectangle(box.X+Theme.S(6),box.Y,box.Width-Theme.S(8),box.Height),ink);}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);mouse=e.Location;if(dragging){int w=Math.Max(10,Width-Theme.S(82));end=Bound(grabEnd-(double)(e.X-grab.X)/w*span);follow=end>=Total;}Cursor=dragging?Cursors.SizeWE:Cursors.Cross;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);mouse=new Point(-1,-1);Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Focus();if(e.Button==MouseButtons.Left){dragging=true;grab=e.Location;grabEnd=end;}}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Invalidate();}
  protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);Fit();}
  double Bound(double v){return Math.Max(Math.Min(span*.3,Total),Math.Min(Total+span*.5,v));}
  protected override void OnMouseWheel(MouseEventArgs e){
   if(bars.Length<2)return;int w=Math.Max(10,Width-Theme.S(82));double at=end-span+(double)Math.Max(0,Math.Min(w,e.X))/w*span,next=Math.Max(10,Math.Min(Math.Max(30,Total*1.5),span*(e.Delta>0?.8:1.25))),share=(at-(end-span))/span;if(follow)end=Total+1;else end=at+next*(1-share);span=next;if(!follow)end=Bound(end);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;Invalidate();
  }
 }

 public sealed class LineSeries {public string Name;public Color Tint;public KeyValuePair<DateTime,double>[] Points;public bool Area;}
 // Lines over time (UTC in, local out), with a reading of every series under the mouse.
 public sealed class LineChart:Surface {
  public List<LineSeries> Series=new List<LineSeries>();public string Title="",Note="",EmptyText="Sem histórico neste período";public Func<double,string> Format=v=>Fmt.Money(v);public double? Base;Point mouse=new Point(-1,-1);
  public LineChart(){Dock=DockStyle.Fill;}
  protected override void Render(Graphics g){
   int pad=Theme.S(Theme.Gutter),head=Theme.S(40);Draw.Text(g,Title,Theme.Ui(13,true),new Rectangle(pad,0,Width/2,head),Theme.Text);var list=Series.Where(s=>s.Points!=null&&s.Points.Length>1).ToList();
   if(list.Count==0){Draw.Wrap(g,EmptyText,Theme.Ui(12.5),new Rectangle(pad,head,Math.Max(10,Width-2*pad),Math.Max(10,Height-head)),Theme.Text3);return;}
   if(list.Count>1){int lx=pad,ly=head-Theme.S(4);foreach(var s in list){int lw=Draw.Width(s.Name,Theme.Ui(11))+Theme.S(26);if(lx+lw>Width-pad){lx=pad;ly+=Theme.S(16);}Draw.Fill(g,new Rectangle(lx,ly+Theme.S(6),Theme.S(10),Theme.S(3)),s.Tint);Draw.Text(g,s.Name,Theme.Ui(11),new Rectangle(lx+Theme.S(14),ly,lw,Theme.S(16)),Theme.Text2);lx+=lw;}head=ly+Theme.S(20);}
   int axis=Theme.S(66),foot=Theme.S(20),x0=pad,w=Math.Max(10,Width-axis-x0),h=Math.Max(10,Height-head-foot-Theme.S(4));
   long a=list.Min(s=>s.Points[0].Key.Ticks),b=list.Max(s=>s.Points.Last().Key.Ticks);double hi=list.Max(s=>s.Points.Max(p=>p.Value)),lo=list.Min(s=>s.Points.Min(p=>p.Value));if(Base.HasValue){hi=Math.Max(hi,Base.Value);lo=Math.Min(lo,Base.Value);}
   if(b<=a)b=a+1;if(hi-lo<Math.Abs(hi)*1e-4+1e-9){hi+=Math.Max(.5,Math.Abs(hi)*.01);lo-=Math.Max(.5,Math.Abs(lo)*.01);}double gap=(hi-lo)*.08;hi+=gap;lo-=gap;
   Func<DateTime,float> X=t=>x0+(float)((double)(t.Ticks-a)/(b-a)*(w-1));Func<double,float> Y=v=>head+(float)((hi-v)/(hi-lo)*h);
   int rows=Math.Max(2,h/Theme.S(44));for(int i=0;i<=rows;i++){double v=lo+(hi-lo)*i/rows;int y=(int)Y(v);Draw.LineH(g,x0,y,w,Theme.Border);Draw.Text(g,Format(v),Theme.Ui(11.5),new Rectangle(x0+w+Theme.S(6),y-Theme.S(8),axis-Theme.S(8),Theme.S(16)),Theme.Text3);}
   if(Base.HasValue)g.DrawLine(Theme.Pen(Theme.Text3,10,true),x0,Y(Base.Value),x0+w,Y(Base.Value));var span=new TimeSpan(b-a);string when=span.TotalHours<=36?"HH:mm":"dd/MM";int marks=Math.Max(2,w/Theme.S(110));for(int i=0;i<=marks;i++){int x=x0+w*i/marks;string s=new DateTime(a+(b-a)/marks*i,DateTimeKind.Utc).ToLocalTime().ToString(when);Draw.Text(g,s,Theme.Ui(11),new Rectangle(i==0?x0:i==marks?x-Theme.S(60):x-Theme.S(30),Height-foot,Theme.S(60),foot),Theme.Text3,i==0?0:i==marks?2:1);}
   g.SmoothingMode=SmoothingMode.AntiAlias;foreach(var s in list){var pts=Thin(s.Points,w).Select(p=>new PointF(X(p.Key),Y(p.Value))).ToArray();if(pts.Length<2)continue;if(s.Area){var poly=pts.Concat(new[]{new PointF(pts.Last().X,head+h),new PointF(pts[0].X,head+h)}).ToArray();g.FillPolygon(Theme.Brush(Theme.Mix(s.Tint,Theme.Panel,.09)),poly);}g.DrawLines(Theme.Pen(s.Tint,15),pts);}g.SmoothingMode=SmoothingMode.None;
   if(mouse.X>=x0&&mouse.X<x0+w&&mouse.Y>=head){var at=new DateTime(a+(long)((double)(mouse.X-x0)/w*(b-a)),DateTimeKind.Utc);Draw.LineV(g,mouse.X,head,h,Theme.Text3);var read=new List<KeyValuePair<LineSeries,KeyValuePair<DateTime,double>>>();foreach(var s in list){var p=s.Points.Where(q=>q.Key<=at).DefaultIfEmpty(s.Points[0]).Last();if(p.Key<=at)read.Add(new KeyValuePair<LineSeries,KeyValuePair<DateTime,double>>(s,p));}
    int bw=Theme.S(196),row=Theme.S(17),bh=row*(read.Count+1)+Theme.S(12),bx=mouse.X+Theme.S(12);if(bx+bw>x0+w)bx=mouse.X-bw-Theme.S(12);int by=Math.Max(0,Math.Min(Height-bh,mouse.Y-bh/2));Draw.Box(g,new Rectangle(bx,by,bw,bh),Theme.Over,Theme.BorderStrong);Draw.Text(g,at.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),Theme.Ui(11),new Rectangle(bx+Theme.S(8),by+Theme.S(5),bw,row),Theme.Text3);
    int y=by+Theme.S(5)+row;foreach(var r in read){Draw.Dot(g,(int)X(r.Value.Key)-Theme.S(3),(int)Y(r.Value.Value)-Theme.S(3),Theme.S(6),r.Key.Tint);Draw.Fill(g,new Rectangle(bx+Theme.S(8),y+Theme.S(7),Theme.S(8),Theme.S(3)),r.Key.Tint);Draw.Text(g,r.Key.Name,Theme.Ui(11.5),new Rectangle(bx+Theme.S(21),y,bw-Theme.S(95),row),Theme.Text2);Draw.Text(g,Format(r.Value.Value),Theme.Ui(12,true),new Rectangle(bx+bw-Theme.S(88),y,Theme.S(80),row),Theme.Text,2);y+=row;}}
   if(Note.Length>0)Draw.Text(g,Note,Theme.Ui(11),new Rectangle(Width/2,0,Width/2-pad,Theme.S(40)),Theme.Text3,2);
  }
  // At most two points per pixel: the lowest and the highest, so that no fall disappears.
  static IEnumerable<KeyValuePair<DateTime,double>> Thin(KeyValuePair<DateTime,double>[] p,int width){
   if(p.Length<=width*2)return p;var list=new List<KeyValuePair<DateTime,double>>();double size=(double)p.Length/width;for(int i=0;i<width;i++){int from=(int)(i*size),to=Math.Max(from+1,(int)((i+1)*size));int lo=from,hi=from;for(int k=from;k<to&&k<p.Length;k++){if(p[k].Value<p[lo].Value)lo=k;if(p[k].Value>p[hi].Value)hi=k;}list.Add(p[Math.Min(lo,hi)]);if(lo!=hi)list.Add(p[Math.Max(lo,hi)]);}return list;
  }
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);mouse=e.Location;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);mouse=new Point(-1,-1);Invalidate();}
 }

 public sealed class BarItem {public string Label;public double? Value;public string Text;public int N;public Tip Tip;public Color? Tint;}
 // One bar per group. The number of samples is always visible; small samples are drawn hollow.
 public sealed class BarChart:Surface {
  public List<BarItem> Items=new List<BarItem>();public string Title="",Note="",EmptyText="Sem operações encerradas";public int Enough=20;public bool Counted=true; // Counted: every bar tells its sample
  public BarChart(){Dock=DockStyle.Fill;}
  protected override void Render(Graphics g){
   int pad=Theme.S(Theme.Gutter),head=Theme.S(40);Draw.Text(g,Title,Theme.Ui(13,true),new Rectangle(pad,0,Width-2*pad,head),Theme.Text);int tw=Draw.Width(Title,Theme.Ui(13,true))+Theme.S(24);if(Note.Length>0)Draw.Text(g,Note,Theme.Ui(11),new Rectangle(pad+tw,0,Math.Max(0,Width-2*pad-tw),head),Theme.Text3,2);
   var list=Items.Where(i=>i.Value.HasValue).ToList();if(list.Count==0||Width<Theme.S(80)){Draw.Wrap(g,EmptyText,Theme.Ui(12.5),new Rectangle(pad,head,Math.Max(10,Width-2*pad),Math.Max(10,Height-head)),Theme.Text3);return;}
   int foot=Theme.S(Counted?40:26),h=Math.Max(10,Height-head-foot-Theme.S(16)),slot=Math.Max(1,(Width-2*pad)/list.Count),bar=Math.Min(Theme.S(26),Math.Max(3,slot*6/10));double hi=Math.Max(0,list.Max(i=>i.Value.Value)),lo=Math.Min(0,list.Min(i=>i.Value.Value));if(hi==lo)hi=1;int room=Math.Max(4,h-Theme.S(lo<0?26:12)),zero=head+Theme.S(12)+(int)(hi/(hi-lo)*room);
   Draw.LineH(g,pad,zero,Width-2*pad,Theme.BorderStrong);for(int i=0;i<list.Count;i++){var it=list[i];int x=pad+i*slot+(slot-bar)/2,len=(int)(Math.Abs(it.Value.Value)/(hi-lo)*room);bool up=it.Value>=0;var tint=it.Tint??(up?Theme.Green:Theme.Red);var box=new Rectangle(x,up?zero-len:zero+1,bar,Math.Max(2,len));
    // A small sample is a darker bar: it is there, and it does not weigh the same.
    var ink=it.N>=Enough?tint:Theme.Mix(tint,Theme.Panel,.7);if(Hot("b"+i))ink=Theme.Mix(Color.White,ink,.15);if(len>Theme.S(8)&&bar>=Theme.S(8)){Draw.Box(g,box,ink,null,3);Draw.Fill(g,new Rectangle(box.X,up?box.Bottom-Theme.S(4):box.Y,box.Width,Theme.S(4)),ink);}else Draw.Fill(g,box,ink);
    if(slot>=Theme.S(26)&&it.Text!=null)Draw.Text(g,it.Text,Theme.Ui(12),new Rectangle(x-(slot-bar)/2-Theme.S(4),up?box.Y-Theme.S(19):box.Bottom+Theme.S(2),slot+Theme.S(8),Theme.S(16)),Theme.Text,1);if(Counted&&slot>=Theme.S(34))Draw.Text(g,"n="+it.N,Theme.Ui(12),new Rectangle(pad+i*slot,Height-Theme.S(21),slot,Theme.S(16)),Theme.Text3,1);
    if(slot>=Theme.S(24)||i%Math.Max(1,Theme.S(30)/slot)==0)Draw.Text(g,slot>=Theme.S(40)&&Draw.Width(it.Label,Theme.Ui(12))>slot?it.Label.Split(' ')[0]:it.Label,Theme.Ui(12),new Rectangle(pad+i*slot-(slot<Theme.S(24)?Theme.S(6):0),Height-Theme.S(Counted?37:23),Math.Max(slot-2,Theme.S(28)),Theme.S(16)),Theme.Text2,1);
    var tip=it.Tip??new Tip(it.Label+"  "+it.Text).Row("Amostra",it.N+" operações");Hit(new Rectangle(pad+i*slot,head,slot,Height-head),"b"+i,null,()=>tip);}
  }
 }

 // The two parts of the captures that the replay compares, in the width that each one really has.
 public sealed class ReplaySplit:Surface {
  string first,last;public ReplaySplit(){Dock=DockStyle.Top;Height=0;BackColor=Theme.Bg;AccessibleName="Partes do replay";}
  public void Set(string a,string b){first=a;last=b;int h=a==null?0:Theme.S(64);if(Height!=h)Height=h;Invalidate();}
  protected override void Render(Graphics g){
   if(first==null)return;int x=Theme.S(Theme.Gutter),w=Width-2*x,left=(int)(w*.7),h=Theme.S(52);foreach(var p in new[]{new{X=x,W=left-Theme.S(3),T="70% iniciais",D=first,On=true},new{X=x+left,W=w-left,T="30% finais, também com estresse",D=last,On=false}}){Draw.Box(g,new Rectangle(p.X,0,p.W,h),p.On?Theme.Selected:Theme.BgAlt,null,8);Draw.Text(g,p.T,Theme.Ui(13,true),new Rectangle(p.X+Theme.S(14),Theme.S(7),p.W-Theme.S(20),Theme.S(20)),Theme.Text);Draw.Text(g,p.D,Theme.Ui(12),new Rectangle(p.X+Theme.S(14),Theme.S(27),p.W-Theme.S(20),Theme.S(18)),Theme.Text3);}
  }
 }

 // A title and lines of label and value. In a line, Ok = true is a gain, false a loss and null has no side.
 public sealed class FactPanel:RowBoard {
  readonly string title;string note="";CheckLine[] lines=new CheckLine[0];public FactPanel(string name){title=name;AccessibleName=name;}
  public void Set(string text,params CheckLine[] list){note=text;lines=list;Invalidate();}
  protected override void Step(int by){scroll.Jump(scroll.Offset+by*Theme.S(26));}
  protected override void Render(Graphics g){
   int head=Theme.S(46),h=Theme.S(26),x=Theme.S(Theme.Gutter),w=Width-2*x;scroll.View=new Rectangle(0,head,Width,Math.Max(1,Height-head));scroll.Content=lines.Length*h+Theme.S(8);scroll.Clamp();int y=head-scroll.Offset;
   for(int i=0;i<lines.Length;i++,y+=h){var l=lines[i];if(y+h<head||y>Height)continue;int vw=Math.Min(w/2,Draw.Width(l.Detail,Theme.Ui(13))+2);Draw.Text(g,l.Label,Theme.Ui(13),new Rectangle(x,y,w-vw-Theme.S(8),h),Theme.Text2);Draw.Text(g,l.Detail,Theme.Ui(13),new Rectangle(x+w-vw,y,vw,h),l.Ok==true?Theme.Green:l.Ok==false?Theme.Red:l.Detail==Fmt.None?Theme.Text3:Theme.Text,2);string full=l.Label;if(Draw.Width(l.Label,Theme.Ui(13))>w-vw-Theme.S(8))Hit(new Rectangle(x,y,w,h),"l"+i,null,()=>new Tip(full));}
   if(lines.Length==0)Draw.Wrap(g,"Sem resultado. Execute o replay.",Theme.Ui(13),new Rectangle(x,head,w,Theme.S(40)),Theme.Text3);Cover(g,head);int tw=Draw.Width(title,Theme.Ui(13,true))+Theme.S(10);Draw.Text(g,title,Theme.Ui(13,true),new Rectangle(x,Theme.S(10),w,Theme.S(28)),Theme.Text);Draw.Text(g,note,Theme.Ui(12),new Rectangle(x+tw,Theme.S(10),Math.Max(0,w-tw),Theme.S(28)),Theme.Text3,2);scroll.Paint(g);
  }
 }

 // Transfers of the sample between the pool or the creator and wallets.
 public sealed class TransferMap:Surface {
  public Token Token;public Action<string> Copy;
  public TransferMap(){Dock=DockStyle.Fill;}
  protected override void Render(Graphics g){
   var t=Token;if(t==null||t.Links==null||!t.RecentChain||t.Links.Count==0){Draw.Text(g,"Sem transferências recentes verificadas. Use Atualizar evidências.",Theme.Ui(13),ClientRectangle,Theme.Text3,1);return;}
   Draw.Text(g,"Raio = número de transferências na amostra, não é saldo. Mesma origem não prova relação entre carteiras.",Theme.Ui(11.5),new Rectangle(Theme.S(Theme.Gutter),0,Width-Theme.S(40),Theme.S(28)),Theme.Text3);
   var groups=t.Links.GroupBy(x=>x.Wallet).OrderByDescending(x=>x.Count()).Take(20).ToArray();int cx=Width/2,cy=Height/2+Theme.S(10);var pool=new Point(cx-Theme.S(60),cy);var maker=new Point(cx+Theme.S(60),cy);g.SmoothingMode=SmoothingMode.AntiAlias;
   var at=new Point[groups.Length];for(int i=0;i<groups.Length;i++){double a=i*2*Math.PI/groups.Length-.3;at[i]=new Point((int)(cx+Width*.38*Math.Cos(a)),(int)(cy+(Height-Theme.S(100))*.46*Math.Sin(a)));foreach(var o in groups[i].Select(v=>v.Origin).Distinct())g.DrawLine(Theme.Pen(Theme.Mix(o=="Pool"?Theme.Blue:Theme.Ivory,Theme.Panel,.45),12),o=="Pool"?pool:maker,at[i]);}
   g.SmoothingMode=SmoothingMode.None;foreach(var n in new[]{new{P=pool,L="Pool",C=Theme.Blue},new{P=maker,L="Criador",C=Theme.Ivory}}){var box=new Rectangle(n.P.X-Theme.S(32),n.P.Y-Theme.S(13),Theme.S(64),Theme.S(26));Draw.Box(g,box,Theme.Card,n.C);Draw.Text(g,n.L,Theme.Ui(12,true),box,n.C,1);}
   for(int i=0;i<groups.Length;i++){var w=groups[i];int r=Theme.S(Math.Min(15,5+w.Count()));bool both=w.Select(v=>v.Origin).Distinct().Count()>1;Draw.Dot(g,at[i].X-r,at[i].Y-r,2*r,both?Theme.Purple:Hot(w.Key)?Theme.Text:Theme.Text3);Draw.Text(g,Fmt.Short(w.Key),Theme.Ui(11),new Rectangle(at[i].X-Theme.S(50),at[i].Y+r,Theme.S(100),Theme.S(16)),Theme.Text2,1);string wallet=w.Key;int n=w.Count();string from=string.Join(" e ",w.Select(v=>v.Origin).Distinct());
    Hit(new Rectangle(at[i].X-r,at[i].Y-r,2*r,2*r+Theme.S(16)),wallet,()=>{if(Copy!=null)Copy(wallet);},()=>new Tip(wallet,both?"Recebeu do pool e do criador. É um indício, não uma prova.":"Clique copia o endereço.").Row("Transferências",n.ToString()).Row("Origem",from));}
  }
 }
}
