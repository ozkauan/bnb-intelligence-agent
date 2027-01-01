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
  // What came back, separated from whether something came back. Samples = the last 512 times of this endpoint, for the median and the 95th percentile.
  public int Sent,Answered,Usable,Partial,Insufficient,HttpErrors,Timeouts,NoAnswer,Cached,Avoided,OptionalGaps,NoEvents,BadRequests,ProviderErrors,Dns,NotYet;public long Bytes;public DateTime LastValid;public Queue<float> Samples=new Queue<float>();
  public void Take(ApiOutcome o,long ms,int size,DateTime now){
   if(o==ApiOutcome.Cache){Cached++;return;}if(o==ApiOutcome.Avoided){Avoided++;return;}Sent++;Bytes+=size;Samples.Enqueue(ms);if(Samples.Count>512)Samples.Dequeue();
   if(o==ApiOutcome.HttpError||o==ApiOutcome.RateLimit){HttpErrors++;return;}if(o==ApiOutcome.Dns){Dns++;NoAnswer++;return;}if(o==ApiOutcome.Timeout){Timeouts++;return;}if(o==ApiOutcome.NoAnswer){NoAnswer++;return;}Answered++;
   // The node answered, and what it said is a refusal: it is counted with the failures, never with the answers that came with little content.
   if(o==ApiOutcome.NotYet){NotYet++;return;}if(o==ApiOutcome.BadRequest){BadRequests++;return;}if(o==ApiOutcome.ProviderError){ProviderErrors++;return;}
   if(o==ApiOutcome.Usable||o==ApiOutcome.NoEvents){Usable++;LastValid=now;}else if(o==ApiOutcome.Partial)Partial++;else if(o==ApiOutcome.Insufficient)Insufficient++;
  }
 }
 // NoEvents = a complete answer that says nothing happened. BadRequest and ProviderError = refusals inside a delivered answer. Dns = the name was not found, so nothing left the computer.
 // NotYet = the node does not have that block yet. The question was right, and the same one is answered a moment later.
 public enum ApiOutcome {Usable,Partial,Empty,Insufficient,HttpError,Timeout,NoAnswer,Cache,Avoided,NoEvents,BadRequest,ProviderError,RateLimit,Dns,NotYet}
 public static class DiagnosticsLog {
  static readonly object Sync=new object();
  // 1 GiB for the whole history. Closed files are compressed without loss, so the same space holds several times more.
  public const long Limit=1073741824L;internal static long Quota=Limit,PartLimit=8388608L;
  // Full = the space of the history ended, and it comes back when closed files are compressed. Error = the disk refused a write, and it is tried again.
  public enum Fault {None,Full,Error}
  static string root,session;static Fault fault;static long bytes,dropped,written;static DateTime started,retryAt,gapStart;static long gapLost;internal static TimeSpan Retry=TimeSpan.FromSeconds(10);
  static readonly Dictionary<string,int> Pending=new Dictionary<string,int>(); // lines given to a file and not yet accepted by the disk
  static readonly List<string> Closed=new List<string>();
  static readonly Dictionary<string,StreamWriter> Writers=new Dictionary<string,StreamWriter>();
  static readonly Dictionary<string,int> Parts=new Dictionary<string,int>();
  static readonly Dictionary<string,ApiHealthRow> Health=new Dictionary<string,ApiHealthRow>();
  static DateTime lastFlush;
  public static string Session {get{lock(Sync)return session??"ND";}}
  public static long Dropped {get{lock(Sync)return dropped;}}
  public static string State {get{lock(Sync)return root==null?"Nao inicializado":fault==Fault.Full?"Limite de armazenamento atingido; volta quando houver espaco. Registros omitidos: "+dropped:fault==Fault.Error?"Falha de gravacao; nova tentativa automatica. Registros omitidos: "+dropped:"Ativo | "+(bytes/1048576.0).ToString("F1",CultureInfo.InvariantCulture)+" MB acumulados";}}
  public static string Root {get{lock(Sync)return root;}}
  public static Fault Problem {get{lock(Sync)return fault;}}
  public static bool Stopped {get{return Problem!=Fault.None;}}
  // Above this mark the closed files are compressed early instead of waiting for the hour.
  public static bool Tight {get{lock(Sync)return fault==Fault.Full||bytes>Quota*.85;}}
  // Every period without records of this session, the open one included.
  public static string[] Gaps {get{lock(Sync)return fault==Fault.None?Closed.ToArray():Closed.Concat(new[]{Gap(DateTime.MinValue)}).ToArray();}}
  static string Gap(DateTime end){Func<DateTime,string> at=d=>d.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);return at(gapStart)+" a "+(end==DateTime.MinValue?"agora":at(end))+" UTC, "+(gapCause==Fault.Full?"limite de armazenamento":"falha de gravacao")+", "+gapLost+" registros omitidos";}static Fault gapCause;
  public static double UsedMb {get{lock(Sync)return bytes/1048576.0;}}
  // Hours until the limit at the pace of this session, before compression. Null in the first 10 minutes, when the pace means nothing.
  public static double? HoursLeft {get{lock(Sync){double h=(DateTime.UtcNow-started).TotalHours;return root==null||h<1/6.0||written<=0?(double?)null:Math.Max(0,Quota-bytes)/(written/h);}}}
  internal static void Freed(long size){lock(Sync)bytes-=size;}
  public static void Init(string path){lock(Sync){try{root=path;Directory.CreateDirectory(root);session=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N").Substring(0,8);Directory.CreateDirectory(Path.Combine(root,session));started=DateTime.UtcNow;written=0;dropped=0;fault=Fault.None;Pending.Clear();Closed.Clear();Writers.Clear();Parts.Clear();bytes=Directory.GetFiles(root,"*.csv",SearchOption.AllDirectories).Concat(Directory.GetFiles(root,"*.csv.gz",SearchOption.AllDirectories)).Sum(f=>new FileInfo(f).Length);}catch{Fail(Fault.Error,0);}}}
  // Long texts are cut, and say so. FullText is the exception: configurations and holder lists only make sense whole.
  public const int CellLimit=4000;
  public static string Cell(object value){if(value==null)return "";var full=value as FullText;string s=full!=null?full.Text:value is DateTime?(((DateTime)value)==DateTime.MinValue?"":Utc((DateTime)value).ToString("o",CultureInfo.InvariantCulture)):Convert.ToString(value,CultureInfo.InvariantCulture);if(full==null&&s.Length>CellLimit)s=s.Substring(0,CellLimit)+" [cortado: "+(s.Length-CellLimit)+" caracteres]";s=s.Replace("\r"," ").Replace("\n"," ");if(Formula(s)&&!(value is double||value is int||value is long||value is decimal))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
  // Every time inside the program is UTC. One that lost its mark is UTC too, and never the time of the computer: that moved it by three hours in Brazil.
  public static DateTime Utc(DateTime at){return at.Kind==DateTimeKind.Unspecified?DateTime.SpecifyKind(at,DateTimeKind.Utc):at.ToUniversalTime();}
  // A sheet runs a cell that starts with one of these, even after spaces.
  public static bool Formula(string s){int i=0;while(i<s.Length&&(char.IsWhiteSpace(s[i])||char.IsControl(s[i])||s[i]=='\uFEFF'))i++;return i<s.Length&&"=+@-".IndexOf(s[i])>=0||s.Length>0&&(s[0]=='\t'||s[0]=='\r');}
  internal static Func<DateTime> Now=()=>DateTime.UtcNow; // the time of a line; only the tests change it
  // True only when the line was accepted. The disk confirms it on the next Flush.
  public static bool Write(string file,string header,params object[] values){bool ok=WriteLine(file,header,values);Moments.Logged(file,values);return ok;}
  static bool WriteLine(string file,string header,object[] values){lock(Sync){
   if(root==null)return false;if(!Ready()){dropped++;gapLost++;return false;}
   try{
    string line=string.Join(",",new[]{Cell(Now()),Cell(session)}.Concat(values.Select(Cell)));
    long length=Encoding.UTF8.GetByteCount(line)+2;
    if(bytes+length>Quota){Fail(Fault.Full,1);return false;}
    StreamWriter w;int part=Parts.ContainsKey(file)?Parts[file]:1;
    if(Writers.TryGetValue(file,out w)&&w.BaseStream.Length>PartLimit){Writers.Remove(file);Pending.Remove(file);w.Dispose();part++;w=null;}
    if(w==null||!Writers.ContainsKey(file)){Parts[file]=part;string name=file+(part==1?"":"-"+part)+".csv";var fn=Path.Combine(root,session,name);w=new StreamWriter(new FileStream(fn,FileMode.Append,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));Writers[file]=w;if(w.BaseStream.Length==0)w.WriteLine("data_utc,sessao,"+header);}
    int waiting;Pending.TryGetValue(file,out waiting);Pending[file]=waiting+1;w.WriteLine(line);bytes+=length;written+=length;
    return DateTime.UtcNow-lastFlush<=TimeSpan.FromSeconds(2)||FlushLocked();
   }catch{Fail(Fault.Error,Writers.ContainsKey(file)&&Pending.ContainsKey(file)?0:1);return false;}
  }}
  // Stops the recording. The files of the session are closed and the next lines go to new parts: a line cut by the fault stays alone at the end
  // of its file, and what is closed can be compressed.
  static void Fail(Fault why,int lost){
   foreach(var w in Writers.ToArray()){
    try{if(Broken!=null&&Broken(w.Key))throw new IOException("teste");w.Value.Dispose();}catch{why=Fault.Error;int n;if(Pending.TryGetValue(w.Key,out n))lost+=n;try{w.Value.BaseStream.Dispose();}catch{}}
    Parts[w.Key]=(Parts.ContainsKey(w.Key)?Parts[w.Key]:1)+1;}Writers.Clear();Pending.Clear();
   if(fault==Fault.None){gapStart=DateTime.UtcNow;gapLost=0;}fault=gapCause=why;dropped+=lost;gapLost+=lost;retryAt=DateTime.UtcNow+Retry;
  }
  // Recording comes back only when its own cause is over: space below the mark, or a real write that the disk accepted.
  static bool Ready(){
   if(fault==Fault.None)return true;if(fault==Fault.Full){if(bytes>Quota-Math.Min(16777216L,Quota/20))return false;}
   else{if(DateTime.UtcNow<retryAt)return false;retryAt=DateTime.UtcNow+Retry;string probe=null;try{if(Broken!=null&&Broken("teste-gravacao"))throw new IOException("teste");string dir=Path.Combine(root,session);Directory.CreateDirectory(dir);probe=Path.Combine(dir,"teste-gravacao.tmp");using(var s=new FileStream(probe,FileMode.Create,FileAccess.Write,FileShare.None)){s.Write(new byte[4096],0,4096);s.Flush(true);}File.Delete(probe);}catch{try{if(probe!=null&&File.Exists(probe))File.Delete(probe);}catch{}return false;}}
   var from=gapStart;long lost=gapLost;var cause=gapCause;string text=Gap(DateTime.UtcNow);fault=Fault.None;Closed.Add(text);if(Closed.Count>200)Closed.RemoveAt(0);
   Write("lacunas","inicio_utc,fim_utc,causa,registros_omitidos",from,DateTime.UtcNow,cause==Fault.Full?"limite de armazenamento":"falha de gravacao",lost);return fault==Fault.None;
  }
  // Tries to bring the recording back without losing a line when it is not possible yet.
  public static bool Resume(){lock(Sync)return root!=null&&Ready();}
  internal static Func<string,bool> Broken; // only the tests set it: the disk refuses this file
  static bool FlushLocked(){
   lastFlush=DateTime.UtcNow;foreach(var w in Writers.ToArray())try{if(Broken!=null&&Broken(w.Key))throw new IOException("teste");w.Value.Flush();Pending.Remove(w.Key);}catch{Fail(Fault.Error,0);return false;}return true;
  }
  // False when something given to the files was not accepted by the disk.
  public static bool Flush(){lock(Sync)return FlushLocked()&&fault==Fault.None;}
  public static void Close(){lock(Sync){FlushLocked();foreach(var w in Writers.Values)try{w.Dispose();}catch{}Writers.Clear();}}
  // Files are read outside the lock, up to the size they had at the start: the program keeps recording during an export.
  // The size of each file of the current session at one moment. What is recorded later, in these files or in new parts, stays out of the copy.
  public static LogCut Cut(){lock(Sync){
   FlushLocked();var c=new LogCut{Root=root};if(root==null)return c;c.Folder=Path.GetFullPath(Path.Combine(root,session));
   if(Directory.Exists(c.Folder))foreach(var f in Directory.GetFiles(c.Folder,"*",SearchOption.AllDirectories))c.Sizes[Path.GetFullPath(f)]=new FileInfo(f).Length;
   foreach(var w in Writers.Values){var f=w.BaseStream as FileStream;if(f!=null)c.Sizes[Path.GetFullPath(f.Name)]=f.Length;}return c;
  }}
  public static void Snapshot(string dest,LogCut cut=null){
   cut=cut??Cut();Directory.CreateDirectory(dest);if(cut.Root!=null&&Directory.Exists(cut.Root))LogArchive.Copy(cut.Root,dest,cut);
  }
  // The next line of this kind goes to the newest part of the session, even while nobody has it open.
  internal static bool IsCurrent(string path){lock(Sync){foreach(var p in Parts)if(string.Equals(Path.GetFullPath(Path.Combine(root,session,p.Key+(p.Value==1?"":"-"+p.Value)+".csv")),path,StringComparison.OrdinalIgnoreCase))return true;return false;}}
  internal static string[] OpenFiles(){lock(Sync)return Writers.Values.Select(w=>w.BaseStream as FileStream).Where(f=>f!=null).Select(f=>Path.GetFullPath(f.Name)).ToArray();}
  public static string Endpoint(string url){Uri u; if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "ND";return Regex.Replace(u.AbsolutePath,@"0x[0-9a-fA-F]{40,64}(,0x[0-9a-fA-F]{40,64})*","{id}");}
  public static string Ids(string url){Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";var safe=u.AbsolutePath+" "+string.Join(" ",u.Query.TrimStart('?').Split('&').Where(x=>x.StartsWith("contract_addresses=",StringComparison.Ordinal)||x.StartsWith("address=",StringComparison.Ordinal)));return string.Join("|",Regex.Matches(safe,@"0x[0-9a-fA-F]{40,64}").Cast<Match>().Select(m=>m.Value).Take(30));}
  public static string ErrorCode(Exception e){var r=e as RpcException;if(r!=null)return "RPC "+(r.Code.HasValue?"erro "+r.Code.Value.ToString(CultureInfo.InvariantCulture):"sem resultado")+(r.Cause==RpcCause.Behind?NotYetMark:"");var w=e as WebException;if(w!=null){var h=w.Response as HttpWebResponse;if(h!=null)return "HTTP "+(int)h.StatusCode;return w.Status.ToString();}return e.GetType().Name;}
  public static void Api(string provider,string endpoint,string ids,string status,long ms,int size,bool error,bool empty=false){lock(Sync){
   string key=provider+"|"+endpoint;ApiHealthRow h;if(!Health.TryGetValue(key,out h)){h=new ApiHealthRow{Provider=provider,Endpoint=endpoint};Health[key]=h;}
   h.Calls++;if(error)h.Failures++;if(Outcome(status,error,empty)==ApiOutcome.RateLimit)h.Limited++;if(empty)h.Empty++;h.TotalMs+=ms;if(ms>0){h.Http++;h.LastMs=ms;}h.Last=DateTime.UtcNow;h.LastStatus=status;var outcome=Outcome(status,error,empty);h.Take(outcome,ms,size,h.Last);if(status=="RPC OK / campo opcional ausente")h.OptionalGaps++;if(status=="RPC OK / sem eventos")h.NoEvents++;
   Write("api_health","fonte,endpoint,ids_publicos,status,latencia_ms,tamanho_resposta,erro,resposta_vazia,resultado",provider,endpoint,ids,status,ms,size,error,empty,OutcomeName(outcome));
  }}
  const string NotYetMark=" / bloco ainda indisponivel";
  public static ApiOutcome Outcome(string status,bool error,bool empty){
   status=status??"";if(status.EndsWith(NotYetMark,StringComparison.Ordinal))return ApiOutcome.NotYet;if(status.StartsWith("Cache",StringComparison.Ordinal))return ApiOutcome.Cache;if(status.Contains("sem HTTP"))return ApiOutcome.Avoided;
   if(status.StartsWith("RPC erro ",StringComparison.Ordinal)){int code;int.TryParse(status.Substring(9),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out code);return code==-32005||code==-32016||code==429?ApiOutcome.RateLimit:code<=-32600&&code>=-32602||code==-32700?ApiOutcome.BadRequest:ApiOutcome.ProviderError;}
   if(status=="RPC sem resultado")return ApiOutcome.ProviderError;if(status=="HTTP 429"||status.EndsWith(": codigo 4029",StringComparison.Ordinal))return ApiOutcome.RateLimit;if(status=="NameResolutionFailure"||status=="ProxyNameResolutionFailure")return ApiOutcome.Dns;
   if(error)return status.StartsWith("HTTP ",StringComparison.Ordinal)?ApiOutcome.HttpError:status=="Timeout"||status=="RequestCanceled"?ApiOutcome.Timeout:status=="ArgumentException"||status=="FormatException"||status=="Exception"||status=="InvalidOperationException"?ApiOutcome.Insufficient:ApiOutcome.NoAnswer;
   if(status=="RPC parcial")return empty?ApiOutcome.Empty:ApiOutcome.Partial;if(status=="RPC OK / sem eventos")return ApiOutcome.NoEvents;if(status.Contains("conteudo insuficiente"))return ApiOutcome.Insufficient;return empty?ApiOutcome.Empty:ApiOutcome.Usable;
  }
  public static string OutcomeName(ApiOutcome o){switch(o){case ApiOutcome.Usable:return "util";case ApiOutcome.Partial:return "parcial";case ApiOutcome.Empty:return "vazia";case ApiOutcome.Insufficient:return "conteudo insuficiente";case ApiOutcome.HttpError:return "erro HTTP";case ApiOutcome.Timeout:return "tempo esgotado";case ApiOutcome.NoAnswer:return "sem resposta";case ApiOutcome.Cache:return "cache";case ApiOutcome.NoEvents:return "valida sem eventos";case ApiOutcome.BadRequest:return "erro de parametros";case ApiOutcome.ProviderError:return "erro do provedor";case ApiOutcome.RateLimit:return "limite de requisicoes";case ApiOutcome.Dns:return "falha de DNS";case ApiOutcome.NotYet:return "bloco ainda indisponivel";default:return "evitada";}}
  public static ApiHealthRow[] ApiRows(){lock(Sync)return Health.Values.Select(h=>new ApiHealthRow{Provider=h.Provider,Endpoint=h.Endpoint,Calls=h.Calls,Failures=h.Failures,Limited=h.Limited,Empty=h.Empty,TotalMs=h.TotalMs,Http=h.Http,LastMs=h.LastMs,Last=h.Last,LastStatus=h.LastStatus,Sent=h.Sent,Answered=h.Answered,Usable=h.Usable,Partial=h.Partial,Insufficient=h.Insufficient,HttpErrors=h.HttpErrors,Timeouts=h.Timeouts,NoAnswer=h.NoAnswer,Cached=h.Cached,Avoided=h.Avoided,OptionalGaps=h.OptionalGaps,NoEvents=h.NoEvents,BadRequests=h.BadRequests,ProviderErrors=h.ProviderErrors,Dns=h.Dns,NotYet=h.NotYet,Bytes=h.Bytes,LastValid=h.LastValid,Samples=new Queue<float>(h.Samples)}).OrderByDescending(h=>h.Failures).ThenByDescending(h=>h.Calls).ToArray();}
  internal static Action<Token,string> QuoteSeen; // the exit study listens here, and changes nothing
  public static void Quote(Token t,string context){var seen=QuoteSeen;if(seen!=null)seen(t,context);Moments.Quote(t,context);Write("quotes","contexto,ca,par,dex,fonte,cotacao_utc,preco,mc,liquidez,vol5m,buy5m,sell5m,variacao5m,tipo_pool,identidade_valida",context,t.Address,t.Pair,t.Dex,t.Source,t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Buys,t.Sells,t.Change,PoolIdentity.Kind(t),ObservationResearch.MarketQuote(t));}
  public static void Audit(Token t,string kind){Write("security_audit","tipo,ca,par,dex,consulta_goplus_utc,honeypot,mint,blacklist,cannot_sell_all,buy_tax,sell_tax,holders,top_eoa,dev,lp,campos,consulta_alt_utc,alt_ok,alt_honeypot,alt_buy_tax,alt_sell_tax,alt_critical,holders_alt_utc,holders_alt_top,goplus_status,alt_status,holders_alt_status,chain_utc,transferencias,recipients,creator_overlap,peak_block,chart_utc,candles,estrutura,goplus_recebido,contradicoes",kind,t.Address,t.Pair,t.Dex,t.SecuritySeen,t.Honey,t.Mint,t.Blacklist,t.CannotSell,t.BuyTax,t.SellTax,t.Holders,t.Top,t.Dev,t.LP,t.SecurityFields,t.AltSeen,t.RecentAlt,t.AltHoney,t.AltBuyTax,t.AltSellTax,t.AltCritical,t.HolderAltSeen,t.HolderAltTop,t.RecentSecurity?"Recente":string.IsNullOrEmpty(t.SecurityIssue)?"ND":"Falha",t.RecentAlt?"Simulacao recente":t.AltSeen==DateTime.MinValue?"ND":"Incompleta",t.HolderAltTop.HasValue?"Amostra":"ND",t.ChainSeen,t.TransferEvents,t.RecentRecipients,t.CreatorOverlap,t.PeakBlockShare,t.ChartSeen,t.CandleCount,t.Structure,t.GoPlus==null?null:t.GoPlus.ToString(),string.Join(" | ",DataTrace.Contradictions(t).Select(c=>c.Text)));}
 }
 public static class DiagnosticZip {
  // Calls the standard .NET Framework 4.5+ ZIP implementation without requiring a new compiler reference in the installed updater.
  static Type ZipType(){var t=Type.GetType("System.IO.Compression.ZipFile, System.IO.Compression.FileSystem, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",true);return t;}
  // Older .NET 4 targets write "folder\file" inside the ZIP, which other systems read as one odd name. This switch asks for the standard slash.
  static bool slash;static void Standard(){if(slash)return;slash=true;try{var c=typeof(object).Assembly.GetType("System.AppContext");if(c!=null)c.GetMethod("SetSwitch",new[]{typeof(string),typeof(bool)}).Invoke(null,new object[]{"Switch.System.IO.Compression.ZipFile.UseBackslash",false});}catch{}}
  public static void Create(string path,string zip){Standard();ZipType().GetMethod("CreateFromDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{path,zip});}
  // Reads the finished ZIP back and compares every file with its source, byte by byte. Throws when anything is missing, extra or different.
  public static void Verify(string path,string zip){
   int n=0;Each(zip,(name,size,open)=>{string f=Path.Combine(path,name.Replace('/',Path.DirectorySeparatorChar));if(!File.Exists(f)||new FileInfo(f).Length!=size)throw new InvalidDataException("ZIP diferente da origem");using(var a=open())using(var b=File.OpenRead(f))if(!Same(a,b))throw new InvalidDataException("ZIP diferente da origem");n++;});
   if(n!=Directory.GetFiles(path,"*",SearchOption.AllDirectories).Length)throw new InvalidDataException("ZIP incompleto");
  }
  static bool Same(Stream a,Stream b){var x=new byte[65536];var y=new byte[65536];while(true){int n=Fill(a,x),m=Fill(b,y);if(n!=m)return false;if(n==0)return true;for(int i=0;i<n;i++)if(x[i]!=y[i])return false;}}
  static int Fill(Stream s,byte[] b){int n=0;while(n<b.Length){int r=s.Read(b,n,b.Length-n);if(r<=0)break;n+=r;}return n;}
  // The files inside a ZIP: name with "/", size and content. By reflection for the same reason as above.
  public static void Each(string zip,Action<string,long,Func<Stream>> use){
   using(var z=(IDisposable)ZipType().GetMethod("OpenRead",new[]{typeof(string)}).Invoke(null,new object[]{zip}))foreach(var e in (System.Collections.IEnumerable)z.GetType().GetProperty("Entries").GetValue(z,null)){
    var t=e.GetType();string name=((string)t.GetProperty("FullName").GetValue(e,null)).Replace('\\','/');if(name.EndsWith("/",StringComparison.Ordinal))continue;var entry=e;use(name,(long)t.GetProperty("Length").GetValue(e,null),()=>(Stream)t.GetMethod("Open",Type.EmptyTypes).Invoke(entry,null));
   }
  }
  public static void Extract(string zip,string path){ZipType().GetMethod("ExtractToDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{zip,path});}
 }
}
