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

  static readonly Color[] Tints={Theme.Blue,Theme.Purple,Theme.Cyan,Theme.Green,Theme.Amber,Color.FromArgb(244,114,182),Color.FromArgb(251,146,60),Color.FromArgb(129,140,248)};
  // Initials and color come from the contract, so the same token always looks the same.
  public static void Paint(Graphics g,Bitmap picture,string symbol,string address,Rectangle box){
   if(g==null)return;
   if(picture!=null){
    var old=g.Save();using(var p=Draw.Round(box,Theme.S(6))){g.SetClip(p,CombineMode.Intersect);g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(picture,box);}g.Restore(old);Draw.Box(g,box,Color.Transparent,Theme.BorderStrong);return;
   }
   int hash=0;foreach(char c in address??"")hash=(hash*31+c)&0x7fffffff;var tint=Tints[hash%Tints.Length];
   Draw.Box(g,box,Theme.Mix(tint,Theme.Card,.2),Theme.Mix(tint,Theme.Card,.45));
   string text=new string((symbol??"").Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();if(text.Length==0)text="?";
   Draw.Text(g,text,Theme.Ui(Math.Max(10,box.Height/Theme.Scale*.36),true),box,Theme.Mix(tint,Color.White,.6),1);
  }
 }
}
