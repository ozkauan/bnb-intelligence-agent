using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // The corrected scanner: what to download and which tokens to ask in each cycle. It only runs with its option on, which is off by default and opens a cohort, because
 // the agent sees other tokens, and earlier. No filter is here: every token goes through the same rules as before.
 // It never asks more than the scanner of today. GeckoTerminal: 30 pages of new pools and 2 of trending in an hour, instead of 15 to 20 of each. DEX Screener: the same
 // two lists, the same search and the same number of requests of 30 tokens. The tokens that today are forgotten go in the places that those requests leave empty.

 // ---- One page of a source. The wait begins again only when the page was really downloaded.
 public sealed class PageClock {
  public const int Cycle=30,Slack=10; // a cycle takes about 30 s and never exactly 30: without the slack, 120 s would become 150
  public readonly string Name;public readonly int Every;public DateTime Next=DateTime.MinValue,Last=DateTime.MinValue;public int Got,Failed,InRow;
  public PageClock(string name,int every){Name=name;Every=every;}
  // A clock that went back must not hold the page for hours.
  public bool Due(DateTime now){return now>=Next||Next-now>TimeSpan.FromSeconds(Every);}
  public void Arrived(DateTime now){Got++;InRow=0;Last=now;Next=now.AddSeconds(Every-Slack);}
  // A failure is asked again in the next cycle, then in twice the time, and never more often than a page that arrives.
  public void Lost(DateTime now){Failed++;InRow++;Next=now.AddSeconds(Math.Min(Every,Cycle*Math.Pow(2,Math.Min(6,InRow-1)))-Slack);}
 }

 // One token, by its address in lower case. Several pools, pages and lists of a token are one case. The name and the symbol are never the identity.
 public sealed class ScanCase {
  public string CA,From;public DateTime First,Listed,Paged,Next,Shown,Refused;public int Asks,Checks,Away;public bool Failed,Extra,Turned;public WaitKind Wait; // Turned = its page put the money first, and today the row is read as the money. Away = questions made out of the pages, the only ones that make the next one wait longer. Shown = a pool with liquidity arrived. MinValue = it did not. Extra = the scanner of today would not be asking it now
 }

 // ---- What the scanner of today would ask in the same cycle, by its own three rules: the pages every 90 s, 120 s of memory, and an answer from memory that restarts the 90 s.
 // It has no page of its own, so it takes the one that this scanner has at that moment. It exists to write down each difference, and decides nothing.
 public sealed class ScanReference {
  DateTime gate,memory;string[] pages=new string[0];
  public string[] Step(DateTime now,string[] newest,string[] trending){
   if(now-gate>TimeSpan.FromSeconds(90)||now<gate){if(now-memory>TimeSpan.FromSeconds(120)||now<memory){memory=now;var all=newest.Concat(trending).ToArray();if(all.Length>0)pages=all;}gate=now;}return pages;
  }
 }

 public sealed class ScanPlan {
  public const string Version="S3",NewPools="new_pools",Trending="trending_pools";
  public const int NewEvery=120,TrendingEvery=1800,InRequest=30,MostListed=90,ForgetMinutes=60,ListMinutes=10,KeepSeconds=240,MostCases=3000,MostPools=75,MostOthers=30;
  public readonly PageClock[] Pages={new PageClock(NewPools,NewEvery),new PageClock(Trending,TrendingEvery)};
  readonly Dictionary<string,ScanCase> cases=new Dictionary<string,ScanCase>(StringComparer.Ordinal);readonly Dictionary<string,KeyValuePair<DateTime,string[]>> lists=new Dictionary<string,KeyValuePair<DateTime,string[]>>(StringComparer.Ordinal);readonly object gate=new object();
  static readonly string[] order={NewPools,Trending,"token-profiles","token-boosts"};
  // Counts of the last cycle and of the whole session, for the records.
  public int Listed,Tracked,Again,Waiting,Requests,Cut;public long Cycles,Rescued,Repeated,Held;string[] failed=new string[0];readonly ScanReference reference=new ScanReference();List<string[]> told=new List<string[]>();
  static string Id(string ca){return PublicApi.IsAddress(ca)?ca.ToLowerInvariant():null;}
  public ScanCase Find(string ca){lock(gate){ScanCase c;ca=Id(ca);return ca!=null&&cases.TryGetValue(ca,out c)?c:null;}}
  public int Count{get{lock(gate)return cases.Count;}}
  ScanCase Take(string ca,string from,DateTime now){ScanCase c;if(!cases.TryGetValue(ca,out c)){c=new ScanCase{CA=ca,From=from,First=now,Next=now};cases[ca]=c;}return c;}

  // ---- What arrived. Null or empty = the page did not come, and what it had said before still counts. An empty page of new pools is a failure of the source, and never "no new pool".
  public void OnPage(PageClock page,IEnumerable<string> tokens,DateTime now,ICollection<string> turned=null){lock(gate){if(!OnList(page.Name,tokens,now)){page.Lost(now);return;}page.Arrived(now);foreach(var ca in lists[page.Name].Value)cases[ca].Turned=turned!=null&&turned.Contains(ca);}}
  public bool OnList(string name,IEnumerable<string> tokens,DateTime now){
   lock(gate){
    var all=tokens==null?new string[0]:tokens.Select(Id).Where(x=>x!=null).ToArray();var ids=all.Distinct(StringComparer.Ordinal).ToArray();if(ids.Length==0)return false;Repeated+=all.Length-ids.Length;
    lists[name]=new KeyValuePair<DateTime,string[]>(now,ids);foreach(var ca in ids){var c=Take(ca,name,now);if(Is(c.Listed)&&now-c.Listed>TimeSpan.FromSeconds(KeepSeconds+Every(name)))Return(c,now);c.Listed=now;if(name==NewPools||name==Trending)c.Paged=now;}return true;
   }
  }
  static int Every(string name){return name==Trending?TrendingEvery:NewEvery;}
  // The token had left every page and list, and is back in one, as it happens when it gets another pool: its hour begins again. What is wrong in the contract stays wrong.
  static void Return(ScanCase c,DateTime now){c.First=now;c.Next=now;c.Away=c.Checks=c.Asks=0;c.Shown=DateTime.MinValue;if(c.Wait!=WaitKind.Final)c.Wait=WaitKind.Unknown;}
  // What the agent said about the token. Each wallet says its own reason in the same cycle: one that may pass counts more than the maximum age or value of one profile.
  // What is wrong in the contract ends the case for everybody.
  public void Judged(string ca,string reason,bool refused,DateTime now){
   lock(gate){ScanCase c;ca=Id(ca);if(ca==null||!cases.TryGetValue(ca,out c))return;if(!refused){c.Wait=WaitKind.Unknown;return;}
    var kind=Recheck.Of(reason);if(c.Wait==WaitKind.Final)return;string plain=Recheck.Plain(reason);if(kind==WaitKind.Final){if(plain.StartsWith("pool acima",StringComparison.Ordinal)||plain.StartsWith("market cap acima",StringComparison.Ordinal))kind=WaitKind.Unknown;else{c.Wait=kind;return;}}
    bool same=now-c.Refused<TimeSpan.FromSeconds(20)&&now>=c.Refused;if(same&&Recheck.Passing(c.Wait)&&(!Recheck.Passing(kind)||kind>c.Wait))return;c.Wait=kind;if(!same)c.Refused=now;c.Next=now+Recheck.After(kind,c.Checks);
   }
  }

  // ---- The requests of this cycle, with at most 30 tokens each. The positions, the orders and what the agent follows come first, as today, and then everything that is in a page or
  // list. They decide how many requests there are. The rest only takes the empty places.
  public List<string[]> Pick(IEnumerable<string> tracked,DateTime now){
   lock(gate){
    Cycles++;Forget(now);var first=tracked.Select(Id).Where(x=>x!=null).Distinct(StringComparer.Ordinal).ToArray();var set=new HashSet<string>(first,StringComparer.Ordinal);
    var inLists=new List<ScanCase>();var seen=new HashSet<string>(StringComparer.Ordinal);foreach(var name in order){KeyValuePair<DateTime,string[]> l;if(!lists.TryGetValue(name,out l))continue;foreach(var ca in l.Value)if(seen.Add(ca))inLists.Add(cases[ca]);}
    var ask=first.ToList();var listed=inLists.OrderBy(c=>c.Failed?0:Is(c.Shown)?2:1).Take(MostListed).Where(c=>!set.Contains(c.CA)).ToArray();foreach(var c in listed){ask.Add(c.CA);set.Add(c.CA);}
    int requests=(ask.Count+InRequest-1)/InRequest,room=requests*InRequest-ask.Count;
    var again=cases.Values.Where(c=>!set.Contains(c.CA)&&!seen.Contains(c.CA)&&Wants(c,now)).OrderBy(c=>Rank(c,now)).ThenBy(c=>c.Asks+c.Checks).ThenByDescending(c=>c.First).ThenBy(c=>c.CA,StringComparer.Ordinal).ToArray();
    foreach(var c in again.Take(room)){ask.Add(c.CA);set.Add(c.CA);if(Is(c.Shown)&&!Kept(c,now))c.Checks++;}
    Compare(set,first,now);
    Tracked=first.Length;Listed=listed.Length;Again=Math.Min(room,again.Length);Waiting=again.Length-Again;Requests=requests;Rescued+=Again;failed=new string[0];
    foreach(var ca in ask){ScanCase c;if(!cases.TryGetValue(ca,out c))continue;c.Asks++;if(!seen.Contains(ca)&&!Kept(c,now))c.Away++;c.Next=now+(Is(c.Shown)?Recheck.After(Recheck.Passing(c.Wait)?c.Wait:WaitKind.Market,c.Checks):TimeSpan.FromSeconds(Math.Min(600,45*Math.Pow(1.6,Math.Min(12,c.Away)))));}
    var parts=new List<string[]>();for(int i=0;i<ask.Count;i+=InRequest)parts.Add(ask.Skip(i).Take(InRequest).ToArray());return parts;
   }
  }
  static bool Is(DateTime d){return d>DateTime.MinValue;}
  string[] On(string name){KeyValuePair<DateTime,string[]> l;return lists.TryGetValue(name,out l)?l.Value:new string[0];}
  // One line when a token begins to be asked only because of this scanner, and one when a token that today would be asked has to wait.
  void Compare(HashSet<string> asked,string[] tracked,DateTime now){
   var old=new HashSet<string>(reference.Step(now,On(NewPools).Where(x=>!cases[x].Turned).ToArray(),On(Trending).Where(x=>!cases[x].Turned).ToArray()).Concat(tracked).Concat(On(order[2])).Concat(On(order[3])),StringComparer.Ordinal);
   foreach(var ca in asked){ScanCase c;if(!cases.TryGetValue(ca,out c))continue;if(old.Contains(ca)){c.Extra=false;continue;}if(c.Extra)continue;c.Extra=true;told.Add(new[]{c.Failed?"pedido perdido":c.Turned?"moeda na frente do par":On(NewPools).Contains(ca)||On(Trending).Contains(ca)?"página renovada antes":!Is(c.Shown)?"sem liquidez até agora":"recusa que pode passar",ca,"não consultado neste ciclo","consultado"});}
   foreach(var ca in old)if(!asked.Contains(ca)&&cases.ContainsKey(ca))told.Add(new[]{"sem vaga no pedido",ca,"consultado","espera a vez"});
  }
  // The differences since the last call. Who asks writes them, out of the lock of this object.
  public List<string[]> Differences(){lock(gate){var x=told;told=new List<string[]>();return x;}}
  // The page that today is only renewed after 180 to 240 s keeps its tokens for that time. A page that is renewed earlier must not make the agent lose sight of them earlier.
  static bool Kept(ScanCase c,DateTime now){return Is(c.Paged)&&now>=c.Paged&&now-c.Paged<=TimeSpan.FromSeconds(KeepSeconds);}
  // A token that left the pages comes back when its request failed, when it never had a pool with liquidity, or when the reason of the refusal may pass. For an hour, and less and less often.
  static bool Wants(ScanCase c,DateTime now){
   if(c.Failed||Kept(c,now))return true;if(now<c.Next)return false;if(!Is(c.Shown))return now-c.First<TimeSpan.FromMinutes(ForgetMinutes);
   return Recheck.Passing(c.Wait)&&c.Checks<Recheck.Times&&Is(c.Refused)&&now-c.Refused<TimeSpan.FromMinutes(ForgetMinutes);
  }
  // A pool without liquidity goes last: in the records of the 521, the ones that did not come in the first request almost never came later.
  static int Rank(ScanCase c,DateTime now){return c.Failed?0:Kept(c,now)?1:!Is(c.Shown)?5:c.Wait==WaitKind.Source?2:c.Wait==WaitKind.Missing?3:4;}

  // ---- What came back. A request without an answer says nothing about its tokens: they keep their place and are the first of the next cycle.
  public void Answered(IEnumerable<string> asked,ICollection<string> withPool,DateTime now){lock(gate){var ok=new HashSet<string>(withPool,StringComparer.OrdinalIgnoreCase);foreach(var ca in asked){ScanCase c;if(!cases.TryGetValue(ca.ToLowerInvariant(),out c))continue;c.Failed=false;if(ok.Contains(ca)&&!Is(c.Shown))c.Shown=now;}}}
  public void Unanswered(IEnumerable<string> asked){lock(gate){var a=asked.Select(x=>x.ToLowerInvariant()).ToArray();failed=failed.Concat(a).ToArray();Held+=a.Length;foreach(var ca in a){ScanCase c;if(!cases.TryGetValue(ca,out c))continue;c.Failed=true;if(c.Away>0)c.Away--;told.Add(new[]{"pedido sem resposta",ca,"sai do radar","fica no radar sem cotação válida"});}}}
  // The tokens of the requests that failed in this cycle. The window keeps them without a valid quote, instead of forgetting the audit that they already had.
  public string[] FailedNow{get{lock(gate)return failed.ToArray();}}
  // The same two limits of today. Inside them, a token that is seen for the first time comes before one that the agent already knows, and what was asked comes before what only the search brought.
  public List<Token> Choose(IList<Token> merged,ICollection<string> tracked,ICollection<string> asked,Func<Token,int> rank){
   lock(gate){
    Func<Token,bool> known=t=>{ScanCase c;return !cases.TryGetValue(t.Address,out c)||c.Asks!=1;};
    var pools=merged.Where(PoolIdentity.Executable).OrderBy(known).ThenByDescending(t=>t.Opportunity).ToArray();var others=merged.Where(t=>!PoolIdentity.Executable(t)).OrderBy(t=>!asked.Contains(t.Address)).ThenByDescending(rank).ThenByDescending(t=>t.Opportunity).ToArray();
    Cut=Math.Max(0,pools.Length-MostPools)+Math.Max(0,others.Length-MostOthers);
    Func<IEnumerable<Token>,IEnumerable<Token>,List<Token>> join=(a,b)=>merged.Where(t=>tracked.Contains(t.Address)).Concat(a.Take(MostPools)).Concat(b.Take(MostOthers)).GroupBy(t=>t.Address,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();var mine=join(pools,others);if(Cut==0)return mine;
    var old=new HashSet<string>(join(pools.OrderByDescending(t=>t.Opportunity),others.OrderByDescending(rank).ThenByDescending(t=>t.Opportunity)).Select(t=>t.Address));var now=new HashSet<string>(mine.Select(t=>t.Address));
    foreach(var t in merged)if(old.Contains(t.Address)!=now.Contains(t.Address))told.Add(new[]{"limite de linhas do ciclo",t.Address,old.Contains(t.Address)?"entregue":"cortado",now.Contains(t.Address)?"entregue":"cortado"});return mine;
   }
  }
  void Forget(DateTime now){
   foreach(var l in lists.Where(l=>now-l.Value.Key>TimeSpan.FromMinutes(l.Key==Trending?ListMinutes*5:ListMinutes)).Select(l=>l.Key).ToArray())lists.Remove(l);
   var listed=new HashSet<string>(lists.Values.SelectMany(l=>l.Value),StringComparer.Ordinal);
   foreach(var c in cases.Values.Where(c=>!listed.Contains(c.CA)&&(now-c.Listed>TimeSpan.FromMinutes(2*ForgetMinutes)||c.Listed>now)).Select(c=>c.CA).ToArray())cases.Remove(c);
   if(cases.Count>MostCases)foreach(var c in cases.Values.Where(c=>!listed.Contains(c.CA)).OrderBy(c=>c.Listed).Take(cases.Count-MostCases).Select(c=>c.CA).ToArray())cases.Remove(c);
  }
  public const string Header="ciclo,acompanhados,em_paginas_e_listas,reavaliados_ou_repetidos,ficaram_para_depois,pedidos_de_30,cortados_pelo_limite,sem_resposta,casos_na_memoria,paginas_novos,falhas_novos,paginas_tendencia,falhas_tendencia,regras";
  public object[] Cells(){lock(gate)return new object[]{Cycles,Tracked,Listed,Again,Waiting,Requests,Cut,failed.Length,cases.Count,Pages[0].Got,Pages[0].Failed,Pages[1].Got,Pages[1].Failed,Version};}
 }

 public static partial class PublicApi {
  internal static ScanPlan Plan=new ScanPlan();
  // Only the tests change it: a day of cycles without waiting for it.
  internal static Func<DateTime> PlanClock=()=>DateTime.UtcNow;
  internal static bool PlanOn{get{return EngineLab.On(EngineLab.Scanner);}}
  // Tokens that lost their request in the last cycle. Always empty with the option off.
  public static string[] ScanKept(){return PlanOn?Plan.FailedNow:new string[0];}
  // The asset of a row. The source puts the asset first, but nothing promises it: when the first one is the money that pays, the asset is the other one.
  internal static List<string> PageTokens(object page,ICollection<string> turned=null){
   Func<object,string,string> of=(row,side)=>{var id=S(V(V(V(row,"relationships"),side),"data"),"id");return id.StartsWith("bsc_",StringComparison.Ordinal)&&IsAddress(id.Substring(4))?id.Substring(4).ToLowerInvariant():null;};
   return A(V(page,"data")).Select(row=>{string a=of(row,"base_token"),b=of(row,"quote_token");if(a==null||!FactoryLog.IsMoney(a)||b==null||FactoryLog.IsMoney(b))return a;if(turned!=null)turned.Add(b);return b;}).Where(x=>x!=null&&!FactoryLog.IsMoney(x)).ToList();
  }
  // The memory of 120 s of this source is for who asks the same thing twice. The page has its own clock here, so it is asked for real, inside the same budget and the same pauses.
  static object FreshPage(string url){lock(GeckoBudgetLock)GeckoCache.Remove(url);return Get(url);}
  static List<Token> PlannedScan(IEnumerable<string> watch){
   var plan=Plan;var tracked=new HashSet<string>(watch.Where(IsAddress),StringComparer.OrdinalIgnoreCase);var pairs=new List<Token>();var descriptions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var page in plan.Pages.Where(p=>p.Due(PlanClock())))try{var turned=new HashSet<string>(StringComparer.Ordinal);var tokens=PageTokens(FreshPage("https://api.geckoterminal.com/api/v2/networks/bsc/"+page.Name),turned);plan.OnPage(page,tokens,PlanClock(),turned);}catch{plan.OnPage(page,null,PlanClock());}
   foreach(var name in new[]{"token-profiles","token-boosts"})try{
    var rows=A(Get("https://api.dexscreener.com/"+name+"/latest/v1")).Where(x=>S(x,"chainId")=="bsc"&&IsAddress(S(x,"tokenAddress"))).Take(20).ToArray();plan.OnList(name,rows.Select(x=>S(x,"tokenAddress")),PlanClock());if(name=="token-profiles")foreach(var x in rows)descriptions[S(x,"tokenAddress")]=S(x,"description");
   }catch{}
   try{pairs.AddRange(A(V(Get("https://api.dexscreener.com/latest/dex/search?q=BNB%20meme"),"pairs")).Select(Parse).ToArray());}catch{}
   var asked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var part in plan.Pick(tracked,PlanClock())){
    try{var raw=Get("https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",part));if(!(raw is System.Collections.IList))throw new Exception("Resposta DEX inesperada");
     var mine=new HashSet<string>(part,StringComparer.OrdinalIgnoreCase);var rows=A(raw).Where(p=>mine.Contains(S(V(p,"baseToken"),"address"))).Select(Parse).Where(t=>t!=null).ToArray();pairs.AddRange(rows);
     plan.Answered(part,rows.Where(PoolIdentity.Executable).Select(t=>t.Address).ToArray(),PlanClock());asked.UnionWith(part);
    }catch{plan.Unanswered(part);}
   }
   var result=plan.Choose(Pick(pairs),tracked,asked,PoolRank);DiagnosticsLog.Write("scanner_plano",ScanPlan.Header,plan.Cells());foreach(var d in plan.Differences())EngineLab.Differ(EngineLab.Scanner,d[0],d[1],d[2],d[3]);Describe(result,descriptions);
   if(result.Count==0)throw new Exception("Nenhum par BNB retornado pelas APIs. Verifique internet e limites do provedor.");return result;
  }
  static void Describe(List<Token> result,Dictionary<string,string> descriptions){foreach(var t in result){string desc;if(descriptions.TryGetValue(t.Address,out desc)&&!string.IsNullOrWhiteSpace(desc)){t.Narrative=Classify(t.Name+" "+t.Symbol+" "+desc);t.NarrativeEvidence="Descricao publica do perfil (autodeclarada): "+desc.Substring(0,Math.Min(300,desc.Length));}else t.NarrativeEvidence="Classificacao pelo nome e ticker; nao verifica viralidade.";}}
 }
}
