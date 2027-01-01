using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Hypotheses in Shadow. Every contract, price and result here is made up by formulas.
 public partial class MainForm {
  static partial void IdeaTests(Dictionary<string,Action> to,FakeNet net){TwinTests(to,net);SizeTests(to,net);
   to["p2 hipoteses simulacao"]=IdeaSimulation;to["p2 hipoteses redes"]=IdeaNetworks;to["p2 hipoteses sem futuro"]=IdeaNoFuture;to["p2 hipoteses saidas"]=IdeaExits;to["p2 hipoteses periodos"]=IdeaPeriods;to["p2 hipoteses formulacao"]=IdeaWriting;to["p2 hipoteses prova"]=IdeaProof;to["p2 hipoteses recusadas"]=IdeaRefused;to["p2 hipoteses acaso"]=IdeaChance;to["p2 hipoteses registro"]=IdeaRecord;to["p2 hipoteses leitura"]=IdeaTogether;to["p2 hipoteses fontes"]=IdeaFacts;to["p2 hipoteses ciclo"]=IdeaCycle;to["p2 hipoteses fora do motor"]=IdeaApart;to["p2 hipoteses tela"]=IdeaScreen;
  }
  static readonly DateTime Idea0=new DateTime(2026,3,2,0,0,0,DateTimeKind.Utc);
  static IdeaDesk BDesk(){return new BnbDesk(new ReplaySettings());}
  static IdeaSettings BRules(string chain=Chains.Bsc,string cohort="c1"){return new IdeaSettings{Chain=chain,Cohort=cohort};}
  // One reading every 30 s. path = the price in each reading, over an entry of 1. After the last one nothing arrives.
  static IdeaCase ICase(int i,DateTime at,double[] path,double? volume=null,string cohort="c1",double liquidity=100000,string chain=Chains.Bsc){
   var c=new IdeaCase{Id=chain+i,Chain=chain,Cohort=cohort,Wallet="Carteira",Strategy="Momentum",Contract=chain+"-"+i,Entered=true,Safe=true,Decided=at.AddSeconds(-20),Executed=at,BuyTax=1,Spent=5,Ended=true};c.Traits["volume"]=volume;
   c.Path.Add(new IdeaPoint{Known=c.Decided,Price=1,Liquidity=liquidity,SellTax=1});for(int k=0;k<path.Length;k++)c.Path.Add(new IdeaPoint{Known=at.AddSeconds(30*k),Price=path[k],Liquidity=liquidity,SellTax=1});return c;
  }
  static IdeaCase IReal(IdeaCase c,IdeaSettings s=null,IdeaDesk desk=null){var o=IdeaRun.Of(c,new IdeaChange(),s??BRules(),desk??BDesk());c.Recorded=o.Known?o.Net:(double?)null;return c;}
  static double[] Ramp(params double[] corners){var all=new List<double>{corners[0]};for(int i=1;i<corners.Length;i++)for(int k=1;k<=10;k++)all.Add(corners[i-1]+(corners[i]-corners[i-1])*k/10);return all.ToArray();}
  static IdeaChange Ch(IdeaKind k,double v=0,string name=""){return new IdeaChange{Kind=k,Value=v,Name=name};}
  static bool INear(double a,double b){return Math.Abs(a-b)<1e-9;}

  static void IdeaSimulation(){
   var desk=BDesk();var s=BRules();Func<double[],IdeaChange,IdeaOutcome> run=(path,v)=>IdeaRun.Of(ICase(1,Idea0,path),v,s,desk);Func<double,double> sell=null;double qty=PaperMath.Buy(5,.06,.8,1,1,100000);sell=x=>PaperMath.Sell(x,.06,.8,1,1,100000,false);
   var stop=run(new[]{1.0,.95,.7,.5},new IdeaChange());Check(stop.State==IdeaState.Closed&&stop.Why=="Stop loss"&&INear(stop.Net,sell(qty*.7)-5),"stop com a conta do agente: "+stop.Net);
   // Half at the target, the rest 12 points under the top: the same steps, made by hand.
   var top=run(new[]{1.0,1.5,2,1.7,1.6},new IdeaChange());double half=sell(qty/2*1.5),peak=(half+sell(qty/2*2)-5)/5*100,at17=(half+sell(qty/2*1.7)-5)/5*100;Check(peak-at17>12&&top.Why=="Trailing stop"&&INear(top.Net,half+sell(qty/2*1.7)-5),"parcial e trailing: "+top.Why+" "+top.Net);
   Check(run(new[]{1.0,1.5,2,1.7,1.6},Ch(IdeaKind.Share,1)).Why=="Take profit"&&INear(run(new[]{1.0,1.5,2},Ch(IdeaKind.Share,1)).Net,sell(qty*1.5)-5),"vender tudo no alvo");
   var kept=run(new[]{1.0,1.5,2,1.7,1.6},Ch(IdeaKind.Share,0));Check(kept.Why=="Trailing stop"&&INear(kept.Net,sell(qty*1.7)-5),"sem vender no alvo: "+kept.Net);
   Check(run(new[]{1.0,.99,.88,.7},Ch(IdeaKind.Stop,10)).Exit==Idea0.AddSeconds(60)&&run(new[]{1.0,.99,.88,.7},new IdeaChange()).Exit==Idea0.AddSeconds(90),"stop menor sai antes");Check(run(new[]{1.0,.7,.7,1.6},Ch(IdeaKind.Stop,60)).State==IdeaState.Lost,"sem mais cotações não há desfecho");
   Check(run(Enumerable.Repeat(1.0,300).ToArray(),new IdeaChange()).Why=="Prazo 120min"&&run(Enumerable.Repeat(1.0,300).ToArray(),Ch(IdeaKind.Minutes,30)).Exit==Idea0.AddMinutes(30),"prazo");
   // A hole in the quotes is not a result. What is left counts as nothing in the floor, and the part already sold is kept.
   var hole=ICase(1,Idea0,new[]{1.0,1.5,1.5});hole.Path.Add(new IdeaPoint{Known=Idea0.AddMinutes(20),Price=3,Liquidity=100000,SellTax=1});var lost=IdeaRun.Of(hole,new IdeaChange(),s,desk);Check(lost.State==IdeaState.Lost&&INear(lost.Net,half-5),"buraco: vale so o que ja tinha sido vendido: "+lost.Net);
   var bad=ICase(1,Idea0,new[]{1.0,.9,.5});bad.Path[2].Ok=false;bad.Path[2].Price=.01;Check(IdeaRun.Of(bad,new IdeaChange(),s,desk).Exit==Idea0.AddSeconds(60),"cotacao que nao serve nunca vira preco");
   var own=ICase(1,Idea0,Enumerable.Repeat(1.0,300).ToArray());own.MaxMinutes=60;Check(IdeaRun.Of(own,new IdeaChange(),s,desk).Exit==Idea0.AddMinutes(60)&&IdeaRun.Of(own,Ch(IdeaKind.Minutes,30),s,desk).Exit==Idea0.AddMinutes(30),"o prazo da propria posicao");
   var tax=ICase(1,Idea0,new[]{1.0,.5});tax.BuyTax=null;Check(IdeaRun.Of(tax,new IdeaChange(),s,desk).State==IdeaState.Unknown,"imposto desconhecido nao vira zero");tax=ICase(1,Idea0,new[]{1.0,.5});foreach(var p in tax.Path)p.SellTax=null;Check(!IdeaRun.Of(tax,new IdeaChange(),s,desk).Known,"nem o de venda");
   var alert=ICase(1,Idea0,new[]{1.0,1.01,1.02,1.03});alert.Path[2].Alert=true;Check(IdeaRun.Of(alert,Ch(IdeaKind.Stop,95),s,desk).Why=="Alerta contrato","o alerta do contrato vale em qualquer hipotese");
   // Filters: skipped is a known zero, and an unknown trait answers nothing.
   var f=ICase(1,Idea0,new[]{1.0,.5},500);Check(IdeaRun.Of(f,Ch(IdeaKind.AtLeast,600,"volume"),s,desk).State==IdeaState.Skipped&&IdeaRun.Of(f,Ch(IdeaKind.AtMost,600,"volume"),s,desk).State==IdeaState.Closed&&IdeaRun.Of(f,Ch(IdeaKind.AtLeast,1,"outra"),s,desk).State==IdeaState.Unknown,"filtro, e caracteristica desconhecida");
   Check(IdeaRun.Of(f,Ch(IdeaKind.Cost,3),s,desk).State==IdeaState.Skipped&&IdeaRun.Of(f,Ch(IdeaKind.Cost,20),s,desk).State==IdeaState.Closed,"limite de custo");
   var late=ICase(1,Idea0,Enumerable.Range(0,20).Select(i=>1+i*.05).Concat(new[]{1.4,1.3}).ToArray());double q2=PaperMath.Buy(5,.06,.8,1,1,100000)/1.2;Check(IdeaRun.Of(late,Ch(IdeaKind.Delay,120),s,desk).Known&&IdeaRun.Of(late,Ch(IdeaKind.Delay,120),s,desk).Net<IdeaRun.Of(late,new IdeaChange(),s,desk).Net&&INear(desk.Tokens(late,late.Path[5],5,false).Value,q2),"entrada adiada paga o preço daquela hora");
   Check(IdeaRun.Of(late,Ch(IdeaKind.Amount,10),s,desk).Spent==10&&IdeaRun.Of(late,Ch(IdeaKind.Amount,10),s,desk).Percent!=IdeaRun.Of(late,new IdeaChange(),s,desk).Percent,"entrada maior, em percentual do que gastou");
   Check(IdeaRun.Of(late,new IdeaChange(),s,desk,true).Net<IdeaRun.Of(late,new IdeaChange(),s,desk).Net,"custos piores pioram");
   // The record of the purchase is worth more than the calculation.
   late.Quantity=desk.Tokens(late,late.Path[1],5,false)*.5;Check(IdeaRun.Of(late,Ch(IdeaKind.Trail,24),s,desk).Net<0&&IdeaRun.Of(late,Ch(IdeaKind.Delay,30),s,desk).Net>0,"a quantidade registrada so vale para a mesma compra");
   var open=ICase(1,Idea0,new[]{1.0,1.01});open.Ended=false;Check(IdeaRun.Of(open,new IdeaChange(),s,desk).State==IdeaState.Open&&IdeaPair.Of(open,Ch(IdeaKind.Stop,10),s,desk).Pending,"em andamento nao tem resposta");
  }

  static IdeaCase INet(string chain,double[] path,bool depth){
   var q=P2Quote(chain);var r=NetRules.For(chain);var g=NetCharge.Of(chain,null,null,Idea0);var c=ICase(1,Idea0,path,null,"c1",20000,chain);c.Asset=q.Key;c.Labels=q.Labels;c.Network=g.SwapUsd+g.FailureUsd;c.Deposit=g.DepositUsd;if(depth)foreach(var p in c.Path){p.DepthUsd=12000;p.RealUsd=9000;p.FeePct=.3;}return c;
  }
  // The same accounts of the cycle of each network, called and not copied.
  static void IdeaNetworks(){
   foreach(var chain in StudiesP2.Networks)foreach(bool depth in new[]{true,false}){
    var r=NetRules.For(chain);var g=NetCharge.Of(chain,null,null,Idea0);var desk=new NetDesk(r,g);var s=BRules(chain);var c=INet(chain,new[]{1.0,.9,.6},depth);var o=IdeaRun.Of(c,new IdeaChange(),s,desk);
    if(!depth&&chain==Chains.Solana){Check(o.State==IdeaState.Unknown,"sem a reserva lida nao ha compra calculada");c.Quantity=3;Check(IdeaRun.Of(c,new IdeaChange(),s,desk).State==IdeaState.Closed&&IdeaRun.Of(c,Ch(IdeaKind.Amount,10),s,desk).State==IdeaState.Unknown,"mas a quantidade registrada permite refazer a saida, e so ela");continue;}
    var charge=new NetCharge{SwapUsd=g.SwapUsd+g.FailureUsd,DepositUsd=g.DepositUsd,ApprovalUsd=g.ApprovalUsd};Func<double,NetQuote> at=x=>new NetQuote{Key=c.Asset,Labels=c.Labels,Price=x,Liquidity=20000,DepthUsd=depth?12000:(double?)null,RealUsd=depth?9000:(double?)null,FeePct=depth?.3:(double?)null};
    var b=NetMath.Buy(5,at(1),1,charge,1);var first=NetMath.Sell(b.Tokens,at(.9),1,charge,1,true,g.DepositUsd);double want=(first.Usd-5)/5*100<=-20?first.Usd-5:NetMath.Sell(b.Tokens,at(.6),1,charge,1,true,g.DepositUsd).Usd-5;Check(b.Ok&&o.State==IdeaState.Closed&&o.Why=="Stop loss"&&INear(o.Net,want),chain+": "+o.Net+" e "+want);
    Check(IdeaRun.Of(c,new IdeaChange(),s,desk,true).Net<o.Net,"custos piores");c.Asset=null;Check(IdeaRun.Of(c,new IdeaChange(),s,desk).State==IdeaState.Unknown,"sem mercado nao ha conta");c.Asset=P2Quote(chain).Key;Check(IdeaRun.Of(c,new IdeaChange(),s,new NetDesk(r,null)).State==IdeaState.Unknown,"rede sem custo conhecido nao e gratis");
   }
  }

  // A decision made at one moment is the same whatever comes later.
  static void IdeaNoFuture(){
   var dice=new Random(7);var desk=BDesk();var s=BRules();int looked=0;var all=IdeaMaker.Questions(s,new IdeaCase[0],new IdeaCase[0]);
   for(int n=0;n<40;n++){double x=1;var path=Enumerable.Range(0,260).Select(i=>i==0?1:x*=Math.Exp((dice.NextDouble()-.5)*.12)).ToArray();var c=ICase(n,Idea0,path);
    foreach(var v in all){var o=IdeaRun.Of(c,v,s,desk);if(o.State!=IdeaState.Closed)continue;var cut=ICase(n,Idea0,path);foreach(var p in cut.Path.Where(p=>p.Known>o.Exit)){p.Price*=50;p.Liquidity=1;p.Alert=true;}var again=IdeaRun.Of(cut,v,s,desk);Check(again.Exit==o.Exit&&again.Net==o.Net&&again.Why==o.Why,"o futuro nao muda "+v.Text);looked++;}}
   Check(looked>500,"comparacoes: "+looked);
  }

  // Holding time, liquidity that goes away, part of the gain and the protection of who is winning.
  static void IdeaExits(){
   var desk=BDesk();var s=BRules();Func<double[],double[],IdeaCase> made=(path,liquidity)=>{var c=ICase(1,Idea0,path);for(int i=0;i<liquidity.Length;i++)c.Path[i+1].Liquidity=liquidity[i];return c;};Func<IdeaCase,IdeaChange,IdeaOutcome> run=(c,v)=>IdeaRun.Of(c,v,s,desk);
   var dry=made(new[]{1.0,1.05,1.05,1.05,1.0,.5},new[]{100000.0,150000,110000,78000,45000,30000});Check(run(dry,new IdeaChange()).Exit==Idea0.AddSeconds(120),"a regra em uso espera a metade");Check(run(dry,Ch(IdeaKind.Fall,20)).Exit==Idea0.AddSeconds(90)&&run(dry,Ch(IdeaKind.Fall,20)).Why.StartsWith("Liquidez"),"queda desde a entrada");Check(run(dry,Ch(IdeaKind.Drain,20)).Exit==Idea0.AddSeconds(60),"queda desde o maior valor: "+run(dry,Ch(IdeaKind.Drain,20)).Exit);
   var unknown=made(new[]{1.0,1.05,1.05,.5},new double[0]);foreach(var p in unknown.Path.Skip(2))p.Liquidity=null;foreach(var k in new[]{IdeaKind.Fall,IdeaKind.Drain})Check(run(unknown,Ch(k,20)).Why!="Liquidez caiu desde a entrada"&&run(unknown,Ch(k,20)).Why!="Liquidez caiu desde o maior valor","liquidez que nao foi lida nao e queda");
   var back=ICase(1,Idea0,new[]{1.0,1.25,1.1,1.0,.95,.5});Check(run(back,new IdeaChange()).Why=="Stop loss"&&run(back,Ch(IdeaKind.Guard,10)).Exit==Idea0.AddSeconds(90)&&run(back,Ch(IdeaKind.Guard,10)).Net>run(back,new IdeaChange()).Net,"ganho que volta a zero sai antes do stop");Check(run(ICase(1,Idea0,new[]{1.0,1.05,.99,.95,.5}),Ch(IdeaKind.Guard,10)).Why=="Stop loss","sem ter ganho nao ha o que proteger");
   Check(run(back,Ch(IdeaKind.Lead,10)).Exit==Idea0.AddSeconds(60),"trailing antes do alvo: "+run(back,Ch(IdeaKind.Lead,10)).Exit);var flat=ICase(1,Idea0,Enumerable.Repeat(1.0,300).ToArray());Check(run(flat,Ch(IdeaKind.Stale,30)).Exit==Idea0.AddMinutes(30)&&run(ICase(1,Idea0,Enumerable.Repeat(1.15,300).Select((x,i)=>i==0?1:x).ToArray()),Ch(IdeaKind.Stale,30)).Exit==Idea0.AddMinutes(120),"so sai pelo tempo quem nao tem lucro");
   // They only leave sooner. What the rules in use protect is still there.
   var dice=new Random(5);int sooner=0;foreach(var v in IdeaMaker.Questions(s,new IdeaCase[0],new IdeaCase[0]).Where(q=>q.Kind>IdeaKind.Allow))for(int n=0;n<30;n++){double x=1,l=100000;var c=ICase(n,Idea0,Enumerable.Range(0,260).Select(i=>i==0?1:x*=Math.Exp((dice.NextDouble()-.5)*.1)).ToArray());foreach(var p in c.Path.Skip(2))p.Liquidity=l*=Math.Exp((dice.NextDouble()-.5)*.1);var a=run(c,new IdeaChange());var b=run(c,v);if(!a.Known)continue;Check(b.Known&&b.Exit<=a.Exit&&(b.Exit<a.Exit||b.Net==a.Net&&b.Why==a.Why),"nunca adia uma saida: "+v.Text);if(b.Exit<a.Exit)sooner++;}
   Check(sooner>50,"e muda alguma coisa: "+sooner);Check(Ch(IdeaKind.Guard,10).Family==Ch(IdeaKind.Lead,10).Family&&Ch(IdeaKind.Fall,20).Family==Ch(IdeaKind.Drain,20).Family&&Ch(IdeaKind.Stale,30).Family==Ch(IdeaKind.Minutes,30).Family,"uma pergunta por assunto");
  }
  // Development, validation and test, in the order of time.
  static void IdeaPeriods(){
   var desk=BDesk();var s=BRules();IdeaCase[] learn,check;var past=IPast(90,true,3);Check(IdeaMaker.Split(past.Reverse().ToArray(),120,out learn,out check)&&learn.Length==60&&check.Length==30&&learn.Max(c=>c.At.AddMinutes(120))<check.Min(c=>c.At),"o desenvolvimento termina antes da validacao");
   var tight=past.Select((c,i)=>ICase(i,Idea0.AddMinutes(90*i),new[]{1.0,.5})).ToArray();IdeaMaker.Split(tight,120,out learn,out check);Check(check.Length==29&&check.Min(c=>c.At)>learn.Max(c=>c.At).AddMinutes(120),"quem comecou com uma posicao do desenvolvimento ainda aberta fica fora: "+check.Length);Check(!IdeaMaker.Split(past.Take(44).ToArray(),120,out learn,out check)&&!IdeaMaker.Split(past.Take(10).ToArray(),120,out learn,out check)&&learn.Length==10,"poucos contratos nao formam os dois periodos");
   var d=IdeaMaker.Of(past,s,desk,null,3);var h=d.Hints.Single(x=>x.Change.Name=="volume");Check(h.Past.All==60&&h.Later.All==30&&h.Evidence.Contains("No desenvolvimento")&&h.Evidence.Contains("Na validação"),"cada periodo com os seus casos: "+h.Evidence);
   // The later part says the opposite: it was luck or it is over, and nothing is written about it.
   var turned=past.Take(60).Concat(Enumerable.Range(60,30).Select(i=>{var c=IWorld(i,Idea0.AddHours(3*i),new Random(i),true);c.Traits["volume"]=1100-c.Traits["volume"];return c;})).ToArray();var no=IdeaMaker.Of(turned,s,desk,null,3);Check(no.Hints.All(x=>x.Change.Name!="volume")&&no.Failed>0&&no.Tried==d.Tried,"o que a validacao nega nao vira hipotese: "+no.Failed+" "+no.Why);
   // Nothing of the later part chooses the number: with other prices there, what goes to validation is the same.
   var ruined=past.Take(60).Concat(past.Skip(60).Select((c,i)=>{var x=ICase(60+i,c.At,Ramp(1,3,2,1),9000+i);return IReal(x);})).ToArray();var q1=IdeaMaker.Questions(s,past.Take(60).ToArray(),new IdeaCase[0]).Select(q=>q.Key).ToArray();var of=IdeaMaker.Of(ruined,s,desk,null,3);Check(of.Tried==q1.Length&&of.Hints.All(x=>q1.Contains(x.Change.Key)),"os limites saem so do desenvolvimento");
   Check(IdeaRules.Seal.StartsWith("2-"),"criterios novos, selo novo");
   // The test only has who began after the writing, and what validation said is kept with the hypothesis.
   string dir=Path.Combine(NewFolder(),"hipoteses");var t=past.Max(c=>c.At).AddHours(4);var world=new IdeaWorld{Now=()=>t,All=past};var book=IBook(dir,()=>t);book.Step(new[]{world});book.Close();book=IBook(dir,()=>t);var i2=book.All.Single(x=>x.Change.Name=="volume");Check(i2.CheckPairs==30&&i2.CheckDiff>0&&i2.Start>past.Max(c=>c.At)&&IdeaText.One(i2).Contains("terceiro período"),"guardado e reaberto: "+i2.CheckPairs+" "+i2.CheckDiff);book.Close();
  }

  // A world where the volume really separates who falls from who rises, or not.
  static IdeaCase IWorld(int i,DateTime at,Random dice,bool real,string cohort="c1",string chain=Chains.Bsc){
   double volume=100+dice.NextDouble()*900;bool good=real?volume>430?dice.NextDouble()<.9:dice.NextDouble()<.02:dice.NextDouble()<.5;double high=1.6+dice.NextDouble()*.4,low=.5+dice.NextDouble()*.2;
   return IReal(ICase(i,at,good?Ramp(1,high,high*.7,.4):Ramp(1,low,.3),volume,cohort,100000,chain),BRules(chain,cohort));
  }
  static IdeaCase[] IPast(int n,bool real,int seed,string chain=Chains.Bsc,double hours=3){var dice=new Random(seed);return Enumerable.Range(0,n).Select(i=>IWorld(i,Idea0.AddHours(i*hours),dice,real,"c1",chain)).ToArray();}
  static void IdeaWriting(){
   var desk=BDesk();var s=BRules();var past=IPast(60,true,3);var d=IdeaMaker.Of(past,s,desk,null,3);
   Check(d.Hints.Any(h=>h.Change.Kind==IdeaKind.AtLeast&&h.Change.Name=="volume")&&d.Hints.Count<=3&&d.Hints.Select(h=>h.Change.Family).Distinct().Count()==d.Hints.Count,"acha o filtro que existe, uma pergunta por assunto: "+string.Join("; ",d.Hints.Select(h=>h.Change.Text)));
   Check(d.Hints.All(h=>h.Evidence.Contains("contratos já encerrados")&&h.Past.Low>0&&h.Past.Worse>0)&&d.Tried>20,"com a evidencia escrita e quantas perguntas foram feitas: "+d.Tried);
   var few=IdeaMaker.Of(past.Take(20),s,desk,null,3);Check(few.Hints.Count==0&&few.Tried==0&&few.Why.Contains("20 de 45"),"20 contratos nao escrevem hipotese: "+few.Why);
   var day=past.Select((c,i)=>IWorld(i,Idea0.AddMinutes(i*10),new Random(i),true)).ToArray();Check(IdeaMaker.Of(day,s,desk,null,3).Tried==0,"nem um dia so");var same=past.Select(c=>{var x=IWorld(1,c.Executed,new Random(1),true);x.Contract="um";return x;});Check(IdeaMaker.Of(same,s,desk,null,3).Tried==0,"nem o mesmo contrato 60 vezes");
   Check(IdeaMaker.Of(past,BRules(Chains.Bsc,"c2"),desk,null,3).Contracts==0&&IdeaMaker.Of(past,BRules(Chains.Solana),desk,null,3).Contracts==0,"outra coorte e outra rede nao contam");
   var again=IdeaMaker.Of(past,s,desk,new[]{"filtro volume"},3);Check(again.Hints.All(h=>h.Change.Name!="volume"),"a mesma pergunta nao e repetida");Check(IdeaMaker.Of(past,s,desk,null,0).Hints.Count==0,"sem vaga nao escreve");
   foreach(var c in past)c.Ended=false;Check(IdeaMaker.Of(past,s,desk,null,3).Cases==0,"operacao em andamento nao sugere nada");
   var risky=IPast(60,true,3);for(int i=0;i<60;i++){risky[i].Traits[TradeTraits.Risk]=i;risky[i].Traits[TradeTraits.Liquidity]=i;risky[i].Traits[TradeTraits.Unknowns]=i%5;}var asks=IdeaMaker.Questions(s,risky,new IdeaCase[0]);Func<IdeaKind,string,bool> has=(k,name)=>asks.Any(q=>q.Kind==k&&q.Name==name);Check(has(IdeaKind.AtMost,TradeTraits.Risk)&&!has(IdeaKind.AtLeast,TradeTraits.Risk)&&has(IdeaKind.AtLeast,TradeTraits.Liquidity)&&!has(IdeaKind.AtMost,TradeTraits.Liquidity)&&!has(IdeaKind.AtLeast,TradeTraits.Unknowns),"o que mede perigo so pode ficar mais exigente");Check(Ch(IdeaKind.AtLeast,8000,TradeTraits.Volume).Text=="Só entrar com volume em 5 min de 8.000 ou mais","nome para a pessoa: "+Ch(IdeaKind.AtLeast,8000,TradeTraits.Volume).Text);
   var text=string.Join(" ",IdeaMaker.Questions(s,IPast(60,true,3),new IdeaCase[0]).Select(q=>q.Text));Check(!Regex.IsMatch(text,"seguran|honeypot|imposto|contrato",RegexOptions.IgnoreCase),"nenhuma pergunta fala da seguranca do contrato");
  }

  sealed class IdeaWorld:IIdeaSource {public string C=Chains.Bsc,Cohort="c1";public IdeaCase[] All=new IdeaCase[0];public Func<DateTime> Now;public bool Blind;public string Chain{get{return C;}}public IdeaSettings Settings(){return BRules(C,Cohort);}public IdeaDesk Desk(){return Blind?null:BDesk();}
   // Only what the program would know at that moment.
   public IdeaCase[] Cases(DateTime from){var now=Now();return All.Where(c=>c.At<=now&&c.At>=from).Select(c=>{var x=new IdeaCase{Id=c.Id,Chain=c.Chain,Cohort=c.Cohort,Strategy=c.Strategy,Contract=c.Contract,Creator=c.Creator,Entered=c.Entered,Safe=c.Safe,Reasons=c.Reasons,Decided=c.Decided,Executed=c.Executed,BuyTax=c.BuyTax,Spent=c.Spent,Traits=c.Traits,Path=c.Path.Where(p=>p.Known<=now).ToList()};x.Ended=c.Ended&&now>=c.At.AddHours(3);x.Recorded=x.Ended?c.Recorded:null;return x;}).ToArray();}}
  static IdeaBook IBook(string dir,Func<DateTime> now){var b=new IdeaBook(dir){Clock=now,Who=()=>Run("600")};Check(b.Store.Flush(),"registro aberto");return b;}
  static void IdeaProof(){
   string dir=Path.Combine(NewFolder(),"hipoteses");var t=Idea0.AddDays(8);var dice=new Random(11);var world=new IdeaWorld{Now=()=>t,All=IPast(400,true,3)};var book=IBook(dir,()=>t);
   book.Step(new[]{world});var i=book.All.Single(x=>x.Change.Name=="volume"&&x.Change.Kind==IdeaKind.AtLeast);Check(i.Start==t&&i.Contracts==0&&!i.Done&&i.Seal==IdeaRules.Seal&&i.Alpha<=.025,"a hipotese comeca agora, sem o passado");
   int first=book.All.Length;t=t.AddHours(1);book.Step(new[]{world});Check(book.All.Length==first,"um exame a cada "+IdeaBook.LookHours+" horas");
   t=t.AddDays(3);book.Step(new[]{world});i=book.All.Single(x=>x.Id==i.Id);Check(i.Contracts>15&&i.Contracts<30&&!i.Full&&i.Seen.All(p=>world.All.Single(c=>c.Id==p.Case).At>i.Start),"so entram as que comecaram depois: "+i.Contracts);
   string half=IdeaText.One(i);Check(half.Contains("fica oculto")&&!half.Contains("p.p."),"o parcial fica oculto");
   while(t<i.Start.AddDays(12)){t=t.AddHours(6);book.Step(new[]{world});}i=book.All.Single(x=>x.Id==i.Id);Check(i.Done&&i.Contracts==IdeaRules.Sample&&i.Days>=IdeaRules.Days&&i.Answered==i.Contracts,"amostra de tamanho fixo: "+i.Contracts+" em "+i.Days+" dias");
   Check(IdeaText.Answer(i)==IdeaAnswer.Better||IdeaText.Answer(i)==IdeaAnswer.LessBad,"um filtro que funciona e confirmado em casos novos: "+i.Result.Text("texto"));Check(IdeaText.One(i).Contains("Nenhum resultado muda uma regra"),"e nada muda sozinho");
   // The names of the rules changed: what was open goes on with its own cohort and gets nothing from the other.
   book.Close();book=IBook(dir,()=>t);Check(book.All.Length>=first&&book.All.Single(x=>x.Id==i.Id).Result.Text("texto")==i.Result.Text("texto"),"reabrir guarda a resposta");
   world.Cohort="c2";int open=book.All.Count(x=>!x.Done);t=t.AddDays(1);book.Step(new[]{world});Check(book.All.Where(x=>x.Cohort=="c2").Count()==0&&book.Note(Chains.Bsc).Contains("0 de 45"),"coorte nova comeca do zero: "+book.Note(Chains.Bsc));book.Close();
   // The numbers of the attempts go on through the cohorts.
   var other=new IdeaWorld{Now=()=>t,Cohort="c2",All=Enumerable.Range(0,60).Select(k=>IWorld(1000+k,t.AddHours(-8*24+k*3),dice,true,"c2")).ToArray()};book=IBook(dir,()=>t);t=t.AddHours(7);int before=book.All.Max(x=>x.Attempt);book.Step(new[]{other});Check(book.All.Where(x=>x.Cohort=="c2").Min(x=>x.Attempt)==before+1,"a contagem das tentativas nao recomeca");book.Close();
   // Each network learns alone, and one that fails to answer stops only itself.
   string two=Path.Combine(NewFolder(),"hipoteses");t=Idea0.AddDays(8);book=IBook(two,()=>t);var sol=new IdeaWorld{Now=()=>t,C=Chains.Solana,All=IPast(60,true,5,Chains.Solana)};var eth=new IdeaWorld{Now=()=>t,C=Chains.Ethereum,Blind=true};
   book.Step(new IIdeaSource[]{eth,world,sol});Check(book.All.Length>0&&book.All.All(x=>x.Chain==Chains.Solana)&&book.All.Min(x=>x.Attempt)==1&&book.Note(Chains.Ethereum)==null,"cada rede tem as suas hipoteses");book.Close();
  }

  // Refusals: only a market reason, alone, of a contract that the audit approved.
  static void IdeaRefused(){
   var desk=BDesk();var s=BRules();Func<int,bool,string[],IdeaCase> no=(i,safe,why)=>{var c=ICase(i,Idea0.AddHours(3*i),Ramp(1,1.8,1.2,.9));c.Entered=false;c.Safe=safe;c.Reasons=why;c.Decided=Idea0.AddHours(3*i);c.Spent=null;c.Path=c.Path.Skip(1).ToList();return c;};
   var v=Ch(IdeaKind.Allow,0,"momentum fraco");Check(!Ch(IdeaKind.Allow,0,"Liquidez abaixo do mínimo").Asks(no(1,true,new[]{"Liquidez abaixo do mínimo"}))&&IdeaMaker.Of(Enumerable.Range(0,60).Select(i=>no(i,true,new[]{"Liquidez abaixo do mínimo"})),s,desk,null,3).Tried==0,"a liquidez minima protege, e nenhuma alta a afrouxa");Check(v.Asks(no(1,true,new[]{"momentum fraco"}))&&!v.Asks(no(1,false,new[]{"momentum fraco"}))&&!v.Asks(no(1,true,new[]{"momentum fraco","volume baixo"}))&&!v.Asks(no(1,true,new[]{"volume baixo"})),"so o motivo sozinho, com o contrato aprovado");
   var one=no(1,true,new[]{"momentum fraco"});var p=IdeaPair.Of(one,v,s,desk);Check(p.Base==0&&p.Floor>0,"o agente nao comprou, e isso vale zero");Check(IdeaRun.Of(one,v,s,desk).Exit>one.Decided.AddSeconds(30),"a compra usa uma cotacao posterior a recusa");
   // Refused now and bought later: the rules in use did not miss it.
   var later=IReal(ICase(1,one.Decided.AddMinutes(10),Ramp(1,.5)));later.Id="depois";var both=IdeaPair.Of(one,v,s,desk,later);Check(both.Base<0&&IdeaMaker.Later(one,new[]{one,later})==later,"a compra posterior e a resposta das regras em uso");later.Ended=false;later.Recorded=null;Check(IdeaPair.Of(one,v,s,desk,later).Pending,"enquanto ela esta aberta nao ha resposta");
   var approved=Enumerable.Range(0,60).Select(i=>no(i,true,new[]{"momentum fraco"})).ToArray();Check(IdeaMaker.Of(approved,s,desk,null,3).Hints.Single().Change.Kind==IdeaKind.Allow,"a recusa que perde oportunidades vira hipotese");
   Check(IdeaMaker.Of(Enumerable.Range(0,60).Select(i=>no(i,false,new[]{"momentum fraco"})),s,desk,null,3).Tried==0,"sem auditoria aprovada nao ha pergunta");Check(IdeaMaker.Of(Enumerable.Range(0,60).Select(i=>no(i,true,new[]{"momentum fraco","dono pode pausar"})),s,desk,null,3).Tried==0,"nem com um segundo motivo");
  }

  // Without any real difference, how often does luck approve? And a token whose quotes stop can't help who holds longer.
  static void IdeaChance(){
   var dice=new Random(2026);int good=0,bad=0;const int Runs=1500;for(int r=0;r<Runs;r++){
    var pairs=Enumerable.Range(0,IdeaRules.Sample).Select(i=>{double a=Tail(dice),b=Tail(dice);return new IdeaPair{Case=""+i,Contract=""+i,Group="g"+i,Day="d"+i%10,Base=a,Alt=b,Floor=b,BaseWorse=a-2,FloorWorse=b-2};}).ToArray();var v=IdeaJudge.Of(pairs,.025,false).Answer;if(v==IdeaAnswer.Better||v==IdeaAnswer.LessBad)good++;if(v==IdeaAnswer.Worse)bad++;}
   Console.WriteLine("       sem diferenca: aprovadas "+good+", reprovadas "+bad+" de "+Runs);Check(good<=Runs*.035&&bad<=Runs*.035,"o acaso aprova no maximo o que foi prometido: "+good+" de "+Runs);
   // How big must a difference be to be seen with one sample? Written in the report, so that "inconclusive" is not read as "equal".
   var seen=new List<string>();double strong=0;foreach(double gain in new[]{5.0,10,15,20}){int yes=0;for(int r=0;r<300;r++){var pairs=Enumerable.Range(0,IdeaRules.Sample).Select(i=>{double a=Tail(dice),b=dice.NextDouble()<.4?Tail(dice)+gain/.4:a;return new IdeaPair{Case=""+i,Contract=""+i,Group="g"+i,Day="d"+i%10,Base=a,Alt=b,Floor=b,BaseWorse=a-2,FloorWorse=b-2};}).ToArray();var v=IdeaJudge.Of(pairs,.025,false).Answer;if(v==IdeaAnswer.Better||v==IdeaAnswer.LessBad)yes++;}seen.Add(gain+" pontos: "+yes*100/300+"%");strong=yes/300.0;}
   Console.WriteLine("       vantagem media que muda 4 em 10 casos, e quantas vezes ela e reconhecida. "+string.Join("; ",seen));Check(strong>.9,"uma vantagem grande e reconhecida");
   foreach(double p in new[]{.0001,.01,.3,.5,.975,.9999})Check(Quantile.Normal(p)==ReadyMath.Normal(p)&&Quantile.T(p,9)==ReadyMath.T(p,9),"mesma conta da prontidao");var few=Enumerable.Range(0,9).Select(i=>Tuple.Create("g"+i,(double)i%4-1,1.0)).ToArray();Check(Quantile.Range(few,.01).SequenceEqual(ReadyMath.Range(few,.01)),"e o mesmo intervalo");
   double sum=0;for(int k=1;k<=1000;k++)sum+=IdeaRules.AlphaOf(k);Check(sum<IdeaRules.Alpha,"por mais hipoteses que existam, o erro somado fica abaixo de 5%");
   // Half of the tokens fall 25% and lose their quotes. Who holds longer has no answer in them, and the floor counts them as lost.
   var s=BRules();var desk=BDesk();var v2=Ch(IdeaKind.Stop,60);var cases=Enumerable.Range(0,80).Select(i=>IReal(ICase(i,Idea0.AddHours(3*i),i%2==0?new[]{1.0,.9,.72}:Ramp(1,.72,1.9,1.2,.3)))).ToArray();var t=IdeaTally.Of(cases.Select(c=>IdeaPair.Of(c,v2,s,desk)),.025);
   Check(t.Pairs==80&&t.Known>0&&t.Diff<t.Known-20,"o que sumiu das cotacoes pesa contra quem segura mais: "+t.Known+" e "+t.Diff);
   Func<Action<IdeaPair[]>,IdeaAnswer> judge=change=>{var x=Enumerable.Range(0,60).Select(i=>new IdeaPair{Case=""+i,Contract=""+i,Group="g"+i,Day="d"+i%10,Base=-5+i%3,Alt=5+i%4,Floor=5+i%4,BaseWorse=-7,FloorWorse=3,Drift=0}).ToArray();change(x);return IdeaJudge.Of(x,.025,false).Answer;};
   Check(judge(x=>{})==IdeaAnswer.Better,"vantagem clara");Check(judge(x=>{foreach(var p in x){p.Base-=20;p.Alt-=20;p.Floor-=20;}})==IdeaAnswer.LessBad,"perder menos nao e ganhar");Check(judge(x=>{foreach(var p in x)p.FloorWorse=-9;})==IdeaAnswer.Same,"some com custos piores");Check(judge(x=>{foreach(var p in x){double a=p.Base.Value;p.Base=p.Alt;p.Alt=p.Floor=a;}})==IdeaAnswer.Worse,"pior");
   Check(judge(x=>{foreach(var p in x.Take(20))p.Base=null;})==IdeaAnswer.Few,"um terco sem resposta nao conclui");Check(judge(x=>{foreach(var p in x)p.Drift=9;})==IdeaAnswer.Few,"Shadow que nao reproduz a operacao nao julga");Check(judge(x=>{foreach(var p in x)p.Day="d"+int.Parse(p.Case)%6;})==IdeaAnswer.Few,"seis dias nao bastam");
   Check(judge(x=>{foreach(var p in x)p.Group="g"+int.Parse(p.Case)%2;})!=IdeaAnswer.Better,"dois criadores nao sao 60 provas");Check(judge(x=>{foreach(var p in x.Skip(5)){p.Alt=p.Floor=p.Base;}})==IdeaAnswer.Same,"cinco mudancas nao bastam");Check(IdeaJudge.Of(new IdeaPair[0],.025,true).Answer==IdeaAnswer.Few,"sem casos");
  }
  static double Tail(Random d){double u=d.NextDouble();return u<.55?-20-5*d.NextDouble():u<.95?10+25*d.NextDouble():60+80*d.NextDouble();}

  // The window reads the hypotheses while the file is being written, and nobody waits for the other.
  static void IdeaTogether(){
   var t=Idea0.AddDays(8);var world=new IdeaWorld{Now=()=>t,All=IPast(400,true,3)};var book=IBook(Path.Combine(NewFolder(),"hipoteses"),()=>t);bool end=false;int looks=0;
   var readers=Enumerable.Range(0,2).Select(n=>System.Threading.Tasks.Task.Factory.StartNew(()=>{while(!System.Threading.Volatile.Read(ref end)){foreach(var i in book.All){int seen=i.Contracts;if(i.Answered>i.Contracts||i.Days>i.Contracts||i.Last<i.Start||seen>i.Contracts)throw new InvalidOperationException("leitura pela metade");}IdeaText.All(book,true,null);System.Threading.Interlocked.Increment(ref looks);}},System.Threading.Tasks.TaskCreationOptions.LongRunning)).ToArray();
   try{for(int k=0;k<48;k++){book.Step(new[]{world});t=t.AddHours(6);}}finally{System.Threading.Volatile.Write(ref end,true);}System.Threading.Tasks.Task.WaitAll(readers);Check(looks>10&&book.All.Any(i=>i.Done),"leituras durante a gravacao: "+looks);book.Close();
  }

  static void IdeaRecord(){
   string dir=Path.Combine(NewFolder(),"hipoteses");var t=Idea0.AddDays(8);var world=new IdeaWorld{Now=()=>t,All=IPast(60,true,3)};var book=IBook(dir,()=>t);book.Step(new[]{world});int n=book.All.Length;Check(n>0,"hipoteses escritas");
   Check(!typeof(IdeaBook).GetMethods().Concat(typeof(Idea).GetMethods()).Any(m=>Regex.IsMatch(m.Name,"Cancel|Delete|Remove|Extend|Stop|Abort|Apply|Adopt",RegexOptions.IgnoreCase)),"nao ha como apagar, estender, encerrar ou aplicar uma hipotese");
   var i=book.All[0];book.Store.Add(new HistoryEvent{Id="x1",Type=IdeaBook.Judged,At=History.Text(t),Data=new Dictionary<string,object>{{"hipotese",i.Id},{"resposta","Worse"},{"titulo","Pior"}}});book.Store.Add(new HistoryEvent{Id="x2",Type=IdeaBook.Judged,At=History.Text(t),Data=new Dictionary<string,object>{{"hipotese",i.Id},{"resposta","Better"}}});book.Store.Flush();Check(IdeaText.Answer(book.All[0])==IdeaAnswer.Worse,"a primeira resposta e a que vale");
   // The deadline without enough cases.
   t=t.AddDays(-1);long rows=book.Store.Rows;book.Step(new[]{world});Check(book.Store.Rows==rows,"com o relogio atrasado nada entra");t=t.AddDays(IdeaRules.Deadline+3);world.All=new IdeaCase[0];book.Step(new[]{world},false);Check(book.All.All(x=>x.Done)&&(n==1||IdeaText.Answer(book.All[1])==IdeaAnswer.Few),"o prazo encerra sem inventar resposta");book.Close();
   string file=Directory.GetFiles(dir,"eventos-*").First();File.WriteAllText(file,File.ReadAllText(file).Replace("\"tentativa\":1,","\"tentativa\":9,"));book=IBook(dir,()=>t);rows=book.Store.Rows;world.All=IPast(400,true,3);book.Step(new[]{world});Check(book.Damage.Length>0&&book.Store.Rows==rows&&IdeaText.All(book,true,null).Contains("danificado"),"linha alterada: nada novo e escrito, e a tela diz");book.Close();
  }

  // From the record of the operations, in the disk, to the question. The record is the real one of the three networks, with invented tokens.
  static void IdeaFacts(){
   string root=NewFolder();var stores=new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum}.Select(c=>new PostStore(c,Path.Combine(root,c))).ToArray();
   try{
    PostBook.Use(stores);foreach(var st in stores){
     string chain=st.Chain;var key=P2Quote(chain).Key;Func<int,AssetKey> token=i=>new AssetKey(key.Address.Substring(0,key.Address.Length-1)+(char)('3'+i),key.Pair,key.Dex,chain);var other=token(1);var g=NetCharge.Of(chain,null,null,Idea0)??new NetCharge();st.Work(Idea0);var pool=new OrderPool{DepthUsd=12000,RealUsd=9000,FeePct=.3,Labels=P2Quote(chain).Labels??new string[0]};
     var traits=new Dictionary<string,double?>{{TradeTraits.BuyTax,1},{TradeTraits.SellTax,1},{TradeTraits.Volume,900},{TradeTraits.Holders,null}};
     var e=new TradeEntry{Asset=key,Cohort="c1",Wallet="w",Strategy="Momentum",PositionId="p1",Symbol="T",Reason="r",Creator="k",DecidedAt=Idea0.AddSeconds(-20),At=Idea0,DecisionPrice=.98,Liquidity=20000,Price=1,Spent=5,Quantity=4.7,Costs=new OrderCosts{Network=g.SwapUsd+g.FailureUsd,PoolFee=0,Tax=0,Slippage=0,Impact=0,Deposit=g.DepositUsd},Pool=pool,MaxMinutes=60,Traits=traits};
     Check(TradeFeed.Flaw(e)==null,"fato valido: "+TradeFeed.Flaw(e));st.Take(e);Action<AssetKey,double,double?,string> mark=(a,sec,price,alert)=>{var m=new TradeMark{Asset=a,KnownAt=Idea0.AddSeconds(sec),Price=price,Liquidity=20000,Why=price.HasValue?null:"sem preço confiável",Alert=alert,Pool=pool};Check(TradeFeed.Flaw(m)==null,"cotacao valida");st.Take(m);};
     mark(key,30,.95,null);mark(key,60,null,null);mark(key,90,.6,null);st.Work(Idea0.AddSeconds(95));var src=new PostIdeas(chain,BRules(chain),BDesk(),()=>Idea0.AddMinutes(5));var c=src.Cases(Idea0.AddDays(-1)).Single();
     Check(c.Entered&&!c.Ended&&!c.Recorded.HasValue&&c.Contract==key.Address&&c.Cohort=="c1"&&c.Group=="criador k"&&c.MaxMinutes==60&&c.Trait(TradeTraits.Volume)==900&&!c.Trait(TradeTraits.Holders).HasValue,"posicao aberta");Check(IdeaPair.Of(c,Ch(IdeaKind.Stop,10),BRules(chain),BDesk()).Pending==false||!c.Ended,"sem resposta definitiva antes do fim");
     st.Take(new TradeSale{Chain=chain,Wallet="w",PositionId="p1",SaleId="s1",Reason="Stop loss",At=Idea0.AddSeconds(92),Liquidity=20000,Price=.6,Quantity=4.7,Received=2.6,Final=true});mark(key,150,.5,null);
     // Refused by one market rule, with the audit approved, and by others that no hypothesis may touch.
     Action<int,bool?,RefusalKind,string> refuse=(i,audited,kind,why)=>{var a=token(i);var r=new TradeRefusal{Asset=a,Cohort="c1",Wallet="w",Symbol="R",At=Idea0.AddSeconds(200+i),Price=1,Liquidity=20000,Pool=pool,Audited=audited,Traits=new Dictionary<string,double?>(traits)};r.Reasons.Add(new RefusalReason{Kind=kind,Text=why});Check(TradeFeed.Flaw(r)==null,"recusa valida: "+TradeFeed.Flaw(r));st.Take(r);};
     refuse(1,true,RefusalKind.Market,"Momentum abaixo de 30");refuse(2,null,RefusalKind.Market,"Momentum abaixo de 30");refuse(3,true,RefusalKind.Safety,"Dono pode pausar");refuse(4,true,RefusalKind.Portfolio,"Sem vaga");refuse(5,true,RefusalKind.Market,"Liquidez abaixo de 30000");mark(other,260,1.2,null);mark(other,320,1.3,"honeypot");st.Work(Idea0.AddSeconds(330));
     src=new PostIdeas(chain,BRules(chain),chain==Chains.Bsc?(IdeaDesk)new BnbDesk(new ReplaySettings()):new NetDesk(NetRules.For(chain),g),()=>Idea0.AddDays(2));var all=src.Cases(Idea0.AddDays(-1));c=all.Single(x=>x.Entered);Check(c.Ended&&INear(c.Recorded.Value,2.6-5)&&c.Path.Count==6&&c.Path[0].Known==c.Decided&&c.Path[0].Price==.98&&c.Path[1].Price==1&&!c.Path[3].Ok&&c.Path.All(p=>p.SellTax==1),chain+": o caminho gravado, com o buraco: "+c.Path.Count);
     var o=IdeaRun.Of(c,new IdeaChange(),src.Settings(),src.Desk());var early=src.Desk().Money(c,c.Path[2],4.7,1,true,true,false);Check(chain==Chains.Ethereum||early>4,"so na Ethereum o custo de rede de uma entrada de US$ 5 ja passa do stop: "+early);
     Check(o.State==IdeaState.Closed&&o.Why=="Stop loss"&&o.Exit==Idea0.AddSeconds(early<=4?30:90),chain+": refaz a saida do agente: "+o.State+" "+o.Why);Check(IdeaRun.Of(c,Ch(IdeaKind.Early),src.Settings(),src.Desk()).Known,"entrada na decisao");
     var no=all.Where(x=>!x.Entered).ToArray();Check(no.Length==5&&no.Count(x=>x.Safe)==1&&no.Single(x=>x.Safe).Contract==other.Address,"so uma recusa pode virar pergunta: "+string.Join(", ",no.Where(x=>x.Safe).Select(x=>x.Reasons[0])));var one=no.Single(x=>x.Safe);
     Check(one.Path.Count==2&&one.Path[1].Alert&&IdeaRun.Of(one,Ch(IdeaKind.Allow,0,one.Reasons[0]),src.Settings(),src.Desk()).Why.StartsWith("Alerta"),"compra na primeira cotacao depois da recusa, e o alerta tira");
     string dir=Path.Combine(NewFolder(),"hipoteses");var book=IBook(dir,()=>Idea0.AddDays(2));book.Step(new[]{src});Check(book.All.Length==0&&book.Note(chain).Contains("1 de 45"),"uma operacao nao escreve hipotese: "+book.Note(chain));book.Close();
    }
   }finally{PostBook.Use(null);foreach(var st in stores)st.Close();}
  }

  // The real cycle of each network buys and sells on random prices. Shadow, with the same rules, has to end in the same place, from the record alone.
  static void IdeaCycle(){
   int same=0;var why=new HashSet<string>();foreach(var chain in StudiesP2.Networks)for(int seed=1;seed<=12;seed++){int n=seed;string net=chain;Desk2((d,facts)=>{
    var w=new DeskWorld(net,Path.Combine(d,"ciclo"),facts);var store=new PostStore(net,Path.Combine(d,"registro"));PostBook.Use(new[]{store});try{
     var first=w.T;store.Work(w.T);w.Buy();Check(w.Desk.View().Held.Length==1,"comprou");var dice=new Random(n);double x=1;for(int i=0;i<900&&w.Desk.View().Held.Length>0;i++)w.At(x*=Math.Exp((dice.NextDouble()-.5+(n%3-1)*.05)*.08));Check(w.Desk.View().Held.Length==0,"vendeu");
     foreach(var f in facts)store.Take(f);store.Work(w.T);var now=w.Desk.InForce();var src=new PostIdeas(net,new IdeaSettings{Chain=net,Cohort=now.Cohort,Amount=now.Rules.Entry,TakeProfit=now.Rules.TakeProfit,Stop=now.Rules.Stop,Trail=now.Rules.Trail,Share=now.Rules.PartialPct/100,Minutes=now.Rules.MaxMinutes},new NetDesk(now.Rules,now.Charge),()=>first.AddDays(1));
     var c=src.Cases(first.AddDays(-1)).Single(z=>z.Entered);var o=IdeaRun.Of(c,new IdeaChange(),src.Settings(),src.Desk());Check(o.State==IdeaState.Closed&&Math.Abs(o.Percent-100*c.Recorded.Value/now.Rules.Entry)<.5,net+" "+n+": Shadow "+o.State+" "+o.Why+" "+o.Percent+", ciclo "+100*c.Recorded.Value/now.Rules.Entry+" "+facts.OfType<TradeSale>().Last().Reason);why.Add(o.Why.Split(' ')[0]);same++;
    }finally{PostBook.Use(null);store.Close();}});}
   Check(same==24&&why.Count>=2,"saidas de tipos diferentes: "+string.Join(", ",why));
  }

  static void IdeaApart(){
   string src=new[]{"src",Path.Combine("..","src")}.FirstOrDefault(Directory.Exists);if(src==null){Console.WriteLine("  sem a pasta src: conferido so no repositorio");return;}var name=new Regex(@"\bIdea(Book|Judge|Verdict|Rules|Run|Maker|Change|Kind|Desk|Case|Pair|Tally|Settings|Text)\b");int looked=0;
   foreach(var file in Directory.GetFiles(src,"*.cs")){string n=Path.GetFileName(file);if(Regex.IsMatch(n,"^29[0-9]-"))continue;looked++;Check(!name.IsMatch(File.ReadAllText(file)),"ninguem de fora le as hipoteses: "+n);}Check(looked>100,"arquivos conferidos: "+looked);
   var mine=string.Concat(Directory.GetFiles(src,"29*.cs").Select(File.ReadAllText));foreach(var verb in new[]{"autoPaper.Checked=","BuyCore(","SellCore(",".Value=","SetEngine(","TradeFeed.Publish","MarketFeed.Publish","SpareWeb","SpareChain","WebClient","HttpWebRequest","Privat"})Check(!Regex.Replace(mine,@"(\w+)\.Value==","").Contains(verb),"as hipoteses nao agem nem consultam: "+verb);
   Check(!Studies.Find(StudiesP2.Ideas).Default&&!Studies.Find(StudiesP2.Ideas).Asks,"vem desligado e nao consulta a rede");
  }

  static void IdeaScreen(){
   string dir=NewFolder();var t=Idea0.AddDays(8);var world=new IdeaWorld{Now=()=>t,All=IPast(400,true,3)};
   try{
    IdeaSources=f=>new[]{world};using(var f=Open(dir)){
     f.ideas.Clock=()=>t;string key=f.ReplayKey();f.IdeaTick(DateTime.UtcNow);Check(f.ideaTask==null&&f.ideas.All.Length==0,"desligado nao faz nada");Studies.Use(new Dictionary<string,bool>{{StudiesP2.Ideas,true}});var now=DateTime.UtcNow;f.IdeaTick(now);Check(f.ideaTask!=null&&f.ideaTask.Wait(60000),"passada em segundo plano");Application.DoEvents();
     f.RenderIdeas();Check(f.ideaGrid.RowCount==f.ideas.All.Length&&f.ideaGrid.RowCount>0&&Convert.ToString(f.ideaGrid.Rows[0].Cells[6].Value)=="no fim","a lista mostra as hipoteses, sem parcial");Check(f.ideaView.Text.Contains("BNB Chain: ")&&f.ideaNote.Text==IdeaVerdict.Constant,"resumo por rede");
     f.ideaPick=f.ideas.All[0].Id;f.RenderIdeas();Check(f.ideaView.Text.Contains("Por que foi escrita"),"detalhe");var live=IdeaLive(f).ToArray();Check(live[0].Chain==Chains.Bsc&&live[0].Settings().Cohort==f.ActiveCohort()&&live[0].Settings().Amount==(double)f.amount.Value&&live[0].Cases(Idea0).Length==0,"as regras em uso na BNB");Check(f.ReplayKey()==key,"a configuracao do agente nao mudou");
     string to=NewFolder();f.IdeaExport(to);Check(File.ReadAllText(Path.Combine(to,"hipoteses.txt")).Contains("Limites:"),"exporta o texto");var reports=new List<StudyReport>();f.IdeaReport(reports);Check(reports.Count==1,"relatorio");
     IdeaSources=x=>new IIdeaSource[]{new IdeaBroken()};f.IdeaTick(now.AddMinutes(2));try{f.ideaTask.Wait(20000);}catch(AggregateException){}f.IdeaTick(now.AddMinutes(3));f.RenderIdeas();f.ideaPick=null;f.RenderIdeas();Check(f.ideaView.Text.Contains("A última passada falhou"),"uma falha aparece e nao para o programa");f.closing=true;
    }
   }finally{IdeaSources=null;Studies.Use(null);P2Clean();}
  }
  sealed class IdeaBroken:IIdeaSource {public string Chain{get{return Chains.Bsc;}}public IdeaSettings Settings(){throw new InvalidOperationException("teste");}public IdeaDesk Desk(){return null;}public IdeaCase[] Cases(DateTime from){return new IdeaCase[0];}}
 }
}
