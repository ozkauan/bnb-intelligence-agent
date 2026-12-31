using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The execution study: what a virtual order would have received in the pool, beside what the agent wrote. Nothing here is read by the engine.
 // These first types only know the market: how a pool pays, and what each network charges.

 // How much the numbers of a pool can be trusted. Read = its own reserves, from the chain. Derived = the V2 formula over the liquidity of the source, for a pool known to be V2.
 // Assumed = the same formula, for a pool whose format nobody read, or a V3 without its depth. Unknown = there is nothing to calculate with.
 public enum PoolTrust {Unknown,Assumed,Derived,Read}
 public enum AmmKind {Unknown,ConstantProduct,Concentrated,Curve}

 // One pool at one moment, in dollars. Out and Back do not include the fee of the pool: it is taken before, so that each cost has its own line.
 public sealed class ExecPool {
  public AmmKind Kind;public PoolTrust Trust;public string Source;public double Fee; // Fee = part of the amount that enters, from 0 to 1
  public double Tokens,Usd;              // what a trade can take from the pool
  public double GhostTokens,GhostUsd;    // a launch curve quotes as if it had more than it has. What is a ghost can never be withdrawn
  public double Depth,Root,Low,High;     // V3: active liquidity, square root of the price, and the ends of the range where that liquidity is certain
  public bool Beyond;                    // the last trade left the certain range of a V3: from there on the same depth was supposed
  public double Price{get{return Kind==AmmKind.Concentrated?Root*Root:(Tokens+GhostTokens)>0?(Usd+GhostUsd)/(Tokens+GhostTokens):0;}}
  public bool Ok{get{return Trust!=PoolTrust.Unknown&&Price>0&&!double.IsInfinity(Price)&&!double.IsNaN(Price);}}
  public ExecPool Copy(){return (ExecPool)MemberwiseClone();}

  // Half of the liquidity on each side, as the agent does. liquidity in dollars, both sides together.
  public static ExecPool Of(double? price,double? liquidity,double feePct,bool v2=false,string source=null){
   if(!(price>0)||!(liquidity>0)||double.IsInfinity(price.Value)||double.IsInfinity(liquidity.Value))return new ExecPool{Source=source};
   return new ExecPool{Kind=AmmKind.ConstantProduct,Trust=v2?PoolTrust.Derived:PoolTrust.Assumed,Source=source,Fee=feePct/100,Usd=liquidity.Value/2,Tokens=liquidity.Value/2/price.Value};
  }
  // tokens and usd = what the curve really holds. The ghosts complete the reserves used in the formula.
  public static ExecPool Curve(double tokens,double usd,double ghostTokens,double ghostUsd,double feePct){return new ExecPool{Kind=AmmKind.Curve,Trust=PoolTrust.Derived,Fee=feePct/100,Tokens=tokens,Usd=usd,GhostTokens=ghostTokens,GhostUsd=ghostUsd};}
  // width = how much the price can move, in percent to each side, with the active liquidity still certain.
  public static ExecPool V3(double price,double depth,double lowPrice,double highPrice,double tokens,double usd,double feePct){return new ExecPool{Kind=AmmKind.Concentrated,Trust=PoolTrust.Read,Fee=feePct/100,Root=Math.Sqrt(price),Depth=depth,Low=Math.Sqrt(lowPrice),High=Math.Sqrt(highPrice),Tokens=tokens,Usd=usd};}

  // Tokens received for these dollars, already without the fee. The pool changes: the next order finds what this one left.
  public double Out(double usd){
   if(!Ok||!(usd>0))return 0;double got;
   if(Kind==AmmKind.Concentrated){if(!(Depth>0))return 0;double to=Root+usd/Depth;if(to>High)Beyond=true;got=Math.Min(Tokens,Depth*(1/Root-1/to));Root=to;}
   else{double x=Tokens+GhostTokens,y=Usd+GhostUsd;got=Math.Min(Tokens,x*usd/(y+usd));}
   Tokens-=got;Usd+=usd;return got;
  }
  // Dollars received for these tokens. Never more than the pool holds.
  public double Back(double tokens){
   if(!Ok||!(tokens>0))return 0;double got;
   if(Kind==AmmKind.Concentrated){if(!(Depth>0))return 0;double to=1/(1/Root+tokens/Depth);if(to<Low)Beyond=true;got=Math.Min(Usd,Depth*(Root-to));Root=to;}
   else{double x=Tokens+GhostTokens,y=Usd+GhostUsd;got=Math.Min(Usd,y*tokens/(x+tokens));}
   Usd-=got;Tokens+=tokens;return got;
  }
  // An order of another wallet that goes first. In a V2 of BNB Chain or Ethereum the fee stays in the pool with the trade. In a V3 it waits apart, and in a curve it leaves.
  public void Enter(double net,double fee,bool keeps){Out(net);if(keeps&&Kind==AmmKind.ConstantProduct&&net>0)Usd+=fee;}
  public void Leave(double net,double fee,bool keeps){Back(net);if(keeps&&Kind==AmmKind.ConstantProduct&&net>0)Tokens+=fee;}
  // Part of the liquidity that is left after somebody withdraws the rest. Trades keep the product; a withdrawal keeps the price.
  public ExecPool Left(double part){var p=Copy();part=Math.Max(0,Math.Min(1,part));p.Tokens*=part;p.Usd*=part;p.GhostTokens*=part;p.GhostUsd*=part;p.Depth*=part;return p;}
  // The same pool at another price, moved by the trades of others: they keep the product of the two sides, or the depth of a V3.
  public ExecPool At(double price){
   var p=Copy();if(!Ok||!(price>0))return p;double k=Math.Sqrt(price/Price);if(Kind==AmmKind.Concentrated){double usd=Depth*Root*(k-1),tok=Depth/Root*(1/k-1);p.Root*=k;p.Usd=Math.Max(0,Usd+usd);p.Tokens=Math.Max(0,Tokens+tok);if(p.Root<Low||p.Root>High)p.Beyond=true;return p;}
   double x=(Tokens+GhostTokens)/k,y=(Usd+GhostUsd)*k;p.Tokens=Math.Max(0,x-GhostTokens);p.Usd=Math.Max(0,y-GhostUsd);if(GhostTokens>0||GhostUsd>0){p.GhostTokens=x-p.Tokens;p.GhostUsd=y-p.Usd;}return p;
  }
 }

 // One premise of cost, with where it came from. Nothing of this was measured in a transaction of the program, because the program never sends one.
 public sealed class CostFact {
  public string Name,Unit,Nature,Source;public double Low,Base,High;
  public CostFact(string name,double low,double mid,double high,string unit,string nature,string source){Name=name;Low=low;Base=mid;High=high;Unit=unit;Nature=nature;Source=source;}
  public double Of(int level){return level<0?Low:level>0?High:Base;}
 }
 // What each network charges. Amounts in its own coin, because the dollar of the coin moves every day. No value of BNB Chain is used for another network.
 public sealed class ChainCosts {
  public const string Checked="2026-12-30",Declared="publicado",Guess="hipótese",Seen="observado por terceiro";
  public string Chain,Name,Coin;public CostFact Gas,Approval,Deposit,CoinUsd,Delay,DexFee,CurveMin,Reverted;
  // The gas of one trade in dollars. usd = price of the coin when it is known; without it, the premise of the table.
  public double GasUsd(int level=0,double? usd=null){return Gas.Of(level)*(usd>0?usd.Value:CoinUsd.Base);}
  // A deposit is not a cost: it returns when the account of the token is closed. It is lost when the token can never leave.
  public double DepositUsd(double? usd=null){return Deposit.Base*(usd>0?usd.Value:CoinUsd.Base);}
  public CostFact[] Facts{get{return new[]{Gas,Approval,Deposit,CoinUsd,Delay,DexFee,CurveMin,Reverted}.Where(f=>f!=null).ToArray();}}
  const string Gecko="CoinGecko",Units="unidades de gas de uma troca com roteador";
  public static readonly ChainCosts[] All={
   new ChainCosts{Chain="bsc",Name="BNB Chain",Coin="BNB",
    Gas=new CostFact("Gas por troca",.0000065,.00001,.0003,"BNB",Guess,"0,05 gwei é o preço padrão publicado pela rede. 200 mil "+Units+" é estimativa; o alto usa 1 gwei e 300 mil"),
    Approval=new CostFact("Autorização do token",0,.0000025,.00005,"BNB",Guess,"50 mil unidades, uma vez por token, antes da primeira venda"),Deposit=new CostFact("Depósito por token",0,0,0,"BNB",Declared,"não existe nesta rede"),
    CoinUsd=new CostFact("Preço da moeda",461.3,461.3,461.3,"US$",Seen,Gecko),Delay=new CostFact("Espera até entrar em bloco",.5,2,10,"s",Guess,"bloco de 0,45 s; envio e fila não foram medidos"),
    DexFee=new CostFact("Taxa do pool",.01,.25,1,"%",Declared,"PancakeSwap V2: 0,25%. V3: 0,01, 0,05, 0,25 ou 1%. Curva Four.meme: 1%"),
    CurveMin=new CostFact("Taxa mínima por troca na curva",.001,.001,.001,"BNB",Declared,"Four.meme, página \"How it works\", lida em 30/12/2026: 1%, no mínimo 0,001 BNB")},
   new ChainCosts{Chain="ethereum",Name="Ethereum",Coin="ETH",
    Gas=new CostFact("Gas por troca",.00009,.00021,.0018,"ETH",Seen,"Etherscan: 0,591 gwei e troca de US$ 0,332 em 30/12/2026. O alto usa 5 gwei"),
    Approval=new CostFact("Autorização do token",0,.00003,.00025,"ETH",Guess,"50 mil unidades, uma vez por token"),Deposit=new CostFact("Depósito por token",0,0,0,"ETH",Declared,"não existe nesta rede"),
    CoinUsd=new CostFact("Preço da moeda",1591.65,1591.65,1591.65,"US$",Seen,Gecko),Delay=new CostFact("Espera até entrar em bloco",6,12,36,"s",Guess,"um bloco a cada 12 s"),
    DexFee=new CostFact("Taxa do pool",.01,.3,1,"%",Declared,"Uniswap V2: 0,30%. V3: 0,01, 0,05, 0,30 ou 1%")},
   new ChainCosts{Chain="solana",Name="Solana",Coin="SOL",
    Gas=new CostFact("Gas por troca",.000005,.000105,.005,"SOL",Guess,"0,000005 SOL por assinatura é publicado. A prioridade, de 0,0001, é estimativa: a média da rede foi 0,000065 no total em 18/10/2026"),
    Approval=new CostFact("Autorização do token",0,0,0,"SOL",Declared,"não existe nesta rede"),Deposit=new CostFact("Depósito por token",0,.00203928,.00203928,"SOL",Declared,"conta do token, devolvido ao fechar a conta"),
    CoinUsd=new CostFact("Preço da moeda",60.68,60.68,60.68,"US$",Seen,Gecko),Delay=new CostFact("Espera até entrar em bloco",.4,2,20,"s",Guess,"um bloco a cada 0,4 s; envio e fila não foram medidos"),
    DexFee=new CostFact("Taxa do pool",.25,1.25,1.25,"%",Declared,"PumpSwap: de 1,25% logo após a migração a 0,30% nos maiores. Curva: 1,25%"),
    Reverted=new CostFact("Trocas revertidas",16.7,30.2,53.1,"%",Seen,"todas as carteiras, inclusive robôs, em 25/12/2026, por um fornecedor de robôs. Não é a taxa de uma ordem do agente")}};
  public static ChainCosts Find(string chain){return All.FirstOrDefault(c=>c.Chain==chain);}
 }
}
