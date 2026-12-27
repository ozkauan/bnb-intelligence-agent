using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public sealed class LegacyGap {public double Cash;public DateTime Time;public int Incomplete,Later;public string Accepted;}
 public class Book {
  public long Revision; // grows with every save; tells which copy is the newest
  public LegacyGap Legacy; // cash not explained by incomplete trades from before build 501, with who accepted it and when
  public double HighWater;public double Cash=100; public List<Position> Positions=new List<Position>(); public List<Trade> History=new List<Trade>(); public List<Observation> Observations=new List<Observation>(); public List<EquityPoint> Equity=new List<EquityPoint>(); }
  public sealed class SecondaryQuote {public double? Price,Liquidity;public DateTime Seen;public string Issue;}
 public static class WatchRules {
  public static string Check(PendingPaper w,Token t,DateTime now){
   if(now-w.Time>TimeSpan.FromSeconds(90))return "Observacao expirada";
   if(t==null||!ObservationResearch.SamePair(w.Pair,w.Dex,t)||!ObservationResearch.MarketQuote(t)||t.Seen<=w.QuoteSeen||t.Seen<=w.Time||now-t.Seen>TimeSpan.FromSeconds(20)||now-w.Time<TimeSpan.FromSeconds(8))return null;
   if(SamePhoto(w,t))return null;
   return "Confirmada";
  }
  // Price and activity of the plan, unchanged. Used by the confirmation and by the fill, live and in the replay.
  public static bool SamePhoto(PendingPaper w,Token t){return SamePhoto(w,t.Price,t.Volume,t.Buys,t.Sells);}
  public static bool SamePhoto(PendingPaper w,double? price,double? volume,double? buys,double? sells){return price==w.Price&&volume==w.Volume&&buys==w.Buys&&sells==w.Sells;}
  public static string Cross(Token primary,SecondaryQuote second){if(second==null||!ObservationResearch.Positive(second.Price)||!ObservationResearch.Positive(second.Liquidity))return "ND: "+(second==null?"fonte ausente":second.Issue??"preco/liquidez ausente");if(Math.Abs((second.Seen-primary.Seen).TotalSeconds)>90)return "ND: janela secundaria expirada";if(!ObservationResearch.Positive(primary.Price)||!ObservationResearch.Positive(primary.Liquidity))return "ND: primario incompleto";if(Math.Abs(second.Price.Value/primary.Price.Value-1)>.15)return "Divergencia entre fontes";double q=second.Liquidity.Value/primary.Liquidity.Value;if(q<.5||q>2)return "Divergencia de liquidez";return "Preco corroborado (bruto)";}
 }
 public sealed class ApiPause {
  public int Failures;public DateTime Until;bool probing;
  public bool Ready(DateTime now){lock(this)return now>=Until&&!probing;}
  public bool Reserve(DateTime now){lock(this){if(!Ready(now))return false;if(Failures>=2)probing=true;return true;}}
  public void Finish(DateTime now,bool ok){lock(this){probing=false;if(ok){Failures=0;Until=DateTime.MinValue;return;}Failures++;if(Failures>=2)Until=now.AddSeconds(Math.Min(300,30*Math.Pow(2,Math.Min(4,Failures-2))));}}
 }
 // Pause after HTTP 429. Honors Retry-After; without it the wait doubles from 10s to 2min.
 public sealed class LimitPause {
  public DateTime Until;public int Hits;
  public bool Ready(DateTime now){lock(this)return now>=Until;}
  public void Hit(DateTime now,double retry){lock(this){if(now>=Until)Hits++;var until=now.AddSeconds(retry>0?Math.Min(retry,900):Math.Min(120,10*Math.Pow(2,Math.Min(4,Hits-1))));if(until>Until)Until=until;}}
  public void Ok(){lock(this){if(DateTime.UtcNow>=Until)Hits=0;}}
 }
 public static class StudyRules {
  public static bool Up(Token t){return t.FreshChart&&(t.Structure=="Alta HH/HL"||t.Structure=="Rompimento alta");}
  public static string Variant(Token t){
   if(!Up(t)||!t.VolumeRatio.HasValue||!(t.VolumeRatio>0)||!(t.Change>0)||!(t.Buys>t.Sells))return "";
   if(t.VolumeRatio>=.75&&t.VolumeRatio<1&&t.Buys>=1.5*t.Sells)return "Alta e fluxo comprador";
   if(t.VolumeGrowth>0&&t.VolumeRatio<1&&t.Buys>t.Sells)return "Alta e volume 5m crescente";
   return "";
  }
  public static string Explanation(Token t){
   string volume=t.VolumeRatio.HasValue?t.VolumeRatio.Value.ToString("0.000",CultureInfo.InvariantCulture):"ND";
   return "Momentum "+(!Up(t)?"sem alta confirmada":t.VolumeRatio>=1?"OK":"volume 6m/6m "+volume+" (mín. 1)")+" | pool "+(!t.Age.HasValue?"ND":t.Age<=60?"até 60 min":"acima de 60 min")+" | migração "+(t.FreshMigration&&t.Migrated==true?"confirmada":"ND ou ausente")+" | narrativa "+(t.ManualSource!=null?"manual":!(t.NarrativeScore>=65)?"nota ND ou <65":!(t.VolumeGrowth>0)?"sem crescimento":"OK");
  }
  public static bool Current(ShadowStudy a){return (a.Config??"").StartsWith(ObservationResearch.CurrentEngine+"|",StringComparison.Ordinal);}
  public static string Version(ShadowStudy a){return (a.Config??"Legado").Split('|')[0];}
  public static int Duration(int value){return value>=1&&value<=1440?value:120;}
 }
 public sealed class GeckoRate {
  readonly Queue<DateTime> requests=new Queue<DateTime>();public DateTime BlockedUntil,LastLimit;public int Limit=6;
  public bool Permit(DateTime now,bool priority){
   while(requests.Count>0&&now-requests.Peek()>=TimeSpan.FromMinutes(1))requests.Dequeue();
   if(now<BlockedUntil)return false;
   if(Limit<6&&now-LastLimit>=TimeSpan.FromMinutes(5))Limit=6;
   if(requests.Count>=(priority?Limit:Math.Max(1,Limit-2)))return false;
   requests.Enqueue(now);return true;
  }
  public void Throttle(DateTime now,double retrySeconds){LastLimit=now;Limit=Math.Max(3,Limit-1);BlockedUntil=now.AddSeconds(Math.Max(60,Math.Min(retrySeconds,86400)));}
 }
}
