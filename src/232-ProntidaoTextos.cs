using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The answer of a window as it goes to the disk and comes back.
 public static class ReadyText {
  public static Dictionary<string,object> Data(ReadyWindow w,ReadyVerdict v){
   var d=w.Data();d["titulo"]=v.Title;d["texto"]=v.Text;d["operacoes"]=v.Positions;d["contratos"]=v.Contracts;d["sem_desfecho"]=v.Assumed;d["resultado_usd"]=v.Net;d["retorno_pct"]=v.Return;d["resumo_operacoes"]=v.Digest;
   d["respostas"]=v.Checks.Select(c=>(object)new object[]{c.Area,c.Name,c.State.ToString(),c.Have,c.Need,c.Evidence}).ToArray();return d;
  }
  // The names of the states never change, because old answers use them. A line that can't be read is missing evidence.
  public static ReadyVerdict Sealed(HistoryEvent e){
   var v=new ReadyVerdict{Positions=(int)(e.Number("operacoes")??0),Contracts=(int)(e.Number("contratos")??0),Assumed=(int)(e.Number("sem_desfecho")??0),Net=e.Number("resultado_usd"),Return=e.Number("retorno_pct"),Digest=e.Text("resumo_operacoes")};var all=e["respostas"] as IEnumerable;
   if(all!=null&&!(all is string))foreach(var x in all){var row=x as IEnumerable;if(row==null||x is string)continue;var c=row.Cast<object>().Select(o=>Convert.ToString(o,CultureInfo.InvariantCulture)).ToArray();ReadyState s;if(c.Length<6)continue;if(!Enum.TryParse(c[2],out s))s=ReadyState.Missing;v.Checks.Add(new ReadyCheck{Area=c[0],Name=c[1],State=s,Have=c[3],Need=c[4],Evidence=c[5]});}
   return v;
  }
 }

 // Results apart by network, version, strategy and cohort. They describe the past: the period was seen before it was chosen, so nothing here approves.
 public sealed class ReadyResult {
  public string Network="",Build="",Strategy="",Cohort="",Reading="",Why="";public int Positions,Contracts,Days;public double Net;public Estimate Return;
  static string Both(string a,string b){a=string.IsNullOrEmpty(a)?"não registrada":a;b=string.IsNullOrEmpty(b)?"não registrada":b;return a==b?a:a+" e "+b;} // a position that crossed an update belongs to neither side
  public static List<ReadyResult> Of(IEnumerable<EvoItem> items){
   var list=new List<ReadyResult>();
   foreach(var g in items.Where(i=>i.Done&&!i.Open).GroupBy(i=>new{Build=Both(i.First.Build,(i.Last??i.First).Build),Strategy=string.IsNullOrEmpty(i.Strategy)?"Manual":i.Strategy,Cohort=Both(i.First.Cohort,(i.Last??i.First).Cohort)}).OrderByDescending(g=>g.Max(i=>i.Closed))){
    var a=g.ToArray();list.Add(new ReadyResult{Network=Chains.Find(Chains.Bsc).Name,Build=g.Key.Build,Strategy=g.Key.Strategy,Cohort=g.Key.Cohort,Positions=a.Length,Contracts=a.Select(i=>i.Contract).Distinct(StringComparer.OrdinalIgnoreCase).Count(),Days=a.Select(i=>i.Opened.ToUniversalTime().Date).Distinct().Count(),Net=a.Sum(i=>i.Net.Value),Return=Sampling.Ratio(a.Select(i=>Tuple.Create(i.Contract,i.Net.Value*100,i.Bought)),95),Reading="Descritivo",Why="O período foi escolhido depois de visto. Para avaliar, registre uma janela."});
   }
   // The other networks are only watched. No trade is simulated there, so there is nothing to conclude.
   foreach(var c in Chains.All.Where(c=>c.Observed&&c.Id!=Chains.Bsc))list.Add(new ReadyResult{Network=c.Name,Build="nenhuma",Strategy="nenhuma",Cohort="nenhuma",Reading="Insuficiente",Why="Rede só observada: o agente não simula operações nela."});return list;
  }
 }
}
