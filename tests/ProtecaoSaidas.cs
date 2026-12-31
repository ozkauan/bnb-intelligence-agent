using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // Independent simulation of falls. It uses the program's own QuoteLedger, ExitRules, PaperMath and ExitGuard over an invented price path. The market here is
 // fictitious: the delays of the sources come from measurements, the falls do not. Nothing of this is a real trade.
 sealed class FallCase {
  public double Depth,Seconds;public bool Back,Trail;public string Fault="";
  // Seconds since the fall began in which a source does not answer, or repeats itself.
  public double DexDown,ChainDown,Frozen;public double Hold; // Hold = seconds after the fall, when the default is short
 }
 // One market, seen in the same way by every policy.
 sealed class FallWorld {
  public const double End=150;public readonly FallCase C;public readonly double Start,Base,Horizon;readonly int seed;readonly double[] at,noise;readonly double phase;
  public readonly double MonitorPhase,ScanPhase;public static readonly DateTime Zero=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
  sealed class Copy {public double Made,Until,From;public bool Bad,Served;}
  readonly Dictionary<string,Copy> copies=new Dictionary<string,Copy>(StringComparer.Ordinal);readonly Dictionary<string,Random> dice=new Dictionary<string,Random>(StringComparer.Ordinal);
  public FallWorld(FallCase c,int seed){
   C=c;this.seed=seed;var r=new Random(seed*7919+17);Base=c.Trail?1.6:1;Start=120+r.NextDouble()*30;Horizon=Start+c.Seconds+Math.Max(Math.Max(End,c.Frozen+60),c.Hold);MonitorPhase=r.NextDouble()*5;ScanPhase=r.NextDouble()*30;phase=r.NextDouble()*6.28;
   // Trades about every 4 seconds, each leaving the price less than 1% from the reference.
   var t=new List<double>{0};var n=new List<double>{1};double x=0,now=0;while(now<Horizon){now+=-4*Math.Log(1-r.NextDouble());x=x*.8+(r.NextDouble()-.5)*.012;t.Add(now);n.Add(Math.Exp(x));}at=t.ToArray();noise=n.ToArray();
  }
  int Trade(double t){int i=Array.BinarySearch(at,Math.Max(0,t));return i<0?~i-1:i;}
  double Shape(double t){double d=C.Fault=="cotacao errada"||C.Fault=="no errado"?0:C.Depth/100,s=t-Start;if(s<0)return 1;if(C.Back)return s<C.Seconds?1-d:1;return s>=C.Seconds?1-d:1-d*s/C.Seconds;}
  public double Price(double t){return Base*noise[Trade(t)]*Shape(t);}
  public double Liquidity(double t){return 30000*Math.Sqrt(Price(t))*(C.Fault=="liquidez retirada"&&t>=Start?.1:1);}
  Random Dice(string name){Random r;if(!dice.TryGetValue(name,out r)){int h=17;foreach(char ch in name)h=unchecked(h*31+ch);dice[name]=r=new Random(unchecked(h*397^seed));}return r;}
  bool In(double t,double seconds){return seconds>0&&t>=Start&&t<Start+seconds;}
  // DEX Screener: content about 11 s behind the chain when it is produced, then kept for about 30 s per address asked. The first answer comes without Age.
  public const double Behind=11;
  public double Origin; // when the content of the last answer was true on the chain
  public Token Dex(string address,double t){
   if(In(t,C.DexDown))return null;var d=Dice(address);Copy c;
   if(!copies.TryGetValue(address,out c)||t>=c.Until&&!In(t,C.Frozen)){double early=c==null&&address=="monitor"?d.NextDouble()*30:d.NextDouble()<.6?0:d.NextDouble()*4,k=d.NextDouble(),keep=k<.17?25:k<.94?30:35;copies[address]=c=new Copy{Made=t-early,Until=t-early+keep};
    c.From=c.Made-Behind-4*Math.Sin(phase+c.Made/20);if(address.StartsWith("scanner",StringComparison.Ordinal)&&C.Fault=="cotacao errada"&&t>=Start&&t<Start+Math.Max(30,C.Seconds))c.Bad=true;}
   double? age=c.Served?(double?)Math.Floor(t-c.Made):null;c.Served=true;Origin=c.From;
   double price=Price(c.From)*(c.Bad?.5:1);int n=Trade(c.From);
   return new Token{Address="0x"+new string('1',40),Pair="0x"+new string('a',40),Dex="pancakeswap",Symbol="SIM",Source="DEX Screener (publico)",Price=price,Liquidity=Liquidity(c.From),Volume=n*10,Buys=n/2,Sells=n-n/2,MC=price*1e6,Seen=Zero.AddSeconds(t),Asked=Zero.AddSeconds(t-.18),Route=address,CacheAge=age};
  }
  // A node of BNB Chain: the state of half a second ago.
  // A late node tells its own time and is refused. A stopped node repeats its last block and believes to be on time.
  public ChainReading Chain(int node,double t){
   var d=Dice("no"+node);double k=d.NextDouble(),ms=k<.5?145:k<.9?145+(k-.5)/.4*125:k<.99?270+(k-.9)/.09*330:600+(k-.99)*2e5;var r=new ChainReading{Node="no"+node,Ms=ms};
   if(In(t,C.ChainDown)){r.Issue="sem resposta";r.Ms=4000;return r;}
   double at=t-.5;if(C.Fault=="nos atrasados"&&t>=Start&&t<Start+60){at-=60;r.Age=60;}if(C.Fault=="no parado"&&node==0&&t>=Start-5&&t<Start+60)at=Start-5.5;
   r.Price=Price(at)*(C.Fault=="no errado"&&node==0&&t>=Start?1-C.Depth/100:C.Fault=="pool errado"?3:1);r.Liquidity=Liquidity(at);return r;
  }
 }

 // What each policy does with the same market. Each one starts from the rules of 524 (Original only accepts by the time of arrival, as 521 did).
 public enum FallPolicy {Original521,Original524,Idade,Cadeia,Combinada,Continua,ContinuaDupla,Prazo}
 public sealed class FallResult {
  public double? Cross,Sold;public double Before,AtCross,Real,Paper,After;public string Why;public bool False,Recovered;public int DexCalls,ChainCalls;
  public double? Delay{get{return Cross.HasValue&&Sold.HasValue&&!False?(double?)Math.Max(0,Sold.Value-Cross.Value):null;}}
  // False: the real price had not crossed in the last 20 seconds either. Recovered: it is no longer crossed at the moment of the sale.
  // Points of the position's value before the fall that were lost between the crossing and the sale, at the real price of the pool. Unsold counts the value at the end.
  public double? Lost{get{return Cross.HasValue?(double?)((AtCross-(Sold.HasValue?Real:After))/Before*100):null;}}
 }
 static class FallLab {
  public static readonly double[] Depths={10,20,30,50,80,95},Durations={1,3,5,10,15,30,60};
  public static readonly FallPolicy[] Policies=(FallPolicy[])Enum.GetValues(typeof(FallPolicy));
  static readonly string[] names={"521","524 original","Idade da cópia","BNB Chain no alarme","Alarme combinado","BNB Chain contínua","Contínua com 2ª leitura","Prazo de 35 s"};
  public static string Name(FallPolicy p){return names[(int)p];}
  public static readonly GuardRules Rules=new GuardRules();public const double Tax=1;
  public static Position Held(bool trail){
   var born=FallWorld.Zero.AddMinutes(-10);double liquidity=30000,qty=PaperMath.Buy(5,Rules.Gas,Rules.Fee,Rules.Slip,Tax,liquidity);
   var p=new Position{Address="0x"+new string('1',40),EntryPair="0x"+new string('a',40),EntryDex="pancakeswap",Symbol="SIM",Strategy="Momentum",Created=born,MaxMinutes=120,Qty=qty,Cost=5,InitialCost=5,EntryPrice=1,EntryLiquidity=liquidity,LastSellTax=Tax};
   if(trail){double sell=PaperMath.Sell(qty*.5*1.5,Rules.Gas,Rules.Fee,Rules.Slip,Tax,liquidity*Math.Sqrt(1.5),false);p.Proceeds=sell;p.Partial=true;p.Qty*=.5;p.Cost*=.5;p.PeakPnl=ExitRules.Whole(p,PaperMath.Sell(p.Qty*1.6,Rules.Gas,Rules.Fee,Rules.Slip,Tax,liquidity*Math.Sqrt(1.6),false));}
   return p;
  }
  public static FallResult Run(FallCase c,FallPolicy policy,int seed,Action<double,Token> seen=null){
   var w=new FallWorld(c,seed);var r=new FallResult();var twin=new GuardTwin(Held(c.Trail));var start=new GuardTwin(Held(c.Trail));var ledger=new QuoteLedger();
   Func<double,double> worth=t=>start.Sell(Rules,w.Price(t),w.Liquidity(t),Tax);Func<double,bool> crossing=t=>start.Crossing(Rules,w.Price(t),w.Liquidity(t),Tax)!=null;
   r.Before=worth(w.Start-.01);for(double t=w.Start;t<w.Horizon;t+=.1)if(crossing(t)){r.Cross=t;r.AtCross=worth(t);break;}r.After=worth(w.Horizon);
   Token used=null,last=null,hint=null,before=null;bool alarm=false;double? gap=null;
   Action<double,string> sold=(t,why)=>{r.Sold=t;r.Why=why;r.Real=worth(t);r.Paper=twin.P.Proceeds-start.P.Proceeds;r.Recovered=!crossing(t);r.False=!r.Cross.HasValue||t<r.Cross||!crossing(t)&&!crossing(t-20);};
   bool chain=policy>=FallPolicy.Cadeia&&policy!=FallPolicy.Prazo,always=policy==FallPolicy.Continua||policy==FallPolicy.ContinuaDupla;int exact=0;
   Func<int,double,ChainReading> read=(n,t)=>{r.ChainCalls++;return w.Chain(n,t);};var verdict=GuardVerdict.Unknown;
   // The reading of BNB Chain that a priority alarm asks for. True = sold.
   Func<double,bool> onChain=t=>{
    verdict=GuardVerdict.Unknown;    if(!ExitGuard.Comparable(gap))return false;var one=read(0,t);t+=one.Ms/1000;double? known=used==null?null:used.Liquidity;
    Func<ChainReading,double,GuardVerdict> judge=(x,at)=>{var v=ExitGuard.Judge(twin,Rules,Tax,known,hint,x,null);if(v!=GuardVerdict.Unknown||!x.Ok)return v;var two=read(1,at);t=at+two.Ms/1000;return ExitGuard.Judge(twin,Rules,Tax,known,hint,x,two);};
    if((verdict=judge(one,t))!=GuardVerdict.Confirmed)return false;
    if(policy==FallPolicy.ContinuaDupla){t+=3;one=read(0,t);t+=one.Ms/1000;hint=null;if(judge(one,t)!=GuardVerdict.Confirmed)return false;}
    twin.End(twin.Sell(Rules,one.Price.Value,one.Liquidity??known,Tax),one.Price.Value,"BNB Chain",FallWorld.Zero.AddSeconds(t));sold(t,twin.Why);return true;};
   // The order proven by the age of the HTTP copy: the same address again and, if it does not settle, the exact pool by its own address.
   Func<double,bool> onAge=t=>{
    if(hint==null||used==null)return false;var from=HttpOrigin.Of(used)??used.FirstSeen;r.DexCalls++;var x=w.Dex(hint.Route,t+.2);
    if(x==null||HttpOrigin.Newer(HttpOrigin.Of(x),from)!=true){string address="exato"+exact;r.DexCalls+=2;w.Dex(address,t+.4);x=w.Dex(address,t+.4);if(x==null||HttpOrigin.Newer(HttpOrigin.Of(x),from)!=true)return false;}
    if(twin.Crossing(Rules,x.Price.Value,x.Liquidity,Tax)==null)return false;var at=x.Seen.AddSeconds(.2);var why=twin.Take(Rules,x.Price.Value,x.Liquidity,Tax,at);if(why==null)return false;sold((at-FallWorld.Zero).TotalSeconds,why);return true;};
   Func<Token,double,bool> receive=(t,at)=>{
    if(seen!=null)seen(at,t);if(t==null){if(last!=null)hint=null;return true;}last=t;var photo=ledger.See(t);
    if(policy==FallPolicy.Original521||!QuoteLedger.Refused(t)){used=t;if(photo==Photo.New||policy==FallPolicy.Original521){alarm=false;hint=before=null;}return false;}
    if(photo==Photo.Unsure&&twin.Crossing(Rules,t.Price.Value,t.Liquidity,Tax,GuardRules.Margin)!=null){alarm=true;before=hint;hint=t;}return false;};
   Func<double,bool> decide=t=>{if(used==null||used.Frozen||t-(used.Seen-FallWorld.Zero).TotalSeconds>15)return false;var why=twin.Take(Rules,used.Price.Value,used.Liquidity,Tax,FallWorld.Zero.AddSeconds(t));if(why==null)return false;sold(t,why);return true;};
   double monitor=w.MonitorPhase,scan=w.ScanPhase;int scans=0;
   while(true){
    double t=Math.Min(monitor,scan);if(t>=w.Horizon)break;bool silent;
    if(t==monitor){monitor+=c.Fault=="monitor atrasado"&&t>=w.Start-12?12:5.02;silent=receive(w.Dex("monitor",t),t);}
    else{scan+=30.3;scans++;silent=receive(w.Dex("scanner"+scans,t),t);}
    if(decide(t))break;if(policy<FallPolicy.Idade)continue;
    if(chain&&!gap.HasValue&&t>20&&used!=null){gap=ExitGuard.GapOf(read(0,t).Price,used.Price);}
    if(policy==FallPolicy.Prazo){if(alarm&&ExitGuard.Overdue(used,before,hint)&&hint.Seen==FallWorld.Zero.AddSeconds(t)){var late=twin.Take(Rules,hint.Price.Value,hint.Liquidity,Tax,hint.Seen);if(late!=null){sold(t,late);break;}}continue;}
    if(!always&&!alarm&&!silent)continue;
    if(chain&&onChain(t))break;if((policy==FallPolicy.Idade||policy==FallPolicy.Combinada&&verdict==GuardVerdict.Unknown)&&alarm&&onAge(t))break;
   }
   return r;
  }
  public static double Pc(IEnumerable<double> values,double p){var b=values.OrderBy(x=>x).ToArray();if(b.Length==0)return double.NaN;double k=p*(b.Length-1);int i=(int)k;return i+1<b.Length?b[i]+(b[i+1]-b[i])*(k-i):b[i];}
  public static FallResult[] Many(FallCase c,FallPolicy p,int from,int count){var x=new FallResult[count];Parallel.For(0,count,i=>x[i]=Run(c,p,from+i));return x;}
  public static FallCase Fault(string name){
   switch(name){
    case "Queda de 50% em 10 s, sem falhas":return new FallCase{Depth=50,Seconds=10};
    case "DEX Screener sem resposta por 60 s":return new FallCase{Depth=50,Seconds=10,DexDown=60};
    case "DNS: nenhuma fonte responde por 60 s":return new FallCase{Depth=50,Seconds=10,DexDown=60,ChainDown=60};
    case "BNB Chain sem resposta por 60 s":return new FallCase{Depth=50,Seconds=10,ChainDown=60};
    case "Cache congelado por 120 s":return new FallCase{Depth=50,Seconds=10,Frozen=120};
    case "Cache congelado por 60 s":return new FallCase{Depth=50,Seconds=10,Frozen=60};
    case "Cache congelado por 300 s":return new FallCase{Depth=50,Seconds=10,Frozen=300};
    case "Cache congelado por 120 s e cotação errada por 70 s":return new FallCase{Depth=50,Seconds=70,Fault="cotacao errada",Frozen=120};
    case "Monitor a cada 12 s":return new FallCase{Depth=50,Seconds=10,Fault="monitor atrasado"};
    case "90% da liquidez retirada":return new FallCase{Seconds=1,Fault="liquidez retirada"};
    case "Cotação errada de -50% no scanner":return new FallCase{Depth=50,Seconds=1,Fault="cotacao errada"};
    case "Nós da BNB Chain 60 s atrasados":return new FallCase{Depth=50,Seconds=10,Fault="nos atrasados"};
    case "Primeiro nó parado por 60 s sem avisar":return new FallCase{Depth=50,Seconds=10,Fault="no parado"};
    case "Leitura de outro pool, com preço 3 vezes maior":return new FallCase{Depth=50,Seconds=10,Fault="pool errado"};
    case "Primeiro nó errado, -50%":return new FallCase{Depth=50,Seconds=1,Fault="no errado"};
   }throw new ArgumentException(name);
  }
  public static readonly string[] Faults={"Queda de 50% em 10 s, sem falhas","DEX Screener sem resposta por 60 s","DNS: nenhuma fonte responde por 60 s","BNB Chain sem resposta por 60 s","Cache congelado por 60 s","Cache congelado por 120 s","Cache congelado por 300 s","Cache congelado por 120 s e cotação errada por 70 s","Monitor a cada 12 s","90% da liquidez retirada","Cotação errada de -50% no scanner","Primeiro nó errado, -50%","Nós da BNB Chain 60 s atrasados","Primeiro nó parado por 60 s sem avisar","Leitura de outro pool, com preço 3 vezes maior"};
  // Seconds between an uncertain quote and the next one that the ledger accepts, in a calm market. It is compared with the waits measured in real use.
  public static double[] Waits(int seeds,out double share){
   var waits=new List<double>();int all=0,unsure=0;for(int i=1;i<=seeds;i++){var ledger=new QuoteLedger();var open=new List<double>();Run(new FallCase{Depth=0,Seconds=60},FallPolicy.Original524,i,(at,t)=>{if(t==null)return;var c=t.Copy();c.Photo=Photo.Unjudged;var v=ledger.See(c);if(at<60)return;all++;if(v==Photo.Unsure){unsure++;open.Add(at);}else if(v==Photo.New){waits.AddRange(open.Select(x=>at-x));open.Clear();}});}
   share=100.0*unsure/all;return waits.ToArray();
  }
  static string F(double v,string f="0.0"){return double.IsNaN(v)?"":v.ToString(f,CultureInfo.InvariantCulture);}
  public static void Report(string folder,int seeds,bool onlyFaults=false){
   Directory.CreateDirectory(folder);const string head="politica,simulacoes,cruzaram,atraso_p50_s,atraso_p90_s,atraso_p95_s,atraso_p99_s,atraso_max_s,sem_venda,vendas_falsas,vendas_apos_a_volta,registrado_menos_real_pp,perda_media_pp,perda_p95_pp,consultas_dex_extra,consultas_cadeia";
   Func<FallResult[],string> row=x=>{var d=x.Where(r=>r.Delay.HasValue).Select(r=>r.Delay.Value).ToArray();var l=x.Where(r=>r.Lost.HasValue).Select(r=>r.Lost.Value).ToArray();int n=x.Count(r=>r.Cross.HasValue);
    return string.Join(",",x.Length,n,F(Pc(d,.5)),F(Pc(d,.9)),F(Pc(d,.95)),F(Pc(d,.99)),F(Pc(d,1)),x.Count(r=>r.Cross.HasValue&&!r.Sold.HasValue),x.Count(r=>r.False),x.Count(r=>r.Recovered),F(x.Any(r=>r.Sold.HasValue)?x.Where(r=>r.Sold.HasValue).Average(r=>(r.Paper-r.Real)/r.Before*100):double.NaN),F(l.Length==0?double.NaN:l.Average()),F(Pc(l,.95)),F(x.Average(r=>r.DexCalls)),F(x.Average(r=>r.ChainCalls)));};
   double share;var calm=Waits(seeds,out share);File.WriteAllText(Path.Combine(folder,"esperas.csv"),"cotacoes_incertas,parcela_pct,p50_s,p90_s,p95_s,p99_s,max_s\r\n"+string.Join(",",calm.Length,F(share),F(Pc(calm,.5)),F(Pc(calm,.9)),F(Pc(calm,.95)),F(Pc(calm,.99)),F(Pc(calm,1)))+"\r\n");
   using(var w=new StreamWriter(Path.Combine(folder,"falhas.csv"),false,new UTF8Encoding(true))){w.WriteLine("falha,"+head);foreach(var f in Faults)foreach(var p in Policies)w.WriteLine("\""+f+"\","+Name(p)+","+row(Many(Fault(f),p,1,seeds*2)));}
   if(onlyFaults)return;using(var w=new StreamWriter(Path.Combine(folder,"quedas.csv"),false,new UTF8Encoding(true))){w.WriteLine("queda_pct,duracao_s,forma,posicao,"+head);
    foreach(var back in new[]{false,true})foreach(var trail in new[]{false,true})foreach(var d in Depths)foreach(var s in Durations)foreach(var p in Policies)
     w.WriteLine(d+","+s+","+(back?"Cai e volta":"Cai e fica")+","+(trail?"Trailing":"Stop")+","+Name(p)+","+row(Many(new FallCase{Depth=d,Seconds=s,Back=back,Trail=trail},p,1,seeds)));}
  }
 }

 public partial class MainForm {
  static Dictionary<string,Action> ProtecaoSaidas(FakeNet net){return new Dictionary<string,Action>{{"saidas: quedas simuladas",Falls},{"saidas: simulador igual ao motor",FallsLikeEngine},{"saidas: leitura do pool na BNB Chain",()=>GuardChain(net)},{"saidas: duas evidencias",GuardEvidence},{"saidas: estudo nao muda o agente",()=>GuardStudy(net)},{"saidas: divergencia persistente",Persistent},{"saidas: conexoes separadas",()=>GuardConnections(net)},{"saidas: qualidade das cotacoes",QuoteQuality},{"saidas: placar das politicas",()=>Scores(net)},{"saidas: pool confirmado na fabrica",()=>PoolFactory(net)},{"saidas: reserva do agente",()=>GuardReserve(net)},{"saidas: mesmas decisoes com o estudo",()=>SameDecisions(net)}};}

  static void Falls(){
   const int n=40;Func<FallCase,FallPolicy,FallResult[]> run=(c,p)=>FallLab.Many(c,p,1,n);Func<FallResult[],double,double> late=(x,p)=>FallLab.Pc(x.Where(r=>r.Delay.HasValue).Select(r=>r.Delay.Value),p);
   var fall=new FallCase{Depth=50,Seconds=10};var old=run(fall,FallPolicy.Original524);var chain=run(fall,FallPolicy.Continua);
   Check(old.All(r=>r.Cross.HasValue&&r.Sold.HasValue)&&late(old,.5)>10&&late(old,1)>30&&late(old,1)<60,"524: a queda demora a aparecer na fonte: "+late(old,.5)+" / "+late(old,1));
   Check(chain.All(r=>r.Sold.HasValue&&!r.False)&&late(chain,1)<7,"a leitura do pool a cada passada responde em ate uma passada: "+late(chain,1));
   Check(chain.Average(r=>r.Lost.Value)<old.Average(r=>r.Lost.Value),"e perde menos na mesma queda");
   double share;var waits=FallLab.Waits(n,out share);Check(waits.Length>50&&FallLab.Pc(waits,.5)>8&&FallLab.Pc(waits,.5)<20&&FallLab.Pc(waits,.99)<40,"a espera simulada fica perto da medida em uso real: "+FallLab.Pc(waits,.5)+" / "+FallLab.Pc(waits,.99));
   foreach(var trail in new[]{false,true})Check(FallLab.Policies.All(p=>run(new FallCase{Depth=10,Seconds=10,Trail=trail},p).All(r=>r.Cross.HasValue||!r.Sold.HasValue)),"sem cruzar a regra ninguem vende");
   // A wrong quote of the source is not a fall. The order of the copy says when, not whether it is true.
   Func<string,FallPolicy,FallResult[]> fault=(name,p)=>run(FallLab.Fault(name),p);string wrong="Cotação errada de -50% no scanner";
   var accepted=fault(wrong,FallPolicy.Original524);int already=accepted.Count(r=>r.False);Check(already<n/4,"524: a espera barra quase toda cotacao errada: "+already);
   foreach(var p in new[]{FallPolicy.Cadeia,FallPolicy.Combinada,FallPolicy.Continua,FallPolicy.ContinuaDupla})Check(fault(wrong,p).Count(r=>r.False)==already,"a cadeia nao cria venda falsa alem das que a 524 ja faria: "+p);
   Check(fault(wrong,FallPolicy.Idade).Count(r=>r.False)>n/2,"limite conhecido: a idade prova a ordem, nao o preco");
   foreach(var p in FallLab.Policies)Check(fault("Primeiro nó errado, -50%",p).All(r=>!r.Sold.HasValue),"um no errado sozinho nao vende: "+p);
   // Without any source there is no price, and no sale is invented.
   foreach(var p in FallLab.Policies)Check(fault("DNS: nenhuma fonte responde por 60 s",p).All(r=>r.Sold.HasValue&&r.Delay>=55),"sem fonte ninguem vende: "+p);
   Check(late(fault("DEX Screener sem resposta por 60 s",FallPolicy.Cadeia),1)<7&&late(fault("DEX Screener sem resposta por 60 s",FallPolicy.Original524),.5)>50,"a cadeia cobre a falta da fonte");
   Check(late(fault("Cache congelado por 120 s",FallPolicy.Continua),1)<7,"cache congelado nao atrasa a leitura continua");
   foreach(var name in new[]{"Nós da BNB Chain 60 s atrasados","Leitura de outro pool, com preço 3 vezes maior"})Check(fault(name,FallPolicy.Continua).Zip(fault(name,FallPolicy.Original524),(a,b)=>a.Sold==b.Sold).All(x=>x),"leitura que nao serve nao muda nada: "+name);
   Check(fault("Primeiro nó parado por 60 s sem avisar",FallPolicy.Continua).All(r=>!r.False)&&late(fault("Primeiro nó parado por 60 s sem avisar",FallPolicy.Continua),1)>10,"limite conhecido: um no parado que nao avisa atrasa a leitura continua");
   Check(fault("BNB Chain sem resposta por 60 s",FallPolicy.Continua).Zip(fault("BNB Chain sem resposta por 60 s",FallPolicy.Original524),(a,b)=>a.Sold==b.Sold).All(x=>x),"sem a cadeia, tudo volta a ser como na 524");
  }

  // The same quotes, given to the program's own window: it must sell in the same step, for the same reason and value, and not in the step before.
  static void FallsLikeEngine(){
   int sales=0;foreach(double depth in new double[]{30,50,80})for(int seed=1;seed<=4;seed++){
    var trace=new List<Tuple<double,Token>>();var r=FallLab.Run(new FallCase{Depth=depth,Seconds=5},FallPolicy.Original524,seed,(at,t)=>trace.Add(Tuple.Create(at,t)));Check(r.Sold.HasValue,"a simulacao vendeu");
    foreach(bool before in new[]{true,false}){
     var steps=trace.Take(trace.Count-(before?1:0)).ToArray();string data=NewFolder();
     using(var f=Open(data)){
      Check((double)f.autoSL.Value==FallLab.Rules.Stop&&(double)f.autoTP.Value==FallLab.Rules.TakeProfit&&(double)f.trailGap.Value==FallLab.Rules.Trail&&(double)f.gas.Value==FallLab.Rules.Gas&&(double)f.fee.Value==FallLab.Rules.Fee&&(double)f.slip.Value==FallLab.Rules.Slip,"a simulacao usa os valores padrao do agente");
      f.book=f.books[W];var p=FallLab.Held(false);var now=DateTime.UtcNow;p.Created=now.AddMinutes(-10);f.book.Positions.Add(p);double last=steps.Last().Item1;
      foreach(var s in steps){var t=s.Item2.Copy();var shift=now-FallWorld.Zero.AddSeconds(last);t.Photo=Photo.Unjudged;t.Seen=t.Seen+shift;t.Asked=t.Asked+shift;f.TrackQuotes(new[]{t},"Monitor");}
      f.InBook(W,()=>f.ManageExits());var sale=f.LastSale(W);
      if(before)Check(sale==null,"o motor tambem nao vende um passo antes ("+depth+"%, "+seed+")");else{Check(sale!=null&&sale.Thesis.Contains(r.Why)&&Math.Abs(sale.Amount-r.Paper)<1e-9,"o motor vende no mesmo passo ("+depth+"%, "+seed+"): "+(sale==null?"nao vendeu":sale.Thesis+" "+sale.Amount+" x "+r.Paper));sales++;}
     }Directory.Delete(data,true);
    }
   }Check(sales==12,"doze vendas comparadas");
  }

  // Found by the independent review: a real fall stays uncertain for as long as the address in use repeats its old copy. Nothing limits it to 30 seconds.
  static void Persistent(){
   var now=DateTime.UtcNow;Func<string,double,int,double,Token> from=(route,price,n,at)=>new Token{Address=CA,Pair=PoolA,Dex=Dex,Symbol="TST",Source="DEX Screener (publico)",Price=price,Liquidity=30000*Math.Sqrt(price),Volume=n,Buys=n,Sells=n,Seen=now.AddSeconds(at),Asked=now.AddSeconds(at-.2),Route=route};
   // The monitor repeats 1.00 and the scanner shows half. One address that repeats the fall, or a new address each time with other content: both wait.
   foreach(int seconds in new[]{60,120,300})foreach(bool other in new[]{false,true}){
    var ledger=new QuoteLedger();Func<double,Photo> monitor=at=>ledger.See(from("monitor",1,100,at));ledger.See(from("monitor",1.01,99,-seconds-15));monitor(-seconds-10);int falls=0;
    for(double at=-seconds;at<=0;at+=5){Check(monitor(at)==Photo.Repeated,"o endereco em uso repete a copia antiga");if(at%30==0){falls++;Check(ledger.See(from(other?"scanner"+at:"scanner",other?.5-falls*.01:.5,other?100+falls:101,at+1))==Photo.Unsure,"queda ainda incerta depois de "+(seconds+at)+" s");}}
    Check(falls==seconds/30+1,"todas as cotacoes da queda foram recusadas em "+seconds+" s");Check(ledger.See(from("monitor",.5,200,5))==Photo.New,"so termina quando o endereco em uso muda");
   }
   var free=new QuoteLedger();free.See(from("monitor",1.01,99,-80));free.See(from("monitor",1,100,-75));free.See(from("scanner",.5,101,-60));free.See(from("monitor",1,100,-55));Check(free.See(from("scanner",.49,102,-30))==Photo.New,"o mesmo endereco mostrando outro conteudo prova a ordem");
   free=new QuoteLedger();free.See(from("monitor",1.01,99,-80));free.See(from("monitor",1,100,-75));Check(free.See(from("scanner",.5,101,-62))==Photo.Unsure&&free.See(from("scanner",.5,101,-58))==Photo.New,"sem confirmacao da cotacao em uso a espera acaba em 15 s");
   // The real window with the same quotes: it holds the position, and the study only writes that it happened.
   foreach(bool on in new[]{false,true}){
    string data=NewFolder();DiagnosticsLog.Init(Path.Combine(data,"registros"));using(var f=Open(data)){
     f.Prefs.ExitStudy=on;f.studying=true;f.ExitStudyTick(); // only listens: no reading of the chain here
     f.book=f.books[W];var p=FallLab.Held(false);p.Address=CA;p.EntryPair=PoolA;p.EntryDex=Dex;p.Created=now.AddMinutes(-10);f.book.Positions.Add(p);
     f.TrackQuotes(new[]{from("monitor",1.01,99,-85)},"Monitor");for(double at=-80;at<=-5;at+=5){f.TrackQuotes(new[]{from("monitor",1,100,at)},"Monitor");if(at%30==0||at==-5)f.TrackQuotes(new[]{from("scanner",.5,101,at+1)},"Scanner");}
     f.ExitStudyTick();f.InBook(W,()=>f.ManageExits());Check(f.LastSale(W)==null&&f.book.Positions.Count==1,"queda de 50% incerta por quase 60 s: o motor segura a posicao");Check(f.divergences.Count==(on?1:0),"o estudo so acompanha quando ligado");
     f.TrackQuotes(new[]{from("monitor",.5,200,0)},"Monitor");f.ExitStudyTick();f.InBook(W,()=>f.ManageExits());Check(f.LastSale(W)!=null&&f.LastSale(W).Thesis.Contains("Stop loss"),"e vende quando o endereco em uso muda");
     DiagnosticsLog.Flush();var files=Directory.GetFiles(DiagnosticsLog.Root,"estudo_divergencias*.csv",SearchOption.AllDirectories);Check(files.Length==(on?1:0),"registro da divergencia so com o estudo ligado");
    }DiagnosticsLog.Close();Directory.Delete(data,true);
   }
   var used=from("monitor",1,100,0);used.FirstSeen=now.AddSeconds(-40);Check(ExitGuard.Overdue(used,from("a",.5,1,0),from("b",.5,1,30))&&!ExitGuard.Overdue(used,null,from("b",.5,1,30)),"prazo pede duas cotacoes");used.FirstSeen=now.AddSeconds(-20);Check(!ExitGuard.Overdue(used,from("a",.5,1,0),from("b",.5,1,30)),"e uma copia mais velha que o normal");
   // What each candidate would do about it, in the simulation.
   Func<string,FallPolicy,FallResult[]> run=(name,p)=>FallLab.Many(FallLab.Fault(name),p,1,40);Func<FallResult[],double> longest=x=>x.Where(r=>r.Delay.HasValue).Select(r=>r.Delay.Value).DefaultIfEmpty(0).Max();
   Check(run("Cache congelado por 300 s",FallPolicy.Original524).All(r=>r.Delay>250),"524: a espera dura o tempo do congelamento");
   Check(longest(run("Cache congelado por 300 s",FallPolicy.Cadeia))<60&&longest(run("Cache congelado por 300 s",FallPolicy.Continua))<9,"a leitura da cadeia encerra a divergencia");
   Check(longest(run("Cache congelado por 300 s",FallPolicy.Prazo))<100,"o prazo tambem encerra, mais tarde");
   Check(run("Cache congelado por 120 s e cotação errada por 70 s",FallPolicy.Cadeia).All(r=>!r.Sold.HasValue)&&run("Cache congelado por 120 s e cotação errada por 70 s",FallPolicy.Prazo).Any(r=>r.False),"o prazo sozinho aceita uma cotacao errada que persiste; a cadeia nega");
  }

  // The double as 32 bytes in hexadecimal. The precision of a double is enough here.
  static string Hex64(double x){var b=new StringBuilder();x=Math.Floor(x);while(x>0){double q=Math.Floor(x/16);b.Insert(0,"0123456789abcdef"[(int)(x-q*16)]);x=q;}return b.ToString().PadLeft(64,'0');}
  static string Words(params double[] v){return "\"0x"+string.Join("",v.Select(Hex64))+"\"";}
  static void GuardChain(FakeNet net){
   net.ResetChain();net.Reserve=1e18;net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});string bnbPool="0x16b9a82891338f9ba80e2d6970fdda79d1eb0dae";double tokens=1e24,bnb=20e18;bool v3=false;
   net.Extra=(to,data)=>data=="0x0902f1ac"?to==bnbPool?Words(600e21,1e21,0):v3?"\"0x\"":Words(tokens,bnb,0):data=="0x3850c7bd"&&v3?Words(Math.Sqrt(bnb/tokens)*Math.Pow(2,96),0,0,0,0,0,1):data.StartsWith("0x70a08231",StringComparison.Ordinal)&&to==FakeNet.Wbnb?Words(bnb):null;
   PublicApi.ResetLimits();PublicApi.ResetGuard();var pool=PublicApi.GuardPool(CA,PoolA);Check(pool.Issue==null&&pool.First&&pool.Bnb&&!pool.V3,"pool V2 lido: "+pool.Issue);
   int calls=net.Count("nodereal");var r=PublicApi.GuardRead(pool);Check(r.Ok&&Math.Abs(r.Price.Value/.012-1)<1e-9&&Math.Abs(r.Liquidity.Value/24000-1)<1e-9,"preco e liquidez das reservas, em dolar pelo pool de BNB: "+r.Price+" "+r.Liquidity+" "+r.Issue);Check(net.Count("nodereal")==calls+1,"uma consulta por leitura");
   bnb/=2;tokens*=2;r=PublicApi.GuardRead(pool);Check(Math.Abs(r.Price.Value/.003-1)<1e-9&&Math.Abs(r.Liquidity.Value/12000-1)<1e-9,"a queda aparece na leitura seguinte");
   net.ChainLag=200;r=PublicApi.GuardRead(pool);Check(!r.Ok&&!r.Price.HasValue&&r.Issue.Contains("atrasado"),"no parado nao vale: "+r.Issue);net.ChainLag=0;
   bnb=0;r=PublicApi.GuardRead(pool);Check(!r.Ok&&r.Issue!=null,"reserva zerada nao vira preco");bnb=20e18;tokens=1e24;
   net.Down.Add("nodereal");r=PublicApi.GuardRead(pool);Check(!r.Ok&&r.Issue!=null&&!r.Price.HasValue,"sem resposta nao ha preco");Check(PublicApi.GuardRead(pool,PublicApi.GuardNode(1)).Ok,"o segundo no responde sozinho");net.Down.Clear();
   PublicApi.ResetGuard();net.Limited.Add("nodereal");r=PublicApi.GuardRead(pool);calls=net.Count("nodereal");r=PublicApi.GuardRead(pool);Check(!r.Ok&&net.Count("nodereal")==calls&&r.Issue.Contains("pausa"),"429 pausa o estudo");net.Limited.Clear();
   calls=net.Count("publicnode");Check(PublicApi.PoolReserve(Quote(PoolA,1)).Issue==null&&net.Count("publicnode")>calls,"e nao pausa o agente");PublicApi.ResetGuard();
   v3=true;pool=PublicApi.GuardPool(CA,PoolA);r=PublicApi.GuardRead(pool);Check(pool.V3&&r.Ok&&!r.Liquidity.HasValue&&Math.Abs(r.Price.Value/.012-1)<1e-9,"pool V3: preco pela raiz, liquidez nao comparavel: "+r.Price+" "+pool.Issue+r.Issue);v3=false;
   net.Quote=FakeNet.Usdt;pool=PublicApi.GuardPool(CA,PoolA);r=PublicApi.GuardRead(pool);Check(!pool.Bnb&&r.Ok&&Math.Abs(r.Price.Value/2e-5-1)<1e-9,"pool pago em USDT");
   net.Quote="0x"+new string('7',40);Check(PublicApi.GuardPool(CA,PoolA).Issue.Contains("sem referencia"),"pool pago em token desconhecido fica sem leitura");Check(PublicApi.GuardPool(CA,"0x"+new string('b',64)).Issue!=null,"pool sem contrato proprio fica sem leitura");
   var exact=PublicApi.GuardExact(CA,PoolA,Dex);Check(exact!=null&&exact.Pair==PoolA&&exact.Route.EndsWith(PoolA),"pool exato pelo proprio endereco");
   net.Extra=null;net.ResetChain();net.Pools.Clear();
  }

  static void GuardEvidence(){
   var r=FallLab.Rules;var twin=new GuardTwin(FallLab.Held(false));Func<double,ChainReading> at=p=>new ChainReading{Price=p,Liquidity=30000*Math.Sqrt(p),Age=1};Func<double,Token> hint=p=>new Token{Price=p,Liquidity=30000*Math.Sqrt(p)};
   Func<Token,ChainReading,ChainReading,GuardVerdict> judge=(h,a,b)=>ExitGuard.Judge(twin,r,1,30000,h,a,b);
   Check(judge(hint(.6),at(.6),null)==GuardVerdict.Confirmed,"cotacao incerta e cadeia concordam");Check(judge(hint(.6),at(1),null)==GuardVerdict.Denied,"cadeia nega a queda");
   Check(judge(null,at(.6),null)==GuardVerdict.Unknown&&judge(null,at(.6),at(1))==GuardVerdict.Unknown&&judge(null,at(.6),at(.6))==GuardVerdict.Confirmed,"sem a cotacao, so dois nos concordando");
   Check(judge(hint(.6),null,null)==GuardVerdict.Unknown&&judge(hint(.6),new ChainReading{Issue="x"},null)==GuardVerdict.Unknown,"sem leitura nao ha confirmacao");
   var old=at(.6);old.Age=GuardRules.ChainAge+1;Check(judge(hint(.6),old,null)==GuardVerdict.Unknown,"leitura velha nao confirma");
   double edge=.7;while(twin.Crossing(r,edge,30000,1)!=null)edge+=.001;Check(twin.Crossing(r,edge+.005,30000,1)==null&&twin.Crossing(r,edge+.005,30000,1,GuardRules.Margin)!=null&&twin.Crossing(r,edge+.1,30000,1,GuardRules.Margin)==null,"a margem so antecipa o pedido de leitura");
   Check(twin.Crossing(r,double.NaN,30000,1)==null&&twin.Crossing(r,.5,null,1)==null&&twin.Crossing(r,.5,0,1)==null,"dado ausente nao cruza nada");
   var held=FallLab.Held(false);var copy=new GuardTwin(held);copy.Take(r,.5,20000,1,FallWorld.Zero);Check(copy.Closed&&held.Proceeds==0&&held.Qty>0,"a copia nunca altera a posicao");
   Check(!ExitGuard.Comparable(null)&&!ExitGuard.Comparable(20)&&ExitGuard.Comparable(-3)&&ExitGuard.GapOf(1,null)==null,"pool que a leitura nao reproduz fica de fora");
   Check(ExitGuard.HoldEntries(true,GuardVerdict.Unknown,0)&&!ExitGuard.HoldEntries(true,GuardVerdict.Denied,0)&&ExitGuard.HoldEntries(false,GuardVerdict.Unknown,16)&&!ExitGuard.HoldEntries(false,GuardVerdict.Unknown,5),"regra candidata para novas entradas");
   var now=DateTime.UtcNow;Check(HttpOrigin.Of(new Token{Seen=now})==null&&HttpOrigin.Of(new Token{Seen=now,CacheAge=20})==now.AddSeconds(-20),"sem Age a origem fica desconhecida");
   Check(HttpOrigin.Newer(now,now.AddSeconds(-5))==true&&HttpOrigin.Newer(now.AddSeconds(-5),now)==false&&HttpOrigin.Newer(now,now.AddSeconds(-1))==null&&HttpOrigin.Newer(null,now)==null,"ordem pela idade da copia");
  }

  // The agent does exactly the same with the study on and off. Only the study's own file changes.
  static void GuardStudy(FakeNet net){
   string logs=NewFolder();DiagnosticsLog.Init(logs);double price=1;string bnbPool="0x16b9a82891338f9ba80e2d6970fdda79d1eb0dae";net.ResetChain();net.Reserve=1e18;net.Extra=(to,data)=>data=="0x0902f1ac"?to==bnbPool?Words(600e21,1e21,0):Words(25000e18/Math.Sqrt(price),25000e18/600*Math.Sqrt(price),0):data.StartsWith("0x70a08231",StringComparison.Ordinal)&&to==FakeNet.Wbnb?Words(25000e18/600*Math.Sqrt(price)):null;
   var pool=new FakePool{CA=CA,Pair=PoolA,Price=1,Liquidity=50000};net.Pools.Add(pool);var ends=new List<string>();
   foreach(bool on in new[]{false,true}){
    price=pool.Price=1;PublicApi.ResetGuard();string data=NewFolder();
    using(var f=Open(data)){
     Check(!f.Prefs.ExitStudy,"o estudo vem desligado");f.Prefs.ExitStudy=on;var thread=f.Away(()=>System.Threading.Thread.CurrentThread.IsThreadPoolThread);Wait(thread);Check(!thread.Result,"o estudo nao ocupa as threads do monitor");f.Hold(W);Action pass=()=>{pool.Buys++;f.Pass();f.ExitStudyTick(true);if(f.exitStudy!=null)Wait(f.exitStudy);System.Threading.Thread.Sleep(40);};
     pass();pass();Check(on?f.GuardReads>=2&&f.guardPools.Values.Single().Gap.HasValue:f.GuardReads==0&&f.guardPools.Count==0,"desligado nao consulta nada, ligado compara o pool");
     price=.5;string before=State(f);pass();Check(State(f)==before,"a cadeia caiu, a fonte ainda nao: o agente espera");Check(f.guardCases.Count==(on?1:0),"o estudo registra a queda confirmada por dois nos");
     pool.Price=.5;pool.Liquidity=50000*Math.Sqrt(.5);pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss"),"o agente vende quando a fonte mostra");pass();
     Check(f.guardCases.Count==0,"caso encerrado com a venda do agente");ends.Add(f.books[W].Cash.ToString("R",CultureInfo.InvariantCulture)+f.LastSale(W).Thesis);
     if(on){DiagnosticsLog.Flush();string file=Directory.GetFiles(DiagnosticsLog.Root,"estudo_saidas*.csv",SearchOption.AllDirectories).OrderBy(x=>File.GetLastWriteTimeUtc(x)).Last();string text;using(var s=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)))text=s.ReadToEnd();foreach(var e in new[]{"Pool comparado","Confirmado","Agente vendeu"})Check(text.Contains(e),"registro do estudo: "+e);}
    }Directory.Delete(data,true);
   }
   Check(ends[0]==ends[1],"mesma venda com o estudo ligado e desligado: "+ends[0]+" x "+ends[1]);net.Extra=null;net.ResetChain();net.Pools.Clear();
  }

  // Frozen copy, real age, withdrawn liquidity, late servers and one origin counted once.
  static void QuoteQuality(){
   var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);Func<double,DateTime> at=s=>now.AddSeconds(s);
   Func<double,int,double,Photo,Token> quote=(price,n,s,photo)=>new Token{Address=CA,Pair=PoolA,Dex=Dex,Source="DEX Screener (publico)",Price=price,Liquidity=1000,Volume=n,Buys=n,Sells=n,Seen=at(s),FirstSeen=at(s),Photo=photo};
   Func<double,double,ChainReading> chain=(price,root)=>new ChainReading{Price=price,Liquidity=1000,Root=root,Age=1};
   Check(EvidenceOrigin.Of(quote(1,1,0,Photo.New))==EvidenceOrigin.Index&&EvidenceOrigin.Of(null)==null,"origem da cotacao");
   Check(EvidenceOrigin.Independent(EvidenceOrigin.Index,EvidenceOrigin.Index)==1&&EvidenceOrigin.Independent(EvidenceOrigin.Chain,EvidenceOrigin.Chain,null)==1&&EvidenceOrigin.Independent(EvidenceOrigin.Index,EvidenceOrigin.Chain)==2,"mesma origem conta uma vez");
   // A quiet pool: the same content for 5 minutes is not a frozen copy, because the pool did not move.
   var w=new QuoteWatch();var first=quote(1,1,0,Photo.New);w.See(first);Func<double,Token> again=s=>{var t=first.Copy();t.Seen=at(s);t.FirstSeen=at(0);t.Photo=Photo.Repeated;return t;};var said=new List<QuoteAlert>();
   for(int s=5;s<=300;s+=5){w.See(again(s));said.AddRange(w.Chain(chain(1.001,100),at(s)));}Check(said.Count==0&&w.Repeated==60,"pool parado repete e nao e alarme");Check(w.Points<=QuoteWatch.Keep,"memoria limitada");
   // The pool falls and the copy stays: now it is.
   for(int s=305;s<=340;s+=5){w.See(again(s));said.AddRange(w.Chain(chain(.7,100),at(s)));}Check(said.Count==1&&said[0].What=="Copia congelada"&&said[0].A==1&&said[0].B==.7,"copia velha com o pool longe: congelada, uma vez so");
   var fresh=quote(.7,2,345,Photo.New);var change=w.See(fresh);said=w.Chain(chain(.7,100),at(345));Check(change!=null&&change.Lasted==345&&said.Single().What=="Copia congelada: fim","e o fim fica registrado");
   // Real age: the source shows now the price that the pool had 20 seconds ago.
   w=new QuoteWatch();w.See(quote(5,1,0,Photo.New));for(int s=0;s<=40;s+=5)w.Chain(chain(1-s*.01,100),at(s));change=w.See(quote(.8,2,40,Photo.New));Check(change.RealAge==20&&change.ChainPrice==.6,"idade real pelo preco do pool: "+change.RealAge);
   Check(w.See(quote(3,3,41,Photo.New)).RealAge==null,"preco que o pool nunca teve: idade desconhecida");w=new QuoteWatch();w.See(quote(1,1,0,Photo.New));for(int s=0;s<=40;s+=5)w.Chain(chain(1,100),at(s));Check(w.See(quote(1,2,40,Photo.New)).RealAge==null,"sem movimento nao ha idade, e isso nao vira cotacao nova");
   // The source renews itself and still disagrees, and then stops answering.
   w=new QuoteWatch();said.Clear();for(int s=0;s<=90;s+=5){w.See(quote(1+s*.0001,s,s,Photo.New));said.AddRange(w.Chain(chain(.8,100),at(s)));}Check(said.Count==1&&said[0].What=="Fontes divergem"&&said[0].Seconds>=QuoteWatch.ApartSeconds,"divergencia que dura com copia nova");
   said.Clear();for(int s=95;s<=120;s+=5)said.AddRange(w.Chain(chain(1,100),at(s)));Check(said.Count(a=>a.What=="Fonte sem resposta")==1,"fonte calada");said=w.Chain(new ChainReading{Issue="x"},at(125));Check(said.Count==0,"sem leitura nada se conclui");
   w.See(quote(1,500,130,Photo.New));Check(w.Chain(chain(1,100),at(130)).Any(a=>a.What=="Fonte sem resposta: fim"),"volta da fonte");
   // A trade moves both reserves and keeps the product. A withdrawal does not.
   w=new QuoteWatch();Check(w.Chain(chain(1,100),at(0)).Count==0&&w.Chain(chain(.3,100.2),at(5)).Count==0,"queda por vendas nao e retirada");said=w.Chain(chain(.3,60),at(10));Check(said.Single().What=="Liquidez retirada"&&w.Chain(chain(.3,55),at(15)).Count==0,"retirada avisada uma vez");
   // Uncertain quotes are kept until the content changes.
   w=new QuoteWatch();w.See(quote(1,1,0,Photo.New));w.See(quote(.5,2,5,Photo.Unsure));w.See(quote(.4,3,10,Photo.Unsure));Check(w.Before.Price==.5&&w.Hint.Price==.4&&w.Content.Price==1,"duas ultimas incertas");w.See(quote(.4,4,20,Photo.New));Check(w.Hint==null&&w.Before==null,"e saem quando a fonte muda");
   // Servers of BNB Chain.
   Func<string,double,long,ChainReading> node=(block,age,stamp)=>new ChainReading{Price=1,Liquidity=1,Block=block,Age=age,Stamp=stamp,Ms=100};var a1=new SourceWatch("a",EvidenceOrigin.Chain);var b1=new SourceWatch("b",EvidenceOrigin.Chain);
   Check(a1.Reading(node("0x1",1,1000),at(0))==null&&a1.Reading(node("0x1",1,1000),at(3))==null&&a1.Reading(node("0x1",1,1000),at(6))=="No parado no mesmo bloco","bloco que nao avanca");var late=node("0x2",60,1006);late.Price=null;late.Issue="no atrasado";Check(a1.Reading(late,at(10))=="No atrasado"&&a1.Failed==1&&a1.Late==1,"bloco velho");
   b1.Reading(node("0x9",0,1041),at(12));Check(a1.BehindOf(b1)==33&&b1.BehindOf(a1)==-33,"atraso entre dois nos sem usar relogio: "+a1.BehindOf(b1));Check(a1.BehindOf(new SourceWatch("c",""))==null,"sem bloco nao ha comparacao");
   a1.Reading(new ChainReading{Avoided=true},at(20));Check(a1.Asked==4&&a1.Avoided==1&&a1.Available==75,"consulta evitada nao conta contra a fonte");for(int i=0;i<1000;i++)a1.Answer(true,at(20+i),i,i);Check(a1.Ms(1)==999&&a1.Ms(0)==700,"so as ultimas leituras");
   // What the pool would pay.
   var rules=new GuardRules();var pool=new ChainPool{Factory=ChainPool.V2};Func<double,ChainReading> deep=u=>new ChainReading{Price=1,Liquidity=2*u,Tokens=u,Paid=u,Usd=1,Age=1};
   var e=ExitEstimate.Of(pool,deep(15000),5,rules,0);Check(e.State=="Estimada"&&Math.Abs(e.Value.Value-(5*.9975*15000/(15000+5*.9975)-.06))<1e-9&&e.Impact<.05,"venda pequena em pool fundo: "+e.Value);
   e=ExitEstimate.Of(pool,deep(50),5,rules,0);Check(e.State=="Impacto acima do slippage"&&e.Impact>9,"liquidez insuficiente aparece: "+e.Impact);Check(ExitEstimate.Of(pool,deep(15000),.05,rules,0).State=="Nao paga a taxa da rede","saida que nao paga o gas");
   foreach(var x in new[]{ExitEstimate.Of(new ChainPool{V3=true},deep(1),5,rules,0),ExitEstimate.Of(new ChainPool(),deep(1),5,rules,0),ExitEstimate.Of(pool,new ChainReading{Issue="x"},5,rules,0)})Check(!x.Value.HasValue&&!x.Impact.HasValue&&x.State.StartsWith("ND"),"sem formula nao ha estimativa");
  }

  // Real falls, false ones, and who saw each. Then the same in the window, against the sale that the agent really made.
  static void Scores(FakeNet net){
   var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);Func<double,DateTime> at=s=>now.AddSeconds(s);Action<ExitScore,double,bool,bool> step=(s,t,down,alarm)=>s.Step(at(t),down?"Stop loss":null,true,alarm,down?.5:1,down?2.5:5,5,null);
   var c=new ExitScore();step(c,0,false,false);Check(!c.Open&&c.Result(ExitScore.Always)=="Inconclusivo","nada aconteceu");step(c,5,true,false);Check(c.Open&&c.Result(ExitScore.Always)=="Inconclusivo"&&c.Hits.Count==1,"uma leitura ainda nao prova");step(c,10,true,true);step(c,15,true,false);
   Check(c.Real&&c.Result(ExitScore.Always)=="Saida confirmada"&&c.Result(ExitScore.Deadline)=="Falso negativo"&&c.Hits[ExitScore.Alarm].At==at(10)&&c.Hits[ExitScore.Twice].At==at(10)&&c.Hits[ExitScore.Always].Next==2.5,"queda real");step(c,20,false,false);Check(!c.Over(at(60))&&c.Over(at(81)),"volta depois de um minuto");c.Hit(ExitScore.Engine,at(16),0,2.4,5,null,null);Check(c.Result(ExitScore.Deadline)=="O agente vendeu antes"&&c.Result(ExitScore.Engine)=="Saida confirmada","quem nao teve tempo nao errou");
   c=new ExitScore();step(c,0,true,false);step(c,5,false,false);step(c,10,false,false);Check(!c.Real&&c.Judged&&c.Result(ExitScore.Always)=="Falso positivo"&&c.Result(ExitScore.Twice)=="Espera correta"&&c.Hits[ExitScore.Always].Next==5,"um pico de uma leitura e falso para quem vende na primeira");
   c=new ExitScore();c.Step(at(0),"Stop loss",false,false,.5,2.5,5,null);Check(!c.Open&&c.Hits.Count==0,"sem segunda evidencia ninguem vende");
   string logs=NewFolder();DiagnosticsLog.Init(logs);double price=1;string bnbPool="0x16b9a82891338f9ba80e2d6970fdda79d1eb0dae";net.ResetChain();net.Reserve=1e18;string blocked=null;
   net.Extra=(to,data)=>data=="0xc45a0155"?Address("ca143ce32fe78f1f7019d7d551a6402fc5350c73"):data.StartsWith("0xe6a43905",StringComparison.Ordinal)?Address(PoolA.Substring(2)):data=="0x0902f1ac"?to==bnbPool?Words(600e21,1e21,0):blocked??Words(25000e18/Math.Sqrt(price),25000e18/600*Math.Sqrt(price),0):data.StartsWith("0x70a08231",StringComparison.Ordinal)&&to==FakeNet.Wbnb?Words(25000e18/600*Math.Sqrt(price)):null;
   var pool=new FakePool{CA=CA,Pair=PoolA,Price=1,Liquidity=50000};net.Pools.Add(pool);int old=StudyReportSeconds;StudyReportSeconds=0;PublicApi.ResetGuard();string data_=NewFolder();
   try{using(var f=Open(data_)){
    f.Prefs.ExitStudy=true;f.studyTimer.Stop();f.Hold(W);Action pass=()=>{pool.Buys++;f.Pass();f.ExitStudyTick(true);Wait(f.exitStudy);System.Threading.Thread.Sleep(40);};
    pass();pass();Check(f.guardPools.Values.Single().Factory==ChainPool.V2,"pool confirmado");
    // The chain blinks: one reading beyond the stop, and back.
    price=.5;pass();price=1;pass();pass();Check(f.books[W].Positions.Count==1&&f.scored.Values.Single().Score.Result(ExitScore.Always)=="Falso positivo","queda de uma leitura");f.scored.Values.Single().Score=new ExitScore();
    price=.5;for(int i=0;i<3;i++)pass();var s=f.scored.Values.Single().Score;Check(s.Real&&!s.Hits.ContainsKey(ExitScore.Engine)&&f.books[W].Positions.Count==1,"queda real que a fonte ainda nao mostrou");
    pool.Price=.5;pool.Liquidity=50000*Math.Sqrt(.5);pass();Check(f.books[W].Positions.Count==0,"o agente vende pela regra dele");Check(f.scored.Count==0,"caso fechado e nada fica na memoria: "+f.scored.Count);pass();Check(f.quoteWatches.Count==0&&f.guardPools.Count==0,"pool sem posicao sai do estudo");
    // Without any connection the study says nothing and the window goes on.
    price=pool.Price=1;pool.Liquidity=50000;f.Hold(W);foreach(var h in new[]{"publicnode","bnbchain","nodereal"})net.Down.Add(h);pass();Check(f.scored.Values.All(x=>!x.Score.Open)&&f.books[W].Positions.Count==1,"sem conexao com a cadeia: nada decidido");net.Down.Clear();
   }}finally{StudyReportSeconds=old;net.Down.Clear();}
   DiagnosticsLog.Flush();Func<string,string> read=name=>string.Join("",Directory.GetFiles(DiagnosticsLog.Root,name+"*.csv",SearchOption.AllDirectories).Select(x=>{using(var r=new StreamReader(new FileStream(x,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)))return r.ReadToEnd();}));
   string scores=read("estudo_politicas");foreach(var x in ExitScore.Policies)Check(scores.Contains("\""+x+"\""),"placar tem "+x);Check(scores.Contains("Saida confirmada")&&scores.Contains("O agente vendeu antes")&&scores.Contains("Estimada"),"resultado de cada politica");
   Check(read("estudo_fontes").Contains(EvidenceOrigin.Chain)&&read("estudo_custo").Contains("\"60\"")&&read("estudo_cotacoes").Contains(PoolA),"qualidade, custo e cotacoes registrados");
   // Its own limit of requests, whatever happens around.
   PublicApi.ResetGuard();var chain=PublicApi.GuardPool(CA,PoolA);int asked=net.Count("nodereal");ChainReading last=null;for(int i=0;i<PublicApi.GuardPerMinute+5;i++)last=PublicApi.GuardRead(chain);Check(last.Avoided&&!last.Ok&&net.Count("nodereal")-asked<=PublicApi.GuardPerMinute,"limite proprio por minuto");Check(PublicApi.PoolReserve(Quote(PoolA,1))!=null,"o agente continua consultando");
   PublicApi.ResetGuard();DiagnosticsLog.Close();Directory.Delete(data_,true);net.Extra=null;net.ResetChain();net.Pools.Clear();
  }
  static string Address(string hex){return "\"0x"+hex.PadLeft(64,'0')+"\"";}

  // The limit of a server belongs to the address of the computer, so a refusal caused by the study would reach the agent. The study leaves the agent what it needs, and stops first.
  static void GuardReserve(FakeNet net){
   string bnbPool="0x16b9a82891338f9ba80e2d6970fdda79d1eb0dae";net.ResetChain();net.Reserve=0;net.Extra=(to,data)=>data=="0x0902f1ac"?to==bnbPool?Words(600e21,1e21,0):Words(25000e18,25000e18/600,0):null;
   var pool=new FakePool{CA=CA,Pair=PoolA,Price=1,Liquidity=50000};net.Pools.Add(pool);PublicApi.ResetLimits();PublicApi.ResetGuard();string data_=NewFolder();var hosts=new[]{"publicnode","bnbchain","nodereal"};
   Func<string,Func<int>> since=h=>{int n=net.Count(h);return ()=>net.Count(h)-n;};
   using(var f=Open(data_)){
    // Only this test starts the study. The clock of the window could start one before the refusal, and the next would not begin while it ran.
    f.Prefs.ExitStudy=true;f.studyTimer.Stop();f.Hold(W);Action study=()=>{f.ExitStudyTick(true);if(f.exitStudy!=null)Wait(f.exitStudy);};Action monitor=()=>{pool.Buys++;f.Pass();};monitor();
    // Full work: nothing to DEX Screener, nothing to the first server of the agent, and one request a minute to the second.
    var asked=hosts.ToDictionary(h=>h,h=>since(h));var dex=since("dexscreener");for(int i=0;i<24;i++)study();
    Check(dex()==0&&asked["publicnode"]()==0&&asked["bnbchain"]()<=2&&asked["nodereal"]()>=24,"consultas do estudo: "+dex()+" / "+asked["publicnode"]()+" / "+asked["bnbchain"]()+" / "+asked["nodereal"]());
    // The server refuses the study: it stops with one refused request, on every server, and the agent still proves an empty pool with two servers.
    string refusal=net.RefusalText;foreach(bool inside in new[]{false,true}){
     PublicApi.ResetLimits();PublicApi.ResetGuard();if(inside){net.RefusalCode=-32005;net.RefusalText="limit exceeded";net.RefuseHost="nodereal";}else net.Limited.Add("nodereal");
     study();Check(PublicApi.GuardRefused,"recusa reconhecida, dentro da resposta: "+inside);asked=hosts.ToDictionary(h=>h,h=>since(h));for(int i=0;i<5;i++)study();Check(hosts.All(h=>asked[h]()==0),"depois da recusa o estudo se cala em todos os nos");
     var proof=PublicApi.PoolReserve(Quote(PoolA,1));Check(proof.Empty==true&&asked["nodereal"]()==0,"o agente prova o pool vazio com os dois nos dele: "+proof.Issue);
     dex=since("dexscreener");monitor();Check(dex()>0&&f.trackedQuotes.Count>0&&f.monitorFailures==0,"e o monitor segue igual");net.Limited.Clear();net.ResetChain();net.Reserve=0;net.RefuseHost=null;net.RefusalText=refusal;
    }
    // The agent was refused: the spare servers are all for it.
    PublicApi.ResetLimits();PublicApi.ResetGuard();net.Limited.Add("publicnode");Check(PublicApi.PoolReserve(Quote(PoolA,1)).Empty==true,"o agente passa para os outros dois nos");asked=hosts.ToDictionary(h=>h,h=>since(h));study();Check(hosts.All(h=>asked[h]()==0),"o estudo espera o agente");net.Limited.Clear();
    // While the agent confirms on chain, the study does not begin.
    PublicApi.ResetLimits();asked=hosts.ToDictionary(h=>h,h=>since(h));f.confirming=true;study();Check(hosts.All(h=>asked[h]()==0),"a confirmacao do agente vai primeiro");f.confirming=false;study();Check(asked["nodereal"]()>0,"e depois o estudo volta");
    // A server that only fails is left alone.
    PublicApi.ResetGuard();net.Down.Add("nodereal");var chain=new ChainPool{Address=CA,Pair=PoolA,Quote=FakeNet.Wbnb,TokenUnit=1e18,QuoteUnit=1e18,Bnb=true};for(int i=0;i<PublicApi.GuardFailures;i++){var r=PublicApi.GuardRead(chain);Check(!r.Avoided&&!r.Ok,"falha comum: "+r.Issue);}var rest=PublicApi.GuardRead(chain);Check(rest.Avoided&&!PublicApi.GuardRefused,"tres falhas seguidas dao um minuto de descanso ao no: "+rest.Issue);net.Down.Clear();
   }Directory.Delete(data_,true);PublicApi.ResetLimits();PublicApi.ResetGuard();net.Extra=null;net.ResetChain();net.Pools.Clear();
  }

  // The same random market, with crashes, withdrawals and outages, for the window with the study off and on. Every sale must be the same, in the same pass.
  static void SameDecisions(FakeNet net){
   string bnbPool="0x16b9a82891338f9ba80e2d6970fdda79d1eb0dae";double chain=1;net.ResetChain();net.Reserve=1e18;net.Extra=(to,data)=>data=="0x0902f1ac"?to==bnbPool?Words(600e21,1e21,0):Words(25000e18/Math.Sqrt(chain),25000e18/600*Math.Sqrt(chain),0):data.StartsWith("0x70a08231",StringComparison.Ordinal)&&to==FakeNet.Wbnb?Words(25000e18/600*Math.Sqrt(chain)):null;
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);int sales=0,reads=0,passes=0;double screen=0;
   for(int seed=1;seed<=6;seed++){var logs=new List<string>();
    foreach(bool on in new[]{false,true}){
     var dice=new Random(seed);var text=new StringBuilder();chain=pool.Price=1;pool.Liquidity=50000;pool.Buys=100;PublicApi.ResetLimits();PublicApi.ResetGuard();string data=NewFolder();
     using(var f=Open(data)){f.Prefs.ExitStudy=on;f.Hold(W);
      for(int i=0;i<25;i++){
       double x=dice.NextDouble();chain=Math.Max(.05,chain*(x<.06?.6:x<.12?1.5:1+(dice.NextDouble()-.5)*.08));if(dice.NextDouble()<.8){pool.Price=chain;pool.Liquidity=50000*Math.Sqrt(chain)*(x>.97?.1:1);pool.Buys++;}
       if(dice.NextDouble()<.08)net.Down.Add("api.dexscreener.com");if(dice.NextDouble()<.1)net.Down.Add("nodereal");if(f.books[W].Positions.Count==0&&!net.Down.Contains("api.dexscreener.com"))f.Hold(W);
       f.Pass();if(on){f.ExitStudyTick(true);if(f.exitStudy!=null)Wait(f.exitStudy);}net.Down.Clear();System.Threading.Thread.Sleep(16);
       text.Append(i).Append(' ').Append(f.books[W].Cash.ToString("R",CultureInfo.InvariantCulture)).Append(' ').Append(f.books[W].Positions.Count).Append(' ').Append(string.Join(";",f.books[W].History.Select(h=>h.Side+h.Amount.ToString("R",CultureInfo.InvariantCulture)+h.Thesis))).Append('\n');}
      if(on){reads+=f.GuardReads;passes+=25;screen+=f.guardClock.Elapsed.TotalMilliseconds;}else sales+=f.books[W].History.Count(h=>h.Side=="Venda virtual");
     }Directory.Delete(data,true);logs.Add(text.ToString());
    }Check(logs[0]==logs[1],"mesmas decisoes, passada por passada, semente "+seed);}
   Check(sales>=6&&reads>100,"houve vendas e o estudo leu a cadeia: "+sales+" / "+reads);Console.WriteLine("  "+sales+" vendas iguais, "+reads+" leituras em "+passes+" passadas, "+(screen/passes).ToString("0.00",CultureInfo.InvariantCulture)+" ms da interface por passada");
   net.Extra=null;net.ResetChain();net.Pools.Clear();
  }

  static void PoolFactory(FakeNet net){
   const string v2="ca143ce32fe78f1f7019d7d551a6402fc5350c73",v3="0bfbcf9fa4f9c56b0f40a671ad40e0805a091865";string maker=v2,official=PoolA.Substring(2),asked=null;bool three=false;net.ResetChain();net.Reserve=1e18;net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   net.Extra=(to,data)=>data=="0xc45a0155"?maker==null?"\"0x\"":Address(maker):data=="0xddca3f43"&&three?Words(2500):data.StartsWith("0xe6a43905",StringComparison.Ordinal)||data.StartsWith("0x1698ee82",StringComparison.Ordinal)?(asked=to+data)==null?null:Address(official):data=="0x0902f1ac"?three?"\"0x\"":Words(1e24,20e18,0):data=="0x3850c7bd"&&three?Words(1e27,0):null;
   PublicApi.ResetLimits();PublicApi.ResetGuard();var p=PublicApi.GuardPool(CA,PoolA);Check(p.Issue==null&&p.Factory==ChainPool.V2&&asked=="0x"+v2+"0xe6a43905"+CA.Substring(2).PadLeft(64,'0').ToLowerInvariant()+FakeNet.Wbnb.Substring(2).PadLeft(64,'0'),"a propria fabrica confirma o pool: "+asked);
   official=new string('0',40);Check(PublicApi.GuardPool(CA,PoolA).Issue.Contains("nao reconhece"),"pool que imita outro e recusado");official=PoolB.Substring(2);Check(PublicApi.GuardPool(CA,PoolA).Issue!=null,"a fabrica aponta outro pool");official=PoolA.Substring(2);
   maker=new string('9',40);p=PublicApi.GuardPool(CA,PoolA);Check(p.Issue==null&&p.Factory==null&&p.Note=="fabrica desconhecida","fabrica desconhecida nao confirma nem recusa");maker=null;p=PublicApi.GuardPool(CA,PoolA);Check(p.Factory==null&&p.Note=="fabrica ND","sem fabrica");maker=v3;Check(PublicApi.GuardPool(CA,PoolA).Factory==null,"fabrica de outro tipo de pool nao vale");
   three=true;p=PublicApi.GuardPool(CA,PoolA);Check(p.V3&&p.Factory==ChainPool.V3Name&&asked.EndsWith("9c4"),"V3 confere tambem a taxa: "+p.Issue+p.Note);
   Check(PublicApi.GuardPool("0x"+new string('8',40),PoolA).Issue!=null,"pool de outros tokens");net.Extra=null;net.ResetChain();net.Pools.Clear();
  }

  // With every allowed connection busy, the monitor waits in the queue. The program allows eight (PublicApi.Connections); two, the .NET default, show it here.
  static void GuardConnections(FakeNet net){
   net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});PublicApi.ResetLimits();PublicApi.ResetGuard();PublicApi.FetchQuoteBatch(new[]{CA});var point=ServicePointManager.FindServicePoint(PublicApi.Route(new Uri("https://api.dexscreener.com/")));int limit=point.ConnectionLimit;
   // Every request has a thread of its own, here and in the local server. In the common pool, with few threads, the wait could be for a thread and not for a connection.
   Func<Action,Task> alone=x=>Task.Factory.StartNew(x,System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
   try{point.ConnectionLimit=2;net.SlowPath="/search";net.SlowMs=1500;var slow=Enumerable.Range(0,2).Select(i=>alone(()=>{using(var w=new WebClient())w.DownloadString(PublicApi.Route(new Uri("https://api.dexscreener.com/latest/dex/search?q="+i)));})).ToArray();System.Threading.Thread.Sleep(300);
    var clock=System.Diagnostics.Stopwatch.StartNew();Token read=null;var own=alone(()=>read=PublicApi.GuardExact(CA,PoolA,Dex));Wait(own);double mine=clock.Elapsed.TotalMilliseconds;Check(read!=null&&mine<900,"a leitura prioritaria nao entra na fila: "+mine);
    int rows=0;var shared=alone(()=>rows=PublicApi.FetchQuoteBatch(new[]{CA}).Rows.Count);Wait(shared);double queue=clock.Elapsed.TotalMilliseconds;Wait(Task.WhenAll(slow));Console.WriteLine("  leitura propria "+mine.ToString("0")+" ms, monitor na fila comum "+queue.ToString("0")+" ms");Check(rows==1&&queue>=900,"hipotese confirmada: com duas conexoes ocupadas o monitor espera: "+queue);
   }finally{point.ConnectionLimit=limit;net.SlowPath=null;net.Pools.Clear();}
  }
 }
 // Only the laboratory asks for the exact pool in DEX Screener. The program has no request of the study to that source.
 public static partial class PublicApi {
  // The exact pool by its own address in DEX Screener. When the answer is a copy without age, the same address is asked once more to know it.
  public static Token GuardExact(string ca,string pair,string dex){
   if(!IsAddress(ca)||!IsAddress(pair)||string.IsNullOrEmpty(dex))return null;string url="https://api.dexscreener.com/latest/dex/pairs/bsc/"+pair;Token t=null;
   for(int i=0;i<2;i++){
    var rows=Guarded(url,w=>{w.Headers[HttpRequestHeader.UserAgent]="BNB-Intelligence-Research/1.0";var asked=DateTime.UtcNow;string raw=w.DownloadString(url);answerRoute=url;answerAsked=asked;answerAge=HeaderAge(w);return A(V(Serializer().DeserializeObject(raw),"pairs")).Select(x=>ParseRow(x,true)).Where(x=>x!=null).ToArray();});
    var row=rows.FirstOrDefault(x=>string.Equals(ca,x.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(pair,dex,x));if(row!=null)t=row;if(row==null||row.CacheAge.HasValue)break;
   }
   return t;
  }
 }
}
