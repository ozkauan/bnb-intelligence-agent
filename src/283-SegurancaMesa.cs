using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // The numbers of one network since the program began. Reasons = why it refused or waited, by the name of the check.
 public sealed class SafetyTotals {public string Chain;public int Approved,Refused,Waiting,Repeated,Errors;public string LastError;public DateTime LastAt;public readonly Dictionary<string,int> Refusals=new Dictionary<string,int>(),Doubts=new Dictionary<string,int>();}

 // How many different tokens reached each check, and how each one ended there. The newest audit of a token replaces the one before, so nobody counts twice.
 public sealed class SafetyStep {public string Rules,Key,Title;public int Reached,Passed,Failed,Unknown;}
 public sealed class SafetyFunnel {
  public const int Keep=5000;sealed class Row {public string Rules;public string[] Keys;public int[] Ends;public long Order;} // 0 = not reached, 1 = passed, 2 = failed, 3 = no proof
  readonly Dictionary<string,Row> rows=new Dictionary<string,Row>(StringComparer.Ordinal);readonly Dictionary<string,string> titles=new Dictionary<string,string>(StringComparer.Ordinal);long order;public int Dropped;public int Count{get{return rows.Count;}}
  public const string NotAsked="não consultado";
  static int End(SafetyMark m,string why){return m==SafetyMark.Passed?1:m==SafetyMark.Failed?2:why!=null&&why.StartsWith(NotAsked,StringComparison.Ordinal)?0:3;}
  public void Add(string asset,string rules,SafetyCheck[] checks){foreach(var c in checks)titles[c.Key]=c.Title;Put(asset,rules,checks.Select(c=>c.Key).ToArray(),checks.Select(c=>End(c.State,c.Why)).ToArray());}
  void Put(string asset,string rules,string[] keys,int[] ends){if(!rows.ContainsKey(asset)&&rows.Count>=Keep){foreach(var old in rows.OrderBy(x=>x.Value.Order).Take(Keep/5).Select(x=>x.Key).ToArray())rows.Remove(old);Dropped+=Keep/5;}rows[asset]=new Row{Rules=rules,Keys=keys,Ends=ends,Order=++order};}
  // The steps in the order in which the audit asks. Different rules never share a count.
  public SafetyStep[] Steps(){
   var all=new List<SafetyStep>();foreach(var g in rows.Values.GroupBy(r=>r.Rules).OrderBy(g=>g.Key,StringComparer.Ordinal)){var keys=g.OrderByDescending(r=>r.Keys.Length).First().Keys.Concat(g.SelectMany(r=>r.Keys)).Distinct().ToArray();
    foreach(var k in keys){var ends=g.Select(r=>{int i=Array.IndexOf(r.Keys,k);return i<0?0:r.Ends[i];}).ToArray();string t;all.Add(new SafetyStep{Rules=g.Key,Key=k,Title=titles.TryGetValue(k,out t)?t:k,Reached=ends.Count(x=>x>0),Passed=ends.Count(x=>x==1),Failed=ends.Count(x=>x==2),Unknown=ends.Count(x=>x==3)});}}return all.ToArray();
  }
  // The same count out of the files, which go further back than the memory of one session. Only the audits for a purchase count. A line that cannot be read is counted in bad.
  static readonly System.Text.RegularExpressions.Regex mark=new System.Text.RegularExpressions.Regex(@"(?:^| \| )([a-z0-9_]+)=(passou|falhou|desconhecido)(?: \([a-z]+\))?: ",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
  public static SafetyFunnel Read(IEnumerable<string> lines,out int bad){
   var f=new SafetyFunnel();bad=0;foreach(var line in lines){if(line.Length==0||line.TrimStart('\uFEFF').StartsWith("data_utc,",StringComparison.Ordinal))continue;var c=Cells(line);if(c.Count<13){bad++;continue;}if(c[6]!="compra")continue;string text=c[12];var m=mark.Matches(text).Cast<System.Text.RegularExpressions.Match>().ToArray();if(m.Length==0){bad++;continue;}
    f.Put(c[1]+"|"+c[2],c[7],m.Select(x=>x.Groups[1].Value).ToArray(),m.Select(x=>x.Groups[2].Value=="passou"?1:x.Groups[2].Value=="falhou"?2:string.CompareOrdinal(text,x.Index+x.Length,NotAsked,0,NotAsked.Length)==0?0:3).ToArray());}return f;
  }
  internal static List<string> Cells(string line){var to=new List<string>();var b=new StringBuilder();bool inside=false;for(int i=0;i<line.Length;i++){char x=line[i];if(inside){if(x!='"')b.Append(x);else if(i+1<line.Length&&line[i+1]=='"'){b.Append('"');i++;}else inside=false;}else if(x=='"'&&b.Length==0)inside=true;else if(x==','){to.Add(b.ToString());b.Clear();}else b.Append(x);}to.Add(b.ToString());return to;}
 }

 // The desk that the cycle asks. It waits for the internet and never throws because of a source.
 public sealed class SafetyDesk:ISafetyDesk {
  public const int Keep=400,AgainSeconds=60,RefusedMinutes=10,FreshSeconds=10,HeldSeconds=60;public const long Quota=62914560;
  // folder(chain) = where the lines go. nodes and clock change only in the tests.
  readonly Func<string,string> folder;readonly Func<string,NetNode[]> nodes;readonly Func<DateTime> utc;readonly object gate=new object(),disk=new object();
  sealed class Seat {public NetAccess Look,Hold;public readonly Dictionary<string,DateTime> Big=new Dictionary<string,DateTime>(StringComparer.Ordinal);public SafetyTotals Totals;public readonly SafetyPast Past=new SafetyPast();public readonly SafetyFunnel Funnel=new SafetyFunnel();}
  sealed class Memory {public SafetyVerdict Verdict;public DateTime At;public bool Held;public string Symbol;}
  readonly Dictionary<string,Seat> seats=new Dictionary<string,Seat>(StringComparer.Ordinal);readonly Dictionary<string,Memory> last=new Dictionary<string,Memory>(StringComparer.Ordinal);
  public string Fault{get;private set;}
  // Hears each audit that was really made, with what it read. Who listens works later and never delays or changes the verdict.
  internal Action<AssetKey,SafetyVerdict,SafetyLeft,bool> Made;
  public static NetNode[] Nodes(string chain){return chain==Chains.Solana?SolanaAdapter.Public():EthereumAdapter.Public();}
  public SafetyDesk(Func<string,string> folder,Func<string,NetNode[]> nodes=null,Func<DateTime> utc=null){
   this.folder=folder;this.nodes=nodes??Nodes;this.utc=utc??(()=>DateTime.UtcNow);SafetySources.Register();
   foreach(var c in StudiesP2.Networks){var info=Chains.Find(c);seats[c]=new Seat{Look=new NetAccess(info,StudiesP2.Operate(c),this.nodes(c)),Hold=new NetAccess(info,StudiesP2.Positions,this.nodes(c)),Totals=new SafetyTotals{Chain=c}};}
  }
  public string RulesOf(string chain){return SafetyRules.Of(chain);}
  // why = the search for purchases stops for a while. What is already bought is never left without its audit.
  public void Pause(string chain,string why){Seat s;if(seats.TryGetValue(chain,out s))s.Look.Stopped=why;}
  public void Stop(){foreach(var s in seats.Values)s.Look.Stopped=s.Hold.Stopped="o programa está fechando";}
  static string Id(AssetKey k,bool held){return (held?"p|":"c|")+k.Chain+"|"+k.Address+"|"+k.Pair;}
  SafetyVerdict Empty(AssetKey key,string why){var s=new SafetySheet(key,key==null||!seats.ContainsKey(key.Chain)?"":RulesOf(key.Chain),"auditoria=Auditoria");s.Doubt("auditoria",why);return s.Close();}
  public SafetyVerdict Last(AssetKey key){if(key==null)return null;lock(gate){Memory a,b;last.TryGetValue(Id(key,false),out a);last.TryGetValue(Id(key,true),out b);return a==null?b==null?null:b.Verdict:b==null||a.At>=b.At?a.Verdict:b.Verdict;}}
  // An old answer is returned while asking again would teach nothing: a refusal lasts ten minutes, and a doubt one minute. It never approves after its time, because the verdict has its own end.
  bool Still(Memory m,bool held,DateTime now){double s=(now-m.At).TotalSeconds;return s>=0&&s<(held?HeldSeconds:m.Verdict.State==SafetyState.Refused?RefusedMinutes*60:m.Verdict.State==SafetyState.Waiting?AgainSeconds:FreshSeconds);}
  public SafetyVerdict Audit(AssetKey key,NetQuote quote,StudyPriority priority){
   Seat seat;if(key==null||!seats.TryGetValue(key.Chain,out seat))return Empty(key,"rede sem auditoria nesta versão");bool held=priority<=StudyPriority.Position;string id=Id(key,held);var now=utc();Memory m;
   lock(gate)if(last.TryGetValue(id,out m)&&Still(m,held,now)){seat.Totals.Repeated++;return m.Verdict;}
   SafetyVerdict v;SafetyLeft left=null;string error=null;var watch=System.Diagnostics.Stopwatch.StartNew();
   try{
    if(quote!=null&&!key.Equals(quote.Key))v=Empty(key,"a cotação é de outro mercado");
    else{var access=new SafetyAccess{Net=held?seat.Hold:seat.Look,Study=held?StudiesP2.Positions:StudiesP2.Operate(key.Chain),Priority=priority,Past=seat.Past};left=access.Left;v=key.Chain==Chains.Solana?new SolanaSafety(access,seat.Big).Audit(key,quote):new EthereumSafety(access,seat.Big).Audit(key,quote);}
   }catch(Exception e){error=e.GetType().Name;v=Empty(key,"falha interna na auditoria: "+error);}
   lock(gate){if(!held)seat.Funnel.Add(key.AssetId,v.Rules,v.Checks);
    if(last.Count>=Keep)foreach(var old in last.OrderBy(x=>x.Value.At).Take(Keep/4).Select(x=>x.Key).ToArray())last.Remove(old);last[id]=new Memory{Verdict=v,At=now,Held=held,Symbol=quote==null?null:quote.Symbol};foreach(var x in seat.Big.Where(x=>x.Value<now).Select(x=>x.Key).ToArray())lock(seat.Big)seat.Big.Remove(x);
    var t=seat.Totals;t.LastAt=now;if(error!=null){t.Errors++;t.LastError=error;}if(!held){if(v.State==SafetyState.Approved)t.Approved++;else{bool no=v.State==SafetyState.Refused;if(no)t.Refused++;else t.Waiting++;var to=no?t.Refusals:t.Doubts;foreach(var c in v.Checks.Where(c=>c.State==(no?SafetyMark.Failed:SafetyMark.Unknown))){int n;to.TryGetValue(c.Title,out n);to[c.Title]=n+1;}}}
   }
   Write(key,quote,v,held,now,watch.ElapsedMilliseconds);var made=Made;if(made!=null&&left!=null)try{made(key,v,left,held);}catch(Exception e){lock(gate){seat.Totals.Errors++;seat.Totals.LastError="indicadores: "+e.GetType().Name;}}return v;
  }
  public SafetyStep[] Funnel(string chain){lock(gate)return seats[chain].Funnel.Steps();}
  // A copy for the window and for the report.
  public SafetyTotals Totals(string chain){lock(gate){var t=seats[chain].Totals;var c=new SafetyTotals{Chain=chain,Approved=t.Approved,Refused=t.Refused,Waiting=t.Waiting,Repeated=t.Repeated,Errors=t.Errors,LastError=t.LastError,LastAt=t.LastAt};foreach(var x in t.Refusals)c.Refusals[x.Key]=x.Value;foreach(var x in t.Doubts)c.Doubts[x.Key]=x.Value;return c;}}
  public sealed class Seen {public AssetKey Key;public string Symbol;public SafetyVerdict Verdict;public DateTime At;public bool Held;}
  public Seen[] Recent(string chain,int most){lock(gate)return last.Values.Where(m=>m.Verdict.Asset!=null&&m.Verdict.Asset.Chain==chain).OrderByDescending(m=>m.At).Take(most).Select(m=>new Seen{Key=m.Verdict.Asset,Symbol=m.Symbol,Verdict=m.Verdict,At=m.At,Held=m.Held}).ToArray();}

  // ---- One line for each audit, with every check, so a purchase or a refusal can be explained later. Only public data of the market.
  public const string Header="data_utc,rede,ativo,mercado,dex,simbolo,uso,regras,estado,imposto_compra_pct,imposto_venda_pct,ms,verificacoes,criador";
  static string Cell(object x){string s=x is double?((double)x).ToString("0.######",CultureInfo.InvariantCulture):Convert.ToString(x,CultureInfo.InvariantCulture)??"";s=s.Replace("\r"," ").Replace("\n"," ");if(s.Length>0&&"=+-@".IndexOf(s[0])>=0)s="'"+s;return s.IndexOfAny(new[]{',','"',';'})<0?s:"\""+s.Replace("\"","\"\"")+"\"";}
  public static string StateName(SafetyState s){return s==SafetyState.Approved?"aprovado":s==SafetyState.Refused?"recusado":"aguardando";}
  static string MarkName(SafetyMark m){return m==SafetyMark.Passed?"passou":m==SafetyMark.Failed?"falhou":"desconhecido";}
  static string Line(AssetKey k,NetQuote q,SafetyVerdict v,bool held,DateTime now,long ms){
   string checks=string.Join(" | ",v.Checks.Select(c=>c.Key+"="+MarkName(c.State)+" ("+SafetyNature.Of(c)+"): "+(c.Text??c.Why)+(c.Value.HasValue?" ["+c.Value.Value.ToString("0.######",CultureInfo.InvariantCulture)+"]":"")+(c.Block.HasValue?" @"+c.Block:"")+(c.Source==null?"":" ("+c.Source+")")));
   return string.Join(",",new object[]{now.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture),k.Chain,k.Address,k.Pair,k.Dex,q==null?null:q.Symbol,held?"posicao":"compra",v.Rules,StateName(v.State),v.BuyTaxPct,v.SellTaxPct,ms,checks,v.Creator}.Select(Cell));
  }
  void Write(AssetKey k,NetQuote q,SafetyVerdict v,bool held,DateTime now,long ms){
   try{lock(disk){string dir=folder(k.Chain),name="laudos-"+now.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".csv",path=Path.Combine(dir,name);Directory.CreateDirectory(dir);bool made=!File.Exists(path);
    if(made){var all=new DirectoryInfo(dir).GetFiles("laudos-*.csv").OrderBy(f=>f.Name,StringComparer.Ordinal).ToList();long sum=all.Sum(f=>f.Length);while(all.Count>0&&sum>Quota*3/4){sum-=all[0].Length;all[0].Delete();all.RemoveAt(0);}}
    else if(new FileInfo(path).Length>Quota/4){Fault="limite de espaço do dia: os laudos seguem valendo, sem registro em arquivo";return;}
    using(var f=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite|FileShare.Delete)){var b=new UTF8Encoding(false).GetBytes((made?"\uFEFF"+Header+"\r\n":"")+Line(k,q,v,held,now,ms)+"\r\n");f.Write(b,0,b.Length);}Fault=null;}}
   catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="os laudos não foram gravados: "+e.GetType().Name;}
  }
 }
}
