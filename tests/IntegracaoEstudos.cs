// Estudos experimentais juntos (PRs 16, 17, 18 e 19): nao mudam compras, vendas nem monitoramento. Tokens, precos e fontes sao simulados.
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
 public partial class MainForm {
  static Dictionary<string,Action> Together(FakeNet net){return new Dictionary<string,Action>{{"estudos juntos motor igual",()=>SameTrades(net)},{"estudos juntos fonte lenta",()=>SlowStudies(net)},{"estudos juntos consultas e carga",()=>FullLoad(net)},{"estudos juntos sorteio e monitor",()=>DrawsAndMonitor(net)},{"estudos juntos arquivos",()=>StudyFiles(net)}};}
  void Quiet(){foreach(var t in new[]{timer,monitorTimer,followTimer,pulseTimer,healthTimer})t.Stop();StartSocial();socialTimer.Stop();StartRivals();rivalTimer.Stop();}
  // One round of every study, as their timers do, with nothing waiting for its 30 seconds.
  void StudyRound(){foreach(var a in shadows.Concat(census).Concat(rivalCases.SelectMany(c=>c.Entries).Select(e=>e.Study)).Concat(socialStudies.Select(s=>s.Study)))a.LastAttempt=DateTime.MinValue;rivalTime=DateTime.MinValue;Wait(FollowObservations());Wait(FollowCensus());Wait(RivalTick());Wait(SocialTick());}

  // The same prices, once without the studies and once with all of them following the very contract that is bought and sold.
  static void SameTrades(FakeNet net){
   var plain=Scripted(net,false);var full=Scripted(net,true);Check(plain.Count>=4,"compra, venda parcial e venda final: "+plain.Count);
   Check(plain.SequenceEqual(full),"mesmas operacoes com os estudos ligados:\n"+string.Join("\n",plain)+"\n---\n"+string.Join("\n",full));
  }
  static List<string> Scripted(FakeNet net,bool studies){
   net.Pools.Clear();net.ResetChain();var pool=new FakePool{CA=CA,Pair=PoolA};var twin=new FakePool{CA=Other,Pair=PoolB};net.Pools.Add(pool);net.Pools.Add(twin);string data=NewFolder();var said=new List<string>();
   using(var f=Open(data)){
    f.Quiet();var t=Safe(Quote(PoolA,1));t.VolumeRatio=2;t.Uniformity=.5;t.Structure="Alta HH/HL";t.CandleCount=20;t.ChartPair=PoolA;t.ChartSeen=t.ChainSeen=DateTime.UtcNow;t.RecentRecipients=20;t.TransferEvents=30;t.CreatorRecipients=0;t.CreatorOverlap=0;t.PeakBlockRecipients=2;t.PeakBlockShare=10;t.MultiRecipientTx=0;t.RepeatedRecipientShare=0;
    t.ConfirmedPrice=new PriceProof{Address=CA,Pair=PoolA,Dex=Dex,State="Preco corroborado (bruto)",Seen=DateTime.UtcNow,PrimarySeen=t.Seen,Primary=1,Secondary=1,PrimaryLiq=50000,SecondaryLiq=50000};f.tokens[CA]=t;var rival=Safe(Quote(PoolB,1));rival.Address=Other;rival.Permission.Address=Other;f.tokens[Other]=rival;
    string key=f.ReplayKey();Action round=()=>{if(studies)f.StudyRound();};
    if(studies){f.ReviewRivals(DateTime.UtcNow);Check(f.rivalCases.Count==1&&f.rivalCases[0].Entries.Any(e=>e.Study.Address==CA),"o contrato comprado tambem e concorrente em estudo");f.ViewBook(W,()=>{f.TryShadow(W,t,"Nenhum perfil: Momentum nao confirmado");f.TryShadow(W,rival,"Nenhum perfil: Momentum nao confirmado");});Check(f.shadows.Count>0,"e tambem rejeicao em estudo");}
    f.autoPaper.Checked=true;f.InBook(W,()=>f.RunEntries(W));Action age=()=>{foreach(var w in f.watches.Values.Concat(f.queues.Values)){w.Time=w.Time.AddSeconds(-10);w.QuoteSeen=w.QuoteSeen.AddSeconds(-10);}pool.Buys++;};
    Action<string> say=what=>said.Add(what+": filas "+f.queues.Count+", observando "+f.watches.Count+", "+string.Join(";",f.books[W].Positions.Select(p=>p.Address+" "+p.Qty.ToString("G9")))+" "+string.Join(";",f.books[W].History.Select(h=>h.Side+" "+h.Amount.ToString("G9")+" "+(h.Pnl??0).ToString("G9")+" "+h.Thesis))+" caixa "+f.books[W].Cash.ToString("G9"));
    say("inicio");round();f.Pass();say("cedo");age();round();f.Pass();say("fila");age();round();f.Pass();say("compra");
    foreach(double price in new[]{1.05,.97,1.6,1.7,1.2}){pool.Price=price;pool.Buys++;round();f.Pass();round();say("preco "+price);}
    Check(f.books[W].Positions.Count==0&&BookIssue(f.books[W],300)==null&&f.ReplayKey()==key,"ciclo completo, conciliado e com os mesmos parametros");if(studies)Check(f.rivalCases[0].Entries.All(e=>e.Study.Samples>0),"os estudos mediram durante o ciclo");f.closing=true;
   }Directory.Delete(data,true);net.Pools.Clear();return said;
  }

  // .NET allows two connections to one address when the program sets nothing, as in build 521. The addresses of this computer have no limit, so the test sets both.
  static void SlowStudies(FakeNet net){
   string dex="https://api.dexscreener.com/";var point=ServicePointManager.FindServicePoint(PublicApi.Route(new Uri(dex)));int old=point.ConnectionLimit;net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   Func<int,double> wait=limit=>{point.ConnectionLimit=limit;int open=0;net.Delay=p=>{if(p.Contains(CA))return 0;Interlocked.Increment(ref open);return 2500;};var slow=new[]{'7','8','9'}.Select(c=>Task.Factory.StartNew(()=>PublicApi.FetchQuoteBatch(new[]{Addr(c)}),TaskCreationOptions.LongRunning)).ToArray();
    // A busy computer may take long to start them: the measure begins only when the server holds as many as fit.
    var limitTime=Stopwatch.StartNew();while(Thread.VolatileRead(ref open)<Math.Min(3,limit)&&limitTime.ElapsedMilliseconds<10000)Thread.Sleep(10);Check(Thread.VolatileRead(ref open)==Math.Min(3,limit),"consultas lentas abertas: "+open);Thread.Sleep(100);var clock=Stopwatch.StartNew();var got=PublicApi.FetchQuoteBatch(new[]{CA});double ms=clock.Elapsed.TotalMilliseconds;Task.WaitAll(slow);Check(got.Rows.Count==1,"posicao respondida");return ms;};
   try{double two=wait(2),eight=wait(PublicApi.Connections);Console.WriteLine("       tres consultas lentas: a da posicao leva "+two.ToString("0")+" ms com 2 conexoes e "+eight.ToString("0")+" ms com "+PublicApi.Connections);Check(two>1200,"com duas conexoes a posicao espera uma vaga: "+two);Check(eight<1200,"com vaga livre a posicao nao espera: "+eight);}finally{point.ConnectionLimit=old;net.Delay=null;net.Pools.Clear();}
  }

  // Every place of every study taken at the same time.
  static void FullLoad(FakeNet net){
   net.Pools.Clear();string data=NewFolder();
   using(var f=Open(data)){
    f.Quiet();var r=new Random(5);var now=DateTime.UtcNow;f.ViewBook(W,()=>{for(int i=1;i<=420;i++)f.TryShadow(W,f.Refusal(i),"Nenhum perfil: Momentum nao confirmado");});
    for(int i=0;i<RivalEngine.Cap-400;i++){var t=f.Refusal(100000+i);t.Symbol=t.Name="N"+(char)('A'+i%26)+(char)('A'+i/26%26)+(char)('A'+i/676);t.Creator=null;var x=RivalTrack.Of(t);x.Read(t);f.rivalTracks[x.Key]=x;}
    for(int g=0;g<15;g++)for(int k=0;k<2;k++){var t=f.Refusal(200000+g*2+k);t.Symbol=t.Name="QZR"+(char)('A'+g);f.tokens[t.Address]=t;}
    var clock=Stopwatch.StartNew();f.ReviewRivals(DateTime.UtcNow);double review=clock.Elapsed.TotalMilliseconds;Check(f.shadows.Count==48&&f.census.Count==CensusLimit&&f.rivalCases.Count==15,"estudos cheios: "+f.shadows.Count+", "+f.census.Count+", "+f.rivalCases.Count);
    clock.Restart();f.SaveRivals();double rivals=clock.Elapsed.TotalMilliseconds;clock.Restart();f.SaveCensus();double light=clock.Elapsed.TotalMilliseconds;long before=Settled();
    foreach(var a in f.census)a.Started=a.LastQuote=now.AddMinutes(-5.2);string books=State(f);int calls=net.Count("dexscreener");f.StudyRound();int used=net.Count("dexscreener")-calls;net.FailPath="tokens/v1";/* and once with the source down */f.StudyRound();net.FailPath=null;
    Console.WriteLine("       analise "+review.ToString("0")+" ms, gravacao "+rivals.ToString("0")+" ms e "+light.ToString("0")+" ms, "+used+" consultas por rodada, memoria "+(Settled()/1048576)+" MB, "+((Settled()-before)/1024)+" KB a mais depois da rodada");
    Check(used<=8,"no maximo oito consultas por rodada: "+used);Check(State(f)==books&&f.queues.Count==0,"fonte fora do ar nao mexe nas carteiras");Check(f.census.All(a=>!a.Trace.Drained.HasValue)&&f.rivalCases.SelectMany(c=>c.Entries).All(e=>!e.FallenAt.HasValue),"falha da fonte nao vira pool vazio");Check(review+rivals+light<4000,"a janela nao fica presa");f.closing=true;
   }PublicApi.ResetLimits();Directory.Delete(data,true);
  }

  // The draws of the laboratory run outside the window: the positions go on being read, and sold, meanwhile.
  static void DrawsAndMonitor(FakeNet net){
   net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();
   using(var f=Open(data)){
    f.Quiet();FillRisk(f,440);f.Go("Laboratório",9);f.labBook.SelectedItem="Moderado";var input=f.LabInput();f.Hold(W);long before=Settled();var clock=Stopwatch.StartNew();double took=0,cpu=Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;LabRisk risk=null;
    var draws=Task.Run(()=>{risk=LabRisk.Of(LabReport.Run(input));took=clock.Elapsed.TotalMilliseconds;});double worst=0;int passes=0;bool sold=false;
    while(!draws.IsCompleted||passes<5){var one=Stopwatch.StartNew();if(passes==3)pool.Price=.5;pool.Buys++;f.Pass();worst=Math.Max(worst,one.Elapsed.TotalMilliseconds);passes++;if(passes==4)sold=f.books[W].Positions.Count==0&&!draws.IsCompleted;Thread.Sleep(20);}draws.Wait();
    Console.WriteLine("       sorteio de 1.000 periodos em "+took.ToString("0")+" ms, processador "+(Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds-cpu).ToString("0")+" ms, "+passes+" leituras das posicoes, a mais lenta em "+worst.ToString("0")+" ms, memoria "+((Settled()-before)/1024)+" KB a mais");
    Check(risk!=null&&f.books[W].Positions.Count==0&&f.LastSale(W)!=null,"o stop saiu"+(sold?" com o sorteio em andamento":""));Check(worst<3000,"o monitor nao espera o sorteio: "+worst);f.closing=true;
   }Directory.Delete(data,true);net.Pools.Clear();
  }

  // Closing, reopening, exporting and losing one file: each study keeps its own.
  static void StudyFiles(FakeNet net){
   net.Pools.Clear();string dir=NewFolder(),data=Path.Combine(dir,"dados");Directory.CreateDirectory(data);DiagnosticsLog.Init(Path.Combine(data,"diagnosticos-v57"));string books;
   try{
    using(var f=Open(data)){
     f.Quiet();f.Hold(W);f.ViewBook(W,()=>{for(int i=1;i<=70;i++)f.TryShadow(W,f.Refusal(i),"Nenhum perfil: Momentum nao confirmado");});foreach(int i in new[]{900,901}){var t=f.Refusal(i);t.Symbol=t.Name="GEMEO";f.tokens[t.Address]=t;}f.ReviewRivals(DateTime.UtcNow);
     string zip=Path.Combine(dir,"d.zip"),open=Path.Combine(dir,"aberto");int kept=f.rejections.Count;var going=f.ExportTo(zip);foreach(var a in f.census.Take(2).ToArray()){a.Apply(null,a.Started.AddMinutes(126));f.census.Remove(a);f.FinishRejection(a,DateTime.UtcNow);}Wait(going);Check(f.rejections.Count==kept+2,"dois estudos terminam durante a exportacao");DiagnosticZip.Extract(zip,open);
     foreach(var name in new[]{"operacoes.csv","shadow_state.csv","rejeicoes.csv","rejeicoes_resumo.csv","shadow_cobertura.csv"})Check(File.Exists(Path.Combine(open,name)),"no pacote: "+name);Check(Directory.GetFiles(open,"concorrentes*.csv",SearchOption.AllDirectories).Length==2,"registros de concorrentes no pacote");
     var late=Directory.GetFiles(Path.Combine(open,"sessoes"),"rejeicoes*.csv",SearchOption.AllDirectories).Sum(x=>File.ReadAllLines(x).Length-1);Check(File.ReadAllLines(Path.Combine(open,"rejeicoes.csv")).Length==kept+1&&late<=0,"o que termina durante a exportacao fica fora do pacote inteiro: "+late);f.SaveBook();f.SaveCensus();f.SaveRivals();f.SaveShadows();books=State(f);f.closing=true;}
    using(var f=Open(data)){f.Quiet();Check(State(f)==books&&f.shadows.Count==48&&f.census.Count==20&&f.rivalCases.Count==1&&!f.storageFault,"tudo volta depois de reabrir: "+f.shadows.Count+" "+f.census.Count+" "+f.rivalCases.Count);f.closing=true;}
    foreach(var name in new[]{"concorrentes.json","shadow-censo.json"}){
     string copy=Path.Combine(dir,"copia-"+name);Directory.CreateDirectory(copy);foreach(var x in Directory.GetFiles(data))File.Copy(x,Path.Combine(copy,Path.GetFileName(x)));foreach(var x in Directory.GetFiles(copy,name+"*"))File.WriteAllText(x,"{quebrado");
     using(var f=Open(copy)){f.Quiet();bool rivals=name[0]=='c';Check(!f.storageFault&&State(f)==books&&f.shadows.Count==48,name+" ilegivel nao bloqueia o agente");Check(f.rivalFault==rivals&&f.censusFault==!rivals&&(rivals?f.census.Count==20:f.rivalCases.Count==1),name+" ilegivel nao afeta o outro estudo");f.closing=true;}}
    // A folder from before the studies existed.
    foreach(var x in Directory.GetFiles(data,"concorrentes.json*").Concat(Directory.GetFiles(data,"shadow-censo.json*")).Concat(Directory.GetFiles(data,"rejeicoes.ndjson*")))File.Delete(x);using(var f=Open(data)){f.Quiet();Check(State(f)==books&&!f.storageFault&&!f.rivalFault&&!f.censusFault&&f.shadows.Count==48,"pasta anterior aos estudos abre igual");f.closing=true;}
   }finally{DiagnosticsLog.Close();}Directory.Delete(dir,true);
  }
 }
}
