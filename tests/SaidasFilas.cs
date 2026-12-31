using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // The lanes of the engine, off and on, with the program itself against a server that fails on purpose. Every address, price and time is invented.
 public partial class MainForm {
  static partial void LaneTests(Dictionary<string,Action> to,FakeNet net){
   to["p1.1 saidas desligadas"]=()=>LaneProgram(net,LanesOff);to["p1.1 saidas 429 do scanner"]=()=>LaneProgram(net,LaneScanner);to["p1.1 saidas 429 das saidas"]=()=>LaneProgram(net,LaneExits);
   to["p1.1 saidas indisponibilidade"]=()=>LaneProgram(net,LaneOutage);to["p1.1 saidas falhas juntas"]=()=>LaneProgram(net,LaneTogether);to["p1.1 saidas orcamento"]=()=>LaneProgram(net,LaneBudget);to["p1.1 saidas diferencas"]=()=>LaneDifferences(net);to["p1.1 saidas laboratorio 44"]=()=>LaneProgram(net,LaneLab44);to["p1.1 saidas evidencias"]=()=>{LaneFacts();LaneProgram(net,LaneEvidence);};
  }
  const string Tokens="/tokens/v1";
  // One wallet with one position bought at 1, and the scanner that runs only when it is called.
  static void LaneProgram(FakeNet net,Action<FakeNet,MainForm,FakePool> test){
   string dir=P0Folder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));LaneFresh(net);var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   try{using(var f=QOpen(dir)){f.timer.Stop();f.followTimer.Stop();f.exitSwitch.Checked=true;f.autoPaper.Checked=false;f.Hold(W);f.Pass();Check(f.book.Positions.Count==1,"posicao aberta");test(net,f,pool);f.closing=true;}}
   finally{LaneClear(net);net.Pools.Clear();PublicApi.ResetLimits();P11Clean();}
  }
  // An earlier group may leave its pools and its limits in the shared server.
  static void LaneFresh(FakeNet net){LaneClear(net);net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();}
  static void LaneClear(FakeNet net){lock(net.Limited)net.Limited.Clear();lock(net.Down)net.Down.Clear();lock(net.Garbage)net.Garbage.Clear();lock(net.Broken)net.Broken.Clear();net.RetryAfter=null;net.SlowPath=null;net.SlowMs=0;net.FailPath=null;}
  static void LaneOn(){EngineLab.Use(new[]{EngineLab.ExitQueues});PublicApi.ResetLimits();}
  static void Limited429(FakeNet net,string wait,Action ask){lock(net.Limited)net.Limited.Add("dexscreener");net.RetryAfter=wait;try{ask();}finally{lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;}}
  static bool NoAnswer(Action a){try{a();return false;}catch(Exception){return true;}}
  static int DexHits(FakeNet net){return net.Count("dexscreener");}
  static bool Sold(MainForm f){return f.books[W].Positions.Count==0&&f.LastSale(W)!=null&&f.LastSale(W).Thesis.Contains("Stop loss");}
  static ProviderLanes DexLanes(){return PublicApi.LanesOf("api.dexscreener.com");}

  static void LanesOff(FakeNet net,MainForm f,FakePool pool){
   Check(DexLanes()==null&&PublicApi.LaneRefusal("api.dexscreener.com",LaneUse.Network)==null,"de fabrica as filas nao existem");
   Limited429(net,"300",()=>{Fails(f.Scan);});int hits=DexHits(net);pool.Price=.5;pool.Sells++;f.Pass();Check(DexHits(net)==hits&&f.books[W].Positions.Count==1,"desligadas, a pausa continua sendo uma so");Check(PublicApi.ExitsPaused(DateTime.UtcNow)==PublicApi.DexPaused(DateTime.UtcNow)&&PublicApi.DexPaused(DateTime.UtcNow),"a mesma pausa para todos");
   Check(QLog("motor_experimental")=="","nada e registrado com elas desligadas");string key=f.ReplayKey();EngineLab.Use(new[]{EngineLab.ExitQueues});Check(f.ReplayKey()!=key&&f.ReplayKey().StartsWith(key,StringComparison.Ordinal),"ligadas, a chave das amostras e outra");EngineLab.Use(null);Check(f.ReplayKey()==key,"e volta a mesma, letra por letra");
  }
  static void LaneScanner(FakeNet net,MainForm f,FakePool pool){
   LaneOn();Limited429(net,"300",()=>{Fails(f.Scan);});var l=DexLanes();var now=DateTime.UtcNow;Check(l.Limits[(int)LaneUse.Scanner]>0&&l.Limits[(int)LaneUse.Exit]==0&&(l.Until(LaneUse.Scanner)-now).TotalSeconds>280,"o 429 foi do scanner");
   Check(!PublicApi.ExitsPaused(now)&&PublicApi.DexPaused(now),"as saidas podem perguntar, e os estudos sabem do limite");int hits=DexHits(net);var refused=NoAnswer(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.Lookup(CA)));Check(refused&&DexHits(net)==hits,"o scanner obedece ao prazo");
   Check(PublicApi.FetchQuoteBatch(new[]{CA}).Failed.Count==1&&DexHits(net)==hits,"e quem vem depois dele tambem");
   pool.Price=.5;pool.Sells++;f.Pass();Check(DexHits(net)==hits+1&&Sold(f),"a queda de 50% e vendida na passada seguinte, com uma consulta");
   string log=QLog("motor_experimental");Check(log.Contains("em silêncio, pela pausa única")&&log.Contains("saídas")&&log.Contains("Venda virtual")&&log.Contains(W)&&log.Contains("Stop loss"),"a diferenca e a venda ficam explicadas: "+log);
   Check(BookIssue(f.books[W],300)==null,"a carteira concilia");
  }
  static void LaneExits(FakeNet net,MainForm f,FakePool pool){
   LaneOn();Limited429(net,"300",f.Pass);var l=DexLanes();var now=DateTime.UtcNow;Check(l.Limits[(int)LaneUse.Exit]==1&&(l.Until(LaneUse.Exit)-now).TotalSeconds>280&&(l.Until(LaneUse.Scanner)-now).TotalSeconds>280,"o prazo dado as saidas para todos");
   int hits=DexHits(net);pool.Price=.5;pool.Sells++;for(int i=0;i<3;i++)f.Pass();Fails(f.Scan);Check(net.Count("dexscreener")-hits<=2&&f.books[W].Positions.Count==1,"o prazo do provedor e obedecido, inclusive pelas saidas: "+(DexHits(net)-hits)); // the two lists have their own limit
   Check(PublicApi.ExitsPaused(now),"a tela sabe que as saidas esperam");
   // The scanner was told 300 s. The exits find out by themselves with one request, and wait the same time when they are refused without a time.
   PublicApi.ResetLimits();Limited429(net,"300",()=>{NoAnswer(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.Lookup(CA)));});Limited429(net,null,f.Pass);hits=DexHits(net);for(int i=0;i<3;i++)f.Pass();Check(DexHits(net)==hits&&(DexLanes().Until(LaneUse.Exit)-DateTime.UtcNow).TotalSeconds>280,"recusadas tambem, as saidas seguem o prazo que o provedor ja tinha dado");
   PublicApi.ResetLimits();f.Pass();Check(Sold(f),"depois do prazo a primeira passada vende");
  }
  static void LaneOutage(FakeNet net,MainForm f,FakePool pool){
   LaneOn();pool.Price=.5;pool.Sells++;
   Action<string> held=why=>{f.Pass();Check(f.books[W].Positions.Count==1&&f.LastSale(W)==null&&f.monitorFailures>0,why+": nenhuma venda e nenhum preco inventado");Check(!PublicApi.ExitsPaused(DateTime.UtcNow),why+": sem limite nao ha pausa");};
   lock(net.Down)net.Down.Add("dexscreener");held("fonte fora");LaneClear(net);lock(net.Broken)net.Broken.Add("dexscreener");held("HTTP 503");LaneClear(net);lock(net.Garbage)net.Garbage.Add("dexscreener");held("JSON cortado");LaneClear(net);
   net.SlowPath=Tokens;net.SlowMs=7000;var w=Stopwatch.StartNew();held("fonte lenta");Check(w.Elapsed.TotalSeconds>3&&w.Elapsed.TotalSeconds<6.5,"a passada desiste em 4 s, e a seguinte pergunta de novo: "+w.Elapsed.TotalSeconds.ToString("0.0"));LaneClear(net);
   // An answer without price or with an impossible one is not a sale either.
   pool.Price=double.NaN;f.Pass();Check(f.books[W].Positions.Count==1,"resposta sem preco");pool.Price=-3;f.Pass();Check(f.books[W].Positions.Count==1,"preco negativo");pool.Price=0;f.Pass();Check(f.books[W].Positions.Count==1,"preco zero nao e preco");
   pool.Price=.5;f.Pass();Check(Sold(f)&&f.monitorFailures==0,"na volta a primeira passada vende com o preco real");
  }
  // Everything at once: the scanner limited, the contract audit limited too, the scanner stuck in a slow answer, and the price falling.
  static void LaneTogether(FakeNet net,MainForm f,FakePool pool){
   LaneOn();lock(net.Limited)net.Limited.Add("gopluslabs");net.RetryAfter="300";Limited429(net,"300",()=>{Fails(f.Scan);});lock(net.Limited)net.Limited.Add("gopluslabs");net.RetryAfter="300";var t=f.tokens[CA].Copy();PublicApi.As(LaneUse.Scanner,()=>PublicApi.AuditSecurity(t));lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;
   var goplus=PublicApi.LanesOf("api.gopluslabs.io");Check(goplus.Until(LaneUse.Scanner)>DateTime.UtcNow&&goplus.Until(LaneUse.Exit)<=DateTime.UtcNow,"o limite da auditoria tambem fica com quem o recebeu");
   var p=f.books[W].Positions[0];Wait(f.RenewTax(p,null));Check(f.exitProof.ContainsKey(ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex)),"a posicao ainda renova o imposto de venda");
   // Four slow requests of the studies in the air do not hold the exits.
   net.SlowPath="/token-pairs/";net.SlowMs=3000;PublicApi.ResetLimits();var slow=Enumerable.Range(0,6).Select(i=>Task.Factory.StartNew(()=>{try{PublicApi.Lookup(CA);}catch(Exception){}},TaskCreationOptions.LongRunning)).ToArray();Thread.Sleep(300);
   pool.Price=.5;pool.Sells++;var w=Stopwatch.StartNew();f.Pass();Check(Sold(f)&&w.Elapsed.TotalSeconds<2,"a venda nao espera as consultas lentas dos outros: "+w.Elapsed.TotalSeconds.ToString("0.0"));Wait(Task.WhenAll(slow));
   Check(DexLanes().Refused[(int)LaneUse.Study]>=2,"os estudos tem no maximo quatro consultas no ar");
  }
  static void LaneBudget(FakeNet net,MainForm f,FakePool pool){
   LaneOn();f.Pass();var l=DexLanes();Check(l.Reserve(LaneUse.Exit)==24&&l.Sent[(int)LaneUse.Exit]==1,"uma passada, uma consulta das saidas");
   // 40 contracts: the first 30 have the position, the others only wait for a purchase.
   var ids=new[]{CA}.Concat(Enumerable.Range(1,39).Select(i=>"0x"+i.ToString("x").PadLeft(40,'0'))).ToArray();PublicApi.As(LaneUse.Order,()=>PublicApi.FetchQuoteBatch(ids,1));Check(l.Sent[(int)LaneUse.Exit]==2&&l.Sent[(int)LaneUse.Order]==1,"a parte com posicao vai na fila das saidas");
   // The studies of the networks spend their own budget, and only what the ones before them leave.
   for(int i=0;i<80;i++)PublicApi.LaneOutside("api.dexscreener.com",LaneUse.Network);Check(PublicApi.LaneRefusal("api.dexscreener.com",LaneUse.Network)==ProviderLanes.NoRoom,"sem lugar para as outras redes");
   PublicApi.ResetLimits();l=DexLanes();l.Need(1);int n=0;while(PublicApi.LaneRefusal("api.dexscreener.com",LaneUse.Network)==null&&n<100){PublicApi.LaneOutside("api.dexscreener.com",LaneUse.Network);n++;}Check(n==60-24-4-20-4,"as outras redes so usam a sobra: "+n);
   var now=DateTime.UtcNow;int scanner=0;while(l.Take(LaneUse.Scanner,now)==null){l.Done(LaneUse.Scanner,now,false);scanner++;}Check(scanner==24,"o scanner ainda chega a parte dele e a dos estudos: "+scanner);int exits=0;while(l.Take(LaneUse.Exit,now)==null){l.Done(LaneUse.Exit,now,false);exits++;}Check(exits==28,"e as saidas a delas: "+exits);
   Check(l.Take(LaneUse.Exit,now)==ProviderLanes.NoRoom,"nem as saidas passam de 60 por minuto");PublicApi.LaneNeed(0);Check(l.Reserve(LaneUse.Exit)==12,"sem posicao a reserva e menor");
  }
 }
}
