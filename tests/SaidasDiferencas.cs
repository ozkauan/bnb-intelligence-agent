using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // Each episode runs twice, with the option off and on. The first number of an episode is what the reference does today. Every price and time is invented.
 public partial class MainForm {
  sealed class LaneRun {public string Trades;public string[] Rows;public bool Open;}
  // The end of a pause without waiting for it: the limits of both rules are over.
  static void PauseOver(){PublicApi.ResetLimits();}
  static LaneRun LaneEpisode(FakeNet net,bool on,Action<MainForm,FakePool> script,bool held=true){
   string dir=P0Folder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));LaneFresh(net);net.Reserve=1e18;var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   try{using(var f=QOpen(dir)){
     f.timer.Stop();f.followTimer.Stop();f.exitSwitch.Checked=true;f.autoPaper.Checked=!held;PublicApi.ResetLimits();if(held)f.Hold(W);EngineLab.Use(on?new[]{EngineLab.ExitQueues}:null);if(held)f.Pass();script(f,pool);
     Check(BookIssue(f.books[W],300)==null,"a carteira concilia nos dois casos");string trades=string.Join(" > ",f.books[W].History.Skip(held?1:0).Select(t=>t.Side+" a "+Convert.ToString(t.FillPrice,CultureInfo.InvariantCulture)+", "+(t.Side==Ledger.Purchase?"":t.Thesis)));
     string rows=QLog("motor_experimental");f.closing=true;return new LaneRun{Trades=trades,Rows=rows.Split('\n').Where(x=>x.Contains(EngineLab.ExitQueues)).ToArray(),Open=f.books[W].Positions.Count>0};
   }}finally{LaneClear(net);net.Pools.Clear();net.ResetChain();PublicApi.ResetLimits();P11Clean();}
  }
  static void LaneDifferences(FakeNet net){
   Action<FakePool,double> at=(p,x)=>{p.Price=x;p.Buys++;};Action<MainForm> scannerLimited=f=>Limited429(net,"300",()=>{Fails(f.Scan);});
   Action<string,Action<MainForm,FakePool>> same=(name,script)=>{var a=LaneEpisode(net,false,script);var b=LaneEpisode(net,true,script);Check(a.Trades==b.Trades&&a.Open==b.Open,name+": as mesmas operacoes: "+a.Trades+" / "+b.Trades);Check(a.Rows.Length==0&&b.Rows.Length==0,name+": nenhuma diferenca registrada: "+string.Join(" ",b.Rows));};
   // 1. Without a limit given to somebody else, the two rules do the same.
   same("sem falhas",(f,p)=>{foreach(double x in new[]{1.05,1.6,1.9,1.5,1.2}){at(p,x);f.Pass();}});same("sem falhas, com stop",(f,p)=>{foreach(double x in new[]{1.1,.9,.6}){at(p,x);f.Pass();}});
   same("fonte fora",(f,p)=>{lock(net.Down)net.Down.Add("dexscreener");f.Pass();at(p,.7);f.Pass();LaneClear(net);at(p,.5);f.Pass();});
   same("respostas invalidas",(f,p)=>{lock(net.Garbage)net.Garbage.Add("dexscreener");f.Pass();LaneClear(net);foreach(double x in new[]{double.NaN,-1,0,.5}){at(p,x);f.Pass();}});
   same("429 recebido pelas proprias saidas",(f,p)=>{Limited429(net,"300",f.Pass);at(p,.5);f.Pass();at(p,.45);PauseOver();f.Pass();});
   same("429 so nas listas",(f,p)=>{Limited429(net,"300",()=>{NoAnswer(()=>PublicApi.As(LaneUse.Scanner,()=>typeof(PublicApi).GetMethod("Get",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,new object[]{"https://api.dexscreener.com/token-boosts/latest/v1"})));});at(p,1.1);f.Pass();at(p,.5);f.Pass();});
   same("a fonte repete o mesmo preco",(f,p)=>{for(int i=0;i<4;i++)f.Pass();at(p,.5);f.Pass();});
   // 2. The limit was given to the scanner, and the price moved while the reference was silent. Each difference has its line.
   Action<string,Action<MainForm,FakePool>,string,string> other=(name,script,off,now)=>{
    var a=LaneEpisode(net,false,script);var b=LaneEpisode(net,true,script);Check(a.Rows.Length==0&&(off==""?a.Trades=="":a.Trades.Contains(off)),name+", referencia: "+a.Trades);Check(b.Trades.Contains(now)&&a.Trades!=b.Trades,name+", com as filas: "+b.Trades);
    int trades=b.Rows.Count(r=>r.Contains("não teria esta cotação agora"));Check(b.Rows.Any(r=>r.Contains(PublicApi.AskedInPause))&&trades>=1,name+": a consulta e cada operacao ficam registradas: "+string.Join(" ",b.Rows));};
   other("queda que volta durante a pausa",(f,p)=>{scannerLimited(f);at(p,.5);f.Pass();at(p,1.02);f.Pass();PauseOver();at(p,1.03);f.Pass();},"","Venda virtual a 0.5, ");
   other("queda que continua",(f,p)=>{scannerLimited(f);at(p,.7);f.Pass();at(p,.2);f.Pass();PauseOver();f.Pass();},"Venda virtual a 0.2, ","Venda virtual a 0.7, ");
   other("alta durante a pausa",(f,p)=>{scannerLimited(f);at(p,1.7);f.Pass();at(p,1.02);PauseOver();f.Pass();},"","take profit parcial");
   // 3. The limit was given to the scanner and the price did not move: more questions, the same operations.
   Action<MainForm,FakePool> quiet=(f,p)=>{scannerLimited(f);for(int i=0;i<3;i++){at(p,1+.01*i);f.Pass();}PauseOver();f.Pass();};var c=LaneEpisode(net,false,quiet);var d=LaneEpisode(net,true,quiet);Check(c.Trades==""&&d.Trades==""&&d.Rows.Length==3&&d.Rows.All(r=>r.Contains("consulta:")),"sem movimento so mudam as consultas: "+d.Rows.Length);
   // 4. An order in the queue is confirmed by the same pass of the monitor, so it can be filled where the reference lets it expire. The rules of the purchase are the same.
   Action<MainForm,FakePool> order=(f,p)=>{
    f.strategyMode.SelectedItem=W;var ready=Ready522(1);f.TrackQuotes(new[]{ready});f.Merge(ready);f.InBook(W,()=>f.RunEntries(W));foreach(var w in f.watches.Values)w.Time=w.Time.AddSeconds(-10);at(p,1.002);f.Pass();Check(f.queues.Count==1,"ordem em fila");
    foreach(var w in f.queues.Values)w.Time=w.Time.AddSeconds(-2);NoAnswer(()=>Limited429(net,"300",()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.Lookup(CA))));at(p,1.004);f.Pass();foreach(var w in f.queues.Values)w.Time=w.Time.AddSeconds(-50);PauseOver();f.Pass();};
   c=LaneEpisode(net,false,order,false);d=LaneEpisode(net,true,order,false);Check(!c.Open&&c.Trades=="","referencia: a ordem expira: "+c.Trades);Check(d.Open&&d.Trades.StartsWith("Compra virtual a 1.004",StringComparison.Ordinal)&&d.Rows.Any(r=>r.Contains("Compra virtual em "+W)),"com as filas a ordem e preenchida, e fica registrada: "+d.Trades+" "+string.Join(" ",d.Rows));
  }

  static void LaneFacts(){
   var told=new List<string>();var x=new ExitFacts((k,g,t,why)=>told.Add(k+" "+g.ToString("0",CultureInfo.InvariantCulture)+"/"+t.ToString("0",CultureInfo.InvariantCulture)+" "+why));var now=PriceStart;var open=new Dictionary<string,string>{{"a",null},{"b","sem cotação"}};
   for(int i=0;i<=60;i++)x.Look(open,now.AddSeconds(i));Check(told.Count==1&&told[0]=="saida_preco_em_dia 60/120 sem cotação","um fato por minuto, com o motivo: "+string.Join(" | ",told));
   x.Look(open,now.AddSeconds(200));Check(told.Count==2&&told[1].StartsWith("saida_preco_em_dia 0/280 programa parado",StringComparison.Ordinal),"o programa parado nao conta como preco em dia: "+told[1]);
   x.Look(new Dictionary<string,string>(),now.AddSeconds(201));Check(told.Count==2,"sem posicao nao ha fato");x.Look(new Dictionary<string,string>(),now.AddSeconds(900));x.Look(new Dictionary<string,string>{{"a",null}},now.AddSeconds(901));x.Look(new Dictionary<string,string>{{"a",null}},now.AddSeconds(903));x.Flush();Check(told.Last()=="saida_preco_em_dia 3/3 ","o tempo sem posicao nao entra: "+told.Last());
   // The clock of the computer may go back: nothing negative is published.
   x.Look(open,now.AddSeconds(500));x.Look(open,now.AddSeconds(400));x.Flush();Check(told.Count==4||told.Count==3,"relogio que volta");
   told.Clear();x.Assessed("a","1",now);x.Assessed("a","2",now.AddSeconds(30));Check(x.Sold("a",now,now.AddSeconds(60))==30&&told.Single()=="saida_queda_detectada 1/1 ","conta da ultima cotacao acima do stop: "+told[0]);Check(!x.Sold("a",now,now.AddSeconds(61)).HasValue&&told.Count==1,"varias carteiras no mesmo pool sao uma queda");
   // The same content again is not a new price. A frozen source cannot make a late sale look quick.
   told.Clear();for(int i=0;i<100;i+=5)x.Assessed("c","1",now.AddSeconds(i));Check(x.Sold("c",now,now.AddSeconds(100))==100&&told.Single().StartsWith("saida_queda_detectada 0/1 sem prova de até 60 s",StringComparison.Ordinal),"fonte congelada: "+told[0]);
   Check(x.Sold("d",now.AddSeconds(-20),now)==20&&!x.Sold("e",DateTime.MinValue,now).HasValue,"sem avaliacao anterior vale a abertura da posicao, e sem ela nada e publicado");Check(x.Falls==3&&x.InTime==2&&x.Times.Read(ExitFacts.Fall).Total==3,"os tempos ficam para o p50, p95 e p99");
  }
  static void LaneEvidence(FakeNet net,MainForm f,FakePool pool){
   // The tick of one second of the studies publishes facts of its own (the cost of the operation that just ended), so here it only runs when the test asks.
   f.chainTimer.Stop();var facts=new List<ReadyFact>();ReadyFeed.Listen("teste",facts.Add);var now=DateTime.UtcNow;f.LaneTick(now);f.LaneTick(now.AddSeconds(5));Check(f.exitFacts.Times.Read(ExitFacts.AgeContent)!=null,"a idade do preco em uso e medida");
   f.exitFacts.Flush();var price=facts.Single();Check(price.Key==ReadyFeed.ExitPrice&&price.Good==price.Total,"cotacao em dia: "+price.Why);lock(net.Down)net.Down.Add("dexscreener");f.Pass();foreach(var t in f.tokens.Values.Concat(f.trackedQuotes.Values))t.Seen=t.Seen.AddSeconds(-20);f.LaneTick(now.AddSeconds(25));f.exitFacts.Flush();Check(facts.Last().Good<facts.Last().Total&&facts.Last().Why.Contains("sem cotação"),"fonte fora: "+facts.Last().Why);LaneClear(net);
   pool.Price=.5;pool.Sells++;f.Pass();Check(Sold(f)&&facts.Last().Key==ReadyFeed.FallSeen&&facts.Last().Good==1,"a queda vira um fato");f.RoundTick(DateTime.UtcNow);Check(facts.Last().Key==ReadyFeed.CostMatch&&facts.Count(x=>x.Key==ReadyFeed.FallSeen)==1,"o custo conferido vem depois, e a queda continua sendo um fato so");Check(QLog("saida_quedas").Contains("Stop loss"),"e uma linha do registro");
   string text=f.LaneText();Check(text.Contains("desligadas")&&text.Contains("1 de 1")&&text.Contains("99%"),"relatorio: "+text);LaneOn();f.Pass();Check(f.LaneText().Contains("no máximo 60"),"com as filas, o orcamento aparece");string dir=NewFolder();f.LaneExport(dir);Check(File.ReadAllText(Path.Combine(dir,"saidas","tempos.csv")).Contains("p99"),"exportacao");
   var list=new List<StudyReport>();f.LaneReport(list);Check(list.Count==1&&list[0].Front=="P1.1-B","relatorio publicado");
  }
 }
}
