// Round P1.1, front D. The expected values come from tests/referencia/custos.py: another calculation, with whole numbers and the rounding of the contracts, that shares no code with the program.
// Every token, pool and price is fictitious.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 sealed class RefCase {
  public string Name;public double Size,Liquidity,Price,Fee,BuyTax,SellTax,Gas,Protocol,Last,Mean;public int Decimals,FailedBuy,FailedSell,Wallets;public bool Curve,Approve,Stays;public double[] Sales;public double Left=1; // Left = part of the liquidity that is still there at the sale. Sales = price factor and part of what is held, in pairs
  public RefCase(string name,double size,double liquidity,double price,int decimals,double fee,bool curve,double buyTax,double sellTax,double gas,bool approve,double protocol,int failedBuy,int failedSell,int wallets,bool stays,double last,double mean,params double[] sales){
   Name=name;Size=size;Liquidity=liquidity;Price=price;Decimals=decimals;Fee=fee;Curve=curve;BuyTax=buyTax;SellTax=sellTax;Gas=gas;Approve=approve;Protocol=protocol;FailedBuy=failedBuy;FailedSell=failedSell;Wallets=wallets;Stays=stays;Last=last;Mean=mean;Sales=sales;}
  // What one unit of the token is worth: the contract rounds each trade down to it.
  public double Dust{get{return Price*Math.Pow(10,-Decimals)*Sales.Where((v,i)=>i%2==0).Max()*(2+Sales.Length);}}
 }
 public partial class MainForm {
  static readonly RefCase[] RefCases={
   new RefCase("V2, US$ 5, só a taxa",5,50000,1.0000000,18,0.25,false,0.0,0.0,0,false,0.0,0,0,1,false,-0.026950516436,-0.026950516436,1,1),
   new RefCase("V2, US$ 5, gas e autorização",5,50000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,1,false,-0.037277151138,-0.037277151138,1,1),
   new RefCase("V2, US$ 5, pool de US$ 10 mil",5,10000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,1,false,-0.045173920801,-0.045173920801,1,1),
   new RefCase("V2, US$ 1.000, pool de US$ 10 mil",1000,10000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,1,false,-288.527678285247,-288.527678285247,1,1),
   new RefCase("imposto de 5% por lado",5,50000,1.0000000,18,0.25,false,5.0,5.0,0.0046,true,0.0,0,0,1,false,-0.521616681408,-0.521616681408,1,1),
   new RefCase("imposto diferente por lado, ordem grande",500,20000,1.0000000,18,0.25,false,3.0,10.0,0.0046,false,0.0,0,0,1,false,-102.754272026168,-102.754272026168,1,1),
   new RefCase("terminal de 1% por lado",5,50000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,1.0,0,0,1,false,-0.136175722452,-0.136175722452,1,1),
   new RefCase("uma tentativa perdida por lado",5,50000,1.0000000,18,0.25,false,0.0,0.0,0.1384,true,0.0,1,1,1,false,-0.580904459899,-0.580904459899,1,1),
   new RefCase("duas vendas, 1,5 e 0,8",100,20000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,1,false,12.664183949385,12.664183949385,1.5,0.5,0.8,1),
   new RefCase("queda de 90%",5,10000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,1,false,-4.509358572222,-4.509358572222,0.1,1),
   new RefCase("token com 9 casas, preço baixo",5,50000,0.0000031,9,0.25,false,0.0,0.0,0.0046,false,0.0,0,0,1,false,-0.036123901138,-0.036123901138,1,1),
   new RefCase("token com 2 casas",5,50000,0.0130000,2,0.25,false,0.0,0.0,0.0046,false,0.0,0,0,1,false,-0.036182245321,-0.036182245321,1,1),
   new RefCase("token sem casas, US$ 0,013 cada",5,50000,0.0130000,0,0.25,false,0.0,0.0,0.0046,false,0.0,0,0,1,false,-0.039031586776,-0.039031586776,1,1),
   new RefCase("três carteiras de US$ 100",100,50000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,3,false,-4.361311638959,-2.834891647653,1,1),
   new RefCase("três carteiras de US$ 100 com imposto de 10%",100,10000,1.0000000,18,0.25,false,10.0,10.0,0,false,0.0,0,0,3,false,-32.178460955761,-27.279772409342,1,1),
   new RefCase("quatro carteiras de US$ 5, terminal e gas alto",5,10000,1.0000000,18,0.25,false,0.0,0.0,0.1384,false,1.0,0,0,4,false,-0.461747811614,-0.434812671114,1,1),
   new RefCase("três carteiras de US$ 1.000",1000,50000,1.0000000,18,0.25,false,0.0,0.0,0.0046,false,0.0,0,0,3,false,-307.628531877209,-197.123878417183,1,1),
   new RefCase("três carteiras de US$ 1.000, taxa de 1%",1000,10000,1.0000000,18,1.0,false,0.0,0.0,0,false,0.0,0,0,3,false,-749.751373204977,-551.494812513260,1,1),
   new RefCase("curva, US$ 5, taxa mínima",5,50000,1.0000000,18,1.0,true,0.0,0.0,0.0046,true,0.0,0,0,1,false,-0.934049414943,-0.934049414943,1,1),
   new RefCase("curva, US$ 25, taxa mínima",25,50000,1.0000000,18,1.0,true,0.0,0.0,0.0046,true,0.0,0,0,1,false,-0.965013809245,-0.965013809245,1,1),
   new RefCase("curva, US$ 100, passa da mínima",100,50000,1.0000000,18,1.0,true,0.0,0.0,0.0046,true,0.0,0,0,1,false,-2.514989265283,-2.514989265283,1,1),
   new RefCase("curva, três carteiras de US$ 10",10,10000,1.0000000,18,1.0,true,0.0,0.0,0,false,0.0,0,0,3,false,-1.042753227191,-0.994838191403,1,1),
   new RefCase("nossa compra fica no pool, imposto de 10%",500,10000,1.0000000,18,0.0,false,10.0,0.0,0,false,0.0,0,0,1,true,-45.871559633028,-45.871559633028,1,1),
   new RefCase("nossa compra e a taxa ficam no pool",500,10000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,1,true,-2.281251556714,-2.281251556714,1,1),
   new RefCase("nossa compra fica no pool, duas vendas com imposto",500,10000,1.0000000,18,1.0,false,3.0,10.0,0,false,0.0,0,0,1,true,-66.579420491312,-66.579420491312,1,0.5,1,1),
   new RefCase("três carteiras de US$ 1.000, tudo fica no pool",1000,50000,1.0000000,18,0.25,false,0.0,0.0,0.0046,false,0.0,0,0,3,true,-148.639784414460,-4.638648471251,1,1),
   new RefCase("95% da liquidez retirada, a nossa compra estava no pool",250,10000,1.0000000,18,0.25,false,0.0,0.0,0.0046,true,0.0,0,0,1,true,-119.085610619563,-119.085610619563,1,1){Left=0.05},
   new RefCase("metade da liquidez retirada, três carteiras no pool",100,10000,1.0000000,18,0.25,false,0.0,0.0,0.0046,false,0.0,0,0,3,true,-16.223716777189,-5.800130744082,1,1){Left=0.5}};
  // One wallet of the case, with place others before it. The price of the pool is the measured one, so the fixed deviation of the agent stays out.
  static ExecResult RefRun(RefCase c,int place){
   var rules=ExecRules.For("bsc",c.Fee);rules.Curve=c.Curve;rules.SwapUsd=c.Gas;rules.Approve=c.Approve;rules.ProtocolPct=c.Protocol;double half=c.Liquidity/2;var pool=c.Curve?ExecPool.Curve(half/c.Price,half,half/c.Price*.5,half*.5,c.Fee):ExecPool.Of(c.Price,c.Liquidity,c.Fee,true);
   var o=EngineOrder.New(true,c.Size,c.Price,c.Liquidity,c.BuyTax);bool last=place==c.Wallets-1;Func<int,ExecLeg> buy=i=>new ExecLeg{Order=o,Pool=pool,FillPrice=c.Price,Failed=last&&i==place?c.FailedBuy:0,AheadUsd=i*c.Size,AheadOrders=i};
   var legs=new List<ExecLeg>{buy(place)};double before=Enumerable.Range(0,place).Sum(i=>ExecAccount.Held(buy(i),rules));
   for(int i=0;i<c.Sales.Length;i+=2){double price=c.Price*c.Sales[i];legs.Add(new ExecLeg{Order=EngineOrder.New(false,o.Recorded*c.Sales[i],price,c.Liquidity*Math.Sqrt(c.Sales[i])*c.Left,c.SellTax),Pool=pool.At(price).Left(c.Left),FillPrice=price,Fraction=c.Sales[i+1],Failed=last?c.FailedSell:0,AheadTokens=before,AheadOrders=place});}
   return ExecAccount.Compare(legs,rules);
  }
  static void CostReference(){
   var bad=new List<string>();foreach(var c in RefCases){var all=Enumerable.Range(0,c.Wallets).Select(i=>RefRun(c,i)).ToArray();var r=all.Last();double last=c.Stays?r.Stays:r.Net,mean=all.Average(x=>c.Stays?x.Stays:x.Net),room=(c.Wallets>1?2e-6:2e-7)*c.Size+c.Dust; // the program splits the orders in front in equal parts, and the reference sells what each one really holds. With the impact in the pool, an order only knows the wallets before it, so only the last of the queue is compared
    if(!all.All(x=>x.Known&&Near(x.Parts.Sum(p=>p.Usd),x.Gap))||!(Math.Abs(last-c.Last)<=room)||!(c.Stays&&c.Wallets>1)&&!(Math.Abs(mean-c.Mean)<=room))bad.Add(c.Name+": ultima "+last.ToString("0.000000")+" em vez de "+c.Last.ToString("0.000000")+", media "+mean.ToString("0.000000")+" em vez de "+c.Mean.ToString("0.000000"));}
   Check(bad.Count==0,bad.Count+" de "+RefCases.Length+" casos nao batem com a referencia:\n  "+string.Join("\n  ",bad));
  }
 }
}
