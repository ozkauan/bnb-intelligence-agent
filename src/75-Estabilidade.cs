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
  public Dictionary<string,int> Classes=new Dictionary<string,int>(),Gates=new Dictionary<string,int>(),Reasons=new Dictionary<string,int>(),Errors=new Dictionary<string,int>(),Stops=new Dictionary<string,int>();public Dictionary<string,int[]> Sources=new Dictionary<string,int[]>();public List<string> Contracts=new List<string>(),Builds=new List<string>();
  internal static void Count(Dictionary<string,int> d,string key,int n=1){int v;d.TryGetValue(key,out v);d[key]=v+n;}
  public int Different{get{return Math.Max(Unique,Contracts.Count);}}
  public bool Whole(){return Classes!=null&&Gates!=null&&Reasons!=null&&Errors!=null&&Stops!=null&&Sources!=null&&Contracts!=null&&Builds!=null&&!Sources.Values.Any(v=>v==null||v.Length!=4);}
  public static StabilityHour Merge(IEnumerable<StabilityHour> all){
   var t=new StabilityHour();foreach(var h in all){
    t.UpSeconds+=h.UpSeconds;t.ValidSeconds+=h.ValidSeconds;t.LostSeconds+=h.LostSeconds;t.CpuSum+=h.CpuSum;t.CpuMax=Math.Max(t.CpuMax,h.CpuMax);t.RamSum+=h.RamSum;t.RamMax=Math.Max(t.RamMax,h.RamMax);t.LagMax=Math.Max(t.LagMax,h.LagMax);t.Beats+=h.Beats;t.CpuBeats+=h.CpuBeats;t.Interruptions+=h.Interruptions;t.Restarts+=h.Restarts;t.Cycles+=h.Cycles;t.Delayed+=h.Delayed;t.Failed+=h.Failed;t.Missed+=h.Missed;t.Audits+=h.Audits;t.AuditFailures+=h.AuditFailures;t.Configs+=h.Configs;t.ConfigFailures+=h.ConfigFailures;t.Evaluated+=h.Evaluated;t.LogsDropped+=h.LogsDropped;
    foreach(var x in h.Classes)Count(t.Classes,x.Key,x.Value);foreach(var x in h.Gates)Count(t.Gates,x.Key,x.Value);foreach(var x in h.Reasons)Count(t.Reasons,x.Key,x.Value);foreach(var x in h.Errors)Count(t.Errors,x.Key,x.Value);foreach(var x in h.Stops)Count(t.Stops,x.Key,x.Value);foreach(var x in h.Sources){int[] v;if(!t.Sources.TryGetValue(x.Key,out v))t.Sources[x.Key]=v=new int[4];for(int i=0;i<4;i++)v[i]+=x.Value[i];}t.Contracts.AddRange(h.Contracts);
   }t.Contracts=t.Contracts.Distinct().ToList();return t;
  }
 }
 // The services that must work during the validation. Buying and selling are not among them: a test without trades is valid.
 public sealed class ServiceState {
  public bool Scanner,Exits,Records;public DateTime Collection,ExitCheck; // last cycle with a new quote; last time the exit monitor worked or had nothing to watch
  public static readonly TimeSpan Patience=TimeSpan.FromMinutes(5);
  public const string Expected="programa aberto (resposta a cada 90 s ou menos), scanner ligado com cotação nova a cada 5 min ou menos, monitor de saídas ligado e respondendo a cada 5 min ou menos, registros gravando sem omissão";
  public string Problem(DateTime now){
   if(!Scanner)return "scanner desligado";if(!Exits)return "monitor de saídas desligado";if(!Records)return "registros omitidos";
   if(Collection==DateTime.MinValue||now-Collection>Patience)return "scanner sem resposta útil há mais de 5 min";if(ExitCheck==DateTime.MinValue||now-ExitCheck>Patience)return "monitor de saídas sem resposta há mais de 5 min";return null;
  }
 }
 // A stretch of one build with every expected service working, and only what happened inside it.
 public sealed class ValidationRun {
  public string Build,Stop;public DateTime Start,End;public StabilityHour Totals=new StabilityHour();
  internal TimeSpan Length{get{return End.ToUniversalTime()-Start.ToUniversalTime();}}internal bool Complete{get{return Length.TotalHours>=StabilityLog.Target;}}
 }
 public sealed class ValidationStop {public DateTime When;public string Build,Reason;public double Hours;}
 public sealed class StabilityData {public int Schema=2;public DateTime LastBeat,StreakStart,BestStart,BestEnd;public string BestBuild;public ValidationRun Run;public List<ValidationRun> Runs=new List<ValidationRun>();public List<ValidationStop> Stops=new List<ValidationStop>();public List<StabilityHour> Hours=new List<StabilityHour>();
  public bool Whole(){return Hours!=null&&Runs!=null&&Stops!=null&&Hours.All(h=>h!=null&&h.Whole())&&Runs.All(r=>r!=null&&r.Totals!=null&&r.Totals.Whole())&&(Run==null||Run.Totals!=null&&Run.Totals.Whole());}
 }
 // Two different answers. Open time: how long the program stayed open, of any build. Validation: 72 hours in a row of THIS build with the services working.
 public sealed class StabilityLog {
  public const int Target=72,Keep=24*14;public static readonly TimeSpan Gap=TimeSpan.FromSeconds(90);
  public StabilityData Data=new StabilityData();readonly Dictionary<string,int[]> last=new Dictionary<string,int[]>();bool begun;readonly string build;public string Waiting;public StabilityLog(string number){build=number;}
  public StabilityHour At(DateTime now){
   var key=new DateTime(now.Year,now.Month,now.Day,now.Hour,0,0,DateTimeKind.Utc);var h=Data.Hours.Count==0?null:Data.Hours[Data.Hours.Count-1];if(h==null||h.Hour.ToUniversalTime()!=key)h=Data.Hours.FirstOrDefault(x=>x.Hour.ToUniversalTime()==key);
   if(h==null){h=new StabilityHour{Hour=key};Data.Hours.Add(h);if(Data.Hours.Count>Keep)Data.Hours.RemoveAt(0);}return h;
  }
  // Adds to the hour of the clock and to the validation in progress, so the totals of the validation cover exactly its own time.
  public void Add(DateTime now,Action<StabilityHour> what){what(At(now));if(begun&&Data.Run!=null&&Data.Run.Build==build)what(Data.Run.Totals);}
  // Called every 30 seconds. A silence longer than 90 seconds (closed, crashed, computer asleep) ends the stretch.
  public void Beat(DateTime now,ServiceState services=null){
   var h=At(now);var before=Data.LastBeat.ToUniversalTime();bool first=Data.LastBeat==DateTime.MinValue;double silence=first?0:(now-before).TotalSeconds;string cut=null;if(!h.Builds.Contains(build))h.Builds.Add(build);
   if(!begun){begun=true;cut="programa reiniciado";if(!first){h.Restarts++;h.Interruptions++;h.LostSeconds+=Math.Max(0,silence);}Data.StreakStart=now;}
   else if(silence<0||silence>Gap.TotalSeconds){cut="intervalo de "+Math.Round(Math.Abs(silence)).ToString(CultureInfo.InvariantCulture)+" s sem registro";h.Interruptions++;h.LostSeconds+=Math.Max(0,silence);Data.StreakStart=now;}else h.UpSeconds+=silence;
   Data.LastBeat=now;if(now-Data.StreakStart.ToUniversalTime()>Data.BestEnd.ToUniversalTime()-Data.BestStart.ToUniversalTime()){Data.BestStart=Data.StreakStart;Data.BestEnd=now;Data.BestBuild=build;}
   if(cut!=null)Stop(now,cut);if(services==null)return;Waiting=services.Problem(now);if(Waiting!=null){Stop(now,Waiting);return;}
   if(Data.Run==null)Data.Run=new ValidationRun{Build=build,Start=now,End=now};else{Data.Run.End=now;h.ValidSeconds+=silence;Data.Run.Totals.ValidSeconds+=silence;Data.Run.Totals.UpSeconds+=silence;}
  }
  // The best stretch of each build is kept with its totals. The build in use never inherits the stretch of another.
  void Stop(DateTime now,string why){
   var r=Data.Run;if(r==null)return;Data.Run=null;r.Stop=why;r.Totals.Unique=r.Totals.Different;r.Totals.Contracts.Clear();StabilityHour.Count(At(now).Stops,why);Data.Stops.Add(new ValidationStop{When=now,Build=r.Build,Reason=why,Hours=r.Length.TotalHours});if(Data.Stops.Count>200)Data.Stops.RemoveAt(0);
   var best=Data.Runs.FirstOrDefault(x=>x.Build==r.Build);if(best!=null&&best.Length>=r.Length)return;if(best!=null)Data.Runs.Remove(best);Data.Runs.Add(r);if(Data.Runs.Count>20)Data.Runs.RemoveAt(0);
  }
  public void Process(DateTime now,double? cpu,long ram,double lag,long dropped){Add(now,h=>{h.Beats++;if(cpu.HasValue){h.CpuSum+=cpu.Value;h.CpuBeats++;h.CpuMax=Math.Max(h.CpuMax,cpu.Value);}h.RamSum+=ram;h.RamMax=Math.Max(h.RamMax,ram);h.LagMax=Math.Max(h.LagMax,lag);h.LogsDropped+=dropped;});}
  // The counters of the sources only grow during a session: each call adds what is new.
  public void Sources(DateTime now,IEnumerable<SourceHealth> all){
   foreach(var s in all){int[] was;if(!last.TryGetValue(s.Name,out was))was=new int[4];var next=new[]{s.Sent,s.Answered,s.Usable,s.HttpErrors+s.Timeouts+s.NoAnswer};var old=was;string name=s.Name;Add(now,h=>{int[] sum;if(!h.Sources.TryGetValue(name,out sum))h.Sources[name]=sum=new int[4];for(int i=0;i<4;i++)sum[i]+=Math.Max(0,next[i]-old[i]);});last[name]=next;}
  }
  public void Funnel(Funnel f){Add(DateTime.UtcNow,h=>{
   h.Evaluated+=f.Total;var known=new HashSet<string>(h.Contracts);
   foreach(var r in f.Rows){StabilityHour.Count(h.Classes,r.Class.Key);StabilityHour.Count(h.Gates,r.Gate.Key);string a=(r.Token.Address??"").ToLowerInvariant();if(a.Length>=14&&known.Add(a.Substring(2,12)))h.Contracts.Add(a.Substring(2,12));if(r.Reason==null||r.Class.Group==FunnelGroup.Ongoing)continue;string why=r.Reason.StartsWith("Nenhum perfil: ",StringComparison.Ordinal)?r.Reason.Substring(15):r.Reason;if(h.Reasons.ContainsKey(why)||h.Reasons.Count<60)StabilityHour.Count(h.Reasons,why);else StabilityHour.Count(h.Reasons,"Outros motivos");}
  });}
  public void Error(string type){Add(DateTime.UtcNow,h=>StabilityHour.Count(h.Errors,type));}
  public TimeSpan Streak{get{return Data.LastBeat==DateTime.MinValue?TimeSpan.Zero:Data.LastBeat.ToUniversalTime()-Data.StreakStart.ToUniversalTime();}}
  public TimeSpan Best{get{return Data.BestEnd.ToUniversalTime()-Data.BestStart.ToUniversalTime();}}
  // The longest validation of the build in use, open or closed.
  public ValidationRun Official{get{return Data.Runs.Concat(new[]{Data.Run}).Where(r=>r!=null&&r.Build==build).OrderByDescending(r=>r.Length).FirstOrDefault();}}
  public ValidationRun Current{get{return Data.Run!=null&&Data.Run.Build==build?Data.Run:null;}}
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
  public static readonly string RunHeader="build,build_atual,situacao,inicio_utc,fim_utc,horas,concluida_72h,ciclos,ciclos_falhos,ciclos_atrasados,contratos_unicos,avaliacoes,auditorias_ok,auditorias_falha,compras,vendas,erros,registros_omitidos,motivo_da_parada";
  public string RunsCsv(Trade[] trades){
   var b=new StringBuilder(RunHeader+"\r\n");foreach(var r in Data.Runs.Concat(new[]{Data.Run}).Where(r=>r!=null).OrderBy(r=>r.Start)){var h=r.Totals;var t=Between(r.Start.ToUniversalTime(),r.End.ToUniversalTime(),trades);b.Append(string.Join(",",new object[]{r.Build,r.Build==build,r==Data.Run?"em andamento":"encerrada",r.Start,r.End,r.Length.TotalHours,r.Complete,h.Cycles,h.Failed,h.Delayed,h.Different,h.Evaluated,h.Audits,h.AuditFailures,t.Count(x=>x.Side=="Compra virtual"),t.Count(x=>x.Side=="Venda virtual"),h.Errors.Sum(x=>x.Value),h.LogsDropped,r.Stop}.Select(DiagnosticsLog.Cell))).Append("\r\n");}return b.ToString();
  }
  static string Stamp(DateTime d){return d.ToUniversalTime().ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture);}
  static string Period(ValidationRun r){return Fmt.Span(r.Length)+", de "+Stamp(r.Start)+" a "+Stamp(r.End)+" UTC";}
  public string Verdict{get{
   var r=Official;var now=Current;string head="Validação de 72 horas da build "+build+": ";if(r!=null&&r.Complete)return head+"concluída. "+Period(r)+".";
   var stop=Data.Stops.LastOrDefault(x=>x.Build==build);return head+"pendente. "+(now!=null?"Trecho atual: "+Fmt.Span(now.Length)+", desde "+Stamp(now.Start)+" UTC.":"Parada agora: "+(Waiting??"aguardando a primeira coleta")+".")+(r!=null&&r!=now?" Maior trecho: "+Fmt.Span(r.Length)+".":"")+(stop!=null?" Última interrupção: "+stop.Reason+", em "+Stamp(stop.When)+" UTC.":"");}}
  public string OpenTime{get{return "Tempo aberto nesta sessão: "+Fmt.Span(Streak)+". Recorde histórico: "+(Best<=TimeSpan.Zero?"nenhum":Fmt.Span(Best)+", build "+(Data.BestBuild??"não registrada")+", de "+Stamp(Data.BestStart)+" a "+Stamp(Data.BestEnd)+" UTC")+". O tempo aberto não valida a build.";}}
  static void Summary(StringBuilder b,StabilityHour t,Trade[] set){
   Action<string,string> line=(k,v)=>b.Append(k.PadRight(34)).Append(v).Append("\r\n");Func<int,string> pass=s=>{var v=Passed(t,s);return v.HasValue?N(v.Value)+"%":"ND";};
   line("Ciclos concluidos",t.Cycles.ToString());line("Ciclos atrasados",t.Delayed+" (mais de 45 s entre inicios)");line("Ciclos com falha",t.Failed.ToString());line("Inicios pulados",t.Missed.ToString());line("Contratos unicos",t.Different.ToString());line("Avaliacoes",t.Evaluated.ToString());line("Passaram pelo mercado",pass(0));line("Passaram pelo contrato e auditoria",pass(1));line("Passaram pela confirmacao",pass(2));line("Auditorias",t.Audits+" com resposta, "+t.AuditFailures+" com falha");line("Operacoes simuladas",set.Count(x=>x.Side=="Compra virtual")+" compras, "+set.Count(x=>x.Side=="Venda virtual")+" vendas");line("Resultado liquido realizado",N(set.Sum(x=>x.Pnl??0),"0.00")+" USD, soma de carteiras separadas");
   line("CPU",t.CpuBeats==0?"ND":N(t.CpuSum/t.CpuBeats,"0.00")+"% em media, "+N(t.CpuMax,"0.00")+"% no pico");line("Memoria",N(t.RamSum/Math.Max(1,t.Beats)/1048576,"0")+" MB em media, "+N(t.RamMax/1048576,"0")+" MB no pico");line("Maior atraso da tela",N(t.LagMax,"0")+" ms");line("Configuracoes gravadas",t.Configs+" completas, "+t.ConfigFailures+" recusadas");line("Registros omitidos",t.LogsDropped.ToString());
   b.Append("Falhas por fonte\r\n");foreach(var g in t.Sources)line("  "+g.Key,g.Value[3]+" falhas e "+g.Value[2]+" respostas uteis em "+g.Value[0]+" consultas");
   b.Append("Principais motivos de rejeicao (avaliacoes)\r\n");foreach(var x in t.Reasons.OrderByDescending(x=>x.Value).Take(15))line("  "+x.Value,x.Key);b.Append("Erros e excecoes\r\n");if(t.Errors.Count==0)b.Append("  nenhum registrado\r\n");foreach(var x in t.Errors.OrderByDescending(x=>x.Value))line("  "+x.Value,x.Key);
  }
  public string Report(Trade[] trades){
   var b=new StringBuilder("RELATORIO DE ESTABILIDADE\r\n\r\n1. VALIDACAO OPERACIONAL DA BUILD "+build+"\r\n"+Verdict+"\r\nServicos esperados: "+ServiceState.Expected+". Compras e vendas nao sao exigidas.\r\n");var r=Official;
   if(r!=null){b.Append("Totais so do trecho de "+Period(r)+(r==Data.Run?", em andamento":", encerrado por: "+r.Stop)+"\r\n");Summary(b,r.Totals,Between(r.Start.ToUniversalTime(),r.End.ToUniversalTime(),trades));}
   var stops=Data.Stops.Where(x=>x.Build==build).Reverse().Take(20).ToArray();b.Append("Interrupcoes da validacao\r\n");if(stops.Length==0)b.Append("  nenhuma registrada\r\n");foreach(var x in stops)b.Append("  "+Stamp(x.When)+" UTC, depois de "+N(x.Hours)+" h: "+x.Reason+"\r\n");
   b.Append("\r\n2. OUTRAS BUILDS\r\n");var others=Data.Runs.Where(x=>x.Build!=build).ToArray();if(others.Length==0)b.Append("Nenhuma validacao registrada.\r\n");foreach(var x in others)b.Append("Build "+x.Build+": "+(x.Complete?"concluida":"nao concluida")+", "+Period(x)+"\r\n");b.Append(OpenTime+"\r\n");
   var w=Window();b.Append("\r\n3. ULTIMAS 72 HORAS DO RELOGIO\r\nVisao geral, de qualquer build. Nao e o periodo da validacao.\r\n");if(w.Length==0)return b.Append("Sem registros.\r\n").ToString();var from=w[0].Hour.ToUniversalTime();var end=Data.LastBeat.ToUniversalTime();var t=StabilityHour.Merge(w);double clock=Math.Max(1,(end-from).TotalSeconds);
   b.Append("Desde "+Stamp(from)+" UTC, "+w.Length+" horas com registro. Tempo ativo: "+N(t.UpSeconds/3600)+" h de "+N(clock/3600)+" h ("+N(Math.Min(100,100*t.UpSeconds/clock))+"%). Interrupcoes: "+t.Interruptions+", sem registro por "+N(t.LostSeconds/60)+" min. Reinicios: "+t.Restarts+"\r\n");Summary(b,t,Between(from,DateTime.MaxValue,trades));return b.ToString();
  }
 }

 public partial class MainForm {
  readonly StabilityLog stability=new StabilityLog(BuildNumber);DateTime stabilitySaved,packed;bool packing;double uiLag;DateTime lastPulse;Grid stabilityGrid;FigureStrip stabilityFigures;Label stabilityNote;
  string StabilityPath(){return Path.Combine(folder,"estabilidade-v1.json");}
  void LoadStability(){
   try{var saved=Recover(StabilityPath(),"Estabilidade",x=>{var d=js.Deserialize<StabilityData>(x);if(d==null||!d.Whole())throw new Exception("Registro de estabilidade invalido");return d;});if(saved!=null)stability.Data=saved;}catch(Exception e){Log("Registro de estabilidade recomecado: "+e.Message);}
  }
  void SaveStability(){try{Atomic(StabilityPath(),js.Serialize(stability.Data));stabilitySaved=DateTime.UtcNow;}catch(Exception e){Log("Registro de estabilidade: "+e.Message);}}
  Trade[] AllTrades(){return books.Values.SelectMany(b=>b.History).ToArray();}
  static readonly List<string> Failures=new List<string>();int configsSeen,configFailuresSeen;long droppedSeen;DateTime collected,exitsChecked; // failures may be recorded by any thread
  void BeatStability(double? cpu,long memory){
   var now=DateTime.UtcNow;long dropped=DiagnosticsLog.Dropped-droppedSeen;droppedSeen+=dropped;
   string[] failed;lock(Failures){failed=Failures.ToArray();Failures.Clear();}foreach(var x in failed)stability.Error(x);stability.Process(now,cpu,memory,uiLag,dropped);stability.Sources(now,HealthBySource());int saved=configsSaved-configsSeen,refused=configsFailed-configFailuresSeen;stability.Add(now,h=>{h.Configs+=saved;h.ConfigFailures+=refused;});configsSeen=configsSaved;configFailuresSeen=configsFailed;
   // Last: what was counted since the previous beat belongs to the stretch that was open until now, never to one that starts here.
   stability.Beat(now,new ServiceState{Scanner=autoScan.Checked,Exits=exitSwitch.Checked,Records=!DiagnosticsLog.Stopped&&dropped==0,Collection=collected,ExitCheck=exitsChecked});if(now-stabilitySaved>TimeSpan.FromMinutes(2)||closing)SaveStability();PackLogs(now);
  }
  // Closed log files are compressed in the background, once an hour, or every 2 minutes while the space is short.
  async void PackLogs(DateTime now){
   if(packing||exporting||closing||packed!=DateTime.MinValue&&now-packed<(DiagnosticsLog.Tight?TimeSpan.FromMinutes(2):TimeSpan.FromHours(1))||packed==DateTime.MinValue&&!DiagnosticsLog.Tight&&now-sessionStarted<TimeSpan.FromMinutes(2))return;packing=true;packed=now;
   try{int n=await System.Threading.Tasks.Task.Run(()=>LogArchive.PackClosed(()=>closing));if(n>0&&!closing)Log(n+" arquivos de diagnostico compactados sem perda, "+(LogArchive.Saved/1048576.0).ToString("0.0",CultureInfo.InvariantCulture)+" MB liberados nesta sessao.");}catch(Exception e){if(!closing)Log("Compactacao dos registros adiada: "+e.Message);}finally{packing=false;}
  }
  // A late screen timer means that the interface was busy.
  void MeasureLag(){var now=DateTime.UtcNow;if(lastPulse!=DateTime.MinValue)uiLag=Math.Max(uiLag,(now-lastPulse).TotalMilliseconds-pulseTimer.Interval);lastPulse=now;}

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
  void CycleEnd(bool ok){
   if(ok&&tokens.Values.Any(t=>t.Seen>=cycleStarted))collected=DateTime.UtcNow; // a cycle that only kept old quotes did not collect anything
   stability.Add(DateTime.UtcNow,h=>{if(ok)h.Cycles++;else h.Failed++;if(ok&&(autoPaper.Checked||researchOnly.Checked)){h.Audits+=lastAuditOk;h.AuditFailures+=lastAuditFailures;}});if(ok)Guard("Funil do ciclo",LogFunnel);}

  Control BuildStability(){
   stabilityFigures=new FigureStrip(128);stabilityGrid=G("Hora","Ativo","Ciclos","Atrasados","Falhos","Contratos","Passam o mercado","Aprovados / em fila","Compras / vendas","Resultado","CPU","Memória máx.","Interrupções","Erros","Validação").Widths(80,50,50,60,50,60,80,85,85,65,50,75,75,50,65).Right(1,2,3,4,5,6,7,8,9,10,11,12,13,14);stabilityGrid.Empty="O registro começa com o programa aberto e grava uma linha por hora.";stabilityNote=L("");stabilityNote.MaximumSize=new Size(Theme.S(1100),0);return Stack(Frame(stabilityGrid),stabilityFigures,Strip(stabilityNote));
  }
  void RenderStability(){
   if(stabilityGrid==null)return;var trades=AllTrades();var w=stability.Window();double up=w.Sum(h=>h.UpSeconds);var run=stability.Current;var best=stability.Official;double left=Math.Max(0,StabilityLog.Target-(run==null?0:run.Length.TotalHours));double? hours=DiagnosticsLog.HoursLeft;
   stabilityFigures.Set(new Figure("Validação da "+BuildNumber,stability.Complete?"Concluída":run!=null?"Em andamento":"Parada",stability.Complete?Theme.Green:run!=null?Theme.Amber:Theme.Red,stability.Complete?"72 h seguidas":run!=null?"faltam "+Math.Ceiling(left)+" h":stability.Waiting??"aguardando coleta","Exige 72 h seguidas desta build. Serviços esperados: "+ServiceState.Expected+". Não exige compra nem venda."),new Figure("Trecho validado",run==null?"0m":Fmt.Span(run.Length),null,best!=null&&best!=run?"maior "+Fmt.Span(best.Length):null),new Figure("Sessão aberta",Fmt.Span(stability.Streak),null,null,"Tempo com o programa aberto, com ou sem os serviços."),new Figure("Recorde aberto",Fmt.Span(stability.Best),null,"build "+(stability.Data.BestBuild??"não registrada"),"Maior tempo com o programa aberto, de qualquer build. Não vale como validação."),new Figure("Tempo ativo",Fmt.Span(TimeSpan.FromSeconds(up)),null,"últimas 72 h"),new Figure("Interrupções",w.Sum(h=>h.Interruptions).ToString(),null,w.Sum(h=>h.Restarts)+" reinícios"),new Figure("Ciclos",w.Sum(h=>h.Cycles).ToString(),null,w.Sum(h=>h.Delayed)+" atrasados, "+w.Sum(h=>h.Failed)+" falhos"),new Figure("Contratos únicos",w.SelectMany(h=>h.Contracts).Distinct().Count().ToString()),new Figure("Erros",w.Sum(h=>h.Errors.Sum(x=>x.Value)).ToString()),
    new Figure("Espaço dos registros",DiagnosticsLog.UsedMb.ToString("0",CultureInfo.InvariantCulture)+" MB",hours<24?Theme.Red:hours<96?Theme.Amber:(Color?)null,hours.HasValue?"cheio em "+Fmt.Span(TimeSpan.FromHours(Math.Min(hours.Value,24*999)))+" neste ritmo":"limite de 1024 MB","Projeção sem contar a compactação automática dos arquivos fechados."));
   stabilityGrid.Sync(stability.Data.Hours.OrderByDescending(h=>h.Hour).Take(StabilityLog.Keep).Select(h=>{var v=stability.Values(h,trades);int errors=(int)v[28];double pnl=(double)v[22];return new GridRow(h.Hour.Ticks,h.Hour.ToLocalTime().ToString("dd/MM HH")+"h",Fmt.Pct((double)v[3],0),h.Cycles,h.Delayed,h.Failed,h.Contracts.Count,Fmt.Pct((double?)v[13]),v[16]+" / "+v[34],v[20]+" / "+v[21],(int)v[20]+(int)v[21]==0?"sem operações":Fmt.Signed(pnl),Fmt.Pct((double?)v[23],2),Math.Round(h.RamMax/1048576)+" MB",h.Interruptions,errors,Fmt.Pct(Math.Min(100,h.ValidSeconds/36),0))
    .Key(0,h.Hour.Ticks).Tint(9,(int)v[20]+(int)v[21]==0?Theme.Text3:Sign(pnl)).Tint(3,h.Delayed>0?Theme.Amber:Theme.Text3).Tint(4,h.Failed>0?Theme.Red:Theme.Text3).Tint(12,h.Interruptions>0?Theme.Amber:Theme.Text3).Tint(13,errors>0?Theme.Red:Theme.Text3).Tint(14,h.ValidSeconds>=3500?Theme.Green:h.ValidSeconds>0?Theme.Amber:Theme.Text3).Tip(14,"Parte da hora com todos os serviços esperados."+(h.Stops.Count>0?" Interrupções: "+(string)v[37]:"")).Tip(13,(string)v[29]).Tip(7,"Motivo mais comum de rejeição: "+Names.Human((string)v[17]));}).ToArray());
   stabilityNote.Text=stability.Verdict+"\n"+stability.OpenTime;
  }
 }
}
