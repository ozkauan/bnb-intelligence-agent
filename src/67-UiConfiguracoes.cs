using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One setting: what it is on the left, with one line that explains it, and its control on the right.
 public sealed class SettingRow:Panel {
  readonly string label;readonly Func<string> note;readonly Control[] tools;
  public SettingRow(string text,Func<string> explain,params Control[] right){
   label=text;note=explain??(()=>"");tools=right;BackColor=Theme.Bg;Margin=new Padding(0);DoubleBuffered=true;ResizeRedraw=true;foreach(var c in right){c.Margin=new Padding(0);var t=c as Toggle;if(t!=null){t.Bare=true;Cursor=Cursors.Hand;}else if(string.IsNullOrEmpty(c.AccessibleDescription))c.AccessibleDescription=text;Controls.Add(c);}
  }
  public SettingRow(string text,string explain,params Control[] right):this(text,()=>explain,right){}
  int Room{get{return Math.Max(Theme.S(80),Width-tools.Sum(c=>c.Width+Theme.S(8))-Theme.S(16));}}
  int NoteHeight(int room){string s=note();return s.Length==0?0:Draw.WrapHeight(s,Theme.Ui(12),room);}
  public int Measure(int width){Width=width;int room=Room;return Math.Max(Theme.S(56),Draw.WrapHeight(label,Theme.Ui(13,true),room)+NoteHeight(room)+Theme.S(22));}
  protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);if(tools==null)return;int x=Width;foreach(var c in tools.Reverse()){x-=c.Width;c.Location=new Point(x,(Height-c.Height)/2);x-=Theme.S(8);}}
  protected override void OnClick(EventArgs e){base.OnClick(e);var t=tools.Length==1?tools[0] as Toggle:null;if(t!=null&&t.Enabled)t.Checked=!t.Checked;}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;int room=Room,a=Draw.WrapHeight(label,Theme.Ui(13,true),room),b=NoteHeight(room),y=(Height-a-b-(b>0?Theme.S(2):0))/2;Draw.Wrap(g,label,Theme.Ui(13,true),new Rectangle(0,y,room,a+2),Theme.Text);if(b>0)Draw.Wrap(g,note(),Theme.Ui(12),new Rectangle(0,y+a+Theme.S(2),room,b+2),Theme.Text3);Draw.LineH(g,0,Height-1,Width,Theme.Border);
  }
 }

 public sealed class SettingGroup:Panel {
  readonly string title,note;readonly SettingRow[] rows;
  public SettingGroup(string name,string text,params SettingRow[] list){title=name;note=text;rows=list;BackColor=Theme.Bg;Margin=new Padding(0);DoubleBuffered=true;ResizeRedraw=true;Controls.AddRange(list);}
  int Head(int width){return Theme.S(34)+(note.Length==0?0:Draw.WrapHeight(note,Theme.Ui(12.5),width)+Theme.S(6));}
  // Places the rows for this width and tells the height that they need.
  public int Fit(int width){int y=Head(width);foreach(var r in rows){int h=r.Measure(width);r.SetBounds(0,y,width,h);y+=h;}return y+Theme.S(26);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;Draw.Text(g,title,Theme.Ui(15,true),new Rectangle(0,Theme.S(4),Width,Theme.S(26)),Theme.Text);if(note.Length>0)Draw.Wrap(g,note,Theme.Ui(12.5),new Rectangle(0,Theme.S(32),Width,Head(Width)-Theme.S(30)),Theme.Text3);}
 }

 // Groups in one, two or three columns, by the width of the window. What does not fit in the height is reached by scrolling, never cut.
 public sealed class SettingsPage:Panel {
  readonly SettingGroup[][] parts;int columns=1;bool busy;
  public SettingsPage(params SettingGroup[][] list){parts=list;Dock=DockStyle.Fill;BackColor=Theme.Bg;Margin=new Padding(0);AutoScroll=true;DoubleBuffered=true;ResizeRedraw=true;Theme.DarkScroll(this);foreach(var g in list.SelectMany(p=>p))Controls.Add(g);}
  public void Arrange(){if(!busy)PerformLayout();}
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);if(parts==null||busy||ClientSize.Width<Theme.S(120))return;busy=true;
   try{
    int gut=Theme.S(Theme.Gutter),w=Width-SystemInformation.VerticalScrollBarWidth;columns=w>=Theme.S(1480)?3:w>=Theme.S(820)?2:1;int cell=w/columns;var ends=new int[columns];for(int i=0;i<columns;i++)ends[i]=Theme.S(16);
    for(int p=0;p<parts.Length;p++)for(int k=0;k<parts[p].Length;k++){int c=p<columns?p:columns==2?k%2:0;var g=parts[p][k];int h=g.Fit(cell-2*gut);g.SetBounds(c*cell+gut+AutoScrollPosition.X,ends[c]+AutoScrollPosition.Y,cell-2*gut,h);ends[c]+=h;}
    var size=new Size(0,ends.Max());if(AutoScrollMinSize!=size)AutoScrollMinSize=size;Invalidate();
   }finally{busy=false;}
  }
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);int w=(Width-SystemInformation.VerticalScrollBarWidth)/columns;for(int i=1;i<columns;i++)Draw.LineV(e.Graphics,i*w,Theme.S(8),Height-Theme.S(16),Theme.Border);}
 }
}
