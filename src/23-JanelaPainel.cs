using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  bool emergency;readonly List<Notice> notices=new List<Notice>();int unseen;DateTime lastBar;ShellState shell=new ShellState();
  readonly List<AgentEvent> events=new List<AgentEvent>();
  double dayPnl;List<string> riskStops=new List<string>();

  // ---- Notices: a short toast now and the full text in the bell.
  void Notify(string text,string icon,Color tint,bool keep=true){
   if(keep){notices.Insert(0,new Notice{Time=DateTime.UtcNow,Text=text,Icon=icon,Tint=tint});if(notices.Count>120)notices.RemoveAt(120);unseen++;}
   if(toast!=null&&Visible&&!closing)toast.Pop(text,icon,tint,tint==Theme.Red||tint==Theme.Amber?6500:2200);
  }
  // ---- Real events only: every call is made where the engine already recorded the same fact.
  void Event(string symbol,string address,string text,string icon,Color tint,string detail=null,string chain=Chains.Bsc){events.Add(new AgentEvent{Chain=chain,Time=DateTime.UtcNow,Symbol=symbol,Address=address,Text=text,Icon=icon,Tint=tint,Detail=detail});if(events.Count>600)events.RemoveRange(0,100);}

  double? MarkValue(Position p){var t=PositionQuote(p);return Timely(t,15)&&Priced(t)?(double?)NetSell(p,t,1):null;}
  static double Today(Book b){return b.History.Where(h=>h.Pnl.HasValue&&h.Time.ToLocalTime().Date==DateTime.Now.Date).Sum(h=>h.Pnl.Value);}
  void UpdateMetrics(){
   if(book==null||strategyMode==null)return;dayPnl=Today(book);var names=ActiveBookNames();var stops=new List<string>();
   foreach(var n in names)ViewBook(n,()=>{string why=RiskStop();if(why!=null)stops.Add(names.Length>1?Names.Label(n)+": "+Names.Human(why):Names.Human(why));});riskStops=stops;
  }
  AgentStatus Status(){
   bool paper=autoPaper.Checked&&!storageFault,scan=autoScan.Checked,work=scanRunning||monitoring||following||busy,on=paper||scan;var now=DateTime.UtcNow;bool stale=lastSuccessfulCycle!=DateTime.MinValue&&now-lastSuccessfulCycle>TimeSpan.FromMinutes(2);int active=ActiveBookNames().Length;
   var s=new AgentStatus{Working=work,CanPause=on};Action<string,string,Color,string> set=(label,icon,tint,detail)=>{s.Label=label;s.Icon=icon;s.Tint=tint;s.Detail=detail;};
   if(emergency)set("Emergência","octagon-x",Theme.Red,"Parada F12: scanner, compras e monitor de saídas desligados. Posições mantidas sem monitoramento.");
   else if(storageFault)set("Entradas bloqueadas","ban",Theme.Red,"Falha de armazenamento: "+(storageIssue??"consulte Diagnósticos"));
   else if(!on)set("Pausado","pause",Theme.Text2,exitSwitch.Checked?"Scanner e compras pausados. Saídas continuam monitoradas.":"Scanner, compras e monitor de saídas desligados.");
   else if(scanRunning)set("Analisando","refresh-cw",Theme.BlueText,scanPhase);
   else if(scanFailed)set("Falha de fonte","triangle-alert",Theme.Red,"Último ciclo falhou: "+scanIssue+(scan?". Nova tentativa automática.":"."));
   else if(scan&&lastSuccessfulCycle==DateTime.MinValue||stale&&scan)set("Aguardando dados","clock",Theme.Amber,stale?"Os dados do último ciclo estão antigos.":"Aguardando a primeira resposta do scanner.");
   else if(paper&&active>0&&riskStops.Count>=active)set("Entradas bloqueadas","ban",Theme.Amber,"Limite de risco atingido. Saídas continuam ativas.");
   else if(paper&&(queues.Count>0||watches.Count>0))set("Observando","eye",Theme.Cyan,"Confirmando "+(watches.Count+queues.Count)+(watches.Count+queues.Count==1?" candidato":" candidatos")+" antes da compra simulada.");
   else if(paper)set("Rodando","play",Theme.Green,WorldClock.Notice()!=null?WorldClock.Notice():scan?"Auto Paper ativo. Scanner a cada 30 s e monitor a cada 5 s.":"Auto Paper ativo com o scanner pausado.");
   else set("Observando","eye",Theme.BlueText,researchOnly.Checked?"Pesquisa ativa com o Auto Paper desligado. Nada é comprado.":"Scanner ativo com o Auto Paper desligado.");
   return s;
  }
  // Source names of the status bar and the public hosts they use.
  static readonly string[][] Hosts={new[]{"DEX Screener","DEX","api.dexscreener.com"},new[]{"GoPlus","GoPlus","api.gopluslabs.io"},new[]{"Honeypot.is","Honeypot","api.honeypot.is"},new[]{"GeckoTerminal","Gecko","api.geckoterminal.com"},new[]{"RPC BNB","RPC","publicnode|bnbchain|nodereal"}};
  List<SourceStatus> Sources(){
   var rows=DiagnosticsLog.ApiRows();var list=new List<SourceStatus>();var now=DateTime.UtcNow;
   foreach(var h in Hosts){
    var mine=rows.Where(r=>h[2].Split('|').Any(x=>r.Provider.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();var s=new SourceStatus{Name=h[0],Short=h[1],Detail="Nenhuma consulta nesta sessão."};list.Add(s);if(mine.Length==0)continue;
    var last=mine.OrderByDescending(r=>r.Last).First();s.Seen=last.Last;var timed=mine.Where(r=>r.LastMs>0).OrderByDescending(r=>r.Last).FirstOrDefault();if(timed!=null)s.Latency=timed.LastMs;string st=last.LastStatus??"";bool good=st.StartsWith("HTTP OK",StringComparison.Ordinal)||st.StartsWith("RPC OK",StringComparison.Ordinal)||st=="RPC parcial"||st.StartsWith("Cache",StringComparison.Ordinal)||st.StartsWith("RSS OK",StringComparison.Ordinal);
    s.State=st=="HTTP 429"||st.StartsWith("Pausa 429",StringComparison.Ordinal)?SourceState.Limited:st.StartsWith("Orcamento",StringComparison.Ordinal)||st.StartsWith("Pausa local",StringComparison.Ordinal)?SourceState.Waiting:!good?SourceState.Down:now-last.Last>TimeSpan.FromMinutes(2)?h[1]=="DEX"&&autoScan.Checked?SourceState.Stale:SourceState.Waiting:SourceState.Ok;
    s.Detail="Última resposta: "+Names.Human(st)+". "+mine.Sum(r=>r.Calls)+" consultas e "+mine.Sum(r=>r.Failures)+" falhas nesta sessão.";
   }return list;
  }
  void UpdateLiveUi(){
   if(closing||header==null||strategyMode==null)return;var now=DateTime.UtcNow;var a=Status();
   if(now-lastBar>=TimeSpan.FromSeconds(1)||!shell.ScopeControls&&shell.Agent.Signature!=a.Signature){
    lastBar=now;var w=Wallet(ShownWallet());var s=new ShellState{Agent=a,Page=page,Wallet=Names.Label(w.Name),Balance=Fmt.Money(w.Cash),DayPnl=Fmt.Signed(w.Today),Day=w.Today,Total=Fmt.Signed(w.Realized),Open=Fmt.Signed(w.OpenPnl),Places=w.Positions+" de "+w.Places,Exposed=Fmt.Money(w.Exposure)+" de "+Fmt.Money((double)exposure.Value),Role=WalletRole(w.Name),Equity=Fmt.Money(w.Equity)+(w.PendingCount>0?w.Equity.HasValue?" com a pendência em zero":" até a confirmação":""),Pending=w.PendingCount==0?null:Fmt.Money(w.Pending)+" em "+w.PendingCount+(w.PendingCount==1?" posição":" posições")+" há "+Fmt.Span(w.PendingFor),Differs=!w.Operating,Following=followWallet.Checked,Unseen=unseen,Build=ObservationResearch.CurrentEngine+" · Build "+BuildNumber,Sources=Sources()};
    var working=ActiveBookNames();s.AgentName=AgentLabel();if(working.Length==1){s.AgentWallet=Names.Label(working[0]);s.AgentToday=Today(books[working[0]]);s.AgentDay=Fmt.Signed(s.AgentToday);}else if(working.Contains(ShownWallet()))s.AgentWallet=s.Wallet;else if(working.Length>1)s.AgentWallet="Agente: "+working.Length+" carteiras";
    var first=Prefs.Columns.FirstOrDefault(c=>!c.Hidden)??Prefs.Radar;s.Preset=first.Preset.Length>0?first.Preset:"Personalizado";s.ScannerOn=autoScan.Checked;s.MonitorOn=exitSwitch.Checked&&!storageFault;s.PaperOn=autoPaper.Checked&&!storageFault;
    s.Decisions=events.Count(e=>NetScope.Has(e.Chain));s.Positions=books.Values.Sum(b=>b.Positions.Count);s.Dock=DockOpen?dockPages.Index:-1;s.Unwatched=s.MonitorOn?0:books.Values.Sum(b=>b.Positions.Count);s.Scanner=s.ScannerOn?"Scanner ligado":"Scanner pausado";s.Monitor=s.MonitorOn?"Saídas ligadas":"Saídas desligadas";s.Paper=s.PaperOn?"Auto Paper ligado":"Auto Paper desligado";s.LastUpdate=lastSuccessfulCycle==DateTime.MinValue?"Sem atualização":"Atualizado "+Fmt.Ago(lastSuccessfulCycle);
    s.Alerts=riskStops.Count+(storageFault?1:0)+emptyPools.Count+s.Sources.Count(q=>q.State==SourceState.Down||q.State==SourceState.Limited);ShowAgentBalance(s);shell=s;header.Set(s);bar.Set(s);alert.Set(UnwatchedText(s.Unwatched),storageFault?"Abrir diagnósticos":"Religar saídas");late.Set(LateText(now),"Ver fontes");RenderDock();RenderCycle();if(Showing("Agente"))RenderAgentState();if(now>=prefsDue)SavePrefsNow();
   }else if(shell.Page!=page||shell.Unseen!=unseen){shell.Page=page;lastBar=DateTime.MinValue;UpdateLiveUi();}
  }
  void UpdateAgent(){UpdateMetrics();lastBar=DateTime.MinValue;UpdateLiveUi();}
  void SetScanPhase(string phase){scanPhase=phase;UpdateLiveUi();}

  // ---- Commands of the header
  async void StartPaper(){if(autoPaper.Checked&&autoScan.Checked)return;if(storageFault){Notify("Simulação bloqueada: "+storageIssue,"ban",Theme.Red);return;}exitSwitch.Checked=true;autoScan.Checked=true;autoPaper.Checked=true;Event(null,null,"Auto Paper iniciado","play",Theme.Green,Names.Label(ChosenMode()));UpdateAgent();await Scan();}
  async void StartResearch(){autoPaper.Checked=false;researchOnly.Checked=true;autoScan.Checked=true;Event(null,null,"Pesquisa iniciada sem compras","eye",Theme.Blue);UpdateAgent();await Scan();}
  void PauseEntries(){autoPaper.Checked=false;exitSwitch.Checked=true;Event(null,null,"Compras pausadas, saídas ligadas","pause",Theme.Amber);UpdateAgent();}
  void PauseAgent(){autoPaper.Checked=false;autoScan.Checked=false;Event(null,null,"Agente pausado, saídas "+(exitSwitch.Checked?"ligadas":"desligadas"),"pause",Theme.Amber);UpdateAgent();}
  // The strip under the header. Without the monitor, no exit of the simulation happens: not by stop, not by target.
  string UnwatchedText(int n){return n==0?null:n+(n==1?" posição aberta sem monitoramento. O stop e os alvos dela não funcionam":" posições abertas sem monitoramento. Os stops e os alvos delas não funcionam")+(storageFault?" enquanto a falha de armazenamento durar.":" enquanto o monitor de saídas estiver desligado.");}
  void RestoreExits(){if(storageFault){Go("Diagnósticos");return;}exitSwitch.Checked=true;Event(null,null,"Monitor de saídas religado","activity",Theme.Green);UpdateAgent();}
  void StartOrPause(){if(NetScope.Shown!=Chains.Bsc){Go("Agente");return;}if(autoPaper.Checked||autoScan.Checked)PauseAgent();else StartPaper();}
  void AgentMenu(){if(NetScope.Shown!=Chains.Bsc){Go("Agente");return;}var at=header.PointToClient(Cursor.Position);Ui.Menu(Ui.Head("Agente • somente simulação"),Ui.Item("Iniciar Auto Paper",StartPaper,autoPaper.Checked),Ui.Item("Só pesquisar",StartResearch,autoScan.Checked&&!autoPaper.Checked),Ui.Item("Pausar só as entradas",PauseEntries,false,autoPaper.Checked),Ui.Item("Pausar scanner e entradas",PauseAgent,false,autoPaper.Checked||autoScan.Checked),Ui.Line(),Ui.Item("Parada de emergência",Emergency,false,true,"F12"),Ui.Item("Abrir central do agente",()=>Go("Agente",0),false,true,"Ctrl+3")).Show(header,new Point(at.X-Theme.S(60),header.Height-Theme.S(4)));}
  void WalletMenu(Control near){
   var items=AgentWalletItems();
   items.Add(Ui.Line());items.Add(Ui.Item("Abrir portfólio",()=>Go("Portfólio"),false,true,"Ctrl+2"));var m=Ui.Menu(items.ToArray());var at=near.PointToClient(Cursor.Position);if(near==bar)m.Show(near,new Point(at.X-Theme.S(20),0),ToolStripDropDownDirection.AboveRight);else m.Show(near,new Point(at.X-Theme.S(120),near.Height-Theme.S(4)));
  }
  void PresetMenu(){var c=pulseColumns.FirstOrDefault(x=>!x.Settings.Hidden);if(c==null)return;Go("Pulse");Ui.Menu(new ToolStripItem[]{Ui.Head("Filtro da coluna "+c.Settings.View)}.Concat(Prefs.Presets.Select(p=>(ToolStripItem)Ui.Item(p.Name,()=>c.UsePreset(p),c.Settings.Preset==p.Name))).ToArray()).Show(bar,new Point(Theme.S(8),0),ToolStripDropDownDirection.AboveRight);}
  void OpenNotices(){unseen=0;var f=new NoticeList(notices);f.Place(header,new Rectangle(header.Width-Theme.S(360),0,Theme.S(240),header.Height));f.Show(this);UpdateLiveUi();}
  void OpenPalette(){var f=new Palette(this,Find);var p=PointToScreen(new Point((ClientSize.Width-f.Width)/2,Theme.S(76)));f.Location=p;f.Show(this);}
  List<PaletteItem> Find(string q){
   var list=new List<PaletteItem>();
   if(NetScope.Shown!=Chains.Bsc){
    foreach(var v in ScopeTokens().Where(t=>Searched(t,q)).OrderByDescending(t=>string.Equals(t.Symbol,q,StringComparison.OrdinalIgnoreCase)).ThenByDescending(t=>t.Favorite).Take(8)){
     var key=v.Market;
     list.Add(new PaletteItem{Token=v.T,Title=v.Symbol+"  "+v.Name,Detail=NetScope.Title(key.Chain)+" · "+Fmt.Short(key.Address)+" · "+Fmt.Short(key.Pair),Right=Fmt.Usd(v.T.MC),Run=()=>{if(NetScope.Has(key.Chain))OpenNetToken(key);}});
    }
   }else{
   if(PublicApi.IsAddress(q)&&!tokens.ContainsKey(q))list.Add(new PaletteItem{Title="Consultar "+Fmt.Short(q),Detail="Busca o contrato ou pool na BNB Chain pelo DEX Screener",Icon="search",Run=async delegate{await Lookup(q);}});
   var found=q.Length==0?tokens.Values.OrderByDescending(t=>Prefs.Favorites.Contains(t.Address.ToLowerInvariant())).ThenByDescending(t=>t.Opportunity).Take(6):tokens.Values.Where(t=>MatchesSearch(t,q)||(t.Pair??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(t=>string.Equals(t.Symbol,q,StringComparison.OrdinalIgnoreCase)).ThenByDescending(t=>(t.Symbol??"").StartsWith(q,StringComparison.OrdinalIgnoreCase)).ThenByDescending(t=>t.Opportunity).Take(8);
   foreach(var t in found){string address=t.Address;list.Add(new PaletteItem{Token=t,Title=(t.Symbol??"Sem ticker")+"  "+(t.Name??""),Detail=Fmt.Short(t.Address)+"  ·  "+(t.Dex??Fmt.None)+"  ·  "+Fmt.Age(t.Age),Right="MC "+Fmt.Usd(t.MC)+"   LIQ "+Fmt.Usd(t.Liquidity),Run=()=>OpenAddress(address)});}
   }
   string plain=Names.Plain(q);foreach(var p in HeaderBar.Pages.Where(p=>q.Length==0||(Names.Plain(p)+" "+Names.Plain(HeaderBar.Title(p))).IndexOf(plain,StringComparison.OrdinalIgnoreCase)>=0)){string name=p;list.Add(new PaletteItem{Title=HeaderBar.Title(p),Detail="Abrir tela",Icon="arrow-right",Run=()=>Go(name)});}return list;
  }
  void OpenAddress(string address){if(!NetScope.Has(Chains.Bsc))return;Token t;if(!tokens.TryGetValue(address,out t)){Notify("O token saiu do radar. Use a busca com o contrato para consultá-lo de novo.","info",Theme.Cyan);return;}if(NetScope.Shown==NetScope.Everything)netToken=AssetKey.Of(t);Choose(t);Go("Investigador");}

  void ShowUpdates(){
   string path=Path.Combine(Application.StartupPath,".atualizador","log.txt"),text=BuildLabel+"\n\nEsta versão está em execução. O atualizador consulta a publicação ao abrir o programa.\n\n";
   try{if(File.Exists(path)){var lines=File.ReadAllLines(path);text+=string.Join("\n",lines.Skip(Math.Max(0,lines.Length-8)).ToArray());}else text+="Registro do atualizador não encontrado. Abra pelo BNB-Intelligence.exe ou iniciar.cmd.";}catch(Exception e){text+="Não foi possível ler o registro: "+e.Message;}
   Say(text,"Atualizações");
  }
  // Order of a grid by its second column. Used by the tests of earlier builds.
  public static void SortOpportunityGrid(DataGridView view,bool ascending){
   if(view.Rows.Count>0)view.Sort(view.Columns[1],ascending?System.ComponentModel.ListSortDirection.Ascending:System.ComponentModel.ListSortDirection.Descending);
   view.Columns[1].HeaderCell.SortGlyphDirection=ascending?SortOrder.Ascending:SortOrder.Descending;
  }
 }
}
