using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;

namespace BNBIntelligence {
 // The card of the ZIKAO model: the percentage first, waves in four tones, columns of data and the strip of the simulation.
 // Measures are the ones of the approved prototype for the square card. The vertical and the horizontal ones have a composition of their own.
 // Every number comes ready from CardData: nothing is calculated here but places on the picture.
 public static class ZikaoCard {
  // Everything in units of a card of 1080 on its shorter side.
  sealed class Plan {
   public float Edge,Title,Name,Logo,Chip,Head,Word,Label,Value,RowGap,Small,AfterChip,AfterWord,BeforeDates;public int Columns;public float Strip,Mark,MarkSide,MarkSmall;public bool Split;
  }
  static Plan Of(Size c,CardStyle s){
   if(c.Height>c.Width)return new Plan{Edge=84,Title=88,Name=42,Logo=140,Chip=42,Head=310,Word=92,Label=42,Value=62,RowGap=64,Small=38,AfterChip=30,AfterWord=92,BeforeDates=68,Columns=2,Strip=168,Mark=60,MarkSide=34,MarkSmall=31};
   if(c.Width>c.Height&&s.Side!=.5)return new Plan{Edge=90,Title=64,Name=33,Logo=124,Chip=31,Head=270,Word=72,Label=31,Value=44,RowGap=46,Small=29,AfterChip=18,AfterWord=0,BeforeDates=34,Columns=2,Strip=112,Mark=46,MarkSide=27,MarkSmall=24,Split=true};
   if(c.Width>c.Height)return new Plan{Edge=90,Title=64,Name=33,Logo=124,Chip=31,Head=230,Word=64,Label=29,Value=40,RowGap=30,Small=28,AfterChip=10,AfterWord=46,BeforeDates=32,Columns=6,Strip=112,Mark=46,MarkSide=27,MarkSmall=24};
   return new Plan{Edge=72,Title=56,Name=30,Logo=112,Chip=28,Head=190,Word=58,Label=26,Value=34,RowGap=28,Small=26,AfterChip=14,AfterWord=49,BeforeDates=29,Columns=3,Strip=112,Mark=46,MarkSide=27,MarkSmall=24};
  }
  static float Unit(Size c){return Math.Min(c.Width,c.Height)/1080f;}

  // ---- Texts, apart from the drawing, so that a test can read them.
  public static string Outcome(CardData d){return !d.Net.HasValue?"Sem resultado confirmado":d.Net>=.005?"Lucro":d.Net<=-.005?"Prejuízo":"Empate";}
  static string Percent(double? v){string t=Fmt.Change(v);return t=="-0.0%"||t=="+0.0%"?"0.0%":t;}
  // The percentage of a set of operations is its result over the money the wallets began with. Without that base the amount takes its place.
  public static double? Share(CardData d){var x=d.General;return x==null?d.Percent:x.Capital>0&&!x.Filtered?d.Net/x.Capital*100:null;}
  public static string Headline(CardData d,CardStyle s){var p=Share(d);return !d.Net.HasValue?Fmt.None:p.HasValue?Percent(p):s.HideMoney?Outcome(d):d.Cash(d.Net,true);}
  public static string Word(CardData d,CardStyle s){bool percent=Share(d).HasValue;return !d.Net.HasValue?Outcome(d):percent&&!s.HideMoney?Outcome(d)+"  "+d.Cash(d.Net,true):percent||!s.HideMoney?Outcome(d):"";}
  public static string Aside(CardData d,CardStyle s){var x=d.General;if(!d.Net.HasValue)return "";if(x==null)return d.Open?"estimado":"";return Share(d).HasValue?"sobre o capital inicial":x.Current?"com aberto estimado":"";}
  public static string Title(CardData d){return d.General!=null?d.General.Title:string.IsNullOrEmpty(d.Symbol)?"Token sem nome":d.Symbol;}
  public static string Under(CardData d,CardStyle s){
   if(d.General!=null)return d.General.Scope??"Carteira "+d.Wallet;string a=string.IsNullOrEmpty(d.Address)?"Contrato sem registro":Fmt.Short(d.Address);bool named=!string.IsNullOrEmpty(d.Name)&&!string.Equals(d.Name.Trim(),d.Symbol,StringComparison.OrdinalIgnoreCase);return !named?a:s.ShowAddress?d.Name.Trim()+"  ·  "+a:d.Name.Trim();
  }
  static string Count(int n,string one,string many){return n+" "+(n==1?one:many);}
  public static List<CardLine> Cells(CardData d,CardStyle s){
   var l=new List<CardLine>();Action<bool,string,string> add=(on,label,value)=>{if(on)l.Add(new CardLine{Label=label,Value=value});};Func<double?,bool,string> cash=(v,sign)=>s.HideMoney?"oculto":d.Cash(v,sign);var x=d.General;
   if(x!=null){
    add(true,"Realizado",cash(x.Realized,true));add(x.Current,x.Quarantined>0&&!x.LostQuarantine?"Aberto, sem quarentena":"Em aberto",cash(x.Unrealized,true));add(true,"Acertos",x.Closed==0||x.Missing!=null?Fmt.None:Fmt.Pct(100.0*x.Wins/x.Closed,0)+" ("+x.Wins+" de "+x.Closed+")");
    add(s.ShowNetwork&&(x.Wallets<2||d.Network!=x.Scope),d.Network.EndsWith(" redes",StringComparison.Ordinal)?"Consolidado":"Rede",d.Network);add(x.Quarantined>0,x.LostQuarantine?"Quarentena, como perda":"Em quarentena",Count(x.Quarantined,"posição","posições"));add(s.ShowTrades,"Operações",x.Missing!=null?Fmt.None:Count(d.Buys,"compra","compras")+", "+Count(d.Sells,"venda","vendas"));
    add(s.ShowStrategy&&x.Filtered&&x.Engine!=null,"Motor",x.Engine);add(s.ShowStrategy&&x.Filtered&&d.Strategy!=null,"Estratégia",d.Strategy);add(x.Wallets>1,"Carteiras",x.Wallets+" separadas");return l;
   }
   add(s.ShowBought,"Comprado",cash(d.Bought,false));add(s.ShowSold,d.Open?"Vendido (estimado)":"Vendido",cash(d.Sold,false));add(s.ShowDuration,d.Open?"Aberta há":"Duração",d.Minutes.HasValue?Fmt.Span(TimeSpan.FromMinutes(d.Minutes.Value)):Fmt.None);
   add(s.ShowStrategy,"Estratégia",Names.Label(d.Strategy));add(s.ShowNetwork,"Rede",d.Network);add(s.ShowTrades,"Transações",Count(d.Buys,"compra","compras")+", "+Count(d.Sells,"venda","vendas"));return l;
  }
  // The year appears only when it is not the one of the card, so that the line stays short.
  public static string Dates(CardData d){
   var now=(d.Open&&d.PricedAt.HasValue?d.PricedAt.Value:d.Taken).ToLocalTime();Func<DateTime?,string> at=t=>!t.HasValue?"sem registro":t.Value.ToLocalTime().ToString(t.Value.ToLocalTime().Year==now.Year||(now-t.Value.ToLocalTime()).TotalDays<60?"dd/MM HH:mm":"dd/MM/yyyy HH:mm");var x=d.General;
   if(x!=null)return (x.Days??x.Period)+(x.Current||x.Days==null||d.Moment==d.Taken?", valores de "+now.ToString("dd/MM HH:mm"):"")+(x.Warning==null?"":", "+x.Warning);
   return d.Open?"Aberta em "+at(d.From)+", valores de "+now.ToString("dd/MM HH:mm"):at(d.From)+" até "+at(d.To);
  }
  // The line of the dates. What makes a total incomplete is not a choice: it stays when the dates are off.
  public static string Line(CardData d,CardStyle s){string warn=d.General==null?null:d.General.Warning;return !s.ShowDates?(warn==null?null:char.ToUpper(warn[0])+warn.Substring(1)):Dates(d);}
  public static string Note(CardData d,CardStyle s){return d.Rate==null||s.HideMoney?null:"Registro em US$. "+d.Rate.Words;}

  // ---- Letters. Geist for what it has; Segoe UI, with the fallbacks of Windows, for a name in Chinese, an emoji or any other sign. Each thread has its own copy: the video is drawn outside the window.
  [ThreadStatic]static PrivateFontCollection plain,strong;[ThreadStatic]static bool tried;static readonly IntPtr[] Raw=new IntPtr[2];static readonly int[] Bytes=new int[2];
  static PrivateFontCollection Load(int i){
   lock(Raw)if(Raw[i]==IntPtr.Zero){var b=Convert.FromBase64String(i==0?CardFontData.Regular:CardFontData.Semibold);var p=Marshal.AllocHGlobal(b.Length);Marshal.Copy(b,0,p,b.Length);Bytes[i]=b.Length;Raw[i]=p;}
   var c=new PrivateFontCollection();c.AddMemoryFont(Raw[i],Bytes[i]);if(c.Families.Length==0)throw new ArgumentException("fonte do cartao");return c;
  }
  static bool Covered(string text){foreach(char ch in text)if(!(ch>=' '&&ch<='~'||ch>='\u00A1'&&ch<='\u00FF'&&ch!='\u00AD'||"ıŒœ–—‘’‚“”„•…‹›€™−".IndexOf(ch)>=0))return false;return true;}
  internal static bool OwnFont{get{if(!tried){tried=true;try{plain=Load(0);strong=Load(1);}catch(Exception){plain=strong=null;}}return strong!=null;}}
  // The drawing library of Mono shows empty boxes for a font kept in memory. Outside Windows, where only the tests run, the font is used if the system has it.
  static readonly bool Windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
  static Font Face(string text,bool bold,float size){
   size=Math.Max(1,size);if(!Windows)return new Font(Covered(text)?bold?"Zikao Card Semibold":"Zikao Card":bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel);if(Covered(text)&&OwnFont)return new Font((bold?strong:plain).Families[0],size,FontStyle.Regular,GraphicsUnit.Pixel);return new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel);
  }
  static StringFormat Line(int align){return new StringFormat(StringFormat.GenericTypographic){FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoClip,Trimming=StringTrimming.None,LineAlignment=StringAlignment.Center,Alignment=align==1?StringAlignment.Center:align==2?StringAlignment.Far:StringAlignment.Near};}
  static float Wide(Graphics g,string text,float size,bool bold,float track=0){if(string.IsNullOrEmpty(text))return 0;using(var f=Line(0))using(var font=Face(text,bold,size))return g.MeasureString(text,font,int.MaxValue,f).Width+track*size*(text.Length-1);}
  // The longest beginning that fits, with an ellipsis. A sign made of two characters is never cut in half.
  static string Cut(Graphics g,string text,float size,bool bold,float room){
   int low=0,high=text.Length;while(low<high){int mid=(low+high+1)/2;if(Wide(g,Head(text,mid)+"…",size,bold)<=room)low=mid;else high=mid-1;}return Head(text,low)+"…";
  }
  static string Head(string text,int n){if(n>0&&n<text.Length&&char.IsLowSurrogate(text[n]))n--;return text.Substring(0,n).TrimEnd();}
  // One line that shrinks to the space it has, and only then is cut with an ellipsis. Returns the width used.
  static float Write(Graphics g,string text,float size,bool bold,Color c,RectangleF box,int align=0,float track=0,float least=.62f){
   if(string.IsNullOrEmpty(text)||box.Width<1)return 0;text=text.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');float width=Wide(g,text,size,bold,track),used=width>box.Width?Math.Max(size*least,size*box.Width/width*.995f):size;
   if(track==0&&used>size*box.Width/width&&width>box.Width){text=Cut(g,text,used,bold,box.Width);width=Wide(g,text,used,bold)*size/used;}
   using(var f=Line(align))using(var font=Face(text,bold,used))using(var b=new SolidBrush(c)){
    if(track==0){g.DrawString(text,font,b,box,f);return Math.Min(width*used/size,box.Width);}
    // Closer letters for the big number. Each one is placed by the width of what comes before it, so the kerning of the font stays.
    float all=width*used/size,x=align==1?box.X+(box.Width-all)/2:align==2?box.Right-all:box.X;for(int i=0;i<text.Length;i++){float before=i==0?0:g.MeasureString(text.Substring(0,i),font,int.MaxValue,f).Width;g.DrawString(text[i].ToString(),font,b,new RectangleF(x+before+track*used*i,box.Y,used*3,box.Height),Near);}return all;
   }
  }
  [ThreadStatic]static StringFormat near;static StringFormat Near{get{return near??(near=Line(0));}}
  static void Smooth(Graphics g){g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;}

  // ---- Background
  public static void Waves(Graphics g,Size c,CardStyle s,bool covered){
   var t=s.Tones.Select(CardStyle.Read).ToArray();using(var b=new SolidBrush(t[0]))g.FillRectangle(b,-1,-1,c.Width+2,c.Height+2);if(covered)return;var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
   var waves=new[]{new{Y=.30,A=0.0,F=2.2},new{Y=.52,A=1.4,F=1.7},new{Y=.74,A=2.6,F=2.4}};
   for(int i=0;i<3;i++){const int steps=72;var p=new PointF[steps+3];for(int k=0;k<=steps;k++)p[k]=new PointF((float)(-2+(c.Width+4)*(double)k/steps),(float)(c.Height*(waves[i].Y+.035*Math.Sin((double)k/steps*Math.PI*waves[i].F+waves[i].A))));p[steps+1]=new PointF(c.Width+2,c.Height+2);p[steps+2]=new PointF(-2,c.Height+2);using(var b=new SolidBrush(t[i+1]))g.FillPolygon(b,p);}
   g.SmoothingMode=old;
  }

  // ---- Places. The result goes from the top to the bottom of the space between the name and the strip, by s.Height; s.Side is its alignment.
  sealed class Lay {public Plan P;public float K,Top,Full;public RectangleF Area;public int Rows,Columns;public bool Dates,Note;}
  static float CellHeight(Plan p){return p.Label*1.32f+p.Value*1.3f;}
  static Lay Arrange(Size c,CardData d,CardStyle s){
   float u=Unit(c),w=c.Width/u,h=c.Height/u;var p=Of(c,s);var l=new Lay{P=p,Dates=Line(d,s)!=null,Note=Note(d,s)!=null};int n=Cells(d,s).Count;l.Columns=p.Split?2:Math.Max(1,Math.Min(p.Columns,p.Columns==6?n:p.Columns));l.Rows=(n+l.Columns-1)/l.Columns;
   float top=p.Chip*1.95f+p.AfterChip+p.Head*1.12f+p.Word*1.25f;Func<float> grid=()=>l.Rows==0?0:l.Rows*CellHeight(p)+(l.Rows-1)*p.RowGap,tail=()=>(l.Dates?p.BeforeDates+p.Small*1.3f:0)+(l.Note?p.Small*(l.Dates?.5f:1.2f)+p.Small*1.15f:0),whole=()=>p.Split?Math.Max(top+tail(),grid()):top+(l.Rows>0?p.AfterWord+grid():0)+tail();float from=p.Edge+p.Logo+p.Edge*.28f,to=h-p.Strip-p.Edge*(p.Split||p.Columns==6?.62f:.98f);
   // The tall card has room to spare when it says little: the rows open up, instead of leaving a hole above the result.
   if(h>w){float gaps=(l.Rows>0?p.AfterWord+(l.Rows-1)*p.RowGap:0)+(l.Dates?p.BeforeDates:0),more=gaps>0?Math.Max(0,Math.Min(1,(to-from-whole())*.62f/gaps)):0;p.AfterWord*=1+more;p.RowGap*=1+more;p.BeforeDates*=1+more;}
   l.Full=whole();l.K=Math.Min(1,(to-from)/l.Full);l.Full*=l.K;l.Top=from+(to-from-l.Full)*(float)s.Height;l.Area=new RectangleF(p.Edge,l.Top,w-2*p.Edge,l.Full);return l;
  }
  // The part of the picture that can be dragged, in pixels.
  public static RectangleF Block(Size c,CardData d,CardStyle s){float u=Unit(c);var a=Arrange(c,d,s).Area;return new RectangleF(a.X*u,a.Y*u,a.Width*u,a.Height*u);}

  public static void Content(Graphics g,Size c,CardData d,CardStyle s,Image token){
   var old=g.Save();try{float u=Unit(c);g.ScaleTransform(u,u);Smooth(g);Draw(g,c,d,s,token);}finally{g.Restore(old);}
  }
  static void Draw(Graphics g,Size c,CardData d,CardStyle s,Image token){
   float w=c.Width/Unit(c);var l=Arrange(c,d,s);var p=l.P;float k=l.K,x=p.Edge,wide=w-2*p.Edge;Color ink=CardStyle.Read(s.Ink),back=CardStyle.Read(s.Tones[0]),soft=s.Ink=="#EEECEB"?Color.FromArgb(216,207,198):Theme.Mix(ink,back,.84);
   Color tint=!d.Net.HasValue||Math.Abs(d.Net.Value)<.005?ink:CardStyle.Read(d.Net>0?s.Win:s.Lose);int side=s.Side<.25?0:s.Side>.75?2:1;
   if(s.Plate>0&&s.Background!=null){using(var path=CardArt.Round(new RectangleF(l.Area.X-p.Edge*.4f,l.Area.Y-p.Edge*.3f,l.Area.Width+p.Edge*.8f,l.Area.Height+p.Edge*.55f),28))using(var b=new SolidBrush(CardArt.Fade(back,s.Plate/100)))g.FillPath(b,path);}
   // Name at the left, logo at the right, always.
   float logo=Logo(g,s,w-p.Edge,p.Edge,p.Logo),room=wide-logo-30,at=x;
   if(s.ShowPicture&&(s.ShowToken||d.General!=null)){float a=p.Logo*.92f;CardArt.Avatar(g,token,d,new RectangleF(x,p.Edge+p.Logo*.04f,a,a),a/112);at+=a+p.Edge*.33f;room-=a+p.Edge*.33f;Smooth(g);}
   if(s.ShowToken||d.General!=null){float all=p.Title*1.15f+p.Name*1.3f,y0=p.Edge+(p.Logo-all)/2;Write(g,Title(d),p.Title,true,ink,new RectangleF(at,y0,room,p.Title*1.15f));Write(g,Under(d,s),p.Name,false,soft,new RectangleF(at,y0+p.Title*1.15f,room,p.Name*1.3f),0,0,.7f);}
   float left=x,span=wide,gx=x,gw=wide;if(p.Split){span=wide*.56f;gw=wide*.36f;if(side==2){left=x+wide-span;gx=x;}else gx=x+wide-gw;}
   float y=l.Top;Badge(g,left,span,y,p.Chip*k,side);y+=(p.Chip*1.95f+p.AfterChip)*k;
   float head=p.Head*k;Write(g,Headline(d,s),head,true,tint,new RectangleF(left-(side==0?head*.03f:0),y,span+(side==0?head*.03f:0),head*1.12f),side,-.035f,.12f);y+=head*1.12f;
   string word=Word(d,s),aside=Aside(d,s);float ws=p.Word*k,as1=ws*.56f,ww=Wide(g,word,ws,true,-.014f),aw=aside.Length==0?0:Wide(g,aside,as1,false)+(ww>0?ws*.32f:0),fit=Math.Min(1,span/Math.Max(1,ww+aw));ws*=fit;as1*=fit;ww*=fit;aw*=fit;float wx=side==0?left:side==2?left+span-ww-aw:left+(span-ww-aw)/2;
   Write(g,word,ws,true,ink,new RectangleF(wx,y,ww+ws,ws*1.25f),0,-.014f);if(aw>0)Write(g,aside,as1,false,soft,new RectangleF(wx+ww+(ww>0?ws*.32f:0),y+ws*.13f,aw+as1,ws*1.25f));y+=p.Word*1.25f*k;
   var cells=Cells(d,s);if(cells.Count>0){float gy=p.Split?l.Top+(l.Full-(l.Rows*CellHeight(p)+(l.Rows-1)*p.RowGap)*k)/2:y+p.AfterWord*k;if(p.Split)using(var pen=new Pen(CardArt.Fade(ink,.16),2)){float px=side==2?gx+gw+wide*.04f:gx-wide*.04f;g.DrawLine(pen,px,l.Top+4,px,l.Top+l.Full-4);}
    Grid(g,cells,l,gx,gy,gw,side==1?1:0,ink,soft);if(!p.Split)y=gy+(l.Rows*CellHeight(p)+(l.Rows-1)*p.RowGap)*k;}
   if(l.Dates){y+=p.BeforeDates*k;Write(g,Line(d,s),p.Small*k,false,soft,new RectangleF(left,y,span,p.Small*1.3f*k),side);y+=p.Small*1.3f*k;}
   if(l.Note){y+=p.Small*(l.Dates?.5f:1.2f)*k;Write(g,Note(d,s),p.Small*.86f*k,false,soft,new RectangleF(left,y,span,p.Small*1.15f*k),side);}
  }
  // An amount only gets smaller: it is never cut, because a part of a number is another number.
  // Columns as wide as what they hold, with the same space between them. The first one starts at the left edge and the last one ends at the right edge.
  static void Grid(Graphics g,List<CardLine> cells,Lay l,float x,float y,float w,int align,Color ink,Color soft){
   var p=l.P;int n=l.Columns;float k=l.K,label=p.Label*k,value=p.Value*k,gap=p.Edge*.42f;var need=new float[n];for(int i=0;i<cells.Count;i++)need[i%n]=Math.Max(need[i%n],Math.Max(Wide(g,cells[i].Label,label,false),Wide(g,cells[i].Value,value,true))+2);
   float sum=need.Sum(),free=w-gap*(n-1);var width=new float[n];if(align==1||sum<1)for(int i=0;i<n;i++)width[i]=free/n;else if(sum>free){float even=free/n,over=need.Where(v=>v>even).Sum(),spare=free-need.Where(v=>v<=even).Sum();for(int i=0;i<n;i++)width[i]=need[i]>even?need[i]/over*spare:need[i];}else width=need;
   // A card of two columns keeps them in the middle of the space, where the eye looks for them.
   float between=n==1?0:(w-width.Sum())/(n-1);if(n==2&&align==0&&sum<=free){float half=w/2;if(width[0]+gap<=half&&width[1]<=half){width=new[]{half-gap,half};between=gap;}}
   float cx=x;for(int col=0;col<n;col++){for(int i=col;i<cells.Count;i+=n){float cy=y+i/n*(CellHeight(p)+p.RowGap)*k;Write(g,cells[i].Label,label,false,soft,new RectangleF(cx,cy,width[col],label*1.32f),align,0,.6f);Write(g,cells[i].Value,value,true,ink,new RectangleF(cx,cy+label*1.32f,width[col],value*1.3f),align,0,cells[i].Value.Any(char.IsDigit)?.2f:.62f);}cx+=width[col]+between;}
  }
  static readonly Color Paper=Color.FromArgb(198,189,169),PaperInk=Color.FromArgb(23,21,15);
  // The badge beside the number has fixed colors and words, like the strip: cutting the strip off does not remove the mark.
  static void Badge(Graphics g,float x,float w,float y,float size,int side){
   const string a=CardArt.Mark,b="RESULTADO SIMULADO";float one=Wide(g,a,size,true,.004f),two=Wide(g,b,size,true,.004f),pad=size*.72f,gap=size*.66f,all=one+two+2*pad+2*gap+2,h=size*1.95f,bx=side==0?x:side==2?x+w-all:x+(w-all)/2;using(var path=CardArt.Round(new RectangleF(bx,y,all,h),size*.36f))using(var fill=new SolidBrush(Paper))g.FillPath(fill,path);
   Write(g,a,size,true,PaperInk,new RectangleF(bx+pad,y,one+size,h),0,.004f);using(var line=new SolidBrush(PaperInk))g.FillRectangle(line,bx+pad+one+gap,y+h*.26f,2,h*.48f);Write(g,b,size,true,PaperInk,new RectangleF(bx+pad+one+2*gap+2,y,two+size,h),0,.004f);
  }
  // The delivered file, whole and in its own colors. It is the one for a dark background, so a light color chosen by the person goes without it. Returns the width it takes.
  static float Logo(Graphics g,CardStyle s,float right,float y,float h){
   if(s.Background==null&&CardStyle.Read(s.Tones[0]).GetBrightness()>.35f)return 0;using(var logo=Brand.LogoCopy()){float w=h*logo.Width/logo.Height;var old=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(logo,new RectangleF(right-w+h*.09f,y,w,h));g.InterpolationMode=old;return w;}
  }
  // Fixed colors, words, size and place, whatever the style. Always the last thing drawn. It has no transparency.
  public static float Strip(Size c){return (float)Math.Round(Of(c,new CardStyle()).Strip*Unit(c));}
  public static void PaperMark(Graphics g,Size c){
   var old=g.Save();try{
    float u=Unit(c);int high=(int)Strip(c);g.SmoothingMode=SmoothingMode.None;using(var b=new SolidBrush(Paper))g.FillRectangle(b,0,c.Height-high,c.Width,high+1);g.SetClip(new Rectangle(0,c.Height-high,c.Width,high),CombineMode.Intersect);g.ScaleTransform(u,u);Smooth(g);var p=Of(c,new CardStyle());float w=c.Width/u,h=high/u,y=c.Height/u-h,line=p.Strip*.107f,step=line*4.23f,lean=line*.58f,pad=p.Edge*.83f;
    using(var b=new SolidBrush(PaperInk))for(float x=-step;x<w+step;x+=step)g.FillPolygon(b,new[]{new PointF(x+lean,y),new PointF(x+lean+step/2,y),new PointF(x+step/2,y+line),new PointF(x,y+line)});
    float mid=y+line,room=h-line,icon=p.Mark*1.13f;using(var path=Icons.Parse(Icons.Shape("flask-conical")))using(var pen=new Pen(PaperInk,1.9f)){pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;var turn=g.Save();g.TranslateTransform(pad-icon*.1f,mid+(room-icon)/2);g.ScaleTransform(icon/24,icon/24);g.DrawPath(pen,path);g.Restore(turn);}
    Write(g,CardArt.Mark,p.Mark,true,PaperInk,new RectangleF(pad+icon+p.Mark*.2f,mid,w*.5f,room));float two=p.MarkSide*1.25f+p.MarkSmall*1.25f,ty=mid+(room-two)/2;Write(g,"RESULTADO SIMULADO",p.MarkSide,true,PaperInk,new RectangleF(w*.5f,ty,w*.5f-pad,p.MarkSide*1.25f),2);Write(g,"Sem dinheiro real",p.MarkSmall,false,PaperInk,new RectangleF(w*.5f,ty+p.MarkSide*1.25f,w*.5f-pad,p.MarkSmall*1.25f),2);
   }finally{g.Restore(old);}
  }
 }
}
