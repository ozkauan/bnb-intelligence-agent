using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // One hour, or the part of it that belongs to one version. Valid = watched with the needed services working. Up = program open. Empty names were not recorded.
 public sealed class WatchedHour {public DateTime Hour;public string Build="",Engine="",Config="",Cohort="";public double Up,Valid;public int Interruptions;}
 // What was really watched. The calendar between the first and the last trade says nothing about it: the computer may have been off.
 public sealed class Watched {
  public const int BlockHours=4;public const double Healthy=80;
  public double Up,Valid;public int Interruptions;public DateTime From=DateTime.MaxValue,To=DateTime.MinValue;public double[] Blocks=new double[24/BlockHours]; // seconds, and hours of the day in local time
  public double ValidHours{get{return Valid/3600;}}
  public double UpHours{get{return Up/3600;}}
  // Part of the open time with the services working, and part of the calendar that was watched.
  public double? Health{get{return Up>0?(double?)Math.Min(100,Valid/Up*100):null;}}
  public double? Coverage{get{double all=To>From?(To-From).TotalSeconds:0;return all>0?(double?)Math.Min(100,Valid/all*100):null;}}
  // Null = nothing recorded about this version, which is not the same as zero hours.
  public static Watched Of(IEnumerable<WatchedHour> hours){
   Watched w=null;foreach(var h in hours){if(w==null)w=new Watched();w.Up+=h.Up;w.Valid+=Math.Min(h.Valid,h.Up);w.Interruptions+=h.Interruptions;var at=DateTime.SpecifyKind(h.Hour,DateTimeKind.Utc);if(at<w.From)w.From=at;if(at.AddHours(1)>w.To)w.To=at.AddHours(1);w.Blocks[at.ToLocalTime().Hour/BlockHours]+=Math.Min(h.Valid,h.Up);}return w;
  }
  // How much of the watched time of the two falls in the same hours of the day, from 0 to 100.
  public static double Overlap(Watched a,Watched b){return a.Valid>0&&b.Valid>0?100*a.Blocks.Select((x,i)=>Math.Min(x/a.Valid,b.Blocks[i]/b.Valid)).Sum():0;}
  public static int TradeDays(IEnumerable<EvoItem> items){return items.Select(i=>i.Opened.ToLocalTime().Date).Distinct().Count();}
  // Part of the contracts that came in the busiest day.
  public static double BusiestDay(EvoItem[] items){if(items.Length==0)return 0;Func<IEnumerable<EvoItem>,int> n=x=>x.Select(i=>i.Contract).Distinct(StringComparer.OrdinalIgnoreCase).Count();return 100.0*items.GroupBy(i=>i.Opened.ToLocalTime().Date).Max(g=>n(g))/n(items);}
  public static string Text(Watched w){return w==null?"não registrado":Fmt.Span(TimeSpan.FromSeconds(w.Valid));}
 }
}
