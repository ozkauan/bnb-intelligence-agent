using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- Laboratory: results of one wallet and one engine version at a time, always with the sample size.
  Sections labPages;FigureStrip labFigures;readonly BarChart[] labCharts=new BarChart[6];Grid mcapGrid;RichTextBox studyReport,chainReport;Label labNote,shadowNote;
  FigureStrip shadowFigures;
  Control BuildLab(){
   strategyStats=G("Carteira","Caixa","Fechadas","Acertos","PnL","Profit factor","Expectativa","Drawdown total","Abertas").Widths(140,70,60,60,70,75,75,85,60).Right(1,2,3,4,5,6,7,8);observationsGrid=G("Hora","Token","Carteira","Decisão registrada","30 min bruto","120 min bruto").Widths(55,75,85,220,110,110).Right(4,5);observationsGrid.Empty="Nenhuma observação nesta versão do motor.";
   labFigures=new FigureStrip(126);shadowFigures=new FigureStrip(126);var charts=new Deck(true,8);string[] titles={"Por estratégia","Distribuição dos resultados","Por hora de fechamento","Por faixa de market cap","Por perfil","Por versão do motor"};
   for(int r=0;r<2;r++){var line=new Deck(false,8);for(int c=0;c<3;c++){var chartBox=labCharts[r*3+c]=new BarChart{Title=titles[r*3+c],BackColor=Theme.Panel};line.Add(Frame(chartBox),1,180);}charts.Add(line,1,130);}charts.Add(Frame(strategyStats),.9,110);
   labNote=L("");researchSummary=L("Observações: aguardando dados");studyReport=R();chainReport=R();shadowNote=L("");
   shadowGrid=G("Versão e perfil","Token","Motivo da rejeição","5 min","15 min","30 min","60 min","120 min","Primeiro gatilho").Widths(100,75,200,60,60,60,60,60,140).Right(3,4,5,6,7);shadowGrid.Empty="Nenhuma oportunidade rejeitada em acompanhamento.";
   mcapGrid=G("Carteira","Versão","Faixa de MC","Compras","Fechadas","Acertos","PnL","Expectativa","Profit factor").Right(3,4,5,6,7,8);mcapGrid.Empty="Nenhuma operação registrada.";
   var wallet=new TextField(400,"Endereço público da BNB Chain");Action follow=delegate{string w=wallet.Text.Trim().ToLowerInvariant();if(!PublicApi.IsAddress(w)){Notify("Informe um endereço completo da BNB Chain.","info",Theme.Amber,false);return;}if(studiesFault)return;var copy=new HashSet<string>(watchList,StringComparer.OrdinalIgnoreCase);bool gone=copy.Remove(w);if(!gone)copy.Add(w);Atomic(Path.Combine(folder,"watch7.txt"),string.Join(Environment.NewLine,copy));watchList=copy;wallet.Text="";Notify(gone?"Carteira retirada da lista":"Carteira seguida na pesquisa","check",Theme.Green,false);RenderResearch();};
   labPages=new Sections(new[]{"Resultados","Observações","Validação","Carteiras observadas","Oportunidades rejeitadas","Faixas de MC","Estratégias"},Stack(charts,labFigures),Stack(Frame(observationsGrid),Strip(researchSummary)),Frame(studyReport,8),Stack(Frame(chainReport,8),Strip(wallet,B("Seguir ou retirar",follow,Tone.Primary,"eye"))),Stack(Frame(shadowGrid),shadowFigures,Strip(shadowNote)),
    Stack(Frame(mcapGrid),Strip(L("Market cap no momento da entrada. Histórico antigo aparece como ND."),B("Exportar CSV",delegate{SaveCsv("bnb-faixas-mc-v60.csv",WriteMcap);},Tone.Quiet,"download"))),BuildStrategies());labPages.Changed=i=>RenderResearch();
   return Stack(labPages,Strip(new Picker(portfolioView,210,"Carteira"),new Picker(researchView,230,"Resultados"),B("Exportar CSV",()=>{},Tone.Quiet,"download").Also(b=>b.Click+=delegate{Ui.Drop(b,Ui.Menu(Ui.Item("Observações, todas as carteiras",ExportObservations),Ui.Item("Operações, todas as carteiras",ExportAllTrades),Ui.Item("Resumo, todas as carteiras",ExportSummary)),b.ClientRectangle);}),labNote));
  }
  void SaveCsv(string name,Action<string> write){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName=name})if(d.ShowDialog(this)==DialogResult.OK){write(d.FileName);Notify("Arquivo salvo: "+Path.GetFileName(d.FileName),"download",Theme.Green,false);}}
  static BarItem Bar(string label,IEnumerable<Trade> group){var a=group.Select(t=>t.OutcomePnl.Value).ToArray();double mean=a.Length==0?0:a.Average();return new BarItem{Label=label,Value=a.Length==0?(double?)null:mean,Text=a.Length==0?Fmt.None:Fmt.Signed(mean),N=a.Length,Tip=new Tip(label).Row("Operações",a.Length.ToString()).Row("Resultado médio",a.Length==0?Fmt.None:Fmt.Signed(mean)).Row("Acertos",a.Length==0?Fmt.None:Fmt.Pct(100.0*a.Count(x=>x>0)/a.Length,0)).Row("Soma",Fmt.Signed(a.Sum()))};}
  void RenderLabCharts(bool current){
   var trades=DashboardTrades(book,current).ToArray();var closed=trades.Where(t=>t.OutcomePnl.HasValue).ToArray();var pnl=closed.Select(t=>t.OutcomePnl.Value).ToArray();var wins=pnl.Where(x=>x>0).ToArray();var losses=pnl.Where(x=>x<0).ToArray();bool few=pnl.Length<20;string note=few?pnl.Length+" de 20, amostra insuficiente":pnl.Length+" operações";
   labNote.Text=few?"Amostra insuficiente: os números descrevem poucas operações e não indicam desempenho futuro.":"Resultado simulado. Não indica desempenho futuro.";labNote.ForeColor=few?Theme.Amber:Theme.Text3;
   labFigures.Set(new Figure("Operações fechadas",pnl.Length.ToString(),null,current?"motor V7.3":"todas as versões"),new Figure("Acertos",pnl.Length==0?Fmt.None:Fmt.Pct(100.0*wins.Length/pnl.Length,0),null,note),new Figure("Profit factor",PaperMath.Factor(pnl),null,note),new Figure("Expectativa",pnl.Length==0?Fmt.None:Fmt.Signed(pnl.Average()),pnl.Length==0?(Color?)null:Sign(pnl.Average()),"por operação"),new Figure("Ganho médio",wins.Length==0?Fmt.None:Fmt.Signed(wins.Average()),wins.Length==0?(Color?)null:Theme.Green,wins.Length+" operações"),new Figure("Perda média",losses.Length==0?Fmt.None:Fmt.Signed(losses.Average()),losses.Length==0?(Color?)null:Theme.Red,losses.Length+" operações"),new Figure("Drawdown máximo",book.Equity.Count<2?Fmt.None:Fmt.Pct(PaperMath.Drawdown(book.Equity.Select(x=>x.Value))),null,"livro completo"));
   Action<int,IEnumerable<BarItem>,string> draw=(i,items,text)=>{labCharts[i].Items=items.ToList();labCharts[i].Note=text;labCharts[i].Invalidate();};
   draw(0,closed.GroupBy(t=>t.Strategy??"Manual").OrderByDescending(g=>g.Count()).Select(g=>Bar(Names.Label(g.Key),g)),"resultado médio");
   double[] edges={-100,-50,-20,-10,0,10,20,50,100};var ranges=new List<BarItem>();for(int i=0;i<=edges.Length;i++){double lo=i==0?double.NegativeInfinity:edges[i-1],hi=i==edges.Length?double.PositiveInfinity:edges[i];int n=closed.Count(t=>{double? pct=OutcomePercent(t);return pct>=lo&&pct<hi;});ranges.Add(new BarItem{Label=i==0?"< -100":i==edges.Length?"> 100":(lo>=0?"+":"")+lo,Value=n,Text=n==0?"":n.ToString(),N=n,Tint=hi<=0?Theme.Red:Theme.Green,Tip=new Tip("Operações entre "+lo+"% e "+hi+"%").Row("Quantidade",n.ToString())});}
   int unknown=closed.Count(t=>!OutcomePercent(t).HasValue);draw(1,closed.Length==0?new BarItem[0]:ranges.Skip(1),"% do valor investido"+(unknown>0?", "+unknown+" sem base":""));
   draw(2,closed.GroupBy(t=>t.Time.ToLocalTime().Hour/4*4).OrderBy(g=>g.Key).Select(g=>Bar(g.Key.ToString("00")+"h a "+(g.Key+4).ToString("00")+"h",g)),"resultado médio");
   draw(3,new[]{"< 30k","30k - 100k","100k - 300k","300k - 1M","1M - 5M",">= 5M","ND"}.Select(band=>Bar(band,closed.Where(t=>PortfolioRules.Band(t.EntryMC)==band))).Where(b=>b.N>0),"resultado médio");
   draw(4,closed.GroupBy(t=>t.EntryProfile??"Sem perfil").OrderBy(g=>g.Key).Select(g=>Bar(g.Key,g)),"resultado médio");
   draw(5,book.History.Where(t=>t.OutcomePnl.HasValue).GroupBy(t=>t.Engine??"Legado").OrderBy(g=>g.Key,StringComparer.Ordinal).Select(g=>Bar(g.Key,g)),"todas as versões");
  }
  // Percent of the money put in the position, found in the matching purchase. Null when the purchase is not in the history.
  double? OutcomePercent(Trade sale){Trade buy=null;foreach(var t in book.History){if(object.ReferenceEquals(t,sale))break;if(t.Side=="Compra virtual"&&!string.IsNullOrEmpty(t.Address)&&string.Equals(t.Address,sale.Address,StringComparison.OrdinalIgnoreCase))buy=t;}return buy==null||!(buy.Amount>0)?null:sale.OutcomePnl/buy.Amount*100;}
  void RenderShadow(){
   if(shadowGrid==null)return;shadowGrid.Sync(shadows.Concat(shadowCompleted).OrderByDescending(x=>x.Started).Take(90).Select(a=>{var row=new GridRow(a,StudyRules.Version(a)+" "+Names.Label(a.Profile),a.Symbol,Names.Human(string.IsNullOrEmpty(a.Experiment)?a.Reason:a.Experiment+" (teste)"),ShadowReturn(a,5),ShadowReturn(a,15),ShadowReturn(a,30),ShadowReturn(a,60),ShadowReturn(a,120),Names.Human(a.Barrier));int c=3;foreach(int h in new[]{5,15,30,60,120}){double? v;if(a.Raw.TryGetValue(h.ToString(),out v))row.Tint(c,Sign(v));c++;}return row;}).ToArray());
   var all=shadows.Concat(shadowCompleted).ToArray();int inherited=all.Count(x=>x.Started.ToUniversalTime()<sessionStarted);
   shadowFigures.Set(new Figure("Em acompanhamento",shadows.Count(StudyRules.Current)+" de 60",null,"vagas comuns: 48","Doze vagas ficam para quase aprovados: sem setup, esperando gráfico, transferências ou segunda cotação."),new Figure("Herdadas",inherited.ToString(),null,"de sessões anteriores"),new Figure("Iniciadas agora",shadowStarted.ToString(),null,"nesta sessão"),new Figure("Tentativas sem vaga",shadowSkipped.ToString(),null,"repetem a cada ciclo","O mesmo contrato tenta de novo a cada ciclo. Este número não conta oportunidades."),new Figure("Contratos sem vaga",shadowRefused.Count.ToString(),shadowRefused.Count>0?Theme.Amber:(Color?)null,"únicos, fora do estudo"),new Figure("Repetições",(shadowSkipped-shadowRefused.Count).ToString(),null,"mesmo contrato"),new Figure("Simuláveis",all.Count(x=>x.Qty.HasValue)+" de "+all.Length,null,"com imposto conhecido","Nas demais falta um dado ou a venda é bloqueada: não há resultado líquido possível."),new Figure("Com saída estimada",all.Count(x=>x.LastNet.HasValue).ToString(),null,"na última leitura","Preço, liquidez e imposto permitiam calcular a venda."));
   shadowNote.Text="Hipóteses sobre tokens rejeitados, sem ordens. Os horizontes mostram o preço bruto e * marca amostra com ressalva. Uma alta posterior não é lucro perdido: só conta quando a saída era possível depois dos custos. Contratos que ficaram sem vaga não entram, então a amostra não representa todas as rejeições."+(shadowFault?" Gravação indisponível.":"");
  }
  void RenderMcap(){
   var rows=new List<GridRow>();foreach(var item in books)foreach(var g in item.Value.History.GroupBy(t=>(t.Engine??"Legado")+"|"+PortfolioRules.Band(t.EntryMC))){var a=g.ToArray();var closed=a.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.OutcomePnl.Value).ToArray();var k=g.Key.Split('|');double pnl=a.Sum(t=>t.Pnl??0);rows.Add(new GridRow(item.Key+g.Key,Names.Label(item.Key),k[0],k[1],a.Count(t=>t.Side=="Compra virtual"),closed.Length,closed.Length==0?Fmt.None:Fmt.Pct(100.0*closed.Count(x=>x>0)/closed.Length,0),Fmt.Signed(pnl),closed.Length==0?Fmt.None:Fmt.Signed(closed.Average()),PaperMath.Factor(closed)).Tint(6,Sign(pnl)));}mcapGrid.Sync(rows);
  }

  // ---- Replay
  Control BuildReplay(){
   replayGrid=G("Carteira","Período","Fechadas","Acertos","PnL","PnL com abertas","Profit factor","Expectativa","Drawdown","Abertas","Parciais","Compras / observadas","Lacunas").Widths(120,95).Right(2,3,4,5,6,7,8,9,10,11,12);replayGrid.Empty="Execute o replay para comparar os 70% iniciais, os 30% finais e um cenário de estresse com as capturas deste PC.";replayState=L("Replay: aguardando capturas locais");
   var note=L("Usa a mesma decisão do agente: observação, fila, venda parcial, trailing e limites de risco. Lacunas são mais de 60 s sem preço de uma posição. Não indica lucro futuro.");
   return Stack(Frame(replayGrid),Strip(B("Executar replay 70/30",RunReplay,Tone.Primary,"play"),B("Exportar capturas",ExportFrames,Tone.Quiet,"download"),B("Testar falhas",RunDiagnostics,Tone.Quiet,"flask-conical"),replayState),Strip(note));
  }
 }
}
