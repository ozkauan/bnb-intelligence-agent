using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One hour of the program, in UTC. Everything is counted while it happens; nothing is estimated later.
 public sealed class StabilityHour {
  public DateTime Hour;public double UpSeconds,LostSeconds,CpuSum,CpuMax,RamSum,RamMax,LagMax;public int Beats,CpuBeats,Interruptions,Restarts,Cycles,Delayed,Failed,Missed,Audits,AuditFailures,Configs,ConfigFailures,Evaluated;public long LogsDropped;
  public Dictionary<string,int> Classes=new Dictionary<string,int>(),Reasons=new Dictionary<string,int>(),Errors=new Dictionary<string,int>();public Dictionary<string,int[]> Sources=new Dictionary<string,int[]>();public List<string> Contracts=new List<string>(),Builds=new List<string>();
  internal static void Count(Dictionary<string,int> d,string key,int n=1){int v;d.TryGetValue(key,out v);d[key]=v+n;}
 }
 public sealed class StabilityData {public int Schema=1;public DateTime LastBeat,StreakStart,BestStart,BestEnd;public bool Closed;public List<StabilityHour> Hours=new List<StabilityHour>();}
 // Evidence for the 72 hour test. The test is complete only when one uninterrupted stretch reached 72 hours.
 public sealed class StabilityLog {
  public const int Target=72,Keep=24*14;public static readonly TimeSpan Gap=TimeSpan.FromSeconds(90);
  public StabilityData Data=new StabilityData();readonly Dictionary<string,int[]> last=new Dictionary<string,int[]>();bool begun;readonly string build;public StabilityLog(string number){build=number;}
  public StabilityHour At(DateTime now){
   var key=new DateTime(now.Year,now.Month,now.Day,now.Hour,0,0,DateTimeKind.Utc);var h=Data.Hours.Count==0?null:Data.Hours[Data.Hours.Count-1];if(h==null||h.Hour.ToUniversalTime()!=key)h=Data.Hours.FirstOrDefault(x=>x.Hour.ToUniversalTime()==key);
   if(h==null){h=new StabilityHour{Hour=key};Data.Hours.Add(h);if(Data.Hours.Count>Keep)Data.Hours.RemoveAt(0);}return h;
  }
  // Called every 30 seconds. A silence longer than 90 seconds (closed, crashed, computer asleep) ends the stretch.
  public void Beat(DateTime now){
   var h=At(now);var before=Data.LastBeat.ToUniversalTime();bool first=Data.LastBeat==DateTime.MinValue;double silence=first?0:(now-before).TotalSeconds;h.Beats++;if(!h.Builds.Contains(build))h.Builds.Add(build);
   if(!begun){begun=true;if(!first){h.Restarts++;h.Interruptions++;h.LostSeconds+=Math.Max(0,silence);}Data.StreakStart=now;}
   else if(silence<0||silence>Gap.TotalSeconds){h.Interruptions++;h.LostSeconds+=Math.Max(0,silence);Data.StreakStart=now;}else h.UpSeconds+=silence;
   Data.LastBeat=now;if(now-Data.StreakStart.ToUniversalTime()>Data.BestEnd.ToUniversalTime()-Data.BestStart.ToUniversalTime()){Data.BestStart=Data.StreakStart;Data.BestEnd=now;}
  }
  public void Process(DateTime now,double? cpu,long ram,double lag,long dropped){var h=At(now);if(cpu.HasValue){h.CpuSum+=cpu.Value;h.CpuBeats++;h.CpuMax=Math.Max(h.CpuMax,cpu.Value);}h.RamSum+=ram;h.RamMax=Math.Max(h.RamMax,ram);h.LagMax=Math.Max(h.LagMax,lag);h.LogsDropped=Math.Max(h.LogsDropped,dropped);}
  // The counters of the sources only grow during a session: each call adds what is new.
  public void Sources(DateTime now,IEnumerable<SourceHealth> all){
   var h=At(now);foreach(var s in all){int[] was;if(!last.TryGetValue(s.Name,out was))was=new int[4];var next=new[]{s.Sent,s.Answered,s.Usable,s.HttpErrors+s.Timeouts+s.NoAnswer};int[] sum;if(!h.Sources.TryGetValue(s.Name,out sum))h.Sources[s.Name]=sum=new int[4];for(int i=0;i<4;i++)sum[i]+=Math.Max(0,next[i]-was[i]);last[s.Name]=next;}
  }
  public void Funnel(Funnel f){
   var h=At(DateTime.UtcNow);h.Evaluated+=f.Total;var known=new HashSet<string>(h.Contracts);
   foreach(var r in f.Rows){StabilityHour.Count(h.Classes,r.Class.Key);string a=(r.Token.Address??"").ToLowerInvariant();if(a.Length>=14&&known.Add(a.Substring(2,12)))h.Contracts.Add(a.Substring(2,12));if(r.Reason==null)continue;string why=r.Reason.StartsWith("Nenhum perfil: ",StringComparison.Ordinal)?r.Reason.Substring(15):r.Reason;if(h.Reasons.ContainsKey(why)||h.Reasons.Count<60)StabilityHour.Count(h.Reasons,why);else StabilityHour.Count(h.Reasons,"Outros motivos");}
  }
  public void Error(string type){StabilityHour.Count(At(DateTime.UtcNow).Errors,type);}
  public TimeSpan Streak{get{return Data.LastBeat==DateTime.MinValue?TimeSpan.Zero:Data.LastBeat.ToUniversalTime()-Data.StreakStart.ToUniversalTime();}}
  public TimeSpan Best{get{return Data.BestEnd.ToUniversalTime()-Data.BestStart.ToUniversalTime();}}
  public bool Complete{get{return Best.TotalHours>=Target;}}
  // The last 72 hours of the clock that have a record.
  public StabilityHour[] Window(){if(Data.Hours.Count==0)return new StabilityHour[0];var from=Data.Hours.Max(h=>h.Hour.ToUniversalTime()).AddHours(-(Target-1));return Data.Hours.Where(h=>h.Hour.ToUniversalTime()>=from).OrderBy(h=>h.Hour).ToArray();}
  public static Dictionary<string,int> Sum(IEnumerable<StabilityHour> hours,Func<StabilityHour,Dictionary<string,int>> of){var d=new Dictionary<string,int>();foreach(var h in hours)foreach(var x in of(h))StabilityHour.Count(d,x.Key,x.Value);return d;}
  static string N(double v,string f="0.0"){return v.ToString(f,CultureInfo.InvariantCulture);}
  public static readonly string Header="hora_utc,builds,ativo_min,cobertura_pct,interrupcoes,sem_registro_min,reinicios,ciclos,ciclos_atrasados,ciclos_falhos,ciclos_perdidos,contratos_unicos,avaliacoes,aprovadas_mercado_pct,aprovadas_contrato_pct,aprovadas_confirmacao_pct,elegiveis,motivo_principal,auditorias_ok,auditorias_falha,compras,vendas,resultado_liquido,cpu_media,cpu_max,ram_media_mb,ram_max_mb,maior_atraso_tela_ms,erros,erros_detalhe,falhas_por_fonte,configuracoes,configuracoes_falhas,registros_omitidos";
  public static double? Passed(StabilityHour h,int stage){
   if(h.Evaluated==0)return null;var order=new[]{FunnelGroup.Research,FunnelGroup.Data,FunnelGroup.Market,FunnelGroup.Contract,FunnelGroup.Audit,FunnelGroup.Confirmation,FunnelGroup.Setup,FunnelGroup.Wallet,FunnelGroup.Approved};int cut=stage==0?3:stage==1?5:6;return 100.0*h.Classes.Where(x=>Array.IndexOf(order,FunnelClass.Get(x.Key).Group)>=cut).Sum(x=>x.Value)/h.Evaluated;
  }
  static string Top(Dictionary<string,int> d){return d.Count==0?"":d.OrderByDescending(x=>x.Value).First().Key;}
  static Trade[] Within(StabilityHour h,Trade[] all){var from=h.Hour.ToUniversalTime();return all.Where(t=>t.Time.ToUniversalTime()>=from&&t.Time.ToUniversalTime()<from.AddHours(1)).ToArray();}
  public object[] Values(StabilityHour h,Trade[] trades){
   var t=Within(h,trades);int eligible=new[]{"elegivel","confirmando","fila"}.Sum(k=>{int v;h.Classes.TryGetValue(k,out v);return v;});
   return new object[]{h.Hour.ToUniversalTime(),string.Join(" ",h.Builds),h.UpSeconds/60,Math.Min(100,h.UpSeconds/36),h.Interruptions,h.LostSeconds/60,h.Restarts,h.Cycles,h.Delayed,h.Failed,h.Missed,h.Contracts.Count,h.Evaluated,Passed(h,0),Passed(h,1),Passed(h,2),eligible,Top(h.Reasons),h.Audits,h.AuditFailures,t.Count(x=>x.Side=="Compra virtual"),t.Count(x=>x.Side=="Venda virtual"),t.Sum(x=>x.Pnl??0),h.CpuBeats==0?(double?)null:h.CpuSum/h.CpuBeats,h.CpuMax,h.Beats==0?(double?)null:h.RamSum/h.Beats/1048576,h.RamMax/1048576,h.LagMax,h.Errors.Sum(x=>x.Value),string.Join("; ",h.Errors.Select(x=>x.Key+": "+x.Value)),string.Join("; ",h.Sources.Where(x=>x.Value[3]>0).Select(x=>x.Key+": "+x.Value[3]+" de "+x.Value[0])),h.Configs,h.ConfigFailures,h.LogsDropped};
  }
  public string Csv(Trade[] trades){var b=new StringBuilder(Header+"\r\n");foreach(var h in Data.Hours.OrderBy(x=>x.Hour))b.Append(string.Join(",",Values(h,trades).Select(DiagnosticsLog.Cell))).Append("\r\n");return b.ToString();}
  public string Verdict{get{return Complete?"Teste de 72 horas concluído: "+Fmt.Span(Best)+" sem interrupção, de "+Stamp(Data.BestStart)+" a "+Stamp(Data.BestEnd)+" UTC.":"Teste de 72 horas ainda não concluído. Maior trecho contínuo: "+Fmt.Span(Best)+". Trecho atual: "+Fmt.Span(Streak)+".";}}
  static string Stamp(DateTime d){return d.ToUniversalTime().ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture);}
  public string Report(Trade[] trades){
   var w=Window();var b=new StringBuilder("RELATORIO DE ESTABILIDADE\r\n"+Verdict+"\r\n\r\n");if(w.Length==0)return b.Append("Sem registros.\r\n").ToString();var from=w[0].Hour.ToUniversalTime();var set=trades.Where(t=>t.Time.ToUniversalTime()>=from).ToArray();double clock=Math.Max(1,(Data.LastBeat.ToUniversalTime()-from).TotalSeconds),up=w.Sum(h=>h.UpSeconds);int eval=w.Sum(h=>h.Evaluated),cycles=w.Sum(h=>h.Cycles);
   Action<string,string> line=(k,v)=>b.Append(k.PadRight(34)).Append(v).Append("\r\n");Func<int,string> pass=s=>{double sum=0;foreach(var h in w)sum+=(Passed(h,s)??0)*h.Evaluated;return eval==0?"ND":N(sum/eval)+"%";};
   line("Janela analisada","desde "+Stamp(from)+" UTC, "+w.Length+" horas com registro");line("Tempo ativo",N(up/3600)+" h de "+N(clock/3600)+" h ("+N(Math.Min(100,100*up/clock))+"%)");line("Interrupcoes",w.Sum(h=>h.Interruptions)+", sem registro por "+N(w.Sum(h=>h.LostSeconds)/60)+" min");line("Reinicios",w.Sum(h=>h.Restarts).ToString());line("Ciclos concluidos",cycles.ToString());line("Ciclos atrasados",w.Sum(h=>h.Delayed)+" (mais de 45 s entre inicios)");line("Ciclos com falha",w.Sum(h=>h.Failed).ToString());line("Inicios pulados",w.Sum(h=>h.Missed).ToString());
   line("Contratos unicos",w.SelectMany(h=>h.Contracts).Distinct().Count().ToString());line("Avaliacoes",eval.ToString());line("Passaram pelo mercado",pass(0));line("Passaram pelo contrato e auditoria",pass(1));line("Passaram pela confirmacao",pass(2));line("Auditorias",w.Sum(h=>h.Audits)+" com resposta, "+w.Sum(h=>h.AuditFailures)+" com falha");line("Operacoes simuladas",set.Count(t=>t.Side=="Compra virtual")+" compras, "+set.Count(t=>t.Side=="Venda virtual")+" vendas");line("Resultado liquido realizado",N(set.Sum(t=>t.Pnl??0),"0.00")+" USD, soma de carteiras separadas");
   line("CPU",w.Sum(h=>h.CpuBeats)==0?"ND":N(w.Sum(h=>h.CpuSum)/w.Sum(h=>h.CpuBeats),"0.00")+"% em media, "+N(w.Max(h=>h.CpuMax),"0.00")+"% no pico");line("Memoria",N(w.Sum(h=>h.RamSum)/Math.Max(1,w.Sum(h=>h.Beats))/1048576,"0")+" MB em media, "+N(w.Max(h=>h.RamMax)/1048576,"0")+" MB no pico");line("Maior atraso da tela",N(w.Max(h=>h.LagMax),"0")+" ms");line("Configuracoes gravadas",w.Sum(h=>h.Configs)+" completas, "+w.Sum(h=>h.ConfigFailures)+" recusadas");line("Registros omitidos",w.Max(h=>h.LogsDropped).ToString());
   b.Append("\r\nFalhas por fonte\r\n");foreach(var g in w.SelectMany(h=>h.Sources).GroupBy(x=>x.Key))line("  "+g.Key,g.Sum(x=>x.Value[3])+" falhas e "+g.Sum(x=>x.Value[2])+" respostas uteis em "+g.Sum(x=>x.Value[0])+" consultas");
   b.Append("\r\nPrincipais motivos de rejeicao (avaliacoes)\r\n");foreach(var x in Sum(w,h=>h.Reasons).OrderByDescending(x=>x.Value).Take(15))line("  "+x.Value,x.Key);b.Append("\r\nErros e excecoes\r\n");var errors=Sum(w,h=>h.Errors);if(errors.Count==0)b.Append("  nenhum registrado\r\n");foreach(var x in errors.OrderByDescending(x=>x.Value))line("  "+x.Value,x.Key);
   return b.ToString();
  }
 }

 public partial class MainForm {
  readonly StabilityLog stability=new StabilityLog(BuildNumber);DateTime stabilitySaved,packed;bool packing;double uiLag;DateTime lastPulse;Grid stabilityGrid;FigureStrip stabilityFigures;Label stabilityNote;
  string StabilityPath(){return Path.Combine(folder,"estabilidade-v1.json");}
  void LoadStability(){
   try{var saved=Recover(StabilityPath(),"Estabilidade",x=>{var d=js.Deserialize<StabilityData>(x);if(d==null||d.Hours==null||d.Hours.Any(h=>h==null||h.Classes==null||h.Reasons==null||h.Errors==null||h.Sources==null||h.Contracts==null||h.Builds==null||h.Sources.Values.Any(v=>v==null||v.Length!=4)))throw new Exception("Registro de estabilidade invalido");return d;});if(saved!=null)stability.Data=saved;}catch(Exception e){Log("Registro de estabilidade recomecado: "+e.Message);}
  }
  void SaveStability(){try{Atomic(StabilityPath(),js.Serialize(stability.Data));stabilitySaved=DateTime.UtcNow;}catch(Exception e){Log("Registro de estabilidade: "+e.Message);}}
  Trade[] AllTrades(){return books.Values.SelectMany(b=>b.History).ToArray();}
  static readonly List<string> Failures=new List<string>();int configsSeen,configFailuresSeen; // failures may be recorded by any thread
  void BeatStability(double? cpu,long memory){
   var now=DateTime.UtcNow;stability.Beat(now);string[] failed;lock(Failures){failed=Failures.ToArray();Failures.Clear();}foreach(var x in failed)stability.Error(x);stability.Process(now,cpu,memory,uiLag,DiagnosticsLog.Dropped);stability.Sources(now,HealthBySource());var h=stability.At(now);h.Configs+=configsSaved-configsSeen;h.ConfigFailures+=configsFailed-configFailuresSeen;configsSeen=configsSaved;configFailuresSeen=configsFailed;if(now-stabilitySaved>TimeSpan.FromMinutes(2)||closing)SaveStability();PackLogs(now);
  }
  // Closed log files are compressed in the background, once an hour.
  async void PackLogs(DateTime now){
   if(packing||exporting||closing||packed!=DateTime.MinValue&&now-packed<TimeSpan.FromHours(1)||packed==DateTime.MinValue&&now-sessionStarted<TimeSpan.FromMinutes(2))return;packing=true;packed=now;
   try{int n=await System.Threading.Tasks.Task.Run(()=>LogArchive.PackClosed(()=>closing));if(n>0&&!closing)Log(n+" arquivos de diagnostico compactados sem perda, "+(LogArchive.Saved/1048576.0).ToString("0.0",CultureInfo.InvariantCulture)+" MB liberados nesta sessao.");}catch(Exception e){if(!closing)Log("Compactacao dos registros adiada: "+e.Message);}finally{packing=false;}
  }
  // A late screen timer means that the interface was busy.
  void MeasureLag(){var now=DateTime.UtcNow;if(lastPulse!=DateTime.MinValue)uiLag=Math.Max(uiLag,(now-lastPulse).TotalMilliseconds-pulseTimer.Interval);lastPulse=now;}

  // ---- Cycles: the time between them, and the ones that could not start.
  DateTime previousCycle;double cycleGap;int delayedCycles,missedCycles;bool retryScan;string missedWhy;
  async System.Threading.Tasks.Task ScanTick(){
   if(!autoScan.Checked||closing)return;if(!busy){await Scan();return;}missedCycles++;stability.At(DateTime.UtcNow).Missed++;missedWhy=scanRunning?"ciclo anterior ainda em andamento":"consulta manual em andamento";
   if(!scanRunning)retryScan=true; // a manual audit must not cost a whole cycle: it starts as soon as the audit ends
   DiagnosticsLog.Write("ciclos","evento,motivo,desde_ultimo_inicio_s,ciclos,pulados",retryScan?"Adiado":"Pulado",missedWhy,cycleStarted==DateTime.MinValue?(double?)null:(DateTime.UtcNow-cycleStarted).TotalSeconds,completedCycles,missedCycles);
  }
  async System.Threading.Tasks.Task RetryScan(){if(!retryScan||busy)return;retryScan=false;if(autoScan.Checked&&!closing)await Scan();}
  void CycleStart(){
   retryScan=false;var now=DateTime.UtcNow;cycleGap=previousCycle==DateTime.MinValue?0:(now-previousCycle).TotalSeconds;previousCycle=now;if(cycleGap>45){delayedCycles++;stability.At(now).Delayed++;DiagnosticsLog.Write("ciclos","evento,motivo,desde_ultimo_inicio_s,ciclos,pulados","Atrasado",missedWhy??"scanner pausado ou computador ocupado",cycleGap,completedCycles,missedCycles);}missedWhy=null;
  }
  void CycleEnd(bool ok){var h=stability.At(DateTime.UtcNow);if(ok)h.Cycles++;else h.Failed++;if(ok&&(autoPaper.Checked||researchOnly.Checked)){h.Audits+=lastAuditOk;h.AuditFailures+=lastAuditFailures;}if(ok)Guard("Funil do ciclo",LogFunnel);}

  Control BuildStability(){
   stabilityFigures=new FigureStrip(128);stabilityGrid=G("Hora","Ativo","Ciclos","Atrasados","Falhos","Contratos","Passam o mercado","Elegíveis","Compras / vendas","Resultado","CPU","Memória máx.","Interrupções","Erros").Widths(80,50,50,60,50,60,80,60,85,65,50,75,75,50).Right(1,2,3,4,5,6,7,8,9,10,11,12,13);stabilityGrid.Empty="O registro começa com o programa aberto e grava uma linha por hora.";stabilityNote=L("");stabilityNote.MaximumSize=new Size(Theme.S(1100),0);return Stack(Frame(stabilityGrid),stabilityFigures,Strip(stabilityNote));
  }
  void RenderStability(){
   if(stabilityGrid==null)return;var trades=AllTrades();var w=stability.Window();double up=w.Sum(h=>h.UpSeconds);double left=Math.Max(0,StabilityLog.Target-stability.Streak.TotalHours);double? hours=DiagnosticsLog.HoursLeft;
   stabilityFigures.Set(new Figure("Teste de 72 h",stability.Complete?"Concluído":"Em aberto",stability.Complete?Theme.Green:Theme.Amber,stability.Complete?null:"faltam "+Math.Ceiling(left)+" h","Só conta tempo sem interrupção. Fechar o programa ou suspender o computador recomeça a contagem."),new Figure("Trecho atual",Fmt.Span(stability.Streak)),new Figure("Maior trecho",Fmt.Span(stability.Best)),new Figure("Tempo ativo",Fmt.Span(TimeSpan.FromSeconds(up)),null,"últimas 72 h"),new Figure("Interrupções",w.Sum(h=>h.Interruptions).ToString(),null,w.Sum(h=>h.Restarts)+" reinícios"),new Figure("Ciclos",w.Sum(h=>h.Cycles).ToString(),null,w.Sum(h=>h.Delayed)+" atrasados, "+w.Sum(h=>h.Failed)+" falhos"),new Figure("Contratos únicos",w.SelectMany(h=>h.Contracts).Distinct().Count().ToString()),new Figure("Erros",w.Sum(h=>h.Errors.Sum(x=>x.Value)).ToString()),
    new Figure("Espaço dos registros",DiagnosticsLog.UsedMb.ToString("0",CultureInfo.InvariantCulture)+" MB",hours<24?Theme.Red:hours<96?Theme.Amber:(Color?)null,hours.HasValue?"cheio em "+Fmt.Span(TimeSpan.FromHours(Math.Min(hours.Value,24*999)))+" neste ritmo":"limite de 1024 MB","Projeção sem contar a compactação automática dos arquivos fechados."));
   stabilityGrid.Sync(stability.Data.Hours.OrderByDescending(h=>h.Hour).Take(StabilityLog.Keep).Select(h=>{var v=stability.Values(h,trades);int errors=(int)v[28];double pnl=(double)v[22];return new GridRow(h.Hour.Ticks,h.Hour.ToLocalTime().ToString("dd/MM HH")+"h",Fmt.Pct((double)v[3],0),h.Cycles,h.Delayed,h.Failed,h.Contracts.Count,Fmt.Pct((double?)v[13]),v[16],v[20]+" / "+v[21],(int)v[20]+(int)v[21]==0?"sem operações":Fmt.Signed(pnl),Fmt.Pct((double?)v[23],2),Math.Round(h.RamMax/1048576)+" MB",h.Interruptions,errors)
    .Key(0,h.Hour.Ticks).Tint(9,(int)v[20]+(int)v[21]==0?Theme.Text3:Sign(pnl)).Tint(3,h.Delayed>0?Theme.Amber:Theme.Text3).Tint(4,h.Failed>0?Theme.Red:Theme.Text3).Tint(12,h.Interruptions>0?Theme.Amber:Theme.Text3).Tint(13,errors>0?Theme.Red:Theme.Text3).Tip(13,(string)v[29]).Tip(7,"Motivo mais comum de rejeição: "+Names.Human((string)v[17]));}).ToArray());
   stabilityNote.Text=stability.Verdict+" O relatório por hora e o consolidado vão no diagnóstico exportado.";
  }
 }
}
