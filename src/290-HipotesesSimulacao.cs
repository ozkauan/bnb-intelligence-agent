using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Round P2.1. The program writes hypotheses of improvement and tests each one in Shadow, beside the agent. Nothing here buys, sells or changes a rule, and the engine reads nothing from here.

 // One quote as the program knew it. Ok = false: something arrived that can't be used, and it never becomes a price.
 public sealed class IdeaPoint {public DateTime Known;public double Price;public double? Liquidity,SellTax,DepthUsd,RealUsd,FeePct;public bool Ok=true,Alert,Blocked;}
 // One opportunity of one network: a position that the agent opened, or a token that it refused. Traits = what was known at the decision, by name; null = unknown.
 public sealed class IdeaCase {
  public string Id="",Chain="",Cohort="",Wallet="",Strategy="",Contract="",Creator="",Symbol="";
  public bool Entered;                 // the agent bought it
  public bool Safe;                    // the audit of the contract approved it. Unknown is false
  public string[] Reasons=new string[0]; // of a refusal: all of them, and not only the first
  public DateTime Decided,Executed;    // UTC. Executed only when it was bought
  public AssetKey Asset;public string[] Labels=new string[0];public double? Network,Deposit; // Labels = the format of the pool, as the source names it. Network = what the network charged for the purchase
  public double? BuyTax,Recorded,Spent,Quantity;  // Quantity = tokens that the purchase gave. Recorded = net result of the finished paper position, in dollars
  public bool Ended;                   // nothing more will arrive: the follow is over
  public Dictionary<string,double?> Traits=new Dictionary<string,double?>(StringComparer.Ordinal);
  public int MaxMinutes;               // the deadline that this position had. 0 = the one of the rules
  // The quotes are in the disk. They are read only when somebody asks a question about this opportunity.
  public Func<List<IdeaPoint>> Load;List<IdeaPoint> path;public List<IdeaPoint> Path{get{return path??(path=Load==null?new List<IdeaPoint>():Load());}set{path=value;}}
  public double? Trait(string name){double? v;return Traits.TryGetValue(name,out v)&&v.HasValue&&!double.IsNaN(v.Value)&&!double.IsInfinity(v.Value)?v:null;}
  // Tokens of one creator rise and fall together. Without a known creator the contract is the group.
  public string Group{get{return string.IsNullOrEmpty(Creator)?"ca "+Contract:"criador "+Creator;}}
  public DateTime At{get{return Entered?Executed:Decided;}}
 }
 // The rules in use, as the agent of that network and cohort has them.
 public sealed class IdeaSettings {
  public string Chain="",Cohort="";public double Amount=5,TakeProfit=30,Stop=20,Trail=12,Share=.5;public int Minutes=120;public bool Dynamic=true;
  // Exits that no agent has. Zero = not asked. They only add a reason to leave: the ones of the rules in use always come first, and none of them is taken away.
  public double Fall,Drain,Guard,Lead,Stale;
  public IdeaSettings Copy(){return (IdeaSettings)MemberwiseClone();}
 }
 // The money and the exits of one network, with the same calculation of its agent. Null = some number is missing, and a missing number is never zero. Worse = the costs of a bad moment.
 public abstract class IdeaDesk {
  public abstract double? Tokens(IdeaCase c,IdeaPoint p,double usd,bool worse);
  // first = no part of the position was sold before. all = nothing is left after it.
  public abstract double? Money(IdeaCase c,IdeaPoint p,double tokens,double? tax,bool first,bool all,bool worse);
  public abstract string Exit(Position p,IdeaPoint q,double net,double whole,double minutes,IdeaSettings s);
  public abstract bool Partial(Position p,double net,IdeaSettings s);
 }
 // BNB Chain, engine V7.4: PaperMath and ExitRules, called and not copied.
 public sealed class BnbDesk:IdeaDesk {
  readonly ReplaySettings normal,bad;public BnbDesk(ReplaySettings s){normal=s.Copy();bad=s.Stress();}
  public override double? Tokens(IdeaCase c,IdeaPoint p,double usd,bool worse){var s=worse?bad:normal;return !(p.Price>0)||!(p.Liquidity>0)||!c.BuyTax.HasValue?(double?)null:PaperMath.Buy(usd,s.Gas,s.Fee,s.Slip,c.BuyTax,p.Liquidity)/p.Price;}
  public override double? Money(IdeaCase c,IdeaPoint p,double tokens,double? tax,bool first,bool all,bool worse){var s=worse?bad:normal;if(p.Blocked)return 0;return !(p.Price>0)||!(p.Liquidity>0)||!tax.HasValue?(double?)null:PaperMath.Sell(tokens*p.Price,s.Gas,s.Fee,s.Slip,tax,p.Liquidity,false);}
  public override string Exit(Position p,IdeaPoint q,double net,double whole,double minutes,IdeaSettings s){return ExitRules.Close(p,net,whole,q.Liquidity,q.Alert,minutes,s.TakeProfit,s.Stop,s.Trail,s.Dynamic);}
  public override bool Partial(Position p,double net,IdeaSettings s){return ExitRules.TakePartial(p,net,s.TakeProfit,s.Dynamic);}
 }
 // Solana and Ethereum: NetMath, the one of their cycle. The network costs what that order paid; for a token that was refused, what the network charges now.
 public sealed class NetDesk:IdeaDesk {
  readonly NetRules rules;readonly NetCharge now;public NetDesk(NetRules rules,NetCharge now){this.rules=rules.Copy();this.now=now;}
  NetCharge Charge(IdeaCase c,bool worse){
   var g=c.Network.HasValue?new NetCharge{SwapUsd=c.Network.Value,DepositUsd=c.Deposit??0,ApprovalUsd=now==null?0:now.ApprovalUsd,KnownAt=c.At}:c.Entered||now==null?null:now.Copy();if(g==null||c.Entered&&now==null)return null;if(worse){g.SwapUsd*=1.5;g.FailureUsd*=1.5;g.ApprovalUsd*=1.5;}return g;
  }
  static NetQuote Quote(IdeaCase c,IdeaPoint p){return new NetQuote{Key=c.Asset,Labels=c.Labels,Origin="Shadow",Price=p.Price,Liquidity=p.Liquidity,DepthUsd=p.DepthUsd,RealUsd=p.RealUsd,FeePct=p.FeePct};}
  double Slip(bool worse){return worse?Math.Min(99,rules.SlipPct*2):rules.SlipPct;}
  public override double? Tokens(IdeaCase c,IdeaPoint p,double usd,bool worse){if(c.Asset==null)return null;var f=NetMath.Buy(usd,Quote(c,p),c.BuyTax,Charge(c,worse),Slip(worse));return f.Ok?f.Tokens:(double?)null;}
  public override double? Money(IdeaCase c,IdeaPoint p,double tokens,double? tax,bool first,bool all,bool worse){var g=Charge(c,worse);if(c.Asset==null||g==null)return null;var f=NetMath.Sell(tokens,Quote(c,p),tax,g,Slip(worse),first,all?g.DepositUsd:0,p.Blocked);return f.Ok?f.Usd:(double?)null;}
  NetRules With(IdeaSettings s){var r=rules.Copy();r.TakeProfit=s.TakeProfit;r.Stop=s.Stop;r.Trail=s.Trail;r.MaxMinutes=s.Minutes;return r;}
  public override string Exit(Position p,IdeaPoint q,double net,double whole,double minutes,IdeaSettings s){return NetMath.Exit(With(s),p.Partial,p.PeakPnl,p.EntryLiquidity,net,whole,q.Liquidity,q.Alert?"contrato":null,minutes);}
  public override bool Partial(Position p,double net,IdeaSettings s){return NetMath.TakePartial(With(s),p.Partial,net);}
 }

 // What a hypothesis may change. There is no kind for the safety of a contract, so no hypothesis can ask for less of it.
 public enum IdeaKind {Original,Stop,Target,Trail,Share,Minutes,Delay,Early,Cost,Amount,AtLeast,AtMost,Allow,Fall,Drain,Guard,Lead,Stale}
 public sealed class IdeaChange {
  public IdeaKind Kind;public double Value;public string Name=""; // Name = the trait, or the reason of refusal to ignore
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture,Pt=CultureInfo.GetCultureInfo("pt-BR");
  public string Key{get{return Kind+":"+Value.ToString("R",Inv)+":"+Name;}}
  // One question at a time for each family: two stops tested together are the same question twice.
  public string Family{get{return Kind==IdeaKind.AtLeast||Kind==IdeaKind.AtMost?"filtro "+Name:Kind==IdeaKind.Allow?"recusa "+Name:Kind==IdeaKind.Delay||Kind==IdeaKind.Early?"entrada":Kind==IdeaKind.Fall||Kind==IdeaKind.Drain?"liquidez":Kind==IdeaKind.Guard||Kind==IdeaKind.Lead?"ganho":Kind==IdeaKind.Minutes||Kind==IdeaKind.Stale?"tempo":Kind.ToString();}}
  static string N(double v){return v.ToString(Math.Abs(v)>=1000?"#,0":"0.##",Pt);}
  string Label{get{string n=TradeTraits.Name(Name);return n.Length>0?char.ToLower(n[0],Pt)+n.Substring(1):Name;}}
  public string Text{get{switch(Kind){
   case IdeaKind.Stop:return "Stop loss de "+N(Value)+"%";case IdeaKind.Target:return "Alvo de "+N(Value)+"%";case IdeaKind.Trail:return "Trailing de "+N(Value)+" pontos";
   case IdeaKind.Share:return Value<=0?"Não vender no alvo, só pelo trailing":"Vender "+N(Value*100)+"% no alvo";case IdeaKind.Minutes:return "Prazo de "+N(Value)+" min";
   case IdeaKind.Delay:return "Entrar "+N(Value)+" s depois";case IdeaKind.Early:return "Entrar na decisão, sem esperar a confirmação";case IdeaKind.Cost:return "Só entrar com custo de ida e volta até "+N(Value)+"%";
   case IdeaKind.Amount:return "Entrada de US$ "+N(Value);case IdeaKind.AtLeast:return "Só entrar com "+Label+" de "+N(Value)+" ou mais";case IdeaKind.AtMost:return "Só entrar com "+Label+" de até "+N(Value);
   case IdeaKind.Fall:return "Sair se a liquidez cair "+N(Value)+"% desde a entrada";case IdeaKind.Drain:return "Sair se a liquidez cair "+N(Value)+"% desde o maior valor";case IdeaKind.Stale:return "Sair depois de "+N(Value)+" min se não houver lucro";
   case IdeaKind.Guard:return "Depois de +"+N(Value)+"%, sair se o ganho voltar a zero";case IdeaKind.Lead:return "Trailing a partir de +"+N(Value)+"%, antes do alvo";
   case IdeaKind.Allow:return "Aceitar quem só foi recusado por \""+Names.Human(Name)+"\"";default:return "Regras em uso";}}}
  public IdeaSettings Apply(IdeaSettings s){
   var x=s.Copy();switch(Kind){case IdeaKind.Stop:x.Stop=Value;break;case IdeaKind.Target:x.TakeProfit=Value;break;case IdeaKind.Trail:x.Trail=Value;break;case IdeaKind.Share:x.Share=Value;break;case IdeaKind.Minutes:x.Minutes=(int)Value;break;case IdeaKind.Amount:x.Amount=Value;break;case IdeaKind.Fall:x.Fall=Value;break;case IdeaKind.Drain:x.Drain=Value;break;case IdeaKind.Guard:x.Guard=Value;break;case IdeaKind.Lead:x.Lead=Value;break;case IdeaKind.Stale:x.Stale=Value;break;}return x;
  }
  // Which opportunities can answer the question: the ones that the agent bought, or the ones refused by that reason and by nothing else, with the contract approved.
  // A rule that protects from a trap is never one of these, however much the refused tokens rose. The low liquidity is one of them.
  public bool Asks(IdeaCase c){return Kind==IdeaKind.Allow?!Rejections.Protects(Name)&&!c.Entered&&c.Safe&&c.Reasons.Length==1&&c.Reasons[0]==Name:c.Entered;}
 }

 public enum IdeaState {Closed,Skipped,Open,Lost,Unknown} // Lost = it held the token when the quotes ended or had a hole. Unknown = it can't even begin
 public sealed class IdeaOutcome {
  public IdeaState State;public string Why="";public double Net,Spent;public DateTime Exit; // Net of Lost = what is left if the rest is worth nothing
  public double Percent{get{return Spent>0?100*Net/Spent:0;}}
  public bool Known{get{return State==IdeaState.Closed||State==IdeaState.Skipped;}}
 }
 // Follows one opportunity with one set of rules, quote by quote. A decision only sees what had already arrived.
 public static class IdeaRun {
  // The exits that only a hypothesis has. best and deepest = what this position had already shown until this quote, and never after it.
  static string Extra(Position p,IdeaPoint q,double whole,double best,double deepest,double minutes,IdeaSettings s){
   if(s.Fall>0&&p.EntryLiquidity>0&&q.Liquidity<p.EntryLiquidity*(1-s.Fall/100))return "Liquidez caiu desde a entrada";if(s.Drain>0&&deepest>0&&q.Liquidity<deepest*(1-s.Drain/100))return "Liquidez caiu desde o maior valor";
   if(s.Guard>0&&best>=s.Guard&&whole<=0)return "Ganho voltou a zero";if(s.Lead>0&&!p.Partial&&best>=s.Lead&&whole<best-s.Trail)return "Trailing antes do alvo";return s.Stale>0&&minutes>=s.Stale&&whole<=0?"Sem lucro no tempo":null;
  }
  public const int Hole=120,Wait=90; // seconds: the longest hole between two usable quotes, and how long an entry waits for one
  public static IdeaOutcome Of(IdeaCase c,IdeaChange v,IdeaSettings rules,IdeaDesk desk,bool worse=false){
   var s=v.Apply(rules);if(v.Kind!=IdeaKind.Minutes&&c.MaxMinutes>0)s.Minutes=c.MaxMinutes;Func<IdeaState,string,double,DateTime,IdeaOutcome> say=(state,why,net,at)=>new IdeaOutcome{State=state,Why=why,Net=net,Spent=s.Amount,Exit=at};
   if(!c.Entered&&!v.Asks(c))return say(IdeaState.Skipped,"o agente recusou",0,c.Decided);
   if(v.Kind==IdeaKind.AtLeast||v.Kind==IdeaKind.AtMost){var t=c.Trait(v.Name);if(!t.HasValue)return say(IdeaState.Unknown,v.Name+" desconhecido",0,c.At);if(v.Kind==IdeaKind.AtLeast?t<v.Value:t>v.Value)return say(IdeaState.Skipped,"fora do filtro",0,c.At);}
   // A refused token is only bought with a quote that arrived after the refusal.
   var from=v.Kind==IdeaKind.Early?c.Decided:v.Kind==IdeaKind.Delay?c.Executed.AddSeconds(v.Value):c.Entered?c.Executed:c.Decided.AddTicks(1);
   var path=c.Path;int i=0;while(i<path.Count&&(path[i].Known<from||!path[i].Ok))i++;
   if(i==path.Count)return say(c.Ended||path.Count>0&&path[path.Count-1].Known>from.AddSeconds(Wait)?IdeaState.Unknown:IdeaState.Open,"sem cotação na entrada",0,from);
   if(path[i].Known>from.AddSeconds(Wait))return say(IdeaState.Unknown,"sem cotação na entrada",0,from);
   var q=path[i];if(q.Alert||q.Blocked)return say(IdeaState.Skipped,"alerta no contrato",0,q.Known);
   var got=desk.Tokens(c,q,s.Amount,worse);
   // The same purchase of the agent, at the same moment: what it received is a record, and it needs no new calculation. With worse costs the record is reduced in the same proportion or, when it can't be calculated, by 3%.
   bool same=c.Entered&&c.Quantity>0&&v.Kind!=IdeaKind.Early&&v.Kind!=IdeaKind.Delay&&c.Spent.HasValue&&Math.Abs(c.Spent.Value-s.Amount)<1e-9;if(same){var usual=worse?desk.Tokens(c,q,s.Amount,false):null;got=!worse?c.Quantity:got.HasValue&&usual>0?c.Quantity*got/usual:c.Quantity*.97;}
   if(!got.HasValue)return say(IdeaState.Unknown,"custo da compra desconhecido",0,q.Known);if(!(got>0))return say(IdeaState.Skipped,"a compra não cobre os custos",0,q.Known);
   double? tax=q.SellTax;if(v.Kind==IdeaKind.Cost){var back=desk.Money(c,q,got.Value,tax,true,true,worse);if(!back.HasValue)return say(IdeaState.Unknown,"custo da venda desconhecido",0,q.Known);if(100*(1-back.Value/s.Amount)>v.Value)return say(IdeaState.Skipped,"custo acima do limite",0,q.Known);}
   var p=new Position{Address=c.Contract,Strategy=string.IsNullOrEmpty(c.Strategy)?"Shadow":c.Strategy,MaxMinutes=s.Minutes,Qty=got.Value,Cost=s.Amount,InitialCost=s.Amount,EntryPrice=q.Price,EntryLiquidity=q.Liquidity??0,Created=q.Known};var priced=q.Known;double best=double.NegativeInfinity,deepest=q.Liquidity??0;
   for(i++;i<path.Count;i++){
    q=path[i];if(!q.Ok&&!q.Alert)continue;if((q.Known-priced).TotalSeconds>Hole)return say(IdeaState.Lost,"buraco nas cotações",p.Proceeds-p.InitialCost,priced);
    var sold=desk.Money(c,q,p.Qty,q.SellTax??tax,!p.Partial,true,worse);if(!sold.HasValue)continue;priced=q.Known;tax=q.SellTax??tax;
    double net=(sold.Value/p.Cost-1)*100,whole=ExitRules.Whole(p,sold.Value),minutes=(q.Known-p.Created).TotalMinutes;best=Math.Max(best,whole);deepest=Math.Max(deepest,q.Liquidity??0);string why=desk.Exit(p,q,net,whole,minutes,s)??Extra(p,q,whole,best,deepest,minutes,s);
    bool part=why==null&&desk.Partial(p,net,s);if(part&&s.Share>=1){why="Take profit";part=false;}
    if(why!=null)return say(IdeaState.Closed,why,p.Proceeds+sold.Value-p.InitialCost,q.Known);
    if(part){if(s.Share>0){var some=desk.Money(c,q,p.Qty*s.Share,tax,true,false,worse);p.Proceeds+=some??0;p.Qty*=1-s.Share;p.Cost*=1-s.Share;}p.Partial=true;p.PeakPnl=whole;}
    else if(p.Partial&&whole>p.PeakPnl)p.PeakPnl=whole;
   }
   return say(c.Ended?IdeaState.Lost:IdeaState.Open,c.Ended?"as cotações acabaram":"em andamento",p.Proceeds-p.InitialCost,priced);
  }
 }

 // The answer of one opportunity, in percent of what each side spent. Base = the rules in use. Floor = the hypothesis with the rest of a position without quotes worth nothing.
 // A token whose quotes stop is often one that lost its liquidity. Leaving it out would make every rule that holds longer look better than it is.
 public sealed class IdeaPair {
  public string Case="",Group="",Day="",Contract="",Why="";public double? Base,Alt,Floor,BaseWorse,FloorWorse,Drift; // Drift = distance between the Shadow of the rules in use and the paper position, in points
  public bool Pending;public DateTime At;
  public bool Complete{get{return Base.HasValue&&Floor.HasValue;}} public bool Changed{get{return Complete&&Math.Abs(Floor.Value-Base.Value)>1e-9;}}
  static double? Value(IdeaOutcome o){return o.Known?o.Percent:(double?)null;}static double? Least(IdeaOutcome o){return o.Known||o.State==IdeaState.Lost?o.Percent:(double?)null;}
  // later = the purchase that the agent made of this same token after refusing it. Then the rules in use did not miss it, and their answer is that purchase, not zero.
  public static IdeaPair Of(IdeaCase c,IdeaChange v,IdeaSettings s,IdeaDesk desk,IdeaCase later=null){
   if(!c.Entered&&later!=null)return After(Of(c,v,s,desk),Of(later,new IdeaChange(),s,desk));var same=new IdeaChange();var a=IdeaRun.Of(c,same,s,desk);var b=IdeaRun.Of(c,v,s,desk);var r=new IdeaPair{Case=c.Id,Group=c.Group,Contract=c.Contract,Day=c.At.ToString("yyyyMMdd",CultureInfo.InvariantCulture),Pending=a.State==IdeaState.Open||b.State==IdeaState.Open||c.Entered&&!c.Recorded.HasValue&&!c.Ended};if(r.Pending)return r;
   double? real=c.Entered&&c.Recorded.HasValue&&c.Spent>0?100*c.Recorded.Value/c.Spent.Value:(double?)null;r.Alt=Value(b);r.Floor=Least(b);
   // Where the Shadow of the rules in use has a hole, the paper position still knows how it ended.
   r.Base=Value(a)??real;if(Value(a).HasValue&&real.HasValue)r.Drift=Math.Abs(a.Percent-real.Value);
   // The same hole for both, before the hypothesis did anything different: it says nothing about the difference.
   if(a.State==IdeaState.Lost&&b.State==IdeaState.Lost&&a.Exit==b.Exit&&Math.Abs(a.Percent-b.Percent)<1e-9){r.Base=r.Alt=r.Floor=null;}
   var x=IdeaRun.Of(c,same,s,desk,true);var y=IdeaRun.Of(c,v,s,desk,true);r.BaseWorse=Value(x);r.FloorWorse=Least(y);r.Why=!r.Base.HasValue?a.Why:!r.Floor.HasValue?b.Why:b.State==IdeaState.Lost?b.Why:"";return r;
  }
  static IdeaPair After(IdeaPair now,IdeaPair bought){now.Pending|=bought.Pending;now.Base=bought.Base;now.BaseWorse=bought.BaseWorse;now.Drift=bought.Drift;if(!now.Base.HasValue)now.Why="compra posterior sem resultado";return now;}
 }
}
