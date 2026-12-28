using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The identity of the part of the permanent history that one export delivered: which events were asked for, which were missing and the content of every row.
 // It is read from the finished table, after the cleaning, so it speaks of what is in the ZIP and not of what should be there.
 public sealed class HistorySeal {
  public int Rows;public long After,Upto;public List<long[]> Asked=new List<long[]>(),Missing=new List<long[]>();public string Sha="";
  static string Ranges(IEnumerable<long[]> all){return string.Join(",",all.Select(x=>x[0].ToString(CultureInfo.InvariantCulture)+"-"+x[1].ToString(CultureInfo.InvariantCulture)));}
  // after and again = where the export before it stopped and what that one could not read. A complete package has older rows too: they are not part of this period.
  public static HistorySeal Of(string path,long after,long upto,List<long[]> again){
   var want=(again??new List<long[]>()).Where(x=>x[0]<=after).Select(x=>new[]{x[0],Math.Min(x[1],after)}).OrderBy(x=>x[0]).ToList();if(upto>after)want.Add(new[]{after+1,upto});var s=new HistorySeal{After=after,Upto=upto,Asked=want};var got=new List<long[]>();long last=0;bool head=true;
   using(var sha=System.Security.Cryptography.SHA256.Create()){
    using(var o=new StreamWriter(new System.Security.Cryptography.CryptoStream(Stream.Null,sha,System.Security.Cryptography.CryptoStreamMode.Write),new UTF8Encoding(false)))using(var r=new StreamReader(path,Encoding.UTF8)){
     // Every cell goes with its length, so two different rows never give the same text.
     Action<string[]> put=row=>{foreach(var c in row){o.Write(c.Length.ToString(CultureInfo.InvariantCulture));o.Write(':');o.Write(c);}o.Write('\n');};o.Write("historico-v1 "+after.ToString(CultureInfo.InvariantCulture)+" "+upto.ToString(CultureInfo.InvariantCulture)+" "+Ranges(want)+"\n");
     foreach(var row in CsvFile.Rows(r)){
      if(head){head=false;if(string.Join(",",row)!=HistoryStore.Header)throw new InvalidDataException("cabeçalho do histórico");put(row);continue;}
      long n;if(!long.TryParse(row[0],NumberStyles.None,CultureInfo.InvariantCulture,out n)||n<=last)throw new InvalidDataException("sequência do histórico");last=n;if(!want.Any(x=>n>=x[0]&&n<=x[1]))continue;
      if(got.Count>0&&got[got.Count-1][1]+1==n)got[got.Count-1][1]=n;else got.Add(new[]{n,n});put(row);s.Rows++;
     }
     if(head)throw new InvalidDataException("tabela vazia");s.Missing=HistoryStore.Holes(want,got);o.Write("ausentes "+Ranges(s.Missing));
    }
    s.Sha=string.Concat(sha.Hash.Select(b=>b.ToString("x2")));
   }return s;
  }
 }
 // The permanent history at the moment of an export. Taken on the screen thread in the same step as the wallets and the logs, and read later.
 public sealed class HistoryCut {
  public HistoryStore Store;public HistoryStore.Cut Cut;public RunContext Now=new RunContext();public CohortTime[] Cohorts=new CohortTime[0];public string Verdict="",Observation="";public double? Behind;public string Omitted;
  // A history that cannot be read never stops an export. The package says that this part is missing.
  // Delivered = the table is written and was read back. Until then nothing of the history counts as exported.
  public bool Asked,Delivered;public readonly List<long[]> Missing=new List<long[]>();internal static Func<bool> Broken; // only the tests set it: the table cannot be written
  static string Numbers(IEnumerable<long[]> all){return string.Join(", ",all.Take(20).Select(x=>x[0]==x[1]?"nº "+x[0]:"nº "+x[0]+" a "+x[1]))+(all.Count()>20?" e outros":"");}
  public void Write(string stage,DeltaPoint from){
   Asked=true;long after=from==null?0:from.HistorySeq;
   if(Store==null){File.WriteAllText(Path.Combine(stage,"historico-ausente.txt"),"O histórico permanente não estava disponível nesta exportação.",new UTF8Encoding(true));return;}
   string path=Path.Combine(stage,"historico.csv");try{
    if(Broken!=null&&Broken())throw new IOException("teste");int n=Store.Csv(path,Cut,after,DateTime.MaxValue,from==null?null:from.HistoryMissing,Missing);using(var r=new StreamReader(path,Encoding.UTF8))if(CsvFile.Rows(r).Count()!=n+1)throw new IOException("tabela incompleta");
    if(Missing.Count>0)File.WriteAllText(Path.Combine(stage,"historico-incompleto.txt"),"Eventos do histórico permanente que não puderam ser lidos: "+Numbers(Missing)+". O restante está em historico.csv, e a próxima exportação tenta esses de novo.",new UTF8Encoding(true));Delivered=true;
   }catch(Exception e){try{File.Delete(path);}catch(IOException){}File.WriteAllText(Path.Combine(stage,"historico-ausente.txt"),"O histórico permanente não foi lido nesta exportação ("+e.GetType().Name+").",new UTF8Encoding(true));}
  }
  public void Give(DeltaInput i){if(Store==null)return;long after=i.Base==null?0:i.Base.HistorySeq;i.History=()=>{if(!Cut.Ready())throw new IOException("histórico");i.HistorySeq=Cut.Seq;return new[]{Section(after)};};}
  // Called when the package is clean and the ZIP is not made yet. Without a seal the history does not count as delivered.
  public HistorySeal Seal;
  static bool Out(IntegrityReport check){return check.Excluded.Any(x=>x.StartsWith("historico.csv:",StringComparison.Ordinal));}
  public void Prove(string stage,DeltaPoint from,long upto,IntegrityReport check){
   Seal=null;if(!Delivered||Out(check))return;try{var s=HistorySeal.Of(Path.Combine(stage,"historico.csv"),from==null?0:from.HistorySeq,upto,from==null?null:from.HistoryMissing);if(HistoryStore.Holes(s.Missing,Missing).Count==0||upto!=Cut.Seq)Seal=s;}catch(IOException){}catch(InvalidDataException){}
  }
  static string Span(HistorySeal s){return s.Upto>s.After?"nº "+(s.After+1)+" a "+s.Upto:"nenhum evento novo";}
  // The same sentence goes to LEIA-ME.txt and to the screen.
  public string Delivery(DeltaPoint from){
   if(Seal==null)return "O histórico permanente NÃO foi entregue neste pacote. A próxima exportação leva os eventos a partir do nº "+((from==null?0:from.HistorySeq)+1)+".";
   return "Histórico permanente do período ("+Span(Seal)+"): "+Seal.Rows+" eventos em historico.csv"+(Seal.Missing.Count==0?", nenhum ausente.":". Ausentes, porque não puderam ser lidos: "+Numbers(Seal.Missing)+".")+" Identidade SHA-256: "+Seal.Sha+".";
  }
  // Is the history of the package made again the one that was delivered? Null = proven. An export without a seal cannot be proven, whatever the numbers say.
  public string Against(DeltaPoint p){
   if(p.HistorySha==null)return "o histórico permanente não pode ser comprovado, porque a exportação original é anterior a esse registro de identidade";
   if(p.HistorySha=="")return null;
   if(Seal==null)return "o histórico permanente não pôde ser entregue agora";if(Seal.Sha==p.HistorySha)return null;
   // The numbers tell what is different. When they are the same, the content is.
   var before=HistoryStore.Holes(Seal.Asked,HistoryStore.Holes(Seal.Asked,p.HistoryMissing));var lost=HistoryStore.Holes(Seal.Missing,before);var back=HistoryStore.Holes(before,Seal.Missing);var why=new List<string>();if(lost.Count>0)why.Add("eventos que faltam agora: "+Numbers(lost));if(back.Count>0)why.Add("eventos que faltavam na original e agora foram lidos: "+Numbers(back));
   return "o histórico permanente não é o mesmo da original ("+(why.Count==0?"o conteúdo de algum evento, ou o período pedido, é diferente":string.Join("; ",why))+")";
  }
  // The place of the history in the new point: only what is really inside the finished package. Without the table, the next export starts from the same event.
  public void Settle(DeltaPoint p,DeltaPoint from,IntegrityReport check){
   p.HistoryFrom=from==null?0:from.HistorySeq;if(Seal!=null&&!Out(check)){p.HistorySha=Seal.Sha;p.HistorySeq=Cut.Seq;p.HistoryMissing=Missing.Select(x=>x.ToArray()).ToList();return;}
   p.HistorySha="";p.HistorySeq=from==null?0:from.HistorySeq;p.HistoryMissing=from==null?new List<long[]>():from.HistoryMissing.Select(x=>x.ToArray()).ToList();
  }
  static string Clock(string t){return t!=null&&t.Length>=19?t.Substring(0,10)+" "+t.Substring(11,8):"ND";}
  static string Or(string v){return string.IsNullOrEmpty(v)?"desconhecido":v;}
  ReportSection Section(long after){
   var s=Events(after);if(Asked&&!Delivered)s.Note("historico.csv não pôde ser gerado neste pacote. A próxima exportação leva os eventos a partir do nº "+(after+1)+".");else if(Missing.Count>0)s.Note("Eventos que não puderam ser lidos: "+Numbers(Missing)+". A próxima exportação tenta de novo.");return s;
  }
  ReportSection Events(long after){
   var s=new ReportSection("Versão e coorte","UTC","Evento","De","Para","Efeito","Motivo");int marks=0,stops=0,resumes=0,exports=0,audits=0;VersionMark last=null;var js=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue};
   foreach(var e in Store.Read(new HistoryFilter{Types=new[]{History.Version,History.Validation,History.Export,History.Audit}},Cut)){
    if(e.Type==History.Version){var m=js.Deserialize<VersionMark>(js.Serialize(e["marca"]));if(last==null||string.CompareOrdinal(m.At,last.At)>=0)last=m;if(e.Seq>after&&marks++<12)s.Row(Clock(m.At),m.Reason,Or(m.Before.Build)+", "+Or(m.Before.Engine),Or(m.After.Build)+", "+Or(m.After.Engine),m.Impact,m.Justification+(m.Changes==""?"":" Parâmetros: "+(m.Changes.Length>200?m.Changes.Substring(0,200)+"…":m.Changes)));}
    else if(e.Seq>after){if(e.Type==History.Export)exports++;else if(e.Type==History.Audit)audits++;else if(e.Text("evento")=="interrupção")stops++;else if(e.Text("evento")=="retomada")resumes++;}
   }
   if(marks==0)s.Note("Nenhuma mudança de versão, motor ou parâmetros no período."+(last==null?"":" A última foi em "+Clock(last.At)+"."));else if(marks>12)s.Note("Mais "+(marks-12)+" em historico.csv, tipo marcador.");
   var c=Cohorts.FirstOrDefault(x=>x.Id==Now.Cohort);Func<double,string> h=v=>(v/3600).ToString("0.0",CultureInfo.InvariantCulture)+" h";s.Note("Agora: build "+Now.Build+", motor "+Now.Engine+", configuração "+Now.Config+", coorte "+Now.Cohort+".");
   if(c!=null)s.Note("Coorte desde "+Clock(c.FirstAt)+": "+h(c.CalendarSeconds)+" de calendário, "+h(c.UpSeconds)+" com o programa aberto, "+h(c.ValidSeconds)+" de observação válida, "+h(c.NoDataSeconds)+" sem dados. Builds "+string.Join(", ",c.Builds)+", "+c.Sessions+" sessões, "+c.Interruptions+" interrupções e "+c.Resumes+" retomadas.");
   s.Note(Observation);s.Note("Cobertura dos registros detalhados: "+(Omitted==null?"sem medida, nenhuma hora fechada ainda.":Omitted==""?"nenhuma omissão nas horas medidas.":"INCOMPLETA. "+Omitted+"."));s.Note(Verdict+" No período: "+stops+" interrupções, "+resumes+" retomadas, "+exports+" exportações e "+audits+" auditorias registradas.");s.Note("Relógio do computador contra os servidores: "+(Behind.HasValue?Math.Abs(Behind.Value).ToString("0",CultureInfo.InvariantCulture)+" s "+(Behind>0?"atrasado":"adiantado"):"sem medida")+".");return s;
  }
 }

 public partial class MainForm {
  // Everything already done goes into the queue first, so the cut has every trade that the wallets of the same package have.
  HistoryCut CutHistory(){var c=new HistoryCut();Guard("Histórico permanente",()=>{if(journal==null)return;HistoryTrades();c.Now=journal.Now;c.Cohorts=CohortCopies();c.Verdict=stability.Verdict;c.Behind=WorldClock.Behind();c.Observation=stability.Observation;c.Omitted=DetailGaps();c.Cut=journal.Store.Mark();c.Store=journal.Store;});return c;}

  // ---- Audits. Only the person says that an export was analysed.
  internal bool RegisterAudit(int number,string note){
   LoadNews();var p=news.Points.FirstOrDefault(x=>x.Seq==number);if(p==null)return false;string text=Secrets.Clean(note??"");if(text.Length>300)text=text.Substring(0,300);
   var js=NewsJs();var a=new AuditMark{At=History.Text(DateTime.UtcNow),Note=text,Point=js.Deserialize<DeltaPoint>(js.Serialize(p))};news.Audits.Add(a);AuditMark out_=null;if(news.Audits.Count>DeltaState.KeepAudits){out_=news.Audits[0];news.Audits.RemoveAt(0);}
   try{Atomic(NewsPath(),js.Serialize(news));}catch(Exception){news.Audits.Remove(a);if(out_!=null)news.Audits.Insert(0,out_);throw;}
   HistoryNote(History.Audit,"exportacao",p.Seq,"corte",p.Id,"exportada_em",p.At,"ate_seq",p.HistorySeq,"nota",text);if(!closing)FillNews();return true;
  }
  void AskAudit(){
   try{LoadNews();}catch(Exception e){NewsFault(e);return;}if(news.Points.Count==0){Say("Ainda não há exportação para marcar. Exporte um diagnóstico, analise e depois registre a auditoria.","Registrar auditoria");return;}
   using(var d=new Dialog("Registrar auditoria concluída",460,100)){
    var pick=Choice(news.Points.AsEnumerable().Reverse().Select(p=>(object)("Exportação nº "+p.Seq+", "+History.Time(p.At).ToLocalTime().ToString("dd/MM HH:mm")+", "+p.Kind)).ToArray());pick.SelectedIndex=0;var note=new TextField(420);
    var text=new Label{Text="Marque a exportação que foi analisada. As próximas comparações \"desde a última auditoria\" começam nela. Exportar não registra auditoria.",ForeColor=Theme.Text2,Font=Theme.Ui(12.5)};var label=new Label{Text="Observação (opcional)",ForeColor=Theme.Text3,Font=Theme.Ui(12)};
    int y=Theme.S(64),x=Theme.S(20),w=d.ClientSize.Width-Theme.S(40);text.SetBounds(x,y,w,Theme.S(58));var box=new Picker(pick,420,"");box.Location=new Point(x,y+Theme.S(64));label.SetBounds(x,y+Theme.S(108),w,Theme.S(20));note.Location=new Point(x,y+Theme.S(130));
    var ok=B("Registrar auditoria",()=>{d.DialogResult=DialogResult.OK;d.Close();},Tone.Primary,"check");ok.Location=new Point(x,y+Theme.S(174));d.Controls.AddRange(new Control[]{text,box,label,note,ok});d.ClientSize=new Size(d.ClientSize.Width,y+Theme.S(224));
    if(d.ShowDialog(this)!=DialogResult.OK)return;int n=news.Points[news.Points.Count-1-pick.SelectedIndex].Seq;try{if(RegisterAudit(n,note.Text))Notify("Auditoria da exportação nº "+n+" registrada.","check",Theme.Green,false);}catch(Exception e){Say("A auditoria não foi gravada: "+e.GetType().Name+". Nada mudou.","Registrar auditoria");}
   }
  }

  // ---- The same export again: the lines between the point before it and its own point. The logs only grow, so the result can be proven equal by its identity.
  // Two identities, both needed: the one of the cut for the logs, and the seal for the permanent history. The conclusion is written after the cleaning, and is the same in LEIA-ME.txt and on the screen.
  internal string redoVerdict;
  internal async Task<string> RedoTo(int number,string path){
   LoadNews();var p=news.Points.FirstOrDefault(x=>x.Seq==number);if(p==null)return "Esta exportação não está mais na lista.";redoVerdict=null;var from=news.Points.Concat(news.Audits.Select(a=>a.Point)).Where(x=>x.Id==p.Previous).OrderByDescending(x=>x.HistorySeq==p.HistoryFrom).FirstOrDefault();if(from==null&&p.Previous!="")return "O corte anterior a esta exportação já saiu da lista, então ela não pode ser refeita.";
   string tmpRoot=Path.Combine(Path.GetTempPath(),"bnb-diagnostic-"+Guid.NewGuid().ToString("N")),stage=Path.Combine(tmpRoot,"snapshot"),tempZip=path+".tmp-"+Guid.NewGuid().ToString("N")+".zip";NewsBusy(true);
   try{
    Directory.CreateDirectory(stage);DiagnosticsLog.Flush();string root=DiagnosticsLog.Root;var past=CutHistory();DeltaResult r=null;string wrong=null;var trades=AllTradeRows(History.Time(p.At));
    await Task.Run(()=>{
     var size=p.Files.Where(f=>!f.Missing).ToDictionary(f=>f.Name,f=>f.Length);var files=LogFileRef.In(root).Where(f=>size.ContainsKey(f.Name)).ToArray();foreach(var f in files){f.Measure();if(f.Length<size[f.Name])throw new InvalidDataException("registro menor do que na exportação original");f.Length=size[f.Name];}
     // Exports that did not carry the permanent history go out without it.
     var input=new DeltaInput{Files=files,Base=from,At=History.Time(p.At),Session=p.Session,Build=p.Build,Engine=past.Now.Engine,Kind="refeita, nº "+p.Seq,Seq=p.Seq,RawTo=Path.Combine(stage,"novos"),HistorySeq=p.HistorySeq};
     if(past.Store!=null&&p.HistorySeq>0&&p.HistorySha!=""){past.Cut.Ready();past.Cut.Seq=Math.Min(past.Cut.Seq,p.HistorySeq);past.Write(stage,from);}
     File.WriteAllText(Path.Combine(stage,"operacoes.csv"),trades,new UTF8Encoding(true));r=DeltaReader.Run(input);WriteNews(r,stage);
     ExportCleaner.Finish(stage,p.Session,tempZip,check=>{
      past.Prove(stage,from,p.HistorySeq,check);var why=new List<string>();if(r.Point.Id!=p.Id)why.Add("a identidade dos registros não é a original ("+p.Id+"), veja os problemas em RESUMO.txt");string lost=LeftOut(check);if(lost!=null)why.Add("parte do pacote ficou fora do ZIP: "+lost);string history=past.Against(p);if(history!=null)why.Add((why.Count==0?"os registros são os mesmos, mas ":"")+history);
      wrong=why.Count==0?null:"Equivalência com a exportação original NÃO comprovada: "+string.Join("; ",why)+".";
      redoVerdict=wrong??"Conferida: os registros são os mesmos da exportação original, pela identidade do corte "+p.Id+(p.HistorySha==""?". A original não levou o histórico permanente, e este pacote também não.":". O histórico permanente também é o mesmo, pela identidade "+p.HistorySha+".");
      File.WriteAllText(Path.Combine(stage,"LEIA-ME.txt"),"Exportação nº "+p.Seq+" refeita, build "+BuildNumber+" | paper only\r\nInstante original UTC: "+p.At+"\r\n"+redoVerdict+"\r\n"+(p.HistorySha==""?"":past.Delivery(from).Replace(" A próxima exportação leva os eventos a partir do nº "+((from==null?0:from.HistorySeq)+1)+".","")+"\r\n")+"operacoes.csv é refeito a partir das carteiras de agora e não entra nesta conferência. A lista de pontos de corte não mudou. Posições e telas do momento original não são refeitas.\r\n",new UTF8Encoding(true));
     });Deliver(tempZip,path);
    });
    return wrong==null?null:"O pacote foi salvo. "+wrong;
   }finally{try{if(Directory.Exists(tmpRoot))Directory.Delete(tmpRoot,true);if(File.Exists(tempZip))File.Delete(tempZip);}catch{}NewsBusy(false);}
  }
  string AllTradeRows(DateTime until){string f=Path.GetTempFileName();try{WriteAllTrades(f,true);var limit=until.AddSeconds(1);return string.Concat(File.ReadAllLines(f).Where((x,i)=>i==0||History.Time(DeltaReader.Split(x)[2])<limit).Select(x=>x+"\r\n"));}finally{File.Delete(f);}}
  async Task Redo(int number){
   if(exporting)return;string path;using(var d=new SaveFileDialog{Filter="ZIP|*.zip",FileName="bnb-exportacao-"+number+"-refeita.zip"}){if(d.ShowDialog()!=DialogResult.OK)return;path=d.FileName;}
   try{string issue=await RedoTo(number,path);if(!closing)Say(issue??"Exportação nº "+number+" refeita. "+redoVerdict,"Refazer exportação");}catch(Exception e){if(!closing)Say("Não foi possível refazer a exportação: "+e.GetType().Name+". Nada mudou.","Refazer exportação");Log("Refazer exportação: "+e.Message);}
  }
  async Task SaveSummary(){
   if(exporting)return;string path;using(var d=new SaveFileDialog{Filter="Texto|*.txt",FileName="bnb-resumo-"+BuildNumber+"-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".txt"}){if(d.ShowDialog()!=DialogResult.OK)return;path=d.FileName;}
   try{File.WriteAllText(path,await NewsText(),new UTF8Encoding(true));if(!closing)Notify("Resumo salvo. O ponto de corte não mudou.","check",Theme.Green,false);}catch(Exception e){if(!closing)Say("Não foi possível salvar o resumo: "+e.GetType().Name+".","Novidades do diagnóstico");}
  }
  void ExportMenu(Control at){
   try{LoadNews();}catch(Exception e){NewsFault(e);return;}var items=new List<ToolStripItem>{Ui.Item("Salvar só o resumo (.txt)",async delegate{await SaveSummary();}),Ui.Item("Registrar auditoria concluída",AskAudit)};
   if(news.Audits.Count>0)items.Add(Ui.Item("Exportar desde a última auditoria",async delegate{newsFrom.SelectedIndex=news.Points.Count==0?1:news.Points.Count;await ExportNews();}));
   if(news.Points.Count>0)items.Add(Ui.Line());foreach(var p in news.Points.AsEnumerable().Reverse().Take(6)){int n=p.Seq;items.Add(Ui.Item("Refazer a nº "+n+", "+History.Time(p.At).ToLocalTime().ToString("dd/MM HH:mm"),async delegate{await Redo(n);}));}Ui.Drop(at,Ui.Menu(items.ToArray()),at.ClientRectangle);
  }
 }
}
