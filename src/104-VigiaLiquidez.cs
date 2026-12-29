using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // A quote as it arrived, copied. The judgement of the engine about it comes a little later, so the live object is only used for that.
 public sealed class QuoteSight {public AssetKey Asset;public string Flow,Source;public DateTime At;public double Clock;public double? Price,Liquidity;public Token Live;public Photo Photo;public bool Held;}

 // One suspicion that the liquidity went away, from the first sign to the end. The times are of this program; the ones of the chain are kept apart.
 public sealed class CollapseCase {
  public const string Open="em verificação",Confirmed="colapso confirmado",Strong="queda forte confirmada",Denied="negado pela cadeia",Unclear="inconclusivo",Unverified="sem confirmação";
  public string Id,Address,Pair,Dex,Kind,Flow,Source,Verdict=Open,Why,Cause,Nodes,EngineReason,Exit="desconhecida",ExitWhy;public DateTime Suspected;public DateTime? Closed;public bool Held,Refused,PriceStopped,Resumed,Recovered,Announced;
  public double? Price,Liquidity,RefPrice,RefLiquidity,ChainLiquidity,FirstReadS,ConfirmS,EngineS,EventS,ExitValue,ExitBefore;public long? Block;public DateTime? BlockAt;public int Attempts,Confirmations,OriginTries;public double NextTry;
  internal double Clock; // the counter of this session. Not saved: another session has another counter
  [ScriptIgnore] public AssetKey Asset{get{return new AssetKey(Address,Pair,Dex);}}
  [ScriptIgnore] public bool Real{get{return Verdict==Confirmed||Verdict==Strong;}}
 }

 // Listens to every quote that arrives, also the ones that the engine refused, and never asks anything. It only says: this looks like the liquidity went away.
 public sealed class LiquidityWatch {
  public const string Rules="vigia-1";public const double Gone=.10,Fallen=.50,Withdrawn=.60,StillPrice=.15,Whole=.70,Least=1000,SilentSeconds=45,Memory=600,CoolSeconds=300;public const int MostPools=4000;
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
  public const double LateSeconds=15,Fee=.0025,Gas=.06;static readonly double[] Waits={2,3,5,10,20,40};public const int MostAttempts=6,OriginMost=3;public const double OriginWait=10;
  public static double Wait(int attempt){return Waits[Math.Min(Waits.Length-1,Math.Max(0,attempt-1))];}
  public static PoolState Read(AssetKey a,StudyPriority priority,bool other){
   var p=PoolReader.Of(a,Studies.Emergency,priority);var s=new PoolState();if(!p.Ok){s.Issue=p.Issue!=null?AskIssue.Unsupported:p.Fault;s.Why=p.Reason;return s;}
   // The fewest questions possible: this is the reading that cannot wait.
   var asks=new List<ChainAsk>{ChainAsk.Call(p.Pair,p.Concentrated?"0x3850c7bd":"0x0902f1ac")};if(p.Concentrated){asks.Add(ChainAsk.Call(p.Address,"0x70a08231"+ChainWord.Pad(p.Pair)));asks.Add(ChainAsk.Call(p.Quote,"0x70a08231"+ChainWord.Pad(p.Pair)));}if(p.Bnb)asks.Add(PoolReader.UnitAsk);
   var r=SpareChain.Now.Read(new ChainRequest{Study=Studies.Emergency,Priority=priority,Other=other,Asks=asks.ToArray()});s.Node=r.Node;s.Block=r.Block;s.Stamp=r.Stamp;if(!r.Ok){s.Issue=r.Issue;s.Why=r.Why;return s;}BlockPace.See(r);var v=r.Values;
   s.Unit=PoolReader.Unit(p,p.Bnb?PoolReader.At(v,asks.Count-1):null);double? t=p.Concentrated?ChainWord.Number(PoolReader.At(v,1)):ChainWord.Number(PoolReader.At(v,0),p.First?0:1),q=p.Concentrated?ChainWord.Number(PoolReader.At(v,2)):ChainWord.Number(PoolReader.At(v,0),p.First?1:0);
   if(!t.HasValue||!q.HasValue){s.Issue=AskIssue.Transient;s.Why="reservas sem resposta";return s;}if(s.Stamp!=null&&s.Stamp.Age>LateSeconds){s.Issue=AskIssue.NotYet;s.Why="nó atrasado "+s.Stamp.Age.Value.ToString("0",CultureInfo.InvariantCulture)+" s";return s;}
   s.Tokens=t.Value/p.TokenUnit;s.Paid=q.Value/p.QuoteUnit;if(!s.Unit.HasValue)return s;
   if(!p.Concentrated){s.Liquidity=2*s.Paid*s.Unit;s.Root=Math.Sqrt(s.Tokens.Value*s.Paid.Value);return s;}
   double? root=ChainWord.Number(PoolReader.At(v,0));if(root>0){double ratio=Math.Pow(root.Value/Math.Pow(2,96),2),price=(p.First?ratio:1/ratio)*p.TokenUnit/p.QuoteUnit;s.Liquidity=(s.Paid+s.Tokens*price)*s.Unit;}else if(s.Paid==0)s.Liquidity=0;return s;
  }
  // One reading of the chain, applied to the suspicion. True = there is nothing else to ask. The first operator gives a verdict; the second one only confirms it.
  public static bool Apply(CollapseCase c,PoolState s,double clock,double qty){
   c.Attempts++;if(!s.Ok||!s.Liquidity.HasValue||!(c.RefLiquidity>0)){
    c.Why=s.Ok?"sem referência de valor para comparar":s.Why;if(c.Confirmations>0){if(c.Attempts>=MostAttempts){c.Why="só um operador respondeu: "+c.Why;return true;}}
    else if(s.Issue==AskIssue.Unsupported||s.Issue==AskIssue.BadRequest||s.Ok||c.Attempts>=MostAttempts){c.Verdict=CollapseCase.Unverified;return true;}c.NextTry=clock+Wait(c.Attempts);return false;}
   double took=clock-c.Clock,share=s.Liquidity.Value/c.RefLiquidity.Value;if(!c.FirstReadS.HasValue&&took>=0&&!c.Resumed)c.FirstReadS=took;
   string said=share<=LiquidityWatch.Gone?CollapseCase.Confirmed:share<=LiquidityWatch.Fallen?CollapseCase.Strong:share>=LiquidityWatch.Whole?CollapseCase.Denied:CollapseCase.Unclear;
   if(c.Confirmations==0){
    c.Verdict=said;c.Block=s.Block;c.BlockAt=s.Stamp==null?null:s.Stamp.BlockAt;c.ChainLiquidity=s.Liquidity;c.Nodes=s.Node;c.Confirmations=1;c.Why=null;
    if(c.Real){if(took>=0&&!c.Resumed)c.ConfirmS=took;if(s.Root.HasValue&&c.RefPrice>0&&s.Unit>0){double was=c.RefLiquidity.Value/(2*s.Unit.Value)*Math.Sqrt(s.Unit.Value/c.RefPrice.Value);c.Cause=s.Root<=was*LiquidityWatch.Withdrawn?"liquidez retirada":"venda, sem retirada de LP";}Way(c,s,qty);}
    c.NextTry=clock;return false;
   }
   if(said!=c.Verdict&&!(c.Real&&(said==CollapseCase.Confirmed||said==CollapseCase.Strong))){c.Why="os dois operadores discordam: "+c.Verdict+" e "+said;c.Verdict=CollapseCase.Unclear;c.Nodes+=" x "+s.Node;return true;}
   c.Confirmations=2;c.Nodes+=" + "+s.Node;if(said==CollapseCase.Confirmed)c.Verdict=said;c.ChainLiquidity=s.Liquidity;return true;
  }
  // Would a sale have received something at that block? It is an account over the reserves, never an execution: the order would only enter one or more blocks later.
  static void Way(CollapseCase c,PoolState s,double qty){
   if(!(qty>0)||!(c.RefPrice>0)){c.ExitWhy="quantidade desconhecida";return;}c.ExitBefore=qty*c.RefPrice;
   if(s.Paid<=0){c.Exit="não";c.ExitValue=0;c.ExitWhy="o pool não tem mais com o que pagar";return;}if(!s.Root.HasValue){c.ExitWhy="pool V3: o valor depende das faixas que sobraram";return;}
   double sent=qty*(1-Fee);c.ExitValue=Math.Max(0,sent*s.Paid.Value/(s.Tokens.Value+sent)*s.Unit.Value-Gas);double share=c.ExitValue.Value/c.ExitBefore.Value;
   c.Exit=share>=.5?"possível no bloco lido":share<.1?"não":"só em parte";c.ExitWhy="conta sobre as reservas do bloco, sem o imposto do token e sem garantia de que a ordem entraria";
  }
  // When the LP left, by its own event. Seconds between that block and the first suspicion, both by the clock of the network.
  // It is asked some seconds later, because the node of the events may still not have that block.
  public static bool WantsOrigin(CollapseCase c){return c.Announced&&c.Real&&!c.EventS.HasValue&&c.OriginTries<OriginMost;}
  public static void Origin(CollapseCase c,StudyPriority priority){
   c.OriginTries++;   var p=PoolReader.Of(c.Asset,Studies.Emergency,priority);if(!p.Ok||!c.Block.HasValue||!c.BlockAt.HasValue)return;long back=(long)(300/BlockPace.Seconds);
   var r=SpareChain.Now.Logs(new LogRequest{Study=Studies.Emergency,Address=p.Pair,Priority=priority,From=Math.Max(1,c.Block.Value-back),To=c.Block.Value,Topics=new object[]{p.Concentrated?SwapCodec.BurnV3:SwapCodec.BurnV2}});if(!r.Ok)return;
   var e=r.Rows.LastOrDefault(x=>!p.Concentrated||ChainWord.Number(x.Data)>0);if(e==null){if(r.Complete)c.OriginTries=OriginMost;return;}var shift=r.Stamp==null?TimeSpan.Zero:r.Stamp.AdjustedAt-r.Stamp.ReceivedAt;
   c.EventS=(c.Suspected+shift-c.BlockAt.Value.AddSeconds(-(c.Block.Value-e.Block)*BlockPace.Seconds)).TotalSeconds;
  }
  public static StudyReading Reading(CollapseCase c){
   bool known=c.Verdict!=CollapseCase.Unverified&&c.Verdict!=CollapseCase.Open;if(!known)return new StudyReading{Key="liquidez_colapso",State=c.Verdict==CollapseCase.Open?ReadingState.Unknown:ReadingState.Failed,Why=c.Verdict==CollapseCase.Open?"suspeita em verificação: "+c.Kind:"suspeita sem confirmação: "+(c.Why??"sem resposta"),Source="BNB Chain",Rules=LiquidityWatch.Rules};
   return new StudyReading{Key="liquidez_colapso",State=c.Block.HasValue?ReadingState.Proven:ReadingState.Estimated,Text=c.Verdict,Source=c.Nodes,Block=c.Block,BlockAt=c.BlockAt,Coverage=1,Trust=c.Verdict==CollapseCase.Unclear?Trust.Low:c.Confirmations>1?Trust.High:Trust.Medium,Limits=c.Confirmations>1?c.Cause??"comparado com a liquidez da fonte antes do alerta":"um só operador"+(c.Cause==null?"":"; "+c.Cause),Rules=LiquidityWatch.Rules};
  }
 }
}
