using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // A quote as it arrived, copied. The judgement of the engine about it comes a little later, so the live object is only used for that.
 public sealed class QuoteSight {public AssetKey Asset;public string Flow,Source;public DateTime At;public double Clock;public double? Price,Liquidity;public Token Live;public Photo Photo;public bool Held;}

 // One suspicion that the liquidity went away, from the first sign to the end. The times are of this program; the ones of the chain are kept apart.
 // What one operator says is evidence, never a conclusion. Only two different operators that agree confirm or deny, and that is the only state that is written as proven.
 public sealed class CollapseCase {
  public const string Open="em verificação",OneFell="queda vista por um operador",OneCalm="sem queda em um operador",OneMiddle="valor intermediário em um operador",
   Confirmed="colapso confirmado",Strong="queda forte confirmada",Denied="negado pela cadeia",Unclear="inconclusivo",Split="operadores discordam",Partial="confirmação incompleta",Unverified="impossível verificar";
  // What one reading says by itself.
  public const string Gone="colapso",Fell="queda forte",Middle="intermediário",Calm="sem queda";
  public const string Withdrawn="liquidez retirada",Sold="venda, sem retirada de LP",Inferred="inferida pelas reservas",ByEvent="comprovada por evento",NoEvent="inferida; sem evento de retirada no período lido",SmallEvent="inferida; o evento encontrado é menor que a queda";
  public string Id,Address,Pair,Dex,Kind,Flow,Source,Verdict=Open,Why,Cause,CauseProof,Nodes,First,Second,FirstNode,SecondNode,EngineReason,Exit="desconhecida",ExitWhy,ExitNode;public DateTime Suspected;public DateTime? Closed;public bool Held,Refused,PriceStopped,Resumed,Recovered,Announced;
  // By the clock of the computer: when the first operator said it, when the second one agreed, when the source showed the liquidity again, and when the present state became known.
  public DateTime? FirstUtc,ConfirmedUtc,RecoveredUtc,KnownUtc,CauseUtc;
  public double? Price,Liquidity,RefPrice,RefLiquidity,ChainLiquidity,Unit,FirstReadS,ConfirmS,EngineS,EventS,ExitValue,ExitBefore;public long? Block,SecondBlock,EventBlock;public DateTime? BlockAt,SecondBlockAt;public int Attempts,Misses,LateTries,Confirmations,OriginTries;public double NextTry;
  // Which reading gave the estimate of the exit. It may be the first or the second operator, each one at its own block.
  public long? ExitBlock;public DateTime? ExitBlockAt;
  internal double Clock; // the counter of this session. Not saved: another session has another counter
  [ScriptIgnore] public AssetKey Asset{get{return new AssetKey(Address,Pair,Dex);}}
  [ScriptIgnore] public bool Real{get{return Confirmations==2&&(Verdict==Confirmed||Verdict==Strong);}}
  [ScriptIgnore] public bool Waits{get{return Verdict==Partial&&LateTries<CollapseCheck.MostLate;}} // the second operator is still asked now and then
  internal static bool Falls(string said){return said==Gone||said==Fell;}
 }

 // Listens to every quote that arrives, also the ones that the engine refused, and never asks anything. It only says: this looks like the liquidity went away.
 public sealed class LiquidityWatch {
  public const string Rules="vigia-3";public const double Gone=.10,Fallen=.50,Withdrawn=.60,StillPrice=.15,Whole=.70,Least=1000,SilentSeconds=45,Memory=600,CoolSeconds=300;public const int MostPools=4000;
  sealed class Mark {public double Clock,Liquidity,Price;public string Origin;}
  sealed class Pool {public AssetKey Asset;public readonly List<Mark> Marks=new List<Mark>();public double Last,Quiet=double.NegativeInfinity;public bool Silent;}
  readonly Dictionary<string,Pool> pools=new Dictionary<string,Pool>(StringComparer.Ordinal);double lastMonitor=double.NegativeInfinity,pruned;public int Count{get{return pools.Count;}}
  static double Median(IEnumerable<double> v){var a=v.OrderBy(x=>x).ToArray();return a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2;}
  // Trades keep the product of the two sides, so the root of the product only falls when somebody takes liquidity out. From an index it can only be estimated.
  static double Root(double liquidity,double price){return liquidity/Math.Sqrt(price);}
  static string Origin(string source){return EvidenceOrigin.Of(new Token{Source=source})??"";}
  public void Rest(AssetKey a,double clock){Pool p;if(pools.TryGetValue(a.ToString(),out p))p.Quiet=clock+CoolSeconds;}

  // A new suspicion, or null. Refused = the engine did not accept this quote, which is exactly when the engine still sees the old price.
  public CollapseCase See(QuoteSight q){
   Prune(q.Clock);if(q.Flow=="Monitor")lastMonitor=Math.Max(lastMonitor,q.Clock);if(q.Photo==Photo.Older||!q.Liquidity.HasValue)return null; // an old copy says nothing about now
   string key=q.Asset.ToString();Pool p;if(!pools.TryGetValue(key,out p))pools[key]=p=new Pool{Asset=q.Asset};p.Last=Math.Max(p.Last,q.Clock);p.Silent=false;string origin=Origin(q.Source);
   var past=p.Marks.Where(m=>q.Clock-m.Clock<=Memory).ToArray();var last=past.Skip(Math.Max(0,past.Length-5)).ToArray();CollapseCase found=null;
   if(last.Length>0){
    double was=Median(last.Select(m=>m.Liquidity)),price=Median(last.Select(m=>m.Price)),now=q.Liquidity.Value;bool still=q.Price>0&&Math.Abs(q.Price.Value/last[last.Length-1].Price-1)<=StillPrice;string kind=null;
    if(was>=Least){
     var other=last.LastOrDefault(m=>m.Origin!=origin&&q.Clock-m.Clock<=60);
     if(now<=was*Gone)kind=still?"liquidez sumiu com o preço parado":"liquidez sumiu";
     else if(now<=was*Fallen&&q.Price>0&&Root(now,q.Price.Value)<=Root(was,price)*Withdrawn)kind=other!=null&&!last.Any(m=>m.Origin==origin)?"fontes divergem na liquidez":still?"liquidez retirada com o preço parado":"liquidez retirada";
    }
    if(kind!=null&&q.Clock>=p.Quiet)found=New(q.Asset,kind,q.At,q.Clock,q.Held,was,last[last.Length-1].Price,q);
   }
   // The reference is made only of quotes that the engine would believe. A refused one can raise a suspicion, and never becomes the normal of the pool.
   if(found==null&&q.Photo!=Photo.Unsure&&q.Liquidity>0&&q.Price>0){p.Marks.Add(new Mark{Clock=q.Clock,Liquidity=q.Liquidity.Value,Price=q.Price.Value,Origin=origin});if(p.Marks.Count>12)p.Marks.RemoveAt(0);}
   return found;
  }
  static CollapseCase New(AssetKey a,string kind,DateTime at,double clock,bool held,double was,double wasPrice,QuoteSight q){
   return new CollapseCase{Id=Guid.NewGuid().ToString("N").Substring(0,12),Address=a.Address,Pair=a.Pair,Dex=a.Dex,Kind=kind,Suspected=at,Clock=clock,NextTry=clock,Held=held,RefLiquidity=was,RefPrice=wasPrice,Flow=q==null?null:q.Flow,Source=q==null?null:q.Source,Refused=q!=null&&q.Photo==Photo.Unsure,PriceStopped=q!=null&&q.Price>0&&Math.Abs(q.Price.Value/wasPrice-1)<=StillPrice,Price=q==null?null:q.Price,Liquidity=q==null?null:q.Liquidity};
  }
  // A pool with an open position that the source stopped answering, while the same source keeps answering for others.
  public List<CollapseCase> Missing(IEnumerable<AssetKey> held,DateTime at,double clock){
   var list=new List<CollapseCase>();if(clock-lastMonitor>15)return list; // the whole source is out: it is a failure of the network, not of a pool
   foreach(var a in held){Pool p;if(!pools.TryGetValue(a.ToString(),out p)||p.Silent||p.Marks.Count==0||clock-p.Last<SilentSeconds||clock<p.Quiet)continue;var m=p.Marks.Skip(Math.Max(0,p.Marks.Count-5)).ToArray();double was=Median(m.Select(x=>x.Liquidity));if(was<Least)continue;p.Silent=true;list.Add(New(a,"pool sumiu da fonte",at,clock,true,was,m[m.Length-1].Price,null));}
   return list;
  }
  public bool Back(CollapseCase c,QuoteSight q){return q.Asset.Equals(c.Asset)&&q.Photo!=Photo.Older&&q.Photo!=Photo.Unsure&&q.Liquidity>=c.RefLiquidity*Whole;}
  void Prune(double clock){if(clock-pruned<60&&pools.Count<MostPools)return;pruned=clock;foreach(var k in pools.Where(x=>clock-x.Value.Last>Memory*2).Select(x=>x.Key).ToArray())pools.Remove(k);if(pools.Count>=MostPools)foreach(var k in pools.OrderBy(x=>x.Value.Last).Take(MostPools/4).Select(x=>x.Key).ToArray())pools.Remove(k);}
 }

 // What the pool had on the chain at one block.
 public sealed class PoolState {public AskIssue Issue;public string Why,Node;public long? Block;public ChainStamp Stamp;public double? Tokens,Paid,Unit,Liquidity,Root;public bool Ok{get{return Issue==AskIssue.None;}}}

 public static class CollapseCheck {
  public const double LateSeconds=15,Fee=.0025,Gas=.06;static readonly double[] Waits={2,3,5,10,20,40};static readonly double[] LateWaits={120,300,600};public const int MostAttempts=6,OriginMost=3,MostLate=3;public const double OriginWait=10;
  public static double Wait(int attempt){return Waits[Math.Min(Waits.Length-1,Math.Max(0,attempt-1))];}
  static double LateWait(int tries){return LateWaits[Math.Min(LateWaits.Length-1,tries)];}
  public static PoolState Read(AssetKey a,StudyPriority priority,bool other){
   var p=PoolReader.Of(a,Studies.Emergency,priority);var s=new PoolState();if(!p.Ok){s.Issue=p.Issue!=null?AskIssue.Unsupported:p.Fault;s.Why=p.Reason;return s;}
   // The fewest questions possible: this is the reading that cannot wait.
   var asks=new List<ChainAsk>{ChainAsk.Call(p.Pair,p.Concentrated?"0x3850c7bd":"0x0902f1ac")};if(p.Concentrated){asks.Add(ChainAsk.Call(p.Address,"0x70a08231"+ChainWord.Pad(p.Pair)));asks.Add(ChainAsk.Call(p.Quote,"0x70a08231"+ChainWord.Pad(p.Pair)));}if(p.Bnb)asks.Add(PoolReader.UnitAsk);
   var r=SpareChain.Now.Read(new ChainRequest{Study=Studies.Emergency,Priority=priority,Other=other,Asks=asks.ToArray()});s.Node=r.Node;s.Block=r.Block;s.Stamp=r.Stamp;if(!r.Ok){s.Issue=r.Issue;s.Why=r.Why;return s;}BlockPace.See(r);var v=r.Values;
   s.Unit=PoolReader.Unit(p,p.Bnb?PoolReader.At(v,asks.Count-1):null);double? t=p.Concentrated?ChainWord.Number(PoolReader.At(v,1)):ChainWord.Number(PoolReader.At(v,0),p.First?0:1),q=p.Concentrated?ChainWord.Number(PoolReader.At(v,2)):ChainWord.Number(PoolReader.At(v,0),p.First?1:0);
   if(!t.HasValue||!q.HasValue){s.Issue=AskIssue.Transient;s.Why="reservas sem resposta";return s;}
   // Without a time that can be believed, the answer neither confirms nor denies.
   if(!BlockPace.Timely(s.Stamp)){s.Issue=AskIssue.Transient;s.Why=s.Stamp!=null&&s.Stamp.Age.HasValue?"horário do bloco no futuro":"idade do bloco desconhecida";return s;}
   if(s.Stamp.Age>LateSeconds){s.Issue=AskIssue.NotYet;s.Why="nó atrasado "+s.Stamp.Age.Value.ToString("0",CultureInfo.InvariantCulture)+" s";return s;}
   s.Tokens=t.Value/p.TokenUnit;s.Paid=q.Value/p.QuoteUnit;if(!s.Unit.HasValue)return s;
   if(!p.Concentrated){s.Liquidity=2*s.Paid*s.Unit;s.Root=Math.Sqrt(s.Tokens.Value*s.Paid.Value);return s;}
   double? root=ChainWord.Number(PoolReader.At(v,0));if(root>0){double ratio=Math.Pow(root.Value/Math.Pow(2,96),2),price=(p.First?ratio:1/ratio)*p.TokenUnit/p.QuoteUnit;s.Liquidity=(s.Paid+s.Tokens*price)*s.Unit;}else if(s.Paid==0)s.Liquidity=0;return s;
  }
  static string Finding(double share){return share<=LiquidityWatch.Gone?CollapseCase.Gone:share<=LiquidityWatch.Fallen?CollapseCase.Fell:share>=LiquidityWatch.Whole?CollapseCase.Calm:CollapseCase.Middle;}
  // One reading of the chain, applied to the suspicion. True = there is nothing else to ask now. A Partial one may still be completed later.
  public static bool Apply(CollapseCase c,PoolState s,double clock,double qty,DateTime? at=null){
   DateTime now=at??DateTime.UtcNow;c.Attempts++;bool late=c.Verdict==CollapseCase.Partial,second=c.Confirmations>0;double took=clock-c.Clock;
   string no=!s.Ok?s.Why??"sem resposta":!s.Liquidity.HasValue||!(c.RefLiquidity>0)?"sem referência de valor para comparar":null,said=no==null?Finding(s.Liquidity.Value/c.RefLiquidity.Value):null;
   // "Nothing happened" is only believed about a block that is not older than the suspicion, and the second operator must have reached the block of the first one.
   if(no==null&&said==CollapseCase.Calm&&s.Stamp!=null&&s.Stamp.Age>Math.Max(0,took)+BlockPace.Early)no="o bloco lido é anterior ao alerta";
   if(no==null&&second&&(string.IsNullOrEmpty(s.Node)||string.IsNullOrEmpty(c.FirstNode)||string.Equals(s.Node,c.FirstNode,StringComparison.OrdinalIgnoreCase)))no="a segunda resposta não veio de outro operador";
   if(no==null&&second&&s.Block<c.Block&&said!=c.First)no="o segundo operador ainda não chegou ao bloco do primeiro";
   if(no!=null){
    c.Why=no;if(late){c.LateTries++;c.NextTry=clock+LateWait(c.LateTries);return !c.Waits;}bool last=++c.Misses>=MostAttempts;
    if(second){if(last){c.Why="o segundo operador não respondeu: "+no;if(CollapseCase.Falls(c.First)){State(c,CollapseCase.Partial,now);c.NextTry=clock+LateWait(0);Forget(c,"só um operador respondeu");}return true;}}
    else if(last||s.Ok&&!s.Liquidity.HasValue||!(c.RefLiquidity>0)||s.Issue==AskIssue.Unsupported||s.Issue==AskIssue.BadRequest){State(c,CollapseCase.Unverified,now);return true;}
    c.NextTry=clock+Wait(c.Misses);return false;
   }
   c.Misses=0;c.Why=null;c.ChainLiquidity=s.Liquidity;DateTime? blockAt=s.Stamp==null?null:s.Stamp.BlockAt;
   if(!second){
    if(took>=0&&!c.Resumed)c.FirstReadS=took;c.Confirmations=1;c.First=said;c.FirstNode=c.Nodes=s.Node;c.FirstUtc=now;c.Block=s.Block;c.BlockAt=blockAt;c.Unit=s.Unit;c.NextTry=clock;State(c,CollapseCase.Falls(said)?CollapseCase.OneFell:said==CollapseCase.Calm?CollapseCase.OneCalm:CollapseCase.OneMiddle,now);
    if(CollapseCase.Falls(said)){if(s.Root.HasValue&&c.RefPrice>0&&s.Unit>0){double was=c.RefLiquidity.Value/(2*s.Unit.Value)*Math.Sqrt(s.Unit.Value/c.RefPrice.Value);c.Cause=s.Root<=was*LiquidityWatch.Withdrawn?CollapseCase.Withdrawn:CollapseCase.Sold;c.CauseProof=CollapseCase.Inferred;}Way(c,s,qty);}
    return false;
   }
   c.Confirmations=2;c.Second=said;c.SecondNode=s.Node;c.SecondBlock=s.Block;c.SecondBlockAt=blockAt;bool a=CollapseCase.Falls(c.First),b=CollapseCase.Falls(said);
   State(c,a&&b?c.First==CollapseCase.Gone&&said==CollapseCase.Gone?CollapseCase.Confirmed:CollapseCase.Strong:c.First==said&&said==CollapseCase.Calm?CollapseCase.Denied:c.First==CollapseCase.Middle||said==CollapseCase.Middle?CollapseCase.Unclear:CollapseCase.Split,now);
   c.Nodes+=(c.Verdict==CollapseCase.Split?" x ":" + ")+s.Node;
   if(c.Real){c.ConfirmedUtc=now;if(took>=0&&!c.Resumed)c.ConfirmS=took;Way(c,s,qty);}
   else{c.Why=c.Verdict==CollapseCase.Denied?null:"primeiro operador: "+c.First+"; segundo: "+said;Forget(c,c.Verdict==CollapseCase.Split?"os dois operadores discordam sobre a liquidez":"a queda não foi confirmada");}
   return true;
  }
  static void State(CollapseCase c,string verdict,DateTime now){c.Verdict=verdict;c.KnownUtc=now;}
  // What was concluded from one operator does not survive when the second one does not agree. The first answer stays in First, FirstUtc and in the log.
  internal static void Forget(CollapseCase c,string why){c.Cause=c.CauseProof=null;c.Exit="desconhecida";c.ExitValue=null;c.ExitNode=null;c.ExitBlock=null;c.ExitBlockAt=null;c.ExitWhy=why;}
  // Would a sale have received something at that block? It is an account over the reserves, never an execution: the order would only enter one or more blocks later.
  // With two readings the worse one stays, with its operator, block and time.
  static void Way(CollapseCase c,PoolState s,double qty){
   if(!(qty>0)||!(c.RefPrice>0)){if(!c.ExitValue.HasValue)c.ExitWhy="quantidade desconhecida";return;}double before=qty*c.RefPrice.Value,value=0;if(!c.ExitValue.HasValue)c.ExitBefore=before;string exit="não",why="o pool não tem mais com o que pagar";
   if(s.Paid>0){
    if(!s.Root.HasValue||!s.Unit.HasValue){if(!c.ExitValue.HasValue)c.ExitWhy="pool V3: o valor depende das faixas que sobraram";return;}
    double sent=qty*(1-Fee);value=Math.Max(0,sent*s.Paid.Value/(s.Tokens.Value+sent)*s.Unit.Value-Gas);double share=value/before;exit=share>=.5?"possível no bloco lido":share<.1?"não":"só em parte";why="conta sobre as reservas do bloco, sem o imposto do token e sem garantia de que a ordem entraria";
   }
   if(c.ExitValue<=value)return;c.ExitBefore=before;c.ExitNode=s.Node;c.ExitBlock=s.Block;c.ExitBlockAt=s.Stamp==null?null:s.Stamp.BlockAt;c.Exit=exit;c.ExitValue=value;c.ExitWhy=why;
  }
  // Reserves and price only suggest a withdrawal. Its own event proves it, when what left is at least half of what disappeared.
  // It is asked some seconds later, because the node of the events may still not have that block.
  public static bool WantsOrigin(CollapseCase c){return c.Announced&&c.Real&&c.CauseProof!=CollapseCase.ByEvent&&c.OriginTries<OriginMost;}
  public static void Origin(CollapseCase c,StudyPriority priority,DateTime? at=null){
   c.OriginTries++;var p=PoolReader.Of(c.Asset,Studies.Emergency,priority);if(!p.Ok||!c.Block.HasValue)return;long back=(long)(300/BlockPace.Seconds);
   var r=SpareChain.Now.Logs(new LogRequest{Study=Studies.Emergency,Address=p.Pair,Priority=priority,From=Math.Max(1,c.Block.Value-back),To=c.Block.Value,Topics=new object[]{p.Concentrated?SwapCodec.BurnV3:SwapCodec.BurnV2}});if(!r.Ok)return;
   int word=p.Concentrated?1:0;Func<ChainLog,double> took=e=>{double? t=ChainWord.Number(e.Data,word+(p.First?0:1)),q=ChainWord.Number(e.Data,word+(p.First?1:0));if(!t.HasValue||!q.HasValue||!c.Unit.HasValue)return 0;double paid=q.Value/p.QuoteUnit*c.Unit.Value;return paid+(p.Concentrated?Math.Min(paid,t.Value/p.TokenUnit*(c.RefPrice??0)):paid);};
   var burns=r.Rows.Select(e=>new{e.Block,Usd=took(e)}).Where(e=>e.Usd>0).OrderByDescending(e=>e.Usd).ToArray();double lost=c.RefLiquidity.Value-(c.ChainLiquidity??0);
   if(lost>0&&burns.Sum(e=>e.Usd)>=lost/2){
    c.Cause=CollapseCase.Withdrawn;c.CauseProof=CollapseCase.ByEvent;c.CauseUtc=at??DateTime.UtcNow;c.EventBlock=burns[0].Block;
    // Seconds between that block and the first suspicion, both by the clock of the network. Without a reference of time it stays unknown.
    if(BlockPace.Timely(r.Stamp)&&c.BlockAt.HasValue)c.EventS=(c.Suspected+(r.Stamp.AdjustedAt-r.Stamp.ReceivedAt)-c.BlockAt.Value.AddSeconds(-(c.Block.Value-c.EventBlock.Value)*BlockPace.Seconds)).TotalSeconds;
   }else if(r.Complete){c.OriginTries=OriginMost;c.CauseUtc=at??DateTime.UtcNow;if(c.Cause==CollapseCase.Withdrawn)c.CauseProof=burns.Length>0?CollapseCase.SmallEvent:CollapseCase.NoEvent;}
  }
  static string Iso(DateTime d){return d.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture);}
  public static StudyReading Reading(CollapseCase c){
   var i=new StudyReading{Key="liquidez_colapso",Source="BNB Chain",Rules=LiquidityWatch.Rules,KnownAt=c.KnownUtc??DateTime.MinValue};
   if(c.Verdict==CollapseCase.Open||c.Verdict==CollapseCase.Unverified){i.State=c.Verdict==CollapseCase.Open?ReadingState.Unknown:ReadingState.Failed;i.Why=c.Verdict==CollapseCase.Open?"suspeita em verificação: "+c.Kind:"impossível verificar: "+(c.Why??"sem resposta");return i;}
   bool two=c.Real||c.Confirmations==2&&c.Verdict==CollapseCase.Denied;i.Text=c.Verdict;i.Source=c.Nodes??i.Source;i.Operators=two?2:1;i.State=two&&c.SecondBlock.HasValue?ReadingState.Proven:ReadingState.Estimated;i.Trust=two?Trust.High:Trust.Low;
   i.Block=c.SecondBlock??c.Block;i.BlockAt=c.SecondBlock.HasValue?c.SecondBlockAt:c.BlockAt;i.Limits=two?"dois operadores, comparados com a liquidez da fonte antes do alerta":c.Why??"provisório: falta o segundo operador";return i;
  }
  // Everything that a case says. Only colapso_confirmado_utc proves a collapse for the memory of other studies.
  public static List<StudyReading> Readings(CollapseCase c){
   var list=new List<StudyReading>{Reading(c)};if(!CollapseCase.Falls(c.First)||!c.FirstUtc.HasValue)return list;Action<StudyReading> add=i=>{i.Source=i.Source??"BNB Chain";i.Rules=LiquidityWatch.Rules;if(i.KnownAt==DateTime.MinValue)i.KnownAt=c.KnownUtc??DateTime.MinValue;list.Add(i);};
   add(new StudyReading{Key="colapso_primeira_evidencia_utc",State=ReadingState.Estimated,Text=Iso(c.FirstUtc.Value),Block=c.Block,BlockAt=c.BlockAt,Trust=Trust.Low,Operators=1,Limits=c.Real?"um operador; confirmado depois por outro":c.Confirmations==2?"um operador; o segundo não confirmou":"um operador, sem confirmação"});
   if(c.Real&&c.Verdict==CollapseCase.Confirmed)add(new StudyReading{Key="colapso_confirmado_utc",State=ReadingState.Proven,Text=Iso(c.ConfirmedUtc.Value),Source=c.Nodes,Block=c.SecondBlock,BlockAt=c.SecondBlockAt,Coverage=1,Trust=Trust.High,Operators=2});
   bool out1=c.Real&&c.Exit!="desconhecida";add(new StudyReading{Key="saida_possivel",State=out1?ReadingState.Estimated:ReadingState.Unknown,Text=out1?c.Exit:null,Why=out1?null:c.Real?c.ExitWhy??"não calculada":c.Verdict==CollapseCase.OneFell?"aguarda o segundo operador":c.ExitWhy??"sem confirmação",Source=out1?c.ExitNode:null,Block=out1?c.ExitBlock:null,BlockAt=out1?c.ExitBlockAt:null,Operators=out1&&c.ExitNode!=null?(int?)1:null,Trust=out1?Trust.Low:Trust.None,Limits=out1?c.ExitWhy:null});
   if(c.Real){bool proof=c.CauseProof==CollapseCase.ByEvent&&c.EventBlock.HasValue;add(new StudyReading{Key="colapso_causa",KnownAt=c.CauseUtc??DateTime.MinValue,State=c.Cause==null?ReadingState.Unknown:proof?ReadingState.Proven:ReadingState.Estimated,Text=c.Cause,Why=c.Cause==null?"sem as reservas de um pool V2, só o evento diz a causa":null,Block=proof?c.EventBlock:c.Block,Trust=c.Cause==null?Trust.None:proof?Trust.Medium:Trust.Low,Limits=c.Cause==null?null:c.CauseProof,Operators=c.Cause==null?null:(int?)1});}
   return list;
  }
 }
}
