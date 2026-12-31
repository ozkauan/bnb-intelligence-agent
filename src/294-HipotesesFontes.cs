using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Turns the record of the operations and refusals of one network into opportunities for the hypotheses. It only reads copies, in the background.
 public sealed class PostIdeas:IIdeaSource {
  readonly string chain;readonly IdeaSettings settings;readonly IdeaDesk desk;readonly Func<DateTime> clock;
  public PostIdeas(string chain,IdeaSettings settings,IdeaDesk desk,Func<DateTime> clock=null){this.chain=chain;this.settings=settings;this.desk=desk;this.clock=clock??(()=>DateTime.UtcNow);}
  public string Chain{get{return chain;}} public IdeaSettings Settings(){return settings;} public IdeaDesk Desk(){return desk;}
  public IdeaCase[] Cases(DateTime from){
   var now=clock();var open=PostBook.Open(chain);// Origin = the operation is older than the record, so its cohort was never proved. First the open ones: a position that closes between the two readings appears twice, and never nowhere.
   return PostBook.Cases(chain,null,from,DateTime.MaxValue).Concat(open).Where(c=>c.Entry.Origin==null).GroupBy(c=>c.Id,StringComparer.Ordinal).Select(g=>Of(g.First(),now)).Concat(PostBook.Refusals(chain,null,from,DateTime.MaxValue).Select(r=>Of(r,now))).Where(c=>c.At>=from).ToArray();
  }
  static double? Trait(Dictionary<string,double?> t,string name){double? v;return t!=null&&t.TryGetValue(name,out v)?v:null;}
  static void Fill(IdeaCase c,Dictionary<string,double?> traits){if(traits!=null)foreach(var t in traits)c.Traits[t.Key]=t.Value;c.BuyTax=Trait(traits,TradeTraits.BuyTax);}
  static IdeaPoint Point(DateTime at,double? price,double? liquidity,OrderPool pool){return new IdeaPoint{Known=at,Price=price??0,Ok=price>0,Liquidity=liquidity,DepthUsd=pool==null?null:pool.DepthUsd,RealUsd=pool==null?null:pool.RealUsd,FeePct=pool==null?null:pool.FeePct};}
  static IEnumerable<IdeaPoint> Points(PostReading[] all){return all.Select(r=>{var p=Point(r.At,r.Price,r.Liquidity,r.Pool);p.Alert=!string.IsNullOrEmpty(r.Alert);return p;});}
  // The tax of the sale is the one known at the decision. Without it nothing is calculated.
  static List<IdeaPoint> Taxed(IEnumerable<IdeaPoint> points,double? tax){var all=points.OrderBy(p=>p.Known).ToList();foreach(var p in all)p.SellTax=tax;return all;}
  // Dense readings stop a little after the deadline of the position, so nothing else can be answered after that.
  public const int After=10;
  public static IdeaCase Of(PostCase x,DateTime now){
   var e=x.Entry;var c=new IdeaCase{Id=x.Id,Chain=x.Chain,Cohort=e.Cohort,Wallet=e.Wallet,Strategy=e.Strategy??"",Contract=x.Address,Creator=e.Creator??"",Symbol=e.Symbol??"",Entered=true,Safe=true,Decided=e.DecidedAt??e.At,Executed=e.At,Asset=x.Asset,Labels=e.Pool==null?new string[0]:e.Pool.Labels,Network=e.Costs==null?null:e.Costs.Network,Deposit=e.Costs==null?null:e.Costs.Deposit,Spent=e.Spent,Quantity=e.Quantity,MaxMinutes=e.MaxMinutes,Recorded=x.Net};
   Fill(c,e.Traits);c.Ended=x.Done||x.Closed.HasValue&&now>=e.At.AddMinutes(Math.Max(60,e.MaxMinutes)+After);
   c.Load=()=>{var first=new List<IdeaPoint>{Point(e.At,e.Price,e.Liquidity,e.Pool)};if(e.DecidedAt<e.At&&e.DecisionPrice>0)first.Add(Point(e.DecidedAt.Value,e.DecisionPrice,e.Liquidity,e.Pool));return Taxed(first.Concat(Points(PostBook.Path(x)).Where(p=>p.Known>e.At)),Trait(e.Traits,TradeTraits.SellTax));};return c;
  }
  // Only a refusal by the market or by the cost of an approved contract can become a question. No room or no money in the wallet is a limit of risk, and it is not discussed here.
  public static IdeaCase Of(PostRefusal x,DateTime now){
   var r=x.First;var c=new IdeaCase{Id=x.Id,Chain=x.Chain,Cohort=r.Cohort,Wallet=r.Wallet??"",Strategy=r.Strategy??"",Contract=x.Address,Creator=r.Creator??"",Symbol=r.Symbol??"",Decided=r.At,Asset=x.Asset,Labels=r.Pool==null?new string[0]:r.Pool.Labels,Reasons=r.Reasons.Select(z=>z.Key).Distinct(StringComparer.Ordinal).ToArray()};
   c.Safe=x.Clean&&r.Reasons.All(z=>(z.Kind==RefusalKind.Market||z.Kind==RefusalKind.Cost)&&!Rejections.Protects(z.Text)&&!Rejections.Protects(z.Key));Fill(c,r.Traits);c.Ended=now>=r.At.AddHours(24).AddMinutes(After);
   c.Load=()=>Taxed(Points(PostBook.Path(x)).Where(p=>p.Known>r.At),Trait(r.Traits,TradeTraits.SellTax));return c;
  }
 }
 public partial class MainForm {
  // The rules in force and the cohort of a network with its own cycle. While nobody says them, that network has no hypotheses.
  partial void IdeaNet(string chain,ref NetRules rules,ref NetCharge charge,ref string cohort);
  static IEnumerable<IIdeaSource> IdeaLive(MainForm f){
   var s=f.ReplayConfig(f.ActiveBookNames().FirstOrDefault());var all=new List<IIdeaSource>{new PostIdeas(Chains.Bsc,new IdeaSettings{Chain=Chains.Bsc,Cohort=f.ActiveCohort(),Amount=s.Amount,TakeProfit=s.TakeProfit,Stop=s.Stop,Trail=s.Trail,Dynamic=s.Dynamic},new BnbDesk(s))};
   foreach(var chain in StudiesP2.Networks.Where(n=>n!=Chains.Bsc)){NetRules r=null;NetCharge g=null;string cohort=null;f.IdeaNet(chain,ref r,ref g,ref cohort);if(r!=null&&!string.IsNullOrEmpty(cohort))all.Add(new PostIdeas(chain,new IdeaSettings{Chain=chain,Cohort=cohort,Amount=r.Entry,TakeProfit=r.TakeProfit,Stop=r.Stop,Trail=r.Trail,Share=r.PartialPct/100,Minutes=r.MaxMinutes},new NetDesk(r,g)));}
   return all;
  }
 }
}
