using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class TipRow {public string Label,Value;public Color? Tint;}
 // What the mouse shows over an indicator: meaning, calculation, source, age and reason of the alert.
 public sealed class Tip {
  public string Title,Body;public readonly List<TipRow> Rows=new List<TipRow>();
  public Tip(string title,string body=null){Title=title;Body=body;}
  public Tip Row(string label,string value,Color? tint=null){Rows.Add(new TipRow{Label=label,Value=value,Tint=tint});return this;}
 }
 public sealed class HitArea {public Rectangle Box;public string Id;public Action Click;public Func<Tip> Tip;public Action Menu;}

 // Double buffered control that draws everything itself. Areas registered during the last paint answer to the mouse,
 // so a click always acts on what was on the screen. The press and the release must hit the same id.
 public class Surface:Control {
  protected readonly List<HitArea> Hits=new List<HitArea>();protected string HotId,DownId;
  public Surface(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Opaque,true);
   BackColor=Theme.Panel;ForeColor=Theme.Text;Margin=new Padding(0);TabStop=false;
  }
  protected bool Hot(string id){return HotId==id;}
  protected HitArea Hit(Rectangle box,string id,Action click,Func<Tip> tip=null,Action menu=null){var h=new HitArea{Box=box,Id=id,Click=click,Tip=tip,Menu=menu};Hits.Add(h);return h;}
  protected HitArea Hit(Rectangle box,string id,Action click,string tip){return Hit(box,id,click,tip==null?(Func<Tip>)null:()=>new Tip(tip));}
  protected virtual HitArea Find(Point p){for(int i=Hits.Count-1;i>=0;i--)if(Hits[i].Box.Contains(p))return Hits[i];return null;}
  protected override void OnPaint(PaintEventArgs e){Hits.Clear();e.Graphics.Clear(BackColor);Render(e.Graphics);}
  protected virtual void Render(Graphics g){}
  protected virtual void HotChanged(){Invalidate();}
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);var h=Find(e.Location);string id=h==null?null:h.Id;
   if(id!=HotId){HotId=id;Cursor=h!=null&&h.Click!=null?Cursors.Hand:Cursors.Default;TipWindow.Request(this,h);HotChanged();}
  }
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);TipWindow.Dismiss();if(HotId!=null){HotId=null;HotChanged();}}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);TipWindow.Dismiss();var h=Find(e.Location);DownId=h==null?null:h.Id;}
  protected override void OnMouseUp(MouseEventArgs e){
   base.OnMouseUp(e);var h=Find(e.Location);bool same=h!=null&&h.Id==DownId;DownId=null;if(!same)return;
   if(e.Button==MouseButtons.Left&&h.Click!=null)Ui.Try(h.Click);else if(e.Button==MouseButtons.Right&&h.Menu!=null)Ui.Try(h.Menu);
  }
  // Used by the layout tests: every area registered by the last paint.
  internal IEnumerable<HitArea> Areas{get{return Hits;}}
 }

 public static class Ui {
  public static Action<Exception> Failure;
  public static void Try(Action action){try{action();}catch(Exception e){if(Failure==null)throw;Failure(e);}}
  public static int S(double v){return Theme.S(v);}
  public static Rectangle Inset(Rectangle r,int x,int y){return new Rectangle(r.X+x,r.Y+y,Math.Max(0,r.Width-2*x),Math.Max(0,r.Height-2*y));}
  public static ContextMenuStrip Menu(params ToolStripItem[] items){
   var m=new ContextMenuStrip{Renderer=new MenuPainter(),BackColor=Theme.Over,ForeColor=Theme.Text,Font=Theme.Ui(13),ShowImageMargin=true,ShowCheckMargin=false,Padding=Theme.Pad(4,6,4,6)};m.ImageScalingSize=new Size(S(14),S(14));
   Theme.RoundCorners(m);m.Items.AddRange(items);m.Closed+=delegate{if(m.IsHandleCreated)m.BeginInvoke((Action)m.Dispose);};return m;
  }
  public static ToolStripMenuItem Item(string text,Action click,bool on=false,bool enabled=true,string keys=null){
   var i=new ToolStripMenuItem(text){ForeColor=enabled?Theme.Text:Theme.Text3,Checked=on,Enabled=enabled,Padding=Theme.Pad(0,5,0,5),ShortcutKeyDisplayString=keys};i.Click+=delegate{Try(click);};return i;
  }
  // The short explanations of the native buttons, with the same look of the others.
  public static void Dress(ToolTip t){
   t.OwnerDraw=true;t.InitialDelay=380;t.Popup+=delegate(object s,PopupEventArgs e){string text=t.GetToolTip(e.AssociatedControl);int w=Math.Min(S(300),Draw.Width(text,Theme.Ui(12))+2);e.ToolTipSize=new Size(w+S(20),Draw.WrapHeight(text,Theme.Ui(12),w)+S(14));};
   t.Draw+=delegate(object s,DrawToolTipEventArgs e){Draw.Fill(e.Graphics,e.Bounds,Theme.Over);e.Graphics.DrawRectangle(Theme.Pen(Theme.BorderStrong),e.Bounds.X,e.Bounds.Y,e.Bounds.Width-1,e.Bounds.Height-1);Draw.Wrap(e.Graphics,e.ToolTipText,Theme.Ui(12),new Rectangle(e.Bounds.X+S(10),e.Bounds.Y+S(6),e.Bounds.Width-S(18),e.Bounds.Height-S(8)),Theme.Text);};
  }
  public static ToolStripItem Line(){return new ToolStripSeparator();}
  public static ToolStripItem Head(string text){return new ToolStripMenuItem(text){Enabled=false,ForeColor=Theme.Text3,Font=Theme.Ui(11,true)};}
  public static void Drop(Control owner,ContextMenuStrip menu,Rectangle at){menu.Show(owner,new Point(at.X,at.Bottom+S(4)));}
 }

 public sealed class MenuPainter:ToolStripProfessionalRenderer {
  public MenuPainter(){RoundedEdges=false;}
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Theme.Over);}
  protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){e.Graphics.DrawRectangle(Theme.Pen(Theme.BorderStrong),0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
  protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){Draw.LineH(e.Graphics,Theme.S(12),e.Item.Height/2,e.Item.Width-Theme.S(24),Theme.BorderStrong);}
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){if(e.Item.Selected&&e.Item.Enabled)Draw.Box(e.Graphics,new Rectangle(Theme.S(6),0,e.Item.Width-Theme.S(12),e.Item.Height),Theme.Pressed,null,8);}
  protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){Icons.Paint(e.Graphics,"check",Theme.S(13),(e.Item.Height-Theme.S(14))/2,14,Theme.Focus);}
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.ForeColor.ToArgb()==SystemColors.ControlText.ToArgb()?e.Item.Enabled?Theme.Text:Theme.Text3:e.Item.ForeColor;base.OnRenderItemText(e);}
  protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){e.ArrowColor=Theme.Text2;base.OnRenderArrow(e);}
 }

 // One floating explanation for the whole program. It never takes the focus and never receives clicks.
 public sealed class TipWindow:Form {
  static TipWindow current;static readonly Timer Delay=new Timer{Interval=380};static Control owner;static HitArea area;static bool wired;
  Tip tip;const int Wide=292;
  TipWindow(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;BackColor=Theme.Over;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Theme.RoundCorners(this);}
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x00000080|0x00000020|0x00000008;return p;}}
  public static void Request(Control from,HitArea h){
   Dismiss();if(h==null||h.Tip==null)return;
   if(!wired){wired=true;Delay.Tick+=delegate{Delay.Stop();Open();};}
   owner=from;area=h;Delay.Start();
  }
  public static void Dismiss(){Delay.Stop();if(current!=null&&current.Visible)current.Hide();}
  static void Open(){
   if(owner==null||owner.IsDisposed||!owner.Visible)return;var t=area.Tip();if(t==null)return;
   if(current==null||current.IsDisposed)current=new TipWindow();
   current.tip=t;current.Size=Measure(t);var at=owner.PointToScreen(new Point(area.Box.X,area.Box.Bottom+Theme.S(6)));var screen=Screen.FromControl(owner).WorkingArea;
   if(at.Y+current.Height>screen.Bottom)at.Y=owner.PointToScreen(area.Box.Location).Y-current.Height-Theme.S(6);
   at.X=Math.Max(screen.X+4,Math.Min(at.X,screen.Right-current.Width-4));current.Location=at;current.Show();current.Invalidate();
  }
  internal static Size Measure(Tip t){
   int pad=Theme.S(12),width=Theme.S(Wide);bool plain=t.Rows.Count==0&&t.Body==null;
   if(plain){int w=Draw.Width(t.Title,Theme.Ui(12));if(w<=width-2*pad)return new Size(w+2*Theme.S(10),Theme.S(28));return new Size(width,Draw.WrapHeight(t.Title,Theme.Ui(12),width-2*pad)+2*Theme.S(8));}
   int h=pad+Theme.S(20);if(t.Body!=null)h+=Draw.WrapHeight(t.Body,Theme.Ui(12),width-2*pad)+Theme.S(8);
   foreach(var r in t.Rows)h+=RowHeight(r,width-2*pad);return new Size(width,h+pad-Theme.S(2));
  }
  static int RowHeight(TipRow r,int width){return Math.Max(Theme.S(20),Draw.WrapHeight(r.Value,Theme.Ui(12),width-Theme.S(84))+Theme.S(4));}
  protected override void OnPaint(PaintEventArgs e){if(tip!=null)Paint(e.Graphics,tip,ClientRectangle);}
  internal static void Paint(Graphics g,Tip t,Rectangle box){
   Draw.Fill(g,box,Theme.Over);g.DrawRectangle(Theme.Pen(Theme.BorderStrong),box.X,box.Y,box.Width-1,box.Height-1);
   int pad=Theme.S(12),x=box.X+pad,y=box.Y+pad,w=box.Width-2*pad;
   if(t.Rows.Count==0&&t.Body==null){Draw.Wrap(g,t.Title,Theme.Ui(12),new Rectangle(box.X+Theme.S(10),box.Y+Theme.S(6),box.Width-Theme.S(16),box.Height-Theme.S(8)),Theme.Text);return;}
   Draw.Text(g,t.Title,Theme.Ui(13,true),new Rectangle(x,y,w,Theme.S(16)),Theme.Text);y+=Theme.S(20);
   if(t.Body!=null){int h=Draw.WrapHeight(t.Body,Theme.Ui(12),w);Draw.Wrap(g,t.Body,Theme.Ui(12),new Rectangle(x,y,w,h+Theme.S(2)),Theme.Text2);y+=h+Theme.S(8);}
   foreach(var r in t.Rows){int h=RowHeight(r,w);Draw.Text(g,r.Label,Theme.Ui(11),new Rectangle(x,y,Theme.S(80),Theme.S(16)),Theme.Text3);Draw.Wrap(g,r.Value,Theme.Ui(12),new Rectangle(x+Theme.S(84),y,w-Theme.S(84),h),r.Tint??Theme.Text);y+=h;}
  }
 }

 // Vertical scroll state with a thin bar, shared by the lists that draw themselves.
 public sealed class Scroller {
  readonly Control host;readonly Timer glide=new Timer{Interval=15};int target;int grab=-1;public int Offset,Content;public Rectangle View;public Action Changed;
  public Scroller(Control owner){
   host=owner;glide.Tick+=delegate{int left=target-Offset;if(Math.Abs(left)<=2){Offset=target;glide.Stop();}else Offset+=(int)(left*.45)+Math.Sign(left);Moved();};
   owner.Disposed+=delegate{glide.Dispose();};
  }
  public int Max{get{return Math.Max(0,Content-View.Height);}}
  public bool Dragging{get{return grab>=0;}}
  void Moved(){host.Invalidate();if(Changed!=null)Changed();}
  public void Clamp(){int o=Math.Max(0,Math.Min(Offset,Max));if(o!=Offset)Offset=o;if(!glide.Enabled)target=Offset;else target=Math.Max(0,Math.Min(target,Max));}
  public void Jump(int offset){glide.Stop();int o=Math.Max(0,Math.Min(offset,Max));target=o;if(o==Offset)return;Offset=o;Moved();}
  public void Wheel(int delta){
   int from=glide.Enabled?target:Offset;target=Math.Max(0,Math.Min(Max,from-delta*Theme.S(96)/120));
   if(Theme.Animations&&host.IsHandleCreated)glide.Start();else Jump(target);
  }
  Rectangle Thumb(){
   if(Max==0)return Rectangle.Empty;int h=Math.Max(Theme.S(28),(int)((long)View.Height*View.Height/Content)),y=View.Y+(int)((long)(View.Height-h)*Offset/Max),w=Theme.S(6);
   return new Rectangle(View.Right-w-Theme.S(2),y,w,h);
  }
  public void Paint(Graphics g){var t=Thumb();if(!t.IsEmpty)Draw.Box(g,t,Dragging?Theme.Text3:Theme.BorderStrong,null,3);}
  public bool Down(Point p){
   var t=Thumb();if(t.IsEmpty||p.X<t.X-Theme.S(4)||!View.Contains(p))return false;
   if(p.Y<t.Y||p.Y>t.Bottom){Jump(Offset+(p.Y<t.Y?-1:1)*View.Height);return true;}
   glide.Stop();grab=p.Y-t.Y;host.Invalidate();return true;
  }
  public bool Move(Point p){if(grab<0)return false;var t=Thumb();int room=View.Height-t.Height;if(room>0)Jump((int)((long)(p.Y-grab-View.Y)*Max/room));return true;}
  public bool Up(){if(grab<0)return false;grab=-1;host.Invalidate();return true;}
 }

 // Horizontal or vertical arrangement with dividers that can be dragged. Items take a fixed size or share what is left.
 public sealed class Deck:Panel {
  sealed class Slot {public Control Item;public double Weight;public int Size,Min;public bool Fixed;}
  readonly List<Slot> slots=new List<Slot>();readonly bool column;int gap;int drag=-1,start;Point origin;public Action Resized;public bool Locked;
  public Deck(bool vertical,int spacing=6){column=vertical;gap=spacing;DoubleBuffered=true;ResizeRedraw=true;BackColor=Theme.Bg;Dock=DockStyle.Fill;Margin=new Padding(0);}
  public Control Priority; // gets at least its minimum, taken from the others
  public Deck Add(Control c,double weight,int min=80){c.Dock=DockStyle.None;slots.Add(new Slot{Item=c,Weight=weight,Min=min});Controls.Add(c);return this;}
  public Deck AddFixed(Control c,int size,int min=0){c.Dock=DockStyle.None;slots.Add(new Slot{Item=c,Size=size,Min=min==0?size:min,Fixed=true});Controls.Add(c);return this;}
  public void Show(Control c,bool on){foreach(var s in slots)if(s.Item==c&&c.Visible!=on||s.Item==c&&hidden.Contains(c)==on){if(on)hidden.Remove(c);else hidden.Add(c);c.Visible=on;PerformLayout();return;}}
  readonly HashSet<Control> hidden=new HashSet<Control>(); // Control.Visible is false while the page is not on screen
  public bool Shown(Control c){return !hidden.Contains(c);}
  public double[] Weights{get{return slots.Select(s=>s.Weight).ToArray();}set{if(value!=null&&value.Length==slots.Count&&value.All(x=>x>=.05&&x<=20))for(int i=0;i<value.Length;i++)slots[i].Weight=value[i];PerformLayout();}}
  public int SizeOf(Control c){return slots.First(s=>s.Item==c).Size;}
  public void Resize(Control c,int size){var s=slots.First(x=>x.Item==c);if(s.Size==size)return;s.Size=size;PerformLayout();}
  // A floating part stays at the end, over the others, which keep all the room.
  Control floating;public Func<int> FloatTop;public void Float(Control c,bool on){var next=on?c:floating==c?null:floating;if(next==floating)return;floating=next;PerformLayout();}
  Slot[] Open(){return slots.Where(s=>!hidden.Contains(s.Item)&&s.Item!=floating).ToArray();}
  int Room{get{return column?ClientSize.Height:ClientSize.Width;}}
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);var open=Open();if(open.Length==0||Room<=0)return;int space=Theme.S(gap),left=Room-space*(open.Length-1);
   var size=new int[open.Length];double total=0;for(int i=0;i<open.Length;i++)if(open[i].Fixed){size[i]=Theme.S(open[i].Size);left-=size[i];}else total+=open[i].Weight;
   int rest=left,last=-1;for(int i=0;i<open.Length;i++)if(!open[i].Fixed){size[i]=Math.Max(0,(int)(left*open[i].Weight/total));rest-=size[i];last=i;}
   if(last>=0)size[last]=Math.Max(0,size[last]+rest);
   for(int i=0;i<open.Length;i++)if(open[i].Item==Priority){int missing=Theme.S(open[i].Min)-size[i];for(int j=0;j<open.Length&&missing>0;j++){if(j==i||open[j].Fixed)continue;int take=Math.Min(missing,Math.Max(0,size[j]-Theme.S(open[j].Min)));size[j]-=take;size[i]+=take;missing-=take;}}
   int at=0;for(int i=0;i<open.Length;i++){open[i].Item.Bounds=column?new Rectangle(0,at,ClientSize.Width,size[i]):new Rectangle(at,0,size[i],ClientSize.Height);at+=size[i]+space;}
   if(floating!=null&&Shown(floating)){int w=Math.Min(Room,Theme.S(SizeOf(floating))),top=FloatTop==null?0:FloatTop();floating.Bounds=column?new Rectangle(0,Room-w,ClientSize.Width,w):new Rectangle(Room-w,top,w,Math.Max(0,ClientSize.Height-top));floating.BringToFront();}Invalidate();
  }
  // The parts are told apart by one thin line in the middle of the space, which is also where the divider is dragged.
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var open=Open();for(int i=0;i<open.Length-1;i++){var b=open[i].Item.Bounds;int at=(column?b.Bottom:b.Right)+Theme.S(gap)/2;if(column)Draw.LineH(e.Graphics,0,at,Width,Theme.Border);else Draw.LineV(e.Graphics,at,0,Height,Theme.Border);}
  }
  int Divider(Point p){if(Locked)return -1;var open=Open();int v=column?p.Y:p.X;for(int i=0;i<open.Length-1;i++){var b=open[i].Item.Bounds;int end=column?b.Bottom:b.Right;if(v>=end-1&&v<=end+Theme.S(gap)+1&&!(open[i].Fixed&&open[i].Min==open[i].Size)&&!(open[i+1].Fixed&&open[i+1].Min==open[i+1].Size))return i;}return -1;}
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);if(drag<0){Cursor=Divider(e.Location)<0?Cursors.Default:column?Cursors.HSplit:Cursors.VSplit;return;}
   var open=Open();if(drag>=open.Length-1)return;var a=open[drag];var b=open[drag+1];int sa=column?a.Item.Height:a.Item.Width,sb=column?b.Item.Height:b.Item.Width,both=sa+sb;
   int next=Math.Max(Theme.S(a.Min),Math.Min(both-Theme.S(b.Min),start+(column?e.Y-origin.Y:e.X-origin.X)));if(both<Theme.S(a.Min)+Theme.S(b.Min)||next==sa)return;
   if(a.Fixed)a.Size=(int)Math.Round(next/Theme.Scale);if(b.Fixed)b.Size=(int)Math.Round((both-next)/Theme.Scale);
   if(!a.Fixed&&!b.Fixed){double w=a.Weight+b.Weight;a.Weight=w*next/both;b.Weight=w-a.Weight;}
   PerformLayout();
  }
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);drag=Divider(e.Location);if(drag>=0){origin=e.Location;var c=Open()[drag].Item;start=column?c.Height:c.Width;}}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(drag>=0&&Resized!=null)Resized();drag=-1;}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(drag<0)Cursor=Cursors.Default;}
 }
}
