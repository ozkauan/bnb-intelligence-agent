using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // ---- What the record says beside each operation: how the liquidity ended, and how many tokens each network found, refused, approved, bought and sold.

 // What is known about a moment after a sale or a refusal. Open = the time to answer did not end yet. Missing = it ended, and the datum does not exist.
 // None of the three says what would have been possible: that is the alternative scenario, and the texts say so.
 public enum OutcomeState {Known,Open,Missing}
 // Proven = the chain was read and the pool had nothing. Suspected = only the quotes say it. Crash = the price fell and nothing points to liquidity taken away. Unseen = there is no reading to say anything.
 public enum DropState {Unseen,None,Crash,Suspected,Proven}

 // How the liquidity of one market ended, by the quotes that were read. It is a fact of the pool, and never the intention of who made the token.
 public sealed class PostDrop {
  public const string Rules="QL1";public const double Gone=.1,Back=.5,Less=.5; // Gone = a tenth of what there was, like in Rejections.Alive
  public int Seen;public DateTime? ProvedAt,SuspectAt,CrashAt,LowAt,FallAt;
  public void See(PostReading r,double price,double? liquidity){
   if(r.From=="cadeia"&&!r.Price.HasValue&&(r.Liquidity==0||r.Why!=null&&r.Why.StartsWith("pool vazio",StringComparison.Ordinal))){Seen++;if(!ProvedAt.HasValue)ProvedAt=r.At;return;}
   if(!r.Liquidity.HasValue&&!r.Price.HasValue)return;Seen++;
   bool fell=r.Price.HasValue&&price>0&&r.Price<=price*Gone;if(!fell)FallAt=null;else if(!FallAt.HasValue)FallAt=r.At;else if(!CrashAt.HasValue)CrashAt=FallAt;
   if(!(liquidity>0)||!r.Liquidity.HasValue)return;double left=r.Liquidity.Value/liquidity.Value;
   if(left>=Back&&r.Price.HasValue){ProvedAt=SuspectAt=null;}
   // In a common pool the sales alone take the liquidity down with the square root of the price. Much less than that is liquidity that left. It is a sign, because other kinds of pool behave in another way.
   bool low=left<=Gone&&(!r.Price.HasValue||!(price>0)||left<Less*Math.Sqrt(r.Price.Value/price));if(!low)LowAt=null;else if(!LowAt.HasValue)LowAt=r.At;else if(!SuspectAt.HasValue)SuspectAt=LowAt;
  }
  public DropState State{get{return ProvedAt.HasValue?DropState.Proven:SuspectAt.HasValue?DropState.Suspected:CrashAt.HasValue?DropState.Crash:Seen>0?DropState.None:DropState.Unseen;}}
  public PostDrop Copy(){return (PostDrop)MemberwiseClone();}
  // While it was open and after it. The engine of BNB Chain only declares an empty pool after two nodes confirm it.
  public static DropState Of(PostCase c){
   if(c.Closed.HasValue&&c.Exit.Drained&&c.Chain==Chains.Bsc)return DropState.Proven;var a=c.Drop==null?DropState.Unseen:c.Drop.State;var b=c.After==null||c.After.Drop==null?DropState.Unseen:c.After.Drop.State;return a>b?a:b;
  }
  public static DropState Of(PostRefusal r){return r.Trail.Drop==null?DropState.Unseen:r.Trail.Drop.State;}
  public static string Name(DropState s){return s==DropState.Proven?"pool vazio, lido na cadeia":s==DropState.Suspected?"suspeita de retirada de liquidez":s==DropState.Crash?"preço caiu 90% ou mais, sem sinal de retirada":s==DropState.None?"sem queda desse tipo":"sem leitura";}
 }

 // A token that a source of the program showed for the first time in the day.
 public sealed class TradeFound {public string Chain,Address;public DateTime At;}

 // How many different tokens passed by each step, by hour of UTC and by cohort. A token counts once a day in each step, in the hour when it got there.
 public sealed class PostFunnel {
  public const string File="funil.json";public const int Found=0,Evaluated=1,Refused=2,Eligible=3,Safety=4,Data=5,Market=6,Cost=7,Portfolio=8,Bought=9,Sales=10,Closed=11,Steps=12,HoursKept=24*120,RulesADay=60;
  public static readonly string[] Names={"encontrados","avaliados","recusados","elegíveis","recusados por segurança","recusados por dado desconhecido","recusados por mercado","recusados por custo","recusados por limite da carteira","compras","vendas","operações fechadas"};
  public sealed class State {public int V;public Dictionary<string,int[]> Hours;public Dictionary<string,int> Rules;public List<string> Seen;}
  // Hours: "yyyyMMddHH|cohort". What was found has no cohort. Rules: "yyyyMMdd|cohort" and the rule in the next line, in tokens of the day.
  public Dictionary<string,int[]> Hours=new Dictionary<string,int[]>(StringComparer.Ordinal);public Dictionary<string,int> Rules=new Dictionary<string,int>(StringComparer.Ordinal);HashSet<string> seen=new HashSet<string>(StringComparer.Ordinal);string newest="";readonly Dictionary<string,int> ruled=new Dictionary<string,int>(StringComparer.Ordinal); // ruled = how many rules each day and cohort already has
  static string Day(DateTime t){return t.ToString("yyyyMMdd",CultureInfo.InvariantCulture);}
  void Add(DateTime at,string cohort,int step){string k=at.ToString("yyyyMMddHH",CultureInfo.InvariantCulture)+"|"+cohort;int[] n;if(!Hours.TryGetValue(k,out n)){Hours[k]=n=new int[Steps];if(Hours.Count>HoursKept*4||string.CompareOrdinal(Day(at),newest)>0)Forget(at);}n[step]++;}
  bool First(DateTime at,string cohort,string what,string address){return seen.Add(Day(at)+"|"+cohort+"|"+what+"|"+address);}
  void Once(DateTime at,string cohort,int step,string address){if(First(at,cohort,step.ToString(CultureInfo.InvariantCulture),address))Add(at,cohort,step);}
  // The names of the tokens stay for two days, and the counts for 120.
  void Forget(DateTime now){
   string today=Day(now);if(string.CompareOrdinal(today,newest)>0)newest=today;string names=Day(now.AddDays(-1)),old=Day(now.AddHours(-HoursKept));seen.RemoveWhere(x=>string.CompareOrdinal(x,0,names,0,8)<0);
   foreach(var k in Hours.Keys.Where(k=>string.CompareOrdinal(k,0,old,0,8)<0).ToArray())Hours.Remove(k);foreach(var k in Rules.Keys.Where(k=>string.CompareOrdinal(k,0,old,0,8)<0).ToArray())Rules.Remove(k);foreach(var k in ruled.Keys.Where(k=>string.CompareOrdinal(k,0,names,0,8)<0).ToArray())ruled.Remove(k);
  }
  public void Take(TradeFound f){Once(f.At,"",Found,f.Address);}
  public void Take(TradeEntry e){string a=e.Asset.Address;Once(e.At,e.Cohort,Evaluated,a);Once(e.At,e.Cohort,Eligible,a);Add(e.At,e.Cohort,Bought);}
  public void Sold(PostCase c,TradeSale s){Add(s.At,c.Entry.Cohort,Sales);if(s.Final)Add(s.At,c.Entry.Cohort,Closed);}
  // Eligible = the contract was approved and no rule of the market, of the cost or of safety refused it. What stopped it was the room in the wallet.
  public void Take(TradeRefusal r){
   string a=r.Asset.Address;Once(r.At,r.Cohort,Evaluated,a);Once(r.At,r.Cohort,Refused,a);if(r.Audited==true&&r.Reasons.All(z=>z.Kind==RefusalKind.Portfolio))Once(r.At,r.Cohort,Eligible,a);foreach(var k in r.Reasons.Select(z=>z.Kind).Distinct())Once(r.At,r.Cohort,Safety+(int)k,a);
   foreach(var rule in r.Reasons.Select(z=>z.Key).Distinct()){string group=Day(r.At)+"|"+r.Cohort,k=group+"\n"+rule;int n,kinds;if(!Rules.TryGetValue(k,out n)){ruled.TryGetValue(group,out kinds);if(kinds>=RulesADay)continue;ruled[group]=kinds+1;}if(First(r.At,r.Cohort,"r "+rule,a))Rules[k]=n+1;}
  }
  // The sum of the hours of a period. The tokens of two days are counted in both, and the texts say so.
  public int[] Sum(string cohort,DateTime from,DateTime to){
   var all=new int[Steps];string a=from.ToString("yyyyMMddHH",CultureInfo.InvariantCulture),b=to.ToString("yyyyMMddHH",CultureInfo.InvariantCulture);foreach(var h in Hours){if(h.Key.Substring(11)!=cohort||string.CompareOrdinal(h.Key,0,a,0,10)<0||string.CompareOrdinal(h.Key,0,b,0,10)>=0)continue;for(int i=0;i<Steps&&i<h.Value.Length;i++)all[i]+=h.Value[i];}return all;
  }
  public int[] Sum(string cohort){return Sum(cohort,DateTime.MinValue.AddYears(1),DateTime.MaxValue.AddYears(-1));}
  public KeyValuePair<string,int>[] Reasons(string cohort,int most){return Rules.Where(r=>{int end=r.Key.IndexOf('\n');return end>=9&&r.Key.Substring(9,end-9)==cohort;}).GroupBy(r=>r.Key.Substring(r.Key.IndexOf('\n')+1)).Select(g=>new KeyValuePair<string,int>(g.Key,g.Sum(x=>x.Value))).OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).Take(most).ToArray();}
  public State Keep(){return new State{V=1,Hours=Hours,Rules=Rules,Seen=seen.ToList()};}
  public void Load(State s){if(s==null)return;if(s.Hours!=null)foreach(var h in s.Hours.Where(h=>h.Value!=null&&h.Key.Length>10&&h.Key[10]=='|')){var n=new int[Steps];Array.Copy(h.Value,n,Math.Min(Steps,h.Value.Length));Hours[h.Key]=n;}if(s.Rules!=null)foreach(var r in s.Rules){int end=r.Key.IndexOf('\n');if(end<9)continue;Rules[r.Key]=r.Value;string g=r.Key.Substring(0,end);int kinds;ruled.TryGetValue(g,out kinds);ruled[g]=kinds+1;}if(s.Seen!=null)foreach(var x in s.Seen.Where(x=>x!=null&&x.Length>8))seen.Add(x);newest=Hours.Keys.Select(k=>k.Substring(0,8)).OrderByDescending(k=>k,StringComparer.Ordinal).FirstOrDefault()??"";}
  public PostFunnel Copy(){var c=new PostFunnel{newest=newest};foreach(var h in Hours)c.Hours[h.Key]=(int[])h.Value.Clone();foreach(var r in Rules)c.Rules[r.Key]=r.Value;return c;}
 }
}
