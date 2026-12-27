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
 public sealed class ReplayTrade {public string Address;public DateTime Entry,Exit;public double Net;public bool Partial,Closed;}
 // What the laboratory wants to know about a replay. It only listens: no rule reads it.
 public sealed class ReplayTrace {
  public readonly List<ReplayTrade> Trades=new List<ReplayTrade>();public readonly HashSet<string> Offered=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  // Tokens that passed the filters and that a rule of the wallet refused at least once, by rule.
  public readonly Dictionary<string,HashSet<string>> Refused=new Dictionary<string,HashSet<string>>();
  public double Exposure,Drawdown;public int Together,Held,Unvalued,Isolated;
 }

 // Replays recorded point-in-time captures through the live sequence: watch, independent queue, fill, partial take profit and trailing.
 // No look-ahead and no forced terminal liquidation: a decision only uses quotes seen up to the capture being processed.
 public sealed class ReplayEngine {
  public const int Schema=2;
  readonly ReplaySettings cfg;readonly string name;readonly ReplayResult r;
  readonly List<Position> positions=new List<Position>();readonly HashSet<string> traded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,List<MarketSample>> quotes=new Dictionary<string,List<MarketSample>>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<Position,DateTime> priced=new Dictionary<Position,DateTime>(),suspects=new Dictionary<Position,DateTime>();
  ReplayTrace trace;PendingPaper watch,order;bool watchSeen,orderSeen;double cash,highWater,dayPnl;int streak;DateTime now,day=DateTime.MinValue;
  ReplayEngine(string strategy,string period,ReplaySettings settings){name=strategy;cfg=settings;cash=highWater=strategy==PortfolioRules.Shared?300:100;r=new ReplayResult{Strategy=strategy,Period=period,Equity=cash,Initial=cash};}
  public static ReplayResult Run(IEnumerable<MarketFrame> input,string strategy,string period,ReplaySettings settings,ReplayTrace trace=null){
   var engine=new ReplayEngine(strategy,period,settings){trace=trace};foreach(var frame in input.OrderBy(x=>x.Time))engine.Step(frame);return engine.Finish();
  }
  void Step(MarketFrame frame){
   now=frame.Time;var local=now.ToLocalTime().Date;if(local!=day){day=local;dayPnl=0;streak=0;}
   foreach(var q in frame.Rows)if(q.Price>0||q.Suspect||q.Blocked)Keep(q);
   TrackSuspects();Exits();Fill();Confirm();if(trace!=null)Listen(frame);if(!frame.Tick)Watch(frame);MarkEquity();
  }
  void Listen(MarketFrame frame){
   if(positions.Count>0){trace.Held++;trace.Together=Math.Max(trace.Together,positions.Count);double sum=0;bool known=true;foreach(var p in positions){var mark=RiskValue(p);if(!mark.HasValue)known=false;else if(Isolated(p))trace.Isolated++;sum+=Math.Max(p.Cost,mark??0);}if(!known)trace.Unvalued++;trace.Exposure=Math.Max(trace.Exposure,sum);}
   if(!frame.Tick)foreach(var q in frame.Rows){
    if(!(q.Price>0)||!Accepted(q)||!Recent(q,45)||traded.Contains(q.Address))continue;trace.Offered.Add(q.Address);string why=Reject(q);if(why==null)continue;
    HashSet<string> all;if(!trace.Refused.TryGetValue(why,out all))trace.Refused[why]=all=new HashSet<string>(StringComparer.OrdinalIgnoreCase);all.Add(q.Address);}
  }
  // The captures hold the answer of the filters for the entry size in use. Only the cost rule depends on the size, so another size asks it again.
  bool Accepted(MarketSample q){return q.Eligible.Contains(name)&&(!cfg.CheckCost||EvidenceResearch.CostsFit(cfg.Amount,cfg.Gas,cfg.Fee,cfg.Slip,q.BuyTax,q.SellTax,q.Liquidity,cfg.Stop));}
  bool Recent(MarketSample q,int seconds){return q!=null&&q.Seen<=now&&now-q.Seen<=TimeSpan.FromSeconds(seconds);}
  static bool Same(MarketSample q,string pair,string dex){return string.Equals(q.Pair,pair,StringComparison.OrdinalIgnoreCase)&&string.Equals(q.Dex,dex,StringComparison.OrdinalIgnoreCase);}
  // Latest quote per exact pool; a token rarely has more than one.
  void Keep(MarketSample q){
   List<MarketSample> pools;if(!quotes.TryGetValue(q.Address,out pools))quotes[q.Address]=pools=new List<MarketSample>(1);
   for(int i=0;i<pools.Count;i++)if(Same(pools[i],q.Pair,q.Dex)){if(q.Seen>=pools[i].Seen)pools[i]=q;return;}pools.Add(q);
  }
  MarketSample Find(string address,string pair,string dex){
   List<MarketSample> pools;if(quotes.TryGetValue(address,out pools))foreach(var q in pools)if(Same(q,pair,dex))return q;return null;
  }
  static double? Tax(Position p,MarketSample q){return q.SellTax??p.LastSellTax;}
  MarketSample Quote(Position p){var q=Find(p.Address,p.EntryPair,p.EntryDex);return Recent(q,15)&&!q.Suspect&&(q.Blocked||q.Liquidity>0&&Tax(p,q).HasValue)?q:null;}
  double Sell(Position p,MarketSample q,double fraction){return PaperMath.Sell(p.Qty*fraction*q.Price,cfg.Gas,cfg.Fee,cfg.Slip,Tax(p,q),q.Liquidity,q.Blocked);}
  // Same times as the live quarantine: 30 minutes of suspicion with a current reading isolate the position, which is worth nothing in the limits.
  bool Isolated(Position p){var q=Find(p.Address,p.EntryPair,p.EntryDex);DateTime since;return q!=null&&q.Suspect&&suspects.TryGetValue(p,out since)&&QuarantineRules.Isolated(since,q.Seen,now);}
  void TrackSuspects(){foreach(var p in positions){var q=Find(p.Address,p.EntryPair,p.EntryDex);if(q==null)continue;if(!q.Suspect)suspects.Remove(p);else if(q.SuspectSince.HasValue)suspects[p]=q.SuspectSince.Value.ToUniversalTime();else if(!suspects.ContainsKey(p))suspects[p]=q.Seen;}}
  double? RiskValue(Position p){return Mark(p)??(Isolated(p)?(double?)0:null);}
  double? Mark(Position p){var q=Quote(p);return q==null?(double?)null:Sell(p,q,1);}
  void Exits(){
   foreach(var p in positions.ToArray()){
    var q=Quote(p);if(q==null)continue;
    if(now-priced[p]>TimeSpan.FromSeconds(60))r.Missing++;priced[p]=now;p.LastSellTax=Tax(p,q);
    double all=Sell(p,q,1),net=(all/p.Cost-1)*100,whole=ExitRules.Whole(p,all);
    string why=ExitRules.Close(p,net,whole,q.Liquidity,q.Alert,(now-p.Created).TotalMinutes,cfg.TakeProfit,cfg.Stop,cfg.Trail,cfg.Dynamic);
    if(why!=null){
     cash+=all;p.Proceeds+=all;dayPnl+=all-p.Cost;double total=p.Proceeds-p.InitialCost;streak=total<0?streak+1:0;
     r.Outcomes.Add(total);if(trace!=null){var t=trace.Trades.Last(x=>x.Address==p.Address);t.Exit=now;t.Net=total;t.Closed=true;t.Partial=p.Partial;}Count(r.Exits,why);positions.Remove(p);priced.Remove(p);suspects.Remove(p);continue;
    }
    if(ExitRules.TakePartial(p,net,cfg.TakeProfit,cfg.Dynamic)){double half=Sell(p,q,.5);cash+=half;p.Proceeds+=half;dayPnl+=half-p.Cost*.5;p.Qty*=.5;p.Cost*=.5;p.Partial=true;p.PeakPnl=whole;r.Partials++;}
    else if(cfg.Dynamic&&p.Partial&&whole>p.PeakPnl)p.PeakPnl=whole;
   }
  }
  // Same order as the live RiskStop: unpriced position, daily limit, exposure, drawdown.
  string Risk(){
   double value=cash,cost=0,loss=0;foreach(var p in positions){var mark=RiskValue(p);if(!mark.HasValue)return "Posicao sem cotacao recente";value+=mark.Value;cost+=Math.Max(p.Cost,mark.Value);loss+=Math.Min(0,mark.Value-p.Cost);}
   if(dayPnl+loss<=-cfg.DailyLoss||streak>=cfg.LossStreak)return "Limite diario ou sequencia de perdas";
   if(cost+cfg.Amount>cfg.Exposure)return "Limite de exposicao";
   double peak=Math.Max(highWater,cash+positions.Sum(p=>p.Cost));if(peak>0&&(1-value/peak)*100>=cfg.MaxDrawdown)return "Drawdown maximo";
   return null;
  }
  string Reject(MarketSample q){
   if(quotes[q.Address].Any(x=>x.Suspect))return "Liquidez suspeita";if(!Accepted(q))return "Filtros deixaram de passar";if(!Recent(q,45))return "Preco antigo para entrada";
   string risk=Risk();if(risk!=null)return risk;
   return traded.Contains(q.Address)?"Ja operado neste livro":positions.Count>=cfg.MaxPositions?"Limite de posicoes":cash<cfg.Amount?"Saldo virtual insuficiente":null;
  }
  string Profile(MarketSample q){return name==PortfolioRules.Shared?q.Profile:name;}
  string Changed(PendingPaper w,MarketSample q){return Profile(q)!=w.EntryProfile?"Perfil mudou":q.Setup!=w.Strategy?"Setup mudou":null;}
  PendingPaper Plan(MarketSample q){return new PendingPaper{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Strategy=q.Setup,EntryProfile=Profile(q),Time=now,QuoteSeen=q.Seen,Price=q.Price,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells};}
  static void Count(Dictionary<string,int> map,string key){int n;map.TryGetValue(key,out n);map[key]=n+1;}
  // Blind = the window passed without any capture, so the live result is unknown; never counted as a fill.
  void Lose(string stage,string reason,bool seen){r.Lost++;if(!seen){r.Blind++;reason="sem captura na janela";}Count(r.Losses,stage+": "+reason);}
  void Fill(){
   if(order==null)return;
   if(now-order.Time>TimeSpan.FromSeconds(45)){Lose("Fila","expirou em 45s",orderSeen);order=null;return;}
   var q=Find(order.Address,order.Pair,order.Dex);if(q==null||q.Seen<=order.Time||!Recent(q,12))return;
   orderSeen=true;if(WatchRules.SamePhoto(order,q.Price,q.Volume,q.Buys,q.Sells))return;var w=order;order=null;
   string failure=Reject(q)??Changed(w,q)??PaperMath.FillFailure(w.Time,now,q.Seen,w.Price,q.Price,cfg.Tolerance,true,false);
   double net=PaperMath.Buy(cfg.Amount,cfg.Gas,cfg.Fee,cfg.Slip,q.BuyTax,q.Liquidity);if(failure==null&&(!q.BuyTax.HasValue||!q.SellTax.HasValue))failure="Impostos nao verificados";if(failure==null&&net<=0)failure="Simulacao rejeitada"; // an unknown tax is not a zero tax
   if(failure!=null){Lose("Fila",failure,true);return;}
   cash-=cfg.Amount;r.Filled++;traded.Add(q.Address);
   var p=new Position{Address=q.Address,EntryPair=q.Pair,EntryDex=q.Dex,Strategy=q.Setup,EntryProfile=w.EntryProfile,MaxMinutes=q.MaxMinutes,Qty=net/q.Price,Cost=cfg.Amount,InitialCost=cfg.Amount,EntryPrice=q.Price,EntryLiquidity=q.Liquidity,LastSellTax=q.SellTax,Created=now};
   positions.Add(p);priced[p]=now;if(trace!=null)trace.Trades.Add(new ReplayTrade{Address=q.Address,Entry=now});
  }
  void Confirm(){
   if(watch==null)return;var q=Find(watch.Address,watch.Pair,watch.Dex);
   var t=q==null?null:new Token{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Source="Captura",Price=q.Price,Liquidity=q.Liquidity,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells,Seen=q.Seen};
   string state=WatchRules.Check(watch,t,now);if(state=="Observacao expirada"){Lose("Observacao","expirou em 90s",watchSeen);watch=null;return;}
   if(q!=null&&q.Seen>watch.Time&&Recent(q,20))watchSeen=true;
   if(state!="Confirmada")return;
   string failure=Reject(q)??Changed(watch,q);if(failure!=null){Lose("Observacao",failure,true);watch=null;return;}
   if(order!=null)return;watch=null;order=Plan(q);orderSeen=false;r.Queued++;
  }
  void Watch(MarketFrame frame){
   if(watch!=null||order!=null)return;
   var q=frame.Rows.Where(x=>x.Price>0&&Reject(x)==null).OrderByDescending(x=>x.Opportunity).FirstOrDefault();if(q==null)return;
   watch=Plan(q);watchSeen=false;r.Watched++;
  }
  void MarkEquity(){
   double value=cash;r.Complete=true;foreach(var p in positions){var mark=RiskValue(p);if(!mark.HasValue){r.Complete=false;return;}if(Isolated(p))r.Complete=false;value+=mark.Value;}
   r.Equity=value;highWater=Math.Max(highWater,value);if(highWater>0)r.Drawdown=Math.Max(r.Drawdown,(highWater-value)/highWater*100);if(trace!=null)trace.Drawdown=Math.Max(trace.Drawdown,highWater-value);
  }
  ReplayResult Finish(){
   r.Missing+=positions.Count(p=>now-priced[p]>TimeSpan.FromSeconds(60));r.Closed=r.Outcomes.Count;r.Wins=r.Outcomes.Count(x=>x>0);r.Pnl=r.Outcomes.Sum();r.Open=positions.Count;return r;
  }
 }
}
