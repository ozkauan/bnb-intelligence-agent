using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Round P2, front B. New markets of Solana, read in the chain. A token of Pump.fun is sold by a curve until it has the funds for a market, and then one public account of Pump.fun
 // creates the market in PumpSwap. The list of what that account signed has every one of them, announced or not. Free, without a key, two kinds of question to the same nodes of the scanner.
 // Checked with the network on 01/01/2027: 25 signatures in 16 minutes, and each creation has the instruction below inside. Without it the signature is a repeated order, and is no market.
 public sealed class PumpMigrations {
  public const string Authority="39azUYFWPz3VHgKCf3VChUwbpURdCHRxjWVowf5jUJjg",From="migração Pump.fun";
  // Created = the first 8 bytes of the instruction create_pool of PumpSwap.
  internal static readonly byte[] Created={0xe9,0x92,0xd1,0x8e,0xcf,0x68,0x40,0xbc};
  public const int Every=30,Limit=50,PerTurn=4,WindowMinutes=15,Tries=4,Keep=1000;
  sealed class Item {public string Id;public DateTime? At;public int Tries;}
  readonly NetAccess access;readonly Func<DateTime> utc;readonly List<Item> pending=new List<Item>();readonly Queue<string> order=new Queue<string>();readonly HashSet<string> seen=new HashSet<string>(StringComparer.Ordinal);string last;bool begun;
  public PumpMigrations(NetAccess access,Func<DateTime> utc){this.access=access;this.utc=utc;}
  public int Pending{get{return pending.Count;}}
  static T Fail<T>(T r,NetFault f,string why) where T:NetResult {r.Fault=f;r.Why=why;return r;}
  static NetStand Shape(NetValues v,Func<object,bool> good){return v.Errors.Length>0&&v.Errors[0]!=null||v.Values.Length>0&&good(v.Values[0])?null:new NetStand{Flaw="resposta em formato inesperado"};}
  // One turn: what was signed since the last one, and then the oldest ones that were not read. What a failure leaves is read in the next turn. Missed = signatures that nobody will read.
  // Called by one thread only, the one that looks for markets.
  public NetNewPools Step(){
   var how=new Dictionary<string,object>{{"limit",Limit},{"commitment","confirmed"}};if(last!=null)how["until"]=last;var a=access.Ask(new[]{new ChainAsk{Method="getSignaturesForAddress",Args=new object[]{Authority,how}}},false,null,v=>Shape(v,x=>PublicApi.SolanaSignatures(x)!=null));var r=NetResult.Copy(a,new NetNewPools());if(!a.Ok)return r;if(a.Errors[0]!=null)return Fail(r,NetFault.Refused,RpcCauses.Name(a.Errors[0].Cause));
   var all=PublicApi.SolanaSignatures(a.Values[0]);if(all==null)return Fail(r,NetFault.Malformed,"lista de assinaturas inesperada");var now=utc()+WorldClock.Shift;
   // A full list that does not reach what was known leaves a hole behind it, of unknown size.
   if(begun&&all.Count>=Limit&&!all.Any(x=>seen.Contains(x.Id)))r.Hole=true;
   foreach(var x in all.AsEnumerable().Reverse()){if(!seen.Add(x.Id))continue;order.Enqueue(x.Id);if(order.Count>Keep)seen.Remove(order.Dequeue());if(x.Failed)continue;if(x.At.HasValue&&(now-x.At.Value).TotalMinutes>WindowMinutes){if(begun)r.Missed++;continue;}pending.Add(new Item{Id=x.Id,At=x.At});}
   if(all.Count>0)last=all[0].Id;begun=true;var rows=new List<NetFind>();
   foreach(var p in pending.Take(PerTurn).ToArray()){
    var t=access.Ask(new[]{new ChainAsk{Method="getTransaction",Args=new object[]{p.Id,new Dictionary<string,object>{{"encoding","jsonParsed"},{"commitment","confirmed"},{"maxSupportedTransactionVersion",1}}}}},false,a.Source,v=>Shape(v,x=>x==null||x is Dictionary<string,object>));
    if(!t.Ok||t.Errors[0]!=null){NetResult.Copy(t,r);if(t.Ok){r.Fault=NetFault.Refused;r.Why=RpcCauses.Name(t.Errors[0].Cause);}if(t.Sent&&++p.Tries>=Tries){pending.Remove(p);r.Missed++;}break;}
    // No answer yet = this node does not have it. It is not a transaction without a market.
    if(t.Values[0]==null){if(++p.Tries>=Tries){pending.Remove(p);r.Missed++;}else{pending.Remove(p);pending.Add(p);}continue;}
    var m=PublicApi.SolanaMigration(t.Values[0]);pending.Remove(p);if(m==null){r.Repeated++;continue;}r.Pools++;if(!NetMoney.Known(access.Chain,m[2])||NetMoney.Known(access.Chain,m[1])){r.Other++;continue;}
    rows.Add(new NetFind{Token=m[1],Pair=m[0],From=From,At=t.Received,Born=p.At.HasValue?(DateTime?)(p.At.Value-WorldClock.Shift):null});
   }r.Rows=rows.ToArray();return r;
  }
 }

 // ---- What the program does in each DEX. Discovery = how a new market is found. Price = who declares it. Proof = the second source, without which nothing is bought.
 public sealed class DexSupport {public string Chain,Dex,Discovery,Price,Proof,State,Why;}
 public static class DexCoverage {
  const string Lists="projetos divulgados no DEX Screener",Declared="DEX Screener",Full="completo",Partial="parcial",None="sem suporte";
  static DexSupport Row(string chain,string dex,string discovery,string price,string proof,string state,string why){return new DexSupport{Chain=chain,Dex=dex,Discovery=discovery,Price=price,Proof=proof,State=state,Why=why};}
  public static readonly DexSupport[] All={
   Row(Chains.Bsc,"PancakeSwap e Four.meme","scanner do agente, sem mudança","DEX Screener","as do motor",Full,"É o motor V7.4. Nada mudou nele."),
   Row(Chains.Solana,"PumpSwap","migrações lidas na rede e "+Lists,Declared,"reservas do pool na rede",Full,"Mercados criados pela Pump.fun aparecem mesmo sem divulgação. Um pool criado por outra pessoa só aparece se for divulgado."),
   Row(Chains.Solana,"Pump.fun (curva)",Lists,Declared,"nenhuma",Partial,"O token espera a migração para a PumpSwap. Não há compra na curva."),
   Row(Chains.Solana,"Raydium",Lists,Declared,"nenhuma",Partial,"O preço é acompanhado. Sem leitura das reservas não há compra. A API pública documentada não traz lista por data de criação."),
   Row(Chains.Solana,"Meteora",Lists,Declared,"nenhuma",Partial,"O preço é acompanhado. Sem leitura das reservas não há compra. A API oficial e gratuita lista pools novos e fica para a P2.1."),
   Row(Chains.Solana,"Orca",Lists,Declared,"nenhuma",Partial,"O preço é acompanhado. Sem leitura das reservas não há compra."),
   Row(Chains.Solana,"Jupiter","não é usado","não é usado","nenhuma",None,"É um agregador, e não um mercado. O acesso sem conta é de 30 consultas por minuto. A cotação de rota fica para a P2.1."),
   Row(Chains.Ethereum,"Uniswap V2","contrato que cria os mercados e "+Lists,Declared,"reservas do pool na rede",Full,"Todo mercado novo contra ETH, USDC ou USDT aparece."),
   Row(Chains.Ethereum,"Uniswap V3","contrato que cria os mercados e "+Lists,Declared,"reservas do pool na rede",Full,"Todo mercado novo contra ETH, USDC ou USDT aparece."),
   Row(Chains.Ethereum,"Uniswap V4","contrato que cria os mercados e "+Lists,Declared,"estado do pool na rede",Partial,"Um mercado com contrato próprio de regras (hook) não tem custo conhecido. Um pool vazio não é provado pela rede."),
   Row(Chains.Ethereum,"Outras com formato V2 ou V3",Lists,Declared,"reservas do pool na rede",Partial,"SushiSwap e PancakeSwap, por exemplo. Mercado novo só aparece se for divulgado."),
   Row(Chains.Ethereum,"Curve, Balancer e outros formatos",Lists,Declared,"nenhuma",Partial,"O preço é acompanhado. Sem leitura das reservas não há compra.")};
 }
 public static partial class PublicApi {
  // Market, asset and token that pays, of a transaction that created a market of PumpSwap. Null = it created none.
  internal static string[] SolanaMigration(object tx){
   var meta=V(tx,"meta");if(meta==null||V(meta,"err")!=null)return null;foreach(var i in A(V(meta,"innerInstructions")).SelectMany(g=>A(V(g,"instructions"))).Concat(A(V(V(V(tx,"transaction"),"message"),"instructions")))){
    if(S(i,"programId")!=NetChainReader.PumpSwap)continue;var b=Chains.Base58(S(i,"data"),1000);if(b==null||b.Length<8||!b.Take(8).SequenceEqual(PumpMigrations.Created))continue;var who=A(V(i,"accounts")).Select(x=>Chains.Address(Chains.Solana,x as string)).ToArray();if(who.Length<5||who[0]==null||who[3]==null||who[4]==null)continue;return new[]{who[0],who[3],who[4]};}
   return null;
  }
 }
}
