using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Evolution between versions and readiness for larger entries. Only reads: wallets, records of positions, refusals and the permanent history.
 public partial class MainForm {
  internal IHistory EvoSource; // only the tests set it
  // The operations of the permanent history, read in the background a piece at a time. Until the first reading ends, the wallets answer alone.
  readonly Dictionary<string,OperationFact> evoFacts=new Dictionary<string,OperationFact>(StringComparer.Ordinal);readonly System.Runtime.CompilerServices.ConditionalWeakTable<Trade,string> evoIds=new System.Runtime.CompilerServices.ConditionalWeakTable<Trade,string>();long evoSeq;bool evoReading,evoReady;DateTime evoRead;
  IHistory EvoHistory{get{return EvoSource??(IHistory)journal;}}
  internal async Task ReadEvolution(){
   if(evoReading||closing||journal==null||!journal.Store.Loaded)return;long last=journal.Store.LastSeq,after=evoSeq;if(evoReady&&last==after)return;evoReading=true;evoRead=DateTime.UtcNow;
   try{var store=journal.Store;var list=await Task.Run(()=>store.Read(new HistoryFilter{Types=new[]{History.Operation}},null,after).Select(e=>new{e.Seq,Fact=OperationFact.Of(e)}).ToArray());if(closing)return;foreach(var x in list){LearnEvolution(x.Fact);last=Math.Max(last,x.Seq);}evoSeq=last;evoReady=true;}
   catch(Exception e){Log("Evolução: o histórico permanente não foi lido ("+e.GetType().Name+"). As carteiras continuam sendo a fonte.");}finally{evoReading=false;}
   if(!closing){evoStamp=null;RenderEvolution();}
  }
  internal void LearnEvolution(OperationFact f){if(f!=null&&!string.IsNullOrEmpty(f.Id))evoFacts[f.Id]=f;}
  void EvolutionStep(DateTime now){if(now-evoRead>TimeSpan.FromMinutes(5)){var run=ReadEvolution();}}
  ComboBox evoKind;Grid evoGroups,evoRows,sizeChecks,sizeRows;RichTextBox evoText;Label evoNote,sizeNote;string evoPick,evoStamp;bool evoFilling;List<EvoGroup> evoShown=new List<EvoGroup>();
  static readonly EvoKind[] EvoKinds={EvoKind.Build,EvoKind.Engine,EvoKind.Strategy,EvoKind.Cohort};
  readonly Dictionary<string,string> evoConfigs=new Dictionary<string,string>(StringComparer.Ordinal); // identity of the parameters and their text

  // ---- What enters the comparison
  static string EvoConfig(string key){return string.IsNullOrEmpty(key)?"":History.Hash(key,12);}
  // One build alone in that hour. In an hour with an update, the time alone does not tell who did it.
  Dictionary<long,string> BuildHours(){return stability.Data.Hours.Where(h=>h.Builds.Count==1).GroupBy(h=>h.Hour.ToUniversalTime().Ticks/TimeSpan.TicksPerHour).ToDictionary(g=>g.Key,g=>g.First().Builds[0]);}
  internal List<EvoItem> EvoItems(string wallet){
   Book b;if(!books.TryGetValue(wallet,out b))return new List<EvoItem>();var byId=new Dictionary<string,TradeSheet>(StringComparer.Ordinal);foreach(var s in SheetsOf(wallet)){if(s.Id!=null)byId[s.Id]=s;byId[s.Address+"|"+s.Closed.ToUniversalTime().Ticks/TimeSpan.TicksPerSecond]=s;if(s.Facts!=null&&!string.IsNullOrEmpty(s.Facts.Config))evoConfigs[EvoConfig(s.Facts.Config)]=s.Facts.Config;}
   var sales=new Dictionary<string,Trade>(StringComparer.Ordinal);foreach(var t in b.History.Where(t=>t.OutcomePnl.HasValue)){if(t.PositionId!=null)sales[t.PositionId]=t;sales[t.Address+"|"+t.Time.ToUniversalTime().Ticks/TimeSpan.TicksPerSecond]=t;}
   Func<OperationFact,EvoExtra> extra=f=>{
    string at=f.Address+"|"+f.At.Ticks/TimeSpan.TicksPerSecond;TradeSheet s;Trade t;if(string.IsNullOrEmpty(f.PositionId)||!byId.TryGetValue(f.PositionId,out s))byId.TryGetValue(at,out s);if(string.IsNullOrEmpty(f.PositionId)||!sales.TryGetValue(f.PositionId,out t))sales.TryGetValue(at,out t);if(s==null&&t==null)return null;
    CostSheet i=t==null?s.EntryCosts:t.EntryCosts,o=t==null?s.ExitCosts:t.ExitCosts;var x=new EvoExtra{BestNet=t!=null?t.BestNet:s.BestNet,SourceGap=t==null?null:t.SourceGapPct};if(i!=null&&o!=null){x.Slip=i.Slip+o.Slip;x.Impact=i.Impact+o.Impact;x.ExitGross=o.Gross;}
    if(s!=null&&!s.Rebuilt){x.EntryLiquidity=s.EntryLiquidity;x.LowLiquidity=s.LowLiquidity;x.ExitLiquidity=s.ExitLiquidity;x.SellTax=s.SellTax;x.BuyTax=s.Facts==null?null:s.Facts.BuyTax;x.Gas=s.Gas;x.Fee=s.Fee;x.SlipPct=s.Slip;}return x;};
   var live=new Dictionary<string,double?>(StringComparer.OrdinalIgnoreCase);foreach(var p in b.Positions)live[wallet+"|"+(p.PositionId??p.Address)]=RiskValue(p);
   var facts=WalletFacts(wallet,b,byId).ToList();
   // The wallet is the money. The permanent history says which version made each trade, and brings what the wallet no longer has. The identity of a trade is the same in both.
   if(evoFacts.Count>0){
    var mine=new HashSet<string>(StringComparer.Ordinal);var numbers=new HashSet<string>(StringComparer.Ordinal);
    foreach(var f in facts){mine.Add(f.Id);if(f.PositionId!="")numbers.Add(f.PositionId);OperationFact known;if(evoFacts.TryGetValue(f.Id,out known)){string build=f.Run.Build,text=null;evoConfigs.TryGetValue(f.Run.Config??"",out text);f.Run=known.Run.Copy();if(f.Run.Build=="")f.Run.Build=build;if(text!=null&&!string.IsNullOrEmpty(f.Run.Config))evoConfigs[f.Run.Config]=text;}else if(journal!=null&&f.At>=sessionStarted)f.Run=journal.Now;}
    facts.AddRange(evoFacts.Values.Where(f=>f.Wallet==wallet&&!mine.Contains(f.Id)&&(f.PositionId==""||!numbers.Contains(f.PositionId))));
   }
   return Evolution.Items(facts,live,extra);
  }
  // Without the permanent history: the trades of the wallet, with the build that the record of the position or the hour proves. Unknown stays empty.
  IEnumerable<OperationFact> WalletFacts(string wallet,Book b,Dictionary<string,TradeSheet> sheetOf){
   var hours=BuildHours();var open=b.Positions.Where(p=>p.PositionId!=null).ToDictionary(p=>p.PositionId,p=>p.Facts==null?null:p.Facts.Config,StringComparer.Ordinal);
   foreach(var t in b.History){
    var at=t.Time.ToUniversalTime();string build;hours.TryGetValue(at.Ticks/TimeSpan.TicksPerHour,out build);TradeSheet s=null;if(t.PositionId==null||!sheetOf.TryGetValue(t.PositionId,out s))if(t.OutcomePnl.HasValue)sheetOf.TryGetValue(t.Address+"|"+at.Ticks/TimeSpan.TicksPerSecond,out s);
    if(t.OutcomePnl.HasValue&&s!=null&&!string.IsNullOrEmpty(s.Build))build=s.Build;string config=s!=null&&s.Facts!=null?s.Facts.Config:null;if(config==null&&t.PositionId!=null)open.TryGetValue(t.PositionId,out config);
    yield return new OperationFact{Id=evoIds.GetValue(t,x=>HistoryKeeper.Of(wallet,x,new RunContext()).Id),PositionId=t.PositionId??"",Wallet=wallet,Symbol=t.Symbol,Address=t.Address,Pair=t.Pair,Strategy=t.Strategy,Profile=t.EntryProfile,Origin=History.FromWallet,Run=new RunContext{Build=build??"",Engine=t.Engine??"Legado",Config=EvoConfig(config)},At=at,Buy=t.Side==Ledger.Purchase,Final=t.OutcomePnl.HasValue,Amount=t.Amount,Pnl=t.Pnl,PositionPnl=t.OutcomePnl,Costs=t.Costs==null?(double?)null:t.Costs.Total(),PlannedPrice=t.PlannedPrice,FillPrice=t.FillPrice,DelayMs=t.DelayMs,QuoteAgeMs=t.QuoteAgeMs};
   }
  }
  // Hours by version, as the permanent history proves them. Without it only the hours with a single build are known, and only by build.
  internal WatchedHour[] EvoWatch(){
   if(EvoHistory!=null)return EvoHistory.Observed.Select(h=>new WatchedHour{Hour=h.Hour,Build=h.Build,Engine=h.Engine,Config=h.Config,Cohort=h.Cohort,Up=h.UpSeconds,Valid=h.ValidSeconds,Interruptions=h.Interruptions}).ToArray();
   return stability.Data.Hours.Where(h=>h.Builds.Count==1).Select(h=>new WatchedHour{Hour=h.Hour.ToUniversalTime(),Build=h.Builds[0],Up=h.UpSeconds,Valid=h.ValidSeconds,Interruptions=h.Interruptions}).ToArray();
  }
  static Func<EvoKind,string,Watched> WatchBy(WatchedHour[] all){return (kind,name)=>Watched.Of(all.Where(h=>Evolution.NameOf(new RunContext{Build=h.Build,Engine=h.Engine,Config=h.Config,Cohort=h.Cohort},kind)==name));}
  // The parameters without the name of the engine, so that two engines can be matched. Null when the text of one of them is not known.
  string[] PlainOf(EvoGroup g){var list=new List<string>();foreach(var c in g.Configs){string text;if(!evoConfigs.TryGetValue(c,out text))return null;int i=text.IndexOf('|');list.Add(i<0?text:text.Substring(i));}return g.Configs.Length==0?null:list.Distinct().ToArray();}
  internal List<EvoGroup> EvoGroupsOf(string wallet,EvoKind kind,List<EvoItem> items=null){
   var all=Evolution.Groups(items??EvoItems(wallet),kind,wallet,WatchBy(EvoWatch()));
   foreach(var g in all){
    g.Plain=PlainOf(g);
    // The refusals of the same time and engine. One vote for each pool, complete studies only, so that the two sides are measured alike.
    var r=RejectionSummary.Of(rejections.Where(x=>x.Rules==Rejections.Version&&(kind==EvoKind.Build?x.Build==g.Name:kind==EvoKind.Engine?x.Engine==g.Name:x.Started.ToUniversalTime()>=g.From&&x.Started.ToUniversalTime()<=g.To)),0,0).Pools;
    g.Refused=r.Length;g.RefusedLost=r.Count(x=>x.Value==RejectionKind.Hypothetical||x.Value==RejectionKind.Executable);g.RefusedSettled=g.RefusedLost+r.Count(x=>x.Value==RejectionKind.Correct||x.Value==RejectionKind.Probable||x.Value==RejectionKind.Security);g.Market=Sampling.Mean(r.Where(x=>!x.Light&&x.Raw120.HasValue).Select(x=>new KeyValuePair<string,double>(x.CA,Math.Min(200,x.Raw120.Value))),95);
   }return all;
  }
  Dictionary<string,double> CausesOf(string wallet,EvoGroup g){
   var d=new Dictionary<string,double>();if(g==null||g.Closed.Length==0)return d;var ids=new HashSet<string>(g.Closed.Select(i=>i.Contract+"|"+i.Closed.Ticks/TimeSpan.TicksPerSecond),StringComparer.OrdinalIgnoreCase);
   var set=SheetsOf(wallet).Where(s=>s.NetPct<0&&ids.Contains(s.Address+"|"+s.Closed.ToUniversalTime().Ticks/TimeSpan.TicksPerSecond)).ToArray();foreach(var s in set)foreach(var c in TradeCauses.Of(s).Where(c=>c.Nature==Basis.Fact)){double v;d.TryGetValue(c.Name,out v);d[c.Name]=v+100.0/g.Closed.Length;}return d;
  }
  List<string> EvoChanges(EvoComparison c){
   if(c.Before==null)return new List<string>();var list=new List<string>();
   if(EvoHistory!=null&&evoFacts.Count>0)foreach(var m in EvoHistory.Marks.Where(m=>m.When>c.Before.From&&m.When<=c.Now.To).Reverse().Take(8).Reverse())list.Add(m.When.ToLocalTime().ToString("dd/MM/yyyy HH:mm")+": "+(m.Before.Build!=m.After.Build?"build "+(m.Before.Build==""?"não registrada":m.Before.Build)+" para "+m.After.Build+". ":"")+m.Changes+" "+m.Justification);
   if(list.Count>0)return list;string a=null,b=null;if(c.Before.Closed.Length>0)evoConfigs.TryGetValue(c.Before.Closed.Last().First.Config??"",out a);if(c.Now.Closed.Length>0)evoConfigs.TryGetValue(c.Now.Closed.Last().First.Config??"",out b);return EvolutionReport.Changes(a,b);
  }
  // The conditions in use now. Without the permanent history the wallet only knows engine and parameters.
  internal string ActiveCohort(){if(journal!=null&&!string.IsNullOrEmpty(journal.Now.Cohort))return journal.Now.Cohort;return Evolution.NameOf(new RunContext{Engine=ObservationResearch.CurrentEngine,Config=EvoConfig(ReplayKey())},EvoKind.Cohort);}
  // The active cohort only, even when it has nothing yet: another set of parameters says nothing about larger entries with this one.
  internal SizeReadiness SizeOf(string wallet,List<EvoItem> items=null){
   string cohort=ActiveCohort();var all=items??EvoItems(wallet);var g=Evolution.Groups(all,EvoKind.Cohort,wallet,WatchBy(EvoWatch())).FirstOrDefault(x=>x.Name==cohort);var mine=g==null?new EvoItem[0]:g.Closed;var watch=g!=null?g.Watch:WatchBy(EvoWatch())(EvoKind.Cohort,cohort);
   return SizeReadiness.Of(mine,(double)amount.Value,InitialCash(wallet),(double)exposure.Value,(double)ddLimit.Value,watch,cohort,all.Count(i=>i.Done&&i.Wallet==wallet)-mine.Length);
  }
  internal List<ReportSection> EvoReport(string wallet,EvoComparison c,List<EvoItem> items){
   var known=RejectionNow().Pools;return EvolutionReport.Sections(c,EvoChanges(c),EvolutionReport.Persistent(c,CausesOf(wallet,c.Now),CausesOf(wallet,c.Before)),FilterRow.Of(known),RuleResult.Of(sheets.Where(s=>s.Wallet==wallet)),SizeOf(wallet,items));
  }
  static string EvoWords(IEnumerable<ReportSection> all){
   var b=new StringBuilder();foreach(var s in all){b.Append(s.Title.ToUpper(CultureInfo.GetCultureInfo("pt-BR"))+"\n");foreach(var r in s.Rows)b.Append(string.Join(", ",s.Columns.Select((c,i)=>i==0?r[0]:c.ToLowerInvariant()+" "+r[i]))+"\n");foreach(var n in s.Notes)b.Append(n+"\n");b.Append("\n");}return b.ToString().TrimEnd();
  }

  // ---- Screens
  Control BuildEvolution(){
   evoKind=Choice("Builds","Motores","Estratégias","Coortes");evoKind.SelectedIndex=0;evoKind.SelectedIndexChanged+=delegate{evoPick=evoStamp=null;RenderEvolution();};
   evoGroups=G("Versão","Período","Encerradas","Contratos","Abertas","Atravessaram","Retorno","Acertos","PnL realizado","Cobertura","Comparada com","Leitura").Widths(110,150,60,60,55,75,65,60,75,65,110,150).Right(2,3,4,5,6,7,8,9);evoGroups.Empty="Nenhuma operação nesta carteira.";
   evoGroups.SelectionChanged+=delegate{if(evoFilling||evoGroups.SelectedRows.Count==0||!evoGroups.Focused)return;evoPick=Convert.ToString(evoGroups.SelectedRows[0].Tag);ShowEvolution();};
   evoRows=G("Indicador","Antes","Agora","Diferença","Leitura").Widths(215,85,85,80,175).Right(1,2,3);evoRows.Fixed=true;evoRows.Empty="Escolha uma versão com outra anterior.";evoText=R();evoNote=L("");evoNote.MaximumSize=new Size(Theme.S(1300),0);
   return Stack(new Deck(true,8).AddFixed(Frame(evoGroups),190,130).Add(new Deck(false,8).Add(Frame(evoRows),1.35,430).Add(Frame(evoText,8),1,320),1,200),Strip(new Picker(evoKind,190,"Comparar")),Strip(evoNote));
  }
  static Color EvoTint(EvoVerdict v){return v==EvoVerdict.Better?Theme.Green:v==EvoVerdict.Worse?Theme.Red:v==EvoVerdict.Unclear?Theme.Text:v==EvoVerdict.Descriptive?Theme.Text3:Theme.Amber;}
  internal static List<GridRow> EvoRowsOf(EvoComparison c){return EvolutionReport.Ordered(c).Select(r=>new GridRow(r.Key,r.Name,r.Before,r.Now,r.Difference,Evolution.Label(r.Verdict)).Tint(1,Theme.Text2).Tint(3,Theme.Text2).Tint(4,EvoTint(r.Verdict)).Tip(0,r.Why).Tip(4,r.Why)).ToList();}
  List<EvoItem> evoCache;
  void RenderEvolution(){
   if(evoGroups==null||!Showing("Laboratório")||labPages.Index!=8)return;EvolutionStep(DateTime.UtcNow);string w=BookName();string stamp=w+"|"+evoKind.SelectedIndex+"|"+book.History.Count+"|"+book.Positions.Count+"|"+sheets.Count+"|"+rejections.Count+"|"+DateTime.UtcNow.Ticks/TimeSpan.TicksPerMinute/5;if(stamp==evoStamp)return;evoStamp=stamp;
   evoCache=EvoItems(w);evoShown=EvoGroupsOf(w,EvoKinds[Math.Max(0,evoKind.SelectedIndex)],evoCache);
   evoFilling=true;evoGroups.Sync(Enumerable.Reverse(evoShown).Select(g=>{var c=Evolution.Compare(g,Evolution.Previous(evoShown,g));var pct=c.Rows.FirstOrDefault(r=>r.Key=="retorno");double paid=g.Closed.Sum(i=>i.Bought);double? back=paid>0?(double?)(g.Net/paid*100):null;
    return new GridRow(g.Name,g.Name,g.Closed.Length==0?Fmt.None:g.From.ToLocalTime().ToString("dd/MM HH:mm")+" a "+g.To.ToLocalTime().ToString("dd/MM HH:mm"),g.Closed.Length,g.Contracts,g.Open,g.Crossed,Fmt.Change(back),g.Closed.Length==0?Fmt.None:Fmt.Pct(100.0*g.Closed.Count(i=>i.Net>0)/g.Closed.Length,0),Fmt.Signed(g.Realized),Fmt.Pct(g.Coverage,0),c.Before==null?"nenhuma":c.Before.Name,Evolution.Label(c.Verdict)).Key(1,g.From.Ticks).Tint(1,Theme.Text2).Tint(6,Sign(back)).Tint(8,Sign(g.Realized)).Tint(10,Theme.Text2).Tint(11,EvoTint(c.Verdict)).Tip(6,"Soma dos resultados dividida pela soma dos valores investidos.").Tip(8,"Todas as vendas feitas nesta versão, também as parciais.").Tip(11,c.Why);}).ToArray());
   if(!evoShown.Any(g=>g.Name==evoPick)){var last=evoShown.LastOrDefault(g=>g.Closed.Length>0)??evoShown.LastOrDefault();evoPick=last==null?null:last.Name;}evoGroups.Mark(evoPick);evoFilling=false;ShowEvolution();
   evoNote.Text="Carteira exibida: "+Names.Label(w)+". Cada versão é comparada com a anterior que tem operações"+(evoShown.Count>0&&evoShown[0].Kind==EvoKind.Strategy?", e cada estratégia com a de maior amostra":"")+". Uma conclusão exige "+Evolution.Enough+" contratos, "+Evolution.MinDays*24+" h observadas com os serviços funcionando e operações em "+Evolution.MinDays+" dias, de cada lado. "+(evoFacts.Count==0?"Fonte: histórico da carteira. Builds antigas podem aparecer como não registradas.":"Fonte: carteira e histórico permanente.");
  }
  void ShowEvolution(){var g=evoShown.FirstOrDefault(x=>x.Name==evoPick);if(g==null){evoRows.Sync(new GridRow[0]);SetText(evoText,"Sem operações para comparar nesta carteira.");return;}var c=Evolution.Compare(g,Evolution.Previous(evoShown,g));evoRows.Sync(EvoRowsOf(c));SetText(evoText,EvoWords(EvoReport(BookName(),c,evoCache)));}

  Control BuildSize(){
   sizeChecks=G("Critério","Situação","Exigido","Leitura").Widths(170,330,330,130);sizeChecks.Fixed=true;sizeRows=G("Entrada simulada","Posições","Custo mediano","Impacto mediano","Maior impacto na saída","Saída fácil","Resultado estimado","Cabe na exposição","Leitura").Widths(100,65,85,95,125,80,110,105,330).Right(1,2,3,4,5,6);sizeRows.Fixed=true;sizeNote=L("");sizeNote.MaximumSize=new Size(Theme.S(1300),0);
   return Stack(new Deck(true,8).AddFixed(Frame(sizeRows),200,190).Add(Frame(sizeChecks),1,150),Strip(sizeNote));
  }
  static string SizeText(SizeState s){return s==SizeState.Meets?"Atende":s==SizeState.Fails?"Não atende":"Dados insuficientes";}
  static Color SizeTint(SizeState s){return s==SizeState.Meets?Theme.Green:s==SizeState.Fails?Theme.Red:Theme.Amber;}
  internal static List<GridRow> SizeRowsOf(SizeReadiness s){return s.Rows.Select(r=>new GridRow(r.Amount,Fmt.Money(r.Amount),r.N,Fmt.Pct(r.CostPct,2),Fmt.Pct(r.ImpactPct,2),Fmt.Pct(r.WorstExitImpact,2),Fmt.Pct(r.EasyExitPct,0),Fmt.Change(r.Return),r.Fits?"Sim":"Não",r.Reading).Tint(6,Theme.Text2).Tint(7,r.Fits?Theme.Text:Theme.Red).Tint(8,r.Reading.StartsWith("Pode",StringComparison.Ordinal)?Theme.Green:Theme.Text2).Tip(5,"Posições em que vender tudo na menor liquidez vista moveria o preço em até "+SizeReadiness.ExitImpact+"%.").Tip(6,"Estimativa: mesmas compras e vendas, só com os custos de outro valor. Um valor diferente também mudaria os momentos de saída.").Tip(8,r.Reading)).ToList();}
  internal static List<GridRow> SizeChecksOf(SizeReadiness s){return s.Common.Concat(s.Rows.SelectMany(r=>r.Amount>s.Current?r.Checks.Select(c=>new SizeCheck{Name=c.Name+", "+Fmt.Money(r.Amount),Value=c.Value,Need=c.Need,State=c.State}):new SizeCheck[0])).Select(c=>new GridRow(c.Name,c.Name,c.Value,c.Need,SizeText(c.State)).Tint(1,Theme.Text2).Tint(2,Theme.Text3).Tint(3,SizeTint(c.State))).ToList();}
  void RenderSize(){
   if(sizeRows==null||!Showing("Laboratório")||labPages.Index!=9)return;string w=BookName();var s=SizeOf(w);sizeRows.Sync(SizeRowsOf(s));sizeChecks.Sync(SizeChecksOf(s));sizeNote.Text=s.Verdict+" Carteira exibida: "+Names.Label(w)+(ActiveBookNames().Contains(w)?"":", que o agente não usa agora")+". Coorte ativa: "+s.Cohort+", com "+s.Positions+(s.Positions==1?" posição encerrada":" posições encerradas")+". Este quadro só informa: o valor em uso continua "+Fmt.Money(s.Current)+" e nenhum resultado aqui entra no PnL.";
  }

  // ---- Reports and export
  IEnumerable<string> EvoWallets(){return books.Where(b=>b.Value.History.Any(t=>t.OutcomePnl.HasValue)).Select(b=>b.Key).OrderBy(x=>x,StringComparer.Ordinal);}
  // Short form for the automatic report: the newest build of each wallet in use against the one before it.
  internal IEnumerable<ReportSection> EvoSections(){
   var s=new ReportSection("Evolução entre builds","Carteira","Antes","Agora","Contratos antes","Contratos agora","Leitura");var notes=new List<string>();
   foreach(var w in EvoWallets()){var all=EvoGroupsOf(w,EvoKind.Build);var g=all.LastOrDefault(x=>x.Closed.Length>0);if(g==null)continue;var c=Evolution.Compare(g,Evolution.Previous(all,g));s.Row(Names.Label(w),c.Before==null?"nenhuma":c.Before.Name,g.Name,c.Before==null?0:c.Before.Contracts,g.Contracts,Evolution.Label(c.Verdict));notes.Add(Names.Label(w)+": "+c.Why);foreach(var v in new[]{EvoVerdict.Better,EvoVerdict.Worse}){var r=c.Of(v).Select(x=>x.Name.ToLowerInvariant()).ToArray();if(r.Length>0)notes.Add(Names.Label(w)+", "+(v==EvoVerdict.Better?"melhorou":"piorou")+": "+string.Join("; ",r)+".");}}
   if(s.Rows.Count==0)s.Note("Nenhuma posição encerrada para comparar.");foreach(var n in notes)s.Note(n);s.Note("O relatório completo está no Laboratório, em Evolução, e no diagnóstico exportado (evolucao.txt).");yield return s;
   var f=FilterRow.Of(RejectionNow().Pools).Where(x=>!x.Protects&&x.Measured>=FilterRow.Enough).ToArray();if(f.Length==0)yield break;var t=new ReportSection("Filtros de mercado: resultado hipotético dos rejeitados","Filtro","Pools","Perdidas","Média líquida","Leitura");foreach(var x in f)t.Row(x.Name,x.Pools,x.Lost,Fmt.Change(x.Result),x.Reading);yield return t.Note("Resultado do Shadow com stop, alvo confirmado ou prazo de duas horas. Não é PnL.");
  }
  // Called inside the cut of the export, so that it shows the same moment as the other files.
  internal void WriteEvolution(string stage){
   var text=new StringBuilder("EVOLUÇÃO ENTRE VERSÕES. PAPER MODE: resultados simulados, sem dinheiro real.\r\nBuild "+BuildNumber+", motor "+ObservationResearch.CurrentEngine+". Fonte: "+(evoFacts.Count==0?"histórico das carteiras":"carteiras e histórico permanente")+".\r\n\r\n");
   using(var w=new StreamWriter(Path.Combine(stage,"evolucao.csv"),false,new UTF8Encoding(true)))using(var z=new StreamWriter(Path.Combine(stage,"tamanho_entrada.csv"),false,new UTF8Encoding(true))){
    w.WriteLine("carteira,tipo,antes,agora,indicador,valor_antes,valor_agora,diferenca,contratos_antes,contratos_agora,leitura,explicacao");z.WriteLine("carteira,coorte_ativa,posicoes_de_outras_coortes,horas_validas,entrada_usd,valor_em_uso,posicoes,custo_mediano_pct,impacto_mediano_pct,maior_impacto_saida_pct,saida_facil_pct,resultado_estimado_pct,cabe_na_exposicao,leitura");
    foreach(var name in EvoWallets()){
     var items=EvoItems(name);foreach(var kind in EvoKinds){var all=EvoGroupsOf(name,kind,items);foreach(var g in all.Where(g=>g.Closed.Length>0)){var c=Evolution.Compare(g,Evolution.Previous(all,g));foreach(var r in c.Rows)w.WriteLine(string.Join(",",new object[]{name,Evolution.Label(kind),c.Before==null?"":c.Before.Name,g.Name,r.Name,r.Before,r.Now,r.Difference,r.BeforeN,r.NowN,Evolution.Label(r.Verdict),r.Why}.Select(DiagnosticsLog.Cell)));if(kind==EvoKind.Build&&g==all.Last(x=>x.Closed.Length>0))text.Append(EvoWords(EvoReport(name,c,items)).Replace("\n","\r\n")+"\r\n\r\n");}}
     var s=SizeOf(name,items);foreach(var r in s.Rows)z.WriteLine(string.Join(",",new object[]{name,s.Cohort,s.Elsewhere,s.ValidHours,r.Amount,s.Current,r.N,r.CostPct,r.ImpactPct,r.WorstExitImpact,r.EasyExitPct,r.Return,r.Fits,r.Reading}.Select(DiagnosticsLog.Cell)));
    }}
   File.WriteAllText(Path.Combine(stage,"evolucao.txt"),text.ToString(),new UTF8Encoding(true));
  }
 }
}
