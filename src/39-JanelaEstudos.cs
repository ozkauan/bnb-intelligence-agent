using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public partial class MainForm{
  List<StudyPoint> studies=new List<StudyPoint>();bool studiesFault;string studyFile{get{return Path.Combine(folder,"signals7.json");}}
  Dictionary<string,double?> previousDepth=new Dictionary<string,double?>();
  HashSet<string> watchList=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  void LoadStudies(){
   try{var saved=Recover(studyFile,"Pesquisa Pro",text=>{var loaded=js.Deserialize<List<StudyPoint>>(text);if(loaded==null||loaded.Any(x=>x==null||!PublicApi.IsAddress(x.CA)||x.Wallets==null||x.Tags==null||x.Px<=0))throw new Exception("Estudos invalidos");return loaded;});if(saved!=null)studies=saved;
    if(File.Exists(Path.Combine(folder,"watch7.txt")))watchList=new HashSet<string>(File.ReadAllLines(Path.Combine(folder,"watch7.txt")).Where(PublicApi.IsAddress),StringComparer.OrdinalIgnoreCase);
   }catch{studiesFault=true;Log("Pesquisa Pro indisponível. Arquivos locais preservados.");}
  }
  void StoreStudies(){if(studiesFault)return;try{Atomic(studyFile,js.Serialize(studies));}catch{studiesFault=true;Log("Falha ao persistir pesquisa. Novas coletas suspensas.");}}
  static string[] Wallets(Token t){return t.RecentChain&&t.Links!=null?t.Links.Where(v=>v.Origin=="Pool").Select(v=>v.Wallet).Distinct().Take(20).ToArray():new string[0];}
  void StudyTick(){
   if(studiesFault||storageFault||!autoScan.Checked)return;
   var now=DateTime.UtcNow;var next=new Dictionary<string,double?>();bool change=false;
   var busyKeys=new HashSet<string>(studies.Where(p=>now-p.Time<TimeSpan.FromMinutes(32)).Select(p=>ObservationResearch.Key(p.CA,p.Pair,p.Dex)));
   int room=120-studies.Count(p=>!p.Done);
   foreach(var t in tokens.Values.Where(t=>Timely(t,45)&&ObservationResearch.MarketQuote(t)&&PoolIdentity.Executable(t)).OrderByDescending(t=>t.Opportunity)){
    string k=ObservationResearch.Key(t);next[k]=t.Liquidity;if(room<=0||busyKeys.Contains(k))continue;
    double? last;previousDepth.TryGetValue(k,out last);var wallets=Wallets(t);
    var signals=ResearchTests.Analyze(t,last,wallets.Any(w=>watchList.Contains(w)));
    if(signals.Names.Count==0&&wallets.Length==0)continue;
    var point=new StudyPoint{CA=t.Address,Pair=t.Pair,Dex=t.Dex,Source=t.Source,Symbol=t.Symbol,Creator=t.Creator,Time=now,Px=t.Price.Value,Liq=t.Liquidity,Age=t.Age,Top=t.RecentSecurity?t.EffectiveTop:null,MC=t.MC,Wallets=wallets,Tags=string.Join("|",signals.Names),Config=ReplayKey(),Profile=ChosenMode(),Size=(double)amount.Value,Fee=(double)fee.Value,Slip=(double)slip.Value,Gas=(double)gas.Value,Tax=t.EffectiveSellTax,Blocker=SecurityGate(t)??"Sem bloqueio de contrato",State="Pendente"};
    if(t.RecentSecurity&&t.EffectiveHoney==0&&t.CannotSell==0&&!t.Blocked&&t.EffectiveBuyTax>=0&&t.EffectiveBuyTax<100&&point.Tax>=0&&point.Tax<100&&point.Liq>0)point.Qty=NetBuy(t,point.Size)/point.Px;
    studies.Add(point);room--;change=true;
    DiagnosticsLog.Write("signal_study","ca,par,config,hipoteses,velas,alertas,carteiras,criador",point.CA,point.Pair,point.Config,point.Tags,t.CandleCount,string.Join(" | ",signals.Alerts),string.Join(" ",wallets),t.Creator);
   }
   previousDepth=next;if(change){if(studies.Count>3500)studies=studies.Skip(studies.Count-3500).ToList();StoreStudies();}
   if(tabs.SelectedTab==studio)RefreshStudio();
  }
  void FinishStudies(Dictionary<string,Token> exact){
   if(studiesFault)return;bool change=false;var now=DateTime.UtcNow;
   foreach(var x in studies.Where(x=>!x.Done)){Token t;exact.TryGetValue(ObservationResearch.Key(x.CA,x.Pair,x.Dex),out t);x.Observe(t,now);
    if(x.Done){change=true;DiagnosticsLog.Write("signal_outcomes","ca,par,inicio,config,hipoteses,bruto_pct,liquido_usd,stress_usd,qualidade",x.CA,x.Pair,x.Time,x.Config,x.Tags,x.Raw,x.Net,x.Stress,x.State);}}
   if(change)StoreStudies();
  }
  string StatsLine(IEnumerable<double> data){
   var a=data.ToArray();if(a.Length==0)return "ND";
   return a.Length+" obs.   "+P(100.0*a.Count(x=>x>0)/a.Length)+" positivas   média "+USD(a.Average())+"   PF "+PaperMath.Factor(a);
  }
  string StudyText(){
   var b=new StringBuilder();if(studiesFault)b.AppendLine("Falha de arquivo • coleta suspensa");
   var data=studies.Where(x=>x.Config==ReplayKey()&&x.Profile==ChosenMode()).OrderBy(x=>x.Time).ToArray();
   b.AppendLine("OBSERVAÇÕES DE 30 MIN   /   "+ChosenMode()+"   •   parâmetros atuais   •   "+data.Length+" registros");
   b.AppendLine("Resultados hipotéticos por sinal. Pode haver sobreposição. Taxas congeladas. Não somar como PnL.");
   b.AppendLine("Pendentes "+data.Count(x=>!x.Done)+"   •   concluídas sem líquido "+data.Count(x=>x.Done&&!x.Net.HasValue)+"   •   com líquido "+data.Count(x=>x.Net.HasValue));
   var valid=data.Where(x=>x.Net.HasValue).ToArray();
   foreach(var name in new[]{"Breakout","Reteste","Pullback","Carteiras observadas","Narrativa","Migração","Reversão","Segunda onda","Pico de volume","Liquidez crescente","Revival"}){
    var matches=data.Where(x=>x.Tags.Split('|').Contains(name)).ToArray();var a=matches.Where(x=>x.Net.HasValue).ToArray();
    b.AppendLine(name.PadRight(23)+StatsLine(a.Select(x=>x.Net.Value))+"    / "+matches.Length+" sinais");
   }
   b.AppendLine("\nSEGMENTOS   /   média líquida em USD por observação válida • inclui bloqueadas");
   foreach(var by in new Func<StudyPoint,string>[]{
     x=>"MC "+(!x.MC.HasValue?"ND":x.MC<50000?"<50k":x.MC<250000?"50–250k":"≥250k"),
     x=>"Pool "+(!x.Age.HasValue?"ND":x.Age<60?"<1h":x.Age<1440?"1–24h":"≥1d"),
     x=>"Hora UTC "+(x.Time.Hour/4*4)+"–"+(x.Time.Hour/4*4+4),
     x=>"Top EOA "+(!x.Top.HasValue?"ND":x.Top<25?"<25%":x.Top<45?"25–45%":"≥45%"),
     x=>x.Blocker??"ND"}){
     foreach(var g in valid.GroupBy(by).OrderByDescending(g=>g.Count()).Take(10))b.AppendLine(g.Key+"   •   "+StatsLine(g.Select(x=>x.Net.Value)));
   }
   b.AppendLine("\nPAPER   /   fechamentos V7 • por carteira • corte cronológico exploratório");
   foreach(var key in ActiveBookNames()){
    var wallet=books[key];var a=wallet.History.Where(v=>v.Engine==ObservationResearch.CurrentEngine&&v.OutcomePnl.HasValue).OrderBy(v=>v.Time).ToArray();
    int cut=a.Length*7/10;
    b.AppendLine("Conciliação da carteira "+(BookIssue(wallet,InitialCash(key))??"OK")+"  •  "+key+"   "+a.Length+" / 300 • dias com fechamento "+a.Select(v=>v.Time.Date).Distinct().Count()+" / 30 • drawdown da série salva (inclui legado) "+(wallet.Equity.Count<2?"ND":P(PaperMath.Drawdown(wallet.Equity.Select(q=>q.Value)))));
    b.AppendLine("Inicial 70%   "+StatsLine(a.Take(cut).Select(v=>v.OutcomePnl.Value))+"\nFinal 30%     "+StatsLine(a.Skip(cut).Select(v=>v.OutcomePnl.Value)));
    var profitable=a.Where(x=>x.OutcomePnl>0&&x.MinutesHeld.HasValue).ToArray();
    if(profitable.Length>0)b.AppendLine("Tempo médio até fechar com lucro (min) "+profitable.Average(x=>x.MinutesHeld.Value).ToString("F1"));
    foreach(var strat in a.Where(x=>!string.IsNullOrEmpty(x.Strategy)).GroupBy(x=>x.Strategy)){
     var batch=strat.OrderBy(x=>x.Time).ToArray();int n=batch.Length*7/10;var post=batch.Skip(n).ToArray();
     if(n<30||post.Length<15||batch.Select(x=>x.Address).Distinct().Count()<30){b.AppendLine(strat.Key+" • amostra insuficiente para comparação temporal");continue;}
     double first=batch.Take(n).Average(x=>x.OutcomePnl.Value),last=post.Average(x=>x.OutcomePnl.Value);
     b.AppendLine(strat.Key+"   médias "+USD(first)+" → "+USD(last)+(last<=0?" • revisar perdas":last<first?" • média em queda":" • monitorar em nova amostra"));
    }
    foreach(var g in a.GroupBy(v=>v.Strategy))b.AppendLine(g.Key+"   "+StatsLine(g.Select(v=>v.OutcomePnl.Value)));
   }
   b.AppendLine("Amostra descritiva. Verificar PF acima de 1,3, drawdown abaixo de 15% e teste prospectivo independente. Sem autorização de execução real.");
   return b.ToString();
  }
  string WalletReport(){
   var b=new StringBuilder("Destinos do pool • até 20 por observação. Retorno do token 30 min após a coleta. Não é PnL da carteira.\n");
   var rows=studies.Where(x=>x.Done).ToArray();var all=rows.SelectMany(x=>x.Wallets.Select(w=>new{Wallet=w,Point=x})).GroupBy(x=>x.Wallet);
   foreach(var g in all.OrderByDescending(g=>watchList.Contains(g.Key)).ThenByDescending(g=>g.Count()).Take(80)){
    var returns=g.Where(x=>x.Point.Raw.HasValue).Select(x=>x.Point.Raw.Value).ToArray();
    b.AppendLine((watchList.Contains(g.Key)?"★ ":"  ")+g.Key+"    CAs "+g.Select(x=>x.Point.CA).Distinct().Count()+"   válidos "+returns.Length+"/"+g.Count()+"   média bruta "+(returns.Length>0?P(returns.Average()):"ND"));
   }
   b.AppendLine("\nCriadores observados • quedas de 50% ou mais em 30 min são alertas, não prova de fraude.");
   foreach(var g in rows.Where(x=>PublicApi.IsAddress(x.Creator)).GroupBy(x=>x.Creator).OrderByDescending(g=>g.Select(x=>x.CA).Distinct().Count()).Take(30))
    b.AppendLine(g.Key+"   CAs "+g.Select(x=>x.CA).Distinct().Count()+"   quedas "+g.Count(x=>x.Raw<=-50)+" / "+g.Count(x=>x.Raw.HasValue));
   return b.ToString();
  }
 }
}
