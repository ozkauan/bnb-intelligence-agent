using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // ---- What the cycle of each network tells about its simulated operations. It is told after it happened, and nothing comes back to who decides.
 // Unknown is null, never zero. Every time is UTC, by the clock of the computer.

 // What one order paid, in dollars, by part. Deposit = comes back when the account is closed, so it is not a cost.
 public sealed class OrderCosts {
  public double? Network,PoolFee,Tax,Slippage,Impact,Deposit;
  double?[] Parts{get{return new[]{Network,PoolFee,Tax,Slippage,Impact};}}
  public double Known{get{return Parts.Sum(p=>p??0);}}
  public bool Complete{get{return Parts.All(p=>p.HasValue);}}
  public static OrderCosts Of(CostSheet s){return s==null?null:new OrderCosts{Network=s.Gas,PoolFee=s.Fee,Tax=s.Tax,Slippage=s.Slip,Impact=s.Impact+s.Blocked};}
  internal bool Valid{get{return Parts.Concat(new[]{Deposit}).All(p=>!p.HasValue||TradeFeed.Good(p.Value)&&p>=0);}}
 }

 // What was read in the chain about the pool, at that moment, as the quote carries it. Null = not read, and then nobody can calculate another purchase there.
 public sealed class OrderPool {
  public double? DepthUsd,RealUsd,FeePct;public string[] Labels=new string[0];
  public static OrderPool Of(NetQuote q){if(q==null||!q.DepthUsd.HasValue&&!q.RealUsd.HasValue&&!q.FeePct.HasValue&&(q.Labels==null||q.Labels.Length==0))return null;double? depth,real;NetMath.Depth(q,out depth,out real);return new OrderPool{DepthUsd=depth,RealUsd=real,FeePct=q.FeePct,Labels=(q.Labels??new string[0]).ToArray()};}
  internal bool Valid{get{return new[]{DepthUsd,RealUsd,FeePct}.All(v=>!v.HasValue||TradeFeed.Good(v.Value)&&v>=0)&&Labels!=null;}}
 }

 // One simulated purchase. Price = the price of the market that the simulation used, before the costs. Spent = everything that left the wallet, costs inside.
 public sealed class TradeEntry {
  [ScriptIgnore] public AssetKey Asset;public string Cohort,Wallet,Strategy,PositionId,Symbol,Reason,Creator,Origin; // Creator = who made the contract, when known. Origin = null for a live operation
  public DateTime? PairCreatedAt,DiscoveredAt,DecidedAt;public DateTime At;
  public double? DiscoveryPrice,DecisionPrice,Liquidity;public double Price,Spent,Quantity;public OrderCosts Costs;public OrderPool Pool;
  public int MaxMinutes; // the longest time that the rules let the position stay open. 0 = not known
  public Dictionary<string,double?> Traits=new Dictionary<string,double?>(); // what was known at the decision. The names are in TradeTraits
  public Dictionary<string,string> Labels=new Dictionary<string,string>();   // the same for what is not a number: dex, narrative, profile
 }
 // One quote of an asset that is held, was sold or was refused. Price null = there is no reliable price, and Why says the reason.
 // Net = the result of the whole position, in dollars, if what is left were sold now with every cost. Only while it is open. Alert = a critical alert of the contract, known at that moment.
 public sealed class TradeMark {
  [ScriptIgnore] public AssetKey Asset;public string PositionId,Source,Why,Alert;public DateTime KnownAt;public DateTime? SourceAt;public double? Price,Liquidity,Net;public OrderPool Pool;public bool Isolated; // Isolated = so long without a price that the wallet already counts it as lost
 }
 // One simulated sale, of a part or of what was left. Received = what came back to the wallet, costs already out. Pnl = the result of this part.
 public sealed class TradeSale {
  public string Chain,Wallet,PositionId,SaleId,Reason;public DateTime? TriggeredAt;public DateTime At;public double? TriggerPrice,Liquidity,Pnl;
  public double Price,Quantity,Received;public OrderCosts Costs;public bool Final,Drained; // Drained = the pool was proved to be empty and nothing came back
 }
 // Safety = the contract, the concentration or the locked liquidity. Data = something was not known, and that blocks too. Portfolio = no room, no money or already bought.
 public enum RefusalKind {Safety,Data,Market,Cost,Portfolio}
 public sealed class RefusalReason {
  public RefusalKind Kind;public string Text,Code; // Code = the rule, always the same and without the numbers of the moment. Null = made from the text
  public string Key{get{return string.IsNullOrEmpty(Code)?Rejections.Filter(Text):Code;}}
 }
 // A token that was evaluated and not bought. Every reason that is known, not only the first one.
 public sealed class TradeRefusal {
  [ScriptIgnore] public AssetKey Asset;public string Cohort,Wallet,Strategy,Symbol,Creator;public DateTime At;public DateTime? PairCreatedAt;public double? Price,Liquidity,RoundTripPct;public OrderPool Pool; // RoundTripPct = what buying and selling would cost, in percent of the entry
  // True only when the audit of the contract had approved it and the approval was still valid at that moment. Null = not audited, or not known.
  public bool? Audited;
  public List<RefusalReason> Reasons=new List<RefusalReason>();public Dictionary<string,double?> Traits=new Dictionary<string,double?>();public Dictionary<string,string> Labels=new Dictionary<string,string>();
 }

 // The same characteristic has the same name in the purchase and in the refusal, and in every network. A network may add others, with a name of the same form.
 public static class TradeTraits {
  public const string Liquidity="liquidez_usd",Volume="volume_5m_usd",Change="variacao_5m_pct",Age="idade_min",Cap="market_cap_usd",Buys="compras_5m_n",Sells="vendas_5m_n",BuyShare="compras_5m_pct",Turnover="giro_5m_x",
   Score="nota_oportunidade",Risk="nota_risco",Narrative="nota_narrativa",Top="maiores_carteiras_pct",Dev="criador_pct",Holders="holders_n",BuyTax="imposto_compra_pct",SellTax="imposto_venda_pct",RoundTrip="ida_e_volta_pct",Unknowns="dados_desconhecidos_n";
  static readonly Dictionary<string,string> names=new Dictionary<string,string>{
   {Liquidity,"Liquidez"},{Volume,"Volume em 5 min"},{Change,"Variação em 5 min"},{Age,"Idade do mercado"},{Cap,"Market cap"},{Buys,"Compras em 5 min"},{Sells,"Vendas em 5 min"},{BuyShare,"Parte de compras nos negócios"},{Turnover,"Volume de 5 min sobre a liquidez"},
   {Score,"Nota de oportunidade"},{Risk,"Nota de risco"},{Narrative,"Nota de narrativa"},{Top,"Maiores carteiras"},{Dev,"Parte do criador"},{Holders,"Holders"},{BuyTax,"Imposto de compra"},{SellTax,"Imposto de venda"},{RoundTrip,"Custo de ida e volta"},{Unknowns,"Dados desconhecidos na entrada"}};
  public static string Name(string key){string n;return names.TryGetValue(key,out n)?n:MainForm.Title(key);}
  // The two that come from the others, so that nobody calculates them in another way.
  public static void Derive(Dictionary<string,double?> t){
   double? buys,sells,volume,liquidity;t.TryGetValue(Buys,out buys);t.TryGetValue(Sells,out sells);t.TryGetValue(Volume,out volume);t.TryGetValue(Liquidity,out liquidity);
   if(!t.ContainsKey(BuyShare))t[BuyShare]=TradeCauses.Share(buys,sells);if(!t.ContainsKey(Turnover))t[Turnover]=volume.HasValue&&liquidity>0?volume/liquidity:null;
  }
 }

 // The cycle of a network calls Publish and goes on. It never throws and never waits: a malformed fact is counted, written in "falhas" and left out.
 public static class TradeFeed {
  static readonly Fan<object> fan=new Fan<object>("Operações");static int refused;public static string LastFlaw;
  public static int Refused{get{return refused;}}
  public static void Listen(string study,Action<object> hear){fan.Listen(study,hear);}public static void Silence(string study){fan.Silence(study);}
  // What the audit had read until that moment. A verdict that arrived later never completes a decision of before.
  internal static void Complete(AssetKey asset,DateTime at,Dictionary<string,double?> traits,ref string creator){
   try{
    var desk=NetDesks.Safety;if(asset==null||asset.Chain==Chains.Bsc||desk==null||traits==null)return;var v=desk.Last(asset);if(v==null||v.Asset==null||!v.Asset.Equals(asset)||v.KnownAt==DateTime.MinValue||v.KnownAt>at)return;
    if(string.IsNullOrEmpty(creator)&&!string.IsNullOrEmpty(v.Creator))creator=asset.Chain==Chains.Solana?v.Creator:v.Creator.ToLowerInvariant();
    foreach(var c in v.Checks??new SafetyCheck[0]){string k=c.Key=="carteiras"?TradeTraits.Top:c.Key=="criador"?TradeTraits.Dev:null;double? old;if(k!=null&&c.Value.HasValue&&Good(c.Value.Value)&&c.KnownAt<=at&&!(traits.TryGetValue(k,out old)&&old.HasValue))traits[k]=c.Value;}
   }catch(Exception e){DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Operações",e.GetType().Name,"o laudo não completou o registro");}
  }
  public static void Publish(TradeEntry e){if(e!=null)Complete(e.Asset,e.At,e.Traits,ref e.Creator);Tell(e,Flaw(e));}
  public static void Publish(TradeMark m){Tell(m,Flaw(m));}
  public static void Publish(TradeSale s){Tell(s,Flaw(s));}
  public static void Publish(TradeRefusal r){if(r!=null)Complete(r.Asset,r.At,r.Traits,ref r.Creator);Tell(r,Flaw(r));}
  static void Tell(object fact,string flaw){
   try{
    if(flaw==null){fan.Raise(fact);return;}
    System.Threading.Interlocked.Increment(ref refused);LastFlaw=flaw;DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Operações",fact==null?"nulo":fact.GetType().Name,flaw);
   }catch(Exception){}
  }
  internal static void Reset(){fan.Reset();refused=0;LastFlaw=null;}

  internal static bool Good(double v){return !double.IsNaN(v)&&!double.IsInfinity(v);}
  static bool Bad(double? v,bool zero=true){return v.HasValue&&(!Good(v.Value)||v<0||!zero&&v==0);}
  static bool Local(DateTime? t){return t.HasValue&&(t.Value==DateTime.MinValue||t.Value.Kind!=DateTimeKind.Utc);}
  static bool Traits(Dictionary<string,double?> t){return t!=null&&t.All(x=>System.Text.RegularExpressions.Regex.IsMatch(x.Key,"^[a-z][a-z0-9_]{2,47}$")&&(!x.Value.HasValue||Good(x.Value.Value)));}
  public static string Flaw(TradeEntry e){
   if(e==null||e.Asset==null)return "compra sem mercado";if(string.IsNullOrEmpty(e.PositionId)||string.IsNullOrEmpty(e.Wallet)||string.IsNullOrEmpty(e.Cohort))return "compra sem posição, carteira ou coorte";
   if(Local(e.At)||Local(e.PairCreatedAt)||Local(e.DiscoveredAt)||Local(e.DecidedAt))return "compra com hora sem fuso UTC";if(Bad(e.Price,false)||Bad(e.Spent,false)||Bad(e.Quantity,false))return "compra sem preço, valor ou quantidade";
   if(Bad(e.DiscoveryPrice,false)||Bad(e.DecisionPrice,false)||Bad(e.Liquidity))return "compra com número inválido";if(e.Costs!=null&&!e.Costs.Valid)return "compra com custo inválido";if(e.Pool!=null&&!e.Pool.Valid)return "compra com pool inválido";return Traits(e.Traits)&&e.Labels!=null?null:"compra com característica inválida";
  }
  public static string Flaw(TradeMark m){
   if(m==null||m.Asset==null)return "cotação sem mercado";if(Local(m.KnownAt)||Local(m.SourceAt))return "cotação com hora sem fuso UTC";if(Bad(m.Price,false)||Bad(m.Liquidity)||m.Net.HasValue&&!Good(m.Net.Value)||m.Pool!=null&&!m.Pool.Valid)return "cotação com número inválido";
   return !m.Price.HasValue&&string.IsNullOrEmpty(m.Why)?"cotação sem preço e sem motivo":null;
  }
  public static string Flaw(TradeSale s){
   if(s==null||Chains.Find(s.Chain)==null||string.IsNullOrEmpty(s.PositionId)||string.IsNullOrEmpty(s.Wallet)||string.IsNullOrEmpty(s.SaleId))return "venda sem rede, posição ou número";if(Local(s.At)||Local(s.TriggeredAt))return "venda com hora sem fuso UTC";
   if(Bad(s.Price,s.Drained)||Bad(s.Quantity)||Bad(s.Received)||Bad(s.TriggerPrice,false)||Bad(s.Liquidity)||s.Pnl.HasValue&&!Good(s.Pnl.Value))return "venda com número inválido";return s.Costs!=null&&!s.Costs.Valid?"venda com custo inválido":null;
  }
  public static string Flaw(TradeRefusal r){
   if(r==null||r.Asset==null)return "recusa sem mercado";if(string.IsNullOrEmpty(r.Cohort)||r.Reasons==null||r.Reasons.Count==0||r.Reasons.Any(x=>x==null||string.IsNullOrEmpty(x.Text)))return "recusa sem coorte ou sem motivo";
   if(Local(r.At)||Local(r.PairCreatedAt))return "recusa com hora sem fuso UTC";if(Bad(r.Price,false)||Bad(r.Liquidity)||Bad(r.RoundTripPct)||r.Pool!=null&&!r.Pool.Valid)return "recusa com número inválido";return Traits(r.Traits)&&r.Labels!=null?null:"recusa com característica inválida";
  }
 }
}
