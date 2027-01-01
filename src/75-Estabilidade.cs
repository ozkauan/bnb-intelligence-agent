using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Counters of a period: one hour of the clock (UTC) or a whole validation run. Everything is counted while it happens; nothing is estimated later.
 public sealed class StabilityHour {
  public DateTime Hour;public double UpSeconds,ValidSeconds,LostSeconds,CpuSum,CpuMax,RamSum,RamMax,LagMax;public int Beats,CpuBeats,Interruptions,Restarts,Cycles,Delayed,Failed,Missed,Audits,AuditFailures,Configs,ConfigFailures,Evaluated,Unique;public long LogsDropped;
  // Gates = the class given by the engine's answer in this cycle, also for what is already held. The approval rates come from it.
  public Dictionary<string,int> Classes=new Dictionary<string,int>(),Gates=new Dictionary<string,int>(),Reasons=new Dictionary<string,int>(),Errors=new Dictionary<string,int>(),Stops=new Dictionary<string,int>(),Kinds=new Dictionary<string,int>();public Dictionary<string,int[]> Sources=new Dictionary<string,int[]>();public List<string> Contracts=new List<string>(),Builds=new List<string>();public bool Sliced; // Sliced = the parts of this hour are kept apart, each one with who ran
  internal static void Count(Dictionary<string,int> d,string key,int n=1){int v;d.TryGetValue(key,out v);d[key]=v+n;}
  public int Different{get{return Math.Max(Unique,Contracts.Count);}}
  public bool Whole(){return Classes!=null&&Gates!=null&&Reasons!=null&&Errors!=null&&Stops!=null&&Kinds!=null&&Sources!=null&&Contracts!=null&&Builds!=null&&!Sources.Values.Any(v=>v==null||v.Length!=4);}
  public static StabilityHour Merge(IEnumerable<StabilityHour> all){
   var t=new StabilityHour();foreach(var h in all){
    t.UpSeconds+=h.UpSeconds;t.ValidSeconds+=h.ValidSeconds;t.LostSeconds+=h.LostSeconds;t.CpuSum+=h.CpuSum;t.CpuMax=Math.Max(t.CpuMax,h.CpuMax);t.RamSum+=h.RamSum;t.RamMax=Math.Max(t.RamMax,h.RamMax);t.LagMax=Math.Max(t.LagMax,h.LagMax);t.Beats+=h.Beats;t.CpuBeats+=h.CpuBeats;t.Interruptions+=h.Interruptions;t.Restarts+=h.Restarts;t.Cycles+=h.Cycles;t.Delayed+=h.Delayed;t.Failed+=h.Failed;t.Missed+=h.Missed;t.Audits+=h.Audits;t.AuditFailures+=h.AuditFailures;t.Configs+=h.Configs;t.ConfigFailures+=h.ConfigFailures;t.Evaluated+=h.Evaluated;t.LogsDropped+=h.LogsDropped;
    foreach(var x in h.Classes)Count(t.Classes,x.Key,x.Value);foreach(var x in h.Gates)Count(t.Gates,x.Key,x.Value);foreach(var x in h.Reasons)Count(t.Reasons,x.Key,x.Value);foreach(var x in h.Errors)Count(t.Errors,x.Key,x.Value);foreach(var x in h.Stops)Count(t.Stops,x.Key,x.Value);foreach(var x in h.Kinds)Count(t.Kinds,x.Key,x.Value);foreach(var x in h.Sources){int[] v;if(!t.Sources.TryGetValue(x.Key,out v))t.Sources[x.Key]=v=new int[4];for(int i=0;i<4;i++)v[i]+=x.Value[i];}t.Contracts.AddRange(h.Contracts);
   }t.Contracts=t.Contracts.Distinct().ToList();return t;
  }
 }
 // Why a validation stopped. The reason is a fixed text, so equal causes add up; the detail carries the measured value.
 public sealed class Breach {public readonly string Reason,Detail;public Breach(string reason,string detail=null){Reason=reason;Detail=detail;}}
 public enum CheckState {Valued,NoQuote,NoTax,Suspect,Investigating,Lost}
 // One open position of one wallet, in its own contract, pool and DEX. A good reading of another position never changes this one.
 public sealed class PositionCheck {
  public string Wallet,Symbol,Address,Pair,Dex;public DateTime Since,Valued;public CheckState State;
  internal string Key{get{return Wallet+"|"+ObservationResearch.Key(Address,Pair,Dex);}}
  internal DateTime Last{get{return Valued>Since?Valued:Since;}}
  public static string Label(CheckState s){switch(s){case CheckState.Valued:return "avaliada";case CheckState.NoQuote:return "sem cotação do par original";case CheckState.NoTax:return "sem imposto de venda conhecido";case CheckState.Suspect:return "liquidez suspeita";case CheckState.Investigating:return "liquidez em investigação";default:return "perda confirmada";}}
  // A price exists, but the exit rules did not finish with it.
  internal string Why{get{return State==CheckState.Valued||State==CheckState.Lost?"regras de saída não concluídas":Label(State);}}
 }
 // The services that must work during the validation. Buying and selling are not among them: a test without trades is valid.
 // Every answer is compared with the previous one before it replaces it, so a recovery never hides the silence that came before.
 // These limits belong to the validation only. The trading rules have their own and do not read anything from here.
 public sealed class ServiceState {
  public bool Scanner,Exits,Records,Blocked;
  public DateTime Collection,ScanAnswer,CycleEnd,MonitorPass,MonitorAnswer; // last usable quote of the scanner; last answer with any row, only shown; end of the last good cycle, only shown; last pass the exit monitor finished; last pass in which every request was answered
  public readonly Dictionary<string,PositionCheck> Positions=new Dictionary<string,PositionCheck>();
  public const int ScannerLimit=300,MonitorLimit=60;
  public const string ScannerOff="scanner desligado",ExitsOff="monitor de saídas desligado",Omitted="registros omitidos";
  public const string Expected="programa aberto (sem intervalo maior que 90 s), scanner ligado com cotação útil a cada 300 s ou menos, monitor de saídas ligado e funcionando a cada 60 s ou menos, cada posição aberta com avaliação válida a cada 60 s ou menos, registros gravando sem omissão";
  static bool Late(DateTime from,DateTime to,int limit){return from!=DateTime.MinValue&&(to-from).TotalSeconds>limit;}
  static string Seconds(DateTime from,DateTime to){return Math.Ceiling((to-from).TotalSeconds).ToString(CultureInfo.InvariantCulture)+" s";}
  static Breach Quiet(DateTime from,DateTime to){return Late(from,to,ScannerLimit)?new Breach("scanner sem resposta útil por mais de 300 s",Seconds(from,to)):null;}
  static Breach Idle(DateTime from,DateTime to){return Late(from,to,MonitorLimit)?new Breach("monitor de saídas sem funcionar por mais de 60 s",Seconds(from,to)):null;}
  static Breach Blind(PositionCheck p,DateTime to){return Late(p.Last,to,MonitorLimit)?new Breach("posição sem avaliação válida por mais de 60 s: "+p.Why,p.Symbol+" em "+Names.Label(p.Wallet)+", "+Seconds(p.Last,to)):null;}
  public Breach Collected(DateTime now){var b=Quiet(Collection,now);if(now>Collection)Collection=now;return b;}
  public Breach Passed(DateTime now){var b=Idle(MonitorPass,now);if(now>MonitorPass)MonitorPass=now;return b;}
  // The exit rules had what they need for this position. seen = time of the reading they used, so reading the same quote again renews nothing.
  public Breach Assessed(PositionCheck p,DateTime seen,DateTime now){
   PositionCheck old;if(!Positions.TryGetValue(p.Key,out old)){p.Since=now;p.Valued=seen;p.State=CheckState.Valued;Positions[p.Key]=p;return null;}
   var b=Blind(old,seen);if(seen>old.Valued)old.Valued=seen;old.State=CheckState.Valued;return b;
  }
  // The open positions after a pass, with what each one is missing. One that was closed leaves the list, but not before its last interval is checked.
  public Breach Sync(IEnumerable<PositionCheck> open,DateTime now){
   Breach first=null;var keys=new HashSet<string>();foreach(var p in open){keys.Add(p.Key);PositionCheck old;if(Positions.TryGetValue(p.Key,out old))old.State=p.State;else{p.Since=now;Positions[p.Key]=p;}}
   foreach(var x in Positions.Where(x=>!keys.Contains(x.Key)).ToArray()){first=first??Blind(x.Value,now);Positions.Remove(x.Key);}return first;
  }
  public Breach Problem(DateTime now){
   if(!Scanner)return new Breach(ScannerOff);if(!Exits)return new Breach(ExitsOff);if(Blocked)return new Breach("monitor de saídas parado: armazenamento bloqueado");if(!Records)return new Breach(Omitted);
   if(Collection==DateTime.MinValue)return new Breach("aguardando a primeira resposta útil do scanner");if(MonitorPass==DateTime.MinValue)return new Breach("aguardando a primeira passagem do monitor de saídas");
   return Quiet(Collection,now)??Idle(MonitorPass,now)??Positions.Values.OrderBy(p=>p.Last).Select(p=>Blind(p,now)).FirstOrDefault(b=>b!=null);
  }
  static string Ago(DateTime d,DateTime now){return d==DateTime.MinValue?"nenhuma":"há "+Math.Max(0,Math.Floor((now-d).TotalSeconds)).ToString(CultureInfo.InvariantCulture)+" s";}
  public string Text(DateTime now){
   var blind=Positions.Values.Where(p=>p.State!=CheckState.Valued||Late(p.Last,now,MonitorLimit)).OrderBy(p=>p.Last).ToArray();
   return "Scanner "+(Scanner?"ligado":"desligado")+". Última coleta útil: "+Ago(Collection,now)+(ScanAnswer>Collection?". Última resposta, sem cotação aproveitável: "+Ago(ScanAnswer,now):"")+". Último ciclo concluído: "+Ago(CycleEnd,now)+".\nMonitor de saídas "+(!Exits?"desligado":Blocked?"parado":Idle(MonitorPass,now)!=null?"sem funcionar":"ligado")+". Última passagem: "+Ago(MonitorPass,now)+". Última resposta completa da fonte: "+Ago(MonitorAnswer,now)+". Posições avaliadas: "+(Positions.Count-blind.Length)+" de "+Positions.Count+"."+(blind.Length==0?"":" Sem avaliação: "+string.Join("; ",blind.Take(5).Select(p=>p.Symbol+" em "+Names.Label(p.Wallet)+", "+p.Why+", última "+(p.Valued==DateTime.MinValue?"nenhuma":Ago(p.Valued,now))))+(blind.Length>5?" e mais "+(blind.Length-5):"")+".");
  }
  public static readonly string PositionHeader="carteira,token,ca,par,dex,estado,ultima_avaliacao_utc,segundos_sem_avaliacao,observada_desde_utc";
  public string Csv(DateTime now){var b=new StringBuilder(PositionHeader+"\r\n");foreach(var p in Positions.Values.OrderBy(p=>p.Key,StringComparer.Ordinal))b.Append(string.Join(",",new object[]{p.Wallet,p.Symbol,p.Address,p.Pair,p.Dex,PositionCheck.Label(p.State),p.Valued==DateTime.MinValue?(object)null:p.Valued,Math.Max(0,(now-p.Last).TotalSeconds),p.Since}.Select(DiagnosticsLog.Cell))).Append("\r\n");return b.ToString();}
 }
 // A stretch of one build with every expected service working, and only what happened inside it.
 public sealed class ValidationRun {
  public string Build,Stop,Cohort;public DateTime Start,End;public StabilityHour Totals=new StabilityHour();
  // Since build 526. Counted = seconds measured by a counter that ignores changes of the clock. Null = a stretch of an earlier build, measured by the clock.
  // Paused = the time between closing one build and working again in a compatible one. It is inside Start and End and never inside Counted.
  public double? Counted;public double PausedSeconds;public List<string> Builds;
  // Who ran at the end of the stretch, and the counter of the computer at that moment. Only a stretch that waits (Held) needs them: reopening checks everything again from its own origin.
  public RunContext From;public Dictionary<string,string> Parts;public double Tick;
  public bool Aside; // measured by an earlier rule of counting that was not proven equal: kept to be read, never used as the validation
  internal TimeSpan Length{get{return Counted.HasValue?TimeSpan.FromSeconds(Counted.Value):End.ToUniversalTime()-Start.ToUniversalTime();}}internal bool Complete{get{return Length.TotalHours>=StabilityLog.Target;}}
 }
 public sealed class ValidationStop {public DateTime When;public string Build,Reason,Detail,Cohort;public double Hours;internal string Text{get{return Reason+(string.IsNullOrEmpty(Detail)?"":" ("+Detail+")");}}}
 // The part of one hour of the clock that belongs to one build, engine, set of parameters and session. It stays here until the permanent history has it.
 public sealed class HourSlice {public RunContext Run=new RunContext();public DateTime From,To;public bool Earlier;public StabilityHour Of=new StabilityHour();}
 public sealed class StabilityData {public int Schema=2;public DateTime LastBeat,StreakStart,BestStart,BestEnd;public string BestBuild;public ValidationRun Run;public List<ValidationRun> Runs=new List<ValidationRun>();public List<ValidationStop> Stops=new List<ValidationStop>();public List<StabilityHour> Hours=new List<StabilityHour>();
  // Held = a stretch that waits for the services of a compatible build. EarlierSeconds = open time recorded before the cohorts existed.
  public ValidationRun Held;public List<CohortTime> Cohorts=new List<CohortTime>();public double EarlierSeconds=-1;public List<HourSlice> Slices=new List<HourSlice>();
  public bool Whole(){return Slices!=null&&Slices.All(x=>x!=null&&x.Run!=null&&x.Of!=null&&x.Of.Whole())&&(Held==null||Held.Totals!=null&&Held.Totals.Whole())&&Cohorts!=null&&Cohorts.All(c=>c!=null&&c.Id!=null&&c.Builds!=null)&&Hours!=null&&Runs!=null&&Stops!=null&&Hours.All(h=>h!=null&&h.Whole())&&Runs.All(r=>r!=null&&r.Totals!=null&&r.Totals.Whole())&&(Run==null||Run.Totals!=null&&Run.Totals.Whole());}
 }
 // Two different answers. Open time: how long the program stayed open, of any build. Validation: 72 hours in a row of THIS build with the services working.
 public sealed class StabilityLog {
  public const int Target=72,Keep=24*14;public static readonly TimeSpan Gap=TimeSpan.FromSeconds(90);
  public StabilityData Data=new StabilityData();readonly Dictionary<string,int[]> last=new Dictionary<string,int[]>();readonly Dictionary<string,long> lastKinds=new Dictionary<string,long>();bool begun;readonly string build;public string Waiting;public ServiceState Services;public Action<ValidationStop> OnStop;public StabilityLog(string number){build=number;}
  // ---- Cohort. Without one (old files and some tests) a stretch belongs to its build, as before.
  public static readonly TimeSpan PauseLimit=TimeSpan.FromMinutes(30);public const double ClockJump=30,ClockNote=5;
  // Seconds of a counter that starts with the computer and does not follow the clock of Windows. It goes on while the program is closed. Null = not available.
  public Func<double> Uptime;bool cleared;readonly List<HourSlice> unnamed=new List<HourSlice>(); // unnamed = parts counted before the program knew who runs. cleared = the stretch that waits was checked by THIS opening of the program
  RunContext who; // who runs now. Null until the program knows it
  public string Cohort;public Action<ValidationRun,double> OnResume;public Action<double> OnClock;
  bool Mine(string b,string cohort){return string.IsNullOrEmpty(Cohort)||string.IsNullOrEmpty(cohort)?b==build:cohort==Cohort;}
  public CohortTime Time{get{return string.IsNullOrEmpty(Cohort)?null:Data.Cohorts.FirstOrDefault(c=>c.Id==Cohort);}}
  // Called when the program opens and when the parameters change, before the next beat. verdict = null when only the parameters changed.
  // The stretch of an earlier build waits for the services only when the new build was proven compatible and the earlier one was closed normally.
  // before and parts = the last run and its code, as recorded. steady = the stretch in progress was proven to have had one set of parameters since it began.
  public void Enter(RunContext run,Compatibility.Verdict verdict,bool closedWell,DateTime now,RunContext before=null,Dictionary<string,string> parts=null,bool steady=true){
   foreach(var x in unnamed)x.Run=run.Copy();unnamed.Clear();who=run.Copy();
   if(Data.EarlierSeconds<0)Data.EarlierSeconds=Data.Hours.Sum(h=>h.UpSeconds);bool changed=Cohort!=null&&Cohort!=run.Cohort;if(changed){Release(now,"parâmetros do agente alterados",null);Stop(now,new Breach("parâmetros do agente alterados"));}
   var r=Data.Run;if(!begun&&r!=null&&verdict!=null&&verdict.KeepsCohort&&string.IsNullOrEmpty(r.Cohort)&&steady&&(before==null||before.Build==r.Build))r.Cohort=run.Cohort;Cohort=run.Cohort;var c=Time;
   if(c==null){
    Data.Cohorts.Add(c=new CohortTime{Id=run.Cohort,Engine=run.Engine,Config=run.Config,FirstAt=History.Text(now),LastAt=History.Text(now),Why=verdict==null?"Os parâmetros do agente mudaram.":verdict.Why});
    // The stretch in progress began before this record: it is the only earlier time known to belong here.
    if(!begun&&r!=null&&r.Cohort==run.Cohort){c.FirstAt=History.Text(r.Start);c.UpSeconds=c.ValidSeconds=r.Length.TotalSeconds;Data.EarlierSeconds=Math.Max(0,Data.EarlierSeconds-c.UpSeconds);c.Builds.Add(r.Build);}
   }
   if(!c.Builds.Contains(run.Build))c.Builds.Add(run.Build);if(!begun)c.Sessions++;
   // The rule of the counting changed without a proof: the decisions are the same, but the time already counted is not added to the new one.
   if(!begun&&verdict!=null&&verdict.Change==Change.Recount){c.SetAside+=c.ValidSeconds;c.ValidSeconds=0;c.BestSeconds=0;foreach(var x in Data.Runs.Concat(new[]{r,Data.Held}).Where(x=>x!=null&&x.Cohort==Cohort))x.Aside=true;}
   if(begun){if(changed)cleared=true;return;}
   if(Data.Held!=null){
    // It was already waiting when the program closed. What was proven then does not hold now: everything is checked again, from the origin of the stretch to this opening.
    string no=Refused(Data.Held,run,verdict,closedWell,now);if(no!=null)Release(now,no,null);
   }else if(r!=null&&verdict!=null&&verdict.Change==Change.Compatible&&closedWell&&r.Cohort==Cohort&&!r.Complete){
    if(ClockMoved(r,now)){Stop(now,new Breach("relógio do computador alterado com o programa fechado"));}else{r.From=before==null?null:before.Copy();r.Parts=parts;Data.Held=r;Data.Run=null;}
   }else if(r!=null&&verdict!=null&&verdict.Change==Change.Compatible&&closedWell&&!steady&&string.IsNullOrEmpty(r.Cohort)&&!r.Complete)Stop(now,new Breach("trecho anterior sem prova dos mesmos parâmetros"));
   cleared=true;
  }
  // Null = it may go on waiting for the services. The limit of the pause and the clock are checked again at every beat.
  string Refused(ValidationRun r,RunContext run,Compatibility.Verdict verdict,bool closedWell,DateTime now){
   if(!closedWell)return "queda antes da retomada";
   if(verdict==null||!verdict.KeepsTime)return "versão ou parâmetros incompatíveis antes da retomada";
   if(verdict.Change==Change.Same)return "programa reiniciado antes da retomada";
   if(string.IsNullOrEmpty(r.Cohort)||r.Cohort!=run.Cohort)return "coorte diferente antes da retomada";
   if(r.From==null||r.Parts==null||r.From.Build!=r.Build)return "origem do trecho sem registro";
   // Two compatible updates in a row are not a proof about the first and the last: they are compared directly.
   if(!Compatibility.Judge(r.From,r.Parts,run,Compatibility.Current).KeepsTime)return "sem prova de compatibilidade com a origem do trecho";
   return ClockMoved(r,now)?"relógio do computador alterado com o programa fechado":null;
  }
  // The pause measured by the clock against the counter of the computer. After a restart of the computer the counter begins again: then it only shows that the pause cannot be shorter than it.
  bool ClockMoved(ValidationRun r,DateTime now){
   if(Uptime==null||r.Tick<=0)return false;double up=Uptime(),away=(now-r.End.ToUniversalTime()).TotalSeconds;return up>=r.Tick?Math.Abs(away-(up-r.Tick))>ClockJump:up>away+ClockJump;
  }
  void Release(DateTime now,string why,string detail){var r=Data.Held;if(r==null)return;Data.Held=null;var open=Data.Run;Data.Run=r;Stop(now,new Breach(why,detail));Data.Run=open;}
  public StabilityHour At(DateTime now){
   var key=new DateTime(now.Year,now.Month,now.Day,now.Hour,0,0,DateTimeKind.Utc);var h=Data.Hours.Count==0?null:Data.Hours[Data.Hours.Count-1];if(h==null||h.Hour.ToUniversalTime()!=key)h=Data.Hours.FirstOrDefault(x=>x.Hour.ToUniversalTime()==key);
   if(h==null){h=new StabilityHour{Hour=key};Data.Hours.Add(h);if(Data.Hours.Count>Keep)Data.Hours.RemoveAt(0);}return h;
  }
  // The same numbers, kept apart for who produced them. An hour may have several: an update, a new set of parameters or a restart in the middle of it.
  StabilityHour Slice(DateTime now){
   var h=At(now);var run=who??new RunContext{Build=build};
   if(!h.Sliced){h.Sliced=true;if(h.Beats+h.Evaluated+h.UpSeconds>0){var old=StabilityHour.Merge(new[]{h});old.Hour=h.Hour;Data.Slices.Add(new HourSlice{Earlier=true,Run=new RunContext{Build=h.Builds.Count==1?h.Builds[0]:""},From=h.Hour,To=now,Of=old});}}
   var s=Data.Slices.LastOrDefault(x=>!x.Earlier&&x.Of.Hour.ToUniversalTime()==h.Hour.ToUniversalTime()&&x.Run.Session==run.Session&&x.Run.Build==run.Build&&x.Run.Config==run.Config&&x.Run.Cohort==run.Cohort&&x.Run.Engine==run.Engine);
   if(s==null||who==null&&!unnamed.Contains(s)){Data.Slices.Add(s=new HourSlice{Run=run.Copy(),From=now,Of=new StabilityHour{Hour=h.Hour}});if(who==null)unnamed.Add(s);}if(now>s.To.ToUniversalTime())s.To=now;return s.Of;
  }
  void Both(DateTime now,Action<StabilityHour> what){var part=Slice(now);what(At(now));what(part);}
  // Adds to the hour of the clock and to the validation in progress, so the totals of the validation cover exactly its own time.
  public void Add(DateTime now,Action<StabilityHour> what){Both(now,what);if(begun&&Data.Run!=null&&Mine(Data.Run.Build,Data.Run.Cohort))what(Data.Run.Totals);}
  // Called every 30 seconds. A silence longer than 90 seconds (closed, crashed, computer asleep) ends the stretch.
  // elapsed = seconds since the previous beat by a counter that does not follow the clock of Windows. Without it, the clock is all there is.
  public void Beat(DateTime now,ServiceState services=null,double? elapsed=null){
   Slice(now);var h=At(now);var before=Data.LastBeat.ToUniversalTime();bool first=Data.LastBeat==DateTime.MinValue;double clock=first?0:(now-before).TotalSeconds,silence=begun&&elapsed.HasValue?elapsed.Value:clock,jump=begun?clock-silence:0;Breach cut=null;var c=Time;if(!h.Builds.Contains(build))h.Builds.Add(build);
   if(!begun){begun=true;cut=new Breach("programa reiniciado");if(!first)Both(now,x=>{x.Restarts++;x.Interruptions++;x.LostSeconds+=Math.Max(0,silence);});Data.StreakStart=now;}
   else if(silence<0||silence>Gap.TotalSeconds){cut=new Breach(silence<0?"relógio do computador voltou":"programa sem registro por mais de 90 s",Math.Ceiling(Math.Abs(silence)).ToString(CultureInfo.InvariantCulture)+" s");Both(now,x=>{x.Interruptions++;x.LostSeconds+=Math.Max(0,silence);});Data.StreakStart=now;}
   else{
    Both(now,x=>x.UpSeconds+=silence);if(c!=null)c.UpSeconds+=silence;if(Math.Abs(jump)>ClockNote&&OnClock!=null)OnClock(jump);
    // The ages of the quotes are measured with this clock. After a big change they mean nothing, so the stretch ends, but the program was running.
    if(Math.Abs(jump)>ClockJump){cut=new Breach("relógio do computador alterado",(jump>0?"adiantou ":"voltou ")+Math.Round(Math.Abs(jump)).ToString(CultureInfo.InvariantCulture)+" s");Data.StreakStart=now;}
   }
   Data.LastBeat=now;if(c!=null&&now>History.Time(c.LastAt))c.LastAt=History.Text(now);if(now-Data.StreakStart.ToUniversalTime()>Data.BestEnd.ToUniversalTime()-Data.BestStart.ToUniversalTime()){Data.BestStart=Data.StreakStart;Data.BestEnd=now;Data.BestBuild=build;}
   if(cut!=null)Stop(now,cut);
   if(Data.Held!=null){var away=now-Data.Held.End.ToUniversalTime();if(!cleared)Release(now,"retomada sem verificação da origem",null);else if(ClockMoved(Data.Held,now))Release(now,"relógio do computador alterado durante a atualização",null);else if(away<TimeSpan.Zero)Release(now,"relógio do computador voltou durante a atualização",null);else if(away>PauseLimit)Release(now,"atualização sem retomada em 30 minutos",Fmt.Span(away));}
   if(services==null)return;var problem=services.Problem(now);Waiting=problem==null?null:problem.Reason;if(problem!=null){Stop(now,problem);return;}
   if(Data.Held!=null){
    var r=Data.Held;Data.Held=null;double away=(now-r.End.ToUniversalTime()).TotalSeconds;if(!r.Counted.HasValue)r.Counted=r.Length.TotalSeconds;if(r.Builds==null)r.Builds=new List<string>{r.Build};if(!r.Builds.Contains(build))r.Builds.Add(build);
    r.Build=build;r.PausedSeconds+=away;r.End=now;r.From=null;r.Parts=null;r.Tick=Uptime==null?0:Uptime();Data.Run=r;if(c!=null)c.Resumes++;if(OnResume!=null)OnResume(r,away);return;
   }
   if(Data.Run==null)Data.Run=new ValidationRun{Build=build,Cohort=Cohort,Counted=0,Start=now,End=now,Tick=Uptime==null?0:Uptime()};
   else{var r=Data.Run;if(!r.Counted.HasValue)r.Counted=r.Length.TotalSeconds;r.Counted+=silence;r.End=now;r.Tick=Uptime==null?0:Uptime();Both(now,x=>x.ValidSeconds+=silence);r.Totals.ValidSeconds+=silence;r.Totals.UpSeconds+=silence;if(c!=null)c.ValidSeconds+=silence;}
  }
  // Something ended the stretch between two beats: it is written now, because the next beat may find everything working again.
  public void Note(DateTime now,Breach why){if(!begun||why==null)return;Waiting=why.Reason;Stop(now,why);}
  // The best stretch of each build is kept with its totals. The build in use never inherits the stretch of another.
  void Stop(DateTime now,Breach why){
   var r=Data.Run;if(r==null)return;Data.Run=null;var owner=Data.Cohorts.FirstOrDefault(x=>x.Id==r.Cohort);if(owner!=null){owner.Interruptions++;StabilityHour.Count(owner.Stops,why.Reason);if(!r.Aside&&r.Length.TotalSeconds>owner.BestSeconds)owner.BestSeconds=r.Length.TotalSeconds;}var stop=new ValidationStop{When=now,Build=r.Build,Cohort=r.Cohort,Reason=why.Reason,Detail=why.Detail,Hours=r.Length.TotalHours};r.Stop=stop.Text;r.Totals.Unique=r.Totals.Different;r.Totals.Contracts.Clear();Both(now,x=>StabilityHour.Count(x.Stops,why.Reason));Data.Stops.Add(stop);if(Data.Stops.Count>200)Data.Stops.RemoveAt(0);
   var best=Data.Runs.FirstOrDefault(x=>x.Build==r.Build&&(x.Cohort??"")==(r.Cohort??""));if(best==null||best.Length<r.Length){if(best!=null)Data.Runs.Remove(best);Data.Runs.Add(r);if(Data.Runs.Count>20)Data.Runs.RemoveAt(0);}
   if(OnStop!=null)OnStop(stop);
  }
  public void Process(DateTime now,double? cpu,long ram,double lag,long dropped){Add(now,h=>{h.Beats++;if(cpu.HasValue){h.CpuSum+=cpu.Value;h.CpuBeats++;h.CpuMax=Math.Max(h.CpuMax,cpu.Value);}h.RamSum+=ram;h.RamMax=Math.Max(h.RamMax,ram);h.LagMax=Math.Max(h.LagMax,lag);h.LogsDropped+=dropped;});}
  // The counters of the sources only grow during a session: each call adds what is new.
  public void Sources(DateTime now,IEnumerable<SourceHealth> all){
   foreach(var s in all){int[] was;if(!last.TryGetValue(s.Name,out was))was=new int[4];var next=new[]{s.Sent,s.Answered,s.Usable,s.Failed};var old=was;string name=s.Name;Add(now,h=>{int[] sum;if(!h.Sources.TryGetValue(name,out sum))h.Sources[name]=sum=new int[4];for(int i=0;i<4;i++)sum[i]+=Math.Max(0,next[i]-old[i]);});last[name]=next;
    foreach(var k in s.Kinds())Grew(now,name+": "+k.Key,k.Value);}
  }
  void Grew(DateTime now,string key,long total){long before;lastKinds.TryGetValue(key,out before);lastKinds[key]=total;if(total>before)Add(now,h=>StabilityHour.Count(h.Kinds,key,(int)(total-before)));}
  // Quotes are counted by pool, and one answer brings many: they are never added to the answers.
  const string QuoteKind="Cotacoes: ";
  public void Quotes(DateTime now,long[] judged){Grew(now,QuoteKind+"nova",judged[(int)Photo.New]);Grew(now,QuoteKind+"repetida pela fonte",judged[(int)Photo.Repeated]);Grew(now,QuoteKind+"descartada por ser antiga",judged[(int)Photo.Older]);Grew(now,QuoteKind+"descartada por ordem incerta",judged[(int)Photo.Unsure]);}
  public void Funnel(Funnel f){Add(DateTime.UtcNow,h=>{
   h.Evaluated+=f.Total;var known=new HashSet<string>(h.Contracts);
   foreach(var r in f.Rows){StabilityHour.Count(h.Classes,r.Class.Key);StabilityHour.Count(h.Gates,r.Gate.Key);string a=(r.Token.Address??"").ToLowerInvariant();if(a.Length>=14&&known.Add(a.Substring(2,12)))h.Contracts.Add(a.Substring(2,12));if(r.Reason==null||r.Class.Group==FunnelGroup.Ongoing)continue;string why=r.Reason.StartsWith("Nenhum perfil: ",StringComparison.Ordinal)?r.Reason.Substring(15):r.Reason;if(h.Reasons.ContainsKey(why)||h.Reasons.Count<60)StabilityHour.Count(h.Reasons,why);else StabilityHour.Count(h.Reasons,"Outros motivos");}
  });}
  public void Error(string type){Add(DateTime.UtcNow,h=>StabilityHour.Count(h.Errors,type));}
  public TimeSpan Streak{get{return Data.LastBeat==DateTime.MinValue?TimeSpan.Zero:Data.LastBeat.ToUniversalTime()-Data.StreakStart.ToUniversalTime();}}
  public TimeSpan Best{get{return Data.BestEnd.ToUniversalTime()-Data.BestStart.ToUniversalTime();}}
  // The longest validation of the build in use, open or closed.
  public ValidationRun Official{get{return Data.Runs.Concat(new[]{Data.Run}).Where(r=>r!=null&&!r.Aside&&Mine(r.Build,r.Cohort)).OrderByDescending(r=>r.Length).FirstOrDefault();}}
  public ValidationRun Current{get{return Data.Run!=null&&Mine(Data.Run.Build,Data.Run.Cohort)?Data.Run:null;}}
  public bool Complete{get{var r=Official;return r!=null&&r.Complete;}}
  // The last 72 hours of the clock that have a record. It is a view of the recent past, not the test.
  public StabilityHour[] Window(){if(Data.Hours.Count==0)return new StabilityHour[0];var from=Data.Hours.Max(h=>h.Hour.ToUniversalTime()).AddHours(-(Target-1));return Data.Hours.Where(h=>h.Hour.ToUniversalTime()>=from).OrderBy(h=>h.Hour).ToArray();}
  static string N(double v,string f="0.0"){return v.ToString(f,CultureInfo.InvariantCulture);}
  public static readonly string Header="hora_utc,builds,ativo_min,cobertura_pct,interrupcoes,sem_registro_min,reinicios,ciclos,ciclos_atrasados,ciclos_falhos,ciclos_perdidos,contratos_unicos,avaliacoes,aprovadas_mercado_pct,aprovadas_contrato_pct,aprovadas_confirmacao_pct,elegiveis,motivo_principal,auditorias_ok,auditorias_falha,compras,vendas,resultado_liquido,cpu_media,cpu_max,ram_media_mb,ram_max_mb,maior_atraso_tela_ms,erros,erros_detalhe,falhas_por_fonte,configuracoes,configuracoes_falhas,registros_omitidos,em_confirmacao_ou_fila,posicoes,validacao_min,paradas_validacao";
  static readonly FunnelGroup[] Order={FunnelGroup.Research,FunnelGroup.Data,FunnelGroup.Market,FunnelGroup.Contract,FunnelGroup.Audit,FunnelGroup.Confirmation,FunnelGroup.Setup,FunnelGroup.Wallet,FunnelGroup.Approved};
  public static double? Passed(StabilityHour h,int stage){if(h.Evaluated==0)return null;int cut=stage==0?3:stage==1?5:6;return 100.0*h.Gates.Where(x=>Array.IndexOf(Order,FunnelClass.Get(x.Key).Group)>=cut).Sum(x=>x.Value)/h.Evaluated;}
  static string Top(Dictionary<string,int> d){return d.Count==0?"":d.OrderByDescending(x=>x.Value).First().Key;}
  static Trade[] Between(DateTime from,DateTime to,Trade[] all){return all.Where(t=>t.Time.ToUniversalTime()>=from&&t.Time.ToUniversalTime()<to).ToArray();}
  static int Of(StabilityHour h,params string[] keys){return keys.Sum(k=>{int v;h.Classes.TryGetValue(k,out v);return v;});}
  static string List(Dictionary<string,int> d){return string.Join("; ",d.Select(x=>x.Key+": "+x.Value));}
  public object[] Values(StabilityHour h,Trade[] trades){
   var from=h.Hour.ToUniversalTime();var t=Between(from,from.AddHours(1),trades);
   return new object[]{from,string.Join(" ",h.Builds),h.UpSeconds/60,Math.Min(100,h.UpSeconds/36),h.Interruptions,h.LostSeconds/60,h.Restarts,h.Cycles,h.Delayed,h.Failed,h.Missed,h.Contracts.Count,h.Evaluated,Passed(h,0),Passed(h,1),Passed(h,2),Of(h,"elegivel"),Top(h.Reasons),h.Audits,h.AuditFailures,t.Count(x=>x.Side=="Compra virtual"),t.Count(x=>x.Side=="Venda virtual"),t.Sum(x=>x.Pnl??0),h.CpuBeats==0?(double?)null:h.CpuSum/h.CpuBeats,h.CpuMax,h.Beats==0?(double?)null:h.RamSum/h.Beats/1048576,h.RamMax/1048576,h.LagMax,h.Errors.Sum(x=>x.Value),List(h.Errors),string.Join("; ",h.Sources.Where(x=>x.Value[3]>0).Select(x=>x.Key+": "+x.Value[3]+" de "+x.Value[0])),h.Configs,h.ConfigFailures,h.LogsDropped,Of(h,"confirmando","fila"),Of(h,"posicao"),h.ValidSeconds/60,List(h.Stops)};
  }
  public string Csv(Trade[] trades){var b=new StringBuilder(Header+"\r\n");foreach(var h in Data.Hours.OrderBy(x=>x.Hour))b.Append(string.Join(",",Values(h,trades).Select(DiagnosticsLog.Cell))).Append("\r\n");return b.ToString();}
  // One line for the best validation of each build and one for the stretch in progress.
  public static readonly string RunHeader="build,build_atual,situacao,inicio_utc,fim_utc,horas,concluida_72h,ciclos,ciclos_falhos,ciclos_atrasados,contratos_unicos,avaliacoes,auditorias_ok,auditorias_falha,compras,vendas,erros,registros_omitidos,motivo_da_parada,coorte,builds_do_trecho,pausa_s";
  public string RunsCsv(Trade[] trades){
   var b=new StringBuilder(RunHeader+"\r\n");foreach(var r in Data.Runs.Concat(new[]{Data.Held,Data.Run}).Where(r=>r!=null).OrderBy(r=>r.Start)){var h=r.Totals;var t=Between(r.Start.ToUniversalTime(),r.End.ToUniversalTime(),trades);b.Append(string.Join(",",new object[]{r.Build,r.Build==build,r==Data.Run?"em andamento":r==Data.Held?"pausada":"encerrada",r.Start,r.End,r.Length.TotalHours,r.Complete,h.Cycles,h.Failed,h.Delayed,h.Different,h.Evaluated,h.Audits,h.AuditFailures,t.Count(x=>x.Side=="Compra virtual"),t.Count(x=>x.Side=="Venda virtual"),h.Errors.Sum(x=>x.Value),h.LogsDropped,r.Stop,r.Cohort,r.Builds==null?r.Build:string.Join(" ",r.Builds),r.PausedSeconds}.Select(DiagnosticsLog.Cell))).Append("\r\n");}return b.ToString();
  }
  // Every recorded interruption, the same list the screen and the report use.
  public static readonly string StopHeader="quando_utc,build,motivo,detalhe,horas_do_trecho";
  public string StopsCsv(){var b=new StringBuilder(StopHeader+"\r\n");foreach(var x in Data.Stops)b.Append(string.Join(",",new object[]{x.When,x.Build,x.Reason,x.Detail,x.Hours}.Select(DiagnosticsLog.Cell))).Append("\r\n");return b.ToString();}
  static string Stamp(DateTime d){return d.ToUniversalTime().ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture);}
  static string Period(ValidationRun r){return Fmt.Span(r.Length)+", de "+Stamp(r.Start)+" a "+Stamp(r.End)+" UTC"+(r.PausedSeconds>0?", sem contar "+Fmt.Span(TimeSpan.FromSeconds(r.PausedSeconds))+" de atualização":"")+(r.Builds!=null&&r.Builds.Count>1?", builds "+string.Join(" e ",r.Builds)+" com as mesmas regras":"");}
  public string Verdict{get{
   var r=Official;var now=Current;string head="Estabilidade de 72 horas seguidas da build "+build+": ";if(r!=null&&r.Complete)return head+"concluída. "+Period(r)+".";
   var stop=Data.Stops.LastOrDefault(x=>Mine(x.Build,x.Cohort));return head+"pendente. "+(now!=null?"Trecho atual: "+Fmt.Span(now.Length)+", desde "+Stamp(now.Start)+" UTC.":(Data.Held!=null?"Pausada pela atualização, com "+Fmt.Span(Data.Held.Length)+" guardados: ":"Parada agora: ")+(Waiting??"aguardando a primeira coleta")+".")+(r!=null&&r!=now?" Maior trecho: "+Fmt.Span(r.Length)+".":"")+(stop!=null?" Interrupções: "+Data.Stops.Count(x=>Mine(x.Build,x.Cohort))+". Última interrupção: "+stop.Text+", em "+Stamp(stop.When)+" UTC.":"");}}
  static string Top(Dictionary<string,int> d,int n){return string.Join("; ",d.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Take(n).Select(x=>x.Key+" ("+x.Value+")"));}
  // The other indicator: everything observed under these rules, added up. It never completes the 72 hours in a row, and they never complete it.
  public string Observation{get{
   var c=Time;if(c==null)return "Observação acumulada: aguardando a identificação da coorte.";Func<double,string> h=s=>Fmt.Span(TimeSpan.FromSeconds(s));
   return "Observação válida acumulada da coorte "+c.Id+": "+h(c.ValidSeconds)+" de "+Target+" horas"+(c.Observed?", meta alcançada":"")+". Aberto sem todos os serviços: "+h(c.IdleSeconds)+". Sem observação: "+h(c.NoDataSeconds)+". Interrupções: "+c.Interruptions+(c.Stops.Count==0?"":", por "+Top(c.Stops,3))+"."+(c.SetAside>0?" De uma regra de contagem anterior, fora da soma: "+h(c.SetAside)+".":"")+" A soma não prova funcionamento contínuo nem rentabilidade.";}}
  public static readonly string CohortHeader="coorte,coorte_atual,motor,configuracao,builds,inicio_utc,fim_utc,calendario_h,aberto_h,observacao_valida_acumulada_h,meta_h,acumulado_concluido,aberto_sem_servicos_h,sem_observacao_h,trecho_atual_h,maior_trecho_seguido_h,72h_seguidas_concluidas,sessoes,interrupcoes,retomadas,motivos_das_interrupcoes,contagem_anterior_h,por_que_comecou";
  public string CohortsCsv(){
   var b=new StringBuilder(CohortHeader+"\r\n");foreach(var c in Data.Cohorts){bool now=c.Id==Cohort;var run=now?Current:null;double best=Math.Max(c.BestSeconds,run==null?0:run.Length.TotalSeconds);foreach(var r in Data.Runs.Where(r=>r.Cohort==c.Id&&!r.Aside))best=Math.Max(best,r.Length.TotalSeconds);
    b.Append(string.Join(",",new object[]{c.Id,now,c.Engine,c.Config,string.Join(" ",c.Builds),c.FirstAt,c.LastAt,c.CalendarSeconds/3600,c.UpSeconds/3600,c.ValidSeconds/3600,Target,c.Observed,c.IdleSeconds/3600,c.NoDataSeconds/3600,run==null?0:run.Length.TotalHours,best/3600,best>=Target*3600,c.Sessions,c.Interruptions,c.Resumes,Top(c.Stops,50),c.SetAside/3600,c.Why}.Select(DiagnosticsLog.Cell))).Append("\r\n");}return b.ToString();
  }
  public string OpenTime{get{return "Tempo aberto nesta sessão: "+Fmt.Span(Streak)+". Recorde histórico: "+(Best<=TimeSpan.Zero?"nenhum":Fmt.Span(Best)+", build "+(Data.BestBuild??"não registrada")+", de "+Stamp(Data.BestStart)+" a "+Stamp(Data.BestEnd)+" UTC")+". O tempo aberto não valida a build.";}}
  static void Summary(StringBuilder b,StabilityHour t,Trade[] set){
   Action<string,string> line=(k,v)=>b.Append(k.PadRight(34)).Append(v).Append("\r\n");Func<int,string> pass=s=>{var v=Passed(t,s);return v.HasValue?N(v.Value)+"%":"ND";};
   line("Ciclos concluidos",t.Cycles.ToString());line("Ciclos atrasados",t.Delayed+" (mais de 45 s entre inicios)");line("Ciclos com falha",t.Failed.ToString());line("Inicios pulados",t.Missed.ToString());line("Contratos unicos",t.Different.ToString());line("Avaliacoes",t.Evaluated.ToString());line("Passaram pelo mercado",pass(0));line("Passaram pelo contrato e auditoria",pass(1));line("Passaram pela confirmacao",pass(2));line("Auditorias",t.Audits+" com resposta, "+t.AuditFailures+" com falha");line("Operacoes simuladas",set.Count(x=>x.Side=="Compra virtual")+" compras, "+set.Count(x=>x.Side=="Venda virtual")+" vendas");line("Resultado liquido realizado",N(set.Sum(x=>x.Pnl??0),"0.00")+" USD, soma de carteiras separadas");
   line("CPU",t.CpuBeats==0?"ND":N(t.CpuSum/t.CpuBeats,"0.00")+"% em media, "+N(t.CpuMax,"0.00")+"% no pico");line("Memoria",N(t.RamSum/Math.Max(1,t.Beats)/1048576,"0")+" MB em media, "+N(t.RamMax/1048576,"0")+" MB no pico");line("Maior atraso da tela",N(t.LagMax,"0")+" ms");line("Configuracoes gravadas",t.Configs+" completas, "+t.ConfigFailures+" recusadas");line("Registros omitidos",t.LogsDropped.ToString());
   b.Append("Falhas por fonte\r\n");foreach(var g in t.Sources)line("  "+MainForm.SourceLabel(g.Key),g.Value[3]+" falhas e "+g.Value[2]+" respostas uteis em "+g.Value[0]+" consultas");
   Action<string,IEnumerable<KeyValuePair<string,int>>> kinds=(title,set2)=>{var rows=set2.ToArray();if(rows.Length==0)return;b.Append(title);foreach(var x in rows.OrderBy(x=>x.Key.Split(':')[0],StringComparer.Ordinal).ThenByDescending(x=>x.Value))line("  "+x.Value,MainForm.SourceLabel(x.Key));};
   kinds("Consultas por tipo de resposta (cada uma em um tipo so)\r\n",t.Kinds.Where(x=>!x.Key.StartsWith(QuoteKind,StringComparison.Ordinal)));kinds("Cotacoes recebidas (uma por pool)\r\n",t.Kinds.Where(x=>x.Key.StartsWith(QuoteKind,StringComparison.Ordinal)));
   b.Append("Principais motivos de rejeicao (avaliacoes)\r\n");foreach(var x in t.Reasons.OrderByDescending(x=>x.Value).Take(15))line("  "+x.Value,x.Key);b.Append("Erros e excecoes\r\n");if(t.Errors.Count==0)b.Append("  nenhum registrado\r\n");foreach(var x in t.Errors.OrderByDescending(x=>x.Value))line("  "+x.Value,x.Key);
  }
  public string Report(Trade[] trades){
   var b=new StringBuilder("RELATORIO DE ESTABILIDADE\r\n\r\n1. VALIDACAO OPERACIONAL DA BUILD "+build+"\r\nDois indicadores independentes. Um nao completa o outro.\r\nA) "+Observation+"\r\nB) "+Verdict+"\r\nServicos esperados: "+ServiceState.Expected+". Compras e vendas nao sao exigidas.\r\n"+(WorldClock.Notice()==null?"":WorldClock.Notice()+"\r\n"));var r=Official;
   if(r!=null){b.Append("Totais so do trecho de "+Period(r)+(r==Data.Run?", em andamento":", encerrado por: "+r.Stop)+"\r\n");Summary(b,r.Totals,Between(r.Start.ToUniversalTime(),r.End.ToUniversalTime(),trades));}
   var stops=Data.Stops.Where(x=>Mine(x.Build,x.Cohort)).Reverse().Take(20).ToArray();b.Append("Interrupcoes da validacao\r\n");if(stops.Length==0)b.Append("  nenhuma registrada\r\n");foreach(var x in stops)b.Append("  "+Stamp(x.When)+" UTC, depois de "+N(x.Hours)+" h: "+x.Text+"\r\n");if(Services!=null)b.Append("Situacao no momento do relatorio\r\n  "+Services.Text(DateTime.UtcNow).Replace("\n","\r\n  ")+"\r\n");
   b.Append("\r\n2. OUTRAS BUILDS\r\n");var others=Data.Runs.Where(x=>!Mine(x.Build,x.Cohort)).ToArray();if(others.Length==0)b.Append("Nenhuma validacao registrada.\r\n");foreach(var x in others)b.Append("Build "+x.Build+": "+(x.Complete?"concluida":"nao concluida")+", "+Period(x)+"\r\n");b.Append(OpenTime+"\r\n");
   var w=Window();b.Append("\r\n3. ULTIMAS 72 HORAS DO RELOGIO\r\nVisao geral, de qualquer build. Nao e o periodo da validacao.\r\n");if(w.Length==0)return b.Append("Sem registros.\r\n").ToString();var from=w[0].Hour.ToUniversalTime();var end=Data.LastBeat.ToUniversalTime();var t=StabilityHour.Merge(w);double clock=Math.Max(1,(end-from).TotalSeconds);
   b.Append("Desde "+Stamp(from)+" UTC, "+w.Length+" horas com registro. Tempo ativo: "+N(t.UpSeconds/3600)+" h de "+N(clock/3600)+" h ("+N(Math.Min(100,100*t.UpSeconds/clock))+"%). Quedas do programa: "+t.Interruptions+", sem registro por "+N(t.LostSeconds/60)+" min. Reinicios: "+t.Restarts+"\r\n");Summary(b,t,Between(from,DateTime.MaxValue,trades));return b.ToString();
  }
 }

 public partial class MainForm {
  readonly StabilityLog stability=new StabilityLog(BuildNumber);DateTime stabilitySaved,packed;System.Diagnostics.Stopwatch beatClock;bool packing;double uiLag;DateTime lastPulse;Grid stabilityGrid;FigureStrip stabilityFigures;Label stabilityNote;
  string StabilityPath(){return Path.Combine(folder,"estabilidade-v1.json");}
  void LoadStability(){
   stability.Services=services;stability.OnStop=ValidationStopped;stability.OnResume=ValidationResumed;stability.OnClock=ClockChanged;stability.Uptime=()=>(double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;
   try{var saved=Recover(StabilityPath(),"Estabilidade",x=>{var d=js.Deserialize<StabilityData>(x);if(d==null||!d.Whole())throw new Exception("Registro de estabilidade invalido");return d;});if(saved!=null)stability.Data=saved;}catch(Exception e){Log("Registro de estabilidade recomecado: "+e.Message);}
  }
  void SaveStability(){try{Atomic(StabilityPath(),js.Serialize(stability.Data));stabilitySaved=DateTime.UtcNow;}catch(Exception e){Log("Registro de estabilidade: "+e.Message);}}
  Trade[] AllTrades(){return books.Values.SelectMany(b=>b.History).ToArray();}
  static readonly List<string> Failures=new List<string>();int configsSeen,configFailuresSeen;long droppedSeen;DateTime watched;readonly ServiceState services=new ServiceState(); // failures may be recorded by any thread
  void BeatStability(double? cpu,long memory){
   var now=DateTime.UtcNow;long dropped=DiagnosticsLog.Dropped-droppedSeen;droppedSeen+=dropped;
   string[] failed;lock(Failures){failed=Failures.ToArray();Failures.Clear();}foreach(var x in failed)stability.Error(x);stability.Process(now,cpu,memory,uiLag,dropped);stability.Sources(now,HealthBySource());stability.Quotes(now,ledger.Counts);int saved=configsSaved-configsSeen,refused=configsFailed-configFailuresSeen;stability.Add(now,h=>{h.Configs+=saved;h.ConfigFailures+=refused;});configsSeen=configsSaved;configFailuresSeen=configsFailed;
   // Last: what was counted since the previous beat belongs to the stretch that was open until now, never to one that starts here.
   ReadServices();services.Records&=dropped==0;stability.Beat(now,services,beatClock==null?(double?)null:beatClock.Elapsed.TotalSeconds);beatClock=System.Diagnostics.Stopwatch.StartNew();if(now-stabilitySaved>TimeSpan.FromMinutes(2)||closing)SaveStability();PackLogs(now);
  }
  void ReadServices(){services.Scanner=autoScan.Checked;services.Exits=exitSwitch.Checked;services.Blocked=storageFault;services.Records=!DiagnosticsLog.Stopped&&DiagnosticsLog.Dropped==droppedSeen;}
  // Between two beats, once a second: a limit that passes, a blocked storage or a lost record ends the stretch at once.
  void WatchServices(){
   var now=DateTime.UtcNow;if(closing||stability.Current==null||now>=watched&&now-watched<TimeSpan.FromSeconds(1))return;watched=now;ReadServices();stability.Note(now,services.Problem(now));
  }
  void ServiceSwitched(CheckBox box,string name,string off){
   if(closing)return;ReadServices();if(sessionStarted!=DateTime.MinValue&&deskReady)DiagnosticsLog.Write("validacao",ValidationHeader,box.Checked?"Ligado":"Desligado",name,"",(double?)null);if(!box.Checked)stability.Note(DateTime.UtcNow,new Breach(off,"desligado às "+DateTime.UtcNow.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+" UTC"));
  }
  // A stretch that waited for a compatible update went on, and a change of the clock of the computer. Both go to the logs and to the permanent history.
  void ValidationResumed(ValidationRun r,double paused){DiagnosticsLog.Write("validacao",ValidationHeader,"Retomada","atualização compatível",Math.Round(paused)+" s de pausa, fora da conta",r.Length.TotalHours);HistoryValidation("retomada","atualização compatível",Math.Round(paused)+" s de pausa",r.Length.TotalHours);}
  void ClockChanged(double seconds){string text=(seconds>0?"adiantou ":"voltou ")+Math.Round(Math.Abs(seconds)).ToString(CultureInfo.InvariantCulture)+" s";DiagnosticsLog.Write("validacao",ValidationHeader,"Relógio","mudança no relógio do computador",text,(double?)null);HistoryValidation("relógio","mudança no relógio do computador",text,null);}
  const string ValidationHeader="evento,motivo,detalhe,horas_do_trecho";
  void ValidationStopped(ValidationStop x){DiagnosticsLog.Write("validacao",ValidationHeader,"Interrupção",x.Reason,x.Detail,x.Hours);HistoryValidation("interrupção",x.Reason,x.Detail,x.Hours);SaveStability();}
  // ---- Exit monitor: the program working, the source answering and each position being valued are three different things.
  PositionCheck CheckOf(string wallet,Position p){return new PositionCheck{Wallet=wallet,Symbol=p.Symbol,Address=p.Address,Pair=p.EntryPair,Dex=p.EntryDex};}
  void Assessed(Position p,DateTime seen){var now=DateTime.UtcNow;stability.Note(now,services.Assessed(CheckOf(BookName(),p),seen,now));}
  CheckState Judge(Position p){
   var x=SuspectPool(p);if(x!=null&&(!x.Absent||Drained(p)!=null))return Drained(p)!=null?CheckState.Lost:Repeated(x)||x.Proof!=null?CheckState.Investigating:CheckState.Suspect;
   var t=PositionQuote(p);return !Timely(t,15)?CheckState.NoQuote:!Priced(t)?CheckState.NoTax:CheckState.Valued;
  }
  void MonitorPassed(bool answered){
   var now=DateTime.UtcNow;if(answered)services.MonitorAnswer=now;stability.Note(now,services.Sync(books.SelectMany(b=>b.Value.Positions.Select(p=>{var c=CheckOf(b.Key,p);c.State=Judge(p);return c;})).ToArray(),now));stability.Note(now,services.Passed(now));
  }
  // Closed log files are compressed in the background, once an hour, or every 2 minutes while the space is short.
  async void PackLogs(DateTime now){
   if(packing||exporting||closing||packed!=DateTime.MinValue&&now-packed<(DiagnosticsLog.Tight?TimeSpan.FromMinutes(2):TimeSpan.FromHours(1))||packed==DateTime.MinValue&&!DiagnosticsLog.Tight&&now-sessionStarted<TimeSpan.FromMinutes(2))return;packing=true;packed=now;
   try{int n=await System.Threading.Tasks.Task.Run(()=>LogArchive.PackClosed(()=>closing));if(n>0&&!closing)Log(n+" arquivos de diagnostico compactados sem perda, "+(LogArchive.Saved/1048576.0).ToString("0.0",CultureInfo.InvariantCulture)+" MB liberados nesta sessao.");}catch(Exception e){if(!closing)Log("Compactacao dos registros adiada: "+e.Message);}finally{packing=false;}
  }
  // A late screen timer means that the interface was busy.

  // ---- Cycles: the time between them, and the ones that could not start.
  DateTime previousCycle;double cycleGap;int delayedCycles,missedCycles;bool retryScan;string missedWhy;
  async System.Threading.Tasks.Task ScanTick(){
   if(!autoScan.Checked||closing)return;if(!busy){await Scan();return;}missedCycles++;stability.Add(DateTime.UtcNow,h=>h.Missed++);missedWhy=scanRunning?"ciclo anterior ainda em andamento":"consulta manual em andamento";
   if(!scanRunning)retryScan=true; // a manual audit must not cost a whole cycle: it starts as soon as the audit ends
   DiagnosticsLog.Write("ciclos","evento,motivo,desde_ultimo_inicio_s,ciclos,pulados",retryScan?"Adiado":"Pulado",missedWhy,cycleStarted==DateTime.MinValue?(double?)null:(DateTime.UtcNow-cycleStarted).TotalSeconds,completedCycles,missedCycles);
  }
  async System.Threading.Tasks.Task RetryScan(){if(!retryScan||busy)return;retryScan=false;if(autoScan.Checked&&!closing)await Scan();}
  void CycleStart(){
   retryScan=false;var now=DateTime.UtcNow;cycleGap=previousCycle==DateTime.MinValue?0:(now-previousCycle).TotalSeconds;previousCycle=now;if(cycleGap>45){delayedCycles++;stability.Add(now,h=>h.Delayed++);DiagnosticsLog.Write("ciclos","evento,motivo,desde_ultimo_inicio_s,ciclos,pulados","Atrasado",missedWhy??"scanner pausado ou computador ocupado",cycleGap,completedCycles,missedCycles);}missedWhy=null;
  }
  // The time of the answer itself, taken before the audits of the cycle. They last a different time in each cycle, so the end of
  // the cycle would lengthen or shorten the interval between two answers. Without a single quote that the engine can use nothing was collected: the ones
  // refused for being old or uncertain, and the frozen ones, only prove that the source answered. Repeating a quote is normal and counts.
  void QuotesCollected(List<Token> rows){
   if(rows.Count>0)services.ScanAnswer=rows.Max(t=>t.Seen);var seen=rows.Where(t=>ObservationResearch.MarketQuote(t)&&!QuoteLedger.Refused(t)&&!t.Frozen).Select(t=>t.Seen).DefaultIfEmpty(DateTime.MinValue).Max();if(seen!=DateTime.MinValue)stability.Note(DateTime.UtcNow,services.Collected(seen));
  }
  void CycleEnd(bool ok){
   if(ok)services.CycleEnd=DateTime.UtcNow;
   stability.Add(DateTime.UtcNow,h=>{if(ok)h.Cycles++;else h.Failed++;if(ok&&(autoPaper.Checked||researchOnly.Checked)){h.Audits+=lastAuditOk;h.AuditFailures+=lastAuditFailures;}});if(ok)Guard("Funil do ciclo",LogFunnel);}

  Control BuildStability(){
   stabilityFigures=new FigureStrip(128);stabilityGrid=G("Hora","Ativo","Ciclos","Atrasados","Falhos","Contratos","Passam o mercado","Aprovados / em fila","Compras / vendas","Resultado","CPU","Memória máx.","Quedas","Erros","Validação").Widths(80,50,50,60,50,60,80,85,85,65,50,75,75,50,65).Right(1,2,3,4,5,6,7,8,9,10,11,12,13,14);stabilityGrid.Empty="O registro começa com o programa aberto e grava uma linha por hora.";stabilityNote=L("");stabilityNote.MaximumSize=new Size(Theme.S(1100),0);return Stack(Frame(stabilityGrid),stabilityFigures,Strip(stabilityNote));
  }
  void RenderStability(){
   if(stabilityGrid==null)return;var trades=AllTrades();var w=stability.Window();double up=w.Sum(h=>h.UpSeconds);var run=stability.Current;var best=stability.Official;double left=Math.Max(0,StabilityLog.Target-(run==null?0:run.Length.TotalHours));double? hours=DiagnosticsLog.HoursLeft;
   var cohort=stability.Time;Func<double,string> span=s=>Fmt.Span(TimeSpan.FromSeconds(s));
   stabilityFigures.Set(new Figure("Estabilidade seguida",stability.Complete?"Concluída":run!=null?"Em andamento":"Parada",stability.Complete?Theme.Green:run!=null?Theme.Amber:Theme.Red,stability.Complete?"72 h seguidas":run!=null?"faltam "+Math.Ceiling(left)+" h":stability.Waiting??"aguardando coleta","Exige 72 h seguidas, com pausa só em atualização compatível. Serviços esperados: "+ServiceState.Expected+". Não exige compra nem venda."),new Figure("Observação acumulada",cohort==null?"aguardando":span(cohort.ValidSeconds),cohort!=null&&cohort.Observed?Theme.Green:(Color?)null,cohort==null?null:cohort.Observed?"meta de 72 h alcançada":"de 72 h, somadas","Soma do tempo com todos os serviços funcionando, sob as mesmas regras e parâmetros. Sobrevive a fechamentos e a atualizações compatíveis. Não substitui as 72 h seguidas e não prova rentabilidade."),new Figure("Trecho atual",run==null?"0m":Fmt.Span(run.Length),null,best!=null&&best!=run?"maior "+Fmt.Span(best.Length):null),new Figure("Sessão aberta",Fmt.Span(stability.Streak),null,null,"Tempo com o programa aberto, com ou sem os serviços."),new Figure("Recorde aberto",Fmt.Span(stability.Best),null,"build "+(stability.Data.BestBuild??"não registrada"),"Maior tempo com o programa aberto, de qualquer build. Não vale como validação."),new Figure("Tempo ativo",Fmt.Span(TimeSpan.FromSeconds(up)),null,"últimas 72 h"),new Figure("Quedas do programa",w.Sum(h=>h.Interruptions).ToString(),null,w.Sum(h=>h.Restarts)+" reinícios","Vezes em que o programa ficou fechado ou mais de 90 s sem registro. As interrupções da validação estão no texto abaixo."),new Figure("Ciclos",w.Sum(h=>h.Cycles).ToString(),null,w.Sum(h=>h.Delayed)+" atrasados, "+w.Sum(h=>h.Failed)+" falhos"),new Figure("Contratos únicos",w.SelectMany(h=>h.Contracts).Distinct().Count().ToString()),new Figure("Erros",w.Sum(h=>h.Errors.Sum(x=>x.Value)).ToString()),
    new Figure("Espaço dos registros",DiagnosticsLog.UsedMb.ToString("0",CultureInfo.InvariantCulture)+" MB",hours<24?Theme.Red:hours<96?Theme.Amber:(Color?)null,hours.HasValue?"cheio em "+Fmt.Span(TimeSpan.FromHours(Math.Min(hours.Value,24*999)))+" neste ritmo":"limite de "+(DiagnosticsLog.Quota/1048576)+" MB","Projeção sem contar a compactação automática dos arquivos fechados."));
   stabilityGrid.Sync(stability.Data.Hours.OrderByDescending(h=>h.Hour).Take(StabilityLog.Keep).Select(h=>{var v=stability.Values(h,trades);int errors=(int)v[28];double pnl=(double)v[22];return new GridRow(h.Hour.Ticks,h.Hour.ToLocalTime().ToString("dd/MM HH")+"h",Fmt.Pct((double)v[3],0),h.Cycles,h.Delayed,h.Failed,h.Contracts.Count,Fmt.Pct((double?)v[13]),v[16]+" / "+v[34],v[20]+" / "+v[21],(int)v[20]+(int)v[21]==0?"sem operações":Fmt.Signed(pnl),Fmt.Pct((double?)v[23],2),Math.Round(h.RamMax/1048576)+" MB",h.Interruptions,errors,Fmt.Pct(Math.Min(100,h.ValidSeconds/36),0))
    .Key(0,h.Hour.Ticks).Tint(9,(int)v[20]+(int)v[21]==0?Theme.Text3:Sign(pnl)).Tint(3,h.Delayed>0?Theme.Amber:Theme.Text3).Tint(4,h.Failed>0?Theme.Red:Theme.Text3).Tint(12,h.Interruptions>0?Theme.Amber:Theme.Text3).Tint(13,errors>0?Theme.Red:Theme.Text3).Tint(14,h.ValidSeconds>=3500?Theme.Green:h.ValidSeconds>0?Theme.Amber:Theme.Text3).Tip(14,"Parte da hora com todos os serviços esperados."+(h.Stops.Count>0?" Interrupções: "+(string)v[37]:"")).Tip(13,(string)v[29]).Tip(7,"Motivo mais comum de rejeição: "+Names.Human((string)v[17]));}).ToArray());
   stabilityNote.Text=stability.Verdict+"\n"+stability.Observation+"\n"+services.Text(DateTime.UtcNow)+"\n"+stability.OpenTime;
  }
 }
}
