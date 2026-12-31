using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Round P1.1, the five fronts in the same program: the integrity of the wallets, the lanes of the exits, the corrected scanner, the check of the costs and the readiness page.
 // Each front has its own tests. Here is only what appears when they meet. Every price, address and failure is invented.
 public partial class MainForm {
  static partial void JointP11(Dictionary<string,Action> to,FakeNet net){
   to["p1.1 conjunto motor igual"]=()=>P11Same(net);to["p1.1 conjunto evidencias"]=()=>P11Evidence(net);to["p1.1 conjunto carteira bloqueada"]=()=>P11Blocked(net);to["p1.1 conjunto disco e 429"]=()=>P11DiskAndLimit(net);
   to["p1.1 conjunto scanner e saidas"]=()=>P11ScannerAndExits(net);to["p1.1 conjunto coortes"]=P11Cohorts;to["p1.1 conjunto limite de 5 GB"]=()=>P11Limit(net);to["p1.1 conjunto abas"]=P11Tabs;
  }
  static readonly string[] BothOptions={EngineLab.ExitQueues,EngineLab.Scanner};
  static void Still(MainForm f){foreach(var x in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer,f.chainTimer})x.Stop();}
  static void EngineFile(string dir,params string[] on){File.WriteAllText(Path.Combine(dir,"motor-experimental.json"),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new EngineChoice{On=on}));}
  static void P11Round(FakeNet net,Action step){LaneFresh(net);net.Reserve=1e18;try{Rescues(step);}finally{LedgerFile.Broken=null;LaneFresh(net);PublicApi.Plan=new ScanPlan();PublicApi.ResetDiscovery();P11Clean();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(NewFolder(),"registros"));}}

  // The same market three times: as delivered, with every study on, and with every study and both options of the engine on. The options change when a source is asked and which tokens
  // the scanner brings, so with the same quotes the wallet must be the same.
  static void P11Same(FakeNet net){
   string first=null;for(int turn=0;turn<3;turn++){int now=turn;P11Round(net,()=>{
    string dir=NewFolder();var web=new HostileWeb();if(now==2)EngineFile(dir,BothOptions);
    using(var f=OpenRound(dir,now>0,web)){
     Check(EngineLab.Any==(now==2),"volta "+now+": opcoes do motor lidas do arquivo");string got=P0Session(f,150);P1Steps(f,now==0?.3:3);if(first==null){first=got;Check(got.Split('|')[2].Split(';').Length>5,"a sessao tem operacoes");Check(web.Requests==0&&f.ChainReports().All(r=>!r.Front.StartsWith("P1.1-B")&&!r.Front.StartsWith("P1.1-C")),"como sai de fabrica, nada consulta e nada aparece a mais");}
     Check(got==first&&P0Book(f)==first,"volta "+now+": a mesma carteira");Check(P1Out()=="","volta "+now+": ninguem parou: "+P1Out());Check(f.IntegrityHold(W)==null&&Verdict(f).Proven,"volta "+now+": carteira comprovada: "+Verdict(f).Detail);
     var costs=CostCheck.All(f.books).Where(c=>c.Known).ToArray();Check(costs.Length>5&&costs.All(c=>c.Ok),"volta "+now+": a conta de cada operacao fecha: "+string.Join(", ",costs.Where(c=>!c.Ok).Select(c=>c.Why).Distinct()));
     string stage=NewFolder();f.ExportChainStudies(stage);foreach(var file in Directory.GetFiles(stage,"*",SearchOption.AllDirectories).Where(x=>!x.EndsWith(".gz",StringComparison.Ordinal)&&!x.EndsWith(".zip",StringComparison.Ordinal))){string text=File.ReadAllText(file);Check(text.IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0,"a exportacao nao leva o caminho do computador: "+Path.GetFileName(file));}Directory.Delete(stage,true);f.closing=true;
    }
   });}
  }

  // A real life of one position. What each front says must reach the page of readiness, with the cohort of the moment, and nothing may be said twice.
  static void P11Evidence(FakeNet net){
   foreach(bool on in new[]{false,true})P11Round(net,()=>{
    string dir=NewFolder(),tag=on?"ligadas: ":"desligadas: ";if(on)EngineFile(dir,BothOptions);var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
    using(var f=QOpen(dir)){
     Still(f);f.HealthHeartbeat("Inicio");Check(f.journal.Store.Flush(15000),"historico");f.exitSwitch.Checked=true;f.autoPaper.Checked=false;f.ChainStudiesTick(DateTime.UtcNow);Wait(f.CrossCheck());f.Hold(W);var now=DateTime.UtcNow;
     for(int i=0;i<4;i++){pool.Price=1+i*.01;pool.Buys++;f.Pass();f.ChainStudiesTick(now.AddSeconds(i+1));}pool.Price=.5;pool.Sells++;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss"),tag+"vendeu no stop");
     f.ChainStudiesTick(now.AddSeconds(62));f.VaultCheck(DateTime.UtcNow);f.exitFacts.Flush();f.CostTick(DateTime.UtcNow);string cohort=f.journal.Now.Cohort;var seen=f.ready.Session(Chains.Bsc,cohort);Func<string,ReadySum> of=k=>seen.SingleOrDefault(s=>s.Key==k);
     foreach(var k in new[]{ReadyFeed.Reconciled,ReadyFeed.ExitPrice,ReadyFeed.FallSeen,ReadyFeed.CostMatch})Check(of(k)!=null&&of(k).Total>0&&of(k).Good==of(k).Total,tag+k+" chegou a prontidao: "+(of(k)==null?"nada":of(k).Good+"/"+of(k).Total+" "+string.Join(", ",of(k).Why.Keys)));
     Check(of(ReadyFeed.FallSeen).Total==1&&of(ReadyFeed.CostMatch).Total==1,tag+"uma queda e uma operacao, um fato cada");Check(of(ReadyFeed.WriteFailure)==null,tag+"sem falha de gravacao, nada e dito");
     var v=f.ReadyOf(null,DateTime.UtcNow,f.EvoItems(W));Check(v.Title=="Dados insuficientes"&&v.Checks.Any(c=>c.State==ReadyState.Missing),tag+"uma operacao nao prova nada: "+v.Title+" "+v.Text);
     // One wrong account: the wallet stops buying, and the page says it is blocked.
     f.books[W].Cash+=1;f.SaveBook();f.InBook(W,()=>f.SaveBook());Check(f.IntegrityHold(W)!=null,tag+"caixa alterado sem operacao e percebido");f.VaultCheck(DateTime.UtcNow);v=f.ReadyOf(null,DateTime.UtcNow,f.EvoItems(W));Check(v.Title=="Bloqueado","a prontidao bloqueia: "+v.Text);f.closing=true;
    }
    // Opened again, the block and the options are still there, and the opening is not a good one.
    var facts=new List<ReadyFact>();using(var f=QOpen(dir)){Still(f);Check(EngineLab.On(EngineLab.ExitQueues)==on&&EngineLab.On(EngineLab.Scanner)==on,tag+"as opcoes continuam");ReadyFeed.Listen("teste",facts.Add);f.HealthHeartbeat("Inicio");Wait(f.CrossCheck());Check(f.IntegrityHold(W)!=null&&facts.Single(x=>x.Key==ReadyFeed.Reopened).Good==0,tag+"reabertura com divergencia nao e boa");f.closing=true;}
   });
  }

  // The protection of the money with both options on: a wallet that cannot be proven buys nothing, whatever the scanner brings, and its position still leaves in the middle of a limit of the scanner.
  static void P11Blocked(FakeNet net){P11Round(net,()=>{
   string dir=NewFolder();EngineFile(dir,BothOptions);var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   using(var f=QOpen(dir)){
    Still(f);f.exitSwitch.Checked=true;f.Hold(W);f.Pass();f.Block(W,f.books[W],"divergencia de teste");f.strategyMode.SelectedItem=W;f.autoPaper.Checked=true;var ready=Ready522(1);ready.Address=ready.Permission.Address=Other;ready.Pair=ready.ChartPair=PoolB;f.TrackQuotes(new[]{ready});f.Merge(ready);
    string stop=null;f.InBook(W,()=>{stop=f.RiskStop();f.RunEntries(W);});Check(stop!=null&&stop.StartsWith("Integridade financeira",StringComparison.Ordinal)&&f.watches.Count+f.queues.Count==0,"bloqueada: nenhuma observacao nem ordem: "+stop);
    Limited429(net,"300",()=>{NoAnswer(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.Lookup(CA)));});pool.Price=.5;pool.Sells++;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss"),"a saida continua, durante o limite do scanner");
    Check(BookIssue(f.books[W],300)==null&&f.IntegrityHold(W)!=null,"a conta fecha, e so a pessoa libera");f.closing=true;
   }
   using(var f=Open(dir)){Check(f.IntegrityHold(W)!=null&&f.books[W].Positions.Count==0&&f.books[W].History.Count==2,"o bloqueio e a venda continuam depois de reabrir");Check(f.Release(W,"teste")==null&&f.IntegrityHold(W)==null,"liberada");f.closing=true;}
  });}

  // Everything at once: the scanner is limited, the price falls, and the disk refuses the wallet while the exit sells. The program closes and opens again.
  static void P11DiskAndLimit(FakeNet net){
   foreach(string refuse in new[]{"arquivo","tudo"})P11Round(net,()=>{
    string dir=NewFolder(),after;EngineFile(dir,BothOptions);var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
    using(var f=QOpen(dir)){
     Still(f);f.exitSwitch.Checked=true;f.autoPaper.Checked=false;f.Hold(W);f.Pass();Limited429(net,"300",()=>{Fails(f.Scan);});LedgerFile.Broken=(s,p)=>refuse=="arquivo"?s=="arquivo"?new IOException("Espaco insuficiente no disco"):null:s=="emergencia"?null:new IOException("Espaco insuficiente no disco");
     pool.Price=.5;pool.Sells++;f.Pass();Check(f.books[W].History.Count==2&&f.storageFault,refuse+": vendeu, e a gravacao falhou");after=Accounts(f.books[W]);f.Pass();Check(Accounts(f.books[W])==after,refuse+": nenhuma segunda venda enquanto o disco recusa");int asked=0;f.FinalSave(x=>{asked++;return false;});Check(asked==0,refuse+": nada existe so na memoria");f.closing=true;
    }
    LedgerFile.Broken=null;using(var f=Open(dir)){Check(!f.storageFault&&Accounts(f.books[W])==after&&f.IntegrityHold(W)==null&&Verdict(f).Proven,refuse+": a venda esta la, uma vez so, e comprovada");Check(EngineLab.On(EngineLab.ExitQueues)&&EngineLab.On(EngineLab.Scanner),refuse+": as opcoes continuam");var c=CostCheck.All(f.books).Single();Check(c.Ok,refuse+": a conta dos custos fecha: "+c.Why);f.closing=true;}
   });
  }

  // The corrected scanner inside the lanes. In one minute it never takes the place of the exits, and a refusal of the lane is a request without an answer: the token stays, without a valid quote.
  static void P11ScannerAndExits(FakeNet net){P11Round(net,()=>{
   string dir=NewFolder();EngineFile(dir,BothOptions);var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   using(var f=QOpen(dir)){
    Still(f);f.exitSwitch.Checked=true;f.autoPaper.Checked=false;f.researchOnly.Checked=false;PublicApi.ResetLimits();PublicApi.ResetDiscovery();PublicApi.Plan=new ScanPlan();f.Hold(W);f.Pass();int before=DexHits(net);var lanes=DexLanes();
    int cycles=0;while(lanes.Refused[(int)LaneUse.Scanner]==0&&cycles<60){Fails(f.Scan);cycles++;}Check(cycles>4&&lanes.Refused[(int)LaneUse.Scanner]>0,"o scanner chega ao fim da parte dele: "+cycles+" ciclos");var now=DateTime.UtcNow;
    int scanner=lanes.InMinute(LaneUse.Scanner,now),all=Enum.GetValues(typeof(LaneUse)).Cast<LaneUse>().Sum(u=>lanes.InMinute(u,now));Check(all<=PublicApi.DexPerMinute&&scanner<=PublicApi.DexPerMinute-lanes.Reserve(LaneUse.Exit)-PublicApi.DexOrders+lanes.InMinute(LaneUse.Exit,now),"a soma cabe no minuto: "+all+", scanner "+scanner);
    int sent=DexHits(net);Fails(f.Scan);Check(PublicApi.Plan.Cycles==cycles+1,"o ciclo corre mesmo sem vaga");Check(DexHits(net)-sent<=2,"sem vaga nada e enviado ao servidor das cotacoes, so as duas listas: "+(DexHits(net)-sent));Check(f.books[W].Positions.Count==1&&f.tokens.ContainsKey(CA),"a posicao continua acompanhada");
    pool.Price=.5;pool.Sells++;f.Pass();Check(Sold(f),"com o scanner no limite dele, a saida pergunta e vende");Check(!lanes.Quiet(DateTime.UtcNow)&&lanes.Limits.Sum()==0,"nenhum 429 foi provocado");string log=QLog("motor_experimental");Check(log.Contains(EngineLab.ExitQueues),"a consulta recusada ao scanner ficou registrada");f.closing=true;
   }
  });}

  // Four combinations, four cohorts. Going back to a combination goes back to its cohort, and time or samples never pass from one to another.
  static void P11Cohorts(){
   string dir=NewFolder();var names=new Dictionary<string,string>();var combos=new[]{new string[0],new[]{EngineLab.ExitQueues},new[]{EngineLab.Scanner},BothOptions,new string[0],BothOptions};
   try{foreach(var on in combos){EngineLab.Use(null);EngineFile(dir,on);using(var f=Open(dir)){Still(f);f.HealthHeartbeat("Inicio");string key=string.Join(",",on),id=f.lastRun.Run.Cohort,was;if(names.TryGetValue(key,out was))Check(id==was,"de volta a mesma combinacao, a mesma coorte: "+key);else{Check(!names.ContainsValue(id),"coorte propria: "+key);names[key]=id;if(names.Count>1)Check(f.updateVerdict.Change==Change.NewCohort,"a validacao recomeca: "+f.updateVerdict.Change);}f.SaveAll();f.closing=true;}}
    Check(names.Count==4,"quatro coortes");}finally{P11Clean();}
  }

  // An installation with 5 GB of records, wallets of the earlier build and studies chosen by the person. Neither the journal nor the options change that.
  static void P11Limit(FakeNet net){
   long quota=DiagnosticsLog.Quota;try{P11Round(net,()=>{
    string dir=NewFolder(),was;File.WriteAllText(Path.Combine(dir,"interface-v1.json"),"{\"LogsGb\":5,\"Studies\":{\"coleta\":true}}");using(var f=Open(dir)){Still(f);f.HealthHeartbeat("Inicio");P0Session(f,40);f.SaveAll();was=State(f);f.closing=true;}
    foreach(var x in Directory.GetFiles(dir,"*.diario"))File.Delete(x);P11Clean();DiagnosticsLog.Quota=quota; // what the earlier build leaves
    for(int turn=0;turn<3;turn++)using(var f=Open(dir)){Still(f);f.HealthHeartbeat("Inicio");string tag="abertura "+turn+": ";Check(f.Prefs.LogsGb==5&&DiagnosticsLog.Quota==5L*DiagnosticsLog.Limit&&Studies.On(Studies.Collection),tag+"5 GB e estudo escolhido");Check(State(f)==was&&f.IntegrityHold(W)==null&&Verdict(f).Proven,tag+"carteiras iguais e comprovadas");Check(f.amount.Value==5,tag+"entrada de US$ 5");Check(EngineLab.Any==(turn==2),tag+"opcoes do motor");if(turn==1)foreach(var k in BothOptions)Check(f.SetEngine(k,true)==null,"ligar "+k);f.closing=true;}
   });}finally{DiagnosticsLog.Quota=quota;}
  }

  // With everything on there are more reports. They are listed, readable and speak of the option that is on, and the readiness page fits.
  static void P11Tabs(){
   try{foreach(var s in new[]{new{W=1366,H=768,D=1.0},new{W=1920,H=1080,D=1.5}})using(var f=Window(s.W,s.H,s.D,20)){
    EngineLab.Use(BothOptions);Studies.Use(AllStudies(true,true));f.Show();Application.DoEvents();var reports=f.ChainReports();foreach(var title in new[]{"Saídas","Scanner corrigido","Conta das operações encerradas"})Check(reports.Count(r=>r.Title==title&&r.Text.Length>80&&!r.Text.Contains("NaN"))==1,"relatorio "+title+": "+string.Join(", ",reports.Select(r=>r.Title)));
    f.Go("Diagnósticos",7);f.RenderReady();Application.DoEvents();Fits(f,"prontidao "+s.W);f.Go("Agente",2);Application.DoEvents();Fits(f,"opcoes do motor "+s.W);f.closing=true;
   }}finally{Theme.Scale=1;P11Clean();}
  }
 }
}
