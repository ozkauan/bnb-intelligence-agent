using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 public enum AddressRole {Creator,Funder,Sniper,Linked}
 public enum TokenFate {Unknown,Active,Abandoned,Drained,Collapsed}
 // One line of the memory. Known = when the program knew it. A question about the past only sees what was known then.
 public sealed class AddressSeen {public string Address,Token,Source;public AddressRole Role;public long Block;public DateTime Known;}
 public sealed class FateSeen {public string Token,Source;public TokenFate Fate;public DateTime Known;}

 // What is remembered about addresses across tokens and restarts. A file of lines that only grows during the session, so a crash can lose at most the last line.
 // It is rewritten, smaller, only when the program opens. Everything has a limit, and the addresses that come back are the last to leave.
 public sealed class AddressMemory {
  public const int Schema=1,MaxRows=60000,MaxFates=20000,KeepDays=30,ManyTokens=50;public const string FileName="memoria-enderecos.ndjson";
  readonly object gate=new object();readonly string path;readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=1000000};
  readonly Dictionary<string,List<AddressSeen>> seen=new Dictionary<string,List<AddressSeen>>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,List<FateSeen>> fates=new Dictionary<string,List<FateSeen>>(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<string> tokens=new HashSet<string>(StringComparer.OrdinalIgnoreCase);readonly List<string> waiting=new List<string>();
  public int Rows{get;private set;}public int Damaged{get;private set;}public string Fault{get;private set;}public DateTime Since{get;private set;}public int Refused{get;private set;}
  public AddressMemory(string folder,DateTime now){path=folder==null?null:Path.Combine(folder,FileName);Since=now;Load(now);}

  static string Hour(DateTime t){return t.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss'Z'",CultureInfo.InvariantCulture);}
  string Line(AddressSeen x){return js.Serialize(new Dictionary<string,object>{{"v",Schema},{"t","e"},{"a",x.Address},{"c",x.Token},{"r",x.Role.ToString()},{"b",x.Block},{"k",Hour(x.Known)},{"s",x.Source}});}
  string Line(FateSeen x){return js.Serialize(new Dictionary<string,object>{{"v",Schema},{"t","d"},{"c",x.Token},{"f",x.Fate.ToString()},{"k",Hour(x.Known)},{"s",x.Source}});}
  void Load(DateTime now){
   if(path==null)return;
   try{
    // A rewrite that was interrupted leaves the previous file whole.
    if(!File.Exists(path)){if(File.Exists(path+".bak"))File.Copy(path+".bak",path);else return;}
    int lines=0;using(var r=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite),Encoding.UTF8)){string l;while((l=r.ReadLine())!=null){if(l.Length==0)continue;lines++;try{Take(l);}catch{Damaged++;}}}
    foreach(var k in seen.Values.SelectMany(v=>v).Select(v=>v.Known).Concat(fates.Values.SelectMany(v=>v).Select(v=>v.Known)))if(k<Since)Since=k;
    Prune(now);if(lines>Rows+fates.Values.Sum(v=>v.Count)+200||Damaged>0)Rewrite();else if(!Ends())File.AppendAllText(path,"\n");
   }catch(Exception e){Fault=e.GetType().Name;} // nothing is written over a file that could not be read
  }
  bool Ends(){using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){if(f.Length==0)return true;f.Seek(-1,SeekOrigin.End);return f.ReadByte()=='\n';}}
  void Take(string line){
   var d=js.Deserialize<Dictionary<string,object>>(line);Func<string,string> s=k=>{object v;return d.TryGetValue(k,out v)?Convert.ToString(v,CultureInfo.InvariantCulture):null;};if(Convert.ToInt32(d["v"],CultureInfo.InvariantCulture)>Schema)throw new FormatException();
   DateTime k0;if(!DateTime.TryParse(s("k"),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out k0)||!PublicApi.IsAddress(s("c")))throw new FormatException();
   if(s("t")=="d")Put(new FateSeen{Token=s("c"),Fate=(TokenFate)Enum.Parse(typeof(TokenFate),s("f")),Known=k0,Source=s("s")});
   else if(s("t")=="e"&&PublicApi.IsAddress(s("a")))Put(new AddressSeen{Address=s("a"),Token=s("c"),Role=(AddressRole)Enum.Parse(typeof(AddressRole),s("r")),Block=Convert.ToInt64(d["b"],CultureInfo.InvariantCulture),Known=k0,Source=s("s")});else throw new FormatException();
  }
  bool Put(AddressSeen x){List<AddressSeen> l;if(!seen.TryGetValue(x.Address,out l))seen[x.Address]=l=new List<AddressSeen>();if(l.Any(y=>y.Role==x.Role&&MultiEvidence.AddressEquals(y.Token,x.Token)))return false;l.Add(x);Rows++;if(x.Role==AddressRole.Creator)tokens.Add(x.Token);return true;}
  bool Put(FateSeen x){List<FateSeen> l;if(!fates.TryGetValue(x.Token,out l))fates[x.Token]=l=new List<FateSeen>();if(l.Count>0&&l[l.Count-1].Fate==x.Fate)return false;l.Add(x);while(l.Count>6)l.RemoveAt(1);return true;}
  void Prune(DateTime now){
   foreach(var a in seen.Keys.ToArray()){var l=seen[a];if(l.Count<2)l.RemoveAll(x=>now-x.Known>TimeSpan.FromDays(KeepDays));if(l.Count==0)seen.Remove(a);}
   Rows=seen.Values.Sum(l=>l.Count);if(Rows>=MaxRows)foreach(var a in seen.OrderBy(x=>x.Value.Count>1).ThenBy(x=>x.Value.Max(y=>y.Known)).Select(x=>x.Key).ToArray()){if(Rows<=MaxRows*9/10)break;Rows-=seen[a].Count;seen.Remove(a);}
   tokens.Clear();foreach(var x in seen.Values.SelectMany(l=>l))if(x.Role==AddressRole.Creator)tokens.Add(x.Token);
   foreach(var c in fates.Keys.ToArray())if(!tokens.Contains(c))fates.Remove(c);if(fates.Count>MaxFates)foreach(var c in fates.OrderBy(x=>x.Value.Max(y=>y.Known)).Select(x=>x.Key).Take(fates.Count-MaxFates).ToArray())fates.Remove(c);
  }
  void Rewrite(){
   string tmp=path+".tmp";using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))using(var w=new StreamWriter(f,new UTF8Encoding(false))){foreach(var x in seen.Values.SelectMany(l=>l).OrderBy(x=>x.Known))w.Write(Line(x)+"\n");foreach(var x in fates.Values.SelectMany(l=>l).OrderBy(x=>x.Known))w.Write(Line(x)+"\n");w.Flush();f.Flush(true);}
   if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
  }
  // An address of a service is never remembered as if it were one person.
  public bool Add(string address,AddressRole role,string token,long block,string source,DateTime now){
   if(!PublicApi.IsAddress(address)||!PublicApi.IsAddress(token)||AddressBook.KindOf(address)!=AddressKind.Unknown)return false;var x=new AddressSeen{Address=address.ToLowerInvariant(),Token=token.ToLowerInvariant(),Role=role,Block=block,Source=source,Known=now};
   lock(gate){if(Rows>=MaxRows){Prune(now);if(Rows>=MaxRows){Refused++;return false;}}if(!Put(x))return false;waiting.Add(Line(x));return true;}
  }
  public bool Fate(string token,TokenFate fate,string source,DateTime now){if(!PublicApi.IsAddress(token))return false;var x=new FateSeen{Token=token.ToLowerInvariant(),Fate=fate,Source=source,Known=now};lock(gate){if(!tokens.Contains(x.Token)||!Put(x))return false;waiting.Add(Line(x));return true;}}
  public bool Follows(string token){lock(gate)return token!=null&&tokens.Contains(token);}
  // Never in the thread of the window: it waits for the disk. What could not be written stays for the next time.
  public void Save(){
   if(path==null||Fault!=null&&Fault!="disco")return;string[] rows;lock(gate){if(waiting.Count==0)return;rows=waiting.ToArray();waiting.Clear();}
   try{using(var f=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read)){var b=new UTF8Encoding(false).GetBytes(string.Join("\n",rows)+"\n");f.Write(b,0,b.Length);f.Flush(true);}Fault=null;}catch(Exception){Fault="disco";lock(gate){waiting.InsertRange(0,rows);if(waiting.Count>MaxRows)waiting.RemoveRange(0,waiting.Count-MaxRows);}}
  }
  public int Waiting{get{lock(gate)return waiting.Count;}}

  // ---- Questions, always about a moment.
  public string[] Tokens(string address,AddressRole role,DateTime moment,string except){lock(gate){List<AddressSeen> l;return address!=null&&seen.TryGetValue(address,out l)?l.Where(x=>x.Role==role&&x.Known<=moment&&!MultiEvidence.AddressEquals(x.Token,except)).Select(x=>x.Token).Distinct(StringComparer.OrdinalIgnoreCase).ToArray():new string[0];}}
  // The worst thing known does not get better: a pool that was emptied and refilled was still emptied once.
  public TokenFate FateOf(string token,DateTime moment){lock(gate){List<FateSeen> l;if(token==null||!fates.TryGetValue(token,out l))return TokenFate.Unknown;var known=l.Where(x=>x.Known<=moment).ToArray();if(known.Length==0)return TokenFate.Unknown;var worst=known.Max(x=>x.Fate);return worst>=TokenFate.Drained?worst:known[known.Length-1].Fate;}}
  public static string Name(TokenFate f){switch(f){case TokenFate.Active:return "com negociação";case TokenFate.Abandoned:return "abandonado, sem negócios";case TokenFate.Drained:return "liquidez esvaziada, declarada pela fonte";case TokenFate.Collapsed:return "colapso de liquidez, confirmado na cadeia";default:return "desconhecido";}}
  public int Count(AddressRole role){lock(gate)return seen.Values.Count(l=>l.Any(x=>x.Role==role));}
  public KeyValuePair<string,string[]>[] Repeated(AddressRole role,int least,int take){lock(gate)return seen.Select(s=>new KeyValuePair<string,string[]>(s.Key,s.Value.Where(x=>x.Role==role).Select(x=>x.Token).Distinct(StringComparer.OrdinalIgnoreCase).ToArray())).Where(x=>x.Value.Length>=least&&x.Value.Length<ManyTokens).OrderByDescending(x=>x.Value.Length).ThenBy(x=>x.Key,StringComparer.Ordinal).Take(take).ToArray();}
 }

 // Follows the quotes that the program already receives, to know how each token of the memory ended. It never asks anything.
 public sealed class FateWatch {
  public const double EmptyShare=.01,LeastPeak=1000;public const int EmptyReads=3,EmptySeconds=60,QuietReads=5,QuietMinutes=30,Limit=4000;
  sealed class Track {public double Peak;public int Empty,Quiet;public DateTime EmptyAt,QuietAt,Last;public TokenFate Told;}
  readonly Dictionary<string,Track> tracks=new Dictionary<string,Track>(StringComparer.OrdinalIgnoreCase);
  // The fate that this quote reveals, or Unknown when it says nothing new. Repeated copies of one answer are one reading.
  public TokenFate See(string key,double? liquidity,double? volume,double? trades,bool frozen,DateTime at){
   Track t;if(!tracks.TryGetValue(key,out t)){if(tracks.Count>=Limit)foreach(var old in tracks.OrderBy(x=>x.Value.Last).Select(x=>x.Key).Take(Limit/10).ToArray())tracks.Remove(old);tracks[key]=t=new Track();}
   if(at<=t.Last)return TokenFate.Unknown;t.Last=at;
   if(liquidity.HasValue){if(liquidity>t.Peak)t.Peak=liquidity.Value;if(t.Peak>=LeastPeak&&liquidity<=EmptyShare*t.Peak){if(t.Empty++==0)t.EmptyAt=at;}else t.Empty=0;}
   if(volume==0&&trades==0&&!frozen){if(t.Quiet++==0)t.QuietAt=at;}else if(volume>0||trades>0)t.Quiet=0;
   var now=t.Empty>=EmptyReads&&(at-t.EmptyAt).TotalSeconds>=EmptySeconds?TokenFate.Drained:t.Quiet>=QuietReads&&(at-t.QuietAt).TotalMinutes>=QuietMinutes?TokenFate.Abandoned:volume>0&&trades>0&&t.Empty==0?TokenFate.Active:TokenFate.Unknown;
   if(now==TokenFate.Unknown||now==t.Told)return TokenFate.Unknown;t.Told=now;return now;
  }
 }
}
