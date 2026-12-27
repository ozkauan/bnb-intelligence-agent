using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // The numbers of one provider, added over its endpoints. Rates are always over real requests: cache and local pauses are counted apart.
 public sealed class SourceHealth {
  public string Name;public int Sent,Answered,Usable,Partial,Empty,Insufficient,HttpErrors,Limited,Timeouts,NoAnswer,Cached,Avoided,OptionalGaps,NoEvents,BadRequests,ProviderErrors,Dns;public long Bytes;public DateTime Last,LastValid;public double? Mean,Median,P95;public string LastStatus="";
  public double? Transport{get{return Sent==0?(double?)null:100.0*Answered/Sent;}}
  public double? Useful{get{return Sent==0?(double?)null:100.0*Usable/Sent;}}
  // Requests that ended without data the program could read, whatever the layer that refused them.
  public int Failed{get{return HttpErrors+Timeouts+NoAnswer+BadRequests+ProviderErrors;}}
  // Every request in one kind only, so that the sum is the number of requests. Cache and local pauses never reached the source.
  public IEnumerable<KeyValuePair<string,int>> Kinds(){
   Func<string,int,KeyValuePair<string,int>> k=(name,n)=>new KeyValuePair<string,int>(name,n);
   return new[]{k("resposta util",Usable-NoEvents),k("valida sem eventos",NoEvents),k("parcial",Partial),k("vazia",Empty),k("dados insuficientes",Insufficient),k("erro de parametros",BadRequests),k("erro do provedor",ProviderErrors),k("limite de requisicoes",Limited),k("erro HTTP",HttpErrors-Limited),k("tempo esgotado",Timeouts),k("falha de DNS",Dns),k("sem resposta",NoAnswer-Dns),k("cache recente",Cached),k("evitada por limite local",Avoided)};
  }
  // Value of the ordered series below which the given part of the samples is. Interpolated, so few samples do not jump.
  public static double? Percentile(IEnumerable<float> samples,double part){var a=samples.OrderBy(x=>x).ToArray();if(a.Length==0)return null;double at=(a.Length-1)*part;int i=(int)at;return i+1<a.Length?a[i]+(a[i+1]-a[i])*(at-i):a[i];}
  public static SourceHealth Of(string name,IEnumerable<ApiHealthRow> rows){
   var a=rows.ToArray();var all=a.SelectMany(r=>r.Samples).ToArray();var last=a.OrderByDescending(r=>r.Last).FirstOrDefault();
   return new SourceHealth{Name=name,Sent=a.Sum(r=>r.Sent),Answered=a.Sum(r=>r.Answered),Usable=a.Sum(r=>r.Usable),Partial=a.Sum(r=>r.Partial),Insufficient=a.Sum(r=>r.Insufficient),HttpErrors=a.Sum(r=>r.HttpErrors),Limited=a.Sum(r=>r.Limited),Timeouts=a.Sum(r=>r.Timeouts),NoAnswer=a.Sum(r=>r.NoAnswer),Cached=a.Sum(r=>r.Cached),Avoided=a.Sum(r=>r.Avoided),OptionalGaps=a.Sum(r=>r.OptionalGaps),NoEvents=a.Sum(r=>r.NoEvents),BadRequests=a.Sum(r=>r.BadRequests),ProviderErrors=a.Sum(r=>r.ProviderErrors),Dns=a.Sum(r=>r.Dns),Bytes=a.Sum(r=>r.Bytes),
    Empty=a.Sum(r=>r.Answered-r.Usable-r.Partial-r.Insufficient-r.BadRequests-r.ProviderErrors),Last=last==null?DateTime.MinValue:last.Last,LastStatus=last==null?"":last.LastStatus,LastValid=a.Select(r=>r.LastValid).DefaultIfEmpty(DateTime.MinValue).Max(),Mean=all.Length==0?(double?)null:all.Average(x=>(double)x),Median=Percentile(all,.5),P95=Percentile(all,.95)};
  }
 }
 public partial class MainForm {
  static bool FromHost(ApiHealthRow r,string[] host){return host[2].Split('|').Any(x=>r.Provider.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);}
  internal static List<SourceHealth> HealthBySource(){var rows=DiagnosticsLog.ApiRows();var list=Hosts.Select(h=>SourceHealth.Of(h[0],rows.Where(r=>FromHost(r,h)))).ToList();var other=rows.Where(r=>!Hosts.Any(h=>FromHost(r,h))).ToArray();if(other.Length>0)list.Add(SourceHealth.Of("Notícias (RSS)",other));return list;}
  // Readings on the screen that are past their validity, by the provider that has to renew them.
  internal Dictionary<string,int> StaleBySource(){
   var now=DateTime.UtcNow;var all=tokens.Values.ToArray();Func<DateTime,int,bool> old=(seen,minutes)=>seen!=DateTime.MinValue&&now-seen>=TimeSpan.FromMinutes(minutes);
   return new Dictionary<string,int>{{"DEX Screener",all.Count(t=>old(t.Seen,2))},{"GoPlus",all.Count(t=>old(t.SecuritySeen,5))},{"Honeypot.is",all.Count(t=>old(t.AltSeen,5))},{"GeckoTerminal",all.Count(t=>old(t.ChartSeen,5))},{"RPC BNB",all.Count(t=>old(t.ChainSeen,5))}};
  }
 }
}
