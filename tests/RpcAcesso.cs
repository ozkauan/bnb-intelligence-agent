using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Nodes that fail in the ways that public nodes of BSC were seen to fail. Every address, block and value is fictitious.
 sealed class FakeNodes {
  public long Head=100000,Keeps=10000;public int MaxRows=100000,MaxSpan=100000,Ms,Cut;public bool OldEmpty,NoDate,Fork;public double AheadSeconds,StoppedSeconds;
  public readonly Dictionary<string,string> Chain=new Dictionary<string,string>(); // the network that a host says; "" = it refuses the question, "null" = no content
  public readonly Dictionary<string,double> Off=new Dictionary<string,double>(); // seconds added to the time of the blocks of one host
  public readonly Dictionary<string,long> Lag=new Dictionary<string,long>();public readonly Dictionary<string,Queue<string>> Next=new Dictionary<string,Queue<string>>(); // Next = what the host does with its next requests
  public readonly List<string> Asked=new List<string>();public readonly List<ChainLog> Events=new List<ChainLog>();public int Calls;public int Together,Most;public Func<string,object[],string> Value=(m,a)=>"\"0x01\"";
  readonly JavaScriptSerializer js=new JavaScriptSerializer();
  public static string H(long n){return "0x"+n.ToString("x");}
  public string Hash(long n,bool fork){return "0x"+(fork?"f":"b")+n.ToString("x").PadLeft(63,'0');}
  public DateTime At(long n){return DateTime.UtcNow.AddSeconds(AheadSeconds-StoppedSeconds-(Head-n)*.45);}
  public void Then(string host,params string[] what){lock(Asked){Queue<string> q;if(!Next.TryGetValue(host,out q))Next[host]=q=new Queue<string>();foreach(var w in what)q.Enqueue(w);}}
  public int Count(string host){lock(Asked)return Asked.Count(a=>a.StartsWith(host,StringComparison.Ordinal));}
  static string Err(object id,int code,string text){return "{\"jsonrpc\":\"2.0\",\"id\":"+id+",\"error\":{\"code\":"+code+",\"message\":\""+text+"\"}}";}
  public string Reply(string host,string sent,HttpListenerResponse r){
   string way=null;var calls=((object[])js.DeserializeObject(sent)).Cast<Dictionary<string,object>>().ToArray();lock(Asked){Asked.Add(host+" "+string.Join(",",calls.Select(c=>c["method"])));Calls+=calls.Length;Together++;Most=Math.Max(Most,Together);Queue<string> q;string key=Next.Keys.FirstOrDefault(host.Contains);if(key!=null&&(q=Next[key]).Count>0)way=q.Dequeue();}
   try{
    if(Ms>0)Thread.Sleep(Ms);if(NoDate)r.Headers["Date"]="";
    if(way=="cai"){r.Abort();return "";}if(way=="503"){r.StatusCode=503;return "fora";}if(way=="429"){r.StatusCode=429;return "{}";}if(way=="espera"){r.StatusCode=429;r.AddHeader("Retry-After","900");return "{}";}if(way=="lixo")return "[{\"id\":1,";if(way=="faltando")return "["+Err(1,-32000,"x")+"]";if(way=="enorme")return "[\""+new string('x',PublicApi.SpareBytes+10)+"\"]";
    if(way=="403"){r.StatusCode=403;return "{\"jsonrpc\":\"2.0\",\"id\":null,\"error\":{\"code\":-32602,\"message\":\"Archive requests require a personal token\"}}";}
    if(way!=null&&way.StartsWith("tudo:")){var p=way.Split(new[]{':'},3);return "["+string.Join(",",calls.Select(c=>Err(c["id"],int.Parse(p[1]),p[2])))+"]";}
    long lag;string known=Lag.Keys.FirstOrDefault(host.Contains);lag=known==null?0:Lag[known];if(way=="atras")lag+=50;long head=Head-lag;
    return "["+string.Join(",",calls.Select(c=>One(c,head,way,host)))+"]";
   }finally{lock(Asked)Together--;}
  }
  string One(Dictionary<string,object> c,long head,string way,string host){
   string m=(string)c["method"];var a=(object[])c["params"];object id=c["id"];Func<object,long> num=x=>(string)x=="latest"?head:Convert.ToInt64(((string)x).Substring(2),16);Func<string,string> ok=v=>"{\"id\":"+id+",\"result\":"+v+"}";
   if(m=="eth_chainId"){string who=Chain.Keys.FirstOrDefault(host.Contains),net=way=="outra rede"?"0x1":who==null?"0x38":Chain[who];return net==""?Err(id,-32601,"the method eth_chainId does not exist/is not available"):ok(net=="null"?net:"\""+net+"\"");}
   if(m=="eth_getBlockByNumber"){long n=num(a[0]);string off=Off.Keys.FirstOrDefault(host.Contains);return ok(n>head?"null":"{\"number\":\""+H(n)+"\",\"hash\":\""+Hash(n,way=="bifurca")+"\",\"parentHash\":\""+Hash(n-1,false)+"\",\"timestamp\":\""+H((long)(At(n).AddSeconds(off==null?0:Off[off])-new DateTime(1970,1,1)).TotalSeconds)+"\"}");}
   if(m=="eth_getLogs"){
    var f=(Dictionary<string,object>)a[0];long from=num(f["fromBlock"]),to=num(f["toBlock"]);if(to>head)return Err(id,-32602,"block range extends beyond current head block");if(from<head-Keeps)return OldEmpty?ok("[]"):Err(id,-32602,"Archive requests require a personal token");if(to-from+1>MaxSpan)return Err(id,-32005,"block range limit exceeded");
    var rows=Events.Where(e=>e.Block>=from&&e.Block<=to).ToArray();if(rows.Length>MaxRows)return Err(id,-32602,"query exceeds max results "+MaxRows);if(Cut>0)rows=rows.Take(Cut).ToArray();
    return ok("["+string.Join(",",rows.Select(e=>"{\"address\":\""+e.Address+"\",\"data\":\"0x\",\"topics\":[\"0x"+new string('1',64)+"\"],\"blockNumber\":\""+H(e.Block)+"\",\"blockHash\":\""+Hash(e.Block,false)+"\",\"logIndex\":\""+H(e.Index)+"\",\"transactionHash\":\"0x"+new string('c',64)+"\""+(e.Data=="removido"?",\"removed\":true":"")+"}"))+"]");}
   if(m=="eth_getTransactionReceipt"||m=="eth_getTransactionByHash")return ok(((string)a[0]).EndsWith("0")?"null":"{\"hash\":\""+a[0]+"\"}");
   long at=num(a[a.Length-1]);if(at>head)return Err(id,-32001,"block not found");if(at<head-128)return Err(id,-32000,"missing trie node "+new string('a',64));string say=Value(m,a);return say.StartsWith("erro:")?Err(id,int.Parse(say.Split(':')[1]),say.Split(':')[2]):ok(say);
  }
 }
 public partial class MainForm {
  static partial void AccessTests(Dictionary<string,Action> to,FakeNet net){
   to["rpc causas"]=RpcCausesTest;to["rpc agente"]=()=>RpcAgent(net);to["rpc cota"]=RpcBudget;to["rpc pedido inteiro"]=()=>RpcWhole(net);to["rpc rede"]=()=>RpcChain(net);to["rpc leitura"]=()=>RpcRead(net);to["rpc eventos"]=()=>RpcLogs(net);to["rpc falhas"]=()=>RpcFaults(net);to["rpc isolamento"]=()=>RpcApart(net);HoursTests(to,net);QualityTests(to,net);
  }
  // ---- Why a node refused
  static void RpcCausesTest(){
   var cases=new[]{Tuple.Create(-32602,"block range extends beyond current head block",RpcCause.Behind),Tuple.Create(-32602,"Archive requests require a personal token",RpcCause.Archive),Tuple.Create(-32602,"query exceeds max results 20000, retry with the range 1-2",RpcCause.TooMany),Tuple.Create(-32602,"exceed maximum block range: 5000",RpcCause.Range),Tuple.Create(-32005,"limit exceeded",RpcCause.Limit),
    Tuple.Create(-32602,"invalid argument 0: hex string has length 38, want 40",RpcCause.Invalid),Tuple.Create(-32602,"invalid block range params",RpcCause.Invalid),Tuple.Create(-32602,"Request blocked",RpcCause.Invalid),Tuple.Create(-32701,"Please specify an address in your request",RpcCause.Invalid),Tuple.Create(-32602,"",RpcCause.Unclear),Tuple.Create(-32602,"Invalid params",RpcCause.Unclear),
    Tuple.Create(-32001,"block not found",RpcCause.Behind),Tuple.Create(-32001,"Resource not found",RpcCause.Behind),Tuple.Create(-32001,"rate limit exceeded",RpcCause.Limit),Tuple.Create(-32000,"header not found",RpcCause.Behind),Tuple.Create(-32000,"missing trie node abc (path ) state 0x1 is not available",RpcCause.Archive),Tuple.Create(4444,"pruned history unavailable",RpcCause.Archive),
    Tuple.Create(3,"execution reverted",RpcCause.Reverted),Tuple.Create(-32601,"the method eth_x does not exist/is not available",RpcCause.Invalid),Tuple.Create(-32000,"required historical state unavailable (reexec=128)",RpcCause.Archive),Tuple.Create(-32005,"block range limit exceeded",RpcCause.Range),Tuple.Create(-32603,"internal error",RpcCause.Other),Tuple.Create(-32008,"Response is too big",RpcCause.TooMany)};
   foreach(var c in cases)Check(RpcCauses.Of(c.Item1,c.Item2)==c.Item3,"causa de "+c.Item1+" "+c.Item2+": "+RpcCauses.Of(c.Item1,c.Item2));
   // The rule of build 526, written again here: what was not repeated still is not, and what stopped being repeated is only what would be refused again.
   foreach(var c in cases){var e=RpcException.Of(c.Item1,c.Item2);bool old=e.Code==-32602||System.Text.RegularExpressions.Regex.IsMatch(e.Text,"header not found|unknown block|block not found|beyond (current )?head|not (yet )?available",System.Text.RegularExpressions.RegexOptions.IgnoreCase);Check(e.Behind==(old&&(!RpcCauses.Permanent(e.Cause)||RpcCauses.MayPass(e.Text))),"repeticao de "+c.Item2+" "+e.Behind);}
   // Refusals that go away by themselves, in the words of the nodes of BSC and Ethereum (geth, erigon, reth, nethermind, besu and the public services). With any code, they are repeated exactly as in build 526.
   foreach(var text in new[]{"","Invalid params","invalid params","header not found","header for hash not found","unknown block","Unknown block","block not found","Block not found: 0x10","block range extends beyond current head block","fromBlock is beyond head","block is beyond current head","requested block is not yet available","the block is not available","block not available yet","cannot query unfinalized data","after last accepted block","no state available for block 0x10","state for block 0x10 is not available","missing trie node aa (path ) state 0x1 is not available, not found","invalid block range params","Request blocked",
    "Block with such an ID is pending","One of the blocks specified in filter (fromBlock, toBlock or blockHash) cannot be found.","Resource not found","request timed out","execution aborted (timeout = 5s)","query timeout exceeded","internal error","Internal server error","service temporarily unavailable","upstream connect error","no available server","node is syncing","try again later","rate limit exceeded","limit exceeded","too many requests","daily request count exceeded, request rate limited","capacity exceeded"})
    foreach(int code in new[]{-32602,-32001,-32000,-32603,-32005,-32016}){var e=RpcException.Of(code,text);bool old=code==-32602||System.Text.RegularExpressions.Regex.IsMatch(e.Text,"header not found|unknown block|block not found|beyond (current )?head|not (yet )?available",System.Text.RegularExpressions.RegexOptions.IgnoreCase);Check(e.Behind==old&&(!RpcCauses.Permanent(e.Cause)||RpcCauses.MayPass(e.Text)),"recusa temporaria "+code+" \""+text+"\" continua como na 526: "+e.Cause);}
   Check(RpcException.Of(-32602,"").Behind&&RpcException.Of(-32602,"Invalid params").Behind,"recusa sem explicacao continua sendo repetida");
  }
  // ---- The agent receives the same readings as in build 526
  static void RpcAgent(FakeNet net){
   net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});PublicApi.ResetLimits();int wait=PublicApi.BehindWait;PublicApi.BehindWait=1;string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"logs"));
   try{
    Func<Token> ask=()=>PublicApi.Investigate(new Token{Address=CA,Pair=PoolA,Dex=Dex});net.Logs="[]";
    foreach(var c in new[]{Tuple.Create("block range extends beyond current head block",3),Tuple.Create("",3),Tuple.Create("query exceeds max results 20000",1),Tuple.Create("Archive requests require a personal token",1),Tuple.Create("invalid argument 0: odd length",1)}){
     PublicApi.ResetLimits();net.Refusals=99;net.RefusalText=c.Item1;var t=ask();Check(99-net.Refusals==c.Item2&&!t.RecentChain&&!t.TransferEvents.HasValue&&t.ChainEvidence.StartsWith("RPC sem dados: RPC recusou a consulta (-32602)"),"recusa definitiva: mesma leitura desconhecida, com "+c.Item2+" consultas: "+(99-net.Refusals)+" "+t.ChainEvidence);
    }
    net.Refusals=0;net.Logs=null;net.RefusalText="block range extends beyond current head block";
    // One part of the batch has no block: the engine still sees "no hour", as before. The strict way, that nothing turns on, repeats the batch.
    net.Reserve=0;Check(PublicApi.PoolReserve(Quote(PoolA,1)).Empty==true,"pool vazio provado");
    net.NoBlock=1;var p=PublicApi.PoolReserve(Quote(PoolA,1));Check(!PublicApi.StrictBlocks&&p.Empty==true,"o segundo e o terceiro no provam sozinhos, como na 526: "+p.Issue);net.NoBlock=99;p=PublicApi.PoolReserve(Quote(PoolA,1));Check(!p.Empty.HasValue&&p.Issue.Contains("bloco sem hora")&&net.NoBlock==96,"sem bloco, uma tentativa por no: "+p.Issue+" "+net.NoBlock);
    PublicApi.StrictBlocks=true;net.NoBlock=2;p=PublicApi.PoolReserve(Quote(PoolA,1));Check(p.Empty==true&&net.NoBlock==0,"modo rigoroso: o lote inteiro e repetido");net.NoBlock=99;p=PublicApi.PoolReserve(Quote(PoolA,1));Check(!p.Empty.HasValue&&net.NoBlock==90,"modo rigoroso: tres tentativas por no, e o resultado continua desconhecido "+net.NoBlock);PublicApi.StrictBlocks=false;net.NoBlock=0;
    DiagnosticsLog.Close();var rows=Directory.GetFiles(Path.Combine(dir,"logs"),"rpc_issues.csv",SearchOption.AllDirectories).SelectMany(File.ReadAllLines).ToArray();Check(rows[0].EndsWith("aceita_nova_tentativa,causa,http")&&rows.Any(x=>x.Contains("resposta grande demais")&&x.Contains("\"False\""))&&rows.Any(x=>x.Contains("eth_getBlockByNumber")&&x.Contains("bloco ainda indisponivel")),"cada recusa diz a causa");
   }finally{PublicApi.StrictBlocks=false;PublicApi.BehindWait=wait;net.NoBlock=0;net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();DiagnosticsLog.Close();}Directory.Delete(dir,true);
  }
  // ---- Pace, pause and recovery, with a clock that is only a number
  static void RpcBudget(){
   var b=new SpareBudget(35);double t=0;Check(b.Refusal(t,20,StudyPriority.Emergency)==null&&b.Refusal(t,20,StudyPriority.Background)==null,"comeca com folga");
   int sent=0;for(;t<60;t+=.5)while(b.Refusal(t,1,StudyPriority.Emergency)==null){b.Take(t,1);sent++;}Check(sent>=SpareBudget.Burst&&sent<=SpareBudget.Burst+SpareBudget.Start,"primeiro minuto limitado: "+sent);
   Check(b.Refusal(t,1,StudyPriority.Background)!=null,"sem folga, o que e menos urgente espera");t+=60;Check(b.Refusal(t,5,StudyPriority.Emergency)==null&&b.Refusal(t,5,StudyPriority.Background)!=null,"a parte da emergencia fica guardada");
   // A long clean run: the pace grows and one minute never passes the limit of the node.
   var times=new List<double>();for(double end=t+1200;t<end;t+=1){while(b.Refusal(t,1,StudyPriority.Emergency)==null){b.Take(t,1);times.Add(t);}b.Good(t);}int worst=times.Max(x=>times.Count(y=>y>x-60&&y<=x));Check(b.Rate==35&&worst<=60,"ritmo cresce ate o maximo e um minuto nunca passa de 60: "+worst);
   b.Limited(t,0);Check(b.Paused(t+299)&&!b.Paused(t+301)&&b.Rate==SpareBudget.Floor&&b.Refusal(t+1,1,StudyPriority.Emergency)!=null,"limite recebido: cinco minutos sem consultas, nem de emergencia");t+=301;b.Good(t);Check(b.Rate==10&&b.Refusal(t,1,StudyPriority.Emergency)==null,"volta devagar: "+b.Rate);
   b.Limited(t,99999);Check(!b.Paused(t+SpareBudget.MaxRest+1),"a pausa tem teto");t+=SpareBudget.MaxRest+1;for(int round=0;round<8;round++){for(int i=0;i<3;i++)b.Failed(t);double rest=b.Until-t;Check(rest==Math.Min(1800,60*Math.Pow(2,round)),"falhas seguidas: a pausa dobra ate meia hora "+rest);t=b.Until+1;}
   double room=b.Room(t);Check(b.Room(t-5000)==room,"um relogio que volta nao cria cota");
  }
  static SpareAccess Access(FakeNet net,FakeNodes nodes,Func<bool> on=null){SpareAccess.Wait=1;PublicApi.SpareTimeout=1500;net.Spare=nodes.Reply;return new SpareAccess(on??(()=>true));}
  static ChainAsk Balance(string who){return new ChainAsk{Method="eth_getBalance",Args=new object[]{who}};}
  // ---- Every node proves that it is BNB Chain before anything it says is used
  static void RpcChain(FakeNet net){
   string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"logs"));
   try{
    double t=0;FakeNodes f=null;Func<FakeNodes,SpareAccess> open=n=>{f=n;Access(net,n);return new SpareAccess(()=>true,null,()=>t);};Func<SpareAccess,long?,bool,ChainAnswer> read=(a,block,other)=>a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)},Block=block,Other=other});
    // The proof goes inside the first request, is remembered for ten minutes, and counts in the budget and in the day.
    var b=open(new FakeNodes());var r=read(b,null,false);Check(r.Ok&&f.Asked.Count==2&&f.Asked[0].EndsWith("eth_getBlockByNumber,eth_chainId")&&!f.Asked[1].Contains("eth_chainId")&&b.Today==4&&r.Values.Length==1&&(string)r.Values[0]=="0x01","a rede vai junto da primeira pergunta: "+string.Join(" / ",f.Asked)+" "+b.Today);
    for(t=10;t<=600;t+=59)Check(read(b,null,false).Ok,"leitura aos "+t);Check(f.Asked.Count(x=>x.Contains("eth_chainId"))==1,"dentro de dez minutos, a rede nao e perguntada de novo");t=620;Check(read(b,f.Head-1,false).Ok&&f.Asked.Last().Contains("eth_chainId"),"depois de dez minutos, e conferida de novo na propria leitura");
    f.Then("48.club","503");f.Then("pocket","503");t=630;read(b,f.Head-2,false);t=640;Check(read(b,f.Head-3,false).Ok&&f.Asked.Last().Contains("eth_chainId"),"depois de uma falha, tambem");
    // Another network: the block exists and has a good time, and nothing of it is accepted.
    foreach(var say in new[]{"0x1","0x61","0x3800","0x0"}){
     b=open(new FakeNodes());f.Chain["48.club"]=say;r=read(b,null,false);Check(r.Ok&&r.Node.Contains("pocket")&&f.Count("rpc-bsc.48.club")==1,"rede "+say+": a outra fonte do grupo responde "+r.Why);Check(b.Nodes[0].Wrong==say&&b.Nodes[0].Top==0&&b.Nodes[0].Head==null&&b.Nodes[0].Budget.Paused(t+3599)&&!b.Nodes[0].Budget.Paused(t+3601)&&b.Nodes[0].Budget.Why.Contains("outra rede ("+say+")"),"uma hora fora de uso: "+b.Nodes[0].Budget.Why);
     double was=t;t+=1800;read(b,null,false);Check(f.Count("rpc-bsc.48.club")==1,"nenhuma consulta durante a pausa");t=was+3601;f.Chain.Clear();r=read(b,null,false);Check(r.Ok&&r.Node.Contains("48.club")&&b.Nodes[0].Wrong==null,"volta quando prova a rede certa: "+r.Why);t+=1000;
    }
    b=open(new FakeNodes());f.Chain["48.club"]=f.Chain["pocket"]="0x1";r=read(b,null,false);Check(r.Issue==AskIssue.Transient&&r.Values.Length==0&&!r.Block.HasValue&&r.Stamp==null&&r.Why.Contains("outra rede"),"sem fonte da rede certa, desconhecido: "+r.Issue+" "+r.Why);
    foreach(long? block in new long?[]{null,100000}){b=open(new FakeNodes());f.Chain["blockmachine"]="0x1";r=read(b,block,true);Check(!r.Ok&&r.Values.Length==0&&b.Items==0,"a confirmacao independente nao vem de outra rede: "+r.Why);}
    // The events and the transactions do not pass by the newest block in every case.
    b=open(new FakeNodes());f.Chain["blockmachine"]="0x1";f.Events.Add(Event(f.Head-3));var log=b.Logs(new LogRequest{Study="x",Address=PoolA,From=f.Head-10,To=f.Head-5});Check(log.Ok&&log.Node.Contains("pocket"),"eventos so da rede certa: "+log.Why);f.Chain["pocket"]="0x1";b=open(f);log=b.Logs(new LogRequest{Study="x",Address=PoolA,From=f.Head-10,To=f.Head-5});Check(!log.Ok&&log.Rows.Length==0&&!log.Complete,"sem fonte certa, eventos desconhecidos, e nao vazios: "+log.Why);
    b=open(new FakeNodes());f.Chain["48.club"]=f.Chain["pocket"]="0x1";r=b.Read(new ChainRequest{Study="x",Asks=new[]{ChainAsk.Receipt("0x"+new string('c',64))}});Check(!r.Ok&&r.Values.Length==0&&b.Items==0,"recibo de outra rede nao vale: "+r.Why);
    // The node does not answer about the network: that is not an approval.
    foreach(var say in new[]{"","null","56","0x"}){b=open(new FakeNodes());f.Chain["48.club"]=say;r=read(b,null,false);Check(r.Ok&&r.Node.Contains("pocket")&&b.Nodes[0].Wrong==null&&b.Nodes[0].Head==null,"rede sem resposta ("+say+"): outra fonte");f.Chain["pocket"]=say;b=open(f);r=read(b,null,false);Check(r.Issue==AskIssue.Transient&&r.Why.Contains("não confirmou a rede")&&r.Values.Length==0,"e sozinha nao vale: "+r.Issue+" "+r.Why);}
    // A node that was right and changes: what was kept from it is thrown away, and what came from the others stays.
    b=open(new FakeNodes());Check(read(b,f.Head-4,false).Ok&&read(b,f.Head-4,true).Ok&&b.Logs(new LogRequest{Study="x",Address=PoolA,From=f.Head-30,To=f.Head-20}).Ok,"antes");int items=b.Items;f.Then("48.club","503");t+=5;read(b,f.Head-5,false);f.Chain["48.club"]="0x1";Check(read(b,f.Head-4,false).Node.Contains("48.club"),"ainda da memoria");r=read(b,f.Head-6,false);Check(r.Ok&&r.Node.Contains("pocket"),"mudou de rede");int asked=f.Asked.Count;r=read(b,f.Head-4,false);Check(r.Ok&&!r.Cached&&r.Node.Contains("pocket")&&f.Asked.Count==asked+1,"a memoria do no errado nao e usada: "+r.Node+" "+r.Cached);
    // Many threads, one node that is wrong: not one answer escapes.
    b=open(new FakeNodes{Ms=20});f.Chain["48.club"]="0x1";var all=new ChainAnswer[16];var threads=Enumerable.Range(0,16).Select(i=>new Thread(()=>all[i]=b.Read(new ChainRequest{Study="x"+i%4,Priority=StudyPriority.Emergency,Block=f.Head,Asks=new[]{Balance("0x"+(i+1).ToString("x").PadLeft(40,'0'))}}))).ToArray();foreach(var x in threads)x.Start();foreach(var x in threads)x.Join();Check(all.All(x=>!x.Ok||x.Node.Contains("pocket"))&&b.Items>=0,"nada do no errado, com varias leituras juntas");
    DiagnosticsLog.Close();var rows=Directory.GetFiles(Path.Combine(dir,"logs"),"cadeia_falhas.csv",SearchOption.AllDirectories).SelectMany(File.ReadAllLines).ToArray();Check(rows.Any(x=>x.Contains("eth_chainId")&&x.Contains("outra rede (0x61)")),"o registro diz a rede errada");
   }finally{net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;DiagnosticsLog.Close();}Directory.Delete(dir,true);
  }
  // A full reading, with the newest block and the largest number of questions, has to fit in a full budget for every priority. Without room, not even the block is asked.
  static void RpcWhole(FakeNet net){
   try{
    foreach(StudyPriority p in Enum.GetValues(typeof(StudyPriority)))foreach(int size in new[]{1,8,9,14,15,SpareAccess.MaxAsks}){
     var f=new FakeNodes();var a=Access(net,f);var q=new ChainRequest{Study="x",Priority=p,Asks=Enumerable.Range(1,size).Select(i=>Balance("0x"+i.ToString("x").PadLeft(40,'0'))).ToArray()};var x=a.Read(q);Check(x.Ok&&x.Values.Length==size,"cota cheia atende "+size+" perguntas com prioridade "+p+": "+x.Why);
     f=new FakeNodes();Access(net,f);a=new SpareAccess(()=>true,null,()=>5);foreach(var n in a.Nodes)n.Budget.Take(5,SpareBudget.Burst);x=a.Read(q);Check(!x.Ok&&x.Issue==AskIssue.Busy&&f.Calls==0&&a.Today==0,"sem vaga para a leitura inteira, nenhuma pergunta e gasta: "+f.Calls);
    }
    // The same question in a loop: with the pace of the start it is answered within three minutes, and refusals cost nothing.
    var b=new SpareBudget(35);double t=0;b.Refusal(t,1,StudyPriority.Emergency);b.Take(t,SpareBudget.Burst);while(b.Refusal(t,1,StudyPriority.Background,21)!=null&&t<600)t+=3;b.Take(t,1);Check(t<=105&&b.Refusal(t,21,StudyPriority.Background)==null,"o pedido grande de segundo plano chega a vez: "+t+" s");
   }finally{net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;}
  }
  static void RpcRead(FakeNet net){
   try{
    var f=new FakeNodes();bool on=false;var a=Access(net,f,()=>on);Func<ChainAsk[],long?,ChainAnswer> read=(asks,block)=>a.Read(new ChainRequest{Study="x",Asks=asks,Block=block});
    Check(read(new[]{Balance(CA)},null).Issue==AskIssue.Off&&a.Logs(new LogRequest{Study="x",Address=CA,From=1,To=2}).Issue==AskIssue.Off&&a.Refusal("x")!=null&&f.Asked.Count==0,"desligado: nenhuma consulta");on=true;Check(a.Refusal("x")==null,"ligado");
    var seen=new List<string>();f.Value=(m,p)=>{seen.Add((string)p[p.Length-1]);return m=="eth_call"?"erro:3:execution reverted":"\"0x05\"";};
    var r=read(new[]{Balance(CA),ChainAsk.Code(PoolA),ChainAsk.Call(CA,"0x8da5cb5b")},null);Check(r.Ok&&!r.Cached&&r.Block==f.Head&&(string)r.Values[0]=="0x05"&&r.Values[2]==null&&r.Why.Contains("pergunta 3: o contrato recusou")&&seen.Count==3&&seen.All(b=>b==FakeNodes.H(f.Head))&&r.Node.Contains("48.club"),"as perguntas do pedido usam o mesmo bloco: "+r.Issue+" "+r.Why);
    Check(r.Stamp.BlockAt.Value.Kind==DateTimeKind.Utc&&r.Stamp.ReceivedAt>=r.Stamp.AskedAt&&r.Stamp.Age>=-1&&r.Stamp.Age<5&&r.Stamp.LatencyMs>0,"horas da leitura "+r.Stamp.Age);
    int n=f.Asked.Count;r=read(new[]{Balance(CA)},f.Head);Check(r.Ok&&r.Cached&&f.Asked.Count==n&&(string)r.Values[0]=="0x05","a mesma pergunta sobre o mesmo bloco sai da memoria");r=read(new[]{Balance(CA)},f.Head-1);Check(r.Ok&&!r.Cached&&f.Asked.Count==n+1,"outro bloco e outra pergunta");
    // The first server of the group is behind the one that gave the newest number.
    f.Head+=50;Thread.Sleep(20);a=Access(net,f);f.Then("48.club",null,"atras","atras");r=read(new[]{Balance(CA)},null);Check(r.Ok&&r.Block==f.Head&&f.Count("rpc-bsc.48.club")>=4,"servidor atrasado do mesmo grupo: a pergunta e repetida e continua no mesmo bloco");
    a=Access(net,f);f.Then("48.club",null,"atras","atras","atras");n=f.Count("bsc.api.pocket");r=read(new[]{Balance(CA)},null);Check(r.Ok&&r.Node.Contains("pocket")&&f.Count("bsc.api.pocket")>n,"depois de tres tentativas, outra fonte do mesmo grupo de operadores");
    r=read(new[]{Balance(CA)},f.Head+500);Check(r.Issue==AskIssue.NotYet&&r.Values.Length==0,"bloco que ainda nao existe: "+r.Issue);r=read(new[]{Balance(CA)},f.Head-5000);Check(r.Issue==AskIssue.Unsupported,"estado antigo que os nos nao guardam: "+r.Issue+" "+r.Why);
    a=Access(net,f);f.Then("48.club",null,"bifurca","bifurca","bifurca");f.Then("pocket","503");r=read(new[]{Balance(CA)},null);Check(!r.Ok||r.Block==f.Head,"blocos diferentes com o mesmo numero nao se misturam: "+r.Issue);
    // Independent confirmation, transactions and what no free node offers.
    a=Access(net,f);r=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)},Other=true});Check(r.Ok&&r.Node.Contains("blockmachine"),"confirmacao por outro operador: "+r.Node);f.Then("blockmachine","503","503");a=Access(net,f);Check(!a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(PoolA)},Other=true}).Ok,"sem o outro operador, nao ha confirmacao, e o primeiro nao fica no lugar dele");
    string tx="0x"+new string('c',64),none="0x"+new string('c',63)+"0";n=f.Calls;r=read(new[]{ChainAsk.Receipt(tx),ChainAsk.Transaction(none)},null);Check(r.Ok&&r.Block==null&&f.Calls==n+3&&r.Values[0]!=null&&r.Values[1]==null,"transacoes nao precisam de bloco");n=f.Calls;r=read(new[]{ChainAsk.Receipt(tx),ChainAsk.Transaction(none)},null);Check(r.Ok&&f.Calls==n+1,"so a que nao existia e perguntada de novo");
    n=f.Asked.Count;Check(read(new[]{new ChainAsk{Method="nr_getAssetTransfers",Args=new object[]{new Dictionary<string,object>()}}},null).Issue==AskIssue.Unsupported&&read(new[]{new ChainAsk{Method="eth_sendRawTransaction",Args=new object[]{"0x"}}},null).Issue==AskIssue.BadRequest&&read(new ChainAsk[0],null).Issue==AskIssue.BadRequest&&read(Enumerable.Repeat(Balance(CA),21).ToArray(),null).Issue==AskIssue.BadRequest&&f.Asked.Count==n,"so leitura, sem envio de transacao, e sem consulta para o que nao pode ser respondido");
    f.Value=(m,p)=>"erro:-32602:invalid argument 0: odd length";r=read(new[]{Balance(CA)},f.Head-2);Check(r.Issue==AskIssue.BadRequest,"parametro errado nao e falha passageira: "+r.Issue);
    // A node that stopped says an old block, and is not used.
    f=new FakeNodes{StoppedSeconds=200};a=Access(net,f);r=read(new[]{Balance(CA)},null);Check(!r.Ok&&r.Why.Contains("atrasado"),"no parado nao vale: "+r.Why);
   }finally{net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;}
  }
  static ChainLog Event(long block,int index=0,string data=null){return new ChainLog{Address=PoolA,Block=block,Index=index,Data=data};}
  static void RpcLogs(FakeNet net){
   try{
    var f=new FakeNodes();var a=Access(net,f);Func<long,long,ChainLogs> logs=(from,to)=>a.Logs(new LogRequest{Study="x",Address=PoolA,From=from,To=to});long h=f.Head;
    f.Events.AddRange(new[]{Event(h-900,1),Event(h-900,1),Event(h-900,2,"removido"),Event(h-100,3),Event(h,0)});var r=logs(h-1000,h);Check(r.Ok&&r.Complete&&r.From==h-1000&&r.To==h&&r.Rows.Length==3&&r.Rows[0].Block==h-900&&r.Rows[0].Hash==f.Hash(h-900,false)&&r.Rows[0].Topics.Length==1,"eventos: repetidos e removidos nao contam "+r.Rows.Length);
    r=logs(h-10,h+20);Check(r.Ok&&!r.Complete&&r.To==h&&r.Why.Contains("ainda não existe"),"o fim que ainda nao existe fica desconhecido");Check(logs(h+5,h+9).Issue==AskIssue.NotYet,"tudo no futuro");Check(logs(9,3).Issue==AskIssue.BadRequest,"intervalo invertido nao vai para a rede");
    r=logs(h-1000,h-500);int n=f.Asked.Count;r=logs(h-1000,h-500);Check(r.Ok&&r.Cached&&f.Asked.Count==n,"periodo encerrado sai da memoria");
    // The answer is too large: the period is divided, and nothing is lost.
    f=new FakeNodes{MaxRows=50};a=Access(net,f);for(int i=0;i<180;i++)f.Events.Add(Event(h-1000+i*5,i));r=logs(h-1000,h);Check(r.Ok&&r.Rows.Length==f.Events.Count(e=>e.Block<=r.To)&&r.Rows.Length>0&&(r.Complete||r.Why.Contains("outro pedido")),"grande demais: divide, e diz ate onde leu "+r.Rows.Length+" ate "+r.To);
    long upto=r.To;var all=new List<ChainLog>(r.Rows);for(int i=0;i<6&&upto<h;i++){a=Access(net,f);r=logs(upto+1,h);Check(r.Ok,"continua "+r.Why);all.AddRange(r.Rows);upto=r.To;}Check(upto==h&&all.Count==180&&all.Select(e=>e.Index).Distinct().Count()==180,"a continuacao completa o periodo sem repetir nem perder: "+all.Count);
    f=new FakeNodes{MaxSpan=600};a=Access(net,f);r=logs(h-1000,h);Check(r.Ok&&r.Complete,"limite de blocos por pergunta: "+r.Why);
    f=new FakeNodes{Cut=1000};a=Access(net,f);for(int i=0;i<1500;i++)f.Events.Add(Event(h-1000+i/2,i));r=logs(h-1000,h);Check(!r.Complete||r.Rows.Length==1500,"lista do tamanho exato de um limite pode ter sido cortada: "+r.Rows.Length+" "+r.Complete);
    f=new FakeNodes{MaxRows=1};a=Access(net,f);f.Events.Add(Event(h-3,1));f.Events.Add(Event(h-3,2));r=logs(h-3,h-3);Check(r.Issue==AskIssue.BadRequest&&r.Rows.Length==0,"um bloco sozinho grande demais: "+r.Issue+" "+r.Why);
    // Old periods: a refusal and an empty list are both "not known".
    f=new FakeNodes();a=Access(net,f);r=logs(h-20000,h-19000);Check(r.Issue==AskIssue.Unsupported&&!r.Complete,"periodo antigo recusado: "+r.Issue+" "+r.Why);f=new FakeNodes{OldEmpty=true};a=Access(net,f);r=logs(h-20000,h-19000);Check(r.Issue==AskIssue.Unsupported&&r.Why.Contains("não prova"),"lista vazia de periodo antigo nao prova ausencia: "+r.Why);
    f=new FakeNodes{Keeps=50000};f.Events.Add(Event(h-19990));a=Access(net,f);r=logs(h-20000,h-19900);Check(r.Ok&&r.Rows.Length==1&&r.Node.Contains("pocket"),"a fonte que guarda mais tempo responde: "+r.Why);
    // Part of the period was read when the source failed.
    f=new FakeNodes();f.Events.Add(Event(h-8900));a=Access(net,f);f.Then("blockmachine",null,null,"503");r=logs(h-9000,h);Check(r.Ok&&!r.Complete&&r.To==h-9000+4999&&r.Rows.Length==1&&r.Why.Contains("falha"),"falha no meio: vale so a parte continua que foi lida "+r.To+" "+r.Why);
    f=new FakeNodes();a=Access(net,f);f.Then("blockmachine",null,"atras","atras");r=logs(h-10,h);Check(r.Ok&&r.Complete,"no atrasado em eventos: espera e repete");
    Check(a.Logs(new LogRequest{Study="x",Address=PoolA,From=1,To=2,Topics=new object[]{Enumerable.Repeat("0x"+new string('1',64),101).ToArray()}}).Issue==AskIssue.BadRequest&&a.Logs(new LogRequest{Study="x",Address=PoolA,From=h-5,To=h,Topics=new object[]{null,Enumerable.Range(1,100).Select(i=>"0x"+i.ToString("x").PadLeft(64,'0')).ToArray()}}).Ok,"ate cem valores em um topico");
   }finally{net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;}
  }
  static void RpcFaults(FakeNet net){
   try{
    foreach(var way in new[]{"cai","503","lixo","faltando","enorme"}){var f=new FakeNodes();var a=Access(net,f);f.Then("48.club",null,way);f.Then("pocket","503");var r=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)}});Check(!r.Ok&&r.Values.Length==0&&r.Issue!=AskIssue.Off&&!string.IsNullOrEmpty(r.Why),"falha "+way+" e desconhecido com motivo: "+r.Issue+" "+r.Why);r=a.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)}});Check(r.Ok,"volta depois da falha "+way+": "+r.Why);}
    var g=new FakeNodes{Ms=2200};var slow=Access(net,g);var one=slow.Read(new ChainRequest{Study="x",Asks=new[]{Balance(CA)}});Check(one.Issue==AskIssue.Transient&&one.Why.Contains("Timeout"),"demora tem limite: "+one.Why);
    double t=0;g=new FakeNodes();net.Spare=g.Reply;var b=new SpareAccess(()=>true,null,()=>t);g.Then("48.club","espera");g.Then("pocket","429");var q=new ChainRequest{Study="x",Asks=new[]{Balance(CA)},Priority=StudyPriority.Emergency};one=b.Read(q);Check(one.Issue==AskIssue.Limited&&g.Asked.Count==2,"limite recebido: "+one.Issue);int n=g.Asked.Count;t=250;Check(b.Read(q).Issue==AskIssue.Limited&&g.Asked.Count==n,"nenhuma consulta durante a pausa");t=305;one=b.Read(q);Check(one.Ok&&one.Node.Contains("pocket"),"cada fonte respeita a sua propria pausa: "+one.Why);t=905;b=new SpareAccess(()=>true,null,()=>t);
    g=new FakeNodes();net.Spare=g.Reply;b=new SpareAccess(()=>true,null,()=>t);g.Then("48.club","403");one=b.Read(q);Check(one.Ok&&one.Node.Contains("pocket"),"recusa por chave tenta a outra fonte: "+one.Why);
    // Many equal and different questions at once.
    g=new FakeNodes{Ms=60};var c=Access(net,g);var res=new ChainAnswer[12];var threads=Enumerable.Range(0,12).Select(i=>new Thread(()=>res[i]=c.Read(new ChainRequest{Study="x"+i%3,Asks=new[]{Balance(CA)},Block=g.Head}))).ToArray();foreach(var x in threads)x.Start();foreach(var x in threads)x.Join();Check(res.All(r=>r.Ok)&&g.Asked.Count==1,"doze pedidos iguais ao mesmo tempo sao uma consulta: "+g.Asked.Count);
    g.Most=0;threads=Enumerable.Range(0,12).Select(i=>new Thread(()=>res[i]=c.Read(new ChainRequest{Study="x",Priority=i==0?StudyPriority.Emergency:StudyPriority.Normal,Asks=new[]{Balance("0x"+i.ToString("x").PadLeft(40,'0'))},Block=g.Head}))).ToArray();foreach(var x in threads)x.Start();foreach(var x in threads)x.Join();Check(g.Most<=3&&res.Any(r=>r.Issue==AskIssue.Busy)&&res.All(r=>r.Ok||!string.IsNullOrEmpty(r.Why)),"no maximo tres consultas ao mesmo tempo: "+g.Most);
    // Limits of memory and of the day.
    g=new FakeNodes();g.Value=(m,p)=>"\"0x"+new string('a',60000)+"\"";double u=0;net.Spare=g.Reply;b=new SpareAccess(()=>true,null,()=>u+=30);for(int i=0;i<300;i++)Check(b.Read(new ChainRequest{Study="x",Asks=new[]{Balance("0x"+i.ToString("x").PadLeft(40,'0'))},Block=g.Head-i%100}).Ok,"leitura "+i);Check(b.Chars<=SpareAccess.MaxChars&&b.Items<=SpareAccess.MaxItems,"memoria com limite: "+b.Chars);
    b.Today=SpareAccess.PerDay;b.Day=DateTime.UtcNow.Date;Check(b.Refusal("x").Contains("diário")&&b.Read(new ChainRequest{Study="x",Asks=new[]{Balance(PoolA)},Block=g.Head}).Issue==AskIssue.Busy,"limite do dia");
    // A study that asks all the time leaves room for another one.
    g=new FakeNodes();net.Spare=g.Reply;double v=0;b=new SpareAccess(()=>true,null,()=>v);int greedy=0,quiet=0,k=0;for(v=0;v<600;v+=1){for(int i=0;i<3;i++)if(b.Read(new ChainRequest{Study="guloso",Asks=new[]{Balance("0x"+(++k).ToString("x").PadLeft(40,'0'))},Block=g.Head-1}).Ok)greedy++;if(b.Read(new ChainRequest{Study="calmo",Asks=new[]{Balance("0x"+(++k).ToString("x").PadLeft(40,'0'))},Block=g.Head-1}).Ok)quiet++;}Check(quiet>20&&greedy>20,"os dois estudos leem: "+greedy+" "+quiet);
   }finally{net.Spare=null;SpareAccess.Wait=700;PublicApi.SpareTimeout=8000;}
  }
  // ---- The studies cannot reach what belongs to the agent
  static void RpcApart(FakeNet net){
   string data=NewFolder();net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   try{
    var g=new FakeNodes();net.Spare=g.Reply;WorldClock.Reset();
    using(var f=Open(data)){
     f.ChainStudiesTick(DateTime.UtcNow);var q=new ChainRequest{Study="x",Asks=new[]{Balance(CA)}};Check(SpareChain.Now==f.chainAccess&&SpareChain.Now.Read(q).Issue==AskIssue.Off&&g.Asked.Count==0,"o programa abre sem consultar a cadeia");
     f.Prefs.Studies[Studies.Access]=true;Studies.Use(f.Prefs.Studies);f.ChainStudiesTick(DateTime.UtcNow);var health=DiagnosticsLog.ApiRows().Sum(r=>r.Calls);g.Then("48.club","429");g.Then("pocket","429");Check(SpareChain.Now.Read(q).Issue==AskIssue.Limited,"o estudo foi limitado");
     Check(DiagnosticsLog.ApiRows().Sum(r=>r.Calls)==health&&!WorldClock.Behind().HasValue&&!PublicApi.GuardRefused,"nem a saude das fontes, nem o relogio, nem as pausas do agente sabem disso");
     net.Reserve=0;var p=PublicApi.PoolReserve(Quote(PoolA,1));Check(p.Empty==true,"o agente continua lendo a cadeia: "+p.Issue);
     Check(!f.chainAccess.Nodes.Any(n=>new[]{"publicnode","bnbchain","nodereal","dexscreener"}.Any(n.Host.Contains)),"nenhuma fonte do agente");
     f.Hold(W);f.monitorFailures=1;f.ChainStudiesTick(DateTime.UtcNow);int asked=g.Asked.Count;var other=new ChainRequest{Study="y",Asks=new[]{Balance(PoolB)},Other=true};Check(f.chainAccess.Refusal("y").Contains("monitor")&&SpareChain.Now.Read(other).Issue==AskIssue.Busy&&g.Asked.Count==asked,"posicao aberta sem leitura: os estudos esperam");
     other.Priority=StudyPriority.Emergency;Check(SpareChain.Now.Read(other).Ok,"a emergencia da liquidez ainda pode perguntar");f.monitorFailures=0;f.ChainStudiesTick(DateTime.UtcNow);Check(f.chainAccess.Refusal("y")==null,"e voltam sozinhos: "+f.chainAccess.Refusal("y"));
     string cash=State(f);f.AccessWrite(DateTime.UtcNow);Check(State(f)==cash,"nada mudou nas carteiras");int today=f.chainAccess.Today;Check(today>0,"perguntas do dia contadas");f.CloseChainStudies();Check(SpareChain.Now==SpareChain.None,"fechado");
     using(var again=Open(data)){Check(again.chainAccess.Today==today,"depois de reabrir, o limite do dia continua: "+again.chainAccess.Today+" "+today);}
     File.WriteAllText(Path.Combine(data,"estudos-cadeia","acesso","uso.json"),"{quebrado");using(var again=Open(data))Check(again.chainAccess.Today==0&&again.accessNotes.Count==1,"arquivo danificado nao impede a abertura");
    }
   }finally{net.Spare=null;net.ResetChain();net.Pools.Clear();Studies.Use(null);SpareChain.Now=SpareChain.None;WorldClock.Reset();PublicApi.ResetLimits();}Directory.Delete(data,true);
  }
 }
}
