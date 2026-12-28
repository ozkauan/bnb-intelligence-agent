using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- News since the last export. The screen thread only takes the cut (sizes of the files and small copies); all the reading is done on another one.
  // The point moves only after the ZIP is in its place. A failure before that makes the next export cover the same period again, never skip it.
  DeltaState news;string newsIssue;HistoryCut newsPast;ActionButton newsButton,newsCopy,newsMenu;ComboBox newsFrom;bool newsFilling;
  internal string NewsPath(){return Path.Combine(folder,"diagnosticos-novidades-v1.json");}
  static JavaScriptSerializer NewsJs(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
  void LoadNews(){
   if(news!=null)return;string path=NewsPath();Func<string,DeltaState> parse=x=>{var s=NewsJs().Deserialize<DeltaState>(x);if(s==null||!s.Whole())throw new FormatException("pontos de corte invalidos");return s;};
   try{news=(File.Exists(path)?Recover(path,"Pontos de corte dos diagnósticos",parse):null)??new DeltaState();}
   catch(IOException){throw;}catch(UnauthorizedAccessException){throw;}
   catch(Exception e){
    // The points only say where the last export stopped. The logs are intact, so starting again costs one longer export and loses nothing.
    string mark=".ilegivel-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture);foreach(var f in new[]{path,path+".bak"})if(File.Exists(f))File.Move(f,f+mark);
    news=new DeltaState();newsIssue="Os pontos de corte estavam ilegíveis e foram guardados. A próxima exportação de novidades cobre a sessão atual inteira.";Log("Novidades: "+e.Message);
   }
  }
  // The list shows the exports, newest first, and then the audits.
  DeltaPoint NewsBase(){int back=newsFrom==null||newsFrom.SelectedIndex<0?0:newsFrom.SelectedIndex;if(news.Points.Count==0)return news.Audits.Count==0||back==0?null:news.Audits[Math.Max(0,news.Audits.Count-back)].Point;return back<news.Points.Count?news.Points[news.Points.Count-1-back]:news.Audits[Math.Max(0,news.Audits.Count-1-(back-news.Points.Count))].Point;}
  int NewsNumber(){return news.Points.Count==0?1:news.Points.Max(p=>p.Seq)+1;}
  // Called on the screen thread in the same step as the cut. The monitoring file is not enough here: it only knows a position after its first evaluation.
  string[] HeldNow(){return books.SelectMany(b=>b.Value.Positions.Select(p=>b.Key+"|"+p.Address.ToLowerInvariant())).Distinct().ToArray();}
  DeltaInput NewsInput(LogFileRef[] files,string[] held,string snapshot,string raw,DeltaPoint from,string kind,DateTime at){return new DeltaInput{Files=files,Base=from,At=at,Session=DiagnosticsLog.Session,Build=BuildNumber,Engine=ObservationResearch.CurrentEngine,Kind=kind,Seq=NewsNumber(),Snapshot=snapshot,Held=held,RawTo=raw};}
  static void WriteNews(DeltaResult r,string stage){File.WriteAllText(Path.Combine(stage,"RESUMO.txt"),Secrets.Clean(r.Text),new UTF8Encoding(true));File.WriteAllText(Path.Combine(stage,"resumo.json"),r.Json,new UTF8Encoding(false));File.WriteAllText(Path.Combine(stage,"manifesto.json"),r.Manifest,new UTF8Encoding(false));}
  // The complete package also carries the summary and moves the point. If this part fails, the package goes out without it, as before.
  DeltaInput FullNews(string stage,string[] held,DateTime at,HistoryCut past){try{LoadNews();var i=NewsInput(null,held,stage,null,news.Points.LastOrDefault(),"completo",at);past.Give(i);return i;}catch(Exception e){NewsFault(e);return null;}}
  static DeltaResult RunFullNews(DeltaInput i,string stage){i.Files=LogFileRef.In(Path.Combine(stage,"sessoes"));var r=DeltaReader.Run(i);WriteNews(r,stage);return r;}
  void NewsFault(Exception e){newsIssue="O resumo das novidades não foi gerado ("+e.GetType().Name+"). O ponto de corte não mudou.";Log("Novidades: "+e.Message);}
  // A part of the lines, of the summary or of the manifest that the cleaning left out was not delivered. Then the point stays, and the next export covers the period again.
  static string LeftOut(IntegrityReport check){var out_=check.Excluded.Where(x=>new[]{"novos/","sessoes/","manifesto.json:","RESUMO.txt:","resumo.json:","operacoes.csv:"}.Any(k=>x.StartsWith(k,StringComparison.Ordinal))).ToArray();return out_.Length==0?null:string.Join("; ",out_.Take(5))+(out_.Length>5?" e mais "+(out_.Length-5):"");}
  // The verified ZIP goes to its place, and is looked at there. Before this, no point moves.
  static void Deliver(string made,string path){long size=new FileInfo(made).Length;if(File.Exists(path))File.Replace(made,path,null);else File.Move(made,path);if(!File.Exists(path)||new FileInfo(path).Length!=size)throw new IOException("o ZIP não chegou inteiro ao destino");}
  static void SealNews(HistoryCut past,string stage,DeltaPoint from,IntegrityReport check){past.Prove(stage,from,past.Cut==null?0:past.Cut.Seq,check);File.AppendAllText(Path.Combine(stage,"LEIA-ME.txt"),"\r\n"+past.Delivery(from)+"\r\n",new UTF8Encoding(false));}
  // The screen says the same as the file when the history did not go, or went with holes.
  void HistoryIssue(HistoryCut past,DeltaPoint from){if(past.Seal==null||past.Seal.Missing.Count>0)newsIssue=(newsIssue==null?"":newsIssue+" ")+past.Delivery(from);}
  void KeepPoint(DeltaResult r,IntegrityReport check){
   if(r==null)return;string lost=LeftOut(check);if(lost!=null){newsIssue="Parte dos registros ficou fora do ZIP: "+lost+". O ponto de corte não avançou, e a próxima exportação repete este período.";Log("Novidades: "+newsIssue);return;}
   bool kept=true;var old=news.Points.ToArray();news.Points.Add(r.Point);if(news.Points.Count>DeltaState.Keep)news.Points.RemoveRange(0,news.Points.Count-DeltaState.Keep);newsIssue=null;
   try{Atomic(NewsPath(),NewsJs().Serialize(news));}catch(Exception e){kept=false;news.Points.Clear();news.Points.AddRange(old);newsIssue="O ZIP está pronto, mas o ponto de corte não foi gravado ("+e.GetType().Name+"). A próxima exportação repete este período.";Log("Novidades: "+e.Message);}
   if(kept)HistoryNote(History.Export,"numero",r.Point.Seq,"tipo",r.Point.Kind,"corte",r.Point.Id,"corte_anterior",r.Point.Previous,"ate_seq",r.Point.HistorySeq,"historico_sha256",r.Point.HistorySha??"","operacoes",r.Trades,"problemas",r.Problems.Count);if(!closing)FillNews();
  }
  void FillNews(){
   if(newsFrom==null||news==null||newsFilling)return;newsFilling=true;newsFrom.Items.Clear();if(news.Points.Count==0)newsFrom.Items.Add("Sessão atual inteira");
   foreach(var p in news.Points.AsEnumerable().Reverse()){DateTime at;bool ok=DateTime.TryParse(p.At,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal,out at);newsFrom.Items.Add((newsFrom.Items.Count==0?"Desde a última, nº ":"Desde a nº ")+p.Seq+(ok?", "+at.ToLocalTime().ToString("dd/MM HH:mm"):""));}
   foreach(var a in news.Audits.AsEnumerable().Reverse())newsFrom.Items.Add("Desde a auditoria da nº "+a.Point.Seq+", "+History.Time(a.At).ToLocalTime().ToString("dd/MM HH:mm"));
   newsFrom.SelectedIndex=0;newsFilling=false;
  }
  Control[] NewsControls(){
   newsButton=B("Exportar novidades (.zip)",async delegate{await ExportNews();},Tone.Quiet,"download");newsCopy=B("Copiar resumo",async delegate{await CopyNews();},Tone.Quiet,"copy");newsFrom=Choice("Desde a última exportação");newsFrom.SelectedIndex=0;newsMenu=B("Mais opções",()=>ExportMenu(newsMenu),Tone.Quiet,"chevron-down");return new Control[]{newsButton,newsCopy,new Picker(newsFrom,230,""),newsMenu};
  }
  void RenderNews(){if(news==null)try{LoadNews();FillNews();}catch(Exception e){NewsFault(e);}}
  void NewsBusy(bool on){exporting=on;if(closing)return;exportDiagnosticButton.Enabled=newsButton.Enabled=newsCopy.Enabled=newsMenu.Enabled=!on;}
  async Task ExportNews(){
   if(exporting)return;string path;using(var d=new SaveFileDialog{Filter="ZIP|*.zip",FileName="bnb-novidades-"+BuildNumber+"-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".zip"}){if(d.ShowDialog()!=DialogResult.OK)return;path=d.FileName;}await ExportNewsTo(path);
  }
  // The wallets, the open positions and the size of every log are taken in one step of the screen thread, so no trade falls between them.
  DeltaInput CutNews(string stage,string raw,string kind){
   using(ui.Step("Novidades: corte")){var at=DateTime.UtcNow;var files=LogFileRef.At(DiagnosticsLog.Cut());WriteAllTrades(Path.Combine(stage,"operacoes.csv"),true);File.WriteAllText(Path.Combine(stage,"estabilidade_posicoes.csv"),services.Csv(at),new UTF8Encoding(true));var past=CutHistory();var i=NewsInput(files,HeldNow(),stage,raw,NewsBase(),kind,at);past.Give(i);newsPast=past;return i;}
  }
  // One entry for each export and audit, in the permanent history. It says what was done, never where the file was saved.
  void HistoryNote(string type,params object[] data){if(journal!=null&&lastRun!=null)journal.Store.Add(HistoryKeeper.Event(type,DateTime.UtcNow,lastRun.Run,null,data));}
  internal async Task ExportNewsTo(string path){
   if(exporting)return;NewsBusy(true);string tmpRoot=Path.Combine(Path.GetTempPath(),"bnb-diagnostic-"+Guid.NewGuid().ToString("N")),stage=Path.Combine(tmpRoot,"snapshot"),tempZip=path+".tmp-"+Guid.NewGuid().ToString("N")+".zip";
   try{
    LoadNews();CaptureConfiguration();HealthHeartbeat("Exportacao");Directory.CreateDirectory(stage);var input=CutNews(stage,Path.Combine(stage,"novos"),"novidades");string session=DiagnosticsLog.Session;var past=newsPast;
    string config=Secrets.Clean(js.Serialize(Configuration()));ConfigRecord.Read(config);File.WriteAllText(Path.Combine(stage,"configuration.json"),config,new UTF8Encoding(false));
    File.WriteAllText(Path.Combine(stage,"LEIA-ME.txt"),"BNB Intelligence "+ObservationResearch.CurrentEngine+" build "+BuildNumber+" | paper only\r\nExportacao UTC: "+D(input.At)+"\r\nSessao atual: "+session+"\r\nPacote de novidades: só o que foi gravado depois do corte "+(input.Base==null?"(nenhum: cobre a sessão atual)":input.Base.Id+", nº "+input.Base.Seq)+".\r\n\r\nComece por RESUMO.txt. resumo.json traz os mesmos números para programas. novos/ traz as linhas brutas novas de cada registro, com o cabeçalho. manifesto.json diz de qual linha do arquivo original cada parte começa e como juntar com os pacotes anteriores. operacoes.csv é a lista completa das operações, sem a tese manual. historico.csv, quando presente, traz os eventos novos do histórico permanente; o que foi entregue está no fim deste arquivo. O histórico inteiro continua no diagnóstico completo.\r\nNada é enviado pela internet. Não há carteiras, credenciais nem respostas brutas das fontes.\r\n",new UTF8Encoding(true));
    DeltaResult r=null;IntegrityReport check=null;await Task.Run(()=>{past.Write(stage,input.Base);r=DeltaReader.Run(input);WriteNews(r,stage);check=ExportCleaner.Finish(stage,session,tempZip,x=>SealNews(past,stage,input.Base,x));Deliver(tempZip,path);});
    past.Settle(r.Point,input.Base,check);KeepPoint(r,check);HistoryIssue(past,input.Base);if(!closing)Say("Novidades nº "+r.Point.Seq+" salvas: "+r.NewRows+" linhas novas, "+r.Trades+" operações, "+r.NewFaults+" tipos de exceção inéditos."+(r.Problems.Count==0?" Nenhum problema de integridade.":" "+r.Problems.Count+" problemas de integridade, descritos no resumo.")+(check.Cleaned>0?" "+check.Cleaned+" valores com formato de credencial foram removidos da cópia.":"")+(newsIssue==null?"":"\n\n"+newsIssue),"Novidades do diagnóstico");
   }catch(Exception e){if(!closing)Say("Não foi possível gerar as novidades: "+e.GetType().Name+". O ponto de corte não mudou, e a próxima exportação cobre o mesmo período.","Exportação");Log("Novidades: "+e.Message);}
   finally{try{if(Directory.Exists(tmpRoot))Directory.Delete(tmpRoot,true);if(File.Exists(tempZip))File.Delete(tempZip);}catch{}NewsBusy(false);}
  }
  // Only the text, to paste where the person wants. The point stays where it was.
  internal async Task<string> NewsText(){
   string stage=Path.Combine(Path.GetTempPath(),"bnb-diagnostic-"+Guid.NewGuid().ToString("N"));NewsBusy(true);
   try{LoadNews();Directory.CreateDirectory(stage);var input=CutNews(stage,null,"consulta, sem mover o corte");string text=null;await Task.Run(()=>text=Secrets.Clean(DeltaReader.Run(input).Text));return text;}
   finally{try{Directory.Delete(stage,true);}catch{}NewsBusy(false);}
  }
  async Task CopyNews(){if(exporting)return;try{string text=await NewsText();if(!closing)CopyText(text,"Resumo das novidades copiado, "+text.Length+" caracteres");}catch(Exception e){if(!closing)Say("Não foi possível montar o resumo: "+e.GetType().Name+".","Novidades do diagnóstico");Log("Novidades: "+e.Message);}}
 }
}
