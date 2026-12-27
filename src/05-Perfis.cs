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
 public sealed class ProfileLimits{
  public double MinMC,MaxMC,MinAge,MaxAge;public int MaxPositions;
  public bool Valid(){return MinMC>=0&&MaxMC>=MinMC&&MaxMC>0&&MaxMC<=1000000000&&MinAge>=0&&MaxAge>=MinAge&&MaxAge>0&&MaxAge<=5256000&&MaxPositions>=1&&MaxPositions<=20;}
  public string Key(){return string.Join("/",new[]{MinMC,MaxMC,MinAge,MaxAge,(double)MaxPositions}.Select(x=>x.ToString("R",CultureInfo.InvariantCulture)));}
  public string Gate(Token t){
   if(!ObservationResearch.Positive(t.MC))return "Market cap nao verificado";
   if(t.MC<MinMC)return "Market cap abaixo do minimo";
   if(t.MC>MaxMC)return "Market cap acima do maximo";
   if(!t.Age.HasValue||t.Age<0||double.IsNaN(t.Age.Value)||double.IsInfinity(t.Age.Value))return "Idade do pool nao verificada";
   if(t.Age<MinAge)return "Pool jovem demais";
   if(t.Age>MaxAge)return "Pool acima da idade maxima";
   return null;
  }
 }
 public sealed class ProfileSettings{
  public Dictionary<string,ProfileLimits> Profiles=new Dictionary<string,ProfileLimits>();public int SharedMax=3;
  public static ProfileSettings Defaults(){var z=new ProfileSettings();z.Profiles["Conservador"]=new ProfileLimits{MinMC=30000,MaxMC=5000000,MinAge=15,MaxAge=10080,MaxPositions=1};z.Profiles["Moderado"]=new ProfileLimits{MinMC=20000,MaxMC=2000000,MinAge=5,MaxAge=4320,MaxPositions=1};z.Profiles["Agressivo"]=new ProfileLimits{MinMC=10000,MaxMC=1000000,MinAge=0,MaxAge=1440,MaxPositions=1};return z;}
  public bool Valid(){return SharedMax>=1&&SharedMax<=20&&Profiles!=null&&PaperProfile.All.All(x=>Profiles.ContainsKey(x.Name)&&Profiles[x.Name]!=null&&Profiles[x.Name].Valid());}
  public string Key(){return SharedMax.ToString(CultureInfo.InvariantCulture)+"|"+string.Join("|",PaperProfile.All.Select(p=>p.Short+":"+Profiles[p.Name].Key()));}
  public PaperProfile Best(Token t){return PaperProfile.All.FirstOrDefault(p=>p.MarketGate(t)==null&&Profiles[p.Name].Gate(t)==null);}
 }
 public static class PortfolioRules {
  public const string Shared="Carteira unica";
  public const string Lab="Auto (3 perfis)";
  public static string[] Active(string choice){return choice==Shared?new[]{Shared}:choice==Lab?PaperProfile.All.Select(p=>p.Name).ToArray():PaperProfile.Find(choice)!=null?new[]{choice}:new string[0];}
  public static bool Already(Book b,string ca){return b.Positions.Any(p=>string.Equals(p.Address,ca,StringComparison.OrdinalIgnoreCase))||b.History.Any(t=>t.Side=="Compra virtual"&&string.Equals(t.Address,ca,StringComparison.OrdinalIgnoreCase));}
  public static int Unique(IEnumerable<Book> books){return books.SelectMany(b=>b.Positions).Select(p=>p.Address).Where(a=>!string.IsNullOrEmpty(a)).Distinct(StringComparer.OrdinalIgnoreCase).Count();}
  public static string Band(double? mc){return !ObservationResearch.Positive(mc)?"ND":mc<30000?"< 30k":mc<100000?"30k - 100k":mc<300000?"100k - 300k":mc<1000000?"300k - 1M":mc<5000000?"1M - 5M":">= 5M";}
 }
 public sealed class PaperProfile {
  public readonly string Name, Short;public readonly double MinLiq,MinVol,MinScore;
  PaperProfile(string name,string label,double liq,double vol,double score){Name=name;Short=label;MinLiq=liq;MinVol=vol;MinScore=score;}
  public static readonly PaperProfile[] All={new PaperProfile("Conservador","C",10000,500,55),new PaperProfile("Moderado","M",5000,250,45),new PaperProfile("Agressivo","A",3000,150,35)};
  public static PaperProfile Find(string name){return All.FirstOrDefault(p=>p.Name==name);}
  public string MarketGate(Token t){
   if(t==null||!(t.Price>0)||t.Frozen||DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2))return "Cotacao desatualizada";
   if(t.Blocked||t.Mint==1||t.Blacklist==1)return "Alerta critico contrato";
   if(!PoolIdentity.Executable(t))return "Cotacao: "+PoolIdentity.Kind(t)+" (somente pesquisa)";
   if(!ObservationResearch.MarketQuote(t))return "Cotacao: preco / liquidez nao verificavel";
   if(!t.Volume.HasValue)return "Volume 5m nao verificado";
   if(t.Liquidity<MinLiq)return "Liquidez abaixo de "+MinLiq.ToString("F0");
   if(t.Volume<MinVol)return "Volume 5m abaixo de "+MinVol.ToString("F0");
   if(!t.Change.HasValue||!t.Buys.HasValue||!t.Sells.HasValue)return "Momentum: dados ausentes";
   if(t.Change<=0||t.Buys<=t.Sells)return "Momentum nao confirmado";
   if(t.Opportunity<MinScore)return "Oportunidade abaixo de "+MinScore.ToString("F0");
   return null;
  }
  // Mandatory contract checks, the same for automatic and manual orders. An unknown answer blocks, like a bad one.
  // KnownGate = what the sources already answered; it also picks which contracts are worth asking the RPC about.
  public static string ContractGate(Token t){return KnownGate(t)??RpcWait(t);}
  // No answer is neither approval nor proof against the contract: the entry waits and the scanner asks again.
  public static string RpcWait(Token t){return t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.HasCode?null:"Aguardando confirmacao do contrato no RPC";}
  public static string KnownGate(Token t){
   if(t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.NoCode)return "Alerta critico: endereco sem contrato na BNB Chain";
   if(t.Blocked||t.Mint==1||t.Blacklist==1)return "Alerta critico contrato";
   if(!t.RecentSecurity)return string.IsNullOrEmpty(t.SecurityIssue)?"Aguardando auditoria GoPlus":"Falha de fonte GoPlus";
   if(!string.IsNullOrEmpty(t.OwnerRisks))return "Alerta critico contrato: "+t.OwnerRisks;
   var absent=Missing(t);
   if(absent.Length>0)return "Permissoes nao verificadas: "+string.Join(", ",absent);
   if(!string.IsNullOrEmpty(t.OwnerMissing))return "Permissoes nao verificadas: "+t.OwnerMissing;
   if(!t.EffectiveBuyTax.HasValue||!t.EffectiveSellTax.HasValue)return "Impostos nao verificados";
   if(t.EffectiveBuyTax>5||t.EffectiveSellTax>5||t.EffectiveBuyTax<0||t.EffectiveSellTax<0)return "Impostos acima de 5% ou invalidos";
   if(t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.Paused==true)return "Alerta critico: paused no RPC";
   if(t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.Proxy&&(t.SecurityFields??"").Contains("proxy=0"))return "Divergencia: proxy RPC / GoPlus";
   return null;
  }
  // Contract checks plus the concentration limits chosen for the automatic strategies.
  public static string SecurityGate(Token t,double topLimit,double devLimit){
   string contract=KnownGate(t);if(contract!=null)return contract;
   if(!t.EffectiveTop.HasValue||!t.KnownDev.HasValue)return "Distribuicao insuficiente: "+(!t.EffectiveTop.HasValue?"Top EOA ":"")+(!t.KnownDev.HasValue?"creator":"");
   if(t.EffectiveTop>topLimit||t.Dev>devLimit)return "Concentracao acima do limite";
   if(t.HolderVerified!=null&&t.HolderVerified.Fresh(t)){
    if(t.Top.HasValue&&Math.Abs(t.Top.Value-t.HolderVerified.Top.Value)>5)return "Divergencia Top EOA";
    if(t.HolderVerified.OtherContracts>topLimit)return "Concentracao em contratos nao classificados";
    if(t.HolderVerified.CreatorBalance.HasValue&&Math.Abs(t.Dev.Value-t.HolderVerified.CreatorBalance.Value)>2)return "Divergencia creator GoPlus/RPC";
   }
   if(t.HolderVerified!=null&&t.HolderVerified.State=="ND / divergencia"&&t.HolderVerified.Issue!=null&&t.HolderVerified.Issue.IndexOf("diverge",StringComparison.OrdinalIgnoreCase)>=0&&DateTime.UtcNow-t.HolderVerified.Seen<TimeSpan.FromMinutes(5))return "Divergencia de holders verificada";
   return null;
  }
  public static string[] Missing(Token t){var fields=new List<string>();if(t.EffectiveHoney!=0)fields.Add("honeypot");if(t.CannotSell!=0)fields.Add("cannot_sell_all");if(t.Mint!=0)fields.Add("mint");if(t.Blacklist!=0)fields.Add("blacklist");return fields.ToArray();}
 }
}
