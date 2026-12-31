using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the models meet the window: a report, and a menu for what only a person may do. Nothing here runs a training by itself.
 public partial class MainForm {
  internal ModelBook models;string modelText,modelLast;bool modelBusy;string modelFolder;
  RichTextBox modelView;
  partial void ModelStart(){models=new ModelBook(StudyFolder("modelos"));var book=models;if(learning!=null)learning.Kept=e=>book.Hear(e);}
  partial void ModelTick(DateTime now){if(models!=null)models.On=Studies.On(StudiesP1.Models);}
  // It closes before the learning data, so nothing more arrives after the last writing.
  partial void ModelClose(){if(learning!=null)learning.Kept=null;if(models!=null)models.Close();models=null;}
  partial void ModelReport(List<StudyReport> to){if(models!=null&&models.On)to.Add(new StudyReport{Front="P1-G",Title="Modelos em observação",Text=ModelWords()});}
  // Only the texts, without samples and without contracts.
  partial void ModelExport(string stage){if(models!=null)File.WriteAllText(Path.Combine(stage,"modelos.txt"),ModelWords(),new UTF8Encoding(true));}
  partial void ModelPage(List<StudyPage> to){modelView=R();to.Add(new StudyPage{Title="Modelos",Content=Stack(Frame(modelView,8),Strip(ModelButton(),L("Previsões registradas ao lado do agente. Nada aqui compra, vende ou muda uma regra."))),Render=()=>{if(models!=null)SetText(modelView,ModelWords());}});}
  // Runs in the background, with the table that the report of the learning data already read.
  void ModelRead(ModelData d){var book=models;if(book==null)return;try{modelText=ModelText.Watched(book.Judge(d))+"\r\n"+ModelText.Readiness(d);ReadyLearn(d);}catch(Exception e){modelText="O relatório dos modelos falhou, e o da base de dados continua: "+e.Message;}}
  string ModelWords(){return models.State()+(modelBusy?" Trabalho em andamento.":"")+"\r\n\r\n"+(modelLast==null?"":modelLast+"\r\n\r\n")+(modelText??"O relatório está sendo preparado.");}
  Control ModelButton(){Button b=null;b=B("Modelos",delegate{if(models==null)return;var m=new ContextMenuStrip();ModelMenu(m.Items);m.Closed+=delegate{BeginInvoke((Action)m.Dispose);};m.Show(b,0,b.Height);},Tone.Quiet,"target");tips.SetToolTip(b,"Treinar e observar modelos. Nenhum deles participa de compras ou vendas.");return b;}
  void ModelMenu(ToolStripItemCollection to){
   var all=models.All();to.Add("Treinar com os cortes de uma pasta…",null,async delegate{string at=ModelStudy();if(at!=null)await ModelTrain(at);}).Enabled=!modelBusy;
   var watch=new ToolStripMenuItem("Observar em Shadow");var on=new HashSet<string>(models.Observed.Select(m=>m.Id));foreach(var m in all.Where(m=>m.Uso==ModelData.Real)){string id=m.Id;watch.DropDownItems.Add(new ToolStripMenuItem(m.Titulo+", "+m.Estado+", "+id,null,delegate{ModelWatch(id,!on.Contains(id));}){Checked=on.Contains(id)});}watch.Enabled=watch.DropDownItems.Count>0;to.Add(watch);
   var test=new ToolStripMenuItem("Abrir o teste de um modelo");foreach(var m in all){string id=m.Id,name=m.Titulo;test.DropDownItems.Add(name+", "+id,null,async delegate{if(MessageBox.Show(this,"Abrir o teste de \""+name+"\"?\n\nO teste só serve como prova na primeira vez. Depois disso, ajustar o modelo e abrir de novo não confirma nada. A abertura fica registrada.","Abrir o teste",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;string at=ModelStudy();if(at!=null)await ModelOpen(at,id);});}test.Enabled=!modelBusy&&test.DropDownItems.Count>0;to.Add(test);
  }
  string ModelStudy(){using(var d=new FolderBrowserDialog{Description="Pasta da base exportada, com os cortes congelados.",SelectedPath=modelFolder??""}){if(d.ShowDialog()!=DialogResult.OK)return null;modelFolder=d.SelectedPath;}string inside=Path.Combine(modelFolder,"bnb-base-aprendizado");return File.Exists(Path.Combine(modelFolder,LearnSet.FrozenFile))||!Directory.Exists(inside)?modelFolder:inside;}
  internal void ModelWatch(string id,bool on){try{models.Observe(id,on,journal==null?null:journal.Now);Log("Modelo "+id+(on?": em observação. ":": observação encerrada. ")+(on&&!Studies.On(StudiesP1.Models)?"As previsões começam quando Modelos em observação estiver ligado em Configurações.":""));}catch(Exception e){Log("Modelo "+id+": "+e.Message);Notify("O modelo não foi observado: "+e.Message,"triangle-alert",Theme.Amber);}}
  internal Task ModelTrain(string folder){var store=learning.Store;var book=models;var run=journal==null?null:journal.Now;return ModelWork("Treino",()=>{ModelFile[] made;return ModelLab.Train(store,folder,book,run,out made);});}
  internal Task ModelOpen(string folder,string id){var store=learning.Store;var book=models;var run=journal==null?null:journal.Now;return ModelWork("Teste",()=>ModelLab.OpenTest(store,folder,book,id,run));}
  // One work at a time, with low priority: the window, the quotes and the exits come first.
  async Task ModelWork(string what,Func<string> work){
   if(modelBusy||closing)return;modelBusy=true;try{modelLast=await Task.Factory.StartNew(()=>{System.Threading.Thread.CurrentThread.Priority=System.Threading.ThreadPriority.Lowest;return work();},System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);if(!closing){Log(what+" dos modelos concluído.");Notify(what+" concluído. O resultado está em Laboratório, Experimentos.","target",Theme.Cyan);}}
   catch(Exception e){if(!closing){Log(what+" dos modelos: "+e.Message);Notify(what+" não concluído: "+e.Message,"triangle-alert",Theme.Amber);}}finally{modelBusy=false;}
  }
 }
}
