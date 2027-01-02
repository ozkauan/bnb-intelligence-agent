using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BNBIntelligence {
 // The clock of the computer was put back while a position is open. EXPERIMENTAL and off (EngineLab.Clock): without it every quote kept by the engine belongs to a
 // moment that did not come yet, a new one cannot replace it, and the exits wait until the clock arrives there again. With it on, what the engine keeps in memory
 // moves back by the same time, so each thing keeps the age that it had. No price is changed or invented, and nothing that was saved in a wallet is touched: the
 // deadline of a position still follows the date of its purchase.
 public sealed partial class QuoteLedger {
  internal static DateTime Less(DateTime at,TimeSpan back){return at>DateTime.MinValue+back?at-back:at;}
  internal void Back(TimeSpan back){
   pruned=Less(pruned,back);var done=new HashSet<Shot>();Action<Shot> move=s=>{if(s==null||!done.Add(s))return;s.After=Less(s.After,back);s.First=Less(s.First,back);s.Last=Less(s.Last,back);};
   foreach(var p in pools.Values){p.Seen=Less(p.Seen,back);move(p.Now);foreach(var key in p.Past.Keys.ToArray())p.Past[key]=Less(p.Past[key],back);foreach(var l in p.Lanes.Values){l.Last=Less(l.Last,back);move(l.Shot);}}
  }
 }

 public static partial class PublicApi {
  // The pause that a provider asked for lasts the seconds that it asked, and not until an hour of a clock that changed.
  internal static void LimitsBack(TimeSpan back){lock(Limits)foreach(var x in Limits.Values)lock(x)x.Until=QuoteLedger.Less(x.Until,back);}
 }

 public partial class MainForm {
  internal const double ClockSlack=5;DateTime clockMark;readonly Stopwatch clockRun=Stopwatch.StartNew();internal int ClockBacks;
  // Before each pass of the monitor, against a counter that Windows does not change. Small corrections are left alone: they cost less than one pass.
  void ClockTick(){
   var now=DateTime.UtcNow;var back=clockMark==DateTime.MinValue?TimeSpan.Zero:clockMark+clockRun.Elapsed-now;clockMark=now;clockRun.Restart();if(back.TotalSeconds<=ClockSlack)return;
   ClockBacks++;bool on=EngineLab.On(EngineLab.Clock);int open=books.Values.Sum(b=>b.Positions.Count);
   DiagnosticsLog.Write("relogio_motor","recuo_s,posicoes_abertas,protegido,efeito",back.TotalSeconds,open,on,on?"as horas guardadas recuaram junto":"as saídas podem esperar até a hora antiga");
   Log("O relógio do computador voltou "+Math.Round(back.TotalSeconds)+" s."+(on?"":open>0?" As saídas podem atrasar até ele alcançar a hora anterior.":""));if(!on)return;
   // An order waits for a price later than itself. Its hour belongs to the other clock, so it is dropped instead of guessed.
   if(queues.Count+watches.Count>0)CancelQueues("O relógio do computador voltou");ledger.Back(back);followLedger.Back(back);PublicApi.LimitsBack(back);
   foreach(var t in new HashSet<Token>(tokens.Values.Concat(trackedQuotes.Values).Concat(exitProof.Values).Concat(emptyPools.Values.Select(x=>x.Last)).Concat(new[]{selected}).Where(t=>t!=null)))TokenBack(t,back);
   foreach(var x in emptyPools.Values){x.First=QuoteLedger.Less(x.First,back);x.Checked=QuoteLedger.Less(x.Checked,back);x.Back=QuoteLedger.Less(x.Back,back);x.BackLast=QuoteLedger.Less(x.BackLast,back);x.BackKept=QuoteLedger.Less(x.BackKept,back);if(x.Proof!=null)x.Proof.Seen=QuoteLedger.Less(x.Proof.Seen,back);}
   EngineLab.Differ(EngineLab.Clock,"relógio voltou "+Math.Round(back.TotalSeconds)+" s","","as cotações novas esperariam a hora antiga","as horas guardadas recuaram junto");
  }
  // Only the hours that this computer wrote. Origin and the candles carry the hour of the source.
  static void TokenBack(Token t,TimeSpan back){
   t.Seen=QuoteLedger.Less(t.Seen,back);t.Processed=QuoteLedger.Less(t.Processed,back);t.FirstSeen=QuoteLedger.Less(t.FirstSeen,back);t.NotBefore=QuoteLedger.Less(t.NotBefore,back);t.Asked=QuoteLedger.Less(t.Asked,back);
   t.SecuritySeen=QuoteLedger.Less(t.SecuritySeen,back);t.AltSeen=QuoteLedger.Less(t.AltSeen,back);t.HolderAltSeen=QuoteLedger.Less(t.HolderAltSeen,back);t.ChainSeen=QuoteLedger.Less(t.ChainSeen,back);t.ChartSeen=QuoteLedger.Less(t.ChartSeen,back);t.LinksAt=QuoteLedger.Less(t.LinksAt,back);
   t.VolumeBaseSeen=QuoteLedger.Less(t.VolumeBaseSeen,back);t.VolumeNextSeen=QuoteLedger.Less(t.VolumeNextSeen,back);
  }
 }
}
