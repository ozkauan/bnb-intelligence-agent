using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // What the price did until one horizon. Everything here is later than the sample. Null = not measured.
 public sealed class LearnHorizon {
  // State: Observed = a quote inside the window and no hole on the way. Partial = a quote, with a hole: the highest and the lowest are limits, not facts.
  // Unknown = no usable quote in the window. The numbers of the way stay, because they were seen, and Why says what was missing.
  public const string Observed="observado",Partial="parcial",Unknown="desconhecido";
  public string State,Why,Exit,Collapse;public double? Gross,Net,Ceiling,Max,MaxMin,Min,MinMin,Liquidity,LiquidityPct,LowLiquidityPct,CollapseMin,AtMin;public int Readings;public double LongestGap;public bool Extreme,Quiet;
  // An extreme price that was seen at the time of the horizon: how much, when, and when a second reading agreed with it. Without the last one it is not a result.
  public double? Suspect,SuspectMin,ConfirmMin,CollapseKnown;
  public LearnHorizon Copy(){return (LearnHorizon)MemberwiseClone();}
 }
 // Follows one sample until two hours after it, only with quotes that the program receives anyway. It asks nothing.
 public sealed class LearnTrack {
  public const int GapSeconds=Rejections.GapSeconds,EndMinutes=125,ConfirmMinutes=5;public const double Collapsed=Rejections.Alive;
  public string Id,CA,Pair,Dex;public DateTime Started,Last;public double Price;public double? Liquidity,Quantity,FreeQuantity,SellTax;public LearnCosts Costs;public bool Blocked;
  public int Readings,Refused,Absent,LowReads;public double LongestGap;public double? Max,Min,LowLiquidity;public DateTime? MaxAt,MinAt,LowFirst,LowLast,CollapsedAt,CollapseKnown,ChainAt,AlertAt,WildFirst;public double WildGross;public bool Extreme;
  public Dictionary<string,LearnHorizon> Horizons=new Dictionary<string,LearnHorizon>();
  public Dictionary<string,LearnHorizon> Waiting=new Dictionary<string,LearnHorizon>(); // horizons whose only price is extreme and that no second reading confirmed yet
  public static int Window(int h){return h<=15?2:5;}
  static double End(string k){int h=int.Parse(k,CultureInfo.InvariantCulture);return h+Window(h);} // minute in which the window of the horizon ends
  static string K(int h){return h.ToString(CultureInfo.InvariantCulture);}
  public string Key{get{return ObservationResearch.Key(CA,Pair,Dex);}}
  public bool Complete{get{return Horizons.Count==ShadowStudy.Horizons.Length;}}
  public static LearnTrack Start(string id,Token t,DateTime moment,LearnCosts c){return Start(id,t,moment,c,t.EffectiveBuyTax,t.EffectiveSellTax,Rejections.Alerted(t));}
  public static LearnTrack Start(string id,Token t,DateTime moment,LearnCosts c,double? buy,double? sell,bool blocked){
   var a=new LearnTrack{Id=id,CA=t.Address,Pair=t.Pair,Dex=t.Dex,Started=moment,Last=moment,Price=t.Price.Value,Liquidity=t.Liquidity,Costs=c,Blocked=blocked,SellTax=sell};
   if(ObservationResearch.Positive(t.Liquidity)&&c!=null&&c.Amount>0){
    double free=PaperMath.Buy(c.Amount,c.Gas,c.Fee,c.Slip,0,t.Liquidity);if(free>0)a.FreeQuantity=free/a.Price;
    // An unknown tax gives no net result. The ceiling, with no tax at all, is kept apart and never replaces it.
    if(buy>=0&&buy<100&&sell>=0&&sell<100){double net=PaperMath.Buy(c.Amount,c.Gas,c.Fee,c.Slip,buy,t.Liquidity);if(net>0)a.Quantity=net/a.Price;}
   }return a;
  }
  double? Result(double? quantity,double? tax,Token t){return quantity.HasValue&&tax.HasValue&&t.Liquidity>0?(double?)((PaperMath.Sell(quantity.Value*t.Price.Value,Costs.Gas,Costs.Fee,Costs.Slip,tax,t.Liquidity,false)/Costs.Amount-1)*100):null;}
  bool Mine(Token t){return t!=null&&string.Equals(CA,t.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(Pair,Dex,t);}
  // The pool is without liquidity now: two readings or more, 10 seconds apart, and none since then that showed it back. CollapsedAt is only the memory of the first time.
  bool Drained{get{return LowReads>1&&(LowLast.Value-LowFirst.Value).TotalSeconds>=Rejections.ConfirmSeconds;}}
  public DateTime Ends{get{return Started.AddMinutes(EndMinutes);}} // the last instant of which this sample may know something
  public bool Within(DateTime at){return !Complete&&at>Started&&at<=Ends;}
  double Minutes(DateTime at){return Math.Round((at-Started).TotalMinutes,2);}
  static double? Round(double? v){return v.HasValue?(double?)Math.Round(v.Value,3):null;}
  // One quote that was already judged. It must be newer than the sample and than the previous one, so nothing from before the sample or out of order counts.
  // empty = the source answered and the pool has no liquidity: it says something about the exit and nothing about the price.
  public bool See(Token t,bool empty,DateTime now){
   if(!Mine(t)||!Within(t.Seen)||t.Seen<=Last||t.Seen>now||now-t.Seen>TimeSpan.FromSeconds(60))return false;
   Tick(t.Seen); // a horizon whose window ended before this quote closes without it
   LongestGap=Math.Max(LongestGap,(t.Seen-Last).TotalSeconds);Last=t.Seen;Readings++;bool low=false;double? liquidity=empty?0:t.Liquidity;
   if(liquidity>=0){
    LowLiquidity=Math.Min(LowLiquidity??double.MaxValue,liquidity.Value);
    if(Liquidity>0&&liquidity<=Liquidity*Collapsed){if(!LowFirst.HasValue)LowFirst=t.Seen;low=true;LowReads++;LowLast=t.Seen;if(!CollapsedAt.HasValue&&Drained){CollapsedAt=LowFirst;CollapseKnown=t.Seen;}}
    else{LowReads=0;LowFirst=LowLast=null;}
   }
   double? gross=!empty&&t.Price>0?(double?)((t.Price.Value/Price-1)*100):null;if(gross.HasValue&&(double.IsNaN(gross.Value)||double.IsInfinity(gross.Value)))gross=null;
   // One reading with a price ten times higher, or almost zero, may be a defect of the source. It is only a suspicion until a second reading, 10 seconds later or
   // more, is on the same side (going up, with at most twice the difference), or until the pool is empty in this reading and in an earlier one. A pool that was empty once and came back confirms nothing. Leaving the confirmed ones out would hide the best and the worst cases.
   bool gone=low&&Drained,wild=Wild(gross),sure=true;if(wild){Extreme=true;if(!WildFirst.HasValue||!Agree(WildGross,gross.Value)){WildFirst=t.Seen;WildGross=gross.Value;}sure=(t.Seen-WildFirst.Value).TotalSeconds>=Rejections.ConfirmSeconds||gross<0&&gone;}
   var denied=new Dictionary<string,LearnHorizon>();foreach(var k in Waiting.Keys.ToArray()){
    // The empty pool speaks about this fall only if it began to be empty before it, or up to 5 minutes later.
    var x=Waiting[k];bool dry=x.Gross<0&&gone&&(LowFirst.Value-Started).TotalMinutes-x.SuspectMin<=ConfirmMinutes;if(!gross.HasValue&&!dry)continue; // no price: nothing for or against
    if(!gross.HasValue||Agree(x.Gross.Value,gross.Value)){if(dry||(t.Seen-Started).TotalMinutes-x.SuspectMin>=Rejections.ConfirmSeconds/60.0)Settle(k,x,t.Seen,dry);continue;}
    // The next price denies it. Inside the window of the horizon that price is the result; after it there is none.
    Waiting.Remove(k);if((t.Seen-Started).TotalMinutes>End(k))Horizons[k]=Denied(x,"preço extremo desmentido pela leitura seguinte");else denied[k]=x;
   }
   if(wild&&sure)Extend(WildGross,WildFirst.Value);if(gross.HasValue&&!wild)WildFirst=null;if(gross.HasValue&&sure)Extend(gross.Value,t.Seen);
   foreach(int h in ShadowStudy.Horizons)if(!Horizons.ContainsKey(K(h))&&!Waiting.ContainsKey(K(h))&&t.Seen>=Started.AddMinutes(h)&&t.Seen<=Started.AddMinutes(h+Window(h))){
    var x=Measure(gross.HasValue?t:null,gross,liquidity,null);LearnHorizon was;if(denied.TryGetValue(K(h),out was)){x.Suspect=was.Suspect;x.SuspectMin=was.SuspectMin;}
    if(wild){x.Suspect=Round(WildGross);x.SuspectMin=(WildFirst.Value-Started).TotalMinutes;if(!sure){Waiting[K(h)]=x;continue;}x.ConfirmMin=Minutes(t.Seen);}Horizons[K(h)]=x;}
   return true;
  }
  static bool Wild(double? gross){return gross<=-99||gross>=900;}
  // A second price does not need to be the same: up to twice the difference when it goes up, and any loss of 90% or more when it falls.
  static bool Agree(double a,double b){if(a<0)return b<=-90;double r=(100+a)/(100+b);return r>=.5&&r<=2;}
  void Extend(double gross,DateTime at){if(!Max.HasValue||gross>Max){Max=gross;MaxAt=at;}if(!Min.HasValue||gross<Min){Min=gross;MinAt=at;}}
  // The value is the one of the first reading, which is the nearest to the horizon. The second one only says that it was true, and when that was known.
  // It may come until the end of the following, or the pools that nobody quotes again after the fall would vanish; more than 5 minutes later the result is only partial.
  // dry = the pool is empty now. The first collapse stays written as a fact of the way, also when the pool came back and this fall was confirmed by another price.
  void Settle(string k,LearnHorizon x,DateTime at,bool dry){
   Waiting.Remove(k);x=x.Copy();x.ConfirmMin=Minutes(at);if(x.ConfirmMin-x.SuspectMin>ConfirmMinutes){x.State=LearnHorizon.Partial;x.Why="preço extremo confirmado só "+Math.Round(x.ConfirmMin.Value-x.SuspectMin.Value)+" min depois";}if(!x.Max.HasValue||x.Gross>x.Max){x.Max=x.Gross;x.MaxMin=Round(x.SuspectMin);}if(!x.Min.HasValue||x.Gross<x.Min){x.Min=x.Gross;x.MinMin=Round(x.SuspectMin);}
   if(CollapsedAt.HasValue&&Minutes(CollapsedAt.Value)<=x.SuspectMin){x.Collapse=Inferred;x.CollapseMin=Minutes(CollapsedAt.Value);x.CollapseKnown=Minutes(CollapseKnown.Value);if(dry&&Minutes(LowFirst.Value)<=Math.Round(x.SuspectMin.Value,2))x.Exit=NoPool;}Horizons[k]=x;Extend(x.Gross.Value,Started.AddMinutes(x.SuspectMin.Value));
  }
  // The price does not enter as a result, but what was seen stays written.
  static LearnHorizon Denied(LearnHorizon x,string why){x=x.Copy();x.State=LearnHorizon.Unknown;x.Why=why;x.Gross=x.Net=x.Ceiling=null;if(x.Exit==Possible)x.Exit="desconhecida";return x;}
  // Closes the horizons whose window passed. why = something that ended the measuring for all of them, like a jump of the clock.
  public bool Tick(DateTime now,string why=null,bool all=true){
   bool any=false;foreach(var k in Waiting.Keys.ToArray()){var x=Waiting[k];bool over=now>Ends;if(over||why!=null&&all){Waiting.Remove(k);Horizons[k]=Denied(x,"preço extremo sem confirmação"+(why==null?"":": "+why));any=true;}}
   foreach(int h in ShadowStudy.Horizons)if(!Horizons.ContainsKey(K(h))&&!Waiting.ContainsKey(K(h))&&(why!=null&&all||now>Started.AddMinutes(h+Window(h)))){Horizons[K(h)]=Measure(null,null,null,why??Missing());any=true;}return any;
  }
  // The program was closed or stopped: a window that passed in the meantime has no reading, and that is the reason.
  public void Resume(DateTime now){Tick(now,"o programa estava fechado",false);}
  string Missing(){return Drained?"pool sem liquidez":Refused>0?"só cotações recusadas, antigas ou congeladas":Absent>0?"a fonte respondeu sem o par":Readings==0?"nenhuma cotação depois da amostra":"fora do acompanhamento na janela";}
  // Inferred = from the liquidity that the source tells, in two readings. It is not a proof on chain that somebody took the liquidity away.
  public const string Inferred="inferido";internal const string NoPool="improvável: pool sem liquidez",Possible="estimada possível";
  LearnHorizon Measure(Token t,double? gross,double? liquidity,string why){
   var x=new LearnHorizon{Readings=Readings,LongestGap=Math.Round(LongestGap),Max=Round(Max),Min=Round(Min),MaxMin=MaxAt.HasValue?(double?)Minutes(MaxAt.Value):null,MinMin=MinAt.HasValue?(double?)Minutes(MinAt.Value):null,LowLiquidityPct=Liquidity>0?Round(LowLiquidity/Liquidity*100):null,Extreme=Extreme};
   bool seen=liquidity.HasValue||t!=null;if(seen)x.AtMin=Minutes(Last);if(liquidity.HasValue){x.Liquidity=Math.Round(liquidity.Value,2);x.LiquidityPct=Liquidity>0?Round(liquidity/Liquidity*100):null;}
   if(t!=null){x.Gross=Round(gross);x.Quiet=!(t.Volume>0)||!(t.Buys+t.Sells>0);if(!x.Quiet){x.Net=Round(Result(Quantity,SellTax,t));x.Ceiling=Round(Result(FreeQuantity,0,t));}}
   if(t==null){x.State=LearnHorizon.Unknown;x.Why=why??"o pool respondeu sem liquidez";}else if(LongestGap>GapSeconds){x.State=LearnHorizon.Partial;x.Why="intervalo de "+Math.Round(LongestGap)+" s sem preço";}else x.State=LearnHorizon.Observed;
   // A collapse that was not seen is only "not seen" when the whole way was followed.
   x.Collapse=CollapsedAt.HasValue?Inferred:LowReads>0?"suspeita":x.State==LearnHorizon.Observed?"não visto":"desconhecido";if(CollapsedAt.HasValue){x.CollapseMin=Minutes(CollapsedAt.Value);x.CollapseKnown=Minutes(CollapseKnown.Value);}
   // An estimate, never a proof of sale: nobody sent an order.
   x.Exit=Drained?NoPool:AlertAt.HasValue||Blocked?"improvável: alerta no contrato":t==null||x.Quiet?"desconhecida":!Quantity.HasValue?"desconhecida: imposto não verificado":Possible;return x;
  }
  public Dictionary<string,object> Data(){
   var all=new Dictionary<string,object>();foreach(int h in ShadowStudy.Horizons){LearnHorizon x;if(!Horizons.TryGetValue(K(h),out x))continue;var d=new Dictionary<string,object>();Action<string,object> put=(k,v)=>{if(v!=null)d[k]=v;};
    put("estado",x.State);put("motivo",x.Why);put("bruto",x.Gross);put("liquido",x.Net);put("liquido_teto",x.Ceiling);put("max",x.Max);put("max_min",x.MaxMin);put("min",x.Min);put("min_min",x.MinMin);put("liquidez",x.Liquidity);put("liquidez_pct",x.LiquidityPct);put("liquidez_min_pct",x.LowLiquidityPct);put("saida",x.Exit);put("colapso",x.Collapse);put("colapso_min",x.CollapseMin);put("colapso_confirmado_min",x.CollapseKnown);put("suspeita_bruto",x.Suspect);put("suspeita_min",Round(x.SuspectMin));put("confirmado_min",x.ConfirmMin);put("lido_min",x.AtMin);put("leituras",x.Readings);put("maior_intervalo_s",x.LongestGap);if(x.Extreme)d["extremo"]=true;if(x.Quiet)d["sem_negocios"]=true;all[K(h)]=d;}
   return new Dictionary<string,object>{{"esquema",LearnSchema.Version},{"amostra",Id},{"amostra_utc",History.Text(Started)},{"alerta_min",AlertAt.HasValue?(object)Minutes(AlertAt.Value):null},{"colapso_cadeia",ChainAt.HasValue?"comprovado":null},{"colapso_cadeia_min",ChainAt.HasValue?(object)Minutes(ChainAt.Value):null},{"cotacoes_recusadas",Refused},{"respostas_sem_o_par",Absent},{"horizontes",all}};
  }
  public LearnTrack Copy(){var a=(LearnTrack)MemberwiseClone();a.Horizons=new Dictionary<string,LearnHorizon>(Horizons);a.Waiting=new Dictionary<string,LearnHorizon>(Waiting);return a;}
 }
}
