using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // ---- Who keeps the record of the three networks. The ones that tell only put a fact in a line and go on: reading, calculating and writing happen in the background, one step at a time.
 public sealed class PostKeeper {
  public const int MostWaiting=60000;public const string Study="pos-operacao";
  public readonly PostStore[] Stores;readonly ConcurrentQueue<object> waiting=new ConcurrentQueue<object>();int count,lost,running;volatile bool closed;readonly object work=new object();readonly long[] beats;
  public Func<DateTime> Clock=()=>DateTime.UtcNow;public TimeZoneInfo Zone=TimeZoneInfo.Local;public Action<string> Made; // Made = a report was written. It is called in the background
  public string Fault{get;private set;}public int Steps{get;private set;}
  public PostKeeper(string folder,params string[] chains){Stores=chains.Select(c=>new PostStore(c,Path.Combine(folder,c))).ToArray();beats=new long[Stores.Length];}
  public PostStore Of(string chain){return Stores.FirstOrDefault(s=>s.Chain==chain);}
  public static string ChainOf(object fact){var e=fact as TradeEntry;if(e!=null)return e.Asset.Chain;var m=fact as TradeMark;if(m!=null)return m.Asset.Chain;var s=fact as TradeSale;if(s!=null)return s.Chain;var r=fact as TradeRefusal;if(r!=null)return r.Asset.Chain;var f=fact as TradeFound;if(f!=null)return f.Chain;var p=fact as TradePast;return p==null?null:p.Chain;}

  static DateTime TimeOf(object fact){var m=fact as TradeMark;if(m!=null)return m.KnownAt;var e=fact as TradeEntry;if(e!=null)return e.At;var s=fact as TradeSale;if(s!=null)return s.At;var f=fact as TradeFound;if(f!=null)return f.At;var r=fact as TradeRefusal;return r!=null?r.At:DateTime.MaxValue;}

  // From any thread, in less than a millisecond.
  public void Hear(object fact){
   if(closed||fact==null)return;string chain=ChainOf(fact);if(chain==null)return;Beat(chain);
   // A purchase and a sale always enter. The quotes are the ones that wait outside when there are too many.
   if(count>=MostWaiting&&(fact is TradeMark||fact is TradeRefusal||fact is TradeFound)){System.Threading.Interlocked.Increment(ref lost);return;}System.Threading.Interlocked.Increment(ref count);waiting.Enqueue(fact);
  }
  // What the scanners read in any market. Only the followed ones stay.
  public string Build{set{foreach(var s in Stores)s.Build=value;}}
  // Every token that a source of the program showed counts once a day, even the ones that nobody evaluated. Of BNB Chain the ones that count are those of its own engine.
  ConcurrentDictionary<string,byte> met=new ConcurrentDictionary<string,byte>(StringComparer.Ordinal);
  public void Met(string chain,string address,DateTime at){
   if(closed||Of(chain)==null)return;string key=chain+"|"+address+"|"+at.Ticks/TimeSpan.TicksPerDay;if(!met.TryAdd(key,0))return;if(met.Count>60000)met=new ConcurrentDictionary<string,byte>(StringComparer.Ordinal);Hear(new TradeFound{Chain=chain,Address=address,At=at});
  }
  public void Hear(MarketPoint p){
   Beat(p.Asset.Chain);if(p.Asset.Chain!=Chains.Bsc)Met(p.Asset.Chain,p.Asset.Address,p.KnownAt);var s=Of(p.Asset.Chain);if(s==null||!s.Wants(p.Asset.AssetId))return;bool empty=!p.PriceUsd.HasValue||p.LiquidityUsd==0;
   Hear(new TradeMark{Asset=p.Asset,Source=p.Source,KnownAt=p.KnownAt,SourceAt=p.SourceAt,Price=empty?null:p.PriceUsd,Liquidity=p.LiquidityUsd,Why=empty?p.LiquidityUsd==0?"mercado sem liquidez":p.Why:null});
  }
  // The network is being seen, even without operations.
  public void Beat(string chain){for(int i=0;i<Stores.Length;i++)if(Stores[i].Chain==chain)System.Threading.Interlocked.Exchange(ref beats[i],Clock().Ticks);}
  public bool Wants(string chain,string assetId){var s=Of(chain);return s!=null&&s.Wants(assetId);}

  // Once a second, in the thread of the window.
  public Task Step(){if(closed||System.Threading.Interlocked.CompareExchange(ref running,1,0)!=0)return null;return Task.Run(()=>{try{lock(work)if(!closed)Turn(true);}finally{System.Threading.Interlocked.Exchange(ref running,0);}});}
  internal void Turn(bool reports){lock(work)TurnAlone(reports);}
  void TurnAlone(bool reports){
   var now=Clock();Steps++;
   try{
    // Nothing is taken from the line before the files were read, so nothing old can hide something new.
    foreach(var s in Stores)s.Ready();object one;int most=count;var batch=new List<object>();while(most-->0&&waiting.TryDequeue(out one)){System.Threading.Interlocked.Decrement(ref count);batch.Add(one);}
    // A sale of BNB Chain is read up to a second after it happened. In the order of the times, no quote of after it counts as one of before.
    foreach(var fact in batch.OrderBy(TimeOf)){var s=Of(ChainOf(fact));if(s!=null)s.Take(fact);}
    int gone=System.Threading.Interlocked.Exchange(ref lost,0);for(int i=0;i<Stores.Length;i++){long b=System.Threading.Interlocked.Read(ref beats[i]);if(b>0)Stores[i].Beat(new DateTime(b,DateTimeKind.Utc));if(gone>0)Stores[i].Count("cotações perdidas por excesso, nas três redes",gone);Stores[i].Work(now);}
    if(reports)foreach(var s in Stores)foreach(var path in PostWriter.Write(s,now,Zone)){var made=Made;if(made!=null)made(path);}Fault=Stores.Select(s=>s.Fault).FirstOrDefault(f=>f!=null);
   }catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="leitura ou gravação falhou: "+e.GetType().Name;}
  }
  // What was in the line is written. A report that is due waits for the next opening.
  public void Close(){lock(work){if(closed)return;Turn(false);closed=true;foreach(var s in Stores)s.Close();}}
 }

 // ---- BNB Chain goes on with its engine, and its records become the common facts here. Nothing of this is read by a decision.
 public static class PostBnb {
  public const string Manual="manual";
  static double? N(double? v){return Fmt.Known(v)&&v>=0?v:null;}
  public static string OldCohort(string engine,string config){return "histórico "+(string.IsNullOrEmpty(engine)?"Legado":engine)+", parâmetros "+(string.IsNullOrEmpty(config)?"não registrados":History.Hash(config,12));}
  // Null when the record has no price or no contract: an operation is never completed with a guess.
  public static TradeEntry Entry(string wallet,Trade t,string pair,string dex,EntryFacts f,string creator,int minutes,double? liquidity,string cohort,string origin){
   if(t==null||string.IsNullOrEmpty(t.PositionId)||!PublicApi.IsAddress(t.Address)||!(t.FillPrice>0)||!(t.Amount>0)||t.Costs==null||!(t.Costs.Net>0))return null;bool manual=string.IsNullOrEmpty(t.Strategy);var at=t.Time.ToUniversalTime();
   var e=new TradeEntry{Asset=new AssetKey(t.Address,pair??t.Pair,dex),Cohort=origin==null&&manual?Manual:cohort,Wallet=wallet,Strategy=t.Strategy,PositionId=t.PositionId,Symbol=t.Symbol,Reason=manual?"Compra manual":t.Thesis,Creator=PublicApi.IsAddress(creator)?creator.ToLowerInvariant():null,Origin=origin,At=at,Price=t.FillPrice.Value,Spent=t.Amount,Quantity=t.Costs.Net/t.FillPrice.Value,Costs=OrderCosts.Of(t.Costs),MaxMinutes=minutes,Liquidity=N(liquidity)};
   e.Labels["dex"]=e.Asset.Dex;if(!string.IsNullOrEmpty(t.EntryProfile))e.Labels["perfil"]=t.EntryProfile;if(!string.IsNullOrEmpty(t.EntryNarrative))e.Labels["narrativa"]=t.EntryNarrative;if(!manual)e.Labels["estrategia"]=t.Strategy;
   if(f==null)return e;if(!string.IsNullOrEmpty(f.Structure))e.Labels["estrutura"]=f.Structure;
   // The engine watches from WatchPrice, plans at PlanPrice and buys at the price of the fill. The delay counts from the first of them, which is when the token had already passed every rule.
   e.DecisionPrice=f.WatchPrice>0?f.WatchPrice:f.PlanPrice>0?f.PlanPrice:t.PlannedPrice>0?t.PlannedPrice:null;if(!e.Liquidity.HasValue)e.Liquidity=N(f.Liquidity);if(N(f.Age).HasValue)e.PairCreatedAt=Age(at,f.Age.Value);var x=e.Traits;
   x[TradeTraits.Liquidity]=N(f.Liquidity);x[TradeTraits.Volume]=N(f.Volume);x[TradeTraits.Change]=Fmt.Known(f.Change)?f.Change:null;x[TradeTraits.Age]=N(f.Age);x[TradeTraits.Cap]=N(f.MC);x[TradeTraits.Buys]=N(f.Buys);x[TradeTraits.Sells]=N(f.Sells);x[TradeTraits.Score]=N(f.Score);x[TradeTraits.Risk]=N(f.Risk);x[TradeTraits.Narrative]=N(f.Narrative);
   x[TradeTraits.Top]=N(f.Top);x[TradeTraits.Dev]=N(f.Dev);x[TradeTraits.Holders]=N(f.Holders);x[TradeTraits.BuyTax]=N(f.BuyTax);x[TradeTraits.SellTax]=N(f.SellTax);x[TradeTraits.RoundTrip]=RoundTrip(f.Costs);if(f.Unknown!=null)x[TradeTraits.Unknowns]=f.Unknown.Count;return e;
  }
  static DateTime? Age(DateTime at,double minutes){return minutes<5e6?(DateTime?)at.AddMinutes(-minutes):null;}
  public static double? RoundTrip(Viability v){return v==null||!v.RoundTripPct.HasValue?(double?)null:Math.Max(0,-v.RoundTripPct.Value);}
  // The time of a trade that was read from the disk has only milliseconds, so the number of the sale uses them too.
  public static TradeSale Sale(string wallet,Trade t,double? liquidity,bool drained){
   if(t==null||string.IsNullOrEmpty(t.PositionId))return null;double price=t.FillPrice>0?t.FillPrice.Value:0;if(price==0&&!drained)return null;var at=t.Time.ToUniversalTime();
   return new TradeSale{Chain=Chains.Bsc,Wallet=wallet,PositionId=t.PositionId,SaleId="v"+at.Ticks/TimeSpan.TicksPerMillisecond,Reason=t.Thesis,At=at,Liquidity=drained?0:N(liquidity),Pnl=t.Pnl,Price=price,Quantity=t.Costs==null||price==0?0:t.Costs.Gross/price,Received=t.Amount,Costs=OrderCosts.Of(t.Costs),Final=t.OutcomePnl.HasValue,Drained=drained};
  }
  public static TradePast Past(TradeSheet s){
   Func<double?,double?> usd=p=>p.HasValue?p.Value/100*s.Amount:(double?)null;Func<double?,DateTime?> at=m=>m.HasValue?(DateTime?)s.Opened.ToUniversalTime().AddMinutes(m.Value):null;
   var p0=new TradePast{Chain=Chains.Bsc,Wallet=s.Wallet,PositionId=s.Id,BestGross=s.BestGross,WorstGross=s.WorstGross,BestNet=usd(s.BestNet),WorstNet=usd(s.WorstNet),LowLiquidity=s.LowLiquidity,BestGrossAt=at(s.BestGrossMin),BestNetAt=at(s.BestNetMin),WorstNetAt=at(s.WorstNetMin),Readings=s.Readings??0};
   foreach(var x in s.After){int m;if(!int.TryParse(x.Key,out m)||x.Value==null)continue;var a=x.Value;bool price=a.Change.HasValue&&s.ExitPrice>0;p0.After.Add(new PostHorizon{Minutes=m,At=a.Seen==DateTime.MinValue?(DateTime?)null:a.Seen.ToUniversalTime(),Price=price?s.ExitPrice*(1+a.Change/100):null,Change=price?a.Change:null,Liquidity=a.Liquidity,Why=price?null:a.Quality??"sem cotação na janela"});if(!price&&a.Seen!=DateTime.MinValue&&!p0.EmptyAt.HasValue)p0.EmptyAt=a.Seen.ToUniversalTime();}
   return p0;
  }
  // The kind of a reason of the engine. What protects from a trap is safety even when it is a number of the market, like the minimum of liquidity.
  public static RefusalKind Kind(string reason){
   string c=ObservationResearch.Category(reason);if(c=="Limite / carteira")return RefusalKind.Portfolio;if(c=="Dados pendentes"||c=="Falha de fonte"||c=="Cotacao / qualidade"||(reason??"").StartsWith("Aguardando",StringComparison.Ordinal))return RefusalKind.Data;return Rejections.Protects(reason)?RefusalKind.Safety:RefusalKind.Market;
  }
  // The engine stops at the first rule. The audit is asked again only to say if the contract was approved at that moment, and what else was wrong.
  public static TradeRefusal Refusal(Token t,string wallet,string reason,DateTime at,string cohort,Viability v,string security){
   if(t==null||string.IsNullOrEmpty(reason)||!PublicApi.IsAddress(t.Address)||!(t.Price>0))return null;var r=new TradeRefusal{Asset=AssetKey.Of(t),Cohort=cohort,Wallet=wallet,Symbol=t.Symbol,Creator=PublicApi.IsAddress(t.Creator)?t.Creator.ToLowerInvariant():null,At=at,Price=t.Price,Liquidity=N(t.Liquidity),RoundTripPct=RoundTrip(v)};
   string wait=PaperProfile.ContractGate(t);r.Audited=security==null&&wait==null;foreach(var why in new[]{reason,security,wait}.Where(x=>!string.IsNullOrEmpty(x)))if(r.Reasons.All(x=>x.Key!=Rejections.Filter(why)))r.Reasons.Add(new RefusalReason{Kind=Kind(why),Text=why});
   var x0=r.Traits;x0[TradeTraits.Liquidity]=N(t.Liquidity);x0[TradeTraits.Volume]=N(t.Volume);x0[TradeTraits.Change]=Fmt.Known(t.Change)?t.Change:null;x0[TradeTraits.Age]=N(t.Age);x0[TradeTraits.Cap]=N(t.MC);x0[TradeTraits.Buys]=N(t.Buys);x0[TradeTraits.Sells]=N(t.Sells);x0[TradeTraits.Score]=N(t.Opportunity);x0[TradeTraits.Risk]=N(t.Risk);x0[TradeTraits.Narrative]=N(t.NarrativeScore);
   x0[TradeTraits.Top]=N(t.EffectiveTop);x0[TradeTraits.Dev]=N(t.KnownDev);x0[TradeTraits.Holders]=t.Holders;x0[TradeTraits.BuyTax]=N(t.EffectiveBuyTax);x0[TradeTraits.SellTax]=N(t.EffectiveSellTax);x0[TradeTraits.RoundTrip]=r.RoundTripPct;if(N(t.Age).HasValue)r.PairCreatedAt=Age(at,t.Age.Value);r.Labels["dex"]=r.Asset.Dex;if(!string.IsNullOrEmpty(t.Narrative))r.Labels["narrativa"]=t.Narrative;return r;
  }
  // The quotes after the sale: one request for up to thirty tokens. The batch by token may bring only the main market, so one of the missing ones is asked by its own address before anybody says that it is gone.
  public static int Follow(NetAdapter net,PostStore store,DateTime now,Action<object> tell){
   var due=store.Due(now,NetAdapter.MostTokens);if(due.Length==0)return 0;var r=net.Quotes(due.Select(k=>k.Address).Distinct().ToArray());if(!r.Ok)return 0;var found=new HashSet<string>(StringComparer.Ordinal);
   Action<NetQuote> mark=q=>{bool usable=q.Usable;found.Add(q.Key.ToString());tell(new TradeMark{Asset=q.Key,Source=q.Origin,KnownAt=q.Received,Price=usable?q.Price:null,Liquidity=q.Liquidity,Pool=OrderPool.Of(q),Why=usable?null:q.Liquidity==0?"mercado sem liquidez":q.Flag??"sem preço confiável"});};
   var wanted=new HashSet<string>(due.Select(k=>k.ToString()),StringComparer.Ordinal);foreach(var q in r.Rows)if(wanted.Contains(q.Key.ToString())&&!found.Contains(q.Key.ToString()))mark(q);
   var gone=due.FirstOrDefault(k=>!found.Contains(k.ToString())&&PublicApi.IsAddress(k.Pair));if(gone==null)return found.Count;var one=net.Exact(gone);if(!one.Ok)return found.Count;var hit=one.Rows.FirstOrDefault(q=>q.Key.Equals(gone));
   if(hit!=null)mark(hit);else tell(new TradeMark{Asset=gone,Source="DEX Screener",KnownAt=one.Received,Why="a fonte não lista mais este mercado"});return found.Count;
  }
 }
}
