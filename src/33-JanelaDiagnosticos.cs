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
  void BuildDiagnosticsPage(){
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,BackColor=Bg,Margin=new Padding(0)};
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,40));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,28));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,32));
   layout.Controls.Add(Title("Saúde das fontes • sessão atual",12),0,0);apiGrid=G("Fonte","Endpoint","Consultas","Falhas","429","Vazias","Média ms","Último estado");apiGrid.Columns[0].FillWeight=160;apiGrid.Columns[1].FillWeight=180;layout.Controls.Add(apiGrid,0,1);
   layout.Controls.Add(Title("Principais bloqueios • último ciclo / perfis ativos",12),0,2);diagReasons=G("Motivo registrado","Registros");diagReasons.Columns[0].FillWeight=320;layout.Controls.Add(diagReasons,0,3);
   layout.Controls.Add(Title("Shadow trading • amostras hipotéticas, sem ordens",12),0,4);shadowGrid=G("Perfil","Token","Motivo original","5m","15m","30m","60m","120m","Gatilho observado");shadowGrid.Columns[2].FillWeight=200;shadowGrid.Columns[8].FillWeight=160;layout.Controls.Add(shadowGrid,0,5);
   diagnosticsPage.Controls.Add(layout);diagSummary=L("Diagnósticos: aguardando sessão",10);diagShadow=L("Shadow: aguardando rejeições qualificadas",9);exportDiagnosticButton=B("Exportar diagnóstico completo (.zip)",async delegate{await ExportDiagnostics();},true);
   diagnosticsPage.Controls.Add(Flow(diagShadow));diagnosticsPage.Controls.Add(Flow(diagSummary));diagnosticsPage.Controls.Add(Flow(exportDiagnosticButton,B("Atualizar",RenderDiagnostics)));
  }
  void RenderDiagnostics(){
   if(apiGrid==null||diagReasons==null)return;apiGrid.Rows.Clear();
   foreach(var h in DiagnosticsLog.ApiRows())apiGrid.Rows.Add(h.Provider,h.Endpoint,h.Calls,h.Failures,h.Limited,h.Empty,h.Calls>0?Math.Round(h.TotalMs/h.Calls):0,h.LastStatus+" | "+h.Last.ToLocalTime().ToString("HH:mm:ss"));
   diagReasons.Rows.Clear();foreach(var g in groups.Values.SelectMany(x=>x.Reasons.Values).GroupBy(x=>x).OrderByDescending(x=>x.Count()).Take(12))diagReasons.Rows.Add(g.Key,g.Count());
   shadowGrid.Rows.Clear();foreach(var a in shadows.Concat(shadowCompleted).OrderByDescending(x=>x.Started).Take(90))shadowGrid.Rows.Add(StudyRules.Version(a)+" "+a.Profile,a.Symbol,string.IsNullOrEmpty(a.Experiment)?a.Reason:a.Experiment+" (teste)",ShadowReturn(a,5),ShadowReturn(a,15),ShadowReturn(a,30),ShadowReturn(a,60),ShadowReturn(a,120),a.Barrier);
   diagSummary.Text="Logs locais: "+DiagnosticsLog.State+" | ciclo "+completedCycles+" | uptime "+(DateTime.UtcNow-sessionStarted).ToString(@"hh\:mm\:ss")+" | PAPER ONLY";
   diagShadow.Text="Shadow V7.2: "+shadows.Count(StudyRules.Current)+"/60 | anteriores: "+shadows.Count(x=>!StudyRules.Current(x))+" | "+shadowCompleted.Count+" recentes concluídos | "+shadowSkipped+" seleções omitidas por limite"+(shadowFault?" | Persistência indisponível":"")+" | retornos brutos; ND ≠ zero";
  }
  string ShadowReturn(ShadowStudy s,int h){string k=h.ToString(CultureInfo.InvariantCulture);double? v;if(!s.Raw.TryGetValue(k,out v))return "Pendente";return v.HasValue?P(v)+(s.Quality[k]=="Bruto amostral"?"":"*"):"ND";}
  object Configuration(){return new{version=ObservationResearch.CurrentEngine,build=516,mode="paper-only",time_utc=DateTime.UtcNow,session=DiagnosticsLog.Session,profile_mode=Convert.ToString(strategyMode.SelectedItem),auto_paper=autoPaper.Checked,exits=exitSwitch.Checked,exposure_usd=exposure.Value,drawdown_pct=ddLimit.Value,scanner=autoScan.Checked,research_only=researchOnly.Checked,amount=amount.Value,fee_percent=fee.Value,gas_usd=gas.Value,slippage_percent=slip.Value,take_profit_percent=autoTP.Value,stop_percent=autoSL.Value,positions_max=MaxPositions(ChosenMode()==PortfolioRules.Lab?"Conservador":ChosenMode()),profile_limits=limits,hold_minutes=durations,top_eoa_max=agentTop.Value,creator_max=agentDev.Value,daily_loss_usd=dailyLoss.Value,loss_streak_max=lossStreak.Value,trailing_pp=trailGap.Value,dynamic_exit=dynamicExit.Checked,scanner_ms=30000,monitor_ms=5000,follow_ms=15000,shadow_max_per_profile=20,shadow_deduplicated_by_version_ca_pair_experiment=true,gecko_budget_per_min=6,gecko_reserved_entry_slots=2,gecko_cache_quote_seconds=35,gecko_429_cooldown_min_seconds=60,entry_quote_max_age_sec=120,entry_quote_deviation_pct=15,holder_proof_max_age_sec=300,shadow_additional_ca_per_follow=30,shadow_min_score=20,shadow_max_initial_quote_age_seconds=60,profiles=PaperProfile.All.Select(p=>new{p.Name,p.MinLiq,p.MinVol,p.MinScore}).ToArray(),key=ReplayKey()};}
  void CaptureConfiguration(){
   if(strategyMode==null||autoPaper==null)return;string key=ReplayKey()+"|"+Convert.ToString(strategyMode.SelectedItem)+"|"+autoPaper.Checked+"|"+exitSwitch.Checked+"|"+autoScan.Checked+"|"+researchOnly.Checked;
   if(key==lastConfig)return;lastConfig=key;DiagnosticsLog.Write("configuration_changes","config_key,config_json",key,js.Serialize(Configuration()));
  }
  string Gate(bool? pass){return pass.HasValue?(pass.Value?"OK":"Bloqueado"):"ND";}
  string GateReason(string why){return why??"OK";}
  void CaptureDecision(Token t,string profile,string reason){
   if(t==null)return;var p=ActiveProfile(t);string market=GateReason(MarketPrefilter(t)),security=GateReason(SecurityGate(t)),chart=GateReason(ChartGate(t)),chain=GateReason(BscGate(t)),setup=GateReason(SetupGate(t));
   bool halt=DailyHalt(),already=PortfolioRules.Already(book,t.Address),max=book.Positions.Count>=MaxPositions(profile),low=book.Cash<(double)amount.Value;
   string sig=string.Join("|",new[]{ReplayKey(),reason,market,security,chart,chain,setup,halt.ToString(),already.ToString(),max.ToString(),low.ToString(),t.SecurityFields??"",t.RecentSecurity.ToString(),t.RecentAlt.ToString(),t.RecentChain.ToString(),t.FreshChart.ToString(),t.EffectiveTop.HasValue.ToString(),t.Dev.HasValue.ToString(),MultiEvidence.TopSource(t),GateReason(MultiEvidence.QuoteGate(t))});
   sig+="|"+StudyRules.Variant(t)+"|"+(t.VolumeRatio>=1)+"|"+(t.VolumeGrowth>0);string key=profile+"|"+ObservationResearch.Key(t),old;DateTime last;var now=DateTime.UtcNow;
   if(previousDecision.TryGetValue(key,out old)&&old==sig&&decisionTimes.TryGetValue(key,out last)&&now-last<TimeSpan.FromMinutes(5))return;
   previousDecision[key]=sig;decisionTimes[key]=now;
   if(decisionTimes.Count>6000)foreach(var gone in decisionTimes.Where(x=>now-x.Value>TimeSpan.FromHours(2)).Select(x=>x.Key).ToArray()){decisionTimes.Remove(gone);previousDecision.Remove(gone);}
   DiagnosticsLog.Write("decisions","perfil,ca,par,dex,token,config,modo,motivo_final,mercado,contrato,grafico,bsc,setup_custo,cotacao_recente,tipo_pool,contrato_critico,liq_gate,vol_gate,momentum_gate,score_gate,limite_diario,ja_operado,max_posicoes,saldo_insuficiente,cotacao_utc,preco,mc,liquidez,volume_5m,buys,sells,variacao5m,score,risco,narrativa,narrativa_classe,cobertura,honeypot,mint,blacklist,cannot_sell_all,buy_tax,sell_tax,top_eoa,creator_pct,campos_goplus,holder_alt,holder_alt_utc,contrato_recente,alt_recente,chain_recente,chart_recente,candles,estrutura,transferencias,recipients,creator_overlap,peak_block,setup,top_efetivo,fonte_top,holders_rpc_estado,holders_rpc_top,holders_rpc_bloco,contratos_nd_pct,creator_rpc,permissions_rpc,paused_rpc,proxy_rpc,cotacao_dupla,perfil_elegivel,idade_pool_min,limite_mc_min,limite_mc_max,limite_posicoes,volume_6m_relativo,crescimento_volume_pct,setup_detalhe,alternativa_shadow,fonte_grafico,honeypot_disponivel,holders_disponivel",
    profile,t.Address,t.Pair,t.Dex,t.Symbol,ReplayKey(),autoPaper.Checked?"Auto paper":"So pesquisa",reason,market,security,chart,chain,setup,Fresh(t),PoolIdentity.Kind(t),t.Blocked||t.Mint==1||t.Blacklist==1,
    Gate(t.Liquidity.HasValue?(bool?)(t.Liquidity>=p.MinLiq):null),Gate(t.Volume.HasValue?(bool?)(t.Volume>=p.MinVol):null),Gate(t.Change.HasValue&&t.Buys.HasValue&&t.Sells.HasValue?(bool?)(t.Change>0&&t.Buys>t.Sells):null),Gate(t.Opportunity>=p.MinScore),halt,already,max,low,t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Buys,t.Sells,t.Change,t.Opportunity,t.Risk,t.NarrativeScore,t.Narrative,t.DataCoverage,t.EffectiveHoney,t.Mint,t.Blacklist,t.CannotSell,t.EffectiveBuyTax,t.EffectiveSellTax,t.Top,t.Dev,t.SecurityFields,t.HolderAltTop,t.HolderAltSeen,t.RecentSecurity,t.RecentAlt,t.RecentChain,t.FreshChart,t.CandleCount,t.Structure,t.TransferEvents,t.RecentRecipients,t.CreatorOverlap,t.PeakBlockShare,Strategy(t),t.EffectiveTop,MultiEvidence.TopSource(t),t.HolderVerified==null?"ND":t.HolderVerified.State,t.HolderVerified==null?null:t.HolderVerified.Top,t.HolderVerified==null?"":t.HolderVerified.Block,t.HolderVerified==null?null:t.HolderVerified.OtherContracts,t.HolderVerified==null?null:t.HolderVerified.CreatorBalance,t.Permission==null?"ND":t.Permission.Issue,t.Permission==null?null:t.Permission.Paused,t.Permission==null?(bool?)null:t.Permission.Proxy,GateReason(MultiEvidence.QuoteGate(t)),p.Name,t.Age,limits.Profiles[p.Name].MinMC,limits.Profiles[p.Name].MaxMC,MaxPositions(profile),t.VolumeRatio,t.VolumeGrowth,StudyRules.Explanation(t),StudyRules.Variant(t),t.ChartEvidence,PublicApi.HoneyReady(false),PublicApi.HoneyReady(true));
  }
  void RecordLifecycle(IEnumerable<Token> rows){
   var now=DateTime.UtcNow;var current=rows.ToDictionary(t=>t.Address,StringComparer.OrdinalIgnoreCase);
   foreach(var p in lifecycle.ToArray())if(!current.ContainsKey(p.Key)){var t=p.Value;LogLifecycle(t,"Saiu da amostra do radar");lifecycle.Remove(p.Key);lifecycleTimes.Remove(p.Key);}
   foreach(var t in current.Values){Token previous;DateTime last;bool had=lifecycle.TryGetValue(t.Address,out previous);string status=!had?"Entrou na amostra":!ObservationResearch.SamePair(previous.Pair,previous.Dex,t)&&!string.Equals(previous.Pair,t.Pair,StringComparison.OrdinalIgnoreCase)?"Par mudou":PoolIdentity.Kind(previous)!=PoolIdentity.Kind(t)?"Tipo de pool mudou":"Atualizacao";
    if(!had||status!="Atualizacao"||!lifecycleTimes.TryGetValue(t.Address,out last)||now-last>=TimeSpan.FromSeconds(60)){LogLifecycle(t,status);lifecycleTimes[t.Address]=now;}lifecycle[t.Address]=t.Copy();}
  }
  void LogLifecycle(Token t,string status){DiagnosticsLog.Write("token_lifecycle","evento,ca,par,dex,token,tipo_pool,cotacao_utc,preco,mc,liquidez,volume_5m,idade_min,buys,sells,variacao5m,score,migracao_verificada,fonte",status,t.Address,t.Pair,t.Dex,t.Symbol,PoolIdentity.Kind(t),t.Seen,t.Price,t.MC,t.Liquidity,t.Volume,t.Age,t.Buys,t.Sells,t.Change,t.Opportunity,t.FreshMigration?t.Migrated:null,t.Source);}
  string ShadowPath(){return Path.Combine(folder,"shadow-v57.json");}
  void LoadShadows(){try{if(File.Exists(ShadowPath())){var rows=js.Deserialize<List<ShadowStudy>>(File.ReadAllText(ShadowPath()));if(rows==null||rows.Any(x=>x==null||x.Raw==null||x.Net==null||x.Quality==null||x.HorizonQuote==null||!PublicApi.IsAddress(x.Address)||!ObservationResearch.Positive(x.Entry)))throw new Exception("Shadow invalido");shadows.AddRange(rows.Where(x=>!x.Complete));}}catch{shadowFault=true;}}
  void SaveShadows(){if(shadowFault)return;try{Atomic(ShadowPath(),js.Serialize(shadows));lastShadowSave=DateTime.UtcNow;}catch{shadowFault=true;}}
  void TryShadow(string name,Token t,string reason){
   if(shadowFault||string.IsNullOrEmpty(reason)||reason=="Ja operado neste livro"||reason.Contains("Market cap acima")||reason.Contains("idade maxima")||!PoolIdentity.Executable(t)||!ObservationResearch.MarketQuote(t)||!Fresh(t)||DateTime.UtcNow-t.Seen>TimeSpan.FromSeconds(60)||t.Opportunity<20)return;
   string experiment=reason=="Sem setup da estrategia selecionada"?StudyRules.Variant(t):"";string key=ObservationResearch.Key(t);var existing=shadows.FirstOrDefault(x=>StudyRules.Current(x)&&(x.Experiment??"")==experiment&&ObservationResearch.Key(x.Address,x.Pair,x.Dex)==key);if(existing!=null){if(existing.RelatedProfiles==null)existing.RelatedProfiles=new Dictionary<string,string>();if(!existing.RelatedProfiles.ContainsKey(name))existing.RelatedProfiles[name]=reason;return;}if(shadowCompleted.Any(x=>StudyRules.Current(x)&&(x.Experiment??"")==experiment&&ObservationResearch.Key(x.Address,x.Pair,x.Dex)==key&&DateTime.UtcNow-x.Started<TimeSpan.FromMinutes(130)))return;
   bool near=reason=="Sem setup da estrategia selecionada"||reason.StartsWith("Cotacao: aguardando fonte")||reason.StartsWith("Candles adiados")||reason=="Aguardando evidencias BSC";
   int current=shadows.Count(StudyRules.Current),byProfile=shadows.Count(x=>StudyRules.Current(x)&&x.Profile==name);
   int per=name==PortfolioRules.Shared?60:20;
   if(current>=(near?60:48)||byProfile>=(near?per:per*4/5)){shadowSkipped++;return;}
   var a=ShadowStudy.Start(name,t,reason,ReplayKey(),(double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value,DateTime.UtcNow);
   a.Experiment=experiment;
   a.RelatedProfiles[name]=reason;if(t.Blocked||t.EffectiveHoney!=0||t.CannotSell!=0)a.Qty=null;shadows.Add(a);LogShadow(a,"Inicio hipotetico"); 
  }
  string[] ShadowIds(DateTime now){
   if(shadowFault)return new string[0];var ids=shadows.Where(a=>!a.Complete&&now<=a.Started.AddMinutes(125)&&now>=a.RetryAt&&now-a.LastAttempt>=TimeSpan.FromSeconds(30)).GroupBy(a=>a.Address,StringComparer.OrdinalIgnoreCase).OrderBy(g=>g.Min(a=>a.LastAttempt)).Take(30).Select(g=>g.Key).ToArray();
   var set=new HashSet<string>(ids,StringComparer.OrdinalIgnoreCase);foreach(var a in shadows.Where(a=>set.Contains(a.Address)))a.LastAttempt=now;return ids;
  }
  void AdvanceShadows(Dictionary<string,Token> exact,HashSet<string> requested,DateTime now){
   if(shadowFault)return;bool changed=false;
   foreach(var a in shadows.ToArray()){
    Token t;exact.TryGetValue(ObservationResearch.Key(a.Address,a.Pair,a.Dex),out t);
    if(requested.Contains(a.Address)&&t==null&&now>=a.RetryAt){a.MissingStreak++;a.RetryAt=now.AddSeconds(Math.Min(180,15*Math.Pow(2,Math.Min(4,a.MissingStreak))));if(now-a.LastQuote>TimeSpan.FromSeconds(90))a.Gap=true;changed=true;DiagnosticsLog.Write("shadow_gaps","id,perfil,ca,par,motivo",a.Id,a.Profile,a.Address,a.Pair,"Cotacao exata ausente; recuo progressivo");}
    else if(t!=null&&a.MissingStreak>0){a.MissingStreak=0;a.RetryAt=DateTime.MinValue;changed=true;DiagnosticsLog.Write("shadow_pair_recovery","id,perfil,ca,par,resultado",a.Id,a.Profile,a.Address,a.Pair,"Cotacao recuperada");}
    if(a.Apply(t,now)){changed=true;LogShadow(a,a.Complete?"Concluido":"Amostra / horizonte");}
    if(a.Complete){shadows.Remove(a);shadowCompleted.Add(a);if(shadowCompleted.Count>250)shadowCompleted.RemoveAt(0);}
   }
   if(changed||now-lastShadowSave>TimeSpan.FromMinutes(1))SaveShadows();
  }
  static readonly string ShadowHeader="id,perfil,evento,ca,par,dex,token,motivo,config,inicio_utc,preco_inicial,liquidez_inicial,valor_hipotetico,gas,fee,slippage,tp,sl,buy_tax,sell_tax,qtd_estimada,ultima_cotacao_utc,amostras,lacunas,extremo,retorno_bruto_ultimo,retorno_liquido_estimado_ultimo,maior_bruto_amostral,menor_bruto_amostral,primeiro_gatilho_observado,completo,bruto_5m,liquido_5m,qualidade_5m,utc_5m,bruto_15m,liquido_15m,qualidade_15m,utc_15m,bruto_30m,liquido_30m,qualidade_30m,utc_30m,bruto_60m,liquido_60m,qualidade_60m,utc_60m,bruto_120m,liquido_120m,qualidade_120m,utc_120m,perfis_e_motivos,versao,experimento";
  static object[] ShadowValues(ShadowStudy a,string status){
   var values=new List<object>{a.Id,a.Profile,status,a.Address,a.Pair,a.Dex,a.Symbol,a.Reason,a.Config,a.Started,a.Entry,a.EntryLiq,a.Amount,a.Gas,a.Fee,a.Slip,a.TP,a.SL,a.BuyTax,a.SellTax,a.Qty,a.LastQuote,a.Samples,a.Gap,a.Extreme,a.LastRaw,a.LastNet,a.MaxRaw,a.MinRaw,a.Barrier,a.Complete};
   foreach(var h in ShadowStudy.Horizons){string k=h.ToString(CultureInfo.InvariantCulture);double? raw,net;string quality;DateTime stamp;a.Raw.TryGetValue(k,out raw);a.Net.TryGetValue(k,out net);a.Quality.TryGetValue(k,out quality);a.HorizonQuote.TryGetValue(k,out stamp);values.AddRange(new object[]{raw,net,quality??"Pendente",stamp});}values.Add(a.RelatedProfiles==null?"":string.Join(" | ",a.RelatedProfiles.Select(x=>x.Key+": "+x.Value)));values.Add(StudyRules.Version(a));values.Add(a.Experiment??"");return values.ToArray();
  }
  void LogShadow(ShadowStudy a,string status){DiagnosticsLog.Write("shadow_trades",ShadowHeader,ShadowValues(a,status));}
  void HealthHeartbeat(string kind){
   if(autoPaper==null)return;var now=DateTime.UtcNow;CaptureConfiguration();double? cpu=null;long memory=0;try{using(var p=Process.GetCurrentProcess()){var total=p.TotalProcessorTime;memory=p.WorkingSet64;if(priorCpuTime!=DateTime.MinValue&&now>priorCpuTime)cpu=100*(total-priorCpu).TotalMilliseconds/((now-priorCpuTime).TotalMilliseconds*Environment.ProcessorCount);priorCpu=total;priorCpuTime=now;}}catch{}
   DiagnosticsLog.Write("system_health","evento,uptime_s,heartbeat_gap_s,ciclos,scanner_ativo,paper_ativo,pesquisa,scanner_ocupado,monitor_ocupado,follow_ocupado,ultimo_scan_utc,duracao_ciclo_s,scan_falhou,ultimo_monitor_utc,falhas_monitor,audits_ok,audits_fail,observacoes_follow,follow_fail,tokens,watch,ordens,shadow_ativos,shadow_omitidos,shadow_fault,storage_fault,cpu_pct,ram_bytes,logs_omitidos,logs_status",kind,(now-sessionStarted).TotalSeconds,previousHeartbeat==DateTime.MinValue?(double?)null:(now-previousHeartbeat).TotalSeconds,completedCycles,autoScan.Checked,autoPaper.Checked,researchOnly.Checked,scanRunning,monitoring,following,lastSuccessfulCycle,cycleStarted==DateTime.MinValue?(double?)null:(now-cycleStarted).TotalSeconds,scanFailed,lastMonitor,monitorFailures,lastAuditOk,lastAuditFailures,lastFollowCount,lastFollowFailures,tokens.Count,watches.Count,queues.Count,shadows.Count,shadowSkipped,shadowFault,storageFault,cpu,memory,DiagnosticsLog.Dropped,DiagnosticsLog.State);
   previousHeartbeat=now;DiagnosticsLog.Flush();if(!closing&&tabs.SelectedTab==diagnosticsPage)RenderDiagnostics();
  }
  async Task ExportDiagnostics(){
   if(exporting)return;string path;using(var d=new SaveFileDialog{Filter="ZIP|*.zip",FileName="bnb-diagnostico-516-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".zip"}){if(d.ShowDialog()!=DialogResult.OK)return;path=d.FileName;}
   exporting=true;exportDiagnosticButton.Enabled=false;string tmpRoot=Path.Combine(Path.GetTempPath(),"bnb-diagnostic-"+Guid.NewGuid().ToString("N")),stage=Path.Combine(tmpRoot,"snapshot"),tempZip=path+".tmp-"+Guid.NewGuid().ToString("N")+".zip";
   try{
    CaptureConfiguration();HealthHeartbeat("Exportacao");Directory.CreateDirectory(stage);DiagnosticsLog.Snapshot(Path.Combine(stage,"sessoes"));
    File.WriteAllText(Path.Combine(stage,"estudos.json"),js.Serialize(studies));File.WriteAllText(Path.Combine(stage,"validacao.txt"),StudyText());WriteObservations(Path.Combine(stage,"observacoes.csv"));WriteAllTrades(Path.Combine(stage,"operacoes.csv"),true);WriteSummary(Path.Combine(stage,"resumo.csv"));WriteMcap(Path.Combine(stage,"faixas_mc.csv"));
    File.WriteAllText(Path.Combine(stage,"configuration.json"),js.Serialize(Configuration()),new UTF8Encoding(false));
    using(var w=new StreamWriter(Path.Combine(stage,"shadow_state.csv"),false,new UTF8Encoding(true))){w.WriteLine(ShadowHeader);foreach(var a in shadows.Concat(shadowCompleted))w.WriteLine(string.Join(",",ShadowValues(a,a.Complete?"Concluido":"Ativo").Select(DiagnosticsLog.Cell)));}
    File.WriteAllText(Path.Combine(stage,"LEIA-ME.txt"),"BNB Intelligence V7.2 build 516 | paper only\r\nExportacao UTC: "+D(DateTime.UtcNow)+"\r\nSessao atual: "+DiagnosticsLog.Session+"\r\nEstado logs: "+DiagnosticsLog.State+"\r\nShadow persistencia: "+(shadowFault?"Falha":"OK")+"\r\n\r\nSessoes/ contém logs estruturados por sessão; partes numeradas são continuação. Observações, operações e resumo incluem histórico completo; tese manual omitida neste ZIP. Não inclui arquivos de carteira, credenciais, headers, respostas brutas, dados do Brave ou a chave de assinatura. IDs são contratos/pools públicos.\r\nDecisions: motivo efetivo + gates independentes sobre dados disponíveis (não implica que todos tenham sido consultados). Registra mudança de estado e refresco de 5 minutos, não toda avaliação. ND não é zero.\r\nAPI health mede transporte/parse; api_semantic registra lacunas conhecidas. Cotação UTC é hora de consulta, não timestamp de negócio.\r\nShadow: amostra priorizada pelo score, >=20, apenas pools com preço/liquidez; máximo 20 candidatos por perfil/60 ativos; novos estudos deduplicados por CA/par, motivos de outros perfis no CSV; estudos V5.7 mantidos; 30 CAs adicionais no follow; não representa todas as rejeições. Cada linha é snapshot, deduplique pelo id. Taxas congeladas na entrada quando verificadas; retorno líquido é cenário aproximado, sem prova de venda. Extremos não validados e atividade ausente não geram estimativa líquida nem gatilho. Gatilhos são primeiro observados, não garantem ordem intra-amostra; lacuna >90s torna sequência indeterminada. Máximos/mínimos são apenas das amostras utilizáveis.\r\nLimite de logs 1 GiB total, sem apagar silenciosamente; falhas/omissões visíveis em Diagnósticos. Logs V5.7 preservados; novos registros adicionam evidências RPC. Consultas somente leitura; amostras de holders nao comprovam seguranca integral. V7.2: carteiras separadas, faixa MC de entrada (legado ND), idade do pool, cache com timestamp original, reserva e recuo GeckoTerminal, fallback Shadow por par exato (ND sem substituicao).\r\n",new UTF8Encoding(true));
    await Task.Run(()=>DiagnosticZip.Create(stage,tempZip));if(File.Exists(path))File.Replace(tempZip,path,null);else File.Move(tempZip,path);
    if(!closing)MessageBox.Show(this,"ZIP salvo. Inclui os três CSVs históricos, logs V7.2 e configurações sem credenciais.","Diagnóstico completo",MessageBoxButtons.OK,MessageBoxIcon.Information);
   }catch(Exception e){if(!closing)MessageBox.Show(this,"Não foi possível concluir o ZIP: "+e.GetType().Name+". Verifique espaço livre e permissões.","Exportação",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{try{if(Directory.Exists(tmpRoot))Directory.Delete(tmpRoot,true);if(File.Exists(tempZip))File.Delete(tempZip);}catch{}exporting=false;if(!closing)exportDiagnosticButton.Enabled=true;}
  }

  void RenderBook(){if(positions==null||history==null||cash==null)return;positions.Rows.Clear();double eq=book.Cash;bool complete=true;foreach(var p in book.Positions){Token t=PositionQuote(p);double? value=null;if(Timely(t,15)&&((t.EffectiveHoney==1||t.CannotSell==1)||((t.Liquidity??0)>0&&t.EffectiveSellTax.HasValue))){value=NetSell(p,t,1);eq+=value.Value;}else complete=false;int r=positions.Rows.Add(p.Symbol,USD(p.Cost),USD(value),P(value.HasValue?(double?)((value.Value/p.Cost-1)*100):null),p.Thesis);positions.Rows[r].Tag=p;}history.Rows.Clear();foreach(var x in book.History.AsEnumerable().Reverse().Take(500))history.Rows.Add(x.Time.ToString("g"),x.Symbol,x.Side,USD(x.Amount),USD(x.Pnl),x.Thesis);cash.Text=books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key+" | Caixa "+USD(book.Cash)+"  |  Patrimonio "+(complete?USD(eq):"cotacao ausente")+"  |  PnL realizado "+USD(book.History.Sum(x=>x.Pnl??0))+"  |  PnL aberto "+(complete?USD(eq-book.Cash-book.Positions.Sum(p=>p.Cost)):"ND");UpdateMetrics();RenderResearch();}
  static string Csv(string s){s=s??"";if(Regex.IsMatch(s,@"^[=+@-]"))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
  void Export(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-paper.csv"})if(d.ShowDialog()==DialogResult.OK){File.WriteAllLines(d.FileName,new[]{"data,token,lado,valor_usd,pnl_usd,tese"}.Concat(book.History.Select(x=>string.Join(",",new[]{Csv(x.Time.ToString("o")),Csv(x.Symbol),Csv(x.Side),x.Amount.ToString(CultureInfo.InvariantCulture),x.Pnl.HasValue?x.Pnl.Value.ToString(CultureInfo.InvariantCulture):"",Csv(x.Thesis)}))),new UTF8Encoding(true));}}
 }
}
