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
 public class Token {
  public Candle[] Bars;public List<LinkRow> Links; public DateTime LinksAt;

  public string Address, Pair, Symbol, Name, Dex, Narrative, Source;
  public double? Price, MC, Liquidity, Volume, Change, Age, Buys, Sells, Top, Bundle, Insider, Dev, BuyTax, SellTax, LP;
  public int? Honey, Mint, Blacklist, CannotSell;
  public int? Holders;
  // Three different moments. Origin = when the source says the price was taken (null: DEX Screener does not say). Seen = when the answer arrived.
  // Processed = when the program judged it. FirstSeen = first arrival of this same content; NotBefore = the price was taken after this moment, if known.
  public DateTime? Origin;public DateTime Seen,Processed,FirstSeen,NotBefore; public DateTime SecuritySeen;
  public string Route;public DateTime Asked;public double? CacheAge;public Photo Photo; // address asked, when it was asked, seconds in an HTTP cache when the answer says it, and the judgement
  // With trades in a 5 min window the content has to change: the same one for longer is a stopped source, even if it keeps answering.
  public bool Frozen {get{return FirstSeen!=DateTime.MinValue&&Seen-FirstSeen>TimeSpan.FromSeconds(330)&&(Volume>0||Buys+Sells>0);}}
  // The last answer of GoPlus as received, so that every number on the screen can be traced back. No rule reads it.
  public SourceAnswer GoPlus;
  public string ManualSource, Creator, ChainEvidence, NarrativeEvidence, SecurityIssue, SecurityFields, HolderAltIssue;
  public HolderProof HolderVerified;public PermissionProof Permission;public PriceProof ConfirmedPrice;
  public double? EffectiveTop {get{var other=HolderVerified!=null&&HolderVerified.Fresh(this)?HolderVerified.Top:null;return Top.HasValue&&other.HasValue?(double?)Math.Max(Top.Value,other.Value):Top??other;}}
  public DateTime HolderAltSeen;public double? HolderAltTop;public void CopyHolderAlt(Token t){HolderAltSeen=t.HolderAltSeen;HolderAltTop=t.HolderAltTop;HolderAltIssue=t.HolderAltIssue;HolderVerified=t.HolderVerified;}public CreatorRead CreatorRead;
  public int? RecentRecipients, PeakBlockRecipients, CreatorRecipients;
  public DateTime ChainSeen;
  public double? VolumeGrowth,VolumeBase,FallbackSellTax;public DateTime VolumeBaseSeen;public string OwnerRisks,OwnerMissing;
  // Growth always uses the current volume against a sample 25s to 5min old. Two samples are kept so that the base is renewed without
  // reusing a previous result: until build 516 a reading up to 25s old was carried over, hiding a collapse in volume.
  public double? VolumeNext;public DateTime VolumeNextSeen;
  public void CarryVolume(Token old){
   VolumeGrowth=VolumeBase=VolumeNext=null;VolumeBaseSeen=VolumeNextSeen=DateTime.MinValue;if(!string.Equals(Pair,old.Pair,StringComparison.OrdinalIgnoreCase))return;
   VolumeBase=old.VolumeBase;VolumeBaseSeen=old.VolumeBaseSeen;VolumeNext=old.VolumeNext;VolumeNextSeen=old.VolumeNextSeen;
   if(FirstSeen!=DateTime.MinValue&&FirstSeen==old.FirstSeen){VolumeGrowth=old.VolumeGrowth;return;} // same content: it cannot be its own past
   if(VolumeNextSeen==DateTime.MinValue){VolumeNext=old.Volume;VolumeNextSeen=old.Seen;}
   if(Seen-VolumeNextSeen>=TimeSpan.FromSeconds(25)){VolumeBase=VolumeNext;VolumeBaseSeen=VolumeNextSeen;VolumeNext=old.Volume;VolumeNextSeen=old.Seen;}
   if(!Volume.HasValue)return;
   if(VolumeBaseSeen==DateTime.MinValue){VolumeGrowth=old.VolumeGrowth;return;}
   if(Seen-VolumeBaseSeen<=TimeSpan.FromMinutes(5)&&VolumeBase>0)VolumeGrowth=(Volume.Value/VolumeBase.Value-1)*100;
  }
  // Display only: picture, public links and how much of the Four.meme curve is filled. No rule reads them.
  public string Image,Site,Twitter,Telegram;public double? CurveProgress;
  public void CopyDisplay(Token t){Image=Image??t.Image;Site=Site??t.Site;Twitter=Twitter??t.Twitter;Telegram=Telegram??t.Telegram;CurveProgress=CurveProgress??t.CurveProgress;}
  public double? NarrativeScore;
  // Why the creator share answered by GoPlus cannot be used, or null. Outside 0 to 100 it is not a percentage. Zero with one holder or none is the
  // answer of a token that was not indexed yet. A balance of the creator read on BNB Chain replaces the doubt, because it is another reading.
  public string DevIssue {get{return !Dev.HasValue?null:!(Dev>=0&&Dev<=100)?"fora de 0 a 100%":Dev==0&&Holders<=1&&!(HolderVerified!=null&&HolderVerified.Fresh(this)&&HolderVerified.CreatorBalance.HasValue)?"0% com "+Holders+(Holders==1?" holder":" holders"):null;}}
  public double? KnownDev {get{return DevIssue==null?Dev:null;}}
  public bool? Migrated;
  public DateTime MigrationSeen, ChartSeen;
  public string MigrationEvidence, ChartEvidence, Structure, ChartPair;
  public double? FibRetracement, VolumeRatio, Uniformity, Support, Resistance, CreatorOverlap;
  public int? MultiRecipientTx, TransferEvents;
  public double? PeakBlockShare, RepeatedRecipientShare;
  public int CandleCount;
  public bool FreshMigration {get{return DateTime.UtcNow-MigrationSeen<TimeSpan.FromMinutes(10);}}
  public bool FreshChart {get{return DateTime.UtcNow-ChartSeen<TimeSpan.FromMinutes(5)&&string.Equals(ChartPair,Pair,StringComparison.OrdinalIgnoreCase);}}

  public double Opportunity {get{
   if(DateTime.UtcNow-Seen>TimeSpan.FromMinutes(2))return 0;
   return Math.Round(Component(Liquidity,50000,25)+Component(Volume,10000,25)+Component(Change,30,20)+
    (Buys.HasValue&&Sells.HasValue&&Buys+Sells>0?Math.Max(0,Math.Min(1,(Buys.Value/(Buys.Value+Sells.Value)-0.5)*2))*20:0)+Component(VolumeGrowth,100,10));
  }}
  public double? Risk {get{
   if(Blocked||Mint==1||Blacklist==1)return 100;
   if(!RecentSecurity)return null;
   double value=0;
   value+=(EffectiveHoney==0&&CannotSell==0&&Mint==0&&Blacklist==0)?0:35;
   value+=EffectiveTop.HasValue?Component(EffectiveTop,65,15):15;
   value+=Dev.HasValue?Component(Dev,25,15):15;
   value+=EffectiveBuyTax.HasValue&&EffectiveSellTax.HasValue&&EffectiveBuyTax>=0&&EffectiveSellTax>=0?Component(EffectiveBuyTax+EffectiveSellTax,10,15):15;
   value+=Liquidity.HasValue?Inverse(Liquidity,50000,10):10;
   value+=RecentChain&&PeakBlockRecipients.HasValue?Component(PeakBlockRecipients,8,10):10;
   return Math.Round(value);
  }}
  public int DataCoverage {get{
   bool market=DateTime.UtcNow-Seen<TimeSpan.FromMinutes(2);
   return (market&&Price.HasValue?5:0)+(market&&Liquidity.HasValue?10:0)+(market&&Volume.HasValue?10:0)+(market&&Change.HasValue?5:0)+(market&&Buys.HasValue&&Sells.HasValue?10:0)
    +(RecentSecurity&&EffectiveHoney.HasValue&&CannotSell.HasValue?15:0)+(RecentSecurity&&Mint.HasValue&&Blacklist.HasValue?10:0)+(RecentSecurity&&EffectiveTop.HasValue?10:0)+(RecentSecurity&&Dev.HasValue?10:0)+(EffectiveBuyTax.HasValue&&EffectiveSellTax.HasValue?10:0)+(RecentChain&&RecentRecipients.HasValue?5:0);
  }}

  public DateTime AltSeen;public string AltPair,AltDex,AltIssue;public int? AltHoney;public double? AltBuyTax,AltSellTax;public bool AltSimulation,AltCritical;
  public bool SameAltPair {get{return ObservationResearch.SamePair(AltPair,AltDex,this);}}
  public bool RecentAlt {get{return SameAltPair&&DateTime.UtcNow-AltSeen<TimeSpan.FromMinutes(5)&&AltSimulation;}}
  public int? EffectiveHoney {get{return Honey==1||(SameAltPair&&AltHoney==1)?1:RecentSecurity&&Honey==0?0:RecentAlt?AltHoney:null;}}
  public double? EffectiveBuyTax {get{return MaxTax(RecentSecurity?BuyTax:null,RecentAlt?AltBuyTax:null);}}
  public double? EffectiveSellTax {get{return MaxTax(RecentSecurity?SellTax:null,RecentAlt?AltSellTax:null)??FallbackSellTax;}}
  static double? MaxTax(double? a,double? b){return a.HasValue&&b.HasValue?(double?)Math.Max(a.Value,b.Value):a??b;}
  public bool NeedsAlternative {get{return !RecentAlt&&(!RecentSecurity||Honey!=0||CannotSell!=0||Mint!=0||Blacklist!=0||!BuyTax.HasValue||!SellTax.HasValue);}}
  public void CopyAlternative(Token t){AltSeen=t.AltSeen;AltPair=t.AltPair;AltDex=t.AltDex;AltIssue=t.AltIssue;AltHoney=t.AltHoney;AltBuyTax=t.AltBuyTax;AltSellTax=t.AltSellTax;AltSimulation=t.AltSimulation;AltCritical=t.AltCritical;}
  public bool RecentSecurity {get{return DateTime.UtcNow-SecuritySeen<TimeSpan.FromMinutes(5);}}
  public bool RecentChain {get{return DateTime.UtcNow-ChainSeen<TimeSpan.FromMinutes(5);}}
  public List<string> HolderRows = new List<string>();
  public Token Copy(){var t=(Token)MemberwiseClone();t.HolderRows=new List<string>(HolderRows);return t;}
  public bool Blocked { get { return Honey==1||CannotSell==1||SellTax>=50||(Permission!=null&&Permission.Fresh(this)&&Permission.Paused==true)||(SameAltPair&&(AltCritical||AltHoney==1||AltSellTax>=50)); } }
  public double Score { get { if(Blocked)return 0; return Math.Round(Component(Liquidity,50000,20)+Component(Volume,10000,20)+(Change.HasValue?Math.Min(1,Math.Max(0,(Change.Value+10)/40))*10:0)+Inverse(Top,65,15)+Inverse(Dev,25,10)+(Honey==0?10:0)+(BuyTax.HasValue&&SellTax.HasValue?Math.Max(0,10-BuyTax.Value-SellTax.Value):0)+(RecentChain&&RecentRecipients.HasValue?5:0)); } }
  public int Coverage { get { return (Liquidity.HasValue?20:0)+(Volume.HasValue?20:0)+(Change.HasValue?10:0)+(Top.HasValue?15:0)+(Dev.HasValue?10:0)+(Honey.HasValue?10:0)+(BuyTax.HasValue&&SellTax.HasValue?10:0)+(RecentChain&&RecentRecipients.HasValue?5:0); } }
  static double Component(double? x,double max,int w){return x.HasValue?Math.Max(0,Math.Min(1,x.Value/max))*w:0;}
  static double Inverse(double? x,double max,int w){return x.HasValue?Math.Max(0,Math.Min(1,1-x.Value/max))*w:0;}
 }
}
