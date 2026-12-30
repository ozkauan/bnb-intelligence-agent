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
  static partial void QuoteWeb(List<Func<WebAsk,string>> to);static partial void ScoutWeb(List<Func<WebAsk,string>> to);static partial void NetWeb(List<Func<WebAsk,string>> to);
  internal static void WebSamples(List<Func<WebAsk,string>> to){QuoteWeb(to);ScoutWeb(to);NetWeb(to);}
  static Dictionary<string,Action> JointP1(FakeNet net){return new Dictionary<string,Action>{{"p1 conjunto motor igual",()=>P1SameEngine(net)},{"p1 conjunto disco e reinicio",()=>P1Disk(net)},{"p1 conjunto relogio",()=>P1Clock(net)}};}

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
 }
}
