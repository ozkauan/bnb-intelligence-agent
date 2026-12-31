using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 // ---- Requests of the studies of round P1 to public sources. The engine never passes here, and here nothing touches the cache, the pauses or the clock of the engine.
 // One address of the internet shares the limit of a source between everything that runs on the computer. So the budget counts what the engine asked in the last minute, keeps a
 // reserve for it, and gives each network its own part: a network that spends everything or fails does not stop the others.
 public sealed class WebSource {
  public string Host,Name; // Name appears in the records. It never has the host, because the health of the sources of the engine is found by the host
  public int PerMinute; // what the whole program may ask, by the lowest documented limit. Say in the code where the number comes from
  public int Reserve; // never used by a study: what the engine may need at any moment. Zero in a source that the engine does not use
  public string[] Networks; // the networks that may use it. Each one has PerMinute minus Reserve, divided by the number of networks
 }
 public sealed class WebAsk {public string Study,Chain,Url,Body;public StudyPriority Priority=StudyPriority.Normal;public bool Exit;} // Exit = the price of an open position in the networks of round P2: its own place, its own pauses and less waiting. Body = JSON of a POST. Null = GET. Never a key, a wallet or anything personal
 public sealed class WebAnswer {
  public AskIssue Issue;public string Why,Text;public int Status;public DateTime AskedAt,ReceivedAt;public double LatencyMs;
  public double? CacheAge;public DateTime? ServerAt; // the Age and Date of the answer. Null = the source does not say
  public bool Ok{get{return Issue==AskIssue.None;}}
 }
 public interface ISpareWeb {
  string Refusal(WebAsk ask); // null = it may ask now. Nothing is spent
  WebAnswer Ask(WebAsk ask); // waits for the network: never call it in the thread of the window. It never throws because of the source
 }
 public sealed class SpareWeb:ISpareWeb {
  public static ISpareWeb Now=new SpareWeb();
  static readonly object registry=new object();static Dictionary<string,WebSource> sources=new Dictionary<string,WebSource>(StringComparer.OrdinalIgnoreCase);
  public static void Register(WebSource s){
   if(s==null||string.IsNullOrEmpty(s.Host)||string.IsNullOrEmpty(s.Name)||s.Name.IndexOf(s.Host,StringComparison.OrdinalIgnoreCase)>=0||s.PerMinute<=0||s.Reserve<0||s.Reserve>=s.PerMinute||s.Networks==null||s.Networks.Length==0||s.Networks.Any(c=>Chains.Find(c)==null))throw new ArgumentException("fonte invalida");
   lock(registry){var copy=new Dictionary<string,WebSource>(sources,StringComparer.OrdinalIgnoreCase);copy[s.Host]=s;sources=copy;}
  }
  public static WebSource[] Sources{get{return sources.Values.ToArray();}}
  // The two sources that the engine also uses. DEX Screener documents 60 a minute in some addresses and 300 in others: the lowest one counts for all, like in SpareQuota.
  // GeckoTerminal documents about 5 a minute without a key, for the whole address, and says that it changes with its load (docs.coingecko.com, December 2026). The engine alone
  // may ask 6, and it was refused 79 times in 26 hours of real use. So the studies only have one place, and only in a minute in which the engine asked less than its part.
  static SpareWeb(){
   Register(new WebSource{Host="api.dexscreener.com",Name="DEX",PerMinute=60,Reserve=24,Networks=new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum}});
   Register(new WebSource{Host="api.geckoterminal.com",Name="Gecko",PerMinute=5,Reserve=4,Networks=new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum}});
  }
  public const int MaxBytes=4194304,TimeoutMs=6000,DeadlineMs=15000,Together=2,ExitTimeoutMs=4000,ExitDeadlineMs=8000,ExitLongest=30;
  // Need = places of each minute that belong to the open positions of this network. The fields that begin with Exit are theirs: a failure or a limit of a scan never silences them.
  sealed class Lane {public readonly Queue<double> Sent=new Queue<double>(),Exits=new Queue<double>();public int Flying,Failures,Need,ExitFlying,ExitFailures;public double Until,ExitUntil,LastExit=double.NegativeInfinity;public string Why;public int Unmet{get{return Math.Max(0,Need-Exits.Count);}}}
  readonly object gate=new object();readonly Dictionary<string,Lane> lanes=new Dictionary<string,Lane>(StringComparer.Ordinal);readonly Dictionary<string,double> limited=new Dictionary<string,double>(StringComparer.Ordinal);readonly Dictionary<string,double> exitLimited=new Dictionary<string,double>(StringComparer.Ordinal),stated=new Dictionary<string,double>(StringComparer.Ordinal);readonly Dictionary<string,int> exitLimits=new Dictionary<string,int>(StringComparer.Ordinal);readonly Dictionary<string,int> limits=new Dictionary<string,int>(StringComparer.Ordinal);readonly Dictionary<string,Queue<double>> engine=new Dictionary<string,Queue<double>>(StringComparer.Ordinal);
  readonly Func<double> seconds;readonly Func<string,bool> on;
  // The seconds come from a counter that the clock of Windows does not move. on = the switch of the study.
  public SpareWeb(Func<double> seconds=null,Func<string,bool> on=null){var w=Stopwatch.StartNew();this.seconds=seconds??(()=>w.Elapsed.TotalSeconds);this.on=on??Studies.On;}
  // Everything that the program sends to a source, except what goes through here. The window connects it to the records of the requests.
  public void Heard(object[] v){
   string host=v[0] as string,kind=v[8] as string;if(host==null||kind=="cache"||kind=="evitada")return;if(host==PublicApi.SpareName)host="api.dexscreener.com";if(!sources.ContainsKey(host))return;
   lock(gate){Queue<double> q;if(!engine.TryGetValue(host,out q))engine[host]=q=new Queue<double>();q.Enqueue(seconds());Trim(q);}
  }
  void Trim(Queue<double> q){double now=seconds();while(q.Count>0&&now-q.Peek()>=60)q.Dequeue();}
  public int EngineUse(string host){lock(gate){Queue<double> q;if(!engine.TryGetValue(host,out q))return 0;Trim(q);return q.Count;}}
  Lane LaneOf(string host,string chain){Lane l;string k=host+"|"+chain;if(!lanes.TryGetValue(k,out l))lanes[k]=l=new Lane();Trim(l.Sent);Trim(l.Exits);return l;}
  // Who has open positions in a network says how many requests a minute they need there. Zero gives the places back.
  public void Need(string host,string chain,int perMinute){lock(gate)LaneOf(host,chain).Need=Math.Max(0,perMinute);}
  public int InMinute(string host,string chain){lock(gate)return LaneOf(host,chain).Sent.Count;}
  // The exits. A limit that was given to somebody else does not silence them: they ask once by themselves, and obey what is answered to them.
  AskIssue JudgeExit(WebAsk a,WebSource s,Lane l,double now,out string why){
   double until;why=null;if(exitLimited.TryGetValue(s.Host,out until)&&now<until){why="a fonte limitou as saídas. Volta em "+Math.Ceiling(until-now)+" s";return AskIssue.Limited;}
   if(PublicApi.EnginePaused(s.Host)&&now-l.LastExit<ExitLongest){why="a fonte limitou o agente";return AskIssue.Limited;}if(now<l.ExitUntil){why="as saídas esperam depois de falhas seguidas";return AskIssue.Busy;}
   string lane=PublicApi.LaneRefusal(s.Host,LaneUse.Order);if(lane!=null){why=lane;return AskIssue.Busy;}if(l.ExitFlying>=Together){why="duas consultas de saída em andamento";return AskIssue.Busy;}
   int others=s.Networks.Sum(c=>{var x=LaneOf(s.Host,c);return x.Sent.Count+(c==a.Chain?0:x.Unmet);});if(others>=Free(s)||l.Exits.Count>=Math.Max(l.Need,Room(s,StudyPriority.Position))){why="a cota da fonte acabou neste minuto";return AskIssue.Busy;}return AskIssue.None;
  }
  // How many requests of this network fit in a minute now. The part of a network never grows with the silence of another one.
  int Free(WebSource s){Queue<double> q;int used=0;if(engine.TryGetValue(s.Host,out q)){Trim(q);used=q.Count;}return s.PerMinute-Math.Max(s.Reserve,used);}
  int Room(WebSource s,StudyPriority p){int free=Free(s);double part=p==StudyPriority.Background?.5:p==StudyPriority.Normal?.75:1;return free<=0?0:Math.Max(1,(int)(free/s.Networks.Length*part));}
  WebSource Find(WebAsk a,out Uri uri){WebSource s;return Uri.TryCreate(a.Url,UriKind.Absolute,out uri)&&uri.Scheme=="https"&&uri.UserInfo==""&&sources.TryGetValue(uri.Host,out s)&&s.Networks.Contains(a.Chain)?s:null;}
  AskIssue Judge(WebAsk a,WebSource s,out string why){
   why=null;if(a.Study==null||!Studies.Find(a.Study).Asks||!on(a.Study)){why="estudo desligado";return AskIssue.Off;}if(s==null){why="fonte ou rede sem registro";return AskIssue.BadRequest;}
   double now=seconds(),until;var l=LaneOf(s.Host,a.Chain);if(a.Exit)return JudgeExit(a,s,l,now,out why);if(limited.TryGetValue(s.Host,out until)&&now<until){why="a fonte limitou uma consulta. Volta em "+Math.Ceiling(until-now)+" s";return AskIssue.Limited;}
   if(PublicApi.EnginePaused(s.Host)){why="a fonte limitou o agente";return AskIssue.Limited;}string lane=PublicApi.LaneRefusal(s.Host,LaneUse.Network);if(lane!=null){why=lane;return AskIssue.Busy;}if(now<l.Until){why=l.Why;return AskIssue.Busy;}
   if(l.Flying>=Together){why="duas consultas desta rede em andamento";return AskIssue.Busy;}if(l.Sent.Count>=Math.Min(Room(s,a.Priority),l.Need==0?int.MaxValue:Room(s,StudyPriority.Position)-l.Unmet)){why="a cota desta rede acabou neste minuto";return AskIssue.Busy;}
   // Every network has at least one place while there is any, so the sum is counted too: with one place left, only one of them asks.
   if(s.Networks.Sum(c=>LaneOf(s.Host,c).Sent.Count+LaneOf(s.Host,c).Unmet)>=Free(s)){why="a cota da fonte acabou neste minuto";return AskIssue.Busy;}return AskIssue.None;
  }
  public string Refusal(WebAsk ask){Uri u;var s=Find(ask,out u);string why;lock(gate)return Judge(ask,s,out why)==AskIssue.None?null:why;}
  public WebAnswer Ask(WebAsk ask){
   Uri uri;var s=Find(ask,out uri);string why;Lane l;var r=new WebAnswer{AskedAt=DateTime.UtcNow};
   lock(gate){var issue=Judge(ask,s,out why);if(issue!=AskIssue.None){r.Issue=issue;r.Why=why;r.ReceivedAt=r.AskedAt;return r;}l=LaneOf(s.Host,ask.Chain);l.Sent.Enqueue(seconds());if(ask.Exit){l.Exits.Enqueue(seconds());l.LastExit=seconds();l.ExitFlying++;}else l.Flying++;}
   PublicApi.LaneOutside(s.Host,ask.Exit?LaneUse.Order:LaneUse.Network);
   var w=Stopwatch.StartNew();double? retry=null;
   try{Send(uri,ask,r,w);}
   catch(WebException e){
    var h=e.Response as HttpWebResponse;if(h!=null){using(h){r.Status=(int)h.StatusCode;r.Issue=r.Status==429?AskIssue.Limited:r.Status>=500||r.Status==408?AskIssue.Transient:AskIssue.BadRequest;retry=Wait(h.Headers["Retry-After"],WorldClock.Now);}r.Why="HTTP "+r.Status;}
    else{r.Issue=AskIssue.Transient;r.Why=e.Status==WebExceptionStatus.Timeout||e.Status==WebExceptionStatus.RequestCanceled?"tempo esgotado":"sem resposta: "+e.Status;}
   }catch(Exception e){r.Issue=AskIssue.Transient;r.Why=e is InvalidDataException||e is TimeoutException?e.Message:"sem resposta: "+e.GetType().Name;}
   r.LatencyMs=w.Elapsed.TotalMilliseconds;r.ReceivedAt=r.AskedAt.AddMilliseconds(r.LatencyMs);
   lock(gate){
    double now=seconds();if(ask.Exit)l.ExitFlying--;else l.Flying--;
    if(ask.Exit){
     if(r.Issue==AskIssue.Limited){int n;exitLimits.TryGetValue(s.Host,out n);exitLimits[s.Host]=++n;double said;double until=now+(retry??Math.Min(ExitLongest,5*Math.Pow(2,Math.Min(6,n-1))));if(!retry.HasValue&&stated.TryGetValue(s.Host,out said)&&said>until)until=said;exitLimited[s.Host]=until;}
     else if(r.Issue==AskIssue.Transient){if(++l.ExitFailures>=2)l.ExitUntil=now+Math.Min(ExitLongest,5*Math.Pow(2,Math.Min(6,l.ExitFailures-2)));}
     else{l.ExitFailures=0;if(r.Ok)exitLimits.Remove(s.Host);}
    }
    if(r.Issue==AskIssue.Limited&&retry.HasValue)stated[s.Host]=now+retry.Value;
    // The limit belongs to the address of the internet, so it stops every network in this source. A failure belongs to one network.
    if(r.Issue==AskIssue.Limited){int n;limits.TryGetValue(s.Host,out n);limits[s.Host]=++n;limited[s.Host]=now+Math.Max(retry??0,Math.Min(3600,60*Math.Pow(2,Math.Min(6,n-1))));}
    else if(ask.Exit){}
    else if(r.Issue==AskIssue.Transient){if(++l.Failures>=3){double rest=Math.Min(1800,60*Math.Pow(2,Math.Min(5,l.Failures-3)));l.Until=now+rest;l.Why="três falhas seguidas ou mais. Espera de "+rest+" s";}}
    else{l.Failures=0;if(r.Ok&&limits.ContainsKey(s.Host)&&now-limited[s.Host]>600)limits.Remove(s.Host);}
   }
   DiagnosticsLog.Api("estudo P1 "+s.Name+" "+ask.Chain,Endpoint(uri),"",r.Ok?"HTTP OK / JSON":r.Status>0?"HTTP "+r.Status:r.Why=="tempo esgotado"?"Timeout":"ConnectFailure",(long)r.LatencyMs,r.Text==null?0:Encoding.UTF8.GetByteCount(r.Text),!r.Ok);return r;
  }
  // Retry-After comes in seconds or as a date. What cannot be read is null, and the pause is the usual one. Never more than a day.
  internal static double? Wait(string raw,DateTime now){double sec;var inv=System.Globalization.CultureInfo.InvariantCulture;if(!double.TryParse(raw,System.Globalization.NumberStyles.Float,inv,out sec)){DateTime at;if(!DateTime.TryParse(raw,inv,System.Globalization.DateTimeStyles.AdjustToUniversal|System.Globalization.DateTimeStyles.AssumeUniversal,out at))return null;sec=(at-now).TotalSeconds;}return sec>=0?(double?)Math.Min(sec,86400):null;}
  // The endpoint without addresses: each address would make a new line in the health of the sources, for ever.
  internal static string Endpoint(Uri u){return string.Join("/",u.AbsolutePath.Split('/').Select(p=>Regex.IsMatch(p,"[1-9A-HJ-NP-Za-km-z]{32}|0x[0-9a-fA-F]{40}")||Regex.IsMatch(p,"^[0-9]+$")?"{id}":p));}
  static void Send(Uri uri,WebAsk ask,WebAnswer r,Stopwatch w){
   var q=(HttpWebRequest)WebRequest.Create(PublicApi.Route==null?uri:PublicApi.Route(uri));q.ConnectionGroupName=(ask.Exit?"saidas-p2-":"estudo-p1-")+ask.Chain;q.Timeout=q.ReadWriteTimeout=ask.Exit?ExitTimeoutMs:TimeoutMs;q.AllowAutoRedirect=false;q.UserAgent="BNB-Intelligence-Research/1.0";q.Accept="application/json";
   if(ask.Body!=null){var b=Encoding.UTF8.GetBytes(ask.Body);q.Method="POST";q.ContentType="application/json";q.ContentLength=b.Length;using(var o=q.GetRequestStream())o.Write(b,0,b.Length);}
   using(var h=(HttpWebResponse)q.GetResponse()){
    r.Status=(int)h.StatusCode;if(r.Status!=200){r.Issue=AskIssue.BadRequest;r.Why="HTTP "+r.Status;return;}
    double age;if(double.TryParse(h.Headers["Age"],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out age))r.CacheAge=age;
    DateTime at;if(DateTime.TryParse(h.Headers["Date"],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AdjustToUniversal|System.Globalization.DateTimeStyles.AssumeUniversal,out at))r.ServerAt=at;
    using(var from=h.GetResponseStream())using(var to=new MemoryStream()){var part=new byte[16384];int n;while((n=from.Read(part,0,part.Length))>0){if(to.Length+n>MaxBytes)throw new InvalidDataException("resposta grande demais");if(w.ElapsedMilliseconds>(ask.Exit?ExitDeadlineMs:DeadlineMs))throw new TimeoutException("tempo esgotado");to.Write(part,0,n);}
     r.Text=Encoding.UTF8.GetString(to.ToArray());}
    if(r.Text.Trim().Length==0){r.Issue=AskIssue.Transient;r.Why="resposta vazia";}
   }
  }
  // Null = it is not JSON. A 200 with a page of error inside is a failure, and never an empty list.
  public static object Json(string text){try{return new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=MaxBytes*2,RecursionLimit=60}.DeserializeObject(text);}catch(Exception){return null;}}
 }
 public static partial class PublicApi {
  // The engine is waiting because this source limited it. The studies wait too.
  internal static bool EnginePaused(string host){var pause=Limit("https://"+host+"/tokens");if(pause!=null)return !pause.Ready(DateTime.UtcNow);if(host!="api.geckoterminal.com")return false;var budget=GeckoBudget;return DateTime.UtcNow<budget.BlockedUntil;}
 }
}
