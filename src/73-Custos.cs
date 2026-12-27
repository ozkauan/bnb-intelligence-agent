using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The same steps of PaperMath, with the amount that each one takes. Net is always equal to the engine's own result, and a test proves it.
 public sealed class CostSheet {
  public double Gross,Gas,Fee,Tax,Slip,Impact,Blocked,Net;
  public double Total(){return Gas+Fee+Tax+Slip+Impact+Blocked;}
  static double Part(double? percent){return Math.Max(0,Math.Min(100,percent??0))/100;}
  public static CostSheet Buy(double amount,double gas,double fee,double slip,double? tax,double? liquidity){
   var c=new CostSheet{Gross=amount};double x=amount;c.Gas=Math.Min(x,gas);x-=c.Gas;c.Fee=Math.Min(x,amount*fee/100);x-=c.Fee;c.Slip=x*slip/100;x-=c.Slip;c.Tax=x*Part(tax);x-=c.Tax;c.Impact=x*PaperMath.Impact(x,liquidity);c.Net=x-c.Impact;return c;
  }
  public static CostSheet Sell(double gross,double gas,double fee,double slip,double? tax,double? liquidity,bool blocked){
   var c=new CostSheet{Gross=gross};if(blocked){c.Blocked=gross;return c;}double x=gross;c.Impact=x*PaperMath.Impact(gross,liquidity);x-=c.Impact;c.Slip=x*slip/100;x-=c.Slip;c.Tax=x*Part(tax);x-=c.Tax;c.Fee=Math.Min(x,gross*fee/100);x-=c.Fee;c.Gas=Math.Min(x,gas);c.Net=x-c.Gas;return c;
  }
  public void Add(CostSheet o){Gross+=o.Gross;Gas+=o.Gas;Fee+=o.Fee;Tax+=o.Tax;Slip+=o.Slip;Impact+=o.Impact;Blocked+=o.Blocked;Net+=o.Net;}
  public CostSheet Copy(){return (CostSheet)MemberwiseClone();}
  // Rise of the price, after the purchase, that returns the money spent. Null when no rise up to 1000 times is enough.
  public static double? BreakEven(double cost,double value,double gas,double fee,double slip,double? tax,double? liquidity){
   if(!(cost>0)||!(value>0)||!(liquidity>0)||!tax.HasValue)return null;Func<double,double> net=k=>PaperMath.Sell(value*k,gas,fee,slip,tax,liquidity,false);double low=0,high=1;while(net(high)<cost){low=high;high*=2;if(high>1024)return null;}
   for(int i=0;i<80;i++){double mid=(low+high)/2;if(net(mid)<cost)low=mid;else high=mid;}return (high-1)*100;
  }
 }
 // Everything known about the cost of one simulated trade. A field without a record stays unknown; it is never filled with zero.
 public sealed class TradeCosts {
  public string Title,Moment,Note;public CostSheet Entry,Exit;public double? Amount,GrossPnl,NetPnl,BreakEven,BestNet,WorstNet,BestGross,Expected,Filled,DelayMs,QuoteAgeMs,SourceGap;
  public double? Total{get{return Entry==null||Exit==null?(double?)null:Entry.Total()+Exit.Total();}}
  public double? Deviation{get{return Expected>0&&Filled>0?(Filled/Expected-1)*100:null;}}
 }

 public partial class MainForm {
  PendingPaper filling; // the queued order being executed now, only to record how the execution went
  static double? SourceGap(Token t){var q=t.ConfirmedPrice;return q!=null&&q.Recent(t)&&q.Primary>0&&q.Secondary>0?(double?)((q.Primary.Value/q.Secondary.Value-1)*100):null;}
  void RecordEntry(Position p,Trade x,Token t,double a){
   p.EntryCosts=CostSheet.Buy(a,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveBuyTax,t.Liquidity);x.Costs=p.EntryCosts.Copy();x.FillPrice=t.Price;x.QuoteAgeMs=(DateTime.UtcNow-t.Seen).TotalMilliseconds;x.SourceGapPct=SourceGap(t);
   var w=filling;if(w!=null&&w.Address==t.Address){x.PlannedPrice=w.Price;x.DelayMs=(DateTime.UtcNow-w.Time).TotalMilliseconds;}LogCosts("Compra",p,x);
  }
  void RecordExit(Position p,Trade x,Token t,double f,bool drained){
   var c=CostSheet.Sell(drained?0:p.Qty*f*(t.Price??0),(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveSellTax,t.Liquidity,t.EffectiveHoney==1||t.CannotSell==1);
   x.Costs=c;x.FillPrice=t.Price;x.PlannedPrice=p.EntryPrice;x.QuoteAgeMs=(DateTime.UtcNow-t.Seen).TotalMilliseconds;x.SourceGapPct=SourceGap(t);x.BestNet=p.BestNet;x.WorstNet=p.WorstNet;x.BestGross=p.BestGross;
   if(p.EntryCosts!=null){if(p.ExitCosts==null)p.ExitCosts=new CostSheet();p.ExitCosts.Add(c);if(f==1){x.EntryCosts=p.EntryCosts.Copy();x.ExitCosts=p.ExitCosts.Copy();}}LogCosts("Venda",p,x);
  }
  void LogCosts(string side,Position p,Trade x){var c=x.Costs;DiagnosticsLog.Write("custos","carteira,evento,ca,par,token,valor_bruto,gas,taxa_dex,imposto,desvio,impacto,venda_bloqueada,custo_total,valor_liquido,preco,preco_planejado,espera_ms,idade_cotacao_ms,divergencia_fontes_pct,melhor_liquido_pct,pior_liquido_pct,melhor_bruto_pct",BookName(),side,p.Address,p.EntryPair,p.Symbol,c.Gross,c.Gas,c.Fee,c.Tax,c.Slip,c.Impact,c.Blocked,c.Total(),c.Net,x.FillPrice,x.PlannedPrice,x.DelayMs,x.QuoteAgeMs,x.SourceGapPct,x.BestNet,x.WorstNet,x.BestGross);}
  // Best and worst result seen by the monitor, every 5 seconds. What happened between two readings is not known.
  static void Observe(Position p,double net,double? gross){if(!p.BestNet.HasValue||net>p.BestNet)p.BestNet=net;if(!p.WorstNet.HasValue||net<p.WorstNet)p.WorstNet=net;if(gross.HasValue&&(!p.BestGross.HasValue||gross>p.BestGross))p.BestGross=gross;}

  internal TradeCosts CostsBefore(Token t){
   double a=(double)amount.Value,g=(double)gas.Value,f=(double)fee.Value,s=(double)slip.Value;var r=new TradeCosts{Title=t.Symbol,Moment="Antes da simulação",Amount=a,Filled=t.Price,QuoteAgeMs=(DateTime.UtcNow-t.Seen).TotalMilliseconds,SourceGap=SourceGap(t)};
   if(!(t.Liquidity>0)||!t.EffectiveBuyTax.HasValue||!t.EffectiveSellTax.HasValue){r.Note="Falta "+(!(t.Liquidity>0)?"liquidez":"imposto verificado")+": o custo não pode ser calculado.";return r;}
   r.Entry=CostSheet.Buy(a,g,f,s,t.EffectiveBuyTax,t.Liquidity);r.Exit=CostSheet.Sell(r.Entry.Net,g,f,s,t.EffectiveSellTax,t.Liquidity,t.EffectiveHoney==1||t.CannotSell==1);r.NetPnl=r.Exit.Net-a;r.GrossPnl=0;r.BreakEven=t.EffectiveHoney==1||t.CannotSell==1?null:CostSheet.BreakEven(a,r.Entry.Net,g,f,s,t.EffectiveSellTax,t.Liquidity);r.Note="Compra e venda imediatas, com preço e liquidez parados.";return r;
  }
  internal TradeCosts CostsOf(Position p){
   var buy=book.History.LastOrDefault(x=>x.Side=="Compra virtual"&&x.Address==p.Address);var t=PositionQuote(p);double initial=Math.Max(p.InitialCost,p.Cost);var r=new TradeCosts{Title=p.Symbol,Moment="Posição aberta",Amount=initial,Entry=p.EntryCosts,BestNet=p.BestNet,WorstNet=p.WorstNet,BestGross=p.BestGross};
   if(buy!=null){r.Expected=buy.PlannedPrice;r.Filled=buy.FillPrice;r.DelayMs=buy.DelayMs;r.QuoteAgeMs=buy.QuoteAgeMs;r.SourceGap=buy.SourceGapPct;}
   if(!Timely(t,15)||!Priced(t)){r.Note="Sem preço ou imposto atual: a saída é desconhecida, não zero.";return r;}
   double g=(double)gas.Value,f=(double)fee.Value,s=(double)slip.Value;bool stuck=t.EffectiveHoney==1||t.CannotSell==1;var exit=CostSheet.Sell(p.Qty*t.Price.Value,g,f,s,t.EffectiveSellTax,t.Liquidity,stuck);double rest=exit.Net;if(p.ExitCosts!=null)exit.Add(p.ExitCosts);
   r.Exit=exit;r.NetPnl=p.Proceeds+rest-initial;if(p.EntryCosts!=null)r.GrossPnl=r.NetPnl+r.Total;double need=initial-p.Proceeds;r.BreakEven=need<=0?0:stuck?null:CostSheet.BreakEven(need,p.Qty*t.Price.Value,g,f,s,t.EffectiveSellTax,t.Liquidity);r.Note=stuck?"A venda está bloqueada pelo contrato. Nenhuma alta de preço devolve o valor investido enquanto isso durar.":p.EntryCosts==null?"Posição aberta antes da build 521: os custos da compra não foram registrados.":"Saída estimada pela cotação de "+Fmt.Ago(t.Seen)+". A alta para empatar conta a partir do preço atual.";return r;
  }
  internal TradeCosts CostsOf(Trade x){
   Trade buy=null;foreach(var h in book.History){if(object.ReferenceEquals(h,x))break;if(h.Side=="Compra virtual"&&h.Address==x.Address)buy=h;}
   var r=new TradeCosts{Title=x.Symbol,Moment=x.OutcomePnl.HasValue?"Encerrada em "+x.Time.ToString("dd/MM HH:mm"):x.Side=="Compra virtual"?"Compra de "+x.Time.ToString("dd/MM HH:mm"):"Venda parcial de "+x.Time.ToString("dd/MM HH:mm"),Amount=buy==null?x.Side=="Compra virtual"?(double?)x.Amount:null:buy.Amount,NetPnl=x.OutcomePnl,BestNet=x.BestNet,WorstNet=x.WorstNet,BestGross=x.BestGross};
   var from=buy??(x.Side=="Compra virtual"?x:null);if(from!=null){r.Expected=from.PlannedPrice;r.Filled=from.FillPrice;r.DelayMs=from.DelayMs;r.QuoteAgeMs=from.QuoteAgeMs;}r.SourceGap=x.SourceGapPct;
   if(x.OutcomePnl.HasValue){r.Entry=x.EntryCosts;r.Exit=x.ExitCosts;}else if(x.Side=="Compra virtual")r.Entry=x.Costs;else r.Exit=x.Costs;
   if(r.Total.HasValue&&x.OutcomePnl.HasValue)r.GrossPnl=x.OutcomePnl+r.Total;r.Note=x.Costs==null?"Operação anterior à build 521: os componentes do custo não foram registrados e não são recalculados.":r.SourceGap.HasValue&&Math.Abs(r.SourceGap.Value)>15?"As fontes de preço divergiam em "+Fmt.Change(r.SourceGap)+" no momento da venda.":null;return r;
  }
  internal static List<GridRow> CostRows(TradeCosts c){
   var rows=new List<GridRow>();if(c==null||c.Entry==null&&c.Exit==null)return rows;Func<double?,string> pct=v=>v.HasValue&&c.Amount>0?Fmt.Pct(v/c.Amount*100,2):Fmt.None;
   Action<string,Func<CostSheet,double>,string,bool> add=(name,part,tip,cost)=>{double? a=c.Entry==null?(double?)null:part(c.Entry),b=c.Exit==null?(double?)null:part(c.Exit),sum=a.HasValue&&b.HasValue?a+b:null;var row=new GridRow(name,name,Exact(a),Exact(b),cost?Exact(sum):"",cost?pct(sum):"").Tip(0,tip);if(!cost)for(int i=0;i<5;i++)row.Tint(i,Theme.Text3);rows.Add(row);};
   add("Valor bruto",x=>x.Gross,"Compra: valor da entrada. Venda: quantidade vezes preço, antes de qualquer custo.",false);add("Gas",x=>x.Gas,"Custo de rede configurado, por operação.",true);add("Taxa da DEX",x=>x.Fee,"Taxa configurada sobre o valor bruto de cada lado.",true);add("Imposto do token",x=>x.Tax,"Taxa cobrada pelo contrato, maior valor entre as fontes.",true);add("Desvio de preço",x=>x.Slip,"Diferença configurada entre o preço visto e o executado.",true);add("Impacto no pool",x=>x.Impact,"Quanto a própria ordem move o preço: valor ÷ (metade da liquidez + valor).",true);
   if(c.Exit!=null&&c.Exit.Blocked>0)add("Venda bloqueada",x=>x.Blocked,"O contrato impede a venda: o valor é perdido.",true);add("Custo total",x=>x.Total(),"Soma das linhas acima.",true);add("Valor líquido",x=>x.Net,"O que sobra depois dos custos.",false);foreach(int i in Enumerable.Range(0,5))rows[rows.Count-2].Tint(i,Theme.Amber);return rows;
  }
  static string Exact(double? v){return !v.HasValue?Fmt.None:"$"+v.Value.ToString(Math.Abs(v.Value)<1&&v!=0?"0.0000":"#,0.00",CultureInfo.InvariantCulture);}
  internal static Figure[] CostFigures(TradeCosts c){
   if(c==null)return new[]{new Figure("Custos",Fmt.None,null,"escolha um item")};Func<double?,Color?> sign=v=>v.HasValue?(Color?)Sign(v):null;
   return new[]{new Figure("Resultado líquido",Fmt.Signed(c.NetPnl),sign(c.NetPnl),c.NetPnl.HasValue&&c.Amount>0?Fmt.Change(c.NetPnl/c.Amount*100):null,"Depois de todos os custos."),new Figure("Resultado bruto",Fmt.Signed(c.GrossPnl),sign(c.GrossPnl),"só o preço","Efeito da mudança de preço: resultado líquido mais o custo total."),new Figure("Custo total",Fmt.Money(c.Total),null,c.Total.HasValue&&c.Amount>0?Fmt.Pct(c.Total/c.Amount*100,2):null,"Entrada e saída somadas."),
    new Figure("Alta para empatar",c.BreakEven.HasValue?Fmt.Pct(c.BreakEven,2):Fmt.None,null,null,"Alta do preço que devolve o valor investido, com a liquidez de agora."),new Figure("Melhor líquido",Fmt.Change(c.BestNet),sign(c.BestNet),c.BestGross.HasValue?"bruto "+Fmt.Change(c.BestGross):null,"Melhor resultado visto pelo monitor, que lê a cada 5 s."),new Figure("Pior líquido",Fmt.Change(c.WorstNet),sign(c.WorstNet),null,"Pior resultado visto pelo monitor, que lê a cada 5 s."),
    new Figure("Esperado × executado",c.Deviation.HasValue?Fmt.Change(c.Deviation):Fmt.None,null,null,"Diferença entre o preço da decisão e o preço usado na compra. O desvio configurado é cobrado à parte."),new Figure("Tempo até executar",c.DelayMs.HasValue?(c.DelayMs.Value/1000).ToString("0.0",CultureInfo.InvariantCulture)+" s":Fmt.None,null,null,"Da entrada na fila até a compra simulada."),new Figure("Idade da cotação",c.QuoteAgeMs.HasValue?(c.QuoteAgeMs.Value/1000).ToString("0.0",CultureInfo.InvariantCulture)+" s":Fmt.None,null,null,"Idade do preço usado."),new Figure("Entre fontes",Fmt.Change(c.SourceGap),c.SourceGap.HasValue&&Math.Abs(c.SourceGap.Value)>15?Theme.Red:(Color?)null,null,"Diferença entre DEX Screener e GeckoTerminal, quando as duas responderam há menos de 2 min.")};
  }
 }
}
