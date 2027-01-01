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
 public partial class MainForm {
  static string USD(double? n){return n.HasValue?n.Value.ToString("C2",CultureInfo.GetCultureInfo("en-US")):"—";}static string P(double? n){return n.HasValue?n.Value.ToString("F1",CultureInfo.InvariantCulture)+"%":"—";}static string Dec(double? n){return n.HasValue?n.Value.ToString("0.########",CultureInfo.InvariantCulture):"—";}
  void Log(string text){if(logs!=null){if(logs.TextLength>500000){logs.Select(0,100000);logs.SelectedText="";logs.SelectionStart=logs.TextLength;}logs.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+text+Environment.NewLine);}}
  void CopyCA(){if(selected!=null)CopyText(selected.Address,"Contrato copiado");}
  bool Fresh(Token t){return t!=null&&t.Price>0&&!t.Frozen&&DateTime.UtcNow-t.Seen<TimeSpan.FromMinutes(2);}
  void Merge(Token t){if(!Accept(t,"Consulta"))return;Token old;if(tokens.TryGetValue(t.Address,out old)){if(old.Seen>t.Seen)return;t.Migrated=old.Migrated;t.MigrationSeen=old.MigrationSeen;t.MigrationEvidence=old.MigrationEvidence;if(ObservationResearch.SamePair(old.Pair,old.Dex,t)){t.Bars=old.Bars;t.Links=old.Links;t.LinksAt=old.LinksAt;}t.ChartSeen=old.ChartSeen;t.ChartPair=old.ChartPair;t.Structure=old.Structure;t.ChartEvidence=old.ChartEvidence;t.FibRetracement=old.FibRetracement;t.VolumeRatio=old.VolumeRatio;t.Uniformity=old.Uniformity;t.Support=old.Support;t.Resistance=old.Resistance;t.CandleCount=old.CandleCount;t.MultiRecipientTx=old.MultiRecipientTx;t.CreatorOverlap=old.CreatorOverlap;t.TransferEvents=old.TransferEvents;t.PeakBlockShare=old.PeakBlockShare;t.RepeatedRecipientShare=old.RepeatedRecipientShare;t.CopyDisplay(old);t.CarryVolume(old);t.NarrativeScore=old.NarrativeScore;t.OwnerRisks=old.OwnerRisks;t.OwnerMissing=old.OwnerMissing;t.CopyAlternative(old);t.SecuritySeen=old.SecuritySeen;t.SecurityIssue=old.SecurityIssue;t.SecurityFields=old.SecurityFields;t.GoPlus=old.GoPlus;t.CopyHolderAlt(old);t.CreatorRead=old.CreatorRead;t.Permission=old.Permission;t.ConfirmedPrice=old.ConfirmedPrice;t.Creator=old.Creator;t.ChainSeen=string.Equals(t.Pair,old.Pair,StringComparison.OrdinalIgnoreCase)?old.ChainSeen:DateTime.MinValue;t.ChainEvidence=old.ChainEvidence;t.RecentRecipients=old.RecentRecipients;t.PeakBlockRecipients=old.PeakBlockRecipients;t.CreatorRecipients=old.CreatorRecipients;t.Top=old.Top;t.Bundle=old.Bundle;t.Insider=old.Insider;t.Dev=old.Dev;t.Holders=old.Holders;t.BuyTax=old.BuyTax;t.SellTax=old.SellTax;t.LP=old.LP;t.Honey=old.Honey;t.Mint=old.Mint;t.Blacklist=old.Blacklist;t.CannotSell=old.CannotSell;t.HolderRows=old.HolderRows;t.ManualSource=old.ManualSource;if(old.ManualSource!=null)t.Narrative=old.Narrative;}tokens[t.Address]=t;if(selected!=null&&selected.Address==t.Address)selected=t;}
  void ApplyAudit(Token audited){DiagnosticsLog.Audit(audited,"Auditoria aplicada");if(audited.RecentSecurity)Event(audited.Symbol,audited.Address,audited.Blocked||audited.Mint==1||audited.Blacklist==1?"Auditoria: alerta no contrato":"Auditoria concluída sem alerta crítico","shield-check",audited.Blocked||audited.Mint==1||audited.Blacklist==1?Theme.Red:Theme.Cyan,TokenMetrics.ContractIssue(audited));Token current;if(tokens.TryGetValue(audited.Address,out current)&&current.Seen>audited.Seen){
   audited.Price=current.Price;audited.MC=current.MC;audited.Liquidity=current.Liquidity;audited.Volume=current.Volume;audited.Change=current.Change;audited.Buys=current.Buys;audited.Sells=current.Sells;audited.Age=current.Age;audited.Seen=current.Seen;audited.Origin=current.Origin;audited.Processed=current.Processed;audited.FirstSeen=current.FirstSeen;audited.NotBefore=current.NotBefore;audited.Route=current.Route;audited.CacheAge=current.CacheAge;audited.Photo=current.Photo;if(!string.Equals(audited.Pair,current.Pair,StringComparison.OrdinalIgnoreCase))audited.ChainSeen=DateTime.MinValue;audited.Pair=current.Pair;audited.Dex=current.Dex;audited.Source=current.Source;audited.VolumeGrowth=current.VolumeGrowth;audited.VolumeBase=current.VolumeBase;audited.VolumeBaseSeen=current.VolumeBaseSeen;audited.VolumeNext=current.VolumeNext;audited.VolumeNextSeen=current.VolumeNextSeen;audited.NarrativeScore=current.NarrativeScore;}
   if(tokens.TryGetValue(audited.Address,out current)){if(current.CreatorRead!=null&&(audited.CreatorRead==null||current.CreatorRead.Seen>audited.CreatorRead.Seen))audited.CreatorRead=current.CreatorRead;if(current.HolderVerified!=null&&(audited.HolderVerified==null||current.HolderVerified.Seen>audited.HolderVerified.Seen))audited.CopyHolderAlt(current);audited.Permission=PermissionProof.Newest(audited.Permission,current.Permission);if(current.ConfirmedPrice!=null&&(audited.ConfirmedPrice==null||current.ConfirmedPrice.Seen>audited.ConfirmedPrice.Seen))audited.ConfirmedPrice=current.ConfirmedPrice;}
   tokens[audited.Address]=audited;if(selected!=null&&selected.Address==audited.Address)selected=audited;
  }
  void TrackQuotes(IEnumerable<Token> rows,string context="Cotacao"){
   var now=DateTime.UtcNow;foreach(var key in trackedQuotes.Where(x=>now-x.Value.Seen>TimeSpan.FromMinutes(2)).Select(x=>x.Key).ToArray())trackedQuotes.Remove(key);
   var all=rows.ToArray();foreach(var t in all){DiagnosticsLog.Quote(t,context);Accept(t,context);}TrackEmpty(all.Where(t=>!QuoteLedger.Refused(t)||t.Photo==Photo.Unsure&&t.Liquidity==0));
   foreach(var t in all){if(QuoteLedger.Refused(t)||!ObservationResearch.MarketQuote(t))continue;var key=ObservationResearch.Key(t);Token old;if(!trackedQuotes.TryGetValue(key,out old)||old.Seen<=t.Seen)trackedQuotes[key]=t;}
  }
  // A held pool reported with zero liquidity is suspect: from the first reading on it has no price, no sale and no new entries.
  // Three zeros in a row over 10s only justify asking BNB Chain, because one provider may repeat the same wrong data.
  // The total loss is recorded only while the pool's own balance, read on chain, confirms it. Without proof the value stays unknown.
  sealed class EmptyPool {public DateTime First,Checked;public int Count,BackCount;public Token Last;public PoolProof Proof;public bool Absent;public DateTime Back,BackLast,BackKept;public readonly HashSet<string> BackPrints=new HashSet<string>(StringComparer.Ordinal);public string BackBlock,Stuck;}
  readonly Dictionary<string,EmptyPool> emptyPools=new Dictionary<string,EmptyPool>(StringComparer.OrdinalIgnoreCase);
  static bool Proven(EmptyPool x){return x.Proof!=null&&x.Proof.Empty==true&&DateTime.UtcNow-x.Proof.Seen<=TimeSpan.FromSeconds(60);}
  void TrackEmpty(IEnumerable<Token> rows){
   var held=new HashSet<string>(books.Values.SelectMany(b=>b.Positions).Select(p=>ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex)),StringComparer.OrdinalIgnoreCase);
   foreach(var key in emptyPools.Keys.Where(k=>!held.Contains(k)).ToArray())emptyPools.Remove(key);
   foreach(var t in rows){string key=ObservationResearch.Key(t);if(!held.Contains(key))continue;EmptyPool x;bool known=emptyPools.TryGetValue(key,out x);
    if(known&&t.Seen<x.Last.Seen)continue;
    if(!(t.Liquidity>=0)){if(known)x.Count=x.BackCount=0;continue;} // unknown or invalid: breaks both sequences, clears nothing
    if(t.Liquidity>0){if(known)PoolBack(key,x,t);continue;}
    if(!known){emptyPools[key]=new EmptyPool{First=t.Seen,Count=1,Last=t};continue;}
    if(x.Absent){x.Absent=false;x.Count=0;}x.BackCount=0;
    if(x.Count==0||t.Seen-x.Last.Seen>TimeSpan.FromSeconds(60)){x.First=t.Seen;x.Count=1;}else if(t.Seen>x.Last.Seen)x.Count++;
    x.Last=t;
   }
  }
  // A suspect pool that did not come back in an answer, or whose answer failed.
  void MissedPools(IEnumerable<Token> rows){var seen=new HashSet<string>(rows.Select(ObservationResearch.Key),StringComparer.OrdinalIgnoreCase);foreach(var x in emptyPools)if(!seen.Contains(x.Key)){if(!x.Value.Absent)x.Value.Count=0;x.Value.BackCount=0;}}
  EmptyPool SuspectPool(Position p){EmptyPool x;return !string.IsNullOrEmpty(p.EntryPair)&&emptyPools.TryGetValue(ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex),out x)?x:null;}
  bool Suspect(string address){return emptyPools.Values.Any(x=>string.Equals(x.Last.Address,address,StringComparison.OrdinalIgnoreCase));}
  static bool Repeated(EmptyPool x){return x.Count>=3&&x.Last.Seen-x.First>=TimeSpan.FromSeconds(10);}
  Token Drained(Position p){var x=SuspectPool(p);return x!=null&&Repeated(x)&&Proven(x)&&DateTime.UtcNow-x.Last.Seen<=TimeSpan.FromSeconds(15)?x.Last:null;}
  bool confirming;
  async Task ConfirmEmpty(){
   if(confirming||closing||storageFault)return;var now=DateTime.UtcNow;
   var x=emptyPools.Where(e=>{bool long_=InQuarantine(e.Key);return (long_||Repeated(e.Value)||e.Value.Proof!=null)&&now-e.Value.Checked>=TimeSpan.FromSeconds(long_&&e.Value.BackCount==0?120:20);}).Select(e=>e.Value).OrderBy(e=>e.Checked).FirstOrDefault();if(x==null)return;
   confirming=true;x.Checked=now;var before=x.Proof;
   try{x.Proof=await Task.Run(()=>PublicApi.As(LaneUse.Exit,()=>PublicApi.PoolReserve(x.Last)));if(!closing&&(before==null||before.Empty!=x.Proof.Empty))Log("Liquidez zerada em "+x.Last.Symbol+": "+PoolState(x));}
   catch(Exception e){Log("Confirmacao de liquidez: "+e.Message);}finally{confirming=false;}
  }
  static string PoolState(EmptyPool x){return (x.BackCount>0?"liquidez de volta na fonte, aguardando a BNB Chain: ":x.Absent?AbsentPool+": ":"")+(x.Proof==null?"aguardando confirmacao":x.Proof.Empty==true?(x.Proof.Residual?"saldo residual":"saldo zero")+" confirmado por dois nos da BNB Chain":x.Proof.Empty==false||x.Proof.Funded?"fontes divergem, pool tem saldo na BNB Chain":"sem confirmacao ("+x.Proof.Issue+")");}
  string SuspectText(){return emptyPools.Count==0?"":" | LIQUIDEZ SUSPEITA: "+string.Join(", ",emptyPools.Values.Take(5).Select(x=>x.Last.Symbol+" "+PoolState(x)));}
  Token BasePositionQuote(Position p){
   Token current;tokens.TryGetValue(p.Address,out current);
   if(string.IsNullOrEmpty(p.EntryPair))return current; // Legacy positions retain prior behavior; no invented provenance.
   Token exact;trackedQuotes.TryGetValue(ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex),out exact);
   if(ObservationResearch.SamePair(p.EntryPair,p.EntryDex,current)&&ObservationResearch.MarketQuote(current)&&(exact==null||current.Seen>=exact.Seen))return current;
   if(exact==null||!Fresh(exact))return null;
   var t=exact.Copy();if(current!=null){t.Honey=current.Honey;t.CannotSell=current.CannotSell;t.Mint=current.Mint;t.Blacklist=current.Blacklist;t.SellTax=current.SellTax;t.BuyTax=current.BuyTax;t.SecuritySeen=current.SecuritySeen;t.CopyAlternative(current);}return t;
  }
  bool ProfileActive(string name){return autoPaper.Checked&&!storageFault&&!closing&&ActiveBookNames().Contains(name);}
  async Task Monitor(){
   ClockTick();var qs=queues.ToArray();var ws=watches.ToArray();
   var held=books.Values.SelectMany(b=>b.Positions).Select(p=>p.Address).Where(PublicApi.IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).Count();PublicApi.LaneNeed((held+29)/30);var ids=books.Values.SelectMany(b=>b.Positions).Select(p=>p.Address).Concat(qs.Select(x=>x.Value.Address)).Concat(ws.Select(x=>x.Value.Address)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   if(ids.Length==0){MonitorPassed(false);if(monitorState!=null)monitorState.Text="Monitor 5s: aguardando candidatos / posicoes";return;}monitoring=true;UpdateLiveUi();
   long laneAsked=PublicApi.EarlyAsks;var laneBooks=LaneBefore();
   try{var batch=await Task.Run(()=>PublicApi.As(LaneUse.Order,()=>PublicApi.FetchQuoteBatch(ids,held)));if(closing)return;var answered=batch.Rows.Concat(batch.Empty).ToArray();TrackQuotes(answered,"Monitor");MissedPools(answered);UpdateCases(batch.Requested.Where(a=>!batch.Failed.Contains(a)),answered);
    var exact=batch.Rows.Where(ObservationResearch.MarketQuote).GroupBy(ObservationResearch.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.OrderByDescending(t=>t.Seen).First(),StringComparer.OrdinalIgnoreCase);
    foreach(var t in exact.Values){Token current;if(tokens.TryGetValue(t.Address,out current)&&ObservationResearch.SamePair(current.Pair,current.Dex,t))Merge(t);}
    lastMonitor=DateTime.UtcNow;monitorFailures=batch.Failed.Count>0?monitorFailures+1:0;Guard("Captura do replay",()=>CaptureTick(ids));
    if(exitSwitch.Checked&&!storageFault){
     var refreshed=new HashSet<string>(batch.Rows.Select(t=>t.Address),StringComparer.OrdinalIgnoreCase);
     foreach(var n in books.Keys.ToArray())Guard("Saidas de "+n,()=>InBook(n,()=>{ManageExits(refreshed);RecordEquity();}));
     foreach(var item in qs)if(ProfileActive(item.Key))Guard("Fila de "+item.Key,()=>InBook(item.Key,()=>{if(!object.ReferenceEquals(pending,item.Value))return;ProcessPending(item.Key,exact);SaveBook();}));
     foreach(var item in ws)if(ProfileActive(item.Key))Guard("Observacao de "+item.Key,()=>InBook(item.Key,()=>{PendingPaper w;if(!watches.TryGetValue(item.Key,out w)||!object.ReferenceEquals(w,item.Value))return;ProcessWatch(item.Key,w,exact);SaveBook();}));
     if(qs.Length+ws.Length>0){RenderDecisionGroups();RenderFunnel();}
    }
    LaneAfter(laneBooks,laneAsked);MonitorPassed(batch.Failed.Count==0);
    monitorState.Text="Monitor 5s | observando "+watches.Count+" | fila "+queues.Count+" | CAs "+batch.Rows.Select(x=>x.Address).Distinct().Count()+"/"+ids.Length+" | "+DateTime.Now.ToString("HH:mm:ss")+(batch.Failed.Count>0?" | falhas "+batch.Failed.Count:"")+Unpriced()+SuspectText()+Environment.NewLine+QuoteCounts();RenderBook();RenderTokens();RenderAgent();
   }catch(Exception e){monitorFailures++;if(monitorState!=null)monitorState.Text="Monitor: falha "+monitorFailures+" | nao inventa precos";Log("Monitor: "+e.Message);}finally{monitoring=false;UpdateLiveUi();}
  }
  string Unpriced(){var names=books.Values.SelectMany(b=>b.Positions).Where(p=>!MarkValue(p).HasValue).Select(p=>p.Symbol).Distinct().Take(5).ToArray();return names.Length==0?"":" | SEM PRECO OU IMPOSTO: "+string.Join(", ",names);}
  Token FreshExact(PendingPaper w,Dictionary<string,Token> exact){Token q,current;if(!exact.TryGetValue(ObservationResearch.Key(w.Address,w.Pair,w.Dex),out q)||!tokens.TryGetValue(w.Address,out current)||!ObservationResearch.SamePair(w.Pair,w.Dex,current)||q.Seen!=current.Seen||!string.Equals(w.Source,q.Source,StringComparison.Ordinal))return null;return current;}
  // The order can only be filled by a price that did not exist when it was decided. The same content received again is the same price.
  void WaitPhoto(PendingPaper w,Token t){if(w.Repeats++>0)return;DiagnosticsLog.Write("cotacao_confirmacao","carteira,id_ordem,ca,par,evento,preco_ordem,ordem_utc,recebido_utc,primeira_vez_utc",BookName(),w.Id,w.Address,w.Pair,"Mesma cotacao da ordem: aguardando outra",w.Price,w.Time,t.Seen,t.FirstSeen);}
  void ProcessWatch(string name,PendingPaper w,Dictionary<string,Token> exact){
   var t=FreshExact(w,exact);var now=DateTime.UtcNow;string state=WatchRules.Check(w,t,now);string failure=w.Config!=ReplayKey()?"Configuracao alterada":state=="Observacao expirada"?state:null;
   if(failure==null&&state=="Confirmada"){failure=Reject(t);if(failure==null&&w.EntryProfile!=EntryProfile(t))failure="Perfil mudou durante observacao";if(failure==null&&Strategy(t)!=w.Strategy)failure="Setup mudou durante observacao";}
   if(failure!=null){watches.Remove(name);RecordOrder(w,"Observacao cancelada: "+failure,"Observacao cancelada",t);if(t!=null)DecisionRow(t,failure);return;}
   if(state!="Confirmada"||pending!=null)return;
   watches.Remove(name);pending=MakePending(t,w.Strategy);pending.ParentId=w.Id;pending.WatchPrice=w.Price;Guard("Viabilidade",()=>LogViability(name,t,"Ordem","Ordem em fila",w.Price));RecordOrder(pending,"Ordem virtual em fila independente","Ordem em fila");DecisionRow(t,"Ordem virtual em fila independente");
  }
  void ProcessPending(string name,Dictionary<string,Token> exact){
   var w=pending;var now=DateTime.UtcNow;var t=FreshExact(w,exact);
   string failure=w.Config!=ReplayKey()?"Configuracao alterada":now-w.Time>TimeSpan.FromSeconds(45)?w.Repeats>0?"Expirou: 45s sem cotacao nova da fonte":"Expirou: latencia 45s":null;
   if(failure==null&&(t==null||t.Seen<=w.Time||now-t.Seen>TimeSpan.FromSeconds(20)))return;
   if(failure==null&&WatchRules.SamePhoto(w,t)){WaitPhoto(w,t);return;}
   if(failure==null){string why=Reject(t);failure=PaperMath.FillFailure(w.Time,now,t.Seen,w.Price,t.Price,(double)slip.Value,why==null&&Strategy(t)==w.Strategy,book.Positions.Any(p=>p.Address==w.Address));if(why!=null)failure=(failure??"Setup invalidado")+" | "+why;else if(w.EntryProfile!=EntryProfile(t))failure="Perfil mudou durante fila";}
   pending=null;bool filled=false;if(failure==null)try{filling=w;filled=BuyCore(t,(double)amount.Value,"Auto paper "+ObservationResearch.CurrentEngine+" | "+name+" | perfil "+w.EntryProfile+" | "+w.Strategy+" | confirmacao e fill independente; LP aproximado",Cohort(t),w.Strategy);}finally{filling=null;}
   if(filled){RecordOrder(w,"COMPRA VIRTUAL","Executada",t);DecisionRow(t,"COMPRA VIRTUAL");}
   else{failure=failure??"Simulacao rejeitada";RecordOrder(w,failure,"Ordem perdida",t);if(t!=null)DecisionRow(t,failure);}
  }
  void PruneAttempts(Dictionary<string,DateTime> attempts,DateTime now){foreach(var key in attempts.Where(x=>now-x.Value>TimeSpan.FromMinutes(30)).Select(x=>x.Key).ToArray())attempts.Remove(key);}
  static bool CanAttempt(Dictionary<string,DateTime> attempts,string ca,DateTime now,int seconds){DateTime last;return !attempts.TryGetValue(ca,out last)||now-last>=TimeSpan.FromSeconds(seconds);}
  Token CurrentExact(Token snapshot){Token t;return tokens.TryGetValue(snapshot.Address,out t)&&ObservationResearch.SamePair(snapshot.Pair,snapshot.Dex,t)?t:null;}
  void ApplyResearch(Token research){
   var t=CurrentExact(research);if(t==null)return;
   if(research.ChartSeen>=t.ChartSeen){t.Bars=research.Bars;t.ChartSeen=research.ChartSeen;t.ChartPair=research.ChartPair;t.ChartEvidence=research.ChartEvidence;t.Structure=research.Structure;t.FibRetracement=research.FibRetracement;t.VolumeRatio=research.VolumeRatio;t.Uniformity=research.Uniformity;t.Support=research.Support;t.Resistance=research.Resistance;t.CandleCount=research.CandleCount;}
   if(research.MigrationSeen>=t.MigrationSeen){t.MigrationSeen=research.MigrationSeen;t.MigrationEvidence=research.MigrationEvidence;t.Migrated=research.Migrated;if(research.CurveProgress.HasValue)t.CurveProgress=research.CurveProgress;}
   if(research.ChainSeen>=t.ChainSeen&&MultiEvidence.AddressEquals(research.Creator,t.Creator)){t.Links=research.Links;t.LinksAt=research.LinksAt;t.ChainSeen=research.ChainSeen;t.ChainEvidence=research.ChainEvidence;t.RecentRecipients=research.RecentRecipients;t.PeakBlockRecipients=research.PeakBlockRecipients;t.CreatorRecipients=research.CreatorRecipients;t.MultiRecipientTx=research.MultiRecipientTx;t.TransferEvents=research.TransferEvents;t.PeakBlockShare=research.PeakBlockShare;t.RepeatedRecipientShare=research.RepeatedRecipientShare;t.CreatorOverlap=research.CreatorOverlap;}
   DiagnosticsLog.Audit(t,"Pesquisa paralela");Log("Pesquisa "+t.Symbol+" | grafico "+(t.ChartEvidence??"ND")+" | cadeia "+(t.ChainEvidence??"ND"));
  }
  static string EvidenceKey(Token t){return ObservationResearch.Key(t);}
  bool HolderCandidateReady(Token t){return t.RecentSecurity&&PaperProfile.Missing(t).Length==0&&t.EffectiveBuyTax>=0&&t.EffectiveBuyTax<=5&&t.EffectiveSellTax>=0&&t.EffectiveSellTax<=5&&t.Dev>=0&&t.Dev<=(double)agentDev.Value&&PublicApi.IsAddress(t.Creator);}
 }
}
