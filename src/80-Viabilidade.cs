using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Is there room for a gain after every cost? The formulas are the simulator's own, with price impact on the liquidity of the moment of the reading.
 public sealed class Viability {
  public static readonly double[] Targets={5,10,20,30};
  public double Amount,TakeProfit,Stop;public string Issue;public CostSheet Entry,Exit;
  // Percent. Rises count from the price of the reading; Fall is how much the price can drop before the net stop, always negative or zero.
  public double? BreakEven,RiseToTarget,FallToStop,ImpactPct;public double?[] Rises=new double?[4];
  public double? RoundTripPct{get{return Exit==null||!(Amount>0)?(double?)null:(Exit.Net/Amount-1)*100;}}
  public double? CostPct{get{return Exit==null||!(Amount>0)?(double?)null:(Entry.Total()+Exit.Total())/Amount*100;}}
  // Wins needed for a zero result when every win is the take profit and every loss is the stop.
  public double? WinRate{get{return Exit==null||!(TakeProfit+Stop>0)?(double?)null:Stop/(TakeProfit+Stop)*100;}}
  // Price drop to the stop divided by the price rise to the target. The settings promise target/stop; the costs make the real path worse.
  public double? PathRatio{get{return RiseToTarget>0&&FallToStop.HasValue?-FallToStop/RiseToTarget:null;}}
  public double? Rise(double target){int i=Array.IndexOf(Targets,target);return i<0||Rises==null||i>=Rises.Length?null:Rises[i];}

  public static Viability Of(Token t,double amount,double gas,double fee,double slip,double takeProfit,double stop){
   var v=new Viability{Amount=amount,TakeProfit=takeProfit,Stop=stop};
   if(t==null||!(t.Price>0)){v.Issue="sem preço";return v;}if(!(t.Liquidity>0)){v.Issue="liquidez não informada";return v;}
   double? buy=t.EffectiveBuyTax,sell=t.EffectiveSellTax;if(!buy.HasValue||!sell.HasValue){v.Issue="imposto não verificado";return v;}
   v.Entry=CostSheet.Buy(amount,gas,fee,slip,buy,t.Liquidity);bool blocked=t.EffectiveHoney==1||t.CannotSell==1;v.Exit=CostSheet.Sell(v.Entry.Net,gas,fee,slip,sell,t.Liquidity,blocked);
   if(blocked){v.Issue="o contrato impede a venda";return v;}if(!(v.Entry.Net>0)){v.Issue="os custos consomem a entrada";return v;}
   Func<double,double?> need=net=>CostSheet.BreakEven(amount*(1+net/100),v.Entry.Net,gas,fee,slip,sell,t.Liquidity);
   v.BreakEven=need(0);v.Rises=Targets.Select(need).ToArray();v.RiseToTarget=need(takeProfit);v.ImpactPct=(v.Entry.Impact+v.Exit.Impact)/amount*100;
   double? fall=stop<100?need(-stop):null;v.FallToStop=fall.HasValue?(double?)Math.Min(0,fall.Value):null;return v;
  }
 }

 // Rules under test. They are only recorded next to what the agent did; no gate, queue or purchase reads them.
 // The limits were written before any result of this version existed. Changing one needs a new Version, so that samples are never mixed.
 public sealed class ShadowRule {
  public const string Version="E1";public const int Sample=30;
  public string Key,Name,About;public Func<RuleCase,bool?> Refuses;
  public static readonly ShadowRule[] All={
   new ShadowRule{Key="empate",Name="Empate distante",About="Precisa subir mais de 12% só para devolver o valor investido.",Refuses=c=>Over(c.V.BreakEven,12)},
   new ShadowRule{Key="alvo",Name="Alvo distante",About="O take profit configurado exige alta de preço acima de 50%.",Refuses=c=>Over(c.V.RiseToTarget,50)},
   new ShadowRule{Key="stop",Name="Stop muito perto",About="Uma queda de preço menor que 8% já aciona o stop, por causa dos custos.",Refuses=c=>c.V.FallToStop.HasValue?(bool?)(c.V.FallToStop>-8):null},
   new ShadowRule{Key="impacto",Name="Impacto alto",About="A própria ordem move o preço em mais de 2% do valor, somando compra e venda.",Refuses=c=>Over(c.V.ImpactPct,2)},
   new ShadowRule{Key="queda",Name="Confirmação em queda",About="O preço caiu 5% ou mais entre a primeira observação e a compra.",Refuses=c=>c.WatchPrice>0&&c.Token.Price>0?(bool?)(c.Token.Price<=c.WatchPrice*.95):null},
   new ShadowRule{Key="devolucao",Name="Alta já devolvida",About="Dos últimos 30 candles, houve alta de 20% ou mais e o preço já devolveu 80% dela.",Refuses=c=>GaveBack(c.Token)},
   new ShadowRule{Key="candles",Name="Gráfico espaçado",About="Os 12 últimos candles cobrem mais de 24 minutos: houve minutos sem negócio.",Refuses=c=>Sparse(c.Token)}};
  static bool? Over(double? v,double max){return v.HasValue?(bool?)(v>max):null;}
  static Candle[] Last(Token t,int n){if(!t.FreshChart||t.Bars==null)return new Candle[0];var a=t.Bars.Where(b=>b!=null&&b.Low>0).OrderBy(b=>b.Time).ToArray();return a.Skip(Math.Max(0,a.Length-n)).ToArray();}
  static bool? Sparse(Token t){var a=Last(t,12);return a.Length<12?(bool?)null:a[11].Time-a[0].Time>24*60;}
  static bool? GaveBack(Token t){
   var a=Last(t,30);if(a.Length<12||!(t.Price>0))return null;double low=double.MaxValue,from=0,top=0;
   for(int i=0;i<a.Length;i++){low=Math.Min(low,a[i].Low);if(a[i].High>top){top=a[i].High;from=low;}}
   return top>=from*1.2&&(top-t.Price.Value)>=.8*(top-from);
  }
 }
 public sealed class RuleCase {
  public Token Token;public Viability V;public double? WatchPrice;
  public string[] Refused(){return ShadowRule.All.Where(r=>r.Refuses(this)==true).Select(r=>r.Key).ToArray();}
  public string[] Unknown(){return ShadowRule.All.Where(r=>!r.Refuses(this).HasValue).Select(r=>r.Key).ToArray();}
 }
 // What each rule would have changed in the trades really simulated and closed. Percent of the money put in, after costs.
 public sealed class RuleResult {
  public ShadowRule Rule;public double[] Kept,Cut;public int Unknown;
  public static double? Mean(double[] a){return a.Length==0?(double?)null:a.Average();}
  public bool Enough{get{return Kept.Length>=ShadowRule.Sample&&Cut.Length>=ShadowRule.Sample;}}
  // Only complete outcomes of the current engine, judged by this version of the rules.
  public static List<RuleResult> Of(IEnumerable<TradeSheet> sheets){
   var a=sheets.Where(s=>s.Engine==ObservationResearch.CurrentEngine&&s.Facts!=null&&s.Facts.Rules==ShadowRule.Version&&s.Strategy!=null&&s.NetPct.HasValue).ToArray();
   return ShadowRule.All.Select(r=>{var known=a.Where(s=>!s.Facts.Unknown.Contains(r.Key)).ToArray();return new RuleResult{Rule=r,Unknown=a.Length-known.Length,Cut=known.Where(s=>s.Facts.Refused.Contains(r.Key)).Select(s=>s.NetPct.Value).ToArray(),Kept=known.Where(s=>!s.Facts.Refused.Contains(r.Key)).Select(s=>s.NetPct.Value).ToArray()};}).ToList();
  }
 }

 public partial class MainForm {
  internal Viability Viable(Token t){return Viability.Of(t,(double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value);}
  const string ViableHeader="carteira,ca,par,token,momento,regras,cotacao_utc,preco,liquidez,entrada_usd,falta,gas,taxa_dex,imposto,desvio,impacto,custo_total_usd,custo_total_pct,ida_e_volta_pct,alta_empatar_pct,alta_5_pct,alta_10_pct,alta_20_pct,alta_30_pct,alta_alvo_pct,queda_stop_pct,acertos_necessarios_pct,relacao_caminho,recusaria,sem_dado,decisao_do_agente";
  void LogViability(string wallet,Token t,string moment,string decision,double? watch,Viability v=null){
   if(v==null)v=Viable(t);var c=new RuleCase{Token=t,V=v,WatchPrice=watch};Func<Func<CostSheet,double>,double?> sum=part=>v.Exit==null?(double?)null:part(v.Entry)+part(v.Exit);
   DiagnosticsLog.Write("viabilidade",ViableHeader,wallet,t.Address,t.Pair,t.Symbol,moment,ShadowRule.Version,t.Seen,t.Price,t.Liquidity,v.Amount,v.Issue,sum(x=>x.Gas),sum(x=>x.Fee),sum(x=>x.Tax),sum(x=>x.Slip),sum(x=>x.Impact),sum(x=>x.Total()),v.CostPct,v.RoundTripPct,v.BreakEven,v.Rises[0],v.Rises[1],v.Rises[2],v.Rises[3],v.RiseToTarget,v.FallToStop,v.WinRate,v.PathRatio,string.Join(" ",c.Refused()),string.Join(" ",c.Unknown()),decision);
  }
  static string Up(double? v){return v.HasValue?Fmt.Change(v):"fora de alcance";}
  internal static List<GridRow> ViableRows(Viability v){
   var rows=new List<GridRow>();if(v==null)return rows;Action<string,string,string,string> add=(a,b,c,tip)=>rows.Add(new GridRow(a,a,b,c).Tip(0,tip).Tint(2,Theme.Text3));
   if(v.Exit==null||v.Issue!=null){add("Análise indisponível",Fmt.None,v.Issue,"Um dado que falta não é um bom sinal. Nada é estimado no lugar dele.");return rows;}
   add("Custo de entrar e sair",Fmt.Pct(v.CostPct,2),Exact(v.Entry.Total()+v.Exit.Total())+" sobre "+Fmt.Money(v.Amount),"Gas, taxa da DEX, impostos, desvio e impacto dos dois lados, com o preço parado.");add("Alta para empatar",Up(v.BreakEven),"líquido de 0%","Alta do preço que devolve o valor investido.");
   for(int i=0;i<4;i++)add("Alta para ganhar "+Viability.Targets[i]+"%",Up(v.Rises[i]),"líquido de "+Fmt.Money(v.Amount*Viability.Targets[i]/100),"Alta do preço para esse ganho depois de todos os custos.");
   add("Alta até o take profit",Up(v.RiseToTarget),"alvo líquido de "+Fmt.Pct(v.TakeProfit),"Take profit configurado. Com saídas dinâmicas, metade é vendida nele e o resto segue o trailing.");
   add("Queda até o stop",!v.FallToStop.HasValue?Fmt.None:v.FallToStop==0?"já nasce no stop":Fmt.Change(v.FallToStop),"stop líquido de "+Fmt.Pct(v.Stop),"Queda do preço que aciona o stop. Os custos já consomem parte dele no momento da compra.");
   add("Risco e retorno no preço",v.PathRatio.HasValue?"1 para "+v.PathRatio.Value.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture):Fmt.None,"configurado 1 para "+(v.Stop>0?(v.TakeProfit/v.Stop).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture):Fmt.None),"Queda até o stop dividida pela alta até o alvo. É pior que o configurado porque os custos encurtam o stop e afastam o alvo.");
   add("Acertos para empatar",Fmt.Pct(v.WinRate,0),"se todo ganho for o alvo e toda perda o stop","Conta simples. Prazos, trailing e quedas bruscas mudam este número.");return rows;
  }
 }
}
