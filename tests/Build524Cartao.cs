using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Build 524, item 7: card with the result of a position. Fictitious trades, only in tests.
 public partial class MainForm {
  static Dictionary<string,Action> Build524b(){return new Dictionary<string,Action>{{"524 cartao numeros",CardNumbers524},{"524 cartao arquivo final",CardFile524},{"524 cartao desenho",CardDrawing524},{"524 cartao editor",CardEditor524},{"524 cartao video",Video524}};}

  static LedgerPosition Sample524(double sold,double partial){
   string a=Hash(77);var at=new DateTime(2026,12,20,15,0,0,DateTimeKind.Utc);var b=new Book();b.History.Add(Buy524(a,5,at));if(partial>0)b.History.Add(Sell524(a,partial,partial-2.5,null,at.AddMinutes(30)));b.History.Add(Sell524(a,sold,sold-(partial>0?2.5:5),sold+partial-5,at.AddMinutes(95)));return Ledger.Build(b).Single();
  }
  static void CardNumbers524(){
   var p=Sample524(4,3.5);var now=DateTime.UtcNow;var d=CardData.Of(p,null,"Teste",now);var s=new CardStyle();
   Check(Near(d.Bought.Value,p.Trades.Where(t=>t.Side==Ledger.Purchase).Sum(t=>t.Amount))&&Near(d.Sold.Value,p.Trades.Where(t=>t.Side==Ledger.Sale).Sum(t=>t.Amount))&&Near(d.Net.Value,p.Trades.Last().OutcomePnl.Value)&&Near(d.Percent.Value,50)&&d.Buys==1&&d.Sells==2&&Near(d.Minutes.Value,95),"numeros iguais aos do registro");
   Check(CardArt.Headline(d,s)=="+$2.50"&&CardArt.Second(d,s)=="+50.0%"&&CardArt.Lines(d,s).Count==5,"textos do cartao: "+CardArt.Headline(d,s));
   // Hidden money: no amount may be left in any text.
   s.HideMoney=true;var texts=CardArt.Lines(d,s).SelectMany(l=>new[]{l.Label,l.Value}).Concat(new[]{CardArt.Headline(d,s),CardArt.Second(d,s)??"",CardArt.State(d),CardArt.Dates(d)}).ToArray();Check(texts.All(x=>x.IndexOf('$')<0&&!x.Contains("Comprado")&&!x.Contains("Vendido"))&&CardArt.Headline(d,s)=="+50.0%","valores ocultos nao deixam nenhum valor");
   // Without the purchase, the return and the time are unknown. A finished position without its record has no result.
   var b=new Book();b.History.Add(Sell524(Hash(5),3,.5,.5,now.AddMinutes(-9)));var lost=CardData.Of(Ledger.Build(b).Single(),null,"x",now);Check(!lost.Bought.HasValue&&!lost.Percent.HasValue&&!lost.Minutes.HasValue&&Near(lost.Net.Value,.5)&&CardArt.Second(lost,new CardStyle())==Fmt.None,"compra ausente e ND, nao zero");
   b=new Book();b.History.Add(Buy524(Hash(6),5,now.AddMinutes(-9)));var ghost=CardData.Of(Ledger.Build(b).Single(),null,"x",now);Check(!ghost.Net.HasValue&&!ghost.Sold.HasValue&&CardArt.State(ghost)=="Resultado sem registro","encerramento ausente e ND");
   // Open position: partial sale plus the estimated exit, or unknown without a price.
   string a=Hash(8);b=new Book();b.History.Add(Buy524(a,5,now.AddMinutes(-60)));b.History.Add(Sell524(a,3,.5,null,now.AddMinutes(-20)));b.Positions.Add(new Position{Address=a,Symbol="X",Qty=1,Cost=2.5,Created=now.AddMinutes(-60)});var open=Ledger.Build(b).Single();var with=CardData.Of(open,2.6,"x",now);var none=CardData.Of(open,null,"x",now);
   Check(with.Open&&Near(with.Sold.Value,5.6)&&Near(with.Net.Value,.6)&&Near(with.Percent.Value,12)&&with.Minutes>59&&with.Minutes<61&&CardArt.State(with).Contains("estimado"),"posicao aberta soma a parcial e a saida estimada");Check(!none.Net.HasValue&&!none.Sold.HasValue&&CardArt.Headline(none,new CardStyle())==Fmt.None,"sem preco o resultado e ND");
   Check(d.FileName.StartsWith("pnl-paper-",StringComparison.Ordinal)&&new CardData{Symbol="../\\:*?",Taken=now}.FileName.StartsWith("pnl-paper-token-",StringComparison.Ordinal),"nome do arquivo sem caracteres do simbolo");
   // The card of a real cycle of the engine.
   using(var f=Open(NewFolder())){
    f.book=f.books[W];double before=f.book.Cash;string ca=Hash(9);var t0=Safe(Quote(PoolA,1));t0.Address=t0.Permission.Address=ca;f.tokens[ca]=t0;f.TrackQuotes(new[]{t0});Check(f.BuyCore(t0,5,"teste",null,"Momentum"),"compra do motor");var live=f.Card(f.Positions().Single());var pos=f.book.Positions[0];Check(live.Open&&Near(live.Sold.Value,NetSell524(f,pos,t0))&&live.Net<0,"aberta usa a mesma saida estimada da carteira");
    t0.Seen=DateTime.UtcNow.AddMinutes(-5);f.trackedQuotes.Clear();Check(!f.Card(f.Positions().Single()).Net.HasValue,"cotacao antiga nao vira resultado");var up=Safe(Quote(PoolA,1.4));up.Address=ca;up.Seen=DateTime.UtcNow;f.tokens[ca]=up;f.TrackQuotes(new[]{up});f.SellCore(pos,up,1,"Saida virtual: teste",true);var done=f.Card(f.Positions().Single());Check(!done.Open&&Near(done.Net.Value,f.book.Cash-before),"encerrada igual a variacao do caixa");f.closing=true;
   }
  }
  static double NetSell524(MainForm f,Position p,Token t){return f.NetSell(p,t,1);}

  // Retest asked by the ChatGPT review of 2026-12-27: the saved file, the partial sale, the wallet on the screen and its change.
  static void CardFile524(){
   string dir=NewFolder();Directory.CreateDirectory(dir);Func<CardData,CardStyle,string,byte[]> save=(d,s,name)=>{string path=Path.Combine(dir,name);CardArt.SavePng(path,d,s,null,null);return File.ReadAllBytes(path);};
   // Two results with the same return and very different money. With the values hidden the two files must be the same, byte by byte: no value is left in the
   // picture nor in the data of the file. With the values shown they must differ.
   Func<double,CardData> result=k=>new CardData{Symbol="TESTE",Address=Hash(1),Strategy="Momentum",Wallet="Moderado",Bought=5*k,Sold=7.5*k,Net=2.5*k,Percent=50,Minutes=95,Buys=1,Sells=2,From=new DateTime(2026,12,20,15,0,0,DateTimeKind.Utc),To=new DateTime(2026,12,20,16,35,0,DateTimeKind.Utc),Taken=new DateTime(2026,12,20,17,0,0,DateTimeKind.Utc)};
   foreach(var format in CardStyle.Formats){
    var hidden=new CardStyle{Format=format,HideMoney=true};var shown=new CardStyle{Format=format};Check(save(result(1),hidden,"a.png").SequenceEqual(save(result(1234.5),hidden,"b.png")),"valores ocultos: arquivos iguais para valores diferentes, "+format);
    Check(!save(result(1),shown,"a.png").SequenceEqual(save(result(1234.5),shown,"b.png")),"valores visiveis: arquivos diferentes, "+format);
    // The PAPER MODE strip of the saved file, with money hidden or not, is the one that the drawing always makes.
    int[] mark;using(var b=CardArt.Draw(result(1),shown,null,null))mark=Strip524(b);Check(mark.Distinct().Count()>3,"faixa desenhada");foreach(var s in new[]{hidden,shown}){save(result(3),s,"c.png");using(var b=new Bitmap(Path.Combine(dir,"c.png")))Check(b.Size==s.Canvas&&Strip524(b).SequenceEqual(mark),"PAPER MODE no arquivo salvo, "+format);}
   }
   Check(result(1).FileName==result(1234.5).FileName,"nome do arquivo sem valores");
   // The same token in two wallets, one with a partial sale. The screen, the card and the totals follow the wallet shown.
   using(var f=Window(1600,900,1,40)){
    f.Show();string other="Moderado",ca=Hash(4242);Check(other!=W&&f.books.ContainsKey(other),"duas carteiras");var at=DateTime.UtcNow.AddHours(-3);Action<string,double,double> trade=(name,part,rest)=>{var b=f.books[name];b.History.Clear();b.Positions.Clear();b.History.Add(Buy524(ca,5,at));if(part>0)b.History.Add(Sell524(ca,part,part-2.5,null,at.AddMinutes(20)));b.History.Add(Sell524(ca,rest,rest-(part>0?2.5:5),part+rest-5,at.AddMinutes(50)));};
    trade(W,3.5,4);trade(other,0,4.2);
    foreach(var x in new[]{new{Name=W,Net=2.5,Sells=2},new{Name=other,Net=-.8,Sells=1},new{Name=W,Net=2.5,Sells=2}}){
     f.portfolioView.SelectedItem=x.Name;Application.DoEvents();f.Go("Portfólio",6);var p=f.Positions().Single();var d=f.Card(p);Check(f.BookName()==x.Name&&d.Wallet==x.Name&&Near(d.Net.Value,x.Net)&&d.Sells==x.Sells&&Near(d.Bought.Value,5),"cartao da carteira exibida, "+x.Name+": "+d.Net);
     Check(f.closedGrid.RowCount==1&&f.closedGrid.Rows[0].Cells.Cast<DataGridViewCell>().Any(c=>Convert.ToString(c.Value)==Fmt.Signed(x.Net)),"lista de encerradas de "+x.Name);Check(Near(BookStats.Of(f.Positions(),Period.All).NetClosed,x.Net),"desempenho de "+x.Name);
     using(var e=f.Editor(p)){string png=Path.Combine(dir,"editor.png");e.Show();Application.DoEvents();
      // Changing the wallet behind the open editor does not change the result being shared.
      f.portfolioView.SelectedItem=x.Name==W?other:W;Application.DoEvents();e.Png(png);using(var b=new Bitmap(png))using(var want=CardArt.Draw(d,e.Style,null,null)){int diff=0;for(int y=0;y<b.Height;y+=4)for(int c=0;c<b.Width;c+=4)if(b.GetPixel(c,y).ToArgb()!=want.GetPixel(c,y).ToArgb())diff++;Check(b.Size==want.Size&&diff==0,"arquivo salvo mostra a posicao escolhida, "+x.Name+": "+diff);}
      e.Close();}
    }
    // The open position after a partial sale made by the engine: the card and the cash agree.
    f.portfolioView.SelectedItem=other;Application.DoEvents();var book=f.books[other];book.History.Clear();book.Positions.Clear();f.ledgerBook=null;double cash=book.Cash;var q=Safe(Quote(PoolA,1));string ca2=Hash(77);q.Address=q.Permission.Address=ca2;f.tokens[ca2]=q;f.TrackQuotes(new[]{q});Check(f.BuyCore(q,5,"teste",null,"Momentum"),"compra");
    var up=Safe(Quote(PoolA,1.8));up.Address=up.Permission.Address=ca2;up.Seen=DateTime.UtcNow;f.tokens[ca2]=up;f.TrackQuotes(new[]{up});var pos=book.Positions.Single();f.SellCore(pos,up,.5,"Saida virtual: take profit parcial",true);var open=f.Card(f.Positions().Single());Check(open.Open&&open.Sells==1&&Near(open.Net.Value,book.Cash+f.NetSell(pos,up,1)-cash),"parcial do motor: resultado do cartao igual ao caixa mais a saida estimada: "+open.Net);
    f.SellCore(pos,up,1,"Saida virtual: teste",true);var done=f.Card(f.Positions().Single());Check(!done.Open&&done.Sells==2&&Near(done.Net.Value,book.Cash-cash),"encerrada depois da parcial igual a variacao do caixa");f.closing=true;
   }Directory.Delete(dir,true);
  }

  static Color At(Bitmap b,double x,double y){return b.GetPixel(Math.Min(b.Width-1,(int)(b.Width*x)),Math.Min(b.Height-1,(int)(b.Height*y)));}
  static bool Like(Color a,Color b,int tolerance){return Math.Abs(a.R-b.R)<=tolerance&&Math.Abs(a.G-b.G)<=tolerance&&Math.Abs(a.B-b.B)<=tolerance;}
  static int[] Strip524(Bitmap b){int h=(int)(92*Math.Min(b.Width,b.Height)/1080f)-2;var list=new List<int>();for(int y=b.Height-h;y<b.Height;y+=3)for(int x=0;x<b.Width;x+=3)list.Add(b.GetPixel(x,y).ToArgb());return list.ToArray();}
  static Bitmap Quarters(int w,int h){var b=new Bitmap(w,h,PixelFormat.Format32bppRgb);using(var g=Graphics.FromImage(b)){g.FillRectangle(Brushes.Red,0,0,w/2,h/2);g.FillRectangle(Brushes.Lime,w/2,0,w-w/2,h/2);g.FillRectangle(Brushes.Blue,0,h/2,w/2,h-h/2);g.FillRectangle(Brushes.White,w/2,h/2,w-w/2,h-h/2);}return b;}
  static void CardDrawing524(){
   var win=CardData.Of(Sample524(4,3.5),null,"Teste",DateTime.UtcNow);var loss=CardData.Of(Sample524(3,0),null,"Teste",DateTime.UtcNow);
   using(var back=Quarters(300,200))foreach(var format in CardStyle.Formats){
    var plain=new CardStyle{Model=CardStyle.Classic,Format=format};int[] mark;using(var b=CardArt.Draw(win,plain,null,null)){Check(b.Size==plain.Canvas,"tamanho "+format);mark=Strip524(b);int gold=mark.Count(c=>Like(Color.FromArgb(c),Color.FromArgb(243,186,47),6)),ink=mark.Count(c=>Like(Color.FromArgb(c),Color.FromArgb(11,13,16),20));Check(gold>mark.Length/2&&ink>50,"faixa PAPER MODE "+format+", "+gold+" e "+ink+" de "+mark.Length);}
    // Every option at its extreme, and the strip is the same, pixel by pixel.
    foreach(var look in CardStyle.Looks)foreach(double at in new[]{0.0,1.0}){var s=new CardStyle{Model=CardStyle.Classic,Format=format,HideMoney=at>0,ShowToken=at==0,ShowTrades=at==0,X=at,Y=at,Dim=at*90,Panel=at*100,Focus=at>0?"Base":"Topo"};s.Use(look);s.Back=s.Box=s.Accent=s.Text=at>0?"#F3BA2F":"#0B0D10";s.Clean();using(var b=CardArt.Draw(at>0?loss:win,s,back,null))Check(Strip524(b).SequenceEqual(mark),"nenhuma opcao muda a marca: "+format+" "+look+" "+at);
     var box=CardArt.Block(s.Canvas,win,s);Check(box.X>=0&&box.Y>=0&&box.Right<=s.Canvas.Width&&box.Bottom<=s.Canvas.Height-92,"bloco dentro da imagem e fora da marca "+format);}
   }
   Check(!typeof(CardStyle).GetFields().Any(f=>f.Name.IndexOf("paper",StringComparison.OrdinalIgnoreCase)>=0||f.Name.IndexOf("mark",StringComparison.OrdinalIgnoreCase)>=0),"o estilo gravado nao tem como desligar a marca");
   // A style file edited by hand cannot break the drawing.
   var bad=new CardStyle{Format="x",Look=null,Gain="red",Text=null,X=double.NaN,Y=9,Dim=-5,Panel=900,Seconds=9999,Focus="?"}.Clean();Check(bad.Format=="Vertical"&&bad.Gain=="#22D3A1"&&bad.X==.5&&bad.Y==1&&bad.Dim==0&&bad.Panel==100&&bad.Seconds==5,"estilo invalido volta ao padrao");
   var huge=new CardData{Symbol=new string('W',80),Strategy=new string('x',90),Bought=1e12,Sold=9e12,Net=8e12,Percent=800,Buys=900,Sells=900,Minutes=1e6,Taken=DateTime.UtcNow};foreach(var format in CardStyle.Formats)using(CardArt.Draw(huge,new CardStyle{Format=format},null,null,.3)){}using(CardArt.Draw(new CardData{Taken=DateTime.UtcNow},new CardStyle(),null,null,.3)){}
   // PNG: complete file, right size, no temporary left, and a failure keeps the older file.
   string dir=NewFolder();Directory.CreateDirectory(dir);string png=Path.Combine(dir,"cartao.png");CardArt.SavePng(png,win,new CardStyle(),null,null);using(var b=new Bitmap(png))Check(b.Width==1080&&b.Height==1920,"PNG vertical");CardArt.SavePng(png,win,new CardStyle{Format="Horizontal"},null,null);using(var b=new Bitmap(png))Check(b.Width==1920&&b.Height==1080,"PNG substituido");Check(Directory.GetFiles(dir).Length==1,"nenhum arquivo temporario");
   // Background files: a valid picture, a turned photo, a text with the wrong name and an empty file.
   string pic=Path.Combine(dir,"fundo.jpg");using(var b=Quarters(400,200))b.Save(pic,ImageFormat.Png);using(var b=CardArt.Load(pic))Check(b.Width==400&&Like(At(b,.1,.1),Color.Red,3)&&Like(At(b,.9,.9),Color.White,3),"imagem de fundo");File.Delete(pic);
   foreach(var content in new[]{"isto nao e uma imagem",""}){File.WriteAllText(pic,content);bool refused=false;try{CardArt.Load(pic).Dispose();}catch(InvalidDataException){refused=true;}Check(refused,"arquivo que nao e imagem recusado");}
   using(var wide=Quarters(800,100)){var s=new CardStyle{Model=CardStyle.Classic,Format="Quadrado",Dim=0,Panel=0,ShowToken=false,ShowTrades=false,ShowBought=false,ShowSold=false,ShowDates=false,ShowDuration=false,ShowStrategy=false,Focus="Esquerda",Y=0};using(var b=CardArt.Draw(win,s,wide,null))Check(Like(At(b,.02,.02),Color.Red,3)&&Like(At(b,.98,.02),Color.Red,3)&&Like(At(b,.02,.88),Color.Blue,3),"fundo cobre tudo sem deformar, pela parte escolhida");}
   Directory.Delete(dir,true);
  }

  static void Pump(Func<bool> until,int ms,string what){var clock=Stopwatch.StartNew();while(!until()){Application.DoEvents();Thread.Sleep(5);if(clock.ElapsedMilliseconds>ms)throw new Exception("FALHOU: tempo esgotado: "+what);}}
  static void CardEditor524(){
   using(var f=Window(1600,900,1,40)){
    f.Show();Split524(f.books[W]);f.ledgerBook=null;string key=f.ReplayKey(),state=State(f);f.Go("Portfólio",6);Check(f.closedGrid.RowCount>0&&f.closedGrid.Rows.Cast<DataGridViewRow>().All(r=>Convert.ToString(r.Cells[12].Value)=="Compartilhar"),"botao em cada posicao encerrada");
    f.portfolioPages.Index=0;f.RenderBook();Check(f.positions.RowCount>0&&f.positions.Rows.Cast<DataGridViewRow>().All(r=>Convert.ToString(r.Cells[12].Value)=="Compartilhar"),"botao em cada posicao aberta");
    f.portfolioLists.Index=0;f.RenderHistory();Check(f.history.Rows.Cast<DataGridViewRow>().All(r=>(Convert.ToString(r.Cells[11].Value)=="Compartilhar")==((Trade)r.Tag).OutcomePnl.HasValue)&&f.history.Rows.Cast<DataGridViewRow>().Any(r=>((Trade)r.Tag).OutcomePnl.HasValue),"botao nas operacoes encerradas");
    object clicked=null;using(var g=new Grid("A","B").Link(1,x=>clicked=x)){g.Sync(new[]{new GridRow("um","x","Compartilhar"),new GridRow("dois","x","")});var click=typeof(Grid).GetMethod("OnCellMouseClick",BindingFlags.Instance|BindingFlags.NonPublic);Action<int,int> press=(r,c)=>click.Invoke(g,new object[]{new DataGridViewCellMouseEventArgs(c,r,1,1,new MouseEventArgs(MouseButtons.Left,1,1,1,0))});press(0,0);press(1,1);Check(clicked==null,"so a celula com texto responde");press(0,1);Check((string)clicked=="um","clique abre a linha certa");}
    var p=f.Positions().First(x=>x.Done&&x.Net>0);string dir=NewFolder();Directory.CreateDirectory(dir);string png=Path.Combine(dir,"a.png"),pic=Path.Combine(dir,"fundo.png");using(var b=Quarters(200,200))b.Save(pic,ImageFormat.Png);
    using(var e=f.Editor(p)){
     e.Show();Application.DoEvents();Check(e.ClientSize.Width<=1366&&e.Height<=730,"editor cabe em 1366 x 768: "+e.Size);Fits(e,"editor");var before=e.View.Style.X;e.Open(pic);Pump(()=>e.View.Picture!=null,10000,"imagem de fundo");Check(e.Style.Background==pic&&e.Video==null,"imagem escolhida");e.Png(png);using(var b=new Bitmap(png))Check(b.Size==e.Style.Canvas,"PNG do editor");
     // Another choice while the first one loads: the last wins. A bad file leaves the theme colors and a message.
     File.WriteAllText(Path.Combine(dir,"ruim.png"),"x");e.Open(pic);e.Open(Path.Combine(dir,"ruim.png"));Pump(()=>e.View.Picture==null,10000,"arquivo ruim");Check(e.Style.Background==null&&e.Message.Length>0,"arquivo ruim explicado: "+e.Message);e.Open(Path.Combine(dir,"sumiu.png"));Pump(()=>e.Message.Contains("não existe"),10000,"arquivo ausente");
     e.Style.Format="Horizontal";e.Style.X=.25;e.Open(pic);Pump(()=>e.View.Picture!=null,10000,"imagem de novo");
     if(Environment.OSVersion.Platform!=PlatformID.Win32NT){string film=Path.Combine(dir,"a.mp4");bool done=false;e.Film(film,()=>done=true);Pump(()=>done,20000,"falha do MP4");Check(!File.Exists(film)&&!e.Busy&&e.Message.Contains("Windows"),"sem Media Foundation: mensagem e PNG continua: "+e.Message);}
     e.Png(png);Check(File.Exists(png)&&e.Message.StartsWith("Salvo",StringComparison.Ordinal),"PNG depois da falha do video");e.Close();
    }
    var again=f.LoadCard();Check(again.Format=="Horizontal"&&again.X==.25&&again.Background==pic,"estilo volta na proxima vez");File.WriteAllText(f.CardPath(),"{quebrado");Check(f.LoadCard().Format==CardStyle.First().Format&&!f.LoadCard().IsClassic&&!f.storageFault,"estilo ilegivel volta ao padrao sem bloquear nada");
    Check(Directory.GetFiles(dir).Length==3,"so os arquivos pedidos: "+string.Join(", ",Directory.GetFiles(dir).Select(Path.GetFileName)));Directory.Delete(dir,true);Check(f.ReplayKey()==key&&State(f)==state,"o cartao nao muda parametros, carteiras nem operacoes");f.closing=true;
   }
  }

  // Two files made by another program (FFmpeg), with red, green, blue and white quarters. The second asks to be shown turned.
  // They prove the reader; the reader then proves the writer. A writer and a reader with the same mistake would agree with each other.
  const string Mp4Plain="AAAAIGZ0eXBpc29tAAACAGlzb21pc28yYXZjMW1wNDEAAANQbW9vdgAAAGxtdmhkAAAAAAAAAAAAAAAAAAAD6AAAA+gAAQAAAQAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAABAAAAAAAAAAAAAAAAAABAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAgAAAnp0cmFrAAAAXHRraGQAAAADAAAAAAAAAAAAAAABAAAAAAAAA+gAAAAAAAAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAABAAAAAAAAAAAAAAAAAABAAAAAAIAAAABgAAAAAAAkZWR0cwAAABxlbHN0AAAAAAAAAAEAAAPoAAAAAAABAAAAAAHybWRpYQAAACBtZGhkAAAAAAAAAAAAAAAAAAAoAAAAKABVxAAAAAAALWhkbHIAAAAAAAAAAHZpZGUAAAAAAAAAAAAAAABWaWRlb0hhbmRsZXIAAAABnW1pbmYAAAAUdm1oZAAAAAEAAAAAAAAAAAAAACRkaW5mAAAAHGRyZWYAAAAAAAAAAQAAAAx1cmwgAAAAAQAAAV1zdGJsAAAAuXN0c2QAAAAAAAAAAQAAAKlhdmMxAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAIAAYABIAAAASAAAAAAAAAABFUxhdmM2MC4zMS4xMDIgbGlieDI2NAAAAAAAAAAAAAAAGP//AAAAL2F2Y0MBQsAK/+EAF2dCwArZAg2wEQAAAwABAAADABQPEiZIAQAFaMuDyyAAAAAQcGFzcAAAAAEAAAABAAAAFGJ0cnQAAAAAAAAOIAAADiAAAAAYc3R0cwAAAAAAAAABAAAACgAABAAAAAAYc3RzcwAAAAAAAAACAAAAAQAAAAYAAAAcc3RzYwAAAAAAAAABAAAAAQAAAAoAAAABAAAAPHN0c3oAAAAAAAAAAAAAAAoAAAC0AAAACgAAAAsAAAAKAAAACgAAAL4AAAAKAAAACwAAAAoAAAAKAAAAFHN0Y28AAAAAAAAAAQAAA4AAAABidWR0YQAAAFptZXRhAAAAAAAAACFoZGxyAAAAAAAAAABtZGlyYXBwbAAAAAAAAAAAAAAAAC1pbHN0AAAAJal0b28AAAAdZGF0YQAAAAEAAAAATGF2ZjYwLjE2LjEwMQAAAAhmcmVlAAABzG1kYXQAAACwZYiED/EYoAAm+xwABHBjgACrlJycnGRAoAAmJRgAAiCocAAWTaaf5FkWRaia666euuuKhaIpFWB0nLDpOXge1LD2paWlpYplmRlg25ZW5eDbllblpaWlipBQABDHiIAAjnIYAAIx6DpuWHTcvw9KWHpS/a2trFRYoAAmqQMAAIgAAAhygACAeBwABBMAAEDUAAQ2A63LDrcvw6blh03L9ra2tRtdddPXXXXXXXT1114AAAAGQZo4H+DGAAAAB0GaVAf4MYAAAAAGQZpgP8GMAAAABkGagD/BjAAAALpliIIBHxGKAAKSccAASOY4AAtrScnJxkwoAAo4RgAAjFocAAZN6af5FkWRanrrrp6664qFIikJawOInlhxE8vA8ylh5lLMsyUtLFPMjLBtyyty8G3LK3LMtMjLSoy0yFYoAAiPxEAASjEJAAEjVBxG8sOI3l+HkUsPIpftbW1iokUAAUXoGAAEUgAARLQABAxA4AAg0AACCiAAIlgdM5YdM5fhxGssOI1l+1tbWo2uuunrrrrrrrp6668AAAAGQZo4H+DGAAAAB0GaVAf4MYAAAAAGQZpgO8GMAAAABkGagDfBjA==",Mp4Turned="AAAAIGZ0eXBpc29tAAACAGlzb21pc28yYXZjMW1wNDEAAAAIZnJlZQAAAcxtZGF0AAAAsGWIhA/xGKAAJvscAARwY4AAq5ScnJxkQKAAJiUYAAIgqHAAFk2mn+RZFkWomuuunrrrioWiKRVgdJyw6Tl4HtSw9qWlpaWKZZkZYNuWVuXg25ZW5aWlpYqQUAAQx4iAAI5yGAACMeg6blh03L8PSlh6Uv2traxUWKAAJqkDAACIAAAIcoAAgHgcAAQTAABA1AAENgOtyw63L8Om5YdNy/a2trUbXXXT111111109ddeAAAABkGaOB/gxgAAAAdBmlQH+DGAAAAABkGaYD/BjAAAAAZBmoA/wYwAAAC6ZYiCAR8RigACknHAAEjmOAALa0nJycZMKAAKOEYAAIxaHAAGTemn+RZFkWp6666euuuKhSIpCWsDiJ5YcRPLwPMpYeZSzLMlLSxTzIywbcsrcvBtyytyzLTIy0qMtMhWKAAIj8RAAEoxCQABI1QcRvLDiN5fh5FLDyKX7W1tYqJFAAFF6BgABFIAAES0AAQMQOAAINAAAgogACJYHTOWHTOX4cRrLDiNZftbW1qNrrrp66666666euuvAAAABkGaOB/gxgAAAAdBmlQH+DGAAAAABkGaYDvBjAAAAAZBmoA3wYwAAANQbW9vdgAAAGxtdmhkAAAAAAAAAAAAAAAAAAAD6AAAA+gAAQAAAQAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAABAAAAAAAAAAAAAAAAAABAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAgAAAnp0cmFrAAAAXHRraGQAAAADAAAAAAAAAAAAAAABAAAAAAAAA+gAAAAAAAAAAAAAAAAAAAAAAAAAAP//AAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAABAAAAAAIAAAABgAAAAAAAkZWR0cwAAABxlbHN0AAAAAAAAAAEAAAPoAAAAAAABAAAAAAHybWRpYQAAACBtZGhkAAAAAAAAAAAAAAAAAAAoAAAAKABVxAAAAAAALWhkbHIAAAAAAAAAAHZpZGUAAAAAAAAAAAAAAABWaWRlb0hhbmRsZXIAAAABnW1pbmYAAAAUdm1oZAAAAAEAAAAAAAAAAAAAACRkaW5mAAAAHGRyZWYAAAAAAAAAAQAAAAx1cmwgAAAAAQAAAV1zdGJsAAAAuXN0c2QAAAAAAAAAAQAAAKlhdmMxAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAIAAYABIAAAASAAAAAAAAAABFUxhdmM2MC4zMS4xMDIgbGlieDI2NAAAAAAAAAAAAAAAGP//AAAAL2F2Y0MBQsAK/+EAF2dCwArZAg2wEQAAAwABAAADABQPEiZIAQAFaMuDyyAAAAAQcGFzcAAAAAEAAAABAAAAFGJ0cnQAAAAAAAAOIAAADiAAAAAYc3R0cwAAAAAAAAABAAAACgAABAAAAAAYc3RzcwAAAAAAAAACAAAAAQAAAAYAAAAcc3RzYwAAAAAAAAABAAAAAQAAAAoAAAABAAAAPHN0c3oAAAAAAAAAAAAAAAoAAAC0AAAACgAAAAsAAAAKAAAACgAAAL4AAAAKAAAACwAAAAoAAAAKAAAAFHN0Y28AAAAAAAAAAQAAADAAAABidWR0YQAAAFptZXRhAAAAAAAAACFoZGxyAAAAAAAAAABtZGlyYXBwbAAAAAAAAAAAAAAAAC1pbHN0AAAAJal0b28AAAAdZGF0YQAAAAEAAAAATGF2ZjYwLjE2LjEwMQ==";
  static void Quarter(Bitmap b,string what,params Color[] c){var got=new[]{At(b,.2,.2),At(b,.8,.2),At(b,.2,.8),At(b,.8,.8)};Check(Enumerable.Range(0,4).All(i=>Like(got[i],c[i],40)),what+": "+string.Join(" ",got.Select(CardStyle.Write)));}
  static void Video524(){
   var d=CardData.Of(Sample524(4,3.5),null,"Teste",DateTime.UtcNow);string dir=NewFolder();Directory.CreateDirectory(dir);string plain=Path.Combine(dir,"plano.mp4"),turned=Path.Combine(dir,"girado.mp4"),film=Path.Combine(dir,"cartao.mp4");File.WriteAllBytes(plain,Convert.FromBase64String(Mp4Plain));File.WriteAllBytes(turned,Convert.FromBase64String(Mp4Turned));
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT){
    File.WriteAllText(film,"antigo");string said=null;try{CardArt.SaveVideo(film,d,new CardStyle(),null,null,null,null);}catch(VideoException e){said=e.Message;}Check(said!=null&&File.ReadAllText(film)=="antigo"&&Directory.GetFiles(dir).Length==3,"sem Media Foundation nada e gravado");Console.WriteLine("  MP4 NAO verificado aqui: so existe no Windows.");Directory.Delete(dir,true);return;
   }
   double length;Bitmap[] clip;
   try{clip=CardArt.Sample(plain,5,8,640,out length);}catch(VideoException e){Console.WriteLine("::warning title=MP4 nao verificado::"+e.Message);Check(e.Message.Contains("PNG")||e.Message.Contains("Windows"),"falha explicada");Directory.Delete(dir,true);return;}
   Check(clip.Length==8&&Math.Abs(length-1)<.15,"leitura de 1 s: "+clip.Length+" quadros, "+length);Check(clip[0].Width==128&&clip[0].Height==96,"tamanho lido "+clip[0].Size);foreach(var b in clip)Quarter(b,"orientacao e cores da leitura",Color.Red,Color.Lime,Color.Blue,Color.White);
   var side=CardArt.Sample(turned,1,2,640,out length);Check(side[0].Width==96&&side[0].Height==128,"video girado "+side[0].Size);Quarter(side[0],"video girado",Color.Lime,Color.White,Color.Red,Color.Blue);
   // The card is a layer over the whole video: the file has the length of the video, not the one of the selector. Read back frame by frame.
   var s=new CardStyle{Model=CardStyle.Classic,Format="Quadrado",Dim=0,Panel=0,Y=0,Seconds=5,ShowToken=false,ShowBought=false,ShowSold=false,ShowTrades=false,ShowDates=false,ShowDuration=false,ShowStrategy=false};var clock=Stopwatch.StartNew();var steps=new List<double>();CardArt.SaveVideo(film,d,s,plain,null,null,x=>{steps.Add(x);return true;});double took=clock.Elapsed.TotalSeconds;
   int frames=0;var strip=new List<string>();MediaFoundation.Run(()=>{using(var r=new VideoReader(film)){length=r.Seconds;for(int i=0;i<30;i+=3){var b=r.At(i/30.0);frames++;if(b.Width!=1080||b.Height!=1080)strip.Add("tamanho "+b.Size);if(!Like(At(b,.97,.94),Color.FromArgb(243,186,47),30))strip.Add("quadro "+i+" sem a faixa: "+CardStyle.Write(At(b,.97,.94)));if(!Like(At(b,.02,.02),Color.Red,45)||!Like(At(b,.98,.02),Color.Lime,45)||!Like(At(b,.02,.88),Color.Blue,45))strip.Add("quadro "+i+" com fundo errado: "+CardStyle.Write(At(b,.02,.02))+" "+CardStyle.Write(At(b,.98,.02))+" "+CardStyle.Write(At(b,.02,.88)));}}});
   Check(strip.Count==0,"MP4 gravado: "+string.Join("; ",strip.Take(4)));Check(Math.Abs(length-1)<=1.0/30&&steps.First()==0&&steps.Last()==1,"1 segundo, como a origem: "+length);
   // The strip of the video against the same strip of the PNG.
   double worst=0;using(var still=CardArt.Draw(d,s,null,null))MediaFoundation.Run(()=>{using(var r=new VideoReader(film)){foreach(double t in new[]{0,.5,.9}){var b=r.At(t);double sum=0;int n=0;for(int y=995;y<1075;y+=2)for(int x=0;x<1080;x+=2){var p=b.GetPixel(x,y);var q=still.GetPixel(x,y);sum+=Math.Abs(p.R-q.R)+Math.Abs(p.G-q.G)+Math.Abs(p.B-q.B);n+=3;}worst=Math.Max(worst,sum/n);}}});Check(worst<14,"PAPER MODE legivel do primeiro ao ultimo quadro, diferenca media "+worst.ToString("0.0"));
   long size=new FileInfo(film).Length;
   foreach(var format in CardStyle.Formats){string one=Path.Combine(dir,format+".mp4");using(var back=Quarters(640,480))CardArt.SaveVideo(one,d,new CardStyle{Format=format},null,back,null,null);var c=CardArt.Sample(one,1,1,4000,out length);Check(c[0].Size==new CardStyle{Format=format}.Canvas,"MP4 "+format+" "+c[0].Size);}
   // Cancel keeps the older file and leaves nothing behind. A broken video is explained.
   int count=Directory.GetFiles(dir).Length;bool stopped=false;try{CardArt.SaveVideo(film,d,s,plain,null,null,x=>x<.2);}catch(OperationCanceledException){stopped=true;}Check(stopped&&new FileInfo(film).Length==size&&Directory.GetFiles(dir).Length==count,"cancelar preserva o arquivo antigo");
   string bad=Path.Combine(dir,"ruim.mp4");File.WriteAllText(bad,"nao e video");string why=null;try{CardArt.Sample(bad,1,1,100,out length);}catch(VideoException e){why=e.Message;}Check(why!=null&&why.Contains("H.264"),"video ilegivel explicado: "+why);File.Delete(bad); // the reader released the file
   using(var f=Window(1600,900,1,40)){f.Show();using(var e=f.Editor(f.Positions().First(x=>x.Done))){e.Show();e.Open(plain);Pump(()=>e.View.Clip.Length>0,20000,"video no editor");Check(e.Video==plain,"video de fundo no editor");bool done=false;string mine=Path.Combine(dir,"editor.mp4");e.Film(mine,()=>done=true);Check(e.Busy,"exportacao em segundo plano");Pump(()=>done,120000,"exportacao do editor");Check(File.Exists(mine)&&e.Message.StartsWith("Salvo",StringComparison.Ordinal),"MP4 pelo editor: "+e.Message);e.Close();}f.closing=true;}
   Console.WriteLine("::notice title=MP4 verificado neste Windows::Media Foundation gravou e leu: 1 s de 1080 x 1080 sobre o vídeo em "+took.ToString("0.0",CultureInfo.InvariantCulture)+" s, "+size/1024+" KB; diferenca media da faixa PAPER MODE "+worst.ToString("0.0",CultureInfo.InvariantCulture)+" de 255; tres formatos, rotacao, duracao da origem, cancelamento e arquivo invalido conferidos.");Directory.Delete(dir,true);
  }

  // 46: editor. 47: the three formats side by side, as exported.
  static void Captures524b(string folder,string only,Action<string,int,int,double,Action<MainForm>> one){
   if(only!=null&&!only.Split(',').Any(x=>"46-cartao".StartsWith(x)||"47-cartao".StartsWith(x)))return;
   using(var f=Window(1366,768,1,40)){f.Show();Split524(f.books[W]);f.ledgerBook=null;var p=f.Positions().First(x=>x.Done&&x.Net>0&&x.Sells>1);var q=f.Positions().First(x=>x.Done&&x.Net<0);
    using(var e=f.Editor(p)){e.Show();Application.DoEvents();using(var b=Snap(e))b.Save(Path.Combine(folder,"46-cartao-editor.png"),ImageFormat.Png);e.Close();}
    using(var all=new Bitmap(1560,800))using(var g=Graphics.FromImage(all)){g.Clear(Theme.Bg);int x=20;foreach(var s in new[]{new CardStyle{Model=CardStyle.Classic,Format="Vertical"},new CardStyle{Model=CardStyle.Classic,Format="Quadrado",HideMoney=true,Look="Azul"},new CardStyle{Model=CardStyle.Classic,Format="Horizontal",Look="Claro",X=0}}){s.Use(s.Look);using(var b=CardArt.Draw(f.Card(s.Format=="Horizontal"?q:p),s,null,null,s.Format=="Vertical"?760.0/1920:s.Format=="Quadrado"?.42:.32)){g.DrawImageUnscaled(b,x,20);x+=b.Width+20;}}all.Save(Path.Combine(folder,"47-cartao-formatos.png"),ImageFormat.Png);}
    Console.WriteLine("captura 46 e 47");f.closing=true;}
  }
 }
}
