using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- Portfolio. One wallet at a time: experimental wallets are never added together.
  Sections portfolioPages;FigureStrip bookFigures;LineChart equityChart,pnlChart,compareChart;Grid walletGrid;TextField historySearch,thesisField;ComboBox historySide;Label ticketState,historyCount,bookState;readonly ActionButton[] periodButtons=new ActionButton[4];int period=3;
  static readonly double[] PeriodDays={1,7,30,36500};
  Control BuildPortfolio(){
   positions=G("Token","Entrada","Preço entrada","Preço atual","Investido","Saída est.","PnL","PnL %","Tempo","Estratégia","Stop","Liquidez").Widths(80,70,75,75,65,70,65,60,55,90,95,105).Right(2,3,4,5,6,7);positions.Empty="Nenhuma posição aberta nesta carteira.";
   positions.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0)OpenPosition(positions.Rows[e.RowIndex].Tag as Position);};positions.CellMouseClick+=delegate(object s,DataGridViewCellMouseEventArgs e){if(e.Button!=MouseButtons.Right||e.RowIndex<0)return;positions.ClearSelection();positions.Rows[e.RowIndex].Selected=true;PositionMenu(positions.Rows[e.RowIndex].Tag as Position);};
   history=G("Data","Token","Operação","Valor","PnL","PnL posição","Estratégia","Perfil","MC entrada","Duração","Motivo").Widths(75,75,75,60,60,65,90,70,65,60,170).Right(3,4,5,8);history.Empty="Nenhuma operação com esses filtros.";history.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0)TradeDetail(history.Rows[e.RowIndex].Tag as Trade);};
   bookFigures=new FigureStrip(126);equityChart=new LineChart{Title="Patrimônio",BackColor=Theme.Panel};pnlChart=new LineChart{Title="PnL realizado acumulado",EmptyText="Nenhuma venda neste período",BackColor=Theme.Panel};compareChart=new LineChart{Title="Variação de cada carteira no período",BackColor=Theme.Panel,Format=v=>Fmt.Change(v),Base=0};
   var names=new[]{"24h","7 dias","30 dias","Tudo"};for(int i=0;i<4;i++){int n=i;periodButtons[i]=B(names[i],()=>{period=n;foreach(var b in periodButtons){b.On=b==periodButtons[n];b.Invalidate();}RenderBook();});periodButtons[i].On=i==period;periodButtons[i].Margin=Theme.Pad(0,0,4,0);}
   bookState=L("");var charts=new Deck(false,8);charts.Add(Frame(equityChart),1.5,220).Add(Frame(pnlChart),1,200);var overview=new Deck(true,8);var open=Stack(Frame(positions),Strip(Heading("Posições abertas"),B("Investigar",()=>OpenPosition(Picked()),Tone.Quiet,"crosshair"),B("Vender 50%",async delegate{await ManualOrder(()=>SellSelected(.5));}),B("Vender tudo",async delegate{await ManualOrder(()=>SellSelected(1));}),L("A venda manual vale só para a carteira Legado/manual.")));overview.Add(charts,1,150).Add(open,1.1,150);
   historySearch=new TextField(210,"Token, contrato ou motivo","search");historySearch.Box.TextChanged+=delegate{RenderHistory();};historySide=Choice("Todas","Compras","Vendas","Vendas com lucro","Vendas com perda");historySide.SelectedIndex=0;historySide.SelectedIndexChanged+=delegate{RenderHistory();};historyCount=L("");
   var past=Stack(Frame(history),Strip(historySearch,new Picker(historySide,190,"Mostrar"),B("Exportar esta carteira (CSV)",Export,Tone.Quiet,"download"),B("Exportar todas (CSV)",ExportAllTrades,Tone.Quiet,"download"),historyCount));
   thesisField=new TextField(420,"Por que esta compra faz sentido?");thesis=thesisField.Box;selection.AutoSize=quote.AutoSize=true;selection.Font=Theme.Ui(15,true);selection.ForeColor=Theme.Text;quote.Font=Theme.Ui(13);quote.ForeColor=Theme.Text2;quote.MaximumSize=new Size(Theme.S(620),0);ticketState=L("");ticketState.MaximumSize=new Size(Theme.S(620),0);
   var form=new TableLayoutPanel{ColumnCount=2,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Theme.Panel,Padding=Theme.Pad(16,12,16,12)};var formPage=new Panel{AutoScroll=true,BackColor=Theme.Panel};formPage.Controls.Add(form);Theme.DarkScroll(formPage);form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Theme.S(150)));form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));Action<string,Control> row=(label,c)=>{form.Controls.Add(L(label,13));c.Margin=Theme.Pad(0,3,0,9);form.Controls.Add(c);};
   row("Token",selection);row("Valor da entrada",new NumberField(amount,120,"US$"));row("Taxa por lado",new NumberField(fee,120,"%"));row("Gas por lado",new NumberField(gas,120,"US$"));row("Desvio de preço",new NumberField(slip,120,"%"));row("Tese",thesisField);row("Estimativa",quote);row("",B("Simular compra",async delegate{await ManualOrder(Buy);},Tone.Primary,"wallet"));row("",ticketState);
   ticketState.Text="A compra é virtual e entra só na carteira Legado/manual. Antes de registrar, o programa renova a cotação, consulta o contrato e recusa quando algum dado falta. Valor, taxa, gas e desvio são os mesmos do agente: alterar qualquer um pausa o Auto Paper.";
   walletGrid=G("Carteira","Caixa","Abertas","Fechadas","Acertos","PnL realizado","Profit factor","Drawdown").Widths(130,70,60,60,60,80,80,70).Right(1,2,3,4,5,6,7);var compare=new Deck(true,8);compare.Add(Frame(compareChart),1.1,160).Add(Frame(walletGrid),1,140);
   portfolioPages=new Sections(new[]{"Visão geral","Histórico","Ordem manual","Comparar carteiras"},overview,past,Frame(formPage),compare);portfolioPages.Changed=i=>RenderBook();
   var bar=Strip(new Picker(portfolioView,210,"Carteira"),periodButtons[0],periodButtons[1],periodButtons[2],periodButtons[3],bookState);return Stack(portfolioPages,bar,bookFigures);
  }
  Position Picked(){return positions.SelectedRows.Count==0?null:positions.SelectedRows[0].Tag as Position;}
  void OpenPosition(Position p){if(p==null){Notify("Selecione uma posição na tabela.","info",Theme.Cyan,false);return;}OpenAddress(p.Address);}
  void PositionMenu(Position p){if(p==null)return;bool manual=Convert.ToString(portfolioView.SelectedItem)=="Legado/manual";Ui.Menu(Ui.Head(p.Symbol),Ui.Item("Investigar",()=>OpenPosition(p)),Ui.Item("Copiar contrato",()=>CopyText(p.Address,"Contrato copiado")),Ui.Item("Ver registro da entrada",()=>Say((p.Thesis??"Sem registro")+"\n\nEntrada "+p.Created.ToLocalTime().ToString("g")+"\nPool "+(p.EntryPair??Fmt.None)+"\nPerfil "+(p.EntryProfile??"manual")+"\nPrazo "+StudyRules.Duration(p.MaxMinutes)+" min",p.Symbol)),Ui.Line(),Ui.Item("Vender 50%",async delegate{await ManualOrder(()=>SellSelected(.5));},false,manual),Ui.Item("Vender tudo",async delegate{await ManualOrder(()=>SellSelected(1));},false,manual)).Show(Cursor.Position);}
  void TradeDetail(Trade t){if(t==null)return;Say("Operação: "+t.Side+"\nData: "+t.Time.ToString("g")+"\nContrato: "+(t.Address??Fmt.None)+"\nPool: "+(t.Pair??Fmt.None)+"\nFonte do preço: "+(t.QuoteSource??Fmt.None)+"\nValor: "+Fmt.Money(t.Amount)+"\nPnL desta venda: "+Fmt.Signed(t.Pnl)+"\nPnL da posição encerrada: "+Fmt.Signed(t.OutcomePnl)+"\nMarket cap na entrada: "+Fmt.Full(t.EntryMC)+"\nEstratégia: "+(t.Strategy??"Manual")+"\nPerfil: "+(t.EntryProfile??Fmt.None)+"\nVersão do motor: "+(t.Engine??"Legado")+"\n\n"+Names.Human(t.Thesis),t.Symbol);}

  static Color Sign(double? v){return !v.HasValue?Theme.Text3:v>0?Theme.Green:v<0?Theme.Red:Theme.Text2;}
  string LiquidityState(Position p,Token t){var x=SuspectPool(p);if(x!=null)return Drained(p)!=null?"Zerada, confirmada":"Suspeita";if(t==null)return "Sem cotação";if(p.EntryLiquidity>0&&t.Liquidity<p.EntryLiquidity*.5)return "Caiu "+Fmt.Pct(100-100*t.Liquidity/p.EntryLiquidity,0);return Fmt.Usd(t.Liquidity);}
  string StopText(Position p){return dynamicExit.Checked&&p.Partial?"Trailing "+Fmt.Pct(p.PeakPnl-(double)trailGap.Value):"-"+autoSL.Value.ToString("0")+"% líquido";}
  // Rows of the positions are always current, because the manual sale reads the selected one. The rest is drawn only when visible.
  void RenderBook(){
   if(positions==null||history==null||bookState==null)return;double equity=book.Cash,cost=0,exposed=0;bool complete=true;var rows=new List<GridRow>();
   foreach(var p in book.Positions){Token t=PositionQuote(p);double? value=null;if(Timely(t,15)&&Priced(t)){value=NetSell(p,t,1);equity+=value.Value;}else complete=false;cost+=p.Cost;exposed+=Math.Max(p.Cost,value??0);double? pnl=value-p.Cost;string liquidity=LiquidityState(p,t);
    rows.Add(new GridRow(p,p.Symbol,p.Created.ToLocalTime().ToString("dd/MM HH:mm"),Fmt.Price(p.EntryPrice),t==null?Fmt.None:Fmt.Price(t.Price),Fmt.Money(p.Cost),Fmt.Money(value),Fmt.Signed(pnl),Fmt.Change(pnl/p.Cost*100),Fmt.Span(DateTime.UtcNow-p.Created),Names.Label(p.Strategy??"Manual"),StopText(p),liquidity).Tint(6,Sign(pnl)).Tint(7,Sign(pnl)).Tint(11,liquidity.StartsWith("Suspeita",StringComparison.Ordinal)||liquidity.StartsWith("Zerada",StringComparison.Ordinal)?Theme.Red:liquidity=="Sem cotação"||liquidity.StartsWith("Caiu",StringComparison.Ordinal)?Theme.Amber:Theme.Text2).Tip(5,value.HasValue?"Valor estimado depois de taxa, gas, desvio, imposto e impacto no pool.":"Sem preço ou imposto confirmado: o valor é desconhecido, não zero."));}
   positions.Sync(rows);UpdateMetrics();if(!Showing("Portfólio"))return;
   double realized=book.History.Sum(x=>x.Pnl??0);double? open=complete?(double?)(equity-book.Cash-cost):null,draw=complete&&Peak()>0?(double?)Math.Max(0,(1-equity/Peak())*100):null;string issue=BookIssue(book,InitialCash(BookName()));
   bookFigures.Set(new Figure("Patrimônio",complete?Fmt.Money(equity):Fmt.None,null,complete?"com saída estimada":"posição sem preço"),new Figure("Caixa",Fmt.Money(book.Cash)),new Figure("Capital usado",Fmt.Money(cost)),new Figure("PnL aberto",Fmt.Signed(open),Sign(open)),new Figure("PnL realizado",Fmt.Signed(realized),Sign(realized)),new Figure("PnL hoje",Fmt.Signed(dayPnl),Sign(dayPnl),"vendas do dia"),new Figure("Drawdown",Fmt.Pct(draw),draw>=(double)ddLimit.Value?Theme.Red:(Color?)null,"limite "+ddLimit.Value+"%"),new Figure("Exposição",Fmt.Money(exposed),exposed>(double)exposure.Value?Theme.Red:(Color?)null,"limite "+Fmt.Money((double)exposure.Value)),new Figure("Posições",book.Positions.Count+" de "+MaxPositions(BookName())));
   bookState.Text=issue==null?"":"Divergência no livro: "+Names.Human(issue)+". Novas entradas bloqueadas.";bookState.ForeColor=Theme.Red;
   var from=DateTime.UtcNow.AddDays(-PeriodDays[period]);
   if(portfolioPages.Index==0){
    equityChart.Series=new List<LineSeries>{new LineSeries{Name=Names.Label(BookName()),Tint=Theme.Gold,Area=true,Points=Thin(book.Equity,from,v=>v)}};equityChart.Note="valores registrados, saída estimada após custos";equityChart.Invalidate();
    double sum=0;var points=book.History.Where(h=>h.Pnl.HasValue&&h.Time.ToUniversalTime()>=from).OrderBy(h=>h.Time).Select(h=>new KeyValuePair<DateTime,double>(h.Time.ToUniversalTime(),sum+=h.Pnl.Value)).ToList();if(points.Count>0)points.Insert(0,new KeyValuePair<DateTime,double>(points[0].Key.AddMinutes(-1),0));
    pnlChart.Base=0;pnlChart.Series=new List<LineSeries>{new LineSeries{Name="PnL",Tint=sum<0?Theme.Red:Theme.Green,Points=points.ToArray()}};pnlChart.Note=points.Count>1?points.Count-1+" vendas":"";pnlChart.Invalidate();
   }else if(portfolioPages.Index==1)RenderHistory();else if(portfolioPages.Index==3)RenderCompare(from);
  }
  double Peak(){return Math.Max(book.HighWater,book.Cash+book.Positions.Sum(p=>p.Cost));}
  // At most 600 points: enough for the widest screen. The first and the last are always kept.
  static KeyValuePair<DateTime,double>[] Thin(List<EquityPoint> all,DateTime from,Func<double,double> map){
   int start=all.FindIndex(p=>p.Time.ToUniversalTime()>=from);if(start<0)return new KeyValuePair<DateTime,double>[0];int n=all.Count-start,step=Math.Max(1,n/600);var list=new List<KeyValuePair<DateTime,double>>();
   for(int i=start;i<all.Count;i+=step)list.Add(new KeyValuePair<DateTime,double>(all[i].Time.ToUniversalTime(),map(all[i].Value)));var last=all[all.Count-1];if(list[list.Count-1].Key!=last.Time.ToUniversalTime())list.Add(new KeyValuePair<DateTime,double>(last.Time.ToUniversalTime(),map(last.Value)));return list.ToArray();
  }
  void RenderHistory(){
   if(history==null||historySide==null||!Showing("Portfólio"))return;string q=historySearch.Text.Trim();int side=historySide.SelectedIndex;Func<string,bool> has=x=>x!=null&&x.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
   var found=book.History.AsEnumerable().Reverse().Where(x=>(side==0||(side==1?x.Side=="Compra virtual":x.Side=="Venda virtual"&&(side==2||(side==3?x.Pnl>0:x.Pnl<0))))&&(q.Length==0||has(x.Symbol)||has(x.Address)||has(x.Thesis)||has(x.Strategy))).ToArray();
   history.Sync(found.Take(1000).Select(x=>new GridRow(x,x.Time.ToString("dd/MM HH:mm"),x.Symbol,x.Side=="Compra virtual"?"Compra":"Venda",Fmt.Money(x.Amount),x.Pnl.HasValue?Fmt.Signed(x.Pnl):"",x.OutcomePnl.HasValue?Fmt.Signed(x.OutcomePnl):"",Names.Label(x.Strategy??"Manual"),x.EntryProfile??"",Fmt.Usd(x.EntryMC),x.MinutesHeld.HasValue?Fmt.Age(x.MinutesHeld):"",Names.Human(x.Thesis)).Tint(2,x.Side=="Compra virtual"?Theme.BlueText:Theme.Text2).Tint(4,Sign(x.Pnl)).Tint(5,Sign(x.OutcomePnl)).Tip(10,Names.Human(x.Thesis))).ToArray());
   historyCount.Text=found.Length==0?"":found.Length+(found.Length==1?" operação":" operações")+(found.Length>1000?", mostrando as 1000 mais recentes":"")+". Duplo clique abre o detalhe.";
  }
  static readonly Color[] WalletTints={Theme.Gold,Theme.BlueText,Theme.Green,Theme.Purple,Theme.Cyan,Color.FromArgb(242,138,79),Color.FromArgb(232,121,185),Theme.Text2,Theme.Text};
  void RenderCompare(DateTime from){
   var series=new List<LineSeries>();var rows=new List<GridRow>();int i=0;
   foreach(var item in books){
    var b=item.Value;var tint=WalletTints[i++%WalletTints.Length];int first=b.Equity.FindIndex(p=>p.Time.ToUniversalTime()>=from);if(first>=0&&b.Equity.Count-first>1&&b.Equity[first].Value>0&&b.History.Count>0){double start=b.Equity[first].Value;series.Add(new LineSeries{Name=Names.Label(item.Key),Tint=tint,Points=Thin(b.Equity,from,v=>(v/start-1)*100)});}
    var closed=b.History.Where(x=>x.OutcomePnl.HasValue).Select(x=>x.OutcomePnl.Value).ToArray();double pnl=b.History.Sum(x=>x.Pnl??0);rows.Add(new GridRow(item.Key,Names.Label(item.Key),Fmt.Money(b.Cash),b.Positions.Count,closed.Length,closed.Length==0?Fmt.None:Fmt.Pct(100.0*closed.Count(x=>x>0)/closed.Length,0),Fmt.Signed(pnl),PaperMath.Factor(closed),b.Equity.Count<2?Fmt.None:Fmt.Pct(PaperMath.Drawdown(b.Equity.Select(x=>x.Value)))).Tint(0,tint).Tint(5,Sign(pnl)));
   }
   compareChart.Series=series;compareChart.EmptyText="Nenhuma carteira com operações e patrimônio registrado neste período";compareChart.Note="em % desde o início do período. Saldos nunca são somados.";compareChart.Invalidate();walletGrid.Sync(rows);
  }
 }
}
