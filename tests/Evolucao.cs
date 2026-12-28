// Comparacao de versoes, relatorio de evolucao, tamanho de entrada e medidas novas das rejeicoes. So dados ficticios.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> TestsEvolucao(){return new Dictionary<string,Action>{{"evolucao rejeicoes R3",AfterRefusal},{"evolucao intervalos",Intervals},{"evolucao posicoes",EvoPositions},{"evolucao leituras",EvoReadings},{"evolucao tamanho",EvoSize},{"evolucao atribuicao",EvoOwners},{"evolucao na janela",EvoWindow},{"evolucao desempenho",EvoSpeed}};}

  sealed class FakeHistory:IHistory {
   public List<HistoryEvent> Events=new List<HistoryEvent>();public VersionMark[] MarkList=new VersionMark[0];public CohortTime[] CohortList=new CohortTime[0];
   public IEnumerable<HistoryEvent> Read(HistoryFilter f){return Events.Where(f.Has);}public VersionMark[] Marks{get{return MarkList;}}public CohortTime[] Cohorts{get{return CohortList;}}public RunContext Now{get{return new RunContext();}}public ObservedHour[] Watched=new ObservedHour[0];public ObservedHour[] Observed{get{return Watched;}}
  }
  static readonly DateTime Evo0=new DateTime(2026,3,2,12,0,0,DateTimeKind.Utc);
  static string Coin(int i){return "0x"+i.ToString("x").PadLeft(40,'0');}
  static RunContext Run(string build,string config="p1",string engine="V9"){return new RunContext{Build=build,Engine=engine,Config=config,Cohort=engine+"-"+config,Session="s"+build};}
  static int fact;
  static OperationFact Fact(bool buy,int coin,double hours,double amount,RunContext run,double? pnl=null,double? whole=null,string id=null,string setup="Momentum"){fact++;return new OperationFact{Id="f"+fact,PositionId=id??"p"+coin,Wallet=W,Symbol="T"+coin,Address=Coin(coin),Strategy=setup,Run=run,At=Evo0.AddHours(hours),Buy=buy,Final=whole.HasValue,Amount=amount,Pnl=pnl,PositionPnl=whole,Costs=.2,DelayMs=buy?1200:(double?)null,QuoteAgeMs=900};}
  // n positions of one version, one every two hours, each in its own contract.
  static IEnumerable<OperationFact> Series(int first,int n,double start,RunContext run,Func<int,double> net,double amount=5,string setup="Momentum"){for(int i=0;i<n;i++){double r=net(i);yield return Fact(true,first+i,start+i*4,amount,run,null,null,null,setup);yield return Fact(false,first+i,start+i*4+1,amount+r,run,r,r,null,setup);}}
  static List<EvoGroup> Grouped(IEnumerable<OperationFact> facts,EvoKind kind,Func<EvoKind,string,Watched> watch=null){return Evolution.Groups(Evolution.Items(facts,null,null),kind,W,watch??((k,n)=>Seen(0,240)));}
  // hours watched from one moment on, with the part of each one in which the services worked. every = one hour in how many.
  static Watched Seen(int start,int hours,double valid=1,int every=1,int falls=0){return Watched.Of(Enumerable.Range(0,hours).Where(h=>h%every==0).Select(h=>new WatchedHour{Hour=Evo0.AddHours(start+h),Up=3600,Valid=3600*valid,Interruptions=h==0?falls:0}));}
  static EvoComparison Versus(IEnumerable<OperationFact> facts,EvoKind kind=EvoKind.Build){var g=Grouped(facts,kind);return Evolution.Compare(g.Last(),Evolution.Previous(g,g.Last()));}

  static void AfterRefusal(){
   // The peak is a fact, not a gain: the fixed strategy leaves at the confirmed target, long before the top.
   var a=Case();Walk(a,m=>m<10?1:m<30?1.8:m<40?4:1.1);var r=RejectionRecord.Of(a,Rej0);Check(r.Peak==300&&r.PeakMin==30&&r.PeakNet>200&&r.ResultBy=="alvo"&&r.ResultMin==10.5&&r.Result<80&&r.Result>=30,"sai no alvo confirmado, nao no topo: "+r.Peak+" "+r.Result+" "+r.ResultBy);
   Check(r.EntryViable=="sim"&&r.ExitViable=="sim"&&r.CostPct>2&&r.ImpactPct>0&&r.SlipPct>0&&r.StartVolume>0&&r.TopVolume==20000&&r.LowLiquidity==50000,"custos e liquidez medidos");
   var s=Case();Walk(s,m=>m<10?1:.4);r=RejectionRecord.Of(s,Rej0);Check(r.ResultBy=="stop"&&r.Result<-60&&r.ResultMin==10&&Math.Abs(r.Low.Value+60)<.001,"o stop usa a cotacao que o acionou, nao o limite: "+r.Result);
   var e=Case();Walk(e,m=>1.12);r=RejectionRecord.Of(e,Rej0);Check(r.ResultBy=="prazo"&&r.ResultMin==120&&r.Result>0&&r.Result<12,"prazo de duas horas, com custos: "+r.Result);
   var d=Case();Walk(d,m=>m<20?1:.0000001,m=>m<20?50000:.05);r=RejectionRecord.Of(d,Rej0);Check(r.Result<=-20&&r.ExitViable!="desconhecida"&&r.LowLiquidity<1,"pool esvaziado: "+r.ResultBy+" "+r.Result);
   var same=Case();Walk(same,m=>1,m=>m<20?50000:.05);r=RejectionRecord.Of(same,Rej0);Check(r.ResultBy=="pool esvaziado"&&r.Result==-100&&r.ExitViable=="não","liquidez retirada com preco igual perde tudo");
   // Without the tax at the refusal there is no strategy result, even when it is learned later. A light study has none either.
   var late=Case(false);Rejections.Learn(late,Safe(Quote(PoolA,1)),Rej0.AddMinutes(2));Walk(late,m=>m<10?1:1.8);r=RejectionRecord.Of(late,Rej0);Check(!r.Result.HasValue&&r.Free>30&&r.EntryViable=="desconhecida"&&!r.CostPct.HasValue,"imposto tardio nao reconstroi a entrada");
   var light=Case(true,true,"Nenhum perfil: Momentum nao confirmado",true);foreach(double m in new[]{5.5,15.5,30.5,61,121})Feed(light,At(m,1.8));light.Apply(null,Rej0.AddMinutes(126));Check(!RejectionRecord.Of(light,Rej0).Result.HasValue,"acompanhamento leve nao simula saida");
   var hole=Case();Walk(hole,m=>m<10?1:1.8,null,m=>m>4&&m<8);Check(RejectionRecord.Of(hole,Rej0).ResultGap,"intervalo sem preco fica marcado");
   var spike=Case();Walk(spike,m=>m<10||m>12?1:15);r=RejectionRecord.Of(spike,Rej0);Check(r.Peak<1&&r.SpikeMin==10&&r.Value==RejectionKind.Extreme&&Rejections.Name(r.Value)=="Movimento extremo sem execução viável","extremo nao vira alta maxima: "+r.Peak);
   Check(r.Cells().Length==RejectionRecord.Header.Split(',').Length,"colunas");
   Check(new[]{RejectionKind.Correct,RejectionKind.Security,RejectionKind.Hypothetical,RejectionKind.Executable,RejectionKind.Extreme,RejectionKind.Missing,RejectionKind.Inconclusive}.Select(Rejections.Name).SequenceEqual(new[]{"Rejeição correta","Risco de segurança","Oportunidade perdida","Oportunidade potencialmente executável","Movimento extremo sem execução viável","Dados insuficientes","Resultado inconclusivo"}),"as sete classes pedidas");
   // Filters
   Check(Rejections.Filter("Nenhum perfil: Volume 5m abaixo de 150")==Rejections.Filter("Volume 5m abaixo de 500")&&Rejections.Filter("Nenhum perfil: Volume 5m nao verificado")!=Rejections.Filter("Volume 5m abaixo de 500")&&Rejections.Filter("Permissoes nao verificadas: mint, blacklist")==Rejections.Filter("Permissoes nao verificadas: cannot_sell_all"),"o mesmo filtro com outro numero");
   Check(Rejections.Protects("Nenhum perfil: Liquidez abaixo de 3000")&&Rejections.Protects("Permissoes nao verificadas: mint")&&Rejections.Protects("Distribuicao insuficiente: Top EOA 44%")&&Rejections.Protects("Falha de fonte GoPlus")&&!Rejections.Protects("Nenhum perfil: Momentum nao confirmado")&&!Rejections.Protects("Nenhum perfil: Oportunidade abaixo de 35"),"seguranca separada de mercado");
   Func<int,string,double,RejectionRecord> rec=(i,why,result)=>new RejectionRecord{Id="x"+i,CA=Coin(i),Pair=PoolA,Dex=Dex,Reason=why,Kind=(result>0?RejectionKind.Hypothetical:RejectionKind.Correct).ToString(),Result=result,Peak=result>0?50:3,Started=Rej0};
   var rows=FilterRow.Of(Enumerable.Range(0,40).Select(i=>rec(i,"Nenhum perfil: Momentum nao confirmado",i%4==0?-20:25)).Concat(Enumerable.Range(100,40).Select(i=>rec(i,"Permissoes nao verificadas: mint",i%4==0?-20:25))).Concat(Enumerable.Range(200,40).Select(i=>rec(i,"Nenhum perfil: Oportunidade abaixo de 35",i%4==0?20:-25))).Concat(Enumerable.Range(300,9).Select(i=>rec(i,"Nenhum perfil: Market cap abaixo do minimo",40))));
   Func<string,FilterRow> of=n=>rows.Single(x=>x.Name==n);Check(of("Momentum não confirmado").Reading.StartsWith("Merece")&&of("Momentum não confirmado").Lost==30&&of("Momentum não confirmado").LostPct==75,"filtro de mercado com resultado positivo vira hipotese");
   Check(of("Permissões do contrato não verificadas").Protects&&of("Permissões do contrato não verificadas").Reading.Contains("não é motivo"),"o mesmo resultado em filtro de seguranca nunca pede para afrouxar");Check(of("Oportunidade abaixo do mínimo").Reading.StartsWith("Evitou")&&rows.Single(x=>x.Pools==9).Reading.StartsWith("Dados insuficientes"),"perdas evitadas e amostra pequena");
   Func<double,string> untaxed=v=>FilterRow.Of(Enumerable.Range(0,40).Select(i=>{var x=rec(i,"Nenhum perfil: Volume 5m abaixo de 150",-1);x.Result=null;x.Free=v+i%3;return x;})).Single().Reading;Check(untaxed(-30).StartsWith("Evitou perdas nesta amostra, mesmo")&&untaxed(20).StartsWith("Sem conclusão"),"sem imposto, o melhor caso so serve para dizer que houve perda");
   var many=FilterRow.Of(Enumerable.Range(0,60).Select(i=>{var x=rec(7,"Nenhum perfil: Momentum nao confirmado",25);x.Pair="0x"+i;return x;}));Check(many[0].Mean.N==1&&!many[0].Mean.Low.HasValue&&many[0].Reading=="Sem diferença conclusiva","sessenta pools de um so contrato nao provam nada");
  }

  static void Intervals(){
   var a=Sampling.Mean(Enumerable.Range(1,9).Select(i=>new KeyValuePair<string,double>("c"+i,i)),95);Check(a.Value==5&&a.N==9&&Math.Abs(a.Error.Value-.9129)<.001&&Math.Abs(a.High.Value-7.105)<.02,"media de 1 a 9: "+a.Low+" "+a.High);
   Check(Math.Abs(Sampling.T(9,95)-2.262)<.01&&Math.Abs(Sampling.T(19,99)-2.861)<.01&&Math.Abs(Sampling.T(1000,95)-1.962)<.003,"quantis de t: "+Sampling.T(9,95)+" "+Sampling.T(19,99));
   var twice=Sampling.Mean(Enumerable.Range(1,9).SelectMany(i=>new[]{new KeyValuePair<string,double>("c"+i,i),new KeyValuePair<string,double>("C"+i,i)}),95);Check(twice.N==9&&twice.Value==5&&Math.Abs(twice.Error.Value-a.Error.Value)<1e-9,"o mesmo contrato repetido nao aumenta a certeza");
   Check(!Sampling.Mean(new[]{new KeyValuePair<string,double>("a",1),new KeyValuePair<string,double>("b",2)},95).Low.HasValue&&!Sampling.Mean(new KeyValuePair<string,double>[0],95).Value.HasValue&&!Sampling.Ratio(new[]{Tuple.Create("a",1.0,0.0)},95).Value.HasValue,"amostra minima e divisao por zero");
  }

  static void EvoPositions(){
   // Bought in build 1, half sold in build 1, the rest in build 2. Another opened in 1 is still open; a third has no purchase; a fourth has no end; one event comes twice.
   var a=Run("1");var b=Run("2");var twice=Fact(false,1,2,4,a,1.5);var facts=new List<OperationFact>{Fact(true,1,1,5,a),twice,Fact(false,1,30,2,b,-.5,1),Fact(true,2,3,5,a),Fact(false,2,31,1,b,-1),Fact(false,3,4,6,a,1,1),Fact(true,4,5,5,a),Fact(true,5,6,5,a),Fact(false,5,7,7,a,2,2),Fact(true,6,40,5,b),Fact(false,6,41,3,b,-2,-2),twice};
   var live=new Dictionary<string,double?>{{W+"|p2",3.5}};var items=Evolution.Items(facts,live,null);Check(items.Count==6&&items.Count(i=>i.Done)==3&&items.Count(i=>i.Open)==1&&items.Count(i=>i.Lost)==1&&items.Count(i=>i.NoEntry)==1,"cada situacao em um lugar: "+items.Count);
   var one=items.Single(i=>i.Key.EndsWith("p1"));Check(one.Sells==2&&one.Net==1&&one.Percent==20&&one.Costs.HasValue&&Math.Abs(one.Costs.Value-.6)<1e-9,"venda parcial entra uma vez, mesmo com o evento repetido: "+one.Sells);
   var open=items.Single(i=>i.Open);Check(open.Realized==-1&&Math.Abs(open.Unrealized.Value-(3.5+1-5+1))<1e-9&&!open.Net.HasValue,"aberta separa realizado e nao realizado: "+open.Unrealized);
   var g=Evolution.Groups(items,EvoKind.Build,W,null);var g1=g.Single(x=>x.Name=="1");var g2=g.Single(x=>x.Name=="2");Check(g1.Closed.Length==1&&g2.Closed.Length==1&&g1.Crossed==1&&g2.Crossed==1&&g1.Open==1&&g1.Lost==1&&g1.NoEntry==1,"a que atravessou a atualizacao nao conta para nenhuma das duas");
   Check(g1.Realized==4.5&&g2.Realized==-3.5&&g1.Realized+g2.Realized==facts.Distinct().Sum(f=>f.Pnl??0),"cada venda fica na versao que vendeu e a soma fecha: "+g1.Realized+" "+g2.Realized);
   Check(Math.Abs(g1.Coverage.Value-100.0/3)<.001,"cobertura conta o que falta: "+g1.Coverage);
   // The two builds share engine and parameters: for the cohort the same position is whole.
   var c=Evolution.Groups(items,EvoKind.Cohort,W,null).Single();Check(c.Closed.Length==3&&c.Crossed==0,"na mesma coorte a posicao continua inteira");Check(Evolution.Groups(items,EvoKind.Engine,W,null).Single().Closed.Length==3&&Evolution.Groups(items,EvoKind.Strategy,W,null).Single().Closed.Length==3,"motor e estrategia");
   Check(Evolution.Groups(items,EvoKind.Build,"outra",null).Count==0,"carteiras nunca se somam");
   // Percentages: +100% of 1 and -10% of 9 is a gain of 1% of the money, not 90%.
   var mix=Grouped(new[]{Fact(true,1,1,1,a),Fact(false,1,2,2,a,1,1),Fact(true,2,3,9,a),Fact(false,2,4,8.1,a,-.9,-.9)},EvoKind.Build).Single();var row=Evolution.Compare(mix,mix).Rows.Single(r=>r.Key=="retorno");Check(row.Now=="+1.0%","percentuais nao se somam: "+row.Now);
   // Without a number of position: contract and order.
   var old=new[]{Fact(true,8,1,5,a,null,null,""),Fact(false,8,2,6,a,1,1,""),Fact(true,8,3,5,a,null,null,""),Fact(false,8,4,4,a,-1,-1,"")};Check(Evolution.Items(old,null,null).Count(i=>i.Done)==2,"posicoes antigas sem numero");
  }

  static void EvoReadings(){
   Func<int,double> bad=i=>i%3==0?1:-1.2,good=i=>i%3==0?-.8:1.5,same=i=>i%2==0?1:-1;var r1=Run("1");var r2=Run("2");
   var up=Versus(Series(0,60,0,r1,bad).Concat(Series(100,60,300,r2,good)));Check(up.Verdict==EvoVerdict.Better&&up.Rows.Single(r=>r.Key=="acerto").Verdict==EvoVerdict.Better&&up.Notes.Any(n=>n.Contains("não se sobrepõem")),"melhora clara, com o aviso do periodo: "+up.Why);
   Check(Versus(Series(0,40,0,r1,good).Concat(Series(100,40,200,r2,bad))).Verdict==EvoVerdict.Worse,"piora clara");Check(Versus(Series(0,40,0,r1,same).Concat(Series(100,40,200,r2,i=>i%2==0?1.05:-1))).Verdict==EvoVerdict.Unclear,"diferenca pequena");
   Check(up.Rows.Single(r=>r.Key=="custos").Verdict==EvoVerdict.Unclear&&up.Rows.Single(r=>r.Key=="tempo").Verdict==EvoVerdict.Descriptive&&up.Rows.Single(r=>r.Key=="slippage").Verdict==EvoVerdict.Few&&up.Rows.Single(r=>r.Key=="slippage").Now==Fmt.None,"dado ausente fica sem leitura, nao vira zero");
   var few=Versus(Series(0,40,0,r1,bad).Concat(Series(100,8,200,r2,good)));Check(few.Verdict==EvoVerdict.Few&&few.Why.Contains("20 contratos")&&few.Why.Contains("2 tem 8")&&few.Of(EvoVerdict.Better).Count()==0,"oito operacoes nao bastam");
   var brief=Series(100,40,200,r2,good).ToArray();foreach(var f in brief)f.At=Evo0.AddHours(200).AddMinutes((f.At-Evo0.AddHours(200)).TotalMinutes/10);Check(Versus(Series(0,40,0,r1,bad).Concat(brief)).Verdict==EvoVerdict.Few,"menos de tres dias nao bastam");
   var token=Series(0,40,0,r1,bad).Concat(Series(100,40,200,r2,good)).ToArray();foreach(var f in token.Where(f=>f.Run==r2))f.Address=Coin(999);Check(Versus(token).Verdict==EvoVerdict.Few,"quarenta compras do mesmo contrato sao uma observacao");
   // Incompatible
   Func<IEnumerable<OperationFact>,string,bool> blocked=(f,why)=>{var c=Versus(f);return c.Verdict==EvoVerdict.Incompatible&&c.Why.Contains(why)&&c.Rows.All(r=>r.Verdict==EvoVerdict.Incompatible||r.Verdict==EvoVerdict.Descriptive);};
   Check(blocked(Series(0,40,0,r1,bad).Concat(Series(100,40,200,r2,good,10)),"valor por entrada"),"valores de entrada diferentes");Check(blocked(Series(0,40,0,r1,bad).Concat(Series(100,40,200,Run("2","p2"),good)),"parâmetros"),"parametros diferentes");
   Check(blocked(Series(0,40,0,r1,bad).Concat(Series(100,40,200,Run("2","p1","V10"),good)),"motores"),"motores diferentes entre builds");Check(blocked(Series(0,40,0,r1,bad).Concat(Series(100,40,200,r2,good,5,"Reversao")),"estratégias"),"estrategias diferentes");
   var engines=Grouped(Series(0,40,0,r1,bad).Concat(Series(100,40,200,Run("2","p2","V10"),good)),EvoKind.Engine);Check(Evolution.Compare(engines[1],engines[0]).Verdict==EvoVerdict.Unclear,"motores com parametros desconhecidos nao dao conclusao");engines[0].Plain=engines[1].Plain=new[]{"|5|1"};Check(Evolution.Compare(engines[1],engines[0]).Verdict==EvoVerdict.Better,"motores com os mesmos parametros podem ser comparados");engines[1].Plain=new[]{"|10|1"};Check(Evolution.Compare(engines[1],engines[0]).Verdict==EvoVerdict.Incompatible,"motores com parametros diferentes nao");Check(Versus(Series(0,40,0,r1,bad).Concat(Series(100,40,200,Run("2","p2"),good)),EvoKind.Cohort).Verdict==EvoVerdict.Better,"coortes existem para comparar parametros");
   // Confounded: the numbers differ, the conclusion is refused.
   var other=Versus(Series(0,40,0,r1,bad).Concat(Series(100,20,200,r2,good)).Concat(Series(200,20,202,r2,good,5,"Reversao")));Check(other.Verdict==EvoVerdict.Unclear&&other.Why.Contains("estratégia"),"mudanca na mistura de estrategias: "+other.Why);
   var pair=Grouped(Series(0,40,0,r1,bad).Concat(Series(100,40,200,r2,good)),EvoKind.Build,(k,n)=>n=="1"?Seen(0,400):Seen(200,80));var expo=Evolution.Compare(pair[1],pair[0]);Check(expo.Verdict==EvoVerdict.Unclear&&expo.Why.Contains("exposição"),"exposicao muito diferente: "+expo.Why);
   pair=Grouped(Series(0,40,0,r1,bad).Concat(Series(100,40,200,r2,good)),EvoKind.Build);Func<double,Estimate> market=v=>Sampling.Mean(Enumerable.Range(0,50).Select(i=>new KeyValuePair<string,double>("m"+i,v+i%5)),95);pair[0].Market=market(-40);pair[1].Market=market(5);Check(Evolution.Compare(pair[1],pair[0]).Why.Contains("mercado estava diferente"),"mercado diferente");
   // One contract that made all the difference.
   Func<int,double> flat=i=>i%2==0?.2:-.25;var lucky=Versus(Series(0,40,0,r1,flat).Concat(Series(100,40,200,r2,i=>i==5?9:flat(i))));Check(lucky.Now.Net-lucky.Before.Net>9&&lucky.Verdict==EvoVerdict.Unclear,"um unico ganho enorme nao decide: "+lucky.Why);
   // First version, empty and all alike: never a division by zero nor a conclusion.
   var alone=Grouped(Series(0,40,0,r1,good),EvoKind.Build);var first=Evolution.Compare(alone[0],Evolution.Previous(alone,alone[0]));Check(first.Verdict==EvoVerdict.Few&&first.Before==null,"sem versao anterior");Check(!Evolution.Compare(new EvoGroup{Name="a"},new EvoGroup{Name="b"}).Rows.Any(r=>r.Now.Contains("NaN")||r.Now.Contains("Infin")),"grupos vazios");
   var wins=Versus(Series(0,40,0,r1,i=>1).Concat(Series(100,40,200,r2,i=>1)));Check(wins.Rows.Single(r=>r.Key=="fator").Now==Fmt.None&&wins.Verdict==EvoVerdict.Unclear,"sem perdas nao ha profit factor");
   // Time really watched. The same trades, which look clearly better, with less and less proof behind them.
   var pairOf=new Func<Watched,Watched,EvoComparison>((x,y)=>{var g=Grouped(Series(0,40,0,r1,bad).Concat(Series(100,40,200,r2,good)),EvoKind.Build,(k,n)=>n=="1"?x:y);return Evolution.Compare(g[1],g[0]);});
   Check(pairOf(Seen(0,72),Seen(200,72)).Verdict==EvoVerdict.Better,"72 h validas de cada lado: "+pairOf(Seen(0,72),Seen(200,72)).Why);Check(pairOf(Seen(0,71),Seen(200,72)).Verdict==EvoVerdict.Few,"71 h nao bastam");
   var off=pairOf(Seen(0,160,1,8),Seen(200,160,1,8));Check(off.Verdict==EvoVerdict.Few&&off.Why.Contains("20 h válidas")&&!off.Rows.Any(r=>r.Verdict==EvoVerdict.Better||r.Verdict==EvoVerdict.Worse),"quase uma semana de calendario com o computador quase sempre desligado: "+off.Why);
   var blind=pairOf(Seen(0,160),null);Check(blind.Verdict==EvoVerdict.Few&&blind.Why.Contains("não foi registrado"),"versao sem tempo registrado: "+blind.Why);
   var sick=pairOf(Seen(0,160),Seen(200,160,.6,1,3));Check(sick.Verdict==EvoVerdict.Unclear&&sick.Why.Contains("60%")&&sick.Notes.Any(n=>n.Contains("Interrupções")),"servicos parados em boa parte do tempo: "+sick.Why);
   var day=Watched.Of(Enumerable.Range(0,300).Where(h=>Evo0.AddHours(h).ToLocalTime().Hour>=8&&Evo0.AddHours(h).ToLocalTime().Hour<16).Select(h=>new WatchedHour{Hour=Evo0.AddHours(h),Up=3600,Valid=3600}));var night=Watched.Of(Enumerable.Range(0,300).Where(h=>Evo0.AddHours(h).ToLocalTime().Hour<8).Select(h=>new WatchedHour{Hour=Evo0.AddHours(h),Up=3600,Valid=3600}));
   Check(pairOf(day,night).Why.Contains("horários do dia"),"uma so de dia, outra so de noite: "+pairOf(day,night).Why);Check(Watched.Overlap(day,day)>99.9&&Watched.Overlap(day,night)<.1&&Watched.Of(new WatchedHour[0])==null,"sobreposicao de horarios");
   // Trades in three days, but nearly all in one of them.
   var rush=Series(100,40,200,r2,good).ToArray();for(int i=0;i<rush.Length;i++)rush[i].At=Evo0.AddHours(200).AddMinutes(i<72?i*5:1440*(1+(i-72)/4)+i*5);var burst=Versus(Series(0,40,0,r1,bad).Concat(rush));Check(burst.Now.Days>=3&&burst.Verdict==EvoVerdict.Unclear&&burst.Why.Contains("único dia"),"quase tudo em um dia: "+burst.Why);
   // Parameters unknown or mixed.
   var unnamed=Versus(Series(0,40,0,Run("1",""),bad).Concat(Series(100,40,200,r2,good)));Check(unnamed.Verdict==EvoVerdict.Unclear&&unnamed.Why.Contains("não foram registrados"),"parametros desconhecidos: "+unnamed.Why);
   var some=Versus(Series(0,40,0,r1,bad).Concat(Series(100,39,200,r2,good)).Concat(Series(300,1,360,Run("2",""),good)));Check(some.Verdict==EvoVerdict.Unclear,"uma posicao sem parametros ja impede a conclusao");
   var blend=Versus(Series(0,40,0,r1,bad).Concat(Series(100,30,200,r2,good)).Concat(Series(200,30,322,Run("2","p2"),good)));Check(blend.Verdict==EvoVerdict.Unclear&&blend.Why.Contains("mais de um conjunto"),"dois conjuntos de parametros na mesma build: "+blend.Why);
   // Text
   var changes=EvolutionReport.Changes("V1|profiles-v2|60|0/1|5|0.8|0.06|1|45|30|20|1|10000|500|30|10|15|15|10|3|12|1","V1|profiles-v2|60|0/1|5|0.8|0.06|1|45|40|20|1|10000|500|30|10|15|15|10|3|12|1");Check(changes.Count==1&&changes[0]=="Take profit: 30 para 40.","parametro que mudou: "+string.Join(" ",changes));Check(EvolutionReport.Changes(null,"x")[0].Contains("não foram registrados"),"parametro desconhecido");
   var words=EvoWords(EvolutionReport.Sections(up,changes,EvolutionReport.Persistent(up,new Dictionary<string,double>(),new Dictionary<string,double>()),new List<FilterRow>(),new List<RuleResult>(),null));foreach(var t in new[]{"O QUE MUDOU","MELHORARAM","PIORARAM","PERSISTEM","FILTROS QUE MERECEM","HIPÓTESES","AMOSTRAS","LIMITAÇÕES","Melhorou"})Check(words.Contains(t),"parte do relatorio: "+t);
  }

  // Whose refusal it was. Hours prove nothing: parameters alternate, strategies and wallets run side by side.
  static void EvoOwners(){
   var a=Run("1","pA");var b=Run("1","pB");Func<int,double> flat=i=>i%2==0?.2:-.25;int id=0;
   Func<RunContext,double,string,string,bool,RejectionRecord> rec=(run,hour,wallet,setup,lost)=>{id++;return new RejectionRecord{Id="o"+id,CA=Coin(5000+id),Pair="0x"+(9000+id),Dex=Dex,Rules=Rejections.Version,Build=run.Build,Engine=run.Engine,Config=run.Config,Cohort=run.Cohort,By=new Dictionary<string,string>{{wallet,setup}},Kind=(lost?RejectionKind.Hypothetical:RejectionKind.Correct).ToString(),Raw120=lost?80+id%3:-40-id%3,Started=Evo0.AddHours(hour)};};
   Func<List<EvoGroup>,string,EvoGroup> of=(l,n)=>l.Single(x=>x.Name==n);
   // A, then B, then A again. Every refusal of A was right and every one of B lost an opportunity.
   var facts=Series(0,20,0,a,flat).Concat(Series(100,20,100,b,flat)).Concat(Series(200,20,200,a,flat)).ToArray();
   var rows=Enumerable.Range(0,30).Select(i=>rec(a,1+i,W,"Momentum",false)).Concat(Enumerable.Range(0,30).Select(i=>rec(b,101+i,W,"Momentum",true))).Concat(Enumerable.Range(0,30).Select(i=>rec(a,201+i,W,"Momentum",false))).ToList();
   var g=Grouped(facts,EvoKind.Cohort);Evolution.Refusals(g,rows);var ga=of(g,a.Cohort);var gb=of(g,b.Cohort);
   Check(ga.From<gb.From&&ga.To>gb.To&&ga.Refused==60&&ga.RefusedLost==0&&ga.RefusedSettled==60&&gb.Refused==30&&gb.RefusedLost==30&&ga.RefusedUnknown==0,"A, B e A de novo: cada coorte so com o que e dela: "+ga.Refused+" "+ga.RefusedLost+" "+gb.Refused);
   Check(ga.Market.Value<-39&&gb.Market.Value>79&&ga.Market.N==60&&ga.Around.N==90&&ga.Around.Value>ga.Market.Value,"o mercado de A nao recebe os de B, e a referencia geral fica separada: "+ga.Market.Value+" "+ga.Around.Value);
   Check(Evolution.Compare(gb,ga).Confounders.Any(c=>c.Contains("rejeitados em cada lado")),"condicoes diferentes continuam impedindo a conclusao");
   // The same rows without the record made at the refusal: a reference of the period, of nobody.
   foreach(var r in rows){r.By=null;r.Config=r.Cohort=null;}Evolution.Refusals(g,rows);var blind=Evolution.Compare(gb,ga);
   Check(ga.Refused==0&&gb.Refused==0&&gb.RefusedLost==0&&!ga.Market.Value.HasValue&&ga.RefusedUnknown==90&&gb.RefusedUnknown==30&&ga.Around.N==90,"registro antigo nao e atribuido: "+ga.Refused+" "+ga.RefusedUnknown);
   Check(!blind.Confounders.Any(c=>c.Contains("mercado estava"))&&blind.Notes.Any(n=>n.Contains("referência geral"))&&blind.Rows.Single(r=>r.Key=="perdidas").Now==Fmt.None&&blind.Rows.Single(r=>r.Key=="referencia").Now!=Fmt.None,"periodos sobrepostos nao dizem que o mercado mudou");
   var build=Grouped(facts,EvoKind.Build);Evolution.Refusals(build,rows);Check(build[0].Refused==0&&build[0].RefusedUnknown==90&&!build[0].Market.Value.HasValue,"a build que terminou o estudo nao prova a que rejeitou");
   // Two separate periods: the general reference may say that the market changed, and says that it belongs to neither.
   var apart=Grouped(Series(0,20,0,a,flat).Concat(Series(100,20,100,b,flat)),EvoKind.Cohort);Evolution.Refusals(apart,rows);Check(Evolution.Compare(of(apart,b.Cohort),of(apart,a.Cohort)).Confounders.Any(c=>c.Contains("sem atribuição")),"periodos separados usam a referencia, com aviso");
   // Two strategies at the same time, in the same wallet.
   facts=Series(0,30,0,a,flat).Concat(Series(100,30,2,a,flat,5,"Narrativa")).ToArray();rows=Enumerable.Range(0,20).Select(i=>rec(a,1+i,W,"Momentum",true)).Concat(Enumerable.Range(0,30).Select(i=>rec(a,1+i,W,"Narrativa",false))).Concat(Enumerable.Range(0,7).Select(i=>rec(a,3+i,W,"",true))).ToList();
   g=Grouped(facts,EvoKind.Strategy);Evolution.Refusals(g,rows);var gm=of(g,"Momentum");var gn=of(g,"Narrativa");Check(gm.Refused==20&&gm.RefusedLost==20&&gn.Refused==30&&gn.RefusedLost==0&&gm.RefusedUnknown==7&&gn.RefusedUnknown==7,"estrategias simultaneas: "+gm.Refused+" "+gn.Refused+" "+gm.RefusedUnknown);
   var side=Evolution.Compare(gn,gm);Check(!gm.Market.Value.HasValue&&gm.Around.N==57&&!side.Confounders.Any(c=>c.Contains("mercado estava"))&&side.Notes.Any(n=>n.Contains("não é medido por estratégia")),"o mercado e o mesmo para as duas");
   // Wallets and engines.
   rows=Enumerable.Range(0,9).Select(i=>rec(a,1+i,W,"Momentum",false)).Concat(Enumerable.Range(0,14).Select(i=>rec(a,1+i,"outra","Momentum",true))).Concat(Enumerable.Range(0,5).Select(i=>rec(Run("1","pA","V8"),1+i,W,"Momentum",true))).ToList();rows[0].By["outra"]=null;rows[1].By["outra"]="Momentum";
   foreach(var kind in new[]{EvoKind.Build,EvoKind.Cohort,EvoKind.Engine,EvoKind.Strategy}){g=Grouped(facts,kind);Evolution.Refusals(g,rows);var one=kind==EvoKind.Strategy?of(g,"Momentum"):g.Single();bool all=kind==EvoKind.Build;Check(one.Refused==(all?14:9)&&one.RefusedLost==(all?5:0)&&one.Around.N==28,"carteira e motor, por "+kind+": "+one.Refused+" "+one.RefusedLost);if(kind==EvoKind.Cohort)Check(one.Market.N==23,"o mercado da coorte usa todas as carteiras: "+one.Market.N);}
   var other=Evolution.Groups(new[]{new EvoItem{Wallet="outra",First=a,Last=a,Opened=Evo0,Closed=Evo0.AddHours(30),Address=Coin(1),Net=1,Bought=5,Sells=1}},EvoKind.Cohort,"outra",null);Evolution.Refusals(other,rows);Check(other.Single().Refused==15&&other.Single().RefusedUnknown==1,"a outra carteira tem as dela, e uma sem prova: "+other.Single().Refused+" "+other.Single().RefusedUnknown);
   // In the window: the context is of the refusal, not of the end of the study, and survives a restart.
   using(var f=Open(NewFolder())){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.HistoryOpen(DateTime.UtcNow);var list=new[]{f.Refusal(1),f.Refusal(2),f.Refusal(3)};f.shadows.Clear();f.shadowCompleted.Clear();string why="Nenhum perfil: Volume 5m abaixo de 150";
    string s1=PortfolioRules.Shared,s2=ProfileNames[0],s3=ProfileNames[1];f.ViewBook(s1,()=>f.TryShadow(s1,list[0],why));f.ViewBook(s2,()=>f.TryShadow(s2,list[0],why));var first=f.shadows.Single().Trace;var began=f.journal.Now;Check(first.Config==began.Config&&first.Cohort==began.Cohort&&first.Cohort!=""&&first.Build==BuildNumber&&first.By.Count==2&&first.By.Values.All(v=>v!=null),"contexto gravado na rejeicao, com as duas carteiras");
    f.autoTP.Value+=1;f.ViewBook(s3,()=>f.TryShadow(s3,list[0],why));f.ViewBook(s1,()=>f.TryShadow(s1,list[1],why));var gap=f.shadows.Last().Trace;Check(first.By[s3]==null&&string.IsNullOrEmpty(gap.Config)&&string.IsNullOrEmpty(gap.Cohort),"parametro trocado e ainda nao visto pelo historico fica desconhecido");
    f.HistoryBefore("",DateTime.UtcNow);f.ViewBook(s1,()=>f.TryShadow(s1,list[2],why));var third=f.shadows.Last().Trace;Check(third.Cohort==f.journal.Now.Cohort&&third.Cohort!=first.Cohort&&third.Config!=first.Config,"coorte nova");
    var back=f.js.Deserialize<ShadowStudy>(f.js.Serialize(f.shadows[0]));back.Trace.Build="antes";var r=RejectionRecord.Of(back,DateTime.UtcNow);Check(r.Build=="antes"&&r.Cohort==began.Cohort&&r.By.Count==3&&r.By[s3]==null&&r.Cells().Length==RejectionRecord.Header.Split(',').Length,"o fim do estudo nao troca a build, a coorte nem a carteira");f.closing=true;
   }
  }

  static void EvoSize(){
   Func<int,double,double,EvoItem[]> make=(n,liq,win)=>Enumerable.Range(0,n).Select(i=>{
    var buy=CostSheet.Buy(5,.06,.8,1,1,liq);double price=i%3==0?.9:win,gross=buy.Net*price;var sell=CostSheet.Sell(gross,.06,.8,1,1,liq,false);
    return new EvoItem{Address=Coin(i),Opened=Evo0.AddHours(i*4),Closed=Evo0.AddHours(i*4+1),Bought=5,Sold=sell.Net,Net=sell.Net-5,Sells=1,First=Run("1"),Last=Run("1"),Extra=new EvoExtra{EntryLiquidity=liq,LowLiquidity=liq,ExitLiquidity=liq,ExitGross=gross,BuyTax=1,SellTax=1,Gas=.06,Fee=.8,SlipPct=1}};}).ToArray();
   var s=SizeReadiness.Of(make(80,200000,1.3),5,300,15,15,Seen(0,240));var five=s.Rows.Single(r=>r.Amount==5);double real=make(80,200000,1.3).Average(i=>i.Percent);Check(Math.Abs(five.Return.Value-real)<1e-6&&five.Reading=="Valor em uso","no valor em uso a conta repete o resultado registrado: "+five.Return+" "+real);
   var ten=s.Rows.Single(r=>r.Amount==10);Check(ten.CostPct<five.CostPct&&ten.ImpactPct>five.ImpactPct&&ten.Reading.StartsWith("Pode"),"gas pesa menos e impacto pesa mais: "+ten.Reading);Check(s.Rows.Where(r=>r.Amount>15).All(r=>r.Reading.StartsWith("Não cabe"))&&s.Verdict.Contains("$15")&&s.Verdict.Contains("A decisão é sua"),"limite de exposicao: "+s.Verdict);
   var thin=SizeReadiness.Of(make(80,900,1.3),5,300,15,15,Seen(0,240)).Rows.Single(r=>r.Amount==15);Check(thin.EasyExitPct<95&&thin.Reading.Contains("capacidade de saída"),"liquidez baixa impede a saida: "+thin.Reading);
   var lose=SizeReadiness.Of(make(80,200000,1.0),5,300,15,15,Seen(0,240));Check(lose.Rows.Where(r=>r.Amount>5&&r.Fits).All(r=>r.Reading.StartsWith("Não indicado"))&&lose.Verdict.Contains("não são indicadas"),"sem ganho comprovado: "+lose.Verdict);
   var small=SizeReadiness.Of(make(12,200000,1.3),5,300,15,15,Seen(0,240));Check(small.Rows.Where(r=>r.Amount>5&&r.Fits).All(r=>r.Reading=="Dados insuficientes")&&small.Verdict.StartsWith("Ainda não há dados"),"doze posicoes");var none=SizeReadiness.Of(new EvoItem[0],5,300,15,15,Seen(0,240));Check(none.Rows.All(r=>!r.Return.HasValue)&&none.Verdict.StartsWith("Ainda não"),"sem operacoes");
   var blind=make(80,200000,1.3);foreach(var i in blind.Take(20))i.Extra=new EvoExtra();Check(SizeReadiness.Of(blind,5,300,15,15,Seen(0,240)).Rows.All(r=>!r.Reading.StartsWith("Pode")),"liquidez sem registro nao vira aprovacao");
   foreach(var w in new[]{null,Seen(0,167),Seen(0,320,.5),Seen(0,320,1,4)}){var x=SizeReadiness.Of(make(80,200000,1.3),5,300,15,15,w,"c",9);Check(x.Rows.All(r=>!r.Reading.StartsWith("Pode"))&&x.Verdict.StartsWith("Ainda não há dados da coorte ativa")&&x.Verdict.Contains("9 posições de outras coortes"),"oitenta posicoes boas sem sete dias observados: "+x.Verdict);}
  }

  // days of closed trades of two builds, with partial sales, in one wallet.
  void DemoEvolution(int days,int perDay,int seed=5){
   var r=new Random(seed);var b=books[PortfolioRules.Shared];b.History.Clear();sheets.Clear();stability.Data.Hours.Clear();var now=DateTime.UtcNow;double cash=300;string key=ReplayKey();foreach(var p in b.Positions)cash-=p.InitialCost;
   for(int d=days;d>0;d--)for(int i=0;i<perDay;i++){
    var at=now.AddDays(-d).AddMinutes(i*(1380.0/perDay));string build=d>days/2?"523":BuildNumber;double net=build=="523"?(r.Next(3)==0?1.2:-1.0):(r.Next(3)==0?-.7:1.1);net+=r.NextDouble()*.2;string ca=Coin(100000+d*1000+i),id="evo"+d+"x"+i;double liq=20000+r.Next(60000);
    var buy=CostSheet.Buy(5,.06,.8,1,1,liq);var sell=CostSheet.Sell(5+net,.06,.8,1,1,liq,false);var half=CostSheet.Sell(2.5,.06,.8,1,1,liq,false);
    b.History.Add(new Trade{Side="Compra virtual",Address=ca,Symbol="EVO"+i,Amount=5,Time=at.ToLocalTime(),Strategy=i%2==0?"Momentum":"Reversao",Engine=ObservationResearch.CurrentEngine,EntryProfile="Conservador",PositionId=id,Costs=buy,DelayMs=900,QuoteAgeMs=700});
    b.History.Add(new Trade{Side="Venda virtual",Address=ca,Symbol="EVO"+i,Amount=2,Pnl=-.5,Time=at.AddMinutes(9).ToLocalTime(),Strategy=i%2==0?"Momentum":"Reversao",Engine=ObservationResearch.CurrentEngine,PositionId=id,Costs=half,QuoteAgeMs=800});
    var end=new Trade{Side="Venda virtual",Address=ca,Symbol="EVO"+i,Amount=3+net,Pnl=net+.5,OutcomePnl=net,Time=at.AddMinutes(20).ToLocalTime(),MinutesHeld=20,Strategy=i%2==0?"Momentum":"Reversao",Engine=ObservationResearch.CurrentEngine,PositionId=id,Costs=sell,EntryCosts=buy,ExitCosts=sell,BestNet=net>0?net*22:-1,QuoteAgeMs=800};b.History.Add(end);cash+=net;
    sheets.Add(new TradeSheet{Id=id,Wallet=PortfolioRules.Shared,Address=ca,Symbol="EVO"+i,Engine=ObservationResearch.CurrentEngine,Build=build,Strategy=end.Strategy,Opened=at,Closed=end.Time.ToUniversalTime(),Complete=true,Amount=5,Proceeds=5+net,Net=net,NetPct=net*20,EntryCosts=buy,ExitCosts=sell,EntryLiquidity=liq,LowLiquidity=liq*.8,ExitLiquidity=liq*.9,SellTax=1,Gas=.06,Fee=.8,Slip=1,Partials=1,Facts=new EntryFacts{Config=key,BuyTax=1}});
   }
   b.Cash=cash;for(int h=Math.Min(days*24,StabilityLog.Keep-1);h>=0;h--){var x=new StabilityHour{Hour=new DateTime(now.Ticks/TimeSpan.TicksPerHour*TimeSpan.TicksPerHour,DateTimeKind.Utc).AddHours(-h),UpSeconds=3600,ValidSeconds=3600};x.Builds.Add(h>days*12?"523":BuildNumber);stability.Data.Hours.Add(x);}
  }
  static void EvoWindow(){
   using(var f=Open(NewFolder())){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.DemoEvolution(12,8);f.DemoRejections();f.portfolioView.SelectedItem=PortfolioRules.Shared;string before=State(f);decimal size=f.amount.Value;
    var b=f.books[PortfolioRules.Shared];var items=f.EvoItems(PortfolioRules.Shared);var groups=f.EvoGroupsOf(PortfolioRules.Shared,EvoKind.Build,items);Check(items.Count(i=>i.Done)==96&&items.All(i=>i.Sells==2),"tres registros por posicao viram uma: "+items.Count);
    double sales=b.History.Sum(t=>t.Pnl??0);Check(Math.Abs(groups.Sum(g=>g.Realized)-sales)<1e-6&&Math.Abs(items.Where(i=>i.Done).Sum(i=>i.Net.Value)-b.History.Where(t=>t.OutcomePnl.HasValue).Sum(t=>t.OutcomePnl.Value))<1e-6,"o PnL das versoes fecha com o livro");
    Check(Math.Abs(300+sales-(b.Cash+b.Positions.Sum(p=>p.InitialCost)))<1e-6,"patrimonio e PnL consistentes: "+sales+" "+b.Cash);
    // Shadow records never enter the money: the same result with and without them.
    var lines=f.EvoGroupsOf(PortfolioRules.Shared,EvoKind.Build).Select(g=>g.Realized+"|"+g.Net+"|"+g.Closed.Length).ToArray();var kept=f.rejections.ToArray();f.rejections.Clear();Check(f.EvoGroupsOf(PortfolioRules.Shared,EvoKind.Build).Select(g=>g.Realized+"|"+g.Net+"|"+g.Closed.Length).SequenceEqual(lines),"rejeicoes nao mexem no resultado das operacoes");f.rejections.AddRange(kept);
    f.Go("Laboratório",8);f.RenderEvolution();Check(f.evoGroups.RowCount>=2&&f.evoRows.RowCount>20&&f.evoText.Text.Contains("LIMITAÇÕES"),"tela de evolucao: "+f.evoGroups.RowCount+" "+f.evoRows.RowCount);for(int k=1;k<4;k++){f.evoKind.SelectedIndex=k;Check(f.evoGroups.RowCount>=1&&f.evoText.TextLength>200,"comparacao "+k);}
    f.Go("Laboratório",10);f.RenderFilters();Check(f.filterGrid.RowCount==6,"tela dos filtros: "+f.filterGrid.RowCount);f.Go("Laboratório",9);f.RenderSize();Check(f.sizeRows.RowCount==5&&f.sizeChecks.RowCount==5+4*4&&f.amount.Value==size,"tela do tamanho, sem mudar o valor");
    string stage=NewFolder();Directory.CreateDirectory(stage);f.WriteRejections(stage);foreach(var name in new[]{"evolucao.csv","evolucao.txt","tamanho_entrada.csv","rejeicoes_filtros.csv"}){var text=File.ReadAllText(Path.Combine(stage,name));Check(text.Length>100&&!text.Contains("NaN"),"arquivo "+name);}Check(File.ReadAllText(Path.Combine(stage,"evolucao.txt")).Contains("PAPER MODE"),"aviso de simulacao");Directory.Delete(stage,true);
    var sections=f.EvoSections().ToArray();Check(sections.Length>=1&&sections[0].Rows.Count>=1,"secao do relatorio automatico");Check(State(f)==before&&f.amount.Value==size&&f.queues.Count==0,"nada muda nas carteiras, filas e valor de entrada");
    // The permanent history gives the same answer as the wallet, and marks tell what changed.
    var fake=new FakeHistory();foreach(var t in b.History){var s=f.sheets.First(x=>x.Id==t.PositionId);var e=new HistoryEvent{Id="h"+fake.Events.Count,Type=History.Operation,At=History.Text(t.Time.ToUniversalTime()),Run=new RunContext{Build=s.Build,Engine=t.Engine,Config="c",Cohort="k"}};e.Data["carteira"]=PortfolioRules.Shared;e.Data["posicao"]=t.PositionId;e.Data["token"]=t.Symbol;e.Data["ca"]=t.Address;e.Data["setup"]=t.Strategy;e.Data["lado"]=t.Side;e.Data["valor"]=t.Amount;e.Data["pnl"]=t.Pnl;e.Data["pnl_posicao"]=t.OutcomePnl;e.Data["custos"]=t.Costs.Total();fake.Events.Add(e);}
    fake.Events.Add(new HistoryEvent{Id="z",Type=History.Hour,At=History.Text(DateTime.UtcNow)});fake.MarkList=new[]{new VersionMark{At=History.Text(DateTime.UtcNow.AddDays(-6)),Before=new RunContext{Build="523"},After=new RunContext{Build=BuildNumber},Changes="So a interface.",Justification="Mesma decisao."}};fake.CohortList=new[]{new CohortTime{Id="k",Engine=ObservationResearch.CurrentEngine,UpSeconds=36000}};
    foreach(var e in fake.Events.Where(e=>e.Type==History.Operation)){var t=b.History[int.Parse(e.Id.Substring(1))];e.Id=HistoryKeeper.Of(PortfolioRules.Shared,t,e.Run).Id;}
    f.EvoSource=fake;foreach(var e in fake.Read(new HistoryFilter{Types=new[]{History.Operation}}))f.LearnEvolution(OperationFact.Of(e));var again=f.EvoGroupsOf(PortfolioRules.Shared,EvoKind.Build);Check(again.Select(g=>g.Name+Math.Round(g.Realized,6)+"|"+g.Closed.Length).SequenceEqual(groups.Select(g=>g.Name+Math.Round(g.Realized,6)+"|"+g.Closed.Length)),"historico permanente e carteira dao o mesmo, sem contar duas vezes");
    Check(f.EvoChanges(Evolution.Compare(again.Last(),again[0])).Single().Contains("So a interface")&&f.EvoGroupsOf(PortfolioRules.Shared,EvoKind.Cohort).Single(g=>g.Closed.Length>0).Closed.Length==96,"marcadores e coorte");
    // The size looks only at the cohort in use and at the wallet shown.
    fake.Watched=Enumerable.Range(0,240).SelectMany(h=>new[]{"k",f.ActiveCohort()}.Select(c=>new ObservedHour{Hour=DateTime.UtcNow.AddHours(-h),Cohort=c,UpSeconds=3600,ValidSeconds=3600})).ToArray();
    var size1=f.SizeOf(PortfolioRules.Shared);Check(f.ActiveCohort()!="k"&&size1.Positions==0&&size1.Elsewhere==96&&size1.Verdict.Contains("96 posições de outras coortes")&&size1.Rows.All(r=>!r.Return.HasValue&&!r.Reading.StartsWith("Pode")),"a coorte ativa vazia nao usa a anterior: "+size1.Verdict);
    foreach(var x in fake.Read(new HistoryFilter{Types=new[]{History.Operation}}).Skip(144)){x.Run.Cohort=f.ActiveCohort();f.LearnEvolution(OperationFact.Of(x));}var size2=f.SizeOf(PortfolioRules.Shared);Check(size2.Positions==48&&size2.Elsewhere==48&&size2.ValidHours==240,"so as posicoes da coorte ativa: "+size2.Positions);Check(f.SizeOf("Conservador").Positions==0,"outra carteira nao empresta resultados");
    // What the wallet lost is still in the permanent history.
    var full=b.History.ToArray();b.History.RemoveRange(0,30);Check(f.EvoItems(PortfolioRules.Shared).Count(i=>i.Done)==96,"operacoes fora da carteira voltam do historico: "+f.EvoItems(PortfolioRules.Shared).Count(i=>i.Done));b.History.Clear();b.History.AddRange(full);
    f.closing=true;
   }
   // The real journal: written by the program, read back in the background, with the same money.
   using(var f=Open(NewFolder())){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.HealthHeartbeat("Inicio");Check(f.journal!=null&&f.journal.Store.Flush(),"diario aberto");f.DemoEvolution(4,6);f.portfolioView.SelectedItem=PortfolioRules.Shared;var plain=f.EvoItems(PortfolioRules.Shared).Where(i=>i.Done).Sum(i=>i.Net.Value);
    f.HistoryTrades();Check(f.journal.Store.Flush(),"diario gravado");Wait(System.Threading.Tasks.Task.Delay(300));var limit=DateTime.UtcNow.AddSeconds(20);while(f.evoReading&&DateTime.UtcNow<limit)Wait(System.Threading.Tasks.Task.Delay(50));Wait(f.ReadEvolution());int n=f.books[PortfolioRules.Shared].History.Count;var items=f.EvoItems(PortfolioRules.Shared);Check(f.evoReady&&f.evoFacts.Count(x=>x.Value.Wallet==PortfolioRules.Shared)==n&&items.Count(i=>i.Done)==24&&Math.Abs(items.Where(i=>i.Done).Sum(i=>i.Net.Value)-plain)<1e-9&&items.Where(i=>i.Done).All(i=>i.First.Cohort==f.journal.Now.Cohort&&i.First.Cohort!=""),"o diario da a coorte e nao muda o dinheiro: "+f.evoFacts.Count+" "+n);
    long seq=f.evoSeq;Wait(f.ReadEvolution());Check(f.evoSeq==seq,"sem novidade nada e lido de novo");f.closing=true;
   }
   // A program just installed.
   using(var f=Open(NewFolder())){f.Go("Laboratório",8);f.RenderEvolution();f.Go("Laboratório",9);f.RenderSize();Check(f.evoGroups.RowCount==0&&f.EvoSections().Count()==1,"sem operacoes nada quebra");f.closing=true;}
  }
  static void EvoSpeed(){
   using(var f=Open(NewFolder())){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.portfolioView.SelectedItem=PortfolioRules.Shared;
    foreach(int days in new[]{7,30,90,365}){
     f.DemoEvolution(days,12);f.evoStamp=null;f.Go("Laboratório",0);GC.Collect();long memory=GC.GetTotalMemory(true);var w=Stopwatch.StartNew();f.Go("Laboratório",8);f.evoStamp=null;w.Restart();f.RenderEvolution();double draw=w.Elapsed.TotalMilliseconds;w.Restart();string stage=NewFolder();Directory.CreateDirectory(stage);f.WriteEvolution(stage);double write=w.Elapsed.TotalMilliseconds;long disk=Directory.GetFiles(stage).Sum(x=>new FileInfo(x).Length);Directory.Delete(stage,true);
     long used=GC.GetTotalMemory(true)-memory;Console.WriteLine("       "+days+" dias, "+f.books[PortfolioRules.Shared].History.Count+" registros: tela "+draw.ToString("F0")+" ms, exportacao "+write.ToString("F0")+" ms, "+disk/1024+" KB, memoria "+used/1024+" KB");Check(draw<4000&&write<6000&&used<60*1048576,"tempo e memoria com "+days+" dias");
    }f.closing=true;}
  }
 }
}
