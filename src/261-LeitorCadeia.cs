using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Round P2, front B. The price that the reserves of a pool give, read in the chain: the second source before a purchase, and the price of a position when DEX Screener is late
 // or silent. It keeps each answer for 30 seconds, so without this an exit would always decide with an old price.
 // Checked against real pools on 12/31/2026: Uniswap V2, V3 and V4 agreed with the declared price up to 0.2%. PumpSwap only agrees when its virtual reserve is added.

 // What does not change in one market. First = the asset is the token 0 of the pool.
 // Hook = only in V4, see NetNewPools. Null = not known.
 public sealed class NetPool {public AssetKey Key;public string Format,Quote,VaultBase,VaultQuote,Hook;public bool First;public double? Fee;public int BaseDecimals,QuoteDecimals;}
 // Native = price in the token that pays. Base and Paid = the real balances, null where the pool shares one contract. Depth = in the token that pays, see NetQuote.DepthUsd. Fee = percent that the pool declares.
 public sealed class NetReserves {public double? Native,Base,Paid,Depth,Fee;public string Why;public long Block;public DateTime At;}
 public sealed class NetReservesRead:NetResult {public Dictionary<string,NetReserves> Rows=new Dictionary<string,NetReserves>(StringComparer.Ordinal);}
 // One line for each quote of the question. Ok without a pool = the format has no reading, and Whys says it. It is not asked again.
 public sealed class NetPoolRead:NetResult {public NetPool[] Pools=new NetPool[0];public string[] Whys=new string[0];public NetPool Pool{get{return Pools.Length==0?null:Pools[0];}}}
 public sealed class NetCoinRead:NetResult {public double? Usd;}
 // Hook = the contract that Uniswap V4 calls in each trade of that market. It may charge or refuse anything, so a market with one has no known fee.
 public sealed class NetNewPools:NetResult {public NetFind[] Rows=new NetFind[0];public Dictionary<string,string> Hooks=new Dictionary<string,string>(StringComparer.Ordinal);public int Pools,Other,Repeated;public long To,Missed;public bool Hole;}

 public sealed class NetChainReader {
  public readonly ChainInfo Chain;public readonly NetAccess Access;public const int StaleSeconds=120,LogBlocks=100,Pieces=3;
  public NetChainReader(ChainInfo chain,NetAccess access){Chain=chain;Access=access;}
  public static NetNode[] Nodes(string chain){return chain==Chains.Ethereum?EthereumAdapter.Public():chain==Chains.Solana?SolanaAdapter.Public():new NetNode[0];}
  public static string FormatOf(NetQuote q){
   if(q.Key.Chain==Chains.Solana)return q.Key.Dex=="pumpswap"&&q.Key.Pair!=""?"pumpswap":null;if(q.Key.Chain!=Chains.Ethereum)return null;
   return PublicApi.IsAddress(q.Key.Pair)?q.Labels.Contains("v2")?"v2":q.Labels.Contains("v3")?"v3":null:q.Labels.Contains("v4")&&q.Key.Dex=="uniswap"?"v4":null;
  }
  static T Fail<T>(T r,NetFault f,string why) where T:NetResult {r.Fault=f;r.Why=why;return r;}
  static T Refuse<T>(T r,string why) where T:NetResult {r.Fault=NetFault.Refused;r.Sent=false;r.Why=why;r.Received=DateTime.UtcNow;return r;}

  // ---- What does not change
  // Several markets in one question: the accounts of ten pools cost one request in Solana, like the ones of a single pool.
  public NetPoolRead Pool(params NetQuote[] all){
   var r=new NetPoolRead{Pools=new NetPool[all.Length],Whys=new string[all.Length]};var read=Enumerable.Range(0,all.Length).Where(i=>FormatOf(all[i])!=null&&Chains.Address(Chain.Id,all[i].QuoteToken)!=null).ToArray();
   for(int i=0;i<all.Length;i++)if(!read.Contains(i))r.Whys[i]="formato de mercado sem leitura das reservas";if(read.Length==0){r.Received=DateTime.UtcNow;return r;}
   return Chain.Form==AddressForm.Solana?PumpPools(all,read,r):EvmPools(all,read,r);
  }
  static ChainAsk Now(string to,string data){return new ChainAsk{Method="eth_call",Args=new object[]{new Dictionary<string,object>{{"to",to},{"data",data}},"latest"}};}
  // The public contract that keeps what each market of V4 was created with: the fee and the hook of a market older than this session.
  public const string PositionsV4="0xbd216513d74c8cf14cf4747e6aaa6420ff64ee9e";
  NetPoolRead EvmPools(NetQuote[] all,int[] read,NetPoolRead r){
   var asks=new List<ChainAsk>();var from=new Dictionary<int,int>();foreach(int i in read){
    var k=all[i].Key;string format=FormatOf(all[i]),pays=Chains.Address(Chain.Id,all[i].QuoteToken);from[i]=asks.Count;asks.Add(Now(k.Address,"0x313ce567"));if(pays!=NetMoney.Native)asks.Add(Now(pays,"0x313ce567"));
    if(format=="v4")asks.Add(Now(PositionsV4,"0x86b6be7d"+k.Pair.Substring(2,50).PadRight(64,'0')));else{asks.Add(Now(k.Pair,"0x0dfe1681"));asks.Add(Now(k.Pair,"0xd21220a7"));if(format=="v3")asks.Add(Now(k.Pair,"0xddca3f43"));}
   }
   var a=Access.Ask(asks.ToArray());NetResult.Copy(a,r);if(!a.Ok)return r;if(a.Errors.Any(e=>e!=null&&e.Cause!=RpcCause.Reverted))return Fail(r,NetFault.Refused,"a fonte recusou uma das perguntas");
   foreach(int i in read)r.Pools[i]=EvmPool(all[i].Key,FormatOf(all[i]),Chains.Address(Chain.Id,all[i].QuoteToken),a.Values,from[i],out r.Whys[i]);return r;
  }
  static NetPool EvmPool(AssetKey k,string format,string pays,object[] v,int at,out string why){
   why=null;bool native=pays==NetMoney.Native;double? b=ChainWord.Number(v[at++]),p=native?18:ChainWord.Number(v[at++]);if(!(b>=0&&b<=36)||!(p>=0&&p<=36)){why="sem as casas decimais dos dois lados";return null;}
   bool first=string.CompareOrdinal(k.Address,pays)<0;string hook=null;double? fee=null;
   if(format=="v4"){if(ChainWord.Number(v[at],3)>0&&ChainWord.Address(v[at],0)==(first?k.Address:pays)&&ChainWord.Address(v[at],1)==(first?pays:k.Address))hook=ChainWord.Address(v[at],4);}
   else{string t0=ChainWord.Address(v[at]),t1=ChainWord.Address(v[at+1]);first=t0==k.Address;if(!(first?t1==pays:t0==pays&&t1==k.Address)){why="o contrato do mercado não confirma o ativo";return null;}if(format=="v3")fee=ChainWord.Number(v[at+2]);}
   return new NetPool{Key=k,Format=format,Quote=pays,First=first,Hook=hook,Fee=fee>=0&&fee<1e6?fee/1e4:null,BaseDecimals=(int)b.Value,QuoteDecimals=(int)p.Value};
  }
  NetPoolRead PumpPools(NetQuote[] all,int[] read,NetPoolRead r){
   var pays=read.Select(i=>Chains.Address(Chain.Id,all[i].QuoteToken)).ToArray();var a=Accounts(read.SelectMany((i,n)=>new[]{all[i].Key.Pair,all[i].Key.Address,pays[n]}).ToArray(),3);NetResult.Copy(a,r);if(!a.Ok)return r;
   for(int n=0;n<read.Length;n++){
    int i=read[n];var k=all[i].Key;var pool=a.Rows[3*n];if(pool==null||pool.Owner!=PumpSwap||pool.Data.Length<PumpLeast||Key58(pool.Data,43)!=k.Address||Key58(pool.Data,75)!=pays[n]){r.Whys[i]="a conta do mercado não confirma o ativo";continue;}
    int? b=MintDecimals(a.Rows[3*n+1]),q=MintDecimals(a.Rows[3*n+2]);if(!b.HasValue||!q.HasValue){r.Whys[i]="sem as casas decimais dos dois lados";continue;}
    r.Pools[i]=new NetPool{Key=k,Format="pumpswap",Quote=pays[n],VaultBase=Key58(pool.Data,139),VaultQuote=Key58(pool.Data,171),BaseDecimals=b.Value,QuoteDecimals=q.Value};
   }return r;
  }

  // ---- What changes, of all the markets in one question
  public const string StateView="0x7ffe42c4a5deea5b0fec41c94c136cf115597227"; // the official reader of the pools of Uniswap V4
  public NetReservesRead Read(NetPool[] pools){return pools.Length==0?Refuse(new NetReservesRead(),"nenhum mercado"):Chain.Form==AddressForm.Solana?PumpRead(pools):EvmRead(pools);}
  NetReservesRead EvmRead(NetPool[] pools){
   var asks=new List<ChainAsk>{new ChainAsk{Method="eth_getBlockByNumber",Args=new object[]{"latest",false}}};
   foreach(var p in pools)if(p.Format=="v2")asks.Add(Now(p.Key.Pair,"0x0902f1ac"));else if(p.Format=="v3"){string who=ChainWord.Pad(p.Key.Pair);asks.Add(Now(p.Key.Pair,"0x3850c7bd"));asks.Add(Now(p.Key.Pair,"0x1a686502"));asks.Add(Now(p.Key.Address,"0x70a08231"+who));asks.Add(Now(p.Quote,"0x70a08231"+who));}else{string id=p.Key.Pair.Substring(2);asks.Add(Now(StateView,"0xc815641c"+id));asks.Add(Now(StateView,"0xfa6793d5"+id));}
   var a=Access.Ask(asks.ToArray(),false,null,EthereumAdapter.StandOf);var r=NetResult.Copy(a,new NetReservesRead());if(!a.Ok)return r;var head=PublicApi.SpareBlock(a.Values[0]);if(head==null)return Fail(r,NetFault.Malformed,"bloco sem conteúdo");
   double age=(a.Received+WorldClock.Shift-head.At).TotalSeconds;if(Math.Abs(age)>StaleSeconds)return Fail(r,NetFault.Stale,"bloco com "+age.ToString("0",CultureInfo.InvariantCulture)+" s");int i=1;
   foreach(var p in pools){
    var x=new NetReserves{Block=head.Number,At=a.Received};r.Rows[p.Key.ToString()]=x;double b=Math.Pow(10,p.BaseDecimals),q=Math.Pow(10,p.QuoteDecimals);
    if(p.Format=="v2"){double? r0=ChainWord.Number(a.Values[i],0),r1=ChainWord.Number(a.Values[i],1);i++;if(!r0.HasValue||!r1.HasValue){x.Why="a fonte não respondeu";continue;}x.Base=(p.First?r0:r1)/b;x.Paid=(p.First?r1:r0)/q;x.Depth=x.Paid;if(x.Base>0&&x.Paid>0)x.Native=x.Paid/x.Base;else x.Why="pool vazio";continue;}
    double? root=ChainWord.Number(a.Values[i],0),active=ChainWord.Number(a.Values[i+1],0),fee=ChainWord.Number(a.Values[i],3);x.Fee=p.Fee;if(p.Format=="v3"){double? hb=ChainWord.Number(a.Values[i+2]),hq=ChainWord.Number(a.Values[i+3]);x.Base=hb/b;x.Paid=hq/q;i+=4;}else{i+=2;if(fee>=0&&fee<1e6)x.Fee=fee/1e4;}
    if(!root.HasValue||!active.HasValue){x.Why="a fonte não respondeu";continue;}double s=root.Value/79228162514264337593543950336.0;if(!(s>0)){x.Why="mercado sem preço inicial";continue;}
    // With the liquidity that is active now, the pool answers like one of constant product with these reserves, until the price leaves the range.
    x.Depth=(p.First?active*s:active/s)/q;if(!(active>0)){x.Why="sem liquidez ativa neste preço";continue;}x.Native=(p.First?s*s:1/(s*s))*b/q;
   }return r;
  }

  // ---- Solana, by the bytes of the accounts: one question brings the pool and its two balances at the same moment, and it costs less to the node than searching by owner,
  // which the public address refused on 12/31/2026. Pool of PumpSwap: 43 asset, 75 token that pays, 139 and 171 their accounts, 245 the virtual reserve (16 bytes).
  public const string PumpSwap="pAMMBay6oceH9fJKBRHGP5D4bD4sWpmSwMn52FMfXEA",TokenProgram="TokenkegQfeZyiNwAJbNbGKPFXCWuBvf9Ss623VQ5DA",Token2022="TokenzQdBNbLqP5VEhdkAS6EPFLC1PHnBqCXEpPxuEb";const int PumpLeast=203,Virtual=245;
  sealed class Account {public string Owner;public byte[] Data;}
  sealed class AccountsRead:NetResult {public Account[] Rows;public long Slot;}
  // The clock of the network goes in the same question and comes from the same moment: without it, a node that stopped an hour ago would give an old price as if it were of now.
  public const string SolClock="SysvarC1ock11111111111111111111111111111111";
  internal static NetStand SolStand(NetValues v,int count){
   if(v.Errors.Length>0&&v.Errors[0]!=null)return null;long slot;var rows=v.Values.Length==0?null:PublicApi.NetAccounts(v.Values[0],count,out slot);if(rows==null)return new NetStand{Flaw="contas em formato inesperado"};if(rows[count-1]==null)return null;var b=rows[count-1].Item2;if(b.Length<40)return null;double s=Little(b,32,8);return s>0&&s<4e9?new NetStand{Height=(long)Little(b,0,8),At=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(s)}:null;
  }
  // True while the only nodes that answer take few accounts in one question: the scan then reads fewer markets in each turn.
  public bool Narrow{get{return Chain.Form==AddressForm.Solana&&Access.Room("getMultipleAccounts",100)<100;}}
  // A node may take only ten accounts in one question (01/01/2027). The ones of a market, three, always go together, and a reading with a part missing is no reading: a hole would look like an account that does not exist.
  AccountsRead Accounts(string[] ids,int group=1){
   int size=Access.Room("getMultipleAccounts",ids.Length+1)-1;size=Math.Max(group,size-size%group);if(size>=ids.Length){var all=OneRead(ids);if(all.Ok)return all;
    // The node that took everything may have just stopped. The smaller ones are asked in the same turn.
    size=Access.Room("getMultipleAccounts",ids.Length+1)-1;size=Math.Max(group,size-size%group);if(size>=ids.Length)return all;}
   AccountsRead whole=null;for(int i=0;i<ids.Length;i+=size){var part=OneRead(ids.Skip(i).Take(size).ToArray());if(!part.Ok)return part;if(whole==null){whole=part;continue;}whole.Rows=whole.Rows.Concat(part.Rows).ToArray();whole.Slot=Math.Min(whole.Slot,part.Slot);whole.Ms+=part.Ms;}return whole;
  }
  AccountsRead OneRead(string[] ids){
   ids=ids.Concat(new[]{SolClock}).ToArray();int count=ids.Length;
   var a=Access.Ask(new[]{new ChainAsk{Method="getMultipleAccounts",Args=new object[]{ids,new Dictionary<string,object>{{"encoding","base64"},{"commitment","confirmed"}}}}},false,null,v=>SolStand(v,count));var r=NetResult.Copy(a,new AccountsRead());if(!a.Ok)return r;if(a.Errors[0]!=null)return Fail(r,NetFault.Refused,RpcCauses.Name(a.Errors[0].Cause));
   var rows=PublicApi.NetAccounts(a.Values[0],ids.Length,out r.Slot);if(rows==null)return Fail(r,NetFault.Malformed,"contas em formato inesperado");r.Rows=rows.Take(count-1).Select(x=>x==null?null:new Account{Owner=x.Item1,Data=x.Item2}).ToArray();return r;
  }
  static double Little(byte[] b,int at,int size){double v=0;for(int i=size-1;i>=0;i--)v=v*256+b[at+i];return v;}
  internal static string Key58(byte[] b,int at){return b.Length<at+32?null:Chains.ToBase58(b.Skip(at).Take(32).ToArray());}
  static bool Tokens(string owner){return owner==TokenProgram||owner==Token2022;}
  static int? MintDecimals(Account a){return a==null||!Tokens(a.Owner)||a.Data.Length<82||a.Data[45]!=1?(int?)null:a.Data[44];}
  // The balance of one account of this token that belongs to this owner. Null = it is something else, and that is not a balance of zero.
  static double? Held(Account a,string mint,string owner){return a==null||!Tokens(a.Owner)||a.Data.Length<165||Key58(a.Data,0)!=mint||owner!=null&&Key58(a.Data,32)!=owner?(double?)null:Little(a.Data,64,8);}
  NetReservesRead PumpRead(NetPool[] pools){
   var a=Accounts(pools.SelectMany(p=>new[]{p.Key.Pair,p.VaultBase,p.VaultQuote}).ToArray(),3);var r=NetResult.Copy(a,new NetReservesRead());if(!a.Ok)return r;
   for(int i=0;i<pools.Length;i++){
    var p=pools[i];var x=new NetReserves{Block=a.Slot,At=a.Received};r.Rows[p.Key.ToString()]=x;var pool=a.Rows[3*i];double? b=Held(a.Rows[3*i+1],p.Key.Address,p.Key.Pair),q=Held(a.Rows[3*i+2],p.Quote,p.Key.Pair);
    if(pool==null||pool.Owner!=PumpSwap||!b.HasValue||!q.HasValue){x.Why="a conta do mercado não existe ou mudou";continue;}x.Base=b/Math.Pow(10,p.BaseDecimals);x.Paid=q/Math.Pow(10,p.QuoteDecimals);if(!(b>0)||!(q>0)){x.Why="pool vazio";continue;}
    // An older account ends before the field, and has none. It is a signed number: a negative one is not known by this code.
    double more=0;if(pool.Data.Length>=Virtual+16){if(pool.Data[Virtual+15]>=128){x.Why="reserva virtual em formato desconhecido";continue;}more=Little(pool.Data,Virtual,16)/Math.Pow(10,p.QuoteDecimals);}x.Depth=x.Paid+more;x.Native=x.Depth/x.Base;
   }return r;
  }

  // ---- The coin of the network in dollars, only for when DEX Screener has said nothing for some minutes. Ethereum: the public feed of Chainlink. Solana: the balances of the SOL/USDC pool of Raydium.
  public const string EthFeed="0x5f4ec3df9cbd43714fe2740f5e3616155c5b8419",SolVault="DQyrAcCrDXQ7NeoqGgDCZwBvWDcYmFCjSb9JtteuvPpz",SolUsdcVault="HLmqeL62xR1QoZ1HKKbXRrdN1p3phKpxRMb2VVopvBBz";public const int FeedHours=2;
  public NetCoinRead Coin(){
   if(Chain.Id==Chains.Ethereum){
    var a=Access.Ask(new[]{Now(EthFeed,"0xfeaf968c")});var r=NetResult.Copy(a,new NetCoinRead());if(!a.Ok)return r;double? v=ChainWord.Number(a.Values[0],1),at=ChainWord.Number(a.Values[0],3);if(!(v>0&&v<1e16)||!(at>0&&at<4e9))return Fail(r,NetFault.Malformed,"cotação da moeda em formato inesperado");
    double age=(a.Received+WorldClock.Shift-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(at.Value)).TotalHours;if(age>FeedHours)return Fail(r,NetFault.Stale,"cotação da moeda com "+age.ToString("0",CultureInfo.InvariantCulture)+" h");r.Usd=v/1e8;return r;
   }
   if(Chain.Id==Chains.Solana){var a=Accounts(new[]{SolVault,SolUsdcVault});var r=NetResult.Copy(a,new NetCoinRead());if(!a.Ok)return r;double? s=Held(a.Rows[0],Chain.Wrapped,null),u=Held(a.Rows[1],"EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v",null);if(!(s>1e12)||!(u>1e9)||Key58(a.Rows[0].Data,32)!=Key58(a.Rows[1].Data,32))return Fail(r,NetFault.Malformed,"pool de referência em formato inesperado");r.Usd=u/1e6/(s/1e9);return r;}
   return Refuse(new NetCoinRead(),"sem leitura da moeda nesta rede");
  }

  // ---- New markets of Ethereum, by the contracts that create them. From = the next block that was not read yet. Zero = only the newest blocks.
  public const string FactoryV2="0x5c69bee701ef814a2b6a3edd4b1652cb9cc5aa6f",FactoryV3="0x1f98431c8ad98523631ae4a59f267346ea31f984",ManagerV4="0x000000000004444c5dc75cb358380d2e3de08a90";
  public const string MadeV2="0x0d3648bd0f6ba80134a33ba9275ac585d9d315f0ad8355cddefde31afa28d0e9",MadeV3="0x783cca1c0412dd0d695e784568c96da2e9c22ff989357a2e8b1d9b2b4e6b7118",MadeV4="0xdd466e674ea557f56295e2d0218a125ea4b4f0f6f3307b95f85e6110838d6438";
  static string Hex(long n){return "0x"+n.ToString("x",CultureInfo.InvariantCulture);}
  public NetNewPools NewPools(long from){
   if(Chain.Id!=Chains.Ethereum)return Refuse(new NetNewPools(),"rede sem leitura de mercados novos na cadeia");
   var h=Access.Ask(new[]{new ChainAsk{Method="eth_getBlockByNumber",Args=new object[]{"latest",false}}},true,null,EthereumAdapter.StandOf);var r=NetResult.Copy(h,new NetNewPools());if(!h.Ok)return r;var head=PublicApi.SpareBlock(h.Values[0]);if(head==null)return Fail(r,NetFault.Malformed,"bloco sem conteúdo");
   if(Math.Abs((h.Received+WorldClock.Shift-head.At).TotalSeconds)>StaleSeconds)return Fail(r,NetFault.Stale,"bloco atrasado");long to=head.Number;if(from<=0)from=to-LogBlocks+1;r.To=from-1;if(from>to)return r;long least=to-(long)Pieces*LogBlocks+1;if(from<least){r.Missed=least-from;from=least;r.To=from-1;}
   var rows=new List<NetFind>();for(;from<=to;from+=LogBlocks){
    long end=Math.Min(to,from+LogBlocks-1);var a=Access.Ask(new[]{new ChainAsk{Method="eth_getLogs",Args=new object[]{new Dictionary<string,object>{{"address",new[]{FactoryV2,FactoryV3,ManagerV4}},{"topics",new object[]{new[]{MadeV2,MadeV3,MadeV4}}},{"fromBlock",Hex(from)},{"toBlock",Hex(end)}}}}},true,h.Source);
    // What was already read stays. The rest is asked again from there.
    if(!a.Ok||a.Errors[0]!=null){r.Rows=rows.ToArray();return Fail(NetResult.Copy(a,r),a.Ok?NetFault.Refused:a.Fault,a.Ok?RpcCauses.Name(a.Errors[0].Cause):a.Why);}
    var made=PublicApi.NetMade(a.Values[0],from,end);if(made==null){r.Rows=rows.ToArray();return Fail(NetResult.Copy(a,r),NetFault.Malformed,"eventos inválidos");}
    foreach(var m in made){r.Pools++;if(m[3]!=null)r.Hooks[m[3]]=m[4];bool k0=NetMoney.Known(Chain,m[1]),k1=NetMoney.Known(Chain,m[2]);if(k0==k1){r.Other++;continue;}rows.Add(new NetFind{Token=k0?m[2]:m[1],From="pool novo "+m[0],At=a.Received});}r.To=end;NetResult.Copy(a,r);
   }r.Rows=rows.ToArray();return r;
  }
 }
 public static partial class PublicApi {
  // Owner and bytes of each account, in the order of the question. Null inside = the account does not exist. Null = the whole answer is useless.
  internal static Tuple<string,byte[]>[] NetAccounts(object answer,int count,out long slot){
   slot=Slot(answer);var list=V(answer,"value") as System.Collections.IList;if(slot==0||list==null||list.Count!=count)return null;var rows=new Tuple<string,byte[]>[count];
   for(int i=0;i<count;i++){if(list[i]==null)continue;var data=V(list[i],"data") as System.Collections.IList;if(data==null||data.Count!=2||data[1] as string!="base64")return null;try{rows[i]=Tuple.Create(S(list[i],"owner"),Convert.FromBase64String((string)data[0]));}catch(FormatException){return null;}}return rows;
  }
  // Format, token 0, token 1 and, in V4, the number of the market and its hook. One strange row refuses everything.
  internal static List<string[]> NetMade(object answer,long from,long to){
   var list=answer as System.Collections.IList;if(list==null)return null;var rows=new List<string[]>();
   foreach(var x in list){
    string who=S(x,"address").ToLowerInvariant();double? block=EvmAdapter.EvmQuantity(V(x,"blockNumber"));var t=A(V(x,"topics")).Select(y=>y as string).ToArray();if(!(block>=from&&block<=to)||t.Any(y=>y==null))return null;
    string f=who==NetChainReader.FactoryV2&&t[0]==NetChainReader.MadeV2&&t.Length==3?"v2":who==NetChainReader.FactoryV3&&t[0]==NetChainReader.MadeV3&&t.Length==4?"v3":who==NetChainReader.ManagerV4&&t[0]==NetChainReader.MadeV4&&t.Length==4?"v4":null;if(f==null)return null;
    int at=f=="v4"?2:1;string a=ChainWord.Address(t[at]),b=ChainWord.Address(t[at+1]);string hook=f=="v4"?ChainWord.Address(V(x,"data"),2):null;if(a==null||b==null||f=="v4"&&hook==null)return null;if(!(V(x,"removed") is bool&&(bool)V(x,"removed")))rows.Add(new[]{f,a,b,f=="v4"?t[1].ToLowerInvariant():null,hook});
   }return rows;
  }
 }
}
