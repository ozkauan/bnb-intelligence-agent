using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // An invented market in three networks, with a clock that the test moves. It answers what the public sources answer, in their format.
 public sealed class NetWorld {
  public sealed class Pool {public string Chain,Token,Pair,Dex,Symbol,Quote,Label;public double Price,Native,Liquidity,Coin;public double? LiqBase,LiqQuote;public DateTime Born;public bool Hidden,Still;public int Decimals=18;public long Tick;}
  public DateTime Now=new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc);public double Seconds;public readonly List<Pool> Pools=new List<Pool>();public readonly FakeWeb Web=new FakeWeb();
  public string EthereumSays="0x1",SolanaSays,Down;public double BlockLate=5;public string Raw;public bool NoSwaps;public readonly Dictionary<string,int> Asked=new Dictionary<string,int>();
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;static readonly DateTime zero=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
  public NetWorld(){SolanaSays=Chains.Find(Chains.Solana).Proof;Web.At=Now;Web.Reply=Reply;}
  public void Pass(double seconds){Now=Now.AddSeconds(seconds);Seconds+=seconds;Web.At=Now;}
  public static string Evm(int n){return "0x"+n.ToString("x8")+new string('a',32);}
  const string Letters="123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
  public static string Sol(int n){var b="7xKXtg2CW87d97TXJSDpbD5jBkheTqA83TZRuJosgAsU".ToCharArray();for(int i=30;n>0;i++,n/=58)b[i]=Letters[n%58];return new string(b);}
  public static string Id(string chain,int n){return chain==Chains.Solana?Sol(n):Evm(n);}
  public Pool Add(string chain,int n,string symbol=null,double price=.002,double liquidity=20000){
   var c=Chains.Find(chain);double coin=chain==Chains.Ethereum?3000:chain==Chains.Solana?150:800;var p=new Pool{Chain=chain,Token=Id(chain,2*n+1),Pair=Id(chain,2*n+2),Dex=chain==Chains.Solana?"pumpswap":chain==Chains.Ethereum?"uniswap":"pancakeswap",Label=chain==Chains.Solana?null:"v2",Symbol=symbol??chain.Substring(0,3).ToUpperInvariant()+n,Quote=c.Wrapped,Price=price,Native=price/coin,Coin=coin,Liquidity=liquidity,Born=Now.AddMinutes(-3),Decimals=chain==Chains.Solana?6:18};Pools.Add(p);return p;
  }
  public static string Json(object x){return new JavaScriptSerializer{MaxJsonLength=50000000}.Serialize(x);}
  static Dictionary<string,object> O(params object[] kv){var d=new Dictionary<string,object>();for(int i=0;i<kv.Length;i+=2)d[(string)kv[i]]=kv[i+1];return d;}
  object Row(Pool p){
   if(!p.Still)p.Tick=(long)(Now-zero).TotalSeconds;double wave=1+.02*Math.Sin(p.Tick/600.0+p.Token.GetHashCode()%7);double price=p.Price*wave;double y=p.LiqQuote??p.Liquidity/2/p.Coin,x=p.LiqBase??y/(price/p.Coin);
   return O("chainId",p.Chain,"dexId",p.Dex,"pairAddress",p.Pair,"labels",p.Label==null?new string[0]:new[]{p.Label},"baseToken",O("address",p.Token,"name","Teste "+p.Symbol,"symbol",p.Symbol),"quoteToken",O("address",p.Quote,"symbol","Q"),"priceNative",(price/p.Coin).ToString("R",Inv),"priceUsd",price.ToString("R",Inv),
    "txns",O("m5",O("buys",3+p.Tick%5,"sells",2)),"volume",O("m5",100+p.Tick%977),"priceChange",O("m5",1.5),"liquidity",O("usd",p.Liquidity,"base",x,"quote",y),"marketCap",1000000,"pairCreatedAt",(p.Born-zero).TotalMilliseconds);
  }
  string Reply(WebAsk a){
   lock(Asked){int n;Asked.TryGetValue(a.Chain,out n);Asked[a.Chain]=n+1;}if(a.Chain==Down)return null;if(Raw!=null)return Raw;var u=new Uri(a.Url);var s=u.AbsolutePath.Trim('/').Split('/');
   if(u.Host==NetAccess.DexHost){
    if(s[0]=="token-profiles"||s[0]=="token-boosts")return Json(Pools.Where(p=>!p.Hidden&&p.Born<=Now).OrderByDescending(p=>p.Born).Select(p=>O("chainId",p.Chain,"tokenAddress",p.Token)).ToArray());
    if(s[0]=="tokens"){var set=s[3].Split(',');return Json(Pools.Where(p=>p.Chain==s[2]&&!p.Hidden&&set.Contains(p.Token)).Select(Row).ToArray());}
    if(s[0]=="latest"){var one=Pools.Where(p=>p.Chain==s[3]&&!p.Hidden&&p.Pair==s[4]).Select(Row).ToArray();return Json(O("schemaVersion","1.0.0","pairs",one.Length==0?null:(object)one));}return null;
   }
   var asks=(object[])SpareWeb.Json(a.Body);return Json(asks.Select(q=>{var d=(Dictionary<string,object>)q;object r=Node(a.Chain,(string)d["method"],(object[])d["params"]);var e=r as Exception;return e!=null?O("jsonrpc","2.0","id",d["id"],"error",O("code",3,"message",e.Message)):O("jsonrpc","2.0","id",d["id"],"result",r);}).ToArray());
  }
  public static string Word(double v){return ((long)v).ToString("x").PadLeft(64,'0');}
  static string Big(double units,int decimals){double v=units*Math.Pow(10,decimals);var b="";while(v>=1){int x=(int)(v%16);b="0123456789abcdef"[x]+b;v=Math.Floor(v/16);}return b.PadLeft(64,'0');}
  static string Address(string a){return a.Substring(2).PadLeft(64,'0');}
  public long Block{get{return 20000000+(long)((Now-new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc)).TotalSeconds/12);}}
  TriWorld Bytes; // the accounts by their bytes are the ones of the test of the scanner
  public object Node(string chain,string method,object[] p){
   long unix=(long)(Now.AddSeconds(-BlockLate)-zero).TotalSeconds;
   switch(method){
    case "eth_chainId":return EthereumSays;case "getGenesisHash":return SolanaSays;case "eth_gasPrice":return "0x3b9aca00"; // 1 gwei
    case "eth_getBlockByNumber":return O("number","0x"+Block.ToString("x"),"timestamp","0x"+unix.ToString("x"),"hash","0x"+new string('1',64),"parentHash","0x"+new string('2',64));
    case "eth_getLogs":{if(NoSwaps)return new object[0];string at=(string)((Dictionary<string,object>)p[0])["address"];return Enumerable.Range(0,4).Select(i=>(object)O("address",at,"blockNumber","0x"+(Block-i).ToString("x"),"logIndex","0x"+i,"transactionHash","0x"+(i+1).ToString("x64"),"blockHash","0x"+new string('1',64),"data","0x","topics",new[]{SwapCodec.SwapV2})).ToArray();}
    case "eth_getTransactionReceipt":return O("gasUsed","0x222e0","effectiveGasPrice","0x77359400"); // 140,000 of gas, 2 gwei
    case "eth_call":{var call=(Dictionary<string,object>)p[0];string to=(string)call["to"],data=(string)call["data"];var t=Pools.FirstOrDefault(x=>x.Chain==chain&&x.Token==to);var m=Pools.FirstOrDefault(x=>x.Chain==chain&&x.Pair==to);
     if(data=="0x313ce567")return "0x"+Word(t==null?18:t.Decimals);if(data=="0x18160ddd")return "0x"+Big(1e9,18);if(data=="0x8da5cb5b")return new Exception("execution reverted");if(m==null)return "0x";
     if(data=="0x0dfe1681")return "0x"+Address(m.Token);if(data=="0xd21220a7")return "0x"+Address(m.Quote);if(data=="0x0902f1ac"){double y=m.Liquidity/2/m.Coin;return "0x"+Big(y/m.Native,m.Decimals)+Big(y,18)+Word(unix);}return "0x";}
    case "getSlot":return 380000000L+(long)Seconds;case "getBlockTime":return unix;case "getRecentPrioritizationFees":return new[]{0,1000,2000}.Select(x=>O("slot",1,"prioritizationFee",x)).ToArray();case "getMinimumBalanceForRentExemption":return 2039280;
    case "getSignaturesForAddress":return Enumerable.Range(0,10).Select(i=>O("signature","s"+i,"slot",380000000+i,"err",i==0?O("InstructionError",1):null,"blockTime",unix-i*3)).ToArray();
    case "getMultipleAccounts":if((string)((Dictionary<string,object>)p[1])["encoding"]=="base64"){if(Bytes==null)Bytes=new TriWorld(this);return Bytes.Accounts(chain,(object[])p[0]);}{string mint=(string)((object[])p[0])[0];var t=Pools.First(x=>x.Token==mint);return O("context",O("slot",380000000),"value",new[]{Mint(t.Decimals,"1000000000000000",null,mint.EndsWith("Z")?mint:null)});}
    case "getTokenAccountsByOwner":{string owner=(string)p[0],mint=(string)((Dictionary<string,object>)p[1])["mint"];var m=Pools.FirstOrDefault(x=>x.Pair==owner);if(m==null)return O("context",O("slot",380000000),"value",new object[0]);double y=m.Liquidity/2/m.Coin,x2=y/m.Native;bool b=mint==m.Token;int d=b?m.Decimals:9;return O("context",O("slot",380000000),"value",new[]{Held(mint,owner,(b?x2:y)*Math.Pow(10,d),d)});}
   }return new Exception("method not found");
  }
  public static object Mint(int decimals,string supply,string mint,string freeze,params object[] extensions){return O("owner","TokenkegQfeZyiNwAJbNbGKPFXCWuBvf9Ss623VQ5DA","data",O("program","spl-token","parsed",O("type","mint","info",O("decimals",decimals,"supply",supply,"mintAuthority",mint,"freezeAuthority",freeze,"extensions",extensions))));}
  public static object Held(string mint,string owner,double raw,int decimals){return O("pubkey","x","account",O("data",O("parsed",O("info",O("mint",mint,"owner",owner,"tokenAmount",O("amount",raw.ToString("0",Inv),"decimals",decimals))))));}
  public static Dictionary<string,object> Obj(params object[] kv){return O(kv);}
  public NetObserver Observe(string chain,string folder){var c=Chains.Find(chain);var access=new NetAccess(c,NetAdapter.StudyOf(chain),chain==Chains.Ethereum?EthereumAdapter.Public():chain==Chains.Solana?SolanaAdapter.Public():new NetNode[0],()=>Seconds,()=>Now);return new NetObserver(chain==Chains.Ethereum?(NetAdapter)new EthereumAdapter(access):chain==Chains.Solana?new SolanaAdapter(access):(NetAdapter)new BnbAdapter(access),folder,()=>Now,()=>Seconds);}
 }
 // The experimental access to BNB Chain, answered by the same invented market.
 public sealed class NetWorldChain:ISpareChain {
  readonly NetWorld w;public int Reads;public NetWorldChain(NetWorld w){this.w=w;}public string Refusal(string s){return null;}
  ChainStamp Stamp(){return new ChainStamp{AskedAt=w.Now,ReceivedAt=w.Now,AdjustedAt=w.Now,BlockAt=w.Now.AddSeconds(-1),LatencyMs=50};}
  public ChainAnswer Read(ChainRequest r){Reads++;var r1=r.Asks.Select(a=>w.Node(Chains.Bsc,a.Method,a.Args)).ToArray();return new ChainAnswer{Node="simulado",Block=w.Block,Stamp=Stamp(),Values=r1.Select(x=>x is Exception?null:x).ToArray(),Why=string.Join("; ",r1.Select((x,i)=>x is Exception?"pergunta "+(i+1)+": "+RpcCauses.Name(RpcCause.Reverted):null).Where(x=>x!=null))};}
  public ChainLogs Logs(LogRequest r){Reads++;return new ChainLogs{Node="simulado",Block=r.To,Stamp=Stamp(),From=r.From,To=r.To,Complete=true,Rows=PublicApi.SpareLogs(SpareWeb.Json(NetWorld.Json(w.Node(Chains.Bsc,"eth_getLogs",new object[]{NetWorld.Obj("address",r.Address)}))),r.Address,0,long.MaxValue).ToArray()};}
 }

 public partial class MainForm {
  static partial void NetTests(Dictionary<string,Action> to,FakeNet net){
   to["p1 redes leitura"]=MultiParse;to["p1 redes cadeia"]=MultiChain;to["p1 redes observacao"]=MultiDay;to["p1 redes falhas"]=MultiFaults;to["p1 redes qualidade"]=MultiQuality;to["p1 redes disco"]=MultiDisk;to["p1 redes janela"]=()=>MultiWindow(net);
  }
  // The good answers for the hostile sources of the joint tests: ten markets in each network, always the same.
  static partial void NetWeb(List<Func<WebAsk,string>> to){
   var w=new NetWorld{Now=DateTime.UtcNow};foreach(var c in new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum})for(int i=0;i<10;i++)w.Add(c,i,i==0?"IGUAL":null).Born=DateTime.UtcNow.AddMinutes(-5);
   to.Add(a=>{if(a.Study!=NetAdapter.StudyOf(a.Chain))return null;lock(w){w.Now=DateTime.UtcNow;return w.Web.Reply(a);}});
  }
  static NetJson Told(object x){return new NetJson{Json=SpareWeb.Json(NetWorld.Json(x)),Received=new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc)};}

  static void MultiParse(){
   var eth=Chains.Find(Chains.Ethereum);var sol=Chains.Find(Chains.Solana);string a=NetWorld.Evm(1),up=a.ToUpperInvariant().Replace("0X","0x");
   var f=PublicApi.NetTokens(eth,Told(new object[]{NetWorld.Obj("chainId","ethereum","tokenAddress",up),NetWorld.Obj("chainId","ethereum","tokenAddress",a),NetWorld.Obj("chainId","bsc","tokenAddress",a),NetWorld.Obj("chainId","ethereum","tokenAddress","0x12"),NetWorld.Obj("chainId","ethereum")}));
   Check(f.Ok&&f.Tokens.Length==1&&f.Tokens[0]==a&&f.Other==1&&f.Bad==2,"lista: uma vez cada ativo, so desta rede, e o endereco invalido e contado");
   Check(PublicApi.NetTokens(eth,Told(NetWorld.Obj("x",1))).Fault==NetFault.Malformed,"objeto no lugar da lista e falha, e nao lista vazia");
   Func<string,string,object,object> row=(chain,token,liq)=>NetWorld.Obj("chainId",chain,"dexId","Uniswap","pairAddress","0x"+new string('E',64),"labels",new[]{"V4"},"baseToken",NetWorld.Obj("address",token,"symbol","A"),"quoteToken",NetWorld.Obj("address",eth.Wrapped),"priceUsd","0.5","liquidity",liq);
   var q=PublicApi.NetPairs(eth,Told(new[]{row("ethereum",a,NetWorld.Obj("usd",10)),row("bsc",a,null),row("ethereum",a,null)}));
   Check(q.Rows.Length==2&&q.Bad==1&&q.Rows[0].Key.ToString()=="ethereum|"+a+"|0x"+new string('e',64)+"|uniswap"&&NetQuality.Format(q.Rows[0])=="v4","par de outra rede fica fora, e o mercado do Uniswap V4 tem identidade");
   Check(q.Rows[0].Usable&&!q.Rows[1].Usable&&q.Rows[1].Liquidity==null&&q.Rows[0].Volume5==null&&q.Rows[0].Buys5==null&&q.Rows[0].PairCreated==null,"o que a fonte nao informou fica desconhecido, e nao zero");
   Check(PublicApi.NetPairs(eth,Told(NetWorld.Obj("pairs",null))).Ok&&PublicApi.NetPairs(eth,Told(NetWorld.Obj("error","x"))).Fault==NetFault.Malformed,"par inexistente e resposta; erro nao e");
   // JSON-RPC: a missing, repeated or strange number refuses everything.
   Func<string,int,NetValues> parts=(text,n)=>{var v=new NetValues();PublicApi.NetParts(text,n,v);return v;};
   var ok=parts("[{\"id\":2,\"result\":\"b\"},{\"id\":1,\"result\":\"a\"}]",2);Check(ok.Ok&&(string)ok.Values[0]=="a"&&(string)ok.Values[1]=="b","respostas fora de ordem voltam ao lugar");
   foreach(var bad in new[]{"[{\"id\":1,\"result\":1}]","[{\"id\":1,\"result\":1},{\"id\":1,\"result\":1}]","[{\"id\":1},{\"id\":7}]","<html>","","{}","[]"})Check(parts(bad,2).Fault==NetFault.Malformed,"lote invalido: "+bad);
   Check(parts("{\"error\":{\"code\":-32005,\"message\":\"rate limit\"}}",1).Fault==NetFault.Limited&&parts("[{\"id\":1,\"result\":1},{\"id\":2,\"error\":{\"code\":429,\"message\":\"too many requests\"}}]",2).Fault==NetFault.Limited&&parts("{\"error\":{\"code\":-32601,\"message\":\"method not found\"}}",1).Fault==NetFault.Refused,"limite dentro de um HTTP 200");
   var one=parts("[{\"id\":1,\"result\":\"0x\"},{\"id\":2,\"error\":{\"code\":3,\"message\":\"execution reverted\"}}]",2);Check(one.Ok&&one.Errors[0]==null&&one.Errors[1].Cause==RpcCause.Reverted,"a recusa de uma pergunta nao derruba as outras");
   // Solana
   Func<object,object> ctx=v=>SpareWeb.Json(NetWorld.Json(NetWorld.Obj("context",NetWorld.Obj("slot",5),"value",v)));
   var m=PublicApi.SolanaMint(ctx(new[]{NetWorld.Mint(6,"5000000",SolPair,null,NetWorld.Obj("extension","transferFeeConfig","state",NetWorld.Obj("newerTransferFee",NetWorld.Obj("transferFeeBasisPoints",500))))}));
   Check(m.Decimals==6&&m.MintAuthority==SolPair&&m.FreezeKnown&&m.FreezeAuthority==null&&m.TransferFeePct==5&&m.Extensions.Single()=="transferFeeConfig"&&m.Slot==5,"cunhagem, congelamento e taxa de transferencia");
   Check(PublicApi.SolanaMint(ctx(new object[]{null}))==null&&PublicApi.SolanaMint(null)==null&&PublicApi.SolanaMint(ctx(new[]{NetWorld.Held(SolToken,SolPair,1,6)}))==null,"conta que nao e token");
   long slot;Check(PublicApi.SolanaHeld(ctx(new[]{NetWorld.Held(SolToken,SolPair,5e6,6),NetWorld.Held(SolToken,SolPair,1e6,6)}),SolToken,SolPair,out slot)==6&&slot==5,"saldo somado");Check(PublicApi.SolanaHeld(ctx(new[]{NetWorld.Held(SolToken,SolToken,5e6,6)}),SolToken,SolPair,out slot)==null&&PublicApi.SolanaHeld(ctx(new object[0]),SolToken,SolPair,out slot)==null,"saldo de outro dono, ou nenhuma conta, nao e zero");
   Check(PublicApi.SolanaSignatures(null)==null&&PublicApi.SolanaSignatures(new object[0]).Count==0&&PublicApi.SolanaPriority(new object[0])==null&&PublicApi.SolanaPriority(SpareWeb.Json("[{\"prioritizationFee\":0},{\"prioritizationFee\":10},{\"prioritizationFee\":20}]"))==10,"assinaturas e prioridade");
   Check(NetQuality.PowerOfTen(1000,1)&&NetQuality.PowerOfTen(.001,1)&&!NetQuality.PowerOfTen(1,1)&&!NetQuality.PowerOfTen(500,1)&&!NetQuality.PowerOfTen(10,2)&&!NetQuality.PowerOfTen(0,1),"potencia de dez");
  }

  static void MultiChain(){
   P1Clean();try{
    var w=new NetWorld();SpareWeb.Now=w.Web;Func<NetFacts,string,StudyReading> get=(f,k)=>f.Rows.FirstOrDefault(x=>x.Key==k);Func<NetWorld.Pool,NetQuote> quote=p=>new NetQuote{QuoteToken=p.Quote,PriceNative=p.Native};Func<NetWorld.Pool,AssetKey> key=p=>new AssetKey(p.Token,p.Pair,p.Dex,p.Chain);
    var ep=w.Add(Chains.Ethereum,1);var sp=w.Add(Chains.Solana,1);var bp=w.Add(Chains.Bsc,1);var eth=w.Observe(Chains.Ethereum,NewFolder()).Adapter;var sol=w.Observe(Chains.Solana,NewFolder()).Adapter;var bnb=w.Observe(Chains.Bsc,NewFolder()).Adapter;
    var ef=eth.Facts(key(ep),quote(ep));Check(ef.Ok&&ef.Decimals==18&&ef.QuoteDecimals==18&&Math.Abs(get(ef,"reserva_cadeia_x").Value.Value-1)<1e-6&&get(ef,"dono_contrato").State==ReadingState.Unknown&&get(ef,"mercado_confirmado")!=null,"Ethereum: decimais, mercado e reservas "+ef.Why);
    var sf=sol.Facts(key(sp),quote(sp));Check(sf.Ok&&sf.Decimals==6&&Math.Abs(get(sf,"reserva_cadeia_x").Value.Value-1)<1e-3&&get(sf,"poder_de_emitir").Text=="ninguém","Solana: decimais, autoridades e reservas "+sf.Why);foreach(var x in ef.Rows.Concat(sf.Rows))Check(StudyReading.Flaw(x)==null,"leitura bem formada: "+x.Key+" "+StudyReading.Flaw(x));
    sp.Dex="raydium";Check(get(sol.Facts(key(sp),quote(sp)),"reserva_cadeia_x").State==ReadingState.Unknown,"fora do PumpSwap os saldos nao viram preco");sp.Dex="pumpswap";
    Check(get(eth.Facts(new AssetKey(ep.Token,"0x"+new string('9',64),"uniswap",Chains.Ethereum),quote(ep)),"reserva_cadeia_x").Why.Contains("V4"),"Uniswap V4 declarado sem leitura");Check(get(eth.Facts(new AssetKey(NetWorld.Evm(77),ep.Pair,"uniswap",Chains.Ethereum),quote(ep)),"mercado_confirmado")==null,"mercado que negocia outro ativo nao e confirmado");
    var ec=eth.Clock();var sc=sol.Clock();Check(ec.Ok&&ec.AgeSeconds>=4&&ec.AgeSeconds<=6&&sc.Ok&&sc.AgeSeconds>=4&&sc.AgeSeconds<=6,"idade do bloco: "+ec.AgeSeconds+" "+sc.AgeSeconds);
    // Cost: the assumption only stands until three real trades were read.
    var c0=eth.Cost(3000);Check(c0.Ok&&c0.Text.Contains("suposto")&&Math.Abs(c0.SideUsd.Value-.54)<1e-9&&Math.Abs(c0.RoundTripPct(5).Value-21.6)<1e-6,"custo suposto na Ethereum: "+c0.SideUsd);Check(!eth.Cost(null).SideUsd.HasValue,"sem o preco da moeda nao ha custo em dolar");
    for(int i=0;i<2;i++)Check(get(eth.Events(key(ep)),"trocas_n").Value==4,"trocas contadas");var c1=eth.Cost(3000);Check(c1.Text.Contains("reais")&&Math.Abs(c1.SideUsd.Value-.42)<1e-6,"depois, o gas vem de trocas reais: "+c1.Text+" "+c1.SideUsd);
    var c2=sol.Cost(150);Check(c2.Ok&&Math.Abs(c2.SideUsd.Value-(5000+200)/1e9*150)<1e-12&&c2.DepositUsd>.3,"custo na Solana: "+c2.SideUsd);var ev=sol.Events(key(sp));Check(get(ev,"transacoes_n").Value==10&&get(ev,"transacoes_falhas_pct").Value==10,"transacoes com falha");
    w.NoSwaps=true;Check(get(eth.Events(key(ep)),"trocas_n").State==ReadingState.Unknown,"lista vazia nao prova que nao houve trocas");w.NoSwaps=false;
    // BNB Chain without the experimental access: unknown, and nothing is asked.
    Check(bnb.Facts(key(bp),quote(bp)).Waits&&bnb.Clock().Fault==NetFault.Off&&!bnb.Cost(800).Ok&&bnb.Cost(800).SideUsd==null,"BNB Chain sem o acesso experimental fica desconhecida");
    SpareChain.Now=new NetWorldChain(w);var bf=bnb.Facts(key(bp),quote(bp));Check(bf.Ok&&bf.Decimals==18&&Math.Abs(get(bf,"reserva_cadeia_x").Value.Value-1)<1e-6&&get(bf,"dono_contrato").State==ReadingState.Unknown,"BNB Chain com o acesso: "+bf.Why);
    Check(!bnb.Cost(800).Ok,"poucas trocas ainda nao medem o custo");bnb.Events(key(bp));bnb.Cost(800);bnb.Events(key(bp));var bc=bnb.Cost(800);Check(bc.Ok&&Math.Abs(bc.SideUsd.Value-140000*2e9/1e18*800)<1e-6,"custo da BNB Chain so de trocas reais: "+bc.SideUsd+" "+bc.Why);
    // A node of another network, a late one, and the second one taking its place.
    w.EthereumSays="0x38";w.Pass(700);var e2=w.Observe(Chains.Ethereum,NewFolder()).Adapter;var no=e2.Clock();Check(no.Fault==NetFault.WrongNetwork,"no de outra rede: nada do que disse e usado");int asked=w.Web.Asked.Count;Check(e2.Clock().Waits&&w.Web.Asked.Count==asked,"e ele descansa por uma hora");w.EthereumSays="0x1";w.Pass(3700);Check(e2.Clock().Ok,"volta quando responde pela rede certa");
    w.BlockLate=600;Check(e2.Clock().Fault==NetFault.Stale&&sol.Clock().Fault==NetFault.Stale,"bloco atrasado nao serve");w.BlockLate=-600;Check(e2.Clock().Fault==NetFault.Stale,"bloco no futuro tambem nao");w.BlockLate=5;
    var good=w.Web.Reply;Check(EthereumAdapter.Public().Select(n=>n.Host).SequenceEqual(new[]{"ethereum-rpc.publicnode.com","eth.drpc.org","rpc.flashbots.net"}),"a ordem dos nos da Ethereum");w.Web.Reply=a=>a.Url.Contains("publicnode")?null:good(a);var second=e2.Clock();Check(second.Ok&&second.Source=="eth.drpc.org","o segundo no assume: "+second.Why);
    w.Web.Reply=a=>a.Url.Contains("publicnode")||a.Url.Contains("drpc")?null:good(a);second=e2.Clock();Check(second.Ok&&second.Source=="rpc.flashbots.net","e o terceiro, sem os dois primeiros: "+second.Why);w.Web.Reply=a=>{if(a.Url.Contains("publicnode"))throw new IOException("x");return good(a);};Check(e2.Clock().Ok,"um defeito no acesso tambem e so uma falha da fonte");
   }finally{P1Clean();}
  }

  static string[] NetCells(string line){var all=new List<string>();var one=new System.Text.StringBuilder();bool inside=false;foreach(char c in line){if(c=='"')inside=!inside;else if(c==','&&!inside){all.Add(one.ToString());one.Clear();}else one.Append(c);}all.Add(one.ToString());return all.ToArray();}
  static NetSummary NetRunDay(NetWorld w,NetObserver[] all,double hours,Action<double> each=null,int step=5){for(double end=w.Seconds+hours*3600;w.Seconds<end;){if(each!=null)each(w.Seconds);foreach(var o in all)o.Step();w.Pass(step);}return all[0].Summary(true);}
  // Twenty six hours of three networks, with a new market in each one every ten minutes, two assets with the same name, and the same address in two networks.
  static void MultiDay(){
   P1Clean();try{
    var w=new NetWorld();SpareWeb.Now=w.Web;SpareChain.Now=new NetWorldChain(w);string root=NewFolder();var chains=new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum};var all=chains.Select(c=>w.Observe(c,Path.Combine(root,c))).ToArray();
    Check(all.Select(o=>o.Cohort).Distinct().Count()==3&&all.All(o=>o.Cohort.StartsWith(o.Chain.Id+"-",StringComparison.Ordinal)&&!o.Cohort.StartsWith("V",StringComparison.Ordinal)),"uma coorte para cada rede, e nenhuma e a do motor");
    int heard=0;var from=new Dictionary<string,int>();MarketFeed.Listen("teste",p=>{heard++;int n;from.TryGetValue(p.Asset.Chain,out n);from[p.Asset.Chain]=n+1;});int next=0;long memory=GC.GetTotalMemory(true);var watch=Stopwatch.StartNew();
    NetRunDay(w,all,26,t=>{if(t>=next*1200)foreach(var c in chains){w.Add(c,next,next<2?"IGUAL":null);if(c==chains.Last())next++;}},30);
    Console.WriteLine("  26 h simuladas em "+(watch.ElapsedMilliseconds/1000.0).ToString("0.0")+" s, "+(GC.GetTotalMemory(true)-memory)/1048576.0+" MB na memoria");
    foreach(var o in all){
     var s=o.Summary(true);long disk=new DirectoryInfo(Path.Combine(root,o.Chain.Id)).GetFiles().Sum(f=>f.Length);int asked;w.Asked.TryGetValue(o.Chain.Id,out asked);Console.WriteLine("  "+o.Chain.Id+": "+s.Open+" abertos, "+s.Closed+" encerrados, cobertura "+(s.Coverage??0).ToString("0.0")+"%, "+asked/26+" consultas por hora, "+(disk/1048576.0*24/26).ToString("0.0")+" MB por dia, estado "+new FileInfo(Path.Combine(root,o.Chain.Id,"mercados.json")).Length/1024+" KB");
     Check(s.State=="observando"&&s.Coverage>99&&s.Horizons[1440][0]>3&&s.Horizons[5][0]>s.Horizons[1440][0]&&s.Horizons[5][1]==0,"observacao completa: "+o.Chain.Id+" "+s.State+" "+s.Coverage+" "+string.Join(" ",s.Horizons.Select(h=>h.Key+":"+h.Value[0]+"/"+h.Value[1])));
     Check(asked<NetAccess.PerDay&&s.Decimals==s.Open&&s.RoundTrip5>0&&s.DiscoveryP50>=3&&s.DiscoveryP50<10&&s.CoinUsd>0,"custos, decimais e atraso: "+o.Chain.Id+" "+s.RoundTrip5+" "+s.DiscoveryP50+" "+s.Decimals+"/"+s.Open+" "+s.CostWhy);
     foreach(var file in Directory.GetFiles(Path.Combine(root,o.Chain.Id),"*.csv")){var lines=File.ReadAllLines(file);int width=NetCells(lines[0]).Length;Check(lines.Length>1&&lines.Skip(1).All(l=>l.Replace("\"","").StartsWith(o.Chain.Id+","+o.Cohort+","+NetObserver.Rules+",",StringComparison.Ordinal)),"cada linha diz a rede e a coorte: "+Path.GetFileName(file));Check(lines.Skip(1).All(l=>NetCells(l).Length==width),"colunas: "+Path.GetFileName(file));}
     Check(File.ReadAllLines(Path.Combine(root,o.Chain.Id,"desfechos.csv")).Skip(1).Select(NetCells).GroupBy(c=>c[3]+c[4]+c[12]).All(g=>g.Count()==1),"um desfecho para cada mercado e horizonte");Check(MarketFeed.CostOf(o.Chain.Id).SwapUsd>0,"custo publicado: "+o.Chain.Id);
    }
    // Same symbol: two assets in each network, six in all. Same 20 bytes in BNB Chain and Ethereum: two assets.
    foreach(var o in all){var same=File.ReadAllLines(Path.Combine(root,o.Chain.Id,"desfechos.csv")).Skip(1).Select(NetCells).Where(c=>c[6]=="IGUAL").Select(c=>c[3]).Distinct().Count();Check(same==2,"homonimos separados em "+o.Chain.Id+": "+same);}
    Check(heard>1000&&from.Count==3&&!MarketFeed.Listeners.Single().Out,"as observacoes foram publicadas para os outros estudos: "+string.Join(", ",from.Select(x=>x.Key+" "+x.Value)));var b=all[0].Markets.Select(m=>m.Address).Intersect(all[2].Markets.Select(m=>m.Address)).ToArray();Check(b.Length>0&&all[0].Markets.All(m=>all[2].Markets.All(x=>!ReferenceEquals(x,m))),"o mesmo endereco em duas redes sao dois registros");
    string text=NetText(all.Select(o=>o.Summary(true)).ToList());Check(text.Contains("BNB Chain: observando")&&text.Contains("Solana: observando")&&text.Contains("não indicam lucro"),"relatorio");
   }finally{P1Clean();}
  }

  static void MultiFaults(){
   P1Clean();try{
    var w=new NetWorld();SpareWeb.Now=w.Web;string root=NewFolder();var sol=w.Observe(Chains.Solana,Path.Combine(root,"s"));var eth=w.Observe(Chains.Ethereum,Path.Combine(root,"e"));var both=new[]{sol,eth};foreach(var c in new[]{Chains.Solana,Chains.Ethereum})for(int i=0;i<5;i++)w.Add(c,i);NetRunDay(w,both,.2);
    int before=eth.Summary(true).Good;Check(sol.Summary(true).Coverage==100&&before>0,"as duas observam: "+sol.Summary(true).Coverage+" "+string.Join(";",sol.Summary(true).Misses.Keys)+" "+sol.Summary(true).LastFault+" "+before);
    // One network goes down for an hour. The other one loses nothing.
    w.Down=Chains.Solana;NetRunDay(w,both,1);var s=sol.Summary(true);var e=eth.Summary(true);Check(s.Coverage<60&&s.Fresh==0&&s.State!="observando"&&s.LastFault!=null&&s.Misses.Keys.All(k=>k==NetResult.Name(NetFault.Unreachable)),"a queda e contada, com motivo: "+s.State+" "+string.Join(";",s.Misses.Keys));Check(e.Coverage==100&&e.State=="observando"&&e.Horizons[30][0]==5,"a outra rede nao perdeu nada");
    Check(s.Horizons[30][0]==0&&s.Horizons[30][1]==5&&sol.Markets.All(m=>m.Outcomes.Where(o=>o.Minutes==30).All(o=>o.Return==null&&o.Miss!=null)),"o horizonte que caiu no buraco nao tem numero");w.Down=null;NetRunDay(w,both,.3);Check(sol.Summary(true).State=="observando"&&sol.Summary(true).Horizons[60][0]+sol.Summary(true).Horizons[60][1]==5,"volta sozinha");
    // Answers without use: they are counted as failures, never as an empty market.
    foreach(var bad in new[]{"<html>erro</html>","{\"x\":","null"}){w.Raw=bad;int slots=eth.Summary(true).Slots,good=eth.Summary(true).Good;NetRunDay(w,new[]{eth},.2);Check(eth.Summary(true).Good==good&&eth.Summary(true).Slots>slots&&eth.Summary(true).Misses.ContainsKey("resposta inválida"),"resposta inutil: "+bad);w.Raw=null;w.Pass(400);}
    // Without room in the budget: nothing is lost at once, and the hole is counted when the turn of the quote passes.
    NetRunDay(w,new[]{eth},.2);int had=eth.Summary(true).Slots;w.Web.Off="a cota desta rede acabou neste minuto";NetRunDay(w,new[]{eth},.012);Check(eth.Summary(true).Slots==had,"esperar alguns segundos nao e uma falha");NetRunDay(w,new[]{eth},.4);Check(eth.Summary(true).Slots>had&&eth.Summary(true).Misses.ContainsKey("desligado"),"esperar mais que o intervalo e um buraco contado");w.Web.Off=null;
    // The limit of the day of one network.
    var a=eth.Adapter.Access;a.Today=NetAccess.PerDay;int asked=w.Web.Asked.Count;NetRunDay(w,new[]{eth},.05);Check(w.Web.Asked.Count==asked&&sol.Adapter.Access.Today<NetAccess.PerDay,"limite do dia so desta rede");a.Today=0;
    // The two networks never share a budget, and what one spends does not reach the other: SpareWeb itself, with an invented counter.
    double t=0;var web=new SpareWeb(()=>t,k=>true);foreach(var n in EthereumAdapter.Public())Check(web.Refusal(new WebAsk{Study=StudiesP1.Ethereum,Chain=Chains.Ethereum,Url=n.Url})==null&&web.Refusal(new WebAsk{Study=StudiesP1.Solana,Chain=Chains.Solana,Url=n.Url})!=null,"o no da Ethereum so responde pela Ethereum");
    // The two sources of the security audit are not nodes. The agent also uses them, so, like DEX Screener and GeckoTerminal, they must keep at least half of the quota for it.
    SafetySources.Register();var audit=SpareWeb.Sources.Where(x=>x.Host==SafetySources.GoPlus||x.Host==SafetySources.Honeypot).ToArray();Check(audit.Length==2&&audit.All(x=>x.Reserve*2>=x.PerMinute),"as fontes da auditoria deixam a maior parte para o agente");
    Check(SpareWeb.Sources.Where(x=>x.Host!=NetAccess.DexHost&&!x.Host.Contains("gecko")&&!audit.Contains(x)).All(x=>!HealthNames().Any(h=>x.Host=="ethereum-rpc.publicnode.com"||x.Host=="solana-rpc.publicnode.com"?x.Name.IndexOf(h,StringComparison.OrdinalIgnoreCase)>=0:x.Host.Contains(h))&&!SpareAccess.Public().Any(n=>n.Host==x.Host)&&x.Host!="bsc-rpc.publicnode.com"),"nenhum no das redes e um no do agente");Check(SpareWeb.Sources.Where(x=>x.Host.Contains("publicnode")).Select(x=>x.Host).OrderBy(x=>x).SequenceEqual(new[]{"ethereum-rpc.publicnode.com","solana-rpc.publicnode.com"})&&SpareWeb.OperatorOf("bsc-rpc.publicnode.com")==SpareWeb.OperatorOf("solana-rpc.publicnode.com"),"do PublicNode, so os enderecos das duas redes, e um so operador com o do agente");
   }finally{P1Clean();}
  }

  static void MultiQuality(){
   P1Clean();try{
    var w=new NetWorld();SpareWeb.Now=w.Web;var o=w.Observe(Chains.Solana,NewFolder());Func<NetWorld.Pool,NetMarket> of=p=>o.Markets.Single(m=>m.Pair==p.Pair);
    var still=w.Add(Chains.Solana,1);var jump=w.Add(Chains.Solana,2);var units=w.Add(Chains.Solana,3);var fall=w.Add(Chains.Solana,4);var gone=w.Add(Chains.Solana,5);var small=w.Add(Chains.Solana,6);var one=new[]{o};NetRunDay(w,one,.1);
    // The source goes on answering the same numbers, with trades inside: it stopped.
    still.Still=true;NetRunDay(w,one,.3);Check(of(still).LastMiss==NetQuality.Frozen&&of(still).Flagged>0&&(w.Now-of(still).LastGood).TotalMinutes>5,"cotacao parada nao serve como preco: "+of(still).LastMiss);still.Still=false;NetRunDay(w,one,.05);Check((w.Now-of(still).LastGood).TotalMinutes<3,"volta quando a fonte anda");
    // A jump of thirty times in one minute waits for a second answer. When it is confirmed, it is a price.
    double was=of(jump).Price.Value;int flagged=of(jump).Flagged;jump.Price*=31;jump.Native*=31;for(int i=0;i<30&&of(jump).Flagged==flagged;i++){o.Step();w.Pass(5);}Check(of(jump).Flagged==flagged+1&&Math.Abs(of(jump).Price.Value/was-1)<.1&&of(jump).LastMiss==NetQuality.Jump,"o salto espera a confirmacao");NetRunDay(w,one,.05);Check(of(jump).Price>was*25,"confirmado, vira preco");
    // One thousand times: the mark of a number with other decimals. It takes longer to be believed.
    units.LiqBase=1000;units.LiqQuote=1000*units.Native*1000;NetRunDay(w,one,.05);Check(of(units).LastMiss==NetQuality.Decimals,"saldos e preco com casas decimais diferentes: "+of(units).LastMiss);units.LiqBase=units.LiqQuote=null;
    // Price and liquidity fell together: this is a fall, not an error, and it must not be hidden.
    fall.Price/=50;fall.Native/=50;fall.Liquidity/=20;NetRunDay(w,one,.05);Check(of(fall).Price<.0001&&of(fall).Flagged==0&&o.Events.Any(x=>x.What.StartsWith("liquidez caiu")),"a queda com a liquidez e registrada na hora");
    // The market leaves the source and the asset goes on in another one: the first series ends, and a new one begins from its own base.
    gone.Hidden=true;var after=w.Add(Chains.Solana,50,"SOL5",.004);after.Token=gone.Token;NetRunDay(w,one,.2);var old=of(gone);var now=of(after);Check(old.Closed!=null&&old.Outcomes.Count==NetObserver.Horizons.Length&&now.From==gone.Pair&&Math.Abs(now.BasePrice.Value/.004-1)<.05,"mudanca de mercado: "+old.Closed);
    Check(old.Outcomes.Where(x=>x.Return.HasValue).All(x=>Math.Abs(x.Return.Value)<10)&&old.Outcomes.Any(x=>x.Miss=="mercado saiu da fonte"),"o preco do mercado novo nunca entra na serie do antigo");Check(o.Summary(true).Moved==1&&old.Key(Chains.Solana).AssetId==now.Key(Chains.Solana).AssetId,"mesmo ativo, outro mercado");
    // Another pool of the same asset has much more money: it is told, and the observed one does not change.
    var big=w.Add(Chains.Solana,60,"SOL6",.002,900000);big.Token=small.Token;NetRunDay(w,one,.05);Check(o.Events.Any(x=>x.What=="liquidez maior em outro mercado")&&o.Markets.Count(m=>m.Address==small.Token)==1,"liquidez maior em outro mercado");
    // Zero and nothing are not the same.
    small.Liquidity=0;NetRunDay(w,one,.05);Check(of(small).LastMiss=="liquidez zero","liquidez zero: "+of(small).LastMiss);
    var points=new List<MarketPoint>();MarketFeed.Listen("teste",points.Add);NetRunDay(w,one,.05);Check(points.Count>0&&points.Where(p=>p.Asset.Pair==small.Pair).All(p=>p.PriceUsd==null&&p.Why=="liquidez zero"&&p.LiquidityUsd==0)&&points.All(p=>p.SourceAt==null),"quem ouve recebe o motivo, e nao o preco");
   }finally{P1Clean();}
  }

  static void MultiDisk(){
   P1Clean();try{
    var w=new NetWorld();SpareWeb.Now=w.Web;string dir=NewFolder(),state=Path.Combine(dir,"mercados.json");for(int i=0;i<6;i++)w.Add(Chains.Ethereum,i);var o=w.Observe(Chains.Ethereum,dir);NetRunDay(w,new[]{o},.7);int slots=o.Summary(true).Slots,today=o.Adapter.Access.Today;var firsts=o.Markets.ToDictionary(m=>m.Pair,m=>m.FirstQuote);o.Stop();Check(!o.Step(),"fechado, nao da mais nenhum passo");
    // Closed for two hours: the horizons inside the hole have a reason, and the ones after it are measured.
    w.Pass(7200);o=w.Observe(Chains.Ethereum,dir);NetRunDay(w,new[]{o},1.7);var s=o.Summary(true);Check(o.Markets.Length==6&&o.Markets.All(m=>Math.Abs((m.FirstQuote-firsts[m.Pair]).TotalSeconds)<1)&&s.Slots>slots&&o.Adapter.Access.Today>today,"continua de onde parou, com a cota do dia");
    Check(s.Horizons[30][0]==6&&s.Horizons[60][1]==6&&s.Horizons[240][0]==6&&o.Markets.All(m=>m.Outcomes.Single(x=>x.Minutes==60).Miss=="programa fechado"),"o buraco tem motivo: "+string.Join(" ",s.Horizons.Select(h=>h.Key+":"+h.Value[0]+"/"+h.Value[1])));Check(File.ReadAllLines(Path.Combine(dir,"desfechos.csv")).Length==1+6*5,"nenhum desfecho repetido");
    // The clock of Windows goes two hours ahead: the time already observed is not invented.
    w.Now=w.Now.AddHours(20);w.Web.At=w.Now;NetRunDay(w,new[]{o},.05);Check(o.Markets.All(m=>m.Closed==null&&m.Outcomes.All(x=>x.Minutes!=1440))&&o.Events.Any(x=>x.What=="relógio mudou"),"o salto do relogio nao inventa 24 h");w.Now=w.Now.AddHours(-20);w.Web.At=w.Now;NetRunDay(w,new[]{o},.05);Check(o.Markets.All(m=>m.Closed==null)&&o.Summary(true).State=="observando","a volta do relogio tambem nao");
    // The file is cut: the copy is used. Both cut: they are set aside, and a new observation begins.
    o.Save();o.Stop();File.WriteAllText(state,File.ReadAllText(state).Substring(0,200));o=w.Observe(Chains.Ethereum,dir);o.Step();Check(o.Markets.Length==6,"o estado cortado volta pela copia");o.Stop();File.WriteAllText(state,"{");File.WriteAllText(state+".bak","{");o=w.Observe(Chains.Ethereum,dir);o.Step();Check(o.Fault==null&&Directory.GetFiles(dir,"*.ilegivel-*").Length==1&&o.Events.Any(x=>x.What=="início"),"os dois cortados: separados, sem apagar: "+o.Fault+" "+string.Join(" ",Directory.GetFiles(dir).Select(Path.GetFileName))+" "+string.Join(";",o.Events.Select(x=>x.What)));
    // Another sample: it is kept in its own file and does not continue here.
    NetRunDay(w,new[]{o},.05);o.Stop();File.WriteAllText(state,File.ReadAllText(state).Replace(o.Cohort,"ethereum-O0-antiga"));o=w.Observe(Chains.Ethereum,dir);o.Step();Check(o.Events.Any(x=>x.What=="coorte nova")&&Directory.GetFiles(dir,"*.anterior").Length==1,"outra coorte nao se mistura");o.Stop();
    // The file of another network by mistake.
    string sol=NewFolder();File.Copy(state,Path.Combine(sol,"mercados.json"));var x2=w.Observe(Chains.Solana,sol);x2.Step();Check(x2.Markets.All(m=>Chains.Address(Chains.Solana,m.Address)!=null),"o arquivo de outra rede nao entra");x2.Stop();
    // The disk refuses: the observation goes on, tells it, and writes everything when it can.
    string bad=NewFolder();Directory.Delete(bad,true);File.WriteAllText(bad,"nao e pasta");var d=w.Observe(Chains.Ethereum,bad);NetRunDay(w,new[]{d},.1);Check(d.Markets.Length==6&&d.Fault!=null&&d.Summary(true).State.StartsWith("gravação falhou"),"sem disco: "+d.Fault);File.Delete(bad);NetRunDay(w,new[]{d},.05);Check(d.Fault==null&&File.ReadAllLines(Path.Combine(bad,"cotacoes-"+w.Now.ToString("yyyyMMdd")+".csv")).Length>=1+d.Summary(true).Good,"depois grava tudo o que esperava");
    // Over the limit of space, the oldest quotes leave. Nothing else does.
    foreach(var day in new[]{"20200101","20200102"})using(var f=File.Create(Path.Combine(bad,"cotacoes-"+day+".csv")))f.SetLength(NetObserver.Quota-1000);NetRunDay(w,new[]{d},.05);Check(!File.Exists(Path.Combine(bad,"cotacoes-20200101.csv"))&&!File.Exists(Path.Combine(bad,"cotacoes-20200102.csv"))&&File.Exists(Path.Combine(bad,"mercados.json"))&&d.Events.Any(x=>x.What=="limite de espaço"),"limite de espaco");d.Stop();
   }finally{P1Clean();}
  }

  static void MultiWindow(FakeNet net){
   P1Clean();try{
    var w=new NetWorld{Now=DateTime.UtcNow};SpareWeb.Now=w.Web;foreach(var c in new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum})for(int i=0;i<4;i++)w.Add(c,i,i==0?"IGUAL":null);w.Web.At=null;string dir=NewFolder();
    using(var f=Open(dir)){
     Check(f.nets.Count==3&&f.nets.All(n=>!Studies.On(n.Switch)),"as tres redes vem desligadas");int hits;lock(net.Hits)hits=net.Hits.Values.Sum();Action<int> turn=n=>{for(int i=0;i<n;i++){f.ChainStudiesTick(DateTime.UtcNow);foreach(var x in f.nets)if(x.Running!=null)x.Running.Wait(10000);foreach(var x in f.nets)x.Next=double.NegativeInfinity;}};
     turn(5);Check(w.Web.Asked.Count==0&&!Directory.Exists(Path.Combine(dir,"estudos-cadeia","redes"))&&!f.ChainReports().Any(r=>r.Front=="P1-E"),"desligadas, nao consultam, nao gravam e nao aparecem no relatorio");
     Studies.Use(new Dictionary<string,bool>{{StudiesP1.Solana,true}});string cash=P0Book(f);turn(6);Check(w.Asked.Keys.Single()==Chains.Solana&&f.nets.Single(n=>n.Observer.Chain.Id==Chains.Solana).Observer.Markets.Length==4&&f.nets.Where(n=>n.Observer.Chain.Id!=Chains.Solana).All(n=>n.Observer.Markets.Length==0),"ligar uma rede liga so ela");
     Studies.Use(new Dictionary<string,bool>{{StudiesP1.Solana,true},{StudiesP1.Ethereum,true},{StudiesP1.Bsc,true}});turn(8);Check(w.Asked.Count==3&&f.nets.All(n=>n.Observer.Markets.Length==4&&n.Error==null),"as tres observam");Check(f.NetTwins()["IGUAL"]==3,"o mesmo simbolo em tres redes");lock(net.Hits)Check(net.Hits.Values.Sum()==hits,"nenhum pedido pelas fontes do agente");
     Check(P0Book(f)==cash&&f.tokens.Count==0,"a carteira e a lista do agente nao sabem das redes");
     f.Go("Laboratório",12);f.roundSections.Index=f.roundPages.FindIndex(p=>p.Title=="Redes");for(int i=0;i<3;i++){f.netPick.SelectedIndex=i;f.RenderNets();Check(f.netGrid.Rows.Count==3&&f.netMarkets.Rows.Count==4,"tela da rede "+i+": "+f.netMarkets.Rows.Count);}
     Check(f.netMarkets.Rows.Cast<System.Windows.Forms.DataGridViewRow>().Count(r=>r.Cells.Cast<System.Windows.Forms.DataGridViewCell>().Any(c=>Convert.ToString(c.Value).Contains("repetido em 3 redes")))==1,"homonimos avisados na tela");
     // One network has a defect inside: it rests, and the others go on.
     var broken=f.nets[0];broken.Running=System.Threading.Tasks.Task.Factory.StartNew(()=>{throw new InvalidOperationException("defeito");});try{broken.Running.Wait();}catch(AggregateException){}int slots=f.nets[1].Observer.Summary(true).Slots;f.ChainStudiesTick(DateTime.UtcNow);Check(broken.Error=="InvalidOperationException"&&f.NetSummaries()[0].State.Contains("erro interno")&&f.nets[1].Error==null&&f.nets[2].Error==null,"defeito de uma rede isolado");
     string stage=NewFolder();f.ExportChainStudies(stage);var files=Directory.GetFiles(Path.Combine(stage,"estudos-cadeia","redes"),"*",SearchOption.AllDirectories);Check(files.Length>=4&&files.All(x=>File.ReadAllText(x).IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0)&&!files.Any(x=>x.EndsWith(".json",StringComparison.Ordinal)),"exportacao sem caminho do computador");
     var report=f.ChainReports().Single(r=>r.Front=="P1-E");Check(report.Text.Contains("Solana: ")&&report.Text.Contains("Só")==false,"relatorio na tela");
     Studies.Use(null);turn(2);int asked=w.Web.Asked.Count;turn(4);Check(w.Web.Asked.Count==asked&&f.nets[1].Observer.Events.Any(e=>e.What=="desligada"),"desligar para tudo, e o buraco tem motivo");
     f.closing=true;var stop=Stopwatch.StartNew();f.CloseChainStudies();Check(stop.ElapsedMilliseconds<3000&&File.Exists(Path.Combine(dir,"estudos-cadeia","redes",Chains.Solana,"mercados.json")),"fecha depressa e grava");
    }
   }finally{P1Clean();}
  }
 }
}
