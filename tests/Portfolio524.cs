using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Card of the whole portfolio, history and open positions below the charts, and the card over a whole video with its sound. Fictitious data only.
 public partial class MainForm {
  static Dictionary<string,Action> Portfolio524(){return new Dictionary<string,Action>{{"524 pnl geral numeros",General524},{"524 pnl geral tela",Lists524},{"524 pnl geral tela pequena",Small524},{"524 video com som",Sound524}};}

  static CardData GeneralData524(Book b,double? open,int quarantined,bool current){return GeneralResult.Card(BookStats.Of(Ledger.Build(b),Period.All),open,quarantined,current,"Teste","Últimos 7 dias","Todas as versões","Todas",DateTime.UtcNow);}
  static void General524(){
   var at=DateTime.UtcNow.AddDays(-1);var b=new Book();string a=Hash(1),c=Hash(2),o=Hash(3);
   // Two partial sales and the final one; one loss; one still open with a partial sale.
   b.History.Add(Buy524(a,10,at));b.History.Add(Sell524(a,4,1,null,at.AddMinutes(1)));b.History.Add(Sell524(a,4,1,null,at.AddMinutes(2)));b.History.Add(Sell524(a,4,2,2,at.AddMinutes(3)));
   b.History.Add(Buy524(c,5,at));b.History.Add(Sell524(c,4,-1,-1,at.AddMinutes(4)));b.History.Add(Buy524(o,6,at));b.History.Add(Sell524(o,4,1,null,at.AddMinutes(5)));b.Positions.Add(new Position{Address=o,Symbol="O",Qty=1,Cost=3,Created=at});
   var d=GeneralData524(b,.5,0,true);var x=d.General;var s=new CardStyle();
   Check(Near(x.Realized.Value,4)&&Near(x.Unrealized.Value,.5)&&Near(d.Net.Value,4.5),"realizado conta cada venda uma vez, total = realizado + aberto: "+x.Realized+" "+d.Net);
   Check(!d.Percent.HasValue&&d.Buys==3&&d.Sells==5&&x.Closed==2&&x.Wins==1,"sem percentual somado; operacoes e acertos das encerradas");
   var lines=CardArt.Lines(d,s).ToDictionary(l=>l.Label,l=>l.Value);Check(CardArt.Headline(d,s)=="+$4.50"&&lines["PnL realizado"]=="+$4.00"&&lines["PnL aberto (agora)"]=="+$0.50"&&lines["Taxa de acerto"]=="50%  (1 de 2)"&&lines["Operações"]=="8  (3 compras, 5 vendas)"&&lines["Motor"]=="Todas as versões"&&lines["Estratégia"]=="Todas","textos: "+string.Join("; ",lines.Select(l=>l.Key+"="+l.Value)));
   // Unknown stays unknown.
   var none=GeneralData524(b,null,0,true);Check(!none.Net.HasValue&&none.General.Realized.HasValue&&CardArt.Headline(none,s)==Fmt.None&&CardArt.State(none).Contains("sem confirmação"),"aberta sem preco: total ND");
   var past=GeneralData524(b,.5,2,false);Check(Near(past.Net.Value,4)&&!past.General.Unrealized.HasValue&&past.General.Quarantined==0&&CardArt.Lines(past,s).Any(l=>l.Value=="fora do período"),"periodo encerrado nao soma o aberto de agora");
   b.History.Add(new Trade{Side=Ledger.Sale,Address=a,Symbol="T",Amount=1,Time=at.ToLocalTime()});var holes=GeneralData524(b,.5,0,true);Check(!holes.General.Realized.HasValue&&!holes.Net.HasValue&&CardArt.Dates(holes).Contains("sem resultado"),"venda sem resultado: realizado ND");
   // Hidden money leaves no amount in any text nor in the file.
   s.HideMoney=true;var texts=CardArt.Lines(d,s).SelectMany(l=>new[]{l.Label,l.Value}).Concat(new[]{CardArt.Headline(d,s),CardArt.Second(d,s)??"",CardArt.State(d),CardArt.Dates(d)}).ToArray();Check(texts.All(t=>t.IndexOf('$')<0)&&CardArt.Headline(d,s)=="Lucro","valores ocultos");
   string dir=NewFolder();Directory.CreateDirectory(dir);Func<double,CardStyle,byte[]> file=(k,style)=>{var g=new CardData{Symbol="Geral",Wallet="Teste",Strategy="Todas",Buys=3,Sells=5,Net=4.5*k,Taken=d.Taken,General=new GeneralResult{Period="Tudo",Engine="V7.3",Realized=4*k,Unrealized=.5*k,Closed=2,Wins=1}};string path=Path.Combine(dir,"g.png");CardArt.SavePng(path,g,style,null,null);return File.ReadAllBytes(path);};
   foreach(var format in CardStyle.Formats){
    var hidden=new CardStyle{Format=format,HideMoney=true};var shown=new CardStyle{Format=format};Check(file(1,hidden).SequenceEqual(file(999,hidden))&&!file(1,shown).SequenceEqual(file(999,shown)),"arquivo com valores ocultos nao muda com o valor, "+format);
    int[] mark;using(var bmp=CardArt.Draw(Card524(),shown,null,null))mark=Strip524(bmp);using(var bmp=CardArt.Draw(d,shown,null,null))Check(bmp.Size==shown.Canvas&&Strip524(bmp).SequenceEqual(mark),"PAPER MODE no cartao geral, "+format);
    var box=CardArt.Block(shown.Canvas,d,shown);Check(box.X>=0&&box.Y>=0&&box.Right<=shown.Canvas.Width&&box.Bottom<=shown.Canvas.Height-92,"bloco dentro da imagem, "+format);
   }
   Check(d.FileName.StartsWith("pnl-paper-geral-",StringComparison.Ordinal),"nome do arquivo");Directory.Delete(dir,true);
  }
  // 57: the editor of the portfolio card. 58: the three formats as exported, the second with the values hidden.
  static void Captures524d(string folder,string only){
   if(only!=null&&!only.Split(',').Any(x=>"57-cartao-geral".StartsWith(x)||"58-cartao-geral".StartsWith(x)))return;
   using(var f=Window(1366,768,1,40)){f.Show();Split524(f.books[W]);f.ledgerBook=null;f.Go("Portfólio",0);f.RenderBook();
    using(var e=f.GeneralEditor()){e.Show();Application.DoEvents();using(var b=Snap(e))b.Save(Path.Combine(folder,"57-cartao-geral-editor.png"),System.Drawing.Imaging.ImageFormat.Png);e.Close();}
    using(var all=new Bitmap(1560,800))using(var g=Graphics.FromImage(all)){g.Clear(Theme.Bg);int x=20;foreach(var s in new[]{new CardStyle{Model=CardStyle.Classic,Format="Vertical"},new CardStyle{Model=CardStyle.Classic,Format="Quadrado",HideMoney=true,Look="Azul"},new CardStyle{Model=CardStyle.Classic,Format="Horizontal",Look="Claro",X=0}}){s.Use(s.Look);using(var b=CardArt.Draw(f.generalCard,s,null,null,s.Format=="Vertical"?760.0/1920:s.Format=="Quadrado"?.42:.32)){g.DrawImageUnscaled(b,x,20);x+=b.Width+20;}}all.Save(Path.Combine(folder,"58-cartao-geral-formatos.png"),System.Drawing.Imaging.ImageFormat.Png);}
    Console.WriteLine("captura 57 e 58");f.closing=true;}
  }
  static CardData Card524(){return CardData.Of(Sample524(4,3.5),null,"Teste",DateTime.UtcNow);}

  static void Lists524(){
   using(var f=Window(1366,768,1,40)){
    f.Show();Split524(f.books[W]);f.ledgerBook=null;string key=f.ReplayKey(),state=State(f);var book=f.books[W];f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();
    Check(f.portfolioPages.Count==9&&f.portfolioPages.Tabs.Items.All(t=>t!="Histórico"),"historico saiu das abas de cima");
    int first=book.Positions.Count>0?1:0;Check(f.portfolioLists.Index==first&&f.portfolioLists.Tabs.Badge(0)==book.History.Count.ToString()&&f.portfolioLists.Tabs.Badge(1)==book.Positions.Count.ToString(),"aba inicial e contadores");
    f.portfolioLists.Index=1-first;for(int i=0;i<3;i++)f.RenderBook();f.portfolioView.SelectedItem="Moderado";Application.DoEvents();f.portfolioView.SelectedItem=W;Application.DoEvents();Check(f.portfolioLists.Index==1-first,"a escolha manual fica");
    // History below the charts, with the same filters, details and shortcut.
    f.portfolioLists.Index=0;Application.DoEvents();Check(f.history.Visible&&f.history.RowCount==Math.Min(1000,book.History.Count),"historico completo: "+f.history.RowCount);f.historySide.SelectedIndex=1;Check(f.history.RowCount==book.History.Count(h=>h.Side==Ledger.Purchase),"filtro de compras");f.historySide.SelectedIndex=0;f.historySearch.Text=book.History[0].Symbol;Check(f.history.RowCount>0&&f.history.Rows.Cast<DataGridViewRow>().All(r=>((Trade)r.Tag).Symbol==book.History[0].Symbol),"busca no historico");f.historySearch.Text="";
    f.portfolioPages.Index=3;f.FocusFilter();Application.DoEvents();Check(f.portfolioPages.Index==0&&f.portfolioLists.Index==0,"o atalho de busca abre o historico");
    // Sales only where they can be made.
    f.portfolioLists.Index=1;f.RenderBook();Application.DoEvents();Check(!f.sellHalf.Enabled&&!f.sellAll.Enabled,"carteira do agente: sem venda manual");
    var manual=f.books["Legado/manual"];var p=new Position{Address=Hash(31),Symbol="MAN",Cost=5,Qty=1,Created=DateTime.UtcNow.AddMinutes(-3)};manual.Positions.Add(p);f.portfolioView.SelectedItem="Legado/manual";Application.DoEvents();f.RenderBook();f.positions.ClearSelection();Check(!f.sellAll.Enabled,"sem posicao escolhida");f.positions.Rows[0].Selected=true;Application.DoEvents();Check(f.sellHalf.Enabled&&f.sellAll.Enabled,"posicao manual elegivel");manual.Positions.Remove(p);f.portfolioView.SelectedItem=W;Application.DoEvents();
    // A card of a quarantined wallet says so also with the money hidden.
    var q=GeneralData524(new Book(),0,1,true);var hidden=new CardStyle{HideMoney=true};Check(CardArt.Lines(q,hidden).Any(l=>l.Value=="1 posição fora da conta")&&CardArt.State(q).Contains("sem a quarentena"),"quarentena avisada com valores ocultos");
    // The card of the portfolio: numbers of the panel, with its filters, frozen at the click.
    f.RenderBook();Application.DoEvents();var share=f.performance.Share;Check(share.Visible&&share.Top<Theme.S(34)&&share.Right>=f.performance.Width-Theme.S(12)&&share.Left>Theme.S(90),"botao no canto superior direito de Desempenho: "+share.Bounds+" em "+f.performance.Width);
    f.setupView.SelectedItem="Momentum";f.RenderBook();var totals=BookStats.Of(f.Chosen(),f.ShownPeriod());int held;var open=f.ShownOpenPnl(f.Wallet(f.BookName()),out held);var d=f.generalCard;Check(d.Strategy==Names.Label("Momentum")&&d.Sells==totals.Sells&&d.Buys==totals.Buys&&Near(d.General.Realized.Value,totals.Realized)&&d.General.Unrealized.HasValue==open.HasValue,"cartao segue o filtro");
    f.setupView.SelectedIndex=0;f.RenderBook();var w=f.Wallet(f.BookName());var all=f.ShownOpenPnl(w,out held);Check(all.HasValue==w.OpenPnl.HasValue&&(!all.HasValue||Math.Abs(all.Value-w.OpenPnl.Value)<1e-6),"sem filtro, o aberto e o da carteira: "+all+" e "+w.OpenPnl);
    using(var e=f.GeneralEditor()){e.Show();Application.DoEvents();var before=f.generalCard;f.PickPeriod(0);f.portfolioView.SelectedItem="Moderado";Application.DoEvents();Check(f.generalCard!=before,"o painel mudou");
     string dir=NewFolder();Directory.CreateDirectory(dir);string png=Path.Combine(dir,"g.png");e.Png(png);using(var bmp=new Bitmap(png))using(var want=CardArt.Draw(before,e.Style,null,null)){int diff=0;for(int y=0;y<bmp.Height;y+=4)for(int c=0;c<bmp.Width;c+=4)if(bmp.GetPixel(c,y).ToArgb()!=want.GetPixel(c,y).ToArgb())diff++;Check(diff==0,"o editor guarda os numeros do clique: "+diff);}Fits(e,"editor geral");e.Close();Directory.Delete(dir,true);}
    f.PickPeriod(3);f.portfolioView.SelectedItem=W;Check(f.ReplayKey()==key&&State(f)==state,"nada no motor nem nas carteiras mudou");f.closing=true;
   }
  }

  // The first list is chosen when the overview appears, not while the manual order hides it. And a small screen keeps the title and a whole row.
  static void Small524(){
   using(var f=Window(1366,768,1,40)){f.Show();Check(f.books[W].Positions.Count>0,"demonstracao com posicao aberta");f.OpenTicket();Application.DoEvents();f.portfolioPages.Index=0;Application.DoEvents();f.RenderBook();Check(f.portfolioLists.Index==1,"ordem manual antes nao decide a aba inicial");f.closing=true;}
   using(var f=Window(1366,768,1.25,40)){f.Show();f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();var share=f.performance.Share;
    Check(share.Left>=Theme.S(16)+Draw.Width("Desempenho",Theme.Ui(13,true))&&share.Right<=f.performance.Width,"botao nao cobre o titulo: "+share.Bounds+" em "+f.performance.Width);
    foreach(int list in new[]{1,0}){f.portfolioLists.Index=list;Application.DoEvents();f.RenderBook();var g=list==1?f.positions:f.history;Console.WriteLine("  125%: tabela "+g.Height+" px");Check(g.Height>=g.ColumnHeadersHeight+g.Rows[0].Height,"uma linha inteira visivel a 125%, lista "+list+": "+g.Height);}f.closing=true;}
   Theme.Scale=1;
  }

  // ---- Video. The sources in tests/midia were made by FFmpeg: a white frame and a beep start together once a second.
  // Lengths of the tracks of an MP4, read from its boxes, without Media Foundation.
  static Dictionary<string,double> Tracks524(string path){
   var data=File.ReadAllBytes(path);var found=new Dictionary<string,double>();Func<int,long> u32=i=>((long)data[i]<<24)|((long)data[i+1]<<16)|((long)data[i+2]<<8)|data[i+3];
   Action<int,int,Action<string,int,int>> walk=(from,to,see)=>{for(int i=from;i+8<=to;){long size=u32(i);int head=8;if(size==1){size=(u32(i+8)<<32)|u32(i+12);head=16;}if(size==0)size=to-i;if(size<head||i+size>to)break;see(Encoding.ASCII.GetString(data,i+4,4),i+head,(int)(i+size));i+=(int)size;}};
   walk(0,data.Length,(n,a,z)=>{if(n!="moov")return;walk(a,z,(t,b,y)=>{if(t!="trak")return;walk(b,y,(m,c,x)=>{if(m!="mdia")return;string kind="";double seconds=0;long count=0;walk(c,x,(k,e,v)=>{if(k=="minf")walk(e,v,(q,g,h)=>{if(q=="stbl")walk(g,h,(r,i,j)=>{if(r=="stsz")count=u32(i+8);});});if(k=="hdlr")kind=Encoding.ASCII.GetString(data,e+8,4);if(k=="mdhd"){bool big=data[e]==1;long scale=u32(e+(big?20:12)),length=big?(u32(e+24)<<32)|u32(e+28):u32(e+16);seconds=(double)length/scale;}});found[kind]=seconds;found[kind+" quadros"]=count;});});});return found;
  }
  // Times at which a white frame appears, and at which a beep starts.
  static void Onsets524(string path,List<double> flashes,List<double> beeps){
   MediaFoundation.Run(()=>{
    using(var r=new VideoReader(path)){long t,l;Bitmap b;bool lit=false;while((b=r.Step(out t,out l))!=null){bool on=At(b,.97,.04).G>200;if(on&&!lit)flashes.Add(t/1e7);lit=on;}}
    using(var a=AudioReader.Open(path)){if(a==null)return;long t,samples=0,quiet=long.MaxValue/2;byte[] data;bool started=false;double origin=0;while(a.Next(out t,out data)){if(!started){origin=t/1e7;started=true;}for(int i=0;i+1<data.Length;i+=2*a.Channels,samples++){if(Math.Abs((int)BitConverter.ToInt16(data,i))<6000){quiet++;continue;}if(quiet>a.Rate/4)beeps.Add(origin+(double)samples/a.Rate);quiet=0;}}}
   });
  }
  static void Sound524(){
   Func<long,int,List<long>> every=(step,n)=>Enumerable.Range(0,n).Select(i=>i*step).ToList();
   Check(VideoReader.RateOf(every(166667,240))==60&&VideoReader.RateOf(every(416667,96))==24&&VideoReader.RateOf(every(83333,240))==60&&Math.Abs(VideoReader.RateOf(every(333667,90))-30000.0/1001)<1e-6,"taxa constante da origem, ate 60");Check(VideoReader.RateOf(every(416667,48).Concat(every(166667,60).Select(x=>x+20000000)).ToList())==60,"taxa variavel usa a mais rapida");
   string media=Path.Combine("tests","midia");if(!Directory.Exists(media))throw new Exception("FALHOU: rode na raiz do repositorio, sem "+media);
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT){Console.WriteLine("  Video com som NAO verificado aqui: so existe no Windows.");return;}
   string dir=NewFolder();Directory.CreateDirectory(dir);var d=Card524();var s=new CardStyle{Model=CardStyle.Classic,Format="Quadrado",Dim=0,Panel=0,Y=.5,ShowToken=false,ShowBought=false,ShowSold=false,ShowTrades=false,ShowDates=false,ShowDuration=false,ShowStrategy=false};var report=new List<string>();Func<double,string> ms=v=>(v*1000).ToString("0",CultureInfo.InvariantCulture);
   foreach(var source in new[]{new{Name="som-15s",Seconds=15.0},new{Name="som-20s",Seconds=20.0},new{Name="som-35s",Seconds=35.0},new{Name="som-15s37",Seconds=15.37},new{Name="som-4s-60",Seconds=4.0},new{Name="som-4s-24",Seconds=4.0},new{Name="som-4s-vfr",Seconds=4.0}}){
    string from=Path.Combine(media,source.Name+".mp4"),to=Path.Combine(dir,source.Name+".mp4");const double frame=1.0/30;bool variable=source.Name.EndsWith("vfr");
    Check(Math.Abs(Tracks524(from)["vide"]-source.Seconds)<.001&&CardArt.HasSound(from),"origem "+source.Name);
    var steps=new List<double>();CardArt.SaveVideo(to,d,s,from,null,null,p=>{steps.Add(p);return true;});var tracks=Tracks524(to);
    Check(tracks.ContainsKey("vide")&&tracks.ContainsKey("soun"),"video e audio no arquivo: "+string.Join(",",tracks.Keys));
    Check(Math.Abs(tracks["vide"]-source.Seconds)<=frame+.001,source.Name+": duracao do video "+tracks["vide"].ToString("0.000"));Check(Math.Abs(tracks["soun"]-source.Seconds)<=frame+.03,source.Name+": duracao do audio "+tracks["soun"].ToString("0.000"));
    Check(steps.First()<.01&&steps.Last()==1&&steps.Zip(steps.Skip(1),(a,b)=>b>=a).All(x=>x),"progresso");
    // Every frame of the source, and with a constant rate not one more. With a variable rate the faster rate fills the slower part.
    double had=Tracks524(from)["vide quadros"],has=tracks["vide quadros"];Check(variable?has>=had:has==had,source.Name+": quadros "+has+" de "+had);
    var flashes=new List<double>();var beeps=new List<double>();Onsets524(to,flashes,beeps);var sourceFlashes=new List<double>();var sourceBeeps=new List<double>();Onsets524(from,sourceFlashes,sourceBeeps);
    Console.WriteLine("  "+source.Name+": video "+tracks["vide"].ToString("0.000",CultureInfo.InvariantCulture)+" s, audio "+tracks["soun"].ToString("0.000",CultureInfo.InvariantCulture)+" s, "+flashes.Count+" clarões e "+beeps.Count+" bipes; primeiro clarão/bipe origem "+ms(sourceFlashes.FirstOrDefault())+"/"+ms(sourceBeeps.FirstOrDefault())+" ms, saída "+ms(flashes.FirstOrDefault())+"/"+ms(beeps.FirstOrDefault())+" ms");
    Check(flashes.Count==sourceFlashes.Count&&beeps.Count==flashes.Count&&flashes.Count>=(source.Seconds<5?2:(int)source.Seconds-1),"um bipe por clarao, do inicio ao fim: "+flashes.Count+" "+beeps.Count+" "+sourceFlashes.Count);
    double worst=Enumerable.Range(0,flashes.Count).Max(i=>Math.Abs(beeps[i]-flashes[i])),shift=Enumerable.Range(0,flashes.Count).Max(i=>Math.Abs(flashes[i]-sourceFlashes[i]));
    Check(shift<=frame,source.Name+": quadros nos tempos da origem, "+ms(shift)+" ms");Check(worst<=frame+.001,source.Name+": som e imagem juntos, "+ms(worst)+" ms");report.Add(source.Name+" "+tracks["vide"].ToString("0.000",CultureInfo.InvariantCulture)+" s, diferenca "+ms(worst)+" ms");
   }
   // Silenced, and a source without sound: no sound track.
   string mute=Path.Combine(dir,"sem.mp4");CardArt.SaveVideo(mute,d,s,Path.Combine(media,"som-15s37.mp4"),null,null,null,true);var t1=Tracks524(mute);Check(!t1.ContainsKey("soun")&&Math.Abs(t1["vide"]-15.37)<=1.0/30+.001,"silenciado");
   string silent=Path.Combine(media,"mudo-15s37.mp4");Check(!CardArt.HasSound(silent),"origem muda");CardArt.SaveVideo(mute,d,s,silent,null,null,null);var t2=Tracks524(mute);Check(!t2.ContainsKey("soun")&&Math.Abs(t2["vide"]-15.37)<=1.0/30+.001,"sem audio quando a origem e muda");
   // A sound this Windows cannot decode: a clear message and no file. The name of the codec is replaced by one that does not exist.
   var bytes=File.ReadAllBytes(Path.Combine(media,"som-15s.mp4"));int at=Encoding.GetEncoding(28591).GetString(bytes).IndexOf("mp4a",100,StringComparison.Ordinal);var name=Encoding.ASCII.GetBytes("zzzz");Array.Copy(name,0,bytes,at,4);string odd=Path.Combine(dir,"codec.mp4"),never=Path.Combine(dir,"nunca.mp4");File.WriteAllBytes(odd,bytes);
   string said=null;try{CardArt.SaveVideo(never,d,s,odd,null,null,null);}catch(VideoException e){said=e.Message;}
   if(said!=null){Check(!File.Exists(never)&&said.Contains("Silenciar"),"falha de audio avisada: "+said);Console.WriteLine("  codec de audio desconhecido: "+said);}else Console.WriteLine("::warning title=Codec::O Windows tratou o codec de audio desconhecido como "+(Tracks524(never).ContainsKey("soun")?"audio legivel":"arquivo sem audio"));
   // The editor: automatic length with fractions, no selector, and the switch.
   using(var f=Window(1600,900,1,40)){f.Show();using(var e=f.Editor(f.Positions().First(x=>x.Done))){e.Show();e.Open(Path.Combine(media,"som-15s37.mp4"));Pump(()=>e.View.Clip.Length>0,30000,"video no editor");Application.DoEvents();Check(e.Length.Contains("15,37 s")&&e.Length.Contains("áudio original")&&!e.Mute,"duracao e som no editor: "+e.Length);e.Open(silent);Pump(()=>e.Length.Contains("não tem áudio"),30000,"origem muda no editor");e.Close();}f.closing=true;}
   Console.WriteLine("::notice title=Video com som verificado::"+string.Join("; ",report));Directory.Delete(dir,true);
  }
 }
}
