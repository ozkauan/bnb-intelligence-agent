using System;
using System.Collections.Generic;

namespace BNBIntelligence {
 // One candidate as the cycle saw it, with only what was known in that instant. Shadow weighs the same candidate with another size of wallet.
 // Safety = the report that existed then, or null when there was none: an audit that was not made is unknown. Stop = the limit of the wallet that operates.
 // Gates = why the wallet that operates did not go on. Empty = it did. Everything is a copy or is never written again.
 public sealed class DeskWeigh {
  // Judged comes in each round, also when the cost refuses it. Queued (one new quote, waits for the other), Bought and Dropped tell what happened next.
  // Confirmed in a dropped one = both new quotes, the report and the second price were good, and only the wallet that operates could not buy: its limits, its history or its cost.
  public const string Judged="avaliado",Queued="confirmado",Bought="comprado",Dropped="desistiu";
  public string Chain,Wallet,Cohort,Step,Stop;public DateTime At;public NetSeen Seen;public NetQuote Quote;public NetLook Look;public NetCharge Charge;public double ChargeAge;public NetRules Rules;public SafetyVerdict Safety;public NetGate[] Gates=new NetGate[0];public bool Confirmed;
 }
 // Nobody that listens here can change a decision. One that fails three times is not called again.
 public static class DeskFeed {
  static readonly Fan<DeskWeigh> fan=new Fan<DeskWeigh>("Ciclo das redes");static readonly HashSet<string> who=new HashSet<string>(StringComparer.Ordinal);static volatile bool heard;
  public static bool Heard{get{return heard;}}
  public static void Listen(string study,Action<DeskWeigh> hear){fan.Listen(study,hear);lock(who){who.Add(study);heard=true;}}
  public static void Silence(string study){fan.Silence(study);lock(who){who.Remove(study);heard=who.Count>0;}}
  public static void Publish(DeskWeigh w){try{fan.Raise(w);}catch(Exception){}}
  internal static void Reset(){fan.Reset();lock(who){who.Clear();heard=false;}}
 }
}
