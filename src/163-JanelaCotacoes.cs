using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The price of the pool, read on BNB Chain by the experimental access. It is another origin than DEX Screener: it comes from the reserves, and never from an index.
 public sealed class PoolPrice {public AssetKey Asset;public double? Price,Liquidity;public string Why,Node,Format;public AskIssue Issue;public long? Block;public DateTime? BlockAt;public DateTime At;public bool Ok{get{return Price>0;}}}
 public static class PoolPriceReader {
  public const double Late=15; // seconds of the block. A late node does not say the price of now
  public static PoolPrice Read(AssetKey a,bool other){
   var r=new PoolPrice{Asset=a};Func<AskIssue,string,PoolPrice> no=(i,why)=>{r.Issue=i;r.Why=why;r.At=DateTime.UtcNow;return r;};const string study=StudiesP1.OtherSources;
   var p=PoolReader.Of(a,study,StudyPriority.Position);if(!p.Ok)return no(p.Issue!=null?AskIssue.Unsupported:p.Fault,p.Reason);r.Format=p.Format;
   var asks=new List<ChainAsk>{ChainAsk.Call(p.Pair,p.Concentrated?"0x3850c7bd":"0x0902f1ac")};if(p.Bnb)asks.Add(PoolReader.UnitAsk);
   var x=SpareChain.Now.Read(new ChainRequest{Study=study,Priority=StudyPriority.Position,Other=other,Asks=asks.ToArray()});r.Node=x.Node;r.Block=x.Block;if(!x.Ok)return no(x.Issue,x.Why??"sem resposta");BlockPace.See(x);
   if(!BlockPace.Timely(x.Stamp))return no(AskIssue.Transient,"idade do bloco desconhecida");r.BlockAt=x.Stamp.BlockAt;if(x.Stamp.Age>Late)return no(AskIssue.NotYet,"nó atrasado");
   double? unit=PoolReader.Unit(p,p.Bnb?PoolReader.At(x.Values,1):null);if(!unit.HasValue)return no(AskIssue.Unsupported,"moeda do par sem valor em dólar");object v=PoolReader.At(x.Values,0);
   if(p.Concentrated){double? root=ChainWord.Number(v);if(!(root>0))return no(AskIssue.Transient,"preço do pool sem resposta");double ratio=Math.Pow(root.Value/Math.Pow(2,96),2);r.Price=(p.First?ratio:1/ratio)*p.TokenUnit/p.QuoteUnit*unit;}
   else{double? t=ChainWord.Number(v,p.First?0:1),q=ChainWord.Number(v,p.First?1:0);if(!(t>0)||!(q>0))return no(AskIssue.Transient,t==0||q==0?"reserva zerada":"reservas sem resposta");double paid=q.Value/p.QuoteUnit;r.Price=paid/(t.Value/p.TokenUnit)*unit;r.Liquidity=2*paid*unit;}
   if(double.IsNaN(r.Price.Value)||double.IsInfinity(r.Price.Value)||r.Price<=0){r.Price=null;return no(AskIssue.Transient,"preço inválido");}r.At=DateTime.UtcNow;return r;
  }
  public static MarketPoint Point(PoolPrice p,PricePool h){return new MarketPoint{Asset=p.Asset,Source="BNB Chain (reservas do pool)",Symbol=h.Symbol,Amm=p.Format==PoolShape.V2?"v2":p.Format==PoolShape.V3?"v3":null,PriceUsd=p.Price,LiquidityUsd=p.Liquidity,Why=p.Ok?null:p.Why??"sem resposta",SourceAt=p.BlockAt,Block=p.Block,KnownAt=p.At};}
 }

 // One day of the measurements, the only thing that is kept on the disk. No address and no value of a trade.
 public sealed class PriceDay {
  public string Day;public double Held,Blind,Longest;public int Spells,Covered,Moves,Charts,Suspect,Changed,ChainOk,ChainFailed;
  public Dictionary<string,double> Causes=new Dictionary<string,double>();public Dictionary<string,int> Doubts=new Dictionary<string,int>(),Flaws=new Dictionary<string,int>();
  public static void More(Dictionary<string,double> d,string k,double v){double x;d.TryGetValue(k,out x);d[k]=x+v;}public static void More(Dictionary<string,int> d,string k){int x;d.TryGetValue(k,out x);d[k]=x+1;}
 }

 public partial class MainForm {
  const string PriceListener="confiabilidade";const int PriceInbox=4000,PriceDays=60,ChainEvery=60,ChainBlind=15,ChartsEachTick=4;
  internal PriceWatch priceWatch;internal readonly LatencyBook sourceTimes=new LatencyBook();readonly List<HeardQuote> priceInbox=new List<HeardQuote>();readonly List<PoolPrice> chainInbox=new List<PoolPrice>();readonly Dictionary<string,long> sourceResults=new Dictionary<string,long>(StringComparer.Ordinal);
  volatile HashSet<string> priceHeld=new HashSet<string>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,DateTime> flowAsked=new Dictionary<string,DateTime>(StringComparer.Ordinal),chartsSeen=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase),chainAsked=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,string> situations=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  internal List<PriceDay> priceDays=new List<PriceDay>();readonly Queue<GridRow> priceRows=new Queue<GridRow>();Task chainTask;DateTime priceSaved,priceMonitor;double heldBefore;bool priceDirty,chainOther;Grid priceGrid;RichTextBox priceText;long priceEvents;
  static bool PricesOn{get{return Studies.On(StudiesP1.Prices)||Studies.On(StudiesP1.OtherSources);}}
  string PriceFile(){return Path.Combine(StudyFolder("cotacoes"),"resumo.json");}
  partial void QuoteStart(){
   // A damaged file is put aside, never overwritten.
   string path=PriceFile();if(!File.Exists(path))return;try{priceDays=new JavaScriptSerializer().Deserialize<List<PriceDay>>(File.ReadAllText(path)).Where(d=>d!=null&&d.Day!=null).ToList();}catch(Exception){priceDays=new List<PriceDay>();try{File.Move(path,path+".ilegivel-"+DateTime.UtcNow.Ticks);}catch(Exception){}}
  }
  void ListenPrices(){
   priceWatch=new PriceWatch();heldBefore=0;lock(priceInbox){priceInbox.Clear();}Moments.Listen(PriceListener,HearPrice);
   LogTaps.Listen(PriceListener,"api_health",v=>{string source=v[0] as string,result=v[8] as string;if(source==null||result==null)return;lock(sourceResults){string k=source+"|"+result;long n;if(sourceResults.TryGetValue(k,out n)||sourceResults.Count<400)sourceResults[k]=n+1;if(result!="cache"&&result!="evitada")sourceTimes.Add(source,Convert.ToDouble(v[4],CultureInfo.InvariantCulture));}});
  }
  void SilencePrices(){Moments.Silence(PriceListener);LogTaps.Silence(PriceListener);if(priceWatch==null)return;priceWatch.Hold(new PricePool[0],DateTime.UtcNow);DrainPrices(DateTime.UtcNow);priceWatch=null;situations.Clear();SavePrices(DateTime.UtcNow,true);}
  // Inside the flow of the program: it only takes note of what belongs to an open position. The follow-up of the studies is not heard, because its quotes never reach an exit.
  void HearPrice(Moment m){
   var t=m.Token;if(m.Kind!=MomentKind.Quote||t==null)return;lock(priceInbox){
    DateTime asked;if(t.Asked>DateTime.MinValue&&(!flowAsked.TryGetValue(m.Flow??"",out asked)||asked!=t.Asked)&&flowAsked.Count<60){flowAsked[m.Flow??""]=t.Asked;lock(sourceResults)sourceTimes.Add("fluxo "+m.Flow,(t.Seen-t.Asked).TotalMilliseconds);}
    if(StudyFlows.Contains(m.Flow??"")&&priceHeld.Contains(t.Address)&&priceInbox.Count<PriceInbox)priceInbox.Add(new HeardQuote{T=t,Flow=m.Flow,At=m.At,Price=t.Price,Liquidity=t.Liquidity,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells});}
  }
  PricePool[] HeldPools(){return books.SelectMany(b=>b.Value.Positions.Where(p=>!string.IsNullOrEmpty(p.EntryPair)).Select(p=>new PricePool{Address=p.Address,Pair=p.EntryPair,Dex=p.EntryDex,Symbol=p.Symbol,Wallets=new[]{b.Key}})).GroupBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Select(g=>{var one=g.First();one.Wallets=g.SelectMany(x=>x.Wallets).Distinct().ToArray();return one;}).ToArray();}
  partial void QuoteTick(DateTime now){
   if(!PricesOn){if(priceWatch!=null)SilencePrices();return;}if(priceWatch==null)ListenPrices();
   var held=HeldPools();priceHeld=new HashSet<string>(held.Select(p=>p.Address),StringComparer.OrdinalIgnoreCase);
   HeardQuote[] rows;PoolPrice[] chain;lock(priceInbox){rows=priceInbox.ToArray();priceInbox.Clear();chain=chainInbox.ToArray();chainInbox.Clear();}foreach(var q in rows)priceWatch.Hear(q);priceWatch.Hold(held,now); // the quotes first: the last one may be the one that sold
   if(lastMonitor!=priceMonitor){if(priceMonitor!=DateTime.MinValue&&held.Length>0)priceWatch.Times.Add("passada do monitor com posição aberta (s)",(lastMonitor-priceMonitor).TotalSeconds);priceMonitor=lastMonitor;}
   var today=PriceToday(now);foreach(var p in chain){string key=ObservationResearch.Key(p.Asset.Address,p.Asset.Pair,p.Asset.Dex);var h=held.FirstOrDefault(x=>string.Equals(x.Key,key,StringComparison.OrdinalIgnoreCase));priceDirty=true;if(p.Ok){today.ChainOk++;priceWatch.Chain(key,p.Price.Value,p.At);}else today.ChainFailed++;if(h!=null)MarketFeed.Publish(PoolPriceReader.Point(p,h));}
   priceWatch.Step(new FeedState{Paused=PublicApi.ExitsPaused(DateTime.UtcNow),Failures=monitorFailures,LastPass=lastMonitor},now);
   today.Held+=priceWatch.Held-heldBefore;if(priceWatch.Held!=heldBefore)priceDirty=true;heldBefore=priceWatch.Held;DrainPrices(now);foreach(var h in held)Situation(h,now);AuditCharts(now);if(Studies.On(StudiesP1.OtherSources))AskChain(held,now);SavePrices(now,false);
  }
  // A reading of the exit study serves here too: the same pool, already asked.
  internal void ChainHeard(ChainPool pool,ChainReading r){if(priceWatch==null||pool==null||!r.Ok)return;foreach(var h in HeldPools().Where(h=>string.Equals(h.Address,pool.Address,StringComparison.OrdinalIgnoreCase)&&string.Equals(h.Pair,pool.Pair,StringComparison.OrdinalIgnoreCase)))priceWatch.Chain(h.Key,r.Price.Value,DateTime.UtcNow);}
  // One pool at a time, once a minute, or every 15 seconds while it has no price. The two operators take turns, and none of them is the one that the agent uses.
  void AskChain(PricePool[] held,DateTime now){
   if(chainTask!=null&&!chainTask.IsCompleted||SpareChain.Now.Refusal(StudiesP1.OtherSources)!=null)return;foreach(var k in chainAsked.Keys.Where(k=>!held.Any(h=>string.Equals(h.Key,k,StringComparison.OrdinalIgnoreCase))).ToArray())chainAsked.Remove(k);
   Func<PricePool,double> late=h=>{DateTime at;if(!chainAsked.TryGetValue(h.Key,out at))return double.MaxValue;return (now-at).TotalSeconds-(priceWatch.Open(h.Key)!=null?ChainBlind:ChainEvery);};var next=held.Where(h=>late(h)>=0).OrderByDescending(h=>priceWatch.Open(h.Key)!=null).ThenByDescending(late).FirstOrDefault();if(next==null)return;
   AssetKey asset;try{asset=new AssetKey(next.Address,next.Pair,next.Dex);}catch(ArgumentException){chainAsked[next.Key]=now;return;}chainAsked[next.Key]=now;bool other=chainOther=!chainOther;
   chainTask=Task.Run(()=>{PoolPrice p;try{p=PoolPriceReader.Read(asset,other);}catch(Exception e){p=new PoolPrice{Asset=asset,Issue=AskIssue.Transient,Why=e.GetType().Name,At=DateTime.UtcNow};}lock(priceInbox)chainInbox.Add(p);});
  }
  // What an investigator and the other studies may read about an open position now.
  void Situation(PricePool h,DateTime now){
   var spell=priceWatch.Open(h.Key);var doubt=priceWatch.Doubt(h.Key);string text=spell!=null?"sem preço para a saída":doubt.Length>0?"em dúvida: "+string.Join(", ",doubt):"em uso";string was;if(situations.TryGetValue(h.Key,out was)&&was==text)return;situations[h.Key]=text;if(situations.Count>200)situations.Clear();
   AssetKey a;try{a=new AssetKey(h.Address,h.Pair,h.Dex);}catch(ArgumentException){return;}ReadingBoard.Put(a,new StudyReading{Key="cotacao_situacao",State=ReadingState.Estimated,Text=text,Source="cotações recebidas",Limits="Diz se o agente tinha um preço para avaliar a saída. Não prova que o preço em uso era o real.",Trust=Trust.Medium,KnownAt=DateTime.UtcNow,Rules=PriceWatch.Version});
  }
  PriceDay PriceToday(DateTime now){string day=now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);var d=priceDays.LastOrDefault();if(d==null||d.Day!=day){d=priceDays.FirstOrDefault(x=>x.Day==day);if(d==null)priceDays.Add(d=new PriceDay{Day=day});while(priceDays.Count>PriceDays)priceDays.RemoveAt(0);}return d;}
  void PriceRow(DateTime at,string token,string what,string detail,string time){priceRows.Enqueue(new GridRow("p"+priceEvents++,at.ToLocalTime().ToString("dd/MM HH:mm:ss"),token,what,time,detail));while(priceRows.Count>200)priceRows.Dequeue();}
  void DrainPrices(DateTime now){
   var d=PriceToday(now);foreach(var s in priceWatch.Ended){
    double sec=s.Seconds(now);d.Spells++;d.Blind+=sec;d.Longest=Math.Max(d.Longest,sec);if(s.ChainReadings>0)d.Covered++;foreach(var c in s.By)PriceDay.More(d.Causes,PriceWatch.Name(c.Key),c.Value);priceDirty=true;
    double? moved=s.Before>0&&s.After>0?(double?)((s.After.Value/s.Before.Value-1)*100):null;
    foreach(var wallet in s.Pool.Wallets)DiagnosticsLog.Write("posicao_sem_preco","carteira,ca,par,dex,ultimo_preco_utc,inicio_utc,fim_utc,duracao_s,causa,causas_s,preco_antes,preco_depois,variacao_pct,leituras_cadeia,preco_cadeia,encerrada_antes,regras",wallet,s.Pool.Address,s.Pool.Pair,s.Pool.Dex,s.LastPrice==DateTime.MinValue?(DateTime?)null:s.LastPrice,s.From,s.To,Math.Round(sec,1),PriceWatch.Name(s.Cause),string.Join("; ",s.By.Select(x=>PriceWatch.Name(x.Key)+" "+x.Value.ToString("0",CultureInfo.InvariantCulture))),s.Before,s.After,moved,s.ChainReadings,s.ChainPrice,s.Closed,PriceWatch.Version);
    PriceRow(s.From,s.Pool.Symbol,"Sem preço para a saída",PriceWatch.Name(s.Cause)+(s.ChainReadings>0?". A BNB Chain respondeu "+s.ChainReadings+" vezes":""),Fmt.Span(TimeSpan.FromSeconds(sec)));}
   foreach(var x in priceWatch.Doubts){PriceDay.More(d.Doubts,x.Kind);priceDirty=true;double sec=((x.To??now)-x.From).TotalSeconds;DiagnosticsLog.Write("cotacao_duvida","ca,par,dex,motivo,inicio_utc,fim_utc,duracao_s,preco_em_uso,preco_comparado,regras",x.Pool.Address,x.Pool.Pair,x.Pool.Dex,x.Kind,x.From,x.To,Math.Round(sec,1),x.Used,x.Other,PriceWatch.Version);PriceRow(x.From,x.Pool.Symbol,"Preço em dúvida",x.Kind,Fmt.Span(TimeSpan.FromSeconds(sec)));}
   foreach(var m in priceWatch.Moves){d.Moves++;priceDirty=true;DiagnosticsLog.Write("pool_mudou","ca,par_entrada,dex_entrada,evento,conhecido_utc,par_novo,dex_novo,preco_entrada,liquidez_entrada,preco_novo,liquidez_nova,regras",m.Pool.Address,m.Pool.Pair,m.Pool.Dex,m.Kind,m.At,m.OtherPair,m.OtherDex,m.Price,m.Liquidity,m.OtherPrice,m.OtherLiquidity,PriceWatch.Version);PriceRow(m.At,m.Pool.Symbol,"Pool mudou",m.Kind+". A posição continua no pool da entrada","");}
   priceWatch.Ended.Clear();priceWatch.Doubts.Clear();priceWatch.Moves.Clear();
  }
  // Each chart once. The original candles and the analysis of the agent stay as they are.
  void AuditCharts(DateTime now){
   int done=0;var d=PriceToday(now);foreach(var t in tokens.Values){if(t.Bars==null||t.Bars.Length==0)continue;string key=t.Address+"|"+t.ChartPair;DateTime at;if(chartsSeen.TryGetValue(key,out at)&&at==t.ChartSeen)continue;if(done++>=ChartsEachTick)break;chartsSeen[key]=t.ChartSeen;
    var r=CandleAudit.Check(t.Bars,t.Price);d.Charts++;priceDirty=true;if(r.Notes.Count==0)continue;d.Suspect++;if(r.Changes)d.Changed++;foreach(var f in r.Notes.Select(n=>CandleAudit.Name(n.Flaw)).Distinct())PriceDay.More(d.Flaws,f);
    DiagnosticsLog.Write("candles_auditoria","ca,par,grafico_utc,candles,limpos,minutos_dos_12_ultimos,problemas,estrutura_original,estrutura_limpa,volume_original,volume_limpo,resistencia_original,resistencia_limpa,muda_leitura,regras",t.Address,t.ChartPair,t.ChartSeen,r.Original.Length,r.Clean.Length,r.Span,string.Join("; ",r.Notes.Take(12).Select(n=>CandleAudit.Name(n.Flaw)+" "+n.Factor.ToString("0.######",CultureInfo.InvariantCulture)+(n.Out?" fora":""))),r.Before,r.After,r.VolumeBefore,r.VolumeAfter,r.HighBefore,r.HighAfter,r.Changes,CandleAudit.Version);}
   if(chartsSeen.Count>3000)foreach(var k in chartsSeen.OrderBy(x=>x.Value).Take(1000).Select(x=>x.Key).ToArray())chartsSeen.Remove(k);
  }
  void SavePrices(DateTime now,bool force){if(!priceDirty||!force&&now>=priceSaved&&now-priceSaved<TimeSpan.FromMinutes(5))return;priceSaved=now;priceDirty=false;try{Atomic(PriceFile(),new JavaScriptSerializer().Serialize(priceDays));}catch(Exception e){priceDirty=true;DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Confiabilidade das cotações",e.GetType().Name,"resumo não gravado");}}
  partial void QuoteClose(){if(priceWatch!=null)SilencePrices();}
  LatencyBook.Row[] TimeRows(bool seconds){if(seconds)return priceWatch==null?new LatencyBook.Row[0]:priceWatch.Times.Rows();lock(sourceResults)return sourceTimes.Rows();}
  partial void QuoteExport(string stage){
   string dir=Path.Combine(stage,"cotacoes");Directory.CreateDirectory(dir);Func<object[],string> line=v=>string.Join(",",v.Select(DiagnosticsLog.Cell));
   using(var w=new StreamWriter(Path.Combine(dir,"tempos.csv"),false,new UTF8Encoding(true))){w.WriteLine("medida,unidade,amostras,p50,p95,p99,maior");foreach(bool s in new[]{true,false})foreach(var r in TimeRows(s))w.WriteLine(line(new object[]{r.Kind,s?"s":"ms",r.Total,r.P50,r.P95,r.P99,r.Max}));}
   using(var w=new StreamWriter(Path.Combine(dir,"dias.csv"),false,new UTF8Encoding(true))){w.WriteLine("dia_utc,posicao_aberta_s,sem_preco_s,periodos,maior_s,com_leitura_da_cadeia,pools_mudaram,graficos,graficos_suspeitos,leitura_mudaria,cadeia_ok,cadeia_falhas,causas_s,duvidas,problemas_de_candles");Func<Dictionary<string,int>,string> all=x=>string.Join("; ",x.Select(k=>k.Key+" "+k.Value));foreach(var d in priceDays)w.WriteLine(line(new object[]{d.Day,Math.Round(d.Held),Math.Round(d.Blind),d.Spells,Math.Round(d.Longest),d.Covered,d.Moves,d.Charts,d.Suspect,d.Changed,d.ChainOk,d.ChainFailed,string.Join("; ",d.Causes.Select(k=>k.Key+" "+k.Value.ToString("0",CultureInfo.InvariantCulture))),all(d.Doubts),all(d.Flaws)}));}
  }
  string PriceReport(){
   var pt=CultureInfo.GetCultureInfo("pt-BR");var b=new StringBuilder();Func<double?,string> n=v=>v.HasValue?v.Value.ToString(v<10?"0.0":"#,0",pt):"desconhecido";
   b.Append("Por quanto tempo cada posição ficou sem um preço que o agente pudesse usar para avaliar a saída. Só mede: não vende, não muda cotação e não muda uma regra.\r\n\r\nMedição: "+(Studies.On(StudiesP1.Prices)?"ligada":"desligada")+". Comparação com a BNB Chain: "+(Studies.On(StudiesP1.OtherSources)?"ligada"+(SpareChain.Now.Refusal(StudiesP1.OtherSources)==null?"":", esperando o acesso experimental ("+SpareChain.Now.Refusal(StudiesP1.OtherSources)+")"):"desligada")+".\r\n");
   if(priceDays.All(d=>d.Held<=0&&d.Charts==0))return b.Append("\r\nNenhuma medida ainda.").ToString();
   foreach(var d in Enumerable.Reverse(priceDays).Take(7)){
    b.Append("\r\n"+d.Day+"\r\n  Posições abertas por "+Fmt.Span(TimeSpan.FromSeconds(d.Held))+". Sem preço por "+n(d.Blind)+" s"+(d.Held>0?" ("+(100*d.Blind/d.Held).ToString("0.00",pt)+"%)":"")+", em "+d.Spells+" períodos. O maior durou "+n(d.Longest)+" s.\r\n");
    foreach(var c in d.Causes.OrderByDescending(x=>x.Value))b.Append("    "+n(c.Value)+" s: "+c.Key+"\r\n");foreach(var c in d.Doubts)b.Append("  Preço em dúvida, "+c.Key+": "+c.Value+"\r\n");if(d.Moves>0)b.Append("  Mudanças de pool: "+d.Moves+"\r\n");
    if(d.Charts>0)b.Append("  Gráficos conferidos: "+d.Charts+". Com algum candle suspeito: "+d.Suspect+". A leitura do gráfico mudaria sem ele em "+d.Changed+".\r\n");foreach(var c in d.Flaws)b.Append("    "+c.Key+": "+c.Value+"\r\n");if(d.ChainOk+d.ChainFailed>0)b.Append("  Leituras da BNB Chain: "+d.ChainOk+" boas, "+d.ChainFailed+" sem resposta.\r\n");
   }
   Action<string,bool> table=(title,s)=>{var rows=TimeRows(s);if(rows.Length==0)return;b.Append("\r\n"+title+"\r\n");foreach(var r in rows)b.Append("  "+r.Kind+": metade em até "+n(r.P50)+", 95% em até "+n(r.P95)+", 99% em até "+n(r.P99)+", maior "+n(r.Max)+" ("+r.Total+" amostras)\r\n");};
   table("Tempos das posições, em segundos",true);table("Resposta das fontes, em milissegundos",false);
   b.Append("\r\nSem preço quer dizer mais de "+PriceWatch.Usable+" segundos sem uma cotação aceita do pool da entrada, o mesmo limite que o agente usa nas saídas. A fonte não informa a hora do preço, então a idade é sempre um mínimo.");return b.ToString();
  }
  partial void QuoteReport(List<StudyReport> to){if(!PricesOn&&priceDays.Count==0)return;to.Add(new StudyReport{Front="P1-A",Title="Preço das posições",Text=PriceReport()});}
  partial void QuotePage(List<StudyPage> to){
   priceGrid=G("Início","Token","Evento","Duração","Detalhe").Widths(110,90,170,80,430);priceGrid.Empty="Nenhum período sem preço desde que o programa abriu. A medição fica em Configurações e vem desligada.";priceText=R();
   to.Add(new StudyPage{Title="Preço das posições",Content=Stack(new Deck(true,8).Add(Frame(priceGrid),1,150).Add(Frame(priceText,8),1.2,170)),Render=()=>{priceGrid.Sync(priceRows.Reverse().ToArray());SetText(priceText,PriceReport());}});
  }
 }
}
