using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Who asks first when several parts of the program share one provider. EXPERIMENTAL and off (EngineLab.ExitQueues): with it off none of this runs, and the engine keeps one pause
 // for everybody (LimitPause). With it on, a position may be evaluated at a moment in which the engine of today would be silent, so it is another cohort.
 // It cannot make a provider answer: when the limit is the one of the address on the internet, only another source has a price. It keeps the exits from paying for a
 // limit that was given to somebody else, keeps a place for them in every minute, and says who waits.
 public enum LaneUse {Exit,Order,Scanner,Study,Network}
 public sealed class ProviderLanes {
  public const string Version="F2";const int Uses=5,ExitWait=5,ExitLongest=30,OtherWait=30,OtherLongest=600,Longest=900,ExitTogether=3,OtherTogether=4;
  public const string Busy="as consultas anteriores ainda não voltaram",Paused="pausa depois de um limite",ExitsFirst="as saídas voltam primeiro",NoRoom="a cota restante é de quem vem antes";
  sealed class Lane {public DateTime Until;public int Hits,Flying;public bool Probe;public readonly Queue<DateTime> Sent=new Queue<DateTime>();}
  readonly Lane[] lanes=Enumerable.Range(0,Uses).Select(x=>new Lane()).ToArray();readonly object gate=new object();readonly int[] keep=new int[Uses];DateTime stated,latest;
  public readonly int PerMinute;public readonly long[] Sent=new long[Uses],Refused=new long[Uses],Limits=new long[Uses];public DateTime LastLimit{get;private set;}
  // perMinute = what the whole program may ask in any 60 seconds, or 0 when the provider has no number that applies here: then only the pauses are apart.
  public ProviderLanes(int perMinute,int orders=0,int scanner=0,int studies=0){if(perMinute<0||orders<0||scanner<0||studies<0||perMinute>0&&orders+scanner+studies>perMinute)throw new ArgumentException("limite por minuto");PerMinute=perMinute;keep[1]=orders;keep[2]=scanner;keep[3]=studies;Need(0);}
  // The places that nobody else may take, by the number of requests of one pass of the monitor: 12 passes a minute, and some more for the ones that failed.
  // Without positions there is still a place, because the first one needs its price at once.
  public void Need(int perPass){if(PerMinute==0)return;lock(gate)keep[0]=Math.Min(PerMinute-keep[1],perPass<=0?12:9+15*perPass);}
  public int Reserve(LaneUse use){lock(gate)return keep[(int)use];}
  // The clock of the computer was put back. Without this the requests and the pauses of before would hold the exits until the clock arrived there again. They keep the age that they had.
  void Clock(DateTime now){
   var back=latest-now;if(back<=TimeSpan.FromSeconds(5)){if(now>latest)latest=now;return;}latest=now;if(stated>DateTime.MinValue+back)stated-=back;
   foreach(var l in lanes){if(l.Until>DateTime.MinValue+back)l.Until-=back;var old=l.Sent.ToArray();l.Sent.Clear();foreach(var x in old)l.Sent.Enqueue(x-back);}
  }
  int Used(DateTime now){int n=0;foreach(var l in lanes){while(l.Sent.Count>0&&(now-l.Sent.Peek()).TotalSeconds>=60)l.Sent.Dequeue();n+=l.Sent.Count;}return n;}
  // One more place, when what is kept for the ones that come before is still there after it. So the sum never passes the limit, and each use always reaches its reserve.
  bool Room(int use,DateTime now){if(PerMinute==0)return true;int n=Used(now);for(int i=0;i<use;i++)n+=Math.Max(0,keep[i]-lanes[i].Sent.Count);return n<PerMinute;}
  // Null = it may ask now, and the place is taken: the answer has to come back in Done.
  public string Take(LaneUse use,DateTime now){
   lock(gate){
    Clock(now);int me=(int)use;var l=lanes[me];bool exit=me==0;
    // After a limit given to the exits, or after the first silence of their pause, one request goes ahead of all the others.
    string why=l.Flying>=(l.Probe?1:PerMinute==0?int.MaxValue:exit?ExitTogether:OtherTogether)?Busy:now<l.Until?Paused:!exit&&lanes[0].Probe?ExitsFirst:!Room(me,now)?NoRoom:null;
    if(why!=null){Refused[me]++;return why;}l.Flying++;l.Sent.Enqueue(now);Sent[me]++;return null;
   }
  }
  // The same question, without taking the place.
  public string Refusal(LaneUse use,DateTime now){lock(gate){Clock(now);int me=(int)use;return now<lanes[me].Until?Paused:me>0&&lanes[0].Probe?ExitsFirst:!Room(me,now)?NoRoom:null;}}
  // A request that another part of the program already sent to the same provider. It takes a place, and asks no permission here.
  public void Outside(LaneUse use,DateTime now){lock(gate){Clock(now);lanes[(int)use].Sent.Enqueue(now);}}
  // limited = HTTP 429. retry = the seconds of Retry-After, when the provider said it: who received it always obeys, the exits included.
  // A limit given to one use silences it and the ones after it, never who comes before. The exits then find out by themselves, with one request: when the provider
  // refuses them too, they wait until the last moment that it stated, even if it only said it to another use.
  public void Done(LaneUse use,DateTime now,bool limited,double? retry=null){
   lock(gate){
    Clock(now);int me=(int)use;if(lanes[me].Flying>0)lanes[me].Flying--;if(!limited){if(now>=lanes[me].Until)lanes[me].Hits=0;if(me==0)lanes[0].Probe=false;return;}
    LastLimit=now;Limits[me]++;if(retry>0){var said=now.AddSeconds(Math.Min(retry.Value,Longest));if(said>stated)stated=said;}if(me==0)lanes[0].Probe=true;
    for(int i=me;i<Uses;i++){var l=lanes[i];bool exit=i==0;if(now>=l.Until)l.Hits=Math.Min(10,l.Hits+1);var until=now.AddSeconds(Math.Min(exit?ExitLongest:OtherLongest,(exit?ExitWait:OtherWait)*Math.Pow(2,Math.Max(0,l.Hits-1))));if(stated>now&&stated>until||retry>0)until=stated;if(until>l.Until)l.Until=until;}
   }
  }
  public DateTime Until(LaneUse use){lock(gate)return lanes[(int)use].Until;}
  public bool Quiet(DateTime now){lock(gate)return lanes.Any(l=>now<l.Until);}
  public int InMinute(LaneUse use,DateTime now){lock(gate){Used(now);return lanes[(int)use].Sent.Count;}}
 }
}
