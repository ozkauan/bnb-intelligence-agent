using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Build 530: the card of the ZIKAO model and its editor. Fictitious data only, never the one of a real wallet.
 public partial class MainForm {
  static Dictionary<string,Action> Build530(){return new Dictionary<string,Action>{{"530 cartao textos",CardWords530},{"530 cartao desenho",CardLook530},{"530 cartao privacidade",CardPrivacy530},{"530 cartao moeda",CardCoins530},{"530 cartao estilo antigo",CardOld530},{"530 cartao totais",CardTotals530},{"530 cartao redes",CardNets530},{"530 cartao revisao",CardReview530},{"530 cartao editor",CardEditor530},{"530 cartao video",CardFilm530}};}

  // The two cards of the approved references.
  static CardData Dende530(){return new CardData{Symbol="DENDE",Name="Dendê Modelo",Address=Hash(41),Strategy="New Pool",Wallet="Moderado",Bought=5,Sold=5.55,Net=.55,Percent=11,Minutes=76,Buys=1,Sells=2,From=new DateTime(2026,12,25,3,10,0,DateTimeKind.Utc),To=new DateTime(2026,12,25,4,26,0,DateTimeKind.Utc),Taken=new DateTime(2026,12,27,15,0,0,DateTimeKind.Utc)};}
  static CardData Orvalho530(){return new CardData{Symbol="ORVALHO",Name="Orvalho Demo",Address=Hash(42),Strategy="New Pool",Wallet="Moderado",Bought=5,Sold=4.615,Net=-.385,Percent=-7.7,Minutes=74,Buys=1,Sells=1,From=new DateTime(2026,12,23,12,59,0,DateTimeKind.Utc),To=new DateTime(2026,12,23,14,13,0,DateTimeKind.Utc),Taken=new DateTime(2026,12,27,15,0,0,DateTimeKind.Utc)};}
  static CardStyle Style530(string format,bool hide=false,string palette="Noite"){var s=CardStyle.First();s.Format=format;s.HideMoney=hide;s.Palette=palette;return s;}

  // Rates of the tests, with a source that says so.
  static CardRate Rate530(string code,DateTime at){return new CardRate{Code=code,PerUsd=code=="BRL"?5.4321:code=="BNB"?1/800.0:code=="SOL"?1/200.0:1/4000.0,At=at,Source="cotação de teste"};}
  static Dictionary<string,CardData> Odd530(){
   var all=new Dictionary<string,CardData>();Action<string,Action<CardData>> add=(n,set)=>{var d=Dende530();set(d);all[n]=d;};
   add("zero",d=>{d.Symbol="CARAMELO";d.Name="Caramelo Demo";d.Sold=d.Bought;d.Net=d.Percent=0;});add("enorme",d=>{d.Symbol="FOGUETE";d.Name="Foguete Demo";d.Bought=1234567.89;d.Sold=9876543210.12;d.Net=d.Sold-d.Bought;d.Percent=d.Net/d.Bought*100;d.Minutes=987654;d.Buys=999;d.Sells=12345;});
   add("perda-total",d=>{d.Symbol="BURACO";d.Name="Buraco Demo";d.Sold=0;d.Net=-5;d.Percent=-100;});add("nome-longo",d=>{d.Symbol="SUPERCALIFRAGILISTICOESPIALIDOSO";d.Name="Um nome de token muito comprido que não cabe de jeito nenhum em uma linha só do cartão";d.Strategy="Uma estratégia com nome comprido demais";});
   add("asiatico",d=>{d.Symbol="三羊开泰";d.Name="三羊开泰 テスト 한국어";});add("sem-resultado",d=>{d.Symbol="NEBLINA";d.Name=null;d.Open=true;d.To=null;d.Sold=d.Net=d.Percent=null;});add("aberta",d=>{d.Symbol="MARESIA";d.Name="Maresia Demo";d.Open=true;d.To=null;d.Network="Solana";});return all;
  }
  static Bitmap Photo530(){var b=new Bitmap(1600,1000,PixelFormat.Format32bppRgb);using(var g=Graphics.FromImage(b))using(var sky=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,1600,1000),Color.FromArgb(250,190,120),Color.FromArgb(40,70,130),80f)){g.FillRectangle(sky,0,0,1600,1000);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.FillEllipse(Brushes.LightYellow,1050,160,220,220);g.FillPolygon(Brushes.DarkSlateGray,new[]{new Point(0,1000),new Point(420,420),new Point(800,820),new Point(1150,520),new Point(1600,1000)});}return b;}

  // The screen as it is, with the window of the program, the dark layer and the editor.
  static Bitmap Snap530(Form f,Form e){e.TopMost=true;for(int i=0;i<4;i++){Application.DoEvents();System.Threading.Thread.Sleep(20);}e.Refresh();var size=f.ClientSize;var b=new Bitmap(size.Width,size.Height+Theme.S(28));using(var g=Graphics.FromImage(b)){g.CopyFromScreen(f.PointToScreen(Point.Empty),Point.Empty,size);g.FillRectangle(Brushes.Black,0,size.Height,size.Width,Theme.S(28));TextRenderer.DrawText(g,"DEMONSTRAÇÃO  ·  tokens, preços e operações fictícios, usados só nos testes  ·  "+size.Width+"×"+size.Height+" a "+Math.Round(Theme.Scale*100)+"%",Theme.Ui(12),new Rectangle(10,size.Height,size.Width,Theme.S(28)),Color.Gold,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);}return b;}

  static string[] Words530(CardData d,CardStyle s){return ZikaoCard.Cells(d,s).SelectMany(l=>new[]{l.Label,l.Value}).Concat(new[]{ZikaoCard.Title(d),ZikaoCard.Under(d,s),ZikaoCard.Headline(d,s),ZikaoCard.Word(d,s),ZikaoCard.Aside(d,s),ZikaoCard.Dates(d),ZikaoCard.Note(d,s)??""}).ToArray();}
  static string Cell530(CardData d,CardStyle s,string label){var l=ZikaoCard.Cells(d,s).FirstOrDefault(x=>x.Label==label);return l==null?null:l.Value;}
  static void CardWords530(){
   var s=CardStyle.First();var a=Dende530();var b=Orvalho530();Check(!s.IsClassic&&s.Palette=="Noite"&&s.Format=="Quadrado","o modelo ZIKAO e o padrao de quem nunca escolheu");
   Check(ZikaoCard.Headline(a,s)=="+11.0%"&&ZikaoCard.Word(a,s)=="Lucro  +$0.55"&&ZikaoCard.Title(a)=="DENDE"&&ZikaoCard.Under(a,s)=="Dendê Modelo","positivo: "+string.Join("|",Words530(a,s)));Check(ZikaoCard.Headline(b,s)=="-7.7%"&&ZikaoCard.Word(b,s).StartsWith("Prejuízo  -$0.3",StringComparison.Ordinal),"negativo: "+ZikaoCard.Word(b,s));
   Check(string.Join("|",ZikaoCard.Cells(a,s).Select(x=>x.Label+"="+x.Value))=="Comprado=$5.00|Vendido=$5.55|Duração=1h 16m|Estratégia=New Pool|Rede=BNB Chain","colunas da referencia");
   var hide=Style530("Quadrado",true);Check(ZikaoCard.Headline(a,hide)=="+11.0%"&&ZikaoCard.Word(a,hide)=="Lucro"&&Cell530(a,hide,"Comprado")=="oculto"&&Cell530(a,hide,"Vendido")=="oculto","oculto como na referencia");
   foreach(double n in new[]{0,.004,-.004}){var d=Dende530();d.Net=n;d.Percent=n/5*100;Check(ZikaoCard.Outcome(d)=="Empate"&&ZikaoCard.Headline(d,s)=="+0.1%"==(n==.004)&&ZikaoCard.Word(d,s)=="Empate  $0.00","empate "+n+": "+ZikaoCard.Headline(d,s)+" "+ZikaoCard.Word(d,s));}
   var none=Odd530()["sem-resultado"];Check(ZikaoCard.Headline(none,s)==Fmt.None&&ZikaoCard.Word(none,s)=="Sem resultado confirmado"&&Cell530(none,s,"Vendido (estimado)")==Fmt.None&&ZikaoCard.Under(none,s)==Fmt.Short(none.Address),"desconhecido nao vira zero");var open=Odd530()["aberta"];Check(ZikaoCard.Aside(open,s)=="estimado"&&Cell530(open,s,"Aberta há")!=null&&ZikaoCard.Dates(open).StartsWith("Aberta em ",StringComparison.Ordinal)&&Cell530(open,s,"Rede")=="Solana","aberta diz que e estimativa");
   s.ShowAddress=true;Check(ZikaoCard.Under(a,s)=="Dendê Modelo  ·  "+Fmt.Short(a.Address),"contrato so quando a pessoa pede");
   // A set of operations: the percentage exists only over a capital that is known, and never with a filter.
   s=CardStyle.First();Func<double?,bool,CardData> set=(capital,filtered)=>new CardData{Symbol="Geral",Network="BNB Chain",Net=3,Taken=a.Taken,Buys=3,Sells=4,Strategy="Momentum",General=new GeneralResult{Scope="Carteira única, BNB Chain",Period="Tudo",Engine="V7.4",Realized=2,Unrealized=1,Closed=4,Wins=3,Capital=capital,Filtered=filtered}};
   Check(ZikaoCard.Headline(set(300,false),s)=="+1.0%"&&ZikaoCard.Aside(set(300,false),s)=="sobre o capital inicial"&&ZikaoCard.Word(set(300,false),s)=="Lucro  +$3.00","percentual sobre o capital");foreach(var d in new[]{set(null,false),set(0,false),set(300,true)})Check(!ZikaoCard.Share(d).HasValue&&ZikaoCard.Headline(d,s)=="+$3.00"&&ZikaoCard.Word(d,s)=="Lucro","sem base nao ha percentual");Check(ZikaoCard.Headline(set(null,false),hide)=="Lucro"&&ZikaoCard.Word(set(null,false),hide)=="","sem base e oculto: so a palavra");Check(Cell530(set(300,true),s,"Motor")=="V7.4"&&Cell530(set(300,false),s,"Motor")==null,"o filtro usado aparece");
  }

  static int Count530(Bitmap b,Color c,int near){int n=0;for(int y=0;y<b.Height;y+=3)for(int x=0;x<b.Width;x+=3)if(Like(b.GetPixel(x,y),c,near))n++;return n;}
  static int[] Part530(Bitmap b,RectangleF r){var l=new List<int>();for(int y=(int)r.Y;y<r.Bottom;y+=2)for(int x=(int)r.X;x<r.Right;x+=2)l.Add(b.GetPixel(Math.Min(b.Width-1,x),Math.Min(b.Height-1,y)).ToArgb());return l.ToArray();}
  static void CardLook530(){
   Color win=CardStyle.Read("#5BEDC9"),lose=CardStyle.Read("#EB4E75"),paper=Color.FromArgb(198,189,169);
   foreach(var format in CardStyle.Formats){
    var s=Style530(format);int[] mark,logo;RectangleF corner;var size=s.Canvas;float u=Math.Min(size.Width,size.Height)/1080f,high=ZikaoCard.Strip(size);var strip=new RectangleF(0,size.Height-high,size.Width,high);
    // What is at the right of the top, where the logo is: no name, number or option may touch it.
    float side=format=="Vertical"?140:format=="Quadrado"?112:124,edge=format=="Vertical"?84:format=="Quadrado"?72:90;float logoWide=side*Brand.LogoWidth(100)/100f;corner=new RectangleF(size.Width-(edge+logoWide)*u+side*.09f*u,edge*u,logoWide*u,side*u);
    using(var b=CardArt.Draw(Dende530(),s,null,null)){Check(b.Size==size,"tamanho "+format);mark=Part530(b,strip);logo=Part530(b,corner);int up=Count530(b,win,8);Check(up>size.Width*size.Height/9/100&&Count530(b,lose,8)==0,"lucro em verde, "+format+": "+up);Check(mark.Count(c=>Like(Color.FromArgb(c),paper,4))>mark.Length*6/10,"rodape "+format);Check(logo.Count(c=>Color.FromArgb(c).GetBrightness()>.8f)>logo.Length/12,"logo no alto a direita, "+format);}
    using(var b=CardArt.Draw(Orvalho530(),s,null,null))Check(Count530(b,lose,8)>100&&Count530(b,win,8)==0,"prejuizo em rosa, "+format);
    foreach(var x in Odd530())using(var b=CardArt.Draw(x.Value,s,null,null)){
     Check(Part530(b,strip).SequenceEqual(mark),"rodape igual, "+x.Key+" "+format);Check(Part530(b,corner).SequenceEqual(logo),"nada sobre o logo, "+x.Key+" "+format);
     // Nothing leaves the margins: the columns at both edges have only the waves, the same of a card without words.
     using(var bare=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb)){using(var g=Graphics.FromImage(bare)){g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;CardArt.Backdrop(g,size,s,null);}foreach(float at in new[]{0f,size.Width-edge*u*.8f}){var area=new RectangleF(at,0,edge*u*.8f,size.Height-high-1);int off=Part530(b,area).Zip(Part530(bare,area),(p,q)=>Like(Color.FromArgb(p),Color.FromArgb(q),3)?0:1).Sum();Check(off==0,"texto dentro das margens, "+x.Key+" "+format+": "+off);}}
    }
    // Every option at its extremes: the strip stays the same, and the result never reaches it nor the name.
    using(var photo=Photo530())foreach(var palette in CardStyle.Palettes)foreach(double at in new[]{0,.5,1.0}){
     var o=Style530(format,at==.5,palette);o.Side=at;o.Height=at;o.Plate=at*100;o.Dim=at*90;o.ShowAddress=o.ShowTrades=o.ShowPicture=at>0;if(at==1){o.Ink=o.Win=o.Tone0="#C6BDA9";o.Palette=CardStyle.Own;o.Tone1=o.Tone2=o.Tone3="#17150F";}o.Clean();
     using(var b=CardArt.Draw(Orvalho530(),o,at>0?photo:null,null))Check(Part530(b,strip).SequenceEqual(mark),"nenhuma opcao muda o rodape: "+format+" "+palette+" "+at);var box=CardArt.Block(size,Orvalho530(),o);Check(box.X>=0&&box.Y>=(edge+side)*u&&box.Right<=size.Width&&box.Bottom<=size.Height-high,"resultado entre o nome e o rodape, "+format+" "+at+": "+box);}
   }
   // The square card has the measures of the approved references: where each part begins, in the picture of 1080.
   using(var b=CardArt.Draw(Dende530(),Style530("Quadrado",true),null,null)){Func<Color,int,Rectangle> where=(c,near)=>{int x0=9999,y0=9999,x1=0,y1=0;for(int y=0;y<900;y++)for(int x=0;x<1080;x++)if(Like(b.GetPixel(x,y),c,near)){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}return Rectangle.FromLTRB(x0,y0,x1,y1);};var number=where(win,2);var chip=where(paper,2);
    Check(Math.Abs(number.X-72)<12&&Math.Abs(number.Y-349)<14&&Math.Abs(number.Right-687)<24&&Math.Abs(number.Bottom-491)<14,"numero no lugar da referencia: "+number);Check(Math.Abs(chip.X-72)<4&&Math.Abs(chip.Y-243)<10&&Math.Abs(chip.Right-661)<24,"selo no lugar da referencia: "+chip);}
   Check(CardStyle.Palettes.Select(p=>string.Join("",CardStyle.TonesOf(p))).Distinct().Count()==4,"quatro paletas diferentes");
   using(var b=CardArt.Draw(Dende530(),new CardStyle{Format="Quadrado"},null,null,.3))Check(b.Width==324,"previa menor");CardArt.Draw(new CardData{Taken=DateTime.UtcNow},CardStyle.First(),null,null,.3).Dispose();
  }

  // ---- Privacy
  static string[] Chunks530(byte[] png){var l=new List<string>();for(int i=8;i+8<=png.Length;){int n=png[i]<<24|png[i+1]<<16|png[i+2]<<8|png[i+3];l.Add(System.Text.Encoding.ASCII.GetString(png,i+4,4));i+=12+n;}return l.ToArray();}
  static void CardPrivacy530(){
   string dir=NewFolder();Directory.CreateDirectory(dir);string path=Path.Combine(dir,"x.png");Func<CardData,CardStyle,byte[]> file=(d,s)=>{CardArt.SavePng(path,d,s,null,null);return File.ReadAllBytes(path);};
   Func<double,bool,CardData> one=(k,open)=>{var d=Dende530();d.Bought*=k;d.Sold*=k;d.Net*=k;d.Open=open;if(open)d.To=null;d.Rate=k>1?Rate530("BRL",d.Moment):null;return d;};
   Func<double,double?,CardData> all=(k,capital)=>new CardData{Symbol="Geral",Network="3 redes",Net=4.5*k,Taken=one(1,false).Taken,General=new GeneralResult{Scope="BNB Chain, Solana e Ethereum",Days="Todo o período",Realized=4*k,Unrealized=.5*k,Closed=2,Wins=1,Wallets=3,Capital=capital*k}};
   foreach(var format in CardStyle.Formats){var hide=Style530(format,true);hide.ShowTrades=hide.ShowAddress=true;
    foreach(bool open in new[]{false,true}){Check(file(one(1,open),hide).SequenceEqual(file(one(873.25,open),hide)),"oculto: o arquivo e o mesmo para outro valor e outra moeda, "+format);Check(!file(one(1,open),Style530(format)).SequenceEqual(file(one(873.25,open),Style530(format))),"visivel: arquivos diferentes, "+format);}
    Check(file(all(1,300),hide).SequenceEqual(file(all(873.25,300),hide))&&file(all(1,null),hide).SequenceEqual(file(all(873.25,null),hide)),"totais ocultos, "+format);}
   var h=Style530("Quadrado",true);foreach(var d in Odd530().Values.Concat(new[]{one(2,false),all(1,300),all(1,null)}))Check(Words530(d,h).All(t=>t.IndexOf('$')<0&&t.IndexOf("BRL",StringComparison.Ordinal)<0),"nenhum valor nos textos: "+string.Join("|",Words530(d,h)));
   // The file carries the picture and nothing else: no text, date, program, path or name.
   var bytes=file(one(1,false),Style530("Quadrado"));var odd=Chunks530(bytes).Distinct().Except(new[]{"IHDR","sRGB","gAMA","pHYs","IDAT","IEND","cHRM","bKGD"}).ToArray();Check(odd.Length==0,"so a imagem no arquivo: "+string.Join(" ",odd));string raw=System.Text.Encoding.ASCII.GetString(bytes);foreach(var secret in new[]{dir,Environment.UserName,Environment.MachineName}.Where(x=>x.Length>3))Check(raw.IndexOf(secret,StringComparison.OrdinalIgnoreCase)<0,"nada do computador no arquivo");
   Check(one(1,false).FileName==one(99,false).FileName&&!one(1,false).FileName.Contains("Moderado"),"nome do arquivo sem valor nem carteira");Directory.Delete(dir,true);
  }

  // ---- Currency of the card
  static void CardCoins530(){
   var was=CardRates.Read;var asked=new List<string>();var when=new DateTime(2026,12,25,4,26,31,DateTimeKind.Utc);long minute=(long)(new DateTime(2026,12,25,4,26,0)-new DateTime(1970,1,1)).TotalMilliseconds;Func<long,string,string> candle=(ms,price)=>"["+ms+",\""+price+"\",\"9\",\"1\",\"5\",\"1\",0,\"1\",1,\"1\",\"1\",\"0\"]";string answer="";
   try{
    CardRates.Forget();CardRates.Read=u=>{asked.Add(u.ToString());return answer;};answer="["+candle(minute-60000,"198.5")+","+candle(minute,"200")+","+candle(minute+60000,"999")+"]";
    var r=CardRates.Get("SOL",when);Check(Near(r.PerUsd,1/200.0)&&r.At==new DateTime(2026,12,25,4,26,0)&&r.Code=="SOL"&&r.Source.Contains("Binance"),"abertura do minuto, nunca o futuro: "+r.Words);Check(asked.Count==1&&asked[0].StartsWith("https://"+CardRates.MarketHost+"/api/v3/klines?symbol=SOLUSDT&interval=1m",StringComparison.Ordinal)&&asked[0].Contains("endTime="+minute),"pergunta so o minuto: "+asked[0]);CardRates.Get("SOL",when.AddSeconds(20));Check(asked.Count==1,"a mesma cotacao nao e pedida de novo");
    Check(r.Money(.55,true)=="+0.00275 SOL"&&r.Money(5,false)=="0.025 SOL"&&r.Money(-5,true)=="-0.025 SOL"&&r.Money(null,true)==Fmt.None&&r.Money(0,true)=="0.00 SOL"&&r.Money(2000000,false)=="10,000.00 SOL","valores em SOL: "+r.Money(.55,true)+" "+r.Money(0,true)+" "+r.Money(2000000,false));
    foreach(var bad in new[]{"[]","{}","nada","["+candle(minute+60000,"200")+"]","["+candle(minute-6*60000,"200")+"]","["+candle(minute,"0")+"]","["+candle(minute,"NaN")+"]","["+candle(minute,"-3")+"]","[[1]]"}){CardRates.Forget();answer=bad;string why=null;try{CardRates.Get("ETH",when);}catch(InvalidDataException e){why=e.Message;}Check(why!=null,"resposta que nao prova a cotacao e recusada: "+bad);}
    string bank="{\"value\":[{\"cotacaoVenda\":5.41,\"dataHoraCotacao\":\"2026-12-23 13:05:12.123\"},{\"cotacaoVenda\":5.43,\"dataHoraCotacao\":\"2026-12-24 13:04:00.1\"},{\"cotacaoVenda\":5.99,\"dataHoraCotacao\":\"2026-12-28 13:04:00.1\"}]}";CardRates.Forget();answer=bank;asked.Clear();r=CardRates.Get("BRL",when);Check(Near(r.PerUsd,5.43)&&r.At==new DateTime(2026,12,24,16,4,0).AddMilliseconds(100)&&asked[0].Contains(CardRates.BankHost),"PTAX do ultimo dia util antes da operacao: "+r.Words);Check(r.Money(.55,true)=="+R$2.99"&&r.Money(-1234.5,true)=="-R$6,703.34","valores em reais: "+r.Money(-1234.5,true));
    CardRates.Forget();string old=null;try{CardRates.Get("BRL",when.AddDays(30));}catch(InvalidDataException e){old=e.Message;}Check(old!=null,"PTAX velha demais nao vale");string later=null;try{CardRates.Get("BNB",DateTime.UtcNow.AddHours(1));}catch(InvalidDataException e){later=e.Message;}Check(later!=null,"momento futuro recusado");
    // The editor. The number of the record never changes, and a failure leaves the card in dollars, with the reason.
    CardRates.Forget();var d=Dende530();var saved=new List<CardStyle>();
    answer="["+candle((long)(d.To.Value-new DateTime(1970,1,1)).TotalMilliseconds,"800")+"]";using(var e=new CardEditor(d,Style530("Quadrado"),null,x=>saved.Add(x.Copy()))){e.Show();Application.DoEvents();
     Click530(e,"BNB");Pump(()=>e.View.Data.Rate!=null,10000,"cotacao");Check(ZikaoCard.Word(e.View.Data,e.Style)=="Lucro  +0.0006875 BNB"&&ZikaoCard.Headline(e.View.Data,e.Style)=="+11.0%"&&e.View.Data.Net==d.Net&&d.Rate==null&&ZikaoCard.Note(e.View.Data,e.Style).StartsWith("Registro em US$. 1 BNB = US$800.00",StringComparison.Ordinal),"moeda so na apresentacao: "+ZikaoCard.Word(e.View.Data,e.Style));
     CardRates.Read=u=>{throw new InvalidDataException("A fonte da cotação não respondeu.");};Click530(e,"ETH");Pump(()=>e.CoinText.StartsWith("Sem cotação",StringComparison.Ordinal),10000,"falha");Check(e.View.Data.Rate==null&&ZikaoCard.Word(e.View.Data,e.Style)=="Lucro  +$0.55"&&ZikaoCard.Note(e.View.Data,e.Style)==null,"sem cotacao o cartao fica em dolar");
     Click530(e,"USD");Check(e.View.Data.Rate==null&&e.CoinText.Contains("moeda do registro"),"de volta ao dolar");Click530(e,"ETH");e.Close();}
    Check(saved.Count==1&&saved[0].Coin=="ETH","a moeda escolhida fica guardada");
    // Two choices in a row: a late answer never replaces the newest.
    var gate=new System.Threading.ManualResetEvent(false);CardRates.Forget();CardRates.Read=u=>{if(u.ToString().Contains("SOLUSDT"))gate.WaitOne(8000);return answer;};using(var e=new CardEditor(d,Style530("Quadrado"),null,null)){e.Show();Application.DoEvents();Click530(e,"SOL");Click530(e,"ETH");Pump(()=>e.View.Data.Rate!=null,10000,"a segunda");gate.Set();for(int i=0;i<20;i++){Application.DoEvents();System.Threading.Thread.Sleep(10);}Check(e.View.Data.Rate.Code=="ETH","vale a ultima escolha");e.Close();}
   }finally{CardRates.Read=was;CardRates.Forget();}
  }
  static IEnumerable<Control> Under530(Control c){return c.Controls.Cast<Control>().SelectMany(x=>new[]{x}.Concat(Under530(x)));}
  static void Click530(Form f,string text){var b=Under530(f).OfType<ActionButton>().First(x=>x.Text==text);b.PerformClick();if(!b.CanSelect)typeof(Control).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(b,new object[]{EventArgs.Empty});Application.DoEvents();}

  // ---- Who already had a look
  static void CardOld530(){
   var js=new System.Web.Script.Serialization.JavaScriptSerializer();const string old="{\"Version\":1,\"Format\":\"Horizontal\",\"Look\":\"Azul\",\"Background\":null,\"Focus\":\"Topo\",\"HideMoney\":true,\"ShowToken\":true,\"ShowBought\":true,\"ShowSold\":false,\"ShowTrades\":true,\"ShowDuration\":true,\"ShowStrategy\":false,\"ShowDates\":true,\"X\":0.25,\"Y\":0.75,\"Dim\":30,\"Panel\":55,\"Seconds\":15,\"Gain\":\"#00FF00\",\"Loss\":\"#FF5268\",\"Text\":\"#F1F3F6\",\"Box\":\"#0A1330\",\"Back\":\"#0B1C48\",\"Accent\":\"#8AA2FF\"}";
   using(var f=Open(NewFolder())){
    File.WriteAllText(f.CardPath(),old);var s=f.LoadCard();Check(s.IsClassic&&s.Version==2&&s.Format=="Horizontal"&&s.Look=="Azul"&&s.X==.25&&s.Y==.75&&s.Panel==55&&s.Seconds==15&&s.Gain=="#00FF00"&&s.HideMoney&&!s.ShowSold,"o visual de antes continua, com tudo o que foi escolhido");
    using(var e=new CardEditor(Dende530(),s,null,f.KeepCard)){e.Show();Application.DoEvents();var offer=Under530(e).OfType<ActionButton>().Single(b=>b.Text=="Aplicar novo visual");Check(offer.Parent.Visible,"a oferta do novo visual aparece para quem tem o antigo");Click530(e,"Aplicar novo visual");
     Check(!e.Style.IsClassic&&!offer.Parent.Visible&&e.Style.Format=="Horizontal"&&e.Style.HideMoney&&!e.Style.ShowSold&&e.Style.Seconds==15&&e.Style.Win=="#00FF00","o novo visual leva as escolhas e a cor propria");Check(e.Style.X==.25&&e.Style.Back=="#0B1C48","as do antigo ficam guardadas");e.Close();}
    var now=f.LoadCard();Check(!now.IsClassic&&now.Win=="#00FF00"&&now.Gain=="#00FF00","guardado");now.Win="#123456";now.Model=CardStyle.Classic;now.Modernize();Check(now.Win=="#123456","aplicar de novo nao apaga o que foi mudado depois");
    File.Delete(f.CardPath());Check(!f.LoadCard().IsClassic,"quem nunca usou comeca no novo");f.closing=true;
   }
   var own=CardStyle.First();own.SetTone(2,"#445566");Check(own.Palette==CardStyle.Own&&own.Tones[2]=="#445566"&&own.Tones[0]==CardStyle.TonesOf("Noite")[0],"cor propria parte da paleta");own=js.Deserialize<CardStyle>(js.Serialize(own)).Clean();Check(own.Tones[2]=="#445566"&&own.Palette==CardStyle.Own,"e volta do arquivo");
   var bad=new CardStyle{Model="x",Palette="y",Tone0="verde",Win=null,Coin="XRP",Side=double.NaN,Height=-3,Plate=900}.Clean();Check(!bad.IsClassic&&bad.Palette=="Noite"&&bad.Win=="#5BEDC9"&&bad.Coin=="USD"&&bad.Side==0&&bad.Height==0&&bad.Plate==100,"arquivo mexido a mao volta ao padrao");
  }

  // ---- Totals
  static void CardTotals530(){
   try{using(var f=Window(1366,768,1,40)){
    f.Show();Split524(f.books[W]);f.ledgerBook=null;f.DemoDesk();f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();string state=State(f),key=f.ReplayKey();var b=f.Board(null,null);Check(b.Scope=="bsc|"+W&&b.Scopes.Contains(CardBoard.Everything)&&StudiesP2.Networks.All(c=>b.Scopes.Contains(CardBoard.Network+c))&&b.Scopes.Select(b.Label).Distinct().Count()==b.Scopes.Length,"o que pode ser escolhido: "+string.Join("; ",b.Scopes.Select(b.Label)));
    // The same numbers of the pages of the networks, which are the ones of the wallets.
    NetScope.Set(NetScope.Everything);var all=NetSum.Of(f.Purse());b.Scope=CardBoard.Everything;var d=b.Card();Check(Near(d.Net.Value,(all.Realized+all.Open).Value)&&Near(d.General.Realized.Value,all.Realized.Value)&&Near(d.General.Unrealized.Value,all.Open.Value)&&Near(ZikaoCard.Share(d).Value,all.ResultPct.Value)&&d.General.Closed==all.Closed&&d.General.Wins==all.Wins&&d.General.Wallets==all.Wallets,"consolidado igual ao da tela: "+d.Net+" e "+(all.Realized+all.Open));Check(ZikaoCard.Under(d,CardStyle.First())=="BNB Chain, Solana e Ethereum"&&d.Network=="3 redes","nome do consolidado");
    foreach(var c in new[]{Chains.Bsc}.Concat(StudiesP2.Networks)){NetScope.Set(c);var one=NetSum.Of(f.Purse());b.Scope=CardBoard.Network+c;d=b.Card();Check(Near(d.Net.Value,(one.Realized+one.Open).Value)&&Near(ZikaoCard.Share(d).Value,one.ResultPct.Value)&&d.Network==Chains.Find(c).Name,"rede igual a da tela, "+c);}
    b.Scope="bsc|"+W;d=b.Card();var w=f.Wallet(W);Check(Near(d.Net.Value,(w.Realized+w.OpenPnl).Value)&&Near(ZikaoCard.Share(d).Value,d.Net.Value/300*100),"carteira igual a do Portfolio");
    // Days, weeks and months are calendar parts of the same sales: the days of a month add up to the month, and every period together to the realized result.
    foreach(var scope in b.Scopes){b.Scope=scope;b.Span="Geral";double whole=b.Card().General.Realized.Value;Func<string,double> walk=span=>{b.Span=span;b.Day=b.Taken.ToLocalTime().Date;double sum=0;for(int i=0;i<(span=="Dia"?400:span=="Semana"?60:14);i++){var x=b.Card();Check(x.General.Unrealized==null&&!x.General.Current&&Near(x.Net.Value,x.General.Realized.Value),"periodo so tem o realizado");sum+=x.Net.Value;b.Step(-1);}return sum;};foreach(var span in new[]{"Dia","Semana","Mês"})Check(Math.Abs(walk(span)-whole)<1e-6,"a soma por "+span+" e o realizado, "+scope);}
    b.Scope="bsc|"+W;b.Span="Semana";b.Day=b.Taken.ToLocalTime().Date;Check(b.First.DayOfWeek==DayOfWeek.Monday&&b.Last==b.First.AddDays(6)&&!b.HasNext,"semana de segunda a domingo, sem futuro");var day=b.Day;b.Step(1);Check(b.Day==day,"nao ha periodo futuro");b.Step(-1);d=b.Card();Check(b.HasNext&&d.To.HasValue&&d.Moment==Period.Days(b.First,b.Last).To&&!ZikaoCard.Dates(d).Contains("valores de"),"periodo encerrado usa o momento do fim dele");b.Span="Mês";b.Day=new DateTime(2026,3,31);b.Step(-1);Check(b.First==new DateTime(2026,2,1)&&b.Days=="Fevereiro de 2026","mes anterior: "+b.Days);
    // Unknown stays unknown, and a capital without proof has no percentage.
    b.Span="Geral";var purse=b.Purses.First(p=>p.Chain==Chains.Solana);purse.Unread=true;b.Scope=CardBoard.Everything;d=b.Card();Check(!d.Net.HasValue&&ZikaoCard.Headline(d,CardStyle.First())==Fmt.None&&ZikaoCard.Dates(d).Contains("sem leitura de "+purse.Name),"carteira sem leitura: total ND");purse.Unread=false;purse.Capital=null;d=b.Card();Check(d.Net.HasValue&&!ZikaoCard.Share(d).HasValue,"sem capital conhecido nao ha percentual");purse.Open=null;Check(!b.Card().Net.HasValue,"posicao sem preco: total ND");
    f.books[W].Legacy=new LegacyGap{Cash=0,Time=DateTime.UtcNow};Check(f.Board(null,"bsc|"+W).Purses.First(p=>p.Key=="bsc|"+W).Capital==null,"carteira com diferenca antiga nao tem base");f.books[W].Legacy=null;
    Check(State(f)==state&&f.ReplayKey()==key,"nada mudou nas carteiras nem no motor");f.closing=true;
   }}finally{NetScope.Set(null);P2Clean();Studies.Use(null);}
  }

  static void CardNets530(){
   try{using(var f=Window(1600,900,1,40)){
    f.Show();f.DemoDesk();Application.DoEvents();int held=0,sold=0;
    foreach(var w in f.desks){var v=w.Trader.View();
     foreach(var h in v.Held){var d=f.HeldCard(HeldKey(w,h.Position));held++;Check(d!=null&&d.Open&&d.Network==Chains.Find(v.Chain).Name&&d.Symbol==h.Position.Symbol&&d.Address==h.Position.Address&&d.Bought==h.Position.Spent,"aberta em "+v.Chain);d=NetCard(v.Chain,v.Name,h,h.PriceAt.AddSeconds(20));if(h.Net.HasValue)Check(Near(d.Net.Value,h.Position.Proceeds+h.Net.Value-h.Position.Spent)&&Near(d.Percent.Value,d.Net.Value/d.Bought.Value*100),"resultado aberto igual ao da tela: "+d.Net+" "+d.Percent);else Check(!d.Net.HasValue&&!d.Percent.HasValue,"sem preco e ND");}
     foreach(var s in v.Sales){var d=f.NetCard(s.Id);if(!s.Last){Check(d==null,"venda parcial nao e resultado");continue;}sold++;Check(Near(d.Net.Value,s.TotalPnl.Value)&&Near(d.Percent.Value,s.TotalPct.Value)&&Near(d.Sold.Value-d.Bought.Value,d.Net.Value)&&d.To==s.At&&d.Sells==v.Sales.Count(x=>x.PositionId==s.PositionId),"encerrada em "+v.Chain+": "+d.Net);}
     var lost=v.Sales.FirstOrDefault(x=>x.Last);if(lost!=null){var d=NetCard(v.Chain,v.Name,lost,null,v.Sales,DateTime.UtcNow);Check(!d.Bought.HasValue&&!d.From.HasValue&&d.Net==lost.TotalPnl,"compra sem registro e ND");}}
    Check(held>0&&sold>0,"ha posicoes abertas e encerradas: "+held+" e "+sold);
    // The commands on the page.
    foreach(var net in new[]{NetScope.Everything}.Concat(StudiesP2.Networks)){f.ShowChain(net);f.Go("Portfólio");f.RenderNetwork();var s=f.sheetOn;Check(s.Main.Rows.Count==0||s.Main.Rows.Cast<DataGridViewRow>().All(r=>Convert.ToString(r.Cells[10].Value)=="Compartilhar"),"cartao em cada posicao, "+net);Check(s.Low.Rows.Cast<DataGridViewRow>().All(r=>(Convert.ToString(r.Cells[7].Value)=="Compartilhar")==(Convert.ToString(r.Cells[2].Value)=="Venda"))&&s.Low.Rows.Cast<DataGridViewRow>().Any(r=>Convert.ToString(r.Cells[7].Value)=="Compartilhar"),"cartao em cada venda final, "+net);
     using(var e=f.NetEditor()){e.Show();Application.DoEvents();Check(e.Totals.Scope==(net==NetScope.Everything?CardBoard.Everything:CardBoard.Network+net)&&e.View.Data.General!=null,"totais da rede mostrada");Fits(e,"editor das redes");e.Close();}}
    f.closing=true;
   }}finally{NetScope.Set(null);P2Clean();Studies.Use(null);}
  }

  // ---- Found by the independent review of 2027-01-02
  static bool Same530(CardData a,CardData b,CardStyle s){using(var x=CardArt.Draw(a,s,null,null,.5))using(var y=CardArt.Draw(b,s,null,null,.5)){var all=new RectangleF(0,0,x.Width,x.Height);return Part530(x,all).SequenceEqual(Part530(y,all));}}
  static void CardReview530(){
   var z=CardStyle.First();
   // A price that the wallet no longer counts is not a result, and the time on the card is the one of the price.
   foreach(var chain in StudiesP2.Networks){var x=new DeskWorld(chain,Path.Combine(NewFolder(),chain));x.Buy();x.At(1.1);x.Pass(50);var v=x.Desk.View();var h=v.Held[0];var d=NetCard(chain,v.Name,h,x.T);Check(v.Equity.HasValue&&d.Net.HasValue&&Near(d.Percent.Value,h.WholePct.Value)&&d.PricedAt==h.PriceAt&&ZikaoCard.Dates(d).EndsWith("valores de "+h.PriceAt.ToLocalTime().ToString("dd/MM HH:mm"),StringComparison.Ordinal)&&CardArt.Dates(d).EndsWith("valores de "+h.PriceAt.ToLocalTime().ToString("dd/MM HH:mm"),StringComparison.Ordinal),"preco de menos de um minuto, com a hora dele: "+ZikaoCard.Dates(d));
    x.Pass(1750);v=x.Desk.View();d=NetCard(chain,v.Name,v.Held[0],x.T);Check(!v.Equity.HasValue&&v.Held[0].Net.HasValue&&!d.Net.HasValue&&!d.Sold.HasValue&&!d.Percent.HasValue&&ZikaoCard.Headline(d,z)==Fmt.None&&d.Bought.HasValue,"preco de meia hora: ND, como o patrimonio");}
   // The same token in the two wallets of Ethereum: each row opens its own card. Positions in older books retain their cards but never add new capital to the agent.
   try{using(var f=Window(1366,768,1,40)){f.Show();f.DemoDesk();Application.DoEvents();
    Func<string,int,double,DeskWorld> eth=(name,before,times)=>{var x=new DeskWorld(Chains.Ethereum,Path.Combine(NewFolder(),name));x.T=DateTime.UtcNow.AddMinutes(-before);x.Scan.Seen.Clear();for(int i=4;i<=6;i++)x.Add(i);x.Buy();x.Buy();x.At(times);return x;};var old=eth("anterior",60,.9);var was=new DeskWork{Old=true,Switch=StudiesP2.Ethereum,Trader=old.Desk};f.desks.Add(was);
    var now=f.desks.First(w=>!w.Old&&w.Trader.Chain==Chains.Ethereum);now.Trader=eth("nova",40,1.05).Desk;Check(now.Trader.View().Held.Select(h=>h.Position.Address).Intersect(old.Desk.View().Held.Select(h=>h.Position.Address)).Any(),"o mesmo token nas duas carteiras: "+string.Join(",",now.Trader.View().Held.Select(h=>h.Position.Address))+" e "+string.Join(",",old.Desk.View().Held.Select(h=>h.Position.Address)));f.ShowChain(Chains.Ethereum);f.Go("Portfólio");f.RenderNetwork();var tags=f.sheetOn.Main.Rows.Cast<DataGridViewRow>().Select(x=>(string)x.Tag).ToArray();Check(tags.Length==now.Trader.View().Held.Length+old.Desk.View().Held.Length&&tags.Distinct().Count()==tags.Length,"uma linha por posicao");
    foreach(var w in new[]{now,was})foreach(var h in w.Trader.View().Held){var d=f.HeldCard(tags.Single(t=>t==HeldKey(w,h.Position)));Check(d.From==h.Position.Opened&&d.Bought==h.Position.Spent&&d.Wallet==w.Trader.View().Name,"o cartao e o da linha");}
    var legacy=f.LegacyMovements();var remoteLegacy=legacy.Where(row=>Equals(row.Cells[0],"Ethereum")).ToArray();Check(remoteLegacy.Count(row=>Equals(row.Cells[3],"Compra"))==old.Desk.Deals().Length&&remoteLegacy.All(row=>Convert.ToString(row.Cells[1]).Contains("anterior")),"historico legado preserva compras da Ethereum mas nao as da carteira atual");
    f.desks.Remove(was);f.desks.Add(was=new DeskWork{Old=true,Switch=StudiesP2.Ethereum,Trader=new DeskWorld(Chains.Ethereum,Path.Combine(NewFolder(),"vazia")).Desk});NetScope.Set(NetScope.Everything);var sum=AgentTotal(f.Purse());var all=f.Board(null,CardBoard.Everything).Card();Check(sum.Wallets==3&&sum.Reference<NetSum.Of(f.Purse()).Reference&&Near(all.General.Capital.Value,sum.Reference)&&all.General.Wallets==sum.Wallets,"a base e a da tela: "+all.General.Capital+" e "+sum.Reference);f.desks.Remove(was);
    // A wallet that could not be read leaves nothing complete, and the warning does not depend on the dates.
    var b=f.Board(null,CardBoard.Everything);b.Purses.First(p=>p.Chain==Chains.Solana).Unread=true;b.Purses.First(p=>p.Chain==Chains.Ethereum).Open=null;var miss=b.Card();foreach(bool dates in new[]{true,false}){var s=Style530("Quadrado");s.ShowDates=dates;s.ShowTrades=true;Check(Cell530(miss,s,"Acertos")==Fmt.None&&Cell530(miss,s,"Operações")==Fmt.None,"contagem incompleta e ND");string line=ZikaoCard.Line(miss,s),other=CardArt.Line(miss,s);Check(new[]{line,other}.All(t=>t.IndexOf("sem leitura de ",StringComparison.OrdinalIgnoreCase)>=0&&t.Contains("sem preço recente em ")),"o aviso fica, datas "+dates+": "+line);
     foreach(var model in CardStyle.Models){s.Model=model;var plain=miss.Copy();plain.General=new GeneralResult{Title=miss.General.Title,Scope=miss.General.Scope,Period=miss.General.Period,Days=miss.General.Days,Closed=miss.General.Closed,Wins=miss.General.Wins,Wallets=miss.General.Wallets,Realized=miss.General.Realized,Capital=miss.General.Capital,LostQuarantine=true,Quarantined=miss.General.Quarantined,Missing=miss.General.Missing+" e outra"};Check(!Same530(miss,plain,s),"o aviso esta no desenho, "+model+", datas "+dates);}}
    Check(CardArt.Lines(miss,z).Where(l=>l.Label=="Taxa de acerto"||l.Label=="Operações").All(l=>l.Value==Fmt.None),"no classico tambem");f.closing=true;
   }}finally{NetScope.Set(null);P2Clean();Studies.Use(null);}
   // Both models say the rate and the currency of the record whenever another currency is on the card, with or without the dates.
   foreach(var model in CardStyle.Models)foreach(var format in CardStyle.Formats)foreach(bool dates in new[]{true,false}){var s=Style530(format);s.Model=model;s.ShowDates=dates;var a=Dende530();a.Rate=Rate530("BRL",a.Moment);var b=a.Copy();b.Rate=Rate530("BRL",a.Moment);b.Rate.Source="outra fonte";Check(ZikaoCard.Note(a,s).StartsWith("Registro em US$",StringComparison.Ordinal)&&!Same530(a,b,s),"a nota da moeda esta no desenho, "+model+" "+format+", datas "+dates);var box=CardArt.Block(s.Canvas,a,s);Check(box.Bottom<=s.Canvas.Height*.95f,"e cabe");s.HideMoney=true;Check(Same530(a,b,s),"com valores ocultos nao ha moeda nem nota");}
  }

  static void CardEditor530(){
   // On a screen smaller than the window, as in the machine of the tests, the options keep their width and the preview takes all the rest.
   foreach(var x in new[]{new{W=1366,H=768,D=1.0},new{W=1600,H=900,D=1.0},new{W=1920,H=1080,D=1.25},new{W=2560,H=1440,D=1.5}})using(var f=Window(x.W,x.H,x.D,40)){
    f.Show();Split524(f.books[W]);f.ledgerBook=null;f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();string where=x.W+" a "+x.D*100+"%";
    foreach(bool total in new[]{false,true})using(var e=total?f.GeneralEditor():new CardEditor(Dende530(),CardStyle.First(),null,null)){
     e.Show(f);Application.DoEvents();Check(Environment.OSVersion.Platform==PlatformID.Win32NT||e.Width<=x.W&&e.Height<=x.H,"o editor cabe na janela, "+where+": "+e.Size);Check(e.FormBorderStyle==FormBorderStyle.None&&(Screen.FromControl(e).WorkingArea.Width<x.W?e.View.Width>=e.ClientSize.Width-Theme.S(380):e.View.Width>e.ClientSize.Width*.55),"previa grande a esquerda, "+where+": "+e.View.Width+" de "+e.ClientSize.Width);Fits(e,"editor "+where);
     foreach(bool deep in new[]{false,true}){e.Advanced=deep;Application.DoEvents();foreach(var c in Under530(e).Where(c=>c.Visible&&(c is ActionButton||c is Toggle||c is Picker||c is NumberField||c is Label))){var p=c.Parent;Check(c.Width==0||c.Right<=p.Width+1||p is SegmentBar&&c.Right<=p.Width+1,"controle inteiro, "+where+": "+c.Text);if(!(c is Label)&&c.Text.Length>0&&(c is ActionButton))Check(Draw.Width(c.Text,c.Font)<=c.Width,"texto inteiro: "+c.Text);}}
     e.Close();}
    f.closing=true;}
   Theme.Scale=1;
   using(var f=Window(1600,900,1,40)){
    f.Show();Split524(f.books[W]);f.ledgerBook=null;f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();string dir=NewFolder();Directory.CreateDirectory(dir);string png=Path.Combine(dir,"a.png"),pic=Path.Combine(dir,"fundo.png");using(var b=Photo530())b.Save(pic,ImageFormat.Png);
    using(var e=f.GeneralEditor()){
     e.Show();Application.DoEvents();var screen=e.View.Data;Check(Near(screen.Net.Value,f.generalCard.Net.Value)&&e.Totals.Span=="Tela","abre com os numeros da tela");
     // Each choice shows at once, and what is saved is what is shown.
     Action<string> same=what=>{e.Png(png);using(var b=new Bitmap(png))using(var want=CardArt.Draw(e.View.Data,e.Style,e.View.Picture,null)){int diff=0;for(int y=0;y<b.Height;y+=5)for(int c=0;c<b.Width;c+=5)if(b.GetPixel(c,y).ToArgb()!=want.GetPixel(c,y).ToArgb())diff++;Check(b.Size==e.Style.Canvas&&diff==0,"o arquivo e a previa: "+what+", "+diff);}};
     foreach(var t in new[]{new{T="1080×1920",F="Vertical"},new{T="1920×1080",F="Horizontal"},new{T="1080×1080",F="Quadrado"}}){Click530(e,t.T);Check(e.Style.Format==t.F,"formato "+t.T);same(t.F);}
     Click530(e,"Dia");Check(e.View.Data.General.Title=="PnL diário"&&!e.View.Data.General.Current,"dia");same("dia");Click530(e,"Mês");Check(e.View.Data.General.Title=="PnL mensal","mes");Click530(e,"Geral");Check(e.View.Data.General.Title=="PnL geral","geral");Click530(e,"Tela");Check(Near(e.View.Data.Net.Value,screen.Net.Value),"volta aos filtros da tela");
     e.Open(pic);Pump(()=>e.View.Picture!=null,10000,"imagem");Check(e.Style.LastPicture==pic,"ultima imagem");same("imagem");Click530(e,"Cor");Check(e.Style.Background==null&&e.View.Picture==null,"so cor");Click530(e,"Imagem");Pump(()=>e.View.Picture!=null,10000,"a imagem de antes volta sem perguntar");
     e.Advanced=true;Application.DoEvents();Click530(e,"Clássico");Check(e.Style.IsClassic,"modelo classico nas avancadas");same("classico");Click530(e,"ZIKAO");Check(!e.Style.IsClassic,"e de volta");
     // Dragging, with the mouse of Windows replaced by its events.
     var at=e.View.Fit();Action<string,int,int> mouse=(name,mx,my)=>typeof(Control).GetMethod(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(e.View,new object[]{new MouseEventArgs(MouseButtons.Left,1,mx,my,0)});int px=at.X+at.Width/3,py=at.Y+at.Height/2;mouse("OnMouseDown",px,py);mouse("OnMouseMove",px+at.Width/2,py-at.Height);mouse("OnMouseUp",px,py);Check(e.Style.Side==1&&e.Style.Height==0,"arrastar muda o lado e a altura: "+e.Style.Side+" "+e.Style.Height);same("arrastado");e.Close();
    }
    // The way of the buttons: dark layer, modal editor and the focus back to the program.
    int seen=0;string size=null;using(var t=new Timer{Interval=150}){t.Tick+=delegate{var o=Application.OpenForms.OfType<CardEditor>().FirstOrDefault();if(o==null)return;t.Stop();// Windows does not let a window be larger than the screen, and the one of the tests is small: what counts is that the visible part is covered.
     var need=Rectangle.Intersect(f.RectangleToScreen(f.ClientRectangle),Screen.FromControl(f).Bounds);var veils=Application.OpenForms.OfType<CardVeil>().ToArray();seen=veils.Count(v=>v.Visible&&v.Bounds.Contains(need));size=string.Join(" ",veils.Select(v=>v.Bounds))+" para "+need;o.Close();};t.Start();using(var e=new CardEditor(Dende530(),CardStyle.First(),null,null))f.ShowCard(e);}
    Check(seen==1,"camada escura atras do editor: "+seen+", "+size);Check(!Application.OpenForms.OfType<CardVeil>().Any()&&f.Enabled,"e some com ele");
    var again=f.LoadCard();Check(again.Side==1&&again.Background==pic&&!again.IsClassic,"preferencias guardadas");Directory.Delete(dir,true);f.closing=true;
   }
  }

  // The film of the new model. Only Windows has the encoder.
  static void CardFilm530(){
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT){Console.WriteLine("  MP4 do modelo ZIKAO NAO verificado aqui: so existe no Windows.");return;}
   string dir=NewFolder();Directory.CreateDirectory(dir);string plain=Path.Combine(dir,"origem.mp4");File.WriteAllBytes(plain,Convert.FromBase64String(Mp4Plain));double length;
   foreach(var format in CardStyle.Formats){
    string film=Path.Combine(dir,format+".mp4");var s=Style530(format,format=="Quadrado");CardArt.SaveVideo(film,Dende530(),s,plain,null,null,null);double worst=0,top=0;int frames=0;
    using(var still=CardArt.Draw(Dende530(),s,null,null))MediaFoundation.Run(()=>{using(var r=new VideoReader(film)){length=r.Seconds;Check(Math.Abs(length-1)<=1.0/30,"duracao da origem, "+format+": "+length);foreach(double t in new[]{0,.3,.6,.9}){var b=r.At(t);frames++;Check(b.Size==s.Canvas,"tamanho "+b.Size);int high=(int)ZikaoCard.Strip(b.Size);double sum=0;int n=0;for(int y=b.Height-high+2;y<b.Height-4;y+=3)for(int x=0;x<b.Width;x+=3){var p=b.GetPixel(x,y);var q=still.GetPixel(x,y);sum+=Math.Abs(p.R-q.R)+Math.Abs(p.G-q.G)+Math.Abs(p.B-q.B);n+=3;}worst=Math.Max(worst,sum/n);int green=Count530(b,CardStyle.Read("#5BEDC9"),40);top=green;Check(green>300,"resultado visivel em "+t+" s, "+format+": "+green);}}});
    Check(frames==4&&worst<14,"selo e rodape do primeiro ao ultimo quadro, "+format+", diferenca media "+worst.ToString("0.0"));string raw=System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(film));foreach(var secret in new[]{dir,Environment.UserName,Environment.MachineName}.Where(x=>x.Length>3))Check(raw.IndexOf(secret,StringComparison.OrdinalIgnoreCase)<0,"nada do computador no MP4");
    Console.WriteLine("::notice title=MP4 do modelo ZIKAO "+format+"::4 quadros, diferenca media do rodape "+worst.ToString("0.0",CultureInfo.InvariantCulture)+" de 255, duracao igual a da origem.");}
   Directory.Delete(dir,true);
  }

  static void Captures530(string folder,string only){
   if(only!=null&&!only.Split(',').Any(x=>"530-cartao".StartsWith(x)||x.StartsWith("530-")))return;Func<string,bool> want=n=>only==null||only.Split(',').Any(x=>n.StartsWith(x)||x=="530-");
   Action<string,CardData,CardStyle> png=(n,d,s)=>{if(want(n))CardArt.SavePng(Path.Combine(folder,n+".png"),d,s,null,null);};
   foreach(var f in CardStyle.Formats){string k=f.ToLowerInvariant();png("530-positivo-"+k,Dende530(),Style530(f));png("530-negativo-"+k,Orvalho530(),Style530(f));png("530-oculto-"+k,Dende530(),Style530(f,true));}
   foreach(var q in CardStyle.Palettes)png("530-paleta-"+q.ToLowerInvariant(),q=="Vinho"?Orvalho530():Dende530(),Style530("Quadrado",false,q));
   foreach(var x in Odd530())foreach(var f in CardStyle.Formats)png("530-extremo-"+x.Key+"-"+f.ToLowerInvariant(),x.Value,Style530(f));
   using(var photo=Photo530())foreach(var f in CardStyle.Formats)if(want("530-imagem-"))CardArt.SavePng(Path.Combine(folder,"530-imagem-"+f.ToLowerInvariant()+".png"),Dende530(),Style530(f),photo,null);
   foreach(var c in new[]{"BRL","BNB","SOL","ETH"}){var d=Dende530();d.Rate=Rate530(c,d.Moment);png("530-moeda-"+c.ToLowerInvariant(),d,Style530("Quadrado"));}
   png("530-oculto-negativo-quadrado",Orvalho530(),Style530("Quadrado",true));
   // The editor as Windows shows it, over the program.
   Action<string,int,int,double,Func<MainForm,CardEditor>,Action<CardEditor>> shot=(n,w,h,scale,make,act)=>{if(!want(n))return;using(var f=Window(w,h,scale,40)){f.Show();Split524(f.books[W]);f.ledgerBook=null;f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();using(var veil=new CardVeil(f))using(var e=make(f)){veil.Show(f);e.Show(f);Application.DoEvents();act(e);Application.DoEvents();e.Refresh();e.Top=e.Top;using(var b=Snap530(f,e))b.Save(Path.Combine(folder,n+".png"),ImageFormat.Png);e.Close();}f.closing=true;}Theme.Scale=1;};
   Func<MainForm,CardEditor> win=f=>new CardEditor(Dende530(),CardStyle.First(),null,null);
   shot("530-editor",1600,900,1,win,e=>{});shot("530-editor-1366",1366,768,1,win,e=>{});shot("530-editor-125",1920,1080,1.25,win,e=>{});shot("530-editor-avancado",1600,900,1,win,e=>{e.Advanced=true;});shot("530-editor-geral",1600,900,1,f=>f.GeneralEditor(),e=>{});shot("530-editor-antigo",1600,900,1,f=>new CardEditor(Dende530(),new CardStyle{Version=1}.Clean(),null,null),e=>{});
   // The networks, with the wallets of the demonstration.
   Func<MainForm,string,string,CardEditor> nets=(f,scope,span)=>{f.DemoDesk();var b=f.Board(null,scope);b.Span=span;return new CardEditor(b,CardStyle.First(),null);};
   shot("530-editor-redes",1600,900,1,f=>nets(f,CardBoard.Everything,"Geral"),e=>{});shot("530-editor-semana",1600,900,1,f=>nets(f,CardBoard.Network+Chains.Solana,"Semana"),e=>{});
   if(want("530-geral")||want("530-redes"))using(var f=Window(1366,768,1,40)){f.Show();f.DemoDesk();Application.DoEvents();foreach(var x in new[]{new{N="530-geral-consolidado",S=CardBoard.Everything,P="Geral"},new{N="530-geral-solana-mes",S=CardBoard.Network+Chains.Solana,P="Mês"},new{N="530-geral-ethereum-dia",S=CardBoard.Network+Chains.Ethereum,P="Dia"},new{N="530-geral-carteira-semana",S="bsc|"+W,P="Semana"}}){var b=f.Board(null,x.S);b.Span=x.P;foreach(var k in CardStyle.Formats)png(x.N+"-"+k.ToLowerInvariant(),b.Card(),Style530(k));}f.closing=true;}
   Console.WriteLine("capturas 530");
  }
 }
}
