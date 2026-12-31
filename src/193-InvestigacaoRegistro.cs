using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One line of the index of investigated operations. The numbers of the "what if" page are never here, nor in any other record.
 public sealed class CaseRow {public string Id,Wallet,Symbol,Verdict,Rule,Cause,Version;public DateTime Opened,Closed;public double? Net,PriceEffect,Costs,Reaction,Returned,LastCalm,Beyond,LongestGap,GapTotal;public int Gaps,Missing,Late;public bool Logs;}
 // The operations that ended, kept apart from the session logs. The logs have a limit and one day are gone; a finished investigation stays.
 public sealed class CaseArchive {
  public const long Limit=100L<<20;readonly string folder;readonly object gate=new object();readonly Dictionary<string,CaseRow> rows=new Dictionary<string,CaseRow>(StringComparer.Ordinal);long size;internal long Cap=Limit;public int Damaged; // Cap: smaller only in the tests
  public string Issue{get{return Full?"O limite de 100 MB foi atingido. As novas operações não estão sendo guardadas, e nada foi apagado.":null;}}
  static JavaScriptSerializer Js(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=64};}
  public CaseArchive(string path){
   folder=path;Directory.CreateDirectory(folder);foreach(var f in new DirectoryInfo(folder).GetFiles("*",SearchOption.AllDirectories))size+=f.Length;
   if(File.Exists(IndexPath))foreach(var line in File.ReadLines(IndexPath)){if(line.Length==0)continue;CaseRow r=null;try{r=Js().Deserialize<CaseRow>(line);}catch(ArgumentException){}catch(InvalidOperationException){}if(r==null||string.IsNullOrEmpty(r.Id))Damaged++;else rows[r.Id]=r;}
  }
  string IndexPath{get{return Path.Combine(folder,"indice.ndjson");}}
  // The id is a number made by the program. An older one has other characters and becomes a hash.
  static string File_(string id){return System.Text.RegularExpressions.Regex.IsMatch(id,"^[0-9a-f]{32}$")?id:History.Hash(id);}
  string Data(string id){return Path.Combine(folder,"casos",File_(id)+".json.gz");}string Note(string id){return Path.Combine(folder,"relatorios",File_(id)+".txt");}
  public CaseRow[] Rows{get{lock(gate)return rows.Values.OrderByDescending(r=>r.Closed).ToArray();}}
  public bool Has(string id){lock(gate)return rows.ContainsKey(id);}
  public long Size{get{lock(gate)return size;}} public bool Full{get{return Size>=Cap;}}
  public static CaseRow Row(OperationCase c){
   var b=CaseAnalysis.Reconcile(c);var r=CaseAnalysis.React(c);var cause=CaseAnalysis.Causes(c).FirstOrDefault(f=>f.Key!="gatilho"&&f.Key!="preco"&&f.Nature==Basis.Fact);
   return new CaseRow{Id=c.Id,Wallet=c.Wallet,Symbol=c.Symbol,Opened=c.Opened,Closed=c.Closed,Verdict=b.Verdict,Rule=MainForm.ExitGroup(c.ExitReason),Cause=cause==null?null:cause.Name,Version=OperationCase.Version,Net=b.Net,PriceEffect=b.PriceEffect,Costs=b.Costs,Reaction=r.FromContent,Returned=r.Returned,LastCalm=r.FromReading,Beyond=r.Beyond,LongestGap=r.LongestGap,GapTotal=r.GapTotal,Gaps=r.Gaps,Missing=c.Missing.Count,Late=c.Events.Count(e=>e.Late>=60),Logs=c.Logs};
  }
  // The data first and the index last: a program that stops in the middle only does the same operation again.
  public CaseRow Keep(OperationCase c){
   if(Full)return null;
   var row=Row(c);var text=new UTF8Encoding(false).GetBytes(Js().Serialize(c));byte[] data;using(var m=new MemoryStream()){using(var z=new GZipStream(m,CompressionMode.Compress,true))z.Write(text,0,text.Length);data=m.ToArray();}
   var note=new UTF8Encoding(true).GetPreamble().Concat(new UTF8Encoding(false).GetBytes(CaseDocument.Text(c,false))).ToArray();var line=new UTF8Encoding(false).GetBytes("\n"+Js().Serialize(row)+"\n");
   Put(Data(c.Id),data);Put(Note(c.Id),note);using(var f=new FileStream(IndexPath,FileMode.Append,FileAccess.Write,FileShare.Read)){f.Write(line,0,line.Length);f.Flush(true);}lock(gate){size+=data.Length+note.Length+line.Length;rows[row.Id]=row;}return row;
  }
  static void Put(string path,byte[] data){Directory.CreateDirectory(Path.GetDirectoryName(path));string tmp=path+".tmp";File.WriteAllBytes(tmp,data);if(File.Exists(path))File.Delete(path);File.Move(tmp,path);}
  public OperationCase Open(string id){
   if(id==null||!Has(id))return null;try{using(var r=new StreamReader(new GZipStream(File.OpenRead(Data(id)),CompressionMode.Decompress),Encoding.UTF8))return Utc(Js().Deserialize<OperationCase>(r.ReadToEnd()));}catch(IOException){return null;}catch(InvalidDataException){return null;}catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
  }
  static OperationCase Utc(OperationCase c){return c!=null&&c.Id!=null&&c.Cash!=null&&c.Events!=null?c:null;} // the serializer writes and reads every hour in UTC
  // The texts of the newest operations and the whole index, for the complete diagnosis.
  public void Export(string to,int newest){
   var all=Rows;if(all.Length==0)return;Directory.CreateDirectory(to);File.WriteAllText(Path.Combine(to,"investigacoes.csv"),Header+"\r\n"+string.Concat(all.Select(r=>string.Join(",",Cells(r).Select(DiagnosticsLog.Cell))+"\r\n")),new UTF8Encoding(true));
   foreach(var r in all.Take(newest)){string f=Note(r.Id);if(File.Exists(f))File.Copy(f,Path.Combine(to,Path.GetFileName(f)),true);}
  }
  public const string Header="id_posicao,carteira,token,abertura_utc,encerramento_utc,reconciliacao,regra_saida,causa_comprovada,resultado_usd,efeito_preco_usd,custos_usd,reacao_s,conteudo_repetido_s,desde_ultima_leitura_s,alem_do_stop_pp,intervalos_sem_preco,maior_intervalo_s,tempo_sem_preco_s,fatos_atrasados,itens_indisponiveis,com_registros,versao";
  public static object[] Cells(CaseRow r){return new object[]{r.Id,r.Wallet,r.Symbol,r.Opened,r.Closed,r.Verdict,r.Rule,r.Cause,r.Net,r.PriceEffect,r.Costs,r.Reaction,r.Returned,r.LastCalm,r.Beyond,r.Gaps,r.LongestGap,r.GapTotal,r.Late,r.Missing,r.Logs,r.Version};}
 }

 public partial class MainForm {
  // ---- What an investigation needs from the program, copied in the thread of the window
  internal CaseInput CaseOf(string wallet,LedgerPosition p){
   Book b=books[wallet];double start=InitialCash(wallet),cash=start+(b.Legacy==null?0:b.Legacy.Cash);var x=new CaseInput{Wallet=wallet,Position=p,Issue=BookIssue(b,start)};
   foreach(var t in b.History){x.Before[t]=cash;cash+=t.Side==Ledger.Purchase?-t.Amount:t.Amount;}
   if(p.Live!=null){if(p.Live.Facts!=null)x.Facts=js.Deserialize<EntryFacts>(js.Serialize(p.Live.Facts));x.MaxMinutes=StudyRules.Duration(p.Live.MaxMinutes);}
   else if(!string.IsNullOrEmpty(p.Address)){string id=p.Trades.Select(t=>t.PositionId).FirstOrDefault(i=>!string.IsNullOrEmpty(i));
    var s=sheets.LastOrDefault(y=>y.Wallet==wallet&&(id!=null?y.Id==id:string.Equals(y.Address,p.Address,StringComparison.OrdinalIgnoreCase)&&Math.Abs((y.Closed.ToUniversalTime()-p.Closed).TotalSeconds)<5));
    if(s==null){var sale=p.Trades.LastOrDefault(t=>t.OutcomePnl.HasValue);if(sale!=null)s=Rebuild(wallet,sale,p.Trades.FirstOrDefault(t=>t.Side==Ledger.Purchase));}if(s!=null)x.Sheet=js.Deserialize<TradeSheet>(js.Serialize(s));}
   return x;
  }
  // The logs, and when they are gone, what was kept.
  OperationCase ReadCase(CaseInput x){
   var root=DiagnosticsLog.Root;OperationCase c=CaseReader.Read(x,root==null?null:LogFileRef.In(root));if(c.Logs||!c.Done||caseStore==null)return c;var old=caseStore.Open(c.Id);if(old==null)return c;old.Sheet=c.Sheet??old.Sheet;return old;
  }
  internal LedgerPosition CasePosition(string wallet,Trade t){return Ledger.Build(books[wallet]).FirstOrDefault(p=>p.Trades.Contains(t));}

  // ---- Recording, only with the switch "casos" on. One operation at a time, in the background, after its last quote of 60 min.
  CaseArchive caseStore;Task caseWork;DateTime caseLook=DateTime.MinValue;string caseFault;readonly List<KeyValuePair<DateTime,Moment>> caseEntries=new List<KeyValuePair<DateTime,Moment>>();
  partial void CaseStart(){
   caseStore=new CaseArchive(StudyFolder("operacoes"));
   Moments.Listen("operações",m=>{if(m.Kind!=MomentKind.Entry||!Studies.On(StudiesP1.Cases)||!PublicApi.IsAddress(m.Address))return;lock(caseEntries)if(caseEntries.Count<50)caseEntries.Add(new KeyValuePair<DateTime,Moment>(m.At,m));});
  }
  partial void CaseTick(DateTime now){
   KeyValuePair<DateTime,Moment>[] fresh;lock(caseEntries){fresh=caseEntries.ToArray();caseEntries.Clear();}
   // What the studies already knew at the purchase, even when they had learned it hours before.
   foreach(var e in fresh)foreach(var i in ReadingBoard.Before(new AssetKey(e.Value.Address,e.Value.Pair,e.Value.Dex),e.Key))DiagnosticsLog.Write("investigacao_entrada","carteira,ca,par,compra_utc,indicador,estado,valor,texto,fonte,bloco,bloco_utc,conhecido_utc,limitacao,motivo_ausencia",e.Value.Wallet,e.Value.Address,e.Value.Pair,e.Key,i.Key,i.StateName,i.Value,i.Text,i.Source,i.Block,i.BlockAt,i.KnownAt,i.Limits,i.Why);
   if(caseStore==null||!Studies.On(StudiesP1.Cases)||now-caseLook<TimeSpan.FromMinutes(1)||caseWork!=null&&!caseWork.IsCompleted)return;caseLook=now;var next=NextCase(now);if(next==null)return;var store=caseStore;string root=DiagnosticsLog.Root;
   caseWork=Task.Run(()=>{try{DiagnosticsLog.Flush();var c=CaseReader.Read(next,root==null?null:LogFileRef.In(root));var row=store.Keep(c);if(row!=null)DiagnosticsLog.Write("investigacoes",CaseArchive.Header,CaseArchive.Cells(row));caseFault=null;}catch(Exception e){caseFault=e.GetType().Name+": "+e.Message;lock(caseSkip)caseSkip.Add(next.Position.Key);}});
  }
  readonly HashSet<string> caseSkip=new HashSet<string>(); // failed in this session: tried again in the next one
  // Two days back: enough for a night with the program closed, and never the whole history at once.
  internal CaseInput NextCase(DateTime now){
   if(caseStore.Full)return null;foreach(var b in books){var due=Ledger.Build(b.Value).FirstOrDefault(p=>p.Done&&!p.NoEntry&&!string.IsNullOrEmpty(p.Address)&&p.Closed<now.AddMinutes(-CaseReader.Tail-1)&&p.Closed>now.AddDays(-2)&&!caseStore.Has(CaseReader.IdOf(b.Key,p))&&!Skipped(p.Key));if(due!=null)return CaseOf(b.Key,due);}return null;
  }
  bool Skipped(string key){lock(caseSkip)return caseSkip.Contains(key);}
  partial void CaseClose(){Moments.Silence("operações");if(caseWork!=null)try{caseWork.Wait(2000);}catch(AggregateException){}}
  partial void CaseExport(string to){if(caseStore!=null)caseStore.Export(Path.Combine(to,"operacoes"),30);}
  internal static string CaseSummary(CaseRow[] a,bool on,string issue){
   var b=new StringBuilder(on?"Gravação ligada: cada operação encerrada é investigada uma vez, cerca de uma hora depois do fim.":"Gravação desligada. O botão Investigar do Portfólio funciona mesmo assim, com os registros que ainda existem.").Append("\r\n");if(issue!=null)b.Append("Atenção: ").Append(issue).Append("\r\n");if(a.Length==0)return b.Append("Nenhuma operação guardada.").ToString();
   Func<Func<CaseRow,double?>,string> mid=f=>{var v=a.Select(f).Where(x=>x.HasValue).Select(x=>x.Value).OrderBy(x=>x).ToArray();return v.Length==0?"sem dado":"mediana "+CaseReader.Sec(v[v.Length/2])+", maior "+CaseReader.Sec(v[v.Length-1])+", em "+v.Length+(v.Length==1?" operação":" operações");};
   b.Append("Operações guardadas: ").Append(a.Length).Append(". PnL e caixa: ").Append(string.Join(", ",a.GroupBy(r=>r.Verdict).OrderByDescending(g=>g.Count()).Select(g=>g.Key.ToLowerInvariant()+" "+g.Count()))).Append(".\r\nDo conteúdo novo até a venda: ").Append(mid(r=>r.Reaction)).Append(".\r\nMaior intervalo sem preço válido: ").Append(mid(r=>r.LongestGap)).Append(".\r\nCom perda 2 pontos ou mais além do stop: ").Append(a.Count(r=>r.Beyond>=2)).Append(" de ").Append(a.Count(r=>r.Beyond.HasValue)).Append(" saídas por stop.\r\nVendas por um conteúdo que já tinha chegado antes: ").Append(a.Count(r=>r.Returned.HasValue)).Append(".\r\nEstes números descrevem a operação do programa. Não medem rentabilidade, e carteiras diferentes podem ter comprado o mesmo token.");return b.ToString();
  }
  string CaseTrouble(){return caseStore==null?"a pasta das operações não abriu":caseStore.Issue??(caseFault==null?null:"a última investigação falhou, "+caseFault);}
  partial void CaseReport(List<StudyReport> to){if(!Studies.On(StudiesP1.Cases)&&(caseStore==null||caseStore.Rows.Length==0&&caseStore.Issue==null))return; // off and never used: nothing to report
   to.Add(new StudyReport{Front="P1-C",Title="Diagnóstico de cada operação",Text=CaseSummary(caseStore==null?new CaseRow[0]:caseStore.Rows,Studies.On(StudiesP1.Cases),CaseTrouble())});}
 }
}
