using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 // Navigation is provided by the custom sidebar, keeping the original tab pages and actions.
 public class DeckTabs:TabControl {
  protected override void WndProc(ref Message m){
   if(m.Msg==0x1328&&!DesignMode){m.Result=(IntPtr)1;return;}
   base.WndProc(ref m);
  }
 }
 // Dashboard-only animation: rotating arc while work is actually in flight;
 // soft heartbeat when enabled and waiting. Static on pause or error.
 public sealed class ActivityLamp:Control {
  Color tint=Color.FromArgb(124,144,165);int animation=0;float angle=0;
  public ActivityLamp(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);Size=new Size(38,38);BackColor=Color.Transparent;TabStop=false;AccessibleName="Indicador de atividade";}
  public void Frame(Color color,int mode){bool changed=tint!=color||animation!=mode;tint=color;animation=mode;if(animation!=0)angle=(angle+(animation==2?18f:9f))%360f;if(changed||animation!=0)Invalidate();}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;float x=Width/2f,y=Height/2f,r=Math.Min(Width,Height)*.35f;var ring=new RectangleF(x-r,y-r,r*2,r*2);
   using(var pen=new Pen(Color.FromArgb(45,tint),2))g.DrawEllipse(pen,ring);
   if(animation==2){using(var pen=new Pen(tint,3)){pen.StartCap=System.Drawing.Drawing2D.LineCap.Round;pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;g.DrawArc(pen,ring,angle,110);}}
   else if(animation==1){int alpha=45+(int)(60*(1+Math.Sin(angle*Math.PI/180)));using(var brush=new SolidBrush(Color.FromArgb(alpha,tint)))g.FillEllipse(brush,ring);}
   using(var brush=new SolidBrush(tint))g.FillEllipse(brush,x-4.5f,y-4.5f,9,9);
  }
 }
}
