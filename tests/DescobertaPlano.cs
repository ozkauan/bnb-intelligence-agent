using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace BNBIntelligence {
 // ---- One invented market for the two scanners. The answer of every address depends only on the time of the market, so both see the same pools, the same delays and the same
 // failures at the same instants. The code of each scanner is the real one, over HTTP. It measures the scanners, and says nothing about the real market.
 sealed class ScanMarket:IDisposable {
  public sealed class Pool {public string CA,Pair;public double Born,Listed,Wet,Wakes,Sleeps;public bool Inverted;public int Token;} // seconds. Wet = it gets liquidity. Wakes to Sleeps = there are buyers
  public sealed class Rules {public double PerHour=170,Hours=3,PageDelay=20,ListDelay=30,PageFails=0,RequestFails=0;public bool Inversions,Repeats;public Func<string,double,bool> Down=(host,at)=>false;public Func<string,double,bool> Limited=(host,at)=>false;public Func<double,string> Page;}
  public readonly List<Pool> Pools=new List<Pool>();public readonly Rules R;public double Now;public readonly Dictionary<string,int> Hits=new Dictionary<string,int>();readonly int seed;readonly HttpListener listener=new HttpListener();readonly Func<Uri,Uri> before;
  readonly string[] old=Enumerable.Range(0,20).Select(i=>"0xc"+i.ToString("x").PadLeft(39,'0')).ToArray();
  static string Hex(char c,int n){return "0x"+c+n.ToString("x").PadLeft(39,'0');}
  public ScanMarket(int seed,Rules rules){
   this.seed=seed;R=rules;var r=new Random(seed);double at=-1800;int n=0;
   while(true){at+=-Math.Log(1-r.NextDouble())*3600/R.PerHour;if(at>=R.Hours*3600)break;n++;bool twin=R.Repeats&&n>5&&r.Next(12)==0;int token=twin?Pools[Pools.Count-1-r.Next(3)].Token:n;double wake=r.NextDouble()*2700;
    Pools.Add(new Pool{CA=Hex('a',token),Token=token,Pair=Hex('b',n),Born=at,Listed=at+R.ListDelay*(.5+r.NextDouble()),Wet=at+(r.Next(5)==0?300+r.NextDouble()*1500:0),Wakes=at+wake,Sleeps=at+wake+600+r.NextDouble()*2400,Inverted=R.Inversions&&r.Next(6)==0});}
   int port;var probe=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);probe.Start();port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();listener.Prefixes.Add("http://localhost:"+port+"/");listener.Start();
   before=PublicApi.Route;PublicApi.Route=u=>new Uri("http://localhost:"+port+"/"+u.Host+u.PathAndQuery.Replace(",","/,"));
   var t=new Thread(()=>{while(true){HttpListenerContext c;try{c=listener.GetContext();}catch{return;}try{Answer(c);}catch{}}});t.IsBackground=true;t.Start();
  }
  // The same failure for whoever asks in the same ten seconds.
  bool Chance(string what,double part){return part>0&&new Random(seed*31+(int)(Now/10)*7919+what.Length*104729).NextDouble()<part;}
  void Answer(HttpListenerContext c){
   string path=c.Request.Url.AbsolutePath.TrimStart('/').Replace("/,",","),host=path.Split('/')[0],kind=path.EndsWith("new_pools")?"novos":path.EndsWith("trending_pools")?"tendencia":path.Contains("/tokens/v1/")?"tokens":path.Contains("/search")?"busca":"listas";
   lock(Hits){int n;Hits.TryGetValue(kind,out n);Hits[kind]=n+1;}
   if(R.Limited(kind,Now)){c.Response.StatusCode=429;c.Response.Close();return;}if(R.Down(kind,Now)||(kind=="novos"||kind=="tendencia")&&Chance(kind,R.PageFails)||kind=="tokens"&&Chance(kind,R.RequestFails)){c.Response.StatusCode=503;c.Response.Close();return;}
   string body=kind=="novos"?R.Page==null?NewPage():R.Page(Now)??NewPage():kind=="tendencia"?"{\"data\":["+string.Join(",",old.Select(ca=>Line(ca,"0xf"+ca.Substring(3),false,500000,-90000)))+"]}":kind=="tokens"?"["+string.Join(",",path.Split('/').Last().Split(',').Select(Row).Where(x=>x!=null))+"]":kind=="busca"?"{\"pairs\":["+Row(old[0])+"]}":"[]";
   var b=Encoding.UTF8.GetBytes(body);c.Response.KeepAlive=false;c.Response.ContentLength64=b.Length;c.Response.Close(b,false);
  }
  public string NewPage(){return "{\"data\":["+string.Join(",",Pools.Where(p=>p.Born+R.PageDelay<=Now).Reverse().Take(20).Select(p=>Line(p.CA,p.Pair,p.Inverted,9000,p.Born)))+"]}";}
  string Line(string ca,string pair,bool inverted,double usd,double born){Func<string,string> id=x=>"{\"data\":{\"id\":\"bsc_"+x+"\"}}";return "{\"id\":\"bsc_"+pair+"\",\"attributes\":{\"address\":\""+pair+"\",\"reserve_in_usd\":\""+usd.ToString(CultureInfo.InvariantCulture)+"\",\"pool_created_at\":\""+DateTime.UtcNow.AddSeconds(born-Now).ToString("yyyy-MM-ddTHH:mm:ssZ")+"\"},\"relationships\":{\"base_token\":"+id(inverted?FakeNet.Wbnb:ca)+",\"quote_token\":"+id(inverted?ca:FakeNet.Wbnb)+"}}";}
  string Row(string ca){
   if(old.Contains(ca))return Quote(ca,"0xf"+ca.Substring(3),400000,-90000,false);var p=Pools.LastOrDefault(x=>x.CA==ca&&x.Listed<=Now);if(p==null)return null;return Quote(ca,p.Pair,Now>=p.Wet?20000:0,p.Born,Now>=p.Wakes&&Now<p.Sleeps);
  }
  string Quote(string ca,string pair,double liquidity,double born,bool awake){
   Func<double,string> N=v=>v.ToString("R",CultureInfo.InvariantCulture);
   return "{\"chainId\":\"bsc\",\"dexId\":\"pancakeswap\",\"pairAddress\":\""+pair+"\",\"baseToken\":{\"address\":\""+ca+"\",\"symbol\":\"S\",\"name\":\"S\"},"+(liquidity>0?"\"priceUsd\":\"0.001\",":"")+"\"marketCap\":60000,\"liquidity\":{\"usd\":"+N(liquidity)+"},\"volume\":{\"m5\":"+(awake?9000:200)+"},\"priceChange\":{\"m5\":"+(awake?14:-3)+"},\"txns\":{\"m5\":{\"buys\":"+(awake?40:3)+",\"sells\":"+(awake?9:5)+"}},\"pairCreatedAt\":"+(long)(DateTime.UtcNow.AddSeconds(born-Now)-new DateTime(1970,1,1)).TotalMilliseconds+"}";
  }
  public int Got(string kind){lock(Hits){int n;return Hits.TryGetValue(kind,out n)?n:0;}}
  public void Dispose(){PublicApi.Route=before;listener.Close();}
 }
 // What one scanner did in the whole window.
 sealed class ScanRun {
  public string Name;public Dictionary<string,double> First=new Dictionary<string,double>(),Fit=new Dictionary<string,double>();public Dictionary<string,int> Hits;public List<double> Pages=new List<double>();public int Doubled,Empty,Cycles;public long Ms;
  public int Gecko{get{return Get("novos")+Get("tendencia");}}public int Dex{get{return Get("tokens")+Get("busca")+Get("listas");}}public int Get(string k){int n;return Hits.TryGetValue(k,out n)?n:0;}
 }

 public partial class MainForm {
  static partial void FreshTests(Dictionary<string,Action> to,FakeNet net){
   to["p1.1 scanner relogio das paginas"]=PlanClocks;to["p1.1 scanner fila"]=PlanQueue;to["p1.1 scanner recusas"]=PlanReasons;to["p1.1 scanner limite final"]=PlanCut;
   to["p1.1 scanner mesma janela"]=PlanCompare;to["p1.1 scanner falhas"]=PlanFaults;to["p1.1 scanner janela"]=PlanWindow;to["p1.1 scanner mesmas regras"]=PlanSame;to["p1.1 scanner evidencias"]=PlanReady;to["p1.1 scanner vetores do Duet"]=DuetVectors;to["p1.1 scanner vetores no corrigido"]=DuetPlan;to["p1.1 scanner fila sozinha"]=QueueAlone;
  }
  // The two scanners in the same market, with the same cycles. The agent here is only the filter of the market of the three profiles, as it is in the program.
  static ScanRun RunScanner(int seed,ScanMarket.Rules rules,bool plan,Action<int,List<Token>> each=null){
   var run=new ScanRun{Name=plan?"corrigido":"atual"};var at=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);var jitter=new Random(seed+1);var w=Stopwatch.StartNew();var was=EngineLab.Chosen;
   PublicApi.ResetLimits();PublicApi.ResetDiscovery();PublicApi.Plan=new ScanPlan();EngineLab.Use(plan?new[]{EngineLab.Scanner}:null);
   try{using(var m=new ScanMarket(seed,rules)){
    PublicApi.PlanClock=()=>at.AddSeconds(m.Now);int c=0;
    while(m.Now<rules.Hours*3600){ // about 30 s, less the moment that a page takes to arrive: the measured rhythm of the real program
     int before=m.Got("novos");List<Token> rows;var real=Stopwatch.StartNew();try{rows=PublicApi.Scan(new string[0]);}catch(Exception){rows=new List<Token>();run.Empty++;}
     if(m.Got("novos")>before)run.Pages.Add(m.Now);run.Doubled+=rows.Count-rows.Select(t=>t.Address.ToLowerInvariant()).Distinct().Count();
     foreach(var t in rows){string ca=t.Address;if(PoolIdentity.Executable(t)&&!run.First.ContainsKey(ca))run.First[ca]=m.Now;bool any=false;foreach(var p in PaperProfile.All){string why=p.MarketGate(t)??ProfileSettings.Defaults().Profiles[p.Name].Gate(t);any|=why==null;PublicApi.Plan.Judged(ca,why??"COMPRA VIRTUAL",why!=null,PublicApi.PlanClock());}if(any&&!run.Fit.ContainsKey(ca))run.Fit[ca]=m.Now;}
     if(each!=null)each(c,rows);c++;double step=29.6+jitter.NextDouble()*.7;m.Now+=step;PublicApi.TimePasses(step-real.Elapsed.TotalSeconds);PublicApi.ResetLimits();
    }
    run.Cycles=c;run.Hits=new Dictionary<string,int>(m.Hits);
   }}finally{PublicApi.PlanClock=()=>DateTime.UtcNow;PublicApi.Plan=new ScanPlan();EngineLab.Use(was);PublicApi.ResetLimits();PublicApi.ResetDiscovery();}
   run.Ms=w.ElapsedMilliseconds;return run;
  }
  static double[] Delays(ScanMarket m,Dictionary<string,double> first,HashSet<string> only=null){return m.Pools.Where(p=>p.Born>=600).GroupBy(p=>p.CA).Where(g=>first.ContainsKey(g.Key)&&(only==null||only.Contains(g.Key))).Select(g=>Math.Max(0,first[g.Key]-Math.Max(g.Min(p=>p.Born),g.Min(p=>p.Wet)))).ToArray();}
  internal sealed class ScanPair {public ScanRun Now,Next;public int Pools,Both,OnlyNow,OnlyNext,FitNow,FitNext,FitLost;public double? Mid,P95,NextMid,NextP95,Page,NextPage;}
  internal static ScanPair ComparePair(int seed,ScanMarket.Rules rules){
   var a=RunScanner(seed,rules,false);var b=RunScanner(seed,rules,true);var r=new ScanPair{Now=a,Next=b};
   using(var m=new ScanMarket(seed,rules)){
    var born=m.Pools.Where(p=>p.Born>=600&&p.Born<rules.Hours*3600-900).Select(p=>p.CA).Distinct().ToArray();r.Pools=born.Length;r.Both=born.Count(x=>a.First.ContainsKey(x)&&b.First.ContainsKey(x));r.OnlyNow=born.Count(x=>a.First.ContainsKey(x)&&!b.First.ContainsKey(x));r.OnlyNext=born.Count(x=>!a.First.ContainsKey(x)&&b.First.ContainsKey(x));
    r.FitNow=born.Count(a.Fit.ContainsKey);r.FitNext=born.Count(b.Fit.ContainsKey);r.FitLost=born.Count(x=>a.Fit.ContainsKey(x)&&!b.Fit.ContainsKey(x));
    // Only the pools that both saw have the two times. Counting each side with its own pools would compare different markets.
    var both=new HashSet<string>(born.Where(x=>a.First.ContainsKey(x)&&b.First.ContainsKey(x)));var x1=Delays(m,a.First,both);var x2=Delays(m,b.First,both);r.Mid=DiscoverySummary.At(x1,.5);r.P95=DiscoverySummary.At(x1,.95);r.NextMid=DiscoverySummary.At(x2,.5);r.NextP95=DiscoverySummary.At(x2,.95);
    Func<ScanRun,double?> gap=s=>DiscoverySummary.At(s.Pages.Zip(s.Pages.Skip(1),(p,q)=>q-p).ToArray(),.5);r.Page=gap(a);r.NextPage=gap(b);
   }return r;
  }
  internal const string PairHeader="cenario,semente,pools_por_hora,pools,pagina_atual_s,pagina_corrigido_s,mediana_atual_s,p95_atual_s,mediana_corrigido_s,p95_corrigido_s,vistos_pelos_dois,so_atual,so_corrigido,passaram_mercado_atual,passaram_mercado_corrigido,passaram_so_no_atual,gecko_atual,gecko_corrigido,dex_atual,dex_corrigido";
  internal static object[] PairCells(string name,int seed,ScanMarket.Rules r,ScanPair p){return new object[]{name,seed,r.PerHour,p.Pools,p.Page,p.NextPage,p.Mid,p.P95,p.NextMid,p.NextP95,p.Both,p.OnlyNow,p.OnlyNext,p.FitNow,p.FitNext,p.FitLost,p.Now.Gecko,p.Next.Gecko,p.Now.Dex,p.Next.Dex};}
  internal static Dictionary<string,Func<ScanMarket.Rules>> ScanScenes=new Dictionary<string,Func<ScanMarket.Rules>>{
   {"normal",()=>new ScanMarket.Rules()},{"calmo",()=>new ScanMarket.Rules{PerHour=60}},{"cheio",()=>new ScanMarket.Rules{PerHour=480}},{"fonte lista em 120 s",()=>new ScanMarket.Rules{ListDelay=120}},
   {"10% das paginas falham",()=>new ScanMarket.Rules{PageFails=.1}},{"10% dos pedidos falham",()=>new ScanMarket.Rules{RequestFails=.1}},{"moeda na frente e token repetido",()=>new ScanMarket.Rules{Inversions=true,Repeats=true}}};
  // Testes.exe --scanner-comparacao saida.csv [sementes]
  internal static int ScannerTool(string to,int seeds){
   var lines=new List<string>{PairHeader};using(new FakeNet())foreach(var s in ScanScenes)for(int i=1;i<=seeds;i++){var r=s.Value();var p=ComparePair(i,r);lines.Add(string.Join(",",PairCells(s.Key,i,r,p).Select(DiagnosticsLog.Cell)));Console.WriteLine(lines.Last());}
   File.WriteAllLines(to,lines,new UTF8Encoding(true));return 0;
  }

  static void PlanClocks(){
   var p=new ScanPlan();var page=p.Pages[0];var t=D0;int got=0;var at=new List<double>();for(int s=0;s<=1800;s+=30){var now=t.AddSeconds(s+(s/30)%2);if(page.Due(now)){p.OnPage(page,new[]{DCa(1)},now);got++;at.Add(s);}}Check(at.Zip(at.Skip(1),(a,b)=>b-a).All(g=>g==120),"pagina a cada 120 s: "+string.Join(" ",at));
   Check(got==16&&3600/ScanPlan.NewEvery+3600/ScanPlan.TrendingEvery==32,"32 paginas por hora, e o atual pede de 30 a 40");
   // A failure, or an answer without a single row, is not a page: it asks again soon, waits more each time, and never more often than normal.
   foreach(var nothing in new[]{null,new string[0],new[]{"0x1","lixo",null}}){p=new ScanPlan();page=p.Pages[0];p.OnPage(page,new[]{DCa(1),DCa(2)},t);p.OnPage(page,nothing,t.AddSeconds(120));Check(!page.Due(t.AddSeconds(135))&&page.Due(t.AddSeconds(150))&&page.Failed==1,"falha pergunta de novo no ciclo seguinte");Check(p.Pick(new string[0],t.AddSeconds(121)).Single().Length==2,"o que a pagina anterior trouxe continua");}
   double wait=0;var asks=new List<double>();for(int s=150;s<=1500;s+=30)if(page.Due(t.AddSeconds(s))){p.OnPage(page,null,t.AddSeconds(s));asks.Add(s);}for(int i=1;i<asks.Count;i++)wait=Math.Max(wait,asks[i]-asks[i-1]);Check(asks.Count<=14&&wait==120,"fonte fora do ar: "+string.Join(" ",asks));
   p.OnPage(page,new[]{DCa(1)},t.AddHours(5));Check(page.Due(t),"o relogio que volta nao prende a pagina");
  }
  static string[] Flat(List<string[]> parts){return parts.SelectMany(x=>x).ToArray();}
  static void PlanQueue(){
   var p=new ScanPlan();var t=D0;p.OnPage(p.Pages[0],new[]{DCa(1),DCa(1).ToUpperInvariant().Replace("0X","0x"),DCa(2)},t);p.OnList("token-profiles",new[]{DCa(2),DCa(3)},t);var one=Flat(p.Pick(new[]{DCa(9),DCa(2)},t));Check(one.SequenceEqual(new[]{DCa(9),DCa(2),DCa(1),DCa(3)})&&p.Repeated==1&&p.Count==3,"um token e um caso, os acompanhados primeiro: "+one.Length);
   p.Answered(one,new[]{DCa(1)},t);
   // The page changed. Token 1 was refused for a reason that may pass, 2 and 3 never had a pool.
   p.Judged(DCa(1),"Volume 5m abaixo de 150",true,t.AddSeconds(5));p.OnPage(p.Pages[0],Enumerable.Range(20,20).Select(DCa),t.AddSeconds(120));p.OnList("token-profiles",new[]{DCa(40)},t.AddSeconds(120));
   var two=Flat(p.Pick(new string[0],t.AddSeconds(121)));Check(two.Length==24&&new[]{1,2,3}.All(n=>two.Contains(DCa(n))),"quem saiu da pagina continua a ser olhado pelo tempo que ela dura hoje, e quem nunca teve pool volta: "+two.Length);Flat(p.Pick(new string[0],t.AddSeconds(230)));var three=Flat(p.Pick(new string[0],t.AddSeconds(245)));Check(!three.Contains(DCa(1)),"depois disso, espera a vez");
   three=Flat(p.Pick(new string[0],t.AddSeconds(420)));Check(three.Contains(DCa(1))&&p.Find(DCa(1)).Checks==1,"o recusado por motivo que passa volta a ser olhado fora da pagina");
   // The empty places of a request are free. A full request is never followed by another one only for the forgotten.
   p=new ScanPlan();p.OnPage(p.Pages[0],Enumerable.Range(1,20).Select(DCa),t);Flat(p.Pick(new string[0],t));p.OnPage(p.Pages[0],Enumerable.Range(100,20).Select(DCa),t.AddSeconds(120));p.OnList("token-boosts",Enumerable.Range(200,10).Select(DCa),t.AddSeconds(120));var full=p.Pick(new string[0],t.AddSeconds(300));Check(full.Count==1&&full[0].Length==30&&p.Again==0&&p.Waiting==20,"pedido cheio: os outros esperam, sem pedido a mais");
   p.OnPage(p.Pages[0],Enumerable.Range(100,15).Select(DCa),t.AddSeconds(420));full=p.Pick(new string[0],t.AddSeconds(421));Check(full.Count==1&&p.Again==5&&p.Waiting>=15,"so as vagas que sobram");
   Check(p.Pick(Enumerable.Range(500,61).Select(DCa),t.AddSeconds(400)).All(x=>x.Length<=30),"nunca mais de 30 tokens por pedido");
   // Losing a request loses nobody.
   p=new ScanPlan();p.OnPage(p.Pages[0],Enumerable.Range(1,20).Select(DCa),t);var part=p.Pick(new string[0],t).Single();p.Unanswered(part);Check(p.FailedNow.Length==20&&p.Held==20,"pedido sem resposta guarda os tokens");p.OnPage(p.Pages[0],Enumerable.Range(50,20).Select(DCa),t.AddSeconds(30));var next=Flat(p.Pick(new string[0],t.AddSeconds(30)));Check(next.Length==30&&next.Count(x=>part.Contains(x))==10&&p.FailedNow.Length==0,"e eles ocupam as vagas do ciclo seguinte, mesmo fora da pagina: "+next.Count(x=>part.Contains(x)));
   // Bounded: a week of new pools does not grow the memory, and a pool that never has liquidity is asked fewer and fewer times.
   p=new ScanPlan();int most=0,asked=0;for(int c=0;c<20160;c++){var now=t.AddSeconds(30*c);if(c%4==0)p.OnPage(p.Pages[0],Enumerable.Range(c*3,20).Select(DCa),now);if(c==0)p.OnList("token-boosts",new[]{DCa(9000000)},now);asked+=Flat(p.Pick(new string[0],now)).Count(x=>x==DCa(9000000));most=Math.Max(most,p.Count);}
   Check(most<=ScanPlan.MostCases+100&&p.Count<=ScanPlan.MostCases+100,"memoria limitada em 7 dias: "+most);Check(asked>=20&&asked<=32,"pool sem liquidez: pedido enquanto esta na lista e cada vez menos depois: "+asked);
  }
  static void PlanReasons(){
   var t=D0;Func<string[],WaitKind> of=list=>{var p=new ScanPlan();p.OnPage(p.Pages[0],new[]{DCa(1)},t);foreach(var r in list)p.Judged(DCa(1),r,r!="COMPRA VIRTUAL",t);return p.Find(DCa(1)).Wait;};
   Check(of(new[]{"Pesquisa: Momentum nao confirmado","Aguardando auditoria GoPlus"})==WaitKind.Source&&of(new[]{"Aguardando auditoria GoPlus","Momentum nao confirmado"})==WaitKind.Source,"tres carteiras: vale o motivo que passa mais cedo");
   Check(of(new[]{"Pool acima da idade maxima","Momentum nao confirmado"})==WaitKind.Market&&of(new[]{"Momentum nao confirmado","Market cap acima do maximo"})==WaitKind.Market,"o maximo de um perfil nao encerra o caso dos outros");
   foreach(var r in new[]{"Alerta critico contrato: hidden_owner","Impostos acima de 5% ou invalidos","Concentracao acima do limite","Padrao repetido de destinatarios (indicio)"})Check(of(new[]{"Aguardando auditoria GoPlus",r,"Momentum nao confirmado"})==WaitKind.Final,"defeito do contrato encerra para todos: "+r);
   Check(of(new[]{"Momentum nao confirmado","Limite de posicoes"})==WaitKind.Market&&of(new[]{"texto novo"})==WaitKind.Unknown&&of(new[]{"Momentum nao confirmado","COMPRA VIRTUAL"})==WaitKind.Unknown,"carteira cheia, texto desconhecido e aprovado");
   // A token that is wrong for good is never asked again, and one that may pass is asked at most five times in an hour.
   foreach(bool bad in new[]{true,false}){var p=new ScanPlan();p.OnPage(p.Pages[0],new[]{DCa(1)},t);p.Answered(p.Pick(new string[0],t).Single(),new[]{DCa(1)},t);p.Judged(DCa(1),bad?"Alerta critico contrato":"Momentum nao confirmado",true,t);int again=0;
    for(int s=30;s<3*3600;s+=30){var now=t.AddSeconds(s);if(s%120==0)p.OnPage(p.Pages[0],new[]{DCa(2+s)},now);if(Flat(p.Pick(new string[0],now)).Contains(DCa(1))){again++;p.Judged(DCa(1),bad?"Alerta critico contrato":"Momentum nao confirmado",true,now);}}
    int page=8;Check(bad?again<=page:again>page&&again<=page+Recheck.Times,(bad?"definitivo":"passageiro")+": "+again+" pedidos");}
  }
  static void PlanCut(){
   var t=D0;var p=new ScanPlan();p.OnPage(p.Pages[0],Enumerable.Range(1,20).Select(DCa),t);var asked=new HashSet<string>(Flat(p.Pick(new string[0],t)));
   // A hundred better known pools and forty curves found by the search do not hide what is new.
   Func<int,double,Token> pool=(n,volume)=>{var x=DToken(n,1,DateTime.UtcNow);x.Volume=volume;return x;};Func<int,Token> dry=n=>{var x=DToken(n,1,DateTime.UtcNow,0);return x;};
   var rows=Enumerable.Range(1000,100).Select(n=>pool(n,9000)).Concat(Enumerable.Range(1,10).Select(n=>pool(n,0))).Concat(Enumerable.Range(2000,40).Select(dry)).Concat(Enumerable.Range(11,10).Select(dry)).ToList();
   var got=p.Choose(rows,new HashSet<string>{DCa(1099)},asked,x=>0);Check(Enumerable.Range(1,20).All(n=>got.Any(x=>x.Address==DCa(n))),"o novo nao e cortado pelo limite");Check(got.Any(x=>x.Address==DCa(1099))&&got.Select(x=>x.Address).Distinct().Count()==got.Count,"o acompanhado fica e ninguem se repete");
   Check(got.Count(PoolIdentity.Executable)<=ScanPlan.MostPools+1&&got.Count(x=>!PoolIdentity.Executable(x))==ScanPlan.MostOthers&&p.Cut==110-75+50-30,"os limites sao os de hoje, e o corte e contado: "+p.Cut);
  }

  // Front C of the round: the same window, the same market, and never more requests.
  static void PlanCompare(){
   foreach(var s in ScanScenes){var r=s.Value();r.Hours=1.5;var p=ComparePair(7,r);
    Console.WriteLine("  "+s.Key+": pagina "+p.Page+" -> "+p.NextPage+" s | criacao ate cotacao "+p.Mid+"/"+p.P95+" -> "+p.NextMid+"/"+p.NextP95+" s | pools "+p.Pools+", so atual "+p.OnlyNow+", so corrigido "+p.OnlyNext+" | passam no mercado "+p.FitNow+" -> "+p.FitNext+" (perdidos "+p.FitLost+") | Gecko "+p.Now.Gecko+" -> "+p.Next.Gecko+", DEX "+p.Now.Dex+" -> "+p.Next.Dex+" | "+(p.Now.Ms+p.Next.Ms)+" ms");
    Check(p.Next.Gecko<=p.Now.Gecko+2&&p.Next.Dex<=(s.Key.Contains("falham")?p.Next.Cycles*5:p.Now.Dex),"nenhuma consulta a mais, "+s.Key);Check(p.NextMid<p.Mid&&p.NextP95<p.P95,"a primeira cotacao vem antes, "+s.Key);Check(s.Key=="cheio"?p.OnlyNow*20<=p.OnlyNext:p.OnlyNow==0,"nada que o atual ve se perde, "+s.Key+": "+p.OnlyNow);Check(p.FitNext>=p.FitNow,"nao passam menos tokens nos mesmos filtros, "+s.Key);Check(p.Now.Doubled==0&&p.Next.Doubled==0,"ninguem duas vezes no ciclo, "+s.Key);}
  }
  static void PlanFaults(){
   // Twenty minutes without the page, with both scanners in the same market.
   Func<ScanMarket.Rules> rules=()=>new ScanMarket.Rules{Hours=1.2,Down=(k,at)=>k=="novos"&&at>=1500&&at<2700};var a=RunScanner(3,rules(),false);var b=RunScanner(3,rules(),true);
   Check(b.First.Count>=a.First.Count&&a.First.Keys.All(b.First.ContainsKey)&&b.Fit.Count>=a.Fit.Count,"pagina fora por 20 minutos: "+a.First.Count+" -> "+b.First.Count);Check(b.Gecko<=a.Gecko+2,"a fonte parada nao recebe mais pedidos: "+a.Gecko+" -> "+b.Gecko);
   double back=b.Pages.First(x=>x>=2700);Check(back<=2700+125,"volta em ate 2 minutos: "+back);
   // A page that is empty, broken or not a page is a failure. What was known stays.
   foreach(var page in new[]{"{\"data\":[]}","{}","[]","{\"data\":[{\"relationships\":null},{}]}","<html>erro</html>"}){
    var run=RunScanner(5,new ScanMarket.Rules{Hours=.12,Page=at=>at<100?null:page},true,(c,rows)=>{if(c==6)Check(PublicApi.Plan.Pages[0].Got==1&&PublicApi.Plan.Pages[0].Failed>=1&&PublicApi.Plan.Listed>=20,"pagina invalida nao apaga a anterior: "+page);});Check(run.Empty==0,"o ciclo continua");
   }
   // A limit answered by the source stops the page in the same way as before: the pause of the engine comes first, and nothing is sent during it.
   EngineLab.Use(new[]{EngineLab.Scanner});var now=D0;PublicApi.ResetLimits();PublicApi.ResetDiscovery();PublicApi.Plan=new ScanPlan();PublicApi.PlanClock=()=>now;
   try{using(var m=new ScanMarket(1,new ScanMarket.Rules{Hours=1,Limited=(k,at)=>k=="novos"})){m.Now=600;PublicApi.Scan(new string[0]);int sent=m.Got("novos")+m.Got("tendencia");Check(m.Got("novos")==1&&m.Got("tendencia")==0,"depois do limite, nem a outra pagina e pedida");for(int i=0;i<4;i++){now=now.AddSeconds(150);PublicApi.Scan(new string[0]);}Check(m.Got("novos")+m.Got("tendencia")==sent,"durante a pausa da fonte nada e enviado");Check(PublicApi.GeckoState().Contains("pausa"),"a pausa e a do agente");}}
   finally{PublicApi.PlanClock=()=>DateTime.UtcNow;PublicApi.Plan=new ScanPlan();PublicApi.ResetLimits();PublicApi.ResetDiscovery();P11Clean();}
  }
  // In the window: a request without an answer keeps the token and what was already audited, and without a valid quote nothing can be bought.
  static void PlanWindow(){
   PublicApi.ResetLimits();PublicApi.ResetDiscovery();PublicApi.Plan=new ScanPlan();bool down=false;var differ=new List<string>();
   try{foreach(bool on in new[]{false,true})using(var f=Open(NewFolder()))using(var m=new ScanMarket(1,new ScanMarket.Rules{Hours=1,Down=(k,at)=>k=="tokens"&&down})){
    foreach(var x in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer,f.chainTimer})x.Stop();down=false;m.Now=1200;PublicApi.ResetLimits();PublicApi.ResetDiscovery();EngineLab.Use(on?new[]{EngineLab.Scanner}:null);f.autoPaper.Checked=false;f.researchOnly.Checked=false;string money=State(f);
    Wait(f.Scan());var t=f.tokens.Values.First(x=>x.Address.StartsWith("0xa",StringComparison.Ordinal)&&PoolIdentity.Executable(x));string ca=t.Address;t.SecuritySeen=DateTime.UtcNow;t.SecurityFields="auditado";Check(PublicApi.Plan.Cycles==(on?1:0),"o plano so existe ligado");if(!on)Check(PublicApi.ScanKept().Length==0,"desligado, nada e guardado a mais");
    LogTaps.Listen("teste","motor_experimental",v=>differ.Add((string)v[1]));down=true;Wait(f.Scan());Token kept;bool there=f.tokens.TryGetValue(ca,out kept);Check(there==on,on?"o pedido perdido nao apaga o token":"hoje, o pedido perdido apaga o token e a auditoria");
    if(on){Check(kept.SecurityFields=="auditado"&&kept.Seen==DateTime.MinValue&&!f.Fresh(kept)&&PaperProfile.All.All(p=>p.MarketGate(kept)=="Cotacao desatualizada"),"fica com a auditoria e sem cotacao valida: nao pode ser comprado");Check(differ.Contains("pedido sem resposta"),"a diferenca foi registrada");
     down=false;PublicApi.ResetLimits();Wait(f.Scan());Check(f.Fresh(f.tokens[ca])&&f.tokens[ca].SecurityFields=="auditado","no ciclo seguinte a cotacao volta, e a auditoria continua");Check(FreshText().StartsWith("Ligado")&&f.ChainReports().Any(r=>r.Title=="Scanner corrigido"),"relatorio");}
    else Check(differ.Count==0&&!f.ChainReports().Any(r=>r.Title=="Scanner corrigido"),"desligado, nenhuma diferenca nem relatorio");Check(State(f)==money,"nenhuma operacao");f.closing=true;LogTaps.Silence("teste");
   }}finally{PublicApi.Plan=new ScanPlan();PublicApi.ResetLimits();PublicApi.ResetDiscovery();P11Clean();}
  }
  // The filters are the same: when both scanners bring the same token in the same instant, every profile says the same about it. And everything that only one of them brought has its reason written.
  static void PlanSame(){
   var said=new Dictionary<string,int>();var told=new HashSet<string>();var rows=new Dictionary<int,Dictionary<string,string>>();var rules=new ScanMarket.Rules{Hours=1,RequestFails=.05,Inversions=true,Repeats=true};Func<Token,string> judge=t=>string.Join("|",PaperProfile.All.Select(p=>p.MarketGate(t)??ProfileSettings.Defaults().Profiles[p.Name].Gate(t)??"OK"))+"|"+t.Pair+"|"+t.Opportunity.ToString(CultureInfo.InvariantCulture);
   RunScanner(11,rules,false,(c,list)=>rows[c]=list.ToDictionary(t=>t.Address,judge));int same=0,different=0,more=0,unexplained=0,less=0,lessTold=0;var late=new Dictionary<string,int>();var longest=0;
   LogTaps.Listen("teste","motor_experimental",v=>{string k=(string)v[1];int n;said.TryGetValue(k,out n);said[k]=n+1;told.Add((string)v[2]);});
   try{RunScanner(11,rules,true,(c,list)=>{Dictionary<string,string> old;if(!rows.TryGetValue(c,out old))return;foreach(var t in list){string was;if(old.TryGetValue(t.Address,out was)){if(was==judge(t))same++;else different++;}else{more++;if(!told.Contains(t.Address))unexplained++;}}var here=new HashSet<string>(list.Select(t=>t.Address));foreach(var k in late.Keys.Where(k=>PublicApi.Plan.Find(k)!=null).ToArray())late.Remove(k);foreach(var k in old.Keys.Where(k=>!here.Contains(k))){less++;if(told.Contains(k))lessTold++;else if(PublicApi.Plan.Find(k)==null&&!late.ContainsKey(k))late[k]=c;}foreach(var x in late)longest=Math.Max(longest,c-x.Value+1);});}finally{P11Clean();}
   Console.WriteLine("  mesmas linhas e mesmos motivos "+same+", diferentes "+different+", so no corrigido "+more+" (sem motivo escrito "+unexplained+"), so no atual "+less+" (com motivo "+lessTold+") | "+string.Join(", ",said.Select(x=>x.Key+" "+x.Value)));
   Check(same>1000&&different==0,"o mesmo token no mesmo instante tem o mesmo julgamento nos tres perfis");Check(unexplained==0,"cada token a mais tem o motivo escrito: "+unexplained);
   // The two pages are not downloaded in the same second. Now and then the one of today comes first, and this scanner cannot write about a token that it has not seen yet. It has to be asking for it in its next page.
   Check(longest<=4,"o que so o atual ve chega em ate uma pagina: "+longest+" ciclos");Check(less-lessTold<=more/10,"e isso e raro: "+(less-lessTold)+" contra "+more);
  }
  // What this front says to the page of readiness: one pool, one fact, and nothing when it is not known.
  static void PlanReady(){
   var facts=new List<ReadyFact>();ReadyFeed.Listen("teste",facts.Add);
   try{using(var f=Open(NewFolder())){
    var t=D0;var b=new DiscoveryBook(t);for(int s=0;s<=3600;s+=30){b.ScanOn.See(t.AddSeconds(s),t.AddSeconds(s),180);b.ChainOn.See(t.AddSeconds(s),t.AddSeconds(s),180);}f.scout=b;
    Func<double,double?,bool,bool,FoundCase> pool=(born,seen,priced,chain)=>new FoundCase{CA=DCa(1),Pair=DCa(2),Created=t.AddSeconds(born),Scan=seen.HasValue?t.AddSeconds(born+seen.Value):DateTime.MinValue,Reference=priced?t.AddSeconds(born+60):DateTime.MinValue,Chain=chain?t.AddSeconds(born+5):DateTime.MinValue};
    Func<FoundCase,string> said=c=>{facts.Clear();f.ScoutReady(c);return string.Join(" ",facts.Select(x=>(x.Key==ReadyFeed.ScannerTime?"tempo ":"cobertura ")+x.Good+"/"+x.Total));};
    Check(said(pool(600,90,true,true))=="tempo 1/1 cobertura 1/1"&&facts.All(x=>x.Why==null&&x.Chain==Chains.Bsc),"visto a tempo");Check(said(pool(600,120,true,true)).StartsWith("tempo 1/1")&&said(pool(600,121,true,true))=="tempo 0/1 cobertura 1/1"&&facts[0].Why!=null,"o limite e 120 s");
    Check(said(pool(600,null,true,true))=="tempo 0/1 cobertura 0/1"&&facts.All(x=>!string.IsNullOrEmpty(x.Why)),"perdido pelo scanner, com o motivo");Check(said(pool(600,90,true,false))=="tempo 1/1","sem a leitura da cadeia, a cobertura e desconhecida");
    Check(said(pool(600,null,false,true))=="","sem preco em fonte nenhuma, nao e atraso do scanner");Check(said(pool(-60,90,true,true))==""&&said(pool(3300,90,true,true))=="","o que nao foi observado do comeco ao fim nao conta");f.closing=true;
   }}finally{ReadyFeed.Silence("teste");}
  }
 }
}
