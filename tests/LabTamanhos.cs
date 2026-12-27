// Testes do laboratorio de custos e tamanho de entrada. Enderecos e nomes ficticios; os numeros de mercado das duas operacoes vem do diagnostico da 521.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Sizes(FakeNet net){return new Dictionary<string,Action>{{"tamanho custos das duas operacoes",SizeAudit},{"tamanho simulacao",SizeRuns},{"tamanho limites da carteira",SizeWallets},{"tamanho ordem das entradas",SizeOrder},{"tamanho regras do agente",SizeRules_},{"tamanho cobertura",SizeCover},{"tamanho arquivos perdidos",SizeLost},{"tamanho igual ao motor",()=>SizeEngine(net)},{"tamanho tela",SizeScreen}};}

  // The two trades of the validated period of 521. The expected values are the ones written in custos.csv and position_events.csv at that time.
  static CostSheet Paid(double amount,double price,double liquidity,out double quantity){var c=CostSheet.Buy(amount,.06,.8,1,1,liquidity);quantity=c.Net/price;return c;}
  static CostSheet Sold(double quantity,double price,double liquidity){return CostSheet.Sell(quantity*price,.06,.8,1,1,liquidity,false);}
  static void SizeAudit(){
   Action<CostSheet,double[],string> same=(c,v,name)=>{var got=new[]{c.Gross,c.Gas,c.Fee,c.Tax,c.Slip,c.Impact,c.Net};for(int i=0;i<v.Length;i++)Check(Math.Abs(got[i]-v[i])<1e-9,name+", campo "+i+": "+got[i].ToString("R",CultureInfo.InvariantCulture));Check(Math.Abs(c.Gross-c.Total()-c.Net)<1e-12,name+": bruto menos custos e o liquido, sem contar nada duas vezes");};
   double q,z;var a=Paid(5,.001096,87456.24,out q);same(a,new[]{5,.06,.04,.04851,.049,.00052738094979529,4.8019626190502},"A, compra");
   var part=Sold(q*.5,.001836,114977.39);same(part,new[]{4.02208182873001,.06,.0321766546298401,.0398158244697193,.040218004514868,.000281377243207611,3.84958996787237},"A, parcial");
   var end=Sold(q*.5,.001289,95003.84);same(end,new[]{2.82378185034476,.06,.0225902548027581,.0279537785882636,.028236139988145,.000167851530258814,2.68483382543533},"A, final");
   var b=Paid(5,.0005004,60340.84,out z);same(b,new[]{5,.06,.04,.04851,.049,.000764332730528941,4.80172566726947},"B, compra");
   var stop=Sold(z,.0004334,56254.73);same(stop,new[]{4.15880876138007,.06,.0332704700910406,.0411661200665222,.0415819394611335,.000614815266720284,3.98217541649466},"B, venda");
   var all=new[]{a,part,end,b,stop};Check(Near(part.Net+end.Net-5,1.53442379330771)&&Near(stop.Net-5,-1.01782458350534)&&Math.Abs(part.Net+end.Net+stop.Net-10-.516599)<1e-6,"resultado das duas: +0,516599");
   Check(Near(all.Sum(c=>c.Gas),.3)&&Math.Abs(all.Sum(c=>c.Fee)-.1680)<5e-5&&Math.Abs(all.Sum(c=>c.Tax)-.2060)<5e-5&&Math.Abs(all.Sum(c=>c.Slip)-.2080)<5e-5&&Math.Abs(all.Sum(c=>c.Impact)-.0024)<5e-5&&Math.Abs(all.Sum(c=>c.Total())-.8844)<5e-5,"componentes do diagnostico");
   // The same formula as a constant product pool: half of the liquidity on each side, the order pays the price that it moves itself.
   double usd=87456.24/2,tokens=usd/.001096,pay=100;Check(Math.Abs(pay/.001096*(1-PaperMath.Impact(pay,87456.24))-tokens*pay/(usd+pay))<1e-6,"impacto igual ao do pool de produto constante");
   // Only the fee, the tax and the slippage follow the amount. The network fee does not, and the impact grows faster.
   var big=CostSheet.Buy(50,.06,.8,1,1,87456.24);Check(big.Gas==a.Gas&&big.Fee==a.Fee*10&&big.Tax>a.Tax*10&&big.Impact>a.Impact*90,"custos recalculados para o tamanho, nao multiplicados");
   double? five=CostSheet.BreakEven(5,a.Net,.06,.8,1,1,87456.24),fifty=CostSheet.BreakEven(50,big.Net,.06,.8,1,1,87456.24);Check(Math.Abs(five.Value-8.41)<.005&&Math.Abs(fifty.Value-6.30)<.005,"alta para empatar com 1% de imposto: "+five+" e "+fifty);
  }

  static LabSizes SizesOf(IEnumerable<LabCase> cases,ReplaySettings s=null){return LabSizes.Of(cases,s??new ReplaySettings(),"Moderado",null);}
  static LabCase Ended(params double[] prices){return CaseOf(Track(prices),true);}
  static void SizeRuns(){
   var s=new ReplaySettings();var up=Ended(1.1,1.6,1.8,1.3,1.0);var r=SizesOf(new[]{up});Check(r.Rows.Select(x=>x.Amount).SequenceEqual(LabSizes.Amounts)&&r.Trades==1&&r.Issue.StartsWith("Amostra insuficiente",StringComparison.Ordinal),"cinco tamanhos, com a amostra avisada: "+r.Issue);
   foreach(var x in r.Rows){
    // The result is the one of the strategy itself with that amount, and the parts of the cost explain all of it.
    var own=s.Copy();own.Amount=x.Amount;var o=LabRun.Of(up,Same524,own,null);Check(o.State==LabState.Closed&&x.Net==o.Net&&x.Partials==1,"mesmo motor do laboratorio, US$ "+x.Amount);Check(Math.Abs(x.Gross-x.Cost-x.Net)<1e-9&&Near(x.Gas,.18),"bruto menos custos e o liquido; tres ordens pagam gas tres vezes, US$ "+x.Amount);
    own.Gas*=2;Check(x.GasAgain==LabRun.Of(up,Same524,own,null).Net&&x.GasTwice<x.Net&&x.SlipTwice<x.Net&&x.BothTwice<Math.Min(x.GasTwice,x.SlipTwice),"custos em dobro pioram, US$ "+x.Amount);}
   for(int i=1;i<r.Rows.Count;i++)Check(r.Rows[i].BreakEven<r.Rows[i-1].BreakEven&&r.Rows[i].Impact/r.Rows[i].Amount>r.Rows[i-1].Impact/r.Rows[i-1].Amount,"entrada maior empata antes e move mais o preco");
   // A thin pool: the impact passes the gain of the diluted network fee, and a larger entry is worse.
   var thin=Track(1.1,1.6,1.8,1.3,1.0);foreach(var f in thin)f.Rows[0].Liquidity=1500;var t=SizesOf(new[]{CaseOf(thin,true)});Check(t.Rows.Last().BreakEven>t.Rows[1].BreakEven,"pool raso: US$ 50 precisa de alta maior que US$ 10");
   // The network fee weighs less on a larger entry, so the net stop needs a deeper fall and the exit itself changes.
   var edge=SizesOf(new[]{Ended(1,.845,.845,.845,.7)});Check(edge.Moved&&edge.Trades==1,"o tamanho muda o momento da saida, e isso e avisado");
   // Unknown is never counted, in any size.
   var tax=Track(1.1,1.6,1.8,1.3,1.0);foreach(var f in tax)f.Rows[0].BuyTax=null;var gap=SizesOf(new[]{up,CaseOf(tax,true),CaseOf(Track(1.1),false),CaseOf(Track(1.1),true)});Check(gap.Trades==1&&gap.Unknown==3&&gap.Rows[0].Net==r.Rows[0].Net,"imposto ausente, captura curta e lacuna ficam fora: "+gap.Trades+" e "+gap.Unknown);
   // Doubling a cost with the same orders is always worse. In a new simulation the stop comes sooner, and here that avoids a deeper fall: both are shown.
   var dive=SizesOf(new[]{Ended(1,.862,.862,.6)});var first=dive.Rows[0];Check(first.SlipTwice<first.Net&&first.SlipAgain>first.Net,"custo maior com as mesmas ordens piora; refazendo a simulacao pode sair antes: "+first.Net+" "+first.SlipTwice+" "+first.SlipAgain);
   var trip=LabRun.Of(up,Same524,s,null,true);Check(trip.Fills.Count==3&&Near(trip.Fills.Skip(1).Sum(x=>x.Share),1)&&Near(LabFill.Net(trip.Fills,s),trip.Net),"as ordens guardadas refazem o mesmo resultado");
   var none=SizesOf(new LabCase[0]);Check(none.Issue=="Sem dados"&&none.Rows.All(x=>!x.Mean(x.Net).HasValue&&!x.BreakEven.HasValue&&x.Now.Taken==0),"sem operacoes nao ha media");
   Check(SizesOf(new[]{up},new ReplaySettings{Amount=7}).Rows.Select(x=>x.Amount).SequenceEqual(new[]{5.0,7,10,15,25,50})&&s.Amount==5,"valor em uso entra na lista e nao e alterado");
   // The costs asked for do not change the result of the simulation.
   var plain=LabRun.Of(up,Same524,s,null);var full=LabRun.Of(up,Same524,s,null,true);Check(plain.In==null&&full.In!=null&&plain.Net==full.Net&&plain.Exit==full.Exit,"registrar custos nao muda a simulacao");
  }

  static void SizeWallets(){
   var s=new ReplaySettings{MaxPositions=3};Func<double,double,double,SizedTrade> t=(from,to,net)=>new SizedTrade{Entry=Lab0.AddMinutes(from),Exit=Lab0.AddMinutes(to),Net=net};
   var three=new[]{t(0,60,1),t(1,60,1),t(2,60,1),t(3,60,1)};var w=SizedWallet.Of(three,5,s,100,1);Check(w.Taken==3&&w.Refused==1&&w.Exposure==15&&w.Limit=="exposição"&&Near(w.Net,3),"US$ 5: tres juntas no limite de US$ 15");
   Check(SizedWallet.Of(three,10,s,100,1).Taken==1&&SizedWallet.Of(three,15,s,100,1).Taken==1,"US$ 10 e US$ 15: uma por vez");foreach(double big in new[]{25.0,50})Check(SizedWallet.Of(three,big,s,100,1).Taken==0&&SizedWallet.Of(three,big,s,100,1).Limit=="exposição","US$ "+big+" nao cabe no limite atual");
   var scaled=SizedWallet.Of(three,50,s,100,10);Check(scaled.Taken==2&&scaled.Limit=="saldo","com limites proporcionais, o saldo de US$ 100 so paga duas de US$ 50: "+scaled.Taken);
   Check(SizedWallet.Of(new[]{t(0,1,1),t(2,3,1),t(4,5,1)},15,s,100,1).Taken==3,"uma depois da outra cabem todas");
   var falls=new[]{t(0,1,4),t(2,3,-2),t(4,5,-1),t(6,7,-1),t(8,9,5)};var d=SizedWallet.Of(falls,5,s,100,1);Check(d.Taken==4&&d.Limit==SizeWallet.Daily&&Near(d.Drawdown,4)&&Near(d.DrawdownPct,400.0/104),"queda desde o ponto mais alto e parada depois de tres perdas: "+d.Drawdown);
   Check(SizedWallet.Of(falls.Concat(new[]{t(1500,1501,5)}),5,s,100,1).Taken==5,"o dia seguinte libera de novo");Check(SizedWallet.Of(new[]{t(0,1,-10),t(2,3,1)},15,s,100,1).Limit==SizeWallet.Daily,"perda diaria");Check(SizedWallet.Of(new[]{t(0,1,-15),t(1500,1501,1)},15,s,100,1).Limit=="drawdown máximo","drawdown maximo para de vez");
   Check(SizedWallet.Start(PortfolioRules.Shared)==300&&SizedWallet.Start("Moderado")==100,"saldo inicial igual ao do Replay");
  }

  // Two tokens at the same instant and money for only one. The future of both is exchanged: the choice must not notice.
  static MarketFrame[] Pair_(Func<int,double?> a,Func<int,double?> b,int n,double scoreA=80,double scoreB=70,bool swap=false){
   var list=new List<MarketFrame>();for(int i=0;i<n;i++){var at=Lab0.AddSeconds(10*i);var rows=new List<MarketSample>();foreach(var x in new[]{new{Id=31,P=a(i),S=scoreA},new{Id=32,P=b(i),S=scoreB}})if(x.P.HasValue){var q=Shot(Hash(x.Id),at,x.P.Value,i);q.Opportunity=x.S;rows.Add(q);}if(swap)rows.Reverse();list.Add(Cycle(at,false,rows.ToArray()));}
   list.Add(Cycle(Lab0.AddHours(5),false,new MarketSample[0]));return list.ToArray();
  }
  static LabReport Wallets(MarketFrame[] frames,ReplaySettings s){return LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="k",Frames=frames,Settings=s,Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0]});}
  static void SizeOrder(){
   var s=new ReplaySettings{Exposure=5,MaxPositions=3};Func<int,double,double,double,SizedTrade> t=(id,to,net,score)=>new SizedTrade{Address=Hash(id),Entry=Lab0,Signal=Lab0,Exit=Lab0.AddMinutes(to),Net=net,Score=score};
   foreach(bool flip in new[]{false,true}){var both=new[]{t(1,flip?60:5,flip?-1:3,70),t(2,flip?5:60,flip?3:-1,80)};foreach(var list in new[]{both,both.Reverse().ToArray()}){var w=SizedWallet.Of(list,5,s,100,1);Check(w.Taken==1&&w.Refused==1&&w.Bought.Single()==Hash(2),"vale a maior nota, com qualquer futuro e em qualquer ordem de chegada");}}
   // Equal scores: the order of the capture, as in the agent.
   var first=t(5,60,-1,80);var second=t(4,5,3,80);second.Row=1;Check(SizedWallet.Of(new[]{second,first},5,s,100,1).Bought.Single()==Hash(5),"empate de nota: ordem da captura, nao a saida");
   // The whole laboratory, with the same check against the replay.
   Func<int,double> win=i=>i<3?1:i<8?1.2:2.5,lose=i=>i<3?1:i<60?.95:.5;string chosen=null;var r0=new List<string>();
   foreach(bool flip in new[]{false,true})foreach(bool swap in new[]{false,true}){
    var frames=Pair_(i=>i>70?(double?)null:flip?lose(i):win(i),i=>i>70?(double?)null:flip?win(i):lose(i),71,60,75,swap);var r=Wallets(frames,new ReplaySettings{Exposure=5,MaxPositions=3,Dynamic=false});var row=r.Sizes.Rows[0];
    Check(row.Trades==2&&row.Now.Taken==1&&row.Now.Bought[0]==Hash(32),"a escolhida continua a de nota maior: "+string.Join(",",row.Now.Bought));Check(row.Agent.Trace.Trades[0].Address==Hash(32),"o Replay escolhe a mesma primeiro");r0.Add(row.Now.Bought[0]);}
   chosen=r0[0];Check(r0.Count==4&&r0.All(x=>x==chosen),"futuros e linhas trocados, escolha identica");
   var rnd=new Random(16);for(int n=0;n<200;n++){var x=Enumerable.Range(0,12).Select(i=>{var y=t(i+1,1+rnd.Next(90),0,rnd.Next(3)*10);y.Entry=Lab0.AddMinutes(rnd.Next(3));y.Signal=y.Entry;y.Row=rnd.Next(3);return y;}).ToArray();
    var one=SizedWallet.Order(x).Select(y=>y.Address).ToArray();var other=x.Select(y=>{y.Exit=Lab0.AddMinutes(1+rnd.Next(90));y.Net=rnd.NextDouble()-.5;return y;}).OrderBy(y=>rnd.Next()).ToArray();Check(one.SequenceEqual(SizedWallet.Order(other).Select(y=>y.Address)),"ordem nao depende de saida nem de resultado, caso "+n);}
  }

  // Each situation where the simple estimate and the wallet of the agent differ. The agent's side is the replay itself.
  static void SizeRules_(){
   Func<Func<int,double?>,ReplaySettings,SizeRow> play=(a,s)=>Wallets(Pair_(a,i=>i<40?(double?)null:i<150?1:i<160?.5:(double?)null,160),s).Sizes.Rows[0];Func<SizeRow,string,bool> barred=(x,why)=>x.Agent.Barred.Any(b=>b.Key==why);
   var free=play(i=>i<3?1:i<10?1.5:i<100?1.45:1,new ReplaySettings{MaxPositions=3,Exposure=9});Check(free.Agent.Bought==2&&free.Agent.Trace.Together==2&&free.Now.Taken==1&&free.Now.Limit==SizeWallet.Limit,"a venda parcial libera exposicao no agente, e nao na estimativa: "+free.Agent.Bought+" e "+free.Now.Taken);
   var hurt=play(i=>i<3?1:i<100?.9:.5,new ReplaySettings{MaxPositions=3,DailyLoss=.7});Check(hurt.Agent.Trace.Trades.All(t=>t.Address!=Hash(32)||t.Entry>Lab0.AddSeconds(1000))&&hurt.Agent.Trace.Refused.ContainsKey("Limite diario ou sequencia de perdas")&&hurt.Now.Taken==2,"perda aberta conta no limite diario do agente");
   var rich=play(i=>i<3?1:i<100?1.9:.5,new ReplaySettings{MaxPositions=3,Exposure=12,Dynamic=false,TakeProfit=500});Check(rich.Agent.Trace.Refused.ContainsKey("Limite de exposicao")&&rich.Agent.Trace.Exposure>8&&rich.Now.Taken==2&&rich.Now.Exposure==10,"exposicao pelo maior valor entre custo e marcacao: "+rich.Agent.Trace.Exposure);
   var blind=play(i=>i<3?1:i<35?1.05:i<100?(double?)null:.5,new ReplaySettings{MaxPositions=3});Check(blind.Agent.Trace.Refused.ContainsKey("Posicao sem cotacao recente")&&blind.Agent.Trace.Unvalued>50&&blind.Agent.Issue!=null,"posicao sem cotacao bloqueia compras e tira a conclusao: "+blind.Agent.Issue);
   var dip=play(i=>i<3?1:i<20?.88:1.5,new ReplaySettings{MaxPositions=1,Dynamic=false});var top=dip.Agent;Check(top.Trace.Drawdown>.7&&top.Result.Drawdown>.7,"drawdown com a posicao aberta aparece: "+top.Trace.Drawdown);
   var fall=play(i=>i<3?1:i<100?.9:.5,new ReplaySettings{MaxPositions=3,MaxDrawdown=.7});Check(fall.Agent.Trace.Refused.ContainsKey("Drawdown maximo")&&fall.Now.Taken==2,"drawdown aberto barra compras no agente");
   // Quarantine: the first minutes block everything, and after 30 minutes the position is worth nothing in the limits.
   var frames=Pair_(i=>1,i=>i<40?(double?)null:1,300);foreach(var f in frames.Skip(20))foreach(var q in f.Rows.Where(q=>q.Address==Hash(31))){q.Suspect=true;q.Liquidity=0;q.Eligible.Clear();}var held=Wallets(frames,new ReplaySettings{MaxPositions=3}).Sizes.Rows[0].Agent;
   Check(held.Bought==2&&(held.Trace.Trades[1].Entry-Lab0).TotalMinutes>33&&held.Trace.Isolated>0&&held.Barred.Length==0&&held.Trace.Refused.ContainsKey("Posicao sem cotacao recente")&&held.Issue=="Termina com posição aberta","quarentena: bloqueia ate isolar, depois conta como zero: "+held.Issue);
   // Losses in a row stop the day, and the next local day starts again.
   Func<int,double,ReplaySettings,SizeWallet> chain=(n,gap,s)=>{var list=new List<MarketFrame>();for(int k=0;k<n;k++)for(int i=0;i<6;i++){var at=Lab0.AddHours(k*gap).AddSeconds(10*i);list.Add(Cycle(at,false,Shot(Hash(50+k),at,i<3?1:.5,i)));}return SizeWallet.Of(list.ToArray(),"Moderado",s,s.Amount,1);};
   var row=chain(6,.1,new ReplaySettings{DailyLoss=100,MaxDrawdown=99});Check(row.Bought==3&&row.Barred[0].Key==SizeWallet.Daily&&row.Barred[0].Value==3,"tres perdas seguidas param o dia");Check(chain(6,24,new ReplaySettings{DailyLoss=100,MaxDrawdown=99}).Bought==6,"cada dia recomeca");Check(chain(6,24,new ReplaySettings{MaxDrawdown=5}).Bought==2,"o drawdown nao recomeca");
   // The recorded result does not change because someone listens, and the cost rule is asked again only for another size.
   var plain=ReplayEngine.Run(frames,"Moderado","x",new ReplaySettings{MaxPositions=3});Check(plain.Filled==held.Result.Filled&&plain.Pnl==held.Result.Pnl&&plain.Equity==held.Result.Equity&&plain.Lost==held.Result.Lost,"ouvir o Replay nao muda o Replay");
   var dear=Track(1,1);foreach(var f in dear)f.Rows[0].BuyTax=f.Rows[0].SellTax=7;Check(SizeWallet.Of(dear.ToArray(),"Moderado",new ReplaySettings(),1,1).Bought==0&&SizeWallet.Of(dear.ToArray(),"Moderado",new ReplaySettings(),5,1).Bought==1,"custo de ida e volta acima do stop: a entrada menor nao passa");
  }

  // 100 closed operations, one every 20 minutes. The captures of some of them do not exist.
  static LabReport Hundred(Func<int,bool> seen,string archive=null,bool damaged=false){
   var frames=new List<MarketFrame>();var trades=new List<LedgerPosition>();var prices=new[]{1.0,1,1,.95,.7,.5};
   for(int k=0;k<100;k++){string ca=Hash(1000+k);var start=Lab0.AddMinutes(20*k);for(int i=0;i<prices.Length;i++){var at=start.AddSeconds(10*i);frames.Add(seen(k)?Cycle(at,false,Shot(ca,at,prices[i],i)):Cycle(at,false));}
    trades.Add(new LedgerPosition{Address=ca,Symbol="T",Pair=Shot(ca,start,1,0).Pair,Engine=ObservationResearch.CurrentEngine,Opened=start.AddSeconds(20),Closed=start.AddSeconds(50),Registered=-2});}
   frames.Add(Cycle(Lab0.AddHours(40),false));trades.Add(new LedgerPosition{Address=Hash(9),Pair="0x1",Engine="V6",Opened=Lab0,Closed=Lab0,Registered=1});
   return LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromTrades,Key="k",Frames=frames.ToArray(),Settings=new ReplaySettings(),Trades=trades.ToArray(),Rejected=new ShadowStudy[0],Archive=archive,FramesLost=damaged});
  }
  static void SizeCover(){
   var r=Hundred(k=>k%20>=7);var z=r.Sizes;Check(z.Total==100&&z.NoQuote==35&&z.Trades==65&&z.Unknown==0&&z.NoEntry==0&&Near(z.Coverage,65)&&r.OtherEngine==1,"100 oportunidades, 35 sem cotacao, 65 comparaveis: "+z.Total+" "+z.NoQuote+" "+z.Trades);
   Check(z.Issue=="Cobertura insuficiente: 65% de 80%"&&z.Reasons.Single().Value==35,"a falta de cobertura e avisada: "+z.Issue);Check(r.Develop[0].Unknown+r.Validate[0].Unknown>=35&&LabReport.Enough(r.Develop[0],10).StartsWith("Amostra incompleta",StringComparison.Ordinal),"a aba de estrategias tambem conta as sem cotacao: "+LabReport.Enough(r.Develop[0],10));
   var full=Hundred(k=>true).Sizes;Check(full.Issue==null&&full.Trades==100&&Near(full.Coverage,100),"cobertura completa: "+full.Issue);var edge=Hundred(k=>k%5>0).Sizes;Check(edge.Trades==80&&edge.Issue==null&&Hundred(k=>k%5>0&&k!=1).Sizes.Issue!=null,"o limite e 20%, inclusive");
   Check(z.Total==z.Trades+z.NoEntry+z.NoQuote+z.Unknown&&r.Sizes.Rows.All(x=>x.Agent==null),"a conta fecha, e operacoes encerradas nao repetem a carteira do agente");
   var few=Hundred(k=>k<50).Sizes;Check(few.Issues.Length==2,"poucas e com pouca cobertura: os dois avisos: "+few.Issue);
   // An approval that never had a usable quote is still an opportunity.
   var frames=Market524(30,(c,d)=>new[]{.88,.7,.5}).ToList();var old=Shot(Hash(777),frames[0].Time.AddMinutes(-3),1,0);frames[0].Rows.Add(old);var o=Play524(frames.ToArray()).Sizes;Check(o.Total==31&&o.NoQuote==1&&o.Reasons.Keys.Any(x=>x.Contains("cotação velha")),"aprovada so com cotacao velha entra no total: "+LabSizes.List(o.Reasons));
  }
  // A lost or damaged file takes away operations without leaving a trace in the rest. The sample may not look complete.
  static void SizeLost(){
   string dir=Path.Combine(NewFolder(),"lab");var frames=Market524(120,(c,d)=>new[]{.88,.7,.5});int half=frames.Length/2;LabArchive.Save(dir,frames.Take(half).ToArray(),new ShadowStudy[0],DateTime.MinValue);LabArchive.Save(dir,frames,new ShadowStudy[0],LabArchive.Last(dir));
   Func<LabSizes> run=()=>LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="k",Frames=new MarketFrame[0],Settings=Cheap524(),Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0],Archive=dir}).Sizes;
   var whole=run();Check(whole.Issue==null&&whole.Total==120,"arquivos inteiros: "+whole.Issue);var files=Directory.GetFiles(dir,"*.gz").OrderBy(f=>f).ToArray();var bytes=File.ReadAllBytes(files[0]);
   File.WriteAllBytes(files[0],bytes.Take(bytes.Length/2).ToArray());var cut=run();Check(cut.BadFiles==1&&cut.Issue.Contains("Capturas perdidas: 1 arquivo")&&cut.NoQuote+cut.Unknown<=cut.Total*.2,"arquivo cortado: sem o aviso a cobertura pareceria boa: "+cut.Issue);
   File.Delete(files[0]);var gone=run();Check(gone.Absent==1&&gone.BadFiles==0&&gone.Issue.Contains("Capturas perdidas"),"arquivo apagado: "+gone.Issue);File.WriteAllBytes(files[0],bytes);Check(run().Issue==null,"arquivo de volta");
   LabArchive.Trim(dir,frames.Last().Time,new FileInfo(files[1]).Length+1);Check(!File.Exists(files[0])&&LabArchive.Absent(dir,"k")==0,"o que a propria limpeza apaga nao e perda");File.Delete(files[1]);Check(LabArchive.Absent(dir,"k")==1&&LabArchive.Absent(dir,"outra")==0,"so os parametros em uso");
   LabArchive.Trim(dir,frames.Last().Time.AddDays(LabArchive.Days+1));Check(LabArchive.Absent(dir,"k")==0,"depois do prazo deixa de contar");Check(Hundred(k=>true,null,true).Sizes.Issue.Contains("danificadas"),"replay danificado");
   var holes=Play524(Market524(30,(c,d)=>new[]{.88,.7,.5}).Where(f=>f.Time<Lab0.AddHours(5)||f.Time>Lab0.AddHours(8)).ToArray()).Sizes;Check(holes.Holes>0&&holes.HoleTime.TotalHours>=2.9,"horas sem captura aparecem: "+holes.HoleTime);
   string data=NewFolder();using(var f=Open(data)){FillLab(f);Check(!f.FramesDamaged(),"sem dano");File.WriteAllText(f.FramesPath()+".corrompido","x");Check(f.FramesDamaged()&&f.LabInput().FramesLost,"original danificado guardado durante as capturas em uso");File.SetLastWriteTimeUtc(f.FramesPath()+".corrompido",f.frames[0].Time.AddDays(-1));Check(!f.FramesDamaged(),"dano antigo, de capturas que ja sairam");f.closing=true;}
  }

  // The real engine, step by step, against the replay and the laboratory. A local server answers with fictitious prices; every step is worth 10 seconds.
  static readonly System.Reflection.BindingFlags Inside=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
  static string Rule(string s){return s==null?null:s.StartsWith("Risco desconhecido",StringComparison.Ordinal)||s=="Posicao sem cotacao recente"?SizeWallet.Quote:s.StartsWith("Limite di",StringComparison.Ordinal)?SizeWallet.Daily:s.StartsWith("Limite de expos",StringComparison.Ordinal)?SizeWallet.Limit:s.StartsWith("Drawdown",StringComparison.Ordinal)?SizeWallet.Fall:s;}
  void Older(double seconds){
   foreach(var w in watches.Values.Concat(queues.Values)){w.Time=w.Time.AddSeconds(-seconds);w.QuoteSeen=w.QuoteSeen.AddSeconds(-seconds);}foreach(var t in tokens.Values.Concat(trackedQuotes.Values).Distinct())if(t.Seen>DateTime.MinValue.AddDays(1))t.Seen=t.Seen.AddSeconds(-seconds);
   foreach(var k in absentPools.Keys.ToArray())absentPools[k]=absentPools[k].AddSeconds(-seconds);foreach(var e in emptyPools.Values)e.First=e.First.AddSeconds(-seconds);foreach(var p in PoolPositions()){p.Created=p.Created.AddSeconds(-seconds);if(p.Suspicion!=null){p.Suspicion.Since=p.Suspicion.Since.AddSeconds(-seconds);p.Suspicion.LastReading=p.Suspicion.LastReading.AddSeconds(-seconds);if(p.Suspicion.Quarantined.HasValue)p.Suspicion.Quarantined=p.Suspicion.Quarantined.Value.AddSeconds(-seconds);}}
   foreach(var b in books.Values)if(b.Equity.Count>0)b.Equity.Last().Time=b.Equity.Last().Time.AddSeconds(-seconds);
  }
  static void Ready(MainForm f,FakePool p,int score){
   Token t;if(!f.tokens.TryGetValue(p.CA,out t)){t=Quote(p.Pair,p.Price);t.Address=p.CA;f.tokens[p.CA]=t;}Safe(t);var now=DateTime.UtcNow;t.VolumeRatio=2;t.Uniformity=.5;t.Structure="Alta HH/HL";t.CandleCount=20;t.ChartPair=p.Pair;t.ChartSeen=t.ChainSeen=now;t.RecentRecipients=20+score;t.TransferEvents=30;t.CreatorRecipients=0;t.CreatorOverlap=0;t.PeakBlockRecipients=2;t.PeakBlockShare=10;t.MultiRecipientTx=0;t.RepeatedRecipientShare=0;
   t.ConfirmedPrice=new PriceProof{Address=p.CA,Pair=p.Pair,Dex=Dex,State="Preco corroborado (bruto)",Seen=now,PrimarySeen=t.Seen,Primary=p.Price,Secondary=p.Price,PrimaryLiq=50000,SecondaryLiq=50000};
  }
  static void SizeEngine(FakeNet net){
   int bought=0,sold=0,parts=0,alike=0,lone=0;var rules=new SortedDictionary<string,int>(StringComparer.Ordinal);
   for(int seed=0;seed<8;seed++){
    var r=new Random(1600+seed);double size=new[]{5.0,10,15,25,5,5,10,5}[seed];net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();var pools=Enumerable.Range(0,9).Select(i=>new FakePool{CA="0x"+new string("456789abc"[i],40),Pair="0x"+new string("456789abc"[i],39)+"e"}).ToArray();net.Pools.AddRange(pools);string data=NewFolder();var frames=new List<MarketFrame>();
    using(var f=Open(data)){
     f.amount.Value=(decimal)size;f.exposure.Value=seed==6?30:15;f.dailyLoss.Value=seed==4?1.2m:seed==6?50:10;f.ddLimit.Value=seed==5?1:15;f.lossStreak.Value=seed==7?1:3;f.exitSwitch.Checked=true;f.autoPaper.Checked=true;var s=f.ReplayConfig(W);
     var engine=(ReplayEngine)typeof(ReplayEngine).GetConstructors(Inside)[0].Invoke(new object[]{W,"motor",s});var step=typeof(ReplayEngine).GetMethod("Step",Inside);var risk=typeof(ReplayEngine).GetMethod("Risk",Inside);var cash=typeof(ReplayEngine).GetField("cash",Inside);var open=(List<Position>)typeof(ReplayEngine).GetField("positions",Inside).GetValue(engine);
     var hidden=new Dictionary<FakePool,int>();double drift=seed%2==0?.01:-.01;
     for(int k=0;k<70;k++){
      f.Older(10);var at=Lab0.AddSeconds(10*k);
      lock(net.Pools)foreach(var p in pools){bool mine=f.Held(p.CA);p.Buys=50+k%9;p.Volume=20000+k*7;if(mine)p.Price*=1+drift+(r.NextDouble()-.5)*.22;int until;if(hidden.TryGetValue(p,out until)){if(k>=until){hidden.Remove(p);if(!net.Pools.Contains(p))net.Pools.Add(p);p.Liquidity=50000;}}else if(mine&&r.Next(18)==0){hidden[p]=k+3;if(r.Next(2)==0)net.Pools.Remove(p);else p.Liquidity=0;}}
      foreach(var p in pools)Ready(f,p,Array.IndexOf(pools,p));int before=f.frames.Count;f.Pass();var shot=f.frames.Count>before?f.frames.Last():new MarketFrame{Schema=ReplayEngine.Schema};
      // The scanner brings the tokens that the monitor does not follow.
      foreach(var p in pools)if(!f.Held(p.CA)&&!f.watches.Values.Concat(f.queues.Values).Any(o=>o.Address==p.CA)&&net.Pools.Contains(p)){var t=f.tokens[p.CA];t.Price=p.Price;t.Liquidity=p.Liquidity;t.Volume=p.Volume;t.Buys=p.Buys;t.Seen=DateTime.UtcNow;}
      bool cycle=k%2==0;var rows=shot.Rows.ToList();if(cycle)foreach(var q in f.Capture(f.tokens.Values.ToArray(),false).Rows)if(!rows.Any(x=>x.Address==q.Address&&x.Pair==q.Pair))rows.Add(q);var order=f.tokens.Keys.ToList();rows=rows.OrderBy(q=>order.IndexOf(q.Address)).ToList();
      if(cycle)f.InBook(W,()=>f.RunEntries(W));var now=DateTime.UtcNow;foreach(var q in rows){q.Seen=at.AddSeconds(-10*Math.Round((now-q.Seen).TotalSeconds/10));if(q.SuspectSince.HasValue)q.SuspectSince=at.AddSeconds(-10*Math.Round((now-q.SuspectSince.Value.ToUniversalTime()).TotalSeconds/10));}
      var frame=new MarketFrame{Time=at,Tick=!cycle,Schema=ReplayEngine.Schema,Key="k",Rows=rows};frames.Add(frame);step.Invoke(engine,new object[]{frame});
      var b=f.books[W];string where="semente "+seed+", passo "+k+": ";Check(b.Positions.Count==open.Count&&b.Positions.Zip(open,(x,y)=>x.Address==y.Address&&Math.Abs(x.Qty-y.Qty)<1e-6&&Math.Abs(x.Cost-y.Cost)<1e-9&&x.Partial==y.Partial).All(x=>x),where+"mesmas posicoes: "+string.Join(",",b.Positions.Select(x=>x.Address[2]+":"+x.Cost))+" e "+string.Join(",",open.Select(x=>x.Address[2]+":"+x.Cost)));Check(Math.Abs(b.Cash-(double)cash.GetValue(engine))<1e-6,where+"mesmo caixa");
      string live=null;f.InBook(W,()=>live=f.RiskStop());string same=(string)risk.Invoke(engine,null);Check(Rule(live)==Rule(same),where+"mesmo limite: "+live+" e "+same);alike++;if(live!=null){int n;rules.TryGetValue(Rule(live),out n);rules[Rule(live)]=n+1;}
     }
     // The size laboratory reads the same captures and finds the same wallet.
     var w=SizeWallet.Of(frames.ToArray(),W,s,size,1);var h=f.books[W].History.Where(x=>x.OutcomePnl.HasValue).ToArray();Check(w.Bought==f.books[W].History.Count(x=>x.Side=="Compra virtual")&&w.Result.Closed==h.Length&&Math.Abs(w.Result.Pnl-h.Sum(x=>x.OutcomePnl.Value))<1e-6,"semente "+seed+": carteira do laboratorio igual a do motor");
     var from=LabReport.Run(new LabReport.Input{Book=W,Source=LabReport.FromCaptures,Key="k",Frames=frames.Concat(new[]{Cycle(Lab0.AddHours(9),false)}).ToArray(),Settings=s,Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0]});var mine2=from.Sizes.Rows.Single(x=>x.Amount==size);Check(mine2.Agent.Bought==w.Bought&&mine2.Agent.Result.Pnl==w.Result.Pnl,"aba de tamanhos mostra a mesma carteira");
     // An operation bought at the same moment in the isolated simulation ends with the same money.
     foreach(var x in w.Trace.Trades.Where(x=>x.Closed)){var c=from.Cases.FirstOrDefault(y=>y.Address==x.Address);var o=c==null?null:c.Base[0];if(o!=null&&o.State==LabState.Closed&&o.Entry==x.Entry&&o.Exit==x.Exit){Check(Math.Abs(o.Net-x.Net)<1e-6&&o.Partial==x.Partial,"operacao isolada igual a da carteira: "+o.Net+" e "+x.Net);lone++;}}
     bought+=w.Bought;sold+=w.Result.Closed;parts+=w.Result.Partials;
     // Restart: the agent returns with the same wallet and limits, but with purchases paused. The replay does not know about the pause.
     string risky=null,back=null;f.InBook(W,()=>risky=f.RiskStop());f.SaveAll();using(var g=Open(data)){foreach(var t in f.tokens)g.tokens[t.Key]=t.Value;foreach(var t in f.trackedQuotes)g.trackedQuotes[t.Key]=t.Value;g.InBook(W,()=>back=g.RiskStop());Check(Rule(risky)==Rule(back)&&!g.autoPaper.Checked&&g.watches.Count==0,"semente "+seed+": reinicio com os mesmos limites e compras pausadas: "+risky+" e "+back);g.closing=true;}
     f.closing=true;
    }Directory.Delete(data,true);
   }
   Console.WriteLine("  motor e replay: "+alike+" passos iguais, "+bought+" compras, "+sold+" encerradas, "+parts+" parciais, "+lone+" iguais na simulacao isolada; "+string.Join(", ",rules.Select(x=>x.Key+" "+x.Value)));Check(bought>15&&sold>10&&parts>2&&lone>3&&rules.Count==4,"os quatro limites, parciais e saidas apareceram");net.ResetChain();net.Pools.Clear();
  }

  static void SizeScreen(){
   string data=NewFolder();
   using(var f=Open(data)){
    f.Show();f.Go("Laboratório",8);Check(f.sizeAdvice.Text.Contains("aba Estratégias")&&f.sizeResults.RowCount==0,"antes de comparar");FillLab(f);f.labBook.SelectedItem="Moderado";string key=f.ReplayKey(),state=State(f);int orders=f.queues.Count;var clock=Stopwatch.StartNew();f.RunLab();WaitLab(f);var r=f.lab;
    Console.WriteLine("  comparacao completa em "+clock.ElapsedMilliseconds+" ms, "+r.Cases.Count+" operacoes, fora da tela");Check(f.labIssue==null&&r.Sizes!=null&&r.Sizes.Trades>0&&f.sizeResults.RowCount==5&&f.sizeLimits.RowCount==5,"duas listas com os cinco valores: "+f.labIssue);
    var known=r.Cases.Where(c=>c.Ended&&c.Base[0].State==LabState.Closed).ToArray();var own=r.Sizes.Rows.Single(x=>x.Amount==r.Sizes.Current);if(known.Length==r.Sizes.Trades)Check(Math.Abs(own.Net-known.Sum(c=>c.Base[0].Net))<1e-9,"o valor atual repete a estrategia original");else Check(known.Length>r.Sizes.Trades,"nenhuma operacao a mais");
    Check(f.sizeResults.Rows.Cast<DataGridViewRow>().Count(x=>Convert.ToString(x.Cells[0].Value).Contains("atual"))==1&&f.sizeState.Text.Contains("Nada aqui muda o valor"),"valor atual marcado e aviso permanente");Check(f.ReplayKey()==key&&State(f)==state&&f.queues.Count==orders&&f.amount.Value==5,"nao muda parametros, carteiras, ordens nem o valor de entrada");
    string csv=Path.Combine(data,"t.csv");f.WriteSizes(csv);var lines=File.ReadAllLines(csv);int columns=lines[0].Split(',').Length;Check(lines.Length==6&&lines.All(l=>l.Split(new[]{"\",\""},StringSplitOptions.None).Length<=columns),"CSV com uma linha por valor");Func<string,int> cells=l=>{int n=1;bool q=false;foreach(char ch in l){if(ch=='"')q=!q;else if(ch==','&&!q)n++;}return n;};Check(lines.All(l=>cells(l)==columns)&&lines[0].Contains("cobertura_pct")&&lines[0].Contains("motivos_exclusao")&&lines[0].Contains("agente_prop_situacao"),"todas as linhas com as mesmas colunas: "+columns);Check(f.sizeWallets.RowCount==18&&f.sizeAdvice.Text.Contains("De "+r.Sizes.Total+" oportunidades"),"carteira em duas modalidades: "+f.sizeWallets.RowCount);
    f.lab=LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="x",Frames=new MarketFrame[0],Settings=new ReplaySettings(),Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0]});f.RenderSizes();Check(f.sizeResults.RowCount==0&&f.sizeAdvice.Text.Contains("Faltam capturas"),"sem capturas a lista fica vazia, com o motivo");f.closing=true;
   }
  }
  static void CapturesSizes(Action<string,int,int,double,Action<MainForm>> one){
   Action<MainForm> open=f=>{FillLab(f);f.Go("Laboratório",8);f.labBook.SelectedItem="Moderado";f.lab=LabReport.Run(f.LabInput());f.RenderSizes();};one("52-laboratorio-tamanhos",1920,1080,1,open);one("52-laboratorio-tamanhos-1366",1366,768,1,open);
  }
 }
}
