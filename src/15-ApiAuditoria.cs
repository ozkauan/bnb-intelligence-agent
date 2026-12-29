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
 public static partial class PublicApi {
  public static Token AuditHolders(Token t){t.HolderAltSeen=DateTime.UtcNow;t.HolderAltTop=null;try{
   var j=Get("https://api.honeypot.is/v1/TopHolders?address="+t.Address+"&chainID=56");var supply=N(j,"totalSupply");if(!ObservationResearch.Positive(supply))throw new Exception("supply ND");
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var values=new List<double>();
   foreach(var h in A(V(j,"holders"))){var ad=S(h,"address");var bal=N(h,"balance");var flag=V(h,"isContract");if(IsAddress(ad)&&seen.Add(ad)&&flag is bool&&!(bool)flag&&!Regex.IsMatch(ad,@"^0x0{36}(0000|dead)$",RegexOptions.IgnoreCase)&&bal.HasValue&&bal>=0&&bal<=supply)values.Add(100*bal.Value/supply.Value);}
   if(values.Count<10)throw new Exception("menos de 10 EOAs validas");var top=values.OrderByDescending(x=>x).Take(10).Sum();if(top>100.0001)throw new Exception("supply/amostra inconsistente");t.HolderAltTop=top;t.HolderAltIssue="Amostra alternativa; nao substitui GoPlus";
  }catch(Exception e){t.HolderAltIssue=e.Message;DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","Honeypot.is holders",t.Address,t.Pair,"Amostra alternativa ausente: "+DiagnosticsLog.ErrorCode(e));}return t;}
  static string Flags(object v,params string[] names){return string.Join(", ",names.Where(k=>S(v,k)=="1"));}
  static readonly string[] OwnerFields={"owner_change_balance","can_take_back_ownership","hidden_owner","selfdestruct"};
  public static string OwnerPowers(object v){return Flags(v,OwnerFields);}
  public static string OwnerUnknown(object v){return string.Join(", ",OwnerFields.Where(k=>!BinaryFlag(v,k).HasValue));}
  static readonly string[] GoPlusFields={"creator_percent","creator_balance","total_supply","holder_count","buy_tax","sell_tax","is_honeypot","cannot_sell_all","is_mintable","is_blacklisted","is_proxy","is_open_source","creator_address"};
  static SourceAnswer Received(object v,DateTime seen,int wallets){
   var fields=new Dictionary<string,string>();foreach(var k in GoPlusFields)fields[k]=D(v).ContainsKey(k)?S(v,k):null;
   fields["owner"]=string.Join(", ",OwnerFields.Select(k=>k+"="+(D(v).ContainsKey(k)?S(v,k):"ausente")));fields["holders"]=A(V(v,"holders")).Count+" listados, "+wallets+" carteiras comuns";return new SourceAnswer("GoPlus",seen,fields);
  }
  public static Token Security(Token t){var j=Get("https://api.gopluslabs.io/api/v1/token_security/56?contract_addresses="+t.Address);var v=V(V(j,"result"),t.Address);if(v==null){DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","GoPlus",t.Address,t.Pair,"Resposta sem analise do CA");throw new Exception("GoPlus nao retornou analise para o contrato.");}t.Honey=BinaryFlag(v,"is_honeypot");t.Mint=BinaryFlag(v,"is_mintable");t.Blacklist=BinaryFlag(v,"is_blacklisted");t.CannotSell=BinaryFlag(v,"cannot_sell_all");t.Holders=I(v,"holder_count");t.BuyTax=N(v,"buy_tax")*100;t.SellTax=N(v,"sell_tax")*100;t.Dev=N(v,"creator_percent")*100;t.Creator=S(v,"creator_address");var valid=new List<double>();var uniqueHolders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);t.HolderRows.Clear();foreach(var h in A(V(v,"holders"))){var ad=S(h,"address");var pc=N(h,"percent");if(!IsAddress(ad)||!pc.HasValue||pc<0||pc>1||!uniqueHolders.Add(ad))continue;if(t.HolderRows.Count<15)t.HolderRows.Add(ad+"   "+(pc.Value*100).ToString("F2",Inv)+"%");if(S(h,"is_contract")=="0"&&!Regex.IsMatch(ad,@"^0x0{36}(0000|dead)$",RegexOptions.IgnoreCase))valid.Add(pc.Value*100);}t.Top=valid.Count>=10?(double?)valid.OrderByDescending(x=>x).Take(10).Sum():null;if(t.Top>100.0001)t.Top=null;var lp=A(V(v,"lp_holders"));var locked=lp.Where(x=>S(x,"is_locked")=="1"&&N(x,"percent").HasValue).Select(x=>N(x,"percent").Value*100).ToList();t.LP=lp.Count>0?(double?)locked.Sum():null;t.SecuritySeen=DateTime.UtcNow;t.OwnerRisks=OwnerPowers(v);t.OwnerMissing=OwnerUnknown(v);t.SecurityFields="poderes criticos="+(t.OwnerRisks==""?"nenhum reportado":t.OwnerRisks)+(t.OwnerMissing==""?"":" | poderes ND="+t.OwnerMissing)+" | avisos="+Flags(v,"slippage_modifiable","personal_slippage_modifiable","transfer_pausable","trading_cooldown","external_call","honeypot_with_same_creator")+" | open_source="+S(v,"is_open_source")+" | proxy="+S(v,"is_proxy")+" | EOAs amostra="+valid.Count+" | creator="+(IsAddress(t.Creator)?"identificado":"ND")+" | flags ND: "+string.Join(", ",PaperProfile.Missing(t));t.GoPlus=Received(v,t.SecuritySeen,valid.Count);return t;}
  // JSON-RPC batch of public read-only methods, pinned to a single BSC block.
  sealed class ReadRequest {public string jsonrpc="2.0";public int id;public string method;public object[] @params;}
  static ReadRequest Req(string method,params object[] args){return new ReadRequest{method=method,@params=args};}
  static ReadRequest Call(string ca,string data,string block){return Req("eth_call",new {to=ca,data=data},block);}
  const string RpcUrl="https://bsc-rpc.publicnode.com";
  // Independent operators, in order. A total loss needs the same answer from two of them.
  static readonly string[] Nodes={RpcUrl,"https://bsc-dataseed.bnbchain.org","https://bsc.nodereal.io"};
  // optional = positions that many honest contracts do not have, such as owner() and paused(). Their silence is an answer, not a defect.
  // The public address is a group of nodes. The number of the newest block may come from one of them and the next question reach another that is still some
  // blocks behind, which refuses a block that it does not know yet. Waiting a little and asking exactly the same thing again solves it. The range is never changed.
  const int BehindTries=3;internal static int BehindWait=700;
  static T Behind<T>(Func<T> ask){for(int i=1;;i++)try{return ask();}catch(RpcException e){if(i>=BehindTries||!e.Behind)throw;System.Threading.Thread.Sleep(BehindWait);}}
  static void RpcIssue(string host,string method,RpcException e,int? http=null){DiagnosticsLog.Write("rpc_issues","fonte,metodo,codigo,mensagem,aceita_nova_tentativa,causa,http",host,method,e.Code,e.Text,http.HasValue?false:e.Behind,RpcCauses.Name(e.Cause),http);}
  // Some nodes explain a refusal inside an HTTP error, such as the 403 of a period that needs a key. It is only recorded: the reading fails as before.
  static void HttpIssue(string host,string method,Exception e){
   try{var web=e as WebException;var answer=web==null?null:web.Response as HttpWebResponse;if(answer==null||(int)answer.StatusCode==429||answer.ContentLength==0||answer.ContentLength>4096)return;var part=new byte[4096];int n=0;
    var s=answer.GetResponseStream();if(s.CanTimeout)s.ReadTimeout=1000;while(n<part.Length){int r=s.Read(part,n,part.Length-n);if(r<=0)break;n+=r;} // whoever receives the exception still reads the headers, so nothing is closed here
    var body=Serializer().DeserializeObject(Encoding.UTF8.GetString(part,0,n));var list=A(body);var error=V(list.Count>0?list[0]:body,"error");if(error!=null)RpcIssue(host,method,RpcException.Of(I(error,"code"),error as string??S(error,"message")),(int)answer.StatusCode);
   }catch{}
  }
  // A group of nodes may answer a part of one batch from a server that does not have the block yet. A block without content is the same thing, said without an error.
  // Repeating the whole batch gives one consistent reading, but it changes how fast an emptied pool is confirmed, which the engine reads. It is off, no setting
  // turns it on, and using it needs Kauan's authorisation and another cohort.
  internal static bool StrictBlocks;
  static object[] ReadBatch(List<ReadRequest> requests,string node=RpcUrl,params int[] optional){return Behind(()=>Limited(node,"batch/read",()=>ReadBatchNow(requests,node,optional)));}
  static object[] ReadBatchNow(List<ReadRequest> requests,string node,int[] optional){string host=new Uri(node).Host;
   if(requests.Count<1||requests.Count>25)throw new Exception("Limite do lote RPC");
   for(int i=0;i<requests.Count;i++)requests[i].id=i+1;var sw=Stopwatch.StartNew();
   try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.ContentType]="application/json";w.Encoding=Encoding.UTF8;
    var asked=DateTime.UtcNow;string raw=w.UploadString(node,"POST",Serializer().Serialize(requests));Clock(w,host,asked);var j=Serializer().DeserializeObject(raw);
    var rows=A(j);if(rows.Count!=requests.Count)throw new Exception("RPC lote incompleto");var results=new object[requests.Count];var ids=new HashSet<int>();RpcException refused=null;int refusals=0;
    foreach(var row in rows){var id=I(row,"id");if(!id.HasValue||id<1||id>requests.Count||!ids.Add(id.Value))throw new Exception("ID RPC invalido");if(V(row,"error")==null)results[id.Value-1]=V(row,"result");else if(!optional.Contains(id.Value-1)){var issue=RpcException.Of(I(V(row,"error"),"code"),S(V(row,"error"),"message"));refusals++;if(refused==null||issue.Behind)refused=issue;}}
    for(int i=0;i<results.Length;i++)if(requests[i].method=="eth_getBlockByNumber"&&results[i]==null&&refused==null){var issue=RpcException.Of(null,"block not found: resposta vazia");RpcIssue(host,"eth_getBlockByNumber",issue);if(StrictBlocks)throw issue;}
    // One refused position is a partial answer. When the node refused all that was required, the whole request failed.
    if(refused!=null)RpcIssue(host,"batch/read/"+requests.Count,refused);if(refused!=null&&(refusals==requests.Count-optional.Length||StrictBlocks&&refused.Cause==RpcCause.Behind))throw refused;
    DiagnosticsLog.Api(host,"batch/read/"+requests.Count,"",results.Where((x,i)=>x==null&&!optional.Contains(i)).Any()?"RPC parcial":results.Any(x=>x==null)?"RPC OK / campo opcional ausente":"RPC OK",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(raw),false,results.All(x=>x==null));return results;}}
   catch(Exception ex){DiagnosticsLog.Api(host,"batch/read/"+requests.Count,"",DiagnosticsLog.ErrorCode(ex),sw.ElapsedMilliseconds,0,true);HttpIssue(host,"batch/read/"+requests.Count,ex);throw;}
  }
  static string BscBlock(string node=RpcUrl){var r=ReadBatch(new List<ReadRequest>{Req("eth_chainId"),Req("eth_blockNumber")},node);if(!string.Equals(r[0] as string,"0x38",StringComparison.OrdinalIgnoreCase))throw new Exception("Rede RPC nao confirmada BSC");var block=r[1] as string;if(block==null||!Regex.IsMatch(block,@"^0x[0-9a-fA-F]+$"))throw new Exception("Bloco RPC ND");return block;}
  // Two calls to the public node, in one block. A failure is an unknown reading, never zero.
  public static CreatorRead ReadCreator(Token t){
   var c=new CreatorRead{Address=t.Address,Creator=t.Creator,Seen=DateTime.UtcNow};
   try{
    if(!IsAddress(t.Address)||!IsAddress(t.Creator))throw new Exception("Criador ND");c.Block=BscBlock();
    var v=ReadBatch(new List<ReadRequest>{Call(t.Address,"0x18160ddd",c.Block),Call(t.Address,"0x70a08231"+t.Creator.Substring(2).PadLeft(64,'0'),c.Block)});var supply=MultiEvidence.UInt256(v[0]);var balance=MultiEvidence.UInt256(v[1]);
    if(!ObservationResearch.Positive(supply)||!balance.HasValue||balance<0||balance>supply)throw new Exception("Saldo creator RPC ND");c.Share=100*balance.Value/supply.Value;c.Seen=DateTime.UtcNow;
   }catch(Exception e){c.Issue=e.Message;}
   DiagnosticsLog.Write("criador_rpc","ca,par,criador,bloco,percentual,consultado_utc,resultado",t.Address,t.Pair,t.Creator,c.Block,c.Share,c.Seen,c.Issue??"OK");return c;
  }
  sealed class HolderCandidate {public string Address;public double Balance;public bool Contract;}
  public static Token VerifyHolders(Token t){
   var proof=new HolderProof{Address=t.Address,Pair=t.Pair,Dex=t.Dex,CreatorAddress=t.Creator,Seen=DateTime.UtcNow};t.HolderVerified=proof;t.HolderAltTop=null;t.HolderAltSeen=DateTime.UtcNow;
   try{
    if(!PoolIdentity.Executable(t)||!IsAddress(t.Address))throw new Exception("Identidade de pool ND");
    var j=Get("https://api.honeypot.is/v1/TopHolders?address="+t.Address+"&chainID=56");var supply=N(j,"totalSupply");if(!ObservationResearch.Positive(supply))throw new Exception("Supply alternativo ND");
    var candidates=new List<HolderCandidate>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var raw=A(V(j,"holders"));if(raw.Count<10||raw.Count>50)throw new Exception("Amostra alternativa insuficiente/invalida");
    foreach(var h in raw){var ad=S(h,"address");var bal=N(h,"balance");var flag=V(h,"isContract");if(!IsAddress(ad)||!seen.Add(ad)||!(flag is bool)||!bal.HasValue||bal<0||bal>supply)throw new Exception("Holder alternativo invalido");if(!MultiEvidence.BurnAddress(ad)&&bal>0)candidates.Add(new HolderCandidate{Address=ad,Balance=bal.Value,Contract=(bool)flag});else if(MultiEvidence.BurnAddress(ad))proof.Burn=(proof.Burn??0)+100*bal.Value/supply.Value;}
    if(candidates.Sum(x=>x.Balance)>supply.Value*1.0001)throw new Exception("Soma de saldos inconsistente");
    var ordered=candidates.OrderByDescending(x=>x.Balance).ToArray();if(ordered.Count(x=>!x.Contract)<10)throw new Exception("Menos de 10 EOAs da API");
    int count=0,eoas=0;foreach(var h in ordered){count++;if(!h.Contract)eoas++;if(eoas==10)break;}
    proof.ProviderTop=100*ordered.Where(x=>!x.Contract).Take(10).Sum(x=>x.Balance)/supply.Value;
    t.HolderAltTop=proof.ProviderTop;t.HolderAltSeen=DateTime.UtcNow;
    if(count>50)throw new Exception("Prefixo de holders excede amostra de 50; manter ND");
    var block=BscBlock();proof.Block=block;
    var head=ReadBatch(new List<ReadRequest>{Call(t.Address,"0x18160ddd",block),Req("eth_getCode",t.Address,block),Call(t.Pair,"0x0dfe1681",block),Call(t.Pair,"0xd21220a7",block),IsAddress(t.Creator)?Call(t.Address,"0x70a08231"+t.Creator.Substring(2).PadLeft(64,'0'),block):Call(t.Address,"0x18160ddd",block)},RpcUrl,2,3);
    var actualSupply=MultiEvidence.UInt256(head[0]);if(!ObservationResearch.Positive(actualSupply)||!MultiEvidence.CodeResult(head[1])||((string)head[1]).Length<=2||Math.Abs(actualSupply.Value/supply.Value-1)>.01)throw new Exception("Supply/contrato diverge do RPC");
    proof.Supply=actualSupply;var first=MultiEvidence.WordAddress(head[2]);var second=MultiEvidence.WordAddress(head[3]);bool poolOk=IsAddress(first)&&IsAddress(second)&&!MultiEvidence.AddressEquals(first,second)&&(MultiEvidence.AddressEquals(first,t.Address)||MultiEvidence.AddressEquals(second,t.Address));
    if(IsAddress(t.Creator)){var balance=MultiEvidence.UInt256(head[4]);if(!balance.HasValue||balance<0||balance>actualSupply)throw new Exception("Saldo creator RPC ND");proof.CreatorBalance=100*balance.Value/actualSupply.Value;}
    var prefix=ordered.Take(count).ToArray();var verified=new List<double>();var classifications=new List<string>();double other=0,pool=0;
    for(int at=0;at<prefix.Length;at+=10){
     var chunk=prefix.Skip(at).Take(10).ToArray();var req=new List<ReadRequest>();foreach(var h in chunk){req.Add(Req("eth_getCode",h.Address,block));req.Add(Call(t.Address,"0x70a08231"+h.Address.Substring(2).PadLeft(64,'0'),block));}
     var result=ReadBatch(req);
     for(int i=0;i<chunk.Length;i++){var h=chunk[i];var code=result[i*2];var balance=MultiEvidence.UInt256(result[i*2+1]);if(!MultiEvidence.CodeResult(code)||!balance.HasValue||!MultiEvidence.BalanceMatches(balance.Value,h.Balance,actualSupply.Value))throw new Exception("Saldo/codigo de holder divergente ou ND");bool contract=((string)code).Length>2;if(contract!=h.Contract)throw new Exception("Classificacao EOA/contrato divergente");double pct=100*balance.Value/actualSupply.Value;
      proof.Verified++;DiagnosticsLog.Write("holder_classification","ca,par,bloco,holder,percentual,classificacao",t.Address,t.Pair,block,h.Address,pct,contract?(poolOk&&MultiEvidence.AddressEquals(h.Address,t.Pair)?"Pool identificado (sem prova LP lock)":"Contrato nao classificado"):"Sem codigo no bloco");if(contract){proof.Contracts++;if(poolOk&&MultiEvidence.AddressEquals(h.Address,t.Pair)){pool+=pct;classifications.Add(h.Address+" pool identificado "+pct.ToString("F3",Inv)+"%");}else{other+=pct;classifications.Add(h.Address+" contrato nao classificado "+pct.ToString("F3",Inv)+"%");}}else{proof.EOAs++;verified.Add(pct);classifications.Add(h.Address+" sem codigo no bloco "+pct.ToString("F3",Inv)+"%");}
     }
    }
    if(verified.Count!=10)throw new Exception("Amostra RPC nao confirma 10 EOAs");
    proof.Top=verified.Sum();proof.OtherContracts=other;proof.ExactPool=pool;proof.Classification=string.Join(" | ",classifications);
    if(proof.Top>100||proof.Top+other+pool>100.01||Math.Abs(proof.Top.Value-proof.ProviderTop.Value)>2)throw new Exception("Concentracao divergente");
    if(t.Top.HasValue&&Math.Abs(t.Top.Value-proof.Top.Value)>5)throw new Exception("GoPlus e RPC divergem em Top EOA");
    proof.State="Verificado";proof.Seen=DateTime.UtcNow;proof.Issue="Top 10 amostral confirmado; prefixo ordenado da API, nao prova todos os holders";
    t.HolderAltIssue=proof.Issue;
   }catch(Exception ex){proof.State="ND / divergencia";proof.Issue=ex.Message;t.HolderAltIssue=ex.Message;}
   DiagnosticsLog.Write("holders_rpc","ca,par,bloco,estado,motivo,top_api,top_rpc,supply_rpc,creator_rpc,contratos_nao_classificados,pool_exato,burn_api,verificados,eoas,contratos,classificacao",t.Address,t.Pair,proof.Block,proof.State,proof.Issue,proof.ProviderTop,proof.Top,proof.Supply,proof.CreatorBalance,proof.OtherContracts,proof.ExactPool,proof.Burn,proof.Verified,proof.EOAs,proof.Contracts,new FullText(proof.Classification));
   return t;
  }
  public static Token AuditPermissions(Token t){
   var p=new PermissionProof{Address=t.Address,Seen=DateTime.UtcNow};t.Permission=p;
   try{
    var b=BscBlock();p.Block=b;
    var req=new List<ReadRequest>{Req("eth_getCode",t.Address,b),Call(t.Address,"0x8da5cb5b",b),Call(t.Address,"0x5c975abb",b),Req("eth_getStorageAt",t.Address,"0x360894a13ba1a3210667c828492db98dca3e2076cc3735a920a3ca505d382bbc",b),Req("eth_getStorageAt",t.Address,"0xb53127684a568b3173ae13b9f8a6016e243e63b6e8ee1178d6a717850b5d6103",b)};
    var v=ReadBatch(req,RpcUrl,1,2);if(!MultiEvidence.CodeResult(v[0]))throw new Exception("Bytecode ND");p.NoCode=((string)v[0]).Length<=2;if(p.NoCode)throw new Exception("Endereco sem bytecode, confirmado no RPC");if(!MultiEvidence.UInt256(v[3]).HasValue||!MultiEvidence.UInt256(v[4]).HasValue)throw new Exception("Slots de proxy ND");p.HasCode=true;p.Owner=MultiEvidence.WordAddress(v[1]);var paused=MultiEvidence.UInt256(v[2]);p.Paused=paused==0?(bool?)false:paused==1?(bool?)true:null;p.Implementation=MultiEvidence.WordAddress(v[3]);p.Admin=MultiEvidence.WordAddress(v[4]);p.Proxy=(IsAddress(p.Implementation)&&!MultiEvidence.BurnAddress(p.Implementation))||(IsAddress(p.Admin)&&!MultiEvidence.BurnAddress(p.Admin));
    string code=((string)v[0]).ToLowerInvariant();p.Selectors=string.Join("|",new[]{"40c10f19","a0712d68","8da5cb5b","5c975abb"}.Where(x=>code.IndexOf("63"+x,StringComparison.Ordinal)>=0));
    p.Issue="Getters, slots e seletores indicativos; nao comprovam ausencia de mint/blacklist ou venda livre";
   }catch(Exception e){p.Issue=e.Message;}
   DiagnosticsLog.Write("permissions_rpc","ca,bloco,bytecode,owner,paused,proxy_indicio,implementation,admin,seletores_indicios,resultado",t.Address,p.Block,p.HasCode,p.Owner,p.Paused,p.Proxy,p.Implementation,p.Admin,p.Selectors,p.Issue);return t;
  }

  static object Rpc(string method,object[] args){return Behind(()=>Limited(RpcUrl,method,()=>RpcNow(method,args)));}
  static object RpcNow(string method,object[] args){
   var sw=Stopwatch.StartNew();
   try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.ContentType]="application/json";w.Encoding=Encoding.UTF8;
    var asked=DateTime.UtcNow;string raw=w.UploadString(RpcUrl,"POST",Serializer().Serialize(new {jsonrpc="2.0",id=1,method=method,@params=args}));Clock(w,new Uri(RpcUrl).Host,asked);var j=Serializer().DeserializeObject(raw);
    if(V(j,"error")!=null||V(j,"result")==null){var issue=RpcException.Of(I(V(j,"error"),"code"),S(V(j,"error"),"message"));RpcIssue(new Uri(RpcUrl).Host,method,issue);throw issue;}
    var value=V(j,"result");bool empty=value is System.Collections.IList&&A(value).Count==0;DiagnosticsLog.Api("bsc-rpc.publicnode.com",method,"",empty?method=="eth_getLogs"?"RPC OK / sem eventos":"RPC OK / vazio":"RPC OK",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(raw),false,empty);return value;}}
   catch(Exception e){DiagnosticsLog.Api("bsc-rpc.publicnode.com",method,"",DiagnosticsLog.ErrorCode(e),sw.ElapsedMilliseconds,0,true);HttpIssue("bsc-rpc.publicnode.com",method,e);throw;}}
  static string Topic(string a){return "0x"+a.Substring(2).ToLowerInvariant().PadLeft(64,'0');}
  static string Recipient(object log){var ts=A(V(log,"topics"));if(ts.Count<3)return "";var x=Convert.ToString(ts[2]);return x!=null&&x.Length==66?"0x"+x.Substring(26).ToLowerInvariant():"";}
  public static List<string> News(){
   var sw=Stopwatch.StartNew();try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.UserAgent]="BNB-Intelligence-Research/4.0";w.Encoding=Encoding.UTF8;string xml=w.DownloadString("https://cointelegraph.com/rss");if(xml.Length>2000000)throw new Exception("RSS excede limite");var list=new List<string>();
    foreach(Match item in Regex.Matches(xml,@"<item(?:\s[^>]*)?>[\s\S]*?</item>",RegexOptions.IgnoreCase)){var m=Regex.Match(item.Value,@"<title(?:\s[^>]*)?>([\s\S]*?)</title>",RegexOptions.IgnoreCase);if(!m.Success)continue;string title=WebUtility.HtmlDecode(m.Groups[1].Value.Replace("<![CDATA[","").Replace("]]>","")).Trim();title=Regex.Replace(title,"<[^>]*>","");if(title.Length>0)list.Add(title.Substring(0,Math.Min(260,title.Length)));if(list.Count>=25)break;}
    if(list.Count==0)throw new Exception("RSS sem titulos");DiagnosticsLog.Api("cointelegraph.com","/rss","","RSS OK",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(xml),false);return list;
   }}catch(Exception e){DiagnosticsLog.Api("cointelegraph.com","/rss","",DiagnosticsLog.ErrorCode(e),sw.ElapsedMilliseconds,0,true);throw;}
  }
  public static Token AuditSecurity(Token t){
   try{Security(t);t.SecurityIssue=null;}catch(Exception e){t.SecuritySeen=DateTime.MinValue;t.SecurityIssue=e.Message;DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","GoPlus",t.Address,t.Pair,"Auditoria: "+DiagnosticsLog.ErrorCode(e));}return t;
  }
  public static Token AuditDeep(Token t,bool priority=false){
   if(!t.RecentChain||!t.CreatorRecipients.HasValue)Investigate(t);
   if(!t.FreshMigration)Migration(t);
   if(!t.FreshChart||t.CandleCount<12)Chart(t,priority);
   return t;
  }
  public static void ParseAlternative(Token t,object j){
   if(!IsAddress(t.Address)||!IsAddress(t.Pair)||!string.Equals(S(V(j,"token"),"address"),t.Address,StringComparison.OrdinalIgnoreCase)||!string.Equals(S(j,"pairAddress"),t.Pair,StringComparison.OrdinalIgnoreCase)||S(V(j,"pair"),"chainId")!="56")throw new Exception("Resposta alternativa sem identidade BSC/par/CA confirmada");
   bool sim=V(j,"simulationSuccess") is bool&&(bool)V(j,"simulationSuccess");
   object h=V(V(j,"honeypotResult"),"isHoneypot");
   int? honey=h is bool?((bool)h?1:0):(int?)null;
   var tax=V(j,"simulationResult");var buy=N(tax,"buyTax");var sell=N(tax,"sellTax");
   bool critical=A(V(V(j,"summary"),"flags")).Any(f=>string.Equals(S(f,"severity"),"critical",StringComparison.OrdinalIgnoreCase));
   // Retain critical evidence for this exact pair if a later response is incomplete.
   bool prior=t.SameAltPair;
   if(prior&&(!sim||!honey.HasValue)){critical=critical||t.AltCritical||t.AltSellTax>=50;if(t.AltHoney==1)honey=1;}
   t.AltPair=t.Pair;t.AltDex=t.Dex;t.AltSeen=DateTime.UtcNow;t.AltSimulation=sim;t.AltHoney=honey;t.AltCritical=critical;
   t.AltBuyTax=sim&&buy>=0&&buy<=100?buy:null;t.AltSellTax=sim&&sell>=0&&sell<=100?sell:null;
   t.AltIssue=sim?null:"Simulacao de compra/venda nao confirmada";
  }
  public static Token AuditAlternative(Token t){
   try{if(!ObservationResearch.MarketQuote(t))throw new Exception("Cotacao sem par verificavel");
    ParseAlternative(t,Get("https://api.honeypot.is/v2/IsHoneypot?address="+t.Address+"&chainID=56&pair="+t.Pair));
   }catch(Exception e){t.AltIssue=e.Message;}return t;
  }
  public static Token AuditAll(Token t){AuditSecurity(t);if(t.NeedsAlternative&&ObservationResearch.MarketQuote(t))AuditAlternative(t);if(PoolIdentity.Executable(t)){if(t.RecentSecurity&&PaperProfile.Missing(t).Length==0&&IsAddress(t.Creator))VerifyHolders(t);AuditPermissions(t);var q=GeckoQuote(t);var state=WatchRules.Cross(t,q);t.ConfirmedPrice=new PriceProof{Address=t.Address,Pair=t.Pair,Dex=t.Dex,State=state,Seen=q.Seen,PrimarySeen=t.Seen,Primary=t.Price,Secondary=q.Price,PrimaryLiq=t.Liquidity,SecondaryLiq=q.Liquidity};}return AuditDeep(t);}
 }
}
