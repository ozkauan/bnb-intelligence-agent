using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 // Social observation inside the program: receives, records, evaluates and follows prices. It writes to its own files and logs only.
 public partial class MainForm {
  const int SocialStudyLimit=30,SocialPerNarrative=3;
  readonly object socialLock=new object();SocialMemory socialMemory=new SocialMemory();SocialJournal socialJournal;J7Client j7;readonly Timer socialTimer=new Timer();
  SocialReport socialNow;List<SocialStudy> socialStudies=new List<SocialStudy>();bool socialReady,socialBusy,socialStudiesFault;DateTime socialEvaluated,socialStarted=DateTime.UtcNow;string socialIssue;
  readonly Dictionary<string,int> socialUnknown=new Dictionary<string,int>(StringComparer.Ordinal);readonly HashSet<string> socialHeadlines=new HashSet<string>(StringComparer.Ordinal);
  readonly Dictionary<string,string> socialStages=new Dictionary<string,string>(StringComparer.Ordinal),socialTokens=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  string SocialStudyFile(){return Path.Combine(folder,"social-estudos.json");}

  protected override void OnLoad(EventArgs e){base.OnLoad(e);StartSocial();}
  void StartSocial(){
   if(socialJournal!=null)return;socialJournal=new SocialJournal(Path.Combine(folder,"social"));j7=new J7Client(SocialArrived,SocialOnline);
   try{var saved=Recover(SocialStudyFile(),"Estudos sociais",text=>{var list=js.Deserialize<List<SocialStudy>>(text);if(list==null||list.Any(s=>s==null||s.Study==null||!PublicApi.IsAddress(s.Study.Address)||!(s.Study.Entry>0)))throw new Exception("Estudos sociais inválidos");return list;});if(saved!=null)socialStudies=saved;}
   catch(Exception){socialStudiesFault=true;Log("Estudos sociais ilegíveis. O arquivo foi preservado e novos estudos ficam suspensos.");}
   FormClosing+=delegate{socialTimer.Stop();j7.Dispose();SaveSocialStudies();EndCoverage();};Disposed+=delegate{socialTimer.Dispose();j7.Dispose();};
   socialTimer.Interval=15000;socialTimer.Tick+=async delegate{await SocialTick();};socialTimer.Start();var ignored=LoadSocial();
  }
  async Task LoadSocial(){
   try{var now=DateTime.UtcNow;var memory=await Task.Run(()=>{var items=socialJournal.Read(now-SocialMemory.Keep,now);var m=SocialMemory.AsOf(items,now);
     // The program may have been killed while connected. What came after the last item is unknown.
     foreach(var open in m.Links.GroupBy(l=>l.Source).Select(g=>g.Last()).Where(l=>l.Online).ToArray()){var off=new SocialItem{Kind="link",Source=open.Source,Online=false,Received=items.Max(i=>i.Received).AddMilliseconds(1)};m.Apply(off);socialJournal.Add(new[]{off});}return m;});
    if(closing)return;lock(socialLock)socialMemory=memory;socialReady=true;if(socialJournal.Damaged>0)Log("Registro social: "+socialJournal.Damaged+" linhas danificadas foram ignoradas.");
   }catch(Exception e){socialIssue="Histórico social indisponível: "+e.GetType().Name;socialReady=true;Log(socialIssue);}
  }
  // The two below run outside the window's thread.
  void SocialArrived(string name,object body,DateTime now){bool known;var items=J7Feed.Read(name,body,now,out known);if(!known)lock(socialLock){int n;string key=name.Length>40?name.Substring(0,40):name;if(socialUnknown.ContainsKey(key)||socialUnknown.Count<50){socialUnknown.TryGetValue(key,out n);socialUnknown[key]=n+1;}}Receive(items);}
  void SocialOnline(bool on,DateTime when){
   var link=new SocialItem{Kind="link",Source=J7Feed.Source,Online=on,Received=when};
   lock(socialLock)if(Receive(new[]{link})>0)WriteCoverage(DateTime.MinValue,null,when,on?"Fonte conectada, falta completar 60 min":"Fonte fora");
  }
  int Receive(IEnumerable<SocialItem> items){lock(socialLock){var fresh=items.Where(socialMemory.Apply).ToList();socialJournal.Add(fresh);return fresh.Count;}}
  // Headlines have no date in the current reader, so only the arrival is known.
  void ReceiveHeadlines(){
   var now=DateTime.UtcNow;var items=new List<SocialItem>();foreach(var h in newsHeadlines)if(socialHeadlines.Add(h))items.Add(new SocialItem{Source="RSS",Id=SocialText.Print(h),Platform="Notícias",Type="TWEET",Handle="cointelegraph",Name="Cointelegraph",Text=h,Received=now});
   if(items.Count>0)Receive(items);if(socialHeadlines.Count>2000)socialHeadlines.Clear();
  }

  async Task SocialTick(){
   if(!socialReady||socialBusy||closing)return;socialBusy=true;
   try{
    ReceiveHeadlines();await AdvanceSocial();if(closing)return;
    if(DateTime.UtcNow-socialEvaluated>=TimeSpan.FromSeconds(30)){
     await EvaluateSocial(DateTime.UtcNow);if(closing)return;socialEvaluated=DateTime.UtcNow;
    }
    socialIssue=null;
   }catch(Exception e){socialIssue="Avaliação social falhou: "+e.GetType().Name;lock(socialLock)WriteCoverage(DateTime.MinValue,null,j7.LastMessage,"Avaliacao falhou");}
   finally{socialBusy=false;}
   if(!closing)RenderSocial();
  }

  async Task EvaluateSocial(DateTime now){
   var market=tokens.Values.Where(t=>t.ManualSource==null).Select(t=>SocialToken.Of(t,now)).ToList();
   var report=await Task.Run(()=>{SocialMemory copy;lock(socialLock){socialMemory.Trim(now);copy=socialMemory.Snapshot();}return SocialEngine.Evaluate(copy,market,now);});
   if(closing)return;socialNow=report;bool complete=RecordSocial(report,market);if(RecordCoverage(report,complete))StartSocialStudies(report);
  }

  // The record of coverage tells "nothing happened" from "nobody was looking". One line after each evaluation, and one at each change of the source.
  // "Coberta" is written after the token lines of the same evaluation, so a reader that finds it already has them.
  // A period is covered from one "Coberta" line to the next one. Without a new line the coverage ends: the program may have been killed.
  public const string Covered="Coberta",Uncovered="Sem cobertura";long socialDropped;
  bool RecordCoverage(SocialReport r,bool complete){lock(socialLock){
   // The source is asked again here: it may have dropped while the evaluation was running.
   var now=DiagnosticsLog.Now();var since=socialMemory.Since(J7Feed.Source);string why=since==null?"Fonte fora":j7.Silent(DateTime.UtcNow)?"Fonte sem sinal de vida":r.Gap||socialMemory.Gap(r.Time.AddMinutes(-60),now,J7Feed.Source)?"Fonte conectada, falta completar 60 min":!complete?"Registro de tokens incompleto":null;
   WriteCoverage(r.Time,why==null?since:null,j7.LastMessage,why??"Avaliacao concluida");return why==null;
  }}
  static void WriteCoverage(DateTime evaluated,DateTime? since,DateTime sign,string why){
   DiagnosticsLog.Write("social_coverage","avaliado_utc,versao,estado,coberto_desde_utc,fonte_ate_utc,motivo",evaluated,SocialEngine.Version,since.HasValue?Covered:Uncovered,since,sign,why);
  }
  void EndCoverage(){lock(socialLock)WriteCoverage(DateTime.MinValue,null,j7.LastMessage,"Programa fechado");DiagnosticsLog.Flush();}

  // One line per change. avaliado_utc is the time of the data used; data_utc, the first column, is when the program knew the result.
  // No text of posts and no handles go to the diagnostic. False when some line was not accepted.
  bool RecordSocial(SocialReport r,List<SocialToken> market){
   // Lines lost by the disk are written again: without them the last line of a token would be an old one.
   long lost=DiagnosticsLog.Dropped;if(lost!=socialDropped){socialDropped=lost;socialStages.Clear();foreach(var k in socialTokens.Keys.ToArray())socialTokens[k]="?";}bool complete=true;
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var n in r.Narratives){
    string state=n.Stage+"|"+n.Quality,old;if(n.Authors>=SocialEngine.MinAuthors&&(!socialStages.TryGetValue(n.Id,out old)||old!=state)){socialStages[n.Id]=state;
     DiagnosticsLog.Write("social_narratives","avaliado_utc,versao,narrativa,estagio,qualidade,autores_15m,autores_15m_anterior,autores_60m,pico_60m,mencoes,amplificacoes,suspeitas,tokens,lacuna",r.Time,SocialEngine.Version,n.Id,n.Stage,n.Quality,n.A15,n.B15,n.A60,n.Peak60,n.Mentions,n.Amplifications,n.Suspects,n.Tokens.Count,n.Gap);}
    // A token may fit several subjects. The first in the list is the most active one.
    foreach(var l in n.Tokens){if(!seen.Add(l.Address))continue;string link=n.Id+"|"+state+"|"+l.Evidence+"|"+l.Role+"|"+n.Gap;if(socialTokens.TryGetValue(l.Address,out old)&&old==link)continue;if(WriteSocialToken(r.Time,l.Address,n,l,null))socialTokens[l.Address]=link;else complete=false;}}
   // The absence of a subject is also a result, but only while the source delivers. During a gap nothing is said about it.
   var here=new HashSet<string>(market.Select(t=>t.Address),StringComparer.OrdinalIgnoreCase);string last;
   if(!r.Gap)foreach(var ca in here)if(!seen.Contains(ca)&&!(socialTokens.TryGetValue(ca,out last)&&last=="")){if(WriteSocialToken(r.Time,ca,null,null,"Sem vinculo"))socialTokens[ca]="";else complete=false;}
   foreach(var ca in socialTokens.Keys.Where(k=>!seen.Contains(k)&&!here.Contains(k)).ToArray()){if(WriteSocialToken(r.Time,ca,null,null,"Fora da avaliacao"))socialTokens.Remove(ca);else complete=false;}
   if(socialStages.Count>5000)socialStages.Clear();return complete&&DiagnosticsLog.Dropped==lost;
  }
  static bool WriteSocialToken(DateTime time,string ca,Narrative n,TokenLink l,string none){
   return DiagnosticsLog.Write("social_tokens","avaliado_utc,ca,versao,narrativa,estagio,qualidade,evidencia,contrato_citado,papel,autores_15m,autores_60m,lacuna",time,ca,SocialEngine.Version,n==null?"":n.Id,n==null?none:n.Stage,n==null?"":n.Quality,l==null?"":l.Evidence,l==null?(object)null:l.Cited,l==null?"":l.Role,n==null?(object)null:n.A15,n==null?(object)null:n.A60,n==null?(object)null:n.Gap);
  }

  bool SocialQuote(Token t){return ObservationResearch.MarketQuote(t)&&PoolIdentity.Executable(t)&&!t.Frozen&&!QuoteLedger.Refused(t)&&DateTime.UtcNow-t.Seen<=TimeSpan.FromSeconds(60);}
  ShadowStudy NewSocialStudy(Token t,string reason){return ShadowStudy.Start("Social",t,reason,SocialEngine.Version,(double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value,DateTime.UtcNow);}
  void StartSocialStudies(SocialReport r){
   if(socialStudiesFault||storageFault||r.Gap)return;var now=DateTime.UtcNow;bool changed=false;var related=new HashSet<string>(r.Narratives.SelectMany(n=>n.Tokens).Select(l=>l.Address),StringComparer.OrdinalIgnoreCase);
   foreach(var n in r.Narratives.Where(n=>n.Stage!=SocialEngine.Small&&n.Stage!=SocialEngine.Blind)){int used=0;
    foreach(var l in n.Tokens.Where(l=>l.Token!=null)){
     if(used>=SocialPerNarrative||socialStudies.Count(s=>!s.Control&&!s.Study.Complete)>=SocialStudyLimit)break;Token t;if(!tokens.TryGetValue(l.Address,out t)||!SocialQuote(t))continue;used++;
     if(socialStudies.Any(s=>!s.Control&&string.Equals(s.Study.Address,t.Address,StringComparison.OrdinalIgnoreCase)&&(s.Narrative==n.Id&&now-s.Started<TimeSpan.FromHours(24)||!s.Study.Complete)))continue;
     var study=new SocialStudy{Narrative=n.Id,Name=n.Name,Stage=n.Stage,Quality=n.Quality,Evidence=l.Cited?"Contrato citado":"Nome igual",Role=l.Role,FirstHandle=n.FirstHandle,Version=SocialEngine.Version,Authors=n.Authors,Mentions=n.Mentions,Started=now,Study=NewSocialStudy(t,"Narrativa social")};socialStudies.Add(study);changed=true;WriteSocialStudy(study,"Inicio");
     var other=tokens.Values.Where(x=>!related.Contains(x.Address)&&SocialQuote(x)&&x.MC>0&&t.MC>0&&!socialStudies.Any(s=>!s.Study.Complete&&string.Equals(s.Study.Address,x.Address,StringComparison.OrdinalIgnoreCase))).OrderBy(x=>Math.Abs(Math.Log(x.MC.Value/t.MC.Value))).ThenBy(x=>x.Address,StringComparer.Ordinal).FirstOrDefault();
     // A control of a very different size would compare two different markets.
     if(other!=null&&Math.Abs(Math.Log(other.MC.Value/t.MC.Value))<=Math.Log(3)){var c=new SocialStudy{ControlOf=study.Study.Id,Name="Controle",Version=SocialEngine.Version,Started=now,Study=NewSocialStudy(other,"Controle sem narrativa")};socialStudies.Add(c);WriteSocialStudy(c,"Inicio");}
    }}
   if(changed)SaveSocialStudies();
  }
  async Task AdvanceSocial(){
   // Only the contracts whose turn came are asked, and only their studies are touched. Every study of an asked contract receives the same answer, even one that
   // was not due yet. A study created while the answer was on the way is not in the list and waits for its own turn.
   var active=socialStudies.Where(s=>!s.Study.Complete).ToList();var start=DateTime.UtcNow;
   var ids=active.Where(s=>start-s.Study.LastAttempt>=TimeSpan.FromSeconds(30)).Select(s=>s.Study.Address).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();if(ids.Length==0)return;
   var due=new HashSet<string>(ids,StringComparer.OrdinalIgnoreCase);var asked=active.Where(s=>due.Contains(s.Study.Address)).ToList();foreach(var s in asked)s.Study.LastAttempt=start;
   var batch=await Task.Run(()=>PublicApi.FetchQuoteBatch(ids));if(closing)return;
   // An old copy, a quote of uncertain order or a frozen source is not a result. The window waits for the next one.
   var useful=batch.Rows.Where(t=>Measurable(t,"Estudo social")).ToList();var exact=useful.Where(ObservationResearch.MarketQuote).GroupBy(ObservationResearch.Key).ToDictionary(g=>g.Key,g=>g.OrderByDescending(t=>t.Seen).First());bool done=false;var now=DateTime.UtcNow;
   foreach(var s in asked){
    if(s.Study.Complete)continue; // another round finished it while this answer was on the way
    // No answer is not the same as an answer without the pool. Without a quote only the end of the time of a window can close it, and the record says how many times the source failed.
    if(batch.Failed.Contains(s.Study.Address))s.Unanswered++;
    Token t;exact.TryGetValue(ObservationResearch.Key(s.Study.Address,s.Study.Pair,s.Study.Dex),out t);s.Study.Apply(t,now);if(s.Study.Complete){done=true;WriteSocialStudy(s,"Concluido");}}
   if(done||now-socialSaved>TimeSpan.FromMinutes(2))SaveSocialStudies();
  }
  static void WriteSocialStudy(SocialStudy s,string what){
   var a=s.Study;Func<Dictionary<string,double?>,string,object> v=(d,k)=>{double? x;return d.TryGetValue(k,out x)?(object)x:null;};
   DiagnosticsLog.Write("social_studies","evento,id,controle_de,versao,narrativa,estagio,qualidade,evidencia,papel,autores,mencoes,ca,par,dex,inicio_utc,preco_inicial,bruto_30m,liquido_30m,bruto_120m,liquido_120m,lacunas,consultas_sem_resposta",what,a.Id,s.ControlOf,s.Version,s.Narrative,s.Stage,s.Quality,s.Evidence,s.Role,s.Authors,s.Mentions,a.Address,a.Pair,a.Dex,s.Started,a.Entry,v(a.Raw,"30"),v(a.Net,"30"),v(a.Raw,"120"),v(a.Net,"120"),a.Gap,s.Unanswered);
  }
  DateTime socialSaved;
  void SaveSocialStudies(){
   if(socialStudiesFault||socialJournal==null||socialStudies.Count==0)return;if(socialStudies.Count>4000)socialStudies=socialStudies.Where(s=>!s.Study.Complete).Concat(socialStudies.Where(s=>s.Study.Complete).OrderByDescending(s=>s.Started).Take(3000)).OrderBy(s=>s.Started).ToList();
   try{Atomic(SocialStudyFile(),js.Serialize(socialStudies));socialSaved=DateTime.UtcNow;}catch(Exception e){socialIssue="Estudos sociais não gravados: "+e.GetType().Name;}
  }
 }
}
