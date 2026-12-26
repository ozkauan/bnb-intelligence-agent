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
 public partial class MainForm:Form {
  const string BuildLabel="V7.3  |  BUILD 519";
  readonly Color Bg=Color.FromArgb(9,11,15), PanelColor=Color.FromArgb(17,20,27), TextColor=Color.FromArgb(238,244,252), Muted=Color.FromArgb(158,169,188), Gold=Color.FromArgb(255,209,84), Green=Color.FromArgb(70,234,180);
  readonly Color BorderColor=Color.FromArgb(39,44,55), SidebarColor=Color.FromArgb(13,16,22), Red=Color.FromArgb(255,133,144), Blue=Color.FromArgb(126,185,255);
  readonly Timer pulseTimer=new Timer();readonly ToolTip hints=new ToolTip{AutoPopDelay=12000,InitialDelay=350,ReshowDelay=150};
  ActivityLamp activityLamp;Button startPaperButton,researchButton,pauseButton,opportunitySort;Label phaseLabel,lastCycleLabel,decisionCount;bool ascendingOpportunity=false,scanRunning=false,scanFailed=false;string scanPhase="Aguardando primeira consulta",scanIssue="";DateTime cycleStarted,lastSuccessfulCycle;int completedCycles;
  FlowLayoutPanel navigation; readonly Dictionary<TabPage,Button> navButtons=new Dictionary<TabPage,Button>(); Label pageTitle, modeLabel, kCount,kAudit,kPositions,kPnl,kCash,focusSymbol,focusInfo; Button focusInvestigate;
  TabPage agentPage,funnelPage;DataGridView funnelGrid,funnelBlocks;Label funnelSummary;
  TabPage diagnosticsPage;DataGridView apiGrid,diagReasons,shadowGrid;Label diagSummary,diagShadow;Button exportDiagnosticButton;
  readonly Timer healthTimer=new Timer();
  readonly DateTime sessionStarted=DateTime.UtcNow;DateTime previousHeartbeat;TimeSpan priorCpu;DateTime priorCpuTime;
  readonly Dictionary<string,string> previousDecision=new Dictionary<string,string>();readonly Dictionary<string,DateTime> decisionTimes=new Dictionary<string,DateTime>();
  readonly Dictionary<string,Token> lifecycle=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,DateTime> lifecycleTimes=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,int> recentBlocks=new Dictionary<string,int>();string lastConfig;long shadowSkipped;bool shadowFault,exporting;DateTime lastShadowSave;
  readonly List<ShadowStudy> shadows=new List<ShadowStudy>(),shadowCompleted=new List<ShadowStudy>();
  static readonly string[] StrategyNames={"Migrated Four.meme","New Pool","Momentum","Narrativa"};
  static readonly string[] ProfileNames=PaperProfile.All.Select(p=>p.Name).ToArray();
  ProfileSettings limits=ProfileSettings.Defaults(); Label portfolioMetrics,profileLimitsLabel;
  readonly Dictionary<string,Book> books=new Dictionary<string,Book>(StringComparer.Ordinal);
  readonly Dictionary<string,PendingPaper> queues=new Dictionary<string,PendingPaper>(StringComparer.Ordinal);
  readonly Dictionary<string,PendingPaper> watches=new Dictionary<string,PendingPaper>(StringComparer.Ordinal);
  readonly Dictionary<string,DateTime> holderAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase),permissionAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase),quoteAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);DateTime lastCross;
  readonly Dictionary<string,DateTime> archiveAttempts=new Dictionary<string,DateTime>(StringComparer.Ordinal),deepAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase),followAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,DateTime> alternativeAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);int lastAltCount,lastAltOk;
  readonly Dictionary<string,Token> trackedQuotes=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);
  Label researchSummary;ComboBox researchView;int lastAuditEligible,lastAuditOk,lastAuditFailures,lastDeepCount,lastFollowCount,lastFollowFailures;string followState="Acompanhamento: aguardando";
  readonly List<MarketFrame> frames=new List<MarketFrame>();
  readonly Timer monitorTimer=new Timer(),followTimer=new Timer();bool monitoring=false,following=false,closing=false,storageFault=false;string storageIssue,overrideMode;
  ComboBox portfolioView;Label monitorState,replayState;DataGridView replayGrid;DateTime lastFrame,lastMonitor;int monitorFailures,framesOnDisk;
 ComboBox strategyMode,migrationFilter,poolFilter; List<string> newsHeadlines=new List<string>(); DateTime newsAttempt; string newsState="RSS ainda nao consultado"; CheckBox dynamicExit,researchOnly; NumericUpDown dailyLoss,lossStreak,trailGap; DataGridView strategyStats,observationsGrid; Label regimeLabel,auditState; PendingPaper pending;
  DataGridView grid,positions,history,decisions; Label agentState; NumericUpDown agentLiq,agentVol,agentTop,agentDev; readonly Dictionary<string,DateTime> auditAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase); TabControl tabs; RichTextBox detail,logs,narratives; TextBox search,ca,thesis,bundle,insider,manualNarrative; Label status,cash,quote,selection; ComboBox sort; NumericUpDown minL,amount,fee,gas,slip,autoScore,autoTP,autoSL,autoMax; CheckBox autoScan,autoPaper; ListBox axiomCandidates;
  readonly Dictionary<string,Token> tokens=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase); readonly HashSet<string> autoTraded=new HashSet<string>(StringComparer.OrdinalIgnoreCase); Token selected; Book book; bool busy=false,reading=false; readonly Timer timer=new Timer(); readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BNBIntelligenceAgentV2"); readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}; 
  public static void TestLayout(){
   using(var window=new MainForm(true)){
    window.PerformLayout();
    var match=window.Controls.Find("EntradaUSD",true);
    if(window.ChosenMode()!=PortfolioRules.Shared||!window.exitSwitch.Checked||window.autoPaper.Checked||window.studio==null)throw new Exception("Inicialização do painel");if(match.Length!=1||!window.agentPage.Contains(match[0])||window.agentPage!=window.tabs.SelectedTab)throw new Exception("Entrada ausente do agente");
    var field=(NumericUpDown)match[0];if(field.Value!=window.amount.Value||field.Value!=5)throw new Exception("Valor inicial do painel");
    window.tabs.SelectedTab=window.studio;window.RefreshStudio();window.hints.Dispose();
   }
  }
  // Tests never touch the user's folder. With a folder, the window opens the saved files exactly like the real program, without timers or network.
  MainForm(bool testOnly,string data=null){
   folder=data??Path.Combine(Path.GetTempPath(),"bnb-teste-"+Guid.NewGuid().ToString("N"));ClientSize=new Size(1366,830);Font=new Font("Segoe UI",10);
   if(data!=null){OpenData();Build();RestoreDesk();LoadStudies();return;}
   book=new Book();books["Legado/manual"]=book;
   foreach(var k in StrategyNames.Concat(ProfileNames).Concat(new[]{PortfolioRules.Shared}))books[k]=new Book{Cash=k==PortfolioRules.Shared?300:100};
   Build();
  }
  void OpenData(){
   book=LoadBook("Legado/manual");books["Legado/manual"]=book;
   foreach(var name in StrategyNames.Concat(ProfileNames).Concat(new[]{PortfolioRules.Shared}))books[name]=LoadBook(name);
   foreach(var kv in books)kv.Value.HighWater=Math.Max(kv.Value.HighWater,kv.Value.Equity.Select(z=>z.Value).DefaultIfEmpty(kv.Key==PortfolioRules.Shared?300:100).Max());LoadProfileLimits();LoadDurations();LoadFrames();LoadShadows();
  }
  public MainForm(){Text="BNB Intelligence | "+BuildLabel+" • Windows";Width=1380;Height=870;MinimumSize=new Size(1080,700);StartPosition=FormStartPosition.CenterScreen;BackColor=Bg;ForeColor=TextColor;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;DiagnosticsLog.Init(Path.Combine(folder,"diagnosticos-v57"));OpenData();Build();RestoreDesk();LoadStudies();ReportRecoveries();CaptureConfiguration();healthTimer.Interval=30000;healthTimer.Tick+=delegate{HealthHeartbeat("Heartbeat");};healthTimer.Start();HealthHeartbeat("Inicio");timer.Interval=30000;timer.Tick+=async delegate{if(autoScan.Checked&&!busy)await Scan();};timer.Start();monitorTimer.Interval=5000;monitorTimer.Tick+=async delegate{RetryStorage();if((autoPaper.Checked||exitSwitch.Checked)&&!monitoring&&!closing){await Monitor();await ConfirmEmpty();await RenewExits();}};monitorTimer.Start();followTimer.Interval=15000;followTimer.Tick+=async delegate{if(autoScan.Checked||autoPaper.Checked)await FollowObservations();};followTimer.Start();pulseTimer.Interval=120;pulseTimer.Tick+=delegate{UpdateLiveUi();};pulseTimer.Start();Shown+=async delegate{if(storageFault)MessageBox.Show(storageIssue,"Armazenamento: simulacao bloqueada");else if(recoveries.Count>0)MessageBox.Show(string.Join("\n\n",recoveries),"Dados recuperados");if(!storageFault)AskLegacy();if(autoScan.Checked)await Scan();};FormClosing+=delegate{closing=true;healthTimer.Stop();HealthHeartbeat("Encerramento");SaveShadows();timer.Stop();monitorTimer.Stop();followTimer.Stop();pulseTimer.Stop();pulseTimer.Dispose();followTimer.Dispose();hints.Dispose();CancelQueues("Ordem cancelada: terminal fechado");SaveAll();DiagnosticsLog.Close();};}
 }
}
