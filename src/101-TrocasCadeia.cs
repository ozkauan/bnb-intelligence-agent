using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 // Real trades of one pool, read from its own Swap events. A Transfer to the pool is not a sale: adding liquidity, a gift and a tax also move tokens there.

 // What never changes in a pool. Issue = this pool cannot be read, and asking again does not help. Fault = the network did not answer, and it can be tried again.
 public sealed class PoolShape {
  public const string V2="V2",V3="V3 concentrada";
  public string Address,Pair,Quote,Format,Factory,Note,Issue,Why;public AskIssue Fault;public bool First,Bnb;public double TokenUnit,QuoteUnit;
  public bool Ok{get{return Issue==null&&Fault==AskIssue.None&&Format!=null;}}
  public bool Concentrated{get{return Format==V3;}}
  public string Reason{get{return Issue??Why??"pool sem leitura";}}
 }

 public static partial class PublicApi {
  // Shared with the exit study: the same factories and the same tokens of known value, so that two studies never disagree about them.
  internal static string OfficialFactory(string factory){string kind;return factory!=null&&Factories.TryGetValue(factory,out kind)?kind:null;}
  internal static bool DollarToken(string token){return token!=null&&Dollars.Contains(token.ToLowerInvariant());}
  internal static bool BnbToken(string token){return string.Equals(token,WbnbToken,StringComparison.OrdinalIgnoreCase);}
  internal const string BnbDollarPool=BnbPool;
 }

 // The words of an answer of the chain. Nothing here guesses: a malformed word is null.
 public static class ChainWord {
  static readonly Regex Hex=new Regex("^0x[0-9a-fA-F]*$");
  public static int Count(object v){string s=v as string;return s==null||s.Length<66||(s.Length-2)%64!=0||!Hex.IsMatch(s)?0:(s.Length-2)/64;}
  public static string Raw(object v,int at){return at>=0&&at<Count(v)?((string)v).Substring(2+64*at,64):null;}
  public static double? Number(object v,int at=0){string w=Raw(v,at);return w==null?null:MultiEvidence.UInt256("0x"+w);}
  // Two's complement: a big negative number cannot go through a double before its sign is known.
  public static double? Signed(object v,int at=0){
   string w=Raw(v,at);if(w==null)return null;if(Convert.ToInt32(w.Substring(0,1),16)<8)return MultiEvidence.UInt256("0x"+w);
   var x=new StringBuilder("0x",66);foreach(char c in w)x.Append((15-Convert.ToInt32(c.ToString(),16)).ToString("x"));return -(MultiEvidence.UInt256(x.ToString())+1);
  }
  public static string Address(object v,int at=0){string w=Raw(v,at);return w==null?null:MultiEvidence.WordAddress("0x"+w);}
  public static string Pad(string address){return address.Substring(2).ToLowerInvariant().PadLeft(64,'0');}
  public static string Pad(long n){return n.ToString("x").PadLeft(64,'0');}
  public static string Topic(string address){return "0x"+Pad(address);}
  public static string Field(object row,string key){var d=row as Dictionary<string,object>;object x;return d!=null&&d.TryGetValue(key,out x)?x as string:null;}
 }

 public static class PoolReader {
  static readonly object gate=new object();static readonly Dictionary<string,PoolShape> known=new Dictionary<string,PoolShape>(StringComparer.OrdinalIgnoreCase);public const int Memory=2000;
  public static bool Knows(AssetKey a){lock(gate)return known.ContainsKey(a.ToString());}
  internal static void Reset(){lock(gate)known.Clear();}
  static PoolShape Keep(string key,PoolShape p){lock(gate){if(known.Count>=Memory)known.Clear();known[key]=p;}return p;}
  // The type comes from what the contract answers, not from the name of the exchange. The factory only confirms that the pool is the official one of the two tokens.
  public static PoolShape Of(AssetKey a,string study,StudyPriority priority){
   string key=a.ToString();PoolShape p;lock(gate)if(known.TryGetValue(key,out p))return p;p=new PoolShape{Address=a.Address,Pair=a.Pair};
   if(Regex.IsMatch(a.Pair,"^0x[0-9a-f]{64}$")){p.Issue="pool sem contrato próprio (V4 ou Infinity): formato sem leitura";return Keep(key,p);}
   if(a.Pair.EndsWith(":4meme",StringComparison.Ordinal)){p.Issue="curva de lançamento: ainda não existe LP";return Keep(key,p);}
   if(!PublicApi.IsAddress(a.Pair)||a.Pair==a.Address){p.Issue="pool sem contrato identificado";return Keep(key,p);}
   var one=SpareChain.Now.Read(new ChainRequest{Study=study,Priority=priority,Asks=new[]{ChainAsk.Call(a.Pair,"0x0dfe1681"),ChainAsk.Call(a.Pair,"0xd21220a7"),ChainAsk.Call(a.Pair,"0x0902f1ac"),ChainAsk.Call(a.Pair,"0x3850c7bd"),ChainAsk.Call(a.Address,"0x313ce567"),ChainAsk.Call(a.Pair,"0xc45a0155"),ChainAsk.Call(a.Pair,"0xddca3f43")}});
   if(!one.Ok){p.Fault=one.Issue;p.Why=one.Why??"falha na consulta";return p;}
   var v=one.Values;string t0=ChainWord.Address(At(v,0)),t1=ChainWord.Address(At(v,1));if(v.All(x=>x==null)){p.Fault=AskIssue.Transient;p.Why="o nó não devolveu nenhum campo do pool";return p;}
   p.First=t0==a.Address;if(t0==null||t1==null||p.First==(t1==a.Address)){p.Issue="os tokens do pool não conferem com o contrato";return Keep(key,p);}
   p.Quote=p.First?t1:t0;p.Bnb=PublicApi.BnbToken(p.Quote);bool v2=ChainWord.Count(At(v,2))>=3,v3=ChainWord.Count(At(v,3))>=6;
   if(v2==v3){p.Issue="tipo de pool não suportado";return Keep(key,p);}string factory=ChainWord.Address(At(v,5)),kind=PublicApi.OfficialFactory(factory);double? fee=ChainWord.Number(At(v,6));
   var asks=new List<ChainAsk>{ChainAsk.Call(p.Quote,"0x313ce567")};if(kind!=null&&(!v3||fee<16777216))asks.Add(ChainAsk.Call(factory,(v3?"0x1698ee82":"0xe6a43905")+ChainWord.Pad(a.Address)+ChainWord.Pad(p.Quote)+(v3?ChainWord.Pad((long)fee.Value):"")));
   var two=SpareChain.Now.Read(new ChainRequest{Study=study,Priority=priority,Asks=asks.ToArray()});if(!two.Ok){p.Fault=two.Issue;p.Why=two.Why??"falha na consulta";return p;}
   double? dt=ChainWord.Number(At(v,4)),dq=ChainWord.Number(At(two.Values,0));if(!(dt<=36)||!(dq<=36)){p.Fault=AskIssue.Transient;p.Why="casas decimais desconhecidas";return p;}
   p.TokenUnit=Math.Pow(10,dt.Value);p.QuoteUnit=Math.Pow(10,dq.Value);string official=asks.Count>1?ChainWord.Address(At(two.Values,1)):null;
   if(official==a.Pair)p.Factory=kind;else if(official!=null){p.Issue="a fábrica não reconhece este pool";return Keep(key,p);}else p.Note=kind==null?"fábrica desconhecida":"fábrica sem resposta";
   p.Format=v3?PoolShape.V3:PoolShape.V2;return Keep(key,p);
  }
  internal static object At(object[] v,int i){return v!=null&&i<v.Length?v[i]:null;}
  // Dollars for one unit of the token that pays, from the reserves of the BNB and USDT pool. Null = no reference of value, and then no amount in dollars is written.
  public static double? Unit(PoolShape p,object bnbReserves){
   if(PublicApi.DollarToken(p.Quote))return 1;if(!p.Bnb)return null;double? dollars=ChainWord.Number(bnbReserves,0),bnb=ChainWord.Number(bnbReserves,1);return dollars>0&&bnb>0?(double?)(dollars.Value/bnb.Value):null;
  }
  public static ChainAsk UnitAsk{get{return ChainAsk.Call(PublicApi.BnbDollarPool,"0x0902f1ac");}}
 }

 public static class SwapCodec {
  // keccak of the signatures. PancakeSwap V3 has two more fields than Uniswap V3, so its event has another number.
  public const string SwapV2="0xd78ad95fa46c994b6551d0da85fc275fe613ce37657fb8d5e3d130840159d822",SwapV3="0xc42079f94a6350d7e6235f29174924f928cc2ac818eb64fed8004e115fbcca67",SwapPancakeV3="0x19b47279256b2a23a1665c810c8d55a1758940ee09377d4f8d26497a3577dc83",
   Transfer="0xddf252ad1be2c89b69c2b068fc378daa952ba7f163c4a11628f55a4df523b3ef",MintV2="0x4c209b5fc8ad50758f13e2e1088ba56a560dff690a1c6fef26394f4c03821c4f",BurnV2="0xdccd412f0b1252819cb1fd330b93224ca42612892bb3f4f789976e6d81936496",
   MintV3="0x7a53080ba414158be7ec69b987b5fb7d07dee101fe85488f0853ae16239d0bde",BurnV3="0x0c396cd989a39f4459b5fa1aed6a9a8dcdbc45908acfd67e028cd568da98982c",StartV3="0x98636036cb66a9c19a37435efc1e90142190214e8abeb821bdba3f2990dd4c95",Increase="0x3067048beee31b25b2f1681f88dac838c8bba36af25bfb2b7cf7473a5847e35f";
  public static bool Is(ChainLog e,string topic){return e!=null&&e.Topics!=null&&e.Topics.Length>0&&string.Equals(e.Topics[0],topic,StringComparison.OrdinalIgnoreCase);}
  // A V3 trade so small that one side is zero. It is well formed and has no direction.
  public static bool Nothing(PoolShape p,ChainLog e){return p.Concentrated&&ChainWord.Count(e.Data)>=5&&(ChainWord.Signed(e.Data,0)==0||ChainWord.Signed(e.Data,1)==0);}
  // One trade, or null when the event is not a trade of this pool that can be told apart: another contract, a malformed line, or both sides moving the same way.
  public static SwapFact Read(PoolShape p,ChainLog e,double? unit){
   if(p==null||!p.Ok||e==null||!string.Equals(e.Address,p.Pair,StringComparison.OrdinalIgnoreCase))return null;double token,paid;
   if(!p.Concentrated&&Is(e,SwapV2)&&ChainWord.Count(e.Data)==4){
    double in0=ChainWord.Number(e.Data,0).Value,in1=ChainWord.Number(e.Data,1).Value,out0=ChainWord.Number(e.Data,2).Value,out1=ChainWord.Number(e.Data,3).Value;token=p.First?in0-out0:in1-out1;paid=p.First?in1-out1:in0-out0;
   }else if(p.Concentrated&&(Is(e,SwapV3)&&ChainWord.Count(e.Data)==5||Is(e,SwapPancakeV3)&&ChainWord.Count(e.Data)==7)){double a=ChainWord.Signed(e.Data,0).Value,b=ChainWord.Signed(e.Data,1).Value;token=p.First?a:b;paid=p.First?b:a;}
   else return null;
   // Positive = went into the pool.
   if(!(token>0&&paid<0||token<0&&paid>0))return null;double units=Math.Abs(paid)/p.QuoteUnit;
   return new SwapFact{Buy=token<0,Tokens=Math.Abs(token)/p.TokenUnit,Paid=units,Usd=unit.HasValue?(double?)(units*unit.Value):null,Tx=e.Tx,Block=e.Block,Index=e.Index};
  }
 }

 // Installed in Swaps.Read. It asks only through SpareChain, so with the access off the answer is "off", never "no trades".
 public static class SwapReader {
  public const int Pieces=6,SendersEach=20,SendersMost=60,Memory=20000;
  static readonly object gate=new object();static readonly Dictionary<string,string> senders=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  internal static void Reset(){lock(gate)senders.Clear();}
  static string Study{get{return Studies.On(Studies.Sales)?Studies.Sales:Studies.On(Studies.Buyers)?Studies.Buyers:Studies.On(Studies.Creators)?Studies.Creators:Studies.Sales;}}
  public static SwapBatch Read(AssetKey a,long from,long to,StudyPriority priority){return Read(a,from,to,priority,SendersMost,false);}
  // Each sender is one more question, and the room of the studies is small. sales = only who sold.
  public static SwapBatch Read(AssetKey a,long from,long to,StudyPriority priority,int most,bool sales){
   var b=new SwapBatch{From=from,To=from-1};if(from>to){b.Issue=AskIssue.BadRequest;b.Why="intervalo inválido";return b;}
   string study=Study;var p=PoolReader.Of(a,study,priority);if(!p.Ok){b.Issue=p.Issue!=null?AskIssue.Unsupported:p.Fault;b.Why=p.Reason;return b;}
   var rows=new List<SwapFact>();var seen=new HashSet<string>();double? unit=PublicApi.DollarToken(p.Quote)?(double?)1:null;
   if(p.Bnb){var r=SpareChain.Now.Read(new ChainRequest{Study=study,Priority=priority,Asks=new[]{PoolReader.UnitAsk}});if(r.Ok)unit=PoolReader.Unit(p,PoolReader.At(r.Values,0));}
   for(int i=0;i<Pieces&&b.To<to;i++){
    var part=SpareChain.Now.Logs(new LogRequest{Study=study,Address=p.Pair,Priority=priority,From=b.To+1,To=to,Topics=new object[]{p.Concentrated?new[]{SwapCodec.SwapV3,SwapCodec.SwapPancakeV3}:new[]{SwapCodec.SwapV2}}});
    if(!part.Ok||part.To<=b.To){b.Issue=part.Ok?AskIssue.Transient:part.Issue;b.Why=part.Why??"leitura sem avanço";break;}
    foreach(var e in part.Rows)if(seen.Add(e.Tx+"|"+e.Index)){var x=SwapCodec.Read(p,e,unit);if(x!=null)rows.Add(x);else if(!SwapCodec.Nothing(p,e))b.Illegible++;}b.To=part.To;
   }
   b.Complete=b.To>=to;if(!b.Complete&&b.Why==null)b.Why="intervalo maior que uma leitura; continue do bloco "+(b.To+1);
   b.Rows=rows.OrderBy(x=>x.Block).ThenBy(x=>x.Index).ToArray();Senders(b.Rows,study,priority,most,sales);return b;
  }
  // Who sent each transaction. The address inside the event is normally a router, and a router is not a person. Not read stays null.
  static void Senders(SwapFact[] rows,string study,StudyPriority priority,int most,bool sales){
   lock(gate)foreach(var x in rows){string w;if(senders.TryGetValue(x.Tx??"",out w))x.Wallet=w;}
   // Sales first: they are few, and they are the ones that a study of exits needs.
   var left=rows.Where(x=>x.Wallet==null&&x.Tx!=null&&!(sales&&x.Buy)).OrderBy(x=>x.Buy).Select(x=>x.Tx).Distinct(StringComparer.OrdinalIgnoreCase).Take(most).ToArray();
   for(int i=0;i<left.Length;i+=SendersEach){
    var some=left.Skip(i).Take(SendersEach).ToArray();var r=SpareChain.Now.Read(new ChainRequest{Study=study,Priority=priority,Asks=some.Select(ChainAsk.Transaction).ToArray()});if(!r.Ok)break;
    lock(gate){if(senders.Count>=Memory)senders.Clear();for(int j=0;j<some.Length;j++){string w=ChainWord.Field(PoolReader.At(r.Values,j),"from");if(PublicApi.IsAddress(w))senders[some[j]]=w.ToLowerInvariant();}}
   }
   lock(gate)foreach(var x in rows){string w;if(x.Wallet==null&&senders.TryGetValue(x.Tx??"",out w))x.Wallet=w;}
  }
 }
}
