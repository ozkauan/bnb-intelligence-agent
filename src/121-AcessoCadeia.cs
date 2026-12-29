using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 // Reading BNB Chain for the studies. It never uses a node, a connection, a pause, a clock or a health counter of the agent, so a study that asks too much can
 // only stop the studies. Everything here is off until the person turns on Studies.Access.

 // How much one node may be asked. The room comes back with time, so the pace of a minute never goes over Max+Burst. Trouble makes it slower at once and it
 // recovers little by little. The time is a counter in seconds that does not change when the clock of the computer is adjusted.
 public sealed class SpareBudget {
  public const int Burst=25,Start=15,Floor=5,Step=5,LimitRest=300,MaxRest=3600,Failures=3,FailRest=60,MaxFailRest=1800;
  public readonly int Max;public double Rate{get;private set;}public double Until{get;private set;}public string Why{get;private set;}public int Limits{get;private set;}
  double room=Burst,at=double.NaN,trouble=double.NegativeInfinity,raised=double.NegativeInfinity,rest=FailRest;int fails;
  public SpareBudget(int max){Max=max;Rate=Math.Min(max,Start);Until=double.NegativeInfinity;}
  // The part of the room that this priority must leave for the ones above it.
  static double Keep(StudyPriority p){return Burst*(p==StudyPriority.Emergency?0:p==StudyPriority.Position?.15:p==StudyPriority.Normal?.35:.6);}
  void Refill(double now){if(double.IsNaN(at)){at=raised=now;return;}if(now>at)room=Math.Min(Burst,room+(now-at)*Rate/60);at=now;}
  public bool Paused(double now){return now<Until;}
  public double Room(double now){Refill(now);return room;}
  // rest = what the same reading will still ask. Without the room for all of it, the newest block is not asked either: it would be spent for nothing.
  // The 2 are the newest block and the network, which may have been asked a moment before.
  public string Refusal(double now,int cost,StudyPriority p,int rest=0){
   if(Paused(now))return Why;Refill(now);double keep=Keep(p);return room>=(rest>0?Math.Min(cost+rest,Burst-keep):Math.Min(cost,Burst-keep-2))+keep?null:"sem cota agora";
  }
  public void Take(double now,int cost){Refill(now);room-=cost;}
  public void Good(double now){fails=0;if(now-trouble<60||now-raised<60)return;raised=now;Rate=Math.Min(Max,Rate+Step);rest=FailRest;}
  public void Limited(double now,double retry){Refill(now);Limits++;trouble=raised=now;Rate=Floor;room=Math.Min(room,0);fails=0;Until=now+Math.Min(MaxRest,Math.Max(LimitRest,retry));Why="a fonte limitou as consultas";}
  // Another blockchain is not a trouble that passes in a minute.
  public void Wrong(double now,string why){Refill(now);trouble=raised=now;Rate=Floor;fails=0;Until=now+MaxRest;Why=why;}
  public void Failed(double now){Refill(now);trouble=raised=now;Rate=Math.Max(Floor,Rate/2);if(++fails<Failures)return;fails=0;Until=now+rest;rest=Math.Min(MaxFailRest,rest*2);Why="a fonte falhou "+Failures+" vezes seguidas";}
 }

 // A public node of BNB Chain without a key. State = answers questions about contracts. Logs = answers eth_getLogs, Span blocks in each question and only the last
 // Depth blocks (0 = not known). Spare = the second group, only used to confirm what the first one said: the two never share an operator.
 public sealed class SpareNode {
  public readonly string Url,Host;public readonly bool State,Logs,Second;public readonly int Span,Depth;public readonly SpareBudget Budget;
  public SpareHead Head;public double HeadAt=double.NegativeInfinity;public long Top;public double? HeadAge;
  // When this node last proved that it is BNB Chain, and the other network that it said instead. Before the proof nothing that it answers is used.
  public double ChainAt=double.NegativeInfinity;public string Wrong;
  public SpareNode(string url,bool state,bool logs,bool second,int span,int depth,int perMinute){Url=url;Host=new Uri(url).Host;State=state;Logs=logs;Second=second;Span=span;Depth=depth;Budget=new SpareBudget(perMinute);}
 }
 public sealed class SpareHead {public long Number;public string Hash,Parent;public DateTime At;public ChainStamp Stamp;public double Read;}

 public static partial class PublicApi {
  internal sealed class SpareReply {public object[] Values;public RpcException[] Errors;public DateTime Asked,Received;public double Ms;public DateTime? Server;public int Bytes;}
  internal sealed class SpareLimited:Exception {public readonly double Wait;public SpareLimited(double wait,string text):base(text){Wait=wait;}}
  internal const int SpareBytes=4194304;internal static int SpareTimeout=8000;
  // One batch, on its own connections. It throws what stopped the whole request. A refusal of one question stays beside its position.
  internal static SpareReply SpareBatch(string url,ChainAsk[] asks){
   var list=asks.Select((a,i)=>new ReadRequest{id=i+1,method=a.Method,@params=a.Args??new object[0]}).ToArray();var body=Encoding.UTF8.GetBytes(Serializer().Serialize(list));var uri=new Uri(url);
   var q=(HttpWebRequest)WebRequest.Create(Route==null?uri:Route(uri));q.Method="POST";q.ContentType="application/json";q.UserAgent="Mozilla/5.0 (compatible; research)";q.ConnectionGroupName="estudos-cadeia";q.AllowAutoRedirect=false;q.Timeout=q.ReadWriteTimeout=SpareTimeout;
   q.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;q.ContentLength=body.Length;var x=new SpareReply{Asked=DateTime.UtcNow};var sw=Stopwatch.StartNew();string raw;
   try{
    using(var s=q.GetRequestStream())s.Write(body,0,body.Length);
    using(var r=(HttpWebResponse)q.GetResponse()){DateTime d;if(DateTime.TryParseExact(WorldClock.Received(r.Headers["Date"]??""),"r",Inv,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out d))x.Server=d;raw=SpareText(r,sw);}
   }catch(WebException e){
    var r=e.Response as HttpWebResponse;if(r==null)throw;int status=(int)r.StatusCode;var wait=RetryAfter(e);if(wait.HasValue)throw new SpareLimited(wait.Value,"HTTP 429");
    object error=null;try{var j=Serializer().DeserializeObject(SpareText(r,sw));var rows=A(j);error=V(rows.Count>0?rows[0]:j,"error");}catch{}
    if(error==null){if(status==403||status==401)throw new RpcException(status,"forbidden");throw;}throw SpareRefused(error);
   }
   x.Received=DateTime.UtcNow;x.Ms=sw.Elapsed.TotalMilliseconds;x.Bytes=raw.Length;var answer=Serializer().DeserializeObject(raw);if(V(answer,"error")!=null)throw SpareRefused(V(answer,"error"));
   var all=A(answer);x.Values=new object[asks.Length];x.Errors=new RpcException[asks.Length];var ids=new HashSet<int>();
   foreach(var row in all){var id=I(row,"id");if(!id.HasValue||id<1||id>asks.Length||!ids.Add(id.Value)){if(V(row,"error")!=null)throw SpareRefused(V(row,"error"));throw new InvalidDataException("resposta com identificador invalido");}
    var bad=V(row,"error");if(bad!=null)x.Errors[id.Value-1]=SpareIssue(bad);else x.Values[id.Value-1]=V(row,"result");}
   if(ids.Count!=asks.Length)throw new InvalidDataException("resposta incompleta");var limit=x.Errors.FirstOrDefault(e=>e!=null&&e.Cause==RpcCause.Limit);if(limit!=null)throw new SpareLimited(0,limit.Text);return x;
  }
  static RpcException SpareIssue(object error){return RpcException.Of(I(error,"code"),error as string??S(error,"message"));}
  static Exception SpareRefused(object error){var e=SpareIssue(error);return e.Cause==RpcCause.Limit?(Exception)new SpareLimited(0,e.Text):e;}
  // The answer has a limit of size and of time, because a node may send a little at a time for minutes.
  static string SpareText(HttpWebResponse r,Stopwatch sw){
   using(var s=r.GetResponseStream())using(var all=new MemoryStream()){var part=new byte[16384];int n;while((n=s.Read(part,0,part.Length))>0){all.Write(part,0,n);if(all.Length>SpareBytes)throw new RpcException(null,"response too large");if(sw.ElapsedMilliseconds>2*SpareTimeout)throw new TimeoutException("resposta lenta demais");}return Encoding.UTF8.GetString(all.GetBuffer(),0,(int)all.Length);}
  }
  internal static SpareHead SpareBlock(object row){
   string number=S(row,"number"),stamp=S(row,"timestamp"),hash=S(row,"hash");const string hex="^0x[0-9a-fA-F]{1,15}$";if(!Regex.IsMatch(number,hex)||!Regex.IsMatch(stamp,"^0x[0-9a-fA-F]{1,9}$")||!Regex.IsMatch(hash,"^0x[0-9a-fA-F]{64}$"))return null;
   return new SpareHead{Number=Convert.ToInt64(number.Substring(2),16),Hash=hash.ToLowerInvariant(),Parent=S(row,"parentHash").ToLowerInvariant(),At=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToInt64(stamp.Substring(2),16))};
  }
  internal static string SpareJson(object x){return Serializer().Serialize(x);}
  // Null = the node sent something that is not a list of events of this contract and period.
  internal static List<ChainLog> SpareLogs(object value,string address,long from,long to){
   if(!(value is System.Collections.IList))return null;var rows=new List<ChainLog>();var seen=new HashSet<string>(StringComparer.Ordinal);const string hex="^0x[0-9a-fA-F]{1,15}$";
   foreach(var x in A(value)){
    if(V(x,"removed") is bool&&(bool)V(x,"removed"))continue;string block=S(x,"blockNumber"),index=S(x,"logIndex"),tx=S(x,"transactionHash");if(!Regex.IsMatch(block,hex)||!Regex.IsMatch(index,"^0x[0-9a-fA-F]{1,7}$")||tx.Length!=66||!string.Equals(S(x,"address"),address,StringComparison.OrdinalIgnoreCase))return null;
    long at=Convert.ToInt64(block.Substring(2),16);if(at<from||at>to)return null;if(!seen.Add(block+"|"+index))continue;
    rows.Add(new ChainLog{Address=address.ToLowerInvariant(),Data=S(x,"data"),Tx=tx.ToLowerInvariant(),Hash=S(x,"blockHash").ToLowerInvariant(),Topics=A(V(x,"topics")).Select(t=>Convert.ToString(t,Inv).ToLowerInvariant()).ToArray(),Block=at,Index=Convert.ToInt32(index.Substring(2),16)});
   }return rows.OrderBy(r=>r.Block).ThenBy(r=>r.Index).ToList();
  }
 }

 public sealed class SpareAccess:ISpareChain {
  public const int MaxAsks=20,MaxTopics=100,HeadSeconds=3,StaleSeconds=30,FutureSeconds=15,ChainSeconds=600,Safe=5,OldBlocks=9000,KeepSeconds=600,MaxItems=4000,MaxChars=12000000,Tries=3,LogSteps=8,PerDay=20000,Parallel=2;
  public const string ChainId="0x38"; // 56
  internal static int Wait=700; // tests make it short
  // The limits that these addresses publish, seen in 12/2026: 60 questions a minute and the last 10,000 blocks in the second one, 500 blocks in each question in the
  // third. The first one publishes none for a minute. None of them is a node of the agent.
  public static SpareNode[] Public(){return new[]{new SpareNode("https://rpc-bsc.48.club",true,false,false,0,0,35),new SpareNode("https://rpc-bsc.blockmachine.io",true,true,true,5000,9500,35),new SpareNode("https://bsc.api.pocket.network",true,true,false,500,0,35)};}
  static readonly HashSet<string> OfBlock=new HashSet<string>{"eth_call","eth_getCode","eth_getBalance","eth_getTransactionCount","eth_getStorageAt"},Alone=new HashSet<string>{"eth_getTransactionReceipt","eth_getTransactionByHash","eth_getBlockByNumber","eth_getBlockByHash","eth_chainId"};

  readonly SpareNode[] nodes;readonly Func<bool> on;readonly object gate=new object();readonly Func<double> clock;static readonly Stopwatch since=Stopwatch.StartNew();
  // Set by the window every second. Stopped = nobody may ask. Yield = only an emergency may, because the agent needs the machine or the network now.
  public volatile string Stopped,Yield;int running;
  public SpareAccess(Func<bool> on,SpareNode[] nodes=null,Func<double> clock=null){this.on=on;this.nodes=nodes??Public();this.clock=clock??(()=>since.Elapsed.TotalSeconds);}
  public SpareNode[] Nodes{get{return nodes;}}

  // ---- What was already answered. A block that can no longer change is kept ten minutes; everything has a limit of items and of size.
  sealed class Kept {public object Value;public string Hash;public double At;public ChainStamp Stamp;public int Size;public long Order;}
  readonly Dictionary<string,Kept> kept=new Dictionary<string,Kept>(StringComparer.Ordinal);long size,order;
  void Keep(string key,object value,string hash,ChainStamp stamp,int chars){lock(gate){Kept old;if(kept.TryGetValue(key,out old))size-=old.Size;kept[key]=new Kept{Value=value,Hash=hash,At=clock(),Stamp=stamp,Size=chars,Order=++order};size+=chars;if(kept.Count<=MaxItems&&size<=MaxChars)return;foreach(var k in kept.OrderBy(x=>x.Value.Order).Take(Math.Max(1,kept.Count/4)).Select(x=>x.Key).ToArray()){size-=kept[k].Size;kept.Remove(k);}}}
  Kept Known(string key,string hash=null){lock(gate){Kept k;if(!kept.TryGetValue(key,out k))return null;if(clock()-k.At>KeepSeconds||hash!=null&&k.Hash!=hash){size-=k.Size;kept.Remove(key);return null;}return k;}}
  public int Items{get{lock(gate)return kept.Count;}}public long Chars{get{lock(gate)return size;}}

  // ---- Two equal questions at the same time are one request.
  sealed class Flight {public readonly System.Threading.ManualResetEvent Done=new System.Threading.ManualResetEvent(false);public object Result;}
  readonly Dictionary<string,Flight> flights=new Dictionary<string,Flight>(StringComparer.Ordinal);
  T Once<T>(string key,string study,Func<T> ask,Func<T,T> copy) where T:ChainResult {
   Flight f;bool mine=false;lock(gate)if(!flights.TryGetValue(key,out f)){flights[key]=f=new Flight();mine=true;}
   if(!mine){if(f.Done.WaitOne(30000)&&f.Result!=null){Count(null,study,m=>m.Shared++);return copy((T)f.Result);}return ask();}
   try{var r=ask();f.Result=r;return r;}finally{lock(gate)flights.Remove(key);f.Done.Set();}
  }

  // ---- Use, for the records and for the share of each study
  public sealed class Meter {public string Node,Study;public int Requests,Calls,Good,Limited,NotYet,Bad,Transient,Unsupported,Cached,Shared,Refused,Repeated;public long Bytes;public double Ms,Longest;}
  readonly Dictionary<string,Meter> meters=new Dictionary<string,Meter>(StringComparer.Ordinal);readonly Dictionary<string,Queue<KeyValuePair<double,int>>> used=new Dictionary<string,Queue<KeyValuePair<double,int>>>(StringComparer.Ordinal);readonly Dictionary<string,double> hungry=new Dictionary<string,double>(StringComparer.Ordinal),told=new Dictionary<string,double>(StringComparer.Ordinal);
  void Count(SpareNode n,string study,Action<Meter> add){study=study??"?";lock(gate){string node=n==null?"":n.Host,key=node+"|"+study;Meter m;if(!meters.TryGetValue(key,out m)){if(meters.Count>=200)return;meters[key]=m=new Meter{Node=node,Study=study};}add(m);}}
  public Meter[] TakeMeters(){lock(gate){var all=meters.Values.ToArray();meters.Clear();return all;}}
  public DateTime Day=DateTime.MinValue;public int Today; // questions of this day, kept between two openings of the program
  int UsedBy(string study,double now){Queue<KeyValuePair<double,int>> q;if(!used.TryGetValue(study,out q))return 0;while(q.Count>0&&now-q.Peek().Key>60)q.Dequeue();return q.Sum(x=>x.Value);}
  // Null = this request may be sent, and its cost was already taken.
  string Enter(SpareNode n,string study,StudyPriority p,int cost,int rest,out AskIssue issue){
   lock(gate){
    double now=clock();issue=AskIssue.Busy;string why=null;var day=DateTime.UtcNow.Date;if(day>Day){Day=day;Today=0;}study=study??"?";
    if(Stopped!=null)why=Stopped;else if(Yield!=null&&p!=StudyPriority.Emergency)why=Yield;else if(Today+cost>PerDay)why="limite diário das consultas experimentais";
    else if(running>=Parallel+(p==StudyPriority.Emergency?1:0))why="outras consultas em andamento";else if(n.Budget.Paused(now)){why=n.Budget.Why;issue=AskIssue.Limited;}else why=n.Budget.Refusal(now,cost,p,rest);
    // A study that already used much more than another one waits for the other, which was refused a moment ago.
    if(why==null&&p>=StudyPriority.Normal){int mine=UsedBy(study,now);foreach(var h in hungry.ToArray()){if(now-h.Value>60){hungry.Remove(h.Key);continue;}if(h.Key!=study&&mine+cost>UsedBy(h.Key,now)+SpareBudget.Burst){why="a vez é de outro estudo";break;}}}
    if(why!=null){if(issue==AskIssue.Busy&&hungry.Count<100)hungry[study]=now;return why;}
    hungry.Remove(study);n.Budget.Take(now,cost);Today+=cost;running++;Queue<KeyValuePair<double,int>> q;if(!used.TryGetValue(study,out q)){if(used.Count>=100)used.Clear();used[study]=q=new Queue<KeyValuePair<double,int>>();}q.Enqueue(new KeyValuePair<double,int>(now,cost));return null;
   }
  }
  sealed class Sent {public PublicApi.SpareReply Reply;public AskIssue Issue;public string Why;public RpcCause? Cause;}
  static AskIssue IssueOf(RpcCause c){return c==RpcCause.Behind?AskIssue.NotYet:c==RpcCause.Archive?AskIssue.Unsupported:c==RpcCause.Limit?AskIssue.Limited:c==RpcCause.Unclear||c==RpcCause.Other?AskIssue.Transient:AskIssue.BadRequest;}
  // The question about the network goes inside the same request, at the first one, each ten minutes and after any failure, and is taken out of the answer here.
  Sent Send(SpareNode n,string study,StudyPriority p,ChainAsk[] asks,int rest=0){
   bool prove;lock(gate)prove=!(clock()-n.ChainAt<=ChainSeconds);if(prove)asks=asks.Concat(new[]{new ChainAsk{Method="eth_chainId"}}).ToArray();var x=new Sent();x.Why=Enter(n,study,p,asks.Length,rest,out x.Issue);if(x.Why!=null){Count(n,study,m=>m.Refused++);return x;}x.Issue=AskIssue.None;var sw=Stopwatch.StartNew();
   try{x.Reply=PublicApi.SpareBatch(n.Url,asks);var bad=x.Reply.Errors.FirstOrDefault(e=>e!=null&&e.Cause!=RpcCause.Reverted);if(bad!=null)Tell(n,study,asks,bad.Code,bad.Cause,bad.Text);if(Proved(n,study,prove,x))lock(gate)n.Budget.Good(clock());}
   catch(PublicApi.SpareLimited e){x.Issue=AskIssue.Limited;x.Cause=RpcCause.Limit;x.Why=RpcCauses.Name(RpcCause.Limit);lock(gate){n.ChainAt=double.NegativeInfinity;n.Budget.Limited(clock(),e.Wait);}Tell(n,study,asks,null,RpcCause.Limit,e.Message);}
   catch(RpcException e){x.Cause=e.Cause;x.Issue=IssueOf(e.Cause);x.Why=RpcCauses.Name(e.Cause);if(x.Issue==AskIssue.Transient)Failed(n);Tell(n,study,asks,e.Code,e.Cause,e.Text);}
   catch(Exception e){x.Issue=AskIssue.Transient;x.Why="falha da fonte: "+DiagnosticsLog.ErrorCode(e);Failed(n);Tell(n,study,asks,null,null,DiagnosticsLog.ErrorCode(e));}
   finally{lock(gate)running--;}
   double ms=sw.Elapsed.TotalMilliseconds;Count(n,study,m=>{m.Requests++;m.Calls+=asks.Length;m.Ms+=ms;m.Longest=Math.Max(m.Longest,ms);if(x.Reply!=null){m.Bytes+=x.Reply.Bytes;m.Good++;}else Fault(m,x.Issue);});return x;
  }
  void Failed(SpareNode n){lock(gate){n.ChainAt=double.NegativeInfinity;n.Budget.Failed(clock());}}
  // True = the answer is from BNB Chain. Another network: the node rests for an hour and what was kept from it is thrown away. No answer is not an approval either.
  bool Proved(SpareNode n,string study,bool asked,Sent x){
   string say=null;if(asked){
    int last=x.Reply.Values.Length-1;say=x.Reply.Values[last] as string;var no=x.Reply.Errors.Take(last).FirstOrDefault(e=>e!=null&&e.Cause!=RpcCause.Reverted);x.Reply.Values=x.Reply.Values.Take(last).ToArray();var why=x.Reply.Errors[last];x.Reply.Errors=x.Reply.Errors.Take(last).ToArray();
    if(string.Equals(say,ChainId,StringComparison.OrdinalIgnoreCase)){lock(gate){n.ChainAt=clock();n.Wrong=null;}return true;}
    x.Reply=null;x.Issue=AskIssue.Transient;if(say==null||!Regex.IsMatch(say,"^0x[0-9a-fA-F]{1,16}$")){
     // When everything was refused, the reason of the reading is the one that matters: a late block is asked again, and a long period is divided.
     if(no!=null&&why!=null){x.Cause=no.Cause;x.Issue=IssueOf(no.Cause);x.Why=RpcCauses.Name(no.Cause);if(x.Issue==AskIssue.Transient)Failed(n);return false;}
     x.Why="a fonte não confirmou a rede";Failed(n);Tell(n,study,new[]{new ChainAsk{Method="eth_chainId"}},why==null?null:why.Code,why==null?(RpcCause?)null:why.Cause,x.Why);return false;}
   }else{lock(gate)say=n.Wrong;if(say==null)return true;x.Reply=null;x.Issue=AskIssue.Transient;} // another request found the wrong network while this one was on its way
   x.Why="a fonte responde por outra rede ("+say+")";if(!asked)return false;
   lock(gate){n.Wrong=say;n.ChainAt=double.NegativeInfinity;n.Head=null;n.HeadAge=null;n.Top=0;n.Budget.Wrong(clock(),x.Why);foreach(var k in kept.Where(k=>k.Key.StartsWith(n.Host+"|",StringComparison.Ordinal)||k.Value.Value is ChainResult&&((ChainResult)k.Value.Value).Node==n.Host).Select(k=>k.Key).ToArray()){size-=kept[k].Size;kept.Remove(k);}}
   Tell(n,study,new[]{new ChainAsk{Method="eth_chainId"}},null,null,x.Why);return false;
  }
  static void Fault(Meter m,AskIssue i){if(i==AskIssue.Limited)m.Limited++;else if(i==AskIssue.NotYet)m.NotYet++;else if(i==AskIssue.BadRequest)m.Bad++;else if(i==AskIssue.Unsupported)m.Unsupported++;else m.Transient++;}
  // The same refusal is written once a minute. The totals of the use count all of them.
  void Tell(SpareNode n,string study,ChainAsk[] asks,int? code,RpcCause? cause,string text){string key=n.Host+"|"+study+"|"+code+"|"+cause;lock(gate){double last,now=clock();if(told.TryGetValue(key,out last)&&now-last<60)return;if(told.Count>300)told.Clear();told[key]=now;}DiagnosticsLog.Write("cadeia_falhas","fonte,estudo,metodos,codigo,causa,mensagem",n.Host,study,string.Join(" ",asks.Select(a=>a.Method).Distinct()),code,cause.HasValue?RpcCauses.Name(cause.Value):"falha de rede ou de formato",text);}

  // ---- Times: the one of the block, the one of the arrival, the arrival by the clock of the network, the latency, and the age of the block when it arrived.
  // The clock of the computer alone is never the reference, because it may be wrong. The references, in this order: the clock of the network that the agent already
  // knows, the time that the node wrote in this answer (this access does not teach the clock of the agent), and the one of the newest block, read seconds before.
  static ChainStamp StampOf(PublicApi.SpareReply r,DateTime? block,SpareHead head=null){
   var s=new ChainStamp{BlockAt=block,AskedAt=r.Asked,ReceivedAt=r.Received,LatencyMs=Math.Round(r.Ms,1)};bool net=WorldClock.Behind().HasValue,near=head!=null&&head.Stamp!=null&&head.Stamp.Age.HasValue;
   s.AdjustedAt=net?r.Received+WorldClock.Shift:r.Server??(near?r.Received+(head.Stamp.AdjustedAt-head.Stamp.ReceivedAt):r.Received);if(block.HasValue&&(net||r.Server.HasValue||near))s.Age=Math.Round((s.AdjustedAt-block.Value).TotalSeconds,1);return s;
  }
  static bool Future(ChainStamp s){return s.Age<-FutureSeconds;}
  static string FutureWhy(ChainStamp s){return "bloco com hora "+(-s.Age.Value).ToString("0",CultureInfo.InvariantCulture)+" s no futuro";}

  // ---- Blocks
  static string Hex(long n){return "0x"+n.ToString("x",CultureInfo.InvariantCulture);}
  static ChainAsk BlockAsk(object n){return new ChainAsk{Method="eth_getBlockByNumber",Args=new object[]{n,false}};}
  // The groups are load balanced: two answers may come from two servers. The newest number is only a starting point, and each reading proves its own block.
  SpareHead HeadOf(SpareNode n,string study,StudyPriority p,ChainResult to,int rest){
   lock(gate)if(n.Head!=null&&clock()-n.HeadAt<=HeadSeconds)return n.Head;
   var x=Send(n,study,p,new[]{BlockAsk("latest")},rest);if(x.Reply==null){to.Issue=x.Issue;to.Why=x.Why;return null;}
   var h=PublicApi.SpareBlock(x.Reply.Values[0]);if(h==null){to.Issue=AskIssue.Transient;to.Why="bloco mais novo sem conteúdo";return null;}h.Stamp=StampOf(x.Reply,h.At);h.Read=clock();
   // Late, in the future or without a time to compare with: this node cannot say what is happening now. In the last case it is not the fault of the node.
   var age=h.Stamp.Age;string no=!age.HasValue?"sem referência de hora para saber se o bloco é atual":Future(h.Stamp)?FutureWhy(h.Stamp):age>StaleSeconds?"nó atrasado "+age.Value.ToString("0",CultureInfo.InvariantCulture)+" s":null;
   lock(gate){n.HeadAge=age;n.Head=no==null?h:null;n.HeadAt=clock();if(no==null||age>0)n.Top=Math.Max(n.Top,h.Number);if(no!=null&&age.HasValue)n.Budget.Failed(clock());}
   if(no!=null){to.Issue=AskIssue.Transient;to.Why=no;Tell(n,study,new[]{BlockAsk("latest")},null,null,no);return null;}
   Keep(n.Host+"|bloco|"+h.Number,h,h.Hash,h.Stamp,200);return h;
  }
  // How many blocks this node is behind the newest one that any of them showed. Null = it did not answer yet.
  public long? Lag(SpareNode n){lock(gate)return n.Top==0?(long?)null:nodes.Max(x=>x.Top)-n.Top;}

  public string Refusal(string study){
   if(!on())return "acesso experimental à cadeia desligado";if(Stopped!=null)return Stopped;if(Yield!=null)return Yield;lock(gate){double now=clock();if(Day==DateTime.UtcNow.Date&&Today>=PerDay)return "limite diário das consultas experimentais";return nodes.All(n=>n.Budget.Paused(now))?"todas as fontes em pausa: "+nodes[0].Budget.Why:null;}
  }
  static bool TryNext(AskIssue i){return i!=AskIssue.None&&i!=AskIssue.BadRequest;}
  static T Fail<T>(T r,AskIssue i,string why) where T:ChainResult {r.Issue=i;r.Why=why;return r;}

  // ---- Several questions about one block
  public ChainAnswer Read(ChainRequest q){
   var r=new ChainAnswer();if(!on())return Fail(r,AskIssue.Off,"acesso experimental à cadeia desligado");
   if(q==null||q.Asks==null||q.Asks.Length==0||q.Asks.Length>MaxAsks||q.Asks.Any(a=>a==null||a.Method==null))return Fail(r,AskIssue.BadRequest,"de 1 a "+MaxAsks+" perguntas em cada pedido");
   var other=q.Asks.FirstOrDefault(a=>!OfBlock.Contains(a.Method)&&!Alone.Contains(a.Method));
   if(other!=null)return other.Method.StartsWith("nr_",StringComparison.Ordinal)?Fail(r,AskIssue.Unsupported,other.Method+" exige uma chave da NodeReal, e nenhuma foi criada"):Fail(r,AskIssue.BadRequest,"método fora da lista de leitura: "+other.Method);
   string key="ler|"+q.Other+"|"+q.Block+"|"+PublicApi.SpareJson(q.Asks);return Once(key,q.Study,()=>ReadAny(q),x=>new ChainAnswer{Issue=x.Issue,Why=x.Why,Node=x.Node,Block=x.Block,Stamp=x.Stamp,Cached=true,Values=(object[])x.Values.Clone()});
  }
  ChainAnswer ReadAny(ChainRequest q){
   ChainAnswer first=null;foreach(var n in nodes.Where(n=>n.State&&n.Second==q.Other)){var r=ReadFrom(n,q);r.Node=n.Host;if(first==null||r.Ok)first=r;if(!TryNext(r.Issue)||q.Priority==StudyPriority.Background&&r.Issue==AskIssue.Busy)return r;}
   return first??Fail(new ChainAnswer(),AskIssue.Unsupported,"nenhuma fonte independente para confirmar");
  }
  ChainAnswer ReadFrom(SpareNode n,ChainRequest q){
   var r=new ChainAnswer();bool pinned=q.Asks.Any(a=>OfBlock.Contains(a.Method));SpareHead head=null;string prefix=n.Host+"|";
   if(pinned){if(!q.Block.HasValue){head=HeadOf(n,q.Study,q.Priority,r,q.Asks.Length+1);if(head==null)return r;}else{var k=Known(prefix+"bloco|"+q.Block.Value);if(k!=null)head=(SpareHead)k.Value;}r.Block=head!=null?head.Number:q.Block;}
   for(int i=1;;i++){
    long at=r.Block??0;var keys=q.Asks.Select(a=>prefix+(OfBlock.Contains(a.Method)?Hex(at):"-")+"|"+a.Method+"|"+PublicApi.SpareJson(a.Args)).ToArray();var values=new object[keys.Length];var missing=new List<int>();Kept newest=null;
    for(int j=0;j<keys.Length;j++){bool of=OfBlock.Contains(q.Asks[j].Method);var k=of&&head==null?null:Known(keys[j],of?head.Hash:null);if(k==null)missing.Add(j);else{values[j]=k.Value;if(newest==null||k.Order>newest.Order)newest=k;}}
    // The times are the ones of the last part that arrived: before it the whole answer was not known. Without a block in the request, the last part is the newest block.
    // The order comes from the counter: the clock of the computer walks in steps, and may go back.
    if(missing.Count==0){r.Values=values;r.Cached=true;r.Stamp=!q.Block.HasValue&&head!=null&&head.Read>newest.At?head.Stamp:newest.Stamp;Count(n,q.Study,m=>m.Cached++);return r;}
    // The block goes in the same request, so the answers and the block come from the same server.
    var asks=missing.Select(j=>OfBlock.Contains(q.Asks[j].Method)?new ChainAsk{Method=q.Asks[j].Method,Args=(q.Asks[j].Args??new object[0]).Concat(new object[]{Hex(at)}).ToArray()}:q.Asks[j]).ToList();if(pinned)asks.Add(BlockAsk(Hex(at)));
    var x=Send(n,q.Study,q.Priority,asks.ToArray());if(x.Reply==null&&x.Issue!=AskIssue.NotYet)return Fail(r,x.Issue,x.Why);
    var now=x.Reply==null||!pinned?null:PublicApi.SpareBlock(x.Reply.Values[asks.Count-1]);bool late=x.Reply==null||x.Reply.Errors.Any(e=>e!=null&&e.Cause==RpcCause.Behind)||pinned&&now==null;string trouble=null;
    if(!late&&pinned&&now.Number!=at)return Fail(r,AskIssue.Transient,"o nó respondeu por outro bloco");
    if(!late&&pinned&&head!=null&&head.Hash!=now.Hash){late=true;trouble="os servidores do nó discordam sobre o bloco";lock(gate){n.Head=null;n.ChainAt=double.NegativeInfinity;}}
    if(late){if(i>=Tries)return Fail(r,trouble!=null?AskIssue.Transient:AskIssue.NotYet,trouble??RpcCauses.Name(RpcCause.Behind));Count(n,q.Study,m=>m.Repeated++);if(trouble!=null){now.Stamp=StampOf(x.Reply,now.At,head);now.Read=clock();head=now;}System.Threading.Thread.Sleep(Wait*i);continue;}
    var gone=x.Reply.Errors.FirstOrDefault(e=>e!=null&&e.Cause==RpcCause.Archive);if(gone!=null)return Fail(r,AskIssue.Unsupported,RpcCauses.Name(RpcCause.Archive));
    r.Stamp=StampOf(x.Reply,pinned?now.At:(DateTime?)null,q.Block.HasValue?null:head);if(Future(r.Stamp)){Failed(n);return Fail(r,AskIssue.Transient,FutureWhy(r.Stamp));}if(pinned)Keep(prefix+"bloco|"+at,now,now.Hash,r.Stamp,200);var notes=new List<string>();int silent=0;
    for(int j=0;j<missing.Count;j++){var e=x.Reply.Errors[j];var v=values[missing[j]]=x.Reply.Values[j];if(e!=null){silent+=e.Cause==RpcCause.Reverted?0:1;notes.Add("pergunta "+(missing[j]+1)+": "+RpcCauses.Name(e.Cause));}
     bool of=OfBlock.Contains(q.Asks[missing[j]].Method);if(of&&(e==null||e.Cause==RpcCause.Reverted)||!of&&v!=null){var text=v as string;Keep(keys[missing[j]],v,of?now.Hash:null,r.Stamp,120+(text!=null?text.Length:v==null?0:PublicApi.SpareJson(v).Length));}}
    if(silent==q.Asks.Length){var e=x.Reply.Errors.First(b=>b!=null&&b.Cause!=RpcCause.Reverted);return Fail(r,IssueOf(e.Cause),RpcCauses.Name(e.Cause));}
    r.Values=values;r.Why=notes.Count==0?null:string.Join("; ",notes);return r;
   }
  }

  // ---- Events of one contract. What was read is always one continuous part that starts at From. Everything after To is unknown, and never "no event".
  static string Wrong(LogRequest q){
   if(q==null||!PublicApi.IsAddress(q.Address))return "um contrato em cada pedido de eventos";if(q.From<0||q.From>q.To)return "intervalo inválido";if(q.Topics==null)return null;if(q.Topics.Length>4)return "tópicos demais";
   Func<object,bool> ok=t=>t==null||t is string&&Regex.IsMatch((string)t,"^0x[0-9a-fA-F]{64}$");foreach(var t in q.Topics){var list=t as System.Collections.IEnumerable;if(t is string||list==null){if(!ok(t))return "tópico inválido";}else{var all=list.Cast<object>().ToArray();if(all.Length==0||all.Length>MaxTopics||all.Any(v=>v==null||!ok(v)))return "de 1 a "+MaxTopics+" valores em cada tópico";}}return null;
  }
  public ChainLogs Logs(LogRequest q){
   var r=new ChainLogs();if(!on())return Fail(r,AskIssue.Off,"acesso experimental à cadeia desligado");string wrong=Wrong(q);if(wrong!=null)return Fail(r,AskIssue.BadRequest,wrong);string key="eventos|"+q.Address.ToLowerInvariant()+"|"+q.From+"|"+q.To+"|"+PublicApi.SpareJson(q.Topics);
   Func<ChainLogs,ChainLogs> copy=x=>new ChainLogs{Issue=x.Issue,Why=x.Why,Node=x.Node,Block=x.Block,Stamp=x.Stamp,Cached=true,Rows=(ChainLog[])x.Rows.Clone(),From=x.From,To=x.To,Complete=x.Complete};var k=Known(key);if(k!=null){Count(null,q.Study,m=>m.Cached++);return copy((ChainLogs)k.Value);}
   return Once(key,q.Study,()=>{var x=LogsAny(q);long top;lock(gate)top=nodes.Max(n=>n.Top);if(x.Ok&&x.Complete&&x.To<=top-Safe)Keep(key,x,null,x.Stamp,200+x.Rows.Sum(l=>300+(l.Data??"").Length));return x;},copy);
  }
  ChainLogs LogsAny(LogRequest q){
   ChainLogs best=null;
   foreach(var n in nodes.Where(n=>n.Logs)){
    var r=new ChainLogs();var head=HeadOf(n,q.Study,q.Priority,r,2);if(head!=null){if(q.From>head.Number)Fail(r,AskIssue.NotYet,RpcCauses.Name(RpcCause.Behind));else if(n.Depth>0&&q.From<head.Number-n.Depth)Fail(r,AskIssue.Unsupported,"início fora do período que as fontes sem chave guardam");else LogsFrom(n,q,head,r);}
    r.Node=n.Host;if(r.Ok)return r;if(best==null||best.Issue==AskIssue.Unsupported&&r.Issue!=AskIssue.Busy)best=r;if(!TryNext(r.Issue)||q.Priority==StudyPriority.Background&&r.Issue==AskIssue.Busy)return r;
   }return best??Fail(new ChainLogs(),AskIssue.Unsupported,"nenhuma fonte sem chave responde eventos");
  }
  // Sizes that nodes use as the most rows of an answer. A list of exactly this size may have been cut without a warning.
  static readonly HashSet<int> Cuts=new HashSet<int>{1000,2000,5000,10000,20000};
  void LogsFrom(SpareNode n,LogRequest q,SpareHead head,ChainLogs r){
   long at=q.From,end=Math.Min(q.To,head.Number);int span=n.Span,tries=0;var rows=new List<ChainLog>();AskIssue stop=AskIssue.None;string why=q.To>end?"o fim do intervalo ainda não existe":null;
   for(int step=0;at<=end;step++){
    if(step>=LogSteps){why="parte do intervalo fica para outro pedido";break;}long to=Math.Min(end,at+span-1);var filter=new Dictionary<string,object>{{"address",q.Address},{"fromBlock",Hex(at)},{"toBlock",Hex(to)}};if(q.Topics!=null)filter["topics"]=q.Topics;
    var x=Send(n,q.Study,q.Priority,new[]{new ChainAsk{Method="eth_getLogs",Args=new object[]{filter}},BlockAsk(Hex(to))});RpcCause? cause=x.Reply==null?x.Cause:x.Reply.Errors.Where(e=>e!=null).Select(e=>(RpcCause?)e.Cause).FirstOrDefault();
    var last=x.Reply==null?null:PublicApi.SpareBlock(x.Reply.Values[1]);var found=x.Reply==null||cause!=null?null:PublicApi.SpareLogs(x.Reply.Values[0],q.Address,at,to);if(cause==null&&x.Reply!=null&&last==null)cause=RpcCause.Behind;if(found!=null&&Cuts.Contains(found.Count))cause=RpcCause.TooMany;
    if(cause==RpcCause.TooMany||cause==RpcCause.Range){if(to==at){stop=AskIssue.BadRequest;why="um só bloco passa do que a fonte entrega";break;}span=(int)Math.Max(1,(to-at+1)/(cause==RpcCause.Range?4:2));continue;}
    bool fork=last!=null&&found!=null&&found.Any(l=>l.Block==to&&l.Hash!=last.Hash);
    if(cause==RpcCause.Behind||fork){if(++tries>=Tries){stop=fork?AskIssue.Transient:AskIssue.NotYet;why=fork?"os servidores do nó discordam sobre o bloco":RpcCauses.Name(RpcCause.Behind);break;}Count(n,q.Study,m=>m.Repeated++);System.Threading.Thread.Sleep(Wait*tries);continue;}
    if(cause!=null||x.Reply==null){stop=x.Reply==null?x.Issue:IssueOf(cause.Value);why=x.Reply==null?x.Why:RpcCauses.Name(cause.Value);break;}if(found==null){stop=AskIssue.Transient;why="eventos em formato inesperado";break;}
    // Some nodes answer an empty list for a period that they no longer keep, instead of refusing it.
    if(found.Count==0&&to<head.Number-OldBlocks){stop=AskIssue.Unsupported;why="lista vazia de um período antigo não prova que nada aconteceu";break;}
    var stamp=StampOf(x.Reply,last.At,head);if(Future(stamp)){Failed(n);stop=AskIssue.Transient;why=FutureWhy(stamp);break;}
    rows.AddRange(found);r.Stamp=stamp;r.Block=to;at=to+1;tries=0;
   }
   if(!r.Block.HasValue){Fail(r,stop==AskIssue.None?AskIssue.Busy:stop,why);return;}r.Rows=rows.ToArray();r.From=q.From;r.To=r.Block.Value;r.Complete=r.To==q.To;r.Why=r.Complete?null:why;
  }
 }
}
