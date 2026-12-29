using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Who really sold in this pool. No sale is a hypothesis under study, not a sentence: a legitimate token may spend its first minutes without one.
 public sealed class Seller {public int Sales,Buys;public double Usd,Tokens;public long LastBuy;}
 public sealed class SalesLedger {
  public const int MostWallets=1500,RoundTripBlocks=20;public const string Rules="vendas-3";
  public string Asset;public long From,To;public int Buys,Sells,NoWallet,BuyNoWallet,RoundTrips,Moves;public double BuyUsd,SellUsd;public bool UsdGap,Cut;public long LastSell,FirstTrade;public Dictionary<string,Seller> Wallets=new Dictionary<string,Seller>();public DateTime Touched;
  // The transfers of the token into the pool that were not a sale, over the blocks MovesFrom to MovesTo. Naive counters call them sales.
  public long MovesFrom,MovesTo;
  // Since = where the study of this pool began. A long pause moves From, and what is in the middle was never read. Earlier = sales counted before that pause.
  public long Since;public int Illegible,Earlier;public bool Birth;
  [ScriptIgnore] public bool Started{get{return To>0;}}
  internal void Restart(SalesLedger x){Earlier+=Sells;Since=First;Illegible=0;From=x.From;To=x.To;Buys=Sells=NoWallet=BuyNoWallet=RoundTrips=Moves=0;BuyUsd=SellUsd=0;UsdGap=Cut=false;LastSell=FirstTrade=MovesFrom=MovesTo=0;Wallets=x.Wallets;}
  [ScriptIgnore] public long First{get{return Since>0?Math.Min(Since,From):From;}}
  public void Take(SwapBatch b){
   Illegible+=b.Illegible;
   foreach(var x in b.Rows){
    if(x.Block<=To)continue;if(FirstTrade==0)FirstTrade=x.Block;if(x.Buy){Buys++;BuyUsd+=x.Usd??0;}else{Sells++;SellUsd+=x.Usd??0;LastSell=Math.Max(LastSell,x.Block);}if(!x.Usd.HasValue)UsdGap=true;
    if(x.Wallet==null){if(x.Buy)BuyNoWallet++;else NoWallet++;continue;}Seller w;if(!Wallets.TryGetValue(x.Wallet,out w)){if(Wallets.Count>=MostWallets){Cut=true;var idle=Wallets.FirstOrDefault(k=>k.Value.Sales==0);if(idle.Key==null){if(!x.Buy)NoWallet++;continue;}Wallets.Remove(idle.Key);}Wallets[x.Wallet]=w=new Seller();}
    if(x.Buy){w.Buys++;w.LastBuy=x.Block;}else{w.Sales++;w.Usd+=x.Usd??0;w.Tokens+=x.Tokens;if(w.LastBuy>0&&x.Block-w.LastBuy<=RoundTripBlocks)RoundTrips++;}
   }
   if(b.To>To)To=b.To;
  }
  [ScriptIgnore] public int Sellers{get{return Wallets.Values.Count(w=>w.Sales>0);}}
  [ScriptIgnore] public double Known{get{return Sells==0?1:1-NoWallet/(double)Sells;}}
  // By tokens, which every sale has. Dollars may be missing.
  public double? Top(int n){var s=Wallets.Values.Where(w=>w.Sales>0).Select(w=>w.Tokens).OrderByDescending(v=>v).ToArray();double all=s.Sum();return all>0?(double?)(100*s.Take(n).Sum()/all):null;}
 }

 public static class SalesReader {
  public const int EnoughSales=5,MostSenders=20,NearHead=40;public const string Sold="houve venda",NoneWhole="nenhuma venda no período completo",NonePart="nenhuma venda na parte lida";public const double Concentrated=80,Artificial=50;
  public static readonly string[] Keys={"compras_reais_n","vendas_reais_n","vendedores_distintos_n","vendas_reais_usd","vendas_por_hora","ultima_venda_min","maior_vendedor_pct","vendas_concentradas","vendas_ida_volta_pct","transferencias_sem_troca_n","vendas_situacao","vendas_cobertura_pct"};
  // NearHead = how late the reading may be and still be good enough to wait for the next round, with no new question. It says nothing about what was read: see Readings.
  // Continues from the last block read. Returns null when it went well, or the reason.
  public static ChainResult Update(AssetKey a,SalesLedger l,double? ageMinutes,StudyPriority priority){
   var head=SpareChain.Now.Read(new ChainRequest{Study=Studies.Sales,Priority=priority,Asks=new[]{ChainAsk.Call(a.Address,"0x18160ddd")}});if(!head.Ok||!head.Block.HasValue)return new ChainResult{Issue=head.Ok?AskIssue.Transient:head.Issue,Why=head.Why};BlockPace.See(head);
   long to=head.Block.Value;l.Asset=a.ToString();if(!l.Started){l.Since=l.From=LpReader.FirstBlock(to,ageMinutes);l.Birth=ageMinutes>=0&&to-l.From<LpReader.MostBlocks;l.To=l.From-1;}if(l.To>=to)return head;
   // The nodes only answer the last blocks. After a long pause the count begins again, because sales in the middle would be missing.
   if(to-l.To>LpReader.MostBlocks+500){var again=new SalesLedger{Asset=l.Asset,From=to-LpReader.MostBlocks,To=to-LpReader.MostBlocks-1,Touched=l.Touched};l.Restart(again);}
   long from=l.To+1;var b=SwapReader.Read(a,from,to,priority,MostSenders,true);bool read=b.To>=from;if(read)l.Take(b);if(!read)return new ChainResult{Issue=b.Issue==AskIssue.None?AskIssue.Transient:b.Issue,Why=b.Why,Block=to,Stamp=head.Stamp};
   // Same blocks, now by the Transfer of the token into the pool. Only a complete reading is counted.
   var t=SpareChain.Now.Logs(new LogRequest{Study=Studies.Sales,Address=a.Address,Priority=priority,From=from,To=b.To,Topics=new object[]{SwapCodec.Transfer,null,ChainWord.Topic(a.Pair)}});
   if(t.Ok&&t.Complete&&(l.MovesTo==0||l.MovesTo==from-1)){var swaps=new HashSet<string>(b.Rows.Select(x=>x.Tx),StringComparer.OrdinalIgnoreCase);l.Moves+=t.Rows.Where(e=>!swaps.Contains(e.Tx)).Select(e=>e.Tx).Distinct().Count();if(l.MovesTo==0)l.MovesFrom=from;l.MovesTo=b.To;}
   // A part that is missing is asked again soon. Up to NearHead blocks, which are the usual delay of the node of the events, it waits for the next reading.
   return to-l.To<=NearHead?head:new ChainResult{Issue=b.Issue==AskIssue.None?AskIssue.Transient:b.Issue,Why=b.Why,Block=to,Stamp=head.Stamp};
  }
  public static List<StudyReading> Readings(SalesLedger l,ChainResult head){
   var list=new List<StudyReading>();const string source="BNB Chain, eventos do pool";
   if(!l.Started||l.To<l.From||head==null||!head.Block.HasValue){var state=head!=null&&head.Issue==AskIssue.Off?ReadingState.NotAsked:head!=null&&head.Issue==AskIssue.Unsupported?ReadingState.Unknown:ReadingState.Failed;foreach(var k in Keys)list.Add(StudyReading.Missing(k,head==null?"sem leitura":head.Why??"falha na consulta",state,source));foreach(var r in list)r.Rules=SalesLedger.Rules;return list;}
   long now=Math.Max(head.Block.Value,l.To);int trades=l.Buys+l.Sells;bool all=l.To>=now&&l.From==l.First&&l.Illegible==0;double cover=all?1:Math.Min(.999,(l.To-l.From+1)/(double)Math.Max(1,now-l.First+1)*(trades+1)/(trades+1+l.Illegible));
   // Every block up to the head has to be read before a zero is a zero: the sale may be in the last one. One block that is missing makes this a partial reading.
   // Three different answers: no sale with everything read, no sale in the part that was read, and nothing read. Only the first one is a zero.
   var gaps=new List<string>();if(l.To<now)gaps.Add("só até o bloco "+l.To+"; "+(now-l.To==1?"falta 1 bloco":"faltam "+(now-l.To)+" blocos"));if(l.From>l.First)gaps.Add((l.From-l.First)+" blocos antes do "+l.From+" ficaram sem leitura numa pausa"+(l.Earlier>0?", e já havia "+l.Earlier+" vendas":""));if(l.Illegible>0)gaps.Add(l.Illegible+" trocas não puderam ser lidas");
   string part=gaps.Count==0?null:"parcial: "+string.Join("; ",gaps),range=part!=null?"no mínimo; "+part:l.Birth?null:"desde o bloco "+l.From+"; a criação do pool pode ter ficado fora",blank="nenhuma venda na parte lida ("+(100*cover).ToString("0.#",CultureInfo.InvariantCulture)+"%); "+part;bool none=l.Sells==0&&!all;
   Action<string,double?,string,bool,string,string,double> put=(key,value,text,proven,limits,why,known)=>list.Add(value.HasValue||text!=null?new StudyReading{Key=key,State=proven&&all?ReadingState.Proven:ReadingState.Estimated,Value=value,Text=text,Source=source,Block=l.To,BlockAt=l.To==head.Block&&BlockPace.Timely(head.Stamp)?head.Stamp.BlockAt:null,Coverage=Math.Max(0,Math.Min(1,cover*known)),Trust=!all||known<.8?Trust.Low:proven?Trust.High:Trust.Medium,Limits=limits==null?part??(proven?null:"estimativa"):part==null||limits.Contains(part)?limits:limits+"; "+part,Rules=SalesLedger.Rules}:new StudyReading{Key=key,State=ReadingState.Unknown,Why=why,Source=source,Rules=SalesLedger.Rules});
   put("compras_reais_n",l.Buys==0&&!all?null:(double?)l.Buys,null,true,range,"nenhuma compra na parte lida; "+part,1);put("vendas_reais_n",none?null:(double?)l.Sells,null,true,range,blank,1);
   put("vendas_situacao",null,l.Sells+l.Earlier>0?Sold:all?NoneWhole:NonePart,true,range,null,1);put("vendas_cobertura_pct",100*cover,null,false,part??"blocos lidos do período estudado",null,1);
   string wallets=l.NoWallet>0?l.NoWallet+" vendas sem a carteira que enviou":l.Cut?"carteiras acima do limite do estudo":null;
   bool nobody=l.Sells>0&&l.Sellers==0;put("vendedores_distintos_n",nobody||none?null:(double?)l.Sellers,null,true,wallets,none?blank:"carteiras das vendas ainda não lidas",l.Known);
   put("vendas_reais_usd",none||l.UsdGap&&l.SellUsd==0&&l.Sells>0?null:(double?)l.SellUsd,null,false,l.UsdGap?"parte das vendas sem referência de valor":"BNB pelo preço no momento da leitura",none?blank:"sem referência de valor em dólar",1);
   double hours=BlockPace.MinutesBetween(l.From,l.To)/60;put("vendas_por_hora",hours>0&&!none?(double?)(l.Sells/hours):null,null,false,"hora contada em blocos",none?blank:"período curto demais",1);
   put("ultima_venda_min",l.Sells>0?(double?)BlockPace.MinutesBetween(l.LastSell,now):null,null,false,"hora contada em blocos",none?blank:"nenhuma venda no período lido",1);
   double? one=l.Top(1),two=l.Top(2);bool judged=l.Sells>=EnoughSales&&l.Known>=.8&&two.HasValue;string few=l.Sells<EnoughSales?"menos de "+EnoughSales+" vendas":"poucas carteiras lidas";
   put("maior_vendedor_pct",one,null,true,wallets,l.Sells==0?"nenhuma venda no período lido":few,l.Known);put("vendas_concentradas",null,judged?two>=Concentrated?"sim":"não":null,false,"sim = duas carteiras com "+Concentrated+"% ou mais do vendido; carteiras diferentes podem ser da mesma pessoa",few,l.Known);
   bool buyers=l.Buys>0&&l.BuyNoWallet<=l.Buys*.2;put("vendas_ida_volta_pct",judged&&buyers?(double?)(100.0*l.RoundTrips/l.Sells):null,null,false,"venda da mesma carteira até "+SalesLedger.RoundTripBlocks+" blocos depois de comprar; robôs legítimos também fazem isso",judged?"carteiras das compras não lidas":few,l.Known);
   bool moves=l.MovesTo>0;put("transferencias_sem_troca_n",moves?(double?)l.Moves:null,null,true,"transações que levaram o token ao pool sem troca: adição de liquidez, envio direto ou taxa"+(l.MovesFrom>l.From||l.MovesTo<l.To?"; só parte do período":""),"transferências ainda não lidas",1);return list;
  }
 }
}
