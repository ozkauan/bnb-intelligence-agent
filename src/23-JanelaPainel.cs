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
  void ShowUpdates(){string updateLog=Path.Combine(Application.StartupPath,".atualizador","log.txt");string summary=BuildLabel+"\n\nEsta versão está em execução. O atualizador consulta a publicação ao abrir o launcher.\n\n";try{if(File.Exists(updateLog)){var lines=File.ReadAllLines(updateLog);summary+=string.Join(Environment.NewLine,lines.Skip(Math.Max(0,lines.Length-8)).ToArray());}else summary+="Log local do atualizador não encontrado. Abra pelo BNB-Intelligence.exe ou iniciar.cmd.";}catch(Exception e){summary+="Não foi possível ler o log: "+e.Message;}MessageBox.Show(this,summary,"Atualizações • BNB Intelligence",MessageBoxButtons.OK,MessageBoxIcon.Information);}
  void AddNav(TabPage page,string title,string glyph){
   var b=new Button{Text=glyph+"   "+title,Tag=title,Width=182,Height=38,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(8,0,0,0),FlatStyle=FlatStyle.Flat,BackColor=SidebarColor,ForeColor=Muted,Font=new Font("Segoe UI Semibold",9.5f),Margin=new Padding(0,2,0,3),Cursor=Cursors.Hand};
   b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=PanelColor;b.Paint+=delegate(object sender,PaintEventArgs e){if(tabs.SelectedTab==page)using(var pen=new Pen(Green,3))e.Graphics.DrawLine(pen,1,8,1,b.Height-8);};b.Click+=delegate{tabs.SelectedTab=page;};navigation.Controls.Add(b);navButtons[page]=b;
  }
  void UpdateNav(){if(tabs.SelectedTab==null)return;foreach(var v in navButtons){bool on=v.Key==tabs.SelectedTab;v.Value.BackColor=on?Color.FromArgb(19,48,43):SidebarColor;v.Value.ForeColor=on?Green:Muted;v.Value.Invalidate();if(on)pageTitle.Text=Convert.ToString(v.Value.Tag);}}
  Panel MetricCard(string caption,out Label metric,Color accent){
   var card=new Panel{Dock=DockStyle.Fill,MinimumSize=new Size(0,64),BackColor=PanelColor,Margin=new Padding(0,0,8,0)};card.Paint+=delegate(object sender,PaintEventArgs e){using(var pen=new Pen(BorderColor))e.Graphics.DrawRectangle(pen,0,0,Math.Max(0,card.Width-1),Math.Max(0,card.Height-1));using(var brush=new SolidBrush(accent))e.Graphics.FillRectangle(brush,1,12,3,41);};
   var label=L(caption,9);label.Location=new Point(12,9);card.Controls.Add(label);
   metric=Title("—",18);metric.ForeColor=accent;metric.Location=new Point(12,28);card.Controls.Add(metric);
   return card;
  }
  Control MetricStrip(){
   var strip=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=5,RowCount=1,Height=68,MinimumSize=new Size(0,68),BackColor=Bg,Margin=new Padding(0,0,0,8)};
   for(int i=0;i<5;i++)strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20));
   strip.Controls.Add(MetricCard("TOKENS NO RADAR",out kCount,TextColor),0,0);
   strip.Controls.Add(MetricCard("AUDITORIAS",out kAudit,Blue),1,0);
   strip.Controls.Add(MetricCard("ATIVOS / POSIÇÕES",out kPositions,TextColor),2,0);
   strip.Controls.Add(MetricCard("CAIXA VIRTUAL",out kCash,Gold),3,0);
   strip.Controls.Add(MetricCard("PNL REALIZADO",out kPnl,Green),4,0);
   return strip;
  }
  double? MarkValue(Position p){var t=PositionQuote(p);return Timely(t,15)&&((t.EffectiveHoney==1||t.CannotSell==1)||((t.Liquidity??0)>0&&t.EffectiveSellTax.HasValue))?(double?)NetSell(p,t,1):null;}
  void UpdateMetrics(){if(kCount==null||book==null)return;kCount.Text=tokens.Values.Count(t=>Fresh(t)).ToString();kAudit.Text=tokens.Values.Count(t=>t.RecentSecurity&&Fresh(t)).ToString();
   var names=ActiveBookNames();var active=names.Select(n=>books[n]).ToArray();var pos=active.SelectMany(b=>b.Positions).ToArray();
   kPositions.Text=PortfolioRules.Unique(active)+" / "+pos.Length;kCash.Text=USD(active.Sum(b=>b.Cash));double pnl=active.Sum(b=>b.History.Sum(x=>x.Pnl??0));kPnl.Text=(pnl>0?"+":"")+USD(pnl);kPnl.ForeColor=pnl<0?Red:Green;
   var values=pos.Select(MarkValue).ToArray();bool known=values.All(x=>x.HasValue);double cost=pos.Sum(x=>x.Cost);int other=books.Where(x=>!names.Contains(x.Key)).Sum(x=>x.Value.Positions.Count);if(portfolioMetrics!=null)portfolioMetrics.Text=ChosenMode()+" | Em posições "+USD(cost)+" | PnL não realizado "+(known?USD(values.Sum(x=>x.Value)-cost):"ND")+" | Patrimônio "+(known?USD(active.Sum(x=>x.Cash)+values.Sum(x=>x.Value)):"ND")+(other>0?" | "+other+" posições em outras carteiras (saídas monitoradas quando ativo)":"");
   if(portfolioMetrics!=null&&names.Length>0){var stops=new List<string>();foreach(var n in names)ViewBook(n,()=>{string why=RiskStop();if(why!=null)stops.Add(names.Length>1?n+": "+why:why);});if(stops.Count>0)portfolioMetrics.Text+=" | ENTRADAS BLOQUEADAS: "+string.Join("; ",stops);portfolioMetrics.ForeColor=stops.Count>0?Gold:Muted;}
  }
  Token FocusedToken(){return decisions!=null&&decisions.SelectedRows.Count>0?decisions.SelectedRows[0].Tag as Token:null;}
  void UpdateFocus(){if(focusSymbol==null)return;var t=FocusedToken();focusSymbol.Text=t==null?"Selecione um token":t.Symbol+"   "+t.Name;focusInfo.Text=t==null?"Clique duas vezes para investigar.":USD(t.MC)+" MC | "+USD(t.Liquidity)+" liq. | "+(Strategy(t)??"Sem setup")+" | "+(t.Structure??"Grafico ND");if(focusInvestigate!=null)focusInvestigate.Enabled=t!=null;}
  void PaintScore(object sender,DataGridViewCellPaintingEventArgs e){
   if(e.RowIndex<0||e.ColumnIndex<1||e.ColumnIndex>4)return;
   string raw=Convert.ToString(e.FormattedValue);double value;if(!double.TryParse(raw.Replace("%",""),NumberStyles.Float,CultureInfo.InvariantCulture,out value))return;
   var b=e.CellBounds;var fg=e.ColumnIndex==2?(value>=65?Red:value>=35?Gold:Green):e.ColumnIndex==4?Blue:e.ColumnIndex==3?Gold:Green;
   e.PaintBackground(b,true);int x=b.X+9,y=b.Y+b.Height-9,w=Math.Max(1,b.Width-18);
   using(var brush=new SolidBrush(BorderColor))e.Graphics.FillRectangle(brush,x,y,w,3);
   using(var brush=new SolidBrush(fg))e.Graphics.FillRectangle(brush,x,y,(float)(w*Math.Max(0,Math.Min(100,value))/100),3);
   var textRect=new Rectangle(x,b.Y+1,w,b.Height-10);using(var font=new Font("Segoe UI Semibold",10))TextRenderer.DrawText(e.Graphics,raw,font,textRect,fg,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis);
   e.Paint(b,DataGridViewPaintParts.Border);e.Handled=true;
  }
  void FixPage(TabPage page){var all=page.Controls.Cast<Control>().ToArray();var fill=all.FirstOrDefault(c=>c.Dock==DockStyle.Fill);if(fill==null)return;var bars=all.Where(c=>c!=fill).Reverse().ToArray();page.Controls.Clear();var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=bars.Length+1,Margin=new Padding(0)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<bars.Length;i++){layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));bars[i].Dock=DockStyle.Fill;layout.Controls.Add(bars[i],0,i);}layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.Controls.Add(fill,0,bars.Length);page.Controls.Add(layout);}
  Control BuildActivityPanel(){
   var panel=new Panel{Dock=DockStyle.Top,Height=68,MinimumSize=new Size(0,68),BackColor=PanelColor,Margin=new Padding(0,0,0,6)};
   panel.Paint+=delegate(object sender,PaintEventArgs e){using(var pen=new Pen(BorderColor))e.Graphics.DrawRectangle(pen,0,0,Math.Max(0,panel.Width-1),Math.Max(0,panel.Height-1));};
   activityLamp=new ActivityLamp{Location=new Point(10,15)};panel.Controls.Add(activityLamp);
   agentState.Location=new Point(54,8);panel.Controls.Add(agentState);
   phaseLabel=L("Aguardando primeira consulta",9);phaseLabel.Location=new Point(54,36);phaseLabel.AutoSize=false;phaseLabel.Height=25;phaseLabel.AutoEllipsis=true;panel.Controls.Add(phaseLabel);
   lastCycleLabel=Title("Último ciclo: —",9);lastCycleLabel.ForeColor=Muted;lastCycleLabel.Anchor=AnchorStyles.Top|AnchorStyles.Right;panel.Controls.Add(lastCycleLabel);
   Action place=delegate{lastCycleLabel.Location=new Point(Math.Max(0,panel.ClientSize.Width-lastCycleLabel.Width-13),12);agentState.AutoSize=false;agentState.AutoEllipsis=true;agentState.Size=new Size(Math.Max(60,lastCycleLabel.Left-60),25);phaseLabel.Width=Math.Max(40,panel.ClientSize.Width-68);};
   panel.Resize+=delegate{place();};lastCycleLabel.SizeChanged+=delegate{place();};place();
   hints.SetToolTip(activityLamp,"Anel girando: ciclo ou monitor em execução. Pulso suave: agente habilitado, aguardando. Sem movimento: pausado ou falha.");
   hints.SetToolTip(lastCycleLabel,"Hora local da última conclusão com dados de mercado. Não confirma que todas as fontes responderam.");
   return panel;
  }
  static void SetLabel(Label l,string value,Color color){if(l==null)return;if(l.Text!=value)l.Text=value;if(l.ForeColor!=color)l.ForeColor=color;}
  void SetModeButton(Button b,string value,Color back,Color fore,Color border){if(b==null)return;if(b.Text!=value)b.Text=value;if(b.BackColor!=back)b.BackColor=back;if(b.ForeColor!=fore)b.ForeColor=fore;if(b.FlatAppearance.BorderColor!=border)b.FlatAppearance.BorderColor=border;}
  void UpdateLiveUi(){
   if(closing||startPaperButton==null||phaseLabel==null)return;
   bool paper=autoPaper.Checked&&!storageFault,scan=autoScan.Checked,work=scanRunning||monitoring||following||busy,enabled=paper||scan;DateTime now=DateTime.UtcNow;
   bool stale=lastSuccessfulCycle!=DateTime.MinValue&&now-lastSuccessfulCycle>TimeSpan.FromMinutes(2);
   Color signal=storageFault?Red:!enabled?Muted:scanFailed&&!scanRunning?Red:!scan&&paper?Gold:scan&&lastSuccessfulCycle==DateTime.MinValue?Gold:stale&&scan?Gold:paper?Green:Blue;
   string mode=storageFault?"PAPER BLOQUEADO":paper?(scan?"AUTO PAPER ATIVO":"PAPER ATIVO • SCANNER PAUSADO"):scan?(researchOnly.Checked?"PESQUISA ATIVA • PAPER DESLIGADO":"SCANNER ATIVO • PAPER DESLIGADO"):exitSwitch.Checked?"SOMENTE SAÍDAS":"AGENTE PAUSADO";
   string phase;
   if(storageFault)phase="Simulação bloqueada por falha de armazenamento. Consulte Logs e fontes.";
   else if(scanRunning)phase=scanPhase+"  •  "+Math.Max(0,(int)(now-cycleStarted).TotalSeconds)+"s"+(enabled?"":"  •  pausa solicitada");
   else if(monitoring)phase="Monitor de posições virtuais em execução";
   else if(following)phase="Acompanhando retornos de 30 e 120 minutos";
   else if(busy)phase="Consulta manual em andamento";
   else if(!enabled)phase=exitSwitch.Checked?"Monitor de saídas ligado • entradas e scanner pausados":"Scanner automático e auto paper desativados";
   else if(scanFailed)phase="Último ciclo falhou: "+scanIssue+(scan?"  •  aguardando nova tentativa":"");
   else if(!scan)phase="Monitor virtual habilitado; scanner de entradas desativado";
   else if(lastSuccessfulCycle==DateTime.MinValue)phase="Aguardando primeira conclusão do scanner";
   else if(stale)phase="Dados do último ciclo antigos  •  aguardando nova consulta";
   else phase="Aguardando próximo ciclo  •  scanner a cada 30s"+(paper?"  •  monitor a cada 5s":"");
   SetLabel(agentState,mode,signal);SetLabel(phaseLabel,phase,enabled&&scanFailed&&!scanRunning?Red:Muted);SetLabel(lastCycleLabel,"Ciclo "+(lastSuccessfulCycle==DateTime.MinValue?"—":lastSuccessfulCycle.ToLocalTime().ToString("HH:mm:ss")+"  ·  #"+completedCycles),Muted);
   activityLamp.Frame(signal,storageFault?0:work?2:enabled&&!scanFailed?1:0);
   SetModeButton(startPaperButton,storageFault?"PAPER BLOQUEADO":paper?"● AUTO PAPER ATIVO":"INICIAR AUTO PAPER",storageFault?PanelColor:paper?Color.FromArgb(19,82,70):Gold,storageFault?Red:paper?Green:Bg,storageFault?Red:paper?Green:Gold);
   startPaperButton.FlatAppearance.MouseOverBackColor=paper?Color.FromArgb(27,103,88):storageFault?PanelColor:Color.FromArgb(255,221,136);
   SetModeButton(researchButton,scan&&!paper&&researchOnly.Checked?"● PESQUISA ATIVA":"SÓ PESQUISAR",scan&&!paper&&researchOnly.Checked?Color.FromArgb(25,53,77):PanelColor,scan&&!paper&&researchOnly.Checked?Blue:TextColor,scan&&!paper&&researchOnly.Checked?Blue:BorderColor);
   SetModeButton(pauseButton,!enabled&&!exitSwitch.Checked?"● PAUSADO":"PAUSAR TUDO • F12",PanelColor,!enabled?Muted:TextColor,BorderColor);
   SetLabel(modeLabel,paper?"● PAPER ONLY  •  ATIVO":exitSwitch.Checked&&!storageFault?"PAPER  •  SAÍDAS LIGADAS":"PAPER  •  SAÍDAS DESLIGADAS",paper?Green:Gold);
  }
  void UpdateAgent(){UpdateLiveUi();UpdateMetrics();}
  void SetScanPhase(string phase){scanPhase=phase;UpdateLiveUi();}
  void ToggleOpportunitySort(){ascendingOpportunity=!ascendingOpportunity;var t=FocusedToken();string reason=decisions.SelectedRows.Count>0?Convert.ToString(decisions.SelectedRows[0].Cells[6].Value):null;ApplyOpportunitySort(t==null?null:t.Address,reason);}
  public static void SortOpportunityGrid(DataGridView view,bool ascending){
   if(view.Rows.Count>0)view.Sort(view.Columns[1],ascending?System.ComponentModel.ListSortDirection.Ascending:System.ComponentModel.ListSortDirection.Descending);
   view.Columns[1].HeaderCell.SortGlyphDirection=ascending?SortOrder.Ascending:SortOrder.Descending;
  }
  void ApplyOpportunitySort(string address,string reason){
   if(decisions==null||opportunitySort==null)return;
   opportunitySort.Text=ascendingOpportunity?"Menor oport. ↑":"Maior oport. ↓";
   SortOpportunityGrid(decisions,ascendingOpportunity);
   var all=decisions.Rows.Cast<DataGridViewRow>().ToArray();var pick=all.FirstOrDefault(r=>r.Tag is Token&&((Token)r.Tag).Address==address&&Convert.ToString(r.Cells[6].Value)==reason)??all.FirstOrDefault(r=>r.Tag is Token&&((Token)r.Tag).Address==address)??all.FirstOrDefault();
   if(pick!=null){decisions.ClearSelection();decisions.CurrentCell=pick.Cells[0];pick.Selected=true;}
   decisionCount.Text=all.Length+" / "+groups.Count+" tokens";
   UpdateFocus();
  }

 }
}
