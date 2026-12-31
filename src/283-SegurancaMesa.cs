using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // The numbers of one network since the program began. Reasons = why it refused or waited, by the name of the check.
 public sealed class SafetyTotals {public string Chain;public int Approved,Refused,Waiting,Repeated,Errors;public string LastError;public DateTime LastAt;public readonly Dictionary<string,int> Refusals=new Dictionary<string,int>(),Doubts=new Dictionary<string,int>();}

 // The desk that the cycle asks. It waits for the internet and never throws because of a source.
 public sealed class SafetyDesk:ISafetyDesk {
  public const int Keep=400,AgainSeconds=60,RefusedMinutes=10,FreshSeconds=10,HeldSeconds=60;public const long Quota=62914560;
  // folder(chain) = where the lines go. nodes and clock change only in the tests.
  readonly Func<string,string> folder;readonly Func<string,NetNode[]> nodes;readonly Func<DateTime> utc;readonly object gate=new object(),disk=new object();
  sealed class Seat {public NetAccess Look,Hold;public readonly Dictionary<string,DateTime> Big=new Dictionary<string,DateTime>(StringComparer.Ordinal);public SafetyTotals Totals;}
  sealed class Memory {public SafetyVerdict Verdict;public DateTime At;public bool Held;public string Symbol;}
  readonly Dictionary<string,Seat> seats=new Dictionary<string,Seat>(StringComparer.Ordinal);readonly Dictionary<string,Memory> last=new Dictionary<string,Memory>(StringComparer.Ordinal);
  public string Fault{get;private set;}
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
   SafetyVerdict v;string error=null;var watch=System.Diagnostics.Stopwatch.StartNew();
   try{
    if(quote!=null&&!key.Equals(quote.Key))v=Empty(key,"a cotação é de outro mercado");
    else{var access=new SafetyAccess{Net=held?seat.Hold:seat.Look,Study=held?StudiesP2.Positions:StudiesP2.Operate(key.Chain),Priority=priority};v=key.Chain==Chains.Solana?new SolanaSafety(access,seat.Big).Audit(key,quote):new EthereumSafety(access,seat.Big).Audit(key,quote);}
   }catch(Exception e){error=e.GetType().Name;v=Empty(key,"falha interna na auditoria: "+error);}
   lock(gate){
    if(last.Count>=Keep)foreach(var old in last.OrderBy(x=>x.Value.At).Take(Keep/4).Select(x=>x.Key).ToArray())last.Remove(old);last[id]=new Memory{Verdict=v,At=now,Held=held,Symbol=quote==null?null:quote.Symbol};foreach(var x in seat.Big.Where(x=>x.Value<now).Select(x=>x.Key).ToArray())lock(seat.Big)seat.Big.Remove(x);
    var t=seat.Totals;t.LastAt=now;if(error!=null){t.Errors++;t.LastError=error;}if(!held){if(v.State==SafetyState.Approved)t.Approved++;else{bool no=v.State==SafetyState.Refused;if(no)t.Refused++;else t.Waiting++;var to=no?t.Refusals:t.Doubts;foreach(var c in v.Checks.Where(c=>c.State==(no?SafetyMark.Failed:SafetyMark.Unknown))){int n;to.TryGetValue(c.Title,out n);to[c.Title]=n+1;}}}
   }
   Write(key,quote,v,held,now,watch.ElapsedMilliseconds);return v;
  }
  // A copy for the window and for the report.
  public SafetyTotals Totals(string chain){lock(gate){var t=seats[chain].Totals;var c=new SafetyTotals{Chain=chain,Approved=t.Approved,Refused=t.Refused,Waiting=t.Waiting,Repeated=t.Repeated,Errors=t.Errors,LastError=t.LastError,LastAt=t.LastAt};foreach(var x in t.Refusals)c.Refusals[x.Key]=x.Value;foreach(var x in t.Doubts)c.Doubts[x.Key]=x.Value;return c;}}
  public sealed class Seen {public AssetKey Key;public string Symbol;public SafetyVerdict Verdict;public DateTime At;public bool Held;}
  public Seen[] Recent(string chain,int most){lock(gate)return last.Values.Where(m=>m.Verdict.Asset!=null&&m.Verdict.Asset.Chain==chain).OrderByDescending(m=>m.At).Take(most).Select(m=>new Seen{Key=m.Verdict.Asset,Symbol=m.Symbol,Verdict=m.Verdict,At=m.At,Held=m.Held}).ToArray();}

  // ---- One line for each audit, with every check, so a purchase or a refusal can be explained later. Only public data of the market.
  public const string Header="data_utc,rede,ativo,mercado,dex,simbolo,uso,regras,estado,imposto_compra_pct,imposto_venda_pct,ms,verificacoes";
  static string Cell(object x){string s=x is double?((double)x).ToString("0.######",CultureInfo.InvariantCulture):Convert.ToString(x,CultureInfo.InvariantCulture)??"";s=s.Replace("\r"," ").Replace("\n"," ");if(s.Length>0&&"=+-@".IndexOf(s[0])>=0)s="'"+s;return s.IndexOfAny(new[]{',','"',';'})<0?s:"\""+s.Replace("\"","\"\"")+"\"";}
  public static string StateName(SafetyState s){return s==SafetyState.Approved?"aprovado":s==SafetyState.Refused?"recusado":"aguardando";}
  static string MarkName(SafetyMark m){return m==SafetyMark.Passed?"passou":m==SafetyMark.Failed?"falhou":"desconhecido";}
  static string Line(AssetKey k,NetQuote q,SafetyVerdict v,bool held,DateTime now,long ms){
   string checks=string.Join(" | ",v.Checks.Select(c=>c.Key+"="+MarkName(c.State)+": "+(c.Text??c.Why)+(c.Value.HasValue?" ["+c.Value.Value.ToString("0.######",CultureInfo.InvariantCulture)+"]":"")+(c.Block.HasValue?" @"+c.Block:"")+(c.Source==null?"":" ("+c.Source+")")));
   return string.Join(",",new object[]{now.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture),k.Chain,k.Address,k.Pair,k.Dex,q==null?null:q.Symbol,held?"posicao":"compra",v.Rules,StateName(v.State),v.BuyTaxPct,v.SellTaxPct,ms,checks}.Select(Cell));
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
