using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // One reading of one pool, copied from what the program already received. Nothing in this file asks anything.
 public sealed class PoolSight {public AssetKey Asset;public string Symbol,Creator;public DateTime At;public double? Price,Liquidity,Cap,Volume,Buys,Sells,Age,SellTax;public bool Empty;}
 public sealed class TrailMark {public DateTime At;public double Price,Liquidity;public double? Volume,Buys,Sells;}

 // Stayed = still had its liquidity near the end of the two hours. Emptied = the source showed it almost empty twice. Unknown is an answer, and it is never counted as Stayed.
 public enum CaseEnd {Open,Stayed,Emptied,Unknown}
 // The history of one pool, from the first time that it had liquidity to evaluate. It is what the signals learn from, and what measures them.
 public sealed class ForensicCase {
  public string Id,Chain,Address,Pair,Dex,Symbol="",Creator="",Funder="",Family="",Why="";public string[] Buyers{get{return buyers;}set{buyers=value;Codes=value.Select(x=>x.GetHashCode()).ToArray();}}string[] buyers=new string[0];internal int[] Codes=new int[0];public DateTime Opened,Healthy;public DateTime? Fell,Ended,Proven;public CaseEnd End;
  public double Liquidity,Peak;public double? Age,Ratio,Buys,Sells,Turn; // the first evaluable reading: it never changes afterwards
  // For each signal, when it could first be judged and when it first fired. Only a pool that still had its liquidity can start one.
  public Dictionary<string,DateTime> Judged=new Dictionary<string,DateTime>(StringComparer.Ordinal),Fired=new Dictionary<string,DateTime>(StringComparer.Ordinal);
  internal readonly List<TrailMark> Trail=new List<TrailMark>();internal double? Tax,TaxNow;internal DateTime Looked,NextTold;internal int Told;
  // What the readings of this session said. After the program was closed there is a gap, so nothing that needs every reading is judged.
  internal bool Resumed;internal DateTime? Sold;internal double MostBuys,Root,RootBefore,RootLast;internal int Reads,SellReads,Jumps;
  // The name to compare, and the first reading in the scale of the comparison. Kept because each new pool is compared with thousands.
  string named,key;internal string Named{get{if(named!=Symbol){named=Symbol;key=(Symbol??"").Trim().ToLowerInvariant();}return key;}}
  double[] scale;internal double[] Scale{get{return scale??(scale=new[]{Log(Liquidity),Log(Ratio),Log(Age),Log(Buys),Log(Sells),Log(Turn*100)});}}static double Log(double? x){return x>=0?Math.Log10(1+x.Value):double.NaN;}
  public AssetKey Asset{get{return new AssetKey(Address,Pair,Dex,Chain);}}
  public bool Closed{get{return End!=CaseEnd.Open;}}
  public bool Decided{get{return End==CaseEnd.Stayed||End==CaseEnd.Emptied;}}
  public double Elapsed(DateTime now){return (now-Opened).TotalMinutes;}
  // How long the liquidity lasted, up to the first reading without it.
  public double? Life{get{return End==CaseEnd.Emptied&&Fell.HasValue?(double?)(Fell.Value-Opened).TotalMinutes:null;}}
 }

 public sealed class CaseBook {
  public const string Rules="casos-1",FileName="casos.ndjson",OpenName="abertos.ndjson";public const int WindowMinutes=120,NearEnd=96,MostOpen=3000,MostClosed=8000,KeepDays=60,TrailMarks=24;public const double Least=5000,Gone=.10,Whole=.50;
  readonly string folder;readonly Dictionary<string,ForensicCase> open=new Dictionary<string,ForensicCase>(StringComparer.Ordinal);readonly Dictionary<string,ForensicCase> closed=new Dictionary<string,ForensicCase>(StringComparer.Ordinal);readonly List<ForensicCase> waiting=new List<ForensicCase>();
  public int Damaged{get;private set;}public string Fault{get;private set;}public int Lost{get;private set;}
  ForensicCase[] ended;public CaseBook(string path){folder=path;}
  public ICollection<ForensicCase> Open{get{return open.Values;}}
  // In the order in which each end became known.
  public ForensicCase[] Ended{get{return ended??(ended=closed.Values.OrderBy(c=>c.Ended).ToArray());}}
  // The ends that were known before that moment, of the same chain, never of the pool itself. Unknown ones are there for whoever needs how long they were seen.
  public ForensicCase[] Past(ForensicCase c,DateTime moment){return Ended.Where(x=>x.Ended<moment&&x.Chain==c.Chain&&x.Id!=c.Id).ToArray();}
  public ForensicCase Find(string key){ForensicCase c;return open.TryGetValue(key,out c)||closed.TryGetValue(key,out c)?c:null;}

  // Returns the case when this reading may be judged by the signals: the pool is open and still has its liquidity.
  public ForensicCase See(PoolSight q){
   string key=q.Asset.ToString();ForensicCase c;if(closed.ContainsKey(key))return null;bool full=!q.Empty&&q.Price>0&&q.Liquidity>0;
   if(!open.TryGetValue(key,out c)){
    if(!full||q.Liquidity<Least)return null;if(open.Count>=MostOpen){Lost++;return null;}
    open[key]=c=new ForensicCase{Id=key,Chain=q.Asset.Chain,Address=q.Asset.Address,Pair=q.Asset.Pair,Dex=q.Asset.Dex,Opened=q.At,Healthy=q.At,Liquidity=q.Liquidity.Value,Peak=q.Liquidity.Value,Age=q.Age>=0?q.Age:null,Ratio=q.Cap>0?q.Cap/q.Liquidity:null,Buys=q.Buys,Sells=q.Sells,Turn=q.Volume>=0?q.Volume/q.Liquidity:null};
   }else if(q.At<=c.Healthy||c.Fell.HasValue&&q.At<=c.Fell)return null;
   if(!string.IsNullOrEmpty(q.Symbol))c.Symbol=q.Symbol;if(c.Creator==""&&PublicApi.IsAddress(q.Creator))c.Creator=q.Creator.ToLowerInvariant();if(q.SellTax.HasValue){c.Tax=c.Tax??q.SellTax;c.TaxNow=q.SellTax;}
   if(q.Empty||q.Liquidity<=Gone*c.Peak){if(!c.Fell.HasValue)c.Fell=q.At;else Close(c,CaseEnd.Emptied,q.At,"duas leituras com "+(100*Gone).ToString("0",CultureInfo.InvariantCulture)+"% da maior liquidez ou menos");return null;}
   if(!full)return null;c.Peak=Math.Max(c.Peak,q.Liquidity.Value);if(q.Liquidity<Whole*c.Peak)return null;c.Fell=null;c.Healthy=q.At;c.Reads++;if(q.Sells.HasValue){c.SellReads++;if(q.Sells>0)c.Sold=q.At;}c.MostBuys=Math.Max(c.MostBuys,q.Buys??0);
   // In a pool of constant product, liquidity over the square root of the price does not move with trades: it moves when liquidity enters or leaves, and a little with BNB.
   double root=q.Liquidity.Value/Math.Sqrt(q.Price.Value);if(c.RootLast>0&&Math.Abs(root/c.RootLast-1)>.05)c.Jumps++;c.RootLast=root;c.RootBefore=c.Root;c.Root=Math.Max(c.Root,root);
   var last=c.Trail.LastOrDefault();if(last==null||last.Price!=q.Price||last.Liquidity!=q.Liquidity||last.Volume!=q.Volume||last.Buys!=q.Buys||last.Sells!=q.Sells){c.Trail.Add(new TrailMark{At=q.At,Price=q.Price.Value,Liquidity=q.Liquidity.Value,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells});if(c.Trail.Count>TrailMarks)c.Trail.RemoveAt(0);}
   return c;
  }
  // Two operators agreed on the chain. It is worth more than any quote, and it may come before or after the end by the quotes.
  public void Prove(string key,DateTime known){ForensicCase c;if(open.TryGetValue(key,out c)){c.Proven=known;if(!c.Fell.HasValue)c.Fell=known;Close(c,CaseEnd.Emptied,known,"colapso confirmado por dois operadores");}else if(closed.TryGetValue(key,out c)&&!c.Proven.HasValue&&(known-c.Opened).TotalMinutes<=WindowMinutes){c.Proven=known;waiting.Add(c);}}
  public void Tick(DateTime now){
   foreach(var c in open.Values.Where(c=>c.Elapsed(now)>=WindowMinutes||now<c.Opened).ToArray())
    if(now<c.Opened)Close(c,CaseEnd.Unknown,c.Opened,"o relógio voltou");else if(c.Fell.HasValue)Close(c,CaseEnd.Unknown,now,"queda sem segunda leitura");else if((c.Healthy-c.Opened).TotalMinutes>=NearEnd)Close(c,CaseEnd.Stayed,now,"ainda com liquidez perto do fim das duas horas");else Close(c,CaseEnd.Unknown,now,"sem leitura com liquidez perto do fim das duas horas");
  }
  void Close(ForensicCase c,CaseEnd end,DateTime at,string why){c.End=end;c.Ended=at;c.Why=why;c.Trail.Clear();open.Remove(c.Id);closed[c.Id]=c;ended=null;waiting.Add(c);if(closed.Count>MostClosed)foreach(var old in Ended.Take(closed.Count-MostClosed*9/10).ToArray()){closed.Remove(old.Id);ended=null;}}

  // ---- The disk: one line for each end, and a small file with what is still open. The last line of a case wins.
  static readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
  internal static string Line(ForensicCase c){
   var d=new Dictionary<string,object>{{"v",1},{"rede",c.Chain},{"ca",c.Address},{"par",c.Pair},{"dex",c.Dex},{"nome",c.Symbol},{"inicio",History.Text(c.Opened)},{"cheio",History.Text(c.Healthy)},{"fim",c.End.ToString()},{"motivo",c.Why},{"liquidez",c.Liquidity},{"maior",c.Peak},{"julgados",Hours(c.Judged)},{"sinais",Hours(c.Fired)}};
   Action<string,object> put=(k,v)=>{if(v!=null&&!"".Equals(v))d[k]=v;};put("criador",c.Creator);put("financiador",c.Funder);put("familia",c.Family);if(c.Buyers.Length>0)put("compradores",string.Join(" ",c.Buyers));put("queda",c.Fell.HasValue?History.Text(c.Fell.Value):null);put("fim_utc",c.Ended.HasValue?History.Text(c.Ended.Value):null);put("comprovado",c.Proven.HasValue?History.Text(c.Proven.Value):null);put("idade",c.Age);put("razao",c.Ratio);put("compras",c.Buys);put("vendas",c.Sells);put("giro",c.Turn);return js.Serialize(d);
  }
  static Dictionary<string,object> Hours(Dictionary<string,DateTime> d){return d.ToDictionary(x=>x.Key,x=>(object)History.Text(x.Value));}
  internal static ForensicCase Read(string line){
   var d=js.Deserialize<Dictionary<string,object>>(line);Func<string,string> s=k=>{object v;return d.TryGetValue(k,out v)?v as string??"":"";};Func<string,double?> n=k=>{object v;return d.TryGetValue(k,out v)&&v!=null?(double?)Convert.ToDouble(v,CultureInfo.InvariantCulture):null;};
   Func<string,DateTime?> t=k=>{var v=History.Time(s(k));return v==DateTime.MinValue?(DateTime?)null:v;};if(n("v")!=1||!t("inicio").HasValue||!t("cheio").HasValue||!(n("liquidez")>0))throw new FormatException();
   var key=new AssetKey(s("ca"),s("par"),s("dex"),s("rede"));var c=new ForensicCase{Id=key.ToString(),Chain=key.Chain,Address=key.Address,Pair=key.Pair,Dex=key.Dex,Symbol=s("nome"),Creator=s("criador"),Funder=s("financiador"),Family=s("familia"),Why=s("motivo"),Opened=t("inicio").Value,Healthy=t("cheio").Value,Fell=t("queda"),Ended=t("fim_utc"),Proven=t("comprovado"),End=(CaseEnd)Enum.Parse(typeof(CaseEnd),s("fim")),Liquidity=n("liquidez").Value,Peak=n("maior")??n("liquidez").Value,Age=n("idade"),Ratio=n("razao"),Buyers=s("compradores").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries),Buys=n("compras"),Sells=n("vendas"),Turn=n("giro")};
   if(c.Closed!=c.Ended.HasValue)throw new FormatException();
   foreach(var x in new[]{new{Name="julgados",To=c.Judged},new{Name="sinais",To=c.Fired}}){object v;var rows=d.TryGetValue(x.Name,out v)?v as Dictionary<string,object>:null;if(rows!=null)foreach(var r in rows){var at=History.Time(r.Value as string);if(at!=DateTime.MinValue)x.To[r.Key]=at;}}
   return c;
  }
  public void Load(DateTime now){
   if(folder==null)return;
   try{
    int lines=0;foreach(var name in new[]{OpenName,FileName}){string path=Path.Combine(folder,name);if(!File.Exists(path)&&File.Exists(path+".bak"))File.Copy(path+".bak",path);if(!File.Exists(path))continue;
     using(var r=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite),Encoding.UTF8)){string l;while((l=r.ReadLine())!=null){if(l.Length==0)continue;if(name==FileName)lines++;ForensicCase c;try{c=Read(l);}catch(Exception){Damaged++;continue;}if(c.Closed){open.Remove(c.Id);closed[c.Id]=c;}else{c.Resumed=true;open[c.Id]=c;}}}}
    foreach(var c in closed.Values.Where(c=>now-c.Ended.Value>TimeSpan.FromDays(KeepDays)).ToArray())closed.Remove(c.Id);ended=null;if(closed.Count>MostClosed)foreach(var c in Ended.Take(closed.Count-MostClosed).ToArray())closed.Remove(c.Id);ended=null;
    if(lines>closed.Count+200||Damaged>0)Replace(FileName,Ended);
   }catch(Exception e){Fault=e.GetType().Name;} // nothing is written over a file that could not be read
  }
  void Replace(string name,IEnumerable<ForensicCase> rows){string path=Path.Combine(folder,name),tmp=path+".tmp";using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))using(var w=new StreamWriter(f,new UTF8Encoding(false))){foreach(var c in rows)w.Write(Line(c)+"\n");w.Flush();f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);}
  // Text of what has to be written, taken with the lock of the study. The writing itself waits for the disk outside of it.
  public sealed class Draft {internal ForensicCase[] Ends;internal string[] Lines,Open;}
  public Draft Take(){var x=new Draft{Ends=waiting.ToArray(),Lines=waiting.Select(Line).ToArray(),Open=open.Values.Select(Line).ToArray()};waiting.Clear();return x;}
  public bool Write(Draft x){
   if(folder==null||Fault!=null&&Fault!="disco")return false;
   try{
    if(x.Lines.Length>0){string path=Path.Combine(folder,FileName);using(var f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){bool cut=false;if(f.Length>0){f.Seek(-1,SeekOrigin.End);cut=f.ReadByte()!='\n';}f.Seek(0,SeekOrigin.End);var b=new UTF8Encoding(false).GetBytes((cut?"\n":"")+string.Join("\n",x.Lines)+"\n");f.Write(b,0,b.Length);f.Flush(true);}x.Lines=new string[0];x.Ends=new ForensicCase[0];}
    string at=Path.Combine(folder,OpenName),tmp=at+".tmp";File.WriteAllText(tmp,string.Join("\n",x.Open)+"\n",new UTF8Encoding(false));if(File.Exists(at))File.Replace(tmp,at,at+".bak");else File.Move(tmp,at);Fault=null;return true;
   }catch(Exception){Fault="disco";return false;}
  }
  public void Return(Draft x){waiting.InsertRange(0,x.Ends);if(waiting.Count>MostClosed)waiting.RemoveRange(0,waiting.Count-MostClosed);}
  public long Disk(){return folder==null||!Directory.Exists(folder)?0:new DirectoryInfo(folder).GetFiles().Sum(f=>f.Length);}
 }
}
