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
  Control OrderRail(){
   var rail=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=PanelColor,Margin=new Padding(9,0,0,0)};
   var stack=new TableLayoutPanel{ColumnCount=1,RowCount=0,Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(12,10,12,12),Margin=new Padding(0)};
   stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));rail.Controls.Add(stack);
   Action<Control,int> add=(c,h)=>{int i=stack.RowCount++;stack.RowStyles.Add(new RowStyle(SizeType.Absolute,h));c.Dock=DockStyle.Fill;c.Margin=new Padding(1,3,1,3);stack.Controls.Add(c,0,i);};
   var heading=Title("Simulador",14);heading.ForeColor=TextColor;add(heading,34);
   var tag=Title("Entrada por compra (US$)",10);tag.ForeColor=Gold;add(tag,27);
   var entry=N(amount.Value,amount.Maximum,amount.Minimum,2);entry.Name="EntradaUSD";entry.AccessibleName=tag.Text;entry.Font=new Font("Segoe UI Semibold",17);entry.ForeColor=Gold;entry.BackColor=Bg;entry.BorderStyle=BorderStyle.FixedSingle;entry.Increment=1;add(entry,46);
   var presets=new TableLayoutPanel{ColumnCount=4,RowCount=1,Margin=new Padding(0)};
   var options=new Dictionary<decimal,Button>();int col=0;
   foreach(decimal n in new decimal[]{1,5,10,25}){decimal value=n;presets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
    var b=B("$"+value,delegate{entry.Value=value;});b.AutoSize=false;b.Padding=new Padding(0);b.Margin=new Padding(2);b.MinimumSize=Size.Empty;b.Dock=DockStyle.Fill;
    presets.Controls.Add(b,col++,0);options[value]=b;}
   add(presets,41);
   var note=L("Alterar a entrada pausa o Auto Paper.",9);note.AutoSize=false;add(note,31);
   Action highlight=delegate{foreach(var pair in options){bool on=pair.Key==amount.Value;var b=pair.Value;b.ForeColor=on?Gold:Muted;b.BackColor=on?Color.FromArgb(49,41,23):PanelColor;b.FlatAppearance.BorderColor=on?Gold:BorderColor;}};
   BindAmount(amount,entry,delegate{
    bool wasOn=autoPaper.Checked;autoPaper.Checked=false;CancelQueues("Valor da entrada alterado");highlight();CaptureConfiguration();
    note.Text=wasOn?"Pausado. Confira e reinicie o Auto Paper.":"Entrada de "+USD((double)amount.Value)+" por compra virtual.";note.ForeColor=wasOn?Gold:Muted;
   });highlight();
   add(Title("Modo da carteira",10),26);add(strategyMode,37);
   add(startPaperButton,44);
   add(B("Pausar só entradas",delegate{autoPaper.Checked=false;exitSwitch.Checked=true;UpdateAgent();}),40);
   exitSwitch=new CheckBox{Text="Monitorar saídas virtuais",Checked=true,ForeColor=Green,AutoSize=true};
   exitSwitch.CheckedChanged+=delegate{if(!exitSwitch.Checked)autoPaper.Checked=false;UpdateAgent();};add(exitSwitch,30);
   add(pauseButton,40);add(researchButton,40);
   add(B("Paper trading  /  taxas e saídas",delegate{tabs.SelectedIndex=4;}),42);
   add(dynamicExit,32);
   var advanced=B("Limites e filtros   +",delegate{});add(advanced,42);
   var extra=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),Visible=false};int row=stack.RowCount;add(extra,0);
   int y=4;foreach(var p in new[]{new{Key="Perda diária (US$)",Box=dailyLoss},new{Key="Perdas seguidas",Box=lossStreak},new{Key="Trailing (pp)",Box=trailGap},new{Key="Top EOA máx. %",Box=agentTop},new{Key="Criador máx. %",Box=agentDev}}){
    var label=L(p.Key,9);label.Location=new Point(0,y+4);extra.Controls.Add(label);p.Box.Location=new Point(137,y);p.Box.Width=86;extra.Controls.Add(p.Box);y+=35;
   }
   var limitsButton=B("Limites por perfil",ConfigureProfiles);limitsButton.Location=new Point(0,y);extra.Controls.Add(limitsButton);
   researchOnly.Location=new Point(0,y+44);extra.Controls.Add(researchOnly);
   advanced.Click+=delegate{bool open=stack.RowStyles[row].Height==0;stack.RowStyles[row].Height=open?y+84:0;extra.Visible=open;advanced.Text=open?"Limites e filtros   −":"Limites e filtros   +";if(open)rail.ScrollControlIntoView(extra);};
   add(B("Risco e custos",ConfigureDesk),42);add(B("Ver funil",delegate{tabs.SelectedTab=funnelPage;RenderFunnel();}),42);
   add(B("Saúde das fontes",delegate{tabs.SelectedTab=diagnosticsPage;RenderDiagnostics();}),42);
   autoPaper.CheckedChanged+=delegate{if(autoPaper.Checked){note.ForeColor=Muted;note.Text="Alterar a entrada pausa o Auto Paper.";}};
   return rail;
  }
  void Build(){
   var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,BackColor=Bg,Margin=new Padding(0),Padding=new Padding(0)};
   root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,204));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,74));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(root);
   var brand=new Panel{Dock=DockStyle.Fill,BackColor=SidebarColor,Margin=new Padding(0)};
   var logo=Title("◆  BNB INTEL",17);logo.ForeColor=Gold;logo.Location=new Point(14,15);brand.Controls.Add(logo);
   var version=Title(BuildLabel,9);version.ForeColor=Muted;version.Location=new Point(17,46);brand.Controls.Add(version);root.Controls.Add(brand,0,0);
   var top=new Panel{Dock=DockStyle.Fill,BackColor=Bg,Margin=new Padding(0)};
   pageTitle=Title("Agente automático",20);pageTitle.Location=new Point(17,8);top.Controls.Add(pageTitle);
   status=L("Scanner BNB Chain  •  aguardando dados",9);status.Location=new Point(17,44);top.Controls.Add(status);
   modeLabel=Title("●  PAPER ONLY",10);modeLabel.ForeColor=Green;modeLabel.Anchor=AnchorStyles.Top|AnchorStyles.Right;top.Controls.Add(modeLabel);var build=Title("BNB SMART CHAIN",9);build.ForeColor=Muted;build.Anchor=AnchorStyles.Top|AnchorStyles.Right;top.Controls.Add(build);Action placeHeader=delegate{modeLabel.Location=new Point(Math.Max(0,top.ClientSize.Width-modeLabel.Width-20),12);build.Location=new Point(Math.Max(0,top.ClientSize.Width-build.Width-20),39);status.MaximumSize=new Size(Math.Max(160,top.ClientSize.Width-build.Width-56),24);};top.Resize+=delegate{placeHeader();};modeLabel.SizeChanged+=delegate{placeHeader();};placeHeader();root.Controls.Add(top,1,0);
   var side=new Panel{Dock=DockStyle.Fill,BackColor=SidebarColor,Margin=new Padding(0)};navigation=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(11,10,11,4),BackColor=SidebarColor};side.Controls.Add(navigation);
   var footer=new Panel{Dock=DockStyle.Bottom,Height=118,BackColor=SidebarColor};var fl=Title("BNB SMART CHAIN",9);fl.Location=new Point(16,9);fl.ForeColor=Muted;footer.Controls.Add(fl);var fm=L("Simulação local • sem ordens reais",8);fm.Location=new Point(12,29);fm.ForeColor=Green;footer.Controls.Add(fm);var updates=B("Ver atualizações",ShowUpdates);updates.Location=new Point(11,57);updates.AutoSize=false;updates.Width=182;footer.Controls.Add(updates);side.Controls.Add(footer);footer.BringToFront();root.Controls.Add(side,0,1);
   tabs=new DeckTabs{Dock=DockStyle.Fill,Appearance=TabAppearance.FlatButtons,SizeMode=TabSizeMode.Fixed,ItemSize=new Size(1,1),TabStop=false,Margin=new Padding(0),Padding=new Point(0,0)};root.Controls.Add(tabs,1,1);
   var scan=Page("RADAR");grid=G("Token","MC","Liquidez","Vol 5m","5m %","Bundle / sinal","Insider / sinal","Oport.","Risco","Narr.","Dados %");grid.Columns[0].FillWeight=155;grid.SelectionChanged+=delegate{if(grid.SelectedRows.Count>0){selected=grid.SelectedRows[0].Tag as Token;ShowDetail();}};scan.Controls.Add(grid);migrationFilter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=155,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};migrationFilter.Items.AddRange(new object[]{"Todos","Migrados Four.meme","Na curva Four.meme","Migracao ND"});migrationFilter.SelectedIndex=0;migrationFilter.SelectedIndexChanged+=delegate{RenderGrid();};search=T("",150);search.TextChanged+=delegate{RenderGrid();};minL=N(0,100000000,0,0);minL.ValueChanged+=delegate{RenderGrid();};sort=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=152,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};sort.Items.AddRange(new object[]{"Oportunidade","Liquidez","Volume 5m","Market cap","Mais recentes"});sort.SelectedIndex=0;sort.SelectedIndexChanged+=delegate{RenderGrid();};autoScan=new CheckBox{Text="Scanner 30s",AutoSize=true,Checked=true,ForeColor=TextColor,Margin=new Padding(8)};scan.Controls.Add(Flow(B("Atualizar scanner",async delegate{await Scan();},true),L("Busca"),search,L("Liq. minima USD"),minL,sort,migrationFilter,autoScan));poolFilter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=190,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};poolFilter.Items.AddRange(new object[]{"Pools com liquidez","Todos os tipos","Curva Four.meme","Pool ID 32 bytes","Sem liquidez/ID"});poolFilter.SelectedIndex=0;poolFilter.SelectedIndexChanged+=delegate{RenderGrid();};scan.Controls.Add(Flow(L("Tipo de pool"),poolFilter,L("Curvas e IDs de 32 bytes: pesquisa, sem fill.")));ca=T("",380);scan.Controls.Add(Flow(L("CA ou par BNB"),ca,B("Consultar",async delegate{await Lookup(ca.Text.Trim());}),B("Copiar CA",CopyCA),B("Investigar selecionado",delegate{tabs.SelectedIndex=1;ShowDetail();})));
   var inv=Page("INVESTIGADOR");detail=R();inv.Controls.Add(detail);bundle=T("",65);insider=T("",65);manualNarrative=T("",160);inv.Controls.Add(Flow(B("Consultar GoPlus",async delegate{await Audit();},true),B("BscScan",delegate{if(selected!=null)Process.Start("https://bscscan.com/token/"+selected.Address);}),B("Copiar CA",CopyCA),L("Bundle % manual"),bundle,L("Insider % manual"),insider,L("Narrativa manual"),manualNarrative,B("Salvar",Manual)));
   var br=Page("AXIOM / BRAVE");axiomCandidates=new ListBox{Dock=DockStyle.Fill,BackColor=PanelColor,ForeColor=TextColor,Font=new Font("Consolas",12)};br.Controls.Add(axiomCandidates);br.Controls.Add(Flow(B("Abrir Pulse no Brave",BraveReader.Open,true),B("Ler aba Pulse (experimental)",async delegate{await ReadBrave();}),B("Investigar endereco selecionado",async delegate{if(axiomCandidates.SelectedItem!=null){await Lookup(axiomCandidates.SelectedItem.ToString());tabs.SelectedIndex=1;}}),B("Copiar selecionado",delegate{if(axiomCandidates.SelectedItem!=null)Clipboard.SetText(axiomCandidates.SelectedItem.ToString());})));br.Controls.Add(Flow(L("Leitura somente de enderecos publicos visiveis. Selecione BNB no Pulse. Nenhuma compra, clique ou assinatura automatica.")));
   var narr=Page("NARRATIVAS");narratives=R();narr.Controls.Add(narratives);narr.Controls.Add(Flow(L("Classificacao local + noticias RSS quando disponiveis. Sem X ou IA semantica; coincidencias nao confirmam narrativa.")));
   var paper=Page("PAPER TRADING");var split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal};positions=G("Token","Custo USD","Saida est. USD","PnL %","Tese");history=G("Data","Token","Lado","Valor","PnL","Registro");split.Panel1.Controls.Add(positions);split.Panel2.Controls.Add(history);paper.Controls.Add(split);split.SizeChanged+=delegate{if(split.Height>400)split.SplitterDistance=Math.Min(270,split.Height-150);};cash=L("Saldo virtual",17);selection=L("Nenhum token selecionado");quote=L("Estimativa");amount=N(5,100000,.01m);fee=N(.8m,99);gas=N(.06m,100);slip=N(1,99);thesis=T("",220);foreach(var v in new[]{amount,fee,gas,slip})v.ValueChanged+=delegate{ShowQuote();RenderBook();};portfolioView=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=175,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};portfolioView.Items.AddRange(ProfileNames.Concat(new[]{PortfolioRules.Shared}).Concat(StrategyNames).Cast<object>().Concat(new object[]{"Legado/manual"}).ToArray());portfolioView.SelectedItem="Conservador";book=books["Conservador"];portfolioView.SelectedIndexChanged+=delegate{var name=Convert.ToString(portfolioView.SelectedItem);if(books.ContainsKey(name)){book=books[name];RenderBook();ShowDetail();}};paper.Controls.Add(Flow(L("Carteira exibida"),portfolioView,cash,selection));paper.Controls.Add(Flow(L("Entrada por compra (US$)"),amount,L("Taxa %"),fee,L("Gas USD"),gas,L("Desvio %"),slip,L("Tese"),thesis,B("Simular compra",async delegate{await ManualOrder(Buy);},true),B("Vender 50%",async delegate{await ManualOrder(()=>SellSelected(.5));}),B("Vender tudo",async delegate{await ManualOrder(()=>SellSelected(1));}),B("CSV",Export),B("Parar agente",delegate{autoPaper.Checked=false;autoScan.Checked=false;exitSwitch.Checked=false;Log("Agente pausado.");})));paper.Controls.Add(Flow(quote));autoPaper=new CheckBox{Text="Auto paper (opt-in)",AutoSize=true,Checked=false,ForeColor=Gold};autoScore=N(55,100,0,0);autoTP=N(30,10000,1,0);autoSL=N(20,100,1,0);autoMax=N(1,10,1,0);paper.Controls.Add(Flow(autoPaper,L("TP %"),autoTP,L("SL %"),autoSL,B("Limites por perfil / posições",ConfigureProfiles),B("Prazos por setup",EditDurations)));
   var logpage=Page("LOGS / FONTES");logs=R();logpage.Controls.Add(logs);logpage.Controls.Add(Flow(B("Abrir pasta de dados",delegate{Directory.CreateDirectory(folder);Process.Start("explorer.exe",folder);}),B("Atualizações",ShowUpdates),B("DEX Screener docs",delegate{Process.Start("https://docs.dexscreener.com/api/reference");}),B("Axiom docs",delegate{Process.Start("https://axiom.trade/docs/axiom/finding-tokens/pulse");})));var ag=Page("AGENTE AUTO");agentPage=ag;agentState=Title("PAPER DESATIVADO",12);researchOnly=new CheckBox{Text="Auditar com paper desligado",AutoSize=true,Checked=true,ForeColor=Blue,Margin=new Padding(8)};auditState=L("Pesquisa: aguardando primeiro ciclo",9);decisions=G("Token","Oport.","Risco","Narr.","Dados","Hist.","Decisão / motivo");
   decisions.Columns[0].FillWeight=118;decisions.Columns[6].FillWeight=268;decisions.Columns[5].FillWeight=114;for(int c=1;c<=4;c++)decisions.Columns[c].FillWeight=88;
   decisions.Columns[0].DefaultCellStyle.Font=new Font("Segoe UI Semibold",10);decisions.Columns[1].SortMode=DataGridViewColumnSortMode.Programmatic;decisions.Columns[1].ValueType=typeof(double);decisions.Columns[1].DefaultCellStyle.Format="F0";
   decisions.Columns[1].HeaderCell.ToolTipText="Oportunidade heurística de 0 a 100: maior é melhor. Não é probabilidade de lucro.";
   decisions.Columns[2].HeaderCell.ToolTipText="Risco: maior é pior. ND = dados insuficientes.";
   decisions.Columns[3].HeaderCell.ToolTipText="Narrativa: índice local, maior = mais atividade. Não mede viralidade.";
   decisions.Columns[4].HeaderCell.ToolTipText="Cobertura dos dados disponíveis, não confiança de compra.";
   decisions.Columns[5].HeaderCell.ToolTipText="Confiança histórica calculada somente após 20 operações comparáveis.";
   decisions.ColumnHeaderMouseClick+=delegate(object sender,DataGridViewCellMouseEventArgs e){if(e.ColumnIndex==1)ToggleOpportunitySort();};
   decisions.CellPainting+=PaintScore;decisions.SelectionChanged+=delegate{UpdateFocus();};
   var decisionBody=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Bg,Margin=new Padding(0)};
   decisionBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));decisionBody.RowStyles.Add(new RowStyle(SizeType.Absolute,46));decisionBody.RowStyles.Add(new RowStyle(SizeType.Percent,100));decisionBody.RowStyles.Add(new RowStyle(SizeType.Absolute,68));
   var tableHeader=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor,Margin=new Padding(0,0,0,1)};var tableTitle=Title("Mercado",12);tableTitle.Location=new Point(12,12);tableHeader.Controls.Add(tableTitle);
   decisionCount=L("0 registros",9);decisionCount.Location=new Point(98,15);tableHeader.Controls.Add(decisionCount);
   opportunitySort=B("Oportunidade: maior ↓",ToggleOpportunitySort);opportunitySort.AutoSize=false;opportunitySort.Width=158;opportunitySort.Anchor=AnchorStyles.Top|AnchorStyles.Right;tableHeader.Controls.Add(opportunitySort);
   marketSearch=T("",144);marketSearch.AccessibleName="Buscar token, nome ou contrato";hints.SetToolTip(marketSearch,"Filtra só a tabela por símbolo, nome ou contrato.");
   var searchLabel=L("Buscar",9);tableHeader.Controls.Add(searchLabel);tableHeader.Controls.Add(marketSearch);
   marketSearch.TextChanged+=delegate{var t=FocusedToken();RenderDecisionGroups();ApplyOpportunitySort(t==null?null:t.Address,null);};
   Action arrangeMarket=delegate{
    int right=tableHeader.ClientSize.Width-opportunitySort.Width-8;opportunitySort.Location=new Point(Math.Max(0,right),5);
    decisionCount.Visible=right>395;int x=right>395?211:100;
    searchLabel.Location=new Point(x,14);marketSearch.Location=new Point(x+53,10);marketSearch.Width=Math.Max(44,right-x-66);
   };tableHeader.Resize+=delegate{arrangeMarket();};arrangeMarket();
   decisions.Resize+=delegate{if(decisions.Columns.Count<7)return;decisions.Columns[5].Visible=decisions.Width>=720;decisions.Columns[3].Visible=decisions.Width>=615;};
   hints.SetToolTip(opportunitySort,"Altera apenas a exibição. A ordem de avaliação e as regras do bot não mudam.");
   decisionBody.Controls.Add(tableHeader,0,0);decisionBody.Controls.Add(decisions,0,1);
   var focus=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor,Margin=new Padding(0,8,0,0)};
   focusSymbol=Title("Selecione um token",12);focusSymbol.Location=new Point(12,8);focusSymbol.AutoEllipsis=true;focusSymbol.AutoSize=false;focusSymbol.Height=25;focus.Controls.Add(focusSymbol);
   focusInfo=L("Clique duas vezes para investigar.",9);focusInfo.Location=new Point(10,33);focus.Controls.Add(focusInfo);
   focusInvestigate=B("Investigar token",delegate{var t=FocusedToken();if(t!=null){selected=t;tabs.SelectedIndex=1;ShowDetail();}});focusInvestigate.Anchor=AnchorStyles.Top|AnchorStyles.Right;focus.Controls.Add(focusInvestigate);focus.Resize+=delegate{focusInvestigate.Location=new Point(Math.Max(0,focus.ClientSize.Width-focusInvestigate.Width-12),9);focusSymbol.Width=Math.Max(80,focus.ClientSize.Width-focusInvestigate.Width-36);focusInfo.MaximumSize=new Size(Math.Max(80,focus.ClientSize.Width-focusInvestigate.Width-36),30);};decisionBody.Controls.Add(focus,0,2);decisions.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;var t=decisions.Rows[e.RowIndex].Tag as Token;if(t!=null){selected=t;tabs.SelectedIndex=1;ShowDetail();}};
   strategyMode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=180,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};strategyMode.Items.AddRange(new object[]{PortfolioRules.Lab,PortfolioRules.Shared}.Concat(ProfileNames.Cast<object>()).ToArray());strategyMode.SelectedItem=PortfolioRules.Shared;portfolioView.SelectedItem=PortfolioRules.Shared;
   strategyMode.SelectedIndexChanged+=delegate{autoPaper.Checked=false;CancelQueues("Modo de carteira alterado");var active=ActiveBookNames();if(active.Length>0)portfolioView.SelectedItem=active[0];UpdateMetrics();CaptureConfiguration();RenderFunnel();};
   dynamicExit=new CheckBox{Text="Saídas dinâmicas",Checked=true,AutoSize=true,ForeColor=TextColor,Margin=new Padding(8)};
   dailyLoss=N(10,100000,1);lossStreak=N(3,30,1,0);trailGap=N(12,100,1,0);
   regimeLabel=L("Amplitude do scanner: aguardando",10);
   exposure=N(15,1000000,.01m);ddLimit=N(15,100,1);agentLiq=N(10000,100000000,0,0);agentVol=N(500,100000000,0,0);agentTop=N(45,100,0,0);agentDev=N(10,100,0,0);
   startPaperButton=B("INICIAR AUTO PAPER",async delegate{if(autoPaper.Checked&&autoScan.Checked)return;if(storageFault){UpdateAgent();return;}exitSwitch.Checked=true;autoScan.Checked=true;autoPaper.Checked=true;UpdateAgent();await Scan();},true);
   startPaperButton.AutoSize=false;startPaperButton.Width=194;startPaperButton.AccessibleName="Iniciar auto paper, apenas simulação";
   researchButton=B("SÓ PESQUISAR",async delegate{autoPaper.Checked=false;researchOnly.Checked=true;autoScan.Checked=true;UpdateAgent();await Scan();});
   pauseButton=B("PAUSAR TUDO • F12",delegate{autoPaper.Checked=false;autoScan.Checked=false;exitSwitch.Checked=false;UpdateAgent();});
   hints.SetToolTip(startPaperButton,"Inicia pesquisa e compras/vendas virtuais. Nunca envia ordens reais.");
   hints.SetToolTip(researchButton,"Realiza pesquisas e auditorias sem simular operações automáticas.");
   hints.SetToolTip(pauseButton,"Desativa o auto paper e o scanner automático; uma consulta em curso pode terminar sem executar novas operações automáticas.");
   var activity=BuildActivityPanel();

   
   var research=Page("LABORATORIO");var researchSplit=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal};strategyStats=G("Carteira","Caixa","Fechadas","Acertos","PnL época","PF","Expect./trade","DD total","Abertas");strategyStats.Columns[0].FillWeight=150;
   observationsGrid=G("Hora","Token","Carteira","Motivo","30min bruto","120min bruto");observationsGrid.Columns[3].FillWeight=220;researchSplit.Panel1.Controls.Add(strategyStats);researchSplit.Panel2.Controls.Add(observationsGrid);research.Controls.Add(researchSplit);
   researchSummary=L("Observacoes: aguardando dados",9);researchView=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=175,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};
   researchView.Items.AddRange(new object[]{"Todas (V7.2)","Historico total"});researchView.SelectedIndex=0;researchView.SelectedIndexChanged+=delegate{RenderResearch();};
   research.Controls.Add(Flow(researchSummary));research.Controls.Add(Flow(L("Resultados"),researchView,B("Observações • todas CSV",ExportObservations),B("Operações • todas CSV",ExportAllTrades),B("Resumo • todas CSV",ExportSummary),B("Faixas de MC",ShowMcap)));
   hints.SetToolTip(researchView,"V7.2 separa resultados da nova logica. Historico total mantem as operacoes anteriores. Caixa e DD total sao do livro completo.");hints.SetToolTip(researchSummary,"*Rejeicoes com preco bruto comparavel +30% apos 30min; registros por carteira, nao lucro executavel nem tokens unicos. Janela ativa apenas; exportacao inclui o arquivo.");
   researchSplit.SizeChanged+=delegate{if(researchSplit.Height>400)researchSplit.SplitterDistance=Math.Min(235,researchSplit.Height-150);};
   funnelPage=Page("PERFIS / FUNIL");var funnelSplit=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal};
   funnelGrid=G("Perfil","Radar","Mercado","Contrato","Grafico","BSC","Setup / custo","Cotacao dupla","Carteira","Fila");funnelGrid.Columns[0].FillWeight=150;
   funnelBlocks=G("Perfil","Primeiro bloqueio","Tokens");funnelBlocks.Columns[1].FillWeight=280;
   funnelSplit.Panel1.Controls.Add(funnelGrid);funnelSplit.Panel2.Controls.Add(funnelBlocks);funnelPage.Controls.Add(funnelSplit);
   funnelSplit.SizeChanged+=delegate{if(funnelSplit.Height>300)funnelSplit.SplitterDistance=Math.Min(190,funnelSplit.Height-120);};
   funnelSummary=L("Aguardando scanner",10);funnelPage.Controls.Add(Flow(funnelSummary));
   profileLimitsLabel=L("",9);RefreshProfileLimits();funnelPage.Controls.Add(Flow(profileLimitsLabel));
   funnelPage.Controls.Add(Flow(B("Configurar limites",ConfigureProfiles),L("Laboratório: $100 por perfil. Carteira única: $300 próprios. Mesmos gates críticos; não soma saldos entre modos.",10),B("Atualizar funil",RenderFunnel)));
   var replay=Page("REPLAY / TESTES");replayGrid=G("Estrategia","Periodo","Fechadas","Win %","PnL","PnL c/ abertas","PF","Expectativa","DD max","Abertas","Parciais","Compras/obs.","Lacunas");replayGrid.Columns[0].FillWeight=replayGrid.Columns[1].FillWeight=150;replay.Controls.Add(replayGrid);replayState=L("Replay: aguardando capturas locais",10);replay.Controls.Add(Flow(B("Executar replay 70/30",RunReplay,true),B("Testar falhas",RunDiagnostics),B("Exportar capturas",ExportFrames),replayState));replay.Controls.Add(Flow(L("Replay build 516: observacao, fila, venda parcial, trailing e limites de risco. Lacunas = mais de 60s sem preco de uma posicao. Limites conhecidos: REVISAO-516.md. Nao indica lucro futuro.")));
   diagnosticsPage=Page("DIAGNOSTICOS");BuildDiagnosticsPage();
   monitorState=L("Monitor: aguardando posições",9);regimeLabel.Font=new Font("Segoe UI",9);
   var telemetry=Flow(monitorState,auditState,regimeLabel);telemetry.Padding=new Padding(5,0,5,0);telemetry.Margin=new Padding(0,0,0,6);
   portfolioMetrics=L("Caixa e PnL virtual por modo",9);
   diagnosticsPage.Controls.Add(telemetry);
   var workspace=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Bg,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
   workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,294));workspace.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   var left=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=new Padding(0),ColumnCount=1,RowCount=2};
   left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.Absolute,74));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   activity.Dock=DockStyle.Fill;left.Controls.Add(activity,0,0);left.Controls.Add(decisionBody,0,1);
   workspace.Controls.Add(left,0,0);workspace.Controls.Add(OrderRail(),1,0);
   ag.Controls.Add(workspace);ag.Controls.Add(Flow(portfolioMetrics));ag.Controls.Add(MetricStrip());
   autoPaper.CheckedChanged+=delegate{if(!autoPaper.Checked){CancelQueues("Ordem cancelada: auto paper pausado");if(!storageFault)SaveAll();}if(autoPaper.Checked)exitSwitch.Checked=true;if(autoPaper.Checked&&storageFault){autoPaper.Checked=false;return;}UpdateAgent();};autoScan.CheckedChanged+=delegate{UpdateAgent();};researchOnly.CheckedChanged+=delegate{UpdateAgent();};foreach(TabPage page in tabs.TabPages)FixPage(page);
   BuildStudio();
   AddNav(ag,"Agente automático","◉");AddNav(scan,"Radar de tokens","▤");AddNav(inv,"Investigador","⌕");AddNav(narr,"Narrativas","≋");AddNav(paper,"Paper trading","↗");AddNav(br,"Axiom / Brave","↗");AddNav(research,"Laboratório","▧");AddNav(studio,"Pesquisa Pro","◎");AddNav(funnelPage,"Perfis / funil","▥");AddNav(replay,"Replay / testes","◫");AddNav(diagnosticsPage,"Diagnósticos","◈");AddNav(logpage,"Logs e fontes","≡");
   tabs.SelectedIndexChanged+=delegate{UpdateNav();if(tabs.SelectedTab==funnelPage)RenderFunnel();if(tabs.SelectedTab==diagnosticsPage)RenderDiagnostics();if(tabs.SelectedTab==studio)RefreshStudio();};tabs.SelectedTab=ag;UpdateNav();UpdateAgent();ApplyOpportunitySort(null,null);UpdateFocus();
   
   Log(BuildLabel+" • arquivo historico sem descarte por quantidade; cotacoes por par, qualidade registrada, fila de auditoria em duas etapas; nova coorte de testes; monitor visual de atividade e ordenação de oportunidades; carteiras independentes, replay local, monitor e diagnosticos; indices separados; calibracao historica somente apos 20 operacoes comparaveis. Fontes publicas: DEX Screener, GeckoTerminal, GoPlus e PublicNode. Axiom somente leitura experimental. Sem X/IA semantica, sem ordens reais.");RenderBook();}
 }
}
