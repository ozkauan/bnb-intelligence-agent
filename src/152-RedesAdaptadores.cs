using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // One adapter for each network: how to find assets, read quotes, prove decimals and authorities, count events, measure the cost of the network and read its clock.
 // They all answer in the same types, and none of them decides anything. A field that the source did not send is null, never zero.

 // A quote of one exact market. Origin = who said it. Received = when the program knew it. Flag = why it must not be used as a price, or null.
 public sealed class NetQuote {
  public AssetKey Key;public string Symbol,Name,QuoteToken,Origin,Flag;public string[] Labels=new string[0];public double? Price,PriceNative,Liquidity,LiqBase,LiqQuote,Volume5,Change5,Cap;public int? Buys5,Sells5;public DateTime? PairCreated;public DateTime Received;public double? CacheAge;
  // Read in the chain, in dollars, at this price. DepthUsd = the balance of the paying side of a pool x*y=k that would move like this one now, with the virtual reserve of PumpSwap or the active liquidity of a concentrated pool. RealUsd = what the pool really holds: a sale never receives more. FeePct = the fee that the pool itself declares.
  public double? DepthUsd,RealUsd,FeePct;public DateTime? DepthAt;public long? Block; // Block = where it was read, when it came from the chain
  public bool Usable{get{return ObservationResearch.Positive(Price)&&ObservationResearch.Positive(Liquidity)&&Flag==null;}}
  public NetQuote Copy(){return (NetQuote)MemberwiseClone();}
  // What the source would repeat if it were stopped.
  internal string Content{get{return string.Join("|",new object[]{Price,Liquidity,Volume5,Buys5,Sells5,LiqBase,LiqQuote}.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)));}}
 }
 // Tokens = found in this answer, in the order of the source, each one once. Other = rows of other networks. Bad = rows without a valid address.
 public sealed class NetFound:NetResult {public string[] Tokens=new string[0];public int Other,Bad;}
 public sealed class NetQuotes:NetResult {public NetQuote[] Rows=new NetQuote[0];public int Bad;}
 public sealed class NetFacts:NetResult {public List<StudyReading> Rows=new List<StudyReading>();public int? Decimals,QuoteDecimals;}
 public sealed class NetTime:NetResult {public long? Block;public DateTime? BlockAt;public double? AgeSeconds;}
 // What the network itself charges, without the fee of the pool, price impact, tax or what bots take. Deposit = comes back when the account is closed.
 public sealed class NetCost:NetResult {public double? CoinUsd,Native,SideUsd,DepositUsd;public string Text,Limits;public double? RoundTripPct(double usd){return SideUsd.HasValue&&usd>0?(double?)(200*SideUsd.Value/usd):null;}}

 public abstract class NetAdapter {
  public readonly ChainInfo Chain;public readonly NetAccess Access;
  protected NetAdapter(string chain,NetAccess access){Chain=Chains.Find(chain);Access=access;}
  public static string StudyOf(string chain){return chain==Chains.Bsc?StudiesP1.Bsc:chain==Chains.Ethereum?StudiesP1.Ethereum:StudiesP1.Solana;}
  public abstract NetFacts Facts(AssetKey k,NetQuote q);public abstract NetFacts Events(AssetKey k);public abstract NetTime Clock();public abstract NetCost Cost(double? coinUsd);
  public const int MostTokens=30;
  // DEX Screener lists what the projects announced themselves. It is not a sample of every new token of the network, and the report says so.
  public NetFound Discover(int turn){return PublicApi.NetTokens(Chain,Access.Dex(turn%2==0?"/token-profiles/latest/v1":"/token-boosts/latest/v1",StudyPriority.Background));}
  public NetQuotes Quotes(string[] tokens){if(tokens.Length==0||tokens.Length>MostTokens)throw new ArgumentException("de 1 a "+MostTokens+" ativos");return PublicApi.NetPairs(Chain,Access.Dex("/tokens/v1/"+Chain.Id+"/"+string.Join(",",tokens)));}
  // The batch by token may bring only the main market. The exact one is asked before saying that it is gone.
  public NetQuotes Exact(AssetKey k){return PublicApi.NetPairs(Chain,Access.Dex("/latest/dex/pairs/"+Chain.Id+"/"+k.Pair));}
  protected StudyReading Fact(string key,double? value,string text,NetResult r,long block,DateTime? at,string limits=null){return new StudyReading{Key=key,Value=value,Text=text,State=ReadingState.Proven,Source=r.Source,Block=block,BlockAt=at,KnownAt=r.Received,Coverage=1,Trust=Trust.Medium,Operators=1,Rules=NetObserver.Rules,Limits=limits};}
  protected static StudyReading None(string key,string why,NetResult r,bool failed=false){return new StudyReading{Key=key,State=failed?ReadingState.Failed:ReadingState.Unknown,Why=why,Source=r.Source,KnownAt=r.Received,Rules=NetObserver.Rules};}
  // The price that the balances of a pool of constant product give, against the one that the source declared, both in the token that pays. 1 = the same.
  internal static double? ChainPriceRatio(double? baseUnits,double? quoteUnits,double? declared){return baseUnits>0&&quoteUnits>0&&declared>0?(double?)(quoteUnits.Value/baseUnits.Value/declared.Value):null;}
  internal static StudyReading Compared(double ratio,NetResult r,long block,DateTime? at){return new StudyReading{Key="reserva_cadeia_x",Value=Math.Round(ratio,6),State=ReadingState.Estimated,Source=r.Source,Block=block,BlockAt=at,KnownAt=r.Received,Coverage=1,Trust=Trust.Medium,Operators=1,Rules=NetObserver.Rules,Limits="Preço dos saldos sobre o preço declarado. As duas leituras são de momentos diferentes."};}
 }

 // The networks that speak like Ethereum share the questions and never the nodes. The answers of one reading are all about the same block.
 public abstract class EvmAdapter:NetAdapter {
  protected EvmAdapter(string chain,NetAccess access):base(chain,access){}
  // Calls to contracts, at one block of now. The block is added here. Receipts = questions that have no block.
  protected abstract NetValues AtNow(ChainAsk[] asks);protected abstract NetValues Loose(ChainAsk[] asks);
  protected abstract NetValues Logs(string pair,out List<ChainLog> rows,out int blocks);protected abstract double? GasPrice(NetResult to);
  protected virtual double? AssumedGas{get{return null;}}
  protected static NetValues Refuse(string why){var now=DateTime.UtcNow;return new NetValues{Fault=NetFault.Refused,Sent=false,Why=why,Asked=now,Received=now};}
  static ChainAsk Call(string to,string data){return ChainAsk.Call(to,data);}
  public override NetTime Clock(){var r=AtNow(new[]{Call(Chain.Wrapped,"0x313ce567")});var t=NetResult.Copy(r,new NetTime());if(!r.Ok)return t;t.Block=r.Block;t.BlockAt=r.BlockAt;if(r.BlockAt.HasValue)t.AgeSeconds=Math.Round((r.Received+WorldClock.Shift-r.BlockAt.Value).TotalSeconds,1);return t;}
  public override NetFacts Facts(AssetKey k,NetQuote q){
   bool contract=PublicApi.IsAddress(k.Pair);string pays=q==null?null:Chains.Address(Chain.Id,q.QuoteToken);
   var asks=new List<ChainAsk>{Call(k.Address,"0x313ce567"),Call(k.Address,"0x18160ddd"),Call(k.Address,"0x8da5cb5b")};if(contract){asks.Add(Call(k.Pair,"0x0dfe1681"));asks.Add(Call(k.Pair,"0xd21220a7"));asks.Add(Call(k.Pair,"0x0902f1ac"));}if(contract&&pays!=null&&pays!=Chain.Wrapped)asks.Add(Call(pays,"0x313ce567"));
   var r=AtNow(asks.ToArray());var f=NetResult.Copy(r,new NetFacts());if(!r.Ok)return f;Func<int,bool> late=i=>r.Errors[i]!=null&&r.Errors[i].Cause!=RpcCause.Reverted;long block=r.Block;var at=r.BlockAt;
   double? dec=ChainWord.Number(r.Values[0]);if(dec>=0&&dec<=36&&dec==Math.Floor(dec.Value)){f.Decimals=(int)dec.Value;f.Rows.Add(Fact("casas_decimais_n",dec,null,r,block,at));}else f.Rows.Add(None("casas_decimais_n",late(0)?RpcCauses.Name(r.Errors[0].Cause):"o contrato não informa",r,late(0)));
   double? supply=ChainWord.Number(r.Values[1]);if(supply.HasValue&&f.Decimals.HasValue)f.Rows.Add(Fact("oferta_total",supply/Math.Pow(10,f.Decimals.Value),null,r,block,at));else f.Rows.Add(None("oferta_total",supply.HasValue?"sem casas decimais":"o contrato não informa",r,late(1)));
   string owner=ChainWord.Address(r.Values[2]);if(owner!=null)f.Rows.Add(Fact("dono_contrato",null,owner.Trim('0','x')==""?"sem dono":owner,r,block,at));else f.Rows.Add(None("dono_contrato","o contrato não informa. Isso não prova que não haja dono",r,late(2)));
   if(!contract){f.Rows.Add(None("reserva_cadeia_x","mercado sem contrato próprio (Uniswap V4): sem leitura",r));return f;}
   string a=ChainWord.Address(r.Values[3]),b=ChainWord.Address(r.Values[4]);bool first=a==k.Address;if(a==null||b==null||first==(b==k.Address)){f.Rows.Add(None("reserva_cadeia_x",late(3)||late(4)?"a fonte não respondeu":"o contrato do mercado não confirma o ativo",r,late(3)||late(4)));return f;}
   f.Rows.Add(Fact("mercado_confirmado",null,"o mercado negocia este ativo",r,block,at));string other=first?b:a;double? r0=ChainWord.Number(r.Values[5],0),r1=ChainWord.Number(r.Values[5],1);
   if(!r0.HasValue||!r1.HasValue){f.Rows.Add(None("reserva_cadeia_x",late(5)?"a fonte não respondeu":"liquidez concentrada: os saldos não formam o preço",r,late(5)));return f;}
   double? unit=other==Chain.Wrapped?18:other==pays&&asks.Count>6?ChainWord.Number(r.Values[6]):null;if(!unit.HasValue||!f.Decimals.HasValue||!(unit<=36)){f.Rows.Add(None("reserva_cadeia_x","sem as casas decimais dos dois lados",r));return f;}
   f.QuoteDecimals=(int)unit.Value;double x=(first?r0:r1).Value/Math.Pow(10,f.Decimals.Value),y=(first?r1:r0).Value/Math.Pow(10,unit.Value);f.Rows.Add(Fact("reserva_base",x,null,r,block,at));f.Rows.Add(Fact("reserva_cotacao",y,null,r,block,at));
   var ratio=other==pays?ChainPriceRatio(x,y,q.PriceNative):null;f.Rows.Add(ratio.HasValue?Compared(ratio.Value,r,block,at):None("reserva_cadeia_x","sem preço declarado no mesmo token para comparar",r));return f;
  }
  // ---- Trades. The newest transactions are kept, because what they paid is the only cost that was really seen.
  readonly object gate=new object();readonly Queue<string> txs=new Queue<string>();readonly Queue<float> gas=new Queue<float>(),wei=new Queue<float>();public const int Sampled=15,Enough=3;
  public override NetFacts Events(AssetKey k){
   if(!PublicApi.IsAddress(k.Pair))return NetResult.Copy(Refuse("mercado sem contrato próprio (Uniswap V4)"),new NetFacts());
   List<ChainLog> rows;int blocks;var r=Logs(k.Pair,out rows,out blocks);var f=NetResult.Copy(r,new NetFacts());if(!r.Ok)return f;
   // An empty list is not a proof that nothing happened: some nodes answer it for a period that they do not have.
   if(rows.Count==0){f.Rows.Add(None("trocas_n","lista vazia de um só operador: não prova que não houve negócios",r));return f;}
   var swaps=rows.Where(e=>e.Topics.Length>0&&(e.Topics[0]==SwapCodec.SwapV2||e.Topics[0]==SwapCodec.SwapV3||e.Topics[0]==SwapCodec.SwapPancakeV3)).ToArray();lock(gate)foreach(var t in swaps.Select(e=>e.Tx).Distinct().Reverse().Take(2)){txs.Enqueue(t);while(txs.Count>6)txs.Dequeue();}
   f.Rows.Add(Fact("trocas_n",swaps.Length,null,r,r.Block,r.BlockAt,"Nos últimos "+blocks+" blocos. O tempo de um bloco muda com a rede."));f.Rows.Add(Fact("eventos_janela_blocos_n",blocks,null,r,r.Block,r.BlockAt));return f;
  }
  public override NetCost Cost(double? coin){
   string[] ask;lock(gate){ask=txs.ToArray();txs.Clear();}NetResult from=null;
   if(ask.Length>0){var r=Loose(ask.Select(ChainAsk.Receipt).ToArray());if(r.Ok){from=r;foreach(var v in r.Values){double? g=EvmQuantity(Field(v,"gasUsed")),p=EvmQuantity(Field(v,"effectiveGasPrice"));if(g>0&&p>=0)lock(gate){gas.Enqueue((float)g.Value);wei.Enqueue((float)(g.Value*p.Value));while(gas.Count>Sampled){gas.Dequeue();wei.Dequeue();}}}}else if(!r.Waits)from=r;}
   var c=new NetCost{CoinUsd=coin};double? price=GasPrice(c);double? units;float[] paid;lock(gate){units=gas.Count>=Enough?SourceHealth.Percentile(gas,.5):AssumedGas;paid=wei.ToArray();}bool seen=paid.Length>=Enough;
   if(price>0&&units>0){c.Native=price*units/1e18;c.Text="gas a "+(price.Value/1e9).ToString("0.###",CultureInfo.InvariantCulture)+" gwei, "+units.Value.ToString("0",CultureInfo.InvariantCulture)+" por troca "+(seen?"(mediana de "+paid.Length+" trocas reais)":"(suposto)");}
   else if(seen){c.Fault=NetFault.None;c.Sent=true;c.Why=null;c.Source=from==null?"trocas lidas antes":from.Source;c.Received=DateTime.UtcNow;c.Native=SourceHealth.Percentile(paid,.5)/1e18;c.Text="mediana do que "+paid.Length+" trocas reais pagaram à rede";}
   else if(c.Ok){c.Fault=NetFault.Refused;c.Sent=false;c.Why="poucas trocas lidas para medir o custo";c.Received=DateTime.UtcNow;}
   c.Limits=(seen?"As trocas podem ter mais de uma etapa. ":"")+"Não inclui a autorização da primeira venda, a taxa do pool, o impacto, o imposto nem bots.";if(c.Native.HasValue){if(coin>0)c.SideUsd=c.Native*coin;else c.Why="sem preço da moeda "+Chain.Coin;}return c;
  }
  static object Field(object o,string k){object x;var d=o as Dictionary<string,object>;return d!=null&&d.TryGetValue(k,out x)?x:null;}
  internal static double? EvmQuantity(object v){string s=v as string;return s==null||s.Length<3||s.Length>66||!s.StartsWith("0x",StringComparison.Ordinal)?null:MultiEvidence.UInt256("0x"+s.Substring(2).PadLeft(64,'0'));}
 }

 public sealed class EthereumAdapter:EvmAdapter {
  // An assumption, used only until three real trades are read: about what a simple swap spends.
  public const double SwapGas=180000,StaleSeconds=120;public const int LogBlocks=100;protected override double? AssumedGas{get{return SwapGas;}}
  // Free addresses without a key. PublicNode answered here on 12/31/2026, with 10 questions in a request and thousands of blocks of events; the agent only uses its address of BNB Chain, which is another one.
  // The other two were tested by a third party in 12/2026: 3 questions in a request and 100 blocks of events, and 200 calls each 5 minutes.
  public static NetNode[] Public(){return new[]{new NetNode("Nó Ethereum P2","https://ethereum-rpc.publicnode.com",20,300,60,"Allnodes"),new NetNode("Nó Ethereum 1","https://eth.drpc.org",3,LogBlocks,30,"dRPC"),new NetNode("Nó Ethereum 2","https://rpc.flashbots.net",10,0,4,"Flashbots")};}
  public EthereumAdapter(NetAccess access=null):base(Chains.Ethereum,access??new NetAccess(Chains.Find(Chains.Ethereum),StudiesP1.Ethereum,Public())){}
  static string Hex(long n){return "0x"+n.ToString("x",CultureInfo.InvariantCulture);}
  // The first answer is the newest block.
  internal static NetStand StandOf(NetValues v){if(v.Errors.Length>0&&v.Errors[0]!=null)return null;var b=v.Values.Length==0?null:PublicApi.SpareBlock(v.Values[0]);return b==null?new NetStand{Flaw="bloco sem conteúdo"}:new NetStand{Height=b.Number,At=b.At};}
  NetValues Head(bool logs,out SpareHead h){
   h=null;var r=Access.Ask(new[]{new ChainAsk{Method="eth_getBlockByNumber",Args=new object[]{"latest",false}}},logs,null,StandOf);if(!r.Ok)return r;var x=PublicApi.SpareBlock(r.Values[0]);if(x==null){r.Fault=NetFault.Malformed;r.Why="bloco sem conteúdo";return r;}
   double age=(r.Received+WorldClock.Shift-x.At).TotalSeconds;if(Math.Abs(age)>StaleSeconds){r.Fault=NetFault.Stale;r.Why=age>0?"bloco com "+age.ToString("0",CultureInfo.InvariantCulture)+" s":"bloco com hora no futuro";return r;}h=x;return r;
  }
  protected override NetValues AtNow(ChainAsk[] asks){SpareHead h;var r=Head(false,out h);if(h==null)return r;r=Access.Ask(asks.Select(a=>new ChainAsk{Method=a.Method,Args=a.Args.Concat(new object[]{Hex(h.Number)}).ToArray()}).ToArray(),false,r.Source);r.Block=h.Number;r.BlockAt=h.At;return r;}
  protected override NetValues Loose(ChainAsk[] asks){return Access.Ask(asks);}
  protected override NetValues Logs(string pair,out List<ChainLog> rows,out int blocks){
   rows=null;blocks=LogBlocks;SpareHead h;var r=Head(true,out h);if(h==null)return r;long from=Math.Max(0,h.Number-LogBlocks+1);
   r=Access.Ask(new[]{new ChainAsk{Method="eth_getLogs",Args=new object[]{new Dictionary<string,object>{{"address",pair},{"fromBlock",Hex(from)},{"toBlock",Hex(h.Number)}}}}},true,r.Source);if(!r.Ok)return r;
   rows=r.Errors[0]!=null?null:PublicApi.SpareLogs(r.Values[0],pair,from,h.Number);if(rows==null){r.Fault=r.Errors[0]!=null?NetFault.Refused:NetFault.Malformed;r.Why=r.Errors[0]!=null?RpcCauses.Name(r.Errors[0].Cause):"eventos inválidos";}r.Block=h.Number;r.BlockAt=h.At;return r;
  }
  protected override double? GasPrice(NetResult to){var r=Access.Ask(new[]{new ChainAsk{Method="eth_gasPrice"}});NetResult.Copy(r,to);if(!r.Ok)return null;double? wei=EvmQuantity(r.Values[0]);if(wei>0)return wei;to.Fault=NetFault.Malformed;to.Why="preço do gas inválido";return null;}
 }

 // BNB Chain, collected like the others only to compare them. The markets come from the same lists, and never from what the agent found: the sample of the agent has its
 // own filters. The chain is read by the experimental access of the studies, so with it off the decimals, the trades and the cost are unknown here.
 public sealed class BnbAdapter:EvmAdapter {
  public const int LogBlocks=500;
  public BnbAdapter(NetAccess access=null):base(Chains.Bsc,access??new NetAccess(Chains.Find(Chains.Bsc),StudiesP1.Bsc,new NetNode[0])){}
  static NetValues Take(ChainResult from){
   var now=DateTime.UtcNow;var r=new NetValues{Why=from.Why,Source=from.Node,Asked=from.Stamp==null?now:from.Stamp.AskedAt,Received=from.Stamp==null?now:from.Stamp.ReceivedAt,Ms=from.Stamp==null?0:from.Stamp.LatencyMs,Block=from.Block??0,BlockAt=from.Stamp==null?null:from.Stamp.BlockAt};
   r.Fault=from.Ok?NetFault.None:from.Issue==AskIssue.Off?NetFault.Off:from.Issue==AskIssue.Busy?NetFault.Busy:from.Issue==AskIssue.Limited?NetFault.Limited:from.Issue==AskIssue.Transient||from.Issue==AskIssue.NotYet?NetFault.Unreachable:NetFault.Refused;r.Sent=from.Ok||r.Fault==NetFault.Unreachable||r.Fault==NetFault.Refused;return r;
  }
  NetValues Read(ChainAsk[] asks){
   if(Access.Stopped!=null){var no=Refuse(Access.Stopped);no.Fault=NetFault.Off;return no;}var a=SpareChain.Now.Read(new ChainRequest{Study=StudiesP1.Bsc,Priority=StudyPriority.Background,Asks=asks});var r=Take(a);if(!r.Ok)return r;r.Values=a.Values;r.Errors=new RpcException[a.Values.Length];
   // The access tells the refusal of one question in the text, by its position. A contract that refused has answered; everything else is a failure.
   for(int i=0;i<r.Errors.Length;i++)if(a.Values[i]==null&&a.Why!=null){string start="pergunta "+(i+1)+": ";var part=a.Why.Split(new[]{"; "},StringSplitOptions.None).FirstOrDefault(x=>x.StartsWith(start,StringComparison.Ordinal));if(part!=null)r.Errors[i]=new RpcException(null,part==start+RpcCauses.Name(RpcCause.Reverted)?"revert":"sem resposta");}
   return r;
  }
  protected override NetValues AtNow(ChainAsk[] asks){return Read(asks);}protected override NetValues Loose(ChainAsk[] asks){return Read(asks);}
  protected override NetValues Logs(string pair,out List<ChainLog> rows,out int blocks){
   rows=null;blocks=LogBlocks;var head=Read(new[]{ChainAsk.Call(Chain.Wrapped,"0x313ce567")});if(!head.Ok)return head;long from=Math.Max(0,head.Block-LogBlocks+1);
   var a=SpareChain.Now.Logs(new LogRequest{Study=StudiesP1.Bsc,Priority=StudyPriority.Background,Address=pair,From=from,To=head.Block});var r=Take(a);if(!r.Ok)return r;if(!a.Complete){r.Fault=NetFault.Refused;r.Why="só parte do período foi lida: "+a.Why;return r;}rows=a.Rows.ToList();return r;
  }
  protected override double? GasPrice(NetResult to){to.Source="acesso experimental";to.Received=DateTime.UtcNow;return null;} // that access does not ask it: here the cost only comes from real trades
 }

 public sealed class SolanaAdapter:NetAdapter {
  // The fixed part is a rule of the network: 5,000 lamports for one signature. The compute units are an assumption about a simple swap.
  public const double BaseLamports=5000,SwapUnits=200000,StaleSeconds=60;public const int Signatures=100;
  // Three operators, free and without a key, by their own pages on 01/01/2027. Solana Foundation: 100 requests each 10 seconds and 40 of the same method, not for production
  // (solana.com/docs/references/clusters); api.mainnet.solana.com is the same operator and is not another source. PublicNode, of Allnodes: its terms allow scripts and bots, do not tell the limit and
  // forbid going around it (publicnode.com/terms); getProgramAccounts asks for an account there. Solana Vibe Station: "rate-limited, no auth" (docs.solanavibestation.com), seen at about one a second, and each
  // account of a question counts as a request. So it is the last one, with one question at a time and few accounts. The last two were not asked from here: only the program in use proves them.
  public static NetNode[] Public(){return new[]{new NetNode("Nó Solana 1","https://api.mainnet-beta.solana.com",5,1,60,"Solana Foundation"),new NetNode("Nó Solana 2","https://solana-rpc.publicnode.com",5,1,40,"Allnodes",10),new NetNode("Nó Solana 3","https://public.rpc.solanavibestation.com",1,1,20,"Solana Vibe Station",5)};}
  public SolanaAdapter(NetAccess access=null):base(Chains.Solana,access??new NetAccess(Chains.Find(Chains.Solana),StudiesP1.Solana,Public())){}
  static Dictionary<string,object> Options(params object[] more){var d=new Dictionary<string,object>{{"commitment","confirmed"}};for(int i=0;i+1<more.Length;i+=2)d[(string)more[i]]=more[i+1];return d;}
  // A late node gives its place to the next one.
  public override NetTime Clock(){NetTime t=null;for(int i=Math.Max(1,Access.Nodes.Length);i>0;i--){t=ClockOnce();if(t.Fault!=NetFault.Stale||Access.Nodes.Length==0)break;Access.Late(t.Source,t.Why);}return t;}
  NetTime ClockOnce(){
   var t=new NetTime();var r=Access.Ask(new[]{new ChainAsk{Method="getSlot",Args=new object[]{Options()}}});NetResult.Copy(r,t);if(!r.Ok)return t;long slot;if(!long.TryParse(Convert.ToString(r.Values[0],CultureInfo.InvariantCulture),out slot)||slot<=0){t.Fault=NetFault.Malformed;t.Why="slot inválido";return t;}
   t.Block=slot;r=Access.Ask(new[]{new ChainAsk{Method="getBlockTime",Args=new object[]{slot}}},false,r.Source);NetResult.Copy(r,t);if(!r.Ok)return t;double s;if(r.Values[0]==null||!double.TryParse(Convert.ToString(r.Values[0],CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out s)||!(s>0&&s<4e9)){t.Why="a fonte não informou a hora do slot";return t;}
   t.BlockAt=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(s);t.AgeSeconds=Math.Round((t.Received+WorldClock.Shift-t.BlockAt.Value).TotalSeconds,1);if(Math.Abs(t.AgeSeconds.Value)>StaleSeconds){t.Fault=NetFault.Stale;t.Why="slot com "+t.AgeSeconds.Value.ToString("0",CultureInfo.InvariantCulture)+" s";}return t;
  }
  public override NetFacts Facts(AssetKey k,NetQuote q){
   // The balances were searched by owner, two searches in one request. The public node answers that with 429 at any pace, and the whole address waited for it, so the chain was never read. They are now read by their addresses, which the pool itself tells.
   string pays=q==null?null:Chains.Address(Chain.Id,q.QuoteToken);bool balances=k.Pair!=""&&pays!=null;
   var f=new NetFacts();var r=Access.Ask(new[]{new ChainAsk{Method="getMultipleAccounts",Args=new object[]{new[]{k.Address},Options("encoding","jsonParsed")}}});NetResult.Copy(r,f);if(!r.Ok)return f;var m=r.Errors[0]!=null?null:PublicApi.SolanaMint(r.Values[0]);
   if(m==null){f.Rows.Add(None("casas_decimais_n",r.Errors[0]!=null?RpcCauses.Name(r.Errors[0].Cause):"a conta não é um token",r,r.Errors[0]!=null));return f;}
   f.Decimals=m.Decimals;f.Rows.Add(Fact("casas_decimais_n",m.Decimals,null,r,m.Slot,null));f.Rows.Add(m.Supply.HasValue?Fact("oferta_total",m.Supply/Math.Pow(10,m.Decimals),null,r,m.Slot,null):None("oferta_total","a fonte não informou",r));
   // Who may create more units, and who may freeze the account of a holder, which stops the sale.
   f.Rows.Add(!m.MintKnown?None("poder_de_emitir","a fonte não informou",r):Fact("poder_de_emitir",null,m.MintAuthority??"ninguém",r,m.Slot,null));f.Rows.Add(!m.FreezeKnown?None("poder_de_congelar","a fonte não informou",r):Fact("poder_de_congelar",null,m.FreezeAuthority??"ninguém",r,m.Slot,null));
   f.Rows.Add(Fact("programa_do_token",null,m.Program,r,m.Slot,null));if(m.Extensions.Length>0)f.Rows.Add(Fact("extensoes_do_token",null,string.Join(" ",m.Extensions),r,m.Slot,null));if(m.TransferFeePct.HasValue)f.Rows.Add(Fact("taxa_transferencia_pct",m.TransferFeePct,null,r,m.Slot,null));
   if(!balances){f.Rows.Add(None("reserva_cadeia_x","mercado sem endereço ou sem token de pagamento",r));return f;}
   // Only in PumpSwap the pool tells its two accounts and its virtual reserve, and the price comes from them. In the other formats the balances do not make the price, and nothing is asked.
   if(k.Dex!="pumpswap"){f.Rows.Add(None("reserva_cadeia_x","formato em que os saldos não formam o preço",r));return f;}
   var chain=new NetChainReader(Chain,Access);var made=chain.Pool(new NetQuote{Key=k,QuoteToken=pays});if(made.Pool==null){f.Rows.Add(None("reserva_cadeia_x",made.Ok?made.Whys[0]:"a fonte não respondeu",made,!made.Ok));return f;}
   var read=chain.Read(new[]{made.Pool});NetReserves x;if(!read.Ok||!read.Rows.TryGetValue(k.ToString(),out x)){f.Rows.Add(None("reserva_cadeia_x","a fonte não respondeu",read,true));return f;}f.QuoteDecimals=made.Pool.QuoteDecimals;
   if(x.Base.HasValue)f.Rows.Add(Fact("reserva_base",x.Base,null,read,x.Block,null));if(x.Paid.HasValue)f.Rows.Add(Fact("reserva_cotacao",x.Paid,null,read,x.Block,null));if(x.Depth.HasValue&&x.Paid.HasValue)f.Rows.Add(Fact("reserva_virtual_cotacao",x.Depth-x.Paid,null,read,x.Block,null));
   var ratio=x.Native>0&&q.PriceNative>0?x.Native/q.PriceNative:null;f.Rows.Add(ratio.HasValue?Compared(ratio.Value,read,x.Block,null):None("reserva_cadeia_x",x.Why??"sem preço declarado para comparar",read));return f;
  }
  public override NetFacts Events(AssetKey k){
   var f=new NetFacts();if(k.Pair==""){f.Fault=NetFault.Refused;f.Sent=false;f.Why="mercado sem endereço";f.Received=DateTime.UtcNow;return f;}
   var r=Access.Ask(new[]{new ChainAsk{Method="getSignaturesForAddress",Args=new object[]{k.Pair,Options("limit",Signatures)}}},true);NetResult.Copy(r,f);if(!r.Ok)return f;var e=r.Errors[0]!=null?null:PublicApi.SolanaSignatures(r.Values[0]);
   if(e==null||e.Count==0){f.Rows.Add(None("transacoes_n",e==null?"resposta inválida ou recusada":"lista vazia de um só operador: não prova que não houve transações",r,e==null));return f;}
   long slot=e.Max(x=>x.Slot);var times=e.Where(x=>x.At.HasValue).Select(x=>x.At.Value).ToArray();DateTime? last=times.Length==0?(DateTime?)null:times.Max();
   // A transaction that touched the market may be a trade, a deposit or anything else. A failed one may be a sale that did not go through.
   f.Rows.Add(Fact("transacoes_n",e.Count,null,r,slot,last));f.Rows.Add(Fact("transacoes_falhas_pct",100.0*e.Count(x=>x.Failed)/e.Count,null,r,slot,last));if(times.Length>1)f.Rows.Add(Fact("transacoes_janela_s",(times.Max()-times.Min()).TotalSeconds,null,r,slot,last));return f;
  }
  public override NetCost Cost(double? coin){
   var c=new NetCost{CoinUsd=coin,Limits="Supõe "+SwapUnits.ToString("0",CultureInfo.InvariantCulture)+" unidades por troca. A prioridade lida é a menor aceita nos últimos blocos: em disputa, custa mais. Não inclui a taxa do pool, o impacto nem bots."};
   var r=Access.Ask(new[]{new ChainAsk{Method="getRecentPrioritizationFees",Args=new object[]{new string[0]}},new ChainAsk{Method="getMinimumBalanceForRentExemption",Args=new object[]{165}}});NetResult.Copy(r,c);if(!r.Ok)return c;
   double? micro=r.Errors[0]!=null?null:PublicApi.SolanaPriority(r.Values[0]);double rent;bool hasRent=r.Errors[1]==null&&double.TryParse(Convert.ToString(r.Values[1],CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out rent)&&rent>0;rent=hasRent?Convert.ToDouble(r.Values[1],CultureInfo.InvariantCulture):0;
   if(!micro.HasValue){c.Fault=NetFault.Malformed;c.Why="prioridade não informada";return c;}double lamports=BaseLamports+micro.Value*SwapUnits/1e6;c.Text="taxa de "+lamports.ToString("0",CultureInfo.InvariantCulture)+" lamports";
   c.Native=lamports/1e9;if(coin>0){c.SideUsd=lamports/1e9*coin;if(hasRent)c.DepositUsd=rent/1e9*coin;}else c.Why="sem preço do SOL";return c;
  }
 }

 public sealed class SolMint {public int Decimals;public double? Supply;public string MintAuthority,FreezeAuthority,Program="";public bool MintKnown,FreezeKnown;public string[] Extensions=new string[0];public double? TransferFeePct;public long Slot;}
 public sealed class SolSignature {public string Id;public long Slot;public bool Failed;public DateTime? At;}
 public static partial class PublicApi {
  static T Fill<T>(NetJson j,T to) where T:NetResult {return NetResult.Copy(j,to);}
  internal static NetFound NetTokens(ChainInfo c,NetJson j){
   var f=Fill(j,new NetFound());if(!j.Ok)return f;if(!(j.Json is System.Collections.IList)){f.Fault=NetFault.Malformed;f.Why="lista inesperada";return f;}var ids=new List<string>();
   foreach(var x in A(j.Json)){if(S(x,"chainId")!=c.Id){f.Other++;continue;}string a=Chains.Address(c.Id,S(x,"tokenAddress"));if(a==null)f.Bad++;else if(!ids.Contains(a))ids.Add(a);}f.Tokens=ids.ToArray();return f;
  }
  // Rows of the asked network only, with the asset as the base of the pair. The other side of a pair would have the inverse of the price.
  internal static NetQuotes NetPairs(ChainInfo c,NetJson j){
   var f=Fill(j,new NetQuotes());if(!j.Ok)return f;object list=j.Json is System.Collections.IList?j.Json:V(j.Json,"pairs");if(!(list is System.Collections.IList)){if(D(j.Json).ContainsKey("pairs"))return f;f.Fault=NetFault.Malformed;f.Why="lista inesperada";return f;}var rows=new List<NetQuote>();
   foreach(var p in A(list)){
    var b=V(p,"baseToken");var liq=V(p,"liquidity");string address=Chains.Address(c.Id,S(b,"address")),pair=Chains.Market(c.Id,S(p,"pairAddress"));if(S(p,"chainId")!=c.Id||address==null||pair==null||S(p,"dexId")==""){f.Bad++;continue;}
    var made=N(p,"pairCreatedAt");Func<double?,double?> size=n=>n>=0?n:null;var m5=V(V(p,"txns"),"m5");
    rows.Add(new NetQuote{Key=new AssetKey(address,pair,S(p,"dexId"),c.Id),Symbol=S(b,"symbol"),Name=S(b,"name"),QuoteToken=S(V(p,"quoteToken"),"address"),Labels=A(V(p,"labels")).Select(x=>Convert.ToString(x,Inv).ToLowerInvariant()).ToArray(),Origin="DEX Screener",Price=N(p,"priceUsd"),PriceNative=N(p,"priceNative"),Liquidity=size(N(liq,"usd")),LiqBase=size(N(liq,"base")),LiqQuote=size(N(liq,"quote")),
     Volume5=size(N(V(p,"volume"),"m5")),Change5=N(V(p,"priceChange"),"m5"),Cap=size(N(p,"marketCap")),Buys5=I(m5,"buys"),Sells5=I(m5,"sells"),PairCreated=made>0&&made<253402300799000d?(DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(made.Value):null,Received=j.Received,CacheAge=j.CacheAge});
   }f.Rows=rows.ToArray();return f;
  }
  static long Slot(object answer){double? s=N(V(answer,"context"),"slot");return s>0&&s<9e15?(long)s.Value:0;}
  internal static SolMint SolanaMint(object answer){
   var account=A(V(answer,"value")).FirstOrDefault();var data=V(V(account,"data"),"parsed");var info=V(data,"info");int? dec=I(info,"decimals");long slot=Slot(answer);if(S(data,"type")!="mint"||!(dec>=0&&dec<=255)||slot==0)return null;
   var m=new SolMint{Decimals=dec.Value,Supply=N(info,"supply"),Program=S(account,"owner"),Slot=slot,MintKnown=D(info).ContainsKey("mintAuthority"),FreezeKnown=D(info).ContainsKey("freezeAuthority"),MintAuthority=V(info,"mintAuthority") as string,FreezeAuthority=V(info,"freezeAuthority") as string};
   var more=A(V(info,"extensions"));m.Extensions=more.Select(x=>S(x,"extension")).Where(x=>x!="").Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToArray();var fee=more.FirstOrDefault(x=>S(x,"extension")=="transferFeeConfig");double? bp=N(V(V(fee,"state"),"newerTransferFee"),"transferFeeBasisPoints");if(bp>=0&&bp<=10000)m.TransferFeePct=bp/100;return m;
  }
  // The balance that this owner holds of this token. Null = no account, or an answer about something else: it is not a balance of zero.
  internal static double? SolanaHeld(object answer,string mint,string owner,out long slot){
   slot=Slot(answer);if(slot==0)return null;double sum=0;int n=0;foreach(var x in A(V(answer,"value"))){var info=V(V(V(V(x,"account"),"data"),"parsed"),"info");if(S(info,"mint")!=mint||S(info,"owner")!=owner)return null;var t=V(info,"tokenAmount");double? raw=N(t,"amount");int? d=I(t,"decimals");if(!(raw>=0)||!(d>=0&&d<=255))return null;sum+=raw.Value/Math.Pow(10,d.Value);n++;}return n==0?(double?)null:sum;
  }
  internal static List<SolSignature> SolanaSignatures(object answer){
   if(!(answer is System.Collections.IList))return null;var rows=new List<SolSignature>();foreach(var x in A(answer)){double? slot=N(x,"slot"),at=N(x,"blockTime");if(!(slot>0)||S(x,"signature")=="")return null;rows.Add(new SolSignature{Id=S(x,"signature"),Slot=(long)slot.Value,Failed=V(x,"err")!=null,At=at>0&&at<4e9?(DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(at.Value):null});}return rows;
  }
  // Median of the last blocks, in millionths of lamport for each compute unit.
  internal static double? SolanaPriority(object answer){var a=A(answer).Select(x=>N(x,"prioritizationFee")).ToArray();return a.Length==0||a.Any(x=>!(x>=0))?null:SourceHealth.Percentile(a.Select(x=>(float)x.Value),.5);}
 }
}
