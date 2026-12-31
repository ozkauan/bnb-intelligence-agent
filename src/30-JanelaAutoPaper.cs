using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public partial class MainForm {
  void ManageExits(HashSet<string> refreshed=null){
   if(storageFault||!exitSwitch.Checked)return;
   foreach(var p in book.Positions.ToArray()){
    Token empty=Drained(p);if(empty!=null){Assessed(p,empty.Seen);SellCore(p,empty,1,"Saida virtual: liquidez zerada no par original, "+PoolState(SuspectPool(p)),true,true);continue;}
    Token t=PositionQuote(p);if(!Timely(t,15)||!Priced(t))continue;
    if(!t.FallbackSellTax.HasValue&&t.EffectiveSellTax.HasValue&&p.LastSellTax!=t.EffectiveSellTax){p.LastSellTax=t.EffectiveSellTax;SaveBook();}
    double ch=(NetSell(p,t,1)/p.Cost-1)*100;double whole=ExitRules.Whole(p,NetSell(p,t,1));
    string why=ExitRules.Close(p,ch,whole,t.Liquidity,t.Blocked||t.Mint==1||t.Blacklist==1,(DateTime.UtcNow-p.Created).TotalMinutes,(double)autoTP.Value,(double)autoSL.Value,(double)trailGap.Value,dynamicExit.Checked);
    Assessed(p,t.Seen);
    double? gross=p.EntryPrice>0?(t.Price/p.EntryPrice-1)*100:null;Guard("Registro da posicao",()=>Observe(p,whole,gross,t));
    DiagnosticsLog.Write("position_monitor","ca,par,token,entrada_utc,perfil,setup,prazo_min,preco_inicial,preco,liq_inicial,liq,vol5_inicial,vol5,top_inicial,top,bruto_pct,liquido_restante_pct,diferenca_pp,custo_restante_usd,saida_est_usd,resultado_total_pct,motivo",
     p.Address,p.EntryPair,p.Symbol,p.Created,p.EntryProfile,p.Strategy,StudyRules.Duration(p.MaxMinutes),p.EntryPrice,t.Price,p.EntryLiquidity,t.Liquidity,p.EntryVolume,t.Volume,p.EntryTop,t.RecentSecurity?t.EffectiveTop:null,gross,ch,gross-ch,p.Cost,NetSell(p,t,1),whole,why);
    if(why!=null){SellCore(p,t,1,"Saida virtual: "+why+(t.FallbackSellTax.HasValue?" (ultimo imposto conhecido)":""),true);continue;}
    if(ExitRules.TakePartial(p,ch,(double)autoTP.Value,dynamicExit.Checked))Together(()=>{SellCore(p,t,.5,"Saida virtual: take profit parcial",true);p.PeakPnl=whole;});
    else if(dynamicExit.Checked&&p.Partial&&whole>p.PeakPnl){p.PeakPnl=whole;SaveBook();}
   }
  }
  void CancelQueues(string reason){
   var old=book;try{if(!storageFault){foreach(var entry in queues.ToArray()){if(books.TryGetValue(entry.Key,out book))RecordOrder(entry.Value,reason,"Ordem perdida");}foreach(var entry in watches.ToArray()){if(books.TryGetValue(entry.Key,out book))RecordOrder(entry.Value,reason,"Observacao cancelada");}}}finally{book=old;pending=null;queues.Clear();watches.Clear();}
  }
  PendingPaper MakePending(Token t,string strategy){return new PendingPaper{Id=Guid.NewGuid().ToString("N"),Address=t.Address,Strategy=strategy,Symbol=t.Symbol,Pair=t.Pair,Dex=t.Dex,Source=t.Source,EntryProfile=EntryProfile(t),MarketCap=t.MC,PoolAge=t.Age,Time=DateTime.UtcNow,QuoteSeen=t.Seen,Price=t.Price.Value,Opportunity=t.Opportunity,Risk=t.Risk,Narrative=t.NarrativeScore,Liquidity=t.Liquidity,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells,Config=ReplayKey(),PoolKind=PoolIdentity.Kind(t),SecurityDetail=t.SecurityFields};}
  void RecordOrder(PendingPaper order,string reason,string kind,Token execution=null){
   if(kind!="Executada")Event(order.Symbol,order.Address,kind=="Observacao previa"?"Entrou em observação":kind=="Ordem em fila"?"Ordem virtual na fila":kind=="Ordem perdida"?"Ordem não executada":"Observação cancelada",kind=="Observacao previa"?"eye":kind=="Ordem em fila"?"clock":"x",kind=="Observacao previa"?Theme.Cyan:kind=="Ordem em fila"?Theme.Gold:Theme.Amber,Names.Label(BookName())+", "+Names.Human(reason));
   DiagnosticsLog.Write("execution","carteira,id_ordem,id_observacao_pai,evento,motivo,ca,par,dex,setup,config,planejado_utc,cotacao_inicial_utc,preco_planejado,preco_decisao,cotacao_decisao_utc,latencia_ms,desvio_pct,slippage_config,liquidez,valor_virtual",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,order.Id,order.ParentId,kind,reason,order.Address,order.Pair,order.Dex,order.Strategy,order.Config,order.Time,order.QuoteSeen,order.Price,execution==null?null:execution.Price,execution==null?DateTime.MinValue:execution.Seen,(DateTime.UtcNow-order.Time).TotalMilliseconds,execution!=null&&order.Price>0&&execution.Price.HasValue?(execution.Price.Value/order.Price-1)*100:(double?)null,slip.Value,execution==null?order.Liquidity:execution.Liquidity,amount.Value);

   book.Observations.Add(new Observation{Address=order.Address,Symbol=order.Symbol,Pair=order.Pair,Dex=order.Dex,Source=order.Source,Engine=ObservationResearch.CurrentEngine,Kind=kind,Category=ObservationResearch.Category(reason),Reason=reason,Strategy=order.Strategy,Time=order.Time,DecisionTime=DateTime.UtcNow,QuoteSeen=order.QuoteSeen,Price=order.Price,Opportunity=order.Opportunity,Risk=order.Risk,Narrative=order.Narrative,Liquidity=order.Liquidity,Volume=order.Volume,MarketCap=order.MarketCap,PoolAge=order.PoolAge,PoolKind=order.PoolKind,SecurityDetail=order.SecurityDetail,DecisionPrice=execution==null?null:execution.Price,DecisionQuoteSeen=execution==null?DateTime.MinValue:execution.Seen});
  }
  void RunEntries(string name){
   if(storageFault)return;
   var now=DateTime.UtcNow;var recent=new HashSet<string>(book.Observations.Where(o=>o.Time>=now.AddMinutes(-15)&&o.Kind=="Observacao").Select(o=>o.Address+"|"+o.Reason),StringComparer.OrdinalIgnoreCase);
   PendingPaper w;watches.TryGetValue(name,out w);
   foreach(var t in tokens.Values.OrderByDescending(x=>MarketPrefilter(x)==null).ThenByDescending(x=>SecurityGate(x)==null).ThenByDescending(x=>x.Opportunity).ToArray()){
    string reason=Reject(t);string rejected=reason;string strategy=Strategy(t);
    if(pending!=null&&t.Address==pending.Address)reason="Ordem virtual em fila independente";
    else if(w!=null&&w.Address==t.Address)reason="Observando: nova cotacao e atividade";
    else if(reason==null&&w==null&&pending==null){w=MakePending(t,strategy);watches[name]=w;reason="Observando: nova cotacao e atividade";RecordOrder(w,reason,"Observacao previa");}
    else if(reason==null)reason="Aguardando vaga de observacao";
    DecisionRow(t,reason);CaptureDecision(t,name,reason);RecordObservation(t,reason,strategy,recent);if(rejected!=null){TryShadow(name,t,rejected);TrySplit(name,t,rejected);}
   }
   SaveBook();
  }
  void RecordObservation(Token t,string reason,string strategy,HashSet<string> recent){
   if(!Fresh(t)||!t.Price.HasValue||!recent.Add(t.Address+"|"+reason))return;
   book.Observations.Add(new Observation{Address=t.Address,Symbol=t.Symbol,Pair=t.Pair,Dex=t.Dex,Source=t.Source,Engine=ObservationResearch.CurrentEngine,Kind="Observacao",Category=ObservationResearch.Category(reason),Time=DateTime.UtcNow,DecisionTime=DateTime.UtcNow,QuoteSeen=t.Seen,Reason=reason,Strategy=strategy??"Sem setup",Price=t.Price.Value,Opportunity=t.Opportunity,Risk=t.Risk,Narrative=t.NarrativeScore,Liquidity=t.Liquidity,Volume=t.Volume,MarketCap=t.MC,PoolAge=t.Age,PoolKind=PoolIdentity.Kind(t),SecurityDetail=t.SecurityFields});
  }
  void RecordEquity(){
   if(book==null)return;double eq=book.Cash,pending=0;foreach(var p in book.Positions){var value=RiskValue(p);if(!value.HasValue)return;if(value==0&&Isolated(p))pending+=p.Cost;eq+=value.Value;}
   if(book.Equity.Count>0&&DateTime.UtcNow-book.Equity.Last().Time<TimeSpan.FromSeconds(7))return;
   book.HighWater=Math.Max(book.HighWater,eq);book.Equity.Add(new EquityPoint{Time=DateTime.UtcNow,Value=eq,Pending=pending>0?(double?)pending:null});if(book.Equity.Count>10000)book.Equity.RemoveRange(0,book.Equity.Count-10000);
  }
 }
}
