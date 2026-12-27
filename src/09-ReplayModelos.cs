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
 public class EquityPoint {public DateTime Time;public double Value;public double? Pending;} // Pending = capital in quarantine, counted as lost in Value
 public class MarketSample {public int MaxMinutes;public DateTime Seen;public string Setup,Profile;public double? Volume,Buys,Sells;public string Address,Symbol,Pair,Dex;public double Price,Liquidity,Opportunity;public double? BuyTax,SellTax;public bool Blocked,Alert,Suspect;public DateTime? SuspectSince;public List<string> Eligible=new List<string>();}
 // Tick = light capture of the 5s monitor (held, watched and queued tokens only). Schema 0 = captures made before build 516, without queue data.
 public class MarketFrame {public DateTime Time;public bool Tick;public int Schema;public string Key;public List<MarketSample> Rows=new List<MarketSample>();}
 public class ReplayResult {
  public string Strategy,Period;public int Closed,Wins,Open,Missing,Partials,Watched,Queued,Filled,Lost,Blind;public double Pnl,Equity,Initial,Drawdown;public bool Complete=true;
  public List<double> Outcomes=new List<double>();public Dictionary<string,int> Losses=new Dictionary<string,int>(),Exits=new Dictionary<string,int>();
 }
 public class ReplaySettings {
  public double Amount=5,Gas=.06,Fee=.8,Slip=1,Tolerance=1,TakeProfit=30,Stop=20,Trail=12,Exposure=15,MaxDrawdown=15,DailyLoss=10;public int MaxPositions=1,LossStreak=3;public bool Dynamic=true,CheckCost;
  public ReplaySettings Copy(){return (ReplaySettings)MemberwiseClone();}
  // Costs get worse; the price tolerance does not, otherwise stress would accept orders the agent refuses.
  public ReplaySettings Stress(){var x=(ReplaySettings)MemberwiseClone();x.Gas*=1.5;x.Fee*=1.25;x.Slip=Math.Min(99,x.Slip*2);return x;}
 }
}
