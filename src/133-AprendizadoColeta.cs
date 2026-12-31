using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Keeps the samples and follows them. It lives beside the engine: it receives copies of what was already decided and never answers anything back.
 // Rule A1 of the sample: an opportunity is one pool for 125 minutes, the same time that a result takes, so two opportunities of a pool never share a result.
 // The first moment of each opportunity is always kept. After it, a refusal is kept only when a different filter refuses, 5 minutes or more after the last one.
 public sealed class LearnKeeper {
  public const string Rule="A1";public const int EpisodeMinutes=LearnTrack.EndMinutes,BetweenSeconds=300,PerEpisode=6,ActiveLimit=2000,ClockJump=30,DaysRead=2;public const long Quota=503316480L; // 480 MB, inside the 500 MB of the contract
  public sealed class Episode {public string Id;public DateTime Start,Last;public int Count;public bool Approved;public HashSet<string> Filters=new HashSet<string>(StringComparer.Ordinal);}
  public sealed class Follow {public LearnTrack Track;public RunContext Run;public bool Late;}
  sealed class Saved {public string At,Period,Hour;public RunContext Run;public Dictionary<string,int> Counts;public string[] Pools;public List<Follow> List;}
  public readonly HistoryStore Store;readonly string folder;readonly object gate=new object();static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
  readonly Dictionary<string,Episode> episodes=new Dictionary<string,Episode>(StringComparer.OrdinalIgnoreCase);readonly List<Follow> active=new List<Follow>();readonly Dictionary<string,List<LearnTrack>> byPool=new Dictionary<string,List<LearnTrack>>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,HistoryEvent> open=new Dictionary<string,HistoryEvent>(StringComparer.Ordinal);bool ready;DateTime saved,spaceAt,lastTick;TimeSpan lastCounter;long used;readonly Stopwatch counter=Stopwatch.StartNew();
  internal Func<TimeSpan> Elapsed; // only the tests change it: a counter that does not follow the clock of the computer
  // What was not kept, and why. It is written once an hour, because a dataset that hides its holes teaches the wrong thing.
  public readonly Dictionary<string,int> Counts=new Dictionary<string,int>(StringComparer.Ordinal);readonly HashSet<string> pools=new HashSet<string>(StringComparer.OrdinalIgnoreCase);DateTime hour;
  // The counting of one hour has a name, so a fall of the program neither loses it nor writes it twice.
  string period=Guid.NewGuid().ToString("N");RunContext periodRun;readonly HashSet<string> covered=new HashSet<string>(StringComparer.Ordinal);volatile bool saving;
  public LearnKeeper(string path){folder=path;Elapsed=()=>counter.Elapsed;Store=new HistoryStore(path,DaysRead){Seen=Learn};Store.Open();}
  public string Folder{get{return folder;}}
  public int Active{get{return active.Count;}}
  public bool Full{get{return used>=Quota;}}
  public double UsedMb{get{return used/1048576.0;}}
  public string State{get{return !ready?"lendo os registros anteriores":Full?"parado: o limite de "+Quota/1048576+" MB foi alcançado. Nada foi apagado":Store.Issue??"registrando";}}
  string StatePath{get{return Path.Combine(folder,"andamento.json");}}
  public void Miss(string what,int n=1){Count(what,n);}
  void Count(string what,int n=1){int v;Counts.TryGetValue(what,out v);Counts[what]=v+n;}

  // Background task of the store: the records of the last days, and then each new one.
  // Kept = who also wants each new record, after it is on the disk. A failure there never comes back here, or the store would write the same record again.
  internal Action<HistoryEvent> Kept;
  void Learn(HistoryEvent e){if(ready){var k=Kept;if(k!=null)try{k(e);}catch(Exception){}return;}lock(gate){
   if(ready)return;if(e.Type==LearnSchema.Coverage){covered.Add(e.Id);return;}if(e.Type==LearnSchema.Outcome){open.Remove(e.Text("amostra"));return;}if(e.Type!=LearnSchema.Sample)return;open[e.Id]=e;
   string pool=ObservationResearch.Key(e.Text("ca"),e.Text("par"),e.Text("dex"));Episode x;if(!episodes.TryGetValue(pool,out x)||x.Id!=e.Text("oportunidade"))episodes[pool]=x=new Episode{Id=e.Text("oportunidade"),Start=e.When};
   Remember(x,e.When,e.Text("momento"),Filters(e));
  }}
  static IEnumerable<string> Filters(HistoryEvent e){var a=e["carteiras"] as System.Collections.IEnumerable;return a==null?new string[0]:a.OfType<Dictionary<string,object>>().Select(c=>{object v;return c.TryGetValue("filtro",out v)?v as string:null;}).Where(v=>v!=null).ToArray();}
  static void Remember(Episode x,DateTime at,string kind,IEnumerable<string> filters){x.Last=at;x.Count++;if(kind!=LearnSample.Refused)x.Approved=true;foreach(var f in filters)x.Filters.Add(f);}

  // True when the earlier records were read. A sample without a result goes on being followed from where the state file stopped; without that file, from its own
  // record, and the time without quotes appears as a hole. Nothing is dropped: a sample that lost its result says so.
  public bool Ready(DateTime now){
   if(ready)return true;if(!Store.Loaded)return false;Saved state=null;try{if(File.Exists(StatePath))state=Json().Deserialize<Saved>(File.ReadAllText(StatePath));}catch(Exception){state=null;}
   lock(gate){
    var kept=(state==null||state.List==null?new List<Follow>():state.List).Where(f=>f!=null&&f.Track!=null&&f.Track.Id!=null&&f.Track.Horizons!=null&&f.Track.Price>0).GroupBy(f=>f.Track.Id).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);
    foreach(var e in open.Values.OrderBy(e=>e.At,StringComparer.Ordinal).ToArray()){Follow f;if(kept.TryGetValue(e.Id,out f)){Utc(f.Track);Enter(f.Track,f.Run??e.Run);}else{var t=Again(e);if(t!=null)Enter(t,e.Run);}}foreach(var a in active)a.Track.Resume(now);
    foreach(var old in episodes.Where(x=>now-x.Value.Start>TimeSpan.FromMinutes(EpisodeMinutes)).Select(x=>x.Key).ToArray())episodes.Remove(old);open.Clear();ready=true;
   }used=Store.Disk();spaceAt=now;lastTick=now;lastCounter=Elapsed();hour=Hour(now);
   // The counting that the program had when it fell. It is written now, with its own hour and version.
   if(state!=null&&state.Period!=null&&state.Counts!=null&&state.Run!=null&&!covered.Contains(CoverageId(state.Period))&&(state.Counts.Count>0||state.Pools!=null&&state.Pools.Length>0)&&!Store.Add(Covered(state.Period,History.Time(state.Hour),state.Run,state.Counts,(state.Pools??new string[0]).Length,state.List==null?0:state.List.Count,now))){foreach(var c in state.Counts)Count(c.Key,c.Value);pools.UnionWith(state.Pools??new string[0]);hour=History.Time(state.Hour);}
   covered.Clear();return true;
  }
  // The JSON of .NET gives back UTC times without changing the instant, but only when the kind is right.
  static void Utc(LearnTrack t){t.Started=t.Started.ToUniversalTime();t.Last=t.Last.ToUniversalTime();Func<DateTime?,DateTime?> u=d=>d.HasValue?(DateTime?)d.Value.ToUniversalTime():null;t.MaxAt=u(t.MaxAt);t.MinAt=u(t.MinAt);t.LowFirst=u(t.LowFirst);t.LowLast=u(t.LowLast);t.CollapsedAt=u(t.CollapsedAt);t.AlertAt=u(t.AlertAt);t.WildFirst=u(t.WildFirst);t.CollapseKnown=u(t.CollapseKnown);t.ChainAt=u(t.ChainAt);t.Waiting=t.Waiting??new Dictionary<string,LearnHorizon>();}
  static LearnTrack Again(HistoryEvent e){
   var v=e["valores"] as Dictionary<string,object>;var c=e["custos"] as Dictionary<string,object>;Func<Dictionary<string,object>,string,double?> n=(d,k)=>{object o;return d!=null&&d.TryGetValue(k,out o)&&o!=null&&!(o is string)?(double?)Convert.ToDouble(o,CultureInfo.InvariantCulture):null;};
   double? price=n(v,"preco");if(!(price>0))return null;var t=new Token{Address=e.Text("ca"),Pair=e.Text("par"),Dex=e.Text("dex"),Price=price,Liquidity=n(v,"liquidez")};
   return LearnTrack.Start(e.Id,t,e.When,c==null?new LearnCosts():new LearnCosts{Amount=n(c,"valor")??0,Gas=n(c,"gas")??0,Fee=n(c,"taxa")??0,Slip=n(c,"desvio")??0,TakeProfit=n(c,"alvo")??0,Stop=n(c,"stop")??0},n(c,"imposto_compra_usado"),n(c,"imposto_venda_usado"),c!=null&&c.ContainsKey("alerta")&&Equals(c["alerta"],true));
  }
  void Enter(LearnTrack t,RunContext run){active.Add(new Follow{Track=t,Run=run});List<LearnTrack> l;if(!byPool.TryGetValue(t.Key,out l))byPool[t.Key]=l=new List<LearnTrack>();l.Add(t);}

  // ---- Samples
  // Why a token that was evaluated is not a candidate, or null. The same conditions that the Shadow uses, without the minimum note.
  public static string Outside(Token t,DateTime now){return !PoolIdentity.Executable(t)?PoolIdentity.Kind(t):!ObservationResearch.MarketQuote(t)?"preço ou liquidez não verificável":t.Frozen?"cotação congelada":now-t.Seen>TimeSpan.FromSeconds(60)||t.Seen>now?"cotação antiga":null;}
  // One evaluation of one token by all the wallets. Returns the id of the stored sample, or null.
  public string Take(Token t,DateTime now,string kind,ICollection<LearnChoice> choices,LearnCosts costs,RunContext run,Func<IEnumerable<StudyReading>> others=null){
   if(!Ready(now))return null;string outside=Outside(t,now);pools.Add(ObservationResearch.Key(t));if(outside!=null){Count("fora: "+outside);return null;}
   string pool=ObservationResearch.Key(t);var filters=choices.Where(c=>c.Reason!=null&&c.Decision!="aprovada").Select(c=>Rejections.Filter(c.Reason)).Distinct().ToArray();Episode x;bool first=!episodes.TryGetValue(pool,out x)||now-x.Start>=TimeSpan.FromMinutes(EpisodeMinutes)||now<x.Start;
   if(!first&&kind==LearnSample.Refused){if(filters.All(x.Filters.Contains))return null;if(x.Count>=PerEpisode||now-x.Last<TimeSpan.FromSeconds(BetweenSeconds)){Count("mudança de motivo não guardada");return null;}}
   if(!first&&kind==LearnSample.Approved&&x.Approved)return null;
   if(Full||Store.Issue!=null&&Store.Waiting>5000){Count(Full?"não gravada: limite de espaço":"não gravada: falha do disco");return null;}
   if(first)x=new Episode{Id=History.Hash("oportunidade|"+pool+"|"+(now.Ticks/10000).ToString(CultureInfo.InvariantCulture)),Start=now};
   IEnumerable<StudyReading> more=null;if(others!=null)try{more=others();}catch(Exception){Count("leitura dos outros estudos falhou");}
   var e=new HistoryEvent{Type=LearnSchema.Sample,At=History.Text(now),Run=run.Copy(),Id=LearnSample.Id(kind,pool+"|"+string.Join(",",choices.Select(c=>c.Wallet+c.Position)),now),Data=LearnSample.Of(t,now,kind,x.Id,first,choices,costs,more)};
   if(!Store.Add(e)){Count("não gravada: fila cheia");return null;}episodes[pool]=x;Remember(x,now,kind,filters);Count("amostras: "+kind);if(first)Count("oportunidades");
   var track=LearnTrack.Start(e.Id,t,now,costs);if(active.Count>=ActiveLimit){track.Tick(now,"sem vaga no acompanhamento");Count("sem vaga");if(!Finish(new Follow{Track=track,Run=run}))Enter(track,run.Copy());}else Enter(track,run.Copy());return e.Id;
  }

  // ---- What came later. Only quotes that some other part of the program asked for.
  List<LearnTrack> Of(string pool){List<LearnTrack> l;return byPool.TryGetValue(pool,out l)?l:null;}
  public void See(Token t,bool empty,DateTime now){var l=Of(ObservationResearch.Key(t));if(l!=null)foreach(var a in l)a.See(t,empty,now);}
  public void Refused(string pool,DateTime at){var l=Of(pool);if(l!=null)foreach(var a in l)if(a.Within(at))a.Refused++;}
  // The source was asked about these contracts. heard = the pool was in the answer, good or bad.
  public void Answered(ICollection<string> asked,Func<string,bool> heard,DateTime at){foreach(var a in active)if(a.Track.Within(at)&&asked.Contains(a.Track.CA)&&!heard(a.Track.Key))a.Track.Absent++;}
  // The contract got a critical alert after the sample. It is a fact of the future: it stays with the result.
  // Nothing that became known after the 125 minutes enters, even when the program only looks at it later and the result is still open.
  // proven = when two operators of the chain agreed that the liquidity is gone. A suspicion, or one operator alone, never comes here: it is not a result.
  public void Alerts(Func<string,Token> live,DateTime now,Func<LearnTrack,StudyReading> proven=null){
   if(proven!=null)foreach(var a in active)if(!a.Track.ChainAt.HasValue&&!a.Track.Complete){var r=proven(a.Track);if(r!=null&&r.State==ReadingState.Proven&&a.Track.Within(r.KnownAt)&&r.KnownAt<=now)a.Track.ChainAt=r.KnownAt;}
   foreach(var a in active)if(a.Track.Within(now)&&!a.Track.AlertAt.HasValue&&!a.Track.Blocked){var t=live(a.Track.CA);if(t!=null&&Rejections.Alerted(t))a.Track.AlertAt=now;}
  }
  static DateTime Hour(DateTime t){return new DateTime(t.Year,t.Month,t.Day,t.Hour,0,0,DateTimeKind.Utc);}
  double Jump(DateTime now,TimeSpan at){return (now-lastTick).TotalSeconds-(at-lastCounter).TotalSeconds;}
  // The clock changed, or the computer slept, since the last pass. What arrives now cannot be placed after the samples in progress: the next pass closes them.
  public bool Jumped(DateTime now){return ready&&Math.Abs(Jump(now,Elapsed()))>ClockJump;}
  public void Tick(DateTime now,RunContext run){
   if(!Ready(now))return;var at=Elapsed();double jump=Jump(now,at);lastTick=now;lastCounter=at;string why=null;
   // Times taken before and after a change of the clock cannot be compared. The ones in progress end here and say why.
   if(Math.Abs(jump)>ClockJump){why="o relógio do computador mudou "+Math.Round(jump).ToString("+0;-0",CultureInfo.InvariantCulture)+" s, ou o computador foi suspenso";Count("mudança do relógio");episodes.Clear();}
   foreach(var a in active.ToArray()){a.Track.Tick(now,why);if(!a.Track.Complete||!Finish(a))continue;active.Remove(a);var l=Of(a.Track.Key);if(l!=null){l.Remove(a.Track);if(l.Count==0)byPool.Remove(a.Track.Key);}}
   if(episodes.Count>5000)foreach(var old in episodes.Where(x=>now-x.Value.Start>TimeSpan.FromMinutes(EpisodeMinutes)).Select(x=>x.Key).ToArray())episodes.Remove(old);
   if(Hour(now)!=hour&&Coverage(run,now)){hour=Hour(now);Save(now);}periodRun=run;if(now-spaceAt>TimeSpan.FromMinutes(5)||now<spaceAt){spaceAt=now;used=Store.Disk();}if(now-saved>TimeSpan.FromMinutes(3)||now<saved)Save(now);
  }
  // False when the record was not accepted. The result then stays with the ones in progress, also in the file of the state, and is written later.
  bool Finish(Follow a){bool ok=Store.Add(new HistoryEvent{Type=LearnSchema.Outcome,At=History.Text(DateTime.UtcNow),Run=a.Run.Copy(),Id=History.Hash("resultado|"+a.Track.Id),Data=a.Track.Data()});if(!ok&&!a.Late){a.Late=true;Count("resultado adiado: fila cheia");}return ok;}
  static string CoverageId(string period){return History.Hash("cobertura|"+period);}
  static HistoryEvent Covered(string period,DateTime from,RunContext run,Dictionary<string,int> counts,int seen,int following,DateTime now){return new HistoryEvent{Type=LearnSchema.Coverage,At=History.Text(from),Run=run.Copy(),Id=CoverageId(period),Data=new Dictionary<string,object>{{"esquema",LearnSchema.Version},{"regra",Rule},{"ate_utc",History.Text(now)},{"pools_avaliados",seen},{"em_acompanhamento",following},{"contagem",counts.ToDictionary(x=>x.Key,x=>(object)x.Value)}}};}
  // The numbers are cleared only after the record was accepted. Until then the same hour goes on.
  bool Coverage(RunContext run,DateTime now){if(Counts.Count==0&&pools.Count==0)return true;if(!Store.Add(Covered(period,hour,run,Counts,pools.Count,active.Count,now)))return false;Counts.Clear();pools.Clear();period=Guid.NewGuid().ToString("N");return true;}
  // The state goes to the disk in the background, after the records that it speaks about.
  // While the disk refuses, one waiting copy is enough: the next one will be newer.
  void Save(DateTime now,bool last=false){
   if(saving&&!last)return;saving=true;saved=now;var copy=new Saved{At=History.Text(now),Period=period,Hour=History.Text(hour),Run=periodRun,Counts=new Dictionary<string,int>(Counts),Pools=pools.ToArray(),List=active.Select(a=>new Follow{Track=a.Track.Copy(),Run=a.Run,Late=a.Late}).ToList()};
   Store.After(s=>{try{Directory.CreateDirectory(folder);string tmp=StatePath+".tmp";File.WriteAllText(tmp,Json().Serialize(copy));if(File.Exists(StatePath))File.Replace(tmp,StatePath,null);else File.Move(tmp,StatePath);}finally{saving=false;}});
  }
  public void Close(DateTime now,RunContext run,int ms=10000){if(!ready)return;Coverage(run,now);Save(now,true);Store.Flush(ms);}
 }
}
