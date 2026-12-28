using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // Measurements of the exit study (69-ProtecaoSaidas.cs). Nothing here is read by the agent: these classes only turn answers into records.

 // Where a piece of evidence was born. Two addresses of DEX Screener are one origin, and so are two servers that repeat the state of BNB Chain: the second
 // server only shows that the first one did not fail.
 public static class EvidenceOrigin {
  public const string Index="DEX Screener",Chain="BNB Chain";
  public static string Of(Token t){if(t==null||string.IsNullOrEmpty(t.Source))return null;int cut=t.Source.IndexOf(" (",StringComparison.Ordinal);return cut>0?t.Source.Substring(0,cut):t.Source;}
  public static int Independent(params string[] origins){return origins.Where(x=>!string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();}
 }

 public sealed class QuoteAlert {public string What,Source,Detail;public DateTime Since;public double Seconds;public double? A,B;}
 // One change of content of the source, for a pool that is also read on chain.
 public sealed class QuoteSample {public double? Lasted,HeaderAge,RealAge,ChainPrice,Gap;}

 // The quotes of one held pool beside the readings of the same pool on BNB Chain. It finds what the ledger cannot see: a copy that stopped in time while the
 // market moved. A repeated content alone proves nothing, because a quiet pool also repeats.
 public sealed class QuoteWatch {
  // Points: the same price, a market that moved enough to be dated, and two sources apart.
  public const double Same=.5,Moved=2,Apart=3,Withdrawn=10;public const int Keep=72,SilentSeconds=15,ApartSeconds=60,RootSeconds=120;
  sealed class Point {public DateTime At;public double Price;public double? Root;}
  sealed class Spell {public DateTime Since;public bool Told;}
  readonly List<Point> chain=new List<Point>();readonly Dictionary<string,Spell> spells=new Dictionary<string,Spell>(StringComparer.Ordinal);
  Token content;DateTime rootTold;public DateTime LastAnswer;public int Answers,Repeated;
  // The last two quotes of uncertain order since the content in use arrived.
  public Token Hint,Before;
  public Token Content{get{return content;}}
  public int Points{get{return chain.Count;}}

  // Returns a sample only when the content in use changed.
  public QuoteSample See(Token t){
   if(t.Price>0&&t.Seen>LastAnswer)LastAnswer=t.Seen;if(t.Photo==Photo.Unsure){if(t.Price>0){Before=Hint;Hint=t;}return null;}
   if(QuoteLedger.Refused(t)||!(t.Price>0))return null;
   Answers++;if(content!=null&&QuoteLedger.Print(content)==QuoteLedger.Print(t)){Repeated++;return null;}
   var old=content;content=t;Hint=Before=null;var last=chain.LastOrDefault();
   return new QuoteSample{Lasted=old==null?(double?)null:Math.Max(0,(t.FirstSeen-old.FirstSeen).TotalSeconds),HeaderAge=t.CacheAge,RealAge=RealAge(t),ChainPrice=last==null?(double?)null:last.Price,Gap=last==null?null:ExitGuard.GapOf(last.Price,t.Price)};
  }
  // How long ago the pool had this price for the last time. It is only known when the price moved enough to tell one moment from another, and it is a minimum:
  // the price may also have been there before. Null means not measurable, never "new".
  public double? RealAge(Token t){
   if(chain.Count<2||!(t.Price>0)||(chain.Max(x=>x.Price)/chain.Min(x=>x.Price)-1)*100<Moved)return null;
   var at=chain.LastOrDefault(x=>x.At<=t.Seen.AddSeconds(1)&&Math.Abs(x.Price/t.Price.Value-1)*100<=Same);return at==null?(double?)null:Math.Max(0,(t.Seen-at.At).TotalSeconds);
  }
  // One reading of the pool on chain, and what it says about the source at this moment.
  public List<QuoteAlert> Chain(ChainReading r,DateTime now){
   var alerts=new List<QuoteAlert>();bool silent=content!=null&&(now-LastAnswer).TotalSeconds>SilentSeconds;
   State(alerts,"Fonte sem resposta",silent,silent?LastAnswer:now,now,0,null,null);
   if(!r.Ok)return alerts;
   if(r.Root>0){double most=chain.Where(x=>x.Root.HasValue&&(now-x.At).TotalSeconds<=RootSeconds).Select(x=>x.Root.Value).DefaultIfEmpty(0).Max(),cut=most>0?(1-r.Root.Value/most)*100:0;
    if(cut>=Withdrawn&&(now-rootTold).TotalSeconds>RootSeconds){rootTold=now;alerts.Add(new QuoteAlert{What="Liquidez retirada",Source=EvidenceOrigin.Chain,Since=now,A=most,B=r.Root,Detail=cut.ToString("0.0",CultureInfo.InvariantCulture)+"% das reservas"});}}
   chain.Add(new Point{At=now,Price=r.Price.Value,Root=r.Root});if(chain.Count>Keep)chain.RemoveAt(0);
   if(content==null)return alerts;double gap=ExitGuard.GapOf(r.Price,content.Price)??0;bool apart=Math.Abs(gap)>=Apart&&!silent,old=(now-content.FirstSeen).TotalSeconds>ExitGuard.StuckSeconds;
   State(alerts,"Copia congelada",apart&&old,content.FirstSeen,now,0,content.Price,r.Price);
   State(alerts,"Fontes divergem",apart&&!old||apart&&spells.ContainsKey("Fontes divergem"),now,now,ApartSeconds,content.Price,r.Price);
   return alerts;
  }
  void State(List<QuoteAlert> alerts,string what,bool on,DateTime since,DateTime now,int wait,double? a,double? b){
   Spell s;bool known=spells.TryGetValue(what,out s);
   if(on){if(!known)spells[what]=s=new Spell{Since=since};if(!s.Told&&(now-s.Since).TotalSeconds>=wait){s.Told=true;alerts.Add(new QuoteAlert{What=what,Source=EvidenceOrigin.Index,Since=s.Since,Seconds=(now-s.Since).TotalSeconds,A=a,B=b});}}
   else if(known){spells.Remove(what);if(s.Told)alerts.Add(new QuoteAlert{What=what+": fim",Source=EvidenceOrigin.Index,Since=s.Since,Seconds=(now-s.Since).TotalSeconds,A=a,B=b});}
  }
 }

 // The quality of one source during the study. A server of BNB Chain is late when its own block is old, stopped when the block does not advance, and behind
 // when another server already has newer blocks. The last one does not use any clock but the time between the two answers.
 public sealed class SourceWatch {
  public const int StoppedSeconds=5,BehindSeconds=5,Samples=300;
  public readonly string Name,Origin;public int Asked,Ok,Failed,Avoided,Late,Stopped,Behind,Repeated;public DateTime LastOk;public double Silence;
  readonly Queue<double> ms=new Queue<double>(),ages=new Queue<double>();string block;DateTime blockAt;long stamp;DateTime stampAt;
  public SourceWatch(string name,string origin){Name=name;Origin=origin;}
  static void Put(Queue<double> q,double v){q.Enqueue(v);if(q.Count>Samples)q.Dequeue();}
  public static double? Pc(IEnumerable<double> values,double p){var b=values.OrderBy(x=>x).ToArray();return b.Length==0?(double?)null:b[(int)Math.Ceiling(p*(b.Length-1))];}
  public double? Ms(double p){return Pc(ms,p);}public double? Age(double p){return Pc(ages,p);}
  public double? Available{get{return Asked==0?(double?)null:100.0*Ok/Asked;}}
  public void Answer(bool ok,DateTime now,double? latency,double? age){Asked++;if(latency.HasValue)Put(ms,latency.Value);if(age.HasValue)Put(ages,age.Value);if(!ok){Failed++;return;}Ok++;if(LastOk!=DateTime.MinValue)Silence=Math.Max(Silence,(now-LastOk).TotalSeconds);LastOk=now;}
  // The alert that this reading causes, or null.
  public string Reading(ChainReading r,DateTime now){
   if(r.Avoided){Avoided++;return null;}Answer(r.Ok,now,r.Ms,r.Block==null?(double?)null:r.Age);if(r.Block==null)return null;
   if(r.Stamp>0){stamp=r.Stamp;stampAt=now;}
   if(r.Block!=block){block=r.Block;blockAt=now;}else if((now-blockAt).TotalSeconds>=StoppedSeconds){Stopped++;return "No parado no mesmo bloco";}
   if(r.Age>GuardRules.ChainAge){Late++;return "No atrasado";}return null;
  }
  // Seconds that this server is behind the other one. Null when one of them has no recent block to compare.
  public double? BehindOf(SourceWatch other){if(stamp==0||other.stamp==0||Math.Abs((stampAt-other.stampAt).TotalSeconds)>30)return null;return other.stamp-stamp-(other.stampAt-stampAt).TotalSeconds;}
  public void Reset(){Asked=Ok=Failed=Avoided=Late=Stopped=Behind=Repeated=0;Silence=0;ms.Clear();ages.Clear();}
 }

 // What the pool would pay for the whole position at this reading, by the V2 formula and its real reserves. It is an estimate: the order would still wait for a
 // block, compete with others, and could fail. Without the formula of the pool there is no estimate.
 public sealed class ExitEstimate {
  public const double PoolFee=.25;public double? Value,Impact;public string State;
  public static ExitEstimate Of(ChainPool pool,ChainReading r,double qty,GuardRules rules,double tax){
   var e=new ExitEstimate();if(r==null||!r.Ok){e.State="ND: sem leitura";return e;}if(pool.V3){e.State="ND: pool V3";return e;}if(pool.Factory!=ChainPool.V2){e.State="ND: fabrica desconhecida";return e;}
   if(!(r.Tokens>0)||!(r.Paid>0)||!(qty>0)){e.State="ND: reservas";return e;}
   double sent=qty*(1-Math.Max(0,Math.Min(100,tax))/100),x=sent*(1-PoolFee/100),got=x*r.Paid.Value/(r.Tokens.Value+x);
   e.Impact=(1-r.Tokens.Value/(r.Tokens.Value+x))*100;e.Value=Math.Max(0,got*r.Usd-rules.Gas);
   e.State=!(e.Value>0)?"Nao paga a taxa da rede":e.Impact>rules.Slip?"Impacto acima do slippage":"Estimada";return e;
  }
 }

 public sealed class PolicyHit {public DateTime At;public double Price,Value,Qty;public double? Next,Impact;public string State,Basis;}
 // The candidates, side by side, for one position. The fall is considered real when the pool stays beyond the limit in three valid readings in a row (about 10
 // seconds). So a policy that sells at the first one can be wrong, and it is counted.
 public sealed class ExitScore {
  public const string Engine="Agente",Alarm="BNB Chain no alarme",Always="BNB Chain continua",Twice="Continua com 2a leitura",Deadline="Prazo de 35 s";
  public static readonly string[] Policies={Engine,Alarm,Always,Twice,Deadline};public const int Lasting=3,ClearSeconds=60,AfterSale=30;
  public readonly Dictionary<string,PolicyHit> Hits=new Dictionary<string,PolicyHit>(StringComparer.Ordinal);
  public DateTime? Started;public bool Real,Open;DateTime clear;int streak,after;public double Last;public string Why;
  public void Hit(string policy,DateTime at,double price,double value,double qty,ExitEstimate e,string basis){Open=true;if(!Hits.ContainsKey(policy))Hits[policy]=new PolicyHit{At=at,Price=price,Value=value,Qty=qty,Impact=e==null?null:e.Impact,State=e==null?"ND: sem leitura":e.State,Basis=basis};}
  // One valid reading of the pool.
  public void Step(DateTime now,string crossing,bool confirmed,bool alarm,double price,double value,double qty,ExitEstimate e){
   foreach(var h in Hits.Values)if(!h.Next.HasValue&&now>h.At&&h.Qty==qty)h.Next=value;Last=value;
   if(crossing==null){streak=0;if(Open){if(clear==DateTime.MinValue)clear=now;after++;}return;}
   clear=DateTime.MinValue;if(!confirmed)return;streak++;Open=true;if(!Started.HasValue){Started=now;Why=crossing;}if(streak>=Lasting)Real=true;after++;
   string origin=EvidenceOrigin.Chain,both=EvidenceOrigin.Index+" + "+EvidenceOrigin.Chain;
   Hit(Always,now,price,value,qty,e,alarm?both:origin+", 2 servidores");if(alarm)Hit(Alarm,now,price,value,qty,e,both);if(streak>=2)Hit(Twice,now,price,value,qty,e,alarm?both:origin+", 2 servidores");
  }
  public bool Over(DateTime now){return Open&&clear!=DateTime.MinValue&&(now-clear).TotalSeconds>=ClearSeconds;}
  // Enough was read to say whether the fall was real.
  public bool Judged{get{return Real||after>=Lasting;}}
  public string Result(string policy){bool hit=Hits.ContainsKey(policy);return !Judged?"Inconclusivo":Real?hit?"Saida confirmada":Hits.ContainsKey(Engine)?"O agente vendeu antes":"Falso negativo":hit?"Falso positivo":"Espera correta";}
 }

 public partial class MainForm {
  sealed class Scored {public string Wallet,Key;public Position P;public GuardTwin Twin;public double? Tax;public ExitScore Score=new ExitScore();public Trade Sale;public DateTime Ended;}
  readonly Dictionary<string,QuoteWatch> quoteWatches=new Dictionary<string,QuoteWatch>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,Scored> scored=new Dictionary<string,Scored>(StringComparer.Ordinal);
  readonly Dictionary<string,SourceWatch> sources=new Dictionary<string,SourceWatch>(StringComparer.Ordinal);
  // Time of the interface thread spent by the study. It is stopped while an answer is awaited.
  readonly Stopwatch guardClock=new Stopwatch();DateTime studySince;int studyPasses;double studyLongest;internal static int StudyReportSeconds=300;
  // Each reading has a thread of its own. The monitor takes its threads from the common pool, and a slow server of the study must not hold one of them.
  async Task<T> Away<T>(Func<T> ask){guardClock.Stop();try{return await Task.Factory.StartNew(ask,System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);}finally{guardClock.Start();}}
  SourceWatch Source(string name,string origin){SourceWatch s;if(!sources.TryGetValue(name,out s))sources[name]=s=new SourceWatch(name,origin);return s;}
  void StudyAlert(string what,string ca,string pair,string source,DateTime since,double seconds,double? a,double? b,string detail){DiagnosticsLog.Write("estudo_alertas","evento,ca,par,fonte,inicio_utc,duracao_s,valor_fonte,valor_cadeia,detalhe",what,ca,pair,source,since,seconds,a,b,detail);}
  // Every reading of the study passes here: it feeds the quality of its server.
  async Task<ChainReading> StudyRead(ChainPool pool,int node){
   string url=PublicApi.GuardNode(node);var r=await Away(()=>PublicApi.GuardRead(pool,url));if(!r.Avoided)GuardReads++;
   string alert=Source(r.Node,EvidenceOrigin.Chain).Reading(r,DateTime.UtcNow);if(alert!=null&&!closing)StudyAlert(alert,pool.Address,pool.Pair,r.Node,DateTime.UtcNow,r.Age,null,r.Price,"bloco "+r.Block);return r;
  }
  // From time to time another server answers the same question. It is the only way to see a server that is late and does not know it.
  async Task CompareNodes(ChainPool pool,ChainReading one){
   int other=1+studyPasses/12%2;var two=await StudyRead(pool,other);if(closing||!one.Ok||!two.Ok)return;SourceWatch a=Source(one.Node,EvidenceOrigin.Chain),b=Source(two.Node,EvidenceOrigin.Chain);double? late=a.BehindOf(b);
   if(!late.HasValue||Math.Abs(late.Value)<SourceWatch.BehindSeconds)return;var slow=late>0?a:b;slow.Behind++;StudyAlert("No atras de outro",pool.Address,pool.Pair,slow.Name,DateTime.UtcNow,Math.Abs(late.Value),one.Price,two.Price,"comparado com "+(late>0?b:a).Name);
  }
  // The quote that the source gave for a held pool.
  void WatchQuote(string key,Token t){
   QuoteWatch w;if(!quoteWatches.TryGetValue(key,out w))return;var s=Source(EvidenceOrigin.Of(t)??"ND",EvidenceOrigin.Of(t));int repeated=w.Repeated;var change=w.See(t);if(w.Repeated>repeated)s.Repeated++;if(change==null)return;
   DiagnosticsLog.Write("estudo_cotacoes","ca,par,preco_fonte,preco_cadeia,diferenca_pct,copia_anterior_durou_s,idade_no_cabecalho_s,idade_real_minima_s",t.Address,t.Pair,t.Price,change.ChainPrice,change.Gap,change.Lasted,change.HeaderAge,change.RealAge);
  }
  // One pass over one held pool, after the pool was read.
  void WatchPool(string key,Position p,ChainReading one,DateTime now){
   QuoteWatch w;if(!quoteWatches.TryGetValue(key,out w))quoteWatches[key]=w=new QuoteWatch();
   Token used;trackedQuotes.TryGetValue(key,out used);if(w.Content==null&&used!=null)w.See(used);
   if(used!=null)Source(EvidenceOrigin.Of(used)??"ND",EvidenceOrigin.Of(used)).Answer((now-w.LastAnswer).TotalSeconds<=10,now,null,(now-used.FirstSeen).TotalSeconds);
   foreach(var a in w.Chain(one,now))StudyAlert(a.What,p.Address,p.EntryPair,a.Source,a.Since,a.Seconds,a.A,a.B,a.Detail);
  }
  Scored ScoreOf(string id,string wallet,string key,Position p,double? tax){Scored s;if(!scored.TryGetValue(id,out s))scored[id]=s=new Scored{Wallet=wallet,Key=key,P=p};if(s.Sale==null){s.Twin=new GuardTwin(p);s.Tax=tax;}return s;}
  void ScoreStep(Scored s,GuardRules rules,ChainPool pool,ChainReading one,GuardVerdict verdict,Token hint,double? known,DateTime now){
   if(s.Twin==null||!s.Tax.HasValue)return;double tax=s.Tax.Value;QuoteWatch w;Token used;trackedQuotes.TryGetValue(s.Key,out used);
   if(s.Sale==null&&quoteWatches.TryGetValue(s.Key,out w)&&ExitGuard.Overdue(used,w.Before,w.Hint)&&s.Twin.Crossing(rules,w.Hint.Price.Value,w.Hint.Liquidity,tax)!=null)s.Score.Hit(ExitScore.Deadline,now,w.Hint.Price.Value,s.Twin.Sell(rules,w.Hint.Price.Value,w.Hint.Liquidity,tax),s.Twin.P.Qty,ExitEstimate.Of(pool,one,s.Twin.P.Qty,rules,tax),EvidenceOrigin.Index);
   if(!one.Ok)return;double? liquidity=one.Liquidity??known;string crossing=s.Twin.Crossing(rules,one.Price.Value,liquidity,tax);bool alarm=hint!=null&&hint.Price>0&&s.Twin.Crossing(rules,hint.Price.Value,hint.Liquidity,tax)!=null;
   // After the agent sold, the pool is only followed to know whether the fall was real. A policy cannot act anymore.
   var acted=s.Sale==null?null:new HashSet<string>(s.Score.Hits.Keys);s.Score.Step(now,crossing,verdict==GuardVerdict.Confirmed||s.Sale!=null&&crossing!=null,alarm,one.Price.Value,s.Twin.Sell(rules,one.Price.Value,liquidity,tax),s.Twin.P.Qty,ExitEstimate.Of(pool,one,s.Twin.P.Qty,rules,tax));
   if(acted!=null)foreach(var x in s.Score.Hits.Keys.Where(x=>!acted.Contains(x)).ToArray())s.Score.Hits.Remove(x);
  }
  static bool Defensive(Trade t){return t.Thesis!=null&&(t.Thesis.Contains("Stop")||t.Thesis.Contains("Trailing")||t.Thesis.Contains("Liquidez"));}
  // Positions that left, falls that ended, and pools that nobody holds anymore.
  void ScoreClose(HashSet<string> live,DateTime now){
   foreach(var x in scored.ToArray()){var s=x.Value;
    if(s.Sale==null&&!live.Contains(x.Key)){
     Book b;var sale=books.TryGetValue(s.Wallet,out b)?b.History.LastOrDefault(h=>h.Side=="Venda virtual"&&(s.P.PositionId!=null?h.PositionId==s.P.PositionId:h.Address==s.P.Address&&h.Time>=s.P.Created)):null;s.Ended=now;
     if(sale==null||s.Twin==null||!s.Score.Open&&!Defensive(sale)){if(s.Score.Open)ScoreWrite(x.Key,s);scored.Remove(x.Key);continue;}
     s.Sale=sale;if(Defensive(sale))s.Score.Hit(ExitScore.Engine,sale.Time.ToUniversalTime(),0,sale.Amount,s.Twin.P.Qty,null,EvidenceOrigin.Index);
    }
    if(s.Sale!=null?s.Score.Judged||(now-s.Ended).TotalSeconds>ExitScore.AfterSale:s.Score.Over(now)){ScoreWrite(x.Key,s);if(s.Sale!=null)scored.Remove(x.Key);else s.Score=new ExitScore();}
   }
  }
  void ScoreWrite(string id,Scored s){
   ChainPool pool;guardPools.TryGetValue(s.Key,out pool);var c=s.Score;string label=c.Real&&s.Sale==null?"Queda real que voltou":c.Real?"Queda real":c.Judged?"Queda nao se confirmou":"Sem leituras suficientes";
   foreach(var name in ExitScore.Policies){PolicyHit h;c.Hits.TryGetValue(name,out h);bool same=h!=null&&s.Sale!=null&&Defensive(s.Sale)&&name!=ExitScore.Engine&&h.Qty==s.Twin.P.Qty;
    DiagnosticsLog.Write("estudo_politicas","posicao,carteira,ca,par,politica,resultado,queda,regra,inicio_na_cadeia_utc,decisao_utc,reacao_s,preco_hipotetico,valor_hipotetico_usd,valor_na_leitura_seguinte_usd,impacto_estimado_pct,execucao,venda_do_agente_utc,venda_do_agente_usd,ganho_sobre_o_agente_usd,ganho_com_atraso_de_uma_leitura_usd,custo_se_a_queda_voltou_usd,evidencias,pool_confirmado",
     id,s.Wallet,s.P.Address,s.P.EntryPair,name,c.Result(name),label,c.Why,c.Started,h==null?(DateTime?)null:h.At,h==null||!c.Started.HasValue?(double?)null:(h.At-c.Started.Value).TotalSeconds,h==null||h.Price<=0?(double?)null:h.Price,h==null?(double?)null:h.Value,h==null?null:h.Next,h==null?null:h.Impact,h==null?null:name==ExitScore.Engine?"Venda virtual registrada":h.State,s.Sale==null?(DateTime?)null:s.Sale.Time.ToUniversalTime(),s.Sale==null?(double?)null:s.Sale.Amount,same?(double?)(h.Value-s.Sale.Amount):null,same&&h.Next.HasValue?(double?)(h.Next.Value-s.Sale.Amount):null,h!=null&&s.Sale==null&&c.Last>0?(double?)(c.Last-h.Value):null,h==null?null:h.Basis,pool==null?null:pool.Factory??pool.Note);
   }
  }
  void StudyReport(DateTime now){
   if(studySince==DateTime.MinValue){studySince=now;return;}double seconds=(now-studySince).TotalSeconds;if(seconds<StudyReportSeconds)return;
   foreach(var s in sources.Values.Where(x=>x.Asked+x.Avoided+x.Repeated>0).OrderBy(x=>x.Name,StringComparer.Ordinal)){DiagnosticsLog.Write("estudo_fontes","fonte,origem,periodo_s,consultas,validas,falhas,evitadas,disponibilidade_pct,atrasadas,paradas,atras_de_outra,respostas_repetidas,latencia_p50_ms,latencia_p95_ms,idade_p50_s,idade_max_s,maior_silencio_s",s.Name,s.Origin,seconds,s.Asked,s.Ok,s.Failed,s.Avoided,s.Available,s.Late,s.Stopped,s.Behind,s.Repeated,s.Ms(.5),s.Ms(.95),s.Age(.5),s.Age(1),s.Silence);s.Reset();}
   int calls=PublicApi.TakeGuardCalls();DiagnosticsLog.Write("estudo_custo","periodo_s,passadas,consultas_do_estudo,consultas_por_minuto,limite_do_estudo_por_minuto,tempo_na_interface_ms,parte_da_interface_pct,passada_mais_longa_ms,pools_acompanhados,posicoes_acompanhadas",seconds,studyPasses,calls,calls*60/seconds,PublicApi.GuardPerMinute,guardClock.Elapsed.TotalMilliseconds,guardClock.Elapsed.TotalSeconds/seconds*100,studyLongest,quoteWatches.Count,scored.Count);
   guardClock.Reset();studyPasses=0;studyLongest=0;studySince=now;
  }
  // Nothing of the study grows with the time that the program stays open.
  void StudyPrune(HashSet<string> keys,DateTime now){
   foreach(var k in quoteWatches.Keys.Where(k=>!keys.Contains(k)).ToArray())quoteWatches.Remove(k);
   foreach(var k in guardPools.Keys.Where(k=>!keys.Contains(k)).ToArray()){guardPools.Remove(k);guardTried.Remove(k);}
   foreach(var k in guardHints.Where(x=>(now-x.Value.Seen).TotalSeconds>120).Select(x=>x.Key).ToArray())guardHints.Remove(k);
   foreach(var k in divergences.Where(x=>(now-x.Value.Last).TotalSeconds>600).Select(x=>x.Key).ToArray())divergences.Remove(k);
  }
 }
}
