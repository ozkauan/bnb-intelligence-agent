using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Who asks first when several parts of the program share one provider. EXPERIMENTAL: only the tests and the simulation use it. The engine keeps one pause for
 // everybody (LimitPause), and changing that changes when a position is evaluated, which is a new cohort.
 // It cannot make a provider answer: when the limit is the one of the address on the internet, only another source has a price. It prevents the limit, and says who waits.
 public enum LaneUse {Exit,Order,Scanner,Study,Network}
 public sealed class ProviderLanes {
  public const string Version="F1";const int Uses=5,ExitWait=5,ExitLongest=30,OtherWait=30,OtherLongest=600;
  // How much of the minute each use may take in the total. The exits may take all of it, and nobody else reaches the part of who comes before.
  static readonly double[] Share={1,.8,.6,.4,.3};
  sealed class Lane {public DateTime Until;public int Hits;public bool Busy,Probe;}
  readonly Lane[] lanes=Enumerable.Range(0,Uses).Select(x=>new Lane()).ToArray();readonly Queue<DateTime> sent=new Queue<DateTime>();readonly object gate=new object();
  public readonly int PerMinute;public readonly long[] Sent=new long[Uses],Refused=new long[Uses];
  public ProviderLanes(int perMinute){if(perMinute<1)throw new ArgumentException("limite por minuto");PerMinute=perMinute;}
  public int Room(LaneUse use){return Math.Max(1,(int)Math.Floor(PerMinute*Share[(int)use]));}
  // Null = it may ask now, and the place is taken: the answer has to come back in Done. One request at a time for each use, so a slow answer holds nobody else.
  public string Take(LaneUse use,DateTime now){
   lock(gate){
    var l=lanes[(int)use];while(sent.Count>0&&(now-sent.Peek()).TotalSeconds>=60)sent.Dequeue();
    string why=l.Busy?"a consulta anterior ainda não voltou":now<l.Until?"pausa depois de um limite":use!=LaneUse.Exit&&lanes[0].Probe?"as saídas voltam primeiro":sent.Count>=Room(use)?"a cota restante é de quem vem antes":null;
    if(why!=null){Refused[(int)use]++;return why;}l.Busy=true;sent.Enqueue(now);Sent[(int)use]++;return null;
   }
  }
  // limited = HTTP 429. retry = the seconds of Retry-After, when the provider said it: it is always obeyed by who received it, the exits included.
  // A limit given to a lower use silences the lower ones, never who comes before. The exits stop only for their own, for less time when nobody said how much.
  public void Done(LaneUse use,DateTime now,bool limited,double? retry=null){
   lock(gate){
    int me=(int)use;lanes[me].Busy=false;if(!limited){lanes[me].Hits=0;if(use==LaneUse.Exit)lanes[0].Probe=false;return;}
    if(use==LaneUse.Exit)lanes[0].Probe=true;for(int i=me;i<Uses;i++){var l=lanes[i];l.Hits=Math.Min(10,l.Hits+1);bool exit=i==0;double wait=retry>0?Math.Min(retry.Value,3600):Math.Min(exit?ExitLongest:OtherLongest,(exit?ExitWait:OtherWait)*Math.Pow(2,l.Hits-1));var until=now.AddSeconds(wait);if(until>l.Until)l.Until=until;}
   }
  }
  public DateTime Until(LaneUse use){lock(gate)return lanes[(int)use].Until;}
 }
}
