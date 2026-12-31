using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // ---- An evaluation period written down before it begins. It has one network, one wallet, one strategy (empty = all the automatic ones) and one cohort.
 // It has no way to stop, to extend or to delete. That is the point: the end does not depend on the result.
 public sealed class ReadyWindow {
  public string Id="",Chain="",Wallet="",Strategy="",Criteria="";public RunContext Run=new RunContext();public DateTime Start,End;public int Attempt;
  public bool Lost; // it is in the permanent history and its record is gone from the file of the windows
  // Each new window looks at the market once more, and with enough of them chance alone approves one. The error of all of them together stays under 5%, however many there are.
  public double Alpha{get{return ReadyRules.Alpha/(Attempt*(Attempt+1.0));}}
  public double Days{get{return (End-Start).TotalDays;}}
  public bool Over(DateTime now){return now>=End;}
  internal Dictionary<string,object> Data(){return new Dictionary<string,object>{{"janela",Id},{"rede",Chain},{"carteira",Wallet},{"estrategia",Strategy},{"criterios",Criteria},{"inicio_utc",History.Text(Start)},{"fim_utc",History.Text(End)},{"tentativa",Attempt}};}
  internal static ReadyWindow Of(HistoryEvent e){
   var w=new ReadyWindow{Id=e.Text("janela"),Chain=e.Text("rede"),Wallet=e.Text("carteira"),Strategy=e.Text("estrategia"),Criteria=e.Text("criterios"),Start=History.Time(e.Text("inicio_utc")),End=History.Time(e.Text("fim_utc")),Attempt=(int)(e.Number("tentativa")??0),Run=e.Run.Copy()};
   return w.Id==""||w.Start==DateTime.MinValue||w.End<=w.Start||w.Attempt<1?null:w;
  }
 }
 // The evidence of one key inside one hour of one network, strategy, cohort and build. Strategy empty = does not apply to one of them.
 public sealed class ReadySum {public string Key="",Chain="",Strategy="",Cohort="",Build="";public DateTime At;public double Good,Total;public Dictionary<string,int> Why=new Dictionary<string,int>();}
 // A manual sale of an automatic position. Its result says something about the person, not about the strategy.
 public sealed class ReadyTouch {public string Wallet="",Address="";public DateTime At;}

 // The file of the windows: only appended, each line with the hash of the line before it. Nothing is written before the first window.
 public sealed class ReadyBook {
  public const string Opened="prontidao_janela",Evidence="prontidao_evidencia",Touched="prontidao_intervencao",Made="prontidao_criador",Result="prontidao_resultado",Listener="prontidao";const int WhyKinds=12;
  readonly object gate=new object();readonly List<ReadyWindow> windows=new List<ReadyWindow>();readonly Dictionary<string,HistoryEvent> results=new Dictionary<string,HistoryEvent>(StringComparer.Ordinal);readonly List<ReadySum> stored=new List<ReadySum>();readonly List<ReadyTouch> touches=new List<ReadyTouch>();readonly Dictionary<string,string> creators=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,ReadySum> pending=new Dictionary<string,ReadySum>(StringComparer.Ordinal),session=new Dictionary<string,ReadySum>(StringComparer.Ordinal);DateTime since=DateTime.MinValue;bool urgent;
  public readonly HistoryStore Store;internal Func<DateTime> Clock=()=>DateTime.UtcNow;public Func<RunContext> Who=()=>new RunContext();
  public ReadyBook(string folder){Store=new HistoryStore(folder){Seen=Learn};Store.Open();}
  void Learn(HistoryEvent e){lock(gate){
   if(e.Type==Opened){var w=ReadyWindow.Of(e);if(w!=null&&windows.All(x=>x.Id!=w.Id))windows.Add(w);}
   else if(e.Type==Evidence)stored.Add(new ReadySum{Key=e.Text("chave"),Chain=e.Text("rede"),Strategy=e.Text("estrategia"),Cohort=e.Run.Cohort??"",Build=e.Run.Build??"",At=e.When,Good=e.Number("bom")??0,Total=e.Number("total")??0,Why=Reasons(e["motivos"])});
   else if(e.Type==Touched)touches.Add(new ReadyTouch{Wallet=e.Text("carteira"),Address=e.Text("ca"),At=e.When});
   else if(e.Type==Made){string ca=e.Text("ca");if(!creators.ContainsKey(ca))creators[ca]=e.Text("criador");} // the first one, known at the purchase
   else if(e.Type==Result&&!results.ContainsKey(e.Text("janela")))results[e.Text("janela")]=e; // the first answer is the answer
  }}
  static Dictionary<string,int> Reasons(object o){var d=new Dictionary<string,int>();var m=o as System.Collections.IDictionary;if(m!=null)foreach(System.Collections.DictionaryEntry x in m)d[Convert.ToString(x.Key)]=Convert.ToInt32(x.Value,CultureInfo.InvariantCulture);return d;}
  public ReadyWindow[] Windows{get{lock(gate)return windows.OrderBy(w=>w.Attempt).ToArray();}}
  public HistoryEvent ResultOf(string id){lock(gate){HistoryEvent e;return results.TryGetValue(id,out e)?e:null;}}
  public ReadyTouch[] Touches{get{lock(gate)return touches.ToArray();}}
  // A window waits for its answer: until then the evidence is written.
  public bool Working{get{lock(gate)return windows.Any(w=>!w.Lost&&!results.ContainsKey(w.Id));}}
  // The end of a line that a crash cut is normal. A changed line, a hole or a lost file is not.
  public string[] Damage{get{return Store.Problems.Where(p=>p.IndexOf("incompleta",StringComparison.Ordinal)<0).ToArray();}}
  // The permanent history keeps a copy of each registration, so a window that lost can't be made to disappear by deleting this file.
  public void Confer(IEnumerable<HistoryEvent> copies){lock(gate)foreach(var e in copies){var w=ReadyWindow.Of(e);if(w==null||windows.Any(x=>x.Id==w.Id))continue;w.Lost=true;windows.Add(w);}}

  // Null = may register. The start is the moment of the registration: the past never enters.
  public string Refusal(string chain,string wallet,string strategy,double days,RunContext run){
   if(!Store.Loaded)return "o registro das janelas ainda está sendo lido";if(Store.Issue!=null)return "o disco não aceitou a última gravação";if(Damage.Length>0)return "o registro das janelas está danificado";if(string.IsNullOrEmpty(run.Cohort)||string.IsNullOrEmpty(run.Config))return "a coorte em uso ainda não foi identificada";
   if(chain!=Chains.Bsc)return "o agente só simula operações na BNB Chain";if(!ReadyRules.Lengths.Contains(days))return "a duração precisa ser uma das previstas: "+string.Join(", ",ReadyRules.Lengths)+" dias";
   var now=Clock();lock(gate){if(windows.Any(w=>w.Start>now))return "o relógio do computador está antes da última janela registrada";
    if(windows.Any(w=>!w.Lost&&!results.ContainsKey(w.Id)&&w.Chain==chain&&w.Wallet==wallet&&w.Run.Cohort==run.Cohort&&(w.Strategy==strategy||w.Strategy==""||strategy=="")))return "já há uma janela em andamento para estas operações";}
   return null;
  }
  // The event is returned so that a copy goes to the permanent history. Null = the disk did not confirm.
  public HistoryEvent Register(string chain,string wallet,string strategy,double days,RunContext run){
   string no=Refusal(chain,wallet,strategy,days,run);if(no!=null)throw new InvalidOperationException(no);var now=Clock();Step(now,true);int next;lock(gate)next=windows.Count==0?1:windows.Max(w=>w.Attempt)+1; // what was measured until now goes to the windows already open, or nowhere
   var x=new ReadyWindow{Chain=chain,Wallet=wallet,Strategy=strategy??"",Criteria=ReadyRules.Seal,Run=run.Copy(),Start=now,End=now.AddDays(days),Attempt=next};x.Id=History.Hash("janela|"+History.Text(now)+"|"+chain+"|"+wallet+"|"+strategy+"|"+run.Cohort+"|"+next,12);
   var e=new HistoryEvent{Id=x.Id,Type=Opened,At=History.Text(now),Run=run.Copy(),Data=x.Data()};if(!Store.Add(e))return null;return Store.Flush(8000)&&Windows.Any(w=>w.Id==x.Id)?e:null;
  }

  // Any thread, sometimes in the middle of the work of the engine: it only adds.
  public void Hear(ReadyFact f){Add(f.Key,f.Good,f.Total,f.Why,f.Chain,f.Strategy);}
  public void Add(string key,double good,double total,string why=null,string chain=Chains.Bsc,string strategy=null){
   var run=Who();var now=Clock();lock(gate){foreach(var d in new[]{pending,session}){string k=string.Join("|",key,chain,strategy,run.Cohort,run.Build);ReadySum s;if(!d.TryGetValue(k,out s))d[k]=s=new ReadySum{Key=key,Chain=chain??"",Strategy=strategy??"",Cohort=run.Cohort??"",Build=run.Build??""};s.At=now;s.Good+=good;s.Total+=total;if(good<total&&why!=null&&(s.Why.ContainsKey(why)||s.Why.Count<WhyKinds))StabilityHour.Count(s.Why,why);}
    if(good<total&&ReadyRules.Grave.Contains(key))urgent=true;}
  }
  public void Touch(string wallet,string address,DateTime at,RunContext run){if(Working)Store.Add(new HistoryEvent{Type=Touched,At=History.Text(at),Run=run.Copy(),Data=new Dictionary<string,object>{{"carteira",wallet},{"ca",address}}});}
  // Who created the token, as it was known when the agent bought it. The address of a service or of a launchpad is not a person: it would join tokens that have nothing in common.
  public void Creator(string address,string creator,DateTime at,RunContext run){if(!Working||!PublicApi.IsAddress(creator)||AddressBook.KindOf(creator)!=AddressKind.Unknown||CreatorOf(address)!=null)return;Store.Add(new HistoryEvent{Type=Made,At=History.Text(at),Run=run.Copy(),Data=new Dictionary<string,object>{{"ca",address},{"criador",creator.ToLowerInvariant()}}});}
  public string CreatorOf(string address){lock(gate){string c;return address!=null&&creators.TryGetValue(address,out c)?c:null;}}
  // Once an hour, at the closing, and right away when the money did not match.
  public void Step(DateTime now,bool force=false){
   List<ReadySum> all;lock(gate){if(since==DateTime.MinValue||now<since)since=now;if(!force&&!urgent&&now-since<TimeSpan.FromHours(1))return;since=now;urgent=false;all=pending.Values.ToList();pending.Clear();}
   if(!Working)return;foreach(var s in all){var data=new Dictionary<string,object>{{"chave",s.Key},{"rede",s.Chain},{"estrategia",s.Strategy},{"bom",Math.Round(s.Good,3)},{"total",Math.Round(s.Total,3)}};if(s.Why.Count>0)data["motivos"]=s.Why;Store.Add(new HistoryEvent{Type=Evidence,At=History.Text(now),Run=Named(s),Data=data});}
  }
  RunContext Named(ReadySum s){var r=Who().Copy();r.Cohort=s.Cohort;r.Build=s.Build;return r;}
  // What was measured inside the window under its own rules, with what is not on the disk yet. Another cohort is another experiment.
  public ReadySum[] Of(ReadyWindow w){lock(gate)return stored.Where(s=>s.At>w.Start).Concat(pending.Values).Where(s=>s.At<w.End&&s.Cohort==w.Run.Cohort&&s.Chain==w.Chain&&Speaks(s,w)).ToArray();}
  // Empty = the whole program. In a reconciliation the field carries the wallet: the money of the window is the one of its wallet, whatever its strategy is.
  static bool Speaks(ReadySum s,ReadyWindow w){return s.Strategy==""||(s.Key==ReadyFeed.Reconciled?s.Strategy==w.Wallet:w.Strategy==""||s.Strategy==w.Strategy);}
  // Since the program opened. It is shown and never counts.
  public ReadySum[] Session(string chain,string cohort){lock(gate)return session.Values.Where(s=>s.Chain==chain&&s.Cohort==cohort).ToArray();}
  public HistoryEvent Close(ReadyWindow w,Dictionary<string,object> data,RunContext run){var e=new HistoryEvent{Id=History.Hash("resultado|"+w.Id),Type=Result,At=History.Text(Clock()),Run=run.Copy(),Data=data};Store.Add(e);return e;}
  public void Close(){Step(Clock(),true);Store.Flush(10000);}
 }
}
