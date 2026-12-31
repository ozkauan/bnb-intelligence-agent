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
  bool BuyCore(Token t,double a,string why,string key=null,string strategy=null){if(storageFault||!Timely(t,12)||!PoolIdentity.Executable(t)||!ObservationResearch.MarketQuote(t)||PaperProfile.ContractGate(t)!=null||Suspect(t.Address)||book.Positions.Any(p=>p.Address==t.Address)||!(t.Liquidity>0)||a>book.Cash||a<=0||NetBuy(t,a)<=0)return false;DiagnosticsLog.Write("position_events","carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,"Compra virtual",t.Address,t.Pair,t.Dex,t.Price,1,a,NetBuy(t,a),null,null,strategy??"Manual",t.Source,t.Seen);book.Cash-=a;var opened=new Position{Address=t.Address,LastSellTax=t.EffectiveSellTax,EntryPrice=t.Price,EntryTop=t.RecentSecurity?t.EffectiveTop:null,EntryVolume=t.Volume,MaxMinutes=DurationFor(strategy),Symbol=t.Symbol,Qty=NetBuy(t,a)/t.Price.Value,Cost=a,Thesis=why,Created=DateTime.UtcNow,CalibrationKey=key,Strategy=strategy,InitialCost=a,EntryLiquidity=t.Liquidity??0,EntryMC=t.MC,EntryProfile=strategy==null?null:EntryProfile(t),EntryPair=t.Pair,EntryDex=t.Dex,Engine=ObservationResearch.CurrentEngine};book.Positions.Add(opened);var bought=new Trade{Strategy=strategy,EntryMC=t.MC,EntryProfile=strategy==null?null:EntryProfile(t),Engine=ObservationResearch.CurrentEngine,Pair=t.Pair,QuoteSource=t.Source,Side="Compra virtual",Address=t.Address,Symbol=t.Symbol,Amount=a,Thesis=why,Time=DateTime.Now};book.History.Add(bought);Guard("Registro da entrada",()=>RecordEntry(opened,bought,t,a));Guard("Registro da entrada",()=>RecordFacts(opened,bought,t));SaveBook();Log("SIMULACAO: compra "+t.Symbol+" "+USD(a));Event(t.Symbol,t.Address,"Compra simulada de "+Fmt.Money(a),"arrow-right",Theme.Green,Names.Label(BookName())+", "+(strategy??"manual"));Notify("Compra simulada: "+t.Symbol+" "+Fmt.Money(a)+" em "+Names.Label(BookName()),"wallet",Theme.Green);return true;}
  bool ordering;
  async Task ManualOrder(Func<Task> order){if(ordering)return;ordering=true;try{await order();}catch(Exception e){if(!closing){Log(e.Message);Say(Names.Human(e.Message),"Ordem simulada não executada");}}finally{ordering=false;}}
  // Null = the pair was not renewed by this call. The caller must refuse: an older stored quote is not a confirmation.
  async Task<Token> RefreshExact(string ca,string pair,string dex){
   var batch=await Task.Run(()=>PublicApi.As(LaneUse.Order,()=>PublicApi.FetchQuoteBatch(new[]{ca})));if(closing)return null;var answered=batch.Rows.Concat(batch.Empty).ToArray();TrackQuotes(answered,"Ordem manual");
   var rows=answered.Where(x=>string.IsNullOrEmpty(pair)||ObservationResearch.SamePair(pair,dex,x)).ToArray();
   if(rows.Length==0&&!string.IsNullOrEmpty(pair)){var row=await Task.Run(()=>PublicApi.As(LaneUse.Order,()=>PublicApi.ExactRow(ca,pair,dex)));if(closing||row==null)return null;rows=new[]{row};TrackQuotes(rows,"Ordem manual");}
   var t=rows.Where(ObservationResearch.MarketQuote).OrderByDescending(x=>x.Liquidity).FirstOrDefault();if(t==null)return null;
   // The source answered, but with a price older than the one in use: the newer one stays, and only while it is still recent.
   if(QuoteLedger.Refused(t)){Token kept;return trackedQuotes.TryGetValue(ObservationResearch.Key(t),out kept)&&Timely(kept,12)?kept:null;}
   Token current;if(!tokens.TryGetValue(ca,out current)||ObservationResearch.SamePair(current.Pair,current.Dex,t))Merge(t);return t;
  }
  void Unless(int stop){if(stop!=stops)throw new Exception("Ordem cancelada pela parada (F12). Nada foi simulado.");}
  async Task AuditManual(Token t){
   var copy=t.Copy();copy.FallbackSellTax=null;
   var done=await Task.Run(()=>PublicApi.As(LaneUse.Order,()=>{PublicApi.AuditSecurity(copy);if(copy.NeedsAlternative&&ObservationResearch.MarketQuote(copy))PublicApi.AuditAlternative(copy);PublicApi.AuditPermissions(copy);return copy;}));
   if(!closing)ApplyAudit(done);
  }
  async Task Buy(){
   var manual=books["Legado/manual"];if(!object.ReferenceEquals(book,manual))throw new Exception("Para operacoes manuais, selecione Legado/manual; carteiras experimentais sao automaticas.");
   if(string.IsNullOrWhiteSpace(thesis.Text))throw new Exception("Registre a tese antes da simulacao.");if(selected==null)throw new Exception("Selecione um token no Radar.");
   string broken=BookIssue(manual,InitialCash("Legado/manual"));if(broken!=null)throw new Exception("Carteira manual com divergencia: "+broken+". Compra nao simulada.");string hold=IntegrityHold("Legado/manual");if(hold!=null)throw new Exception("Carteira manual bloqueada pela integridade financeira: "+hold+". Compra nao simulada.");
   int stop=stops;string ca=selected.Address,pair=selected.Pair,dex=selected.Dex,why=thesis.Text;double size=(double)amount.Value;
   if(PaperProfile.ContractGate(selected)!=null){await AuditManual(selected);if(closing)return;Unless(stop);}
   // Same rule as the automatic wallets: no new purchase while the value of an open position is unknown.
   foreach(var p in manual.Positions.Where(p=>!RiskValue(p).HasValue).ToArray()){await RefreshExact(p.Address,p.EntryPair,p.EntryDex);if(closing)return;Unless(stop);
    if(!RiskValue(p).HasValue)throw new Exception("A posicao "+p.Symbol+" esta sem avaliacao"+(SuspectPool(p)==null?"":", com liquidez suspeita")+". O risco da carteira e desconhecido. Compra nao simulada.");}
   var renewed=await RefreshExact(ca,pair,dex);if(closing)return;Unless(stop);
   if(renewed==null)throw new Exception("A cotacao nao foi renovada agora: fonte fora, par ausente ou liquidez invalida. Nada foi simulado.");
   if(!object.ReferenceEquals(book,manual))throw new Exception("Carteira alterada durante a consulta. Nada foi simulado.");
   Token t;tokens.TryGetValue(ca,out t);
   // The scanner may have moved this token to another pool while the order was waiting.
   if(t==null||!ObservationResearch.SamePair(pair,dex,t)||t.Seen<renewed.Seen)throw new Exception("O par escolhido mudou ou ficou sem cotacao durante a consulta. Nada foi simulado.");
   if(manual.Positions.Any(p=>p.Suspicion!=null)){string halt=null;InBook("Legado/manual",()=>halt=RiskStop());if(halt!=null)throw new Exception(halt+". Ha posicao com liquidez pendente nesta carteira. Compra nao simulada.");}
   if(Suspect(ca))throw new Exception("Liquidez suspeita neste contrato. Compra nao simulada.");
   string gate=PaperProfile.ContractGate(t);if(gate!=null)throw new Exception(gate+". Compra nao simulada.");
   if(!BuyCore(t,size,why))throw new Exception("Cotacao antiga, saldo insuficiente, posicao ja aberta ou valor nao cobre custos.");RenderBook();
  }
  // Sale value is known only with liquidity and a sell tax, or when the sale is confirmed blocked (worth zero).
  static bool Priced(Token t){return t!=null&&(t.EffectiveHoney==1||t.CannotSell==1||t.Liquidity>0&&t.EffectiveSellTax.HasValue);}
  void SellCore(Position p,Token t,double f,string why,bool automatic=false,bool drained=false){if(storageFault||!drained&&(!Timely(t,15)||!Priced(t))||(!string.IsNullOrEmpty(p.EntryPair)&&!ObservationResearch.SamePair(p.EntryPair,p.EntryDex,t)))return;double received=drained||t.EffectiveHoney==1||t.CannotSell==1?0:NetSell(p,t,f),cost=p.Cost*f,total=p.Proceeds+received-(p.InitialCost<=0?p.Cost:p.InitialCost);
   string key=automatic&&f==1&&p.CalibrationKey!=null&&p.CalibrationKey.StartsWith(StrategyKey()+"|",StringComparison.Ordinal)?p.CalibrationKey:null;
   DiagnosticsLog.Write("position_events","carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,"Venda virtual",p.Address,t.Pair,t.Dex,t.Price,f,cost,received,received-cost,total,automatic?why:"Manual",t.Source,t.Seen);var sold=new Trade{MinutesHeld=Math.Max(0,(DateTime.UtcNow-p.Created).TotalMinutes),Strategy=p.Strategy,EntryMC=p.EntryMC,EntryProfile=p.EntryProfile,Engine=p.Engine,Pair=t.Pair,QuoteSource=t.Source,OutcomePnl=f==1?(double?)total:null,CalibrationKey=key,OutcomeWin=key==null?(bool?)null:total>0,Side="Venda virtual",Address=p.Address,Symbol=p.Symbol,Amount=received,Pnl=received-cost,Thesis=why,Time=DateTime.Now,PositionId=p.PositionId,EntryNarrative=p.EntryNarrative};Guard("Registro da saida",()=>{if(SaleFault!=null)SaleFault();RecordExit(p,sold,t,f,drained);});
   // Cash, position and history change here, together. Nothing between these lines asks the disk or the network.
   book.Cash+=received;if(p.InitialCost<=0)p.InitialCost=p.Cost;p.Proceeds+=received;book.History.Add(sold);if(f==1)book.Positions.Remove(p);else{if(!automatic)p.CalibrationKey=null;p.Partial=true;p.Qty*=1-f;p.Cost*=1-f;}SaveBook();if(f==1)Guard("Ficha da operacao",()=>CloseSheet(p,sold,t,p.Qty,received,drained));Log("SIMULACAO: venda "+p.Symbol+" "+USD(received));Event(p.Symbol,p.Address,"Venda simulada, "+Fmt.Signed(received-cost),"arrow-right",received<cost?Theme.Red:Theme.Green,Names.Label(BookName())+", "+Names.Human(why));Notify("Venda simulada: "+p.Symbol+" "+Fmt.Signed(received-cost)+". "+Names.Human(why),"wallet",received<cost?Theme.Red:Theme.Green);}
  async Task SellSelected(double f){
   var manual=books["Legado/manual"];if(!object.ReferenceEquals(book,manual))throw new Exception("Carteiras de estratégia são automáticas. Use F12 na janela principal para pausar tudo.");
   if(positions.SelectedRows.Count==0)return;var p=positions.SelectedRows[0].Tag as Position;if(p==null)return;int stop=stops;
   var known=PositionQuote(p);if(known==null||!known.EffectiveSellTax.HasValue||known.FallbackSellTax.HasValue)await RenewTax(p,known);if(closing)return;Unless(stop);
   var renewed=await RefreshExact(p.Address,p.EntryPair,p.EntryDex);if(closing)return;Unless(stop);
   if(SuspectPool(p)!=null)throw new Exception("O par original aparece sem liquidez. O valor e desconhecido ate a confirmacao na BNB Chain. Nada foi vendido.");
   if(renewed==null)throw new Exception("A cotacao do par original nao foi renovada agora. Nada foi vendido.");
   if(!object.ReferenceEquals(book,manual)||!book.Positions.Contains(p))throw new Exception("Carteira ou posicao alterada durante a consulta. Nada foi vendido.");
   Token t=PositionQuote(p);if(!Timely(t,15)||t.Seen<renewed.Seen||!Priced(t)&&!(t.Liquidity>0))throw new Exception("Sem cotacao atual do par original. Nada foi vendido.");
   if(!Priced(t))throw new Exception("Imposto de venda nao verificado. O resultado seria inventado, entao nada foi vendido. Tente de novo quando a auditoria responder.");
   SellCore(p,t,f,"Saida manual"+(t.FallbackSellTax.HasValue?" (ultimo imposto conhecido)":""));RenderBook();
  }
 }
}
