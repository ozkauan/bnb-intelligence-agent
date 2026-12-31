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
  public const string BuildNumber="528",BuildLabel=ObservationResearch.CurrentEngine+"  |  BUILD "+BuildNumber;
  readonly Timer pulseTimer=new Timer();bool scanRunning=false,scanFailed=false;string scanPhase="Aguardando primeira consulta",scanIssue="";DateTime cycleStarted,lastSuccessfulCycle;int completedCycles;
  // Grids of the reports. The rest of the interface is in the Ui files and in the pages (46 to 49, 66 and 67).
  Grid positions,history,funnelGrid,funnelBlocks,apiGrid,diagReasons,shadowGrid,strategyStats,observationsGrid,replayGrid;ActionButton exportDiagnosticButton;
  readonly Timer healthTimer=new Timer();
  readonly DateTime sessionStarted=DateTime.UtcNow;DateTime previousHeartbeat;TimeSpan priorCpu;DateTime priorCpuTime;
  readonly Dictionary<string,string> previousDecision=new Dictionary<string,string>();readonly Dictionary<string,DateTime> decisionTimes=new Dictionary<string,DateTime>();
  readonly Dictionary<string,Token> lifecycle=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,DateTime> lifecycleTimes=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,int> recentBlocks=new Dictionary<string,int>();string lastConfig;long shadowSkipped;bool shadowFault,exporting;DateTime lastShadowSave;
  // Rejected candidates that found no free place in the study, by contract. Attempts repeat every cycle; contracts do not.
  readonly Dictionary<string,int> shadowRefused=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);int shadowInherited,shadowStarted;
  readonly List<ShadowStudy> shadows=new List<ShadowStudy>(),shadowCompleted=new List<ShadowStudy>();
  static readonly string[] StrategyNames={"Migrated Four.meme","New Pool","Momentum","Narrativa"};
  static readonly string[] ProfileNames=PaperProfile.All.Select(p=>p.Name).ToArray();
  ProfileSettings limits=ProfileSettings.Defaults();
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
  ComboBox portfolioView;Label monitorState,replayState;DateTime lastFrame,lastMonitor;int monitorFailures,framesOnDisk;
  // Values the engine reads. They have no window: the screens edit them through Toggle, NumberField and Picker.
  ComboBox strategyMode,migrationFilter,poolFilter;CheckBox dynamicExit,researchOnly,autoScan,autoPaper;NumericUpDown dailyLoss,lossStreak,trailGap,agentLiq,agentVol,agentTop,agentDev,minL,amount,fee,gas,slip,autoScore,autoTP,autoSL,autoMax;
  TextBox search,ca,thesis,bundle,insider,manualNarrative;RichTextBox logs;Label status,quote,selection,regimeLabel,auditState;ListBox axiomCandidates;
  List<string> newsHeadlines=new List<string>();DateTime newsAttempt;string newsState="RSS ainda não consultado";PendingPaper pending;readonly Dictionary<string,DateTime> auditAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,Token> tokens=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase); readonly HashSet<string> autoTraded=new HashSet<string>(StringComparer.OrdinalIgnoreCase); Token selected; Book book; bool busy=false,reading=false; readonly Timer timer=new Timer(); readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BNBIntelligenceAgentV2"); readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}; 
  // Tests never touch the user's folder. With a folder, the window opens the saved files exactly like the real program, without timers or network.
  MainForm(bool testOnly,string data=null){
   folder=data??Path.Combine(Path.GetTempPath(),"bnb-teste-"+Guid.NewGuid().ToString("N"));AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(1366,768);Font=Theme.Ui(13);
   if(data!=null){OpenData();Build();RestoreDesk();LoadStudies();return;}
   book=new Book();books["Legado/manual"]=book;
   foreach(var k in StrategyNames.Concat(ProfileNames).Concat(new[]{PortfolioRules.Shared}))books[k]=new Book{Cash=k==PortfolioRules.Shared?300:100};
   Build();
  }
  void OpenData(){
   book=LoadBook("Legado/manual");books["Legado/manual"]=book;
   foreach(var name in StrategyNames.Concat(ProfileNames).Concat(new[]{PortfolioRules.Shared}))books[name]=LoadBook(name);
   foreach(var kv in books)kv.Value.HighWater=Math.Max(kv.Value.HighWater,kv.Value.Equity.Select(z=>z.Value).DefaultIfEmpty(kv.Key==PortfolioRules.Shared?300:100).Max());LoadProfileLimits();LoadDurations();LoadEngine();LoadFrames();LoadShadows();LoadCensus();LoadStability();LoadSheets();RestoreCases();
  }
  public MainForm(){Text="BNB Intelligence  "+BuildLabel;AutoScaleMode=AutoScaleMode.None;var area=Screen.PrimaryScreen.WorkingArea;Size=new Size(Math.Min(area.Width,Theme.S(1480)),Math.Min(area.Height,Theme.S(900)));MinimumSize=new Size(Math.Min(area.Width,Theme.S(1080)),Math.Min(area.Height,Theme.S(640)));if(area.Width<=Theme.S(1540))WindowState=FormWindowState.Maximized;StartPosition=FormStartPosition.CenterScreen;Icon=AppIcon();DiagnosticsLog.Init(Path.Combine(folder,"diagnosticos-v57"));OpenData();Build();RestoreDesk();LoadStudies();ReportRecoveries();CaptureConfiguration();healthTimer.Interval=30000;healthTimer.Tick+=delegate{HealthHeartbeat("Heartbeat");};healthTimer.Start();HealthHeartbeat("Inicio");timer.Interval=30000;timer.Tick+=async delegate{await ScanTick();};timer.Start();monitorTimer.Interval=5000;monitorTimer.Tick+=async delegate{RetryStorage();if((autoPaper.Checked||exitSwitch.Checked)&&!monitoring&&!closing){await Monitor();await ConfirmEmpty();await SearchOthers();await RenewExits();}};monitorTimer.Start();followTimer.Interval=15000;followTimer.Tick+=async delegate{if(autoScan.Checked||autoPaper.Checked){await FollowObservations();await FollowCensus();}};followTimer.Start();pulseTimer.Interval=250;pulseTimer.Tick+=delegate{MeasureLag();WatchServices();UpdateLiveUi();};pulseTimer.Start();Shown+=async delegate{if(storageFault){Say(storageIssue,"Armazenamento: simulação bloqueada");AskRebuild();}else if(recoveries.Count+integrityNotes.Count>0)Say(string.Join("\n\n",recoveries.Concat(integrityNotes)),"Dados recuperados");if(!storageFault){AskLegacy();AskIntegrity();}var cross=CrossCheck();if(autoScan.Checked)await Scan();await cross;};FormClosing+=delegate(object closer,FormClosingEventArgs end){closing=true;healthTimer.Stop();HealthHeartbeat(FinalSave(end.CloseReason==CloseReason.UserClosing?(Func<string,bool>)(why=>Ask(why,"Operação não gravada","Tentar de novo","Fechar assim mesmo")):null)?"Encerramento":"Fechamento sem gravacao");SaveShadows();timer.Stop();monitorTimer.Stop();followTimer.Stop();pulseTimer.Stop();pulseTimer.Dispose();followTimer.Dispose();SavePrefsNow();images.Dispose();CancelQueues("Ordem cancelada: terminal fechado");FinalSave();DiagnosticsLog.Close();};}
 }
}
