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
 // A log cell that must be stored whole.
 public sealed class FullText {public readonly string Text;public FullText(string text){Text=text??"";}}

 // Nothing in the logs should be a secret. This is the second barrier, for a value that arrives inside an error text, a new field or an old file.
 public static class Secrets {
  public const string Mark="[removido]";
  const string Names=@"(?:api[_-]?key|secret|password|senha|passwd|pwd|private[_-]?key|chave[_-]?privada|chave[_-]?secreta|access[_-]?token|refresh[_-]?token|auth[_-]?token|bearer[_-]?token|authorization|autorizacao|autoriza\u00e7\u00e3o|cookie)[\w-]{0,24}";
  const string Phrase=@"(?:mnemonic|seed[_ -]?phrase|frase[_ -]?semente)";
  // name, separator, value: "x", \"x\" inside another text, 'x', or a word that may follow an authentication scheme.
  static readonly Regex Named=new Regex(@"(?<head>"+Names+@"(?<quote>\\*[""'])?\s*[:=]\s*)(?<value>\[removido\]|""(?:[^""\\]|\\.)*(?:""|$)|\\+""(?:[^""\\]|\\+[^""\\])*(?:\\+""|$)|'[^']*(?:'|$)|(?:(?:Basic|Bearer|Digest|Token|ApiKey)\s+)?[^\s,;&{}\[\]""'\\]+)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
  static readonly Regex Words=new Regex(@"(?<head>"+Phrase+@"(?<quote>\\*[""'])?\s*[:=]\s*)(?<value>\[removido\]|\\*[""'][^""']*(?:\\*[""']|$)|[^\W\d_]+(?:[ ,]+[^\W\d_]+)*)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
  static readonly Regex Shapes=new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|$)|\b(?i:Bearer)\s+[A-Za-z0-9._~+/=%-]{12,}|\b(?i:Basic)\s+(?=[A-Za-z0-9+/]*[0-9=])[A-Za-z0-9+/]{12,}={0,2}(?![A-Za-z0-9])|\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]*|\b(?:sk|pk|ghp|gho|ghs|ghu|github_pat|xox[abprs]|AKIA|AIza)[-_]?[A-Za-z0-9_-]{16,}|\b\d{8,10}:[A-Za-z0-9_-]{35}\b|(?<=://)[^/\s:@""]+:[^/\s@""]+(?=@)",RegexOptions.CultureInvariant|RegexOptions.Compiled);
  static readonly Regex Column=new Regex("^\\s*(?:"+Names+"|"+Phrase+")\\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
  static readonly Regex Box=new Regex(@"(?:"+Names+"|"+Phrase+@")\\*[""']?\s*[:=]\s*(?!\[removido\])[\[{]",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
  // Values that exist only in this computer: the optional key of the X search.
  static string Local(){try{return Environment.GetEnvironmentVariable("BNB_X_BEARER");}catch{return null;}}
  // A column or a JSON field whose whole content is a secret.
  public static bool Sensitive(string name){return name!=null&&Column.IsMatch(name);}
  static string Replace(Match m){
   string v=m.Groups["value"].Value,quote=m.Groups["quote"].Value;if(v==Mark||v.Contains(Mark))return m.Value;if(quote.Length>0&&(v=="null"||v=="true"||v=="false"))return m.Value;string bare=v.Trim('"','\'','\\');if(bare.Length==0)return m.Value;
   int n=0;while(n<v.Length&&v[n]=='\\')n++;string open=n<v.Length&&(v[n]=='"'||v[n]=='\'')?v.Substring(0,n+1):quote;return m.Groups["head"].Value+open+Mark+open;
  }
  public static string Clean(string text){
   if(string.IsNullOrEmpty(text))return text;string own=Local();if(!string.IsNullOrEmpty(own)&&own.Length>=8)text=text.Replace(own,Mark);
   text=Shapes.Replace(Words.Replace(Named.Replace(text,Replace),Replace),Mark);if(!Box.IsMatch(text))return text;
   // A list or an object under a sensitive name: only a parsed JSON can be cut without breaking it. Any other text is removed whole.
   try{var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=100};var root=js.DeserializeObject(text);if(root is string)return Mark;return js.Serialize(Scrub(root));}catch{return Mark;}
  }
  static object Scrub(object o){
   var d=o as Dictionary<string,object>;if(d!=null){foreach(var k in d.Keys.ToArray())d[k]=Sensitive(k)&&(d[k] is Dictionary<string,object>||d[k] is object[])?Mark:Scrub(d[k]);return d;}
   var a=o as object[];if(a!=null)for(int i=0;i<a.Length;i++)a[i]=Scrub(a[i]);return o;
  }
  // Short texts without a separator and plain numbers, dates and addresses cannot match any pattern above.
  public static bool Possible(string c){
   if(c.Length<16)return c.IndexOf(':')>=0||c.IndexOf('=')>=0||Local()!=null;bool letter=false;foreach(char x in c)if(x>'f'||x>='G'&&x<='Z'){letter=true;break;}return letter&&!(c.Length==42&&c.StartsWith("0x",StringComparison.Ordinal)&&c.IndexOf(':')<0&&c.IndexOf('=')<0&&c.IndexOf(' ')<0);
  }
  public static bool Found(string text){return !string.IsNullOrEmpty(text)&&Clean(text)!=text;}
 }

 // The configuration of a session, complete and checked before it is written.
 public static class ConfigRecord {
  public const int Schema=2; // 1 = builds up to 520, without number, cut at 1500 characters
  public const string Header="config_key,config_json,schema,caracteres,sha256";
  static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=50};}
  public static string Hash(string text){using(var h=SHA256.Create())return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b=>b.ToString("x2")));}
  public static object[] Cells(string key,string json){json=Secrets.Clean(json);Read(json);return new object[]{new FullText(key),new FullText(json),Schema,json.Length,Hash(json)};}
  // Throws when the text is not a complete configuration.
  public static Dictionary<string,object> Read(string json){var d=Json().DeserializeObject(json) as Dictionary<string,object>;if(d==null||!d.ContainsKey("version")||!d.ContainsKey("key"))throw new Exception("Configuracao incompleta");return d;}
  // "valida", "cortada" (the known defect of the earlier builds) or "ilegivel". The key column was never cut and still holds every number the engine used.
  public static string State(string json,string hash=null){
   try{Read(json);return !string.IsNullOrEmpty(hash)&&hash!=Hash(json)?"alterada":"valida";}catch{return (json??"").Length>=1500&&json.StartsWith("{",StringComparison.Ordinal)&&!json.TrimEnd().EndsWith("}",StringComparison.Ordinal)?"cortada":(json??"").Length==1500?"cortada":"ilegivel";}
  }
 }

 // Reader of the program's own CSV files: quotes, doubled quotes and line breaks inside a cell.
 public static class CsvFile {
  public static IEnumerable<string[]> Rows(TextReader r){
   var row=new List<string>();var cell=new StringBuilder();bool quoted=false,any=false;int c;
   while((c=r.Read())>=0){char x=(char)c;any=true;
    if(quoted){if(x!='"'){cell.Append(x);continue;}if(r.Peek()=='"'){r.Read();cell.Append('"');}else quoted=false;continue;}
    if(x=='"')quoted=true;else if(x==','){row.Add(cell.ToString());cell.Length=0;}else if(x=='\n'){row.Add(cell.ToString());cell.Length=0;yield return row.ToArray();row.Clear();any=false;}else if(x!='\r')cell.Append(x);
   }
   if(any||row.Count>0||cell.Length>0){row.Add(cell.ToString());yield return row.ToArray();}
  }
 }

 // Lossless compression of files that no longer change. The original is removed only after the copy was read back and is identical.
 public static class LogArchive {
  static readonly object Files=new object();public static long Saved;public static int Packed,Skipped;public static string LastIssue;
  static string Sum(Stream s){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(s));}
  // False when the file is in use, there is no space or the check fails. In all these cases the original stays.
  public static bool Pack(string path){
   string gz=path+".gz",tmp=gz+".tmp";
   lock(Files)try{
    string before;long size;
    // Read share only: a file that another copy of the program is writing cannot be opened this way.
    using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){size=s.Length;before=Sum(s);s.Position=0;using(var o=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){using(var z=new GZipStream(o,CompressionMode.Compress,true))s.CopyTo(z,65536);o.Flush(true);}}
    string after;using(var i=File.OpenRead(tmp))using(var z=new GZipStream(i,CompressionMode.Decompress))after=Sum(z);if(after!=before||new FileInfo(path).Length!=size)throw new IOException("copia diferente do original");
    if(File.Exists(gz))File.Delete(gz);File.Move(tmp,gz);File.SetLastWriteTimeUtc(gz,File.GetLastWriteTimeUtc(path));long small=new FileInfo(gz).Length;File.Delete(path);Saved+=size-small;Packed++;DiagnosticsLog.Freed(size-small);return true;
   }catch(Exception e){Skipped++;LastIssue=e.GetType().Name;try{if(File.Exists(tmp))File.Delete(tmp);}catch{}return false;}
  }
  // Everything that is closed: the other sessions and the finished parts of this one.
  public static int PackClosed(Func<bool> stop){
   string root=DiagnosticsLog.Root;int n=0;if(root==null||!Directory.Exists(root))return 0;string mine=Path.GetFullPath(Path.Combine(root,DiagnosticsLog.Session));
   foreach(var dir in Directory.GetDirectories(root))foreach(var f in Directory.GetFiles(dir,"*.csv")){
    if(stop())return n;string full=Path.GetFullPath(f);if(new FileInfo(full).Length<4096||DiagnosticsLog.OpenFiles().Contains(full,StringComparer.OrdinalIgnoreCase))continue;if(File.Exists(full+".gz")&&!Same(full)){Skipped++;LastIssue="duas versoes do mesmo arquivo";continue;}
    if(full.StartsWith(mine,StringComparison.OrdinalIgnoreCase)&&DiagnosticsLog.IsCurrent(full))continue;if(Pack(full))n++;
   }return n;
  }
  static bool Same(string path){try{string a,b;using(var s=File.OpenRead(path))a=Sum(s);using(var i=File.OpenRead(path+".gz"))using(var z=new GZipStream(i,CompressionMode.Decompress))b=Sum(z);return a==b;}catch{return false;}}
  // Copies every session as plain CSV. A file still being written is copied up to the size it had when the export started.
  public static void Copy(string root,string dest,LogCut cut){
   lock(Files)foreach(var dir in Directory.GetDirectories(root)){
    var sub=Path.Combine(dest,Path.GetFileName(dir));Directory.CreateDirectory(sub);bool current=cut.Folder!=null&&string.Equals(Path.GetFullPath(dir),cut.Folder,StringComparison.OrdinalIgnoreCase);
    foreach(var f in Directory.GetFiles(dir,"*.csv")){long size;bool known=cut.Sizes.TryGetValue(Path.GetFullPath(f),out size);if(current&&!known)continue;using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var o=File.Create(Path.Combine(sub,Path.GetFileName(f))))Take(s,o,known?size:long.MaxValue);}
    foreach(var f in Directory.GetFiles(dir,"*.csv.gz")){string to=Path.Combine(sub,Path.GetFileNameWithoutExtension(f));if(File.Exists(to))continue;long size;string plain=Path.GetFullPath(f.Substring(0,f.Length-3));bool known=cut.Sizes.TryGetValue(plain,out size);if(current&&!known&&!cut.Sizes.ContainsKey(Path.GetFullPath(f)))continue;using(var i=File.OpenRead(f))using(var z=new GZipStream(i,CompressionMode.Decompress))using(var o=File.Create(to))Take(z,o,known?size:long.MaxValue);}
   }
  }
  static void Take(Stream from,Stream to,long size){var b=new byte[65536];while(size>0){int n=from.Read(b,0,(int)Math.Min(b.Length,size));if(n<=0)return;to.Write(b,0,n);size-=n;}}
 }
 public sealed class LogCut {public string Root,Folder;public readonly Dictionary<string,long> Sizes=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);}

 // Cleans the copy that goes to the ZIP. The originals are never opened for writing. It keeps counts and file names, never the value it found.
 public sealed class ExportCleaner {
  public readonly Dictionary<string,int> Secret=new Dictionary<string,int>(),Formula=new Dictionary<string,int>(),Hashes=new Dictionary<string,int>();public readonly List<string> Excluded=new List<string>();
  readonly HashSet<string> clean=new HashSet<string>(StringComparer.Ordinal);readonly string stage;ExportCleaner(string folder){stage=folder;}
  public static string Name(string stage,string f){return f.Substring(stage.Length).TrimStart('\\','/').Replace('\\','/');}
  public static ExportCleaner Run(string stage){
   var c=new ExportCleaner(stage);foreach(var f in Directory.GetFiles(stage,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal)){
    string name=Name(stage,f);try{
     if(f.EndsWith(".csv",StringComparison.OrdinalIgnoreCase))c.Csv(f,name);
     else if(f.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)){
      string text=File.ReadAllText(f),next=Secrets.Clean(text);if(next==text)continue;if(next==Secrets.Mark){c.Exclude(f,name,"conteudo sensivel que nao pode ser separado");continue;}
      c.Secret[name]=1;File.WriteAllText(f,next,new UTF8Encoding(f.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)));}
     else c.Exclude(f,name,"tipo de arquivo sem verificacao");
    }catch(Exception e){c.Exclude(f,name,"nao pode ser verificado ("+e.GetType().Name+")");}
   }return c;
  }
  public void Exclude(string f,string name,string why){File.Delete(f);Excluded.Add(name+": "+why);}
  public static bool Suspicious(string cell,bool column,HashSet<string> known){
   if(cell.Length==0||cell==Secrets.Mark)return false;if(column)return true;if(!Secrets.Possible(cell)||cell.Length<200&&known.Contains(cell))return false;if(Secrets.Found(cell))return true;if(cell.Length<200&&known.Count<200000)known.Add(cell);return false;
  }
  public static bool Active(string c){double x;return DiagnosticsLog.Formula(c)&&!double.TryParse(c,NumberStyles.Float,CultureInfo.InvariantCulture,out x);}
  void Csv(string f,string name){
   string tmp=f+".limpo";int secret=0,formula=0,hashes=0;bool[] sensitive=null;int json=-1,size=-1,hash=-1;
   using(var r=new StreamReader(f,new UTF8Encoding(false),true))using(var w=new StreamWriter(tmp,false,new UTF8Encoding(HasMark(f))))foreach(var row in CsvFile.Rows(r)){
    bool head=sensitive==null;if(head){sensitive=row.Select(Secrets.Sensitive).ToArray();if(Path.GetFileName(f).StartsWith("configuration_changes",StringComparison.Ordinal)){json=Array.IndexOf(row,"config_json");size=Array.IndexOf(row,"caracteres");hash=Array.IndexOf(row,"sha256");}}
    string before=json>=0&&json<row.Length?row[json]:null;
    for(int i=0;i<row.Length;i++){
     bool column=!head&&i<sensitive.Length&&sensitive[i];if(Suspicious(row[i],column,clean)){row[i]=column?Secrets.Mark:Secrets.Clean(row[i]);secret++;}
     if(Active(row[i])){row[i]="'"+row[i];formula++;}
    }
    // The hash proves that the text was not changed by accident. Cleaning is a known change, so a hash that was right is made again for the clean text.
    if(!head&&before!=null&&hash>=0&&hash<row.Length&&row[json]!=before&&row[hash]==ConfigRecord.Hash(before)){row[hash]=ConfigRecord.Hash(row[json]);if(size>=0)row[size]=row[json].Length.ToString(CultureInfo.InvariantCulture);hashes++;}
    for(int i=0;i<row.Length;i++){if(i>0)w.Write(',');string c=row[i];if(c.Length>0||row.Length==1){w.Write('"');w.Write(c.Replace("\"","\"\""));w.Write('"');}}w.Write("\r\n");
   }
   if(secret+formula==0){File.Delete(tmp);return;}File.Delete(f);File.Move(tmp,f);if(secret>0)Secret[name]=secret;if(formula>0)Formula[name]=formula;if(hashes>0)Hashes[name]=hashes;
  }
  static bool HasMark(string f){using(var s=File.OpenRead(f))return s.ReadByte()==0xEF&&s.ReadByte()==0xBB&&s.ReadByte()==0xBF;}
  // The one way out: clean, read everything again, leave out what is still suspicious, and only then write the ZIP.
  // last = the final words of the package: it already knows what was left out, and what it writes enters the ZIP.
  public static IntegrityReport Finish(string stage,string session,string zip,Action<IntegrityReport> last=null){
   var c=Run(stage);var check=IntegrityReport.Check(stage,session);foreach(var name in check.Unsafe.ToArray()){var f=Path.Combine(stage,name.Replace('/',Path.DirectorySeparatorChar));if(File.Exists(f))c.Exclude(f,name,"ainda tinha formato de credencial ou de formula depois da limpeza");}
   if(c.Excluded.Count>0)check=IntegrityReport.Check(stage,session);if(check.Unsafe.Count>0)throw new InvalidOperationException("conteudo sensivel na copia");
   foreach(var x in c.Secret)check.History.Add(x.Key+": "+x.Value+(x.Value==1?" valor sensivel removido":" valores sensiveis removidos")+" desta copia");foreach(var x in c.Formula)check.History.Add(x.Key+": "+x.Value+(x.Value==1?" formula neutralizada":" formulas neutralizadas")+" nesta copia");foreach(var x in c.Hashes)check.History.Add(x.Key+": hash refeito para "+x.Value+" configuracoes limpas");
   check.Cleaned=c.Secret.Values.Sum();check.Neutralized=c.Formula.Values.Sum();check.Excluded=c.Excluded;foreach(var x in c.Excluded)check.Problems.Add("Fora do ZIP: "+x);
   if(last!=null){bool had=File.Exists(Path.Combine(stage,"LEIA-ME.txt"));last(check);if(!had&&File.Exists(Path.Combine(stage,"LEIA-ME.txt")))check.Files++;}
   File.WriteAllText(Path.Combine(stage,"integridade.txt"),check.Text(),new UTF8Encoding(true));File.WriteAllText(Path.Combine(stage,"integridade.json"),new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(check),new UTF8Encoding(false));DiagnosticZip.Create(stage,zip);DiagnosticZip.Verify(stage,zip);return check;
  }
 }

 // What the export checks after the cleaning, reading every file again.
 public sealed class IntegrityReport {
  public DateTime CheckedUtc;public int Files,JsonFiles,ConfigsValid,ConfigsCut,ConfigsBroken;public long Rows,CellsCut;public int Cleaned,Neutralized;public List<string> Problems=new List<string>(),History=new List<string>(),Excluded=new List<string>();
  internal readonly HashSet<string> Unsafe=new HashSet<string>();readonly HashSet<string> clean=new HashSet<string>(StringComparer.Ordinal); // files that cannot leave as they are
  public bool Ok{get{return Problems.Count==0;}}
  static readonly Regex Session=new Regex(@"^\d{8}-\d{6}-");
  public static IntegrityReport Check(string stage,string current){
   var r=new IntegrityReport{CheckedUtc=DateTime.UtcNow};var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=100};
   foreach(var f in Directory.GetFiles(stage,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal)){
    string name=ExportCleaner.Name(stage,f);r.Files++;
    try{
     if(f.EndsWith(".json",StringComparison.OrdinalIgnoreCase)){r.JsonFiles++;string text=File.ReadAllText(f);if(Secrets.Found(text)){r.Unsafe.Add(name);r.Problems.Add(name+": texto com formato de credencial");}js.DeserializeObject(text);}
     else if(f.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)){if(Secrets.Found(File.ReadAllText(f))){r.Unsafe.Add(name);r.Problems.Add(name+": texto com formato de credencial");}}
     else if(f.EndsWith(".csv",StringComparison.OrdinalIgnoreCase))r.Csv(f,name,current);
    }catch(Exception e){r.Problems.Add(name+": "+(e is IOException?"nao pode ser lido":"ilegivel ("+e.GetType().Name+")"));}
   }return r;
  }
  void Csv(string file,string name,string current){
   bool[] sensitive=null;int width=-1,line=0,bad=0,formula=0,secret=0,json=-1,hash=-1,cut=0,broken=0,cells=0;bool now=name.Contains(current),old=Session.IsMatch(Path.GetFileName(Path.GetDirectoryName(file)))&&!now;
   using(var r=new StreamReader(file,Encoding.UTF8))foreach(var row in CsvFile.Rows(r)){
    line++;if(width<0){width=row.Length;sensitive=row.Select(Secrets.Sensitive).ToArray();if(row.Any(c=>ExportCleaner.Suspicious(c,false,clean)))secret++;formula+=row.Count(ExportCleaner.Active);if(Path.GetFileName(file).StartsWith("configuration_changes",StringComparison.Ordinal)){json=Array.IndexOf(row,"config_json");hash=Array.IndexOf(row,"sha256");}continue;}
    Rows++;if(row.Length!=width)bad++;
    for(int i=0;i<row.Length;i++){string c=row[i];if(c.Length==0)continue;if(ExportCleaner.Active(c))formula++;if(c.Length==1500&&old)cells++;if(ExportCleaner.Suspicious(c,i<sensitive.Length&&sensitive[i],clean))secret++;}
    if(json>=0&&json<row.Length){string s=ConfigRecord.State(row[json],hash>=0&&hash<row.Length?row[hash]:null);if(s=="valida")ConfigsValid++;else if(s=="cortada"){ConfigsCut++;cut++;}else{ConfigsBroken++;broken++;}}
   }
   if(formula+secret>0)Unsafe.Add(name);
   // The last line of a session that ended without closing the file may be incomplete. That is expected in an old session, not in this one.
   if(bad>0)(old&&bad==1?History:Problems).Add(name+": "+bad+(bad==1?" linha incompleta":" linhas com colunas a mais ou a menos"));if(formula>0)Problems.Add(name+": "+formula+" celulas seriam lidas como formula");if(secret>0)Problems.Add(name+": "+secret+" celulas com formato de credencial");
   if(cut>0)(old?History:Problems).Add(name+": "+cut+" configuracoes cortadas em 1500 caracteres. Os parametros seguem completos na coluna config_key");if(broken>0)Problems.Add(name+": "+broken+" configuracoes ilegiveis");
   if(cells>cut){CellsCut+=cells-cut;History.Add(name+": "+(cells-cut)+" celulas cortadas em 1500 caracteres pela versao antiga");}
  }
  public string Text(){
   var s=new StringBuilder("Verificacao do diagnostico em "+CheckedUtc.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+" UTC\r\n");s.AppendLine(Files+" arquivos, "+JsonFiles+" JSON, "+Rows+" linhas de CSV").AppendLine("Configuracoes: "+ConfigsValid+" completas, "+ConfigsCut+" cortadas por versoes ate a 520, "+ConfigsBroken+" ilegiveis");
   s.AppendLine("Limpeza desta copia: "+Cleaned+" valores sensiveis removidos, "+Neutralized+" formulas neutralizadas, "+Excluded.Count+" arquivos fora do ZIP. Os arquivos originais nao foram alterados");s.AppendLine("Problemas: "+(Problems.Count==0?"nenhum":Problems.Count.ToString()));foreach(var p in Problems)s.AppendLine("  "+p);if(History.Count>0){s.AppendLine("Avisos:");foreach(var h in History)s.AppendLine("  "+h);}return s.ToString();
  }
 }
}
