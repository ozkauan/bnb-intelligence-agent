// Round P1.1, front D: laboratory 43 of the Claude Duet, "conciliacao de custos do PR 39", of 2026-12-30. Its 78 expected values come from its own account, in exact fractions, written without the code of the program.
// Expected = the number of the laboratory, calculated over the rules X1. Now = what the rules in use must give. They only differ where the rules changed on purpose, and the report says why.
// Another gas, price or fee moves these numbers: change ExecRules.Version together with them. Every pool and price is fictitious.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 sealed class DuetCase {
  public string Test,Market;public double Liquidity,Size,Expected,Now;
  public DuetCase(string test,string market,double liquidity,double size,double expected,double now){Test=test;Market=market;Liquidity=liquidity;Size=size;Expected=expected;Now=now;}
  public override string ToString(){return Test+" "+Market+" pool "+Liquidity+" entrada "+Size;}
 }
 public partial class MainForm {
  // In percent of the entry. R5 and R7 are differences, in points.
  static readonly DuetCase[] DuetCases={
   new DuetCase("R1","",10000,5,6.111621789629,6.111621789629),
   new DuetCase("R1","",10000,50,5.657184427027,5.657184427027),
   new DuetCase("R1","",10000,500,19.471233923414,19.471233923414),
   new DuetCase("R1","",50000,5,5.963469969443,5.963469969443),
   new DuetCase("R1","",50000,50,4.174391145096,4.174391145096),
   new DuetCase("R1","",50000,500,7.242387373006,7.242387373006),
   new DuetCase("R2","bsc-v2",10000,5,2.876369676977,2.876369676977),
   new DuetCase("R2","bsc-v2",10000,50,4.386082787021,4.386082787021),
   new DuetCase("R2","bsc-v2",10000,500,18.548532844714,18.548532844714),
   new DuetCase("R2","sol-pump",10000,5,4.740474891000,4.740474891000),
   new DuetCase("R2","sol-pump",10000,50,6.251184313310,6.251184313310),
   new DuetCase("R2","sol-pump",10000,500,19.968152008982,19.968152008982),
   new DuetCase("R2","eth-v2",10000,5,16.896652396360,16.896652396360),
   new DuetCase("R2","eth-v2",10000,50,5.850761907915,5.850761907915),
   new DuetCase("R2","eth-v2",10000,500,18.740162865055,18.740162865055),
   new DuetCase("R2","bsc-v2",50000,5,2.723122265025,2.723122265025),
   new DuetCase("R2","bsc-v2",50000,50,2.883119193456,2.883119193456),
   new DuetCase("R2","bsc-v2",50000,500,6.182744814542,6.182744814542),
   new DuetCase("R2","sol-pump",50000,5,4.599861726449,4.599861726449),
   new DuetCase("R2","sol-pump",50000,50,4.806959827488,4.806959827488),
   new DuetCase("R2","sol-pump",50000,500,7.999677780937,7.999677780937),
   new DuetCase("R2","eth-v2",50000,5,16.763175877400,16.763175877400),
   new DuetCase("R2","eth-v2",50000,50,4.369898935573,4.369898935573),
   new DuetCase("R2","eth-v2",50000,500,6.408797293072,6.408797293072),
   new DuetCase("R3","bsc-v2",10000,5,3.023740952232,3.023740952232),
   new DuetCase("R3","bsc-v2",10000,50,4.314493207020,4.314493207020),
   new DuetCase("R3","bsc-v2",10000,500,18.475075803825,18.475075803825),
   new DuetCase("R3","sol-pump",10000,5,9.057086449471,9.057086449471),
   new DuetCase("R3","sol-pump",10000,50,6.591461649736,6.591461649736),
   new DuetCase("R3","sol-pump",10000,500,19.931747439344,19.931747439344),
   new DuetCase("R3","eth-v2",10000,5,9.387212669584,9.387212669584),
   new DuetCase("R3","eth-v2",10000,50,5.024939140512,5.024939140512),
   new DuetCase("R3","eth-v2",10000,500,18.600065407630,18.600065407630),
   new DuetCase("R4","bsc-v2",50000,5,2.684686854791,2.684638194018),
   new DuetCase("R4","bsc-v2",50000,50,2.499486700002,2.499000145635),
   new DuetCase("R4","bsc-v2",50000,500,2.476768330834,2.471986597332),
   new DuetCase("R4","sol-pump",50000,5,4.564420358431,4.564420358431),
   new DuetCase("R4","sol-pump",50000,50,4.436587228496,4.436587228496),
   new DuetCase("R4","sol-pump",50000,500,4.403428144087,4.403428144087),
   new DuetCase("R4","eth-v2",50000,5,16.729695140400,16.729644250010),
   new DuetCase("R4","eth-v2",50000,50,3.991866499352,3.991290876806),
   new DuetCase("R4","eth-v2",50000,500,2.713052880262,2.707327923223),
   new DuetCase("R5","bsc-v2",50000,5,0.020522659050,0.020522659050),
   new DuetCase("R5","bsc-v2",50000,50,0.002045918061,0.002045918061),
   new DuetCase("R5","bsc-v2",50000,500,0.000198597462,0.000198597462),
   new DuetCase("R5","sol-pump",50000,5,0.013782681448,0.013782681448),
   new DuetCase("R5","sol-pump",50000,50,0.001205398666,0.001205398666),
   new DuetCase("R5","sol-pump",50000,500,-0.000042839899,-0.000042839899),
   new DuetCase("R5","eth-v2",50000,5,1.414779567833,1.414779567833),
   new DuetCase("R5","eth-v2",50000,50,0.141018774293,0.141018774293),
   new DuetCase("R5","eth-v2",50000,500,0.013668248388,0.013668248388),
   new DuetCase("R6","bsc-v2",50000,5,4.661741044453,4.661741044453),
   new DuetCase("R6","bsc-v2",50000,50,4.812322335103,4.812322335103),
   new DuetCase("R6","bsc-v2",50000,500,8.014826964138,8.014826964138),
   new DuetCase("R6","sol-pump",50000,5,6.475869645137,6.475869645137),
   new DuetCase("R6","sol-pump",50000,50,6.695479904262,6.695479904262),
   new DuetCase("R6","sol-pump",50000,500,9.796520164420,9.796520164420),
   new DuetCase("R6","eth-v2",50000,5,18.635723842634,18.635723842634),
   new DuetCase("R6","eth-v2",50000,50,6.290853968508,6.290853968508),
   new DuetCase("R6","eth-v2",50000,500,8.238570827455,8.238570827455),
   new DuetCase("R7","bsc-v2",50000,5,0.184520000000,0.184520000000),
   new DuetCase("R7","bsc-v2",50000,50,0.018452000000,0.018452000000),
   new DuetCase("R7","bsc-v2",50000,500,0.001845200000,0.001845200000),
   new DuetCase("R7","sol-pump",50000,5,0.254856000000,0.254856000000),
   new DuetCase("R7","sol-pump",50000,50,0.025485600000,0.025485600000),
   new DuetCase("R7","sol-pump",50000,500,0.002548560000,0.002548560000),
   new DuetCase("R7","eth-v2",50000,5,13.369860000000,13.369860000000),
   new DuetCase("R7","eth-v2",50000,50,1.336986000000,1.336986000000),
   new DuetCase("R7","eth-v2",50000,500,0.133698600000,0.133698600000),
   new DuetCase("R8","bsc-v2",50000,5,100.000000000000,100.000000000000),
   new DuetCase("R8","bsc-v2",50000,50,100.000000000000,100.000000000000),
   new DuetCase("R8","bsc-v2",50000,500,100.000000000000,100.000000000000),
   new DuetCase("R8","sol-pump",50000,5,100.000000000000,100.000000000000),
   new DuetCase("R8","sol-pump",50000,50,100.000000000000,100.000000000000),
   new DuetCase("R8","sol-pump",50000,500,100.000000000000,100.000000000000),
   new DuetCase("R8","eth-v2",50000,5,100.000000000000,100.000000000000),
   new DuetCase("R8","eth-v2",50000,50,100.000000000000,100.000000000000),
   new DuetCase("R8","eth-v2",50000,500,100.000000000000,100.000000000000)};
  static ExecResult DuetRun(string market,double liquidity,double size,Action<ExecRules> set=null,double slip=1,int failed=0,bool blocked=false){
   var m=ExecMarket.All.Single(x=>x.Id==market);var rules=ExecRules.For(m.Chain,m.FeePct);if(set!=null)set(rules);var pool=m.Pool(liquidity);
   var buy=EngineOrder.New(true,size,1,liquidity,0,.06,.8,slip);var sell=EngineOrder.New(false,buy.Recorded,1,liquidity,0,.06,.8,slip,blocked);
   return ExecAccount.Compare(new[]{new ExecLeg{Order=buy,Pool=pool,Failed=failed},new ExecLeg{Order=sell,Pool=pool,Failed=failed}},rules);
  }
  // The premises of study 10, inside this account. The deposit of Solana stays on, as in the laboratory.
  static void DuetStudy(string market,ExecRules r){double coin=market=="bsc-v2"?454.72:market=="eth-v2"?1541.31:59.04,gas=market=="bsc-v2"?.000025:market=="eth-v2"?.00011:.002;r.CoinUsd=coin;r.SwapUsd=gas*coin;r.ProtocolPct=.95;r.Approve=false;}
  static double DuetValue(DuetCase c,string m){
   Func<double,double> pct=usd=>-usd/c.Size*100;Func<Action<ExecRules>,ExecResult> run=set=>DuetRun(m,c.Liquidity,c.Size,set);
   switch(c.Test){
    case "R1":return pct(run(null).Engine);
    case "R2":return pct(run(null).Net);
    case "R3":return pct(DuetRun(m,c.Liquidity,c.Size,r=>DuetStudy(m,r),0).Net);
    case "R4":return pct(run(null).Stays);
    case "R5":return pct(run(r=>r.CoinUsd=r.Chain.CoinUsd.Base*1.1).Net-run(null).Net);
    case "R6":return pct(run(r=>r.ProtocolPct=1).Net);
    case "R7":return pct(DuetRun(m,c.Liquidity,c.Size,null,1,1).Parts[6].Usd);
    default:return pct(DuetRun(m,c.Liquidity,c.Size,null,1,0,true).Net);
   }
  }
  static void CostDuet(){
   Check(DuetCases.Length==78&&ExecRules.Version=="X3","os 78 valores valem para as regras X3");var bad=new List<string>();int moved=0;
   foreach(var c in DuetCases){if(c.Expected!=c.Now)moved++;foreach(var m in c.Market==""?new[]{"bsc-v2","eth-v2","sol-pump"}:new[]{c.Market}){double v=DuetValue(c,m);if(!Near(v,c.Now))bad.Add(c+" "+m+": "+v.ToString("0.000000000000")+" em vez de "+c.Now.ToString("0.000000000000"));}}
   Check(bad.Count==0,bad.Count+" valores do laboratorio 43 nao conferem:\n  "+string.Join("\n  ",bad));
   // Only R4 changed, in the two networks where the fee of a V2 stays in the pool, and always to a lower cost.
   Check(moved==6&&DuetCases.All(c=>c.Expected==c.Now||c.Test=="R4"&&c.Market!="sol-pump"&&c.Now<c.Expected&&c.Expected-c.Now<.006),"valores que mudaram de X1 para X3: "+moved);
   // On BNB Chain the two studies came close because two premises cancel each other: a terminal that only study 10 charges, and a fixed deviation that only this account has. Being close confirms neither.
   Func<double,double,double> cost=(terminal,slip)=>-DuetRun("bsc-v2",50000,5,r=>r.ProtocolPct=terminal,slip).Net/5*100;double now=cost(0,1),more=cost(.95,1)-now,less=cost(0,0)-now,both=cost(.95,0)-now;
   Check(more>1.8&&more<1.9&&less<-1.9&&less>-2&&Math.Abs(both)<.15,"terminal "+more+", desvio "+less+", os dois "+both);
   // Half of the impact coming back, the premise of study 10, is always between the two limits of the program.
   foreach(var h in new[]{Tuple.Create("bsc-v2",5.0,2.703662738),Tuple.Create("bsc-v2",50.0,2.6889741262),Tuple.Create("bsc-v2",500.0,4.3151476954),Tuple.Create("sol-pump",500.0,6.1688526669),Tuple.Create("eth-v2",500.0,4.5454083406)}){var r=DuetRun(h.Item1,50000,h.Item2);Check(-r.Stays/h.Item2*100<h.Item3&&h.Item3<-r.Net/h.Item2*100,"metade devolvida fica entre os limites: "+h);}
  }
 }
}
