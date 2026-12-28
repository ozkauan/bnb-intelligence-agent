using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 public enum SizeState {Meets,Fails,Unknown}
 public sealed class SizeCheck {public string Name,Value,Need;public SizeState State;}
 // One hypothetical size over the positions already closed: same moments, same prices, only the costs change.
 // A different size would also change the exits, because the stop looks at the net result. That belongs to a replay; this is only a cost estimate.
 public sealed class SizeRow {public double Amount;public int N;public double? CostPct,ImpactPct,WorstExitImpact,EasyExitPct,Return;public bool Fits;public List<SizeCheck> Checks=new List<SizeCheck>();public string Reading;}
 // Would it be reasonable to test larger simulated entries? It only answers. The amount of the agent is never read as something to change.
 public sealed class SizeReadiness {
  public static readonly double[] Sizes={5,10,15,25,50};public const int Contracts=60,Days=7;public const double ExitImpact=2,ExitShare=95,DataShare=90;
  public double Current;public List<SizeCheck> Common=new List<SizeCheck>();public List<SizeRow> Rows=new List<SizeRow>();public string Verdict;public int Positions;
  static SizeCheck Check(string name,string value,string need,bool? ok){return new SizeCheck{Name=name,Value=value,Need=need,State=!ok.HasValue?SizeState.Unknown:ok.Value?SizeState.Meets:SizeState.Fails};}
  // Positions of other cohorts, which never enter. watch = the time really watched in the active cohort, null when it was not recorded.
  public double? ValidHours;public string Cohort="";public int Elsewhere;
  // closed = positions of one wallet and of the active cohort. capital = money of the wallet at the start. exposure and drawdown = the limits already configured.
  public static SizeReadiness Of(EvoItem[] closed,double current,double capital,double exposure,double drawdown,Watched watch,string cohort="",int elsewhere=0){
   var s=new SizeReadiness{Current=current,Positions=closed.Length,Cohort=cohort,Elsewhere=elsewhere,ValidHours=watch==null?(double?)null:watch.ValidHours};int contracts=closed.Select(i=>i.Contract).Distinct(StringComparer.OrdinalIgnoreCase).Count();int days=Watched.TradeDays(closed);bool seen=watch!=null&&watch.ValidHours>=Days*24;
   Func<IEnumerable<EvoItem>,Estimate> mean=set=>Sampling.Ratio(set.Select(i=>Tuple.Create(i.Contract,i.Net.Value*100,i.Bought)),95);var all=mean(closed);var order=closed.OrderBy(i=>i.Closed).ToArray();var a=mean(order.Take(order.Length/2));var b=mean(order.Skip(order.Length/2));bool healthy=watch!=null&&watch.Health>=Watched.Healthy;bool sample=contracts>=Contracts&&days>=Days&&seen&&healthy;
   double sum=0,top=0,fall=0;foreach(var i in order){sum+=i.Net.Value;top=Math.Max(top,sum);fall=Math.Max(fall,top-sum);}
   var full=closed.Where(i=>i.Extra.EntryLiquidity>0&&i.Extra.ExitLiquidity>0&&i.Extra.ExitGross.HasValue&&i.Extra.BuyTax.HasValue&&i.Extra.SellTax.HasValue&&i.Extra.Gas.HasValue).ToArray();double? data=closed.Length==0?(double?)null:100.0*full.Length/closed.Length;
   s.Common.Add(Check("Tamanho da amostra",contracts+" contratos, com operações em "+days+(days==1?" dia":" dias"),Contracts+" contratos e operações em "+Days+" dias",contracts>=Contracts&&days>=Days));
   s.Common.Add(Check("Tempo observado",watch==null?"não registrado":Watched.Text(watch)+" de observação válida, "+Fmt.Pct(watch.Health,0)+" do tempo aberto e "+Fmt.Pct(watch.Coverage,0)+" do período, "+watch.Interruptions+" interrupções",Days*24+" h válidas e serviços funcionando em "+Fmt.Pct(Watched.Healthy,0)+" do tempo aberto",watch==null?(bool?)null:seen&&healthy));
   s.Common.Add(Check("Resultado positivo",all.Low.HasValue?Fmt.Change(all.Value)+", de "+Fmt.Change(all.Low)+" a "+Fmt.Change(all.High):Fmt.Change(all.Value),"intervalo de 95% acima de zero",!sample||!all.Low.HasValue?(bool?)null:all.Low>0));
   s.Common.Add(Check("Consistência",order.Length<2?Fmt.None:Fmt.Change(a.Value)+" na primeira metade, "+Fmt.Change(b.Value)+" na segunda","as duas metades positivas",!sample?(bool?)null:a.Value>0&&b.Value>0));
   s.Common.Add(Check("Dados de liquidez e custo",Fmt.Pct(data,0)+" das posições",Fmt.Pct(DataShare,0)+" ou mais",data.HasValue?data>=DataShare:(bool?)null));
   foreach(double size in Sizes){
    var r=new SizeRow{Amount=size,N=full.Length,Fits=size<=exposure};var cost=new List<double>();var impact=new List<double>();var exit=new List<double>();double net=0;
    foreach(var i in full){
     var x=i.Extra;var buy=CostSheet.Buy(size,x.Gas.Value,x.Fee.Value,x.SlipPct.Value,x.BuyTax,x.EntryLiquidity);var was=CostSheet.Buy(i.Bought,x.Gas.Value,x.Fee.Value,x.SlipPct.Value,x.BuyTax,x.EntryLiquidity);if(!(was.Net>0))continue;
     // The value sold grows with the tokens bought. Each partial sale pays its own gas.
     double gross=x.ExitGross.Value*buy.Net/was.Net;var sell=CostSheet.Sell(gross,x.Gas.Value*Math.Max(1,i.Sells),x.Fee.Value,x.SlipPct.Value,x.SellTax,x.ExitLiquidity,false);
     cost.Add((buy.Total()+sell.Total())/size*100);impact.Add((buy.Impact+sell.Impact)/size*100);exit.Add(PaperMath.Impact(gross,Math.Min(x.LowLiquidity??double.MaxValue,x.ExitLiquidity.Value))*100);net+=sell.Net/size-1;
    }
    if(cost.Count>0){r.CostPct=ReportMath.Median(cost.Select(v=>(double?)v));r.ImpactPct=ReportMath.Median(impact.Select(v=>(double?)v));r.WorstExitImpact=exit.Max();r.EasyExitPct=100.0*exit.Count(v=>v<=ExitImpact)/exit.Count;r.Return=net/cost.Count*100;}
    double scaled=current>0?fall*size/current:0;bool liquid=data>=DataShare;
    r.Checks.Add(Check("Exposição",Fmt.Money(size)+" por posição","limite atual de "+Fmt.Money(exposure),r.Fits));r.Checks.Add(Check("Capacidade de saída",r.EasyExitPct.HasValue?Fmt.Pct(r.EasyExitPct,0)+" das posições":Fmt.None,Fmt.Pct(ExitShare,0)+" com impacto de até "+Fmt.Pct(ExitImpact,0)+" na menor liquidez vista",liquid&&r.EasyExitPct.HasValue?r.EasyExitPct>=ExitShare:(bool?)null));
    r.Checks.Add(Check("Drawdown projetado",capital>0?Fmt.Pct(scaled/capital*100):Fmt.None,"até "+Fmt.Pct(drawdown,0)+" do capital inicial",sample&&capital>0?scaled/capital*100<=drawdown:(bool?)null));r.Checks.Add(Check("Resultado estimado",Fmt.Change(r.Return),"acima de zero",liquid&&sample&&r.Return.HasValue?r.Return>0:(bool?)null));
    var every=s.Common.Concat(r.Checks).ToArray();var bad=every.Where(c=>c.State==SizeState.Fails).Select(c=>c.Name.ToLowerInvariant()).ToArray();
    r.Reading=Math.Abs(size-current)<.005?"Valor em uso":!r.Fits?"Não cabe no limite de exposição atual":!sample||every.Any(c=>c.State==SizeState.Unknown)?"Dados insuficientes":bad.Length>0?"Não indicado: "+string.Join(", ",bad):"Pode ser avaliado em simulação, com a sua decisão";s.Rows.Add(r);
   }
   var ok=s.Rows.Where(r=>r.Amount>current&&r.Reading.StartsWith("Pode",StringComparison.Ordinal)).ToArray();var missing=s.Common.Where(c=>c.State!=SizeState.Meets).Select(c=>c.Name.ToLowerInvariant()).ToArray();
   s.Verdict=ok.Length>0?"Os critérios permitem avaliar entradas simuladas de até "+Fmt.Money(ok.Max(r=>r.Amount))+". A decisão é sua e nada muda sozinho.":!sample?"Ainda não há dados da coorte ativa para avaliar entradas maiores que "+Fmt.Money(current)+"."+(elsewhere>0?" Há "+elsewhere+(elsewhere==1?" posição":" posições")+" de outras coortes, que não entram nesta conta.":""):"Entradas maiores que "+Fmt.Money(current)+" não são indicadas agora"+(missing.Length>0?": "+string.Join(", ",missing):"")+".";return s;
  }
 }
}
