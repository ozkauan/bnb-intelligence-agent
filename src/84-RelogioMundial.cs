using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The clock of the computer may be wrong. In the validation of build 521 it was about three minutes late: no block of BNB Chain was accepted as recent, and the
 // three newest candles of every chart were dropped as "not closed yet". Times created here, such as the arrival of a quote, are only compared with each other
 // and keep using the clock of the computer. Times that come from outside (blocks, candles, creation of pools) are compared with this one.
 // The source is the Date header that every web server sends. It is kept against a counter that does not change when the user adjusts the clock.
 public static class WorldClock {
  public const int Tolerance=5,Warn=30,KeepMinutes=30,PerHost=5;
  sealed class Mark {public double Offset;public TimeSpan At;}
  static readonly object gate=new object();static readonly Stopwatch counter=Stopwatch.StartNew();static readonly DateTime zero=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
  static readonly Dictionary<string,Queue<Mark>> hosts=new Dictionary<string,Queue<Mark>>(StringComparer.OrdinalIgnoreCase);static double? written;
  internal static void Reset(){lock(gate){hosts.Clear();written=null;}}
  internal static Func<string,string> Received=d=>d; // tests only: Windows writes the Date header of a local server itself
  public static void Observe(string host,string date,double? age,TimeSpan took){
   DateTime d;if(!string.IsNullOrEmpty(date))date=Received(date);if(string.IsNullOrEmpty(date)||age>0||took<TimeSpan.Zero||took>TimeSpan.FromSeconds(4)||!DateTime.TryParseExact(date,"r",CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out d))return;
   // The header has whole seconds, and the server wrote it at some moment of the request. The middle is wrong by at most half of both.
   var now=counter.Elapsed;double offset=(d-zero).TotalSeconds+.5-(now.TotalSeconds-took.TotalSeconds/2);
   lock(gate){Queue<Mark> q;if(!hosts.TryGetValue(host,out q))hosts[host]=q=new Queue<Mark>();q.Enqueue(new Mark{Offset=offset,At=now});while(q.Count>PerHost)q.Dequeue();}
   Record();
  }
  static double Median(IEnumerable<double> v){var a=v.OrderBy(x=>x).ToArray();return a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2;}
  // Seconds the computer is behind the world (negative = ahead). Null = not known: one server alone may be the one that is wrong.
  public static double? Behind(){
   lock(gate){var now=counter.Elapsed;var each=hosts.Values.Select(q=>q.Where(m=>now-m.At<=TimeSpan.FromMinutes(KeepMinutes)).Select(m=>m.Offset).ToArray()).Where(a=>a.Length>0).Select(Median).OrderBy(x=>x).ToArray();
    if(each.Length<2)return null;double mid=Median(each);if(each.Count(x=>Math.Abs(x-mid)<=Tolerance)<Math.Max(2,each.Length/2+1))return null;
    return mid+now.TotalSeconds-(DateTime.UtcNow-zero).TotalSeconds;}
  }
  // What must be added to the clock of the computer. A small or unknown difference changes nothing.
  public static TimeSpan Shift{get{var s=Behind();return s.HasValue&&Math.Abs(s.Value)>Tolerance?TimeSpan.FromSeconds(s.Value):TimeSpan.Zero;}}
  public static DateTime Now{get{return DateTime.UtcNow+Shift;}}
  public static string Notice(){var s=Behind();return s.HasValue&&Math.Abs(s.Value)>=Warn?"Relógio do computador "+(s>0?"atrasado":"adiantado")+" "+Math.Round(Math.Abs(s.Value)).ToString("0",CultureInfo.InvariantCulture)+" s. O programa corrige as comparações com a rede. Sincronize a hora do Windows.":null;}
  static void Record(){
   var s=Behind();if(!s.HasValue)return;lock(gate){if(written.HasValue&&Math.Abs(written.Value-s.Value)<3)return;written=s;}
   DiagnosticsLog.Write("relogio","atraso_do_computador_s,corrigido",Math.Round(s.Value,1),Math.Abs(s.Value)>Tolerance);
  }
 }
}
