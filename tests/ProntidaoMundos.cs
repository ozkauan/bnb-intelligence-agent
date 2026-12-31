using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // Made-up cohorts whose true advantage is known, written again in C# from the description of the prospective validator (Duet laboratory 45). They measure how often the judge is wrong.
 // The shape of gains and losses is the table of quantiles of that laboratory: a public replay of Solana (solana-memecoin-dataset, MIT). No trade of the program is here.
 // The dependence enters by normal factors that do not change the distribution of one trade, so the true mean stays exact.
 sealed class ReadyWorld {
  public string Code,Name;public double Mean,RhoDay=.02,Phi=.5,RhoCreator=.05,Zipf,Bad,Win,Lost;public double? Second;public int Creators=2000;public bool Edge;
  const double Sink=.04*100/.96;
  public static readonly ReadyWorld[] All={
   new ReadyWorld{Code="Z1",Name="Sem vantagem, independente",RhoDay=0,Phi=0,RhoCreator=0},new ReadyWorld{Code="Z2",Name="Sem vantagem, dependência moderada"},new ReadyWorld{Code="Z3",Name="Sem vantagem, perdas agrupadas",Bad=.25},
   new ReadyWorld{Code="Z4",Name="Uma vitória de 2.000%, soma zero",Mean=-2000/499.0,Win=2000},new ReadyWorld{Code="Z5",Name="Uma vitória de 6.000%, motor perde 2%",Mean=-2,Win=6000},new ReadyWorld{Code="Z6",Name="Sem vantagem, criadores repetidos",Creators=150,Zipf=.8,RhoCreator=.15},
   new ReadyWorld{Code="Z7",Name="Sem vantagem, 4% sem preço",Mean=Sink,Lost=.04},new ReadyWorld{Code="Z8",Name="Vantagem que acaba na metade",Mean=10,Second=-10},new ReadyWorld{Code="Z9",Name="Tudo junto, soma zero",Mean=Sink,Lost=.04,Bad=.25,Creators=150,Zipf=.8,RhoCreator=.15},new ReadyWorld{Code="N1",Name="Empata antes dos custos",Mean=-6.1},
   new ReadyWorld{Code="V5",Name="Vantagem de 5%",Mean=5,Edge=true},new ReadyWorld{Code="V7",Name="Vantagem de 7,5%",Mean=7.5,Edge=true},new ReadyWorld{Code="V10",Name="Vantagem de 10%",Mean=10,Edge=true},new ReadyWorld{Code="V15",Name="Vantagem de 15%",Mean=15,Edge=true},new ReadyWorld{Code="G10",Name="Vantagem de 10%, perdas agrupadas",Mean=10,Bad=.25,Edge=true}};

  static readonly double[] U={0,.045,.05,.10,.20,.25,.30,.40,.50,.60,.70,.7253,.75,.80,.90,.95,.98,.99,.995,.999,1},Q={-100,-100,-78.1,-48,-35,-32.2,-29.9,-26.3,-23.4,-19.7,-4.8,0,5.3,17.7,40.7,64.2,97,126,160,230,293};const double Wins=1-.7253;
  static double At(double u){int i=1;while(i<U.Length-1&&u>U[i])i++;return Q[i-1]+(Q[i]-Q[i-1])*(u-U[i-1])/(U[i]-U[i-1]);}
  static double Loss(double v){return At(v*(1-Wins));}static double Gain(double v){return At(1-Wins+v*Wins);}
  static readonly double MeanLoss=Enumerable.Range(0,200000).Average(i=>Loss((i+.5)/200000)),MeanGain=Enumerable.Range(0,200000).Average(i=>Gain((i+.5)/200000));
  // The share of winning trades that gives exactly this mean, and the result at a place of that mixture.
  public static double Share(double mean){return (mean-MeanLoss)/(MeanGain-MeanLoss);}
  public static double Result(double u,double p){return u<1-p?Loss(u/(1-p)):Gain((u-(1-p))/p);}
  static double Normal(Random r){return Math.Sqrt(-2*Math.Log(1-r.NextDouble()))*Math.Cos(2*Math.PI*r.NextDouble());}
  // Area of the normal below z (complementary error function of Numerical Recipes, error under 1.2e-7).
  public static double Area(double z){double x=Math.Abs(z)/Math.Sqrt(2),t=1/(1+.5*x),e=t*Math.Exp(-x*x-1.26551223+t*(1.00002368+t*(.37409196+t*(.09678418+t*(-.18628806+t*(.27886807+t*(-1.13520398+t*(1.48851587+t*(-.82215223+t*.17087277)))))))));return z>0?1-e/2:e/2;}

  // One cohort: 500 trades that end inside the window, the last one on its last day.
  public Cohort Draw(int seed,int days,int trades=500){
   var r=new Random(seed);var day=Enumerable.Range(0,trades-1).Select(i=>r.Next(days)).Concat(new[]{days-1}).OrderBy(d=>d).ToArray();var c=new Cohort{Days=days,Day=day,Return=new double[trades],Cost=new double[trades],Creator=new int[trades],Missing=new bool[trades]};
   var z=new double[days];var bad=new bool[days];for(int d=0;d<days;d++){z[d]=d==0?Normal(r):Phi*z[d-1]+Math.Sqrt(1-Phi*Phi)*Normal(r);double turn=r.NextDouble();bad[d]=Bad>0&&(d==0?turn<Bad:bad[d-1]?turn>=.25:turn<Bad/(1-Bad)/4);}
   var who=Enumerable.Range(0,Creators).Select(i=>Normal(r)).ToArray();var sums=new double[Creators];double all=0;for(int i=0;i<Creators;i++)sums[i]=all+=Math.Pow(i+1,-Zipf);
   for(int i=0;i<trades;i++){
    int k=Array.BinarySearch(sums,r.NextDouble()*all);if(k<0)k=~k;k=Math.Min(k,Creators-1);double x=Math.Sqrt(RhoDay)*z[day[i]]+Math.Sqrt(RhoCreator)*who[k]+Math.Sqrt(1-RhoDay-RhoCreator)*Normal(r),mean=Second.HasValue&&i>=trades/2?Second.Value:Mean;if(Bad>0)mean+=bad[day[i]]?-20:20*Bad/(1-Bad);
    c.Creator[i]=k;c.Return[i]=Result(Area(x),Share(mean));if(Lost>0&&r.NextDouble()<Lost){c.Return[i]=-100;c.Missing[i]=true;}
   }
   if(Win>0)c.Return[r.Next(trades)]=Win;for(int i=0;i<trades;i++)c.Cost[i]=6.1+(c.Return[i]>15?1.2:0);return c;
  }
  public sealed class Cohort {
   public int Days;public int[] Day,Creator;public double[] Return,Cost;public bool[] Missing;
   // The ten conditions of the roadmap as the laboratory read them, over the first n trades. It is here only to check this generator against its numbers.
   public bool Project(int n){
    double won=0,lost=0,sum=0,costs=0,best=0,late=0,money=300,top=300,fall=0;int cut=(int)Math.Floor(n*.7+1e-9);
    for(int i=0;i<n;i++){double x=Return[i];sum+=x;costs+=Cost[i];if(x>0)won+=x;else lost-=x;best=Math.Max(best,x);if(i>=cut)late+=x;money+=x*.05;top=Math.Max(top,money);fall=Math.Max(fall,(top-money)/top);}
    return n>0&&won>1.5*lost&&sum>0&&fall<.2&&late>0&&sum-.5*costs>0&&sum-best>0;
   }
   // Looking every day from the twentieth trade on, and stopping at the first day that looks good.
   public bool Eager(){for(int i=19;i<Day.Length;i++)if((i+1==Day.Length||Day[i+1]!=Day[i])&&Project(i+1))return true;return false;}
  }
 }

 public partial class MainForm {
  static readonly DateTime WorldStart=new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc);
  static readonly Dictionary<int,ReadyInput> worldBase=new Dictionary<int,ReadyInput>();
  // Everything that is not the result is perfect: what is measured is only how the result is judged.
  static ReadyInput RWorld(ReadyWorld.Cohort c,int attempt=1){
   ReadyInput b;lock(worldBase)if(!worldBase.TryGetValue(c.Days,out b)){b=RGood();var cohort=b.Window.Run.Cohort;int hours=c.Days*24;b.Hours=Enumerable.Range(0,hours).Select(h=>new ObservedHour{Hour=WorldStart.AddHours(h),Build="600",Cohort=cohort,UpSeconds=3600,ValidSeconds=3600}).ToArray();b.Facts=b.Facts.Where(f=>!f.Key.StartsWith(ReadyRules.Agent)).Concat(Enumerable.Range(0,hours).Select(h=>{var f=RSum(ReadyRules.Agent+W,3600,3600);f.At=WorldStart.AddHours(h+.5);return f;})).ToArray();worldBase[c.Days]=b;}
   var w=RWindow(attempt,"",c.Days);w.Start=WorldStart;w.End=WorldStart.AddDays(c.Days);var today=c.Day.GroupBy(d=>d).ToDictionary(g=>g.Key,g=>g.Count());var turn=new Dictionary<int,int>();var items=new EvoItem[c.Day.Length];var hard=new Dictionary<string,double>();var made=new Dictionary<string,string>();
   for(int i=0;i<items.Length;i++){int d=c.Day[i],n;turn.TryGetValue(d,out n);turn[d]=n+1;var t=RTrade(i,0,c.Return[i]*.05);t.Opened=w.Start.AddDays(d).AddHours(23.0*n/today[d]);t.Closed=t.Opened.AddMinutes(18);made[t.Address]="criador-"+c.Creator[i];if(c.Missing[i]){t.Lost=true;t.Net=null;}else hard["p"+i]=t.Net.Value-.5*c.Cost[i]*.05;items[i]=t;}
   return new ReadyInput{Window=w,Now=w.End.AddHours(1),Cohort=b.Cohort,Counts=true,Capital=300,LearningCohort=b.LearningCohort,Learning=b.Learning,Time=b.Time,Hours=b.Hours,Facts=b.Facts,Items=items,Creator=ca=>made[ca],Hard=id=>{double v;return hard.TryGetValue(id,out v)?v:(double?)null;}};
  }
  sealed class WorldTally {public int Runs,Pass,Project,Eager,Before;public int[] Limits=new int[4];public Dictionary<string,int> Checks=new Dictionary<string,int>();}
  static WorldTally RMeasure(ReadyWorld world,int runs,int seed,int attempt=1){
   var t=new WorldTally{Runs=runs};ReadyWorld.Share(0);Parallel.For(0,runs,i=>{
    var c=world.Draw(seed+i*7919,new[]{60,75,90}[i%3]);var v=ReadyJudge.Of(RWorld(c,attempt));bool project=c.Project(c.Day.Length),eager=c.Eager();
    lock(t){if(v.Title=="Critérios atendidos")t.Pass++;if(project)t.Project++;if(eager)t.Eager++;for(int g=0;g<4;g++)if(v.Bounds[g]>0)t.Limits[g]++;if(Math.Min(v.Bounds[0],v.Bounds[1])>0&&v.Checks.All(k=>k.State==ReadyState.Meets||k.Name=="Retorno líquido acima de zero"||k.Name=="Desfecho conhecido"))t.Before++;foreach(var k in v.Checks.Where(k=>k.State==ReadyState.Meets)){int n;t.Checks.TryGetValue(k.Name,out n);t.Checks[k.Name]=n+1;}}
   });return t;
  }
  internal static int WorldTool(int runs,string only,int attempt){
   Console.WriteLine("mundo;nome;vantagem;coortes;central_pct;central_so_contrato_e_dia_pct;projeto_pct;projeto_todo_dia_pct;limite_contrato_pct;limite_dia_pct;limite_semana_pct;limite_criador_pct;"+string.Join(";",ReadyJudge.Of(RGood()).Checks.Select(c=>c.Name)));
   foreach(var w in ReadyWorld.All.Where(w=>only==null||only=="todos"||only.Split(',').Contains(w.Code))){var t=RMeasure(w,runs,450000+1000000*(attempt-1),attempt);Func<int,string> p=n=>(100.0*n/t.Runs).ToString("F2",CultureInfo.InvariantCulture);Console.WriteLine(string.Join(";",new[]{w.Code,w.Name,w.Edge?"sim":"nao",t.Runs.ToString(),p(t.Pass),p(t.Before),p(t.Project),p(t.Eager)}.Concat(t.Limits.Select(p)).Concat(ReadyJudge.Of(RGood()).Checks.Select(c=>p(t.Checks.ContainsKey(c.Name)?t.Checks[c.Name]:0)))));}
   return 0;
  }

  // The cases that the laboratory wrote for its own checker, given to this one. None of them may approve, and the reason has to be the right one.
  static void ReadyValidator(){
   // One lucky draw of each kind, always the same.
   Func<string,int,Func<ReadyWorld.Cohort,ReadyVerdict,bool>,ReadyWorld.Cohort> pick=(code,days,good)=>{var world=ReadyWorld.All.Single(x=>x.Code==code);for(int s=1;s<400;s++){var c=world.Draw(s,days);if(good(c,ReadyJudge.Of(RWorld(c))))return c;}throw new InvalidOperationException(code);};
   const string yes="Critérios atendidos",low="Dados insuficientes",no="Bloqueado",gain="Retorno líquido acima de zero";
   var fine=pick("V15",60,(c,v)=>v.Title==yes);var first=ReadyJudge.Of(RWorld(fine));Check(first.Title==yes&&first.Digest==ReadyJudge.Of(RWorld(fine)).Digest,"controle: vantagem de 15% passa, e os mesmos dados dao a mesma resposta");
   Check(ReadyJudge.Of(RWorld(ReadyWorld.All.Single(x=>x.Code=="N1").Draw(1,60))).Title==no,"controle: motor que perde os custos");
   Action<string,Action<ReadyInput>,string,string> one=(name,change,check,title)=>{var x=RWorld(fine);change(x);var v=ReadyJudge.Of(x);Check(v.Title==title&&(check==null||RState(v,check)!=ReadyState.Meets),name+": "+v.Text);};
   Action<ReadyInput,int,Action<EvoItem>> some=(x,every,change)=>{for(int i=0;i<x.Items.Length;i+=every)change(x.Items[i]);};
   one("protocolo sem selo",x=>x.Window.Criteria="","Janela registrada antes",low);one("protocolo mudado depois do selo",x=>x.Window.Criteria="1-69fc7530c9","Janela registrada antes",low);
   one("registro depois do inicio da coleta",x=>{x.Window.Start=x.Window.Start.AddDays(4);x.Window.End=x.Window.End.AddDays(4);x.Now=x.Window.End.AddHours(1);},"Operações independentes",low);
   one("duas coortes somadas",x=>some(x,40,i=>i.First=i.Last=Run("601","p2")),"Uma versão só",low);one("motor trocado no meio",x=>{foreach(var i in x.Items.Skip(350))i.First=i.Last=Run("601","p2");},"Uma versão só",low);
   var crossed=RWorld(fine);some(crossed,40,i=>i.Last=Run("601","p2"));var moved=ReadyJudge.Of(crossed);Check(moved.Assumed==13&&Math.Abs(moved.Net.Value-(first.Net.Value-crossed.Items.Where((i,n)=>n%40==0).Sum(i=>i.Net.Value+5)))<1e-6,"troca de coorte com a posicao aberta e perda total: "+moved.Net);
   one("tres carteiras somadas",x=>some(x,40,i=>i.Wallet="Outra"),"Operações independentes",low);one("operacoes do Shadow ou sem estrategia misturadas",x=>some(x,40,i=>i.Strategy=null),"Operações independentes",low);
   one("fim do prazo sem 500",x=>x.Items=x.Items.Where((i,n)=>n%3!=0).ToArray(),"Operações independentes",low);one("olhar no dia 40",x=>x.Now=x.Window.Start.AddDays(40),gain,low);
   one("venda repetida ou resultado que nao bate",x=>x.Facts=RSwap(x.Facts,ReadyFeed.Reconciled,399,400),"Conciliação das carteiras",no);one("conta dos custos que nao fecha",x=>x.Facts=RSwap(x.Facts,ReadyFeed.CostMatch,499,500),"Conta dos custos fecha",no);
   one("custos ausentes em um quinto",x=>{var was=x.Hard;int n=0;x.Hard=id=>n++%5==0?null:was(id);},"Resultado com custos piores",low);
   var hole=RWorld(fine);var full=hole.Hard;var unknown=new HashSet<string>(hole.Items.Where((i,n)=>n%12==0).Select(ReadyJudge.Id));hole.Hard=id=>unknown.Contains(id)?null:full(id);double left=hole.Items.Sum(i=>unknown.Contains(ReadyJudge.Id(i))?-5:full(ReadyJudge.Id(i)).Value);var gap=ReadyJudge.Of(hole).Checks.Single(c=>c.Name=="Resultado com custos piores");Check(gap.Have.StartsWith(Fmt.Signed(left))&&(gap.State==ReadyState.Meets)==(left>0),"custo desconhecido em 8% entra como perda, nao some da soma: "+gap.Have+" e "+left);
   one("8% das posicoes sem desfecho",x=>some(x,12,i=>{i.Lost=true;i.Net=null;}),"Desfecho conhecido",low);
   one("sem a prova das 72 horas",x=>x.Time=new CohortTime{Id=x.Cohort,ValidSeconds=1400*3600,BestSeconds=40*3600},"72 h seguidas",low);one("sem a prova da recuperacao",x=>x.Facts=RSwap(x.Facts,ReadyFeed.Reopened,0,0),"Reaberturas sem perda",low);
   one("criador desconhecido em um terco",x=>{var was=x.Creator;var seen=new HashSet<string>(x.Items.Where((i,n)=>n%3==0).Select(i=>i.Address));x.Creator=ca=>seen.Contains(ca)?null:was(ca);},"Criador conhecido",low);
   var luck=ReadyJudge.Of(RWorld(pick("Z5",60,(c,v)=>c.Project(500))));Check(luck.Net>0&&RState(luck,gain)==ReadyState.Missing&&luck.Title!=yes,"uma vitoria de 6.000% cumpre o roteiro e nao prova nada: "+luck.Text);
   var flat=ReadyJudge.Of(RWorld(pick("Z2",60,(c,v)=>v.Net>0&&RState(v,gain)!=ReadyState.Meets)));Check(flat.Title!=yes&&RState(flat,gain)==ReadyState.Missing,"lucro no periodo sem vantagem: "+flat.Text);
   var real=ReadyJudge.Of(RWorld(pick("V5",60,(c,v)=>RState(v,gain)==ReadyState.Meets&&RState(v,"Profit Factor líquido")==ReadyState.Fails)));Check(real.Title==no&&real.Checks.Single(c=>c.Name=="Profit Factor líquido").Evidence.Contains("não prova que não há vantagem"),"vantagem real de 5% que o PF barra: "+real.Text);
   // One creator behind many tokens is one proof, and a week is one proof.
   Func<Func<EvoItem,int,double>,ReadyInput> made=net=>{var x=RGood();for(int i=0;i<x.Items.Length;i++)x.Items[i].Net=net(x.Items[i],i);return x;};
   var few=made((i,n)=>n%50==0?3:n%50<27?1.0:-1.05);few.Creator=ca=>{int n=Convert.ToInt32(ca.Substring(20),16);return n%50<27?"bom "+n%3:"outro "+n;};var alone=ReadyJudge.Of(few);few.Creator=ca=>"criador de "+ca;Check(ReadyJudge.Of(few).Bounds[3]>alone.Bounds[3]&&Math.Abs(ReadyJudge.Of(few).Bounds[3]-ReadyJudge.Of(few).Bounds[0])<1e-9,"criadores repetidos alargam a margem: "+alone.Bounds[3]);
   var weeks=ReadyJudge.Of(made((i,n)=>(int)((i.Opened-Evo0).TotalDays/7)%3==0?1.6:-.55));Check(weeks.Net>0&&weeks.Bounds[2]<weeks.Bounds[1]&&weeks.Bounds[1]<weeks.Bounds[0],"semanas boas e ruins: por contrato "+weeks.Bounds[0]+", por dia "+weeks.Bounds[1]+", por semana "+weeks.Bounds[2]);
   var r=new Random(3);var draw=Enumerable.Range(0,50).Select(i=>r.NextDouble()*10-4).ToArray();double mean=draw.Average(),error=Math.Sqrt(draw.Sum(v=>(v-mean)*(v-mean))/49/50);var range=ReadyMath.Range(draw.Select((v,i)=>Tuple.Create("g"+i,v,1.0)),.025);Check(Math.Abs(range[0]-(mean-2.00958*error))<1e-3&&Math.Abs(range[1]-(mean+2.00958*error))<1e-3,"grupos de um so dao o erro comum");
   // A partial sale is not a second trade, and without the last sale the position has no result.
   var run=Run("600");var parts=Evolution.Items(new[]{Fact(true,1,1,5,run),Fact(false,1,2,3.2,run,.7),Fact(false,1,3,2.5,run,0,.7),Fact(true,2,1,5,run),Fact(false,2,2,3.2,run,.7)},new Dictionary<string,double?>(),f=>null);
   Check(parts.Count==2&&parts.Single(i=>i.Address==Coin(1)).Sells==2&&Math.Abs(parts.Single(i=>i.Address==Coin(1)).Net.Value-.7)<1e-9,"uma posicao com venda parcial e uma operacao");var pair=RWindow();pair.Run=run;var both=ReadyJudge.Trades(pair,parts);Check(both.Length==2&&both.Count(t=>t.Assumed)==1&&both.Single(t=>t.Assumed).Net==-5,"parcial sem a venda final conta como perda total: "+string.Join(" ",both.Select(t=>t.Net)));
   // Losses without an end are dated when the money left, not all together on the last day.
   var spread=RGood();foreach(var i in spread.Items.Where((i,n)=>n%25==7)){i.Lost=true;i.Net=null;}var fall=ReadyJudge.Of(spread);Check(fall.Assumed==24&&RState(fall,"Maior queda")==ReadyState.Meets&&RState(fall,"Desfecho conhecido")==ReadyState.Meets,"24 perdas assumidas nao viram uma queda no ultimo dia: "+fall.Checks.Single(c=>c.Name=="Maior queda").Have);
   // Who stopped buying because of the limit of fall was not observing.
   var stuck=RGood();foreach(var f in stuck.Facts.Where(f=>f.Key.StartsWith(ReadyRules.Agent)&&f.At>Evo0.AddDays(30)))f.Good=0;var held=ReadyJudge.Of(stuck);Check(held.Title==low&&held.Checks.Single(c=>c.Name=="Agente ligado em todas as partes").Evidence.Contains("limite de queda"),"compras paradas pela queda deixam a janela sem cobertura");
  }

  // The generator first: it has to give the known mean and the numbers that the laboratory published. Then the judge, with cohorts that have no advantage.
  static void ReadyWorlds(){
   foreach(double mean in new[]{-20,-6.1,0,5,15}){double p=ReadyWorld.Share(mean),sum=0;const int n=200000;for(int i=0;i<n;i++)sum+=ReadyWorld.Result((i+.5)/n,p);Check(Math.Abs(sum/n-mean)<.02,"media conhecida "+mean+": "+sum/n);}Check(Math.Abs(ReadyWorld.Area(1.959964)-.975)<1e-6&&Math.Abs(ReadyWorld.Area(-1.959964)-.025)<1e-6,"area da normal");
   foreach(var world in ReadyWorld.All){var a=world.Draw(5,75);var b=world.Draw(5,75);Check(a.Return.SequenceEqual(b.Return)&&a.Day.Length==500&&a.Day.Last()==74&&a.Day[498]<=74&&a.Return.Min()>=-100,"semente fixa e 500 operacoes: "+world.Code);}
   Func<string,int,WorldTally> run=(code,n)=>RMeasure(ReadyWorld.All.Single(x=>x.Code==code),n,450000);var text=new List<string>();Action<string,WorldTally> say=(code,t)=>text.Add(code+" "+(100.0*t.Pass/t.Runs).ToString("F1")+"%");
   var plain=run("Z2",600);say("Z2",plain);Check(plain.Eager>600*.31&&plain.Eager<600*.43&&plain.Pass<=600*.01,"parar cedo aprova 37% no laboratorio, e a janela quase nada: "+plain.Eager+" e "+plain.Pass+" em 600");
   var lucky=run("Z5",600);say("Z5",lucky);Check(lucky.Project>600*.09&&lucky.Project<600*.18&&lucky.Pass==0,"a grande vitoria passa 13% no roteiro e nunca aqui: "+lucky.Project+" e "+lucky.Pass+" em 600");
   foreach(string code in new[]{"Z3","Z6","Z9"}){var t=run(code,600);say(code,t);Check(t.Pass<=600*.05&&Math.Min(t.Limits[2],t.Limits[3])<Math.Min(t.Limits[0],t.Limits[1]),"dependencia entre operacoes, "+code+": "+t.Pass+" aprovadas em 600, limites "+string.Join(" ",t.Limits));}
   var good=run("V15",200);say("V15",good);Check(good.Pass>=190,"quem tem vantagem grande passa: "+good.Pass+" em 200");Console.WriteLine("       aprovadas por mundo ficticio: "+string.Join(", ",text));
  }
 }
}
