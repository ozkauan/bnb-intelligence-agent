using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Learning data: samples without the future, results apart, division by time. Every contract and price here is invented.
 public partial class MainForm {
  static partial void DataTests(Dictionary<string,Action> to,FakeNet net){
   to["aprendizado amostra"]=LearnSampleTest;to["aprendizado resultado"]=LearnOutcomeTest;to["aprendizado coleta"]=LearnKeeperTest;to["aprendizado retomada"]=LearnResumeTest;to["aprendizado arquivos por dia"]=LearnDaysTest;to["aprendizado divisao"]=LearnSplitTest;to["aprendizado futuro"]=LearnFutureTest;
   to["aprendizado exportacao"]=LearnExportTest;to["aprendizado relatorio"]=LearnReportTest;to["aprendizado janela"]=()=>LearnWindowTest(net);to["aprendizado consumo"]=LearnLoadTest;
  }
  static readonly DateTime L0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);static readonly RunContext LRun=new RunContext{Build="1",Engine="V1",Session="s",Config="c",Cohort="k"};static readonly LearnCosts LCosts=new LearnCosts{Amount=5,Gas=.02,Fee=.25,Slip=1,TakeProfit=30,Stop=15};
  static string LCa(int n){return "0xc"+n.ToString("x").PadLeft(39,'0');}
  static Token LToken(DateTime at,double price=1,double? liquidity=50000,string ca=null){var t=Safe(Quote(PoolA,price,liquidity));if(ca!=null){t.Address=ca;t.Pair="0xd"+ca.Substring(3);}t.Seen=t.FirstSeen=t.SecuritySeen=at;t.Permission=null;t.Photo=Photo.New;return t;}
  static LearnChoice[] Refusal(string why="Liquidez abaixo do minimo"){return new[]{new LearnChoice{Wallet="W1",Decision="recusada",Reason=why}};}
  static readonly LearnChoice[] Passed={new LearnChoice{Wallet="W1",Decision="aprovada",Reason="x",Setup="Momentum"}};
  static Dictionary<string,object> D(object o){return (Dictionary<string,object>)o;}
  static string[] Lacking(Dictionary<string,object> data,string why){object v;return D(data["faltam"]).TryGetValue(why,out v)?(string[])v:new string[0];}
  static LearnKeeper Keeper(string dir){var k=new LearnKeeper(dir);k.Elapsed=()=>LNow-L0;Check(k.Store.Flush(),"registro aberto");return k;}

  static void LearnSampleTest(){
   Check(LearnSchema.Fields.Select(f=>f.Name).Distinct().Count()==LearnSchema.Fields.Length&&LearnSchema.Fields.All(f=>f.About.Length>5&&f.Unit.Length>0),"cada campo tem nome unico, unidade e descricao");
   var t=LToken(L0);t.LP=null;t.Holders=0;t.BuyTax=101;t.Volume=null;var d=LearnSample.Of(t,L0,LearnSample.Refused,"o1",true,Refusal(),LCosts);var v=D(d["valores"]);
   Check((double)v["preco"]==1&&(double)v["liquidez"]==50000&&(int)v["honeypot"]==0&&(int)v["holders"]==0,"o zero que a fonte mandou e um valor");
   Check(!v.ContainsKey("lp_informada")&&Lacking(d,LearnSchema.NotSent).Contains("lp_informada")&&Lacking(d,LearnSchema.NotSent).Contains("volume_5m"),"LP sem informacao continua desconhecida");
   Check(!v.ContainsKey("imposto_compra")&&Lacking(d,LearnSchema.Invalid).Contains("imposto_compra"),"valor impossivel nao entra");
   Check(!v.ContainsKey("top10_rpc")&&Lacking(d,LearnSchema.NotAsked).Contains("top10_rpc")&&Lacking(d,LearnSchema.NotAsked).Contains("honeypot_simulado"),"fonte nunca consultada");
   Check(LearnSchema.Fields.All(f=>v.ContainsKey(f.Name)!=D(d["faltam"]).Values.Any(x=>((string[])x).Contains(f.Name))),"cada campo tem valor ou motivo da falta, nunca os dois");
   var c=(Dictionary<string,object>)((object[])d["carteiras"])[0];Check((string)c["decisao"]=="recusada"&&(string)c["motivo"]=="Liquidez abaixo do minimo"&&(double)D(d["custos"])["valor"]==5,"motivo da rejeicao e custos");
   // A source that answered after the moment stays out, whole.
   t=LToken(L0);t.SecuritySeen=L0.AddMilliseconds(1);d=LearnSample.Of(t,L0,LearnSample.Refused,"o1",true,Refusal(),LCosts);Check(!D(d["valores"]).ContainsKey("honeypot")&&!D(d["grupos"]).ContainsKey("contrato")&&Lacking(d,LearnSchema.Late).Contains("honeypot"),"auditoria que chegou depois nao entra");
   t=LToken(L0);t.SecuritySeen=DateTime.MinValue;t.SecurityIssue="HTTP 500";t.Honey=null;d=LearnSample.Of(t,L0,LearnSample.Refused,"o1",true,Refusal(),LCosts);Check(Lacking(d,LearnSchema.Failed).Contains("honeypot")&&!D(d["valores"]).ContainsKey("honeypot"),"API indisponivel vira falha, nunca aprovacao");
   var board=new[]{new StudyReading{Key="lp_queimada_pct",State=ReadingState.Proven,Value=0,Source="BNB Chain",Block=9,KnownAt=L0,Coverage=1,Trust=Trust.High},StudyReading.Missing("bundle_pct","sem capacidade",ReadingState.NotAsked),new StudyReading{Key="vendas_reais_n",State=ReadingState.Proven,Value=7,Source="BNB Chain",Block=10,KnownAt=L0.AddSeconds(1)}};
   d=LearnSample.Of(LToken(L0),L0,LearnSample.Approved,"o1",true,Passed,LCosts,board);var e=((object[])d["estudos"]).Select(D).ToArray();Check(e.Length==2&&(double)e[0]["valor"]==0&&!e[1].ContainsKey("valor")&&(string)e[1]["motivo"]=="sem capacidade","indicador da cadeia com zero comprovado, ausencia com motivo, e nada do futuro");
   Check(LearnSample.Id("a","p",L0)==LearnSample.Id("a","p",L0)&&LearnSample.Id("a","p",L0)!=LearnSample.Id("a","p",L0.AddMilliseconds(1)),"identidade estavel");
  }

  // Quotes at a fixed pace. shape gives price and liquidity for each minute; a negative price means that there is no reading.
  static LearnTrack Walk(Func<double,double[]> shape,double minutes=126,int pace=30,Action<Token> start=null){
   var t=LToken(L0);t.SecuritySeen=DateTime.UtcNow;if(start!=null)start(t);var a=LearnTrack.Start("id",t,L0,LCosts);for(int s=pace;s<=minutes*60;s+=pace){var now=L0.AddSeconds(s);var x=shape(s/60.0);if(x[0]>=0)a.See(LToken(now,x[0],x[1]),x[1]==0,now);a.Tick(now);}return a;
  }
  static void LearnOutcomeTest(){
   var up=Walk(m=>new[]{m<20?1+m/100:1.2-(m-20)/1000,50000});Check(up.Complete&&up.Horizons.Values.All(h=>h.State==LearnHorizon.Observed),"todos os horizontes observados");
   var h5=up.Horizons["5"];var h30=up.Horizons["30"];Check(Math.Abs(h5.Gross.Value-5)<.01&&h5.Net<h5.Gross&&h5.Ceiling>h5.Net&&Math.Abs(h30.Max.Value-20)<.01&&Math.Abs(h30.MaxMin.Value-20)<.01&&h5.Max<=5.01,"bruto, liquido, maxima e hora da maxima, sem olhar alem do horizonte: "+new JavaScriptSerializer().Serialize(new[]{h5,h30}));Check(h5.Exit=="estimada possível"&&h5.Collapse=="não visto"&&h5.LiquidityPct==100,"saida estimada");
   var hole=Walk(m=>new[]{m>6&&m<12?-1:1,50000.0});Check(hole.Horizons["5"].State==LearnHorizon.Observed&&hole.Horizons["15"].State==LearnHorizon.Partial&&hole.Horizons["15"].Why.Contains("sem preço")&&hole.Horizons["15"].Collapse=="desconhecido","lacuna aparece, e o que nao foi visto nao vira 'nao houve'");
   var silent=Walk(m=>new[]{m>4?-1:1,50000.0});Check(silent.Horizons["60"].State==LearnHorizon.Unknown&&!silent.Horizons["60"].Gross.HasValue&&!silent.Horizons["60"].Net.HasValue&&silent.Horizons["60"].Max==0,"sem cotacao, resultado desconhecido e nunca zero");
   // The pool is emptied while the source repeats the price.
   var rug=Walk(m=>new[]{1.0,m<10?50000:900});var r15=rug.Horizons["15"];Check(r15.Gross==0&&r15.Collapse=="sim"&&r15.CollapseMin==10&&r15.Exit.StartsWith("improvável")&&r15.LiquidityPct<2,"colapso de liquidez com preco congelado");Check(rug.Horizons["5"].Collapse=="não visto","antes do colapso nada se sabia");
   var empty=Walk(m=>new[]{1.0,m<10?50000:0});Check(empty.Horizons["15"].State==LearnHorizon.Unknown&&empty.Horizons["15"].Collapse=="sim"&&empty.Horizons["15"].Liquidity==0&&!empty.Horizons["15"].Net.HasValue,"pool vazio: sem preco, com o colapso registrado");
   var blink=Walk(m=>new[]{1.0,m==14.5?900:50000});Check(blink.Horizons["15"].Collapse=="não visto","uma leitura so nao e colapso");blink=Walk(m=>new[]{1.0,m==15?900:50000});Check(blink.Horizons["15"].Collapse=="suspeita","leitura isolada na hora do horizonte fica como suspeita");
   var tax=Walk(m=>new[]{1.1,50000.0},126,30,t=>{t.SellTax=null;});Check(!tax.Horizons["30"].Net.HasValue&&tax.Horizons["30"].Ceiling.HasValue&&tax.Horizons["30"].Exit.StartsWith("desconhecida"),"imposto desconhecido: sem liquido, e o teto fica separado");
   var wild=Walk(m=>new[]{m==3?20.0:1,50000.0});Check(wild.Horizons["5"].Extreme&&wild.Horizons["5"].Max==0,"preco extremo fica marcado e nao vira maxima");
   wild=Walk(m=>new[]{m>=3&&m<10?20.0:1,50000.0});Check(wild.Horizons["5"].Extreme&&Math.Abs(wild.Horizons["5"].Max.Value-1900)<.01&&wild.Horizons["5"].Net>1000,"alta extrema que se repete e um fato");
   var dead=Walk(m=>new[]{m<4.9?1:.0001,m<4.9?50000:100.0});Check(dead.Horizons["5"].Min<-99&&dead.Horizons["5"].Net<=-90&&dead.Horizons["15"].Collapse=="sim","preco e liquidez somem juntos: a perda entra na conta, e nao some como erro da fonte: "+new JavaScriptSerializer().Serialize(dead.Horizons["5"]));
   var a=LearnTrack.Start("id",LToken(L0),L0,LCosts);Check(!a.See(LToken(L0),false,L0.AddSeconds(5))&&!a.See(LToken(L0.AddSeconds(90)),false,L0.AddSeconds(60))&&!a.See(LToken(L0.AddSeconds(10)),false,L0.AddSeconds(80)),"cotacao da propria amostra, do futuro ou velha nao conta");
   Check(a.See(LToken(L0.AddSeconds(30)),false,L0.AddSeconds(30))&&!a.See(LToken(L0.AddSeconds(20),5),false,L0.AddSeconds(31))&&a.Max==0,"cotacao fora de ordem nao conta");var other=LToken(L0.AddSeconds(40),9);other.Pair=PoolB;Check(!a.See(other,false,L0.AddSeconds(40)),"outro pool do mesmo contrato nao conta");
   a.Tick(L0.AddMinutes(1),"relógio");Check(a.Complete&&a.Horizons.Values.All(h=>h.State==LearnHorizon.Unknown&&h.Why=="relógio"),"mudanca do relogio encerra com motivo");
  }

  // The counter of the tests goes with the invented clock.
  static DateTime LNow;static void LTick(LearnKeeper k,DateTime now){LNow=now;k.Tick(now,LRun);}static bool LReady(LearnKeeper k,DateTime now){LNow=now;return k.Ready(now);}
  static string LTake(LearnKeeper k,Token t,DateTime now,string kind,ICollection<LearnChoice> c,LearnCosts costs,RunContext run){LNow=now;return k.Take(t,now,kind,c,costs,run);}
  static void LearnKeeperTest(){
   string dir=Path.Combine(NewFolder(),"d");var k=Keeper(dir);var now=L0;
   LTick(k,now);string a=LTake(k,LToken(now),now,LearnSample.Refused,Refusal(),LCosts,LRun);Check(a!=null&&k.Active==1,"rejeicao vira amostra");
   Check(LTake(k,LToken(now.AddSeconds(20)),now.AddSeconds(20),LearnSample.Refused,Refusal(),LCosts,LRun)==null,"a mesma recusa nao se repete");Check(LTake(k,LToken(now.AddSeconds(20)),now.AddSeconds(20),LearnSample.Refused,Refusal("Volume abaixo do minimo"),LCosts,LRun)==null,"outra recusa logo depois fica contada, sem amostra");
   var t6=now.AddMinutes(6);Check(LTake(k,LToken(t6),t6,LearnSample.Refused,Refusal("Volume abaixo do minimo"),LCosts,LRun)!=null,"outro filtro depois de cinco minutos");
   var t7=now.AddMinutes(7);Check(LTake(k,LToken(t7),t7,LearnSample.Approved,Passed,LCosts,LRun)!=null&&LTake(k,LToken(t7.AddSeconds(5)),t7.AddSeconds(5),LearnSample.Approved,Passed,LCosts,LRun)==null&&LTake(k,LToken(t7.AddSeconds(9)),t7.AddSeconds(9),LearnSample.Bought,Passed,LCosts,LRun)!=null,"aprovacao uma vez, entrada sempre");
   var old=LToken(now);Check(LTake(k,old,now.AddMinutes(3),LearnSample.Refused,Refusal("z"),LCosts,LRun)==null,"cotacao antiga nao vira amostra");var frozen=LToken(t7);frozen.Address=LCa(1);frozen.FirstSeen=t7.AddHours(-1);
   var curve=LToken(t7,1,null,LCa(2));Check(LTake(k,curve,t7,LearnSample.Refused,Refusal(),LCosts,LRun)==null&&k.Counts.Keys.Any(x=>x.StartsWith("fora: "))&&k.Counts["oportunidades"]==1,"o que fica fora e contado com o motivo");
   var next=now.AddMinutes(126);Check(LTake(k,LToken(next),next,LearnSample.Refused,Refusal(),LCosts,LRun)!=null&&k.Counts["oportunidades"]==2,"depois de duas horas, outra oportunidade");
   LTick(k,next.AddMinutes(10));Check(k.Active==1,"as antigas terminaram com o motivo: "+k.Active);LTick(k,next.AddHours(1));Check(k.Store.Flush(),"gravado");var all=k.Store.Read().ToArray();
   Check(all.Count(e=>e.Type==LearnSchema.Sample)==5&&all.Count(e=>e.Type==LearnSchema.Outcome)>=4&&all.Any(e=>e.Type==LearnSchema.Coverage),"amostras, resultados e cobertura em registros separados");
   Check(all.Where(e=>e.Type==LearnSchema.Sample).All(e=>!new JavaScriptSerializer().Serialize(e.Data).Contains("horizontes"))&&all.Where(e=>e.Type==LearnSchema.Sample).Select(e=>e.Text("oportunidade")).Distinct().Count()==2,"nenhum resultado dentro da amostra");
   // The clock of the computer jumps while the counter goes on normally.
   dir=Path.Combine(NewFolder(),"d");k=Keeper(dir);var run=TimeSpan.Zero;k.Elapsed=()=>run;k.Tick(L0,LRun);LTake(k,LToken(L0),L0,LearnSample.Refused,Refusal(),LCosts,LRun);run=TimeSpan.FromSeconds(1);k.Tick(L0.AddHours(-3),LRun);k.Store.Flush();Check(k.Active==0&&k.Store.Read().Where(e=>e.Type==LearnSchema.Coverage).Any(e=>D(e["contagem"]).ContainsKey("mudança do relógio")),"relogio incorreto encerra o que estava aberto");
   Check(k.Store.Read().Where(e=>e.Type==LearnSchema.Outcome).All(e=>D(e["horizontes"]).Values.All(h=>D(h)["estado"].Equals(LearnHorizon.Unknown)&&D(h)["motivo"].ToString().Contains("relógio"))),"com o motivo escrito");
   // No place, no space.
   k=Keeper(Path.Combine(NewFolder(),"d"));LTick(k,L0);for(int i=1;i<=LearnKeeper.ActiveLimit+3;i++)LTake(k,LToken(L0,1,50000,LCa(i)),L0,LearnSample.Refused,Refusal(),LCosts,LRun);Check(k.Active==LearnKeeper.ActiveLimit&&k.Counts["sem vaga"]==3,"sem vaga, a amostra fica e o resultado diz por que");
   k.Store.Flush();Check(k.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Sample}}).Count()==LearnKeeper.ActiveLimit+3&&k.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Outcome}}).Count()==3,"nenhuma sumiu");
  }

  static void LearnResumeTest(){
   string dir=Path.Combine(NewFolder(),"d");var k=Keeper(dir);LTick(k,L0);string id=LTake(k,LToken(L0),L0,LearnSample.Refused,Refusal(),LCosts,LRun);var m=L0;
   for(int s=30;s<=360;s+=30){m=L0.AddSeconds(s);k.See(LToken(m,1+s/1000.0),false,m);LTick(k,m);}k.Close(m,LRun);Check(File.Exists(Path.Combine(dir,"andamento.json")),"andamento guardado");
   Func<LearnKeeper,Dictionary<string,object>> finish=x=>{for(int s=1200;s<=7600;s+=30){var n=L0.AddSeconds(s);x.See(LToken(n,1.1),false,n);LTick(x,n);}x.Store.Flush();return D(x.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Outcome}}).Single(e=>e.Text("amostra")==id)["horizontes"]);};
   string crash=Path.Combine(NewFolder(),"d");CopyFolder(dir,crash);string broken=Path.Combine(NewFolder(),"d");CopyFolder(dir,broken);
   k=Keeper(dir);Check(LReady(k,L0.AddMinutes(19))&&k.Active==1,"continua depois de reiniciar");var h=finish(k);
   Check((string)D(h["5"])["estado"]==LearnHorizon.Observed&&(string)D(h["15"])["estado"]==LearnHorizon.Unknown&&(string)D(h["15"])["motivo"]=="o programa estava fechado"&&(string)D(h["30"])["estado"]==LearnHorizon.Partial&&Math.Abs(Convert.ToDouble(D(h["30"])["max"])-36)<.01,"o que foi visto antes fica, e o tempo fechado aparece como lacuna");
   k=Keeper(dir);Check(LReady(k,L0.AddHours(3))&&k.Active==0,"o que ja tem resultado nao volta");Check(LTake(k,LToken(L0.AddMinutes(50)),L0.AddMinutes(50),LearnSample.Refused,Refusal(),LCosts,LRun)!=null,"passadas as duas horas, a oportunidade antiga saiu da memoria");
   // A fall of the program before the state was written, and a state that cannot be read.
   File.Delete(Path.Combine(crash,"andamento.json"));File.AppendAllText(Directory.GetFiles(crash,"*.jsonl").Single(),"{\"meio escrito");k=Keeper(crash);Check(LReady(k,L0.AddMinutes(19))&&k.Active==1&&k.Store.Rows==2,"sem o andamento, a amostra volta do proprio registro, e a linha cortada sai");h=finish(k);
   Check((string)D(h["5"])["estado"]==LearnHorizon.Unknown&&(string)D(h["30"])["estado"]==LearnHorizon.Partial&&Math.Abs(Convert.ToDouble(D(h["30"])["max"])-10)<.01,"nada foi inventado para o tempo perdido");
   File.WriteAllText(Path.Combine(broken,"andamento.json"),"{quebrado");k=Keeper(broken);Check(LReady(k,L0.AddMinutes(1))&&k.Active==1&&LTake(k,LToken(L0.AddMinutes(1)),L0.AddMinutes(1),LearnSample.Refused,Refusal(),LCosts,LRun)==null,"andamento ilegivel nao derruba, e a mesma oportunidade nao comeca de novo");
  }
  static void CopyFolder(string from,string to){Directory.CreateDirectory(to);foreach(var f in Directory.GetFiles(from))File.Copy(f,Path.Combine(to,Path.GetFileName(f)));}

  static HistoryEvent LearnFact(int i,DateTime at){return new HistoryEvent{Id="id"+i,Type="amostra",At=History.Text(at),Run=LRun,Data=new Dictionary<string,object>{{"n",i}}};}
  static void LearnDaysTest(){
   string dir=Path.Combine(NewFolder(),"d");var day=L0;var s=new HistoryStore(dir,2);s.Clock=()=>day;for(int d=0;d<6;d++){day=L0.AddDays(d);for(int i=0;i<50;i++)s.Add(LearnFact(d*100+i,day));Check(s.Flush(),"gravado");}
   Check(Directory.GetFiles(dir,"*.jsonl").Length==1&&Directory.GetFiles(dir,"*.gz").Length==5&&s.Read().Count()==300,"um arquivo por dia, e o dia anterior ja compactado");
   Func<HistoryStore> open=()=>{var x=new HistoryStore(dir,2);x.Clock=()=>day;x.Open();x.Flush();return x;};int seen=0;var again=new HistoryStore(dir,2){Seen=e=>seen++};again.Clock=()=>day;Check(again.Flush()&&again.Rows==300&&again.LastSeq==300&&seen==100&&again.Problems.Length==0,"so os ultimos dias sao lidos ao abrir: "+seen+", "+string.Join("; ",again.Problems));
   Check(again.Read().Select(e=>e.Seq).SequenceEqual(Enumerable.Range(1,300).Select(i=>(long)i)),"a leitura inteira continua possivel");again.Add(LearnFact(9999,day));again.Flush();Check(open().Rows==301,"continua a mesma cadeia");
   File.Delete(Path.Combine(dir,"indice.json"));Check(open().Rows==301&&open().Problems.Length==0,"sem indice, tudo e lido e conferido");
   Check(File.Exists(Path.Combine(dir,"indice.json")),"o indice e refeito");var first=Directory.GetFiles(dir,"*.gz").OrderBy(x=>x).ToArray();File.Delete(first[1]);Check(open().Problems.Any(p=>p.Contains("faltam registros")),"um dia apagado aparece com o indice");File.Delete(Path.Combine(dir,"indice.json"));Check(open().Problems.Any(p=>p.Contains("linhas que faltam")),"e sem ele");
   // An index that lies about a file is not believed.
   var third=File.ReadAllBytes(first[2]);third[third.Length/2]^=0x55;File.WriteAllBytes(first[2],third.Concat(new byte[]{0}).ToArray());Check(open().Problems.Length>1,"arquivo trocado e lido de novo e denunciado");
   string month=Path.Combine(NewFolder(),"m");var plain=new HistoryStore(month);plain.Clock=()=>L0;plain.Add(LearnFact(1,L0));plain.Flush();Check(File.Exists(Path.Combine(month,"eventos-202601.jsonl"))&&!File.Exists(Path.Combine(month,"indice.json")),"o historico permanente continua por mes, sem indice");
  }

  // One invented sample with its result, without the program.
  static IEnumerable<HistoryEvent> LearnPair(int n,DateTime at,string ca,string creator=null,double end=1.1,double liquidity=50000,Action<Dictionary<string,object>> change=null,bool result=true){
   var t=LToken(at,1,liquidity,ca);t.Creator=creator;var e=new HistoryEvent{Seq=n*2,Type=LearnSchema.Sample,At=History.Text(at),Run=LRun,Id="a"+n,Data=LearnSample.Of(t,at,LearnSample.Refused,"o"+n,true,Refusal(),LCosts)};if(change!=null)change(e.Data);yield return Reread(e);if(!result)yield break;
   var k=LearnTrack.Start(e.Id,t,at,LCosts);for(int s=60;s<=126*60;s+=60){var x=LToken(at.AddSeconds(s),end,liquidity,ca);k.See(x,false,x.Seen);k.Tick(x.Seen);}yield return Reread(new HistoryEvent{Seq=n*2+1,Type=LearnSchema.Outcome,At=History.Text(at.AddMinutes(126)),Run=LRun,Id="r"+n,Data=k.Data()});
  }
  static HistoryEvent Reread(HistoryEvent e){var js=new JavaScriptSerializer();return js.Deserialize<HistoryEvent>(js.Serialize(e));}
  static void LearnSplitTest(){
   var all=new List<HistoryEvent>();for(int i=0;i<100;i++)all.AddRange(LearnPair(i,L0.AddHours(i),LCa(1000+i)));var d=LearnSet.Of(all);Check(d.Flaws.Count==0&&d.NoDivision==null&&d.Groups==100,"conferidas: "+string.Join(",",d.Flaws.Keys));
   Func<string,LearnRow[]> part=p=>d.Rows.Where(r=>r.Part==p).ToArray();var a=part(LearnSet.Train);var b=part(LearnSet.Validation);var c=part(LearnSet.Test);Check(a.Length>=56&&b.Length>=16&&c.Length==20&&a.Max(r=>r.At)<b.Min(r=>r.At)&&b.Max(r=>r.At)<c.Min(r=>r.At),"ordem do tempo, nunca sorteio");
   Check(a.All(r=>r.At.AddMinutes(125)<b.Min(x=>x.At))&&d.Rows.Where(r=>r.Part==LearnSet.Out).All(r=>r.PartWhy.Contains("atravessa"))&&d.Rows.Count(r=>r.Part==LearnSet.Out)>0,"nenhum resultado do treino termina dentro da validacao");
   // The same contract later, and another contract of the same creator: one group, in one part only.
   string who="0x"+new string('7',40);all.AddRange(LearnPair(200,L0.AddHours(5).AddMinutes(1),LCa(5000),who));all.AddRange(LearnPair(201,L0.AddHours(95).AddMinutes(1),LCa(5001),who));all.AddRange(LearnPair(202,L0.AddHours(90).AddMinutes(1),LCa(1003)));all=all.OrderBy(e=>e.At,StringComparer.Ordinal).ToList();d=LearnSet.Of(all);
   Func<string,LearnRow> row=id=>d.Rows.Single(r=>r.Id==id);Check(row("a200").Group==row("a201").Group&&row("a200").Part==LearnSet.Train&&row("a201").Part==LearnSet.Out&&row("a202").Part==LearnSet.Out&&row("a202").PartWhy.Contains("parte anterior"),"o mesmo token ou criador nunca aparece em duas partes");Check(row("a200").Weight==.5&&d.Rows.Where(r=>r.Part!=LearnSet.Out).GroupBy(r=>r.Group).All(g=>g.Select(r=>r.Part).Distinct().Count()==1),"peso dividido no grupo");
   var many=new List<HistoryEvent>();for(int i=0;i<100;i++)many.AddRange(LearnPair(i,L0.AddHours(i),LCa(1000+i),i<30?who:null));d=LearnSet.Of(many);Check(d.CommonCreators==1&&d.Groups==100,"endereco comum a muitos contratos nao liga ninguem");
   var few=LearnSet.Of(LearnPair(1,L0,LCa(1)));Check(few.NoDivision!=null&&few.Rows[0].Part==LearnSet.Out,"sem grupos bastantes, sem divisao");
   var again=LearnSet.Of(all);var cut1=again.Cut1;var cut2=again.Cut2;all.AddRange(LearnPair(300,L0.AddHours(300),LCa(9000)));Check(LearnSet.Of(all,cut1,cut2).Rows.Where(r=>r.Id!="a300").Select(r=>r.Part).SequenceEqual(again.Rows.Select(r=>r.Part)),"com os cortes guardados, dados novos nao mudam as partes");
  }

  static void LearnFutureTest(){
   Func<Action<Dictionary<string,object>>,string> flaw=change=>LearnSet.Of(LearnPair(1,L0,LCa(1),null,1.1,50000,change)).Rows.Single().Flaw;string later=History.Text(L0.AddSeconds(1));
   Check(flaw(null)==null,"amostra correta");Check(flaw(x=>x["cotacao_utc"]=later).Contains("futuro"),"cotacao posterior");Check(flaw(x=>D(x["grupos"])["contrato"]=new object[]{"GoPlus",later}).Contains("futuro"),"auditoria posterior");Check(flaw(x=>x["estudos"]=new object[]{new Dictionary<string,object>{{"nome","lp_livre_pct"},{"conhecido",later}}}).Contains("lp_livre_pct"),"indicador posterior");
   Check(flaw(x=>x["esquema"]="S0").Contains("esquema")&&flaw(x=>D(x["valores"]).Remove("preco"))=="sem preço"&&flaw(x=>x["rede"]="base")=="outra rede","esquema, preco e rede");
   var pair=LearnPair(1,L0,LCa(1)).ToArray();D(D(pair[1].Data["horizontes"])["60"])["lido_min"]=59.0;Check(LearnSet.Of(pair).Rows[0].Flaw.Contains("antes do horizonte"),"resultado lido cedo demais");
   var twice=LearnPair(1,L0,LCa(1)).Concat(LearnPair(1,L0,LCa(1)));Check(LearnSet.Of(twice).Rows.Count==1&&LearnSet.Of(twice).Flaws["repetida"]==1,"amostra repetida");
   var close=LearnPair(1,L0,LCa(1)).Concat(LearnPair(2,L0.AddMinutes(30),LCa(1)));Check(LearnSet.Of(close).Rows[1].Flaw.Contains("sobreposta"),"duas oportunidades do mesmo pool nao dividem o resultado");Check(LearnSet.Of(LearnPair(1,L0,LCa(1)).Skip(1)).Orphans==1,"resultado sem amostra");
   // The same past gives the same sample, whatever comes later.
   Func<double,string> sample=end=>new JavaScriptSerializer().Serialize(LearnPair(1,L0,LCa(1),null,end).First());Check(sample(.1)==sample(9),"o futuro nao muda a amostra");
  }

  static void LearnExportTest(){
   string root=NewFolder(),dir=Path.Combine(root,"d"),to=Path.Combine(root,"x"),full=Path.Combine(root,"y");var s=new HistoryStore(dir,2);Action<int,int> add=(from,until)=>{for(int i=from;i<until;i++)foreach(var e in LearnPair(i,L0.AddHours(i),LCa(1000+i)))s.Add(e);s.Flush();};LearnSet set;add(0,20);
   Check(LearnSet.Export(s,to,out set).StartsWith("40 registros novos")&&set.Rows.Count==20,"primeira exportacao");add(20,30);s.Add(new HistoryEvent{Type=LearnSchema.Coverage,At=History.Text(L0),Run=LRun,Id="c1",Data=new Dictionary<string,object>{{"pools_avaliados",3},{"contagem",new Dictionary<string,object>{{"fora: x",2}}}}});s.Flush();
   File.AppendAllText(Path.Combine(to,"amostras.csv"),"linha de uma exportacao que caiu no meio");string said=LearnSet.Export(s,to,out set);Check(said.StartsWith("21 ")&&said.Contains("continua valendo"),"so o que e novo: "+said);LearnSet.Export(s,full,out set);
   foreach(var f in new[]{"amostras.csv","resultados.csv","indicadores.csv","cobertura.csv","divisao.csv","dicionario.csv"})Check(File.ReadAllText(Path.Combine(to,f))==File.ReadAllText(Path.Combine(full,f)),"por partes ou de uma vez, o mesmo arquivo: "+f);
   var rows=CsvFile.Rows(new StringReader(File.ReadAllText(Path.Combine(to,"amostras.csv")))).ToArray();Check(rows.Length==31&&rows.All(r=>r.Length==rows[0].Length)&&rows[0].Contains("liquidez")&&!rows[0].Any(h=>h.Contains("liquido")||h.Contains("bruto")),"tabela de amostras inteira e sem resultado");
   int lp=Array.IndexOf(rows[0].ToArray(),"lp_informada"),mint=Array.IndexOf(rows[0].ToArray(),"mint");Check(rows[1][lp]==""&&rows[1][mint]=="0","ausente vazio, zero e zero");Check(CsvFile.Rows(new StringReader(File.ReadAllText(Path.Combine(to,"resultados.csv")))).Count()==1+30*5&&CsvFile.Rows(new StringReader(File.ReadAllText(Path.Combine(to,"divisao.csv")))).Count()==31,"resultados e divisao");
   Check(LearnSet.Export(s,to,out set).StartsWith("0 "),"nada novo");File.WriteAllText(Path.Combine(to,"resultados.csv"),"cortado");Check(LearnSet.Export(s,to,out set).Contains("escrito de novo")&&File.ReadAllText(Path.Combine(to,"resultados.csv"))==File.ReadAllText(Path.Combine(full,"resultados.csv")),"arquivo cortado e refeito");
   var other=new HistoryStore(Path.Combine(root,"d2"),2);foreach(var e in LearnPair(77,L0,LCa(7)))other.Add(e);other.Flush();Check(LearnSet.Export(other,to,out set).Contains("outros registros")&&set.Rows.Count==1,"pasta de outros registros nao se mistura");
  }

  static void LearnReportTest(){
   string none=LearnReport.Text(LearnSet.Of(new HistoryEvent[0]));Check(none.Contains("Ainda não há amostras"),"sem dados");var all=new List<HistoryEvent>();for(int i=0;i<100;i++)all.AddRange(LearnPair(i,L0.AddHours(i),LCa(1000+i),null,i>=80?5:1.1,50000,null,i%10!=0));string text=LearnReport.Text(LearnSet.Of(all));
   foreach(var part in new[]{"QUANTIDADE","RESULTADOS","COBERTURA DOS INDICADORES","QUALIDADE","DIVISÃO POR TEMPO","POSSÍVEIS VIESES","LIMITES PARA UM TREINO FUTURO","Oportunidades únicas (um pool por 125 minutos): 100","não declara que o sistema está pronto","Líquido estimado","ainda sem resultado 10%"})Check(text.Contains(part),"relatorio traz: "+part);
   Check(!text.Contains("400,0%"),"o resultado da parte de teste nao aparece");Check(LearnReport.Text(LearnSet.Of(all.Concat(all.Select((e,i)=>{var c=Reread(e);return c;})))).Contains("repetida 100"),"defeitos aparecem");
  }

  static void LearnWindowTest(FakeNet net){
   string data=NewFolder();Moments.Reset();ReadingBoard.Reset();Studies.Use(null);
   try{
    // Before the permanent history opens there is no version nor cohort to write: the collection waits, and closing then is not a failure.
    using(var f=Open(NewFolder())){var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;f.learning.Store.Flush();f.CaptureDecision(t,W,"cedo demais");f.ChainStudiesTick(DateTime.UtcNow);f.CloseChainStudies();Check(f.journal==null&&!f.logs.Text.Contains("falha isolada"),"sem historico, nada falha: "+f.logs.Text);}
    using(var f=Open(data)){
     Check(f.learning!=null&&f.learning.Store.Flush()&&Moments.Listeners.Any(x=>x.Study=="dados"),"coleta ligada desde o inicio, sem consulta");f.HealthHeartbeat("Inicio");f.book=f.books[W];int hits;lock(net.Hits)hits=net.Hits.Values.Sum();
     var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");ReadingBoard.Put(AssetKey.Of(t),new StudyReading{Key="lp_queimada_pct",State=ReadingState.Proven,Value=0,Source="BNB Chain",Block=5,Trust=Trust.High});System.Threading.Thread.Sleep(40);
     f.CaptureDecision(t,W,"motivo de teste");f.ChainStudiesTick(DateTime.UtcNow);f.learning.Store.Flush();var one=f.learning.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Sample}}).Single();
     Check(one.Text("ca")==CA.ToLowerInvariant()&&one.Run.Build==MainForm.BuildNumber.ToString()&&one.Run.Cohort.Length>0&&((System.Collections.IEnumerable)one["estudos"]).Cast<object>().Count()==1,"avaliacao vira amostra com versao, coorte e indicadores do quadro");
     Check(f.BuyCore(t,5,"teste",null,"Momentum"),"compra virtual");f.ChainStudiesTick(DateTime.UtcNow);f.learning.Store.Flush();var bought=f.learning.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Sample}}).Single(e=>e.Text("momento")==LearnSample.Bought);
     var wallet=((System.Collections.IEnumerable)bought["carteiras"]).Cast<Dictionary<string,object>>().Single();Check((string)wallet["carteira"]==W&&(string)wallet["posicao"]==f.book.Positions[0].PositionId&&bought.Text("oportunidade")==one.Text("oportunidade")&&Convert.ToDouble(D(bought["valores"])["preco"])==1,"entrada com a posicao, na mesma oportunidade");
     // Emptied pools do not come as quotes, and without them the refused tokens would look better than they are.
     int active=f.learning.Active;Check(active==2,"as duas em acompanhamento");System.Threading.Thread.Sleep(30);var none=Quote(PoolA,1,0);none.Price=null;none.Photo=Photo.Unjudged;var asked=new HashSet<string>(StringComparer.OrdinalIgnoreCase){CA};f.AdvanceShadows(new Dictionary<string,Token>(),asked,DateTime.UtcNow,null,ByPool(new[]{none}));
     string text=f.ChainReports().Single(r=>r.Front=="D").Text;Check(text.Contains("Coleta: registrando")&&text.Contains("Em acompanhamento: 2"),"situacao na tela: "+text);
     string stage=NewFolder();f.ExportChainStudies(stage);var sent=Directory.GetFiles(stage,"*",SearchOption.AllDirectories);Check(sent.Any(x=>x.EndsWith("dados-prontidao.txt"))&&sent.All(x=>!File.ReadAllText(x).Contains(CA)),"o diagnostico leva so o resumo");
     Prefs524(f,false);f.CaptureDecision(t,"Outra","outro motivo");f.ChainStudiesTick(DateTime.UtcNow);f.learning.Store.Flush();Check(f.learning.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Sample}}).Count()==2,"desligada, nada novo entra");Studies.Use(null);
     int after;lock(net.Hits)after=net.Hits.Values.Sum();Check(after==hits,"nenhuma consulta a rede");string to=Path.Combine(NewFolder(),"base");f.LearnExport(to);var wait=Stopwatch.StartNew();while(!File.Exists(Path.Combine(to,"manifesto.json"))&&wait.ElapsedMilliseconds<20000){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(20);}Check(File.Exists(Path.Combine(to,"manifesto.json")),"exportacao pela tela");
     f.CloseChainStudies();Check(f.learning==null&&!Moments.Listeners.Any(x=>x.Study=="dados"),"encerrada");
    }
    var k=Keeper(Path.Combine(data,"estudos-cadeia","dados"));Check(LReady(k,DateTime.UtcNow)&&k.Active==2,"depois de fechar, o acompanhamento continua");
   }finally{Moments.Reset();ReadingBoard.Reset();Studies.Use(null);}
  }
  static void Prefs524(MainForm f,bool on){Studies.Use(new Dictionary<string,bool>{{Studies.Collection,on}});}

  void DemoLearning(){var all=new List<HistoryEvent>();for(int i=0;i<60;i++)all.AddRange(LearnPair(i,L0.AddHours(i),LCa(1000+i),null,i%3==0?.4:1.1));learnText=LearnReport.Text(LearnSet.Of(all));learnTextAt=DateTime.UtcNow;learning.Store.Flush();}
  // Testes.exe --aprendizado <copy of the folder of the data> <folder of the files>: the same export, without the program.
  internal static int LearnTool(string from,string to){var s=new HistoryStore(from,LearnKeeper.DaysRead);LearnSet set;Console.WriteLine(LearnSet.Export(s,to,out set));Console.WriteLine(LearnReport.Text(set));return 0;}

  // A day of samples in the size that the real program would produce, to know what it costs.
  static void LearnLoadTest(){
   string dir=Path.Combine(NewFolder(),"d");var k=Keeper(dir);k.Elapsed=()=>TimeSpan.FromSeconds(clockLearn);clockLearn=0;long before=GC.GetTotalMemory(true);var w=Stopwatch.StartNew();const int perHour=140,hours=6;double worst=0;int taken=0;var live=new List<Token>();
   for(int m=0;m<hours*60;m++){
    clockLearn=m*60;var now=L0.AddMinutes(m);var one=Stopwatch.StartNew();for(int i=0;i<perHour/60+1;i++){var t=LToken(now,1,50000,LCa(++taken));k.Take(t,now,LearnSample.Refused,Refusal(),LCosts,LRun);live.Add(t);}if(live.Count>400)live.RemoveRange(0,live.Count-400);
    foreach(var t in live){var q=LToken(now.AddSeconds(1),1.01,50000,t.Address);k.See(q,false,now.AddSeconds(1));}k.Tick(now.AddSeconds(1),LRun);worst=Math.Max(worst,one.Elapsed.TotalMilliseconds);
   }
   double ms=w.Elapsed.TotalMilliseconds;k.Store.Flush();long memory=GC.GetTotalMemory(true)-before;long disk=k.Store.Bytes;var r=Stopwatch.StartNew();var d=LearnSet.Read(k.Store);
   Console.WriteLine("  "+taken+" amostras: "+(ms/(hours*60)).ToString("0.0")+" ms por minuto simulado, pior "+worst.ToString("0")+" ms, memoria "+memory/1024+" KB, "+disk/taken+" bytes por amostra com resultado, leitura "+r.ElapsedMilliseconds+" ms, em acompanhamento "+k.Active);
   Check(d.Rows.Count==taken&&d.Flaws.Count==0&&memory<40000000&&disk/taken<9000&&k.Active<=3*126,"consumo dentro do esperado");
  }
  static double clockLearn;
 }
}
