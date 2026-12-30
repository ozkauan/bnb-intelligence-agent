using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // The identity network + asset + market. Every address here is public or invented; nothing is asked to any network.
 public partial class MainForm {
  const string SolToken="7xKXtg2CW87d97TXJSDpbD5jBkheTqA83TZRuJosgAsU",SolPair="58oQChx4yWmvKdwLLZzBi4ChoCc2fqCUWBkwMihLYQo2";
  static void MultiIdentity(){
   // BNB Chain: the text is the one that every file already has, letter by letter.
   var a=new AssetKey(CA.ToUpperInvariant().Replace("0X","0x"),PoolA.ToUpperInvariant().Replace("0X","0x"),"PancakeSwap");
   Check(a.ToString()=="bsc|"+ObservationResearch.Key(CA,PoolA,"pancakeswap"),"a chave da BNB Chain nao mudou");
   foreach(var pair in new[]{"",null,CA+":4meme","0x"+new string('D',64),"qualquer texto antigo"})Check(new AssetKey(CA,pair,"X").ToString()=="bsc|"+ObservationResearch.Key(CA,pair,"X"),"par antigo da BNB Chain continua aceito como estava: "+pair);
   // The same 20 bytes may be deployed in more than one network: they are different assets.
   var e=new AssetKey(CA,PoolA,"uniswap",Chains.Ethereum);var b=new AssetKey(CA,PoolA,"uniswap");
   Check(!e.Equals(b)&&e.AssetId!=b.AssetId&&e.ToString()=="ethereum|"+CA.ToLowerInvariant()+"|"+PoolA.ToLowerInvariant()+"|uniswap","o mesmo endereco em duas redes sao dois ativos");
   Check(e.AssetId==new AssetKey(CA,"0x"+new string('b',64),"uniswap",Chains.Ethereum).AssetId,"o ativo e o mesmo em dois mercados da rede, inclusive no Uniswap V4");
   // Solana: upper and lower case are different addresses. Before P1 both became one.
   string other="7xKXtg2CW87d97TXJSDpbD5jBkheTqA83TZRuJosgAsu";var s=new AssetKey(SolToken,SolPair,"PumpSwap",Chains.Solana);
   Check(s.Address==SolToken&&s.Pair==SolPair&&s.Dex=="pumpswap","o endereco da Solana fica como e");Check(Chains.Address(Chains.Solana,other)==other&&!new AssetKey(other,SolPair,"pumpswap",Chains.Solana).Equals(s),"uma letra maiuscula muda o ativo na Solana");
   foreach(var c in Chains.All.Where(x=>x.Observed))Check(Chains.Address(c.Id,c.Wrapped)==c.Wrapped,"moeda da rede "+c.Id);
   Check(Chains.Base58(Chains.Find(Chains.Solana).Proof).Length==32&&Chains.Base58("11111111111111111111111111111111").All(x=>x==0)&&Chains.Base58("0OIl")==null&&Chains.Base58("")==null,"base58");
   // What is not an address of that network is refused, never repaired.
   foreach(var bad in new[]{new[]{CA,PoolA,Chains.Solana},new[]{SolToken,SolPair,Chains.Ethereum},new[]{SolToken.Substring(5),SolPair,Chains.Solana},new[]{SolToken,PoolA,Chains.Solana},new[]{CA,"0x123",Chains.Ethereum},new[]{CA,PoolA,"rede-nova"},new[]{null,PoolA,Chains.Ethereum},new[]{SolToken,SolPair,Chains.Bsc}})Check(Throws(()=>new AssetKey(bad[0],bad[1],"x",bad[2])),"recusado em "+bad[2]);
   // The board of readings never mixes them.
   ReadingBoard.Reset();try{foreach(var k in new[]{a,b,e,s})ReadingBoard.Put(k,new StudyReading{Key="preco_teste_usd",State=ReadingState.Declared,Value=k.ToString().Length,Source="teste"});Check(ReadingBoard.Count==4&&ReadingBoard.Get(e,"preco_teste_usd").Value==e.ToString().Length,"quadro separado por rede");}finally{ReadingBoard.Reset();}
  }
 }
}
