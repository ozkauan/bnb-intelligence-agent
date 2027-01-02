using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // ---- The record of every simulated operation and of every refusal, one network apart from the other. A price that nobody quoted stays a hole: nothing here is interpolated.

 // One quote as it was kept. At = when the program knew it. Source = the time that the source declared, if it did. Price null = not reliable, and Why says the reason.
 public sealed class PostReading {public DateTime At;public DateTime? Source;public double? Price,Liquidity,Net;public string Why,From,Alert,Position;public OrderPool Pool;public bool Isolated;}
 public sealed class PostHorizon {public int Minutes;public DateTime? At;public double? Price,Change,Liquidity;public string Why;} // Change = percent over the price of the beginning. Why = there was no quote, and then no number

 // What an asset did after a moment: the sale or the refusal.
 public sealed class PostTrail {
  public const double Together=10; // minutes. Two quotes farther than this do not confirm each other
  public DateTime From;public double Base;public double? BaseLiquidity;public List<PostHorizon> Horizons=new List<PostHorizon>();public int[] Minutes=new int[0];
  // High and Low were seen in two quotes in a row, so one wrong number is never a peak. They are still prices of a quote, and not of a sale.
  public double? High,HighLiquidity,Low;public DateTime? HighAt,LowAt,LastAt,EmptyAt;public int Readings,Unpriced,EmptyReads;public PostDrop Drop=new PostDrop();public double LongestGap; // LongestGap in seconds, between two reliable quotes
  public double? Last,LastLiquidity,Suspect;public bool Done;
  public static PostTrail Start(DateTime from,double price,double? liquidity,int[] minutes){return new PostTrail{From=from,Base=price,BaseLiquidity=liquidity,Minutes=minutes,LastAt=from,Last=price,LastLiquidity=liquidity};}
  // How late the quote of a horizon may arrive.
  public static int Late(int minutes){return minutes<=15?3:minutes<=60?5:minutes<=240?20:60;}
  public PostHorizon At(int minutes){return Horizons.FirstOrDefault(h=>h.Minutes==minutes);}
  double? Percent(double? price){return price.HasValue&&Base>0?(double?)(price/Base-1)*100:null;}
  public double? HighPct{get{return Percent(High);}}public double? LowPct{get{return Percent(Low);}}
  public DateTime End{get{int last=Minutes.Length==0?0:Minutes.Max();return From.AddMinutes(last+Late(last));}}
  public void Take(PostReading r){
   if(Done||r.At<=From||LastAt.HasValue&&r.At<LastAt)return;Drop.See(r,Base,BaseLiquidity);
   if(!r.Price.HasValue){Unpriced++;if(r.Liquidity==0&&++EmptyReads>=2&&!EmptyAt.HasValue)EmptyAt=r.At;return;}
   // Ten times more or less in one step needs a second quote that agrees, unless the liquidity fell with it.
   double step=Last>0?r.Price.Value/Last.Value:1;bool explained=step<=.1&&LastLiquidity>0&&r.Liquidity<=.5*LastLiquidity;
   if((step>=10||step<=.1)&&!explained&&!(Suspect>0&&r.Price<2*Suspect&&r.Price>Suspect/2)){Suspect=r.Price;Unpriced++;return;}
   Suspect=null;EmptyReads=0;EmptyAt=null;double gap=(r.At-LastAt.Value).TotalSeconds;LongestGap=Math.Max(LongestGap,gap);
   if(Last.HasValue&&gap<=Together*60){
    double both=Math.Min(Last.Value,r.Price.Value),under=Math.Max(Last.Value,r.Price.Value);
    if(Readings>0&&!(High>=both)){High=both;HighAt=r.At;HighLiquidity=LastLiquidity.HasValue&&r.Liquidity.HasValue?(double?)Math.Min(LastLiquidity.Value,r.Liquidity.Value):null;}
    if(Readings>0&&!(Low<=under)){Low=under;LowAt=r.At;}
   }
   Readings++;Last=r.Price;LastLiquidity=r.Liquidity;LastAt=r.At;
   foreach(int m in Minutes)if(At(m)==null){double late=(r.At-From).TotalMinutes-m;if(late>=0&&late<=Late(m))Horizons.Add(new PostHorizon{Minutes=m,At=r.At,Price=r.Price,Change=Percent(r.Price),Liquidity=r.Liquidity});}
  }
  // Closes the horizons whose time is over. True = something changed.
  public bool Settle(DateTime now){
   if(Done)return false;bool changed=false;
   foreach(int m in Minutes)if(At(m)==null&&now>From.AddMinutes(m+Late(m))){Horizons.Add(new PostHorizon{Minutes=m,Why=EmptyAt.HasValue?"mercado sem liquidez":Unpriced>0&&Readings==0?"cotações sem preço confiável":"sem cotação na janela"});changed=true;}
   if(Horizons.Count>=Minutes.Length){Done=changed=true;}return changed;
  }
  public PostTrail Copy(){var c=(PostTrail)MemberwiseClone();c.Horizons=Horizons.ToList();c.Drop=Drop.Copy();return c;}
 }

 // One simulated position, from the purchase to a day after the last sale.
 public sealed class PostCase {
  public static readonly int[] AfterMinutes={5,15,30,60,240,1440};
  public string Id,Chain,Address,Pair,Dex;public int Rev;public TradeEntry Entry;public List<TradeSale> Sales=new List<TradeSale>();
  // While it was open. In percent over the price of the purchase, and in dollars when it says Net. Null = no quote said it.
  public double? BestGross,WorstGross,BestNet,WorstNet,LastNet,LowLiquidity;public DateTime? BestGrossAt,WorstGrossAt,BestNetAt,WorstNetAt,LastAt;public int Readings,Unpriced;public double LongestGap;public List<string> Alerts=new List<string>();public PostDrop Drop=new PostDrop();public string Build; // Build = the version of the program that recorded it
  public PostTrail After;public DateTime? Closed,IsolatedAt; // IsolatedAt = since when the wallet counts it as lost, because nobody quotes it. A new price ends it
  [ScriptIgnore] public AssetKey Asset{get{return new AssetKey(Address,Pair,Dex,Chain);}}
  [ScriptIgnore] public string Independent{get{return string.IsNullOrEmpty(Entry.Creator)?Chain+"|"+Address:Chain+"|criador|"+Entry.Creator;}} // two purchases of the same token, or of the same creator, are not two proofs
  [ScriptIgnore] public bool Done{get{return Closed.HasValue&&After!=null&&After.Done;}}
  [ScriptIgnore] public TradeSale Exit{get{return Closed.HasValue?Sales[Sales.Count-1]:null;}}
  [ScriptIgnore] public double? Net{get{return Closed.HasValue?(double?)(Sales.Sum(s=>s.Received)-Entry.Spent):null;}}
  [ScriptIgnore] public double? NetPct{get{return Net/Entry.Spent*100;}}
  [ScriptIgnore] public double? Minutes{get{return Closed.HasValue?(double?)(Closed.Value-Entry.At).TotalMinutes:null;}}
  // What is still invested in it: the loss that the wallet supposes while it is isolated. It is not a sale, and never enters the result.
  [ScriptIgnore] public double Left{get{double sold=Entry.Quantity>0?Sales.Sum(s=>s.Quantity)/Entry.Quantity:0;return Closed.HasValue?0:Entry.Spent*Math.Max(0,1-sold);}}
  // Null when one part of one order is not known: a cost with a hole is not a smaller cost.
  [ScriptIgnore] public double? Costs{get{var all=new[]{Entry.Costs}.Concat(Sales.Select(s=>s.Costs)).ToArray();return all.All(c=>c!=null&&c.Complete)?(double?)all.Sum(c=>c.Known):null;}}
  public static string IdOf(string chain,string wallet,string position){return chain+"|"+wallet+"|"+position;}
  public static PostCase Start(TradeEntry e){var a=e.Asset;TradeTraits.Derive(e.Traits);return new PostCase{Id=IdOf(a.Chain,e.Wallet,e.PositionId),Chain=a.Chain,Address=a.Address,Pair=a.Pair,Dex=a.Dex,Entry=e,LastAt=e.At};}
  public void Take(PostReading r){
   if(Closed.HasValue){if(After!=null)After.Take(r);return;}if(r.At<Entry.At||LastAt.HasValue&&r.At<LastAt)return;Drop.See(r,Entry.Price,Entry.Liquidity);
   if(r.Alert!=null&&!Alerts.Contains(r.Alert)&&Alerts.Count<20)Alerts.Add(r.Alert);if(!r.Price.HasValue){Unpriced++;if(r.Isolated&&!IsolatedAt.HasValue)IsolatedAt=r.At;return;}IsolatedAt=null;
   double gross=(r.Price.Value/Entry.Price-1)*100;LongestGap=Math.Max(LongestGap,(r.At-LastAt.Value).TotalSeconds);LastAt=r.At;Readings++;
   if(!(BestGross>=gross)){BestGross=gross;BestGrossAt=r.At;}if(!(WorstGross<=gross)){WorstGross=gross;WorstGrossAt=r.At;}if(r.Liquidity.HasValue&&!(LowLiquidity<=r.Liquidity))LowLiquidity=r.Liquidity;
   if(r.Net.HasValue){LastNet=r.Net;if(!(BestNet>=r.Net)){BestNet=r.Net;BestNetAt=r.At;}if(!(WorstNet<=r.Net)){WorstNet=r.Net;WorstNetAt=r.At;}}
  }
  // False = this sale was already here, or the position was already closed.
  public bool Sell(TradeSale s){
   if(Closed.HasValue||Sales.Any(x=>x.SaleId==s.SaleId))return false;Sales.Add(s);if(!s.Final)return true;Closed=s.At;
   After=PostTrail.Start(s.At,s.Price>0?s.Price:s.TriggerPrice??0,s.Liquidity,AfterMinutes);if(!(After.Base>0)){After.Done=true;return true;}return true;
  }
  // What the network gave back when the account of the token was closed (Solana). It is inside what was received, and it does not follow the price.
  public static double Refund(TradeSale s){return s.Received>0&&s.Costs!=null?Math.Min(s.Received,s.Costs.Deposit??0):0;}
  // The result, in dollars, if the last part had been kept until that quote and sold then with the same costs. It is an estimate: nobody knows if the sale would be possible.
  public double? Held(PostHorizon h){
   var x=Exit;if(x==null||h==null||!h.Price.HasValue||!(x.Price>0)||x.Drained)return null;double fixedCost=x.Costs==null?0:x.Costs.Network??0,deposit=Refund(x),before=x.Received+fixedCost-deposit,ratio=h.Price.Value/x.Price;
   double gross=x.Quantity*x.Price,impact=x.Costs!=null&&gross>0?(x.Costs.Impact??0)/gross:0,later=impact>0&&x.Liquidity>0&&h.Liquidity>0?Math.Min(1,impact*ratio*x.Liquidity.Value/h.Liquidity.Value):impact;
   double part=impact<1?Math.Max(0,before*ratio*(1-later)/(1-impact)-fixedCost+deposit):0;return Sales.Where(s=>s!=x).Sum(s=>s.Received)+part-Entry.Spent;
  }
  public PostCase Copy(){var c=(PostCase)MemberwiseClone();c.Sales=Sales.ToList();c.Alerts=Alerts.ToList();c.Drop=Drop.Copy();c.After=After==null?null:After.Copy();return c;}
 }

 // One token that was evaluated and not bought, with what it did in the next 24 hours. The first evaluation is the one that is judged.
 public sealed class PostRefusal {
  public static readonly int[] AfterMinutes={15,60,240,1440};
  public string Id,Chain,Address,Pair,Dex;public int Rev,Times=1;public TradeRefusal First;public Dictionary<string,int> Rules=new Dictionary<string,int>();public DateTime LastAt;public DateTime? Bought;public bool? AuditedLater;public PostTrail Trail;public string Build;
  [ScriptIgnore] public AssetKey Asset{get{return new AssetKey(Address,Pair,Dex,Chain);}}
  // Refused by the market or by the cost, in a contract that the audit had approved. Only these say something about a filter: a rise never makes a refused contract safe.
  [ScriptIgnore] public bool Clean{get{return First.Audited==true&&First.Reasons.All(r=>r.Kind!=RefusalKind.Safety&&r.Kind!=RefusalKind.Data);}}
  public static PostRefusal Start(TradeRefusal r){
   var a=r.Asset;TradeTraits.Derive(r.Traits);var x=new PostRefusal{Id=a+"|"+r.Cohort+"|"+r.At.Ticks/TimeSpan.TicksPerMillisecond,Chain=a.Chain,Address=a.Address,Pair=a.Pair,Dex=a.Dex,First=r,LastAt=r.At,Trail=PostTrail.Start(r.At,r.Price.Value,r.Liquidity,AfterMinutes)};x.Count(r);return x;
  }
  void Count(TradeRefusal r){foreach(var k in r.Reasons.Select(z=>z.Key).Distinct()){int n;if(Rules.TryGetValue(k,out n)||Rules.Count<20)Rules[k]=n+1;}}
  public void Again(TradeRefusal r){Times++;LastAt=r.At;Count(r);if(r.Audited.HasValue)AuditedLater=r.Audited;}
  public PostRefusal Copy(){var c=(PostRefusal)MemberwiseClone();c.Rules=new Dictionary<string,int>(Rules);c.Trail=Trail.Copy();return c;}
 }

 // What another record already knew about an operation from before this one began. It never replaces what was seen here.
 public sealed class TradePast {public string Chain,Wallet,PositionId;public double? BestGross,WorstGross,BestNet,WorstNet,LowLiquidity;public DateTime? BestGrossAt,BestNetAt,WorstNetAt,EmptyAt;public int Readings;public List<PostHorizon> After=new List<PostHorizon>();}

 // The files and the memory of one network. Every method is quick but Load, Flush and Path, which read or write the disk and run outside the window.
 public sealed class PostStore {
  public const int Schema=1,MostOpen=1200,MostDoubtful=300,Spare=5,KeptCases=5000,KeptRefusals=6000,SaveSeconds=60,RefusalSaveSeconds=600,EpisodeHours=24,HoursKept=24*120;public const long MostBytes=34603008,CompactBytes=8388608; // 33 MB in each network: the folder of the three stays under 100 MB
  // MostDoubtful = how many refusals without an approved audit are followed at the same time, so that they never take the place of the others. Spare = minutes after a deadline in which the quotes are still close together: a purchase that is simulated later has its own deadline later.
  sealed class State {public int V;public DateTime Saved;public List<PostCase> Cases;public Dictionary<string,int> Hours,Counts;public Dictionary<string,DateTime> Reports;}
  sealed class Waiting {public int V;public List<PostRefusal> Refusals;}
  public string Build;readonly PostFunnel funnel=new PostFunnel();public PostFunnel FunnelNow(){lock(gate)return funnel.Copy();}
  public readonly string Chain;readonly string folder;readonly object gate=new object();
  readonly Dictionary<string,PostCase> cases=new Dictionary<string,PostCase>(StringComparer.Ordinal);readonly Dictionary<string,PostRefusal> refusals=new Dictionary<string,PostRefusal>(StringComparer.Ordinal); // refusals: by market and cohort, the newest one
  readonly Queue<PostRefusal> past=new Queue<PostRefusal>();readonly Dictionary<string,Dictionary<string,PostReading>> lastKept=new Dictionary<string,Dictionary<string,PostReading>>(StringComparer.Ordinal);
  readonly List<KeyValuePair<string,string>> lines=new List<KeyValuePair<string,string>>();volatile HashSet<string> watched=new HashSet<string>(StringComparer.Ordinal);
  // Hours = seconds in which the network was sending facts, by hour of UTC. Counts = what was not kept, and why.
  public Dictionary<string,int> Hours=new Dictionary<string,int>(StringComparer.Ordinal),Counts=new Dictionary<string,int>(StringComparer.Ordinal);public Dictionary<string,DateTime> Reports=new Dictionary<string,DateTime>(StringComparer.Ordinal);
  public string Fault{get;private set;}public int Damaged{get;private set;}public bool Loaded{get;private set;}DateTime lastFact,lastWork,nextSave,nextRefusals;bool dirty,dirtyRefusals,crowded,doubtful;
  public PostStore(string chain,string folder){Chain=chain;this.folder=folder;}
  public string Folder{get{return folder;}}
  static JavaScriptSerializer Js(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=60};}
  public void Count(string what,int n=1){lock(gate){int v;Counts.TryGetValue(what,out v);Counts[what]=v+n;dirty=true;}}
  // Is anybody waiting for a quote of this asset? Read from any thread, without a lock.
  public bool Wants(string assetId){return watched.Contains(assetId);}
  void Rewatch(){watched=new HashSet<string>(cases.Values.Where(c=>!c.Done).Select(c=>c.Chain+"|"+c.Address).Concat(refusals.Values.Where(r=>!r.Trail.Done).Select(r=>r.Chain+"|"+r.Address)),StringComparer.Ordinal);}

  // ---- Facts
  void Line(string file,string text){if(lines.Count<100000)lines.Add(new KeyValuePair<string,string>(file,text));else{int v;Counts.TryGetValue("linhas perdidas",out v);Counts["linhas perdidas"]=v+1;}}
  void Write(PostCase c){c.Rev++;Line("operacoes.ndjson",Js().Serialize(c));dirty=true;}
  void Write(PostRefusal r){r.Rev++;Line("recusas.ndjson",Js().Serialize(r));dirtyRefusals=true;}
  public void Take(object fact){
   lock(gate){
    var m=fact as TradeMark;if(m!=null){Quote(m);return;}var e=fact as TradeEntry;if(e!=null){Open(e);return;}var s=fact as TradeSale;if(s!=null){Sold(s);return;}var r=fact as TradeRefusal;if(r!=null){funnel.Take(r);dirtyRefusals=true;Refused(r);return;}var f=fact as TradeFound;if(f!=null){funnel.Take(f);dirtyRefusals=true;return;}var p=fact as TradePast;if(p!=null)Past(p);
   }
  }
  void Open(TradeEntry e){
   string id=PostCase.IdOf(e.Asset.Chain,e.Wallet,e.PositionId);if(cases.ContainsKey(id))return;var c=cases[id]=PostCase.Start(e);c.Build=e.Origin==null?Build:null;if(e.Origin==null)funnel.Take(e);Write(c);
   foreach(var r in refusals.Values.Where(r=>!r.Bought.HasValue&&r.Chain==c.Chain&&r.Address==c.Address&&r.First.At<=e.At))r.Bought=e.At;dirtyRefusals=true;Rewatch();
  }
  void Sold(TradeSale s){PostCase c;if(!cases.TryGetValue(PostCase.IdOf(s.Chain,s.Wallet,s.PositionId),out c)){int v;Counts.TryGetValue("vendas sem compra registrada",out v);Counts["vendas sem compra registrada"]=v+1;dirty=true;return;}if(c.Sell(s)){if(c.Entry.Origin==null)funnel.Sold(c,s);dirtyRefusals=true;Write(c);if(c.Done)Rewatch();}}
  void Past(TradePast p){
   PostCase c;if(!cases.TryGetValue(PostCase.IdOf(p.Chain,p.Wallet,p.PositionId),out c)||c.Entry.Origin==null||c.Readings>0||c.After!=null&&c.After.Horizons.Count>0)return;
   c.BestGross=p.BestGross;c.WorstGross=p.WorstGross;c.BestNet=p.BestNet;c.WorstNet=p.WorstNet;c.LowLiquidity=p.LowLiquidity;c.BestGrossAt=p.BestGrossAt;c.BestNetAt=p.BestNetAt;c.WorstNetAt=p.WorstNetAt;c.Readings=p.Readings;if(c.After!=null&&!c.After.Done){c.After.Horizons.AddRange(p.After.Where(h=>c.After.Minutes.Contains(h.Minutes)));c.After.EmptyAt=p.EmptyAt;}Write(c);
  }
  void Refused(TradeRefusal r){
   string key=r.Asset+"|"+r.Cohort;PostRefusal x;Func<string,bool> miss=why=>{int v;Counts.TryGetValue(why,out v);Counts[why]=v+1;dirty=true;return true;};
   if(refusals.TryGetValue(key,out x)&&(!x.Trail.Done||(r.At-x.First.At).TotalHours<EpisodeHours)){x.Again(r);dirtyRefusals=true;return;}
   if(!r.Price.HasValue){miss("recusas sem preço");return;}if(crowded||r.Audited!=true&&doubtful){miss("recusas sem vaga");return;}var open=refusals.Values.Where(z=>!z.Trail.Done).ToArray();crowded=open.Length>=MostOpen;doubtful=open.Count(z=>z.First.Audited!=true)>=MostDoubtful;if(crowded||r.Audited!=true&&doubtful){miss("recusas sem vaga");return;}
   if(x!=null)Past(x);refusals[key]=x=PostRefusal.Start(r);x.Build=Build;Write(x);Rewatch();
  }
  void Past(PostRefusal x){past.Enqueue(x);while(past.Count>KeptRefusals)past.Dequeue();}

  // The rhythm of the file: everything while it is open, one a minute until the original deadline, and one each five minutes after it. A jump is always kept.
  int Every(string market,DateTime at){
   int best=int.MaxValue;foreach(var c in cases.Values)if(!c.Done&&market==c.Chain+"|"+c.Address+"|"+c.Pair+"|"+c.Dex)best=Math.Min(best,!c.Closed.HasValue?0:at<c.Entry.At.AddMinutes(Math.Max(60,c.Entry.MaxMinutes)+Spare)||(at-c.Closed.Value).TotalMinutes<=60+Spare?55:290);
   if(best>55)foreach(var r in refusals.Values)if(!r.Trail.Done&&market==r.Chain+"|"+r.Address+"|"+r.Pair+"|"+r.Dex)best=Math.Min(best,r.First.Audited==true&&(at-r.First.At).TotalMinutes<=120+Spare?55:290);return best;
  }
  void Quote(TradeMark m){
   if(!watched.Contains(m.Asset.AssetId))return;string market=m.Asset.ToString();var r=new PostReading{At=m.KnownAt,Source=m.SourceAt,Price=m.Price,Liquidity=m.Liquidity,Net=m.Net,Why=m.Why,From=m.Source,Alert=m.Alert,Position=m.PositionId,Pool=m.Pool,Isolated=m.Isolated};bool mine=false;
   foreach(var c in cases.Values.Where(c=>!c.Done&&c.Address==m.Asset.Address&&c.Asset.ToString()==market)){mine=true;var x=r;if((r.Net.HasValue||r.Isolated)&&m.PositionId!=c.Entry.PositionId)x=new PostReading{At=r.At,Source=r.Source,Price=r.Price,Liquidity=r.Liquidity,Why=r.Why,From=r.From,Alert=r.Alert};c.Take(x);dirty=true;}
   foreach(var x in refusals.Values.Where(x=>!x.Trail.Done&&x.Address==m.Asset.Address&&x.Asset.ToString()==market)){mine=true;x.Trail.Take(r);dirtyRefusals=true;}if(!mine)return;
   Dictionary<string,PostReading> by;if(!lastKept.TryGetValue(market,out by))lastKept[market]=by=new Dictionary<string,PostReading>(StringComparer.Ordinal);string who=m.PositionId??"";PostReading old;
   if(by.TryGetValue(who,out old)){int every=Every(market,r.At);double s=(r.At-old.At).TotalSeconds;bool same=old.Price==r.Price&&old.Liquidity==r.Liquidity&&old.Why==r.Why,jump=old.Price>0&&r.Price>0&&Math.Abs(r.Price.Value/old.Price.Value-1)>=.1||old.Price.HasValue!=r.Price.HasValue;
    if(s<=0||r.Alert==null&&(every==0?same&&s<30:!jump&&s<every))return;}
   by[who]=r;Line("leituras-"+r.At.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".ndjson",Pack(market,r));
  }
  static string N(double? v){return v.HasValue?v.Value.ToString("R",CultureInfo.InvariantCulture):"null";}
  static string Pack(string market,PostReading r){
   var js=new JavaScriptSerializer();var b=new StringBuilder("{\"a\":").Append(js.Serialize(market)).Append(",\"t\":\"").Append(History.Text(r.At)).Append("\",\"p\":").Append(N(r.Price)).Append(",\"l\":").Append(N(r.Liquidity));
   if(r.Source.HasValue)b.Append(",\"s\":\"").Append(History.Text(r.Source.Value)).Append('"');if(r.Net.HasValue)b.Append(",\"n\":").Append(N(r.Net));foreach(var x in new[]{new[]{"w",r.Why},new[]{"o",r.From},new[]{"x",r.Alert},new[]{"i",r.Position}})if(x[1]!=null)b.Append(",\"").Append(x[0]).Append("\":").Append(js.Serialize(x[1]));if(r.Pool!=null)b.Append(",\"b\":[").Append(N(r.Pool.DepthUsd)).Append(',').Append(N(r.Pool.RealUsd)).Append(',').Append(N(r.Pool.FeePct)).Append(',').Append(js.Serialize(string.Join(",",r.Pool.Labels))).Append(']');return b.Append('}').ToString();
  }
  static OrderPool Unpack(object v){
   var a=v as object[];if(a==null||a.Length!=4)return null;Func<int,double?> n=i=>a[i]==null?(double?)null:Convert.ToDouble(a[i],CultureInfo.InvariantCulture);return new OrderPool{DepthUsd=n(0),RealUsd=n(1),FeePct=n(2),Labels=(a[3] as string??"").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries)};
  }

  // ---- Once a second or slower, in the background
  public void Ready(){if(!Loaded)Load();}
  public void Work(DateTime now){
   Ready();
   lock(gate){
    if(lastWork!=DateTime.MinValue&&now>lastWork&&(now-lastWork).TotalSeconds<120&&(now-lastFact).TotalSeconds<300){string h=now.ToString("yyyyMMddHH",CultureInfo.InvariantCulture);int v;Hours.TryGetValue(h,out v);seconds+=(now-lastWork).TotalSeconds;int whole=(int)seconds;seconds-=whole;if(whole>0){Hours[h]=Math.Min(3600,v+whole);dirty=true;}}
    lastWork=now;bool ended=false;foreach(var c in cases.Values.Where(c=>c.Closed.HasValue&&!c.Done).ToArray())if(c.After.Settle(now)){dirty=true;if(c.Done){Write(c);ended=true;}}
    foreach(var r in refusals.Values.Where(r=>!r.Trail.Done).ToArray())if(r.Trail.Settle(now)){dirtyRefusals=true;if(r.Trail.Done){Write(r);ended=true;crowded=doubtful=false;}}
    foreach(var k in refusals.Where(x=>x.Value.Trail.Done&&(now-x.Value.First.At).TotalHours>=EpisodeHours+2).Select(x=>x.Key).ToArray()){Past(refusals[k]);refusals.Remove(k);}
    if(ended){Rewatch();foreach(var k in lastKept.Keys.Where(k=>!watched.Contains(string.Join("|",k.Split('|').Take(2)))).ToArray())lastKept.Remove(k);}
    foreach(var k in Hours.Keys.OrderBy(k=>k,StringComparer.Ordinal).Take(Math.Max(0,Hours.Count-HoursKept)).ToArray())Hours.Remove(k);
    if(cases.Count>KeptCases)foreach(var k in cases.Values.Where(c=>c.Done).OrderBy(c=>c.Closed).Take(cases.Count-KeptCases).Select(c=>c.Id).ToArray())cases.Remove(k);
   }
   Flush();if(now>=nextSave){nextSave=now.AddSeconds(SaveSeconds);Save(false);}if(now>=nextRefusals){nextRefusals=now.AddSeconds(RefusalSaveSeconds);Save(true);Compact();}
  }
  double seconds;
  // What could not be written stays for the next time, in the same order.
  void Flush(){
   KeyValuePair<string,string>[] all;lock(gate){if(lines.Count==0)return;all=lines.ToArray();lines.Clear();}
   try{
    Directory.CreateDirectory(folder);foreach(var g in all.GroupBy(x=>x.Key).ToArray()){using(var f=new FileStream(Path.Combine(folder,g.Key),FileMode.Append,FileAccess.Write,FileShare.Read)){var b=new UTF8Encoding(false).GetBytes("\n"+string.Join("\n",g.Select(x=>x.Value))+"\n");f.Write(b,0,b.Length);f.Flush(!g.Key.StartsWith("leituras-",StringComparison.Ordinal));}string written=g.Key;all=all.Where(x=>x.Key!=written).ToArray();}
    Fault=null;Trim();
   }catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="gravação falhou: "+e.GetType().Name;lock(gate)lines.InsertRange(0,all);}
  }
  // Over the limit, the oldest day of quotes leaves. Operations, refusals and reports never do: what is left of the space is what the quotes may use.
  internal long Limit=MostBytes;
  internal void Trim(){
   var files=new DirectoryInfo(folder).GetFiles("*",SearchOption.AllDirectories);long sum=files.Sum(f=>f.Length);if(sum<=Limit)return;var all=files.Where(f=>f.Name.StartsWith("leituras-",StringComparison.Ordinal)).OrderBy(f=>f.Name,StringComparer.Ordinal).ToArray();
   foreach(var f in all.Take(Math.Max(0,all.Length-2))){if(sum<=Limit)break;long size=f.Length;f.Delete();sum-=size;Count("dias de cotações removidos por espaço");}
  }
  // The file of the operations keeps every version of each one. When it grows, only the newest version of each stays. The old file leaves only after the new one is whole on the disk.
  internal long CompactAt=CompactBytes;
  // Of the refusals, only the newest ones that the memory also keeps. An operation is never left out.
  readonly Dictionary<string,long> compactedTo=new Dictionary<string,long>(StringComparer.Ordinal);
  void Compact(){
   try{Compact<PostCase>("operacoes.ndjson",c=>c.Id,c=>c.Rev,int.MaxValue);Compact<PostRefusal>("recusas.ndjson",r=>r.Id,r=>r.Rev,KeptRefusals);}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="compactação falhou: "+e.GetType().Name;}
  }
  void Compact<T>(string name,Func<T,string> id,Func<T,int> rev,int most)where T:class{
   string path=Path.Combine(folder,name);long size,after;if(!File.Exists(path)||(size=new FileInfo(path).Length)<CompactAt||compactedTo.TryGetValue(name,out after)&&size<after*2)return;var last=new Dictionary<string,int>(StringComparer.Ordinal);var order=new List<string>();var bad=Damaged;foreach(var x in Rows<T>(name)){string k=id(x);if(k==null)continue;int r;if(!last.TryGetValue(k,out r))order.Add(k);if(rev(x)>=r)last[k]=rev(x);}foreach(var k in order.Take(Math.Max(0,order.Count-most)))last.Remove(k);
   string tmp=path+".tmp";var js=Js();using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))using(var w=new StreamWriter(f,new UTF8Encoding(false))){foreach(var x in Rows<T>(name)){string k=id(x);int r;if(k!=null&&last.TryGetValue(k,out r)&&rev(x)==r){last.Remove(k);w.Write(js.Serialize(x));w.Write('\n');}}w.Flush();f.Flush(true);}
   Damaged=bad;File.Replace(tmp,path,null);compactedTo[name]=new FileInfo(path).Length;
  }
  void Save(bool waiting){
   string text,more=null,path=Path.Combine(folder,waiting?"recusas-andamento.json":"andamento.json");
   lock(gate){if(!Loaded||!(waiting?dirtyRefusals:dirty))return;if(waiting){dirtyRefusals=false;text=Js().Serialize(new Waiting{V=Schema,Refusals=refusals.Values.ToList()});more=Js().Serialize(funnel.Keep());}else{dirty=false;text=Js().Serialize(new State{V=Schema,Saved=DateTime.UtcNow,Cases=cases.Values.Where(c=>!c.Done).ToList(),Hours=Hours,Counts=Counts,Reports=Reports});}}
   try{Directory.CreateDirectory(folder);Put(path,text,true);if(more!=null)Put(Path.Combine(folder,PostFunnel.File),more,true);}
   catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="gravação falhou: "+e.GetType().Name;lock(gate)if(waiting)dirtyRefusals=true;else dirty=true;}
  }
  // The file is always the old one or the new one, never half of it.
  internal static void Put(string path,string text,bool keep=false){string tmp=path+".tmp";using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){var b=new UTF8Encoding(!keep).GetBytes(text);if(!keep){var mark=new byte[]{0xEF,0xBB,0xBF};f.Write(mark,0,3);}f.Write(b,0,b.Length);f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,keep?path+".bak":null);else File.Move(tmp,path);}
  public void Close(){if(!Loaded)return;Flush();Save(false);Save(true);}
  public void Reported(string name,DateTime end){lock(gate){Reports[name]=end;dirty=true;}}public DateTime? LastReport(string name){lock(gate){DateTime t;return Reports.TryGetValue(name,out t)?t:(DateTime?)null;}}
  // The network was seen now, even without a fact of an operation. It is what the reports call observed time.
  public void Beat(DateTime now){lock(gate)if(now>lastFact)lastFact=now;}

  // ---- Reading what was written. A line cut by a power failure is counted and left out.
  T Read<T>(string name)where T:class{
   foreach(var path in new[]{Path.Combine(folder,name),Path.Combine(folder,name+".bak")}){if(!File.Exists(path))continue;try{var x=Js().Deserialize<T>(File.ReadAllText(path));if(x!=null)return x;}catch(Exception e){if(e is IOException||e is UnauthorizedAccessException)throw;}Damaged++;try{File.Copy(path,path+".ilegivel",true);}catch(IOException){}catch(UnauthorizedAccessException){}}return null;
  }
  IEnumerable<T> Rows<T>(string name)where T:class{
   string path=Path.Combine(folder,name);if(!File.Exists(path))yield break;var js=Js();
   foreach(var line in File.ReadLines(path)){if(line.Length==0)continue;T x=null;try{x=js.Deserialize<T>(line);}catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}if(x==null)Damaged++;else yield return x;}
  }
  static bool Whole(PostCase c){try{return c!=null&&c.Id!=null&&c.Entry!=null&&c.Entry.Traits!=null&&c.Sales!=null&&c.Entry.Price>0&&c.Entry.Spent>0&&(c.Closed.HasValue?c.Sales.Count>0&&c.After!=null:c.After==null)&&c.Asset!=null;}catch(ArgumentException){return false;}}
  static bool Whole(PostRefusal r){try{return r!=null&&r.Id!=null&&r.First!=null&&r.First.Reasons!=null&&r.Trail!=null&&r.Trail.Base>0&&r.Rules!=null&&r.Asset!=null;}catch(ArgumentException){return false;}}
  void Load(){
   lock(gate){
    if(Loaded)return;Directory.CreateDirectory(folder);
    Compact();
    // The newest version of each case. With the same number, the file of the ones in progress has more quotes.
    Action<PostCase> keep=c=>{if(!Whole(c)){Damaged++;return;}PostCase old;if(cases.TryGetValue(c.Id,out old)&&old.Rev>c.Rev)return;c.Entry.Asset=c.Asset;cases[c.Id]=c;};
    foreach(var c in Rows<PostCase>("operacoes.ndjson"))keep(c);var state=Read<State>("andamento.json");if(state!=null){if(state.Cases!=null)foreach(var c in state.Cases)keep(c);Hours=state.Hours??Hours;Counts=state.Counts??Counts;Reports=state.Reports??Reports;}
    var all=new Dictionary<string,PostRefusal>(StringComparer.Ordinal);Action<PostRefusal> hold=r=>{if(!Whole(r)){Damaged++;return;}PostRefusal old;if(all.TryGetValue(r.Id,out old)&&old.Rev>r.Rev)return;r.First.Asset=r.Asset;all[r.Id]=r;};
    foreach(var r in Rows<PostRefusal>("recusas.ndjson"))hold(r);var some=Read<Waiting>("recusas-andamento.json");if(some!=null&&some.Refusals!=null)foreach(var r in some.Refusals)hold(r);
    foreach(var r in all.Values.OrderBy(r=>r.First.At)){string key=r.Asset+"|"+r.First.Cohort;PostRefusal old;if(refusals.TryGetValue(key,out old))Past(old);refusals[key]=r;}
    funnel.Load(Read<PostFunnel.State>(PostFunnel.File));Loaded=true;Rewatch();
   }
  }

  // ---- For the reports and for the other studies: copies, never the live objects
  public PostCase[] Cases(Func<PostCase,bool> want=null){lock(gate)return cases.Values.Where(c=>want==null||want(c)).OrderBy(c=>c.Entry.At).Select(c=>c.Copy()).ToArray();}
  public PostRefusal[] Refusals(Func<PostRefusal,bool> want=null){lock(gate)return past.Concat(refusals.Values).Where(r=>want==null||want(r)).OrderBy(r=>r.First.At).Select(r=>r.Copy()).ToArray();}
  public Dictionary<string,int> HoursNow(){lock(gate)return new Dictionary<string,int>(Hours);}public Dictionary<string,int> CountsNow(){lock(gate)return new Dictionary<string,int>(Counts);}
  // Every quote that was kept of this market in the period. It reads the disk.
  public PostReading[] Path_(AssetKey asset,DateTime from,DateTime to,string position=null){
   var list=new List<PostReading>();string market=asset.ToString(),mark="\"a\":"+new JavaScriptSerializer().Serialize(market);var js=Js();
   for(var day=from.Date;day<=to.Date;day=day.AddDays(1)){
    string path=Path.Combine(folder,"leituras-"+day.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".ndjson");if(!File.Exists(path))continue;
    using(var r=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),Encoding.UTF8)){string line;while((line=r.ReadLine())!=null){
     if(line.IndexOf(mark,StringComparison.Ordinal)<0)continue;Dictionary<string,object> x;try{x=js.DeserializeObject(line) as Dictionary<string,object>;}catch(ArgumentException){continue;}if(x==null)continue;Func<string,string> s=k=>{object v;return x.TryGetValue(k,out v)?v as string:null;};Func<string,double?> n=k=>{object v;return x.TryGetValue(k,out v)&&v!=null?(double?)Convert.ToDouble(v,CultureInfo.InvariantCulture):null;};
     var at=History.Time(s("t"));if(at<from||at>to)continue;string who=s("i");var source=History.Time(s("s")??"");list.Add(new PostReading{At=at,Source=source==DateTime.MinValue?(DateTime?)null:source,Price=n("p"),Liquidity=n("l"),Net=position==null||who==position?n("n"):null,Why=s("w"),From=s("o"),Alert=s("x"),Position=who,Pool=x.ContainsKey("b")?Unpack(x["b"]):null});}}
   }
   return list.OrderBy(r=>r.At).ToArray();
  }
  readonly Dictionary<string,DateTime> asked=new Dictionary<string,DateTime>(StringComparer.Ordinal);
  // A market that did not answer goes to the end of the line, and does not take the place of the others.
  // The markets that need a quote now, the most urgent first: what was sold, then the refused ones that the audit had approved, then the others.
  public AssetKey[] Due(DateTime now,int most){
   lock(gate){
    var wait=new Dictionary<string,Tuple<int,double,AssetKey>>(StringComparer.Ordinal);Action<AssetKey,int,DateTime?,int> add=(a,rank,last,every)=>{string k=a.ToString();DateTime before;if(asked.TryGetValue(k,out before)&&!(last>before))last=before;double late=!last.HasValue?1e9:(now-last.Value).TotalSeconds-every;if(late<0)return;Tuple<int,double,AssetKey> old;if(!wait.TryGetValue(k,out old)||rank<old.Item1)wait[k]=Tuple.Create(rank,late,a);};
    foreach(var c in cases.Values.Where(c=>c.Closed.HasValue&&!c.Done)){bool near=now<c.Entry.At.AddMinutes(Math.Max(60,c.Entry.MaxMinutes)+Spare)||(now-c.Closed.Value).TotalMinutes<=60+Spare;add(c.Asset,near?0:2,c.After.LastAt,near?50:290);}
    foreach(var r in refusals.Values.Where(r=>!r.Trail.Done)){bool near=r.First.Audited==true&&(now-r.First.At).TotalMinutes<=120+Spare;bool soon=r.Trail.Minutes.Any(m=>r.Trail.At(m)==null&&now>=r.First.At.AddMinutes(m)&&now<=r.First.At.AddMinutes(m+PostTrail.Late(m)));add(r.Asset,near?1:soon?2:3,r.Trail.LastAt,near||soon?50:890);}
    var next=wait.Values.OrderBy(x=>x.Item1).ThenByDescending(x=>x.Item2).Take(most).Select(x=>x.Item3).ToArray();foreach(var k in next)asked[k.ToString()]=now;if(asked.Count>4*MostOpen)foreach(var k in asked.Where(x=>(now-x.Value).TotalHours>1).Select(x=>x.Key).ToArray())asked.Remove(k);return next;
   }
  }
 }

 // Where the other studies read. Everything is a copy, and nothing here waits for the network. An empty answer = nothing was recorded, or the record is still being read.
 public static class PostBook {
  static volatile PostStore[] stores=new PostStore[0];internal static void Use(PostStore[] all){stores=all??new PostStore[0];}
  static PostStore Of(string chain){return stores.FirstOrDefault(s=>s.Chain==chain);}
  // Closed positions, by the time of the last sale. cohort null = every cohort, and then the caller keeps them apart.
  public static PostCase[] Cases(string chain,string cohort,DateTime from,DateTime to){var s=Of(chain);return s==null?new PostCase[0]:s.Cases(c=>c.Closed.HasValue&&c.Closed>=from&&c.Closed<to&&(cohort==null||c.Entry.Cohort==cohort));}
  public static PostCase[] Open(string chain){var s=Of(chain);return s==null?new PostCase[0]:s.Cases(c=>!c.Closed.HasValue);}
  public static PostRefusal[] Refusals(string chain,string cohort,DateTime from,DateTime to){var s=Of(chain);return s==null?new PostRefusal[0]:s.Refusals(r=>r.First.At>=from&&r.First.At<to&&(cohort==null||r.First.Cohort==cohort));}
  // From the purchase to the end of the follow-up. It reads the disk: never in the thread of the window. The distance between two readings is the hole.
  public static PostReading[] Path(PostCase c){var s=Of(c.Chain);return s==null?new PostReading[0]:s.Path_(c.Asset,c.Entry.At,c.Closed.HasValue?c.Closed.Value.AddMinutes(1500):DateTime.UtcNow,c.Entry.PositionId);}
  public static PostReading[] Path(PostRefusal r){var s=Of(r.Chain);return s==null?new PostReading[0]:s.Path_(r.Asset,r.First.At,r.First.At.AddMinutes(1500));}
 }
}
