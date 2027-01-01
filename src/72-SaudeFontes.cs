using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // The numbers of one provider, added over its endpoints. Rates are always over real requests: cache and local pauses are counted apart.
 public sealed class SourceHealth {
  public string Name;public int Sent,Answered,Usable,Partial,Empty,Insufficient,HttpErrors,Limited,Timeouts,NoAnswer,Cached,Avoided,OptionalGaps,NoEvents,BadRequests,ProviderErrors,Dns,NotYet;public long Bytes;public DateTime Last,LastValid;public double? Mean,Median,P95;public string LastStatus="";
  public double? Transport{get{return Sent==0?(double?)null:100.0*Answered/Sent;}}
  public double? Useful{get{return Sent==0?(double?)null:100.0*Usable/Sent;}}
  // Requests that ended without data the program could read, whatever the layer that refused them.
  public int Failed{get{return HttpErrors+Timeouts+NoAnswer+BadRequests+ProviderErrors+NotYet;}}
  // Every request in one kind only, so that the sum is the number of requests. Cache and local pauses never reached the source.
  public IEnumerable<KeyValuePair<string,int>> Kinds(){
   Func<string,int,KeyValuePair<string,int>> k=(name,n)=>new KeyValuePair<string,int>(name,n);
   return new[]{k("resposta util",Usable-NoEvents),k("valida sem eventos",NoEvents),k("parcial",Partial),k("vazia",Empty),k("dados insuficientes",Insufficient),k("erro de parametros",BadRequests),k("bloco ainda indisponivel",NotYet),k("erro do provedor",ProviderErrors),k("limite de requisicoes",Limited),k("erro HTTP",HttpErrors-Limited),k("tempo esgotado",Timeouts),k("falha de DNS",Dns),k("sem resposta",NoAnswer-Dns),k("cache recente",Cached),k("evitada por limite local",Avoided)};
  }
  // Value of the ordered series below which the given part of the samples is. Interpolated, so few samples do not jump.
  public static double? Percentile(IEnumerable<float> samples,double part){var a=samples.OrderBy(x=>x).ToArray();if(a.Length==0)return null;double at=(a.Length-1)*part;int i=(int)at;return i+1<a.Length?a[i]+(a[i+1]-a[i])*(at-i):a[i];}
  public static SourceHealth Of(string name,IEnumerable<ApiHealthRow> rows){
   var a=rows.ToArray();var all=a.SelectMany(r=>r.Samples).ToArray();var last=a.OrderByDescending(r=>r.Last).FirstOrDefault();
   return new SourceHealth{Name=name,Sent=a.Sum(r=>r.Sent),Answered=a.Sum(r=>r.Answered),Usable=a.Sum(r=>r.Usable),Partial=a.Sum(r=>r.Partial),Insufficient=a.Sum(r=>r.Insufficient),HttpErrors=a.Sum(r=>r.HttpErrors),Limited=a.Sum(r=>r.Limited),Timeouts=a.Sum(r=>r.Timeouts),NoAnswer=a.Sum(r=>r.NoAnswer),Cached=a.Sum(r=>r.Cached),Avoided=a.Sum(r=>r.Avoided),OptionalGaps=a.Sum(r=>r.OptionalGaps),NoEvents=a.Sum(r=>r.NoEvents),BadRequests=a.Sum(r=>r.BadRequests),ProviderErrors=a.Sum(r=>r.ProviderErrors),Dns=a.Sum(r=>r.Dns),NotYet=a.Sum(r=>r.NotYet),Bytes=a.Sum(r=>r.Bytes),
    Empty=a.Sum(r=>r.Answered-r.Usable-r.Partial-r.Insufficient-r.BadRequests-r.ProviderErrors-r.NotYet),Last=last==null?DateTime.MinValue:last.Last,LastStatus=last==null?"":last.LastStatus,LastValid=a.Select(r=>r.LastValid).DefaultIfEmpty(DateTime.MinValue).Max(),Mean=all.Length==0?(double?)null:all.Average(x=>(double)x),Median=Percentile(all,.5),P95=Percentile(all,.95)};
  }
 }
 public partial class MainForm {
  // What a study asked never counts as the source of the agent, whatever the name of its server.
  static bool FromHost(ApiHealthRow r,string[] host){return !r.Provider.StartsWith("estudo ",StringComparison.Ordinal)&&host[2].Split('|').Any(x=>r.Provider.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);}
  internal static List<SourceHealth> HealthBySource(){var rows=DiagnosticsLog.ApiRows();var list=Hosts.Select(h=>SourceHealth.Of(h[0],rows.Where(r=>FromHost(r,h)))).ToList();foreach(var g in rows.Where(r=>!Hosts.Any(h=>FromHost(r,h))).GroupBy(r=>SourceName(r.Provider)).OrderBy(g=>g.Key,StringComparer.Ordinal))list.Add(SourceHealth.Of(g.Key,g));return list;}
  // Until build 529 everything without a name of its own was added up as news, also the nodes and the markets of the studies. The old hours keep that sum under the old name.
  const string News="Notícias (Cointelegraph)",OldNews="Notícias (RSS)";
  internal static string SourceLabel(string name){return name.StartsWith(OldNews,StringComparison.Ordinal)?name.Insert(OldNews.Length," e estudos, contagem até a build 529"):name;}
  // One line for each source, and for a study also the network, the operator and who asked. Without ":", which separates the source from the kind of answer.
  internal static string SourceName(string provider){
   if(provider=="cointelegraph.com")return News;if(provider==PublicApi.SpareName)return "Scanner experimental, DEX Screener na BNB Chain";string who=provider.StartsWith("estudo P1 ",StringComparison.Ordinal)?"Estudos":provider.StartsWith("estudo P2 ",StringComparison.Ordinal)?"Redes":null;if(who==null)return provider.Replace(':',' ');
   string rest=provider.Substring(10);var chain=Chains.All.FirstOrDefault(c=>rest.EndsWith(" "+c.Id,StringComparison.Ordinal));string name=chain==null?rest:rest.Substring(0,rest.Length-chain.Id.Length-1);var s=SpareWeb.Sources.FirstOrDefault(x=>x.Name==name);
   string shown=name=="DEX"?"DEX Screener":name=="Gecko"?"GeckoTerminal":s!=null&&s.Host=="api.gopluslabs.io"?"GoPlus":s!=null&&s.Host=="api.honeypot.is"?"Honeypot.is":name;return who+", "+shown+(s==null||s.Operator==null?"":" ("+s.Operator+")")+(chain==null||shown.Contains(chain.Name)?"":" na "+chain.Name);
  }
  // Readings on the screen that are past their validity, by the provider that has to renew them.
  internal Dictionary<string,int> StaleBySource(){
   var now=DateTime.UtcNow;var all=tokens.Values.ToArray();Func<DateTime,int,bool> old=(seen,minutes)=>seen!=DateTime.MinValue&&now-seen>=TimeSpan.FromMinutes(minutes);
   return new Dictionary<string,int>{{"DEX Screener",all.Count(t=>old(t.Seen,2))},{"GoPlus",all.Count(t=>old(t.SecuritySeen,5))},{"Honeypot.is",all.Count(t=>old(t.AltSeen,5))},{"GeckoTerminal",all.Count(t=>old(t.ChartSeen,5))},{"RPC BNB",all.Count(t=>old(t.ChainSeen,5))}};
  }
 }
}
