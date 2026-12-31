using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // How long a real fall takes to reach the exit rule when the sources fail, with the rhythm of the program: the monitor asks every 5 s, the scanner every 30 s in
 // pieces of 30 contracts, and both share one pause. The market, the ledger of quotes and the exit rule are the ones of the program. Everything is simulated.
 public enum FeedPolicy {Atual,Filas,FilasCadeia,FilaUnica}
 public sealed class FeedCase {
  public string Name;public int Networks=1,Tokens=100; // Tokens = candidates of each network
  public double Timeouts; // the part of the requests that never come back
  public double Ban;public double? Retry;public bool Everyone; // HTTP 429 to the scanner. Everyone = the source refuses the monitor too while it lasts
  public double Outage;public bool ChainToo;public double Invalid,Frozen,Relapse; // Invalid = part of the answers that come with no use inside. Frozen = seconds of the fall in which the source repeats itself. Relapse = seconds of 429 to everybody when the outage ends
  public int Limit; // Limit = requests a minute that the source accepts from this address. 0 = not reached
  public double Extra{get{return Math.Max(Outage,Math.Max(Ban,Retry??0))+Relapse;}}
 }
 public sealed class FeedResult {public double? Cross,Sold;public double Blind,Watched;public bool False;public int Dex,Chain,Refused;public List<float> Heard,Content; // seconds since the last usable answer, and since the moment that its content was true, once a second
  public double? Delay{get{return Cross.HasValue&&Sold.HasValue&&!False?(double?)Math.Max(0,Sold.Value-Cross.Value):null;}}}
 static class QuoteLab {
  public const double Answer=.17,TimeoutSeconds=12,ExitTimeout=4,Pass=5.02,Scan=30.3;
  public static readonly FeedCase[] Cases={
   new FeedCase{Name="Sem falhas"},
   new FeedCase{Name="30% das consultas sem resposta",Timeouts=.3},
   new FeedCase{Name="429 ao scanner, sem prazo",Ban=45},
   new FeedCase{Name="429 ao scanner, espere 60 s",Retry=60},
   new FeedCase{Name="429 ao scanner, espere 300 s",Retry=300},
   new FeedCase{Name="429 a todos, espere 300 s",Retry=300,Everyone=true},
   new FeedCase{Name="429 a todos, espere 900 s",Retry=900,Everyone=true},
   new FeedCase{Name="Fonte fora do ar por 120 s",Outage=120},
   new FeedCase{Name="Fonte fora do ar por 600 s",Outage=600},
   new FeedCase{Name="Fonte e BNB Chain fora do ar por 120 s",Outage=120,ChainToo=true},
   new FeedCase{Name="30% das respostas inválidas",Invalid=.3},
   new FeedCase{Name="Conteúdo congelado por 120 s",Frozen=120},
   new FeedCase{Name="429 ao scanner por 300 s e 30% sem resposta",Retry=300,Timeouts=.3},
   new FeedCase{Name="429 ao scanner por 300 s, 15% sem resposta e 15% inválidas",Retry=300,Timeouts=.15,Invalid=.15},
   new FeedCase{Name="Fonte fora do ar por 120 s e 429 a todos na volta, espere 60 s",Outage=120,Relapse=60},
   new FeedCase{Name="Três redes, 300 candidatos cada, cota de 60 por minuto",Networks=3,Tokens=300,Limit=60}};
  // The arrangement that study 27 of Duet may have had: one queue for everything, one contract in each request, and the position in its turn. The files of that study are not available.
  public static readonly FeedCase[] Shared={new FeedCase{Name="Uma rede, sem falhas"},new FeedCase{Name="Uma rede, 30% sem resposta",Timeouts=.3},new FeedCase{Name="Três redes, sem falhas",Networks=3},new FeedCase{Name="Três redes, 30% sem resposta",Networks=3,Timeouts=.3}};
  public static string Label(FeedPolicy p){return p==FeedPolicy.Atual?"Agente atual":p==FeedPolicy.Filas?"Filas com prioridade":p==FeedPolicy.FilasCadeia?"Filas e BNB Chain":"Fila única sem prioridade";}
  sealed class Agenda {readonly SortedDictionary<double,Queue<Action>> all=new SortedDictionary<double,Queue<Action>>();public void At(double t,Action a){Queue<Action> q;if(!all.TryGetValue(t,out q))all[t]=q=new Queue<Action>();q.Enqueue(a);}public double Next{get{return all.Count==0?double.MaxValue:all.First().Key;}}public void Step(){var f=all.First();var a=f.Value.Dequeue();if(f.Value.Count==0)all.Remove(f.Key);a();}}

  // calm = the same failures without any fall, to measure the age of the price in the same seconds for every policy.
  public static FeedResult Run(FeedCase c,FeedPolicy policy,int seed,bool calm=false){
   var market=new FallCase{Depth=calm?0:50,Seconds=10,Frozen=c.Frozen,Hold=c.Extra+(policy==FeedPolicy.FilaUnica?4000:400)};var w=new FallWorld(market,seed);var luck=new Random(seed*104729+7);var r=new FeedResult();var twin=new GuardTwin(FallLab.Held(false));var fresh=new GuardTwin(FallLab.Held(false));var ledger=new QuoteLedger();var plan=new Agenda();double usable=0;
   Func<double,bool> crossing=t=>fresh.Crossing(FallLab.Rules,w.Price(t),w.Liquidity(t),FallLab.Tax)!=null;for(double t=w.Start;t<w.Horizon;t+=.1)if(crossing(t)){r.Cross=t;break;}
   // The failure begins before the fall, at any moment from which it still reaches it.
   double began=Math.Max(5,w.Start-luck.NextDouble()*c.Extra),ends=began+c.Extra;if(c.Extra==0)began=double.MaxValue;double down=ends-c.Relapse,origin=0;double seenTo=c.Extra>0?began:60,seenEnd=c.Extra>0?Math.Min(ends+60,w.Horizon):w.Horizon;if(calm){r.Heard=new List<float>();r.Content=new List<float>();}
   Action<double> sample=t=>{if(!calm)return;for(;seenTo<Math.Min(t,seenEnd);seenTo++){r.Heard.Add((float)(seenTo-usable));r.Content.Add((float)(seenTo-origin));}};bool banned=false,over=false;Token used=null;double pause=0;int hits=0;var recent=new Queue<double>();
   var lanes=new ProviderLanes(PublicApi.DexPerMinute,PublicApi.DexOrders,PublicApi.DexScanner,PublicApi.DexStudies);lanes.Need(1);Func<double,DateTime> clock=t=>FallWorld.Zero.AddSeconds(t);
   Action<double,double> price=(t,from)=>{sample(t);origin=from;r.Blind+=Math.Max(0,t-Math.Max(usable+15,60));usable=t;};
   Action<double,string> sold=(t,why)=>{r.Sold=t;r.False=!r.Cross.HasValue||t<r.Cross||!crossing(t)&&!crossing(t-20);over=true;};
   Action<double> decide=t=>{if(over||used==null||used.Frozen||t-(used.Seen-FallWorld.Zero).TotalSeconds>15)return;var why=twin.Take(FallLab.Rules,used.Price.Value,used.Liquidity,FallLab.Tax,clock(t));if(why!=null)sold(t,why);};
   Action<double,string> hear=(t,address)=>{var q=w.Dex(address,t);if(q==null)return;ledger.See(q);if(QuoteLedger.Refused(q))return;used=q;price(t,w.Origin);};
   // One request that leaves now. 0 = answered, 1 = no answer, 2 = refused with 429. The seconds that it takes come out.
   Func<double,bool,double,Tuple<int,double,double?>> ask=(t,scanner,patience)=>{
    r.Dex++;while(recent.Count>0&&t-recent.Peek()>=60)recent.Dequeue();recent.Enqueue(t);if(c.Limit>0&&recent.Count>c.Limit){r.Refused++;return Tuple.Create(2,Answer,(double?)null);}
    if(c.Relapse>0&&t>=down&&t<ends){r.Refused++;return Tuple.Create(2,Answer,(double?)Math.Max(1,ends-t));}if(c.Outage>0&&t>=began&&t<down)return Tuple.Create(1,patience,(double?)null);if(luck.NextDouble()<c.Timeouts)return Tuple.Create(1,patience,(double?)null);
    if((c.Ban>0||c.Retry>0)&&t>=began&&t<ends&&(c.Everyone||scanner&&!banned||scanner&&c.Ban>0)){banned=true;r.Refused++;return Tuple.Create(2,Answer,c.Retry.HasValue?(double?)Math.Max(1,ends-t):null);}
    return Tuple.Create(c.Invalid>0&&luck.NextDouble()<c.Invalid?3:0,Answer,(double?)null);};
   bool own=policy==FeedPolicy.Filas||policy==FeedPolicy.FilasCadeia;
   // The pause that the program has today, by the rule of LimitPause.
   Func<double,LaneUse,bool> may=(t,use)=>own?lanes.Take(use,clock(t))==null:t>=pause;
   Action<double,LaneUse,Tuple<int,double,double?>> back=(t,use,x)=>{if(own){lanes.Done(use,clock(t),x.Item1==2,x.Item3);return;}if(x.Item1==2){if(t>=pause)hits++;pause=Math.Max(pause,t+(x.Item3??Math.Min(120,10*Math.Pow(2,Math.Min(4,hits-1)))));}else if(x.Item1==0&&t>=pause)hits=0;};
   Func<int,double,ChainReading> chain=(n,t)=>{r.Chain++;if(c.ChainToo&&t>=began&&t<down)return new ChainReading{Issue="sem resposta",Ms=4000};return w.Chain(n,t);};
   // Only when the source gave no usable price for eight seconds. Two nodes have to say the same.
   Action<double> onChain=t=>{if(policy!=FeedPolicy.FilasCadeia||over||t-usable<8)return;var one=chain(0,t);t+=one.Ms/1000;if(!one.Ok)return;double read=t;plan.At(t,()=>price(read,read-.5));if(twin.Crossing(FallLab.Rules,one.Price.Value,one.Liquidity,FallLab.Tax)==null)return;var two=chain(1,t);double end=t+two.Ms/1000;if(!two.Ok||twin.Crossing(FallLab.Rules,two.Price.Value,two.Liquidity,FallLab.Tax)==null)return;plan.At(end,()=>{if(!over)sold(end,"BNB Chain");});};
   if(policy==FeedPolicy.FilaUnica){
    int all=c.Tokens*c.Networks,place=luck.Next(all);Action<double,int> turn=null;turn=(t,i)=>{if(over)return;var x=ask(t,true,TimeoutSeconds);double end=t+x.Item2;plan.At(end,()=>{if(i==place&&x.Item1==0){hear(end,"monitor");decide(end);}double next=end;if(i==all-1)next=Math.Max(end,t-(i*Answer)+Scan);turn(next,(i+1)%all);});};plan.At(0,()=>turn(0,0));
   }else{
    bool busy=false;Action<double> pass=null;pass=t=>{
     if(over)return;plan.At(t+Pass,()=>pass(t+Pass));if(busy)return;if(!may(t,LaneUse.Exit)){decide(t);onChain(t);return;}
     busy=true;var x=ask(t,false,own?ExitTimeout:TimeoutSeconds);double end=t+x.Item2;plan.At(end,()=>{busy=false;back(end,LaneUse.Exit,x);if(x.Item1==0)hear(end,"monitor");decide(end);if(x.Item1!=0)onChain(end);});};
    plan.At(w.MonitorPhase,()=>pass(w.MonitorPhase));int cycle=0;
    for(int n=0;n<c.Networks;n++){int network=n;bool scanning=false;int pieces=(c.Tokens+29)/30;Action<double> scan=null;Action<double,int,int> piece=null;double phase=(w.ScanPhase+network*7)%Scan;var use=network==0?LaneUse.Scanner:LaneUse.Network;
     piece=(t,i,id)=>{if(over)return;if(i==pieces){scanning=false;return;}if(!may(t,use)){plan.At(t,()=>piece(t,i+1,id));return;}var x=ask(t,true,TimeoutSeconds);double end=t+x.Item2;plan.At(end,()=>{back(end,use,x);if(x.Item1==0&&network==0&&i==seed%pieces){hear(end,"scanner"+id);decide(end);}piece(end,i+1,id);});};
     scan=t=>{if(over)return;plan.At(t+Scan,()=>scan(t+Scan));if(scanning)return;scanning=true;int id=++cycle;piece(t,0,id);};plan.At(phase,()=>scan(phase));}
   }
   while(!over&&plan.Next<w.Horizon)plan.Step();sample(w.Horizon);double last=over?r.Sold.Value:w.Horizon;r.Blind+=Math.Max(0,last-Math.Max(usable+15,60));r.Watched=Math.Max(1,last-60);return r;
  }
  public static FeedResult[] Many(FeedCase c,FeedPolicy p,int count,bool calm=false){var x=new FeedResult[count];Parallel.For(0,count,i=>x[i]=Run(c,p,i+1,calm));return x;}
  public static LatencyBook.Row Ages(FeedResult[] x,bool content){var all=x.SelectMany(r=>content?r.Content:r.Heard).ToArray();return LatencyBook.Of("",all,all.Length);}
  public static double Late(FeedResult[] x,double part){return FallLab.Pc(x.Where(r=>r.Delay.HasValue).Select(r=>r.Delay.Value),part);}
  public static void Report(string folder,int seeds){
   Directory.CreateDirectory(folder);SeatLab.Report(folder);Func<double,string> f=v=>double.IsNaN(v)?"":v.ToString("0.0",CultureInfo.InvariantCulture);
   using(var w=new StreamWriter(Path.Combine(folder,"cotacoes-falhas.csv"),false,new UTF8Encoding(true))){
    w.WriteLine("falha,politica,simulacoes,atraso_p50_s,atraso_p95_s,atraso_p99_s,atraso_max_s,sem_venda,vendas_falsas,sem_preco_medio_s,sem_preco_pct,consultas_por_minuto,recusas_429,leituras_da_cadeia,sem_ouvir_p50_s,sem_ouvir_p95_s,sem_ouvir_p99_s,idade_conteudo_p50_s,idade_conteudo_p95_s,idade_conteudo_p99_s");
    Action<FeedCase,FeedPolicy> row=(c,p)=>{var x=Many(c,p,seeds);var quiet=Many(c,p,Math.Max(20,seeds/5),true);var heard=Ages(quiet,false);var content=Ages(quiet,true);w.WriteLine("\""+c.Name+"\","+Label(p)+","+string.Join(",",x.Length,f(Late(x,.5)),f(Late(x,.95)),f(Late(x,.99)),f(Late(x,1)),x.Count(r=>r.Cross.HasValue&&!r.Sold.HasValue),x.Count(r=>r.False),f(x.Average(r=>r.Blind)),f(100*x.Sum(r=>r.Blind)/x.Sum(r=>r.Watched)),f(x.Average(r=>r.Dex/(r.Watched+60)*60)),f(x.Average(r=>(double)r.Refused)),f(x.Average(r=>(double)r.Chain)),f(heard.P50.Value),f(heard.P95.Value),f(heard.P99.Value),f(content.P50.Value),f(content.P95.Value),f(content.P99.Value)));w.Flush();};
    foreach(var c in Cases)foreach(var p in new[]{FeedPolicy.Atual,FeedPolicy.Filas,FeedPolicy.FilasCadeia})row(c,p);foreach(var c in Shared)row(c,FeedPolicy.FilaUnica);
   }
  }
 }
}
