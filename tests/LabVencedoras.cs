// Testes do laboratorio de posicoes vencedoras, e a leitura de um diagnostico exportado. Enderecos e nomes ficticios nos testes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Winners(){return new Dictionary<string,Action>{{"vencedoras igual ao agente",WinSame},{"vencedoras sem futuro",WinPast},{"vencedoras parcelas e custos",WinShares},{"vencedoras fim da parcela",WinEnds},{"vencedoras trailing",WinTrails},{"vencedoras nova compra",WinAgain},{"vencedoras depois da venda",WinLater},{"vencedoras tres operacoes da 521",WinReal},{"vencedoras escolha",WinChoice},{"vencedoras tela",WinScreen}};}
  static WinPlan Way(string id){return WinPlan.All.First(p=>p.Id==id);}
  static WinOutcome Manage(string id,LabCase c,ReplaySettings s=null){s=s??new ReplaySettings();return WinRun.Of(c,Way(id),s,LabRun.Of(c,Same524,s,null,true));}
  static WinOutcome Manage(string id,params double[] prices){var c=CaseOf(Track(prices),true);c.Minutes=120;return Manage(id,c);}
  // A path with its own pace, liquidity and activity. The purchase is at 1, on the third quote.
  static LabCase Road(int every,params double[] prices){var a=new[]{1.0,1,1}.Concat(prices).Select((x,i)=>{var at=Lab0.AddSeconds(i<3?10*i:20+every*(i-2));return Cycle(at,i>0,Shot(Hash(7),at,x,i));}).ToArray();var c=CaseOf(a,true);c.Minutes=120;return c;}

  // The first plan is the strategy of the agent. The other laboratory, which is compared with the replay in another test, is the judge.
  static void WinSame(){
   int closed=0,partial=0,entered=0;var reasons=new HashSet<string>();
   for(int seed=0;seed<600;seed++){
    var dice=new Random(seed);double p=1,drift=(dice.NextDouble()-.4)*.02;var list=new List<MarketFrame>();for(int i=0;i<230;i++){if(i>2)p*=1+drift+(dice.NextDouble()-.5)*.06;var at=Lab0.AddSeconds(10*i);var q=Shot(Hash(3),at,p,i);if(seed%5==0&&i==60)q.Alert=true;if(seed%7==0&&i==70)q.Blocked=true;if(seed%11==0&&i>50)q.Liquidity=60000;if(seed%6==0&&i>30)q.SellTax=null;if(seed%9==0&&i%4==0)q.Suspect=true;if(seed%8==0&&i%5==0&&i>0)q.Seen=at.AddSeconds(-25);if(seed%10==0&&i>90&&i<106)continue;list.Add(Cycle(at,i>0,q));}
    var c=CaseOf(list,seed%2==0);var s=new ReplaySettings{Tolerance=5,Gas=seed%3*.06};var a=LabRun.Of(c,Same524,s,null,true);var o=WinRun.Of(c,Way("atual"),s,a);if(a.Fills==null){Check(o.Base==a,"sem compra, mesmo resultado");continue;}entered++;
    Check(o.Base.State==a.State&&Math.Abs(o.Base.Net-a.Net)<1e-9&&o.Base.Entry==a.Entry&&o.Base.Partial==a.Partial&&(a.State!=LabState.Closed||o.Base.Exit==a.Exit&&o.Base.Why==a.Why&&o.Orders==a.Fills.Count),"caminho "+seed+": "+a.State+" "+a.Net+" "+a.Why+" contra "+o.Base.State+" "+o.Base.Net+" "+o.Base.Why);
    Check(Math.Abs(o.Base.In.Net-a.In.Net)<1e-9&&Math.Abs(o.Base.Out.Total()-a.Out.Total())<1e-9&&Math.Abs(Math.Min(0,o.Worst)-a.Low)<1e-9,"mesmos custos e mesmo pior momento, caminho "+seed);if(a.State==LabState.Closed){closed++;reasons.Add(a.Why);if(a.Partial)partial++;}
   }
   Check(entered>400&&closed>300&&partial>80&&reasons.Count>=5,"caminhos variados: "+entered+" "+closed+" "+partial+" "+string.Join("; ",reasons));
  }
  // Every order up to a moment is the same when the captures end there, for every plan.
  static void WinPast(){
   var seenPlans=new Dictionary<string,int>();int extra=0;
   for(int seed=0;seed<250;seed++){
    var dice=new Random(seed);double p=1;var a=Enumerable.Range(0,300).Select(i=>p*=1+.004+(dice.NextDouble()-.5)*.09).ToArray();var c=Road(10,a);var s=new ReplaySettings{Tolerance=5};
    foreach(var plan in WinPlan.All){var o=Manage(plan.Id,c,s);if(o.Base.Partial){int n;seenPlans.TryGetValue(plan.Id,out n);seenPlans[plan.Id]=n+1;}if(o.Added)extra++;
     for(int k=1;k<4;k++){int cut=60*k+dice.Next(40);var part=new LabCase{Address=c.Address,Symbol=c.Symbol,Pair=c.Pair,Dex=c.Dex,Book=c.Book,Signal=c.Signal,Minutes=c.Minutes};part.Path.AddRange(c.Path.Take(cut));var b=Manage(plan.Id,part,s);var end=c.Path[cut-1].Now;var past=o.Log.Where(x=>x.At<=end).ToArray();Check(b.Log.Count==past.Length&&b.Log.Zip(past,(x,y)=>x.At==y.At&&x.Price==y.Price&&x.Money==y.Money&&x.Share==y.Share).All(v=>v),plan.Id+": o futuro nao muda as ordens, caminho "+seed);}
     Check(o.Log.All(x=>c.Path.Any(q=>q.Now==x.At&&q.Q.Price==x.Price)),"so precos capturados");Check(Math.Abs(o.Log.Where(x=>x.Buy).Sum(x=>x.Money)-o.Invested)<1e-9&&Math.Abs(o.Log.Where(x=>!x.Buy).Sum(x=>x.Money)-o.Proceeds)<1e-9&&Math.Abs(o.Base.Out.Net-o.Proceeds)<1e-9,"dinheiro das ordens fecha");
     if(o.Base.State==LabState.Closed){foreach(bool e in new[]{false,true}){var sales=o.Log.Where(x=>!x.Buy&&x.Extra==e).ToArray();Check(sales.Length==0&&e||Math.Abs(sales.Sum(x=>x.Share)-1)<1e-9,plan.Id+": tudo o que foi comprado foi vendido, uma vez");}double gross=o.Base.In.Gross-o.Base.In.Total()-o.Base.In.Net+o.Base.Out.Gross-o.Base.Out.Total()-o.Base.Out.Net;Check(Math.Abs(gross)<1e-9&&Near(o.Base.In.Gas+o.Base.Out.Gas,.06*o.Orders),plan.Id+": cada ordem paga gas uma vez, e bruto menos custos e o liquido");Check(o.Best>=o.Base.Net-1e-9&&o.GiveBack>=0&&o.High>=0&&o.Low<=0&&(o.Base.Exit-o.Base.Entry).TotalMinutes<=121,plan.Id+": extremos coerentes e dentro do prazo");}}
   }
   Check(seenPlans.Count==WinPlan.All.Length&&seenPlans.Values.All(n=>n>40)&&extra>20,"todas as formas exercitadas: "+string.Join("; ",seenPlans.Select(x=>x.Key+" "+x.Value))+", compras extras "+extra);
  }
  static void WinShares(){
   var road=new[]{1.2,1.6,2,1.7,1.7,1.7,1.0};Func<WinOutcome,string> shares=o=>string.Join(" ",o.Log.Where(x=>!x.Buy).Select(x=>Math.Round(x.Share*100).ToString(CultureInfo.InvariantCulture)));Func<string,WinOutcome> go=id=>Manage(id,Road(20,road));
   Check(shares(go("atual"))=="50 50"&&shares(go("moonbag-10"))=="50 40 10"&&shares(go("moonbag-20"))=="50 30 20"&&shares(go("moonbag-30"))=="40 30 30","parcelas da quantidade original: "+shares(go("moonbag-10"))+"; "+shares(go("moonbag-20"))+"; "+shares(go("moonbag-30")));
   var m=go("moonbag-20");Check(m.Log[1].Price==1.6&&m.Log[2].Price==1.7&&m.Log[3].Price==1&&m.Log[3].Why.Contains("40%"),"alvo, trailing e devolucao de 40% do pico: "+string.Join(" ",m.Log.Select(x=>x.Price+" "+x.Why)));
   // Recovering the money: the first sale gives back the entry after all the costs, not a cent more, and the rest is still at risk.
   var c=go("capital");Check(Near(c.Log[1].Money,5)&&c.Recovered==c.Log[1].At&&c.Orders==3&&c.Log[1].Share<.75&&c.Floor<5,"o alvo devolve os US$ 5: "+c.Log[1].Money+" com "+c.Log[1].Share);var q=c.Log[1];double tokens=PaperMath.Buy(5,.06,.8,1,0,200000);Check(Near(PaperMath.Sell(tokens*q.Share*1.6,.06,.8,1,0,200000,false),5),"com gas, taxa, desvio e impacto");
   var zero=Manage("capital",Road(20,1.6,1.6,.0001));Check(zero.Base.State==LabState.Closed&&zero.RunnerLost&&zero.Base.Net>-1e-6&&zero.Base.Net<.01,"parcela perdida inteira depois de recuperar: resultado zero, e a perda aparece: "+zero.Base.Net);
   // A pool so thin that the rest is not worth its own order is sold whole.
   var thin=Manage("moonbag-10",Road(20,2.2,2.8,2.2,2.2),new ReplaySettings{Gas=1});Check(shares(thin)=="50 50","parcela que nao paga a propria ordem sai junto: "+shares(thin));
   Check(m.DollarHours>go("atual").DollarHours&&Near(go("atual").DollarHours,(5*2+2.5*2)*20/3600.0),"capital vezes tempo: "+go("atual").DollarHours);Check(m.High==100&&m.Low==0&&go("atual").GiveBack>0,"MFE e MAE do preco");
   foreach(var plan in WinPlan.All){var loss=Manage(plan.Id,Road(20,.9,.7,.7));var same=Manage("atual",Road(20,.9,.7,.7));Check(loss.Base.Net==same.Base.Net&&loss.Base.Why=="Stop loss"&&!loss.Base.Partial,"quem nao chega ao alvo tem o mesmo resultado: "+plan.Id);}
  }
  static void WinEnds(){
   Func<LabCase,Action<MarketSample>,int,LabCase> from=(c,f,i)=>{foreach(var x in c.Path.Skip(3+i))f(x.Q);return c;};Func<double[]> base_=()=>new[]{1.6,2,1.7}.Concat(Flat(1.7,12)).ToArray();
   var alert=Manage("moonbag-20",from(Road(20,base_()),q=>q.Alert=true,6));Check(alert.Base.Why=="Alerta contrato"&&alert.Log.Last().Share>.19,"alerta do contrato encerra a parcela");
   var block=Manage("moonbag-20",from(Road(20,base_()),q=>q.Blocked=true,6));Check(block.Base.State==LabState.Closed&&block.Log.Last().Money==0&&block.RunnerLost&&block.Base.Out.Blocked>0,"venda bloqueada: a parcela vale zero, e o custo mostra: "+block.Base.Why);
   var pool=Manage("moonbag-20",from(Road(20,base_()),q=>q.Liquidity=90000,6));Check(pool.Base.Why.StartsWith("Liquidez",StringComparison.Ordinal),"liquidez abaixo da metade: "+pool.Base.Why);
   var time=Road(60,new[]{1.6,2,1.7}.Concat(Flat(1.7,200)).ToArray());var late=Manage("moonbag-20",time);Check(late.Base.Why.StartsWith("Prazo",StringComparison.Ordinal)&&Math.Abs((late.Base.Exit-late.Base.Entry).TotalMinutes-120)<=1,"o prazo conta da compra, 120 min: "+late.Base.Why);
   // Missing prices: up to 90 s wait, from 90 to 120 s sell at the first quote, above it nobody knows.
   Func<int,WinOutcome> hole=sec=>{var c=Road(20,base_());for(int i=10;i<c.Path.Count;i++){var x=c.Path[i];x.Now=x.Now.AddSeconds(sec-20);x.Q.Seen=x.Now;c.Path[i]=x;}return Manage("moonbag-20",c);};
   Check(hole(85).Base.State==LabState.Gap&&hole(85).Log.Count==3,"85 s nao encerram");var quiet=hole(100);Check(quiet.Base.State==LabState.Closed&&quiet.Base.Why.Contains("preço faltou"),"100 s: vende na primeira cotacao");var lost=hole(130);Check(lost.Base.State==LabState.Gap&&!lost.Base.Known&&lost.Base.Net==0&&lost.Open>0&&lost.Floor<lost.Proceeds,"130 s: resultado desconhecido, com o recebido e o aberto separados");
   var gone=Manage("moonbag-20",Road(20,1.6,2,1.7,1.7));Check(gone.Base.State==LabState.Gap&&Near(gone.Floor,gone.Proceeds-5),"token que some deixa so o pior caso conhecido");
   var suspect=Manage("moonbag-20",from(Road(20,base_()),q=>{q.Suspect=true;q.Price=9;},6));Check(suspect.Base.State==LabState.Gap&&suspect.High==100,"liquidez suspeita nunca da preco");
  }
  static void WinTrails(){
   // Calm market: the distance is the smallest, 8% of the peak. The agent would wait for 12 points.
   var c=Flat(1.59,46).Concat(new[]{1.59*.93,1.59*.915,1.5}).ToArray();var v=Manage("volatilidade",Road(20,c));Check(v.Base.Why=="Trailing por volatilidade"&&v.Log.Last().Price==1.59*.915,"mercado calmo: 8%: "+v.Base.State+" "+(v.Base.Exit-v.Base.Entry)+" "+string.Join(" ",v.Log.Select(x=>x.Price+"@"+(x.At-v.Base.Entry)))+v.Base.Why+" "+v.Log.Last().Price);
   var wild=Enumerable.Range(0,40).Select(i=>(1+.02*i)*(i/3%2==0?1:.88)).Concat(new[]{1.8*.75,1.8*.75,1.8*.75,.9,.9}).ToArray();var w=Manage("volatilidade",Road(20,wild));var a=Manage("atual",Road(20,wild));Check(w.Base.Exit>a.Base.Exit&&w.Log.Last().Price<1.8*.75,"mercado agitado: espera mais que a atual: "+a.Base.Exit+" "+w.Base.Exit);
   // Without enough minutes the trailing of the agent is used, and nothing is invented.
   var few=Manage("volatilidade",Road(20,1.6,2,1.8,1.7));Check(few.Base.Why=="Trailing stop"&&few.Base.Net==Manage("atual",Road(20,1.6,2,1.8,1.7)).Base.Net,"menos de cinco minutos: trailing do agente");
   // Structure: a slow fall below 12 points holds while the lows hold; the loss of the low sells.
   var steps=Flat(1.05,6).Concat(Flat(1.3,6)).Concat(Flat(1.45,6)).Concat(Flat(1.42,15)).Concat(new[]{1.43,1.41,1.4}).ToArray();var s=Manage("estrutura",Road(20,steps));Check(s.Base.Why=="Perda de estrutura"&&s.Log.Last().Price==1.41,"perdeu o menor fundo dos cinco minutos: "+s.Base.Why+" "+s.Log.Last().Price);
   var early=Manage("estrutura",Road(20,1.6,2,1.7));Check(early.Base.Why=="Trailing stop","sem cinco minutos de historico, trailing do agente");
   // Liquidity: 15% below its peak sells half of the rest, 30% sells all. The price does not move.
   Func<double,double,WinOutcome> pool=(x,y)=>{var r=Road(20,1.6,1.6,1.6,1.6,1.6,1.6);r.Path[5].Q.Liquidity=x;r.Path[6].Q.Liquidity=y;for(int i=7;i<r.Path.Count;i++)r.Path[i].Q.Liquidity=y;return Manage("liquidez",r);};var both=pool(168000,139000);Check(string.Join(" ",both.Log.Skip(1).Select(x=>Math.Round(x.Share*100)))=="50 25 25"&&both.Base.Why=="Liquidez caindo","50, 25 e 25: "+string.Join(" ",both.Log.Select(x=>x.Share)));
   Check(string.Join(" ",pool(100001,100001).Log.Skip(1).Select(x=>Math.Round(x.Share*100)))=="50 50","queda maior de uma vez vende tudo");Check(pool(172000,172000).Orders==2,"14% nao vende");
  }
  static void WinAgain(){
   var top=new[]{1.6,2,1.7};Func<string,double[],WinOutcome> go=(id,p)=>Manage(id,Road(20,p));var back=top.Concat(new[]{1.8,2.05,2.06,2.06,2.6,3.2,2.4}).Concat(Flat(2.4,3)).ToArray();var r=go("reentrada",back);
   Check(r.Added&&r.Invested==10&&r.Log[3].Buy&&r.Log[3].Price==2.06&&r.Log[3].At==r.Log[2].At.AddSeconds(20*4),"sinal em 2,05, confirmacao, e compra na terceira cotacao diferente: "+string.Join(" ",r.Log.Select(x=>x.Price)));Check(r.Base.State==LabState.Closed&&r.Held.Count==2&&!r.Holding(r.Log[2].At.AddSeconds(30))&&r.Base.In.Gas+r.Base.Out.Gas>.29,"segunda posicao com custos proprios, sem posicao entre as duas: "+r.Orders);
   // The same photograph confirms nothing.
   var still=Road(20,back);for(int i=8;i<still.Path.Count;i++){var q=still.Path[i].Q;q.Price=2.05;q.Buys=20;q.Sells=5;q.Volume=1000;}Check(!Manage("reentrada",still).Added,"a mesma fotografia repetida nao confirma");
   Check(!go("reentrada",top.Concat(Flat(1.9,8)).ToArray()).Added,"sem passar do pico nao ha reentrada");Check(!go("reentrada",top.Concat(new[]{2.05,1.9,1.9,1.9}).ToArray()).Added,"rompimento falso nao confirma");Check(!go("reentrada",top.Concat(new[]{2.05,2.06,2.2,1.9,1.9}).ToArray()).Added,"acima da tolerancia de 1% nao executa");
   Check(!go("reentrada",new[]{.7,1.2,1.3,1.4,1.5}).Added&&go("reentrada",new[]{.7,1.2,1.3}).Base.State==LabState.Closed,"depois de um stop nao ha reentrada");
   var alert=Road(20,1.6,1.7,2.2,2.3,2.4,2.5,2.6);alert.Path[4].Q.Alert=true;Check(!Manage("reentrada",alert).Added,"depois de um alerta nao ha reentrada");
   var vanish=go("reentrada",top);Check(vanish.Base.State==LabState.Gap&&go("atual",top).Base.Known,"token sem cotacao durante a espera: nao se sabe se haveria reentrada");var wait=Manage("reentrada",Road(60,top.Concat(Flat(1.5,130)).ToArray()));Check(wait.Base.State==LabState.Closed&&wait.Base.Exit==wait.Log.Last().At&&wait.Orders==3,"prazo acaba sem recuperacao: resultado igual ao da atual");
   var taxed=Road(20,back);for(int i=6;i<taxed.Path.Count;i++)taxed.Path[i].Q.BuyTax=null;Check(!Manage("reentrada",taxed).Added,"imposto desconhecido nao compra");var held=Road(20,back);for(int i=6;i<held.Path.Count;i++){var x=held.Path[i];x.Held=true;held.Path[i]=x;}Check(!Manage("reentrada",held).Added,"outro pool sob suspeita nao compra");
   // Second wave: half an entry, only after a fall of 5% and a new peak, while the first position is still open.
   var wave=go("segunda-onda",new[]{1.6,1.7,1.6,1.72,1.73,1.73,2.7,2.0,1.9,1.9});Check(wave.Added&&wave.Invested==7.5&&wave.Log.Count(x=>x.Buy)==2&&wave.Log[2].Price==1.73&&wave.Held.Count==1,"meia entrada na segunda onda: "+string.Join(" ",wave.Log.Select(x=>x.Price+(x.Buy?"c":"v"))));
   Check(!go("segunda-onda",new[]{1.6,1.7,1.68,1.72,1.73,1.73,2.4}).Added,"recuo menor que 5% nao e outra onda");Check(!go("segunda-onda",new[]{1.6,1.2,1.0,1.8,1.82,1.82,1.9}).Added,"depois da venda final nao ha segunda onda");Check(wave.Base.State==LabState.Closed&&wave.Log.Where(x=>!x.Buy&&x.Extra).Sum(x=>x.Share)>.999,"as duas posicoes terminam");
  }
  static void WinLater(){
   Func<double[],int,WinAfter> after=(p,every)=>{var c=Road(20,new[]{1.6,2,1.7});var end=c.Path.Last().Now;for(int i=0;i<p.Length;i++){var at=end.AddSeconds(every*(i+1));c.Tail.Add(new LabQuote{Now=at,Q=Shot(Hash(7),at,p[i],i)});}return WinAfter.Of(c,LabRun.Of(c,Same524,new ReplaySettings(),null,true));};
   var up=after(Flat(1.7,14).Concat(Flat(3.4,240)).ToArray(),30);Check(Near(up.Price,1.7)&&Near(up.Change[0].Value,0)&&Near(up.Change[1].Value,100)&&Near(up.Change[4].Value,100)&&up.Whole&&up.Up.HasValue&&!up.Down.HasValue,"horizontes a partir da venda final");
   var gone=after(Flat(1.7,20),30);Check(gone.Change[0].HasValue&&!gone.Change[1].HasValue&&!gone.Change[4].HasValue&&!gone.Whole,"token que some fica sem dado, nem alta nem queda");var hole=after(Flat(1.7,300),200);Check(!hole.Whole,"lacuna maior que 120 s nao conta como acompanhado");
   var none=after(new double[0],30);Check(none.Change.All(x=>!x.HasValue)&&!none.Max.HasValue,"nada depois da venda");
  }

  // The market numbers of the three operations of 521 written in the records, with other addresses. They check the arithmetic, never a parameter.
  static void WinReal(){
   Action<string,double,double[][],double,double,double,string> one=(name,buy,rows,sell,net,best,why)=>{var c=new LabCase{Address=Hash(3),Pair=Shot(Hash(3),Lab0,1,0).Pair,Dex="dex",Book="Moderado",Signal=Lab0,Forced=true,Free=true,Minutes=120,Ended=true};int i=0;foreach(var x in rows){var q=Shot(Hash(3),Lab0.AddSeconds(100*i),x[0],i);q.Liquidity=x[1];q.BuyTax=buy;q.SellTax=sell;c.Path.Add(new LabQuote{Now=q.Seen,Tick=true,Q=q});i++;}
    var o=Manage("atual",c);Check(o.Base.State==LabState.Closed&&Math.Abs(o.Base.Net-net)<1e-8&&o.Base.Why==why,name+": "+o.Base.Net.ToString("R",CultureInfo.InvariantCulture)+" "+o.Base.Why);if(best>0)Check(Math.Abs(o.Best/5*100-best)<1e-5,name+", maior resultado: "+o.Best/5*100);foreach(var p in WinPlan.All){var x=Manage(p.Id,c);Check(x.Orders>1&&x.Log[0].Price==rows[0][0],name+" em "+p.Id);}};
   one("GMC",1,new[]{new[]{.001096,87456.24},new[]{.001836,114977.39},new[]{.001289,95003.84}},1,1.53442379330771,0,"Trailing stop");
   one("Quantum Dog",1,new[]{new[]{.0005004,60340.84},new[]{.0004334,56254.73}},1,-1.01782458350534,0,"Stop loss");
   one("POPCZ",0,PopczWalk,1,2.18544729944254,57.4820671856692,"Trailing stop");
  }

  // Purchase, sale of the first half, peak and last sale, as recorded: price and liquidity.
  static readonly double[][] PopczWalk={new[]{0.0001088,27062.35},new[]{0.0001694,33877.68},new[]{0.0001997,36885.13},new[]{0.0001679,33848.89}};
  // One result for each opportunity, every hour, in the two periods.
  static MarketFrame[] Fair_(int count,Func<int,Random,double[]> path){
   var dice=new Random(8);var all=new List<MarketFrame>();for(int c=0;c<count;c++){var t=Lab0.AddMinutes(60*c);var p=new[]{1.0,1,1}.Concat(path(c,dice)).ToArray();for(int i=0;i<p.Length;i++){var at=t.AddSeconds(i<3?10*i:20+30*(i-2));var q=Shot(Hash(c+1),at,p[i],i);if(i>2)q.Eligible.Clear();all.Add(Cycle(at,false,q));}}all.Add(Cycle(Lab0.AddMinutes(60*count+300),false));return all.ToArray();
  }
  static LabReport Fair(int count,Func<int,Random,double[]> path){
   return LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="k",Frames=Fair_(count,path),Settings=new ReplaySettings(),Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0]});
  }
  static double[] Rocket(Random d){double k=1.5+d.NextDouble()*.2;return new[]{k,k*1.1,k*.9,k*.95,k*1.5,k*2,k*2.6,k*2.7,k*1.6,k*1.5,k*1.4};}
  static double[] Rug(Random d){double k=1.5+d.NextDouble()*.2;return new[]{k,k*1.1,k*.9,k*.85,.0001,.0001,.0001,.0001,.0001,.0001,.0001};}
  static void WinChoice(){
   var good=WinReport.Of(Fair(170,(c,d)=>c%3==0?new[]{.9,.7,.6,.6}:Rocket(d)),null);var j=good.Judge;Check(good.Issue==null&&j.Chosen>0&&j.Verdict=="Candidata a nova coleta"&&j.Validate.Count(v=>v!=null)==2,"continuacao real: uma escolhida e so ela validada: "+j.Verdict+" "+j.Variants[j.Chosen].Id);Check(j.Advice.Contains("Nada foi alterado")&&j.Key.EndsWith("|vencedoras",StringComparison.Ordinal),"sem aplicar nada");
   var row=good.Rows[2];Check(row.Continued>50&&row.Caught==row.Continued&&good.Rows[0].Caught==0&&row.Better>row.Worse&&row.Runners>50&&row.RunnersLost==0,"continuacao capturada pela parcela e nao pela atual: "+row.Caught+" de "+row.Continued);
   var bad=WinReport.Of(Fair(170,(c,d)=>Rug(d)),null);Check(bad.Rows[2].Stats.Diff<0&&bad.Rows[2].RunnersLost==bad.Rows[2].Runners&&bad.Rows[2].Runners>50&&bad.Rows[2].Worse>50&&bad.Judge.State(2)=="Pior que a original","parcela que vira zero aparece como pior: "+bad.Judge.State(2));Check(bad.Judge.Verdict!="Candidata a nova coleta"||bad.Judge.Variants[bad.Judge.Chosen].Id=="capital"||bad.Judge.Variants[bad.Judge.Chosen].Id=="volatilidade"||bad.Judge.Variants[bad.Judge.Chosen].Id=="estrutura","nenhum moonbag escolhido");
   // Good only in the first period: the second one refuses it.
   var turn=WinReport.Of(Fair(170,(c,d)=>c<119?Rocket(d):Rug(d)),null);Check(turn.Judge.Chosen>0&&turn.Judge.Verdict!="Candidata a nova coleta","vantagem que nao se repete e recusada: "+turn.Judge.Verdict);
   var few=WinReport.Of(Fair(30,(c,d)=>Rocket(d)),null);Check(few.Judge.Chosen==0&&few.Judge.Verdict=="Amostra insuficiente","trinta operacoes nao escolhem nada");
   // Tokens that disappear after the sale of the agent: the longer plans do not know their result, and are not called better.
   var gone=WinReport.Of(Fair(170,(c,d)=>Rocket(d).Take(c%2==0?4:11).ToArray()),null);Check(gone.Rows[2].Unknown>40&&gone.Rows[0].Unknown==0&&gone.Judge.State(2).StartsWith("Amostra",StringComparison.Ordinal)&&gone.Rows[2].FloorNet/(gone.Rows[2].Ops+gone.Rows[2].Unknown)<gone.Rows[2].Stats.DiffMean,"sumico conta como sem desfecho, com o pior caso ao lado: "+gone.Judge.State(2));
   var from=Fair(170,(c,d)=>Rocket(d));Check(from.Cases.All(c=>Math.Abs(c.Base[0].Net-WinRun.Of(c,Way("atual"),from.Settings,LabRun.Of(c,Same524,from.Settings,null,true)).Base.Net)<1e-9),"a referencia e a da aba Estrategias");Check(WinReport.Of(from,null,()=>true)==null,"cancelamento");from.Settings.Dynamic=false;Check(WinReport.Of(from,null).Issue.Contains("desligada"),"sem parcial nao ha estudo");
  }
  // By name: other studies may add tabs before this one.
  static void OpenWins(MainForm f){f.Go("Laboratório",0);for(int i=0;i<f.labPages.Count&&f.labPages.Current!="Posições vencedoras";i++)f.labPages.Index=i;Check(f.labPages.Current=="Posições vencedoras","aba encontrada");}
  static void FillWins(MainForm f){Func<double[],Random,double[]> on=(p,d)=>{double x=p[p.Length-1];return p.Concat(Enumerable.Range(0,280).Select(i=>x*=1+(d.NextDouble()-.5)*.04)).ToArray();};var r=Fair_(170,(c,d)=>on(c%3==0?new[]{.9,.7,.6,.6}:c%3==1?Rocket(d):Rug(d),d));var shift=TimeSpan.FromSeconds(Math.Floor((DateTime.UtcNow-r.Last().Time).TotalSeconds));string key=f.ReplayKey();foreach(var x in r){x.Key=key;x.Time+=shift;foreach(var q in x.Rows)q.Seen+=shift;}f.frames.Clear();f.frames.AddRange(r);}
  static void WinScreen(){
   string data=NewFolder();using(var f=Open(data)){
    f.Show();OpenWins(f);Check(f.winPlans.Visible&&f.winPlans.RowCount==0&&f.winAdvice.Text.Contains("aba Estratégias"),"antes do estudo: "+f.winAdvice.Text);FillWins(f);f.labBook.SelectedItem="Moderado";string key=f.ReplayKey(),state=State(f);int orders=f.queues.Count;f.RunWinners();Check(f.winBusy&&f.labBusy,"em segundo plano");WaitLab(f);
    Check(f.winIssue==null&&f.wins!=null&&f.wins.Issue==null,"estudo: "+f.winIssue);Check(f.winPlans.RowCount==10&&f.winRisks.RowCount==10&&f.winAfter.RowCount==5&&f.winOps.RowCount>100,"quatro listas: "+f.winOps.RowCount);Check(f.ReplayKey()==key&&State(f)==state&&f.queues.Count==orders&&f.winState.Text.Contains("Nada aqui muda o agente"),"o agente nao muda");
    int chosen=f.wins.Judge.Chosen,other=Enumerable.Range(1,9).First(i=>i!=chosen);f.winPick=other;f.RenderWinOps();Check(f.winOps.Rows.Cast<DataGridViewRow>().Any(r=>Convert.ToString(r.Cells[3].Value)=="Oculta"),"validacao escondida para as nao escolhidas");
    string csv=Path.Combine(data,"v.csv");f.WriteWinners(csv);var lines=File.ReadAllLines(csv);int n=lines[0].Split(',').Length;Check(lines.Length==1+f.wins.Cases.Count*10&&lines.All(l=>Cells(l).Count==n)&&lines.Any(l=>l.Contains("Oculta na validacao")),"CSV: "+lines.Length+" "+n);foreach(var l in lines.Where(l=>l.Contains("Oculta na validacao")).Take(50)){var x=Cells(l);Check(x[17]==""&&x[15]==""&&x[26]=="","linha oculta sem numeros");}
    f.Go("Laboratório",7);OpenWins(f);Check(f.winPlans.RowCount==10,"continua ao voltar");f.closing=true;}
  }
  static void CapturesWins(Action<string,int,int,double,Action<MainForm>> one){Action<MainForm> open=f=>{FillWins(f);OpenWins(f);f.labBook.SelectedItem="Moderado";f.wins=WinReport.Of(LabReport.Run(f.LabInput()),null);f.winPick=f.wins.Judge.Chosen;f.RenderWinners();};one("54-laboratorio-vencedoras",1920,1080,1,open);one("54-laboratorio-vencedoras-1366",1366,768,1,open);}

  // ---- --vencedoras <pasta da sessao> <pasta de saida>: the same study over the quotes of an exported diagnostic. The result stays on this machine.
  static IEnumerable<Dictionary<string,string>> Table(string dir,string kind){
   foreach(var f in Directory.GetFiles(dir,kind+"*.csv").Where(f=>{string n=Path.GetFileNameWithoutExtension(f).Substring(kind.Length);int k;return n==""||n[0]=='-'&&int.TryParse(n.Substring(1),out k);}).OrderBy(f=>f.Length).ThenBy(f=>f,StringComparer.Ordinal))using(var r=new StreamReader(f,Encoding.UTF8)){
    var head=Cells(r.ReadLine());string line;while((line=r.ReadLine())!=null){var x=Cells(line);if(x.Count==head.Count)yield return Enumerable.Range(0,head.Count).ToDictionary(i=>head[i],i=>x[i]);}}
  }
  static List<string> Cells(string line){var x=new List<string>();var s=new StringBuilder();bool quoted=false;for(int i=0;i<line.Length;i++){char ch=line[i];if(quoted){if(ch!='"')s.Append(ch);else if(i+1<line.Length&&line[i+1]=='"'){s.Append('"');i++;}else quoted=false;}else if(ch=='"')quoted=true;else if(ch==','){x.Add(s.ToString());s.Clear();}else s.Append(ch);}x.Add(s.ToString());return x;}
  static double? Real(string v){double d;return double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out d)?d:(double?)null;}
  static DateTime Utc(string v){return DateTime.Parse(v,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);}
  internal static void WinnersFrom(string dir,string output){
   const string wallet=PortfolioRules.Shared;var s=new ReplaySettings{MaxPositions=3};var all=new Dictionary<string,List<KeyValuePair<string,MarketSample>>>(StringComparer.OrdinalIgnoreCase);DateTime end=DateTime.MinValue,begin=DateTime.MaxValue;
   foreach(var x in Table(dir,"quotes")){double? p=Real(x["preco"]),l=Real(x["liquidez"]);var seen=Utc(x["cotacao_utc"]);if(seen>end)end=seen;if(seen<begin)begin=seen;if(!(p>0)||x["par"].Contains(":"))continue;string id=x["ca"]+"|"+x["par"];List<KeyValuePair<string,MarketSample>> list;if(!all.TryGetValue(id,out list))all[id]=list=new List<KeyValuePair<string,MarketSample>>();
    list.Add(new KeyValuePair<string,MarketSample>(x["contexto"],new MarketSample{Address=x["ca"],Symbol="",Pair=x["par"],Dex=x["dex"],Seen=seen,Price=p.Value,Liquidity=l??0,Suspect=!(l>0),Volume=Real(x["vol5m"]),Buys=Real(x["buy5m"]),Sells=Real(x["sell5m"]),MaxMinutes=120}));}
   // One source for each case, because two sources read at different moments would look like a move of the price.
   Func<string,DateTime,Func<string,DateTime,bool>,double,double,DateTime,LabCase> build=(id,at,keep,buy,sell,until)=>{
    List<KeyValuePair<string,MarketSample>> list;if(!all.TryGetValue(id,out list))return null;var c=new LabCase{Address=id.Split('|')[0],Pair=id.Split('|')[1],Book=wallet,Signal=at,Forced=true,Free=true,Minutes=120,Until=until};
    foreach(var x in list.OrderBy(q=>q.Value.Seen)){var q=x.Value;if(q.Seen<at.AddSeconds(-12)||q.Seen>until.AddMinutes(122)||q.Seen<=until&&!keep(x.Key,q.Seen))continue;c.Dex=q.Dex;q.BuyTax=buy;q.SellTax=sell;(q.Seen<=until?c.Path:c.Tail).Add(new LabQuote{Now=q.Seen,Tick=true,Q=q});}c.Ended=end>until;return c.Path.Count==0?null:c;};
   Action<string,IEnumerable<LabCase>> study=(name,list)=>{
    var a=list.Where(c=>c!=null).OrderBy(c=>c.Signal).ToList();if(a.Count==0)return;var from=new LabReport{Book=wallet,Source=name,Key=name,Settings=s,Variants=new List<LabVariant>{new LabVariant()},From=a[0].Signal,To=end,Total=a.Count};from.Cut=from.From.AddSeconds((end-from.From).TotalSeconds*.7);
    foreach(var c in a){c.Part=!c.Ended||c.Signal<from.Cut&&c.Until>=from.Cut?-1:c.Signal<from.Cut?0:1;c.Base=new[]{LabRun.Of(c,new LabVariant(),s,null)};from.Cases.Add(c);}
    var r=WinReport.Of(from,new LabLook[0]);File.WriteAllText(Path.Combine(output,name+".csv"),WinCsv(r,c=>i=>false),new UTF8Encoding(true));Console.WriteLine("== "+name+": "+a.Count+" casos, desenvolvimento "+a.Count(c=>c.Part==0)+", validacao "+a.Count(c=>c.Part==1)+". "+r.Judge.Verdict+". "+r.Judge.Advice);
    foreach(var x in r.Rows){var t=x.Stats;Console.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0,-14} pares {1,3} sem {2,3} media {3,7:0.000} dif {4,7:0.000} [{5:0.000} {6:0.000}] FL {7:0.00} melhor {8} (+{9:0.00}) pior {10} (-{11:0.00}) cont {12}/{13} volta {14} perdida {15}/{16} usdh {17:0.0} piso {18:0.000} | {19}",x.Plan.Id,t.Pairs,t.Unknown,t.Mean,t.DiffMean,t.Low,t.High,x.Factor??0,x.Better,x.Gain,x.Worse,x.Pain,x.Caught,x.Continued,x.Recovered,x.RunnersLost,x.Runners,x.Ops==0?0:x.DollarHours/x.Ops,x.FloorNet/Math.Max(1,x.Ops+x.Unknown),r.Judge.State(Array.IndexOf(WinPlan.All,x.Plan))));}
    foreach(bool won in new[]{true,false}){var after=r.After(won);Console.WriteLine((won?"vencedoras ":"todas ")+after.Length+": "+string.Join("; ",WinAfter.Marks.Select((m,i)=>{var v=after.Where(y=>y.Change[i].HasValue).Select(y=>y.Change[i]).ToArray();return m+" min "+v.Length+" obs, mediana "+(ReportMath.Median(v)??0).ToString("0.0",CultureInfo.InvariantCulture)+", +20: "+v.Count(y=>y>=20)+", -20: "+v.Count(y=>y<=-20);})));}};
   // The operations of the wallet: only the quotes of the monitor while the agent held it. After its sale nobody monitored it, and only the scanner was left.
   var trades=Table(dir,"position_events").ToArray();study("operacoes",trades.Where(x=>x["evento"]=="Compra virtual").Select(x=>{string ca=x["ca"];var at=Utc(x["data_utc"]);var sold=trades.Where(y=>y["evento"]=="Venda virtual"&&y["ca"]==ca&&Utc(y["data_utc"])>at).Select(y=>Utc(y["data_utc"])).DefaultIfEmpty(end).Max();
    double net=Real(x["recebido"]).Value,price=Real(x["preco"]).Value;var q=all[ca+"|"+x["par"]].Where(y=>y.Key=="Monitor").Select(y=>y.Value).OrderBy(y=>Math.Abs((y.Seen-at).TotalSeconds)).First();double clean=PaperMath.Buy(5,s.Gas,s.Fee,s.Slip,0,q.Liquidity),tax=Math.Round((1-net/clean)*100);var first=Table(dir,"custos").First(y=>y["evento"]=="Venda"&&y["ca"]==ca);double gross=Real(first["valor_bruto"]).Value,sell=Math.Round(Real(first["imposto"]).Value/(gross-Real(first["impacto"]).Value-Real(first["desvio"]).Value)*100,2);
    Console.WriteLine(x["ca"].Substring(0,8)+" imposto "+tax+" e "+sell+", preco "+price+" "+q.Price);return build(ca+"|"+x["par"],q.Seen,(k,t)=>t>=q.Seen&&(t<=sold.AddSeconds(1)?k=="Monitor":k=="Scanner"),tax,sell,at.AddMinutes(125));}));
   // The rejected tokens followed by the Shadow, with verified taxes. They are not operations of the agent: this measures the plans in the market, not the wallet.
   study("estudos",Table(dir,"shadow_trades").GroupBy(x=>x["id"]).Select(g=>g.First()).Where(x=>Real(x["buy_tax"]).HasValue&&Real(x["sell_tax"]).HasValue&&Real(x["buy_tax"])<100&&Real(x["sell_tax"])<100).GroupBy(x=>x["ca"]).Select(g=>g.OrderBy(x=>x["inicio_utc"]).First()).Where(x=>Utc(x["inicio_utc"])>=begin).Select(x=>{var at=Utc(x["inicio_utc"]);return build(x["ca"]+"|"+x["par"],at,(k,t)=>k=="Acompanhamento / shadow",Real(x["buy_tax"]).Value,Real(x["sell_tax"]).Value,at.AddMinutes(125));}));
  }
 }
}
