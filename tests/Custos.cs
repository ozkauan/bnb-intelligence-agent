// Round P1.1, front D: the costs of the experimental execution and the account of each closed operation. Every token, pool and price is fictitious.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace BNBIntelligence {
 public partial class MainForm {
  static partial void CostTests(Dictionary<string,Action> to,FakeNet net){
   to["p1.1 custos referencia"]=CostReference;to["p1.1 custos simulador"]=CostSettle;to["p1.1 custos duet 43"]=CostDuet;to["p1.1 custos conta"]=CostAccounts;to["p1.1 custos no programa"]=()=>CostLive(net);
  }
  // Points of the reconciliation that are not a matter of numbers alone.
  static void CostSettle(){
   var v2=ExecMarket.All[0];var curve=ExecMarket.All.Single(m=>m.Id=="bsc-curva");var calm=ExecScene.All[0];var three=ExecScene.All.Single(x=>x.Wallets==3);
   // A launch curve charges at least 0.001 BNB in each trade. In a small order this is the largest cost of all.
   var small=ExecTable.One(curve,calm,50000,5);Check(small.Parts[1].Usd<-.7&&small.Net/5<-.19,"taxa minima da curva em US$ 5: "+small.Net/5);Check(ExecTable.One(curve,calm,50000,100).Net/100>-.05,"acima de 0,1 BNB vale o 1%");
   Check(ExecRules.IsCurve(null,CA+":4meme")&&ExecRules.IsCurve("fourmeme",PoolA)&&!ExecRules.IsCurve("pancakeswap",PoolA)&&!ExecRules.IsCurve(null,null)&&new ExecRules{Chain=ChainCosts.Find("solana"),Curve=true}.CurveMinUsd==0,"o minimo e so da curva da BNB Chain");
   // The wallets of a queue: the first pays what it would pay alone, and the last one the most. The mean stays between them.
   double alone=ExecTable.One(v2,calm,50000,100).Net,first=ExecTable.One(v2,three,50000,100,0,0).Net,last=ExecTable.One(v2,three,50000,100).Net,mean=ExecTable.Mean(v2,three,50000,100);Check(Near(alone,first)&&last<mean&&mean<first,"fila: "+first+" "+mean+" "+last);
   // Without a rise there is no profit, not even when the impact of our purchase stays in the pool and somebody withdraws the liquidity.
   var gain=ExecTable.Rows().Where(x=>x.Scene.ExitPrice<=1&&x.Scene.ExitSlide<=1&&!(x.Result.Stays<0)).ToArray();Check(gain.Length==0,gain.Length+" linhas com lucro sem alta: "+string.Join(", ",gain.Take(3).Select(x=>x.Result.Id+" "+x.Size+" "+x.Result.Stays)));
   // The limit of the order counts the price that moved and our own other wallets.
   Check(ExecTable.One(v2,three,50000,5).OverBuy==0&&ExecTable.One(v2,three,50000,1000).OverBuy==1&&ExecTable.One(v2,three,50000,1000).OverSell==1&&ExecTable.One(v2,three,50000,1000,0,0).OverBuy==0,"outras carteiras passam do desvio");
   var b=EngineOrder.New(true,5,1,50000,0);var s=EngineOrder.New(false,b.Recorded,1,50000,0);var rules=ExecRules.For("bsc");Func<double?,double?,ExecResult> at=(x,y)=>ExecAccount.Compare(new[]{new ExecLeg{Order=b,FillPrice=x},new ExecLeg{Order=s,FillPrice=y}},rules);
   Check(at(null,null).OverBuy+at(null,null).OverSell==0&&at(1.005,.995).OverBuy+at(1.005,.995).OverSell==0,"dentro do desvio");Check(at(1.02,.97).OverBuy==1&&at(1.02,.97).OverSell==1&&at(.9,1.2).OverBuy+at(.9,1.2).OverSell==0,"so o preco contra a ordem reverte");
   // The liquidity of the source belongs to the price at which it was seen: with another price, it is the same product and not the same dollars.
   var big=EngineOrder.New(true,1000,1,20000,0);var sale=EngineOrder.New(false,big.Recorded,1,20000,0);var moved=ExecAccount.Compare(new[]{new ExecLeg{Order=big},new ExecLeg{Order=sale,FillPrice=.25}},rules);var read=ExecAccount.Compare(new[]{new ExecLeg{Order=big,Pool=ExecPool.Of(1,20000,.25,true)},new ExecLeg{Order=sale,Pool=ExecPool.Of(1,20000,.25,true),FillPrice=.25}},rules);Check(Near(moved.Net,read.Net),"liquidez da fonte e reservas lidas dao a mesma conta: "+moved.Net+" "+read.Net);
   // A sale that was reverted already paid the authorization of the token, once.
   var lost=ExecAccount.Compare(new[]{new ExecLeg{Order=b},new ExecLeg{Order=s,Failed=2,Never=true}},rules);Check(Near(lost.Net,-5-2*rules.GasUsd-rules.ApproveUsd),"venda que nunca entrou: "+lost.Net);
   var twice=ExecAccount.Compare(new[]{new ExecLeg{Order=b},new ExecLeg{Order=s,Failed=2}},rules);Check(Near(twice.Parts[6].Usd,-2*rules.GasUsd),"autorizacao cobrada uma vez so: "+twice.Parts[6].Usd);
   // Orders of the queue that ended without a trade.
   var book=new Book();foreach(var x in new[]{1.02,1.5,.9})book.Observations.Add(new Observation{Kind="Ordem perdida",Reason="Desvio acima da tolerancia",Price=1,DecisionPrice=x});book.Observations.Add(new Observation{Kind="Ordem perdida",Reason="Desvio acima da tolerancia",Price=1});book.Observations.Add(new Observation{Kind="Ordem perdida",Reason="Expirou: latencia 45s",Price=1,DecisionPrice=2});book.Observations.Add(new Observation{Kind="Observacao",Reason="Desvio acima da tolerancia",Price=1,DecisionPrice=2});
   var gone=ExecLost.Of(new[]{book});Check(gone.All==5&&gone.Rose==2&&gone.Fell==1&&Near(gone.GasUsd,2*rules.GasUsd),"tentativas perdidas: "+gone.All+" "+gone.Rose+" "+gone.Fell);
  }

  // One operation written exactly as the engine writes it: a purchase, half of it sold, and the rest.
  static Book CostBook(double tax=2,bool blocked=false,bool empty=false,double size=5){
   var b=new Book();var c=CostSheet.Buy(size,.06,.8,1,tax,40000);double q=PaperMath.Buy(size,.06,.8,1,tax,40000)/.02,got=0;b.History.Add(new Trade{Side=Ledger.Purchase,Address=CA,Pair=PoolA,PositionId="p",Time=DateTime.Now,Amount=size,Costs=c,FillPrice=.02,Strategy="Momentum"});
   var half=CostSheet.Sell(q*.5*.03,.06,.8,1,tax,40000,false);got+=PaperMath.Sell(q*.5*.03,.06,.8,1,tax,40000,false);b.History.Add(new Trade{Side=Ledger.Sale,Address=CA,Pair=PoolA,PositionId="p",Time=DateTime.Now,Amount=half.Net,Costs=half,FillPrice=.03});
   var end=CostSheet.Sell(empty?0:q*.5*.01,.06,.8,1,tax,empty?0:40000,blocked);got+=empty?0:PaperMath.Sell(q*.5*.01,.06,.8,1,tax,40000,blocked);b.History.Add(new Trade{Side=Ledger.Sale,Address=CA,Pair=PoolA,PositionId="p",Time=DateTime.Now,Amount=end.Net,Costs=end,FillPrice=.01,OutcomePnl=got-size});return b;
  }
  static CostCheck CostOne(Book b){return CostCheck.All(new Dictionary<string,Book>{{"c",b}}).Single();}
  static void CostAccounts(){
   foreach(double size in new[]{1.0,5,1000})foreach(double tax in new[]{0.0,2,99})foreach(int way in new[]{0,1,2}){var c=CostOne(CostBook(tax,way==1,way==2,size));Check(c.Ok,"operacao integra confere: "+size+" "+tax+" "+way+" "+c.Why);}
   var js=new System.Web.Script.Serialization.JavaScriptSerializer();Check(CostOne(js.Deserialize<Book>(js.Serialize(CostBook()))).Ok,"e tambem depois de gravada e lida");
   // Each kind of damage has its own reason. One cent is enough.
   var harm=new Dictionary<string,Action<Book>>{{"não somam",b=>b.History[1].Costs.Tax+=.01},{"valor da compra",b=>b.History[0].Amount+=.01},{"valor da venda parcial",b=>b.History[1].Amount+=.01},{"resultado gravado",b=>b.History[2].OutcomePnl+=.01},{"vendeu mais",b=>{b.History[0].FillPrice*=1.1;}},{"vendeu menos",b=>{b.History[0].FillPrice*=.9;}},{"custo inválido",b=>b.History[2].Costs.Gas=double.NaN}};
   foreach(var x in harm){var b=CostBook();x.Value(b);var c=CostOne(b);Check(c.Known&&!c.Ok&&c.Why.Contains(x.Key),"dano achado, "+x.Key+": "+c.Why);}
   // The same partial sale written twice after a restart: more tokens leave than entered.
   var twice=CostBook();twice.History.Insert(2,twice.History[1]);Check(!CostOne(twice).Ok&&CostOne(twice).Why.Contains("vendeu mais"),"venda repetida: "+CostOne(twice).Why);
   // Missing data is not a mismatch and not a match.
   foreach(var f in new Action<Book>[]{b=>b.History[1].Costs=null,b=>b.History.RemoveAt(0),b=>b.History[0].FillPrice=null}){var b=CostBook();f(b);var c=CostOne(b);Check(!c.Known&&!c.Ok&&c.Why.Length>5,"sem dados: "+c.Why);}
   var open=CostBook();open.History.RemoveAt(2);open.Positions.Add(new Position{PositionId="p",Address=CA});Check(CostCheck.All(new Dictionary<string,Book>{{"c",open}}).Count==0,"posicao aberta nao entra");
  }
  static void CostLive(FakeNet net){
   P11Clean();var told=new List<ReadyFact>();string dir=NewFolder();
   try{
    ReadyFeed.Listen("teste",x=>{if(x.Key==ReadyFeed.CostMatch)told.Add(x);});int calls=net.Count("");
    using(var f=Quiet(dir)){
     f.ChainStudiesTick(DateTime.UtcNow);Check(told.Count==0,"sem operacao encerrada nao ha evidencia");Thread.Sleep(20);string state=ExecSession(f);f.ChainStudiesTick(DateTime.UtcNow);f.ChainStudiesTick(DateTime.UtcNow);
     Check(told.Count==1&&told[0].Good==1&&told[0].Total==1&&told[0].Chain==Chains.Bsc,"uma operacao, um fato, bom: "+told.Count+" "+(told.Count>0?told[0].Why:""));Check(State(f)==state,"a carteira nao muda");
     Check(!f.ChainReports().Any(r=>r.Front=="P1.1-D"),"tudo confere e o estudo esta desligado: sem tela a mais");string text=f.CostText();Check(text.Contains("Encerradas: 1. Conferem: 1. Não conferem: 0."),"texto: "+text);string stage=NewFolder();f.ExportChainStudies(stage);var csv=File.ReadAllLines(Directory.GetFiles(stage,"custos_conciliados.csv",SearchOption.AllDirectories).Single());Check(csv.Length==2&&csv[1].Contains("confere"),"exportacao");Directory.Delete(stage,true);
     var b=f.books.Values.Last();b.History.AddRange(CostBook().History);b.History.Last().OutcomePnl+=1;f.ChainStudiesTick(DateTime.UtcNow);Check(told.Count==2&&told[1].Good==0&&told[1].Why.Contains("resultado gravado"),"a que nao confere vira fato ruim, com motivo");Check(f.ChainReports().Single(r=>r.Front=="P1.1-D").Text.Contains("Não confere: 1"),"e aparece sozinha nos relatorios");b.History.RemoveRange(b.History.Count-3,3);
     Check(net.Count("")==calls,"nenhuma consulta");f.closing=true;f.CloseChainStudies();
    }
    Thread.Sleep(20);using(var f=Quiet(dir)){f.ChainStudiesTick(DateTime.UtcNow);Check(told.Count==2,"depois de reabrir, a mesma operacao nao e contada de novo: "+told.Count);f.closing=true;}
   }finally{P11Clean();}
  }
 }
}
