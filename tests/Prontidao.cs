using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Readiness. Everything here is made up: contracts, prices and results come from formulas.
 public partial class MainForm {
  static partial void ReadyTests(Dictionary<string,Action> to,FakeNet net){
   to["p1.1 prontidao estatistica"]=ReadyNumbers;to["p1.1 prontidao criterios"]=ReadyCriteria;to["p1.1 prontidao parada oportunista"]=ReadyStopping;to["p1.1 prontidao registro"]=ReadyRecord;to["p1.1 prontidao evidencias"]=ReadyEvidence;to["p1.1 prontidao janela"]=ReadyWindowTest;to["p1.1 prontidao fora do motor"]=ReadyApart;to["p1.1 prontidao validador"]=ReadyValidator;to["p1.1 prontidao mundos"]=ReadyWorlds;
  }
  static ReadyWindow RWindow(int attempt=1,string strategy="",double days=60){return new ReadyWindow{Id="j"+attempt,Chain=Chains.Bsc,Wallet=W,Strategy=strategy,Criteria=ReadyRules.Seal,Run=Run("600"),Start=Evo0,End=Evo0.AddDays(days),Attempt=attempt};}
  static EvoItem RTrade(int i,double hours,double net,string setup="Momentum",RunContext run=null,RunContext last=null){var at=Evo0.AddHours(hours);return new EvoItem{Key=W+"|p"+i,Wallet=W,Address=Coin(i),Symbol="T"+i,Strategy=setup,Opened=at,Closed=at.AddMinutes(20),Bought=5,Sold=5+net,Net=net,First=run??Run("600"),Last=last??run??Run("600"),Buys=1,Sells=1};}
  static ReadySum RSum(string key,double good,double total,double hours=1,string strategy=""){return new ReadySum{Key=key,Chain=Chains.Bsc,Strategy=strategy,Cohort=Run("600").Cohort,Build="600",At=Evo0.AddHours(hours),Good=good,Total=total};}
  // A window that has everything. Each test takes away one thing and looks at what changes.
  static ReadyInput RGood(int attempt=1){
   var w=RWindow(attempt);var x=new ReadyInput{Window=w,Now=w.End.AddHours(1),Cohort=w.Run.Cohort,Counts=true,Capital=300,LearningCohort=w.Run.Cohort,Time=new CohortTime{Id=w.Run.Cohort,ValidSeconds=1400*3600,BestSeconds=100*3600}};
   x.Items=Enumerable.Range(0,600).Select(i=>RTrade(i,1+i*2.35,i%3==0?-1:1.2)).ToArray();x.Hard=id=>{var t=x.Items.FirstOrDefault(i=>i.Key==W+"|"+id);return t==null?null:t.Net-.2;};
   x.Hours=Enumerable.Range(0,1440).Select(h=>new ObservedHour{Hour=Evo0.AddHours(h),Build="600",Cohort=w.Run.Cohort,UpSeconds=3600,ValidSeconds=3600}).ToArray();
   x.Facts=new[]{RSum(ReadyFeed.Reconciled,400,400),RSum(ReadyFeed.Reopened,8,8),RSum(ReadyFeed.ExitPrice,99000,100000),RSum(ReadyFeed.FallSeen,40,40),RSum(ReadyFeed.ScannerCoverage,950,1000),RSum(ReadyFeed.ScannerTime,930,1000),RSum(ReadyFeed.CostMatch,600,600)}.Concat(Enumerable.Range(0,1440).Select(h=>RSum(ReadyRules.Agent+W,3600,3600,h+.5))).ToArray();
   x.Creator=ca=>"criador de "+ca;x.Learning=new List<KeyValuePair<string,ModelNeed[]>>{new KeyValuePair<string,ModelNeed[]>("Pergunta",new[]{new ModelNeed{Name="Dias",Ok=true,Have="20",Want="14"}})};return x;
  }
  static ReadyState RState(ReadyVerdict v,string name){return v.Checks.Single(c=>c.Name==name).State;}
  static ReadySum[] RSwap(ReadySum[] all,string key,double good,double total){return all.Where(f=>f.Key!=key).Concat(total>0?new[]{RSum(key,good,total)}:new ReadySum[0]).ToArray();}

  static void ReadyNumbers(){
   foreach(var p in new[]{new[]{.975,1.959963985},new[]{.95,1.644853627},new[]{.995,2.575829304},new[]{.5,0},new[]{.01,-2.326347874},new[]{.9999,3.719016485}})Check(Math.Abs(ReadyMath.Normal(p[0])-p[1])<1e-6,"quantil "+p[0]+": "+ReadyMath.Normal(p[0]));
   Check(Math.Abs(ReadyMath.T(.975,29)-2.04523)<.0005&&Math.Abs(ReadyMath.T(.975,60)-2.00030)<.0005&&Math.Abs(ReadyMath.T(.999,40)-3.30688)<.005&&Math.Abs(ReadyMath.T(.975,10)-2.22814)<.0005&&Math.Abs(ReadyMath.T(.975,8)-2.30600)<.001&&Math.Abs(ReadyMath.T(.995,8)-3.35539)<.01,"t de Student: "+ReadyMath.T(.975,29)+" "+ReadyMath.T(.999,40));Check(Throws(()=>ReadyMath.Normal(1)),"confianca de 100% nao existe");
   Check(ReadyMath.Fall(new[]{3.0,-1,-2,5,-4})==4&&ReadyMath.Fall(new double[0])==0,"maior queda");
   double all=0,before=1;bool falls=true;for(int k=1;k<=100000;k++){double a=RWindow(k).Alpha;all+=a;falls&=a<before;before=a;}Check(falls,"cada tentativa exige mais");Check(all<ReadyRules.Alpha&&Math.Abs(RWindow(1).Alpha-.025)<1e-12,"por mais janelas que existam, o erro somado fica abaixo de 5%: "+all);
   Check(!ReadyMath.Least(new[]{Tuple.Create("a",1.0,5.0),Tuple.Create("b",1.0,5.0)},.025).HasValue,"dois contratos nao tem limite inferior");
  }

  static void ReadyCriteria(){
   var good=ReadyJudge.Of(RGood());Check(good.Title=="Critérios atendidos"&&good.Checks.All(c=>c.State==ReadyState.Meets),"tudo atendido: "+string.Join("; ",good.Checks.Where(c=>c.State!=ReadyState.Meets).Select(c=>c.Name+" "+c.State+" "+c.Have)));
   Check(good.Text.Contains("não aprova nada")&&ReadyVerdict.Constant.Contains("dinheiro real")&&good.Positions==600&&good.Contracts==600&&good.Assumed==0,"mesmo tudo atendido so pede revisao humana");
   Func<string,Action<ReadyInput>,ReadyState,string,bool> one=(name,change,state,title)=>{var x=RGood();change(x);var v=ReadyJudge.Of(x);bool ok=RState(v,name)==state&&v.Title==title;if(!ok)Console.WriteLine("       "+name+": "+RState(v,name)+", "+v.Text);return ok;};
   const string low="Dados insuficientes",no="Bloqueado";
   // The two answers about time never take the place of each other.
   Check(one("72 h seguidas",x=>x.Time.BestSeconds=71*3600,ReadyState.Missing,low)&&one("72 h acumuladas",x=>{x.Time.BestSeconds=71*3600;},ReadyState.Meets,low),"1400 h somadas nao viram 72 h seguidas");Check(one("72 h acumuladas",x=>{x.Time.ValidSeconds=50*3600;},ReadyState.Missing,low),"nem o contrario");Check(one("72 h seguidas",x=>{x.Time.BestSeconds=0;x.RunSeconds=73*3600;},ReadyState.Meets,"Critérios atendidos"),"o trecho em andamento tambem conta");Check(one("72 h seguidas",x=>x.Time=null,ReadyState.Missing,low),"sem registro e insuficiente");
   // Nothing received is insufficient, never zero and never approval.
   foreach(var k in ReadyFeed.Keys.Where(k=>k!=ReadyFeed.WriteFailure)){var x=RGood();x.Facts=RSwap(x.Facts,k,0,0);var v=ReadyJudge.Of(x);Check(v.Title==low&&v.Pending.Length==1&&v.Pending[0].Have=="sem medida"&&v.Blocks.Length==0,"sem "+k+": "+v.Text);}
   foreach(var k in new[]{ReadyFeed.ExitPrice,ReadyFeed.FallSeen,ReadyFeed.ScannerCoverage,ReadyFeed.ScannerTime}){var x=RGood();double total=x.Facts.Single(f=>f.Key==k).Total;x.Facts=RSwap(x.Facts,k,total*.8,total);var v=ReadyJudge.Of(x);Check(v.Title==no&&v.Blocks.Length==1,"80% em "+k+" bloqueia: "+v.Text);x.Facts=RSwap(x.Facts,k,1,1);Check(ReadyJudge.Of(x).Title==low,"um caso so de "+k+" nao basta");}
   Check(one("Conciliação das carteiras",x=>x.Facts=RSwap(x.Facts,ReadyFeed.Reconciled,399,400),ReadyState.Fails,no),"uma conciliacao errada em 400 bloqueia");Check(one("Conciliação das carteiras",x=>{x.Window=null;x.Counts=false;x.Facts=new[]{RSum(ReadyFeed.Reconciled,9,10)};},ReadyState.Fails,no),"e bloqueia tambem sem janela");Check(one("Conciliação das carteiras",x=>{x.Window=null;x.Counts=false;},ReadyState.Missing,low),"mas sem janela nada aprova");
   Check(one("Falhas de gravação resolvidas",x=>x.Facts=x.Facts.Concat(new[]{RSum(ReadyFeed.WriteFailure,2,3)}).ToArray(),ReadyState.Fails,no)&&one("Falhas de gravação resolvidas",x=>x.Facts=x.Facts.Concat(new[]{RSum(ReadyFeed.WriteFailure,3,3)}).ToArray(),ReadyState.Meets,"Critérios atendidos"),"falha sem solucao bloqueia");Check(one("Gravação das carteiras",x=>x.Fault="falha",ReadyState.Fails,no),"falha aberta agora");Check(one("Janela registrada antes",x=>x.Damage=new[]{"linha alterada"},ReadyState.Fails,no)&&one("Janela registrada antes",x=>x.Window.Lost=true,ReadyState.Fails,no),"registro danificado bloqueia");Check(one("Janela registrada antes",x=>x.Window.Criteria="1-outro",ReadyState.Missing,low),"criterios trocados depois nao julgam");
   Check(one("Base de aprendizado suficiente",x=>x.Learning=null,ReadyState.Missing,low)&&one("Base de aprendizado suficiente",x=>x.LearningCohort="outra",ReadyState.Missing,low)&&one("Base de aprendizado suficiente",x=>x.Learning[0].Value[0].Ok=false,ReadyState.Missing,low),"base de aprendizado");
   // The sample counts what is independent.
   Check(one("Operações independentes",x=>{foreach(var i in x.Items)i.Address=Coin(int.Parse(i.Symbol.Substring(1))%100);},ReadyState.Missing,low),"600 compras em 100 contratos sao 100 observacoes");Check(one("Operações independentes",x=>{for(int i=0;i<600;i++){x.Items[i].Opened=Evo0.AddMinutes(i*50);x.Items[i].Closed=x.Items[i].Opened.AddMinutes(9);}},ReadyState.Missing,low),"600 contratos em poucos dias nao bastam");
   Check(one("Sem intervenção manual",x=>x.Touches=x.Items.Take(7).Select(i=>new ReadyTouch{Wallet=W,Address=i.Address,At=i.Closed}).ToArray(),ReadyState.Missing,low)&&one("Sem intervenção manual",x=>x.Touches=x.Items.Take(6).Select(i=>new ReadyTouch{Wallet=W,Address=i.Address,At=i.Closed}).ToArray(),ReadyState.Meets,"Critérios atendidos"),"vendas manuais acima de 1%");
   // The money
   var lose=RGood();foreach(var i in lose.Items)i.Net=-i.Net;var bad=ReadyJudge.Of(lose);Check(bad.Title==no&&RState(bad,"Retorno líquido acima de zero")==ReadyState.Fails&&RState(bad,"Profit Factor líquido")==ReadyState.Fails&&bad.Net<0,"prejuizo bloqueia: "+bad.Text);
   Check(one("Não depende de uma operação",x=>{foreach(var i in x.Items)i.Net=-.1;x.Items[300].Net=500;},ReadyState.Fails,no),"um unico acerto nao carrega a estrategia");Check(one("Segunda metade positiva",x=>{foreach(var i in x.Items)i.Net=i.Opened<Evo0.AddDays(30)?2:-.3;},ReadyState.Fails,no),"so a primeira metade");Check(one("Maior queda",x=>x.Capital=5,ReadyState.Fails,no)&&one("Maior queda",x=>x.Capital=0,ReadyState.Missing,low),"queda sobre o capital");
   Check(one("Resultado com custos piores",x=>x.Hard=id=>-.1,ReadyState.Fails,no)&&one("Resultado com custos piores",x=>x.Hard=id=>null,ReadyState.Missing,low)&&one("Resultado com custos piores",x=>{var was=x.Hard;int n=0;x.Hard=id=>n++%5==0?null:was(id);},ReadyState.Missing,low),"custos piores");
   // One lucky day with many tokens is one observation.
   var day=RGood();foreach(var i in day.Items)i.Net=i.Opened.Date==Evo0.AddDays(10).Date?60:(int.Parse(i.Symbol.Substring(1))%2==0?.3:-.35);var clustered=ReadyJudge.Of(day);Check(RState(clustered,"Retorno líquido acima de zero")==ReadyState.Missing&&clustered.Net>0,"um dia bom com varios tokens nao prova nada: "+clustered.Text);
   // Each repetition needs more. The same data passes in the first window and not in a late one.
   Func<int,ReadyState> tried=k=>{var x=RGood(k);foreach(var i in x.Items)i.Net=int.Parse(i.Symbol.Substring(1))%5<2?-1:1.0;foreach(var i in x.Items)i.Net-=.077;return RState(ReadyJudge.Of(x),"Retorno líquido acima de zero");};Check(tried(1)==ReadyState.Meets&&tried(40)==ReadyState.Missing,"a tentativa 40 exige mais do que a primeira: "+tried(1)+" "+tried(40));
   // Other strategies, wallets and cohorts are other experiments.
   var mixed=RGood();mixed.Window.Strategy="Momentum";mixed.Items=mixed.Items.Concat(new[]{RTrade(9001,5,-5,"Narrativa"),RTrade(9002,5,-5,"Manual"),RTrade(9003,5,-5,null),RTrade(9004,-5,-5),RTrade(9005,1445,-5),RTrade(9006,5,-5,"Momentum",Run("600","p2"))}).ToArray();mixed.Items.Last().First.Cohort="outra";Check(ReadyJudge.Of(mixed).Positions==600,"so o que pertence a janela");
   foreach(var c in good.Checks.Concat(bad.Checks))Check(!string.IsNullOrEmpty(c.Need)&&!string.IsNullOrEmpty(c.Evidence)&&!string.IsNullOrEmpty(c.Have)&&!(c.Name+c.Have+c.Need+c.Evidence).Contains("NaN"),"criterio auditavel: "+c.Name);
   // The answer goes to the disk and comes back equal.
   var e=new HistoryEvent{Data=ReadyText.Data(RWindow(),bad)};var js=new System.Web.Script.Serialization.JavaScriptSerializer();e.Data=js.Deserialize<Dictionary<string,object>>(js.Serialize(e.Data));var back=ReadyText.Sealed(e);Check(back.Text==bad.Text&&back.Digest==bad.Digest&&back.Checks.Count==bad.Checks.Count&&back.Net.HasValue,"resposta guardada igual: "+back.Text);
   var rows=ReadyResult.Of(new[]{RTrade(1,1,1),RTrade(2,2,1,"Narrativa"),RTrade(3,3,1,"Momentum",Run("601")),RTrade(4,4,1,"Momentum",Run("600"),Run("601")),RTrade(5,5,1,"Momentum",Run("600","p2"))});Check(rows.Count(r=>r.Positions==1)==5&&rows.Count(r=>r.Positions==0)==2&&rows.Any(r=>r.Build=="600 e 601")&&rows.All(r=>r.Reading=="Descritivo"||r.Reading=="Insuficiente"),"resultados separados por versao, estrategia e coorte");
  }

  static void ReadyStopping(){
   // Before the end nothing of the result appears, good or bad.
   foreach(int day in new[]{1,20,59}){var x=RGood();x.Now=Evo0.AddDays(day);x.Items=x.Items.Where(i=>i.Opened<x.Now).ToArray();var v=ReadyJudge.Of(x);Check(v.Title=="Dados insuficientes"&&!v.Net.HasValue&&!v.Return.HasValue&&v.Checks.Where(c=>c.Area=="Rentabilidade").All(c=>c.State==ReadyState.Later&&c.Have=="oculto até o fim"),"dia "+day+": resultado oculto. "+v.Text);foreach(var i in x.Items)i.Net=-5;Check(ReadyJudge.Of(x).Checks.Select(c=>c.State+c.Have).SequenceEqual(v.Checks.Select(c=>c.State+c.Have)),"nem uma pista do parcial no dia "+day);}
   // Closing the program, switching the agent off or changing the rules after a profit leaves parts without observation.
   foreach(int day in new[]{20,40,50}){
    var stop=Evo0.AddDays(day);var x=RGood();x.Items=x.Items.Where(i=>i.Opened<stop).ToArray();x.Hours=x.Hours.Where(h=>h.Hour<stop).ToArray();x.Facts=x.Facts.Where(f=>f.At<stop).ToArray();var v=ReadyJudge.Of(x);Check(v.Title!="Critérios atendidos"&&RState(v,"Observação em todas as partes")==ReadyState.Missing&&RState(v,"Agente ligado em todas as partes")==ReadyState.Missing,"parar no dia "+day+" nao aprova: "+v.Text);
    x=RGood();x.Facts=x.Facts.Where(f=>!f.Key.StartsWith(ReadyRules.Agent)||f.At<stop).ToArray();Check(ReadyJudge.Of(x).Title=="Dados insuficientes","desligar so o agente no dia "+day+" tambem nao");
    x=RGood();foreach(var h in x.Hours.Where(h=>h.Hour>=stop))h.Cohort="outra";Check(ReadyJudge.Of(x).Title=="Dados insuficientes","mudar os parametros no dia "+day+" tambem nao");
   }
   // Losses can't be left out: open, without an end, ended under other rules or without a known cohort.
   foreach(var hide in new Action<EvoItem>[]{i=>{i.Open=true;i.Net=null;},i=>{i.Lost=true;i.Net=null;},i=>i.Last=Run("601","p2"),i=>i.First=new RunContext(),i=>i.Closed=Evo0.AddDays(68)}){var x=RGood();x.Now=x.Window.End.AddDays(8);foreach(var i in x.Items.Take(90))hide(i);var v=ReadyJudge.Of(x);Check(v.Assumed==90&&v.Net<x.Items.Skip(90).Sum(i=>i.Net.Value)-400&&v.Title=="Bloqueado","sem desfecho e perda total: "+v.Assumed+" "+v.Net);}
   var late=RGood();late.Items[599].Open=true;late.Items[599].Net=null;Check(!ReadyJudge.Due(late.Window,late.Items,late.Now)&&ReadyJudge.Due(late.Window,late.Items,late.Window.End.AddDays(7))&&RState(ReadyJudge.Of(late),"Profit Factor líquido")==ReadyState.Later,"espera o desfecho por sete dias, no maximo");late.Items[599].Open=false;late.Items[599].Net=-1;Check(ReadyJudge.Due(late.Window,late.Items,late.Now)&&!ReadyJudge.Due(late.Window,late.Items,late.Window.End.AddSeconds(-1)),"e nunca antes do fim");
   string a=ReadyJudge.Of(RGood()).Digest;var other=RGood();other.Items=other.Items.Reverse().ToArray();Check(a.Length==32&&ReadyJudge.Of(other).Digest==a,"a mesma amostra tem o mesmo resumo");other.Items[5].Net+=.01;Check(ReadyJudge.Of(other).Digest!=a,"e um centavo muda o resumo");

   // Why it matters. A strategy without any advantage, 2000 times: who may stop at the best day finds one that looks good far more often than who waits for the date written before.
   var r=new Random(11);int waits=0,stops=0;const int times=2000,days=60,daily=10;
   for(int k=0;k<times;k++){
    var rows=new List<Tuple<string,double,double>>();bool once=false;for(int d=0;d<days;d++){double sum=0;for(int i=0;i<daily;i++)sum+=r.Next(3)==0?2:-1;rows.Add(Tuple.Create("d"+d,sum,5.0*daily));if(d>=5&&!once)once=ReadyMath.Least(rows,.025)>0;}
    if(once)stops++;if(ReadyMath.Least(rows,.025)>0)waits++;
   }
   Console.WriteLine("       sem vantagem nenhuma: "+(100.0*waits/times).ToString("F1")+"% passam com data fixa, "+(100.0*stops/times).ToString("F1")+"% passariam parando no melhor dia");Check(waits<=times*.04&&stops>waits*4,"a data fixa segura o erro: "+waits+" e "+stops+" em "+times);
  }

  static void ReadyRecord(){
   string dir=Path.Combine(NewFolder(),"prontidao");var t=new DateTime(2026,5,1,12,0,0,DateTimeKind.Utc);var run=Run("600");Func<ReadyBook> open=()=>{var b=new ReadyBook(dir){Clock=()=>t,Who=()=>run};Check(b.Store.Flush(),"registro aberto");return b;};
   var book=open();book.Add(ReadyFeed.Reconciled,1,1);book.Add(ReadyFeed.Reconciled,0,1,"saldo");book.Step(t.AddHours(2));book.Close();Check(!Directory.Exists(dir)||Directory.GetFiles(dir).Length==0,"sem janela nada e gravado");Check(book.Session(Chains.Bsc,run.Cohort).Single().Total==2&&book.Session(Chains.Solana,run.Cohort).Length==0,"a sessao mostra o que mediu, por rede");
   Check(book.Refusal(Chains.Solana,W,"",60,run)!=null&&book.Refusal(Chains.Bsc,W,"",7,run)!=null&&book.Refusal(Chains.Bsc,W,"",60,new RunContext())!=null&&book.Refusal(Chains.Bsc,W,"",60,run)==null,"recusas do registro");
   var first=book.Register(Chains.Bsc,W,"Momentum",60,run);Check(first!=null&&book.Windows.Single().Attempt==1&&book.Windows[0].Start==t&&book.Windows[0].End==t.AddDays(60)&&book.Of(book.Windows[0]).Length==0,"a janela comeca agora, sem o passado");
   Check(book.Refusal(Chains.Bsc,W,"Momentum",90,run)!=null&&book.Refusal(Chains.Bsc,W,"",60,run)!=null&&book.Refusal(Chains.Bsc,W,"Narrativa",60,run)==null&&book.Refusal(Chains.Bsc,"Outra","Momentum",60,run)==null,"uma janela por experimento");bool refused=false;try{book.Register(Chains.Bsc,W,"",60,run);}catch(InvalidOperationException){refused=true;}Check(refused&&book.Windows.Length==1,"nem pelo caminho direto");
   Check(!typeof(ReadyBook).GetMethods().Concat(typeof(ReadyWindow).GetMethods()).Any(m=>Regex.IsMatch(m.Name,"Cancel|Delete|Remove|Extend|Stop|Abort",RegexOptions.IgnoreCase)),"nao existe caminho para encerrar, estender ou apagar");
   t=t.AddMinutes(30);book.Add(ReadyFeed.ExitPrice,50,60,"fonte parada",Chains.Bsc,"Momentum");book.Add(ReadyFeed.ExitPrice,1,60,"fonte parada",Chains.Bsc,"Narrativa");book.Add(ReadyFeed.ExitPrice,5,5,null,Chains.Solana);Check(book.Of(book.Windows[0]).Single().Total==60,"o que ainda nao foi gravado ja conta, so da rede e da estrategia da janela");book.Step(t);book.Store.Flush();Check(book.Store.Rows==1,"grava uma vez por hora: "+book.Store.Rows);
   book.Add(ReadyFeed.Reconciled,0,1,"saldo diferente");book.Step(t);book.Store.Flush();Check(book.Store.Rows==5,"uma falha do dinheiro e gravada na hora: "+book.Store.Rows);book.Touch(W,CA,t,run);
   run=Run("600","p2");t=t.AddHours(2);book.Add(ReadyFeed.ExitPrice,60,60);book.Step(t);book.Store.Flush();run=Run("600");Check(book.Of(book.Windows[0]).Where(s=>s.Key==ReadyFeed.ExitPrice).Sum(s=>s.Total)==60,"outra coorte nao entra");book.Close();
   // Closed and opened again
   book=open();var w=book.Windows.Single();var sums=book.Of(w);Check(w.Id==first.Text("janela")&&w.Strategy=="Momentum"&&w.Criteria==ReadyRules.Seal&&w.Run.Cohort==run.Cohort&&sums.Sum(s=>s.Total)==61&&sums.Any(s=>s.Why.ContainsKey("fonte parada"))&&book.Touches.Single().Address==CA,"reabrir preserva a janela e as evidencias");
   t=t.AddDays(-30);Check(book.Refusal(Chains.Bsc,"Outra","",60,run)!=null,"o relogio voltou: nao registra");t=w.End.AddDays(1);
   var answer=book.Close(w,ReadyText.Data(w,ReadyJudge.Of(new ReadyInput{Window=w,Now=t,Cohort=run.Cohort,Counts=true})),run);book.Store.Flush();Check(!book.Working&&book.ResultOf(w.Id)!=null,"resposta guardada");var again=answer.Data.ToDictionary(x=>x.Key,x=>x.Value);again["titulo"]="Critérios atendidos";book.Close(w,again,run);book.Store.Flush();Check(book.ResultOf(w.Id).Text("titulo")==answer.Text("titulo"),"a segunda resposta nao substitui a primeira");
   long rows=book.Store.Rows;book.Add(ReadyFeed.ExitPrice,60,60);book.Step(t.AddHours(3));book.Store.Flush();Check(book.Store.Rows==rows,"sem janela aberta nada mais e gravado");Check(book.Register(Chains.Bsc,W,"Momentum",60,run)!=null&&book.Windows.Last().Attempt==2&&book.Windows.Last().Alpha<book.Windows[0].Alpha,"a proxima e a tentativa 2");book.Close();
   string file=Directory.GetFiles(dir,"eventos-*").OrderBy(x=>x,StringComparer.Ordinal).First();string[] lines=File.ReadAllLines(file);
   // The end of a line cut by a crash is not a fraud. A changed line is.
   string last=Directory.GetFiles(dir,"eventos-*").OrderBy(x=>x,StringComparer.Ordinal).Last();var whole=File.ReadAllBytes(last);File.AppendAllText(last,"{\"hash\":\"abc");book=open();Check(book.Damage.Length==0&&book.Windows.Length==2,"queda no meio da gravacao: "+string.Join(" ",book.Store.Problems));book.Close();File.WriteAllBytes(last,whole);
   File.WriteAllLines(file,lines.Select(l=>l.Replace("\"tentativa\":1","\"tentativa\":0")).ToArray());book=open();Check(book.Damage.Length>0&&book.Refusal(Chains.Bsc,"Outra","",60,run)!=null,"linha alterada e percebida e impede novos registros");book.Close();
   // The file deleted: the copy of the permanent history remembers the attempt.
   foreach(var x in Directory.GetFiles(dir))File.Delete(x);book=open();Check(book.Windows.Length==0,"arquivo apagado");book.Confer(new[]{first});Check(book.Windows.Single().Lost&&!book.Working,"a copia do historico permanente denuncia");t=t.AddDays(1);Check(book.Register(Chains.Bsc,W,"",60,run)!=null&&book.Windows.Last().Attempt==2,"e a tentativa apagada continua contando");book.Close();
   Directory.Delete(Path.GetDirectoryName(dir),true);
   // A reconciliation speaks of a wallet, not of a strategy. The one of the window counts with any strategy, and the one of another wallet never does.
   foreach(string setup in new[]{"","Momentum"}){
    string at=Path.Combine(NewFolder(),"prontidao");t=new DateTime(2026,5,1,12,0,0,DateTimeKind.Utc);book=new ReadyBook(at){Clock=()=>t,Who=()=>run};book.Store.Flush();book.Register(Chains.Bsc,W,setup,60,run);w=book.Windows.Single();t=t.AddMinutes(5);string label=setup==""?"todas":setup;
    Func<ReadyCheck> money=()=>ReadyJudge.Of(new ReadyInput{Window=w,Now=t,Cohort=run.Cohort,Counts=true,Facts=book.Of(w)}).Checks.Single(c=>c.Name=="Conciliação das carteiras");
    for(int i=0;i<30;i++)book.Add(ReadyFeed.Reconciled,1,1,null,Chains.Bsc,W);book.Add(ReadyFeed.Reconciled,0,1,"saldo",Chains.Bsc,"Outra");Check(book.Of(w).Sum(s=>s.Total)==30&&money().State==ReadyState.Later,label+": conta a carteira da janela, e a falha de outra nao entra");
    book.Add(ReadyFeed.Reconciled,1,1);Check(book.Of(w).Sum(s=>s.Total)==31,label+": sem carteira, vale para o programa inteiro");
    book.Add(ReadyFeed.Reconciled,0,1,"saldo",Chains.Bsc,W);Check(money().State==ReadyState.Fails,label+": a falha da carteira da janela bloqueia");book.Step(t,true);book.Close();
    book=new ReadyBook(at){Clock=()=>t,Who=()=>run};book.Store.Flush();Check(book.Of(w).Sum(s=>s.Total)==32&&money().State==ReadyState.Fails,label+": e continua depois de reabrir");book.Close();Directory.Delete(Path.GetDirectoryName(at),true);
   }
  }

  static void ReadyEvidence(){
   P11Clean();try{using(var f=Open(NewFolder())){
    foreach(var x in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer,f.chainTimer})x.Stop();f.HealthHeartbeat("Inicio");Check(f.journal.Store.Flush(),"diario");string cohort=f.journal.Now.Cohort;Check(cohort!=""&&f.ready!=null,"pagina pronta e coorte conhecida");
    foreach(var k in ReadyFeed.Keys)ReadyFeed.Tell(k,1,2,"motivo de teste");System.Threading.Tasks.Parallel.For(0,200,i=>ReadyFeed.Tell(ReadyFeed.ExitPrice,1,1));var seen=f.ready.Session(Chains.Bsc,cohort);Check(seen.Length==8&&seen.Single(s=>s.Key==ReadyFeed.ExitPrice).Total==202&&seen.All(s=>s.Build==BuildNumber),"as oito evidencias chegam, de qualquer thread");
    var v=f.ReadyOf(null,DateTime.UtcNow,new EvoItem[0]);Check(v.Title=="Bloqueado"&&v.Checks.All(c=>c.State!=ReadyState.Meets),"sem janela nada aprova, e uma falha do dinheiro bloqueia: "+v.Text);
    // The time of the agent counts only with the automatic trades on, and a jump of the clock is not time.
    var t=DateTime.UtcNow;f.readyClock=()=>t;f.autoPaper.Checked=false;f.readyBeat=DateTime.MinValue;Action<double> step=s=>{t=t.AddSeconds(s);f.ReadyTick(t);};Func<double> on=()=>f.ready.Session(Chains.Bsc,cohort).Where(s=>s.Key.StartsWith(ReadyRules.Agent)).Sum(s=>s.Good);
    step(1);step(1);Check(on()==0,"agente desligado nao conta");f.autoPaper.Checked=true;int wallets=f.ActiveBookNames().Length;for(int i=0;i<5;i++)step(1);Check(Math.Abs(on()-5*wallets)<1e-6,"segundos com o agente ligado: "+on());step(7200);Check(Math.Abs(on()-5*wallets)<1e-6,"salto do relogio nao vira tempo");step(1);f.storageFault=true;step(1);Check(Math.Abs(on()-6*wallets)<1e-6,"sem gravacao o agente nao esta ligado");f.storageFault=false;
    // The limit of fall of the agent stops the purchases of a wallet for good. The time goes on and nothing is observed.
    var poor=f.books[f.ActiveBookNames()[0]];double cash=poor.Cash;poor.HighWater=100;poor.Cash=86;Check(!f.ReadyStuck(f.ActiveBookNames()[0]),"queda de 14% ainda compra");poor.Cash=84;Check(f.ReadyStuck(f.ActiveBookNames()[0]),"queda de 16% parou as compras");double was=on();step(1);Check(Math.Abs(on()-was-(wallets-1))<1e-6&&f.ready.Session(Chains.Bsc,cohort).Any(s=>s.Why.ContainsKey("limite de queda")),"o tempo parado nao conta como agente ligado");poor.Cash=cash;poor.HighWater=0;
    // Who created the token is written at the purchase, once, and only for a window. A service is not a creator.
    string maker="0x"+new string('7',40),name=f.ActiveBookNames()[0];Func<string,string,object[]> buy=(ca,side)=>new object[]{name,side,ca,"","",1,1,5,5,null,null,"Momentum","",DateTime.UtcNow};var token=Quote(PoolA,1);token.Creator=maker;f.tokens[CA]=token;f.ReadySold(buy(CA,Ledger.Purchase));f.ready.Store.Flush();Check(f.ready.CreatorOf(CA)==null,"sem janela nada e gravado");
    f.ready.Clock=()=>t;f.readyConferred=true;Check(f.ReadyRegister(name,"",60)!=null,"janela para os criadores");f.ReadySold(buy(CA,Ledger.Purchase));token.Creator="0x"+new string('8',40);f.ReadySold(buy(CA,Ledger.Purchase));f.ReadySold(buy(Coin(77),Ledger.Purchase));f.ready.Store.Flush();Check(f.ready.CreatorOf(CA)==maker&&f.ready.CreatorOf(Coin(77))==null&&f.ready.CreatorOf(null)==null,"vale o criador conhecido na primeira compra");
    const string service="0x000000000000000000000000000000000000dead";f.ready.Creator(Coin(78),service,t,f.journal.Now);f.ready.Creator(Coin(79),"",t,f.journal.Now);f.ready.Store.Flush();Check(f.ready.CreatorOf(Coin(78))==null&&f.ready.CreatorOf(Coin(79))==null,"servico ou vazio nao e criador");f.closing=true;
   }}finally{P11Clean();}
  }

  // A demonstration for the pictures: one window that ended and one that is running.
  void DemoReady(){
   HealthHeartbeat("Inicio");journal.Store.Flush();DemoEvolution(12,8);portfolioView.SelectedItem=PortfolioRules.Shared;var now=DateTime.UtcNow;var t=now.AddDays(-80);readyClock=()=>t;ready.Clock=()=>t;var run=journal.Now;ready.Store.Flush();
   ready.Register(Chains.Bsc,PortfolioRules.Shared,"Momentum",60,run);var w=ready.Windows.Single();t=w.End.AddDays(1);ready.Close(w,ReadyText.Data(w,ReadyJudge.Of(new ReadyInput{Window=w,Now=t,Cohort=run.Cohort,Counts=true})),run);ready.Store.Flush();
   t=now.AddDays(-9);ready.Register(Chains.Bsc,PortfolioRules.Shared,"",60,run);foreach(var f in new[]{RSum(ReadyFeed.Reconciled,34,34),RSum(ReadyFeed.Reopened,3,3),RSum(ReadyFeed.ExitPrice,88000,90000),RSum(ReadyFeed.ScannerCoverage,310,420)})ready.Add(f.Key,f.Good,f.Total,f.Good<f.Total?"fonte sem resposta":null);t=now;readyClock=()=>DateTime.UtcNow;ready.Clock=()=>DateTime.UtcNow;
  }

  static void ReadyWindowTest(){
   P11Clean();string dir=NewFolder(),id;try{
    using(var f=Open(dir)){
     foreach(var x in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer,f.chainTimer})x.Stop();f.HealthHeartbeat("Inicio");Check(f.journal.Store.Flush(),"diario");f.autoPaper.Checked=true;string wallet=f.ActiveBookNames()[0];f.portfolioView.SelectedItem=wallet;var start=DateTime.UtcNow.AddDays(-61);var t=start;f.readyClock=()=>t;
     f.Go("Diagnósticos",7);f.RenderReady();Check(f.readyChecks.RowCount==20&&f.readyWindows.RowCount==0&&f.readyResults.RowCount==2&&f.readyNote.Text.Contains("dinheiro real"),"tela sem janela: "+f.readyChecks.RowCount+" "+f.readyResults.RowCount);
     string before=State(f),key=f.ReplayKey();decimal size=f.amount.Value;Check(f.ReadyRefusal("Conservador"==wallet?"Agressivo":"Conservador","",60)!=null||f.ActiveBookNames().Length>1,"carteira que o agente nao usa");
     f.ReadyTick(t);var limit=DateTime.UtcNow.AddSeconds(20);while(!f.readyConferred&&DateTime.UtcNow<limit){t=t.AddMinutes(2);f.ReadyTick(t);Wait(System.Threading.Tasks.Task.Delay(20));}var w=f.ReadyRegister(wallet,"",60);Check(w!=null&&w.Attempt==1&&w.Run.Cohort==f.journal.Now.Cohort,"janela registrada");id=w.Id;Check(f.ReadyRegister(wallet,"Momentum",60)==null&&f.ready.Windows.Length==1,"uma por vez");
     Check(f.journal.Store.Flush()&&f.journal.Read(new HistoryFilter{Types=new[]{ReadyBook.Opened}}).Single().Text("janela")==id,"copia no historico permanente");
     // The trades of the period, in the wallet and in the journal, with the cohort of the window.
     int trades=0;var book=f.books[wallet];for(int d=1;d<=59;d++)for(int i=0;i<9;i++){var at=start.AddDays(d).AddMinutes(i*150);double net=i%3==0?-1:1.3;string ca=Coin(500000+trades),pos="r"+trades++;book.History.Add(new Trade{Side=Ledger.Purchase,Address=ca,Symbol="R"+i,Amount=5,Time=at.ToLocalTime(),Strategy="Momentum",Engine=ObservationResearch.CurrentEngine,PositionId=pos});book.History.Add(new Trade{Side="Venda virtual",Address=ca,Symbol="R"+i,Amount=5+net,Pnl=net,OutcomePnl=net,Time=at.AddMinutes(20).ToLocalTime(),Strategy="Momentum",Engine=ObservationResearch.CurrentEngine,PositionId=pos});}
     f.HistoryTrades();Check(f.journal.Store.Flush(),"diario com as operacoes");Wait(f.ReadEvolution());while(f.evoReading&&DateTime.UtcNow<limit)Wait(System.Threading.Tasks.Task.Delay(20));Wait(f.ReadEvolution());before=State(f);t=start.AddDays(40);f.readyStamp=null;f.RenderReady();
     Func<string,string> cell=name=>f.readyChecks.Rows.Cast<DataGridViewRow>().Where(r=>Convert.ToString(r.Cells[1].Value)==name).Select(r=>Convert.ToString(r.Cells[3].Value)).Single();Check(cell("Retorno líquido acima de zero")=="oculto até o fim"&&f.readyResults.RowCount==3,"resultado oculto na janela em andamento");Check(f.ready.ResultOf(id)==null,"nada e julgado antes");
     t=w.End.AddMinutes(5);for(int i=0;i<100&&f.ready.ResultOf(id)==null;i++){t=t.AddMinutes(1);f.ReadyTick(t);f.ready.Store.Flush();Wait(System.Threading.Tasks.Task.Delay(30));}Check(f.readyLearned!=null&&f.readyLearned.Count==ModelTarget.All.Length&&f.readyWaits<100,"a base de aprendizado foi lida antes do julgamento");Check(f.ready.Store.Flush()&&f.ready.ResultOf(id)!=null,"julgada sozinha no fim");var e=f.ready.ResultOf(id);var v=ReadyText.Sealed(e);Check(v.Positions==trades&&v.Assumed==0&&v.Net>0&&v.Digest.Length==32&&v.Title=="Dados insuficientes"&&RState(v,"Observação em todas as partes")==ReadyState.Missing,"lucro sem observacao comprovada nao aprova: "+v.Positions+" "+v.Text);
     f.readyStamp=null;f.RenderReady();Check(f.readyWindows.RowCount==1&&cell("Retorno líquido acima de zero").StartsWith("+")&&Convert.ToString(f.readyWindows.Rows[0].Cells[6].Value)=="Dados insuficientes","o resultado aparece no fim: "+cell("Retorno líquido acima de zero"));
     Check(State(f)==before&&f.ReplayKey()==key&&f.amount.Value==size&&f.queues.Count==0,"carteiras, filas e parametros iguais");
     string stage=NewFolder();f.ReadyExport(stage);string text=File.ReadAllText(Path.Combine(stage,"prontidao.txt"));Check(text.Contains(id)&&text.Contains("dinheiro real")&&!text.Contains("NaN")&&File.ReadAllLines(Path.Combine(stage,"prontidao_resultados.csv")).Length==2,"exportacao");Directory.Delete(stage,true);var reports=new List<StudyReport>();f.ReadyReport(reports);Check(reports.Single().Text.Contains("JANELA nº 1"),"relatorio");f.closing=true;
    }
    // Opened again: the answer is the same, even after the trades change.
    using(var f=Open(dir)){foreach(var x in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer,f.chainTimer})x.Stop();Check(f.ready.Store.Flush(),"registro lido");var w=f.ready.Windows.Single();string was=f.ready.ResultOf(id).Text("resumo_operacoes");foreach(var b in f.books.Values)b.History.Clear();var v=f.ReadyOf(w,DateTime.UtcNow,f.EvoItems(w.Wallet));Check(v.Digest==was&&v.Positions>0&&!f.ready.Working,"resposta gravada nao e refeita");f.closing=true;}
   }finally{P11Clean();}
  }

  // No file of the engine knows this page, and no text of the page speaks of a percentage of readiness.
  static void ReadyApart(){
   string src=new[]{"src",Path.Combine("..","src")}.FirstOrDefault(Directory.Exists);if(src==null){Console.WriteLine("  sem a pasta src: conferido so no repositorio");return;}var name=new Regex(@"\bReady(Book|Judge|Verdict|Rules|Window|Input|State|Check|Result|Text|Math|Trade)\b");int looked=0;
   foreach(var file in Directory.GetFiles(src,"*.cs")){string n=Path.GetFileName(file);if(n.StartsWith("23",StringComparison.Ordinal)&&n.Contains("Prontidao"))continue;looked++;Check(!name.IsMatch(File.ReadAllText(file)),"o motor nao le a prontidao: "+n);}Check(looked>100,"arquivos conferidos: "+looked);
   foreach(var v in new[]{ReadyJudge.Of(RGood()),ReadyJudge.Of(new ReadyInput())})Check(!Regex.IsMatch(v.Title+v.Text,@"\d+\s*%"),"sem percentual de prontidao");
   var mine=string.Concat(Directory.GetFiles(src,"23*Prontidao*.cs").Select(File.ReadAllText));foreach(var verb in new[]{"autoPaper.Checked=","BuyCore(","SellCore(","amount.Value=","Privat","queues"})Check(!mine.Contains(verb),"a pagina nao age: "+verb);
  }
 }
}
