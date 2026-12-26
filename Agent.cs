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
 public sealed class ApiHealthRow {public string Provider,Endpoint,LastStatus;public int Calls,Failures,Limited,Empty;public double TotalMs;public DateTime Last;}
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
   h.Calls++;if(error)h.Failures++;if(status=="HTTP 429")h.Limited++;if(empty)h.Empty++;h.TotalMs+=ms;h.Last=DateTime.UtcNow;h.LastStatus=status;
   Write("api_health","fonte,endpoint,ids_publicos,status,latencia_ms,tamanho_resposta,erro,resposta_vazia",provider,endpoint,ids,status,ms,size,error,empty);
  }}
  public static ApiHealthRow[] ApiRows(){lock(Sync)return Health.Values.Select(h=>new ApiHealthRow{Provider=h.Provider,Endpoint=h.Endpoint,Calls=h.Calls,Failures=h.Failures,Limited=h.Limited,Empty=h.Empty,TotalMs=h.TotalMs,Last=h.Last,LastStatus=h.LastStatus}).OrderByDescending(h=>h.Failures).ThenByDescending(h=>h.Calls).ToArray();}
  public static void Quote(Token t,string context){Write("quotes","contexto,ca,par,dex,fonte,cotacao_utc,preco,mc,liquidez,vol5m,buy5m,sell5m,variacao5m,tipo_pool,identidade_valida",context,t.Address,t.Pair,t.Dex,t.Source,t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Buys,t.Sells,t.Change,PoolIdentity.Kind(t),ObservationResearch.MarketQuote(t));}
  public static void Audit(Token t,string kind){Write("security_audit","tipo,ca,par,dex,consulta_goplus_utc,honeypot,mint,blacklist,cannot_sell_all,buy_tax,sell_tax,holders,top_eoa,dev,lp,campos,consulta_alt_utc,alt_ok,alt_honeypot,alt_buy_tax,alt_sell_tax,alt_critical,holders_alt_utc,holders_alt_top,goplus_status,alt_status,holders_alt_status,chain_utc,transferencias,recipients,creator_overlap,peak_block,chart_utc,candles,estrutura",kind,t.Address,t.Pair,t.Dex,t.SecuritySeen,t.Honey,t.Mint,t.Blacklist,t.CannotSell,t.BuyTax,t.SellTax,t.Holders,t.Top,t.Dev,t.LP,t.SecurityFields,t.AltSeen,t.RecentAlt,t.AltHoney,t.AltBuyTax,t.AltSellTax,t.AltCritical,t.HolderAltSeen,t.HolderAltTop,t.RecentSecurity?"Recente":string.IsNullOrEmpty(t.SecurityIssue)?"ND":"Falha",t.RecentAlt?"Simulacao recente":t.AltSeen==DateTime.MinValue?"ND":"Incompleta",t.HolderAltTop.HasValue?"Amostra":"ND",t.ChainSeen,t.TransferEvents,t.RecentRecipients,t.CreatorOverlap,t.PeakBlockShare,t.ChartSeen,t.CandleCount,t.Structure);}
 }
 public static class DiagnosticZip {
  // Calls the standard .NET Framework 4.5+ ZIP implementation without requiring a new compiler reference in the installed updater.
  static Type ZipType(){var t=Type.GetType("System.IO.Compression.ZipFile, System.IO.Compression.FileSystem, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",true);return t;}
  public static void Create(string path,string zip){ZipType().GetMethod("CreateFromDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{path,zip});}
  public static void Extract(string zip,string path){ZipType().GetMethod("ExtractToDirectory",new[]{typeof(string),typeof(string)}).Invoke(null,new object[]{zip,path});}
 }
 public class ShadowStudy {
  public string Experiment;public string Id,Profile,Address,Pair,Dex,Source,Symbol,Reason,Config,Barrier="Nao observado";public Dictionary<string,string> RelatedProfiles=new Dictionary<string,string>();
  public DateTime Started,LastQuote,LastAttempt,RetryAt;public DateTime LastDirect;public int MissingStreak;public double Entry,Amount,Gas,Fee,Slip,TP,SL,MaxRaw,MinRaw;public double? BuyTax,SellTax,EntryLiq,Qty,LastRaw,LastNet;public bool Gap,Complete,Extreme;
  public int Samples,Misses;public Dictionary<string,double?> Raw=new Dictionary<string,double?>(),Net=new Dictionary<string,double?>();public Dictionary<string,string> Quality=new Dictionary<string,string>();public Dictionary<string,DateTime> HorizonQuote=new Dictionary<string,DateTime>();
  public static readonly int[] Horizons={5,15,30,60,120};
  public string Key {get{return Profile+"|"+ObservationResearch.Key(Address,Pair,Dex);}}
  public static ShadowStudy Start(string profile,Token t,string reason,string config,double amount,double gas,double fee,double slip,double tp,double sl,DateTime now){
   var a=new ShadowStudy{Id=Guid.NewGuid().ToString("N"),Profile=profile,Address=t.Address,Pair=t.Pair,Dex=t.Dex,Source=t.Source,Symbol=t.Symbol,Reason=reason,Config=config,Started=now,LastQuote=t.Seen,Entry=t.Price.Value,Amount=amount,Gas=gas,Fee=fee,Slip=slip,TP=tp,SL=sl,BuyTax=t.EffectiveBuyTax,SellTax=t.EffectiveSellTax,EntryLiq=t.Liquidity};
   if(a.BuyTax>=0&&a.BuyTax<100&&a.SellTax>=0&&a.SellTax<100&&amount>0&&gas>=0&&fee>=0&&fee<100&&slip>=0&&slip<100&&ObservationResearch.Positive(t.Liquidity)){double net=PaperMath.Buy(amount,gas,fee,slip,a.BuyTax,t.Liquidity);if(net>0)a.Qty=net/a.Entry;}
   return a;
  }
  public bool Apply(Token t,DateTime now){
   if(Complete)return false;bool changed=false;double? raw=null,net=null;string quality=null;
   if(t!=null&&ObservationResearch.SamePair(Pair,Dex,t)&&string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&t.Source==Source&&ObservationResearch.MarketQuote(t)&&t.Seen>LastQuote&&t.Seen>=Started&&now-t.Seen<=TimeSpan.FromSeconds(60)&&t.Seen<=Started.AddMinutes(125)){
    raw=(t.Price.Value/Entry-1)*100;if(!double.IsInfinity(raw.Value)&&!double.IsNaN(raw.Value)){
     if(t.Seen-LastQuote>TimeSpan.FromSeconds(90))Gap=true;LastQuote=t.Seen;Samples++;LastRaw=raw;LastNet=null;changed=true;
     if(raw<=-99||raw>=900){quality="Extremo bruto nao validado";Extreme=true;Gap=true;}
     else if(!(t.Volume>0)||!(t.Buys+t.Sells>0)){quality="Atividade nao confirmada";Gap=true;}
     else{quality="Bruto amostral";MaxRaw=Math.Max(MaxRaw,raw.Value);MinRaw=Math.Min(MinRaw,raw.Value);
      if(Qty.HasValue&&SellTax.HasValue&&t.Liquidity>0){net=(PaperMath.Sell(Qty.Value*t.Price.Value,Gas,Fee,Slip,SellTax,t.Liquidity,false)/Amount-1)*100;LastNet=net;}
      if(Barrier=="Nao observado"&&net.HasValue&&(net.Value>=TP||net.Value<=-SL))Barrier=Gap?"Indeterminado: lacunas":net.Value>=TP?"TP primeiro observado":"SL primeiro observado";
     }
    }
   }
   foreach(int h in Horizons){string k=h.ToString(CultureInfo.InvariantCulture);if(Quality.ContainsKey(k))continue;var target=Started.AddMinutes(h);var end=target.AddMinutes(h<=15?2:5);
    if(raw.HasValue&&quality!=null&&t.Seen>=target&&t.Seen<=end){Raw[k]=raw;Net[k]=net;Quality[k]=quality;HorizonQuote[k]=t.Seen;changed=true;}
    else if(now>end){Raw[k]=null;Net[k]=null;Quality[k]="Sem cotacao na janela";Misses++;changed=true;}
   }
   if(Quality.Count==Horizons.Length){Complete=true;if(Barrier=="Nao observado"&&(!Qty.HasValue||Gap||Samples==0))Barrier="Indeterminado: custos/cotacoes";changed=true;}
   return changed;
  }
 }

 public static class PoolIdentity {
  public static bool Id32(string pair,string dex){return pair!=null&&Regex.IsMatch(pair,@"^0x[0-9a-fA-F]{64}$")&&(dex??"").IndexOf("uniswap",StringComparison.OrdinalIgnoreCase)>=0;}
  public static bool Research(string pair,string dex){return !string.IsNullOrWhiteSpace(dex)&&(PublicApi.IsAddress(pair)||Id32(pair,dex));}
  public static string Kind(Token t){if(t==null)return "ND";return Kind(t.Address,t.Pair,t.Dex,t.Liquidity);}
  public static string Kind(string ca,string pair,string dex,double? liq){
   if(PublicApi.IsAddress(ca)&&string.Equals(pair,ca+":4meme",StringComparison.OrdinalIgnoreCase))return "Curva Four.meme";
   if(Id32(pair,dex))return "Pool ID 32 bytes";
   if(PublicApi.IsAddress(pair)&&!string.Equals(ca,pair,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(dex)&&ObservationResearch.Positive(liq))return "Pool com liquidez";
   return "Sem liquidez/ID";
  }
  public static bool Executable(Token t){return Kind(t)=="Pool com liquidez";}
 }
 public sealed class HolderProof {
  public string Address,Pair,Dex,Block,Issue,CreatorAddress,State="ND";public DateTime Seen;
  public double? Top,ProviderTop,Supply,CreatorBalance,OtherContracts,ExactPool,Burn;public int Verified,EOAs,Contracts;
  public string Classification;
  public bool Fresh(Token t){return State=="Verificado"&&string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&string.Equals(CreatorAddress,t.Creator,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(Pair,Dex,t)&&Seen!=DateTime.MinValue&&DateTime.UtcNow-Seen<=TimeSpan.FromMinutes(5)&&Top>=0&&Top<=100;}
 }
 // Empty: true = zero or residual balance, false = has balance, null = unknown. Seen = time of the oldest block used.
 public sealed class PoolProof {public bool? Empty;public bool Residual;public double? Reserve,Decimals;public string Quote,Block,Issue;public DateTime Seen;}
 public sealed class PermissionProof {
  public string Address,Block,Owner,Implementation,Admin,Issue,Selectors;public DateTime Seen;public bool? Paused;public bool HasCode,NoCode,Proxy;
  public bool Fresh(Token t){return string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&Seen!=DateTime.MinValue&&DateTime.UtcNow-Seen<=TimeSpan.FromMinutes(5);}
  bool Answered{get{return HasCode||NoCode;}}
  // The newest answer. A failed attempt never replaces an answer that is still fresh.
  public static PermissionProof Newest(PermissionProof a,PermissionProof b){
   if(a==null||b==null)return a??b;var last=a.Seen>=b.Seen?a:b;var other=last==a?b:a;return !last.Answered&&other.Answered&&DateTime.UtcNow-other.Seen<=TimeSpan.FromMinutes(5)?other:last;}
 }
 public sealed class PriceProof {
  public string Address,Pair,Dex,State;public DateTime Seen,PrimarySeen;public double? Primary,Secondary,PrimaryLiq,SecondaryLiq;
  public bool Recent(Token t){return string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(Pair,Dex,t)&&Seen!=DateTime.MinValue&&DateTime.UtcNow-Seen<=TimeSpan.FromMinutes(2);}
  public bool Valid(Token t){return Recent(t)&&State=="Preco corroborado (bruto)"&&ObservationResearch.Positive(t.Price)&&ObservationResearch.Positive(t.Liquidity)&&ObservationResearch.Positive(Secondary)&&ObservationResearch.Positive(SecondaryLiq)&&Math.Abs(t.Price.Value/Secondary.Value-1)<=.15&&t.Liquidity/SecondaryLiq>=.5&&t.Liquidity/SecondaryLiq<=2;}
 }
 public static class MultiEvidence {
  public static bool BurnAddress(string a){return a!=null&&Regex.IsMatch(a,@"^0x0{36}(0000|dead)$",RegexOptions.IgnoreCase);}
  public static bool AddressEquals(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  public static double? UInt256(object value){string s=value as string;if(s==null||!Regex.IsMatch(s,@"^0x[0-9a-fA-F]{64}$"))return null;double x=0;foreach(char c in s.Substring(2))x=x*16+Convert.ToInt32(c.ToString(),16);return x;}
  public static string WordAddress(object v){string s=v as string;if(s==null||!Regex.IsMatch(s,@"^0x0{24}[0-9a-fA-F]{40}$"))return null;return "0x"+s.Substring(26).ToLowerInvariant();}
  public static bool CodeResult(object v){string s=v as string;return s!=null&&Regex.IsMatch(s,@"^0x(?:[0-9a-fA-F]{2})*$");}
  public static bool BalanceMatches(double actual,double reported,double supply){return actual>=0&&reported>=0&&supply>0&&actual<=supply&&reported<=supply&&Math.Abs(actual-reported)<=Math.Max(supply*1e-8,reported*.05);}
  public static string TopSource(Token t){return t.Top.HasValue?(t.HolderVerified!=null&&t.HolderVerified.Fresh(t)?"GoPlus + RPC/Honeypot":"GoPlus"):t.HolderVerified!=null&&t.HolderVerified.Fresh(t)?"Honeypot + RPC":"ND";}
  public static string QuoteGate(Token t){return t.ConfirmedPrice!=null&&t.ConfirmedPrice.Valid(t)?null:t.ConfirmedPrice!=null&&t.ConfirmedPrice.Recent(t)?"Cotacao: divergencia / confirmacao nao valida":"Cotacao: aguardando fonte independente";}
 }

 public class Token {
  public Candle[] Bars;public List<LinkRow> Links; public DateTime LinksAt;

  public string Address, Pair, Symbol, Name, Dex, Narrative, Source;
  public double? Price, MC, Liquidity, Volume, Change, Age, Buys, Sells, Top, Bundle, Insider, Dev, BuyTax, SellTax, LP;
  public int? Honey, Mint, Blacklist, CannotSell;
  public int? Holders;
  public DateTime Seen; public DateTime SecuritySeen;
  public string ManualSource, Creator, ChainEvidence, NarrativeEvidence, SecurityIssue, SecurityFields, HolderAltIssue;
  public HolderProof HolderVerified;public PermissionProof Permission;public PriceProof ConfirmedPrice;
  public double? EffectiveTop {get{var other=HolderVerified!=null&&HolderVerified.Fresh(this)?HolderVerified.Top:null;return Top.HasValue&&other.HasValue?(double?)Math.Max(Top.Value,other.Value):Top??other;}}
  public DateTime HolderAltSeen;public double? HolderAltTop;public void CopyHolderAlt(Token t){HolderAltSeen=t.HolderAltSeen;HolderAltTop=t.HolderAltTop;HolderAltIssue=t.HolderAltIssue;HolderVerified=t.HolderVerified;}
  public int? RecentRecipients, PeakBlockRecipients, CreatorRecipients;
  public DateTime ChainSeen;
  public double? VolumeGrowth,VolumeBase,FallbackSellTax;public DateTime VolumeBaseSeen;public string OwnerRisks,OwnerMissing;
  // Growth always uses the current volume against a sample 25s to 5min old. Two samples are kept so that the base is renewed without
  // reusing a previous result: until build 516 a reading up to 25s old was carried over, hiding a collapse in volume.
  public double? VolumeNext;public DateTime VolumeNextSeen;
  public void CarryVolume(Token old){
   VolumeGrowth=VolumeBase=VolumeNext=null;VolumeBaseSeen=VolumeNextSeen=DateTime.MinValue;if(!string.Equals(Pair,old.Pair,StringComparison.OrdinalIgnoreCase))return;
   VolumeBase=old.VolumeBase;VolumeBaseSeen=old.VolumeBaseSeen;VolumeNext=old.VolumeNext;VolumeNextSeen=old.VolumeNextSeen;
   if(VolumeNextSeen==DateTime.MinValue){VolumeNext=old.Volume;VolumeNextSeen=old.Seen;}
   if(Seen-VolumeNextSeen>=TimeSpan.FromSeconds(25)){VolumeBase=VolumeNext;VolumeBaseSeen=VolumeNextSeen;VolumeNext=old.Volume;VolumeNextSeen=old.Seen;}
   if(!Volume.HasValue)return;
   if(VolumeBaseSeen==DateTime.MinValue){VolumeGrowth=old.VolumeGrowth;return;}
   if(Seen-VolumeBaseSeen<=TimeSpan.FromMinutes(5)&&VolumeBase>0)VolumeGrowth=(Volume.Value/VolumeBase.Value-1)*100;
  }
  public double? NarrativeScore;
  public bool? Migrated;
  public DateTime MigrationSeen, ChartSeen;
  public string MigrationEvidence, ChartEvidence, Structure, ChartPair;
  public double? FibRetracement, VolumeRatio, Uniformity, Support, Resistance, CreatorOverlap;
  public int? MultiRecipientTx, TransferEvents;
  public double? PeakBlockShare, RepeatedRecipientShare;
  public int CandleCount;
  public bool FreshMigration {get{return DateTime.UtcNow-MigrationSeen<TimeSpan.FromMinutes(10);}}
  public bool FreshChart {get{return DateTime.UtcNow-ChartSeen<TimeSpan.FromMinutes(5)&&string.Equals(ChartPair,Pair,StringComparison.OrdinalIgnoreCase);}}

  public double Opportunity {get{
   if(DateTime.UtcNow-Seen>TimeSpan.FromMinutes(2))return 0;
   return Math.Round(Component(Liquidity,50000,25)+Component(Volume,10000,25)+Component(Change,30,20)+
    (Buys.HasValue&&Sells.HasValue&&Buys+Sells>0?Math.Max(0,Math.Min(1,(Buys.Value/(Buys.Value+Sells.Value)-0.5)*2))*20:0)+Component(VolumeGrowth,100,10));
  }}
  public double? Risk {get{
   if(Blocked||Mint==1||Blacklist==1)return 100;
   if(!RecentSecurity)return null;
   double value=0;
   value+=(EffectiveHoney==0&&CannotSell==0&&Mint==0&&Blacklist==0)?0:35;
   value+=EffectiveTop.HasValue?Component(EffectiveTop,65,15):15;
   value+=Dev.HasValue?Component(Dev,25,15):15;
   value+=EffectiveBuyTax.HasValue&&EffectiveSellTax.HasValue&&EffectiveBuyTax>=0&&EffectiveSellTax>=0?Component(EffectiveBuyTax+EffectiveSellTax,10,15):15;
   value+=Liquidity.HasValue?Inverse(Liquidity,50000,10):10;
   value+=RecentChain&&PeakBlockRecipients.HasValue?Component(PeakBlockRecipients,8,10):10;
   return Math.Round(value);
  }}
  public int DataCoverage {get{
   bool market=DateTime.UtcNow-Seen<TimeSpan.FromMinutes(2);
   return (market&&Price.HasValue?5:0)+(market&&Liquidity.HasValue?10:0)+(market&&Volume.HasValue?10:0)+(market&&Change.HasValue?5:0)+(market&&Buys.HasValue&&Sells.HasValue?10:0)
    +(RecentSecurity&&EffectiveHoney.HasValue&&CannotSell.HasValue?15:0)+(RecentSecurity&&Mint.HasValue&&Blacklist.HasValue?10:0)+(RecentSecurity&&EffectiveTop.HasValue?10:0)+(RecentSecurity&&Dev.HasValue?10:0)+(EffectiveBuyTax.HasValue&&EffectiveSellTax.HasValue?10:0)+(RecentChain&&RecentRecipients.HasValue?5:0);
  }}

  public DateTime AltSeen;public string AltPair,AltDex,AltIssue;public int? AltHoney;public double? AltBuyTax,AltSellTax;public bool AltSimulation,AltCritical;
  public bool SameAltPair {get{return ObservationResearch.SamePair(AltPair,AltDex,this);}}
  public bool RecentAlt {get{return SameAltPair&&DateTime.UtcNow-AltSeen<TimeSpan.FromMinutes(5)&&AltSimulation;}}
  public int? EffectiveHoney {get{return Honey==1||(SameAltPair&&AltHoney==1)?1:RecentSecurity&&Honey==0?0:RecentAlt?AltHoney:null;}}
  public double? EffectiveBuyTax {get{return MaxTax(RecentSecurity?BuyTax:null,RecentAlt?AltBuyTax:null);}}
  public double? EffectiveSellTax {get{return MaxTax(RecentSecurity?SellTax:null,RecentAlt?AltSellTax:null)??FallbackSellTax;}}
  static double? MaxTax(double? a,double? b){return a.HasValue&&b.HasValue?(double?)Math.Max(a.Value,b.Value):a??b;}
  public bool NeedsAlternative {get{return !RecentAlt&&(!RecentSecurity||Honey!=0||CannotSell!=0||Mint!=0||Blacklist!=0||!BuyTax.HasValue||!SellTax.HasValue);}}
  public void CopyAlternative(Token t){AltSeen=t.AltSeen;AltPair=t.AltPair;AltDex=t.AltDex;AltIssue=t.AltIssue;AltHoney=t.AltHoney;AltBuyTax=t.AltBuyTax;AltSellTax=t.AltSellTax;AltSimulation=t.AltSimulation;AltCritical=t.AltCritical;}
  public bool RecentSecurity {get{return DateTime.UtcNow-SecuritySeen<TimeSpan.FromMinutes(5);}}
  public bool RecentChain {get{return DateTime.UtcNow-ChainSeen<TimeSpan.FromMinutes(5);}}
  public List<string> HolderRows = new List<string>();
  public Token Copy(){var t=(Token)MemberwiseClone();t.HolderRows=new List<string>(HolderRows);return t;}
  public bool Blocked { get { return Honey==1||CannotSell==1||SellTax>=50||(Permission!=null&&Permission.Fresh(this)&&Permission.Paused==true)||(SameAltPair&&(AltCritical||AltHoney==1||AltSellTax>=50)); } }
  public double Score { get { if(Blocked)return 0; return Math.Round(Component(Liquidity,50000,20)+Component(Volume,10000,20)+(Change.HasValue?Math.Min(1,Math.Max(0,(Change.Value+10)/40))*10:0)+Inverse(Top,65,15)+Inverse(Dev,25,10)+(Honey==0?10:0)+(BuyTax.HasValue&&SellTax.HasValue?Math.Max(0,10-BuyTax.Value-SellTax.Value):0)+(RecentChain&&RecentRecipients.HasValue?5:0)); } }
  public int Coverage { get { return (Liquidity.HasValue?20:0)+(Volume.HasValue?20:0)+(Change.HasValue?10:0)+(Top.HasValue?15:0)+(Dev.HasValue?10:0)+(Honey.HasValue?10:0)+(BuyTax.HasValue&&SellTax.HasValue?10:0)+(RecentChain&&RecentRecipients.HasValue?5:0); } }
  static double Component(double? x,double max,int w){return x.HasValue?Math.Max(0,Math.Min(1,x.Value/max))*w:0;}
  static double Inverse(double? x,double max,int w){return x.HasValue?Math.Max(0,Math.Min(1,1-x.Value/max))*w:0;}
 }
 public sealed class ProfileLimits{
  public double MinMC,MaxMC,MinAge,MaxAge;public int MaxPositions;
  public bool Valid(){return MinMC>=0&&MaxMC>=MinMC&&MaxMC>0&&MaxMC<=1000000000&&MinAge>=0&&MaxAge>=MinAge&&MaxAge>0&&MaxAge<=5256000&&MaxPositions>=1&&MaxPositions<=20;}
  public string Key(){return string.Join("/",new[]{MinMC,MaxMC,MinAge,MaxAge,(double)MaxPositions}.Select(x=>x.ToString("R",CultureInfo.InvariantCulture)));}
  public string Gate(Token t){
   if(!ObservationResearch.Positive(t.MC))return "Market cap nao verificado";
   if(t.MC<MinMC)return "Market cap abaixo do minimo";
   if(t.MC>MaxMC)return "Market cap acima do maximo";
   if(!t.Age.HasValue||t.Age<0||double.IsNaN(t.Age.Value)||double.IsInfinity(t.Age.Value))return "Idade do pool nao verificada";
   if(t.Age<MinAge)return "Pool jovem demais";
   if(t.Age>MaxAge)return "Pool acima da idade maxima";
   return null;
  }
 }
 public sealed class ProfileSettings{
  public Dictionary<string,ProfileLimits> Profiles=new Dictionary<string,ProfileLimits>();public int SharedMax=3;
  public static ProfileSettings Defaults(){var z=new ProfileSettings();z.Profiles["Conservador"]=new ProfileLimits{MinMC=30000,MaxMC=5000000,MinAge=15,MaxAge=10080,MaxPositions=1};z.Profiles["Moderado"]=new ProfileLimits{MinMC=20000,MaxMC=2000000,MinAge=5,MaxAge=4320,MaxPositions=1};z.Profiles["Agressivo"]=new ProfileLimits{MinMC=10000,MaxMC=1000000,MinAge=0,MaxAge=1440,MaxPositions=1};return z;}
  public bool Valid(){return SharedMax>=1&&SharedMax<=20&&Profiles!=null&&PaperProfile.All.All(x=>Profiles.ContainsKey(x.Name)&&Profiles[x.Name]!=null&&Profiles[x.Name].Valid());}
  public string Key(){return SharedMax.ToString(CultureInfo.InvariantCulture)+"|"+string.Join("|",PaperProfile.All.Select(p=>p.Short+":"+Profiles[p.Name].Key()));}
  public PaperProfile Best(Token t){return PaperProfile.All.FirstOrDefault(p=>p.MarketGate(t)==null&&Profiles[p.Name].Gate(t)==null);}
 }
 public static class PortfolioRules {
  public const string Shared="Carteira unica";
  public const string Lab="Auto (3 perfis)";
  public static string[] Active(string choice){return choice==Shared?new[]{Shared}:choice==Lab?PaperProfile.All.Select(p=>p.Name).ToArray():PaperProfile.Find(choice)!=null?new[]{choice}:new string[0];}
  public static bool Already(Book b,string ca){return b.Positions.Any(p=>string.Equals(p.Address,ca,StringComparison.OrdinalIgnoreCase))||b.History.Any(t=>t.Side=="Compra virtual"&&string.Equals(t.Address,ca,StringComparison.OrdinalIgnoreCase));}
  public static int Unique(IEnumerable<Book> books){return books.SelectMany(b=>b.Positions).Select(p=>p.Address).Where(a=>!string.IsNullOrEmpty(a)).Distinct(StringComparer.OrdinalIgnoreCase).Count();}
  public static string Band(double? mc){return !ObservationResearch.Positive(mc)?"ND":mc<30000?"< 30k":mc<100000?"30k - 100k":mc<300000?"100k - 300k":mc<1000000?"300k - 1M":mc<5000000?"1M - 5M":">= 5M";}
 }
 public sealed class PaperProfile {
  public readonly string Name, Short;public readonly double MinLiq,MinVol,MinScore;
  PaperProfile(string name,string label,double liq,double vol,double score){Name=name;Short=label;MinLiq=liq;MinVol=vol;MinScore=score;}
  public static readonly PaperProfile[] All={new PaperProfile("Conservador","C",10000,500,55),new PaperProfile("Moderado","M",5000,250,45),new PaperProfile("Agressivo","A",3000,150,35)};
  public static PaperProfile Find(string name){return All.FirstOrDefault(p=>p.Name==name);}
  public string MarketGate(Token t){
   if(t==null||!(t.Price>0)||DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2))return "Cotacao desatualizada";
   if(t.Blocked||t.Mint==1||t.Blacklist==1)return "Alerta critico contrato";
   if(!PoolIdentity.Executable(t))return "Cotacao: "+PoolIdentity.Kind(t)+" (somente pesquisa)";
   if(!ObservationResearch.MarketQuote(t))return "Cotacao: preco / liquidez nao verificavel";
   if(!t.Volume.HasValue)return "Volume 5m nao verificado";
   if(t.Liquidity<MinLiq)return "Liquidez abaixo de "+MinLiq.ToString("F0");
   if(t.Volume<MinVol)return "Volume 5m abaixo de "+MinVol.ToString("F0");
   if(!t.Change.HasValue||!t.Buys.HasValue||!t.Sells.HasValue)return "Momentum: dados ausentes";
   if(t.Change<=0||t.Buys<=t.Sells)return "Momentum nao confirmado";
   if(t.Opportunity<MinScore)return "Oportunidade abaixo de "+MinScore.ToString("F0");
   return null;
  }
  // Mandatory contract checks, the same for automatic and manual orders. An unknown answer blocks, like a bad one.
  // KnownGate = what the sources already answered; it also picks which contracts are worth asking the RPC about.
  public static string ContractGate(Token t){return KnownGate(t)??RpcWait(t);}
  // No answer is neither approval nor proof against the contract: the entry waits and the scanner asks again.
  public static string RpcWait(Token t){return t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.HasCode?null:"Aguardando confirmacao do contrato no RPC";}
  public static string KnownGate(Token t){
   if(t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.NoCode)return "Alerta critico: endereco sem contrato na BNB Chain";
   if(t.Blocked||t.Mint==1||t.Blacklist==1)return "Alerta critico contrato";
   if(!t.RecentSecurity)return string.IsNullOrEmpty(t.SecurityIssue)?"Aguardando auditoria GoPlus":"Falha de fonte GoPlus";
   if(!string.IsNullOrEmpty(t.OwnerRisks))return "Alerta critico contrato: "+t.OwnerRisks;
   var absent=Missing(t);
   if(absent.Length>0)return "Permissoes nao verificadas: "+string.Join(", ",absent);
   if(!string.IsNullOrEmpty(t.OwnerMissing))return "Permissoes nao verificadas: "+t.OwnerMissing;
   if(!t.EffectiveBuyTax.HasValue||!t.EffectiveSellTax.HasValue)return "Impostos nao verificados";
   if(t.EffectiveBuyTax>5||t.EffectiveSellTax>5||t.EffectiveBuyTax<0||t.EffectiveSellTax<0)return "Impostos acima de 5% ou invalidos";
   if(t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.Paused==true)return "Alerta critico: paused no RPC";
   if(t.Permission!=null&&t.Permission.Fresh(t)&&t.Permission.Proxy&&(t.SecurityFields??"").Contains("proxy=0"))return "Divergencia: proxy RPC / GoPlus";
   return null;
  }
  // Contract checks plus the concentration limits chosen for the automatic strategies.
  public static string SecurityGate(Token t,double topLimit,double devLimit){
   string contract=KnownGate(t);if(contract!=null)return contract;
   if(!t.EffectiveTop.HasValue||!t.Dev.HasValue)return "Distribuicao insuficiente: "+(!t.EffectiveTop.HasValue?"Top EOA ":"")+(!t.Dev.HasValue?"creator":"");
   if(t.EffectiveTop>topLimit||t.Dev>devLimit)return "Concentracao acima do limite";
   if(t.HolderVerified!=null&&t.HolderVerified.Fresh(t)){
    if(t.Top.HasValue&&Math.Abs(t.Top.Value-t.HolderVerified.Top.Value)>5)return "Divergencia Top EOA";
    if(t.HolderVerified.OtherContracts>topLimit)return "Concentracao em contratos nao classificados";
    if(t.HolderVerified.CreatorBalance.HasValue&&Math.Abs(t.Dev.Value-t.HolderVerified.CreatorBalance.Value)>2)return "Divergencia creator GoPlus/RPC";
   }
   if(t.HolderVerified!=null&&t.HolderVerified.State=="ND / divergencia"&&t.HolderVerified.Issue!=null&&t.HolderVerified.Issue.IndexOf("diverge",StringComparison.OrdinalIgnoreCase)>=0&&DateTime.UtcNow-t.HolderVerified.Seen<TimeSpan.FromMinutes(5))return "Divergencia de holders verificada";
   return null;
  }
  public static string[] Missing(Token t){var fields=new List<string>();if(t.EffectiveHoney!=0)fields.Add("honeypot");if(t.CannotSell!=0)fields.Add("cannot_sell_all");if(t.Mint!=0)fields.Add("mint");if(t.Blacklist!=0)fields.Add("blacklist");return fields.ToArray();}
 }
 public class Position { public double? LastSellTax; public int MaxMinutes; public double? EntryPrice,EntryTop,EntryVolume; public string Address,Symbol,Thesis; public double Qty,Cost; public DateTime Created; public string CalibrationKey, Strategy, EntryPair, EntryDex, Engine; public double InitialCost, Proceeds, PeakPnl, EntryLiquidity; public double? EntryMC; public string EntryProfile; public bool Partial; }
 public class Trade { public double? MinutesHeld; public string Side,Symbol,Thesis,Address; public double Amount; public double? Pnl; public DateTime Time; public string CalibrationKey; public bool? OutcomeWin; public string Strategy, Engine, Pair, QuoteSource; public double? OutcomePnl, EntryMC; public string EntryProfile; }
 public class CalibrationStats {
  public int N, Wins;
  public double Rate {get{return N>0?100.0*Wins/N:0;}}
  public double Lower {get{if(N==0)return 0;double p=(double)Wins/N,z=1.96,z2=z*z;return 100*(p+z2/(2*N)-z*Math.Sqrt((p*(1-p)+z2/(4*N))/N))/(1+z2/N);}}
  public string Display {get{return N<20?"ND ("+N+"/20)":Math.Round(Lower)+"% ("+N+")";}}
 }
 public class Observation {
  public string Address,Symbol,Reason,Strategy,Pair,Dex,Source,Engine,Kind,Category,State30,State120,Last30Issue,Last120Issue,PoolKind,SecurityDetail,Cross30,Cross120;
  public double? CrossPrice30,CrossPrice120,DecisionPrice;public DateTime CrossSeen30,CrossSeen120,DecisionQuoteSeen;
  public DateTime Time,QuoteSeen,Evaluated30,Evaluated120,DecisionTime;public double Price,Opportunity;public double? Risk,Narrative,Return30,Return120,Liquidity,Volume,MarketCap,PoolAge;public bool Miss30,Miss120;
 }
 public class PendingPaper {public string Address,Strategy,Symbol,Pair,Dex,Source,Config,PoolKind,SecurityDetail,Id,ParentId,EntryProfile; public double? MarketCap,PoolAge;public double? Buys,Sells;public double Price,Opportunity;public double? Risk,Narrative,Liquidity,Volume;public DateTime Time,QuoteSeen;}
 public sealed class QuoteBatch{
  public readonly List<Token> Rows=new List<Token>(),Empty=new List<Token>();public readonly HashSet<string> Failed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);public readonly HashSet<string> Requested=new HashSet<string>(StringComparer.OrdinalIgnoreCase);public readonly List<string> Errors=new List<string>();
 }
 public static class ObservationResearch {
  public const string CurrentEngine="V7.3";
  public static bool ProvenanceEngine(string engine){return engine==CurrentEngine||engine=="V7.2"||engine=="V7.0"||engine=="V6.0"||engine=="V5.9"||engine=="V5.8"||engine=="V5.7"||engine=="V5.6"||engine=="V5.5"||engine=="V5.4";}
  public static bool Positive(double? n){return n.HasValue&&n.Value>0&&!double.IsNaN(n.Value)&&!double.IsInfinity(n.Value);}
  public static string Key(string ca,string pair,string dex){return (ca??"").ToLowerInvariant()+"|"+(pair??"").ToLowerInvariant()+"|"+(dex??"").ToLowerInvariant();}
  public static string Key(Token t){return Key(t.Address,t.Pair,t.Dex);}
  public static bool SamePair(string pair,string dex,Token t){return t!=null&&PoolIdentity.Research(pair,dex)&&string.Equals(pair,t.Pair,StringComparison.OrdinalIgnoreCase)&&string.Equals(dex,t.Dex,StringComparison.OrdinalIgnoreCase);}
  public static bool MarketQuote(Token t){return t!=null&&PublicApi.IsAddress(t.Address)&&PoolIdentity.Research(t.Pair,t.Dex)&&!string.Equals(t.Address,t.Pair,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(t.Source)&&Positive(t.Price)&&Positive(t.Liquidity);}
  public static bool Comparable(Observation o){return ProvenanceEngine(o.Engine)&&PublicApi.IsAddress(o.Address)&&(PublicApi.IsAddress(o.Pair)||(o.Engine==CurrentEngine||o.Engine=="V7.2"||o.Engine=="V7.0"||o.Engine=="V6.0"||o.Engine=="V5.9"||o.Engine=="V5.8"||o.Engine=="V5.7"||o.Engine=="V5.6")&&PoolIdentity.Id32(o.Pair,o.Dex))&&!string.IsNullOrWhiteSpace(o.Dex)&&!string.IsNullOrWhiteSpace(o.Source)&&Positive(o.Price)&&Positive(o.Liquidity)&&o.QuoteSeen!=DateTime.MinValue&&o.QuoteSeen<=o.Time&&o.Time-o.QuoteSeen<=TimeSpan.FromMinutes(2);}
  public static string Id(Observation o){return (o.Address??"").ToLowerInvariant()+"|"+o.Time.ToUniversalTime().Ticks+"|"+(o.Kind??"legado")+"|"+(o.Reason??"");}
  public static string Category(string reason){
   if(string.IsNullOrEmpty(reason))return "Elegivel";
   if(reason.StartsWith("Falha de fonte"))return "Falha de fonte";
   if(reason.StartsWith("COMPRA VIRTUAL"))return "Compra virtual";
   if(reason.StartsWith("Observando"))return "Observacao previa";
   if(reason.StartsWith("Ordem virtual"))return "Ordem em fila";
   if(reason.Contains("GoPlus")||reason.Contains("nao verificado")||reason.Contains("nao verificadas")||reason.Contains("dados ausentes")||reason.StartsWith("Aguardando evidencias")||reason.StartsWith("Aguardando candles")||reason.Contains("nao verificados")||reason.Contains("nao verificadas")||reason.Contains("insuficiente")&&reason.Contains("Distribuicao"))return reason.StartsWith("Falha")?"Falha de fonte":"Dados pendentes";
   if(reason.Contains("Cotacao")||reason.Contains("cotacao")||reason.Contains("Par original")||reason.Contains("Par de origem"))return "Cotacao / qualidade";
   if(reason.Contains("cancelada")||reason.Contains("latencia")||reason.Contains("desvio")||reason.Contains("Desvio")||reason.Contains("fill")||reason.Contains("Ordem duplicada")||reason.Contains("Simulacao rejeitada"))return "Execucao simulada";
   if(reason.Contains("contrato")||reason.Contains("Concentracao")||reason.Contains("Impostos")||reason.Contains("creator")||reason.Contains("indicio"))return "Risco";
   if(reason.Contains("Limite")||reason.Contains("Saldo")||reason.Contains("Ja operado"))return "Limite / carteira";
   return "Filtro estrategico";
  }
  public static bool Due(Observation o,int mins,DateTime now){return Comparable(o)&&!(mins==30?o.Return30.HasValue||o.Miss30:o.Return120.HasValue||o.Miss120)&&now>=o.Time.AddMinutes(mins)&&now<=o.Time.AddMinutes(mins+5);}
  public static DateTime Deadline(Observation o,DateTime now){return Due(o,30,now)?o.Time.AddMinutes(35):o.Time.AddMinutes(125);}
  public static string State(Observation o,int mins){
   var state=mins==30?o.State30:o.State120;if(!string.IsNullOrEmpty(state))return state;
   if(!ProvenanceEngine(o.Engine))return (mins==30?o.Return30.HasValue:o.Return120.HasValue)?"Legado: sem proveniencia":"Legado: sem par registrado";
   return mins==30?o.Miss30?"Sem cotacao":o.Return30.HasValue?"Bruto":"Pendente":o.Miss120?"Sem cotacao":o.Return120.HasValue?"Bruto":"Pendente";
  }
  public static bool GoodState(string state){return state=="Comparavel (bruto)";}
  public static bool MissedRunner(Observation o){return (o.Kind=="Observacao"||o.Kind=="Ordem perdida")&&o.Return30>=30&&GoodState(State(o,30));}
  public static void Attempt(Observation o,int mins,DateTime now,Token t,string issue){
   bool done=mins==30?o.Return30.HasValue||o.Miss30:o.Return120.HasValue||o.Miss120;if(done)return;
   DateTime from=o.Time.AddMinutes(mins),to=from.AddMinutes(5);
   if(!Comparable(o)){if(now>to){if(mins==30){o.Miss30=true;o.State30="Sem proveniencia / par / liquidez inicial";}else{o.Miss120=true;o.State120="Sem proveniencia / par / liquidez inicial";}}return;}
   if(t!=null&&SamePair(o.Pair,o.Dex,t)&&string.Equals(t.Address,o.Address,StringComparison.OrdinalIgnoreCase)&&string.Equals(t.Source,o.Source,StringComparison.Ordinal)&&MarketQuote(t)&&t.Seen>=from&&t.Seen<=to&&t.Seen>o.QuoteSeen){
    double ratio=t.Price.Value/o.Price,ret=(ratio-1)*100;
    if(!double.IsNaN(ret)&&!double.IsInfinity(ret)){
     string quality=ratio<=.01||ratio>=10?"Movimento extremo: verificar":t.Price.Value==o.Price?"Preco igual: negocio nao confirmado":!(t.Volume>0)||!(t.Buys+t.Sells>0)?"Atividade nao confirmada":"Comparavel (bruto)";
     if(mins==30){o.Return30=ret;o.State30=quality;o.Evaluated30=t.Seen;}else{o.Return120=ret;o.State120=quality;o.Evaluated120=t.Seen;}return;
    }
   }
   if(now>=from&&!string.IsNullOrWhiteSpace(issue)){if(mins==30)o.Last30Issue=issue;else o.Last120Issue=issue;}
   if(now>to){if(mins==30){o.Miss30=true;o.State30="Sem cotacao: "+(o.Last30Issue??"janela expirada");}else{o.Miss120=true;o.State120="Sem cotacao: "+(o.Last120Issue??"janela expirada");}}
  }
  public static void Expire(Observation o,DateTime now){Attempt(o,30,now,null,null);Attempt(o,120,now,null,null);}
 }
 // Immutable-by-hour archive; idempotent atomic replacements, not a rotating row-count limit.
 public static class ObservationArchive {
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=16000000};}
  // An unreadable line (power loss during a write) is skipped, never invented. bad = how many were skipped.
  static List<Observation> Lines(string file,out int bad){
   var rows=new List<Observation>();bad=0;var ser=Serializer();
   foreach(var line in File.ReadLines(file)){if(string.IsNullOrWhiteSpace(line))continue;Observation o=null;try{o=ser.Deserialize<Observation>(line);}catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}if(o==null||string.IsNullOrWhiteSpace(o.Address))bad++;else rows.Add(o);}
   return rows;
  }
  public static IEnumerable<Observation> Read(string root){
   if(!Directory.Exists(root))yield break;int bad;
   foreach(var file in Directory.GetFiles(root,"*.ndjson").OrderBy(x=>x,StringComparer.Ordinal))foreach(var o in Lines(file,out bad))yield return o;
  }
  public static int MoveFinished(string root,List<Observation> live,DateTime now){
   var old=live.Where(o=>o.Time<now.AddMinutes(-130)).ToArray();if(old.Length==0)return 0;
   // A row is only moved after both deadlines are past; never discard pending results to free space.
   Directory.CreateDirectory(root);var ser=Serializer();
   foreach(var bucket in old.GroupBy(o=>o.Time.ToUniversalTime().ToString("yyyyMMdd-HH",CultureInfo.InvariantCulture))){
    string path=Path.Combine(root,bucket.Key+".ndjson"),tmp=path+".tmp";var all=new Dictionary<string,Observation>(StringComparer.Ordinal);
    if(File.Exists(path)){int bad;foreach(var o in Lines(path,out bad))all[ObservationResearch.Id(o)]=o;if(bad>0)File.Copy(path,path+".corrompido",true);}
    foreach(var o in bucket){ObservationResearch.Expire(o,now);all[ObservationResearch.Id(o)]=o;}
    using(var w=new StreamWriter(tmp,false,new UTF8Encoding(false)))foreach(var o in all.Values.OrderBy(o=>o.Time))w.WriteLine(ser.Serialize(o));
    if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   }
   var ids=new HashSet<string>(old.Select(ObservationResearch.Id),StringComparer.Ordinal);
   return live.RemoveAll(o=>ids.Contains(ObservationResearch.Id(o)));
  }
  public static IEnumerable<Observation> All(string root,IEnumerable<Observation> live){
   // Live takes preference if a crash occurred after archive write but before book replacement.
   var active=live.GroupBy(ObservationResearch.Id,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Last(),StringComparer.Ordinal);var seen=new HashSet<string>(StringComparer.Ordinal);
   foreach(var o in Read(root)){string key=ObservationResearch.Id(o);if(!active.ContainsKey(key)&&seen.Add(key))yield return o;}
   foreach(var o in active.Values.OrderBy(o=>o.Time))if(seen.Add(ObservationResearch.Id(o)))yield return o;
  }
 }

 public class Candle {public long Time;public double Open,High,Low,Close,Volume;}
 public static class EvidenceResearch{
  public static double? Share(int numerator,int denominator){return denominator>0?(double?)(100.0*numerator/denominator):null;}
  public static string ChainGate(Token t){
   if(!t.RecentChain||!t.RecentRecipients.HasValue||!t.TransferEvents.HasValue)return "Aguardando evidencias BSC";
   if(t.TransferEvents<5||t.RecentRecipients<3)return "Amostra BSC pequena (<5 transferencias / 3 destinos)";
   if(!t.CreatorRecipients.HasValue||!t.CreatorOverlap.HasValue)return "Vinculos creator ainda nao verificados";
   if(t.CreatorOverlap>=25)return "Sobreposicao creator / destinatarios (indicio)";
   if(t.PeakBlockRecipients>=8&&t.PeakBlockShare>=50)return "Concentracao de destinatarios em bloco (indicio)";
   if(t.MultiRecipientTx>=3&&t.RepeatedRecipientShare>=50)return "Padrao repetido de destinatarios (indicio)";
   return null;
  }
  public static bool CostsFit(double amount,double gas,double fee,double slip,double? buyTax,double? sellTax,double? liquidity,double stop){
   if(amount<=0||!buyTax.HasValue||!sellTax.HasValue||!liquidity.HasValue||liquidity<=0)return false;
   double net=PaperMath.Buy(amount,gas,fee,slip,buyTax,liquidity);double back=PaperMath.Sell(net,gas,fee,slip,sellTax,liquidity,false);return net>0&&back>0&&(amount-back)/amount*100<stop;
  }
 }
 public static class ChartResearch{
  public static void Analyze(Token t,List<Candle> candles){
   var a=candles.OrderBy(x=>x.Time).GroupBy(x=>x.Time).Select(g=>g.First()).ToArray();t.CandleCount=a.Length;t.Structure="ND";t.ChartEvidence="Candles fechados de 1min: "+a.Length;
   if(a.Length<12)return;
   var prev=a.Skip(a.Length-12).Take(6).ToArray();var last=a.Skip(a.Length-6).ToArray();
   double ph=prev.Max(x=>x.High),pl=prev.Min(x=>x.Low),lh=last.Max(x=>x.High),ll=last.Min(x=>x.Low),close=last.Last().Close;
   t.Support=Math.Min(pl,ll);t.Resistance=Math.Max(ph,lh);
   t.Structure=lh>ph&&ll>pl?"Alta HH/HL":lh<ph&&ll<pl?"Baixa LH/LL":close>ph?"Rompimento alta":close<pl?"Rompimento baixa":"Lateral / indefinida";
   double pv=prev.Sum(x=>x.Volume);t.VolumeRatio=pv>0?(double?)(last.Sum(x=>x.Volume)/pv):null;
   if(lh>pl)t.FibRetracement=Math.Max(0,(lh-close)/(lh-pl)*100);else t.FibRetracement=null;
   var bodies=last.Select(x=>Math.Abs(x.Close-x.Open)/Math.Max(1e-30,x.Open)).Where(x=>x>0).ToArray();
   if(bodies.Length>=5){double avg=bodies.Average();t.Uniformity=avg>0?(double?)(Math.Sqrt(bodies.Average(x=>(x-avg)*(x-avg)))/avg):null;}
   t.ChartEvidence+=" | janelas de 6min; estrutura aproximada, nao pivots confirmados. Uniformidade de corpos e apenas indicio.";
  }
 }
 public class EquityPoint {public DateTime Time;public double Value;}
 public class MarketSample {public int MaxMinutes;public DateTime Seen;public string Setup,Profile;public double? Volume,Buys,Sells;public string Address,Symbol,Pair,Dex;public double Price,Liquidity,Opportunity;public double? BuyTax,SellTax;public bool Blocked,Alert,Suspect;public List<string> Eligible=new List<string>();}
 // Tick = light capture of the 5s monitor (held, watched and queued tokens only). Schema 0 = captures made before build 516, without queue data.
 public class MarketFrame {public DateTime Time;public bool Tick;public int Schema;public string Key;public List<MarketSample> Rows=new List<MarketSample>();}
 public class ReplayResult {
  public string Strategy,Period;public int Closed,Wins,Open,Missing,Partials,Watched,Queued,Filled,Lost,Blind;public double Pnl,Equity,Initial,Drawdown;public bool Complete=true;
  public List<double> Outcomes=new List<double>();public Dictionary<string,int> Losses=new Dictionary<string,int>(),Exits=new Dictionary<string,int>();
 }
 public class ReplaySettings {
  public double Amount=5,Gas=.06,Fee=.8,Slip=1,Tolerance=1,TakeProfit=30,Stop=20,Trail=12,Exposure=15,MaxDrawdown=15,DailyLoss=10;public int MaxPositions=1,LossStreak=3;public bool Dynamic=true;
  // Costs get worse; the price tolerance does not, otherwise stress would accept orders the agent refuses.
  public ReplaySettings Stress(){var x=(ReplaySettings)MemberwiseClone();x.Gas*=1.5;x.Fee*=1.25;x.Slip=Math.Min(99,x.Slip*2);return x;}
 }
 // One rule set for the live paper book and the replay, so the two cannot drift apart.
 public static class ExitRules {
  public static double Whole(Position p,double sell){double initial=Math.Max(p.InitialCost,p.Cost);return (p.Proceeds+sell-initial)/initial*100;}
  public static string Close(Position p,double net,double whole,double? liquidity,bool alert,double minutes,double takeProfit,double stop,double trail,bool dynamicExit){
   if(alert)return "Alerta contrato";
   if(net<=-stop)return "Stop loss";
   if(minutes>=StudyRules.Duration(p.MaxMinutes))return "Prazo "+StudyRules.Duration(p.MaxMinutes)+"min";
   bool active=dynamicExit&&p.Strategy!=null;
   if(active&&p.EntryLiquidity>0&&liquidity.HasValue&&liquidity<p.EntryLiquidity*.5)return "Liquidez caiu mais de 50%";
   if(dynamicExit&&p.Partial&&whole<p.PeakPnl-trail)return "Trailing stop";
   if(!active&&net>=takeProfit)return "Take profit";
   return null;
  }
  public static bool TakePartial(Position p,double net,double takeProfit,bool dynamicExit){return dynamicExit&&p.Strategy!=null&&net>=takeProfit&&!p.Partial;}
 }
 public static class PaperMath{
  public static double Impact(double a,double? liq){return liq.HasValue&&liq>0?a/(liq.Value/2+a):1;}
  public static double Buy(double a,double gas,double fee,double slip,double? tax,double? liq){double net=Math.Max(0,a-gas-a*fee/100)*(1-slip/100)*(1-Math.Max(0,Math.Min(100,tax??0))/100);return net*(1-Impact(net,liq));}
  public static double Sell(double gross,double gas,double fee,double slip,double? tax,double? liq,bool blocked){if(blocked)return 0;return Math.Max(0,gross*(1-Impact(gross,liq))*(1-slip/100)*(1-Math.Max(0,Math.Min(100,tax??0))/100)-gross*fee/100-gas);}
  public static string FillFailure(DateTime queued,DateTime now,DateTime observed,double before,double? after,double tolerance,bool eligible,bool duplicate){
   if(duplicate)return "Ordem duplicada";
   if(now-queued>TimeSpan.FromMinutes(3))return "Expirou: latencia";
   if(!after.HasValue||after<=0||before<=0||observed<=queued||now-observed>TimeSpan.FromMinutes(2))return "Sem cotacao nova / desatualizada";
   if(!eligible)return "Setup mudou antes do fill";
   if(Math.Abs(after.Value/before-1)*100>tolerance)return "Desvio acima da tolerancia";
   return null;
  }
  public static double Drawdown(IEnumerable<double> series){double peak=0,dd=0;foreach(double value in series){peak=Math.Max(peak,value);if(peak>0)dd=Math.Max(dd,(peak-value)/peak*100);}return dd;}
  public static string Factor(IEnumerable<double> values){double win=values.Where(x=>x>0).Sum(),loss=-values.Where(x=>x<0).Sum();return loss>0?(win/loss).ToString("F2",CultureInfo.InvariantCulture):win>0?"Sem perdas":"ND";}
 }
 // Replays recorded point-in-time captures through the live sequence: watch, independent queue, fill, partial take profit and trailing.
 // No look-ahead and no forced terminal liquidation: a decision only uses quotes seen up to the capture being processed.
 public sealed class ReplayEngine {
  public const int Schema=2;
  readonly ReplaySettings cfg;readonly string name;readonly ReplayResult r;
  readonly List<Position> positions=new List<Position>();readonly HashSet<string> traded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,List<MarketSample>> quotes=new Dictionary<string,List<MarketSample>>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<Position,DateTime> priced=new Dictionary<Position,DateTime>();
  PendingPaper watch,order;bool watchSeen,orderSeen;double cash,highWater,dayPnl;int streak;DateTime now,day=DateTime.MinValue;
  ReplayEngine(string strategy,string period,ReplaySettings settings){name=strategy;cfg=settings;cash=highWater=strategy==PortfolioRules.Shared?300:100;r=new ReplayResult{Strategy=strategy,Period=period,Equity=cash,Initial=cash};}
  public static ReplayResult Run(IEnumerable<MarketFrame> input,string strategy,string period,ReplaySettings settings){
   var engine=new ReplayEngine(strategy,period,settings);foreach(var frame in input.OrderBy(x=>x.Time))engine.Step(frame);return engine.Finish();
  }
  void Step(MarketFrame frame){
   now=frame.Time;var local=now.ToLocalTime().Date;if(local!=day){day=local;dayPnl=0;streak=0;}
   foreach(var q in frame.Rows)if(q.Price>0||q.Suspect||q.Blocked)Keep(q);
   Exits();Fill();Confirm();if(!frame.Tick)Watch(frame);MarkEquity();
  }
  bool Recent(MarketSample q,int seconds){return q!=null&&q.Seen<=now&&now-q.Seen<=TimeSpan.FromSeconds(seconds);}
  static bool Same(MarketSample q,string pair,string dex){return string.Equals(q.Pair,pair,StringComparison.OrdinalIgnoreCase)&&string.Equals(q.Dex,dex,StringComparison.OrdinalIgnoreCase);}
  // Latest quote per exact pool; a token rarely has more than one.
  void Keep(MarketSample q){
   List<MarketSample> pools;if(!quotes.TryGetValue(q.Address,out pools))quotes[q.Address]=pools=new List<MarketSample>(1);
   for(int i=0;i<pools.Count;i++)if(Same(pools[i],q.Pair,q.Dex)){if(q.Seen>=pools[i].Seen)pools[i]=q;return;}pools.Add(q);
  }
  MarketSample Find(string address,string pair,string dex){
   List<MarketSample> pools;if(quotes.TryGetValue(address,out pools))foreach(var q in pools)if(Same(q,pair,dex))return q;return null;
  }
  static double? Tax(Position p,MarketSample q){return q.SellTax??p.LastSellTax;}
  MarketSample Quote(Position p){var q=Find(p.Address,p.EntryPair,p.EntryDex);return Recent(q,15)&&!q.Suspect&&(q.Blocked||q.Liquidity>0&&Tax(p,q).HasValue)?q:null;}
  double Sell(Position p,MarketSample q,double fraction){return PaperMath.Sell(p.Qty*fraction*q.Price,cfg.Gas,cfg.Fee,cfg.Slip,Tax(p,q),q.Liquidity,q.Blocked);}
  double? Mark(Position p){var q=Quote(p);return q==null?(double?)null:Sell(p,q,1);}
  void Exits(){
   foreach(var p in positions.ToArray()){
    var q=Quote(p);if(q==null)continue;
    if(now-priced[p]>TimeSpan.FromSeconds(60))r.Missing++;priced[p]=now;p.LastSellTax=Tax(p,q);
    double all=Sell(p,q,1),net=(all/p.Cost-1)*100,whole=ExitRules.Whole(p,all);
    string why=ExitRules.Close(p,net,whole,q.Liquidity,q.Alert,(now-p.Created).TotalMinutes,cfg.TakeProfit,cfg.Stop,cfg.Trail,cfg.Dynamic);
    if(why!=null){
     cash+=all;p.Proceeds+=all;dayPnl+=all-p.Cost;double total=p.Proceeds-p.InitialCost;streak=total<0?streak+1:0;
     r.Outcomes.Add(total);Count(r.Exits,why);positions.Remove(p);priced.Remove(p);continue;
    }
    if(ExitRules.TakePartial(p,net,cfg.TakeProfit,cfg.Dynamic)){double half=Sell(p,q,.5);cash+=half;p.Proceeds+=half;dayPnl+=half-p.Cost*.5;p.Qty*=.5;p.Cost*=.5;p.Partial=true;p.PeakPnl=whole;r.Partials++;}
    else if(cfg.Dynamic&&p.Partial&&whole>p.PeakPnl)p.PeakPnl=whole;
   }
  }
  // Same order as the live RiskStop: unpriced position, daily limit, exposure, drawdown.
  string Risk(){
   double value=cash,cost=0,loss=0;foreach(var p in positions){var mark=Mark(p);if(!mark.HasValue)return "Posicao sem cotacao recente";value+=mark.Value;cost+=Math.Max(p.Cost,mark.Value);loss+=Math.Min(0,mark.Value-p.Cost);}
   if(dayPnl+loss<=-cfg.DailyLoss||streak>=cfg.LossStreak)return "Limite diario ou sequencia de perdas";
   if(cost+cfg.Amount>cfg.Exposure)return "Limite de exposicao";
   double peak=Math.Max(highWater,cash+positions.Sum(p=>p.Cost));if(peak>0&&(1-value/peak)*100>=cfg.MaxDrawdown)return "Drawdown maximo";
   return null;
  }
  string Reject(MarketSample q){
   if(q.Suspect)return "Liquidez suspeita";if(!q.Eligible.Contains(name))return "Filtros deixaram de passar";if(!Recent(q,45))return "Preco antigo para entrada";
   string risk=Risk();if(risk!=null)return risk;
   return traded.Contains(q.Address)?"Ja operado neste livro":positions.Count>=cfg.MaxPositions?"Limite de posicoes":cash<cfg.Amount?"Saldo virtual insuficiente":null;
  }
  string Profile(MarketSample q){return name==PortfolioRules.Shared?q.Profile:name;}
  string Changed(PendingPaper w,MarketSample q){return Profile(q)!=w.EntryProfile?"Perfil mudou":q.Setup!=w.Strategy?"Setup mudou":null;}
  PendingPaper Plan(MarketSample q){return new PendingPaper{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Strategy=q.Setup,EntryProfile=Profile(q),Time=now,QuoteSeen=q.Seen,Price=q.Price,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells};}
  static void Count(Dictionary<string,int> map,string key){int n;map.TryGetValue(key,out n);map[key]=n+1;}
  // Blind = the window passed without any capture, so the live result is unknown; never counted as a fill.
  void Lose(string stage,string reason,bool seen){r.Lost++;if(!seen){r.Blind++;reason="sem captura na janela";}Count(r.Losses,stage+": "+reason);}
  void Fill(){
   if(order==null)return;
   if(now-order.Time>TimeSpan.FromSeconds(45)){Lose("Fila","expirou em 45s",orderSeen);order=null;return;}
   var q=Find(order.Address,order.Pair,order.Dex);if(q==null||q.Seen<=order.Time||!Recent(q,12))return;
   orderSeen=true;var w=order;order=null;
   string failure=Reject(q)??Changed(w,q)??PaperMath.FillFailure(w.Time,now,q.Seen,w.Price,q.Price,cfg.Tolerance,true,false);
   double net=PaperMath.Buy(cfg.Amount,cfg.Gas,cfg.Fee,cfg.Slip,q.BuyTax,q.Liquidity);if(failure==null&&net<=0)failure="Simulacao rejeitada";
   if(failure!=null){Lose("Fila",failure,true);return;}
   cash-=cfg.Amount;r.Filled++;traded.Add(q.Address);
   var p=new Position{Address=q.Address,EntryPair=q.Pair,EntryDex=q.Dex,Strategy=q.Setup,EntryProfile=w.EntryProfile,MaxMinutes=q.MaxMinutes,Qty=net/q.Price,Cost=cfg.Amount,InitialCost=cfg.Amount,EntryPrice=q.Price,EntryLiquidity=q.Liquidity,LastSellTax=q.SellTax,Created=now};
   positions.Add(p);priced[p]=now;
  }
  void Confirm(){
   if(watch==null)return;var q=Find(watch.Address,watch.Pair,watch.Dex);
   var t=q==null?null:new Token{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Source="Captura",Price=q.Price,Liquidity=q.Liquidity,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells,Seen=q.Seen};
   string state=WatchRules.Check(watch,t,now);if(state=="Observacao expirada"){Lose("Observacao","expirou em 90s",watchSeen);watch=null;return;}
   if(q!=null&&q.Seen>watch.Time&&Recent(q,20))watchSeen=true;
   if(state!="Confirmada")return;
   string failure=Reject(q)??Changed(watch,q);if(failure!=null){Lose("Observacao",failure,true);watch=null;return;}
   if(order!=null)return;watch=null;order=Plan(q);orderSeen=false;r.Queued++;
  }
  void Watch(MarketFrame frame){
   if(watch!=null||order!=null)return;
   var q=frame.Rows.Where(x=>x.Price>0&&Reject(x)==null).OrderByDescending(x=>x.Opportunity).FirstOrDefault();if(q==null)return;
   watch=Plan(q);watchSeen=false;r.Watched++;
  }
  void MarkEquity(){
   double value=cash;r.Complete=true;foreach(var p in positions){var mark=Mark(p);if(!mark.HasValue){r.Complete=false;return;}value+=mark.Value;}
   r.Equity=value;highWater=Math.Max(highWater,value);if(highWater>0)r.Drawdown=Math.Max(r.Drawdown,(highWater-value)/highWater*100);
  }
  ReplayResult Finish(){
   r.Missing+=positions.Count(p=>now-priced[p]>TimeSpan.FromSeconds(60));r.Closed=r.Outcomes.Count;r.Wins=r.Outcomes.Count(x=>x>0);r.Pnl=r.Outcomes.Sum();r.Open=positions.Count;return r;
  }
 }
 public sealed class LegacyGap {public double Cash;public DateTime Time;public int Incomplete,Later;public string Accepted;}
 public class Book {
  public long Revision; // grows with every save; tells which copy is the newest
  public LegacyGap Legacy; // cash not explained by incomplete trades from before build 501, with who accepted it and when
  public double HighWater;public double Cash=100; public List<Position> Positions=new List<Position>(); public List<Trade> History=new List<Trade>(); public List<Observation> Observations=new List<Observation>(); public List<EquityPoint> Equity=new List<EquityPoint>(); }
  public sealed class SecondaryQuote {public double? Price,Liquidity;public DateTime Seen;public string Issue;}
 public static class WatchRules {
  public static string Check(PendingPaper w,Token t,DateTime now){
   if(now-w.Time>TimeSpan.FromSeconds(90))return "Observacao expirada";
   if(t==null||!ObservationResearch.SamePair(w.Pair,w.Dex,t)||!ObservationResearch.MarketQuote(t)||t.Seen<=w.QuoteSeen||t.Seen<=w.Time||now-t.Seen>TimeSpan.FromSeconds(20)||now-w.Time<TimeSpan.FromSeconds(8))return null;
   if(t.Price==w.Price&&t.Volume==w.Volume&&t.Buys==w.Buys&&t.Sells==w.Sells)return null;
   return "Confirmada";
  }
  public static string Cross(Token primary,SecondaryQuote second){if(second==null||!ObservationResearch.Positive(second.Price)||!ObservationResearch.Positive(second.Liquidity))return "ND: "+(second==null?"fonte ausente":second.Issue??"preco/liquidez ausente");if(Math.Abs((second.Seen-primary.Seen).TotalSeconds)>90)return "ND: janela secundaria expirada";if(!ObservationResearch.Positive(primary.Price)||!ObservationResearch.Positive(primary.Liquidity))return "ND: primario incompleto";if(Math.Abs(second.Price.Value/primary.Price.Value-1)>.15)return "Divergencia entre fontes";double q=second.Liquidity.Value/primary.Liquidity.Value;if(q<.5||q>2)return "Divergencia de liquidez";return "Preco corroborado (bruto)";}
 }
 public sealed class ApiPause {
  public int Failures;public DateTime Until;bool probing;
  public bool Ready(DateTime now){lock(this)return now>=Until&&!probing;}
  public bool Reserve(DateTime now){lock(this){if(!Ready(now))return false;if(Failures>=2)probing=true;return true;}}
  public void Finish(DateTime now,bool ok){lock(this){probing=false;if(ok){Failures=0;Until=DateTime.MinValue;return;}Failures++;if(Failures>=2)Until=now.AddSeconds(Math.Min(300,30*Math.Pow(2,Math.Min(4,Failures-2))));}}
 }
 // Pause after HTTP 429. Honors Retry-After; without it the wait doubles from 10s to 2min.
 public sealed class LimitPause {
  public DateTime Until;public int Hits;
  public bool Ready(DateTime now){lock(this)return now>=Until;}
  public void Hit(DateTime now,double retry){lock(this){if(now>=Until)Hits++;var until=now.AddSeconds(retry>0?Math.Min(retry,900):Math.Min(120,10*Math.Pow(2,Math.Min(4,Hits-1))));if(until>Until)Until=until;}}
  public void Ok(){lock(this){if(DateTime.UtcNow>=Until)Hits=0;}}
 }
 public static class StudyRules {
  public static bool Up(Token t){return t.FreshChart&&(t.Structure=="Alta HH/HL"||t.Structure=="Rompimento alta");}
  public static string Variant(Token t){
   if(!Up(t)||!t.VolumeRatio.HasValue||!(t.VolumeRatio>0)||!(t.Change>0)||!(t.Buys>t.Sells))return "";
   if(t.VolumeRatio>=.75&&t.VolumeRatio<1&&t.Buys>=1.5*t.Sells)return "Alta e fluxo comprador";
   if(t.VolumeGrowth>0&&t.VolumeRatio<1&&t.Buys>t.Sells)return "Alta e volume 5m crescente";
   return "";
  }
  public static string Explanation(Token t){
   string volume=t.VolumeRatio.HasValue?t.VolumeRatio.Value.ToString("0.000",CultureInfo.InvariantCulture):"ND";
   return "Momentum "+(!Up(t)?"sem alta confirmada":t.VolumeRatio>=1?"OK":"volume 6m/6m "+volume+" (mín. 1)")+" | pool "+(!t.Age.HasValue?"ND":t.Age<=60?"até 60 min":"acima de 60 min")+" | migração "+(t.FreshMigration&&t.Migrated==true?"confirmada":"ND ou ausente")+" | narrativa "+(t.ManualSource!=null?"manual":!(t.NarrativeScore>=65)?"nota ND ou <65":!(t.VolumeGrowth>0)?"sem crescimento":"OK");
  }
  public static bool Current(ShadowStudy a){return (a.Config??"").StartsWith(ObservationResearch.CurrentEngine+"|",StringComparison.Ordinal);}
  public static string Version(ShadowStudy a){return (a.Config??"Legado").Split('|')[0];}
  public static int Duration(int value){return value>=1&&value<=1440?value:120;}
 }
 public sealed class GeckoRate {
  readonly Queue<DateTime> requests=new Queue<DateTime>();public DateTime BlockedUntil,LastLimit;public int Limit=6;
  public bool Permit(DateTime now,bool priority){
   while(requests.Count>0&&now-requests.Peek()>=TimeSpan.FromMinutes(1))requests.Dequeue();
   if(now<BlockedUntil)return false;
   if(Limit<6&&now-LastLimit>=TimeSpan.FromMinutes(5))Limit=6;
   if(requests.Count>=(priority?Limit:Math.Max(1,Limit-2)))return false;
   requests.Enqueue(now);return true;
  }
  public void Throttle(DateTime now,double retrySeconds){LastLimit=now;Limit=Math.Max(3,Limit-1);BlockedUntil=now.AddSeconds(Math.Max(60,Math.Min(retrySeconds,86400)));}
 }
 public static partial class PublicApi {
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer {MaxJsonLength=16000000,RecursionLimit=50};}
  public static bool IsAddress(string s){return s!=null&&Regex.IsMatch(s,@"^0x[0-9a-fA-F]{40}$");}
  static Dictionary<string,object> D(object x){return x as Dictionary<string,object>??new Dictionary<string,object>();}
  static object V(object o,string k){object x;return D(o).TryGetValue(k,out x)?x:null;}
  static string S(object o,string k){return Convert.ToString(V(o,k),Inv);}
  static double? N(object o,string k){double x;return double.TryParse(S(o,k),NumberStyles.Float,Inv,out x)&&!double.IsInfinity(x)&&!double.IsNaN(x)?(double?)x:null;}
  static int? BinaryFlag(object o,string k){var v=S(o,k);return v=="0"?(int?)0:v=="1"?(int?)1:null;}
  static int? I(object o,string k){double? x=N(o,k);return x.HasValue&&x.Value>=int.MinValue&&x.Value<=int.MaxValue?(int?)x.Value:null;}
  static List<object> A(object o){var a=o as System.Collections.IEnumerable;return a==null||o is string||o is Dictionary<string,object>?new List<object>():a.Cast<object>().ToList();}
  // Set only by tests/, which send every request to a local server that fails on purpose. Always null in the published program.
  internal static Func<Uri,Uri> Route;
  class TimedClient:WebClient{protected override WebRequest GetWebRequest(Uri uri){var r=base.GetWebRequest(Route==null?uri:Route(uri));r.Timeout=uri.Host=="api.honeypot.is"?6500:12000;var h=r as HttpWebRequest;if(h!=null){h.ReadWriteTimeout=r.Timeout;h.AllowAutoRedirect=false;}return r;}}
  static double? RetryAfter(WebException ex){
   var response=ex.Response as HttpWebResponse;if(response==null||(int)response.StatusCode!=429)return null;
   double wait;var raw=response.Headers["Retry-After"];if(double.TryParse(raw,NumberStyles.Float,Inv,out wait))return double.IsNaN(wait)||double.IsInfinity(wait)?0:wait;
   DateTime retry;return DateTime.TryParse(raw,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out retry)?(retry-DateTime.UtcNow).TotalSeconds:0;
  }
  // GeckoTerminal and Honeypot.is have their own budgets. Everyone else shares one pause per provider quota.
  static readonly Dictionary<string,LimitPause> Limits=new Dictionary<string,LimitPause>();
  static LimitPause Limit(string url){
   var u=new Uri(url);if(u.Host=="api.geckoterminal.com"||u.Host=="api.honeypot.is")return null;
   string key=u.Host+(u.AbsolutePath.StartsWith("/token-profiles",StringComparison.Ordinal)||u.AbsolutePath.StartsWith("/token-boosts",StringComparison.Ordinal)?"|listas":"");
   lock(Limits){LimitPause x;if(!Limits.TryGetValue(key,out x))Limits[key]=x=new LimitPause();return x;}
  }
  internal static void ResetLimits(){lock(Limits)Limits.Clear();holderPause.Finish(DateTime.UtcNow,true);auditPause.Finish(DateTime.UtcNow,true);}
  static T Limited<T>(string url,string endpoint,Func<T> call){
   var pause=Limit(url);if(pause==null)return call();
   if(!pause.Ready(DateTime.UtcNow)){DiagnosticsLog.Api(new Uri(url).Host,endpoint,"","Pausa 429 / sem HTTP",0,0,false);throw new Exception(new Uri(url).Host+": pausa apos limite de consultas");}
   try{var value=call();pause.Ok();return value;}catch(WebException ex){var wait=RetryAfter(ex);if(wait.HasValue)pause.Hit(DateTime.UtcNow,wait.Value);throw;}
  }
  static readonly ApiPause holderPause=new ApiPause(),auditPause=new ApiPause();
  public static bool HoneyReady(bool holders){return (holders?holderPause:auditPause).Ready(DateTime.UtcNow);}
  static object HoneyGet(string url){
   var pause=url.Contains("/TopHolders")?holderPause:auditPause;
   if(!pause.Reserve(DateTime.UtcNow)){DiagnosticsLog.Api("api.honeypot.is",DiagnosticsLog.Endpoint(url),DiagnosticsLog.Ids(url),"Pausa local / sem HTTP",0,0,false);throw new Exception("Honeypot.is em pausa local");}
   bool ok=false;try{var value=Download(url);ok=true;return value;}catch(WebException e){var r=e.Response as HttpWebResponse;ok=r!=null&&(r.StatusCode==HttpStatusCode.NotFound||r.StatusCode==HttpStatusCode.BadRequest);throw;}finally{pause.Finish(DateTime.UtcNow,ok);}
  }
  static readonly object GeckoBudgetLock=new object();static readonly GeckoRate GeckoBudget=new GeckoRate();
  sealed class GeckoCacheValue{public object Value;public DateTime Seen;}
  static readonly Dictionary<string,GeckoCacheValue> GeckoCache=new Dictionary<string,GeckoCacheValue>(StringComparer.Ordinal);
  static int GeckoHits,GeckoBlocked;
  public static string GeckoState(){if(!System.Threading.Monitor.TryEnter(GeckoBudgetLock))return "Gecko: consultando";try{return "Gecko: "+GeckoBudget.Limit+"/min | cache "+GeckoHits+" | locais "+GeckoBlocked+(DateTime.UtcNow<GeckoBudget.BlockedUntil?" | pausa até "+GeckoBudget.BlockedUntil.ToLocalTime().ToString("HH:mm:ss"):"");}finally{System.Threading.Monitor.Exit(GeckoBudgetLock);}}
  static object Get(string url){DateTime stamp;return GetStamped(url,out stamp,false);}
  static object GetStamped(string url,out DateTime stamp,bool priority){
   stamp=DateTime.MinValue;var uri=new Uri(url);if(uri.Host!="api.geckoterminal.com"){var value=uri.Host=="api.honeypot.is"?HoneyGet(url):Download(url);stamp=DateTime.UtcNow;return value;}
   // Serialize only this public provider, reserve a portion of the budget for entry price confirmation.
   lock(GeckoBudgetLock){
    var now=DateTime.UtcNow;string endpoint=DiagnosticsLog.Endpoint(url),ids=DiagnosticsLog.Ids(url);int ttl=url.Contains("ohlcv/")?60:url.EndsWith("new_pools")||url.EndsWith("trending_pools")?120:35;
    GeckoCacheValue cached;if(GeckoCache.TryGetValue(url,out cached)&&now-cached.Seen<=TimeSpan.FromSeconds(ttl)){
     stamp=cached.Seen;GeckoHits++;DiagnosticsLog.Api(uri.Host,endpoint,ids,"Cache recente (sem HTTP)",0,0,false);return cached.Value;
    }
    if(!GeckoBudget.Permit(now,priority)){GeckoBlocked++;DiagnosticsLog.Api(uri.Host,endpoint,ids,now<GeckoBudget.BlockedUntil?"Pausa 429 / sem HTTP":"Orcamento reservado / sem HTTP",0,0,false);throw new Exception("GeckoTerminal: limite local / pausa adaptativa");}
    try{var value=Download(url);stamp=DateTime.UtcNow;
     var fetched=stamp;foreach(var key in GeckoCache.Where(x=>fetched-x.Value.Seen>TimeSpan.FromMinutes(3)).Select(x=>x.Key).ToArray())GeckoCache.Remove(key);
     if(value!=null&&GeckoCache.Count<256)GeckoCache[url]=new GeckoCacheValue{Value=value,Seen=stamp};return value;
    }catch(WebException ex){var wait=RetryAfter(ex);if(wait.HasValue)GeckoBudget.Throttle(DateTime.UtcNow,wait.Value);throw;}
   }
  }
  static object Download(string url){return Limited(url,DiagnosticsLog.Endpoint(url),()=>DownloadNow(url));}
  static object DownloadNow(string url){
   var sw=Stopwatch.StartNew();var uri=new Uri(url);string endpoint=DiagnosticsLog.Endpoint(url),ids=DiagnosticsLog.Ids(url);
   try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.UserAgent]="BNB-Intelligence-Research/1.0";w.Encoding=Encoding.UTF8;string raw=w.DownloadString(url);var value=Serializer().DeserializeObject(raw);bool empty=value==null||(value is System.Collections.IList&&A(value).Count==0);DiagnosticsLog.Api(uri.Host,endpoint,ids,empty?"HTTP OK / vazio":"HTTP OK / JSON",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(raw),false,empty);return value;}}
   catch(Exception e){DiagnosticsLog.Api(uri.Host,endpoint,ids,DiagnosticsLog.ErrorCode(e),sw.ElapsedMilliseconds,0,true);throw;}
  }
  public static string Classify(string text){text=(text??"").ToLowerInvariant();if(Regex.IsMatch(text,@"\b(ai|agent|gpt|artificial)\b"))return "IA / tecnologia";if(Regex.IsMatch(text,"dog|cat|panda|frog|pepe|inu|shiba|monkey"))return "Animais / cultura";if(Regex.IsMatch(text,@"binance|\bcz\b|\bbnb\b"))return "Ecossistema BNB";if(Regex.IsMatch(text,"politic|trump|election|president"))return "Politica / noticias";if(Regex.IsMatch(text,"meme|community"))return "Comunidade / memes";return "Nao classificado";}
  static Token Parse(object p){return ParseRow(p,false);}
  // drained: also returns a pool with zero liquidity and no price. It opens an investigation and is never a quote.
  static Token ParseRow(object p,bool drained){var b=V(p,"baseToken");var address=S(b,"address");if(S(p,"chainId")!="bsc"||!IsAddress(address))return null;var px=N(p,"priceUsd");if(!(px>0)){if(!drained||N(V(p,"liquidity"),"usd")!=0)return null;px=null;}var t=new Token{Address=address.ToLowerInvariant(),Pair=S(p,"pairAddress"),Symbol=S(b,"symbol"),Name=S(b,"name"),Dex=S(p,"dexId"),Price=px,MC=N(p,"marketCap"),Liquidity=N(V(p,"liquidity"),"usd"),Volume=N(V(p,"volume"),"m5"),Change=N(V(p,"priceChange"),"m5"),Buys=N(V(V(p,"txns"),"m5"),"buys"),Sells=N(V(V(p,"txns"),"m5"),"sells"),Source="DEX Screener (publico)",Seen=DateTime.UtcNow};if(t.Liquidity<0)t.Liquidity=null;var created=N(p,"pairCreatedAt");if(created.HasValue&&created.Value>0&&created.Value<253402300799000d)t.Age=Math.Max(0,(DateTime.UtcNow-new DateTime(1970,1,1).AddMilliseconds(created.Value)).TotalMinutes);t.Narrative=Classify(t.Name+" "+t.Symbol);return t;}
  static List<Token> Merge(IEnumerable<object> pairs){var by=new Dictionary<string,Token>();foreach(var p in pairs){var t=Parse(p);if(t==null)continue;Token old;if(!by.TryGetValue(t.Address,out old)||PoolRank(t)>PoolRank(old)||(PoolRank(t)==PoolRank(old)&&(t.Liquidity??0)>(old.Liquidity??0)))by[t.Address]=t;}return by.Values.ToList();}
  public static QuoteBatch FetchQuoteBatch(IEnumerable<string> watch){
   var batch=new QuoteBatch();var ids=watch.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   foreach(var ca in ids)batch.Requested.Add(ca);
   for(int i=0;i<ids.Length;i+=30){var chunk=ids.Skip(i).Take(30).ToArray();var expected=new HashSet<string>(chunk,StringComparer.OrdinalIgnoreCase);
    try{var raw=Get("https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",chunk));if(!(raw is System.Collections.IList))throw new Exception("Resposta DEX inesperada");
     foreach(var p in A(raw)){var t=Parse(p);if(t!=null){if(expected.Contains(t.Address))batch.Rows.Add(t);continue;}t=ParseRow(p,true);if(t!=null&&expected.Contains(t.Address))batch.Empty.Add(t);}
    }catch(Exception e){foreach(var ca in chunk)batch.Failed.Add(ca);batch.Errors.Add(e.Message);}
   }
   var returned=new HashSet<string>(batch.Rows.Select(t=>t.Address),StringComparer.OrdinalIgnoreCase);
   foreach(var ca in ids.Where(ca=>!returned.Contains(ca)))DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","DEX Screener",ca,"",batch.Failed.Contains(ca)?"Falha de lote":"CA sem pares de base validos");
   return batch;
  }
  public static Token ExactPool(string ca,string pair,string dex){var t=ExactRow(ca,pair,dex);return ObservationResearch.MarketQuote(t)?t:null;}
  // Same pair, but also returned when its liquidity is reported as zero. Null = no answer, which is not evidence of anything.
  public static Token ExactRow(string ca,string pair,string dex){
   if(!IsAddress(ca)||!IsAddress(pair)||string.IsNullOrEmpty(dex))return null;
   try{var rows=A(V(Get("https://api.dexscreener.com/latest/dex/pairs/bsc/"+pair),"pairs"));
    return rows.Select(x=>ParseRow(x,true)).Where(t=>t!=null&&string.Equals(ca,t.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(pair,dex,t)).OrderByDescending(t=>t.Seen).FirstOrDefault();
   }catch{return null;}
  }
  public static List<Token> RefreshPositions(IEnumerable<string> watch){
   var ids=watch.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();var pairs=new List<object>();for(int i=0;i<ids.Length;i+=30)pairs.AddRange(A(Get("https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",ids.Skip(i).Take(30)))));return Merge(pairs);
  }
  static int PoolRank(Token t){return PoolIdentity.Executable(t)?2:ObservationResearch.MarketQuote(t)?1:0;}
  static DateTime discoverySeen;static List<string> discoveryIds=new List<string>();
  public static List<Token> Scan(IEnumerable<string> watch){
   var tracked=watch.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   var pairs=new List<object>();var descriptions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   if(DateTime.UtcNow-discoverySeen>TimeSpan.FromSeconds(90)){
    var ids=new List<string>();foreach(var endpoint in new[]{"new_pools","trending_pools"})try{
     foreach(var row in A(V(Get("https://api.geckoterminal.com/api/v2/networks/bsc/"+endpoint),"data")).OrderByDescending(x=>N(V(x,"attributes"),"reserve_in_usd")??0).Take(20)){
      var id=S(V(V(V(row,"relationships"),"base_token"),"data"),"id");if(id.StartsWith("bsc_")&&IsAddress(id.Substring(4)))ids.Add(id.Substring(4));}
    }catch{}
    if(ids.Count>0)discoveryIds=ids;discoverySeen=DateTime.UtcNow;
   }
   var candidates=new List<string>(discoveryIds);
   foreach(var endpoint in new[]{"token-profiles/latest/v1","token-boosts/latest/v1"})try{
    foreach(var x in A(Get("https://api.dexscreener.com/"+endpoint)).Where(x=>S(x,"chainId")=="bsc"&&IsAddress(S(x,"tokenAddress"))).Take(20)){candidates.Add(S(x,"tokenAddress"));if(endpoint=="token-profiles/latest/v1")descriptions[S(x,"tokenAddress")]=S(x,"description");}
   }catch{}
   try{pairs.AddRange(A(V(Get("https://api.dexscreener.com/latest/dex/search?q=BNB%20meme"),"pairs")));}catch{}
   var set=tracked.Concat(candidates.Distinct(StringComparer.OrdinalIgnoreCase).Take(90)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
   for(int i=0;i<set.Count;i+=30)try{var requested=new HashSet<string>(set.Skip(i).Take(30),StringComparer.OrdinalIgnoreCase);pairs.AddRange(A(Get("https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",requested))).Where(p=>requested.Contains(S(V(p,"baseToken"),"address"))));}catch{}
   var merged=Merge(pairs);var result=merged.Where(t=>tracked.Contains(t.Address,StringComparer.OrdinalIgnoreCase)).Concat(merged.Where(PoolIdentity.Executable).OrderByDescending(t=>t.Opportunity).Take(75)).Concat(merged.Where(t=>!PoolIdentity.Executable(t)).OrderByDescending(t=>PoolRank(t)).ThenByDescending(t=>t.Opportunity).Take(30)).GroupBy(t=>t.Address,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
   foreach(var t in result){string desc;if(descriptions.TryGetValue(t.Address,out desc)&&!string.IsNullOrWhiteSpace(desc)){t.Narrative=Classify(t.Name+" "+t.Symbol+" "+desc);t.NarrativeEvidence="Descricao publica do perfil (autodeclarada): "+desc.Substring(0,Math.Min(300,desc.Length));}else t.NarrativeEvidence="Classificacao pelo nome e ticker; nao verifica viralidade.";}
   if(result.Count==0)throw new Exception("Nenhum par BNB retornado pelas APIs. Verifique internet e limites do provedor.");return result;
  }
  public static Token Lookup(string address){if(!IsAddress(address)&&!Regex.IsMatch(address??"",@"^0x[0-9a-fA-F]{64}$"))throw new Exception("Use CA/endereco de pool de 40 hex ou ID de pool de 64 hex.");Token t=null;
   if(IsAddress(address)){var result=Merge(A(Get("https://api.dexscreener.com/token-pairs/v1/bsc/"+address)));t=result.FirstOrDefault(x=>x.Address.Equals(address,StringComparison.OrdinalIgnoreCase));if(t!=null)return t;}
   t=A(V(Get("https://api.dexscreener.com/latest/dex/pairs/bsc/"+address),"pairs")).Select(Parse).FirstOrDefault(x=>x!=null&&PoolIdentity.Research(x.Pair,x.Dex)&&address.Equals(x.Pair,StringComparison.OrdinalIgnoreCase));if(t==null)throw new Exception("Nenhum token/par BNB encontrado para este endereco.");return t;
  }
  public static SecondaryQuote GeckoQuote(Token t,bool priority=true){var q=new SecondaryQuote();try{
   if(!ObservationResearch.MarketQuote(t))throw new Exception("identidade insuficiente");
   DateTime stamp;var d=V(GetStamped("https://api.geckoterminal.com/api/v2/networks/bsc/pools/"+t.Pair,out stamp,priority),"data");var a=V(d,"attributes");var rel=V(d,"relationships");
   if(!string.Equals(S(d,"id"),"bsc_"+t.Pair,StringComparison.OrdinalIgnoreCase)||!string.Equals(S(a,"address"),t.Pair,StringComparison.OrdinalIgnoreCase))throw new Exception("par secundario nao confirmado");
   var baseId=S(V(V(rel,"base_token"),"data"),"id");var quoteId=S(V(V(rel,"quote_token"),"data"),"id");string id="bsc_"+t.Address;
   if(string.Equals(baseId,id,StringComparison.OrdinalIgnoreCase))q.Price=N(a,"base_token_price_usd");else if(string.Equals(quoteId,id,StringComparison.OrdinalIgnoreCase))q.Price=N(a,"quote_token_price_usd");else throw new Exception("CA secundario nao confirmado");
   q.Liquidity=N(a,"reserve_in_usd");q.Seen=stamp;
  }catch(Exception e){q.Issue=e.Message;}return q;}
  // Residual balance, in whole units, of the tokens a pool usually pays with: 0.0005 BNB or 0.50 dollar. Below it nothing worth recording
  // can be taken out. For any other token the value is unknown, so only an exact zero proves an empty pool.
  static double? ResidualUnits(string quote){switch(quote.ToLowerInvariant()){
   case "0xbb4cdb9cbd36b01bd1cbaebf2de08d9173bc095c":return .0005;
   case "0x55d398326f99059ff775485246999027b3197955":case "0x8ac76a51cc950d9822d68b83fe1ad97b32cd580d":case "0xe9e7cea3dedca5984780bafc599bd69add087d56":
   case "0xc5f0f7b66764f6ec8c8dff7ba683102295e16409":case "0x8d0d000ee44948fc98c9b98a4fa4921476f08b0d":return .5;}return null;}
  // What the exact pool holds of the token it pays with, read from BNB Chain by two operators.
  public static PoolProof PoolReserve(Token t){
   var answers=new List<PoolProof>();var issues=new List<string>();
   foreach(var node in Nodes){var p=NodeReserve(t,node);if(p.Empty.HasValue)answers.Add(p);else issues.Add(new Uri(node).Host+": "+p.Issue);if(answers.Count==2)break;}
   if(answers.Count==0)return new PoolProof{Seen=DateTime.UtcNow,Issue=issues[0]};
   var first=answers.OrderBy(p=>p.Seen).First();
   if(answers.Any(p=>p.Empty!=first.Empty))return new PoolProof{Seen=first.Seen,Quote=first.Quote,Issue="nos da BNB Chain divergem"};
   if(first.Empty==true&&answers.Count<2)return new PoolProof{Seen=first.Seen,Quote=first.Quote,Reserve=first.Reserve,Issue="so um no da BNB Chain respondeu"};
   first.Residual=answers.Any(p=>p.Residual);return first;
  }
  static PoolProof NodeReserve(Token t,string node){
   var p=new PoolProof{Seen=DateTime.UtcNow};
   try{
    if(!IsAddress(t.Pair))throw new Exception("pool sem contrato proprio");
    p.Block=BscBlock(node);var v=ReadBatch(new List<ReadRequest>{Req("eth_getCode",t.Pair,p.Block),Call(t.Pair,"0x0dfe1681",p.Block),Call(t.Pair,"0xd21220a7",p.Block),Req("eth_getBlockByNumber",p.Block,false)},node);
    var stamp=S(v[3],"timestamp");if(stamp==null||!Regex.IsMatch(stamp,@"^0x[0-9a-fA-F]{1,9}$"))throw new Exception("bloco sem hora");
    var mined=new DateTime(1970,1,1).AddSeconds(Convert.ToInt64(stamp.Substring(2),16));double age=(DateTime.UtcNow-mined).TotalSeconds;
    if(Math.Abs(age)>60)throw new Exception(age>0?"bloco com mais de 60s":"hora do bloco a frente do relogio do computador");if(age>0)p.Seen=mined;
    if(!MultiEvidence.CodeResult(v[0])||((string)v[0]).Length<=2)throw new Exception("contrato do pool ausente");
    string a=MultiEvidence.WordAddress(v[1]),b=MultiEvidence.WordAddress(v[2]);bool first=string.Equals(a,t.Address,StringComparison.OrdinalIgnoreCase),second=string.Equals(b,t.Address,StringComparison.OrdinalIgnoreCase);
    if(first==second||a==null||b==null)throw new Exception("tokens do pool nao conferem");p.Quote=first?b:a;
    var w=ReadBatch(new List<ReadRequest>{Call(p.Quote,"0x70a08231"+t.Pair.Substring(2).ToLowerInvariant().PadLeft(64,'0'),p.Block),Call(p.Quote,"0x313ce567",p.Block)},node);
    p.Reserve=MultiEvidence.UInt256(w[0]);p.Decimals=MultiEvidence.UInt256(w[1]);if(!p.Reserve.HasValue)throw new Exception("saldo ND");
    if(p.Reserve==0)p.Empty=true;
    else{var units=ResidualUnits(p.Quote);if(!units.HasValue)throw new Exception("pool ainda tem saldo em token sem referencia de valor");
     if(!(p.Decimals<=36))throw new Exception("casas decimais ND");p.Empty=p.Residual=p.Reserve<=units.Value*Math.Pow(10,p.Decimals.Value);}
   }catch(Exception e){p.Issue=e.Message;}
   DiagnosticsLog.Write("pool_reserve","no,ca,par,bloco,bloco_utc,token_pago,casas,saldo_bruto,vazio,residual,motivo",new Uri(node).Host,t.Address,t.Pair,p.Block,p.Seen,p.Quote,p.Decimals,p.Reserve,p.Empty,p.Residual,p.Issue);return p;
  }
  public static Token AuditHolders(Token t){t.HolderAltSeen=DateTime.UtcNow;t.HolderAltTop=null;try{
   var j=Get("https://api.honeypot.is/v1/TopHolders?address="+t.Address+"&chainID=56");var supply=N(j,"totalSupply");if(!ObservationResearch.Positive(supply))throw new Exception("supply ND");
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var values=new List<double>();
   foreach(var h in A(V(j,"holders"))){var ad=S(h,"address");var bal=N(h,"balance");var flag=V(h,"isContract");if(IsAddress(ad)&&seen.Add(ad)&&flag is bool&&!(bool)flag&&!Regex.IsMatch(ad,@"^0x0{36}(0000|dead)$",RegexOptions.IgnoreCase)&&bal.HasValue&&bal>=0&&bal<=supply)values.Add(100*bal.Value/supply.Value);}
   if(values.Count<10)throw new Exception("menos de 10 EOAs validas");var top=values.OrderByDescending(x=>x).Take(10).Sum();if(top>100.0001)throw new Exception("supply/amostra inconsistente");t.HolderAltTop=top;t.HolderAltIssue="Amostra alternativa; nao substitui GoPlus";
  }catch(Exception e){t.HolderAltIssue=e.Message;DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","Honeypot.is holders",t.Address,t.Pair,"Amostra alternativa ausente: "+DiagnosticsLog.ErrorCode(e));}return t;}
  static string Flags(object v,params string[] names){return string.Join(", ",names.Where(k=>S(v,k)=="1"));}
  static readonly string[] OwnerFields={"owner_change_balance","can_take_back_ownership","hidden_owner","selfdestruct"};
  public static string OwnerPowers(object v){return Flags(v,OwnerFields);}
  public static string OwnerUnknown(object v){return string.Join(", ",OwnerFields.Where(k=>!BinaryFlag(v,k).HasValue));}
  public static Token Security(Token t){var j=Get("https://api.gopluslabs.io/api/v1/token_security/56?contract_addresses="+t.Address);var v=V(V(j,"result"),t.Address);if(v==null){DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","GoPlus",t.Address,t.Pair,"Resposta sem analise do CA");throw new Exception("GoPlus nao retornou analise para o contrato.");}t.Honey=BinaryFlag(v,"is_honeypot");t.Mint=BinaryFlag(v,"is_mintable");t.Blacklist=BinaryFlag(v,"is_blacklisted");t.CannotSell=BinaryFlag(v,"cannot_sell_all");t.Holders=I(v,"holder_count");t.BuyTax=N(v,"buy_tax")*100;t.SellTax=N(v,"sell_tax")*100;t.Dev=N(v,"creator_percent")*100;t.Creator=S(v,"creator_address");var valid=new List<double>();var uniqueHolders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);t.HolderRows.Clear();foreach(var h in A(V(v,"holders"))){var ad=S(h,"address");var pc=N(h,"percent");if(!IsAddress(ad)||!pc.HasValue||pc<0||pc>1||!uniqueHolders.Add(ad))continue;if(t.HolderRows.Count<15)t.HolderRows.Add(ad+"   "+(pc.Value*100).ToString("F2",Inv)+"%");if(S(h,"is_contract")=="0"&&!Regex.IsMatch(ad,@"^0x0{36}(0000|dead)$",RegexOptions.IgnoreCase))valid.Add(pc.Value*100);}t.Top=valid.Count>=10?(double?)valid.OrderByDescending(x=>x).Take(10).Sum():null;if(t.Top>100.0001)t.Top=null;var lp=A(V(v,"lp_holders"));var locked=lp.Where(x=>S(x,"is_locked")=="1"&&N(x,"percent").HasValue).Select(x=>N(x,"percent").Value*100).ToList();t.LP=lp.Count>0?(double?)locked.Sum():null;t.SecuritySeen=DateTime.UtcNow;t.OwnerRisks=OwnerPowers(v);t.OwnerMissing=OwnerUnknown(v);t.SecurityFields="poderes criticos="+(t.OwnerRisks==""?"nenhum reportado":t.OwnerRisks)+(t.OwnerMissing==""?"":" | poderes ND="+t.OwnerMissing)+" | avisos="+Flags(v,"slippage_modifiable","personal_slippage_modifiable","transfer_pausable","trading_cooldown","external_call","honeypot_with_same_creator")+" | open_source="+S(v,"is_open_source")+" | proxy="+S(v,"is_proxy")+" | EOAs amostra="+valid.Count+" | creator="+(IsAddress(t.Creator)?"identificado":"ND")+" | flags ND: "+string.Join(", ",PaperProfile.Missing(t));return t;}
  // JSON-RPC batch of public read-only methods, pinned to a single BSC block.
  sealed class ReadRequest {public string jsonrpc="2.0";public int id;public string method;public object[] @params;}
  static ReadRequest Req(string method,params object[] args){return new ReadRequest{method=method,@params=args};}
  static ReadRequest Call(string ca,string data,string block){return Req("eth_call",new {to=ca,data=data},block);}
  const string RpcUrl="https://bsc-rpc.publicnode.com";
  // Independent operators, in order. A total loss needs the same answer from two of them.
  static readonly string[] Nodes={RpcUrl,"https://bsc-dataseed.bnbchain.org","https://bsc.nodereal.io"};
  static object[] ReadBatch(List<ReadRequest> requests,string node=RpcUrl){return Limited(node,"batch/read",()=>ReadBatchNow(requests,node));}
  static object[] ReadBatchNow(List<ReadRequest> requests,string node){string host=new Uri(node).Host;
   if(requests.Count<1||requests.Count>25)throw new Exception("Limite do lote RPC");
   for(int i=0;i<requests.Count;i++)requests[i].id=i+1;var sw=Stopwatch.StartNew();
   try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.ContentType]="application/json";w.Encoding=Encoding.UTF8;
    string raw=w.UploadString(node,"POST",Serializer().Serialize(requests));var j=Serializer().DeserializeObject(raw);
    var rows=A(j);if(rows.Count!=requests.Count)throw new Exception("RPC lote incompleto");var results=new object[requests.Count];var ids=new HashSet<int>();
    foreach(var row in rows){var id=I(row,"id");if(!id.HasValue||id<1||id>requests.Count||!ids.Add(id.Value))throw new Exception("ID RPC invalido");if(V(row,"error")==null)results[id.Value-1]=V(row,"result");}
    DiagnosticsLog.Api(host,"batch/read/"+requests.Count,"",results.Any(x=>x==null)?"RPC parcial":"RPC OK",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(raw),false,results.All(x=>x==null));return results;}}
   catch(Exception ex){DiagnosticsLog.Api(host,"batch/read/"+requests.Count,"",DiagnosticsLog.ErrorCode(ex),sw.ElapsedMilliseconds,0,true);throw;}
  }
  static string BscBlock(string node=RpcUrl){var r=ReadBatch(new List<ReadRequest>{Req("eth_chainId"),Req("eth_blockNumber")},node);if(!string.Equals(r[0] as string,"0x38",StringComparison.OrdinalIgnoreCase))throw new Exception("Rede RPC nao confirmada BSC");var block=r[1] as string;if(block==null||!Regex.IsMatch(block,@"^0x[0-9a-fA-F]+$"))throw new Exception("Bloco RPC ND");return block;}
  sealed class HolderCandidate {public string Address;public double Balance;public bool Contract;}
  public static Token VerifyHolders(Token t){
   var proof=new HolderProof{Address=t.Address,Pair=t.Pair,Dex=t.Dex,CreatorAddress=t.Creator,Seen=DateTime.UtcNow};t.HolderVerified=proof;t.HolderAltTop=null;t.HolderAltSeen=DateTime.UtcNow;
   try{
    if(!PoolIdentity.Executable(t)||!IsAddress(t.Address))throw new Exception("Identidade de pool ND");
    var j=Get("https://api.honeypot.is/v1/TopHolders?address="+t.Address+"&chainID=56");var supply=N(j,"totalSupply");if(!ObservationResearch.Positive(supply))throw new Exception("Supply alternativo ND");
    var candidates=new List<HolderCandidate>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var raw=A(V(j,"holders"));if(raw.Count<10||raw.Count>50)throw new Exception("Amostra alternativa insuficiente/invalida");
    foreach(var h in raw){var ad=S(h,"address");var bal=N(h,"balance");var flag=V(h,"isContract");if(!IsAddress(ad)||!seen.Add(ad)||!(flag is bool)||!bal.HasValue||bal<0||bal>supply)throw new Exception("Holder alternativo invalido");if(!MultiEvidence.BurnAddress(ad)&&bal>0)candidates.Add(new HolderCandidate{Address=ad,Balance=bal.Value,Contract=(bool)flag});else if(MultiEvidence.BurnAddress(ad))proof.Burn=(proof.Burn??0)+100*bal.Value/supply.Value;}
    if(candidates.Sum(x=>x.Balance)>supply.Value*1.0001)throw new Exception("Soma de saldos inconsistente");
    var ordered=candidates.OrderByDescending(x=>x.Balance).ToArray();if(ordered.Count(x=>!x.Contract)<10)throw new Exception("Menos de 10 EOAs da API");
    int count=0,eoas=0;foreach(var h in ordered){count++;if(!h.Contract)eoas++;if(eoas==10)break;}
    proof.ProviderTop=100*ordered.Where(x=>!x.Contract).Take(10).Sum(x=>x.Balance)/supply.Value;
    t.HolderAltTop=proof.ProviderTop;t.HolderAltSeen=DateTime.UtcNow;
    if(count>50)throw new Exception("Prefixo de holders excede amostra de 50; manter ND");
    var block=BscBlock();proof.Block=block;
    var head=ReadBatch(new List<ReadRequest>{Call(t.Address,"0x18160ddd",block),Req("eth_getCode",t.Address,block),Call(t.Pair,"0x0dfe1681",block),Call(t.Pair,"0xd21220a7",block),IsAddress(t.Creator)?Call(t.Address,"0x70a08231"+t.Creator.Substring(2).PadLeft(64,'0'),block):Call(t.Address,"0x18160ddd",block)});
    var actualSupply=MultiEvidence.UInt256(head[0]);if(!ObservationResearch.Positive(actualSupply)||!MultiEvidence.CodeResult(head[1])||((string)head[1]).Length<=2||Math.Abs(actualSupply.Value/supply.Value-1)>.01)throw new Exception("Supply/contrato diverge do RPC");
    proof.Supply=actualSupply;var first=MultiEvidence.WordAddress(head[2]);var second=MultiEvidence.WordAddress(head[3]);bool poolOk=IsAddress(first)&&IsAddress(second)&&!MultiEvidence.AddressEquals(first,second)&&(MultiEvidence.AddressEquals(first,t.Address)||MultiEvidence.AddressEquals(second,t.Address));
    if(IsAddress(t.Creator)){var balance=MultiEvidence.UInt256(head[4]);if(!balance.HasValue||balance<0||balance>actualSupply)throw new Exception("Saldo creator RPC ND");proof.CreatorBalance=100*balance.Value/actualSupply.Value;}
    var prefix=ordered.Take(count).ToArray();var verified=new List<double>();var classifications=new List<string>();double other=0,pool=0;
    for(int at=0;at<prefix.Length;at+=10){
     var chunk=prefix.Skip(at).Take(10).ToArray();var req=new List<ReadRequest>();foreach(var h in chunk){req.Add(Req("eth_getCode",h.Address,block));req.Add(Call(t.Address,"0x70a08231"+h.Address.Substring(2).PadLeft(64,'0'),block));}
     var result=ReadBatch(req);
     for(int i=0;i<chunk.Length;i++){var h=chunk[i];var code=result[i*2];var balance=MultiEvidence.UInt256(result[i*2+1]);if(!MultiEvidence.CodeResult(code)||!balance.HasValue||!MultiEvidence.BalanceMatches(balance.Value,h.Balance,actualSupply.Value))throw new Exception("Saldo/codigo de holder divergente ou ND");bool contract=((string)code).Length>2;if(contract!=h.Contract)throw new Exception("Classificacao EOA/contrato divergente");double pct=100*balance.Value/actualSupply.Value;
      proof.Verified++;DiagnosticsLog.Write("holder_classification","ca,par,bloco,holder,percentual,classificacao",t.Address,t.Pair,block,h.Address,pct,contract?(poolOk&&MultiEvidence.AddressEquals(h.Address,t.Pair)?"Pool identificado (sem prova LP lock)":"Contrato nao classificado"):"Sem codigo no bloco");if(contract){proof.Contracts++;if(poolOk&&MultiEvidence.AddressEquals(h.Address,t.Pair)){pool+=pct;classifications.Add(h.Address+" pool identificado "+pct.ToString("F3",Inv)+"%");}else{other+=pct;classifications.Add(h.Address+" contrato nao classificado "+pct.ToString("F3",Inv)+"%");}}else{proof.EOAs++;verified.Add(pct);classifications.Add(h.Address+" sem codigo no bloco "+pct.ToString("F3",Inv)+"%");}
     }
    }
    if(verified.Count!=10)throw new Exception("Amostra RPC nao confirma 10 EOAs");
    proof.Top=verified.Sum();proof.OtherContracts=other;proof.ExactPool=pool;proof.Classification=string.Join(" | ",classifications);
    if(proof.Top>100||proof.Top+other+pool>100.01||Math.Abs(proof.Top.Value-proof.ProviderTop.Value)>2)throw new Exception("Concentracao divergente");
    if(t.Top.HasValue&&Math.Abs(t.Top.Value-proof.Top.Value)>5)throw new Exception("GoPlus e RPC divergem em Top EOA");
    proof.State="Verificado";proof.Seen=DateTime.UtcNow;proof.Issue="Top 10 amostral confirmado; prefixo ordenado da API, nao prova todos os holders";
    t.HolderAltIssue=proof.Issue;
   }catch(Exception ex){proof.State="ND / divergencia";proof.Issue=ex.Message;t.HolderAltIssue=ex.Message;}
   DiagnosticsLog.Write("holders_rpc","ca,par,bloco,estado,motivo,top_api,top_rpc,supply_rpc,creator_rpc,contratos_nao_classificados,pool_exato,burn_api,verificados,eoas,contratos,classificacao",t.Address,t.Pair,proof.Block,proof.State,proof.Issue,proof.ProviderTop,proof.Top,proof.Supply,proof.CreatorBalance,proof.OtherContracts,proof.ExactPool,proof.Burn,proof.Verified,proof.EOAs,proof.Contracts,proof.Classification);
   return t;
  }
  public static Token AuditPermissions(Token t){
   var p=new PermissionProof{Address=t.Address,Seen=DateTime.UtcNow};t.Permission=p;
   try{
    var b=BscBlock();p.Block=b;
    var req=new List<ReadRequest>{Req("eth_getCode",t.Address,b),Call(t.Address,"0x8da5cb5b",b),Call(t.Address,"0x5c975abb",b),Req("eth_getStorageAt",t.Address,"0x360894a13ba1a3210667c828492db98dca3e2076cc3735a920a3ca505d382bbc",b),Req("eth_getStorageAt",t.Address,"0xb53127684a568b3173ae13b9f8a6016e243e63b6e8ee1178d6a717850b5d6103",b)};
    var v=ReadBatch(req);if(!MultiEvidence.CodeResult(v[0]))throw new Exception("Bytecode ND");p.NoCode=((string)v[0]).Length<=2;if(p.NoCode)throw new Exception("Endereco sem bytecode, confirmado no RPC");if(!MultiEvidence.UInt256(v[3]).HasValue||!MultiEvidence.UInt256(v[4]).HasValue)throw new Exception("Slots de proxy ND");p.HasCode=true;p.Owner=MultiEvidence.WordAddress(v[1]);var paused=MultiEvidence.UInt256(v[2]);p.Paused=paused==0?(bool?)false:paused==1?(bool?)true:null;p.Implementation=MultiEvidence.WordAddress(v[3]);p.Admin=MultiEvidence.WordAddress(v[4]);p.Proxy=(IsAddress(p.Implementation)&&!MultiEvidence.BurnAddress(p.Implementation))||(IsAddress(p.Admin)&&!MultiEvidence.BurnAddress(p.Admin));
    string code=((string)v[0]).ToLowerInvariant();p.Selectors=string.Join("|",new[]{"40c10f19","a0712d68","8da5cb5b","5c975abb"}.Where(x=>code.IndexOf("63"+x,StringComparison.Ordinal)>=0));
    p.Issue="Getters, slots e seletores indicativos; nao comprovam ausencia de mint/blacklist ou venda livre";
   }catch(Exception e){p.Issue=e.Message;}
   DiagnosticsLog.Write("permissions_rpc","ca,bloco,bytecode,owner,paused,proxy_indicio,implementation,admin,seletores_indicios,resultado",t.Address,p.Block,p.HasCode,p.Owner,p.Paused,p.Proxy,p.Implementation,p.Admin,p.Selectors,p.Issue);return t;
  }

  static object Rpc(string method,object[] args){return Limited(RpcUrl,method,()=>RpcNow(method,args));}
  static object RpcNow(string method,object[] args){
   var sw=Stopwatch.StartNew();
   try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.ContentType]="application/json";w.Encoding=Encoding.UTF8;
    string raw=w.UploadString(RpcUrl,"POST",Serializer().Serialize(new {jsonrpc="2.0",id=1,method=method,@params=args}));var j=Serializer().DeserializeObject(raw);
    if(V(j,"error")!=null||V(j,"result")==null){DiagnosticsLog.Write("rpc_issues","metodo,codigo",method,I(V(j,"error"),"code"));throw new Exception("RPC indisponivel ou limitado");}
    var value=V(j,"result");bool empty=value is System.Collections.IList&&A(value).Count==0;DiagnosticsLog.Api("bsc-rpc.publicnode.com",method,"",empty?"RPC OK / vazio":"RPC OK",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(raw),false,empty);return value;}}
   catch(Exception e){DiagnosticsLog.Api("bsc-rpc.publicnode.com",method,"",DiagnosticsLog.ErrorCode(e),sw.ElapsedMilliseconds,0,true);throw;}}
  static string Topic(string a){return "0x"+a.Substring(2).ToLowerInvariant().PadLeft(64,'0');}
  static string Recipient(object log){var ts=A(V(log,"topics"));if(ts.Count<3)return "";var x=Convert.ToString(ts[2]);return x!=null&&x.Length==66?"0x"+x.Substring(26).ToLowerInvariant():"";}
  public static List<string> News(){
   var sw=Stopwatch.StartNew();try{using(var w=new TimedClient()){w.Headers[HttpRequestHeader.UserAgent]="BNB-Intelligence-Research/4.0";w.Encoding=Encoding.UTF8;string xml=w.DownloadString("https://cointelegraph.com/rss");if(xml.Length>2000000)throw new Exception("RSS excede limite");var list=new List<string>();
    foreach(Match item in Regex.Matches(xml,@"<item(?:\s[^>]*)?>[\s\S]*?</item>",RegexOptions.IgnoreCase)){var m=Regex.Match(item.Value,@"<title(?:\s[^>]*)?>([\s\S]*?)</title>",RegexOptions.IgnoreCase);if(!m.Success)continue;string title=WebUtility.HtmlDecode(m.Groups[1].Value.Replace("<![CDATA[","").Replace("]]>","")).Trim();title=Regex.Replace(title,"<[^>]*>","");if(title.Length>0)list.Add(title.Substring(0,Math.Min(260,title.Length)));if(list.Count>=25)break;}
    if(list.Count==0)throw new Exception("RSS sem titulos");DiagnosticsLog.Api("cointelegraph.com","/rss","","RSS OK",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(xml),false);return list;
   }}catch(Exception e){DiagnosticsLog.Api("cointelegraph.com","/rss","",DiagnosticsLog.ErrorCode(e),sw.ElapsedMilliseconds,0,true);throw;}
  }
  public static Token AuditSecurity(Token t){
   try{Security(t);t.SecurityIssue=null;}catch(Exception e){t.SecuritySeen=DateTime.MinValue;t.SecurityIssue=e.Message;DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","GoPlus",t.Address,t.Pair,"Auditoria: "+DiagnosticsLog.ErrorCode(e));}return t;
  }
  public static Token AuditDeep(Token t,bool priority=false){
   if(!t.RecentChain||!t.CreatorRecipients.HasValue)Investigate(t);
   if(!t.FreshMigration)Migration(t);
   if(!t.FreshChart||t.CandleCount<12)Chart(t,priority);
   return t;
  }
  public static void ParseAlternative(Token t,object j){
   if(!IsAddress(t.Address)||!IsAddress(t.Pair)||!string.Equals(S(V(j,"token"),"address"),t.Address,StringComparison.OrdinalIgnoreCase)||!string.Equals(S(j,"pairAddress"),t.Pair,StringComparison.OrdinalIgnoreCase)||S(V(j,"pair"),"chainId")!="56")throw new Exception("Resposta alternativa sem identidade BSC/par/CA confirmada");
   bool sim=V(j,"simulationSuccess") is bool&&(bool)V(j,"simulationSuccess");
   object h=V(V(j,"honeypotResult"),"isHoneypot");
   int? honey=h is bool?((bool)h?1:0):(int?)null;
   var tax=V(j,"simulationResult");var buy=N(tax,"buyTax");var sell=N(tax,"sellTax");
   bool critical=A(V(V(j,"summary"),"flags")).Any(f=>string.Equals(S(f,"severity"),"critical",StringComparison.OrdinalIgnoreCase));
   // Retain critical evidence for this exact pair if a later response is incomplete.
   bool prior=t.SameAltPair;
   if(prior&&(!sim||!honey.HasValue)){critical=critical||t.AltCritical||t.AltSellTax>=50;if(t.AltHoney==1)honey=1;}
   t.AltPair=t.Pair;t.AltDex=t.Dex;t.AltSeen=DateTime.UtcNow;t.AltSimulation=sim;t.AltHoney=honey;t.AltCritical=critical;
   t.AltBuyTax=sim&&buy>=0&&buy<=100?buy:null;t.AltSellTax=sim&&sell>=0&&sell<=100?sell:null;
   t.AltIssue=sim?null:"Simulacao de compra/venda nao confirmada";
  }
  public static Token AuditAlternative(Token t){
   try{if(!ObservationResearch.MarketQuote(t))throw new Exception("Cotacao sem par verificavel");
    ParseAlternative(t,Get("https://api.honeypot.is/v2/IsHoneypot?address="+t.Address+"&chainID=56&pair="+t.Pair));
   }catch(Exception e){t.AltIssue=e.Message;}return t;
  }
  public static Token AuditAll(Token t){AuditSecurity(t);if(t.NeedsAlternative&&ObservationResearch.MarketQuote(t))AuditAlternative(t);if(PoolIdentity.Executable(t)){if(t.RecentSecurity&&PaperProfile.Missing(t).Length==0&&IsAddress(t.Creator))VerifyHolders(t);AuditPermissions(t);var q=GeckoQuote(t);var state=WatchRules.Cross(t,q);t.ConfirmedPrice=new PriceProof{Address=t.Address,Pair=t.Pair,Dex=t.Dex,State=state,Seen=q.Seen,PrimarySeen=t.Seen,Primary=t.Price,Secondary=q.Price,PrimaryLiq=t.Liquidity,SecondaryLiq=q.Liquidity};}return AuditDeep(t);}
  public static Token Migration(Token t){
   t.MigrationSeen=DateTime.UtcNow;t.Migrated=null;
   try{
    var raw=Convert.ToString(Rpc("eth_call",new object[]{new {to="0xF251F83e40a78868FcfA3FA4599Dad6494E46034",data="0x1f69565f"+Topic(t.Address).Substring(2)},"latest"}));
    DecodeMigration(t,raw);
   }catch(Exception e){t.MigrationEvidence="Four.meme ND: "+e.Message;}
   return t;
  }
  public static Token DecodeMigration(Token t,string raw){t.Migrated=null;
    if(raw==null||!Regex.IsMatch(raw,@"^0x[0-9a-fA-F]{768,}$")||raw.Length<770)throw new Exception("Resposta ABI incompleta");
    string version=raw.Substring(2,64).TrimStart('0'),manager="0x"+raw.Substring(2+64+24,40).ToLowerInvariant(),flag=raw.Substring(2+64*11,64).TrimStart('0');
    bool known=(version=="1"&&manager=="0xec4549cadce5da21df6e6422d448034b5233bfbc")||(version=="2"&&manager=="0x5c952063c7fc8610ffdb798152d69f0b9550762b");
    if(!known){t.MigrationEvidence="Nao identificado como Four.meme pelo Helper3; outras origens nao verificadas.";return t;}
    if(flag!=""&&flag!="1")throw new Exception("Flag ABI invalida");
    t.Migrated=flag=="1";t.MigrationEvidence=t.Migrated.Value?"Four.meme: liquidityAdded=true (migracao confirmada)":"Four.meme: liquidityAdded=false (na curva)";
   return t;
  }
  public static Token Chart(Token t,bool priority=false){
   t.Bars=null;t.ChartSeen=DateTime.UtcNow;t.ChartPair=t.Pair;t.Structure="ND";t.CandleCount=0;t.ChartEvidence="Sem candles";t.FibRetracement=t.VolumeRatio=t.Uniformity=t.Support=t.Resistance=null;
   if(!IsAddress(t.Pair))return t;
   try{
    DateTime chartStamp;var response=GetStamped("https://api.geckoterminal.com/api/v2/networks/bsc/pools/"+t.Pair+"/ohlcv/minute?aggregate=1&limit=40&currency=usd&token="+t.Address,out chartStamp,priority);t.ChartSeen=chartStamp;
    var rows=A(V(V(V(response,"data"),"attributes"),"ohlcv_list"));var candles=new List<Candle>();long now=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;
    foreach(var row in rows){var vals=A(row);if(vals.Count<6)continue;double[] v=new double[6];bool ok=true;for(int i=0;i<6;i++)if(!double.TryParse(Convert.ToString(vals[i],Inv),NumberStyles.Float,Inv,out v[i])||double.IsInfinity(v[i])||double.IsNaN(v[i]))ok=false;
      if(ok&&v[0]>now-5400&&v[0]+60<=now&&v[1]>0&&v[2]>0&&v[3]>0&&v[4]>0&&v[5]>=0)candles.Add(new Candle{Time=(long)v[0],Open=v[1],High=v[2],Low=v[3],Close=v[4],Volume=v[5]});}
    // Avoid comparing quote-token candles or a stale market with the base-token quote.
    if(candles.Count>0){var recent=candles.OrderByDescending(x=>x.Time).First();if(now-recent.Time>300||!t.Price.HasValue||recent.Close/t.Price.Value>3||recent.Close/t.Price.Value<0.333)throw new Exception("Candles desatualizados ou par divergente");}
    ChartResearch.Analyze(t,candles);t.Bars=candles.GroupBy(x=>x.Time).Select(x=>x.First()).OrderBy(x=>x.Time).ToArray();
   }catch(Exception e){t.ChartEvidence="GeckoTerminal OHLCV ND: "+e.Message;}
   return t;
  }
  // About 5 minutes at 0.45s per block (measured in December 2026). The former 150 blocks had shrunk to 67 seconds.
  const long ChainWindow=666;
  public static Token Investigate(Token t){
   t.ChainSeen=DateTime.MinValue;t.RecentRecipients=null;t.PeakBlockRecipients=null;t.CreatorRecipients=null;t.MultiRecipientTx=null;t.CreatorOverlap=null;t.TransferEvents=null;t.PeakBlockShare=null;t.RepeatedRecipientShare=null;
   if(!IsAddress(t.Pair)){t.ChainEvidence="Par sem endereco EVM verificavel.";return t;}
   try{
    var tip=Convert.ToInt64(Convert.ToString(Rpc("eth_blockNumber",new object[0])).Substring(2),16);
    var start="0x"+Math.Max(0,tip-ChainWindow).ToString("x");var end="0x"+tip.ToString("x");
    const string transfer="0xddf252ad1be2c89b69c2b068fc378daa952ba7f163c4a11628f55a4df523b3ef";
    var rows=A(Rpc("eth_getLogs",new object[]{new {address=t.Address,fromBlock=start,toBlock=end,topics=new[]{transfer,Topic(t.Pair)}}}));
    rows=rows.Where(x=>IsAddress(Recipient(x))).ToList();
    t.Links=ReadLinks(rows,"Pool");t.LinksAt=DateTime.UtcNow;t.TransferEvents=rows.Count;
    t.RecentRecipients=rows.Select(Recipient).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    t.PeakBlockRecipients=rows.GroupBy(x=>S(x,"blockNumber")).Select(g=>g.Select(Recipient).Where(IsAddress).Distinct().Count()).DefaultIfEmpty(0).Max();
    t.MultiRecipientTx=rows.Where(x=>!string.IsNullOrEmpty(S(x,"transactionHash"))).GroupBy(x=>S(x,"transactionHash")).Count(g=>g.Select(Recipient).Distinct(StringComparer.OrdinalIgnoreCase).Count()>=2);
    t.PeakBlockShare=EvidenceResearch.Share(t.PeakBlockRecipients??0,t.RecentRecipients??0);
    t.RepeatedRecipientShare=EvidenceResearch.Share(rows.GroupBy(Recipient,StringComparer.OrdinalIgnoreCase).Count(g=>g.Count()>1),t.RecentRecipients??0);
    t.ChainSeen=DateTime.UtcNow;
    t.ChainEvidence="PublicNode BSC: Transfer do par, blocos "+start+" a "+end+"; "+rows.Count+" eventos. Destinatarios distintos na janela: "+t.RecentRecipients+"; maximo no mesmo bloco: "+t.PeakBlockRecipients+". Transacoes com >=2 destinatarios: "+t.MultiRecipientTx+". Concentracao no bloco: "+(t.PeakBlockShare.HasValue?t.PeakBlockShare.Value.ToString("F1",Inv)+"%":"ND")+" dos destinos unicos; destinos com transferencias repetidas: "+(t.RepeatedRecipientShare.HasValue?t.RepeatedRecipientShare.Value.ToString("F1",Inv)+"%":"ND")+". Nao representa percentual de supply, compras coordenadas, bots, bundle ou identidade.";
    if(IsAddress(t.Creator))try{
      var cr=A(Rpc("eth_getLogs",new object[]{new {address=t.Address,fromBlock=start,toBlock=end,topics=new[]{transfer,Topic(t.Creator)}}}));
      t.Links.AddRange(ReadLinks(cr,"Criador"));t.CreatorRecipients=cr.Select(Recipient).Where(IsAddress).Distinct().Count();
      var a=new HashSet<string>(rows.Select(Recipient).Where(IsAddress),StringComparer.OrdinalIgnoreCase);if(a.Count>0)t.CreatorOverlap=100.0*cr.Select(Recipient).Where(IsAddress).Distinct().Count(a.Contains)/a.Count;
      t.ChainEvidence+=" Destinatarios diretos do creator: "+t.CreatorRecipients+". Coincidencia entre destinatarios do par e do creator: "+(t.CreatorOverlap.HasValue?t.CreatorOverlap.Value.ToString("F1",Inv)+"%":"ND")+". Nao prova insiders; janela limitada.";
    }catch{t.ChainEvidence+=" Transferencias do creator indisponiveis.";}
   }catch(Exception e){t.ChainEvidence="RPC sem dados: "+e.Message;}
   return t;}

 }
 public static class BraveReader {
  public static void Open(){string[] paths={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"BraveSoftware","Brave-Browser","Application","brave.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"BraveSoftware","Brave-Browser","Application","brave.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BraveSoftware","Brave-Browser","Application","brave.exe")};foreach(var p in paths)if(File.Exists(p)){Process.Start(p,"https://axiom.trade/pulse");return;}throw new Exception("Brave nao localizado. Abra https://axiom.trade/pulse manualmente.");}
  public static bool IsPulse(string s){if(string.IsNullOrWhiteSpace(s))return false;Uri u;if(!s.Contains("://"))s="https://"+s;if(!Uri.TryCreate(s,UriKind.Absolute,out u))return false;return u.Scheme=="https"&&u.Host.Equals("axiom.trade",StringComparison.OrdinalIgnoreCase)&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)&&(u.AbsolutePath=="/pulse"||u.AbsolutePath=="/pulse/");}
  public static List<string> Read(){var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);bool found=false;foreach(var p in Process.GetProcessesByName("brave")){if(p.MainWindowHandle==IntPtr.Zero)continue;try{var root=AutomationElement.FromHandle(p.MainWindowHandle);if(root==null)continue;bool verified=false;var edits=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));foreach(AutomationElement el in edits){try{string name=el.Current.Name??"";if(!Regex.IsMatch(name,"address and search bar|barra de endere[cç]os|omnibox",RegexOptions.IgnoreCase))continue;object vp;if(el.TryGetCurrentPattern(ValuePattern.Pattern,out vp)&&IsPulse(((ValuePattern)vp).Current.Value)){verified=true;break;}}catch{}}if(!verified)continue;found=true;var doc=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));if(doc==null)continue;var links=doc.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)));foreach(AutomationElement el in links){if(result.Count>=50)break;try{if(el.Current.IsOffscreen)continue;var strings=new List<string>{el.Current.Name??""};if(el.Current.ControlType==ControlType.Hyperlink){object pat;if(el.TryGetCurrentPattern(ValuePattern.Pattern,out pat))strings.Add(((ValuePattern)pat).Current.Value);}foreach(var str in strings)foreach(Match m in Regex.Matches(str??"", @"\b0x[0-9a-fA-F]{40}\b"))result.Add(m.Value.ToLowerInvariant());}catch{}}}catch{}}if(!found)throw new Exception("Nenhuma aba ativa do Brave foi reconhecida como axiom.trade/pulse. Abra Pulse, selecione BNB e tente novamente. O nome acessivel da barra pode variar.");return result.Take(50).ToList();}
 }
 // Navigation is provided by the custom sidebar, keeping the original tab pages and actions.
 public class DeckTabs:TabControl {
  protected override void WndProc(ref Message m){
   if(m.Msg==0x1328&&!DesignMode){m.Result=(IntPtr)1;return;}
   base.WndProc(ref m);
  }
 }
 // Dashboard-only animation: rotating arc while work is actually in flight;
 // soft heartbeat when enabled and waiting. Static on pause or error.
 public sealed class ActivityLamp:Control {
  Color tint=Color.FromArgb(124,144,165);int animation=0;float angle=0;
  public ActivityLamp(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);Size=new Size(38,38);BackColor=Color.Transparent;TabStop=false;AccessibleName="Indicador de atividade";}
  public void Frame(Color color,int mode){bool changed=tint!=color||animation!=mode;tint=color;animation=mode;if(animation!=0)angle=(angle+(animation==2?18f:9f))%360f;if(changed||animation!=0)Invalidate();}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;float x=Width/2f,y=Height/2f,r=Math.Min(Width,Height)*.35f;var ring=new RectangleF(x-r,y-r,r*2,r*2);
   using(var pen=new Pen(Color.FromArgb(45,tint),2))g.DrawEllipse(pen,ring);
   if(animation==2){using(var pen=new Pen(tint,3)){pen.StartCap=System.Drawing.Drawing2D.LineCap.Round;pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;g.DrawArc(pen,ring,angle,110);}}
   else if(animation==1){int alpha=45+(int)(60*(1+Math.Sin(angle*Math.PI/180)));using(var brush=new SolidBrush(Color.FromArgb(alpha,tint)))g.FillEllipse(brush,ring);}
   using(var brush=new SolidBrush(tint))g.FillEllipse(brush,x-4.5f,y-4.5f,9,9);
  }
 }
 public partial class MainForm:Form {
  const string BuildLabel="V7.3  |  BUILD 518";
  readonly Color Bg=Color.FromArgb(9,11,15), PanelColor=Color.FromArgb(17,20,27), TextColor=Color.FromArgb(238,244,252), Muted=Color.FromArgb(158,169,188), Gold=Color.FromArgb(255,209,84), Green=Color.FromArgb(70,234,180);
  readonly Color BorderColor=Color.FromArgb(39,44,55), SidebarColor=Color.FromArgb(13,16,22), Red=Color.FromArgb(255,133,144), Blue=Color.FromArgb(126,185,255);
  readonly Timer pulseTimer=new Timer();readonly ToolTip hints=new ToolTip{AutoPopDelay=12000,InitialDelay=350,ReshowDelay=150};
  ActivityLamp activityLamp;Button startPaperButton,researchButton,pauseButton,opportunitySort;Label phaseLabel,lastCycleLabel,decisionCount;bool ascendingOpportunity=false,scanRunning=false,scanFailed=false;string scanPhase="Aguardando primeira consulta",scanIssue="";DateTime cycleStarted,lastSuccessfulCycle;int completedCycles;
  FlowLayoutPanel navigation; readonly Dictionary<TabPage,Button> navButtons=new Dictionary<TabPage,Button>(); Label pageTitle, modeLabel, kCount,kAudit,kPositions,kPnl,kCash,focusSymbol,focusInfo; Button focusInvestigate;
  TabPage agentPage,funnelPage;DataGridView funnelGrid,funnelBlocks;Label funnelSummary;
  TabPage diagnosticsPage;DataGridView apiGrid,diagReasons,shadowGrid;Label diagSummary,diagShadow;Button exportDiagnosticButton;
  readonly Timer healthTimer=new Timer();
  readonly DateTime sessionStarted=DateTime.UtcNow;DateTime previousHeartbeat;TimeSpan priorCpu;DateTime priorCpuTime;
  readonly Dictionary<string,string> previousDecision=new Dictionary<string,string>();readonly Dictionary<string,DateTime> decisionTimes=new Dictionary<string,DateTime>();
  readonly Dictionary<string,Token> lifecycle=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,DateTime> lifecycleTimes=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,int> recentBlocks=new Dictionary<string,int>();string lastConfig;long shadowSkipped;bool shadowFault,exporting;DateTime lastShadowSave;
  readonly List<ShadowStudy> shadows=new List<ShadowStudy>(),shadowCompleted=new List<ShadowStudy>();
  static readonly string[] StrategyNames={"Migrated Four.meme","New Pool","Momentum","Narrativa"};
  static readonly string[] ProfileNames=PaperProfile.All.Select(p=>p.Name).ToArray();
  ProfileSettings limits=ProfileSettings.Defaults(); Label portfolioMetrics,profileLimitsLabel;
  readonly Dictionary<string,Book> books=new Dictionary<string,Book>(StringComparer.Ordinal);
  readonly Dictionary<string,PendingPaper> queues=new Dictionary<string,PendingPaper>(StringComparer.Ordinal);
  readonly Dictionary<string,PendingPaper> watches=new Dictionary<string,PendingPaper>(StringComparer.Ordinal);
  readonly Dictionary<string,DateTime> holderAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase),permissionAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase),quoteAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);DateTime lastCross;
  readonly Dictionary<string,DateTime> archiveAttempts=new Dictionary<string,DateTime>(StringComparer.Ordinal),deepAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase),followAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,DateTime> alternativeAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);int lastAltCount,lastAltOk;
  readonly Dictionary<string,Token> trackedQuotes=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);
  Label researchSummary;ComboBox researchView;int lastAuditEligible,lastAuditOk,lastAuditFailures,lastDeepCount,lastFollowCount,lastFollowFailures;string followState="Acompanhamento: aguardando";
  readonly List<MarketFrame> frames=new List<MarketFrame>();
  readonly Timer monitorTimer=new Timer(),followTimer=new Timer();bool monitoring=false,following=false,closing=false,storageFault=false;string storageIssue,overrideMode;
  ComboBox portfolioView;Label monitorState,replayState;DataGridView replayGrid;DateTime lastFrame,lastMonitor;int monitorFailures,framesOnDisk;
 ComboBox strategyMode,migrationFilter,poolFilter; List<string> newsHeadlines=new List<string>(); DateTime newsAttempt; string newsState="RSS ainda nao consultado"; CheckBox dynamicExit,researchOnly; NumericUpDown dailyLoss,lossStreak,trailGap; DataGridView strategyStats,observationsGrid; Label regimeLabel,auditState; PendingPaper pending;
  DataGridView grid,positions,history,decisions; Label agentState; NumericUpDown agentLiq,agentVol,agentTop,agentDev; readonly Dictionary<string,DateTime> auditAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase); TabControl tabs; RichTextBox detail,logs,narratives; TextBox search,ca,thesis,bundle,insider,manualNarrative; Label status,cash,quote,selection; ComboBox sort; NumericUpDown minL,amount,fee,gas,slip,autoScore,autoTP,autoSL,autoMax; CheckBox autoScan,autoPaper; ListBox axiomCandidates;
  readonly Dictionary<string,Token> tokens=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase); readonly HashSet<string> autoTraded=new HashSet<string>(StringComparer.OrdinalIgnoreCase); Token selected; Book book; bool busy=false,reading=false; readonly Timer timer=new Timer(); readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BNBIntelligenceAgentV2"); readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}; 
  public static void TestLayout(){
   using(var window=new MainForm(true)){
    window.PerformLayout();
    var match=window.Controls.Find("EntradaUSD",true);
    if(window.ChosenMode()!=PortfolioRules.Shared||!window.exitSwitch.Checked||window.autoPaper.Checked||window.studio==null)throw new Exception("Inicialização do painel");if(match.Length!=1||!window.agentPage.Contains(match[0])||window.agentPage!=window.tabs.SelectedTab)throw new Exception("Entrada ausente do agente");
    var field=(NumericUpDown)match[0];if(field.Value!=window.amount.Value||field.Value!=5)throw new Exception("Valor inicial do painel");
    window.tabs.SelectedTab=window.studio;window.RefreshStudio();window.hints.Dispose();
   }
  }
  // Tests never touch the user's folder. With a folder, the window opens the saved files exactly like the real program, without timers or network.
  MainForm(bool testOnly,string data=null){
   folder=data??Path.Combine(Path.GetTempPath(),"bnb-teste-"+Guid.NewGuid().ToString("N"));ClientSize=new Size(1366,830);Font=new Font("Segoe UI",10);
   if(data!=null){OpenData();Build();RestoreDesk();LoadStudies();return;}
   book=new Book();books["Legado/manual"]=book;
   foreach(var k in StrategyNames.Concat(ProfileNames).Concat(new[]{PortfolioRules.Shared}))books[k]=new Book{Cash=k==PortfolioRules.Shared?300:100};
   Build();
  }
  void OpenData(){
   book=LoadBook("Legado/manual");books["Legado/manual"]=book;
   foreach(var name in StrategyNames.Concat(ProfileNames).Concat(new[]{PortfolioRules.Shared}))books[name]=LoadBook(name);
   foreach(var kv in books)kv.Value.HighWater=Math.Max(kv.Value.HighWater,kv.Value.Equity.Select(z=>z.Value).DefaultIfEmpty(kv.Key==PortfolioRules.Shared?300:100).Max());LoadProfileLimits();LoadDurations();LoadFrames();LoadShadows();
  }
  public MainForm(){Text="BNB Intelligence | "+BuildLabel+" • Windows";Width=1380;Height=870;MinimumSize=new Size(1080,700);StartPosition=FormStartPosition.CenterScreen;BackColor=Bg;ForeColor=TextColor;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;DiagnosticsLog.Init(Path.Combine(folder,"diagnosticos-v57"));OpenData();Build();RestoreDesk();LoadStudies();ReportRecoveries();CaptureConfiguration();healthTimer.Interval=30000;healthTimer.Tick+=delegate{HealthHeartbeat("Heartbeat");};healthTimer.Start();HealthHeartbeat("Inicio");timer.Interval=30000;timer.Tick+=async delegate{if(autoScan.Checked&&!busy)await Scan();};timer.Start();monitorTimer.Interval=5000;monitorTimer.Tick+=async delegate{RetryStorage();if((autoPaper.Checked||exitSwitch.Checked)&&!monitoring&&!closing){await Monitor();await ConfirmEmpty();await RenewExits();}};monitorTimer.Start();followTimer.Interval=15000;followTimer.Tick+=async delegate{if(autoScan.Checked||autoPaper.Checked)await FollowObservations();};followTimer.Start();pulseTimer.Interval=120;pulseTimer.Tick+=delegate{UpdateLiveUi();};pulseTimer.Start();Shown+=async delegate{if(storageFault)MessageBox.Show(storageIssue,"Armazenamento: simulacao bloqueada");else if(recoveries.Count>0)MessageBox.Show(string.Join("\n\n",recoveries),"Dados recuperados");if(!storageFault)AskLegacy();if(autoScan.Checked)await Scan();};FormClosing+=delegate{closing=true;healthTimer.Stop();HealthHeartbeat("Encerramento");SaveShadows();timer.Stop();monitorTimer.Stop();followTimer.Stop();pulseTimer.Stop();pulseTimer.Dispose();followTimer.Dispose();hints.Dispose();CancelQueues("Ordem cancelada: terminal fechado");SaveAll();DiagnosticsLog.Close();};}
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
  Label L(string text,int size=10){return new Label{Text=text,AutoSize=true,ForeColor=Muted,Font=new Font("Segoe UI",size),Margin=new Padding(6,8,6,4)};}
  Label Title(string text,int size){return new Label{Text=text,AutoSize=true,ForeColor=TextColor,Font=new Font("Segoe UI",size,FontStyle.Bold),Margin=new Padding(0)};}

  Button B(string text,Action fn,bool primary=false){var b=new Button{Text=text,AutoSize=true,Height=34,MinimumSize=new Size(0,34),Padding=new Padding(10,1,10,1),FlatStyle=FlatStyle.Flat,BackColor=primary?Gold:PanelColor,ForeColor=primary?Bg:TextColor,Margin=new Padding(4),Cursor=Cursors.Hand,Font=new Font("Segoe UI Semibold",9.5f)};b.FlatAppearance.BorderColor=primary?Gold:BorderColor;b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,214,111):Color.FromArgb(35,47,63);b.Click+=delegate{try{fn();}catch(Exception e){Log(e.Message);MessageBox.Show(e.Message,"BNB Agent");}};return b;}
  TextBox T(string text="",int width=180){return new TextBox{Text=text,Width=width,BackColor=PanelColor,ForeColor=TextColor,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(4)};}
  NumericUpDown N(decimal value,decimal maximum,decimal minimum=0,int decimals=2){return new NumericUpDown{Maximum=maximum,Minimum=minimum,Value=value,DecimalPlaces=decimals,Increment=decimals==0?1m:.01m,Width=92,BackColor=PanelColor,ForeColor=TextColor,Margin=new Padding(4)};}
  FlowLayoutPanel Flow(params Control[] c){var p=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Padding=new Padding(9,3,9,3),BackColor=PanelColor,Margin=new Padding(0,0,0,6)};p.Controls.AddRange(c);return p;}
  RichTextBox R(){return new RichTextBox{Dock=DockStyle.Fill,BackColor=PanelColor,ForeColor=TextColor,ReadOnly=true,BorderStyle=BorderStyle.None,Font=new Font("Consolas",11),DetectUrls=false,Margin=new Padding(0)};}
  DataGridView G(params string[] cols){
   var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=PanelColor,BorderStyle=BorderStyle.None,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,EnableHeadersVisualStyles=false,ColumnHeadersHeight=37,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,RowTemplate={Height=36},CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,Margin=new Padding(0)};
   g.DefaultCellStyle.BackColor=PanelColor;g.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(19,23,31);g.DefaultCellStyle.ForeColor=TextColor;g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(26,53,53);g.DefaultCellStyle.SelectionForeColor=Color.White;g.DefaultCellStyle.Padding=new Padding(8,0,6,0);g.DefaultCellStyle.Font=new Font("Segoe UI",10);
   g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(24,29,38);g.ColumnHeadersDefaultCellStyle.ForeColor=Muted;g.ColumnHeadersDefaultCellStyle.SelectionBackColor=g.ColumnHeadersDefaultCellStyle.BackColor;g.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9);g.ColumnHeadersDefaultCellStyle.Padding=new Padding(8,0,0,0);g.GridColor=BorderColor;
   foreach(var x in cols)g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=x,SortMode=DataGridViewColumnSortMode.NotSortable,MinimumWidth=45});return g;
  }
  TabPage Page(string title){var p=new TabPage(title){BackColor=Bg,ForeColor=TextColor,Padding=new Padding(12,2,12,10)};tabs.TabPages.Add(p);return p;}
  TextBox marketSearch;
  public static bool MatchesSearch(Token t,string query){
   var term=(query??"").Trim();return term.Length==0||new[]{t.Symbol,t.Name,t.Address}.Any(x=>x!=null&&x.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
  }
  public static void BindAmount(NumericUpDown source,NumericUpDown mirror,Action changed){
   bool syncing=false;
   Action<NumericUpDown,NumericUpDown> sync=(fromBox,toBox)=>{if(syncing)return;syncing=true;try{toBox.Value=fromBox.Value;}finally{syncing=false;}changed();};
   mirror.Value=source.Value;source.ValueChanged+=delegate{sync(source,mirror);};mirror.ValueChanged+=delegate{sync(mirror,source);};
  }
  Control OrderRail(){
   var rail=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=PanelColor,Margin=new Padding(9,0,0,0)};
   var stack=new TableLayoutPanel{ColumnCount=1,RowCount=0,Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(12,10,12,12),Margin=new Padding(0)};
   stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));rail.Controls.Add(stack);
   Action<Control,int> add=(c,h)=>{int i=stack.RowCount++;stack.RowStyles.Add(new RowStyle(SizeType.Absolute,h));c.Dock=DockStyle.Fill;c.Margin=new Padding(1,3,1,3);stack.Controls.Add(c,0,i);};
   var heading=Title("Simulador",14);heading.ForeColor=TextColor;add(heading,34);
   var tag=Title("Entrada por compra (US$)",10);tag.ForeColor=Gold;add(tag,27);
   var entry=N(amount.Value,amount.Maximum,amount.Minimum,2);entry.Name="EntradaUSD";entry.AccessibleName=tag.Text;entry.Font=new Font("Segoe UI Semibold",17);entry.ForeColor=Gold;entry.BackColor=Bg;entry.BorderStyle=BorderStyle.FixedSingle;entry.Increment=1;add(entry,46);
   var presets=new TableLayoutPanel{ColumnCount=4,RowCount=1,Margin=new Padding(0)};
   var options=new Dictionary<decimal,Button>();int col=0;
   foreach(decimal n in new decimal[]{1,5,10,25}){decimal value=n;presets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
    var b=B("$"+value,delegate{entry.Value=value;});b.AutoSize=false;b.Padding=new Padding(0);b.Margin=new Padding(2);b.MinimumSize=Size.Empty;b.Dock=DockStyle.Fill;
    presets.Controls.Add(b,col++,0);options[value]=b;}
   add(presets,41);
   var note=L("Alterar a entrada pausa o Auto Paper.",9);note.AutoSize=false;add(note,31);
   Action highlight=delegate{foreach(var pair in options){bool on=pair.Key==amount.Value;var b=pair.Value;b.ForeColor=on?Gold:Muted;b.BackColor=on?Color.FromArgb(49,41,23):PanelColor;b.FlatAppearance.BorderColor=on?Gold:BorderColor;}};
   BindAmount(amount,entry,delegate{
    bool wasOn=autoPaper.Checked;autoPaper.Checked=false;CancelQueues("Valor da entrada alterado");highlight();CaptureConfiguration();
    note.Text=wasOn?"Pausado. Confira e reinicie o Auto Paper.":"Entrada de "+USD((double)amount.Value)+" por compra virtual.";note.ForeColor=wasOn?Gold:Muted;
   });highlight();
   add(Title("Modo da carteira",10),26);add(strategyMode,37);
   add(startPaperButton,44);
   add(B("Pausar só entradas",delegate{autoPaper.Checked=false;exitSwitch.Checked=true;UpdateAgent();}),40);
   exitSwitch=new CheckBox{Text="Monitorar saídas virtuais",Checked=true,ForeColor=Green,AutoSize=true};
   exitSwitch.CheckedChanged+=delegate{if(!exitSwitch.Checked)autoPaper.Checked=false;UpdateAgent();};add(exitSwitch,30);
   add(pauseButton,40);add(researchButton,40);
   add(B("Paper trading  /  taxas e saídas",delegate{tabs.SelectedIndex=4;}),42);
   add(dynamicExit,32);
   var advanced=B("Limites e filtros   +",delegate{});add(advanced,42);
   var extra=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),Visible=false};int row=stack.RowCount;add(extra,0);
   int y=4;foreach(var p in new[]{new{Key="Perda diária (US$)",Box=dailyLoss},new{Key="Perdas seguidas",Box=lossStreak},new{Key="Trailing (pp)",Box=trailGap},new{Key="Top EOA máx. %",Box=agentTop},new{Key="Criador máx. %",Box=agentDev}}){
    var label=L(p.Key,9);label.Location=new Point(0,y+4);extra.Controls.Add(label);p.Box.Location=new Point(137,y);p.Box.Width=86;extra.Controls.Add(p.Box);y+=35;
   }
   var limitsButton=B("Limites por perfil",ConfigureProfiles);limitsButton.Location=new Point(0,y);extra.Controls.Add(limitsButton);
   researchOnly.Location=new Point(0,y+44);extra.Controls.Add(researchOnly);
   advanced.Click+=delegate{bool open=stack.RowStyles[row].Height==0;stack.RowStyles[row].Height=open?y+84:0;extra.Visible=open;advanced.Text=open?"Limites e filtros   −":"Limites e filtros   +";if(open)rail.ScrollControlIntoView(extra);};
   add(B("Risco e custos",ConfigureDesk),42);add(B("Ver funil",delegate{tabs.SelectedTab=funnelPage;RenderFunnel();}),42);
   add(B("Saúde das fontes",delegate{tabs.SelectedTab=diagnosticsPage;RenderDiagnostics();}),42);
   autoPaper.CheckedChanged+=delegate{if(autoPaper.Checked){note.ForeColor=Muted;note.Text="Alterar a entrada pausa o Auto Paper.";}};
   return rail;
  }
  void Build(){
   var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,BackColor=Bg,Margin=new Padding(0),Padding=new Padding(0)};
   root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,204));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,74));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(root);
   var brand=new Panel{Dock=DockStyle.Fill,BackColor=SidebarColor,Margin=new Padding(0)};
   var logo=Title("◆  BNB INTEL",17);logo.ForeColor=Gold;logo.Location=new Point(14,15);brand.Controls.Add(logo);
   var version=Title(BuildLabel,9);version.ForeColor=Muted;version.Location=new Point(17,46);brand.Controls.Add(version);root.Controls.Add(brand,0,0);
   var top=new Panel{Dock=DockStyle.Fill,BackColor=Bg,Margin=new Padding(0)};
   pageTitle=Title("Agente automático",20);pageTitle.Location=new Point(17,8);top.Controls.Add(pageTitle);
   status=L("Scanner BNB Chain  •  aguardando dados",9);status.Location=new Point(17,44);top.Controls.Add(status);
   modeLabel=Title("●  PAPER ONLY",10);modeLabel.ForeColor=Green;modeLabel.Anchor=AnchorStyles.Top|AnchorStyles.Right;top.Controls.Add(modeLabel);var build=Title("BNB SMART CHAIN",9);build.ForeColor=Muted;build.Anchor=AnchorStyles.Top|AnchorStyles.Right;top.Controls.Add(build);Action placeHeader=delegate{modeLabel.Location=new Point(Math.Max(0,top.ClientSize.Width-modeLabel.Width-20),12);build.Location=new Point(Math.Max(0,top.ClientSize.Width-build.Width-20),39);status.MaximumSize=new Size(Math.Max(160,top.ClientSize.Width-build.Width-56),24);};top.Resize+=delegate{placeHeader();};modeLabel.SizeChanged+=delegate{placeHeader();};placeHeader();root.Controls.Add(top,1,0);
   var side=new Panel{Dock=DockStyle.Fill,BackColor=SidebarColor,Margin=new Padding(0)};navigation=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(11,10,11,4),BackColor=SidebarColor};side.Controls.Add(navigation);
   var footer=new Panel{Dock=DockStyle.Bottom,Height=118,BackColor=SidebarColor};var fl=Title("BNB SMART CHAIN",9);fl.Location=new Point(16,9);fl.ForeColor=Muted;footer.Controls.Add(fl);var fm=L("Simulação local • sem ordens reais",8);fm.Location=new Point(12,29);fm.ForeColor=Green;footer.Controls.Add(fm);var updates=B("Ver atualizações",ShowUpdates);updates.Location=new Point(11,57);updates.AutoSize=false;updates.Width=182;footer.Controls.Add(updates);side.Controls.Add(footer);footer.BringToFront();root.Controls.Add(side,0,1);
   tabs=new DeckTabs{Dock=DockStyle.Fill,Appearance=TabAppearance.FlatButtons,SizeMode=TabSizeMode.Fixed,ItemSize=new Size(1,1),TabStop=false,Margin=new Padding(0),Padding=new Point(0,0)};root.Controls.Add(tabs,1,1);
   var scan=Page("RADAR");grid=G("Token","MC","Liquidez","Vol 5m","5m %","Bundle / sinal","Insider / sinal","Oport.","Risco","Narr.","Dados %");grid.Columns[0].FillWeight=155;grid.SelectionChanged+=delegate{if(grid.SelectedRows.Count>0){selected=grid.SelectedRows[0].Tag as Token;ShowDetail();}};scan.Controls.Add(grid);migrationFilter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=155,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};migrationFilter.Items.AddRange(new object[]{"Todos","Migrados Four.meme","Na curva Four.meme","Migracao ND"});migrationFilter.SelectedIndex=0;migrationFilter.SelectedIndexChanged+=delegate{RenderGrid();};search=T("",150);search.TextChanged+=delegate{RenderGrid();};minL=N(0,100000000,0,0);minL.ValueChanged+=delegate{RenderGrid();};sort=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=152,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};sort.Items.AddRange(new object[]{"Oportunidade","Liquidez","Volume 5m","Market cap","Mais recentes"});sort.SelectedIndex=0;sort.SelectedIndexChanged+=delegate{RenderGrid();};autoScan=new CheckBox{Text="Scanner 30s",AutoSize=true,Checked=true,ForeColor=TextColor,Margin=new Padding(8)};scan.Controls.Add(Flow(B("Atualizar scanner",async delegate{await Scan();},true),L("Busca"),search,L("Liq. minima USD"),minL,sort,migrationFilter,autoScan));poolFilter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=190,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};poolFilter.Items.AddRange(new object[]{"Pools com liquidez","Todos os tipos","Curva Four.meme","Pool ID 32 bytes","Sem liquidez/ID"});poolFilter.SelectedIndex=0;poolFilter.SelectedIndexChanged+=delegate{RenderGrid();};scan.Controls.Add(Flow(L("Tipo de pool"),poolFilter,L("Curvas e IDs de 32 bytes: pesquisa, sem fill.")));ca=T("",380);scan.Controls.Add(Flow(L("CA ou par BNB"),ca,B("Consultar",async delegate{await Lookup(ca.Text.Trim());}),B("Copiar CA",CopyCA),B("Investigar selecionado",delegate{tabs.SelectedIndex=1;ShowDetail();})));
   var inv=Page("INVESTIGADOR");detail=R();inv.Controls.Add(detail);bundle=T("",65);insider=T("",65);manualNarrative=T("",160);inv.Controls.Add(Flow(B("Consultar GoPlus",async delegate{await Audit();},true),B("BscScan",delegate{if(selected!=null)Process.Start("https://bscscan.com/token/"+selected.Address);}),B("Copiar CA",CopyCA),L("Bundle % manual"),bundle,L("Insider % manual"),insider,L("Narrativa manual"),manualNarrative,B("Salvar",Manual)));
   var br=Page("AXIOM / BRAVE");axiomCandidates=new ListBox{Dock=DockStyle.Fill,BackColor=PanelColor,ForeColor=TextColor,Font=new Font("Consolas",12)};br.Controls.Add(axiomCandidates);br.Controls.Add(Flow(B("Abrir Pulse no Brave",BraveReader.Open,true),B("Ler aba Pulse (experimental)",async delegate{await ReadBrave();}),B("Investigar endereco selecionado",async delegate{if(axiomCandidates.SelectedItem!=null){await Lookup(axiomCandidates.SelectedItem.ToString());tabs.SelectedIndex=1;}}),B("Copiar selecionado",delegate{if(axiomCandidates.SelectedItem!=null)Clipboard.SetText(axiomCandidates.SelectedItem.ToString());})));br.Controls.Add(Flow(L("Leitura somente de enderecos publicos visiveis. Selecione BNB no Pulse. Nenhuma compra, clique ou assinatura automatica.")));
   var narr=Page("NARRATIVAS");narratives=R();narr.Controls.Add(narratives);narr.Controls.Add(Flow(L("Classificacao local + noticias RSS quando disponiveis. Sem X ou IA semantica; coincidencias nao confirmam narrativa.")));
   var paper=Page("PAPER TRADING");var split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal};positions=G("Token","Custo USD","Saida est. USD","PnL %","Tese");history=G("Data","Token","Lado","Valor","PnL","Registro");split.Panel1.Controls.Add(positions);split.Panel2.Controls.Add(history);paper.Controls.Add(split);split.SizeChanged+=delegate{if(split.Height>400)split.SplitterDistance=Math.Min(270,split.Height-150);};cash=L("Saldo virtual",17);selection=L("Nenhum token selecionado");quote=L("Estimativa");amount=N(5,100000,.01m);fee=N(.8m,99);gas=N(.06m,100);slip=N(1,99);thesis=T("",220);foreach(var v in new[]{amount,fee,gas,slip})v.ValueChanged+=delegate{ShowQuote();RenderBook();};portfolioView=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=175,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};portfolioView.Items.AddRange(ProfileNames.Concat(new[]{PortfolioRules.Shared}).Concat(StrategyNames).Cast<object>().Concat(new object[]{"Legado/manual"}).ToArray());portfolioView.SelectedItem="Conservador";book=books["Conservador"];portfolioView.SelectedIndexChanged+=delegate{var name=Convert.ToString(portfolioView.SelectedItem);if(books.ContainsKey(name)){book=books[name];RenderBook();ShowDetail();}};paper.Controls.Add(Flow(L("Carteira exibida"),portfolioView,cash,selection));paper.Controls.Add(Flow(L("Entrada por compra (US$)"),amount,L("Taxa %"),fee,L("Gas USD"),gas,L("Desvio %"),slip,L("Tese"),thesis,B("Simular compra",async delegate{await ManualOrder(Buy);},true),B("Vender 50%",async delegate{await ManualOrder(()=>SellSelected(.5));}),B("Vender tudo",async delegate{await ManualOrder(()=>SellSelected(1));}),B("CSV",Export),B("Parar agente",Emergency)));paper.Controls.Add(Flow(quote));autoPaper=new CheckBox{Text="Auto paper (opt-in)",AutoSize=true,Checked=false,ForeColor=Gold};autoScore=N(55,100,0,0);autoTP=N(30,10000,1,0);autoSL=N(20,100,1,0);autoMax=N(1,10,1,0);paper.Controls.Add(Flow(autoPaper,L("TP %"),autoTP,L("SL %"),autoSL,B("Limites por perfil / posições",ConfigureProfiles),B("Prazos por setup",EditDurations)));
   var logpage=Page("LOGS / FONTES");logs=R();logpage.Controls.Add(logs);logpage.Controls.Add(Flow(B("Abrir pasta de dados",delegate{Directory.CreateDirectory(folder);Process.Start("explorer.exe",folder);}),B("Atualizações",ShowUpdates),B("DEX Screener docs",delegate{Process.Start("https://docs.dexscreener.com/api/reference");}),B("Axiom docs",delegate{Process.Start("https://axiom.trade/docs/axiom/finding-tokens/pulse");})));var ag=Page("AGENTE AUTO");agentPage=ag;agentState=Title("PAPER DESATIVADO",12);researchOnly=new CheckBox{Text="Auditar com paper desligado",AutoSize=true,Checked=true,ForeColor=Blue,Margin=new Padding(8)};auditState=L("Pesquisa: aguardando primeiro ciclo",9);decisions=G("Token","Oport.","Risco","Narr.","Dados","Hist.","Decisão / motivo");
   decisions.Columns[0].FillWeight=118;decisions.Columns[6].FillWeight=268;decisions.Columns[5].FillWeight=114;for(int c=1;c<=4;c++)decisions.Columns[c].FillWeight=88;
   decisions.Columns[0].DefaultCellStyle.Font=new Font("Segoe UI Semibold",10);decisions.Columns[1].SortMode=DataGridViewColumnSortMode.Programmatic;decisions.Columns[1].ValueType=typeof(double);decisions.Columns[1].DefaultCellStyle.Format="F0";
   decisions.Columns[1].HeaderCell.ToolTipText="Oportunidade heurística de 0 a 100: maior é melhor. Não é probabilidade de lucro.";
   decisions.Columns[2].HeaderCell.ToolTipText="Risco: maior é pior. ND = dados insuficientes.";
   decisions.Columns[3].HeaderCell.ToolTipText="Narrativa: índice local, maior = mais atividade. Não mede viralidade.";
   decisions.Columns[4].HeaderCell.ToolTipText="Cobertura dos dados disponíveis, não confiança de compra.";
   decisions.Columns[5].HeaderCell.ToolTipText="Confiança histórica calculada somente após 20 operações comparáveis.";
   decisions.ColumnHeaderMouseClick+=delegate(object sender,DataGridViewCellMouseEventArgs e){if(e.ColumnIndex==1)ToggleOpportunitySort();};
   decisions.CellPainting+=PaintScore;decisions.SelectionChanged+=delegate{UpdateFocus();};
   var decisionBody=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Bg,Margin=new Padding(0)};
   decisionBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));decisionBody.RowStyles.Add(new RowStyle(SizeType.Absolute,46));decisionBody.RowStyles.Add(new RowStyle(SizeType.Percent,100));decisionBody.RowStyles.Add(new RowStyle(SizeType.Absolute,68));
   var tableHeader=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor,Margin=new Padding(0,0,0,1)};var tableTitle=Title("Mercado",12);tableTitle.Location=new Point(12,12);tableHeader.Controls.Add(tableTitle);
   decisionCount=L("0 registros",9);decisionCount.Location=new Point(98,15);tableHeader.Controls.Add(decisionCount);
   opportunitySort=B("Oportunidade: maior ↓",ToggleOpportunitySort);opportunitySort.AutoSize=false;opportunitySort.Width=158;opportunitySort.Anchor=AnchorStyles.Top|AnchorStyles.Right;tableHeader.Controls.Add(opportunitySort);
   marketSearch=T("",144);marketSearch.AccessibleName="Buscar token, nome ou contrato";hints.SetToolTip(marketSearch,"Filtra só a tabela por símbolo, nome ou contrato.");
   var searchLabel=L("Buscar",9);tableHeader.Controls.Add(searchLabel);tableHeader.Controls.Add(marketSearch);
   marketSearch.TextChanged+=delegate{var t=FocusedToken();RenderDecisionGroups();ApplyOpportunitySort(t==null?null:t.Address,null);};
   Action arrangeMarket=delegate{
    int right=tableHeader.ClientSize.Width-opportunitySort.Width-8;opportunitySort.Location=new Point(Math.Max(0,right),5);
    decisionCount.Visible=right>395;int x=right>395?211:100;
    searchLabel.Location=new Point(x,14);marketSearch.Location=new Point(x+53,10);marketSearch.Width=Math.Max(44,right-x-66);
   };tableHeader.Resize+=delegate{arrangeMarket();};arrangeMarket();
   decisions.Resize+=delegate{if(decisions.Columns.Count<7)return;decisions.Columns[5].Visible=decisions.Width>=720;decisions.Columns[3].Visible=decisions.Width>=615;};
   hints.SetToolTip(opportunitySort,"Altera apenas a exibição. A ordem de avaliação e as regras do bot não mudam.");
   decisionBody.Controls.Add(tableHeader,0,0);decisionBody.Controls.Add(decisions,0,1);
   var focus=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor,Margin=new Padding(0,8,0,0)};
   focusSymbol=Title("Selecione um token",12);focusSymbol.Location=new Point(12,8);focusSymbol.AutoEllipsis=true;focusSymbol.AutoSize=false;focusSymbol.Height=25;focus.Controls.Add(focusSymbol);
   focusInfo=L("Clique duas vezes para investigar.",9);focusInfo.Location=new Point(10,33);focus.Controls.Add(focusInfo);
   focusInvestigate=B("Investigar token",delegate{var t=FocusedToken();if(t!=null){selected=t;tabs.SelectedIndex=1;ShowDetail();}});focusInvestigate.Anchor=AnchorStyles.Top|AnchorStyles.Right;focus.Controls.Add(focusInvestigate);focus.Resize+=delegate{focusInvestigate.Location=new Point(Math.Max(0,focus.ClientSize.Width-focusInvestigate.Width-12),9);focusSymbol.Width=Math.Max(80,focus.ClientSize.Width-focusInvestigate.Width-36);focusInfo.MaximumSize=new Size(Math.Max(80,focus.ClientSize.Width-focusInvestigate.Width-36),30);};decisionBody.Controls.Add(focus,0,2);decisions.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;var t=decisions.Rows[e.RowIndex].Tag as Token;if(t!=null){selected=t;tabs.SelectedIndex=1;ShowDetail();}};
   strategyMode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=180,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};strategyMode.Items.AddRange(new object[]{PortfolioRules.Lab,PortfolioRules.Shared}.Concat(ProfileNames.Cast<object>()).ToArray());strategyMode.SelectedItem=PortfolioRules.Shared;portfolioView.SelectedItem=PortfolioRules.Shared;
   strategyMode.SelectedIndexChanged+=delegate{autoPaper.Checked=false;CancelQueues("Modo de carteira alterado");var active=ActiveBookNames();if(active.Length>0)portfolioView.SelectedItem=active[0];UpdateMetrics();CaptureConfiguration();RenderFunnel();};
   dynamicExit=new CheckBox{Text="Saídas dinâmicas",Checked=true,AutoSize=true,ForeColor=TextColor,Margin=new Padding(8)};
   dailyLoss=N(10,100000,1);lossStreak=N(3,30,1,0);trailGap=N(12,100,1,0);
   regimeLabel=L("Amplitude do scanner: aguardando",10);
   exposure=N(15,1000000,.01m);ddLimit=N(15,100,1);agentLiq=N(10000,100000000,0,0);agentVol=N(500,100000000,0,0);agentTop=N(45,100,0,0);agentDev=N(10,100,0,0);
   startPaperButton=B("INICIAR AUTO PAPER",async delegate{if(autoPaper.Checked&&autoScan.Checked)return;if(storageFault){UpdateAgent();return;}exitSwitch.Checked=true;autoScan.Checked=true;autoPaper.Checked=true;UpdateAgent();await Scan();},true);
   startPaperButton.AutoSize=false;startPaperButton.Width=194;startPaperButton.AccessibleName="Iniciar auto paper, apenas simulação";
   researchButton=B("SÓ PESQUISAR",async delegate{autoPaper.Checked=false;researchOnly.Checked=true;autoScan.Checked=true;UpdateAgent();await Scan();});
   pauseButton=B("PAUSAR TUDO • F12",Emergency);
   hints.SetToolTip(startPaperButton,"Inicia pesquisa e compras/vendas virtuais. Nunca envia ordens reais.");
   hints.SetToolTip(researchButton,"Realiza pesquisas e auditorias sem simular operações automáticas.");
   hints.SetToolTip(pauseButton,"Desativa o auto paper e o scanner automático; uma consulta em curso pode terminar sem executar novas operações automáticas.");
   var activity=BuildActivityPanel();

   
   var research=Page("LABORATORIO");var researchSplit=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal};strategyStats=G("Carteira","Caixa","Fechadas","Acertos","PnL época","PF","Expect./trade","DD total","Abertas");strategyStats.Columns[0].FillWeight=150;
   observationsGrid=G("Hora","Token","Carteira","Motivo","30min bruto","120min bruto");observationsGrid.Columns[3].FillWeight=220;researchSplit.Panel1.Controls.Add(strategyStats);researchSplit.Panel2.Controls.Add(observationsGrid);research.Controls.Add(researchSplit);
   researchSummary=L("Observacoes: aguardando dados",9);researchView=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=175,BackColor=PanelColor,ForeColor=TextColor,FlatStyle=FlatStyle.Flat};
   researchView.Items.AddRange(new object[]{"Todas (V7.3)","Historico total"});researchView.SelectedIndex=0;researchView.SelectedIndexChanged+=delegate{RenderResearch();};
   research.Controls.Add(Flow(researchSummary));research.Controls.Add(Flow(L("Resultados"),researchView,B("Observações • todas CSV",ExportObservations),B("Operações • todas CSV",ExportAllTrades),B("Resumo • todas CSV",ExportSummary),B("Faixas de MC",ShowMcap)));
   hints.SetToolTip(researchView,"V7.3 separa resultados da nova logica. Historico total mantem as operacoes anteriores. Caixa e DD total sao do livro completo.");hints.SetToolTip(researchSummary,"*Rejeicoes com preco bruto comparavel +30% apos 30min; registros por carteira, nao lucro executavel nem tokens unicos. Janela ativa apenas; exportacao inclui o arquivo.");
   researchSplit.SizeChanged+=delegate{if(researchSplit.Height>400)researchSplit.SplitterDistance=Math.Min(235,researchSplit.Height-150);};
   funnelPage=Page("PERFIS / FUNIL");var funnelSplit=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal};
   funnelGrid=G("Perfil","Radar","Mercado","Contrato","Grafico","BSC","Setup / custo","Cotacao dupla","Carteira","Fila");funnelGrid.Columns[0].FillWeight=150;
   funnelBlocks=G("Perfil","Primeiro bloqueio","Tokens");funnelBlocks.Columns[1].FillWeight=280;
   funnelSplit.Panel1.Controls.Add(funnelGrid);funnelSplit.Panel2.Controls.Add(funnelBlocks);funnelPage.Controls.Add(funnelSplit);
   funnelSplit.SizeChanged+=delegate{if(funnelSplit.Height>300)funnelSplit.SplitterDistance=Math.Min(190,funnelSplit.Height-120);};
   funnelSummary=L("Aguardando scanner",10);funnelPage.Controls.Add(Flow(funnelSummary));
   profileLimitsLabel=L("",9);RefreshProfileLimits();funnelPage.Controls.Add(Flow(profileLimitsLabel));
   funnelPage.Controls.Add(Flow(B("Configurar limites",ConfigureProfiles),L("Laboratório: $100 por perfil. Carteira única: $300 próprios. Mesmos gates críticos; não soma saldos entre modos.",10),B("Atualizar funil",RenderFunnel)));
   var replay=Page("REPLAY / TESTES");replayGrid=G("Estrategia","Periodo","Fechadas","Win %","PnL","PnL c/ abertas","PF","Expectativa","DD max","Abertas","Parciais","Compras/obs.","Lacunas");replayGrid.Columns[0].FillWeight=replayGrid.Columns[1].FillWeight=150;replay.Controls.Add(replayGrid);replayState=L("Replay: aguardando capturas locais",10);replay.Controls.Add(Flow(B("Executar replay 70/30",RunReplay,true),B("Testar falhas",RunDiagnostics),B("Exportar capturas",ExportFrames),replayState));replay.Controls.Add(Flow(L("Replay build 516: observacao, fila, venda parcial, trailing e limites de risco. Lacunas = mais de 60s sem preco de uma posicao. Limites conhecidos: REVISAO-516.md. Nao indica lucro futuro.")));
   diagnosticsPage=Page("DIAGNOSTICOS");BuildDiagnosticsPage();
   monitorState=L("Monitor: aguardando posições",9);regimeLabel.Font=new Font("Segoe UI",9);
   var telemetry=Flow(monitorState,auditState,regimeLabel);telemetry.Padding=new Padding(5,0,5,0);telemetry.Margin=new Padding(0,0,0,6);
   portfolioMetrics=L("Caixa e PnL virtual por modo",9);
   diagnosticsPage.Controls.Add(telemetry);
   var workspace=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Bg,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
   workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,294));workspace.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   var left=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=new Padding(0),ColumnCount=1,RowCount=2};
   left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.Absolute,74));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   activity.Dock=DockStyle.Fill;left.Controls.Add(activity,0,0);left.Controls.Add(decisionBody,0,1);
   workspace.Controls.Add(left,0,0);workspace.Controls.Add(OrderRail(),1,0);
   ag.Controls.Add(workspace);ag.Controls.Add(Flow(portfolioMetrics));ag.Controls.Add(MetricStrip());
   autoPaper.CheckedChanged+=delegate{if(!autoPaper.Checked){CancelQueues("Ordem cancelada: auto paper pausado");if(!storageFault)SaveAll();}if(autoPaper.Checked)exitSwitch.Checked=true;if(autoPaper.Checked&&storageFault){autoPaper.Checked=false;return;}UpdateAgent();};autoScan.CheckedChanged+=delegate{UpdateAgent();};researchOnly.CheckedChanged+=delegate{UpdateAgent();};foreach(TabPage page in tabs.TabPages)FixPage(page);
   BuildStudio();
   AddNav(ag,"Agente automático","◉");AddNav(scan,"Radar de tokens","▤");AddNav(inv,"Investigador","⌕");AddNav(narr,"Narrativas","≋");AddNav(paper,"Paper trading","↗");AddNav(br,"Axiom / Brave","↗");AddNav(research,"Laboratório","▧");AddNav(studio,"Pesquisa Pro","◎");AddNav(funnelPage,"Perfis / funil","▥");AddNav(replay,"Replay / testes","◫");AddNav(diagnosticsPage,"Diagnósticos","◈");AddNav(logpage,"Logs e fontes","≡");
   tabs.SelectedIndexChanged+=delegate{UpdateNav();if(tabs.SelectedTab==funnelPage)RenderFunnel();if(tabs.SelectedTab==diagnosticsPage)RenderDiagnostics();if(tabs.SelectedTab==studio)RefreshStudio();};tabs.SelectedTab=ag;UpdateNav();UpdateAgent();ApplyOpportunitySort(null,null);UpdateFocus();
   
   Log(BuildLabel+" • arquivo historico sem descarte por quantidade; cotacoes por par, qualidade registrada, fila de auditoria em duas etapas; nova coorte de testes; monitor visual de atividade e ordenação de oportunidades; carteiras independentes, replay local, monitor e diagnosticos; indices separados; calibracao historica somente apos 20 operacoes comparaveis. Fontes publicas: DEX Screener, GeckoTerminal, GoPlus e PublicNode. Axiom somente leitura experimental. Sem X/IA semantica, sem ordens reais.");RenderBook();}
  void ShowUpdates(){string updateLog=Path.Combine(Application.StartupPath,".atualizador","log.txt");string summary=BuildLabel+"\n\nEsta versão está em execução. O atualizador consulta a publicação ao abrir o launcher.\n\n";try{if(File.Exists(updateLog)){var lines=File.ReadAllLines(updateLog);summary+=string.Join(Environment.NewLine,lines.Skip(Math.Max(0,lines.Length-8)).ToArray());}else summary+="Log local do atualizador não encontrado. Abra pelo BNB-Intelligence.exe ou iniciar.cmd.";}catch(Exception e){summary+="Não foi possível ler o log: "+e.Message;}MessageBox.Show(this,summary,"Atualizações • BNB Intelligence",MessageBoxButtons.OK,MessageBoxIcon.Information);}
  void AddNav(TabPage page,string title,string glyph){
   var b=new Button{Text=glyph+"   "+title,Tag=title,Width=182,Height=38,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(8,0,0,0),FlatStyle=FlatStyle.Flat,BackColor=SidebarColor,ForeColor=Muted,Font=new Font("Segoe UI Semibold",9.5f),Margin=new Padding(0,2,0,3),Cursor=Cursors.Hand};
   b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=PanelColor;b.Paint+=delegate(object sender,PaintEventArgs e){if(tabs.SelectedTab==page)using(var pen=new Pen(Green,3))e.Graphics.DrawLine(pen,1,8,1,b.Height-8);};b.Click+=delegate{tabs.SelectedTab=page;};navigation.Controls.Add(b);navButtons[page]=b;
  }
  void UpdateNav(){if(tabs.SelectedTab==null)return;foreach(var v in navButtons){bool on=v.Key==tabs.SelectedTab;v.Value.BackColor=on?Color.FromArgb(19,48,43):SidebarColor;v.Value.ForeColor=on?Green:Muted;v.Value.Invalidate();if(on)pageTitle.Text=Convert.ToString(v.Value.Tag);}}
  Panel MetricCard(string caption,out Label metric,Color accent){
   var card=new Panel{Dock=DockStyle.Fill,MinimumSize=new Size(0,64),BackColor=PanelColor,Margin=new Padding(0,0,8,0)};card.Paint+=delegate(object sender,PaintEventArgs e){using(var pen=new Pen(BorderColor))e.Graphics.DrawRectangle(pen,0,0,Math.Max(0,card.Width-1),Math.Max(0,card.Height-1));using(var brush=new SolidBrush(accent))e.Graphics.FillRectangle(brush,1,12,3,41);};
   var label=L(caption,9);label.Location=new Point(12,9);card.Controls.Add(label);
   metric=Title("—",18);metric.ForeColor=accent;metric.Location=new Point(12,28);card.Controls.Add(metric);
   return card;
  }
  Control MetricStrip(){
   var strip=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=5,RowCount=1,Height=68,MinimumSize=new Size(0,68),BackColor=Bg,Margin=new Padding(0,0,0,8)};
   for(int i=0;i<5;i++)strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20));
   strip.Controls.Add(MetricCard("TOKENS NO RADAR",out kCount,TextColor),0,0);
   strip.Controls.Add(MetricCard("AUDITORIAS",out kAudit,Blue),1,0);
   strip.Controls.Add(MetricCard("ATIVOS / POSIÇÕES",out kPositions,TextColor),2,0);
   strip.Controls.Add(MetricCard("CAIXA VIRTUAL",out kCash,Gold),3,0);
   strip.Controls.Add(MetricCard("PNL REALIZADO",out kPnl,Green),4,0);
   return strip;
  }
  double? MarkValue(Position p){var t=PositionQuote(p);return Timely(t,15)&&Priced(t)?(double?)NetSell(p,t,1):null;}
  void UpdateMetrics(){if(kCount==null||book==null)return;kCount.Text=tokens.Values.Count(t=>Fresh(t)).ToString();kAudit.Text=tokens.Values.Count(t=>t.RecentSecurity&&Fresh(t)).ToString();
   var names=ActiveBookNames();var active=names.Select(n=>books[n]).ToArray();var pos=active.SelectMany(b=>b.Positions).ToArray();
   kPositions.Text=PortfolioRules.Unique(active)+" / "+pos.Length;kCash.Text=USD(active.Sum(b=>b.Cash));double pnl=active.Sum(b=>b.History.Sum(x=>x.Pnl??0));kPnl.Text=(pnl>0?"+":"")+USD(pnl);kPnl.ForeColor=pnl<0?Red:Green;
   var values=pos.Select(MarkValue).ToArray();bool known=values.All(x=>x.HasValue);double cost=pos.Sum(x=>x.Cost);int other=books.Where(x=>!names.Contains(x.Key)).Sum(x=>x.Value.Positions.Count);if(portfolioMetrics!=null)portfolioMetrics.Text=ChosenMode()+" | Em posições "+USD(cost)+" | PnL não realizado "+(known?USD(values.Sum(x=>x.Value)-cost):"ND")+" | Patrimônio "+(known?USD(active.Sum(x=>x.Cash)+values.Sum(x=>x.Value)):"ND")+(other>0?" | "+other+" posições em outras carteiras (saídas monitoradas quando ativo)":"");
   if(portfolioMetrics!=null&&names.Length>0){var stops=new List<string>();foreach(var n in names)ViewBook(n,()=>{string why=RiskStop();if(why!=null)stops.Add(names.Length>1?n+": "+why:why);});if(stops.Count>0)portfolioMetrics.Text+=" | ENTRADAS BLOQUEADAS: "+string.Join("; ",stops);portfolioMetrics.ForeColor=stops.Count>0?Gold:Muted;}
  }
  Token FocusedToken(){return decisions!=null&&decisions.SelectedRows.Count>0?decisions.SelectedRows[0].Tag as Token:null;}
  void UpdateFocus(){if(focusSymbol==null)return;var t=FocusedToken();focusSymbol.Text=t==null?"Selecione um token":t.Symbol+"   "+t.Name;focusInfo.Text=t==null?"Clique duas vezes para investigar.":USD(t.MC)+" MC | "+USD(t.Liquidity)+" liq. | "+(Strategy(t)??"Sem setup")+" | "+(t.Structure??"Grafico ND");if(focusInvestigate!=null)focusInvestigate.Enabled=t!=null;}
  void PaintScore(object sender,DataGridViewCellPaintingEventArgs e){
   if(e.RowIndex<0||e.ColumnIndex<1||e.ColumnIndex>4)return;
   string raw=Convert.ToString(e.FormattedValue);double value;if(!double.TryParse(raw.Replace("%",""),NumberStyles.Float,CultureInfo.InvariantCulture,out value))return;
   var b=e.CellBounds;var fg=e.ColumnIndex==2?(value>=65?Red:value>=35?Gold:Green):e.ColumnIndex==4?Blue:e.ColumnIndex==3?Gold:Green;
   e.PaintBackground(b,true);int x=b.X+9,y=b.Y+b.Height-9,w=Math.Max(1,b.Width-18);
   using(var brush=new SolidBrush(BorderColor))e.Graphics.FillRectangle(brush,x,y,w,3);
   using(var brush=new SolidBrush(fg))e.Graphics.FillRectangle(brush,x,y,(float)(w*Math.Max(0,Math.Min(100,value))/100),3);
   var textRect=new Rectangle(x,b.Y+1,w,b.Height-10);using(var font=new Font("Segoe UI Semibold",10))TextRenderer.DrawText(e.Graphics,raw,font,textRect,fg,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis);
   e.Paint(b,DataGridViewPaintParts.Border);e.Handled=true;
  }
  void FixPage(TabPage page){var all=page.Controls.Cast<Control>().ToArray();var fill=all.FirstOrDefault(c=>c.Dock==DockStyle.Fill);if(fill==null)return;var bars=all.Where(c=>c!=fill).Reverse().ToArray();page.Controls.Clear();var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=bars.Length+1,Margin=new Padding(0)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<bars.Length;i++){layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));bars[i].Dock=DockStyle.Fill;layout.Controls.Add(bars[i],0,i);}layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.Controls.Add(fill,0,bars.Length);page.Controls.Add(layout);}
  Control BuildActivityPanel(){
   var panel=new Panel{Dock=DockStyle.Top,Height=68,MinimumSize=new Size(0,68),BackColor=PanelColor,Margin=new Padding(0,0,0,6)};
   panel.Paint+=delegate(object sender,PaintEventArgs e){using(var pen=new Pen(BorderColor))e.Graphics.DrawRectangle(pen,0,0,Math.Max(0,panel.Width-1),Math.Max(0,panel.Height-1));};
   activityLamp=new ActivityLamp{Location=new Point(10,15)};panel.Controls.Add(activityLamp);
   agentState.Location=new Point(54,8);panel.Controls.Add(agentState);
   phaseLabel=L("Aguardando primeira consulta",9);phaseLabel.Location=new Point(54,36);phaseLabel.AutoSize=false;phaseLabel.Height=25;phaseLabel.AutoEllipsis=true;panel.Controls.Add(phaseLabel);
   lastCycleLabel=Title("Último ciclo: —",9);lastCycleLabel.ForeColor=Muted;lastCycleLabel.Anchor=AnchorStyles.Top|AnchorStyles.Right;panel.Controls.Add(lastCycleLabel);
   Action place=delegate{lastCycleLabel.Location=new Point(Math.Max(0,panel.ClientSize.Width-lastCycleLabel.Width-13),12);agentState.AutoSize=false;agentState.AutoEllipsis=true;agentState.Size=new Size(Math.Max(60,lastCycleLabel.Left-60),25);phaseLabel.Width=Math.Max(40,panel.ClientSize.Width-68);};
   panel.Resize+=delegate{place();};lastCycleLabel.SizeChanged+=delegate{place();};place();
   hints.SetToolTip(activityLamp,"Anel girando: ciclo ou monitor em execução. Pulso suave: agente habilitado, aguardando. Sem movimento: pausado ou falha.");
   hints.SetToolTip(lastCycleLabel,"Hora local da última conclusão com dados de mercado. Não confirma que todas as fontes responderam.");
   return panel;
  }
  static void SetLabel(Label l,string value,Color color){if(l==null)return;if(l.Text!=value)l.Text=value;if(l.ForeColor!=color)l.ForeColor=color;}
  void SetModeButton(Button b,string value,Color back,Color fore,Color border){if(b==null)return;if(b.Text!=value)b.Text=value;if(b.BackColor!=back)b.BackColor=back;if(b.ForeColor!=fore)b.ForeColor=fore;if(b.FlatAppearance.BorderColor!=border)b.FlatAppearance.BorderColor=border;}
  void UpdateLiveUi(){
   if(closing||startPaperButton==null||phaseLabel==null)return;
   bool paper=autoPaper.Checked&&!storageFault,scan=autoScan.Checked,work=scanRunning||monitoring||following||busy,enabled=paper||scan;DateTime now=DateTime.UtcNow;
   bool stale=lastSuccessfulCycle!=DateTime.MinValue&&now-lastSuccessfulCycle>TimeSpan.FromMinutes(2);
   Color signal=storageFault?Red:!enabled?Muted:scanFailed&&!scanRunning?Red:!scan&&paper?Gold:scan&&lastSuccessfulCycle==DateTime.MinValue?Gold:stale&&scan?Gold:paper?Green:Blue;
   string mode=storageFault?"PAPER BLOQUEADO":paper?(scan?"AUTO PAPER ATIVO":"PAPER ATIVO • SCANNER PAUSADO"):scan?(researchOnly.Checked?"PESQUISA ATIVA • PAPER DESLIGADO":"SCANNER ATIVO • PAPER DESLIGADO"):exitSwitch.Checked?"SOMENTE SAÍDAS":"AGENTE PAUSADO";
   string phase;
   if(storageFault)phase="Simulação bloqueada por falha de armazenamento. Consulte Logs e fontes.";
   else if(scanRunning)phase=scanPhase+"  •  "+Math.Max(0,(int)(now-cycleStarted).TotalSeconds)+"s"+(enabled?"":"  •  pausa solicitada");
   else if(monitoring)phase="Monitor de posições virtuais em execução";
   else if(following)phase="Acompanhando retornos de 30 e 120 minutos";
   else if(busy)phase="Consulta manual em andamento";
   else if(!enabled)phase=exitSwitch.Checked?"Monitor de saídas ligado • entradas e scanner pausados":"Scanner automático e auto paper desativados";
   else if(scanFailed)phase="Último ciclo falhou: "+scanIssue+(scan?"  •  aguardando nova tentativa":"");
   else if(!scan)phase="Monitor virtual habilitado; scanner de entradas desativado";
   else if(lastSuccessfulCycle==DateTime.MinValue)phase="Aguardando primeira conclusão do scanner";
   else if(stale)phase="Dados do último ciclo antigos  •  aguardando nova consulta";
   else phase="Aguardando próximo ciclo  •  scanner a cada 30s"+(paper?"  •  monitor a cada 5s":"");
   SetLabel(agentState,mode,signal);SetLabel(phaseLabel,phase,enabled&&scanFailed&&!scanRunning?Red:Muted);SetLabel(lastCycleLabel,"Ciclo "+(lastSuccessfulCycle==DateTime.MinValue?"—":lastSuccessfulCycle.ToLocalTime().ToString("HH:mm:ss")+"  ·  #"+completedCycles),Muted);
   activityLamp.Frame(signal,storageFault?0:work?2:enabled&&!scanFailed?1:0);
   SetModeButton(startPaperButton,storageFault?"PAPER BLOQUEADO":paper?"● AUTO PAPER ATIVO":"INICIAR AUTO PAPER",storageFault?PanelColor:paper?Color.FromArgb(19,82,70):Gold,storageFault?Red:paper?Green:Bg,storageFault?Red:paper?Green:Gold);
   startPaperButton.FlatAppearance.MouseOverBackColor=paper?Color.FromArgb(27,103,88):storageFault?PanelColor:Color.FromArgb(255,221,136);
   SetModeButton(researchButton,scan&&!paper&&researchOnly.Checked?"● PESQUISA ATIVA":"SÓ PESQUISAR",scan&&!paper&&researchOnly.Checked?Color.FromArgb(25,53,77):PanelColor,scan&&!paper&&researchOnly.Checked?Blue:TextColor,scan&&!paper&&researchOnly.Checked?Blue:BorderColor);
   SetModeButton(pauseButton,!enabled&&!exitSwitch.Checked?"● PAUSADO":"PAUSAR TUDO • F12",PanelColor,!enabled?Muted:TextColor,BorderColor);
   SetLabel(modeLabel,paper?"● PAPER ONLY  •  ATIVO":exitSwitch.Checked&&!storageFault?"PAPER  •  SAÍDAS LIGADAS":"PAPER  •  SAÍDAS DESLIGADAS",paper?Green:Gold);
  }
  void UpdateAgent(){UpdateLiveUi();UpdateMetrics();}
  void SetScanPhase(string phase){scanPhase=phase;UpdateLiveUi();}
  void ToggleOpportunitySort(){ascendingOpportunity=!ascendingOpportunity;var t=FocusedToken();string reason=decisions.SelectedRows.Count>0?Convert.ToString(decisions.SelectedRows[0].Cells[6].Value):null;ApplyOpportunitySort(t==null?null:t.Address,reason);}
  public static void SortOpportunityGrid(DataGridView view,bool ascending){
   if(view.Rows.Count>0)view.Sort(view.Columns[1],ascending?System.ComponentModel.ListSortDirection.Ascending:System.ComponentModel.ListSortDirection.Descending);
   view.Columns[1].HeaderCell.SortGlyphDirection=ascending?SortOrder.Ascending:SortOrder.Descending;
  }
  void ApplyOpportunitySort(string address,string reason){
   if(decisions==null||opportunitySort==null)return;
   opportunitySort.Text=ascendingOpportunity?"Menor oport. ↑":"Maior oport. ↓";
   SortOpportunityGrid(decisions,ascendingOpportunity);
   var all=decisions.Rows.Cast<DataGridViewRow>().ToArray();var pick=all.FirstOrDefault(r=>r.Tag is Token&&((Token)r.Tag).Address==address&&Convert.ToString(r.Cells[6].Value)==reason)??all.FirstOrDefault(r=>r.Tag is Token&&((Token)r.Tag).Address==address)??all.FirstOrDefault();
   if(pick!=null){decisions.ClearSelection();decisions.CurrentCell=pick.Cells[0];pick.Selected=true;}
   decisionCount.Text=all.Length+" / "+groups.Count+" tokens";
   UpdateFocus();
  }

  static string USD(double? n){return n.HasValue?n.Value.ToString("C2",CultureInfo.GetCultureInfo("en-US")):"—";}static string P(double? n){return n.HasValue?n.Value.ToString("F1",CultureInfo.InvariantCulture)+"%":"—";}static string Dec(double? n){return n.HasValue?n.Value.ToString("0.########",CultureInfo.InvariantCulture):"—";}
  void Log(string text){if(logs!=null){if(logs.TextLength>500000){logs.Select(0,100000);logs.SelectedText="";logs.SelectionStart=logs.TextLength;}logs.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+text+Environment.NewLine);}}
  void CopyCA(){if(selected!=null){Clipboard.SetText(selected.Address);Log("CA copiado; confira token e rede antes de usar.");}}
  bool Fresh(Token t){return t!=null&&t.Price>0&&DateTime.UtcNow-t.Seen<TimeSpan.FromMinutes(2);}
  void Merge(Token t){Token old;if(tokens.TryGetValue(t.Address,out old)){if(old.Seen>t.Seen)return;t.Migrated=old.Migrated;t.MigrationSeen=old.MigrationSeen;t.MigrationEvidence=old.MigrationEvidence;if(ObservationResearch.SamePair(old.Pair,old.Dex,t)){t.Bars=old.Bars;t.Links=old.Links;t.LinksAt=old.LinksAt;}t.ChartSeen=old.ChartSeen;t.ChartPair=old.ChartPair;t.Structure=old.Structure;t.ChartEvidence=old.ChartEvidence;t.FibRetracement=old.FibRetracement;t.VolumeRatio=old.VolumeRatio;t.Uniformity=old.Uniformity;t.Support=old.Support;t.Resistance=old.Resistance;t.CandleCount=old.CandleCount;t.MultiRecipientTx=old.MultiRecipientTx;t.CreatorOverlap=old.CreatorOverlap;t.TransferEvents=old.TransferEvents;t.PeakBlockShare=old.PeakBlockShare;t.RepeatedRecipientShare=old.RepeatedRecipientShare;t.CarryVolume(old);t.NarrativeScore=old.NarrativeScore;t.OwnerRisks=old.OwnerRisks;t.OwnerMissing=old.OwnerMissing;t.CopyAlternative(old);t.SecuritySeen=old.SecuritySeen;t.SecurityIssue=old.SecurityIssue;t.SecurityFields=old.SecurityFields;t.CopyHolderAlt(old);t.Permission=old.Permission;t.ConfirmedPrice=old.ConfirmedPrice;t.Creator=old.Creator;t.ChainSeen=string.Equals(t.Pair,old.Pair,StringComparison.OrdinalIgnoreCase)?old.ChainSeen:DateTime.MinValue;t.ChainEvidence=old.ChainEvidence;t.RecentRecipients=old.RecentRecipients;t.PeakBlockRecipients=old.PeakBlockRecipients;t.CreatorRecipients=old.CreatorRecipients;t.Top=old.Top;t.Bundle=old.Bundle;t.Insider=old.Insider;t.Dev=old.Dev;t.Holders=old.Holders;t.BuyTax=old.BuyTax;t.SellTax=old.SellTax;t.LP=old.LP;t.Honey=old.Honey;t.Mint=old.Mint;t.Blacklist=old.Blacklist;t.CannotSell=old.CannotSell;t.HolderRows=old.HolderRows;t.ManualSource=old.ManualSource;if(old.ManualSource!=null)t.Narrative=old.Narrative;}tokens[t.Address]=t;if(selected!=null&&selected.Address==t.Address)selected=t;}
  void ApplyAudit(Token audited){DiagnosticsLog.Audit(audited,"Auditoria aplicada");Token current;if(tokens.TryGetValue(audited.Address,out current)&&current.Seen>audited.Seen){
   audited.Price=current.Price;audited.MC=current.MC;audited.Liquidity=current.Liquidity;audited.Volume=current.Volume;audited.Change=current.Change;audited.Buys=current.Buys;audited.Sells=current.Sells;audited.Age=current.Age;audited.Seen=current.Seen;if(!string.Equals(audited.Pair,current.Pair,StringComparison.OrdinalIgnoreCase))audited.ChainSeen=DateTime.MinValue;audited.Pair=current.Pair;audited.Dex=current.Dex;audited.Source=current.Source;audited.VolumeGrowth=current.VolumeGrowth;audited.VolumeBase=current.VolumeBase;audited.VolumeBaseSeen=current.VolumeBaseSeen;audited.VolumeNext=current.VolumeNext;audited.VolumeNextSeen=current.VolumeNextSeen;audited.NarrativeScore=current.NarrativeScore;}
   if(tokens.TryGetValue(audited.Address,out current)){if(current.HolderVerified!=null&&(audited.HolderVerified==null||current.HolderVerified.Seen>audited.HolderVerified.Seen))audited.CopyHolderAlt(current);audited.Permission=PermissionProof.Newest(audited.Permission,current.Permission);if(current.ConfirmedPrice!=null&&(audited.ConfirmedPrice==null||current.ConfirmedPrice.Seen>audited.ConfirmedPrice.Seen))audited.ConfirmedPrice=current.ConfirmedPrice;}
   tokens[audited.Address]=audited;if(selected!=null&&selected.Address==audited.Address)selected=audited;
  }
  void TrackQuotes(IEnumerable<Token> rows,string context="Cotacao"){
   var now=DateTime.UtcNow;foreach(var key in trackedQuotes.Where(x=>now-x.Value.Seen>TimeSpan.FromMinutes(2)).Select(x=>x.Key).ToArray())trackedQuotes.Remove(key);
   TrackEmpty(rows);
   foreach(var t in rows){DiagnosticsLog.Quote(t,context);if(!ObservationResearch.MarketQuote(t))continue;var key=ObservationResearch.Key(t);Token old;if(!trackedQuotes.TryGetValue(key,out old)||old.Seen<=t.Seen)trackedQuotes[key]=t;}
  }
  // A held pool reported with zero liquidity is suspect: from the first reading on it has no price, no sale and no new entries.
  // Three zeros in a row over 10s only justify asking BNB Chain, because one provider may repeat the same wrong data.
  // The total loss is recorded only while the pool's own balance, read on chain, confirms it. Without proof the value stays unknown.
  sealed class EmptyPool {public DateTime First,Checked;public int Count;public Token Last;public PoolProof Proof;}
  readonly Dictionary<string,EmptyPool> emptyPools=new Dictionary<string,EmptyPool>(StringComparer.OrdinalIgnoreCase);
  static bool Proven(EmptyPool x){return x.Proof!=null&&x.Proof.Empty==true&&DateTime.UtcNow-x.Proof.Seen<=TimeSpan.FromSeconds(60);}
  void TrackEmpty(IEnumerable<Token> rows){
   var held=new HashSet<string>(books.Values.SelectMany(b=>b.Positions).Select(p=>ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex)),StringComparer.OrdinalIgnoreCase);
   foreach(var key in emptyPools.Keys.Where(k=>!held.Contains(k)).ToArray())emptyPools.Remove(key);
   foreach(var t in rows){string key=ObservationResearch.Key(t);if(!held.Contains(key))continue;EmptyPool x;bool known=emptyPools.TryGetValue(key,out x);
    if(known&&t.Seen<x.Last.Seen)continue;
    if(!(t.Liquidity>=0)){if(known)x.Count=0;continue;} // unknown or invalid: breaks the sequence, clears nothing
    if(t.Liquidity>0){if(known&&Proven(x))x.Count=0;else emptyPools.Remove(key);continue;}
    if(!known){emptyPools[key]=new EmptyPool{First=t.Seen,Count=1,Last=t};continue;}
    if(x.Count==0||t.Seen-x.Last.Seen>TimeSpan.FromSeconds(60)){x.First=t.Seen;x.Count=1;}else if(t.Seen>x.Last.Seen)x.Count++;
    x.Last=t;
   }
  }
  // A suspect pool that did not come back in an answer, or whose answer failed.
  void MissedPools(IEnumerable<Token> rows){var seen=new HashSet<string>(rows.Select(ObservationResearch.Key),StringComparer.OrdinalIgnoreCase);foreach(var x in emptyPools)if(!seen.Contains(x.Key))x.Value.Count=0;}
  EmptyPool SuspectPool(Position p){EmptyPool x;return !string.IsNullOrEmpty(p.EntryPair)&&emptyPools.TryGetValue(ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex),out x)?x:null;}
  bool Suspect(string address){return emptyPools.Values.Any(x=>string.Equals(x.Last.Address,address,StringComparison.OrdinalIgnoreCase));}
  static bool Repeated(EmptyPool x){return x.Count>=3&&x.Last.Seen-x.First>=TimeSpan.FromSeconds(10);}
  Token Drained(Position p){var x=SuspectPool(p);return x!=null&&Repeated(x)&&Proven(x)&&DateTime.UtcNow-x.Last.Seen<=TimeSpan.FromSeconds(15)?x.Last:null;}
  bool confirming;
  async Task ConfirmEmpty(){
   if(confirming||closing||storageFault)return;var now=DateTime.UtcNow;
   var x=emptyPools.Values.Where(e=>(Repeated(e)||e.Proof!=null)&&now-e.Checked>=TimeSpan.FromSeconds(20)).OrderBy(e=>e.Checked).FirstOrDefault();if(x==null)return;
   confirming=true;x.Checked=now;var before=x.Proof;
   try{x.Proof=await Task.Run(()=>PublicApi.PoolReserve(x.Last));if(!closing&&(before==null||before.Empty!=x.Proof.Empty))Log("Liquidez zerada em "+x.Last.Symbol+": "+PoolState(x));}
   catch(Exception e){Log("Confirmacao de liquidez: "+e.Message);}finally{confirming=false;}
  }
  static string PoolState(EmptyPool x){return x.Proof==null?"aguardando confirmacao":x.Proof.Empty==true?(x.Proof.Residual?"saldo residual":"saldo zero")+" confirmado por dois nos da BNB Chain":x.Proof.Empty==false?"fontes divergem, pool tem saldo na BNB Chain":"sem confirmacao ("+x.Proof.Issue+")";}
  string SuspectText(){return emptyPools.Count==0?"":" | LIQUIDEZ SUSPEITA: "+string.Join(", ",emptyPools.Values.Take(5).Select(x=>x.Last.Symbol+" "+PoolState(x)));}
  Token BasePositionQuote(Position p){
   Token current;tokens.TryGetValue(p.Address,out current);
   if(string.IsNullOrEmpty(p.EntryPair))return current; // Legacy positions retain prior behavior; no invented provenance.
   Token exact;trackedQuotes.TryGetValue(ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex),out exact);
   if(ObservationResearch.SamePair(p.EntryPair,p.EntryDex,current)&&ObservationResearch.MarketQuote(current)&&(exact==null||current.Seen>=exact.Seen))return current;
   if(exact==null||!Fresh(exact))return null;
   var t=exact.Copy();if(current!=null){t.Honey=current.Honey;t.CannotSell=current.CannotSell;t.Mint=current.Mint;t.Blacklist=current.Blacklist;t.SellTax=current.SellTax;t.BuyTax=current.BuyTax;t.SecuritySeen=current.SecuritySeen;t.CopyAlternative(current);}return t;
  }
  bool ProfileActive(string name){return autoPaper.Checked&&!storageFault&&!closing&&ActiveBookNames().Contains(name);}
  async Task Monitor(){
   var qs=queues.ToArray();var ws=watches.ToArray();
   var ids=books.Values.SelectMany(b=>b.Positions).Select(p=>p.Address).Concat(qs.Select(x=>x.Value.Address)).Concat(ws.Select(x=>x.Value.Address)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   if(ids.Length==0){if(monitorState!=null)monitorState.Text="Monitor 5s: aguardando candidatos / posicoes";return;}monitoring=true;UpdateLiveUi();
   try{var batch=await Task.Run(()=>PublicApi.FetchQuoteBatch(ids));if(closing)return;var answered=batch.Rows.Concat(batch.Empty).ToArray();TrackQuotes(answered,"Monitor");MissedPools(answered);
    var exact=batch.Rows.Where(ObservationResearch.MarketQuote).GroupBy(ObservationResearch.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.OrderByDescending(t=>t.Seen).First(),StringComparer.OrdinalIgnoreCase);
    foreach(var t in exact.Values){Token current;if(tokens.TryGetValue(t.Address,out current)&&ObservationResearch.SamePair(current.Pair,current.Dex,t))Merge(t);}
    lastMonitor=DateTime.UtcNow;monitorFailures=batch.Failed.Count>0?monitorFailures+1:0;Guard("Captura do replay",()=>CaptureTick(ids));
    if(exitSwitch.Checked&&!storageFault){
     var refreshed=new HashSet<string>(batch.Rows.Select(t=>t.Address),StringComparer.OrdinalIgnoreCase);
     foreach(var n in books.Keys.ToArray())Guard("Saidas de "+n,()=>InBook(n,()=>{ManageExits(refreshed);RecordEquity();}));
     foreach(var item in qs)if(ProfileActive(item.Key))Guard("Fila de "+item.Key,()=>InBook(item.Key,()=>{if(!object.ReferenceEquals(pending,item.Value))return;ProcessPending(item.Key,exact);SaveBook();}));
     foreach(var item in ws)if(ProfileActive(item.Key))Guard("Observacao de "+item.Key,()=>InBook(item.Key,()=>{PendingPaper w;if(!watches.TryGetValue(item.Key,out w)||!object.ReferenceEquals(w,item.Value))return;ProcessWatch(item.Key,w,exact);SaveBook();}));
     if(qs.Length+ws.Length>0){RenderDecisionGroups();ApplyOpportunitySort(null,null);RenderFunnel();}
    }
    monitorState.Text="Monitor 5s | observando "+watches.Count+" | fila "+queues.Count+" | CAs "+batch.Rows.Select(x=>x.Address).Distinct().Count()+"/"+ids.Length+" | "+DateTime.Now.ToString("HH:mm:ss")+(batch.Failed.Count>0?" | falhas "+batch.Failed.Count:"")+Unpriced()+SuspectText();RenderBook();
   }catch(Exception e){monitorFailures++;if(monitorState!=null)monitorState.Text="Monitor: falha "+monitorFailures+" | nao inventa precos";Log("Monitor: "+e.Message);}finally{monitoring=false;UpdateLiveUi();}
  }
  string Unpriced(){var names=books.Values.SelectMany(b=>b.Positions).Where(p=>!MarkValue(p).HasValue).Select(p=>p.Symbol).Distinct().Take(5).ToArray();return names.Length==0?"":" | SEM PRECO OU IMPOSTO: "+string.Join(", ",names);}
  Token FreshExact(PendingPaper w,Dictionary<string,Token> exact){Token q,current;if(!exact.TryGetValue(ObservationResearch.Key(w.Address,w.Pair,w.Dex),out q)||!tokens.TryGetValue(w.Address,out current)||!ObservationResearch.SamePair(w.Pair,w.Dex,current)||q.Seen!=current.Seen||!string.Equals(w.Source,q.Source,StringComparison.Ordinal))return null;return current;}
  void ProcessWatch(string name,PendingPaper w,Dictionary<string,Token> exact){
   var t=FreshExact(w,exact);var now=DateTime.UtcNow;string state=WatchRules.Check(w,t,now);string failure=w.Config!=ReplayKey()?"Configuracao alterada":state=="Observacao expirada"?state:null;
   if(failure==null&&state=="Confirmada"){failure=Reject(t);if(failure==null&&w.EntryProfile!=EntryProfile(t))failure="Perfil mudou durante observacao";if(failure==null&&Strategy(t)!=w.Strategy)failure="Setup mudou durante observacao";}
   if(failure!=null){watches.Remove(name);RecordOrder(w,"Observacao cancelada: "+failure,"Observacao cancelada",t);if(t!=null)DecisionRow(t,failure);return;}
   if(state!="Confirmada"||pending!=null)return;
   watches.Remove(name);pending=MakePending(t,w.Strategy);pending.ParentId=w.Id;RecordOrder(pending,"Ordem virtual em fila independente","Ordem em fila");DecisionRow(t,"Ordem virtual em fila independente");
  }
  void ProcessPending(string name,Dictionary<string,Token> exact){
   var w=pending;var now=DateTime.UtcNow;var t=FreshExact(w,exact);
   string failure=w.Config!=ReplayKey()?"Configuracao alterada":now-w.Time>TimeSpan.FromSeconds(45)?"Expirou: latencia 45s":null;
   if(failure==null&&(t==null||t.Seen<=w.Time||now-t.Seen>TimeSpan.FromSeconds(20)))return;
   if(failure==null){string why=Reject(t);failure=PaperMath.FillFailure(w.Time,now,t.Seen,w.Price,t.Price,(double)slip.Value,why==null&&Strategy(t)==w.Strategy,book.Positions.Any(p=>p.Address==w.Address));if(why!=null)failure=(failure??"Setup invalidado")+" | "+why;else if(w.EntryProfile!=EntryProfile(t))failure="Perfil mudou durante fila";}
   pending=null;
   if(failure==null&&BuyCore(t,(double)amount.Value,"Auto paper V7.3 | "+name+" | perfil "+w.EntryProfile+" | "+w.Strategy+" | confirmacao e fill independente; LP aproximado",Cohort(t),w.Strategy)){RecordOrder(w,"COMPRA VIRTUAL","Executada",t);DecisionRow(t,"COMPRA VIRTUAL");}
   else{failure=failure??"Simulacao rejeitada";RecordOrder(w,failure,"Ordem perdida",t);if(t!=null)DecisionRow(t,failure);}
  }
  void PruneAttempts(Dictionary<string,DateTime> attempts,DateTime now){foreach(var key in attempts.Where(x=>now-x.Value>TimeSpan.FromMinutes(30)).Select(x=>x.Key).ToArray())attempts.Remove(key);}
  static bool CanAttempt(Dictionary<string,DateTime> attempts,string ca,DateTime now,int seconds){DateTime last;return !attempts.TryGetValue(ca,out last)||now-last>=TimeSpan.FromSeconds(seconds);}
  Token CurrentExact(Token snapshot){Token t;return tokens.TryGetValue(snapshot.Address,out t)&&ObservationResearch.SamePair(snapshot.Pair,snapshot.Dex,t)?t:null;}
  void ApplyResearch(Token research){
   var t=CurrentExact(research);if(t==null)return;
   if(research.ChartSeen>=t.ChartSeen){t.Bars=research.Bars;t.ChartSeen=research.ChartSeen;t.ChartPair=research.ChartPair;t.ChartEvidence=research.ChartEvidence;t.Structure=research.Structure;t.FibRetracement=research.FibRetracement;t.VolumeRatio=research.VolumeRatio;t.Uniformity=research.Uniformity;t.Support=research.Support;t.Resistance=research.Resistance;t.CandleCount=research.CandleCount;}
   if(research.MigrationSeen>=t.MigrationSeen){t.MigrationSeen=research.MigrationSeen;t.MigrationEvidence=research.MigrationEvidence;t.Migrated=research.Migrated;}
   if(research.ChainSeen>=t.ChainSeen&&MultiEvidence.AddressEquals(research.Creator,t.Creator)){t.Links=research.Links;t.LinksAt=research.LinksAt;t.ChainSeen=research.ChainSeen;t.ChainEvidence=research.ChainEvidence;t.RecentRecipients=research.RecentRecipients;t.PeakBlockRecipients=research.PeakBlockRecipients;t.CreatorRecipients=research.CreatorRecipients;t.MultiRecipientTx=research.MultiRecipientTx;t.TransferEvents=research.TransferEvents;t.PeakBlockShare=research.PeakBlockShare;t.RepeatedRecipientShare=research.RepeatedRecipientShare;t.CreatorOverlap=research.CreatorOverlap;}
   DiagnosticsLog.Audit(t,"Pesquisa paralela");Log("Pesquisa "+t.Symbol+" | grafico "+(t.ChartEvidence??"ND")+" | cadeia "+(t.ChainEvidence??"ND"));
  }
  static string EvidenceKey(Token t){return ObservationResearch.Key(t);}
  bool HolderCandidateReady(Token t){return t.RecentSecurity&&PaperProfile.Missing(t).Length==0&&t.EffectiveBuyTax>=0&&t.EffectiveBuyTax<=5&&t.EffectiveSellTax>=0&&t.EffectiveSellTax<=5&&t.Dev>=0&&t.Dev<=(double)agentDev.Value&&PublicApi.IsAddress(t.Creator);}
  async Task AuditCandidates(){
   var now=DateTime.UtcNow;PruneAttempts(auditAttempts,now);PruneAttempts(deepAttempts,now);PruneAttempts(alternativeAttempts,now);PruneAttempts(holderAttempts,now);PruneAttempts(permissionAttempts,now);PruneAttempts(quoteAttempts,now);
   var candidates=tokens.Values.Where(t=>Fresh(t)&&(Held(t.Address)||queues.Values.Any(q=>q.Address==t.Address)||watches.Values.Any(q=>q.Address==t.Address)||AnyProfileMarket(t))).ToArray();
   lastAuditEligible=candidates.Length;lastAuditOk=lastAuditFailures=lastDeepCount=lastAltCount=lastAltOk=0;
   var permit=candidates.Where(t=>PoolIdentity.Executable(t)&&t.RecentSecurity&&NeedsRpc(t)&&(SecurityGate(t)==null||PaperProfile.Missing(t).Length>0)&&CanAttempt(permissionAttempts,t.Address,now,SecurityGate(t)==null?30:180))
    .OrderByDescending(t=>queues.Values.Any(q=>q.Address==t.Address)||watches.Values.Any(q=>q.Address==t.Address)).ThenByDescending(t=>SecurityGate(t)==null).ThenByDescending(t=>ChartGate(t)==null&&BscGate(t)==null).ThenBy(t=>permissionAttempts.ContainsKey(t.Address)?permissionAttempts[t.Address]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(3).Select(t=>t.Copy()).ToArray();
   foreach(var t in permit)permissionAttempts[t.Address]=now;
   var permissionTask=Task.WhenAll(permit.Select(t=>Task.Run(()=>PublicApi.AuditPermissions(t))));
   var security=candidates.Where(t=>!t.RecentSecurity&&CanAttempt(auditAttempts,t.Address,now,120))
    .OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>queues.Values.Any(q=>q.Address==t.Address)||watches.Values.Any(q=>q.Address==t.Address)).ThenByDescending(t=>t.FreshChart&&t.RecentChain).ThenBy(t=>auditAttempts.ContainsKey(t.Address)?auditAttempts[t.Address]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(6).Select(t=>t.Copy()).ToArray();
   SetScanPhase("GoPlus: "+security.Length+" contratos");
   for(int at=0;at<security.Length;at+=3){
    var jobs=security.Skip(at).Take(3).ToArray();foreach(var t in jobs)auditAttempts[t.Address]=DateTime.UtcNow;
    var result=await Task.WhenAll(jobs.Select(t=>Task.Run(()=>PublicApi.AuditSecurity(t))));if(closing)return;
    foreach(var t in result){ApplyAudit(t);if(t.RecentSecurity)lastAuditOk++;else{lastAuditFailures++;Log("GoPlus falhou "+t.Symbol+": "+(t.SecurityIssue??"ND"));}}
   }
   now=DateTime.UtcNow;
   var shortlist=tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&PoolIdentity.Executable(t)).ToArray();
   var deep=shortlist.Where(t=>(SecurityGate(t)==null||HolderCandidateReady(t))&&(!t.RecentChain||!t.CreatorRecipients.HasValue||!t.FreshChart||t.CandleCount<12||!t.FreshMigration)&&CanAttempt(deepAttempts,EvidenceKey(t),now,SecurityGate(t)==null?35:100))
    .OrderByDescending(t=>SecurityGate(t)==null).ThenByDescending(t=>watches.Values.Any(q=>q.Address==t.Address)).ThenBy(t=>deepAttempts.ContainsKey(EvidenceKey(t))?deepAttempts[EvidenceKey(t)]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(2).Select(t=>t.Copy()).ToArray();
   foreach(var t in deep)deepAttempts[EvidenceKey(t)]=now;lastDeepCount=deep.Length;
   var deepTask=Task.WhenAll(deep.Select(t=>{bool priority=SecurityGate(t)==null;return Task.Run(()=>PublicApi.AuditDeep(t,priority));}));
   var alt=tokens.Values.Where(t=>Fresh(t)&&PoolIdentity.Executable(t)&&(Held(t.Address)||AnyProfileMarket(t))&&PublicApi.HoneyReady(false)&&t.NeedsAlternative&&CanAttempt(alternativeAttempts,t.Address,now,120)).OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>t.Opportunity).Take(3).Select(t=>t.Copy()).ToArray();
   lastAltCount=alt.Length;if(alt.Length>0){foreach(var t in alt)alternativeAttempts[t.Address]=DateTime.UtcNow;var alternatives=await Task.WhenAll(alt.Select(t=>Task.Run(()=>PublicApi.AuditAlternative(t))));if(closing)return;foreach(var t in alternatives){ApplyAudit(t);if(t.RecentAlt)lastAltOk++;}}
   now=DateTime.UtcNow;
   var holderJobs=tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&PublicApi.HoneyReady(true)&&HolderCandidateReady(t)&&(!t.EffectiveTop.HasValue||t.HolderVerified==null||!t.HolderVerified.Fresh(t))&&CanAttempt(holderAttempts,EvidenceKey(t),now,150)).OrderByDescending(t=>t.FreshChart&&t.RecentChain&&ChartGate(t)==null&&BscGate(t)==null).ThenByDescending(t=>!t.EffectiveTop.HasValue).ThenBy(t=>holderAttempts.ContainsKey(EvidenceKey(t))?holderAttempts[EvidenceKey(t)]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(1).Select(t=>t.Copy()).ToArray();
   if(holderJobs.Length>0){SetScanPhase("Holders: cruzando amostra e saldos RPC");foreach(var t in holderJobs)holderAttempts[EvidenceKey(t)]=DateTime.UtcNow;var hr=await Task.WhenAll(holderJobs.Select(t=>Task.Run(()=>PublicApi.VerifyHolders(t))));if(closing)return;foreach(var t in hr){var current=CurrentExact(t);if(current!=null&&MultiEvidence.AddressEquals(current.Creator,t.Creator)){current.CopyHolderAlt(t);DiagnosticsLog.Audit(current,"Holders RPC");Log("Holders "+t.Symbol+": "+t.HolderAltIssue);}}}
   var details=await deepTask;if(closing)return;foreach(var t in details)ApplyResearch(t);
   var permissions=await permissionTask;if(closing)return;foreach(var t in permissions){Token current;if(tokens.TryGetValue(t.Address,out current)){current.Permission=PermissionProof.Newest(current.Permission,t.Permission);Log("Permissoes RPC "+t.Symbol+": "+t.Permission.Issue);}}
   // Independent exact-pool check is required on an actual auto-paper entry; candidates may be researched while pending.
   now=DateTime.UtcNow;var quoteJob=tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&SecurityGate(t)==null&&ChartGate(t)==null&&BscGate(t)==null&&SetupGate(t)==null&&MultiEvidence.QuoteGate(t)!=null&&CanAttempt(quoteAttempts,EvidenceKey(t),now,60)).OrderByDescending(t=>ChartGate(t)==null&&BscGate(t)==null).ThenBy(t=>quoteAttempts.ContainsKey(EvidenceKey(t))?quoteAttempts[EvidenceKey(t)]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(1).Select(t=>t.Copy()).FirstOrDefault();
   if(quoteJob!=null){quoteAttempts[EvidenceKey(quoteJob)]=DateTime.UtcNow;SetScanPhase("Confirmando cotacao em fonte independente");var secondary=await Task.Run(()=>PublicApi.GeckoQuote(quoteJob));if(closing)return;var current=CurrentExact(quoteJob);var state=WatchRules.Cross(quoteJob,secondary);
    var proof=new PriceProof{Address=quoteJob.Address,Pair=quoteJob.Pair,Dex=quoteJob.Dex,State=state.StartsWith("ND:")?"ND":state,Seen=secondary.Seen,PrimarySeen=quoteJob.Seen,Primary=quoteJob.Price,Secondary=secondary.Price,PrimaryLiq=quoteJob.Liquidity,SecondaryLiq=secondary.Liquidity};if(current!=null)current.ConfirmedPrice=proof;
    DiagnosticsLog.Write("entry_quote_check","ca,par,dex,preco_primario,utc_primario,preco_secundario,utc_secundario,liq_primaria,liq_secundaria,resultado",quoteJob.Address,quoteJob.Pair,quoteJob.Dex,quoteJob.Price,quoteJob.Seen,secondary.Price,secondary.Seen,quoteJob.Liquidity,secondary.Liquidity,state);
   }
   var refresh=tokens.Values.Where(t=>(Held(t.Address)||queues.Values.Any(q=>q.Address==t.Address)||t.RecentSecurity&&SecurityGate(t)==null)&&DateTime.UtcNow-t.Seen>TimeSpan.FromSeconds(25)).OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>t.Opportunity).Take(15).ToArray();
   if(refresh.Length>0){SetScanPhase("Revalidando cotacoes apos auditorias");var batch=await Task.Run(()=>PublicApi.FetchQuoteBatch(refresh.Select(t=>t.Address)));if(closing)return;TrackQuotes(batch.Rows,"Revalidacao pos auditoria");
    foreach(var old in refresh){var exact=batch.Rows.Where(t=>string.Equals(t.Address,old.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(old.Pair,old.Dex,t)).OrderByDescending(t=>t.Seen).FirstOrDefault();if(exact!=null)Merge(exact);}
   }
  }
  string FollowIssue(QuoteBatch batch,Observation o){
   if(batch==null||!batch.Requested.Contains(o.Address))return null;
   if(batch.Failed.Contains(o.Address))return "falha API DEX Screener";
   return "par original ausente, sem liquidez ou cotacao fora da janela";
  }
  async Task FollowObservations(){
   if(storageFault||closing||following)return;following=true;UpdateLiveUi();try{var now=DateTime.UtcNow;PruneAttempts(followAttempts,now);
   var pendingRows=books.Values.SelectMany(b=>b.Observations).Where(o=>ObservationResearch.Due(o,30,now)||ObservationResearch.Due(o,120,now)).ToArray();
   // One CA per request queue, shared by all four books. Earliest deadline first; rotate failed/missing quotes.
   var ids=pendingRows.GroupBy(o=>o.Address,StringComparer.OrdinalIgnoreCase).Where(g=>CanAttempt(followAttempts,g.Key,now,20)).OrderBy(g=>followAttempts.ContainsKey(g.Key)?followAttempts[g.Key]:DateTime.MinValue).ThenBy(g=>g.Min(o=>ObservationResearch.Deadline(o,now))).ThenByDescending(g=>g.Max(o=>o.Opportunity)).Take(90).Select(g=>g.Key).ToArray();
   foreach(var ca in ids)followAttempts[ca]=now;
   if(ids.Length>0)followState="Acompanhando "+ids.Length+" CAs";
   var studyIds=ShadowIds(now);var allIds=ids.Concat(studyIds).Concat(studies.Where(x=>!x.Done&&now>=x.Time.AddMinutes(30)&&now<=x.Time.AddMinutes(32)).Select(x=>x.CA).Distinct().Take(60)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   var batch=allIds.Length==0?new QuoteBatch():await Task.Run(()=>PublicApi.FetchQuoteBatch(allIds));if(closing)return;
   foreach(var t in batch.Rows)DiagnosticsLog.Quote(t,"Acompanhamento / shadow");
   var exact=batch.Rows.Where(ObservationResearch.MarketQuote).GroupBy(ObservationResearch.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.OrderByDescending(t=>t.Seen).First(),StringComparer.OrdinalIgnoreCase);
   // When the token endpoint no longer includes the original pair, ask for that pair only. Never replace the pair.
   var missing=shadows.Where(a=>batch.Requested.Contains(a.Address)&&!exact.ContainsKey(ObservationResearch.Key(a.Address,a.Pair,a.Dex))&&now>=a.RetryAt&&PublicApi.IsAddress(a.Pair)).GroupBy(a=>ObservationResearch.Key(a.Address,a.Pair,a.Dex)).Select(g=>g.First()).OrderBy(a=>a.LastDirect).ThenBy(a=>a.LastQuote).Take(2).ToArray();
   if(missing.Length>0){foreach(var x in missing)x.LastDirect=DateTime.UtcNow;var recover=await Task.WhenAll(missing.Select(a=>Task.Run(()=>PublicApi.ExactPool(a.Address,a.Pair,a.Dex))));if(closing)return;
    for(int i=0;i<missing.Length;i++){var a=missing[i];var t=recover[i];DiagnosticsLog.Write("shadow_pair_recovery","id,perfil,ca,par,resultado",a.Id,a.Profile,a.Address,a.Pair,t==null?"ND":"Par exato confirmado");if(t!=null){exact[ObservationResearch.Key(t)]=t;DiagnosticsLog.Quote(t,"Shadow / fallback par exato");}}
   }
   AdvanceShadows(exact,batch.Requested,DateTime.UtcNow);FinishStudies(exact);
   int completed=0;now=DateTime.UtcNow;foreach(var b in books.Values)foreach(var o in b.Observations){
    Token t=null;exact.TryGetValue(ObservationResearch.Key(o.Address,o.Pair,o.Dex),out t);
    bool before30=o.Return30.HasValue,before120=o.Return120.HasValue;
    string issue=FollowIssue(batch,o);
    ObservationResearch.Attempt(o,30,now,t,issue);ObservationResearch.Attempt(o,120,now,t,issue);
    if(!before30&&o.Return30.HasValue)completed++;if(!before120&&o.Return120.HasValue)completed++;
   }
   if(now-lastCross>TimeSpan.FromSeconds(60)){
    var rows=books.Values.SelectMany(b=>b.Observations).Where(o=>o.Engine==ObservationResearch.CurrentEngine).ToArray();
    var cross=exact.Values.FirstOrDefault(t=>t.Liquidity>=1&&now-t.Seen<TimeSpan.FromSeconds(30)&&rows.Any(o=>ObservationResearch.Key(o.Address,o.Pair,o.Dex)==ObservationResearch.Key(t)&&((o.Evaluated30==t.Seen&&(o.State30??"").StartsWith("Movimento extremo")&&o.Cross30==null)||(o.Evaluated120==t.Seen&&(o.State120??"").StartsWith("Movimento extremo")&&o.Cross120==null))));
    if(cross!=null){lastCross=now;var secondary=await Task.Run(()=>PublicApi.GeckoQuote(cross,false));if(closing)return;string result=WatchRules.Cross(cross,secondary);DiagnosticsLog.Write("quote_cross","ca,par,dex,preco_primario,utc_primario,preco_secundario,utc_secundario,liquidez_secundaria,resultado,liquidez_primaria",cross.Address,cross.Pair,cross.Dex,cross.Price,cross.Seen,secondary.Price,secondary.Seen,secondary.Liquidity,result.StartsWith("ND:")?"ND":result,cross.Liquidity);
     foreach(var o in rows.Where(o=>ObservationResearch.Key(o.Address,o.Pair,o.Dex)==ObservationResearch.Key(cross))){if(o.Evaluated30==cross.Seen&&(o.State30??"").StartsWith("Movimento extremo")){o.Cross30=result;o.CrossPrice30=secondary.Price;o.CrossSeen30=secondary.Seen;}if(o.Evaluated120==cross.Seen&&(o.State120??"").StartsWith("Movimento extremo")){o.Cross120=result;o.CrossPrice120=secondary.Price;o.CrossSeen120=secondary.Seen;}}
     Log("Extremo "+cross.Symbol+": "+result+" (nao altera retorno bruto)");
    }
   }
   lastFollowCount=completed;lastFollowFailures=batch.Failed.Count;
   followState="Retornos: +"+completed+" | "+ids.Length+" CAs | falha API "+lastFollowFailures;
   if(batch.Errors.Count>0)Log("Acompanhamento DEX: "+string.Join(" | ",batch.Errors.Distinct()));
   if(completed>0||ids.Length>0)SaveAll();UpdateAuditTelemetry();if(tabs!=null&&tabs.SelectedTab!=null&&tabs.SelectedTab.Text=="LABORATORIO")RenderResearch();
   }catch(Exception e){lastFollowFailures++;followState="Acompanhamento: falha";Log("Acompanhamento: "+e.Message);}finally{following=false;UpdateLiveUi();}
  }
  void UpdateAuditTelemetry(){if(auditState!=null)auditState.Text="GoPlus "+lastAuditOk+" OK / "+lastAuditFailures+" falhas | "+lastAuditEligible+" elegiveis | Alt "+lastAltOk+"/"+lastAltCount+" | BSC "+lastDeepCount+" | "+followState+" | "+PublicApi.GeckoState();}

  async Task Scan(){if(busy||closing)return;busy=true;scanRunning=true;cycleStarted=DateTime.UtcNow;SetScanPhase("Buscando tokens e cotações");status.Text="Consultando DEX Screener…";try{
   CaptureConfiguration();
   var tracked=books.Values.SelectMany(b=>b.Positions).Select(p=>p.Address).Concat(queues.Values.Select(q=>q.Address)).Concat(watches.Values.Select(q=>q.Address)).Concat(selected==null?new string[0]:new[]{selected.Address}).Concat(tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&HolderCandidateReady(t)).OrderByDescending(t=>SecurityGate(t)==null).ThenByDescending(t=>t.Opportunity).Take(8).Select(t=>t.Address)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   // Follow-up CAs are not injected into discovery slots.
   var rows=await Task.Run(()=>PublicApi.Scan(tracked));if(closing)return;TrackQuotes(rows,"Scanner");foreach(var t in rows)Merge(t);
   var keep=new HashSet<string>(rows.Select(x=>x.Address).Concat(tracked),StringComparer.OrdinalIgnoreCase);
   foreach(var key in tokens.Keys.ToArray()){if(!keep.Contains(key))tokens.Remove(key);else if(!rows.Any(x=>x.Address.Equals(key,StringComparison.OrdinalIgnoreCase))&&!Held(key))tokens[key].Seen=DateTime.MinValue;}
   status.Text="DEX Screener • "+rows.Count+" tokens • "+DateTime.Now.ToString("HH:mm:ss")+" • PAPER ONLY";RenderGrid();
   // The independent follow timer handles outcomes; discovery and auditing are not blocked by that queue.
   if(autoPaper.Checked||researchOnly.Checked){
    status.Text="Pesquisa: auditorias e eventos BSC...";
    if(DateTime.UtcNow-newsAttempt>TimeSpan.FromMinutes(10)){newsAttempt=DateTime.UtcNow;try{newsHeadlines=await Task.Run(()=>PublicApi.News());if(closing)return;newsState="Cointelegraph RSS consultado "+DateTime.Now.ToString("HH:mm");}catch(Exception e){newsHeadlines.Clear();newsState="RSS indisponivel: "+e.Message;}}
    await AuditCandidates();if(closing)return;
   }
   RecordLifecycle(rows.Select(x=>{Token current;return tokens.TryGetValue(x.Address,out current)?current:x;}));UpdateAuditTelemetry();
   status.Text="DEX Screener • "+rows.Count+" tokens | "+rows.Count(PoolIdentity.Executable)+" pools com liq. | "+rows.Count(t=>PoolIdentity.Kind(t)=="Curva Four.meme")+" curvas • "+DateTime.Now.ToString("HH:mm:ss")+" • PAPER ONLY";
   SetScanPhase(autoPaper.Checked?"Avaliando entradas e saídas virtuais":"Atualizando ranking e observações");RenderGrid();Guard("Captura do replay",CaptureFrame);RunPaper();StudyTick();RenderBook();
   if(rows.Count>0){lastSuccessfulCycle=DateTime.UtcNow;completedCycles++;scanFailed=false;scanIssue="";}else{scanFailed=true;scanIssue="nenhuma cotacao retornada";}
   }catch(Exception e){scanFailed=true;scanIssue="consulte Logs e fontes";status.Text="Consulta falhou • cotacoes anteriores podem estar desatualizadas";Log(e.Message);}finally{busy=false;scanRunning=false;HealthHeartbeat(scanFailed?"Ciclo falhou":"Ciclo finalizado");UpdateLiveUi();}}
  async Task Lookup(string input){if(busy)return;busy=true;try{var t=await Task.Run(()=>PublicApi.Lookup(input));Merge(t);selected=t;if(poolFilter!=null)poolFilter.SelectedIndex=1;search.Text="";RenderGrid();ShowDetail();tabs.SelectedIndex=1;Log("Endereco BNB resolvido: "+t.Address);}catch(Exception e){Log(e.Message);MessageBox.Show(e.Message,"Consulta");}finally{busy=false;}}
  async Task Audit(){if(selected==null||busy)return;busy=true;var address=selected.Address;try{var clone=selected.Copy();clone.ChainSeen=clone.MigrationSeen=clone.ChartSeen=DateTime.MinValue;var t=await Task.Run(()=>PublicApi.AuditAll(clone));ApplyAudit(t);if(selected!=null&&selected.Address==address)selected=t;Log(t.RecentSecurity?"GoPlus respondeu: "+address:"GoPlus indisponivel: "+address+" | "+(t.SecurityIssue??"ND"));RenderGrid();ShowDetail();}catch(Exception e){Log("GoPlus: "+e.Message);MessageBox.Show(e.Message,"Analise");}finally{busy=false;}}
  async Task ReadBrave(){if(reading)return;reading=true;Log("Leitura experimental iniciada; apenas enderecos visiveis.");try{var job=Task.Run(()=>BraveReader.Read());var complete=await Task.WhenAny(job,Task.Delay(15000));if(complete!=job){Log("UI Automation demorou. Leitura continua em segundo plano; use CA manual.");return;}var arr=await job;axiomCandidates.Items.Clear();foreach(var a in arr)axiomCandidates.Items.Add(a);Log("Axiom: "+arr.Count+" candidatos (CA ou par; valide na consulta).");if(arr.Count==0)MessageBox.Show("Nenhum endereco completo exposto na arvore acessivel. Copie o CA no Pulse e cole no Radar.","Leitura Axiom");}catch(Exception e){Log(e.Message);MessageBox.Show(e.Message,"Leitura Axiom");}finally{reading=false;}}
  static string Number(double? v){return v.HasValue?v.Value.ToString("F0"):"ND";}
  string NewsMatches(Token t){
   var words=new[]{t.Symbol,t.Name}.Where(x=>!string.IsNullOrWhiteSpace(x)&&x.Length>=4&&x.Length<=60).Distinct().ToArray();
   var matches=newsHeadlines.Where(h=>words.Any(w=>Regex.IsMatch(h,@"(?<![\p{L}\p{N}])"+Regex.Escape(w)+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase))).Take(3).ToArray();
   return matches.Length==0?"nenhuma nos titulos consultados":string.Join(" | ",matches);
  }
  void UpdateNarratives(){
   foreach(var t in tokens.Values)t.NarrativeScore=null;
   var groups=tokens.Values.Where(t=>Fresh(t)&&t.ManualSource==null&&!string.IsNullOrWhiteSpace(t.Narrative)&&t.Narrative!="Nao classificado"&&t.Volume.HasValue).GroupBy(t=>t.Narrative).ToArray();
   double total=groups.Sum(g=>g.Sum(t=>Math.Max(0,t.Volume.Value)));
   if(total<=0)return;
   foreach(var g in groups){double groupVol=g.Sum(t=>Math.Max(0,t.Volume.Value));foreach(var t in g){
    double share=groupVol/total,activity=Math.Min(1,Math.Max(0,t.Volume.Value)/10000);
    double growth=t.VolumeGrowth.HasValue?Math.Min(1,Math.Max(0,t.VolumeGrowth.Value)/100):0;
    t.NarrativeScore=Math.Round(40*Math.Min(1,share/.5)+35*activity+15*growth+10*Math.Min(1,g.Count()/5.0));
   }}
  }
  string ReplayKey(){return "V7.3|profiles-v2|"+string.Join(",",StrategyNames.Select(k=>DurationFor(k).ToString(CultureInfo.InvariantCulture)))+"|"+limits.Key()+"|"+string.Join("|",new[]{amount.Value,fee.Value,gas.Value,slip.Value,autoScore.Value,autoTP.Value,autoSL.Value,autoMax.Value,agentLiq.Value,agentVol.Value,agentTop.Value,agentDev.Value,exposure.Value,ddLimit.Value,dailyLoss.Value,lossStreak.Value,trailGap.Value,dynamicExit.Checked?1m:0m}.Select(v=>v.ToString(CultureInfo.InvariantCulture)));}
  string StrategyKey(){return ReplayKey()+"|perfil="+(overrideMode??(portfolioView==null?"ND":Convert.ToString(portfolioView.SelectedItem)));}
  string Cohort(Token t){if(!t.Risk.HasValue||!Fresh(t)||agentLiq==null)return null;return StrategyKey()+"|S"+Strategy(t)+"|O"+((int)t.Opportunity/20)+"|R"+((int)t.Risk.Value/20);}
  public static CalibrationStats Stats(Book b,string key){var trades=string.IsNullOrEmpty(key)?new Trade[0]:b.History.Where(x=>x.CalibrationKey==key&&x.OutcomeWin.HasValue).ToArray();return new CalibrationStats{N=trades.Length,Wins=trades.Count(x=>x.OutcomeWin==true)};}
  static string Confidence(Token t,CalibrationStats c){return !t.Risk.HasValue?"ND":c.Display;}
  void RenderGrid(){if(grid==null||search==null||sort==null||minL==null)return;UpdateNarratives();string id=selected==null?"":selected.Address;grid.Rows.Clear();var q=tokens.Values.Where(t=>(t.Symbol+" "+t.Name+" "+t.Address).IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0&&(minL.Value==0||(t.Liquidity??0)>=(double)minL.Value));if(poolFilter!=null&&poolFilter.SelectedIndex!=1)q=q.Where(t=>poolFilter.SelectedIndex==0?PoolIdentity.Executable(t):PoolIdentity.Kind(t)==Convert.ToString(poolFilter.SelectedItem));if(migrationFilter!=null&&migrationFilter.SelectedIndex!=0)q=q.Where(t=>migrationFilter.SelectedIndex==1?t.FreshMigration&&t.Migrated==true:migrationFilter.SelectedIndex==2?t.FreshMigration&&t.Migrated==false:!t.FreshMigration||!t.Migrated.HasValue);switch(sort.SelectedIndex){case 1:q=q.OrderByDescending(t=>t.Liquidity);break;case 2:q=q.OrderByDescending(t=>t.Volume);break;case 3:q=q.OrderByDescending(t=>t.MC);break;case 4:q=q.OrderBy(t=>t.Age??double.MaxValue);break;default:q=q.OrderByDescending(t=>t.Opportunity);break;}int pick=-1;foreach(var t in q){int i=grid.Rows.Add(t.Symbol+"  "+t.Name,USD(t.MC),USD(t.Liquidity),USD(t.Volume),P(t.Change),P(t.Bundle)+(t.Bundle.HasValue?" M":(t.RecentChain&&t.TransferEvents.HasValue?" | "+Number(t.PeakBlockShare)+"% destinos/bloco":"")),P(t.Insider)+(t.Insider.HasValue?" M":(t.RecentChain&&t.CreatorOverlap.HasValue?" | "+Number(t.CreatorOverlap)+"% intersecao":"")),t.Opportunity.ToString("F0"),Number(t.Risk),Number(t.NarrativeScore),t.DataCoverage+"%");grid.Rows[i].Tag=t;if(t.Blocked||!Fresh(t))grid.Rows[i].DefaultCellStyle.ForeColor=Color.Salmon;if(t.Address==id)pick=i;}if(grid.Rows.Count>0){grid.ClearSelection();grid.Rows[pick>=0?pick:0].Selected=true;selected=grid.Rows[pick>=0?pick:0].Tag as Token;}else selected=null;ShowDetail();UpdateMetrics();if(narratives!=null)narratives.Text="NARRATIVAS • HEURISTICA LOCAL\n\n"+string.Join("\n",tokens.Values.Where(t=>Fresh(t)).GroupBy(t=>t.Narrative??"Nao classificado").OrderByDescending(g=>g.Sum(t=>t.Volume??0)).Select(g=>g.Key+"   |   "+g.Count()+" tokens   |   volume 5m observado "+USD(g.Sum(t=>t.Volume??0))+" | indice medio "+Number(g.Where(t=>t.NarrativeScore.HasValue).Select(t=>t.NarrativeScore).DefaultIfEmpty(null).Average())+" | alta 5m "+g.Count(t=>t.Change>0)+"/"+g.Count(t=>t.Change.HasValue)+" | lider: "+g.OrderByDescending(t=>t.Volume??0).First().Symbol))+"\n\nNao representa viralidade; dados ausentes podem reduzir o volume. Sem integracao X/IA.\n\nNOTICIAS PUBLICAS (contexto, nao comprovacao de narrativa)\n"+newsState+"\n"+string.Join("\n",newsHeadlines.Select(h=>"["+PublicApi.Classify(h)+"] "+h));}
  void ShowDetail(){if(detail==null||selected==null)return;var t=selected;detail.Text=string.Format("TOKEN   {0}   {1}\nCA      {2}\nDEX     {3}\nFONTE   {4} • {5:HH:mm:ss} UTC\n\nOPORTUNIDADE {6:F0}/100 • dados {7}% • heuristico\nMC      {8}\nLIQ     {9}\nVOL 5m  {10}\nPRECO   {11}\n5m      {12}\nIDADE   {13} min\nBUYS / SELLS  {14} / {15}\n\nGO PLUS • consulta automatica ou manual, nao auditoria completa\nHoneypot {16}\nMint {17}\nBlacklist {18}\nBloqueio venda {19}\nHolder count {20}\nTop holders EOA (amostra) {21}\nDev {22}\nTaxa compra {23} / venda {24}\nLP bloqueada reportada {25}\n\nBundle {26} / Insiders {27} (percentuais manuais, nao confirmados)\nNarrativa: {28}\n\n{29}\n\nHOLDERS REPORTADOS\n{30}\n\nDados ausentes = —. Ausencia de alertas nao significa seguranca. Mapeamento completo de clusters indisponivel.",t.Symbol,t.Name,t.Address,t.Dex,t.Source,t.Seen,t.Opportunity,t.DataCoverage,USD(t.MC),USD(t.Liquidity),USD(t.Volume),Dec(t.Price),P(t.Change),Dec(t.Age),Dec(t.Buys),Dec(t.Sells),Flag(t.Honey),Flag(t.Mint),Flag(t.Blacklist),Flag(t.CannotSell),t.Holders.HasValue?t.Holders.Value.ToString():"—",P(t.Top),P(t.Dev),P(t.BuyTax),P(t.SellTax),P(t.LP),P(t.Bundle),P(t.Insider),t.Narrative,t.Blocked?"ALERTA CRITICO - compra simulada bloqueada":"Nenhum alerta critico confirmado (verifique cobertura).",string.Join("\n",t.HolderRows))+"\n\nQUALIDADE DA COTACAO\nPar: "+(t.Pair??"ND")+" | DEX: "+(t.Dex??"ND")+" | "+(PoolIdentity.Executable(t)&&ObservationResearch.MarketQuote(t)?"Identidade e preco/liquidez validos; hora de consulta, nao de negocio.":"Somente pesquisa ou dados insuficientes para simulacao.")+"\nGoPlus: "+(t.SecurityIssue??(t.RecentSecurity?"Resposta recente":"Sem resposta recente"))+"\n\nINVESTIGACAO BSC (INDICIOS)\n"+(t.ChainEvidence??"Nao consultado")+"\nGate BSC: "+(EvidenceResearch.ChainGate(t)??"Amostra passou filtros experimentais")+"\nCreator: "+(t.Creator??"desconhecido")+"\nVariacao do volume 5m entre consultas: "+P(t.VolumeGrowth)+"\nNarrativa: "+(t.NarrativeEvidence??"Somente nome/ticker")+"\nNoticias com nome/ticker (coincidencia): "+NewsMatches(t)+"\n\nFOUR.MEME / ANALISE GRAFICA\n"+(t.MigrationEvidence??"Migracao nao verificada")+"\n"+(t.ChartEvidence??"OHLCV nao consultado")+"\nEstrutura: "+(t.Structure??"ND")+" | Volume recente/anterior: "+Dec(t.VolumeRatio)+" | Fib retracao aproximada: "+P(t.FibRetracement)+"\nSuporte / resistencia USD: "+Dec(t.Support)+" / "+Dec(t.Resistance)+" | uniformidade (CV): "+Dec(t.Uniformity)+"\n\nINDICADORES V4\nRisco: "+Number(t.Risk)+"/100 (maior = pior; ND sem GoPlus recente)\nNarrativa: "+Number(t.NarrativeScore)+"/100 (atividade local, nao viralidade)\nConfianca historica: "+Confidence(t,Stats(book,Cohort(t)))+" | "+CalibrationDetail(t)+"\nSem garantia de lucro; bundles e insiders exatos nao implementados."+"\n\nHONEYPOT.IS (fonte alternativa)\n"+(t.AltSeen==DateTime.MinValue?"Nao consultado":t.AltSeen.ToString("HH:mm:ss")+" UTC | par "+t.AltPair+" | simulacao "+t.AltSimulation+" | honeypot "+Flag(t.AltHoney)+" | taxas "+P(t.AltBuyTax)+"/"+P(t.AltSellTax)+" | critico "+t.AltCritical)+"\n"+(t.AltIssue??"") +"\nPermissoes faltantes: "+string.Join(", ",PaperProfile.Missing(t))+"\nResultado alternativo nao confirma mint, blacklist ou cannot_sell_all.";if(bundle!=null){bundle.Text=t.Bundle.HasValue?t.Bundle.Value.ToString(CultureInfo.InvariantCulture):"";insider.Text=t.Insider.HasValue?t.Insider.Value.ToString(CultureInfo.InvariantCulture):"";manualNarrative.Text=t.ManualSource==null?"":t.Narrative;}ShowQuote();detail.AppendText("\n\nMOTOR MULTIFONTES V7.3\nTop EOA efetivo "+P(t.EffectiveTop)+" | fonte "+MultiEvidence.TopSource(t)+"\nHolders RPC: "+(t.HolderVerified==null?"ND":t.HolderVerified.State+" | "+t.HolderVerified.Issue+" | bloco "+t.HolderVerified.Block+" | contratos nao classificados "+P(t.HolderVerified.OtherContracts)+" | pool identificado "+P(t.HolderVerified.ExactPool))+"\nPermissoes RPC: "+(t.Permission==null?"ND":t.Permission.Issue+" | owner "+t.Permission.Owner+" | paused "+t.Permission.Paused+" | proxy indicio "+t.Permission.Proxy)+"\nCotacao dupla: "+(t.ConfirmedPrice==null?"ND":t.ConfirmedPrice.State+" | primario "+Dec(t.ConfirmedPrice.Primary)+" | secundario "+Dec(t.ConfirmedPrice.Secondary))+"\nNunca presume permissao segura pela ausencia de um seletor.");detail.AppendText("\n\nTIPO DE POOL: "+PoolIdentity.Kind(t)+"\nGoPlus campos: "+(t.SecurityFields??"ND")+"\nHolders alternativa: "+Number(t.HolderAltTop)+" | "+(t.HolderAltIssue??"ND")+" (diagnostico, sem liberar filtros).");}
  string CalibrationDetail(Token t){var c=Stats(book,Cohort(t));return c.N<20?"Amostra insuficiente: "+c.N+" fechamentos comparaveis; minimo 20.":"Acertos observados "+c.Wins+"/"+c.N+" ("+c.Rate.ToString("F1")+"%); limite inferior Wilson 95%: "+c.Lower.ToString("F1")+"%. Historico simulado, nao probabilidade futura.";}
  static string Flag(int? x){return x==1?"Sinalizado":x==0?"Nao sinalizado":"Nao verificado";}
  double? ParsePercent(string value){if(string.IsNullOrWhiteSpace(value))return null;double x;if(!double.TryParse(value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out x)||double.IsNaN(x)||x<0||x>100)throw new Exception("Percentual invalido (0 a 100).");return x;}
  void Manual(){if(selected==null)return;var b=ParsePercent(bundle.Text);var i=ParsePercent(insider.Text);selected.Bundle=b;selected.Insider=i;selected.ManualSource="Usuario (nao verificado)";if(manualNarrative.Text.Trim().Length>0)selected.Narrative=manualNarrative.Text.Trim();RenderGrid();Log("Metadados manuais registrados para "+selected.Symbol);}
  double NetBuy(Token t,double a){return PaperMath.Buy(a,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveBuyTax,t.Liquidity);}
  double NetSell(Position p,Token t,double fraction){return PaperMath.Sell(p.Qty*fraction*t.Price.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveSellTax,t.Liquidity,t.EffectiveHoney==1||t.CannotSell==1);}
  void ShowQuote(){if(selection==null||quote==null||amount==null)return;if(selected==null||!selected.Price.HasValue){selection.Text="Selecione token no Radar";quote.Text="Sem cotacao";return;}selection.Text=selected.Symbol+" | "+USD(selected.MC);double a=(double)amount.Value;var net=NetBuy(selected,a);quote.Text=(selected.EffectiveBuyTax==null||selected.EffectiveSellTax==null?"Imposto nao verificado: sem estimativa. A ordem manual consulta o contrato antes de comprar.":"Valor apos compra (impacto LP estimado) "+USD(net)+" | Saida imediata est. "+USD(NetSell(new Position{Qty=net/selected.Price.Value},selected,1)))+(Fresh(selected)?"":" • cotacao antiga");}
  bool BuyCore(Token t,double a,string why,string key=null,string strategy=null){if(storageFault||!Timely(t,12)||!PoolIdentity.Executable(t)||!ObservationResearch.MarketQuote(t)||PaperProfile.ContractGate(t)!=null||Suspect(t.Address)||book.Positions.Any(p=>p.Address==t.Address)||!(t.Liquidity>0)||a>book.Cash||a<=0||NetBuy(t,a)<=0)return false;DiagnosticsLog.Write("position_events","carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,"Compra virtual",t.Address,t.Pair,t.Dex,t.Price,1,a,NetBuy(t,a),null,null,strategy??"Manual",t.Source,t.Seen);book.Cash-=a;book.Positions.Add(new Position{Address=t.Address,LastSellTax=t.EffectiveSellTax,EntryPrice=t.Price,EntryTop=t.RecentSecurity?t.EffectiveTop:null,EntryVolume=t.Volume,MaxMinutes=DurationFor(strategy),Symbol=t.Symbol,Qty=NetBuy(t,a)/t.Price.Value,Cost=a,Thesis=why,Created=DateTime.UtcNow,CalibrationKey=key,Strategy=strategy,InitialCost=a,EntryLiquidity=t.Liquidity??0,EntryMC=t.MC,EntryProfile=strategy==null?null:EntryProfile(t),EntryPair=t.Pair,EntryDex=t.Dex,Engine=ObservationResearch.CurrentEngine});book.History.Add(new Trade{Strategy=strategy,EntryMC=t.MC,EntryProfile=strategy==null?null:EntryProfile(t),Engine=ObservationResearch.CurrentEngine,Pair=t.Pair,QuoteSource=t.Source,Side="Compra virtual",Address=t.Address,Symbol=t.Symbol,Amount=a,Thesis=why,Time=DateTime.Now});SaveBook();Log("SIMULACAO: compra "+t.Symbol+" "+USD(a));return true;}
  bool ordering;
  async Task ManualOrder(Func<Task> order){if(ordering)return;ordering=true;try{await order();}catch(Exception e){if(!closing){Log(e.Message);MessageBox.Show(e.Message,"BNB Agent");}}finally{ordering=false;}}
  // Null = the pair was not renewed by this call. The caller must refuse: an older stored quote is not a confirmation.
  async Task<Token> RefreshExact(string ca,string pair,string dex){
   var batch=await Task.Run(()=>PublicApi.FetchQuoteBatch(new[]{ca}));if(closing)return null;var answered=batch.Rows.Concat(batch.Empty).ToArray();TrackQuotes(answered,"Ordem manual");
   var rows=answered.Where(x=>string.IsNullOrEmpty(pair)||ObservationResearch.SamePair(pair,dex,x)).ToArray();
   if(rows.Length==0&&!string.IsNullOrEmpty(pair)){var row=await Task.Run(()=>PublicApi.ExactRow(ca,pair,dex));if(closing||row==null)return null;rows=new[]{row};TrackQuotes(rows,"Ordem manual");}
   var t=rows.Where(ObservationResearch.MarketQuote).OrderByDescending(x=>x.Liquidity).FirstOrDefault();if(t==null)return null;
   Token current;if(!tokens.TryGetValue(ca,out current)||ObservationResearch.SamePair(current.Pair,current.Dex,t))Merge(t);return t;
  }
  void Unless(int stop){if(stop!=stops)throw new Exception("Ordem cancelada pela parada (F12). Nada foi simulado.");}
  async Task AuditManual(Token t){
   var copy=t.Copy();copy.FallbackSellTax=null;
   var done=await Task.Run(()=>{PublicApi.AuditSecurity(copy);if(copy.NeedsAlternative&&ObservationResearch.MarketQuote(copy))PublicApi.AuditAlternative(copy);PublicApi.AuditPermissions(copy);return copy;});
   if(!closing)ApplyAudit(done);
  }
  async Task Buy(){
   var manual=books["Legado/manual"];if(!object.ReferenceEquals(book,manual))throw new Exception("Para operacoes manuais, selecione Legado/manual; carteiras experimentais sao automaticas.");
   if(string.IsNullOrWhiteSpace(thesis.Text))throw new Exception("Registre a tese antes da simulacao.");if(selected==null)throw new Exception("Selecione um token no Radar.");
   string broken=BookIssue(manual,InitialCash("Legado/manual"));if(broken!=null)throw new Exception("Carteira manual com divergencia: "+broken+". Compra nao simulada.");
   int stop=stops;string ca=selected.Address,pair=selected.Pair,dex=selected.Dex,why=thesis.Text;double size=(double)amount.Value;
   if(PaperProfile.ContractGate(selected)!=null){await AuditManual(selected);if(closing)return;Unless(stop);}
   // Same rule as the automatic wallets: no new purchase while the value of an open position is unknown.
   foreach(var p in manual.Positions.Where(p=>!MarkValue(p).HasValue).ToArray()){await RefreshExact(p.Address,p.EntryPair,p.EntryDex);if(closing)return;Unless(stop);
    if(!MarkValue(p).HasValue)throw new Exception("A posicao "+p.Symbol+" esta sem avaliacao"+(SuspectPool(p)==null?"":", com liquidez suspeita")+". O risco da carteira e desconhecido. Compra nao simulada.");}
   var renewed=await RefreshExact(ca,pair,dex);if(closing)return;Unless(stop);
   if(renewed==null)throw new Exception("A cotacao nao foi renovada agora: fonte fora, par ausente ou liquidez invalida. Nada foi simulado.");
   if(!object.ReferenceEquals(book,manual))throw new Exception("Carteira alterada durante a consulta. Nada foi simulado.");
   Token t;tokens.TryGetValue(ca,out t);
   // The scanner may have moved this token to another pool while the order was waiting.
   if(t==null||!ObservationResearch.SamePair(pair,dex,t)||t.Seen<renewed.Seen)throw new Exception("O par escolhido mudou ou ficou sem cotacao durante a consulta. Nada foi simulado.");
   if(Suspect(ca))throw new Exception("Liquidez suspeita neste contrato. Compra nao simulada.");
   string gate=PaperProfile.ContractGate(t);if(gate!=null)throw new Exception(gate+". Compra nao simulada.");
   if(!BuyCore(t,size,why))throw new Exception("Cotacao antiga, saldo insuficiente, posicao ja aberta ou valor nao cobre custos.");RenderBook();
  }
  // Sale value is known only with liquidity and a sell tax, or when the sale is confirmed blocked (worth zero).
  static bool Priced(Token t){return t!=null&&(t.EffectiveHoney==1||t.CannotSell==1||t.Liquidity>0&&t.EffectiveSellTax.HasValue);}
  void SellCore(Position p,Token t,double f,string why,bool automatic=false,bool drained=false){if(storageFault||!drained&&(!Timely(t,15)||!Priced(t))||(!string.IsNullOrEmpty(p.EntryPair)&&!ObservationResearch.SamePair(p.EntryPair,p.EntryDex,t)))return;double received=drained||t.EffectiveHoney==1||t.CannotSell==1?0:NetSell(p,t,f),cost=p.Cost*f;book.Cash+=received;if(p.InitialCost<=0)p.InitialCost=p.Cost;p.Proceeds+=received;double total=p.Proceeds-p.InitialCost;
   string key=automatic&&f==1&&p.CalibrationKey!=null&&p.CalibrationKey.StartsWith(StrategyKey()+"|",StringComparison.Ordinal)?p.CalibrationKey:null;
   DiagnosticsLog.Write("position_events","carteira,evento,ca,par,dex,preco,fracao,custo,recebido,pnl,posicao_total,motivo,fonte,cotacao_utc",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,"Venda virtual",p.Address,t.Pair,t.Dex,t.Price,f,cost,received,received-cost,total,automatic?why:"Manual",t.Source,t.Seen);book.History.Add(new Trade{MinutesHeld=Math.Max(0,(DateTime.UtcNow-p.Created).TotalMinutes),Strategy=p.Strategy,EntryMC=p.EntryMC,EntryProfile=p.EntryProfile,Engine=p.Engine,Pair=t.Pair,QuoteSource=t.Source,OutcomePnl=f==1?(double?)total:null,CalibrationKey=key,OutcomeWin=key==null?(bool?)null:total>0,Side="Venda virtual",Address=p.Address,Symbol=p.Symbol,Amount=received,Pnl=received-cost,Thesis=why,Time=DateTime.Now});if(f==1)book.Positions.Remove(p);else{if(!automatic)p.CalibrationKey=null;p.Partial=true;p.Qty*=1-f;p.Cost*=1-f;}SaveBook();Log("SIMULACAO: venda "+p.Symbol+" "+USD(received));}
  async Task SellSelected(double f){
   var manual=books["Legado/manual"];if(!object.ReferenceEquals(book,manual))throw new Exception("Carteiras de estratégia são automáticas. Use F12 na janela principal para pausar tudo.");
   if(positions.SelectedRows.Count==0)return;var p=positions.SelectedRows[0].Tag as Position;if(p==null)return;int stop=stops;
   var known=PositionQuote(p);if(known==null||!known.EffectiveSellTax.HasValue||known.FallbackSellTax.HasValue)await RenewTax(p,known);if(closing)return;Unless(stop);
   var renewed=await RefreshExact(p.Address,p.EntryPair,p.EntryDex);if(closing)return;Unless(stop);
   if(SuspectPool(p)!=null)throw new Exception("O par original aparece sem liquidez. O valor e desconhecido ate a confirmacao na BNB Chain. Nada foi vendido.");
   if(renewed==null)throw new Exception("A cotacao do par original nao foi renovada agora. Nada foi vendido.");
   if(!object.ReferenceEquals(book,manual)||!book.Positions.Contains(p))throw new Exception("Carteira ou posicao alterada durante a consulta. Nada foi vendido.");
   Token t=PositionQuote(p);if(!Timely(t,15)||t.Seen<renewed.Seen||!Priced(t)&&!(t.Liquidity>0))throw new Exception("Sem cotacao atual do par original. Nada foi vendido.");
   if(!Priced(t))throw new Exception("Imposto de venda nao verificado. O resultado seria inventado, entao nada foi vendido. Tente de novo quando a auditoria responder.");
   SellCore(p,t,f,"Saida manual"+(t.FallbackSellTax.HasValue?" (ultimo imposto conhecido)":""));RenderBook();
  }
  string Strategy(Token t){
   if(strategyMode==null)return null;
   string mode=overrideMode??Convert.ToString(strategyMode.SelectedItem);
   bool migrated=t.FreshMigration&&t.Migrated==true;
   bool newpool=t.Age.HasValue&&t.Age<=60;
   bool momentum=StudyRules.Up(t)&&t.VolumeRatio>=1;
   bool narrative=t.ManualSource==null&&t.NarrativeScore>=65&&t.VolumeGrowth>0;
   if(mode=="Migrated Four.meme")return migrated?"Migrated Four.meme":null;
   if(mode=="New Pool")return newpool?"New Pool":null;
   if(mode=="Momentum")return momentum?"Momentum":null;
   if(mode=="Narrativa")return narrative?"Narrativa":null;
   if(migrated&&momentum)return "Migrated Four.meme";if(narrative)return "Narrativa";if(momentum)return "Momentum";if(newpool)return "New Pool";return null;
  }
  bool DailyHalt(){
   double pnl=book.History.Where(h=>h.Time.ToLocalTime().Date==DateTime.Now.Date&&h.Pnl.HasValue).Sum(h=>h.Pnl.Value);
   int streak=0;foreach(var x in book.History.AsEnumerable().Reverse().Where(h=>h.OutcomePnl.HasValue&&h.Time.ToLocalTime().Date==DateTime.Now.Date)){if(x.OutcomePnl.Value>=0)break;streak++;}
   return pnl+OpenLoss()<=-(double)dailyLoss.Value||streak>=(int)lossStreak.Value;
  }
  PaperProfile ActiveProfile(Token t=null){string n=overrideMode??ChosenMode();return n==PortfolioRules.Shared&&t!=null?(limits.Best(t)??PaperProfile.All[2]):PaperProfile.Find(n)??PaperProfile.All[2];}
  string ProfileGate(PaperProfile p,Token t){return p.MarketGate(t)??limits.Profiles[p.Name].Gate(t);}
  string EntryProfile(Token t){return ActiveProfile(t).Name;}
  string MarketPrefilter(Token t){return (overrideMode??ChosenMode())==PortfolioRules.Shared?(limits.Best(t)!=null?null:"Nenhum perfil: "+(ProfileGate(ActiveProfile(t),t)??"limites")):ProfileGate(ActiveProfile(t),t);}
  bool AnyProfileMarket(Token t){return PaperProfile.All.Any(p=>(ChosenMode()==PortfolioRules.Shared||ChosenMode()==PortfolioRules.Lab||ChosenMode()==p.Name)&&ProfileGate(p,t)==null);}
  // Every contract that passed the other sources is checked on chain, again before the 5 min proof expires; a failed attempt retries in 30s.
  static bool NeedsRpc(Token t){var p=t.Permission;return p==null||!p.Fresh(t)||!p.HasCode&&!p.NoCode||DateTime.UtcNow-p.Seen>TimeSpan.FromMinutes(3);}
  string SecurityGate(Token t){return PaperProfile.SecurityGate(t,(double)agentTop.Value,(double)agentDev.Value);}
  string MarketReject(Token t){
   string reason=MarketPrefilter(t)??SecurityGate(t)??PaperProfile.RpcWait(t)??ChartGate(t)??BscGate(t)??SetupGate(t)??MultiEvidence.QuoteGate(t);return reason;
  }
  string ChartGate(Token t){
   if(!t.FreshChart||t.CandleCount<12)return (t.ChartEvidence??"").Contains("limite local")?"Candles adiados pelo limite local":!string.IsNullOrEmpty(t.ChartEvidence)&&t.ChartEvidence.StartsWith("GeckoTerminal OHLCV ND")?"Falha de fonte GeckoTerminal / candles":"Aguardando candles suficientes";
   if(t.Structure=="Baixa LH/LL"||t.Structure=="Rompimento baixa")return "Estrutura grafica baixista";
   if(t.Uniformity.HasValue&&t.Uniformity.Value<.08)return "Corpos muito uniformes (indicio)";
   return null;
  }
  string BscGate(Token t){
   string chainGate=EvidenceResearch.ChainGate(t);if(chainGate!=null)return (t.ChainEvidence??"").StartsWith("RPC sem dados")?"Falha de fonte RPC BSC":chainGate;
   return null;
  }
  string SetupGate(Token t){
   if(string.IsNullOrEmpty(Strategy(t)))return "Sem setup da estrategia selecionada";
   if(!EvidenceResearch.CostsFit((double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveBuyTax,t.EffectiveSellTax,t.Liquidity,(double)autoSL.Value))return "Custo ida/volta >= stop ou cotacao incompleta";
   return null;
  }
  string Reject(Token t){
   if(storageFault)return "Armazenamento bloqueado";
   string market=MarketReject(t);if(market!=null)return market;
   if(!Timely(t,45))return "Preço antigo para entrada";string halt=RiskStop();if(halt!=null)return halt;
   if(Suspect(t.Address))return "Liquidez suspeita";if(PortfolioRules.Already(book,t.Address))return "Ja operado neste livro";
   if(book.Positions.Count>=MaxPositions(BookName()))return "Limite de posicoes";
   if(book.Cash<(double)amount.Value)return "Saldo virtual insuficiente";

   return null;
  }
  sealed class ProfileDecision {public Token Token;public readonly Dictionary<string,string> Reasons=new Dictionary<string,string>();public readonly Dictionary<string,string> Conf=new Dictionary<string,string>();}
  readonly Dictionary<string,ProfileDecision> groups=new Dictionary<string,ProfileDecision>(StringComparer.OrdinalIgnoreCase);
  void ViewBook(string name,Action action){var old=book;var mode=overrideMode;try{book=books[name];overrideMode=name;action();}finally{book=old;overrideMode=mode;}}
  void DecisionRow(Token t,string reason){
   ProfileDecision group;if(!groups.TryGetValue(t.Address,out group)){group=new ProfileDecision{Token=t};groups[t.Address]=group;}
   string name=overrideMode??"Geral";group.Reasons[name]=reason;group.Conf[name]=Confidence(t,Stats(book,Cohort(t)));
  }
  string GroupText(ProfileDecision g){
   var reasons=PaperProfile.All.Where(p=>g.Reasons.ContainsKey(p.Name)).Select(p=>p.Short+": "+g.Reasons[p.Name]).ToArray();
   if(reasons.Length==0)return string.Join(" | ",g.Reasons.Values);
   if(g.Reasons.Values.Distinct().Count()==1)return reasons.Length+"/3 • "+g.Reasons.Values.First();
   return string.Join(" | ",reasons);
  }
  void RenderDecisionGroups(){
   decisions.Rows.Clear();
   foreach(var g in groups.Values){var t=g.Token;if(!MatchesSearch(t,marketSearch.Text))continue;string reason=GroupText(g);string conf=g.Conf.Values.Distinct().Count()==1?g.Conf.Values.First():string.Join(" | ",PaperProfile.All.Where(p=>g.Conf.ContainsKey(p.Name)).Select(p=>p.Short+": "+g.Conf[p.Name]));
    int i=decisions.Rows.Add(t.Symbol,t.Opportunity,Number(t.Risk),Number(t.NarrativeScore),t.DataCoverage+"%",conf,reason);
    var row=decisions.Rows[i];row.Tag=t;row.Cells[1].Style.ForeColor=t.Opportunity>=55?Green:Muted;row.Cells[2].Style.ForeColor=!t.Risk.HasValue?Muted:t.Risk.Value>=65?Color.Salmon:t.Risk.Value>=35?Gold:Green;
    row.Cells[6].Style.ForeColor=g.Reasons.Values.Any(x=>x.StartsWith("COMPRA VIRTUAL"))?Green:g.Reasons.Values.Any(x=>x.StartsWith("Ordem virtual")||x.StartsWith("Observando"))?Gold:g.Reasons.Values.Any(x=>x.Contains("critico"))?Red:Muted;
    row.Cells[6].ToolTipText=StudyRules.Explanation(t)+Environment.NewLine+string.Join("\n",g.Reasons.Select(x=>x.Key+": "+x.Value));row.Cells[5].ToolTipText=string.Join("\n",g.Conf.Select(x=>x.Key+": "+x.Value));row.Cells[0].ToolTipText=t.Name+" | "+t.Address+" | "+(t.MigrationEvidence??"Migracao ND");
   }
  }
  void RunPaper(){
   if(decisions==null)return;var old=FocusedToken();string address=old==null?null:old.Address;groups.Clear();
   string chosen=Convert.ToString(strategyMode.SelectedItem);
   if(autoPaper==null||!autoPaper.Checked||storageFault){if(!storageFault)SaveAll();foreach(var name in ActiveBookNames())ViewBook(name,()=>{foreach(var t in tokens.Values){string reason=storageFault?"Armazenamento bloqueado":researchOnly.Checked&&autoScan.Checked?"Pesquisa: "+(MarketReject(t)??"Setup observado, sem ordem"):"Agente pausado";DecisionRow(t,reason);if(researchOnly.Checked&&autoScan.Checked&&!storageFault)CaptureDecision(t,name,reason);}});}
   else{
    foreach(var name in books.Keys.ToArray())Guard("Ciclo de "+name,()=>InBook(name,()=>{ManageExits();if(ActiveBookNames().Contains(name))RunEntries(name);else{PendingPaper stoppedWatch;if(watches.TryGetValue(name,out stoppedWatch)){RecordOrder(stoppedWatch,"Observacao cancelada: perfil desativado","Observacao cancelada");watches.Remove(name);}if(pending!=null)RecordOrder(pending,"Ordem cancelada: perfil desativado","Ordem perdida");pending=null;}RecordEquity();SaveBook();}));
   }
   RenderDecisionGroups();ApplyOpportunitySort(address,null);RenderFunnel();SaveShadows();if(tabs.SelectedTab==diagnosticsPage)RenderDiagnostics();
  }
  void RenderFunnel(){
   if(funnelGrid==null||funnelBlocks==null||strategyMode==null)return;
   funnelGrid.Rows.Clear();funnelBlocks.Rows.Clear();var summary=new List<string>();
   foreach(var name in ActiveBookNames())ViewBook(name,()=>{
    var stages=new int[9];var blocked=new Dictionary<string,int>();
    foreach(var t in tokens.Values){stages[0]++;var gates=new Func<string>[]{()=>MarketPrefilter(t),()=>SecurityGate(t),()=>ChartGate(t),()=>BscGate(t),()=>SetupGate(t),()=>MultiEvidence.QuoteGate(t),()=>Reject(t)};
     string reason=null;for(int i=0;i<gates.Length;i++){reason=gates[i]();if(reason!=null)break;stages[i+1]++;}
     if(reason!=null){int count;blocked.TryGetValue(reason,out count);blocked[reason]=count+1;}}
    stages[8]=queues.ContainsKey(name)?1:0;
    int row=funnelGrid.Rows.Add(name,stages[0],stages[1],stages[2],stages[3],stages[4],stages[5],stages[6],stages[7],stages[8]);
    for(int i=1;i<=8;i++)funnelGrid.Rows[row].Cells[i].Style.ForeColor=stages[i-1]>0?Green:Muted;funnelGrid.Rows[row].Cells[9].Style.ForeColor=stages[8]>0?Gold:Muted;
    foreach(var item in blocked.OrderByDescending(x=>x.Value))funnelBlocks.Rows.Add(name,item.Key,item.Value);
    summary.Add(name+": "+stages[7]+" elegiveis / "+stages[0]);
   });
   funnelSummary.Text="Instantaneo: "+string.Join("  |  ",summary)+"  |  CAs unicos por perfil; observando "+watches.Count+" | fila paper "+queues.Count+".";
  }
  void ManageExits(HashSet<string> refreshed=null){
   if(storageFault||!exitSwitch.Checked)return;
   foreach(var p in book.Positions.ToArray()){
    Token empty=Drained(p);if(empty!=null){SellCore(p,empty,1,"Saida virtual: liquidez zerada no par original, "+PoolState(SuspectPool(p)),true,true);continue;}
    Token t=PositionQuote(p);if(!Timely(t,15)||!Priced(t))continue;
    if(!t.FallbackSellTax.HasValue&&t.EffectiveSellTax.HasValue&&p.LastSellTax!=t.EffectiveSellTax){p.LastSellTax=t.EffectiveSellTax;SaveBook();}
    double ch=(NetSell(p,t,1)/p.Cost-1)*100;double whole=ExitRules.Whole(p,NetSell(p,t,1));
    string why=ExitRules.Close(p,ch,whole,t.Liquidity,t.Blocked||t.Mint==1||t.Blacklist==1,(DateTime.UtcNow-p.Created).TotalMinutes,(double)autoTP.Value,(double)autoSL.Value,(double)trailGap.Value,dynamicExit.Checked);
    double? gross=p.EntryPrice>0?(t.Price/p.EntryPrice-1)*100:null;
    DiagnosticsLog.Write("position_monitor","ca,par,token,entrada_utc,perfil,setup,prazo_min,preco_inicial,preco,liq_inicial,liq,vol5_inicial,vol5,top_inicial,top,bruto_pct,liquido_restante_pct,diferenca_pp,custo_restante_usd,saida_est_usd,resultado_total_pct,motivo",
     p.Address,p.EntryPair,p.Symbol,p.Created,p.EntryProfile,p.Strategy,StudyRules.Duration(p.MaxMinutes),p.EntryPrice,t.Price,p.EntryLiquidity,t.Liquidity,p.EntryVolume,t.Volume,p.EntryTop,t.RecentSecurity?t.EffectiveTop:null,gross,ch,gross-ch,p.Cost,NetSell(p,t,1),whole,why);
    if(why!=null){SellCore(p,t,1,"Saida virtual: "+why+(t.FallbackSellTax.HasValue?" (ultimo imposto conhecido)":""),true);continue;}
    if(ExitRules.TakePartial(p,ch,(double)autoTP.Value,dynamicExit.Checked)){SellCore(p,t,.5,"Saida virtual: take profit parcial",true);p.PeakPnl=whole;SaveBook();}
    else if(dynamicExit.Checked&&p.Partial&&whole>p.PeakPnl){p.PeakPnl=whole;SaveBook();}
   }
  }
  void CancelQueues(string reason){
   var old=book;try{if(!storageFault){foreach(var entry in queues.ToArray()){if(books.TryGetValue(entry.Key,out book))RecordOrder(entry.Value,reason,"Ordem perdida");}foreach(var entry in watches.ToArray()){if(books.TryGetValue(entry.Key,out book))RecordOrder(entry.Value,reason,"Observacao cancelada");}}}finally{book=old;pending=null;queues.Clear();watches.Clear();}
  }
  PendingPaper MakePending(Token t,string strategy){return new PendingPaper{Id=Guid.NewGuid().ToString("N"),Address=t.Address,Strategy=strategy,Symbol=t.Symbol,Pair=t.Pair,Dex=t.Dex,Source=t.Source,EntryProfile=EntryProfile(t),MarketCap=t.MC,PoolAge=t.Age,Time=DateTime.UtcNow,QuoteSeen=t.Seen,Price=t.Price.Value,Opportunity=t.Opportunity,Risk=t.Risk,Narrative=t.NarrativeScore,Liquidity=t.Liquidity,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells,Config=ReplayKey(),PoolKind=PoolIdentity.Kind(t),SecurityDetail=t.SecurityFields};}
  void RecordOrder(PendingPaper order,string reason,string kind,Token execution=null){
   DiagnosticsLog.Write("execution","carteira,id_ordem,id_observacao_pai,evento,motivo,ca,par,dex,setup,config,planejado_utc,cotacao_inicial_utc,preco_planejado,preco_decisao,cotacao_decisao_utc,latencia_ms,desvio_pct,slippage_config,liquidez,valor_virtual",books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key,order.Id,order.ParentId,kind,reason,order.Address,order.Pair,order.Dex,order.Strategy,order.Config,order.Time,order.QuoteSeen,order.Price,execution==null?null:execution.Price,execution==null?DateTime.MinValue:execution.Seen,(DateTime.UtcNow-order.Time).TotalMilliseconds,execution!=null&&order.Price>0&&execution.Price.HasValue?(execution.Price.Value/order.Price-1)*100:(double?)null,slip.Value,execution==null?order.Liquidity:execution.Liquidity,amount.Value);

   book.Observations.Add(new Observation{Address=order.Address,Symbol=order.Symbol,Pair=order.Pair,Dex=order.Dex,Source=order.Source,Engine=ObservationResearch.CurrentEngine,Kind=kind,Category=ObservationResearch.Category(reason),Reason=reason,Strategy=order.Strategy,Time=order.Time,DecisionTime=DateTime.UtcNow,QuoteSeen=order.QuoteSeen,Price=order.Price,Opportunity=order.Opportunity,Risk=order.Risk,Narrative=order.Narrative,Liquidity=order.Liquidity,Volume=order.Volume,MarketCap=order.MarketCap,PoolAge=order.PoolAge,PoolKind=order.PoolKind,SecurityDetail=order.SecurityDetail,DecisionPrice=execution==null?null:execution.Price,DecisionQuoteSeen=execution==null?DateTime.MinValue:execution.Seen});
  }
  void RunEntries(string name){
   if(storageFault)return;
   var now=DateTime.UtcNow;var recent=new HashSet<string>(book.Observations.Where(o=>o.Time>=now.AddMinutes(-15)&&o.Kind=="Observacao").Select(o=>o.Address+"|"+o.Reason),StringComparer.OrdinalIgnoreCase);
   PendingPaper w;watches.TryGetValue(name,out w);
   foreach(var t in tokens.Values.OrderByDescending(x=>MarketPrefilter(x)==null).ThenByDescending(x=>SecurityGate(x)==null).ThenByDescending(x=>x.Opportunity).ToArray()){
    string reason=Reject(t);string rejected=reason;string strategy=Strategy(t);
    if(pending!=null&&t.Address==pending.Address)reason="Ordem virtual em fila independente";
    else if(w!=null&&w.Address==t.Address)reason="Observando: nova cotacao e atividade";
    else if(reason==null&&w==null&&pending==null){w=MakePending(t,strategy);watches[name]=w;reason="Observando: nova cotacao e atividade";RecordOrder(w,reason,"Observacao previa");}
    else if(reason==null)reason="Aguardando vaga de observacao";
    DecisionRow(t,reason);CaptureDecision(t,name,reason);RecordObservation(t,reason,strategy,recent);if(rejected!=null)TryShadow(name,t,rejected);
   }
   SaveBook();
  }
  void RecordObservation(Token t,string reason,string strategy,HashSet<string> recent){
   if(!Fresh(t)||!t.Price.HasValue||!recent.Add(t.Address+"|"+reason))return;
   book.Observations.Add(new Observation{Address=t.Address,Symbol=t.Symbol,Pair=t.Pair,Dex=t.Dex,Source=t.Source,Engine=ObservationResearch.CurrentEngine,Kind="Observacao",Category=ObservationResearch.Category(reason),Time=DateTime.UtcNow,DecisionTime=DateTime.UtcNow,QuoteSeen=t.Seen,Reason=reason,Strategy=strategy??"Sem setup",Price=t.Price.Value,Opportunity=t.Opportunity,Risk=t.Risk,Narrative=t.NarrativeScore,Liquidity=t.Liquidity,Volume=t.Volume,MarketCap=t.MC,PoolAge=t.Age,PoolKind=PoolIdentity.Kind(t),SecurityDetail=t.SecurityFields});
  }
  void RecordEquity(){
   if(book==null)return;double eq=book.Cash;foreach(var p in book.Positions){Token t=PositionQuote(p);if(!Timely(t,15)||!Priced(t))return;eq+=NetSell(p,t,1);}
   if(book.Equity.Count>0&&DateTime.UtcNow-book.Equity.Last().Time<TimeSpan.FromSeconds(7))return;
   book.HighWater=Math.Max(book.HighWater,eq);book.Equity.Add(new EquityPoint{Time=DateTime.UtcNow,Value=eq});if(book.Equity.Count>10000)book.Equity.RemoveRange(0,book.Equity.Count-10000);
  }
  bool ResearchCurrent(){return researchView!=null&&researchView.SelectedIndex==0;}
  IEnumerable<Trade> DashboardTrades(Book b,bool current){return b.History.Where(x=>!current||x.Engine==ObservationResearch.CurrentEngine);}
  string DisplayReturn(Observation o,int mins){var value=mins==30?o.Return30:o.Return120;string state=ObservationResearch.State(o,mins);return (value.HasValue?P(value):"ND")+(state=="Comparavel (bruto)"?"":" | "+state);}
  void RenderResearch(){if(strategyStats==null||observationsGrid==null)return;strategyStats.Rows.Clear();
   bool current=ResearchCurrent();foreach(var item in books){if(current&&PaperProfile.Find(item.Key)==null&&item.Key!=PortfolioRules.Shared)continue;var b=item.Value;var trades=DashboardTrades(b,current).ToArray();var outcomes=trades.Where(x=>x.OutcomePnl.HasValue).Select(x=>x.OutcomePnl.Value).ToArray();
    int ix=strategyStats.Rows.Add(item.Key,USD(b.Cash),outcomes.Length,outcomes.Length==0?"ND":P(100.0*outcomes.Count(x=>x>0)/outcomes.Length),USD(trades.Sum(x=>x.Pnl??0)),PaperMath.Factor(outcomes),outcomes.Length==0?"ND":USD(outcomes.Average()),b.Equity.Count<2?"ND":P(PaperMath.Drawdown(b.Equity.Select(x=>x.Value))),b.Positions.Count);strategyStats.Rows[ix].Cells[4].Style.ForeColor=trades.Sum(x=>x.Pnl??0)<0?Red:Green;
   }
   var recent=books.SelectMany(k=>k.Value.Observations.Where(o=>!current||o.Engine==ObservationResearch.CurrentEngine).Select(o=>new{Book=k.Key,Obs=o})).ToArray();
   observationsGrid.Rows.Clear();foreach(var x in recent.OrderByDescending(x=>x.Obs.Time).Take(400)){var o=x.Obs;int row=observationsGrid.Rows.Add(o.Time.ToLocalTime().ToString("HH:mm"),o.Symbol,x.Book,o.Reason,DisplayReturn(o,30),DisplayReturn(o,120));observationsGrid.Rows[row].Cells[4].ToolTipText=ObservationResearch.State(o,30);observationsGrid.Rows[row].Cells[5].ToolTipText=ObservationResearch.State(o,120);}
   if(researchSummary!=null){int samples=recent.Length,good=recent.Count(x=>ObservationResearch.GoodState(ObservationResearch.State(x.Obs,30))),miss=recent.Count(x=>x.Obs.Kind=="Ordem perdida"),runners=recent.Count(x=>ObservationResearch.MissedRunner(x.Obs));
    int unique=recent.Where(x=>ObservationResearch.GoodState(ObservationResearch.State(x.Obs,30))).Select(x=>ObservationResearch.Key(x.Obs.Address,x.Obs.Pair,x.Obs.Dex)+"|"+x.Obs.QuoteSeen.Ticks).Distinct().Count();
    researchSummary.Text="Janela ativa: "+samples+" registros | 30m comparaveis: "+good+" ("+unique+" cotacoes unicas) | ordens perdidas: "+miss+" | rejeitadas +30%*: "+runners+" | "+followState+" | CSV inclui arquivos completos";
   }
   if(regimeLabel!=null){var active=tokens.Values.Where(t=>Fresh(t)&&t.Change.HasValue).ToArray();regimeLabel.Text=active.Length<5?"Amplitude do scanner: ND":"Amplitude local: "+P(100.0*active.Count(t=>t.Change>0)/active.Length)+" subindo em 5min (n="+active.Length+"); nao indica ciclo macro";}
   if(replayState!=null)replayState.Text="Capturas locais (max. 3000 ciclos + 20000 leituras do monitor): "+frames.Count+" | "+(frames.Count==0?"sem historico":frames.First().Time.ToLocalTime().ToString("g")+" a "+frames.Last().Time.ToLocalTime().ToString("g"))+(replayIssue==null?"":" | "+replayIssue);
  }
  MarketSample Sample(Token t){
   return new MarketSample{Address=t.Address,Symbol=t.Symbol,Pair=t.Pair,Dex=t.Dex,Seen=t.Seen,Price=t.Price??0,Liquidity=t.Liquidity??0,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells,Opportunity=t.Opportunity,BuyTax=t.EffectiveBuyTax,SellTax=t.EffectiveSellTax,Blocked=t.EffectiveHoney==1||t.CannotSell==1,Alert=t.Blocked||t.Mint==1||t.Blacklist==1};
  }
  MarketFrame Capture(IEnumerable<Token> source,bool tick){
   var frame=new MarketFrame{Time=DateTime.UtcNow,Key=ReplayKey(),Tick=tick,Schema=ReplayEngine.Schema};string prev=overrideMode;
   try{foreach(var t in source){
    overrideMode=PortfolioRules.Shared;var x=Sample(t);x.Setup=Strategy(t);x.Profile=EntryProfile(t);x.MaxMinutes=DurationFor(x.Setup);
    foreach(var name in ProfileNames.Concat(new[]{PortfolioRules.Shared})){overrideMode=name;if(MarketReject(t)==null)x.Eligible.Add(name);}frame.Rows.Add(x);
   }}finally{overrideMode=prev;}
   // Exits read the original pair and the renewed sell check, which may differ from the token's current row.
   foreach(var p in books.Values.SelectMany(b=>b.Positions).Where(p=>!string.IsNullOrEmpty(p.EntryPair))){
    var pool=SuspectPool(p);bool lost=Drained(p)!=null;var t=pool!=null?pool.Last:PositionQuote(p);if(pool==null&&!Fresh(t))continue;var x=Sample(t);if(lost)x.Blocked=x.Alert=true;else x.Suspect=pool!=null;string key=ObservationResearch.Key(t);
    var row=frame.Rows.FirstOrDefault(y=>ObservationResearch.Key(y.Address,y.Pair,y.Dex)==key);
    if(row==null)frame.Rows.Add(x);else{row.Blocked|=x.Blocked;row.Alert|=x.Alert;row.Suspect=x.Suspect;if(pool!=null&&x.Seen>row.Seen)row.Seen=x.Seen;row.SellTax=x.SellTax??row.SellTax;}
   }
   return frame;
  }
  void KeepFrame(MarketFrame frame){if(frame.Rows.Count==0)return;frames.Add(frame);TrimFrames(frames);SaveFrame(frame);}
  public static void TrimFrames(List<MarketFrame> list){
   int full=list.Count(x=>!x.Tick),ticks=list.Count-full,i=0;while(full>3000||ticks>20000){if(list[i++].Tick)ticks--;else full--;}list.RemoveRange(0,i);
  }
  void CaptureFrame(){
   if(storageFault||strategyMode==null||DateTime.UtcNow-lastFrame<TimeSpan.FromSeconds(20))return;lastFrame=DateTime.UtcNow;
   KeepFrame(Capture(tokens.Values.Where(t=>Fresh(t)&&t.Price.HasValue).OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>t.Opportunity).Take(90),false));
  }
  void CaptureTick(IEnumerable<string> ids){
   if(storageFault||strategyMode==null)return;var rows=new List<Token>();
   foreach(var id in ids){Token t;if(tokens.TryGetValue(id,out t)&&Timely(t,20))rows.Add(t);}KeepFrame(Capture(rows,true));
  }
  public static int SplitAt(MarketFrame[] data,double share){
   int target=(int)(data.Count(x=>!x.Tick)*share),full=0;for(int i=0;i<data.Length;i++)if(!data[i].Tick&&full++==target)return i;return data.Length;
  }
  ReplaySettings ReplayConfig(string name){
   return new ReplaySettings{Amount=(double)amount.Value,Gas=(double)gas.Value,Fee=(double)fee.Value,Slip=(double)slip.Value,Tolerance=(double)slip.Value,TakeProfit=(double)autoTP.Value,Stop=(double)autoSL.Value,Trail=(double)trailGap.Value,Dynamic=dynamicExit.Checked,
    Exposure=(double)exposure.Value,MaxDrawdown=(double)ddLimit.Value,DailyLoss=(double)dailyLoss.Value,LossStreak=(int)lossStreak.Value,MaxPositions=MaxPositions(name)};
  }
  void RunReplay(){
   var same=frames.Where(x=>x.Key==ReplayKey()).ToArray();var data=same.Where(x=>x.Schema==ReplayEngine.Schema).OrderBy(x=>x.Time).ToArray();replayGrid.Rows.Clear();
   int full=data.Count(x=>!x.Tick),old=same.Length-data.Length;string skipped=old==0?"":" | "+old+" capturas antigas ignoradas (sem dados da fila)";
   if(full<20){replayState.Text="Replay: "+full+"/20 ciclos com parametros atuais. Amostra minima operacional, nao estatistica."+skipped;return;}
   int cut=SplitAt(data,.7),blind=0;foreach(var name in ActiveBookNames())foreach(var part in new[]{new{Label="Inicial 70%",Frames=data.Take(cut),Stress=false},new{Label="Posterior 30%",Frames=data.Skip(cut),Stress=false},new{Label="Stress 30%",Frames=data.Skip(cut),Stress=true}}){
    var config=ReplayConfig(name);var result=ReplayEngine.Run(part.Frames,name,part.Label,part.Stress?config.Stress():config);blind+=result.Blind;
    int row=replayGrid.Rows.Add(name,part.Label,result.Closed,result.Closed==0?"ND":P(100.0*result.Wins/result.Closed),USD(result.Pnl),result.Complete?USD(result.Equity-result.Initial):"ND",PaperMath.Factor(result.Outcomes),result.Closed==0?"ND":USD(result.Pnl/result.Closed),P(result.Drawdown),result.Open,result.Partials,result.Filled+"/"+result.Watched,result.Missing);
    replayGrid.Rows[row].Cells[2].ToolTipText=Reasons(result.Exits);replayGrid.Rows[row].Cells[11].ToolTipText=Reasons(result.Losses);
   }replayState.Text=full+" ciclos + "+(data.Length-full)+" leituras do monitor | "+blind+" ordens sem captura na janela | stress posterior: gas +50%, taxa +25%, desvio 2x"+skipped;
  }
  static string Reasons(Dictionary<string,int> map){return map.Count==0?"Nenhum registro":string.Join("\n",map.OrderByDescending(x=>x.Value).Select(x=>x.Value+" | "+x.Key));}
  void ExportFrames(){using(var d=new SaveFileDialog{Filter="JSON|*.json",FileName="bnb-replay-v5.json"})if(d.ShowDialog()==DialogResult.OK){using(var writer=new StreamWriter(d.FileName,false,new UTF8Encoding(true))){writer.Write("[");for(int i=0;i<frames.Count;i++){if(i>0)writer.Write(",");writer.Write(js.Serialize(frames[i]));}writer.Write("]");}}}
  void RunDiagnostics(){try{string report=Program.FailureTests();MessageBox.Show(report,"Diagnosticos V5");}catch(Exception e){MessageBox.Show(e.Message,"Falha de diagnostico");}}
  static string D(DateTime t){return t==DateTime.MinValue?"":t.ToUniversalTime().ToString("o",CultureInfo.InvariantCulture);}
  static string Raw(double? n){return n.HasValue?n.Value.ToString("R",CultureInfo.InvariantCulture):"";}
  IEnumerable<Observation> AllObservations(string name){return ObservationArchive.All(ArchivePath(name),books[name].Observations);}
  void ExportObservations(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-observacoes-todas-v60.csv"})if(d.ShowDialog()==DialogResult.OK){WriteObservations(d.FileName);Log("CSV exportado: todas as carteiras e arquivo local.");}}
  void WriteObservations(string path){
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){
    w.WriteLine("carteira,versao,data_utc,decisao_utc,token,ca,par,dex,fonte,cotacao_utc,setup,tipo,categoria,motivo,preco,liquidez,volume_5m,oportunidade,risco,narrativa,retorno_30m,qualidade_30m,cotacao_30m_utc,retorno_120m,qualidade_120m,cotacao_120m_utc,tipo_pool,auditoria_detalhe,preco_decisao,cotacao_decisao_utc,checagem_30m,preco_secundario_30m,secundaria_30m_utc,checagem_120m,preco_secundario_120m,secundaria_120m_utc,market_cap_usd,idade_pool_min");
    foreach(var item in books)foreach(var o in AllObservations(item.Key))w.WriteLine(string.Join(",",new[]{Csv(item.Key),Csv(o.Engine??"Legado"),Csv(D(o.Time)),Csv(D(o.DecisionTime)),Csv(o.Symbol),Csv(o.Address),Csv(o.Pair),Csv(o.Dex),Csv(o.Source),Csv(D(o.QuoteSeen)),Csv(o.Strategy),Csv(o.Kind??"Legado"),Csv(o.Category??ObservationResearch.Category(o.Reason)),Csv(o.Reason),Raw(o.Price),Raw(o.Liquidity),Raw(o.Volume),Raw(o.Opportunity),Raw(o.Risk),Raw(o.Narrative),Raw(o.Return30),Csv(ObservationResearch.State(o,30)),Csv(D(o.Evaluated30)),Raw(o.Return120),Csv(ObservationResearch.State(o,120)),Csv(D(o.Evaluated120)),Csv(o.PoolKind??PoolIdentity.Kind(o.Address,o.Pair,o.Dex,o.Liquidity)),Csv(o.SecurityDetail),Raw(o.DecisionPrice),Csv(D(o.DecisionQuoteSeen)),Csv(o.Cross30??((o.State30??"").StartsWith("Movimento extremo")?"Nao checado":"")),Raw(o.CrossPrice30),Csv(D(o.CrossSeen30)),Csv(o.Cross120??((o.State120??"").StartsWith("Movimento extremo")?"Nao checado":"")),Raw(o.CrossPrice120),Csv(D(o.CrossSeen120)),Raw(o.MarketCap),Raw(o.PoolAge)}));
   }
  }
  void ExportAllTrades(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-paper-todas-v60.csv"})if(d.ShowDialog()==DialogResult.OK)WriteAllTrades(d.FileName,false);}
  void WriteAllTrades(string path,bool redact){
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){w.WriteLine("carteira,versao,data_utc,token,ca,par,fonte,lado,valor_usd,pnl_usd,pnl_posicao_fechada,setup,tese,mc_entrada_usd,perfil_entrada");foreach(var item in books)foreach(var x in item.Value.History)w.WriteLine(string.Join(",",new[]{Csv(item.Key),Csv(x.Engine??"Legado"),Csv(D(x.Time)),Csv(x.Symbol),Csv(x.Address),Csv(x.Pair),Csv(x.QuoteSource),Csv(x.Side),Raw(x.Amount),Raw(x.Pnl),Raw(x.OutcomePnl),Csv(x.Strategy),Csv(redact?"":x.Thesis),Raw(x.EntryMC),Csv(x.EntryProfile)}));}
  }
  string[] McapRows(){
   var rows=new List<string[]>();foreach(var item in books){var trades=item.Value.History;foreach(var g in trades.GroupBy(t=>(t.Engine??"Legado")+"|"+PortfolioRules.Band(t.EntryMC))){
    var a=g.ToArray();var closed=a.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.OutcomePnl.Value).ToArray();var k=g.Key.Split('|');rows.Add(new[]{item.Key,k[0],k[1],a.Count(t=>t.Side=="Compra virtual").ToString(),closed.Length.ToString(),closed.Length==0?"":Raw(100.0*closed.Count(x=>x>0)/closed.Length),Raw(a.Sum(t=>t.Pnl??0)),closed.Length==0?"":Raw(closed.Average()),PaperMath.Factor(closed)});
   }}
   return rows.Select(r=>string.Join(",",r.Select(Csv))).ToArray();
  }
  void WriteMcap(string path){File.WriteAllLines(path,new[]{"carteira,versao,faixa_mc_entrada,compras,fechadas,win_pct,pnl_realizado_usd,expectativa_usd,profit_factor"}.Concat(McapRows()),new UTF8Encoding(true));}
  void ShowMcap(){using(var f=new Form{Text="Desempenho por faixa de market cap",Width=1000,Height=480,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=TextColor,Font=Font}){
    var report=G("Carteira","Versão","Faixa MC","Compras","Fechadas","Win %","PnL USD","Expect. USD","PF");
    foreach(var item in books)foreach(var g in item.Value.History.GroupBy(t=>(t.Engine??"Legado")+"|"+PortfolioRules.Band(t.EntryMC))){var a=g.ToArray();var closed=a.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.OutcomePnl.Value).ToArray();var k=g.Key.Split('|');report.Rows.Add(item.Key,k[0],k[1],a.Count(t=>t.Side=="Compra virtual"),closed.Length,closed.Length==0?"ND":P(100.0*closed.Count(x=>x>0)/closed.Length),USD(a.Sum(t=>t.Pnl??0)),closed.Length==0?"ND":USD(closed.Average()),PaperMath.Factor(closed));}
    f.Controls.Add(report);f.Controls.Add(Flow(L("MC na entrada; histórico antigo = ND. Sem operações fechadas não há estimativa válida.",9),B("Exportar CSV",delegate{using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-faixas-mc-v60.csv"})if(d.ShowDialog(f)==DialogResult.OK)WriteMcap(d.FileName);})));f.ShowDialog(this);
   }}
  void ExportSummary(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-resumo-todas-v60.csv"})if(d.ShowDialog()==DialogResult.OK)WriteSummary(d.FileName);}
  void WriteSummary(string path){
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){
    w.WriteLine("carteira,epoca,caixa_total_usd,abertas_total,compras,fechadas,acertos,pnl_realizado_usd,expectativa_usd,profit_factor,observacoes,total_30m_bruto,comparaveis_30m,extremos_30m,ordens_perdidas,comparaveis_120m,rejeitadas_30m_mais30pct");
    foreach(var item in books){var counts=new int[14];foreach(var o in AllObservations(item.Key)){for(int i=0;i<2;i++){if(i==0&&o.Engine!=ObservationResearch.CurrentEngine)continue;int j=i*7;counts[j]++;if(o.Return30.HasValue)counts[j+1]++;if(ObservationResearch.GoodState(ObservationResearch.State(o,30)))counts[j+2]++;if(ObservationResearch.State(o,30).StartsWith("Movimento extremo"))counts[j+3]++;if(o.Kind=="Ordem perdida")counts[j+4]++;if(ObservationResearch.GoodState(ObservationResearch.State(o,120)))counts[j+5]++;if(ObservationResearch.MissedRunner(o))counts[j+6]++;}}
     for(int i=0;i<2;i++){var ts=DashboardTrades(item.Value,i==0).ToArray();var outcomes=ts.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.OutcomePnl.Value).ToArray();w.WriteLine(string.Join(",",new[]{Csv(item.Key),Csv(i==0?"V7.3":"Total"),Raw(item.Value.Cash),item.Value.Positions.Count.ToString(),ts.Count(t=>t.Side=="Compra virtual").ToString(),outcomes.Length.ToString(),outcomes.Count(x=>x>0).ToString(),Raw(ts.Sum(t=>t.Pnl??0)),outcomes.Length==0?"":Raw(outcomes.Average()),Csv(PaperMath.Factor(outcomes))}.Concat(counts.Skip(i*7).Take(7).Select(v=>v.ToString(CultureInfo.InvariantCulture)))));}
    }
   }
  }
  void BuildDiagnosticsPage(){
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,BackColor=Bg,Margin=new Padding(0)};
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,40));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,28));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,32));
   layout.Controls.Add(Title("Saúde das fontes • sessão atual",12),0,0);apiGrid=G("Fonte","Endpoint","Consultas","Falhas","429","Vazias","Média ms","Último estado");apiGrid.Columns[0].FillWeight=160;apiGrid.Columns[1].FillWeight=180;layout.Controls.Add(apiGrid,0,1);
   layout.Controls.Add(Title("Principais bloqueios • último ciclo / perfis ativos",12),0,2);diagReasons=G("Motivo registrado","Registros");diagReasons.Columns[0].FillWeight=320;layout.Controls.Add(diagReasons,0,3);
   layout.Controls.Add(Title("Shadow trading • amostras hipotéticas, sem ordens",12),0,4);shadowGrid=G("Perfil","Token","Motivo original","5m","15m","30m","60m","120m","Gatilho observado");shadowGrid.Columns[2].FillWeight=200;shadowGrid.Columns[8].FillWeight=160;layout.Controls.Add(shadowGrid,0,5);
   diagnosticsPage.Controls.Add(layout);diagSummary=L("Diagnósticos: aguardando sessão",10);diagShadow=L("Shadow: aguardando rejeições qualificadas",9);exportDiagnosticButton=B("Exportar diagnóstico completo (.zip)",async delegate{await ExportDiagnostics();},true);
   diagnosticsPage.Controls.Add(Flow(diagShadow));diagnosticsPage.Controls.Add(Flow(diagSummary));diagnosticsPage.Controls.Add(Flow(exportDiagnosticButton,B("Atualizar",RenderDiagnostics)));
  }
  void RenderDiagnostics(){
   if(apiGrid==null||diagReasons==null)return;apiGrid.Rows.Clear();
   foreach(var h in DiagnosticsLog.ApiRows())apiGrid.Rows.Add(h.Provider,h.Endpoint,h.Calls,h.Failures,h.Limited,h.Empty,h.Calls>0?Math.Round(h.TotalMs/h.Calls):0,h.LastStatus+" | "+h.Last.ToLocalTime().ToString("HH:mm:ss"));
   diagReasons.Rows.Clear();foreach(var g in groups.Values.SelectMany(x=>x.Reasons.Values).GroupBy(x=>x).OrderByDescending(x=>x.Count()).Take(12))diagReasons.Rows.Add(g.Key,g.Count());
   shadowGrid.Rows.Clear();foreach(var a in shadows.Concat(shadowCompleted).OrderByDescending(x=>x.Started).Take(90))shadowGrid.Rows.Add(StudyRules.Version(a)+" "+a.Profile,a.Symbol,string.IsNullOrEmpty(a.Experiment)?a.Reason:a.Experiment+" (teste)",ShadowReturn(a,5),ShadowReturn(a,15),ShadowReturn(a,30),ShadowReturn(a,60),ShadowReturn(a,120),a.Barrier);
   diagSummary.Text="Logs locais: "+DiagnosticsLog.State+" | ciclo "+completedCycles+" | uptime "+(DateTime.UtcNow-sessionStarted).ToString(@"hh\:mm\:ss")+" | PAPER ONLY";
   diagShadow.Text="Shadow V7.3: "+shadows.Count(StudyRules.Current)+"/60 | anteriores: "+shadows.Count(x=>!StudyRules.Current(x))+" | "+shadowCompleted.Count+" recentes concluídos | "+shadowSkipped+" seleções omitidas por limite"+(shadowFault?" | Persistência indisponível":"")+" | retornos brutos; ND ≠ zero";
  }
  string ShadowReturn(ShadowStudy s,int h){string k=h.ToString(CultureInfo.InvariantCulture);double? v;if(!s.Raw.TryGetValue(k,out v))return "Pendente";return v.HasValue?P(v)+(s.Quality[k]=="Bruto amostral"?"":"*"):"ND";}
  object Configuration(){return new{version=ObservationResearch.CurrentEngine,build=518,mode="paper-only",time_utc=DateTime.UtcNow,session=DiagnosticsLog.Session,profile_mode=Convert.ToString(strategyMode.SelectedItem),auto_paper=autoPaper.Checked,exits=exitSwitch.Checked,exposure_usd=exposure.Value,drawdown_pct=ddLimit.Value,scanner=autoScan.Checked,research_only=researchOnly.Checked,amount=amount.Value,fee_percent=fee.Value,gas_usd=gas.Value,slippage_percent=slip.Value,take_profit_percent=autoTP.Value,stop_percent=autoSL.Value,positions_max=MaxPositions(ChosenMode()==PortfolioRules.Lab?"Conservador":ChosenMode()),profile_limits=limits,hold_minutes=durations,top_eoa_max=agentTop.Value,creator_max=agentDev.Value,daily_loss_usd=dailyLoss.Value,loss_streak_max=lossStreak.Value,trailing_pp=trailGap.Value,dynamic_exit=dynamicExit.Checked,scanner_ms=30000,monitor_ms=5000,follow_ms=15000,shadow_max_per_profile=20,shadow_deduplicated_by_version_ca_pair_experiment=true,gecko_budget_per_min=6,gecko_reserved_entry_slots=2,gecko_cache_quote_seconds=35,gecko_429_cooldown_min_seconds=60,entry_quote_max_age_sec=120,entry_quote_deviation_pct=15,holder_proof_max_age_sec=300,shadow_additional_ca_per_follow=30,shadow_min_score=20,shadow_max_initial_quote_age_seconds=60,profiles=PaperProfile.All.Select(p=>new{p.Name,p.MinLiq,p.MinVol,p.MinScore}).ToArray(),key=ReplayKey()};}
  void CaptureConfiguration(){
   if(strategyMode==null||autoPaper==null)return;string key=ReplayKey()+"|"+Convert.ToString(strategyMode.SelectedItem)+"|"+autoPaper.Checked+"|"+exitSwitch.Checked+"|"+autoScan.Checked+"|"+researchOnly.Checked;
   if(key==lastConfig)return;lastConfig=key;DiagnosticsLog.Write("configuration_changes","config_key,config_json",key,js.Serialize(Configuration()));
  }
  string Gate(bool? pass){return pass.HasValue?(pass.Value?"OK":"Bloqueado"):"ND";}
  string GateReason(string why){return why??"OK";}
  void CaptureDecision(Token t,string profile,string reason){
   if(t==null)return;var p=ActiveProfile(t);string market=GateReason(MarketPrefilter(t)),security=GateReason(SecurityGate(t)),chart=GateReason(ChartGate(t)),chain=GateReason(BscGate(t)),setup=GateReason(SetupGate(t));
   bool halt=DailyHalt(),already=PortfolioRules.Already(book,t.Address),max=book.Positions.Count>=MaxPositions(profile),low=book.Cash<(double)amount.Value;
   string sig=string.Join("|",new[]{ReplayKey(),reason,market,security,chart,chain,setup,halt.ToString(),already.ToString(),max.ToString(),low.ToString(),t.SecurityFields??"",t.RecentSecurity.ToString(),t.RecentAlt.ToString(),t.RecentChain.ToString(),t.FreshChart.ToString(),t.EffectiveTop.HasValue.ToString(),t.Dev.HasValue.ToString(),MultiEvidence.TopSource(t),GateReason(MultiEvidence.QuoteGate(t))});
   sig+="|"+StudyRules.Variant(t)+"|"+(t.VolumeRatio>=1)+"|"+(t.VolumeGrowth>0);string key=profile+"|"+ObservationResearch.Key(t),old;DateTime last;var now=DateTime.UtcNow;
   if(previousDecision.TryGetValue(key,out old)&&old==sig&&decisionTimes.TryGetValue(key,out last)&&now-last<TimeSpan.FromMinutes(5))return;
   previousDecision[key]=sig;decisionTimes[key]=now;
   if(decisionTimes.Count>6000)foreach(var gone in decisionTimes.Where(x=>now-x.Value>TimeSpan.FromHours(2)).Select(x=>x.Key).ToArray()){decisionTimes.Remove(gone);previousDecision.Remove(gone);}
   DiagnosticsLog.Write("decisions","perfil,ca,par,dex,token,config,modo,motivo_final,mercado,contrato,grafico,bsc,setup_custo,cotacao_recente,tipo_pool,contrato_critico,liq_gate,vol_gate,momentum_gate,score_gate,limite_diario,ja_operado,max_posicoes,saldo_insuficiente,cotacao_utc,preco,mc,liquidez,volume_5m,buys,sells,variacao5m,score,risco,narrativa,narrativa_classe,cobertura,honeypot,mint,blacklist,cannot_sell_all,buy_tax,sell_tax,top_eoa,creator_pct,campos_goplus,holder_alt,holder_alt_utc,contrato_recente,alt_recente,chain_recente,chart_recente,candles,estrutura,transferencias,recipients,creator_overlap,peak_block,setup,top_efetivo,fonte_top,holders_rpc_estado,holders_rpc_top,holders_rpc_bloco,contratos_nd_pct,creator_rpc,permissions_rpc,paused_rpc,proxy_rpc,cotacao_dupla,perfil_elegivel,idade_pool_min,limite_mc_min,limite_mc_max,limite_posicoes,volume_6m_relativo,crescimento_volume_pct,setup_detalhe,alternativa_shadow,fonte_grafico,honeypot_disponivel,holders_disponivel",
    profile,t.Address,t.Pair,t.Dex,t.Symbol,ReplayKey(),autoPaper.Checked?"Auto paper":"So pesquisa",reason,market,security,chart,chain,setup,Fresh(t),PoolIdentity.Kind(t),t.Blocked||t.Mint==1||t.Blacklist==1,
    Gate(t.Liquidity.HasValue?(bool?)(t.Liquidity>=p.MinLiq):null),Gate(t.Volume.HasValue?(bool?)(t.Volume>=p.MinVol):null),Gate(t.Change.HasValue&&t.Buys.HasValue&&t.Sells.HasValue?(bool?)(t.Change>0&&t.Buys>t.Sells):null),Gate(t.Opportunity>=p.MinScore),halt,already,max,low,t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Buys,t.Sells,t.Change,t.Opportunity,t.Risk,t.NarrativeScore,t.Narrative,t.DataCoverage,t.EffectiveHoney,t.Mint,t.Blacklist,t.CannotSell,t.EffectiveBuyTax,t.EffectiveSellTax,t.Top,t.Dev,t.SecurityFields,t.HolderAltTop,t.HolderAltSeen,t.RecentSecurity,t.RecentAlt,t.RecentChain,t.FreshChart,t.CandleCount,t.Structure,t.TransferEvents,t.RecentRecipients,t.CreatorOverlap,t.PeakBlockShare,Strategy(t),t.EffectiveTop,MultiEvidence.TopSource(t),t.HolderVerified==null?"ND":t.HolderVerified.State,t.HolderVerified==null?null:t.HolderVerified.Top,t.HolderVerified==null?"":t.HolderVerified.Block,t.HolderVerified==null?null:t.HolderVerified.OtherContracts,t.HolderVerified==null?null:t.HolderVerified.CreatorBalance,t.Permission==null?"ND":t.Permission.Issue,t.Permission==null?null:t.Permission.Paused,t.Permission==null?(bool?)null:t.Permission.Proxy,GateReason(MultiEvidence.QuoteGate(t)),p.Name,t.Age,limits.Profiles[p.Name].MinMC,limits.Profiles[p.Name].MaxMC,MaxPositions(profile),t.VolumeRatio,t.VolumeGrowth,StudyRules.Explanation(t),StudyRules.Variant(t),t.ChartEvidence,PublicApi.HoneyReady(false),PublicApi.HoneyReady(true));
  }
  void RecordLifecycle(IEnumerable<Token> rows){
   var now=DateTime.UtcNow;var current=rows.ToDictionary(t=>t.Address,StringComparer.OrdinalIgnoreCase);
   foreach(var p in lifecycle.ToArray())if(!current.ContainsKey(p.Key)){var t=p.Value;LogLifecycle(t,"Saiu da amostra do radar");lifecycle.Remove(p.Key);lifecycleTimes.Remove(p.Key);}
   foreach(var t in current.Values){Token previous;DateTime last;bool had=lifecycle.TryGetValue(t.Address,out previous);string status=!had?"Entrou na amostra":!ObservationResearch.SamePair(previous.Pair,previous.Dex,t)&&!string.Equals(previous.Pair,t.Pair,StringComparison.OrdinalIgnoreCase)?"Par mudou":PoolIdentity.Kind(previous)!=PoolIdentity.Kind(t)?"Tipo de pool mudou":"Atualizacao";
    if(!had||status!="Atualizacao"||!lifecycleTimes.TryGetValue(t.Address,out last)||now-last>=TimeSpan.FromSeconds(60)){LogLifecycle(t,status);lifecycleTimes[t.Address]=now;}lifecycle[t.Address]=t.Copy();}
  }
  void LogLifecycle(Token t,string status){DiagnosticsLog.Write("token_lifecycle","evento,ca,par,dex,token,tipo_pool,cotacao_utc,preco,mc,liquidez,volume_5m,idade_min,buys,sells,variacao5m,score,migracao_verificada,fonte",status,t.Address,t.Pair,t.Dex,t.Symbol,PoolIdentity.Kind(t),t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Age,t.Buys,t.Sells,t.Change,t.Opportunity,t.FreshMigration?t.Migrated:null,t.Source);}
  string ShadowPath(){return Path.Combine(folder,"shadow-v57.json");}
  void LoadShadows(){try{var saved=Recover(ShadowPath(),"Shadow",x=>{var rows=js.Deserialize<List<ShadowStudy>>(x);if(rows==null||rows.Any(a=>a==null||a.Raw==null||a.Net==null||a.Quality==null||a.HorizonQuote==null||!PublicApi.IsAddress(a.Address)||!ObservationResearch.Positive(a.Entry)))throw new Exception("Shadow invalido");return rows;});if(saved!=null)shadows.AddRange(saved.Where(x=>!x.Complete));}catch{shadowFault=true;}}
  void SaveShadows(){if(shadowFault)return;try{Atomic(ShadowPath(),js.Serialize(shadows));lastShadowSave=DateTime.UtcNow;}catch{shadowFault=true;}}
  void TryShadow(string name,Token t,string reason){
   if(shadowFault||string.IsNullOrEmpty(reason)||reason=="Ja operado neste livro"||reason.Contains("Market cap acima")||reason.Contains("idade maxima")||!PoolIdentity.Executable(t)||!ObservationResearch.MarketQuote(t)||!Fresh(t)||DateTime.UtcNow-t.Seen>TimeSpan.FromSeconds(60)||t.Opportunity<20)return;
   string experiment=reason=="Sem setup da estrategia selecionada"?StudyRules.Variant(t):"";string key=ObservationResearch.Key(t);var existing=shadows.FirstOrDefault(x=>StudyRules.Current(x)&&(x.Experiment??"")==experiment&&ObservationResearch.Key(x.Address,x.Pair,x.Dex)==key);if(existing!=null){if(existing.RelatedProfiles==null)existing.RelatedProfiles=new Dictionary<string,string>();if(!existing.RelatedProfiles.ContainsKey(name))existing.RelatedProfiles[name]=reason;return;}if(shadowCompleted.Any(x=>StudyRules.Current(x)&&(x.Experiment??"")==experiment&&ObservationResearch.Key(x.Address,x.Pair,x.Dex)==key&&DateTime.UtcNow-x.Started<TimeSpan.FromMinutes(130)))return;
   bool near=reason=="Sem setup da estrategia selecionada"||reason.StartsWith("Cotacao: aguardando fonte")||reason.StartsWith("Candles adiados")||reason=="Aguardando evidencias BSC";
   int current=shadows.Count(StudyRules.Current),byProfile=shadows.Count(x=>StudyRules.Current(x)&&x.Profile==name);
   int per=name==PortfolioRules.Shared?60:20;
   if(current>=(near?60:48)||byProfile>=(near?per:per*4/5)){shadowSkipped++;return;}
   var a=ShadowStudy.Start(name,t,reason,ReplayKey(),(double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value,DateTime.UtcNow);
   a.Experiment=experiment;
   a.RelatedProfiles[name]=reason;if(t.Blocked||t.EffectiveHoney!=0||t.CannotSell!=0)a.Qty=null;shadows.Add(a);LogShadow(a,"Inicio hipotetico"); 
  }
  string[] ShadowIds(DateTime now){
   if(shadowFault)return new string[0];var ids=shadows.Where(a=>!a.Complete&&now<=a.Started.AddMinutes(125)&&now>=a.RetryAt&&now-a.LastAttempt>=TimeSpan.FromSeconds(30)).GroupBy(a=>a.Address,StringComparer.OrdinalIgnoreCase).OrderBy(g=>g.Min(a=>a.LastAttempt)).Take(30).Select(g=>g.Key).ToArray();
   var set=new HashSet<string>(ids,StringComparer.OrdinalIgnoreCase);foreach(var a in shadows.Where(a=>set.Contains(a.Address)))a.LastAttempt=now;return ids;
  }
  void AdvanceShadows(Dictionary<string,Token> exact,HashSet<string> requested,DateTime now){
   if(shadowFault)return;bool changed=false;
   foreach(var a in shadows.ToArray()){
    Token t;exact.TryGetValue(ObservationResearch.Key(a.Address,a.Pair,a.Dex),out t);
    if(requested.Contains(a.Address)&&t==null&&now>=a.RetryAt){a.MissingStreak++;a.RetryAt=now.AddSeconds(Math.Min(180,15*Math.Pow(2,Math.Min(4,a.MissingStreak))));if(now-a.LastQuote>TimeSpan.FromSeconds(90))a.Gap=true;changed=true;DiagnosticsLog.Write("shadow_gaps","id,perfil,ca,par,motivo",a.Id,a.Profile,a.Address,a.Pair,"Cotacao exata ausente; recuo progressivo");}
    else if(t!=null&&a.MissingStreak>0){a.MissingStreak=0;a.RetryAt=DateTime.MinValue;changed=true;DiagnosticsLog.Write("shadow_pair_recovery","id,perfil,ca,par,resultado",a.Id,a.Profile,a.Address,a.Pair,"Cotacao recuperada");}
    if(a.Apply(t,now)){changed=true;LogShadow(a,a.Complete?"Concluido":"Amostra / horizonte");}
    if(a.Complete){shadows.Remove(a);shadowCompleted.Add(a);if(shadowCompleted.Count>250)shadowCompleted.RemoveAt(0);}
   }
   if(changed||now-lastShadowSave>TimeSpan.FromMinutes(1))SaveShadows();
  }
  static readonly string ShadowHeader="id,perfil,evento,ca,par,dex,token,motivo,config,inicio_utc,preco_inicial,liquidez_inicial,valor_hipotetico,gas,fee,slippage,tp,sl,buy_tax,sell_tax,qtd_estimada,ultima_cotacao_utc,amostras,lacunas,extremo,retorno_bruto_ultimo,retorno_liquido_estimado_ultimo,maior_bruto_amostral,menor_bruto_amostral,primeiro_gatilho_observado,completo,bruto_5m,liquido_5m,qualidade_5m,utc_5m,bruto_15m,liquido_15m,qualidade_15m,utc_15m,bruto_30m,liquido_30m,qualidade_30m,utc_30m,bruto_60m,liquido_60m,qualidade_60m,utc_60m,bruto_120m,liquido_120m,qualidade_120m,utc_120m,perfis_e_motivos,versao,experimento";
  static object[] ShadowValues(ShadowStudy a,string status){
   var values=new List<object>{a.Id,a.Profile,status,a.Address,a.Pair,a.Dex,a.Symbol,a.Reason,a.Config,a.Started,a.Entry,a.EntryLiq,a.Amount,a.Gas,a.Fee,a.Slip,a.TP,a.SL,a.BuyTax,a.SellTax,a.Qty,a.LastQuote,a.Samples,a.Gap,a.Extreme,a.LastRaw,a.LastNet,a.MaxRaw,a.MinRaw,a.Barrier,a.Complete};
   foreach(var h in ShadowStudy.Horizons){string k=h.ToString(CultureInfo.InvariantCulture);double? raw,net;string quality;DateTime stamp;a.Raw.TryGetValue(k,out raw);a.Net.TryGetValue(k,out net);a.Quality.TryGetValue(k,out quality);a.HorizonQuote.TryGetValue(k,out stamp);values.AddRange(new object[]{raw,net,quality??"Pendente",stamp});}values.Add(a.RelatedProfiles==null?"":string.Join(" | ",a.RelatedProfiles.Select(x=>x.Key+": "+x.Value)));values.Add(StudyRules.Version(a));values.Add(a.Experiment??"");return values.ToArray();
  }
  void LogShadow(ShadowStudy a,string status){DiagnosticsLog.Write("shadow_trades",ShadowHeader,ShadowValues(a,status));}
  void HealthHeartbeat(string kind){
   if(autoPaper==null)return;var now=DateTime.UtcNow;CaptureConfiguration();double? cpu=null;long memory=0;try{using(var p=Process.GetCurrentProcess()){var total=p.TotalProcessorTime;memory=p.WorkingSet64;if(priorCpuTime!=DateTime.MinValue&&now>priorCpuTime)cpu=100*(total-priorCpu).TotalMilliseconds/((now-priorCpuTime).TotalMilliseconds*Environment.ProcessorCount);priorCpu=total;priorCpuTime=now;}}catch{}
   DiagnosticsLog.Write("system_health","evento,uptime_s,heartbeat_gap_s,ciclos,scanner_ativo,paper_ativo,pesquisa,scanner_ocupado,monitor_ocupado,follow_ocupado,ultimo_scan_utc,duracao_ciclo_s,scan_falhou,ultimo_monitor_utc,falhas_monitor,audits_ok,audits_fail,observacoes_follow,follow_fail,tokens,watch,ordens,shadow_ativos,shadow_omitidos,shadow_fault,storage_fault,cpu_pct,ram_bytes,logs_omitidos,logs_status",kind,(now-sessionStarted).TotalSeconds,previousHeartbeat==DateTime.MinValue?(double?)null:(now-previousHeartbeat).TotalSeconds,completedCycles,autoScan.Checked,autoPaper.Checked,researchOnly.Checked,scanRunning,monitoring,following,lastSuccessfulCycle,cycleStarted==DateTime.MinValue?(double?)null:(now-cycleStarted).TotalSeconds,scanFailed,lastMonitor,monitorFailures,lastAuditOk,lastAuditFailures,lastFollowCount,lastFollowFailures,tokens.Count,watches.Count,queues.Count,shadows.Count,shadowSkipped,shadowFault,storageFault,cpu,memory,DiagnosticsLog.Dropped,DiagnosticsLog.State);
   previousHeartbeat=now;DiagnosticsLog.Flush();if(!closing&&tabs.SelectedTab==diagnosticsPage)RenderDiagnostics();
  }
  async Task ExportDiagnostics(){
   if(exporting)return;string path;using(var d=new SaveFileDialog{Filter="ZIP|*.zip",FileName="bnb-diagnostico-518-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".zip"}){if(d.ShowDialog()!=DialogResult.OK)return;path=d.FileName;}
   exporting=true;exportDiagnosticButton.Enabled=false;string tmpRoot=Path.Combine(Path.GetTempPath(),"bnb-diagnostic-"+Guid.NewGuid().ToString("N")),stage=Path.Combine(tmpRoot,"snapshot"),tempZip=path+".tmp-"+Guid.NewGuid().ToString("N")+".zip";
   try{
    CaptureConfiguration();HealthHeartbeat("Exportacao");Directory.CreateDirectory(stage);DiagnosticsLog.Snapshot(Path.Combine(stage,"sessoes"));
    File.WriteAllText(Path.Combine(stage,"estudos.json"),js.Serialize(studies));File.WriteAllText(Path.Combine(stage,"validacao.txt"),StudyText());WriteObservations(Path.Combine(stage,"observacoes.csv"));WriteAllTrades(Path.Combine(stage,"operacoes.csv"),true);WriteSummary(Path.Combine(stage,"resumo.csv"));WriteMcap(Path.Combine(stage,"faixas_mc.csv"));
    File.WriteAllText(Path.Combine(stage,"configuration.json"),js.Serialize(Configuration()),new UTF8Encoding(false));
    using(var w=new StreamWriter(Path.Combine(stage,"shadow_state.csv"),false,new UTF8Encoding(true))){w.WriteLine(ShadowHeader);foreach(var a in shadows.Concat(shadowCompleted))w.WriteLine(string.Join(",",ShadowValues(a,a.Complete?"Concluido":"Ativo").Select(DiagnosticsLog.Cell)));}
    File.WriteAllText(Path.Combine(stage,"LEIA-ME.txt"),"BNB Intelligence V7.3 build 518 | paper only\r\nExportacao UTC: "+D(DateTime.UtcNow)+"\r\nSessao atual: "+DiagnosticsLog.Session+"\r\nEstado logs: "+DiagnosticsLog.State+"\r\nShadow persistencia: "+(shadowFault?"Falha":"OK")+"\r\n\r\nSessoes/ contém logs estruturados por sessão; partes numeradas são continuação. Observações, operações e resumo incluem histórico completo; tese manual omitida neste ZIP. Não inclui arquivos de carteira, credenciais, headers, respostas brutas, dados do Brave ou a chave de assinatura. IDs são contratos/pools públicos.\r\nDecisions: motivo efetivo + gates independentes sobre dados disponíveis (não implica que todos tenham sido consultados). Registra mudança de estado e refresco de 5 minutos, não toda avaliação. ND não é zero.\r\nAPI health mede transporte/parse; api_semantic registra lacunas conhecidas. Cotação UTC é hora de consulta, não timestamp de negócio.\r\nShadow: amostra priorizada pelo score, >=20, apenas pools com preço/liquidez; máximo 20 candidatos por perfil/60 ativos; novos estudos deduplicados por CA/par, motivos de outros perfis no CSV; estudos V5.7 mantidos; 30 CAs adicionais no follow; não representa todas as rejeições. Cada linha é snapshot, deduplique pelo id. Taxas congeladas na entrada quando verificadas; retorno líquido é cenário aproximado, sem prova de venda. Extremos não validados e atividade ausente não geram estimativa líquida nem gatilho. Gatilhos são primeiro observados, não garantem ordem intra-amostra; lacuna >90s torna sequência indeterminada. Máximos/mínimos são apenas das amostras utilizáveis.\r\nLimite de logs 1 GiB total, sem apagar silenciosamente; falhas/omissões visíveis em Diagnósticos. Logs V5.7 preservados; novos registros adicionam evidências RPC. Consultas somente leitura; amostras de holders nao comprovam seguranca integral. V7.3: carteiras separadas, faixa MC de entrada (legado ND), idade do pool, cache com timestamp original, reserva e recuo GeckoTerminal, fallback Shadow por par exato (ND sem substituicao).\r\n",new UTF8Encoding(true));
    await Task.Run(()=>DiagnosticZip.Create(stage,tempZip));if(File.Exists(path))File.Replace(tempZip,path,null);else File.Move(tempZip,path);
    if(!closing)MessageBox.Show(this,"ZIP salvo. Inclui os três CSVs históricos, logs V7.3 e configurações sem credenciais.","Diagnóstico completo",MessageBoxButtons.OK,MessageBoxIcon.Information);
   }catch(Exception e){if(!closing)MessageBox.Show(this,"Não foi possível concluir o ZIP: "+e.GetType().Name+". Verifique espaço livre e permissões.","Exportação",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{try{if(Directory.Exists(tmpRoot))Directory.Delete(tmpRoot,true);if(File.Exists(tempZip))File.Delete(tempZip);}catch{}exporting=false;if(!closing)exportDiagnosticButton.Enabled=true;}
  }

  void RenderBook(){if(positions==null||history==null||cash==null)return;positions.Rows.Clear();double eq=book.Cash;bool complete=true;foreach(var p in book.Positions){Token t=PositionQuote(p);double? value=null;if(Timely(t,15)&&Priced(t)){value=NetSell(p,t,1);eq+=value.Value;}else complete=false;int r=positions.Rows.Add(p.Symbol,USD(p.Cost),USD(value),P(value.HasValue?(double?)((value.Value/p.Cost-1)*100):null),p.Thesis);positions.Rows[r].Tag=p;}history.Rows.Clear();foreach(var x in book.History.AsEnumerable().Reverse().Take(500))history.Rows.Add(x.Time.ToString("g"),x.Symbol,x.Side,USD(x.Amount),USD(x.Pnl),x.Thesis);cash.Text=books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key+" | Caixa "+USD(book.Cash)+"  |  Patrimonio "+(complete?USD(eq):"cotacao ausente")+"  |  PnL realizado "+USD(book.History.Sum(x=>x.Pnl??0))+"  |  PnL aberto "+(complete?USD(eq-book.Cash-book.Positions.Sum(p=>p.Cost)):"ND");UpdateMetrics();RenderResearch();}
  static string Csv(string s){s=s??"";if(Regex.IsMatch(s,@"^[=+@-]"))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
  void Export(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-paper.csv"})if(d.ShowDialog()==DialogResult.OK){File.WriteAllLines(d.FileName,new[]{"data,token,lado,valor_usd,pnl_usd,tese"}.Concat(book.History.Select(x=>string.Join(",",new[]{Csv(x.Time.ToString("o")),Csv(x.Symbol),Csv(x.Side),x.Amount.ToString(CultureInfo.InvariantCulture),x.Pnl.HasValue?x.Pnl.Value.ToString(CultureInfo.InvariantCulture):"",Csv(x.Thesis)}))),new UTF8Encoding(true));}}
 }
 public class DeskSettings{
  public string Mode;public decimal[] Values; public bool Dynamic,Audit,Exits,Scan;
 }
 public partial class MainForm{
  CheckBox exitSwitch;
  NumericUpDown exposure,ddLimit;bool deskReady;
  static bool Timely(Token t,int seconds){return t!=null&&t.Price>0&&t.Seen<=DateTime.UtcNow&&DateTime.UtcNow-t.Seen<=TimeSpan.FromSeconds(seconds);}
  NumericUpDown[] Inputs(){return new[]{amount,gas,fee,slip,autoTP,autoSL,dailyLoss,lossStreak,trailGap,agentTop,agentDev,exposure,ddLimit};}
  string SettingsFile(){return Path.Combine(folder,"desk-7.json");}
  void RestoreDesk(){
   try{
    var fields=Inputs();
    var d=Recover(SettingsFile(),"Preferencias",text=>{var x=js.Deserialize<DeskSettings>(text);
     if(x==null||x.Values==null||x.Values.Length!=fields.Length||!strategyMode.Items.Contains(x.Mode)||fields.Where((f,i)=>x.Values[i]<f.Minimum||x.Values[i]>f.Maximum||decimal.Round(x.Values[i],f.DecimalPlaces)!=x.Values[i]).Any())throw new Exception("Parâmetros inválidos");return x;});
    if(d!=null){
     for(int i=0;i<fields.Length;i++)fields[i].Value=d.Values[i];
     strategyMode.SelectedItem=d.Mode;dynamicExit.Checked=d.Dynamic;researchOnly.Checked=d.Audit;autoScan.Checked=d.Scan;exitSwitch.Checked=d.Exits;
    }
    autoPaper.Checked=false;deskReady=true;
    foreach(var input in fields)input.ValueChanged+=delegate{if(autoPaper.Checked)autoPaper.Checked=false;SaveDesk();};
    foreach(var box in new[]{autoScan,exitSwitch,researchOnly,dynamicExit})box.CheckedChanged+=delegate{SaveDesk();};
    strategyMode.SelectedIndexChanged+=delegate{SaveDesk();};
    if(books.Values.Any(b=>b.Positions.Count>0))Log("Posições recuperadas. Compras pausadas. Monitor de saídas "+(exitSwitch.Checked?"ligado":"desligado"));
   }catch(Exception e){storageFault=true;storageIssue="Configuração preservada, simulação bloqueada. "+e.Message;}
  }
  void SaveDesk(){if(!deskReady||storageFault)return;
   try{Atomic(SettingsFile(),js.Serialize(new DeskSettings{Mode=Convert.ToString(strategyMode.SelectedItem),Values=Inputs().Select(x=>x.Value).ToArray(),Dynamic=dynamicExit.Checked,Scan=autoScan.Checked,Audit=researchOnly.Checked,Exits=exitSwitch.Checked}));CaptureConfiguration();}
   catch(Exception e){storageIssue="Erro ao salvar preferências. "+e.Message;deskReady=false;autoPaper.Checked=false;Log(storageIssue);MessageBox.Show(storageIssue);}
  }
  double OpenLoss(){return book.Positions.Sum(p=>Math.Min(0,(MarkValue(p)??0)-p.Cost));}
  string RiskStop(){
   double value=book.Cash,cost=0;foreach(var p in book.Positions){var mark=MarkValue(p);if(!mark.HasValue)return "Risco desconhecido • posição sem cotação recente";value+=mark.Value;cost+=Math.Max(p.Cost,mark.Value);}
   string issue=BookIssue(book,InitialCash(BookName()));if(issue!=null)return "Divergência no livro virtual • "+issue;if(DailyHalt())return "Limite diário ou sequência de perdas";
   if(cost+(double)amount.Value>(double)exposure.Value)return "Limite de exposição por carteira";
   double peak=Math.Max(book.HighWater,book.Cash+book.Positions.Sum(p=>p.Cost));
   if(peak>0&&(1-value/peak)*100>=(double)ddLimit.Value)return "Drawdown máximo";
   return null;
  }
  void ConfigureDesk(){
   using(var f=new Form{Text="Risco • simulação",StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=TextColor,ClientSize=new Size(515,380),Font=Font}){
    var cap=N(exposure.Value,1000000,.01m);var dd=N(ddLimit.Value,100,1);
    var info=R();info.Text="Limites por carteira virtual. Exposição considera o maior entre custo restante e valor estimado de saída. Uma posição sem preço válido bloqueia entradas. Perda diária soma o realizado e perdas abertas. Drawdown usa o pico de patrimônio registrado. Limites bloqueiam entradas e não garantem preço de saída.\n\n"+StressText();
    f.Controls.Add(info);f.Controls.Add(Flow(B("Salvar e pausar compras",delegate{autoPaper.Checked=false;exposure.Value=cap.Value;ddLimit.Value=dd.Value;SaveDesk();f.Close();},true)));
    f.Controls.Add(Flow(L("Exposição US$"),cap,L("Drawdown %"),dd));f.ShowDialog(this);
   }
  }
  string StressText(){
   double a=(double)amount.Value,g=(double)gas.Value,f=(double)fee.Value,d=(double)slip.Value;
   var t=FocusedToken()??selected;
   if(t==null||!(t.Liquidity>0)||!t.EffectiveBuyTax.HasValue||!t.EffectiveSellTax.HasValue)return "Cenários ND. Selecione um token com liquidez e taxas verificadas.";
   var s=new StringBuilder("Choques hipotéticos em "+t.Symbol+" • entrada "+USD(a)+"\nResultado líquido se a saída ocorrer após o choque\n");
   foreach(var c in ResearchTests.Shocks(a,g,f,d,t))s.AppendLine(c);
   return s.ToString();
  }
 }
 public static partial class ResearchTests{
  public static IEnumerable<string> Shocks(double a,double g,double f,double d,Token t){
   var labels=new[]{"Preço estável","Gas triplo","Atraso e queda de 10%","MEV hipotético +3 pp de desvio","Retirada de 95% da liquidez","Sem saída • perda potencial","Falha antes da compra • gas"};
   for(int i=0;i<labels.Length;i++){double gas=i==1?3*g:g,slip=Math.Min(99,d+(i==3?3:0));
    double net=PaperMath.Buy(a,gas,f,slip,t.EffectiveBuyTax,t.Liquidity);
    double gross=net*(i==2?.9:1);
    double exit=PaperMath.Sell(gross,gas,f,slip,t.EffectiveSellTax,t.Liquidity*(i==4?.05:1),i==5);
    yield return labels[i]+"    "+(i==6?-gas:exit-a).ToString("+0.000;-0.000;0.000",CultureInfo.InvariantCulture)+" USD";
   }
  }
 }

 public class LinkRow {public string Wallet,Block,Tx,Origin;}
 public class NetworkRow {public string Chain,Address,Pair,Symbol,Dex;public double Price;public double? Liquidity,Volume,Change;public DateTime Seen;}
 public static partial class PublicApi{
  static List<LinkRow> ReadLinks(IEnumerable<object> rows,string origin){
   return rows.Where(o=>IsAddress(Recipient(o))).Take(500).Select(o=>new LinkRow{Wallet=Recipient(o),Block=S(o,"blockNumber"),Tx=S(o,"transactionHash"),Origin=origin}).ToList();
  }
  public static List<NetworkRow> Explore(string query){
   var data=Get("https://api.dexscreener.com/latest/dex/search?q="+Uri.EscapeDataString(query));
   var markets=new[]{"bsc","base","ethereum","solana"};
   return A(V(data,"pairs")).Where(o=>markets.Contains(S(o,"chainId"))&&N(o,"priceUsd")>0).Select(o=>new NetworkRow{Chain=S(o,"chainId"),Pair=S(o,"pairAddress"),Address=S(V(o,"baseToken"),"address"),Symbol=S(V(o,"baseToken"),"symbol"),Dex=S(o,"dexId"),Price=N(o,"priceUsd").Value,Liquidity=N(V(o,"liquidity"),"usd"),Change=N(V(o,"priceChange"),"m5"),Volume=N(V(o,"volume"),"m5"),Seen=DateTime.UtcNow}).Where(q=>q.Address.Length>0&&q.Pair.Length>0).Take(30).ToList();
  }
  public static string Social(string query){
   var bearer=Environment.GetEnvironmentVariable("BNB_X_BEARER");
   if(string.IsNullOrWhiteSpace(bearer))return "X desligado. Defina BNB_X_BEARER no Windows e reinicie para usar sua própria API. Alternativa gratuita: cole textos públicos no campo local.";
   var req=(HttpWebRequest)WebRequest.Create("https://api.x.com/2/tweets/search/recent?max_results=25&tweet.fields=created_at,author_id&query="+Uri.EscapeDataString(query));
   req.AllowAutoRedirect=false;req.Timeout=9000;req.ReadWriteTimeout=9000;req.Headers[HttpRequestHeader.Authorization]="Bearer "+bearer;
   using(var resp=req.GetResponse())using(var reader=new StreamReader(resp.GetResponseStream())){
    var rows=A(V(Serializer().DeserializeObject(reader.ReadToEnd()),"data"));
    if(rows.Count==0)return "Sem publicações retornadas.";
    var sample=rows.Select(o=>S(o,"text")).ToArray();var now=DateTime.UtcNow;
    var times=rows.Select(o=>{DateTime dt;return DateTime.TryParse(S(o,"created_at"),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out dt)?dt:DateTime.MinValue;}).ToArray();
    return "X • amostra de até 25 resultados. Autores distintos "+rows.Select(o=>S(o,"author_id")).Distinct().Count()+". Últimos 5 min "+times.Count(x=>x>now.AddMinutes(-5))+" / 5 min anteriores "+times.Count(x=>x>now.AddMinutes(-10)&&x<=now.AddMinutes(-5))+". Amostra truncada.\n"+ResearchTests.TextStats(sample);
   }
  }
 }
 public class SignalSet{
  public double? Vwap,High,Low,VolRatio,Trend5;
  public List<string> Names=new List<string>();public List<string> Alerts=new List<string>();
 }
 public static partial class ResearchTests{
  public static string TextStats(IEnumerable<string> sample){
   var lines=sample.Where(x=>!string.IsNullOrWhiteSpace(x)).Take(500).Select(x=>Regex.Replace(x.ToLowerInvariant(),@"https?://\S+|@\w+|\s+"," ").Trim()).Where(x=>x.Length>0).ToArray();
   var terms=lines.SelectMany(x=>Regex.Matches(x,@"[\u4e00-\u9fff]{2,12}|[a-z0-9á-ú]{3,24}").Cast<Match>().Select(m=>m.Value).Distinct()).Where(x=>!(" the for com que and this you para uma from ").Contains(" "+x+" ")).GroupBy(x=>x).OrderByDescending(g=>g.Count()).Take(12);
   return "Textos "+lines.Length+" • repetidos após normalização "+(lines.Length-lines.Distinct().Count())+"\nTermos por texto • "+string.Join("   ",terms.Select(g=>g.Key+" ×"+g.Count()))+"\nFrequência não confirma interesse orgânico ou autoria.";
  }
  public static SignalSet Analyze(Token t,double? previousLiquidity,bool watched){
   var s=new SignalSet();var a=t.FreshChart?t.Bars:null;
   if(a!=null&&a.Length>=12&&a.Skip(1).Select((v,i)=>v.Time-a[i].Time).All(x=>x==60)){
    var z=a.Last();var p=a[a.Length-2];var prev=a.Skip(a.Length-12).Take(10).ToArray();
    double h=prev.Max(x=>x.High),l=prev.Min(x=>x.Low),vol=a.Sum(x=>x.Volume),mean=prev.Average(x=>x.Volume);
    s.High=h;s.Low=l;if(vol>0)s.Vwap=a.Sum(x=>x.Volume*(x.High+x.Low+x.Close)/3)/vol;
    if(mean>0)s.VolRatio=z.Volume/mean;
    s.Trend5=100*(z.Close/a[a.Length-6].Close-1);
    if(z.Close>Math.Max(h,p.High)&&s.VolRatio>=1.5)s.Names.Add("Breakout");
    if(p.Close>h&&z.Low<=h*1.01&&z.Close>=h)s.Names.Add("Reteste");
    if(s.Trend5>0&&z.Close<p.Close&&z.Close>=s.Vwap)s.Names.Add("Pullback");
    if(p.Low<l&&z.Close>l&&z.Close>p.High)s.Names.Add("Reversão");
    if(prev.Last().Close>prev.First().Close*1.08&&p.Close<h*.97&&z.Close>h)s.Names.Add("Segunda onda");
    if(s.VolRatio>=2)s.Names.Add("Pico de volume");
    if(t.Age>=1440&&s.VolRatio>=3&&s.Trend5>5)s.Names.Add("Revival");
    if(z.High>h&&z.Close<h)s.Alerts.Add("Falso rompimento possível");
    if(z.Close>p.Close&&z.Volume<p.Volume*.65)s.Alerts.Add("Preço sobe com redução de volume");
    if(z.Low<l&&z.Close>l&&s.VolRatio>1.5)s.Alerts.Add("Recuperação após perda do suporte");
    if(s.Trend5>=25)s.Alerts.Add("Aceleração em 5 min");
    if(z.High-z.Close>(z.High-z.Low)*.6&&s.VolRatio>2)s.Alerts.Add("Rejeição com volume elevado");
   }
   if(watched)s.Names.Add("Carteiras observadas");
   if(t.ManualSource==null&&t.NarrativeScore>=65&&t.VolumeGrowth>0)s.Names.Add("Narrativa");
   if(t.FreshMigration&&t.Migrated==true)s.Names.Add("Migração");
   if(previousLiquidity>0&&t.Liquidity>=previousLiquidity*1.15)s.Names.Add("Liquidez crescente");
   return s;
  }
 }
 public class StudyPoint{
  public string CA,Pair,Dex,Source,Symbol,Config,Tags,Creator,Profile,Blocker;
  public string[] Wallets;public DateTime Time,End;public double Px,Size,Gas,Fee,Slip;public double? Liq,MC,Age,Top,Qty,Tax,Raw,Net,Stress;
  public bool Done;public string State;
  public void Observe(Token t,DateTime now){
   if(Done||now<Time.AddMinutes(30))return;
   if(now>Time.AddMinutes(32)){Done=true;State="Sem preço confirmado na janela";return;}
   if(t==null||t.Address!=CA||t.Source!=Source||!ObservationResearch.SamePair(Pair,Dex,t)||!ObservationResearch.MarketQuote(t)||t.Seen<Time.AddMinutes(30)||now-t.Seen>TimeSpan.FromSeconds(30)||t.Seen>now||!(t.Volume>0)||!(t.Buys+t.Sells>0))return;
   double ratio=t.Price.Value/Px;if(ratio>=10||ratio<=.01){State="Extremo aguardando validação";return;}
   Done=true;End=t.Seen;Raw=(ratio-1)*100;State="Somente bruto";
   if(!(Qty>0)||!(t.Liquidity>0)||!Tax.HasValue)return;
   double gross=t.Price.Value*Qty.Value;
   Net=PaperMath.Sell(gross,Gas,Fee,Slip,Tax,t.Liquidity,false)-Size;
   Stress=PaperMath.Sell(gross*.97,Gas*3,Fee,Math.Min(99,Slip+2),Tax,t.Liquidity*.5,false)-Size;
   State="Estimativa com taxas de entrada congeladas";
  }
 }

 public partial class MainForm{
  List<StudyPoint> studies=new List<StudyPoint>();bool studiesFault;string studyFile{get{return Path.Combine(folder,"signals7.json");}}
  Dictionary<string,double?> previousDepth=new Dictionary<string,double?>();
  HashSet<string> watchList=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  void LoadStudies(){
   try{var saved=Recover(studyFile,"Pesquisa Pro",text=>{var loaded=js.Deserialize<List<StudyPoint>>(text);if(loaded==null||loaded.Any(x=>x==null||!PublicApi.IsAddress(x.CA)||x.Wallets==null||x.Tags==null||x.Px<=0))throw new Exception("Estudos invalidos");return loaded;});if(saved!=null)studies=saved;
    if(File.Exists(Path.Combine(folder,"watch7.txt")))watchList=new HashSet<string>(File.ReadAllLines(Path.Combine(folder,"watch7.txt")).Where(PublicApi.IsAddress),StringComparer.OrdinalIgnoreCase);
   }catch{studiesFault=true;Log("Pesquisa Pro indisponível. Arquivos locais preservados.");}
  }
  void StoreStudies(){if(studiesFault)return;try{Atomic(studyFile,js.Serialize(studies));}catch{studiesFault=true;Log("Falha ao persistir pesquisa. Novas coletas suspensas.");}}
  static string[] Wallets(Token t){return t.RecentChain&&t.Links!=null?t.Links.Where(v=>v.Origin=="Pool").Select(v=>v.Wallet).Distinct().Take(20).ToArray():new string[0];}
  void StudyTick(){
   if(studiesFault||storageFault||!autoScan.Checked)return;
   var now=DateTime.UtcNow;var next=new Dictionary<string,double?>();bool change=false;
   var busyKeys=new HashSet<string>(studies.Where(p=>now-p.Time<TimeSpan.FromMinutes(32)).Select(p=>ObservationResearch.Key(p.CA,p.Pair,p.Dex)));
   int room=120-studies.Count(p=>!p.Done);
   foreach(var t in tokens.Values.Where(t=>Timely(t,45)&&ObservationResearch.MarketQuote(t)&&PoolIdentity.Executable(t)).OrderByDescending(t=>t.Opportunity)){
    string k=ObservationResearch.Key(t);next[k]=t.Liquidity;if(room<=0||busyKeys.Contains(k))continue;
    double? last;previousDepth.TryGetValue(k,out last);var wallets=Wallets(t);
    var signals=ResearchTests.Analyze(t,last,wallets.Any(w=>watchList.Contains(w)));
    if(signals.Names.Count==0&&wallets.Length==0)continue;
    var point=new StudyPoint{CA=t.Address,Pair=t.Pair,Dex=t.Dex,Source=t.Source,Symbol=t.Symbol,Creator=t.Creator,Time=now,Px=t.Price.Value,Liq=t.Liquidity,Age=t.Age,Top=t.RecentSecurity?t.EffectiveTop:null,MC=t.MC,Wallets=wallets,Tags=string.Join("|",signals.Names),Config=ReplayKey(),Profile=ChosenMode(),Size=(double)amount.Value,Fee=(double)fee.Value,Slip=(double)slip.Value,Gas=(double)gas.Value,Tax=t.EffectiveSellTax,Blocker=SecurityGate(t)??"Sem bloqueio de contrato",State="Pendente"};
    if(t.RecentSecurity&&t.EffectiveHoney==0&&t.CannotSell==0&&!t.Blocked&&t.EffectiveBuyTax>=0&&t.EffectiveBuyTax<100&&point.Tax>=0&&point.Tax<100&&point.Liq>0)point.Qty=NetBuy(t,point.Size)/point.Px;
    studies.Add(point);room--;change=true;
    DiagnosticsLog.Write("signal_study","ca,par,config,hipoteses,velas,alertas,carteiras,criador",point.CA,point.Pair,point.Config,point.Tags,t.CandleCount,string.Join(" | ",signals.Alerts),string.Join(" ",wallets),t.Creator);
   }
   previousDepth=next;if(change){if(studies.Count>3500)studies=studies.Skip(studies.Count-3500).ToList();StoreStudies();}
   if(tabs.SelectedTab==studio)RefreshStudio();
  }
  void FinishStudies(Dictionary<string,Token> exact){
   if(studiesFault)return;bool change=false;var now=DateTime.UtcNow;
   foreach(var x in studies.Where(x=>!x.Done)){Token t;exact.TryGetValue(ObservationResearch.Key(x.CA,x.Pair,x.Dex),out t);x.Observe(t,now);
    if(x.Done){change=true;DiagnosticsLog.Write("signal_outcomes","ca,par,inicio,config,hipoteses,bruto_pct,liquido_usd,stress_usd,qualidade",x.CA,x.Pair,x.Time,x.Config,x.Tags,x.Raw,x.Net,x.Stress,x.State);}}
   if(change)StoreStudies();
  }
  string StatsLine(IEnumerable<double> data){
   var a=data.ToArray();if(a.Length==0)return "ND";
   return a.Length+" obs.   "+P(100.0*a.Count(x=>x>0)/a.Length)+" positivas   média "+USD(a.Average())+"   PF "+PaperMath.Factor(a);
  }
  string StudyText(){
   var b=new StringBuilder();if(studiesFault)b.AppendLine("Falha de arquivo • coleta suspensa");
   var data=studies.Where(x=>x.Config==ReplayKey()&&x.Profile==ChosenMode()).OrderBy(x=>x.Time).ToArray();
   b.AppendLine("OBSERVAÇÕES DE 30 MIN   /   "+ChosenMode()+"   •   parâmetros atuais   •   "+data.Length+" registros");
   b.AppendLine("Resultados hipotéticos por sinal. Pode haver sobreposição. Taxas congeladas. Não somar como PnL.");
   b.AppendLine("Pendentes "+data.Count(x=>!x.Done)+"   •   concluídas sem líquido "+data.Count(x=>x.Done&&!x.Net.HasValue)+"   •   com líquido "+data.Count(x=>x.Net.HasValue));
   var valid=data.Where(x=>x.Net.HasValue).ToArray();
   foreach(var name in new[]{"Breakout","Reteste","Pullback","Carteiras observadas","Narrativa","Migração","Reversão","Segunda onda","Pico de volume","Liquidez crescente","Revival"}){
    var matches=data.Where(x=>x.Tags.Split('|').Contains(name)).ToArray();var a=matches.Where(x=>x.Net.HasValue).ToArray();
    b.AppendLine(name.PadRight(23)+StatsLine(a.Select(x=>x.Net.Value))+"    / "+matches.Length+" sinais");
   }
   b.AppendLine("\nSEGMENTOS   /   média líquida em USD por observação válida • inclui bloqueadas");
   foreach(var by in new Func<StudyPoint,string>[]{
     x=>"MC "+(!x.MC.HasValue?"ND":x.MC<50000?"<50k":x.MC<250000?"50–250k":"≥250k"),
     x=>"Pool "+(!x.Age.HasValue?"ND":x.Age<60?"<1h":x.Age<1440?"1–24h":"≥1d"),
     x=>"Hora UTC "+(x.Time.Hour/4*4)+"–"+(x.Time.Hour/4*4+4),
     x=>"Top EOA "+(!x.Top.HasValue?"ND":x.Top<25?"<25%":x.Top<45?"25–45%":"≥45%"),
     x=>x.Blocker??"ND"}){
     foreach(var g in valid.GroupBy(by).OrderByDescending(g=>g.Count()).Take(10))b.AppendLine(g.Key+"   •   "+StatsLine(g.Select(x=>x.Net.Value)));
   }
   b.AppendLine("\nPAPER   /   fechamentos V7 • por carteira • corte cronológico exploratório");
   foreach(var key in ActiveBookNames()){
    var wallet=books[key];var a=wallet.History.Where(v=>v.Engine==ObservationResearch.CurrentEngine&&v.OutcomePnl.HasValue).OrderBy(v=>v.Time).ToArray();
    int cut=a.Length*7/10;
    b.AppendLine("Conciliação da carteira "+(BookIssue(wallet,InitialCash(key))??"OK")+"  •  "+key+"   "+a.Length+" / 300 • dias com fechamento "+a.Select(v=>v.Time.Date).Distinct().Count()+" / 30 • drawdown da série salva (inclui legado) "+(wallet.Equity.Count<2?"ND":P(PaperMath.Drawdown(wallet.Equity.Select(q=>q.Value)))));
    b.AppendLine("Inicial 70%   "+StatsLine(a.Take(cut).Select(v=>v.OutcomePnl.Value))+"\nFinal 30%     "+StatsLine(a.Skip(cut).Select(v=>v.OutcomePnl.Value)));
    var profitable=a.Where(x=>x.OutcomePnl>0&&x.MinutesHeld.HasValue).ToArray();
    if(profitable.Length>0)b.AppendLine("Tempo médio até fechar com lucro (min) "+profitable.Average(x=>x.MinutesHeld.Value).ToString("F1"));
    foreach(var strat in a.Where(x=>!string.IsNullOrEmpty(x.Strategy)).GroupBy(x=>x.Strategy)){
     var batch=strat.OrderBy(x=>x.Time).ToArray();int n=batch.Length*7/10;var post=batch.Skip(n).ToArray();
     if(n<30||post.Length<15||batch.Select(x=>x.Address).Distinct().Count()<30){b.AppendLine(strat.Key+" • amostra insuficiente para comparação temporal");continue;}
     double first=batch.Take(n).Average(x=>x.OutcomePnl.Value),last=post.Average(x=>x.OutcomePnl.Value);
     b.AppendLine(strat.Key+"   médias "+USD(first)+" → "+USD(last)+(last<=0?" • revisar perdas":last<first?" • média em queda":" • monitorar em nova amostra"));
    }
    foreach(var g in a.GroupBy(v=>v.Strategy))b.AppendLine(g.Key+"   "+StatsLine(g.Select(v=>v.OutcomePnl.Value)));
   }
   b.AppendLine("Amostra descritiva. Verificar PF acima de 1,3, drawdown abaixo de 15% e teste prospectivo independente. Sem autorização de execução real.");
   return b.ToString();
  }
  string WalletReport(){
   var b=new StringBuilder("Destinos do pool • até 20 por observação. Retorno do token 30 min após a coleta. Não é PnL da carteira.\n");
   var rows=studies.Where(x=>x.Done).ToArray();var all=rows.SelectMany(x=>x.Wallets.Select(w=>new{Wallet=w,Point=x})).GroupBy(x=>x.Wallet);
   foreach(var g in all.OrderByDescending(g=>watchList.Contains(g.Key)).ThenByDescending(g=>g.Count()).Take(80)){
    var returns=g.Where(x=>x.Point.Raw.HasValue).Select(x=>x.Point.Raw.Value).ToArray();
    b.AppendLine((watchList.Contains(g.Key)?"★ ":"  ")+g.Key+"    CAs "+g.Select(x=>x.Point.CA).Distinct().Count()+"   válidos "+returns.Length+"/"+g.Count()+"   média bruta "+(returns.Length>0?P(returns.Average()):"ND"));
   }
   b.AppendLine("\nCriadores observados • quedas de 50% ou mais em 30 min são alertas, não prova de fraude.");
   foreach(var g in rows.Where(x=>PublicApi.IsAddress(x.Creator)).GroupBy(x=>x.Creator).OrderByDescending(g=>g.Select(x=>x.CA).Distinct().Count()).Take(30))
    b.AppendLine(g.Key+"   CAs "+g.Select(x=>x.CA).Distinct().Count()+"   quedas "+g.Count(x=>x.Raw<=-50)+" / "+g.Count(x=>x.Raw.HasValue));
   return b.ToString();
  }
 }

 public partial class MainForm{
  TabPage studio;Panel chartCanvas;RichTextBox inspector,studyReport,chainReport,socialReport;bool showMap;Token chartToken;TextBox walletInput;
  void BuildStudio(){
   studio=Page("PESQUISA PRO");var section=new TabControl{Dock=DockStyle.Fill};
   Func<string,TabPage> tab=name=>{var page=new TabPage(name){BackColor=Bg,ForeColor=TextColor,Padding=new Padding(6)};section.TabPages.Add(page);return page;};
   var screen=tab("Gráfico e clusters");var analysis=tab("Validação");var wallets=tab("Carteiras");var social=tab("Tendências");var networks=tab("Redes");
   studio.Controls.Add(section);
   var split=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};
   split.RowStyles.Add(new RowStyle(SizeType.Percent,55));split.RowStyles.Add(new RowStyle(SizeType.Percent,45));split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   chartCanvas=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor};chartCanvas.Paint+=DrawSignals;chartCanvas.Resize+=delegate{chartCanvas.Invalidate();};
   inspector=R();split.Controls.Add(chartCanvas,0,0);split.Controls.Add(inspector,0,1);screen.Controls.Add(split);
   screen.Controls.Add(Flow(B("Candles 1 min",delegate{showMap=false;RefreshStudio();}),B("Mapa de transferências",delegate{showMap=true;RefreshStudio();}),B("Atualizar evidências",async delegate{var t=FocusedToken()??selected;if(t==null||busy)return;selected=t;await Audit();RefreshStudio();}),L("Selecione um token no Agente automático.",9)));
   studyReport=R();analysis.Controls.Add(studyReport);analysis.Controls.Add(Flow(B("Atualizar resultados",RefreshStudio),B("Exportar diagnóstico",delegate{tabs.SelectedTab=diagnosticsPage;}),L("Observação sem ordens. Janela de 30 a 32 min.",9)));
   chainReport=R();walletInput=T("",420);wallets.Controls.Add(chainReport);wallets.Controls.Add(Flow(L("Endereço BSC público"),walletInput,B("Seguir / retirar",delegate{
    string w=walletInput.Text.Trim().ToLowerInvariant();if(!PublicApi.IsAddress(w)||studiesFault)return;
    var copy=new HashSet<string>(watchList,StringComparer.OrdinalIgnoreCase);if(!copy.Remove(w))copy.Add(w);Atomic(Path.Combine(folder,"watch7.txt"),string.Join(Environment.NewLine,copy));watchList=copy;RefreshStudio();
   })));
   var paste=T("",390);paste.Multiline=true;paste.Height=105;paste.Dock=DockStyle.Top;paste.MaxLength=40000;paste.ScrollBars=ScrollBars.Vertical;
   socialReport=R();var query=T("BNB OR Binance OR 币安",235);social.Controls.Add(socialReport);social.Controls.Add(paste);
   social.Controls.Add(Flow(B("Analisar textos locais",delegate{socialReport.Text=ResearchTests.TextStats(paste.Lines);}),B("RSS e radar",delegate{ShowThemes();}),query,B("Consultar X",async delegate{
    string q=query.Text.Trim();if(q.Length==0||q.Length>400)return;
    if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BNB_X_BEARER"))){socialReport.Text=PublicApi.Social(q);return;}
    if(MessageBox.Show(this,"Enviar a consulta à API do X? Seu plano pode cobrar por esta busca.","X • acesso opcional",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    try{var text=await Task.Run(()=>PublicApi.Social(q));if(!closing)socialReport.Text=text;}catch{if(!closing)socialReport.Text="X indisponível. Confira permissão, saldo e limite de acesso.";}
   })));
   socialReport.Text="Cole textos públicos, um por linha. A análise local conta termos e repetições. X é opcional e usa a variável BNB_X_BEARER. Não cole segredos aqui.";
   var lookup=T("meme",230);var market=G("Rede","Token","USD","Liquidez","Vol. 5m","5m","DEX","Contrato","Par");networks.Controls.Add(market);Sandbox(networks,market);var msg=L("BSC • Ethereum • Base • Solana • sem auditoria nesta aba.",9);
   networks.Controls.Add(Flow(lookup,B("Buscar em 4 redes",async delegate{
    string term=lookup.Text.Trim();if(term.Length<2||term.Length>100)return;
    msg.Text="Consultando DEX Screener…";market.Rows.Clear();
    try{var rows=await Task.Run(()=>PublicApi.Explore(term));if(closing)return;market.Rows.Clear();
     foreach(var q in rows){int index=market.Rows.Add(q.Chain,q.Symbol,Dec(q.Price),USD(q.Liquidity),USD(q.Volume),P(q.Change),q.Dex,q.Address,q.Pair);market.Rows[index].Tag=q;}
     msg.Text=rows.Count+" pares • BSC, Base, Ethereum e Solana • "+DateTime.Now.ToString("HH:mm:ss")+" • leitura";
    }catch{if(!closing)msg.Text="Consulta indisponível. Dados ND.";}
   }),msg));
  }
  void ShowThemes(){
   var b=new StringBuilder("RADAR   /   termos locais e títulos RSS disponíveis\n");var list=tokens.Values.Where(t=>Fresh(t)).ToArray();
   foreach(var group in list.GroupBy(t=>t.Narrative).OrderByDescending(g=>g.Sum(t=>t.Volume??0)))b.AppendLine(group.Key+"   "+group.Count()+" tokens   volume 5 min "+USD(group.Sum(x=>x.Volume??0)));
   b.AppendLine("\nSímbolos repetidos • pode haver cópias ou coincidências");
   foreach(var group in list.Where(x=>!string.IsNullOrWhiteSpace(x.Symbol)).GroupBy(x=>x.Symbol.Trim().ToUpperInvariant()).Where(g=>g.Count()>1))b.AppendLine(group.Key+" × "+group.Count());
   b.AppendLine("\nRSS • "+ResearchTests.TextStats(newsHeadlines));foreach(var title in newsHeadlines)b.AppendLine(title);
   socialReport.Text=b.ToString();
  }
  void RefreshStudio(){
   if(chartCanvas==null||closing)return;
   chartToken=FocusedToken()??selected;var t=chartToken;chartCanvas.Invalidate();
   studyReport.Text=StudyText();chainReport.Text="Lista local • "+watchList.Count+"\n"+string.Join("\n",watchList.Take(60))+"\n"+WalletReport();
   if(t==null){inspector.Text="Escolha um token no painel do agente.";return;}
   var s=ResearchTests.Analyze(t,null,Wallets(t).Any(w=>watchList.Contains(w)));
   var b=new StringBuilder(t.Symbol+"    "+t.Address+"\n");
   b.AppendLine("VWAP "+Dec(s.Vwap)+"   suporte "+Dec(s.Low)+"   resistência "+Dec(s.High)+"   5 min "+P(s.Trend5)+"   volume relativo "+Dec(s.VolRatio));
   b.AppendLine("Sinais experimentais • "+string.Join(", ",s.Names)+"   "+string.Join(" • ",s.Alerts));
   b.AppendLine("RSS • "+NewsMatches(t));b.AppendLine(t.ChainEvidence??"Sem dados de transferências");
   if(t.Links!=null&&t.RecentChain){
    foreach(var g in t.Links.GroupBy(x=>x.Wallet).OrderByDescending(g=>g.Count()).Take(24))b.AppendLine(g.Key+"   "+g.Count()+" transferências • "+string.Join(" + ",g.Select(x=>x.Origin).Distinct()));
   }
   b.AppendLine(StressText());inspector.Text=b.ToString();
  }
  void DrawSignals(object sender,PaintEventArgs e){
   var g=e.Graphics;int w=chartCanvas.ClientSize.Width,h=chartCanvas.ClientSize.Height;if(w<200||h<100)return;
   var t=chartToken;if(t==null)return;
   Action<string,int,int,Color> label=(txt,x,y,c)=>TextRenderer.DrawText(g,txt,Font,new Point(x,y),c,TextFormatFlags.NoPrefix);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   if(showMap){
    label(t.Symbol+"  /  Pool em verde • criador em amarelo • raio por frequência • amostra, não saldo",10,6,Muted);
    if(t.Links==null||!t.RecentChain||t.Links.Count==0){label("Sem transferências recentes verificadas",20,45,Gold);return;}
    var groups=t.Links.GroupBy(x=>x.Wallet).OrderByDescending(x=>x.Count()).Take(20).ToArray();
    for(int i=0;i<groups.Length;i++){
     var row=groups[i];double angle=i*2*Math.PI/groups.Length;
     int x=(int)(w/2+w*.39*Math.Cos(angle)),y=(int)(h/2+12+(h-88)*.46*Math.Sin(angle)),r=Math.Min(15,4+row.Count());
     foreach(var origin in row.Select(v=>v.Origin).Distinct()){bool pool=origin=="Pool";using(var pen=new Pen(Color.FromArgb(140,pool?Green:Gold),1.4f))g.DrawLine(pen,w/2+(pool?-62:62),h/2+12,x,y);}
     using(var fill=new SolidBrush(row.Select(v=>v.Origin).Distinct().Count()>1?Red:Blue))g.FillEllipse(fill,x-r,y-r,r*2,r*2);
     label(row.Key.Substring(2,5),x+9,y-10,TextColor);
    }
    label("POOL",w/2-86,h/2,Green);label("CRIADOR",w/2+28,h/2,Gold);return;
   }
   if(!t.FreshChart||t.Bars==null||t.Bars.Length<2){label("Velas indisponíveis. Atualize as evidências do token selecionado.",14,20,Muted);return;}
   var bars=t.Bars;double hi=bars.Max(x=>x.High),lo=bars.Min(x=>x.Low),max=bars.Max(x=>x.Volume);
   if(hi<=lo)return;Func<double,int> Y=p=>34+(int)((hi-p)/(hi-lo)*(h-73));float step=(w-125f)/bars.Length;
   for(int j=0;j<=4;j++){double v=lo+(hi-lo)*j/4;using(var pen=new Pen(BorderColor))g.DrawLine(pen,8,Y(v),w-110,Y(v));label(Dec(v),w-106,Y(v)-10,Muted);}
   double sum=0,total=0;PointF? last=null;
   for(int i=0;i<bars.Length;i++){var c=bars[i];float x=12+step*(i+.5f);var color=c.Close>=c.Open?Green:Red;
    using(var pen=new Pen(color))g.DrawLine(pen,x,Y(c.High),x,Y(c.Low));
    using(var brush=new SolidBrush(color)){g.FillRectangle(brush,x-step*.29f,Math.Min(Y(c.Open),Y(c.Close)),step*.58f,Math.Max(1,Math.Abs(Y(c.Close)-Y(c.Open))));if(max>0){float height=(float)(c.Volume/max*25);g.FillRectangle(brush,x-step*.29f,h-height-4,step*.58f,height);}}
    sum+=(c.High+c.Low+c.Close)/3*c.Volume;total+=c.Volume;if(total>0){var pt=new PointF(x,Y(sum/total));if(last.HasValue)using(var pen=new Pen(Gold,1.6f))g.DrawLine(pen,last.Value,pt);last=pt;}
   }
   label(t.Symbol+"   /   1 min    •    "+bars.Length+" velas fechadas    •    VWAP da janela em amarelo    •    volume abaixo",12,6,Gold);
  }
 }

 public static partial class ResearchTests{
  public static void Run(){
   var sample=new NetworkRow{Chain="base",Address="id",Pair="p",Dex="x",Price=1,Liquidity=5000,Seen=DateTime.UtcNow};var demo=new NetworkExperiment{Initial=sample,Qty=5,Budget=5};var later=new NetworkRow{Chain="ethereum",Address="id",Pair="p",Dex="x",Price=2,Liquidity=5000,Seen=sample.Seen.AddSeconds(20)};if(demo.Exit(later).HasValue||demo.Exit(sample).HasValue)throw new Exception("Separação de redes");later.Chain="base";if(!(demo.Exit(later)>0))throw new Exception("Saída da simulação de rede");
   var now=DateTime.UtcNow;string ca="0x"+new string('1',40),pool="0x"+new string('2',40);
   var t=new Token{Address=ca,Pair=pool,Dex="dex",Source="test",ChartPair=pool,ChartSeen=now,Price=1.1,Liquidity=20000,Volume=300,Buys=2,Sells=3,Seen=now};
   t.Bars=Enumerable.Range(0,12).Select(i=>new Candle{Time=i*60,Low=.9,High=i==11?1.2:1,Open=.95,Close=i==11?1.1:1,Volume=i==11?20:5}).ToArray();
   var s=Analyze(t,10000,true);
   if(!s.Names.Contains("Breakout")||!s.Names.Contains("Liquidez crescente")||!s.Names.Contains("Carteiras observadas")||!(s.Vwap>0))throw new Exception("Indicadores");
   t.Bars[4].Time++;if(Analyze(t,null,false).Vwap.HasValue)throw new Exception("Lacunas no gráfico");
   var p=new StudyPoint{CA=ca,Pair=pool,Dex=t.Dex,Source=t.Source,Time=now.AddMinutes(-31),Px=1,Qty=5,Tax=0,Size=5,Gas=.01};
   t.Pair=ca;p.Observe(t,now);if(p.Done)throw new Exception("Troca de pool");t.Pair=pool;p.Observe(t,now);
   if(!p.Done||!(p.Net>0)||!(p.Stress<p.Net))throw new Exception("Pesquisa líquida");
   var missing=new StudyPoint{Time=now.AddMinutes(-33)};missing.Observe(null,now);if(!missing.Done||missing.Net.HasValue||missing.Raw.HasValue)throw new Exception("Sem dados");
   if(Shocks(5,.06,.8,1,t).Count()!=7||!TextStats(new[]{"BNB 币安","BNB 币安"}).Contains("BNB".ToLowerInvariant()))throw new Exception("Cenários");
  }
 }

 public partial class MainForm{
  Dictionary<string,Token> exitProof=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);
  Dictionary<string,DateTime> exitRetries=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  bool exitWorker;
  async Task RenewExits(){
   if(exitWorker||storageFault||!exitSwitch.Checked||closing)return;
   exitWorker=true;
   try{
    var now=DateTime.UtcNow;var current=books.Values.SelectMany(b=>b.Positions).Where(p=>PublicApi.IsAddress(p.Address)).GroupBy(p=>ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex)).Select(g=>g.First()).ToArray();
    foreach(var key in exitProof.Keys.Where(k=>now-exitProof[k].SecuritySeen>TimeSpan.FromMinutes(6)&&now-exitProof[k].AltSeen>TimeSpan.FromMinutes(6)).ToArray())exitProof.Remove(key);
    PruneAttempts(exitRetries,now);
    foreach(var p in current){
     string id=ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex);
     Token t=PositionQuote(p);
     bool missing=!Timely(t,15);
     if(!missing&&!NeedsTax(t))continue;
     if(!CanAttempt(exitRetries,id,now,missing?20:45))continue;
     exitRetries[id]=now;
     await RenewTax(p,missing?null:t);if(closing)return;
     break;
    }
   }catch(Exception e){Log("Monitor independente • "+e.Message);}finally{exitWorker=false;}
  }
  // A fallback tax keeps the stop loss working, but it is old: it never counts as renewed.
  static bool NeedsTax(Token t){return !t.EffectiveSellTax.HasValue||t.FallbackSellTax.HasValue||DateTime.UtcNow-(t.RecentAlt&&t.AltSellTax.HasValue&&t.AltSeen>t.SecuritySeen?t.AltSeen:t.SecuritySeen)>=TimeSpan.FromMinutes(4);}
  // known = current quote of the position's own pool, or null to fetch it.
  async Task RenewTax(Position p,Token known){
   string id=ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex);var clone=known==null?null:known.Copy();
   if(clone==null){clone=await Task.Run(()=>PublicApi.ExactRow(p.Address,p.EntryPair,p.EntryDex));if(closing)return;
    if(clone!=null){TrackQuotes(new[]{clone},"Recuperação de posição");if(!ObservationResearch.MarketQuote(clone))clone=null;}}
   if(clone==null){DiagnosticsLog.Write("exit_guard","ca,par,estado",p.Address,p.EntryPair,"Par sem preço confirmado");return;}
   clone.FallbackSellTax=null;
   var renewed=await Task.Run(()=>{PublicApi.AuditSecurity(clone);if(!(clone.RecentSecurity&&clone.SellTax.HasValue)&&PublicApi.HoneyReady(false)&&ObservationResearch.MarketQuote(clone))PublicApi.AuditAlternative(clone);return clone;});
   if(closing)return;
   if((renewed.RecentSecurity||renewed.RecentAlt)&&ObservationResearch.SamePair(p.EntryPair,p.EntryDex,renewed))exitProof[id]=renewed;
   DiagnosticsLog.Write("exit_guard","ca,par,estado",p.Address,p.EntryPair,renewed.EffectiveSellTax.HasValue?"Taxa renovada":"Sem taxa confirmada");
  }
  static Token AttachExitProof(Token q,Token proof){
   if(q==null||proof==null||!MultiEvidence.AddressEquals(q.Address,proof.Address)||!ObservationResearch.SamePair(q.Pair,q.Dex,proof))return q;
   bool alt=proof.RecentAlt&&proof.AltSeen>q.AltSeen,main=proof.RecentSecurity&&proof.SecuritySeen>q.SecuritySeen;if(!alt&&!main)return q;
   var t=q.Copy();if(alt)t.CopyAlternative(proof);if(!main)return t;t.SecuritySeen=proof.SecuritySeen;t.Honey=proof.Honey;t.CannotSell=proof.CannotSell;t.Mint=proof.Mint;t.Blacklist=proof.Blacklist;t.SellTax=proof.SellTax;t.BuyTax=proof.BuyTax;return t;
  }
  Token PositionQuote(Position p){
   if(SuspectPool(p)!=null)return null; // an older positive quote must not price a pool under investigation
   Token proof;exitProof.TryGetValue(ObservationResearch.Key(p.Address,p.EntryPair,p.EntryDex),out proof);
   var t=AttachExitProof(BasePositionQuote(p),proof);
   // Last confirmed sell tax, for open positions only. An unavailable auditor must not switch off stop loss.
   if(t!=null&&!t.EffectiveSellTax.HasValue&&p.LastSellTax.HasValue){t=t.Copy();t.FallbackSellTax=p.LastSellTax;}
   return t;
  }
  static bool Balanced(Book b,double initial){return BookIssue(b,initial)==null;}
  // Replays the history and compares cash, open cost, proceeds and closed results. Null = consistent.
  public static string BookIssue(Book b,double initial){
   if(b==null||b.History==null||b.Positions==null)return "Livro incompleto";
   if(!(b.Cash>=0)||double.IsInfinity(b.Cash))return "Saldo invalido";
   const double cent=.005;double cash=initial+(b.Legacy==null?0:b.Legacy.Cash);
   foreach(var t in b.History){if(t==null||!(t.Amount>=0)||double.IsInfinity(t.Amount))return "Operacao invalida no historico";
    if(t.Side=="Compra virtual")cash-=t.Amount;else if(t.Side=="Venda virtual")cash+=t.Amount;else return "Operacao desconhecida no historico";
    if(Incomplete(t)&&!string.IsNullOrEmpty(t.Engine))return "Operacao de "+t.Symbol+" sem contrato ou resultado";}
   if(!(Math.Abs(cash-b.Cash)<cent))return "Caixa difere do historico em "+USD(b.Cash-cash);
   if(!b.Positions.All(p=>p!=null&&p.Cost>0&&p.Qty>0&&!double.IsInfinity(p.Qty)))return "Posicao invalida";
   if(b.Positions.Select(p=>p.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=b.Positions.Count)return "Posicao duplicada";
   // Builds before 501 may have trades without contract or PnL. They can only affect trades that also have no engine label (before build 505):
   // a labelled trade or position is always checked in full, even with the same ticker.
   var gaps=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);int blank=-1;
   for(int i=0;i<b.History.Count;i++){var t=b.History[i];if(!Incomplete(t))continue;
    if(!string.IsNullOrEmpty(t.Address))gaps["a|"+t.Address]=i;else if(!string.IsNullOrEmpty(t.Symbol))gaps["s|"+t.Symbol]=i;else blank=i;}
   Func<string,string,int> unclear=(address,symbol)=>{int x,last=blank;if(gaps.TryGetValue("a|"+address,out x))last=Math.Max(last,x);if(gaps.TryGetValue("s|"+symbol,out x))last=Math.Max(last,x);return last;};
   var open=new Dictionary<string,double[]>(StringComparer.OrdinalIgnoreCase); // remaining cost, initial cost, proceeds
   var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase); // contracts whose situation no longer depends on incomplete trades
   for(int i=0;i<b.History.Count;i++){var t=b.History[i];if(string.IsNullOrEmpty(t.Address))continue;int gap=string.IsNullOrEmpty(t.Engine)?unclear(t.Address,t.Symbol):-1;
    if(i<=gap){open.Remove(t.Address);known.Remove(t.Address);continue;}
    double[] x;bool held=open.TryGetValue(t.Address,out x);
    if(t.Side=="Compra virtual"){if(held)return "Compra repetida de "+t.Symbol+" com posicao aberta";open[t.Address]=new[]{t.Amount,t.Amount,0};known.Add(t.Address);continue;}
    if(!held){if(gap<0||known.Contains(t.Address))return "Venda de "+t.Symbol+" sem compra";if(t.OutcomePnl.HasValue)known.Add(t.Address);continue;}
    x[0]-=t.Amount-t.Pnl.Value;x[2]+=t.Amount;if(x[0]<-cent)return "Venda de "+t.Symbol+" maior que a posicao";
    if(!t.OutcomePnl.HasValue){if(x[0]<=cent&&string.IsNullOrEmpty(t.Engine))open.Remove(t.Address);continue;}
    if(x[0]>cent)return "Venda total de "+t.Symbol+" deixou custo aberto";if(!(Math.Abs(t.OutcomePnl.Value-(x[2]-x[1]))<cent))return "Resultado de "+t.Symbol+" difere das vendas";open.Remove(t.Address);
   }
   foreach(var p in b.Positions){string address=p.Address??"";double[] x;
    if(!open.TryGetValue(address,out x)){if(string.IsNullOrEmpty(p.Engine)&&unclear(address,p.Symbol)>=0&&!known.Contains(address))continue;return "Posicao "+p.Symbol+" sem compra no historico";}
    if(!(Math.Abs(x[0]-p.Cost)<cent)||!(Math.Abs(x[2]-p.Proceeds)<cent))return "Posicao "+p.Symbol+" difere do historico";open.Remove(address);}
   return open.Count>0?"Compra no historico sem posicao aberta":null;
  }
  static bool Incomplete(Trade t){return string.IsNullOrEmpty(t.Address)||t.Side=="Venda virtual"&&!t.Pnl.HasValue;}
  // Manual orders wait for the network; each one compares this counter before writing anything.
  int stops;
  void Emergency(){
   stops++;autoPaper.Checked=false;autoScan.Checked=false;exitSwitch.Checked=false;CancelQueues("Parada F12");SaveAll();if(ordering)Log("Ordem manual em andamento cancelada.");UpdateAgent();Log("PARADA • simulação parada, posições mantidas sem monitoramento");
  }
  protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
   if(keyData==Keys.F12&&exitSwitch!=null){Emergency();return true;}return base.ProcessCmdKey(ref msg,keyData);
  }
  // In memory only: storageFault keeps this window from writing to the data folder.
  public static void RegressionTest(){
   Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Regressao: "+name);};
   string ca="0x"+new string('1',40),pool="0x"+new string('2',40);var ser=new JavaScriptSerializer();
   Func<int,Token> quote=age=>new Token{Address=ca,Pair=pool,Dex="dex",Source="test",Price=1,Liquidity=20000,Volume=5000,Buys=50,Sells=10,Change=5,Age=500,MC=100000,Seen=DateTime.UtcNow.AddSeconds(-age)};
   using(var f=new MainForm(true)){f.storageFault=true;
    var today=DateTime.Now.Date;foreach(int minute in new[]{1,1439}){
     var saved=new Book{Cash=280};saved.History.Add(new Trade{Side="Venda virtual",Time=today.AddMinutes(minute),Pnl=-20,OutcomePnl=-20});
     f.book=ser.Deserialize<Book>(ser.Serialize(saved));check(f.DailyHalt(),"limite diario apos reiniciar");LocalTimes(f.book);check(f.book.History[0].Time.Date==today,"data local do historico");
    }
    f.book=f.books[PortfolioRules.Shared];
    var old=quote(20);old.NarrativeScore=80;old.VolumeGrowth=50;f.tokens[ca]=old;f.Merge(quote(0));
    check(f.tokens[ca].NarrativeScore==80&&f.tokens[ca].VolumeGrowth==50&&f.Strategy(f.tokens[ca])=="Narrativa","setup narrativa no monitor de 5s");
    var before=quote(40);var after=quote(0);after.Volume=6000;after.CarryVolume(before);check(Math.Abs(after.VolumeGrowth.Value-20)<.001,"crescimento em 40s");
    var stale=quote(600);var late=quote(0);late.CarryVolume(stale);check(!late.VolumeGrowth.HasValue,"base antiga de volume");
    var crash=quote(0);crash.Price=.2;crash.SellTax=1;crash.SecuritySeen=DateTime.UtcNow.AddMinutes(-6);f.tokens[ca]=crash;
    var p=new Position{Address=ca,EntryPair=pool,EntryDex="dex",Cost=5,InitialCost=5,Qty=5};
    check(!f.MarkValue(p).HasValue,"imposto nunca visto continua ND");p.LastSellTax=3;check(f.MarkValue(p)<1.1&&f.MarkValue(p)>0,"stop avaliavel sem GoPlus");
    check(!crash.FallbackSellTax.HasValue&&!crash.EffectiveSellTax.HasValue,"imposto antigo nao vaza para entradas");
    var safe=quote(0);safe.SecuritySeen=DateTime.UtcNow;safe.Honey=safe.Mint=safe.Blacklist=safe.CannotSell=0;safe.BuyTax=safe.SellTax=1;safe.Top=20;safe.Dev=1;
    check(PaperProfile.SecurityGate(safe,45,10)==null,"contrato limpo");
    safe.OwnerRisks=PublicApi.OwnerPowers(ser.DeserializeObject("{\"hidden_owner\":\"1\",\"selfdestruct\":\"0\"}"));
    check(safe.OwnerRisks=="hidden_owner"&&PaperProfile.SecurityGate(safe,45,10)!=null,"dono oculto bloqueia entrada");
   }
  }
  public static void ReplayCaptureTest(){
   Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Captura do replay: "+name);};
   string ca="0x"+new string('1',40),pool="0x"+new string('2',40),moved="0x"+new string('3',40);
   Func<Token> quote=()=>new Token{Address=ca,Pair=pool,Dex="dex",Source="test",Price=2,Liquidity=20000,Volume=20000,Buys=50,Sells=10,Change=5,Age=500,MC=100000,NarrativeScore=80,VolumeGrowth=50,Seen=DateTime.UtcNow,SecuritySeen=DateTime.UtcNow,SellTax=1,BuyTax=1};
   using(var f=new MainForm(true)){f.storageFault=true;
    var t=quote();f.tokens[ca]=t;var row=f.Capture(new[]{t},true).Rows.Single();
    check(row.Volume==20000&&row.Buys==50&&row.Sells==10&&row.Seen==t.Seen&&row.Setup=="Narrativa"&&row.Profile=="Conservador"&&row.MaxMinutes==f.DurationFor("Narrativa")&&row.Eligible.Count==0,"dados da fila");
    var held=new Position{Address=ca,EntryPair=pool,EntryDex="dex",Cost=5,InitialCost=5,Qty=2,LastSellTax=1};f.books[PortfolioRules.Shared].Positions.Add(held);
    check(f.Capture(new[]{t},true).Rows.Count==1,"posicao no mesmo par nao duplica");
    var other=quote();other.Pair=moved;f.tokens[ca]=other;f.trackedQuotes[ObservationResearch.Key(t)]=t;var rows=f.Capture(new[]{other},false).Rows;
    check(rows.Count==2&&rows[1].Pair==pool&&rows[1].Price==2&&rows[1].Eligible.Count==0,"par original da posicao gravado");
    f.exitProof[ObservationResearch.Key(t)]=new Token{Address=ca,Pair=pool,Dex="dex",SecuritySeen=DateTime.UtcNow.AddSeconds(1),Honey=1,SellTax=1};f.tokens[ca]=t;
    check(f.Capture(new[]{t},true).Rows.Single().Blocked,"bloqueio visto so na renovacao da posicao");
    f.RunReplay();check(f.replayGrid.Rows.Count==0,"amostra minima");
    var start=DateTime.UtcNow.AddHours(-1);for(int i=0;i<30;i++)f.frames.Add(ReplayTests.Frame(start.AddSeconds(30*i),i%3!=0,1+i*.001,100000,i));
    foreach(var x in f.frames)x.Key=f.ReplayKey();f.RunReplay();check(f.replayGrid.Rows.Count==0,"leituras do monitor nao contam como ciclos");
    for(int i=30;i<70;i++)f.frames.Add(ReplayTests.Frame(start.AddSeconds(30*i),false,1+i*.001,100000,i));foreach(var x in f.frames)x.Key=f.ReplayKey();
    f.RunReplay();check(f.replayGrid.Rows.Count==3*f.ActiveBookNames().Count()&&f.replayGrid.Columns.Count==13,"tabela do replay");
    foreach(var x in f.frames)x.Schema=0;f.RunReplay();check(f.replayGrid.Rows.Count==0&&f.replayState.Text.Contains("70 capturas antigas ignoradas"),"capturas antigas separadas");
   }
  }
  public static void RecoveryTest(){
   var b=new Book{Cash=295};var address="0x"+new string('1',40);var pool="0x"+new string('2',40);
   b.Positions.Add(new Position{Address=address,Cost=5,Qty=4,EntryPair=pool,EntryDex="dex",MaxMinutes=38});b.History.Add(new Trade{Side="Compra virtual",Amount=5});
   var serializer=new JavaScriptSerializer();var restored=serializer.Deserialize<Book>(serializer.Serialize(b));
   if(!Balanced(restored,300)||restored.Positions[0].MaxMinutes!=38)throw new Exception("Recuperação de posição");
   restored.Cash-=5;if(Balanced(restored,300))throw new Exception("Divergência de caixa");
   var t=new Token{Address=address,Pair=pool,Dex="dex",Price=1,Seen=DateTime.UtcNow,SecuritySeen=DateTime.UtcNow.AddMinutes(-7),SellTax=2};
   var proof=t.Copy();proof.Price=5;proof.SecuritySeen=DateTime.UtcNow;proof.SellTax=3;
   var q=AttachExitProof(t,proof);
   if(q.Price!=1||q.EffectiveSellTax!=3||t.EffectiveSellTax.HasValue)throw new Exception("Renovação independente");
   proof.Pair=address;if(AttachExitProof(t,proof).EffectiveSellTax.HasValue)throw new Exception("Rejeitar outro par");
  }
 }

 public class NetworkExperiment{
  public NetworkRow Initial;public double Budget,Gas,Cost,Slip,Tax,Qty;
  public static bool Same(NetworkRow a,NetworkRow b){return a!=null&&b!=null&&a.Chain==b.Chain&&a.Pair==b.Pair&&a.Address==b.Address&&a.Dex==b.Dex;}
  public double? Exit(NetworkRow quote){
   if(!Same(Initial,quote)||quote.Seen<=Initial.Seen||!(quote.Liquidity>0)||!(quote.Price>0))return null;
   return PaperMath.Sell(quote.Price*Qty,Gas,Cost,Slip,Tax,quote.Liquidity,false)-Budget;
  }
 }
 public partial class MainForm{
  void Sandbox(TabPage page,DataGridView grid){
   var trials=new List<NetworkExperiment>();
   var list=G("Rede","Ativo","Par","Início","Valor","Gas/lado","Resultado USD","Estado");list.Dock=DockStyle.Bottom;list.Height=144;
   NumericUpDown gasTrial=N(.06m,1000),feeTrial=N(.8m,99),slipTrial=N(1,99),taxTrial=N(0,99);var sizeTrial=N(5,100000,.01m);
   Action<bool> simulate=enter=>{
    var q=grid.SelectedRows.Count==0?null:grid.SelectedRows[0].Tag as NetworkRow;
    if(q==null||!(q.Liquidity>0)||DateTime.UtcNow-q.Seen>TimeSpan.FromSeconds(30))throw new Exception("Selecione um par com liquidez após uma busca recente.");
    int ix=trials.FindIndex(x=>x!=null&&NetworkExperiment.Same(x.Initial,q));
    if(enter){
     if(ix>=0)throw new Exception("Já existe uma simulação aberta para este par.");
     var exp=new NetworkExperiment{Initial=q,Budget=(double)sizeTrial.Value,Gas=(double)gasTrial.Value,Cost=(double)feeTrial.Value,Slip=(double)slipTrial.Value,Tax=(double)taxTrial.Value};
     exp.Qty=PaperMath.Buy(exp.Budget,exp.Gas,exp.Cost,exp.Slip,exp.Tax,q.Liquidity)/q.Price;
     if(!(exp.Qty>0))throw new Exception("Entrada insuficiente para os custos.");
     trials.Add(exp);list.Rows.Add(q.Chain,q.Symbol,q.Pair,q.Seen.ToLocalTime().ToString("HH:mm:ss"),USD(exp.Budget),USD(exp.Gas),"ND","Aberta");
     DiagnosticsLog.Write("network_paper","rede,ca,par,evento,preco,entrada,gas,taxa,desvio,imposto,pnl",q.Chain,q.Address,q.Pair,"Abertura",q.Price,exp.Budget,exp.Gas,exp.Cost,exp.Slip,exp.Tax,null);
    }else{
     if(ix<0)throw new Exception("Selecione no resultado de busca o mesmo contrato, par, rede e DEX da simulação.");
     var exp=trials[ix];double? pnl=exp.Exit(q);
     if(!pnl.HasValue)throw new Exception("Atualize a busca para usar uma nova cotação do mesmo par.");
     list.Rows[ix].Cells[6].Value=USD(pnl);list.Rows[ix].Cells[7].Value="Encerrada";trials[ix]=null;
     DiagnosticsLog.Write("network_paper","rede,ca,par,evento,preco,entrada,gas,taxa,desvio,imposto,pnl",q.Chain,q.Address,q.Pair,"Saída",q.Price,exp.Budget,exp.Gas,exp.Cost,exp.Slip,exp.Tax,pnl);
    }
   };
   page.Controls.Add(list);
   var form=Flow(L("US$"),sizeTrial,L("Gas US$"),gasTrial,L("Taxa %"),feeTrial,L("Desvio %"),slipTrial,L("Imposto %"),taxTrial);
   form.Dock=DockStyle.Bottom;page.Controls.Add(form);
   var actions=Flow(B("Simular entrada",delegate{simulate(true);}),B("Simular saída",delegate{simulate(false);}),L("Teste manual isolado • custos hipotéticos por lado • refaça a busca para sair • só nesta sessão",9));actions.Dock=DockStyle.Bottom;page.Controls.Add(actions);
  }
 }

 public static class ReplayTests{
  static readonly string CA="0x"+new string('1',40),Pool="0x"+new string('2',40);const string Book="Moderado";
  // step changes the trade count, so each new capture carries new activity.
  public static MarketFrame Frame(DateTime time,bool tick,double price,double liquidity,int step){
   var f=new MarketFrame{Time=time,Tick=tick,Schema=ReplayEngine.Schema};
   f.Rows.Add(new MarketSample{Address=CA,Pair=Pool,Dex="dex",Seen=time,Price=price,Liquidity=liquidity,Volume=1000,Buys=10+step,Sells=5,BuyTax=0,SellTax=0,Opportunity=80,Setup="Momentum",Profile=Book,MaxMinutes=120,Eligible=new List<string>{Book,PortfolioRules.Shared}});return f;
  }
  // Watch at 0s, queue at 10s, fill at 20s, then one capture every 10s for each extra price.
  static List<MarketFrame> Path(DateTime t0,params double[] prices){
   var list=new List<MarketFrame>();for(int i=0;i<3+prices.Length;i++)list.Add(Frame(t0.AddSeconds(10*i),i>0,i<3?1:prices[i-3],100000,i));return list;
  }
  static ReplayResult Play(IEnumerable<MarketFrame> frames,ReplaySettings settings=null){return ReplayEngine.Run(frames,Book,"teste",settings??new ReplaySettings());}
  public static void Run(){
   Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Replay: "+name);};
   var t0=DateTime.Now.Date.AddHours(12).ToUniversalTime();var s=new ReplaySettings();ReplayResult r;List<MarketFrame> x;
   // Watch and queue.
   x=Path(t0);r=Play(x.Take(1));check(r.Watched==1&&r.Queued==0&&r.Filled==0,"observa antes de comprar");
   r=Play(x.Take(2));check(r.Queued==1&&r.Filled==0,"fila independente nao compra na mesma cotacao");
   r=Play(x);check(r.Filled==1&&r.Open==1&&r.Closed==0&&r.Lost==0,"compra na cotacao seguinte");
   check(Play(x.Select(f=>{f.Tick=true;return f;})).Watched==0,"leitura do monitor nao inicia observacao");
   x=Path(t0,1,1,1,1,1,1,1,1,1);foreach(var f in x)f.Rows[0].Buys=10;r=Play(x);check(r.Queued==0&&r.Lost==1&&r.Blind==0&&r.Losses.ContainsKey("Observacao: expirou em 90s"),"sem atividade nova a observacao expira");
   x=Path(t0);x[1].Time=x[1].Rows[0].Seen=t0.AddMinutes(5);r=Play(x.Take(2));check(r.Lost==1&&r.Blind==1,"janela sem captura fica desconhecida");
   x=Path(t0);x[2].Time=x[2].Rows[0].Seen=t0.AddSeconds(60);r=Play(x);check(r.Filled==0&&r.Blind==1,"fila expira em 45s");
   x=Path(t0);x[2].Rows[0].Price=1.03;r=Play(x);check(r.Filled==0&&r.Losses.ContainsKey("Fila: Desvio acima da tolerancia"),"preco fugiu na fila");
   check(Play(x,s.Stress()).Filled==0,"stress nao afrouxa a tolerancia");
   x=Path(t0);x[2].Rows[0].Eligible.Clear();check(Play(x).Filled==0,"filtro deixou de passar na fila");
   x=Path(t0);x[1].Rows[0].Setup="New Pool";r=Play(x);check(r.Queued==0&&r.Losses.ContainsKey("Observacao: Setup mudou"),"setup mudou na observacao");
   x=Path(t0);x[2].Rows[0].Seen=t0.AddSeconds(5);r=Play(x);check(r.Filled==0&&r.Lost==0,"cotacao anterior a ordem espera a proxima");
   // Dynamic exits against hand-computed cash flows.
   double qty=PaperMath.Buy(5,s.Gas,s.Fee,s.Slip,0,100000);Func<double,double,double> sell=(price,part)=>PaperMath.Sell(qty*part*price,s.Gas,s.Fee,s.Slip,0,100000,false);
   r=Play(Path(t0,1.6,2,1.5));check(r.Partials==1&&r.Closed==1&&r.Exits.ContainsKey("Trailing stop")&&Math.Abs(r.Pnl-(sell(1.6,.5)+sell(1.5,.5)-5))<1e-9,"venda parcial e trailing");
   check(Math.Abs(r.Equity-r.Initial-r.Pnl)<1e-9,"caixa confere com o resultado");
   r=Play(Path(t0,1.6,2,1.95));check(r.Partials==1&&r.Closed==0&&r.Open==1&&r.Equity>r.Initial,"resto da posicao segue aberto");
   r=Play(Path(t0,1.6,2,1.5),new ReplaySettings{Dynamic=false});check(r.Partials==0&&r.Exits.ContainsKey("Take profit")&&Math.Abs(r.Pnl-(sell(1.6,1)-5))<1e-9,"modo fixo");
   x=Path(t0,1);x[3].Rows[0].Liquidity=40000;check(Play(x).Exits.ContainsKey("Liquidez caiu mais de 50%"),"queda de liquidez");
   x=Path(t0,.5);x[3].Rows[0].SellTax=null;check(Play(x).Exits.ContainsKey("Stop loss"),"stop usa o ultimo imposto conhecido");
   x=Path(t0,1);x[3].Rows[0].Blocked=x[3].Rows[0].Alert=true;r=Play(x);check(r.Closed==1&&Math.Abs(r.Pnl+5)<1e-9,"token travado perde tudo");
   x=Path(t0,.5);x[3].Time=t0.AddSeconds(60);x[3].Rows[0].Seen=t0.AddSeconds(40);r=Play(x);check(r.Closed==0&&!r.Complete,"preco velho nao dispara saida nem avalia patrimonio");
   x=Path(t0,1);x[3].Time=x[3].Rows[0].Seen=t0.AddMinutes(121);r=Play(x);check(r.Exits.ContainsKey("Prazo 120min")&&r.Missing==1,"prazo e lacuna");
   // Risk limits and look-ahead.
   check(Play(Path(t0),new ReplaySettings{Exposure=4}).Watched==0,"limite de exposicao");
   x=Path(t0,.5);var again=Frame(t0.AddSeconds(40),false,1,100000,9);again.Rows[0].Address="0x"+new string('4',40);x.Add(again);
   check(Play(x).Watched==2&&Play(x,new ReplaySettings{DailyLoss=1}).Watched==1&&Play(x,new ReplaySettings{LossStreak=1}).Watched==1&&Play(x,new ReplaySettings{MaxDrawdown=1}).Watched==1,"perda diaria, sequencia e drawdown");
   x=Path(t0,1.6,2,1.5);check(Play(x.Take(5)).Partials==1&&Play(x.Take(4)).Partials==1&&Play(x.Take(3)).Partials==0,"decisao nao usa capturas futuras");
   // Storage of the captures.
   var ser=new JavaScriptSerializer();var copy=x.Select(f=>ser.Deserialize<MarketFrame>(ser.Serialize(f))).ToArray();
   check(Math.Abs(Play(copy).Pnl-Play(x).Pnl)<1e-9&&copy[1].Tick&&ser.Deserialize<MarketFrame>("{\"Rows\":[]}").Schema==0,"captura salva e relida");
   var many=new List<MarketFrame>();for(int i=0;i<3005;i++){many.Add(new MarketFrame());many.Add(new MarketFrame{Tick=true});}
   MainForm.TrimFrames(many);check(many.Count(f=>!f.Tick)==3000&&many.Count==6001,"limite de ciclos");
   check(MainForm.SplitAt(new[]{new MarketFrame(),new MarketFrame{Tick=true},new MarketFrame{Tick=true},new MarketFrame()},.5)==3,"divisao por ciclos");
  }
 }

 static class Program{
  public static string FailureTests(){
   DateTime now=DateTime.UtcNow,queued=now.AddSeconds(-30);int passed=0;
   Action<bool,string> check=(v,n)=>{if(!v)throw new Exception("Falha: "+n);passed++;};
   check(PaperMath.FillFailure(queued,now,now,1,1.005,1,true,false)==null,"fill normal");
   check(PaperMath.FillFailure(queued,now,queued,1,1,1,true,false)!=null,"cotacao repetida");
   check(PaperMath.FillFailure(queued,now,now,1,null,1,true,false)!=null,"fonte indisponivel");
   check(PaperMath.FillFailure(queued,now,now,1,1.10,1,true,false)!=null,"desvio");
   check(PaperMath.FillFailure(queued,now,now,1,1,1,true,true)!=null,"duplicata");
   check(PaperMath.FillFailure(now.AddMinutes(-4),now,now,1,1,1,true,false)!=null,"latencia");
   check(PaperMath.FillFailure(queued,now,now,1,1,1,false,false)!=null,"setup invalidado");
   check(PaperMath.Buy(5,.06,.8,1,0,0)==0,"liquidez ausente");
   check(PaperMath.Sell(10,.06,.8,1,0,10000,true)==0,"bloqueio de venda");
   check(PaperMath.Buy(5,.06,.8,1,0,1000)<PaperMath.Buy(5,.06,.8,1,0,50000),"impacto LP");
   check(EvidenceResearch.Share(2,8)==25&&EvidenceResearch.Share(0,0)==null,"proporcao de indicios");
   var audit=new Token{ChainSeen=now,TransferEvents=20,RecentRecipients=10,CreatorRecipients=0,CreatorOverlap=0,PeakBlockRecipients=2,PeakBlockShare=20,RepeatedRecipientShare=10,MultiRecipientTx=0};
   check(EvidenceResearch.ChainGate(audit)==null,"BSC amostra suficiente");audit.CreatorOverlap=30;check(EvidenceResearch.ChainGate(audit)!=null,"BSC sobreposicao");audit.CreatorOverlap=0;audit.ChainSeen=DateTime.MinValue;check(EvidenceResearch.ChainGate(audit)!=null,"BSC dado antigo");
   check(!EvidenceResearch.CostsFit(.1,.06,.8,1,0,0,50000,20)&&EvidenceResearch.CostsFit(5,.06,.8,1,0,0,50000,20),"custo ida e volta");
   check(Math.Abs(PaperMath.Drawdown(new[]{100d,120d,90d,110d})-25)<.01,"drawdown");
   string ca="0x"+new string('1',40),pair="0x"+new string('2',40),other="0x"+new string('3',40);var o=new Observation{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Engine=ObservationResearch.CurrentEngine,Time=now.AddMinutes(-30),QuoteSeen=now.AddMinutes(-30),Price=1,Liquidity=10000};
   var quote=new Token{Address=ca,Pair=other,Dex="dex",Source=o.Source,Price=2,Liquidity=10000,Volume=200,Buys=4,Sells=2,Seen=now};
   o.Engine="V5.4";check(ObservationResearch.Due(o,30,now),"preserva proveniencia V5.4");o.Engine=ObservationResearch.CurrentEngine;check(ObservationResearch.Due(o,30,now),"janela 30min");ObservationResearch.Attempt(o,30,now,quote,"par mudou");check(!o.Return30.HasValue,"par alternativo rejeitado");
   quote.Pair=pair;quote.Seen=now.AddMinutes(-1);ObservationResearch.Attempt(o,30,now,quote,null);check(!o.Return30.HasValue,"cotacao anterior ao horizonte rejeitada");
   quote.Seen=now;ObservationResearch.Attempt(o,30,now,quote,null);check(o.Return30==100&&ObservationResearch.GoodState(o.State30),"retorno bruto com mesmo par");o.Kind="Observacao";check(ObservationResearch.MissedRunner(o),"rejeitada valorizou, sem chamar de lucro");o.Kind="Executada";check(!ObservationResearch.MissedRunner(o),"compra virtual nao conta como oportunidade perdida");check(ObservationResearch.Category("Falha de fonte RPC BSC")=="Falha de fonte"&&ObservationResearch.Category("Aguardando auditoria GoPlus")=="Dados pendentes"&&ObservationResearch.Category("Liquidez / volume insuficiente")=="Filtro estrategico","categorias distintas");
   var legacy=new Observation{Address=ca,Price=1,Time=now.AddMinutes(-30)};ObservationResearch.Attempt(legacy,30,now,quote,null);check(!legacy.Return30.HasValue,"nao inventa par legado");
   var profileToken=new Token{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Seen=DateTime.UtcNow,Price=1,Liquidity=8000,Volume=8000,Change=20,Buys=100,Sells=10,SecuritySeen=DateTime.UtcNow,Honey=0,CannotSell=0,Mint=0,Blacklist=0,BuyTax=1,SellTax=1,Top=20,Dev=1};
   check(PoolIdentity.Id32("0x"+new string('a',64),"uniswap")&&!PoolIdentity.Id32("0x"+new string('a',64),"unknown"),"pool 32 bytes exige dex conhecido");
   check(PoolIdentity.Kind(ca,ca+":4meme","fourmeme",null)=="Curva Four.meme","curva identificada");
   var wp=new PendingPaper{Pair=pair,Dex="dex",Time=now.AddSeconds(-10),QuoteSeen=now.AddSeconds(-11),Price=1,Volume=100,Buys=2,Sells=1};
   var wt=new Token{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Price=1.01,Liquidity=10000,Volume=100,Buys=2,Sells=1,Seen=now};
   check(WatchRules.Check(wp,wt,now)=="Confirmada","observacao confirmada nova atividade");
   wt.Price=1;check(WatchRules.Check(wp,wt,now)==null,"cache sem alteracao nao confirma");
   check(WatchRules.Check(wp,wt,now.AddMinutes(2))=="Observacao expirada","observacao expira");
   check(WatchRules.Cross(wt,new SecondaryQuote{Price=10,Liquidity=10000,Seen=now})=="Divergencia entre fontes","extremos divergentes");
   check(PaperProfile.All[0].MarketGate(profileToken)!=null&&PaperProfile.All[1].MarketGate(profileToken)==null&&PaperProfile.All[2].MarketGate(profileToken)==null,"perfis com limites independientes");
   var pauseTest=new ApiPause();pauseTest.Finish(now,false);pauseTest.Finish(now,false);
   check(!pauseTest.Reserve(now.AddSeconds(29))&&pauseTest.Reserve(now.AddSeconds(30))&&!pauseTest.Reserve(now.AddSeconds(31)),"uma sonda após falhas");
   pauseTest.Finish(now.AddSeconds(32),true);check(pauseTest.Ready(now.AddSeconds(33))&&pauseTest.Failures==0,"retomada");
   check(StudyRules.Duration(0)==120&&StudyRules.Duration(1441)==120&&StudyRules.Duration(45)==45,"prazo legado e personalizado");
   check(StudyRules.Current(new ShadowStudy{Config="V7.3|teste"})&&!StudyRules.Current(new ShadowStudy{Config="V5.9|teste"}),"coortes separadas");
   check(ReplayEngine.Run(new MarketFrame[0],PortfolioRules.Shared,"teste",new ReplaySettings()).Equity==300,"saldo de replay único");
   var budget=new GeckoRate();check(budget.Permit(now,false)&&budget.Permit(now,false)&&budget.Permit(now,false)&&budget.Permit(now,false)&&!budget.Permit(now,false)&&budget.Permit(now,true)&&budget.Permit(now,true)&&!budget.Permit(now,true),"reserva de cotacao independente");
   budget.Throttle(now,90);check(!budget.Permit(now.AddSeconds(89),true)&&budget.Permit(now.AddSeconds(91),true),"cooldown 429");
   var settings=ProfileSettings.Defaults();check(settings.Valid(),"limites defaults validos");
   profileToken.MC=100000;profileToken.Age=10;check(settings.Best(profileToken).Name=="Moderado","carteira unica escolhe primeiro perfil elegivel");
   profileToken.MC=106000000;check(settings.Best(profileToken)==null,"MC grande bloqueado");profileToken.MC=null;check(settings.Best(profileToken)==null,"MC ND bloqueado");
   profileToken.MC=100000;profileToken.Age=null;check(settings.Best(profileToken)==null,"idade ND bloqueada");
   check(PortfolioRules.Active(PortfolioRules.Shared).SequenceEqual(new[]{PortfolioRules.Shared}),"carteira unica uma fila");
   var ba=new Book{Cash=95};ba.Positions.Add(new Position{Address=ca});var bb=new Book{Cash=95};bb.Positions.Add(new Position{Address=ca.ToUpperInvariant()});check(PortfolioRules.Unique(new[]{ba,bb})==1&&PortfolioRules.Already(ba,ca.ToUpperInvariant()),"CA unico case insensitive");
   check(PortfolioRules.Band(null)=="ND"&&PortfolioRules.Band(100000)=="100k - 300k","faixas MC");
   profileToken.Mint=null;profileToken.Honey=null;profileToken.BuyTax=null;profileToken.SellTax=null;
   var altResponse=new JavaScriptSerializer().DeserializeObject("{\"token\":{\"address\":\""+ca+"\"},\"pairAddress\":\""+pair+"\",\"pair\":{\"chainId\":\"56\"},\"simulationSuccess\":true,\"honeypotResult\":{\"isHoneypot\":false},\"simulationResult\":{\"buyTax\":1,\"sellTax\":2}}");
   PublicApi.ParseAlternative(profileToken,altResponse);
   check(profileToken.RecentAlt&&profileToken.EffectiveHoney==0&&profileToken.EffectiveSellTax==2,"fonte alternativa com par e impostos");
   check(PaperProfile.SecurityGate(profileToken,45,10).Contains("mint"),"fonte alternativa nao libera mint desconhecido");
   profileToken.Mint=0;check(PaperProfile.SecurityGate(profileToken,45,10)==null,"complemento de campos sem inventar permissoes");
   profileToken.AltCritical=true;check(PaperProfile.SecurityGate(profileToken,45,10)=="Alerta critico contrato","alerta alternativo bloqueia");
   profileToken.Pair=other;check(!profileToken.RecentAlt&&!profileToken.EffectiveSellTax.HasValue,"nao reutiliza evidencia de outro par");
   bool badAlt=false;try{PublicApi.ParseAlternative(profileToken,altResponse);}catch{badAlt=true;}check(badAlt,"rejeita par alternativo diferente");
   var proofToken=new Token{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Seen=now,Price=1,Liquidity=10000,SecuritySeen=now,Honey=0,Mint=0,Blacklist=0,CannotSell=0,BuyTax=1,SellTax=1,Dev=1};
   proofToken.HolderVerified=new HolderProof{Address=ca,Pair=pair,Dex="dex",Seen=now,State="Verificado",Top=30,CreatorBalance=1,OtherContracts=5};
   check(PaperProfile.SecurityGate(proofToken,45,10)==null&&proofToken.EffectiveTop==30,"holder confirmado no RPC");
   proofToken.HolderVerified.OtherContracts=55;check(PaperProfile.SecurityGate(proofToken,45,10)!=null,"contratos nao classificados concentrados");proofToken.HolderVerified.OtherContracts=5;
   proofToken.Mint=null;check(PaperProfile.SecurityGate(proofToken,45,10).Contains("mint"),"RPC nao presume permissao segura");proofToken.Mint=0;
   proofToken.HolderVerified.Pair=other;check(!proofToken.EffectiveTop.HasValue,"prova de outro par nao aprova");proofToken.HolderVerified.Pair=pair;
   proofToken.ConfirmedPrice=new PriceProof{Address=ca,Pair=pair,Dex="dex",Seen=now,State="Preco corroborado (bruto)",Primary=1,Secondary=1,PrimaryLiq=10000,SecondaryLiq=10000};
   check(MultiEvidence.QuoteGate(proofToken)==null,"cotacao dupla valida");proofToken.Price=1.3;check(MultiEvidence.QuoteGate(proofToken)!=null,"desvio apos verificacao bloqueado");proofToken.Price=1;
   check(WatchRules.Cross(proofToken,new SecondaryQuote{Price=1,Liquidity=1000,Seen=now})=="Divergencia de liquidez","divergencia liquidez");
   check(MultiEvidence.UInt256("0x"+new string('0',62)+"ff")==255&&MultiEvidence.UInt256("0x")==null,"uint ABI estrito");
   check(MultiEvidence.WordAddress("0x"+new string('0',24)+ca.Substring(2))==ca&&MultiEvidence.CodeResult("0x")&&!MultiEvidence.CodeResult("0x0"),"endereco e codigo ABI");
   check(!MultiEvidence.BalanceMatches(200,100,10000)&&MultiEvidence.BalanceMatches(101,100,10000),"saldo divergente detectado");
   var flat=new Observation{Address=ca,Pair=pair,Dex="dex",Source=o.Source,Engine=ObservationResearch.CurrentEngine,Time=o.Time,QuoteSeen=o.QuoteSeen,Price=2,Liquidity=10000};ObservationResearch.Attempt(flat,30,now,quote,null);check(flat.Return30==0&&!ObservationResearch.GoodState(flat.State30),"preco igual sinalizado");
   var extreme=new Observation{Address=ca,Pair=pair,Dex="dex",Source=o.Source,Engine=ObservationResearch.CurrentEngine,Time=o.Time,QuoteSeen=o.QuoteSeen,Price=1,Liquidity=10000};quote.Price=.001;ObservationResearch.Attempt(extreme,30,now,quote,null);check(extreme.Return30< -99&&!ObservationResearch.GoodState(extreme.State30),"extremo preservado e sinalizado");
   var later=new Observation{Address=ca,Pair=pair,Dex="dex",Source=o.Source,Engine=ObservationResearch.CurrentEngine,Time=now.AddMinutes(-120),QuoteSeen=now.AddMinutes(-120),Price=1,Liquidity=10000};quote.Price=1.2;ObservationResearch.Attempt(later,120,now,quote,null);check(later.Return120.HasValue&&Math.Abs(later.Return120.Value-20)<.0001,"retorno 120min");
   check(DiagnosticsLog.Cell("=cmd").StartsWith("\"'=")&&DiagnosticsLog.Cell(-10d)=="\"-10\"","CSV protege formulas e conserva numero negativo");
   check(DiagnosticsLog.Endpoint("https://api.dexscreener.com/tokens/v1/bsc/"+ca+"?key=private") == "/tokens/v1/bsc/{id}","endpoint sem query ou credencial");
   var st=ShadowStudy.Start("Moderado",wt,"Bloqueio teste","cfg",5,.06,.8,1,40,20,now);wt.BuyTax=wt.SellTax=1;wt.SecuritySeen=now;
   wt.Seen=now.AddMinutes(5);wt.Price=1.2;st.Apply(wt,wt.Seen);check(st.Raw.ContainsKey("5")&&st.Net["5"]==null&&st.Gap,"shadow bruto sem impostos e lacuna explicita");
   wt.Seen=now.AddMinutes(15);wt.Pair=other;st.Apply(wt,wt.Seen);check(!st.Raw.ContainsKey("15"),"shadow rejeita outro par");
   st.Apply(null,now.AddMinutes(126));check(st.Complete&&st.Quality["15"]=="Sem cotacao na janela"&&st.Barrier.StartsWith("Indeterminado"),"shadow expira sem inventar retorno");
   var shadowSer=new JavaScriptSerializer();var shadowCopy=shadowSer.Deserialize<ShadowStudy>(shadowSer.Serialize(st));check(shadowCopy.Quality["15"]=="Sem cotacao na janela"&&shadowCopy.Id==st.Id,"persistencia shadow");
   // ZIP round trip with .NET runtime used by updater.
   var zr=Path.Combine(Path.GetTempPath(),"bnb-diag-test-"+Guid.NewGuid().ToString("N"));try{Directory.CreateDirectory(Path.Combine(zr,"src"));File.WriteAllText(Path.Combine(zr,"src","test.csv"),"a,b\n1,2");DiagnosticZip.Create(Path.Combine(zr,"src"),Path.Combine(zr,"data.zip"));DiagnosticZip.Extract(Path.Combine(zr,"data.zip"),Path.Combine(zr,"out"));check(File.ReadAllText(Path.Combine(zr,"out","test.csv"))=="a,b\n1,2","ZIP roundtrip");}finally{if(Directory.Exists(zr))Directory.Delete(zr,true);}
   var archiveRoot=Path.Combine(Path.GetTempPath(),"bnb-v54-test-"+Guid.NewGuid().ToString("N"));
   try{var list=new List<Observation>();for(int i=0;i<1700;i++)list.Add(new Observation{Address=ca,Time=now.AddMinutes(-60).AddMilliseconds(i),Price=1});var expired=new Observation{Address=ca,Time=now.AddHours(-4),Price=1};list.Add(expired);
    check(ObservationArchive.MoveFinished(archiveRoot,list,now)==1&&list.Count==1700,"arquivo preserva mais de 1500 pendentes");list.Add(expired);check(ObservationArchive.MoveFinished(archiveRoot,list,now)==1&&ObservationArchive.All(archiveRoot,list).Count()==1701,"arquivo idempotente apos reinicio");
   }finally{if(Directory.Exists(archiveRoot))Directory.Delete(archiveRoot,true);}
   return passed+" testes deterministicos aprovados. Sem rede, sem transacoes, sem garantia de rentabilidade.";
  }

  static void SelfTest(){ResearchTests.Run();MainForm.RecoveryTest();MainForm.RegressionTest();MainForm.ReplayCaptureTest();ReplayTests.Run();FailureTests();MainForm.TestLayout();
   using(var a=new NumericUpDown{Value=5,DecimalPlaces=2})using(var mirrorTest=new NumericUpDown{DecimalPlaces=2}){
    int changes=0;MainForm.BindAmount(a,mirrorTest,delegate{changes++;});if(mirrorTest.Value!=5||changes!=0)throw new Exception("valor inicial");
    mirrorTest.Value=3.75m;if(a.Value!=3.75m||changes!=1)throw new Exception("entrada do painel");a.Value=10;if(mirrorTest.Value!=10||changes!=2)throw new Exception("entrada do paper");}
   if(!MainForm.MatchesSearch(new Token{Address="0xAbC"}," abc ")||MainForm.MatchesSearch(new Token{Symbol="BNB"},"xyz"))throw new Exception("busca local");
   using(var g=new DataGridView{AllowUserToAddRows=false,ReadOnly=true}){
    g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Token",SortMode=DataGridViewColumnSortMode.NotSortable});
    g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Opportunity",SortMode=DataGridViewColumnSortMode.Programmatic,ValueType=typeof(double)});
    g.Rows.Add("low",9d);g.Rows.Add("high",100d);g.Rows.Add("mid",55d);g.Rows[1].Tag="high-tag";
    MainForm.SortOpportunityGrid(g,false);if(Convert.ToDouble(g.Rows[0].Cells[1].Value)!=100||Convert.ToString(g.Rows[0].Tag)!="high-tag"||Convert.ToDouble(g.Rows[2].Cells[1].Value)!=9)throw new Exception("Falha na ordenacao decrescente.");
    MainForm.SortOpportunityGrid(g,true);if(Convert.ToDouble(g.Rows[0].Cells[1].Value)!=9||Convert.ToDouble(g.Rows[2].Cells[1].Value)!=100||Convert.ToString(g.Rows[2].Tag)!="high-tag")throw new Exception("Falha na ordenacao crescente.");
   }
   var t=new Token{Liquidity=50000,Volume=40000,Change=30,Top=0,Dev=0,BuyTax=0,SellTax=0,Honey=0,RecentRecipients=0,ChainSeen=DateTime.UtcNow};
   if(t.Score!=100||t.Coverage!=100)throw new Exception("Falha no score legado.");
   t.Seen=DateTime.UtcNow;t.SecuritySeen=DateTime.UtcNow;t.Price=1;t.Mint=0;t.Blacklist=0;t.CannotSell=0;t.Buys=10;t.Sells=0;t.VolumeGrowth=100;t.PeakBlockRecipients=0;
   if(t.Opportunity!=100||t.DataCoverage!=100||t.Risk!=0)throw new Exception("Falha nos indices V3.");
   var candles=new List<Candle>();for(int i=0;i<12;i++)candles.Add(new Candle{Time=i*60,Open=1+i,High=2+i,Low=.5+i,Close=1.5+i,Volume=10+i});ChartResearch.Analyze(t,candles);t.Bars=candles.GroupBy(x=>x.Time).Select(x=>x.First()).OrderBy(x=>x.Time).ToArray();if(t.Structure!="Alta HH/HL"||t.CandleCount!=12||t.VolumeRatio<=1)throw new Exception("Falha no teste grafico V4.");
   var words=Enumerable.Repeat(new string('0',64),12).ToArray();words[0]="2".PadLeft(64,'0');words[1]="5c952063c7fc8610ffdb798152d69f0b9550762b".PadLeft(64,'0');words[11]="1".PadLeft(64,'0');
   var sample=new Token();PublicApi.DecodeMigration(sample,"0x"+string.Concat(words));if(sample.Migrated!=true)throw new Exception("Falha ABI migration V4.");words[11]=new string('0',64);PublicApi.DecodeMigration(sample,"0x"+string.Concat(words));if(sample.Migrated!=false)throw new Exception("Falha ABI curve V4.");
   var cal=new Book();for(int i=0;i<20;i++)cal.History.Add(new Trade{CalibrationKey="a",OutcomeWin=i<15});
   var cs=MainForm.Stats(cal,"a");if(cs.N!=20||cs.Wins!=15||cs.Lower>=75||cs.Lower<=0||MainForm.Stats(cal,"b").N!=0)throw new Exception("Falha na calibracao.");

   t.Honey=1;if(t.Score!=0||t.Risk!=100||!t.Blocked)throw new Exception("Falha no bloqueio honeypot.");
   if(!PublicApi.IsAddress("0x0000000000000000000000000000000000000001")||PublicApi.IsAddress("0x123"))throw new Exception("Falha no CA.");
   if(!BraveReader.IsPulse("https://axiom.trade/pulse?chain=bnb")||BraveReader.IsPulse("https://axiom.trade.evil.example/pulse")||BraveReader.IsPulse("https://axiom.trade/account"))throw new Exception("Falha na verificacao Pulse.");
   var ser=new JavaScriptSerializer();var b=new Book();b.Positions.Add(new Position{Address="test",Cost=5,Qty=2});var round=ser.Deserialize<Book>(ser.Serialize(b));if(round.Cash!=100||round.Positions.Count!=1||round.Positions[0].Cost!=5)throw new Exception("Falha no armazenamento.");
  }
  [STAThread]static void Main(string[] args){if(args.Contains("--self-test-quiet")){try{SelfTest();Environment.ExitCode=0;}catch(Exception e){Console.Error.WriteLine(e.ToString());Environment.ExitCode=1;}return;}if(args.Contains("--self-test")){try{SelfTest();MessageBox.Show("Auto-teste OK: score, filtro critico, CA, URL e persistencia.","BNB Agent");}catch(Exception e){MessageBox.Show(e.Message,"Auto-teste falhou");Environment.ExitCode=1;}return;}ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);Application.ThreadException+=delegate(object sender,System.Threading.ThreadExceptionEventArgs e){MainForm.Crash("Interface",e.Exception);};AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){var x=e.ExceptionObject as Exception;if(x!=null)MainForm.Crash("Encerramento",x);};TaskScheduler.UnobservedTaskException+=delegate(object sender,UnobservedTaskExceptionEventArgs e){MainForm.Crash("Tarefa",e.Exception);e.SetObserved();};Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);bool created;using(var instance=new System.Threading.Mutex(true,"BNBIntelligenceAgentSingleDesktop",out created)){if(!created){MessageBox.Show("Outra instância do agente está aberta. Use a janela existente.");return;}try{Application.Run(new MainForm());}finally{instance.ReleaseMutex();}}}}
}
