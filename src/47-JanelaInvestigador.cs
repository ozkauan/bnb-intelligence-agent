using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- Investigador: chart above, evidence below.
  CandleChart chart;TransferMap map;Deck research;Sections evidencePages;Grid evidence,holderGrid;RichTextBox signalReport;TokenHead tokenHead;ActionButton candlesButton,mapButton,capButton,wideButton;bool showMap,showCap;
  Control BuildInvestigator(){
   var caField=new TextField(300,"Contrato ou pool da BNB Chain","search");ca=caField.Box;ca.KeyDown+=async delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Lookup(ca.Text.Trim());}};
   candlesButton=B("Candles",()=>MapMode(false),Tone.Segment,"chart-candlestick");mapButton=B("Transferências",()=>MapMode(true),Tone.Segment,"network");capButton=B("Market cap",()=>{showCap=!showCap;ShowChart();},Tone.Ghost,"chart-line");tips.SetToolTip(capButton,"Mostrar o gráfico em market cap ou em preço");wideButton=B("Expandir",()=>WideChart(!chartWide),Tone.Ghost,"maximize-2");tokenHead=new TokenHead(this);
   var bar=Page("Investigador",null,new Control[]{caField,B("Consultar",async delegate{await Lookup(ca.Text.Trim());}),PanelButton()},true);
   var tools=new Panel{BackColor=Theme.Panel,Height=Theme.S(40)};var toolsLeft=new Control[]{new SegmentBar(candlesButton,mapButton),capButton};var toolsRight=new Control[]{B("Ajustar",()=>chart.Fit(),Tone.Ghost,"rotate-ccw"),wideButton,B("Atualizar evidências",async delegate{await Audit();},Tone.Primary,"refresh-cw")};
   foreach(var c in toolsLeft.Concat(toolsRight))tools.Controls.Add(c);LayoutEventHandler place=delegate{int x=Theme.S(Theme.Gutter),y=Theme.S(1);foreach(var c in toolsLeft){c.Location=new Point(x,y);x+=c.Width+Theme.S(8);}x=tools.Width-Theme.S(Theme.Gutter);foreach(var c in toolsRight.Reverse()){x-=c.Width;c.Location=new Point(x,y);x-=Theme.S(6);}};tools.Layout+=place;wideButton.SizeChanged+=delegate{tools.PerformLayout();};
   chart=new CandleChart{BackColor=Theme.Panel};map=new TransferMap{Visible=false,BackColor=Theme.Panel,Copy=a=>CopyText(a,"Endereço copiado")};var canvas=new Panel{BackColor=Theme.Panel};canvas.Controls.Add(chart);canvas.Controls.Add(map);
   evidence=G("Grupo","Dado","Valor","Fonte e horário").Widths(70,100,190,110);evidence.Empty="Escolha um token para ver as evidências.";holderGrid=G("Tipo","Endereço ou registro","Quantidade","Detalhe").Widths(60,190,60,110);holderGrid.Empty="Sem amostra de holders ou transferências. Use Atualizar evidências.";
   signalReport=R();var manual=new FlowLayoutPanel{FlowDirection=FlowDirection.LeftToRight,Padding=Theme.Pad(Theme.Gutter,12,12,8),BackColor=Theme.Panel,AutoScroll=true};Theme.DarkScroll(manual);
   var bf=new TextField(90);bundle=bf.Box;var inf=new TextField(90);insider=inf.Box;var nf=new TextField(200);manualNarrative=nf.Box;var note=L("Anotações suas, marcadas como não verificadas. Percentuais manuais aparecem só na interface. Uma narrativa manual tira o token do setup Narrativa.");note.MaximumSize=new Size(Theme.S(640),0);
   manual.Controls.AddRange(new Control[]{L("Bundle %"),bf,L("Insider %"),inf,L("Narrativa"),nf,B("Salvar",Manual,Tone.Primary,"save")});manual.SetFlowBreak(manual.Controls[6],true);manual.Controls.Add(note);
   evidencePages=new Sections(new[]{"Evidências técnicas","Sinais e cenários","Holders e transferências","Dados manuais","Origem e conferência","Risco e cadeia"},Frame(evidence),Frame(signalReport,8),Frame(holderGrid),Frame(manual),BuildTrace(),BuildIndicators());evidencePages.Changed=i=>ShowDetail();
   research=new Deck(true,1);research.Add(Stack(canvas,tokenHead,tools),1.25,280).Add(evidencePages,1,140);MapMode(false);return Stack(research,bar);
  }
  void MapMode(bool on){showMap=on;map.Visible=on;chart.Visible=!on;candlesButton.On=!on;mapButton.On=on;candlesButton.Invalidate();mapButton.Invalidate();ShowChart();}
  void WideChart(bool on){chartWide=on;research.Show(evidencePages,!on);wideButton.Set(on?"Reduzir":"Expandir",Tone.Ghost,"maximize-2");wideButton.On=on;wideButton.Fit();PlaceInspector();}
  void ShowChart(){
   if(chart==null)return;var t=selected;capButton.On=showCap;capButton.Invalidate();tokenHead.Set(t==null?null:ViewOf(t));map.Token=t;map.Invalidate();
   if(t==null){chart.EmptyText="Escolha um token no Pulse ou busque com Ctrl+K.";chart.Set(null,null);return;}
   chart.EmptyText=(t.ChartEvidence??"").StartsWith("GeckoTerminal OHLCV ND",StringComparison.Ordinal)?"A fonte de candles não respondeu para este pool.":t.Bars!=null&&!t.FreshChart?"Os candles têm mais de 5 minutos. Use Atualizar evidências.":"Candles ainda não consultados. Use Atualizar evidências.";
   chart.Set(ObservationResearch.Key(t),t.FreshChart?t.Bars:null);chart.Last=Fresh(t)?t.Price:null;chart.Supply=t.MC>0&&t.Price>0?t.MC/t.Price:null;chart.MarketCap=showCap&&chart.Supply.HasValue;
   chart.Caption="1 min"+(chart.Missing>0?"  "+chart.Missing+" min sem negócio":"")+"  consulta "+Fmt.Ago(t.ChartSeen);
   chart.Levels.Clear();chart.Marks.Clear();if(t.Support>0)chart.Levels.Add(new ChartLevel{Price=t.Support.Value,Label="Suporte",Tint=Theme.Text2});if(t.Resistance>0)chart.Levels.Add(new ChartLevel{Price=t.Resistance.Value,Label="Resistência",Tint=Theme.Text2});
   var p=book.Positions.FirstOrDefault(x=>string.Equals(x.Address,t.Address,StringComparison.OrdinalIgnoreCase)&&(string.IsNullOrEmpty(x.EntryPair)||ObservationResearch.SamePair(x.EntryPair,x.EntryDex,t)))
    ??books.Values.SelectMany(b=>b.Positions).FirstOrDefault(x=>string.Equals(x.Address,t.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(x.EntryPair,x.EntryDex,t));
   if(p!=null&&p.EntryPrice>0){
    chart.Levels.Add(new ChartLevel{Price=p.EntryPrice.Value,Label="Entrada",Tint=Theme.Text,Dash=false});chart.Marks.Add(new ChartMark{Time=p.Created,Price=p.EntryPrice.Value,Buy=true,Text="Compra simulada"});
    Action<double?,string,Color> level=(price,label,tint)=>{if(price.HasValue)chart.Levels.Add(new ChartLevel{Price=price.Value,Label=label,Tint=tint});};
    level(PriceFor(p,p.Cost*(1-(double)autoSL.Value/100)),"Stop loss",Theme.Red);bool dynamicPosition=dynamicExit.Checked&&p.Strategy!=null;if(!(dynamicPosition&&p.Partial))level(PriceFor(p,p.Cost*(1+(double)autoTP.Value/100)),dynamicPosition?"Realização parcial":"Take profit",Theme.Green);
    if(dynamicExit.Checked&&p.Partial){double initial=Math.Max(p.InitialCost,p.Cost);level(PriceFor(p,(p.PeakPnl-(double)trailGap.Value)/100*initial+initial-p.Proceeds),"Trailing",Theme.Purple);}
   }
   chart.Invalidate();
  }
  // Price at which the sale, after every cost the simulator charges, is worth the given amount. The engine compares net values, not raw prices.
  double? PriceFor(Position p,double value){
   var q=PositionQuote(p);if(!Priced(q)||!(q.Price>0)||value<=0)return null;var t=q.Copy();double low=0,high=q.Price.Value;Func<double,double> net=x=>{t.Price=x;return NetSell(p,t,1);};
   for(int i=0;i<60&&net(high)<value;i++)high*=2;if(net(high)<value)return null;for(int i=0;i<60;i++){double mid=(low+high)/2;if(net(mid)<value)low=mid;else high=mid;}return high;
  }
  void ShowDetail(){
   ShowQuote();if(evidence==null||!Showing("Investigador"))return;ShowChart();var t=selected;
   if(t!=null&&!bundle.Focused&&!insider.Focused&&!manualNarrative.Focused){bundle.Text=t.Bundle.HasValue?t.Bundle.Value.ToString(CultureInfo.InvariantCulture):"";insider.Text=t.Insider.HasValue?t.Insider.Value.ToString(CultureInfo.InvariantCulture):"";manualNarrative.Text=t.ManualSource==null?"":t.Narrative;}
   if(evidencePages.Index==0)evidence.Sync(Evidence(t));else if(evidencePages.Index==1)SetText(signalReport,SignalText(t));else if(evidencePages.Index==2)holderGrid.Sync(HolderEvidence(t));else if(evidencePages.Index==4)RenderTrace(t);else if(evidencePages.Index==5)RenderIndicators(t);
  }
  static string At(DateTime seen){return seen==DateTime.MinValue?"não consultado":seen.ToLocalTime().ToString("dd/MM HH:mm:ss");}
  // Every technical field of the token with its source and time.
  List<GridRow> Evidence(Token t){
   var rows=new List<GridRow>();if(t==null)return rows;Action<string,string,string,string> add=(g,k,v,s)=>{var r=new GridRow(g+k,g,k,string.IsNullOrEmpty(v)?Fmt.None:Names.Human(v),s).Tint(0,Theme.Text3).Tint(3,Theme.Text3);if(string.IsNullOrEmpty(v)||v==Fmt.None||v=="—")r.Tint(2,Theme.Text3);if(!string.IsNullOrEmpty(v)&&v.Length>50)r.Tip(2,Names.Human(v));rows.Add(r);};
   string dex="DEX Screener, "+At(t.Seen),go="GoPlus, "+At(t.SecuritySeen),alt="Honeypot.is, "+At(t.AltSeen),chain="RPC BNB, "+At(t.ChainSeen),gecko="GeckoTerminal, "+At(t.ChartSeen);
   add("Identidade","Contrato",t.Address,t.Source);add("Identidade","Pool",t.Pair,dex);add("Identidade","DEX e tipo",(t.Dex??Fmt.None)+", "+PoolIdentity.Kind(t),dex);add("Identidade","Qualidade da cotação",PoolIdentity.Executable(t)&&ObservationResearch.MarketQuote(t)?"Identidade, preço e liquidez válidos. A hora é da consulta, não do negócio.":"Somente pesquisa ou dados insuficientes para simulação.","Regra local");add("Identidade","Criador",t.Creator,go);
   add("Mercado","Preço",Fmt.Price(t.Price),dex);add("Mercado","Market cap",Fmt.Full(t.MC),dex);add("Mercado","Liquidez",Fmt.Full(t.Liquidity),dex);add("Mercado","Volume 5 min",Fmt.Full(t.Volume),dex);add("Mercado","Variação 5 min",Fmt.Change(t.Change),dex);add("Mercado","Compras / vendas",Fmt.Count(t.Buys)+" / "+Fmt.Count(t.Sells),dex);add("Mercado","Idade do pool",Fmt.Age(t.Age),dex);add("Mercado","Volume entre consultas",Fmt.Change(t.VolumeGrowth),"Cálculo local");
   var viable=Viable(t);foreach(var x in ViableRows(viable))add("Viabilidade",Convert.ToString(x.Cells[0]),Convert.ToString(x.Cells[1])+" ("+Convert.ToString(x.Cells[2])+")","Cálculo local, só informativo");
   if(viable.Exit!=null&&viable.Issue==null){var rules=new RuleCase{Token=t,V=viable}.Refused();add("Viabilidade","Critérios em teste",rules.Length==0?"Nenhum recusaria com os dados de agora":"Recusariam: "+string.Join(", ",ShadowRule.All.Where(r=>rules.Contains(r.Key)).Select(r=>r.Name)),"Não bloqueiam compras");}
   var q=t.ConfirmedPrice;add("Mercado","Segunda fonte de preço",q==null?null:q.State+". Primária "+Fmt.Price(q.Primary)+", secundária "+Fmt.Price(q.Secondary),q==null?"não consultado":"GeckoTerminal, "+At(q.Seen));
   add("Contrato","Resposta do GoPlus",t.SecurityIssue??(t.RecentSecurity?"Recente":"Sem resposta recente"),go);add("Contrato","Honeypot",Flag(t.Honey),go);add("Contrato","Mint",Flag(t.Mint),go);add("Contrato","Blacklist",Flag(t.Blacklist),go);add("Contrato","Bloqueio de venda",Flag(t.CannotSell),go);add("Contrato","Poderes do dono",string.IsNullOrEmpty(t.OwnerRisks)?string.IsNullOrEmpty(t.OwnerMissing)?t.RecentSecurity?"Sem alerta":null:"Não verificados: "+t.OwnerMissing:t.OwnerRisks,go);
   add("Contrato","Imposto compra / venda",Fmt.Pct(t.BuyTax)+" / "+Fmt.Pct(t.SellTax),go);add("Contrato","Impostos usados pelo motor",Fmt.Pct(t.EffectiveBuyTax)+" / "+Fmt.Pct(t.EffectiveSellTax),"Maior valor entre as fontes");add("Contrato","LP bloqueada",Fmt.Pct(t.LP),go);add("Contrato","Permissões que faltam",string.Join(", ",PaperProfile.Missing(t)),"Regra local");add("Contrato","Campos recebidos",t.SecurityFields,go);
   add("Contrato","Honeypot.is",t.AltSeen==DateTime.MinValue?null:"Simulação "+(t.AltSimulation?"concluída":"sem resultado")+", honeypot "+Flag(t.AltHoney)+", taxas "+Fmt.Pct(t.AltBuyTax)+" / "+Fmt.Pct(t.AltSellTax)+(t.AltCritical?", alerta crítico":"")+(string.IsNullOrEmpty(t.AltIssue)?"":". "+t.AltIssue),alt);
   var pm=t.Permission;add("Contrato","Leitura direta",pm==null?null:pm.Issue+", dono "+pm.Owner+", pausado "+(pm.Paused==true?"sim":pm.Paused==false?"não":Fmt.None)+", proxy "+(pm.Proxy?"indício":"sem indício"),pm==null?"não consultado":"RPC BNB, "+At(pm.Seen));
   add("Distribuição","Holders",Fmt.Count(t.Holders),go);add("Distribuição","Top holders, amostra",Fmt.Pct(t.Top),go);add("Distribuição","Top holders usado pelo motor",Fmt.Pct(t.EffectiveTop),MultiEvidence.TopSource(t));add("Distribuição","Criador",Fmt.Pct(t.Dev),go);
   var h=t.HolderVerified;add("Distribuição","Saldos conferidos",h==null?null:h.State+", "+h.Issue+", bloco "+h.Block+", contratos não classificados "+Fmt.Pct(h.OtherContracts)+", pool "+Fmt.Pct(h.ExactPool),h==null?"não consultado":"RPC BNB, "+At(h.Seen));add("Distribuição","Fonte alternativa de holders",Fmt.Pct(t.HolderAltTop)+(string.IsNullOrEmpty(t.HolderAltIssue)?"":", "+t.HolderAltIssue),t.HolderAltSeen==DateTime.MinValue?"não consultado":At(t.HolderAltSeen));
   add("Na cadeia","Resumo",t.ChainEvidence,chain);add("Na cadeia","Regra do motor",EvidenceResearch.ChainGate(t)??"Amostra passou nos filtros experimentais","Regra local");add("Na cadeia","Destinos no bloco mais cheio",Fmt.Pct(t.PeakBlockShare,0),chain);add("Na cadeia","Criador e compradores em comum",Fmt.Pct(t.CreatorOverlap,0),chain);add("Na cadeia","Destinos repetidos",Fmt.Pct(t.RepeatedRecipientShare,0),chain);
   add("Migração","Four.meme",t.MigrationEvidence??"Não verificada","RPC BNB, "+At(t.MigrationSeen));add("Migração","Progresso da curva",Fmt.Pct(t.CurveProgress),"Leitura do contrato");
   add("Gráfico","Consulta",t.ChartEvidence??"Candles não consultados",gecko);add("Gráfico","Estrutura",t.Structure,gecko);add("Gráfico","Volume 6 min / 6 min anteriores",t.VolumeRatio.HasValue?t.VolumeRatio.Value.ToString("0.00",CultureInfo.InvariantCulture)+"×":null,"Cálculo local");add("Gráfico","Suporte / resistência",Fmt.Price(t.Support)+" / "+Fmt.Price(t.Resistance),"Cálculo local");add("Gráfico","Retração Fibonacci",Fmt.Pct(t.FibRetracement),"Cálculo local");add("Gráfico","Uniformidade dos corpos (CV)",t.Uniformity.HasValue?t.Uniformity.Value.ToString("0.000",CultureInfo.InvariantCulture):null,"Cálculo local");
   add("Motor","Oportunidade",Fmt.Score(t.Opportunity)+" / 100","Nota heurística");add("Motor","Risco",Fmt.Score(t.Risk)+" / 100","Maior é pior");add("Motor","Narrativa",Names.Label(t.Narrative)+", nota "+Fmt.Score(t.NarrativeScore),t.NarrativeEvidence==null?"Nome e ticker":Names.Human(t.NarrativeEvidence));add("Motor","Notícias com o nome",NewsMatches(t),"RSS, coincidência de nome");foreach(var i in DataTrace.Indicators(t,TokenBlockers(t)))add("Informação",i.Name,i.Text+(i.Percent.HasValue?" ("+Fmt.Pct(i.Percent,0)+")":"")+". "+i.Detail,i.Formula);var hs=HolderState(t);add("Distribuição","Leitura dos holders",hs.Label+". "+hs.Detail,"Fila do agente");add("Motor","Confiança histórica",Confidence(t,Stats(book,Cohort(t))),CalibrationDetail(t));add("Motor","Setups",StudyRules.Explanation(t),"Regra local");
   if(t.Bundle.HasValue||t.Insider.HasValue)add("Manual","Bundle / insider",Fmt.Pct(t.Bundle)+" / "+Fmt.Pct(t.Insider),"Informado por você, não verificado");return rows;
  }
  List<GridRow> HolderEvidence(Token t){
   var rows=new List<GridRow>();if(t==null)return rows;foreach(var h in t.HolderRows)rows.Add(new GridRow(h,"Holder",h,"","GoPlus, "+At(t.SecuritySeen)));
   if(t.Links!=null&&t.RecentChain)foreach(var g in t.Links.GroupBy(x=>x.Wallet).OrderByDescending(g=>g.Count()).Take(60))rows.Add(new GridRow(g.Key,"Transferência",g.Key,g.Count(),"Origem: "+string.Join(" e ",g.Select(x=>x.Origin=="Pool"?"pool":"criador").Distinct())).Tint(0,watchList.Contains(g.Key)?Theme.Focus:Theme.Text2));return rows;
  }
  string SignalText(Token t){
   if(t==null)return "Escolha um token no Pulse.";var s=ResearchTests.Analyze(t,null,Wallets(t).Any(w=>watchList.Contains(w)));
   return "Sinais experimentais: "+(s.Names.Count==0?"nenhum agora":string.Join(", ",s.Names))+"\nAlertas: "+(s.Alerts.Count==0?"nenhum":string.Join(", ",s.Alerts))+"\nVWAP "+Fmt.Price(s.Vwap)+"   suporte "+Fmt.Price(s.Low)+"   resistência "+Fmt.Price(s.High)+"   5 min "+Fmt.Change(s.Trend5)+"   volume relativo "+(s.VolRatio.HasValue?s.VolRatio.Value.ToString("0.00",CultureInfo.InvariantCulture)+"×":Fmt.None)+"\n\n"+StressText();
  }

  // ---- Descobrir: the full radar with the filters of the earlier builds, Axiom and other networks.
  TokenTable radar;Sections discoverPages;Label radarCount;
  Control BuildDiscover(){
   radar=new TokenTable(this,()=>Prefs,Prefs.Radar);radar.Sorted=delegate{SavePrefs();RenderRadar(true);};radar.Columns=EditColumns;var sf=new TextField(260,"Ticker, nome ou CA","search");search=sf.Box;search.TextChanged+=delegate{RenderRadar(true);};radarCount=L("");
   var bar=Strip(sf,new Picker(poolFilter,220,"Pool"),new Picker(migrationFilter,220,"Migração"),L("Liquidez mín."),new NumberField(minL,96,"US$"),radarCount);ActionButton look=null;look=B("Exibição",()=>OpenView(look),Tone.Ghost,"sliders-horizontal");
   axiomCandidates=new ListBox{Dock=DockStyle.Fill,BackColor=Theme.Panel,ForeColor=Theme.Text,Font=Theme.Mono(13),BorderStyle=BorderStyle.None,IntegralHeight=false};Theme.DarkScroll(axiomCandidates);var info=L("Lê só endereços públicos visíveis na aba Pulse. Não clica, não compra e não assina nada.");
   var axiom=Stack(Frame(axiomCandidates,8),Strip(B("Abrir Pulse no Brave",BraveReader.Open,Tone.Primary,"external-link"),B("Ler aba Pulse (experimental)",async delegate{await ReadBrave();},Tone.Quiet,"eye"),B("Investigar selecionado",async delegate{if(axiomCandidates.SelectedItem!=null)await Lookup(axiomCandidates.SelectedItem.ToString());},Tone.Quiet,"crosshair"),B("Copiar selecionado",delegate{if(axiomCandidates.SelectedItem!=null)CopyText(axiomCandidates.SelectedItem.ToString(),"Endereço copiado");},Tone.Quiet,"copy")),Strip(info));
   discoverPages=new Sections(new[]{"Radar completo","Axiom / Brave","Outras redes"},Stack(Frame(radar),bar),axiom,BuildNetworks());discoverPages.Changed=i=>RenderRadar();return Stack(discoverPages,Page("Scanner",null,new Control[]{look,RefreshButton(),PanelButton()},true));
  }
  void RenderRadar(bool force=false){
   if(radar==null||!Showing("Descobrir")||discoverPages.Index!=0)return;string q=search.Text.Trim();double min=(double)minL.Value;IEnumerable<TokenView> rows=shownViews.Where(v=>Searched(v,q)&&(min==0||(v.T.Liquidity??0)>=min));
   if(poolFilter.SelectedIndex!=1)rows=rows.Where(v=>poolFilter.SelectedIndex==0?PoolIdentity.Executable(v.T):PoolIdentity.Kind(v.T)==Convert.ToString(poolFilter.SelectedItem));
   if(migrationFilter.SelectedIndex!=0)rows=rows.Where(v=>migrationFilter.SelectedIndex==1?v.T.FreshMigration&&v.T.Migrated==true:migrationFilter.SelectedIndex==2?v.T.FreshMigration&&v.T.Migrated==false:!v.T.FreshMigration||!v.T.Migrated.HasValue);
   FillTable(radar,rows,force);radarCount.Text=radar.Rows.Count+" de "+shownViews.Count+" tokens";
  }
  Control BuildNetworks(){
   var term=new TextField(230,"Nome ou ticker","search");term.Text="meme";var market=G("Rede","Token","Preço","Liquidez","Vol. 5m","5m","DEX","Contrato","Pool").Right(2,3,4,5);market.Empty="Busque um nome para comparar pares em BSC, Ethereum, Base e Solana.";var msg=L("Só leitura, sem auditoria de contrato nesta aba.");Panel body=new Panel{BackColor=Theme.Bg};
   Action find=async delegate{
    string q=term.Text.Trim();if(q.Length<2||q.Length>100)return;msg.Text="Consultando DEX Screener…";
    try{var rows=await System.Threading.Tasks.Task.Run(()=>PublicApi.Explore(q));if(closing)return;market.Sync(rows.Select(x=>new GridRow(x,x.Chain,x.Symbol,Fmt.Price(x.Price),Fmt.Usd(x.Liquidity),Fmt.Usd(x.Volume),Fmt.Change(x.Change),x.Dex,x.Address,x.Pair)).ToArray());msg.Text=rows.Count+" pares às "+DateTime.Now.ToString("HH:mm:ss")+", só leitura";}
    catch(Exception){if(!closing)msg.Text="Consulta indisponível agora.";}
   };term.Box.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;find();}};
   Sandbox(body,market);return Stack(body,Strip(term,B("Buscar em 4 redes",find,Tone.Primary,"search"),msg));
  }

  // ---- Narrativas
  Grid themes,newsGrid;RichTextBox socialReport;Sections narrativePages;Label newsLabel;
  Control BuildNarratives(){
   themes=G("Tema","Tokens","Volume 5m","Participação","Índice médio","Em alta 5m","Líder","MC do líder").Widths(130,60,80,80,80,80,110,80).Right(1,2,3,4,5,7);themes.Empty="Sem cotações recentes para agrupar.";themes.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;string name=Convert.ToString(themes.Rows[e.RowIndex].Tag);var lead=tokens.Values.Where(t=>Fresh(t)&&(t.Narrative??"Nao classificado")==name).OrderByDescending(t=>t.Volume??0).FirstOrDefault();if(lead!=null){Choose(lead);Go("Investigador");}};
   newsGrid=G("Tema","Título").Widths(40,220);newsGrid.Empty="O RSS é consultado durante a pesquisa automática, no máximo a cada 10 minutos.";newsLabel=L("");
   var paste=new TextField(600,null);paste.Box.Multiline=true;paste.Box.MaxLength=40000;paste.Box.ScrollBars=ScrollBars.Vertical;paste.Dock=DockStyle.Fill;var holder=new Panel{Height=Theme.S(110),BackColor=Theme.Bg,Padding=Theme.Pad(Theme.Gutter,0,Theme.Gutter,10)};holder.Controls.Add(paste);paste.Resize+=delegate{paste.Box.SetBounds(Theme.S(9),Theme.S(7),paste.Width-Theme.S(16),paste.Height-Theme.S(14));};
   socialReport=R();socialReport.Text="Cole textos públicos no campo acima, um por linha. A análise local conta termos e repetições. A busca no X é opcional e usa a variável BNB_X_BEARER do Windows. Não cole segredos aqui.";var query=new TextField(240,null);query.Text="BNB OR Binance OR 币安";
   Action social=async delegate{
    string q=query.Text.Trim();if(q.Length==0||q.Length>400)return;if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BNB_X_BEARER"))){socialReport.Text=PublicApi.Social(q);return;}
    if(!Confirm("Enviar a consulta à API do X? Seu plano pode cobrar por esta busca.","X, acesso opcional","Enviar consulta"))return;
    try{var text=await System.Threading.Tasks.Task.Run(()=>PublicApi.Social(q));if(!closing)socialReport.Text=text;}catch(Exception){if(!closing)socialReport.Text="X indisponível. Confira permissão, saldo e limite de acesso.";}
   };
   narrativePages=new Sections(new[]{"Temas","Notícias","Textos e X"}.Concat(SocialTabs).ToArray(),new Control[]{Stack(Frame(themes),Strip(L("Agrupamento local pelo nome e ticker. Mede atividade no radar, não viralidade. Clique duas vezes para abrir o líder."))),Stack(Frame(newsGrid),Strip(newsLabel)),
    Stack(Frame(socialReport,8),Strip(B("Analisar textos",delegate{socialReport.Text=ResearchTests.TextStats(paste.Box.Lines);},Tone.Primary,"newspaper"),B("RSS e radar",ShowThemes),query,B("Consultar X",social,Tone.Quiet,"send")),holder)}.Concat(SocialPages()).ToArray());narrativePages.Changed=i=>RenderNarratives();return Stack(narrativePages,Page("Narrativas",new Control[]{Note("Só observação. Não gera compra. Mede atividade no radar, não viralidade.")},new Control[]{RefreshButton(),PanelButton()},true));
  }
  void RenderNarratives(){
   if(themes==null||!Showing("Narrativas"))return;var list=tokens.Values.Where(t=>Fresh(t)).ToArray();double total=list.Sum(t=>t.Volume??0);
   themes.Sync(list.GroupBy(t=>t.Narrative??"Nao classificado").OrderByDescending(g=>g.Sum(t=>t.Volume??0)).Select(g=>{var lead=g.OrderByDescending(t=>t.Volume??0).First();var score=g.Where(t=>t.NarrativeScore.HasValue).Select(t=>t.NarrativeScore).DefaultIfEmpty(null).Average();double volume=g.Sum(t=>t.Volume??0);return new GridRow(g.Key,Names.Label(g.Key),g.Count(),Fmt.Usd(volume),total>0?Fmt.Pct(100*volume/total,0):Fmt.None,Fmt.Score(score),g.Count(t=>t.Change>0)+" de "+g.Count(t=>t.Change.HasValue),lead.Symbol,Fmt.Usd(lead.MC)).Tint(4,score.HasValue?Theme.Text:Theme.Text3);}).ToArray());
   newsLabel.Text=Names.Human(newsState)+". Contexto, não comprova narrativa.";newsGrid.Sync(newsHeadlines.Select(h=>new GridRow(h,Names.Label(PublicApi.Classify(h)),h)).ToArray());RenderSocial();
  }
  void ShowThemes(){
   var b=new StringBuilder("Termos locais e títulos RSS disponíveis\n");var list=tokens.Values.Where(t=>Fresh(t)).ToArray();
   foreach(var group in list.GroupBy(t=>t.Narrative).OrderByDescending(g=>g.Sum(t=>t.Volume??0)))b.AppendLine(Names.Label(group.Key)+"   "+group.Count()+" tokens   volume 5 min "+USD(group.Sum(x=>x.Volume??0)));
   b.AppendLine("\nSímbolos repetidos. Pode haver cópias ou coincidências.");foreach(var group in list.Where(x=>!string.IsNullOrWhiteSpace(x.Symbol)).GroupBy(x=>x.Symbol.Trim().ToUpperInvariant()).Where(g=>g.Count()>1))b.AppendLine(group.Key+" × "+group.Count());
   b.AppendLine("\nRSS: "+ResearchTests.TextStats(newsHeadlines));foreach(var title in newsHeadlines)b.AppendLine(title);socialReport.Text=b.ToString();
  }
 }
}
