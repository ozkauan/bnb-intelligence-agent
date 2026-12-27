using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public static class PoolIdentity {
  public static bool Id32(string pair,string dex){return pair!=null&&Regex.IsMatch(pair,@"^0x[0-9a-fA-F]{64}$")&&(dex??"").IndexOf("uniswap",StringComparison.OrdinalIgnoreCase)>=0;}
  public static bool Research(string pair,string dex){return !string.IsNullOrWhiteSpace(dex)&&(PublicApi.IsAddress(pair)||Id32(pair,dex));}
  public static string Kind(Token t){if(t==null)return "ND";return Kind(t.Address,t.Pair,t.Dex,t.Liquidity);}
  public static string Kind(string ca,string pair,string dex,double? liq){
   if(PublicApi.IsAddress(ca)&&string.Equals(pair,ca+":4meme",StringComparison.OrdinalIgnoreCase))return "Curva Four.meme";
   if(Id32(pair,dex))return "Pool ID 32 bytes";
   if(PublicApi.IsAddress(pair)&&!string.Equals(ca,pair,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(dex)&&ObservationResearch.Positive(liq))return "Pool com liquidez";
   return "Sem liquidez/ID";
  }
  public static bool Executable(Token t){return Kind(t)=="Pool com liquidez";}
 }
 public sealed class HolderProof {
  public string Address,Pair,Dex,Block,Issue,CreatorAddress,State="ND";public DateTime Seen;
  public double? Top,ProviderTop,Supply,CreatorBalance,OtherContracts,ExactPool,Burn;public int Verified,EOAs,Contracts;
  public string Classification;
  public bool Fresh(Token t){return State=="Verificado"&&string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&string.Equals(CreatorAddress,t.Creator,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(Pair,Dex,t)&&Seen!=DateTime.MinValue&&DateTime.UtcNow-Seen<=TimeSpan.FromMinutes(5)&&Top>=0&&Top<=100;}
 }
 // Empty: true = zero or residual balance, false = has balance, null = unknown. Seen = time of the oldest block used.
 // Balance of the creator read on BNB Chain only to be compared with GoPlus. No rule of purchase reads it: a proof here never releases a token.
 public sealed class CreatorRead {public string Address,Creator,Block,Issue;public double? Share;public DateTime Seen;}
 // The two readings side by side when they do not match. The engine keeps blocking; the case is recorded and followed in the Shadow.
 public sealed class CreatorSplit {
  public const string Experiment="Divergência GoPlus/RPC";public const double Limit=2;
  public double GoPlus,Chain;public DateTime Asked,Read;public string Creator,Block,Origin;
  public double Gap{get{return Math.Abs(GoPlus-Chain);}}
  public static CreatorSplit Of(Token t){
   if(t==null||!t.RecentSecurity||!t.Dev.HasValue||double.IsNaN(t.Dev.Value)||!PublicApi.IsAddress(t.Creator))return null;var now=DateTime.UtcNow;CreatorSplit s=null;var h=t.HolderVerified;var c=t.CreatorRead;
   Func<string,string,DateTime,bool> same=(ca,creator,seen)=>string.Equals(ca,t.Address,StringComparison.OrdinalIgnoreCase)&&string.Equals(creator,t.Creator,StringComparison.OrdinalIgnoreCase)&&now-seen<=TimeSpan.FromMinutes(5);
   if(h!=null&&h.CreatorBalance.HasValue&&same(h.Address,h.CreatorAddress,h.Seen))s=new CreatorSplit{Chain=h.CreatorBalance.Value,Read=h.Seen,Block=h.Block,Origin="Amostra de holders"};
   if(c!=null&&c.Share.HasValue&&same(c.Address,c.Creator,c.Seen)&&(s==null||c.Seen>s.Read))s=new CreatorSplit{Chain=c.Share.Value,Read=c.Seen,Block=c.Block,Origin="Saldo do criador"};
   if(s==null)return null;s.GoPlus=t.Dev.Value;s.Asked=t.SecuritySeen;s.Creator=t.Creator;return s.Gap>Limit?s:null;
  }
 }
 public sealed class PoolProof {public bool? Empty;public bool Residual,Funded;public double? Reserve,Decimals;public string Quote,Block,Issue;public DateTime Seen;}
 public sealed class PermissionProof {
  public string Address,Block,Owner,Implementation,Admin,Issue,Selectors;public DateTime Seen;public bool? Paused;public bool HasCode,NoCode,Proxy;
  public bool Fresh(Token t){return string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&Seen!=DateTime.MinValue&&DateTime.UtcNow-Seen<=TimeSpan.FromMinutes(5);}
  bool Answered{get{return HasCode||NoCode;}}
  // The newest answer. A failed attempt never replaces an answer that is still fresh.
  public static PermissionProof Newest(PermissionProof a,PermissionProof b){
   if(a==null||b==null)return a??b;var last=a.Seen>=b.Seen?a:b;var other=last==a?b:a;return !last.Answered&&other.Answered&&DateTime.UtcNow-other.Seen<=TimeSpan.FromMinutes(5)?other:last;}
 }
 public sealed class PriceProof {
  public string Address,Pair,Dex,State;public DateTime Seen,PrimarySeen;public double? Primary,Secondary,PrimaryLiq,SecondaryLiq;
  public bool Recent(Token t){return string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(Pair,Dex,t)&&Seen!=DateTime.MinValue&&DateTime.UtcNow-Seen<=TimeSpan.FromMinutes(2);}
  public bool Valid(Token t){return Recent(t)&&State=="Preco corroborado (bruto)"&&ObservationResearch.Positive(t.Price)&&ObservationResearch.Positive(t.Liquidity)&&ObservationResearch.Positive(Secondary)&&ObservationResearch.Positive(SecondaryLiq)&&Math.Abs(t.Price.Value/Secondary.Value-1)<=.15&&t.Liquidity/SecondaryLiq>=.5&&t.Liquidity/SecondaryLiq<=2;}
 }
 public static class MultiEvidence {
  public static bool BurnAddress(string a){return a!=null&&Regex.IsMatch(a,@"^0x0{36}(0000|dead)$",RegexOptions.IgnoreCase);}
  public static bool AddressEquals(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  public static double? UInt256(object value){string s=value as string;if(s==null||!Regex.IsMatch(s,@"^0x[0-9a-fA-F]{64}$"))return null;double x=0;foreach(char c in s.Substring(2))x=x*16+Convert.ToInt32(c.ToString(),16);return x;}
  public static string WordAddress(object v){string s=v as string;if(s==null||!Regex.IsMatch(s,@"^0x0{24}[0-9a-fA-F]{40}$"))return null;return "0x"+s.Substring(26).ToLowerInvariant();}
  public static bool CodeResult(object v){string s=v as string;return s!=null&&Regex.IsMatch(s,@"^0x(?:[0-9a-fA-F]{2})*$");}
  public static bool BalanceMatches(double actual,double reported,double supply){return actual>=0&&reported>=0&&supply>0&&actual<=supply&&reported<=supply&&Math.Abs(actual-reported)<=Math.Max(supply*1e-8,reported*.05);}
  public static string TopSource(Token t){return t.Top.HasValue?(t.HolderVerified!=null&&t.HolderVerified.Fresh(t)?"GoPlus + RPC/Honeypot":"GoPlus"):t.HolderVerified!=null&&t.HolderVerified.Fresh(t)?"Honeypot + RPC":"ND";}
  public static string QuoteGate(Token t){return t.ConfirmedPrice!=null&&t.ConfirmedPrice.Valid(t)?null:t.ConfirmedPrice!=null&&t.ConfirmedPrice.Recent(t)?"Cotacao: divergencia / confirmacao nao valida":"Cotacao: aguardando fonte independente";}
 }
}
