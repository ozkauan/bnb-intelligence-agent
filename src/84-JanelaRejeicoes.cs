using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Quality of the refusals. The complete studies have 60 places; a contract left without one is asked only at 5, 15, 30, 60 and 120 minutes,
 // up to 30 addresses in one request a minute, and only when the person turns it on. It has its own list and file: neither the engine nor the laboratory reads them.
 public partial class MainForm {
  public const int CensusLimit=300;
  readonly List<ShadowStudy> census=new List<ShadowStudy>();List<RejectionRecord> rejections=new List<RejectionRecord>();bool censusFault,censusBusy;DateTime censusSaved,coverageSaved;string censusIssue;
  Grid rejectGrid,filterGrid;Label rejectNote,filterNote;
  // How each contract evaluated in this session was covered, with its numbers at the first refusal. Shows whether the followed ones are different from the others.
  sealed class CoverageRow {public string Outside;public bool Full,Light,Refused;public double? Score,Liquidity,Age;}
  readonly Dictionary<string,CoverageRow> coverage=new Dictionary<string,CoverageRow>(StringComparer.OrdinalIgnoreCase);int pricedAtStart,pricedLater;
  string CensusPath(){return Path.Combine(folder,"shadow-censo.json");}
  string RejectionPath(){return Path.Combine(folder,"rejeicoes.ndjson");}

  void LoadCensus(){
   try{var saved=Recover(CensusPath(),"Acompanhamento leve",text=>{var rows=js.Deserialize<List<ShadowStudy>>(text);if(rows==null||rows.Any(a=>a==null||a.Trace==null||a.Raw==null||a.Net==null||a.Quality==null||a.HorizonQuote==null||!PublicApi.IsAddress(a.Address)||!ObservationResearch.Positive(a.Entry)))throw new Exception("Acompanhamento leve invalido");return rows;});if(saved!=null)census.AddRange(saved.Where(a=>!a.Complete&&StudyRules.Current(a)));}
   catch(Exception e){CensusFailed(e);}
   try{int bad;rejections=RejectionFile.Read(RejectionPath(),DateTime.UtcNow,out bad);if(bad>0)Log("Registro de rejeições: "+bad+" linhas danificadas foram ignoradas.");}catch(Exception e){CensusFailed(e);}
  }
  void CensusFailed(Exception e){censusFault=true;censusIssue=e.GetType().Name;Log("Qualidade das rejeições sem gravação: "+censusIssue+". O agente e os estudos completos continuam.");}
  void SaveCensus(){if(censusFault)return;try{Atomic(CensusPath(),js.Serialize(census));censusSaved=DateTime.UtcNow;}catch(Exception e){CensusFailed(e);}}

  // ---- Coverage: every refusal passes here before the rules of the sample.
  string OutsideSample(Token t,string reason){
   if(!PoolIdentity.Executable(t))return PoolIdentity.Kind(t);if(!ObservationResearch.MarketQuote(t)||!Fresh(t)||DateTime.UtcNow-t.Seen>TimeSpan.FromSeconds(60))return "Sem cotação recente";
   if(reason.Contains("Market cap acima")||reason.Contains("idade maxima"))return "Acima da faixa de MC ou idade";if(t.Opportunity<20)return "Oportunidade abaixo de 20";return null;
  }
  CoverageRow Covers(Token t,string reason){
   string key=ObservationResearch.Key(t);CoverageRow c;if(!coverage.TryGetValue(key,out c)){if(coverage.Count>=20000)return new CoverageRow();coverage[key]=c=new CoverageRow{Outside="?"};}
   if(c.Outside!=null){c.Outside=OutsideSample(t,reason);if(c.Outside==null){c.Score=t.Opportunity;c.Liquidity=t.Liquidity;c.Age=t.Age;}}return c;
  }
  // The conditions in use now. When the parameters have just changed and the permanent history did not see it yet, they are not known.
  RunContext RefusalRun(){
   var run=new RunContext{Build=BuildNumber,Engine=ObservationResearch.CurrentEngine};if(journal==null){run.Config=EvoConfig(ReplayKey());return run;}
   var now=journal.Now;string config=RunContext.ConfigId(ReplayKey(),ChosenMode());if(now.Config==config&&now.Build==run.Build){run.Config=config;run.Cohort=now.Cohort;}return run;
  }
  // Another wallet that refuses the same pool shares the study. It is attributed to that wallet only when the conditions are the same ones in which the study began.
  void RefusedBy(ShadowStudy a,string name,Token t){var x=a.Trace;string known;if(x==null||x.By==null||x.By.TryGetValue(name,out known)&&known!=null)return;var run=RefusalRun();bool same=!string.IsNullOrEmpty(x.Config)&&run.Build==x.Build&&run.Config==x.Config&&run.Cohort==x.Cohort;x.By[name]=same?Strategy(t)??"":null;}
  void StartTrace(ShadowStudy a,Token t,string reason,bool light){FunnelBegan(a,light);a.Trace=Rejections.Begin(t,reason,SecurityGate(t)==null,light);var run=RefusalRun();a.Trace.Build=run.Build;a.Trace.Config=run.Config;a.Trace.Cohort=run.Cohort;a.Trace.By=new Dictionary<string,string>{{a.Profile,Strategy(t)??""}};if(light)return;Covers(t,reason).Full=true;if(a.Qty.HasValue)pricedAtStart++;}
  void WithoutPlace(string name,Token t,string reason,string experiment){
   Covers(t,reason).Refused=true;FunnelNoPlace(t);if(!LightOn||censusFault||experiment==CreatorSplit.Experiment)return;string key=ObservationResearch.Key(t);var now=DateTime.UtcNow;
   foreach(var a in census.Where(a=>string.Equals(ObservationResearch.Key(a.Address,a.Pair,a.Dex),key,StringComparison.OrdinalIgnoreCase)))RefusedBy(a,name,t);
   if(census.Any(a=>string.Equals(ObservationResearch.Key(a.Address,a.Pair,a.Dex),key,StringComparison.OrdinalIgnoreCase))||rejections.Any(r=>r.Engine==ObservationResearch.CurrentEngine&&now-r.Started<TimeSpan.FromMinutes(130)&&string.Equals(r.Key,key,StringComparison.OrdinalIgnoreCase)))return;
   if(census.Count>=CensusLimit)return;
   var s=ShadowStudy.Start(name,t,reason,ReplayKey(),(double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value,now);s.Experiment=experiment;s.RelatedProfiles[name]=reason;if(t.Blocked||t.EffectiveHoney!=0||t.CannotSell!=0)s.Qty=null;StartTrace(s,t,reason,true);census.Add(s);Covers(t,reason).Light=true;
  }
  // The study of the refusals without a place has two switches: its own, and the one of the wider coverage, which also draws some refusals outside the sample.
  bool LightOn{get{return Prefs.LightFollow||Studies.On(Studies.Coverage);}}
  bool FollowDrawn(Token t,string reason){
   if(censusFault||census.Count>=CensusLimit||census.Count(a=>a.Experiment==RefusalFunnel.DrawExperiment)>=RefusalFunnel.DrawPlaces)return false;
   var s=ShadowStudy.Start(BookName(),t,reason,ReplayKey(),(double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value,DateTime.UtcNow);s.Experiment=RefusalFunnel.DrawExperiment;s.Qty=null;StartTrace(s,t,reason,true);census.Add(s);return true;
  }
  void Learn(ShadowStudy a){Token live;if(tokens.TryGetValue(a.Address,out live))Rejections.Learn(a,live,DateTime.UtcNow);}
  // One answer for one study, before the common rules of the Shadow judge the same quote.
  void Trace(ShadowStudy a,Token quote,Token empty,bool answered,DateTime now){
   if(a.Trace==null)return;Learn(a);bool had=a.Trace.Priced;if(empty!=null&&(quote==null||empty.Seen>quote.Seen))Rejections.Note(a,empty,true,now);else if(quote!=null)Rejections.Note(a,quote,false,now);else if(answered)Rejections.Absent(a,now);
   if(!had&&a.Trace.Priced&&!a.Trace.Light&&!shadowOld.Contains(a.Id??""))pricedLater++;
  }
  void FinishRejection(ShadowStudy a,DateTime now){
   FunnelDone(a,now);if(a.Trace==null||!StudyRules.Current(a))return;var r=RejectionRecord.Of(a,now);
   // Drawn outside the sample: it answers another question and never enters the summary of the refusals.
   if(a.Experiment==RefusalFunnel.DrawExperiment){DiagnosticsLog.Write("rejeicoes_sorteio",RejectionRecord.Header,r.Cells());return;}rejections.Add(r);DiagnosticsLog.Write("rejeicoes",RejectionRecord.Header,r.Cells());
   if(!censusFault)try{RejectionFile.Add(RejectionPath(),r);}catch(Exception e){CensusFailed(e);}
   if(rejections.Count>20000)rejections.RemoveRange(0,2000);
  }

  // Off unless the person turns it on. The source is the same one that prices the positions, and only a simulation says that this study does not disturb them.
  internal SpareQuota spare=new SpareQuota();string censusWait="";readonly QuoteLedger censusLedger=new QuoteLedger{Strict=true};
  int CriticalContracts(){return books.Values.SelectMany(b=>b.Positions).Select(p=>p.Address).Concat(queues.Values.Concat(watches.Values).Select(x=>x.Address)).Distinct(StringComparer.OrdinalIgnoreCase).Count();}
  // Why the study does not ask now. Null = it may.
  internal string CensusYields(DateTime now){
   if(!LightOn)return "desligado";if(monitoring)return "o monitor de posições está consultando";if(PublicApi.Pressed(now))return "a fonte limitou o programa há pouco";
   if(monitorFailures>0&&books.Values.Any(b=>b.Positions.Count>0))return "o monitor de posições falhou na última leitura";return spare.Refusal(now,CriticalContracts());
  }
  internal void MeasureSource(DateTime now){long sent,bad;PublicApi.DexUse(out sent,out bad);spare.See(now,sent,bad);}
  async Task FollowCensus(){
   if(censusBusy||closing||storageFault)return;if(LightOn)MeasureSource(DateTime.UtcNow);if(census.Count==0)return;censusBusy=true;try{
    var now=DateTime.UtcNow;string wait=CensusYields(now);censusWait=wait??"";if(wait!=null)foreach(var a in census)FunnelGap(a,wait=="desligado"?"a opção foi desligada":"cedeu a vez: "+wait,now);var ids=census.Where(a=>wait==null&&Rejections.Due(a,now)&&now-a.LastAttempt>=TimeSpan.FromSeconds(30)).GroupBy(a=>a.Address,StringComparer.OrdinalIgnoreCase).OrderBy(g=>g.Min(a=>a.LastAttempt)).ThenBy(g=>g.Min(a=>a.Started)).Take(30).Select(g=>g.Key).ToArray();
    var asked=new HashSet<string>(ids,StringComparer.OrdinalIgnoreCase);foreach(var a in census.Where(a=>asked.Contains(a.Address)))a.LastAttempt=now;
    var batch=new QuoteBatch();if(ids.Length>0){spare.Take(now);bool limited=false;batch=await Task.Run(()=>PublicApi.FetchSpare(ids,out limited));if(limited){spare.Limited(DateTime.UtcNow);Log("Acompanhamento leve: a fonte limitou a consulta do estudo. Ele parou, e o monitor de posições continua.");}}if(closing)return;AdvanceCensus(batch);
   }catch(Exception e){Log("Acompanhamento leve: "+e.Message);}finally{censusBusy=false;}
  }
  // Judged against the quotes of the engine, which this never changes, and against the ones this study received. The other studies do not see them.
  bool CensusMeasures(Token t){DiagnosticsLog.Quote(t,"Shadow / acompanhamento leve");ledger.See(t,false);var engine=t.Photo;censusLedger.See(t);if(engine==Photo.Older||engine==Photo.Unsure)t.Photo=engine;return !QuoteLedger.Refused(t)&&!t.Frozen;}
  void AdvanceCensus(QuoteBatch batch){
   var usable=batch.Rows.Where(CensusMeasures).ToArray();var refused=new HashSet<string>(batch.Rows.Except(usable).Select(ObservationResearch.Key),StringComparer.OrdinalIgnoreCase);
   var exact=ByPool(usable.Where(ObservationResearch.MarketQuote));var empties=EmptyPools(batch,usable);var now=DateTime.UtcNow;bool done=false;DataFollowed(exact,new HashSet<string>(batch.Requested.Except(batch.Failed,StringComparer.OrdinalIgnoreCase),StringComparer.OrdinalIgnoreCase),now,refused,empties);
   foreach(var a in census.ToArray()){
    string key=ObservationResearch.Key(a.Address,a.Pair,a.Dex);Token t,none;exact.TryGetValue(key,out t);empties.TryGetValue(key,out none);
    if(batch.Requested.Contains(a.Address))FunnelRead(a,t??none,refused.Contains(key),!batch.Failed.Contains(a.Address),now);Trace(a,t,none,batch.Requested.Contains(a.Address)&&!batch.Failed.Contains(a.Address)&&!refused.Contains(key),now);a.Apply(t,now);
    if(a.Complete){census.Remove(a);FinishRejection(a,now);done=true;}
   }
   if(done||now-censusSaved>TimeSpan.FromMinutes(1))SaveCensus();
  }
  static Dictionary<string,Token> ByPool(IEnumerable<Token> rows){return rows.GroupBy(ObservationResearch.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.OrderByDescending(t=>t.Seen).First(),StringComparer.OrdinalIgnoreCase);}
  static Dictionary<string,Token> EmptyPools(QuoteBatch batch,IEnumerable<Token> usable){return ByPool(batch.Empty.Concat(usable.Where(t=>t.Liquidity==0)));}

  // ---- Records
  internal RejectionSummary RejectionNow(){
   var mine=rejections.Where(r=>r.Engine==ObservationResearch.CurrentEngine&&r.Rules==Rejections.Version).ToArray();var known=new HashSet<string>(mine.Select(r=>r.Key),StringComparer.OrdinalIgnoreCase);
   var active=shadows.Where(a=>a.Trace!=null&&StudyRules.Current(a)).Concat(census.Where(a=>a.Experiment!=RefusalFunnel.DrawExperiment)).Select(a=>ObservationResearch.Key(a.Address,a.Pair,a.Dex)).Distinct(StringComparer.OrdinalIgnoreCase).Where(k=>!known.Contains(k)).ToArray();known.UnionWith(active);
   return RejectionSummary.Of(mine,coverage.Count(c=>c.Value.Refused&&!known.Contains(c.Key)),active.Length);
  }
  int UsedPlaces(){return Places(shadows.Where(StudyRules.Current).ToArray(),60);}
  const string CoverageHeader="pools_rejeitados,fora_da_amostra,fora_curva_ou_sem_pool,fora_sem_cotacao,fora_mc_ou_idade,fora_nota_baixa,dentro_da_amostra,com_estudo_completo,so_leve,sem_acompanhamento,ja_ficaram_sem_vaga,estudos_iniciados,estudos_com_imposto_no_inicio,estudos_com_resultado_liquido,vagas_ocupadas,vagas_liberadas_pool_vazio,leves_ativos,leves_limite,nota_mediana_completo,nota_mediana_demais,liquidez_mediana_completo,liquidez_mediana_demais,idade_mediana_completo,idade_mediana_demais";
  object[] CoverageCells(){
   var all=coverage.Values.ToArray();var inside=all.Where(c=>c.Outside==null).ToArray();var full=inside.Where(c=>c.Full).ToArray();var rest=inside.Where(c=>!c.Full).ToArray();Func<string,int> outs=name=>all.Count(c=>c.Outside==name);int out_=all.Length-inside.Length,quote=outs("Sem cotação recente"),band=outs("Acima da faixa de MC ou idade"),low=outs("Oportunidade abaixo de 20");Func<CoverageRow[],Func<CoverageRow,double?>,double?> mid=(rows,get)=>ReportMath.Median(rows.Select(get).Where(v=>v.HasValue).ToArray());
   return new object[]{all.Length,out_,out_-quote-band-low,quote,band,low,inside.Length,full.Length,rest.Count(c=>c.Light),rest.Count(c=>!c.Light),all.Count(c=>c.Refused),shadowStarted,pricedAtStart,pricedLater,UsedPlaces(),shadows.Count(Released),census.Count,CensusLimit,mid(full,c=>c.Score),mid(rest,c=>c.Score),mid(full,c=>c.Liquidity),mid(rest,c=>c.Liquidity),mid(full,c=>c.Age),mid(rest,c=>c.Age)};
  }
  void CoverageStep(DateTime now){EvolutionStep(now);if(coverage.Count==0||now-coverageSaved<TimeSpan.FromMinutes(5))return;coverageSaved=now;DiagnosticsLog.Write("shadow_cobertura",CoverageHeader,CoverageCells());}
  void WriteRejections(string stage){
   using(var w=new StreamWriter(Path.Combine(stage,"rejeicoes.csv"),false,new UTF8Encoding(true))){w.WriteLine(RejectionRecord.Header);foreach(var r in rejections)w.WriteLine(string.Join(",",r.Cells().Select(DiagnosticsLog.Cell)));}
   var s=RejectionNow();using(var w=new StreamWriter(Path.Combine(stage,"rejeicoes_resumo.csv"),false,new UTF8Encoding(true))){
    w.WriteLine("motor,regras,tipo_motivo,classificacao,pools,contratos,completo,leve,parciais");Action<string,RejectionSummary> put=(gate,x)=>{foreach(var k in RejectionSummary.Order){if(k==RejectionKind.Uncovered&&gate!="Todos")continue;w.WriteLine(string.Join(",",new object[]{ObservationResearch.CurrentEngine,Rejections.Version,gate,Rejections.Name(k),x.Count(k),k==RejectionKind.Uncovered?(object)null:x.Pools.Where(r=>r.Value==k).Select(r=>r.CA).Distinct(StringComparer.OrdinalIgnoreCase).Count(),x.Count(k,false),x.Count(k,true),x.Pools.Count(r=>r.Value==k&&r.Partial)}.Select(DiagnosticsLog.Cell)));}};
    put("Todos",s);foreach(var g in s.Pools.GroupBy(r=>r.Gate??"").OrderByDescending(g=>g.Count()))put(g.Key,RejectionSummary.Of(g,0,0));}
   using(var w=new StreamWriter(Path.Combine(stage,"rejeicoes_filtros.csv"),false,new UTF8Encoding(true))){w.WriteLine("motor,regras,filtro,filtro_de_seguranca,pools,com_desfecho,oportunidades_perdidas,perdidas_pct,potencialmente_executaveis,risco_seguranca,movimento_extremo,alta_maxima_mediana_pct,tempo_ate_alta_mediano_min,queda_maxima_mediana_pct,resultados_estrategia_fixa,ganhos_estrategia_fixa,media_estrategia_fixa_pct,intervalo95_de,intervalo95_ate,contratos_sem_imposto,media_sem_imposto_pct,sem_imposto_de,sem_imposto_ate,leitura");foreach(var f in FilterRow.Of(s.Pools))w.WriteLine(string.Join(",",new object[]{ObservationResearch.CurrentEngine,Rejections.Version,f.Name,f.Protects,f.Pools,f.Settled,f.Lost,f.LostPct,f.Executable,f.Security,f.Extreme,f.Peak,f.PeakMin,f.Fall,f.Measured,f.Wins,f.Result,f.Mean.Low,f.Mean.High,f.Free.N,f.Free.Value,f.Free.Low,f.Free.High,f.Reading}.Select(DiagnosticsLog.Cell)));}
   using(var w=new StreamWriter(Path.Combine(stage,"shadow_cobertura.csv"),false,new UTF8Encoding(true))){w.WriteLine(CoverageHeader);w.WriteLine(string.Join(",",CoverageCells().Select(DiagnosticsLog.Cell)));}WriteEvolution(stage);
  }

  // ---- Screen
  Control BuildRejections(){rejectGrid=G("Qualidade da rejeição","Pools","Parte","Estudo completo","Acompanhamento leve","O que quer dizer").Widths(225,65,55,85,110,445).Right(1,2,3,4);rejectGrid.Fixed=true;rejectNote=L("");rejectNote.MaximumSize=new Size(Theme.S(1300),0);return Stack(Frame(rejectGrid),Strip(rejectNote));}
  Control BuildFilters(){filterGrid=G("Filtro que rejeitou","Pools","Perdidas","Executáveis","Alta máx. mediana","Tempo até a alta","Estratégia fixa","Sem imposto","Leitura").Widths(230,50,75,80,115,105,100,85,370).Right(1,2,3,4,5,6,7);filterGrid.Empty="Nenhum acompanhamento terminou ainda.";filterNote=L("");filterNote.MaximumSize=new Size(Theme.S(1300),0);return Stack(Frame(filterGrid),Strip(PrefToggle("Acompanhar também os rejeitados sem vaga (experimental, consulta a DEX Screener)",()=>Prefs.LightFollow,on=>{Prefs.LightFollow=on;RenderFilters();})),Strip(filterNote));}
  void RenderFilters(){
   if(filterGrid==null||!Showing("Laboratório")||labPages.Index!=10)return;var s=RejectionNow();filterGrid.Sync(FilterRows(s.Pools));
   filterNote.Text=s.Pools.Length+" pools rejeitados com duas horas completas nos últimos "+RejectionFile.Keep+" dias. Em azul, filtros de segurança ou de dado que falta. A alta máxima não é lucro que poderia ter sido ganho. A estratégia fixa vende no stop, no alvo confirmado ou depois de duas horas, com os custos, e só existe para os estudos completos com imposto conhecido. Este quadro não muda nenhum filtro. Acompanhamento sem vaga: "+(!Prefs.LightFollow?"desligado, nenhuma consulta a mais.":censusWait==""?"ligado, no máximo uma consulta por minuto.":"em espera, "+censusWait+".");
  }
  internal static List<GridRow> FilterRows(IEnumerable<RejectionRecord> pools){
   return FilterRow.Of(pools).Select(f=>new GridRow(f.Name,f.Name,f.Pools,f.Settled==0?Fmt.None:f.Lost+" ("+Fmt.Pct(f.LostPct,0)+")",f.Executable,Fmt.Change(f.Peak),f.PeakMin.HasValue?Fmt.Age(f.PeakMin):Fmt.None,f.Result.HasValue?Fmt.Change(f.Result):Fmt.None,Fmt.Change(f.Free.Value),f.Reading).Tint(0,f.Protects?Theme.Cyan:Theme.Text).Tint(2,Theme.Amber).Tint(4,Theme.Text2).Tint(5,Theme.Text2).Tint(6,Sign(f.Result)).Tint(7,Theme.Text2).Tint(8,Theme.Text2)
    .Tip(0,f.Protects?"Filtro de segurança ou de dado que falta.":"Filtro de mercado ou de estratégia.").Tip(2,"Pools que alcançaram ganho líquido estimado, sobre os "+f.Settled+" com desfecho conhecido.").Tip(4,"Mediana da maior alta bruta vista em duas horas. Não é lucro: ninguém sabe na hora que aquele é o topo.").Tip(6,"Média de "+f.Measured+" resultados líquidos com stop, alvo confirmado ou prazo de duas horas, depois dos custos."+(f.Mean.Low.HasValue?" Intervalo de 95%: "+Fmt.Change(f.Mean.Low)+" a "+Fmt.Change(f.Mean.High)+".":"")).Tip(7,"A mesma estratégia sem o imposto do token, em "+f.Free.N+" contratos: o melhor caso possível quando o imposto era desconhecido.").Tip(8,f.Reading)).ToList();
  }
  static Color RejectionTint(RejectionKind k){return k==RejectionKind.Correct||k==RejectionKind.Probable?Theme.Green:k==RejectionKind.Security?Theme.Red:k==RejectionKind.Executable||k==RejectionKind.Hypothetical?Theme.Amber:Theme.Text3;}
  internal static List<GridRow> RejectionRows(RejectionSummary s){return RejectionSummary.Order.Select(k=>new GridRow(k.ToString(),Rejections.Name(k),s.Count(k),s.Total==0?Fmt.None:Fmt.Pct(100.0*s.Count(k)/s.Total,0),k==RejectionKind.Uncovered?Fmt.None:s.Count(k,false).ToString(),k==RejectionKind.Uncovered?Fmt.None:s.Count(k,true).ToString(),Rejections.About(k)).Tint(0,RejectionTint(k)).Tint(5,Theme.Text2).Tip(5,Rejections.About(k))).ToList();}
  void RenderRejections(){
   if(rejectGrid==null)return;var s=RejectionNow();rejectGrid.Sync(RejectionRows(s));
   rejectNote.Text=s.Pools.Length+" pools de "+s.Contracts+" contratos com duas horas completas nos últimos "+RejectionFile.Keep+" dias, "+s.Running+" em andamento"+(s.Repeated>0?". "+s.Repeated+" estudos repetidos do mesmo pool não contam":"")+". As partes descrevem esta amostra e não são taxa de acerto. Nenhuma categoria muda as compras."+(s.Pools.Length<30?" Amostra pequena.":"")+(censusFault?" Gravação indisponível: "+censusIssue+".":"");
  }
  static ReportSection RejectionSection(RejectionSummary s){
   var r=new ReportSection("Qualidade das rejeições","Classificação","Pools","Estudo completo","Acompanhamento leve");foreach(var k in RejectionSummary.Order.Where(k=>s.Count(k)>0))r.Row(Rejections.Name(k),s.Count(k),k==RejectionKind.Uncovered?0:s.Count(k,false),k==RejectionKind.Uncovered?0:s.Count(k,true));
   return r.Note(s.Pools.Length==0?"Nenhum acompanhamento terminou no período.":"Cada pool conta uma vez: "+s.Pools.Length+" pools de "+s.Contracts+" contratos, em "+s.Studies+" estudos. Os números descrevem esta amostra e não são taxa de acerto das rejeições. Valorização posterior não é lucro perdido: só a categoria \"Oportunidade potencialmente executável\" reúne segurança aprovada, custos conhecidos e alvo confirmado, e mesmo ela é uma estimativa."+(s.Pools.Length<30?" Amostra pequena.":""));
  }
 }
}
