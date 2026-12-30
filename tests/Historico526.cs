// Historico permanente, validacao por coorte, exportacoes, auditorias e importacao. Tudo aqui e ficticio e roda em pastas temporarias.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The counting of build 525 (0120187), copied without changes. It is the evidence behind the equivalence written in src/40-Compatibilidade.cs.
 sealed class Counting525 {
  public readonly StabilityData Data=new StabilityData();bool begun;readonly string build="525";
  StabilityHour At(DateTime now){var key=new DateTime(now.Year,now.Month,now.Day,now.Hour,0,0,DateTimeKind.Utc);var h=Data.Hours.FirstOrDefault(x=>x.Hour.ToUniversalTime()==key);if(h==null){h=new StabilityHour{Hour=key};Data.Hours.Add(h);if(Data.Hours.Count>StabilityLog.Keep)Data.Hours.RemoveAt(0);}return h;}
  public void Beat(DateTime now,ServiceState services=null){
   var h=At(now);var before=Data.LastBeat.ToUniversalTime();bool first=Data.LastBeat==DateTime.MinValue;double silence=first?0:(now-before).TotalSeconds;Breach cut=null;if(!h.Builds.Contains(build))h.Builds.Add(build);
   if(!begun){begun=true;cut=new Breach("programa reiniciado");if(!first){h.Restarts++;h.Interruptions++;h.LostSeconds+=Math.Max(0,silence);}Data.StreakStart=now;}
   else if(silence<0||silence>StabilityLog.Gap.TotalSeconds){cut=new Breach(silence<0?"relógio do computador voltou":"programa sem registro por mais de 90 s",Math.Ceiling(Math.Abs(silence)).ToString(CultureInfo.InvariantCulture)+" s");h.Interruptions++;h.LostSeconds+=Math.Max(0,silence);Data.StreakStart=now;}else h.UpSeconds+=silence;
   Data.LastBeat=now;if(cut!=null)Stop(now,cut);if(services==null)return;var problem=services.Problem(now);if(problem!=null){Stop(now,problem);return;}
   if(Data.Run==null)Data.Run=new ValidationRun{Build=build,Start=now,End=now};else{Data.Run.End=now;h.ValidSeconds+=silence;Data.Run.Totals.ValidSeconds+=silence;Data.Run.Totals.UpSeconds+=silence;}
  }
  public void Note(DateTime now,Breach why){if(!begun||why==null)return;Stop(now,why);}
  void Stop(DateTime now,Breach why){
   var r=Data.Run;if(r==null)return;Data.Run=null;var stop=new ValidationStop{When=now,Build=r.Build,Reason=why.Reason,Detail=why.Detail,Hours=r.Length.TotalHours};r.Stop=stop.Text;Data.Stops.Add(stop);if(Data.Stops.Count>200)Data.Stops.RemoveAt(0);
   var best=Data.Runs.FirstOrDefault(x=>x.Build==r.Build);if(best==null||best.Length<r.Length){if(best!=null)Data.Runs.Remove(best);Data.Runs.Add(r);if(Data.Runs.Count>20)Data.Runs.RemoveAt(0);}
  }
 }

 public partial class MainForm {
  static Dictionary<string,Action> History526(){return new Dictionary<string,Action>{{"526 retomada reaberta",HeldReopened},{"526 dois indicadores",TwoAnswers},{"526 horas divididas",SplitHours},{"526 espaco e cobertura",SpaceAlerts},{"526 entrega das exportacoes",Deliveries},{"526 refazer com identidade",RedoProof},{"526 controle perdido",LostControl},{"526 historico arquivo",HistoryFiles},{"526 historico falhas",HistoryFailures},{"526 contagem igual a da 525",CountingEqual},{"526 validacao e atualizacoes",CohortTimes},{"526 marcadores e operacoes",HistoryMarks},{"526 exportacoes e auditorias",HistoryExports},{"526 importacao",HistoryImports},{"526 tela do historico",HistoryScreen},{"526 desempenho",HistorySpeed}};}
  static readonly DateTime T526=new DateTime(2026,1,5,10,0,0,DateTimeKind.Utc);
  static HistoryEvent Fact(int i,string type=History.Hour,string build="1"){return new HistoryEvent{Id="id"+i,Type=type,At=History.Text(T526.AddMinutes(i)),Run=new RunContext{Build=build,Engine="V1",Session="s",Config="c",Cohort="k"+build},Data=new Dictionary<string,object>{{"n",i},{"texto","linha \"com\" acentuação, e\nquebra"}}};}
  static HistoryStore Store(string dir,DateTime? now=null){var s=new HistoryStore(dir);if(now.HasValue)s.Clock=()=>now.Value;return s;}
  static void HistoryFiles(){
   string dir=Path.Combine(NewFolder(),"h");var s=Store(dir,T526);for(int i=0;i<1200;i++)s.Add(Fact(i,i%3==0?History.Operation:History.Hour,i<600?"1":"2"));Check(s.Flush(),"gravado");Check(s.Rows==1200&&s.LastSeq==1200&&s.Issue==null,"todas as linhas");
   var all=s.Read().ToArray();Check(all.Select(e=>e.Seq).SequenceEqual(Enumerable.Range(1,1200).Select(i=>(long)i))&&all[7].Text("texto")=="linha \"com\" acentuação, e\nquebra","leitura na ordem e sem perda");
   s.Add(Fact(5));s.Add(Fact(5));s.Flush();Check(s.Rows==1200&&s.Repeated==2,"o mesmo fato entra uma vez");
   Check(s.Read(new HistoryFilter{Types=new[]{History.Operation},Build="2"}).Count()==200&&s.Read(new HistoryFilter{From=T526.AddMinutes(10),To=T526.AddMinutes(20)}).Count()==10&&s.Read(null,null,1190).Count()==10&&!s.Read(new HistoryFilter{Build="9"}).Any(),"filtros");
   // A cut sees everything given before it and nothing after it, also while more is being written.
   var cut=s.Mark();for(int i=2000;i<2100;i++)s.Add(Fact(i));Check(cut.Ready()&&s.Read(null,cut).Count()==1200,"corte nao ve o que veio depois");s.Flush();
   var again=Store(dir,T526);Check(again.Flush()&&again.Rows==1300&&again.Problems.Length==0,"reinicio confere e continua: "+again.Rows+" de "+s.Rows+", "+s.Issue+", "+again.Issue+", "+string.Join("; ",again.Problems));again.Add(Fact(3));again.Add(Fact(3000));again.Flush();Check(again.Rows==1301&&again.LastSeq==1301,"a sequencia continua");
   // Next month: another file, and the closed one is compressed on the next start. A clock that goes back does not reopen it.
   var feb=Store(dir,T526.AddMonths(1));feb.Add(Fact(4000));feb.Flush();Check(Directory.GetFiles(dir,"*.jsonl").Length==2,"um arquivo por mes");var back=Store(dir,T526.AddMonths(-3));back.Add(Fact(4001));back.Flush();Check(Directory.GetFiles(dir,"*.jsonl").Length==1&&Directory.GetFiles(dir,"*.gz").Length==1,"mes fechado compactado, relogio atrasado nao volta ao mes antigo");
   Check(back.Read().Count()==1303&&back.Read(null,null,1300).Count()==3&&back.Problems.Length==0,"leitura junta compactado e aberto");
   string copy=Path.Combine(dir,"copias","x");back.Backup(copy);var restored=Store(copy,T526.AddMonths(2));Check(restored.Read().Count()==1303&&restored.Problems.Length==0,"a copia de seguranca e um historico inteiro");
   string csv=Path.Combine(dir,"t.csv");int n=back.Csv(csv,back.Mark(),0,DateTime.MaxValue);var rows=CsvFile.Rows(new StringReader(File.ReadAllText(csv))).ToArray();Check(n==1303&&rows.Length==1304,"tabela para o pacote");var row=rows[0].Select((h,i)=>new{h,i}).ToDictionary(x=>x.h,x=>rows[8][x.i]);var e2=HistoryStore.FromRow(row,new JavaScriptSerializer());Check(e2.Id==all[7].Id&&e2.At==all[7].At&&e2.Run.Cohort==all[7].Run.Cohort&&e2.Number("n")==all[7].Number("n"),"a tabela volta a ser evento");
   // Many tasks at the same time.
   var many=Store(Path.Combine(dir,"varios"),T526);var tasks=Enumerable.Range(0,8).Select(k=>System.Threading.Tasks.Task.Run(()=>{for(int i=0;i<250;i++)many.Add(Fact(k*1000+i));})).ToArray();System.Threading.Tasks.Task.WaitAll(tasks);Check(many.Flush()&&many.Rows==2000&&Store(Path.Combine(dir,"varios"),T526).Read().Count()==2000,"oito tarefas ao mesmo tempo");
   Directory.Delete(Path.GetDirectoryName(dir),true);
  }
  static void HistoryFailures(){
   // Another program holds the file for a moment, and then for longer than the short attempts: nothing is lost, and who waits for the writing is answered without a new event.
   string held=Path.Combine(NewFolder(),"h");var busy=Store(held,T526);busy.Add(Fact(1));Check(busy.Flush(),"antes");string own=Directory.GetFiles(held,"*.jsonl").Single();
   foreach(int ms in new[]{300,2500}){var hold=new FileStream(own,FileMode.Open,FileAccess.Read,FileShare.Read);busy.Add(Fact(ms));System.Threading.Tasks.Task.Delay(ms).ContinueWith(x=>hold.Dispose());bool ok=busy.Flush(30000);Check(ok&&busy.Issue==null&&busy.Read().Count()==(ms==300?2:3),"arquivo preso por "+ms+" ms");}
   string root=NewFolder(),dir=Path.Combine(root,"h");var s=Store(dir,T526);for(int i=0;i<50;i++)s.Add(Fact(i));s.Flush();string f=Directory.GetFiles(dir,"*.jsonl").Single();byte[] good=File.ReadAllBytes(f);
   // Power loss: at every kind of cut inside the last line the earlier ones stay, the rest is kept aside and the journal goes on.
   int start=Array.LastIndexOf(good,(byte)'\n',good.Length-2)+1;foreach(int keep in new[]{start+1,start+20,(start+good.Length)/2,good.Length-1}){
    string d=Path.Combine(root,"corte"+keep);Directory.CreateDirectory(d);File.WriteAllBytes(Path.Combine(d,Path.GetFileName(f)),good.Take(keep).ToArray());var x=Store(d,T526);x.Add(Fact(900));Check(x.Flush()&&x.Read().Count()==50&&x.Problems.Length==1&&x.Problems[0].Contains("incompleta")&&Directory.GetFiles(d,"*.sobra-*").Length==1,"linha cortada em "+keep);
    var y=Store(d,T526);Check(y.Read().Count()==50&&y.Problems.Length==0,"depois disso o arquivo esta inteiro");}
   // A line changed by hand, one taken away and rubbish in the middle: each one is found, and none stops the reading of the others.
   var lines=Encoding.UTF8.GetString(good).Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);Func<string,IEnumerable<string>,HistoryStore> with=(name,text)=>{string d=Path.Combine(root,name);Directory.CreateDirectory(d);File.WriteAllText(Path.Combine(d,Path.GetFileName(f)),string.Join("\n",text)+"\n",new UTF8Encoding(false));return Store(d,T526);};
   var changed=with("alterado",lines.Select((l,i)=>i==10?l.Replace("\"n\":10","\"n\":99"):l));Check(changed.Read().Count()==49&&changed.Problems.Any(p=>p.Contains("alteradas")),"linha alterada: "+string.Join("; ",changed.Problems));
   var missing=with("faltando",lines.Where((l,i)=>i!=10));Check(missing.Read().Count()==49&&missing.Problems.Any(p=>p.Contains("faltam")),"linha retirada");var junk=with("lixo",lines.Select((l,i)=>i==10?"\0\0lixo":l));Check(junk.Read().Count()==49&&junk.Problems.Any(p=>p.Contains("ilegíveis")),"linha ilegivel");
   var zero=with("zeros",lines.Concat(new[]{new string('\0',500)}));zero.Add(Fact(901));Check(zero.Flush()&&zero.Read().Count()==51,"bloco de zeros depois de uma queda");
   // The disk refuses: nothing is lost, the order stays, and the writing comes back alone.
   var w=Store(Path.Combine(root,"cheio"),T526);w.Add(Fact(0));w.Flush();try{HistoryStore.Broken=x=>true;for(int i=1;i<20;i++)w.Add(Fact(i));Check(!w.Flush(400)&&w.Issue!=null&&w.Rows==1&&w.Waiting>=19,"disco recusou");}finally{HistoryStore.Broken=null;}
   var clock=Stopwatch.StartNew();while(w.Rows<20&&clock.ElapsedMilliseconds<15000){Thread.Sleep(200);w.Open();}Check(w.Rows==20&&w.Issue==null&&w.Read().Select(x=>x.Id).SequenceEqual(Enumerable.Range(0,20).Select(i=>"id"+i)),"voltou sozinho, na ordem");
   // A damaged compressed month says so, and what comes before the damage is still read.
   string z=Path.Combine(root,"gz");var g=Store(z,T526);for(int i=0;i<3000;i++)g.Add(Fact(i));g.Flush();var g2=Store(z,T526.AddMonths(1));g2.Add(Fact(5000));g2.Flush();Store(z,T526.AddMonths(1)).Flush();string gz=Directory.GetFiles(z,"*.gz").Single();var b=File.ReadAllBytes(gz);for(int i=b.Length/2;i<b.Length/2+200;i++)b[i]^=0x5A;File.WriteAllBytes(gz,b);var g3=Store(z,T526.AddMonths(1));g3.Flush();Check(g3.Problems.Length>0&&g3.Loaded,"mes compactado com dano e avisado: "+string.Join("; ",g3.Problems));g3.Add(Fact(5001));Check(g3.Flush(),"e o historico continua gravando");
   Directory.Delete(root,true);
  }
  static ServiceState Working(DateTime now){return new ServiceState{Scanner=true,Exits=true,Records=true,Collection=now,MonitorPass=now};}
  static void CountingEqual(){
   // Random sessions with real kinds of trouble. While the clock is right, build 525 and this one must count exactly the same.
   for(int seed=1;seed<=300;seed++){
    var r=new Random(seed);var a=new Counting525();var b=new StabilityLog("525");var now=T526.AddSeconds(seed);for(int i=0;i<400;i++){
     double step=r.Next(40)==0?91+r.Next(4000):r.Next(30)==0?60+r.NextDouble()*30:25+r.NextDouble()*10;step=Math.Round(step,3);now=now.AddSeconds(step);var s=Working(now);int k=r.Next(60);if(k==0)s.Scanner=false;else if(k==1)s.Exits=false;else if(k==2)s.Records=false;else if(k==3)s.Collection=now.AddSeconds(-301);else if(k==4)s.MonitorPass=now.AddSeconds(-61);
     a.Beat(now,s);if(seed%2==0)b.Beat(now,s,i==0?(double?)null:step);else b.Beat(now,s);if(r.Next(50)==0){var why=new Breach("teste");a.Note(now,why);b.Note(now,why);}}
    var x=a.Data;var y=b.Data;Check(x.Stops.Select(p=>p.When.Ticks+p.Text+p.Hours.ToString("F6")).SequenceEqual(y.Stops.Select(p=>p.When.Ticks+p.Text+p.Hours.ToString("F6"))),"paradas iguais, semente "+seed+": "+string.Join(" / ",x.Stops.Take(3).Select(p=>p.Text+p.Hours))+" x "+string.Join(" / ",y.Stops.Take(3).Select(p=>p.Text+p.Hours)));
    Func<ValidationRun,string> run=v=>v==null?"":v.Start.Ticks+"|"+v.End.Ticks+"|"+v.Length.TotalSeconds.ToString("F3")+"|"+v.Totals.ValidSeconds.ToString("F3");Check(run(x.Run)==run(y.Run)&&x.Runs.Select(run).SequenceEqual(y.Runs.Select(run)),"trechos iguais, semente "+seed);
    Check(x.Hours.Select(h=>h.UpSeconds.ToString("F3")+h.ValidSeconds.ToString("F3")+h.LostSeconds.ToString("F3")+h.Interruptions).SequenceEqual(y.Hours.Select(h=>h.UpSeconds.ToString("F3")+h.ValidSeconds.ToString("F3")+h.LostSeconds.ToString("F3")+h.Interruptions)),"horas iguais, semente "+seed);
   }
  }
  static readonly Compatibility.Verdict Compatible526=new Compatibility.Verdict{Change=Change.Compatible,Why="teste"},New526=new Compatibility.Verdict{Change=Change.NewCohort,Why="teste"},Same526=new Compatibility.Verdict{Change=Change.Same,Why="teste"};
  static RunContext Run526(string build,string cohort){return new RunContext{Build=build,Engine="V",Session="s"+build,Config="c",Cohort=cohort};}
  static DateTime Go(StabilityLog s,DateTime now,double hours){int n=(int)Math.Round(hours*120);for(int i=0;i<n;i++){now=now.AddSeconds(30);s.Beat(now,Working(now),30);}return now;}
  static StabilityLog Reopen(StabilityLog old,string build,string cohort,Compatibility.Verdict v,bool well,DateTime now){var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};var s=new StabilityLog(build){Data=js.Deserialize<StabilityData>(js.Serialize(old.Data))};Check(s.Data.Whole(),"arquivo inteiro");s.Enter(Run526(build,cohort),v,well,now);s.Beat(now,Working(now));return s;}
  static double Hours526(StabilityLog s){return s.Current==null?-1:Math.Round(s.Current.Length.TotalHours,3);}
  static void CohortTimes(){
   var t=T526;var a=new StabilityLog("1");a.Enter(Run526("1","k"),New526,false,t);a.Beat(t,Working(t));t=Go(a,t,40);Check(Hours526(a)==40&&!a.Complete,"40 horas: "+Hours526(a));
   // A visual update: closed normally, ten minutes away, the services come back. The pause is not counted and the 72 hours go on.
   var back=t.AddMinutes(10);var b=Reopen(a,"2","k",Compatible526,true,back);Check(Hours526(b)==40&&b.Current.PausedSeconds==600&&b.Current.Builds.SequenceEqual(new[]{"1","2"})&&b.Data.Stops.Count==0&&b.Time.Resumes==1,"atualizacao compativel continua: "+Hours526(b));
   var end=Go(b,back,31.9);Check(!b.Complete,"71,9 horas ainda nao sao 72");end=Go(b,end,.1);Check(b.Complete&&b.Current.End-b.Current.Start>TimeSpan.FromHours(72),"72 horas de observacao, sem a pausa");Check(b.Verdict.Contains("concluída")&&b.Verdict.Contains("sem contar"),b.Verdict);
   Check(b.Data.Cohorts.Count==1&&Math.Abs(b.Time.ValidSeconds-72*3600)<1&&Math.Abs(b.Time.CalendarSeconds-72*3600-600)<1&&Math.Abs(b.Time.NoDataSeconds-600)<1&&b.Time.Sessions==2,"tempos da coorte separados");
   // While the services do not answer, the stretch waits. After 30 minutes it ends like today.
   var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};var w=new StabilityLog("2"){Data=js.Deserialize<StabilityData>(js.Serialize(a.Data))};w.Enter(Run526("2","k"),Compatible526,true,t.AddMinutes(1));var n=t.AddMinutes(1);var off=new ServiceState{Scanner=false};w.Beat(n,off);Check(w.Current==null&&w.Data.Held!=null&&w.Verdict.Contains("Pausada"),"esperando os servicos");for(int i=0;i<62;i++){n=n.AddSeconds(30);w.Beat(n,off,30);}Check(w.Data.Held==null&&w.Data.Stops.Single().Reason.StartsWith("atualização sem retomada")&&w.Official.Length.TotalHours>39.9,"30 minutos sem voltar encerram o trecho, e ele fica guardado");
   foreach(var x in new[]{new{V=Compatible526,Well=false,Away=5.0,Name="queda antes da atualizacao"},new{V=Compatible526,Well=true,Away=31.0,Name="31 minutos fechado"},new{V=Same526,Well=true,Away=1.0,Name="reinicio da mesma build, como sempre"},new{V=New526,Well=true,Away=1.0,Name="atualizacao que muda a decisao"}}){
    var c=Reopen(a,"2",x.V==New526?"k2":"k",x.V,x.Well,t.AddMinutes(x.Away));Check(Hours526(c)==0&&c.Data.Stops.Count==1&&c.Data.Runs.Single().Length.TotalHours>39.9,x.Name+": recomeca, com o trecho antigo guardado");if(x.V==New526)Check(c.Official.Length==TimeSpan.Zero&&c.Data.Cohorts.Count==2&&c.Data.Cohorts[0].ValidSeconds==40*3600&&c.Time.UpSeconds==0,"nova coorte nao herda tempo");}
   // The stretch that a build without cohorts left behind is adopted by a compatible one, and its time is not counted twice.
   var old=new StabilityLog("525");var u=T526;old.Beat(u,Working(u));u=Go(old,u,5);old.Data.Run.Counted=null;var d=Reopen(old,"526","k",Compatible526,true,u.AddMinutes(3));Check(Hours526(d)==5&&Math.Abs(d.Data.EarlierSeconds+d.Data.Cohorts.Sum(c=>c.UpSeconds)-5*3600)<1&&d.Time.Builds.Contains("525"),"trecho da 525 continua e o total nao dobra: "+Hours526(d));
   // Computer asleep or off.
   var e=new StabilityLog("1");e.Enter(Run526("1","k"),New526,false,T526);var m=T526;e.Beat(m,Working(m));m=Go(e,m,2);m=m.AddHours(3);e.Beat(m,Working(m),10800);Check(Hours526(e)==0&&e.Data.Stops.Single().Reason.StartsWith("programa sem registro")&&e.Time.UpSeconds==7200,"computador suspenso nao conta");
   // Clock changes, seen by the counter that does not follow the clock.
   foreach(double jump in new[]{190.0,-190,3600,-3600,86400}){var c=new StabilityLog("1");double told=0;c.OnClock=v=>told=v;c.Enter(Run526("1","k"),New526,false,T526);m=T526;c.Beat(m,Working(m));m=Go(c,m,2).AddSeconds(30+jump);c.Beat(m,Working(m),30);Check(c.Data.Stops.Count==1&&c.Data.Stops[0].Reason=="relógio do computador alterado"&&Hours526(c)==0&&Math.Abs(c.Time.UpSeconds-7230)<1&&told==jump,"mudanca de "+jump+" s encerra o trecho e nao cria nem apaga tempo aberto: "+c.Time.UpSeconds);}
   var small=new StabilityLog("1");small.Enter(Run526("1","k"),New526,false,T526);m=T526;small.Beat(m,Working(m));m=Go(small,m,1).AddSeconds(30-8);small.Beat(m,Working(m),30);Check(small.Data.Stops.Count==0&&Math.Abs(small.Current.Length.TotalSeconds-3630)<1,"ajuste de 8 s nao interrompe, e o tempo vem do contador");
   // A slow clock never makes 72 hours out of fewer: the length comes from the counter.
   var slow=new StabilityLog("1");slow.Enter(Run526("1","k"),New526,false,T526);m=T526;slow.Beat(m,Working(m));for(int i=0;i<8640;i++){m=m.AddSeconds(30.3);slow.Beat(m,Working(m),29.7);}Check(!slow.Complete&&slow.Current.End-slow.Current.Start>TimeSpan.FromHours(72),"relogio que corre rapido nao completa antes: "+Hours526(slow));
   // Parameters changed with the program open, and changed back.
   var p=new StabilityLog("1");p.Enter(Run526("1","k"),New526,false,T526);m=T526;p.Beat(m,Working(m));m=Go(p,m,3);p.Enter(Run526("1","k9"),null,true,m);Check(p.Data.Stops.Single().Reason=="parâmetros do agente alterados"&&p.Current==null,"parametro novo encerra o trecho");m=Go(p,m,1);p.Enter(Run526("1","k"),null,true,m);m=Go(p,m,1);Check(p.Data.Cohorts.Count==2&&Math.Round(p.Time.UpSeconds/3600,2)==4&&p.Time.Sessions==1&&p.Official.Length.TotalHours>2.9,"voltar aos parametros volta a coorte, sem juntar os trechos");
  }
  static T Again<T>(T x){var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};return js.Deserialize<T>(js.Serialize(x));}
  static RunContext Real526(string build,string config="c"){var r=new RunContext{Build=build,Engine="V",Session="s"+build+config,Config=config};r.Cohort=Compatibility.CohortId(r,Compatibility.Current);return r;}
  static readonly ServiceState Off526=new ServiceState{Scanner=false};
  // Every step is written to a file format and read back, as the program does. The verdict is the real one, never given by the test.
  sealed class Life526 {
   public StabilityData Data=new StabilityData();public DateTime Now=T526;public double Up=1000;public StabilityLog Log;public RunContext Last;public Dictionary<string,string> Parts;public bool Well;
   public void Pass(double s,double clock=0){Now=Now.AddSeconds(s+clock);Up+=s;}
   public void Open(RunContext run,Dictionary<string,string> parts=null,bool working=true){
    parts=parts??Compatibility.Current;Log=new StabilityLog(run.Build){Data=Again(Data),Uptime=()=>Up};Check(Log.Data.Whole(),"arquivo inteiro");Log.Enter(run,Compatibility.Judge(Last,Parts,run,parts),Well,Now,Last,Parts);Last=run;Parts=parts;Well=false;Log.Beat(Now,working?Working(Now):Off526);Data=Again(Log.Data);}
   public void Work(double hours,bool working=true){for(int i=0,n=(int)Math.Round(hours*120);i<n;i++){Pass(30);Log.Beat(Now,working?Working(Now):Off526,30);}Data=Again(Log.Data);}
   public void Close(bool well=true){Well=well;Data=Again(Log.Data);}
   public double Run{get{return Log.Current==null?-1:Math.Round(Log.Current.Length.TotalHours,2);}}
  }
  static void HeldReopened(){
   var next=new Dictionary<string,string>(Compatibility.Current);next[Compatibility.Study]="outro estudo";var third=new Dictionary<string,string>(next);third[Compatibility.Study]="terceiro estudo";
   Func<Life526> waiting=()=>{var l=new Life526();l.Open(Real526("1"));l.Work(40);l.Close();l.Pass(120);l.Open(Real526("2"),next,false);l.Work(.02,false);Check(l.Log.Data.Held!=null&&l.Log.Current==null&&l.Data.Stops.Count==0&&l.Data.Held.From.Build=="1","40 h guardadas, esperando os servicos");return l;};
   Action<Life526,string,string> ended=(l,why,name)=>{Check(l.Log.Data.Held==null&&l.Run<=0&&l.Data.Stops.Count==1&&l.Data.Stops[0].Reason==why&&Math.Abs(l.Data.Stops[0].Hours-40)<.01&&l.Data.Runs.Single().Length.TotalHours>39.9,name+": "+l.Run+" "+string.Join("; ",l.Data.Stops.Select(x=>x.Text)));
    Check(l.Log.Data.Run==null||l.Log.Data.Run.Cohort==l.Log.Cohort,name+": o trecho atual e da coorte atual");Check(l.Data.Runs[0].Cohort==Real526("1").Cohort,name+": as 40 h ficam na coorte delas");};
   var ok=waiting();ok.Work(.02,false);ok.Pass(30);ok.Log.Beat(ok.Now,Working(ok.Now),30);Check(ok.Run==40&&ok.Log.Current.Builds.Count==2&&ok.Log.Current.From==null,"sem fechar de novo, continua: "+ok.Run);
   // The same build again: after a crash, after a normal closing, and with the services still off.
   var l1=waiting();l1.Close(false);l1.Pass(60);l1.Open(Real526("2"),next);ended(l1,"queda antes da retomada","queda enquanto esperava");
   l1=waiting();l1.Close();l1.Pass(60);l1.Open(Real526("2"),next);ended(l1,"programa reiniciado antes da retomada","reinicio da mesma build");
   l1=waiting();l1.Close();l1.Pass(60);l1.Open(Real526("2"),next,false);ended(l1,"programa reiniciado antes da retomada","reinicio com os servicos desligados");
   // Successive crashes never bring the 40 hours back.
   l1=waiting();for(int i=0;i<4;i++){l1.Close(false);l1.Pass(20);l1.Open(Real526("2"),next,i==3);}ended(l1,"queda antes da retomada","quedas seguidas");
   // Other parameters, and another code of decision.
   l1=waiting();l1.Close();l1.Pass(60);l1.Open(Real526("2","c2"),next);ended(l1,"versão ou parâmetros incompatíveis antes da retomada","outros parametros");Check(l1.Log.Time.ValidSeconds==0&&l1.Data.Cohorts.Count==2&&Math.Abs(l1.Data.Cohorts[0].ValidSeconds-40*3600)<1,"nenhum tempo passa para a outra coorte");
   var rule=new Dictionary<string,string>(next);rule[Compatibility.Decision]="outra decisao";l1=waiting();l1.Close();l1.Pass(60);l1.Open(Real526("3"),rule);ended(l1,"versão ou parâmetros incompatíveis antes da retomada","outra regra de decisao");
   // A third build, compatible with the second and with the first, inside the same 30 minutes.
   l1=waiting();l1.Close();l1.Pass(60);l1.Open(Real526("3"),third);Check(l1.Run==40&&l1.Data.Stops.Count==0,"duas atualizacoes compativeis seguidas, cada uma verificada: "+l1.Run);
   l1=waiting();l1.Close();l1.Pass(29*60);l1.Open(Real526("3"),third);ended(l1,"atualização sem retomada em 30 minutos","o prazo conta desde o fim do trecho, nao desde a ultima abertura");
   // Without the origin nothing is resumed, and the origin must be the build of the stretch.
   l1=waiting();l1.Data.Held.From=null;l1.Log.Data=l1.Data;l1.Close();l1.Pass(60);l1.Open(Real526("3"),third);ended(l1,"origem do trecho sem registro","sem origem");
   l1=waiting();l1.Data.Held.Parts=new Dictionary<string,string>{{Compatibility.Decision,"x"}};l1.Log.Data=l1.Data;l1.Close();l1.Pass(60);l1.Open(Real526("3"),third);ended(l1,"sem prova de compatibilidade com a origem do trecho","origem incompativel");
   // The clock was put back while the program was closed, so two hours look like five minutes. Also after a restart of the computer.
   l1=waiting();l1.Close();l1.Pass(7200,-6900);l1.Open(Real526("3"),third);ended(l1,"relógio do computador alterado com o programa fechado","relogio atrasado na segunda pausa");
   l1=waiting();l1.Close();l1.Pass(7200,-6900);l1.Up=5000;l1.Open(Real526("3"),third);ended(l1,"relógio do computador alterado com o programa fechado","relogio atrasado e computador reiniciado");
   var first=new Life526();first.Open(Real526("1"));first.Work(40);first.Close();first.Pass(7200,-6900);first.Open(Real526("2"),next);ended(first,"relógio do computador alterado com o programa fechado","relogio atrasado na primeira pausa");
   var boot=new Life526();boot.Open(Real526("1"));boot.Work(40);boot.Close();boot.Pass(300);boot.Up=60;boot.Open(Real526("2"),next);Check(boot.Run==40,"reiniciar o computador para atualizar nao perde o trecho: "+boot.Run);
   // The history could not open, so nobody checked the origin: the stretch is not resumed by default.
   l1=waiting();l1.Pass(60);var blind=new StabilityLog("2"){Data=Again(l1.Data)};blind.Beat(l1.Now,Working(l1.Now));Check(blind.Data.Held==null&&blind.Data.Stops.Single().Reason=="retomada sem verificação da origem","sem verificacao nao ha retomada");
   // An earlier stretch whose parameters changed on the way does not enter the cohort of the last ones.
   var old=new StabilityLog("1");var u=T526;old.Beat(u,Working(u));u=Go(old,u,5);var mixed=new StabilityLog("2"){Data=Again(old.Data)};mixed.Enter(Real526("2"),Compatibility.Judge(Real526("1"),Compatibility.Current,Real526("2"),next),true,u.AddMinutes(1),Real526("1"),Compatibility.Current,false);mixed.Beat(u.AddMinutes(1),Working(u.AddMinutes(1)));Check(mixed.Time.ValidSeconds==0&&mixed.Current.Length==TimeSpan.Zero&&mixed.Data.Stops.Single().Reason=="trecho anterior sem prova dos mesmos parâmetros","trecho com parametros misturados nao e adotado");
  }
  static void TwoAnswers(){
   var next=new Dictionary<string,string>(Compatibility.Current);next[Compatibility.Study]="outro estudo";var l=new Life526();l.Open(Real526("1"));l.Work(30);
   // Closing at night, a restart and the computer off: the added time goes on, the stretch begins again.
   l.Close();l.Pass(8*3600);l.Open(Real526("1"));Check(l.Run==0&&Math.Abs(l.Log.Time.ValidSeconds-30*3600)<1,"computador desligado: soma guardada, trecho novo");l.Work(20);l.Work(3,false);l.Work(2);Check(Math.Abs(l.Log.Time.ValidSeconds-52*3600)<61&&Math.Abs(l.Log.Time.IdleSeconds-3*3600)<61&&Math.Abs(l.Log.Time.NoDataSeconds-8*3600)<61,"aberto sem servicos e fechado nao contam: "+l.Log.Time.ValidSeconds/3600);
   l.Close(false);l.Pass(3600);l.Open(Real526("2"),next);l.Work(21);var c=l.Log.Time;Check(c.Observed&&!l.Log.Complete&&l.Run==21&&Math.Round(l.Log.Official.Length.TotalHours)==30,"72 h somadas nao concluem as 72 h seguidas");
   Check(l.Log.Observation.Contains("meta alcançada")&&l.Log.Observation.Contains("não prova")&&l.Log.Verdict.Contains("pendente"),"cada indicador diz o seu: "+l.Log.Observation+" "+l.Log.Verdict);Check(c.Interruptions==3&&c.Stops["scanner desligado"]==1&&c.Stops["programa reiniciado"]==2&&Math.Abs(c.BestSeconds-30*3600)<1,"motivos e melhor trecho por coorte");
   var rows=CsvFile.Rows(new StringReader(l.Log.CohortsCsv())).ToArray();Func<string,string> cell=k=>rows[1][Array.IndexOf(rows[0],k)];Check(rows.Length==2&&rows[0].Length==rows[1].Length&&cell("acumulado_concluido")=="True"&&cell("72h_seguidas_concluidas")=="False"&&cell("motivos_das_interrupcoes").Contains("programa reiniciado (2)"),"tabela por coorte");string report=l.Log.Report(new Trade[0]);Check(report.Contains("A) Observação")&&report.Contains("B) Estabilidade"),"o relatorio traz os dois");
   // 72 hours in a row do finish both. Other parameters begin both again, and coming back finds the added time.
   l.Work(51.1);Check(l.Log.Complete&&l.Log.Time.Observed,"72 h seguidas");double had=l.Log.Time.ValidSeconds;l.Close();l.Pass(60);l.Open(Real526("2","outra"),next);l.Work(1);Check(!l.Log.Complete&&!l.Log.Time.Observed&&Math.Abs(l.Log.Time.ValidSeconds-3600)<31,"outra coorte comeca do zero nos dois");
   l.Close();l.Pass(60);l.Open(Real526("2"),next);l.Work(1);Check(Math.Abs(l.Log.Time.ValidSeconds-had-3600)<31&&l.Log.Time.Observed,"voltar aos parametros volta a soma deles");
   // Another rule of counting without a proof: same decisions, but the time is measured again.
   var count=new Dictionary<string,string>(next);count[Compatibility.Counting]="outra contagem";l.Close();l.Pass(60);l.Open(Real526("3"),count);l.Work(1);Check(Math.Abs(l.Log.Time.ValidSeconds-3600)<31&&l.Log.Time.SetAside>had&&!l.Log.Time.Observed&&!l.Log.Complete,"contagem diferente nao aproveita o tempo antigo em nenhum dos dois: "+l.Log.Official.Length);
  }
  static void SplitHours(){
   var next=new Dictionary<string,string>(Compatibility.Current);next[Compatibility.Study]="outro estudo";var l=new Life526();l.Open(Real526("1"));l.Work(.25);l.Log.Add(l.Now,h=>h.Evaluated+=7);l.Close();l.Pass(60);l.Open(Real526("2"),next);l.Work(.25);l.Log.Enter(Real526("2","outra"),null,true,l.Now);l.Work(.25);l.Log.Error("teste");l.Log.Add(l.Now,h=>h.Evaluated+=5);l.Data=Again(l.Log.Data);
   var s=l.Data.Slices.Where(x=>x.Of.Hour.ToUniversalTime()==T526).ToArray();var all=l.Log.At(T526);Check(s.Length==3&&s.Select(x=>x.Run.Build+x.Run.Config).SequenceEqual(new[]{"1c","2c","2outra"}),"duas builds e duas configuracoes na mesma hora: "+string.Join(" ",s.Select(x=>x.Run.Build+x.Run.Config)));
   Check(s[0].Of.Evaluated==7&&s[1].Of.Evaluated==0&&s[2].Of.Evaluated==5&&all.Evaluated==12&&Math.Abs(s.Sum(x=>x.Of.UpSeconds)-all.UpSeconds)<1e-6&&Math.Abs(s.Sum(x=>x.Of.ValidSeconds)-all.ValidSeconds)<1e-6&&s.Sum(x=>x.Of.Stops.Values.Sum())==all.Stops.Values.Sum(),"cada numero em uma parte so, e a soma e a hora");
   // An hour that an earlier build left without parts keeps them apart from the new ones, and says that they are earlier.
   var old=new StabilityData();old.Hours.Add(new StabilityHour{Hour=T526,Beats=10,UpSeconds=600,ValidSeconds=500,Evaluated=3,Builds=new List<string>{"525"}});var log=new StabilityLog("526"){Data=Again(old)};var n=T526.AddMinutes(20);log.Add(n,h=>h.Evaluated+=2);log.Enter(Real526("526"),New526,false,n);log.Beat(n,Working(n));log.Beat(n.AddSeconds(30),Working(n.AddSeconds(30)),30);
   Check(log.Data.Slices.Count==2&&log.Data.Slices[0].Earlier&&log.Data.Slices[0].Run.Build=="525"&&log.Data.Slices[0].Of.Evaluated==3&&log.Data.Slices[1].Run.Config=="c"&&log.Data.Slices[1].Of.Evaluated==2&&log.Data.Slices[1].Of.UpSeconds==30,"o que foi contado antes de abrir o historico recebe o nome certo");
   // Old hours rebuilt from the logs: a name only when the whole hour had one.
   string dir=NewFolder(),logs=Path.Combine(dir,"s");var day=T526.Date;OldSession(logs,day.AddHours(1).AddMinutes(5),.5,"524","V7.4","|p","m",true);OldSession(logs,day.AddHours(1).AddMinutes(40),2.5,"525","V7.4","|p","m",true);var k=new HistoryKeeper(Path.Combine(dir,"h"));
   Func<int,string,HistoryEvent> hour=(h,b)=>HistoryKeeper.Event(History.Hour,day.AddHours(h),new RunContext{Build=b},"hora|"+h,"ativo_s",1800.0,"valido_s",1700.0);var pending=new List<HistoryEvent>{hour(1,""),hour(2,"525"),hour(8,"")};k.Store.After(x=>k.Backfill(new[]{logs},"",pending,History.FromLogs));k.Store.Flush();k.Store.Flush();
   var seen=k.Observed;Check(seen.Length==3&&seen[0].Build==""&&seen[0].Config!=""&&seen[0].Cohort==""&&seen[1].Build=="525"&&seen[1].Cohort!=""&&seen[2].Build=="","hora com duas builds fica sem nome, nunca com o da ultima: "+string.Join(" / ",seen.Select(x=>x.Build+","+x.Cohort)));
   k.Store.After(x=>k.Backfill(new[]{logs},"",new List<HistoryEvent>{HistoryKeeper.Event(History.Hour,day.AddHours(2),new RunContext(),"outro id","ativo_s",9.0)},History.FromLogs));k.Store.Flush();k.Store.Flush();Check(k.Observed.Length==3&&k.Observed[1].UpSeconds==1800,"a mesma hora nao entra duas vezes");Directory.Delete(dir,true);
  }
  static void SpaceAlerts(){
   Check(SpaceDays(500,1024,400,2)==null&&SpaceDays(400,1024,400,10)==null&&Math.Abs(SpaceDays(500,1100,400,24).Value-6)<1e-9,"dias restantes pelo crescimento medido");
   Check(SpaceLevel(100,1024,60,50000,false)==0&&SpaceLevel(100,1024,null,null,false)==0&&SpaceLevel(100,1024,6,50000,false)==1&&SpaceLevel(720,1024,null,50000,false)==1&&SpaceLevel(100,20480,60,5000,false)==1&&SpaceLevel(980,1024,60,50000,false)==2&&SpaceLevel(100,1024,.5,50000,false)==2&&SpaceLevel(100,1024,60,800,false)==2&&SpaceLevel(100,1024,60,100,false)==3&&SpaceLevel(100,1024,60,50000,true)==3,"avisos antes de acabar");
   string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"diagnosticos-v57"));using(var f=Open(dir)){
    f.HealthHeartbeat("Inicio");int before=f.notices.Count;f.WatchSpace(DateTime.UtcNow);long quota=DiagnosticsLog.Quota;try{DiagnosticsLog.Quota=(long)(DiagnosticsLog.UsedMb*1048576/.8);f.WatchSpace(DateTime.UtcNow);f.WatchSpace(DateTime.UtcNow);Check(f.notices.Count==before+1&&f.notices[0].Text.Contains("Nada é apagado"),"um aviso por nivel: "+(f.notices.Count-before));}finally{DiagnosticsLog.Quota=quota;}
    Check(f.DetailGaps()==null||f.DetailGaps()=="","sem medida nao vira cobertura completa");Check(new HistoryKeeper(Path.Combine(dir,"vazio")).Measured==0,"nada medido");var h=new RunContext{Build="1"};f.journal.Store.Add(HistoryKeeper.Event(History.Hour,T526,h,"x1","registros_omitidos",40));f.journal.Store.Add(HistoryKeeper.Event(History.Hour,T526.AddHours(1),h,"x2","registros_omitidos",2));f.journal.Store.Flush();Check(f.journal.Omitted==42&&f.journal.OmittedText.Contains("2 horas"),"omissoes somadas");Check(f.journal.Measured>=2&&f.DetailGaps().StartsWith("42 registros"),"cobertura incompleta: "+f.DetailGaps());
    var text=f.NewsText();Pump(text);Check(text.Result.Contains("INCOMPLETA")&&text.Result.Contains("42 registros"),"o resumo diz que a cobertura esta incompleta");f.HistoryFigures();f.closing=true;f.journal.Store.Flush();}
   DiagnosticsLog.Close();Directory.Delete(dir,true);
  }
  static T Private526<T>(MainForm f,string name){return (T)typeof(MainForm).GetField(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(f);}
  static Trade Deal(string ca,string symbol,bool buy,DateTime at,double amount,double? pnl=null,double? total=null,string position=null){return new Trade{Side=buy?"Compra virtual":"Venda virtual",Address=ca,Symbol=symbol,Pair=Hash(77),Amount=amount,Pnl=pnl,OutcomePnl=total,Time=at.ToLocalTime(),Strategy="Momentum",EntryProfile="Moderado",Engine="V7.4",PositionId=position,Thesis="tese privada",Costs=new CostSheet{Gas=.1}};}
  // A session of the logs as another build would have left it.
  static string OldSession(string root,DateTime from,double hours,string build,string engine,string replay,string mode,bool well,double takeProfit=40){
   string name=from.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+History.Hash(build+from.Ticks,8),dir=Path.Combine(root,name);Directory.CreateDirectory(dir);string json="{\"version\":\""+engine+"\",\"build\":"+build+",\"key\":\"x\",\"take_profit_percent\":"+takeProfit.ToString(CultureInfo.InvariantCulture)+"}",key=engine+replay+"|"+mode+"|True|True|True|False";Func<object[],string> line=c=>string.Join(",",c.Select(DiagnosticsLog.Cell))+"\r\n";
   File.WriteAllText(Path.Combine(dir,"configuration_changes.csv"),"data_utc,sessao,"+ConfigRecord.Header+"\r\n"+line(new object[]{from.AddSeconds(1),name,new FullText(key),new FullText(json),2,json.Length,ConfigRecord.Hash(json)}));
   var b=new StringBuilder("data_utc,sessao,evento,uptime_s\r\n");for(double s=0;s<hours*3600;s+=300)b.Append(line(new object[]{from.AddSeconds(s),name,"Heartbeat",s}));b.Append(line(new object[]{from.AddHours(hours),name,well?"Encerramento":"Heartbeat",hours*3600}));File.WriteAllText(Path.Combine(dir,"system_health.csv"),b.ToString());return name;
  }
  static void Close526(MainForm f){f.closing=true;f.HealthHeartbeat("Encerramento");DiagnosticsLog.Close();Thread.Sleep(1100);}
  static void HistoryMarks(){
   string dir=NewFolder(),log=Path.Combine(dir,"diagnosticos-v57");var now=DateTime.UtcNow;string W=PortfolioRules.Shared,engine=ObservationResearch.CurrentEngine;string replay,mode;using(var f=Open(NewFolder())){replay=f.ReplayKey();mode=f.ChosenMode();f.closing=true;}string tail=replay.Substring(replay.IndexOf('|'));
   // Three earlier builds: another engine, 525 with other parameters, and 525 as it is now.
   string s1=OldSession(log,now.AddHours(-30),5,"521","V7.3","|velho",mode,true),s2=OldSession(log,now.AddHours(-20),4,"525",engine,tail+"9",mode,false,25),s3=OldSession(log,now.AddHours(-10),9.9,"525",engine,tail,mode,true);
   string ca=Hash(901),cb=Hash(902),cc=Hash(903);Func<string,MainForm> open=x=>{DiagnosticsLog.Close();DiagnosticsLog.Init(log);return Open(dir);};
   using(var f=open("1")){
    var b=f.books[W];b.History.Add(Deal(ca,"UM",true,now.AddHours(-29),5));b.History.Add(Deal(ca,"UM",false,now.AddHours(-19),2,.2));b.History.Add(Deal(cc,"FORA",true,now.AddHours(-60),5));b.Positions.Add(new Position{Address=ca,Symbol="UM",EntryPair=Hash(77),EntryDex="pancakeswap",Cost=3,InitialCost=5,Qty=1,Created=now.AddHours(-29),Engine=engine});
    // Two waits: the first ends when the old sessions were read, and the second when the events that this reading put in the queue are stored.
    f.HealthHeartbeat("Inicio");Check(f.journal!=null&&f.journal.Store.Flush()&&f.journal.Store.Flush(),"historico aberto");var h=f.journal;var marks=h.Marks;var last=marks.Last();
    Check(marks.Length==3&&marks.Take(2).All(m=>m.Origin==History.FromLogs&&!m.Equity.HasValue)&&marks[0].Before.Build=="521"&&marks[0].After.Build=="525"&&marks[0].Impact=="nova coorte"&&marks[1].Reason.Contains("parâmetros")&&marks[1].Changes.Contains("take_profit_percent: 25 → 40"),"mudancas antigas reconstruidas dos registros: "+string.Join(" / ",marks.Select(m=>m.Reason+"="+m.Impact+" "+m.Changes)));
    Check(last.Before.Build=="525"&&last.Before.Session==s3&&last.After.Build==BuildNumber&&last.Open.Count==1&&last.Cash.HasValue&&last.Origin==History.Live&&last.Justification.Length>20,"marcador desta abertura");
    // The number of the build does not decide. The proof does: same decisions, same parameters.
    Check(last.Impact.StartsWith("compatível")&&last.Before.Cohort==last.After.Cohort&&marks[0].Before.Cohort!=last.After.Cohort,"mesma decisao, mesma coorte: "+last.Impact+" "+last.Justification);
    Check(f.stability.Cohort==h.Now.Cohort&&h.Cohorts.Single().Id==h.Now.Cohort,"a validacao usa a mesma coorte");
    var ops=h.Read(new HistoryFilter{Types=new[]{History.Operation}}).Select(OperationFact.Of).ToArray();Check(ops.Length==3&&ops.Single(o=>o.Buy&&o.Address==ca).Run.Build=="521"&&ops.Single(o=>!o.Buy).Run.Build=="525"&&ops.Single(o=>!o.Buy).Run.Session==s2&&ops.All(o=>o.Origin==History.FromWallet),"compra na 521 e venda parcial na 525, cada uma com a sua origem");
    Check(ops.Single(o=>o.Symbol=="FORA").Run.Build==""&&ops.Single(o=>o.Symbol=="FORA").Run.Engine=="V7.4","sem sessao conhecida, a build fica vazia");Check(h.Read(new HistoryFilter{Types=new[]{History.SessionEnd}}).Count(e=>Equals(e["fechou_bem"],false))==1,"a sessao que nao foi fechada aparece");
    Check(!h.Read(null).Any(e=>e.Data.Values.Any(v=>Convert.ToString(v).Contains("tese privada"))),"a tese manual fica fora");
    // Live: new trades arrive at the next beat, without any call from the code of the orders.
    b.History.Add(Deal(ca,"UM",false,now.AddSeconds(5),3.5,.5,.7));b.Positions.Clear();b.History.Add(Deal(cb,"DOIS",true,now.AddSeconds(6),5));f.HealthHeartbeat("Heartbeat");h.Store.Flush();ops=h.Read(new HistoryFilter{Types=new[]{History.Operation}}).Select(OperationFact.Of).ToArray();
    Check(ops.Length==5&&h.Operations==5&&ops.Where(o=>o.Origin==History.Live).All(o=>o.Run.Session==DiagnosticsLog.Session),"operacoes novas ao vivo");Check(ops.Count(o=>o.Address==ca)==3&&ops.Where(o=>o.Address==ca).Select(o=>o.Run.Build).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(new[]{"521","525",BuildNumber})&&ops.Single(o=>o.Final).PositionPnl==.7,"uma posicao so, atravessando as builds");
    // A switch that changes no rule is recorded and keeps the cohort. A parameter of the engine starts another.
    string cohort=h.Now.Cohort;f.autoScan.Checked=!f.autoScan.Checked;f.HealthHeartbeat("Heartbeat");Check(h.Now.Cohort==cohort,"ligar o scanner nao muda a coorte");f.autoTP.Value+=1;f.HealthHeartbeat("Heartbeat");h.Store.Flush();Check(h.Now.Cohort!=cohort&&h.Marks.Length==4&&h.Marks.Last().Reason=="Mudança de parâmetros"&&h.Marks.Last().Changes.Contains("take_profit_percent")&&h.Read(new HistoryFilter{Types=new[]{History.Settings}}).Count()==2,"parametro novo, coorte nova: "+h.Marks.Last().Changes);
    f.autoTP.Value-=1;f.HealthHeartbeat("Heartbeat");Check(h.Now.Cohort==cohort,"voltar aos parametros volta a coorte");
    // One closed hour, with the numbers of the wallets.
    var hour=Hour(now);f.stability.At(hour.AddHours(1));f.HistoryAfter("Heartbeat",hour.AddHours(1).AddSeconds(5));h.Store.Flush();var e1=h.Read(new HistoryFilter{Types=new[]{History.Hour}}).Last();Check(e1.When==hour&&e1["carteiras"]!=null,"hora fechada com as carteiras");f.HistoryAfter("Heartbeat",hour.AddHours(1).AddSeconds(35));h.Store.Flush();var parts=h.Read(new HistoryFilter{Types=new[]{History.Hour}}).Where(e=>e.When==hour).ToArray();
    // The parameters changed and came back inside this hour: one part for each set, none twice, and together they are the hour.
    var total=f.stability.At(hour);Check(parts.Length==2&&parts.Select(e=>e.Run.Config).Distinct().Count()==2&&parts.All(e=>e.Run.Session==DiagnosticsLog.Session)&&Math.Abs(parts.Sum(e=>e.Number("ativo_s").Value)-total.UpSeconds)<=2&&!f.stability.Data.Slices.Any(x=>x.Of.Hour==hour),"cada configuracao com a sua parte da hora: "+parts.Length);
    Check(h.Observed.Count(o=>o.Hour==hour)==2,"a leitura do tempo observado traz as duas partes");
    f.SaveAll();Close526(f);
   }
   // Restart: nothing twice, and the closing was seen.
   using(var f=open("2")){f.HealthHeartbeat("Inicio");f.journal.Store.Flush();var h=f.journal;Check(h.Operations==5,"reinicio nao repete operacoes: "+h.Operations);Check(h.Marks.Length==5&&h.Read(new HistoryFilter{Types=new[]{History.SessionStart}}).Count()==5&&h.Store.Problems.Length==0,"mesma versao nao cria marcador: "+h.Marks.Length);var st=h.Read(new HistoryFilter{Types=new[]{History.SessionStart}}).Last();Check(Equals(st["anterior_fechou_bem"],true),"fechamento normal reconhecido");
    var run=new JavaScriptSerializer().Deserialize<LastRun>(File.ReadAllText(Path.Combine(h.Folder,"ultima-execucao-v1.json")));Check(run.Run.Session==DiagnosticsLog.Session&&!run.Closed,"ultima execucao gravada");DiagnosticsLog.Close();f.closing=true;Thread.Sleep(1100);}
   // The next start follows a crash and finds an update whose decisions are not known to be equal.
   string path=Path.Combine(dir,"historico","ultima-execucao-v1.json");var js=new JavaScriptSerializer();var prior=js.Deserialize<LastRun>(File.ReadAllText(path));prior.Run.Build="900";prior.Parts=new Dictionary<string,string>(prior.Parts);prior.Parts[Compatibility.Decision]="outra";File.WriteAllText(path,js.Serialize(prior));
   using(var f=open("3")){f.HealthHeartbeat("Inicio");f.journal.Store.Flush();var m=f.journal.Marks.Last();Check(m.Before.Build=="900"&&m.Impact=="nova coorte"&&m.Justification.Contains("não há prova")&&f.updateVerdict.Change==Change.NewCohort,"codigo de decisao desconhecido, coorte nova com justificativa: "+m.Justification);Close526(f);}
   // Going back to a build without this journal and coming again: its own logs are newer than the last run.
   OldSession(log,DateTime.UtcNow,.0001,"525",engine,tail,mode,true);Thread.Sleep(1100);using(var f=open("4")){f.HealthHeartbeat("Inicio");f.journal.Store.Flush();Check(f.journal.Marks.Last().Before.Session.Length>0&&f.updateVerdict.KeepsCohort,"volta de uma build anterior lida dos registros");
    // A lost control file is not a lost history.
    Close526(f);}foreach(var x in Directory.GetFiles(Path.Combine(dir,"historico"),"ultima-execucao*"))File.WriteAllText(x,"{quebrado");using(var f=open("5")){f.HealthHeartbeat("Inicio");f.journal.Store.Flush();Check(f.updateVerdict.KeepsCohort&&f.journal.Operations==5,"controle ilegivel: vale o registro da sessao");Close526(f);}
   DiagnosticsLog.Close();Directory.Delete(dir,true);
  }
  // The control file of the last run is lost. The number of the running build is not in the table of published builds, whatever it is, so only the journal can tell what it was.
  static void LostControl(){
   string dir=NewFolder(),log=Path.Combine(dir,"diagnosticos-v57"),home=Path.Combine(dir,"historico");Dictionary<string,string> published;bool listed=Compatibility.Published.TryGetValue(BuildNumber,out published);Compatibility.Published.Remove(BuildNumber);
   Func<MainForm> open=()=>{DiagnosticsLog.Close();DiagnosticsLog.Init(log);return Open(dir);};Action lose=()=>{foreach(var x in Directory.GetFiles(home,"ultima-execucao*"))File.WriteAllText(x,"{quebrado");};Func<string,LastRun> last=x=>new JavaScriptSerializer().Deserialize<LastRun>(File.ReadAllText(Path.Combine(home,x)));const string control="ultima-execucao-v1.json",root="0123456789abcdef";
   try{
    using(var f=open()){f.HealthHeartbeat("Inicio");Close526(f);}
    // The cohort began in an earlier build with another code of decision, joined to this one by a proof: its name comes from that root.
    var first=last(control);first.Root=root;first.Run.Cohort=HistoryKeeper.Rooted(first.Run,root);string cohort=first.Run.Cohort;File.WriteAllText(Path.Combine(home,control),new JavaScriptSerializer().Serialize(first));
    using(var f=open()){f.HealthHeartbeat("Inicio");Check(f.stability.Cohort==cohort&&f.lastRun.Root==root,"coorte com a raiz da build de origem");f.stability.Time.ValidSeconds=40*3600;Close526(f);}
    lose();string session;using(var f=open()){f.HealthHeartbeat("Inicio");Check(f.updateVerdict.Change==Change.Same&&f.stability.Cohort==cohort&&f.lastRun.Root==root&&Math.Abs(f.stability.Time.ValidSeconds-40*3600)<120,"controle perdido: mesma coorte, mesma raiz e 40 h somadas: "+f.updateVerdict.Label+", "+f.stability.Cohort+", "+f.stability.Time.ValidSeconds);
     f.journal.Store.Flush();f.journal.Store.Flush();Check(f.journal.Marks.Length==1&&f.stability.Data.Cohorts.Count==2,"nenhum marcador nem coorte a mais: "+f.journal.Marks.Length+", "+f.stability.Data.Cohorts.Count);session=DiagnosticsLog.Session;f.SaveStability();f.closing=true;DiagnosticsLog.Close();Thread.Sleep(1100);}
    // After a crash as well. What is told later about that session has its cohort.
    lose();using(var f=open()){f.HealthHeartbeat("Inicio");f.journal.Store.Flush();f.journal.Store.Flush();Check(f.stability.Cohort==cohort&&Math.Abs(f.stability.Time.ValidSeconds-40*3600)<120,"depois de uma queda tambem");
     var end=f.journal.Read(new HistoryFilter{Types=new[]{History.SessionEnd}}).Single(e=>e.Run.Session==session);Check(end.Run.Cohort==cohort&&Equals(end["fechou_bem"],false),"a sessao que caiu fica na coorte dela: "+end.Run.Cohort);
     // Other parameters go to a cohort of the same root, and without the control file it is still that one.
     decimal tp=f.autoTP.Value;f.autoTP.Value=tp+5;f.HealthHeartbeat("Heartbeat");string other=f.stability.Cohort;Check(other!=cohort&&f.stability.Time.ValidSeconds<120,"outros parametros, outra coorte");Close526(f);
     lose();using(var g=open()){g.autoTP.Value=tp+5;g.HealthHeartbeat("Inicio");Check(g.stability.Cohort==other&&g.lastRun.Root==root,"parametros mudados durante a sessao: vale o ultimo registro: "+g.stability.Cohort);Close526(g);}
     lose();using(var g=open()){g.autoTP.Value=tp+10;g.HealthHeartbeat("Inicio");Check(g.updateVerdict.Change==Change.NewCohort&&g.stability.Cohort!=cohort&&g.stability.Cohort!=other&&g.stability.Time.ValidSeconds<120,"parametros diferentes nao continuam");Close526(g);}}
    // Without the journal there is no proof, so it is another cohort.
    foreach(var x in Directory.GetFiles(home))File.Delete(x);using(var f=open()){f.HealthHeartbeat("Inicio");Check(f.updateVerdict.Change==Change.Unknown&&f.stability.Cohort!=cohort&&f.stability.Time.ValidSeconds<120,"sem prova, coorte nova: "+f.updateVerdict.Label);Close526(f);}
    // What does not hold together, or came from another computer, proves nothing.
    var k=new HistoryKeeper(Path.Combine(dir,"k"));Func<string,string,string,RunContext> tell=(s,build,name)=>{var r=new RunContext{Build="9",Engine="V",Config="c",Session=s};r.Cohort=name??HistoryKeeper.Rooted(r,root);var e=HistoryKeeper.Event(History.SessionStart,T526,r,s,"partes",Compatibility.Current,"raiz",root);if(build=="importado")e.Origin=History.FromPackage;k.Store.Add(e);k.Store.Flush();r=r.Copy();if(build!="importado")r.Build=build;return r;};
    Check(k.Of(tell("s1","9",null)).Root==root&&k.Of(tell("s2","10",null))==null&&k.Of(tell("s3","9","outra"))==null&&k.Of(tell("s4","importado",null))==null&&k.Of(new RunContext{Session="s5",Build="9"})==null,"so a propria sessao, com a coorte que a raiz da");
    k=new HistoryKeeper(Path.Combine(dir,"k"));k.Store.Flush();Check(k.Of(new RunContext{Session="s1",Build="9"}).Parts[Compatibility.Decision]==Compatibility.Current[Compatibility.Decision],"tambem depois de reler do disco");
   }finally{if(listed)Compatibility.Published[BuildNumber]=published;}
   DiagnosticsLog.Close();Directory.Delete(dir,true);
  }
  static void Deliveries(){
   // ---- The files, without a window. Same size, other content: found in plain and in compressed files, in read files and in files only marked.
   string dir=NewFolder();var logs=new FakeLogs(Path.Combine(dir,"r"));string ca=Addr('a');Action more=()=>{logs.Now=logs.Now.AddSeconds(10);logs.Beat();};
   for(int i=0;i<200;i++){logs.Now=logs.Now.AddSeconds(10);logs.Line("quotes","contexto,preco","linha "+i,1.5);}logs.Trade("Carteira unica",ca,true,1,1,5,4.8,null,null,"Momentum",.1);var one=logs.Cut(null,1);var idle=logs.Cut(one.Point,2);Check(idle.NewRows==0&&idle.Files.Count==0&&idle.Unchanged.Count==4-1&&idle.Problems.Count==0,"nada mudou: "+idle.Unchanged.Count);
   string quotes=logs.At("quotes");var good=File.ReadAllBytes(quotes);var bad=(byte[])good.Clone();int spot=Encoding.UTF8.GetString(good).IndexOf("linha 50");bad[spot+6]=(byte)'9';File.WriteAllBytes(quotes,bad);
   var two=logs.Cut(one.Point,2,Path.Combine(dir,"n2"));Check(two.Files.Single().estado=="alterado"&&two.Problems.Single().Contains("mudou")&&File.ReadAllBytes(Path.Combine(dir,"n2",logs.Session,"quotes.csv")).SequenceEqual(bad),"mesmo tamanho, outro conteudo: vai inteiro");
   Check(logs.Cut(two.Point,3).Files.Count==0,"e o novo conteudo passa a ser o conhecido");File.WriteAllBytes(quotes,good);Check(LogArchive.Pack(quotes)&&logs.Cut(one.Point,3).Files.Count==0,"compactar nao e mudar");
   File.WriteAllBytes(quotes,bad);File.Delete(quotes+".gz");Check(LogArchive.Pack(quotes)&&logs.Cut(one.Point,3).Files.Single().estado=="alterado","mesmo tamanho dentro do compactado");File.Delete(quotes+".gz");File.WriteAllBytes(quotes,good);
   string first=logs.Session;logs.Session=FakeLogs.S2;more();var marked=logs.Cut(null,1);Check(marked.Files.Count(x=>x.estado=="marcado, sem leitura")==3,"sessao antiga so marcada");File.WriteAllBytes(quotes,bad);var found=logs.Cut(marked.Point,2);Check(found.Files.Single().estado=="alterado"&&found.Trades==0,"mudanca em arquivo so marcado");File.WriteAllBytes(quotes,good);
   // Cut in the middle, then rebuilt, then growing: every line goes, and no trade is counted twice.
   logs.Session=first;string deals=logs.At("position_events");var full=File.ReadAllBytes(deals);var p1=logs.Cut(null,1).Point;Check(p1.Memory.Lots.Count==1,"uma posicao aberta");File.WriteAllBytes(deals,full.Take(Array.IndexOf(full,(byte)'\n')+1).ToArray());var p2=logs.Cut(p1,2);Check(p2.Files.Single().estado=="encolheu"&&p2.Point.Memory.Lots.Count==1,"arquivo cortado");
   File.WriteAllBytes(deals,full);var p3=logs.Cut(p2.Point,3,Path.Combine(dir,"n3"));Check(p3.Files.Single().estado=="reconstruído"&&p3.Trades==0&&p3.Point.Memory.Lots.Count==1&&File.ReadAllBytes(Path.Combine(dir,"n3",first,"position_events.csv")).SequenceEqual(full),"reconstruido: vai no pacote sem contar outra vez: "+p3.Files.Single().estado+" "+p3.Trades+" "+string.Join("; ",p3.Problems));
   logs.Now=logs.Now.AddSeconds(5);logs.Trade("Carteira unica",ca,false,2,1,5,8,3,3,"Saida virtual: Trailing stop",.2);var p4=logs.Cut(p3.Point,4);Check(p4.Trades==1&&p4.Point.Memory.Lots.Count==0&&p4.Files.All(x=>x.estado=="cresceu"),"depois segue normal: "+string.Join("; ",p4.Problems));
   // Gone and back: the place is kept.
   var body=File.ReadAllBytes(deals);File.Delete(deals);var p5=logs.Cut(p4.Point,5);var p6=logs.Cut(p5.Point,6);Check(p5.Problems.Count==1&&p6.Problems.Count==0,"ausencia avisada uma vez");File.WriteAllBytes(deals,body);var p7=logs.Cut(p6.Point,7);Check(p7.Files.Count==0&&p7.Trades==0&&p7.Unchanged.Contains(first+"/position_events.csv"),"voltou igual: nada se repete");
   // ---- The journal with a damaged line: the number is told and asked again, until it can be read.
   string h=Path.Combine(dir,"h");var s=Store(h,T526);for(int i=0;i<30;i++)s.Add(Fact(i));s.Flush();string file=Directory.GetFiles(h,"*.jsonl").Single();var whole=File.ReadAllBytes(file);var lines=File.ReadAllLines(file);lines[11]=lines[11].Replace("\"n\":11","\"n\":12");File.WriteAllText(file,string.Join("\n",lines)+"\n",new UTF8Encoding(false));
   var none=new IntegrityReport();Func<HistoryStore,DeltaPoint,string,DeltaPoint> export=(store,from,name)=>{string stage=Path.Combine(dir,name);Directory.CreateDirectory(stage);var c=new HistoryCut{Store=store,Cut=store.Mark()};c.Write(stage,from);c.Prove(stage,from,c.Cut.Seq,none);var p=new DeltaPoint();c.Settle(p,from,none);return p;};Func<string,string[]> ids=name=>File.ReadAllLines(Path.Combine(dir,name,"historico.csv")).Skip(1).Select(x=>x.Split(',')[0].Trim('"')).ToArray();
   var e1=export(Store(h,T526),null,"e1");Check(ids("e1").Length==29&&e1.HistorySeq==30&&e1.HistoryMissing.Single().SequenceEqual(new long[]{12,12})&&File.Exists(Path.Combine(dir,"e1","historico-incompleto.txt")),"linha danificada e contada como nao entregue");var e2=export(Store(h,T526),e1,"e2");Check(ids("e2").Length==0&&e2.HistoryMissing.Count==1,"continua pedida");File.WriteAllBytes(file,whole);var e3=export(Store(h,T526),e2,"e3");Check(ids("e3").SequenceEqual(new[]{"12"})&&e3.HistoryMissing.Count==0,"recuperada na exportacao seguinte");
   // ---- The window. Each failure keeps the cut of what was not delivered, and the next export brings it.
   string home=Path.Combine(dir,"app");Directory.CreateDirectory(home);DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(home,"diagnosticos-v57"));Func<string,string> at=x=>Path.Combine(home,x);int n=0;string W=PortfolioRules.Shared;
   using(var f=Open(home)){
    Action deal=()=>{f.books[W].History.Add(Deal(Hash(2000+n),"T"+n,true,DateTime.UtcNow,5));f.books[W].Positions.Add(new Position{Address=Hash(2000+n),Symbol="T"+n,EntryPair=Hash(77),EntryDex="pancakeswap",Cost=5,InitialCost=5,Qty=1,Created=DateTime.UtcNow});n++;DiagnosticsLog.Write("quotes","contexto,preco","linha "+n,1.5);};Func<string,long[]> seqs=z=>{Table526(at(z),"historico.csv");string x=Path.Combine(at(z)+".aberto","historico.csv");return File.Exists(x)?CsvFile.Rows(new StringReader(File.ReadAllText(x))).Skip(1).Select(r=>long.Parse(r[0])).ToArray():new long[0];};
    f.HealthHeartbeat("Inicio");deal();Pump(f.ExportNewsTo(at("a.zip")));var a=f.news.Points.Last();Check(a.HistorySeq>0&&seqs("a.zip").Last()==a.HistorySeq,"o marcador e o ultimo evento entregue");
    // The table cannot be written, in both kinds of export.
    foreach(bool complete in new[]{false,true}){string z=complete?"c.zip":"b.zip",next=complete?"c2.zip":"b2.zip";var from=f.news.Points.Last();deal();try{HistoryCut.Broken=()=>true;Pump(complete?f.ExportTo(at(z)):f.ExportNewsTo(at(z)));}finally{HistoryCut.Broken=null;}
     var kept=f.news.Points.Last();Check(kept.Seq==from.Seq+1&&kept.HistorySeq==from.HistorySeq&&seqs(z).Length==0&&File.Exists(Path.Combine(at(z)+".aberto","historico-ausente.txt"))&&File.ReadAllText(Path.Combine(at(z)+".aberto","RESUMO.txt")).Contains("a partir do nº "+(from.HistorySeq+1)),"sem a tabela o marcador do historico nao anda, "+z+": "+kept.HistorySeq+" "+from.HistorySeq);
     Pump(f.ExportNewsTo(at(next)));var got=seqs(next);Check(got.First()==from.HistorySeq+1&&got.SequenceEqual(Enumerable.Range(0,got.Length).Select(i=>from.HistorySeq+1+i))&&got.Last()==f.news.Points.Last().HistorySeq,"a seguinte traz tudo desde la, sem falta: "+next);}
    // The cleaning leaves a file out: the history alone, or a part of the logs.
    var p=f.news.Points.Last();var c1=f.CutHistory();string st=at("limpo");Directory.CreateDirectory(st);c1.Write(st,p);var report=new IntegrityReport();report.Excluded.Add("historico.csv: teste");var q=new DeltaPoint{Seq=99};c1.Settle(q,p,report);Check(c1.Delivered&&q.HistorySeq==p.HistorySeq,"historico retirado pela limpeza nao conta como entregue");
    int points=f.news.Points.Count;var x1=new DeltaResult{Point=new DeltaPoint{Seq=99,Id="x"}};foreach(var name in new[]{"novos/s/quotes.csv","sessoes/s/quotes.csv","manifesto.json","RESUMO.txt"}){var r=new IntegrityReport();r.Excluded.Add(name+": teste");f.KeepPoint(x1,r);Check(f.news.Points.Count==points&&f.newsIssue.Contains("não avançou"),"arquivo fora do ZIP segura o corte: "+name);}
    // The ZIP was made and then something failed: the place is taken by a folder, or the list of points cannot be written.
    deal();Directory.CreateDirectory(at("pasta.zip"));Pump(f.ExportNewsTo(at("pasta.zip")));Check(f.news.Points.Count==points,"ZIP que nao chegou ao destino nao move o corte");
    string list=f.NewsPath(),before=File.ReadAllText(list);File.Delete(list);if(File.Exists(list+".bak"))File.Delete(list+".bak");Directory.CreateDirectory(list);var memory=f.news.Points.Select(x=>x.Id).ToArray();Pump(f.ExportNewsTo(at("d.zip")));Check(File.Exists(at("d.zip"))&&f.news.Points.Select(x=>x.Id).SequenceEqual(memory)&&f.newsIssue.Contains("repete este período"),"ZIP pronto e corte nao gravado: "+f.newsIssue);Directory.Delete(list,true);File.WriteAllText(list,before);
    Pump(f.ExportNewsTo(at("e.zip")));var last=seqs("e.zip");Check(last.First()==p.HistorySeq+1&&last.Last()==f.news.Points.Last().HistorySeq&&last.Length==last.Last()-last.First()+1&&File.ReadAllText(Path.Combine(at("e.zip")+".aberto","novos",DiagnosticsLog.Session,"quotes.csv")).Contains("linha "+n),"a recuperacao traz o periodo inteiro");
    f.closing=true;f.journal.Store.Flush();
   }
   DiagnosticsLog.Close();Thread.Sleep(300);Directory.Delete(dir,true);
  }
  static void RedoProof(){
   // ---- The identity itself, without a window. The rows are invented.
   string dir=NewFolder(),t=Path.Combine(dir,"historico.csv");var ev=Enumerable.Range(1,30).ToDictionary(i=>(long)i,i=>"valor "+i);
   Func<long,long,List<long[]>,IEnumerable<long>,HistorySeal> seal=(after,upto,again,rows)=>{File.WriteAllText(t,HistoryStore.Header+"\r\n"+string.Concat(rows.Select(n=>string.Join(",",new object[]{n,"id"+n,"hora","2030-01-01T00:00:00.0000000Z","ao vivo","1","V","s","c","k",ev[n]}.Select(DiagnosticsLog.Cell))+"\r\n")),new UTF8Encoding(true));return HistorySeal.Of(t,after,upto,again);};
   Func<int,int,long[]> span=(a,b)=>new long[]{a,b};Func<long,IEnumerable<long>> to=n=>Enumerable.Range(1,(int)n).Select(i=>(long)i);var late=new List<long[]>{span(4,5)};
   var one=seal(10,20,null,to(20).Skip(10));Check(one.Rows==10&&one.Missing.Count==0&&one.Sha.Length==64&&seal(10,20,null,to(20)).Sha==one.Sha,"o pacote completo e a parte do periodo tem a mesma identidade");
   var a12=seal(10,20,null,to(20).Skip(10).Where(n=>n!=12));var a13=seal(10,20,null,to(20).Skip(10).Where(n=>n!=13));Check(a12.Missing.Count==a13.Missing.Count&&a12.Rows==a13.Rows&&a12.Sha!=a13.Sha&&a12.Missing.Single()[0]==12,"uma lacuna em cada, eventos diferentes");
   Check(new[]{one.Sha,seal(10,21,null,to(20).Skip(10)).Sha,seal(9,20,null,to(20).Skip(10)).Sha,seal(10,20,late,to(20).Skip(10)).Sha,seal(10,20,late,to(20).Where(n=>n>10||n==4)).Sha,seal(10,20,late,to(20).Where(n=>n>10||n==5)).Sha,seal(10,10,null,new long[0]).Sha}.Distinct().Count()==7,"limite, inicio, pendencias e ausencias entram na identidade");
   ev[15]="valor 1S";Check(seal(10,20,null,to(20).Skip(10)).Sha!=one.Sha,"conteudo do mesmo tamanho alterado");ev[15]="valor 15";ev[3]="outro";Check(seal(10,20,null,to(20)).Sha==one.Sha,"o que e de outro periodo nao entra");
   Check(Throws526(()=>seal(0,3,null,new long[]{1,1,2}))&&Throws526(()=>seal(0,3,null,new long[]{2,1}))&&Throws526(()=>{File.WriteAllText(t,"");HistorySeal.Of(t,0,3,null);})&&Throws526(()=>{File.WriteAllText(t,"a,b\r\n1,2\r\n");HistorySeal.Of(t,0,3,null);}),"tabela repetida, fora de ordem, vazia ou de outro formato nao tem identidade");
   // ---- The window: real exports, a journal that changes on the disk, and the same export asked again.
   string home=Path.Combine(dir,"app");Directory.CreateDirectory(home);DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(home,"diagnosticos-v57"));Func<string,string> at=x=>Path.Combine(home,x);int made=0;long low=0;string file=null;byte[] whole=null;string W=PortfolioRules.Shared;
   // Damages lines by number: what is written there cannot be read any more, as in a bad sector.
   Action<MainForm,long[]> damage=(f,bad)=>{f.journal.Store.Flush();var lines=File.ReadAllLines(file);foreach(var n in bad){int i=Array.FindIndex(lines,l=>l.Contains("\"Seq\":"+n+","));Check(i>=0,"linha do evento "+n);lines[i]=lines[i].Replace("\"Seq\":"+n+",","\"SeX\":"+n+",");}File.WriteAllText(file,string.Join("\n",lines)+"\n",new UTF8Encoding(false));};
   Action restore=()=>{using(var s=new FileStream(file,FileMode.Open,FileAccess.Write,FileShare.ReadWrite))s.Write(whole,0,whole.Length);};
   // Every answer is looked at in the three places: what the call returns, LEIA-ME.txt and the table inside the ZIP.
   Func<MainForm,int,string,string> redo=(f,n,say)=>{string z=at("r"+(++made)+".zip"),points=File.ReadAllText(f.NewsPath());var task=f.RedoTo(n,z);Pump(task);string read=File.ReadAllText(Path.Combine(Open526(z),"LEIA-ME.txt"));Check(File.ReadAllText(f.NewsPath())==points,say+": nao move o corte");
    Check(read.Contains(f.redoVerdict)&&(task.Result==null)==f.redoVerdict.StartsWith("Conferida")&&(task.Result==null||task.Result.EndsWith(f.redoVerdict))&&read.Contains("NÃO comprovada")==(task.Result!=null),say+": tela e LEIA-ME dizem o mesmo: "+task.Result+" / "+read);
    var p=f.news.Points.Single(x=>x.Seq==n);string table=Path.Combine(Open526(z),"historico.csv");if(task.Result==null&&p.HistorySha!=""){var from=f.news.Points.FirstOrDefault(x=>x.Id==p.Previous);Check(HistorySeal.Of(table,from==null?0:from.HistorySeq,p.HistorySeq,from==null?null:from.HistoryMissing).Sha==p.HistorySha,say+": a tabela do ZIP tem a identidade anunciada");}Check(read.Contains("Histórico permanente do período")==File.Exists(table),say+": LEIA-ME fala do que esta no ZIP");return task.Result;};
   Func<string,string> leia=z=>File.ReadAllText(Path.Combine(Open526(at(z)),"LEIA-ME.txt"));
   using(var f=Open(home)){
    int k=0;Action deal=()=>{f.books[W].History.Add(Deal(Hash(3000+k),"T"+k,true,DateTime.UtcNow,5));k++;DiagnosticsLog.Write("quotes","contexto,preco","linha "+k,1.5);};
    f.HealthHeartbeat("Inicio");deal();Pump(f.ExportNewsTo(at("n1.zip")));for(int i=0;i<6;i++)deal();Pump(f.ExportNewsTo(at("n2.zip")));var p1=f.news.Points[0];var p2=f.news.Points[1];low=p1.HistorySeq;Check(p2.HistorySeq>=low+6&&p2.HistoryFrom==low&&p2.HistorySha.Length==64&&leia("n2.zip").Contains(p2.HistorySha)&&f.newsIssue==null,"identidade registrada e escrita no pacote");
    f.journal.Store.Flush();f.journal.Store.Flush();file=Directory.GetFiles(at("historico"),"*.jsonl").Single();whole=File.ReadAllBytes(file);
    Check(redo(f,1,"primeira")==null&&redo(f,2,"legitima")==null,"reconstrucao legitima conferida: "+f.redoVerdict);
    damage(f,new[]{low+2});string r=redo(f,2,"evento perdido");Check(r!=null&&r.Contains("faltam agora: nº "+(low+2)),"evento que se perdeu: "+r);
    // An export made with that hole. Made again with the same hole it is the same; with another hole, or with the event recovered, it is not.
    f.newsFrom.SelectedIndex=1;Pump(f.ExportNewsTo(at("n3.zip")));var p3=f.news.Points[2];Check(p3.Previous==p1.Id&&p3.HistoryMissing.Single()[0]==low+2&&f.newsIssue.Contains("nº "+(low+2))&&leia("n3.zip").Contains("Ausentes"),"exportacao com lacuna avisada na tela e no pacote: "+f.newsIssue);
    Check(redo(f,3,"mesma lacuna")==null,"mesma lacuna, mesma identidade: "+f.redoVerdict);restore();damage(f,new[]{low+4});r=redo(f,3,"outra lacuna");Check(r!=null&&r.Contains("faltam agora: nº "+(low+4))&&r.Contains("agora foram lidos: nº "+(low+2)),"uma lacuna em cada, eventos diferentes: "+r);
    restore();r=redo(f,3,"recuperado");Check(r!=null&&r.Contains("agora foram lidos: nº "+(low+2))&&!r.Contains("faltam agora"),"recuperacao tambem e diferenca: "+r);
    restore();damage(f,new[]{low+2,low+4});r=redo(f,3,"mais lacunas");Check(r!=null&&r.Contains("faltam agora: nº "+(low+4))&&!r.Contains("foram lidos"),"recuperacao parcial ou perda nova: "+r);restore();
    // The content of one event changed, with the hash of its line made again: the numbers are all there.
    var all=File.ReadAllLines(file);int at3=Array.FindIndex(all,l=>l.Contains("\"Seq\":"+(low+3)+","));string line=all[at3];string prev=System.Text.RegularExpressions.Regex.Match(line,"\"anterior\":\"([^\"]*)\"").Groups[1].Value;int b0=line.IndexOf("\"evento\":")+9;string body=line.Substring(b0,line.Length-b0-1);string other=body.Replace("compra","campra").Replace("Compra","Campra");Check(other!=body,"evento de compra alterado");all[at3]="{\"hash\":\""+History.Hash(prev+other)+"\",\"anterior\":\""+prev+"\",\"evento\":"+other+"}";File.WriteAllText(file,string.Join("\n",all)+"\n",new UTF8Encoding(false));
    r=redo(f,2,"conteudo");Check(r!=null&&r.Contains("conteúdo de algum evento")&&!r.Contains("faltam"),"conteudo alterado, mesmos numeros: "+r);restore();
    // The history cannot be delivered now, and one that did not go in the original.
    try{HistoryCut.Broken=()=>true;r=redo(f,2,"indisponivel");Check(r!=null&&r.Contains("não pôde ser entregue"),"historico indisponivel: "+r);deal();f.newsFrom.SelectedIndex=0;Pump(f.ExportNewsTo(at("n4.zip")));}finally{HistoryCut.Broken=null;}
    var p4=f.news.Points[3];Check(p4.HistorySha==""&&p4.HistorySeq==p3.HistorySeq&&f.newsIssue.Contains("NÃO foi entregue")&&leia("n4.zip").Contains(f.newsIssue),"original sem historico: tela e pacote iguais: "+f.newsIssue);Check(redo(f,4,"original sem historico")==null&&f.redoVerdict.Contains("não levou o histórico"),"refeita sem historico, e isso e dito: "+f.redoVerdict);
    Pump(f.ExportTo(at("c.zip")));var p5=f.news.Points[4];Check(p5.HistorySha.Length==64&&leia("c.zip").Contains(p5.HistorySha)&&f.newsIssue==null&&redo(f,5,"completa")==null,"a completa tem identidade do periodo dela: "+f.redoVerdict);
    // An export of an earlier build: the logs can be compared, the history cannot.
    string sha=p2.HistorySha;p2.HistorySha=null;r=redo(f,2,"antiga");Check(r!=null&&r.Contains("os registros são os mesmos, mas")&&r.Contains("não pode ser comprovado"),"antiga sem identidade: "+r);p2.HistorySha=sha;
    var js=NewsJs();var old=js.Deserialize<DeltaPoint>(js.Serialize(p2).Replace("\"HistorySha\":\""+sha+"\",","").Replace("\"HistoryFrom\":"+low+",",""));Check(old.HistorySha==null&&old.HistoryFrom==0&&old.Whole(),"arquivo antigo abre sem os campos");Check(js.Deserialize<DeltaPoint>(js.Serialize(p2)).HistorySha==sha,"e o novo guarda");
    // The logs are not the ones of the original: the history being right does not hide it.
    p2.Id="0123456789abcdef";
    r=redo(f,2,"registro alterado");Check(r!=null&&r.Contains("identidade dos registros")&&!r.Contains("os registros são os mesmos"),"registro alterado: "+r);f.closing=true;f.journal.Store.Flush();
   }
   DiagnosticsLog.Close();Thread.Sleep(300);Directory.Delete(dir,true);
  }
  static string[] Table526(string zip,string name){string to=zip+".aberto";if(!Directory.Exists(to))DiagnosticZip.Extract(zip,to);string f=Path.Combine(to,name);return File.Exists(f)?CsvFile.Rows(new StringReader(File.ReadAllText(f))).Skip(1).Select(r=>r[1]).ToArray():null;}
  static void HistoryExports(){
   string dir=NewFolder(),log=Path.Combine(dir,"diagnosticos-v57");DiagnosticsLog.Close();DiagnosticsLog.Init(log);string W=PortfolioRules.Shared;Func<string,string> at=x=>Path.Combine(dir,x);int n=0;
   using(var f=Open(dir)){
    Action deal=()=>{f.books[W].History.Add(Deal(Hash(1000+n),"T"+n,true,DateTime.UtcNow,5));f.books[W].Positions.Add(new Position{Address=Hash(1000+n),Symbol="T"+n,EntryPair=Hash(77),EntryDex="pancakeswap",Cost=5,InitialCost=5,Qty=1,Created=DateTime.UtcNow});n++;DiagnosticsLog.Write("quotes","contexto,preco","linha "+n,1.5);};
    f.HealthHeartbeat("Inicio");deal();
    // A full export while trades and an automatic report keep happening. Everything born after the instant stays out.
    string reports=f.AutoFolder();Directory.CreateDirectory(reports);File.WriteAllText(Path.Combine(reports,"diagnostico-000001-20260101-000000.txt"),"antes");var task=f.ExportTo(at("a.zip"));File.WriteAllText(Path.Combine(reports,"diagnostico-000002-20260101-010000.txt"),"depois");deal();f.HistoryTrades();Pump(task);
    string A=at("a.zip.aberto");var first=Table526(at("a.zip"),"historico.csv");Check(first!=null&&File.ReadAllText(Path.Combine(A,"historico.csv")).Contains("T0")&&!File.ReadAllText(Path.Combine(A,"historico.csv")).Contains("\"\"T1\"\""),"operacao depois do instante fica fora do historico do pacote");Check(File.Exists(Path.Combine(A,"relatorios","diagnostico-000001-20260101-000000.txt"))&&!File.Exists(Path.Combine(A,"relatorios","diagnostico-000002-20260101-010000.txt")),"relatorio automatico feito depois do instante fica fora");
    string text=File.ReadAllText(Path.Combine(A,"RESUMO.txt"));Check(text.Contains("## Versão e coorte")&&text.Contains("## Pontos para investigar")&&text.Contains("coorte "+f.journal.Now.Cohort),"resumo com versao e pontos");
    // Three increments in a row: together they are the complete history.
    var parts=new List<string>(first);for(int i=0;i<3;i++){deal();Pump(f.ExportNewsTo(at("n"+i+".zip")));parts.AddRange(Table526(at("n"+i+".zip"),"historico.csv"));}deal();Pump(f.ExportTo(at("z.zip")));var whole=Table526(at("z.zip"),"historico.csv");
    long until=f.news.Points[3].HistorySeq;Check(parts.Distinct().Count()==parts.Count&&parts.SequenceEqual(whole.Take(parts.Count))&&parts.Count==until,"os incrementos somados sao o historico completo: "+parts.Count+" de "+whole.Length);
    // Exporting is not auditing.
    Check(f.news.Audits.Count==0,"exportar nao registra auditoria");Check(f.RegisterAudit(2,"lida, api_key=abcdefghijklmnop123456")&&!f.RegisterAudit(99,""),"auditoria de uma exportacao escolhida");Check(f.news.Audits.Single().Point.Seq==2&&!f.news.Audits[0].Note.Contains("abcdefghijklmnop")&&f.news.Points.Count==5,"a auditoria nao move o corte das exportacoes");
    f.journal.Store.Flush();Check(f.journal.OperationsAfter(f.news.Audits[0].Point.HistorySeq)==3,"operacoes desde a auditoria: "+f.journal.OperationsAfter(f.news.Audits[0].Point.HistorySeq));
    deal();f.newsFrom.SelectedIndex=f.news.Points.Count;Check(Convert.ToString(f.newsFrom.SelectedItem).StartsWith("Desde a auditoria"),"a lista oferece a auditoria");Pump(f.ExportNewsTo(at("d.zip")));Check(f.news.Points.Last().Previous==f.news.Audits[0].Point.Id&&File.ReadAllLines(Directory.GetFiles(Open526(at("d.zip")),"quotes.csv",SearchOption.AllDirectories).Single()).Length-1==4,"exportar desde a auditoria");
    // Shadow never becomes a simulated operation: a finished study with a result changes neither the operations nor the wallets.
    int ops=f.journal.Operations;var q=Safe(Quote(PoolA,1));q.Seen=DateTime.UtcNow.AddHours(-2);var study=ShadowStudy.Start("Moderado",q,"Criador acima do limite",f.ReplayKey(),5,.06,.8,1,40,20,q.Seen);study.LastQuote=DateTime.UtcNow.AddHours(-1);study.Net["60"]=30;f.shadowCompleted.Add(study);f.HistoryTrades();f.HealthHeartbeat("Heartbeat");f.journal.Store.Flush();
    Check(f.journal.Operations==ops&&!f.journal.Read(new HistoryFilter{Types=new[]{History.Operation}}).Any(e=>e.Text("ca")==q.Address)&&f.books[W].History.All(h=>h.Address!=q.Address),"o Shadow fica separado das operacoes simuladas");
    // The same export again gives the same content, proven by the identity of the cut.
    string points=File.ReadAllText(f.NewsPath());var redo=f.RedoTo(3,at("r.zip"));Pump(redo);Check(redo.Result==null&&File.ReadAllText(f.NewsPath())==points,"refeita e conferida, sem mover o corte: "+redo.Result);Func<string,string> raw=z=>string.Concat(Directory.GetFiles(Path.Combine(Open526(z),"novos"),"*.csv",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).Select(x=>Path.GetFileName(x)+File.ReadAllText(x)));Check(raw(at("r.zip"))==raw(at("n1.zip"))&&Table526(at("r.zip"),"historico.csv").SequenceEqual(Table526(at("n1.zip"),"historico.csv")),"mesmas linhas da original");
    // A failure while the package is written: no ZIP, no point, no event. The next one covers the same period.
    int before=f.news.Points.Count;f.journal.Store.Flush();int events=f.journal.EventsAfter(0);Pump(f.ExportNewsTo(Path.Combine(dir,"nao","existe.zip")));f.journal.Store.Flush();Check(f.news.Points.Count==before&&f.journal.EventsAfter(0)==events,"exportacao que falhou nao deixa rastro de concluida");
    // The history that does not answer never stops an export.
    try{HistoryStore.Broken=x=>true;var stage=at("sem");Directory.CreateDirectory(stage);var c=new HistoryCut{Store=f.journal.Store,Cut=new HistoryStore.Cut()};c.Cut.Done.TrySetResult(false);c.Write(stage,null);Check(File.Exists(Path.Combine(stage,"historico-ausente.txt"))&&!File.Exists(Path.Combine(stage,"historico.csv")),"pacote sai com o aviso de que falta o historico");}finally{HistoryStore.Broken=null;}
    f.closing=true;f.journal.Store.Flush();
   }
   // The ZIP is read back before the export counts as done.
   string s=at("conferir"),good=at("bom.zip");Directory.CreateDirectory(Path.Combine(s,"sub"));File.WriteAllText(Path.Combine(s,"a.txt"),"um");File.WriteAllText(Path.Combine(s,"sub","b.txt"),new string('x',100000));DiagnosticZip.Create(s,good);DiagnosticZip.Verify(s,good);File.WriteAllText(Path.Combine(s,"a.txt"),"dois");Check(Throws526(()=>DiagnosticZip.Verify(s,good)),"conteudo diferente");File.WriteAllText(Path.Combine(s,"a.txt"),"um");File.WriteAllText(Path.Combine(s,"c.txt"),"tres");Check(Throws526(()=>DiagnosticZip.Verify(s,good)),"arquivo faltando");
   DiagnosticsLog.Close();Directory.Delete(dir,true);
  }
  static string Open526(string zip){string to=zip+".aberto";if(!Directory.Exists(to))DiagnosticZip.Extract(zip,to);return to;}
  static bool Throws526(Action a){try{a();return false;}catch(Exception){return true;}}
  static void HistoryImports(){
   string root=NewFolder(),dir=Path.Combine(root,"dados"),log=Path.Combine(dir,"diagnosticos-v57");Directory.CreateDirectory(log);var now=DateTime.UtcNow;string W=PortfolioRules.Shared;string ca=Hash(501),cb=Hash(502),cd=Hash(503);
   // The package: sessions of 521 and 524, one that is also in the computer, trades that cross the update and records with holes.
   string pack=Path.Combine(root,"pacote"),logs=Path.Combine(pack,"sessoes");string a=OldSession(logs,now.AddHours(-50),5,"521","V7.3","|p","m",true),b=OldSession(logs,now.AddHours(-40),5,"524","V7.4","|p","m",false),c=OldSession(logs,now.AddHours(-20),5,"525","V7.4","|p","m",true);
   Directory.CreateDirectory(Path.Combine(log,c));foreach(var x in Directory.GetFiles(Path.Combine(logs,c)))File.Copy(x,Path.Combine(log,c,Path.GetFileName(x)));Func<Trade,string> row=t=>string.Join(",",new[]{Csv(W),Csv(t.Engine),Csv(D(t.Time)),Csv(t.Symbol),Csv(t.Address),Csv(t.Pair),Csv(""),Csv(t.Side),Raw(t.Amount),Raw(t.Pnl),Raw(t.OutcomePnl),Csv(t.Strategy),Csv(""),Raw(t.EntryMC),Csv(t.EntryProfile)});
   var t1=Deal(ca,"UM",true,now.AddHours(-49),5);var t2=Deal(ca,"UM",false,now.AddHours(-39),5.5,.5,.5);var t3=Deal(cb,"SEMCOMPRA",false,now.AddHours(-38),4,-1,-1);var t4=Deal(cd,"LOCAL",true,now.AddHours(-19),5);var other=Deal(cd,"LOCAL",true,now.AddHours(-19),5);other.Time=t4.Time;other.Amount=6;
   string head="carteira,versao,data_utc,token,ca,par,fonte,lado,valor_usd,pnl_usd,pnl_posicao_fechada,setup,tese,mc_entrada_usd,perfil_entrada";File.WriteAllLines(Path.Combine(pack,"operacoes.csv"),new[]{head,row(t1),row(t2),row(t3),row(t4),Csv(W)+",\"\",\"\",\"X\",\"\",\"\",\"\",\"Compra virtual\",,,,\"\",\"\",,\"\""},new UTF8Encoding(true));
   string zip=Path.Combine(root,"p.zip");DiagnosticZip.Create(pack,zip);string sum=Digest526(zip);DiagnosticsLog.Close();DiagnosticsLog.Init(log);
   using(var f=Open(dir)){
    f.books[W].History.Add(t4);f.HealthHeartbeat("Inicio");f.journal.Store.Flush();string wallets=f.js.Serialize(f.books),valid=f.js.Serialize(f.stability.Data);var logsBefore=Tree526(log);long rows=f.journal.Store.Rows;
    var p=f.PrepareImport(zip);Pump(p);using(var x=p.Result){Check(x.Entry.Sessions==3&&x.NewSessions==2&&x.Entry.Operations==4&&x.NewOperations==3&&x.Entry.Known==1&&x.Entry.Incomplete==1&&x.SameFiles==2&&!x.Before,"previa: "+x.Text());Check(x.Problems.Any(q=>q.Contains("SEMCOMPRA")&&q.Contains("sem a compra"))&&x.Builds.Count==3,"inconsistencia avisada: "+x.Text());f.journal.Store.Flush();Check(f.journal.Store.Rows==rows,"a previa nao grava nada");Pump(f.ApplyImport(x));}
    var ops=f.journal.Read(new HistoryFilter{Types=new[]{History.Operation}}).Select(OperationFact.Of).ToArray();Check(ops.Length==4&&ops.Single(o=>o.Address==ca&&o.Buy).Run.Build=="521"&&ops.Single(o=>o.Address==ca&&!o.Buy).Run.Build=="524"&&ops.Single(o=>o.Address==ca&&o.Buy).Origin==History.FromPackage,"cada operacao com a build e a origem que teve");
    Check(ops.Select(o=>o.Run.Cohort).Distinct().Count()>=2&&f.journal.Marks.Any(m=>m.Before.Build=="521"&&m.After.Build=="524"&&m.Impact=="nova coorte"),"motores diferentes nao se misturam");Check(f.js.Serialize(f.books)==wallets&&f.js.Serialize(f.stability.Data)==valid,"carteiras e validacao iguais");Check(Tree526(log).SequenceEqual(logsBefore)&&Digest526(zip)==sum,"registros em uso e origem intactos");
    Check(HistoryImport.Roots(f.journal.Folder).Length==1&&Directory.GetFiles(Path.Combine(f.journal.Folder,"copias"),"*.jsonl",SearchOption.AllDirectories).Length==1&&!Directory.GetDirectories(Path.Combine(f.journal.Folder,"importado"),".tmp-*").Any(),"copia de antes guardada e nada temporario");
    // Again, and again after an attempt that stopped in the middle.
    rows=f.journal.Store.Rows;for(int i=0;i<2;i++){p=f.PrepareImport(zip);Pump(p);using(var x=p.Result){Check(x.Before&&x.NewOperations==0&&x.NewSessions==0,"ja importada: "+x.Text());Pump(f.ApplyImport(x));}}f.journal.Store.Flush();Check(f.journal.Store.Rows==rows,"repetir nao duplica");
    string list=Path.Combine(f.journal.Folder,"importacoes-v1.json");var saved=HistoryImport.Load(f.journal.Folder);saved.Items[0].EndedAt="";File.WriteAllText(list,f.js.Serialize(saved));Directory.CreateDirectory(Path.Combine(f.journal.Folder,"importado",".tmp-velho"));Check(HistoryImport.Pending(f.journal.Folder).Single()=="p.zip"&&!Directory.Exists(Path.Combine(f.journal.Folder,"importado",".tmp-velho")),"importacao pela metade e avisada");p=f.PrepareImport(zip);Pump(p);using(var x=p.Result)Pump(f.ApplyImport(x));f.journal.Store.Flush();Check(f.journal.Store.Rows==rows&&HistoryImport.Pending(f.journal.Folder).Length==0,"terminar de novo nao duplica");
    // A trade with another amount is a conflict: the one in use stays.
    File.WriteAllLines(Path.Combine(pack,"operacoes.csv"),new[]{head,row(other)},new UTF8Encoding(true));File.AppendAllText(Path.Combine(logs,c,"system_health.csv"),"linha a mais\r\n");string z2=Path.Combine(root,"p2.zip");DiagnosticZip.Create(pack,z2);p=f.PrepareImport(z2);Pump(p);using(var x=p.Result){Check(x.Entry.Conflicts==1&&x.NewOperations==0&&x.LongerFiles==1,"conflito fica fora e copia mais longa e guardada a parte: "+x.Text());Pump(f.ApplyImport(x));}f.journal.Store.Flush();Check(f.journal.Operations==4,"nenhuma operacao trocada");
    // A copy of a data folder, with the wallet itself.
    string old=Path.Combine(root,"copia");string e=OldSession(Path.Combine(old,"diagnosticos-v57"),now.AddHours(-90),2,"521","V7.3","|p","m",true);var book=new Book();book.History.Add(Deal(Hash(504),"PASTA",true,now.AddHours(-89.5),5));File.WriteAllText(Path.Combine(old,Path.GetFileName(f.BookPath(W))),f.js.Serialize(book));p=f.PrepareImport(old);Pump(p);using(var x=p.Result)Pump(f.ApplyImport(x));f.journal.Store.Flush();Check(f.journal.Read(new HistoryFilter{Session=e,Types=new[]{History.Operation}}).Single().Text("token")=="PASTA","copia de pasta de dados");
    // Sources that cannot be used, and a disk that refuses.
    File.WriteAllText(Path.Combine(root,"ruim.zip"),"nao sou zip");string empty=Path.Combine(root,"vazia");Directory.CreateDirectory(empty);var cutZip=File.ReadAllBytes(zip);File.WriteAllBytes(Path.Combine(root,"cortado.zip"),cutZip.Take(cutZip.Length/2).ToArray());rows=f.journal.Store.Rows;foreach(var bad in new[]{Path.Combine(root,"ruim.zip"),empty,Path.Combine(root,"cortado.zip"),Path.Combine(root,"nada")})Check(Throws526(()=>Pump(f.PrepareImport(bad))),"origem recusada: "+Path.GetFileName(bad));f.journal.Store.Flush();Check(f.journal.Store.Rows==rows&&!Directory.GetDirectories(Path.Combine(f.journal.Folder,"importado"),".tmp-*").Any(),"origem recusada nao deixa nada");
    f.closing=true;
   }
   DiagnosticsLog.Close();DiagnosticsLog.Init(log);using(var f=Open(dir)){f.books[W].History.Add(t4);f.HealthHeartbeat("Inicio");f.journal.Store.Flush();Check(f.journal.Operations==5&&f.journal.Store.Problems.Length==0,"depois do reinicio, igual: "+f.journal.Operations);f.closing=true;}
   DiagnosticsLog.Close();Directory.Delete(root,true);
  }
  static string Digest526(string f){using(var h=System.Security.Cryptography.SHA256.Create())using(var s=File.OpenRead(f))return Convert.ToBase64String(h.ComputeHash(s));}
  static string[] Tree526(string root){DiagnosticsLog.Flush();string mine=DiagnosticsLog.Session;return Directory.GetFiles(root,"*",SearchOption.AllDirectories).Where(f=>!f.Contains(mine)).OrderBy(f=>f,StringComparer.Ordinal).Select(f=>f+Digest526(f)).ToArray();}
  static void Until526(Func<bool> done){var w=Stopwatch.StartNew();while(!done()&&w.ElapsedMilliseconds<20000){Application.DoEvents();Thread.Sleep(5);}}
  // The journal of a time in use: an hour line for each hour and some trades each day.
  static void Fill526(HistoryKeeper h,int days,int trades,DateTime end){
   var r=new Random(7);var sources=new Dictionary<string,object>();foreach(var x in new[]{"DEX Screener","GoPlus","Honeypot.is","GeckoTerminal","BNB Chain"})sources[x]=new Dictionary<string,int>{{"consultas",120},{"uteis",118},{"falhas",2}};var reasons=Enumerable.Range(0,15).ToDictionary(i=>"Motivo de rejeição número "+i,i=>100-i);var start=end.AddDays(-days);
   for(int d=0;d<days;d++){string build=(500+d/14).ToString();var run=new RunContext{Build=build,Engine="V"+d/60,Session=start.AddDays(d).ToString("yyyyMMdd-HHmmss")+"-0000000"+d%10,Config="c",Cohort="k"+d/60};
    for(int i=0;i<24;i++)h.Store.Add(HistoryKeeper.Event(History.Hour,start.AddDays(d).AddHours(i),run,"h"+d+"."+i,"ativo_s",3600,"valido_s",3500,"ciclos",118,"avaliacoes",7000,"decisoes",reasons,"rejeicoes",reasons,"erros",i%9==0?new Dictionary<string,int>{{"Erro "+d%5,1}}:new Dictionary<string,int>(),"fontes",sources));
    for(int i=0;i<trades;i++){var at=start.AddDays(d).AddMinutes(i*1440.0/trades);h.Store.Add(HistoryKeeper.Of(PortfolioRules.Shared,Deal(Hash(d*1000+i/2),"T"+i,i%2==0,at,5+r.NextDouble(),i%2==0?(double?)null:r.NextDouble()-.5,i%2==0?(double?)null:r.NextDouble()-.5),run));}
    if(d%14==0&&d>0)h.Store.Add(HistoryKeeper.From(new VersionMark{Id="m"+d,At=History.Text(start.AddDays(d)),Before=new RunContext{Build=(500+d/14-1).ToString(),Engine="V"},After=run,Reason="Mudança de build",Impact="compatível, a validação continua",Justification="O código de decisão e os parâmetros são iguais aos da build anterior."},History.Live));}
  }
  static void HistoryScreen(){
   string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"diagnosticos-v57"));
   using(var f=Open(dir)){
    f.Show();f.HealthHeartbeat("Inicio");Fill526(f.journal,30,20,DateTime.UtcNow);f.journal.Store.Flush();f.Go("Diagnósticos",6);Until526(()=>f.historyGrid.RowCount>=200);Check(f.historyGrid.RowCount==200&&f.historyMore.Enabled&&f.historyNote.Text.Contains("200 de "),"primeira pagina: "+f.historyGrid.RowCount+" "+f.historyNote.Text);
    // The version mark of this session was written before the 30 fictitious days, and it is still the newest line.
    Check(Convert.ToString(f.historyGrid.Rows[0].Cells[2].Value).Contains("→")||Convert.ToString(f.historyGrid.Rows[0].Cells[1].Value).Contains("ersão")||Convert.ToString(f.historyGrid.Rows[0].Cells[1].Value).Contains("essão"),"o mais novo vem primeiro, mesmo gravado antes: "+f.historyGrid.Rows[0].Cells[1].Value+" "+f.historyGrid.Rows[0].Cells[2].Value);
    f.historyShown+=400;f.HistoryChangedForTest();Until526(()=>f.historyGrid.RowCount==600);Check(f.historyGrid.RowCount==600,"mostrar mais");
    f.historyKind.SelectedIndex=2;Until526(()=>f.historyGrid.RowCount==3);Check(f.historyGrid.RowCount==3&&Convert.ToString(f.historyGrid.Rows[1].Cells[2].Value).Contains("→"),"linha do tempo das versoes: "+f.historyGrid.RowCount);f.historyKind.SelectedIndex=1;f.historyPeriod.SelectedIndex=1;Until526(()=>f.historyGrid.RowCount==20);Check(f.historyGrid.RowCount>=19&&f.historyGrid.RowCount<=21,"operacoes das ultimas 24 h: "+f.historyGrid.RowCount);
    f.historyPeriod.SelectedIndex=0;foreach(var x in new[]{"build","motor","coorte","sessão","estratégia","carteira"}){var c=f.historyPicks[x];Check(c.Items.Count>1,"filtro de "+x);c.SelectedIndex=c.Items.Count-1;Until526(()=>f.historyNote.Text.Contains(" de "));var v=f.HistoryView(DateTime.UtcNow);Check(new[]{v.Build,v.Engine,v.Cohort,v.Session,v.Strategy,v.Wallet}.Count(y=>y!=null)==1,"um filtro por vez: "+x);c.SelectedIndex=0;}
    f.historyKind.SelectedIndex=7;foreach(int p in new[]{4,5,6}){f.historyPeriod.SelectedIndex=p;f.HistoryView(DateTime.UtcNow);}f.historyPeriod.SelectedIndex=0;string csv=Path.Combine(dir,"lista.csv");var t=f.SaveHistoryTo(csv);Pump(t);Check(t.Result==File.ReadAllLines(csv).Length-1&&t.Result>1300,"lista salva: "+t.Result);
    // Small screens, large screens and enlarged text: every control stays inside the window and has a size.
    // Windows keeps a window inside the screen, and the test machine has a small one: it is resized the same way as for the pictures, and the size is checked.
    f.FormBorderStyle=FormBorderStyle.None;f.WindowState=FormWindowState.Normal;f.MinimumSize=Size.Empty;f.MaximumSize=new Size(6000,4000);f.Location=new Point(0,0);
    foreach(var size in new[]{new Size(1080,640),new Size(1366,768),new Size(1920,1080),new Size(2560,1440)}){f.ClientSize=size;if(Environment.OSVersion.Platform==PlatformID.Win32NT)MoveWindow(f.Handle,0,0,size.Width,size.Height,true);Application.DoEvents();Check(f.ClientSize==size,"a janela chegou a "+size+": "+f.ClientSize);f.HistoryFigures();Application.DoEvents();var page=f.historyGrid;Check(page.Height>=(size.Height<700?90:180)&&page.Width>size.Width/2,"tabela visivel em "+size+": "+page.Size);Check(f.historyFigures.Height<=size.Height*.36,"indicadores nao tomam a tela em "+size+": "+f.historyFigures.Height);
     foreach(Control c in f.historyNote.Parent.Controls)Check(c.Right<=c.Parent.Width+1||c==f.historyNote,"botao dentro da tela em "+size);}
    f.closing=true;f.Hide();
   }
   DiagnosticsLog.Close();Directory.Delete(dir,true);
  }
  void HistoryChangedForTest(){historyDrawn=-1;RenderJournal();}
  // --historico <empty folder> <package.zip>...: imports isolated copies and says what a person would see. Nothing outside the folder is written.
  internal static int HistoryTool(string dir,string[] packages){
   Directory.CreateDirectory(dir);if(Directory.GetFileSystemEntries(dir).Length>0){Console.WriteLine("A pasta precisa estar vazia.");return 1;}var h=new HistoryKeeper(Path.Combine(dir,"historico"));Action<string> size=x=>Console.WriteLine(x+": "+h.Store.Rows+" eventos, "+(h.Store.Bytes/1024)+" KB, "+h.Operations+" operacoes, "+h.Sessions+" sessoes, "+h.Marks.Length+" marcadores, problemas "+h.Store.Problems.Length);
   foreach(var p in packages)for(int i=0;i<2;i++){var w=Stopwatch.StartNew();using(var x=HistoryImport.Read(p,h,null,null)){Console.WriteLine("previa em "+w.ElapsedMilliseconds+" ms");Console.WriteLine(x.Text());w.Restart();x.Apply(new RunContext());}h.Store.Flush();size("gravado em "+w.ElapsedMilliseconds+" ms");}
   var again=new HistoryKeeper(h.Folder);again.Store.Flush();Console.WriteLine("reaberto: "+again.Store.Rows+" eventos, problemas "+again.Store.Problems.Length);foreach(var m in again.Marks)Console.WriteLine(m.At+" "+m.Before.Build+" -> "+m.After.Build+" "+m.Impact+" "+m.Changes);return 0;
  }
  static void HistorySpeed(){
   foreach(int days in new[]{7,30,90,365}){
    string dir=Path.Combine(NewFolder(),"h");var h=new HistoryKeeper(dir);var w=Stopwatch.StartNew();Fill526(h,days,40,T526.AddDays(365));double queued=w.Elapsed.TotalMilliseconds;Check(h.Store.Flush(120000),"gravado");double written=w.Elapsed.TotalMilliseconds;int all=(int)h.Store.Rows;
    GC.Collect();long before=GC.GetTotalMemory(true);w.Restart();var o=new HistoryKeeper(dir);o.Store.Flush(120000);double load=w.Elapsed.TotalMilliseconds;GC.Collect();double mb=(GC.GetTotalMemory(true)-before)/1048576.0;Check(o.Store.Rows==all&&o.Store.Problems.Length==0,"conferido");
    w.Restart();int n=o.Read(new HistoryFilter{Types=new[]{History.Operation}}).Count();double ops=w.Elapsed.TotalMilliseconds;w.Restart();int recent=o.Read(new HistoryFilter{From=T526.AddDays(364)}).Count();double day=w.Elapsed.TotalMilliseconds;w.Restart();for(int i=0;i<1000;i++)o.Store.Add(Fact(100000+i));double add=w.Elapsed.TotalMilliseconds;o.Store.Flush(60000);
    Console.WriteLine("  "+days+" dias: "+all+" eventos, "+(o.Store.Bytes/1048576.0).ToString("0.0",CultureInfo.InvariantCulture)+" MB, abrir e conferir "+load.ToString("0")+" ms, memoria "+mb.ToString("0.0",CultureInfo.InvariantCulture)+" MB, ler "+n+" operacoes "+ops.ToString("0")+" ms, ler 1 dia "+day.ToString("0")+" ms, entregar 1000 eventos "+add.ToString("0.0",CultureInfo.InvariantCulture)+" ms na tela, gravar tudo "+written.ToString("0")+" ms");
    Check(n==days*40&&recent>=24&&load<60000&&mb<80&&add<250,"dentro dos limites com "+days+" dias");GC.KeepAlive(o);Directory.Delete(Path.GetDirectoryName(dir),true);
   }
  }
 }
}
