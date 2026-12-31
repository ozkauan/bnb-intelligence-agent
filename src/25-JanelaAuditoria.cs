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
 public partial class MainForm {
  async Task AuditCandidates(){
   var now=DateTime.UtcNow;PruneAttempts(auditAttempts,now);PruneAttempts(deepAttempts,now);PruneAttempts(alternativeAttempts,now);PruneAttempts(holderAttempts,now);PruneAttempts(permissionAttempts,now);PruneAttempts(quoteAttempts,now);
   var candidates=tokens.Values.Where(t=>Fresh(t)&&(Held(t.Address)||queues.Values.Any(q=>q.Address==t.Address)||watches.Values.Any(q=>q.Address==t.Address)||AnyProfileMarket(t))).ToArray();
   lastAuditEligible=candidates.Length;lastAuditOk=lastAuditFailures=lastDeepCount=lastAltCount=lastAltOk=0;
   var permit=candidates.Where(t=>PoolIdentity.Executable(t)&&t.RecentSecurity&&NeedsRpc(t)&&(SecurityGate(t)==null||PaperProfile.Missing(t).Length>0)&&CanAttempt(permissionAttempts,t.Address,now,SecurityGate(t)==null?30:180))
    .OrderByDescending(t=>queues.Values.Any(q=>q.Address==t.Address)||watches.Values.Any(q=>q.Address==t.Address)).ThenByDescending(t=>SecurityGate(t)==null).ThenByDescending(t=>ChartGate(t)==null&&BscGate(t)==null).ThenBy(t=>permissionAttempts.ContainsKey(t.Address)?permissionAttempts[t.Address]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(3).Select(t=>t.Copy()).ToArray();
   foreach(var t in permit)permissionAttempts[t.Address]=now;
   var permissionTask=Task.WhenAll(permit.Select(t=>Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.AuditPermissions(t)))));
   var security=candidates.Where(t=>!t.RecentSecurity&&CanAttempt(auditAttempts,t.Address,now,120))
    .OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>queues.Values.Any(q=>q.Address==t.Address)||watches.Values.Any(q=>q.Address==t.Address)).ThenByDescending(t=>t.FreshChart&&t.RecentChain).ThenBy(t=>auditAttempts.ContainsKey(t.Address)?auditAttempts[t.Address]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(6).Select(t=>t.Copy()).ToArray();
   SetScanPhase("GoPlus: "+security.Length+" contratos");
   for(int at=0;at<security.Length;at+=3){
    var jobs=security.Skip(at).Take(3).ToArray();foreach(var t in jobs)auditAttempts[t.Address]=DateTime.UtcNow;
    var result=await Task.WhenAll(jobs.Select(t=>Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.AuditSecurity(t)))));if(closing)return;
    foreach(var t in result){ApplyAudit(t);if(t.RecentSecurity)lastAuditOk++;else{lastAuditFailures++;Log("GoPlus falhou "+t.Symbol+": "+(t.SecurityIssue??"ND"));}}
   }
   now=DateTime.UtcNow;
   var shortlist=tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&PoolIdentity.Executable(t)).ToArray();
   var deep=shortlist.Where(t=>(SecurityGate(t)==null||HolderCandidateReady(t))&&(!t.RecentChain||!t.CreatorRecipients.HasValue||!t.FreshChart||t.CandleCount<12||!t.FreshMigration)&&CanAttempt(deepAttempts,EvidenceKey(t),now,SecurityGate(t)==null?35:100))
    .OrderByDescending(t=>SecurityGate(t)==null).ThenByDescending(t=>watches.Values.Any(q=>q.Address==t.Address)).ThenBy(t=>deepAttempts.ContainsKey(EvidenceKey(t))?deepAttempts[EvidenceKey(t)]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(2).Select(t=>t.Copy()).ToArray();
   foreach(var t in deep)deepAttempts[EvidenceKey(t)]=now;lastDeepCount=deep.Length;
   var deepTask=Task.WhenAll(deep.Select(t=>{bool priority=SecurityGate(t)==null;return Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.AuditDeep(t,priority)));}));
   var alt=tokens.Values.Where(t=>Fresh(t)&&PoolIdentity.Executable(t)&&(Held(t.Address)||AnyProfileMarket(t))&&PublicApi.HoneyReady(false)&&t.NeedsAlternative&&CanAttempt(alternativeAttempts,t.Address,now,120)).OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>t.Opportunity).Take(3).Select(t=>t.Copy()).ToArray();
   lastAltCount=alt.Length;if(alt.Length>0){foreach(var t in alt)alternativeAttempts[t.Address]=DateTime.UtcNow;var alternatives=await Task.WhenAll(alt.Select(t=>Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.AuditAlternative(t)))));if(closing)return;foreach(var t in alternatives){ApplyAudit(t);if(t.RecentAlt)lastAltOk++;}}
   now=DateTime.UtcNow;
   var holderJobs=tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&PublicApi.HoneyReady(true)&&HolderCandidateReady(t)&&(!t.EffectiveTop.HasValue||t.HolderVerified==null||!t.HolderVerified.Fresh(t))&&CanAttempt(holderAttempts,EvidenceKey(t),now,150)).OrderByDescending(t=>t.FreshChart&&t.RecentChain&&ChartGate(t)==null&&BscGate(t)==null).ThenByDescending(t=>!t.EffectiveTop.HasValue).ThenBy(t=>holderAttempts.ContainsKey(EvidenceKey(t))?holderAttempts[EvidenceKey(t)]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(1).Select(t=>t.Copy()).ToArray();
   if(holderJobs.Length>0){SetScanPhase("Holders: cruzando amostra e saldos RPC");foreach(var t in holderJobs)holderAttempts[EvidenceKey(t)]=DateTime.UtcNow;holderRunning=EvidenceKey(holderJobs[0]);RenderInspector();Token[] hr;try{hr=await Task.WhenAll(holderJobs.Select(t=>Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.VerifyHolders(t)))));}finally{holderRunning=null;}if(closing)return;foreach(var t in hr){var current=CurrentExact(t);if(current!=null&&MultiEvidence.AddressEquals(current.Creator,t.Creator)){current.CopyHolderAlt(t);DiagnosticsLog.Audit(current,"Holders RPC");Log("Holders "+t.Symbol+": "+t.HolderAltIssue);}}}
   // One balance per cycle, for a token whose GoPlus reading of the creator is above the limit or cannot be trusted: the holder check does not run for these.
   var doubt=tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&PoolIdentity.Executable(t)&&t.RecentSecurity&&PaperProfile.KnownGate(t)==null&&PublicApi.IsAddress(t.Creator)&&(t.Dev>(double)agentDev.Value||t.DevIssue!=null)&&CanAttempt(creatorAttempts,t.Address,now,240)).OrderByDescending(t=>t.Opportunity).Select(t=>t.Copy()).FirstOrDefault();PruneAttempts(creatorAttempts,now);
   if(doubt!=null){creatorAttempts[doubt.Address]=DateTime.UtcNow;var read=await Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.ReadCreator(doubt)));if(closing)return;Token current;if(read.Share.HasValue&&tokens.TryGetValue(doubt.Address,out current)&&MultiEvidence.AddressEquals(current.Creator,read.Creator))current.CreatorRead=read;}
   var details=await deepTask;if(closing)return;foreach(var t in details)ApplyResearch(t);
   var permissions=await permissionTask;if(closing)return;foreach(var t in permissions){Token current;if(tokens.TryGetValue(t.Address,out current)){current.Permission=PermissionProof.Newest(current.Permission,t.Permission);Log("Permissoes RPC "+t.Symbol+": "+t.Permission.Issue);}}
   // Independent exact-pool check is required on an actual auto-paper entry; candidates may be researched while pending.
   now=DateTime.UtcNow;var quoteJob=tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&SecurityGate(t)==null&&ChartGate(t)==null&&BscGate(t)==null&&SetupGate(t)==null&&MultiEvidence.QuoteGate(t)!=null&&CanAttempt(quoteAttempts,EvidenceKey(t),now,60)).OrderByDescending(t=>ChartGate(t)==null&&BscGate(t)==null).ThenBy(t=>quoteAttempts.ContainsKey(EvidenceKey(t))?quoteAttempts[EvidenceKey(t)]:DateTime.MinValue).ThenByDescending(t=>t.Opportunity).Take(1).Select(t=>t.Copy()).FirstOrDefault();
   if(quoteJob!=null){quoteAttempts[EvidenceKey(quoteJob)]=DateTime.UtcNow;SetScanPhase("Confirmando cotacao em fonte independente");var secondary=await Task.Run(()=>PublicApi.GeckoQuote(quoteJob));if(closing)return;var current=CurrentExact(quoteJob);var state=WatchRules.Cross(quoteJob,secondary);
    var proof=new PriceProof{Address=quoteJob.Address,Pair=quoteJob.Pair,Dex=quoteJob.Dex,State=state.StartsWith("ND:")?"ND":state,Seen=secondary.Seen,PrimarySeen=quoteJob.Seen,Primary=quoteJob.Price,Secondary=secondary.Price,PrimaryLiq=quoteJob.Liquidity,SecondaryLiq=secondary.Liquidity};if(current!=null)current.ConfirmedPrice=proof;
    DiagnosticsLog.Write("entry_quote_check","ca,par,dex,preco_primario,utc_primario,preco_secundario,utc_secundario,liq_primaria,liq_secundaria,resultado",quoteJob.Address,quoteJob.Pair,quoteJob.Dex,quoteJob.Price,quoteJob.Seen,secondary.Price,secondary.Seen,quoteJob.Liquidity,secondary.Liquidity,state);
   }
   var refresh=tokens.Values.Where(t=>(Held(t.Address)||queues.Values.Any(q=>q.Address==t.Address)||t.RecentSecurity&&SecurityGate(t)==null)&&DateTime.UtcNow-t.Seen>TimeSpan.FromSeconds(25)).OrderByDescending(t=>Held(t.Address)).ThenByDescending(t=>t.Opportunity).Take(15).ToArray();
   if(refresh.Length>0){SetScanPhase("Revalidando cotacoes apos auditorias");var batch=await Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.FetchQuoteBatch(refresh.Select(t=>t.Address))));if(closing)return;TrackQuotes(batch.Rows,"Revalidacao pos auditoria");
    foreach(var old in refresh){var exact=batch.Rows.Where(t=>string.Equals(t.Address,old.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(old.Pair,old.Dex,t)).OrderByDescending(t=>t.Seen).FirstOrDefault();if(exact!=null)Merge(exact);}
   }
  }
  readonly Dictionary<string,DateTime> creatorAttempts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  string FollowIssue(QuoteBatch batch,Observation o,HashSet<string> refused=null){
   if(batch==null||!batch.Requested.Contains(o.Address))return null;
   if(batch.Failed.Contains(o.Address))return "falha API DEX Screener";
   if(refused!=null&&refused.Contains(ObservationResearch.Key(o.Address,o.Pair,o.Dex)))return "cotacao recusada: antiga, congelada ou de ordem incerta";
   return "par original ausente, sem liquidez ou cotacao fora da janela";
  }
  async Task FollowObservations(){
   if(storageFault||closing||following)return;following=true;UpdateLiveUi();try{var now=DateTime.UtcNow;PruneAttempts(followAttempts,now);
   var pendingRows=books.Values.SelectMany(b=>b.Observations).Where(o=>ObservationResearch.Due(o,30,now)||ObservationResearch.Due(o,120,now)).ToArray();
   // One CA per request queue, shared by all four books. Earliest deadline first; rotate failed/missing quotes.
   var ids=pendingRows.GroupBy(o=>o.Address,StringComparer.OrdinalIgnoreCase).Where(g=>CanAttempt(followAttempts,g.Key,now,20)).OrderBy(g=>followAttempts.ContainsKey(g.Key)?followAttempts[g.Key]:DateTime.MinValue).ThenBy(g=>g.Min(o=>ObservationResearch.Deadline(o,now))).ThenByDescending(g=>g.Max(o=>o.Opportunity)).Take(90).Select(g=>g.Key).ToArray();
   foreach(var ca in ids)followAttempts[ca]=now;
   if(ids.Length>0)followState="Acompanhando "+ids.Length+" CAs";
   var studyIds=ShadowIds(now);var allIds=ids.Concat(studyIds).Concat(studies.Where(x=>!x.Done&&now>=x.Time.AddMinutes(30)&&now<=x.Time.AddMinutes(32)).Select(x=>x.CA).Distinct().Take(60)).Concat(SheetIds(now)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   var batch=allIds.Length==0?new QuoteBatch():await Task.Run(()=>PublicApi.FetchQuoteBatch(allIds));if(closing)return;
   // A quote that was already replaced measures nothing: the window waits for the next useful one.
   var usable=batch.Rows.Where(t=>Measurable(t,"Acompanhamento / shadow")).ToArray();var refused=new HashSet<string>(batch.Rows.Except(usable).Select(ObservationResearch.Key),StringComparer.OrdinalIgnoreCase);
   var exact=usable.Where(ObservationResearch.MarketQuote).GroupBy(ObservationResearch.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.OrderByDescending(t=>t.Seen).First(),StringComparer.OrdinalIgnoreCase);
   // When the token endpoint no longer includes the original pair, ask for that pair only. Never replace the pair.
   var missing=shadows.Where(a=>batch.Requested.Contains(a.Address)&&!exact.ContainsKey(ObservationResearch.Key(a.Address,a.Pair,a.Dex))&&now>=a.RetryAt&&PublicApi.IsAddress(a.Pair)).GroupBy(a=>ObservationResearch.Key(a.Address,a.Pair,a.Dex)).Select(g=>g.First()).OrderBy(a=>a.LastDirect).ThenBy(a=>a.LastQuote).Take(2).ToArray();
   if(missing.Length>0){foreach(var x in missing)x.LastDirect=DateTime.UtcNow;var recover=await Task.WhenAll(missing.Select(a=>Task.Run(()=>PublicApi.ExactPool(a.Address,a.Pair,a.Dex))));if(closing)return;
    for(int i=0;i<missing.Length;i++){var a=missing[i];var t=recover[i];DiagnosticsLog.Write("shadow_pair_recovery","id,perfil,ca,par,resultado",a.Id,a.Profile,a.Address,a.Pair,t==null?"ND":"Par exato respondeu");if(t==null)continue;string key=ObservationResearch.Key(t);if(Measurable(t,"Shadow / fallback par exato")){exact[key]=t;refused.Remove(key);}else refused.Add(key);}
   }
   AdvanceShadows(exact,new HashSet<string>(batch.Requested.Except(batch.Failed,StringComparer.OrdinalIgnoreCase),StringComparer.OrdinalIgnoreCase),DateTime.UtcNow,refused,EmptyPools(batch,usable));AdvanceSheets(exact,batch.Empty.Concat(usable.Where(x=>x.Liquidity==0)),DateTime.UtcNow);FinishStudies(exact);
   int completed=0;now=DateTime.UtcNow;foreach(var b in books.Values)foreach(var o in b.Observations){
    Token t=null;exact.TryGetValue(ObservationResearch.Key(o.Address,o.Pair,o.Dex),out t);
    bool before30=o.Return30.HasValue,before120=o.Return120.HasValue;
    string issue=FollowIssue(batch,o,refused);
    ObservationResearch.Attempt(o,30,now,t,issue);ObservationResearch.Attempt(o,120,now,t,issue);
    if(!before30&&o.Return30.HasValue)completed++;if(!before120&&o.Return120.HasValue)completed++;
   }
   if(now-lastCross>TimeSpan.FromSeconds(60)){
    var rows=books.Values.SelectMany(b=>b.Observations).Where(o=>o.Engine==ObservationResearch.CurrentEngine).ToArray();
    var cross=exact.Values.FirstOrDefault(t=>t.Liquidity>=1&&now-t.Seen<TimeSpan.FromSeconds(30)&&rows.Any(o=>ObservationResearch.Key(o.Address,o.Pair,o.Dex)==ObservationResearch.Key(t)&&((o.Evaluated30==t.Seen&&(o.State30??"").StartsWith("Movimento extremo")&&o.Cross30==null)||(o.Evaluated120==t.Seen&&(o.State120??"").StartsWith("Movimento extremo")&&o.Cross120==null))));
    if(cross!=null){lastCross=now;var secondary=await Task.Run(()=>PublicApi.GeckoQuote(cross,false));if(closing)return;string result=WatchRules.Cross(cross,secondary);DiagnosticsLog.Write("quote_cross","ca,par,dex,preco_primario,utc_primario,preco_secundario,utc_secundario,liquidez_secundaria,resultado,liquidez_primaria",cross.Address,cross.Pair,cross.Dex,cross.Price,cross.Seen,secondary.Price,secondary.Seen,secondary.Liquidity,result.StartsWith("ND:")?"ND":result,cross.Liquidity);
     foreach(var o in rows.Where(o=>ObservationResearch.Key(o.Address,o.Pair,o.Dex)==ObservationResearch.Key(cross))){if(o.Evaluated30==cross.Seen&&(o.State30??"").StartsWith("Movimento extremo")){o.Cross30=result;o.CrossPrice30=secondary.Price;o.CrossSeen30=secondary.Seen;}if(o.Evaluated120==cross.Seen&&(o.State120??"").StartsWith("Movimento extremo")){o.Cross120=result;o.CrossPrice120=secondary.Price;o.CrossSeen120=secondary.Seen;}}
     Log("Extremo "+cross.Symbol+": "+result+" (nao altera retorno bruto)");
    }
   }
   lastFollowCount=completed;lastFollowFailures=batch.Failed.Count;
   followState="Retornos: +"+completed+" | "+ids.Length+" CAs | falha API "+lastFollowFailures;
   if(batch.Errors.Count>0)Log("Acompanhamento DEX: "+string.Join(" | ",batch.Errors.Distinct()));
   if(completed>0||ids.Length>0)SaveAll();UpdateAuditTelemetry();RenderResearch();
   }catch(Exception e){lastFollowFailures++;followState="Acompanhamento: falha";Log("Acompanhamento: "+e.Message);}finally{following=false;UpdateLiveUi();}
  }
  void UpdateAuditTelemetry(){if(auditState!=null)auditState.Text="GoPlus "+lastAuditOk+" OK / "+lastAuditFailures+" falhas | "+lastAuditEligible+" elegiveis | Alt "+lastAltOk+"/"+lastAltCount+" | BSC "+lastDeepCount+" | "+followState+" | "+PublicApi.GeckoState();}

  async Task Scan(){if(busy||closing)return;busy=true;scanRunning=true;cycleStarted=DateTime.UtcNow;CycleStart();SetScanPhase("Buscando tokens e cotações");status.Text="Consultando DEX Screener…";try{
   CaptureConfiguration();
   var tracked=books.Values.SelectMany(b=>b.Positions).Select(p=>p.Address).Concat(queues.Values.Select(q=>q.Address)).Concat(watches.Values.Select(q=>q.Address)).Concat(selected==null?new string[0]:new[]{selected.Address}).Concat(tokens.Values.Where(t=>Fresh(t)&&AnyProfileMarket(t)&&HolderCandidateReady(t)).OrderByDescending(t=>SecurityGate(t)==null).ThenByDescending(t=>t.Opportunity).Take(8).Select(t=>t.Address)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   // Follow-up CAs are not injected into discovery slots.
   var rows=await Task.Run(()=>PublicApi.As(LaneUse.Scanner,()=>PublicApi.Scan(tracked)));if(closing)return;TrackQuotes(rows,"Scanner");QuotesCollected(rows);foreach(var t in rows)Merge(t);
   var keep=new HashSet<string>(rows.Select(x=>x.Address).Concat(tracked).Concat(PublicApi.ScanKept()),StringComparer.OrdinalIgnoreCase);
   foreach(var key in tokens.Keys.ToArray()){if(!keep.Contains(key))tokens.Remove(key);else if(!rows.Any(x=>x.Address.Equals(key,StringComparison.OrdinalIgnoreCase))&&!Held(key))tokens[key].Seen=DateTime.MinValue;}
   status.Text="DEX Screener • "+rows.Count+" tokens • "+DateTime.Now.ToString("HH:mm:ss")+" • PAPER ONLY";RenderGrid();
   // The independent follow timer handles outcomes; discovery and auditing are not blocked by that queue.
   if(autoPaper.Checked||researchOnly.Checked){
    status.Text="Pesquisa: auditorias e eventos BSC...";
    if(DateTime.UtcNow-newsAttempt>TimeSpan.FromMinutes(10)){newsAttempt=DateTime.UtcNow;try{newsHeadlines=await Task.Run(()=>PublicApi.News());if(closing)return;newsState="Cointelegraph RSS consultado "+DateTime.Now.ToString("HH:mm");}catch(Exception e){newsHeadlines.Clear();newsState="RSS indisponivel: "+e.Message;}}
    await AuditCandidates();if(closing)return;
   }
   RecordLifecycle(rows.Select(x=>{Token current;return tokens.TryGetValue(x.Address,out current)?current:x;}));UpdateAuditTelemetry();
   status.Text="DEX Screener • "+rows.Count+" tokens | "+rows.Count(PoolIdentity.Executable)+" pools com liq. | "+rows.Count(t=>PoolIdentity.Kind(t)=="Curva Four.meme")+" curvas • "+DateTime.Now.ToString("HH:mm:ss")+" • PAPER ONLY";
   SetScanPhase(autoPaper.Checked?"Avaliando entradas e saídas virtuais":"Atualizando ranking e observações");RenderGrid();Guard("Captura do replay",CaptureFrame);RunPaper();StudyTick();RenderBook();RenderResearch();RenderDiagnostics();
   if(rows.Count>0){lastSuccessfulCycle=DateTime.UtcNow;completedCycles++;scanFailed=false;scanIssue="";}else{scanFailed=true;scanIssue="nenhuma cotacao retornada";}
   }catch(Exception e){if(!scanFailed)Notify("O scanner não recebeu resposta. As cotações anteriores podem estar antigas.","triangle-alert",Theme.Amber);scanFailed=true;scanIssue="consulte Diagnósticos";RenderTokens();status.Text="Consulta falhou • cotacoes anteriores podem estar desatualizadas";Log(e.Message);}finally{busy=false;scanRunning=false;CycleEnd(!scanFailed);HealthHeartbeat(scanFailed?"Ciclo falhou":"Ciclo finalizado");UpdateLiveUi();}}
  async Task Lookup(string input){if(busy){Notify("O scanner está consultando agora. Tente de novo em alguns segundos.","clock",Theme.Amber,false);return;}busy=true;try{var t=await Task.Run(()=>PublicApi.As(LaneUse.Order,()=>PublicApi.Lookup(input)));Merge(t);selected=t;if(poolFilter!=null)poolFilter.SelectedIndex=1;search.Text="";RenderGrid();Choose(t);Go("Investigador");Log("Endereco BNB resolvido: "+t.Address);}catch(Exception e){Log(e.Message);Notify("Consulta: "+Names.Human(e.Message),"triangle-alert",Theme.Amber);}finally{busy=false;}await RetryScan();}
  async Task Audit(){if(selected==null)return;if(busy){Notify("O scanner está consultando agora. Tente de novo em alguns segundos.","clock",Theme.Amber,false);return;}busy=true;RenderInspector();var address=selected.Address;try{var clone=selected.Copy();clone.ChainSeen=clone.MigrationSeen=clone.ChartSeen=DateTime.MinValue;var t=await Task.Run(()=>PublicApi.AuditAll(clone));ApplyAudit(t);if(selected!=null&&selected.Address==address)selected=t;Log(t.RecentSecurity?"GoPlus respondeu: "+address:"GoPlus indisponivel: "+address+" | "+(t.SecurityIssue??"ND"));RenderGrid();ShowDetail();}catch(Exception e){Log("GoPlus: "+e.Message);Notify("Auditoria: "+Names.Human(e.Message),"triangle-alert",Theme.Amber);}finally{busy=false;RenderInspector();}await RetryScan();}
  async Task ReadBrave(){if(reading)return;reading=true;Log("Leitura experimental iniciada; apenas enderecos visiveis.");try{var job=Task.Run(()=>BraveReader.Read());var complete=await Task.WhenAny(job,Task.Delay(15000));if(complete!=job){Log("UI Automation demorou. Leitura continua em segundo plano; use CA manual.");return;}var arr=await job;axiomCandidates.Items.Clear();foreach(var a in arr)axiomCandidates.Items.Add(a);Log("Axiom: "+arr.Count+" candidatos (CA ou par; valide na consulta).");if(arr.Count==0)Say("Nenhum endereço completo visível na página. Copie o contrato no Pulse da Axiom e use a busca Ctrl+K.","Leitura Axiom");}catch(Exception e){Log(e.Message);Say(Names.Human(e.Message),"Leitura Axiom");}finally{reading=false;}}
 }
}
