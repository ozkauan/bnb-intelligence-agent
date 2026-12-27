using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BNBIntelligence {
 public enum CaseStage {Blocked,Searching,Quarantined,Prolonged}
 // An open position whose pool may have lost its liquidity. It is saved with the wallet, so the time keeps counting after a restart.
 public sealed class LiquidityCase {
  public DateTime Since,LastReading;public DateTime? Quarantined,OtherSeen;public string Reason,Reading,OtherIssue;public string Stuck;public double? OtherLiquidity;public bool Absent,Flagged;
 }
 // The same times for the automatic wallets, the manual one and the replay.
 public static class QuarantineRules {
  public const int SearchMinutes=5,IsolateMinutes=30,LongMinutes=1440,ReadingMinutes=5,RepeatSeconds=30;
  public static CaseStage Stage(DateTime since,DateTime now){double m=(now-since).TotalMinutes;return m>=LongMinutes?CaseStage.Prolonged:m>=IsolateMinutes?CaseStage.Quarantined:m>=SearchMinutes?CaseStage.Searching:CaseStage.Blocked;}
  // Time alone does not isolate a position: someone has to be looking. After a restart or an outage the wallet waits for a current reading.
  public static bool Isolated(DateTime since,DateTime reading,DateTime now){return Stage(since,now)>=CaseStage.Quarantined&&now-reading<=TimeSpan.FromMinutes(ReadingMinutes);}
  public static string Label(CaseStage s){switch(s){case CaseStage.Blocked:return "Investigando";case CaseStage.Searching:return "Consultando outras fontes";case CaseStage.Quarantined:return "Em quarentena";default:return "Pendência prolongada";}}
 }

 public partial class MainForm {
  const string AbsentPool="par ausente na resposta da fonte",ZeroPool="liquidez zerada na fonte";
  readonly Dictionary<string,DateTime> absentPools=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  static string PoolKey(Position p){return ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex);}
  static Token PoolStub(Position p,DateTime seen){return new Token{Address=p.Address,Symbol=p.Symbol,Pair=p.EntryPair,Dex=p.EntryDex,Source="DEX Screener (publico)",Liquidity=0,Seen=seen};}
  IEnumerable<Position> PoolPositions(){return books.Values.SelectMany(b=>b.Positions).Where(p=>!string.IsNullOrEmpty(p.EntryPair));}
  static bool Isolated(Position p){var c=p.Suspicion;return c!=null&&c.Quarantined.HasValue&&QuarantineRules.Isolated(c.Since.ToUniversalTime(),c.LastReading.ToUniversalTime(),DateTime.UtcNow);}
  bool InQuarantine(string key){return PoolPositions().Any(p=>p.Suspicion!=null&&p.Suspicion.Quarantined.HasValue&&string.Equals(PoolKey(p),key,StringComparison.OrdinalIgnoreCase));}
  // Worth of a position for the risk limits. Null = unknown, and no purchase can be made. A quarantined position is worth nothing until proven otherwise.
  double? RiskValue(Position p){return MarkValue(p)??(Isolated(p)?(double?)0:null);}

  void RestoreCases(){foreach(var p in PoolPositions().Where(p=>p.Suspicion!=null)){var seen=p.Suspicion.LastReading.ToUniversalTime();emptyPools[PoolKey(p)]=new EmptyPool{First=seen,Last=PoolStub(p,seen),Absent=p.Suspicion.Absent,Stuck=p.Suspicion.Stuck};}}

  // Three different things, never confused here:
  //  new content  = price, liquidity, volume or trades that this return had not shown yet. The pool is being used.
  //  same content = the source answered again. It says nothing new, however long ago the first copy came: the source may be stopped or serving a cache.
  //  chain proof  = the balance of the pool read on BNB Chain, which does not depend on the source.
  // In the first 30 minutes one current reading ends the suspicion. A quarantined position needs three observations over 10 seconds and the balance of the pool
  // read in the last minute, because the wallet already bought other tokens counting it as lost. Each observation after the first is new content or, in a pool
  // without trades, the same content 30 seconds later with another chain proof, read in another block after the previous observation.
  void PoolBack(string key,EmptyPool x,Token t){
   if(Proven(x)){x.Count=x.BackCount=0;return;}
   string print=QuoteLedger.Print(t);
   // A stopped source proves nothing at any stage. Its content is remembered, also across a restart, until it changes.
   if(t.Frozen)x.Stuck=print;if(x.Stuck==print)return;
   // An answer that a cache kept since before the last alarm, or the same content known before it and coming from another address, may be an old copy.
   if(t.CacheAge>0&&t.Seen.AddSeconds(-t.CacheAge.Value)<=x.Last.Seen)return;
   if(t.Route!=x.Last.Route&&t.FirstSeen<=x.Last.Seen&&t.Seen-x.Last.Seen<=TimeSpan.FromSeconds(60))return;
   if(!InQuarantine(key)){emptyPools.Remove(key);return;}
   x.Count=0;bool funded=x.Proof!=null&&(x.Proof.Empty==false||x.Proof.Funded);
   if(x.BackCount==0||t.Seen-x.BackLast>TimeSpan.FromSeconds(60)){x.Back=x.BackKept=t.Seen;x.BackCount=1;x.BackPrints.Clear();x.BackPrints.Add(print);x.BackBlock=null;}
   else if(t.Seen>x.BackLast){
    bool idle=!(t.Volume>0)&&!(t.Buys+t.Sells>0)&&t.Seen-x.BackKept>TimeSpan.FromSeconds(QuarantineRules.RepeatSeconds)&&funded&&x.Proof.Seen>x.BackKept&&!string.IsNullOrEmpty(x.Proof.Block)&&x.Proof.Block!=x.BackBlock;
    if(x.BackPrints.Add(print)||idle){x.BackCount++;x.BackKept=t.Seen;if(funded)x.BackBlock=x.Proof.Block;}
   }
   if(t.Seen>x.BackLast)x.BackLast=t.Seen;
   // The 10 seconds are between observations: a copy received later does not stretch them.
   if(x.BackCount>=3&&x.BackKept-x.Back>=TimeSpan.FromSeconds(10)&&funded&&x.Proof.Seen>=x.Back.AddSeconds(-10)&&t.Seen-x.Proof.Seen<=TimeSpan.FromSeconds(60))emptyPools.Remove(key);
  }

  // answered = contracts the source was asked about and answered. Only then a missing pool means something.
  void UpdateCases(IEnumerable<string> answered,IEnumerable<Token> rows){
   var now=DateTime.UtcNow;var asked=new HashSet<string>(answered,StringComparer.OrdinalIgnoreCase);var present=new HashSet<string>(rows.Select(ObservationResearch.Key),StringComparer.OrdinalIgnoreCase);
   foreach(var g in PoolPositions().GroupBy(PoolKey,StringComparer.OrdinalIgnoreCase).ToArray()){
    var p=g.First();EmptyPool x;emptyPools.TryGetValue(g.Key,out x);
    if(present.Contains(g.Key)||!asked.Contains(p.Address))absentPools.Remove(g.Key);
    else{
     DateTime since;if(!absentPools.TryGetValue(g.Key,out since))absentPools[g.Key]=since=now;
     if(x!=null&&x.Absent){x.Count++;x.Last=PoolStub(p,now);x.BackCount=0;}
     else if(now-since>=TimeSpan.FromSeconds(60)&&(x!=null||!Timely(PositionQuote(p),15))){if(x==null)emptyPools[g.Key]=x=new EmptyPool();x.Absent=true;x.First=since;x.Count=1;x.Last=PoolStub(p,now);}
    }
   }
   foreach(var key in absentPools.Keys.Where(k=>!PoolPositions().Any(p=>string.Equals(PoolKey(p),k,StringComparison.OrdinalIgnoreCase))).ToArray())absentPools.Remove(key);
   foreach(var name in books.Keys.ToArray())InBook(name,()=>{bool save=false;foreach(var p in book.Positions)if(!string.IsNullOrEmpty(p.EntryPair))save|=UpdateCase(name,p,now);if(save)SaveBook();});
  }
  bool UpdateCase(string wallet,Position p,DateTime now){
   var x=SuspectPool(p);var c=p.Suspicion;
   if(x==null){
    if(c==null)return false;double minutes=(now-c.Since.ToUniversalTime()).TotalMinutes;p.SuspectMinutes=(p.SuspectMinutes??0)+minutes;p.Suspicion=null;LogCase(wallet,p,c,"Liquidez de volta, posicao liberada",now);
    Event(p.Symbol,p.Address,"Liquidez de volta","shield-check",Theme.Green,Names.Label(wallet)+", depois de "+Fmt.Span(TimeSpan.FromMinutes(minutes)));return true;
   }
   bool changed=false;if(c==null){c=p.Suspicion=new LiquidityCase{Since=x.First<now?x.First:now};changed=true;}
   bool opened=changed;if(c.Stuck!=x.Stuck){c.Stuck=x.Stuck;changed=true;}c.Absent=x.Absent;c.Reason=x.Absent?AbsentPool:ZeroPool;var reading=x.BackCount>0&&x.BackLast>x.Last.Seen?x.BackLast:x.Last.Seen;bool stale=reading-c.LastReading.ToUniversalTime()>TimeSpan.FromMinutes(1);if(reading>c.LastReading.ToUniversalTime()||opened)c.LastReading=reading;c.Reading=PoolState(x);
   if(opened){LogCase(wallet,p,c,"Suspeita aberta",now);Event(p.Symbol,p.Address,"Liquidez suspeita","triangle-alert",Theme.Amber,Names.Label(wallet)+", "+c.Reason);}
   var stage=QuarantineRules.Stage(c.Since.ToUniversalTime(),now);
   if(!c.Quarantined.HasValue&&QuarantineRules.Isolated(c.Since.ToUniversalTime(),c.LastReading.ToUniversalTime(),now)){c.Quarantined=now;changed=true;LogCase(wallet,p,c,"Entrou em quarentena",now);Notify(p.Symbol+" entrou em quarentena em "+Names.Label(wallet)+". A posição conta como perda total nos limites de risco até haver confirmação.","triangle-alert",Theme.Amber);}
   if(stage==CaseStage.Prolonged&&!c.Flagged){c.Flagged=changed=true;LogCase(wallet,p,c,"Pendencia prolongada",now);Notify(p.Symbol+" está há mais de 24 h sem confirmação da liquidez em "+Names.Label(wallet)+".","triangle-alert",Theme.Red);}
   return changed||stale;
  }
  void LogCase(string wallet,Position p,LiquidityCase c,string what,DateTime now){DiagnosticsLog.Write("quarentena","carteira,evento,ca,par,token,motivo,inicio_utc,minutos,etapa,ultima_leitura_utc,leitura,liquidez_outra_fonte,outra_fonte_utc,capital_usd",wallet,what,p.Address,p.EntryPair,p.Symbol,c.Reason,c.Since,(now-c.Since.ToUniversalTime()).TotalMinutes,QuarantineRules.Label(QuarantineRules.Stage(c.Since.ToUniversalTime(),now)),c.LastReading,c.Reading,c.OtherLiquidity,c.OtherSeen,p.Cost);}

  // From 5 minutes on a second provider is asked too. Its answer is shown and recorded; it neither closes nor releases the position.
  bool searching;readonly Dictionary<string,DateTime> searches=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  async Task SearchOthers(){
   if(searching||closing||storageFault)return;var now=DateTime.UtcNow;PruneAttempts(searches,now);
   var p=PoolPositions().Where(x=>x.Suspicion!=null&&QuarantineRules.Stage(x.Suspicion.Since.ToUniversalTime(),now)>=CaseStage.Searching&&CanAttempt(searches,PoolKey(x),now,x.Suspicion.Quarantined.HasValue?300:60)).OrderBy(x=>x.Suspicion.OtherSeen??DateTime.MinValue).FirstOrDefault();if(p==null)return;
   string key=PoolKey(p);searches[key]=now;searching=true;
   try{var q=await Task.Run(()=>PublicApi.GeckoPool(p.Address,p.EntryPair,false));if(closing)return;
    foreach(var x in PoolPositions().Where(x=>x.Suspicion!=null&&string.Equals(PoolKey(x),key,StringComparison.OrdinalIgnoreCase))){x.Suspicion.OtherLiquidity=q.Liquidity;x.Suspicion.OtherIssue=q.Issue;x.Suspicion.OtherSeen=q.Seen==DateTime.MinValue?now:q.Seen;}
    DiagnosticsLog.Write("quarentena_fontes","ca,par,fonte,consulta_utc,liquidez,preco,motivo",p.Address,p.EntryPair,"GeckoTerminal",q.Seen,q.Liquidity,q.Price,q.Issue);
   }catch(Exception e){Log("Outra fonte de liquidez: "+e.Message);}finally{searching=false;}
  }
  internal string CaseText(Position p){
   var c=p.Suspicion;if(c==null)return null;var now=DateTime.UtcNow;var stage=QuarantineRules.Stage(c.Since.ToUniversalTime(),now);
   return QuarantineRules.Label(stage)+" há "+Fmt.Span(now-c.Since.ToUniversalTime())+"\nMotivo: "+Names.Human(c.Reason)+"\nÚltima leitura "+Fmt.Ago(c.LastReading.ToUniversalTime())+": "+Names.Human(c.Reading)
    +(c.OtherSeen.HasValue?"\nGeckoTerminal, "+Fmt.Ago(c.OtherSeen.Value.ToUniversalTime())+": "+(c.OtherLiquidity.HasValue?"liquidez de "+Fmt.Usd(c.OtherLiquidity):"sem resposta"):"")
    +(stage>=CaseStage.Quarantined?Isolated(p)?"\nConta como perda total nos limites de risco. Não é venda, ganho nem perda até a confirmação.":"\nSem leitura atual: novas compras continuam bloqueadas nesta carteira.":"\nNovas compras bloqueadas nesta carteira.");
  }
 }
}
