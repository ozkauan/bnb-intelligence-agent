using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BNBIntelligence {
 // Names what the window was doing while it did not answer. The scanner, the monitor, the stops and the orders are started by timers of the same thread,
 // so a frozen window delays all of them by the same time. Only the window thread is followed, and nothing here changes what the program does.
 public sealed class UiTrace {
  public const int LimitMs=1000;
  sealed class Mark:IDisposable {public UiTrace Owner;public string Name;public Stopwatch Clock;public void Dispose(){if(Owner!=null){Owner.Done(this);Owner=null;}}}
  static readonly Mark Nothing=new Mark();
  readonly int thread=System.Threading.Thread.CurrentThread.ManagedThreadId;readonly Dictionary<string,double> spent=new Dictionary<string,double>(StringComparer.Ordinal);readonly int[] collections=new int[3];TimeSpan cpu;
  public IDisposable Step(string name){return System.Threading.Thread.CurrentThread.ManagedThreadId!=thread?Nothing:new Mark{Owner=this,Name=name,Clock=Stopwatch.StartNew()};}
  void Done(Mark m){double ms;spent.TryGetValue(m.Name,out ms);spent[m.Name]=ms+m.Clock.Elapsed.TotalMilliseconds;}
  // The steps since the last beat, the longest first. A step inside another counts in both. Empty = the time was not spent in a known step.
  public string Steps(){return string.Join("; ",spent.Where(x=>x.Value>=20).OrderByDescending(x=>x.Value).Take(6).Select(x=>x.Key+" "+Math.Round(x.Value)+" ms"));}
  // Collections of memory since the last beat, by generation.
  public int[] Collected(){return collections.Select((n,i)=>GC.CollectionCount(i)-n).ToArray();}
  // Processor time of the whole program since the last beat. Much less than the delay = the program was waiting, for the disk or for Windows.
  public double? Busy(){try{using(var p=Process.GetCurrentProcess()){var now=p.TotalProcessorTime;double ms=(now-cpu).TotalMilliseconds;return cpu==TimeSpan.Zero?(double?)null:ms;}}catch{return null;}}
  public void Beat(){spent.Clear();for(int i=0;i<3;i++)collections[i]=GC.CollectionCount(i);}
  // Reading the processor time costs more than the rest, so it is taken only from time to time.
  public void MarkCpu(){try{using(var p=Process.GetCurrentProcess())cpu=p.TotalProcessorTime;}catch{cpu=TimeSpan.Zero;}}
 }
 public partial class MainForm {
  readonly UiTrace ui=new UiTrace();DateTime cpuMarked;internal double LastDelay;internal string LastDelaySteps;
  void MeasureLag(){
   var now=DateTime.UtcNow;double lag=lastPulse==DateTime.MinValue?0:(now-lastPulse).TotalMilliseconds-pulseTimer.Interval;uiLag=Math.Max(uiLag,lag);
   if(lag>=UiTrace.LimitMs){
    var gc=ui.Collected();LastDelay=lag;LastDelaySteps=ui.Steps();int held=books.Values.Sum(b=>b.Positions.Count);
    DiagnosticsLog.Write("atrasos_tela","inicio_utc,atraso_ms,etapas,gc0,gc1,gc2,memoria_gerenciada_bytes,processador_ms,processador_desde_utc,scanner_ocupado,monitor_ocupado,acompanhamento_ocupado,exportando,posicoes_abertas,ordens,ultimo_monitor_utc",lastPulse,lag,LastDelaySteps.Length==0?"fora das etapas conhecidas":LastDelaySteps,gc[0],gc[1],gc[2],GC.GetTotalMemory(false),ui.Busy(),cpuMarked,scanRunning,monitoring,following,exporting,held,queues.Count,lastMonitor);
   }
   ui.Beat();if(now-cpuMarked>=TimeSpan.FromSeconds(5)){ui.MarkCpu();cpuMarked=now;}lastPulse=now;
  }
 }
}
