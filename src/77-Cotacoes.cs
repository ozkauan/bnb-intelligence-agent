using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // What one answer is worth compared with the quote already in use for the same pool.
 // New = other content, and nothing says it is older. Repeated = the same content again: the source confirmed it, but there is no new price.
 // Older = content that was already replaced. Unsure = other content, but it may have been taken before the quote in use.
 public enum Photo {Unjudged,New,Repeated,Older,Unsure}

 // DEX Screener does not say when a price was taken, and repeats the same content for up to 30 seconds per address asked. So the moment of the
 // price is only known as an interval: after the last different content of the same address, and before the first time this content arrived.
 // Two requests to the same address may overlap, so a content only counts as later than another one when it was asked after that one arrived.
 // The ledger compares the intervals. It never invents an origin time. When nothing is known about either quote, the one asked later wins, as before, so that
 // a stop is not delayed. When there is a sign that the new one may be older, the quote in use stays while
 // the source keeps confirming it, and for 15 seconds after that. The next different answer of either address decides, which in practice takes up to about 30 seconds.
 public sealed partial class QuoteLedger {
  public const int HoldSeconds=15,MemorySeconds=180;
  sealed class Shot {public string Print;public DateTime After,First,Last;}
  sealed class Lane {public Shot Shot;public DateTime Last;}
  sealed class Pool {public Shot Now;public DateTime Seen;public readonly Dictionary<string,DateTime> Past=new Dictionary<string,DateTime>(StringComparer.Ordinal);public readonly Dictionary<string,Lane> Lanes=new Dictionary<string,Lane>(StringComparer.Ordinal);}
  readonly Dictionary<string,Pool> pools=new Dictionary<string,Pool>(StringComparer.OrdinalIgnoreCase);DateTime pruned;
  public readonly long[] Counts=new long[5];
  // For measurements: a content that was replaced and comes back is refused even when the order of the two was never proven. Waiting costs a sample, not a stop.
  public bool Strict;
  static string R(double? v){return v.HasValue?v.Value.ToString("R",CultureInfo.InvariantCulture):"-";}
  public static string Print(double? price,double? liquidity,double? volume,double? buys,double? sells){return R(price)+"|"+R(liquidity)+"|"+R(volume)+"|"+R(buys)+"|"+R(sells);}
  public static string Print(Token t){return Print(t.Price,t.Liquidity,t.Volume,t.Buys,t.Sells)+"|"+R(t.Change)+"|"+R(t.MC);}
  public static bool Refused(Token t){return t.Photo==Photo.Older||t.Photo==Photo.Unsure;}

  // commit=false only classifies: used by the flows that must not change the quotes of the engine.
  public Photo See(Token t,bool commit=true){
   Prune(t.Seen);string key=ObservationResearch.Key(t),print=Print(t),route=t.Route??"";Pool pool;
   if(!pools.TryGetValue(key,out pool)){pool=new Pool();if(commit)pools[key]=pool;}
   Lane lane;pool.Lanes.TryGetValue(route,out lane);bool same=lane!=null&&lane.Shot.Print==print;
   var shot=pool.Now!=null&&pool.Now.Print==print?pool.Now:same?lane.Shot:null;
   var first=t.CacheAge>0?t.Seen.AddSeconds(-Math.Min(t.CacheAge.Value,600)):t.Seen;
   if(shot==null)shot=new Shot{Print=print,First=first,Last=t.Seen,After=lane!=null&&route.Length>0&&lane.Last<(t.Asked>DateTime.MinValue&&t.Asked<first?t.Asked:first)?lane.Last:DateTime.MinValue};
   t.FirstSeen=first<shot.First?first:shot.First;t.NotBefore=shot.After;
   var verdict=Judge(pool,shot,t.Seen,t.Asked>DateTime.MinValue?t.Asked:t.Seen);t.Photo=verdict;if(!commit)return verdict;
   Counts[(int)verdict]++;if(first<shot.First)shot.First=first;if(t.Seen>shot.Last)shot.Last=t.Seen;pool.Seen=t.Seen;
   if(lane==null){if(pool.Lanes.Count>=12)pool.Lanes.Remove(pool.Lanes.OrderBy(x=>x.Value.Last).First().Key);pool.Lanes[route]=lane=new Lane();}
   if(t.Seen>=lane.Last){lane.Last=t.Seen;lane.Shot=shot;}
   // A pool reported without liquidity is an alarm, not a price: it goes to the investigation and does not replace the last real quote here.
   if(verdict==Photo.New&&!(t.Liquidity<=0)){if(pool.Now!=null&&(Strict||Proven(shot,pool.Now)))pool.Past[pool.Now.Print]=t.Seen;pool.Past.Remove(print);pool.Now=shot;}
   return verdict;
  }
  static bool Proven(Shot b,Shot a){return b.After>=a.First;}
  static Photo Judge(Pool pool,Shot b,DateTime seen,DateTime asked){
   var a=pool.Now;if(a==null)return Photo.New;if(ReferenceEquals(a,b)||a.Print==b.Print)return Photo.Repeated;
   DateTime replaced;if(pool.Past.TryGetValue(b.Print,out replaced)&&(seen-replaced).TotalSeconds<MemorySeconds)return Photo.Older;
   if(Proven(b,a))return Photo.New;double silent=(seen-a.Last).TotalSeconds;
   if(a.After!=DateTime.MinValue&&b.First<=a.After)return silent>MemorySeconds?Photo.New:Photo.Older;
   if((b.After>a.After||a.After==DateTime.MinValue&&asked>=a.First)&&b.First>=a.First)return Photo.New;
   if(silent>HoldSeconds)return Photo.New; // the quote in use stopped being confirmed, so an uncertain one is better than none
   return b.After<=a.After&&b.First<=a.First?Photo.Older:Photo.Unsure;
  }
  void Prune(DateTime now){
   if(now-pruned<TimeSpan.FromMinutes(1))return;pruned=now;
   foreach(var key in pools.Where(x=>now-x.Value.Seen>TimeSpan.FromMinutes(20)).Select(x=>x.Key).ToArray())pools.Remove(key);
   foreach(var p in pools.Values)foreach(var old in p.Past.Where(x=>(now-x.Value).TotalSeconds>=MemorySeconds).Select(x=>x.Key).ToArray())p.Past.Remove(old);
  }
 }

 public partial class MainForm {
  readonly QuoteLedger ledger=new QuoteLedger();readonly HashSet<string> frozenPools=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  static readonly string PhotoHeader="fluxo,resultado,ca,par,dex,preco_recebido,preco_em_uso,diferenca_pct,liquidez_recebida,liquidez_em_uso,origem_utc,recebido_utc,primeira_vez_utc,nao_anterior_a_utc,processado_utc,idade_minima_s,idade_cache_http_s";
  // Every quote passes here once, before it can be used. A refused one is written with the quote that stayed, so that both flows can be compared.
  bool Accept(Token t,string flow){
   if(t.Photo!=Photo.Unjudged)return !QuoteLedger.Refused(t);
   t.Processed=DateTime.UtcNow;ledger.See(t);bool refused=QuoteLedger.Refused(t);string key=ObservationResearch.Key(t);
   bool stuck=false;if(!refused){if(t.Frozen)stuck=frozenPools.Add(key);else frozenPools.Remove(key);}
   if(!refused&&!stuck)return true;Token used;trackedQuotes.TryGetValue(key,out used);double? gap=used!=null&&used.Price>0&&t.Price>0?(double?)((t.Price.Value/used.Price.Value-1)*100):null;
   DiagnosticsLog.Write("cotacao_integridade",PhotoHeader,flow,stuck?"Congelada":t.Photo==Photo.Older?"Antiga, recusada":"Ordem incerta, recusada",t.Address,t.Pair,t.Dex,t.Price,used==null?null:used.Price,gap,t.Liquidity,used==null?null:used.Liquidity,t.Origin,t.Seen,t.FirstSeen,t.NotBefore==DateTime.MinValue?(DateTime?)null:t.NotBefore,t.Processed,(t.Seen-t.FirstSeen).TotalSeconds,t.CacheAge);
   return !refused;
  }
  // The follow-up of studies, observations and trade sheets measures prices but never changes what the engine uses. Its quotes are judged against the
  // engine's own and against the ones the follow-up already received, which nobody else remembers. False = the raw answer is only recorded.
  readonly QuoteLedger followLedger=new QuoteLedger{Strict=true};
  bool Measurable(Token t,string flow){
   DiagnosticsLog.Quote(t,flow);t.Processed=DateTime.UtcNow;ledger.See(t,false);var engine=t.Photo;var first=t.FirstSeen;followLedger.See(t);if(first<t.FirstSeen)t.FirstSeen=first;
   if(engine==Photo.Older||engine==Photo.Unsure)t.Photo=engine;if(!QuoteLedger.Refused(t)&&!t.Frozen)return true;
   Token used;trackedQuotes.TryGetValue(ObservationResearch.Key(t),out used);
   DiagnosticsLog.Write("cotacao_integridade",PhotoHeader,flow,t.Photo==Photo.Older?"Antiga, recusada":t.Photo==Photo.Unsure?"Ordem incerta, recusada":"Congelada, recusada",t.Address,t.Pair,t.Dex,t.Price,used==null?null:used.Price,used!=null&&used.Price>0&&t.Price>0?(double?)((t.Price.Value/used.Price.Value-1)*100):null,t.Liquidity,used==null?null:used.Liquidity,t.Origin,t.Seen,t.FirstSeen,t.NotBefore==DateTime.MinValue?(DateTime?)null:t.NotBefore,t.Processed,(t.Seen-t.FirstSeen).TotalSeconds,t.CacheAge);
   return false;
  }
  internal string QuoteCounts(){return "Cotações desta sessão: "+Fmt.Count(ledger.Counts[(int)Photo.New])+" novas, "+Fmt.Count(ledger.Counts[(int)Photo.Repeated])+" repetidas pela fonte, "+Fmt.Count(ledger.Counts[(int)Photo.Older]+ledger.Counts[(int)Photo.Unsure])+" recusadas por serem antigas ou de ordem incerta"+(frozenPools.Count>0?", "+frozenPools.Count+(frozenPools.Count==1?" pool com cotação congelada":" pools com cotação congelada"):"")+".";}
 }
}
