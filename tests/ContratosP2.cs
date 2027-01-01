using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static partial void DeskTests(Dictionary<string,Action> to,FakeNet net);static partial void TriTests(Dictionary<string,Action> to,FakeNet net);static partial void SafeTests(Dictionary<string,Action> to,FakeNet net);static partial void PostTests(Dictionary<string,Action> to,FakeNet net);static partial void IdeaTests(Dictionary<string,Action> to,FakeNet net);
  static partial void JointP2(Dictionary<string,Action> to,FakeNet net);static partial void ReviewP2(Dictionary<string,Action> to);static partial void ExitsP2(Dictionary<string,Action> to,FakeNet net); // written by the integration
  static Dictionary<string,Action> TestsP2(FakeNet net){var all=new Dictionary<string,Action>{{"p2 contrato regras",P2Rules},{"p2 contrato contas",P2Math},{"p2 contrato limites",P2Limits},{"p2 contrato robos",P2Sandwich},{"p2 contrato falhas",P2Failed}};DeskTests(all,net);TriTests(all,net);SafeTests(all,net);PostTests(all,net);IdeaTests(all,net);JointP2(all,net);ReviewP2(all);ExitsP2(all,net);ScopeP2(all);return all;}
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
  // Every limit of Ethereum that depends on the size of the order keeps the proportion of the order of BNB Chain. No limit of a new network is ever looser.
  static void P2Limits(){
   foreach(var chain in StudiesP2.Networks){var r=NetRules.For(chain);double times=r.Entry/5;for(int i=0;i<3;i++){var b=PaperProfile.All[i];var l=ProfileSettings.Defaults().Profiles[b.Name];var n=r.Profiles[i];Check(n.Name==b.Name,"mesma ordem");Near(r.Entry/n.MinLiq,5/b.MinLiq,chain+": a mesma parte do pool");Near(r.Entry/n.MinVol,5/b.MinVol,chain+": a mesma parte do volume");
     Check(n.MinLiq>=b.MinLiq&&n.MinVol>=b.MinVol&&n.MinScore>=b.MinScore&&n.MinCap>=l.MinMC&&n.MaxCap<=l.MaxMC&&n.MinAge>=l.MinAge&&n.MaxAge<=l.MaxAge,chain+": nenhum limite mais frouxo");}
    var control=NetRules.Control(chain);Check(control.Profiles.Select(p=>p.Key()).SequenceEqual(r.Profiles.Select(p=>p.Key())),"o controle so muda o dinheiro");
    var other=r.Copy();other.Profiles=r.Profiles.Select((p,i)=>MainForm.WithLimits(p.Name,MainForm.Limits(p).Select((v,k)=>k==0?v+1000:v).ToArray())).ToArray();Check(other.Flaw()==null&&other.Cohort("S","A")!=r.Cohort("S","A"),"outro limite, outra coorte");
    var js=new System.Web.Script.Serialization.JavaScriptSerializer();var back=NetRules.Read(js.Serialize(other),chain);Check(back!=null&&back.Key()==other.Key(),"o arquivo guarda os limites");other.Profiles=other.Profiles.Take(2).ToArray();Check(other.Flaw()!=null&&NetRules.Read(js.Serialize(other),chain)==null,"um perfil que falta nao e completado");other.Profiles=null;Check(other.Flaw()!=null&&NetRules.Read(js.Serialize(other),chain)==null,"sem limites nao compra");}
   // The same market, 12,000 dollars of liquidity: enough for the order of Solana, little for the one of Ethereum.
   foreach(var chain in StudiesP2.Networks){var gates=new List<object>();Desk2((d,facts)=>{var w=new DeskWorld(chain,d,facts);w.Liquidity=14000;var v=w.Buy();Check(v.Held.Length==(chain==Chains.Solana?1:0),chain+" com US$ 14 mil de liquidez");if(chain==Chains.Ethereum)Check(v.Reasons.Any(x=>x.Key.StartsWith("Liquidez abaixo de US$ 15.000")),"o motivo diz o limite da rede");});}
  }
  // The orders that fail cost money in every new network, and the unknown is never charged as zero.
  static void P2Failed(){foreach(var chain in StudiesP2.Networks){var f=NetCharge.Failed(chain);Check(f!=null&&f.Base>0&&f.Low<=f.Base&&f.Base<=f.High&&f.High<100,chain+": premissa de falhas");var g=NetCharge.Of(chain,chain==Chains.Solana?100:2000,.2,DateTime.UtcNow);Near(g.FailureUsd,g.SwapUsd*(f.Base/100)/(1-f.Base/100),"o esperado de tentativas que falham antes da que passa");
    var q=new DeskWorld(chain,System.IO.Path.Combine(System.IO.Path.GetTempPath(),"nada")).Quote(DeskWorld.Key(chain,1),.001,DateTime.UtcNow);var none=g.Copy();none.FailureUsd=0;Check(NetMath.Buy(5,q,0,g,1).Tokens<NetMath.Buy(5,q,0,none,1).Tokens&&NetMath.Sell(1000,q,0,g,1,true,0).Usd<NetMath.Sell(1000,q,0,none,1,true,0).Usd,"a falha pesa nos dois lados");}NetDesks.Reset();}
  // Somebody who sees the order can trade before it and after it, and can take at most what the order tolerates. The account charges the whole tolerance on each side, always, so such a trade never makes the real result worse than the recorded one, up to the impact of that one percent, a hundred times smaller or more.
  static void P2Sandwich(){
   var random=new Random(5);for(int i=0;i<400;i++){double usd=5000+random.NextDouble()*200000,tokens=usd/.001,fee=.003,x=5+random.NextDouble()*45,tolerance=.01;Func<double,double,double,double> outOf=(from,to,give)=>{double g=give*(1-fee);return to*g/(from+g);};
    double alone=outOf(usd,tokens,x),least=alone*(1-tolerance),low=0,high=usd;for(int k=0;k<60;k++){double y=(low+high)/2,t=outOf(usd,tokens,y);if(outOf(usd+y,tokens-t,x)>=least)low=y;else high=y;}
    double took=outOf(usd,tokens,low),got=outOf(usd+low,tokens-took,x);var q=new NetQuote{Key=DeskWorld.Key(Chains.Ethereum,1),Labels=new[]{"v2"},Price=.001,PriceNative=.001/2000,Liquidity=usd*2,DepthUsd=usd,RealUsd=usd,LiqBase=tokens,LiqQuote=usd/2000,FeePct=.3,Received=DateTime.UtcNow,Origin="t"};
    var b=NetMath.Buy(x,q,0,new NetCharge(),1);Check(b.Ok&&b.Tokens<=got*(1+tolerance*x/usd)&&got<=alone,"com um robo na frente a compra ainda entrega o que foi registrado: "+b.Tokens+" e "+got);}
  }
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
  static void Near(double? a,double? b,string what){Check(a.HasValue&&b.HasValue,what+": valor desconhecido");Near(a.Value,b.Value,what);}
  static void Near(double a,double b,string what){Check(Math.Abs(a-b)<=1e-9*Math.Max(1,Math.Abs(b)),what+": "+a+" e "+b);}
 }
}
