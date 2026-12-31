using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The limits, written before any result existed. Every hypothesis keeps the seal of the ones it was written with, and other limits can't judge it later. None of them comes from data of the project.
 public static class IdeaRules {
  public const int Version=1,Learn=30,LearnDays=3,Changed=10,Open=3,Sample=60,Days=7,DayCap=50,Deadline=45,Settle=26;public const double Alpha=.05,Missing=20,Drift=5,Hint=.10,TraitKnown=.8;
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  // Learn = independent contracts already finished before a hypothesis may be written. Sample and Days = what its own test needs, only with opportunities that begin later. DayCap = the first ones of each day that count.
  // Deadline = days. Settle = hours that the last opportunity has to finish. Missing = percent without an answer. Drift = points between the Shadow and the paper position. Hint = one-sided error accepted only to choose what is worth testing.
  public static readonly string Seal=Version+"-"+History.Hash(string.Join("|",new object[]{Version,Learn,LearnDays,Changed,Open,Sample,Days,DayCap,Deadline,Settle,Alpha,Missing,Drift,Hint,TraitKnown,IdeaRun.Hole,IdeaRun.Wait}.Select(x=>Convert.ToString(x,Inv))),10);
  // Each hypothesis of a network is one more look at the same market. The error of all of them together stays under 5%, however many are written, and the count never starts again.
  public static double AlphaOf(int attempt){return Alpha/(attempt*(attempt+1.0));}
 }

 // The difference between a hypothesis and the rules in use, in points per opportunity.
 public sealed class IdeaTally {
  public int All,Pairs,Changed,Groups,Days;public double Base,Alt,Diff,Known,Worse;public double? Low,High,AltLow,Drift; // Alt and Diff = with the floor. Known = only the ones with both answers whole. Worse = with worse costs
  public double Missing{get{return All==0?100:100.0*(All-Pairs)/All;}}
  // The error is measured between creators and between days, and the wider one rules.
  static double[] Range(IdeaPair[] rows,Func<IdeaPair,double> of,double alpha){
   var a=Quantile.Range(rows.Select(r=>Tuple.Create(r.Group,of(r),1.0)),alpha);var b=Quantile.Range(rows.Select(r=>Tuple.Create(r.Day,of(r),1.0)),alpha);return a==null||b==null?null:new[]{Math.Min(a[0],b[0]),Math.Max(a[1],b[1])};
  }
  public static IdeaTally Of(IEnumerable<IdeaPair> pairs,double alpha){
   var all=pairs.Where(p=>!p.Pending).ToArray();var x=all.Where(p=>p.Complete).ToArray();var t=new IdeaTally{All=all.Length,Pairs=x.Length,Changed=x.Count(p=>p.Changed),Groups=x.Select(p=>p.Group).Distinct(StringComparer.Ordinal).Count(),Days=x.Select(p=>p.Day).Distinct().Count()};if(x.Length==0)return t;
   t.Base=x.Average(p=>p.Base.Value);t.Alt=x.Average(p=>p.Floor.Value);t.Diff=t.Alt-t.Base;
   var whole=x.Where(p=>p.Alt.HasValue).ToArray();t.Known=whole.Length==0?0:whole.Average(p=>p.Alt.Value-p.Base.Value);var hard=x.Where(p=>p.BaseWorse.HasValue&&p.FloorWorse.HasValue).ToArray();t.Worse=hard.Length<x.Length*.8?double.NaN:hard.Average(p=>p.FloorWorse.Value-p.BaseWorse.Value);
   var drift=x.Where(p=>p.Drift.HasValue).Select(p=>p.Drift.Value).OrderBy(v=>v).ToArray();if(drift.Length>0)t.Drift=drift[drift.Length/2];
   var least=Range(x,p=>p.Floor.Value-p.Base.Value,alpha);if(least!=null)t.Low=least[0];
   // The floor can only lower the hypothesis. To say that it is worse, only what was really seen counts.
   var seen=whole.Length==0?null:Range(whole,p=>p.Alt.Value-p.Base.Value,alpha);if(seen!=null)t.High=seen[1];var own=Range(x,p=>p.Floor.Value,alpha);if(own!=null)t.AltLow=own[0];return t;
  }
 }

 // Student's t, for any confidence. It is the calculation of the readiness page, in one place for both.
 // The same numbers of the readiness page, whose files nobody outside may name. A test keeps both equal.
 public static class Quantile {
  // Quantile of the normal (Acklam), error under 1.2e-9. The studies need other confidences than 95 and 99.
  public static double Normal(double p){
   if(!(p>0&&p<1))throw new ArgumentOutOfRangeException("p");
   double[] a={-3.969683028665376e+01,2.209460984245205e+02,-2.759285104469687e+02,1.383577518672690e+02,-3.066479806614716e+01,2.506628277459239e+00},b={-5.447609879822406e+01,1.615858368580409e+02,-1.556989798598866e+02,6.680131188771972e+01,-1.328068155288572e+01},c={-7.784894002430293e-03,-3.223964580411365e-01,-2.400758277161838e+00,-2.549732539343734e+00,4.374664141464968e+00,2.938163982698783e+00},d={7.784695709041462e-03,3.224671290700398e-01,2.445134137142996e+00,3.754408661907416e+00};
   if(p>.97575)return -Normal(1-p);double q,r;if(p<.02425){q=Math.Sqrt(-2*Math.Log(p));return (((((c[0]*q+c[1])*q+c[2])*q+c[3])*q+c[4])*q+c[5])/((((d[0]*q+d[1])*q+d[2])*q+d[3])*q+1);}
   q=p-.5;r=q*q;return (((((a[0]*r+a[1])*r+a[2])*r+a[3])*r+a[4])*r+a[5])*q/(((((b[0]*r+b[1])*r+b[2])*r+b[3])*r+b[4])*r+1);
  }
  // Student's t by the same expansion of Sampling.T. With 8 degrees of freedom it is under the exact value by 0.1% at 99.6% and 0.5% at 99.95%.
  public static double T(double p,int freedom){double z=Normal(p),v=Math.Max(1,freedom),z3=z*z*z,z5=z3*z*z;return z+(z3+z)/(4*v)+(5*z5+16*z3+3*z)/(96*v*v)+(3*z5*z*z+19*z5+17*z3-15*z)/(384*v*v*v);}
  // The ratio of the two numbers, and the least and the most it can be with that error on each side. The groups are what may be independent. Null under three groups.
  public static double[] Range(IEnumerable<Tuple<string,double,double>> rows,double alpha){var e=Sampling.Ratio(rows,95);if(!e.Error.HasValue)return null;double far=T(1-alpha,e.N-1)*e.Error.Value;return new[]{e.Value.Value-far,e.Value.Value+far};}
 }

 // One candidate looked at in the past, with the numbers that made it interesting. It proves nothing: it was chosen because it looked good.
 public sealed class IdeaHint {public IdeaChange Change;public IdeaTally Past;public string Evidence="";}
 public sealed class IdeaDraft {public int Cases,Contracts,Days,Tried;public string Why="";public List<IdeaHint> Hints=new List<IdeaHint>();} // Why = what is missing when nothing can be written

 // Writes hypotheses from what already happened. The questions are a fixed list; the past only says which of them are worth a test, and the test never uses that past.
 public static class IdeaMaker {
  static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");static string N(double v,int d=1){return v.ToString("N"+d,Pt);}static string Sign(double v){return (v>0?"+":"")+N(v);}
  // The traits that tell the danger of a contract may only be asked in the stricter direction: more (1) or less (-1).
  static readonly Dictionary<string,int> Stricter=new Dictionary<string,int>(StringComparer.Ordinal){{TradeTraits.Liquidity,1},{TradeTraits.Holders,1},{TradeTraits.Risk,-1},{TradeTraits.Top,-1},{TradeTraits.Dev,-1},{TradeTraits.BuyTax,-1},{TradeTraits.SellTax,-1},{TradeTraits.RoundTrip,-1},{TradeTraits.Unknowns,-1}};
  // The newest ones, so that a pass has a known size. The choice is by time, never by result.
  public const int Most=400;static IdeaCase[] Newest(IdeaCase[] c){return c.Length<=Most?c:c.Skip(c.Length-Most).ToArray();}
  // One opportunity for each contract, the first one. Buying it again is not another proof.
  public static IdeaCase[] First(IEnumerable<IdeaCase> cases){return cases.OrderBy(c=>c.At).ThenBy(c=>c.Id,StringComparer.Ordinal).GroupBy(c=>c.Contract,StringComparer.Ordinal).Select(g=>g.First()).ToArray();}
  // Only for a refusal: the first purchase of the same token, up to one day later.
  public static IdeaCase Later(IdeaCase c,IEnumerable<IdeaCase> all){return c.Entered?null:all.Where(x=>x.Entered&&x.Contract==c.Contract&&x.Chain==c.Chain&&x.Cohort==c.Cohort&&x.At>=c.At&&x.At<c.At.AddDays(1)).OrderBy(x=>x.At).FirstOrDefault();}
  // The fixed part of the list follows the rules in use. The other part follows the names that the records have.
  public static List<IdeaChange> Questions(IdeaSettings s,IdeaCase[] bought,IdeaCase[] refused){
   var all=new List<IdeaChange>();Action<IdeaKind,double> add=(k,v)=>all.Add(new IdeaChange{Kind=k,Value=Math.Round(v,4)});
   foreach(double k in new[]{.5,.75,1.5})add(IdeaKind.Stop,Math.Min(95,s.Stop*k));foreach(double k in new[]{.5,1.5,2})add(IdeaKind.Target,s.TakeProfit*k);
   if(s.Dynamic){foreach(double k in new[]{.5,1.5,2})add(IdeaKind.Trail,s.Trail*k);foreach(double v in new[]{0,.25,.75,1.0})if(Math.Abs(v-s.Share)>1e-9)add(IdeaKind.Share,v);}
   foreach(double k in new[]{.25,.5})add(IdeaKind.Minutes,Math.Max(1,Math.Round(s.Minutes*k)));add(IdeaKind.Delay,30);add(IdeaKind.Delay,120);add(IdeaKind.Early,0);
   foreach(double k in new[]{1.0/3,.25})add(IdeaKind.Cost,s.TakeProfit*k);foreach(double k in new[]{2.0,5})add(IdeaKind.Amount,s.Amount*k);
   foreach(var name in bought.SelectMany(c=>c.Traits.Keys).Distinct(StringComparer.Ordinal).OrderBy(n=>n,StringComparer.Ordinal)){
    var known=bought.Select(c=>c.Trait(name)).Where(v=>v.HasValue).Select(v=>v.Value).OrderBy(v=>v).ToArray();if(known.Length<IdeaRules.Learn||known.Length<bought.Length*IdeaRules.TraitKnown||known[0]==known[known.Length-1])continue;
    double low=known[known.Length/3],high=known[2*known.Length/3];int side;Stricter.TryGetValue(name,out side);if(low>known[0]&&side>=0)all.Add(new IdeaChange{Kind=IdeaKind.AtLeast,Value=low,Name=name});if(high<known[known.Length-1]&&side<=0)all.Add(new IdeaChange{Kind=IdeaKind.AtMost,Value=high,Name=name});
   }
   foreach(var g in refused.Where(c=>c.Safe&&c.Reasons.Length==1&&!Rejections.Protects(c.Reasons[0])).GroupBy(c=>c.Reasons[0],StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal))all.Add(new IdeaChange{Kind=IdeaKind.Allow,Name=g.Key});return all;
  }
  // asked = what was already written for these rules. A question is not repeated until luck answers it.
  public static IdeaDraft Of(IEnumerable<IdeaCase> cases,IdeaSettings s,IdeaDesk desk,IEnumerable<string> asked,int room){
   var mine=cases.Where(c=>c.Chain==s.Chain&&c.Cohort==s.Cohort&&c.Ended).ToArray();var bought=Newest(First(mine.Where(c=>c.Entered)));var refused=First(mine.Where(c=>!c.Entered));
   var d=new IdeaDraft{Cases=mine.Length,Contracts=bought.Length,Days=bought.Select(c=>c.At.Date).Distinct().Count()};var seen=new HashSet<string>(asked??new string[0],StringComparer.Ordinal);var found=new List<IdeaHint>();
   foreach(var v in Questions(s,bought,refused)){
    var of=v.Kind==IdeaKind.Allow?Newest(First(mine.Where(v.Asks))):bought;if(of.Length<IdeaRules.Learn||of.Select(c=>c.At.Date).Distinct().Count()<IdeaRules.LearnDays)continue;d.Tried++;if(seen.Contains(v.Family))continue;
    var t=IdeaTally.Of(of.Select(c=>IdeaPair.Of(c,v,s,desk,Later(c,mine))),IdeaRules.Hint);if(t.Pairs<IdeaRules.Learn||t.Changed<IdeaRules.Changed||t.Missing>IdeaRules.Missing||!(t.Low>0)||!(t.Worse>0))continue;
    found.Add(new IdeaHint{Change=v,Past=t,Evidence=Tell(v,t,of,s,desk)});
   }
   if(d.Tried==0)d.Why="Faltam operações encerradas para escrever uma hipótese: "+d.Contracts+" de "+IdeaRules.Learn+" contratos, em "+d.Days+" de "+IdeaRules.LearnDays+" dias.";
   else if(found.Count==0)d.Why="Nenhuma das "+d.Tried+" perguntas examinadas mostrou diferença que valha um teste.";
   d.Hints=found.OrderByDescending(h=>h.Past.Low).ThenBy(h=>h.Change.Key,StringComparer.Ordinal).GroupBy(h=>h.Change.Family,StringComparer.Ordinal).Select(g=>g.First()).Take(Math.Max(0,room)).ToList();return d;
  }
  static string Tell(IdeaChange v,IdeaTally t,IdeaCase[] of,IdeaSettings s,IdeaDesk desk){
   string text="Em "+t.Pairs+" contratos já encerrados, "+t.Changed+" teriam outro resultado: "+Sign(t.Diff)+" pontos por oportunidade, na média.";
   if(v.Kind==IdeaKind.Allow)return text+" O agente não comprou nenhum deles.";var ends=of.Select(c=>new{C=c,Base=IdeaRun.Of(c,new IdeaChange(),s,desk),Alt=IdeaRun.Of(c,v,s,desk)}).Where(x=>x.Base.Known&&x.Alt.Known).ToArray();
   var other=ends.Where(x=>x.Alt.State==IdeaState.Closed&&x.Base.State==IdeaState.Closed&&(x.Alt.Why!=x.Base.Why||x.Alt.Exit!=x.Base.Exit)).ToArray();int skipped=ends.Count(x=>x.Alt.State==IdeaState.Skipped&&x.Base.State==IdeaState.Closed),lost=ends.Count(x=>x.Alt.State==IdeaState.Skipped&&x.Base.State==IdeaState.Closed&&x.Base.Net<=0);
   if(skipped>0)text+=" Deixaria de entrar em "+skipped+", e "+lost+" deles deram prejuízo.";
   if(other.Length>0){var top=other.GroupBy(x=>x.Base.Why).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal).First();text+=" "+top.Count()+" das saídas que mudariam foram por \""+Names.Human(top.Key)+"\".";}return text;
  }
 }

 public enum IdeaAnswer {Waiting,Better,LessBad,Worse,Same,Few}
 public sealed class IdeaVerdict {
  public IdeaAnswer Answer;public IdeaTally Tally=new IdeaTally();public string Why="";
  public const string Constant="Nenhum resultado muda uma regra. Uma hipótese boa só pede uma decisão do Kauan, e usá-la abriria outra coorte.";
  public string Title{get{switch(Answer){case IdeaAnswer.Better:return "Melhor no Shadow, para revisão";case IdeaAnswer.LessBad:return "Perde menos, mas não prova ganho";case IdeaAnswer.Worse:return "Pior";case IdeaAnswer.Same:return "Sem diferença provada";case IdeaAnswer.Few:return "Amostra insuficiente";default:return "Em teste";}}}
 }
 public static class IdeaJudge {
  static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");static string N(double v){return v.ToString("N1",Pt);}
  // Once, when the sample is complete or the time is over. late = the deadline came first.
  public static IdeaVerdict Of(IdeaPair[] pairs,double alpha,bool late){
   var t=IdeaTally.Of(pairs,alpha);var v=new IdeaVerdict{Tally=t,Answer=IdeaAnswer.Few};int need=IdeaRules.Sample;
   if(t.All<need||t.Days<IdeaRules.Days){v.Why=(late?"O prazo acabou com ":"Só ")+t.All+" de "+need+" contratos, em "+t.Days+" de "+IdeaRules.Days+" dias.";return v;}
   if(t.Missing>IdeaRules.Missing){v.Why=N(t.Missing)+"% dos casos ficaram sem resposta, por falta de cotação ou de custo. O máximo é "+N(IdeaRules.Missing)+"%.";return v;}
   if(t.Drift>IdeaRules.Drift){v.Why="O Shadow das regras em uso ficou a "+N(t.Drift.Value)+" pontos das operações simuladas. Ele não as reproduz bem o bastante para comparar.";return v;}
   if(t.Changed<IdeaRules.Changed){v.Answer=IdeaAnswer.Same;v.Why="Só "+t.Changed+" contratos teriam outro resultado.";return v;}
   string range=" Diferença de "+N(t.Diff)+" pontos por oportunidade, e o limite de baixo é "+(t.Low.HasValue?N(t.Low.Value):"desconhecido")+".";
   if(t.Low>0&&t.Worse>0){v.Answer=t.AltLow>0?IdeaAnswer.Better:IdeaAnswer.LessBad;v.Why="Foi melhor que as regras em uso nos casos novos, também com custos piores."+range+(v.Answer==IdeaAnswer.LessBad?" Mesmo assim, o resultado dela sozinha não prova ganho.":"");}
   else if(t.High<0){v.Answer=IdeaAnswer.Worse;v.Why="Foi pior que as regras em uso nos casos novos."+range;}
   else{v.Answer=IdeaAnswer.Same;v.Why=(t.Low>0?"A vantagem some com custos piores.":"O intervalo inclui zero: não prova vantagem nem desvantagem.")+range;}
   return v;
  }
 }
}
