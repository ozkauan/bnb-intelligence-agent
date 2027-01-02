using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- What the lists show. Built from the engine's own state after every cycle and every monitor reading.
  readonly Dictionary<string,TokenView> views=new Dictionary<string,TokenView>(StringComparer.OrdinalIgnoreCase);List<TokenView> shownViews=new List<TokenView>();
  readonly Dictionary<string,AgentState> knownStates=new Dictionary<string,AgentState>(StringComparer.OrdinalIgnoreCase);
  static string PlainReason(string reason){return reason!=null&&reason.StartsWith("Pesquisa: ",StringComparison.Ordinal)?reason.Substring(10):reason??"";}
  static AgentState StateOf(string reason){
   reason=PlainReason(reason);
   if(reason.StartsWith("COMPRA VIRTUAL",StringComparison.Ordinal))return AgentState.Bought;if(reason.StartsWith("Ordem virtual em fila",StringComparison.Ordinal))return AgentState.Queued;if(reason.StartsWith("Observando",StringComparison.Ordinal))return AgentState.Watching;
   if(reason=="Setup observado, sem ordem"||reason=="Aguardando vaga de observacao")return AgentState.Eligible;if(reason=="Agente pausado"||reason=="Armazenamento bloqueado")return AgentState.Paused;if(reason=="Liquidez suspeita")return AgentState.Suspect;
   switch(Verdict(reason)){case null:return reason.Contains("GoPlus")||reason.Contains("RPC")||reason.Contains("ermissoes")||reason.Contains("Impostos")||reason.Contains("BSC")?AgentState.WaitingAudit:AgentState.MissingData;case true:return AgentState.Eligible;default:return AgentState.Rejected;}
  }
  // true = passed, false = a rule said no, null = the answer is still missing. Missing data is never shown as approval.
  static bool? Verdict(string reason){
   if(reason==null)return true;if(reason.StartsWith("Nenhum perfil: ",StringComparison.Ordinal))reason=reason.Substring(15);string c=ObservationResearch.Category(reason);
   return c=="Dados pendentes"||c=="Falha de fonte"||reason.StartsWith("Aguardando",StringComparison.Ordinal)||reason.StartsWith("Candles adiados",StringComparison.Ordinal)||reason.StartsWith("Cotacao",StringComparison.Ordinal)||reason.Contains("nao verificad")||reason.Contains("insuficiente:")||reason.StartsWith("Risco desconhecido",StringComparison.Ordinal)||reason.StartsWith("Vinculos creator",StringComparison.Ordinal)?null:(bool?)false;
  }
  void Classify(TokenView v){
   var t=v.T;string a=t.Address;v.Reason="";v.Strategy=Strategy(t);
   ProfileDecision g;var reasons=groups.TryGetValue(a,out g)?g.Reasons.Values.ToArray():new string[0];
   if(Held(a)){v.State=AgentState.Bought;v.Reason="Posição simulada aberta";}else if(queues.Values.Any(q=>q.Address==a)){v.State=AgentState.Queued;v.Reason="Ordem virtual na fila";}else if(watches.Values.Any(q=>q.Address==a)){v.State=AgentState.Watching;v.Reason="Confirmando nova cotação e atividade";}
   else if(Suspect(a)){v.State=AgentState.Suspect;v.Reason="Pool com liquidez zerada ou divergente";}
   else if(reasons.Length==0)v.State=AgentState.Paused;
   else{string best=reasons.OrderBy(StateOf).First();v.State=StateOf(best);if(v.State==AgentState.Bought)v.State=AgentState.Rejected;v.Reason=Names.Human(PlainReason(best));if(v.Reason.StartsWith("Nenhum perfil: ",StringComparison.Ordinal))v.Reason=v.Reason.Substring(15);if(v.Reason=="Aguardando auditoria GoPlus")v.Reason="Sem resposta recente do GoPlus";}
   v.Tracked=v.State<=AgentState.Suspect||v.Followed||AnyProfileMarket(t);
  }
  void BuildViews(){
   TokenMetrics.TopLimit=(double)agentTop.Value;TokenMetrics.DevLimit=(double)agentDev.Value;
   var favorites=new HashSet<string>(Prefs.Favorites,StringComparer.OrdinalIgnoreCase);var follow=new HashSet<string>(Prefs.Follow,StringComparer.OrdinalIgnoreCase);var ignored=new HashSet<string>(Prefs.Ignored,StringComparer.OrdinalIgnoreCase);
   var alive=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var list=new List<TokenView>(tokens.Count);
   foreach(var t in tokens.Values){
    string key=ObservationResearch.Key(t);TokenView v;alive.Add(key);
    if(!views.TryGetValue(key,out v))views[key]=v=new TokenView{Key=key,Address=t.Address};
    else if(!object.ReferenceEquals(v.T,t)&&t.Seen>v.T.Seen&&Theme.Animations){double? was=v.T.MC??v.T.Price,now=v.T.MC.HasValue?t.MC:t.Price;if(was>0&&now>0&&was!=now){v.FlashUp=now>was;v.FlashUntil=DateTime.UtcNow.AddMilliseconds(900);}}
    v.T=t;v.Gone=false;v.Favorite=favorites.Contains(t.Address);v.Followed=follow.Contains(t.Address);Classify(v);if(Prefs.ShowIgnored||!ignored.Contains(t.Address))list.Add(v);
   }
   foreach(var key in views.Keys.Where(k=>!alive.Contains(k)).ToArray()){views.Remove(key);knownStates.Remove(key);}shownViews=list;
  }
  TokenView ViewOf(Token t){TokenView v;if(views.TryGetValue(ObservationResearch.Key(t),out v)&&object.ReferenceEquals(v.T,t))return v;v=new TokenView{Key=ObservationResearch.Key(t),Address=t.Address,T=t,Favorite=Prefs.Favorites.Contains(t.Address.ToLowerInvariant()),Followed=Prefs.Follow.Contains(t.Address.ToLowerInvariant())};Classify(v);return v;}
  // First selection only: the best executable token, as in earlier builds. Later refreshes never move the selection.
  void KeepSelection(){Token t;if(selected!=null){if(tokens.TryGetValue(selected.Address,out t))selected=t;return;}selected=tokens.Values.Where(PoolIdentity.Executable).OrderByDescending(x=>x.Opportunity).FirstOrDefault();}
  void RenderGrid(){if(header==null)return;UpdateNarratives();KeepSelection();RenderTokens();UpdateMetrics();}
  void RenderTokens(){using(ui.Step("Lista de tokens"))RenderTokensNow();}
  void RenderTokensNow(){if(header==null)return;BuildViews();if(TokenPages.Contains(page))RenderPage();}
  void RenderDecisionGroups(){
   RenderTokens();int left=6;foreach(var v in views.Values){
    AgentState old;bool had=knownStates.TryGetValue(v.Key,out old);knownStates[v.Key]=v.State;if(!had&&v.State!=AgentState.Eligible||had&&old==v.State||left==0)continue;
    if(v.State==AgentState.Eligible){Event(v.Symbol,v.Address,"Elegível: passou em todas as regras","check",Theme.Green,v.Strategy);left--;}else if(old==AgentState.Eligible&&v.State>AgentState.Suspect){Event(v.Symbol,v.Address,"Deixou de ser elegível","x",Theme.Text3,v.Reason);left--;}else if(v.State==AgentState.Rejected&&had){Event(v.Symbol,v.Address,"Rejeitado: "+v.Reason,"x",Theme.Text3,v.Strategy);left--;}else if(v.State==AgentState.Suspect){Event(v.Symbol,v.Address,"Liquidez suspeita","triangle-alert",Theme.Red,v.Reason);Notify("Liquidez suspeita em "+v.Symbol+". O valor fica desconhecido até a confirmação na BNB Chain.","triangle-alert",Theme.Red);left--;}
   }
  }

  // ---- Pulse
  readonly List<TokenColumn> pulseColumns=new List<TokenColumn>();TokenTable pulseTable;TextField pulseSearch;ActionButton panelButton,cardsButton,tableButton,ignoredButton,viewButton;PageBar pulseBar;Deck pulseDeck;Panel pulseBody;int pulseWaiting;
  Control BuildPulse(){
   pulseDeck=new Deck(false,1){BackColor=Theme.Border};foreach(var p in Prefs.Columns){var c=new TokenColumn(this,p);pulseColumns.Add(c);pulseDeck.Add(c,1,300);}if(Prefs.ColumnWeights!=null)pulseDeck.Weights=Prefs.ColumnWeights;foreach(var c in pulseColumns)pulseDeck.Show(c,!c.Settings.Hidden);pulseDeck.Resized=delegate{Prefs.ColumnWeights=pulseDeck.Weights;SavePrefs();};
   pulseTable=new TokenTable(this,()=>Prefs,Prefs.Radar){Visible=false};pulseTable.Sorted=delegate{SavePrefs();RenderPulse(true);};pulseTable.Columns=EditColumns;
   pulseBody=new Panel{BackColor=Theme.Bg};pulseBody.Controls.Add(pulseDeck);pulseBody.Controls.Add(pulseTable);
   cardsButton=B("Cartões",()=>TableMode(false),Tone.Segment,"layout-grid");tableButton=B("Tabela",()=>TableMode(true),Tone.Segment,"list");viewButton=B("Exibição",()=>OpenView(viewButton),Tone.Ghost,"sliders-horizontal");
   ignoredButton=B("",ToggleIgnored,Tone.Quiet,"eye-off");pulseSearch=new TextField(280,"Ticker, nome, CA ou pool","search");pulseSearch.Box.TextChanged+=delegate{RenderPulse(true);};panelButton=PanelButton();
   pulseBar=Page("Pulse",null,new Control[]{ignoredButton,pulseSearch,new SegmentBar(cardsButton,tableButton),viewButton,RefreshButton(),panelButton},true);var bar=pulseBar;
   PulseMode();return Stack(pulseBody,bar);
  }
  // The same two commands exist on every page that shows tokens.
  ActionButton RefreshButton(){var b=B("",async delegate{await Scan();},Tone.Quiet,"refresh-cw");b.AccessibleName="Atualizar agora";tips.SetToolTip(b,"Atualizar agora");return b;}
  readonly List<ActionButton> panelButtons=new List<ActionButton>();ActionButton themePanel;
  // Narrativas has its own list of tokens where the panel would be, so there it starts closed. In the other pages the panel follows the preference.
  // Below 1,500 px the panel opens over the lists, which keep their columns whole. There it opens when asked or when a token is chosen, and that is not saved.
  const int PanelBeside=1500;bool panelOver;bool PanelOver{get{return page!="Investigador"&&work.Width<Theme.S(PanelBeside);}}
  bool PanelOn{get{return page=="Narrativas"?themePanel!=null&&themePanel.On:PanelOver?panelOver:Prefs.InspectorOpen;}set{if(page=="Narrativas"&&themePanel!=null)themePanel.On=value;else if(PanelOver)panelOver=value;else Prefs.InspectorOpen=value;}}
  void PanelButtons(){foreach(var b in panelButtons){if(b!=themePanel&&page!="Narrativas")b.On=PanelOn;b.Invalidate();}}
  // Over the lists, never over the bar of the page: its commands stay in reach, the one that closes the panel among them.
  void FloatPanel(){
   Func<Control,PageBar> bar=c=>c==null?null:c.Controls.OfType<PageBar>().FirstOrDefault();work.FloatTop=()=>{var b=bar(pages.ContainsKey(page)?pages[page]:null);return b==null?0:b.Bottom;};foreach(var p in TokenPages){var b=bar(pages[p]);if(b!=null)b.SizeChanged+=delegate{work.PerformLayout();};}
   work.SizeChanged+=delegate{if(inspector.Over!=PanelOver)PlaceInspector();};
  }
  void PanelPreference(bool on){Prefs.InspectorOpen=on;if(!on)panelOver=false;PlaceInspector();SavePrefs();RenderInspector();}
  ActionButton PanelButton(){var b=B("",()=>ToggleInspector(!PanelOn),Tone.Quiet,"panel-right");b.On=Prefs.InspectorOpen;b.AccessibleName="Painel do token";tips.SetToolTip(b,"Mostrar ou recolher o painel do token (Esc recolhe)");panelButtons.Add(b);return b;}
  void PulseMode(){
   bool table=Prefs.TableMode;pulseDeck.Visible=!table;pulseTable.Visible=table;cardsButton.On=!table;tableButton.On=table;int n=Prefs.Ignored.Count;ignoredButton.On=Prefs.ShowIgnored;ignoredButton.Set((Prefs.ShowIgnored?"Mostrando ocultos ":"Ocultos ")+n,Tone.Quiet,"eye-off");ignoredButton.Fit();pulseBar.Show(pulseSearch,table);pulseBar.Show(ignoredButton,n>0);foreach(var b in new[]{cardsButton,tableButton,ignoredButton})b.Invalidate();
  }
  void TableMode(bool table){Prefs.TableMode=table;SavePrefs();PulseMode();RenderPulse(true);}
  void ToggleIgnored(){Prefs.ShowIgnored=!Prefs.ShowIgnored;SavePrefs();PulseMode();RenderTokens();}
  // Everything about how the lists look, in one menu. None of it reaches the agent.
  void OpenView(ActionButton near){
   bool table=Prefs.TableMode||!Showing("Pulse");var items=new List<ToolStripItem>{Ui.Head("Densidade")};foreach(var d in new[]{"Compacto","Normal","Expandido"}){string name=d;items.Add(Ui.Item(d,()=>{Prefs.Density=name;SavePrefs();PulseMode();RenderPage();},Prefs.Density==d));}
   items.Add(Ui.Line());items.Add(Ui.Item("Métricas dos cartões…",EditMetrics));items.Add(Ui.Item("Colunas da tabela…",EditColumns));
   if(!table){items.Add(Ui.Line());items.Add(Ui.Head("Colunas visíveis"));foreach(var c in pulseColumns){var x=c;items.Add(Ui.Item(x.Settings.View,()=>ShowColumn(x,x.Settings.Hidden),!x.Settings.Hidden,x.Settings.Hidden||pulseColumns.Count(y=>!y.Settings.Hidden)>1));}
    items.Add(Ui.Item("Restaurar colunas e larguras",()=>{var d=UiPrefs.DefaultColumns();for(int i=0;i<pulseColumns.Count;i++){var s=pulseColumns[i].Settings;s.View=d[i].View;s.Sort=d[i].Sort;s.Ascending=false;s.Preset="Todos";s.Filter=new VisualFilter();ShowColumn(pulseColumns[i],true);}pulseDeck.Weights=new double[]{1,1,1};Prefs.ColumnWeights=null;SavePrefs();RenderPulse(true);}));}
   viewNear=near;Ui.Drop(near,Ui.Menu(items.ToArray()),near.ClientRectangle);
  }
  Control viewNear;
  void ShowColumn(TokenColumn c,bool on){c.Settings.Hidden=!on;pulseDeck.Show(c,on);SavePrefs();RenderPulse(false);}
  internal void HideColumn(ColumnPrefs p){var c=pulseColumns.FirstOrDefault(x=>x.Settings==p);if(c!=null)ShowColumn(c,false);}
  internal static string[] SetupNames{get{return StrategyNames;}}
  internal void EditMetrics(){Choices("Métricas dos cards",TokenMetrics.All.Select(m=>m.Key).ToArray(),Prefs.Metrics,0,k=>TokenMetrics.Get(k).Label,TokenMetrics.Defaults,viewNear);}
  void EditColumns(){Choices("Colunas da tabela",TokenTable.All.Select(f=>f.Key).ToArray(),Prefs.TableColumns,1,k=>TokenTable.All.First(f=>f.Key==k).Label,TokenTable.Defaults,viewNear);}
  void Choices(string title,string[] all,List<string> on,int least,Func<string,string> name,string[] defaults,Control near){var f=new ChoiceList(title,all,on,least,name,defaults,()=>{SavePrefs();RenderPage();});if(near==null||!near.Visible)near=header;f.Place(near,near.ClientRectangle);f.Show(this);}
  void RenderPulse(bool force=false){
   if(pulseTable==null||!Showing("Pulse"))return;var scoped=ScopeTokens();if(!Prefs.TableMode){foreach(var c in pulseColumns)if(!c.Settings.Hidden){c.Load(scoped);if(force)c.Refresh(true);}return;}
   string q=pulseSearch.Text.Trim();FillTable(pulseTable,scoped.Where(v=>Searched(v,q)),force);
  }
  internal static bool Searched(TokenView v,string q){
   if(q.Length==0)return true;
   if(v.Market==null||v.Market.Chain!=Chains.Solana)return MatchesSearch(v.T,q)||(v.T.Pair??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
   return v.Market.Address.IndexOf(q,StringComparison.Ordinal)>=0||v.Market.Pair.IndexOf(q,StringComparison.Ordinal)>=0||
    (v.T.Symbol??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||(v.T.Name??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
  }
  void FillTable(TokenTable table,IEnumerable<TokenView> rows,bool force){
   var target=TokenOrder.Sort(rows,table.Order.Sort,table.Order.Ascending).ToList();bool hover=!force&&Prefs.HoverFreeze&&table.IsHandleCreated&&table.Visible&&Form.ActiveForm!=null&&table.ClientRectangle.Contains(table.PointToClient(Cursor.Position));
   table.Loading=FirstLoad;table.EmptyText=Offline??"Nenhum token passa nos filtros.";table.Selected=SelectedAddress;table.Set(FrozenOrder.Apply(table.Rows,target,hover,out pulseWaiting));
  }
  bool headScan;void RenderCycle(){if(headScan==scanRunning)return;headScan=scanRunning;foreach(var c in pulseColumns)c.Invalidate(true);}

  // ---- Actions of a token. They always receive the token itself, never a position in a list.
  Token Live(TokenView v){Token t;return tokens.TryGetValue(v.Address,out t)?t:v.T;}
  void Choose(Token t){selected=t;string a=t.Address;foreach(var c in pulseColumns){c.List.Selected=a;c.List.Invalidate();}foreach(var table in new[]{pulseTable,radar})if(table!=null){table.Selected=a;table.Invalidate();}ShowQuote();RenderInspector();if(Showing("Investigador"))ShowDetail();}
  public void Pick(TokenView v){if(v.Market!=null){netToken=v.Market;foreach(var col in pulseColumns){col.List.Selected=v.Key;col.List.Invalidate();}radar.Selected=pulseTable.Selected=v.Key;radar.Invalidate();pulseTable.Invalidate();RenderInspector();}else Choose(Live(v));if(PanelOver&&!PanelOn&&Prefs.InspectorOpen&&page!="Narrativas"&&TokenPages.Contains(page))ToggleInspector(true);}
  public void OpenToken(TokenView v){if(v.Market!=null){OpenNetToken(v.Market);return;}Choose(Live(v));Go("Investigador");}
  public void ToggleFavorite(TokenView v){if(Remote(v)){FlipMarket(v,Prefs.Favorites);return;}bool on=UiPrefs.Flip(Prefs.Favorites,v.Address);SavePrefs();Notify(on?v.Symbol+" nos favoritos":v.Symbol+" saiu dos favoritos","star",Theme.Focus,false);RenderTokens();RenderInspector();}
  public void CopyText(string text,string what){if(string.IsNullOrEmpty(text))return;Clipboard.SetText(text);Notify(what,"check",Theme.Green,false);}
  public void OpenLink(string url){Uri u;if(Uri.TryCreate(url,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http"))using(Process.Start(u.AbsoluteUri)){}}
  public Bitmap Picture(Token t){return images==null?null:images.Get(t.Image);}
  public void TokenMenu(TokenView v){
   if(Remote(v)){MarketMenu(v);return;}
   var t=Live(v);if(v.Market!=null)netToken=v.Market;Choose(t);string low=v.Address.ToLowerInvariant();bool followed=Prefs.Follow.Contains(low),hidden=Prefs.Ignored.Contains(low),pool=PublicApi.IsAddress(t.Pair);
   Ui.Menu(Ui.Head(v.Symbol+"  "+Fmt.Short(v.Address)),Ui.Item("Investigar",()=>OpenToken(v)),Ui.Item("Por que o agente decidiu assim",()=>Explain(v)),Ui.Item("Simular compra…",OpenTicket),Ui.Line(),
    Ui.Item("Copiar contrato",()=>CopyText(v.Address,"Contrato copiado")),Ui.Item("Copiar pool",()=>CopyText(t.Pair,"Pool copiado"),false,!string.IsNullOrEmpty(t.Pair)),Ui.Line(),
    Ui.Item(v.Favorite?"Remover dos favoritos":"Favoritar",()=>ToggleFavorite(v)),Ui.Item(followed?"Parar de acompanhar":"Acompanhar na lista",()=>{UiPrefs.Flip(Prefs.Follow,low);SavePrefs();RenderTokens();}),Ui.Item(hidden?"Voltar a mostrar":"Ocultar da interface",()=>{UiPrefs.Flip(Prefs.Ignored,low);SavePrefs();PulseMode();RenderTokens();Notify(hidden?v.Symbol+" voltou às listas":v.Symbol+" oculto só na interface. O agente continua avaliando.","eye-off",Theme.Cyan,false);}),Ui.Line(),
    Ui.Item("Site declarado pelo projeto",()=>OpenLink(t.Site),false,!string.IsNullOrEmpty(t.Site)),Ui.Item("Perfil no X declarado",()=>OpenLink(t.Twitter),false,!string.IsNullOrEmpty(t.Twitter)),Ui.Item("Telegram declarado",()=>OpenLink(t.Telegram),false,!string.IsNullOrEmpty(t.Telegram)),Ui.Line(),
    Ui.Item("Abrir no DexScreener",()=>OpenLink("https://dexscreener.com/bsc/"+(pool?t.Pair:v.Address))),Ui.Item("Abrir no BscScan",()=>OpenLink("https://bscscan.com/token/"+v.Address)),Ui.Item("Abrir na Axiom",()=>OpenLink("https://axiom.trade/meme/"+(pool?t.Pair:v.Address)+"?chain=bnb"))).Show(Cursor.Position);
  }
  void Explain(TokenView v){
   ProfileDecision g;var t=Live(v);string text=TokenView.Label(ViewOf(t).State)+"\n\n";
   if(groups.TryGetValue(v.Address,out g))text+=string.Join("\n",g.Reasons.Select(x=>Names.Label(x.Key)+": "+Names.Human(PlainReason(x.Value))));else text+="O agente ainda não avaliou este token neste ciclo.";
   Say(text+"\n\n"+StudyRules.Explanation(t),"Decisão sobre "+v.Symbol);
  }
  void OpenTicket(){VisitManual();Go("Portfólio",1);ShowQuote();thesisField.Box.Focus();}

  // ---- Side panel: the same rules, in the same order the engine applies them.
  void RenderInspector(){if(inspector==null||!work.Shown(inspector))return;if(NetScope.Shown!=Chains.Bsc&&(page=="Descobrir"||page=="Pulse")){inspector.Set(MarketReport());return;}inspector.Set(selected==null?null:Report(selected));}
  // Blocks of this token in the wallet of the agent that got furthest with it.
  internal List<Blocker> TokenBlockers(Token t){List<Blocker> list=null;foreach(var n in ActiveBookNames())ViewBook(n,()=>{var x=KnownBlockers(t);if(list==null||x.Count<list.Count)list=x;});return list??new List<Blocker>();}
  static readonly string[] ReportCosts={"Análise indisponível","Custo de entrar e sair","Alta para empatar","Alta até o take profit","Queda até o stop"};
  internal TokenReport Report(Token t){
   var r=new TokenReport{View=ViewOf(t)};var active=ActiveBookNames();string name=active.Length==0?"Conservador":active.FirstOrDefault(n=>{bool ok=false;ViewBook(n,()=>ok=MarketPrefilter(t)==null);return ok;})??active[0];
   ViewBook(name,()=>{
    var p=ActiveProfile(t);var limit=limits.Profiles[p.Name];r.Profile=p.Name;r.Trend=t.Structure;r.Confidence=Confidence(t,Stats(book,Cohort(t)));r.ConfidenceNote=Names.Human(CalibrationDetail(t));
    Action<string,bool?,string,string> add=(group,ok,label,detail)=>r.Decision.Add(new CheckLine(group,ok,label,detail));Func<double?,double,double,bool?> between=(v,min,max)=>!Fmt.Known(v)?(bool?)null:v>=min&&v<=max;
    string market="Mercado • "+p.Name;bool fresh=Fresh(t);
    add(market,fresh?(bool?)true:null,"Cotação recente",fresh?Fmt.Ago(t.Seen):"mais de 2 min");add(market,PoolIdentity.Executable(t),"Pool negociável",PoolIdentity.Kind(t));
    add(market,between(t.Liquidity,p.MinLiq,double.MaxValue),"Liquidez",Fmt.Usd(t.Liquidity)+" / mín. "+Fmt.Usd(p.MinLiq));add(market,between(t.Volume,p.MinVol,double.MaxValue),"Volume 5 min",Fmt.Usd(t.Volume)+" / mín. "+Fmt.Usd(p.MinVol));
    add(market,!t.Change.HasValue||!t.Buys.HasValue||!t.Sells.HasValue?(bool?)null:t.Change>0&&t.Buys>t.Sells,"Alta com mais compras",Fmt.Change(t.Change)+", "+Fmt.Count(t.Buys)+"/"+Fmt.Count(t.Sells));add(market,t.Opportunity>=p.MinScore,"Oportunidade",Fmt.Score(t.Opportunity)+" / mín. "+p.MinScore);
    add(market,between(t.MC,limit.MinMC,limit.MaxMC),"Market cap",Fmt.Usd(t.MC)+" / "+Fmt.Usd(limit.MinMC)+" a "+Fmt.Usd(limit.MaxMC));add(market,between(t.Age,limit.MinAge,limit.MaxAge),"Idade do pool",Fmt.Age(t.Age)+" / "+Fmt.Age(limit.MinAge)+" a "+Fmt.Age(limit.MaxAge));
    string gate=MarketPrefilter(t);if(gate!=null&&r.Decision.All(l=>l.Ok==true))add(market,Verdict(gate),"Filtro de mercado",Names.Human(gate));
    // Every contract rule that fails now, not only the first one that stops the engine.
    var contract=Blockers.Contract(t,(double)agentTop.Value,(double)agentDev.Value);if(contract.Count==0)add("Análise",true,"Contrato e distribuição",null);
    bool proven=DataTrace.Contradictions(t).Any(c=>c.Key=="creator"&&c.Direct);
    foreach(var b in contract)add("Análise",b.Kind==BlockKind.Pending||b.Kind==BlockKind.Source?(bool?)null:false,(b.Kind!=BlockKind.Contradiction||b.Text!="Concentracao acima do limite"?"":proven?"Contradição: ":"Suspeita: ")+Names.Human(b.Text),b.Detail);
    r.Indicators=DataTrace.Indicators(t,KnownBlockers(t));
    foreach(var x in new[]{new{L="Contrato lido na BNB Chain",R=PaperProfile.RpcWait(t)},new{L="Gráfico",R=ChartGate(t)},new{L="Transferências na BNB Chain",R=BscGate(t)},new{L="Estratégia e custos",R=SetupGate(t)},new{L="Segunda fonte de preço",R=MultiEvidence.QuoteGate(t)}})
     add("Análise",Verdict(x.R),x.L,x.R!=null?Names.Human(x.R):x.L=="Estratégia e custos"?Strategy(t):x.L=="Gráfico"?t.Structure:null);
    string wallet="Carteira • "+Names.Label(name),halt=RiskStop();bool already=PortfolioRules.Already(book,t.Address);int places=MaxPositions(name);
    add(wallet,Timely(t,45)?(bool?)true:null,"Preço com menos de 45 s",Fmt.Ago(t.Seen));add(wallet,Verdict(halt),"Limites de risco",halt==null?null:Names.Human(halt));add(wallet,!Suspect(t.Address),"Liquidez sem suspeita",null);add(wallet,!already,"Ainda não operado",already?"já operado nesta carteira":null);
    add(wallet,book.Positions.Count<places,"Vaga para posição",book.Positions.Count+" de "+places);add(wallet,book.Cash>=(double)amount.Value,"Saldo para a entrada",Fmt.Money(book.Cash));
   });
   bool audit=t.RecentSecurity;Action<string,bool?,string> safe=(label,ok,detail)=>r.Security.Add(new CheckLine("Contrato",ok,label,detail));Func<int?,bool?> no=x=>x==1?false:x==0&&audit?(bool?)true:null;Func<int?,string> say=x=>x==1?"sinalizado":x==0?audit?"não sinalizado":"leitura antiga":"não verificado";
   safe("Honeypot",t.EffectiveHoney==1?false:t.EffectiveHoney==0?(bool?)true:null,say(t.EffectiveHoney??t.Honey));safe("Venda liberada",no(t.CannotSell),say(t.CannotSell));safe("Mint",no(t.Mint),say(t.Mint));safe("Blacklist",no(t.Blacklist),say(t.Blacklist));
   var bt=t.EffectiveBuyTax;var st=t.EffectiveSellTax;safe("Impostos",!bt.HasValue||!st.HasValue?(bool?)null:bt<=5&&st<=5,Fmt.Pct(bt)+" compra, "+Fmt.Pct(st)+" venda");safe("Poderes do dono",!string.IsNullOrEmpty(t.OwnerRisks)?false:audit&&string.IsNullOrEmpty(t.OwnerMissing)?(bool?)true:null,!string.IsNullOrEmpty(t.OwnerRisks)?t.OwnerRisks:audit&&string.IsNullOrEmpty(t.OwnerMissing)?"sem alerta":"não verificado");
   var pm=t.Permission;bool rpc=pm!=null&&pm.Fresh(t);safe("Leitura direta no RPC",!rpc?(bool?)null:pm.NoCode||pm.Paused==true?false:pm.HasCode?(bool?)true:null,!rpc?"não consultado":pm.NoCode?"endereço sem contrato":pm.Paused==true?"pausado":pm.Proxy?"indício de proxy":pm.HasCode?"contrato encontrado":"sem resposta");
   safe("Top holders",!t.EffectiveTop.HasValue?(bool?)null:t.EffectiveTop<=(double)agentTop.Value,Fmt.Pct(t.EffectiveTop)+" / máx. "+agentTop.Value+"%");var hs=HolderState(t);safe("Leitura dos holders",hs.Stage==HolderStage.Done?(bool?)true:hs.Stage==HolderStage.Rejected||hs.Stage==HolderStage.Contradictory?(bool?)false:null,hs.Label+". "+hs.Detail);safe("Criador",!t.Dev.HasValue?(bool?)null:t.Dev<=(double)agentDev.Value,Fmt.Pct(t.Dev)+" / máx. "+agentDev.Value+"%");safe("LP bloqueada",!t.LP.HasValue?(bool?)null:t.LP>=80,t.LP.HasValue?Fmt.Pct(t.LP,0)+" informado, não é regra do agente":"não informado");
   r.Costs=ViableRows(Viable(t)).Where(x=>ReportCosts.Contains(Convert.ToString(x.Cells[0]))).ToList();string shown=Convert.ToString(portfolioView.SelectedItem);foreach(var b in books.OrderByDescending(b=>b.Key==shown)){var pos=b.Value.Positions.FirstOrDefault(x=>string.Equals(x.Address,t.Address,StringComparison.OrdinalIgnoreCase));if(pos==null)continue;r.Position=pos;r.Wallet=Names.Label(b.Key);r.PositionPnl=MarkValue(pos)-pos.Cost;break;}
   return r;
  }
 }
}
