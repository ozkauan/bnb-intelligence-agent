using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // How good the quotes were, measured only with what the program already received: no request is made here, and no quote is changed or refused.
 // The source does not say when a price was taken. So an age is always "at least this old", counted from the first arrival of the same content.
 public sealed class HeardQuote {public Token T;public string Flow;public DateTime At;public double? Price,Liquidity,Volume;public double? Buys,Sells;}
 public sealed class QuoteTrack {
  public string Address,Pair,Dex;public double? Price,Liquidity;public DateTime Seen,Content,LiquiditySince,Told;public int Moves;public bool Frozen,Stuck,Late;public double? Gap;public DateTime GapAt;
 }
 public sealed class SourceQuality {
  public string Source;public int Quotes,New,Repeated,Older,Unsure,Unjudged,Frozen,Stuck,Incomplete,CacheKnown,CacheUnknown;public double CacheAge;
  public readonly HashSet<string> Pools=new HashSet<string>(StringComparer.OrdinalIgnoreCase);public readonly List<double> Latency=new List<double>(),Asked=new List<double>(),Renewed=new List<double>(),Gaps=new List<double>();
  public const int Samples=4000;
  public static void Add(List<double> to,double v){if(to.Count<Samples&&v>=0&&!double.IsNaN(v)&&!double.IsInfinity(v))to.Add(v);}
  public static double? At(List<double> v,double part){if(v.Count==0)return null;var a=v.OrderBy(x=>x).ToArray();return Math.Round(a[Math.Max(0,(int)Math.Ceiling(part*a.Length)-1)],3);}
 }
 public sealed class FeedQuality {
  public const string Version="Q1";public const int Pools=3000,ForgetMinutes=20,StuckSeconds=90,StuckMoves=3,CompareSeconds=60;
  readonly Dictionary<string,QuoteTrack> tracks=new Dictionary<string,QuoteTrack>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,DateTime> lanes=new Dictionary<string,DateTime>(StringComparer.Ordinal);DateTime pruned;
  public readonly Dictionary<string,SourceQuality> Sources=new Dictionary<string,SourceQuality>(StringComparer.Ordinal);public int Count{get{return tracks.Count;}}
  SourceQuality Of(string source){SourceQuality s;if(!Sources.TryGetValue(source,out s)){if(Sources.Count>=40)source="outras";if(!Sources.TryGetValue(source,out s))Sources[source]=s=new SourceQuality{Source=source};}return s;}
  // The name of the source and the kind of address, without the contracts that were asked.
  public static string Name(Token t){string route=string.IsNullOrEmpty(t.Route)?"":" "+DiagnosticsLog.Endpoint(t.Route);return (string.IsNullOrEmpty(t.Source)?"fonte não informada":t.Source)+route;}
  // Returns what is known of the pool after this quote. Null = it does not identify a pool.
  public QuoteTrack Take(HeardQuote q,DateTime now){
   var t=q.T;if(!PublicApi.IsAddress(t.Address)||string.IsNullOrEmpty(t.Pair))return null;string key=ObservationResearch.Key(t);var s=Of(Name(t));s.Quotes++;if(s.Pools.Count<Pools)s.Pools.Add(key);
   if(t.Photo==Photo.New)s.New++;else if(t.Photo==Photo.Repeated)s.Repeated++;else if(t.Photo==Photo.Older)s.Older++;else if(t.Photo==Photo.Unsure)s.Unsure++;else s.Unjudged++;
   if(!q.Price.HasValue||!q.Liquidity.HasValue||!q.Volume.HasValue||!q.Buys.HasValue||!q.Sells.HasValue)s.Incomplete++;if(t.CacheAge.HasValue){s.CacheKnown++;s.CacheAge+=t.CacheAge.Value;}else s.CacheUnknown++;
   if(t.Asked>DateTime.MinValue)SourceQuality.Add(s.Latency,(t.Seen-t.Asked).TotalMilliseconds);
   string lane=s.Source+"|"+key;DateTime last;if(lanes.TryGetValue(lane,out last)&&t.Seen>last)SourceQuality.Add(s.Asked,(t.Seen-last).TotalSeconds);if(!lanes.TryGetValue(lane,out last)||t.Seen>last)lanes[lane]=t.Seen;
   QuoteTrack k;bool known=tracks.TryGetValue(key,out k);if(!known)tracks[key]=k=new QuoteTrack{Address=t.Address,Pair=t.Pair,Dex=t.Dex};
   k.Late=QuoteLedger.Refused(t);if(k.Late)return k; // it was replaced or may be older, so it says nothing about the pool now
   if(known&&t.Seen<k.Seen){k.Late=true;return k;}
   var content=t.FirstSeen!=DateTime.MinValue&&t.FirstSeen<t.Seen?t.FirstSeen:t.Seen;bool changed=!known||q.Price!=k.Price||q.Liquidity!=k.Liquidity||t.Photo==Photo.New&&content>k.Content;
   if(known&&changed&&t.Photo==Photo.New&&content>k.Content)SourceQuality.Add(s.Renewed,(content-k.Content).TotalSeconds);
   // A trade changes what the pool holds. A price that moves several times beside a liquidity that never does means that the liquidity is an old one.
   if(q.Liquidity.HasValue){if(!k.Liquidity.HasValue||q.Liquidity!=k.Liquidity){k.LiquiditySince=content;k.Moves=0;}else if(q.Price.HasValue&&k.Price.HasValue&&q.Price!=k.Price)k.Moves++;}else{k.LiquiditySince=DateTime.MinValue;k.Moves=0;}
   bool stuck=k.Moves>=StuckMoves&&k.LiquiditySince!=DateTime.MinValue&&(t.Seen-k.LiquiditySince).TotalSeconds>=StuckSeconds;if(stuck&&!k.Stuck)s.Stuck++;if(t.Frozen&&!k.Frozen)s.Frozen++;k.Stuck=stuck;k.Frozen=t.Frozen;
   if(changed||!known){k.Content=content;}k.Price=q.Price;k.Liquidity=q.Liquidity;k.Seen=t.Seen;Prune(now);return k;
  }
  // Two sources about the same pool. Only when both prices were taken close to each other.
  public double? Compare(PriceProof p){
   if(p==null||!(p.Primary>0)||!(p.Secondary>0)||p.Seen==DateTime.MinValue||Math.Abs((p.Seen-p.PrimarySeen).TotalSeconds)>CompareSeconds)return null;double gap=Math.Round(Math.Abs(p.Secondary.Value/p.Primary.Value-1)*100,3);
   SourceQuality.Add(Of("DEX Screener x GeckoTerminal").Gaps,gap);QuoteTrack k;if(tracks.TryGetValue(ObservationResearch.Key(p.Address,p.Pair,p.Dex),out k)){k.Gap=gap;k.GapAt=p.Seen;}return gap;
  }
  public QuoteTrack Track(string key){QuoteTrack k;return tracks.TryGetValue(key,out k)?k:null;}
  void Prune(DateTime now){
   if(now-pruned<TimeSpan.FromMinutes(1)&&now>=pruned&&tracks.Count<=Pools)return;pruned=now;foreach(var k in tracks.Where(x=>now-x.Value.Seen>TimeSpan.FromMinutes(ForgetMinutes)).Select(x=>x.Key).ToArray())tracks.Remove(k);
   if(tracks.Count>Pools)foreach(var k in tracks.OrderBy(x=>x.Value.Seen).Take(tracks.Count-Pools*9/10).Select(x=>x.Key).ToArray())tracks.Remove(k);foreach(var k in lanes.Where(x=>now-x.Value>TimeSpan.FromMinutes(ForgetMinutes)).Select(x=>x.Key).ToArray())lanes.Remove(k);if(lanes.Count>Pools*4)lanes.Clear();
  }
  public const string Header="fonte,regras,periodo_s,cotacoes,pools,novas,repetidas,antigas_recusadas,ordem_incerta,nao_julgadas,pools_congelados,pools_liquidez_parada,incompletas,cache_declarado,cache_nao_informado,idade_cache_media_s,latencia_mediana_ms,latencia_p95_ms,consultada_a_cada_mediana_s,renovada_a_cada_mediana_s,renovada_a_cada_p95_s,comparacoes,divergencia_mediana_pct,divergencia_p95_pct,divergencia_maior_pct";
  public static object[] Cells(SourceQuality s,double seconds){return new object[]{s.Source,Version,Math.Round(seconds),s.Quotes,s.Pools.Count,s.New,s.Repeated,s.Older,s.Unsure,s.Unjudged,s.Frozen,s.Stuck,s.Incomplete,s.CacheKnown,s.CacheUnknown,s.CacheKnown==0?(double?)null:Math.Round(s.CacheAge/s.CacheKnown,1),SourceQuality.At(s.Latency,.5),SourceQuality.At(s.Latency,.95),SourceQuality.At(s.Asked,.5),SourceQuality.At(s.Renewed,.5),SourceQuality.At(s.Renewed,.95),s.Gaps.Count,SourceQuality.At(s.Gaps,.5),SourceQuality.At(s.Gaps,.95),SourceQuality.At(s.Gaps,1)};}
  // The indicators of one pool. Each one says what it does not prove.
  public static StudyReading[] Readings(QuoteTrack k,DateTime now){
   Func<string,double?,string,StudyReading> made=(name,v,limits)=>new StudyReading{Key=name,State=ReadingState.Estimated,Value=v,Source="cotações recebidas",Limits=limits,Trust=Trust.Medium,KnownAt=now,Rules=Version};var list=new List<StudyReading>();Func<DateTime,double> old=d=>Math.Round(Math.Max(0,(now-d).TotalSeconds));
   list.Add(made("cotacao_idade_s",old(k.Content),"Idade mínima: conta da primeira chegada deste conteúdo, porque a fonte não informa a hora do preço."));list.Add(made("cotacao_congelada",k.Frozen?1:0,"1 = mesmo conteúdo por mais de 5,5 minutos com negociações informadas."));list.Add(made("cotacao_fora_de_ordem",k.Late?1:0,"1 = a última resposta era antiga ou de ordem incerta, e foi recusada."));
   list.Add(k.LiquiditySince==DateTime.MinValue?StudyReading.Missing("liquidez_idade_s","a fonte não informou a liquidez"):made("liquidez_idade_s",old(k.LiquiditySince),k.Stuck?"O preço mudou "+k.Moves+" vezes e a liquidez não: o valor pode ser antigo.":"Tempo desde a última mudança do valor. Pool sem negociação também não muda."));
   if(k.Gap.HasValue&&now-k.GapAt<=TimeSpan.FromMinutes(10))list.Add(made("cotacao_divergencia_pct",Math.Min(100,k.Gap.Value),"Diferença entre duas fontes consultadas com até 60 s de distância"+(k.Gap>100?". O valor real passa de 100%.":".")));return list.ToArray();
  }
 }
 public partial class MainForm {
  readonly List<HeardQuote> heardQuotes=new List<HeardQuote>();int heardLost;internal readonly FeedQuality quality=new FeedQuality();DateTime qualityWritten,qualityCompared;readonly Dictionary<string,DateTime> comparedProofs=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  const int HeardLimit=4000;const string AccessListener="acesso e qualidade";
  void QualityStart(){qualityWritten=DateTime.UtcNow;Moments.Listen(AccessListener,HearQuote);}
  // It runs inside the flow of the program, so it only takes note. The rest is done by the timer of the studies.
  void HearQuote(Moment m){if(m.Kind!=MomentKind.Quote||m.Token==null)return;var t=m.Token;lock(heardQuotes){if(heardQuotes.Count>=HeardLimit){heardLost++;return;}heardQuotes.Add(new HeardQuote{T=t,Flow=m.Flow,At=m.At,Price=t.Price,Liquidity=t.Liquidity,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells});}}
  void QualityTick(DateTime now){
   HeardQuote[] rows;lock(heardQuotes){rows=heardQuotes.ToArray();heardQuotes.Clear();}
   if(rows.Length>0){
    var critical=new HashSet<string>(books.Values.SelectMany(b=>b.Positions).Select(p=>p.Address).Concat(queues.Values.Concat(watches.Values).Select(x=>x.Address)),StringComparer.OrdinalIgnoreCase);
    foreach(var q in rows){QuoteTrack before=quality.Track(ObservationResearch.Key(q.T));bool frozen=before!=null&&before.Frozen,stuck=before!=null&&before.Stuck,late=before!=null&&before.Late;var k=quality.Take(q,now);if(k==null)continue;PassingQuote(q,now);
     bool turned=k.Frozen!=frozen||k.Stuck!=stuck||k.Late!=late;if(k.Frozen!=frozen||k.Stuck!=stuck)DiagnosticsLog.Write("qualidade_eventos","evento,ca,par,dex,fonte,fluxo,preco,liquidez,conteudo_desde_utc,liquidez_desde_utc,mudancas_de_preco",k.Frozen&&!frozen?"Cotação congelada":k.Stuck&&!stuck?"Liquidez parada com preço em movimento":"Voltou ao normal",k.Address,k.Pair,k.Dex,FeedQuality.Name(q.T),q.Flow,k.Price,k.Liquidity,k.Content,k.LiquiditySince,k.Moves);
     if(!turned&&k.Told!=DateTime.MinValue&&now>=k.Told&&now-k.Told<TimeSpan.FromSeconds(critical.Contains(k.Address)?60:300))continue;k.Told=now;var asset=new AssetKey(k.Address,k.Pair,k.Dex);foreach(var i in FeedQuality.Readings(k,now))ReadingBoard.Put(asset,i);}
   }
   if(now-qualityCompared>=TimeSpan.FromSeconds(10)||now<qualityCompared){qualityCompared=now;if(comparedProofs.Count>2000)comparedProofs.Clear();foreach(var p in tokens.Values.Select(t=>t.ConfirmedPrice).Where(p=>p!=null&&p.Address!=null&&now-p.Seen<TimeSpan.FromMinutes(5)).ToArray()){string key=ObservationResearch.Key(p.Address,p.Pair,p.Dex);DateTime done;if(comparedProofs.TryGetValue(key,out done)&&done==p.Seen)continue;comparedProofs[key]=p.Seen;quality.Compare(p);}}
   if(now-qualityWritten>=TimeSpan.FromMinutes(5)||now<qualityWritten)QualityWrite(now);
  }
  void QualityWrite(DateTime now){double seconds=Math.Max(0,(now-qualityWritten).TotalSeconds);qualityWritten=now;foreach(var s in quality.Sources.Values.OrderBy(s=>s.Source,StringComparer.Ordinal))DiagnosticsLog.Write("qualidade_fontes",FeedQuality.Header,FeedQuality.Cells(s,seconds));if(heardLost>0)DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Qualidade das cotações","limite da fila",heardLost+" cotações não medidas");heardLost=0;KeepQuality(now,seconds);if(quality.Sources.Count>0)qualityLast=quality.Sources.Values.ToArray();quality.Sources.Clear();}
  // The last day in periods of five minutes, for the report and for the diagnostic.
  sealed class QualityPeriod {public DateTime End;public object[] Cells;}
  SourceQuality[] qualityLast=new SourceQuality[0];readonly Queue<QualityPeriod> qualityDay=new Queue<QualityPeriod>();
  void KeepQuality(DateTime now,double seconds){foreach(var s in quality.Sources.Values)qualityDay.Enqueue(new QualityPeriod{End=now,Cells=FeedQuality.Cells(s,seconds)});while(qualityDay.Count>0&&(now-qualityDay.Peek().End>TimeSpan.FromDays(1)||qualityDay.Count>3000))qualityDay.Dequeue();}
  void QualityClose(){QualityTick(DateTime.UtcNow);QualityWrite(DateTime.UtcNow);Moments.Silence(AccessListener);}
  void QualityExport(string stage){using(var w=new StreamWriter(Path.Combine(stage,"qualidade_fontes.csv"),false,new UTF8Encoding(true))){w.WriteLine("fim_utc,"+FeedQuality.Header);foreach(var p in qualityDay)w.WriteLine(string.Join(",",new object[]{p.End}.Concat(p.Cells).Select(DiagnosticsLog.Cell)));}}
  void QualityReport(List<StudyReport> to){
   var b=new StringBuilder("Medida com as cotações que o programa já recebe. Não faz consultas e não muda nenhuma cotação. Os números são dos últimos cinco minutos.\r\n\r\n");var pt=System.Globalization.CultureInfo.GetCultureInfo("pt-BR");var all=(qualityLast.Length>0?qualityLast:quality.Sources.Values.ToArray()).Where(s=>s.Quotes>0||s.Gaps.Count>0).OrderByDescending(s=>s.Quotes).ToArray();Func<double?,string,string> v=(x,u)=>x.HasValue?x.Value.ToString("0.##",pt)+u:"desconhecido";
   if(all.Length==0)b.Append("Nenhuma cotação ainda.\r\n");
   foreach(var s in all)if(s.Quotes==0)b.Append(s.Source+": "+s.Gaps.Count+" comparações, diferença mediana de "+v(SourceQuality.At(s.Gaps,.5),"%")+" e maior de "+v(SourceQuality.At(s.Gaps,1),"%")+".\r\n");else
    b.Append(s.Source+"\r\n  "+s.Quotes+" cotações de "+s.Pools.Count+" pools: "+s.New+" novas, "+s.Repeated+" repetidas, "+(s.Older+s.Unsure)+" recusadas pela ordem, "+s.Incomplete+" incompletas.\r\n  Consultada a cada "+v(SourceQuality.At(s.Asked,.5)," s")+", com conteúdo novo a cada "+v(SourceQuality.At(s.Renewed,.5)," s")+" (95% em até "+v(SourceQuality.At(s.Renewed,.95)," s")+").\r\n  Congeladas: "+s.Frozen+". Liquidez parada com preço em movimento: "+s.Stuck+". Idade de cache informada em "+s.CacheKnown+" de "+s.Quotes+".\r\n");
   b.Append("\r\nO conteúdo novo só é percebido quando o programa consulta, então o intervalo real da fonte pode ser menor que o mostrado.");to.Add(new StudyReport{Front="C",Title="Qualidade das cotações",Text=b.ToString()});
  }
 }
}
