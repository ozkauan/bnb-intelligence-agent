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
  public double AheadUsd,AheadTokens;                // orders of our own other wallets in the same pool, in the same block, before this one
 }

 // The premises of the experimental side. Changing one of them changes Version.
 public sealed class ExecRules {
  public const string Version="X1";public ChainCosts Chain;public int GasLevel;public double? CoinUsd,SwapUsd;public double ProtocolPct,DexFeePct;public bool Approve=true;
  public static ExecRules For(string chain,double? dexFee=null){var c=ChainCosts.Find(chain);return c==null?null:new ExecRules{Chain=c,DexFeePct=dexFee??c.DexFee.Base};}
  // SwapUsd = cost of one trade, read by the study of the networks at the time of the order. It is a normal cost, so the busy network keeps the premise of the table.
  public double GasUsd{get{return GasLevel==0&&SwapUsd.HasValue?SwapUsd.Value:Chain.GasUsd(GasLevel,CoinUsd);}}
  // The published fee of the pool, by network and exchange. The name of the exchange does not say which version the pool is, so a V3 may charge another one.
  public static double? FeeOf(string chain,string dex,string pair){
   var c=ChainCosts.Find(chain);if(c==null)return null;dex=(dex??"").ToLowerInvariant();if((pair??"").EndsWith(":4meme",StringComparison.OrdinalIgnoreCase)||dex.Contains("fourmeme"))return 1;
   if(chain=="bsc")return dex.Contains("uniswap")?.3:.25;if(chain=="solana")return dex.Contains("raydium")?.25:1.25;return dex.Contains("pancake")?.25:.3;
  }
 }

 public sealed class ExecDelta {public string Name,About;public double Usd;}
 public sealed class ExecResult {
  public string Id,Why;public double Spent,Engine,Net,Stays;public double? Recorded;public List<ExecDelta> Parts=new List<ExecDelta>();public PoolTrust Trust;public int Legs,Measured;public bool Beyond,NoEntry;
  public bool Known{get{return Why==null;}}
  public double Gap{get{return Net-Engine;}}
  // The recalculated result of the agent must be the one in the wallet. When it is not, the operation is shown apart and never added.
  public bool Reconciled{get{return !Recorded.HasValue||Math.Abs(Recorded.Value-Engine)<.005;}}
 }

 // The same operation twice: with the calculation of the agent and with the experimental one. The premises change one at a time, always in this order, and each line is
 // the difference that the change made. So the lines add up to the whole difference, with nothing left. Another order would give other lines and the same total.
 public static class ExecAccount {
  public static readonly string[] Names={"Gas, autorização e depósito","Taxas do pool e do terminal","Preço na execução","Base do imposto","Impacto no pool","Ordens juntas no mesmo pool","Falhas"};
  static readonly string[] About={"custo da rede estudada em vez do gas configurado","taxa publicada do pool, mais a do terminal quando existe, em vez da taxa configurada","preço medido depois da ordem em vez do desvio fixo; sem medida, o desvio fica","o imposto sai dos tokens, antes ou depois do pool, e não do dinheiro","fórmula do tipo de pool, com as reservas lidas quando existem","outra carteira do próprio agente comprou ou vendeu antes no mesmo bloco","tentativas revertidas que pagaram gas, e ordens que não entraram"};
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
   r.Measured=legs.Count(l=>l.FillPrice>0);r.Trust=legs.Where(l=>!l.Order.Blocked).Select(l=>l.Pool==null?PoolTrust.Assumed:l.Pool.Trust).DefaultIfEmpty(PoolTrust.Unknown).Min();return r;
  }
  // A sale that ended in zero did not write its gas nor its fee. They are the ones of the purchase of the same operation.
  static ExecLeg[] Whole(IList<ExecLeg> legs){
   var first=legs[0].Order;return legs.Select(l=>{if(l.Order==first||!l.Order.Cut)return l;var o=l.Order.Copy();o.Gas=first.Gas;o.FeePct=first.FeePct;if(!(o.SlipPct>0))o.SlipPct=first.SlipPct;var c=new ExecLeg{Order=o,Fraction=l.Fraction,FillPrice=l.FillPrice,Pool=l.Pool,Failed=l.Failed,Never=l.Never,AheadUsd=l.AheadUsd,AheadTokens=l.AheadTokens};return c;}).ToArray();
  }
  // What the pool pays for each dollar that enters, compared with its price before any order: 1 = no impact.
  static double Pays(ExecLeg l,double value,double price,int on,double held,ref bool beyond){
   if(!(value>0))return 0;var o=l.Order;if(on<Impact)return 1-PaperMath.Impact(value,o.Liquidity);
   var p=l.Pool!=null?l.Pool.At(price):ExecPool.Of(price,o.Liquidity,0);if(!p.Ok)return 0;p.Beyond=false;double at=p.Price;
   if(held>0)Take(p,held);if(on>=Together){if(o.Buy)p.Out(l.AheadUsd);else p.Back(l.AheadTokens);}
   double got=o.Buy?p.Out(value)*at/value:p.Back(value/at)/value;beyond|=p.Beyond;return got;
  }
  // The pool as it would be if our own purchase had stayed in it: the same trades of the others, with these tokens in our hands.
  static void Take(ExecPool p,double tokens){
   if(p.Kind==AmmKind.Concentrated){double left=1/p.Root-tokens/p.Depth;if(!(left>0))return;double to=1/left;p.Usd+=p.Depth*(to-p.Root);p.Root=to;p.Tokens=Math.Max(0,p.Tokens-tokens);return;}
   double x=p.Tokens+p.GhostTokens,y=p.Usd+p.GhostUsd;if(tokens>=x)return;double usd=x*y/(x-tokens)-y;p.Tokens=Math.Max(0,p.Tokens-tokens);p.Usd+=usd;
  }
  static double Run(ExecLeg[] legs,ExecRules rules,int on,bool stays,ref bool beyond){
   var c=rules.Chain;double gasNew=rules.GasUsd,deposit=on>=Gas?c.DepositUsd(rules.CoinUsd):0,approve=on>=Gas&&rules.Approve?c.Approval.Of(rules.GasLevel)*(rules.CoinUsd>0?rules.CoinUsd.Value:c.CoinUsd.Base):0;
   var buy=legs[0];double cash=0,qty=0;double paid=buy.Order.Gross;if(on>=Failure){cash-=buy.Failed*gasNew;if(buy.Never)return cash;}
   {var o=buy.Order;double x=Math.Max(0,paid-(on>=Gas?gasNew+deposit:o.Gas)-paid*(on>=Fees?rules.ProtocolPct:o.FeePct)/100),price=o.Price;bool fill=on>=Fill&&buy.FillPrice>0;if(on>=Fees)x*=1-PoolFee(buy,rules);
    if(fill)price=buy.FillPrice.Value;else x*=1-o.SlipPct/100;double keep=1-Part(o.Tax);if(on<Tax)x*=keep;x*=Pays(buy,x,price,on,0,ref beyond);if(on>=Tax)x*=keep;qty=x/price;cash-=paid;}
   bool approved=false,open=true;
   foreach(var l in legs.Skip(1)){
    var o=l.Order;double part=Math.Max(0,Math.Min(1,l.Fraction)),q=qty*part,outside=qty;bool all=part>=1;if(on>=Failure)cash-=l.Failed*gasNew;qty-=q;if(o.Blocked||on>=Failure&&l.Never)continue;
    bool fill=on>=Fill&&l.FillPrice>0;double price=fill?l.FillPrice.Value:o.Price,gross=q*price,x=gross,keep=1-Part(o.Tax);if(!(o.Liquidity>0)&&(on<Impact||l.Pool==null))gross=x=0;
    if(on>=Tax)x*=keep;if(on>=Fees)x*=1-PoolFee(l,rules);x*=Pays(l,x,price,on,stays?outside:0,ref beyond);if(on<Tax)x*=keep;if(!fill)x*=1-o.SlipPct/100;
    x-=on>=Fees?x*rules.ProtocolPct/100:gross*o.FeePct/100;x-=on>=Gas?gasNew+(approved?0:approve):o.Gas;
    // Nobody pays the network to receive less than it charges: the tokens stay, and are worth nothing.
    if(x>0){cash+=x;approved=true;if(all)open=false;}
   }
   return open?cash:cash+deposit;
  }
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
   new ExecScene{Id="juntas",Name="Três carteiras compram e vendem juntas",Wallets=3},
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
  public static ExecResult One(ExecMarket m,ExecScene s,double liquidity,double size,double tax=0){
   var rules=ExecRules.For(m.Chain,m.FeePct);rules.GasLevel=s.GasLevel;rules.ProtocolPct=s.Protocol;var pool=m.Pool(liquidity);
   var buy=EngineOrder.New(true,size,1,liquidity,tax);double exit=s.ExitPrice;var after=pool.At(exit).Left(s.Left);double left=s.Left>0?liquidity*Math.Sqrt(exit)*s.Left:0;
   var sell=EngineOrder.New(false,buy.Recorded*exit,exit,left,tax,.06,.8,1,s.Blocked);double others=(s.Wallets-1)*size;
   // The agent writes a pool that ended with zero, whatever the price was.
   if(left<=0){sell.Gross=0;sell.Recorded=0;sell.Cut=true;}
   var legs=new[]{new ExecLeg{Order=buy,Pool=pool,FillPrice=s.Slides?(double?)s.EntrySlide:null,Failed=s.FailedBuy,Never=s.Never,AheadUsd=others},new ExecLeg{Order=sell,Pool=after,FillPrice=s.Slides?(double?)(exit*s.ExitSlide):null,Failed=s.FailedSell,AheadTokens=others*buy.Recorded/size}};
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
