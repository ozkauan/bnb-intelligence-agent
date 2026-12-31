using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Text;

namespace BNBIntelligence {
 // How much of a shared source an experiment may use. The source does not say how much is left, so the capacity is assumed to be the lowest
 // limit in its documentation (60 a minute) and the part of the positions is never touched. Everything unknown means "do not ask".
 public sealed class SpareQuota {
  public const int Assumed=60,Reserve=24,EverySeconds=60,TroubleMinutes=10,RestMinutes=60;
  struct Reading {public DateTime At;public long Sent,Bad;}
  readonly List<Reading> readings=new List<Reading>();readonly Queue<DateTime> own=new Queue<DateTime>();DateTime last,until;
  public int Limits{get;private set;}
  // sent = requests of the whole program to this source since it opened; bad = the ones refused or without answer.
  public void See(DateTime now,long sent,long bad){
   if(readings.Count>0&&(now<=readings[readings.Count-1].At||sent<readings[readings.Count-1].Sent||now-readings[readings.Count-1].At>TimeSpan.FromSeconds(60)))readings.Clear();
   readings.Add(new Reading{At=now,Sent=sent,Bad=bad});while(readings.Count>2&&now-readings[1].At>TimeSpan.FromMinutes(TroubleMinutes))readings.RemoveAt(0);
  }
  // Requests of the last minute, never less than the real number: the count begins at the reading just before the minute. Null = not measured yet.
  public int? Used(DateTime now){int i=readings.FindLastIndex(r=>now-r.At>=TimeSpan.FromSeconds(60));if(i<0)return null;while(own.Count>0&&now-own.Peek()>TimeSpan.FromSeconds(75))own.Dequeue();return (int)(readings[readings.Count-1].Sent-readings[i].Sent)+own.Count;}
  // Null = may ask once now. critical = contracts of positions and orders that the monitor reads, 30 in each request.
  public string Refusal(DateTime now,int critical){
   if(Limits>1)return "a fonte limitou duas consultas do estudo, que fica parado até o programa reabrir";if(now<until)return "a fonte limitou uma consulta do estudo, que espera uma hora";
   var used=Used(now);if(!used.HasValue)return "medindo o uso da fonte";if(readings[readings.Count-1].Bad>readings[0].Bad)return "a fonte falhou nos últimos dez minutos";
   if(used.Value+1>Assumed-Reserve*Math.Max(1,(critical+29)/30))return "a cota restante é das posições";if(now-last<TimeSpan.FromSeconds(EverySeconds))return "uma consulta por minuto";return null;
  }
  public void Take(DateTime now){last=now;own.Enqueue(now);}
  public void Limited(DateTime now){Limits++;until=now.AddMinutes(RestMinutes);}
 }
 public static partial class PublicApi {
  const string Dex="api.dexscreener.com";
  public const string SpareName="estudo experimental (DEX)";
  // Everything the program asked of the source, without the experiment, which is counted apart.
  internal static void DexUse(out long sent,out long bad){var rows=DiagnosticsLog.ApiRows().Where(r=>r.Provider==Dex).ToArray();sent=rows.Sum(r=>(long)r.Sent);bad=rows.Sum(r=>(long)r.HttpErrors+r.Timeouts+r.NoAnswer);}
  // The pause of a source after HTTP 429 and the ten minutes after it.
  internal static bool Pressed(DateTime now){var pause=Limit("https://"+Dex+"/tokens");lock(pause)return pause.Until!=DateTime.MinValue&&now<pause.Until.AddMinutes(SpareQuota.TroubleMinutes);}
  // The pause itself, without the ten minutes after it.
  internal static bool DexPaused(DateTime now){var pause=Limit("https://"+Dex+"/tokens");lock(pause)return pause.Until!=DateTime.MinValue&&now<pause.Until;}
  sealed class SpareClient:TimedClient {protected override WebRequest GetWebRequest(Uri uri){var r=base.GetWebRequest(uri);r.ConnectionGroupName="estudo";r.Timeout=6000;return r;}}
  // One request of an experiment, at most 30 contracts. It has its own connection and its own record, and a limit answered to it does not start the pause that
  // the positions share. The clock and the health of the source do not learn from it.
  internal static QuoteBatch FetchSpare(string[] ids,out bool limited){
   limited=false;var batch=new QuoteBatch();foreach(var ca in ids.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).Take(30))batch.Requested.Add(ca);if(batch.Requested.Count==0)return batch;LaneOutside(Dex,LaneUse.Study);
   string url="https://"+Dex+"/tokens/v1/bsc/"+string.Join(",",batch.Requested);var sw=Stopwatch.StartNew();
   try{using(var w=new SpareClient()){
     w.Headers[HttpRequestHeader.UserAgent]="BNB-Intelligence-Research/1.0";w.Encoding=Encoding.UTF8;var asked=DateTime.UtcNow;string raw=w.DownloadString(url);answerRoute=url;answerAsked=asked;answerAge=HeaderAge(w);
     var rows=Serializer().DeserializeObject(raw);if(!(rows is System.Collections.IList))throw new Exception("Resposta DEX inesperada");
     foreach(var p in A(rows)){var t=ParseRow(p,true);if(t==null||!batch.Requested.Contains(t.Address))continue;if(t.Price.HasValue)batch.Rows.Add(t);else batch.Empty.Add(t);}
     DiagnosticsLog.Api(SpareName,"/tokens/v1/bsc/{id}","","HTTP OK / JSON",sw.ElapsedMilliseconds,Encoding.UTF8.GetByteCount(raw),false);
   }}catch(Exception e){
    var web=e as WebException;var answer=web==null?null:web.Response as HttpWebResponse;limited=answer!=null&&(int)answer.StatusCode==429;foreach(var ca in batch.Requested)batch.Failed.Add(ca);batch.Errors.Add(e.Message);
    DiagnosticsLog.Api(SpareName,"/tokens/v1/bsc/{id}","",DiagnosticsLog.ErrorCode(e),sw.ElapsedMilliseconds,0,true);
   }return batch;
  }
 }
}
