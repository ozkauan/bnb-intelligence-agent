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
 public partial class MainForm {
  string BookPath(string name){return Path.Combine(folder,name==PortfolioRules.Shared?"paper-v59-shared.json":PaperProfile.Find(name)!=null?"paper-v55-profile-"+Array.IndexOf(ProfileNames,name)+".json":name=="Legado/manual"?"paper.json":"paper-v5-"+Array.IndexOf(StrategyNames,name)+".json");}
  static double InitialCash(string name){return name==PortfolioRules.Shared?300:100;}
  Book ParseBook(string text){
   var value=js.Deserialize<Book>(text);
   if(value==null||value.Positions==null||value.History==null||!(value.Cash>=0)||double.IsInfinity(value.Cash)||value.History.Any(x=>x==null)||value.Positions.Any(p=>p==null||!(p.Cost>0)||!(p.Qty>0)||double.IsInfinity(p.Cost)||double.IsInfinity(p.Qty)))throw new Exception("Livro invalido");
   if(value.Observations==null)value.Observations=new List<Observation>();if(value.Equity==null)value.Equity=new List<EquityPoint>();value.Observations.RemoveAll(x=>x==null);value.Equity.RemoveAll(x=>x==null);LocalTimes(value);return value;
  }
  Book LoadBook(string name){
   try{Directory.CreateDirectory(folder);var value=Recover(BookPath(name),"Carteira "+name,ParseBook,b=>b.Revision);if(value==null)return new Book{Cash=InitialCash(name)};
    MigrateLegacy(name,value);
    string issue=BookIssue(value,InitialCash(name));if(issue!=null)recoveries.Add("Carteira "+name+": "+issue+". Novas entradas ficam bloqueadas nesta carteira.");return value;
   }catch(Exception e){storageFault=true;storageIssue="Nao foi possivel ler "+name+": "+e.Message+". Arquivo original preservado.";return new Book();}
  }
  // Books older than build 501 may have trades without contract or result. The cash they cannot explain is accepted only once and stays on record.
  // With complete trades after the incomplete ones the difference may be recent, so only the user can accept it; until then entries stay blocked.
  readonly Dictionary<string,double> legacyPending=new Dictionary<string,double>(StringComparer.Ordinal);
  void MigrateLegacy(string name,Book b){
   int last=b.History.FindLastIndex(t=>Incomplete(t)&&string.IsNullOrEmpty(t.Engine));if(b.Legacy!=null||last<0)return;
   double cash=InitialCash(name);foreach(var t in b.History)cash+=t.Side=="Compra virtual"?-t.Amount:t.Amount;
   double gap=b.Cash-cash;if(double.IsNaN(gap)||double.IsInfinity(gap))return;
   if(Math.Abs(gap)<.005)AcceptLegacy(name,b,0,"sem diferenca");
   else if(last==b.History.Count-1){AcceptLegacy(name,b,gap,"automatico: nenhuma operacao depois do trecho incompleto");recoveries.Add("Carteira "+name+": diferenca antiga de "+USD(gap)+" no caixa registrada como anterior a build 501.");}
   else legacyPending[name]=gap;
  }
  void AcceptLegacy(string name,Book b,double gap,string who){
   int last=b.History.FindLastIndex(Incomplete);b.Legacy=new LegacyGap{Cash=gap,Time=DateTime.UtcNow,Incomplete=b.History.Count(Incomplete),Later=b.History.Count-1-last,Accepted=who};legacyPending.Remove(name);
   DiagnosticsLog.Write("caixa_legado","carteira,diferenca,operacoes_incompletas,operacoes_posteriores,aceite",name,gap,b.Legacy.Incomplete,b.Legacy.Later,who);
  }
  void AskLegacy(){
   foreach(var x in legacyPending.ToArray()){var b=books[x.Key];
    if(MessageBox.Show("A carteira "+x.Key+" tem operacoes antigas, de antes da build 501, sem contrato ou resultado. O caixa difere do historico em "+USD(x.Value)+".\n\nHa operacoes completas depois delas, entao nao da para saber se a diferenca e antiga ou recente. Aceitar como antiga e registrar?\n\nSe responder Nao, novas compras ficam bloqueadas nesta carteira.","Diferenca de caixa",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)continue;
    AcceptLegacy(x.Key,b,x.Value,"aceito pelo usuario");Log("Carteira "+x.Key+": diferenca de "+USD(x.Value)+" aceita como anterior a build 501.");var old=book;try{book=b;SaveBook();}finally{book=old;}}
  }
  // Startup recovery. The damaged file is kept next to the original and the newest readable copy takes its place.
  readonly List<string> recoveries=new List<string>();
  string BackupFolder(){return Path.Combine(folder,"backups");}
  IEnumerable<string> Copies(string path){
   var list=new List<string>();if(File.Exists(path+".bak"))list.Add(path+".bak");
   if(Directory.Exists(BackupFolder()))list.AddRange(Directory.GetFiles(BackupFolder(),Path.GetFileNameWithoutExtension(path)+"-????????.json").OrderByDescending(x=>x,StringComparer.Ordinal));return list;
  }
  static string ReadText(string path){for(int i=0;;i++)try{return File.ReadAllText(path);}catch(IOException){if(i==4)throw;System.Threading.Thread.Sleep(100);}}
  // The newest readable copy wins: by saved revision when there is one, otherwise by file time. Null = never saved before.
  T Recover<T>(string path,string label,Func<string,T> parse,Func<T,long> revision=null)where T:class{
   Exception damage=null;bool exists=File.Exists(path);
   // A file that cannot be opened is not a damaged file: ReadText throws and nothing is replaced.
   if(exists){string text=ReadText(path);try{return parse(text);}catch(Exception e){damage=e;}}
   T best=null;string source=null;long newest=0;var copies=Copies(path).ToArray();
   foreach(var copy in copies){
    T value;string text=ReadText(copy);try{value=parse(text);}catch{continue;}
    long rank=revision==null?0:revision(value);if(rank<=0)rank=File.GetLastWriteTimeUtc(copy).Ticks;
    if(best==null||rank>newest){best=value;source=copy;newest=rank;}
   }
   if(best!=null){
    var saved=File.GetLastWriteTime(source);string kept="";if(exists){kept=path+".corrompido-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture);File.Move(path,kept);}
    File.Copy(source,path,false);recoveries.Add(label+": arquivo "+(exists?"danificado":"ausente")+", recuperado da copia de "+saved.ToString("dd/MM HH:mm")+". Operacoes feitas depois disso podem faltar."+(exists?" Original guardado em "+Path.GetFileName(kept)+".":""));
    return best;
   }
   if(damage!=null)throw damage;
   // Leftovers prove that data existed. Starting from zero here would erase it on the next save.
   if(copies.Length>0||Directory.GetFiles(folder,Path.GetFileName(path)+".corrompido-*").Length>0)throw new Exception("arquivo ausente e nenhuma copia legivel. Nada foi recriado. Para comecar do zero de proposito, mova para outra pasta os arquivos "+Path.GetFileName(path)+".* e as copias em backups");
   return null;
  }
  void ReportRecoveries(){foreach(var x in recoveries){Log("RECUPERACAO: "+x);DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Recuperacao","Arquivo",x);}}
  // One copy per day and wallet, last 7 days. A failure here never affects the wallet itself.
  readonly Dictionary<string,DateTime> dailyRetry=new Dictionary<string,DateTime>(StringComparer.Ordinal);
  readonly Dictionary<string,string> dailyCopies=new Dictionary<string,string>(StringComparer.Ordinal);
  void DailyCopy(string name){
   string path=BookPath(name),day=DateTime.Now.ToString("yyyyMMdd",CultureInfo.InvariantCulture),done;if(dailyCopies.TryGetValue(name,out done)&&done==day)return;
   DateTime retry;if(dailyRetry.TryGetValue(name,out retry)&&DateTime.UtcNow<retry)return;dailyRetry[name]=DateTime.UtcNow.AddMinutes(1);
   try{Directory.CreateDirectory(BackupFolder());string stem=Path.GetFileNameWithoutExtension(path),target=Path.Combine(BackupFolder(),stem+"-"+day+".json"),tmp=target+".tmp";
    File.Copy(path,tmp,true);if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);dailyCopies[name]=day;
    foreach(var old in Directory.GetFiles(BackupFolder(),stem+"-????????.json").OrderByDescending(x=>x,StringComparer.Ordinal).Skip(7))File.Delete(old);
   }catch(Exception e){Log("Copia diaria de "+name+" nao gravada, nova tentativa em 1 min: "+e.Message);}
  }
  // JavaScriptSerializer returns UTC. Daily limits and the history grid use the local calendar day.
  static void LocalTimes(Book b){foreach(var h in b.History)if(h!=null)h.Time=h.Time.ToLocalTime();}
  // Flushed to disk before replacing; the previous version stays in .bak. Antivirus and indexers lock files briefly, hence the retries.
  void Atomic(string path,string content){
   Directory.CreateDirectory(folder);string tmp=path+".tmp";
   for(int i=0;;i++)try{
    using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){var bytes=new UTF8Encoding(false).GetBytes(content);f.Write(bytes,0,bytes.Length);f.Flush(true);}
    if(!File.Exists(path))File.Move(tmp,path);else File.Replace(tmp,path,i<3?path+".bak":null);return;
   }catch(Exception e){if(i==4||!(e is IOException||e is UnauthorizedAccessException))throw;System.Threading.Thread.Sleep(40*(i+1));}
  }
  bool storageRetry;DateTime storageNext;
  void StorageFailure(Exception e){if(!storageFault)storageRetry=true;storageFault=true;storageNext=DateTime.UtcNow.AddSeconds(20);storageIssue="Persistencia falhou: "+e.Message;if(autoPaper!=null)autoPaper.Checked=false;Log(storageIssue+(storageRetry?" Nova tentativa em 20s.":""));DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Armazenamento",e.GetType().Name,"");}
  // A write failure (full or locked disk) is retried from memory, so exits resume without restarting. A file that failed to load is never overwritten.
  void RetryStorage(){
   if(!storageFault||!storageRetry||closing||DateTime.UtcNow<storageNext)return;
   storageFault=false;SaveAll();if(storageFault)return;
   storageRetry=false;storageIssue=null;Log("Armazenamento recuperado. Saidas retomadas; compras continuam pausadas ate voce reiniciar o Auto Paper.");UpdateAgent();
  }
  void Guard(string what,Action action){try{action();}catch(Exception e){Log(what+": falha isolada, demais carteiras seguem. "+e.Message);Crash(what,e);}}
  // Type and method names only: messages may contain local paths and this log is exported.
  internal static void Crash(string origin,Exception e){
   DiagnosticsLog.Write("falhas","origem,tipo,detalhe",origin,e.GetType().Name,new StackTrace(e,false).ToString());DiagnosticsLog.Flush();
  }
  string ArchivePath(string name){return name==PortfolioRules.Shared?Path.Combine(folder,"observacoes-v59","carteira-unica"):PaperProfile.Find(name)!=null?Path.Combine(folder,"observacoes-v55","perfil-"+Array.IndexOf(ProfileNames,name)):Path.Combine(folder,"observacoes-v54",name=="Legado/manual"?"manual":"estrategia-"+Array.IndexOf(StrategyNames,name));}
  string LimitsPath(){return Path.Combine(folder,"profile-limits-v59.json");}
  void LoadProfileLimits(){try{var v=Recover(LimitsPath(),"Limites por perfil",x=>{var y=js.Deserialize<ProfileSettings>(x);if(y==null||!y.Valid())throw new Exception("Limites invalidos");return y;});if(v!=null)limits=v;}catch(Exception e){storageFault=true;storageIssue="Limites por perfil ilegíveis; arquivo preservado: "+e.Message;}}
  int MaxPositions(string name){return name==PortfolioRules.Shared?limits.SharedMax:limits.Profiles.ContainsKey(name??"")?limits.Profiles[name].MaxPositions:(int)autoMax.Value;}
  string ChosenMode(){return strategyMode==null?PortfolioRules.Lab:Convert.ToString(strategyMode.SelectedItem);}
  string[] ActiveBookNames(){return PortfolioRules.Active(ChosenMode());}
  string BookName(){return books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key;}
  void RefreshProfileLimits(){if(profileLimitsLabel!=null)profileLimitsLabel.Text=string.Join("  |  ",PaperProfile.All.Select(p=>p.Short+": MC "+USD(limits.Profiles[p.Name].MinMC)+"–"+USD(limits.Profiles[p.Name].MaxMC)+" · "+limits.Profiles[p.Name].MaxPositions+" pos."))+" | unica: "+limits.SharedMax;}
  Dictionary<string,int> durations=StrategyNames.ToDictionary(k=>k,k=>120);
  string DurationPath(){return Path.Combine(folder,"prazos-v60.json");}
  int DurationFor(string setup){int m;return setup!=null&&durations.TryGetValue(setup,out m)?StudyRules.Duration(m):120;}
  void LoadDurations(){try{var d=Recover(DurationPath(),"Prazos por setup",x=>{var y=js.Deserialize<Dictionary<string,int>>(x);
   if(y==null||StrategyNames.Any(k=>!y.ContainsKey(k)||StudyRules.Duration(y[k])!=y[k]))throw new Exception("Valores fora do intervalo");return y;});
   if(d!=null)durations=d;}catch(Exception e){storageFault=true;storageIssue="Prazos ilegíveis, arquivo preservado. "+e.Message;}}
  void EditDurations(){
   using(var dlg=new Form{Text="Prazos por setup • paper",ClientSize=new Size(450,305),BackColor=Bg,ForeColor=TextColor,Font=Font,StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.Dpi}){
    var inputs=new Dictionary<string,NumericUpDown>();int y=54;
    dlg.Controls.Add(new Label{Text="Minutos até a saída por tempo (1 a 1440). Só novas entradas.",Left=14,Top=12,Width=420,Height=40});
    foreach(var key in StrategyNames){var field=N(DurationFor(key),1440,1,0);field.Location=new Point(295,y);inputs[key]=field;
     dlg.Controls.Add(new Label{Text=key,Left=16,Top=y+4,AutoSize=true});dlg.Controls.Add(field);y+=42;}
    var save=B("Salvar e pausar Auto Paper",delegate{
     try{var next=inputs.ToDictionary(k=>k.Key,k=>(int)k.Value.Value);Atomic(DurationPath(),js.Serialize(next));autoPaper.Checked=false;CancelQueues("Alteração de prazos");durations=next;CaptureConfiguration();dlg.Close();}
     catch(Exception e){MessageBox.Show(dlg,e.Message);}},true);save.Location=new Point(16,y+8);dlg.Controls.Add(save);dlg.ShowDialog(this);
   }
  }
  void ConfigureProfiles(){
   using(var f=new Form{Text="Limites por perfil • apenas paper",Width=1000,Height=370,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=TextColor,Font=Font,MinimumSize=new Size(850,320)}){
    var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=6,RowCount=6,Padding=new Padding(12)};for(int i=0;i<6;i++)panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,i==0?20:16));for(int i=0;i<6;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    string[] heads={"Perfil","MC mín. USD","MC máx. USD","Idade mín. (min)","Idade máx. (min)","Posições máx."};for(int i=0;i<heads.Length;i++)panel.Controls.Add(L(heads[i],9),i,0);
    var rows=new Dictionary<string,NumericUpDown[]>();int r=1;foreach(var p in PaperProfile.All){var q=limits.Profiles[p.Name];panel.Controls.Add(L(p.Name),0,r);var ns=new[]{N((decimal)q.MinMC,1000000000,0,0),N((decimal)q.MaxMC,1000000000,1,0),N((decimal)q.MinAge,5256000,0,0),N((decimal)q.MaxAge,5256000,1,0),N(q.MaxPositions,20,1,0)};foreach(var n in ns){n.Width=120;n.Dock=DockStyle.Fill;}rows[p.Name]=ns;for(int j=0;j<ns.Length;j++)panel.Controls.Add(ns[j],j+1,r);r++;}
    var shared=N(limits.SharedMax,20,1,0);panel.Controls.Add(L("Carteira única: max."),0,4);panel.Controls.Add(shared,1,4);var warning=L("Idade = idade do pool reportada pela fonte. MC/idade desconhecidos bloqueiam novas entradas. Limites são hipóteses de teste.",9);panel.Controls.Add(warning,0,5);panel.SetColumnSpan(warning,6);
    var save=B("Salvar e pausar",delegate{var next=new ProfileSettings{SharedMax=(int)shared.Value};foreach(var x in rows){var a=x.Value;next.Profiles[x.Key]=new ProfileLimits{MinMC=(double)a[0].Value,MaxMC=(double)a[1].Value,MinAge=(double)a[2].Value,MaxAge=(double)a[3].Value,MaxPositions=(int)a[4].Value};}if(!next.Valid()){MessageBox.Show(f,"Revise os limites mínimos e máximos.");return;}try{Atomic(LimitsPath(),js.Serialize(next));autoPaper.Checked=false;CancelQueues("Configuracao de perfis alterada");limits=next;RefreshProfileLimits();CaptureConfiguration();RenderFunnel();f.DialogResult=DialogResult.OK;}catch(Exception e){StorageFailure(e);MessageBox.Show(f,e.Message);}},true);
    f.Controls.Add(panel);f.Controls.Add(Flow(save,B("Cancelar",delegate{f.Close();})));f.ShowDialog(this);
   }
  }
  void SaveBook(){if(storageFault||book==null)return;try{var match=books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book));if(match.Key!=null){
   var now=DateTime.UtcNow;DateTime last;if(!archiveAttempts.TryGetValue(match.Key,out last)||now-last>=TimeSpan.FromMinutes(10)){
    archiveAttempts[match.Key]=now;
    // Rows stay in the book until archived, so a failing archive costs space, not data, and never blocks positions.
    try{ObservationArchive.MoveFinished(ArchivePath(match.Key),book.Observations,now);}catch(Exception e){Log("Arquivo de observacoes de "+match.Key+": nova tentativa em 10 min. "+e.Message);Crash("Arquivo de observacoes",e);}
   }
   book.Revision=Math.Max(book.Revision+1,now.Ticks);Atomic(BookPath(match.Key),js.Serialize(book));DailyCopy(match.Key);
  }}catch(Exception e){StorageFailure(e);}}
  void SaveAll(){if(storageFault)return;var old=book;try{foreach(var b in books.Values){book=b;SaveBook();}}finally{book=old;}}
  string FramesPath(){return Path.Combine(folder,"replay-v70.ndjson");}
  // The replay file is research data. Its failures show up on the replay tab and never block positions.
  string replayIssue;bool replayBreak;DateTime replayRetry;
  void LoadFrames(){
   try{
    if(!File.Exists(FramesPath()))return;int bad=0;
    foreach(var line in File.ReadLines(FramesPath())){if(string.IsNullOrWhiteSpace(line))continue;MarketFrame frame=null;try{frame=js.Deserialize<MarketFrame>(line);}catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}
     if(frame==null||frame.Rows==null||frame.Rows.Any(x=>x==null||string.IsNullOrEmpty(x.Address)||x.Eligible==null)){bad++;continue;}frames.Add(frame);framesOnDisk++;if(framesOnDisk%1000==0)TrimFrames(frames);}
    TrimFrames(frames);if(bad==0)return;
    string kept=FramesPath()+".corrompido";if(File.Exists(kept))File.Delete(kept);File.Move(FramesPath(),kept);RewriteFrames();recoveries.Add("Replay: "+bad+" captura(s) ilegivel(is) ignorada(s). Original guardado em "+Path.GetFileName(kept)+".");
   }catch(Exception e){ReplayFailure(e);}
  }
  void RewriteFrames(){string path=FramesPath(),tmp=path+".tmp";using(var writer=new StreamWriter(tmp,false,new UTF8Encoding(false)))foreach(var x in frames)writer.WriteLine(js.Serialize(x));if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);framesOnDisk=frames.Count;}
  void ReplayFailure(Exception e){replayIssue="Arquivo do replay indisponivel: "+e.Message;replayBreak=true;replayRetry=DateTime.UtcNow.AddMinutes(1);Log(replayIssue+" Posicoes nao afetadas.");Crash("Replay",e);}
  void SaveFrame(MarketFrame frame){
   if(DateTime.UtcNow<replayRetry)return;
   try{Directory.CreateDirectory(folder);File.AppendAllText(FramesPath(),(replayBreak?Environment.NewLine:"")+js.Serialize(frame)+Environment.NewLine,new UTF8Encoding(false));framesOnDisk++;replayBreak=false;replayIssue=null;
    if(framesOnDisk>frames.Count+2500)RewriteFrames();
   }catch(Exception e){ReplayFailure(e);}
  }
  void InBook(string name,Action action){Book old=book;string mode=overrideMode;PendingPaper oldPending=pending;try{book=books[name];overrideMode=name;PendingPaper p;pending=queues.TryGetValue(name,out p)?p:null;action();if(pending!=null&&!storageFault&&autoPaper.Checked)queues[name]=pending;else queues.Remove(name);}finally{book=old;overrideMode=mode;pending=oldPending;}}
  bool Held(string address){return books.Values.Any(b=>b.Positions.Any(p=>p.Address==address));}
 }
}
