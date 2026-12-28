using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // ---- Import of records of earlier builds, from a diagnostic ZIP or from a copy of the data folder that the person chose.
 // The source is only read. The wallets, the validation and the logs in use are never written: what is new goes to a folder of its own and to the journal,
 // with the build, the engine and the origin that it had. Everything can be repeated, because each fact has its own identity.
 public sealed class ImportEntry {public string Id="",Name="",StartedAt="",EndedAt="",Backup="";public int Sessions,Files,Operations,Known,Incomplete,Conflicts;}
 public sealed class ImportList {public int Schema=1;public List<ImportEntry> Items=new List<ImportEntry>();}
 public sealed class HistoryImport:IDisposable {
  public const long MaxBytes=8L*1073741824;const long Spare=200L*1048576;
  static readonly Regex LogName=new Regex(@"(?:^|/)(?:sessoes|diagnosticos-v57)/(\d{8}-\d{6}-[0-9a-f]{8})/([a-z0-9_-]+\.csv)(\.gz)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  sealed class Item {public string Name;public long Size;public Func<Stream> Open;}
  readonly HistoryKeeper keeper;readonly string logs,stage;readonly Func<string,string> walletOf;readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
  readonly List<HistoryEvent> found=new List<HistoryEvent>(),carried=new List<HistoryEvent>();bool applied;
  public ImportEntry Entry=new ImportEntry();public bool Before;public int NewSessions,SameFiles,LongerFiles,NewOperations;public readonly List<string> Builds=new List<string>(),Problems=new List<string>();public string First="",Last="";
  HistoryImport(HistoryKeeper k,string root,Func<string,string> wallets){keeper=k;logs=root;walletOf=wallets;stage=Path.Combine(Home(k.Folder),".tmp-"+Guid.NewGuid().ToString("N").Substring(0,8));}
  static string Home(string folder){return Path.Combine(folder,"importado");}
  static string ListPath(string folder){return Path.Combine(folder,"importacoes-v1.json");}
  public static string[] Roots(string folder){return !Directory.Exists(Home(folder))?new string[0]:Directory.GetDirectories(Home(folder)).Where(d=>!Path.GetFileName(d).StartsWith(".",StringComparison.Ordinal)).Select(d=>Path.Combine(d,"sessoes")).Where(Directory.Exists).OrderBy(d=>d,StringComparer.Ordinal).ToArray();}
  public static ImportList Load(string folder){string f=ListPath(folder);if(!File.Exists(f))return new ImportList();var x=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<ImportList>(File.ReadAllText(f));if(x==null||x.Items==null)throw new InvalidDataException("lista de importações ilegível");return x;}
  static void Save(string folder,ImportList list){string f=ListPath(folder),tmp=f+".tmp";using(var s=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){var b=new UTF8Encoding(false).GetBytes(new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(list));s.Write(b,0,b.Length);s.Flush(true);}if(File.Exists(f))File.Replace(tmp,f,f+".bak");else File.Move(tmp,f);}
  // Leftovers of an attempt that did not reach the end. An import that stopped in the middle is only finished by choosing the same source again.
  public static string[] Pending(string folder){
   if(Directory.Exists(Home(folder)))foreach(var d in Directory.GetDirectories(Home(folder),".tmp-*"))try{Directory.Delete(d,true);}catch(IOException){}catch(UnauthorizedAccessException){}
   try{return Load(folder).Items.Where(i=>i.EndedAt=="").Select(i=>i.Name).ToArray();}catch(Exception){return new string[0];}
  }
  // Reads the source and prepares a private copy. Nothing in use changes before Apply.
  public static HistoryImport Read(string source,HistoryKeeper keeper,string logs,Func<string,string> walletOf){
   var x=new HistoryImport(keeper,logs,walletOf);try{x.Prepare(source);return x;}catch{x.Dispose();throw;}
  }
  static byte[] Block(){return new byte[65536];}
  static string Hex(byte[] b){return string.Concat(b.Select(v=>v.ToString("x2",CultureInfo.InvariantCulture)));}
  void Prepare(string source){
   Entry.Name=Path.GetFileName(source.TrimEnd('/','\\'));if(File.Exists(source)){using(var h=SHA256.Create())using(var s=File.OpenRead(source))Entry.Id=Hex(h.ComputeHash(s)).Substring(0,16);long total=0;int count=0;
     DiagnosticZip.Each(source,(name,size,open)=>{total+=size;count++;});Room(total);DiagnosticZip.Each(source,(name,size,open)=>Take(new Item{Name=name,Size=size,Open=open}));}
   else if(Directory.Exists(source)){
    string root=Path.GetFullPath(source).TrimEnd('/','\\');var files=Directory.GetFiles(root,"*",SearchOption.AllDirectories).Select(f=>new Item{Name=f.Substring(root.Length+1).Replace('\\','/'),Size=new FileInfo(f).Length,Open=()=>new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)}).Where(i=>LogName.IsMatch(Prefixed(root,i.Name))||Known(i.Name)).OrderBy(i=>i.Name,StringComparer.Ordinal).ToArray();
    Room(files.Sum(f=>f.Size));using(var h=SHA256.Create()){foreach(var f in files){var name=Encoding.UTF8.GetBytes(f.Name+"\n");h.TransformBlock(name,0,name.Length,null,0);using(var s=f.Open()){var b=Block();int n;while((n=s.Read(b,0,b.Length))>0)h.TransformBlock(b,0,n,null,0);}}h.TransformFinalBlock(new byte[0],0,0);Entry.Id=Hex(h.Hash).Substring(0,16);}
    foreach(var f in files)Take(new Item{Name=Prefixed(root,f.Name),Size=f.Size,Open=f.Open});
   }else throw new FileNotFoundException("origem não encontrada");
   if(seen.Count==0&&found.Count+carried.Count==0)throw new InvalidDataException("A origem não tem sessões nem operações deste programa.");
   Entry.Files=seen.Count;Entry.Sessions=seen.Select(n=>n.Substring(0,n.IndexOf('/'))).Distinct().Count();var earlier=Load(keeper.Folder).Items.FirstOrDefault(i=>i.Id==Entry.Id);Before=earlier!=null&&earlier.EndedAt!="";Compare();
  }
  // The person may choose the folder of the logs itself.
  static string Prefixed(string root,string name){string last=Path.GetFileName(root);return last=="sessoes"||last=="diagnosticos-v57"?last+"/"+name:name;}
  bool Known(string name){string f=Path.GetFileName(name);return f=="operacoes.csv"||f=="historico.csv"||walletOf!=null&&walletOf(f)!=null;}
  void Room(long total){if(total>MaxBytes)throw new InvalidDataException("A origem tem mais de 8 GB de registros.");long free;try{free=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(keeper.Folder))).AvailableFreeSpace;}catch(ArgumentException){return;}if(free<total+Spare)throw new IOException("Espaço livre insuficiente: a importação precisa de até "+((total+Spare)/1048576)+" MB.");}
  readonly List<string> seen=new List<string>();
  void Take(Item i){
   var m=LogName.Match(i.Name);if(m.Success){Log(m.Groups[1].Value.ToLowerInvariant(),m.Groups[2].Value.ToLowerInvariant(),m.Groups[3].Success,i);return;}
   string file=Path.GetFileName(i.Name);try{
    if(file=="operacoes.csv")Rows(i,Trade_);else if(file=="historico.csv")Rows(i,r=>{var e=HistoryStore.FromRow(r,js);if(e.Id==""||e.Type==""||e.Data==null||History.Time(e.At)==DateTime.MinValue){Entry.Incomplete++;return;}if(e.Type==History.Export||e.Type==History.Audit)return;e.Data["origem_no_pacote"]=e.Origin;e.Origin=History.FromPackage;carried.Add(e);});
    else if(walletOf!=null&&walletOf(file)!=null&&i.Name.IndexOf("backups/",StringComparison.OrdinalIgnoreCase)<0){string text;using(var r=new StreamReader(i.Open(),Encoding.UTF8))text=r.ReadToEnd();var b=js.Deserialize<Book>(text);if(b!=null&&b.History!=null)foreach(var t in b.History)if(t!=null)Add(HistoryKeeper.Of(walletOf(file),t,new RunContext()));}
   }catch(Exception e){if(e is IOException&&!(e is InvalidDataException))throw;Problems.Add(i.Name+": não pôde ser lido ("+e.GetType().Name+")");}
  }
  static void Rows(Item i,Action<Dictionary<string,string>> use){using(var r=new StreamReader(i.Open(),Encoding.UTF8)){string[] head=null;foreach(var row in CsvFile.Rows(r)){if(head==null){head=row;continue;}var d=new Dictionary<string,string>();for(int k=0;k<head.Length&&k<row.Length;k++)d[head[k]]=row[k];use(d);}}}
  static double? Num(string s){double v;return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!double.IsNaN(v)&&!double.IsInfinity(v)?v:(double?)null;}
  void Trade_(Dictionary<string,string> r){
   Func<string,string> get=k=>{string v;return r.TryGetValue(k,out v)?v:"";};double? amount=Num(get("valor_usd"));var at=History.Time(get("data_utc"));
   if(get("ca")==""||at==DateTime.MinValue||!amount.HasValue||get("lado")!="Compra virtual"&&get("lado")!="Venda virtual"){Entry.Incomplete++;return;}
   Add(HistoryKeeper.Of(get("carteira"),new Trade{Time=at,Symbol=get("token"),Address=get("ca"),Pair=get("par"),QuoteSource=get("fonte"),Side=get("lado"),Amount=amount.Value,Pnl=Num(get("pnl_usd")),OutcomePnl=Num(get("pnl_posicao_fechada")),Strategy=get("setup"),EntryMC=Num(get("mc_entrada_usd")),EntryProfile=get("perfil_entrada"),Engine=get("versao")},new RunContext()));
  }
  // A cell that could be read as a formula carries a mark in the package. The mark is not part of the name.
  void Add(HistoryEvent e){if(e.Text("ca")==""||e.When==DateTime.MinValue){Entry.Incomplete++;return;}string t=e.Text("token");if(t.StartsWith("'",StringComparison.Ordinal))e.Data["token"]=t.Substring(1);e.Origin=History.FromPackage;found.Add(e);}
  // One log. It is compared with the one in use while it is copied; equal content is not stored again.
  void Log(string session,string file,bool packed,Item i){
   string name=session+"/"+file;if(seen.Contains(name)){Problems.Add(name+": aparece duas vezes na origem; valeu a primeira");return;}
   var mine=LocalOf(session,file);string to=Path.Combine(stage,"sessoes",session,file+".gz");Directory.CreateDirectory(Path.GetDirectoryName(to));long size=0,own=0;bool same=true,cut=false;
   try{using(var raw=i.Open())using(var s=packed?(Stream)new GZipStream(raw,CompressionMode.Decompress):raw)using(var local=mine==null?null:mine.Open())using(var o=new FileStream(to,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var z=new GZipStream(o,CompressionMode.Compress)){
     var a=Block();var b=Block();while(true){int n=0;try{while(n<a.Length){int r=s.Read(a,n,a.Length-n);if(r<=0)break;n+=r;}}catch(InvalidDataException){cut=true;}if(n==0)break;size+=n;if(size>MaxBytes)throw new IOException("registro grande demais");z.Write(a,0,n);
      if(local!=null){int m=0;while(m<n){int r=local.Read(b,m,n-m);if(r<=0)break;m+=r;}own+=m;for(int k=0;k<m&&same;k++)same=a[k]==b[k];}if(cut)break;}
     if(local!=null&&own==size&&local.Read(b,0,1)>0)own++;
    }}catch(InvalidDataException e){Problems.Add(name+": danificado na origem ("+e.GetType().Name+")");try{File.Delete(to);}catch(IOException){}return;}
   seen.Add(name);if(cut)Problems.Add(name+": danificado na origem, lido só até o dano");if(mine==null)return;
   // Packages write the byte mark and quotes of their own copies the same way as the logs, so an equal beginning is the same file.
   if(same&&own>=size){SameFiles++;File.Delete(to);return;}if(same)LongerFiles++;else Problems.Add(name+": o conteúdo é diferente do que está no computador; as duas cópias foram mantidas e nenhuma foi alterada");
  }
  LogFileRef LocalOf(string session,string file){foreach(var root in new[]{logs}.Concat(Roots(keeper.Folder))){if(root==null)continue;string p=Path.Combine(root,session,file);if(File.Exists(p)||File.Exists(p+".gz"))return new LogFileRef{Name=session+"/"+file,Path=p};}return null;}
  static string Key(HistoryEvent e){return e.Text("carteira")+"|"+e.Text("ca").ToLowerInvariant()+"|"+e.Text("lado")+"|"+(e.When.Ticks/10000);}
  void Compare(){
   var ids=new HashSet<string>();var own=new Dictionary<string,string>();foreach(var e in keeper.Read(new HistoryFilter{Types=new[]{History.Operation,History.SessionStart}})){ids.Add(e.Id);if(e.Type==History.Operation)own[Key(e)]=e.Id;}
   var unique=new Dictionary<string,HistoryEvent>();foreach(var e in carried.Where(e=>e.Type==History.Operation).Concat(found))if(!unique.ContainsKey(e.Id))unique[e.Id]=e;else Fill(unique[e.Id],e);found.Clear();
   foreach(var e in unique.Values.OrderBy(e=>e.At,StringComparer.Ordinal)){string id;if(!ids.Contains(e.Id)&&own.TryGetValue(Key(e),out id)){Entry.Conflicts++;Problems.Add("Operação de "+e.Text("token")+" em "+e.At.Substring(0,19)+": valor diferente do que está no histórico. O registro existente foi mantido e o importado ficou de fora");continue;}found.Add(e);}
   carried.RemoveAll(e=>e.Type==History.Operation);Entry.Operations=found.Count;Entry.Known=found.Count(e=>ids.Contains(e.Id));NewOperations=found.Count-Entry.Known;
   string dir=Path.Combine(stage,"sessoes");foreach(var n in seen.Select(x=>x.Substring(0,x.IndexOf('/'))).Distinct().OrderBy(x=>x,StringComparer.Ordinal)){if(!ids.Contains(HistoryKeeper.SessionId(n)))NewSessions++;string from=SessionFacts.Begin(n).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);if(First=="")First=from;Last=from;string root=Directory.Exists(Path.Combine(dir,n))&&Directory.GetFiles(Path.Combine(dir,n),"configuration_changes*").Length>0?dir:new[]{logs}.Concat(Roots(keeper.Folder)).FirstOrDefault(r=>r!=null&&Directory.Exists(Path.Combine(r,n)));if(root!=null)foreach(var s in SessionFacts.Read(root,n).Steps)if(s.Run.Build!=""&&!Builds.Contains(s.Run.Build+" ("+s.Run.Engine+")"))Builds.Add(s.Run.Build+" ("+s.Run.Engine+")");}
   Reconcile();
  }
  // Two records of the same trade: the empty fields of one are filled by the other. A value is never replaced.
  static void Fill(HistoryEvent a,HistoryEvent b){foreach(var x in b.Data)if(!a.Data.ContainsKey(x.Key)||a.Data[x.Key]==null||a.Text(x.Key)=="")a.Data[x.Key]=x.Value;}
  // A position is the purchase and its sales, in any build. The sum of the sales must be the result that the last one recorded.
  void Reconcile(){
   foreach(var g in found.GroupBy(e=>e.Text("carteira")+"|"+e.Text("ca").ToLowerInvariant())){bool open=false;double sum=0;foreach(var e in g.OrderBy(e=>e.At,StringComparer.Ordinal)){
     var o=OperationFact.Of(e);if(o.Buy){if(open)Problems.Add("Compra de "+o.Symbol+" em "+e.At.Substring(0,19)+" com a posição anterior ainda aberta");open=true;sum=0;continue;}
     if(!open)Problems.Add("Venda de "+o.Symbol+" em "+e.At.Substring(0,19)+" sem a compra na origem");sum+=o.Pnl??0;if(o.Final){if(open&&o.Pnl.HasValue&&Math.Abs(sum-o.PositionPnl.Value)>.005)Problems.Add("Resultado de "+o.Symbol+" em "+e.At.Substring(0,19)+": as vendas somam "+sum.ToString("0.0000",CultureInfo.InvariantCulture)+" e o registro final diz "+o.PositionPnl.Value.ToString("0.0000",CultureInfo.InvariantCulture));open=false;}}}
  }
  public string Text(){
   var b=new StringBuilder();b.Append("Origem "+Entry.Id+(Before?", já importada antes. Repetir não duplica nada.":", ainda não importada.")+"\r\n");
   b.Append("Sessões: "+Entry.Sessions+(First==""?"":", de "+First+" a "+Last+" UTC")+". Novas no histórico: "+NewSessions+".\r\nBuilds: "+(Builds.Count==0?"não identificadas":string.Join(", ",Builds))+".\r\n");
   b.Append("Arquivos de registro: "+Entry.Files+", dos quais "+SameFiles+" já estão no computador.\r\nOperações: "+Entry.Operations+", das quais "+NewOperations+" novas e "+Entry.Known+" já registradas. Incompletas, fora da importação: "+Entry.Incomplete+". Em conflito, fora da importação: "+Entry.Conflicts+".\r\n");
   if(LongerFiles>0)b.Append("Arquivos que continuam além da cópia do computador: "+LongerFiles+". As duas cópias foram mantidas.\r\n");
   b.Append(Problems.Count==0?"Nenhuma inconsistência.\r\n":Problems.Count+" inconsistências:\r\n");foreach(var p in Problems.Take(200))b.Append("- "+p+"\r\n");if(Problems.Count>200)b.Append("- mais "+(Problems.Count-200)+"\r\n");return b.ToString();
  }
  // Copy of the journal, note of the start, files, events and note of the end, in this order. If it stops anywhere, choosing the same source again finishes it.
  public void Apply(RunContext now){
   string folder=keeper.Folder,home=Path.Combine(Home(folder),Entry.Id);Directory.CreateDirectory(folder);var list=Load(folder);
   var e=list.Items.FirstOrDefault(i=>i.Id==Entry.Id);bool again=e!=null&&e.EndedAt!="";if(!again){Entry.Backup=Path.Combine("copias","antes-de-importar-"+Entry.Id+"-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture));keeper.Store.Backup(Path.Combine(folder,Entry.Backup));}
   if(e==null){Entry.StartedAt=History.Text(DateTime.UtcNow);list.Items.Add(e=Entry);Save(folder,list);}
   // The files that this origin already gave stay. Only what is missing is added.
   Directory.CreateDirectory(home);string from=Path.Combine(stage,"sessoes");if(Directory.Exists(from))foreach(var f in Directory.GetFiles(from,"*.gz",SearchOption.AllDirectories)){string to=Path.Combine(home,"sessoes",Path.GetFileName(Path.GetDirectoryName(f)),Path.GetFileName(f));Directory.CreateDirectory(Path.GetDirectoryName(to));if(!File.Exists(to))File.Move(f,to);}
   File.WriteAllText(Path.Combine(home,"RELATORIO.txt"),"Importação de "+Entry.Name+"\r\n"+Text(),new UTF8Encoding(true));
   string[] roots=new[]{Path.Combine(home,"sessoes")}.Concat(new[]{logs}.Where(x=>x!=null)).Concat(Roots(folder)).ToArray();var inside=new HashSet<string>(seen.Select(x=>x.Substring(0,x.IndexOf('/'))));Exception fault=null;
   foreach(var x in carried)keeper.Store.Add(x);keeper.Store.After(s=>{try{keeper.Backfill(roots,now.Session,found,History.FromPackage);}catch(Exception x){fault=x;}});
   if(!keeper.Store.Flush(120000))throw new IOException("O disco não aceitou o histórico importado. Escolha a mesma origem outra vez para terminar.");if(fault!=null)throw new IOException("A importação parou ("+fault.GetType().Name+"). Escolha a mesma origem outra vez para terminar.");
   if(!again){keeper.Store.Add(HistoryKeeper.Event(History.Import,DateTime.UtcNow,now,"importacao|"+Entry.Id,"origem",Entry.Id,"sessoes",Entry.Sessions,"sessoes_novas",NewSessions,"operacoes",Entry.Operations,"operacoes_novas",NewOperations,"incompletas",Entry.Incomplete,"conflitos",Entry.Conflicts,"inconsistencias",Problems.Count,"builds",string.Join(", ",Builds)));if(!keeper.Store.Flush(30000))throw new IOException("O disco não aceitou o registro da importação.");e.Sessions=Entry.Sessions;e.Files=Entry.Files;e.Operations=Entry.Operations;e.Known=Entry.Known;e.Incomplete=Entry.Incomplete;e.Conflicts=Entry.Conflicts;e.EndedAt=History.Text(DateTime.UtcNow);Save(folder,list);}
   applied=true;
  }
  public bool Applied{get{return applied;}}
  public void Dispose(){try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}
