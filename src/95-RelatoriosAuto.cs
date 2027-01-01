using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 // When a report is made and for how long the files stay. Nothing here reaches the engine.
 public sealed class ReportSettings {
  public bool Every6,Every12,Every24=true,AtValidation=true,AfterClose=true,AfterFault=true;public int KeepDays=60,KeepMb=50;
  public static readonly int[] Hours={6,12,24};
  public bool Every(int hours){return hours==6?Every6:hours==12?Every12:Every24;}
  public ReportSettings Clean(){KeepDays=Math.Max(1,Math.Min(365,KeepDays));KeepMb=Math.Max(1,Math.Min(500,KeepMb));return this;}
 }
 // Totals of one report, small enough to keep hundreds. They tile the time without gaps or repetition, so any window is a sum of lines.
 public sealed class ReportLine {
  public int Seq;public DateTime From,To;public string Build,Engine,Reason,File;public long Bytes;
  // By wallet: closed, wins, net result, invested, gains, losses. Wallets are separate experiments and are never added.
  public Dictionary<string,double[]> Books=new Dictionary<string,double[]>();public int Buys,Sells,Errors,Stops,Restarts,Cycles,Beats,CpuBeats;public double UpHours,CpuSum,RamMax,LagMax;public long Evaluated,Eligible,Sent,Useful,Failed;
  public int Closed{get{return (int)Books.Values.Sum(b=>b[0]);}}
  public bool Whole(){return Books!=null&&Books.Values.All(b=>b!=null&&b.Length==6);}
  public static ReportLine Sum(IEnumerable<ReportLine> lines){
   var t=new ReportLine{From=DateTime.MaxValue};var builds=new List<string>();var engines=new List<string>();
   foreach(var l in lines){if(l.From.ToUniversalTime()<t.From)t.From=l.From.ToUniversalTime();if(l.To.ToUniversalTime()>t.To)t.To=l.To.ToUniversalTime();if(!builds.Contains(l.Build))builds.Add(l.Build);if(!engines.Contains(l.Engine))engines.Add(l.Engine);t.Buys+=l.Buys;t.Sells+=l.Sells;t.Errors+=l.Errors;t.Stops+=l.Stops;t.Restarts+=l.Restarts;t.Cycles+=l.Cycles;t.Beats+=l.Beats;t.CpuBeats+=l.CpuBeats;t.UpHours+=l.UpHours;t.CpuSum+=l.CpuSum;t.RamMax=Math.Max(t.RamMax,l.RamMax);t.LagMax=Math.Max(t.LagMax,l.LagMax);t.Evaluated+=l.Evaluated;t.Eligible+=l.Eligible;t.Sent+=l.Sent;t.Useful+=l.Useful;t.Failed+=l.Failed;foreach(var b in l.Books){double[] v;if(!t.Books.TryGetValue(b.Key,out v))t.Books[b.Key]=v=new double[6];for(int i=0;i<6;i++)v[i]+=b.Value[i];}}
   t.Build=string.Join(" e ",builds);t.Engine=string.Join(" e ",engines);return t;
  }
 }
 // Hour = the counters of the clock hour in which the last report ended, as they were then. The next report subtracts them.
 public sealed class ReportState {
  public int Version=1,Seq;public ReportSettings Settings=new ReportSettings();public DateTime Mark;public StabilityHour Hour;public Dictionary<string,DateTime> Last=new Dictionary<string,DateTime>();public List<string> Validations=new List<string>();public List<ReportLine> Index=new List<ReportLine>();
  public bool Whole(){return Settings!=null&&Last!=null&&Validations!=null&&Index!=null&&Index.All(l=>l!=null&&l.Whole())&&(Hour==null||Hour.Whole());}
 }
 public sealed class ReportSection {public string Title;public string[] Columns=new string[0];public List<string[]> Rows=new List<string[]>();public List<string> Notes=new List<string>();
  public ReportSection(){}public ReportSection(string title,params string[] columns){Title=title;Columns=columns;}
  public ReportSection Row(params object[] cells){Rows.Add(cells.Select(c=>Convert.ToString(c,CultureInfo.InvariantCulture)??"").ToArray());return this;}public ReportSection Note(string text){Notes.Add(text);return this;}
 }
 // What the control needs to go on from this report, kept inside the report itself. If the control is lost or late, the report restores it.
 public sealed class ReportCut {public StabilityHour Hour;public List<string> Keys=new List<string>();public string Validation,Extra;}
 public sealed class AutoReport {
  public ReportCut Cut;
  public int Schema=1;public ReportLine Line;public List<ReportSection> Sections=new List<ReportSection>();
  public string Text(){
   var b=new StringBuilder("DIAGNÓSTICO INCREMENTAL Nº "+Line.Seq+"\r\n");b.Append("Motivo: "+Line.Reason+"\r\nPeríodo: "+Local(Line.From)+" a "+Local(Line.To)+" (horário deste computador), "+Fmt.Span(Line.To-Line.From)+"\r\nBuild "+Line.Build+", motor "+Line.Engine+". PAPER MODE: resultados simulados, sem dinheiro real.\r\nContém só o que aconteceu depois do relatório anterior. A seção de comparação soma os relatórios do período maior.\r\n");
   foreach(var s in Sections){
    b.Append("\r\n"+s.Title.ToUpper(CultureInfo.GetCultureInfo("pt-BR"))+"\r\n");if(s.Rows.Count>0){int n=s.Columns.Length;var w=Enumerable.Range(0,n).Select(i=>Math.Min(46,Math.Max(s.Columns[i].Length,s.Rows.Max(r=>i<r.Length?r[i].Length:0)))).ToArray();foreach(var r in new[]{s.Columns}.Concat(s.Rows)){for(int i=0;i<n;i++){string c=i<r.Length?r[i]:"";b.Append(i==0?"  ":"  ");b.Append(i==n-1?c:c.PadRight(w[i]));}b.Append("\r\n");}}
    foreach(var x in s.Notes)b.Append("  "+x+"\r\n");
   }return b.ToString();
  }
  internal static string Local(DateTime t){return t.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");}
 }

 public static class ReportMath {
  public static StabilityHour Copy(StabilityHour h){if(h==null)return null;var c=StabilityHour.Merge(new[]{h});c.Hour=h.Hour.ToUniversalTime();c.Builds=new List<string>(h.Builds);return c;}
  // Counters between two moments: the hours since the mark, less what the first of them already had. Peaks belong to the whole clock hour.
  public static StabilityHour Slice(IEnumerable<StabilityHour> hours,StabilityHour mark,DateTime from){
   var key=new DateTime(from.Year,from.Month,from.Day,from.Hour,0,0,DateTimeKind.Utc);var part=hours.Where(h=>h.Hour.ToUniversalTime()>=key).ToArray();var t=StabilityHour.Merge(part);if(mark==null||!part.Any(h=>h.Hour.ToUniversalTime()==mark.Hour.ToUniversalTime()))return t;
   t.UpSeconds-=mark.UpSeconds;t.ValidSeconds-=mark.ValidSeconds;t.LostSeconds-=mark.LostSeconds;t.CpuSum-=mark.CpuSum;t.RamSum-=mark.RamSum;t.Beats-=mark.Beats;t.CpuBeats-=mark.CpuBeats;t.Interruptions-=mark.Interruptions;t.Restarts-=mark.Restarts;t.Cycles-=mark.Cycles;t.Delayed-=mark.Delayed;t.Failed-=mark.Failed;t.Missed-=mark.Missed;t.Audits-=mark.Audits;t.AuditFailures-=mark.AuditFailures;t.Configs-=mark.Configs;t.ConfigFailures-=mark.ConfigFailures;t.Evaluated-=mark.Evaluated;t.LogsDropped-=mark.LogsDropped;
   Less(t.Classes,mark.Classes);Less(t.Gates,mark.Gates);Less(t.Reasons,mark.Reasons);Less(t.Errors,mark.Errors);Less(t.Stops,mark.Stops);Less(t.Kinds,mark.Kinds);foreach(var x in mark.Sources){int[] v;if(t.Sources.TryGetValue(x.Key,out v))for(int i=0;i<4;i++)v[i]-=x.Value[i];}return t;
  }
  static void Less(Dictionary<string,int> all,Dictionary<string,int> old){foreach(var x in old){int v;if(!all.TryGetValue(x.Key,out v))continue;if(v<=x.Value)all.Remove(x.Key);else all[x.Key]=v-x.Value;}}
  // Reports that are due now. Several schedules that end together make one file. A long time closed makes one report, not many.
  public static int[] Due(ReportSettings s,Dictionary<string,DateTime> last,DateTime now){
   Func<int,double> passed=h=>{DateTime t;return last.TryGetValue(h.ToString(),out t)?(now-t.ToUniversalTime()).TotalHours:0;};var due=ReportSettings.Hours.Where(h=>s.Every(h)&&passed(h)>=h).ToArray();return due.Length==0?due:ReportSettings.Hours.Where(h=>s.Every(h)&&passed(h)>=h-.1).ToArray();
  }
  public static double? Median(IEnumerable<double?> values){var a=values.Where(v=>Fmt.Known(v)).Select(v=>v.Value).OrderBy(v=>v).ToArray();return a.Length==0?(double?)null:a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2;}
  static string Rate(double top,double bottom,string unit){return bottom<=0?Fmt.None:(top/bottom).ToString("0.##",CultureInfo.InvariantCulture)+unit;}
  // now against before, both as rates, because the two windows rarely have the same open time.
  public static ReportSection Compare(ReportLine now,ReportLine before,string title){
   var s=new ReportSection(title,"Indicador","Este período","Período anterior");if(before==null||before.UpHours<=0)return s.Note("Ainda não há relatórios anteriores suficientes para comparar.");
   s.Row("Tempo ativo",Hours(now.UpHours),Hours(before.UpHours)).Row("Avaliações por hora",Rate(now.Evaluated,now.UpHours,""),Rate(before.Evaluated,before.UpHours,"")).Row("Avaliações elegíveis",Rate(100.0*now.Eligible,now.Evaluated,"%"),Rate(100.0*before.Eligible,before.Evaluated,"%")).Row("Respostas úteis das APIs",Rate(100.0*now.Useful,now.Sent,"%"),Rate(100.0*before.Useful,before.Sent,"%")).Row("Falhas do programa por 24 h ativas",Rate(24.0*now.Errors,now.UpHours,""),Rate(24.0*before.Errors,before.UpHours,"")).Row("Interrupções da validação",now.Stops,before.Stops).Row("CPU média",Rate(now.CpuSum,now.CpuBeats,"%"),Rate(before.CpuSum,before.CpuBeats,"%")).Row("Memória máxima",Mb(now.RamMax),Mb(before.RamMax));
   if(now.Engine!=before.Engine)s.Note("Os períodos usam versões diferentes do motor ("+before.Engine+" e "+now.Engine+"). Os resultados das operações são experimentos separados e não são comparados.");
   else foreach(var name in now.Books.Keys.Union(before.Books.Keys).OrderBy(x=>x,StringComparer.Ordinal)){var a=Of(now,name);var b=Of(before,name);if(a[0]+b[0]==0)continue;string w=Names.Label(name);s.Row(w+": encerradas",a[0],b[0]).Row(w+": acertos",Rate(100*a[1],a[0],"%"),Rate(100*b[1],b[0],"%")).Row(w+": resultado líquido",Fmt.Signed(a[2]),Fmt.Signed(b[2])).Row(w+": retorno",Rate(100*a[2],a[3],"%"),Rate(100*b[2],b[3],"%"));if(a[0]<BookStats.Enough||b[0]<BookStats.Enough)s.Note(w+": menos de "+BookStats.Enough+" posições em um dos períodos. A diferença pode ser acaso.");}
   if(before.UpHours<now.UpHours/2)s.Note("O período anterior tem menos da metade do tempo ativo.");if(now.Build!=before.Build)s.Note("Builds: "+before.Build+" antes, "+now.Build+" agora.");return s;
  }
  static double[] Of(ReportLine l,string name){double[] v;return l.Books.TryGetValue(name,out v)?v:new double[6];}
  public static string Hours(double h){return h.ToString("0.0",CultureInfo.InvariantCulture)+" h";}
  public static string Mb(double bytes){return (bytes/1048576).ToString("0",CultureInfo.InvariantCulture)+" MB";}
 }

 public partial class MainForm {
  // ---- Automatic reports. They read what the program already counts, on the screen thread, and write files on another one.
  // A fault here waits five minutes and tries again; it never reaches the wallets, the engine nor the validation.
  ReportState auto;DateTime autoRetry;bool autoWriting,autoBroken,autoCheck,autoLost;string autoIssue;readonly HashSet<string> faultsSeen=new HashSet<string>();readonly List<string> faultsWaiting=new List<string>();DateTime stopsSeen;int crashesSeen=-1;
  string AutoPath(){return Path.Combine(folder,"diagnosticos-auto-v1.json");}
  internal string AutoFolder(){return Path.Combine(folder,"diagnosticos-auto");}
  // Whole seconds: the files keep milliseconds, and a trade must fall in the same report before and after a restart.
  static DateTime Second(DateTime t){t=t.ToUniversalTime();return new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerSecond,DateTimeKind.Utc);}
  void LoadAuto(DateTime now){
   if(auto!=null)return;try{if(File.Exists(AutoPath()))auto=Recover(AutoPath(),"Diagnósticos automáticos",x=>{var s=js.Deserialize<ReportState>(x);if(s==null||!s.Whole())throw new Exception("estado invalido");return s;});}
   catch(Exception e){autoBroken=true;autoIssue="O controle dos relatórios está ilegível e foi preservado. Os relatórios recomeçam agora, sem gravar por cima.";Log("Diagnósticos automáticos: "+e.Message);}
   if(auto==null){autoLost=true;auto=new ReportState{Mark=Second(now),Hour=ReportMath.Copy(stability.At(now))};foreach(int h in ReportSettings.Hours)auto.Last[h.ToString()]=auto.Mark;}auto.Settings.Clean();stopsSeen=now;
   autoCheck=true;try{Reconcile(now);}catch(Exception e){autoIssue="A pasta dos relatórios não pôde ser conferida ("+e.GetType().Name+"). Nenhum relatório novo é gravado antes disso.";Log("Diagnósticos automáticos: "+e.Message);}
  }
  // The folder is the proof of what was reported. A report that the control does not know, because the control is missing, late or was not saved, is
  // adopted: the number and the period go on from it. Runs at the start and again after any failure, always before a new report.
  void Reconcile(DateTime now){
   if(!autoCheck)return;var found=ReportFiles.After(AutoFolder(),auto.Seq,x=>js.Deserialize<AutoReport>(x));
   foreach(var f in found.Where(f=>f.Report!=null)){
    if(!f.HasText)ReportFiles.Complete(AutoFolder(),f.Stem,TextOf(f.Report));
    var line=f.Report.Line;line.File=f.Stem;auto.Index.Add(line);if(auto.Index.Count>600)auto.Index.RemoveAt(0);auto.Seq=f.Number;
    var to=line.To.ToUniversalTime();if(to>now)to=Second(now);var cut=f.Report.Cut??new ReportCut();if(autoLost||to>=auto.Mark.ToUniversalTime()){auto.Mark=to;auto.Hour=cut.Hour;}
    foreach(var k in cut.Keys??new List<string>())auto.Last[k]=to;if(cut.Validation!=null&&!auto.Validations.Contains(cut.Validation))auto.Validations.Add(cut.Validation);
   }
   if(found.Highest>auto.Seq)auto.Seq=found.Highest;autoCheck=autoLost=false;if(found.Any(f=>f.Report!=null)){Log("Diagnósticos automáticos: controle retomado a partir do relatório "+auto.Seq+".");SaveAuto();}
  }
  static string TextOf(AutoReport r){return Secrets.Clean(r.Text()+(r.Cut==null||r.Cut.Extra==null?"":"\r\n"+r.Cut.Extra));}
  void SaveAuto(){if(autoBroken||auto==null)return;Atomic(AutoPath(),js.Serialize(auto));}
  // What stopped the program from working as expected. Switching a service off or closing the program is a choice, not a fault.
  void WatchFaults(DateTime now){
   var active=new List<string>();if(storageFault)active.Add("gravação das carteiras bloqueada");if(shadowFault)active.Add("estudos do Shadow sem gravação");if(DiagnosticsLog.Stopped)active.Add("registros de diagnóstico parados");
   foreach(var x in active)if(faultsSeen.Add(x))faultsWaiting.Add(x);faultsSeen.RemoveWhere(x=>!active.Contains(x));
   foreach(var s in stability.Data.Stops.Where(s=>s.When.ToUniversalTime()>stopsSeen&&s.Reason!=ServiceState.ScannerOff&&s.Reason!=ServiceState.ExitsOff&&s.Reason!="programa reiniciado"))faultsWaiting.Add("validação interrompida: "+s.Text);stopsSeen=now;
   int crashes=stability.Data.Hours.Sum(h=>h.Errors.Values.Sum());if(crashesSeen>=0&&crashes>crashesSeen)faultsWaiting.Add(crashes-crashesSeen+(crashes-crashesSeen==1?" falha isolada do programa":" falhas isoladas do programa"));crashesSeen=crashes;if(faultsWaiting.Count>20)faultsWaiting.RemoveRange(20,faultsWaiting.Count-20);
  }
  static readonly TimeSpan Grouping=TimeSpan.FromMinutes(30);
  bool Rested(string kind,DateTime now){DateTime t;return !auto.Last.TryGetValue(kind,out t)||now-t.ToUniversalTime()>=Grouping;}
  bool ClosedSince(DateTime from){foreach(var b in books.Values)for(int i=b.History.Count-1;i>=0&&b.History[i].Time.ToUniversalTime()>=from;i--)if(b.History[i].OutcomePnl.HasValue)return true;return false;}
  // Called by the heartbeat. One file may answer several reasons.
  void AutoStep(DateTime now){using(ui.Step("Relatorio automatico"))AutoStepNow(now);}
  void AutoStepNow(DateTime now){
   if(closing||autoWriting)return;try{
    if(auto==null){LoadAuto(now);SaveAuto();}WatchFaults(now);if(now<autoRetry)return;Reconcile(now);var s=auto.Settings;var why=new List<string>();var keys=new List<string>();int window=0;
    foreach(int h in ReportMath.Due(s,auto.Last,now)){why.Add("a cada "+h+" horas");keys.Add(h.ToString());window=h;}
    string valid=null;var run=stability.Current;if(s.AtValidation&&run!=null&&run.Complete){valid=run.Build+"|"+Second(run.Start).Ticks;if(auto.Validations.Contains(valid))valid=null;else{why.Add("validação de 72 horas concluída");window=72;}}
    var mark=auto.Mark.ToUniversalTime();if(s.AfterClose&&Rested("encerramento",now)&&ClosedSince(mark)){why.Add("operação encerrada");keys.Add("encerramento");}
    if(!s.AfterFault)faultsWaiting.Clear();else if(faultsWaiting.Count>0&&Rested("falha",now)){why.Add("falha crítica: "+string.Join("; ",faultsWaiting.Distinct()));keys.Add("falha");}
    if(why.Count>0)MakeReport(now,string.Join(", ",why),keys,window,valid);
   }catch(Exception e){AutoFault(e);}
  }
  void AutoFault(Exception e){autoCheck=true;autoRetry=DateTime.UtcNow.AddMinutes(5);autoIssue="O último relatório não foi gravado ("+e.GetType().Name+"). Nova tentativa às "+autoRetry.ToLocalTime().ToString("HH:mm")+". Nada foi perdido: o próximo cobre o mesmo período.";Log("Diagnóstico automático adiado: "+e.Message);}
  void ReportNow(){if(autoWriting){Notify("Um relatório já está sendo gravado.","info",Theme.Cyan,false);return;}try{var now=DateTime.UtcNow;LoadAuto(now);Reconcile(now);MakeReport(now,"pedido na tela",new List<string>(),24,null);}catch(Exception e){AutoFault(e);RenderAuto();}}
  async void MakeReport(DateTime now,string why,List<string> keys,int window,string valid){
   autoWriting=true;var to=Second(now);
   try{
    var hour=ReportMath.Copy(stability.At(to));var report=Collect(to,why,window);string extra=valid==null?null:SourceLabel(stability.Report(AllTrades()));int faults=faultsWaiting.Count;string dir=AutoFolder(),stem="diagnostico-"+report.Line.Seq.ToString("000000")+"-"+to.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture);report.Line.File=stem;var settings=auto.Settings;report.Cut=new ReportCut{Hour=hour,Keys=keys,Validation=valid,Extra=extra};string text=TextOf(report),json=Secrets.Clean(js.Serialize(report));
    var write=Task.Run(()=>{long n=ReportFiles.Write(dir,stem,text,json,x=>new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<AutoReport>(x));ReportFiles.Trim(dir,settings.KeepDays,settings.KeepMb,to);return n;});autoWork=write;report.Line.Bytes=await write;
    // Only now the period counts as reported. A failure before this point makes the next report cover it again, under the same number.
    auto.Seq=report.Line.Seq;auto.Mark=to;auto.Hour=hour;auto.Index.Add(report.Line);if(auto.Index.Count>600)auto.Index.RemoveAt(0);foreach(var k in keys)auto.Last[k]=to;if(valid!=null)auto.Validations.Add(valid);if(faults>0)faultsWaiting.RemoveRange(0,Math.Min(faults,faultsWaiting.Count));autoIssue=autoBroken?autoIssue:null;if(!closing){SaveAuto();Event(null,null,"Diagnóstico nº "+report.Line.Seq+" gravado","history",Theme.Text2,why);}
   }catch(Exception e){if(!closing)AutoFault(e);}finally{autoWriting=false;}if(!closing)RenderAuto();
  }

  // ---- Contents
  internal AutoReport Collect(DateTime to,string why,int window){
   var from=auto.Mark.ToUniversalTime();var when=new Period(from,to);var h=ReportMath.Slice(stability.Data.Hours,auto.Hour,from);var line=new ReportLine{Seq=auto.Seq+1,From=from,To=to,Build=BuildNumber,Engine=ObservationResearch.CurrentEngine,Reason=why,UpHours=Math.Max(0,h.UpSeconds)/3600,Evaluated=h.Evaluated,Errors=h.Errors.Values.Sum(),Stops=h.Stops.Values.Sum(),Restarts=h.Restarts,Cycles=h.Cycles,Beats=h.Beats,CpuBeats=h.CpuBeats,CpuSum=h.CpuSum,RamMax=h.RamMax,LagMax=h.LagMax,Sent=h.Sources.Values.Sum(v=>(long)v[0]),Useful=h.Sources.Values.Sum(v=>(long)v[2]),Failed=h.Sources.Values.Sum(v=>(long)v[3])};int eligible;h.Classes.TryGetValue("elegivel",out eligible);line.Eligible=eligible;
   var r=new AutoReport{Line=line};var all=books.ToDictionary(b=>b.Key,b=>Ledger.Build(b.Value));Func<LedgerPosition,bool> ended=p=>!p.Open&&p.Closed!=DateTime.MinValue&&when.Has(p.Closed);var closed=all.SelectMany(b=>b.Value.Where(ended).Select(p=>new KeyValuePair<string,LedgerPosition>(b.Key,p))).OrderBy(x=>x.Value.Closed).ToArray();
   // 1. Trades, by wallet
   var ops=new ReportSection("Resumo das operações","Carteira","Compras","Vendas","Encerradas","Acertos","Resultado líquido","Profit factor","Custos","Abertas agora");
   foreach(var b in all){var s=BookStats.Of(b.Value,when);int open=b.Value.Count(p=>p.Open);line.Buys+=s.Buys;line.Sells+=s.Sells;line.Books[b.Key]=new[]{s.Closed,s.Wins,s.NetClosed,s.Invested,s.GainSum,s.LossSum};if(s.Trades==0&&open==0)continue;ops.Row(Names.Label(b.Key),s.Buys,s.Sells,s.Closed,Fmt.Pct(s.WinRate,0),s.Closed==0?Fmt.None:Fmt.Signed(s.NetClosed),s.FactorText,Fmt.Money(s.Costs),open);if(s.Unknown>0)ops.Note(Names.Label(b.Key)+": "+s.Unknown+" posições sem resultado conhecido ficaram fora.");}
   if(ops.Rows.Count==0)ops.Note("Nenhuma operação no período e nenhuma posição aberta.");else ops.Note("Carteiras são experimentos separados e não são somadas.");if(closed.Length>0&&closed.Length<BookStats.Enough)ops.Note("Amostra insuficiente: "+closed.Length+" posições encerradas. Os números descrevem o período e não indicam desempenho futuro.");r.Sections.Add(ops);
   if(closed.Length>0){var each=new ReportSection("Posições encerradas","Token","Carteira","Estratégia","Encerrada em","Comprado","Vendido","Líquido","Retorno","Duração","Saída");foreach(var x in closed.Take(150)){var p=x.Value;each.Row(p.Symbol,Names.Label(x.Key),Names.Label(p.Strategy??"Manual"),AutoReport.Local(p.Closed),p.NoEntry?Fmt.None:Fmt.Money(p.Bought),Fmt.Money(p.Sold),Fmt.Signed(p.Net),Fmt.Change(p.Percent),p.Minutes.HasValue?Fmt.Span(TimeSpan.FromMinutes(p.Minutes.Value)):Fmt.None,ExitGroup(p.ExitReason));}if(closed.Length>150)each.Note("Mais "+(closed.Length-150)+" posições estão no CSV do portfólio.");r.Sections.Add(each);}
   // 2. Losses: the exit that was recorded, and facts measured during the trade. No guess about why the market fell.
   var lost=closed.Where(x=>x.Value.Net<0).ToArray();var loss=new ReportSection("Motivos das perdas","Saída registrada","Perdas","Soma","Média","Só pelos custos","Estiveram no lucro","Mediana da duração");
   foreach(var g in lost.GroupBy(x=>ExitGroup(x.Value.ExitReason)).OrderBy(g=>g.Sum(x=>x.Value.Net))){int known=g.Count(x=>x.Value.Costs.HasValue),best=g.Count(x=>x.Value.Trades.Last().BestNet.HasValue);loss.Row(g.Key,g.Count(),Fmt.Signed(g.Sum(x=>x.Value.Net)),Fmt.Signed(g.Average(x=>x.Value.Net)),known==0?Fmt.None:g.Count(x=>x.Value.Net+x.Value.Costs>0)+" de "+known,best==0?Fmt.None:g.Count(x=>x.Value.Trades.Last().BestNet>0)+" de "+best,Minutes(ReportMath.Median(g.Select(x=>x.Value.Minutes))));}
   if(lost.Length==0)loss.Note("Nenhuma perda no período.");else loss.Note("\"Só pelos custos\": o preço teria dado lucro sem gas, taxa, imposto, desvio e impacto. \"Estiveram no lucro\": o resultado líquido estimado chegou a ficar positivo antes da perda.");r.Sections.Add(loss);
   // 3. Providers
   var api=new ReportSection("Saúde das APIs","Fonte","Consultas","Responderam","Úteis","Falhas","Mediana na sessão","P95 na sessão");var live=HealthBySource().ToDictionary(x=>x.Name);foreach(var x in h.Sources.Where(x=>x.Value[0]>0).OrderByDescending(x=>x.Value[0])){SourceHealth now;live.TryGetValue(x.Key,out now);api.Row(SourceLabel(x.Key),x.Value[0],Part(x.Value[1],x.Value[0]),Part(x.Value[2],x.Value[0]),x.Value[3],Ms(now==null?null:now.Median),Ms(now==null?null:now.P95));}if(api.Rows.Count==0)api.Note("Nenhuma consulta no período.");r.Sections.Add(api);
   // 4. Quotes behind the trades of the period
   var trades=all.SelectMany(b=>b.Value).SelectMany(p=>p.Trades).Where(t=>when.Has(t.Time.ToUniversalTime())).ToArray();var q=new ReportSection("Qualidade das cotações","Medida","Com registro","Mediana","Pior");Action<string,Func<Trade,double?>,string> measure=(name,get,unit)=>{var v=trades.Select(get).Where(x=>Fmt.Known(x)).ToArray();if(trades.Length>0)q.Row(name,v.Length+" de "+trades.Length,v.Length==0?Fmt.None:ReportMath.Median(v).Value.ToString("0.##",CultureInfo.InvariantCulture)+unit,v.Length==0?Fmt.None:v.Max().Value.ToString("0.##",CultureInfo.InvariantCulture)+unit);};
   measure("Idade da cotação usada",t=>t.QuoteAgeMs/1000," s");measure("Diferença entre fontes",t=>t.SourceGapPct.HasValue?(double?)Math.Abs(t.SourceGapPct.Value):null,"%");measure("Compra: preço decidido e executado",t=>t.Side==Ledger.Purchase&&t.PlannedPrice>0&&t.FillPrice>0?(double?)Math.Abs((t.FillPrice.Value/t.PlannedPrice.Value-1)*100):null,"%");if(trades.Length==0)q.Note("Nenhuma operação no período.");
   var stale=StaleBySource().Where(x=>x.Value>0).ToArray();q.Note("Leituras vencidas na tela agora: "+(stale.Length==0?"nenhuma":string.Join(", ",stale.Select(x=>x.Key+" "+x.Value)))+".");var blind=services.Positions.Values.Where(p=>p.State!=CheckState.Valued).ToArray();if(blind.Length>0)q.Note("Posições sem avaliação agora: "+string.Join("; ",blind.Take(10).Select(p=>p.Symbol+", "+PositionCheck.Label(p.State)))+".");q.Note("A idade da cotação conta a partir do recebimento. A fonte pode ter repetido um preço mais antigo.");r.Sections.Add(q);
   // 5. Refused
   var no=new ReportSection("Oportunidades rejeitadas","Motivo","Avaliações","Parte");int refused=h.Reasons.Values.Sum();foreach(var x in h.Reasons.OrderByDescending(x=>x.Value).Take(15))no.Row(Names.Human(PlainReason(x.Key)),x.Value,Part(x.Value,refused));if(refused==0)no.Note("Nenhuma avaliação rejeitada no período.");else no.Note(h.Contracts.Count+" contratos diferentes nas horas do período e "+h.Evaluated+" avaliações. O mesmo token é avaliado de novo a cada ciclo.");r.Sections.Add(no);
   var ready=shadowCompleted.Where(a=>StudyRules.Current(a)&&when.Has(a.LastQuote.ToUniversalTime())).ToArray();
   // A token blocked because GoPlus and the chain disagree has a study of its own, besides the common one. The two never share a count.
   Func<string,ShadowStudy[],string,ReportSection> studies=(title,after,none)=>{var study=new ReportSection(title,"Motivo da rejeição","Estudos","Com resultado","Mediana líquida em 60 min","TP primeiro","SL primeiro","Pool esvaziado");foreach(var g in after.GroupBy(a=>Names.Human(PlainReason(a.Reason))).OrderByDescending(g=>g.Count()).Take(12)){var net=g.Select(a=>{double? v;return a.Net.TryGetValue("60",out v)?v:null;}).Where(v=>v.HasValue).ToArray();study.Row(g.Key,g.Count(),net.Length,Fmt.Change(ReportMath.Median(net)),g.Count(a=>a.Barrier.StartsWith("TP",StringComparison.Ordinal)),g.Count(a=>a.Barrier.StartsWith("SL",StringComparison.Ordinal)),g.Count(a=>a.Trace!=null&&Rejections.Gone(a).HasValue));}study.Note(after.Length==0?none:"Estudo hipotético, sem ordem e sem confirmação de execução. Não prova que o filtro estava errado. A mediana só usa estudos com preço válido em 60 min: pools esvaziados antes disso ficam fora dela e fariam o resultado parecer pior."+(after.Length<30?" Amostra pequena.":""));return study;};
   Func<ShadowStudy,bool> split=a=>a.Experiment==CreatorSplit.Experiment;r.Sections.Add(studies("O que aconteceu com as rejeitadas (Shadow)",ready.Where(a=>!split(a)).ToArray(),"Nenhum estudo concluído no período."));if(ready.Any(split)){var x=studies("Bloqueados por divergência entre GoPlus e RPC (Shadow)",ready.Where(split).ToArray(),"");x.Note("O bloqueio continua valendo. O mesmo token pode aparecer também na lista das rejeitadas, por isso as duas não se somam.");r.Sections.Add(x);}
   r.Sections.Add(RejectionSection(RejectionSummary.Of(rejections.Where(x=>x.Engine==ObservationResearch.CurrentEngine&&when.Has(x.Ended.ToUniversalTime())),0,0)));r.Sections.AddRange(EvoSections());
   // 6. Strategies, apart by wallet and engine version
   if(closed.Length>0){var by=new ReportSection("Desempenho por estratégia","Carteira","Estratégia","Motor","Encerradas","Acertos","Líquido","Retorno","Amostra");foreach(var g in closed.GroupBy(x=>new{W=x.Key,S=x.Value.Strategy??"Manual",E=x.Value.Engine??"Legado"}).OrderByDescending(g=>g.Count())){var s=BookStats.Of(g.Select(x=>x.Value),when);by.Row(Names.Label(g.Key.W),Names.Label(g.Key.S),g.Key.E,s.Closed,Fmt.Pct(s.WinRate,0),s.Closed==0?Fmt.None:Fmt.Signed(s.NetClosed),Fmt.Change(s.ReturnPct),s.Few?"insuficiente":"20 ou mais");}r.Sections.Add(by);}
   // 7. Resources
   var use=new ReportSection("Consumo de recursos","Recurso","Valor");use.Row("Tempo ativo",ReportMath.Hours(line.UpHours)+" de "+ReportMath.Hours((to-from).TotalHours)).Row("CPU",line.CpuBeats<=0?Fmt.None:(line.CpuSum/line.CpuBeats).ToString("0.00",CultureInfo.InvariantCulture)+"% em média, "+h.CpuMax.ToString("0.00",CultureInfo.InvariantCulture)+"% no pico").Row("Memória",h.Beats<=0?Fmt.None:ReportMath.Mb(h.RamSum/h.Beats)+" em média, "+ReportMath.Mb(h.RamMax)+" no pico").Row("Maior atraso da tela",h.LagMax.ToString("0",CultureInfo.InvariantCulture)+" ms").Row("Ciclos",h.Cycles+" concluídos, "+h.Delayed+" atrasados, "+h.Failed+" com falha, "+h.Missed+" pulados").Row("Registros em disco",DiagnosticsLog.UsedMb.ToString("0.0",CultureInfo.InvariantCulture)+" MB").Note("Os picos valem para as horas cheias que o período toca.");r.Sections.Add(use);
   // 8. Faults and inconsistencies
   var bad=new ReportSection("Falhas e inconsistências","Tipo","Detalhe","Vezes");foreach(var x in h.Errors.OrderByDescending(x=>x.Value).Take(20))bad.Row("Falha isolada",x.Key,x.Value);foreach(var x in h.Stops)bad.Row("Validação interrompida",x.Key,x.Value);if(h.Restarts>0)bad.Row("Reinício do programa",ReportMath.Hours(h.LostSeconds/3600)+" sem registro",h.Restarts);if(h.LogsDropped>0)bad.Row("Registros omitidos","diagnóstico local",h.LogsDropped);if(h.ConfigFailures>0)bad.Row("Configuração não gravada","diagnóstico local",h.ConfigFailures);foreach(var x in faultsSeen)bad.Row("Em andamento",x,1);
   foreach(var b in books){string issue=BookIssue(b.Value,InitialCash(b.Key));if(issue!=null)bad.Row("Livro divergente",Names.Label(b.Key)+": "+Names.Human(issue),1);}foreach(var x in closed.Where(x=>x.Value.Issue!=null).Take(20))bad.Row("Posição com registro incompleto",x.Value.Symbol+": "+x.Value.Issue,1);if(bad.Rows.Count==0)bad.Note("Nenhuma registrada no período.");bad.Note(stability.Verdict);bad.Note(stability.Observation);r.Sections.Add(bad);
   // 9. Against the past, by adding the small lines of the earlier reports
   int size=window>0?window:24;var current=window>0?auto.Index.Where(l=>l.To.ToUniversalTime()>to.AddHours(-size)).Concat(new[]{line}).ToArray():new[]{line};var start=current.Min(l=>l.From.ToUniversalTime());var older=auto.Index.Where(l=>!current.Contains(l)&&l.To.ToUniversalTime()>start.AddHours(-size)&&l.To.ToUniversalTime()<=start).ToArray();
   r.Sections.Add(ReportMath.Compare(ReportLine.Sum(current),older.Length==0?null:ReportLine.Sum(older),window>0?"Comparação: últimas "+size+" horas e as "+size+" anteriores":"Comparação com as "+size+" horas anteriores"));return r;
  }
  static string Part(double n,double total){return total<=0?Fmt.None:Fmt.Pct(100*n/total);}static string Minutes(double? v){return v.HasValue?Fmt.Span(TimeSpan.FromMinutes(v.Value)):Fmt.None;}

  // ---- Screen
  Grid autoGrid;RichTextBox autoText;Label autoState;string autoShown;
  // Closing the program waits a little for the file being written, so that it is not left cut.
  Task autoWork;
  static void Finish(Task work){try{if(work!=null)work.Wait(5000);}catch(AggregateException){}}
  Control BuildAuto(){
   Disposed+=delegate{Finish(autoWork);};
   autoGrid=G("Nº","Fim do período","Duração","Motivo","Encerradas","Falhas","Tamanho").Widths(40,95,60,200,65,50,75).Right(0,4,5,6);autoGrid.Empty="Nenhum relatório ainda. O primeiro sai no próximo motivo marcado acima.";autoGrid.SelectionChanged+=delegate{if(autoGrid.SelectedRows.Count>0)ShowReport(autoGrid.SelectedRows[0].Tag as string);};autoText=R();autoText.WordWrap=false;autoState=L("");autoState.MaximumSize=new Size(Theme.S(1150),0);
   Func<string,Func<ReportSettings,bool>,Action<ReportSettings,bool>,Toggle> pick=(name,get,set)=>{var box=Option(get(new ReportSettings()));autoSync.Add(()=>box.Checked=get(auto.Settings));box.CheckedChanged+=delegate{if(auto==null||get(auto.Settings)==box.Checked)return;set(auto.Settings,box.Checked);KeepSettings();};return new Toggle(name,box);};
   var days=new NumericUpDown{Minimum=1,Maximum=365,Value=60};autoSync.Add(()=>days.Value=auto.Settings.KeepDays);days.ValueChanged+=delegate{if(auto!=null&&auto.Settings.KeepDays!=(int)days.Value){auto.Settings.KeepDays=(int)days.Value;KeepSettings();}};
   var body=new Deck(false,8);body.Add(Frame(autoGrid),1,360).Add(Frame(autoText,8),1.2,360);
   return Stack(body,Strip(pick("6 h",s=>s.Every6,(s,on)=>{s.Every6=on;Restart(6);}),pick("12 h",s=>s.Every12,(s,on)=>{s.Every12=on;Restart(12);}),pick("24 h",s=>s.Every24,(s,on)=>{s.Every24=on;Restart(24);}),pick("Ao completar 72 h",s=>s.AtValidation,(s,on)=>s.AtValidation=on),pick("Após encerrar operação",s=>s.AfterClose,(s,on)=>s.AfterClose=on),pick("Após falha crítica",s=>s.AfterFault,(s,on)=>s.AfterFault=on),L("Guardar por"),new NumberField(days,104,"dias")),Strip(B("Gerar agora",ReportNow,Tone.Primary,"history"),B("Abrir pasta",()=>{Directory.CreateDirectory(AutoFolder());using(Process.Start("explorer.exe",AutoFolder())){}},Tone.Quiet,"folder"),B("Copiar resumo limpo",CopyClean,Tone.Quiet,"copy"),autoState));
  }
  readonly List<Action> autoSync=new List<Action>();
  // A schedule that was off starts to count when it is switched on.
  void Restart(int hours){if(auto.Settings.Every(hours))auto.Last[hours.ToString()]=Second(DateTime.UtcNow);}
  void KeepSettings(){try{SaveAuto();}catch(Exception e){Log("Agenda dos diagnósticos não gravada: "+e.Message);}RenderAuto();}
  void RenderAuto(){
   if(autoGrid==null||!Showing("Diagnósticos")||diagnosticPages.Index!=5)return;if(auto==null)LoadAuto(DateTime.UtcNow);foreach(var x in autoSync)x();
   autoGrid.Sync(auto.Index.AsEnumerable().Reverse().Take(300).Select(l=>new GridRow(l.File,l.Seq,l.To.ToLocalTime().ToString("dd/MM HH:mm"),Fmt.Span(l.To-l.From),l.Reason,l.Closed,l.Errors,(l.Bytes/1024.0).ToString("0",CultureInfo.InvariantCulture)+" KB").Key(1,l.To.Ticks).Key(2,(l.To-l.From).TotalSeconds).Tip(3,l.Reason).Tint(5,l.Errors>0?Theme.Red:Theme.Text3)).ToArray());
   var next=ReportSettings.Hours.Where(auto.Settings.Every).Select(h=>auto.Last[h.ToString()].ToUniversalTime().AddHours(h)).DefaultIfEmpty(DateTime.MinValue).Min();
   autoState.Text=(autoIssue!=null?autoIssue+" ":"")+"Período em aberto desde "+auto.Mark.ToLocalTime().ToString("dd/MM HH:mm")+". "+(next==DateTime.MinValue?"Sem horário marcado.":"Próximo por horário: "+next.ToLocalTime().ToString("dd/MM HH:mm")+".")+" "+OutboundGate.StateText;autoState.ForeColor=autoIssue!=null?Theme.Amber:Theme.Text2;if(autoShown==null&&auto.Index.Count>0)ShowReport(auto.Index[auto.Index.Count-1].File);
  }
  void ShowReport(string stem){if(stem==null||stem==autoShown)return;autoShown=stem;string path=Path.Combine(AutoFolder(),stem+".txt");try{autoText.Text=File.Exists(path)?File.ReadAllText(path):"O arquivo deste relatório já foi removido pela limpeza automática. Os totais continuam na lista e nas comparações.";}catch(Exception e){autoText.Text="Não foi possível abrir o relatório: "+e.Message;}autoText.Select(0,0);}
  // The same text that a future integration would send, for the person to read and paste where they want.
  void CopyClean(){
   string path=autoShown==null?null:Path.Combine(AutoFolder(),autoShown+".json");if(path==null||!File.Exists(path)){Notify("Escolha um relatório que ainda tenha arquivo.","info",Theme.Cyan,false);return;}
   var clean=OutboundText.Of(js.Deserialize<AutoReport>(File.ReadAllText(path)));if(!clean.Ok){Notify("O resumo ainda tinha conteúdo com formato sensível e não foi copiado.","triangle-alert",Theme.Amber,false);return;}CopyText(clean.Text,"Resumo limpo copiado, "+clean.Text.Length+" caracteres");
  }
 }

 public static class ReportFiles {
  public sealed class Found {public int Number;public string Stem;public AutoReport Report;public bool HasText;}
  public sealed class FoundList:List<Found> {public int Highest;}
  static int Number(string file){int n;string name=Path.GetFileName(file);return name.Length>18&&name[18]=='-'&&int.TryParse(name.Substring(12,6),NumberStyles.None,CultureInfo.InvariantCulture,out n)?n:0;}
  static AutoReport Parse(string path,int number,Func<string,AutoReport> parse){try{var r=parse(File.ReadAllText(path,Encoding.UTF8));return r!=null&&r.Sections!=null&&r.Line!=null&&r.Line.Whole()&&r.Line.Seq==number&&r.Line.To>DateTime.MinValue?r:null;}catch(IOException){throw;}catch(Exception){return null;}}
  // Reports with a number above the known one, in order. Data come first when writing, so data without text is a report whose text can be made again,
  // and a text without valid data once was a report: its number is never used again. What is left of an interrupted attempt does not count.
  public static FoundList After(string dir,int known,Func<string,AutoReport> parse){
   var list=new FoundList();if(!Directory.Exists(dir))return list;
   foreach(var g in Directory.GetFiles(dir,"diagnostico-??????-*").Where(f=>!f.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)&&Number(f)>known).GroupBy(Number).OrderBy(g=>g.Key)){
    Found best=null;foreach(var json in g.Where(f=>f.EndsWith(".json",StringComparison.OrdinalIgnoreCase)).OrderBy(f=>f,StringComparer.Ordinal)){var report=Parse(json,g.Key,parse);if(report!=null)best=new Found{Number=g.Key,Stem=Path.GetFileNameWithoutExtension(json),Report=report,HasText=File.Exists(Path.ChangeExtension(json,".txt"))};}
    if(best!=null)list.Add(best);if(best!=null||g.Any(f=>f.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)))list.Highest=g.Key;}
   return list;
  }
  // Two files with the same name: the data and the text for reading. An existing report is never replaced. Only the remains of an attempt that
  // did not finish are removed: temporary files, and data that cannot be read and never had a text.
  public static long Write(string dir,string stem,string text,string json,Func<string,AutoReport> parse){
   Directory.CreateDirectory(dir);string prefix=stem.Substring(0,18);int number=Number(stem);var same=Directory.GetFiles(dir,prefix+"-*");
   if(same.Any(f=>f.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".json",StringComparison.OrdinalIgnoreCase)&&Parse(f,number,parse)!=null))throw new IOException("O relatório "+number+" já existe e não é substituído.");
   foreach(var old in same)File.Delete(old);return Put(dir,stem+".json",json,false)+Put(dir,stem+".txt",text,true);
  }
  public static void Complete(string dir,string stem,string text){Put(dir,stem+".txt",text,true);}
  static long Put(string dir,string name,string text,bool mark){
   string path=Path.Combine(dir,name),part=path+".tmp";var bytes=new UTF8Encoding(mark).GetPreamble().Concat(new UTF8Encoding(false).GetBytes(text)).ToArray();
   using(var s=new FileStream(part,FileMode.Create,FileAccess.Write,FileShare.None)){s.Write(bytes,0,bytes.Length);s.Flush(true);}File.Move(part,path);return bytes.Length;
  }
  // The finished reports at this moment. An export takes the list together with its cut: a report made while the package is being written has a later
  // time than the package and must stay out of it. A finished report never changes, so the copy may come later. One that the limits removed meanwhile is skipped.
  public static string[] List(string dir){return !Directory.Exists(dir)?new string[0]:Directory.GetFiles(dir,"diagnostico-??????-*").Where(f=>!f.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)).OrderBy(f=>f,StringComparer.Ordinal).ToArray();}
  public static void CopyTo(string[] files,string to){if(files.Length==0)return;Directory.CreateDirectory(to);foreach(var f in files)try{File.Copy(f,Path.Combine(to,Path.GetFileName(f)),true);}catch(FileNotFoundException){}}
  // Oldest first, only files with the name of this feature. The last report always stays.
  public static int Trim(string dir,int days,int mb,DateTime now){
   var groups=Directory.GetFiles(dir,"diagnostico-??????-*").GroupBy(f=>Path.GetFileName(f).Substring(0,18)).OrderByDescending(g=>g.Key,StringComparer.Ordinal).ToArray();long sum=0;int removed=0;for(int i=0;i<groups.Length;i++){sum+=groups[i].Sum(f=>new FileInfo(f).Length);if(i==0)continue;DateTime made;string stamp=Path.GetFileName(groups[i].First());bool old=stamp.Length>=34&&DateTime.TryParseExact(stamp.Substring(19,15),"yyyyMMdd-HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out made)&&(now-made).TotalDays>days;if(old||sum>mb*1048576L)foreach(var f in groups[i]){try{File.Delete(f);removed++;}catch(IOException){}}}return removed;
  }
 }
}
