using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // Where the opportunities of one network come from. It returns copies, in any thread. Desk or Settings null = the network can't be compared now.
 public interface IIdeaSource {string Chain{get;}IdeaSettings Settings();IdeaDesk Desk();IdeaCase[] Cases(DateTime from);}

 // One hypothesis, frozen when it was written: the change, the rules it is compared with, the limits and the moment from which opportunities count.
 public sealed class Idea {
  public string Id="",Chain="",Cohort="",Seal="",Evidence="";public int Attempt,Tried,PastPairs,CheckPairs;public double PastDiff,CheckDiff;public DateTime Start;public IdeaChange Change=new IdeaChange();public IdeaSettings Rules=new IdeaSettings();
  // Seen = the sample, in the order in which it was opened. The writer of the file learns in its own thread while the window and the pass read, so each change is a new collection and the old one never changes.
  internal volatile IdeaPair[] Seen=new IdeaPair[0];internal volatile Dictionary<string,IdeaPair> Answers=new Dictionary<string,IdeaPair>(StringComparer.Ordinal);internal volatile HistoryEvent Result;
  public double Alpha{get{return IdeaRules.AlphaOf(Attempt);}}
  public DateTime Limit{get{return Start.AddDays(IdeaRules.Deadline);}}
  public bool Done{get{return Result!=null;}}
  public int Contracts{get{return Seen.Length;}} public int Days{get{return Seen.Select(p=>p.Day).Distinct().Count();}} public int Answered{get{return Answers.Count;}}
  // Only counts and days close the sample. No result is looked at, so luck can't choose the end.
  public bool Full{get{return Contracts>=IdeaRules.Sample&&Days>=IdeaRules.Days;}}
  internal DateTime Last{get{var all=Seen;return all.Length==0?Start:all.Max(p=>p.At);}}
  internal Dictionary<string,object> Data(){return new Dictionary<string,object>{{"hipotese",Id},{"rede",Chain},{"coorte",Cohort},{"criterios",Seal},{"tentativa",Attempt},{"perguntas",Tried},{"inicio_utc",History.Text(Start)},{"tipo",Change.Kind.ToString()},{"valor",Change.Value},{"nome",Change.Name},{"texto",Change.Text},{"evidencia",Evidence},{"passado_n",PastPairs},{"passado_pontos",PastDiff},{"validacao_n",CheckPairs},{"validacao_pontos",CheckDiff},
   {"entrada",Rules.Amount},{"alvo",Rules.TakeProfit},{"stop",Rules.Stop},{"trailing",Rules.Trail},{"parcela",Rules.Share},{"prazo_min",Rules.Minutes},{"dinamica",Rules.Dynamic}};}
  internal static Idea Of(HistoryEvent e){
   IdeaKind kind;if(!Enum.TryParse(e.Text("tipo"),out kind)||kind==IdeaKind.Original)return null;Func<string,double> n=k=>e.Number(k)??0;
   var i=new Idea{Id=e.Text("hipotese"),Chain=e.Text("rede"),Cohort=e.Text("coorte"),Seal=e.Text("criterios"),Attempt=(int)n("tentativa"),Tried=(int)n("perguntas"),Start=History.Time(e.Text("inicio_utc")),Evidence=e.Text("evidencia"),PastPairs=(int)n("passado_n"),PastDiff=n("passado_pontos"),CheckPairs=(int)n("validacao_n"),CheckDiff=n("validacao_pontos"),Change=new IdeaChange{Kind=kind,Value=n("valor"),Name=e.Text("nome")}};
   i.Rules=new IdeaSettings{Chain=i.Chain,Cohort=i.Cohort,Amount=n("entrada"),TakeProfit=n("alvo"),Stop=n("stop"),Trail=n("trailing"),Share=n("parcela"),Minutes=(int)n("prazo_min"),Dynamic=e.Text("dinamica").Equals("true",StringComparison.OrdinalIgnoreCase)};
   return i.Id==""||i.Attempt<1||i.Start==DateTime.MinValue||!(i.Rules.Amount>0)?null:i;
  }
 }

 // The file of the hypotheses: only appended, each line with the hash of the one before. There is no way to stop, change or delete a hypothesis.
 public sealed class IdeaBook {
  public const string Written="hipotese_nova",Opened="hipotese_caso",Answered="hipotese_resposta",Judged="hipotese_resultado",Look="hipotese_exame";
  public const int LookHours=6;const long MaxBytes=50L*1048576;
  readonly object gate=new object();readonly List<Idea> ideas=new List<Idea>();readonly Dictionary<string,DateTime> looked=new Dictionary<string,DateTime>(StringComparer.Ordinal);readonly Dictionary<string,string> notes=new Dictionary<string,string>(StringComparer.Ordinal);
  public readonly HistoryStore Store;internal Func<DateTime> Clock=()=>DateTime.UtcNow;public Func<RunContext> Who=()=>new RunContext();
  public IdeaBook(string folder){Store=new HistoryStore(folder){Seen=Learn};Store.Open();}
  void Learn(HistoryEvent e){lock(gate){
   if(e.Type==Written){var i=Idea.Of(e);if(i!=null&&ideas.All(x=>x.Id!=i.Id))ideas.Add(i);return;}
   if(e.Type==Look){looked[e.Text("rede")]=e.When;notes[e.Text("rede")]=e.Text("texto");return;}
   var of=ideas.FirstOrDefault(x=>x.Id==e.Text("hipotese"));if(of==null)return;
   if(e.Type==Opened){if(of.Seen.All(p=>p.Contract!=e.Text("ca")))of.Seen=of.Seen.Concat(new[]{new IdeaPair{Case=e.Text("caso"),Contract=e.Text("ca"),Day=e.Text("dia"),Group=e.Text("grupo"),At=History.Time(e.Text("aberta_utc")),Pending=true}}).ToArray();}
   else if(e.Type==Answered){string id=e.Text("caso");if(!of.Answers.ContainsKey(id)){var more=new Dictionary<string,IdeaPair>(of.Answers,StringComparer.Ordinal);more[id]=new IdeaPair{Case=id,Contract=e.Text("ca"),Day=e.Text("dia"),Group=e.Text("grupo"),Why=e.Text("motivo"),Base=e.Number("base"),Alt=e.Number("alternativa"),Floor=e.Number("piso"),BaseWorse=e.Number("base_custo_pior"),FloorWorse=e.Number("piso_custo_pior"),Drift=e.Number("distancia")};of.Answers=more;}}
   else if(e.Type==Judged&&of.Result==null)of.Result=e; // the first answer is the answer
  }}
  public Idea[] All{get{lock(gate)return ideas.OrderBy(i=>i.Start).ThenBy(i=>i.Attempt).ToArray();}}
  // What the last look for new hypotheses said, by network.
  public string Note(string chain){lock(gate){string s;return notes.TryGetValue(chain,out s)?s:null;}}
  // The end of a line that a crash cut is normal. A changed line or a hole is not, and then nothing new is written.
  public string[] Damage{get{return Store.Problems.Where(p=>p.IndexOf("incompleta",StringComparison.Ordinal)<0).ToArray();}}
  HistoryEvent Event(string type,string id,Dictionary<string,object> data){return new HistoryEvent{Id=id,Type=type,At=History.Text(Clock()),Run=Who().Copy(),Data=data};}
  bool Save(IEnumerable<HistoryEvent> events){bool any=false;var all=events.ToArray();foreach(var e in all){any=true;if(!Store.Add(e))return false;}return !any||Store.Flush(15000);}

  // One pass, in the background: what began enters the samples, what ended is answered, what is complete is judged once, and sometimes new hypotheses are written. Returns what a person should know.
  public List<string> Step(IEnumerable<IIdeaSource> sources,bool write=true){
   var news=new List<string>();if(!Store.Loaded&&!Store.Flush(15000)||Damage.Length>0||Store.Issue!=null)return news;
   foreach(var source in sources){
    var now=Clock();var rules=source.Settings();var desk=source.Desk();var open=All.Where(i=>i.Chain==source.Chain&&!i.Done).ToArray();
    // A clock that went back would let old opportunities look new.
    if(All.Any(i=>i.Start>now))continue;DateTime last;lock(gate)if(!looked.TryGetValue(source.Chain,out last))last=DateTime.MinValue;
    bool look=write&&desk!=null&&rules!=null&&!string.IsNullOrEmpty(rules.Cohort)&&Store.Bytes<=MaxBytes&&(now>=last.AddHours(LookHours)||now<last);if(open.Length==0&&!look)continue;var cases=source.Cases(now.AddDays(-IdeaRules.Deadline)).Where(c=>c.Chain==source.Chain).ToArray();var byId=cases.GroupBy(c=>c.Id,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);
    foreach(var i in open){
     if(desk!=null){var add=new List<HistoryEvent>(Sample(i,cases,now));if(!Save(add))return news;if(!Save(Reply(i,byId,cases,desk,now)))return news;}
     bool late=now>=i.Limit;if(!i.Full&&!late)continue;bool waits=i.Answered<i.Contracts;if(waits&&now<i.Last.AddHours(IdeaRules.Settle))continue;
     var v=i.Seal!=IdeaRules.Seal?new IdeaVerdict{Answer=IdeaAnswer.Few,Why="Os critérios mudaram depois que a hipótese foi escrita. Ela não pode ser julgada por outros."}:IdeaJudge.Of(Pairs(i),i.Alpha,!i.Full);
     if(!Save(new[]{Event(Judged,History.Hash("resultado|"+i.Id),Result(i,v))}))return news;news.Add(Chains.Find(i.Chain).Name+": \""+i.Change.Text+"\". "+v.Title+". "+v.Why);
    }
    if(!look)continue;
    var mine=All.Where(i=>i.Chain==source.Chain&&i.Cohort==rules.Cohort).ToArray();int room=IdeaRules.Open-mine.Count(i=>!i.Done);
    var d=room>0?IdeaMaker.Of(cases,rules,desk,mine.Select(i=>i.Change.Family),room):new IdeaDraft{Why="Já há "+IdeaRules.Open+" hipóteses em teste. Outra só depois que uma terminar."};int next=All.Where(i=>i.Chain==source.Chain).Select(i=>i.Attempt).DefaultIfEmpty(0).Max();var made=new List<HistoryEvent>();
    foreach(var h in d.Hints){
     var i=new Idea{Chain=source.Chain,Cohort=rules.Cohort,Seal=IdeaRules.Seal,Attempt=++next,Tried=d.Tried,Start=now,Change=h.Change,Evidence=h.Evidence,PastPairs=h.Past.Pairs,PastDiff=Math.Round(h.Past.Diff,4),CheckPairs=h.Later.Pairs,CheckDiff=Math.Round(h.Later.Diff,4),Rules=rules.Copy()};i.Id=History.Hash(string.Join("|","hipotese",i.Chain,i.Cohort,i.Change.Key,i.Attempt.ToString(CultureInfo.InvariantCulture),History.Text(now)),12);
     made.Add(Event(Written,i.Id,i.Data()));news.Add(Chains.Find(i.Chain).Name+": nova hipótese em teste no Shadow, \""+i.Change.Text+"\".");
    }
    string note=d.Why!=""?d.Why:d.Hints.Count==1?"Uma hipótese nova entrou em teste.":d.Hints.Count+" hipóteses novas entraram em teste.";made.Add(Event(Look,null,new Dictionary<string,object>{{"rede",source.Chain},{"texto",note},{"perguntas",d.Tried},{"contratos",d.Contracts},{"dias",d.Days},{"novas",d.Hints.Count},{"reprovadas_na_validacao",d.Failed}}));if(!Save(made))return news;
   }
   return news;
  }
  // The first time that each contract appears after the start, up to a number for each day. Who began before the start was part of the past that suggested the hypothesis.
  IEnumerable<HistoryEvent> Sample(Idea i,IdeaCase[] cases,DateTime now){
   if(i.Full||now>=i.Limit)yield break;var had=new HashSet<string>(cases.Where(c=>c.At<=i.Start).Select(c=>c.Contract).Concat(i.Seen.Select(p=>p.Contract)),StringComparer.Ordinal);var day=i.Seen.GroupBy(p=>p.Day).ToDictionary(g=>g.Key,g=>g.Count());int all=i.Contracts;
   foreach(var c in cases.Where(c=>c.At>i.Start&&c.At<i.Limit&&c.At<=now&&c.Cohort==i.Cohort&&i.Change.Asks(c)).OrderBy(c=>c.At).ThenBy(c=>c.Id,StringComparer.Ordinal)){
    if(all>=IdeaRules.Sample&&day.Count>=IdeaRules.Days)yield break;string d=c.At.ToString("yyyyMMdd",CultureInfo.InvariantCulture);int n;day.TryGetValue(d,out n);if(n>=IdeaRules.DayCap||!had.Add(c.Contract))continue;day[d]=n+1;all++;
    yield return Event(Opened,History.Hash("caso|"+i.Id+"|"+c.Contract),new Dictionary<string,object>{{"hipotese",i.Id},{"caso",c.Id},{"ca",c.Contract},{"dia",d},{"grupo",c.Group},{"aberta_utc",History.Text(c.At)}});
   }
  }
  IEnumerable<HistoryEvent> Reply(Idea i,Dictionary<string,IdeaCase> byId,IdeaCase[] cases,IdeaDesk desk,DateTime now){
   foreach(var p in i.Seen){
    IdeaCase c;if(i.Answers.ContainsKey(p.Case)||!byId.TryGetValue(p.Case,out c))continue;
    // A refused token may still be bought later, so its answer waits for the whole follow. A position answers after the agent sells it.
    if(c.Entered?!c.Ended&&!c.Recorded.HasValue:!c.Ended)continue;var r=IdeaPair.Of(c,i.Change,i.Rules,desk,IdeaMaker.Later(c,cases));if(r.Pending)continue;Func<double?,object> n=v=>v.HasValue?(object)Math.Round(v.Value,6):null;
    yield return Event(Answered,History.Hash("resposta|"+i.Id+"|"+p.Case),new Dictionary<string,object>{{"hipotese",i.Id},{"caso",p.Case},{"ca",p.Contract},{"dia",p.Day},{"grupo",r.Group},{"motivo",r.Why},{"base",n(r.Base)},{"alternativa",n(r.Alt)},{"piso",n(r.Floor)},{"base_custo_pior",n(r.BaseWorse)},{"piso_custo_pior",n(r.FloorWorse)},{"distancia",n(r.Drift)}});
   }
  }
  // Who entered the sample and never had an answer stays in it, as a missing one.
  static IdeaPair[] Pairs(Idea i){return i.Seen.Select(p=>{IdeaPair a;return i.Answers.TryGetValue(p.Case,out a)?a:new IdeaPair{Case=p.Case,Contract=p.Contract,Day=p.Day,Group=p.Group,Why="sem desfecho até o prazo"};}).ToArray();}
  static Dictionary<string,object> Result(Idea i,IdeaVerdict v){
   var t=v.Tally;Func<double?,object> n=x=>x.HasValue&&!double.IsNaN(x.Value)?(object)Math.Round(x.Value,4):null;
   return new Dictionary<string,object>{{"hipotese",i.Id},{"rede",i.Chain},{"resposta",v.Answer.ToString()},{"titulo",v.Title},{"texto",v.Why},{"contratos",t.All},{"comparados",t.Pairs},{"mudaram",t.Changed},{"grupos",t.Groups},{"dias",t.Days},{"base_pontos",n(t.Pairs==0?(double?)null:t.Base)},{"alternativa_pontos",n(t.Pairs==0?(double?)null:t.Alt)},{"diferenca",n(t.Pairs==0?(double?)null:t.Diff)},{"diferenca_so_completos",n(t.Known)},{"limite_baixo",n(t.Low)},{"limite_alto",n(t.High)},{"diferenca_custo_pior",n(t.Worse)},{"alternativa_limite_baixo",n(t.AltLow)},{"distancia_mediana",n(t.Drift)},{"erro_aceito",i.Alpha}};
  }
  public void Close(){Store.Flush(10000);}
 }
}
