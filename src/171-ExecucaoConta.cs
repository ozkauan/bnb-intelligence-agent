using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The numbers that the agent used in one virtual order, taken back from the costs that it wrote. So the comparison never depends on the settings of today, and it also works for
 // operations of earlier builds. Recorded = what the wallet received or the value of what it bought.
 public sealed class EngineOrder {
  public bool Buy,Blocked,Cut;public DateTime At;public double Price,Gross,Gas,FeePct,SlipPct,Recorded;public double? Tax,Liquidity; // Tax in percent. Cut = the money ended before every cost was charged, so some of them are not known here
  public EngineOrder Copy(){return (EngineOrder)MemberwiseClone();}
  static double Pct(double part,double of){return of>0?part/of*100:0;}
  // Impact = a / (half + a), so the liquidity that the agent saw comes back from the impact that it wrote.
  static double? Pool(double impact,double a){double i=a>0?impact/a:0;return i>0&&i<1?(double?)(2*a*(1/i-1)):i>=1?(double?)0:null;}
  public static EngineOrder Of(CostSheet c,double? price,bool buy,DateTime at){
   if(c==null||!(price>0))return null;var o=new EngineOrder{Buy=buy,At=at,Price=price.Value,Gross=c.Gross,Recorded=c.Net,Gas=c.Gas,FeePct=Pct(c.Fee,c.Gross)};
   if(c.Blocked>0){o.Blocked=o.Cut=true;return o;}if(!(c.Gross>0)){o.Liquidity=0;o.Tax=0;o.Cut=true;return o;}
   if(buy){double x=c.Gross-c.Gas-c.Fee;o.SlipPct=Pct(c.Slip,x);x-=c.Slip;o.Tax=Pct(c.Tax,x);x-=c.Tax;o.Liquidity=Pool(c.Impact,x);}
   else{double x=c.Gross-c.Impact;o.Liquidity=Pool(c.Impact,c.Gross);o.SlipPct=Pct(c.Slip,x);x-=c.Slip;o.Tax=Pct(c.Tax,x);o.Cut=!(c.Net>0);}
   return o;
  }
  // The same order with the settings of the agent, for the invented scenarios.
  public static EngineOrder New(bool buy,double gross,double price,double liquidity,double tax,double gas=.06,double fee=.8,double slip=1,bool blocked=false){
   var o=new EngineOrder{Buy=buy,Gross=gross,Price=price,Liquidity=liquidity,Tax=tax,Gas=gas,FeePct=fee,SlipPct=slip,Blocked=blocked};o.Recorded=buy?PaperMath.Buy(gross,gas,fee,slip,tax,liquidity):PaperMath.Sell(gross,gas,fee,slip,tax,liquidity,blocked);return o;
  }
 }

 // One order as the market would have treated it. What was not measured is null, and then the premise of the agent stays: a gap of data never becomes a better or a worse price.
 public sealed class ExecLeg {
  public EngineOrder Order;public double Fraction=1; // of what is held at that moment
  public double? FillPrice;                          // measured price when the order would have entered in a block
  public ExecPool Pool;                              // null = the V2 formula over the liquidity that the agent saw
  public int Failed;public bool Never;               // reverted attempts, each one paid; and an order that never entered
  public double AheadUsd,AheadTokens;public int AheadOrders; // orders of our own other wallets in the same pool, in the same block, before this one: the money they spent, or the tokens they sent, and how many they were
  public ExecLeg Copy(){return (ExecLeg)MemberwiseClone();}
 }

 // The premises of the experimental side. Changing one of them changes Version.
 public sealed class ExecRules {
  public const string Version="X3";public ChainCosts Chain;public int GasLevel;public double? CoinUsd,SwapUsd;public double ProtocolPct,DexFeePct;public bool Approve=true,Curve; // Curve = a launch curve: the fee comes out of the money, and on BNB Chain it has a minimum
  public static ExecRules For(string chain,double? dexFee=null){var c=ChainCosts.Find(chain);return c==null?null:new ExecRules{Chain=c,DexFeePct=dexFee??c.DexFee.Base};}
  // SwapUsd = cost of one trade, read by the study of the networks at the time of the order. The premise of the busy network is a floor for it: a busy network is never cheaper than what was read.
  public double GasUsd{get{double table=Chain.GasUsd(GasLevel,CoinUsd);return !SwapUsd.HasValue?table:GasLevel==0?SwapUsd.Value:GasLevel>0?Math.Max(table,SwapUsd.Value):Math.Min(table,SwapUsd.Value);}}
  double Coin{get{return CoinUsd>0?CoinUsd.Value:Chain.CoinUsd.Base;}}
  public double ApproveUsd{get{return Approve?Chain.Approval.Of(GasLevel)*Coin:0;}}
  public double CurveMinUsd{get{return Curve&&Chain.CurveMin!=null?Chain.CurveMin.Base*Coin:0;}}
  // In a V2 the whole fee stays in the pool until the liquidity moves. In Solana most of it goes to the creator and to the protocol.
  public bool FeeStays{get{return Chain.Chain!="solana"&&!Curve;}}
  public static bool IsCurve(string dex,string pair){return (pair??"").EndsWith(":4meme",StringComparison.OrdinalIgnoreCase)||(dex??"").ToLowerInvariant().Contains("fourmeme");}
  // The published fee of the pool, by network and exchange. The name of the exchange does not say which version the pool is, so a V3 may charge another one.
  public static double? FeeOf(string chain,string dex,string pair){
   var c=ChainCosts.Find(chain);if(c==null)return null;dex=(dex??"").ToLowerInvariant();if(IsCurve(dex,pair))return 1;
   if(chain=="bsc")return dex.Contains("uniswap")?.3:.25;if(chain=="solana")return dex.Contains("raydium")?.25:1.25;return dex.Contains("pancake")?.25:.3;
  }
 }

 public sealed class ExecDelta {public string Name,About;public double Usd;}
 public sealed class ExecResult {
  public string Id,Why;public double Spent,Engine,Net,Stays;public double? Recorded;public List<ExecDelta> Parts=new List<ExecDelta>();public PoolTrust Trust;public int Legs,Measured,OverBuy,OverSell;public bool Beyond,NoEntry; // Over = orders that would arrive with less than the slippage of the agent admits, so the transaction would be reverted
  public bool Known{get{return Why==null;}}
  public double Gap{get{return Net-Engine;}}
  // The recalculated result of the agent must be the one in the wallet. When it is not, the operation is shown apart and never added.
  public bool Reconciled{get{return !Recorded.HasValue||Math.Abs(Recorded.Value-Engine)<=1e-6*Math.Max(1,Spent);}}
 }

 // The same operation twice: with the calculation of the agent and with the experimental one. The premises change one at a time, always in this order, and each line is
 // the difference that the change made. So the lines add up to the whole difference, with nothing left. Another order would give other lines and the same total.
 public static class ExecAccount {
  public static readonly string[] Names={"Gas, autorização e depósito","Taxas do pool e do terminal","Preço na execução","Base do imposto","Impacto no pool","Ordens juntas no mesmo pool","Falhas"};
  static readonly string[] About={"custo da rede estudada em vez do gas configurado","taxa publicada do pool, com o mínimo da curva, mais a do terminal quando existe, em vez da taxa configurada","preço medido depois da ordem em vez do desvio fixo; sem medida, o desvio fica","o imposto sai dos tokens, antes ou depois do pool, e não do dinheiro","fórmula do tipo de pool, com as reservas lidas quando existem","outra carteira do próprio agente comprou ou vendeu antes no mesmo bloco","tentativas revertidas que pagaram gas, e ordens que não entraram"};
  const int Gas=1,Fees=2,Fill=3,Tax=4,Impact=5,Together=6,Failure=7;

  // Null = it can be calculated. A missing number is never replaced by zero.
  public static string Missing(IList<ExecLeg> legs,ExecRules rules){
   if(rules==null||rules.Chain==null)return "rede sem custos conhecidos";if(legs==null||legs.Count<2||legs[0]==null||legs[0].Order==null||!legs[0].Order.Buy||!(legs[0].Order.Gross>0))return "faltam a compra ou a venda";
   foreach(var l in legs){var o=l.Order;if(o==null||!(o.Price>0))return "ordem sem preço registrado";if(o!=legs[0].Order&&o.Buy)return "mais de uma compra";if(o.Blocked)continue;if(!o.Tax.HasValue)return "imposto desconhecido";if(!o.Liquidity.HasValue&&l.Pool==null)return "liquidez desconhecida";if(l.Pool!=null&&!l.Pool.Ok&&!(l.Pool.Trust!=PoolTrust.Unknown&&l.Pool.Usd==0))return "pool sem leitura";}
   return null;
  }
  public static ExecResult Compare(IList<ExecLeg> legs,ExecRules rules,double? recorded=null,string id=null){
   var r=new ExecResult{Id=id,Recorded=recorded,Why=Missing(legs,rules),Legs=legs==null?0:legs.Count};if(r.Why!=null)return r;var all=Whole(legs);bool beyond=false;
   r.Spent=all[0].Order.Gross;double before=r.Engine=Run(all,rules,0,false,ref beyond);
   for(int i=1;i<=Names.Length;i++){double now=Run(all,rules,i,false,ref beyond);r.Parts.Add(new ExecDelta{Name=Names[i-1],About=About[i-1],Usd=now-before});before=now;}
   r.Net=before;r.Stays=Run(all,rules,Names.Length,true,ref beyond);r.Beyond=beyond;r.NoEntry=legs[0].Never;
   r.Measured=legs.Count(l=>l.FillPrice>0);foreach(var l in all)if(Over(l,rules)){if(l.Order.Buy)r.OverBuy++;else r.OverSell++;}r.Trust=legs.Where(l=>!l.Order.Blocked).Select(l=>l.Pool==null?PoolTrust.Assumed:l.Pool.Trust).DefaultIfEmpty(PoolTrust.Unknown).Min();return r;
  }
  // A sale that ended in zero did not write its gas nor its fee. They are the ones of the purchase of the same operation.
  static ExecLeg[] Whole(IList<ExecLeg> legs){
   var first=legs[0].Order;return legs.Select(l=>{if(l.Order==first||!l.Order.Cut)return l;var o=l.Order.Copy();o.Gas=first.Gas;o.FeePct=first.FeePct;if(!(o.SlipPct>0))o.SlipPct=first.SlipPct;var c=l.Copy();c.Order=o;return c;}).ToArray();
  }
  // What the pool pays for each dollar that enters, compared with its price before any order: 1 = no impact.
  static double Pays(ExecLeg l,ExecRules rules,double value,double price,int on,ExecKept kept,ref bool beyond){
   if(!(value>0))return 0;var o=l.Order;if(on<Impact)return 1-PaperMath.Impact(value,o.Liquidity);
   // The liquidity of the source was seen with the price of the order. Another price moves it, like the reserves that were read.
   var p=(l.Pool??ExecPool.Of(o.Price,o.Liquidity,0)).At(price);if(!p.Ok)return 0;p.Beyond=false;double at=p.Price;
   if(kept!=null){double depth=p.Kind==AmmKind.Concentrated?p.Depth:Math.Sqrt((p.Tokens+p.GhostTokens)*(p.Usd+p.GhostUsd));if(o.Buy)kept.First=kept.Last=depth;else if(kept.Last>0){kept.Own*=depth/kept.Last;kept.Others*=depth/kept.First;kept.Last=depth;if(kept.Own+kept.Others>0)Take(p,kept.Own+kept.Others);p.Usd*=kept.Grown;}}double k=p.Tokens*p.Usd;if(on>=Together)Ahead(p,l,rules);
   double got=o.Buy?p.Out(value)*at/value:p.Back(value/at)/value;beyond|=p.Beyond;
   if(kept!=null&&rules.FeeStays&&p.Kind==AmmKind.ConstantProduct&&k>0){if(o.Buy)p.Usd+=kept.Fee;else p.Tokens+=kept.Fee;kept.Grown*=p.Tokens*p.Usd/k;}return got;
  }
  // What the other wallets put in the pool: their gas and the fee of the terminal never get there, and the tax of the token stays on the way. One order at a time, in equal parts.
  static void Ahead(ExecPool p,ExecLeg l,ExecRules rules){
   int n=Math.Max(1,l.AheadOrders);if(l.Order.Buy){double x=l.AheadUsd/n*(1-rules.ProtocolPct/100)-(l.AheadOrders>0?rules.GasUsd+rules.Chain.DepositUsd(rules.CoinUsd):0),net=AfterFee(l,rules,x);if(net>0)for(int i=0;i<n;i++)p.Enter(net,x-net,rules.FeeStays);return;}
   double q=l.AheadTokens/n*(1-Part(l.Order.Tax)),fee=OnOutput(l,rules)?0:PoolFee(l,rules);for(int i=0;i<n;i++)p.Leave(q*(1-fee),q*fee,rules.FeeStays);
  }
  static bool OnOutput(ExecLeg l,ExecRules rules){return rules.Curve||l.Pool!=null&&l.Pool.Kind==AmmKind.Curve;}
  static double AfterFee(ExecLeg l,ExecRules rules,double x){return Math.Max(0,x-Math.Max(x*PoolFee(l,rules),rules.CurveMinUsd));}
  // The transaction carries a minimum: what the price of the order promised, less the slippage of the agent. The price that moved and our own other wallets both count.
  static bool Over(ExecLeg l,ExecRules rules){
   var o=l.Order;if(o.Blocked||l.Never||!(o.Gross>0))return false;bool b=false;double f=l.FillPrice>0?l.FillPrice.Value:o.Price,q=o.Gross/o.Price;
   double said=o.Buy?Pays(l,rules,o.Gross,o.Price,Impact,null,ref b)/o.Price:Pays(l,rules,o.Gross,o.Price,Impact,null,ref b)*o.Price,got=o.Buy?Pays(l,rules,o.Gross,f,Together,null,ref b)/f:Pays(l,rules,q*f,f,Together,null,ref b)*f;return got<said*(1-o.SlipPct/100)*(1-1e-9);
  }
  // Only for the limit in which the impact stays in the pool. Own and Others = tokens that left it and did not come back. Who withdraws liquidity takes the same part of both sides, so
  // what our purchase left there shrinks with the pool: First and Last = its size at the purchase and at the last order. Grown = how much the fees that stayed made the product of its two sides grow. Fee = the fee of
  // this order, in what enters: dollars in a purchase, tokens in a sale. The fixed deviation of the agent is a worse price, and not money that entered the pool, so it is never here.
  sealed class ExecKept {public double Own,Others,First,Last,Grown=1,Fee;}
  // The pool as it would be if our own purchase had stayed in it: the same trades of the others, with these tokens in our hands.
  static void Take(ExecPool p,double tokens){
   if(p.Kind==AmmKind.Concentrated){double left=1/p.Root-tokens/p.Depth;if(!(left>0))return;double to=1/left;p.Usd+=p.Depth*(to-p.Root);p.Root=to;p.Tokens=Math.Max(0,p.Tokens-tokens);return;}
   double x=p.Tokens+p.GhostTokens,y=p.Usd+p.GhostUsd;if(tokens>=x)return;double usd=x*y/(x-tokens)-y;p.Tokens=Math.Max(0,p.Tokens-tokens);p.Usd+=usd;
  }
  static double Run(ExecLeg[] legs,ExecRules rules,int on,bool stays,ref bool beyond){
   var c=rules.Chain;double gasNew=rules.GasUsd,deposit=on>=Gas?c.DepositUsd(rules.CoinUsd):0,approve=on>=Gas?rules.ApproveUsd:0,bought=1;var kept=stays?new ExecKept():null;
   var buy=legs[0];double cash=0,qty=0;double paid=buy.Order.Gross;if(on>=Failure){cash-=buy.Failed*gasNew;if(buy.Never)return cash;}
   bought=1-Part(buy.Order.Tax);qty=Tokens(buy,rules,on,kept,ref beyond);if(stays&&bought>0)kept.Own=qty/bought;cash-=paid;
   bool approved=false,open=true;
   foreach(var l in legs.Skip(1)){
    var o=l.Order;double part=Math.Max(0,Math.Min(1,l.Fraction)),q=qty*part;bool all=part>=1;if(on>=Failure&&l.Failed>0){cash-=l.Failed*gasNew;if(!approved){cash-=approve;approved=true;}}qty-=q;if(o.Blocked||on>=Failure&&l.Never)continue;
    bool fill=on>=Fill&&l.FillPrice>0;double price=fill?l.FillPrice.Value:o.Price,gross=q*price,x=gross,keep=1-Part(o.Tax);if(!(o.Liquidity>0)&&(on<Impact||l.Pool==null))gross=x=0;
    bool output=OnOutput(l,rules);if(on>=Tax)x*=keep;double sent=x;if(on>=Fees&&!output)x*=1-PoolFee(l,rules);
    // In this limit the other wallets that sell before this one also left their purchases in the pool.
    if(stays){kept.Others=bought>0?l.AheadTokens/bought:0;kept.Fee=(sent-x)/price;}x*=Pays(l,rules,x,price,on,kept,ref beyond);if(stays)kept.Own=Math.Max(0,kept.Own-sent/price);if(on>=Fees&&output)x=AfterFee(l,rules,x);if(on<Tax)x*=keep;if(!fill)x*=1-o.SlipPct/100;
    x-=on>=Fees?x*rules.ProtocolPct/100:gross*o.FeePct/100;x-=on>=Gas?gasNew+(approved?0:approve):o.Gas;
    // Nobody pays the network to receive less than it charges: the tokens stay, and are worth nothing.
    if(x>0){cash+=x;approved=true;if(all)open=false;}
   }
   return open?cash:cash+deposit;
  }
  // What the purchase leaves in the wallet.
  static double Tokens(ExecLeg buy,ExecRules rules,int on,ExecKept kept,ref bool beyond){
   var o=buy.Order;double paid=o.Gross,x=Math.Max(0,paid-(on>=Gas?rules.GasUsd+rules.Chain.DepositUsd(rules.CoinUsd):o.Gas)-paid*(on>=Fees?rules.ProtocolPct:o.FeePct)/100),price=o.Price;bool fill=on>=Fill&&buy.FillPrice>0;if(on>=Fees){double net=AfterFee(buy,rules,x);if(kept!=null)kept.Fee=x-net;x=net;}
   if(fill)price=buy.FillPrice.Value;else x*=1-o.SlipPct/100;double keep=1-Part(o.Tax);if(on<Tax)x*=keep;x*=Pays(buy,rules,x,price,on,kept,ref beyond);if(on>=Tax)x*=keep;return x/price;
  }
  public static double Held(ExecLeg buy,ExecRules rules){bool b=false;return Tokens(buy,rules,Names.Length,null,ref b);}
  static double PoolFee(ExecLeg l,ExecRules rules){return l.Pool!=null&&l.Pool.Trust==PoolTrust.Read?l.Pool.Fee:l.Pool!=null&&l.Pool.Fee>0?l.Pool.Fee:rules.DexFeePct/100;}
  static double Part(double? pct){return Math.Max(0,Math.Min(100,pct??0))/100;}
 }

 // ---- Invented operations, each one isolated: the same pool, the same prices, and only the size changes.
 public sealed class ExecScene {
  public string Id,Name;public double ExitPrice=1,Left=1,ExitSlide=1,EntrySlide=1,Protocol;public int GasLevel,FailedBuy,FailedSell,Wallets=1;public bool Blocked,Never,Slides;
  // Slides = the scene has a measured price at the execution. The others keep the fixed slippage of the agent.
  public static readonly ExecScene[] All={
   new ExecScene{Id="calmo",Name="Preço parado"},
   new ExecScene{Id="alta",Name="Alta de 30%",ExitPrice=1.3},
   new ExecScene{Id="atraso",Name="Queda de 20%, e mais 5% até a venda entrar",ExitPrice=.8,ExitSlide=.95,Slides=true},
   new ExecScene{Id="fuga",Name="Preço sobe 1% até a compra entrar",EntrySlide=1.01,Slides=true},
   new ExecScene{Id="congestionada",Name="Rede cheia: gas alto e uma tentativa perdida por lado",GasLevel=1,FailedBuy=1,FailedSell=1},
   new ExecScene{Id="nao-entrou",Name="Compra revertida",FailedBuy=1,Never=true},
   new ExecScene{Id="metade",Name="Metade da liquidez retirada",Left=.5},
   new ExecScene{Id="retirada",Name="95% da liquidez retirada",Left=.05},
   new ExecScene{Id="vazio",Name="Toda a liquidez retirada",Left=0},
   new ExecScene{Id="bloqueada",Name="Contrato impede a venda",Blocked=true},
   new ExecScene{Id="juntas",Name="Três carteiras juntas, para a última da fila",Wallets=3},
   new ExecScene{Id="terminal",Name="Terminal que cobra 1% por lado",Protocol=1}};
 }
 public sealed class ExecMarket {
  public string Id,Name,Chain,Format;public double FeePct;public AmmKind Kind=AmmKind.ConstantProduct;
  public static readonly ExecMarket[] All={
   new ExecMarket{Id="bsc-v2",Name="BNB, PancakeSwap V2",Chain="bsc",FeePct=.25},
   new ExecMarket{Id="bsc-v3",Name="BNB, V3 de 1%, liquidez ativa em ±50%",Chain="bsc",FeePct=1,Kind=AmmKind.Concentrated},
   new ExecMarket{Id="bsc-curva",Name="BNB, curva de lançamento",Chain="bsc",FeePct=1,Kind=AmmKind.Curve},
   new ExecMarket{Id="eth-v2",Name="Ethereum, Uniswap V2",Chain="ethereum",FeePct=.3},
   new ExecMarket{Id="sol-pump",Name="Solana, PumpSwap recém-migrado",Chain="solana",FeePct=1.25}};
  // A pool with this liquidity in dollars, both sides together, at a price of 1 dollar.
  public ExecPool Pool(double liquidity){
   double half=liquidity/2;if(Kind==AmmKind.Concentrated){double low=Math.Sqrt(.5),high=Math.Sqrt(1.5),depth=half/(1-low);return ExecPool.V3(1,depth,.5,1.5,depth*(1-1/high),half,FeePct);}
   // The curve holds dollars only from who bought. The ghosts are half of it, so it is steeper than a V2 with the same total.
   if(Kind==AmmKind.Curve)return ExecPool.Curve(half,half,half*.5,half*.5,FeePct);return ExecPool.Of(1,liquidity,FeePct,true);
  }
 }
 public sealed class ExecRow {public ExecMarket Market;public ExecScene Scene;public double Liquidity,Size;public ExecResult Result;}
 public static class ExecTable {
  public static readonly double[] Sizes={5,10,25,50,100,250,500,1000},Pools={10000,50000,250000};
  // The mean of the wallets of the scene. The last of the queue pays the most, and the first one pays what it would pay alone.
  public static double Mean(ExecMarket m,ExecScene s,double liquidity,double size){return Enumerable.Range(0,s.Wallets).Average(i=>One(m,s,liquidity,size,0,i).Net);}
  // place = how many of the other wallets of the scene go before this one. Without it, all of them do.
  public static ExecResult One(ExecMarket m,ExecScene s,double liquidity,double size,double tax=0,int? place=null){
   var rules=ExecRules.For(m.Chain,m.FeePct);rules.Curve=m.Kind==AmmKind.Curve;rules.GasLevel=s.GasLevel;rules.ProtocolPct=s.Protocol;var pool=m.Pool(liquidity);
   var buy=EngineOrder.New(true,size,1,liquidity,tax);double exit=s.ExitPrice;var after=pool.At(exit).Left(s.Left);double left=s.Left>0?liquidity*Math.Sqrt(exit)*s.Left:0;
   var sell=EngineOrder.New(false,buy.Recorded*exit,exit,left,tax,.06,.8,1,s.Blocked);int first=place??s.Wallets-1;Func<int,ExecLeg> buys=i=>new ExecLeg{Order=buy,Pool=pool,FillPrice=s.Slides?(double?)s.EntrySlide:null,Failed=s.FailedBuy,Never=s.Never,AheadUsd=i*size,AheadOrders=i};
   // The agent writes a pool that ended with zero, whatever the price was.
   if(left<=0){sell.Gross=0;sell.Recorded=0;sell.Cut=true;}
   var legs=new[]{buys(first),new ExecLeg{Order=sell,Pool=after,FillPrice=s.Slides?(double?)(exit*s.ExitSlide):null,Failed=s.FailedSell,AheadTokens=Enumerable.Range(0,first).Sum(i=>ExecAccount.Held(buys(i),rules)),AheadOrders=first}};
   return ExecAccount.Compare(legs,rules,sell.Recorded-size,m.Id+"|"+s.Id);
  }
  public static IEnumerable<ExecRow> Rows(){foreach(var m in ExecMarket.All)foreach(double l in Pools)foreach(var s in ExecScene.All)foreach(double a in Sizes)yield return new ExecRow{Market=m,Scene=s,Liquidity=l,Size=a,Result=One(m,s,l,a)};}
  static string N(double v){return v.ToString("0.######",CultureInfo.InvariantCulture);}
  public static IEnumerable<string> Csv(){
   yield return "mercado,rede,taxa_pool_pct,liquidez_usd,cenario,entrada_usd,pnl_calculo_atual_usd,pnl_experimental_usd,pnl_se_o_impacto_ficar_usd,diferenca_usd,gas,taxas,preco_na_execucao,imposto,impacto,ordens_juntas,falhas,fora_da_faixa_v3,regras";
   foreach(var r in Rows()){var x=r.Result;yield return string.Join(",",new[]{r.Market.Id,r.Market.Chain,N(r.Market.FeePct),N(r.Liquidity),r.Scene.Id,N(r.Size),N(x.Engine),N(x.Net),N(x.Stays),N(x.Gap)}.Concat(x.Parts.Select(p=>N(p.Usd))).Concat(new[]{x.Beyond?"sim":"nao",ExecRules.Version}));}
  }
 }
}
