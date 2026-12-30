using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // For how long an open position had no price that the exits may use, and why. It is measured only with what the program already received: nothing here asks a
 // source, changes a quote or sells. The time always comes from outside, so the same code runs in the program, in the tests and in the simulation.
 // Blind = the exits had nothing to look at. Doubt = there was a price in use, and something says that it may not be the real one. The two are never added together.
 public enum BlindCause {Stopped,Monitor,Paused,NoAnswer,Empty,Frozen,Order,OtherPool,Absent}
 public sealed class FeedState {public bool Paused;public int Failures;public DateTime LastPass;} // LastPass = end of the last pass of the monitor
 public sealed class PricePool {public string Address,Pair,Dex,Symbol;public string[] Wallets=new string[0];public string Key{get{return ObservationResearch.Key(Address,Pair,Dex);}}}
 public sealed class BlindSpell {
  public PricePool Pool;public DateTime LastPrice,From;public DateTime? To;public double? Before,After,ChainPrice;public int ChainReadings;public bool Closed; // Closed = the position left the wallet in the middle
  public readonly Dictionary<BlindCause,double> By=new Dictionary<BlindCause,double>();
  public double Seconds(DateTime now){return Math.Max(0,((To??now)-From).TotalSeconds);}
  // The cause that lasted longest. A spell shorter than one look has none.
  public BlindCause? Cause{get{return By.Count==0?(BlindCause?)null:By.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key).First().Key;}}
 }
 public sealed class DoubtSpell {public PricePool Pool;public string Kind;public DateTime From;public DateTime? To;public double? Used,Other;}
 public sealed class PoolMove {public PricePool Pool;public string Kind,OtherPair,OtherDex;public DateTime At;public double? Price,Liquidity,OtherPrice,OtherLiquidity;}

 // One change of price against the change of liquidity of the same pool. In a pool of the V2 kind the value of what it holds follows the square root of the price.
 // A price that jumps while the liquidity stays is not a trade of that pool. It is a doubt, never a proof: a pool of concentrated liquidity does not follow this rule.
 public enum PriceJump {Unknown,Normal,Supported,Withdrawn,Unsupported,Decimals}
 public static class JumpRule {
  public const double Big=1.5,Floor=1000,Tolerance=.02; // Floor in US$: under it one small trade moves everything
  public static PriceJump Judge(double? p0,double? l0,double? p1,double? l1){
   if(!(p0>0)||!(p1>0)||!(l0>=Floor)||!(l1>=0))return PriceJump.Unknown;double x=Math.Log(p1.Value/p0.Value);if(Math.Abs(x)<Math.Log(Big))return PriceJump.Normal;
   double gap=(l1>0?Math.Log(l1.Value/l0.Value):-99)-x/2,edge=Math.Log(Big);if(Math.Abs(gap)<=edge)return PriceJump.Supported;
   if(gap<0&&l1<l0/Big)return PriceJump.Withdrawn; // less liquidity than the price explains: it left the pool, and the price may be real
   double ten=Math.Log10(p1.Value/p0.Value),k=Math.Round(ten);return k!=0&&Math.Abs(ten-k)<=Tolerance?PriceJump.Decimals:PriceJump.Unsupported;
  }
 }

 // The last samples of each kind, with the median and the slow end. 2048 numbers for each of at most 60 kinds.
 public sealed class LatencyBook {
  public const int Samples=2048,Kinds=60;sealed class Ring {public readonly float[] V=new float[Samples];public int N;public long Total;}
  readonly Dictionary<string,Ring> rings=new Dictionary<string,Ring>(StringComparer.Ordinal);
  public sealed class Row {public string Kind;public long Total;public double? P50,P95,P99,Max;}
  public void Add(string kind,double v){if(v<0||double.IsNaN(v)||double.IsInfinity(v))return;Ring r;if(!rings.TryGetValue(kind,out r)){if(rings.Count>=Kinds)return;rings[kind]=r=new Ring();}r.V[(int)(r.Total++%Samples)]=(float)v;if(r.N<Samples)r.N++;}
  public static Row Of(string kind,IEnumerable<float> samples,long total){var a=samples.ToArray();return new Row{Kind=kind,Total=total,P50=SourceHealth.Percentile(a,.5),P95=SourceHealth.Percentile(a,.95),P99=SourceHealth.Percentile(a,.99),Max=SourceHealth.Percentile(a,1)};}
  public Row Read(string kind){Ring r;return rings.TryGetValue(kind,out r)?Of(kind,r.V.Take(r.N),r.Total):null;}
  public Row[] Rows(){return rings.Keys.OrderBy(x=>x,StringComparer.Ordinal).Select(Read).ToArray();}
 }

 public sealed class PriceWatch {
  // Usable = the limit of ManageExits. Gap = without looking for this long, the program itself was stopped. Old = the slowest renewal measured in real use was 65 s.
  public const string Version="C1";public const int Usable=15,Gap=30,Recent=20,Old=90,Apart=45,Moved=60;public const double Divergence=3;
  public const string DoubtOld="conteúdo antigo",DoubtChain="diferente da BNB Chain",DoubtJump="mudança sem apoio da liquidez",DoubtDecimals="possível erro de casas decimais";
  sealed class Side {public string Pair,Dex;public double? Price,Liquidity;public DateTime Seen,Ahead;}
  sealed class Line {
   public PricePool Pool;public DateTime Since,Price,Content,Row,Empty,Frozen,Refused,Other;public double? Value,Liquidity,Peak,Trades;public BlindSpell Spell;public readonly Dictionary<string,DoubtSpell> Doubts=new Dictionary<string,DoubtSpell>(StringComparer.Ordinal);
   public readonly Dictionary<string,Side> Sides=new Dictionary<string,Side>(StringComparer.OrdinalIgnoreCase);public string MovedTo;public DateTime Apart,JumpAt;public double? JumpFrom;
  }
  readonly Dictionary<string,Line> lines=new Dictionary<string,Line>(StringComparer.OrdinalIgnoreCase);DateTime last;FeedState seen=new FeedState();
  public readonly List<BlindSpell> Ended=new List<BlindSpell>();public readonly List<DoubtSpell> Doubts=new List<DoubtSpell>();public readonly List<PoolMove> Moves=new List<PoolMove>();public readonly LatencyBook Times=new LatencyBook();
  public double Held{get;private set;}public int Count{get{return lines.Count;}}
  public BlindSpell Open(string key){Line l;return lines.TryGetValue(key,out l)?l.Spell:null;}
  public string[] Doubt(string key){Line l;return lines.TryGetValue(key,out l)?l.Doubts.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray():new string[0];}
  // The pools of the open positions now. The ones that left close what was open.
  public void Hold(IEnumerable<PricePool> pools,DateTime now){
   var held=new Dictionary<string,PricePool>(StringComparer.OrdinalIgnoreCase);foreach(var p in pools)held[p.Key]=p;
   foreach(var key in lines.Keys.Where(k=>!held.ContainsKey(k)).ToArray()){var l=lines[key];if(l.Spell!=null){l.Spell.Closed=true;End(l,now,null);}foreach(var k in l.Doubts.Keys.ToArray())Settle(l,k,now);lines.Remove(key);}
   foreach(var p in held){Line l;if(lines.TryGetValue(p.Key,out l))l.Pool.Wallets=l.Spell==null?p.Value.Wallets:l.Pool.Wallets.Union(p.Value.Wallets).ToArray();else lines[p.Key]=new Line{Pool=p.Value,Since=now};}
  }
  // One quote that the engine received. A refused one says that the source answered, and nothing about the price.
  public void Hear(HeardQuote q){
   var t=q.T;foreach(var l in lines.Values){if(!string.Equals(l.Pool.Address,t.Address,StringComparison.OrdinalIgnoreCase))continue;if(ObservationResearch.SamePair(l.Pool.Pair,l.Pool.Dex,t))Own(l,q);else Aside(l,q);}
  }
  static void Aside(Line l,HeardQuote q){
   var t=q.T;if(string.IsNullOrEmpty(t.Pair)||QuoteLedger.Refused(t)||!(q.Price>0))return;Side s;if(!l.Sides.TryGetValue(t.Pair,out s)){if(l.Sides.Count>=8)l.Sides.Remove(l.Sides.OrderBy(x=>x.Value.Seen).First().Key);l.Sides[t.Pair]=s=new Side{Pair=t.Pair,Dex=t.Dex};}
   if(t.Seen<s.Seen)return;s.Seen=t.Seen;s.Price=q.Price;s.Liquidity=q.Liquidity;if(t.Seen>l.Other)l.Other=t.Seen;
  }
  void Own(Line l,HeardQuote q){
   var t=q.T;var at=t.Seen;if(at>l.Row)l.Row=at;if(q.Liquidity<=0){if(at>l.Empty)l.Empty=at;return;}if(QuoteLedger.Refused(t)){if(at>l.Refused)l.Refused=at;return;}if(!(q.Price>0))return;if(t.Frozen){if(at>l.Frozen)l.Frozen=at;return;}if(at<l.Price)return;
   var from=l.Price==DateTime.MinValue?l.Since:l.Price;if(l.Price!=DateTime.MinValue)Times.Add("intervalo entre preços da posição (s)",(at-l.Price).TotalSeconds);
   // Two prices may arrive between two looks. The silence between them is not lost.
   if(l.Spell==null&&(at-from).TotalSeconds>Usable&&l.Price!=DateTime.MinValue)Begin(l);if(l.Spell!=null)End(l,at,q.Price);
   bool changed=!l.Value.HasValue||q.Price!=l.Value||q.Liquidity!=l.Liquidity;
   if(changed){var jump=JumpRule.Judge(l.Value,l.Liquidity,q.Price,q.Liquidity);bool odd=jump==PriceJump.Unsupported||jump==PriceJump.Decimals,open=l.Doubts.ContainsKey(DoubtJump)||l.Doubts.ContainsKey(DoubtDecimals);
    // The doubt ends when the price goes back to where it was, or when the new level is still there after other trades.
    if(open&&(Math.Abs(Math.Log(q.Price.Value/l.JumpFrom.Value))<Math.Log(JumpRule.Big)||!odd&&(at-l.JumpAt).TotalSeconds>=Apart)){Settle(l,DoubtJump,at);Settle(l,DoubtDecimals,at);}else if(odd){if(!open){l.JumpFrom=l.Value;l.JumpAt=at;}Suspect(l,jump==PriceJump.Decimals?DoubtDecimals:DoubtJump,at,q.Price,l.JumpFrom);}}
   var content=t.FirstSeen!=DateTime.MinValue&&t.FirstSeen<at?t.FirstSeen:at;if(changed&&l.Content!=DateTime.MinValue&&content>l.Content)Times.Add("mudança de conteúdo da posição (s)",(content-l.Content).TotalSeconds);if(content>l.Content||changed)l.Content=content;
   l.Price=at;l.Value=q.Price;l.Liquidity=q.Liquidity;l.Trades=q.Buys.HasValue&&q.Sells.HasValue?q.Buys+q.Sells:null;if(q.Liquidity>0&&!(l.Peak>=q.Liquidity))l.Peak=q.Liquidity;
  }
  // A reading of the same pool on BNB Chain, when some study made one. It is another origin, so it says whether the silence was covered.
  public void Chain(string key,double price,DateTime at){
   Line l;if(!lines.TryGetValue(key,out l)||!(price>0))return;if(l.Spell!=null){l.Spell.ChainReadings++;l.Spell.ChainPrice=price;return;}
   // The source is some seconds behind the chain, so only a difference that outlives a renewal of its content is one.
   if(!(l.Value>0)||(at-l.Price).TotalSeconds>Usable)return;if(Math.Abs(price/l.Value.Value-1)*100<Divergence){l.Apart=DateTime.MinValue;Settle(l,DoubtChain,at);return;}
   if(l.Apart==DateTime.MinValue)l.Apart=at;if((at-l.Apart).TotalSeconds>=Apart)Suspect(l,DoubtChain,at,l.Value,price);
  }
  // Once a second. The time since the last look goes to the cause that exists now.
  public void Step(FeedState s,DateTime now){
   double passed=last==DateTime.MinValue||now<last?0:(now-last).TotalSeconds;var before=last;last=now;seen=s;bool stopped=passed>Gap;
   foreach(var l in lines.Values){
    if(!stopped)Held+=Math.Min(passed,Math.Max(0,(now-l.Since).TotalSeconds));var from=l.Price==DateTime.MinValue?l.Since:l.Price;
    if((now-from).TotalSeconds>Usable){
     if(l.Spell==null)Begin(l);var start=before>l.Spell.From?before:l.Spell.From;double lost=Math.Max(0,(now-start).TotalSeconds);var why=stopped?BlindCause.Stopped:Why(l,s,now);Lost(l.Spell,why,lost);
    }
    if(l.Spell==null&&l.Trades>0&&(now-l.Content).TotalSeconds>Old)Suspect(l,DoubtOld,l.Content.AddSeconds(Old),l.Value,null);else Settle(l,DoubtOld,now);
    Look(l,now);
   }
  }
  static void Lost(BlindSpell s,BlindCause why,double seconds){double had;s.By.TryGetValue(why,out had);s.By[why]=had+seconds;}
  static bool Near(DateTime at,DateTime now){return at!=DateTime.MinValue&&(now-at).TotalSeconds<=Recent;}
  static BlindCause Why(Line l,FeedState s,DateTime now){
   if(s.Paused)return BlindCause.Paused;if(s.Failures>0)return BlindCause.NoAnswer;if(!Near(s.LastPass,now))return BlindCause.Monitor;
   if(Near(l.Empty,now))return BlindCause.Empty;if(Near(l.Frozen,now))return BlindCause.Frozen;if(Near(l.Refused,now))return BlindCause.Order;return Near(l.Other,now)?BlindCause.OtherPool:BlindCause.Absent;
  }
  // The market of the token left the pool where the position is, or that pool is no longer answered. The position keeps its own pool: the other price is only written.
  void Look(Line l,DateTime now){
   bool gone=(now-(l.Row==DateTime.MinValue?l.Since:l.Row)).TotalSeconds>=Moved,drained=l.Liquidity>0&&l.Peak>0&&l.Liquidity<=l.Peak*.5;Side best=null;
   foreach(var o in l.Sides.Values){bool ahead=(now-o.Seen).TotalSeconds<=Usable&&(gone||drained&&o.Liquidity>=2*l.Liquidity);if(!ahead){o.Ahead=DateTime.MinValue;continue;}if(o.Ahead==DateTime.MinValue)o.Ahead=now;if((gone||(now-o.Ahead).TotalSeconds>=Moved)&&(best==null||o.Liquidity>best.Liquidity))best=o;}
   if(best==null||best.Pair==l.MovedTo)return;l.MovedTo=best.Pair;Moves.Add(new PoolMove{Pool=l.Pool,Kind=gone?"o pool da entrada sumiu da fonte":"a liquidez passou para outro pool",At=now,OtherPair=best.Pair,OtherDex=best.Dex,Price=l.Value,Liquidity=l.Liquidity,OtherPrice=best.Price,OtherLiquidity=best.Liquidity});
  }
  void Begin(Line l){var price=l.Price==DateTime.MinValue?l.Since:l.Price;l.Spell=new BlindSpell{Pool=l.Pool,LastPrice=l.Price,From=price.AddSeconds(l.Price==DateTime.MinValue?0:Usable),Before=l.Value};}
  // The price came back between two looks: what is missing belongs to the last cause that was seen, or to the program that was stopped.
  void End(Line l,DateTime at,double? price){var start=last>l.Spell.From?last:l.Spell.From;if(at>start)Lost(l.Spell,(at-last).TotalSeconds>Gap?BlindCause.Stopped:Why(l,seen,last),(at-start).TotalSeconds);l.Spell.To=at<l.Spell.From?l.Spell.From:at;l.Spell.After=price;Times.Add("período sem preço (s)",l.Spell.Seconds(at));Ended.Add(l.Spell);l.Spell=null;}
  static void Suspect(Line l,string kind,DateTime at,double? used,double? other){DoubtSpell d;if(!l.Doubts.TryGetValue(kind,out d))l.Doubts[kind]=d=new DoubtSpell{Pool=l.Pool,Kind=kind,From=at};d.Used=used;d.Other=other;}
  void Settle(Line l,string kind,DateTime at){DoubtSpell d;if(!l.Doubts.TryGetValue(kind,out d))return;l.Doubts.Remove(kind);d.To=at<d.From?d.From:at;Doubts.Add(d);}
  public static string Name(BlindCause? c){switch(c){case BlindCause.Stopped:return "programa parado ou computador suspenso";case BlindCause.Monitor:return "monitor atrasado";case BlindCause.Paused:return "fonte em pausa por limite de consultas";case BlindCause.NoAnswer:return "fonte sem resposta válida";case BlindCause.Empty:return "liquidez zerada na fonte";case BlindCause.Frozen:return "cotação congelada";case BlindCause.Order:return "só cotações antigas ou de ordem incerta";case BlindCause.OtherPool:return "só outro pool do token respondeu";case BlindCause.Absent:return "a fonte respondeu sem o pool";default:return "não identificada";}}
 }
}
