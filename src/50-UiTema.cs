using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Design tokens. Every color, size and font of the interface comes from here; screens never create their own.
 // Sizes are logical pixels (96 dpi) converted by S(). See DESIGN-SYSTEM.md.
 public static class Theme {
  // Black and orange of ZIKAO. Panels sit on the background and are told apart by thin lines, not by boxes.
  public static readonly Color Bg=Hex(0x0B0706),BgAlt=Hex(0x15110F),Panel=Bg,Card=Hex(0x1C1816),Over=Hex(0x1F1B19),Hover=Hex(0x231F1D),Pressed=Hex(0x38322F),Selected=Hex(0x2C1A0D),Soft=Hex(0x3E210D);
  public static readonly Color Border=Hex(0x23201D),BorderStrong=Hex(0x312D2B),Track=Hex(0x4B4745);
  public static readonly Color Text=Hex(0xEEECEB),Text2=Hex(0xB5B0AD),Text3=Hex(0x979290),Off=Hex(0x706A67),Ivory=Hex(0xE3D5CB);
  // Gold is the orange of the actions (the name is older than the brand). Focus is the same orange, light enough to be read as text.
  public static readonly Color Gold=Hex(0xFE6B04),GoldHover=Hex(0xFE7F27),GoldDown=Hex(0xD05703),OnGold=Hex(0x0B0706),Focus=Hex(0xFE843D);
  // Meanings. A state is never told only by its color: there is always a sign, an icon or a word beside it.
  public static readonly Color Blue=Hex(0x7F9FDB),BlueText=Blue,Cyan=Blue,Green=Hex(0x5BEDC9),Red=Hex(0xEB4E75),Amber=Hex(0xFAEB66),Purple=Hex(0xAD85DA),Danger=Hex(0xD22B42),Caution=Hex(0x322D1A);
  // The simulation badge has a color of its own, that nothing else uses. ChainMark is only for the sign of BNB Chain.
  public static readonly Color Paper=Hex(0xC6BDA9),OnPaper=Hex(0x17150F),ChainMark=Hex(0xF0B90B);
  public const int Gutter=20;
  public static float Scale=1f;
  public static bool Animations=true;

  static Color Hex(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
  public static int S(double value){return (int)Math.Round(value*Scale);}
  public static Padding Pad(double left,double top,double right,double bottom){return new Padding(S(left),S(top),S(right),S(bottom));}
  // Opaque blend, so that text over it keeps ClearType.
  public static Color Mix(Color over,Color under,double amount){
   return Color.FromArgb(255,(int)(over.R*amount+under.R*(1-amount)),(int)(over.G*amount+under.G*(1-amount)),(int)(over.B*amount+under.B*(1-amount)));
  }

  // Segoe UI ships with Windows and its digits have equal width, so prices do not move the layout. Inter was discarded: its default digits do not.
  static readonly Dictionary<string,Font> Fonts=new Dictionary<string,Font>();
  static string mono;
  public static Font Ui(double size,bool strong=false){return Get(strong?"Segoe UI Semibold":"Segoe UI",size);}
  public static Font Mono(double size){
   if(mono==null){mono="Consolas";foreach(var name in new[]{"JetBrains Mono","Cascadia Mono"})using(var f=new Font(name,10))if(f.Name==name){mono=name;break;}}
   return Get(mono,size);
  }
  static Font Get(string family,double size){
   string key=family+"|"+size.ToString(CultureInfo.InvariantCulture)+"|"+Scale.ToString(CultureInfo.InvariantCulture);Font f;
   if(!Fonts.TryGetValue(key,out f)){f=new Font(family,(float)(size*Scale),FontStyle.Regular,GraphicsUnit.Pixel);Fonts[key]=f;}
   return f;
  }
  // Shared pens and brushes: created once per color and never disposed while the program runs.
  static readonly Dictionary<int,SolidBrush> Brushes=new Dictionary<int,SolidBrush>();
  static readonly Dictionary<long,Pen> Pens=new Dictionary<long,Pen>();
  public static SolidBrush Brush(Color c){SolidBrush b;int k=c.ToArgb();if(!Brushes.TryGetValue(k,out b))Brushes[k]=b=new SolidBrush(c);return b;}
  public static Pen Pen(Color c,int tenths=10,bool dash=false){
   Pen p;long k=((long)c.ToArgb()<<16)|(uint)(tenths<<1)|(dash?1u:0u);
   if(!Pens.TryGetValue(k,out p)){p=new Pen(c,Math.Max(1f,tenths/10f*Scale));if(dash)p.DashPattern=new[]{3f,2f};Pens[k]=p;}
   return p;
  }
  public static int CachedResources{get{return Fonts.Count+Brushes.Count+Pens.Count+Icons.Cached;}}

  [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
  [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]static extern int SetWindowTheme(IntPtr window,string app,string ids);
  // Called before the first window. The program has no manifest because the installed updater compiles it with fixed options.
  public static void Init(){
   try{SetProcessDPIAware();}catch(Exception){}
   try{using(var g=Graphics.FromHwnd(IntPtr.Zero))Scale=Math.Max(1f,g.DpiX/96f);}catch(Exception){Scale=1f;}
  }
  public static void DarkTitle(Form f){
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return;
   int on=1;try{if(DwmSetWindowAttribute(f.Handle,20,ref on,4)!=0)DwmSetWindowAttribute(f.Handle,19,ref on,4);}catch(Exception){}
  }
  // Rounded corners of the floating windows. Windows 11 draws them; older versions ignore the call and keep the corners square.
  public static void RoundCorners(Control c){
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return;
   EventHandler apply=delegate{int round=2;try{DwmSetWindowAttribute(c.Handle,33,ref round,4);}catch(Exception){}};
   if(c.IsHandleCreated)apply(c,EventArgs.Empty);c.HandleCreated+=apply;
  }
  // Dark native scroll bars (Windows 10 1809 or newer). Older versions ignore it and keep the light ones.
  public static void DarkScroll(Control c){
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return;
   EventHandler apply=delegate{try{SetWindowTheme(c.Handle,"DarkMode_Explorer",null);}catch(Exception){}};
   if(c.IsHandleCreated)apply(c,EventArgs.Empty);c.HandleCreated+=apply;
  }
 }

 // Number formats shared by every screen. A missing value is always "ND", never zero.
 public static class Fmt {
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  public const string None="ND";
  public static string Usd(double? n){
   if(!Known(n))return None;double v=Math.Abs(n.Value);string s=n<0?"-$":"$";
   if(v>=1e9)return s+(v/1e9).ToString("0.##",Inv)+"B";if(v>=1e6)return s+(v/1e6).ToString("0.##",Inv)+"M";
   if(v>=1e5)return s+(v/1e3).ToString("0",Inv)+"K";if(v>=1e3)return s+(v/1e3).ToString("0.#",Inv)+"K";
   return s+v.ToString(v>=100||v==0?"0":"0.00",Inv);
  }
  public static string Full(double? n){return Known(n)?n.Value.ToString("C2",CultureInfo.GetCultureInfo("en-US")):None;}
  public static string Signed(double? n){return !Known(n)?None:Math.Abs(n.Value)<.005?Money(0):(n>0?"+":"")+Money(n);}
  public static string Money(double? n){return !Known(n)?None:(n<0?"-$":"$")+Math.Abs(n.Value).ToString("#,0.00",Inv);}
  // Small prices use the terminal notation $0.0₄1234: the subscript counts the zeros after the point.
  public static string Price(double? n){
   if(!Known(n))return None;double v=n.Value;if(v==0)return "$0";if(v>=1000)return "$"+v.ToString("#,0.##",Inv);if(v>=1)return "$"+v.ToString("0.####",Inv);if(v<0)return Usd(n);
   int zeros=(int)Math.Floor(-Math.Log10(v));if(zeros<4)return "$"+v.ToString("0.######",Inv);
   var digits=(v*Math.Pow(10,zeros)).ToString("0.0000",Inv);if(digits.StartsWith("1",StringComparison.Ordinal)){zeros--;digits="0.1000";}
   var sub="";foreach(char c in zeros.ToString(Inv))sub+=(char)('\u2080'+(c-'0'));return "$0.0"+sub+digits.Substring(2);
  }
  public static string Count(double? n){return !Known(n)?None:n>=1e6?(n.Value/1e6).ToString("0.#",Inv)+"M":n>=1e4?(n.Value/1e3).ToString("0.#",Inv)+"K":n.Value.ToString("0",Inv);}
  public static string Pct(double? n,int digits=1){return !Known(n)?None:n.Value.ToString(digits==0?"0":"0."+new string('#',digits),Inv)+"%";}
  public static string Change(double? n){return !Known(n)?None:(n>0?"+":"")+n.Value.ToString(Math.Abs(n.Value)>=100?"0":"0.0",Inv)+"%";}
  public static string Score(double? n){return !Known(n)?None:n.Value.ToString("0",Inv);}
  public static string Age(double? minutes){
   if(!Known(minutes)||minutes<0)return None;double m=minutes.Value;
   return m<1?"<1m":m<60?(int)m+"m":m<1440?(int)(m/60)+"h":m<43200?(int)(m/1440)+"d":m<525600?(int)(m/43200)+"mo":(int)(m/525600)+"a";
  }
  public static string Ago(DateTime utc){
   if(utc==DateTime.MinValue)return "nunca";double s=Math.Max(0,(DateTime.UtcNow-utc).TotalSeconds);
   return s<60?"há "+(int)s+"s":s<3600?"há "+(int)(s/60)+" min":s<86400?"há "+(int)(s/3600)+"h":"há "+(int)(s/86400)+"d";
  }
  public static string Span(TimeSpan t){return t.TotalDays>=1?(int)t.TotalDays+"d "+t.Hours+"h":t.TotalHours>=1?(int)t.TotalHours+"h "+t.Minutes.ToString("00")+"m":(int)t.TotalMinutes+"m "+t.Seconds.ToString("00")+"s";}
  public static string Short(string address){return string.IsNullOrEmpty(address)?None:address.Length<14?address:address.Substring(0,6)+"…"+address.Substring(address.Length-4);}
  public static bool Known(double? n){return n.HasValue&&!double.IsNaN(n.Value)&&!double.IsInfinity(n.Value);}
 }

 public static class Draw {
  const TextFormatFlags Base=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsClipping;
  // g may be null: the same layout code is then used only to measure and to find what is under the mouse.
  public static void Text(Graphics g,string text,Font font,Rectangle box,Color color,int align=0){
   if(g==null||string.IsNullOrEmpty(text)||box.Width<=0)return;
   TextRenderer.DrawText(g,text,font,box,color,Base|(align==1?TextFormatFlags.HorizontalCenter:align==2?TextFormatFlags.Right:TextFormatFlags.Left));
  }
  public static void Wrap(Graphics g,string text,Font font,Rectangle box,Color color){
   if(g!=null&&!string.IsNullOrEmpty(text))TextRenderer.DrawText(g,text,font,box,color,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsClipping);
  }
  static readonly Dictionary<Font,Dictionary<string,int>> Widths=new Dictionary<Font,Dictionary<string,int>>();static int measured;
  // Without a device, TextRenderer ignores NoPadding on Windows and every width comes out about 8 px too large.
  static readonly Graphics Ruler=Graphics.FromImage(new Bitmap(1,1));
  public static int Width(string text,Font font){
   if(string.IsNullOrEmpty(text))return 0;Dictionary<string,int> map;int w;
   if(!Widths.TryGetValue(font,out map))Widths[font]=map=new Dictionary<string,int>(StringComparer.Ordinal);
   if(map.TryGetValue(text,out w))return w;
   if(++measured>8000){foreach(var m in Widths.Values)m.Clear();measured=0;}
   w=TextRenderer.MeasureText(Ruler,text,font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width;map[text]=w;return w;
  }
  public static int WrapHeight(string text,Font font,int width){
   return string.IsNullOrEmpty(text)?0:TextRenderer.MeasureText(Ruler,text,font,new Size(Math.Max(1,width),int.MaxValue),TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak).Height;
  }
  public static GraphicsPath Round(Rectangle r,int radius){
   var p=new GraphicsPath();int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<2){p.AddRectangle(r);return p;}
   p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
  }
  public static void Box(Graphics g,Rectangle r,Color fill,Color? border=null,double radius=8,bool dash=false){
   if(g==null||r.Width<=1||r.Height<=1)return;
   var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var p=Round(new Rectangle(r.X,r.Y,r.Width-1,r.Height-1),Theme.S(radius))){
    if(fill.A>0)g.FillPath(Theme.Brush(fill),p);
    if(border.HasValue)g.DrawPath(Theme.Pen(border.Value,10,dash),p);
   }
   g.SmoothingMode=old;
  }
  public static void Fill(Graphics g,Rectangle r,Color c){if(g!=null&&r.Width>0&&r.Height>0)g.FillRectangle(Theme.Brush(c),r);}
  public static void LineH(Graphics g,int x,int y,int width,Color c){Fill(g,new Rectangle(x,y,width,1),c);}
  public static void LineV(Graphics g,int x,int y,int height,Color c){Fill(g,new Rectangle(x,y,1,height),c);}
  public static void Dot(Graphics g,int x,int y,int size,Color c){
   if(g==null)return;var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;g.FillEllipse(Theme.Brush(c),x,y,size,size);g.SmoothingMode=old;
  }
  // Sign of BNB Chain in the lists: a small diamond, not the logo of the network.
  public static void Diamond(Graphics g,Rectangle r){
   if(g==null)return;var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;float x=r.X,y=r.Y,w=r.Width,h=r.Height;
   g.FillPolygon(Theme.Brush(Theme.ChainMark),new[]{new PointF(x+w/2,y),new PointF(x+w,y+h/2),new PointF(x+w/2,y+h),new PointF(x,y+h/2)});g.SmoothingMode=old;
  }
  // Focus of the keyboard, the same in every control.
  public static void Ring(Graphics g,Rectangle r,double radius){
   if(g==null)return;var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Round(new Rectangle(r.X+1,r.Y+1,r.Width-3,r.Height-3),Theme.S(radius)))g.DrawPath(Theme.Pen(Theme.Focus,20),p);g.SmoothingMode=old;
  }
  public static void Bar(Graphics g,Rectangle r,double? percent,Color c){
   if(g==null)return;Box(g,r,Theme.Border,null,2);if(!Fmt.Known(percent))return;
   int w=(int)(r.Width*Math.Max(0,Math.Min(100,percent.Value))/100);if(w>1)Box(g,new Rectangle(r.X,r.Y,Math.Max(w,r.Height),r.Height),c,null,2);
  }
 }
}
