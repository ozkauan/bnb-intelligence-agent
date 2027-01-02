using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // What a card shows. Every number comes from the trades of the wallet; nothing here can be typed by hand.
 public sealed class CardData {
  public string Symbol,Address,Strategy,Wallet;public bool Open;public double? Bought,Sold,Net,Percent,Minutes;public int Buys,Sells;public DateTime? From,To;public DateTime Taken;
  // When the price behind an open result was read, if it is known apart from the click.
  public DateTime? PricedAt;
  // Set in the card of the whole portfolio. Net is then the total of the filters. Percent exists only when the whole capital behind it is known.
  public GeneralResult General;
  // Name = the one the source of the token gives. Rate = the currency of the texts: null is the dollar, which is the currency of the record. No number above changes with it.
  public string Name,Network="BNB Chain";public CardRate Rate;
  // The moment whose rate counts: the end of what is closed, and the click for what is still open.
  public DateTime Moment{get{return To.HasValue?To.Value:Taken;}}
  public CardData Copy(){return (CardData)MemberwiseClone();}
  public string Cash(double? usd,bool sign=false){return Rate!=null?Rate.Money(usd,sign):sign?Fmt.Signed(usd):Fmt.Money(usd);}
  // exit = estimated value of what is still in the wallet, after costs. Null when there is no confirmed price: the result is then unknown.
  public static CardData Of(LedgerPosition p,double? exit,string wallet,DateTime now){
   var d=new CardData{Symbol=p.Symbol,Address=p.Address,Strategy=p.Strategy??"Manual",Wallet=wallet,Open=p.Open,Buys=p.Buys,Sells=p.Sells,Taken=now,From=p.NoEntry?(DateTime?)null:p.Opened};d.Bought=p.NoEntry?(double?)null:p.Bought;
   if(p.Open){d.Sold=exit.HasValue?p.Sold+exit:null;d.Net=d.Sold-d.Bought;d.Percent=d.Bought>0?d.Net/d.Bought*100:null;d.Minutes=d.From.HasValue?(double?)Math.Max(0,(now-d.From.Value).TotalMinutes):null;}
   else{d.Sold=p.Unfinished?(double?)null:p.Sold;d.Net=p.Net;d.Percent=p.Percent;d.Minutes=p.Minutes;if(p.Done)d.To=p.Closed;}
   return d;
  }
  public string FileName{get{string s=new string(Names.Plain(Symbol).Where(char.IsLetterOrDigit).Take(20).ToArray()).ToLowerInvariant();return "pnl-paper-"+(General!=null?"geral":s.Length==0?"token":s)+"-"+Taken.ToLocalTime().ToString("yyyyMMdd-HHmm");}}
 }
 // Totals of one wallet with the filters of the portfolio, as they were at the click. Money is null when a part of it is unknown.
 public sealed class GeneralResult {
  public string Period,Engine;public double? Realized,Unrealized;
  // Current = the period reaches the present, so the open positions belong to it.
  public bool Current=true;public int Closed,Wins,UnknownSales,Quarantined;
  public double? Total{get{return Current?Realized+Unrealized:Realized;}}
  // Cards by day, week, month, wallet and network. Capital = the money the wallets began with, the base that the screens of the networks already use. Null = no valid base, and then there is no percentage.
  public string Title="PnL geral",Scope,Days;public double? Capital;public int Wallets=1;public bool Filtered;
  // LostQuarantine = what is in quarantine is in the total as a loss, as in the screens of the networks. Missing = wallets that could not be read: the total is then unknown.
  // Unpriced = wallets with an open position without a recent price.
  public bool LostQuarantine;public string Missing,Unpriced;
  public string Warning{get{var l=new System.Collections.Generic.List<string>();if(UnknownSales>0)l.Add("há vendas sem resultado");if(Missing!=null)l.Add("sem leitura de "+Missing);if(Unpriced!=null)l.Add("sem preço recente em "+Unpriced);return l.Count==0?null:string.Join(", ",l);}}
  public static CardData Card(BookStats stats,double? open,int quarantined,bool current,string wallet,string period,string engine,string strategy,DateTime now){
   var g=new GeneralResult{Period=period,Engine=engine,Current=current,Closed=stats.Closed,Wins=stats.Wins,UnknownSales=stats.UnknownSales,Quarantined=current?quarantined:0,Realized=stats.UnknownSales>0?(double?)null:stats.Realized,Unrealized=current?open:null};
   return new CardData{Symbol="Geral",Wallet=wallet,Strategy=strategy,Buys=stats.Buys,Sells=stats.Sells,Taken=now,Net=g.Total,General=g};
  }
 }
 public sealed class CardLine {public string Label,Value;}

 // Look of the card, kept between uses in its own file. It has no switch for the PAPER MODE mark.
 public sealed class CardStyle {
  public int Version=2;public string Model=Zikao,Format="Vertical",Look="Escuro",Background,Focus="Centro";public bool HideMoney,ShowToken=true,ShowBought=true,ShowSold=true,ShowTrades=true,ShowDuration=true,ShowStrategy=true,ShowDates=true;
  public double X=.5,Y=.5,Dim=45,Panel=70;public int Seconds=5;public string Gain="#22D3A1",Loss="#FF5268",Text="#F1F3F6",Box="#101217",Back="#0B0D10",Accent="#F3BA2F";
  // The model of ZIKAO has colors and place of its own, apart from the ones of the classic model. Going from one to the other loses nothing.
  public const string Zikao="ZIKAO",Classic="Clássico",Own="Personalizada";public string Palette="Noite",Tone0,Tone1,Tone2,Tone3,Win="#5BEDC9",Lose="#EB4E75",Ink="#EEECEB",Coin="USD",LastPicture,LastVideo;public double Side=0,Height=1,Plate=0;public bool ShowNetwork=true,ShowAddress,ShowPicture,Moved;
  public bool IsClassic{get{return Model==Classic;}}
  public static readonly string[] Models={Zikao,Classic},Palettes={"Noite","Brasa","Vinho","Mata"},PaletteNames={"Preto e laranja ZIKAO","Laranja intenso","Roxo e vinho","Verde e turquesa"};
  static readonly string[][] PaletteTones={new[]{"#0B0706","#1A100A","#2C1A0D","#4A270D"},new[]{"#140805","#3A1609","#6B2A0C","#9A430F"},new[]{"#0E0609","#27101A","#421A2B","#5D243A"},new[]{"#050B09","#0C1E18","#133329","#1B4A3B"}};
  // The four tones of the card, from the top to the bottom.
  public string[] Tones{get{int i=Array.IndexOf(Palettes,Palette);return i>=0?(string[])PaletteTones[i].Clone():new[]{Tone0,Tone1,Tone2,Tone3};}}
  public static string[] TonesOf(string palette){return (string[])PaletteTones[Math.Max(0,Array.IndexOf(Palettes,palette))].Clone();}
  public void SetTone(int i,string value){var t=Tones;t[i]=value;Tone0=t[0];Tone1=t[1];Tone2=t[2];Tone3=t[3];Palette=Own;}
  // The person asked for the new look. The colors that the person chose in the classic model come along the first time; the classic model keeps its own.
  public void Modernize(){
   Model=Zikao;if(Moved)return;Moved=true;var p=new CardStyle();p.Use(Look);if(Gain!=p.Gain)Win=Gain;if(Loss!=p.Loss)Lose=Loss;if(Text!=p.Text)Ink=Text;
   if(Back!=p.Back||Accent!=p.Accent){var back=Read(Back);var over=Read(Accent);Tone0=Back;Tone1=Write(Theme.Mix(over,back,.10));Tone2=Write(Theme.Mix(over,back,.20));Tone3=Write(Theme.Mix(over,back,.34));Palette=Own;}
  }
  public static readonly string[] Formats={"Vertical","Quadrado","Horizontal"},Looks={Brand.Name,"Escuro","Dourado","Azul","Claro"},Places={"Centro","Topo","Base","Esquerda","Direita"};
  public Size Canvas{get{return Format=="Quadrado"?new Size(1080,1080):Format=="Horizontal"?new Size(1920,1080):new Size(1080,1920);}}
  public CardStyle Clean(){
   // A file from before the model of ZIKAO keeps the look it had until the person chooses the new one.
   if(Version<2){Version=2;Model=Classic;}if(!Models.Contains(Model))Model=Zikao;if(!Palettes.Contains(Palette)&&Palette!=Own)Palette="Noite";var first=PaletteTones[0];Tone0=Hex(Tone0,first[0]);Tone1=Hex(Tone1,first[1]);Tone2=Hex(Tone2,first[2]);Tone3=Hex(Tone3,first[3]);
   Win=Hex(Win,"#5BEDC9");Lose=Hex(Lose,"#EB4E75");Ink=Hex(Ink,"#EEECEB");Coin=CardRate.Clean(Coin);Side=In(Side,0,1,0);Height=In(Height,0,1,1);Plate=In(Plate,0,100,0);
   if(!Formats.Contains(Format))Format="Vertical";if(!Looks.Contains(Look))Look="Escuro";if(!Places.Contains(Focus))Focus="Centro";X=In(X,0,1,.5);Y=In(Y,0,1,.5);Dim=In(Dim,0,90,45);Panel=In(Panel,0,100,70);if(Seconds!=10&&Seconds!=15)Seconds=5;
   var d=new CardStyle();Gain=Hex(Gain,d.Gain);Loss=Hex(Loss,d.Loss);Text=Hex(Text,d.Text);Box=Hex(Box,d.Box);Back=Hex(Back,d.Back);Accent=Hex(Accent,d.Accent);return this;
  }
  static double In(double v,double min,double max,double other){return double.IsNaN(v)||double.IsInfinity(v)?other:Math.Max(min,Math.Min(max,v));}
  static string Hex(string s,string other){return s!=null&&System.Text.RegularExpressions.Regex.IsMatch(s,"^#[0-9A-Fa-f]{6}$")?s:other;}
  public static Color Read(string hex){return Color.FromArgb(255,Convert.ToInt32(hex.Substring(1,2),16),Convert.ToInt32(hex.Substring(3,2),16),Convert.ToInt32(hex.Substring(5,2),16));}
  public static string Write(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
  public CardStyle Copy(){return (CardStyle)MemberwiseClone();}
  // For who has never chosen a look. A saved one is never replaced.
  public static CardStyle First(){var s=new CardStyle{Format="Quadrado",ShowTrades=false};s.Use(Brand.Name);return s.Clean();}
  public void Use(string theme){
   Look=theme;Gain="#22D3A1";Loss="#FF5268";Text="#F1F3F6";Box="#101217";Back="#0B0D10";Accent="#F3BA2F";
   if(theme==Brand.Name){Back="#0B0706";Box="#15110F";Text="#EEECEB";Gain="#5BEDC9";Loss="#EB4E75";Accent="#FE6B04";}else if(theme=="Dourado"){Back="#2A1F05";Box="#171105";Accent="#FFD15C";}else if(theme=="Azul"){Back="#0B1C48";Box="#0A1330";Accent="#8AA2FF";}else if(theme=="Claro"){Back="#E9ECF2";Box="#FFFFFF";Text="#14171C";Gain="#0A8F6A";Loss="#D42840";Accent="#8A6200";}
  }
 }

 public static class CardArt {
  public const string Mark="PAPER MODE",MarkText="Resultado simulado, sem dinheiro real";
  // The texts of the card, apart from the drawing, so that a test can read them. Hidden money leaves no amount anywhere.
  public static string Headline(CardData d,CardStyle s){if(!s.HideMoney)return d.Cash(d.Net,true);if(d.General==null)return Fmt.Change(d.Percent);return d.Net.HasValue?ZikaoCard.Outcome(d):Fmt.None;}
  public static string Second(CardData d,CardStyle s){return s.HideMoney||d.General!=null?null:Fmt.Change(d.Percent);}
  public static string State(CardData d){if(d.General!=null)return !d.General.Current?"PnL realizado do período":d.Net.HasValue?(d.General.Quarantined>0?"PnL total, sem a quarentena":"PnL total, com aberto estimado"):"PnL total sem confirmação";return d.Open?"Posição aberta, resultado estimado":d.Net.HasValue?"Posição encerrada":"Resultado sem registro";}
  public static List<CardLine> Lines(CardData d,CardStyle s){
   var l=new List<CardLine>();Action<bool,string,string> add=(on,label,value)=>{if(on)l.Add(new CardLine{Label=label,Value=value});};
   var x=d.General;
   if(x!=null){
    add(!s.HideMoney,"PnL realizado",d.Cash(x.Realized,true));add(!s.HideMoney,x.Quarantined>0?"PnL aberto, sem quarentena":"PnL aberto (agora)",x.Current?d.Cash(x.Unrealized,true):"fora do período");
    add(x.Quarantined>0,"Em quarentena",x.Quarantined+(x.Quarantined==1?" posição":" posições")+" fora da conta");
    add(s.ShowTrades,"Operações",x.Missing!=null?Fmt.None:(d.Buys+d.Sells)+"  ("+d.Buys+(d.Buys==1?" compra, ":" compras, ")+d.Sells+(d.Sells==1?" venda)":" vendas)"));add(true,"Taxa de acerto",x.Closed==0||x.Missing!=null?Fmt.None:Fmt.Pct(100.0*x.Wins/x.Closed,0)+"  ("+x.Wins+" de "+x.Closed+")");
    add(s.ShowStrategy&&x.Engine!=null,"Motor",x.Engine);add(s.ShowStrategy&&d.Strategy!=null,"Estratégia",d.Strategy);return l;
   }
   add(s.ShowBought&&!s.HideMoney,"Comprado",d.Cash(d.Bought));add(s.ShowSold&&!s.HideMoney,d.Open?"Vendido + saída estimada":"Vendido",d.Cash(d.Sold));add(s.ShowTrades,"Transações",(d.Buys+d.Sells)+"  ("+d.Buys+(d.Buys==1?" compra, ":" compras, ")+d.Sells+(d.Sells==1?" venda)":" vendas)"));add(s.ShowDuration,d.Open?"Aberta há":"Duração",d.Minutes.HasValue?Fmt.Span(TimeSpan.FromMinutes(d.Minutes.Value)):Fmt.None);add(s.ShowStrategy,"Estratégia",Names.Label(d.Strategy));return l;
  }
  public static string Dates(CardData d){
   if(d.General!=null)return "Valores de "+d.Taken.ToLocalTime().ToString("dd/MM/yyyy HH:mm")+(d.General.Warning==null?"":", "+d.General.Warning);
   Func<DateTime?,string> at=t=>t.HasValue?t.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm"):"sem registro";return d.Open?"Entrada "+at(d.From)+", valores de "+(d.PricedAt??d.Taken).ToLocalTime().ToString("dd/MM HH:mm"):at(d.From)+" até "+at(d.To);
  }

  // The same rule as in the other model: a warning and the currency of the record do not depend on the dates.
  public static string Line(CardData d,CardStyle s){string warn=d.General==null?null:d.General.Warning;return !s.ShowDates?(warn==null?null:char.ToUpper(warn[0])+warn.Substring(1)):Dates(d);}

  internal static Color Fade(Color c,double alpha){return Color.FromArgb((int)Math.Round(255*Math.Max(0,Math.Min(1,alpha))),c.R,c.G,c.B);}
  internal static GraphicsPath Round(RectangleF r,float radius){var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<1){p.AddRectangle(r);return p;}p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  static void Fill(Graphics g,RectangleF r,float radius,Color c){using(var p=Round(r,radius))using(var b=new SolidBrush(c))g.FillPath(b,p);}
  // One line of text that shrinks to the space it has: a long name or amount is never cut in the middle of a digit.
  static float Write(Graphics g,string text,float size,bool strong,Color c,RectangleF box,int align=0,bool measure=false){
   if(string.IsNullOrEmpty(text))return 0;
   using(var f=new StringFormat(StringFormat.GenericTypographic){FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces,Trimming=StringTrimming.EllipsisCharacter,LineAlignment=StringAlignment.Center,Alignment=align==1?StringAlignment.Center:align==2?StringAlignment.Far:StringAlignment.Near}){
    float width;using(var font=new Font(strong?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel))width=g.MeasureString(text,font,int.MaxValue,f).Width+size*.06f;if(measure)return width;float used=width>box.Width?Math.Max(size*.45f,size*box.Width/width):size;
    using(var font=new Font(strong?"Segoe UI Semibold":"Segoe UI",used,FontStyle.Regular,GraphicsUnit.Pixel))using(var b=new SolidBrush(c))g.DrawString(text,font,b,box,f);return Math.Min(width*used/size,box.Width);
   }
  }
  static void Smooth(Graphics g){g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.PixelOffsetMode=PixelOffsetMode.HighQuality;}
  static float Unit(Size c){return Math.Min(c.Width,c.Height)/1080f;}
  static float BandHeight(Size c){return (float)Math.Round(92*Unit(c));}

  // Background only. picture may be null; zoom above 1 brings it closer, for the slow movement of a video made from a still picture.
  public static void Backdrop(Graphics g,Size c,CardStyle s,Image picture,double zoom=1){
   var back=CardStyle.Read(s.Back);if(!s.IsClassic)ZikaoCard.Waves(g,c,s,picture!=null);else using(var b=new LinearGradientBrush(new Rectangle(-1,-1,c.Width+2,c.Height+2),Theme.Mix(CardStyle.Read(s.Accent),back,.22),back,60f))g.FillRectangle(b,0,0,c.Width,c.Height);if(picture==null)return;
   double k=Math.Max((double)c.Width/picture.Width,(double)c.Height/picture.Height)*zoom,w=picture.Width*k,h=picture.Height*k,fx=s.Focus=="Esquerda"?0:s.Focus=="Direita"?1:.5,fy=s.Focus=="Topo"?0:s.Focus=="Base"?1:.5;
   using(var edge=new ImageAttributes()){edge.SetWrapMode(WrapMode.TileFlipXY);var old=g.Save();g.SetClip(new Rectangle(0,0,c.Width,c.Height));g.DrawImage(picture,new[]{new PointF((float)((c.Width-w)*fx),(float)((c.Height-h)*fy)),new PointF((float)((c.Width-w)*fx+w),(float)((c.Height-h)*fy)),new PointF((float)((c.Width-w)*fx),(float)((c.Height-h)*fy+h))},new RectangleF(0,0,picture.Width,picture.Height),GraphicsUnit.Pixel,edge);g.Restore(old);}
   if(s.Dim>0)using(var b=new SolidBrush(Fade(s.IsClassic?Color.Black:CardStyle.Read(s.Tones[0]),s.Dim/100)))g.FillRectangle(b,0,0,c.Width,c.Height);
  }
  // Rows get shorter when there are more of them than the picture holds.
  static float Fixed(CardData d,CardStyle s){return 44+(s.ShowToken||d.General!=null?148:0)+58+150+(s.HideMoney?0:78)+(Line(d,s)!=null?66:0)+(ZikaoCard.Note(d,s)!=null?44:0)+36;}
  static float RowHeight(Size c,CardData d,CardStyle s,int rows){float u=Unit(c),room=(c.Height-BandHeight(c)-96*u)/u-Fixed(d,s);return (rows==0?62:Math.Min(62,room/rows))*u;}
  // Place of the block. Position 0 to 1 is the share of the free space, so it can never leave the picture nor reach the mark.
  public static RectangleF Block(Size c,CardData d,CardStyle s){
   if(!s.IsClassic)return ZikaoCard.Block(c,d,s);
   float u=Unit(c),edge=48*u,w=(s.Format=="Vertical"?960:s.Format=="Quadrado"?900:880)*u,h,bottom=c.Height-BandHeight(c)-edge;int rows=Lines(d,s).Count;h=Math.Min(Fixed(d,s)*u+rows*RowHeight(c,d,s,rows),bottom-edge);
   return new RectangleF((float)(edge+(c.Width-2*edge-w)*s.X),(float)(edge+(bottom-edge-h)*s.Y),w,h);
  }
  // Everything but the background, on a transparent picture.
  public static void Content(Graphics g,Size c,CardData d,CardStyle s,Image token){
   if(!s.IsClassic){ZikaoCard.Content(g,c,d,s,token);return;}
   Smooth(g);float u=Unit(c),pad=44*u;var box=Block(c,d,s);Color text=CardStyle.Read(s.Text),soft=Theme.Mix(text,CardStyle.Read(s.Box),.68),accent=CardStyle.Read(s.Accent),tint=!d.Net.HasValue||Math.Abs(d.Net.Value)<.005?text:CardStyle.Read(d.Net>0?s.Gain:s.Loss);
   Fill(g,box,28*u,Fade(CardStyle.Read(s.Box),s.Panel/100));float x=box.X+pad,y=box.Y+pad,w=box.Width-2*pad;
   if(s.ShowToken||d.General!=null){float side=112*u;Avatar(g,token,d,new RectangleF(x,y,side,side),u);float all=w;w-=Signature(g,s,x+w,y,u);Write(g,d.General!=null?d.General.Title:"$"+(string.IsNullOrEmpty(d.Symbol)?"?":d.Symbol),58*u,true,text,new RectangleF(x+side+26*u,y+4*u,w-side-26*u,66*u));Write(g,d.General!=null?d.Wallet+"  ·  "+d.General.Period:string.IsNullOrEmpty(d.Address)?"Contrato sem registro":Fmt.Short(d.Address)+"  "+d.Network,28*u,false,soft,new RectangleF(x+side+26*u,y+72*u,w-side-26*u,38*u));w=all;y+=148*u;}
   // The mark is repeated beside the number, so cutting the strip off does not remove it.
   float chip=Write(g,Mark,26*u,true,accent,RectangleF.Empty,0,true)+32*u;Fill(g,new RectangleF(x+w-chip,y+4*u,chip,42*u),10*u,MarkBack);Write(g,Mark,26*u,true,MarkInk,new RectangleF(x+w-chip,y+4*u,chip,42*u),1);Write(g,State(d),28*u,false,soft,new RectangleF(x,y,w-chip-16*u,50*u));y+=58*u;
   Write(g,Headline(d,s),136*u,true,tint,new RectangleF(x,y,w,150*u));y+=150*u;if(!s.HideMoney){Write(g,Second(d,s),58*u,true,tint,new RectangleF(x,y,w/2,64*u));Write(g,d.General!=null?(d.General.Current?"realizado + aberto, líquido":"vendas do período, líquido"):"líquido, com todos os custos",26*u,false,soft,new RectangleF(x+w/2,y,w/2,64*u),2);y+=78*u;}
   var lines=Lines(d,s);float row=RowHeight(c,d,s,lines.Count),k=row/(62*u);
   using(var line=new Pen(Fade(text,.14),Math.Max(1,1.5f*u)))foreach(var l in lines){g.DrawLine(line,x,y,x+w,y);Write(g,l.Label,30*u*k,false,soft,new RectangleF(x,y,w*.46f,row));Write(g,l.Value,32*u*k,true,text,new RectangleF(x+w*.42f,y,w*.58f,row),2);y+=row;}
   string last=Line(d,s),note=ZikaoCard.Note(d,s);if(last!=null||note!=null)using(var line=new Pen(Fade(text,.14),Math.Max(1,1.5f*u)))g.DrawLine(line,x,y,x+w,y);
   if(last!=null){Write(g,last,26*u,false,soft,new RectangleF(x,y+8*u,w,50*u));y+=50*u;}if(note!=null)Write(g,note,26*u,false,soft,new RectangleF(x,y+6*u,w,40*u));
  }
  // The logo of the program, whole and in its own colors, at the right of the name. The file is the one for a dark background, so a light block goes without it. Returns the width it takes.
  static float Signature(Graphics g,CardStyle s,float right,float y,float u){
   if(CardStyle.Read(s.Box).GetBrightness()>.35f)return 0;using(var logo=Brand.LogoCopy()){float h=84*u,w=h*logo.Width/logo.Height;var old=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(logo,new RectangleF(right-w,y+4*u,w,h));g.InterpolationMode=old;return w+22*u;}
  }
  static readonly Color MarkBack=Color.FromArgb(243,186,47),MarkInk=Color.FromArgb(11,13,16);
  // Fixed colors, size and place, whatever the style. Always the last thing drawn.
  public static void PaperMark(Graphics g,Size c,CardStyle s){
   if(!s.IsClassic){ZikaoCard.PaperMark(g,c);return;}
   Smooth(g);float u=Unit(c),h=BandHeight(c),y=c.Height-h;using(var b=new SolidBrush(MarkBack))g.FillRectangle(b,0,y,c.Width,h+1);float w=Write(g,Mark,44*u,true,MarkInk,RectangleF.Empty,0,true);Write(g,Mark,44*u,true,MarkInk,new RectangleF(48*u,y,w+8*u,h));Write(g,MarkText,28*u,false,MarkInk,new RectangleF(48*u+w+28*u,y,c.Width-96*u-w-28*u,h),2);
  }
  internal static void Avatar(Graphics g,Image picture,CardData d,RectangleF box,float u){
   using(var p=Round(box,26*u)){
    if(picture!=null){var old=g.Save();g.SetClip(p,CombineMode.Intersect);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(picture,box);g.Restore(old);return;}
    int hash=0;foreach(char ch in d.Address??"")hash=(hash*31+ch)&0x7fffffff;Color[] tints={Color.FromArgb(82,119,255),Color.FromArgb(167,139,250),Color.FromArgb(56,189,248),Color.FromArgb(244,114,182),Color.FromArgb(251,146,60)};using(var b=new SolidBrush(tints[hash%tints.Length]))g.FillPath(b,p);
    string initials=d.General!=null?"Σ":new string((d.Symbol??"").Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();Write(g,initials.Length==0?"?":initials,46*u,true,Color.White,box,1);
   }
  }
  // Full card. scale below 1 gives the preview. The drawing is the same, so the preview is what will be exported.
  public static Bitmap Draw(CardData d,CardStyle s,Image background,Image token,double scale=1){
   var full=s.Canvas;var c=new Size(Math.Max(2,(int)Math.Round(full.Width*scale)),Math.Max(2,(int)Math.Round(full.Height*scale)));var b=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppRgb);
   try{using(var g=Graphics.FromImage(b)){g.InterpolationMode=scale<1?InterpolationMode.HighQualityBilinear:InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;Backdrop(g,c,s,background);Content(g,c,d,s,token);PaperMark(g,c,s);}return b;}catch{b.Dispose();throw;}
  }

  public static readonly string[] Pictures={".png",".jpg",".jpeg",".bmp",".gif"},Videos={".mp4",".mov",".m4v",".wmv",".avi",".mkv"};
  public static bool IsVideo(string path){return Videos.Contains((Path.GetExtension(path)??"").ToLowerInvariant());}
  // Background picture, turned as the camera recorded it and reduced to what a card needs. The file is closed before returning.
  public static Bitmap Load(string path){
   if(new FileInfo(path).Length>60000000)throw new InvalidDataException("A imagem tem mais de 60 MB.");
   try{using(var data=new MemoryStream(File.ReadAllBytes(path)))using(var full=Image.FromStream(data,false,false)){
    if((long)full.Width*full.Height>120000000)throw new InvalidDataException("A imagem é grande demais.");int turn=0;try{if(full.PropertyIdList.Contains(0x112))turn=BitConverter.ToInt16(full.GetPropertyItem(0x112).Value,0);}catch(ArgumentException){}
    double k=Math.Min(1,2400.0/Math.Max(full.Width,full.Height));var b=new Bitmap(Math.Max(1,(int)(full.Width*k)),Math.Max(1,(int)(full.Height*k)),PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(full,new Rectangle(0,0,b.Width,b.Height));}
    b.RotateFlip(turn==2?RotateFlipType.RotateNoneFlipX:turn==3?RotateFlipType.Rotate180FlipNone:turn==4?RotateFlipType.RotateNoneFlipY:turn==5?RotateFlipType.Rotate90FlipX:turn==6?RotateFlipType.Rotate90FlipNone:turn==7?RotateFlipType.Rotate270FlipX:turn==8?RotateFlipType.Rotate270FlipNone:RotateFlipType.RotateNoneFlipNone);return b;
   }}catch(ArgumentException){throw new InvalidDataException("O arquivo não é uma imagem que o Windows consiga abrir.");}catch(OutOfMemoryException){throw new InvalidDataException("O arquivo não é uma imagem que o Windows consiga abrir.");}
  }
  // The final name only exists with a complete file. An older file with the same name survives a failure.
  static void Place(string path,Action<string> write){
   string part=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),"."+Guid.NewGuid().ToString("N")+Path.GetExtension(path));
   try{write(part);if(File.Exists(path))File.Replace(part,path,null);else File.Move(part,path);}finally{try{if(File.Exists(part))File.Delete(part);}catch(IOException){}}
  }
  public static void SavePng(string path,CardData d,CardStyle s,Image background,Image token){using(var b=Draw(d,s,background,token))Place(path,to=>b.Save(to,ImageFormat.Png));}

  public const int Rate=30;
  // MP4. Over a video, the card is one layer over all of it: same frames, same times, same length, and its sound unless mute.
  // Over a still picture or the colors of the theme, s.Seconds of picture, without sound. The mark is there from the first frame.
  // progress receives 0 to 1 and returns false to cancel.
  public static void SaveVideo(string path,CardData d,CardStyle s,string video,Image picture,Image token,Func<double,bool> progress,bool mute=false){
   Place(path,to=>MediaFoundation.Run(()=>{
    var c=s.Canvas;
    using(var content=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppPArgb)){
     using(var g=Graphics.FromImage(content))Content(g,c,d,s,token);
     if(video!=null)Overlay(to,c,s,content,video,progress,mute);else Still(to,c,s,content,picture,progress);
    }
   }));if(progress!=null)progress(1);
  }
  static void Report(Func<double,bool> progress,double done){if(progress!=null&&!progress(Math.Max(0,Math.Min(.999,done))))throw new OperationCanceledException();}
  static void Still(string to,Size c,CardStyle s,Bitmap content,Image picture,Func<double,bool> progress){
   int total=s.Seconds*Rate;
   using(var frame=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppRgb))using(var writer=new VideoWriter(to,c.Width,c.Height,Rate,8000000)){
    for(int i=0;i<total;i++){
     Report(progress,(double)i/total);
     using(var g=Graphics.FromImage(frame)){
      g.InterpolationMode=InterpolationMode.Bilinear;Backdrop(g,c,s,picture,picture!=null?1+.06*i/total:1);double show=Math.Min(1,(i+1)/(Rate*.4));
      if(show>=1)g.DrawImageUnscaled(content,0,0);else using(var fade=new ImageAttributes()){fade.SetColorMatrix(new ColorMatrix{Matrix33=(float)show});g.DrawImage(content,new Rectangle(0,0,c.Width,c.Height),0,0,c.Width,c.Height,GraphicsUnit.Pixel,fade);}
      PaperMark(g,c,s);
     }
     writer.Add(frame);
    }
    writer.Finish();
   }
  }
  // Above 60 frames a second the extra ones are left out, without changing the length.
  const long Closest=160000;
  static void Overlay(string to,Size c,CardStyle s,Bitmap content,string video,Func<double,bool> progress,bool mute){
   using(var reader=new VideoReader(video))using(var audio=mute?null:AudioReader.Open(video))using(var held=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppRgb))
   using(var writer=new VideoWriter(to,c.Width,c.Height,VideoReader.Rate(video),8000000,audio==null?0:audio.Rate,audio==null?0:audio.Channels)){
    long time,length,origin=0,at=0,end=0,step=10000000/Rate;bool first=true,heard=audio!=null;Bitmap picture;
    // Sound up to this time. A hole in the source becomes silence and an overlap is dropped, so it never drifts from the picture.
    Action<long> sound=until=>{
     while(heard&&writer.SoundSamples*10000000L/audio.Rate<until){
      long t;byte[] data;if(!audio.Next(out t,out data)){heard=false;break;}
      int count=data.Length/(audio.Channels*2),skip=0;long target=(long)Math.Round((t-origin)*(double)audio.Rate/1e7),gap=target-writer.SoundSamples;
      if(gap>audio.Rate/50)for(long left=gap;left>0;left-=audio.Rate)writer.AddSound(null,0,(int)Math.Min(left,audio.Rate));else if(gap<-audio.Rate/50||target<0)skip=(int)Math.Min(count,-gap);
      writer.AddSound(data,skip,count-skip);
     }
    };
    while((picture=reader.Step(out time,out length))!=null){
     if(first)origin=time;long now=time-origin;if(length>0)step=length;else if(!first&&now>end-step)step=now-(end-step);end=Math.Max(end,now+step);
     if(!first&&now-at<Closest)continue;
     if(!first){sound(now);writer.Add(held,at,now-at);}
     Report(progress,reader.Seconds>0?now/(reader.Seconds*1e7):0);at=now;first=false;
     using(var g=Graphics.FromImage(held)){g.InterpolationMode=InterpolationMode.Bilinear;Backdrop(g,c,s,picture);g.DrawImageUnscaled(content,0,0);PaperMark(g,c,s);}
    }
    // The last frame stays until the end of the picture or of the sound, whichever is later: nothing is cut. The few milliseconds that the sound of a
    // video normally has past its picture (the padding of the codec) do not add a frame; all the sound is written all the same.
    sound(long.MaxValue);if(audio!=null){long heardEnd=writer.SoundSamples*10000000L/audio.Rate;if(heardEnd>end+Math.Max(step,500000))end=heardEnd;}
    writer.Add(held,at,Math.Max(1,end-at));writer.Finish();
   }
  }
  // Whether the video has sound that this Windows can read. A sound it cannot read is an error with an explanation.
  public static bool HasSound(string video){
   bool found=false;MediaFoundation.Run(()=>{using(var a=AudioReader.Open(video))found=a!=null;});return found;
  }
  // A few small frames of the first seconds, for the preview.
  public static Bitmap[] Sample(string video,int seconds,int perSecond,int side,out double length){
   var list=new List<Bitmap>();double found=0;try{MediaFoundation.Run(()=>{using(var r=new VideoReader(video)){found=r.Seconds;for(int i=0;i<seconds*perSecond;i++){double t=(double)i/perSecond;if(i>0&&found>0&&t>=found)break;var f=r.At(t);double k=Math.Min(1,(double)side/Math.Max(f.Width,f.Height));var b=new Bitmap(Math.Max(1,(int)(f.Width*k)),Math.Max(1,(int)(f.Height*k)),PixelFormat.Format32bppRgb);using(var g=Graphics.FromImage(b)){g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(f,new Rectangle(0,0,b.Width,b.Height));}list.Add(b);if(r.Ended)break;}}});}
   catch{foreach(var b in list)b.Dispose();throw;}length=found;return list.ToArray();
  }
 }
}
