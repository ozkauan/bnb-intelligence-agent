using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The four fronts together. Everything is fictitious: no address, value or time comes from a real operation.
 public partial class MainForm {
  // A chain that answers, lies, stops and refuses, always in the same order. The studies must survive it, and the engine must not notice.
  sealed class HostileChain:ISpareChain {
   public readonly RugPool Pool=new RugPool();readonly Random r=new Random(526);public int Requests,Faults;readonly object gate=new object();
   public HostileChain(){Pool.Launch(500,RugPool.Who(1),1000);}
   public string Refusal(string study){return null;}
   int Next(int n){lock(gate){Requests++;return r.Next(n);}}
   public ChainAnswer Read(ChainRequest q){int k=Next(10);if(k==0){Faults++;throw new IOException("defeito simulado");}if(k<4)return new ChainAnswer{Issue=k==1?AskIssue.Limited:k==2?AskIssue.NotYet:AskIssue.Transient,Why="falha simulada"};var x=Pool.Chain.Read(q);if(k==4&&x.Ok)x.Values=q.Asks.Select(a=>(object)"0xzz").ToArray();if(k==5&&x.Ok)x.Values=new object[q.Asks.Length];return x;}
   public ChainLogs Logs(LogRequest q){int k=Next(8);if(k==0){Faults++;throw new IOException("defeito simulado");}if(k<3)return new ChainLogs{Issue=AskIssue.Busy,Why="sem cota simulada"};return Pool.Chain.Logs(q);}
  }
  static Dictionary<string,bool> AllStudies(bool on){return Studies.All.ToDictionary(s=>s.Key,s=>on);}
  // The preferences are in a file, because the window reads them when it opens.
  static MainForm OpenStudies(string data,bool on,ISpareChain chain){
   File.WriteAllText(Path.Combine(data,"interface-v1.json"),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new UiPrefs{Studies=AllStudies(on)}));var f=Open(data);
   Check(Studies.All.All(s=>Studies.On(s.Key)==on),"opcoes lidas do arquivo: "+on);if(chain!=null)SpareChain.Now=chain;P0Ready(f);return f;
  }
  // The samples wait for the permanent history, which gives the version and the cohort of each one.
  static void P0Ready(MainForm f){
   f.HealthHeartbeat("Inicio");var w=Stopwatch.StartNew();while((f.journal==null||!f.journal.Store.Loaded||f.journal.Now==null||!f.learning.Ready(DateTime.UtcNow))&&w.ElapsedMilliseconds<15000){Thread.Sleep(10);Application.DoEvents();}
   Check(f.learning.Ready(DateTime.UtcNow),"historico e base de dados prontos");
  }
  static List<HistoryEvent> P0Samples(MainForm f){f.ChainStudiesTick(DateTime.UtcNow);f.learning.Store.Flush();return f.learning.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Sample}}).ToList();}
  static void P0Clean(){SpareChain.Now=SpareChain.None;Studies.Use(null);Moments.Reset();ReadingBoard.Reset();PoolReader.Reset();SwapReader.Reset();}
  // The same purchases, falls, refusals and sales. The result is everything that the wallet keeps.
  static string P0Session(MainForm f,int steps){
   var r=new Random(29);f.exitSwitch.Checked=true;var pools=Enumerable.Range(0,4).Select(i=>{var t=Safe(Quote("0x"+new string((char)('a'+i),40),1+i));t.Address=t.Permission.Address="0x"+new string((char)('1'+i),40);t.Symbol="J"+i;t.Age=20;return t;}).ToArray();f.book=f.books[W];
   for(int s=0;s<steps;s++){
    for(int k=0;k<pools.Length;k++){var t=pools[k]=pools[k].Copy();t.Price=Math.Max(.05,t.Price.Value*Math.Exp((r.NextDouble()-.5)*.3));t.Liquidity=r.Next(12)==0?20:40000;t.Seen=t.SecuritySeen=DateTime.UtcNow;t.Permission.Seen=DateTime.UtcNow;f.tokens[t.Address]=t;}
    f.TrackQuotes(pools,s%3==0?"Shadow":"Monitor");var x=pools[r.Next(pools.Length)];f.CaptureDecision(x,W,f.Reject(x)??"aprovado");if(f.book.Positions.Count<3)f.BuyCore(x,5,"conjunto",null,"Momentum");f.ManageExits();f.ChainStudiesTick(DateTime.UtcNow);if(s%5==0){Thread.Sleep(5);Application.DoEvents();}
   }
   return P0Book(f);
  }
  static string P0Book(MainForm f){var inv=System.Globalization.CultureInfo.InvariantCulture;return f.books[W].Cash.ToString("R",inv)+"|"+string.Join(";",f.books[W].Positions.Select(p=>p.Symbol+p.Qty.ToString("R",inv)+p.Cost.ToString("R",inv)+p.PeakPnl.ToString("R",inv)))+"|"+string.Join(";",f.books[W].History.Select(h=>h.Symbol+(h.Pnl??0).ToString("R",inv)+h.Thesis));}

  static Dictionary<string,Action> JointP0(FakeNet net){return new Dictionary<string,Action>{{"p0 conjunto motor igual",()=>P0SameEngine(net)},{"p0 conjunto sem futuro",()=>P0NoFuture(net)},{"p0 conjunto acesso proprio",()=>P0OwnAccess(net)},{"p0 conjunto reinicio",()=>P0Restart(net)}};}

  static void P0SameEngine(FakeNet net){
   string off=null;
   foreach(bool on in new[]{false,true})try{
    string dir=NewFolder();var chain=new HostileChain();
    using(var f=OpenStudies(dir,on,chain)){
     int hits;lock(net.Hits)hits=net.Hits.Values.Sum();string got=P0Session(f,150);lock(net.Hits)Check(net.Hits.Values.Sum()==hits,"nenhum pedido novo as fontes do motor");if(!on){off=got;Check(got.Split('|')[2].Split(';').Length>5,"a sessao tem operacoes");Check(chain.Requests==0,"desligado, nada e consultado");}
     else{Check(got==off,"com os oito estudos ligados e uma cadeia que mente e cai, a carteira e a mesma");Check(chain.Requests>10&&chain.Faults>0,"a cadeia foi usada e falhou: "+chain.Requests+", "+chain.Faults);Check(Moments.Listeners.Length>=3&&!Moments.Listeners.Any(x=>x.Out),"nenhum estudo caiu: "+string.Join(",",Moments.Listeners.Select(x=>x.Study+x.Faults)));
      string stage=NewFolder();f.ExportChainStudies(stage);string user=Environment.UserName;foreach(var file in Directory.GetFiles(stage,"*",SearchOption.AllDirectories).Where(x=>!x.EndsWith(".gz",StringComparison.Ordinal)&&!x.EndsWith(".zip",StringComparison.Ordinal))){string text=File.ReadAllText(file);Check(text.IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0,"a exportacao nao leva o caminho do computador: "+Path.GetFileName(file));}Directory.Delete(stage,true);
      Check(P0Samples(f).Count>=4,"as amostras foram gravadas");Check(f.ChainReports().Select(x=>x.Front).Distinct().Count()==4,"as quatro frentes tem relatorio");}
     f.closing=true;
    }
   }finally{P0Clean();}
  }
  // Front A finds the collapse after the decision. The sample of the decision must not have it, and the next one must.
  static void P0NoFuture(FakeNet net){
   try{
    string dir=NewFolder();using(var f=OpenStudies(dir,true,new HostileChain())){
     Studies.Use(new Dictionary<string,bool>{{Studies.Collection,true}});f.book=f.books[W];var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");
     Func<HistoryEvent,string> all=e=>f.js.Serialize(e.Data);f.CaptureDecision(t,W,"antes");Thread.Sleep(40);
     ReadingBoard.Put(AssetKey.Of(t),new StudyReading{Key="liquidez_colapso",State=ReadingState.Proven,Text="confirmado",Source="BNB Chain",Block=9,Coverage=1,Trust=Trust.High});
     var first=P0Samples(f).Single();Check(!all(first).Contains("liquidez_colapso"),"o que a cadeia mostrou depois da decisao nao entra na amostra dela");
     Thread.Sleep(40);t=t.Copy();t.Seen=t.SecuritySeen=DateTime.UtcNow;f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");Check(f.BuyCore(t,5,"teste",null,"Momentum"),"o colapso do estudo nao impede a compra do motor");
     var bought=P0Samples(f).Single(e=>e.Text("momento")==LearnSample.Bought);Check(all(bought).Contains("liquidez_colapso")&&all(bought).Contains("confirmado"),"e entra na seguinte, com a hora em que foi conhecido");f.closing=true;
    }
   }finally{P0Clean();}
  }
  // With the real access turned on, the studies only reach their own nodes. The sources of the engine see the same number of requests.
  static void P0OwnAccess(FakeNet net){
   var nodes=new FakeNodes();var counts=new List<Dictionary<string,int>>();var old=PublicApi.Route;
   foreach(bool on in new[]{false,true})try{
    net.Spare=nodes.Reply;lock(net.Hits)net.Hits.Clear();string dir=NewFolder();
    using(var f=OpenStudies(dir,on,null)){Check(object.ReferenceEquals(SpareChain.Now,f.chainAccess),"o acesso e o da frente C");P0Session(f,60);var until=DateTime.UtcNow.AddSeconds(4);while(DateTime.UtcNow<until){f.ChainStudiesTick(DateTime.UtcNow);Thread.Sleep(20);Application.DoEvents();}
     lock(net.Hits)counts.Add(new Dictionary<string,int>(net.Hits));Check((nodes.Calls>0)==on,"consultas dos estudos "+on+": "+nodes.Calls);f.closing=true;}
   }finally{net.Spare=null;P0Clean();}
   Func<string,bool> own=h=>h.Contains("48.club")||h.Contains("blockmachine")||h.Contains("pocket");foreach(var h in counts[1].Keys)Check(own(h)||counts[0].ContainsKey(h),"nenhuma fonte nova para o motor: "+h);Check(!counts[1].Keys.Any(h=>h.Contains("j7")),"J7 desconectado");
   Check(nodes.Calls<=25*4+10,"dentro da reserva inicial dos nos: "+nodes.Calls);
  }
  static void P0Restart(FakeNet net){
   string dir=NewFolder();string was=null;int rows=0;
   try{
    for(int turn=0;turn<3;turn++){
     var chain=new HostileChain();using(var f=OpenStudies(dir,true,chain)){
      if(turn>0)Check(P0Book(f)==was,"a carteira volta igual depois de fechar no meio da coleta");Check(!f.storageFault,"armazenamento em ordem");
      string got=P0Session(f,30);was=got;Check(got!=null,"sessao "+turn);rows+=chain.Requests;f.SaveBook();
      if(turn==1)foreach(var file in Directory.GetFiles(Path.Combine(dir,"estudos-cadeia"),"*.json",SearchOption.AllDirectories))try{File.WriteAllText(file,"{\"quebrado\":");}catch(IOException){} // a study file cut by a power failure
      if(turn==2)Check(!Moments.Listeners.Any(x=>x.Out),"arquivo de estudo quebrado nao derruba os estudos");f.closing=true;}
     P0Clean();
    }
    Check(rows>0,"houve coleta");
   }finally{P0Clean();}
  }

  // Testes.exe --decisoes-estudos saida.txt: the comparison with the previous build, with every study on and a chain that fails.
  internal static int DecisionsWithStudies(string file){
   var chain=new HostileChain();MainForm seen=null;int n=0;string heard="",problem=null;
   Beside=(f,t)=>{if(seen!=f){seen=f;Studies.Use(AllStudies(true));SpareChain.Now=chain;P0Ready(f);}n++;if(n%7==0)f.CaptureDecision(t,W,"comparacao");if(n%50==0)f.ChainStudiesTick(DateTime.UtcNow);if(n%1000==0){Thread.Sleep(30);heard=string.Join(", ",Moments.Listeners.Select(x=>x.Study+" "+x.Total));if(Moments.Listeners.Length<4||Moments.Listeners.Any(x=>x.Out))problem="um estudo parou de escutar";}};
   try{int code=Decisions(file);Console.WriteLine("estudos ligados: "+chain.Requests+" consultas, "+chain.Faults+" defeitos da cadeia, momentos ouvidos: "+heard+(problem==null?"":". FALHA: "+problem));return code==0&&chain.Requests>0&&problem==null?0:1;}finally{Beside=null;P0Clean();}
  }

  // Testes.exe --consumo minutos: the rhythm of the program (a scan of 60 tokens every 30 s, quotes every 5 s) in a time that runs faster. Off, as delivered and all on.
  internal static int StudyCost(string text){
   int minutes=int.Parse(text);Console.WriteLine("modo | ciclos | tela media (ms) | tela pior (ms) | CPU (s) | memoria (MB) | disco dos estudos (KB) | consultas");
   foreach(string mode in new[]{"tudo desligado","como entregue","tudo ligado"})try{
    string dir=NewFolder();var chain=new HostileChain();var on=mode=="tudo ligado";var prefs=on?AllStudies(true):mode=="como entregue"?new Dictionary<string,bool>():AllStudies(false);
    File.WriteAllText(Path.Combine(dir,"interface-v1.json"),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new UiPrefs{Studies=prefs}));
    using(var f=Open(dir)){
     SpareChain.Now=chain;var r=new Random(1);P0Ready(f);var cycle=new List<double>();var w=new Stopwatch();var cpu=Process.GetCurrentProcess().TotalProcessorTime;long before=GC.GetTotalMemory(true);var now=DateTime.UtcNow;
     var rows=Enumerable.Range(0,60).Select(i=>{var t=Random521(r,i);t.Pair="0x"+i.ToString("x").PadLeft(40,'b');t.Dex="pancakeswap";return t;}).ToArray();
     for(int s=0;s<minutes*12;s++){
      now=now.AddSeconds(5);bool scan=s%6==0;var quotes=(scan?rows:rows.Take(5)).Select(t=>{var x=t.Copy();if(x.Price.HasValue)x.Price*=1+(r.NextDouble()-.5)*.02;x.Seen=DateTime.UtcNow;f.tokens[x.Address]=x;return x;}).ToArray();
      w.Restart();f.TrackQuotes(quotes,scan?"Scanner":"Monitor");if(scan)foreach(var t in quotes)f.CaptureDecision(t,W,"consumo");for(int k=0;k<5;k++)f.ChainStudiesTick(now.AddSeconds(k-4));cycle.Add(w.Elapsed.TotalMilliseconds);if(s%20==0){Thread.Sleep(5);Application.DoEvents();}
     }
     Thread.Sleep(1500);Application.DoEvents();f.ChainStudiesTick(now.AddMinutes(1));Thread.Sleep(1500);Application.DoEvents();double spent=(Process.GetCurrentProcess().TotalProcessorTime-cpu).TotalSeconds;long after=GC.GetTotalMemory(true);string studies=Path.Combine(dir,"estudos-cadeia");
     long disk=Directory.Exists(studies)?Directory.GetFiles(studies,"*",SearchOption.AllDirectories).Sum(x=>new FileInfo(x).Length):0;Console.WriteLine(mode+" | "+cycle.Count+" | "+cycle.Average().ToString("0.00")+" | "+cycle.Max().ToString("0.0")+" | "+spent.ToString("0.0")+" | "+((after-before)/1048576.0).ToString("0.0")+" | "+disk/1024+" | "+chain.Requests);
     foreach(var l in Moments.Listeners)Console.WriteLine("  "+l.Study+": "+l.Total+" momentos, "+l.Ms.ToString("0")+" ms no total, pior "+l.Longest.ToString("0.0")+" ms");f.closing=true;
    }
   }finally{P0Clean();}
   return 0;
  }
 }
}
