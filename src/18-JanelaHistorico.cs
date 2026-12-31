using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // What the program was when it last ran. A small file apart from the journal, because the next start needs it before anything else is read.
 public sealed class LastRun {
  public int Schema=1;public RunContext Run=new RunContext();public Dictionary<string,string> Parts=new Dictionary<string,string>(),Settings=new Dictionary<string,string>();public string Root="",At="",Key="";public bool Closed;
  public bool Whole(){return Run!=null&&Parts!=null&&Settings!=null&&!string.IsNullOrEmpty(Run.Session);}
 }

 // One session of the detailed logs, read from its own files. It is how the journal knows what ran before it existed.
 public sealed class SessionFacts {
  public sealed class Step {public DateTime At;public RunContext Run;public string Key="";public Dictionary<string,string> Settings=new Dictionary<string,string>();}
  public string Name;public DateTime Start,End;public bool ClosedWell;public List<Step> Steps=new List<Step>();
  public RunContext At(DateTime t){var s=Steps.LastOrDefault(x=>x.At<=t.AddSeconds(5))??Steps.FirstOrDefault();return s==null?new RunContext{Session=Name}:s.Run;}
  public static DateTime Begin(string name){DateTime t;return name!=null&&name.Length>=15&&DateTime.TryParseExact(name.Substring(0,15),"yyyyMMdd-HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out t)?t:DateTime.MinValue;}
  public static string[] Names(string root){return root==null||!Directory.Exists(root)?new string[0]:Directory.GetDirectories(root).Select(Path.GetFileName).Where(n=>Begin(n)!=DateTime.MinValue).OrderBy(n=>n,StringComparer.Ordinal).ToArray();}
  static LogFileRef[] Of(string root,string name,string kind){
   var dir=Path.Combine(root,name);return !Directory.Exists(dir)?new LogFileRef[0]:Directory.GetFiles(dir,kind+"*.csv*").Where(f=>f.EndsWith(".csv",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".csv.gz",StringComparison.OrdinalIgnoreCase)).Select(f=>{string n=Path.GetFileName(f);if(n.EndsWith(".gz",StringComparison.OrdinalIgnoreCase))n=n.Substring(0,n.Length-3);return new LogFileRef{Name=name+"/"+n,Path=f};}).Where(f=>f.Kind==kind).GroupBy(f=>f.Name).Select(g=>g.First()).OrderBy(f=>f.Part).ToArray();
  }
  public static SessionFacts Read(string root,string name){
   var s=new SessionFacts{Name=name,Start=Begin(name)};s.End=s.Start;
   foreach(var f in Of(root,name,"configuration_changes"))try{using(var r=new StreamReader(f.Open(),Encoding.UTF8)){string[] head=null;foreach(var row in CsvFile.Rows(r)){
     if(head==null){head=row;continue;}int k=Array.IndexOf(head,"config_key"),j=Array.IndexOf(head,"config_json");if(k<0||j<0||row.Length!=head.Length)continue;var at=History.Time(row[0]);if(at==DateTime.MinValue)continue;s.Steps.Add(StepOf(name,at,row[k],row[j]));if(at>s.End)s.End=at;}}}catch(IOException){}catch(InvalidDataException){}
   var last=Of(root,name,"system_health").LastOrDefault();if(last!=null)try{string line=Tail(last);if(line!=null){var c=DeltaReader.Split(line);var at=c.Length>2?History.Time(c[0]):DateTime.MinValue;if(at!=DateTime.MinValue){s.End=at>s.End?at:s.End;s.ClosedWell=c[2]=="Encerramento";}}}catch(IOException){}catch(InvalidDataException){}
   return s;
  }
  // The key holds every parameter of the engine, then the mode of the wallets, then four switches that change no rule.
  static Step StepOf(string session,DateTime at,string key,string json){
   var run=new RunContext{Session=session};var p=key.Split('|');bool whole=p.Length>6&&p.Skip(p.Length-4).All(x=>x=="True"||x=="False");run.Engine=p[0];string replay="";if(whole){replay=string.Join("|",p.Take(p.Length-5));run.Config=RunContext.ConfigId(replay,p[p.Length-5]);}
   var b=Regex.Match(json,"\"build\":(\\d+)");if(b.Success)run.Build=b.Groups[1].Value;var parts=Compatibility.Known(run.Build);if(parts!=null&&run.Config!="")run.Cohort=Compatibility.CohortId(run,parts);
   var step=new Step{At=at,Run=run,Key=replay};try{step.Settings=Flat(json);}catch(Exception){}return step;
  }
  public static Dictionary<string,string> Flat(string json){var d=new Dictionary<string,string>();Walk("",new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.DeserializeObject(json),d);foreach(var x in new[]{"time_utc","session","key","build","version"})d.Remove(x);return d;}
  static void Walk(string at,object o,Dictionary<string,string> to){
   var d=o as Dictionary<string,object>;if(d!=null){foreach(var x in d)Walk(at==""?x.Key:at+"."+x.Key,x.Value,to);return;}var a=o as object[];
   if(a!=null){for(int i=0;i<a.Length;i++){var item=a[i] as Dictionary<string,object>;object name;Walk(at+"."+(item!=null&&item.TryGetValue("Name",out name)?Convert.ToString(name):i.ToString()),a[i],to);}return;}to[at]=o==null?"":Convert.ToString(o,CultureInfo.InvariantCulture);
  }
  // Last complete line. An open file is read only near its end.
  static string Tail(LogFileRef f){
   using(var s=f.Open()){string text;if(s.CanSeek){long from=Math.Max(0,s.Length-65536);s.Position=from;using(var r=new StreamReader(s,Encoding.UTF8))text=r.ReadToEnd();}else{var keep=new Queue<string>();using(var r=new StreamReader(s,Encoding.UTF8)){string line;while((line=r.ReadLine())!=null){keep.Enqueue(line);if(keep.Count>2)keep.Dequeue();}}text=string.Join("\n",keep)+"\n";}
    var lines=text.Substring(0,text.LastIndexOf('\n')+1).Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);return lines.Length<2?null:lines[lines.Length-1].TrimEnd('\r');}
  }
 }

 // The permanent history as the rest of the program sees it. The window gives it facts; it stores them in the background and keeps in memory only the
 // marks, the counters shown on the screen and the numbers of the operations.
 public sealed class HistoryKeeper:IHistory {
  public sealed class ErrorKind {public string Name,First="",Last="";public int Times;}
  readonly object gate=new object();readonly List<VersionMark> marks=new List<VersionMark>();readonly List<long> operations=new List<long>(),events=new List<long>();readonly Dictionary<string,ErrorKind> errors=new Dictionary<string,ErrorKind>(StringComparer.Ordinal);readonly HashSet<string> sessions=new HashSet<string>(),builds=new HashSet<string>(),engines=new HashSet<string>(),cohortNames=new HashSet<string>(),strategies=new HashSet<string>(),wallets=new HashSet<string>();
  static readonly JavaScriptSerializer Js=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
  public readonly HistoryStore Store;readonly string folder;RunContext now=new RunContext();CohortTime[] cohorts=new CohortTime[0];
  public HistoryKeeper(string path){folder=path;Store=new HistoryStore(path){Seen=Learn};}
  public string Folder{get{return folder;}}
  public RunContext Now{get{lock(gate)return now.Copy();}set{lock(gate)now=value.Copy();}}
  public VersionMark[] Marks{get{lock(gate)return marks.OrderBy(m=>m.At,StringComparer.Ordinal).ToArray();}}
  public CohortTime[] Cohorts{get{lock(gate)return cohorts;}set{lock(gate)cohorts=value;}}
  public IEnumerable<HistoryEvent> Read(HistoryFilter filter){return Store.Read(filter);}
  // The closed hours come from the journal. The ones it does not have yet are given by the window.
  readonly Dictionary<string,ObservedHour> hours=new Dictionary<string,ObservedHour>(StringComparer.Ordinal);readonly HashSet<string> learned=new HashSet<string>(StringComparer.Ordinal);HistoryEvent[] open=new HistoryEvent[0];
  public HistoryEvent[] OpenHours{set{lock(gate)open=value;}}
  static void Watch(Dictionary<string,ObservedHour> all,HistoryEvent e){
   var r=e.Run;string key=e.At+"|"+r.Build+"|"+r.Engine+"|"+r.Config+"|"+r.Cohort;ObservedHour h;if(!all.TryGetValue(key,out h))all[key]=h=new ObservedHour{Hour=e.When,Build=r.Build??"",Engine=r.Engine??"",Config=r.Config??"",Cohort=r.Cohort??""};
   h.UpSeconds+=e.Number("ativo_s")??0;h.ValidSeconds+=e.Number("valido_s")??0;h.LostSeconds+=e.Number("sem_registro_s")??0;h.Interruptions+=(int)(e.Number("interrupcoes")??0);
  }
  public ObservedHour[] Observed{get{lock(gate){
   var all=hours.ToDictionary(x=>x.Key,x=>new ObservedHour{Hour=x.Value.Hour,Build=x.Value.Build,Engine=x.Value.Engine,Config=x.Value.Config,Cohort=x.Value.Cohort,UpSeconds=x.Value.UpSeconds,ValidSeconds=x.Value.ValidSeconds,LostSeconds=x.Value.LostSeconds,Interruptions=x.Value.Interruptions},StringComparer.Ordinal);
   foreach(var e in open)if(!learned.Contains(e.Id))Watch(all,e);return all.Values.OrderBy(h=>h.Hour).ToArray();
  }}}
  // Lines of the detailed logs that were not written, by closed hour. The coverage of the detail is only complete when this is zero.
  long omitted;int omittedHours,measured;public int Measured{get{lock(gate)return measured;}}string omittedLast="";public long Omitted{get{lock(gate)return omitted;}}public string OmittedText{get{lock(gate)return omitted==0?null:omitted+" registros detalhados não gravados, em "+omittedHours+(omittedHours==1?" hora":" horas")+", a última em "+omittedLast.Substring(0,10)+" "+omittedLast.Substring(11,5)+" UTC";}}
  public int Operations{get{lock(gate)return operations.Count;}}
  public int OperationsAfter(long seq){lock(gate)return operations.Count(x=>x>seq);}
  public int EventsAfter(long seq){lock(gate)return events.Count(x=>x>seq);}
  public int Builds{get{lock(gate)return builds.Count;}}
  public int Sessions{get{lock(gate)return sessions.Count;}}
  public ErrorKind[] Errors{get{lock(gate)return errors.Values.Select(e=>new ErrorKind{Name=e.Name,First=e.First,Last=e.Last,Times=e.Times}).ToArray();}}
  // The values that a filter can offer: builds, engines, cohorts, strategies, wallets and sessions seen in the journal.
  public string[] Known(string what){lock(gate)return (what=="build"?builds:what=="motor"?engines:what=="coorte"?cohortNames:what=="estratégia"?strategies:what=="sessão"?sessions:wallets).OrderByDescending(x=>x,StringComparer.Ordinal).ToArray();}
  static void Put(HashSet<string> set,string v){if(!string.IsNullOrEmpty(v))set.Add(v);}
  // The identity of the code that each session wrote about itself when it opened. The table of published builds only knows earlier builds, never the one that is running,
  // and it does not know from which code a cohort came. Only live events count, and only when the cohort they name is the one that the root gives.
  public sealed class Identity {public string Build="",Root="";public Dictionary<string,string> Parts;}
  readonly Dictionary<string,Identity> identities=new Dictionary<string,Identity>(StringComparer.Ordinal);
  void Identify(HistoryEvent e){
   var d=e["partes"] as System.Collections.IDictionary;string root=e.Text("raiz");if(d==null||root==""||e.Origin!=History.Live||string.IsNullOrEmpty(e.Run.Session))return;var parts=new Dictionary<string,string>();foreach(System.Collections.DictionaryEntry x in d)parts[Convert.ToString(x.Key)]=Convert.ToString(x.Value);
   if(!parts.ContainsKey(Compatibility.Decision)||e.Run.Cohort!=Rooted(e.Run,root))return;identities[e.Run.Session]=new Identity{Build=e.Run.Build,Root=root,Parts=parts};
  }
  public static string Rooted(RunContext run,string root){return Compatibility.CohortId(run,new Dictionary<string,string>{{Compatibility.Decision,root}});}
  // Null = nothing was proven about this session.
  public Identity Of(RunContext run){Identity x;lock(gate)return run!=null&&run.Session!=null&&identities.TryGetValue(run.Session,out x)&&x.Build==run.Build?x:null;}
  Dictionary<string,string> PartsOf(RunContext run){var x=Of(run);return Compatibility.Known(run.Build,x==null?null:x.Parts);}
  // The logs name the build and the parameters. The cohort comes from the root that the session recorded.
  SessionFacts Named(SessionFacts f){foreach(var s in f.Steps){var x=Of(s.Run);if(x!=null&&s.Run.Config!="")s.Run.Cohort=Rooted(s.Run,x.Root);}return f;}
  // Runs in the background task of the store.
  void Learn(HistoryEvent e){
   VersionMark mark=null;if(e.Type==History.Version)try{mark=Js.Deserialize<VersionMark>(Js.Serialize(e["marca"]));}catch(Exception){}
   lock(gate){
    Put(builds,e.Run.Build);Put(engines,e.Run.Engine);Put(cohortNames,e.Run.Cohort);Put(sessions,e.Run.Session);if(e.Type!=History.Hour)events.Add(e.Seq);
    if(mark!=null&&mark.Before!=null&&mark.After!=null)marks.Add(mark);if(e.Type==History.Operation){operations.Add(e.Seq);Put(strategies,e.Text("setup"));Put(wallets,e.Text("carteira"));}
    if(e.Type==History.SessionStart)Identify(e);if(e.Type==History.Hour&&learned.Add(e.Id)){Watch(hours,e);if(e.Number("registros_omitidos").HasValue)measured++;long gone=(long)(e.Number("registros_omitidos")??0);if(gone>0){omitted+=gone;omittedHours++;if(string.CompareOrdinal(e.At,omittedLast)>0)omittedLast=e.At;}}var list=e.Type==History.Hour?e["erros"] as System.Collections.IDictionary:null;if(list!=null)foreach(System.Collections.DictionaryEntry x in list){string key=Convert.ToString(x.Key);ErrorKind k;if(!errors.TryGetValue(key,out k))errors[key]=k=new ErrorKind{Name=key,First=e.At};k.Times+=Convert.ToInt32(x.Value);if(string.CompareOrdinal(e.At,k.First)<0)k.First=e.At;if(string.CompareOrdinal(e.At,k.Last)>0)k.Last=e.At;}
   }
  }
  // ---- Making events
  public static HistoryEvent Event(string type,DateTime at,RunContext run,string id,params object[] data){
   var e=new HistoryEvent{Type=type,At=History.Text(at),Run=run.Copy(),Id=id==null?"":History.Hash(id)};for(int i=0;i+1<data.Length;i+=2)e.Data[(string)data[i]]=data[i+1];return e;
  }
  public static HistoryEvent From(VersionMark m,string origin){m.Origin=origin;return new HistoryEvent{Type=History.Version,At=m.At,Run=m.After.Copy(),Id=m.Id,Origin=origin,Data=new Dictionary<string,object>{{"marca",m}}};}
  // The saved wallets keep milliseconds, so the identity of a trade uses milliseconds too: it is the same before and after a restart.
  static string TradeId(string wallet,string ca,string side,DateTime utc,double amount){return History.Hash("op|"+wallet+"|"+(ca??"").ToLowerInvariant()+"|"+side+"|"+(utc.Ticks/10000).ToString(CultureInfo.InvariantCulture)+"|"+amount.ToString("R",CultureInfo.InvariantCulture));}
  public static HistoryEvent Of(string wallet,Trade t,RunContext run){
   var at=t.Time.ToUniversalTime();return new HistoryEvent{Type=History.Operation,At=History.Text(at),Run=run,Id=TradeId(wallet,t.Address,t.Side,at,t.Amount),Data=new Dictionary<string,object>{{"posicao",t.PositionId??""},{"carteira",wallet},{"token",t.Symbol},{"ca",t.Address},{"par",t.Pair},{"setup",t.Strategy},{"perfil",t.EntryProfile},{"lado",t.Side},{"valor",t.Amount},{"pnl",t.Pnl},{"pnl_posicao",t.OutcomePnl},{"custos",t.Costs==null?(double?)null:t.Costs.Total()},{"mc_entrada",t.EntryMC},{"preco_planejado",t.PlannedPrice},{"preco_execucao",t.FillPrice},{"atraso_ms",t.DelayMs},{"idade_cotacao_ms",t.QuoteAgeMs},{"motor_da_operacao",t.Engine??""}}};
  }
  public static string SessionId(string name){return History.Hash("sessao|"+name);}
  public static string EndId(string name){return History.Hash("fim|"+name);}
  public static string Differences(Dictionary<string,string> a,Dictionary<string,string> b,int limit=12){
   if(a==null||b==null||a.Count==0||b.Count==0)return "";var keys=a.Keys.Union(b.Keys).Where(k=>Get(a,k)!=Get(b,k)).OrderBy(k=>k,StringComparer.Ordinal).ToArray();return string.Join("; ",keys.Take(limit).Select(k=>k+": "+Get(a,k)+" → "+Get(b,k)))+(keys.Length>limit?"; e mais "+(keys.Length-limit):"");
  }
  // Older logs did not write every parameter by name: then the part of the key that changed is shown as it is.
  static string Changed(SessionFacts.Step a,SessionFacts.Step b){
   string named=Differences(a.Settings,b.Settings);if(named!=""||a.Key==b.Key)return named;var x=a.Key.Split('|');var y=b.Key.Split('|');return x.Length!=y.Length?"":"parâmetros sem nome no registro: "+string.Join("; ",Enumerable.Range(0,x.Length).Where(i=>x[i]!=y[i]).Select(i=>x[i]+" → "+y[i]));
  }
  static string Get(Dictionary<string,string> d,string k){string v;return d.TryGetValue(k,out v)?v:"ausente";}
  public static string Reason(RunContext a,RunContext b){if(string.IsNullOrEmpty(a.Build))return "Primeiro registro do histórico";var why=new List<string>();if(a.Engine!=b.Engine)why.Add("motor");if(a.Build!=b.Build)why.Add("build");if(a.Config!=b.Config)why.Add("parâmetros");return why.Count==0?"Código alterado sem mudança de número":"Mudança de "+string.Join(", ",why);}
  // ---- The past: sessions, changes between them and operations that the journal does not have yet. Runs in the background task of the store.
  // root = folder with the sessions. pending = events of the wallets whose moment must still be joined to a session.
  public void Backfill(string[] roots,string current,List<HistoryEvent> pending,string origin){
   var place=new Dictionary<string,string>(StringComparer.Ordinal);foreach(var r in roots)foreach(var n in SessionFacts.Names(r))if(n!=current&&!place.ContainsKey(n))place[n]=r;var names=place.Keys.OrderBy(n=>n,StringComparer.Ordinal).ToArray();bool freshBefore=false;var read=new Dictionary<string,SessionFacts>();Func<string,SessionFacts> facts=n=>{SessionFacts f;if(!read.TryGetValue(n,out f))read[n]=f=Named(SessionFacts.Read(place[n],n));return f;};
   for(int i=0;i<names.Length;i++){
    bool fresh=!Store.Has(EndId(names[i])),joined=freshBefore;freshBefore=fresh;if(!fresh&&!joined)continue;var f=facts(names[i]);if(fresh)foreach(var e in Of(f,origin))Store.Add(e);
    // A change is only told when both sides are known.
    if(i>0&&f.Steps.Count>0){var before=facts(names[i-1]);if(before.Steps.Count>0){var m=Between(before.Steps.Last(),f.Steps[0],"marca|"+f.Name);if(m!=null)Store.Add(From(m,origin));}}
    if(fresh)for(int k=1;k<f.Steps.Count;k++){var m=Between(f.Steps[k-1],f.Steps[k],"marca|"+f.Name+"|"+History.Text(f.Steps[k].At));if(m!=null)Store.Add(From(m,origin));}
   }
   foreach(var e in pending){
    if(Store.Has(e.Id))continue;var at=e.When;if(e.Type==History.Hour){if(!KnowsHour(e.At)){Attribute(e,names,facts);Store.Add(e);}continue;}string n=names.LastOrDefault(x=>SessionFacts.Begin(x)<=at);bool found=false;if(n!=null){var f=facts(n);if(at<=f.End.AddSeconds(120)){var r=f.At(at);e.Run=r.Copy();found=true;}}
    if(!found&&e.Type==History.Operation)e.Run=new RunContext{Engine=e.Text("motor_da_operacao")};Store.Add(e);
   }
  }
  bool KnowsHour(string at){lock(gate)return hours.Keys.Any(k=>k.StartsWith(at+"|",StringComparison.Ordinal));}
  // An old hour has one set of numbers. It gets a name only when every session and every set of parameters inside it was the same; otherwise the hour stays without one.
  static void Attribute(HistoryEvent e,string[] names,Func<string,SessionFacts> facts){
   var from=e.When;var to=from.AddHours(1);var runs=new List<RunContext>();bool blind=false;foreach(var n in names.Where(n=>SessionFacts.Begin(n)<to)){var f=facts(n);if(f.End<from)continue;if(f.Steps.Count==0){blind=true;continue;}runs.Add(f.At(from>f.Start?from:f.Start));runs.AddRange(f.Steps.Where(s=>s.At>=from&&s.At<to).Select(s=>s.Run));}
   Func<Func<RunContext,string>,string> one=get=>{var all=runs.Select(r=>get(r)??"").Distinct().ToArray();return !blind&&all.Length==1?all[0]:"";};string known=e.Run.Build;e.Run=new RunContext{Build=one(r=>r.Build),Engine=one(r=>r.Engine),Session=one(r=>r.Session),Config=one(r=>r.Config),Cohort=one(r=>r.Cohort)};
   if(known!=""&&e.Run.Build!=known)e.Run=new RunContext{Build=known};if(runs.Select(r=>r.Build+"|"+r.Config).Distinct().Count()>1)e.Data["atribuicao"]="hora com mais de uma configuração";
  }
  public static IEnumerable<HistoryEvent> Of(SessionFacts f,string origin){
   var start=Event(History.SessionStart,f.Start,f.At(DateTime.MinValue),null);start.Id=SessionId(f.Name);start.Origin=origin;yield return start;
   var end=Event(History.SessionEnd,f.End,f.At(DateTime.MaxValue.AddDays(-1)),null,"fechou_bem",f.ClosedWell,"duracao_s",Math.Max(0,(f.End-f.Start).TotalSeconds));end.Id=EndId(f.Name);end.Origin=origin;yield return end;
  }
  VersionMark Between(SessionFacts.Step a,SessionFacts.Step b,string id){
   var parts=PartsOf(b.Run);var v=parts==null?new Compatibility.Verdict{Change=a.Run.Build==b.Run.Build&&a.Run.Engine==b.Run.Engine&&a.Run.Config==b.Run.Config?Change.Same:Change.Unknown,Why="O código da build "+(b.Run.Build==""?"desconhecida":b.Run.Build)+" não tem identificação registrada."}:Compatibility.Judge(a.Run,PartsOf(a.Run),b.Run,parts);
   if(v.Change==Change.Same)return null;return new VersionMark{Id=History.Hash(id),At=History.Text(b.At),Before=a.Run.Copy(),After=b.Run.Copy(),Reason=Reason(a.Run,b.Run),Impact=v.Label,Justification=v.Why,Changes=Changed(a,b),Rules=Compatibility.Rules,LogSchema=0,Parts=parts??new Dictionary<string,string>(),Parameters=b.Key};
  }
  // ---- The last run
  string LastPath(){return Path.Combine(folder,"ultima-execucao-v1.json");}
  public LastRun LoadLast(){foreach(var f in new[]{LastPath(),LastPath()+".bak"})try{if(File.Exists(f)){var x=Js.Deserialize<LastRun>(File.ReadAllText(f));if(x!=null&&x.Whole())return x;}}catch(Exception){}return null;}
  public void SaveLast(LastRun r){
   string path=LastPath(),tmp=path+".tmp";Directory.CreateDirectory(folder);using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){var b=new UTF8Encoding(false).GetBytes(Js.Serialize(r));f.Write(b,0,b.Length);f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
  }
 }

 public partial class MainForm {
  // ---- The permanent journal. Everything here is called by the heartbeat or by an export, never by an order: the engine does not know that it exists.
  internal HistoryKeeper journal;LastRun lastRun;Compatibility.Verdict updateVerdict;readonly Dictionary<string,int> historySeen=new Dictionary<string,int>();DateTime historyRetry;bool historyDone,historySeenAll;
  Dictionary<string,string> HistorySettings(){return SessionFacts.Flat(Secrets.Clean(js.Serialize(Configuration())));}
  static string RootOf(string root,Dictionary<string,string> before){string d;if(before==null||!before.TryGetValue(Compatibility.Decision,out d))return Compatibility.Current[Compatibility.Decision];string mine=Compatibility.Current[Compatibility.Decision];return d==mine||Compatibility.Proofs.Any(p=>p.Part==Compatibility.Decision&&p.From==d&&p.To==mine)?string.IsNullOrEmpty(root)?d:root:mine;}
  static string CohortOf(RunContext run,string root){return Compatibility.CohortId(run,new Dictionary<string,string>{{Compatibility.Decision,root}});}
  // Before the first beat: what ran before, what changed and what this means for the validation.
  // A failure in the middle leaves nothing half open: the next attempt does everything again, and what was already stored is not repeated.
  void HistoryOpen(DateTime now){try{HistoryOpenNow(now);}catch{lastRun=null;throw;}}
  void HistoryOpenNow(DateTime now){
   if(journal==null)journal=new HistoryKeeper(Path.Combine(folder,"historico"));ApplyQuota();var run=new RunContext{Build=BuildNumber,Engine=ObservationResearch.CurrentEngine,Session=DiagnosticsLog.Session,Config=RunContext.ConfigId(ReplayKey(),ChosenMode())};
   var old=journal.LoadLast();string root=DiagnosticsLog.Root;string name=SessionFacts.Names(root).LastOrDefault(n=>n!=run.Session);SessionFacts facts=name==null?null:SessionFacts.Read(root,name);
   RunContext before=null;Dictionary<string,string> parts=null,settings=null;bool closed=false;string from="";
   // A build without this journal may have run in between, after going back to an earlier version: then its own logs are the newest record.
   if(old!=null&&(facts==null||facts.Steps.Count==0||string.CompareOrdinal(facts.Name,old.Run.Session)<=0)){before=old.Run;parts=old.Parts;settings=old.Settings;closed=old.Closed;from=old.Root;}
   else if(facts!=null&&facts.Steps.Count>0){
    // The control file is lost or older. What that session wrote about itself in the journal says which code it was and from which root its cohort came.
    var s=facts.Steps.Last();before=s.Run;settings=s.Settings;closed=facts.ClosedWell;if(!journal.Store.Flush(15000))throw new IOException("O histórico não respondeu.");var own=journal.Of(before);parts=Compatibility.Known(before.Build,own==null?null:own.Parts);if(own!=null){from=own.Root;before.Cohort=HistoryKeeper.Rooted(before,own.Root);}
   }
   var v=updateVerdict=Compatibility.Judge(before,parts,run,Compatibility.Current);string rootHash=RootOf(from,parts);run.Cohort=CohortOf(run,rootHash);if(v.KeepsCohort&&!string.IsNullOrEmpty(before.Cohort))run.Cohort=before.Cohort;journal.Now=run;
   lastRun=new LastRun{Run=run,Parts=Compatibility.Current,Settings=HistorySettings(),Root=rootHash,At=History.Text(now),Key=ReplayKey()};
   var pending=new List<HistoryEvent>();foreach(var b in books){historySeen[b.Key]=b.Value.History.Count;foreach(var t in b.Value.History){var e=HistoryKeeper.Of(b.Key,t,new RunContext());e.Origin=History.FromWallet;pending.Add(e);}}
   foreach(var h in stability.Data.Hours.Where(h=>!h.Sliced&&h.Hour.ToUniversalTime().AddHours(1)<=now)){var e=HourEvent(h,new RunContext{Build=h.Builds.Count==1?h.Builds[0]:""});e.Origin=History.FromLogs;pending.Add(e);}
   journal.Store.After(s=>journal.Backfill(new[]{root}.Concat(HistoryImport.Roots(journal.Folder)).ToArray(),run.Session,pending,History.FromLogs));
   journal.Store.Add(new HistoryEvent{Id=HistoryKeeper.SessionId(run.Session),Type=History.SessionStart,At=History.Text(now),Run=run.Copy(),Data=new Dictionary<string,object>{{"sessao_anterior",before==null?"":before.Session},{"anterior_fechou_bem",before==null?(bool?)null:closed},{"ultimo_sinal_anterior",facts==null?"":History.Text(facts.End)},{"sem_registro_s",facts==null?(double?)null:Math.Max(0,(now-facts.End).TotalSeconds)},{"partes",Compatibility.Current},{"raiz",rootHash},{"esquema_logs",ConfigRecord.Schema},{"esquema_historico",History.Schema}}});
   if(v.Change!=Change.Same)HistoryMark(now,before??new RunContext(),run,v,settings,"marca|"+run.Session);
   // Build 525 did not end a stretch when the parameters changed. Its logs tell if they were the same since the stretch began.
   bool steady=true;var going=stability.Data.Run;if(going!=null&&string.IsNullOrEmpty(going.Cohort)){var began=going.Start.ToUniversalTime();steady=facts!=null&&facts.Steps.Count>0&&facts.Start<=began.AddSeconds(5)&&facts.At(began).Config==run.Config&&facts.Steps.Where(s=>s.At>=began).All(s=>s.Run.Config==run.Config);}
   stability.Enter(run,v,closed,now,before,parts,steady);historyDone=stability.Complete;historySeenAll=stability.Time.Observed;journal.Cohorts=CohortCopies();journal.SaveLast(lastRun);
  }
  static DateTime Hour(DateTime t){return new DateTime(t.Year,t.Month,t.Day,t.Hour,0,0,DateTimeKind.Utc);}
  void HistoryMark(DateTime now,RunContext before,RunContext after,Compatibility.Verdict v,Dictionary<string,string> settings,string id){
   var m=new VersionMark{Id=History.Hash(id),At=History.Text(now),Before=before.Copy(),After=after.Copy(),Reason=HistoryKeeper.Reason(before,after),Impact=v.Label,Justification=v.Why,Changes=HistoryKeeper.Differences(settings,lastRun.Settings),Rules=Compatibility.Rules,Parts=Compatibility.Current,Parameters=ReplayKey()};
   double cash=0,equity=0;bool known=true;DateTime oldest=DateTime.MaxValue;foreach(var n in ActiveBookNames()){var w=Wallet(n);cash+=w.Cash;if(w.Equity.HasValue)equity+=w.Equity.Value;else if(w.LastConfirmed.HasValue){equity+=w.LastConfirmed.Value;if(w.LastConfirmedAt<oldest)oldest=w.LastConfirmedAt;}else known=false;}
   // Right after opening there is no quote yet. The last confirmed equity is used, with its own time.
   m.Cash=cash;if(known){m.Equity=equity;if(oldest!=DateTime.MaxValue)m.EquityAt=History.Text(oldest);}
   foreach(var b in books)foreach(var p in b.Value.Positions)m.Open.Add(new HeldPosition{Wallet=b.Key,Symbol=p.Symbol,Address=p.Address,Pair=p.EntryPair,PositionId=p.PositionId??"",Opened=History.Text(p.Created),Cost=p.Cost});
   journal.Store.Add(HistoryKeeper.From(m,History.Live));
  }
  CohortTime[] CohortCopies(){return stability.Data.Cohorts.Select(c=>new CohortTime{Id=c.Id,Engine=c.Engine,Config=c.Config,FirstAt=c.FirstAt,LastAt=c.LastAt,Why=c.Why,Builds=c.Builds.ToList(),UpSeconds=c.UpSeconds,ValidSeconds=c.ValidSeconds,Sessions=c.Sessions,Interruptions=c.Interruptions,Resumes=c.Resumes,BestSeconds=c.BestSeconds,SetAside=c.SetAside,Stops=new Dictionary<string,int>(c.Stops)}).ToArray();}
  // Before the beat of the validation: a new set of parameters ends the stretch of the earlier one.
  void HistoryBefore(string kind,DateTime now){
   if(strategyMode==null)return;if(lastRun==null){if(now<historyRetry)return;historyRetry=now.AddMinutes(10);HistoryOpen(now);return;}
   var settings=HistorySettings();string changes=HistoryKeeper.Differences(lastRun.Settings,settings,200);if(changes=="")return;var before=lastRun.Run;var run=before.Copy();run.Config=RunContext.ConfigId(ReplayKey(),ChosenMode());run.Cohort=CohortOf(run,lastRun.Root);if(run.Config==before.Config)run.Cohort=before.Cohort;
   var old=lastRun.Settings;lastRun=new LastRun{Run=run,Parts=lastRun.Parts,Settings=settings,Root=lastRun.Root,At=History.Text(now),Key=ReplayKey()};journal.Now=run;journal.Store.Add(HistoryKeeper.Event(History.Settings,now,run,null,"mudancas",changes,"muda_decisao",run.Config!=before.Config));
   if(run.Config!=before.Config){HistoryMark(now,before,run,new Compatibility.Verdict{Change=Change.NewCohort,Why="Os parâmetros do agente mudaram com o programa aberto."},old,"marca|"+run.Session+"|"+History.Text(now));stability.Enter(run,null,true,now);}
   journal.SaveLast(lastRun);
  }
  // After the beat: trades, closed hours and, at the end, the closing itself.
  void HistoryAfter(string kind,DateTime now){
   if(journal==null||lastRun==null)return;HistoryTrades();HistoryHours(now);WatchSpace(now);
   if(stability.Complete&&!historyDone){historyDone=true;var r=stability.Official;journal.Store.Add(HistoryKeeper.Event(History.Validation,now,lastRun.Run,"concluida|"+lastRun.Run.Cohort+"|"+History.Text(r.Start),"evento","concluída","motivo","72 horas seguidas com os serviços funcionando","detalhe","","horas",r.Length.TotalHours));}else if(!stability.Complete)historyDone=false;
   var c=stability.Time;if(c!=null&&c.Observed&&!historySeenAll)journal.Store.Add(HistoryKeeper.Event(History.Validation,now,lastRun.Run,"acumulada|"+c.Id+"|"+Math.Round(c.SetAside),"evento","observação acumulada","motivo","72 horas somadas com os serviços funcionando","detalhe","não substitui as 72 horas seguidas","horas",c.ValidSeconds/3600));historySeenAll=c!=null&&c.Observed;
   journal.Cohorts=CohortCopies();
   if(kind=="Encerramento"){var e=HistoryKeeper.Event(History.SessionEnd,now,lastRun.Run,null,"fechou_bem",true,"duracao_s",Math.Max(0,(now-sessionStarted).TotalSeconds),"carteiras",HistoryWallets(),"posicoes_abertas",books.Sum(b=>b.Value.Positions.Count));e.Id=HistoryKeeper.EndId(lastRun.Run.Session);journal.Store.Add(e);lastRun.Closed=true;lastRun.At=History.Text(now);journal.SaveLast(lastRun);journal.Store.Flush(3000);}
   else journal.Store.Open(); // tries again what the disk refused
  }
  // Each part of an hour goes with who produced it, once the hour is over. It leaves the file of the validation only when the journal has it.
  void HistoryHours(DateTime now){
   var hour=Hour(now);var slices=stability.Data.Slices;slices.RemoveAll(x=>x.Of.Hour.ToUniversalTime()<hour&&journal.Store.Has(SliceEvent(x).Id));var ready=slices.Where(x=>x.Of.Hour.ToUniversalTime()<hour).ToArray();
   foreach(var x in ready){if(!slicesSent.Add(SliceEvent(x).Id))continue;var e=SliceEvent(x);if(x==ready.Last()&&x.Of.Hour.ToUniversalTime()==hour.AddHours(-1)&&x.Run.Session==lastRun.Run.Session)e.Data["carteiras"]=HistoryWallets();journal.Store.Add(e);}
   journal.OpenHours=slices.Select(SliceEvent).ToArray();
  }
  readonly HashSet<string> slicesSent=new HashSet<string>(StringComparer.Ordinal);
  static HistoryEvent SliceEvent(HourSlice x){
   var e=HourEvent(x.Of,x.Run);e.Id=History.Hash("hora|"+History.Text(x.Of.Hour)+"|"+x.Run.Build+"|"+x.Run.Session+"|"+x.Run.Config+"|"+x.Run.Cohort+"|"+x.Earlier);e.Data["de"]=History.Text(x.From);e.Data["ate"]=History.Text(x.To);if(x.Earlier){e.Origin=History.FromLogs;e.Data["atribuicao"]="parte da hora anterior a este histórico";}return e;
  }
  // The wallets are compared with what was already sent, so no code of the orders has to call the journal.
  void HistoryTrades(){
   if(journal==null||lastRun==null)return;foreach(var b in books){int n;historySeen.TryGetValue(b.Key,out n);var all=b.Value.History;if(all.Count<n)n=0;for(int kept=KeptTrades(b.Key,b.Value);n<kept;n++)journal.Store.Add(HistoryKeeper.Of(b.Key,all[n],lastRun.Run.Copy()));historySeen[b.Key]=n;}
  }
  void HistoryValidation(string what,string why,string detail,double? hours){if(journal!=null&&lastRun!=null)journal.Store.Add(HistoryKeeper.Event(History.Validation,DateTime.UtcNow,lastRun.Run,null,"evento",what,"motivo",why,"detalhe",detail??"","horas",hours));}
  Dictionary<string,object> HistoryWallets(){
   var all=new Dictionary<string,object>();var active=ActiveBookNames();foreach(var name in books.Keys.Where(k=>active.Contains(k)||books[k].History.Count>0||books[k].Positions.Count>0)){var w=Wallet(name);all[name]=new Dictionary<string,object>{{"operando",w.Operating},{"caixa",w.Cash},{"patrimonio",w.Equity},{"realizado",w.Realized},{"nao_realizado",w.OpenPnl},{"posicoes",w.Positions},{"sem_avaliacao",w.Unvalued}};}return all;
  }
  // The numbers of one closed hour. They stay for good; the lines behind them are in the logs of the session.
  static HistoryEvent HourEvent(StabilityHour h,RunContext run){
   return HistoryKeeper.Event(History.Hour,h.Hour,run,"hora|"+History.Text(h.Hour),"ativo_s",Math.Round(h.UpSeconds),"valido_s",Math.Round(h.ValidSeconds),"sem_registro_s",Math.Round(h.LostSeconds),"reinicios",h.Restarts,"ciclos",h.Cycles,"ciclos_falhos",h.Failed,"ciclos_atrasados",h.Delayed,"auditorias",h.Audits,"auditorias_falhas",h.AuditFailures,"contratos",h.Different,"avaliacoes",h.Evaluated,"decisoes",new Dictionary<string,int>(h.Gates),"rejeicoes",h.Reasons.OrderByDescending(x=>x.Value).Take(15).ToDictionary(x=>x.Key,x=>x.Value),"erros",new Dictionary<string,int>(h.Errors),"interrupcoes",h.Stops.Values.Sum(),"paradas",new Dictionary<string,int>(h.Stops),"fontes",h.Sources.ToDictionary(x=>x.Key,x=>(object)new Dictionary<string,int>{{"consultas",x.Value[0]},{"uteis",x.Value[2]},{"falhas",x.Value[3]}}),"registros_omitidos",h.LogsDropped,"cpu_max",Math.Round(h.CpuMax,1),"ram_max_mb",Math.Round(h.RamMax/1048576));
  }
 }
}
