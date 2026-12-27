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
 public sealed class ApiHealthRow {public string Provider,Endpoint,LastStatus;public int Calls,Failures,Limited,Empty,Http;public double TotalMs,LastMs;public DateTime Last;}
 public static class DiagnosticsLog {
  static readonly object Sync=new object();
  static string root,session;static bool stopped;static long bytes,dropped;
  static readonly Dictionary<string,StreamWriter> Writers=new Dictionary<string,StreamWriter>();
  static readonly Dictionary<string,int> Parts=new Dictionary<string,int>();
  static readonly Dictionary<string,ApiHealthRow> Health=new Dictionary<string,ApiHealthRow>();
  static DateTime lastFlush;
  public static string Session {get{lock(Sync)return session??"ND";}}
  public static long Dropped {get{lock(Sync)return dropped;}}
  public static string State {get{lock(Sync)return root==null?"Nao inicializado":stopped?"Limite de armazenamento / falha; registros omitidos: "+dropped:"Ativo | "+(bytes/1048576.0).ToString("F1",CultureInfo.InvariantCulture)+" MB acumulados";}}
  public static void Init(string path){lock(Sync){try{root=path;Directory.CreateDirectory(root);session=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N").Substring(0,8);Directory.CreateDirectory(Path.Combine(root,session));bytes=Directory.GetFiles(root,"*.csv",SearchOption.AllDirectories).Sum(f=>new FileInfo(f).Length);}catch{stopped=true;}}}
  public static string Cell(object value){if(value==null)return "";string s=value is DateTime?(((DateTime)value)==DateTime.MinValue?"":((DateTime)value).ToUniversalTime().ToString("o",CultureInfo.InvariantCulture)):Convert.ToString(value,CultureInfo.InvariantCulture);if(s.Length>1500)s=s.Substring(0,1500);s=s.Replace("\r"," ").Replace("\n"," ");if(s.TrimStart().Length>0&&"=+@-\t".IndexOf(s.TrimStart()[0])>=0&&!(value is double||value is int||value is long||value is decimal))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
  public static void Write(string file,string header,params object[] values){lock(Sync){
   if(root==null)return;if(stopped){dropped++;return;}
   try{
    string line=string.Join(",",new[]{Cell(DateTime.UtcNow),Cell(session)}.Concat(values.Select(Cell)));
    long length=Encoding.UTF8.GetByteCount(line)+2;
    if(bytes+length>1073741824L){stopped=true;dropped++;FlushLocked();return;}
    StreamWriter w;int part=Parts.ContainsKey(file)?Parts[file]:1;
    if(Writers.TryGetValue(file,out w)&&w.BaseStream.Length>33554432L){w.Dispose();Writers.Remove(file);part++;w=null;}
    if(w==null||!Writers.ContainsKey(file)){Parts[file]=part;string name=file+(part==1?"":"-"+part)+".csv";var fn=Path.Combine(root,session,name);w=new StreamWriter(new FileStream(fn,FileMode.Append,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));Writers[file]=w;if(w.BaseStream.Length==0)w.WriteLine("data_utc,sessao,"+header);}
    w.WriteLine(line);bytes+=length;
    if(DateTime.UtcNow-lastFlush>TimeSpan.FromSeconds(2))FlushLocked();
   }catch{stopped=true;dropped++;}
  }}
  static void FlushLocked(){foreach(var w in Writers.Values)try{w.Flush();}catch{stopped=true;}lastFlush=DateTime.UtcNow;}
  public static void Flush(){lock(Sync)FlushLocked();}
  public static void Close(){lock(Sync){FlushLocked();foreach(var w in Writers.Values)try{w.Dispose();}catch{}Writers.Clear();}}
  public static void Snapshot(string dest){lock(Sync){FlushLocked();Directory.CreateDirectory(dest);if(root!=null&&Directory.Exists(root))foreach(var dir in Directory.GetDirectories(root)){var sub=Path.Combine(dest,Path.GetFileName(dir));Directory.CreateDirectory(sub);foreach(var f in Directory.GetFiles(dir,"*.csv"))File.Copy(f,Path.Combine(sub,Path.GetFileName(f)),true);}}}
  public static string Endpoint(string url){Uri u; if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "ND";return Regex.Replace(u.AbsolutePath,@"0x[0-9a-fA-F]{40,64}(,0x[0-9a-fA-F]{40,64})*","{id}");}
  public static string Ids(string url){Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";var safe=u.AbsolutePath+" "+string.Join(" ",u.Query.TrimStart('?').Split('&').Where(x=>x.StartsWith("contract_addresses=",StringComparison.Ordinal)||x.StartsWith("address=",StringComparison.Ordinal)));return string.Join("|",Regex.Matches(safe,@"0x[0-9a-fA-F]{40,64}").Cast<Match>().Select(m=>m.Value).Take(30));}
  public static string ErrorCode(Exception e){var w=e as WebException;if(w!=null){var h=w.Response as HttpWebResponse;if(h!=null)return "HTTP "+(int)h.StatusCode;return w.Status.ToString();}return e.GetType().Name;}
  public static void Api(string provider,string endpoint,string ids,string status,long ms,int size,bool error,bool empty=false){lock(Sync){
   string key=provider+"|"+endpoint;ApiHealthRow h;if(!Health.TryGetValue(key,out h)){h=new ApiHealthRow{Provider=provider,Endpoint=endpoint};Health[key]=h;}
   h.Calls++;if(error)h.Failures++;if(status=="HTTP 429")h.Limited++;if(empty)h.Empty++;h.TotalMs+=ms;if(ms>0){h.Http++;h.LastMs=ms;}h.Last=DateTime.UtcNow;h.LastStatus=status;
   Write("api_health","fonte,endpoint,ids_publicos,status,latencia_ms,tamanho_resposta,erro,resposta_vazia",provider,endpoint,ids,status,ms,size,error,empty);
  }}
  public static ApiHealthRow[] ApiRows(){lock(Sync)return Health.Values.Select(h=>new ApiHealthRow{Provider=h.Provider,Endpoint=h.Endpoint,Calls=h.Calls,Failures=h.Failures,Limited=h.Limited,Empty=h.Empty,TotalMs=h.TotalMs,Http=h.Http,LastMs=h.LastMs,Last=h.Last,LastStatus=h.LastStatus}).OrderByDescending(h=>h.Failures).ThenByDescending(h=>h.Calls).ToArray();}
  public static void Quote(Token t,string context){Write("quotes","contexto,ca,par,dex,fonte,cotacao_utc,preco,mc,liquidez,vol5m,buy5m,sell5m,variacao5m,tipo_pool,identidade_valida",context,t.Address,t.Pair,t.Dex,t.Source,t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Buys,t.Sells,t.Change,PoolIdentity.Kind(t),ObservationResearch.MarketQuote(t));}
  public static void Audit(Token t,string kind){Write("security_audit","tipo,ca,par,dex,consulta_goplus_utc,honeypot,mint,blacklist,cannot_sell_all,buy_tax,sell_tax,holders,top_eoa,dev,lp,campos,consulta_alt_utc,alt_ok,alt_honeypot,alt_buy_tax,alt_sell_tax,alt_critical,holders_alt_utc,holders_alt_top,goplus_status,alt_status,holders_alt_status,chain_utc,transferencias,recipients,creator_overlap,peak_block,chart_utc,candles,estrutura",kind,t.Address,t.Pair,t.Dex,t.SecuritySeen,t.Honey,t.Mint,t.Blacklist,t.CannotSell,t.BuyTax,t.SellTax,t.Holders,t.Top,t.Dev,t.LP,t.SecurityFields,t.AltSeen,t.RecentAlt,t.AltHoney,t.AltBuyTax,t.AltSellTax,t.AltCritical,t.HolderAltSeen,t.HolderAltTop,t.RecentSecurity?"Recente":string.IsNullOrEmpty(t.SecurityIssue)?"ND":"Falha",t.RecentAlt?"Simulacao recente":t.AltSeen==DateTime.MinValue?"ND":"Incompleta",t.HolderAltTop.HasValue?"Amostra":"ND",t.ChainSeen,t.TransferEvents,t.RecentRecipients,t.CreatorOverlap,t.PeakBlockShare,t.ChartSeen,t.CandleCount,t.Structure);}
 }
 public static class DiagnosticZip {
  // Calls the standard .NET Framework 4.5+ ZIP implementation without requiring a new compiler reference in the installed updater.
  static Type ZipType(){var t=Type.GetType("System.IO.Compression.ZipFile, System.IO.Compression.FileSystem, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",true);return t;}
  public static void Create(string path,string zip){ZipType().GetMethod("CreateFromDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{path,zip});}
  public static void Extract(string zip,string path){ZipType().GetMethod("ExtractToDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{zip,path});}
 }
}
