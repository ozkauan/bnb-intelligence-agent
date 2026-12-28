using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // Study of a faster confirmation for the exits. Nothing here sells, buys, or changes a quote, a wallet or a limit of the agent.
 // When a quote of uncertain order hints that an open position crossed its stop, the agent waits for the next different answer of the source. The study
 // measures how long that takes and what a priority reading would have done at the same moment, following a copy of the position.

 // The costs and limits in use, read once for each decision.
 public sealed class GuardRules {
  public double Gas=.06,Fee=.8,Slip=1,TakeProfit=30,Stop=20,Trail=12;public bool Dynamic=true;
  // Points before the stop or the trailing in which an uncertain quote already asks for a reading. Only the reading can decide.
  public const double Margin=3;
  // Seconds: how old a reading of the chain may be, and how far apart two HTTP copies must be to say which one is newer.
  public const int ChainAge=15,AgeStep=2;
  // A chain price that differs this much from the quote in use, with the two at rest, belongs to a pool whose price this reading cannot reproduce.
  public const double Compatible=15;
 }

 // A copy of one open position, decided by the same rules of the agent (ExitRules and PaperMath) with the quotes that one policy accepts.
 public sealed class GuardTwin {
  public readonly Position P;public string Why;public DateTime At;public double Price;public bool Closed;
  public GuardTwin(Position p){P=new Position{Address=p.Address,Symbol=p.Symbol,EntryPair=p.EntryPair,EntryDex=p.EntryDex,Strategy=p.Strategy,EntryProfile=p.EntryProfile,MaxMinutes=p.MaxMinutes,Created=p.Created,Qty=p.Qty,Cost=p.Cost,InitialCost=p.InitialCost>0?p.InitialCost:p.Cost,Proceeds=p.Proceeds,PeakPnl=p.PeakPnl,Partial=p.Partial,EntryPrice=p.EntryPrice,EntryLiquidity=p.EntryLiquidity,LastSellTax=p.LastSellTax,PositionId=p.PositionId};}
  public double Sell(GuardRules r,double price,double? liquidity,double tax,double fraction=1){return PaperMath.Sell(P.Qty*fraction*price,r.Gas,r.Fee,r.Slip,tax,liquidity,false);}
  public double Total{get{return P.Proceeds-P.InitialCost;}}
  static bool Defends(string why){return why!=null&&(why.StartsWith("Stop",StringComparison.Ordinal)||why.StartsWith("Trailing",StringComparison.Ordinal)||why.StartsWith("Liquidez",StringComparison.Ordinal));}
  // The defensive exit that this quote would cause, or null. It decides nothing. margin brings the stop and the trailing closer.
  public string Crossing(GuardRules r,double price,double? liquidity,double tax,double margin=0){
   if(Closed||!(price>0)||!(liquidity>0))return null;double all=Sell(r,price,liquidity,tax),net=(all/P.Cost-1)*100;
   string why=ExitRules.Close(P,net,ExitRules.Whole(P,all),liquidity,false,0,double.PositiveInfinity,r.Stop-margin,r.Trail-margin,r.Dynamic);return Defends(why)?why:null;
  }
  // One accepted quote. The steps and their order are the ones of ManageExits.
  public string Take(GuardRules r,double price,double? liquidity,double tax,DateTime now){
   if(Closed||!(price>0)||!(liquidity>0))return null;double all=Sell(r,price,liquidity,tax),net=(all/P.Cost-1)*100,whole=ExitRules.Whole(P,all);
   string why=ExitRules.Close(P,net,whole,liquidity,false,(now-P.Created).TotalMinutes,r.TakeProfit,r.Stop,r.Trail,r.Dynamic);
   if(why!=null){End(all,price,why,now);return why;}
   if(ExitRules.TakePartial(P,net,r.TakeProfit,r.Dynamic)){P.Proceeds+=Sell(r,price,liquidity,tax,.5);P.Partial=true;P.Qty*=.5;P.Cost*=.5;P.PeakPnl=whole;}
   else if(r.Dynamic&&P.Partial&&whole>P.PeakPnl)P.PeakPnl=whole;return null;
  }
  public void End(double received,double price,string why,DateTime now){P.Proceeds+=received;Closed=true;Why=why;At=now;Price=price;}
 }

 // The content of one HTTP answer has a known origin only when the answer says how long it was kept by the cache (header Age). Without the header the
 // copy may be of any age: a second request to the same address, right after, usually brings it.
 public static class HttpOrigin {
  public static DateTime? Of(Token t){return t!=null&&t.CacheAge.HasValue&&t.CacheAge>=0&&t.CacheAge<=600?(DateTime?)t.Seen.AddSeconds(-t.CacheAge.Value):null;}
  // True: b was produced after a. False: before. Null: not known, or too close to say.
  public static bool? Newer(DateTime? b,DateTime? a){if(!b.HasValue||!a.HasValue)return null;double s=(b.Value-a.Value).TotalSeconds;return s>=GuardRules.AgeStep?true:s<=-GuardRules.AgeStep?(bool?)false:null;}
 }

 // Tokens and Paid are the two reserves of a V2 pool, in units of each token, and Root is the square root of their product: trades do not reduce it, only a
 // withdrawal does. Stamp is the time of the block. Avoided: the study chose not to ask, so it says nothing about the server.
 public sealed class ChainReading {public double? Price,Liquidity,Tokens,Paid,Root;public double Age,Usd=1;public long Stamp;public bool Avoided;public string Block,Node,Issue;public double Ms;public bool Ok{get{return Issue==null&&Price>0&&!(Liquidity<=0)&&Age<=GuardRules.ChainAge;}}}
 // What never changes in a pool: which side is the token, what it is paid with, and the decimals. Read once.
 // Factory is filled only when a known factory itself says that this pool is the one of these two tokens. Note explains why it could not.
 public sealed class ChainPool {public const string V2="PancakeSwap V2",V3Name="PancakeSwap V3";public string Address,Pair,Quote,Issue,Factory,Note;public bool First,V3,Bnb;public double TokenUnit,QuoteUnit;public double? Gap;}

 public enum GuardVerdict {Unknown,Confirmed,Denied}
 public static class ExitGuard {
  // The chain reading is only used for a pool whose price it reproduced while nothing was happening.
  public static double? GapOf(double? chain,double? used){return chain>0&&used>0?(double?)((chain.Value/used.Value-1)*100):null;}
  public static bool Comparable(double? gap){return gap.HasValue&&Math.Abs(gap.Value)<=GuardRules.Compatible;}
  // A sale needs two pieces of evidence that do not depend on each other: the pool read on BNB Chain, and either the uncertain quote itself or a second node.
  // The liquidity of a V3 pool cannot be compared with the one of DEX Screener, so the last accepted one (known) stays in its place.
  public static GuardVerdict Judge(GuardTwin twin,GuardRules r,double tax,double? known,Token hint,ChainReading one,ChainReading two){
   if(one==null||!one.Ok)return GuardVerdict.Unknown;if(Cross(twin,r,tax,known,one)==null)return GuardVerdict.Denied;
   if(hint!=null&&hint.Price>0&&twin.Crossing(r,hint.Price.Value,hint.Liquidity,tax)!=null)return GuardVerdict.Confirmed;
   if(two==null||!two.Ok)return GuardVerdict.Unknown;return Cross(twin,r,tax,known,two)!=null?GuardVerdict.Confirmed:GuardVerdict.Unknown;
  }
  static string Cross(GuardTwin twin,GuardRules r,double tax,double? known,ChainReading x){return twin.Crossing(r,x.Price.Value,x.Liquidity??known,tax);}
  // The wait of an uncertain quote has no limit of its own: it ends when the address in use shows other content, or stops answering. A copy normally lives about
  // 30 seconds, so a content in use for longer than this may be stuck. Candidate rule, never used by the agent: two uncertain quotes in a row, both arrived
  // that long after the content in use. It proves nothing about the price itself.
  public const int StuckSeconds=35;
  public static bool Overdue(Token used,Token before,Token hint){return used!=null&&before!=null&&hint!=null&&hint.Seen>before.Seen&&used.FirstSeen!=DateTime.MinValue&&(before.Seen-used.FirstSeen).TotalSeconds>StuckSeconds;}
  // Candidate rule for new entries, only recorded: a possible exit without an answer, or a position without a valid quote for this long.
  public const int BlindSeconds=15;
  public static bool HoldEntries(bool openAlarm,GuardVerdict verdict,double secondsWithoutQuote){return openAlarm&&verdict!=GuardVerdict.Denied||secondsWithoutQuote>BlindSeconds;}
 }

 public static partial class PublicApi {
  // The study never takes what the agent may need:
  // - it has no request to DEX Screener, whose limit belongs to the monitor;
  // - it does not use the first server of BNB Chain of the agent. It reads the one that the agent only asks when another failed, and that publishes its limit;
  // - it has its own connections and at most 60 requests a minute, of about 4 calls each. The published limit is 10,000 in 5 minutes, so even if every call counts
  //   it uses 12% of it (docs.bnbchain.org, JSON-RPC endpoint);
  // - when any server refuses the study, or refuses the agent, all of the study is silent. The refusal may be by address, and then it is the same for the two.
  sealed class GuardClient:TimedClient {protected override WebRequest GetWebRequest(Uri uri){var r=base.GetWebRequest(uri);r.Timeout=4000;r.ConnectionGroupName="estudo-saidas";var h=r as HttpWebRequest;if(h!=null)h.ReadWriteTimeout=4000;return r;}}
  public const int GuardPerMinute=60,GuardRefusedSeconds=300,GuardFailures=3,GuardFailedSeconds=60;
  static LimitPause guardPause=new LimitPause();static readonly Dictionary<string,LimitPause> guardDown=new Dictionary<string,LimitPause>();static readonly Dictionary<string,int> guardFails=new Dictionary<string,int>();
  static readonly Queue<DateTime> guardAsked=new Queue<DateTime>();static int guardCalls;
  internal static void ResetGuard(){guardPause=new LimitPause();lock(guardAsked){guardDown.Clear();guardFails.Clear();guardAsked.Clear();guardCalls=0;}}
  internal static int TakeGuardCalls(){lock(guardAsked){int n=guardCalls;guardCalls=0;return n;}}
  static bool GuardRoom(){lock(guardAsked){var now=DateTime.UtcNow;while(guardAsked.Count>0&&(now-guardAsked.Peek()).TotalSeconds>=60)guardAsked.Dequeue();if(guardAsked.Count>=GuardPerMinute)return false;guardAsked.Enqueue(now);guardCalls++;return true;}}
  // Three failures in a row leave a server alone for a minute.
  static void GuardAnswered(string host,bool ok){lock(guardAsked){int n;guardFails.TryGetValue(host,out n);guardFails[host]=n=ok?0:n+1;if(n<GuardFailures)return;guardFails[host]=0;LimitPause x;if(!guardDown.TryGetValue(host,out x))guardDown[host]=x=new LimitPause();x.Hit(DateTime.UtcNow,GuardFailedSeconds);}}
  static bool GuardUp(string host){LimitPause x;lock(guardAsked)return !guardDown.TryGetValue(host,out x)||x.Ready(DateTime.UtcNow);}
  internal static bool GuardRefused{get{return !guardPause.Ready(DateTime.UtcNow);}}
  sealed class GuardAvoided:Exception {public GuardAvoided(string why):base(why){}}
  static T Guarded<T>(string url,Func<GuardClient,T> ask){
   string host=new Uri(url).Host;var now=DateTime.UtcNow;if(GuardRefused)throw new GuardAvoided("em pausa: uma fonte recusou o estudo");
   if(!Limit(url).Ready(now)||Nodes.Any(n=>!Limit(n).Ready(now)))throw new GuardAvoided("em pausa: uma fonte recusou o agente");
   if(!GuardUp(host))throw new GuardAvoided("fonte com falhas seguidas");if(!GuardRoom())throw new GuardAvoided("limite do proprio estudo");
   try{using(var w=new GuardClient()){w.Encoding=Encoding.UTF8;var value=ask(w);GuardAnswered(host,true);return value;}}
   catch(Exception e){GuardAnswered(host,false);var web=e as WebException;if(web==null)throw;var wait=RetryAfter(web);if(wait.HasValue)guardPause.Hit(DateTime.UtcNow,Math.Max(GuardRefusedSeconds,wait.Value));throw new Exception(DiagnosticsLog.ErrorCode(web));}
  }
  // The results in the order of the requests. A server may also refuse inside a delivered answer: JSON-RPC uses -32005 for a limit.
  static object[] GuardRows(string raw,int count){
   var x=new object[count];foreach(var row in A(Serializer().DeserializeObject(raw))){var error=V(row,"error");if(error!=null&&(I(error,"code")==-32005||Regex.IsMatch(S(error,"message")??"","rate|limit|too many",RegexOptions.IgnoreCase)))guardPause.Hit(DateTime.UtcNow,GuardRefusedSeconds);var id=I(row,"id");if(id>=1&&id<=count)x[id.Value-1]=V(row,"result");}if(x.All(v=>v==null))throw new Exception("resposta sem resultado");return x;
  }
  static object[] GuardBatch(string node,params ReadRequest[] requests){
   for(int i=0;i<requests.Length;i++)requests[i].id=i+1;
   return Guarded(node,w=>{w.Headers[HttpRequestHeader.ContentType]="application/json";return GuardRows(w.UploadString(node,"POST",Serializer().Serialize(requests)),requests.Length);});
  }
  // One word of an answer with several.
  static double? WordAt(object v,int at){string s=v as string;return s==null||s.Length<66+64*at?null:MultiEvidence.UInt256("0x"+s.Substring(2+64*at,64));}
  const string WbnbToken="0xbb4cdb9cbd36b01bd1cbaebf2de08d9173bc095c",UsdtToken="0x55d398326f99059ff775485246999027b3197955";
  // PancakeSwap V2, USDT and WBNB. It only gives the price of BNB in dollars, in the same request.
  const string BnbPool="0x16b9a82891338f9ba80e2d6970fdda79d1eb0dae";
  static readonly HashSet<string> Dollars=new HashSet<string>{UsdtToken,"0x8ac76a51cc950d9822d68b83fe1ad97b32cd580d","0xe9e7cea3dedca5984780bafc599bd69add087d56","0xc5f0f7b66764f6ec8c8dff7ba683102295e16409","0x8d0d000ee44948fc98c9b98a4fa4921476f08b0d"};
  // The factories publish which contract is the pool of two tokens: docs.pancakeswap.finance, V2 and V3.
  static readonly Dictionary<string,string> Factories=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"0xca143ce32fe78f1f7019d7d551a6402fc5350c73",ChainPool.V2},{"0x0bfbcf9fa4f9c56b0f40a671ad40e0805a091865",ChainPool.V3Name}};
  static string Arg(string address){return address.Substring(2).ToLowerInvariant().PadLeft(64,'0');}
  public static ChainPool GuardPool(string ca,string pair,string node=null){node=node??GuardNode(0);
   var p=new ChainPool{Address=ca,Pair=pair};
   try{
    if(!IsAddress(pair))throw new Exception("pool sem contrato proprio");
    var v=GuardBatch(node,Call(pair,"0x0dfe1681","latest"),Call(pair,"0xd21220a7","latest"),Call(pair,"0x0902f1ac","latest"),Call(pair,"0x3850c7bd","latest"),Call(ca,"0x313ce567","latest"),Call(pair,"0xc45a0155","latest"),Call(pair,"0xddca3f43","latest"));
    string a=MultiEvidence.WordAddress(v[0]),b=MultiEvidence.WordAddress(v[1]);p.First=string.Equals(a,ca,StringComparison.OrdinalIgnoreCase);if(a==null||b==null||p.First==string.Equals(b,ca,StringComparison.OrdinalIgnoreCase))throw new Exception("tokens do pool nao conferem");
    p.Quote=p.First?b:a;p.Bnb=p.Quote==WbnbToken;if(!p.Bnb&&!Dollars.Contains(p.Quote))throw new Exception("pool pago em token sem referencia de valor");
    p.V3=!WordAt(v[2],1).HasValue;if(p.V3&&!WordAt(v[3],0).HasValue)throw new Exception("tipo de pool nao suportado");
    string maker=MultiEvidence.WordAddress(v[5]),kind;double? fee=WordAt(v[6],0);var more=new List<ReadRequest>{Call(p.Quote,"0x313ce567","latest")};
    if(maker==null||!Factories.TryGetValue(maker,out kind)||(kind==ChainPool.V3Name)!=p.V3||p.V3&&!(fee<16777216)){kind=null;p.Note=maker==null?"fabrica ND":"fabrica desconhecida";}
    else more.Add(Call(maker,(p.V3?"0x1698ee82":"0xe6a43905")+Arg(ca)+Arg(p.Quote)+(p.V3?((long)fee.Value).ToString("x").PadLeft(64,'0'):""),"latest"));
    var units=GuardBatch(node,more.ToArray());
    if(kind!=null){string official=MultiEvidence.WordAddress(units[1]);if(official==null)p.Note="fabrica sem resposta";else if(!string.Equals(official,pair,StringComparison.OrdinalIgnoreCase))throw new Exception("a fabrica "+kind+" nao reconhece este pool");else p.Factory=kind;}
    double? dt=MultiEvidence.UInt256(v[4]),dq=MultiEvidence.UInt256(units[0]);if(!(dt<=36)||!(dq<=36))throw new Exception("casas decimais ND");
    p.TokenUnit=Math.Pow(10,dt.Value);p.QuoteUnit=Math.Pow(10,dq.Value);
   }catch(Exception e){p.Issue=e.Message;}return p;
  }
  // Price and liquidity of the exact pool, in one request. The age compares the block with the clock of the node's own answer, not with the clock of this
  // computer, which may be wrong by minutes.
  public static ChainReading GuardRead(ChainPool p,string node=null){node=node??GuardNode(0);
   var r=new ChainReading{Node=new Uri(node).Host};var sw=Stopwatch.StartNew();
   try{
    if(p.Issue!=null)throw new Exception(p.Issue);DateTime? server=null;
    var ask=new List<ReadRequest>{Req("eth_getBlockByNumber","latest",false),Call(p.Pair,p.V3?"0x3850c7bd":"0x0902f1ac","latest"),Call(p.Quote,"0x70a08231"+p.Pair.Substring(2).ToLowerInvariant().PadLeft(64,'0'),"latest")};if(p.Bnb)ask.Add(Call(BnbPool,"0x0902f1ac","latest"));
    for(int i=0;i<ask.Count;i++)ask[i].id=i+1;
    var v=Guarded(node,w=>{w.Headers[HttpRequestHeader.ContentType]="application/json";string raw=w.UploadString(node,"POST",Serializer().Serialize(ask));DateTime d;if(DateTime.TryParse(w.ResponseHeaders["Date"],Inv,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out d))server=d;return GuardRows(raw,ask.Count);});
    string stamp=S(v[0],"timestamp");r.Block=S(v[0],"number");if(stamp==null||!Regex.IsMatch(stamp,@"^0x[0-9a-fA-F]{1,9}$"))throw new Exception("bloco sem hora");if(!server.HasValue)throw new Exception("resposta sem hora do servidor");
    r.Stamp=Convert.ToInt64(stamp.Substring(2),16);r.Age=Math.Max(0,(server.Value-new DateTime(1970,1,1).AddSeconds(r.Stamp)).TotalSeconds);if(r.Age>GuardRules.ChainAge)throw new Exception("no atrasado "+r.Age.ToString("0",Inv)+" s");
    double usd=1;if(p.Bnb){double? dollars=WordAt(v[3],0),bnb=WordAt(v[3],1);if(!(dollars>0)||!(bnb>0))throw new Exception("preco do BNB ND");usd=dollars.Value/bnb.Value;}
    double? held=MultiEvidence.UInt256(v[2]);if(!held.HasValue)throw new Exception("saldo do pool ND");
    if(p.V3){double? root=WordAt(v[1],0);if(!(root>0))throw new Exception("preco do pool ND");double ratio=Math.Pow(root.Value/Math.Pow(2,96),2);r.Price=(p.First?ratio:1/ratio)*p.TokenUnit/p.QuoteUnit*usd;}
    else{double? x=WordAt(v[1],p.First?0:1),y=WordAt(v[1],p.First?1:0);if(!(x>0)||!(y>0))throw new Exception("reservas do pool ND");r.Price=y.Value/p.QuoteUnit/(x.Value/p.TokenUnit)*usd;held=y;r.Tokens=x.Value/p.TokenUnit;r.Paid=y.Value/p.QuoteUnit;r.Root=Math.Sqrt(r.Tokens.Value*r.Paid.Value);}r.Usd=usd;
    r.Liquidity=p.V3?(double?)null:2*held.Value/p.QuoteUnit*usd;if(p.V3&&!(held>0))r.Liquidity=0;
   }catch(Exception e){r.Avoided=e is GuardAvoided;r.Issue=e.Message;r.Price=r.Liquidity=r.Tokens=r.Paid=r.Root=null;}r.Ms=sw.Elapsed.TotalMilliseconds;return r;
  }
  // First the spare server of the agent, then its second one, which only confirms a fall and is compared once a minute.
  internal static string GuardNode(int i){return Nodes[i==0?2:1];}
 }

 // The study inside the program, off until Kauan turns it on. After each pass of the monitor it reads the pools of the open positions on BNB Chain and
 // writes what a priority confirmation would have seen, beside what the agent really did. It never touches a quote, a wallet, a queue or a limit.
 public partial class MainForm {
  sealed class GuardCase {public string Wallet,Key,Kind,Basis;public int Origins;public Position P;public double Tax;public DateTime Hinted,Confirmed,Denied;public double Value,Price;public double? UsedPrice;public double Ms;}
  // The last uncertain quote of each pool, kept only for this study.
  readonly Dictionary<string,Token> guardHints=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,ChainPool> guardPools=new Dictionary<string,ChainPool>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,DateTime> guardTried=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,GuardCase> guardCases=new Dictionary<string,GuardCase>(StringComparer.Ordinal);bool studying;internal int GuardReads;internal Task exitStudy;
  internal const int GuardPools=3;const string GuardHeader="evento,carteira,ca,par,token,origem_do_alerta,alerta_utc,confirmado_utc,espera_ate_confirmar_s,preco_em_uso,preco_cadeia,no,bloco,latencia_ms,valor_na_confirmacao_usd,venda_do_agente_utc,valor_do_agente_usd,espera_do_agente_s,impacto_da_espera_usd,novas_entradas_suspensas,detalhe,evidencias,origens_independentes";
  static string GuardId(string wallet,Position p){return wallet+"|"+(p.PositionId??p.Address+p.Created.Ticks);}
  // How long the source kept two different contents for one pool. Only the ones that outlive a normal copy are written.
  sealed class Divergence {public DateTime First,Last;public double Price;public bool Told;}
  readonly Dictionary<string,Divergence> divergences=new Dictionary<string,Divergence>(StringComparer.OrdinalIgnoreCase);
  void HintExits(IEnumerable<Token> rows){
   foreach(var t in rows){
    string key=ObservationResearch.Key(t);WatchQuote(key,t);Divergence d;bool known=divergences.TryGetValue(key,out d);
    if(t.Photo==Photo.Unsure&&t.Price>0){
     guardHints[key]=t;if(!known||(t.Seen-d.Last).TotalSeconds>90)divergences[key]=d=new Divergence{First=t.Seen,Price=t.Price.Value};d.Last=t.Seen;
     if(!d.Told&&(t.Seen-d.First).TotalSeconds>=60){d.Told=true;DivergenceWrite("Aberta ha 60 s ou mais",t,d);}
    }else if(t.Photo==Photo.New){guardHints.Remove(key);if(known){divergences.Remove(key);if((t.Seen-d.First).TotalSeconds>ExitGuard.StuckSeconds)DivergenceWrite("Encerrada",t,d);}}
   }
  }
  void DivergenceWrite(string what,Token t,Divergence d){Token used;trackedQuotes.TryGetValue(ObservationResearch.Key(t),out used);DiagnosticsLog.Write("estudo_divergencias","evento,ca,par,inicio_utc,duracao_s,preco_incerto_inicial,preco_agora,preco_em_uso,em_uso_desde_utc",what,t.Address,t.Pair,d.First,(t.Seen-d.First).TotalSeconds,d.Price,t.Price,used==null?null:used.Price,used==null?(DateTime?)null:used.FirstSeen);}
  void GuardWrite(string what,string wallet,Position p,GuardCase c,ChainReading one,string detail,Trade sale=null){
   var hint=c==null||c.Hinted==DateTime.MinValue?(DateTime?)null:c.Hinted;var at=c==null?(DateTime?)null:c.Confirmed;DateTime? sold=sale==null?(DateTime?)null:sale.Time.ToUniversalTime();
   DiagnosticsLog.Write("estudo_saidas",GuardHeader,what,wallet,p.Address,p.EntryPair,p.Symbol,c==null?null:c.Kind,hint,at,hint.HasValue&&at.HasValue?(double?)(at.Value-hint.Value).TotalSeconds:null,c==null?null:c.UsedPrice,c!=null?c.Price:one==null?null:one.Price,one==null?null:one.Node,one==null?null:one.Block,one==null?null:(double?)one.Ms,c==null?null:(double?)c.Value,sold,sale==null?null:(double?)sale.Amount,sold.HasValue&&at.HasValue?(double?)(sold.Value-at.Value).TotalSeconds:null,sale!=null&&c!=null?(double?)(sale.Amount-c.Value):null,what=="Confirmado"||what=="Sem confirmacao"?"Sim, se a regra estivesse ligada":"",detail,c==null?null:c.Basis,c==null?(int?)null:c.Origins);
  }
  // The study has its own timer and listens to the quotes when they are recorded, so no file of decisions knows that it exists.
  // Only the flows that the agent accepts quotes from are heard. The follow-up of Shadow judges its quotes apart.
  static readonly HashSet<string> StudyFlows=new HashSet<string>{"Monitor","Scanner","Revalidacao pos auditoria","Ordem manual","Recuperação de posição"};const int InboxLimit=3000;
  readonly List<Token> inbox=new List<Token>();Action<Token,string> listener;DateTime studiedPass,studiedAt;System.Windows.Forms.Timer studyTimer;
  void Hear(Token t,string flow){if(StudyFlows.Contains(flow))lock(inbox)if(inbox.Count<InboxLimit)inbox.Add(t);}
  Toggle StudyOption(){if(studyTimer==null)StartStudy();return PrefToggle("Estudo das saídas (só mede, não vende)",()=>Prefs.ExitStudy,on=>Prefs.ExitStudy=on);}
  void StartStudy(){studyTimer=new System.Windows.Forms.Timer{Interval=500};studyTimer.Tick+=delegate{Guard("Estudo das saidas",()=>ExitStudyTick());};studyTimer.Start();Disposed+=delegate{studyTimer.Dispose();StopHearing();};}
  void StopHearing(){if(listener!=null&&DiagnosticsLog.QuoteSeen==listener)DiagnosticsLog.QuoteSeen=null;listener=null;lock(inbox)inbox.Clear();}
  internal void ExitStudyTick(bool now=false){
   if(!Prefs.ExitStudy||closing){if(listener!=null)StopHearing();return;}
   if(listener==null){listener=Hear;DiagnosticsLog.QuoteSeen=listener;}
   Token[] rows;lock(inbox){rows=inbox.ToArray();inbox.Clear();}if(rows.Length>0){bool running=guardClock.IsRunning;guardClock.Start();try{HintExits(rows);}finally{if(!running)guardClock.Stop();}}
   // After each pass of the monitor, or every 6 seconds when it does not finish. A confirmation of the agent on chain goes first.
   if(monitoring||confirming||studying||!now&&studiedPass==lastMonitor&&DateTime.UtcNow-studiedAt<TimeSpan.FromSeconds(6))return;studiedPass=lastMonitor;studiedAt=DateTime.UtcNow;exitStudy=StudyExits();
  }
  async Task StudyExits(){
   if(!Prefs.ExitStudy||studying||closing||storageFault)return;studying=true;guardClock.Start();var pass=Stopwatch.StartNew();
   try{
    var held=books.SelectMany(b=>b.Value.Positions.Select(p=>new{Wallet=b.Key,P=p})).Where(x=>PublicApi.IsAddress(x.P.EntryPair)).ToArray();
    // A position that the agent just sold stays here for some seconds, only to know whether its fall was real.
    ScoreClose(new HashSet<string>(held.Select(x=>GuardId(x.Wallet,x.P))),DateTime.UtcNow);var watched=held.Concat(scored.Values.Where(s=>s.Sale!=null).Select(s=>new{Wallet=s.Wallet,P=s.P})).ToArray();
    StudyPrune(new HashSet<string>(watched.Select(x=>ObservationResearch.Key(x.P.Address,x.P.EntryPair,x.P.EntryDex)),StringComparer.OrdinalIgnoreCase),DateTime.UtcNow);bool lead=true;
    foreach(var id in guardCases.Keys.Where(id=>!held.Any(x=>GuardId(x.Wallet,x.P)==id)).ToArray()){var c=guardCases[id];guardCases.Remove(id);GuardClosed(c);}
    var rules=new GuardRules{Gas=(double)gas.Value,Fee=(double)fee.Value,Slip=(double)slip.Value,TakeProfit=(double)autoTP.Value,Stop=(double)autoSL.Value,Trail=(double)trailGap.Value,Dynamic=dynamicExit.Checked};
    foreach(var group in watched.GroupBy(x=>ObservationResearch.Key(x.P.Address,x.P.EntryPair,x.P.EntryDex),StringComparer.OrdinalIgnoreCase).Take(GuardPools).ToArray()){
     string key=group.Key;var first=group.First().P;ChainPool pool;
     if(!guardPools.TryGetValue(key,out pool)||pool.Issue!=null&&GuardDue(key)){pool=await Away(()=>PublicApi.GuardPool(first.Address,first.EntryPair));if(closing)return;guardPools[key]=pool;guardTried[key]=DateTime.UtcNow;GuardWrite(pool.Issue!=null?"Pool sem leitura":pool.Factory!=null?"Pool confirmado na fabrica":"Pool sem confirmacao da fabrica",group.First().Wallet,first,null,null,pool.Issue??pool.Factory??pool.Note);}
     if(pool.Issue!=null)continue;
     Token used;trackedQuotes.TryGetValue(key,out used);Token hint;guardHints.TryGetValue(key,out hint);if(hint!=null&&DateTime.UtcNow-hint.Seen>TimeSpan.FromSeconds(60))hint=null;
     var one=await StudyRead(pool,0);if(closing)return;if(lead&&studyPasses%12==11){await CompareNodes(pool,one);if(closing)return;}lead=false;
     if(!ExitGuard.Comparable(pool.Gap)){if(!pool.Gap.HasValue||GuardDue(key)){guardTried[key]=DateTime.UtcNow;pool.Gap=one.Ok&&Timely(used,15)?ExitGuard.GapOf(one.Price,used.Price):null;if(pool.Gap.HasValue)GuardWrite(ExitGuard.Comparable(pool.Gap)?"Pool comparado":"Pool nao comparavel",group.First().Wallet,first,null,one,"diferenca "+pool.Gap.Value.ToString("0.00",CultureInfo.InvariantCulture)+"%");}continue;}
     WatchPool(key,first,one,DateTime.UtcNow);
     ChainReading two=null;
     foreach(var x in group){
      string id=GuardId(x.Wallet,x.P);GuardCase open;guardCases.TryGetValue(id,out open);double? tax=x.P.LastSellTax;Token current;if(!tax.HasValue&&tokens.TryGetValue(x.P.Address,out current))tax=current.EffectiveSellTax;var score=ScoreOf(id,x.Wallet,key,x.P,tax);if(!(tax=score.Tax).HasValue)continue; // unknown tax: no value is invented
      var twin=score.Twin;double? known=used==null?null:used.Liquidity;var verdict=ExitGuard.Judge(twin,rules,tax.Value,known,hint,one,two);
      if(verdict==GuardVerdict.Unknown&&one.Ok&&two==null){two=await StudyRead(pool,1);if(closing)return;verdict=ExitGuard.Judge(twin,rules,tax.Value,known,hint,one,two);}
      ScoreStep(score,rules,pool,one,verdict,hint,known,DateTime.UtcNow);if(score.Sale!=null)continue;
      bool near=hint!=null&&twin.Crossing(rules,hint.Price.Value,hint.Liquidity,tax.Value,GuardRules.Margin)!=null;
      bool other=hint!=null&&twin.Crossing(rules,hint.Price.Value,hint.Liquidity,tax.Value)!=null; // the uncertain quote is a second origin only when it crosses too
      if(verdict==GuardVerdict.Confirmed&&open==null){
       var c=new GuardCase{Wallet=x.Wallet,Key=key,P=x.P,Kind=near?"Cotacao de ordem incerta":Timely(used,15)?"Leitura da BNB Chain":"Fonte sem resposta",Tax=tax.Value,Hinted=near?hint.Seen:DateTime.MinValue,Confirmed=DateTime.UtcNow,Price=one.Price.Value,Value=twin.Sell(rules,one.Price.Value,one.Liquidity??known,tax.Value),UsedPrice=used==null?null:used.Price,Ms=one.Ms,Origins=other?EvidenceOrigin.Independent(EvidenceOrigin.Index,EvidenceOrigin.Chain):EvidenceOrigin.Independent(EvidenceOrigin.Chain,EvidenceOrigin.Chain),Basis=other?EvidenceOrigin.Index+" + "+EvidenceOrigin.Chain:EvidenceOrigin.Chain+", 2 servidores"};
       if(books[x.Wallet].Positions.Contains(x.P)){guardCases[id]=c;GuardWrite("Confirmado",x.Wallet,x.P,c,one,twin.Crossing(rules,one.Price.Value,one.Liquidity??known,tax.Value));}
      }else if(open!=null&&verdict==GuardVerdict.Denied){
       if(open.Denied==DateTime.MinValue)open.Denied=DateTime.UtcNow;else if(DateTime.UtcNow-open.Denied>TimeSpan.FromSeconds(60)){guardCases.Remove(id);GuardWrite("Queda que voltou",x.Wallet,x.P,open,one,"60 s fora da regra de saida, e o agente nao vendeu");}
      }else{if(open!=null)open.Denied=DateTime.MinValue;if(open==null&&near)GuardWrite(verdict==GuardVerdict.Denied?"Alerta negado":"Sem confirmacao",x.Wallet,x.P,null,one,one.Issue);}
     }
    }
   }catch(Exception e){Log("Estudo das saidas: "+e.Message);}finally{studying=false;studyPasses++;studyLongest=Math.Max(studyLongest,pass.Elapsed.TotalMilliseconds);if(!closing)StudyReport(DateTime.UtcNow);guardClock.Stop();}
  }
  bool GuardDue(string key){DateTime at;return !guardTried.TryGetValue(key,out at)||DateTime.UtcNow-at>TimeSpan.FromSeconds(60);}
  // The position left the wallet: what the agent received against what the reading said when it confirmed.
  void GuardClosed(GuardCase c){Book b;var sale=books.TryGetValue(c.Wallet,out b)?b.History.LastOrDefault(h=>h.Side=="Venda virtual"&&h.Address==c.P.Address&&h.Time.ToUniversalTime()>=c.Confirmed.AddSeconds(-1)):null;GuardWrite(sale==null?"Encerrado sem venda":"Agente vendeu",c.Wallet,c.P,c,null,sale==null?null:sale.Thesis,sale);}
 }
}
