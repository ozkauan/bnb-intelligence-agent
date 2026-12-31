using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // The study of an earlier discovery. It answers three questions with the same clock and the same rule for both sides: when did the scanner of today see a new
 // pool, when would the candidate have seen it, and what happened to the pools that only one of them saw. Nothing here is read by the engine.

 // ---- Why a refusal may be different later. Source = a source did not answer or the evidence is on its way. Missing = the source answered without the data.
 // Market = a measure that changes with trades or with time. Final = asking again does not change it soon. Wallet = nothing about the token. Unknown = a text that this rule does not know.
 public enum WaitKind {Unknown,Source,Missing,Market,Final,Wallet}
 public static class Recheck {
  public const string Version="D1";public const int Minutes=60,Times=5;
  static readonly KeyValuePair<WaitKind,string>[] rules={
   new KeyValuePair<WaitKind,string>(WaitKind.Wallet,"^(armazenamento|agente pausado|ja operado|limite de (posicoes|exposicao)|limite diario|saldo virtual|drawdown|risco desconhecido|setup observado|compra virtual|ordem virtual|observacao|divergencia no livro|em observacao)"),
   new KeyValuePair<WaitKind,string>(WaitKind.Final,"^(alerta critico|impostos acima|concentracao|divergencia|pool acima da idade|market cap acima|sobreposicao|padrao repetido|liquidez suspeita|cotacao: .*somente pesquisa)"),
   new KeyValuePair<WaitKind,string>(WaitKind.Source,"^(aguardando|falha de fonte|candles adiados|cotacao desatualizada|preco antigo|cotacao: (aguardando|divergencia))"),
   new KeyValuePair<WaitKind,string>(WaitKind.Missing,"nao verificad[oa]s?|dados ausentes|^distribuicao insuficiente|nao verificavel|cotacao incompleta$|^vinculos creator|^amostra bsc"),
   new KeyValuePair<WaitKind,string>(WaitKind.Market,"^(liquidez abaixo|volume 5m abaixo|momentum nao|oportunidade abaixo|market cap abaixo|pool jovem|sem setup|estrutura grafica|corpos muito)")};
  public static string Plain(string s){var b=new System.Text.StringBuilder();foreach(char c in (s??"").Normalize(System.Text.NormalizationForm.FormD))if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)b.Append(char.ToLowerInvariant(c));return Regex.Replace(b.ToString().Trim(),"^(pesquisa: |nenhum perfil: )+","");}
  public static WaitKind Of(string reason){string r=Plain(reason);if(r=="limites")return WaitKind.Market;foreach(var x in rules)if(Regex.IsMatch(r,x.Value,RegexOptions.CultureInvariant))return x.Key;return WaitKind.Unknown;}
  public static bool Passing(WaitKind k){return k==WaitKind.Source||k==WaitKind.Missing||k==WaitKind.Market;}
  // The first wait, and twice as long after each new refusal, up to 15 minutes.
  public static TimeSpan After(WaitKind k,int times){return TimeSpan.FromSeconds(Math.Min(900,(k==WaitKind.Source?60:k==WaitKind.Missing?120:180)*Math.Pow(2,Math.Min(times,6))));}
  public static string Name(WaitKind k){switch(k){case WaitKind.Source:return "espera ou falha de fonte";case WaitKind.Missing:return "dado ausente";case WaitKind.Market:return "medida de mercado";case WaitKind.Final:return "motivo que não passa logo";case WaitKind.Wallet:return "estado da carteira";default:return "motivo não classificado";}}
 }

 // ---- The periods in which one side was really looking. A pool that was born when a side was blind says nothing about that side.
 public sealed class WatchSpans {
  public sealed class Span {public DateTime From,To;}
  public List<Span> Spans=new List<Span>();
  // reach = the longest silence that still is one period.
  public void See(DateTime from,DateTime to,int reach){if(to<from)return;var last=Spans.LastOrDefault();if(last!=null&&from<=last.To.AddSeconds(reach)&&from>=last.From){if(to>last.To)last.To=to;return;}Spans.Add(new Span{From=from,To=to});if(Spans.Count>500)Spans.RemoveAt(0);}
  public bool Covers(DateTime from,DateTime to){return Spans.Any(s=>s.From<=from&&s.To>=to);}
  [ScriptIgnore] public double Hours{get{return Spans.Sum(s=>(s.To-s.From).TotalHours);}}
 }

 // ---- One token. Several pools of a token are one case, like in the scanner, and the address is the identity: the name and the symbol never are.
 public sealed class FoundCase {
  public string CA,Pair,Dex,Symbol,Born,Reason,End;public List<string> Pools=new List<string>(); // Born = who said when the pool was created: "cadeia" or "fonte"
  // All times are UTC in the clock of the computer. MinValue = it did not happen.
  public DateTime Opened,Created,Chain,Page,Scan,Judged,Approved,NowPassed,Asked,Quoted,Passed,Refused,Back,Reference,Heard,DryAt,Closed,NextFirst,NextCheck;
  public WaitKind Wait;public int Asks,Empty,Refusals,Checks,Skipped;public double? Price,Liquidity,High,Low;public bool Dry;
  public Dictionary<string,double?> Moves=new Dictionary<string,double?>(),Depths=new Dictionary<string,double?>();
  // Tried = the last question. Apart = the questions that do not make the next one wait longer. Alone = the first quote that the queue got by itself. Fresh = the last pool that arrived before a quote.
  // Own = when the queue saw it out of the filters of the market, without a word of the engine. Later = the token had another case before. Late = the pools that arrived after the quote.
  public DateTime Tried,Alone,Fresh,Own;public int Apart;public bool Later;public List<LatePool> Late=new List<LatePool>();
  [ScriptIgnore] public bool Open{get{return End==null;}}
  // The result is always of one pool. A token that came back is only measured in what is new.
  public bool Takes(string pair){return Is(Reference)?string.Equals(pair,Pair,StringComparison.OrdinalIgnoreCase):!Later||Pools.Contains((pair??"").ToLowerInvariant());}
  // The candidate is the scanner of today plus the chain, so its first quote is the first of the two.
  [ScriptIgnore] public DateTime First{get{return !Is(Scan)||Is(Quoted)&&Quoted<Scan?Quoted:Scan;}}
  // The file gives an empty time back with the zone of the computer, so it is not exactly MinValue.
  public static bool Is(DateTime d){return d.Year>2000;}
 }
 public sealed class LatePool {public string CA,Pair,Dex,Born;public DateTime Created,Chain,Page,Scan;}
 public sealed class ScoutAsk {public FoundCase Case;public string Why;public DateTime Due;}

 // A new pool read from the event of the factory that created it.
 public sealed class NewPool {public string CA,Pair,Quote;public long Block;}
 public static class FactoryLog {
  public const string V2="0xca143ce32fe78f1f7019d7d551a6402fc5350c73",V3="0x0bfbcf9fa4f9c56b0f40a671ad40e0805a091865",Dex="pancakeswap",
   PairCreated="0x0d3648bd0f6ba80134a33ba9275ac585d9d315f0ad8355cddefde31afa28d0e9",PoolCreated="0x783cca1c0412dd0d695e784568c96da2e9c22ff989357a2e8b1d9b2b4e6b7118";
  // What a pool is paid with. The other side is the asset. WBNB, USDT, USDC, BUSD, USD1, FDUSD, CAKE, ETH and BTCB.
  static readonly HashSet<string> money=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"0xbb4cdb9cbd36b01bd1cbaebf2de08d9173bc095c","0x55d398326f99059ff775485246999027b3197955","0x8ac76a51cc950d9822d68b83fe1ad97b32cd580d","0xe9e7cea3dedca5984780bafc599bd69add087d56","0x8d0d000ee44948fc98c9b98a4fa4921476f08b0d","0xc5f0f7b66764f6ec8c8dff7ba683102295e16409","0x0e09fabb73bd3ade0a17ecc321fd13a19e81ce82","0x2170ed0880ac9a755fd29b2688956bd959f933f8","0x7130d2a12b9bcbfae4f2634d864a1ee1ce3ead9c"};
  internal static bool IsMoney(string ca){return ca!=null&&money.Contains(ca);}
  static string Side(string word){return word!=null&&Regex.IsMatch(word,"^0x0{24}[0-9a-fA-F]{40}$")?"0x"+word.Substring(26).ToLowerInvariant():null;}
  // Null with a reason: the event is not a new asset, or it cannot be read. It is counted, never guessed.
  public static NewPool Read(ChainLog l,out string why){
   why="evento ilegível";if(l==null||l.Topics==null||l.Topics.Length<3||l.Data==null)return null;bool v2=l.Topics[0]==PairCreated&&l.Topics.Length==3,v3=l.Topics[0]==PoolCreated&&l.Topics.Length==4;if(!v2&&!v3||!Regex.IsMatch(l.Data,"^0x[0-9a-fA-F]{128}$"))return null;
   string a=Side(l.Topics[1]),b=Side(l.Topics[2]),pair=Side("0x"+l.Data.Substring(v2?2:66,64));if(a==null||b==null||pair==null||pair==ChainPlaces.Zero)return null;
   bool x=money.Contains(a),y=money.Contains(b);if(x==y){why=x?"par entre duas moedas conhecidas":"par sem moeda conhecida";return null;}why=null;return new NewPool{CA=x?b:a,Quote=x?a:b,Pair=pair,Block=l.Block};
  }
 }

 // ---- The page of new pools that the scanner of today works with, read from its own memory. It is never asked again for this study.
 public sealed class PageRow {public string CA,Pair;public DateTime? Created;}
 public sealed class NewPage {public DateTime Seen;public PageRow[] Rows;}
 public static partial class PublicApi {
  internal const string NewPoolsUrl="https://api.geckoterminal.com/api/v2/networks/bsc/new_pools";
  // Null = nothing in memory, or the scanner is using it now. It never waits, because the scanner holds this lock while it downloads.
  internal static NewPage NewPoolsPage(){
   object value;DateTime seen;if(!System.Threading.Monitor.TryEnter(GeckoBudgetLock))return null;try{GeckoCacheValue c;if(!GeckoCache.TryGetValue(NewPoolsUrl,out c))return null;value=c.Value;seen=c.Seen;}finally{System.Threading.Monitor.Exit(GeckoBudgetLock);}
   return new NewPage{Seen=seen,Rows=A(V(value,"data")).Select(r=>{var a=V(r,"attributes");string id=S(V(V(V(r,"relationships"),"base_token"),"data"),"id"),ca=id.StartsWith("bsc_",StringComparison.Ordinal)?id.Substring(4).ToLowerInvariant():null;DateTime at;
    return new PageRow{CA=ca,Pair=S(a,"address").ToLowerInvariant(),Created=DateTime.TryParse(S(a,"pool_created_at"),Inv,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out at)?(DateTime?)at:null};}).Where(r=>IsAddress(r.CA)).ToArray()};
  }
 }
 // The real renewals of that page. The scanner asks for it every 90 s, but an answer from memory also restarts the 90 s, so the page is only downloaded when a
 // request falls after the 120 s of the memory: 180 to 240 s, and more when the budget of the source refuses it.
 public sealed class Renewals {
  public DateTime Last;public int Count,Full;public List<double> Gaps=new List<double>();HashSet<string> before=new HashSet<string>();
  public const string Header="intervalo_s,linhas,linhas_novas,sem_repeticao,criacao_mais_nova_s,criacao_mais_antiga_s";
  // Null = the same page as before. Full = every row was new, so older pools may have passed by without being seen.
  public object[] See(NewPage p,TimeSpan shift){
   if(p==null||p.Seen<=Last)return null;double? gap=Last==DateTime.MinValue?(double?)null:(p.Seen-Last).TotalSeconds;var now=new HashSet<string>(p.Rows.Select(r=>r.Pair));int fresh=now.Count(x=>!before.Contains(x));bool full=before.Count>0&&now.Count>0&&fresh==now.Count;
   Last=p.Seen;Count++;if(full)Full++;if(gap.HasValue){Gaps.Add(gap.Value);if(Gaps.Count>3000)Gaps.RemoveAt(0);}before=now;var ages=p.Rows.Where(r=>r.Created.HasValue).Select(r=>(p.Seen+shift-r.Created.Value).TotalSeconds).ToArray();
   return new object[]{gap.HasValue?(double?)Math.Round(gap.Value,1):null,now.Count,fresh,full,ages.Length==0?(double?)null:Math.Round(ages.Min()),ages.Length==0?(double?)null:Math.Round(ages.Max())};
  }
 }

 public sealed class DiscoveryBook {
  public const string Version="D2",NoQuoteEnd="sem cotação em 60 minutos",DryEnd="perdeu a liquidez";public const int MostOpen=1000,MostKept=8000,MostWaiting=2000,FirstMinutes=60,Room=30,CloseMinutes=70,RefusedAgain=90,FreeAgain=45;
  public static readonly int[] Horizons={5,15,30,60};
  public const double DryPart=.01,Rise=50;
  public DateTime Began;public WatchSpans ChainOn=new WatchSpans(),ScanOn=new WatchSpans();public Dictionary<string,int> Counts=new Dictionary<string,int>(StringComparer.Ordinal);public List<FoundCase> All=new List<FoundCase>();
  public List<LatePool> Waiting=new List<LatePool>(); // read in the chain when the study was full
  readonly Dictionary<string,FoundCase> cases=new Dictionary<string,FoundCase>(StringComparer.OrdinalIgnoreCase),pools=new Dictionary<string,FoundCase>(StringComparer.OrdinalIgnoreCase);
  [ScriptIgnore] public Action<FoundCase> Finished=c=>{};
  public DiscoveryBook(){}public DiscoveryBook(DateTime now){Began=now;}
  // After reading from the disk.
  public void Rebuild(){cases.Clear();pools.Clear();foreach(var c in All){cases[c.CA]=c;foreach(var p in c.Pools)pools[p]=c;}}
  public void Count(string what,int n=1){int v;Counts.TryGetValue(what,out v);Counts[what]=v+n;}
  public int Got(string what){int v;return Counts.TryGetValue(what,out v)?v:0;}
  [ScriptIgnore] public int Running{get{return All.Count(c=>c.Open);}}
  public FoundCase Find(string ca){FoundCase c;return ca!=null&&cases.TryGetValue(ca,out c)?c:null;}
  FoundCase Take(string ca,string pair,string dex,DateTime created,string born,DateTime now){
   ca=ca.ToLowerInvariant();pair=(pair??"").ToLowerInvariant();FoundCase c;bool back=cases.TryGetValue(ca,out c)&&Returns(c,pair,created);
   if(c==null||back){
    if(Running>=MostOpen){Count("sem vaga no estudo");return null;}if(All.Count>=MostKept){var old=All.First(x=>!x.Open);Forget(old);}if(back)Count("token que voltou com pool novo");
    c=new FoundCase{CA=ca,Later=back,Pair=pair,Dex=dex,Created=created,Born=FoundCase.Is(created)?born:null,Opened=now,NextFirst=now};cases[ca]=c;All.Add(c);
   }
   if(pair.Length>0&&!pools.ContainsKey(pair)){pools[pair]=c;c.Pools.Add(pair);if(c.Pools.Count>1){Count("outro pool do mesmo token");if(c.Open)Another(c,pair,dex,created,born,now);}}return c;
  }
  // The case of a token ended without a price, or with its liquidity gone, and a pool that did not exist yet appeared: it is a new discovery. A token that was followed to the end alive is not.
  bool Returns(FoundCase c,string pair,DateTime created){return !c.Open&&(c.End==NoQuoteEnd||c.End==DryEnd)&&pair.Length>0&&!pools.ContainsKey(pair)&&FoundCase.Is(created)&&created>c.Opened;}
  // Before the first quote, a new pool begins the questions again. After it, the pool waits aside: it is only looked at when the measured one dies.
  static void Another(FoundCase c,string pair,string dex,DateTime created,string born,DateTime now){if(!FoundCase.Is(c.Reference)){c.Fresh=now;c.NextFirst=now;c.Apart=c.Asks;}else c.Late.Add(new LatePool{CA=c.CA,Pair=pair,Dex=dex,Created=created,Born=FoundCase.Is(created)?born:null});}
  void Forget(FoundCase c){All.Remove(c);FoundCase now;if(cases.TryGetValue(c.CA,out now)&&now==c)cases.Remove(c.CA);foreach(var p in c.Pools)if(pools.TryGetValue(p,out now)&&now==c)pools.Remove(p);}

  // ---- What each side saw
  public void OnChain(NewPool p,DateTime created,DateTime now){
   FoundCase had;LatePool late=null;if(pools.TryGetValue(p.Pair,out had))late=had.Late.FirstOrDefault(x=>x.Pair==p.Pair);if(had!=null&&FoundCase.Is(late==null?had.Chain:late.Chain)||Waiting.Any(x=>x.Pair==p.Pair)){Count("evento repetido");return;}
   var c=Take(p.CA,p.Pair,FactoryLog.Dex,created,"cadeia",now);if(c==null){Waiting.Add(new LatePool{CA=p.CA,Pair=p.Pair,Dex=FactoryLog.Dex,Created=created,Born="cadeia",Chain=now});if(Waiting.Count>MostWaiting){Waiting.RemoveAt(0);Count("sem vaga até o fim");}return;}
   late=c.Late.FirstOrDefault(x=>x.Pair==p.Pair);if(late!=null){late.Chain=now;late.Created=created;late.Born="cadeia";return;}
   if(!FoundCase.Is(c.Chain)){c.Chain=now;if(c.Born!="cadeia"&&c.Pair==p.Pair){c.Created=created;c.Born="cadeia";}}}
  public void OnPage(PageRow r,DateTime seen,TimeSpan shift){if(!r.Created.HasValue)return;var born=r.Created.Value-shift;if(born<Began)return;var c=Take(r.CA,r.Pair,null,born,"fonte",seen);if(c==null)return;var late=c.Late.FirstOrDefault(x=>x.Pair==r.Pair);if(late!=null){if(!FoundCase.Is(late.Page))late.Page=seen;}else if(!FoundCase.Is(c.Page))c.Page=seen;}
  // A quote of the program, by any flow. Only the scanner discovers; the others are readings.
  public void Heard(string ca,string pair,string dex,string symbol,double? price,double? liquidity,double? age,DateTime seen,bool scan,bool passes){
   if(scan)ScanOn.See(seen,seen,180);var born=age.HasValue?seen.AddMinutes(-age.Value):DateTime.MinValue;var c=Find(ca);if(scan&&born>=Began&&(c==null||Returns(c,(pair??"").ToLowerInvariant(),born)))c=Take(ca,pair,dex,born,"fonte",seen);if(c==null)return;
   if(scan)foreach(var l in c.Late)if(!FoundCase.Is(l.Scan)&&string.Equals(l.Pair,pair,StringComparison.OrdinalIgnoreCase))l.Scan=seen;if(c.Later&&!c.Takes(pair)&&!FoundCase.Is(c.Reference))return;if(!c.Open){if(scan&&!FoundCase.Is(c.Scan))c.Scan=seen;return;}
   if(scan&&!FoundCase.Is(c.Scan))c.Scan=seen;c.Heard=seen;c.Symbol=c.Symbol??symbol;if(passes&&!FoundCase.Is(c.NowPassed))c.NowPassed=seen;if(c.Dex==null)c.Dex=dex;Reading(c,pair,price,liquidity,seen);
  }
  // What the engine decided. A refusal that may pass keeps the token here after the scanner forgets it.
  public void Decided(string ca,string pair,string dex,string reason,bool refused,DateTime now){
   var c=Find(ca);var kind=refused?Recheck.Of(reason):WaitKind.Unknown;if(refused){Count("recusas: "+Recheck.Name(kind));}
   if(c==null){if(!refused||!Recheck.Passing(kind)||!PublicApi.IsAddress(ca))return;c=Take(ca,pair,dex,DateTime.MinValue,null,now);if(c==null)return;c.Heard=now;}
   if(!c.Open)return;if(!FoundCase.Is(c.Judged))c.Judged=now;if(!refused){if(!FoundCase.Is(c.Approved))c.Approved=now;c.Wait=WaitKind.Unknown;return;}
   if(!FoundCase.Is(c.Refused))c.Refused=now;c.Refusals++;c.Reason=reason;c.Wait=kind;c.NextCheck=now+Recheck.After(kind,c.Checks);
  }

  // ---- What to ask next. New pools without a quote, results that are due and temporary refusals have a part of the request each, and what one does not use goes
  // to the next. What the program already reads by itself is not asked.
  public List<ScoutAsk> Pick(DateTime now,int room=Room){
   var first=new List<ScoutAsk>();var due=new List<ScoutAsk>();var again=new List<ScoutAsk>();var free=new List<ScoutAsk>();
   foreach(var c in All){if(!c.Open||now-c.Heard<TimeSpan.FromSeconds(45))continue;
    if(!FoundCase.Is(c.Reference)){if(now>=c.NextFirst)first.Add(new ScoutAsk{Case=c,Why="primeira cotação",Due=c.NextFirst});else if(now-c.Tried>=TimeSpan.FromSeconds(FreeAgain))free.Add(new ScoutAsk{Case=c,Why="vaga livre",Due=c.Tried});continue;}
    int h=DueHorizon(c,now);if(h>0){due.Add(new ScoutAsk{Case=c,Why="resultado",Due=c.Reference.AddMinutes(h)+Window(h)});continue;}
    if(Recheck.Passing(c.Wait)&&c.Checks<Recheck.Times&&!c.Dry&&now>=c.NextCheck&&now-c.Heard>=TimeSpan.FromSeconds(RefusedAgain)&&now-(FoundCase.Is(c.Refused)?c.Refused:c.Own)<TimeSpan.FromMinutes(Recheck.Minutes))again.Add(new ScoutAsk{Case=c,Why="reavaliação",Due=c.NextCheck});}
   // The pools that were asked fewer times first, and the newest of them: an old one without a quote usually never gets one.
   first=first.OrderBy(a=>a.Case.Asks).ThenByDescending(a=>a.Case.Created).ToList();due=due.OrderBy(a=>a.Due).ToList();again=again.OrderBy(a=>a.Case.Wait==WaitKind.Source?0:a.Case.Wait==WaitKind.Missing?1:2).ThenBy(a=>a.Due).ToList();
   var pick=first.Take(room*2/5).Concat(due.Take(room/3)).Concat(again.Take(room*4/15)).ToList();foreach(var a in due.Concat(first).Concat(again)){if(pick.Count>=room)break;if(!pick.Contains(a))pick.Add(a);}
   foreach(var a in first.Concat(due).Concat(again))if(!pick.Contains(a))a.Case.Skipped++;
   // A request that goes anyway has empty places. They cost nothing, so whoever still waits for the first quote goes in them, and the wait of the queue does not change.
   if(pick.Count>0)pick.AddRange(free.OrderBy(a=>a.Due).ThenByDescending(a=>a.Case.Created).Take(room-pick.Count));return pick;
  }
  static TimeSpan Window(int h){return TimeSpan.FromMinutes(h<=15?3:6);}
  static int DueHorizon(FoundCase c,DateTime now){if(c.Dry)return 0;foreach(int h in Horizons){var at=c.Reference.AddMinutes(h);if(now>=at&&now<=at+Window(h)&&!c.Moves.ContainsKey(h.ToString(CultureInfo.InvariantCulture)))return h;}return 0;}
  public void Asking(IEnumerable<ScoutAsk> list,DateTime now){foreach(var a in list){var c=a.Case;if(!FoundCase.Is(c.Asked))c.Asked=now;c.Asks++;c.Tried=now;if(a.Why=="vaga livre")c.Apart++;if(a.Why=="primeira cotação")c.NextFirst=now.AddSeconds(Math.Min(600,45*Math.Pow(1.6,Math.Max(0,c.Asks-c.Apart-1))));if(a.Why=="reavaliação"){c.Checks++;c.NextCheck=now+Recheck.After(c.Wait,c.Checks);}Count("pedidos: "+a.Why);}}
  // The answer of the candidate. rows = one quote for each token, already chosen by the same rule that the scanner uses.
  public void Answered(IEnumerable<ScoutAsk> list,ICollection<string> failed,Dictionary<string,Token> rows,Func<Token,bool> passes,DateTime now){
   foreach(var a in list){var c=a.Case;if(failed.Contains(c.CA)){Count("pedidos sem resposta");if(a.Why=="reavaliação"){c.Checks--;c.NextCheck=now.AddSeconds(60);}else if(a.Why=="primeira cotação"){c.NextFirst=now.AddSeconds(60);c.Apart++;}continue;}
    Token t;if(!rows.TryGetValue(c.CA,out t)){c.Empty++;continue;}if(!FoundCase.Is(c.Quoted))c.Quoted=t.Seen;if(!FoundCase.Is(c.Alone)&&(a.Why=="primeira cotação"||a.Why=="vaga livre"))c.Alone=t.Seen;c.Symbol=c.Symbol??t.Symbol;if(!FoundCase.Is(c.Reference)&&t.Price>0&&t.Liquidity>0)c.Pair=t.Pair.ToLowerInvariant();
    bool ok=passes(t);if(ok&&!FoundCase.Is(c.Passed))c.Passed=t.Seen;if(ok&&FoundCase.Is(c.Refused)&&!FoundCase.Is(c.Back)&&t.Seen>c.Refused)c.Back=t.Seen;Reading(c,t.Pair,t.Price,t.Liquidity,t.Seen);
    // Nobody else judges a pool that only the queue sees. Out of the filters now does not mean out of them in three minutes.
    if(c.Refusals==0&&!FoundCase.Is(c.Judged)&&FoundCase.Is(c.Reference)){if(ok)c.Wait=WaitKind.Unknown;else if(!FoundCase.Is(c.Own)){c.Own=now;c.Wait=WaitKind.Market;c.NextCheck=now+Recheck.After(WaitKind.Market,0);}}
   }
  }
  // The result is measured in one pool, from the first usable quote of any side. A reading outside a window measures nothing, and nothing is filled in.
  static void Reading(FoundCase c,string pair,double? price,double? liquidity,DateTime at){
   if(!c.Open)return;if(!FoundCase.Is(c.Reference)){if(price>0&&liquidity>0){c.Reference=at;c.Price=price;c.Liquidity=liquidity;c.Pair=(pair??"").ToLowerInvariant();}return;}
   if(!string.Equals(pair,c.Pair,StringComparison.OrdinalIgnoreCase)||at<=c.Reference||at>c.Reference.AddMinutes(66))return;if(liquidity.HasValue&&liquidity<=c.Liquidity*DryPart&&!c.Dry){c.Dry=true;c.DryAt=at;}
   if(!(price>0)||c.Dry)return;double move=Math.Round((price.Value/c.Price.Value-1)*100,3);if(!(c.High>=move))c.High=move;if(!(c.Low<=move))c.Low=move;
   foreach(int h in Horizons){string k=h.ToString(CultureInfo.InvariantCulture);var due=c.Reference.AddMinutes(h);if(!c.Moves.ContainsKey(k)&&at>=due&&at<=due+Window(h)){c.Moves[k]=move;c.Depths[k]=liquidity;}}
  }
  public void Step(DateTime now){
   foreach(var c in All.Where(c=>c.Open).ToArray()){string end=null;
    if(!FoundCase.Is(c.Reference)){if(now-(c.Fresh>c.Opened?c.Fresh:c.Opened)>=TimeSpan.FromMinutes(FirstMinutes))end=NoQuoteEnd;}else if(c.Dry)end=DryEnd;
    else if(now-c.Reference>=TimeSpan.FromMinutes(CloseMinutes))end=c.Moves.Count==Horizons.Length?"acompanhado até o fim":"acompanhado em parte";
    if(end==null)continue;c.End=end;c.Closed=now;Finished(c);if(end==DryEnd&&c.Late.Count>0)Follow(c,now);}
   Admit(now);
   foreach(var c in All.Where(c=>!c.Open&&now-c.Closed>TimeSpan.FromHours(48)).ToArray())Forget(c);
  }
  // The liquidity went from one pool to another of the same token: the new pool goes on in a case of its own, with the times at which each side saw it.
  void Follow(FoundCase c,DateTime now){
   var l=c.Late.OrderBy(x=>x.Created).Last();var n=new FoundCase{CA=c.CA,Pair=l.Pair,Dex=l.Dex,Symbol=c.Symbol,Created=l.Created,Born=l.Born,Opened=now,NextFirst=now,Chain=l.Chain,Page=l.Page,Scan=l.Scan,Later=true};foreach(var x in c.Late){n.Pools.Add(x.Pair);pools[x.Pair]=n;}cases[n.CA]=n;All.Add(n);Count("pool novo de quem perdeu a liquidez");
  }
  // The newest first: it is the one that still can be seen early. After an hour the wait ends, counted.
  void Admit(DateTime now){
   if(Waiting.Count==0)return;int old=Waiting.RemoveAll(w=>now-w.Chain>TimeSpan.FromMinutes(FirstMinutes));if(old>0)Count("sem vaga até o fim",old);int room=MostOpen-Running;
   while(room-->0&&Waiting.Count>0){var w=Waiting[Waiting.Count-1];Waiting.RemoveAt(Waiting.Count-1);var c=Take(w.CA,w.Pair,w.Dex,w.Created,w.Born,now);if(c==null)return;if(!FoundCase.Is(c.Chain))c.Chain=w.Chain;Count("entrou quando abriu vaga");}
  }
  // Only pools whose whole beginning was looked at by both sides are compared.
  public bool Fair(FoundCase c){return FoundCase.Is(c.Created)&&c.Created>=Began&&ChainOn.Covers(c.Created,c.Created)&&ScanOn.Covers(c.Created,c.Created.AddMinutes(10));}
  public const string Header="ca,par,dex,pools,criado_utc,origem_da_criacao,comparavel,lado,visto_na_cadeia_utc,na_pagina_do_scanner_utc,cotado_pelo_scanner_utc,avaliado_pelo_motor_utc,aprovado_pelo_motor_utc,passou_mercado_scanner_utc,cotado_pelo_candidato_utc,passou_mercado_candidato_utc,recusas,ultimo_motivo,tipo_do_motivo,primeira_recusa_utc,reavaliacoes,voltou_a_passar_utc,consultas,sem_par_na_fonte,cedeu_a_vez,referencia_utc,preco_referencia,liquidez_referencia,var_5min_pct,var_15min_pct,var_30min_pct,var_60min_pct,maior_pct,menor_pct,perdeu_liquidez,perdeu_liquidez_utc,desfecho,cotado_pela_fila_sozinha_utc,token_que_voltou,regras";
  static object D(DateTime d){return FoundCase.Is(d)?(object)d:null;}
  public object[] Cells(FoundCase c){Func<int,double?> m=h=>{double? v;return c.Moves.TryGetValue(h.ToString(CultureInfo.InvariantCulture),out v)?v:null;};
   return new object[]{c.CA,c.Pair,c.Dex,c.Pools.Count,D(c.Created),c.Born,Fair(c),Side(c),D(c.Chain),D(c.Page),D(c.Scan),D(c.Judged),D(c.Approved),D(c.NowPassed),D(c.Quoted),D(c.Passed),c.Refusals,c.Reason,c.Refusals>0?Recheck.Name(c.Wait):null,D(c.Refused),c.Checks,D(c.Back),c.Asks,c.Empty,c.Skipped,D(c.Reference),c.Price,c.Liquidity,m(5),m(15),m(30),m(60),c.High,c.Low,c.Dry,D(c.DryAt),c.End??"em andamento",D(c.Alone),c.Later,Version};}
  // Seen = a quote arrived. The candidate is the scanner of today plus the chain, so what only the scanner saw is a hole of the reading of the chain.
  public static string Side(FoundCase c){bool now=FoundCase.Is(c.Scan),chain=FoundCase.Is(c.Chain);return now&&chain?Both:chain?FoundCase.Is(c.Reference)?Only:NoQuote:now?Missed:Listed;}
  public const string Both="os dois",Only="só o candidato",Missed="só o scanner atual",NoQuote="na cadeia, sem cotação",Listed="sem cotação do scanner";
 }

 // ---- The comparison. Every group has its own size, and what has no answer is counted as unknown.
 public sealed class DiscoveryGroup {
  public string Side;public int All,Closed,Passed,Dry,Rose,Measured,Unknown;public double? Move,Liquidity;
  public static DiscoveryGroup Of(string side,IEnumerable<FoundCase> rows){
   var a=rows.ToArray();var g=new DiscoveryGroup{Side=side,All=a.Length};var done=a.Where(c=>!c.Open&&FoundCase.Is(c.Reference)).ToArray();g.Closed=done.Length;g.Passed=a.Count(c=>FoundCase.Is(c.Passed)||FoundCase.Is(c.NowPassed));g.Dry=done.Count(c=>c.Dry);g.Rose=done.Count(c=>c.High>=DiscoveryBook.Rise);
   var end=done.Where(c=>!c.Dry&&c.Moves.ContainsKey("60")).Select(c=>c.Moves["60"]).ToArray();g.Measured=end.Length+g.Dry;g.Unknown=g.Closed-g.Measured;
   // A pool without liquidity lost everything. Leaving it out would make the group look better than it was.
   g.Move=ReportMath.Median(end.Concat(Enumerable.Repeat((double?)-100,g.Dry)).ToArray());g.Liquidity=ReportMath.Median(a.Select(c=>c.Liquidity).Where(v=>v.HasValue).ToArray());return g;
  }
  public const string Header="lado,pools,passaram_no_mercado,encerrados_com_referencia,perderam_a_liquidez,subiram_50pct,medidos_aos_60min,sem_medida,mediana_60min_pct,liquidez_inicial_mediana";
  public object[] Cells(){return new object[]{Side,All,Passed,Closed,Dry,Rose,Measured,Unknown,Move,Liquidity};}
 }
 public sealed class DiscoverySummary {
  public int Fair,Unfair,Recheckable,Rechecked,Returned,ReturnedAlone;public DiscoveryGroup[] Groups;public List<double> Lead=new List<double>(),Own=new List<double>();public int NoOwn;public Dictionary<string,double[]> Delays=new Dictionary<string,double[]>();
  public static double? At(double[] v,double part){if(v.Length==0)return null;var a=v.OrderBy(x=>x).ToArray();return Math.Round(a[Math.Max(0,(int)Math.Ceiling(part*a.Length)-1)],1);}
  public static DiscoverySummary Of(DiscoveryBook b){
   var s=new DiscoverySummary();var fair=b.All.Where(b.Fair).ToArray();s.Fair=fair.Length;s.Unfair=b.All.Count(c=>FoundCase.Is(c.Created)&&c.Created>=b.Began)-fair.Length;
   s.Groups=new[]{DiscoveryBook.Both,DiscoveryBook.Only,DiscoveryBook.Missed,DiscoveryBook.NoQuote,DiscoveryBook.Listed}.Select(x=>DiscoveryGroup.Of(x,fair.Where(c=>DiscoveryBook.Side(c)==x))).ToArray();
   // Zero = the scanner of today was the first. These stay in the count, or the lead would look bigger than it is.
   s.Lead=fair.Where(c=>FoundCase.Is(c.Scan)).Select(c=>(c.Scan-c.First).TotalSeconds).ToList();
   // The queue alone. Below zero = it came later. What it never asked, because the scanner already had the quote, has no time of its own and is not a tie.
   s.Own=fair.Where(c=>FoundCase.Is(c.Scan)&&FoundCase.Is(c.Alone)).Select(c=>(c.Scan-c.Alone).TotalSeconds).ToList();s.NoOwn=fair.Count(c=>FoundCase.Is(c.Scan)&&!FoundCase.Is(c.Alone));
   // A pool that was born while the program was closed would show the time that it stayed closed.
   var born=b.All.Where(c=>FoundCase.Is(c.Created)&&c.Created>=b.Began&&b.ScanOn.Covers(c.Created,c.Created.AddMinutes(1))).ToArray();Action<string,Func<FoundCase,DateTime>,Func<FoundCase,DateTime>> add=(name,from,to)=>s.Delays[name]=born.Where(c=>FoundCase.Is(from(c))&&FoundCase.Is(to(c))).Select(c=>Math.Max(0,(to(c)-from(c)).TotalSeconds)).ToArray();
   add("criação até a página do scanner",c=>c.Created,c=>c.Page);add("criação até a primeira cotação do scanner",c=>c.Created,c=>c.Scan);add("primeira cotação até a primeira avaliação",c=>c.Scan,c=>c.Judged);add("criação até a leitura da cadeia",c=>c.Born=="cadeia"?c.Created:DateTime.MinValue,c=>c.Chain);add("criação até a primeira cotação com o candidato",c=>c.Created,c=>c.First);
   var wait=b.All.Where(c=>c.Refusals>0&&(Recheck.Passing(c.Wait)||c.Checks>0)).ToArray();s.Recheckable=wait.Length;s.Rechecked=wait.Count(c=>c.Checks>0);s.Returned=wait.Count(c=>FoundCase.Is(c.Back));s.ReturnedAlone=wait.Count(c=>FoundCase.Is(c.Back)&&!(FoundCase.Is(c.NowPassed)&&c.NowPassed>c.Refused));return s;
  }
 }
}
