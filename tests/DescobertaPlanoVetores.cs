using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // The 17 vectors of the laboratory 44 of Claude Duet, written against the P1 (PR 40, b911e42), with invented data. The entries and the expected answers are the ones of the laboratory
 // (vetores/vetores.json); the code was adapted, because the original was never compiled. In b911e42 the real C# fails in the same eight: V08, V10, V11, V12, V13, V14, V16 and V17.
 public partial class MainForm {
  static List<int> AskDuet(DiscoveryBook b,int from,int to,int step,Func<int,Token[]> source,bool failed=false){
   var at=new List<int>();for(int t=from;t<=to;t+=step){var now=D0.AddSeconds(t);var ask=b.Pick(now);if(ask.Count==0)continue;b.Asking(ask,now);foreach(var a in ask)at.Add(t);
    var rows=PublicApi.Pick(source(t).Where(x=>ask.Any(a=>a.Case.CA==x.Address&&a.Case.Takes(x.Pair)))).ToDictionary(x=>x.Address,StringComparer.OrdinalIgnoreCase);b.Answered(ask,failed?ask.Select(a=>a.Case.CA).ToArray():nobody,rows,x=>x.Symbol=="PASSA",now);}
   return at;
  }
  static string RateDuet(IEnumerable<int> at){return string.Join(" ",at.GroupBy(t=>t).Select(g=>g.Key+":"+g.Count()));}
  static void DuetVectors(){
   var none=new Token[0];Func<int,Token[]> empty=t=>none;Func<int,DiscoveryBook> born=n=>{var x=Book0();for(int i=1;i<=n;i++)x.OnChain(DNew(i),D0,D0);return x;};Action<string,string,string> see=(id,want,got)=>{Console.WriteLine("  "+id+" esperado "+want+", obtido "+got);Check(want==got,id+": esperado "+want+", obtido "+got);};
   see("V01","0:20",RateDuet(AskDuet(born(20),0,0,20,empty)));see("V02","0:21",RateDuet(AskDuet(born(21),0,0,20,empty)));see("V03","0:30 20:1",RateDuet(AskDuet(born(31),0,20,20,empty)));
   var b=born(100);AskDuet(b,0,60,20,empty);see("V04","30 30 30 10",string.Join(" ",b.All.GroupBy(c=>c.Asked).OrderBy(g=>g.Key).Select(g=>g.Count())));
   b=born(1);b.OnChain(DNew(1),D0,D0.AddSeconds(60));see("V05","1 caso, 1 repetido",b.All.Count+" caso, "+b.Got("evento repetido")+" repetido");
   b=born(1);b.OnChain(DNew(1,2),D0,D0);AskDuet(b,0,0,20,t=>new[]{DToken(1,1,D0,20000,2)});see("V06","0",(b.Find(DCa(1)).Quoted-D0).TotalSeconds.ToString());
   see("V07","0:1 45:1 117:1 233:1 418:1 713:1",RateDuet(AskDuet(born(1),0,900,1,empty)));
   // V08 asks for a question between 300 and 360 s, and V07 forbids it: until 300 s the two are the same queue, with the same empty answers. The one with a single pool in the whole study keeps the answer
   // of V07. With company, the pool takes an empty place of a request that already goes, and is seen in time.
   Func<int,double> wait=others=>{var x=born(1);for(int i=1;i<=others;i++)x.OnChain(DNew(100+i),D0.AddSeconds(15*i),D0.AddSeconds(15*i));AskDuet(x,0,1200,20,t=>t<300?none:new[]{DToken(1,1,D0.AddSeconds(t))});return (x.Find(DCa(1)).Quoted-D0).TotalSeconds-300;};
   see("V08 sozinho, recusado porque contradiz V07","160",wait(0).ToString());double with=wait(40);see("V08 com outros pools na fila","sim",with<=60?"sim":"não: "+with);
   b=born(1);AskDuet(b,0,0,20,empty,true);see("V09","60:1",RateDuet(AskDuet(b,1,60,1,empty)));b=born(1);AskDuet(b,0,0,20,empty,true);see("V10","60:1 105:1 177:1",RateDuet(AskDuet(b,1,200,1,empty)));
   b=born(1);AskDuet(b,0,3600,20,empty);b.Step(D0.AddSeconds(3600));b.OnChain(DNew(1,2),D0.AddSeconds(4490),D0.AddSeconds(4500));see("V11","sim",AskDuet(b,4500,8100,20,t=>new[]{DToken(1,1,D0.AddSeconds(t),20000,2)}).Count>0?"sim":"não");
   var c1=b.All[0];var c2=b.Find(DCa(1));Check(b.All.Count==2&&c1.End==DiscoveryBook.NoQuoteEnd&&!c1.Price.HasValue&&c2.Later&&c2.Pair==DPair(2)&&c2.Created==D0.AddSeconds(4490)&&(c2.Quoted-c2.Created).TotalSeconds<=60,"o caso antigo fica como terminou, e o pool novo tem o seu");
   Action<DiscoveryBook> dies=x=>x.Heard(DCa(1),DPair(1),"pancakeswap","T",null,0,5,D0.AddSeconds(300),false,false);Func<int,Token[]> first=t=>new[]{DToken(1,1,D0.AddSeconds(t))},second=t=>new[]{DToken(1,1,D0.AddSeconds(t),20000,2)};
   b=born(1);AskDuet(b,0,260,20,first);dies(b);b.Step(D0.AddSeconds(400));b.OnChain(DNew(1,2),D0.AddSeconds(1790),D0.AddSeconds(1800));see("V12","sim",AskDuet(b,1800,5400,20,second).Count>0?"sim":"não");Check(b.All[0].End==DiscoveryBook.DryEnd&&b.All[0].Dry&&!b.Find(DCa(1)).Dry,"a perda do primeiro continua contada");
   b=born(1);AskDuet(b,0,260,20,first);b.OnChain(DNew(1,2),D0.AddSeconds(280),D0.AddSeconds(290));b.OnChain(DNew(1,2),D0.AddSeconds(280),D0.AddSeconds(310));b.Heard(DCa(1),DPair(2),"pancakeswap","T",1,20000,1,D0.AddSeconds(350),true,false);dies(b);b.Step(D0.AddSeconds(400));AskDuet(b,420,3600,20,second);c2=b.Find(DCa(1));
   see("V13","sim",c2.Pair==DPair(2)&&FoundCase.Is(c2.Quoted)?"sim":"não");Check(b.All.Count==2&&b.All[0].End==DiscoveryBook.DryEnd&&c2.Chain==D0.AddSeconds(290)&&c2.Scan==D0.AddSeconds(350)&&b.Got("evento repetido")==1,"cada lado guarda a hora em que viu o pool novo");
   b=born(DiscoveryBook.MostOpen);b.OnChain(DNew(2000),D0,D0.AddSeconds(10));b.OnChain(DNew(2000),D0,D0.AddSeconds(20));Check(b.Got("sem vaga no estudo")==1&&b.Running==DiscoveryBook.MostOpen,"o limite é o mesmo, e a falta é contada uma vez");b.Step(D0.AddSeconds(3600));AskDuet(b,3610,3650,20,empty);
   c1=b.Find(DCa(2000));see("V14","sim",c1!=null&&c1.Asks>0?"sim":"não");Check(c1.Chain==D0.AddSeconds(10)&&c1.Created==D0,"com a hora em que a cadeia o mostrou");
   b=Book0();b.Heard(DCa(1),DPair(1),"pancakeswap","T",1,20000,0,D0,true,false);b.Decided(DCa(1),DPair(1),"pancakeswap","Aguardando auditoria GoPlus",true,D0.AddSeconds(1));see("V15","90:1",RateDuet(AskDuet(b,20,200,10,first)));
   b=born(1);AskDuet(b,0,600,20,t=>{var x=DToken(1,1,D0.AddSeconds(t));x.Symbol=t>=100&&t<250?"PASSA":"T";return new[]{x};});c1=b.Find(DCa(1));see("V16","sim",FoundCase.Is(c1.Passed)?"sim":"não");Check(c1.Refusals==0&&!FoundCase.Is(c1.Back)&&DiscoverySummary.Of(b).Recheckable==0,"a leitura da fila não vira recusa do motor");
   b=born(1);for(int t=0;t<=9000;t+=30)b.ScanOn.See(D0.AddSeconds(t),D0.AddSeconds(t),180);b.ChainOn.See(D0,D0.AddSeconds(9000),5);b.Heard(DCa(1),DPair(1),"pancakeswap","T",1,20000,2,D0.AddSeconds(100),true,false);AskDuet(b,160,160,20,first);var s=DiscoverySummary.Of(b);
   see("V17","sem cotação própria da fila",s.Own.Count==0&&s.NoOwn==1?"sem cotação própria da fila":string.Join(" ",s.Own));
   b=born(1);for(int t=0;t<=9000;t+=30)b.ScanOn.See(D0.AddSeconds(t),D0.AddSeconds(t),180);b.ChainOn.See(D0,D0.AddSeconds(9000),5);var ask=b.Pick(D0.AddSeconds(100));b.Asking(ask,D0.AddSeconds(100));b.Heard(DCa(1),DPair(1),"pancakeswap","T",1,20000,2,D0.AddSeconds(101),true,false);b.Answered(ask,nobody,DRows(DToken(1,1,D0.AddSeconds(104))),x=>false,D0.AddSeconds(104));
   s=DiscoverySummary.Of(b);Check(s.Own.Single()==-3&&s.NoOwn==0&&s.Lead.Single()==0,"quando ela chega depois, o atraso aparece, e não um empate");
   // The two losses without a vector. The queue knows a pool by the two factories; what is born out of them, or is paid with a token that nobody knows, is not guessed. When the page shows it, it is asked.
   b=Book0();b.OnPage(new PageRow{CA=DCa(7),Pair=DPair(7),Created=D0.AddSeconds(5)},D0.AddSeconds(60),TimeSpan.Zero);Check(AskDuet(b,60,60,20,empty).Count==1&&!FoundCase.Is(b.Find(DCa(7)).Chain),"pool de fora das fábricas V2 e V3 entra pela página");
   // A token that was followed to the end alive is not a new discovery, and neither is a pool that is older than the case.
   b=born(1);AskDuet(b,0,4300,20,first);b.Step(D0.AddSeconds(4300));b.OnChain(DNew(1,2),D0.AddSeconds(4400),D0.AddSeconds(4410));Check(b.All.Count==1&&!b.All[0].Open&&b.Got("token que voltou com pool novo")==0,"quem terminou vivo não volta");
   b=born(1);AskDuet(b,0,3600,20,empty);b.Step(D0.AddSeconds(3600));b.OnChain(DNew(1,2),D0.AddSeconds(-50),D0.AddSeconds(3700));Check(b.All.Count==1,"pool mais velho que o caso não é novo");
   // A pool that arrives before the first quote gives a new hour to the token, and begins the questions again.
   b=born(1);AskDuet(b,0,3000,20,empty);b.OnChain(DNew(1,2),D0.AddSeconds(3010),D0.AddSeconds(3015));Check(AskDuet(b,3015,3015,1,empty).Count==1,"pool novo é perguntado na hora");b.Step(D0.AddSeconds(3700));Check(b.Find(DCa(1)).Open,"e tem a hora dele");b.Step(D0.AddSeconds(6700));Check(!b.Find(DCa(1)).Open,"que também acaba");
   // Everything new survives the disk, and an old file is read.
   b=born(DiscoveryBook.MostOpen);b.OnChain(DNew(2000),D0,D0.AddSeconds(10));var js=ScoutJson();var y=js.Deserialize<ScoutState>(js.Serialize(new ScoutState{Book=b,Next=1})).Book;y.Rebuild();y.Step(D0.AddSeconds(3600));Check(y.Find(DCa(2000))!=null,"a espera por vaga continua depois de reabrir");
   b=born(1);AskDuet(b,0,260,20,first);b.OnChain(DNew(1,2),D0.AddSeconds(280),D0.AddSeconds(290));dies(b);b.Step(D0.AddSeconds(400));y=js.Deserialize<ScoutState>(js.Serialize(new ScoutState{Book=b,Next=1})).Book;y.Rebuild();Check(y.Find(DCa(1)).Pair==DPair(2)&&y.All.Count==2,"depois de reabrir, vale o caso novo");
   string old="{\"Next\":5,\"Book\":{\"Began\":\"\\/Date(1767614400000)\\/\",\"All\":[{\"CA\":\""+DCa(1)+"\",\"Pair\":\""+DPair(1)+"\",\"Pools\":[\""+DPair(1)+"\"],\"Asks\":3}]}}";y=js.Deserialize<ScoutState>(old).Book;y.Rebuild();Check(y.Find(DCa(1)).Asks==3&&y.Waiting.Count==0&&y.Find(DCa(1)).Late.Count==0,"o arquivo da P1 é lido");y.Step(D0.AddDays(9));
   // Fifty pools of one token do not hold more than one place.
   b=born(1);AskDuet(b,0,260,20,first);for(int i=2;i<52;i++)b.OnChain(DNew(1,i),D0.AddSeconds(280+i),D0.AddSeconds(300+i));dies(b);b.Step(D0.AddSeconds(400));Check(b.All.Count==2&&b.Running==1&&b.Find(DCa(1)).Pair==DPair(51)&&b.Find(DCa(1)).Pools.Count==50,"muitos pools de um token são um caso só: "+b.All.Count);b.Step(D0.AddHours(2));b.Step(D0.AddDays(5));Check(b.All.Count==0&&b.Find(DCa(1))==null,"e a memória tem prazo");
  }

  // The same situations in the corrected scanner, the one that the engine would use with its option on. "Asked" is by token, and the source chooses the pool, so a migration has no case to hold it.
  static void DuetPlan(){
   Func<ScanPlan,int,int,Func<int,int[]>,List<int>> run=(p,from,to,page)=>{var at=new List<int>();for(int t=from;t<=to;t+=30){var now=D0.AddSeconds(t);if(p.Pages[0].Due(now))p.OnPage(p.Pages[0],page(t).Select(DCa),now);var ask=Flat(p.Pick(new string[0],now));if(ask.Contains(DCa(1)))at.Add(t);p.Answered(ask,new string[0],now);}return at;};
   // A page that moves as with 150 pools an hour: five new ones at each renewal, and requests with empty places.
   Func<int,int[]> others=t=>Enumerable.Range(1000+t/120*5,15).ToArray();
   var plan=new ScanPlan();var asked=run(plan,0,3540,t=>t==0?new[]{1}:others(t));Console.WriteLine("  perguntado em: "+string.Join(" ",asked));Func<int,int> late=listed=>asked.First(t=>t>=listed)-listed;Check(late(300)<=60,"V08: listado aos 300 s, perguntado em "+late(300)+" s");Check(late(600)<=180,"V08, listado aos 600 s, já fora da página: "+late(600)+" s");Check(asked.Count<=24,"e cada vez menos: "+asked.Count);
   Func<bool,DateTime> next=fail=>{var p=new ScanPlan();p.OnPage(p.Pages[0],new[]{DCa(1)},D0);p.Pick(new string[0],D0);p.OnPage(p.Pages[0],others(0).Select(DCa),D0.AddSeconds(120));DateTime at=D0.AddSeconds(300);p.Pick(new string[0],at);if(fail){p.Unanswered(new[]{DCa(1)});at=at.AddSeconds(30);p.Pick(new string[0],at);}return p.Find(DCa(1)).Next.AddSeconds(-(at-D0).TotalSeconds);};
   Check(next(true)==next(false),"V10: um pedido perdido não alonga a espera seguinte");
   // The token left the page for more than an hour and is back with another pool.
   plan=new ScanPlan();run(plan,0,4470,t=>t==0?new[]{1}:others(t));var back=run(plan,4500,6000,t=>t<4620?new[]{1}:others(t));Check(back[0]<=4500+ScanPlan.NewEvery&&back.Count(t=>t>back[0]+ScanPlan.KeepSeconds)>=3,"V11: quem volta tem a sua hora de novo: "+string.Join(" ",back));
   plan=new ScanPlan();plan.OnPage(plan.Pages[0],new[]{DCa(1)},D0);plan.Answered(Flat(plan.Pick(new string[0],D0)),new[]{DCa(1)},D0);plan.Judged(DCa(1),"Alerta critico contrato",true,D0);plan.OnPage(plan.Pages[0],new[]{DCa(1)},D0.AddSeconds(4500));plan.Judged(DCa(1),"Momentum nao confirmado",true,D0.AddSeconds(4501));Check(plan.Find(DCa(1)).Wait==WaitKind.Final,"o defeito do contrato não é esquecido na volta");
   // Liquidity that goes from one pool to another: the row is of the best pool of the token.
   var rows=PublicApi.Pick(new[]{DToken(1,1,D0.AddSeconds(300),0),DToken(1,1,D0.AddSeconds(300),20000,2)});Check(rows.Single().Pair==DPair(2),"V12 e V13: a cotação é a do pool que tem liquidez");
   plan=new ScanPlan();for(int i=0;i<200;i++)plan.OnPage(plan.Pages[0],Enumerable.Range(10000+i*20,20).Select(DCa),D0.AddSeconds(i*2));plan.OnPage(plan.Pages[0],new[]{DCa(1)},D0.AddSeconds(500));Check(Flat(plan.Pick(new string[0],D0.AddSeconds(500))).Contains(DCa(1))&&plan.Count<=ScanPlan.MostCases,"V14: com a memória cheia, sai o mais antigo e entra o novo: "+plan.Count);
   plan=new ScanPlan();plan.OnPage(plan.Pages[0],new[]{DCa(1)},D0);int seen=0;for(int t=0;t<=240;t+=30){var now=D0.AddSeconds(t);if(t==120)plan.OnPage(plan.Pages[0],others(0).Select(DCa),now);var ask=Flat(plan.Pick(new string[0],now));plan.Answered(ask,new[]{DCa(1)},now);if(ask.Contains(DCa(1))){if(t>=100)seen++;plan.Judged(DCa(1),"Volume 5m abaixo de 150",true,now);}}Check(seen>=4,"V16: recusado pelo filtro, é relido a cada ciclo: "+seen);
  }
  // What the empty places are worth, with the queue alone. From the moment the source lists the pool to its first quote.
  static void QueueAlone(){
   foreach(double rate in new[]{20.0,60,170,480}){var x=RunQueue(5,rate,rate<100?6:3,true);var y=RunQueue(5,rate,rate<100?6:3,false);Console.WriteLine("  "+rate+" pools por hora: da lista a cotacao "+x.Mid+" / "+x.P95+" s, "+x.PerMinute.ToString("0.00")+" pedidos/min | sem passar no filtro "+y.Mid+" / "+y.P95+" s, "+y.PerMinute.ToString("0.00"));
    Check(x.Quoted==x.Listed&&y.Quoted==y.Listed,"todo pool que a fonte listou foi cotado, "+rate);Check(x.P95<=100,"p95 em ate 100 s, "+rate+": "+x.P95);Check(x.PerMinute<=3&&y.PerMinute<=3,"o limite de 3 pedidos por minuto e o mesmo, "+rate);}
  }
 }
}
