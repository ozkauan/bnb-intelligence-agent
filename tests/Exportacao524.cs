using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Findings of the second diagnostic of build 521: one moment for the whole export, the clock of the computer, and the requests that wait for each other.
 public partial class MainForm {
  static Dictionary<string,Action> Exportacao524(FakeNet net){return new Dictionary<string,Action>{{"524 exportacao durante operacoes",()=>ExportDuringTrades(net)},{"524 relogio do computador",()=>WrongClock(net)},{"524 consultas simultaneas",()=>SlowNeighbours(net)}};}
  static int Rows(string folder,string file){return Directory.GetFiles(folder,Path.GetFileNameWithoutExtension(file)+"*.csv",SearchOption.AllDirectories).Where(f=>Path.GetFileName(f)==file||Path.GetFileName(f).StartsWith(Path.GetFileNameWithoutExtension(file)+"-",StringComparison.Ordinal)).Sum(f=>Records(f).Count(r=>!r.StartsWith("data_utc")&&!r.StartsWith("\uFEFFdata_utc")));}
  static IEnumerable<string> Records(string file){using(var r=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))){string l;while((l=r.ReadLine())!=null)if(l.Length>0)yield return l;}}
  static void ExportDuringTrades(FakeNet net){
   net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));
   try{using(var f=Open(dir)){
    // A long history, so that the export takes long enough for several orders to happen in the middle.
    var js=new System.Web.Script.Serialization.JavaScriptSerializer();string old=f.ArchivePath(Manual_);Directory.CreateDirectory(old);var start=DateTime.UtcNow.AddHours(-9);int id=0;
    for(int h=0;h<6;h++)File.WriteAllLines(Path.Combine(old,start.AddHours(h).ToString("yyyyMMdd-HH")+".ndjson"),Enumerable.Range(0,2000).Select(k=>js.Serialize(new Observation{Address="0x"+(++id).ToString("x").PadLeft(40,'0'),Symbol="T"+id,Reason="Fora do filtro",Strategy="Momentum",Pair=PoolA,Dex=Dex,Source="DEX Screener (publico)",Engine=ObservationResearch.CurrentEngine,Kind="Rejeicao",Time=start.AddHours(h).AddSeconds(k),QuoteSeen=start.AddHours(h),Price=1})));
    f.book=f.books[W];int during=0;
    Func<string,Token> read=x=>{Tick522();pool.Buys++;var t=Safe(PublicApi.FetchQuoteBatch(new[]{CA}).Rows.Single());f.TrackQuotes(new[]{t});f.tokens[CA]=t;return t;};
    // What the next order is: a purchase, the partial sale, or the sale of the rest.
    Action trade=()=>{var held=f.books[W].Positions.SingleOrDefault();int before=f.books[W].History.Count;pool.Price=held==null?1:held.Partial?1.2:1.6;var t=read("");if(held==null)f.InBuy521(t,"Momentum");else f.Pass();if(f.books[W].History.Count>before)during++;};
    for(int turn=0;turn<6;turn++){
     // The export begins with nothing open, with a whole position and with half of one.
     for(int k=0;k<turn%3;k++)trade();int trades=f.AllTrades().Length,open=f.books[W].Positions.Count;double cash=f.books[W].Cash;during=0;
     string zip=Path.Combine(dir,"p"+turn+".zip"),folder=Path.Combine(dir,"a"+turn);var done=f.ExportTo(zip);while(!done.IsCompleted){if(during<4)trade();Application.DoEvents();Thread.Sleep(2);}done.Wait();DiagnosticZip.Extract(zip,folder);
     Check(during>0,"houve ordens durante a exportacao "+turn+": "+during);Func<string,string[]> lines=n=>File.ReadAllLines(Path.Combine(folder,n));
     string sessions=Path.Combine(folder,"sessoes");Check(lines("operacoes.csv").Length==trades+1,"operacoes do instante da exportacao: "+(lines("operacoes.csv").Length-1)+" de "+trades);
     Check(Rows(sessions,"position_events.csv")==trades&&Rows(sessions,"custos.csv")==trades,"registros das posicoes e custos com as mesmas ordens: "+Rows(sessions,"position_events.csv")+" e "+Rows(sessions,"custos.csv")+" de "+trades);
     var total=lines("resumo.csv").Select(l=>l.Split(',').Select(c=>c.Trim('"')).ToArray()).Single(c=>c[0].EndsWith(W)&&c[1]=="Total");Check(Close(double.Parse(total[2],System.Globalization.CultureInfo.InvariantCulture),cash)&&total[3]==open.ToString(),"resumo com o caixa e as posicoes do mesmo instante: "+total[2]+" / "+total[3]);
     Check(total[4]==lines("operacoes.csv").Count(l=>l.Contains("Compra virtual")).ToString(),"compras iguais no resumo e nas operacoes");Check(File.ReadAllText(Path.Combine(folder,"integridade.txt")).Length>0&&lines("observacoes.csv").Length>=12000,"pacote inteiro");
     var stamp=lines("LEIA-ME.txt").Single(l=>l.StartsWith("Exportacao UTC: ")).Substring(16);string late=Directory.GetFiles(sessions,"position_events*.csv",SearchOption.AllDirectories).SelectMany(Records).Where(l=>l.StartsWith("\"20")).Select(l=>l.Split(',')[0].Trim('"')).DefaultIfEmpty("").OrderBy(x=>x,StringComparer.Ordinal).Last();Check(string.CompareOrdinal(late,stamp)<=0,"nenhuma ordem depois da hora escrita no pacote");
     var brief=lines("RESUMO.txt");Check(!brief.Any(l=>l.Contains("não estão em position_events")||l.Contains("não estão na carteira")||l.Contains("Posição aberta na carteira sem")||l.Contains("ausente da carteira")),"resumo do completo sem divergencia falsa entre a carteira e os registros");
     while(f.books[W].Positions.Count>0)trade();
    }
    DiagnosticsLog.Flush();int kept=Rows(Path.Combine(dir,"registros"),"position_events.csv");Check(kept==f.AllTrades().Length,"nada se perde nos registros do computador: "+kept+" de "+f.AllTrades().Length);f.closing=true;}
   }finally{DiagnosticsLog.Close();net.Pools.Clear();}Directory.Delete(dir,true);}
  static void WrongClock(FakeNet net){
   net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});net.ResetChain();net.Reserve=1e18;PublicApi.ResetLimits();
   Func<double,string> date=s=>DateTime.UtcNow.AddSeconds(s).ToString("r");var quick=TimeSpan.FromMilliseconds(100);
   try{
    WorldClock.Reset();WorldClock.Observe("a",date(190),null,quick);Check(!WorldClock.Behind().HasValue&&WorldClock.Shift==TimeSpan.Zero,"um servidor sozinho nao corrige nada");
    WorldClock.Observe("b",date(191),null,quick);Check(Math.Abs(WorldClock.Behind().Value-190.5)<2.5&&WorldClock.Notice().Contains("atrasado 19"),"dois servidores de acordo: "+WorldClock.Behind());
    WorldClock.Observe("c",date(-4000),null,quick);Check(Math.Abs(WorldClock.Behind().Value-190)<3,"um servidor errado nao muda a conta");
    WorldClock.Reset();WorldClock.Observe("a",date(190),null,quick);WorldClock.Observe("b",date(0),null,quick);Check(!WorldClock.Behind().HasValue,"dois servidores que discordam: desconhecido");
    WorldClock.Reset();foreach(var h in new[]{"a","b"}){WorldClock.Observe(h,date(190),25,quick);WorldClock.Observe(h,date(190),null,TimeSpan.FromSeconds(9));WorldClock.Observe(h,"ontem",null,quick);WorldClock.Observe(h,null,null,quick);}Check(!WorldClock.Behind().HasValue,"copia de cache, resposta lenta e hora ilegivel nao contam");
    foreach(var h in new[]{"a","b"})WorldClock.Observe(h,date(2),null,quick);Check(WorldClock.Behind().HasValue&&WorldClock.Shift==TimeSpan.Zero&&WorldClock.Notice()==null,"diferenca pequena nao muda nada");
    WorldClock.Reset();foreach(var h in new[]{"a","b"})WorldClock.Observe(h,date(-90),null,quick);Check(WorldClock.Shift.TotalSeconds<-85&&WorldClock.Notice().Contains("adiantado"),"relogio adiantado");
    // The computer of the diagnostic: 190 s behind. First as build 521 sees it, then after two servers told the time.
    WorldClock.Reset();net.WorldAhead=190;WorldClock.Received=d=>DateTime.ParseExact(d,"r",System.Globalization.CultureInfo.InvariantCulture).AddSeconds(190).ToString("r");string last="";Func<Token> chart=()=>{var t=Safe(Quote(PoolA,1));PublicApi.ResetGecko();t=PublicApi.Chart(t);last=t.ChartEvidence;return t;};
    net.Reserve=0;var proof=PublicApi.PoolReserve(Quote(PoolA,1));Check(proof.Empty==true&&WorldClock.Shift.TotalSeconds>180,"o primeiro no e recusado, o segundo ja mostra a hora e a perda e provada: "+WorldClock.Behind()+" "+proof.Issue);net.Reserve=1e18;
    WorldClock.Reset();var late=chart().CandleCount;Check(late==35||late==36,"sem correcao, os tres ou quatro candles fechados mais novos sao descartados: "+late+" "+last);
    PublicApi.FetchQuoteBatch(new[]{CA});Check(Math.Abs(WorldClock.Shift.TotalSeconds-190)<4,"as respostas normais bastam para saber a hora: "+WorldClock.Shift);
    proof=PublicApi.PoolReserve(Quote(PoolA,1));Check(proof.Empty==false&&Math.Abs((DateTime.UtcNow-proof.Seen).TotalSeconds)<5,"com correcao, a prova vale e guarda a hora do computador");
    var full=chart();Check(full.CandleCount==39&&full.Bars.Length==39,"com correcao, so o candle ainda aberto fica fora: "+full.CandleCount);
    net.ChainLag=90;proof=PublicApi.PoolReserve(Quote(PoolA,1));Check(!proof.Empty.HasValue&&proof.Issue.Contains("mais de 60s"),"um bloco velho continua recusado");
    net.ChainLag=0;net.Reserve=0;proof=PublicApi.PoolReserve(Quote(PoolA,1));Check(proof.Empty==true,"pool vazio volta a ser provado");
   }finally{WorldClock.Received=d=>d;net.WorldAhead=0;net.ResetChain();net.Pools.Clear();PublicApi.ResetGecko();PublicApi.ResetLimits();WorldClock.Reset();}}
  // Windows gives each server two requests at a time. A local address has no such limit, so the test sets it.
  static void SlowNeighbours(FakeNet net){
   net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});var point=ServicePointManager.FindServicePoint(PublicApi.Route(new Uri("https://api.dexscreener.com/tokens/v1/bsc/x")));int before=point.ConnectionLimit;net.Slow=1500;
   Func<int,double> wait=limit=>{point.ConnectionLimit=limit;var slow=Enumerable.Range(0,3).Select(i=>Task.Factory.StartNew(()=>{try{using(var w=new WebClient())w.DownloadString(PublicApi.Route(new Uri("https://api.dexscreener.com/token-profiles/latest/v1?i="+i)));}catch(WebException){}},TaskCreationOptions.LongRunning)).ToArray();Thread.Sleep(300);var clock=Stopwatch.StartNew();Check(PublicApi.FetchQuoteBatch(new[]{CA}).Rows.Count==1,"cotacao recebida");double ms=clock.Elapsed.TotalMilliseconds;Task.WaitAll(slow);return ms;};
   try{double two=wait(2),own=wait(PublicApi.Connections);Console.WriteLine("  cotacao da posicao com tres consultas lentas abertas: "+Math.Round(two)+" ms com 2 conexoes, "+Math.Round(own)+" ms com "+PublicApi.Connections);Check(two>700&&own<700,"a posicao nao espera as consultas lentas");}finally{net.Slow=0;point.ConnectionLimit=before;net.Pools.Clear();}}
 }
}
