using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BNBIntelligence {
 // How the observation of the networks asks the internet. Every request goes through SpareWeb, which keeps a part of each source for each network and a reserve for the
 // agent. What is added here belongs to the networks: the limit of a day, the proof that a node is really of that network, and the counters of quality.
 // GeckoTerminal is not used on purpose: its free quota is a few requests a minute for the whole computer, and BNB Chain already needs it.

 // Waits = the request did not leave the computer (Off, Busy, or Limited before sending): nothing was learned about the source.
 public enum NetFault {None,Off,Busy,Limited,Timeout,Unreachable,Http,Malformed,WrongNetwork,Stale,Refused}
 public class NetResult {
  public NetFault Fault;public string Why,Source;public DateTime Asked,Received;public double Ms;public bool Sent=true; // times in UTC, clock of the computer
  public bool Ok{get{return Fault==NetFault.None;}}public bool Waits{get{return !Ok&&!Sent;}}
  public static string Name(NetFault f){switch(f){case NetFault.None:return "sem falha";case NetFault.Off:return "desligado";case NetFault.Busy:return "sem cota agora";case NetFault.Limited:return "limite da fonte";case NetFault.Timeout:return "tempo esgotado";case NetFault.Unreachable:return "fonte sem resposta";case NetFault.Http:return "erro HTTP";case NetFault.Malformed:return "resposta inválida";case NetFault.WrongNetwork:return "fonte de outra rede";case NetFault.Stale:return "fonte atrasada";default:return "consulta recusada";}}
  public static T Copy<T>(NetResult from,T to) where T:NetResult {to.Fault=from.Fault;to.Why=from.Why;to.Source=from.Source;to.Asked=from.Asked;to.Received=from.Received;to.Ms=from.Ms;to.Sent=from.Sent;return to;}
 }
 public sealed class NetJson:NetResult {public object Json;public double? CacheAge;}
 // Block and BlockAt = the block of the readings, when the source says it. Errors = the refusal of one question, beside its position.
 public sealed class NetValues:NetResult {public object[] Values=new object[0];public RpcException[] Errors=new RpcException[0];public long Block;public DateTime? BlockAt;public bool OnlyMethod;} // OnlyMethod = the node limited this question, and answers the others

 // One source of one network. The latency keeps the last 300 answers.
 public sealed class NetSource {
  public const int Samples=300;public readonly string Host;public int Asked,Good,Avoided,Row;public int Rests;public long Bytes;public readonly Dictionary<NetFault,int> Faults=new Dictionary<NetFault,int>();public readonly Queue<float> Latency=new Queue<float>();
  public string LastFault;public DateTime LastFaultAt,LastGood;public double ProvedAt=double.NegativeInfinity,Until=double.NegativeInfinity,RestAt=double.NegativeInfinity;public string Rest;public NetFault RestFor;
  public NetSource(string host){Host=host;}
 }
 // A public node without a key. Batch = the most questions that it accepts in one request. Logs = blocks in one question about events, 0 = not asked. PerMinute = requests. Operator = who runs
 // it: two addresses of the same one never confirm each other. Items = the most accounts in one question, 0 = no limit that we know. Own = the node of the person, whose address is never written, shown or exported.
 public sealed class NetNode {
  public readonly string Url,Host,Name,Operator;public readonly int Batch,Logs,PerMinute,Items;public readonly bool Own;
  public NetNode(string name,string url,int batch,int logs,int perMinute,string by=null,int items=0,bool own=false){Name=name;Url=url;Host=new Uri(url).Host;Batch=batch;Logs=logs;PerMinute=perMinute;Operator=by;Items=items;Own=own;}
  public string Label{get{return Own?OwnNode.Label:Host;}}
  internal bool Fits(ChainAsk[] asks){return Items==0||asks.All(a=>!(a.Args??new object[0]).OfType<string[]>().Any(x=>x.Length>Items));}
 }
 // What one answer says about the moment of the node: its newest block and the hour of it. At = null when the answer does not have it. Flaw = the answer has the right envelope and nothing that can be read: the next node is asked.
 public sealed class NetStand {public long Height;public DateTime? At;public string Flaw;}

 // The access of one network. Its methods wait for the internet: never call them in the thread of the window.
 public sealed class NetAccess {
  public const int PerDay=6000,ProofSeconds=600,Failures=4,RestSeconds=300,WrongSeconds=3600,LateSeconds=120;public const string DexHost="api.dexscreener.com";
  public readonly ChainInfo Chain;public readonly string Study;readonly NetNode[] nodes;readonly Func<double> clock;readonly Func<DateTime> utc;readonly object gate=new object();readonly Dictionary<string,NetSource> sources=new Dictionary<string,NetSource>(StringComparer.Ordinal);
  static readonly Stopwatch since=Stopwatch.StartNew();public static readonly Func<double> Mono=()=>since.Elapsed.TotalSeconds; // one counter for everybody, because what is known about a node is shared
  // Exit = this access belongs to the open positions: it goes first, has no limit of the day and rests little. DayLimit and Rest are only changed by who creates the access.
  public bool Exit;public int DayLimit=PerDay,Rest=RestSeconds;public volatile string Stopped;public DateTime Day=DateTime.MinValue;public int Today;
  public NetAccess(ChainInfo chain,string study,NetNode[] nodes,Func<double> clock=null,Func<DateTime> utc=null){
   Chain=chain;Study=study;this.utc=utc??(()=>DateTime.UtcNow);this.nodes=nodes;this.clock=clock??Mono;Source(DexHost);
   foreach(var n in nodes){Source(n.Host);SpareWeb.Register(new WebSource{Host=n.Host,Name=n.Name,PerMinute=n.PerMinute,Reserve=0,Networks=new[]{chain.Id},Operator=n.Operator,Node=true});}
  }
  // The node of the person goes first. An access that was created without nodes does not use it.
  public NetNode[] Nodes{get{var own=nodes.Length==0?null:OwnNode.Of(Chain.Id);return own==null?nodes:new[]{own}.Concat(nodes).ToArray();}}
  NetSource Source(string host){lock(gate){NetSource s;if(!sources.TryGetValue(host,out s))sources[host]=s=new NetSource(host);return s;}}
  // A copy, because the window reads it while the network is being asked.
  public T View<T>(Func<NetSource[],T> read){lock(gate)return read(sources.Values.ToArray());}

  // The text of one answer, or why there is none.
  WebAnswer Send(NetSource s,string url,string body,StudyPriority p,NetResult to,string methods=null){
   to.Source=s.Host;string no=null;lock(gate){var day=utc().Date;if(day>Day){Day=day;Today=0;}if(Stopped!=null){to.Fault=NetFault.Off;no=Stopped;}else if(!Exit&&Today>=DayLimit){to.Fault=NetFault.Busy;no="limite diário desta rede";}else if(clock()<s.Until){to.Fault=s.RestFor;no=s.Rest;}if(no!=null)s.Avoided++;}
   if(no!=null){to.Why=no;to.Sent=false;to.Asked=to.Received=DateTime.UtcNow;return null;}
   WebAnswer a;try{a=SpareWeb.Now.Ask(new WebAsk{Study=Study,Chain=Chain.Id,Url=url,Body=body,Methods=methods,Priority=Exit?StudyPriority.Position:p,Exit=Exit});}catch(Exception e){var now=DateTime.UtcNow;a=new WebAnswer{Issue=AskIssue.Transient,Why="sem resposta: "+e.GetType().Name,AskedAt=now,ReceivedAt=now};}
   to.Asked=a.AskedAt;to.Received=a.ReceivedAt;to.Ms=a.LatencyMs;to.Why=a.Why;
   to.Sent=a.Ok||a.Status>0||a.Issue==AskIssue.Transient;to.Fault=a.Ok?NetFault.None:!to.Sent?a.Issue==AskIssue.Off?NetFault.Off:a.Issue==AskIssue.Limited?NetFault.Limited:a.Issue==AskIssue.BadRequest?NetFault.Refused:NetFault.Busy:a.Issue==AskIssue.Limited?NetFault.Limited:a.Status>0?NetFault.Http:a.Why=="tempo esgotado"?NetFault.Timeout:NetFault.Unreachable;
   lock(gate){if(to.Sent)Today++;else s.Avoided++;}return a;
  }
  // What the source did with one request that was sent. SpareWeb already pauses after a limit or a cut; here are the answers that arrive whole and are useless.
  // only = the source limited one kind of question: it goes on serving for the others.
  void Record(NetSource s,NetResult r,int bytes,bool only=false){
   if(!r.Sent)return;lock(gate){
    s.Asked++;s.Bytes+=bytes;if(r.Ok){s.Good++;s.Row=s.Rests=0;s.LastGood=r.Received;s.Latency.Enqueue((float)r.Ms);while(s.Latency.Count>NetSource.Samples)s.Latency.Dequeue();return;}
    int n;s.Faults.TryGetValue(r.Fault,out n);s.Faults[r.Fault]=n+1;s.LastFault=r.Why;s.LastFaultAt=r.Received;double rest=0;
    if(r.Fault==NetFault.WrongNetwork)rest=WrongSeconds;else if(only){}else if(r.Fault==NetFault.Limited){if(bytes>0)rest=Longer(s);}else if(++s.Row>=Failures){s.Row=0;rest=Spread(Rest);}
    if(r.Fault!=NetFault.Refused)s.ProvedAt=double.NegativeInfinity;if(rest>0){s.RestAt=clock();s.Until=s.RestAt+rest;s.RestFor=r.Fault;s.Rest=NetResult.Name(r.Fault)+": espera de "+(rest<60?Math.Round(rest)+" s":Math.Round(rest/60)+" min");}
   }
   DiagnosticsLog.Write("redes_falhas","rede,fonte,falha,detalhe",Chain.Id,s.Host,NetResult.Name(r.Fault),r.Why);
  }
  // After limits in a row each rest is twice the last one, up to an hour. A source that only fell is tried again at the same pace, or it would be missed long after it came back. The rests of the exits stay short, because nobody else watches a position.
  double Longer(NetSource s){return Spread(Exit?Rest:Math.Min(WrongSeconds,Rest*Math.Pow(2,Math.Min(6,s.Rests++))));}static double Spread(double rest){var web=SpareWeb.Now as SpareWeb;return web==null?rest:web.Spread(rest);}
  public NetJson Dex(string path,StudyPriority p=StudyPriority.Normal){
   var s=Source(DexHost);var r=new NetJson();var a=Send(s,"https://"+DexHost+path,null,p,r);if(a==null)return r;
   if(r.Ok){r.CacheAge=a.CacheAge;r.Json=SpareWeb.Json(a.Text);if(r.Json==null){r.Fault=NetFault.Malformed;r.Why="a resposta não é JSON";}}Record(s,r,a.Text==null?0:a.Text.Length);return r;
  }
  // How many accounts to ask in one question now. All of them while a node that answers takes them; with only the smaller nodes left, what the largest of these takes.
  public int Room(string method,int size){
   var all=Nodes;var board=NodeBoard.Now;double now=clock();var good=all.Where(n=>board.Answers(Chain.Id,n,method,now)).ToArray();if(all.Length==0||good.Any(n=>n.Items==0||n.Items>=size))return size;
   if(good.Length==0)good=all.Where(n=>n.Items>0).ToArray();return good.Length==0?size:Math.Min(size,good.Max(n=>n.Items));
  }
  static string ProofMethod(ChainInfo c){return c.Form==AddressForm.Solana?"getGenesisHash":"eth_chainId";}
  // Several questions to one node, in the pieces that it accepts. The network is proved in the first request, each ten minutes and after any failure; before the proof
  // nothing that the node says is used. When a node cannot answer, the next one is asked from the beginning, so one reading never mixes two of them.
  // The order comes from NodeBoard. from = the node of the reading that this one continues: it goes first. stand = reads the moment of the node in the answer, and a late node gives its place to the next one.
  public NetValues Ask(ChainAsk[] asks,bool logs=false,string from=null,Func<NetValues,NetStand> stand=null){
   NetValues last=null,partial=null;string what=NodeBoard.MethodsOf(asks);var board=NodeBoard.Now;
   foreach(var n in board.Order(Chain.Id,Nodes.Where(n=>(!logs||n.Logs>0)&&n.Fits(asks)).ToArray(),what,clock(),Exit,from)){
    var r=AskNode(n,asks,what,stand,board);board.Told(Chain.Id,n,r,clock(),utc());if(r.Ok||r.Fault==NetFault.Off){if(r.Ok&&r.Errors.Any(NodeBoard.Denies)){board.Deny(Chain.Id,n,what,clock());if(partial==null)partial=r;continue;}return r;}if(last==null||r.Sent)last=r;
   }
   // Nobody offers that question. The answer that came says it, beside the ones that were answered.
   if(partial!=null)return partial;return last??new NetValues{Fault=NetFault.Refused,Sent=false,Why="nenhuma fonte gratuita responde esta consulta",Received=DateTime.UtcNow};
  }
  // A reading of several steps found out at the end that the node is late.
  public void Late(string label,string why){var n=Nodes.FirstOrDefault(x=>x.Label==label);if(n!=null)NodeBoard.Now.Told(Chain.Id,n,new NetValues{Fault=NetFault.Stale,Why=why,Received=utc()},clock(),utc());}
  NetValues AskNode(NetNode n,ChainAsk[] asks,string what,Func<NetValues,NetStand> stand,NodeBoard board){
   // Another turn of the program already had an answer from this node after the rest began: it came back. What was a limit or another network is waited until the end.
   var s=Source(n.Label);bool prove;double heard=board.Heard(Chain.Id,n);lock(gate)if(s.RestFor!=NetFault.Limited&&s.RestFor!=NetFault.WrongNetwork&&clock()<s.Until&&heard>s.RestAt)s.Until=double.NegativeInfinity;lock(gate)prove=!(clock()-s.ProvedAt<=ProofSeconds);var all=prove?new[]{new ChainAsk{Method=ProofMethod(Chain)}}.Concat(asks).ToArray():asks;
   var r=new NetValues{Source=n.Label};var values=new List<object>();var errors=new List<RpcException>();
   for(int i=0;i<all.Length;i+=n.Batch){
    var part=new NetValues();var ask=all.Skip(i).Take(n.Batch).ToArray();string methods=NodeBoard.MethodsOf(ask.Where(x=>asks.Contains(x)));if(methods=="")methods=ProofMethod(Chain);var a=Send(s,n.Url,PublicApi.NetBody(ask),StudyPriority.Normal,part,methods);bool only=a!=null&&a.OnlyMethod;
    if(part.Ok)PublicApi.NetParts(a.Text,ask.Length,part);if(!part.Ok&&a!=null&&a.Ok&&part.Fault==NetFault.Limited&&a.Text!=null&&a.Text.IndexOf("specific RPC call",StringComparison.OrdinalIgnoreCase)>=0){only=true;board.Deny(Chain.Id,n,what,clock(),60);}
    if(part.Ok&&prove&&i==0){string say=part.Values[0] as string;if(say==null){part.Fault=NetFault.Malformed;part.Why="a fonte não confirmou a rede";}else if(!string.Equals(say,Chain.Proof,Chain.Form==AddressForm.Evm?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal)){part.Fault=NetFault.WrongNetwork;part.Why="a fonte responde por outra rede";}else lock(gate)s.ProvedAt=clock();}
    Record(s,part,a==null||a.Text==null?0:a.Text.Length,only);if(i==0)r.Asked=part.Asked;r.Received=part.Received;r.Ms+=part.Ms;if(!part.Ok){r.Fault=part.Fault;r.Why=part.Why;r.Sent=part.Sent;r.OnlyMethod=only;return r;}values.AddRange(part.Values);errors.AddRange(part.Errors);
   }
   r.Values=values.Skip(prove?1:0).ToArray();r.Errors=errors.Skip(prove?1:0).ToArray();var at=stand==null?null:stand(r);string late=at==null?null:at.Flaw??board.LateBy(Chain,n,at,r.Received+WorldClock.Shift,clock(),LateSeconds);
   if(late!=null){r.Fault=at.Flaw!=null?NetFault.Malformed:NetFault.Stale;r.Why=late;lock(gate){int k;s.Faults.TryGetValue(r.Fault,out k);s.Faults[r.Fault]=k+1;s.LastFault=late;s.LastFaultAt=r.Received;}DiagnosticsLog.Write("redes_falhas","rede,fonte,falha,detalhe",Chain.Id,s.Host,NetResult.Name(r.Fault),late);}return r;
  }
 }
 public static partial class PublicApi {
  internal static string NetBody(ChainAsk[] asks){return Serializer().Serialize(asks.Select((a,i)=>new ReadRequest{id=i+1,method=a.Method,@params=a.Args??new object[0]}).ToArray());}
  // One answer for each question, or the whole request is refused: an answer with a part missing would move the values to the wrong question.
  internal static void NetParts(string text,int count,NetValues to){
   var j=SpareWeb.Json(text);Action<NetFault,string> no=(f,why)=>{to.Fault=f;to.Why=why;};if(j==null){no(NetFault.Malformed,"a resposta não é JSON");return;}
   Func<object,RpcException> bad=e=>RpcException.Of(I(e,"code"),e as string??S(e,"message"));var whole=V(j,"error");if(whole!=null){var e=bad(whole);no(e.Cause==RpcCause.Limit?NetFault.Limited:NetFault.Refused,RpcCauses.Name(e.Cause));return;}
   var values=new object[count];var errors=new RpcException[count];var ids=new HashSet<int>();foreach(var row in A(j)){var id=I(row,"id");if(!id.HasValue||id<1||id>count||!ids.Add(id.Value)){no(NetFault.Malformed,"resposta com identificador inválido");return;}var e=V(row,"error");if(e!=null)errors[id.Value-1]=bad(e);else values[id.Value-1]=V(row,"result");}
   if(ids.Count!=count){no(NetFault.Malformed,"resposta incompleta");return;}if(errors.Any(e=>e!=null&&e.Cause==RpcCause.Limit)){no(NetFault.Limited,RpcCauses.Name(RpcCause.Limit));return;}to.Values=values;to.Errors=errors;
  }
 }
}
