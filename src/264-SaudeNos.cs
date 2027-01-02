using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 // Which node answers a question of Solana or Ethereum. It is one place for the scanner, the audit, the cost and the open positions: what one of them learns about a node serves the others.
 // It only chooses the order. Who sends still obeys every limit, pause and reserve of NetAccess and SpareWeb, so a good node is never asked more because another one is down.

 // One node, for the window and the report. Silent = seconds since the last answer. Next = seconds until somebody tries it again. The address of the person's own node is never here.
 public sealed class NodeView {public string Name,Operator,State,Cause;public DateTime LastGood;public double? Silent,Next;public int Good,Bad;}
 // The access to one network as a whole. Degraded = no node answered for a minute: what needs the chain must not open a position.
 public sealed class ChainView {public bool Degraded;public string Cause;public DateTime LastGood;public double? Silent,Next;public NodeView[] Nodes=new NodeView[0];}

 public sealed class NodeBoard {
  // FirstRest doubles in each failure, up to LongestRest. Three good answers, at least TrialSeconds apart, before a node that failed is trusted again.
  public const int FirstRest=60,LongestRest=3600,TrialSeconds=10,TrialGood=3,DenySeconds=21600,DegradedSeconds=60;
  sealed class One {public string State="ok",Cause;public int Falls,Row,Trials,Good,Bad;public double Retry,LastGood=double.NaN,Height=double.NaN,HeightAt;public DateTime LastGoodAt;}
  sealed class Net {public double Since=double.NaN,LastGood=double.NaN,LastBad=double.NaN;public DateTime LastGoodAt;public string Cause;}
  readonly object gate=new object();readonly Dictionary<string,One> nodes=new Dictionary<string,One>(StringComparer.Ordinal);readonly Dictionary<string,Net> nets=new Dictionary<string,Net>(StringComparer.Ordinal);readonly Dictionary<string,double> denied=new Dictionary<string,double>(StringComparer.Ordinal);
  // One board for each access to the internet: in the program there is one, and each test has its own.
  static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ISpareWeb,NodeBoard> boards=new System.Runtime.CompilerServices.ConditionalWeakTable<ISpareWeb,NodeBoard>();
  public static NodeBoard Now{get{return boards.GetValue(SpareWeb.Now,w=>new NodeBoard());}}
  One Of(string chain,NetNode n){One o;string k=chain+"|"+n.Label;if(!nodes.TryGetValue(k,out o))nodes[k]=o=new One();return o;}
  Net NetOf(string chain){Net x;if(!nets.TryGetValue(chain,out x))nets[chain]=x=new Net();return x;}
  // When this node last answered anybody. NaN = never.
  public double Heard(string chain,NetNode n){lock(gate)return Of(chain,n).LastGood;}
  // Nothing is changed here. A node that was never asked is taken as good.
  public bool Answers(string chain,NetNode n,string what,double now){lock(gate){double until;One o;return !(denied.TryGetValue(chain+"|"+n.Label+"|"+what,out until)&&now<until)&&(!nodes.TryGetValue(chain+"|"+n.Label,out o)||o.State=="ok");}}
  internal static string MethodsOf(IEnumerable<ChainAsk> asks){return string.Join("+",asks.Select(a=>a.Method).Distinct().OrderBy(x=>x,StringComparer.Ordinal));}

  // The good ones in the order of the list. One that failed goes to the end, and when its time comes it gets one question of a scan, never of an exit. What a node does not offer is not asked to it.
  public NetNode[] Order(string chain,NetNode[] all,string what,double now,bool exit,string from=null){
   lock(gate){
    var can=all.Where(n=>{double until;return !denied.TryGetValue(chain+"|"+n.Label+"|"+what,out until)||now>=until;}).ToArray();if(can.Length==0)can=all;var good=can.Where(n=>Of(chain,n).State=="ok").ToList();var bad=can.Where(n=>Of(chain,n).State!="ok").OrderBy(n=>Of(chain,n).Retry).ToList();
    var first=exit?null:bad.FirstOrDefault(n=>now>=Of(chain,n).Retry);if(first!=null&&good.Count>0){bad.Remove(first);good.Insert(0,first);Of(chain,first).Retry=now+TrialSeconds;}
    var order=good.Concat(bad).ToList();var same=from==null?null:order.FirstOrDefault(n=>n.Label==from);if(same!=null){order.Remove(same);order.Insert(0,same);}return order.ToArray();
   }
  }
  // What a node did with one question. A question that did not leave says nothing about the node.
  public void Told(string chain,NetNode n,NetResult r,double now,DateTime utc){
   lock(gate){
    var x=NetOf(chain);if(double.IsNaN(x.Since))x.Since=now;var o=Of(chain,n);
    if(r.Ok){x.LastGood=now;x.LastGoodAt=utc;o.Good++;o.LastGood=now;o.LastGoodAt=utc;o.Row=0;if(o.State!="ok"){if(++o.Trials>=TrialGood){o.State="ok";o.Cause=null;o.Falls=o.Trials=0;}else{o.State="voltando";o.Retry=now+TrialSeconds;}}return;}
    if(r.Fault==NetFault.Off||r.Fault==NetFault.Busy)return;x.LastBad=now;x.Cause=NetResult.Name(r.Fault)+(string.IsNullOrEmpty(r.Why)?"":" ("+r.Why+")");if(!r.Sent)return;
    // A refusal is about the question. One lost answer is not a failure of the node; two in a row are.
    var v=r as NetValues;if(r.Fault==NetFault.Refused||v!=null&&v.OnlyMethod)return;o.Bad++;bool hard=r.Fault==NetFault.Limited||r.Fault==NetFault.WrongNetwork||r.Fault==NetFault.Stale;if(!hard&&o.State=="ok"&&++o.Row<2)return;
    o.State="em espera";o.Trials=o.Row=0;o.Cause=x.Cause;double rest=r.Fault==NetFault.WrongNetwork?LongestRest:Math.Min(LongestRest,FirstRest*Math.Pow(2,Math.Min(6,o.Falls++)));var web=SpareWeb.Now as SpareWeb;o.Retry=now+(web==null?rest:web.Spread(rest));
   }
  }
  // The node does not offer this question to who has no account. The others go on being asked to it.
  public void Deny(string chain,NetNode n,string what,double now,double seconds=DenySeconds){lock(gate){if(denied.Count>500)denied.Clear();denied[chain+"|"+n.Label+"|"+what]=now+seconds;}}
  internal static bool Denies(RpcException e){
   if(e==null||e.Cause==RpcCause.Reverted||e.Cause==RpcCause.Behind)return false;
   return e.Code==-32601||Regex.IsMatch(e.Text??"",@"(personal|access|api|auth\w*) ?(token|key)|free (plan|tier)|paid plan|upgrade your|not available on|secondary index|method .*(not (supported|allowed|available|enabled)|disabled|blocked|restricted)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  }
  // Null = the answer is of now. The hour of the block decides; when two nodes are of now, one that is far below the other is also late.
  public string LateBy(ChainInfo c,NetNode n,NetStand s,DateTime received,double now,int limit){
   if(!s.At.HasValue||s.Height<=0)return null;double age=(received-s.At.Value).TotalSeconds;if(Math.Abs(age)>limit)return age>0?"bloco com "+age.ToString("0",CultureInfo.InvariantCulture)+" s":"bloco com hora no futuro";
   lock(gate){
    double most=limit/(c.Form==AddressForm.Solana?.4:12),best=double.NaN;foreach(var x in nodes)if(x.Key.StartsWith(c.Id+"|",StringComparison.Ordinal)&&now-x.Value.HeightAt<300&&!(x.Value.Height<=best))best=x.Value.Height;
    if(best-s.Height>most)return "bloco "+(best-s.Height).ToString("0",CultureInfo.InvariantCulture)+" atrás do de outra fonte";var o=Of(c.Id,n);o.Height=s.Height;o.HeightAt=now;return null;
   }
  }

  // ---- What the window shows and the cycle asks. exit = the pauses of the positions, and not the ones of the scan
  public ChainView View(string chain,NetNode[] all,double now,bool exit=false){
   var web=SpareWeb.Now as SpareWeb;var v=new ChainView();lock(gate){
    var x=NetOf(chain);v.LastGood=x.LastGoodAt;if(!double.IsNaN(x.LastGood))v.Silent=Math.Max(0,now-x.LastGood);else if(!double.IsNaN(x.Since))v.Silent=Math.Max(0,now-x.Since);
    v.Degraded=!double.IsNaN(x.LastBad)&&!(x.LastGood>=x.LastBad)&&v.Silent>=DegradedSeconds;v.Cause=!double.IsNaN(x.LastBad)&&!(x.LastGood>=x.LastBad)?x.Cause:null;
    v.Nodes=all.Select(n=>{var o=Of(chain,n);double wait=Math.Max(o.State=="ok"?0:o.Retry-now,web==null?0:web.Pause(n.Host,chain,exit));return new NodeView{Name=n.Label,Operator=n.Own?null:n.Operator,State=o.Good+o.Bad==0?"ainda não consultado":o.State=="ok"?"respondendo":o.State,Cause=o.Cause,LastGood=o.LastGoodAt,Silent=double.IsNaN(o.LastGood)?(double?)null:Math.Max(0,now-o.LastGood),Next=wait>0?(double?)wait:null,Good=o.Good,Bad=o.Bad};}).ToArray();
   }
   if(v.Cause!=null&&v.Nodes.Length>0)v.Next=v.Nodes.Min(n=>n.Next??0);return v;
  }
  public static string Text(NodeView n){return n.Name+(n.Operator==null?"":" ("+n.Operator+")")+": "+n.State+(n.Cause==null?"":", "+n.Cause)+(n.Next.HasValue?", nova tentativa em "+Fmt.Span(TimeSpan.FromSeconds(n.Next.Value)):"")+". "+n.Good+" respostas e "+n.Bad+" falhas";}
 }

 // The node of the person, optional. The address may have a key inside, so it is kept encrypted by Windows for this user, and it is never shown, recorded or exported: everywhere it is "nó próprio".
 public static class OwnNode {
  public const string Label="nó próprio",FileName="rpc-proprio.dat";public const int PerMinute=60,Batch=5;static readonly object gate=new object();static Dictionary<string,NetNode> nodes=new Dictionary<string,NetNode>(StringComparer.Ordinal);static readonly byte[] salt=Encoding.ASCII.GetBytes("bnb-intelligence/rpc-proprio");
  public static NetNode Of(string chain){NetNode n;return nodes.TryGetValue(chain,out n)?n:null;}
  internal static void Forget(){lock(gate)nodes=new Dictionary<string,NetNode>(StringComparer.Ordinal);} // tests
  // Null = it can be used. The reason never repeats the address.
  public static string Flaw(string url){Uri u;if(!Uri.TryCreate((url??"").Trim(),UriKind.Absolute,out u))return "endereço inválido";if(u.Scheme!="https")return "o endereço precisa começar com https";if(u.UserInfo!="")return "usuário e senha no endereço não são aceitos";if(u.Host==NetAccess.DexHost||u.Host=="api.geckoterminal.com")return "esse endereço não é de um nó";return null;}
  // System.Security is not a reference of the compiler that the installed updater uses, so it is called by name.
  static byte[] Protect(byte[] b,bool close){var a=System.Reflection.Assembly.Load("System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a");var t=a.GetType("System.Security.Cryptography.ProtectedData",true);var s=a.GetType("System.Security.Cryptography.DataProtectionScope",true);return (byte[])t.GetMethod(close?"Protect":"Unprotect").Invoke(null,new object[]{b,salt,Enum.ToObject(s,0)});}
  static NetNode Make(string chain,string url){
   var n=new NetNode("Nó próprio "+Chains.Find(chain).Name,url.Trim(),Batch,chain==Chains.Solana?1:EthereumAdapter.LogBlocks,PerMinute,null,0,true);
   // The same company may serve the free address and the one of the person. Then the limit is one.
   var had=SpareWeb.Sources.FirstOrDefault(s=>string.Equals(s.Host,n.Host,StringComparison.OrdinalIgnoreCase));if(had==null)SpareWeb.Register(new WebSource{Host=n.Host,Name="Nó próprio",PerMinute=PerMinute,Reserve=0,Networks=new[]{chain},Node=true});else if(!had.Networks.Contains(chain))SpareWeb.Register(new WebSource{Host=had.Host,Name=had.Name,PerMinute=had.PerMinute,Reserve=had.Reserve,Operator=had.Operator,Node=had.Node,Networks=had.Networks.Concat(new[]{chain}).ToArray()});return n;
  }
  // False = the file exists and cannot be read: another user, another computer or damage. The public nodes go on.
  public static bool Load(string folder){
   lock(gate){string path=Path.Combine(folder,FileName);if(!File.Exists(path))return true;try{var all=new Dictionary<string,NetNode>(StringComparer.Ordinal);foreach(var line in Encoding.UTF8.GetString(Protect(File.ReadAllBytes(path),false)).Split('\n')){int i=line.IndexOf(' ');if(i<=0)continue;string chain=line.Substring(0,i),url=line.Substring(i+1);if(StudiesP2.Networks.Contains(chain)&&Flaw(url)==null)all[chain]=Make(chain,url);}nodes=all;return true;}catch(Exception){return false;}}
  }
  // Empty = stops using it. Returns why it was not kept, or null.
  public static string Save(string folder,string chain,string url){
   if(!StudiesP2.Networks.Contains(chain))return "rede inválida";bool none=string.IsNullOrWhiteSpace(url);string no=none?null:Flaw(url);if(no!=null)return no;
   lock(gate){var all=new Dictionary<string,NetNode>(nodes,StringComparer.Ordinal);if(none)all.Remove(chain);else all[chain]=Make(chain,url);string path=Path.Combine(folder,FileName);
    try{if(all.Count==0){if(File.Exists(path))File.Delete(path);}else{Directory.CreateDirectory(folder);string part=path+".novo";File.WriteAllBytes(part,Protect(Encoding.UTF8.GetBytes(string.Join("\n",all.Select(x=>x.Key+" "+x.Value.Url))),true));if(File.Exists(path))File.Replace(part,path,null);else File.Move(part,path);}}catch(Exception e){return "o Windows não gravou o endereço ("+e.GetBaseException().GetType().Name+"). Nada foi guardado";}
    nodes=all;return null;}
  }
 }
}
