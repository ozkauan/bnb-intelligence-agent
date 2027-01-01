using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Round P2, front B. What each network needs to know about its money, and the lists of DEX Screener that every network shares.

 // Tokens that pay for the others. A pool against anything else has no liquidity in money: its dollars are the price of another token of the same kind.
 public static class NetMoney {
  public const string Native="0x0000000000000000000000000000000000000000"; // how Uniswap V4 writes the coin of the network
  static readonly Dictionary<string,string[]> dollars=new Dictionary<string,string[]>{
   {Chains.Bsc,new[]{"0x55d398326f99059ff775485246999027b3197955","0x8ac76a51cc950d9822d68b83fe1ad97b32cd580d"}},
   {Chains.Ethereum,new[]{"0xa0b86991c6218b36c1d19d4a2e9eb0ce3606eb48","0xdac17f958d2ee523a2206206994597c13d831ec7","0x6b175474e89094c44da98b954eedeac495271d0f"}},
   {Chains.Solana,new[]{"EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v","Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB"}}};
  public static bool IsCoin(ChainInfo c,string token){string a=Chains.Address(c.Id,token);return a!=null&&(a==c.Wrapped||c.Form==AddressForm.Evm&&a==Native);}
  public static bool IsDollar(ChainInfo c,string token){string[] all;string a=Chains.Address(c.Id,token);return a!=null&&dollars.TryGetValue(c.Id,out all)&&all.Contains(a);}
  public static bool Known(ChainInfo c,string token){return IsCoin(c,token)||IsDollar(c,token);}
 }

 // One token that somebody named. From = who. At = when the program knew it. Pair and Born = its market and when it was created, only from who reads that in the chain.
 public sealed class NetFind {public string Token,From,Pair;public DateTime At;public DateTime? Born;}
 // One answer of a list has the tokens of every network, so it is asked once and read by all. Whoever has room asks for it: when one network cannot, the next one does.
 // Real answers of 12/31/2026: 26 of 30 profiles were of Solana and none of Ethereum. That network finds its markets in the contracts that create them (src/261).
 public sealed class NetRadar {
  public sealed class Feed {public string Path,Name;public int Every;internal double Next=double.NegativeInfinity;internal bool Busy;public int Good,Bad;public string Why;}
  public const int Keep=400,Retry=20;
  public readonly Feed[] Feeds={
   new Feed{Path="/token-profiles/latest/v1",Name="perfil",Every=60},new Feed{Path="/token-boosts/latest/v1",Name="impulso",Every=120},
   new Feed{Path="/token-profiles/recent-updates/v1",Name="perfil atualizado",Every=300},new Feed{Path="/community-takeovers/latest/v1",Name="comunidade assumiu",Every=300},new Feed{Path="/ads/latest/v1",Name="anúncio",Every=300}};
  readonly Func<double> mono;readonly object gate=new object();readonly Dictionary<string,Queue<NetFind>> found=new Dictionary<string,Queue<NetFind>>(StringComparer.Ordinal);
  public NetRadar(IEnumerable<string> chains,Func<double> mono){this.mono=mono;foreach(var c in chains)found[c]=new Queue<NetFind>();}
  // Without quota a list waits ten seconds and a quote two: what is already followed comes before more of it.
  // Asks one list, if one is due and nobody is asking it. Null = there was nothing to ask.
  public NetResult Poll(NetAccess by){
   Feed f;lock(gate){double t=mono();f=Feeds.Where(x=>!x.Busy&&x.Next<=t).OrderBy(x=>x.Next).ThenBy(x=>x.Every).FirstOrDefault();if(f==null)return null;f.Busy=true;}
   NetJson j=null;try{j=by.Dex(f.Path,StudyPriority.Normal);}finally{if(j==null)lock(gate){f.Busy=false;f.Next=mono()+f.Every;}}
   lock(gate){
    f.Busy=false;if(!j.Ok){f.Why=NetResult.Name(j.Fault);if(j.Waits){f.Next=mono()+10;return j;}f.Bad++;f.Next=mono()+Math.Min(f.Every,Retry);return j;}
    var all=found.ToDictionary(c=>c.Key,c=>PublicApi.NetTokens(Chains.Find(c.Key),j));var broken=all.Values.FirstOrDefault(x=>!x.Ok);if(broken!=null){f.Bad++;f.Why=broken.Why;f.Next=mono()+f.Every;return broken;}
    f.Good++;f.Why=null;f.Next=mono()+f.Every;foreach(var c in all){var q=found[c.Key];foreach(var t in c.Value.Tokens)q.Enqueue(new NetFind{Token=t,From=f.Name,At=j.Received});while(q.Count>Keep)q.Dequeue();}return j;
   }
  }
  // What was found for one network since the last time that it asked.
  public NetFind[] Take(string chain){lock(gate){var q=found[chain];var all=q.ToArray();q.Clear();return all;}}
 }
}
