using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // A measured value with its interval. N counts different contracts: the same token bought by three wallets is one observation, not three.
 public struct Estimate {public double? Value,Low,High,Error;public int N;}
 public static class Sampling {
  // Quantile of Student's t, by the expansion around the normal. Under 3 contracts there is no interval.
  public static double T(int freedom,int confidence){double z=confidence>=99?2.5758:1.96,v=Math.Max(1,freedom),z3=z*z*z,z5=z3*z*z;return z+(z3+z)/(4*v)+(5*z5+16*z3+3*z)/(96*v*v)+(3*z5*z*z+19*z5+17*z3-15*z)/(384*v*v*v);}
  public static Estimate Mean(IEnumerable<KeyValuePair<string,double>> values,int confidence){return Ratio(values.Select(v=>Tuple.Create(v.Key,v.Value,1.0)),confidence);}
  // Sum of the first number over the sum of the second, with the error of a ratio measured between contracts. No draw is used, so the same data always gives the same answer.
  public static Estimate Ratio(IEnumerable<Tuple<string,double,double>> rows,int confidence){
   var g=rows.GroupBy(r=>r.Item1??"",StringComparer.OrdinalIgnoreCase).Select(x=>new[]{x.Sum(r=>r.Item2),x.Sum(r=>r.Item3)}).ToArray();var e=new Estimate{N=g.Length};double top=g.Sum(x=>x[0]),bottom=g.Sum(x=>x[1]);if(g.Length==0||!(bottom>0))return e;
   double r0=top/bottom;e.Value=r0;if(g.Length<3)return e;double s=g.Sum(x=>(x[0]-r0*x[1])*(x[0]-r0*x[1]))*g.Length/(g.Length-1);e.Error=Math.Sqrt(s)/bottom;double t=T(g.Length-1,confidence);e.Low=r0-t*e.Error;e.High=r0+t*e.Error;return e;
  }
  // now less before. The smaller sample sets the freedom, which makes the interval wider, never narrower.
  public static Estimate Difference(Estimate now,Estimate before,int confidence){
   var d=new Estimate{N=Math.Min(now.N,before.N),Value=now.Value-before.Value};if(!now.Error.HasValue||!before.Error.HasValue)return d;d.Error=Math.Sqrt(now.Error.Value*now.Error.Value+before.Error.Value*before.Error.Value);double t=T(d.N-1,confidence);d.Low=d.Value-t*d.Error;d.High=d.Value+t*d.Error;return d;
  }
 }

 // What the history of the operations does not carry and the record of the position does. Unknown stays null.
 public sealed class EvoExtra {public double? Slip,Impact,BestNet,EntryLiquidity,LowLiquidity,ExitLiquidity,BuyTax,SellTax,ExitGross,SourceGap,Gas,Fee,SlipPct;}
 // One simulated position rebuilt from its purchases and sales, each with the version that made it.
 public sealed class EvoItem {
  public string Key,Wallet,Address,Symbol,Strategy,Profile;public DateTime Opened,Closed;public double Bought,Sold,Realized;public double? Net,Costs,EntryDelayMs,Unrealized;public int Buys,Sells;
  public RunContext First,Last;public bool NoEntry,Open,Lost;public double? ExitAge;public EvoExtra Extra=new EvoExtra();public readonly List<OperationFact> Sales=new List<OperationFact>();public bool CostKnown=true;
  public bool Done{get{return Net.HasValue&&!NoEntry&&Bought>0;}}
  public double Percent{get{return Net.Value/Bought*100;}}
  public double Minutes{get{return Math.Max(0,(Closed-Opened).TotalMinutes);}}
  public string Contract{get{return string.IsNullOrEmpty(Address)?Symbol??Key:Address;}}
 }

 public enum EvoKind {Build,Engine,Strategy,Cohort}
 public enum EvoVerdict {Better,Worse,Unclear,Few,Incompatible,Descriptive}
 public sealed class EvoRow {public string Key,Name,Now,Before,Difference,Why;public EvoVerdict Verdict;public int NowN,BeforeN;}

 // All the positions of one build, engine, strategy or cohort, in one wallet.
 public sealed class EvoGroup {
  public EvoKind Kind;public string Name,Wallet;public List<EvoItem> Items=new List<EvoItem>();
  // Unknown = positions without recorded parameters. Plain = parameters without the name of the engine, null when some text is not known.
  public int Crossed,Open,Lost,NoEntry;public double Realized;public double? Unrealized,Exposure;public Watched Watch;public int Unknown;public string[] Plain;public DateTime From=DateTime.MaxValue,To=DateTime.MinValue;public string[] Engines=new string[0],Configs=new string[0];
  public int Refused,RefusedSettled,RefusedLost,RefusedUnknown;public Estimate Market,Around; // Market = refusals proven to be of these conditions. Around = every refusal of the period, a reference of the market that belongs to no group
  public EvoItem[] Closed=new EvoItem[0];
  public int Contracts{get{return Closed.Select(i=>i.Contract).Distinct(StringComparer.OrdinalIgnoreCase).Count();}}
  // Share of the finished positions of this version whose result can be used.
  public double? Coverage{get{int all=Closed.Length+Lost+NoEntry;return all==0?(double?)null:100.0*Closed.Length/all;}}
  public double? UpHours{get{return Watch==null?(double?)null:Watch.UpHours;}}
  public int Days{get{return Watched.TradeDays(Closed);}} // days with trades, not the calendar between them
  public double? Fall{get{if(Closed.Length==0)return null;double sum=0,top=0,fall=0;foreach(var i in Closed.OrderBy(i=>i.Closed)){sum+=i.Net.Value;top=Math.Max(top,sum);fall=Math.Max(fall,top-sum);}return fall;}}
  public double Net{get{return Closed.Sum(i=>i.Net.Value);}}
  public double Amount{get{var a=Closed.Select(i=>i.Bought).OrderBy(v=>v).ToArray();return a.Length==0?0:a[a.Length/2];}}
 }

 public sealed class EvoComparison {
  public EvoGroup Now,Before;public EvoVerdict Verdict;public string Why;public List<EvoRow> Rows=new List<EvoRow>();public List<string> Blocks=new List<string>(),Confounders=new List<string>(),Notes=new List<string>();
  public IEnumerable<EvoRow> Of(EvoVerdict v){return Rows.Where(r=>r.Verdict==v);}
 }

 // Comparison between versions. It reads finished records and changes nothing. Shadow studies and laboratories never enter as operations.
 // The limits were written before any comparison was seen: 20 contracts, 72 hours watched and trades in 3 days on each side, 95% for the main measure and 99% for the others, because they are many.
 public static class Evolution {
  public const int Enough=20,MinDays=3;public const double MixGap=30,TimesGap=2,AmountGap=.1,BusyDay=50,SameHours=50;
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  public static string Label(EvoVerdict v){switch(v){case EvoVerdict.Better:return "Melhorou";case EvoVerdict.Worse:return "Piorou";case EvoVerdict.Unclear:return "Sem diferença conclusiva";case EvoVerdict.Few:return "Dados insuficientes";case EvoVerdict.Incompatible:return "Comparação incompatível";default:return "Só descritivo";}}
  public static string Label(EvoKind k){return k==EvoKind.Build?"Build":k==EvoKind.Engine?"Motor":k==EvoKind.Strategy?"Estratégia":"Coorte";}

  // live = open positions of the wallets now, by wallet|position number or wallet|contract, with the value they would return today (null = no price).
  public static List<EvoItem> Items(IEnumerable<OperationFact> facts,Dictionary<string,double?> live,Func<OperationFact,EvoExtra> extra){
   var all=new List<EvoItem>();var open=new Dictionary<string,EvoItem>(StringComparer.OrdinalIgnoreCase);var seen=new HashSet<string>(StringComparer.Ordinal);
   foreach(var f in facts.Where(f=>f!=null&&f.At!=DateTime.MinValue).OrderBy(f=>f.At).ThenByDescending(f=>f.Buy)){
    if(!string.IsNullOrEmpty(f.Id)&&!seen.Add(f.Id))continue;string key=f.Wallet+"|"+(!string.IsNullOrEmpty(f.PositionId)?f.PositionId:string.IsNullOrEmpty(f.Address)?"ticker:"+f.Symbol:f.Address);EvoItem i;open.TryGetValue(key,out i);
    if(i==null){i=new EvoItem{Key=key,Wallet=f.Wallet,Address=f.Address,Symbol=f.Symbol,Strategy=f.Strategy,Profile=f.Profile,Opened=f.At,First=f.Run??new RunContext(),NoEntry=!f.Buy};all.Add(i);open[key]=i;}
    i.Last=f.Run??new RunContext();if(f.Costs.HasValue)i.Costs=(i.Costs??0)+f.Costs;else i.CostKnown=false;
    if(f.Buy){i.Buys++;i.Bought+=f.Amount;if(f.DelayMs.HasValue)i.EntryDelayMs=f.DelayMs;continue;}
    i.Sells++;i.Sold+=f.Amount;i.Sales.Add(f);i.Realized+=f.Pnl??0;i.Closed=f.At;i.ExitAge=f.QuoteAgeMs;if(!f.Final)continue;i.Net=f.PositionPnl;var x=extra==null?null:extra(f);if(x!=null)i.Extra=x;open.Remove(key);
   }
   // What has no final sale is open only when the wallet still holds it. Otherwise the end was not recorded and the result is unknown.
   foreach(var x in open){double? value;if(live!=null&&live.TryGetValue(x.Key,out value)){x.Value.Open=true;x.Value.Unrealized=value+x.Value.Sold-x.Value.Bought-x.Value.Realized;}else x.Value.Lost=true;}
   foreach(var i in all)if(!i.CostKnown)i.Costs=null;return all;
  }
  static string KeyOf(RunContext r,EvoKind k){return k==EvoKind.Build?r.Build:k==EvoKind.Engine?r.Engine:string.IsNullOrEmpty(r.Cohort)?r.Engine+(string.IsNullOrEmpty(r.Config)?"":", parâmetros "+r.Config):r.Cohort;}
  internal static string NameOf(RunContext r,EvoKind k){return KeyOf(r,k);}
  // watch = the time really watched in that version, null when nothing was recorded. A position that began in one version and ended in another belongs to neither: it is counted apart.
  public static List<EvoGroup> Groups(IEnumerable<EvoItem> items,EvoKind kind,string wallet,Func<EvoKind,string,Watched> watch){
   var mine=items.Where(i=>i.Wallet==wallet).ToArray();var groups=new Dictionary<string,EvoGroup>(StringComparer.Ordinal);
   Func<string,EvoGroup> get=name=>{EvoGroup g;if(string.IsNullOrEmpty(name))name="Não registrada";if(!groups.TryGetValue(name,out g))groups[name]=g=new EvoGroup{Kind=kind,Name=name,Wallet=wallet};return g;};
   // Strategies are compared inside the newest engine only: another engine is another experiment.
   if(kind==EvoKind.Strategy&&mine.Length>0){string engine=mine.OrderBy(i=>i.Opened).Last().Last.Engine;mine=mine.Where(i=>i.First.Engine==engine&&i.Last.Engine==engine).ToArray();}
   foreach(var i in mine){
    string a=kind==EvoKind.Strategy?i.Strategy??"Manual":KeyOf(i.First,kind),b=kind==EvoKind.Strategy?a:KeyOf(i.Last,kind);var g=get(a);
    // The money of each sale belongs to the version that sold, also when the position crossed an update.
    foreach(var s in i.Sales)if(s.Pnl.HasValue)get(kind==EvoKind.Strategy?a:KeyOf(s.Run??new RunContext(),kind)).Realized+=s.Pnl.Value;
    if(i.Open){g.Open++;g.Unrealized=g.Open==1?i.Unrealized:g.Unrealized+i.Unrealized;Stretch(g,i.Opened,i.Opened);continue;}
    if(i.Lost){g.Lost++;continue;}if(a!=b){g.Crossed++;get(b).Crossed++;continue;}if(!i.Done){g.NoEntry++;continue;}g.Items.Add(i);Stretch(g,i.Opened,i.Closed);
   }
   foreach(var g in groups.Values){
    g.Closed=g.Items.OrderBy(i=>i.Closed).ToArray();g.Engines=g.Closed.Select(i=>i.First.Engine??"").Distinct().ToArray();g.Configs=g.Closed.Select(i=>i.First.Config??"").Where(c=>c!="").Distinct().ToArray();g.Unknown=g.Closed.Count(i=>string.IsNullOrEmpty(i.First.Config));g.Watch=watch==null?null:kind!=EvoKind.Strategy?watch(kind,g.Name):g.Engines.Length==1?watch(EvoKind.Engine,g.Engines[0]):null;
    if(g.UpHours>0)g.Exposure=g.Closed.Sum(i=>i.Bought*i.Minutes)/60/g.UpHours;
   }
   return groups.Values.OrderBy(g=>g.From==DateTime.MaxValue?DateTime.MinValue:g.From).ThenBy(g=>g.Name,StringComparer.Ordinal).ToList();
  }
  // The hours of a refusal do not say whose it was: sets of parameters may alternate and strategies run side by side. Only what was written at the refusal counts.
  // Three answers: true = of this group, false = of another, null = not known.
  internal static bool? Belongs(RejectionRecord x,EvoGroup g,bool anyWallet){
   if(g.Kind!=EvoKind.Strategy){
    // Without this record the build may be the one that finished the study, and a cohort can only be compared with another written by the same source.
    if(x.By==null&&g.Kind!=EvoKind.Engine||g.Kind==EvoKind.Cohort&&g.Closed.Length>0&&string.IsNullOrEmpty(g.Closed[0].First.Cohort)!=string.IsNullOrEmpty(x.Cohort))return null;
    string key=g.Kind==EvoKind.Build?x.Build:g.Kind==EvoKind.Engine?x.Engine:string.IsNullOrEmpty(x.Cohort)&&string.IsNullOrEmpty(x.Config)?null:KeyOf(new RunContext{Engine=x.Engine??"",Config=x.Config??"",Cohort=x.Cohort??""},EvoKind.Cohort);
    if(string.IsNullOrEmpty(key))return null;if(key!=g.Name)return false;if(anyWallet)return true;
   }
   else if(g.Engines.Length>0&&!string.IsNullOrEmpty(x.Engine)&&!g.Engines.Contains(x.Engine))return false;
   if(x.By==null)return null;string setup;if(!x.By.TryGetValue(g.Wallet,out setup))return false;if(setup==null)return null;if(g.Kind!=EvoKind.Strategy)return true;return string.IsNullOrEmpty(setup)||g.Engines.Length==0?(bool?)null:setup==g.Name;
  }
  // One vote for each pool. The variation in two hours uses complete studies only, so that the two sides are measured alike.
  public static void Refusals(IEnumerable<EvoGroup> groups,IEnumerable<RejectionRecord> records){
   var all=records.Where(x=>x.Rules==Rejections.Version).ToArray();Func<IEnumerable<RejectionRecord>,RejectionRecord[]> pools=x=>RejectionSummary.Of(x,0,0).Pools;
   Func<IEnumerable<RejectionRecord>,Estimate> move=x=>Sampling.Mean(pools(x).Where(r=>!r.Light&&r.Raw120.HasValue).Select(r=>new KeyValuePair<string,double>(r.CA,Math.Min(200,r.Raw120.Value))),95);
   foreach(var g in groups){
    var mine=pools(all.Where(x=>Belongs(x,g,false)==true));g.Refused=mine.Length;g.RefusedLost=mine.Count(x=>x.Value==RejectionKind.Hypothetical||x.Value==RejectionKind.Executable);g.RefusedSettled=g.RefusedLost+mine.Count(x=>x.Value==RejectionKind.Correct||x.Value==RejectionKind.Probable||x.Value==RejectionKind.Security);
    var near=all.Where(x=>x.Started.ToUniversalTime()>=g.From&&x.Started.ToUniversalTime()<=g.To).ToArray();g.RefusedUnknown=pools(near.Where(x=>!Belongs(x,g,false).HasValue)).Length;g.Around=move(near);
    // The condition of the market is the same for every wallet. A strategy has none of its own: another one saw the same market at the same time.
    g.Market=g.Kind==EvoKind.Strategy?new Estimate():move(all.Where(x=>Belongs(x,g,true)==true));
   }
  }
  static void Stretch(EvoGroup g,DateTime a,DateTime b){if(a<g.From)g.From=a;if(b>g.To)g.To=b;}

  sealed class Measure {
   public string Key,Name,About;public int Good;public Func<double?,string> Text;public Func<EvoItem,double?> Top,Bottom; // Bottom null = one per position
   public Estimate Of(EvoItem[] items,int confidence){return Sampling.Ratio(items.Select(i=>{double? a=Top(i),b=Bottom==null?1:Bottom(i);return a.HasValue&&b.HasValue?Tuple.Create(i.Contract,a.Value,b.Value):null;}).Where(x=>x!=null),confidence);}
  }
  static string Two(double? v,string unit){return v.HasValue?v.Value.ToString("0.##",Inv)+unit:Fmt.None;}
  static readonly Measure[] Measures={
   new Measure{Key="retorno",Name="Retorno líquido sobre o valor investido",Good=1,Text=v=>Fmt.Change(v),Top=i=>i.Net*100,Bottom=i=>i.Bought,About="Soma dos resultados dividida pela soma dos valores investidos. Não é a soma dos percentuais nem o retorno da carteira."},
   new Measure{Key="expectativa",Name="Expectativa por operação",Good=1,Text=v=>Fmt.Signed(v),Top=i=>i.Net,About="Resultado líquido médio de cada posição encerrada."},
   new Measure{Key="acerto",Name="Taxa de acerto",Good=1,Text=v=>Fmt.Pct(v),Top=i=>i.Net>0?100:0,About="Posições encerradas com ganho líquido."},
   new Measure{Key="fator",Name="Profit factor",Good=1,Text=v=>Two(v,""),Top=i=>Math.Max(0,i.Net.Value),Bottom=i=>Math.Max(0,-i.Net.Value),About="Soma dos ganhos dividida pela soma das perdas. Sem perdas, não existe."},
   new Measure{Key="ganho",Name="Ganho médio",Good=1,Text=v=>Fmt.Signed(v),Top=i=>i.Net>0?i.Net:null,About="Média das posições com ganho."},
   new Measure{Key="perda",Name="Perda média",Good=1,Text=v=>Fmt.Signed(v),Top=i=>i.Net<0?i.Net:null,About="Média das posições com perda. Mais perto de zero é melhor."},
   new Measure{Key="custos",Name="Custos sobre o valor investido",Good=-1,Text=v=>Fmt.Pct(v,2),Top=i=>i.Costs*100,Bottom=i=>i.Bought,About="Gas, taxa, imposto, desvio e impacto, já descontados do resultado."},
   new Measure{Key="slippage",Name="Desvio de preço e impacto",Good=-1,Text=v=>Fmt.Pct(v,2),Top=i=>(i.Extra.Slip+i.Extra.Impact)*100,Bottom=i=>i.Bought,About="Parte dos custos que vem da execução simulada."},
   new Measure{Key="espera",Name="Espera entre decisão e compra",Good=-1,Text=v=>Two(v," s"),Top=i=>i.EntryDelayMs/1000,About="Tempo na fila simulada."},
   new Measure{Key="cotacao",Name="Idade da cotação na venda",Good=-1,Text=v=>Two(v," s"),Top=i=>i.ExitAge/1000,About="Tempo desde o recebimento da cotação usada. A fonte pode ter repetido um preço mais antigo."},
   new Measure{Key="fontes",Name="Diferença entre fontes na venda",Good=-1,Text=v=>Fmt.Pct(v,2),Top=i=>i.Extra.SourceGap.HasValue?(double?)Math.Abs(i.Extra.SourceGap.Value):null,About="Divergência entre as duas cotações, quando havia duas."},
   new Measure{Key="falsos",Name="Falsos positivos",Good=-1,Text=v=>Fmt.Pct(v),Top=i=>i.Extra.BestNet.HasValue?(double?)(i.Net<0&&i.Extra.BestNet<=0?100:0):null,About="Compras encerradas com perda que nunca ficaram no lucro líquido em nenhuma leitura."},
   new Measure{Key="tempo",Name="Tempo médio de posição",Good=0,Text=v=>Fmt.Span(TimeSpan.FromMinutes(v??0)),Top=i=>i.Minutes,About="Mais curto ou mais longo não é melhor por si só."}};

  public static EvoComparison Compare(EvoGroup now,EvoGroup before){
   var c=new EvoComparison{Now=now,Before=before};if(before==null){c.Verdict=EvoVerdict.Few;c.Why="Não há versão anterior com operações nesta carteira.";Describe(c);return c;}
   var a=now.Closed;var b=before.Closed;
   // 1. Different experiments are not compared at all.
   if(a.Length>0&&b.Length>0){
    double big=Math.Max(now.Amount,before.Amount);if(big>0&&Math.Abs(now.Amount-before.Amount)/big>AmountGap)c.Blocks.Add("o valor por entrada é diferente ("+Fmt.Money(before.Amount)+" e "+Fmt.Money(now.Amount)+")");
    if(now.Kind==EvoKind.Build&&!now.Engines.Intersect(before.Engines).Any())c.Blocks.Add("as builds usam motores diferentes; veja a comparação por motor");
    // An engine changes its name inside the identity of the parameters, so between engines they cannot be matched.
    if(now.Kind!=EvoKind.Cohort&&now.Kind!=EvoKind.Engine&&now.Configs.Length>0&&before.Configs.Length>0&&!now.Configs.Intersect(before.Configs).Any())c.Blocks.Add("os parâmetros do agente são diferentes");
    if(now.Kind==EvoKind.Engine&&now.Plain!=null&&before.Plain!=null&&!now.Plain.Intersect(before.Plain).Any())c.Blocks.Add("os motores rodaram com parâmetros diferentes");
    if(now.Kind!=EvoKind.Strategy&&!a.Select(i=>i.Strategy??"Manual").Intersect(b.Select(i=>i.Strategy??"Manual")).Any())c.Blocks.Add("as estratégias usadas são diferentes");
   }
   // 2. Differences that could explain a result by themselves. They do not forbid the reading, they forbid the conclusion.
   if(a.Length>0&&b.Length>0){
    if(now.Kind!=EvoKind.Strategy)foreach(var s in a.Concat(b).Select(i=>i.Strategy??"Manual").Distinct()){double x=100.0*a.Count(i=>(i.Strategy??"Manual")==s)/a.Length,y=100.0*b.Count(i=>(i.Strategy??"Manual")==s)/b.Length;if(Math.Abs(x-y)>MixGap){c.Confounders.Add("a parte da estratégia "+Names.Label(s)+" foi de "+Fmt.Pct(y,0)+" para "+Fmt.Pct(x,0));break;}}
    if(now.Exposure>0&&before.Exposure>0&&Math.Max(now.Exposure.Value,before.Exposure.Value)/Math.Min(now.Exposure.Value,before.Exposure.Value)>TimesGap)c.Confounders.Add("a exposição média foi de "+Fmt.Money(before.Exposure)+" para "+Fmt.Money(now.Exposure));
    bool apart=now.From>=before.To||before.From>=now.To,own=now.Market.Value.HasValue&&before.Market.Value.HasValue;var x0=own?before.Market:before.Around;var x1=own?now.Market:now.Around;var m=Sampling.Difference(x1,x0,95);
    // The reference of the period only tells two separate periods apart. When they overlap it holds the same refusals on both sides.
    if((own||apart)&&(m.Low>0||m.High<0))c.Confounders.Add("o mercado estava diferente: "+(own?"os tokens rejeitados em cada lado":"os tokens rejeitados em cada período, sem atribuição a um dos lados,")+" variaram "+Fmt.Change(x0.Value)+" antes e "+Fmt.Change(x1.Value)+" agora em 2 horas");
    if(apart)c.Notes.Add("Os períodos não se sobrepõem. A diferença pode vir do mercado e não da versão.");
    if(!own)c.Notes.Add(now.Kind==EvoKind.Strategy?"O mercado não é medido por estratégia. A variação dos rejeitados no período é só uma referência geral.":"Sem medida das condições de mercado comprovadamente de cada lado. A variação dos rejeitados no período é só uma referência geral.");
    if(now.Unknown>0||before.Unknown>0||now.Kind==EvoKind.Engine&&(now.Plain==null||before.Plain==null))c.Confounders.Add("os parâmetros de parte das posições não foram registrados");if(now.Configs.Length>1||before.Configs.Length>1)c.Confounders.Add("um dos lados reúne mais de um conjunto de parâmetros");
    if(now.Coverage<90||before.Coverage<90)c.Confounders.Add("faltam resultados em mais de 10% das posições de um dos lados");
   }
   if(a.Length>0&&b.Length>0&&now.Watch!=null&&before.Watch!=null){
    var low=new[]{before,now}.FirstOrDefault(g=>g.Watch.Health<Watched.Healthy);if(low!=null)c.Confounders.Add("em "+low.Name+" os serviços funcionaram em só "+Fmt.Pct(low.Watch.Health,0)+" do tempo aberto");
    double same=Watched.Overlap(now.Watch,before.Watch);if(now.Kind!=EvoKind.Strategy&&same<SameHours)c.Confounders.Add("as versões foram observadas em horários do dia diferentes, com "+Fmt.Pct(same,0)+" em comum");
    var busy=new[]{before,now}.FirstOrDefault(g=>Watched.BusiestDay(g.Closed)>BusyDay);if(busy!=null)c.Confounders.Add("mais da metade dos contratos de "+busy.Name+" veio de um único dia");
    if(now.Watch.Interruptions+before.Watch.Interruptions>0)c.Notes.Add("Interrupções na observação: "+before.Watch.Interruptions+" antes e "+now.Watch.Interruptions+" agora.");
   }
   var lacks=new List<string>();foreach(var g in new[]{before,now}){if(g.Contracts<Enough)lacks.Add(g.Name+" tem "+g.Contracts+" contratos");if(g.Watch==null)lacks.Add("o tempo observado de "+g.Name+" não foi registrado");else if(g.Watch.ValidHours<MinDays*24)lacks.Add(g.Name+" foi observada por "+Two(g.Watch.ValidHours,"")+" h válidas");if(g.Days<MinDays)lacks.Add(g.Name+" tem operações em "+g.Days+(g.Days==1?" dia":" dias"));}
   bool few=lacks.Count>0;
   Describe(c);foreach(var m in Measures)c.Rows.Add(Judge(c,m,few));
   var main=c.Rows.First(r=>r.Key=="retorno");c.Verdict=main.Verdict;c.Why=c.Blocks.Count>0?"Não dá para comparar: "+string.Join("; ",c.Blocks)+".":few?"São necessários, de cada lado, "+Enough+" contratos, "+MinDays*24+" h observadas com os serviços funcionando e operações em "+MinDays+" dias. "+char.ToUpper(lacks[0][0])+string.Join("; ",lacks).Substring(1)+".":main.Why.Replace(Measures[0].About,"Medida principal: retorno líquido sobre o valor investido.");
   return c;
  }
  static EvoRow Judge(EvoComparison c,Measure m,bool few){
   int confidence=m.Key=="retorno"?95:99;var x=m.Of(c.Now.Closed,confidence);var y=m.Of(c.Before.Closed,confidence);var d=Sampling.Difference(x,y,confidence);
   var r=new EvoRow{Key=m.Key,Name=m.Name,NowN=x.N,BeforeN=y.N,Now=x.Value.HasValue?m.Text(x.Value):Fmt.None,Before=y.Value.HasValue?m.Text(y.Value):Fmt.None};r.Difference=!d.Value.HasValue?Fmt.None:m.Key=="tempo"?(d.Value<0?"-":"+")+Fmt.Span(TimeSpan.FromMinutes(Math.Abs(d.Value.Value))):(d.Value>0&&!m.Text(d.Value).StartsWith("+",StringComparison.Ordinal)?"+":"")+m.Text(d.Value);
   string range=d.Low.HasValue?" Intervalo de "+confidence+"% da diferença: "+d.Low.Value.ToString("0.##",Inv)+" a "+d.High.Value.ToString("0.##",Inv)+".":"";
   if(c.Blocks.Count>0){r.Verdict=EvoVerdict.Incompatible;r.Why=string.Join("; ",c.Blocks);return r;}
   if(m.Good==0){r.Verdict=EvoVerdict.Descriptive;r.Why=m.About;return r;}
   if(!d.Value.HasValue||few||x.N<Enough||y.N<Enough){r.Verdict=EvoVerdict.Few;r.Why=m.About+" Contratos com este dado: "+y.N+" antes, "+x.N+" agora.";return r;}
   bool up=d.Low>0,down=d.High<0;if(!up&&!down){r.Verdict=EvoVerdict.Unclear;r.Why=m.About+range;return r;}
   if(c.Confounders.Count>0){r.Verdict=EvoVerdict.Unclear;r.Why="Há diferença nos números, mas "+string.Join("; ",c.Confounders)+"."+range;return r;}
   // One lucky or unlucky contract must not decide between versions.
   if(Single(c.Now.Closed,c.Before.Closed,m,confidence,up)){r.Verdict=EvoVerdict.Unclear;r.Why="A diferença deixa de ser conclusiva sem um único contrato."+range;return r;}
   r.Verdict=up==m.Good>0?EvoVerdict.Better:EvoVerdict.Worse;r.Why=m.About+range;return r;
  }
  static bool Single(EvoItem[] now,EvoItem[] before,Measure m,int confidence,bool up){
   Func<EvoItem[],bool,string> edge=(set,top)=>{var g=set.Where(i=>m.Top(i).HasValue).GroupBy(i=>i.Contract,StringComparer.OrdinalIgnoreCase).Select(x=>new{x.Key,V=x.Sum(i=>m.Top(i).Value)});return (top?g.OrderByDescending(x=>x.V):g.OrderBy(x=>x.V)).Select(x=>x.Key).FirstOrDefault();};
   Func<EvoItem[],string,EvoItem[]> less=(set,key)=>set.Where(i=>!string.Equals(i.Contract,key,StringComparison.OrdinalIgnoreCase)).ToArray();
   Func<EvoItem[],EvoItem[],bool> holds=(a,b)=>{var d=Sampling.Difference(m.Of(a,confidence),m.Of(b,confidence),confidence);return up?d.Value>0&&d.Low>0:d.Value<0&&d.High<0;};
   return !holds(less(now,edge(now,up)),before)||!holds(now,less(before,edge(before,!up)));
  }
  // Totals depend on how long and how much each version ran. They are shown, never judged.
  static void Describe(EvoComparison c){
   Action<string,string,Func<EvoGroup,string>,string> add=(key,name,get,why)=>c.Rows.Add(new EvoRow{Key=key,Name=name,Now=get(c.Now),Before=c.Before==null?Fmt.None:get(c.Before),Difference="",Verdict=EvoVerdict.Descriptive,Why=why});
   add("pnl","PnL líquido realizado, posições encerradas",g=>Fmt.Signed(g.Net),"Só posições abertas e encerradas na mesma versão. O total depende do tempo e do número de operações.");
   add("vendas","PnL das vendas feitas nesta versão",g=>Fmt.Signed(g.Realized),"Inclui vendas parciais e posições que atravessaram a atualização. Cada venda fica na versão que vendeu.");
   add("aberto","PnL não realizado das abertas",g=>g.Open==0?"nenhuma aberta":Fmt.Signed(g.Unrealized),"Estimativa pelo preço de agora, depois dos custos da venda. Não entra em nenhum outro número.");
   add("drawdown","Drawdown máximo do resultado realizado",g=>g.Fall.HasValue?Fmt.Money(g.Fall):Fmt.None,"Maior queda da soma dos resultados desde um topo. Cresce com o número de operações.");
   add("relacao","Relação ganho/perda",g=>{var w=g.Closed.Where(i=>i.Net>0).ToArray();var l=g.Closed.Where(i=>i.Net<0).ToArray();return w.Length==0||l.Length==0?Fmt.None:Two(w.Average(i=>i.Net.Value)/-l.Average(i=>i.Net.Value),"");},"Ganho médio dividido pela perda média.");
   add("observado","Tempo observado válido",g=>Watched.Text(g.Watch),"Horas com o programa aberto e os serviços necessários funcionando. O computador desligado não conta.");
   add("aberto_h","Tempo com o programa aberto",g=>g.Watch==null?"não registrado":Fmt.Span(TimeSpan.FromSeconds(g.Watch.Up)),"Inclui o tempo com algum serviço parado.");
   add("calendario","Parte do período que foi observada",g=>g.Watch==null?Fmt.None:Fmt.Pct(g.Watch.Coverage,0),"Tempo válido dividido pelo calendário entre a primeira e a última hora desta versão.");
   add("interrupcoes","Interrupções na observação",g=>g.Watch==null?Fmt.None:g.Watch.Interruptions.ToString(Inv),"Quedas e pausas registradas dentro do período.");
   add("dias","Dias com operações",g=>g.Days.ToString(Inv),"Dias diferentes em que uma posição foi aberta.");
   add("frequencia","Operações por 24 h com o programa aberto",g=>g.UpHours>0?Two(g.Closed.Length*24/g.UpHours.Value,""):Fmt.None,"Mais operações não é melhor por si só.");
   add("exposicao","Exposição média",g=>g.Exposure.HasValue?Fmt.Money(g.Exposure):Fmt.None,"Dinheiro em posições, em média, em cada hora com o programa aberto.");
   add("reacao","Reação nas saídas",g=>Fmt.None,"O programa não registra quanto tempo passou entre o preço cruzar o stop e a venda. Este dado depende da Frente B.");
   add("rejeitadas","Pools rejeitados por esta carteira nestas condições",g=>g.Refused==0?Fmt.None:g.Refused.ToString(Inv),"Só entram as rejeições em que a carteira, o motor, a coorte ou a estratégia foram gravados na hora. Resultado hipotético, separado das operações.");
   add("sem_atribuicao","Rejeições do período sem atribuição",g=>g.RefusedUnknown.ToString(Inv),"Não se sabe de quem são, então não entram em nenhum resultado deste grupo.");
   add("mercado","Variação em 2 h dos rejeitados nestas condições",g=>g.Market.Value.HasValue?Fmt.Change(g.Market.Value):Fmt.None,"Todas as carteiras. Muda com o mercado e também com os filtros em uso.");
   add("referencia","Referência geral: rejeitados do período em 2 h",g=>g.Around.Value.HasValue?Fmt.Change(g.Around.Value):Fmt.None,"Todas as rejeições entre a primeira e a última operação, de qualquer carteira, coorte ou estratégia. Não é resultado deste grupo.");
   add("perdidas","Oportunidades perdidas entre as rejeitadas",g=>g.RefusedSettled==0?Fmt.None:g.RefusedLost+" de "+g.RefusedSettled,"Estimativa do Shadow. Não é lucro que deixou de ser ganho.");
   add("validas","Posições válidas e contratos",g=>g.Closed.Length+" de "+g.Contracts+" contratos","O mesmo token em mais de uma compra não conta como observação independente.");
   add("atravessaram","Atravessaram uma atualização",g=>g.Crossed.ToString(Inv),"Abertas em uma versão e encerradas em outra: ficam fora do julgamento das duas.");
   add("cobertura","Cobertura dos resultados",g=>Fmt.Pct(g.Coverage,0),"Posições com entrada e desfecho registrados.");
   add("dados","Posições com custos registrados",g=>g.Closed.Length==0?Fmt.None:Fmt.Pct(100.0*g.Closed.Count(i=>i.Costs.HasValue)/g.Closed.Length,0),"Sem registro, o custo fica desconhecido e não vira zero.");
  }
  // Each group against the one just before it that has finished positions. A strategy is compared with the one that has the largest sample.
  public static EvoGroup Previous(List<EvoGroup> all,EvoGroup g){
   if(g.Kind==EvoKind.Strategy)return all.Where(x=>x!=g&&x.Closed.Length>0).OrderByDescending(x=>x.Closed.Length).FirstOrDefault();int at=all.IndexOf(g);return all.Take(Math.Max(0,at)).LastOrDefault(x=>x.Closed.Length>0);
  }
 }
}
