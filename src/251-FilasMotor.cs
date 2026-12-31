using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace BNBIntelligence {
 // Where the engine passes when the option of separate queues is on. Each provider has its own lanes. The pause of the reference keeps running beside them, only to
 // say where the two differ, and to be there when the option is turned off.
 public static partial class PublicApi {
  // DEX Screener documents 60 requests a minute for some addresses and states no number for the ones that give prices (docs.dexscreener.com/api/reference, December 2026).
  // The lowest one counts for all of them, like in the studies. The other providers have no number that was confirmed here: only their pauses are apart.
  public const int DexPerMinute=60,DexOrders=4,DexScanner=20,DexStudies=4,MonitorTimeout=4000;
  static readonly Dictionary<string,ProviderLanes> laneBook=new Dictionary<string,ProviderLanes>(StringComparer.Ordinal);[ThreadStatic] static int laneNow; // the use plus one. Zero = nobody said it, and it counts as a study
  static void ForgetLanes(){lock(laneBook)laneBook.Clear();}
  // Null = the option is off.
  internal static ProviderLanes LanesOf(string key){
   if(!EngineLab.On(EngineLab.ExitQueues))return null;
   lock(laneBook){ProviderLanes l;if(!laneBook.TryGetValue(key,out l))laneBook[key]=l=key==Dex?new ProviderLanes(DexPerMinute,DexOrders,DexScanner,DexStudies):new ProviderLanes(0);return l;}
  }
  // Everything that the action asks in this thread belongs to one use. With the option off it only runs the action.
  internal static T As<T>(LaneUse use,Func<T> action){int before=laneNow;laneNow=(int)use+1;try{return action();}finally{laneNow=before;}}
  static LaneUse UseNow{get{return laneNow==0?LaneUse.Study:(LaneUse)(laneNow-1);}}
  // The monitor cannot wait 12 seconds for one answer, because its next pass waits too. In real use 99% of the answers came in less than 0.4 s.
  static bool Hurry(Uri uri){return laneNow>0&&UseNow<=LaneUse.Order&&uri.Host==Dex&&EngineLab.On(EngineLab.ExitQueues);}
  static T InLane<T>(ProviderLanes lanes,LimitPause reference,Uri uri,string endpoint,Func<T> call){
   var use=UseNow;var now=DateTime.UtcNow;bool silent=!reference.Ready(now);string why=lanes.Take(use,now),who=uri.Host+", "+LaneName(use);
   if(why!=null){if(!silent)EngineLab.Differ(EngineLab.ExitQueues,"consulta: "+who,"","perguntaria","não perguntou: "+why);DiagnosticsLog.Api(uri.Host,endpoint,"","Fila / sem HTTP",0,0,false);throw new Exception(uri.Host+": "+why);}
   if(silent)EngineLab.Differ(EngineLab.ExitQueues,"consulta: "+who,"","em silêncio, pela pausa única",AskedInPause);bool hit=false;double? retry=null;
   try{var value=call();reference.Ok();return value;}
   catch(WebException ex){
    var wait=RetryAfter(ex);if(wait.HasValue){hit=true;retry=wait;reference.Hit(DateTime.UtcNow,wait.Value);}
    else if(ex.Status==WebExceptionStatus.Timeout&&Hurry(uri))EngineLab.Differ(EngineLab.ExitQueues,"consulta: "+who,"","esperaria até 12 s","desistiu em 4 s, e pergunta de novo na passada seguinte");throw;
   }finally{lanes.Done(use,DateTime.UtcNow,hit,retry);if(silent&&use<=LaneUse.Order&&!hit)System.Threading.Interlocked.Increment(ref earlyAsks);}
  }
  internal const string AskedInPause="perguntou: o limite não foi dado a ela, ou a espera dela é menor";static long earlyAsks;
  // How many times the monitor asked while the reference would be silent.
  internal static long EarlyAsks{get{return System.Threading.Interlocked.Read(ref earlyAsks);}}
  // The requests of the studies to the same provider, which have their own budget and do not pass here.
  internal static void LaneOutside(string host,LaneUse use){var l=host==Dex?LanesOf(Dex):null;if(l!=null)l.Outside(use,DateTime.UtcNow);}
  internal static string LaneRefusal(string host,LaneUse use){var l=host==Dex?LanesOf(Dex):null;return l==null?null:l.Refusal(use,DateTime.UtcNow);}
  internal static void LaneNeed(int perPass){var l=LanesOf(Dex);if(l!=null)l.Need(perPass);}
  // The exits may not ask now. With the option off it is the pause of everybody.
  internal static bool ExitsPaused(DateTime now){var l=LanesOf(Dex);return l==null?DexPaused(now):now<l.Until(LaneUse.Exit);}
  internal static string LaneName(LaneUse use){switch(use){case LaneUse.Exit:return "saídas";case LaneUse.Order:return "ordens";case LaneUse.Scanner:return "scanner";case LaneUse.Study:return "estudos";default:return "outras redes";}}
 }

 public partial class MainForm {
  // The wallets before and after one pass of the monitor that only the lanes allowed: each operation made in it is a difference, and is written with its reason.
  Dictionary<string,int> LaneBefore(){return EngineLab.On(EngineLab.ExitQueues)?books.ToDictionary(b=>b.Key,b=>b.Value.History.Count):null;}
  void LaneAfter(Dictionary<string,int> before,long asked){
   if(before==null||PublicApi.EarlyAsks==asked)return;foreach(var b in books){int n;if(!before.TryGetValue(b.Key,out n))continue;foreach(var t in b.Value.History.Skip(n))EngineLab.Differ(EngineLab.ExitQueues,t.Side+" em "+b.Key,t.Address,"não teria esta cotação agora",t.Thesis);}
  }
 }
}
