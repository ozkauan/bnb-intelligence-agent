using System;
using System.Collections.Generic;

namespace BNBIntelligence {
 // Round P1.1. Evidence for the page of readiness (front E). A fact is always additive, "good out of total, just now", and never a percentile, an average or the total of a session:
 // "p95 up to 60 s" is published as one fact per fall, good when it was seen within 60 s. So the facts can be summed by window, network, strategy and cohort, and nobody counts one twice.
 // Nothing published = insufficient evidence, never zero. The build, the engine and the cohort are stamped by who listens.
 public sealed class ReadyFact {public string Key,Why,Chain,Strategy;public double Good,Total;public DateTime At;} // Why = the reason when it is not all good. Strategy null = does not apply
 public static class ReadyFeed {
  // A: financial integrity. B: exits. C: scanner. D: costs.
  public const string Reconciled="conciliacao_financeira",Reopened="reabertura_integra",WriteFailure="falha_gravacao_resolvida",ExitPrice="saida_preco_em_dia",FallSeen="saida_queda_detectada",
   ScannerCoverage="scanner_cobertura",ScannerTime="scanner_em_dia",CostMatch="custo_conciliado";
  public static readonly string[] Keys={Reconciled,Reopened,WriteFailure,ExitPrice,FallSeen,ScannerCoverage,ScannerTime,CostMatch};
  static readonly Fan<ReadyFact> fan=new Fan<ReadyFact>("Prontidão");
  public static void Listen(string study,Action<ReadyFact> hear){fan.Listen(study,hear);}public static void Silence(string study){fan.Silence(study);}
  public static FanListener[] Listeners{get{return fan.All;}}internal static void Reset(){fan.Reset();}
  // Throws when the fact is malformed: the defect must appear in the tests of who made it. The caller may be the engine, so call it through Tell there.
  public static void Put(string key,double good,double total,string why=null,string chain=Chains.Bsc,string strategy=null){
   if(Array.IndexOf(Keys,key)<0)throw new ArgumentException("evidencia desconhecida: "+key);if(double.IsNaN(good)||double.IsNaN(total)||double.IsInfinity(total)||good<0||total<=0||good>total)throw new ArgumentException("evidencia invalida: "+key);
   if(good<total&&string.IsNullOrEmpty(why))throw new ArgumentException("evidencia sem motivo: "+key);if(Chains.Find(chain)==null)throw new ArgumentException("rede desconhecida");
   fan.Raise(new ReadyFact{Key=key,Good=good,Total=total,Why=why,Chain=chain,Strategy=strategy,At=DateTime.UtcNow});
  }
  // For the code that decides, saves or sells: a defect of the evidence is written and never reaches the caller.
  public static void Tell(string key,double good,double total,string why=null,string chain=Chains.Bsc,string strategy=null){try{Put(key,good,total,why,chain,strategy);}catch(Exception e){try{DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Prontidão",e.GetType().Name,e.Message);}catch(Exception){}}}
 }
 // Where the fronts of round P1.1 meet the window. The same rules of round P1: a method that nobody wrote disappears, and one that fails does not stop the others.
 public partial class MainForm {
  partial void VaultStart();partial void VaultTick(DateTime now);partial void VaultClose();partial void VaultExport(string stage);partial void VaultReport(List<StudyReport> to); // front A, financial integrity
  partial void LaneStart();partial void LaneTick(DateTime now);partial void LaneClose();partial void LaneExport(string stage);partial void LaneReport(List<StudyReport> to); // front B, exits
  partial void FreshStart();partial void FreshTick(DateTime now);partial void FreshClose();partial void FreshExport(string stage);partial void FreshReport(List<StudyReport> to); // front C, scanner
  partial void CostStart();partial void CostTick(DateTime now);partial void CostClose();partial void CostExport(string stage);partial void CostReport(List<StudyReport> to); // front D, costs
  partial void ReadyStart();partial void ReadyTick(DateTime now);partial void ReadyClose();partial void ReadyExport(string stage);partial void ReadyReport(List<StudyReport> to); // front E, readiness
  // Readiness starts first and closes last, so it hears what the others say.
  void Round11Start(){Guard("P1.1: prontidão",()=>ReadyStart());Guard("P1.1: integridade",()=>VaultStart());Guard("P1.1: saídas",()=>LaneStart());Guard("P1.1: scanner",()=>FreshStart());Guard("P1.1: custos",()=>CostStart());Round2Start();}
  void Round11Tick(DateTime now){Guard("P1.1: integridade",()=>VaultTick(now));Guard("P1.1: saídas",()=>LaneTick(now));Guard("P1.1: scanner",()=>FreshTick(now));Guard("P1.1: custos",()=>CostTick(now));Guard("P1.1: prontidão",()=>ReadyTick(now));Round2Tick(now);}
  void Round11Close(){Round2Close();CloseStudy("P1.1: custos",()=>CostClose());CloseStudy("P1.1: scanner",()=>FreshClose());CloseStudy("P1.1: saídas",()=>LaneClose());CloseStudy("P1.1: integridade",()=>VaultClose());CloseStudy("P1.1: prontidão",()=>ReadyClose());}
  void Round11Export(string to){Guard("Exportar integridade",()=>VaultExport(to));Guard("Exportar saídas",()=>LaneExport(to));Guard("Exportar scanner corrigido",()=>FreshExport(to));Guard("Exportar custos",()=>CostExport(to));Guard("Exportar prontidão",()=>ReadyExport(to));Round2Export(to);}
  void Round11Reports(List<StudyReport> to){Guard("Relatório integridade",()=>VaultReport(to));Guard("Relatório saídas",()=>LaneReport(to));Guard("Relatório scanner corrigido",()=>FreshReport(to));Guard("Relatório custos",()=>CostReport(to));Guard("Relatório prontidão",()=>ReadyReport(to));Round2Reports(to);}
 }
}
