using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static partial void DeskTests(Dictionary<string,Action> to,FakeNet net);static partial void TriTests(Dictionary<string,Action> to,FakeNet net);static partial void SafeTests(Dictionary<string,Action> to,FakeNet net);static partial void PostTests(Dictionary<string,Action> to,FakeNet net);static partial void IdeaTests(Dictionary<string,Action> to,FakeNet net);
  static partial void JointP2(Dictionary<string,Action> to,FakeNet net);static partial void ReviewP2(Dictionary<string,Action> to);static partial void ExitsP2(Dictionary<string,Action> to,FakeNet net); // written by the integration
  static Dictionary<string,Action> TestsP2(FakeNet net){var all=new Dictionary<string,Action>{{"p2 contrato regras",P2Rules},{"p2 contrato contas",P2Math}};DeskTests(all,net);TriTests(all,net);SafeTests(all,net);PostTests(all,net);IdeaTests(all,net);JointP2(all,net);ReviewP2(all);ExitsP2(all,net);ScopeP2(all);return all;}
  static void P2Clean(){NetDesks.Reset();TradeFeed.Reset();DeskFeed.Reset();P11Clean();}
  internal static NetQuote P2Quote(string chain,double price=.001,double liquidity=20000,string dex=null){
   string a=chain==Chains.Solana?"So11111111111111111111111111111111111111112":"0x"+new string('1',40),p=chain==Chains.Solana?"SysvarRent111111111111111111111111111111111":"0x"+new string('2',40);
   return new NetQuote{Key=new AssetKey(a,p,dex??(chain==Chains.Solana?"pumpswap":"uniswap"),chain),Labels=chain==Chains.Solana?new string[0]:new[]{"v2"},Symbol="TESTE",Origin="teste",Price=price,PriceNative=price/100,Liquidity=liquidity,LiqBase=liquidity/2/price,LiqQuote=liquidity/2/100,DepthUsd=liquidity/2,RealUsd=liquidity/2,Received=DateTime.UtcNow};
  }
  static void P2Rules(){
   foreach(var chain in StudiesP2.Networks){var r=NetRules.For(chain);Check(r.Flaw()==null&&r.Entry==(chain==Chains.Ethereum?25:5)&&r.Stop==20&&r.TakeProfit==30&&r.Trail==12&&r.MaxMinutes==120&&r.Exposure==3*r.Entry&&r.DrawdownPct==15&&r.DayLoss==2*r.Entry&&r.LossRow==3,"valores iguais aos da BNB: "+chain);Check(!Studies.Find(StudiesP2.Operate(chain)).Default,"operar vem desligado: "+chain);
    string c=r.Cohort("s","a");Check(c==r.Copy().Cohort("s","a")&&c!=r.Cohort("s2","a")&&c!=r.Cohort("s","a2"),"scanner e auditoria entram na coorte");var o=r.Copy();o.Stop=19;Check(o.Cohort("s","a")!=c,"mudar uma regra abre outra coorte");o.Stop=0;Check(o.Flaw()!=null,"regra invalida recusada");}
   Check(NetRules.For(Chains.Solana).Cohort("s","a")!=NetRules.For(Chains.Ethereum).Cohort("s","a"),"cada rede tem a sua coorte");Check(Throws(()=>NetRules.For(Chains.Bsc)),"a BNB Chain nao passa por este ciclo");
   Check(Studies.On(StudiesP2.Positions)&&Studies.All.All(s=>s.Key!=StudiesP2.Positions),"a cotacao das posicoes fica sempre ligada e nao aparece como opcao");
   var v=new SafetyVerdict();var k=P2Quote(Chains.Solana).Key;Check(!v.Allows(k,DateTime.UtcNow),"laudo vazio nao libera");v=new SafetyVerdict{Asset=k,State=SafetyState.Approved,KnownAt=DateTime.UtcNow,ExpiresAt=DateTime.UtcNow.AddMinutes(5),BuyTaxPct=0,SellTaxPct=0,Checks=new[]{new SafetyCheck{Key="x",Title="x",State=SafetyMark.Passed}}};
   Check(v.Allows(k,DateTime.UtcNow)&&!v.Allows(k,DateTime.UtcNow.AddMinutes(6))&&!v.Allows(P2Quote(Chains.Ethereum).Key,DateTime.UtcNow),"laudo vale so para o mercado dele e dentro do prazo");v.SellTaxPct=null;Check(!v.Allows(k,DateTime.UtcNow),"imposto desconhecido nao libera");
  }
  // The same accounts made by hand, step by step, and not by the function.
  static void P2Math(){
   var at=DateTime.UtcNow;foreach(var chain in StudiesP2.Networks){
    var q=P2Quote(chain);var g=NetCharge.Of(chain,null,null,at);Check(!g.Measured&&g.Text.Contains("premissa"),"custo sem leitura diz que e premissa");double fee=ExecRules.FeeOf(chain,q.Key.Dex,q.Key.Pair).Value/100;
    double x=5-g.SwapUsd-g.FailureUsd-g.DepositUsd;x*=1-fee;x*=.99;double pool=10000,got=(pool/.001)*x/(pool+x)*.98;var b=NetMath.Buy(5,q,2,g,1);Near(b.Tokens,got,"compra em "+chain);Near(b.Costs.Known+b.Deposit+b.Tokens*.001,5,"os custos da compra somam a diferenca toda");
    double sent=got*.97*(1-fee),usd=pool*sent/(pool/.001+sent)*.99-g.SwapUsd-g.ApprovalUsd-g.FailureUsd+b.Deposit;var s=NetMath.Sell(b.Tokens,q,3,g,1,true,b.Deposit);Near(s.Usd,usd,"venda em "+chain);Near(s.Costs.Known+s.Usd-b.Deposit,b.Tokens*.001,"os custos da venda somam a diferenca toda");
    Near(NetMath.RoundTripPct(5,q,2,3,g,1).Value,(5-usd)/5*100,"ida e volta");Check(NetMath.Buy(5,q,null,g,1).Why!=null&&NetMath.Sell(1,q,null,g,1,false,0).Why!=null,"imposto desconhecido nao vira zero");Check(NetMath.Sell(b.Tokens,q,0,g,1,true,b.Deposit,true).Usd==0,"venda bloqueada perde tudo");
    q.DepthUsd=null;if(chain==Chains.Ethereum){q.Labels=new[]{"v3"};Check(NetMath.Buy(5,q,0,g,1).Why!=null&&NetMath.Sell(1,q,0,g,1,false,0).Why!=null,"profundidade desconhecida nao vira preco");q=P2Quote(chain);q.DepthUsd=null;q.LiqQuote=1;Check(NetMath.Buy(5,q,2,g,1).Tokens<b.Tokens,"vale o lado menor do pool");q=P2Quote(chain);q.Labels=new[]{"v4"};Check(!NetMath.Buy(5,q,0,g,1).Ok,"pool concentrado sem a taxa dele");q.FeePct=1;Check(NetMath.Buy(5,q,0,g,1).Ok,"pool concentrado com profundidade e taxa lidas");}
    else{Check(NetMath.Buy(5,q,0,g,1).Why.Contains("virtual"),"PumpSwap sem reserva virtual nao compra");var worst=NetMath.Sell(b.Tokens,q,3,g,1,true,b.Deposit);q.DepthUsd=12000;var real=NetMath.Sell(b.Tokens,q,3,g,1,true,b.Deposit);Check(worst.Ok&&worst.Usd<real.Usd,"a venda sem a leitura cobra mais, nunca menos");var all=NetMath.Sell(1e12,q,0,g,1,false,0);Check(all.Usd<=q.RealUsd,"a venda nunca recebe mais que o saldo real");}q.Price=null;Check(!NetMath.Buy(5,q,0,g,1).Ok,"sem preco nao ha compra");
   }
   var calm=NetCharge.Of(Chains.Ethereum,2000,.05,at);var busy=NetCharge.Of(Chains.Ethereum,2000,4.2,at);Check(calm.Measured&&busy.SwapUsd==4.2&&busy.ApprovalUsd>.5&&busy.ApprovalUsd>calm.ApprovalUsd&&calm.SwapUsd>=.05,"a autorizacao acompanha o gas: "+calm.ApprovalUsd+" e "+busy.ApprovalUsd);
   var r=NetRules.For(Chains.Solana);Check(NetMath.Exit(r,false,0,1000,-20,-20,1000,null,1)=="Stop loss"&&NetMath.Exit(r,false,0,1000,-19.9,-19.9,1000,null,1)==null&&NetMath.Exit(r,false,0,1000,0,0,499,null,1).StartsWith("Liquidez")&&NetMath.Exit(r,false,0,1000,0,0,null,null,1)==null&&NetMath.Exit(r,false,0,1000,0,0,1000,null,120).StartsWith("Prazo")&&NetMath.Exit(r,true,30,1000,10,17.9,1000,null,5)=="Trailing stop"&&NetMath.Exit(r,false,30,1000,10,17.9,1000,null,5)==null&&NetMath.Exit(r,false,0,1000,50,50,1000,"venda bloqueada",1).StartsWith("Alerta"),"regras de saida");
   Check(NetMath.TakePartial(r,false,30)&&!NetMath.TakePartial(r,true,30)&&!NetMath.TakePartial(r,false,29.9),"parcial no alvo, uma vez");
  }
  static void Near(double a,double b,string what){Check(Math.Abs(a-b)<=1e-9*Math.Max(1,Math.Abs(b)),what+": "+a+" e "+b);}
 }
}
