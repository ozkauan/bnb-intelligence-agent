using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;

using System.Windows.Forms;

namespace BNBIntelligence {
 // Token pictures published by DEX Screener. Two background downloads at a time, only for what is on the screen, and a bounded cache.
 // A picture that fails is never retried in a loop: the initials stay.
 public sealed class TokenImages:IDisposable {
  sealed class Entry {public Bitmap Picture;public DateTime Used,Failed;public bool Loading;}
  readonly Dictionary<string,Entry> cache=new Dictionary<string,Entry>(StringComparer.Ordinal);readonly LinkedList<string> waiting=new LinkedList<string>();readonly object gate=new object();
  readonly Control owner;int running;bool closed;public bool Enabled=true;public Action Arrived;
  public const int Limit=300,MaxBytes=2000000,Side=96;
  public TokenImages(Control window){owner=window;}
  public int Count{get{lock(gate)return cache.Count;}}
  public static bool Trusted(string url){Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&(u.Host=="cdn.dexscreener.com"||u.Host=="dd.dexscreener.com");}
  // Interface thread only. Returns null while the picture is not available.
  public Bitmap Get(string url){
   if(!Enabled||closed||!Trusted(url))return null;
   lock(gate){Entry e;if(!cache.TryGetValue(url,out e)){Trim();cache[url]=e=new Entry();}e.Used=DateTime.UtcNow;if(e.Picture!=null)return e.Picture;
    if(!e.Loading&&DateTime.UtcNow-e.Failed>TimeSpan.FromMinutes(15)){waiting.Remove(url);waiting.AddLast(url);while(waiting.Count>40)waiting.RemoveFirst();Pump();}return null;}
  }
  // Scrolling away cancels what has not started yet.
  public void Forget(){lock(gate)waiting.Clear();}
  void Trim(){
   if(cache.Count<Limit)return;foreach(var x in cache.Where(x=>!x.Value.Loading).OrderBy(x=>x.Value.Used).Take(Limit/5).ToArray()){cache.Remove(x.Key);if(x.Value.Picture!=null)x.Value.Picture.Dispose();}
  }
  void Pump(){while(running<2&&waiting.Count>0){string url=waiting.Last.Value;waiting.RemoveLast();cache[url].Loading=true;running++;System.Threading.ThreadPool.QueueUserWorkItem(delegate{Load(url);});}}
  void Load(string url){
   Bitmap ready=null;try{ready=Download(url);}catch(Exception){}
   lock(gate){running--;Entry e;if(closed||!cache.TryGetValue(url,out e)){if(ready!=null)ready.Dispose();return;}e.Loading=false;if(ready==null)e.Failed=DateTime.UtcNow;else e.Picture=ready;Pump();}
   if(ready!=null&&Arrived!=null)try{if(owner.IsHandleCreated)owner.BeginInvoke(Arrived);}catch(InvalidOperationException){}
  }
  static Bitmap Download(string url){
   var r=(HttpWebRequest)WebRequest.Create(url);r.Timeout=r.ReadWriteTimeout=8000;r.AllowAutoRedirect=false;r.Accept="image/png,image/jpeg";r.UserAgent="BNB-Intelligence-Research/1.0";
   using(var answer=r.GetResponse())using(var stream=answer.GetResponseStream())using(var data=new MemoryStream()){
    var block=new byte[16384];int n;while((n=stream.Read(block,0,block.Length))>0){data.Write(block,0,n);if(data.Length>MaxBytes)throw new InvalidDataException();}
    data.Position=0;return Shrink(data);
   }
  }
  internal static Bitmap Shrink(Stream data){
   using(var full=Image.FromStream(data,false,false)){
    if(full.Width<1||full.Height<1||(long)full.Width*full.Height>16000000)throw new InvalidDataException();
    var b=new Bitmap(Side,Side);int cut=Math.Min(full.Width,full.Height);
    using(var g=Graphics.FromImage(b)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(full,new Rectangle(0,0,Side,Side),(full.Width-cut)/2,(full.Height-cut)/2,cut,cut,GraphicsUnit.Pixel);}return b;
   }
  }
  public void Dispose(){lock(gate){closed=true;waiting.Clear();foreach(var e in cache.Values)if(e.Picture!=null)e.Picture.Dispose();cache.Clear();}}

  static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
  static readonly Color[] Tints={C(0x5B4636),C(0x3F5566),C(0x5A4A6B),C(0x4A5D46),C(0x6A4650),C(0x4D5A5E),C(0x66583A),C(0x574F63)},Inks={C(0xF0D9C4),C(0xCFE0EE),C(0xDDD0EE),C(0xD3E6CC),C(0xF2D2DA),C(0xD3E2E5),C(0xEFE2BD),C(0xDED7EA)};
  // Round picture, or the initials. Initials and color come from the contract, so the same token always looks the same.
  public static void Paint(Graphics g,Image picture,string symbol,string address,Rectangle box){
   if(g==null||box.Width<2)return;var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
   if(picture!=null){
    using(var b=new TextureBrush(picture,WrapMode.TileFlipXY)){b.TranslateTransform(box.X,box.Y);b.ScaleTransform((float)box.Width/picture.Width,(float)box.Height/picture.Height);var how=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.FillEllipse(b,box.X,box.Y,box.Width-1,box.Height-1);g.InterpolationMode=how;}
    g.SmoothingMode=old;return;
   }
   int hash=0;foreach(char c in address??"")hash=(hash*31+c)&0x7fffffff;int n=hash%Tints.Length;g.FillEllipse(Theme.Brush(Tints[n]),box.X,box.Y,box.Width-1,box.Height-1);g.SmoothingMode=old;
   string text=new string((symbol??"").Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();if(text.Length==0)text="?";
   Draw.Text(g,text,Theme.Ui(Math.Round(Math.Max(9.5,box.Height/Theme.Scale*.34)*2)/2,true),box,Inks[n],1);
  }
  // The sign on the edge of the picture tells where the token trades: a check for a pool with migration confirmed in the contract, the diamond of BNB Chain for the others.
  // The ring is the progress of the launch curve, and appears only when the curve told it.
  public static void Mark(Graphics g,Rectangle box,bool migrated,double? curve,Color under,string chain=Chains.Bsc){
   if(g==null)return;var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
   if(Fmt.Known(curve)){int d=Theme.S(3);var r=new Rectangle(box.X-d,box.Y-d,box.Width+2*d-1,box.Height+2*d-1);g.DrawEllipse(Theme.Pen(Theme.BorderStrong,20),r);float turn=(float)(360*Math.Max(0,Math.Min(100,curve.Value))/100);if(turn>0)g.DrawArc(Theme.Pen(Theme.Purple,20),r,-90,turn);}
   int s=Theme.S(15);var m=new Rectangle(box.Right-s+Theme.S(3),box.Bottom-s+Theme.S(2),s,s);g.FillEllipse(Theme.Brush(under),m);g.SmoothingMode=old;
   if(migrated)Icons.Paint(g,"check",m.X+Theme.S(2),m.Y+Theme.S(2),11,Theme.Text);else NetMarks.Paint(g,chain,new Rectangle(m.X+Theme.S(2),m.Y+Theme.S(2),Theme.S(11),Theme.S(11)));
  }
 }
}
