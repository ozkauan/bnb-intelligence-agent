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
 public class Position { public double? LastSellTax; public int MaxMinutes; public double? EntryPrice,EntryTop,EntryVolume; public string Address,Symbol,Thesis; public double Qty,Cost; public DateTime Created; public string CalibrationKey, Strategy, EntryPair, EntryDex, Engine; public double InitialCost, Proceeds, PeakPnl, EntryLiquidity; public double? EntryMC; public string EntryProfile; public bool Partial;
  // Since build 521, only for the reports. Null in older positions: unknown, never zero.
  public CostSheet EntryCosts,ExitCosts; public double? BestNet,WorstNet,BestGross;
  // Since build 522. Null in older positions.
  public string PositionId,EntryNarrative;public LiquidityCase Suspicion;public double? SuspectMinutes;public EntryFacts Facts;public DateTime? BestNetAt,BestGrossAt,WorstNetAt;public double? WorstGross,LowLiquidity,HighLiquidity;public int? Readings; }
 public class Trade { public double? MinutesHeld; public string Side,Symbol,Thesis,Address; public double Amount; public double? Pnl; public DateTime Time; public string CalibrationKey; public bool? OutcomeWin; public string Strategy, Engine, Pair, QuoteSource; public double? OutcomePnl, EntryMC; public string EntryProfile;
  public CostSheet Costs,EntryCosts,ExitCosts; public double? PlannedPrice,FillPrice,DelayMs,QuoteAgeMs,SourceGapPct,BestNet,WorstNet,BestGross;
  public string PositionId,EntryNarrative;public double? PhotoAgeMs; }
 public class CalibrationStats {
  public int N, Wins;
  public double Rate {get{return N>0?100.0*Wins/N:0;}}
  public double Lower {get{if(N==0)return 0;double p=(double)Wins/N,z=1.96,z2=z*z;return 100*(p+z2/(2*N)-z*Math.Sqrt((p*(1-p)+z2/(4*N))/N))/(1+z2/N);}}
  public string Display {get{return N<20?"ND ("+N+"/20)":Math.Round(Lower)+"% ("+N+")";}}
 }
 public class Observation {
  public string Address,Symbol,Reason,Strategy,Pair,Dex,Source,Engine,Kind,Category,State30,State120,Last30Issue,Last120Issue,PoolKind,SecurityDetail,Cross30,Cross120;
  public double? CrossPrice30,CrossPrice120,DecisionPrice;public DateTime CrossSeen30,CrossSeen120,DecisionQuoteSeen;
  public DateTime Time,QuoteSeen,Evaluated30,Evaluated120,DecisionTime;public double Price,Opportunity;public double? Risk,Narrative,Return30,Return120,Liquidity,Volume,MarketCap,PoolAge;public bool Miss30,Miss120;
  public Observation Copy(){return (Observation)MemberwiseClone();}
 }
 public class PendingPaper {public string Address,Strategy,Symbol,Pair,Dex,Source,Config,PoolKind,SecurityDetail,Id,ParentId,EntryProfile; public double? MarketCap,PoolAge;public double? Buys,Sells;public double Price,Opportunity;public double? Risk,Narrative,Liquidity,Volume;public DateTime Time,QuoteSeen;public int Repeats;public double? WatchPrice;}
 public sealed class QuoteBatch{
  public readonly List<Token> Rows=new List<Token>(),Empty=new List<Token>();public readonly HashSet<string> Failed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);public readonly HashSet<string> Requested=new HashSet<string>(StringComparer.OrdinalIgnoreCase);public readonly List<string> Errors=new List<string>();
 }
}
