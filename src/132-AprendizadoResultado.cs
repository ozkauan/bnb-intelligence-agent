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
 }
 // Follows one sample until two hours after it, only with quotes that the program receives anyway. It asks nothing.
 public sealed class LearnTrack {
  public const int GapSeconds=Rejections.GapSeconds,EndMinutes=125;public const double Collapsed=Rejections.Alive;
  public string Id,CA,Pair,Dex;public DateTime Started,Last;public double Price;public double? Liquidity,Quantity,FreeQuantity,SellTax;public LearnCosts Costs;public bool Blocked;
  public int Readings,Refused,Absent,LowReads;public double LongestGap;public double? Max,Min,LowLiquidity;public DateTime? MaxAt,MinAt,LowFirst,LowLast,CollapsedAt,AlertAt,WildFirst;public bool Extreme,WildUp;
  public Dictionary<string,LearnHorizon> Horizons=new Dictionary<string,LearnHorizon>();
  public static int Window(int h){return h<=15?2:5;}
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
  double Minutes(DateTime at){return Math.Round((at-Started).TotalMinutes,2);}
  static double? Round(double? v){return v.HasValue?(double?)Math.Round(v.Value,3):null;}
  // One quote that was already judged. It must be newer than the sample and than the previous one, so nothing from before the sample or out of order counts.
  // empty = the source answered and the pool has no liquidity: it says something about the exit and nothing about the price.
  public bool See(Token t,bool empty,DateTime now){
   if(Complete||!Mine(t)||t.Seen<=Started||t.Seen<=Last||t.Seen>now||now-t.Seen>TimeSpan.FromSeconds(60))return false;
   LongestGap=Math.Max(LongestGap,(t.Seen-Last).TotalSeconds);Last=t.Seen;Readings++;double? liquidity=empty?0:t.Liquidity;
   if(liquidity>=0){
    LowLiquidity=Math.Min(LowLiquidity??double.MaxValue,liquidity.Value);
    if(Liquidity>0&&liquidity<=Liquidity*Collapsed){if(!LowFirst.HasValue)LowFirst=t.Seen;LowReads++;LowLast=t.Seen;if(!CollapsedAt.HasValue&&LowReads>1&&(LowLast.Value-LowFirst.Value).TotalSeconds>=Rejections.ConfirmSeconds)CollapsedAt=LowFirst;}
    else if(!CollapsedAt.HasValue){LowReads=0;LowFirst=LowLast=null;}
   }
   double? gross=!empty&&t.Price>0?(double?)((t.Price.Value/Price-1)*100):null;if(gross.HasValue&&(double.IsNaN(gross.Value)||double.IsInfinity(gross.Value)))gross=null;
   // One reading with a price ten times higher, or almost zero, may be a defect of the source: it is marked and waits. A second one on the same side, or the
   // liquidity gone together with the price, makes it a fact. Leaving it out for good would hide exactly the best and the worst cases.
   bool wild=gross<=-99||gross>=900;if(wild){Extreme=true;bool up=gross>0;if(!WildFirst.HasValue||WildUp!=up){WildFirst=t.Seen;WildUp=up;}if((t.Seen-WildFirst.Value).TotalSeconds>=Rejections.ConfirmSeconds||!up&&Liquidity>0&&liquidity<=Liquidity*Collapsed)wild=false;}else if(gross.HasValue)WildFirst=null;
   if(gross.HasValue&&!wild){if(!Max.HasValue||gross>Max){Max=gross;MaxAt=t.Seen;}if(!Min.HasValue||gross<Min){Min=gross;MinAt=t.Seen;}}
   foreach(int h in ShadowStudy.Horizons)if(!Horizons.ContainsKey(K(h))&&t.Seen>=Started.AddMinutes(h)&&t.Seen<=Started.AddMinutes(h+Window(h)))Close(h,gross.HasValue?t:null,gross,liquidity,wild,null);
   return true;
  }
  // Closes the horizons whose window passed. why = something that ended the measuring for all of them, like a jump of the clock.
  public bool Tick(DateTime now,string why=null,bool all=true){
   bool any=false;foreach(int h in ShadowStudy.Horizons)if(!Horizons.ContainsKey(K(h))&&(why!=null&&all||now>Started.AddMinutes(h+Window(h)))){Close(h,null,null,null,false,why??Missing());any=true;}return any;
  }
  // The program was closed or stopped: a window that passed in the meantime has no reading, and that is the reason.
  public void Resume(DateTime now){Tick(now,"o programa estava fechado",false);}
  string Missing(){return CollapsedAt.HasValue?"pool sem liquidez":Refused>0?"só cotações recusadas, antigas ou congeladas":Absent>0?"a fonte respondeu sem o par":Readings==0?"nenhuma cotação depois da amostra":"fora do acompanhamento na janela";}
  void Close(int h,Token t,double? gross,double? liquidity,bool wild,string why){
   var x=new LearnHorizon{Readings=Readings,LongestGap=Math.Round(LongestGap),Max=Round(Max),Min=Round(Min),MaxMin=MaxAt.HasValue?(double?)Minutes(MaxAt.Value):null,MinMin=MinAt.HasValue?(double?)Minutes(MinAt.Value):null,LowLiquidityPct=Liquidity>0?Round(LowLiquidity/Liquidity*100):null,Extreme=Extreme};
   bool seen=liquidity.HasValue||t!=null;if(seen)x.AtMin=Minutes(Last);if(liquidity.HasValue){x.Liquidity=Math.Round(liquidity.Value,2);x.LiquidityPct=Liquidity>0?Round(liquidity/Liquidity*100):null;}
   if(t!=null){x.Gross=Round(gross);x.Quiet=!(t.Volume>0)||!(t.Buys+t.Sells>0);if(!wild&&!x.Quiet){x.Net=Round(Result(Quantity,SellTax,t));x.Ceiling=Round(Result(FreeQuantity,0,t));}}
   if(t==null){x.State=LearnHorizon.Unknown;x.Why=why??"o pool respondeu sem liquidez";}else if(LongestGap>GapSeconds){x.State=LearnHorizon.Partial;x.Why="intervalo de "+Math.Round(LongestGap)+" s sem preço";}else x.State=LearnHorizon.Observed;
   // A collapse that was not seen is only "not seen" when the whole way was followed.
   x.Collapse=CollapsedAt.HasValue?"sim":LowReads>0?"suspeita":x.State==LearnHorizon.Observed?"não visto":"desconhecido";if(CollapsedAt.HasValue)x.CollapseMin=Minutes(CollapsedAt.Value);
   // An estimate, never a proof of sale: nobody sent an order.
   x.Exit=CollapsedAt.HasValue&&!(liquidity>Liquidity*Collapsed)?"improvável: pool sem liquidez":AlertAt.HasValue||Blocked?"improvável: alerta no contrato":t==null||wild||x.Quiet?"desconhecida":!Quantity.HasValue?"desconhecida: imposto não verificado":"estimada possível";
   Horizons[K(h)]=x;
  }
  public Dictionary<string,object> Data(){
   var all=new Dictionary<string,object>();foreach(int h in ShadowStudy.Horizons){LearnHorizon x;if(!Horizons.TryGetValue(K(h),out x))continue;var d=new Dictionary<string,object>();Action<string,object> put=(k,v)=>{if(v!=null)d[k]=v;};
    put("estado",x.State);put("motivo",x.Why);put("bruto",x.Gross);put("liquido",x.Net);put("liquido_teto",x.Ceiling);put("max",x.Max);put("max_min",x.MaxMin);put("min",x.Min);put("min_min",x.MinMin);put("liquidez",x.Liquidity);put("liquidez_pct",x.LiquidityPct);put("liquidez_min_pct",x.LowLiquidityPct);put("saida",x.Exit);put("colapso",x.Collapse);put("colapso_min",x.CollapseMin);put("lido_min",x.AtMin);put("leituras",x.Readings);put("maior_intervalo_s",x.LongestGap);if(x.Extreme)d["extremo"]=true;if(x.Quiet)d["sem_negocios"]=true;all[K(h)]=d;}
   return new Dictionary<string,object>{{"esquema",LearnSchema.Version},{"amostra",Id},{"amostra_utc",History.Text(Started)},{"alerta_min",AlertAt.HasValue?(object)Minutes(AlertAt.Value):null},{"cotacoes_recusadas",Refused},{"respostas_sem_o_par",Absent},{"horizontes",all}};
  }
  public LearnTrack Copy(){var a=(LearnTrack)MemberwiseClone();a.Horizons=new Dictionary<string,LearnHorizon>(Horizons);return a;}
 }
}
