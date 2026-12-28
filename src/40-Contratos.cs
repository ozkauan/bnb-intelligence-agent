using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BNBIntelligence {
 // ---- Shared data contracts of the permanent history. Schema 1. Change a field here only by adding a new one: files of every build stay readable.
 // Every time is UTC text, "2026-01-05T10:17:30.1234567Z". Unknown is null or "", never zero and never a guess.
 public static class History {
  public const int Schema=1;
  // Types of event.
  public const string SessionStart="sessao_inicio",SessionEnd="sessao_fim",Version="marcador",Operation="operacao",Settings="configuracao",Validation="validacao",Hour="hora",Export="exportacao",Audit="auditoria",Import="importacao";
  // Where an event came from. "ao vivo" = written while it happened. The others were rebuilt later from a record of the time.
  public const string Live="ao vivo",FromLogs="registros da sessão",FromWallet="histórico da carteira",FromPackage="diagnóstico importado";
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  public static string Text(DateTime utc){return utc==DateTime.MinValue?"":utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffffff'Z'",Inv);}
  public static DateTime Time(string s){DateTime t;return DateTime.TryParse(s,Inv,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out t)?t:DateTime.MinValue;}
  public static string Hash(string text,int size=16){using(var h=SHA256.Create())return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b=>b.ToString("x2",Inv))).Substring(0,size);}
 }

 // Who was running when something happened. Five different things that must never be mixed:
 // Build = number of the program. Engine = version of the decision rules. Session = one opening of the program.
 // Config = identity of the parameters. Cohort = decisions made under equal rules and parameters, across any number of builds and sessions.
 public sealed class RunContext {
  public string Build="",Engine="",Session="",Config="",Cohort="";
  public RunContext Copy(){return (RunContext)MemberwiseClone();}
  // The parameters that change a decision: the engine key plus the chosen mode of wallets.
  public static string ConfigId(string replayKey,string mode){return History.Hash(replayKey+"|modo="+mode,12);}
 }

 // One line of the permanent journal. Id identifies the fact itself, so the same fact read twice (restart, import) is stored once.
 public sealed class HistoryEvent {
  public int V=History.Schema;public long Seq;public string Id="",Type="",At="",Origin=History.Live;public RunContext Run=new RunContext();public Dictionary<string,object> Data=new Dictionary<string,object>();
  internal DateTime When{get{return History.Time(At);}}
  public object this[string name]{get{object v;return Data!=null&&Data.TryGetValue(name,out v)?v:null;}}
  public string Text(string name){return Convert.ToString(this[name],CultureInfo.InvariantCulture)??"";}
  public double? Number(string name){var v=this[name];if(v==null||v is bool)return null;double d;return double.TryParse(Convert.ToString(v,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&!double.IsNaN(d)&&!double.IsInfinity(d)?d:(double?)null;}
 }

 // One simulated purchase or sale, read from an event of the type "operacao". Shadow studies and laboratories never become one of these.
 public sealed class OperationFact {
  public string Id,PositionId,Wallet,Symbol,Address,Pair,Strategy,Profile,Origin;public RunContext Run;public DateTime At;public bool Buy,Final;
  public double Amount;                         // money that left (purchase) or came back (sale), costs inside
  public double? Pnl,PositionPnl,Costs,EntryMc,PlannedPrice,FillPrice,DelayMs,QuoteAgeMs; // Pnl = of this sale; PositionPnl = of the whole position, only in the final sale
  // The position is the unit of a result. Before build 522 there was no number: wallet, contract and order of the events join them.
  public static OperationFact Of(HistoryEvent e){
   if(e.Type!=History.Operation)return null;return new OperationFact{Id=e.Id,PositionId=e.Text("posicao"),Wallet=e.Text("carteira"),Symbol=e.Text("token"),Address=e.Text("ca"),Pair=e.Text("par"),Strategy=e.Text("setup"),Profile=e.Text("perfil"),Origin=e.Origin,Run=e.Run,At=e.When,Buy=e.Text("lado")=="Compra virtual",Final=e.Number("pnl_posicao").HasValue,Amount=e.Number("valor")??0,Pnl=e.Number("pnl"),PositionPnl=e.Number("pnl_posicao"),Costs=e.Number("custos"),EntryMc=e.Number("mc_entrada"),PlannedPrice=e.Number("preco_planejado"),FillPrice=e.Number("preco_execucao"),DelayMs=e.Number("atraso_ms"),QuoteAgeMs=e.Number("idade_cotacao_ms")};
  }
 }

 // The state of the program at a change of build, engine or parameters. Null money = it was not known.
 public sealed class VersionMark {
  public int Schema=History.Schema;public string Id="",At="",Reason="",Impact="",Justification="",Changes="",Origin=History.Live;public RunContext Before=new RunContext(),After=new RunContext();public int LogSchema=ConfigRecord.Schema,Rules;
  public double? Cash,Equity;public string EquityAt=""; // EquityAt = when Equity was measured, when it is not the time of the mark
  public List<HeldPosition> Open=new List<HeldPosition>();public Dictionary<string,string> Parts=new Dictionary<string,string>();public string Parameters="";
  internal DateTime When{get{return History.Time(At);}}
 }
 public sealed class HeldPosition {public string Wallet,Symbol,Address,Pair,PositionId,Opened,Build="";public double Cost;}

 // Time of one cohort. Calendar time is LastAt-FirstAt. Up = program running. Valid = every expected service working. What is left has no data.
 public sealed class CohortTime {
  public string Id="",Engine="",Config="",FirstAt="",LastAt="",Why="";public List<string> Builds=new List<string>();public double UpSeconds,ValidSeconds;public int Sessions,Interruptions,Resumes;
  // BestSeconds = longest closed stretch in a row. Stops = why the stretches ended. SetAside = valid time of an earlier rule of counting, not added.
  public double BestSeconds,SetAside;public Dictionary<string,int> Stops=new Dictionary<string,int>();
  internal double CalendarSeconds{get{var a=History.Time(FirstAt);var b=History.Time(LastAt);return a==DateTime.MinValue||b<a?0:(b-a).TotalSeconds;}}
  // Two answers that never replace each other. Observed adds every valid second under equal rules, across closings and compatible updates. It says how much was
  // seen, not that the program can stay up: that is the stretch of 72 hours in a row, kept by the validation. Neither says anything about profit.
  internal bool Observed{get{return ValidSeconds>=StabilityLog.Target*3600;}}
  internal double IdleSeconds{get{return Math.Max(0,UpSeconds-ValidSeconds-SetAside);}} // open, with some service missing
  internal double NoDataSeconds{get{return Math.Max(0,CalendarSeconds-UpSeconds);}}
 }

 // What was observed in one hour of the clock under one build, engine, set of parameters and cohort. An hour in which something changed has one of these for each side.
 // Empty = not known, never the latest one. Up = program running. Valid = every expected service working. Lost = without a record. A missing hour was not observed. Interruptions = times that the validation in progress was interrupted, for any reason.
 public sealed class ObservedHour {public DateTime Hour;public string Build="",Engine="",Config="",Cohort="";public double UpSeconds,ValidSeconds,LostSeconds;public int Interruptions;}

 // Every condition that is null or empty accepts everything. To is not included.
 public sealed class HistoryFilter {
  public DateTime From=DateTime.MinValue,To=DateTime.MaxValue;public string Build,Engine,Cohort,Session,Config,Wallet,Strategy;public string[] Types;
  static bool Same(string wanted,string value){return string.IsNullOrEmpty(wanted)||wanted==value;}
  public bool Has(HistoryEvent e){
   if(Types!=null&&Types.Length>0&&!Types.Contains(e.Type))return false;var at=e.When;if(at<From||at>=To)return false;var r=e.Run;
   if(!Same(Build,r.Build)||!Same(Engine,r.Engine)||!Same(Cohort,r.Cohort)||!Same(Session,r.Session)||!Same(Config,r.Config))return false;
   // Only operations belong to a wallet and to a strategy. With one of these filters the other events would say nothing about it.
   return string.IsNullOrEmpty(Wallet)&&string.IsNullOrEmpty(Strategy)||e.Type==History.Operation&&Same(Wallet,e.Text("carteira"))&&Same(Strategy,e.Text("setup"));
  }
 }

 // How the other parts of the program read the history. Read goes file by file and never holds the whole history in memory.
 // Safe to call from a background task; it sees everything written before the call.
 public interface IHistory {
  IEnumerable<HistoryEvent> Read(HistoryFilter filter);
  VersionMark[] Marks{get;}      // oldest first
  CohortTime[] Cohorts{get;}     // oldest first
  RunContext Now{get;}
  ObservedHour[] Observed{get;}  // oldest first, with the hour in progress. A cheap copy, safe on the screen thread
 }
}
