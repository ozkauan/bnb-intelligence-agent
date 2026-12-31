using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // The ground for a future choice of size and for the risk of several wallets together. It only measures: it does not suggest a size, and no limit of the agent reads it.

 // One open part of a wallet. Null = not known now.
 public sealed class HeldLot {public string Wallet,Chain,Address,Pair,Dex;public double Tokens,Cost;public double? Price,Liquidity,SellTax;public ExecPool Pool;
  public string Asset{get{return Chain+"|"+Address;}}public string Market{get{return Asset+"|"+Pair;}}}
 // What is exposed to the same thing. Alone = the sum of what each part would receive if it were the only one to sell. Joined = all of them selling in the same block.
 public sealed class ExposureGroup {
  public string Kind,Key;public int Wallets,Lots,Unpriced;public double Cost;public double? Alone,Joined; // Unpriced = parts without a value now. With one of them, the two sums are not known
  public double? Crowding{get{return Alone.HasValue&&Joined.HasValue?(double?)(Alone.Value-Joined.Value):null;}}
 }
 public static class JointRisk {
  public const string ByAsset="ativo",ByPool="pool",ByChain="rede",All="total";
  // The largest first. The same token in two wallets is one risk, and a pool that empties takes all of them.
  public static List<ExposureGroup> Of(IEnumerable<HeldLot> held){
   var lots=(held??new HeldLot[0]).Where(l=>l!=null&&l.Tokens>0).ToArray();var alone=new Dictionary<HeldLot,double?>();var joined=new Dictionary<HeldLot,double?>();
   foreach(var g in lots.GroupBy(l=>l.Market)){
    // The least favourable order would be to sell last, so the parts leave in the order of their size and the biggest one waits.
    var pool=Pool(g.FirstOrDefault(l=>Priced(l)));foreach(var l in g.OrderBy(x=>x.Tokens)){if(!Priced(l)){alone[l]=joined[l]=null;continue;}alone[l]=Sell(Pool(l),l);joined[l]=Sell(pool,l);}
   }
   Func<string,string,IEnumerable<HeldLot>,ExposureGroup> make=(kind,key,some)=>{var a=some.ToArray();int gaps=a.Count(l=>!alone[l].HasValue);return new ExposureGroup{Kind=kind,Key=key,Wallets=a.Select(l=>l.Wallet).Distinct().Count(),Lots=a.Length,Unpriced=gaps,Cost=a.Sum(l=>l.Cost),Alone=gaps>0?null:(double?)a.Sum(l=>alone[l].Value),Joined=gaps>0?null:(double?)a.Sum(l=>joined[l].Value)};};
   var all=new List<ExposureGroup>();if(lots.Length==0)return all;all.Add(make(All,"",lots));foreach(var g in lots.GroupBy(l=>l.Chain))all.Add(make(ByChain,g.Key,g));foreach(var g in lots.GroupBy(l=>l.Asset))all.Add(make(ByAsset,g.Key,g));foreach(var g in lots.GroupBy(l=>l.Market))all.Add(make(ByPool,g.Key,g));
   return all.OrderBy(g=>g.Kind==All?0:g.Kind==ByChain?1:g.Kind==ByAsset?2:3).ThenByDescending(g=>g.Cost).ToList();
  }
  static bool Priced(HeldLot l){return l.Price>0&&l.SellTax.HasValue&&(l.Pool!=null?l.Pool.Ok:l.Liquidity.HasValue);}
  static ExecPool Pool(HeldLot l){if(l==null)return null;if(l.Pool!=null)return l.Pool.Copy();var fee=ExecRules.FeeOf(l.Chain,l.Dex,l.Pair)??0;return l.Liquidity>0?ExecPool.Of(l.Price,l.Liquidity,fee):new ExecPool{Trust=PoolTrust.Assumed};}
  // Without the gas, which depends on how the sale is sent. A pool without liquidity pays zero, and that is known. In a V2 the fee of each sale stays in the pool, and the next one finds it there.
  static double? Sell(ExecPool p,HeldLot l){double q=l.Tokens*(1-Math.Max(0,Math.Min(100,l.SellTax.Value))/100),got=p.Back(q*(1-p.Fee));if(p.Kind==AmmKind.ConstantProduct&&l.Chain!="solana"&&!ExecRules.IsCurve(l.Dex,l.Pair))p.Tokens+=q*p.Fee;return got;}
 }

 // The cost of buying and selling at once, by size, in one pool that does not move. Small sizes lose to the gas; large ones lose to the pool.
 public sealed class SizePoint {public double Size,CostPct,CostUsd,StaysPct,PoolPct;}
 public static class SizeCurve {
  public static SizePoint At(ExecPool pool,ExecRules rules,double size,double buyTax,double sellTax){
   if(pool==null||!pool.Ok||rules==null||!(size>0))return null;double price=pool.Price,liquidity=2*(pool.Usd>0?pool.Usd:0);var buy=EngineOrder.New(true,size,price,liquidity,buyTax,0,0,0);var sell=EngineOrder.New(false,buy.Recorded,price,liquidity,sellTax,0,0,0);
   var r=ExecAccount.Compare(new[]{new ExecLeg{Order=buy,Pool=pool},new ExecLeg{Order=sell,Pool=pool}},rules);return r.Known?new SizePoint{Size=size,CostUsd=-r.Net,CostPct=-r.Net/size*100,StaysPct=-r.Stays/size*100,PoolPct=liquidity>0?size/liquidity*100:0}:null;
  }
  // The largest size whose cost stays under the limit, or null when no size does. The cost falls and then rises, so the search begins at the cheapest one.
  public static double? Largest(ExecPool pool,ExecRules rules,double limitPct,double buyTax,double sellTax,double most=100000){
   Func<double,double?> cost=a=>{var p=At(pool,rules,a,buyTax,sellTax);return p==null?null:(double?)p.CostPct;};double best=0,low=double.MaxValue;for(double a=1;a<=most;a*=1.25){double? c=cost(a);if(!c.HasValue)return null;if(c<low){low=c.Value;best=a;}}
   if(!(low<=limitPct))return null;if(cost(most)<=limitPct)return most;double from=best,to=most;for(int i=0;i<60;i++){double mid=(from+to)/2;if(cost(mid)<=limitPct)from=mid;else to=mid;}return from;
  }
 }
}
