using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // ---- How much disk the program uses, by network, and how long the configured limit lasts. It only measures: nothing is deleted here.
 // The pace is what the folder really grew between two measures, with the compression and with what each study removes by itself. Before three hours there is no pace, like in the space of the detailed logs, and no number is invented.
 public sealed class SpaceMeter {
  public const string File="armazenamento.json",Logs="diagnosticos-v57",Own="arquivos do programa";public const int KeepDays=7,LeastHours=3,MonthDays=30,Ahead=3650;public const double Together=1.5; // Together = hours. Two measures farther than this had the program closed between them
  public sealed class Sample {public DateTime At;public Dictionary<string,long> Cells;}
  sealed class State {public int V;public List<Sample> Samples;}
  public sealed class Row {public string Name;public double NowMb,DayMb,MonthMb;}
  readonly string path;readonly object gate=new object();List<Sample> samples=new List<Sample>();public string Fault{get;private set;}
  public SpaceMeter(string path){this.path=path;}

  // ---- Where each file counts. What is not of Solana or of Ethereum is of BNB Chain: its engine writes almost everything of the common records.
  public static string CellOf(string relative){
   var p=relative.Replace('\\','/').Split('/');if(p.Length<2)return Own;for(int i=0;i<p.Length-1;i++)if(Net(p[i])!=null)return string.Join("/",p.Take(i+1));return p[0]=="estudos-cadeia"&&p.Length>2?p[0]+"/"+p[1]:p[0];
  }
  public static string ChainOf(string cell){return Net(cell.Substring(cell.LastIndexOf('/')+1))??Chains.Bsc;}
  // A network may have more than one wallet, each in its folder: "ethereum-1500" is of Ethereum.
  static string Net(string name){int cut=name.IndexOf('-');string first=cut<0?name:name.Substring(0,cut);return Chains.Find(first)==null?null:first;}
  // The most that a study keeps of itself. Null = it has no limit that is known here.
  public static long? CapOf(string cell){
   int cut=cell.LastIndexOf('/');string parent=cut<0?"":cell.Substring(0,cut);if(Chains.Find(cell.Substring(cut+1))==null)return null;
   return parent==PostKeeper.Study?PostStore.MostBytes:parent=="estudos-cadeia/redes"?NetObserver.Quota:parent=="estudos-cadeia/redes-scanner"?NetScanner.Quota:parent=="estudos-cadeia/redes-seguranca"?SafetyDesk.Quota:(long?)null;
  }
  // A file that leaves while it is being counted does not stop the count.
  public static Dictionary<string,long> Measure(string folder){
   var all=new Dictionary<string,long>(StringComparer.Ordinal);string root=Path.GetFullPath(folder).TrimEnd('\\','/');var wait=new Stack<string>();wait.Push(root);
   while(wait.Count>0){string at=wait.Pop();FileInfo[] files;string[] inside;try{var d=new DirectoryInfo(at);files=d.GetFiles();inside=d.GetDirectories().Where(x=>(x.Attributes&FileAttributes.ReparsePoint)==0).Select(x=>x.FullName).ToArray();}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
    foreach(var f in files){long size;try{size=f.Length;}catch(IOException){continue;}string cell=CellOf(f.FullName.Substring(root.Length+1));long old;all.TryGetValue(cell,out old);all[cell]=old+size;}foreach(var d in inside)wait.Push(d);}
   return all;
  }

  // ---- The measures
  public void Load(){
   lock(gate){if(!System.IO.File.Exists(path))return;try{var s=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<State>(System.IO.File.ReadAllText(path));if(s!=null&&s.Samples!=null)samples=s.Samples.Where(x=>x!=null&&x.Cells!=null).Select(x=>{x.At=x.At.ToUniversalTime();return x;}).OrderBy(x=>x.At).ToList();}catch(Exception e){if(e is IOException||e is UnauthorizedAccessException)Fault="leitura falhou: "+e.GetType().Name;else samples=new List<Sample>();}}
  }
  public void Add(DateTime now,Dictionary<string,long> cells){
   lock(gate){samples.RemoveAll(s=>s.At>now||(now-s.At).TotalDays>KeepDays);samples.Add(new Sample{At=now,Cells=cells});
    try{Directory.CreateDirectory(Path.GetDirectoryName(path));PostStore.Put(path,new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(new State{V=1,Samples=samples}),true);Fault=null;}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="gravação falhou: "+e.GetType().Name;}}
  }
  public Sample Last{get{lock(gate)return samples.Count==0?null:samples[samples.Count-1];}}
  // Hours with the program open that the measures cover.
  public double Hours{get{lock(gate){double h=0;for(int i=1;i<samples.Count;i++){double gap=(samples[i].At-samples[i-1].At).TotalHours;if(gap<=Together)h+=gap;}return h;}}}
  static long Of(Sample s,string cell){long v;return s.Cells.TryGetValue(cell,out v)?v:0;}
  // Bytes in 24 hours of the program open. Null = there are not enough hours.
  public Dictionary<string,double> Pace(){double h=Hours;lock(gate){if(h<LeastHours)return null;var a=samples[0];var b=samples[samples.Count-1];return b.Cells.Keys.ToDictionary(k=>k,k=>Math.Max(0,Of(b,k)-Of(a,k))/h*24,StringComparer.Ordinal);}}
  static double After(string cell,long now,double pace,double days,long logs){double grown=now+pace*days;long? cap=cell==Logs?logs:CapOf(cell);return cap.HasValue?Math.Max(now,Math.Min(cap.Value,grown)):grown;}
  // What each network uses now, and what it would grow in a day and in a month. Null pace = the growth is not known yet, and the columns stay empty for who reads Paced.
  public bool Paced{get{return Pace()!=null;}}
  public Row[] Rows(long logs){
   var last=Last;if(last==null)return new Row[0];var pace=Pace();return new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum}.Select(c=>{
    var mine=last.Cells.Where(x=>ChainOf(x.Key)==c).ToArray();Func<double,double> grow=days=>pace==null?0:mine.Sum(x=>After(x.Key,x.Value,pace[x.Key],days,logs)-x.Value)/1048576;return new Row{Name=Chains.Find(c).Name,NowMb=mine.Sum(x=>(double)x.Value)/1048576,DayMb=grow(1),MonthMb=grow(MonthDays)};}).ToArray();
  }
  // Days until the whole folder reaches the limit. Null = not known, or not in ten years.
  public int? DaysLeft(long limit,long logs){var last=Last;var pace=Pace();if(last==null||pace==null)return null;for(int d=0;d<=Ahead;d++)if(last.Cells.Sum(x=>After(x.Key,x.Value,pace[x.Key],d,logs))>=limit)return d;return null;}
  // The room of the detailed logs, so that the whole folder fits in the limit that the person chose. The studies that have their own limit count with all of it. At least half stays with the logs.
  public static long LogRoom(long limit,Dictionary<string,long> cells){double others=cells.Where(x=>x.Key!=Logs).Sum(x=>(double)Math.Max(x.Value,CapOf(x.Key)??0));return (long)Math.Max(limit/2,Math.Min(limit,limit-others));}

  static string Mb(double v){return v<10?v.ToString("0.0",CultureInfo.InvariantCulture)+" MB":v>=10240?(v/1024).ToString("0.0",CultureInfo.InvariantCulture)+" GB":v.ToString("0",CultureInfo.InvariantCulture)+" MB";}
  public string Text(int gb,long logs){
   var b=new StringBuilder("ARMAZENAMENTO\r\n");long limit=gb*DiagnosticsLog.Limit;b.Append("Limite configurado: ").Append(gb).Append(" GB.\r\n");var last=Last;if(last==null)return b.Append("A primeira medida sai cerca de 10 minutos depois que o programa abre.\r\n").ToString();
   double hours=Hours;var rows=Rows(logs);bool paced=Paced;double total=rows.Sum(r=>r.NowMb);b.Append("Usado agora, com tudo o que o programa guarda: ").Append(Mb(total)).Append(" (").Append(Fmt.Pct(total*1048576/limit*100)).Append(" do limite).\r\n\r\n");
   foreach(var r in rows)b.Append(r.Name).Append(": ").Append(Mb(r.NowMb)).Append(paced?", mais "+Mb(r.DayMb)+" por dia e "+Mb(r.MonthMb)+" em "+MonthDays+" dias":"").Append("\r\n");
   if(!paced)b.Append("\r\nRitmo ainda sem medida: são ").Append(hours.ToString("0.0",CultureInfo.InvariantCulture)).Append(" h observadas, e o mínimo é ").Append(LeastHours).Append(" h.\r\n");
   else{int? days=DaysLeft(limit,logs);b.Append("Soma das três: mais ").Append(Mb(rows.Sum(r=>r.DayMb))).Append(" por dia e ").Append(Mb(rows.Sum(r=>r.MonthMb))).Append(" em ").Append(MonthDays).Append(" dias.\r\n\r\nMedido em ").Append(hours.ToString("0",CultureInfo.InvariantCulture)).Append(" h com o programa aberto. A conta supõe 24 h por dia ligado e o mesmo ritmo.\r\n");
    b.Append(!days.HasValue?"Nesse ritmo o limite não é alcançado, porque os estudos param no limite de cada um.\r\n":days==0?"O limite já foi alcançado.\r\n":"Nesse ritmo o limite é alcançado em cerca de "+days+(days==1?" dia":" dias")+".\r\n");}
   b.Append("\r\nOnde está o espaço:\r\n");foreach(var x in last.Cells.OrderByDescending(x=>x.Value).Take(12)){long? cap=x.Key==Logs?logs:CapOf(x.Key);b.Append("- ").Append(x.Key==Logs?"registros detalhados":x.Key).Append(": ").Append(Mb(x.Value/1048576.0)).Append(cap.HasValue?" de no máximo "+Mb(cap.Value/1048576.0):"").Append("\r\n");}
   return b.Append("\r\nOs registros comuns do programa contam na BNB Chain, porque quase todos vêm do motor dela. As cotações antigas das redes saem quando cada estudo chega ao seu limite. Operações, histórico e carteiras nunca são apagados por espaço.\r\n").ToString();
  }
 }

 public partial class MainForm {
  internal SpaceMeter room;DateTime roomNext;int roomGb;volatile bool roomBusy;
  internal string RoomText(){var m=room;return m==null?"ARMAZENAMENTO\r\nAinda sem medida.\r\n":m.Text(Prefs.LogsGb,DiagnosticsLog.Quota);}
  // Once an hour, in the background, and the first time some minutes after the opening, when the files of the last session were already compressed.
  internal void RoomTick(DateTime now){
   if(roomNext==DateTime.MinValue){roomNext=now.AddMinutes(10);return;}if(room!=null&&!roomBusy&&roomGb!=Prefs.LogsGb&&room.Last!=null)RoomFit(room.Last.Cells);if(now<roomNext||roomBusy)return;roomNext=now.AddHours(1);roomBusy=true;string root=folder;
   Task.Run(()=>{try{var m=room;if(m==null){m=new SpaceMeter(Path.Combine(root,PostKeeper.Study,SpaceMeter.File));m.Load();}var cells=SpaceMeter.Measure(root);m.Add(now,cells);room=m;RoomFit(cells);}catch(Exception e){DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Armazenamento",e.GetType().Name,"a próxima medida é em 1 h");}finally{roomBusy=false;}});
  }
  // The factory limit of 1 GB stays as it always was. From 2 GB on, the number that the person chose is the one of the whole folder.
  internal void RoomFit(Dictionary<string,long> cells){int gb=Prefs.LogsGb;roomGb=gb;if(gb<2)return;DiagnosticsLog.Quota=SpaceMeter.LogRoom(gb*DiagnosticsLog.Limit,cells);}
 }
}
