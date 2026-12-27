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

 // Nothing in the logs should be a secret. This is the second barrier, for a value that arrives inside an error text or a new field.
 public static class Secrets {
  public const string Mark="[removido]";
  static readonly Regex Named=new Regex("(\"?(?:api[_-]?key|x-api-key|secret|client[_-]?secret|password|senha|passwd|private[_-]?key|chave[_-]?privada|mnemonic|seed[_-]?phrase|access[_-]?token|refresh[_-]?token|auth[_-]?token|bearer[_-]?token|authorization|cookie)\"?\\s*[:=]\\s*)(\"(?:[^\"\\\\]|\\\\.)*\"|[^\\s,;&}\\]\"]+(?:\\s+[A-Za-z0-9._~+/=-]{16,})?)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
  static readonly Regex Shapes=new Regex(@"\bBearer\s+[A-Za-z0-9._~+/=%-]{12,}|\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]*|\b(?:sk|pk|ghp|gho|ghs|xox[abp]|AKIA)[-_]?[A-Za-z0-9_-]{16,}|(?<=://)[^/\s:@""]+:[^/\s@""]+(?=@)",RegexOptions.Compiled);
  // Values that exist only in this computer: the optional key of the X search.
  static string Local(){try{return Environment.GetEnvironmentVariable("BNB_X_BEARER");}catch{return null;}}
  public static string Clean(string text){
   if(string.IsNullOrEmpty(text))return text;string own=Local();if(!string.IsNullOrEmpty(own)&&own.Length>=8)text=text.Replace(own,Mark);
   return Shapes.Replace(Named.Replace(text,m=>m.Groups[2].Value.Contains(Mark.TrimEnd(']'))?m.Value:m.Groups[1].Value+(m.Groups[2].Value.StartsWith("\"",StringComparison.Ordinal)?"\""+Mark+"\"":Mark)),Mark);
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
  public static void Copy(string root,string dest,Dictionary<string,long> open){
   lock(Files)foreach(var dir in Directory.GetDirectories(root)){
    var sub=Path.Combine(dest,Path.GetFileName(dir));Directory.CreateDirectory(sub);
    foreach(var f in Directory.GetFiles(dir,"*.csv")){long size;using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var o=File.Create(Path.Combine(sub,Path.GetFileName(f)))){if(!open.TryGetValue(Path.GetFullPath(f),out size)){s.CopyTo(o,65536);continue;}var b=new byte[65536];while(size>0){int n=s.Read(b,0,(int)Math.Min(b.Length,size));if(n<=0)break;o.Write(b,0,n);size-=n;}}}
    foreach(var f in Directory.GetFiles(dir,"*.csv.gz")){string to=Path.Combine(sub,Path.GetFileNameWithoutExtension(f));if(File.Exists(to))continue;using(var i=File.OpenRead(f))using(var z=new GZipStream(i,CompressionMode.Decompress))using(var o=File.Create(to))z.CopyTo(o,65536);}
   }
  }
 }

 // What the export checks before it closes the ZIP. A problem never stops the export: it is written in the report that goes with it.
 public sealed class IntegrityReport {
  public DateTime CheckedUtc;public int Files,JsonFiles,ConfigsValid,ConfigsCut,ConfigsBroken;public long Rows,CellsCut;public List<string> Problems=new List<string>(),History=new List<string>();
  public bool Ok{get{return Problems.Count==0;}}
  static readonly Regex Session=new Regex(@"^\d{8}-\d{6}-");
  public static IntegrityReport Check(string stage,string current){
   var r=new IntegrityReport{CheckedUtc=DateTime.UtcNow};var js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=100};
   foreach(var f in Directory.GetFiles(stage,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal)){
    string name=f.Substring(stage.Length).TrimStart('\\','/').Replace('\\','/');r.Files++;
    try{
     if(f.EndsWith(".json",StringComparison.OrdinalIgnoreCase)){r.JsonFiles++;string text=File.ReadAllText(f);js.DeserializeObject(text);if(Secrets.Found(text))r.Problems.Add(name+": texto com formato de credencial");}
     else if(f.EndsWith(".csv",StringComparison.OrdinalIgnoreCase))r.Csv(f,name,current);
    }catch(Exception e){r.Problems.Add(name+": "+(e is IOException?"nao pode ser lido":"ilegivel ("+e.GetType().Name+")"));}
   }return r;
  }
  void Csv(string file,string name,string current){
   int width=-1,line=0,bad=0,formula=0,secret=0,json=-1,hash=-1,cut=0,broken=0,cells=0;bool now=name.Contains(current),old=Session.IsMatch(Path.GetFileName(Path.GetDirectoryName(file)))&&!now;
   using(var r=new StreamReader(file,Encoding.UTF8))foreach(var row in CsvFile.Rows(r)){
    line++;if(width<0){width=row.Length;if(Path.GetFileName(file).StartsWith("configuration_changes",StringComparison.Ordinal)){json=Array.IndexOf(row,"config_json");hash=Array.IndexOf(row,"sha256");}continue;}
    Rows++;if(row.Length!=width)bad++;
    foreach(var c in row){if(c.Length==0)continue;if(DiagnosticsLog.Formula(c)&&!Number(c))formula++;if(c.Length==1500&&old)cells++;if(c.Length>24&&(c.IndexOf("earer",StringComparison.Ordinal)>=0||c.IndexOf("eyJ",StringComparison.Ordinal)>=0||c.IndexOf("oken",StringComparison.OrdinalIgnoreCase)>=0||c.IndexOf("ecret",StringComparison.OrdinalIgnoreCase)>=0||c.IndexOf("key",StringComparison.OrdinalIgnoreCase)>=0)&&Secrets.Found(c))secret++;}
    if(json>=0&&json<row.Length){string s=ConfigRecord.State(row[json],hash>=0&&hash<row.Length?row[hash]:null);if(s=="valida")ConfigsValid++;else if(s=="cortada"){ConfigsCut++;cut++;}else{ConfigsBroken++;broken++;}}
   }
   // The last line of a session that ended without closing the file may be incomplete. That is expected in an old session, not in this one.
   if(bad>0)(old&&bad==1?History:Problems).Add(name+": "+bad+(bad==1?" linha incompleta":" linhas com colunas a mais ou a menos"));if(formula>0)(old?History:Problems).Add(name+": "+formula+" celulas seriam lidas como formula");if(secret>0)Problems.Add(name+": "+secret+" celulas com formato de credencial");
   if(cut>0)(old?History:Problems).Add(name+": "+cut+" configuracoes cortadas em 1500 caracteres. Os parametros seguem completos na coluna config_key");if(broken>0)Problems.Add(name+": "+broken+" configuracoes ilegiveis");
   if(cells>cut){CellsCut+=cells-cut;History.Add(name+": "+(cells-cut)+" celulas cortadas em 1500 caracteres pela versao antiga");}
  }
  static bool Number(string c){double x;return double.TryParse(c,NumberStyles.Float,CultureInfo.InvariantCulture,out x);}
  public string Text(){
   var s=new StringBuilder("Verificacao do diagnostico em "+CheckedUtc.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+" UTC\r\n");s.AppendLine(Files+" arquivos, "+JsonFiles+" JSON, "+Rows+" linhas de CSV").AppendLine("Configuracoes: "+ConfigsValid+" completas, "+ConfigsCut+" cortadas por versoes ate a 520, "+ConfigsBroken+" ilegiveis");
   s.AppendLine("Problemas: "+(Problems.Count==0?"nenhum":Problems.Count.ToString()));foreach(var p in Problems)s.AppendLine("  "+p);if(History.Count>0){s.AppendLine("Defeitos antigos, mantidos como estavam:");foreach(var h in History)s.AppendLine("  "+h);}return s.ToString();
  }
 }
}
