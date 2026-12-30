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
 // Why a node refused. The code alone does not tell it: BSC nodes use -32602 for a block that is still coming, for a period they do not keep, for an answer that is
 // too large and for a wrong parameter. Behind = the block is not there yet. Archive = older than what the node keeps. TooMany = the answer is too large.
 // Range = more blocks than one question may cover. Invalid = the question itself is wrong or not offered. Unclear = the node gave no reason.
 public enum RpcCause {Behind,Archive,TooMany,Range,Limit,Invalid,Reverted,Unclear,Other}
 public static class RpcCauses {
  static bool Says(string text,string what){return Regex.IsMatch(text,what,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
  public static RpcCause Of(int? code,string text){
   text=text??"";if(Says(text,@"beyond (the )?(current )?(head|latest)|header not found|unknown block|block not found|not yet available|after last accepted block"))return RpcCause.Behind;
   if(code==4444||Says(text,"archive|missing trie node|pruned|histor(y|ical) .*(unavailable|not available)|state .*not available|older than|older blocks"))return RpcCause.Archive;
   if(Says(text,@"max(imum)? results|more than \d+ (results|logs|events)|too many (results|logs)|response (size|is too|too)|too large|too big"))return RpcCause.TooMany;
   if(Says(text,@"block range (is )?(too|limit|exceed|greater|larger|over)|(max(imum)?|exceeds?) (allowed )?(block )?range|range (is )?(too|limited|over)|limited to (a )?[\d,]+ blocks?|up to (a )?[\d,]+ blocks?"))return RpcCause.Range;
   if(code==-32005||code==-32016||code==-32029||code==429||Says(text,"rate.?limit|too many requests|limit exceeded|quota|capacity|throttl"))return RpcCause.Limit;
   if(code==3||Says(text,"revert|out of gas|invalid opcode"))return RpcCause.Reverted;
   if(code==-32601||code==-32600||code==-32700||Says(text,"specify an address|request blocked|method .*(not |un)(found|supported|available|allowed)|invalid argument|unmarshal|missing value|hex string|odd length|invalid block range|unauthorized|forbidden"))return RpcCause.Invalid;
   if(code==-32001||Says(text,"not (yet )?available"))return RpcCause.Behind;return code==-32602||code==null&&text==""?RpcCause.Unclear:RpcCause.Other;
  }
  // Words that some nodes also use for a block that is only late, or that a balancer gives when it reached another server. The agent goes on asking again, as before.
  public static bool MayPass(string text){text=text??"";return Says(text,"missing trie node|state .*not available|invalid block range|request blocked")&&!Says(text,"archive|histor|pruned");}
  // The same question will be refused again, however many times it is asked.
  public static bool Permanent(RpcCause c){return c==RpcCause.Archive||c==RpcCause.TooMany||c==RpcCause.Range||c==RpcCause.Invalid;}
  public static string Name(RpcCause c){switch(c){case RpcCause.Behind:return "bloco ainda indisponivel";case RpcCause.Archive:return "periodo fora do que o no guarda";case RpcCause.TooMany:return "resposta grande demais";case RpcCause.Range:return "intervalo de blocos grande demais";case RpcCause.Limit:return "limite de consultas";case RpcCause.Invalid:return "consulta invalida ou nao oferecida";case RpcCause.Reverted:return "o contrato recusou a chamada";case RpcCause.Unclear:return "recusa sem explicacao";default:return "outra recusa";}}
 }
 // What the node said when it refused a request. The text of the provider is kept without addresses, because the code alone does not tell the cause.
 public sealed class RpcException:Exception {
  public readonly int? Code;public readonly string Text;
  public RpcException(int? code,string text):base("RPC recusou a consulta"+(code.HasValue?" ("+code.Value.ToString(CultureInfo.InvariantCulture)+")":"")+(string.IsNullOrEmpty(text)?"":": "+text)){Code=code;Text=text;}
  public RpcCause Cause{get{return RpcCauses.Of(Code,Text);}}
  // Asking the same thing again can solve it: the node does not have the block yet. -32602 is what the public address of BSC answers in that case for a range of blocks.
  // A refusal that would come again is not repeated. The one that the node did not explain still is, as before.
  public bool Behind{get{return (Code==-32602||Text!=null&&Regex.IsMatch(Text,"header not found|unknown block|block not found|beyond (current )?head|not (yet )?available",RegexOptions.IgnoreCase)||PublicApi.StrictBlocks&&Cause==RpcCause.Behind)&&(!RpcCauses.Permanent(Cause)||RpcCauses.MayPass(Text));}}
  public static RpcException Of(int? code,string text){text=Regex.Replace(text??"","0x[0-9a-fA-F]{16,}","{id}");text=Regex.Replace(text,@"\s+"," ").Trim();return new RpcException(code,text.Length>160?text.Substring(0,160):text);}
 }
 public static partial class PublicApi {
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  // .NET allows two requests at a time to each server. Two slow studies could hold the quote of an open position until they ended. It does not add requests.
  public const int Connections=8;
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer {MaxJsonLength=16000000,RecursionLimit=50};}
  public static bool IsAddress(string s){return s!=null&&Regex.IsMatch(s,@"^0x[0-9a-fA-F]{40}$");}
  static Dictionary<string,object> D(object x){return x as Dictionary<string,object>??new Dictionary<string,object>();}
  static object V(object o,string k){object x;return D(o).TryGetValue(k,out x)?x:null;}
  static string S(object o,string k){return Convert.ToString(V(o,k),Inv);}
  static double? N(object o,string k){double x;return double.TryParse(S(o,k),NumberStyles.Float,Inv,out x)&&!double.IsInfinity(x)&&!double.IsNaN(x)?(double?)x:null;}
  static int? BinaryFlag(object o,string k){var v=S(o,k);return v=="0"?(int?)0:v=="1"?(int?)1:null;}
  static int? I(object o,string k){double? x=N(o,k);return x.HasValue&&x.Value>=int.MinValue&&x.Value<=int.MaxValue?(int?)x.Value:null;}
  static List<object> A(object o){var a=o as System.Collections.IEnumerable;return a==null||o is string||o is Dictionary<string,object>?new List<object>():a.Cast<object>().ToList();}
  // Set only by tests/, which send every request to a local server that fails on purpose. Always null in the published program.
  internal static Func<Uri,Uri> Route;
  class TimedClient:WebClient{protected override WebRequest GetWebRequest(Uri uri){var r=base.GetWebRequest(Route==null?uri:Route(uri));r.Timeout=uri.Host=="api.honeypot.is"?6500:12000;var h=r as HttpWebRequest;if(h!=null){h.ReadWriteTimeout=r.Timeout;h.AllowAutoRedirect=false;if(Hurry(uri)){h.Timeout=h.ReadWriteTimeout=MonitorTimeout;h.ConnectionGroupName="saidas";}}return r;}}
  static double? RetryAfter(WebException ex){
   var response=ex.Response as HttpWebResponse;if(response==null||(int)response.StatusCode!=429)return null;
   double wait;var raw=response.Headers["Retry-After"];if(double.TryParse(raw,NumberStyles.Float,Inv,out wait))return double.IsNaN(wait)||double.IsInfinity(wait)?0:wait;
   DateTime retry;return DateTime.TryParse(raw,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out retry)?(retry-WorldClock.Now).TotalSeconds:0;
  }
  // GeckoTerminal and Honeypot.is have their own budgets. Everyone else shares one pause per provider quota.
  static readonly Dictionary<string,LimitPause> Limits=new Dictionary<string,LimitPause>();
  static string LimitKey(Uri u){return u.Host+(u.AbsolutePath.StartsWith("/token-profiles",StringComparison.Ordinal)||u.AbsolutePath.StartsWith("/token-boosts",StringComparison.Ordinal)?"|listas":"");}
  static LimitPause Limit(string url){
   var u=new Uri(url);if(u.Host=="api.geckoterminal.com"||u.Host=="api.honeypot.is")return null;
   string key=LimitKey(u);
   lock(Limits){LimitPause x;if(!Limits.TryGetValue(key,out x))Limits[key]=x=new LimitPause();return x;}
  }
  internal static void ResetLimits(){lock(Limits)Limits.Clear();ForgetLanes();holderPause.Finish(DateTime.UtcNow,true);auditPause.Finish(DateTime.UtcNow,true);}
  static T Limited<T>(string url,string endpoint,Func<T> call){
   var pause=Limit(url);if(pause==null)return call();
   var at=new Uri(url);var lanes=LanesOf(LimitKey(at));if(lanes!=null)return InLane(lanes,pause,at,endpoint,call);
   if(!pause.Ready(DateTime.UtcNow)){DiagnosticsLog.Api(new Uri(url).Host,endpoint,"","Pausa 429 / sem HTTP",0,0,false);throw new Exception(new Uri(url).Host+": pausa apos limite de consultas");}
   try{var value=call();pause.Ok();return value;}catch(WebException ex){var wait=RetryAfter(ex);if(wait.HasValue)pause.Hit(DateTime.UtcNow,wait.Value);throw;}
  }
  static readonly ApiPause holderPause=new ApiPause(),auditPause=new ApiPause();
  public static bool HoneyReady(bool holders){return (holders?holderPause:auditPause).Ready(DateTime.UtcNow);}
  static object HoneyGet(string url){
   var pause=url.Contains("/TopHolders")?holderPause:auditPause;
   if(!pause.Reserve(DateTime.UtcNow)){DiagnosticsLog.Api("api.honeypot.is",DiagnosticsLog.Endpoint(url),DiagnosticsLog.Ids(url),"Pausa local / sem HTTP",0,0,false);throw new Exception("Honeypot.is em pausa local");}
   bool ok=false;try{var value=Download(url);ok=true;return value;}catch(WebException e){var r=e.Response as HttpWebResponse;ok=r!=null&&(r.StatusCode==HttpStatusCode.NotFound||r.StatusCode==HttpStatusCode.BadRequest);throw;}finally{pause.Finish(DateTime.UtcNow,ok);}
  }
  static readonly object GeckoBudgetLock=new object();static GeckoRate GeckoBudget=new GeckoRate();
  sealed class GeckoCacheValue{public object Value;public DateTime Seen;}
  static readonly Dictionary<string,GeckoCacheValue> GeckoCache=new Dictionary<string,GeckoCacheValue>(StringComparer.Ordinal);
  internal static void ResetGecko(){lock(GeckoBudgetLock){GeckoBudget=new GeckoRate();GeckoCache.Clear();}} // tests only
  static int GeckoHits,GeckoBlocked;
  public static string GeckoState(){if(!System.Threading.Monitor.TryEnter(GeckoBudgetLock))return "Gecko: consultando";try{return "Gecko: "+GeckoBudget.Limit+"/min | cache "+GeckoHits+" | locais "+GeckoBlocked+(DateTime.UtcNow<GeckoBudget.BlockedUntil?" | pausa até "+GeckoBudget.BlockedUntil.ToLocalTime().ToString("HH:mm:ss"):"");}finally{System.Threading.Monitor.Exit(GeckoBudgetLock);}}
  static object Get(string url){DateTime stamp;return GetStamped(url,out stamp,false);}
  static object GetStamped(string url,out DateTime stamp,bool priority){
   stamp=DateTime.MinValue;var uri=new Uri(url);if(uri.Host!="api.geckoterminal.com"){var value=uri.Host=="api.honeypot.is"?HoneyGet(url):Download(url);stamp=DateTime.UtcNow;return value;}
   // Serialize only this public provider, reserve a portion of the budget for entry price confirmation.
   lock(GeckoBudgetLock){
    var now=DateTime.UtcNow;string endpoint=DiagnosticsLog.Endpoint(url),ids=DiagnosticsLog.Ids(url);int ttl=url.Contains("ohlcv/")?60:url.EndsWith("new_pools")||url.EndsWith("trending_pools")?120:35;
    GeckoCacheValue cached;if(GeckoCache.TryGetValue(url,out cached)&&now-cached.Seen<=TimeSpan.FromSeconds(ttl)){
     stamp=cached.Seen;GeckoHits++;DiagnosticsLog.Api(uri.Host,endpoint,ids,"Cache recente (sem HTTP)",0,0,false);return cached.Value;
    }
    if(!GeckoBudget.Permit(now,priority)){GeckoBlocked++;DiagnosticsLog.Api(uri.Host,endpoint,ids,now<GeckoBudget.BlockedUntil?"Pausa 429 / sem HTTP":"Orcamento reservado / sem HTTP",0,0,false);throw new Exception("GeckoTerminal: limite local / pausa adaptativa");}
    try{var value=Download(url);stamp=DateTime.UtcNow;
     var fetched=stamp;foreach(var key in GeckoCache.Where(x=>fetched-x.Value.Seen>TimeSpan.FromMinutes(3)).Select(x=>x.Key).ToArray())GeckoCache.Remove(key);
     if(value!=null&&GeckoCache.Count<256)GeckoCache[url]=new GeckoCacheValue{Value=value,Seen=stamp};return value;
    }catch(WebException ex){var wait=RetryAfter(ex);if(wait.HasValue)GeckoBudget.Throttle(DateTime.UtcNow,wait.Value);throw;}
   }
  }
  // A 200 only proves that the server answered. This looks inside for what the caller will need. It never changes the answer, only its record.
  internal static string Lack(Uri uri,object j){
   string path=uri.AbsolutePath;
   if(uri.Host=="api.gopluslabs.io"){var code=N(j,"code");if(code.HasValue&&code!=1)return "codigo "+code.Value.ToString("0",Inv);var row=D(V(j,"result")).Values.FirstOrDefault();return D(row).Count==0?"sem analise do contrato":!D(row).ContainsKey("is_honeypot")&&!D(row).ContainsKey("is_mintable")&&!D(row).ContainsKey("cannot_sell_all")?"sem campos de seguranca":null;}
   if(uri.Host=="api.honeypot.is")return path.Contains("TopHolders")?A(V(j,"holders")).Count<10?"menos de 10 holders":null:!(V(j,"simulationSuccess") is bool)?"sem simulacao":!(bool)V(j,"simulationSuccess")?"simulacao nao concluida":null;
   if(uri.Host=="api.geckoterminal.com")return V(j,"data")==null?"sem dados":path.Contains("/ohlcv")&&A(V(V(V(j,"data"),"attributes"),"ohlcv_list")).Count==0?"sem candles":V(j,"data") is System.Collections.IList&&A(V(j,"data")).Count==0?"vazio":null;
   if(uri.Host=="api.dexscreener.com"&&path.StartsWith("/latest/",StringComparison.Ordinal))return A(V(j,"pairs")).Count==0?"vazio":null;return null;
  }
  static object Download(string url){return Limited(url,DiagnosticsLog.Endpoint(url),()=>DownloadNow(url));}
  // The address and the cache age of the last answer read by this thread. The rows are built right after the download, in the same thread.
  [ThreadStatic] static string answerRoute;[ThreadStatic] static double? answerAge;[ThreadStatic] static DateTime answerAsked;
  static double? HeaderAge(WebClient w){double age;var h=w.ResponseHeaders;return h!=null&&double.TryParse(h["Age"],NumberStyles.None,Inv,out age)?(double?)age:null;}
  static void Clock(WebClient w,string host,DateTime asked){var h=w.ResponseHeaders;if(h!=null)WorldClock.Observe(host,h["Date"],HeaderAge(w),DateTime.UtcNow-asked);}
  static object DownloadNow(string url){
   var sw=Stopwatch.StartNew();var uri=new Uri(url);string endpoint=DiagnosticsLog.Endpoint(url),ids=DiagnosticsLog.Ids(url);
   try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.UserAgent]="BNB-Intelligence-Research/1.0";w.Encoding=Encoding.UTF8;var asked=DateTime.UtcNow;string raw=w.DownloadString(url);answerRoute=url;answerAsked=asked;answerAge=HeaderAge(w);Clock(w,uri.Host,asked);var value=Serializer().DeserializeObject(raw);bool empty=value==null||(value is System.Collections.IList&&A(value).Count==0);string lack=empty?null:Lack(uri,value);if(lack=="vazio"){empty=true;lack=null;}DiagnosticsLog.Api(uri.Host,endpoint,ids,empty?"HTTP OK / vazio":lack!=null?"HTTP OK / conteudo insuficiente: "+lack:"HTTP OK / JSON",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(raw),false,empty);return value;}}
   catch(Exception e){DiagnosticsLog.Api(uri.Host,endpoint,ids,DiagnosticsLog.ErrorCode(e),sw.ElapsedMilliseconds,0,true);throw;}
  }
 }
}
