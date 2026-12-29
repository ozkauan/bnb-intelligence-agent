using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Every pool that the agent refused, followed or not. Looking only at the refusals that were followed to the end hides the ones that died or had no place, and
 // makes the refused tokens look better than they were. Here each pool is counted once a day, always with what is not known about it and why.
 public sealed class RefusalCase {
  public string Id,CA,Pair,Dex,Reason,Filter,Build,Outside,Stage,Outcome,Why; // Outside = why it is not part of the sample. Stage = the best way it was followed
  public DateTime First,Last,Closed;public int Refusals,Readings;public bool NoPlace,Eligible,Drawn;public double? Price,Liquidity,Score,Age;
  public Dictionary<string,string> Gaps=new Dictionary<string,string>(); // horizon in minutes -> why there is no measure
  // Seen by chance: quotes that arrived for other reasons, without any request of the study. They exist only while the token stays on the radar.
  public int Seen;public double? SeenHigh,SeenLow,SeenLast,SeenMinutes;public bool SeenDry;
  [ScriptIgnore] public DateTime Saved;[ScriptIgnore] public string Key{get{return ObservationResearch.Key(CA,Pair,Dex);}}
  [ScriptIgnore] public bool Open{get{return Outcome==RefusalFunnel.Running;}}
 }
 public static class RefusalFunnel {
  public const string Version="F1",Running="em andamento",Full="acompanhado por completo",Partial="acompanhado em parte",NoQuote="sem cotação",Dry="perdeu a liquidez",Never="sem acompanhamento",Cut="interrompido";
  public const string StageFull="completo",StageLight="leve",StageDrawn="sorteio",StageNone="nenhum",DrawExperiment="Sorteio fora da amostra";
  public const int Minutes=130,Hours=24,Most=20000,DrawPercent=10,DrawPlaces=60,KeepDays=14;public const long KeepBytes=33554432,FileBytes=16777216;
  public static readonly string[] Outcomes={Running,Full,Partial,Dry,NoQuote,Cut,Never};
  static int Rank(string stage){return stage==StageFull?3:stage==StageLight?2:stage==StageDrawn?1:0;}
  static int Worth(string outcome){return outcome==Full?4:outcome==Dry?3:outcome==Partial?2:outcome==NoQuote?1:0;}
  public static void Follow(RefusalCase c,string stage){if(Rank(stage)>Rank(c.Stage))c.Stage=stage;}
  // The same pool always has the same answer, on any computer and in any order, so who is followed does not depend on how the token is doing.
  public static bool Draw(string key,DateTime day){return Convert.ToInt32(History.Hash("sorteio "+Version+"|"+key.ToLowerInvariant()+"|"+day.ToString("yyyyMMdd",CultureInfo.InvariantCulture),8).Substring(0,6),16)%100<DrawPercent;}
  // What a finished study says about the case. Two studies of one pool keep the better of the two.
  public static bool Finish(RefusalCase c,ShadowStudy a,DateTime now){
   var ok=ShadowStudy.Horizons.Where(h=>{double? v;return a.Raw.TryGetValue(h.ToString(CultureInfo.InvariantCulture),out v)&&v.HasValue;}).ToArray();int readings=a.Trace==null?a.Samples:Math.Max(a.Samples,a.Trace.Readings);
   string what=a.Trace!=null&&Rejections.Gone(a).HasValue?Dry:readings==0||ok.Length==0&&a.Samples==0?NoQuote:ok.Length==ShadowStudy.Horizons.Length?Full:Partial;if(!c.Open&&Worth(what)<=Worth(c.Outcome))return false;
   var gaps=new Dictionary<string,string>();if(what!=Dry)foreach(var h in ShadowStudy.Horizons.Except(ok)){string k=h.ToString(CultureInfo.InvariantCulture),why;gaps[k]=c.Gaps.TryGetValue(k,out why)?why:"o programa estava fechado ou parado";}
   c.Outcome=what;c.Closed=now;c.Readings=readings;c.Gaps=gaps;c.Why=what==Full?null:what==Dry?"o pool ficou sem liquidez durante o acompanhamento":string.Join("; ",gaps.GroupBy(g=>g.Value).Select(g=>string.Join(", ",g.Select(x=>x.Key))+" min: "+g.Key));return true;
  }
  // The windows of the study in which a reading is expected now.
  public static IEnumerable<string> Due(ShadowStudy a,DateTime now){foreach(int h in ShadowStudy.Horizons){string k=h.ToString(CultureInfo.InvariantCulture);if(!a.Quality.ContainsKey(k)&&now>=a.Started.AddMinutes(h)&&now<=a.Started.AddMinutes(h+(h<=15?2:5)))yield return k;}}
  // What passed by is only taken while the two hours of the case last, and never from a refused quote.
  public static void Pass(RefusalCase c,double? price,double? liquidity,DateTime at){
   double minutes=(at-c.First).TotalMinutes;if(minutes<=0||minutes>120)return;if(liquidity<=0||c.Liquidity>0&&liquidity<=c.Liquidity*.01)c.SeenDry=true;if(!(price>0)||!(c.Price>0))return;double move=Math.Round((price.Value/c.Price.Value-1)*100,3);
   c.Seen++;c.SeenLast=move;c.SeenMinutes=Math.Round(minutes,1);if(!(c.SeenHigh>=move))c.SeenHigh=move;if(!(c.SeenLow<=move))c.SeenLow=move;
  }
  public const string CaseHeader="ca,par,dex,motivo,filtro,build,primeira_rejeicao_utc,ultima_rejeicao_utc,rejeicoes,fora_da_amostra,acompanhamento,ficou_sem_vaga,elegivel_ao_sorteio,sorteado,desfecho,motivo_da_lacuna,encerrado_utc,leituras,preco_inicial,liquidez_inicial,nota,idade_min,vistos_de_passagem,passagem_maior_pct,passagem_menor_pct,passagem_ultima_pct,passagem_ultimo_minuto,passagem_sem_liquidez,regras";
  public static object[] Cells(RefusalCase c){return new object[]{c.CA,c.Pair,c.Dex,c.Reason,c.Filter,c.Build,c.First,c.Last,c.Refusals,c.Outside,c.Stage,c.NoPlace,c.Eligible,c.Drawn,c.Outcome,c.Why,c.Closed,c.Readings,c.Price,c.Liquidity,c.Score,c.Age,c.Seen,c.SeenHigh,c.SeenLow,c.SeenLast,c.SeenMinutes,c.SeenDry,Version};}
 }
 public sealed class FunnelSummary {
  public int All,Outside,NoPlace,Seen,SeenRise,SeenDry,Eligible,Drawn;public Dictionary<string,int> By=RefusalFunnel.Outcomes.ToDictionary(o=>o,o=>0);public Dictionary<string,int> Never=new Dictionary<string,int>(),Gaps=new Dictionary<string,int>();
  public const double Rise=50;
  public static FunnelSummary Of(IEnumerable<RefusalCase> cases){
   var s=new FunnelSummary();foreach(var c in cases){s.All++;s.By[c.Outcome]++;if(c.Outside!=null)s.Outside++;if(c.NoPlace)s.NoPlace++;if(c.Eligible)s.Eligible++;if(c.Drawn)s.Drawn++;bool never=c.Outcome==RefusalFunnel.Never;
    if(never){Add(s.Never,c.Why??"motivo não registrado");if(c.Seen>0)s.Seen++;if(c.SeenHigh>=Rise)s.SeenRise++;if(c.SeenDry)s.SeenDry++;}else foreach(var g in c.Gaps.Values)Add(s.Gaps,g);}return s;
  }
  static void Add(Dictionary<string,int> to,string k){int n;to.TryGetValue(k,out n);to[k]=n+1;}
  public int Closed{get{return All-By[RefusalFunnel.Running];}}
  // The part of the finished cases about which something was measured until the end or until the liquidity ended.
  public double? Covered{get{return Closed==0?(double?)null:100.0*(By[RefusalFunnel.Full]+By[RefusalFunnel.Dry])/Closed;}}
  public const string Header="regras,horas,rejeitados,em_andamento,completos,em_parte,perderam_liquidez,sem_cotacao,interrompidos,sem_acompanhamento,cobertura_pct,fora_da_amostra,ficaram_sem_vaga,elegiveis_ao_sorteio,sorteados,sem_acompanhamento_vistos,sem_acompanhamento_alta_50pct,sem_acompanhamento_sem_liquidez";
  public object[] Cells(){return new object[]{RefusalFunnel.Version,RefusalFunnel.Hours,All,By[RefusalFunnel.Running],By[RefusalFunnel.Full],By[RefusalFunnel.Partial],By[RefusalFunnel.Dry],By[RefusalFunnel.NoQuote],By[RefusalFunnel.Cut],By[RefusalFunnel.Never],Covered.HasValue?(double?)Math.Round(Covered.Value,1):null,Outside,NoPlace,Eligible,Drawn,Seen,SeenRise,SeenDry};}
 }
 public partial class MainForm {
  readonly Dictionary<string,RefusalCase> cases=new Dictionary<string,RefusalCase>(StringComparer.OrdinalIgnoreCase),caseIds=new Dictionary<string,RefusalCase>(StringComparer.Ordinal);readonly HashSet<string> casesDirty=new HashSet<string>(StringComparer.Ordinal);
  DateTime casesStep,casesSaved,casesTold;bool casesReady;int casesFailed;
  // The cases of the last day, for the other studies. They are the objects of the program: read them in the thread of the window.
  internal IEnumerable<RefusalCase> RefusalCases(DateTime since){return caseIds.Values.Where(c=>c.First>=since);}
  string CaseFile(DateTime day){return Path.Combine(StudyFolder("acesso"),"rejeitados-"+day.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".ndjson");}
  void FunnelStart(){
   casesTold=casesSaved=DateTime.UtcNow;int bad=0;
   try{foreach(var day in new[]{-1,0})foreach(var line in CaseLines(CaseFile(DateTime.UtcNow.Date.AddDays(day)))){RefusalCase c=null;try{c=js.Deserialize<RefusalCase>(line);}catch{}if(c==null||c.Id==null||!PublicApi.IsAddress(c.CA)||c.Outcome==null||!RefusalFunnel.Outcomes.Contains(c.Outcome)||c.First>DateTime.UtcNow.AddMinutes(5)){bad++;continue;}c.Gaps=c.Gaps??new Dictionary<string,string>();c.First=DiagnosticsLog.Utc(c.First);c.Last=DiagnosticsLog.Utc(c.Last);KeepCase(c);}}catch(Exception e){AccessNote("cobertura anterior não pôde ser lida: "+e.GetType().Name);}
   if(bad>0)AccessNote(bad+" linhas danificadas da cobertura foram ignoradas");casesReady=true;
  }
  static IEnumerable<string> CaseLines(string path){if(!File.Exists(path))return new string[0];using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){if(s.Length>RefusalFunnel.FileBytes)s.Seek(-RefusalFunnel.FileBytes,SeekOrigin.End);using(var r=new StreamReader(s,Encoding.UTF8)){if(s.Position>0)r.ReadLine();return r.ReadToEnd().Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Where(l=>l.Trim().Length>0).ToArray();}}}
  void KeepCase(RefusalCase c){caseIds[c.Id]=c;RefusalCase old;if(!cases.TryGetValue(c.Key,out old)||old.First<=c.First)cases[c.Key]=c;}
  // ---- Told by the study of the refusals. None of these steps asks anything or changes what the study does.
  RefusalCase CaseOf(Token t,string reason){
   var now=DateTime.UtcNow;string key=ObservationResearch.Key(t);RefusalCase c;if(cases.TryGetValue(key,out c)&&now>=c.First&&now-c.First<TimeSpan.FromHours(RefusalFunnel.Hours))return c;
   if(caseIds.Count>=RefusalFunnel.Most)foreach(var x in caseIds.Values.Where(x=>!x.Open).OrderBy(x=>x.First).Take(RefusalFunnel.Most/10).ToArray())ForgetCase(x);if(caseIds.Count>=RefusalFunnel.Most)return null;
   c=new RefusalCase{Id=Guid.NewGuid().ToString("N").Substring(0,12),CA=t.Address,Pair=t.Pair,Dex=t.Dex,Reason=reason,Filter=Rejections.Filter(reason),Build=BuildNumber,Stage=RefusalFunnel.StageNone,Outcome=RefusalFunnel.Running,First=now,Price=t.Price,Liquidity=t.Liquidity,Score=t.Opportunity,Age=t.Age,Outside="?"};KeepCase(c);return c;
  }
  void ForgetCase(RefusalCase c){caseIds.Remove(c.Id);RefusalCase now;if(cases.TryGetValue(c.Key,out now)&&now==c)cases.Remove(c.Key);casesDirty.Remove(c.Id);}
  void FunnelRefused(Token t,string reason,string outside){
   if(!casesReady||t==null||string.IsNullOrEmpty(t.Pair)||!PublicApi.IsAddress(t.Address))return;var c=CaseOf(t,reason);if(c==null)return;bool first=c.Refusals==0;c.Refusals++;c.Last=DateTime.UtcNow;if(c.Outside!=null&&c.Outside!=outside){c.Outside=outside;casesDirty.Add(c.Id);}else Later(c,c.Last);
   // Only the first refusal of the day may enter the draw. Later the choice would depend on what the token did after it.
   if(!first||outside==null)return;c.Eligible=PoolIdentity.Executable(t)&&ObservationResearch.MarketQuote(t)&&Fresh(t)&&t.Liquidity>0;if(!c.Eligible||!Studies.On(Studies.Coverage)||!RefusalFunnel.Draw(c.Key,c.First))return;c.Drawn=FollowDrawn(t,reason);if(c.Drawn)RefusalFunnel.Follow(c,RefusalFunnel.StageDrawn);
  }
  // What only grows, like the count of refusals, is written every half hour and when the program closes.
  void Later(RefusalCase c,DateTime now){if(now-c.Saved>=TimeSpan.FromMinutes(30))casesDirty.Add(c.Id);}
  void FunnelNoPlace(Token t){RefusalCase c;if(cases.TryGetValue(ObservationResearch.Key(t),out c)&&!c.NoPlace){c.NoPlace=true;casesDirty.Add(c.Id);}}
  RefusalCase CaseOf(ShadowStudy a){RefusalCase c;return cases.TryGetValue(ObservationResearch.Key(a.Address,a.Pair,a.Dex),out c)&&a.Started>=c.First.AddMinutes(-1)&&a.Started<=c.First.AddHours(RefusalFunnel.Hours)?c:null;}
  void FunnelBegan(ShadowStudy a,bool light){var c=CaseOf(a);if(c==null)return;if(c.Outcome==RefusalFunnel.Never){c.Outcome=RefusalFunnel.Running;c.Why=null;c.Closed=DateTime.MinValue;}RefusalFunnel.Follow(c,!light?RefusalFunnel.StageFull:a.Experiment==RefusalFunnel.DrawExperiment?RefusalFunnel.StageDrawn:RefusalFunnel.StageLight);casesDirty.Add(c.Id);}
  // Why the reading that was expected now did not come. The last reason of each window stays.
  void FunnelGap(ShadowStudy a,string why,DateTime now,bool only=false){RefusalCase c=null;foreach(var k in RefusalFunnel.Due(a,now)){if(c==null&&(c=CaseOf(a))==null)return;string old;if(c.Gaps.TryGetValue(k,out old)&&(only||old==why))continue;c.Gaps[k]=why;casesDirty.Add(c.Id);}}
  void FunnelRead(ShadowStudy a,Token quote,bool refused,bool answered,DateTime now){
   if(quote!=null)return;bool asked=a.Trace!=null&&a.Trace.Light||a.LastAttempt==shadowPass&&shadowPass!=DateTime.MinValue;
   FunnelGap(a,refused?"a cotação recebida era antiga, congelada ou de ordem incerta":answered?"a fonte respondeu sem este par":asked?"a fonte falhou":shadowRoom<30&&shadowWhy!=null?"cedeu a vez: "+shadowWhy:"esperou a vez na fila",now,!asked&&!answered&&!refused&&shadowRoom>=30);
  }
  void FunnelDone(ShadowStudy a,DateTime now){var c=CaseOf(a);if(c!=null&&RefusalFunnel.Finish(c,a,now))CloseCase(c);}
  void CloseCase(RefusalCase c){casesDirty.Add(c.Id);DiagnosticsLog.Write("shadow_casos",RefusalFunnel.CaseHeader,RefusalFunnel.Cells(c));}
  void PassingQuote(HeardQuote q,DateTime now){RefusalCase c;if(QuoteLedger.Refused(q.T)||q.T.Frozen||!cases.TryGetValue(ObservationResearch.Key(q.T),out c))return;bool dry=c.SeenDry;RefusalFunnel.Pass(c,q.Price,q.Liquidity,q.At);if(c.SeenDry!=dry)casesDirty.Add(c.Id);else if(c.Seen>0)Later(c,now);}

  // ---- Experimental requests give way to the positions and come back little by little: nothing while there is trouble, then 10, 20 and 30 contracts in each turn.
  internal int shadowRoom=30;string shadowWhy;DateTime shadowTrouble,shadowPass;
  internal int ShadowRoom(DateTime now){
   bool held=books.Values.Any(b=>b.Positions.Count>0)||queues.Count>0;string why=PublicApi.DexPaused(now)?"a fonte limitou o programa":held&&monitorFailures>0?"o monitor de posições falhou na última leitura":null;
   if(why!=null){if(shadowRoom>0||shadowWhy!=why)DiagnosticsLog.Write("shadow_ritmo","contratos_por_vez,motivo",0,why);shadowWhy=why;shadowTrouble=now;return shadowRoom=0;}if(shadowRoom>=30)return 30;
   int room=now<shadowTrouble?30:Math.Min(30,10+10*(int)((now-shadowTrouble).TotalMinutes/2));if(room!=shadowRoom){DiagnosticsLog.Write("shadow_ritmo","contratos_por_vez,motivo",room,"volta gradual");shadowRoom=room;if(room>=30)shadowWhy=null;}return room;
  }

  void FunnelTick(DateTime now){
   if(!casesReady||now>=casesStep&&now-casesStep<TimeSpan.FromSeconds(10))return;casesStep=now;var end=TimeSpan.FromMinutes(RefusalFunnel.Minutes);
   var late=caseIds.Values.Where(c=>c.Open&&now-c.First>end).ToArray();
   if(late.Length>0){
    var live=new HashSet<string>(shadows.Concat(census).Where(a=>!a.Complete).Select(a=>ObservationResearch.Key(a.Address,a.Pair,a.Dex)),StringComparer.OrdinalIgnoreCase);
    foreach(var c in late){if(live.Contains(c.Key))continue;c.Closed=now;if(c.Stage==RefusalFunnel.StageNone){c.Outcome=RefusalFunnel.Never;c.Why=c.Outside??(c.NoPlace?"sem vaga nos estudos":"dentro da amostra, sem estudo iniciado");}else{c.Outcome=RefusalFunnel.Cut;c.Why="o programa ficou fechado ou o estudo se perdeu";}CloseCase(c);}
   }
   foreach(var c in caseIds.Values.Where(c=>!c.Open&&now-c.First>TimeSpan.FromHours(2*RefusalFunnel.Hours)).ToArray())ForgetCase(c);
   if(now-casesSaved>=TimeSpan.FromMinutes(1)||now<casesSaved)SaveCases(now);if(now-casesTold>=TimeSpan.FromMinutes(5)||now<casesTold){casesTold=now;if(caseIds.Count>0)DiagnosticsLog.Write("shadow_funil",FunnelSummary.Header,FunnelNow(now).Cells());}
  }
  internal FunnelSummary FunnelNow(DateTime now){return FunnelSummary.Of(RefusalCases(now.AddHours(-RefusalFunnel.Hours)));}
  // One line for each change. When the file is read again, the last line of a case is the one that counts.
  internal void SaveCases(DateTime now){
   casesSaved=now;if(casesDirty.Count==0||storageFault)return;var lines=new StringBuilder();foreach(var id in casesDirty){RefusalCase c;if(caseIds.TryGetValue(id,out c)){c.Saved=now;lines.Append(js.Serialize(c)).Append('\n');}}
   try{var path=CaseFile(now.Date);bool born=!File.Exists(path);if(!born&&new FileInfo(path).Length+lines.Length>RefusalFunnel.FileBytes)Atomic(path,string.Concat(caseIds.Values.Select(c=>js.Serialize(c)+"\n")));else File.AppendAllText(path,lines.ToString(),new UTF8Encoding(false));casesDirty.Clear();if(born)TrimCases();}catch(Exception e){if(casesFailed++==0)AccessNote("cobertura não pôde ser gravada, nova tentativa em um minuto: "+e.GetType().Name);}
  }
  void TrimCases(){long all=0;int n=0;foreach(var f in Directory.GetFiles(StudyFolder("acesso"),"rejeitados-*.ndjson").OrderByDescending(x=>x,StringComparer.Ordinal)){all+=new FileInfo(f).Length;if(++n>1&&(n>RefusalFunnel.KeepDays||all>RefusalFunnel.KeepBytes))File.Delete(f);}}
  void FunnelClose(){if(!casesReady)return;foreach(var c in caseIds.Values)if(c.Last>c.Saved)casesDirty.Add(c.Id);SaveCases(DateTime.UtcNow);}
  void FunnelExport(string stage){
   using(var w=new StreamWriter(Path.Combine(stage,"rejeitados_casos.csv"),false,new UTF8Encoding(true))){w.WriteLine(RefusalFunnel.CaseHeader);foreach(var c in caseIds.Values.OrderBy(c=>c.First))w.WriteLine(string.Join(",",RefusalFunnel.Cells(c).Select(DiagnosticsLog.Cell)));}
   using(var w=new StreamWriter(Path.Combine(stage,"rejeitados_cobertura.csv"),false,new UTF8Encoding(true))){w.WriteLine(FunnelSummary.Header);w.WriteLine(string.Join(",",FunnelNow(DateTime.UtcNow).Cells().Select(DiagnosticsLog.Cell)));}
  }
  void FunnelReport(List<StudyReport> to){
   var s=FunnelNow(DateTime.UtcNow);var pt=CultureInfo.GetCultureInfo("pt-BR");var b=new StringBuilder("Pools rejeitados nas últimas 24 horas: "+s.All+". Cada pool conta uma vez por dia.\r\n\r\n");foreach(var o in RefusalFunnel.Outcomes)b.Append("  "+char.ToUpper(o[0],pt)+o.Substring(1)+": "+s.By[o]+"\r\n");
   b.Append("\r\nCobertura até o fim, ou até a liquidez acabar: "+(s.Covered.HasValue?s.Covered.Value.ToString("0",pt)+"% dos "+s.Closed+" encerrados":"nenhum caso encerrado ainda")+".\r\nFicaram sem vaga ao menos uma vez: "+s.NoPlace+".\r\n");
   if(s.Never.Count>0){b.Append("\r\nPor que não foram acompanhados:\r\n");foreach(var x in s.Never.OrderByDescending(x=>x.Value))b.Append("  "+x.Value+": "+x.Key+"\r\n");b.Append("  Destes, "+s.Seen+" ainda apareceram em cotações de outras consultas: "+s.SeenRise+" subiram 50% ou mais e "+s.SeenDry+" ficaram sem liquidez. É um mínimo, porque o programa deixa de ver o token que sai do radar.\r\n");}
   if(s.Gaps.Count>0){b.Append("\r\nMedidas que faltaram nos acompanhados:\r\n");foreach(var x in s.Gaps.OrderByDescending(x=>x.Value))b.Append("  "+x.Value+": "+x.Key+"\r\n");}
   b.Append("\r\n"+(Studies.On(Studies.Coverage)?"A cobertura ampliada está ligada: "+RefusalFunnel.DrawPercent+"% dos rejeitados fora da amostra são sorteados. "+s.Drawn+" de "+s.Eligible+" elegíveis hoje. O sorteio usa só o endereço do pool, e não o que o preço fez.":"A cobertura ampliada está desligada: nenhuma consulta a mais.")+" Alta depois da rejeição não é lucro perdido.");
   to.Add(new StudyReport{Front="C",Title="Cobertura dos rejeitados",Text=b.ToString()});
  }
 }
}
