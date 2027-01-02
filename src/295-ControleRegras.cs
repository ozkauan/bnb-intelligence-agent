using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // The control of the entry size: the same candidates of the operational wallet of one network, in the same instant, with the small entry of before. Shadow only.
 // Nothing here sends an order, asks the internet, publishes an operation, or enters a consolidated balance or a base of training.

 // What one size would pay in this market, now. CostOk null = a number is missing, and then it is neither accepted nor refused. Each part is for buying and selling once.
 public sealed class TwinSide {
  public double Entry;public bool? CostOk;public string CostWhy;public double? Network,PoolFee,Impact,Slippage,Tax,RoundTrip; // dollars, and RoundTrip in percent of the entry
 }
 public static class TwinMath {
  static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
  // The gate of cost of the cycle, with the parts. Tax null = the contract was not read yet: the cycle weighs it with zero before the audit, and so does this.
  public static TwinSide Weigh(NetRules r,NetQuote q,double? buyTax,double? sellTax,NetCharge charge,double ageSeconds){
   var s=new TwinSide{Entry=r.Entry};if(charge==null||!charge.Measured||ageSeconds>NetTrader.CostMinutes*60){s.CostWhy="Custo da rede ainda não lido";return s;}
   var b=NetMath.Buy(r.Entry,q,buyTax??0,charge,r.SlipPct);if(!b.Ok){if(b.Why.Contains("cobra mais"))s.CostOk=false;s.CostWhy="Compra sem conta possível: "+b.Why;return s;}
   var x=NetMath.Sell(b.Tokens,q,sellTax??0,charge,r.SlipPct,true,b.Deposit);if(!x.Ok){s.CostWhy="Venda sem conta possível: "+x.Why;return s;}
   s.Network=b.Costs.Network+x.Costs.Network;s.PoolFee=b.Costs.PoolFee+x.Costs.PoolFee;s.Impact=b.Costs.Impact+x.Costs.Impact;s.Slippage=b.Costs.Slippage+x.Costs.Slippage;if(buyTax.HasValue&&sellTax.HasValue)s.Tax=b.Costs.Tax+x.Costs.Tax;
   s.RoundTrip=NetMath.RoundTripPct(r.Entry,q,buyTax??0,sellTax??0,charge,r.SlipPct);s.CostOk=s.RoundTrip<r.Stop;if(s.CostOk==false)s.CostWhy="Custo de ida e volta de "+s.RoundTrip.Value.ToString("0.#",Pt)+"%, maior que o stop de "+r.Stop.ToString("0.#",Pt)+"%";return s;
  }
  // The price of one pool is the same for both sizes. What changes is how far the order moves along it.
  public static string Route(NetQuote q){
   if(q==null)return null;string why;var p=NetMath.Pool(q,false,out why);return q.Key.Dex+(q.Labels!=null&&q.Labels.Length>0?" "+string.Join(" ",q.Labels):"")+", "+(p==null?why:p.Trust==PoolTrust.Read?"profundidade lida na cadeia":p.Trust==PoolTrust.Derived?"profundidade pelos saldos declarados":"profundidade suposta pela liquidez");
  }
 }

 public enum TwinAnswer {Unknown,Refused,Bought}
 // One opportunity: a market that passed the filters of market, from the first evaluation until nobody speaks of it anymore. Both sides saw exactly the same quotes.
 public sealed class TwinCase {
  public int V=1;public string Id,Address,Pair,Dex,Symbol,Route,OpCohort,TwinCohort,Safety="sem laudo";public DateTime From,To;public int Times,Confirmations;public double? Price,Liquidity,GasUsd,CoinUsd;
  public TwinSide OpFirst,TwinFirst,OpLast,TwinLast;public double? OpLeast,OpMost,TwinLeast,TwinMost; // the cheapest and the dearest round trip that was seen
  public bool? OpCost,TwinCost;                 // the cost was accepted at least once. Null = it could never be calculated
  public TwinAnswer Op,Twin;public string[] OpWhy=new string[0],TwinWhy=new string[0];public string OpPosition,TwinPosition;
  // What is only needed while it is open.
  internal bool Armed,Ready;internal string Stop,OwnStop,Late;internal TwinAnswer LateAnswer;internal NetGate[] Gates=new NetGate[0];internal SafetyVerdict Verdict;internal double Heard;
  public string Pairing{get{return Op==TwinAnswer.Bought&&Twin==TwinAnswer.Bought?"ambos":Op==TwinAnswer.Bought?"só a operacional":Twin==TwinAnswer.Bought?"só o controle":Op==TwinAnswer.Unknown||Twin==TwinAnswer.Unknown?"sem resposta":"nenhum";}}
  static bool? Any(bool? had,bool? now){return had==true||now==true?true:had==false||now==false?(bool?)false:null;}
  static double? Least(double? a,double? b){return !a.HasValue?b:!b.HasValue?a:Math.Min(a.Value,b.Value);}static double? Most(double? a,double? b){return !a.HasValue?b:!b.HasValue?a:Math.Max(a.Value,b.Value);}
  internal void Weigh(TwinSide op,TwinSide twin){
   if(OpFirst==null){OpFirst=op;TwinFirst=twin;}OpLast=op;TwinLast=twin;OpCost=Any(OpCost,op.CostOk);TwinCost=Any(TwinCost,twin.CostOk);OpLeast=Least(OpLeast,op.RoundTrip);OpMost=Most(OpMost,op.RoundTrip);TwinLeast=Least(TwinLeast,twin.RoundTrip);TwinMost=Most(TwinMost,twin.RoundTrip);
  }
  static bool Own(NetGate g){return g.Kind==RefusalKind.Cost||g.Kind==RefusalKind.Portfolio;}
  // What each side answered, with the reasons. What was not known is never a refusal, and never an approval.
  internal void Finish(){
   var shared=Gates.Where(g=>!Own(g)).ToArray();var own=Gates.Where(Own).Select(g=>g.Text).ToArray();
   if(Op!=TwinAnswer.Bought)Judge(OpCost,OpLast,own.Length>0?own:Stop==null?new string[0]:new[]{Stop},shared,out Op,out OpWhy);
   if(Twin!=TwinAnswer.Bought){if(Late!=null){Twin=LateAnswer;TwinWhy=new[]{Late};}else Judge(TwinCost,TwinLast,OwnStop==null?new string[0]:new[]{OwnStop},shared,out Twin,out TwinWhy);}
  }
  void Judge(bool? cost,TwinSide side,string[] own,NetGate[] shared,out TwinAnswer a,out string[] why){
   if(cost==false){a=TwinAnswer.Refused;why=new[]{side.CostWhy??"Custo acima do limite"};return;}if(!cost.HasValue){a=TwinAnswer.Unknown;why=new[]{side==null?"Custo desconhecido":side.CostWhy??"Custo desconhecido"};return;}
   if(Verdict!=null&&Verdict.State==SafetyState.Refused){a=TwinAnswer.Refused;why=(Verdict.Reasons??new string[0]).DefaultIfEmpty("Recusado na segurança").ToArray();return;}
   var firm=shared.Where(g=>g.Kind!=RefusalKind.Data).Select(g=>g.Text).ToArray();if(firm.Length>0){a=TwinAnswer.Refused;why=firm;return;}if(own.Length>0){a=TwinAnswer.Refused;why=own;return;}
   a=TwinAnswer.Unknown;why=shared.Length>0?shared.Select(g=>g.Text).ToArray():new[]{Verdict==null?"Custo aceito, sem laudo de segurança. Aqui o controle não consulta por conta própria":"Custo aceito, mas a confirmação não aconteceu"};
  }
 }
 // What one order really paid. Side = operacional or controle. Gap = seconds between the two last prices of the market before a sale: how late it may have been.
 public sealed class TwinOrder {public int V=1;public string Side,Kind,Position,Sale;public DateTime At;public double Usd;public double? Costs,Network,Gap;public static TwinOrder Of(string side,string kind,string position,string sale,DateTime at,double usd,OrderCosts c,double? gap){return new TwinOrder{Side=side,Kind=kind,Position=position,Sale=sale,At=at,Usd=usd,Costs=c==null||!c.Complete?(double?)null:c.Known,Network=c==null?null:c.Network,Gap=gap};}}
 // One wallet since the beginning of the comparison, as the samples saw it.
 public sealed class TwinCurve {
  public double Base,Top,DownPct,MostExposed,ExposedSeconds,Seconds,BusySeconds,StoppedSeconds,Last;
  internal void Begin(double value){Base=Top=Last=value;}
  // part = the money that is in positions, at the price of purchase. The seconds are the ones between two samples, and a pause of the program does not count.
  internal void Add(double? value,double part,bool stopped,double seconds){if(value.HasValue){Last=value.Value;Top=Math.Max(Top,Last);if(Top>0)DownPct=Math.Max(DownPct,(1-Last/Top)*100);}MostExposed=Math.Max(MostExposed,part);Seconds+=seconds;ExposedSeconds+=part*seconds;if(part>0)BusySeconds+=seconds;if(stopped)StoppedSeconds+=seconds;}
  internal double Average{get{return Seconds>0?ExposedSeconds/Seconds:0;}}internal TwinCurve Copy(){return (TwinCurve)MemberwiseClone();}
 }
 public sealed class TwinState {public int V=1;public DateTime Start;public TwinCurve Op=new TwinCurve(),Twin=new TwinCurve();public int Lost,Before;public double OpStart;public string Renewed;internal TwinState Copy(){var s=(TwinState)MemberwiseClone();s.Op=Op.Copy();s.Twin=Twin.Copy();return s;}} // Before = positions that the operational wallet already had

 // Small files of lines. A line cut by a power failure is skipped and counted, never repaired by guessing.
 static class TwinFile {
  public const long Most=50L*1048576;static JavaScriptSerializer Js(){return new JavaScriptSerializer{MaxJsonLength=16777216};}
  public static string Text(object x){return Js().Serialize(x);}public static T Of<T>(string s){return Js().Deserialize<T>(s);}
  public static bool Full(string path){return File.Exists(path)&&new FileInfo(path).Length>=Most;}
  public static void Append(string path,object x){var b=new UTF8Encoding(false).GetBytes(Text(x)+"\n");Directory.CreateDirectory(Path.GetDirectoryName(path));using(var f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){if(f.Length>0){f.Position=f.Length-1;if(f.ReadByte()!='\n')f.WriteByte((byte)'\n');}f.Position=f.Length;f.Write(b,0,b.Length);f.Flush(true);}}
  internal static List<T> Read<T>(string path) where T:class{int bad;return Read<T>(path,out bad);}
  public static List<T> Read<T>(string path,out int bad) where T:class{var all=new List<T>();bad=0;if(!File.Exists(path))return all;using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var r=new StreamReader(f,Encoding.UTF8)){string line;while((line=r.ReadLine())!=null){if(line=="")continue;T x=null;if(line.EndsWith("}",StringComparison.Ordinal))try{x=Of<T>(line);}catch(Exception){}if(x==null)bad++;else all.Add(x);}}return all;}
 }
}
