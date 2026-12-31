using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The limits. They were written before any window existed, and every window keeps the seal of the ones it was registered with: other limits can't judge it later.
 // From the roadmap, "Critérios antes de sequer discutir dinheiro real": 500 operations, 60 to 90 days, 72 h, PF over 1.5, fall under 20%, positive outside the sample and with worse costs.
 // The others are a proposal of round P1.1, listed in REVISAO-P11-PRONTIDAO.md, waiting for the review. Version 2 came from the review of the prospective validator (Duet laboratory 45).
 public static class ReadyRules {
  public const int Version=2,Contracts=500,Operations=500,Days=30,Blocks=10,GraceDays=7,WeekDays=7,Reconciled=30,Reopened=5,Falls=20,Pools=300;
  public const double Alpha=.05,ProfitFactor=1.5,Fall=20,BlockShare=1.0/3,QuoteShare=95,FallShare=95,QuoteHours=24,PoolShare=90,FreshShare=90,CostShare=90,ManualShare=1,OpenShare=5,CreatorShare=90;
  public static readonly double[] Lengths={60,75,90};
  public const string Agent="agente_ativo|"; // and the wallet: seconds with the automatic simulated trades on. Only this page writes it
  public static readonly string[] Grave={ReadyFeed.Reconciled,ReadyFeed.Reopened,ReadyFeed.WriteFailure};
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  public static readonly string Seal=Version+"-"+History.Hash(string.Join("|",new object[]{Version,Contracts,Operations,Days,Blocks,GraceDays,WeekDays,Reconciled,Reopened,Falls,Pools,Alpha,ProfitFactor,Fall,BlockShare,QuoteShare,FallShare,QuoteHours,PoolShare,FreshShare,CostShare,ManualShare,OpenShare,CreatorShare,StabilityLog.Target,string.Join("/",Lengths.Select(d=>d.ToString(Inv)))}.Select(x=>Convert.ToString(x,Inv))),10);
 }

 // Unknown is never approval. Later = the answer exists only at the end of the window, so that nobody stops at a good moment.
 public enum ReadyState {Meets,Fails,Missing,Later}
 public sealed class ReadyCheck {
  public string Area,Name,Have,Need,Evidence;public ReadyState State;
  public static string Label(ReadyState s){return s==ReadyState.Meets?"Atende":s==ReadyState.Fails?"Não atende":s==ReadyState.Later?"Só no fim":"Insuficiente";}
 }

 public static class ReadyMath {
  // Quantile of the normal (Acklam), error under 1.2e-9. The studies need other confidences than 95 and 99.
  public static double Normal(double p){
   if(!(p>0&&p<1))throw new ArgumentOutOfRangeException("p");
   double[] a={-3.969683028665376e+01,2.209460984245205e+02,-2.759285104469687e+02,1.383577518672690e+02,-3.066479806614716e+01,2.506628277459239e+00},b={-5.447609879822406e+01,1.615858368580409e+02,-1.556989798598866e+02,6.680131188771972e+01,-1.328068155288572e+01},c={-7.784894002430293e-03,-3.223964580411365e-01,-2.400758277161838e+00,-2.549732539343734e+00,4.374664141464968e+00,2.938163982698783e+00},d={7.784695709041462e-03,3.224671290700398e-01,2.445134137142996e+00,3.754408661907416e+00};
   if(p>.97575)return -Normal(1-p);double q,r;if(p<.02425){q=Math.Sqrt(-2*Math.Log(p));return (((((c[0]*q+c[1])*q+c[2])*q+c[3])*q+c[4])*q+c[5])/((((d[0]*q+d[1])*q+d[2])*q+d[3])*q+1);}
   q=p-.5;r=q*q;return (((((a[0]*r+a[1])*r+a[2])*r+a[3])*r+a[4])*r+a[5])*q/(((((b[0]*r+b[1])*r+b[2])*r+b[3])*r+b[4])*r+1);
  }
  // Student's t by the same expansion of Sampling.T. The smallest sample here is the nine weeks of 60 days: with 8 degrees of freedom it is under the exact value by 0.1% in the third attempt and 0.5% in the tenth.
  public static double T(double p,int freedom){double z=Normal(p),v=Math.Max(1,freedom),z3=z*z*z,z5=z3*z*z;return z+(z3+z)/(4*v)+(5*z5+16*z3+3*z)/(96*v*v)+(3*z5*z*z+19*z5+17*z3-15*z)/(384*v*v*v);}
  // The return on what was spent, and the least and the most it can be with that error. The groups are what may be independent: the token, its creator, the day or the week.
  public static double[] Range(IEnumerable<Tuple<string,double,double>> rows,double alpha){var e=Sampling.Ratio(rows,95);if(!e.Error.HasValue)return null;double far=T(1-alpha,e.N-1)*e.Error.Value;return new[]{e.Value.Value-far,e.Value.Value+far};}
  public static double? Least(IEnumerable<Tuple<string,double,double>> rows,double alpha){var r=Range(rows,alpha);return r==null?(double?)null:r[0];}
  // Largest loss from a top of the money, in dollars.
  public static double Fall(IEnumerable<double> nets){double sum=0,top=0,fall=0;foreach(var v in nets){sum+=v;top=Math.Max(top,sum);fall=Math.Max(fall,top-sum);}return fall;}
 }

 // One position as the window counts it. What has no known end counts as everything lost: a loss can't be left out by leaving it open or by changing the rules. That loss is dated when the money left: all of them on the last day would make a fall that never happened.
 public sealed class ReadyTrade {public EvoItem Of;public double Net;public DateTime At;public bool Assumed;}
 public sealed class ReadyInput {
  public DateTime Now;public ReadyWindow Window;public string Cohort="";public CohortTime Time;public double RunSeconds;public ObservedHour[] Hours=new ObservedHour[0];public ReadySum[] Facts=new ReadySum[0];public bool Counts;
  public EvoItem[] Items=new EvoItem[0];public ReadyTouch[] Touches=new ReadyTouch[0];public Func<string,double?> Hard=id=>null; // the net of the expensive calculation, null = not known
  public Func<string,string> Creator=ca=>null; // who created the token, null = not known
  public double Capital;public string Fault;public string[] Damage=new string[0];public List<KeyValuePair<string,ModelNeed[]>> Learning;public string LearningCohort="";
 }
 public sealed class ReadyVerdict {
  public const string Constant="Nenhum resultado daqui libera, sugere ou prepara operação com dinheiro real. O programa não tem carteira nem assinatura.";
  public List<ReadyCheck> Checks=new List<ReadyCheck>();public int Positions,Contracts,Assumed;public double[] Bounds;public double? Net,Return;public string Digest="";
  ReadyCheck[] In(ReadyState s){return Checks.Where(c=>c.State==s).ToArray();}
  public ReadyCheck[] Blocks{get{return In(ReadyState.Fails);}}public ReadyCheck[] Pending{get{return Checks.Where(c=>c.State==ReadyState.Missing||c.State==ReadyState.Later).ToArray();}}
  // The worst answer rules. There is no score and no percentage: one good criterion does not pay for a bad one.
  public string Title{get{return Blocks.Length>0?"Bloqueado":Checks.Count==0||Pending.Length>0?"Dados insuficientes":"Critérios atendidos";}}
  public string Text{get{string t=Title;return t=="Bloqueado"?"Bloqueado: "+Names(Blocks)+".":t=="Critérios atendidos"?"Os critérios da janela foram atendidos no simulador. Isso exige revisão humana e não aprova nada.":"Dados insuficientes: "+Names(Pending)+".";}}
  static string Names(ReadyCheck[] c){return string.Join("; ",c.Select(x=>x.Name.ToLowerInvariant()));}
 }

 public static class ReadyJudge {
  static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
  static string N(double v,int d=0){return v.ToString("N"+d,Pt);}static string Span(double seconds){return Fmt.Span(TimeSpan.FromSeconds(seconds));}
  public static bool Automatic(string strategy){return !string.IsNullOrEmpty(strategy)&&strategy!="Manual";}
  // The positions that belong to the window: bought inside it, by a strategy, under its own rules. One without a known cohort enters too, as a loss: what is not known can't be left out.
  static bool Within(ReadyWindow w,EvoItem i){return i.Wallet==w.Wallet&&i.Opened>=w.Start&&i.Opened<w.End&&Automatic(i.Strategy)&&(w.Strategy==""||i.Strategy==w.Strategy);}
  public static EvoItem[] Mine(ReadyWindow w,IEnumerable<EvoItem> items){return items.Where(i=>Within(w,i)&&(i.First.Cohort==w.Run.Cohort||string.IsNullOrEmpty(i.First.Cohort))).ToArray();}
  // The window ends when everything it bought has an answer, or seven days later, whatever comes first. Opening the program later does not change who counts.
  public static bool Due(ReadyWindow w,IEnumerable<EvoItem> items,DateTime now){return now>=w.End&&(now>=w.End.AddDays(ReadyRules.GraceDays)||Mine(w,items).All(i=>!i.Open));}
  public static ReadyTrade[] Trades(ReadyWindow w,IEnumerable<EvoItem> items){
   var limit=w.End.AddDays(ReadyRules.GraceDays);return Mine(w,items).Select(i=>{bool ok=i.First.Cohort==w.Run.Cohort&&i.Done&&!i.Open&&!i.Lost&&i.Closed<limit&&(i.Last??new RunContext()).Cohort==w.Run.Cohort;return new ReadyTrade{Of=i,Net=ok?i.Net.Value:-i.Bought,At=ok?i.Closed:i.Opened,Assumed=!ok};}).OrderBy(t=>t.At).ThenBy(t=>t.Of.Key,StringComparer.Ordinal).ToArray();
  }

  public static ReadyVerdict Of(ReadyInput x){
   var v=new ReadyVerdict();var w=x.Window;bool end=w!=null&&Due(w,x.Items,x.Now);
   Action<string,string,string,string,ReadyState,string> add=(area,name,have,need,state,evidence)=>v.Checks.Add(new ReadyCheck{Area=area,Name=name,Have=have,Need=need,State=state,Evidence=evidence});
   Func<bool,ReadyState> yes=ok=>ok?ReadyState.Meets:ReadyState.Fails;

   // Time. Two answers, and neither takes the place of the other.
   double goal=StabilityLog.Target*3600.0,row=x.Time==null?0:Math.Max(x.Time.BestSeconds,x.RunSeconds);
   add("Estabilidade","72 h seguidas",x.Time==null?"sem registro":Span(row),"72 h sem interrupção na coorte",x.Time==null||row<goal?ReadyState.Missing:ReadyState.Meets,x.Time==null?"A coorte ainda não tem tempo registrado.":"Maior trecho seguido desta coorte. "+x.Time.Interruptions+(x.Time.Interruptions==1?" interrupção registrada.":" interrupções registradas.")+" Não é a soma dos trechos.");
   add("Estabilidade","72 h acumuladas",x.Time==null?"sem registro":Span(x.Time.ValidSeconds),"72 h de observação válida na coorte",x.Time==null||!x.Time.Observed?ReadyState.Missing:ReadyState.Meets,"Soma de todos os trechos válidos. Mostra quanto foi observado, não que o programa fica de pé.");

   // The window itself. Without one, nothing that was measured can approve anything.
   if(w==null)add("Janela","Janela registrada antes","nenhuma","registro anterior ao período avaliado",ReadyState.Missing,"Os números sem janela aparecem só para acompanhar. Eles não contam, porque o período foi escolhido depois de visto.");
   else{
    bool same=w.Criteria==ReadyRules.Seal,whole=x.Damage.Length==0&&!w.Lost;
    add("Janela","Janela registrada antes","até "+w.End.ToLocalTime().ToString("dd/MM/yyyy HH:mm")+", nº "+w.Attempt,"mesmos critérios do registro e arquivo íntegro",!whole?ReadyState.Fails:!same?ReadyState.Missing:end?ReadyState.Meets:ReadyState.Later,!whole?w.Lost?"O registro desta janela sumiu do arquivo próprio e só existe no histórico permanente.":string.Join(" ",x.Damage):!same?"Os critérios mudaram depois do registro. Esta janela não pode ser julgada por outros.":"Começou em "+w.Start.ToLocalTime().ToString("dd/MM/yyyy HH:mm")+", com o fim já fixado. Não há como encerrar, estender ou apagar.");
    Covered(x,w,add);int other=x.Items.Count(i=>Within(w,i)&&!string.IsNullOrEmpty(i.First.Cohort)&&i.First.Cohort!=w.Run.Cohort);
    add("Janela","Uma versão só",other==0?"nenhuma operação de fora":N(other)+(other==1?" operação de outra coorte":" operações de outra coorte"),"nenhuma operação com outras regras no período",other>0?ReadyState.Missing:end?ReadyState.Meets:ReadyState.Later,"Trocar as regras no meio e deixar de fora o que elas compraram também é escolher o que conta. Uma atualização que mantém a coorte não atrapalha.");
   }
   Func<string,double[]> sum=key=>{var f=x.Facts.Where(s=>s.Key==key).ToArray();return new[]{f.Sum(s=>s.Good),f.Sum(s=>s.Total)};};
   Func<string,string> why=key=>{var top=x.Facts.Where(s=>s.Key==key).SelectMany(s=>s.Why).GroupBy(k=>k.Key).Select(g=>new{g.Key,N=g.Sum(k=>k.Value)}).OrderByDescending(g=>g.N).ThenBy(g=>g.Key,StringComparer.Ordinal).Take(3).ToArray();return top.Length==0?"":" Motivos: "+string.Join("; ",top.Select(t=>t.Key+" ("+t.N+")"))+".";};
   string loose=x.Counts?"":" Medido nesta sessão, fora de janela: não serve para aprovar.";
   // A share with a minimum of cases. Where nothing may fail, one failure answers at any moment, with or without a window; an approval needs the whole sample and, with a window, its end.
   Action<string,string,string,double,double,Func<double,string>,string> share=(area,name,key,percent,least,unit,about)=>{
    var s=sum(key);double have=s[1]>0?100*s[0]/s[1]:0;bool enough=s[1]>=least;string need=(percent>=100?"todas":"pelo menos "+N(percent)+"%")+", em no mínimo "+unit(least);if(s[1]<=0){add(area,name,"sem medida",need,ReadyState.Missing,"Nenhuma evidência recebida."+loose+" "+about);return;}
    bool ok=percent>=100?s[1]-s[0]<1e-6:have>=percent;var state=percent>=100&&!ok?ReadyState.Fails:!x.Counts||!enough?ReadyState.Missing:!end?ReadyState.Later:yes(ok);
    add(area,name,(percent>=100?N(s[0])+" de "+unit(s[1]):N(Math.Floor(have*10)/10,1)+"% de "+unit(s[1])),need,state,about+why(key)+loose);
   };
   Func<string,string,Func<double,string>> of=(one,many)=>n=>N(n)+" "+(n==1?one:many);

   // The money
   if(x.Fault!=null)add("Integridade financeira","Gravação das carteiras","falha agora","nenhuma falha aberta",ReadyState.Fails,x.Fault);
   share("Integridade financeira","Conciliação das carteiras",ReadyFeed.Reconciled,100,ReadyRules.Reconciled,of("conferência","conferências"),"Saldo, posições, histórico e PnL precisam fechar em toda conferência.");
   share("Recuperação de falhas","Reaberturas sem perda",ReadyFeed.Reopened,100,ReadyRules.Reopened,of("reabertura","reaberturas"),"Uma reabertura só conta como boa quando os dados são provados completos.");
   var write=sum(ReadyFeed.WriteFailure);if(write[1]>0)share("Recuperação de falhas","Falhas de gravação resolvidas",ReadyFeed.WriteFailure,100,1,of("falha","falhas"),"Falha de gravação que terminou sem perda.");
   // The market
   share("Cotações","Preço em dia com posição aberta",ReadyFeed.ExitPrice,ReadyRules.QuoteShare,ReadyRules.QuoteHours*3600,n=>Span(n)+" de posição aberta","Tempo com uma cotação utilizável enquanto há posição aberta.");
   share("Cotações","Quedas percebidas em 60 s",ReadyFeed.FallSeen,ReadyRules.FallShare,ReadyRules.Falls,of("queda","quedas"),"Quedas que o monitor de saídas viu a tempo.");
   share("Scanner","Pools comparáveis encontrados",ReadyFeed.ScannerCoverage,ReadyRules.PoolShare,ReadyRules.Pools,of("pool","pools"),"Pools que o scanner em uso também encontrou.");
   share("Scanner","Primeira cotação em 120 s",ReadyFeed.ScannerTime,ReadyRules.FreshShare,ReadyRules.Pools,of("pool","pools"),"Tempo entre a criação do pool e a primeira cotação.");
   share("Custos e execução","Conta dos custos fecha",ReadyFeed.CostMatch,100,ReadyRules.Reconciled,of("operação","operações"),"A conta refeita precisa chegar ao resultado da carteira.");
   Learning(x,add);Results(x,w,end,v,add,yes);return v;
  }

  // Ten equal parts, and each one needs its share of hours with everything working and with the agent on. A program closed after a good week leaves a part without them.
  static void Covered(ReadyInput x,ReadyWindow w,Action<string,string,string,string,ReadyState,string> add){
   double size=(w.End-w.Start).TotalSeconds/ReadyRules.Blocks,least=size*ReadyRules.BlockShare;var valid=new double[ReadyRules.Blocks];var active=new double[ReadyRules.Blocks];
   Action<double[],DateTime,double> put=(to,at,seconds)=>{int i=(int)Math.Floor((at-w.Start).TotalSeconds/size);if(i>=0&&i<to.Length)to[i]+=seconds;};
   foreach(var h in x.Hours.Where(h=>h.Cohort==w.Run.Cohort))put(valid,h.Hour.AddMinutes(30),h.ValidSeconds);foreach(var s in x.Facts.Where(s=>s.Key==ReadyRules.Agent+w.Wallet))put(active,s.At,s.Good);double stuck=x.Facts.Where(s=>s.Key==ReadyRules.Agent+w.Wallet).Sum(s=>s.Total-s.Good);
   int past=Math.Max(0,Math.Min(ReadyRules.Blocks,(int)Math.Floor((x.Now-w.Start).TotalSeconds/size)));
   foreach(var y in new[]{new{Name="Observação em todas as partes",Of=valid,Why="",About="Horas com todos os serviços funcionando, na coorte da janela."},new{Name="Agente ligado em todas as partes",Of=active,Why=stuck>0?" "+Span(stuck)+" com as compras paradas pelo limite de queda da carteira. Esse tempo não conta.":"",About="Horas com as operações simuladas automáticas ligadas nesta carteira."}}){
    int good=y.Of.Take(past).Count(s=>s>=least);bool gap=good<past;
    add("Janela",y.Name,past==0?"nenhuma parte encerrada":good+" de "+past+" com cobertura",ReadyRules.Blocks+" partes com "+Span(least)+" ou mais cada",gap?ReadyState.Missing:past==ReadyRules.Blocks?ReadyState.Meets:ReadyState.Later,y.About+" Desligar o agente depois de um lucro deixa uma parte sem cobertura, e a janela não aprova."+y.Why+(gap?" Uma parte já ficou descoberta: esta janela não pode mais aprovar.":""));
   }
  }

  static void Learning(ReadyInput x,Action<string,string,string,string,ReadyState,string> add){
   const string name="Base de aprendizado suficiente",need="todas as condições de ao menos uma pergunta, na coorte";
   if(x.Learning==null||x.Learning.Count==0){add("Dados de aprendizado",name,"sem leitura",need,ReadyState.Missing,"O relatório da base de aprendizado ainda não foi lido nesta sessão.");return;}
   if(x.LearningCohort!=x.Cohort){add("Dados de aprendizado",name,"outra coorte",need,ReadyState.Missing,"A base lida pertence a outra coorte e não fala desta.");return;}
   var best=x.Learning.OrderByDescending(l=>l.Value.Length==0?0:(double)l.Value.Count(n=>n.Ok)/l.Value.Length).First();bool ok=best.Value.Length>0&&best.Value.All(n=>n.Ok);
   add("Dados de aprendizado",name,best.Key+": "+best.Value.Count(n=>n.Ok)+" de "+best.Value.Length+" condições",need,ok?ReadyState.Meets:ReadyState.Missing,ok?"Suficiente para avaliar um modelo. Não diz que ele acerta.":"Falta: "+string.Join("; ",best.Value.Where(n=>!n.Ok).Select(n=>n.Name+" ("+n.Have+", exige "+n.Want+")"))+".");
  }

  static void Results(ReadyInput x,ReadyWindow w,bool end,ReadyVerdict v,Action<string,string,string,string,ReadyState,string> add,Func<bool,ReadyState> yes){
   string sample="Operações independentes",needSample=N(ReadyRules.Contracts)+" contratos diferentes, com entradas em "+ReadyRules.Days+" dias",hard="Resultado com custos piores",needHard="acima de zero, com "+ReadyRules.CostShare+"% das operações recalculadas",manual="Sem intervenção manual",maker="Criador conhecido",needMaker="pelo menos "+N(ReadyRules.CreatorShare)+"% das operações";
   var later=new[]{new{Area="Amostra",Name="Desfecho conhecido",Need="até "+N(ReadyRules.OpenShare)+"% das operações sem desfecho"},new{Area="Custos e execução",Name=hard,Need=needHard},new{Area="Rentabilidade",Name="Retorno líquido acima de zero",Need="limite inferior acima de zero"},new{Area="Rentabilidade",Name="Profit Factor líquido",Need="acima de "+N(ReadyRules.ProfitFactor,1)},new{Area="Rentabilidade",Name="Maior queda",Need="abaixo de "+N(ReadyRules.Fall)+"% do capital inicial"},new{Area="Rentabilidade",Name="Segunda metade positiva",Need="acima de zero"},new{Area="Rentabilidade",Name="Não depende de uma operação",Need="positivo sem o melhor contrato e com mais uma perda total"}};
   if(w==null){add("Amostra",sample,"sem janela",needSample,ReadyState.Missing,"As operações já feitas aparecem na lista de resultados e não contam.");add("Amostra",maker,"sem janela",needMaker,ReadyState.Missing,"Tokens do mesmo criador não são provas independentes.");foreach(var l in later)add(l.Area,l.Name,"sem janela",l.Need,ReadyState.Missing,"Só operações abertas depois do registro de uma janela contam.");return;}
   var all=Trades(w,x.Items);var contracts=all.Select(t=>t.Of.Contract).Distinct(StringComparer.OrdinalIgnoreCase).Count();int days=all.Select(t=>t.Of.Opened.ToUniversalTime().Date).Distinct().Count();v.Positions=all.Length;v.Contracts=contracts;
   bool enough=contracts>=ReadyRules.Contracts&&all.Length>=ReadyRules.Operations&&days>=ReadyRules.Days;
   add("Amostra",sample,N(contracts)+(contracts==1?" contrato":" contratos")+" em "+days+(days==1?" dia":" dias"),needSample,enough?end?ReadyState.Meets:ReadyState.Later:ReadyState.Missing,N(all.Length)+(all.Length==1?" operação aberta":" operações abertas")+" na janela. O mesmo contrato comprado várias vezes é uma observação só.");
   int touched=all.Count(t=>x.Touches.Any(m=>m.Wallet==w.Wallet&&string.Equals(m.Address,t.Of.Address,StringComparison.OrdinalIgnoreCase)&&m.At>=t.Of.Opened&&m.At<=(t.Of.Open?x.Now:t.Of.Closed.AddMinutes(1))));double hand=all.Length==0?0:100.0*touched/all.Length;
   add("Amostra",manual,N(touched)+" de "+N(all.Length),"até "+N(ReadyRules.ManualShare)+"% das operações",hand>ReadyRules.ManualShare&&end?ReadyState.Missing:all.Length==0?ReadyState.Missing:end?ReadyState.Meets:ReadyState.Later,"Vendas manuais de posições do agente mudam o resultado da estratégia.");
   // Tokens of one creator go up and down together. Who does not know the creators can't say how much was really observed.
   var makers=all.Select(t=>x.Creator(t.Of.Address)).ToArray();int named=makers.Count(m=>!string.IsNullOrEmpty(m));double met=all.Length==0?0:100.0*named/all.Length;
   add("Amostra",maker,N(named)+" de "+N(all.Length),needMaker,all.Length==0||end&&met<ReadyRules.CreatorShare?ReadyState.Missing:end?ReadyState.Meets:ReadyState.Later,(named==0?"":N(makers.Where(m=>!string.IsNullOrEmpty(m)).Distinct(StringComparer.OrdinalIgnoreCase).Count())+" criadores diferentes. ")+"Tokens do mesmo criador não são provas independentes. O endereço vem da consulta de segurança feita na compra.");
   // Not even a hint before the end: the point is that nobody decides by the partial result.
   if(!end){foreach(var l in later)add(l.Area,l.Name,"oculto até o fim",l.Need,ReadyState.Later,"Mostrar o parcial convidaria a parar num bom momento. A resposta sai em "+w.End.ToLocalTime().ToString("dd/MM/yyyy")+" ou até "+ReadyRules.GraceDays+" dias depois.");return;}
   v.Assumed=all.Count(t=>t.Assumed);v.Digest=History.Hash(string.Join("\n",all.Select(t=>string.Join("|",new object[]{t.Of.Key,t.Of.Contract,History.Text(t.Of.Opened),History.Text(t.At),t.Of.Bought.ToString("R",CultureInfo.InvariantCulture),t.Net.ToString("R",CultureInfo.InvariantCulture)}))),32);
   double spent=all.Sum(t=>t.Of.Bought),net=all.Sum(t=>t.Net);v.Net=net;v.Return=spent>0?100*net/spent:(double?)null;string assumed=v.Assumed==0?"":" "+N(v.Assumed)+(v.Assumed==1?" operação sem desfecho conhecido entrou":" operações sem desfecho conhecido entraram")+" como perda total.";
   double open=all.Length==0?0:100.0*v.Assumed/all.Length;bool ended=open<=ReadyRules.OpenShare;add("Amostra",later[0].Name,N(all.Length-v.Assumed)+" de "+N(all.Length),later[0].Need,all.Length>0&&ended?ReadyState.Meets:ReadyState.Missing,"Quem não tem desfecho entra como perda total. Se forem muitas, o resultado mede a falta de dados, não a estratégia.");
   Func<bool,ReadyState> result=ok=>enough&&ended?yes(ok):ReadyState.Missing;string few=enough&&ended?"":" A amostra ainda não permite concluir.";

   var known=all.Select(t=>new{T=t,Hard=t.Assumed?(double?)-t.Of.Bought:x.Hard(Id(t.Of))}).Where(t=>t.Hard.HasValue).ToArray();double covered=all.Length==0?0:100.0*known.Length/all.Length,worse=known.Sum(t=>t.Hard.Value)-(spent-known.Sum(t=>t.T.Of.Bought)); // what was not calculated again counts as lost, or the sum would hide it
   add("Custos e execução",hard,known.Length==0?"sem medida":Fmt.Signed(worse)+", "+N(Math.Floor(covered))+"% recalculadas",needHard,known.Length==0||covered<ReadyRules.CostShare?ReadyState.Missing:result(worse>0),"Rede cheia e uma tentativa perdida em cada ordem, no simulador de execução. Operação sem o cálculo conta como perda total."+few);
   // Who was grouped decides the error. It is measured in the four ways, and the worst lower bound rules. A token whose creator is not known is a group of its own.
   var rows=all.Select(t=>Tuple.Create(t.Of.Contract,t.Net,t.Of.Bought)).ToArray();Func<Func<ReadyTrade,int,string>,double[]> by=key=>ReadyMath.Range(all.Select((t,i)=>Tuple.Create(key(t,i),t.Net,t.Of.Bought)),w.Alpha);
   var ranges=new[]{ReadyMath.Range(rows,w.Alpha),by((t,i)=>t.Of.Opened.ToUniversalTime().ToString("yyyyMMdd")),by((t,i)=>((int)Math.Floor((t.Of.Opened-w.Start).TotalDays/ReadyRules.WeekDays)).ToString()),by((t,i)=>string.IsNullOrEmpty(makers[i])?t.Of.Contract:"criador "+makers[i])};
   bool measured=ranges.All(g=>g!=null);double? least=measured?100*ranges.Min(g=>g[0]):(double?)null,most=measured?100*ranges.Max(g=>g[1]):(double?)null;v.Bounds=measured?ranges.Select(g=>100*g[0]).ToArray():null;
   // An interval with zero inside proves neither a gain nor a loss, so it is missing evidence and not a failure.
   add("Rentabilidade",later[2].Name,v.Return.HasValue?Fmt.Change(v.Return)+(measured?", entre "+Fmt.Change(least)+" e "+Fmt.Change(most):""):"sem operações",later[2].Need,!measured||least<=0&&most>=0?ReadyState.Missing:result(least>0),(measured&&least<=0&&most>=0?"O intervalo inclui zero: não prova vantagem nem prejuízo. ":"")+"Confiança de "+N(100*(1-w.Alpha),2)+"%, unilateral, já descontada por ser a tentativa "+w.Attempt+". Vale o pior entre agrupar por contrato, criador, dia e semana."+assumed+few);
   double won=all.Where(t=>t.Net>0).Sum(t=>t.Net),lost=-all.Where(t=>t.Net<0).Sum(t=>t.Net);double? factor=lost>0?won/lost:(double?)null;
   add("Rentabilidade",later[3].Name,factor.HasValue?N(Math.Floor(factor.Value*100)/100,2):"sem perdas",later[3].Need,factor.HasValue?result(factor>ReadyRules.ProfitFactor):ReadyState.Missing,"Ganhos divididos pelas perdas, já com custos. Ficar abaixo reprova o critério do projeto, mas não prova que não há vantagem."+few);
   double fall=ReadyMath.Fall(all.Select(t=>t.Net));bool capital=x.Capital>0;add("Rentabilidade",later[4].Name,capital?N(Math.Ceiling(1000*fall/x.Capital)/10,1)+"%":"capital desconhecido",later[4].Need,capital&&all.Length>0?100*fall/x.Capital>=ReadyRules.Fall?ReadyState.Fails:result(true):ReadyState.Missing,"Pela ordem de encerramento. Não mede a queda dentro de uma posição aberta."+few);
   var middle=w.Start.AddTicks((w.End-w.Start).Ticks/2);var second=all.Where(t=>t.Of.Opened>=middle).ToArray();double later2=second.Sum(t=>t.Net);add("Rentabilidade",later[5].Name,second.Length==0?"sem operações":Fmt.Signed(later2),later[5].Need,second.Length==0?ReadyState.Missing:result(later2>0),"Operações abertas na segunda metade do período fixado."+few);
   double best=rows.GroupBy(r=>r.Item1,StringComparer.OrdinalIgnoreCase).Select(g=>g.Sum(r=>r.Item2)).DefaultIfEmpty(0).Max(),largest=all.Select(t=>t.Of.Bought).DefaultIfEmpty(0).Max(),alone=Math.Min(net-Math.Max(0,best),net-largest);
   add("Rentabilidade",later[6].Name,all.Length==0?"sem operações":Fmt.Signed(alone),later[6].Need,all.Length==0?ReadyState.Missing:result(alone>0),"O pior dos dois casos."+few);
  }
  public static string Id(EvoItem i){int at=(i.Key??"").IndexOf('|');return at<0?"":i.Key.Substring(at+1);}
 }
}
