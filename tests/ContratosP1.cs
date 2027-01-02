using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;

namespace BNBIntelligence {
 // Public sources that never touch the network, for the tests of every front of round P1. Reply receives the question and gives the text. Null text = no answer.
 public sealed class FakeWeb:ISpareWeb {
  public Func<WebAsk,string> Reply=a=>null;public string Off;public AskIssue Fail=AskIssue.None;public int FailTimes=int.MaxValue;public DateTime? At;public double LatencyMs=80;public readonly List<WebAsk> Asked=new List<WebAsk>();
  public string Refusal(WebAsk a){return Off;}
  public WebAnswer Ask(WebAsk a){var now=At??DateTime.UtcNow;var r=new WebAnswer{AskedAt=now,ReceivedAt=now.AddMilliseconds(LatencyMs),LatencyMs=LatencyMs};if(Off!=null){r.Issue=AskIssue.Off;r.Why=Off;return r;}lock(Asked)Asked.Add(a);if(Fail!=AskIssue.None&&FailTimes-->0){r.Issue=Fail;r.Why="falha simulada";return r;}r.Text=Reply(a);if(r.Text==null){r.Issue=AskIssue.Transient;r.Why="sem resposta simulada";}else r.Status=200;return r;}
 }
 public partial class MainForm {
  static partial void QuoteTests(Dictionary<string,Action> to,FakeNet net);static partial void ScoutTests(Dictionary<string,Action> to,FakeNet net);static partial void CaseTests(Dictionary<string,Action> to,FakeNet net);static partial void ExecTests(Dictionary<string,Action> to,FakeNet net);static partial void NetTests(Dictionary<string,Action> to,FakeNet net);static partial void ForensicTests(Dictionary<string,Action> to,FakeNet net);static partial void ModelTests(Dictionary<string,Action> to,FakeNet net);
  static Dictionary<string,Action> TestsP1(FakeNet net){
   var all=new Dictionary<string,Action>{{"p1 redes identidade",MultiIdentity},{"p1 contrato mercado",P1Market},{"p1 contrato registros",()=>P1Taps(net)},{"p1 contrato acesso web",()=>P1Web(net)},{"p1 contrato opcoes",P1Switches}};
   QuoteTests(all,net);ScoutTests(all,net);CaseTests(all,net);ExecTests(all,net);NetTests(all,net);ForensicTests(all,net);ModelTests(all,net);foreach(var x in JointP1(net))all[x.Key]=x.Value;return all;
  }
  static void P1Clean(){P0Clean();MarketFeed.Reset();LogTaps.Reset();TradeFeed.Reset();NetDesks.Reset();SpareWeb.Now=new SpareWeb();}

  static void P1Market(){
   MarketFeed.Reset();var now=DateTime.UtcNow;Func<MarketPoint> good=()=>new MarketPoint{Asset=new AssetKey(SolToken,SolPair,"raydium",Chains.Solana),Source="teste",PriceUsd=1,KnownAt=now};
   try{
    Check(MarketPoint.Flaw(good())==null,"ponto completo");
    foreach(var change in new Action<MarketPoint>[]{p=>p.Asset=null,p=>p.Source=null,p=>p.KnownAt=DateTime.MinValue,p=>p.KnownAt=new DateTime(2026,1,1),p=>p.SourceAt=new DateTime(2026,1,1),p=>p.PriceUsd=0,p=>p.PriceUsd=-1,p=>p.PriceUsd=double.NaN,p=>p.LiquidityUsd=double.PositiveInfinity,p=>p.PriceUsd=null,p=>p.BaseDecimals=99}){var p=good();change(p);Check(Throws(()=>MarketFeed.Publish(p)),"ponto malformado recusado: "+MarketPoint.Flaw(p));}
    var gap=good();gap.PriceUsd=null;gap.Why="sem resposta";int heard=0,broken=0;MarketFeed.Listen("bom",p=>heard++);MarketFeed.Listen("ruim",p=>{broken++;throw new Exception("defeito");});for(int i=0;i<5;i++)MarketFeed.Publish(gap);
    Check(heard==5&&broken==Moments.MaxFaults&&MarketFeed.Listeners.Single(x=>x.Study=="ruim").Out,"quem falha sai, e quem ouve continua");
    Check(MarketFeed.CostOf(Chains.Ethereum)==null,"custo nunca lido e desconhecido, e nao zero");Check(Throws(()=>MarketFeed.Cost(new NetworkCost{Chain=Chains.Ethereum,KnownAt=now})),"custo sem valor exige motivo");MarketFeed.Cost(new NetworkCost{Chain=Chains.Ethereum,KnownAt=now,SwapUsd=2,Source="teste"});Check(MarketFeed.CostOf(Chains.Ethereum).SwapUsd==2&&MarketFeed.CostOf(Chains.Solana)==null,"custo por rede");
   }finally{MarketFeed.Reset();}
  }
  static void P1Taps(FakeNet net){
   LogTaps.Reset();try{
    using(var f=Open(P0Folder())){
     int quotes=0,deep=0,bad=0;string[] header=null;LogTaps.Listen("a","quotes",v=>{quotes++;header=v.Select(Convert.ToString).ToArray();});LogTaps.Listen("b","quotes",v=>{bad++;throw new Exception("defeito");});LogTaps.Listen("c","falhas",v=>deep++);
     f.book=f.books[W];var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;for(int i=0;i<5;i++)f.TrackQuotes(new[]{t},"Monitor");
     Check(quotes==5&&header[0]=="Monitor"&&header[1]==CA,"cotacoes ouvidas pelos registros");Check(bad==Moments.MaxFaults&&deep==0,"defeito isolado, e o que um ouvinte escreve nao volta aos ouvintes");
     double cash=f.book.Cash;Check(f.BuyCore(t,5,"teste",null,"Momentum")&&f.book.Cash==cash-5,"a compra nao depende dos ouvintes");LogTaps.Silence("a");f.TrackQuotes(new[]{t},"Monitor");Check(quotes==5,"quem saiu nao ouve mais");
    }
   }finally{LogTaps.Reset();}
  }
  static void P1Web(FakeNet net){
   double t=0;bool on=true;string dex="https://api.dexscreener.com/tokens/v1/solana/"+SolToken,gecko="https://api.geckoterminal.com/api/v2/networks/eth/pools/"+CA;
   Func<SpareWeb> open=()=>new SpareWeb(()=>t,s=>on);Func<string,string,WebAsk> ask=(chain,url)=>new WebAsk{Study=StudiesP1.Solana,Chain=chain,Url=url,Priority=StudyPriority.Emergency};
   try{
    PublicApi.ResetLimits();PublicApi.ResetGecko();var w=open();on=false;Check(w.Ask(ask(Chains.Solana,dex)).Issue==AskIssue.Off&&net.Count("dexscreener")==net.Count("dexscreener"),"desligado nao pergunta");on=true;
    int before=net.Count("dexscreener");Check(w.Ask(ask(Chains.Solana,"https://exemplo.invalid/x")).Issue==AskIssue.BadRequest&&w.Ask(ask(Chains.Solana,dex.Replace("https","http"))).Issue==AskIssue.BadRequest&&w.Ask(ask("rede-nova",dex)).Issue==AskIssue.BadRequest,"so fontes registradas, com https e rede conhecida");
    Check(net.Count("dexscreener")==before,"o que foi recusado nao saiu do computador");
    // Each network has its own part: 60 - 24, divided by three.
    int sent=0;while(w.Refusal(ask(Chains.Solana,dex))==null&&sent<100){w.Ask(ask(Chains.Solana,dex));sent++;}Check(sent==12,"parte de uma rede: "+sent);Check(w.Refusal(ask(Chains.Ethereum,dex))==null,"a rede que gastou tudo nao para a outra");t+=61;Check(w.Refusal(ask(Chains.Solana,dex))==null,"a cota volta depois de um minuto");
    // What the engine asks reduces the part of the studies.
    for(int i=0;i<45;i++)w.Heard(new object[]{"api.dexscreener.com","","","",0,0,false,false,"util"});for(int i=0;i<50;i++)w.Heard(new object[]{"api.dexscreener.com","","","",0,0,false,false,"cache"});Check(w.EngineUse("api.dexscreener.com")==45,"cache nao gasta a cota");sent=0;while(w.Refusal(ask(Chains.Solana,dex))==null&&sent<100){w.Ask(ask(Chains.Solana,dex));sent++;}Check(sent==5,"sobra depois do agente: "+sent);
    for(int i=0;i<20;i++)w.Heard(new object[]{"api.dexscreener.com","","","",0,0,false,false,"util"});Check(w.Refusal(ask(Chains.Ethereum,dex))!=null,"sem sobra, ninguem pergunta");
    // The limit stops the source for everyone. The pauses of the engine do not learn from it.
    w=open();lock(net.Limited)net.Limited.Add("dexscreener");net.RetryAfter="300";var r=w.Ask(ask(Chains.Solana,dex));Check(r.Issue==AskIssue.Limited&&r.Status==429&&w.Refusal(ask(Chains.Ethereum,dex))!=null&&w.Refusal(ask(Chains.Ethereum,gecko))==null,"429 para a fonte inteira, e so ela");Check(!PublicApi.DexPaused(DateTime.UtcNow),"a pausa do agente nao muda");t+=299;Check(w.Refusal(ask(Chains.Solana,dex))!=null,"respeita Retry-After");t+=2;Check(w.Refusal(ask(Chains.Solana,dex))==null,"volta depois dele");lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;
    // Failures stop one network only.
    w=open();lock(net.Broken)net.Broken.Add("dexscreener");for(int i=0;i<3;i++)Check(w.Ask(ask(Chains.Solana,dex)).Issue==AskIssue.Transient,"503 e passageiro");Check(w.Refusal(ask(Chains.Solana,dex))!=null&&w.Refusal(ask(Chains.Ethereum,dex))==null,"a falha de uma rede nao para a outra");lock(net.Broken)net.Broken.Clear();t+=61;Check(w.Ask(ask(Chains.Solana,dex)).Ok,"volta quando a fonte volta");
    Check(SpareWeb.Json("<html>")==null&&SpareWeb.Json("[1]")!=null,"pagina de erro nao e lista vazia");Check(!SpareWeb.Endpoint(new Uri(dex)).Contains(SolToken)&&!SpareWeb.Endpoint(new Uri(gecko)).Contains(CA),"o registro nao cria uma linha para cada endereco");
    foreach(var x in SpareWeb.Sources)Check(!HealthNames().Any(h=>("estudo P1 "+x.Name).IndexOf(h,StringComparison.OrdinalIgnoreCase)>=0),"o estudo nao aparece na saude das fontes do agente: "+x.Name);
    PublicApi.ResetLimits();
   }finally{lock(net.Limited)net.Limited.Clear();lock(net.Broken)net.Broken.Clear();net.RetryAfter=null;P1Clean();}
  }
  static IEnumerable<string> HealthNames(){return Hosts.SelectMany(h=>h[2].Split('|'));}
  static void P1Switches(){
   Studies.Use(null);Check(StudiesP1.All.All(s=>!s.Default&&!Studies.On(s.Key)),"toda a rodada vem desligada");Check(StudiesP1.All.Select(s=>s.Key).Distinct().Count()==StudiesP1.All.Length&&Studies.All.Select(s=>s.Key).Distinct().Count()==Studies.All.Length,"sem opcao repetida");
   using(var f=Open(P0Folder())){Check(f.roundPages.All(p=>p.Content!=null&&!string.IsNullOrEmpty(p.Title)),"telas dos experimentos");f.Go("Laboratório",12);f.RenderResearch();f.ChainStudiesTick(DateTime.UtcNow);f.ChainReports();string stage=NewFolder();f.ExportChainStudies(stage);f.CloseChainStudies();Directory.Delete(stage,true);}
  }
 }
}
