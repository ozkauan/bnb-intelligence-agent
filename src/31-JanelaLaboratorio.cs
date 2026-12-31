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
  bool ResearchCurrent(){return researchView!=null&&researchView.SelectedIndex==0;}
  IEnumerable<Trade> DashboardTrades(Book b,bool current){return b.History.Where(x=>!current||x.Engine==ObservationResearch.CurrentEngine);}
  string DisplayReturn(Observation o,int mins){var value=mins==30?o.Return30:o.Return120;string state=ObservationResearch.State(o,mins);return (value.HasValue?P(value):"ND")+(state=="Comparavel (bruto)"?"":" | "+state);}
  void RenderResearch(){
   if(strategyStats==null||observationsGrid==null)return;bool current=ResearchCurrent();
   if(regimeLabel!=null){var active=tokens.Values.Where(t=>Fresh(t)&&t.Change.HasValue).ToArray();regimeLabel.Text=active.Length<5?"Amplitude do scanner: ND":"Amplitude local: "+P(100.0*active.Count(t=>t.Change>0)/active.Length)+" subindo em 5 min (n="+active.Length+"). Não indica ciclo do mercado.";}
   if(replayState!=null&&replayGrid.RowCount==0)replayState.Text="Capturas locais: "+frames.Count+(frames.Count==0?", sem histórico":", de "+frames.First().Time.ToLocalTime().ToString("g")+" a "+frames.Last().Time.ToLocalTime().ToString("g"))+(replayIssue==null?"":". "+replayIssue);
   if(!Showing("Laboratório"))return;
   switch(labPages.Index){
    case 0:RenderLabCharts(current);var stats=new List<GridRow>();foreach(var item in books){if(current&&PaperProfile.Find(item.Key)==null&&item.Key!=PortfolioRules.Shared)continue;var b=item.Value;var trades=DashboardTrades(b,current).ToArray();var outcomes=trades.Where(x=>x.OutcomePnl.HasValue).Select(x=>x.OutcomePnl.Value).ToArray();double pnl=trades.Sum(x=>x.Pnl??0);
      stats.Add(new GridRow(item.Key,Names.Label(item.Key),Fmt.Money(b.Cash),outcomes.Length,outcomes.Length==0?"ND":P(100.0*outcomes.Count(x=>x>0)/outcomes.Length),Fmt.Signed(pnl),PaperMath.Factor(outcomes),outcomes.Length==0?"ND":Fmt.Signed(outcomes.Average()),b.Equity.Count<2?"ND":P(PaperMath.Drawdown(b.Equity.Select(x=>x.Value))),b.Positions.Count).Tint(4,Sign(pnl)));}strategyStats.Sync(stats);break;
    case 1:RenderObservations(current);break;case 2:SetText(studyReport,StudyText());break;case 3:SetText(chainReport,"Lista local: "+watchList.Count+"\n"+string.Join("\n",watchList.Take(60))+"\n"+WalletReport());break;case 4:RenderShadow();break;case 5:RenderMcap();break;case 6:RenderRules();break;case 12:RenderRound();break;case 7:RenderStrategies();break;case 8:RenderEvolution();break;case 9:RenderSize();break;case 10:RenderFilters();break;case 11:RenderChainStudies();break;
   }
  }
  void RenderObservations(bool current){
   var recent=books.SelectMany(k=>k.Value.Observations.Where(o=>!current||o.Engine==ObservationResearch.CurrentEngine).Select(o=>new{Book=k.Key,Obs=o})).ToArray();
   observationsGrid.Sync(recent.OrderByDescending(x=>x.Obs.Time).Take(400).Select(x=>{var o=x.Obs;return new GridRow(o,o.Time.ToLocalTime().ToString("HH:mm"),o.Symbol,Names.Label(x.Book),Names.Human(o.Reason),Names.Human(DisplayReturn(o,30)),Names.Human(DisplayReturn(o,120))).Tint(4,Sign(o.Return30)).Tint(5,Sign(o.Return120)).Tip(3,Names.Human(o.Reason)).Tip(4,Names.Human(ObservationResearch.State(o,30))).Tip(5,Names.Human(ObservationResearch.State(o,120)));}).ToArray());
   int good=recent.Count(x=>ObservationResearch.GoodState(ObservationResearch.State(x.Obs,30))),miss=recent.Count(x=>x.Obs.Kind=="Ordem perdida"),runners=recent.Count(x=>ObservationResearch.MissedRunner(x.Obs));
   int unique=recent.Where(x=>ObservationResearch.GoodState(ObservationResearch.State(x.Obs,30))).Select(x=>ObservationResearch.Key(x.Obs.Address,x.Obs.Pair,x.Obs.Dex)+"|"+x.Obs.QuoteSeen.Ticks).Distinct().Count();
   researchSummary.Text=recent.Length+" registros na janela ativa. Comparáveis em 30 min: "+good+" ("+unique+" cotações únicas). Ordens perdidas: "+miss+". Rejeitadas que subiram 30% ou mais: "+runners+" (preço bruto, não lucro executável). "+followState+". O CSV inclui os arquivos completos.";
  }
  MarketSample Sample(Token t){
   return new MarketSample{Address=t.Address,Symbol=t.Symbol,Pair=t.Pair,Dex=t.Dex,Seen=t.Seen,Price=t.Price??0,Liquidity=t.Liquidity??0,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells,Opportunity=t.Opportunity,BuyTax=t.EffectiveBuyTax,SellTax=t.EffectiveSellTax,Blocked=t.EffectiveHoney==1||t.CannotSell==1,Alert=t.Blocked||t.Mint==1||t.Blacklist==1};
  }
  MarketFrame Capture(IEnumerable<Token> source,bool tick){
   var frame=new MarketFrame{Time=DateTime.UtcNow,Key=ReplayKey(),Tick=tick,Schema=ReplayEngine.Schema};string prev=overrideMode;
   try{foreach(var t in source){
    overrideMode=PortfolioRules.Shared;var x=Sample(t);x.Setup=Strategy(t);x.Profile=EntryProfile(t);x.MaxMinutes=DurationFor(x.Setup);
    foreach(var name in ProfileNames.Concat(new[]{PortfolioRules.Shared})){overrideMode=name;if(MarketReject(t)==null)x.Eligible.Add(name);}frame.Rows.Add(x);
   }}finally{overrideMode=prev;}
   // Exits read the original pair and the renewed sell check, which may differ from the token's current row.
   foreach(var p in books.Values.SelectMany(b=>b.Positions).Where(p=>!string.IsNullOrEmpty(p.EntryPair))){
    var pool=SuspectPool(p);bool lost=Drained(p)!=null;var t=pool!=null?pool.Last:PositionQuote(p);if(pool==null&&!Fresh(t))continue;var x=Sample(t);if(lost)x.Blocked=x.Alert=true;else x.Suspect=pool!=null;if(x.Suspect&&p.Suspicion!=null){x.SuspectSince=p.Suspicion.Since.ToUniversalTime();var read=p.Suspicion.LastReading.ToUniversalTime();if(read>x.Seen)x.Seen=read;}string key=ObservationResearch.Key(t);
    var row=frame.Rows.FirstOrDefault(y=>ObservationResearch.Key(y.Address,y.Pair,y.Dex)==key);
    if(row==null)frame.Rows.Add(x);else{row.Blocked|=x.Blocked;row.Alert|=x.Alert;row.Suspect=x.Suspect;row.SuspectSince=x.SuspectSince;if(pool!=null&&x.Seen>row.Seen)row.Seen=x.Seen;row.SellTax=x.SellTax??row.SellTax;}
   }
   return frame;
  }
  void KeepFrame(MarketFrame frame){if(frame.Rows.Count==0)return;frames.Add(frame);TrimFrames(frames);SaveFrame(frame);}
  public static void TrimFrames(List<MarketFrame> list){
   int full=list.Count(x=>!x.Tick),ticks=list.Count-full,i=0;while(full>3000||ticks>20000){if(list[i++].Tick)ticks--;else full--;}list.RemoveRange(0,i);
  }
  void CaptureFrame(){
   if(storageFault||strategyMode==null||DateTime.UtcNow-lastFrame<TimeSpan.FromSeconds(20))return;lastFrame=DateTime.UtcNow;
   KeepFrame(Capture(tokens.Values.Where(t=>Fresh(t)&&t.Price.HasValue).OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>t.Opportunity).Take(90),false));
  }
  void CaptureTick(IEnumerable<string> ids){
   if(storageFault||strategyMode==null)return;var rows=new List<Token>();
   foreach(var id in ids){Token t;if(tokens.TryGetValue(id,out t)&&Timely(t,20))rows.Add(t);}KeepFrame(Capture(rows,true));
  }
  public static int SplitAt(MarketFrame[] data,double share){
   int target=(int)(data.Count(x=>!x.Tick)*share),full=0;for(int i=0;i<data.Length;i++)if(!data[i].Tick&&full++==target)return i;return data.Length;
  }
  ReplaySettings ReplayConfig(string name){
   return new ReplaySettings{Amount=(double)amount.Value,Gas=(double)gas.Value,Fee=(double)fee.Value,Slip=(double)slip.Value,Tolerance=(double)slip.Value,TakeProfit=(double)autoTP.Value,Stop=(double)autoSL.Value,Trail=(double)trailGap.Value,Dynamic=dynamicExit.Checked,
    Exposure=(double)exposure.Value,MaxDrawdown=(double)ddLimit.Value,DailyLoss=(double)dailyLoss.Value,LossStreak=(int)lossStreak.Value,MaxPositions=MaxPositions(name)};
  }
  void RunReplay(){
   var same=frames.Where(x=>x.Key==ReplayKey()).ToArray();var data=same.Where(x=>x.Schema==ReplayEngine.Schema).OrderBy(x=>x.Time).ToArray();replayGrid.Rows.Clear();
   int full=data.Count(x=>!x.Tick),old=same.Length-data.Length;string skipped=old==0?"":" | "+old+" capturas antigas ignoradas (sem dados da fila)";
   if(full<20){replayState.Text="Replay: "+full+"/20 ciclos com parametros atuais. Amostra minima operacional, nao estatistica."+skipped;return;}
   int cut=SplitAt(data,.7),blind=0;foreach(var name in ActiveBookNames())foreach(var part in new[]{new{Label="Inicial 70%",Frames=data.Take(cut),Stress=false},new{Label="Posterior 30%",Frames=data.Skip(cut),Stress=false},new{Label="Stress 30%",Frames=data.Skip(cut),Stress=true}}){
    var config=ReplayConfig(name);var result=ReplayEngine.Run(part.Frames,name,part.Label,part.Stress?config.Stress():config);blind+=result.Blind;
    int row=replayGrid.Rows.Add(Names.Label(name),part.Label,result.Closed,result.Closed==0?"ND":P(100.0*result.Wins/result.Closed),USD(result.Pnl),result.Complete?USD(result.Equity-result.Initial):"ND",PaperMath.Factor(result.Outcomes),result.Closed==0?"ND":USD(result.Pnl/result.Closed),P(result.Drawdown),result.Open,result.Partials,result.Filled+"/"+result.Watched,result.Missing);
    replayGrid.Rows[row].Cells[2].ToolTipText=Reasons(result.Exits);replayGrid.Rows[row].Cells[11].ToolTipText=Reasons(result.Losses);
   }replayState.Text=full+" ciclos + "+(data.Length-full)+" leituras do monitor | "+blind+" ordens sem captura na janela | stress posterior: gas +50%, taxa +25%, desvio 2x"+skipped;
  }
  static string Reasons(Dictionary<string,int> map){return map.Count==0?"Nenhum registro":string.Join("\n",map.OrderByDescending(x=>x.Value).Select(x=>x.Value+" | "+x.Key));}
  void ExportFrames(){using(var d=new SaveFileDialog{Filter="JSON|*.json",FileName="bnb-replay-v5.json"})if(d.ShowDialog()==DialogResult.OK){using(var writer=new StreamWriter(d.FileName,false,new UTF8Encoding(true))){writer.Write("[");for(int i=0;i<frames.Count;i++){if(i>0)writer.Write(",");writer.Write(js.Serialize(frames[i]));}writer.Write("]");}}}
 }
}
