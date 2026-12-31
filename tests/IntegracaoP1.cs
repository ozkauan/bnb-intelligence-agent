using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Sources that answer, are late, contradict themselves, send pages of error and stop, always in the same order. The studies of round P1 must survive them, and the engine must not notice.
 public sealed class HostileWeb:ISpareWeb {
  readonly Random r;readonly List<Func<WebAsk,string>> good=new List<Func<WebAsk,string>>();readonly object gate=new object();public int Requests,Faults;public string DownChain; // DownChain = the network whose sources never answer
  public readonly Dictionary<string,int> ByChain=new Dictionary<string,int>();
  public HostileWeb(int seed=1){r=new Random(seed);MainForm.WebSamples(good);}
  public string Refusal(WebAsk a){return Studies.On(a.Study)?null:"estudo desligado";}
  public WebAnswer Ask(WebAsk a){
   int k;double noise;lock(gate){Requests++;int n;ByChain.TryGetValue(a.Chain??"",out n);ByChain[a.Chain??""]=n+1;k=r.Next(12);noise=r.NextDouble();}
   if(!Studies.On(a.Study))return new WebAnswer{Issue=AskIssue.Off,Why="estudo desligado"};var now=DateTime.UtcNow;var x=new WebAnswer{AskedAt=now,ReceivedAt=now,LatencyMs=5+noise*50,Status=200};
   if(a.Chain==DownChain){x.Status=0;x.Issue=AskIssue.Transient;x.Why="tempo esgotado";return x;}
   if(k==0){Faults++;throw new IOException("defeito simulado");}
   if(k==1){x.Status=429;x.Issue=AskIssue.Limited;x.Why="HTTP 429";return x;}if(k==2){x.Status=0;x.Issue=AskIssue.Transient;x.Why="tempo esgotado";return x;}if(k==3){x.Status=503;x.Issue=AskIssue.Transient;x.Why="HTTP 503";return x;}
   if(k==4){x.Text="<html>manutencao</html>";return x;}if(k==5){x.Text="{}";return x;}if(k==6){x.Text="[]";return x;}
   string text=null;foreach(var g in good){text=g(a);if(text!=null)break;}if(text==null){x.Status=404;x.Issue=AskIssue.BadRequest;x.Why="HTTP 404";return x;}
   if(k==7)text=text.Substring(0,text.Length/2);if(k==8)x.CacheAge=3600;if(k==9)x.ServerAt=now.AddHours(-3);x.Text=text;return x;
  }
 }
 public partial class MainForm {
  // A good answer of the sources of each front, for the hostile sources above. Null = this address is not mine. Written by the front in its own tests.
  static partial void QuoteWeb(List<Func<WebAsk,string>> to);static partial void ScoutWeb(List<Func<WebAsk,string>> to);static partial void NetWeb(List<Func<WebAsk,string>> to);static partial void TriWeb(List<Func<WebAsk,string>> to);static partial void SafeWeb(List<Func<WebAsk,string>> to);static partial void DeskWeb(List<Func<WebAsk,string>> to);
  internal static void WebSamples(List<Func<WebAsk,string>> to){QuoteWeb(to);ScoutWeb(to);NetWeb(to);TriWeb(to);SafeWeb(to);DeskWeb(to);}
  static Dictionary<string,Action> JointP1(FakeNet net){return new Dictionary<string,Action>{{"p1 conjunto motor igual",()=>P1SameEngine(net)},{"p1 conjunto disco e reinicio",()=>P1Disk(net)},{"p1 conjunto relogio",()=>P1Clock(net)},{"p1 conjunto uma rede fora",()=>P1OneDown(net)},{"p1 conjunto operacao",()=>P1OneOperation(net)},{"p1 conjunto limite de 5 GB",()=>P1Limit(net)},{"p1 conjunto abas",P1Tabs}};}

  static MainForm OpenRound(string dir,bool on,HostileWeb web){SpareWeb.Now=web;return OpenStudies(dir,on,new HostileChain(),true);}
  static string P1Out(){return string.Join(", ",Moments.Listeners.Where(x=>x.Out).Select(x=>x.Study).Concat(LogTaps.Listeners.Concat(MarketFeed.Listeners).Where(x=>x.Out).Select(x=>x.Study)));}
  static void P1Steps(MainForm f,double seconds){var until=DateTime.UtcNow.AddSeconds(seconds);while(DateTime.UtcNow<until){f.ChainStudiesTick(DateTime.UtcNow);Thread.Sleep(20);Application.DoEvents();}}

  static void P1SameEngine(FakeNet net){
   string off=null;foreach(bool on in new[]{false,true})try{
    string dir=NewFolder();var web=new HostileWeb();
    using(var f=OpenRound(dir,on,web)){
     int hits;lock(net.Hits)hits=net.Hits.Values.Sum();string got=P0Session(f,150);P1Steps(f,on?3:.3);lock(net.Hits)Check(net.Hits.Values.Sum()==hits,"nenhum pedido novo as fontes do motor");
     if(!on){off=got;Check(got.Split('|')[2].Split(';').Length>5,"a sessao tem operacoes");Check(web.Requests==0,"desligada, a rodada nao consulta nada");}
     else{
      Check(got==off,"com toda a rodada ligada e fontes que mentem e caem, a carteira e a mesma");Check(P0Book(f)==got,"os passos dos estudos nao mexem na carteira");Check(P1Out()=="","nenhum estudo parou: "+P1Out());
      foreach(var report in f.ChainReports())Check(!string.IsNullOrEmpty(report.Title)&&!string.IsNullOrEmpty(report.Text),"relatorio "+report.Front);
      string stage=NewFolder();f.ExportChainStudies(stage);foreach(var file in Directory.GetFiles(stage,"*",SearchOption.AllDirectories).Where(x=>!x.EndsWith(".gz",StringComparison.Ordinal)&&!x.EndsWith(".zip",StringComparison.Ordinal)))Check(File.ReadAllText(file).IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0,"a exportacao nao leva o caminho do computador: "+Path.GetFileName(file));Directory.Delete(stage,true);
      Console.WriteLine("  consultas simuladas: "+web.Requests+" ("+string.Join(", ",web.ByChain.Select(x=>x.Key+" "+x.Value))+"), telas: "+string.Join(", ",f.roundPages.Select(p=>p.Title)));
     }f.closing=true;
    }
   }finally{P1Clean();}
  }
  // The folders of the studies cannot be used, then have files cut in the middle. The wallet is saved and comes back the same.
  static void P1Disk(FakeNet net){
   string dir=NewFolder(),root=Path.Combine(dir,"estudos-cadeia"),was=null;
   try{
    for(int turn=0;turn<4;turn++){
     if(turn==2)foreach(var file in Directory.GetFiles(root,"*",SearchOption.AllDirectories)){var b=File.ReadAllBytes(file);File.WriteAllBytes(file,b.Take(b.Length/2).ToArray());} // the power went out in the middle of a record
     using(var f=OpenRoundOnly(dir,new HostileWeb(turn+1))){
      if(turn>0)Check(P0Book(f)==was,"volta "+turn+": a carteira e a mesma");Check(!f.storageFault,"volta "+turn+": armazenamento do motor em ordem");
      // On turn 1 the disk refuses every record of the logs for a while. On turn 3 the folders of the studies are gone while they work.
      if(turn==1)DiagnosticsLog.Broken=x=>true;if(turn==3)try{Directory.Delete(root,true);File.WriteAllText(root,"nao e uma pasta");}catch(IOException){}catch(UnauthorizedAccessException){}
      try{was=P0Session(f,30);P1Steps(f,.5);}finally{DiagnosticsLog.Broken=null;}
      f.ChainReports();f.SaveBook();Check(!f.storageFault,"volta "+turn+": o motor gravou");was=P0Book(f);f.closing=true;
     }P1Clean();
    }
   }finally{DiagnosticsLog.Broken=null;P1Clean();}
  }
  // Without waiting for the data of the P0, which cannot be ready when its own files were cut.
  static MainForm OpenRoundOnly(string dir,HostileWeb web){File.WriteAllText(Path.Combine(dir,"interface-v1.json"),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new UiPrefs{Studies=AllStudies(true,true)}));SpareWeb.Now=web;var f=Open(dir);SpareChain.Now=new HostileChain();f.HealthHeartbeat("Inicio");return f;}
  // The clock of Windows jumps two hours ahead and then six hours back, as the studies see it.
  static void P1Clock(FakeNet net){
   try{
    string dir=NewFolder();using(var f=OpenRound(dir,true,new HostileWeb(3))){
     string got=P0Session(f,40);foreach(double jump in new[]{0,2.0,-6,0}){for(int i=0;i<30;i++){f.ChainStudiesTick(DateTime.UtcNow.AddHours(jump).AddSeconds(i));if(i%10==0){Thread.Sleep(20);Application.DoEvents();}}}
     Check(P0Book(f)==got,"o salto do relogio nos estudos nao mexe na carteira");Check(P1Out()=="","nenhum estudo parou com o relogio errado: "+P1Out());f.ChainReports();f.closing=true;
    }
   }finally{P1Clean();}
  }
  // The sources of one network never answer. The other two go on, the engine is the same, and nobody stops.
  static void P1OneDown(FakeNet net){
   string same=null;foreach(string down in new[]{null,Chains.Bsc,Chains.Solana,Chains.Ethereum})try{
    string dir=NewFolder();var web=new HostileWeb(7){DownChain=down};using(var f=OpenRound(dir,true,web)){
     // A pool that only the chain showed, so the candidate of the scanner also asks.
     var now=DateTime.UtcNow;f.ChainStudiesTick(now);if(f.scout!=null)f.scout.OnChain(new NewPool{CA="0xd"+new string('7',39),Pair="0xe"+new string('7',39),Quote=FakeNet.Wbnb,Block=1},now.AddSeconds(-30),now);
     string got=P0Session(f,60);P1Steps(f,2.5);Check(P0Book(f)==got&&(same==null||got==same),"carteira igual sem a rede "+(down??"(nenhuma)"));same=got;Check(P1Out()=="","nenhum estudo parou sem "+down+": "+P1Out());
     foreach(string c in new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum})Check(web.ByChain.ContainsKey(c)&&web.ByChain[c]>0,"a rede "+c+" segue sendo perguntada sem "+down);Check(f.scout.All.Any(c=>FoundCase.Is(c.Asked)),"o candidato perguntou pelo pool novo");
     f.ChainReports();f.closing=true;
    }
   }finally{P1Clean();}
  }
  // The window of one operation reads what fronts A and D really write, and not rows made for its own tests.
  static void P1OneOperation(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   try{
    string dir=NewFolder();SpareWeb.Now=new HostileWeb(5);DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));
    using(var f=OpenStudies(dir,true,new HostileChain(),true)){
     f.HealthHeartbeat("Inicio");f.ChainStudiesTick(DateTime.UtcNow);P1Steps(f,.3);var p=f.Hold(W);string id=p.PositionId;for(int i=0;i<3;i++){pool.Price=1+i*.02;pool.Buys++;f.Pass();f.ChainStudiesTick(DateTime.UtcNow);Thread.Sleep(20);}
     // The clock of the studies walks 40 seconds without a quote, and then the price returns.
     f.ChainStudiesTick(DateTime.UtcNow.AddSeconds(20));f.ChainStudiesTick(DateTime.UtcNow.AddSeconds(40));DiagnosticsLog.Api("estudo P1 Gecko solana","/x","","HTTP 503",5,0,true);
     pool.Price=1.03;pool.Buys++;f.Pass();f.ChainStudiesTick(DateTime.UtcNow.AddSeconds(41));pool.Price=.5;pool.Buys++;f.Pass();Check(f.books[W].Positions.Count==0,"vendeu");
     f.ChainStudiesTick(DateTime.UtcNow.AddSeconds(42));f.ChainStudiesTick(DateTime.UtcNow.AddSeconds(90));DiagnosticsLog.Flush();string book=P0Book(f);
     var c=f.ReadCase(f.CaseOf(W,Ledger.Build(f.books[W]).Single()));Check(c.Id==id&&c.Logs,"operacao lida");
     var gap=c.Events.Where(e=>e.Title=="Sem preço confiável").ToArray();Check(gap.Length>0&&c.Caused&&gap[0].Text.Contains("causa: "),"periodo sem preco, escrito pela frente A: "+string.Join(" / ",c.Events.Select(e=>e.Title)));
     Check(c.Simulated.Count==1&&c.Simulated[0].Nature==Basis.Estimate&&!c.Simulated[0].Text.Contains("Não confere"),"custos escritos pela frente D: "+string.Join(" / ",c.Simulated.Select(e=>e.Title+": "+e.Text)));
     Check(!c.Events.Any(e=>e.Text!=null&&e.Text.Contains("estudo P1")),"a falha de uma fonte dos estudos nao entra na historia da operacao");
     var o=ExecBook.Of(id);Check(o!=null&&Math.Abs(o.Result.Engine-CaseAnalysis.Reconcile(c).Net.Value)<.005,"o calculo refeito e o caixa dao o mesmo resultado");
     Check(!CaseAnalysis.Causes(c).Any(x=>x==null)&&P0Book(f)==book,"investigar nao mexe na carteira");f.closing=true;
    }
   }finally{P1Clean();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(NewFolder(),"registros"));}
  }
  // Settings of an installation with 5 GB of detailed records. The round neither changes the limit nor loses it when an option is turned on.
  static void P1Limit(FakeNet net){
   long was=DiagnosticsLog.Quota;try{
    string dir=NewFolder(),file=Path.Combine(dir,"interface-v1.json");File.WriteAllText(file,"{\"LogsGb\":5,\"Studies\":{\"coleta\":true}}");
    using(var f=Open(dir)){f.HealthHeartbeat("Inicio");Check(f.Prefs.LogsGb==5&&DiagnosticsLog.Quota==5L*DiagnosticsLog.Limit,"5 GB lidos do arquivo antigo");Check(StudiesP1.All.All(s=>!Studies.On(s.Key)),"as opcoes novas nascem desligadas");f.Prefs.Studies[StudiesP1.Prices]=true;Studies.Use(f.Prefs.Studies);f.SavePrefs();f.SavePrefsNow();P0Session(f,20);f.closing=true;}
    P1Clean();DiagnosticsLog.Quota=was;using(var f=Open(dir)){f.HealthHeartbeat("Inicio");Check(f.Prefs.LogsGb==5&&DiagnosticsLog.Quota==5L*DiagnosticsLog.Limit&&Studies.On(StudiesP1.Prices)&&Studies.On(Studies.Collection),"5 GB e as opcoes continuam depois de reabrir");f.closing=true;}
   }finally{DiagnosticsLog.Quota=was;P1Clean();}
  }
  // Every tab of the laboratory can be reached in the smallest screen, and in one line where there is room.
  static void P1Tabs(){
   try{foreach(var s in new[]{new{W=1366,H=768,D=1.0},new{W=1920,H=1080,D=1.5},new{W=1920,H=1080,D=1.0}})using(var f=Window(s.W,s.H,s.D,20)){
    f.Show();Application.DoEvents();f.Go("Laboratório",12);foreach(var bar in new[]{f.labPages.Tabs,f.roundSections.Tabs}){for(int i=0;i<4;i++){bar.Refresh();Application.DoEvents();}var boxes=bar.Areas.Select(a=>a.Box).ToArray();Check(boxes.Length==bar.Items.Count&&boxes.All(b=>b.Right<=bar.Width&&b.Bottom<=bar.Height),"abas ao alcance em "+s.W+" a "+s.D+": "+string.Join(" ",boxes.Select(b=>b.Right+"/"+b.Bottom))+" em "+bar.Width+"x"+bar.Height);}
    Check(s.D>1||s.W<1900||f.labPages.Tabs.Height==Theme.S(SectionTabs.Line),"uma linha so onde cabe");for(int i=0;i<f.roundPages.Count;i++){f.roundSections.Index=i;Application.DoEvents();Fits(f,"experimentos "+f.roundPages[i].Title+" "+s.W);}f.closing=true;
   }}finally{Theme.Scale=1;P1Clean();}
  }
 }
}
