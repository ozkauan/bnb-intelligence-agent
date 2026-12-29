using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // What an address is for the study. Unclassified = its code was not read, so it may be a person or a contract.
 public enum Party {Unclassified,Wallet,Pool,Burn,Launchpad,Router,Exchange,Locker,Contract}

 // Addresses that belong to a service, each with who says so. An address that is not here is not proven to be a person.
 public static class ChainPlaces {
  public const string Zero="0x0000000000000000000000000000000000000000",Vault="0x238a358808379702088667322f80ac48bad5e6c4",OpenFour="0xebe7b6c1089d9f72ad07f34e36d898e44e5e27f3",FourManager="0x5c952063c7fc8610ffdb798152d69f0b9550762b";
  static readonly object gate=new object();static bool done;
  // Read in December 2026. Part of the Binance list, published in November 2022, was replaced after the incident of October 2026, and the new addresses were not in
  // a source that could be read. Other exchanges are not listed: ChainAnalysis.ServiceNonce covers what the lists do not.
  public static void Register(){
   lock(gate){if(done)return;done=true;}
   Action<AddressKind,string,string[]> add=(kind,source,rows)=>{foreach(var r in rows){var x=r.Split('|');AddressBook.Add(kind,x[0],x[1],source);}};
   add(AddressKind.Router,"docs.pancakeswap.finance",new[]{"0x10ed43c718714eb63d5aa57b78b54704e256024e|PancakeSwap Router V2"});
   add(AddressKind.Router,"github.com/pancakeswap/pancake-v3-contracts, deployments/bscMainnet.json",new[]{"0x1b81d678ffb9c0263b24a97847620c99d213eb14|PancakeSwap Router V3","0x46a15b0b27311cedf172ab29e4f4766fbe7f4364|PancakeSwap, posições V3","0xbc203d7f83677c7ed3f7acec959963e7f4ecc5c2|PancakeSwap, migração V3"});
   add(AddressKind.Router,"developer.pancake.xyz, Infinity addresses",new[]{"0xd9c500dff816a1da21a48a732d3498bf09dc9aeb|PancakeSwap Universal Router","0x55f4c8aba71a1e923edc303eb4feff14608cc226|PancakeSwap Infinity, posições CL","0x3d311d6283dd8ab90bb0031835c8e606349e2850|PancakeSwap Infinity, posições Bin"});
   add(AddressKind.Pool,"developer.pancake.xyz, Infinity addresses",new[]{Vault+"|PancakeSwap Infinity, cofre dos pools"});
   add(AddressKind.Factory,"docs.pancakeswap.finance",new[]{"0xca143ce32fe78f1f7019d7d551a6402fc5350c73|PancakeSwap V2","0x0bfbcf9fa4f9c56b0f40a671ad40e0805a091865|PancakeSwap V3"});
   add(AddressKind.Launchpad,"Four.meme Helper3, já usado pela leitura de migração",new[]{"0xec4549cadce5da21df6e6422d448034b5233bfbc|Four.meme V1",FourManager+"|Four.meme V2"});
   add(AddressKind.Launchpad,"github.com/four-meme-community/openfour-docs",new[]{OpenFour+"|OpenFour"});
   add(AddressKind.Exchange,"binance.com/en/blog/community/2895840147147652626, novembro de 2022",("0xf977814e90da44bfa03b6295a0616a897441acec 0xbe0eb53f46cd790cd13851d5eff43d12404d33e8 0x5a52e96bacdabb82fd05763e25335261b270efcb 0x3c783c21a0383057d128bae431894a5c19f9cf06 0xdccf3b77da55107280bd850ea519df3705d1a75a 0x8894e0a0c962cb723c1976a4421c95949be2d4e3 0x515b72ed8a97f42c568d6a143232775018f133c8 0xbd612a3f30dca67bf60a39fd0d35e39b7ab80774 0x01c952174c24e1210d26961d456a77a39e1f0bb0 "+
    "0x29bdfbf7d27462a2d115748ace2bd71a2646946c 0xe2fc31f816a9b94326492132018c3aecc4a93ae1 0x73f5ebe90f27b46ea12e5795d16c4b408b19cc6f 0x161ba15a5f335c9f06bb5bbb0a9ce14076fbb645 0x1fbe2acee135d991592f167ac371f3dd893a508b 0xeb2d2f1b8c558a40207669291fda468e50c8a0bb 0xa180fe01b906a1be37be6c534a3300785b20d947").Split(' ').Select(a=>a+"|Binance").ToArray());
  }
  public static Party Of(string a,ChainFacts f){
   if(f!=null&&(MultiEvidence.AddressEquals(a,f.Pair)))return Party.Pool;if(f!=null&&f.Venues.Contains(a))return Party.Launchpad;if(f!=null&&MultiEvidence.AddressEquals(a,f.Token))return Party.Contract;
   switch(AddressBook.KindOf(a)){case AddressKind.Burn:return Party.Burn;case AddressKind.Pool:return Party.Pool;case AddressKind.Router:return Party.Router;case AddressKind.Exchange:return Party.Exchange;case AddressKind.Launchpad:return Party.Launchpad;case AddressKind.Locker:return Party.Locker;case AddressKind.Factory:case AddressKind.Token:case AddressKind.Contract:return Party.Contract;}
   bool code;return f==null||!f.Code.TryGetValue(a,out code)?Party.Unclassified:code?Party.Contract:Party.Wallet;
  }
  // A wallet that delegated its code (EIP-7702) answers with 0xef0100 and an address. It is still a wallet, signed by a person or a program.
  public static bool? IsContract(object code){var s=code as string;return !MultiEvidence.CodeResult(s)?(bool?)null:s.Length>2&&!(s.Length==48&&s.StartsWith("0xef0100",StringComparison.OrdinalIgnoreCase));}
  public static bool People(Party p){return p==Party.Wallet||p==Party.Unclassified;}
  public static string Topic(string a){return "0x"+a.Substring(2).ToLowerInvariant().PadLeft(64,'0');}
  public static string FromTopic(string t){return t!=null&&t.Length==66?"0x"+t.Substring(26).ToLowerInvariant():null;}
  // Quantities of JSON-RPC have no fixed size. Null = not a number.
  public static double? Quantity(object v){var s=v as string;if(s==null||s.Length<3||s.Length>66||!s.StartsWith("0x",StringComparison.OrdinalIgnoreCase))return null;return MultiEvidence.UInt256("0x"+s.Substring(2).PadLeft(64,'0'));}
  public static long? Whole(object v){var q=Quantity(v);return q<=9e15?(long?)(long)q.Value:null;}
 }
}
