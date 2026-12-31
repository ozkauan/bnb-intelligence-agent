using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // Lab 44 of Duet, the part about open positions, again with the classes of the program: LimitPause (the pause of today) and ProviderLanes (the option filas_saida).
 // The world is the one of the lab: two hours, three positions in one request every 5 s, a scanner every 30 s, other uses spread over the minute, answers in 0.3 s, and a
 // source that refuses what passes its limit in any 60 seconds. Nothing here comes from the real network.
 public sealed class SeatCase {public string Name;public int Limit,Others,Refusal,Began=1800;public bool Outside;public LaneUse Use=LaneUse.Study;} // Refusal = seconds in which the source refuses everybody. Use = the lane of the other uses. Outside = they are of another program in the same address
 public sealed class SeatRun {
  public int Reads,Answered,Gap,Old,Limited,LimitedExits,OthersAsked,OthersDone,ScanAsked,ScanDone,QueueAsked,Most;
  public double Part{get{return (double)Answered/Reads;}}
 }
 static class SeatLab {
  public const int Seconds=7200;public static readonly int[] Seeds={1,2,3};
  static readonly DateTime Zero=new DateTime(2026,1,5,0,0,0,DateTimeKind.Utc);
  public static readonly SeatCase[] Loads={
   new SeatCase{Name="300 por minuto, 4 outros",Limit=300,Others=4},new SeatCase{Name="60 por minuto, 4 outros",Limit=60,Others=4},new SeatCase{Name="60 por minuto, 20 outros",Limit=60,Others=20},
   new SeatCase{Name="60 por minuto, 30 outros",Limit=60,Others=30},new SeatCase{Name="60 por minuto, 36 outros",Limit=60,Others=36},new SeatCase{Name="300 por minuto, 4 outros, recusa de 60 s",Limit=300,Others=4,Refusal=60},
   // Not in the lab: what the lanes can not see, and a heavier use inside of the program.
   new SeatCase{Name="60 por minuto, 36 outros do scanner",Limit=60,Others=36,Use=LaneUse.Scanner},new SeatCase{Name="60 por minuto, 60 outros do scanner",Limit=60,Others=60,Use=LaneUse.Scanner},
   new SeatCase{Name="60 por minuto, 36 de outro programa",Limit=60,Others=36,Outside=true},new SeatCase{Name="60 por minuto, 50 de outro programa",Limit=60,Others=50,Outside=true},new SeatCase{Name="60 por minuto, 60 de outro programa",Limit=60,Others=60,Outside=true}};
  public static SeatRun Run(SeatCase c,bool scanner,bool queue,bool on,int seed){
   var r=new SeatRun();var luck=new Random(seed);var source=new List<double>();var agent=new Queue<double>();var own=new Queue<double>();var pause=new LimitPause();var lists=new LimitPause();ProviderLanes lanes=null,listLanes=null;int failures=0;
   if(on){lanes=new ProviderLanes(PublicApi.DexPerMinute,PublicApi.DexOrders,PublicApi.DexScanner,PublicApi.DexStudies);lanes.Need(1);listLanes=new ProviderLanes(0);}
   // One request that reaches the source. True = answered.
   Func<double,bool> send=t=>{int n=source.Count(x=>x>t-60&&x<=t);source.Add(t);if(source.Count>400)source.RemoveRange(0,200);r.Most=Math.Max(r.Most,n+1);return !(c.Refusal>0&&t>=c.Began&&t<c.Began+c.Refusal)&&n<c.Limit;};
   // The gate of the program. Null = it did not ask.
   Func<double,LaneUse,bool,bool?> ask=(t,use,list)=>{
    var now=Zero.AddSeconds(t);var p=list?lists:pause;var l=list?listLanes:lanes;if(l==null?!p.Ready(now):l.Take(use,now)!=null)return null;agent.Enqueue(t);bool ok=send(t);var end=now.AddSeconds(.3);if(ok)p.Ok();else{p.Hit(end,0);r.Limited++;}if(l!=null)l.Done(use,end,!ok);return ok;};
   double next=0,gate=-1000,memory=-1000;int last=0,seen=0;
   for(int s=0;s<Seconds;s++){
    if(s%5==2){r.Reads++;var got=ask(s,LaneUse.Exit,false);if(got==true){r.Answered++;r.Gap=Math.Max(r.Gap,s-last);last=s;failures=0;}else{failures++;if(got==false)r.LimitedExits++;}}
    if(s>=5){seen=last;if(s-seen>15)r.Old++;}
    if(s*c.Others/60!=(s-1)*c.Others/60){r.OthersAsked++;if(c.Outside){if(send(s))r.OthersDone++;}else if(ask(s,c.Use,false)==true)r.OthersDone++;}
    if(scanner&&s>=next){double t=s+luck.NextDouble()*.2;next=s+30;
     // The two pages of GeckoTerminal come first and take 0.6 s when they are really downloaded, by the 90 s and 120 s of today. So the cycles do not fit exactly in the minute.
     if(t-gate>90){if(t-memory>120){memory=t;t+=.6;}gate=t;}
     for(int i=0;i<5;i++){r.ScanAsked++;var got=ask(t,LaneUse.Scanner,i<2);if(got==true)r.ScanDone++;if(got.HasValue)t+=.3;}}
    // The queue of the candidate, with its own budget (src/201) and with the ten minutes of silence after a limit (src/84).
    if(queue&&s%20==10){
     double t=s+.5;var now=Zero.AddSeconds(t);while(agent.Count>0&&t-agent.Peek()>=60)agent.Dequeue();while(own.Count>0&&t-own.Peek()>=60)own.Dequeue();int free=60-Math.Max(24,agent.Count),room=free<=0?0:Math.Max(1,(int)(free/3*.5));
     bool pressed=pause.Until!=DateTime.MinValue&&now<pause.Until.AddMinutes(SpareQuota.TroubleMinutes);if(!pressed&&failures==0&&own.Count<room&&(lanes==null||lanes.Refusal(LaneUse.Network,now)==null)){own.Enqueue(t);r.QueueAsked++;if(lanes!=null)lanes.Outside(LaneUse.Network,now);if(!send(t))r.Limited++;}}
   }
   r.Gap=Math.Max(r.Gap,Seconds-last);return r;
  }
  public static SeatRun Sum(SeatCase c,bool scanner,bool queue,bool on){
   var all=Seeds.Select(x=>Run(c,scanner,queue,on,x)).ToArray();return new SeatRun{Reads=all.Sum(x=>x.Reads),Answered=all.Sum(x=>x.Answered),Gap=all.Max(x=>x.Gap),Old=all.Sum(x=>x.Old),Limited=all.Sum(x=>x.Limited),LimitedExits=all.Sum(x=>x.LimitedExits),OthersAsked=all.Sum(x=>x.OthersAsked),OthersDone=all.Sum(x=>x.OthersDone),ScanAsked=all.Sum(x=>x.ScanAsked),ScanDone=all.Sum(x=>x.ScanDone),QueueAsked=all.Sum(x=>x.QueueAsked),Most=all.Max(x=>x.Most)};
  }
  // The same refusal, without a stated wait, beginning at 30 different seconds: one start alone says little, because the result depends on where the next question falls.
  public static double[] Refused(int seconds,bool on){
   var all=Enumerable.Range(0,30).Select(i=>Run(new SeatCase{Limit=300,Others=4,Refusal=seconds,Began=1800+i},true,false,on,1)).ToArray();return new[]{all.Average(x=>(double)x.Gap),all.Max(x=>x.Gap),all.Average(x=>(double)x.LimitedExits)};
  }
  public static void Report(string folder){
   Func<double,string> f=v=>v.ToString("0.0000",CultureInfo.InvariantCulture);
   using(var w=new StreamWriter(Path.Combine(folder,"recusa-a-todos.csv"),false,new UTF8Encoding(true))){
    w.WriteLine("recusa_s,filas_saida,maior_intervalo_medio_s,maior_intervalo_s,http_429_das_saidas_medio");foreach(int x in new[]{15,30,60,120,300,600})foreach(bool on in new[]{false,true})w.WriteLine(x+","+(on?"ligada":"desligada")+","+string.Join(",",Refused(x,on).Select(v=>v.ToString("0.0",CultureInfo.InvariantCulture))));
   }
   using(var w=new StreamWriter(Path.Combine(folder,"posicoes-abertas.csv"),false,new UTF8Encoding(true))){
    w.WriteLine("caso,scanner,filas_saida,leituras,com_resposta,tempo_com_cotacao_velha,maior_intervalo_s,http_429,http_429_das_saidas,outros_atendidos,scanner_atendido,consultas_da_fila,maior_uso_em_60_s");
    foreach(var c in Loads)foreach(var arm in new[]{new{n="nenhum",s=false,q=false},new{n="atual",s=true,q=false},new{n="fila sozinha",s=false,q=true},new{n="atual + fila",s=true,q=true}})foreach(bool on in new[]{false,true}){
     var r=Sum(c,arm.s,arm.q,on);w.WriteLine("\""+c.Name+"\","+arm.n+","+(on?"ligada":"desligada")+","+string.Join(",",r.Reads,f(r.Part),f(r.Old/(Seeds.Length*7195.0)),r.Gap,r.Limited,r.LimitedExits,f((double)r.OthersDone/Math.Max(1,r.OthersAsked)),r.ScanAsked==0?"":f((double)r.ScanDone/r.ScanAsked),r.QueueAsked,r.Most));}
   }
  }
 }

 public partial class MainForm {
  // The numbers that the lab read in the code or ran in its translation, asked to the program itself.
  static void LaneLab44(FakeNet net,MainForm f,FakePool pool){
   Func<Func<DateTime,bool>,DateTime,int> lasts=(held,from)=>{int s=0;while(s<5000&&held(from.AddSeconds(s)))s++;return s;};Func<int,int,bool> near=(got,want)=>Math.Abs(got-want)<=2;
   Action scanner=()=>NoAnswer(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.Lookup(CA)));Func<Action,DateTime> refused=ask=>{int hits=DexHits(net);Limited429(net,null,ask);Check(DexHits(net)==hits+1,"um unico 429");return DateTime.UtcNow;};
   // Off: one refusal without a stated time stops the engine for 10 s, and the queue of the study for the ten minutes after it.
   PublicApi.ResetLimits();var now=refused(scanner);Check(near(lasts(PublicApi.DexPaused,now),10)&&near(lasts(PublicApi.ExitsPaused,now),10),"desligada: o agente para 10 s, com as saidas");Check(near(lasts(PublicApi.Pressed,now),610),"desligada: a fila do estudo para 610 s: "+lasts(PublicApi.Pressed,now));
   // On: the exits do not stop, the scanner stops for 30 s, and the queue of the study keeps the same 610 s.
   LaneOn();now=refused(scanner);var l=DexLanes();Check(lasts(PublicApi.ExitsPaused,now)==0&&near((int)(l.Until(LaneUse.Scanner)-now).TotalSeconds,30),"ligada: as saidas seguem, o scanner espera 30 s");Check(near(lasts(PublicApi.Pressed,now),610),"ligada: a fila do estudo continua parada 610 s: "+lasts(PublicApi.Pressed,now));
   PublicApi.ResetLimits();now=refused(f.Pass);l=DexLanes();Check(near(lasts(PublicApi.ExitsPaused,now),5)&&near((int)(l.Until(LaneUse.Scanner)-now).TotalSeconds,30)&&near(lasts(PublicApi.Pressed,now),610),"ligada, 429 as saidas: 5 s para elas e 30 s para os outros");EngineLab.Use(null);PublicApi.ResetLimits();
   var web=SpareWeb.Sources.Single(x=>x.Host=="api.dexscreener.com");Check(SpareQuota.Assumed==60&&SpareQuota.Reserve==24&&SpareQuota.TroubleMinutes==10&&web.PerMinute==60&&web.Reserve==24&&PublicApi.DexPerMinute==60,"as cotas sao as do laboratorio");

   // The open positions. With room left nobody loses an answer, with the option off or on.
   Func<string,SeatCase> load=name=>SeatLab.Loads.Single(x=>x.Name==name);foreach(var name in new[]{"300 por minuto, 4 outros","60 por minuto, 4 outros","60 por minuto, 20 outros","60 por minuto, 30 outros"})foreach(bool on in new[]{false,true}){var r=SeatLab.Sum(load(name),true,true,on);Check(r.Reads==4320&&r.Answered==r.Reads&&r.Gap==5&&r.Limited==0,name+": nenhuma leitura perdida");}
   // At the limit: the lab found 97.69% with 50 refusals and 97.41% with 69. The seconds of the cycles are not the same here, so the numbers are near and not equal.
   var full=load("60 por minuto, 36 outros");var none=SeatLab.Sum(full,false,false,false);var off=SeatLab.Sum(full,true,false,false);var both=SeatLab.Sum(full,true,true,false);
   Check(none.Part==1&&off.Part>.95&&off.Part<.99&&off.Limited>30&&off.Gap==15&&off.LimitedExits==0,"no limite, sem as filas: as recusas sao dos outros e as saidas pagam: "+off.Part+" "+off.Limited);Check(both.Limited>off.Limited&&both.Part<off.Part,"a fila do estudo piora um pouco");
   foreach(var use in new[]{"60 por minuto, 36 outros","60 por minuto, 36 outros do scanner","60 por minuto, 60 outros do scanner"}){var r=SeatLab.Sum(load(use),true,true,true);Check(r.Part==1&&r.Gap==5&&r.Limited==0&&r.Most<=60&&r.OthersDone<r.OthersAsked,use+", com as filas: toda leitura tem resposta, e quem espera sao os outros");}
   // A refusal to everybody: the numbers of the lab, and what the lanes do not solve.
   var wall=load("300 por minuto, 4 outros, recusa de 60 s");off=SeatLab.Sum(wall,true,false,false);Check(off.Answered==4272&&off.Gap==85&&off.Limited==15,"recusa de 60 s a todos: igual ao laboratorio: "+off.Answered+" "+off.Gap+" "+off.Limited);var lanes=SeatLab.Sum(wall,true,false,true);Check(lanes.Part<1&&lanes.Gap>60,"as filas nao respondem pela fonte: "+lanes.Gap);
   Check(SeatLab.Refused(30,true)[0]>SeatLab.Refused(30,false)[0]&&SeatLab.Refused(300,true)[0]<SeatLab.Refused(300,false)[0],"recusa curta sem prazo: as filas voltam um pouco depois; longa: antes");
   // Another program in the same address is not in the count of the lanes.
   var other=load("60 por minuto, 50 de outro programa");off=SeatLab.Sum(other,true,false,false);lanes=SeatLab.Sum(other,true,false,true);Check(lanes.Part<1&&lanes.Part>off.Part&&lanes.Most>60,"uso de fora: melhora e nao resolve: "+off.Part+" "+lanes.Part);
  }
 }
}
