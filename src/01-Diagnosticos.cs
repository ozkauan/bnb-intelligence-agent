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
 // Local telemetry: only structured public market fields; never request bodies, headers, credentials or desktop data.
 public sealed class ApiHealthRow {public string Provider,Endpoint,LastStatus;public int Calls,Failures,Limited,Empty,Http;public double TotalMs,LastMs;public DateTime Last;
  // What came back, separated from whether something came back. Samples = the last 512 times, for the median and the 95th percentile.
  public int Sent,Answered,Usable,Partial,Insufficient,HttpErrors,Timeouts,NoAnswer,Cached,Avoided,OptionalGaps,NoEvents;public long Bytes;public DateTime LastValid;public Queue<float> Samples=new Queue<float>();
  public void Take(ApiOutcome o,long ms,int size,DateTime now){
   if(o==ApiOutcome.Cache){Cached++;return;}if(o==ApiOutcome.Avoided){Avoided++;return;}Sent++;Bytes+=size;Samples.Enqueue(ms);if(Samples.Count>512)Samples.Dequeue();
   if(o==ApiOutcome.HttpError){HttpErrors++;return;}if(o==ApiOutcome.Timeout){Timeouts++;return;}if(o==ApiOutcome.NoAnswer){NoAnswer++;return;}Answered++;
   if(o==ApiOutcome.Usable){Usable++;LastValid=now;}else if(o==ApiOutcome.Partial)Partial++;else if(o==ApiOutcome.Insufficient)Insufficient++;
  }
 }
 public enum ApiOutcome {Usable,Partial,Empty,Insufficient,HttpError,Timeout,NoAnswer,Cache,Avoided}
 public static class DiagnosticsLog {
  static readonly object Sync=new object();
  // 1 GiB for the whole history. Closed files are compressed without loss, so the same space holds several times more.
  public const long Limit=1073741824L;internal static long PartLimit=8388608L;
  static string root,session;static bool stopped;static long bytes,dropped,written;static DateTime started;
  static readonly Dictionary<string,StreamWriter> Writers=new Dictionary<string,StreamWriter>();
  static readonly Dictionary<string,int> Parts=new Dictionary<string,int>();
  static readonly Dictionary<string,ApiHealthRow> Health=new Dictionary<string,ApiHealthRow>();
  static DateTime lastFlush;
  public static string Session {get{lock(Sync)return session??"ND";}}
  public static long Dropped {get{lock(Sync)return dropped;}}
  public static string State {get{lock(Sync)return root==null?"Nao inicializado":stopped?"Limite de armazenamento / falha; registros omitidos: "+dropped:"Ativo | "+(bytes/1048576.0).ToString("F1",CultureInfo.InvariantCulture)+" MB acumulados";}}
  public static string Root {get{lock(Sync)return root;}}
  public static bool Stopped {get{lock(Sync)return stopped;}}
  public static double UsedMb {get{lock(Sync)return bytes/1048576.0;}}
  // Hours until the limit at the pace of this session, before compression. Null in the first 10 minutes, when the pace means nothing.
  public static double? HoursLeft {get{lock(Sync){double h=(DateTime.UtcNow-started).TotalHours;return root==null||h<1/6.0||written<=0?(double?)null:Math.Max(0,Limit-bytes)/(written/h);}}}
  internal static void Freed(long size){lock(Sync)bytes-=size;}
  public static void Init(string path){lock(Sync){try{root=path;Directory.CreateDirectory(root);session=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N").Substring(0,8);Directory.CreateDirectory(Path.Combine(root,session));started=DateTime.UtcNow;written=0;stopped=false;Writers.Clear();Parts.Clear();bytes=Directory.GetFiles(root,"*.csv",SearchOption.AllDirectories).Concat(Directory.GetFiles(root,"*.csv.gz",SearchOption.AllDirectories)).Sum(f=>new FileInfo(f).Length);}catch{stopped=true;}}}
  // Long texts are cut, and say so. FullText is the exception: configurations and holder lists only make sense whole.
  public const int CellLimit=4000;
  public static string Cell(object value){if(value==null)return "";var full=value as FullText;string s=full!=null?full.Text:value is DateTime?(((DateTime)value)==DateTime.MinValue?"":((DateTime)value).ToUniversalTime().ToString("o",CultureInfo.InvariantCulture)):Convert.ToString(value,CultureInfo.InvariantCulture);if(full==null&&s.Length>CellLimit)s=s.Substring(0,CellLimit)+" [cortado: "+(s.Length-CellLimit)+" caracteres]";s=s.Replace("\r"," ").Replace("\n"," ");if(Formula(s)&&!(value is double||value is int||value is long||value is decimal))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
  // A sheet runs a cell that starts with one of these, even after spaces.
  public static bool Formula(string s){int i=0;while(i<s.Length&&(char.IsWhiteSpace(s[i])||char.IsControl(s[i])||s[i]=='\uFEFF'))i++;return i<s.Length&&"=+@-".IndexOf(s[i])>=0||s.Length>0&&(s[0]=='\t'||s[0]=='\r');}
  public static void Write(string file,string header,params object[] values){lock(Sync){
   if(root==null)return;if(stopped){dropped++;return;}
   try{
    string line=string.Join(",",new[]{Cell(DateTime.UtcNow),Cell(session)}.Concat(values.Select(Cell)));
    long length=Encoding.UTF8.GetByteCount(line)+2;
    if(bytes+length>Limit){stopped=true;dropped++;FlushLocked();return;}
    StreamWriter w;int part=Parts.ContainsKey(file)?Parts[file]:1;
    if(Writers.TryGetValue(file,out w)&&w.BaseStream.Length>PartLimit){w.Dispose();Writers.Remove(file);part++;w=null;}
    if(w==null||!Writers.ContainsKey(file)){Parts[file]=part;string name=file+(part==1?"":"-"+part)+".csv";var fn=Path.Combine(root,session,name);w=new StreamWriter(new FileStream(fn,FileMode.Append,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));Writers[file]=w;if(w.BaseStream.Length==0)w.WriteLine("data_utc,sessao,"+header);}
    w.WriteLine(line);bytes+=length;written+=length;
    if(DateTime.UtcNow-lastFlush>TimeSpan.FromSeconds(2))FlushLocked();
   }catch{stopped=true;dropped++;}
  }}
  static void FlushLocked(){foreach(var w in Writers.Values)try{w.Flush();}catch{stopped=true;}lastFlush=DateTime.UtcNow;}
  public static void Flush(){lock(Sync)FlushLocked();}
  public static void Close(){lock(Sync){FlushLocked();foreach(var w in Writers.Values)try{w.Dispose();}catch{}Writers.Clear();}}
  // Files are read outside the lock, up to the size they had at the start: the program keeps recording during an export.
  public static void Snapshot(string dest){
   string from;var sizes=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);lock(Sync){FlushLocked();from=root;foreach(var w in Writers.Values){var f=w.BaseStream as FileStream;if(f!=null)sizes[Path.GetFullPath(f.Name)]=f.Length;}}
   Directory.CreateDirectory(dest);if(from!=null&&Directory.Exists(from))LogArchive.Copy(from,dest,sizes);
  }
  // The next line of this kind goes to the newest part of the session, even while nobody has it open.
  internal static bool IsCurrent(string path){lock(Sync){foreach(var p in Parts)if(string.Equals(Path.GetFullPath(Path.Combine(root,session,p.Key+(p.Value==1?"":"-"+p.Value)+".csv")),path,StringComparison.OrdinalIgnoreCase))return true;return false;}}
  internal static string[] OpenFiles(){lock(Sync)return Writers.Values.Select(w=>w.BaseStream as FileStream).Where(f=>f!=null).Select(f=>Path.GetFullPath(f.Name)).ToArray();}
  public static string Endpoint(string url){Uri u; if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "ND";return Regex.Replace(u.AbsolutePath,@"0x[0-9a-fA-F]{40,64}(,0x[0-9a-fA-F]{40,64})*","{id}");}
  public static string Ids(string url){Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";var safe=u.AbsolutePath+" "+string.Join(" ",u.Query.TrimStart('?').Split('&').Where(x=>x.StartsWith("contract_addresses=",StringComparison.Ordinal)||x.StartsWith("address=",StringComparison.Ordinal)));return string.Join("|",Regex.Matches(safe,@"0x[0-9a-fA-F]{40,64}").Cast<Match>().Select(m=>m.Value).Take(30));}
  public static string ErrorCode(Exception e){var w=e as WebException;if(w!=null){var h=w.Response as HttpWebResponse;if(h!=null)return "HTTP "+(int)h.StatusCode;return w.Status.ToString();}return e.GetType().Name;}
  public static void Api(string provider,string endpoint,string ids,string status,long ms,int size,bool error,bool empty=false){lock(Sync){
   string key=provider+"|"+endpoint;ApiHealthRow h;if(!Health.TryGetValue(key,out h)){h=new ApiHealthRow{Provider=provider,Endpoint=endpoint};Health[key]=h;}
   h.Calls++;if(error)h.Failures++;if(status=="HTTP 429")h.Limited++;if(empty)h.Empty++;h.TotalMs+=ms;if(ms>0){h.Http++;h.LastMs=ms;}h.Last=DateTime.UtcNow;h.LastStatus=status;var outcome=Outcome(status,error,empty);h.Take(outcome,ms,size,h.Last);if(status=="RPC OK / campo opcional ausente")h.OptionalGaps++;if(status=="RPC OK / sem eventos")h.NoEvents++;
   Write("api_health","fonte,endpoint,ids_publicos,status,latencia_ms,tamanho_resposta,erro,resposta_vazia,resultado",provider,endpoint,ids,status,ms,size,error,empty,OutcomeName(outcome));
  }}
  public static ApiOutcome Outcome(string status,bool error,bool empty){
   status=status??"";if(status.StartsWith("Cache",StringComparison.Ordinal))return ApiOutcome.Cache;if(status.Contains("sem HTTP"))return ApiOutcome.Avoided;
   if(error)return status.StartsWith("HTTP ",StringComparison.Ordinal)?ApiOutcome.HttpError:status=="Timeout"||status=="RequestCanceled"?ApiOutcome.Timeout:status=="ArgumentException"||status=="FormatException"||status=="Exception"||status=="InvalidOperationException"?ApiOutcome.Insufficient:ApiOutcome.NoAnswer;
   if(status=="RPC parcial")return empty?ApiOutcome.Empty:ApiOutcome.Partial;if(status=="RPC OK / sem eventos")return ApiOutcome.Usable;if(status.Contains("conteudo insuficiente"))return ApiOutcome.Insufficient;return empty?ApiOutcome.Empty:ApiOutcome.Usable;
  }
  public static string OutcomeName(ApiOutcome o){switch(o){case ApiOutcome.Usable:return "util";case ApiOutcome.Partial:return "parcial";case ApiOutcome.Empty:return "vazia";case ApiOutcome.Insufficient:return "conteudo insuficiente";case ApiOutcome.HttpError:return "erro HTTP";case ApiOutcome.Timeout:return "tempo esgotado";case ApiOutcome.NoAnswer:return "sem resposta";case ApiOutcome.Cache:return "cache";default:return "evitada";}}
  public static ApiHealthRow[] ApiRows(){lock(Sync)return Health.Values.Select(h=>new ApiHealthRow{Provider=h.Provider,Endpoint=h.Endpoint,Calls=h.Calls,Failures=h.Failures,Limited=h.Limited,Empty=h.Empty,TotalMs=h.TotalMs,Http=h.Http,LastMs=h.LastMs,Last=h.Last,LastStatus=h.LastStatus,Sent=h.Sent,Answered=h.Answered,Usable=h.Usable,Partial=h.Partial,Insufficient=h.Insufficient,HttpErrors=h.HttpErrors,Timeouts=h.Timeouts,NoAnswer=h.NoAnswer,Cached=h.Cached,Avoided=h.Avoided,OptionalGaps=h.OptionalGaps,NoEvents=h.NoEvents,Bytes=h.Bytes,LastValid=h.LastValid,Samples=new Queue<float>(h.Samples)}).OrderByDescending(h=>h.Failures).ThenByDescending(h=>h.Calls).ToArray();}
  public static void Quote(Token t,string context){Write("quotes","contexto,ca,par,dex,fonte,cotacao_utc,preco,mc,liquidez,vol5m,buy5m,sell5m,variacao5m,tipo_pool,identidade_valida",context,t.Address,t.Pair,t.Dex,t.Source,t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Buys,t.Sells,t.Change,PoolIdentity.Kind(t),ObservationResearch.MarketQuote(t));}
  public static void Audit(Token t,string kind){Write("security_audit","tipo,ca,par,dex,consulta_goplus_utc,honeypot,mint,blacklist,cannot_sell_all,buy_tax,sell_tax,holders,top_eoa,dev,lp,campos,consulta_alt_utc,alt_ok,alt_honeypot,alt_buy_tax,alt_sell_tax,alt_critical,holders_alt_utc,holders_alt_top,goplus_status,alt_status,holders_alt_status,chain_utc,transferencias,recipients,creator_overlap,peak_block,chart_utc,candles,estrutura,goplus_recebido,contradicoes",kind,t.Address,t.Pair,t.Dex,t.SecuritySeen,t.Honey,t.Mint,t.Blacklist,t.CannotSell,t.BuyTax,t.SellTax,t.Holders,t.Top,t.Dev,t.LP,t.SecurityFields,t.AltSeen,t.RecentAlt,t.AltHoney,t.AltBuyTax,t.AltSellTax,t.AltCritical,t.HolderAltSeen,t.HolderAltTop,t.RecentSecurity?"Recente":string.IsNullOrEmpty(t.SecurityIssue)?"ND":"Falha",t.RecentAlt?"Simulacao recente":t.AltSeen==DateTime.MinValue?"ND":"Incompleta",t.HolderAltTop.HasValue?"Amostra":"ND",t.ChainSeen,t.TransferEvents,t.RecentRecipients,t.CreatorOverlap,t.PeakBlockShare,t.ChartSeen,t.CandleCount,t.Structure,t.GoPlus==null?null:t.GoPlus.ToString(),string.Join(" | ",DataTrace.Contradictions(t).Select(c=>c.Text)));}
 }
 public static class DiagnosticZip {
  // Calls the standard .NET Framework 4.5+ ZIP implementation without requiring a new compiler reference in the installed updater.
  static Type ZipType(){var t=Type.GetType("System.IO.Compression.ZipFile, System.IO.Compression.FileSystem, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",true);return t;}
  // Older .NET 4 targets write "folder\file" inside the ZIP, which other systems read as one odd name. This switch asks for the standard slash.
  static bool slash;static void Standard(){if(slash)return;slash=true;try{var c=typeof(object).Assembly.GetType("System.AppContext");if(c!=null)c.GetMethod("SetSwitch",new[]{typeof(string),typeof(bool)}).Invoke(null,new object[]{"Switch.System.IO.Compression.ZipFile.UseBackslash",false});}catch{}}
  public static void Create(string path,string zip){Standard();ZipType().GetMethod("CreateFromDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{path,zip});}
  public static void Extract(string zip,string path){ZipType().GetMethod("ExtractToDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{zip,path});}
 }
}
