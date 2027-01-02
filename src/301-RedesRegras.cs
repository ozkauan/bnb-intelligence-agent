using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The rules of the cycle of one network, as values. They begin equal to the defaults of the single wallet of BNB Chain, and changing one of them opens another cohort.
 // The person may change them; no study and no model does.
 // The money of each network is a decision of the person of 2027-01-01: Ethereum has the same proportions with five times the money, because the gas is a fixed cost for each order.
 // What one profile asks of the market in one network.
 public sealed class NetProfile {
  public string Name;public double MinLiq,MinVol,MinScore,MinCap,MaxCap,MinAge,MaxAge;
  // Each network has its own table, and each number has its reason in docs/memoria/STRATEGIES.md.
  // Solana enters with the same US$ 5 as BNB Chain, so the same pool charges the same impact and the same part of the volume: nothing observed until now asks for another number.
  // Ethereum enters with US$ 25. The limits that only make sense beside the size of the order, liquidity and volume, go up in the same proportion, and never down. The others do not depend on the size.
  // The control of US$ 5 uses the table of Ethereum too: there, only the money may be different.
  public const double EthereumTimes=5;
  public static NetProfile[] For(string chain){
   double times=chain==Chains.Ethereum?EthereumTimes:1;var limits=ProfileSettings.Defaults();
   return PaperProfile.All.Select(p=>{var l=limits.Profiles[p.Name];return new NetProfile{Name=p.Name,MinLiq=p.MinLiq*times,MinVol=p.MinVol*times,MinScore=p.MinScore,MinCap=l.MinMC,MaxCap=l.MaxMC,MinAge=l.MinAge,MaxAge=l.MaxAge};}).ToArray();
  }
  static string F(double x){return x.ToString("R",CultureInfo.InvariantCulture);}
  public string Key(){return Name+":"+string.Join(",",new[]{MinLiq,MinVol,MinScore,MinCap,MaxCap,MinAge,MaxAge}.Select(F));}
  public bool Valid(){return PaperProfile.Find(Name)!=null&&MinLiq>0&&MinLiq<=1e9&&MinVol>=0&&MinVol<=1e9&&MinScore>=0&&MinScore<=100&&MinCap>=0&&MaxCap>MinCap&&MaxCap<=1e12&&MinAge>=0&&MaxAge>MinAge&&MaxAge<=525600;}
 }
 public sealed class NetRules {
  public const string Version="N3";
  public string Chain,Scenario;public double Start=300,Entry=5,TakeProfit=30,Stop=20,Trail=12,PartialPct=50,LiquidityFallPct=50;public int MaxMinutes=120,MaxPositions=3;
  public double Exposure=15,DrawdownPct=15,DayLoss=10;public int LossRow=3;
  public NetProfile[] Profiles; // from the most careful to the least
  public double SlipPct=1,FillTolerancePct=1,MaxTaxPct=5,MaxGapPct=15;public int QuoteSeconds=45,WatchLeast=8,WatchMost=90,QueueMost=45,ExitQuoteSeconds=30;
  // The wallet that operates. Only the money changes: the percentages, the counts, the filters and the safety are the same ones in every scenario.
  public static NetRules For(string chain){return chain==Chains.Ethereum?Money(chain,1500,25,75,50):Money(chain,300,5,15,10);}
  // The same rules with the money that Ethereum had before. Only Shadow uses it, to compare: it never buys in the wallet that operates.
  public static NetRules Control(string chain){return Money(chain,300,5,15,10);}
  static NetRules Money(string chain,double start,double entry,double exposure,double dayLoss){StudiesP2.Operate(chain);return new NetRules{Chain=chain,Scenario=ScenarioOf(start),Start=start,Entry=entry,Exposure=exposure,DayLoss=dayLoss,Profiles=NetProfile.For(chain)};}
  public static string ScenarioOf(double start){return "capital-"+start.ToString("0.##",CultureInfo.InvariantCulture);}
  // Settings saved in a file. A value that is missing is never completed with the default of another network.
  static readonly string[] Needed={"Chain","Start","Entry","TakeProfit","Stop","Trail","PartialPct","LiquidityFallPct","MaxMinutes","MaxPositions","Exposure","DrawdownPct","DayLoss","LossRow","SlipPct","FillTolerancePct","MaxTaxPct","MaxGapPct","QuoteSeconds","WatchLeast","WatchMost","QueueMost","ExitQuoteSeconds","Profiles"};
  public static NetRules Read(string json,string chain){
   var js=new System.Web.Script.Serialization.JavaScriptSerializer();var raw=js.DeserializeObject(json) as Dictionary<string,object>;if(raw==null||Needed.Any(k=>!raw.ContainsKey(k)||raw[k]==null))return null;
   var r=js.Deserialize<NetRules>(json);if(r.Chain!=chain||r.Flaw()!=null)return null;r.Scenario=ScenarioOf(r.Start);return r;
  }
  public NetRules Copy(){return (NetRules)MemberwiseClone();} // the table of profiles is never changed, only replaced
  static string F(double x){return x.ToString("R",CultureInfo.InvariantCulture);}
  public string Key(){return string.Join("|",new[]{Version,Chain,Scenario??"",NetMath.Version,F(Start),F(Entry),F(TakeProfit),F(Stop),F(Trail),F(PartialPct),F(LiquidityFallPct),F(MaxMinutes),F(MaxPositions),F(Exposure),F(DrawdownPct),F(DayLoss),F(LossRow),F(SlipPct),F(FillTolerancePct),F(MaxTaxPct),F(MaxGapPct),F(QuoteSeconds),F(WatchLeast),F(WatchMost),F(QueueMost),F(ExitQuoteSeconds),string.Join("|",(Profiles??new NetProfile[0]).Select(p=>p==null?"":p.Key()))});}
  public string Cohort(string scanner,string safety){return Chain+"-"+Version+"-"+History.Hash(Key()+"|"+scanner+"|"+safety,8);}
  public string Flaw(){
   if(!(Start>=10&&Start<=1000000))return "saldo inicial de US$ 10 a US$ 1.000.000";if(!(Entry>=1&&Entry<=Start))return "entrada de US$ 1 até o saldo inicial";if(!(TakeProfit>0&&TakeProfit<=1000)||!(Stop>0&&Stop<=95)||!(Trail>0&&Trail<=95)||!(PartialPct>0&&PartialPct<100))return "alvo, stop ou trailing fora do limite";
   if(MaxMinutes<1||MaxMinutes>1440||MaxPositions<1||MaxPositions>20||LossRow<1)return "prazo ou número de posições fora do limite";if(!(Exposure>=Entry))return "a exposição máxima não cobre uma entrada";
   if(!(Exposure<=1000000)||!(DrawdownPct>0&&DrawdownPct<=100)||!(DayLoss>0&&DayLoss<=1000000))return "limite de risco inválido";if(!(LiquidityFallPct>0&&LiquidityFallPct<=100)||!(SlipPct>=0&&SlipPct<=50)||!(FillTolerancePct>0&&FillTolerancePct<=50)||!(MaxTaxPct>=0&&MaxTaxPct<=100)||!(MaxGapPct>0&&MaxGapPct<=100))return "tolerância de preço, imposto ou liquidez fora do limite";
   if(Profiles==null||Profiles.Length!=PaperProfile.All.Length||Profiles.Where((p,i)=>p==null||!p.Valid()||p.Name!=PaperProfile.All[i].Name).Any())return "limites dos perfis inválidos";
   return QuoteSeconds<1||ExitQuoteSeconds<1||WatchLeast<0||WatchMost<=WatchLeast||QueueMost<1?"tempos de cotação inválidos":null;
  }
 }

 // What the network charges for one order, read or supposed. The part supposed says so.
 public sealed class NetCharge {
  public double SwapUsd,ApprovalUsd,DepositUsd,FailureUsd,CoinUsd;public bool Measured;public string Text;public DateTime KnownAt;
  public NetCharge Copy(){return (NetCharge)MemberwiseClone();}
  // Ethereum had no measure of the trades that fail. This one was counted in public receipts, and it is only for the cycle of P2: the studies of before keep their table.
  static readonly CostFact EthereumFailed=new CostFact("Trocas revertidas",3.6,8.5,39.1,"%",ChainCosts.Seen,"45 de 529 trocas por quatro roteadores da Uniswap, em 140 blocos lidos em 01/01/2027 por um nó público. O baixo é o roteador universal e o alto é o da V2, de 64 trocas. Todas as carteiras, inclusive robôs: não é a taxa de uma ordem do agente");
  public static CostFact Failed(string chain){return chain==Chains.Ethereum?EthereumFailed:ChainCosts.Find(chain).Reverted;}
  // side = the cost of one trade that was read in the network. The premise of the table is a floor: a quiet minute never makes a trade cheaper than the usual one.
  public static NetCharge Of(string chain,double? coinUsd,double? side,DateTime at){
   var c=ChainCosts.Find(chain);if(c==null)return null;bool known=coinUsd>0&&side>=0;double coin=coinUsd>0?coinUsd.Value:c.CoinUsd.Base,table=c.GasUsd(0,coin);var r=new NetCharge{CoinUsd=coin,Measured=known,KnownAt=at,ApprovalUsd=c.Approval.Base*coin,DepositUsd=c.DepositUsd(coin)};
   r.SwapUsd=chain==Chains.Solana?Math.Max(table,side??0):side.HasValue&&known?Math.Max(c.GasUsd(-1,coin),side.Value):table;
   // The authorization follows the price of the gas of now, in the proportion of the table. It is never cheaper than the premise.
   if(known&&c.Approval.Base>0&&c.Gas.Base>0)r.ApprovalUsd=Math.Max(r.ApprovalUsd,r.SwapUsd*c.Approval.Base/c.Gas.Base);
   // Each reverted attempt pays the network. The rate is the one of all the wallets of the network, so it is a premise and not a measure of this program. A failed one is charged as a whole one, though it usually spends less gas.
   var failed=Failed(chain);if(failed!=null){double p=failed.Base/100;r.FailureUsd=r.SwapUsd*p/(1-p);}r.Text=known?"lido na rede":"premissa da tabela de custos";return r;
  }
 }
 // The result of one order. Why = it cannot be calculated, and then there is no number.
 public sealed class NetFill {public string Why;public double Tokens,Moved,Usd,Deposit,Price;public OrderCosts Costs;public bool Ok{get{return Why==null;}}} // Usd = spent in a purchase, received in a sale. Price = what each token really cost or paid. Moved = what a purchase takes out of the pool, before the tax: the limits of a contract are about it

 // The accounts of a purchase, of a sale and of an exit. Pure: the operation and the hypotheses use these same functions.
 public static class NetMath {
  public const string Version="C2"; // C2: the failed orders of Ethereum are charged too
  // The depth comes from the chain. Without it, only a V2 can be calculated from the declared balances, and the smaller of the readings counts. In the others an invented impact
  // would be an invented price. leaving = a sale: a PumpSwap without the reading of its virtual reserve is calculated only with the real balance, which charges more impact and never less.
  // What the depth read in the chain is still worth in this quote. When the declared one is newer, the pool never pays more than it declares now: money that left after the reading is not received by anybody.
  public static void Depth(NetQuote q,out double? depth,out double? real){
   depth=q.DepthUsd;real=q.RealUsd;if(!q.DepthAt.HasValue||q.Received<=q.DepthAt||!(depth>0)||!(real>0)||!ObservationResearch.Positive(q.Price))return;double most=double.PositiveInfinity,price=q.Price.Value;
   if(q.LiqQuote>=0&&q.PriceNative>0)most=q.LiqQuote.Value*price/q.PriceNative.Value;if(q.Liquidity>=0)most=Math.Min(most,NetQuality.Constant(q)?q.Liquidity.Value/2:q.Liquidity.Value);if(NetQuality.Constant(q)&&q.LiqBase>=0)most=Math.Min(most,q.LiqBase.Value*price);
   if(most<real){depth*=most/real;real=most;}
  }
  public static ExecPool Pool(NetQuote q,bool leaving,out string why){
   why=null;if(q==null||!ObservationResearch.Positive(q.Price)){why="sem preço";return null;}double? fee=q.FeePct>=0&&q.FeePct<100?q.FeePct:NetQuality.Constant(q)?ExecRules.FeeOf(q.Key.Chain,q.Key.Dex,q.Key.Pair):null;if(!fee.HasValue){why="taxa do pool desconhecida";return null;}
   double price=q.Price.Value;double? depth,real;Depth(q,out depth,out real);if(q.RealUsd>0&&real==0){why="pool vazio";return null;}if(depth>0&&real>0)return new ExecPool{Kind=AmmKind.ConstantProduct,Trust=PoolTrust.Read,Source=q.Origin,Fee=fee.Value/100,Usd=real.Value,GhostUsd=depth.Value-real.Value,Tokens=depth.Value/price};
   if(!NetQuality.Constant(q)){why="profundidade do pool desconhecida";return null;}if(!leaving&&q.Key.Dex=="pumpswap"){why="reserva virtual do pool não lida";return null;}if(!ObservationResearch.Positive(q.Liquidity)){why="sem liquidez informada";return null;}
   double usd=q.Liquidity.Value/2;if(q.LiqBase>0)usd=Math.Min(usd,q.LiqBase.Value*price);if(q.LiqQuote>0&&q.PriceNative>0)usd=Math.Min(usd,q.LiqQuote.Value*price/q.PriceNative.Value);if(!(usd>0)){why="pool vazio";return null;}
   return new ExecPool{Kind=AmmKind.ConstantProduct,Trust=q.LiqBase>0&&q.LiqQuote>0?PoolTrust.Derived:PoolTrust.Assumed,Source=q.Origin,Fee=fee.Value/100,Usd=usd,Tokens=usd/price};
  }
  static double Part(double pct){return Math.Max(0,Math.Min(100,pct))/100;}
  // usd = everything that leaves the wallet, with the costs and the deposit inside.
  public static NetFill Buy(double usd,NetQuote q,double? taxPct,NetCharge charge,double slipPct){
   string why;var p=Pool(q,false,out why);if(p==null)return new NetFill{Why=why};if(!taxPct.HasValue)return new NetFill{Why="imposto de compra desconhecido"};if(charge==null)return new NetFill{Why="custo da rede desconhecido"};if(!(usd>0))return new NetFill{Why="valor inválido"};
   double x=usd-charge.SwapUsd-charge.FailureUsd-charge.DepositUsd;if(!(x>0))return new NetFill{Why="a rede cobra mais que a entrada"};var c=new OrderCosts{Network=charge.SwapUsd+charge.FailureUsd,Deposit=charge.DepositUsd};
   c.PoolFee=x*p.Fee;x-=c.PoolFee.Value;c.Slippage=x*slipPct/100;x-=c.Slippage.Value;double price=q.Price.Value,ideal=x/price,tokens=p.Out(x);c.Impact=(ideal-tokens)*price;double kept=tokens*(1-Part(taxPct.Value));c.Tax=(tokens-kept)*price;
   return !(kept>0)?new NetFill{Why="a compra não entregaria nada"}:new NetFill{Tokens=kept,Moved=tokens,Usd=usd,Deposit=charge.DepositUsd,Price=usd/kept,Costs=c};
  }
  // approve = the first sale of this token pays the authorization, where the network has one. deposit = what comes back when nothing is left in the account.
  // blocked = the contract does not let anyone sell: nothing is received, the deposit neither.
  public static NetFill Sell(double tokens,NetQuote q,double? taxPct,NetCharge charge,double slipPct,bool approve,double deposit,bool blocked=false){
   if(!(tokens>0))return new NetFill{Why="quantidade inválida"};if(charge==null)return new NetFill{Why="custo da rede desconhecido"};if(blocked)return new NetFill{Tokens=tokens,Usd=0,Price=0,Costs=new OrderCosts{Network=0,PoolFee=0,Tax=0,Impact=0,Slippage=0}};
   string why;var p=Pool(q,true,out why);if(p==null)return new NetFill{Why=why};if(!taxPct.HasValue)return new NetFill{Why="imposto de venda desconhecido"};
   double price=q.Price.Value,net=charge.SwapUsd+(approve?charge.ApprovalUsd:0);var c=new OrderCosts{Network=net+charge.FailureUsd,Deposit=deposit};double sent=tokens*(1-Part(taxPct.Value));c.Tax=(tokens-sent)*price;double after=sent*(1-p.Fee);c.PoolFee=(sent-after)*price;
   double got=p.Back(after);c.Impact=after*price-got;c.Slippage=got*slipPct/100;double x=got-c.Slippage.Value-net-charge.FailureUsd;
   // Nobody pays the network to receive less than it charges: the tokens stay and are worth nothing.
   if(!(x+deposit>0))return new NetFill{Tokens=tokens,Usd=0,Price=0,Costs=c};x+=deposit;return new NetFill{Tokens=tokens,Usd=x,Deposit=deposit,Price=Math.Max(0,x-deposit)/tokens,Costs=c};
  }
  // How much of the entry is lost by buying and selling at once, in percent. Null = it cannot be known.
  public static double? RoundTripPct(double usd,NetQuote q,double? buyTax,double? sellTax,NetCharge charge,double slipPct){var b=Buy(usd,q,buyTax,charge,slipPct);if(!b.Ok)return null;var s=Sell(b.Tokens,q,sellTax,charge,slipPct,true,b.Deposit);return s.Ok?(double?)((usd-s.Usd)/usd*100):null;}
  // Why the position leaves, or null. netPct = result of what is left if it were sold now. wholePct = with what was already received. The same order of ExitRules, which this calls.
  public static string Exit(NetRules r,bool partial,double peakPct,double entryLiquidity,double netPct,double wholePct,double? liquidity,string critical,double minutes){
   if(critical!=null)return "Alerta de segurança: "+critical;if(netPct<=-r.Stop)return "Stop loss";if(minutes>=r.MaxMinutes)return "Prazo de "+r.MaxMinutes+" min";
   if(entryLiquidity>0&&liquidity.HasValue&&liquidity<entryLiquidity*(1-r.LiquidityFallPct/100))return "Liquidez caiu mais de "+r.LiquidityFallPct.ToString("0.#",CultureInfo.InvariantCulture)+"%";
   return partial&&wholePct<peakPct-r.Trail?"Trailing stop":null;
  }
  public static bool TakePartial(NetRules r,bool partial,double netPct){return !partial&&netPct>=r.TakeProfit;}
 }
}
