using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Diagnostics, Readiness. It reads what the others measured, registers windows and shows the answer. No rule of the agent looks at anything written here.
 public partial class MainForm {
  internal ReadyBook ready;DateTime readyBeat,readyMinute;bool readyConferred;int readyWaits;string readyStamp,readyPick,readyLearnedOf="";List<KeyValuePair<string,ModelNeed[]>> readyLearned;Func<DateTime> readyClock=()=>DateTime.UtcNow;
  Grid readyChecks,readyWindows,readyResults;FigureStrip readyFigures;Label readyNote;Button readyButton;bool readyFilling;
  const string ReadyEvents="position_events";
  partial void ReadyStart(){
   ready=new ReadyBook(StudyFolder("prontidao")){Who=()=>journal==null?new RunContext():journal.Now};ready.Clock=()=>readyClock();ReadyFeed.Listen(ReadyBook.Listener,ready.Hear);LogTaps.Listen(ReadyBook.Listener,ReadyEvents,ReadySold);
  }
  // What the person sold by hand, and who created what the agent bought. The line has the wallet, the event, the contract and, in the twelfth place, the reason.
  void ReadySold(object[] v){Token t;if(ready!=null&&v.Length>11&&Convert.ToString(v[1])==Ledger.Purchase&&tokens.TryGetValue(Convert.ToString(v[2])??"",out t))ready.Creator(t.Address,t.Creator,readyClock(),ready.Who());if(ready!=null&&v.Length>11&&Convert.ToString(v[1])=="Venda virtual"&&Convert.ToString(v[11])=="Manual")ready.Touch(Convert.ToString(v[0]),Convert.ToString(v[2]),readyClock(),ready.Who());}
  partial void ReadyTick(DateTime real){
   if(ready==null)return;var now=readyClock();double passed=readyBeat==DateTime.MinValue?0:(now-readyBeat).TotalSeconds;readyBeat=now;
   // Time of the agent on. A jump of the clock or a stop of the computer is not time.
   if(passed>0&&passed<=10)foreach(var name in ActiveBookNames())if(ProfileActive(name)){bool stuck=ReadyStuck(name);ready.Add(ReadyRules.Agent+name,stuck?0:passed,passed,stuck?"limite de queda":null);}
   ready.Step(now);if(now>=readyMinute&&now<readyMinute.AddMinutes(1))return;readyMinute=now;ReadyConfer();ReadyClosings(now);RenderReady();
  }
  // The limit of fall of the agent stops the purchases, and with nothing left to sell the wallet stays under it for good. That time observes nothing. The rule is only read here.
  bool ReadyStuck(string wallet){Book b;return books.TryGetValue(wallet,out b)&&b.Positions.Count==0&&b.HighWater>0&&(1-b.Cash/b.HighWater)*100>=(double)ddLimit.Value;}
  partial void ReadyClose(){ReadyFeed.Silence(ReadyBook.Listener);LogTaps.Silence(ReadyBook.Listener);if(ready!=null)ready.Close();ready=null;}
  // The copies in the permanent history. A window that lost its own file is still counted as an attempt, and shown as damaged.
  void ReadyConfer(){
   if(readyConferred||journal==null||!journal.Store.Loaded||!ready.Store.Loaded)return;readyConferred=true;var store=journal.Store;var mine=ready;
   Task.Run(()=>{try{mine.Confer(store.Read(new HistoryFilter{Types=new[]{ReadyBook.Opened}},null,0).ToArray());}catch(IOException){readyConferred=false;}});
  }
  // The table that the report of the learning data already read. It arrives from the background.
  void ReadyLearn(ModelData d){if(d.Network!=null&&d.Network!=Chains.Bsc)return;var list=ModelTarget.All.Select((t,i)=>new KeyValuePair<string,ModelNeed[]>(t.Title,ModelTrainer.Needs(d,i).ToArray())).ToList();readyLearnedOf=d.Cohort??"";readyLearned=list;}

  // Everything the judge needs. window = null shows the cohort in use, which approves nothing.
  internal ReadyInput ReadyInputOf(ReadyWindow w,DateTime now,IEnumerable<EvoItem> items){
   string cohort=w==null?ActiveCohort():w.Run.Cohort;var run=stability.Current;
   return new ReadyInput{Now=now,Window=w,Cohort=cohort,Time=stability.Data.Cohorts.FirstOrDefault(c=>c.Id==cohort),RunSeconds=run!=null&&run.Cohort==cohort?run.Length.TotalSeconds:0,Hours=EvoHistory==null?new ObservedHour[0]:EvoHistory.Observed.ToArray(),Facts=w==null?ready.Session(Chains.Bsc,cohort):ready.Of(w),Counts=w!=null,
    Items=items.ToArray(),Touches=ready.Touches,Hard=ReadyHard,Creator=ready.CreatorOf,Capital=w==null?0:InitialCash(w.Wallet),Fault=storageFault?"Uma gravação das carteiras falhou e ainda não foi resolvida. As operações simuladas estão paradas.":null,Damage=ready.Damage,Learning=readyLearned,LearningCohort=readyLearnedOf};
  }
  double? ReadyHard(string position){var o=ExecOf(position);return o==null||!o.Result.Known||!o.Result.Reconciled||!o.Hard.Known?(double?)null:o.Hard.Net;}
  // The learning data is read minutes after the program opens. An answer that is written once waits for it, for two hours at most.
  bool ReadyWaitsLearning(){if(readyLearned!=null||learning==null||readyWaits>=120)return false;readyWaits++;if(learning.Store.Loaded&&!learnReading&&!learnExporting&&LearnOld(TimeSpan.FromMinutes(30)))LearnRead();return true;}
  // The window is judged once, by itself, as soon as it may be. Nobody chooses the moment, and the answer written does not change.
  void ReadyClosings(DateTime now){
   foreach(var w in ready.Windows.Where(w=>!w.Lost&&w.Over(now)&&ready.ResultOf(w.Id)==null)){
    if(!books.ContainsKey(w.Wallet))continue;if(journal==null||!ready.Store.Loaded)return;EvolutionStep(DateTime.UtcNow);if(!evoReady)return; // without the permanent history, sales already made could look like missing ones
    var items=EvoItems(w.Wallet);if(!ReadyJudge.Due(w,items,now)||ReadyWaitsLearning())continue;
    var e=ready.Close(w,ReadyText.Data(w,ReadyJudge.Of(ReadyInputOf(w,now,items))),journal.Now);journal.Store.Add(e);readyStamp=null;Log("Prontidão: a janela "+w.Id+" terminou. "+e.Text("texto"));Notify("Uma janela de avaliação terminou. O resultado está em Diagnósticos, Prontidão.","shield-check",Theme.Cyan);
   }
  }

  // ---- Registration
  internal string ReadyRefusal(string wallet,string strategy,double days){
   if(ready==null||journal==null)return "o histórico permanente não está aberto";if(!ActiveBookNames().Contains(wallet))return "o agente não usa a carteira exibida agora";return ready.Refusal(Chains.Bsc,wallet,strategy,days,journal.Now);
  }
  internal ReadyWindow ReadyRegister(string wallet,string strategy,double days){
   string no=ReadyRefusal(wallet,strategy,days);if(no==null&&!readyConferred)no="o histórico permanente ainda está sendo lido";if(no!=null){Notify("A janela não foi registrada: "+no+".","triangle-alert",Theme.Amber);return null;}
   var e=ready.Register(Chains.Bsc,wallet,strategy,days,journal.Now);if(e==null){Notify("O disco não confirmou o registro da janela. Confira a lista antes de tentar de novo.","triangle-alert",Theme.Amber);return null;}
   journal.Store.Add(new HistoryEvent{Id=e.Id,Type=e.Type,At=e.At,Run=e.Run.Copy(),Data=new Dictionary<string,object>(e.Data)});readyPick=e.Text("janela");readyStamp=null;Log("Prontidão: janela "+readyPick+" registrada até "+e.Text("fim_utc")+".");RenderReady();return ready.Windows.FirstOrDefault(w=>w.Id==readyPick);
  }
  void ReadyAsk(string strategy,double days){
   string wallet=BookName(),missing=Studies.On(StudiesP1.Fills)?"":"\n\nExecução simulada está desligada em Configurações. Sem ela, o critério de custos piores termina como insuficiente.";
   if(Confirm("Registrar uma janela de "+days+" dias para "+Names.Label(wallet)+", "+(strategy==""?"todas as estratégias automáticas":Names.Label(strategy))+"?\n\nEla começa agora e termina em "+readyClock().AddDays(days).ToLocalTime().ToString("dd/MM/yyyy HH:mm")+". Não dá para encerrar antes, estender ou apagar. A amostra mínima pede "+Math.Ceiling(ReadyRules.Contracts/days)+" contratos novos por dia, em média. Mudar parâmetros ou desligar o agente por muito tempo faz a janela terminar sem aprovação. Cada nova janela exige uma margem maior.\n\nNada no agente muda e nada aqui usa dinheiro real."+missing,"Janela de avaliação","Registrar"))ReadyRegister(wallet,strategy,days);
  }
  void ReadyMenu(ToolStripItemCollection to){
   string no=ReadyRefusal(BookName(),"",ReadyRules.Lengths[0]);foreach(var s in new[]{""}.Concat(StrategyNames)){string strategy=s;string why=ReadyRefusal(BookName(),strategy,ReadyRules.Lengths[0]);var item=new ToolStripMenuItem(strategy==""?"Todas as estratégias automáticas":Names.Label(strategy)){Enabled=why==null,ToolTipText=why??""};foreach(double d in ReadyRules.Lengths){double days=d;item.DropDownItems.Add(days+" dias",null,delegate{ReadyAsk(strategy,days);});}to.Add(item);}
   if(no!=null)to.Add(new ToolStripMenuItem("Agora não: "+no){Enabled=false});
  }

  // ---- Screen
  Control BuildReady(){
   readyFigures=new FigureStrip(168);readyChecks=G("Área","Critério","Situação","Medido","Exigido","Evidência").Widths(130,190,115,190,220,420);readyChecks.Fixed=true;readyChecks.Empty="Os critérios aparecem quando o programa termina de abrir.";
   readyWindows=G("Janela","Termina em","Carteira","Estratégia","Versão","Coorte","Resultado").Widths(42,90,92,84,50,66,140);readyWindows.Empty="Nenhuma janela registrada. Sem ela, nada pode ser aprovado.";readyWindows.SelectionChanged+=delegate{if(readyFilling||readyWindows.SelectedRows.Count==0||!readyWindows.Focused)return;readyPick=Convert.ToString(readyWindows.SelectedRows[0].Tag);readyStamp=null;RenderReady();};
   readyResults=G("Rede","Versão","Estratégia","Coorte","Oper.","Contratos","Dias","Resultado","Retorno","Intervalo 95%","Leitura").Widths(86,54,90,76,46,62,40,74,68,124,86).Right(4,5,6,7,8,9);readyResults.Empty="Nenhuma operação nesta carteira.";
   readyNote=L("");readyNote.MaximumSize=new Size(Theme.S(1050),0);readyButton=B("Registrar janela",delegate{var m=new ContextMenuStrip{ShowItemToolTips=true};ReadyMenu(m.Items);m.Closed+=delegate{BeginInvoke((Action)m.Dispose);};m.Show(readyButton,0,readyButton.Height);},Tone.Quiet,"target");tips.SetToolTip(readyButton,"Fixa agora o período, a carteira e a estratégia que serão avaliados. Não muda nada no agente.");
   return Stack(new Deck(true,8).Add(Frame(readyChecks),1.7,190).Add(new Deck(false,8).Add(Frame(readyWindows),1,400).Add(Frame(readyResults),1.55,560),1,120),readyFigures,Strip(readyButton,readyNote));
  }
  static Color ReadyTint(ReadyState s){return s==ReadyState.Meets?Theme.Green:s==ReadyState.Fails?Theme.Red:s==ReadyState.Later?Theme.Text2:Theme.Amber;}
  static Color ReadyTint(string title){return title=="Bloqueado"?Theme.Red:title=="Critérios atendidos"?Theme.Green:Theme.Amber;}
  // The window that the person chose, or the last one of the wallet that is on the screen.
  ReadyWindow ReadyShown(ReadyWindow[] all){string w=BookName();return all.FirstOrDefault(x=>x.Id==readyPick)??all.LastOrDefault(x=>x.Wallet==w&&!x.Lost);}
  internal ReadyVerdict ReadyOf(ReadyWindow w,DateTime now,IEnumerable<EvoItem> items){var sealedOne=w==null?null:ready.ResultOf(w.Id);return sealedOne!=null?ReadyText.Sealed(sealedOne):ReadyJudge.Of(ReadyInputOf(w,now,items));}
  void RenderReady(){
   if(readyChecks==null||ready==null||!Showing("Diagnósticos")||diagnosticPages.Index!=7)return;EvolutionStep(DateTime.UtcNow);var now=readyClock();string name=BookName(),stamp=name+"|"+book.History.Count+"|"+now.Ticks/TimeSpan.TicksPerMinute+"|"+ready.Windows.Length+"|"+readyPick+"|"+storageFault;if(stamp==readyStamp)return;readyStamp=stamp;
   var all=ready.Windows;var w=ReadyShown(all);var items=EvoItems(w==null?name:w.Wallet);var v=ReadyOf(w,now,items);var time=v.Checks.Where(c=>c.Area=="Estabilidade").ToArray();
   Func<int,string,Figure> clock=(i,label)=>i<time.Length?new Figure(label,time[i].Have,ReadyTint(time[i].State),time[i].State==ReadyState.Meets?"72 h alcançadas":"exige 72 h",time[i].Evidence):new Figure(label,Fmt.None);
   readyFigures.Set(new Figure("Conclusão",v.Title,ReadyTint(v.Title),"não libera dinheiro real",v.Text+" "+ReadyVerdict.Constant),clock(0,"Estabilidade seguida"),clock(1,"Estabilidade acumulada"),new Figure("Janela",w==null?"Nenhuma":ready.ResultOf(w.Id)!=null?"Encerrada":w.Over(now)?"Fechando":"Em andamento",null,w==null?"registre antes de avaliar":"até "+w.End.ToLocalTime().ToString("dd/MM/yyyy"),"Uma avaliação só vale para operações abertas depois do registro."),
    new Figure("Motivos de bloqueio",v.Blocks.Length.ToString(),v.Blocks.Length>0?Theme.Red:(Color?)null,v.Blocks.Length==0?"nenhum critério reprovado":v.Blocks[0].Name,string.Join("\n",v.Blocks.Select(c=>c.Name+": "+c.Have))),new Figure("Evidências pendentes",v.Pending.Length.ToString(),v.Pending.Length>0?Theme.Amber:(Color?)null,"de "+v.Checks.Count+" critérios",string.Join("\n",v.Pending.Select(c=>c.Name))));
   readyChecks.Sync(v.Checks.Select((c,i)=>new GridRow(i,c.Area,c.Name,ReadyCheck.Label(c.State),c.Have,c.Need,c.Evidence).Tint(0,Theme.Text2).Tint(2,ReadyTint(c.State)).Tint(4,Theme.Text3).Tint(5,Theme.Text2).Tip(1,c.Evidence).Tip(3,c.Have).Tip(4,c.Need).Tip(5,c.Evidence)).ToArray());
   readyFilling=true;readyWindows.Sync(all.Reverse().Select(x=>{var r=ready.ResultOf(x.Id);string t=r!=null?r.Text("titulo"):x.Lost?"Registro danificado":x.Over(now)?"Aguardando desfechos":"Em andamento";return new GridRow(x.Id,"nº "+x.Attempt,x.End.ToLocalTime().ToString("dd/MM/yy"),Names.Label(x.Wallet),x.Strategy==""?"Todas":Names.Label(x.Strategy),x.Run.Build,x.Run.Cohort,t).Tip(1,x.Start.ToLocalTime().ToString("dd/MM/yyyy HH:mm")+" a "+x.End.ToLocalTime().ToString("dd/MM/yyyy HH:mm")).Tip(5,x.Run.Cohort).Tint(6,r!=null?ReadyTint(t):x.Lost?Theme.Red:Theme.Text2).Tip(6,r!=null?r.Text("texto"):x.Lost?"O arquivo das janelas perdeu este registro. Ele continua contando como tentativa.":"A resposta sai sozinha no fim.");}).ToArray());readyWindows.Mark(w==null?null:w.Id);readyFilling=false;
   readyResults.Sync(ReadyResult.Of(items).Select((r,i)=>new GridRow(i,r.Network,r.Build,Names.Label(r.Strategy),r.Cohort,r.Positions,r.Contracts,r.Days,r.Positions==0?Fmt.None:Fmt.Signed(r.Net),Fmt.Change(r.Return.Value),r.Return.Low.HasValue?Fmt.Change(r.Return.Low)+" a "+Fmt.Change(r.Return.High):Fmt.None,r.Reading).Tint(7,r.Positions==0?Theme.Text3:Sign(r.Net)).Tint(10,Theme.Amber).Tip(3,r.Cohort).Tip(10,r.Why)).ToArray());
   readyNote.Text=ReadyVerdict.Constant+"\nCarteira: "+Names.Label(w==null?name:w.Wallet)+". Critérios "+ReadyRules.Seal+".";
  }

  // ---- Reports and export
  string ReadyWords(){
   var now=readyClock();var b=new StringBuilder();b.Append(ReadyVerdict.Constant+"\nCritérios "+ReadyRules.Seal+". Estabilidade seguida e acumulada são duas respostas separadas.\n");var all=ready.Windows;
   if(all.Length==0)b.Append("\nNenhuma janela registrada.\n");foreach(var w in all){b.Append("\nJANELA nº "+w.Attempt+", "+w.Id+"\n"+Chains.Find(w.Chain).Name+", "+Names.Label(w.Wallet)+", "+(w.Strategy==""?"todas as estratégias automáticas":w.Strategy)+", versão "+w.Run.Build+", motor "+w.Run.Engine+", coorte "+w.Run.Cohort+"\nDe "+History.Text(w.Start)+" a "+History.Text(w.End)+"\n");Write(b,ReadyOf(w,now,books.ContainsKey(w.Wallet)?EvoItems(w.Wallet):new List<EvoItem>()));}
   if(!all.Any(w=>ready.ResultOf(w.Id)==null&&!w.Lost)){b.Append("\nCOORTE EM USO, SEM JANELA ABERTA\n");Write(b,ReadyJudge.Of(ReadyInputOf(null,now,EvoItems(BookName()))));}return b.ToString();
  }
  static void Write(StringBuilder b,ReadyVerdict v){b.Append(v.Text+"\n");foreach(var c in v.Checks)b.Append(c.Area+" | "+c.Name+": "+ReadyCheck.Label(c.State)+". Medido: "+c.Have+". Exigido: "+c.Need+". "+c.Evidence+"\n");}
  partial void ReadyReport(List<StudyReport> to){if(ready!=null&&ready.Windows.Length>0)to.Add(new StudyReport{Front="P1.1-E",Title="Prontidão operacional",Text=ReadyWords()});}
  partial void ReadyExport(string stage){
   if(ready==null)return;File.WriteAllText(Path.Combine(stage,"prontidao.txt"),ReadyWords().Replace("\n","\r\n"),new UTF8Encoding(true));
   using(var w=new StreamWriter(Path.Combine(stage,"prontidao_resultados.csv"),false,new UTF8Encoding(true))){w.WriteLine("carteira,rede,versao,estrategia,coorte,operacoes,contratos,dias,resultado_usd,retorno_pct,minimo_95_pct,maximo_95_pct,leitura");foreach(var name in EvoWallets())foreach(var r in ReadyResult.Of(EvoItems(name)).Where(r=>r.Positions>0))w.WriteLine(string.Join(",",new object[]{name,r.Network,r.Build,r.Strategy,r.Cohort,r.Positions,r.Contracts,r.Days,r.Net,r.Return.Value,r.Return.Low,r.Return.High,r.Reading}.Select(DiagnosticsLog.Cell)));}
  }
 }
}
