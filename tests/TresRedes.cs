using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The invented market of tests/MultichainRedes.cs, with what the scanner of round P2 asks more: the reserves of Uniswap V2, V3, V4 and PumpSwap, the factories and the coin of each network.
 // Rule = the failure of the test for one question. Null = the source answers normally.
 public sealed class TriWorld:ISpareWeb {
  public readonly NetWorld W;public TriWorld():this(new NetWorld()){}public TriWorld(NetWorld w){W=w;}public Func<WebAsk,WebAnswer> Rule;public readonly List<WebAsk> Asked=new List<WebAsk>();readonly object gate=new object();
  public readonly Dictionary<string,double> Virtual=new Dictionary<string,double>(),Factor=new Dictionary<string,double>();public readonly HashSet<string> Empty=new HashSet<string>(),Idle=new HashSet<string>();public readonly Dictionary<string,string> Hook=new Dictionary<string,string>();public int Fee=3000,Short;public readonly List<object[]> Made=new List<object[]>();public double FeedLate=60;
  // What the migration account of Pump.fun signed, oldest first. Creates = the market was made here. Hidden = the node does not have the transaction yet.
  public sealed class Move {public string Id;public DateTime At;public NetWorld.Pool Pool;public bool Failed,Creates=true,Hidden;}
  public readonly List<Move> Moves=new List<Move>();
  public Move Migrate(NetWorld.Pool p,bool creates=true){var m=new Move{Id="assinatura"+Moves.Count,At=Now,Pool=p,Creates=creates};Moves.Add(m);return m;}public bool NoPositions;public bool Live;
  public DateTime Now{get{return Live?DateTime.UtcNow:W.Now;}}public double Seconds{get{return W.Seconds;}}
  public string Refusal(WebAsk a){return null;}
  public static WebAnswer Fails(AskIssue issue,string why,int status=0){return new WebAnswer{Issue=issue,Why=why,Status=status};}
  public WebAnswer Ask(WebAsk a){
   lock(gate)Asked.Add(a);var r=Rule==null?null:Rule(a);if(r==null)r=TooMany(a);if(r==null){lock(gate){if(Live)W.Now=DateTime.UtcNow;string text=Reply(a);r=text==null?Fails(AskIssue.Transient,"sem resposta simulada"):new WebAnswer{Text=text,Status=200};}}r.AskedAt=r.ReceivedAt=Now;r.LatencyMs=80;return r;
  }
  // What the public nodes of Solana answered on 01/01/2027 to a question with more accounts than they take.
  public static WebAnswer TooMany(WebAsk a){
   if(a.Body==null||a.Body.IndexOf("getMultipleAccounts",StringComparison.Ordinal)<0)return null;int most=a.Url.Contains("solana-rpc.publicnode.com")?10:a.Url.Contains("solanavibestation")?5:100;
   foreach(var q in (object[])SpareWeb.Json(a.Body)){var d=(Dictionary<string,object>)q;if((string)d["method"]=="getMultipleAccounts"&&((object[])((object[])d["params"])[0]).Length>most){var no=Fails(AskIssue.BadRequest,"HTTP 403",403);no.OnlyMethod=true;return no;}}return null;
  }
  public int Count(Func<WebAsk,bool> which){lock(gate)return Asked.Count(which);}
  static object O(params object[] kv){return NetWorld.Obj(kv);}static bool Has(Dictionary<string,double> d,string k){return d.ContainsKey(k);}
  public NetWorld.Pool Add(string chain,int n,string format=null,double price=.002,double liquidity=40000){
   var p=W.Add(chain,n,null,price,liquidity);if(format=="v4"){p.Pair="0x"+(n+1).ToString("x64");p.Quote=NetMoney.Native;Hook[p.Pair]=NetMoney.Native;}if(format!=null&&chain==Chains.Ethereum)p.Label=format;if(chain==Chains.Solana&&format!=null)p.Dex=format;if(chain==Chains.Solana&&p.Dex=="pumpswap")Virtual[p.Pair]=30;return p;
  }
  // Paying side, and price of the chain. The declared one moves up to 2% around it.
  double Paid(NetWorld.Pool p){return Empty.Contains(p.Pair)?0:p.Liquidity/2/p.Coin;}double Native(NetWorld.Pool p){return p.Native*(Has(Factor,p.Pair)?Factor[p.Pair]:1);}
  public static string Hex(double v){var b="";while(v>=1){int x=(int)(v%16);b="0123456789abcdef"[x]+b;v=Math.Floor(v/16);}return b.PadLeft(64,'0');}
  static string Pad(string a){return a.Substring(2).ToLowerInvariant().PadLeft(64,'0');}
  public WebAnswer Raw(WebAsk a){string text=Reply(a);return text==null?Fails(AskIssue.Transient,"sem resposta simulada"):new WebAnswer{Text=text,Status=200};}
  string Reply(WebAsk a){
   var u=new Uri(a.Url);var s=u.AbsolutePath.Trim('/').Split('/');
   if(u.Host==NetAccess.DexHost){
    if(s[0]=="latest"){var all=s[4].Split(',').SelectMany(pair=>{var j=(Dictionary<string,object>)SpareWeb.Json(W.Web.Reply(new WebAsk{Chain=a.Chain,Url="https://"+u.Host+"/latest/dex/pairs/"+s[3]+"/"+pair}));return j["pairs"] as object[]??new object[0];}).ToArray();return NetWorld.Json(O("schemaVersion","1.0.0","pairs",all.Length==0?null:(object)all));}
    if(s[0]!="tokens"&&s[0]!="token-profiles"&&s[0]!="token-boosts")return "[]";return W.Web.Reply(a);
   }
   var asks=(object[])SpareWeb.Json(a.Body);if(a.Chain==W.Down)return null;return NetWorld.Json(asks.Select(q=>{var d=(Dictionary<string,object>)q;object r=Node(a.Chain,(string)d["method"],(object[])d["params"]);var e=r as Exception;return e!=null?O("jsonrpc","2.0","id",d["id"],"error",O("code",3,"message",e.Message)):O("jsonrpc","2.0","id",d["id"],"result",r);}).ToArray());
  }
  public object Accounts(string chain,object[] ids){return O("context",O("slot",W.Node(chain,"getSlot",null)),"value",ids.Select(x=>Account((string)x)).ToArray());}
  object Node(string chain,string method,object[] p){
   if(method=="getSignaturesForAddress"&&(string)p[0]==PumpMigrations.Authority){
    var how=(Dictionary<string,object>)p[1];var all=Moves.AsEnumerable().Reverse();if(how.ContainsKey("until"))all=all.TakeWhile(m=>m.Id!=(string)how["until"]);
    return all.Take(Convert.ToInt32(how["limit"])).Select(m=>O("signature",m.Id,"slot",380000000L,"blockTime",(long)(m.At-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds,"err",m.Failed?O("InstructionError",1):null)).ToArray();
   }
   if(method=="getTransaction"){
    if(Convert.ToInt32(((Dictionary<string,object>)p[1])["maxSupportedTransactionVersion"])<1)return new Exception("Transaction version (1) is not supported");var m=Moves.Single(x=>x.Id==(string)p[0]);if(m.Hidden)return null;var made=new byte[70];new byte[]{0xe9,0x92,0xd1,0x8e,0xcf,0x68,0x40,0xbc}.CopyTo(made,0);made[69]=1;
    return O("version",1,"transaction",O("message",O("instructions",new[]{O("programId","6EF8rrecthR5Dkzon8Nwu78hRvfCKubJ14M5uBEwF6P","data","YQq8B6nbicx","accounts",new[]{PumpMigrations.Authority})})),"meta",O("err",null,"innerInstructions",m.Creates?new object[]{O("index",2,"instructions",new object[]{O("program","spl-token","parsed",O("type","transfer")),O("programId",NetChainReader.PumpSwap,"data",Chains.ToBase58(made),"accounts",new[]{m.Pool.Pair,NetWorld.Sol(9001),NetWorld.Sol(9002),m.Pool.Token,m.Pool.Quote})})}:new object[0]));
   }
   if(method=="getMultipleAccounts"&&(string)((Dictionary<string,object>)p[1])["encoding"]=="base64")return Accounts(chain,(object[])p[0]);
   if(method=="eth_getLogs"&&((Dictionary<string,object>)p[0])["address"] is object[]){
    var q=(Dictionary<string,object>)p[0];long from=Convert.ToInt64((string)q["fromBlock"],16),to=Convert.ToInt64((string)q["toBlock"],16);return Made.Where(m=>(long)m[0]>=from&&(long)m[0]<=to).Select(m=>{string f=(string)m[1],b="0x"+((long)m[0]).ToString("x");Func<object,string> w=x=>"0x"+Pad((string)x);
     return f=="v2"?O("address",NetChainReader.FactoryV2,"blockNumber",b,"topics",new[]{NetChainReader.MadeV2,w(m[2]),w(m[3])},"data","0x","removed",false):f=="v3"?O("address",NetChainReader.FactoryV3,"blockNumber",b,"topics",new[]{NetChainReader.MadeV3,w(m[2]),w(m[3]),"0x"+Hex(3000)},"data","0x","removed",false):O("address",NetChainReader.ManagerV4,"blockNumber",b,"topics",new[]{NetChainReader.MadeV4,(string)m[4],w(m[2]),w(m[3])},"data","0x"+Hex(3000)+Hex(60)+Pad((string)m[5])+Hex(1)+Hex(1),"removed",false);}).ToArray();}
   if(method!="eth_call")return W.Node(chain,method,p);var call=(Dictionary<string,object>)p[0];string at=(string)call["to"],data=(string)call["data"],what=data.Substring(0,10);
   if(at==NetChainReader.EthFeed)return "0x"+Hex(1)+Hex(3000e8)+Hex(1)+Hex((Now.AddSeconds(-FeedLate)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds)+Hex(1);
   if(at==NetChainReader.PositionsV4){var m=W.Pools.FirstOrDefault(x=>x.Label=="v4"&&x.Pair.Substring(2,50)==data.Substring(10,50));if(m==null||NoPositions)return "0x"+new string('0',320);bool f=string.CompareOrdinal(m.Token,m.Quote)<0;return "0x"+Pad(f?m.Token:m.Quote)+Pad(f?m.Quote:m.Token)+Hex(Fee)+Hex(60)+Pad(Hook[m.Pair]);}
   var v4=at==NetChainReader.StateView?W.Pools.FirstOrDefault(x=>x.Pair=="0x"+data.Substring(10)):null;var pool=v4??W.Pools.FirstOrDefault(x=>x.Pair==at);
   if(what=="0x70a08231"){var m=W.Pools.FirstOrDefault(x=>x.Pair=="0x"+data.Substring(data.Length-40));if(m==null)return "0x";return "0x"+Hex(at==m.Quote?Paid(m)*1e18:Paid(m)/Native(m)*Math.Pow(10,m.Decimals));}
   if(pool!=null){
    bool first=string.CompareOrdinal(pool.Token,pool.Quote)<0;double y=Paid(pool)*1e18,x=pool.Liquidity/2/pool.Coin/Native(pool)*Math.Pow(10,pool.Decimals),root=Math.Sqrt(Native(pool)*1e18/Math.Pow(10,pool.Decimals));if(!first)root=1/root;double active=Idle.Contains(pool.Pair)?0:first?y/root:y*root;
    if(what=="0x0dfe1681")return "0x"+Pad(first?pool.Token:pool.Quote);if(what=="0xd21220a7")return "0x"+Pad(first?pool.Quote:pool.Token);if(what=="0xddca3f43")return "0x"+Hex(Fee);if(what=="0x0902f1ac")return "0x"+(first?Hex(x)+Hex(y):Hex(y)+Hex(x))+Hex(1);
    if(what=="0x3850c7bd")return "0x"+Hex(root*79228162514264337593543950336.0)+string.Concat(Enumerable.Repeat(Hex(1),6));if(what=="0xc815641c")return "0x"+Hex(root*79228162514264337593543950336.0)+Hex(1)+Hex(0)+Hex(Fee);if(what=="0x1a686502"||what=="0xfa6793d5")return "0x"+Hex(active);
   }return W.Node(chain,method,p);
  }
  static byte[] Id(string text){return Chains.Base58(text);}public static string Vault(string pair,bool quote){var b=Id(pair);b[1]^=(byte)(quote?85:42);return Chains.ToBase58(b);}
  static void Put(byte[] to,int at,double v,int size){for(int i=0;i<size;i++){to[at+i]=(byte)(v%256);v=Math.Floor(v/256);}}
  static object Bytes(string owner,byte[] b){return O("owner",owner,"lamports",1,"data",new[]{Convert.ToBase64String(b),"base64"});}
  static object Held(string mint,string owner,double raw){var b=new byte[165];Id(mint).CopyTo(b,0);Id(owner).CopyTo(b,32);Put(b,64,Math.Round(raw),8);return Bytes(NetChainReader.TokenProgram,b);}
  object Account(string id){
   if(id==NetChainReader.SolClock){var b=new byte[40];Put(b,0,Convert.ToDouble(W.Node(Chains.Solana,"getSlot",null)),8);Put(b,32,Convert.ToDouble(W.Node(Chains.Solana,"getBlockTime",null)),8);return Bytes("Sysvar1111111111111111111111111111111111111",b);}
   string wsol=Chains.Find(Chains.Solana).Wrapped,usdc="EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v";if(id==NetChainReader.SolVault)return Held(wsol,NetWorld.Sol(9000),50000e9);if(id==NetChainReader.SolUsdcVault)return Held(usdc,NetWorld.Sol(9000),7500000e6);
   var mint=W.Pools.FirstOrDefault(x=>x.Token==id);if(mint!=null||id==wsol){var b=new byte[82];b[44]=(byte)(mint==null?9:mint.Decimals);b[45]=1;return Bytes(NetChainReader.TokenProgram,b);}
   foreach(var p in W.Pools.Where(x=>x.Dex=="pumpswap")){
    double more=Has(Virtual,p.Pair)?Virtual[p.Pair]:0;if(p.Pair==id){var b=new byte[Short>0?Short:301];Id(p.Token).CopyTo(b,43);Id(p.Quote).CopyTo(b,75);Id(Vault(p.Pair,false)).CopyTo(b,139);Id(Vault(p.Pair,true)).CopyTo(b,171);if(b.Length>=261)Put(b,245,Math.Round(more*1e9),16);return Bytes(NetChainReader.PumpSwap,b);}
    if(Vault(p.Pair,true)==id)return Held(p.Quote,p.Pair,Paid(p)*1e9);if(Vault(p.Pair,false)==id)return Held(p.Token,p.Pair,(p.Liquidity/2/p.Coin+more)/Native(p)*Math.Pow(10,p.Decimals));
   }return null;
  }
  // ---- The two networks, in the rhythm of the threads of the window: exits each 2 s, scan each 5 s.
  public NetRadar Radar;public NetScanner Open(string chain,string folder=null){if(Radar==null)Radar=new NetRadar(StudiesP2.Networks,()=>Seconds);return new NetScanner(chain,Radar,folder,()=>Now,()=>Seconds);}
  public void Run(double seconds,params NetScanner[] all){for(double end=Seconds+seconds;Seconds<end;W.Pass(1)){long t=(long)Seconds;foreach(var s in all){if(t%2==0)s.Exits();if(t%5==0)s.Step(true);}}}
  public static AssetKey Key(NetWorld.Pool p){return new AssetKey(p.Token,p.Pair,p.Dex,p.Chain);}
  public static bool Dex(WebAsk a){return a.Url.Contains(NetAccess.DexHost);}
 }
 public partial class MainForm {
  static partial void TriTests(Dictionary<string,Action> to,FakeNet net){
   to["p2 scanner reservas"]=TriReserves;to["p2 scanner lista"]=TriLists;to["p2 scanner mercados"]=TriMarkets;to["p2 scanner posicoes"]=TriHeld;to["p2 scanner confirmar"]=TriConfirm;to["p2 scanner isolamento"]=TriApart;to["p2 scanner cota"]=()=>TriQuota(net);to["p2 scanner seguir"]=TriTrail;to["p2 scanner novos"]=TriNew;to["p2 scanner linhas"]=TriThreads;to["p2 scanner janela"]=()=>TriWindow(net);NodeTests(to,net);
  }
  static void Tri(Action<TriWorld> test){P2Clean();try{var w=new TriWorld();SpareWeb.Now=w;test(w);}finally{P2Clean();}}
  static bool Close(double? a,double b,double part=1e-4){return a.HasValue&&Math.Abs(a.Value/b-1)<=part;}

  // Each format gives the price, the depth and the fee that the pool was made with. The numbers of the pool are written by the test, and never by the code that reads them.
  static void TriReserves(){Tri(w=>{
   foreach(var id in new[]{"11111111111111111111111111111111","So11111111111111111111111111111111111111112",NetChainReader.PumpSwap})Check(Chains.ToBase58(Chains.Base58(id))==id,"base58 ida e volta: "+id);
   var eth=w.Open(Chains.Ethereum);var e=new NetChainReader(eth.Net,eth.Scan);var sol=w.Open(Chains.Solana);var s=new NetChainReader(sol.Net,sol.Scan);
   Func<NetWorld.Pool,NetQuote> quote=p=>new NetQuote{Key=TriWorld.Key(p),QuoteToken=p.Quote,Labels=p.Label==null?new string[0]:new[]{p.Label}};
   var v2=w.Add(Chains.Ethereum,1);var back=w.Add(Chains.Ethereum,2);back.Token="0xf"+back.Token.Substring(3);var v3=w.Add(Chains.Ethereum,3,"v3");var back3=w.Add(Chains.Ethereum,4,"v3");back3.Token="0xf"+back3.Token.Substring(3);back3.Decimals=9;var v4=w.Add(Chains.Ethereum,5,"v4");
   foreach(var p in new[]{v2,back,v3,back3,v4}){
    var r=e.Pool(quote(p));Check(r.Ok&&r.Pool!=null&&r.Pool.BaseDecimals==p.Decimals&&r.Pool.QuoteDecimals==18&&r.Pool.First==(string.CompareOrdinal(p.Token,p.Quote)<0),p.Label+" conferido no contrato: "+r.Why+string.Join(";",r.Whys));var x=e.Read(new[]{r.Pool}).Rows.Values.Single();
    Check(Close(x.Native,p.Native)&&Close(x.Depth,p.Liquidity/2/p.Coin)&&x.Block==w.W.Block&&x.At==w.Now,"preco e profundidade "+p.Label+": "+x.Native+" "+x.Depth);Check(p.Label=="v4"?!x.Paid.HasValue:Close(x.Paid,p.Liquidity/2/p.Coin),"o V4 divide um contrato: o saldo dele nao e o do mercado");Check(p.Label=="v2"?x.Fee==null:Close(x.Fee,.3),"taxa declarada "+p.Label+": "+x.Fee);
   }
   Check(e.Pool(quote(v4)).Pool.Hook==NetMoney.Native,"gancho do V4 lido no contrato publico");w.NoPositions=true;Check(e.Pool(quote(v4)).Pool.Hook==null,"sem registro, o gancho e desconhecido, e nao ausente");w.NoPositions=false;
   var three=e.Read(new[]{e.Pool(quote(v2)).Pool,e.Pool(quote(v3)).Pool,e.Pool(quote(v4)).Pool});Check(three.Rows.Count==3&&three.Rows.Values.All(x=>Close(x.Native,v2.Native)),"tres formatos em uma pergunta");
   w.Idle.Add(v3.Pair);var idle=e.Read(new[]{e.Pool(quote(v3)).Pool}).Rows.Values.Single();Check(!idle.Native.HasValue&&idle.Why!=null&&idle.Paid>0,"sem liquidez ativa nao ha preco, e o saldo continua lido");
   var wrong=quote(v2);wrong.Key=new AssetKey(NetWorld.Evm(77),v2.Pair,"uniswap",Chains.Ethereum);Check(e.Pool(wrong).Pool==null&&e.Pool(wrong).Ok,"mercado que negocia outro ativo e recusado");
   Check(NetChainReader.FormatOf(new NetQuote{Key=TriWorld.Key(v2),Labels=new string[0]})==null,"formato que a fonte nao disse e desconhecido");
   w.W.BlockLate=600;Check(e.Read(new[]{e.Pool(quote(v2)).Pool}).Fault==NetFault.Stale,"bloco atrasado nao vira preco");w.W.BlockLate=5;
   // PumpSwap: without the virtual reserve the price would be wrong by its size.
   var pump=w.Add(Chains.Solana,1);double real=pump.Liquidity/2/pump.Coin;var got=s.Pool(quote(pump));Check(got.Ok&&got.Pool!=null&&got.Pool.BaseDecimals==6&&got.Pool.QuoteDecimals==9&&got.Pool.VaultQuote==TriWorld.Vault(pump.Pair,true),"PumpSwap: "+got.Why+string.Join(";",got.Whys));
   var y=s.Read(new[]{got.Pool}).Rows.Values.Single();Check(Close(y.Native,pump.Native)&&Close(y.Paid,real)&&Close(y.Depth,real+30)&&y.Fee==null,"o preco soma a reserva virtual, e o saldo real nao: "+y.Native+" "+y.Paid+" "+y.Depth);
   w.Short=230;w.Virtual[pump.Pair]=0;var old=s.Read(new[]{got.Pool}).Rows.Values.Single();Check(Close(old.Native,pump.Native)&&Close(old.Depth,real),"conta antiga nao tem o campo");w.Short=0;
   var many=Enumerable.Range(10,10).Select(i=>w.Add(Chains.Solana,i)).ToArray();int before=w.Asked.Count;var ten=s.Pool(many.Select(quote).Concat(new[]{quote(w.Add(Chains.Solana,40,"raydium"))}).ToArray());Check(w.Asked.Count==before+1&&ten.Pools.Take(10).All(x=>x!=null)&&ten.Pools[10]==null&&ten.Whys[10]!=null,"dez mercados em uma consulta, e o formato sem leitura fica com motivo");
   var cs=s.Coin();var ce=e.Coin();Check(Close(cs.Usd,150)&&Close(ce.Usd,3000),"moeda das duas redes pela cadeia: "+cs.Usd+" "+ce.Usd);w.FeedLate=3*3600;Check(e.Coin().Fault==NetFault.Stale&&e.Coin().Usd==null,"cotacao antiga da moeda nao serve");
   // The answers without use.
   Func<object,object> ctx=v=>SpareWeb.Json(NetWorld.Json(NetWorld.Obj("context",NetWorld.Obj("slot",5),"value",v)));long slot;
   Check(PublicApi.NetAccounts(ctx(new object[]{null}),1,out slot)[0]==null&&slot==5&&PublicApi.NetAccounts(ctx(new object[]{null}),2,out slot)==null&&PublicApi.NetAccounts(null,1,out slot)==null&&PublicApi.NetAccounts(ctx(new object[]{NetWorld.Obj("owner","x","data",new[]{"@@","base64"})}),1,out slot)==null&&PublicApi.NetAccounts(ctx(new object[]{NetWorld.Obj("owner","x","data",new[]{"AAAA","base58"})}),1,out slot)==null,"contas em formato estranho");
   w.Rule=a=>new WebAnswer{Text="[]",Status=200};Check(!s.Read(new[]{got.Pool}).Ok&&!e.Pool(quote(v2)).Ok,"resposta vazia e falha");
  });}

  static void TriLists(){Tri(w=>{
   var radar=w.Radar=new NetRadar(StudiesP2.Networks,()=>w.Seconds);var sol=w.Open(Chains.Solana);var eth=w.Open(Chains.Ethereum);w.Add(Chains.Solana,1);w.Add(Chains.Ethereum,1);w.W.Add(Chains.Bsc,1);
   var r=radar.Poll(sol.Scan);Check(r.Ok&&radar.Take(Chains.Solana).Length==1&&radar.Take(Chains.Ethereum).Length==1&&radar.Take(Chains.Solana).Length==0,"uma resposta serve as duas redes, e cada uma le uma vez");
   while(radar.Poll(eth.Scan)!=null){}int asked=w.Count(TriWorld.Dex);Check(asked==radar.Feeds.Length&&w.Asked.All(a=>a.Chain==Chains.Ethereum||a.Chain==Chains.Solana),"cada lista e pedida uma vez: "+asked);w.W.Pass(59);Check(radar.Poll(sol.Scan)==null,"nada antes do prazo");w.W.Pass(2);Check(radar.Poll(sol.Scan)!=null&&radar.Poll(eth.Scan)==null,"so a lista vencida, e so por uma rede");
   // One network without room: the other one asks. A list that fails is asked again soon.
   w.W.Pass(61);w.Rule=a=>a.Chain==Chains.Solana?TriWorld.Fails(AskIssue.Busy,"a cota desta rede acabou neste minuto"):null;Check(radar.Poll(sol.Scan).Waits&&radar.Poll(eth.Scan).Ok,"a rede sem cota passa a vez");w.W.Pass(301);w.Rule=a=>TriWorld.Fails(AskIssue.Transient,"HTTP 503",503);Check(!radar.Poll(sol.Scan).Ok&&radar.Feeds.Sum(f=>f.Bad)==1,"falha contada");
   w.Rule=a=>new WebAnswer{Text="{\"erro\":1}",Status=200};Check(!radar.Poll(sol.Scan).Ok,"pagina de erro nao e lista vazia");
   w.Rule=null;foreach(var c in StudiesP2.Networks)Check(NetMoney.Known(Chains.Find(c),Chains.Find(c).Wrapped)&&!NetMoney.Known(Chains.Find(c),NetWorld.Id(c,9))&&!NetMoney.Known(Chains.Find(c),null),"moedas conhecidas: "+c);Check(NetMoney.IsCoin(eth.Net,NetMoney.Native)&&!NetMoney.IsCoin(sol.Net,NetMoney.Native),"a moeda nativa do V4 so existe na Ethereum");
  });}

  static void TriMarkets(){Tri(w=>{
   var sol=w.Open(Chains.Solana);var eth=w.Open(Chains.Ethereum);var both=new[]{sol,eth};var p=w.Add(Chains.Solana,1);var q=w.Add(Chains.Ethereum,1);var other=w.Add(Chains.Solana,2);other.Quote=NetWorld.Sol(700);var points=new List<MarketPoint>();MarketFeed.Listen("teste",points.Add);
   Func<NetScanner,NetWorld.Pool,NetSeen> of=(s,x)=>s.Candidates().SingleOrDefault(c=>c.Key.Equals(TriWorld.Key(x)));Check(sol.Rules!=eth.Rules&&sol.Rules.StartsWith(NetScanner.Version),"cada rede tem as suas regras");
   w.Run(840,both);foreach(var x in new[]{Tuple.Create(sol,p),Tuple.Create(eth,q)}){
    var seen=of(x.Item1,x.Item2);Check(seen!=null&&seen.Why==null&&seen.KnownMoney&&seen.From.Contains("perfil")&&seen.Created.HasValue&&seen.Quote.Volume5>0,"mercado encontrado: "+x.Item1.Chain);var series=seen.Series;double longest=series.Zip(series.Skip(1),(a,b)=>(b.Received-a.Received).TotalSeconds).Max();
    Check((series.Last().Received-series[0].Received).TotalMinutes>=12&&longest<=60&&series.All(s=>s.Usable&&s.Volume5.HasValue),"doze minutos seguidos, uma leitura por minuto: "+longest);Check(seen.Quote.DepthUsd>0&&seen.Quote.RealUsd>0&&seen.Quote.DepthAt.HasValue&&(w.Now-seen.Quote.DepthAt.Value).TotalMinutes<=NetScanner.ProofMinutes,"profundidade dos candidatos lida na cadeia: "+x.Item1.Chain);
   }
   Check(of(sol,other)!=null&&!of(sol,other).KnownMoney,"cotado em outro token: avisado");Check(points.Select(x=>x.Asset.Chain).Distinct().Count()==2&&points.All(x=>MarketPoint.Flaw(x)==null),"tudo publicado para os outros estudos");
   Check(sol.Health().State=="observando"&&sol.Health().Working&&eth.Health().Known==1,"situacao");Check(!sol.Price(TriWorld.Key(q)).Ok&&sol.Price(TriWorld.Key(q)).Why!=null,"uma rede nao responde pela outra");
   // The source stops: the price ends, with a reason, and it never comes back as a new one.
   w.Rule=a=>TriWorld.Dex(a)?TriWorld.Fails(AskIssue.Transient,"tempo esgotado"):null;w.Run(100,both);Check(both.All(s=>s.Candidates().All(c=>c.Quote==null&&c.Why!=null))&&!sol.Price(TriWorld.Key(p)).Ok&&sol.Health().LastFault!=null,"preco antigo nao vira atual: "+sol.Price(TriWorld.Key(p)).Why);w.W.Pass(400);w.Rule=null;w.Run(400,both);Check(of(sol,p).Why==null&&of(eth,q).Why==null,"volta sozinha");
   // Without a price, without liquidity, frozen, or a jump that nobody confirmed.
   Action<string,string> bad=(why,what)=>{var c=of(sol,p);Check(c!=null&&c.Quote==null&&(why==null||c.Why==why),what+": "+(c==null?"sem mercado":c.Why));};
   p.Liquidity=0;w.Run(200,both);bad("liquidez zero","liquidez zero");p.Liquidity=40000;w.Run(200,both);Check(of(sol,p).Why==null,"e volta");p.Still=true;w.Run(700,both);bad(NetQuality.Frozen,"cotacao parada");p.Still=false;w.Run(200,both);Check(of(sol,p).Why==null,"e volta quando anda");
   double was=of(sol,p).Quote.Price.Value;int n=of(sol,p).Series.Length;p.Price*=31;p.Native*=31;bool held=false;for(int i=0;i<90&&!held;i++){w.Run(1,both);held=of(sol,p).Why==NetQuality.Jump;}Check(held,"o salto espera a segunda leitura");w.Run(120,both);Check(of(sol,p).Quote.Price>was*25,"confirmado, vira preco");
   // Another pool takes the token: the series of the first one ends there.
   p.Hidden=true;var next=w.Add(Chains.Solana,50,null,.004);next.Token=p.Token;w.Run(200,both);Check(of(sol,p)==null&&of(sol,next)!=null&&of(sol,next).Series.All(x=>x.Key.Pair==next.Pair)&&of(sol,next).Series.Length<n,"mudanca de mercado comeca outra serie");
   // A token that has no market yet is asked again, and enters when it has one.
   var late=w.Add(Chains.Ethereum,60);w.W.Web.Reply=Hide(w.W.Web.Reply,late.Token,()=>late.Tick<0);late.Tick=-1;late.Still=true;w.Run(120,both);Check(of(eth,late)==null,"sem mercado, espera");late.Still=false;late.Tick=1;w.Run(300,both);Check(of(eth,late)!=null,"entra quando o mercado aparece");
   // More than fits: the limit holds, and what is held never leaves.
   eth.Hold(new[]{TriWorld.Key(q)});for(int i=100;i<420;i++)w.Add(Chains.Ethereum,i,null,.002,100+i);w.Run(1500,eth);Check(eth.Candidates().Length<=NetScanner.Most+2&&eth.Candidates().Any(c=>c.Key.Equals(TriWorld.Key(q)))&&eth.Counts.ContainsKey("sem_vaga"),"limite de mercados: "+eth.Candidates().Length);
  });}
  // One token that the source lists and still has no market.
  static Func<WebAsk,string> Hide(Func<WebAsk,string> from,string token,Func<bool> hidden){return a=>{string t=from(a);if(t==null||!hidden()||!a.Url.Contains("/tokens/v1/"))return t;return NetWorld.Json(((object[])SpareWeb.Json(t)).Where(x=>(string)((Dictionary<string,object>)((Dictionary<string,object>)x)["baseToken"])["address"]!=token).ToArray());};}

  static void TriHeld(){
   foreach(var chain in StudiesP2.Networks)Tri(w=>{
    var s=w.Open(chain);var p=w.Add(chain,1);var key=TriWorld.Key(p);w.Run(30,s);s.Hold(new[]{key,null});Check(s.HeldCount==1&&s.Held()[0].Equals(key),"uma posicao");w.Run(40,s);
    var a=s.Price(key);Check(a.Ok&&a.Origin=="cadeia"&&(w.Now-a.At).TotalSeconds<=12&&Close(a.Price,p.Price,.02)&&a.Quote.DepthUsd>0&&a.Quote.RealUsd>0&&a.Quote.Block>0,"a posicao vem da cadeia, com profundidade: "+chain+" "+a.Why+" "+a.Origin);
    Func<double,double[]> ages=seconds=>{var all=new List<double>();for(int i=0;i<seconds;i++){w.Run(1,s);var x=s.Price(key);all.Add(x.Ok?(w.Now-x.At).TotalSeconds:999);}return all.ToArray();};
    int mark=w.Asked.Count;var age=ages(120);Check(age.Max()<=12,"nunca mais velha que 12 s: "+age.Max());Check(w.Asked.Skip(mark).Count(x=>x.Exit&&TriWorld.Dex(x))<=9&&w.Asked.Skip(mark).Count(x=>x.Exit&&!TriWorld.Dex(x))<=14,"consultas das saidas por dois minutos: "+w.Asked.Skip(mark).Count(x=>x.Exit&&TriWorld.Dex(x))+" "+w.Asked.Skip(mark).Count(x=>x.Exit&&!TriWorld.Dex(x)));
    // DEX Screener falls for ten minutes: the exits go on by the chain. The coin in dollars comes from the chain too, when the last one gets old.
    w.Rule=x=>TriWorld.Dex(x)?TriWorld.Fails(AskIssue.Limited,"HTTP 429",429):null;age=ages(900);Check(age.Max()<=12&&s.Counts.ContainsKey("moeda_pela_cadeia"),"DEX Screener fora por 15 min: "+age.Max());p.Price*=.5;p.Native*=.5;w.Run(12,s);Check(Close(s.Price(key).Price,p.Price,.02),"a queda aparece em 12 s, sem o DEX Screener");
    w.Rule=null;w.W.Pass(1);w.Run(60,s);w.Rule=x=>TriWorld.Dex(x)?null:TriWorld.Fails(AskIssue.Transient,"tempo esgotado");age=ages(600);Check(age.Skip(40).Max()<=20&&s.Price(key).Origin!="cadeia","a rede fora: segue pelo DEX Screener: "+age.Skip(40).Max());
    w.Rule=x=>TriWorld.Fails(AskIssue.Transient,"tempo esgotado");w.Run(60,s);Check(!s.Price(key).Ok&&s.Price(key).Why!=null&&s.Price(key).Quote==null,"as duas fora: sem preco, com motivo: "+s.Price(key).Why);w.Rule=null;w.Run(60,s);Check(s.Price(key).Ok,"volta sozinha");
    // Empty in the chain, while DEX Screener goes on with the last price.
    w.Empty.Add(p.Pair);w.Run(14,s);var none=s.Price(key);Check(!none.Ok&&none.Quote!=null&&none.Quote.RealUsd==0&&none.Quote.DepthAt.HasValue&&none.Price==null,"pool vazio nao tem preco, e vem com a prova: "+none.Why);var cross=s.Cross(key);Check(!cross.Ok&&cross.Quote.RealUsd==0&&cross.Quote.DepthAt==w.Now&&cross.Origin=="cadeia","a segunda fonte confirma");
    w.Rule=x=>TriWorld.Dex(x)?null:TriWorld.Fails(AskIssue.Transient,"tempo esgotado");var fails=s.Cross(key);Check(!fails.Ok&&(fails.Quote==null||fails.Quote.RealUsd!=0),"falha de leitura nunca vem como pool vazio");w.Rule=null;w.Empty.Clear();w.Run(100,s);Check(s.Price(key).Ok,"e volta se havia leitura errada");
    // A chain that never agrees with the declared price is not used; one that starts to disagree is left after two minutes.
    w.Factor[p.Pair]=1.6;w.Run(200,s);Check(s.Price(key).Ok&&s.Price(key).Origin!="cadeia"&&s.Counts.ContainsKey("cadeia_recusada"),"leitura que se afasta por mais de 2 min e recusada: "+s.Price(key).Origin);w.Factor.Clear();w.Run(40,s);Check(s.Price(key).Origin=="cadeia","volta quando as duas concordam");
    w.Factor[p.Pair]=4;w.Run(11,s);Check(!(s.Price(key).Price>p.Price*3),"alta de tres vezes espera a segunda leitura");w.Factor.Clear();
    if(chain==Chains.Ethereum)foreach(var format in new[]{"v3","v4"}){var z=w.Add(chain,format=="v3"?70:71,format);var kz=TriWorld.Key(z);s.Hold(new[]{kz});w.Run(40,s);Check(s.Price(kz).Quote.DepthUsd>0,"com liquidez ativa");w.Idle.Add(z.Pair);w.Run(40,s);var no=s.Price(kz);string why;Check(no.Origin!="cadeia"&&no.Quote.DepthUsd==0&&no.Quote.RealUsd==null&&NetMath.Pool(no.Quote,true,out why)==null,format+" sem liquidez ativa: a profundidade antiga nao fica, e a venda nao tem conta: "+no.Origin+" "+no.Quote.DepthUsd);w.Idle.Clear();w.Run(20,s);Check(s.Price(kz).Quote.DepthUsd>0,"e volta");}
    s.Hold(new AssetKey[0]);mark=w.Asked.Count;w.Run(60,s);Check(w.Asked.Skip(mark).All(x=>!x.Exit)&&!s.Holding,"sem posicao, nada das saidas e pedido");
    // A position of before: this session never saw the market, and the network is turned off.
    var b=w.Add(chain,2);var old=w.Open(chain);old.Hold(new[]{TriWorld.Key(b)});for(int i=0;i<40;i++){if(i%2==0)old.Exits();old.Step(false);w.W.Pass(1);}Check(old.Price(TriWorld.Key(b)).Ok&&old.Candidates().Length==0,"posicao antiga, com a rede desligada, continua cotada");
    // Eleven positions fit in the same questions.
    var many=Enumerable.Range(20,11).Select(i=>TriWorld.Key(w.Add(chain,i))).ToArray();old.Hold(many);w.Run(60,old);Check(many.All(k=>old.Price(k).Ok&&old.Price(k).Origin=="cadeia"),"onze posicoes: "+many.Count(k=>old.Price(k).Ok));
    // A format without a reading stays with the declared price, and says it.
    var plain=w.Add(chain,90,chain==Chains.Solana?"raydium":"v1");old.Hold(new[]{TriWorld.Key(plain)});w.Run(40,old);Check(old.Price(TriWorld.Key(plain)).Origin!="cadeia"&&old.Price(TriWorld.Key(plain)).Ok&&!old.Cross(TriWorld.Key(plain)).Ok,"formato sem leitura: so uma fonte, e dito assim");
   });
  }

  static void TriConfirm(){
   foreach(var chain in StudiesP2.Networks)foreach(var format in chain==Chains.Solana?new[]{"pumpswap"}:new[]{"v2","v3","v4"})Tri(w=>{
    var s=w.Open(chain);var p=w.Add(chain,1,format);var key=TriWorld.Key(p);w.Run(20,s);var f=s.Fresh(key);Check(f.Ok&&f.At==w.Now&&f.Origin!="cadeia"&&f.Quote.DepthUsd>0&&f.Quote.DepthAt==w.Now&&f.Quote.Volume5>0&&f.Quote.RealUsd>0,format+": cotacao nova com profundidade "+f.Why);Check(format=="v3"||format=="v4"?Close(f.Quote.FeePct,.3):f.Quote.FeePct==null,"taxa: "+f.Quote.FeePct);
    var c=s.Cross(key);Check(c.Ok&&c.Origin=="cadeia"&&c.Origin!=s.Price(key).Origin&&Close(c.Price,f.Price.Value,.03),"a segunda fonte e outra: "+c.Why);s.Hold(new[]{key});w.Run(30,s);Check(s.Price(key).Origin=="cadeia"&&s.Cross(key).Ok&&s.Cross(key).Origin!="cadeia","quando o preco e o da cadeia, a segunda e a declarada");s.Hold(null);w.Run(6,s);
    if(format=="v4"){w.Hook[p.Pair]="0x"+new string('9',40);var t=w.Open(chain);w.Run(20,t);Check(t.Fresh(key).Quote.FeePct==null,"gancho desconhecido: a taxa nao e conhecida");}
    // Each failure has a reason, and never a price.
    w.Rule=a=>TriWorld.Dex(a)?TriWorld.Fails(AskIssue.Busy,"a cota desta rede acabou neste minuto"):null;var no=s.Fresh(key);Check(!no.Ok&&no.Why.Contains("cota"),"sem cota: "+no.Why);w.Rule=a=>TriWorld.Dex(a)?null:TriWorld.Fails(AskIssue.Transient,"tempo esgotado");w.W.Pass(1);f=s.Fresh(key);Check(f.Ok&&!s.Cross(key).Ok,"sem a rede, a segunda fonte falha e diz: "+s.Cross(key).Why);w.Rule=null;w.W.Pass(30);
    p.Hidden=true;Check(!s.Fresh(key).Ok,"mercado que saiu da fonte");p.Hidden=false;w.W.Pass(1);w.Empty.Add(p.Pair);var empty=s.Fresh(key);Check(format=="v4"?!s.Cross(key).Ok&&!(s.Cross(key).Quote!=null&&s.Cross(key).Quote.RealUsd==0):!empty.Ok&&empty.Quote.RealUsd==0,"pool vazio "+format+": "+empty.Why);w.Empty.Clear();
    // A key that nobody announced is quoted and then forgotten. Another network and an incomplete one are refused.
    var x=w.Add(chain,5,format);x.Born=w.Now.AddDays(9);Check(s.Fresh(TriWorld.Key(x)).Ok&&s.Candidates().All(y=>!y.Key.Equals(TriWorld.Key(x))),"pedido avulso nao vira candidato");int known=s.Health().Known;w.Run(400,s);Check(s.Health().Known==known-1,"e nao fica na memoria");s.Fresh(TriWorld.Key(x));x.Born=w.Now.AddMinutes(-5);w.Run(150,s);Check(s.Candidates().Any(y=>y.Key.Equals(TriWorld.Key(x))&&y.From!=null),"se a lista o anuncia depois, vira candidato");
    Check(!s.Fresh(new AssetKey(NetWorld.Evm(1),NetWorld.Evm(2),"x",Chains.Bsc)).Ok&&!s.Fresh(null).Ok&&!s.Cross(null).Ok&&!s.Price(null).Ok,"mercado invalido");
   });
  }

  // One network silent, refused or full: the other one and the exits of both do not lose one turn.
  static void TriApart(){
   foreach(var down in StudiesP2.Networks)foreach(var how in new Func<WebAnswer>[]{()=>TriWorld.Fails(AskIssue.Transient,"tempo esgotado"),()=>TriWorld.Fails(AskIssue.Limited,"HTTP 429",429),()=>new WebAnswer{Text="<html>erro</html>",Status=200}})Tri(w=>{
    var all=StudiesP2.Networks.Select(c=>w.Open(c)).ToArray();var keys=StudiesP2.Networks.ToDictionary(c=>c,c=>TriWorld.Key(w.Add(c,1)));foreach(var c in StudiesP2.Networks)w.Add(c,2);w.Run(60,all);foreach(var s in all)s.Hold(new[]{keys[s.Chain]});w.Run(40,all);
    // Everything that the scan of this network asks fails. Its own exits and the other network go on.
    w.Rule=a=>a.Chain==down&&!a.Exit?how():null;double worst=0;for(int i=0;i<600;i++){w.Run(1,all);foreach(var s in all){var p=s.Price(keys[s.Chain]);worst=Math.Max(worst,p.Ok?(w.Now-p.At).TotalSeconds:999);}}Check(worst<=12,"saidas das duas redes: "+worst);
    var other=all.Single(s=>s.Chain!=down);var bad=all.Single(s=>s.Chain==down);Check(other.Candidates().All(c=>c.Why==null)&&other.Health().Working&&other.Health().LastFault==null,"a outra rede nao perdeu nada: "+other.Health().LastFault);Check(bad.Health().LastFault!=null&&bad.Candidates().Any(c=>c.Why!=null),"a que falhou diz o motivo: "+bad.Health().LastFault);
    // Now the whole network, exits too.
    w.Rule=a=>a.Chain==down?how():null;w.Run(120,all);Check(!bad.Price(keys[down]).Ok&&other.Price(keys[other.Chain]).Ok&&other.Candidates().All(c=>c.Why==null),"a rede inteira fora nao para a outra");w.Rule=null;w.Run(900,all);Check(all.All(s=>s.Candidates().All(c=>c.Why==null)&&s.Price(keys[s.Chain]).Ok),"recupera sozinha: "+string.Join("; ",all.SelectMany(s=>s.Candidates()).Where(c=>c.Why!=null).Select(c=>c.Why)));
   });
   // A source that throws is only a failure.
   Tri(w=>{var s=w.Open(Chains.Solana);w.Add(Chains.Solana,1);w.Rule=a=>{throw new IOException("x");};w.Run(30,s);Check(s.Health().LastFault!=null&&s.Candidates().Length==0,"defeito no acesso e uma falha da fonte");});
  }

  // SpareWeb itself, with an invented counter: the places of the exits, and their own pauses.
  static void TriQuota(FakeNet net){
   double t=0;string url="https://api.dexscreener.com/latest/dex/pairs/solana/"+SolPair;Func<string,bool,WebAsk> ask=(c,exit)=>new WebAsk{Study=exit?StudiesP2.Positions:StudiesP2.Operate(c),Chain=c,Url=url,Priority=StudyPriority.Position,Exit=exit};string S=Chains.Solana,E=Chains.Ethereum;Func<SpareWeb> open=()=>new SpareWeb(()=>t,k=>true);
   Func<SpareWeb,string,bool,int> fill=(w,c,exit)=>{int n=0;while(w.Refusal(ask(c,exit))==null&&n<100){w.Ask(ask(c,exit));n++;}return n;};
   try{
    PublicApi.ResetLimits();var x=open();Check(fill(x,S,false)==12&&x.InMinute(NetAccess.DexHost,S)==12,"sem posicao, a parte da rede e a de antes");t+=61;x.Need(NetAccess.DexHost,S,4);int scan=fill(x,S,false),exits=fill(x,S,true);Check(scan==8&&exits>=4,"com posicao, quatro lugares ficam para as saidas: "+scan+" "+exits);
    // Every scan together, with the agent above its part, still leaves the places.
    t+=61;x.Need(NetAccess.DexHost,E,4);for(int i=0;i<40;i++)x.Heard(new object[]{NetAccess.DexHost,"","","",0,0,false,false,"util"});int used=new[]{S,E}.Sum(c=>fill(x,c,false));Check(used<=12&&fill(x,S,true)>=4&&fill(x,E,true)>=4,"o agente gastou 40 e as saidas ainda perguntam: "+used);t+=61;x.Need(NetAccess.DexHost,S,0);x.Need(NetAccess.DexHost,E,0);Check(fill(x,S,false)==12,"sem posicao, os lugares voltam");
    // A 429 to the scan does not silence the exits. A 429 to them is obeyed.
    x=open();x.Need(NetAccess.DexHost,S,4);lock(net.Limited)net.Limited.Add("dexscreener");net.RetryAfter=null;Check(x.Ask(ask(S,false)).Issue==AskIssue.Limited&&x.Refusal(ask(S,false))!=null&&x.Refusal(ask(E,false))!=null&&x.Refusal(ask(S,true))==null&&x.Refusal(ask(E,true))==null,"429 no scanner: as saidas perguntam por si");
    Check(x.Ask(ask(S,true)).Issue==AskIssue.Limited&&x.Refusal(ask(S,true))!=null&&x.Refusal(ask(E,true))!=null,"429 nas saidas: esperam");t+=4;Check(x.Refusal(ask(S,true))!=null,"por cinco segundos");t+=1.5;Check(x.Refusal(ask(S,true))==null&&x.Refusal(ask(S,false))!=null,"e voltam antes do scanner");for(int i=0;i<6;i++){x.Ask(ask(S,true));t+=31;Check(x.Refusal(ask(S,true))==null,"nunca mais que 30 s sem pedido da fonte");}
    net.RetryAfter="200";x.Ask(ask(S,true));t+=199;Check(x.Refusal(ask(S,true))!=null,"Retry-After dito as saidas e obedecido");t+=2;Check(x.Refusal(ask(S,true))==null,"e nao mais que ele");lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;
    // Failures: three of the scan do not stop the exits, and the ones of the exits rest at most 30 seconds.
    x=open();lock(net.Broken)net.Broken.Add("dexscreener");for(int i=0;i<3;i++)x.Ask(ask(S,false));Check(x.Refusal(ask(S,false))!=null&&x.Refusal(ask(S,true))==null,"falhas do scanner nao param as saidas");for(int i=0;i<6;i++){x.Ask(ask(S,true));t+=30.5;Check(x.Refusal(ask(S,true))==null,"falha das saidas descansa pouco");}Check(x.Refusal(ask(E,true))==null,"e so nesta rede");lock(net.Broken)net.Broken.Clear();
    // The agent was limited: the exits try once each 30 seconds.
    x=open();Check(!Studies.All.Any(z=>z.Key==StudiesP2.Positions)&&Studies.On(StudiesP2.Positions),"a cotacao das posicoes nao pode ser desligada");
   }finally{lock(net.Limited)net.Limited.Clear();lock(net.Broken)net.Broken.Clear();net.RetryAfter=null;PublicApi.ResetLimits();P2Clean();}
  }

  static void TriTrail(){Tri(w=>{
   Studies.Use(new Dictionary<string,bool>{{StudiesP2.After,true}});
   var s=w.Open(Chains.Solana);var p=w.Add(Chains.Solana,1);var key=TriWorld.Key(p);var heard=new List<MarketPoint>();MarketFeed.Listen("teste",x=>{if(x.Asset.Equals(key))heard.Add(x);});w.Run(30,s);s.Follow(key,w.Now.AddHours(1));heard.Clear();w.Run(3500,s);
   Check(heard.Count(x=>x.PriceUsd.HasValue)>=40&&heard.Zip(heard.Skip(1),(a,b)=>(b.KnownAt-a.KnownAt).TotalSeconds).Max()<=90,"o vendido continua cotado: "+heard.Count);Check(w.Asked.Count(a=>a.Study==StudiesP2.After)>=40&&w.Asked.Where(a=>a.Study==StudiesP2.After).All(a=>a.Priority==StudyPriority.Background&&!a.Exit),"com a sobra da cota");
   w.Run(200,s);Check(!s.Following,"o prazo acaba");Studies.Use(new Dictionary<string,bool>{{StudiesP2.After,false}});s.Follow(key,w.Now.AddHours(1));int mark=w.Asked.Count;w.Run(200,s);Check(w.Asked.Skip(mark).All(a=>a.Study!=StudiesP2.After),"desligado, nao pergunta");Studies.Use(new Dictionary<string,bool>{{StudiesP2.After,true}});
   for(int i=100;i<100+NetScanner.FollowMost+5;i++)s.Follow(TriWorld.Key(w.Add(Chains.Solana,i)),w.Now.AddDays(9));Check(s.Counts["acompanhamento_sem_vaga"]>=5,"o limite recusa, e conta");s.Follow(null,w.Now.AddHours(1));s.Follow(new AssetKey(NetWorld.Evm(1),NetWorld.Evm(2),"x",Chains.Ethereum),w.Now.AddHours(1));Check(s.Health().Known<=NetScanner.Most+NetScanner.FollowMost,"nada de fora entra");
   // The scan is off and what was sold goes on.
   mark=w.Asked.Count;for(int i=0;i<60;i++){s.Step(false);w.W.Pass(5);}Check(w.Asked.Skip(mark).Any()&&w.Asked.Skip(mark).All(a=>a.Study==StudiesP2.After),"rede desligada: so o acompanhamento");
  });}

  static void TriNew(){Tri(w=>{
   var s=w.Open(Chains.Ethereum);var reader=new NetChainReader(s.Net,s.Scan);long top=w.W.Block;string weth=s.Net.Wrapped,a=NetWorld.Evm(5001),b=NetWorld.Evm(5002),c=NetWorld.Evm(5003),hook="0x"+new string('9',40),id="0x"+new string('7',64);
   w.Made.Add(new object[]{top-3,"v2",a,weth});w.Made.Add(new object[]{top-2,"v3",weth,b});w.Made.Add(new object[]{top-1,"v4",NetMoney.Native,c,id,hook});w.Made.Add(new object[]{top,"v2",a,b});w.Made.Add(new object[]{top-500,"v2",NetWorld.Evm(5009),weth});
   var r=reader.NewPools(0);Check(r.Ok&&r.Pools==4&&r.Other==1&&r.Missed==0&&r.To==top&&r.Rows.Select(x=>x.Token).SequenceEqual(new[]{a,b,c})&&r.Hooks[id]==hook,"tres formatos, e o par sem moeda conhecida fica fora: "+r.Pools+" "+r.Other+" "+r.Why);
   w.W.Pass(12*10);w.Made.Add(new object[]{top+5,"v2",NetWorld.Evm(5010),weth});r=reader.NewPools(top+1);Check(r.Rows.Single().Token==NetWorld.Evm(5010)&&r.To==w.W.Block,"so o que falta ler");w.W.Pass(12*1000);r=reader.NewPools(top+11);Check(r.Missed==700&&r.To==w.W.Block,"buraco grande e contado, e nao escondido: "+r.Missed);
   int calls=0;w.Rule=x=>x.Body.Contains("eth_getLogs")&&++calls>=2?TriWorld.Fails(AskIssue.Transient,"tempo esgotado"):null;long from=w.W.Block-250;r=reader.NewPools(from);Check(!r.Ok&&r.To==from+99,"o que ja foi lido nao e pedido de novo: "+r.To);w.Rule=null;
   Check(PublicApi.NetMade(null,1,2)==null&&PublicApi.NetMade(new object[]{NetWorld.Obj("address",NetChainReader.FactoryV2,"blockNumber","0x1","topics",new object[]{NetChainReader.MadeV2},"data","0x")},1,2)==null&&PublicApi.NetMade(new object[]{NetWorld.Obj("address",hook,"blockNumber","0x1","topics",new object[]{NetChainReader.MadeV2,"0x"+new string('1',64),"0x"+new string('2',64)},"data","0x")},1,2)==null,"evento estranho recusa a leitura inteira");
   // From the factory to a candidate.
   var p=w.Add(Chains.Ethereum,80,"v4");p.Born=w.Now.AddDays(1);w.Made.Add(new object[]{w.W.Block+3,"v4",NetMoney.Native,p.Token,p.Pair,NetMoney.Native});w.Run(180,s);var seen=s.Candidates().SingleOrDefault(x=>x.Key.Pair==p.Pair);Check(seen!=null&&seen.From=="pool novo v4","mercado novo da Uniswap V4 vira candidato sem estar em lista nenhuma");Check(!new NetChainReader(Chains.Find(Chains.Solana),w.Open(Chains.Solana).Scan).NewPools(0).Ok,"a Solana nao tem esta leitura, e diz");
  });}

  static bool Until(double seconds,Func<bool> ok){var clock=System.Diagnostics.Stopwatch.StartNew();while(clock.Elapsed.TotalSeconds<seconds){if(ok())return true;System.Threading.Thread.Sleep(20);}return ok();}
  // The real threads: the scan of Solana hangs, and nobody else waits for it.
  static void TriThreads(){
   P2Clean();var release=new System.Threading.ManualResetEvent(false);var turns=new List<NetTurns>();try{
    var w=new TriWorld{Live=true};SpareWeb.Now=w;var keys=StudiesP2.Networks.ToDictionary(c=>c,c=>{var p=w.Add(c,1);p.Born=DateTime.UtcNow.AddMinutes(-5);return TriWorld.Key(p);});bool on=true;var crashes=new List<string>();var radar=new NetRadar(StudiesP2.Networks,()=>0);
    w.Rule=a=>{if(a.Chain==Chains.Solana&&!a.Exit)release.WaitOne(20000);return null;};foreach(var c in StudiesP2.Networks)turns.Add(new NetTurns(new NetScanner(c,radar,null),()=>on,(x,e)=>{lock(crashes)crashes.Add(x);}));var sol=turns[0].Scanner;var eth=turns[1].Scanner;
    foreach(var t in turns){t.Wake(true);t.Scanner.Hold(new[]{keys[t.Scanner.Chain]});}Check(Until(4,()=>sol.Price(keys[Chains.Solana]).Ok&&eth.Price(keys[Chains.Ethereum]).Ok&&eth.Health().Working),"com o scanner da Solana parado, a Ethereum e as saidas das duas andam");Check(w.Count(a=>a.Chain==Chains.Solana&&!a.Exit)==1&&sol.Candidates().Length==0,"o scanner da Solana ainda espera");
    int mark=w.Count(a=>a.Exit&&a.Chain==Chains.Solana);var clock=System.Diagnostics.Stopwatch.StartNew();var read=sol.Price(keys[Chains.Solana]);sol.Candidates();sol.Health();Check(clock.ElapsedMilliseconds<200,"ler da memoria nao espera a internet");release.Set();on=false;foreach(var t in turns)t.Scanner.Hold(null);
    // A defect in one turn is told, and only delays that network.
    var broken=new NetTurns(new NetScanner(Chains.Ethereum,new NetRadar(StudiesP2.Networks,()=>0),"\0invalida"),()=>true,(x,e)=>{lock(crashes)crashes.Add(x);});turns.Add(broken);broken.Wake(true);Check(Until(4,()=>broken.Faults>0)&&crashes.Contains("Scanner Ethereum"),"defeito registrado, sem derrubar o programa");
   }finally{release.Set();foreach(var t in turns)t.Stop();P2Clean();}
  }

  static void TriWindow(FakeNet net){
   P2Clean();try{
    var w=new TriWorld{Live=true};SpareWeb.Now=w;var keys=StudiesP2.Networks.ToDictionary(c=>c,c=>{foreach(int i in new[]{1,2,3})w.Add(c,i).Born=DateTime.UtcNow.AddMinutes(-5);return TriWorld.Key(w.W.Pools.Last());});string dir=NewFolder();
    using(var f=Open(dir)){
     Check(f.tri.Count==2&&StudiesP2.Networks.All(c=>NetDesks.Scanner(c)!=null)&&NetDesks.Scanner(Chains.Bsc)==null,"duas redes registradas, e a BNB Chain fica com o agente");f.TriTick(DateTime.UtcNow);System.Threading.Thread.Sleep(100);Check(w.Asked.Count==0&&!Directory.Exists(f.TriFolder(Chains.Solana))&&!f.ChainReports().Any(r=>r.Front=="P2-B"),"desligadas, nada perguntam, nada gravam e nada relatam");
     string cash=P0Book(f);Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true}});f.TriTick(DateTime.UtcNow);Check(Until(5,()=>f.tri[0].Scanner.Candidates().Length==3)&&w.Asked.All(a=>a.Chain==Chains.Solana)&&f.tri[1].Scanner.Candidates().Length==0,"ligar uma rede liga so ela");
     Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.Ethereum,true}});f.TriTick(DateTime.UtcNow);Check(Until(6,()=>f.tri[1].Scanner.Candidates().Length>0),"as duas andam juntas: "+f.tri[1].Scanner.Health().LastFault);Check(P0Book(f)==cash&&f.tokens.Count==0,"a carteira e a lista da BNB Chain nao sabem delas");
     f.Go("Laboratório",12);f.roundSections.Index=f.roundPages.FindIndex(p=>p.Title=="Scanner");f.RenderTri();Check(f.triGrid.Rows.Count==2&&f.triMarkets.Rows.Count==3,"tela: "+f.triGrid.Rows.Count+" "+f.triMarkets.Rows.Count);f.triPick.SelectedIndex=1;f.RenderTri();Check(f.triMarkets.Rows.Count>0,"tela da Ethereum");
     Check(f.ChainReports().Any(r=>r.Front=="P2-B"&&r.Text.Contains("Solana: observando")&&r.Text.Contains("Não compra nem vende")),"relatorio");string stage=NewFolder();f.TriExport(stage);var files=Directory.GetFiles(stage,"*",SearchOption.AllDirectories);Check(files.Length>=1&&files.All(x=>{string text=File.ReadAllText(x);return text.Contains("hora_utc,rede,regras")&&text.IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0;}),"exportacao sem caminho do computador");
     // The node of the person is kept in the window, and its address is in no table, no report and no package.
     f.triPick.SelectedIndex=0;f.triOwn.Text="http://no-errado.exemplo.com/CHAVE-DE-TESTE-9f31";f.TriOwn(f.triOwn.Text);Check(OwnNode.Of(Chains.Solana)==null&&f.triOwn.Text!="","endereco recusado fica no campo para corrigir");f.triOwn.Text="https://no-de-teste.exemplo.com/CHAVE-DE-TESTE-9f31";f.TriOwn(f.triOwn.Text);Check(OwnNode.Of(Chains.Solana)!=null&&f.triOwn.Text==""&&f.triOwn.Box.UseSystemPasswordChar&&f.triNodes.Rows.Count==SolanaAdapter.Public().Length+1,"o no proprio aparece na lista: "+f.triNodes.Rows.Count);
     string seen=string.Join("\n",f.triNodes.Rows.Cast<DataGridViewRow>().SelectMany(r=>r.Cells.Cast<DataGridViewCell>()).Select(c=>Convert.ToString(c.Value)))+f.TriText()+f.triOwnNote.Text;Check(seen.Contains(OwnNode.Label),"com o nome generico");string open=NewFolder();f.ExportChainStudies(open);var inside=Directory.GetFiles(open,"*",SearchOption.AllDirectories);
     Check(inside.Length>0&&File.Exists(Path.Combine(dir,OwnNode.FileName))&&inside.All(x=>Path.GetFileName(x)!=OwnNode.FileName)&&inside.Select(x=>File.ReadAllText(x)).Concat(new[]{seen}).All(x=>!x.Contains("CHAVE-DE-TESTE")&&!x.Contains("no-de-teste.exemplo")),"a exportacao dos estudos nao leva o endereco nem a chave");f.TriOwn("");Check(OwnNode.Of(Chains.Solana)==null&&!File.Exists(Path.Combine(dir,OwnNode.FileName)),"retirado");
     // Off again: a position goes on, and the scan stops.
     Studies.Use(new Dictionary<string,bool>());f.tri[0].Scanner.Hold(new[]{keys[Chains.Solana]});f.TriTick(DateTime.UtcNow);int scans=w.Count(a=>!a.Exit);Check(Until(6,()=>w.Count(a=>a.Exit&&TriWorld.Dex(a))>=1&&w.Count(a=>a.Exit&&!TriWorld.Dex(a))>=1)&&f.tri[0].Scanner.Price(keys[Chains.Solana]).Ok,"rede desligada: a posicao continua cotada");
    }
    int after=w.Asked.Count;System.Threading.Thread.Sleep(2300);Check(w.Asked.Count==after,"fechado, nada mais e perguntado");
    // The disk: a full one does not stop the prices, and the limit of space takes the oldest.
    var t=new TriWorld();SpareWeb.Now=t;string bad=NewFolder();Directory.Delete(bad,true);File.WriteAllText(bad,"nao e pasta");var s=t.Open(Chains.Solana,bad);var q=t.Add(Chains.Solana,1);t.Run(30,s);Check(s.Fault!=null&&s.Price(TriWorld.Key(q)).Ok&&s.Health().State==s.Fault,"sem disco, o preco continua e a falha aparece: "+s.Fault);
    File.Delete(bad);Directory.CreateDirectory(bad);foreach(var day in new[]{"20200101","20200102"})using(var file=File.Create(Path.Combine(bad,"scanner-"+day+".csv")))file.SetLength(NetScanner.Quota-1000);t.Add(Chains.Solana,2);t.Run(400,s);Check(s.Fault==null&&!File.Exists(Path.Combine(bad,"scanner-20200101.csv"))&&File.ReadAllLines(Path.Combine(bad,"scanner-"+t.Now.ToString("yyyyMMdd")+".csv")).Length>1,"volta a gravar, dentro do limite");
   }finally{OwnNode.Forget();P2Clean();}
  }
 }
}
