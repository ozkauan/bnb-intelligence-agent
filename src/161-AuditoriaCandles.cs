using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Candles that cannot be what they say. The original list is never changed: the audit makes a second one, only to show what the chart would say without them.
 // The engine keeps using the original. Leaving candles out may change an entry, so it needs its own authorisation and a new cohort.
 // Shape = the high is under the body, or the low above it. Decimals = the wrong power of ten. Jump = another level, with no trade that leads to it or back from it.
 // Wick = one end far from the body. Level = the scale changed once and stayed. Clock = the minute is not a minute. Scale = the last close is far from the quote.
 public enum CandleFlaw {Shape,Decimals,Jump,Wick,Level,Clock,Scale}
 public sealed class CandleNote {public long Time;public CandleFlaw Flaw;public double Factor;public bool Out;} // Factor = how many times the value expected there. Out = not in the clean list
 public sealed class CandleReport {
  public Candle[] Original,Clean;public readonly List<CandleNote> Notes=new List<CandleNote>();public int Span;public string Before,After;public double? VolumeBefore,VolumeAfter,HighBefore,HighAfter; // Span = minutes that the last 12 candles cover
  public bool Changes{get{return Before!=After||Apart(VolumeBefore,VolumeAfter)||Apart(HighBefore,HighAfter);}}
  static bool Apart(double? a,double? b){return a.HasValue!=b.HasValue||a>0&&b>0&&Math.Abs(Math.Log(b.Value/a.Value))>.1;}
 }
 public static class CandleAudit {
  // Far = a minute has to be three times away on both sides. Longest = in a row, and a longer one is a level. A real pump also moves that much, but it trades on the way: the next candle opens where it closed.
  public const string Version="V1";public const int Longest=3;public const double Far=3,TenRun=.1,TenField=.03,QuoteApart=1.5;
  static double Ln(double a,double b){return Math.Log(a/b);}
  static bool Ten(double factor,double tolerance){double x=Math.Log10(factor),k=Math.Round(x);return k!=0&&Math.Abs(x-k)<=tolerance;}
  static bool Leap(double a,double b){return Math.Abs(Ln(a,b))>=Math.Log(Far);}
  public static CandleReport Check(IEnumerable<Candle> list,double? quote){
   var r=new CandleReport{Original=(list??new Candle[0]).OrderBy(x=>x.Time).ToArray()};var a=r.Original.GroupBy(x=>x.Time).Select(g=>g.First()).ToArray();var bad=new bool[a.Length];
   Action<int,CandleFlaw,double,bool> note=(i,f,x,o)=>{r.Notes.Add(new CandleNote{Time=a[i].Time,Flaw=f,Factor=Math.Round(x,6),Out=o});if(o)bad[i]=true;};
   foreach(var g in r.Original.GroupBy(x=>x.Time).Where(g=>g.Skip(1).Any(x=>x.Close!=g.First().Close||x.Volume!=g.First().Volume)))r.Notes.Add(new CandleNote{Time=g.Key,Flaw=CandleFlaw.Clock,Factor=g.Count()});
   for(int i=0;i<a.Length;i++){
    var c=a[i];double top=Math.Max(c.Open,c.Close),low=Math.Min(c.Open,c.Close);if(c.Time%60!=0)note(i,CandleFlaw.Clock,c.Time%60,false);
    if(c.High<top*(1-1e-9)||c.Low>low*(1+1e-9)){note(i,CandleFlaw.Shape,c.High<top?c.High/top:c.Low/low,true);continue;}
    foreach(double x in new[]{c.High/top,c.Low/low})if(x>=Far||x<=1/Far)note(i,Ten(x,TenField)?CandleFlaw.Decimals:CandleFlaw.Wick,x,Ten(x,TenField));
   }
   // A run of up to three candles in another level, that enters and leaves by the same factor, so a real move inside the run does not hide it. The newest side may be the quote of another source.
   for(int i=1;i<a.Length;i++){
    if(bad[i]||bad[i-1]||!Leap(a[i].Open,a[i-1].Close))continue;int end=-1;for(int k=i;k<a.Length&&k<i+Longest;k++)if(k==a.Length-1?quote>0&&Leap(a[k].Close,quote.Value):Leap(a[k+1].Open,a[k].Close)){end=k;break;}
    double left=a[i-1].Close;double? right=end<0?null:end==a.Length-1?quote:a[end+1].Open;
    if(end>=0&&right>0){double into=Ln(a[i].Open,left),back=Ln(a[end].Close,right.Value);if(Math.Abs(into-back)<Math.Log(2)){double factor=Math.Exp((into+back)/2);for(int k=i;k<=end;k++)note(k,Ten(factor,TenRun)?CandleFlaw.Decimals:CandleFlaw.Jump,factor,true);i=end;continue;}}
    // The first candle has nothing before it, and it is alone.
    if(i==1&&a.Length>3){double f=a[0].Close/a[1].Open;note(0,Ten(f,TenRun)?CandleFlaw.Decimals:CandleFlaw.Jump,f,true);continue;}
    // It stayed. Only the quote can say which side is right, and then what came before is in another scale.
    double step=a[i].Open/a[i-1].Close;bool known=quote>0&&Math.Abs(Ln(a[a.Length-1].Close,quote.Value))<Math.Log(QuoteApart)&&Ten(step,TenRun);note(i,CandleFlaw.Level,step,false);if(known)for(int k=0;k<i;k++)bad[k]=true;
   }
   if(a.Length>0&&quote>0&&Math.Abs(Ln(a[a.Length-1].Close,quote.Value))>Math.Log(QuoteApart))r.Notes.Add(new CandleNote{Time=a[a.Length-1].Time,Flaw=CandleFlaw.Scale,Factor=Math.Round(a[a.Length-1].Close/quote.Value,6)});
   r.Clean=a.Where((x,i)=>!bad[i]).ToArray();if(a.Length>=12)r.Span=(int)((a[a.Length-1].Time-a[a.Length-12].Time)/60)+1;
   Token was=new Token(),now=new Token();ChartResearch.Analyze(was,r.Original.ToList());ChartResearch.Analyze(now,r.Clean.ToList());r.Before=was.Structure;r.After=now.Structure;r.VolumeBefore=was.VolumeRatio;r.VolumeAfter=now.VolumeRatio;r.HighBefore=was.Resistance;r.HighAfter=now.Resistance;return r;
  }
  public static string Name(CandleFlaw f){switch(f){case CandleFlaw.Shape:return "formato impossível";case CandleFlaw.Decimals:return "casas decimais";case CandleFlaw.Jump:return "salto isolado";case CandleFlaw.Wick:return "pavio extremo";case CandleFlaw.Level:return "mudança de escala";case CandleFlaw.Clock:return "horário";default:return "distante da cotação";}}
 }
}
