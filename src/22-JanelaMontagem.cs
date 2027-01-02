using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm:ITokenHost {
  HeaderBar header;StatusBar bar;AlertStrip alert;Panel host;Deck work;Inspector inspector;Toast toast;TokenImages images;
  readonly Dictionary<string,Control> pages=new Dictionary<string,Control>();string page="Pulse";bool chartWide;
  public bool Refreshing{get{return scanRunning;}} public string Offline{get{return tokens.Count==0&&scanFailed?"As fontes não responderam. "+(autoScan.Checked?"O scanner tenta de novo a cada 30 segundos.":"Use Atualizar para tentar de novo."):null;}} public bool FirstLoad{get{return tokens.Count==0&&!scanFailed&&(scanRunning||lastSuccessfulCycle==DateTime.MinValue&&autoScan.Checked);}}
  public string SelectedAddress{get{if(NetScope.Shown!=Chains.Bsc)return netToken==null?null:netToken.ToString();return selected==null?null:selected.Address;}}

  // The options of the engine, with the same values, limits and reactions of the earlier builds. Nothing here depends on a screen.
  void BuildEngine(){
   minL=N(0,100000000,0,0);amount=N(5,100000,.01m);fee=N(.8m,99);gas=N(.06m,100);slip=N(1,99);autoScore=N(55,100,0,0);autoTP=N(30,10000,1,0);autoSL=N(20,100,1,0);autoMax=N(1,10,1,0);
   dailyLoss=N(10,100000,1);lossStreak=N(3,30,1,0);trailGap=N(12,100,1,0);exposure=N(15,1000000,.01m);ddLimit=N(15,100,1);agentLiq=N(10000,100000000,0,0);agentVol=N(500,100000000,0,0);agentTop=N(45,100,0,0);agentDev=N(10,100,0,0);
   autoScan=Option(true);autoPaper=Option(false);exitSwitch=Option(true);researchOnly=Option(true);dynamicExit=Option(true);followWallet=Option(Prefs.FollowWallet);
   migrationFilter=Choice("Todos","Migrados Four.meme","Na curva Four.meme","Migracao ND");migrationFilter.SelectedIndex=0;poolFilter=Choice("Pools com liquidez","Todos os tipos","Curva Four.meme","Pool ID 32 bytes","Sem liquidez/ID");poolFilter.SelectedIndex=0;
   researchView=Choice("Todas ("+ObservationResearch.CurrentEngine+")","Historico total");researchView.SelectedIndex=0;
   portfolioView=Choice(ProfileNames.Concat(new[]{PortfolioRules.Shared}).Concat(StrategyNames).Cast<object>().Concat(new object[]{"Legado/manual"}).ToArray());portfolioView.SelectedItem=PortfolioRules.Shared;book=books[PortfolioRules.Shared];
   strategyMode=Choice(new object[]{PortfolioRules.Lab,PortfolioRules.Shared}.Concat(ProfileNames.Cast<object>()).ToArray());strategyMode.SelectedItem=PortfolioRules.Shared;
   status=new Label();auditState=L("Pesquisa: aguardando primeiro ciclo");monitorState=L("Monitor: aguardando posições");regimeLabel=L("Amplitude do scanner: aguardando");selection=new Label();quote=new Label();thesis=new TextBox();
  }
  void WireEngine(){
   foreach(var v in new[]{amount,fee,gas,slip})v.ValueChanged+=delegate{ShowQuote();RenderBook();};
   amount.ValueChanged+=delegate{bool on=autoPaper.Checked;autoPaper.Checked=false;CancelQueues("Valor da entrada alterado");CaptureConfiguration();if(on)Notify("Entrada alterada. O Auto Paper foi pausado: confira e inicie de novo.","pause",Theme.Amber);};
   exitSwitch.CheckedChanged+=delegate{ServiceSwitched(exitSwitch,"monitor de saídas",ServiceState.ExitsOff);if(!exitSwitch.Checked)autoPaper.Checked=false;else emergency=false;UpdateAgent();};
   strategyMode.SelectedIndexChanged+=delegate{autoPaper.Checked=false;CancelQueues("Modo de carteira alterado");SyncWallet();UpdateMetrics();CaptureConfiguration();RenderFunnel();};
   portfolioView.SelectedIndexChanged+=delegate{var name=Convert.ToString(portfolioView.SelectedItem);if(books.ContainsKey(name)){book=books[name];if(!selectingWallet)WalletPicked(name);UpdateMetrics();RenderBook();ShowDetail();lastBar=DateTime.MinValue;UpdateLiveUi();}};followWallet.CheckedChanged+=delegate{FollowChanged();};
   autoPaper.CheckedChanged+=delegate{if(!autoPaper.Checked){CancelQueues("Ordem cancelada: auto paper pausado");if(!storageFault)SaveAll();}else{emergency=false;exitSwitch.Checked=true;}if(autoPaper.Checked&&storageFault){autoPaper.Checked=false;return;}UpdateAgent();};
   autoScan.CheckedChanged+=delegate{ServiceSwitched(autoScan,"scanner",ServiceState.ScannerOff);if(autoScan.Checked)emergency=false;UpdateAgent();};researchOnly.CheckedChanged+=delegate{UpdateAgent();};
   researchView.SelectedIndexChanged+=delegate{RenderResearch();};foreach(var c in new[]{poolFilter,migrationFilter})c.SelectedIndexChanged+=delegate{RenderRadar();};minL.ValueChanged+=delegate{RenderRadar();};
  }

  void Build(){
   LoadPrefs();BuildEngine();BackColor=Theme.Bg;ForeColor=Theme.Text;KeyPreview=true;DoubleBuffered=true;Ui.Dress(tips);Ui.Failure=e=>{Log(e.Message);Notify(e.Message,"triangle-alert",Theme.Amber);};
   images=new TokenImages(this){Enabled=Prefs.Images};images.Arrived=delegate{foreach(var c in pulseColumns)c.List.Invalidate();if(inspector!=null)inspector.Invalidate();};
   header=new HeaderBar{Go=name=>Go(name),Search=OpenPalette,Bell=OpenNotices,StartPause=StartOrPause,AgentMenu=AgentMenu,WalletMenu=()=>WalletMenu(header)};bar=new StatusBar{Open=name=>Go(name),WalletMenu=()=>WalletMenu(bar),PresetMenu=PresetMenu,OpenList=ToggleDock};
   inspector=new Inspector(this){Close=()=>ToggleInspector(false),Evidence=()=>{Go("Investigador");evidencePages.Index=0;},Buy=()=>OpenTicket(),Audit=async delegate{await Audit();},Auditing=()=>busy};
   host=new Panel{BackColor=Theme.Bg,Margin=new Padding(0)};alert=new AlertStrip("Religar saídas",RestoreExits);work=new Deck(false,1);work.BackColor=Theme.Border;work.Add(host,1,480).AddFixed(inspector,Prefs.InspectorWidth,320);work.Resized=delegate{Prefs.InspectorWidth=Math.Max(320,Math.Min(560,work.SizeOf(inspector)));SavePrefs();};
   Add("Pulse",BuildPulse());Add("Descobrir",BuildDiscover());Add("Investigador",BuildInvestigator());Add("Narrativas",BuildNarratives());Add("Portfólio",BuildPortfolio());Add("Agente",BuildAgent());Add("Redes",BuildDesks());Add("Laboratório",BuildLab());Add("Replay",BuildReplay());Add("Diagnósticos",BuildDiagnostics());Add("Configurações",BuildSettings());
   toast=new Toast();Controls.Add(toast);Controls.Add(work);BuildDock();foot=new Stack(DockStyle.Bottom,new Control[]{dock,bar},()=>DockOpen?DockHeight():0,()=>Theme.S(StatusBar.High));Controls.Add(foot);strips=new Stack(DockStyle.Top,new Control[]{alert,late},()=>alert.Showing?Theme.S(38):0,()=>late.Showing?Theme.S(38):0);Controls.Add(strips);Controls.Add(header);FloatPanel();WireEngine();Go("Pulse");
   Log(BuildLabel+" • motor "+ObservationResearch.CurrentEngine+". Fontes públicas: DEX Screener, GeckoTerminal, GoPlus, Honeypot.is e nós públicos da BNB Chain. Axiom somente leitura experimental. Sem ordens reais.");
   RenderBook();UpdateAgent();
  }
  void Add(string name,Control c){c.Dock=DockStyle.Fill;c.Visible=false;pages[name]=c;host.Controls.Add(c);}
  bool Showing(string name){return page==name;}
  static readonly string[] TokenPages={"Pulse","Descobrir","Investigador","Narrativas"};
  void Go(string name,int section=-1){
   if(!pages.ContainsKey(name))return;TipWindow.Dismiss();if(name!=page)chartWide=false;if(name!="Portfólio")RestoreWallet(true);page=name;var s=pages[name] as Sections??pages[name].Controls.OfType<Sections>().FirstOrDefault();if(s!=null&&section>=0)s.Index=section;
   host.SuspendLayout();pages[name].Visible=true;foreach(var p in pages)if(p.Key!=name)p.Value.Visible=false;host.ResumeLayout();pages[name].BringToFront();ShowNetwork();PlaceInspector();RenderPage();UpdateLiveUi();
  }
  void PlaceInspector(){inspector.Deep=page=="Investigador";inspector.Over=PanelOver;work.Float(inspector,PanelOver);PanelButtons();work.Show(inspector,PanelOn&&!chartWide&&TokenPages.Contains(page)&&!NetworkPage);work.PerformLayout();}
  void ToggleInspector(bool open){PanelOn=open;PlaceInspector();SavePrefs();RenderInspector();PanelButtons();}
  // Only the page on the screen is drawn; the others are brought up to date when they open.
  void RenderPage(){
   if(NetworkPage){RenderNetwork();return;}
   switch(page){
    case "Pulse":RenderPulse();break;case "Descobrir":RenderRadar();break;case "Investigador":ShowDetail();break;case "Narrativas":RenderNarratives();break;case "Portfólio":RenderBook();break;
    case "Agente":RenderFunnel();RenderAgent();break;case "Laboratório":RenderResearch();break;case "Diagnósticos":RenderDiagnostics();break;case "Redes":RenderDesks();break;
   }RenderInspector();
  }

  protected override bool ProcessCmdKey(ref Message msg,Keys k){
   if(k==Keys.F12&&exitSwitch!=null){Emergency();return true;}
   switch(k){
    case Keys.Control|Keys.K:OpenPalette();return true;case Keys.Control|Keys.F:FocusFilter();return true;
    case Keys.Control|Keys.D1:Go("Pulse");return true;case Keys.Control|Keys.D2:Go("Portfólio");return true;case Keys.Control|Keys.D3:Go("Agente");return true;case Keys.Control|Keys.D4:Go("Laboratório");return true;
    case Keys.Control|Keys.J:ToggleDock(dockPages.Index);return true;
    case Keys.Escape:if(chartWide){WideChart(false);return true;}if(!(ActiveControl is TextBoxBase&&ActiveControl.Visible)&&PanelOn&&TokenPages.Contains(page)){ToggleInspector(false);return true;}break;
   }
   return base.ProcessCmdKey(ref msg,k);
  }
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Theme.DarkTitle(this);}
  protected override void OnShown(EventArgs e){base.OnShown(e);if(pulseColumns.Count>0)pulseColumns[0].List.Select();}
  void FocusFilter(){if(Showing("Portfólio")){portfolioPages.Index=0;portfolioLists.Index=0;historySearch.Box.Focus();return;}if(Showing("Descobrir")){search.Focus();return;}Go("Pulse");if(Prefs.TableMode){pulseSearch.Box.Focus();return;}var c=pulseColumns.FirstOrDefault(x=>!x.Settings.Hidden);if(c!=null)c.FocusSearch();}

  // ---- Preferences of the interface, apart from the engine settings. A bad file here never blocks the simulation.
  internal UiPrefs Prefs=new UiPrefs();DateTime prefsDue=DateTime.MaxValue;bool prefsBroken;
  string PrefsPath(){return System.IO.Path.Combine(folder,"interface-v1.json");}
  void LoadPrefs(){try{var p=PrefsPath();if(System.IO.File.Exists(p))Prefs=js.Deserialize<UiPrefs>(ReadText(p))??new UiPrefs();}catch(Exception e){prefsBroken=true;Prefs=new UiPrefs();recoveries.Add("Preferências da interface ilegíveis: "+e.Message+". Foram usados os padrões; carteiras e motor não são afetados.");}Prefs.Clean();Theme.Animations=Prefs.Animations;}
  internal void SavePrefs(){prefsDue=DateTime.UtcNow.AddSeconds(1);}
  void SavePrefsNow(){
   if(prefsDue==DateTime.MaxValue)return;prefsDue=DateTime.MaxValue;
   try{if(prefsBroken){System.IO.File.Copy(PrefsPath(),PrefsPath()+".corrompido",true);prefsBroken=false;}Atomic(PrefsPath(),js.Serialize(Prefs));}catch(Exception e){Log("Preferências da interface não gravadas: "+e.Message);}
  }
 }
}
