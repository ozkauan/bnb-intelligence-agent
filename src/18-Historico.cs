using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // ---- The permanent journal: the facts that must survive every update, apart from the detailed logs, which are hundreds of times larger and have a limit of space.
 // One text file for each month, only appended. Each line holds the hash of its own content and the hash of the line before it, so a line that was
 // changed, cut or taken away is found. All the writing is done by one background task: the screen and the engine only leave the event in a queue.
 public sealed class HistoryStore {
  // One file. Rows and Bytes cover only complete lines.
  public sealed class Segment {public string Name="",FirstHash="",LastHash="",From="",To="";public long Bytes,Rows,FirstSeq,LastSeq,PackedBytes;public bool Packed;public List<string> Cohorts=new List<string>(),Builds=new List<string>();}
  // A place in the journal. Everything up to Seq is before it. Ready waits for what was in the queue.
  public sealed class Cut {internal readonly TaskCompletionSource<bool> Done=new TaskCompletionSource<bool>();public long Seq;public string Hash="";internal Dictionary<string,long> Sizes=new Dictionary<string,long>();public bool Ready(int ms=30000){return Done.Task.Wait(ms)&&Done.Task.Result;}}
  readonly object gate=new object(),files=new object();readonly string dir;readonly Queue<object> queue=new Queue<object>();bool working,loaded,failing;DateTime retryAt;
  readonly List<Segment> segments=new List<Segment>();readonly HashSet<string> ids=new HashSet<string>(StringComparer.Ordinal);readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
  readonly List<string> problems=new List<string>();long seq,bytes,rows,repeated,lost;string last="",issue;
  public const int QueueLimit=200000;internal int Limit=QueueLimit;internal static Func<string,bool> Broken; // only the tests set it: the disk refuses this file
  internal Func<DateTime> Clock=()=>DateTime.UtcNow;
  // Called by the background task for every stored event, first the ones already in the files and then the new ones.
  internal Action<HistoryEvent> Seen;
  // Only for work given to After: at that moment every earlier event is stored.
  public bool Has(string id){lock(gate)return ids.Contains(id);}
  public string Last{get{lock(gate)return last;}}
  public long LastSeq{get{lock(gate)return seq;}}
  public int Files{get{lock(gate)return segments.Count;}}
  public HistoryStore(string folder){dir=folder;}
  // One file for each day, for records that are many. Days that ended are compressed as soon as the next one begins, and when the program opens only the last
  // days are read and checked: an older compressed day enters by its line in the index, which holds its size and its hashes.
  readonly int recent;const string IndexFile="indice.json";public HistoryStore(string folder,int days){dir=folder;recent=Math.Max(1,days);}
  // Room taken on the disk, compressed files included.
  public long Disk(){long n=0;if(Directory.Exists(dir))foreach(var f in new DirectoryInfo(dir).GetFiles())try{n+=f.Length;}catch(FileNotFoundException){}return n;}
  public string Folder{get{return dir;}}
  public bool Loaded{get{lock(gate)return loaded;}}
  public long Rows{get{lock(gate)return rows;}}
  public long Bytes{get{lock(gate)return bytes;}}
  public long Repeated{get{lock(gate)return repeated;}}
  public int Waiting{get{lock(gate)return queue.Count;}}
  // Null = the last writing was accepted by the disk.
  public string Issue{get{lock(gate)return lost>0?(issue==null?"":issue+" ")+lost+" eventos não couberam na fila.":issue;}}
  public string[] Problems{get{lock(gate)return problems.ToArray();}}

  // ---- Writing
  // The same Id is stored once. False only when the queue is full, after a very long failure of the disk.
  public bool Add(HistoryEvent e){lock(gate){if(queue.Count>=Limit){lost++;return false;}queue.Enqueue(e);Wake();return true;}}
  // Work that must see every earlier event stored, in the same order as the events.
  public void After(Action<HistoryStore> work){lock(gate){queue.Enqueue(work);Wake();}}
  public Cut Mark(){var c=new Cut();lock(gate){queue.Enqueue(c);Wake();}return c;}
  public void Open(){lock(gate)Wake();}
  void Wake(){if(working)return;if(failing&&DateTime.UtcNow<retryAt)return;working=true;Task.Run(()=>Work());}
  // Writes what is waiting, for the closing of the program. False when the disk did not accept it in time.
  public bool Flush(int ms=60000){var c=Mark();return c.Ready(ms);}
  void Work(){
   try{
    if(!Loaded){Load();lock(gate)loaded=true;}
    while(true){
     var batch=new List<HistoryEvent>();object other=null;lock(gate){while(queue.Count>0&&batch.Count<500&&queue.Peek() is HistoryEvent)batch.Add((HistoryEvent)queue.Dequeue());if(batch.Count==0){if(queue.Count==0){working=false;failing=false;issue=null;return;}other=queue.Dequeue();}}
     if(batch.Count>0){try{Append(batch);}catch{lock(gate){var rest=queue.ToArray();queue.Clear();foreach(var x in batch)queue.Enqueue(x);foreach(var x in rest)queue.Enqueue(x);}throw;}continue;}
     var cut=other as Cut;if(cut!=null){lock(gate){cut.Seq=seq;cut.Hash=last;foreach(var s in segments)cut.Sizes[s.Name]=s.Bytes;}cut.Done.TrySetResult(true);continue;}
     try{((Action<HistoryStore>)other)(this);}catch(Exception e){lock(gate)problems.Add("Tarefa do histórico interrompida ("+e.GetType().Name+")");}
    }
   }catch(Exception e){lock(gate){working=false;failing=true;retryAt=DateTime.UtcNow.AddSeconds(10);issue="O histórico permanente não foi gravado ("+e.GetType().Name+"). Nova tentativa automática.";}
    // Someone may be waiting for a cut: the new attempt does not depend on another event arriving.
    Task.Delay(10100).ContinueWith(t=>{lock(gate)if(queue.Count>0)Wake();});}
  }
  string PathOf(string name){return Path.Combine(dir,name);}
  string Month(DateTime t){return "eventos-"+t.ToString(recent>0?"yyyyMMdd":"yyyyMM",CultureInfo.InvariantCulture)+".jsonl";}
  void Append(List<HistoryEvent> batch){
   Directory.CreateDirectory(dir);
   // A clock that goes back never reopens an old month: the files stay in the order of the writing.
   string name=Month(Clock());bool opened=false;var s=segments.LastOrDefault();if(s==null||string.CompareOrdinal(name,s.Name)>0&&!s.Packed||s.Packed){if(s!=null&&string.CompareOrdinal(name,s.Name)<=0)name=Next(s.Name);s=new Segment{Name=name};}
   var text=new StringBuilder();var next=new List<HistoryEvent>();long number=seq;string hash=last,first="";int again=0;var fresh=new HashSet<string>(StringComparer.Ordinal);
   foreach(var e in batch){
    if(string.IsNullOrEmpty(e.Id))e.Id=History.Hash(e.Type+"|"+e.At+"|"+e.Run.Session+"|"+js.Serialize(e.Data));if(ids.Contains(e.Id)||!fresh.Add(e.Id)){again++;continue;}
    e.Seq=++number;string body=js.Serialize(e),mine=History.Hash(hash+body);if(first=="")first=mine;text.Append("{\"hash\":\"").Append(mine).Append("\",\"anterior\":\"").Append(hash).Append("\",\"evento\":").Append(body).Append("}\n");hash=mine;next.Add(e);
   }
   if(next.Count>0)lock(files){
    var data=new UTF8Encoding(false).GetBytes(text.ToString());string path=PathOf(s.Name);
    using(var f=OpenToWrite(path)){
     if(Broken!=null&&Broken(s.Name))throw new IOException("teste");
     // What a failed attempt left after the last complete line is written over. It was never counted.
     if(f.Length>s.Bytes)f.SetLength(s.Bytes);else if(f.Length<s.Bytes)throw new IOException("arquivo do histórico menor do que o registrado");
     f.Position=s.Bytes;try{f.Write(data,0,data.Length);f.Flush(true);}catch{try{f.SetLength(s.Bytes);}catch{}throw;}
    }
    lock(gate){
     if(!segments.Contains(s)){s.FirstHash=first;s.FirstSeq=next[0].Seq;segments.Add(s);opened=segments.Count>1;}s.Bytes+=data.Length;bytes+=data.Length;s.LastHash=last=hash;s.LastSeq=seq=number;foreach(var e in next){ids.Add(e.Id);Count(s,e);}rows+=next.Count;
    }
   }
   lock(gate){repeated+=again;issue=null;failing=false;}if(Seen!=null)foreach(var e in next)Seen(e);if(opened&&recent>0)PackClosed();
  }
  string Next(string name){if(recent>0)return Month(DateTime.ParseExact(name.Substring(8,8),"yyyyMMdd",CultureInfo.InvariantCulture).AddDays(1));int y=int.Parse(name.Substring(8,4),CultureInfo.InvariantCulture),m=int.Parse(name.Substring(12,2),CultureInfo.InvariantCulture);return Month(new DateTime(y,m,1).AddMonths(1));}
  static void Count(Segment s,HistoryEvent e){s.Rows++;if(e.At.Length>0){if(s.From==""||string.CompareOrdinal(e.At,s.From)<0)s.From=e.At;if(string.CompareOrdinal(e.At,s.To)>0)s.To=e.At;}if(!s.Cohorts.Contains(e.Run.Cohort??""))s.Cohorts.Add(e.Run.Cohort??"");if(!s.Builds.Contains(e.Run.Build??""))s.Builds.Add(e.Run.Build??"");}

  // ---- Reading
  sealed class Line {public string Hash,Before,Body;public bool Good;}
  static Line Split(string text){
   const string a="{\"hash\":\"",b="\",\"anterior\":\"",c="\",\"evento\":";if(!text.StartsWith(a,StringComparison.Ordinal)||!text.EndsWith("}",StringComparison.Ordinal))return null;
   int i=text.IndexOf(b,StringComparison.Ordinal),j=i<0?-1:text.IndexOf(c,i,StringComparison.Ordinal);if(j<0||i-a.Length>64)return null;
   var l=new Line{Hash=text.Substring(a.Length,i-a.Length),Before=text.Substring(i+b.Length,j-i-b.Length),Body=text.Substring(j+c.Length,text.Length-1-j-c.Length)};l.Good=History.Hash(l.Before+l.Body)==l.Hash;return l;
  }
  // An antivirus or a backup program may hold the file for a moment: that is not a failure of the disk.
  static FileStream OpenToWrite(string path){for(int k=0;;k++)try{return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);}catch(IOException){if(k==9)throw;Task.Delay(100).Wait();}}
  static Stream OpenFile(string path){
   if(File.Exists(path))try{return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536);}catch(FileNotFoundException){} // compressed at this very moment
   return new GZipStream(new FileStream(path+".gz",FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,65536),CompressionMode.Decompress);
  }
  // Complete lines up to a size. The number of bytes of each line, with its end, comes with it.
  static IEnumerable<KeyValuePair<string,int>> Lines(Stream s,long limit,Action damaged=null){
   var buffer=new byte[65536];var line=new MemoryStream();long left=limit;
   while(left>0){int n;try{n=s.Read(buffer,0,(int)Math.Min(buffer.Length,left));}catch(Exception e){if(damaged==null||!(e is InvalidDataException||e is IOException))throw;damaged();yield break;}if(n<=0)break;left-=n;int from=0;
    for(int i=0;i<n;i++)if(buffer[i]==(byte)'\n'){line.Write(buffer,from,i-from);from=i+1;yield return new KeyValuePair<string,int>(Encoding.UTF8.GetString(line.GetBuffer(),0,(int)line.Length),(int)line.Length+1);line.SetLength(0);}
    line.Write(buffer,from,n-from);}
  }
  // Reads and checks the whole journal. It runs once, in the background, when the program opens: about one second for each year.
  void Load(){
   lock(gate){segments.Clear();ids.Clear();problems.Clear();seq=rows=bytes=0;last="";}if(!Directory.Exists(dir))return;
   string mask=recent>0?"eventos-????????.jsonl":"eventos-??????.jsonl";var known=Index();
   var names=Directory.GetFiles(dir,mask).Select(Path.GetFileName).Concat(Directory.GetFiles(dir,mask+".gz").Select(f=>Path.GetFileNameWithoutExtension(f))).Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   for(int k=0;k<names.Length;k++){
    string name=names[k],path=PathOf(name);bool plain=File.Exists(path);Segment old;
    if(!plain&&k<names.Length-recent&&known.TryGetValue(name,out old)&&old.PackedBytes==new FileInfo(path+".gz").Length){if(old.FirstSeq>seq+1)lock(gate)problems.Add(name+": faltam registros antes deste dia");last=old.LastHash;seq=Math.Max(seq,old.LastSeq);old.Packed=true;lock(gate){segments.Add(old);rows+=old.Rows;bytes+=old.Bytes;}continue;}
    var s=new Segment{Name=names[k],Packed=!plain};long number=0,bad=0,changed=0,holes=0;long total=0;
    using(var f=OpenFile(path))foreach(var x in Lines(f,long.MaxValue,plain?(Action)null:()=>{lock(gate)problems.Add(name+": o arquivo compactado está danificado. O que foi lido antes do dano continua valendo");})){
     total+=x.Value;number++;var l=Split(x.Key);HistoryEvent e=null;if(l!=null&&l.Good)try{e=js.Deserialize<HistoryEvent>(l.Body);}catch(Exception){}
     if(l==null||e==null||e.Run==null||e.Data==null){if(l!=null&&!l.Good)changed++;else bad++;if(l!=null){last=l.Hash;}continue;}
     if(l.Before!=last)holes++;last=l.Hash;if(s.FirstHash=="")s.FirstHash=l.Hash;if(s.FirstSeq==0)s.FirstSeq=e.Seq;s.LastSeq=Math.Max(s.LastSeq,e.Seq);seq=Math.Max(seq,e.Seq);lock(gate){if(!ids.Add(e.Id))repeated++;Count(s,e);}if(Seen!=null)Seen(e);
    }
    s.Bytes=total;s.LastHash=last;
    // The end of a line that was being written when the computer stopped. It goes to a file of its own and the journal continues after the last complete line.
    if(plain){long size=new FileInfo(path).Length;if(size>total){string keep=path+".sobra-"+Clock().ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture);lock(files){using(var f=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){f.Position=total;using(var o=File.Create(keep))f.CopyTo(o);f.SetLength(total);f.Flush(true);}}lock(gate)problems.Add(names[k]+": a última linha estava incompleta, com "+(size-total)+" bytes. Ela foi guardada à parte");}}
    lock(gate){segments.Add(s);rows+=s.Rows;bytes+=total;if(changed>0)problems.Add(names[k]+": "+changed+" linhas alteradas depois da gravação, fora das contas");if(bad>0)problems.Add(names[k]+": "+bad+" linhas ilegíveis, fora das contas");if(holes>0)problems.Add(names[k]+": "+holes+" pontos com linhas que faltam ou estão fora de ordem");}
   }
   PackClosed();
  }
  // Months that ended are compressed without loss. The original goes away only after the copy was read back and is equal.
  void PackClosed(){
   Segment[] old;lock(gate)old=segments.Take(Math.Max(0,segments.Count-1)).Where(s=>!s.Packed).ToArray();
   foreach(var s in old)try{string path=PathOf(s.Name),gz=path+".gz",tmp=gz+".tmp";lock(files){
    string before;using(var i=File.OpenRead(path))before=Sum(i);using(var i=File.OpenRead(path))using(var o=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){using(var z=new GZipStream(o,CompressionMode.Compress,true))i.CopyTo(z,65536);o.Flush(true);}
    string after;using(var i=File.OpenRead(tmp))using(var z=new GZipStream(i,CompressionMode.Decompress))after=Sum(z);if(after!=before)throw new IOException("cópia diferente");if(File.Exists(gz))File.Delete(gz);File.Move(tmp,gz);File.Delete(path);}lock(gate)s.Packed=true;}catch(IOException){}catch(UnauthorizedAccessException){}
   if(recent>0&&(old.Length>0||Files>1&&Index().Count<Files-1))SaveIndex();
  }
  // The index only saves time: without it, or with a size that does not match, the day is read again.
  Dictionary<string,Segment> Index(){try{if(recent>0&&File.Exists(PathOf(IndexFile)))return js.Deserialize<List<Segment>>(File.ReadAllText(PathOf(IndexFile))).ToDictionary(x=>x.Name,StringComparer.Ordinal);}catch(Exception){}return new Dictionary<string,Segment>();}
  void SaveIndex(){try{Segment[] all;lock(gate)all=segments.Where(x=>x.Packed).ToArray();foreach(var x in all)x.PackedBytes=new FileInfo(PathOf(x.Name)+".gz").Length;string text;lock(gate)text=js.Serialize(all);string tmp=PathOf(IndexFile)+".tmp";File.WriteAllText(tmp,text);if(File.Exists(PathOf(IndexFile)))File.Delete(PathOf(IndexFile));File.Move(tmp,PathOf(IndexFile));}catch(IOException){}catch(UnauthorizedAccessException){}}
  static string Sum(Stream s){using(var h=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(h.ComputeHash(s));}
  // Everything written before the call, file by file. One event is in memory at a time.
  public IEnumerable<HistoryEvent> Read(HistoryFilter filter=null,Cut upto=null,long after=0){
   filter=filter??new HistoryFilter();var cut=upto??Mark();if(!cut.Ready())throw new IOException("O histórico não respondeu.");Segment[] all;lock(gate)all=segments.ToArray();var reader=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
   string from=filter.From==DateTime.MinValue?"":History.Text(filter.From),to=filter.To==DateTime.MaxValue?"":History.Text(filter.To);var types=filter.Types==null?null:filter.Types.Select(t=>"\"Type\":\""+t+"\"").ToArray();
   foreach(var s in all){
    long size;if(!cut.Sizes.TryGetValue(s.Name,out size)||size==0||s.LastSeq<=after)continue;if(from!=""&&string.CompareOrdinal(s.To,from)<0||to!=""&&string.CompareOrdinal(s.From,to)>=0)continue;
    lock(gate)if(!string.IsNullOrEmpty(filter.Cohort)&&!s.Cohorts.Contains(filter.Cohort)||!string.IsNullOrEmpty(filter.Build)&&!s.Builds.Contains(filter.Build))continue;
    using(var f=OpenFile(PathOf(s.Name)))foreach(var x in Lines(f,size,s.Packed?()=>{}:(Action)null)){
     // The time is compared as text before anything is interpreted: a filter by period must not cost the reading of a year.
     if(from!=""||to!=""){int i=x.Key.IndexOf(AtMark,StringComparison.Ordinal);if(i>0&&x.Key.Length>i+AtMark.Length+28){if(from!=""&&string.CompareOrdinal(x.Key,i+AtMark.Length,from,0,28)<0||to!=""&&string.CompareOrdinal(x.Key,i+AtMark.Length,to,0,28)>=0)continue;}}
     if(types!=null&&types.Length>0&&!types.Any(t=>x.Key.IndexOf(t,StringComparison.Ordinal)>=0))continue;var l=Split(x.Key);if(l==null||!l.Good)continue;HistoryEvent e;try{e=reader.Deserialize<HistoryEvent>(l.Body);}catch(Exception){continue;}
     if(e==null||e.Run==null||e.Data==null||e.Seq<=after||e.Seq>cut.Seq||!filter.Has(e))continue;yield return e;
    }
   }
  }
  const string AtMark="\"At\":\"";
  public const string Header="seq,id,tipo,data_utc,origem,build,motor,sessao,configuracao,coorte,dados_json";
  // The journal as a table for the diagnostic packages.
  // again = earlier numbers that an export could not read. missing = what was asked for and is not in the table: a damaged line is told, never skipped in silence.
  public int Csv(string path,Cut cut,long after,DateTime until,List<long[]> again=null,List<long[]> missing=null){
   if(!cut.Ready())throw new IOException("O histórico não respondeu.");var want=(again??new List<long[]>()).Where(x=>x[0]<=after).Select(x=>new[]{x[0],Math.Min(x[1],after)}).ToList();long low=want.Count==0?after:Math.Min(after,want.Min(x=>x[0])-1);var got=new List<long[]>();
   int n=0;var w=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};using(var o=new StreamWriter(path,false,new UTF8Encoding(true))){o.WriteLine(Header);foreach(var e in Read(new HistoryFilter{To=until},cut,low)){if(e.Seq<=after&&!want.Any(x=>e.Seq>=x[0]&&e.Seq<=x[1]))continue;if(got.Count>0&&got[got.Count-1][1]+1==e.Seq)got[got.Count-1][1]=e.Seq;else got.Add(new[]{e.Seq,e.Seq});o.WriteLine(string.Join(",",new object[]{e.Seq,e.Id,e.Type,e.At,e.Origin,e.Run.Build,e.Run.Engine,e.Run.Session,e.Run.Config,e.Run.Cohort,new FullText(w.Serialize(e.Data))}.Select(DiagnosticsLog.Cell)));n++;}}
   if(missing!=null){if(cut.Seq>after)want.Add(new[]{after+1,cut.Seq});missing.AddRange(Holes(want,got));}return n;
  }
  // What was asked for and is not there. Both are lists of "from, to".
  public static List<long[]> Holes(IEnumerable<long[]> want,List<long[]> got){var missing=new List<long[]>();foreach(var x in want){long at=x[0];foreach(var g in got.Where(g=>g[1]>=x[0]&&g[0]<=x[1])){if(g[0]>at)missing.Add(new[]{at,g[0]-1});at=Math.Max(at,g[1]+1);}if(at<=x[1])missing.Add(new[]{at,x[1]});}return missing;}
  public static HistoryEvent FromRow(Dictionary<string,string> r,JavaScriptSerializer js){
   Func<string,string> get=k=>{string v;return r.TryGetValue(k,out v)?v:"";};return new HistoryEvent{Id=get("id"),Type=get("tipo"),At=get("data_utc"),Origin=get("origem"),Run=new RunContext{Build=get("build"),Engine=get("motor"),Session=get("sessao"),Config=get("configuracao"),Cohort=get("coorte")},Data=js.Deserialize<Dictionary<string,object>>(get("dados_json"))};
  }
  // A copy of every file, for the time before an import. The journal keeps working.
  public string Backup(string to){var cut=Mark();if(!cut.Ready())throw new IOException("O histórico não respondeu.");Directory.CreateDirectory(to);lock(files)foreach(var x in cut.Sizes)using(var i=OpenFile(PathOf(x.Key)))using(var o=new FileStream(Path.Combine(to,x.Key),FileMode.CreateNew,FileAccess.Write,FileShare.None)){i.CopyTo(o,65536);o.Flush(true);}return to;}
 }
}
