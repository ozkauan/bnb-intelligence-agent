using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  internal SizeBook sizes;Task sizeTask;double sizeNext=double.NegativeInfinity,sizeSums=double.NegativeInfinity;string sizeFault;Grid sizeGrid;RichTextBox sizeText;const string SizeTitle="Tamanhos";const int SizeStep=30,SizeSumStep=1800;
  void SizeStart(){sizes=new SizeBook(StudyFolder("tamanhos"));DeskFeed.Listen("tamanhos",sizes.Hear);}
  // The finished operations are read from the disk, so they wait longer. Without their record there is nothing to read.
  void SizeTick(){
   if(sizes==null||closing)return;if(sizeTask!=null){if(!sizeTask.IsCompleted)return;if(sizeTask.IsFaulted){var e=sizeTask.Exception.GetBaseException();sizeFault=e.GetType().Name;sizeNext=deskClock.Elapsed.TotalSeconds+600;Crash("Estudo de tamanhos",e);}else sizeFault=null;sizeTask=null;}
   double t=deskClock.Elapsed.TotalSeconds;if(t<sizeNext)return;sizeNext=t+SizeStep;IIdeaSource[] from=null;if(t>=sizeSums&&Studies.On(StudiesP2.Review)){sizeSums=t+SizeSumStep;from=(IdeaSources??IdeaLive)(this).ToArray();}var x=sizes;sizeTask=NetRun(()=>x.Step(from,DateTime.UtcNow));
  }
  void SizeClose(){if(sizes==null)return;DeskFeed.Silence("tamanhos");if(sizeTask!=null)try{sizeTask.Wait(5000);}catch(AggregateException){}if(sizeTask==null||sizeTask.IsCompleted)sizes.Step(null,DateTime.UtcNow);sizes=null;}
  string SizeWords(){return AmountText.All(sizes.View)+(sizeFault==null?"":"Falha interna do estudo: "+sizeFault+".\r\n");}
  bool SizeAny{get{return sizes!=null&&(sizes.View.Cases.Length>0||sizes.View.Sums.Any(s=>s.All>0));}}
  void SizeReport(List<StudyReport> to){if(SizeAny)to.Add(new StudyReport{Front="P2-E",Title="Viabilidade por tamanho de entrada",Text=SizeWords()});}
  void SizeExport(string stage){if(!SizeAny)return;string to=Path.Combine(stage,"tamanhos"),from=Path.Combine(folder,"estudos-cadeia","tamanhos",SizeBook.FileName);Directory.CreateDirectory(to);File.WriteAllText(Path.Combine(to,"tamanhos.txt"),SizeWords(),new UTF8Encoding(true));if(File.Exists(from))using(var a=new FileStream(from,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var b=File.Create(Path.Combine(to,SizeBook.FileName)))a.CopyTo(b);}
  void SizePage(List<StudyPage> to){
   sizeGrid=G("Rede","Entrada","Ida e volta","Rede cobra","Impacto","Custo aceito","Resultado médio","Em dólares").Widths(130,150,110,110,100,130,170,110).Right(2,3,4,5,6,7);sizeGrid.Empty="Nenhum mercado avaliado ainda.";sizeText=R();
   to.Add(new StudyPage{Title=SizeTitle,Content=Stack(new Deck(true,8).Add(Frame(sizeGrid),3,150).Add(Frame(sizeText,8),2,120),Strip(L(AmountText.Warning))),Render=SizeRender});
  }
  void SizeRender(){
   if(sizeGrid==null||sizes==null)return;sizeGrid.Sync(AmountText.Rows(sizes.View).Select(r=>new GridRow(r.Chain+"|"+r.Usd,new[]{Chains.Find(r.Chain).Name,"US$ "+r.Usd+(r.InUse?" (em uso)":"")}.Concat(Enumerable.Range(0,6).Select(i=>AmountText.Cells(r,i))).ToArray()).Tip(2,"Mediana do que se perde comprando e vendendo na mesma hora.").Tip(6,"Média das operações encerradas, refeitas com este tamanho. Não é previsão.")).ToList());SetText(sizeText,SizeWords());
  }
 }
}
