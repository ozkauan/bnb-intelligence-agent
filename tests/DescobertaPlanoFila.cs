using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  // The queue alone, without the scanner: an invented market where the source lists each pool after its own delay, and one in eight never. From the listing to the first quote, and what it costs.
  internal sealed class QueueRun {public int Pools,Listed,Quoted;public double PerMinute,Places;public double? Mid,P95;}
  internal static QueueRun RunQueue(int seed,double perHour,double hours,bool passes){
   var r=new Random(seed);var b=Book0();var born=new List<double>();var ready=new List<double>();double at=0;while(true){at+=-Math.Log(1-r.NextDouble())*3600/perHour;if(at>=hours*3600)break;born.Add(at);ready.Add(r.Next(8)==0?1e9:at+-Math.Log(1-r.NextDouble())*240);}
   var got=new Dictionary<int,double>();int read=0,asked=0,places=0;
   for(int s=0;s<hours*3600+3600;s++){var now=D0.AddSeconds(s);
    if(s%60==7)while(read<born.Count&&born[read]<=s-3){b.OnChain(DNew(read+1),D0.AddSeconds(born[read]),now);read++;}
    if(s%20==11){var ask=b.Pick(now);if(ask.Count>0){asked++;places+=ask.Count;b.Asking(ask,now);var rows=ask.Select(a=>int.Parse(a.Case.CA.Substring(3),NumberStyles.HexNumber)).Where(k=>ready[k-1]<=s).ToArray();foreach(int k in rows)if(!got.ContainsKey(k))got[k]=s-Math.Max(ready[k-1],born[k-1]);b.Answered(ask,nobody,DRows(rows.Select(k=>DToken(k,1,now)).ToArray()),x=>passes,now);}}
    if(s%10==0)b.Step(now);}
   var late=got.Values.ToArray();return new QueueRun{Pools=born.Count,Listed=ready.Count(x=>x<1e8),Quoted=got.Count,PerMinute=asked/(hours*60+60),Places=places/(double)Math.Max(1,asked),Mid=DiscoverySummary.At(late,.5),P95=DiscoverySummary.At(late,.95)};
  }
 }
}
