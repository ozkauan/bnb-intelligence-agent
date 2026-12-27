using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 public enum WinRule {Current,Volatility,Structure,Liquidity,Again,Second}

 // One way to manage a position that reached the target. The shares are parts of the quantity bought, not of what is left.
 // The purchase, the stop, the contract alert, the fall of the pool and the deadline are the ones of the agent in all of them.
 public sealed class WinPlan {
  // First is sold at the target. Runner is what stays after the trailing stop. Recover sells at the target only what returns the money spent.
  public string Id,Name,Text;public double First=.5,Runner;public bool Recover;public WinRule Rule;
  // End of the part that stays. The deadline is the one of the position, counted from the first purchase, so nothing is held longer than the agent already accepts.
  public const double RunnerFall=.40;public const int Quiet=90;
  // The distance of the adaptive trailing is twice the usual move of 10 minutes, measured in the last 10 minutes, inside fixed bounds.
  public const int VolMinutes=10,VolNeeded=5,LowMinutes=5,LowNeeded=4;public const double VolTimes=2,VolLeast=.08,VolMost=.40;
  public const double Thin1=.15,Thin2=.30,Pullback=.05,SecondShare=.5;
  // Written before looking at any result, and never adjusted to one.
  public static readonly WinPlan[] All={
   new WinPlan{Id="atual",Name="Atual: 50% e 50%",Text="Metade no alvo e metade no trailing do agente."},
   new WinPlan{Id="moonbag-10",Name="Moonbag 10%: 50, 40, 10",Runner=.1,Text="Metade no alvo, 40% no trailing e 10% continuam."},
   new WinPlan{Id="moonbag-20",Name="Moonbag 20%: 50, 30, 20",Runner=.2,Text="Metade no alvo, 30% no trailing e 20% continuam."},
   new WinPlan{Id="moonbag-30",Name="Moonbag 30%: 40, 30, 30",First=.4,Runner=.3,Text="40% no alvo, 30% no trailing e 30% continuam."},
   new WinPlan{Id="capital",Name="Recuperar o capital",Recover=true,Text="No alvo, vende só o que devolve o valor da entrada depois de todos os custos. O resto continua."},
   new WinPlan{Id="volatilidade",Name="Trailing por volatilidade",Rule=WinRule.Volatility,Text="Metade no alvo. A distância do trailing segue a oscilação dos últimos 10 minutos, entre 8% e 40% do pico."},
   new WinPlan{Id="estrutura",Name="Trailing por estrutura",Rule=WinRule.Structure,Text="Metade no alvo. O resto sai quando o preço perde o menor fundo dos 5 minutos anteriores."},
   new WinPlan{Id="liquidez",Name="Saída por liquidez",Rule=WinRule.Liquidity,Text="Como a atual, e ainda vende 25% se a liquidez cair 15% do pico e o resto se cair 30%."},
   new WinPlan{Id="reentrada",Name="Reentrada confirmada",Rule=WinRule.Again,Text="Como a atual. Depois do trailing, compra de novo uma vez se o preço passar do pico anterior com confirmação."},
   new WinPlan{Id="segunda-onda",Name="Segunda onda",Rule=WinRule.Second,Text="Como a atual. Depois da parcial, compra meia entrada se o preço recuar 5% e passar do pico com confirmação."}};
 }

 // One order: part of the first quantity bought (a second purchase counts from its own), price and money that left or came back.
 public struct WinOrder {public DateTime At;public bool Buy,Extra;public double Share,Price,Money;public string Why;}

 // What happened to one operation with one plan, beyond the final result.
 public sealed class WinOutcome {
  public LabOutcome Base;public readonly List<WinOrder> Log=new List<WinOrder>();public int Orders{get{return Log.Count;}} public double Invested,Proceeds,Open,Best,Worst,High,Low,DollarHours,RunnerStart;public double? RunnerEnd;public DateTime? Recovered;public bool Added;
  public readonly List<DateTime[]> Held=new List<DateTime[]>();
  // Result if everything still open were worth nothing. For a position closed it is the result itself.
  public double Floor{get{return Proceeds-Invested;}}
  public double GiveBack{get{return Math.Max(0,Best-Base.Net);}}
  // The part that stayed after the trailing was sold for almost nothing.
  public bool RunnerLost{get{return RunnerStart>0&&RunnerEnd.HasValue&&RunnerEnd.Value<=RunnerStart*.1;}}
  public bool Holding(DateTime at){return Held.Any(h=>h[0]<=at&&at<h[1]);}
 }

 // Follows one operation after its purchase, with the calculations of the agent. A decision only uses quotes already read.
 public sealed class WinRun {
  sealed class Lot {public Position P;public WinPlan Plan;public double Kept=1,Peak,PeakLiquidity;public bool Runner,Main;public int Steps;}
  readonly LabCase c;readonly WinPlan plan;readonly ReplaySettings s;readonly WinOutcome r=new WinOutcome();readonly CostSheet bought=new CostSheet(),sold=new CostSheet();
  readonly List<Lot> lots=new List<Lot>();readonly List<MarketSample> minutes=new List<MarketSample>();DateTime now,priced,entry,ended;MarketSample last;double net,low;string why;bool partial;
  // Second purchase, by the same steps as the first: the signal, another photograph that confirms it, and one more that fills it.
  bool waiting,dipped,used;double top;PendingPaper signal,order;
  WinRun(LabCase c,WinPlan plan,ReplaySettings s){this.c=c;this.plan=plan;this.s=s;}

  // first = the same operation in the strategy laboratory, with its costs. It decides the purchase, so every plan starts from the same one.
  public static WinOutcome Of(LabCase c,WinPlan plan,ReplaySettings s,LabOutcome first){
   if(first.Fills==null)return new WinOutcome{Base=first};var x=new WinRun(c,plan,s){entry=first.Entry};x.priced=first.Entry;
   foreach(var q in c.Path){if(x.last==null||q.Q.Seen>=x.last.Seen)x.last=q.Q;if(q.Now<first.Entry)continue;if(q.Now==first.Entry){x.now=q.Now;x.Buy(x.last,s.Amount,true);continue;}if(x.lots.Count==0&&!x.waiting)break;var end=x.Step(q);if(end.HasValue)return x.Say(end.Value);}
   return x.Say(x.lots.Count==0&&!x.waiting?LabState.Closed:c.Ended?LabState.Gap:LabState.Open);
  }
  WinOutcome Say(LabState state){
   if(state!=LabState.Closed)foreach(var h in r.Held.Where(h=>h[1]==DateTime.MaxValue))h[1]=priced;r.High=high/start*100-100;r.Low=bottom/start*100-100;r.Worst=low;
   r.Base=new LabOutcome{State=state,Why=why??"",Net=state==LabState.Closed?r.Proceeds-r.Invested:0,Entry=entry,Exit=state==LabState.Closed?ended:now,Partial=partial,In=bought,Out=sold,Low=low};return r;
  }
  double start,high,bottom;
  void Buy(MarketSample q,double amount,bool main){
   var sheet=CostSheet.Buy(amount,s.Gas,s.Fee,s.Slip,q.BuyTax,q.Liquidity);net=PaperMath.Buy(amount,s.Gas,s.Fee,s.Slip,q.BuyTax,q.Liquidity);bought.Add(sheet);r.Invested+=amount;r.Log.Add(new WinOrder{At=now,Buy=true,Extra=!main,Share=1,Price=q.Price,Money=amount});
   // A second purchase keeps the deadline of the first one.
   lots.Add(new Lot{Main=main,Plan=main?plan:WinPlan.All[0],Peak=q.Price,PeakLiquidity=q.Liquidity,P=new Position{Address=q.Address,EntryPair=q.Pair,EntryDex=q.Dex,Strategy=q.Setup??"Laboratório",EntryProfile=q.Profile,MaxMinutes=c.Minutes,Qty=net/q.Price,Cost=amount,InitialCost=amount,EntryPrice=q.Price,EntryLiquidity=q.Liquidity,LastSellTax=q.SellTax,Created=entry}});
   if(main){start=high=bottom=q.Price;minutes.Add(q);}else r.Added=true;if(!r.Held.Any(h=>h[1]==DateTime.MaxValue))r.Held.Add(new[]{now,DateTime.MaxValue});
  }
  double Value(Lot l,MarketSample q,double part){return PaperMath.Sell(l.P.Qty*part*q.Price,s.Gas,s.Fee,s.Slip,q.SellTax??l.P.LastSellTax,q.Liquidity,q.Blocked);}
  // Sells a part of what the lot still has. With 1 the lot ends.
  void Sell(Lot l,MarketSample q,double part,string reason){
   var p=l.P;double money=Value(l,q,part);sold.Add(CostSheet.Sell(p.Qty*part*q.Price,s.Gas,s.Fee,s.Slip,q.SellTax??p.LastSellTax,q.Liquidity,q.Blocked));p.Proceeds+=money;r.Proceeds+=money;r.Log.Add(new WinOrder{At=now,Extra=!l.Main,Share=l.Kept*part,Price=q.Price,Money=money,Why=reason??(l.Steps>0?"Liquidez caindo":"Alvo")});if(l.Runner)r.RunnerEnd=(r.RunnerEnd??0)+money;
   if(!r.Recovered.HasValue&&r.Proceeds>=r.Invested)r.Recovered=now;if(part>=1){lots.Remove(l);why=reason;ended=now;if(lots.Count==0)r.Held.Last()[1]=now;return;}p.Qty*=1-part;p.Cost*=1-part;l.Kept*=1-part;
  }
  // The rest of the lot stops following the trailing and starts to follow the rules of the part that stays.
  void Stay(Lot l,MarketSample q){l.Runner=true;r.RunnerStart+=Value(l,q,1);}

  LabState? Step(LabQuote x){
   var q=last;var before=now;now=x.Now;foreach(var l in lots)r.DollarHours+=l.P.Cost*(now-before).TotalHours;
   if(now-q.Seen>TimeSpan.FromSeconds(LabRun.Fresh)||q.Seen>now||q.Suspect)return null;
   // The deadline also ends the wait for another purchase.
   if(lots.Count==0&&(now-entry).TotalMinutes>=StudyRules.Duration(c.Minutes)){waiting=false;return now-priced>TimeSpan.FromSeconds(LabRun.Hole)?LabState.Gap:LabState.Closed;}
   if(!q.Blocked&&(!(q.Liquidity>0)||!(q.Price>0)||lots.Any(l=>!(q.SellTax??l.P.LastSellTax).HasValue)))return null;
   double quiet=(now-priced).TotalSeconds;if(quiet>LabRun.Hole)return LabState.Gap;priced=now;if(q.SellTax.HasValue)foreach(var l in lots)l.P.LastSellTax=q.SellTax;
   if(q.Seen>minutes[minutes.Count-1].Seen)minutes.Add(q);while(minutes.Count>0&&now-minutes[0].Seen>TimeSpan.FromMinutes(WinPlan.VolMinutes+2))minutes.RemoveAt(0);if(minutes.Count==0)minutes.Add(q);
   if(lots.Count>0){high=Math.Max(high,q.Price);bottom=Math.Min(bottom,q.Price);r.Open=lots.Sum(l=>Value(l,q,1));double all=r.Proceeds+r.Open-r.Invested;r.Best=Math.Max(r.Best,all);low=Math.Min(low,all);}
   bool main=lots.Any(l=>l.Main),grown=partial;foreach(var l in lots.ToArray())Manage(l,q,quiet);r.Open=lots.Sum(l=>Value(l,q,1));
   if(main&&!lots.Any(l=>l.Main)){
    // Only a winner that ended by the trailing waits for a recovery. An alert, a lost pool or a stop never does.
    waiting=plan.Rule==WinRule.Again&&partial&&why=="Trailing stop";top=high;signal=order=null;
   }else if(waiting||plan.Rule==WinRule.Second&&grown&&main&&!used)Return(q,x.Held);
   return lots.Count==0&&!waiting?LabState.Closed:(LabState?)null;
  }
  void Manage(Lot l,MarketSample q,double quiet){
   var p=l.P;var way=l.Plan;double all=Value(l,q,1),net=(all/p.Cost-1)*100,whole=ExitRules.Whole(p,all),age=(now-p.Created).TotalMinutes;bool free=l.Runner;double? near=null;
   if(p.Partial&&!l.Runner&&way.Rule==WinRule.Volatility)near=Swing();double? support=p.Partial&&!l.Runner&&way.Rule==WinRule.Structure?Support(q.Seen):null;if(near.HasValue||support.HasValue)free=true;
   l.Peak=Math.Max(l.Peak,q.Price);l.PeakLiquidity=Math.Max(l.PeakLiquidity,q.Liquidity);
   string end=ExitRules.Close(p,net,whole,q.Liquidity,q.Alert,age,s.TakeProfit,s.Stop,free?double.PositiveInfinity:s.Trail,s.Dynamic);
   if(end==null&&near.HasValue&&q.Price<l.Peak*(1-near.Value))end="Trailing por volatilidade";if(end==null&&support.HasValue&&q.Price<support.Value)end="Perda de estrutura";
   if(end==null&&l.Runner&&quiet>WinPlan.Quiet)end="Parcela: preço faltou por mais de "+WinPlan.Quiet+" s";if(end==null&&l.Runner&&q.Price<=l.Peak*(1-WinPlan.RunnerFall))end="Parcela: devolveu "+WinPlan.RunnerFall*100+"% do pico";
   if(end=="Trailing stop"&&way.Runner>0&&!l.Runner){
    // The part that stays is sold too when it is not worth its own order.
    double part=1-way.Runner/l.Kept;if(Value(l,q,1-part)>0){Sell(l,q,part,end);Stay(l,q);return;}
   }
   if(end!=null){Sell(l,q,1,end);return;}
   if(ExitRules.TakePartial(p,net,s.TakeProfit,s.Dynamic)){
    double part=way.First;if(way.Recover){double a=0,b=1;for(int i=0;i<60;i++){double m=(a+b)/2;if(Value(l,q,m)<p.InitialCost)a=m;else b=m;}part=b;if(!(Value(l,q,1-part)>0))part=1;}
    if(l.Main)partial=true;p.Partial=true;if(part>=1){Sell(l,q,1,"Capital recuperado sem sobra");return;}Sell(l,q,part,null);p.PeakPnl=whole;if(way.Recover)Stay(l,q);return;
   }
   if(s.Dynamic&&p.Partial&&whole>p.PeakPnl)p.PeakPnl=whole;
   if(way.Rule==WinRule.Liquidity&&p.Partial&&l.PeakLiquidity>0){double left=q.Liquidity/l.PeakLiquidity;if(left<=1-WinPlan.Thin2)Sell(l,q,1,"Liquidez caindo");else if(l.Steps==0&&left<=1-WinPlan.Thin1){l.Steps=1;if(Value(l,q,.5)>0)Sell(l,q,.5,null);}}
  }
  // Last price of each whole minute, without the current one. A minute without a quote stays empty.
  double?[] Closes(int count,DateTime at){long m=at.Ticks/TimeSpan.TicksPerMinute;return Enumerable.Range(1,count).Select(i=>{var a=minutes.Where(q=>q.Seen.Ticks/TimeSpan.TicksPerMinute==m-i&&q.Price>0).ToArray();return a.Length==0?(double?)null:a[a.Length-1].Price;}).ToArray();}
  double? Swing(){
   var a=Closes(WinPlan.VolMinutes+1,now);double sum=0;int n=0;for(int i=0;i+1<a.Length;i++)if(a[i].HasValue&&a[i+1].HasValue){double d=Math.Log(a[i].Value/a[i+1].Value);sum+=d*d;n++;}
   return n<WinPlan.VolNeeded?(double?)null:Math.Max(WinPlan.VolLeast,Math.Min(WinPlan.VolMost,WinPlan.VolTimes*Math.Sqrt(sum/n*WinPlan.VolMinutes)));
  }
  double? Support(DateTime at){
   long m=at.Ticks/TimeSpan.TicksPerMinute;var a=Enumerable.Range(1,WinPlan.LowMinutes).Select(i=>minutes.Where(q=>q.Seen.Ticks/TimeSpan.TicksPerMinute==m-i&&q.Price>0).Select(q=>(double?)q.Price).DefaultIfEmpty(null).Min()).Where(v=>v.HasValue).ToArray();return a.Length<WinPlan.LowNeeded?null:a.Min();
  }
  // held = another pool of the token is under suspicion, which also stops a purchase in the agent.
  void Return(MarketSample q,bool held){
   if(!waiting){if(top==0)top=high;if(q.Price<=high*(1-WinPlan.Pullback)&&signal==null&&order==null){dipped=true;top=high;}if(!dipped)return;}
   bool good=q.Price>top&&q.Buys>q.Sells&&!held&&!q.Blocked&&!q.Alert&&q.BuyTax.HasValue&&q.SellTax.HasValue;
   if(order!=null){
    if(now-order.Time>TimeSpan.FromSeconds(45))order=null;else if(q.Seen<=order.Time||now-q.Seen>TimeSpan.FromSeconds(LabRun.Fills)||WatchRules.SamePhoto(order,q.Price,q.Volume,q.Buys,q.Sells))return;
    else{var o=order;order=null;double amount=waiting?s.Amount:s.Amount*WinPlan.SecondShare;if(good&&Math.Abs(q.Price/o.Price-1)*100<=s.Tolerance&&PaperMath.Buy(amount,s.Gas,s.Fee,s.Slip,q.BuyTax,q.Liquidity)>0){waiting=false;used=true;Buy(q,amount,false);}return;}
   }
   if(signal!=null){
    if(now-signal.Time>TimeSpan.FromSeconds(90))signal=null;else if(q.Seen<=signal.Time||now-q.Seen>TimeSpan.FromSeconds(LabRun.Confirms)||(now-signal.Time).TotalSeconds<8||WatchRules.SamePhoto(signal,q.Price,q.Volume,q.Buys,q.Sells))return;else{signal=null;if(good)order=Plan(q);return;}
   }
   if(good)signal=Plan(q);
  }
  PendingPaper Plan(MarketSample q){return new PendingPaper{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Time=now,QuoteSeen=q.Seen,Price=q.Price,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells};}
 }

 // The price after the final sale of the strategy in use. An empty horizon was not observed: it is not a fall and not a rise.
 public sealed class WinAfter {
  public static readonly int[] Marks={5,15,30,60,120};public const int Near=90;public const double Move=20;
  public DateTime Exit;public double Price;public double?[] Change=new double?[Marks.Length];public DateTime? Up,Down;public double? Max,Min;public bool Whole;
  public static WinAfter Of(LabCase c,LabOutcome o){
   var r=new WinAfter{Exit=o.Exit,Price=o.Fills[o.Fills.Count-1].Price};if(!(r.Price>0))return null;var prior=o.Exit;double hole=0;
   foreach(var x in c.Path.Concat(c.Tail)){
    if(x.Now<=o.Exit||x.Q.Suspect||!(x.Q.Price>0)||!(x.Q.Liquidity>0)||x.Q.Seen<=o.Exit||x.Now-x.Q.Seen>TimeSpan.FromSeconds(LabRun.Fresh))continue;double t=(x.Now-o.Exit).TotalSeconds,v=(x.Q.Price/r.Price-1)*100;if(t>Marks[Marks.Length-1]*60+Near)break;
    for(int i=0;i<Marks.Length;i++)if(!r.Change[i].HasValue&&t>=Marks[i]*60&&t<=Marks[i]*60+Near)r.Change[i]=v;if(t>Marks[Marks.Length-1]*60)continue;
    hole=Math.Max(hole,(x.Now-prior).TotalSeconds);prior=x.Now;r.Max=Math.Max(r.Max??v,v);r.Min=Math.Min(r.Min??v,v);if(!r.Up.HasValue&&v>=Move)r.Up=x.Now;if(!r.Down.HasValue&&v<=-Move)r.Down=x.Now;}
   // Followed for the two hours, without a hole that could hide a move.
   r.Whole=hole<=LabRun.Hole&&(prior-o.Exit).TotalMinutes>=Marks[Marks.Length-1]-Near/60.0;return r;
  }
 }

 public sealed class WinCase {public LabCase Case,Play;public WinOutcome[] All;public WinAfter After;}
 public sealed class WinRow {
  public WinPlan Plan;public LabStats Stats;public int Ops,Better,Worse,Orders,Partials,Recovered,Runners,RunnersLost,Added,Continued,Caught,Unknown;public double Gain,Pain,Net,Gas,Other,DollarHours,FloorNet;public double? Factor,Best,GiveBack,Up,Down;
  public SizedWallet Wallet,Reference;
  public double? Each(double v){return Ops==0?(double?)null:v/Ops;}
 }

 // The same purchases with ten ways of managing what comes after the target. Describes the first period and checks one choice in the second.
 public sealed class WinReport {
  public const string Mark="vencedoras";
  public LabReport From,Judge;public string Issue;public readonly List<WinCase> Cases=new List<WinCase>();public readonly List<WinRow> Rows=new List<WinRow>();
  public static WinReport Of(LabReport from,LabLook[] looks,Func<bool> stop=null){
   var r=new WinReport{From=from,Issue=from.Issue};if(r.Issue==null&&!from.Settings.Dynamic)r.Issue="A venda parcial com trailing está desligada. Sem ela não há posição vencedora para comparar.";if(r.Issue!=null)return r;
   var s=from.Settings;var worse=s.Stress();var same=new LabVariant();
   foreach(var c in from.Cases){
    if(stop!=null&&stop())return null;var a=LabRun.Of(c,same,s,null,true);var b=LabRun.Of(c,same,worse,null,true);var w=new WinCase{Case=c,All=WinPlan.All.Select(p=>WinRun.Of(c,p,s,a)).ToArray()};
    w.Play=new LabCase{Address=c.Address,Symbol=c.Symbol,Pair=c.Pair,Dex=c.Dex,Book=c.Book,Signal=c.Signal,Forced=c.Forced,Free=c.Free,Recorded=c.Recorded,Minutes=c.Minutes,Until=c.Until,Ended=c.Ended,Part=c.Part,Base=w.All.Select(o=>o.Base).ToArray(),Worse=WinPlan.All.Select(p=>WinRun.Of(c,p,worse,b).Base).ToArray()};
    if(a.State==LabState.Closed)w.After=WinAfter.Of(c,a);r.Cases.Add(w);
   }
   r.Judge=from.Again(Mark,WinPlan.All.Select(p=>new LabVariant{Id=p.Id,Group="Gestão",Name=p.Name}).ToList(),r.Cases.Select(c=>c.Play),looks);
   // Only the first period is described, so that the second one stays hidden for every plan but the chosen one.
   var early=r.Cases.Where(c=>c.Case.Part==0).ToArray();for(int i=0;i<WinPlan.All.Length;i++)r.Rows.Add(r.Row(early,i));return r;
  }
  static double? Middle(IEnumerable<double> a){return ReportMath.Median(a.Select(v=>(double?)v).ToArray());}
  WinRow Row(WinCase[] cases,int v){
   var x=new WinRow{Plan=WinPlan.All[v],Stats=Judge.Develop[v]};var mine=new List<SizedTrade>();var own=new List<SizedTrade>();var outs=new List<WinOutcome>();
   foreach(var c in cases){
    var o=c.All[v];var a=c.All[0];if(a.Base.State==LabState.Closed&&o.Base.State!=LabState.Closed){x.Unknown++;x.FloorNet+=o.Floor-a.Base.Net;}if(o.Base.State!=LabState.Closed||a.Base.State!=LabState.Closed)continue;
    outs.Add(o);x.Ops++;double d=o.Base.Net-a.Base.Net;x.FloorNet+=d;x.Net+=o.Base.Net;if(d>1e-9){x.Better++;x.Gain+=d;}else if(d<-1e-9){x.Worse++;x.Pain-=d;}
    x.Orders+=o.Orders;x.Gas+=o.Base.In.Gas+o.Base.Out.Gas;x.Other+=o.Base.In.Total()+o.Base.Out.Total()-o.Base.In.Gas-o.Base.Out.Gas;x.DollarHours+=o.DollarHours;if(o.Added)x.Added++;
    if(o.Base.Partial){x.Partials++;if(o.RunnerStart>0){x.Runners++;if(o.RunnerLost)x.RunnersLost++;}}if(o.Recovered.HasValue&&o.Recovered.Value<o.Base.Exit)x.Recovered++;
    if(c.After!=null&&a.Base.Partial&&c.After.Up.HasValue){x.Continued++;if(o.Holding(c.After.Up.Value))x.Caught++;}
    Func<LabOutcome,SizedTrade> trade=y=>new SizedTrade{Address=c.Case.Address,Signal=c.Case.Signal,Entry=y.Entry,Exit=y.Exit,Net=y.Net,Score=c.Case.Base[0].Score,Row=c.Case.Base[0].Row};mine.Add(trade(o.Base));own.Add(trade(a.Base));}
   var won=outs.Where(o=>o.Base.Partial).ToArray();x.Best=Middle(won.Select(o=>o.Best));x.GiveBack=Middle(won.Select(o=>o.GiveBack));x.Up=Middle(outs.Select(o=>o.High));x.Down=Middle(outs.Select(o=>o.Low));
   double plus=outs.Where(o=>o.Base.Net>0).Sum(o=>o.Base.Net),minus=-outs.Where(o=>o.Base.Net<0).Sum(o=>o.Base.Net);x.Factor=minus>0?plus/minus:(double?)null;
   double begin=SizedWallet.Start(From.Book);x.Wallet=SizedWallet.Of(mine,From.Settings.Amount,From.Settings,begin,1);x.Reference=SizedWallet.Of(own,From.Settings.Amount,From.Settings,begin,1);return x;
  }
  // Every closed operation of the strategy in use, in both periods: this is about the market after the sale, not about a plan.
  public WinAfter[] After(bool winners){return Cases.Where(c=>c.After!=null&&(!winners||c.All[0].Base.Partial)).Select(c=>c.After).ToArray();}
 }

 public partial class MainForm {
  Grid winPlans,winRisks,winAfter,winOps;Label winState,winAdvice;WinReport wins;int winPick;string winIssue;bool winBusy;
  const string WinRules="Experimental, sobre capturas já gravadas. Todas as formas usam a mesma compra, o mesmo stop e o mesmo prazo. A parcela que continua segue em risco e pode perder tudo. Nada aqui muda o agente nem indica lucro futuro.";
  Control BuildWinners(){
   winPlans=G("Gestão","Ops","Sem desfecho","Líquido médio","Diferença","Intervalo de 95%","Fator lucro","Custos piores","Melhorou","Piorou","Continuação","Situação","Validação").Widths(170,44,78,80,70,112,68,80,92,92,76,170,96).Right(1,2,3,4,6,7,8,9,10,12);winPlans.Empty="Execute a comparação para ver a mesma compra com cada forma de gestão.";
   winRisks=G("Gestão","Ordens","Gás","Outros custos","Devolveu","Capital de volta","Parcela perdida","US$-hora","Se faltar, zero","Compras","Queda").Widths(150,52,52,80,66,92,92,64,88,70,64).Right(1,2,3,4,5,6,7,8,9,10);winRisks.Empty="Custo, risco e capital ocupado por cada forma.";
   winAfter=G("Depois da venda","Observadas","Mediana","Subiu 20%","Caiu 20%").Widths(110,84,70,76,76).Right(1,2,3,4);winAfter.Empty="Preço depois da venda final da estratégia atual.";
   winOps=G("Entrada","Token","Atual","Esta","Diferença","Maior alta","Maior queda","2 h depois","Saída desta").Widths(84,70,60,60,72,74,78,74,150).Right(2,3,4,5,6,7);winOps.Empty="As operações aparecem aqui.";
   winPlans.SelectionChanged+=delegate{if(winPlans.SelectedRows.Count>0&&winPlans.SelectedRows[0].Tag is int&&(int)winPlans.SelectedRows[0].Tag!=winPick){winPick=(int)winPlans.SelectedRows[0].Tag;RenderWinOps();}};
   winState=L("");winAdvice=L("");winState.MaximumSize=winAdvice.MaximumSize=new Size(Theme.S(1150),0);var side=new Deck(true,8);side.Add(Frame(winAfter),1,110).Add(Frame(winOps),1.2,110);var low=new Deck(false,8);low.Add(Frame(winRisks),1.25,480).Add(side,1,420);var body=new Deck(true,8);body.Add(Frame(winPlans),1,190).Add(low,1.1,230);
   // The page draws itself when it is opened and when a study ends.
   winPlans.VisibleChanged+=delegate{if(winPlans.Visible)RenderWinners();};
   return Stack(body,Strip(B("Comparar gestões",RunWinners,Tone.Primary,"play"),B("Exportar CSV",()=>{if(wins==null||wins.Issue!=null)Notify("Execute a comparação antes de exportar.","info",Theme.Cyan,false);else SaveCsv("bnb-laboratorio-vencedoras.csv",WriteWinners);},Tone.Quiet,"download"),winAdvice),Strip(winState));
  }
  async void RunWinners(){
   if(winBusy||labBusy)return;winBusy=labBusy=true;winIssue=labIssue=null;RenderWinners();
   try{var input=LabInput();var looks=input.Looks;var done=await Task.Run(()=>{var r=LabReport.Run(input,()=>closing);return r==null?null:WinReport.Of(r,looks,()=>closing);});if(closing||IsDisposed||done==null)return;wins=done;winPick=done.Issue==null?done.Judge.Chosen:0;if(done.Issue==null&&done.Judge.Chosen>0)KeepLook(done.Judge);}
   catch(Exception e){winIssue="A comparação falhou: "+e.Message;}finally{winBusy=labBusy=false;winIssue=winIssue??labIssue;}
   RenderWinners();
  }
  void RenderWinners(){
   if(winPlans==null||!winPlans.Visible)return;winAdvice.ForeColor=Theme.Text2;winState.ForeColor=Theme.Text3;winState.Text=WinRules;if(winBusy){winAdvice.Text="Comparando em segundo plano…";return;}
   var r=wins;string flaw=winIssue??(r==null?null:r.Issue);if(r==null||r.Issue!=null){foreach(var g in new[]{winPlans,winRisks,winAfter,winOps})g.Sync(new GridRow[0]);winAdvice.Text=flaw??"Usa a carteira e a origem escolhidas na aba Estratégias.";if(flaw!=null)winAdvice.ForeColor=Theme.Amber;return;}
   var j=r.Judge;winPlans.Sync(r.Rows.Select((x,i)=>{
    var s=x.Stats;var second=j.Validate[i];bool any=s.Pairs>0;string state=i>0&&i==j.Chosen?"Escolhida para validar":j.State(i);
    var row=new GridRow(i,x.Plan.Name,s.Pairs,s.Unknown,any?Cents(s.Mean):Fmt.None,i==0||!any?Fmt.None:Cents(s.DiffMean),i==0||s.Groups<2||s.Changed==0?Fmt.None:Cents(s.Low)+" a "+Cents(s.High),x.Factor.HasValue?x.Factor.Value.ToString("0.00",CultureInfo.InvariantCulture):Fmt.None,any?Cents(s.WorseMean):Fmt.None,i==0?Fmt.None:x.Better+" ("+Cents(x.Gain)+")",i==0?Fmt.None:x.Worse+" ("+Cents(-x.Pain)+")",x.Continued==0?Fmt.None:x.Caught+" de "+x.Continued,state,second==null?"Oculta":second.Pairs==0?"Sem dados":Cents(i==0?second.Mean:second.DiffMean)+" ("+second.Pairs+")");
    if(any){row.Tint(3,Sign(s.Mean)).Tint(7,Sign(s.WorseNet));if(i>0)row.Tint(4,Sign(s.DiffMean));}
    return row.Key(1,s.Pairs).Tip(0,x.Plan.Text).Tip(10,"Vencedoras em que o preço subiu mais "+WinAfter.Move+"% depois da venda final da atual, e em quantas delas esta forma ainda tinha tokens naquele momento.").Tip(11,state).Tip(12,second==null?"A validação só aparece para a forma escolhida no desenvolvimento.":"Diferença média na validação. Chance de surgir por acaso: "+(second.P*100).ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+"%.").Tint(11,i>0&&i==j.Chosen?Theme.Cyan:state.StartsWith("Amostra",StringComparison.Ordinal)||state=="Sem dados"?Theme.Amber:Theme.Text2);}).ToArray());
   winRisks.Sync(r.Rows.Select((x,i)=>{bool any=x.Ops>0;Func<double,string> each=v=>any?Cost4(v/x.Ops):Fmt.None;return new GridRow(i,x.Plan.Name,any?((double)x.Orders/x.Ops).ToString("0.0",CultureInfo.InvariantCulture):Fmt.None,each(x.Gas),each(x.Other),x.GiveBack.HasValue?Fmt.Money(x.GiveBack):Fmt.None,any?x.Recovered+" de "+x.Ops:Fmt.None,x.Runners==0?Fmt.None:x.RunnersLost+" de "+x.Runners,any?(x.DollarHours/x.Ops).ToString("0.0",CultureInfo.InvariantCulture):Fmt.None,i==0||!any?Fmt.None:Cents(x.FloorNet/(x.Ops+x.Unknown)),any?x.Wallet.Taken+" de "+x.Ops:Fmt.None,any?Fmt.Money(x.Wallet.Drawdown):Fmt.None)
     .Tip(3,"Taxa da DEX, imposto, desvio e impacto, por operação.").Tip(4,"Mediana, nas vencedoras, entre o maior resultado visto com a posição aberta e o resultado final.").Tip(5,"Operações em que as vendas já tinham devolvido todo o valor gasto antes da última venda.").Tip(6,"Parcelas vendidas por no máximo 10% do que valiam quando ficaram.").Tip(7,"Capital ainda aplicado, multiplicado pelo tempo. É o dinheiro que não estava livre para outra compra.").Tip(8,"Diferença média para a atual se tudo o que ficou sem cotação valesse zero.").Tip(9,"Compras que caberiam nos limites, em uma conta simples. A atual, nas mesmas operações: "+x.Reference.Taken+", com resultado de "+Cents(x.Reference.Net)+". Esta: "+Cents(x.Wallet.Net)+".").Tip(10,"Maior queda da carteira nessa conta, só ao encerrar. A atual: "+Fmt.Money(x.Reference.Drawdown)+".");}).ToArray());
   var after=r.After(true);winAfter.Sync(WinAfter.Marks.Select((m,i)=>{var a=after.Where(x=>x.Change[i].HasValue).Select(x=>x.Change[i].Value).ToArray();return new GridRow(m,m+" min",a.Length+" de "+after.Length,a.Length==0?Fmt.None:Fmt.Change(ReportMath.Median(a.Select(v=>(double?)v).ToArray())),a.Length==0?Fmt.None:a.Count(v=>v>=WinAfter.Move).ToString(),a.Length==0?Fmt.None:a.Count(v=>v<=-WinAfter.Move).ToString()).Key(0,m).Tip(1,"Só vencedoras. Sem cotação perto do horário, o caso fica fora e não conta como queda nem como alta. Tokens que somem costumam ser os piores.");}).ToArray());
   winAdvice.Text=winIssue??j.Verdict+". "+j.Advice;winAdvice.ForeColor=j.Verdict=="Candidata a nova coleta"&&winIssue==null?Theme.Green:Theme.Amber;
   int won=r.Cases.Count(c=>c.All[0].Base.State==LabState.Closed&&c.All[0].Base.Partial);winState.Text=Names.Label(j.Book)+", "+j.Source.ToLowerInvariant()+". "+j.Total+" oportunidades, "+j.NoQuote+" sem cotação, "+won+" vencedoras encerradas. Desenvolvimento até "+j.Cut.ToLocalTime().ToString("dd/MM HH:mm")+". Validações já vistas: "+j.Looks+". "+WinRules;RenderWinOps();
  }
  static string Cost4(double v){return v.ToString("0.000",CultureInfo.InvariantCulture);}
  bool WinHidden(LabCase c){return c.Part==1&&winPick!=0&&winPick!=wins.Judge.Chosen;}
  void RenderWinOps(){
   if(wins==null||wins.Issue!=null)return;int v=winPick;winOps.Sync(wins.Cases.Where(c=>c.All[0].Base.Fills!=null||c.All[0].Orders>0).OrderByDescending(c=>c.Case.Signal).Take(500).Select(c=>{
    var a=c.All[0].Base;bool hide=WinHidden(c.Case);var o=c.All[v];double? diff=!hide&&a.Known&&o.Base.Known?o.Base.Net-a.Net:(double?)null;double? late=c.After==null?null:c.After.Change[WinAfter.Marks.Length-1];
    return new GridRow(c,a.Entry.ToLocalTime().ToString("dd/MM HH:mm"),c.Case.Symbol,a.Known?Cents(a.Net):Fmt.None,hide?"Oculta":o.Base.Known?Cents(o.Base.Net):Fmt.None,Cents(diff),hide?"Oculta":Fmt.Change(o.High),hide?"Oculta":Fmt.Change(o.Low),late.HasValue?Fmt.Change(late):Fmt.None,hide?"Oculta na validação":o.Base.Text).Key(0,a.Entry.Ticks).Tint(2,Sign(a.Net)).Tint(3,hide?Theme.Text3:Sign(o.Base.Net)).Tint(4,Sign(diff)).Tip(5,"Preço, do maior ponto com a posição aberta até a entrada.").Tip(6,"Preço, do menor ponto com a posição aberta até a entrada.").Tip(8,hide?"":o.Base.Text+". Ainda aberto na última leitura: "+(o.Base.State==LabState.Closed?"nada":Fmt.Money(o.Open)+", com "+Fmt.Money(o.Proceeds)+" já recebidos")+".");}).ToArray());
  }
  // One line per operation and plan. What was not observed stays empty, and a hidden validation stays hidden.
  void WriteWinners(string path){File.WriteAllText(path,WinCsv(wins,c=>i=>c.Part==1&&i!=0&&i!=wins.Judge.Chosen),new UTF8Encoding(true));}
  static string WinCsv(WinReport r,Func<LabCase,Func<int,bool>> hidden){
   var s=new StringBuilder("origem,carteira,periodo,sinal_utc,ca,par,token,gestao,estado,motivo,entrada_utc,saida_utc,parcial,ordens,investido_usd,recebido_usd,aberto_usd,liquido_usd,liquido_custos_piores_usd,atual_usd,gas_usd,taxa_dex_usd,imposto_usd,desvio_usd,impacto_usd,venda_bloqueada_usd,mfe_preco_pct,mae_preco_pct,maior_resultado_usd,pior_resultado_usd,devolucao_usd,capital_de_volta_utc,dolar_hora,parcela_inicio_usd,parcela_fim_usd,compra_extra,se_faltar_zero_usd,depois_5m_pct,depois_15m_pct,depois_30m_pct,depois_60m_pct,depois_120m_pct,depois_max_pct,depois_min_pct,depois_completo").AppendLine();
   foreach(var c in r.Cases)for(int i=0;i<WinPlan.All.Length;i++){
    var o=c.All[i];var b=o.Base;bool hide=hidden(c.Case)(i),any=!hide&&o.Orders>0,done=any&&b.State==LabState.Closed;Func<object,object> has=v=>any?v:null;var a=c.All[0].Base;var n=c.After;Func<Func<CostSheet,double>,object> cost=f=>any?(object)(f(b.In)+f(b.Out)):null;
    s.AppendLine(string.Join(",",new object[]{r.From.Source,r.From.Book,PartName(c.Case),c.Case.Signal,c.Case.Address,c.Case.Pair,c.Case.Symbol,WinPlan.All[i].Id,hide?"Oculta na validacao":b.State.ToString(),hide?"":b.Why,has(b.Entry),done?(object)b.Exit:null,has(b.Partial),has(o.Orders),has(o.Invested),has(o.Proceeds),any&&!done?(object)o.Open:null,hide||!b.Known?null:(object)b.Net,hide||!c.Play.Worse[i].Known?null:(object)c.Play.Worse[i].Net,a.Known?(object)a.Net:null,cost(x=>x.Gas),cost(x=>x.Fee),cost(x=>x.Tax),cost(x=>x.Slip),cost(x=>x.Impact),cost(x=>x.Blocked),has(o.High),has(o.Low),has(o.Best),has(o.Worst),done?(object)o.GiveBack:null,has(o.Recovered),has(o.DollarHours),any&&o.RunnerStart>0?(object)o.RunnerStart:null,has(o.RunnerEnd),has(o.Added),has(o.Floor)}
     .Concat(n==null?new object[8]:n.Change.Select(v=>(object)v).Concat(new object[]{n.Max,n.Min,n.Whole})).Select(DiagnosticsLog.Cell)));}
   return s.ToString();
  }
 }
}
