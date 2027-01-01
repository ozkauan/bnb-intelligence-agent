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
 // Where the hypotheses meet the window: a tab that only shows. It has no button that applies, stops or erases one.
 public partial class MainForm {
  internal IdeaBook ideas;Task ideaTask;DateTime ideaNext;string ideaFault;Grid ideaGrid;RichTextBox ideaView;Label ideaNote;string ideaPick;internal static Func<MainForm,IEnumerable<IIdeaSource>> IdeaSources; // tests give their own
  partial void IdeaStart(){ideas=new IdeaBook(StudyFolder("hipoteses")){Who=()=>journal==null?new RunContext():journal.Now};TwinStart();SizeStart();}
  // The rules are read here, in the thread of the window. The work runs behind, with low priority, once a minute.
  partial void IdeaTick(DateTime now){
   TwinTick();SizeTick();
   if(ideas==null||closing)return;if(ideaTask!=null){if(!ideaTask.IsCompleted)return;if(ideaTask.IsFaulted){ideaFault=ideaTask.Exception.GetBaseException().GetType().Name;Crash("Hipóteses",ideaTask.Exception.GetBaseException());ideaNext=now.AddMinutes(10);}ideaTask=null;}
   if(!Studies.On(StudiesP2.Ideas)||now<ideaNext&&ideaNext-now<TimeSpan.FromHours(1))return;ideaNext=now.AddMinutes(1);var sources=(IdeaSources??IdeaLive)(this).ToArray();if(sources.Length==0)return;var book=ideas;
   ideaTask=Task.Factory.StartNew(()=>{System.Threading.Thread.CurrentThread.Priority=System.Threading.ThreadPriority.Lowest;var news=book.Step(sources);ideaFault=null;if(news.Count>0)IdeaTell(news);},System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
  }
  void IdeaTell(List<string> news){if(closing||!IsHandleCreated)return;BeginInvoke((Action)(()=>{if(closing)return;foreach(var n in news)Log("Hipóteses, "+n);Notify(news.Count==1?news[0]:news.Count+" novidades nas hipóteses em Shadow. Veja em Redes, Hipóteses.","target",Theme.Cyan);}));}
  partial void IdeaClose(){TwinClose();SizeClose();if(ideaTask!=null)try{ideaTask.Wait(5000);}catch(AggregateException){}if(ideas!=null)ideas.Close();ideas=null;}
  partial void IdeaReport(List<StudyReport> to){TwinReport(to);SizeReport(to);if(ideas!=null&&(Studies.On(StudiesP2.Ideas)||ideas.All.Length>0))to.Add(new StudyReport{Front="P2-E",Title="Hipóteses em Shadow",Text=IdeaText.All(ideas,Studies.On(StudiesP2.Ideas),ideaFault)});}
  partial void IdeaExport(string stage){TwinExport(stage);SizeExport(stage);if(ideas!=null&&ideas.All.Length>0)File.WriteAllText(Path.Combine(stage,"hipoteses.txt"),IdeaText.All(ideas,Studies.On(StudiesP2.Ideas),ideaFault),new UTF8Encoding(true));}

  partial void IdeaPage(List<StudyPage> to){
   TwinPage(to);SizePage(to);
   ideaGrid=G("Rede","Mudança em teste","Situação","Desde","Contratos","Dias","Diferença","Limite de baixo").Widths(85,330,190,115,90,70,95,110).Right(4,5,6,7);ideaGrid.Empty="Nenhuma hipótese ainda. Elas nascem das operações encerradas, com a opção Hipóteses de melhoria ligada em Configurações.";
   ideaGrid.CellClick+=delegate(object x,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;string id=ideaGrid.Rows[e.RowIndex].Tag as string;ideaPick=id==ideaPick?null:id;IdeaShow();};ideaView=R();ideaNote=L(IdeaVerdict.Constant);
   to.Add(new StudyPage{Title="Hipóteses",Content=Stack(new Deck(true,8).Add(Frame(ideaGrid),3,140).Add(Frame(ideaView,8),2,120),Strip(ideaNote)),Render=RenderIdeas});
  }
  void RenderIdeas(){
   if(ideaGrid==null||ideas==null)return;var all=ideas.All;ideaGrid.Sync(all.OrderBy(i=>i.Done).ThenByDescending(i=>i.Start).Select(i=>{
    var a=IdeaText.Answer(i);var e=i.Result;string diff=e==null?"no fim":IdeaText.Points(e.Number("diferenca")),low=e==null?"no fim":IdeaText.Points(e.Number("limite_baixo"));
    return new GridRow(i.Id,Chains.Find(i.Chain).Name,i.Change.Text,IdeaText.State(i),i.Start.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),i.Contracts+" de "+IdeaRules.Sample,i.Days+" de "+IdeaRules.Days,diff,low).Tint(2,a==IdeaAnswer.Better?Theme.Green:a==IdeaAnswer.Worse?Theme.Red:a==IdeaAnswer.Waiting?Theme.Cyan:Theme.Text2).Tip(1,i.Evidence).Tip(6,"Pontos por oportunidade, contra as regras em uso. Só aparece no fim, para ninguém parar num bom momento.");}).ToList());
   IdeaShow();
  }
  void IdeaShow(){if(ideas==null)return;var i=ideas.All.FirstOrDefault(x=>x.Id==ideaPick);SetText(ideaView,i==null?IdeaText.Networks(ideas,Studies.On(StudiesP2.Ideas),ideaFault):IdeaText.One(i));}
 }

 public static class IdeaText {
  static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");static string N(double v,int d=1){return v.ToString("N"+d,Pt);}
  public static string Points(double? v){return v.HasValue?(v>0?"+":"")+N(v.Value)+" p.p.":Fmt.None;}
  public static IdeaAnswer Answer(Idea i){IdeaAnswer a;return i.Result!=null&&Enum.TryParse(i.Result.Text("resposta"),out a)?a:IdeaAnswer.Waiting;}
  public static string State(Idea i){return i.Result!=null?i.Result.Text("titulo"):i.Full?"Esperando os últimos desfechos":"Em teste";}
  // Until the end only the size of the sample is shown.
  public static string One(Idea i){
   var b=new StringBuilder();b.Append(Chains.Find(i.Chain).Name+": "+i.Change.Text+"\r\n"+State(i)+"\r\n\r\n");b.Append("Por que foi escrita: "+i.Evidence+" Foram examinadas "+i.Tried+" perguntas, então parte dessa vantagem pode ser acaso. Isso não prova nada, e por isso existe o teste.\r\n");
   b.Append("Regras em uso na comparação: entrada de US$ "+N(i.Rules.Amount,2)+", stop de "+N(i.Rules.Stop)+"%, alvo de "+N(i.Rules.TakeProfit)+"%, trailing de "+N(i.Rules.Trail)+" pontos, "+N(i.Rules.Share*100,0)+"% vendidos no alvo, prazo de "+i.Rules.Minutes+" min. Coorte "+i.Cohort+".\r\n");
   b.Append("Teste, o terceiro período: só oportunidades depois de "+i.Start.ToLocalTime().ToString("dd/MM/yyyy HH:mm")+", uma por contrato, até "+IdeaRules.Sample+" contratos em "+IdeaRules.Days+" dias, ou "+IdeaRules.Deadline+" dias de prazo. Tentativa "+i.Attempt+" desta rede, com erro aceito de "+N(100*i.Alpha,3)+"%.\r\n");
   b.Append("Até agora: "+i.Contracts+(i.Contracts==1?" contrato":" contratos")+" em "+i.Days+(i.Days==1?" dia":" dias")+", "+i.Answered+" com desfecho.\r\n");var e=i.Result;
   if(e==null)b.Append("O resultado parcial fica oculto até o fim.\r\n");
   else{
    b.Append("\r\nResposta: "+e.Text("texto")+"\r\n");
    if(e.Number("diferenca").HasValue)b.Append("Regras em uso: "+Points(e.Number("base_pontos"))+" por oportunidade. Hipótese: "+Points(e.Number("alternativa_pontos"))+". Só com os casos completos, a diferença seria "+Points(e.Number("diferenca_so_completos"))+". Com custos piores, "+Points(e.Number("diferenca_custo_pior"))+".\r\nComparados "+e.Text("comparados")+" de "+e.Text("contratos")+" contratos, "+e.Text("grupos")+" criadores ou contratos independentes. Mudaram "+e.Text("mudaram")+".\r\n");
   }
   return b.Append("\r\n"+IdeaVerdict.Constant).ToString();
  }
  public static string Networks(IdeaBook book,bool on,string fault){
   var b=new StringBuilder(on?"Hipóteses em teste, por rede.\r\n":"As hipóteses estão desligadas. Ligue Hipóteses de melhoria em Configurações.\r\n");
   if(on&&!Studies.On(StudiesP2.Review))b.Append("Elas nascem do registro das operações e das recusas. Ligue também \""+Studies.Find(StudiesP2.Review).Title+"\" em Configurações.\r\n");
   foreach(var c in new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum}){var mine=book.All.Where(i=>i.Chain==c).ToArray();string note=book.Note(c);b.Append("\r\n"+Chains.Find(c).Name+": "+mine.Count(i=>!i.Done)+" em teste, "+mine.Count(i=>i.Done)+" encerradas. "+(note??"Nenhum exame feito ainda.")+"\r\n");}
   if(book.Damage.Length>0)b.Append("\r\nO arquivo das hipóteses está danificado, e nada novo é escrito: "+string.Join(" ",book.Damage)+"\r\n");else if(book.Store.Issue!=null)b.Append("\r\n"+book.Store.Issue+"\r\n");if(fault!=null)b.Append("\r\nA última passada falhou ("+fault+"). O agente não é afetado, e há nova tentativa em alguns minutos.\r\n");
   return b.ToString();
  }
  public static string All(IdeaBook book,bool on,string fault){
   var b=new StringBuilder(Networks(book,on,fault));foreach(var i in book.All)b.Append("\r\n----\r\n"+One(i).Replace("\r\n\r\n"+IdeaVerdict.Constant,"")+"\r\n");
   return b.Append("\r\nLimites: cada oportunidade é vista sozinha, sem as vagas e o saldo da carteira. A entrada adiada não refaz os filtros. Uma posição cujas cotações somem conta como perda do que restava. O preço do Shadow não é uma execução.\r\n"+IdeaVerdict.Constant+"\r\n").ToString();
  }
 }
}
