using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One line of the timeline, ready to be shown or written to a CSV.
 public sealed class HistoryLine {
  public string When,Event,Build,Engine,Cohort,Subject,Value,Detail,Origin;public double? Money;public long Seq;public Color? Tint;
  static string N(double? v,string f="0.##"){return v.HasValue?v.Value.ToString(f,CultureInfo.InvariantCulture):"ND";}
  static string Short(string s,int n=220){return s.Length>n?s.Substring(0,n-1)+"…":s;}
  static readonly System.Web.Script.Serialization.JavaScriptSerializer Js=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue};
  public static HistoryLine Of(HistoryEvent e){
   var l=new HistoryLine{Seq=e.Seq,When=e.At,Build=e.Run.Build,Engine=e.Run.Engine,Cohort=e.Run.Cohort,Origin=e.Origin,Event=e.Type,Subject="",Value="",Detail=""};
   switch(e.Type){
    case History.Operation:var o=OperationFact.Of(e);l.Event=o.Buy?"Compra":o.Final?"Venda final":"Venda parcial";l.Subject=o.Symbol+" em "+Names.Label(o.Wallet);l.Money=o.Buy?(double?)null:o.PositionPnl??o.Pnl;l.Value=o.Buy?Fmt.Money(o.Amount):l.Money.HasValue?Fmt.Signed(l.Money):"ND";if(l.Money.HasValue)l.Tint=l.Money<0?Theme.Red:Theme.Green;l.Detail=Short((string.IsNullOrEmpty(o.Strategy)?"estratégia não registrada":Names.Label(o.Strategy))+", custos "+(o.Costs.HasValue?Fmt.Money(o.Costs):"não registrados"));break;
    case History.Version:l.Event="Mudança de versão";l.Tint=Theme.Gold;try{var m=Js.Deserialize<VersionMark>(Js.Serialize(e["marca"]));l.Subject=m.Before.Build==m.After.Build?"build "+m.After.Build:(m.Before.Build==""?"sem registro":m.Before.Build)+" → "+m.After.Build;l.Value=m.Impact;l.Detail=Short(m.Reason+". "+m.Justification+(m.Changes==""?"":" "+m.Changes)+(m.Equity.HasValue?" Patrimônio "+Fmt.Money(m.Equity)+", "+m.Open.Count+" posições abertas.":""),600);}catch(Exception){l.Detail="marcador ilegível";}break;
    case History.SessionStart:l.Event="Sessão aberta";l.Subject=e.Run.Session;var gap=e.Number("sem_registro_s");l.Detail=(gap.HasValue?Fmt.Span(TimeSpan.FromSeconds(gap.Value))+" sem o programa":"")+(e["anterior_fechou_bem"] is bool&&!(bool)e["anterior_fechou_bem"]?", a sessão anterior não foi fechada normalmente":"");break;
    case History.SessionEnd:bool well=e["fechou_bem"] is bool&&(bool)e["fechou_bem"];l.Event="Sessão encerrada";l.Subject=e.Run.Session;l.Value=e.Number("duracao_s").HasValue?Fmt.Span(TimeSpan.FromSeconds(e.Number("duracao_s").Value)):"ND";l.Detail=well?"Fechada normalmente":"Sem registro de fechamento normal";if(!well)l.Tint=Theme.Amber;break;
    case History.Settings:l.Event="Configuração";l.Value=e["muda_decisao"] is bool&&(bool)e["muda_decisao"]?"muda a decisão":"não muda a decisão";l.Detail=Short(e.Text("mudancas"),600);break;
    case History.Validation:string what=e.Text("evento");l.Event="Validação: "+what;l.Tint=what=="concluída"?Theme.Green:what=="retomada"?Theme.Cyan:Theme.Amber;l.Value=e.Number("horas").HasValue?N(e.Number("horas"),"0.0")+" h":"";l.Detail=Short(e.Text("motivo")+(e.Text("detalhe")==""?"":" ("+e.Text("detalhe")+")"));break;
    case History.Hour:double up=e.Number("ativo_s")??0,valid=e.Number("valido_s")??0;var errors=e["erros"] as System.Collections.IDictionary;int bad=errors==null?0:errors.Values.Cast<object>().Sum(v=>Convert.ToInt32(v));l.Event="Hora";l.Value=Math.Round(up/36)+"% aberto";l.Detail="Validação "+Math.Round(valid/36)+"%, "+N(e.Number("ciclos"))+" ciclos, "+N(e.Number("avaliacoes"))+" avaliações, "+bad+" erros";if(bad>0)l.Tint=Theme.Amber;break;
    case History.Export:l.Event="Exportação";l.Subject="nº "+e.Text("numero");l.Value=e.Text("tipo");l.Detail=e.Text("operacoes")+" operações novas, "+e.Text("problemas")+" problemas de integridade";break;
    case History.Audit:l.Event="Auditoria";l.Subject="exportação nº "+e.Text("exportacao");l.Tint=Theme.Green;l.Detail=Short(e.Text("nota"));break;
    case History.Import:l.Event="Importação";l.Subject=e.Text("origem");l.Value=e.Text("operacoes_novas")+" operações";l.Detail=e.Text("sessoes_novas")+" sessões novas, builds "+e.Text("builds")+", "+e.Text("inconsistencias")+" inconsistências";break;
   }return l;
  }
 }

 public partial class MainForm {
  Grid historyGrid;FigureStrip historyFigures;Label historyNote;ComboBox historyPeriod,historyKind,historyLimit;readonly Dictionary<string,ComboBox> historyPicks=new Dictionary<string,ComboBox>();ActionButton historyMore,historyImport;
  DateTime historyFrom=DateTime.MinValue,historyTo=DateTime.MaxValue;int historyShown=200,historyAsk;long historyDrawn=-1;bool historyFilling,importing;
  static readonly string[] HistoryPeriods={"Todo o histórico","Últimas 24 h","Últimos 7 dias","Últimos 30 dias","Desde a última atualização","Desde a última exportação","Desde a última auditoria","Período personalizado…"};
  static readonly string[] HistoryKinds={"Tudo, menos as horas","Operações","Versões e parâmetros","Validação","Sessões","Horas","Exportações e auditorias","Tudo"};
  static readonly string[][] HistoryTypes={new[]{History.Operation,History.Version,History.Settings,History.Validation,History.SessionStart,History.SessionEnd,History.Export,History.Audit,History.Import},new[]{History.Operation},new[]{History.Version,History.Settings},new[]{History.Validation},new[]{History.SessionStart,History.SessionEnd},new[]{History.Hour},new[]{History.Export,History.Audit,History.Import},null};
  static readonly int[] LogLimits={1,2,5,10,20};
  void ApplyQuota(){if(Prefs.LogsGb>1)DiagnosticsLog.Quota=Prefs.LogsGb*DiagnosticsLog.Limit;}
  Control BuildHistory(){
   historyFigures=new FigureStrip(150);historyGrid=G("Quando","Evento","Assunto","Valor","Build","Motor","Coorte","Detalhe","Origem").Widths(80,95,120,75,40,45,75,330,80).Right(3);historyGrid.Empty="Nenhum registro com estes filtros.";historyNote=L("");historyNote.MaximumSize=new Size(Theme.S(1150),0);
   historyPeriod=Choice(HistoryPeriods);historyPeriod.SelectedIndex=0;historyKind=Choice(HistoryKinds);historyKind.SelectedIndex=0;historyPeriod.SelectedIndexChanged+=delegate{if(historyPeriod.SelectedIndex==7&&!AskPeriod()){historyPeriod.SelectedIndex=0;return;}HistoryChanged();};historyKind.SelectedIndexChanged+=delegate{HistoryChanged();};
   var picks=new List<Control>{new Picker(historyPeriod,210,""),new Picker(historyKind,190,"")};foreach(var x in new[]{"build","motor","coorte","sessão","estratégia","carteira"}){var c=Choice(Every(x));c.SelectedIndex=0;c.SelectedIndexChanged+=delegate{HistoryChanged();};historyPicks[x]=c;picks.Add(new Picker(c,x=="build"||x=="motor"?130:x=="sessão"?200:170,""));}
   historyMore=B("Mostrar mais",()=>{historyShown+=400;historyDrawn=-1;RenderJournal();},Tone.Quiet,"chevron-down");historyMore.Enabled=false;historyImport=B("Importar histórico antigo",async delegate{await ImportHistory();},Tone.Quiet,"folder");
   historyLimit=Choice(LogLimits.Select(x=>(object)(x+" GB de registros")).ToArray());historyLimit.SelectedIndex=Math.Max(0,Array.IndexOf(LogLimits,Prefs.LogsGb));historyLimit.SelectedIndexChanged+=delegate{LimitPicked();};
   return Stack(Frame(historyGrid),historyFigures,Strip(picks.ToArray()),Strip(historyMore,B("Salvar esta lista (CSV)",async delegate{await SaveHistoryList();},Tone.Quiet,"download"),B("Registrar auditoria",AskAudit,Tone.Quiet,"check"),historyImport,new Picker(historyLimit,190,"Limite"),historyNote));
  }
  static string Every(string what){switch(what){case "build":return "Toda build";case "motor":return "Todo motor";case "coorte":return "Toda coorte";case "sessão":return "Toda sessão";case "estratégia":return "Toda estratégia";default:return "Toda carteira";}}
  void HistoryChanged(){if(historyFilling)return;historyShown=200;historyDrawn=-1;RenderJournal();}
  bool AskPeriod(){string v=Popover.Ask(this,"Período: início e fim (dd/mm/aaaa - dd/mm/aaaa)",DateTime.Now.AddDays(-7).ToString("dd/MM/yyyy")+" - "+DateTime.Now.ToString("dd/MM/yyyy"));if(v==null)return false;var p=v.Split('-').Select(x=>x.Trim()).ToArray();var got=p.Length!=2?null:Period.Parse(p[0],p[1]);if(!got.HasValue){Notify("Período inválido. Use duas datas, como 01/01/2026 - 31/01/2026.","triangle-alert",Theme.Amber,false);return false;}historyFrom=got.Value.From;historyTo=got.Value.To;return true;}
  internal HistoryFilter HistoryView(DateTime now){
   var f=new HistoryFilter{Types=HistoryTypes[Math.Max(0,historyKind.SelectedIndex)]};Func<string,string> pick=k=>historyPicks[k].SelectedIndex<=0?null:Convert.ToString(historyPicks[k].SelectedItem);f.Build=pick("build");f.Engine=pick("motor");f.Cohort=pick("coorte");f.Session=pick("sessão");f.Strategy=pick("estratégia");f.Wallet=pick("carteira");
   var mark=journal.Marks.LastOrDefault();switch(historyPeriod.SelectedIndex){case 1:f.From=now.AddHours(-24);break;case 2:f.From=now.AddDays(-7);break;case 3:f.From=now.AddDays(-30);break;case 4:if(mark!=null)f.From=History.Time(mark.At);break;case 5:if(news!=null&&news.Points.Count>0)f.From=History.Time(news.Points.Last().At);break;case 6:if(news!=null&&news.Audits.Count>0)f.From=History.Time(news.Audits.Last().Point.At);break;case 7:f.From=historyFrom;f.To=historyTo;break;}return f;
  }
  void RenderJournal(){
   if(historyGrid==null||journal==null||!Showing("Diagnósticos")||diagnosticPages.Index!=6)return;HistoryFigures();FillHistoryPicks();long seq=journal.Store.LastSeq;if(seq==historyDrawn)return;historyDrawn=seq;ShowHistory();
  }
  internal async void ShowHistory(){
   int ask=++historyAsk,want=historyShown;var filter=HistoryView(DateTime.UtcNow);string issue=null;int all=0;HistoryLine[] lines=null;
   // The whole journal is read on another thread and only the last lines that pass the filter are kept.
   // The newest by date, not by order of writing: an imported past arrives later and must not push the present out of the first page.
   try{await Task.Run(()=>{var keep=new SortedDictionary<string,HistoryEvent>(StringComparer.Ordinal);foreach(var e in journal.Read(filter)){if(ask!=historyAsk)return;all++;keep[e.At+"|"+e.Seq.ToString("D12",CultureInfo.InvariantCulture)]=e;if(keep.Count>want)keep.Remove(keep.Keys.First());}lines=keep.Values.Reverse().Select(HistoryLine.Of).ToArray();});}catch(Exception e){issue="O histórico não pôde ser lido agora ("+e.GetType().Name+").";historyDrawn=-1;}
   if(closing||IsDisposed||ask!=historyAsk)return;if(lines!=null){historyGrid.Sync(lines.Select(l=>{var r=new GridRow(l.Seq,History.Time(l.When).ToLocalTime().ToString("dd/MM HH:mm"),l.Event,l.Subject,l.Value,l.Build==""?"ND":l.Build,l.Engine==""?"ND":l.Engine,l.Cohort==""?"ND":l.Cohort,l.Detail,l.Origin).Key(0,History.Time(l.When).Ticks).Tip(7,l.Detail).Tip(6,l.Cohort);if(l.Tint.HasValue)r.Tint(1,l.Tint.Value);if(l.Money.HasValue)r.Tint(3,Sign(l.Money.Value));return r;}).ToArray());historyMore.Enabled=all>lines.Length;}
   var problems=journal.Store.Problems;historyNote.Text=(issue??(lines==null?"":lines.Length+" de "+all+" registros."))+(journal.Store.Issue==null?"":" "+journal.Store.Issue)+(problems.Length==0?"":" Integridade: "+string.Join("; ",problems.Take(3))+(problems.Length>3?" e mais "+(problems.Length-3):"")+".");
  }
  void FillHistoryPicks(){
   historyFilling=true;try{foreach(var x in historyPicks){var list=journal.Known(x.Key);var c=x.Value;if(c.Items.Count-1==list.Length&&c.Items.Cast<object>().Skip(1).Select(Convert.ToString).SequenceEqual(list))continue;string now=c.SelectedIndex<=0?null:Convert.ToString(c.SelectedItem);c.Items.Clear();c.Items.Add(Every(x.Key));foreach(var v in list)c.Items.Add(v);int at=now==null?0:c.Items.IndexOf(now);c.SelectedIndex=Math.Max(0,at);}}finally{historyFilling=false;}
  }
  static string When(string at){var t=History.Time(at);return t==DateTime.MinValue?"nunca":t.ToLocalTime().ToString("dd/MM HH:mm");}
  void HistoryFigures(){string cover=DetailGaps();
   try{LoadNews();}catch(Exception e){NewsFault(e);}var cohorts=journal.Cohorts;var mine=cohorts.FirstOrDefault(c=>c.Id==journal.Now.Cohort);var marks=journal.Marks;var export=news==null?null:news.Points.LastOrDefault();var audit=news==null?null:news.Audits.LastOrDefault();var run=stability.Current;double? behind=WorldClock.Behind();Func<double,string> span=s=>Fmt.Span(TimeSpan.FromSeconds(s));
   double total=Math.Max(0,stability.Data.EarlierSeconds)+cohorts.Sum(c=>c.UpSeconds);var errors=journal.Errors;string since=audit==null?"":audit.At;int fresh=errors.Count(e=>since==""||string.CompareOrdinal(e.First,since)>0),again=errors.Count(e=>since!=""&&string.CompareOrdinal(e.First,since)<=0&&string.CompareOrdinal(e.Last,since)>0);var problems=journal.Store.Problems;long after=audit==null?0:audit.Point.HistorySeq;double done=stability.Complete?StabilityLog.Target:run!=null?run.Length.TotalHours:stability.Data.Held!=null?stability.Data.Held.Length.TotalHours:0;
   historyFigures.Set(
    new Figure("Tempo aberto, total",span(total),null,journal.Sessions+" sessões","Soma do tempo com o programa aberto, de todas as builds. O que veio antes deste histórico conta só o que o registro por hora ainda guardava."),
    new Figure("Tempo aberto, sessão",Fmt.Span(stability.Streak),null,"desde "+sessionStarted.ToLocalTime().ToString("dd/MM HH:mm")),
    new Figure("Observação acumulada",mine==null?"aguardando":Math.Min(100,Math.Floor(mine.ValidSeconds/36/StabilityLog.Target))+"%",mine!=null&&mine.Observed?Theme.Green:(Color?)null,mine==null?null:(mine.ValidSeconds/3600).ToString("0.0",CultureInfo.InvariantCulture)+" de 72 h somadas",stability.Observation),
    new Figure("Estabilidade seguida",Math.Min(100,Math.Floor(done/StabilityLog.Target*100))+"%",stability.Complete?Theme.Green:run!=null?Theme.Amber:Theme.Red,stability.Complete?"72 h concluídas":done.ToString("0.0",CultureInfo.InvariantCulture)+" de 72 h seguidas",stability.Verdict),
    new Figure("Sem observação",mine==null?"0m":span(mine.NoDataSeconds),null,mine==null?null:mine.Interruptions+" interrupções, "+mine.Resumes+" retomadas","Tempo de calendário desta coorte em que o programa ficou fechado ou sem registro. Nunca conta como validado."),
    new Figure("Build",BuildNumber,null,journal.Builds+(journal.Builds==1?" build":" builds")+" no histórico"),
    new Figure("Motor",ObservationResearch.CurrentEngine,null,"coorte "+journal.Now.Cohort,mine==null?null:"Por que esta coorte começou: "+mine.Why),
    new Figure("Última mudança",marks.Length==0?"nenhuma":When(marks.Last().At),null,marks.Length==0?null:marks.Last().Impact,marks.Length==0?null:marks.Last().Reason+". "+marks.Last().Justification),
    new Figure("Última exportação",export==null?"nenhuma":When(export.At),null,export==null?null:"nº "+export.Seq+", "+export.Kind),
    new Figure("Última auditoria",audit==null?"nenhuma":When(audit.At),null,audit==null?"registre após analisar":"exportação nº "+audit.Point.Seq,audit==null||audit.Note==""?null:audit.Note),
    new Figure("Novidades sem auditoria",journal.OperationsAfter(after)+" operações",null,journal.EventsAfter(after)+" eventos",audit==null?"Sem auditoria registrada, conta tudo.":"Depois da exportação que foi auditada."),
    new Figure("Tipos de erro",fresh+" novos",fresh>0?Theme.Amber:(Color?)null,again+" recorrentes",audit==null?"Sem auditoria registrada, todos aparecem como novos. Contados por hora fechada.":"Novo: apareceu pela primeira vez depois da última auditoria. Recorrente: já existia e voltou."),
    new Figure("Integridade",!journal.Store.Loaded?"conferindo":problems.Length==0&&journal.Store.Issue==null?"íntegro":"atenção",!journal.Store.Loaded?(Color?)null:problems.Length==0&&journal.Store.Issue==null?Theme.Green:Theme.Amber,journal.Store.Rows+" registros",problems.Length==0?"Cada linha confere com a anterior. Conferido ao abrir o programa.":string.Join("\n",problems.Take(8))),
    new Figure("Detalhe dos registros",DiagnosticsLog.Stopped?"parado":cover==null?"sem medida":cover==""?"sem omissões":"incompleto",DiagnosticsLog.Stopped?Theme.Red:cover==null?(Color?)null:cover==""?Theme.Green:Theme.Amber,null,cover==null?"Nenhuma hora fechada foi medida ainda.":cover==""?"Nenhum registro omitido nas "+journal.Measured+" horas medidas. Horas anteriores a este histórico podem não ter essa informação.":cover+". O período sem registros não pode ser analisado linha a linha."),
    new Figure("Espaço usado",(journal.Store.Bytes/1048576.0).ToString("0.0",CultureInfo.InvariantCulture)+" MB",SpaceNow(DateTime.UtcNow)==0?(Color?)null:SpaceNow(DateTime.UtcNow)==3?Theme.Red:Theme.Amber,DiagnosticsLog.UsedMb.ToString("0",CultureInfo.InvariantCulture)+" de "+DiagnosticsLog.Quota/1048576+" MB nos registros",SpaceText(DateTime.UtcNow,SpaceNow(DateTime.UtcNow))+" O histórico permanente fica fora do limite dos registros detalhados. Nada é apagado: no limite, os registros detalhados param e a lacuna fica anotada."),
    new Figure("Relógio",!behind.HasValue?"sem medida":Math.Abs(behind.Value)<=WorldClock.Tolerance?"certo":Math.Round(Math.Abs(behind.Value))+" s "+(behind>0?"atrasado":"adiantado"),behind.HasValue&&Math.Abs(behind.Value)>=WorldClock.Warn?Theme.Amber:(Color?)null,"contra os servidores",WorldClock.Notice()));
  }
  async Task SaveHistoryList(){
   if(journal==null)return;string path;using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-historico-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".csv"}){if(d.ShowDialog()!=DialogResult.OK)return;path=d.FileName;}
   try{int n=await SaveHistoryTo(path);if(!closing)Notify(n+" registros salvos.","check",Theme.Green,false);}catch(Exception e){if(!closing)Say("Não foi possível salvar a lista: "+e.GetType().Name+".","Histórico");}
  }
  internal Task<int> SaveHistoryTo(string path){
   var f=HistoryView(DateTime.UtcNow);return Task.Run(()=>{int n=0;string tmp=path+".tmp";using(var w=new StreamWriter(tmp,false,new UTF8Encoding(true))){w.WriteLine("data_utc,evento,assunto,valor,build,motor,coorte,detalhe,origem");foreach(var e in journal.Read(f)){var l=HistoryLine.Of(e);w.WriteLine(string.Join(",",new object[]{l.When,l.Event,l.Subject,l.Value,l.Build,l.Engine,l.Cohort,l.Detail,l.Origin}.Select(DiagnosticsLog.Cell)));n++;}}if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);return n;});
  }
  // ---- Space of the detailed logs. The pace is what the folder really grew, compression included, so it only exists after some hours of the session.
  DateTime spaceFrom;double spaceBase;int spaceTold;
  internal static double? SpaceDays(double usedMb,double limitMb,double baseMb,double hours){return hours<3||usedMb-baseMb<1?(double?)null:Math.Max(0,limitMb-usedMb)/((usedMb-baseMb)/hours)/24;}
  double? SpaceDays(DateTime now){return spaceFrom==DateTime.MinValue?null:SpaceDays(DiagnosticsLog.UsedMb,DiagnosticsLog.Quota/1048576.0,spaceBase,(now-spaceFrom).TotalHours);}
  // 0 = nothing to say, 1 = it will end soon, 2 = it is about to end, 3 = it ended or the disk has no room.
  internal static int SpaceLevel(double usedMb,double limitMb,double? days,double? freeMb,bool stopped){
   if(stopped||freeMb<200)return 3;if(days<1||usedMb>=limitMb*.95||freeMb<1024)return 2;return days<7||usedMb>=limitMb*.7||freeMb<limitMb-usedMb?1:0;
  }
  static double? FreeMb(string folder){try{return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace/1048576.0;}catch(Exception){return null;}}
  internal string SpaceText(DateTime now,int level){double? days=SpaceDays(now),free=FreeMb(folder);
   return "Registros detalhados: "+DiagnosticsLog.UsedMb.ToString("0",CultureInfo.InvariantCulture)+" de "+DiagnosticsLog.Quota/1048576+" MB"+(days.HasValue?", cheios em cerca de "+(days<1?"menos de um dia":Math.Floor(days.Value)+(days<2?" dia":" dias")):"")+(free.HasValue?", disco com "+(free.Value/1024).ToString("0.0",CultureInfo.InvariantCulture)+" GB livres":"")+(level==3?". A gravação do detalhe parou ou vai parar; o histórico permanente continua se houver disco":"")+". Aumente o limite em Diagnósticos > Histórico ou libere espaço. Nada é apagado.";}
  int SpaceNow(DateTime now){return DiagnosticsLog.Root==null?0:SpaceLevel(DiagnosticsLog.UsedMb,DiagnosticsLog.Quota/1048576.0,SpaceDays(now),FreeMb(folder),DiagnosticsLog.Stopped);}
  // Null = nothing was measured yet, empty = no omission. The lines lost since the program opened count before the hour closes.
  internal string DetailGaps(){string old=journal.OmittedText;long now=DiagnosticsLog.Dropped;return old==null&&now==0?journal.Measured==0?null:"":old==null?now+" registros detalhados não gravados nesta sessão":old+(now>0?"; nesta sessão, "+now:"");}
  // Once for each level that got worse, and again only after it had improved.
  internal void WatchSpace(DateTime now){
   if(spaceFrom==DateTime.MinValue&&now-sessionStarted>TimeSpan.FromHours(1)){spaceFrom=now;spaceBase=DiagnosticsLog.UsedMb;}int level=SpaceNow(now);if(level>spaceTold)Notify(SpaceText(now,level),"triangle-alert",level==3?Theme.Red:Theme.Amber);spaceTold=level;
  }
  // More room for the detailed logs. Less than what is already used is refused, because nothing is deleted here.
  void LimitPicked(){
   if(historyFilling)return;int gb=LogLimits[Math.Max(0,historyLimit.SelectedIndex)];if(gb==Prefs.LogsGb)return;string no=gb*1024.0<=DiagnosticsLog.UsedMb?"Os registros já ocupam mais do que isso, e nada é apagado aqui.":null;try{var drive=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder)));if(no==null&&gb>Prefs.LogsGb&&drive.AvailableFreeSpace<(gb*1024.0-DiagnosticsLog.UsedMb)*1048576)no="O disco não tem esse espaço livre.";}catch(ArgumentException){}
   if(no!=null){historyFilling=true;historyLimit.SelectedIndex=Math.Max(0,Array.IndexOf(LogLimits,Prefs.LogsGb));historyFilling=false;Notify(no,"triangle-alert",Theme.Amber,false);return;}Prefs.LogsGb=gb;DiagnosticsLog.Quota=gb*DiagnosticsLog.Limit;SavePrefs();HistoryFigures();
  }
  // ---- Import, always with a preview first
  string WalletFile(string file){return books.Keys.FirstOrDefault(k=>Path.GetFileName(BookPath(k))==file);}
  async Task ImportHistory(){
   if(importing||journal==null)return;string source=null;var left=HistoryImport.Pending(journal.Folder);if(left.Length>0)Say("Uma importação ficou pela metade: "+string.Join(", ",left)+". Escolha a mesma origem outra vez para terminar. Nada se perde nem se repete.","Importar histórico antigo");
   bool zip=Ask("Escolha um diagnóstico completo (.zip) ou a cópia de uma pasta de dados de uma versão anterior. A origem só é lida, e uma prévia aparece antes de qualquer mudança. Carteiras, validação e registros em uso não são alterados.","Importar histórico antigo","Escolher ZIP","Escolher pasta");
   if(zip){using(var d=new OpenFileDialog{Filter="Diagnóstico|*.zip"})if(d.ShowDialog()==DialogResult.OK)source=d.FileName;}else using(var d=new FolderBrowserDialog{Description="Cópia da pasta de dados",ShowNewFolderButton=false})if(d.ShowDialog()==DialogResult.OK)source=d.SelectedPath;
   if(source==null)return;string mine=Path.GetFullPath(folder).TrimEnd('/','\\');if(Path.GetFullPath(source).TrimEnd('/','\\').StartsWith(mine,StringComparison.OrdinalIgnoreCase)&&!zip){Say("Esta é a pasta em uso. O histórico dela já entra sozinho.","Importar histórico antigo");return;}
   importing=true;historyImport.Enabled=false;try{Notify("Lendo a origem. Isso pode levar alguns minutos.","folder",Theme.Cyan,false);
    using(var x=await PrepareImport(source)){if(closing)return;string text=x.Text();if(text.Length>1500)text=text.Substring(0,1500)+"…\r\nA lista completa vai para o relatório da importação.";if(!Confirm(text,"Prévia da importação","Importar"))return;await ApplyImport(x);if(!closing)Say("Importação concluída: "+x.NewOperations+" operações e "+x.NewSessions+" sessões novas. Uma cópia do histórico de antes ficou guardada.","Importar histórico antigo");}
   }catch(Exception e){if(!closing)Say("A importação não foi concluída: "+(e is IOException||e is InvalidDataException?e.Message:e.GetType().Name)+" As carteiras e os registros em uso não mudaram.","Importar histórico antigo");Log("Importação: "+e.GetType().Name);}finally{importing=false;if(!closing){historyImport.Enabled=true;historyDrawn=-1;RenderJournal();}}
  }
  internal Task<HistoryImport> PrepareImport(string source){string logs=DiagnosticsLog.Root;return Task.Run(()=>HistoryImport.Read(source,journal,logs,WalletFile));}
  internal Task ApplyImport(HistoryImport x){var now=journal.Now;return Task.Run(()=>x.Apply(now));}
 }
}
