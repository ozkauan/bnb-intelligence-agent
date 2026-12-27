using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // One position rebuilt from the trades of a wallet: every purchase, every partial sale and the final sale.
 // Amounts are the money that left and came back to the virtual cash, so costs are always inside the result.
 public sealed class LedgerPosition {
  public string Key,Address,Symbol,Pair,Narrative,Strategy,Profile,Engine,ExitReason;public DateTime Opened,Closed;public double? EntryMC;
  public readonly List<Trade> Trades=new List<Trade>();public Position Live;public double Bought,Sold,Partial;public int Buys,Sells,UnknownSales;public double? Registered;
  // NoEntry = the purchase is not in the history. Unfinished = it is neither open in the wallet nor closed in the history.
  public bool NoEntry,Unfinished;public string Issue;
  public bool Open{get{return Live!=null;}}
  public bool Done{get{return Live==null&&!Unfinished;}}
  // Null when it cannot be known. The registered result is the engine's own number; the rebuilt one must match it.
  public double? Net{get{return !Done?null:Registered??(NoEntry?(double?)null:Sold-Bought);}}
  public double? Percent{get{return NoEntry||!(Bought>0)?null:Net/Bought*100;}}
  // Result of the sales already made, also while the position is open.
  public double Realized{get{return Partial;}}
  public double? Minutes{get{return NoEntry||!Done?(double?)null:Math.Max(0,(Closed-Opened).TotalMinutes);}}
  public double? Costs{get{return Trades.Count==0||NoEntry||Trades.Any(t=>t.Costs==null)?(double?)null:Trades.Sum(t=>t.Costs.Total());}}
 }

 public struct Period {
  public DateTime From,To;public Period(DateTime from,DateTime to){From=from;To=to;}
  public bool Has(DateTime utc){return utc>=From&&utc<To;}
  public static readonly Period All=new Period(DateTime.MinValue,DateTime.MaxValue);
  // Two local dates, the last one included. Null when the text is not a date or the order is wrong.
  public static Period? Parse(string from,string to){
   DateTime a,b;var br=CultureInfo.GetCultureInfo("pt-BR");string[] forms={"d/M/yyyy","d/M/yy","yyyy-M-d"};
   if(!DateTime.TryParseExact((from??"").Trim(),forms,br,DateTimeStyles.None,out a)||!DateTime.TryParseExact((to??"").Trim(),forms,br,DateTimeStyles.None,out b)||b<a||b.Year>9000)return null;
   return Days(a,b);
  }
  public static Period Days(DateTime first,DateTime last){return new Period(DateTime.SpecifyKind(first.Date,DateTimeKind.Local).ToUniversalTime(),DateTime.SpecifyKind(last.Date.AddDays(1),DateTimeKind.Local).ToUniversalTime());}
 }

 public static class Ledger {
  public const string Purchase="Compra virtual",Sale="Venda virtual";const double Cent=.005;
  // The history is in the order the trades happened. A second purchase of an open token joins the same position.
  public static List<LedgerPosition> Build(Book b){
   var all=new List<LedgerPosition>();var open=new Dictionary<string,LedgerPosition>(StringComparer.OrdinalIgnoreCase);
   foreach(var t in b.History){
    // Trades from before build 501 may have no contract. They are matched by ticker, apart from the others.
    // Since build 522 each position has its own number.
    string id=!string.IsNullOrEmpty(t.PositionId)?t.PositionId:string.IsNullOrEmpty(t.Address)?"ticker:"+t.Symbol:t.Address;LedgerPosition p;open.TryGetValue(id,out p);
    if(t.Side==Purchase){if(p==null){p=Start(t,false);all.Add(p);open[id]=p;}p.Trades.Add(t);p.Buys++;p.Bought+=t.Amount;continue;}
    if(t.Side!=Sale)continue;
    if(p==null){p=Start(t,true);all.Add(p);open[id]=p;}
    p.Trades.Add(t);p.Sells++;p.Sold+=t.Amount;if(t.Pnl.HasValue)p.Partial+=t.Pnl.Value;else p.UnknownSales++;p.Closed=t.Time.ToUniversalTime();p.ExitReason=t.Thesis;
    if(t.OutcomePnl.HasValue){p.Registered=t.OutcomePnl;open.Remove(id);if(!p.NoEntry&&Math.Abs(p.Sold-p.Bought-t.OutcomePnl.Value)>Cent)p.Issue="O resultado registrado difere das operações em "+Fmt.Signed(t.OutcomePnl-(p.Sold-p.Bought))+".";}
   }
   foreach(var x in open){
    x.Value.Live=b.Positions.FirstOrDefault(p=>p.PositionId!=null?p.PositionId==x.Key:string.Equals(p.Address,x.Key,StringComparison.OrdinalIgnoreCase)||string.IsNullOrEmpty(p.Address)&&"ticker:"+p.Symbol==x.Key);
    if(x.Value.Live==null){x.Value.Unfinished=true;x.Value.Issue="O encerramento não foi registrado, então o resultado é desconhecido.";}
   }
   foreach(var p in all.Where(p=>p.NoEntry&&p.Issue==null))p.Issue="A compra não está no histórico: retorno e duração são desconhecidos.";
   return all;
  }
  static LedgerPosition Start(Trade t,bool noEntry){var at=t.Time.ToUniversalTime();return new LedgerPosition{Key=(t.Address??t.Symbol)+"|"+at.Ticks,Address=t.Address,Symbol=t.Symbol,Pair=t.Pair,Narrative=t.EntryNarrative,Strategy=t.Strategy,Profile=t.EntryProfile,Engine=t.Engine,EntryMC=t.EntryMC,Opened=at,Closed=DateTime.MinValue,NoEntry=noEntry};}
 }

 // Numbers of a set of positions and trades. Everything is net of the simulated costs.
 public sealed class BookStats {
  public const int Enough=20;
  public int Closed,Wins,Losses,Even,Unknown,Buys,Sells,UnknownSales;public double Bought,Sold,Realized,Invested,NetClosed,GainSum,LossSum;public double? Best,Worst,FallUsd;public double? Costs;public int Engines;
  public int Trades{get{return Buys+Sells;}}
  public bool Few{get{return Closed<Enough;}}
  public double? WinRate{get{return Closed==0?(double?)null:100.0*Wins/Closed;}}
  // Null without losses: the division does not exist, and "infinite" would look like a quality of the strategy.
  public double? Factor{get{return LossSum>0?(double?)(GainSum/LossSum):null;}}
  public string FactorText{get{return Closed==0?Fmt.None:Factor.HasValue?Factor.Value.ToString("0.00",CultureInfo.InvariantCulture):GainSum>0?"Sem perdas":Fmt.None;}}
  public double? Expectancy{get{return Closed==0?(double?)null:NetClosed/Closed;}}
  public double? ReturnPct{get{return Invested>0?(double?)(NetInvested/Invested*100):null;}}double NetInvested;
  public double? AverageGain{get{return Wins==0?(double?)null:GainSum/Wins;}}
  public double? AverageLoss{get{return Losses==0?(double?)null:-LossSum/Losses;}}
  // Closed positions count by the time of the last sale; purchases and sales by their own time.
  public static BookStats Of(IEnumerable<LedgerPosition> positions,Period when){
   var r=new BookStats();var closed=new List<LedgerPosition>();var engines=new HashSet<string>();double cost=0;bool allCosts=true;
   foreach(var p in positions){
    foreach(var t in p.Trades){if(!when.Has(t.Time.ToUniversalTime()))continue;engines.Add(t.Engine??"Legado");if(t.Costs==null)allCosts=false;else cost+=t.Costs.Total();
     if(t.Side==Ledger.Purchase){r.Buys++;r.Bought+=t.Amount;}else{r.Sells++;r.Sold+=t.Amount;if(t.Pnl.HasValue)r.Realized+=t.Pnl.Value;else r.UnknownSales++;}}
    if(p.Open||p.Closed==DateTime.MinValue||!when.Has(p.Closed))continue;if(!p.Net.HasValue){r.Unknown++;continue;}closed.Add(p);
   }
   double sum=0,top=0,fall=0;foreach(var p in closed.OrderBy(x=>x.Closed)){
    double n=p.Net.Value;r.Closed++;r.NetClosed+=n;if(n>0){r.Wins++;r.GainSum+=n;}else if(n<0){r.Losses++;r.LossSum-=n;}else r.Even++;
    if(!r.Best.HasValue||n>r.Best)r.Best=n;if(!r.Worst.HasValue||n<r.Worst)r.Worst=n;if(p.Percent.HasValue){r.Invested+=p.Bought;r.NetInvested+=n;}
    sum+=n;top=Math.Max(top,sum);fall=Math.Max(fall,top-sum);
   }
   if(r.Closed>0)r.FallUsd=fall;r.Costs=r.Trades>0&&allCosts?(double?)cost:null;r.Engines=engines.Count;return r;
  }
 }

 // Wealth of one wallet in one hour (or one day, when old). High, low and the fall inside the bucket keep the drawdown exact after the points are gone.
 public sealed class EquityBucket {
  public long Start;public int Hours=1,N=1;public double Open,High,Low,Close,Fall;public long Last; // Start and Last in seconds since 1970, UTC
  public static readonly DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
  public DateTime At{get{return Epoch.AddSeconds(Last);}}
  public void Take(double v,long at){High=Math.Max(High,v);Low=Math.Min(Low,v);if(High>0)Fall=Math.Max(Fall,(High-v)/High*100);Close=v;Last=at;N++;}
  public void Join(EquityBucket next){if(High>0)Fall=Math.Max(Math.Max(Fall,next.Fall),(High-next.Low)/High*100);High=Math.Max(High,next.High);Low=Math.Min(Low,next.Low);Close=next.Close;Last=next.Last;N+=next.N;}
 }
 // The wallet file keeps only its last 10,000 points, a few days at most. This summary keeps the whole curve in a small file of its own.
 public sealed class EquityHistory {
  public int Version=1;public Dictionary<string,List<EquityBucket>> Wallets=new Dictionary<string,List<EquityBucket>>();
  static long Seconds(DateTime t){return (long)Math.Floor((t.ToUniversalTime()-EquityBucket.Epoch).TotalSeconds);}
  // Returns true when an hour was closed, which is the moment to save.
  public bool Take(string wallet,List<EquityPoint> points,DateTime now){
   List<EquityBucket> list;if(!Wallets.TryGetValue(wallet,out list))Wallets[wallet]=list=new List<EquityBucket>();long last=list.Count==0?long.MinValue:list[list.Count-1].Last;int i=points.Count;while(i>0&&Seconds(points[i-1].Time)>last)i--;bool closed=false;
   for(;i<points.Count;i++){
    double v=points[i].Value;long at=Seconds(points[i].Time);if(double.IsNaN(v)||double.IsInfinity(v)||at<=last)continue;last=at;long hour=at-((at%3600)+3600)%3600;var b=list.Count==0?null:list[list.Count-1];
    if(b!=null&&at<b.Start+b.Hours*3600L)b.Take(v,at);else{list.Add(new EquityBucket{Start=hour,Open=v,High=v,Low=v,Close=v,Last=at});closed=true;}
   }
   if(closed)Compact(list,now);return closed;
  }
  // Hours older than 60 days become days.
  static void Compact(List<EquityBucket> list,DateTime now){
   long limit=Seconds(now.AddDays(-60));for(int i=0;i+1<list.Count&&list[i+1].Start+list[i+1].Hours*3600L<=limit;){long day=list[i].Start/86400;if(list[i+1].Start/86400!=day){i++;continue;}list[i].Join(list[i+1]);list[i].Start=day*86400;list[i].Hours=24;list.RemoveAt(i+1);}
  }
  public EquityBucket[] In(string wallet,Period when){List<EquityBucket> list;return Wallets.TryGetValue(wallet,out list)?list.Where(b=>when.Has(b.At)).ToArray():new EquityBucket[0];}
  // Largest fall from a previous peak. Null without at least two readings.
  public static double? Drawdown(EquityBucket[] list){
   if(list.Sum(b=>(long)b.N)<2)return null;double peak=0,fall=0;foreach(var b in list){fall=Math.Max(fall,b.Fall);if(peak>0)fall=Math.Max(fall,(peak-b.Low)/peak*100);peak=Math.Max(peak,b.High);}return fall;
  }
  public static EquityHistory Check(EquityHistory h){
   if(h==null||h.Wallets==null||h.Version!=1)throw new Exception("Historico de patrimonio invalido");
   foreach(var list in h.Wallets.Values){if(list==null)throw new Exception("Historico de patrimonio invalido");long end=long.MinValue;foreach(var b in list){if(b==null||b.Hours<1||b.Start<end||b.Last<b.Start||b.Low>b.High||double.IsNaN(b.Close))throw new Exception("Historico de patrimonio invalido");end=b.Start+b.Hours*3600L;}}return h;
  }
 }
}
