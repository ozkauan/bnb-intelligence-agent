using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // One line of the table: one signal over the cases of one set. Every number counts pools, and the interval counts independent groups.
 public sealed class SignalScore {
  public ForensicSignal Signal;public int Cases,Judged,True,False,Missed,Quiet,Late,Unknown,Groups,CalmGroups,Useful;public double? Lead,Low,High,OverAge; // Lead = median seconds between the warning and the last reading that still had the liquidity
  static double? Part(double a,double b){return b>0?(double?)(100*a/b):null;}
  public double? Coverage{get{return Part(Judged,Cases);}}
  bool Falls{get{return True+Missed+Late>0;}}                       // without one known fall there is nothing to recognise, and 0% would be a lie
  public double? Precision{get{return Falls?Part(True,True+False):null;}}      // of the warnings, how many fell
  public double? FalseWarnings{get{return Falls?Part(False,True+False):null;}} // of the warnings, how many did not
  public double? FalseRate{get{return Part(False,False+Quiet);}}    // of the pools that stayed, how many had a warning. It is not the same as the line above
  public double? Recall{get{return Part(True,True+Missed+Late);}}   // of the falls that it could judge, how many it warned about
  public double? UsefulRecall{get{return Part(Useful,True+Missed+Late);}}
  public double? Base{get{return Part(True+Missed+Late,True+Missed+Late+False+Quiet);}} // how many fell with no signal at all: the precision of saying "always"
  public bool Enough{get{return Groups>=SignalMeter.Least&&CalmGroups>=SignalMeter.Least;}}
 }

 // Measures each warning against what happened to the pool. The question is fixed for everybody: did this pool lose its liquidity within two hours of the first time that it could be judged?
 public static class SignalMeter {
  public const string Rules="medidor-1";public const int Least=30,UsefulSeconds=60;
  static CultureInfo Br{get{return CultureInfo.GetCultureInfo("pt-BR");}}
  // Pools of one name, creator or code family, or that opened with the same value on the same day, are one event seen many times.
  public static Dictionary<string,int> Groups(ICollection<ForensicCase> cases){
   var up=new Dictionary<string,string>(StringComparer.Ordinal);Func<string,string> root=null;root=x=>{while(up[x]!=x)x=up[x]=up[up[x]];return x;};Action<string,string> join=(a,b)=>{if(!up.ContainsKey(b))up[b]=b;up[root(a)]=root(b);};var size=cases.Where(c=>c.Family!="").GroupBy(c=>c.Family).ToDictionary(g=>g.Key,g=>g.Select(c=>c.Address).Distinct().Count());
   foreach(var c in cases){up[c.Id]=c.Id;}
   foreach(var c in cases){join(c.Id,"ca|"+c.Chain+c.Address);if(c.Symbol.Trim()!="")join(c.Id,"nome|"+c.Symbol.Trim().ToLowerInvariant());if(c.Creator!="")join(c.Id,"criador|"+c.Creator);if(c.Family!=""&&size[c.Family]<=ForensicSignals.Platform)join(c.Id,"familia|"+c.Family);join(c.Id,"molde|"+c.Dex+Math.Round(Math.Log(c.Liquidity)/.02)+"|"+c.Opened.ToString("yyyyMMdd",CultureInfo.InvariantCulture));}
   var number=new Dictionary<string,int>();return cases.ToDictionary(c=>c.Id,c=>{string r=root(c.Id);int n;if(!number.TryGetValue(r,out n))number[r]=n=number.Count;return n;});
  }
  // proven = only the falls that two operators confirmed count as falls. The others leave the table: they are not "stayed".
  public static List<SignalScore> Score(IEnumerable<ForensicCase> all,bool proven=false){
   var cases=all.Where(c=>c.Closed).ToArray();var group=Groups(cases);var list=new List<SignalScore>();
   foreach(var s in ForensicSignals.All){
    var r=new SignalScore{Signal=s,Cases=cases.Length};var lead=new List<double>();var hit=new Dictionary<int,List<bool>>();var calm=new HashSet<int>();int young=0,youngBad=0,both=0,bothBad=0;
    foreach(var c in cases){
     DateTime at;if(!c.Judged.TryGetValue(s.Key,out at))continue;r.Judged++;if(!c.Decided||proven&&c.End==CaseEnd.Emptied&&!c.Proven.HasValue){r.Unknown++;continue;}
     bool fell=c.End==CaseEnd.Emptied,fired=c.Fired.TryGetValue(s.Key,out at),late=fired&&fell&&at>=c.Fell;if(!fell)calm.Add(group[c.Id]);if(late){r.Late++;continue;}
     if(c.Age<15){young++;if(fell)youngBad++;if(fired){both++;if(fell)bothBad++;}}
     if(!fired){if(fell)r.Missed++;else r.Quiet++;continue;}if(fell)r.True++;else r.False++;List<bool> h;if(!hit.TryGetValue(group[c.Id],out h))hit[group[c.Id]]=h=new List<bool>();h.Add(fell);if(fell){double sec=Math.Max(0,(c.Healthy-at).TotalSeconds);lead.Add(sec);if(sec>=UsefulSeconds)r.Useful++;}
    }
    r.Groups=hit.Count;r.CalmGroups=calm.Count;lead.Sort();if(lead.Count>0)r.Lead=lead[(lead.Count-1)/2];if(hit.Count>0){double lo,hi;Wilson(hit.Values.Average(h=>h.Count(x=>x)/(double)h.Count),hit.Count,out lo,out hi);r.Low=100*lo;r.High=100*hi;}
    // What the signal adds to the simplest rule: among the pools with less than 15 minutes, how much more than all of them fell.
    if(both>0&&s.Key!="idade")r.OverAge=100.0*bothBad/both-100.0*youngBad/young;list.Add(r);
   }return list;
  }
  internal static void Wilson(double p,int n,out double lo,out double hi){const double z=1.96;double d=1+z*z/n,mid=(p+z*z/(2*n))/d,half=z*Math.Sqrt(p*(1-p)/n+z*z/(4.0*n*n))/d;lo=Math.Max(0,mid-half);hi=Math.Min(1,mid+half);}
  static string P(double? v){return v.HasValue?v.Value.ToString("0",Br)+"%":"--";}
  public static string Text(ICollection<ForensicCase> all){
   var b=new StringBuilder();var closed=all.Where(c=>c.Closed).ToArray();b.AppendLine("Casos encerrados: "+closed.Length+"   ficaram "+closed.Count(c=>c.End==CaseEnd.Stayed)+"   esvaziaram segundo a fonte "+closed.Count(c=>c.End==CaseEnd.Emptied)+", com dois operadores "+closed.Count(c=>c.Proven.HasValue)+"   sem fim conhecido "+closed.Count(c=>c.End==CaseEnd.Unknown));
   if(closed.Length==0)return b.ToString();b.AppendLine();
   foreach(var r in Score(closed)){
    b.AppendLine(r.Signal.Title+(r.Signal.Observed?"":"   (inferência)"));if(r.Judged==0){b.AppendLine("  não medido: nenhum caso teve os dados deste sinal");continue;}
    b.AppendLine("  cobertura "+P(r.Coverage)+"   avisos "+(r.True+r.False)+"   precisão "+P(r.Precision)+" (sem sinal nenhum: "+P(r.Base)+")   avisos falsos "+P(r.FalseWarnings)+"   dos que ficaram, avisados "+P(r.FalseRate));
    b.AppendLine("  recall "+P(r.Recall)+"   com 60 s ou mais "+P(r.UsefulRecall)+"   antecedência mediana "+(r.Lead.HasValue?r.Lead.Value.ToString("0",Br)+" s":"--")+(r.OverAge.HasValue?"   a mais que a idade sozinha "+r.OverAge.Value.ToString("+0;-0;0",Br)+" pontos":""));
    b.AppendLine(r.Enough?"  "+r.Groups+" grupos independentes: precisão entre "+P(r.Low)+" e "+P(r.High):"  amostra insuficiente: "+r.Groups+" grupos avisados e "+r.CalmGroups+" que ficaram; são precisos "+Least+" de cada");
   }return b.ToString();
  }
  public const string Header="conjunto,rotulo,regras,sinal,natureza,casos,julgados,cobertura_pct,verdadeiros,falsos,perdidos,quietos,tarde,sem_fim_conhecido,precisao_pct,sem_sinal_pct,avisos_falsos_pct,falso_entre_os_que_ficaram_pct,recall_pct,recall_util_pct,antecedencia_mediana_s,a_mais_que_a_idade,grupos_avisados,grupos_que_ficaram,precisao_min_pct,precisao_max_pct,amostra";
  public static IEnumerable<string> Csv(string set,ICollection<ForensicCase> all){
   Func<double?,string> n=v=>v.HasValue?v.Value.ToString("0.##",CultureInfo.InvariantCulture):"";
   foreach(bool proven in all.Any(c=>c.Proven.HasValue)?new[]{false,true}:new[]{false})foreach(var r in Score(all,proven))yield return string.Join(",",new[]{set,proven?"dois operadores":"segundo a fonte",ForensicSignals.Rules+"/"+Rules,r.Signal.Key,r.Signal.Observed?"observado":"inferido",r.Cases.ToString(),r.Judged.ToString(),n(r.Coverage),r.True.ToString(),r.False.ToString(),r.Missed.ToString(),r.Quiet.ToString(),r.Late.ToString(),r.Unknown.ToString(),n(r.Precision),n(r.Base),n(r.FalseWarnings),n(r.FalseRate),n(r.Recall),n(r.UsefulRecall),n(r.Lead),n(r.OverAge),r.Groups.ToString(),r.CalmGroups.ToString(),n(r.Low),n(r.High),r.Judged==0?"não medido":r.Enough?"suficiente":"insuficiente"});
  }
 }
}
