using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static readonly DateTime RugDay=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);
  static QuoteSight Sight(double clock,double? price,double? liquidity,Photo photo=Photo.New,string flow="Monitor",string source="DEX Screener (publico)",string pair=null){return new QuoteSight{Asset=new AssetKey(CA,pair??PoolA,"pancakeswap"),Flow=flow,Source=source,At=RugDay.AddSeconds(clock),Clock=clock,Price=price,Liquidity=liquidity,Photo=photo};}
  static LiquidityWatch RugCalm(double liquidity=100000){var w=new LiquidityWatch();for(int i=0;i<5;i++)Check(w.See(Sight(i*10,1,liquidity*(1+i*.002)))==null,"pool em paz");return w;}
  static void RugWatch(){
   var c=RugCalm().See(Sight(50,1.0007,15,Photo.Unsure,"Shadow"));Check(c!=null&&c.Refused&&c.PriceStopped&&c.Kind=="liquidez sumiu com o preço parado"&&c.Flow=="Shadow"&&c.Verdict==CollapseCase.Open,"liquidez some, preco parado, em cotacao que o motor recusou");
   Check(RugCalm().See(Sight(50,null,0)).Kind=="liquidez sumiu"&&RugCalm().See(Sight(50,.01,6000)).Kind=="liquidez sumiu","pool zerado e queda junto com o preco");
   Check(RugCalm().See(Sight(50,1,45000)).Kind=="liquidez retirada com o preço parado"&&RugCalm().See(Sight(50,.25,50000*.99))==null,"retirada de metade e suspeita, venda grande que leva o preco junto nao e");
   Check(RugCalm().See(Sight(50,1,15,Photo.Older))==null&&RugCalm().See(Sight(50,1,null))==null&&RugCalm(500).See(Sight(50,1,1))==null,"copia antiga, liquidez desconhecida e pool minusculo nao avisam");
   Check(RugCalm().See(Sight(50,1,40000,Photo.New,"Monitor","GeckoTerminal (publico)")).Kind=="fontes divergem na liquidez","duas fontes com liquidez diferente");
   var w=RugCalm();Check(w.See(Sight(50,1,15,Photo.Unsure))!=null&&w.See(Sight(60,1,100000))==null&&w.See(Sight(70,1,15,Photo.Unsure))!=null,"a cotacao recusada nao vira a referencia do pool");w.Rest(Sight(0,1,1).Asset,70);Check(w.See(Sight(80,1,15))==null&&w.See(Sight(371,1,15))!=null,"descanso depois de um caso");
   Check(new LiquidityWatch().See(Sight(0,1,15))==null&&RugCalm().See(Sight(5000,1,15))==null,"sem referencia recente nao ha queda");
   var held=new[]{Sight(0,1,1).Asset};w=RugCalm();for(int t=50;t<=90;t+=10)w.See(Sight(t,1,5000,Photo.New,"Monitor","DEX Screener (publico)",PoolB));Check(w.Missing(held,RugDay,80).Count==0,"menos de 45 s ainda e normal");var gone=w.Missing(held,RugDay,90).Single();Check(gone.Kind=="pool sumiu da fonte"&&gone.Held&&w.Missing(held,RugDay,91).Count==0,"pool some da fonte, uma vez so");
   Check(RugCalm().Missing(held,RugDay,200).Count==0,"fonte inteira fora do ar nao e o pool");
   w=new LiquidityWatch();for(int i=0;i<LiquidityWatch.MostPools+200;i++)w.See(Sight(i*.01,1,5000,Photo.New,"Scanner","x","0x"+i.ToString("x").PadLeft(40,'0')));Check(w.Count<=LiquidityWatch.MostPools,"memoria com limite");
  }
  static CollapseCase RugCase(double liquidity=100000,double price=.05){return new CollapseCase{Id="t",Address=CA,Pair=PoolA,Dex="pancakeswap",Kind="teste",Suspected=RugDay,RefLiquidity=liquidity,RefPrice=price};}
  static CollapseCase RugTwo(CollapseCase c,PoolState s,double clock=1){CollapseCheck.Apply(c,s,clock,100);s.Node+="2";CollapseCheck.Apply(c,s,clock+1,100);return c;}
  static PoolState RugAt(double paid,double tokens,string node="a",long block=9){return new PoolState{Node=node,Block=block,Stamp=new ChainStamp{BlockAt=RugDay,Age=1},Paid=paid,Tokens=tokens,Unit=1,Liquidity=2*paid,Root=Math.Sqrt(paid*tokens)};}
  static void RugConfirm(){
   Func<CollapseCase,string,StudyReading> say=(c,k)=>{var all=CollapseCheck.Readings(c);foreach(var i in all)Check(StudyReading.Flaw(i)==null,i.Key+": "+StudyReading.Flaw(i));return all.FirstOrDefault(i=>i.Key==k);};
   Action<CollapseCase,string> never=(c,what)=>{var i=say(c,"liquidez_colapso");Check(!c.Real&&!c.ConfirmedUtc.HasValue&&!c.ConfirmS.HasValue&&i.State!=ReadingState.Proven&&i.Trust!=Trust.High&&i.Operators!=2&&say(c,"colapso_confirmado_utc")==null&&say(c,"colapso_causa")==null&&(say(c,"saida_possivel")==null||!say(c,"saida_possivel").Has),what);};
   // Two that agree. The first answer is only evidence, and each one keeps its own time.
   var gone=RugCase();Check(!CollapseCheck.Apply(gone,RugAt(5,100),4,100,RugDay.AddSeconds(4))&&gone.Verdict==CollapseCase.OneFell&&gone.FirstReadS==4&&gone.Cause==CollapseCase.Withdrawn&&gone.CauseProof==CollapseCase.Inferred,"primeiro operador: so evidencia");never(gone,"um operador nao confirma nada");Check(say(gone,"colapso_primeira_evidencia_utc").Text=="2026-01-05T12:00:04Z"&&say(gone,"saida_possivel").Why.Contains("aguarda"),"a primeira evidencia tem a sua hora");
   Check(CollapseCheck.Apply(gone,RugAt(5,100,"b",12),6,100,RugDay.AddSeconds(6))&&gone.Verdict==CollapseCase.Confirmed&&gone.Real&&gone.ConfirmS==6&&gone.FirstReadS==4&&gone.FirstUtc==RugDay.AddSeconds(4)&&gone.ConfirmedUtc==RugDay.AddSeconds(6),"segundo operador confirma, com os dois tempos separados");
   var sure=say(gone,"liquidez_colapso");Check(sure.State==ReadingState.Proven&&sure.Trust==Trust.High&&sure.Operators==2&&sure.Block==12&&sure.KnownAt==RugDay.AddSeconds(6)&&say(gone,"colapso_confirmado_utc").Text=="2026-01-05T12:00:06Z"&&say(gone,"colapso_primeira_evidencia_utc").Text=="2026-01-05T12:00:04Z"&&say(gone,"saida_possivel").Has&&say(gone,"colapso_causa").State==ReadingState.Estimated&&say(gone,"colapso_causa").Limits.Contains("inferida"),"leituras da confirmacao");
   // The first one wrong, or the second one wrong: nobody knows which, and nothing is kept as a collapse.
   var split=RugCase();CollapseCheck.Apply(split,RugAt(5,100),1,100,RugDay);Check(split.Exit!="desconhecida"&&CollapseCheck.Apply(split,RugAt(49000,1e6,"b"),2,100)&&split.Verdict==CollapseCase.Split&&split.Why.Contains("segundo: sem queda")&&split.First==CollapseCase.Gone&&split.FirstUtc==RugDay,"operadores que discordam");never(split,"discordancia desfaz a evidencia");Check(split.Exit=="desconhecida"&&!split.ExitValue.HasValue&&say(split,"saida_possivel").Why.Contains("discordam")&&say(split,"colapso_primeira_evidencia_utc").Limits.Contains("não confirmou"),"a saida possivel tambem e desfeita, e a primeira evidencia continua registrada");
   var other=RugCase();CollapseCheck.Apply(other,RugAt(49000,1e6),1,100);Check(other.Verdict==CollapseCase.OneCalm&&CollapseCheck.Apply(other,RugAt(5,100,"b"),2,100)&&other.Verdict==CollapseCase.Split,"o segundo ve o que o primeiro nao viu");never(other,"nem assim vira colapso");
   // The second one never answers, and answers minutes later.
   var alone=RugCase();CollapseCheck.Apply(alone,RugAt(5,100),1,100,RugDay);double at=1;int tries=0;var off=new PoolState{Issue=AskIssue.Limited,Why="limite"};while(!CollapseCheck.Apply(alone,off,at,100)){at=alone.NextTry;tries++;}Check(alone.Verdict==CollapseCase.Partial&&tries==CollapseCheck.MostAttempts-1&&alone.Waits&&alone.NextTry-at>=120&&alone.Why.Contains("não respondeu"),"segundo indisponivel: confirmacao incompleta");never(alone,"incompleta nao e confirmada");
   Check(!CollapseCheck.Apply(alone,off,at+=120,100)&&alone.Verdict==CollapseCase.Partial&&CollapseCheck.Apply(alone,RugAt(5,100,"b",400),at+=300,100,RugDay.AddMinutes(8))&&alone.Real&&alone.ConfirmedUtc==RugDay.AddMinutes(8)&&alone.FirstUtc==RugDay,"o segundo volta minutos depois, e a confirmacao tem a hora dela");
   var never2=RugCase();CollapseCheck.Apply(never2,RugAt(5,100),1,100);for(int i=0;i<CollapseCheck.MostAttempts+CollapseCheck.MostLate;i++)CollapseCheck.Apply(never2,off,i,100);Check(!never2.Waits&&never2.Verdict==CollapseCase.Partial,"e nao pergunta para sempre");
   // The same operator twice, one without a name, and one that is still before the block of the first.
   var twice=RugCase();CollapseCheck.Apply(twice,RugAt(5,100,"A.example"),1,100);Check(!CollapseCheck.Apply(twice,RugAt(5,100,"a.example"),2,100)&&twice.Why.Contains("outro operador")&&!CollapseCheck.Apply(twice,RugAt(5,100,null),2,100)&&twice.Confirmations==1,"o mesmo operador nao confirma a si mesmo");never(twice,"mesmo operador");
   Check(!CollapseCheck.Apply(twice,RugAt(49000,1e6,"b",7),3,100)&&twice.Why.Contains("não chegou ao bloco")&&twice.Confirmations==1,"um no atras do primeiro nao serve para discordar");
   var early=RugCase();var old=RugAt(49000,1e6);old.Stamp.Age=12;Check(!CollapseCheck.Apply(early,old,1,100)&&early.Verdict==CollapseCase.Open&&early.Why.Contains("anterior ao alerta"),"bloco de antes do alerta nao nega o alerta");
   var strong=RugCase();CollapseCheck.Apply(strong,RugAt(5,100),1,100);CollapseCheck.Apply(strong,RugAt(20000,4e5,"b"),2,100);Check(strong.Verdict==CollapseCase.Strong&&strong.Real&&say(strong,"colapso_confirmado_utc")==null,"um ve 10% e outro 40%: queda forte, sem prova de colapso");
   var near=RugCase();CollapseCheck.Apply(near,RugAt(20000,4e5),1,100);CollapseCheck.Apply(near,RugAt(30000,6e5,"b"),2,100);Check(near.Verdict==CollapseCase.Unclear,"valor no meio do caminho: inconclusivo");never(near,"inconclusivo");
   var dry=RugTwo(RugCase(),RugAt(0,0));Check(dry.Exit=="não"&&dry.ExitValue==0,"pool vazio: nao havia saida");var thin=RugTwo(RugCase(),RugAt(4,80));Check(thin.Exit=="só em parte"&&thin.ExitValue<3&&thin.ExitBefore==5,"ainda paga so uma parte: "+thin.ExitValue);var half=RugTwo(RugCase(),RugAt(20000,4e5));Check(half.Verdict==CollapseCase.Strong&&half.Exit=="possível no bloco lido"&&half.ExitWhy.Contains("sem garantia"),"queda forte com saida possivel no bloco");
   var worse=RugCase();CollapseCheck.Apply(worse,RugAt(20000,4e5),1,100);CollapseCheck.Apply(worse,RugAt(0,0,"b"),2,100);Check(worse.Exit=="não","entre as duas leituras, fica a pior saida");
   var no=RugTwo(RugCase(),RugAt(49000,1e6));Check(no.Verdict==CollapseCase.Denied&&!no.ConfirmS.HasValue&&say(no,"liquidez_colapso").State==ReadingState.Proven&&say(no,"saida_possivel")==null,"falso alerta negado por dois");
   Check(RugTwo(RugCase(),RugAt(20000,2.5e6)).Cause==CollapseCase.Sold,"venda grande nao e retirada");
   var slow=RugCase();at=0;tries=0;while(!CollapseCheck.Apply(slow,new PoolState{Issue=AskIssue.Limited,Why="limite"},at,1)){Check(slow.NextTry>at,"espera antes de repetir");at=slow.NextTry;tries++;}Check(slow.Verdict==CollapseCase.Unverified&&tries==CollapseCheck.MostAttempts-1&&at<=90&&!slow.FirstReadS.HasValue&&StudyReading.Flaw(CollapseCheck.Reading(slow))==null&&CollapseCheck.Reading(slow).State==ReadingState.Failed,"sem resposta: impossivel verificar, e nao falso alerta");
   var back=RugCase();back.Clock=100;RugTwo(back,RugAt(5,100),40);Check(back.Real&&!back.ConfirmS.HasValue&&!back.FirstReadS.HasValue,"relogio que volta nao cria tempo negativo");
   foreach(bool v3 in new[]{false,true}){
    var p=new RugPool{V3=v3,Quote=RugPool.Wbnb,Paid=100,Tokens=1e6};OnChain(p,()=>{var s=CollapseCheck.Read(p.Key,StudyPriority.Emergency,false);Check(s.Ok&&RugNear(s.Liquidity,120000)&&s.Root.HasValue==!v3,"liquidez lida na cadeia "+v3+" "+s.Liquidity);
     p.Chain.Lag=100;s=CollapseCheck.Read(p.Key,StudyPriority.Emergency,false);Check(!s.Ok&&s.Issue==AskIssue.NotYet&&s.Why.Contains("atrasado"),"no atrasado 45 s nao confirma nem nega");p.Chain.Lag=0;
     foreach(double? age in new double?[]{null,-60}){SpareChain.Now=new RugTimes{Inner=SpareChain.Now,Age=age};s=CollapseCheck.Read(p.Key,StudyPriority.Emergency,false);Check(!s.Ok&&s.Issue==AskIssue.Transient&&s.Why.Contains(age.HasValue?"futuro":"desconhecida"),"bloco do futuro ou sem idade nao confirma nem nega");SpareChain.Now=((RugTimes)SpareChain.Now).Inner;}
     Check(CollapseCheck.Read(p.Key,StudyPriority.Emergency,true).Node=="no-b","a segunda leitura e de outro operador");});
   }
   var odd=new RugPool{Quote=RugPool.Who(60)};OnChain(odd,()=>{var c=RugCase();var s=CollapseCheck.Read(odd.Key,StudyPriority.Normal,false);Check(s.Ok&&!s.Liquidity.HasValue&&CollapseCheck.Apply(c,s,1,1)&&c.Verdict==CollapseCase.Unverified,"pool pago em token sem referencia: sem confirmacao");});
   // The event proves the withdrawal only when it explains the fall. Without it the cause stays inferred.
   foreach(string how in new[]{"evento","pequeno","nenhum","sem hora"}){
    var pull=new RugPool();pull.Launch(500,RugPool.Who(1),1000);if(how!="nenhum")pull.Remove(960,RugPool.Who(1),how=="pequeno"?100:1000);
    OnChain(pull,()=>{if(how=="sem hora")SpareChain.Now=new RugTimes{Inner=SpareChain.Now};var c=RugTwo(RugCase(),RugAt(5,100));Check(c.CauseProof==CollapseCase.Inferred&&!CollapseCheck.WantsOrigin(c),"antes do evento, inferida");c.Announced=true;c.Block=1000;c.BlockAt=pull.Chain.At(1000);c.Suspected=pull.Chain.At(980);Check(CollapseCheck.WantsOrigin(c),"pergunta pelo evento");CollapseCheck.Origin(c,StudyPriority.Emergency,RugDay.AddMinutes(1));var i=say(c,"colapso_causa");
     if(how=="evento"||how=="sem hora")Check(c.CauseProof==CollapseCase.ByEvent&&i.State==ReadingState.Proven&&i.Block==960&&i.KnownAt==RugDay.AddMinutes(1)&&(how=="evento"?Math.Abs(c.EventS.Value-9)<.2:!c.EventS.HasValue),"retirada comprovada: "+c.EventS);
     else Check(c.CauseProof==(how=="nenhum"?CollapseCase.NoEvent:CollapseCase.SmallEvent)&&i.State==ReadingState.Estimated&&!c.EventS.HasValue&&!CollapseCheck.WantsOrigin(c),"sem evento que explique a queda, so inferida");});
   }
  }
  // An access whose blocks have no age, or the age that the test wants.
  sealed class RugTimes:ISpareChain {
   public ISpareChain Inner;public double? Age;public string Refusal(string x){return Inner.Refusal(x);}
   void Set(ChainStamp x){if(x!=null)x.Age=Age;}
   public ChainAnswer Read(ChainRequest r){var x=Inner.Read(r);Set(x.Stamp);return x;}public ChainLogs Logs(LogRequest r){var x=Inner.Logs(r);Set(x.Stamp);return x;}
  }
  // Each operator with its own answer: what "a" and "b" say about the reserves, or silence.
  sealed class RugVoices:ISpareChain {
   public ISpareChain Inner;public double? A=1,B=1; // part of the reserves that it shows. Null = it does not answer
   public string Refusal(string x){return Inner.Refusal(x);}public ChainLogs Logs(LogRequest r){return Inner.Logs(r);}
   public ChainAnswer Read(ChainRequest r){
    var x=Inner.Read(r);if(!x.Ok||!r.Asks.Any(a=>PublicOf(a)=="0x0902f1ac"))return x;double? part=r.Other?B:A;if(!part.HasValue)return new ChainAnswer{Issue=AskIssue.Transient,Why="sem resposta simulada"};
    for(int i=0;i<r.Asks.Length;i++)if(PublicOf(r.Asks[i])=="0x0902f1ac"&&x.Values[i]!=null&&(string)((Dictionary<string,object>)r.Asks[i].Args[0])["to"]==PoolA)x.Values[i]=RugPool.Words(1e6*RugPool.Unit*part.Value,50000*RugPool.Unit*part.Value,0);return x;
   }
   static string PublicOf(ChainAsk a){var c=a.Method=="eth_call"?a.Args[0] as Dictionary<string,object>:null;return c==null?null:((string)c["data"]).Substring(0,10);}
  }
  // The whole study, with the board and the class: nothing of one operator may look like a conclusion.
  static void RugOperators(){
   ReadingBoard.Reset();var p=new RugPool();p.Launch(500,RugPool.Who(1),1000);
   try{OnChain(p,()=>{
    var voices=new RugVoices{Inner=SpareChain.Now};SpareChain.Now=voices;RugUse(Studies.Emergency);var a=p.Key;Func<string,StudyReading> get=k=>ReadingBoard.Get(a,k);
    Action<string> clean=what=>{Check(get("liquidez_colapso").State!=ReadingState.Proven&&get("colapso_confirmado_utc")==null&&get("risco_rug").Text!=RugRisk.Collapsed&&get("risco_rug").Trust!=Trust.High&&(get("saida_possivel")==null||!get("saida_possivel").Has),what);};
    Func<string,RugLab> open=folder=>{ReadingBoard.Reset();voices.A=voices.B=1;var lab=new RugLab(folder);lab.Held.Add(new HeldPool{Asset=a,Qty=100});for(int i=0;i<5;i++){lab.Quote(.05,100000);lab.Step(10);}return lab;};
    // The first one is wrong.
    using(var lab=open(NewFolder())){voices.A=0;lab.Quote(.05,15);lab.Step();var c=lab.Study.Cases.Single();Check(c.Verdict==CollapseCase.OneFell&&get("liquidez_colapso").Operators==1,"evidencia de um");clean("com um operador");Check(ReadingBoard.At(a,DateTime.UtcNow).Any(i=>i.Key=="risco_rug_suspeitas"&&i.Text.Contains("um só operador")),"aparece como suspeita");lab.Step();Check(c.Verdict==CollapseCase.Split&&c.Closed==null||c.Closed!=null,"discordancia");clean("depois da discordancia");Check(get("colapso_primeira_evidencia_utc").Has&&get("liquidez_colapso").Text==CollapseCase.Split,"a evidencia original continua, como provisoria");lab.Step(700);lab.Step();Check(c.Closed!=null&&lab.Study.Report().Contains("não confirmada pelo segundo: 1"),"caso encerrado sem colapso");}
    // The second one is silent, and comes back minutes later.
    using(var lab=open(NewFolder())){voices.A=0;voices.B=null;lab.Quote(.05,15);for(int i=0;i<10;i++)lab.Step(45);var c=lab.Study.Cases.Single();Check(c.Verdict==CollapseCase.Partial&&c.Closed==null,"confirmacao incompleta espera: "+c.Verdict+c.LateTries);clean("incompleta");voices.B=0;for(int i=0;i<8;i++)lab.Step(60);Check(c.Real&&c.ConfirmedUtc>c.FirstUtc.Value.AddMinutes(4)&&get("colapso_confirmado_utc").KnownAt==c.ConfirmedUtc&&get("risco_rug").Text==RugRisk.Collapsed,"confirmado quando o segundo voltou");
     // The liquidity comes back in the source: the collapse stays recorded, and the class says what happened after.
     c.Clock=lab.Time;lab.Quote(.05,95000);lab.Step();Check(c.Recovered&&get("colapso_recuperado_utc").Has&&get("risco_rug").Text!=RugRisk.Collapsed&&get("colapso_confirmado_utc").State==ReadingState.Proven,"recuperacao depois do colapso");}
    // The program closes between the two answers.
    foreach(bool agree in new[]{true,false}){string folder=NewFolder();var one=open(folder);voices.A=0;voices.B=null;one.Quote(.05,15);one.Step();var first=one.Study.Cases.Single().FirstUtc;Check(one.Study.Cases.Single().Confirmations==1,"fecha com um operador");one.Dispose();ReadingBoard.Reset();voices.B=agree?0:1;
     using(var two=new RugLab(folder)){two.Utc=RugDay.AddMinutes(3);var c=two.Study.Cases.Single();Check(!c.Real&&c.FirstUtc==first&&get("liquidez_colapso").Operators==1,"reabre com a evidencia de um, e a hora original");clean("reaberto");voices.A=null;two.Step();Check(c.Confirmations==2&&c.Real==agree&&!c.ConfirmS.HasValue&&(c.ConfirmedUtc>first)==agree&&(get("colapso_confirmado_utc")!=null)==agree,"so o segundo e perguntado: "+c.Verdict);if(!agree)clean("discordou depois de reabrir");}
     if(agree){ReadingBoard.Reset();using(var three=new RugLab(folder))Check(get("colapso_confirmado_utc").KnownAt==three.Study.Cases.Single().ConfirmedUtc&&get("risco_rug").Text==RugRisk.Collapsed,"ao reabrir, o confirmado volta com a hora original");
      string file=Path.Combine(folder,"estado.json");File.WriteAllText(file,File.ReadAllText(file).Replace("\"Confirmations\":2","\"Confirmations\":1"));ReadingBoard.Reset();using(var four=new RugLab(folder)){Check(!four.Study.Cases.Single().Real,"arquivo com conclusao de um so operador nao vale");clean("arquivo antigo");}}
    }
   });}finally{ReadingBoard.Reset();}
  }
  // The study by itself, with a clock that the test moves.
  sealed class RugLab:IDisposable {
   public readonly RiskStudy Study;public double Time=100;public DateTime Utc=RugDay;public List<HeldPool> Held=new List<HeldPool>();
   public RugLab(string folder){Study=new RiskStudy(folder);Study.Clock=()=>Time;Study.Now=()=>Utc.AddSeconds(Time);Study.Load();}
   public void Quote(double price,double? liquidity,Photo photo=Photo.New,string flow="Monitor"){Study.Hear(new Moment{Kind=MomentKind.Quote,At=Utc.AddSeconds(Time),Flow=flow,Token=new Token{Address=CA,Pair=PoolA,Dex="pancakeswap",Source="DEX Screener (publico)",Price=price,Liquidity=liquidity,Photo=photo,Seen=DateTime.UtcNow}});}
   public void Step(double seconds=1){Time+=seconds;Study.Tick(Held);foreach(var t in new[]{Study.Alarm,Study.Audit})if(t!=null)t.Wait();}
   public void Dispose(){Study.Close();}
  }
  static void RugUse(params string[] on){Studies.Use(Studies.All.Where(s=>s.Asks).ToDictionary(s=>s.Key,s=>on.Contains(s.Key)));}
  static void RugStudy(FakeNet net){
   ReadingBoard.Reset();string folder=NewFolder();var p=new RugPool();p.Launch(500,RugPool.Who(1),1000);var old=Swaps.Read;Swaps.Read=SwapReader.Read;
   try{OnChain(p,()=>{
    using(var lab=new RugLab(folder)){
     // Off: hears nothing, asks nothing, keeps nothing.
     Studies.Use(null);for(int i=0;i<5;i++){lab.Quote(.05,100000);lab.Step();}lab.Quote(.05,15);lab.Study.Hear(new Moment{Kind=MomentKind.Entry,Address=CA,Pair=PoolA,Dex="pancakeswap"});lab.Step(30);Check(lab.Study.Cases.Length==0&&p.Chain.Requests==0&&lab.Study.Audits==0&&ReadingBoard.Count==0,"desligado, nao escuta nem consulta");
     RugUse(Studies.Emergency);var a=p.Key;lab.Held.Add(new HeldPool{Asset=a,Qty=100});for(int i=0;i<5;i++){lab.Quote(.05,100000);lab.Step(10);}Check(Asked<=9,"em paz, so o que nunca muda no pool da posicao e lido, uma vez: "+Asked);int calm=Asked;
     // The pool is emptied, the price stays, and only a quote of Shadow that the engine refused shows it.
     p.Remove(990,RugPool.Who(1),1000);lab.Quote(.05,15,Photo.Unsure,"Shadow");lab.Step();var c=lab.Study.Cases.Single();Check(c.Refused&&c.Held&&!c.Real&&c.FirstReadS==1&&c.Exit=="não","visto por um operador em 1 s, sem conclusao");lab.Step();Check(c.Real&&c.ConfirmS==2&&c.Confirmations==2&&c.Announced&&c.Closed==null&&!c.EventS.HasValue,"segundo operador, e o caso espera o motor");Check(Asked-calm<=2,"a confirmacao custa poucas perguntas: "+(Asked-calm));
     Check(ReadingBoard.Get(a,"liquidez_colapso").Text==CollapseCase.Confirmed&&ReadingBoard.Get(a,"saida_possivel").Text=="não"&&ReadingBoard.Get(a,"risco_rug").Text==RugRisk.Collapsed,"leituras publicadas");
     lab.Step(10);Check(c.EventS.HasValue&&ReadingBoard.Get(a,"colapso_causa").State==ReadingState.Proven,"a hora da retirada vem depois, do evento");lab.Time+=10;lab.Study.Hear(new Moment{Kind=MomentKind.Exit,Address=CA,Pair=PoolA,Dex="pancakeswap",Reason="Stop loss"});lab.Step();Check(c.EngineS==22&&c.Closed!=null,"tempo ate o motor sair: "+c.EngineS);string report=lab.Study.Report();Check(report.Contains("colapso confirmado: 1")&&report.Contains("cotação recusada pelo motor: 1, com colapso confirmado em 1")&&report.Contains("nada: 1"),"relatorio");
     Check(!report.Contains(CA)&&!report.Contains(PoolA),"o resumo nao leva contrato nem pool");
    }
    // No room in the access: the gap is written, and nobody calls it a false alarm.
    using(var lab=new RugLab(NewFolder())){for(int i=0;i<5;i++){lab.Quote(.05,100000);lab.Step(10);}lab.Quote(.05,15,Photo.Unsure);p.Chain.Off="cota do Shadow esgotada";for(int i=0;i<8;i++)lab.Step(45);var c=lab.Study.Cases.Single();Check(c.Verdict==CollapseCase.Unverified&&c.Why.Contains("sem vaga")&&c.Closed!=null,"sem capacidade: registrado como sem confirmacao");p.Chain.Off=null;}
    // Audits: positions first, few at a time, and each one publishes.
    RugUse(Studies.Liquidity,Studies.Sales);ReadingBoard.Reset();using(var lab=new RugLab(NewFolder())){
     for(int i=0;i<100;i++)lab.Study.Hear(new Moment{Kind=MomentKind.Refusal,Address="0x"+i.ToString("x").PadLeft(40,'7'),Pair=PoolB,Dex="x"});var live=new RugPool();live.Launch(500,RugPool.Who(1),1000);SpareChain.Now=new RugLimits{Chain=live.Chain};PoolReader.Reset();
     lab.Study.Hear(new Moment{Kind=MomentKind.Entry,Address=CA,Pair=PoolA,Dex="pancakeswap",Token=new Token{Address=CA,Pair=PoolA,Dex="pancakeswap",Age=1,Creator=RugPool.Who(1),LP=100}});lab.Step();lab.Step(20);Check(lab.Study.Audits==2&&ReadingBoard.Get(live.Key,"lp_livre_pct").Value>99&&ReadingBoard.Get(live.Key,"lp_criador_pct").Value>99&&ReadingBoard.Get(live.Key,"lp_bloqueada_declarada_pct").State==ReadingState.Declared&&ReadingBoard.Get(live.Key,"vendas_reais_n").Value==0,"a entrada passa na frente da fila");
     Check(ReadingBoard.Get(live.Key,"risco_rug").Text==RugRisk.Movable&&ReadingBoard.Get(live.Key,"risco_rug_suspeitas").Text.Contains("a cadeia mostra"),"classe com evidencia e com a divergencia da API");lab.Step(1);Check(lab.Study.Audits==2,"uma auditoria por vez, com intervalo");
    }
   });}finally{Swaps.Read=old;ReadingBoard.Reset();}
   // Inside the program: with everything off nothing is asked, and a purchase and a sale are the same.
   using(var f=Open(NewFolder())){f.book=f.books[W];var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;double cash=f.book.Cash;Check(f.BuyCore(t,5,"teste",null,"Momentum"),"compra");f.ChainStudiesTick(DateTime.UtcNow);Check(f.risk!=null&&!f.risk.Working&&f.ChainReports().Any(r=>r.Title=="Risco de rug pull"&&r.Text.Contains("desligada")),"estudo no programa, desligado");f.SellCore(f.book.Positions[0],t,1,"teste",true);Check(f.book.Positions.Count==0&&f.book.Cash<cash,"venda");f.CloseChainStudies();Check(f.risk==null,"estudo encerrado");}
  }
  static void RugRestart(){
   ReadingBoard.Reset();string folder=NewFolder();var p=new RugPool();p.Launch(500,RugPool.Who(1),1000);var old=Swaps.Read;Swaps.Read=SwapReader.Read;
   try{OnChain(p,()=>{
    RugUse(Studies.Emergency,Studies.Liquidity,Studies.Sales);Action<RugLab> calm=lab=>{for(int i=0;i<5;i++){lab.Quote(.05,100000);lab.Step(10);}};
    var one=new RugLab(folder);one.Held.Add(new HeldPool{Asset=p.Key,Qty=100});calm(one);p.Chain.Fail=AskIssue.Transient;p.Remove(990,RugPool.Who(1),1000);one.Quote(.05,15);one.Step();Check(one.Study.Cases.Single().Verdict==CollapseCase.Open,"suspeita ainda aberta quando o programa fecha");one.Dispose();
    p.Chain.Fail=AskIssue.None;p.Chain.Head=1100;int asked=p.Chain.Requests;using(var two=new RugLab(folder)){two.Utc=RugDay.AddMinutes(2);two.Step();two.Step();var c=two.Study.Cases.Single();Check(c.Resumed&&c.Real&&!c.ConfirmS.HasValue&&!c.FirstReadS.HasValue,"o caso continua depois de reabrir, sem inventar tempos: "+c.Resumed+c.Verdict+c.Why+c.ConfirmS+"|"+c.FirstReadS+"|"+c.Attempts);two.Step(30);Check(p.Chain.Requests>asked,"a auditoria continua");}
    string text=File.ReadAllText(Path.Combine(folder,"estado.json"));Check(text.Contains("\"Owners\":{\""+RugPool.Who(1))&&!text.Contains("\"Asset\":{"),"historico da LP gravado, sem campos repetidos");
    // Closed for too long, with the clock of the computer wrong, or with the file cut in the middle.
    var late=new RugLab(NewFolder());calm(late);p.Chain.Fail=AskIssue.Transient;late.Quote(.05,15);late.Step();string from=Path.GetTempPath();late.Dispose();p.Chain.Fail=AskIssue.None;
    foreach(var bad in new[]{text.Substring(0,text.Length/2),"","null","{\"Version\":9}","{\"Version\":1,\"Cases\":[{}],\"Lp\":[],\"Sales\":[]}"}){string f=NewFolder();File.WriteAllText(Path.Combine(f,"estado.json"),bad);using(var lab=new RugLab(f)){Check(lab.Study.Cases.Length==0&&lab.Study.Trouble!=null&&File.Exists(Path.Combine(f,"estado.json.ilegivel")),"arquivo ilegivel fica guardado e o estudo recomeca");calm(lab);}Check(new RiskStudy(f)!=null&&File.ReadAllText(Path.Combine(f,"estado.json")).Contains("\"Version\":1"),"e volta a gravar");}
   });
   OnChain(p,()=>{RugUse(Studies.Emergency);string f=NewFolder();var a=new RugLab(f);for(int i=0;i<5;i++){a.Quote(.05,100000);a.Step(10);}p.Chain.Fail=AskIssue.Transient;a.Quote(.05,15);a.Step();a.Dispose();p.Chain.Fail=AskIssue.None;
    var study=new RiskStudy(f);study.Now=()=>RugDay.AddHours(5);study.Load();var c=study.Cases.Single();Check(c.Verdict==CollapseCase.Unverified&&c.Why.Contains("fechado"),"fechado por horas: sem confirmacao");
    var wrong=new RugLab(NewFolder());for(int i=0;i<5;i++){wrong.Quote(.05,100000);wrong.Step(10);}wrong.Utc=wrong.Utc.AddDays(-3);wrong.Quote(.05,15);wrong.Step();wrong.Step();c=wrong.Study.Cases.Single();Check(c.ConfirmS==2&&c.FirstReadS==1,"relogio do computador que pula nao muda os tempos medidos");wrong.Dispose();});
   }finally{Swaps.Read=old;ReadingBoard.Reset();}
  }
  static void RugCost(){
   ReadingBoard.Reset();var p=new RugPool();p.Launch(500,RugPool.Who(1),1000);for(int i=0;i<200;i++)p.Swap(520+i,i%4!=0,10,RugPool.Who(i));var old=Swaps.Read;Swaps.Read=SwapReader.Read;
   try{OnChain(p,()=>{
    RugUse(Studies.Emergency,Studies.Liquidity,Studies.Sales);string folder=NewFolder();using(var lab=new RugLab(folder)){
     // One hour of an active session: 40 quotes a second, and one position.
     lab.Held.Add(new HeldPool{Asset=p.Key,Qty=100});GC.Collect();long before=GC.GetTotalMemory(true);var pools=Enumerable.Range(0,1200).Select(i=>new Token{Address="0x"+i.ToString("x").PadLeft(40,'5'),Pair="0x"+i.ToString("x").PadLeft(40,'6'),Dex="pancakeswap",Source="DEX Screener (publico)",Price=1,Liquidity=20000,Photo=Photo.New}).ToArray();
     var hear=new Stopwatch();var tick=new Stopwatch();double longest=0;int heard=0;for(int s=0;s<3600;s++){hear.Start();for(int k=0;k<40;k++){lab.Study.Hear(new Moment{Kind=MomentKind.Quote,At=RugDay,Flow="Monitor",Token=pools[(s*40+k)%1200]});heard++;}hear.Stop();lab.Time+=1;p.Chain.Head+=2;double t0=tick.Elapsed.TotalMilliseconds;tick.Start();lab.Study.Tick(lab.Held);tick.Stop();longest=Math.Max(longest,tick.Elapsed.TotalMilliseconds-t0);foreach(var t in new[]{lab.Study.Alarm,lab.Study.Audit})if(t!=null)t.Wait();}
     lab.Study.Save(true);GC.Collect();double mb=(GC.GetTotalMemory(true)-before)/1048576.0,each=hear.Elapsed.TotalMilliseconds/heard;long disk=new DirectoryInfo(folder).GetFiles().Sum(f=>f.Length);
     Console.WriteLine("       medido em 1 h simulada: "+heard+" cotacoes, "+each.ToString("0.0000")+" ms por cotacao, "+(tick.Elapsed.TotalMilliseconds/3600).ToString("0.00")+" ms por passada (pior "+longest.ToString("0.0")+"), "+mb.ToString("0.0")+" MB, "+disk+" bytes, "+Asked+" perguntas em "+p.Chain.Requests+" pedidos, "+lab.Study.Audits+" auditorias");
     Check(lab.Study.Lost==0&&lab.Study.Cases.Length==0,"nada perdido, nenhum alerta em mercado calmo");Check(each<.2&&mb<40&&disk<1048576,"custo dentro do limite");Check(Asked<=300,"perguntas por hora com uma posicao: "+Asked);
    }
   });}finally{Swaps.Read=old;ReadingBoard.Reset();}
  }
 }
}
