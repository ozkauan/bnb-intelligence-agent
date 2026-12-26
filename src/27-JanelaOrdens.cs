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
  bool BuyCore(Token t,double a,string why,string key=null,string strategy=null){if(storageFault||!Timely(t,12)||!PoolIdentity.Executable(t)||!ObservationResearch.MarketQuote(t)||t.Blocked||book.Positions.Any(p=>p.Address==t.Address)||!(t.Liquidity>0)||a>book.Cash||a<=0||NetBuy(t,a)<=0)return false;DiagnosticsLog.Write("position_events","carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,"Compra virtual",t.Address,t.Pair,t.Dex,t.Price,1,a,NetBuy(t,a),null,null,strategy??"Manual",t.Source,t.Seen);book.Cash-=a;book.Positions.Add(new Position{Address=t.Address,LastSellTax=t.EffectiveSellTax,EntryPrice=t.Price,EntryTop=t.RecentSecurity?t.EffectiveTop:null,EntryVolume=t.Volume,MaxMinutes=DurationFor(strategy),Symbol=t.Symbol,Qty=NetBuy(t,a)/t.Price.Value,Cost=a,Thesis=why,Created=DateTime.UtcNow,CalibrationKey=key,Strategy=strategy,InitialCost=a,EntryLiquidity=t.Liquidity??0,EntryMC=t.MC,EntryProfile=strategy==null?null:EntryProfile(t),EntryPair=t.Pair,EntryDex=t.Dex,Engine=ObservationResearch.CurrentEngine});book.History.Add(new Trade{Strategy=strategy,EntryMC=t.MC,EntryProfile=strategy==null?null:EntryProfile(t),Engine=ObservationResearch.CurrentEngine,Pair=t.Pair,QuoteSource=t.Source,Side="Compra virtual",Address=t.Address,Symbol=t.Symbol,Amount=a,Thesis=why,Time=DateTime.Now});SaveBook();Log("SIMULACAO: compra "+t.Symbol+" "+USD(a));return true;}
  bool ordering;
  async Task ManualOrder(Func<Task> order){if(ordering)return;ordering=true;try{await order();}catch(Exception e){if(!closing){Log(e.Message);MessageBox.Show(e.Message,"BNB Agent");}}finally{ordering=false;}}
  async Task RefreshExact(string ca,string pair,string dex){
   var batch=await Task.Run(()=>PublicApi.FetchQuoteBatch(new[]{ca}));if(closing)return;
   var t=batch.Rows.Where(x=>ObservationResearch.MarketQuote(x)&&(string.IsNullOrEmpty(pair)||ObservationResearch.SamePair(pair,dex,x))).OrderByDescending(x=>x.Liquidity).FirstOrDefault();
   if(t==null&&!string.IsNullOrEmpty(pair))t=await Task.Run(()=>PublicApi.ExactPool(ca,pair,dex));if(closing||t==null)return;
   TrackQuotes(new[]{t},"Ordem manual");Token current;if(!tokens.TryGetValue(ca,out current)||ObservationResearch.SamePair(current.Pair,current.Dex,t))Merge(t);
  }
  async Task Buy(){if(!object.ReferenceEquals(book,books["Legado/manual"]))throw new Exception("Para operacoes manuais, selecione Legado/manual; carteiras experimentais sao automaticas.");if(string.IsNullOrWhiteSpace(thesis.Text))throw new Exception("Registre a tese antes da simulacao.");if(selected==null)throw new Exception("Selecione um token no Radar.");string ca=selected.Address,why=thesis.Text;double size=(double)amount.Value;await RefreshExact(ca,selected.Pair,selected.Dex);if(closing)return;Token t;tokens.TryGetValue(ca,out t);if(!object.ReferenceEquals(book,books["Legado/manual"]))throw new Exception("Carteira alterada durante a consulta. Nada foi simulado.");if(t==null||!BuyCore(t,size,why))throw new Exception("Cotacao antiga, alerta critico, saldo insuficiente ou valor nao cobre custos.");RenderBook();}
  void SellCore(Position p,Token t,double f,string why,bool automatic=false){if(storageFault||!Timely(t,15)||(!string.IsNullOrEmpty(p.EntryPair)&&!ObservationResearch.SamePair(p.EntryPair,p.EntryDex,t)))return;double received=t.EffectiveHoney==1||t.CannotSell==1?0:NetSell(p,t,f),cost=p.Cost*f;book.Cash+=received;if(p.InitialCost<=0)p.InitialCost=p.Cost;p.Proceeds+=received;double total=p.Proceeds-p.InitialCost;
   string key=automatic&&f==1&&p.CalibrationKey!=null&&p.CalibrationKey.StartsWith(StrategyKey()+"|",StringComparison.Ordinal)?p.CalibrationKey:null;
   DiagnosticsLog.Write("position_events","carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,"Venda virtual",p.Address,t.Pair,t.Dex,t.Price,f,cost,received,received-cost,total,automatic?why:"Manual",t.Source,t.Seen);book.History.Add(new Trade{MinutesHeld=Math.Max(0,(DateTime.UtcNow-p.Created).TotalMinutes),Strategy=p.Strategy,EntryMC=p.EntryMC,EntryProfile=p.EntryProfile,Engine=p.Engine,Pair=t.Pair,QuoteSource=t.Source,OutcomePnl=f==1?(double?)total:null,CalibrationKey=key,OutcomeWin=key==null?(bool?)null:total>0,Side="Venda virtual",Address=p.Address,Symbol=p.Symbol,Amount=received,Pnl=received-cost,Thesis=why,Time=DateTime.Now});if(f==1)book.Positions.Remove(p);else{if(!automatic)p.CalibrationKey=null;p.Partial=true;p.Qty*=1-f;p.Cost*=1-f;}SaveBook();Log("SIMULACAO: venda "+p.Symbol+" "+USD(received));}
  async Task SellSelected(double f){if(!object.ReferenceEquals(book,books["Legado/manual"]))throw new Exception("Carteiras de estratégia são automáticas. Use F12 na janela principal para pausar tudo.");if(positions.SelectedRows.Count==0)return;var p=positions.SelectedRows[0].Tag as Position;if(p==null)return;await RefreshExact(p.Address,p.EntryPair,p.EntryDex);if(closing)return;if(!object.ReferenceEquals(book,books["Legado/manual"])||!book.Positions.Contains(p))throw new Exception("Carteira ou posicao alterada durante a consulta. Nada foi vendido.");Token t=PositionQuote(p);if(!Timely(t,15)||(!t.Blocked&&(!t.Liquidity.HasValue||t.Liquidity<=0)))throw new Exception("Atualize a cotacao do par original antes de simular a venda.");SellCore(p,t,f,"Saida manual");RenderBook();}
 }
}
