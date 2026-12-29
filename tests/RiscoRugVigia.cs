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
  static PoolState RugAt(double paid,double tokens,string node="a"){return new PoolState{Node=node,Block=9,Stamp=new ChainStamp{BlockAt=RugDay},Paid=paid,Tokens=tokens,Unit=1,Liquidity=2*paid,Root=Math.Sqrt(paid*tokens)};}
  static void RugConfirm(){
   var gone=RugCase();Check(!CollapseCheck.Apply(gone,RugAt(5,1e6*1e-4),4,100)&&gone.Verdict==CollapseCase.Confirmed&&gone.ConfirmS==4&&gone.Cause=="liquidez retirada"&&gone.Exit!="desconhecida","primeiro operador confirma");Check(CollapseCheck.Reading(gone).Trust==Trust.Medium&&CollapseCheck.Apply(gone,RugAt(5,100,"b"),6,100)&&gone.Confirmations==2&&gone.ConfirmS==4&&CollapseCheck.Reading(gone).Trust==Trust.High&&StudyReading.Flaw(CollapseCheck.Reading(gone))==null,"segundo operador, sem mudar o tempo da primeira confirmacao");
   var dry=RugCase();CollapseCheck.Apply(dry,RugAt(0,0),1,100);Check(dry.Exit=="não"&&dry.ExitValue==0,"pool vazio: nao havia saida");var thin=RugCase();CollapseCheck.Apply(thin,RugAt(4,80),1,100);Check(thin.Exit=="só em parte"&&thin.ExitValue<3&&thin.ExitBefore==5,"ainda paga so uma parte: "+thin.ExitValue);var half=RugCase();CollapseCheck.Apply(half,RugAt(20000,4e5),1,100);Check(half.Verdict==CollapseCase.Strong&&half.Exit=="possível no bloco lido"&&half.ExitWhy.Contains("sem garantia"),"queda forte com saida possivel no bloco");
   var no=RugCase();CollapseCheck.Apply(no,RugAt(49000,1e6),1,100);Check(no.Verdict==CollapseCase.Denied&&!no.ConfirmS.HasValue&&CollapseCheck.Apply(no,RugAt(49500,1e6,"b"),2,100)&&no.Verdict==CollapseCase.Denied,"falso alerta negado pela cadeia");
   var split=RugCase();CollapseCheck.Apply(split,RugAt(5,100),1,100);Check(CollapseCheck.Apply(split,RugAt(49000,1e6,"b"),2,100)&&split.Verdict==CollapseCase.Unclear&&split.Why.Contains("discordam"),"operadores que discordam: inconclusivo");
   var sold=RugCase();CollapseCheck.Apply(sold,RugAt(20000,2.5e6),1,100);Check(sold.Cause=="venda, sem retirada de LP","venda grande nao e retirada");
   var slow=RugCase();double at=0;int tries=0;while(!CollapseCheck.Apply(slow,new PoolState{Issue=AskIssue.Limited,Why="limite"},at,1)){Check(slow.NextTry>at,"espera antes de repetir");at=slow.NextTry;tries++;}Check(slow.Verdict==CollapseCase.Unverified&&tries==CollapseCheck.MostAttempts-1&&at<=90&&!slow.FirstReadS.HasValue&&StudyReading.Flaw(CollapseCheck.Reading(slow))==null&&!CollapseCheck.Reading(slow).Has,"sem resposta: sem confirmacao, e nao falso alerta");
   var back=RugCase();back.Clock=100;CollapseCheck.Apply(back,RugAt(5,100),40,1);Check(!back.ConfirmS.HasValue,"relogio que volta nao cria tempo negativo");
   foreach(bool v3 in new[]{false,true}){
    var p=new RugPool{V3=v3,Quote=RugPool.Wbnb,Paid=100,Tokens=1e6};OnChain(p,()=>{var s=CollapseCheck.Read(p.Key,StudyPriority.Emergency,false);Check(s.Ok&&RugNear(s.Liquidity,120000)&&s.Root.HasValue==!v3,"liquidez lida na cadeia "+v3+" "+s.Liquidity);
     p.Chain.Lag=100;s=CollapseCheck.Read(p.Key,StudyPriority.Emergency,false);Check(!s.Ok&&s.Issue==AskIssue.NotYet&&s.Why.Contains("atrasado"),"no atrasado 45 s nao confirma nem nega");p.Chain.Lag=0;
     Check(CollapseCheck.Read(p.Key,StudyPriority.Emergency,true).Node=="no-b","a segunda leitura e de outro operador");});
   }
   var odd=new RugPool{Quote=RugPool.Who(60)};OnChain(odd,()=>{var c=RugCase();var s=CollapseCheck.Read(odd.Key,StudyPriority.Normal,false);Check(s.Ok&&!s.Liquidity.HasValue&&CollapseCheck.Apply(c,s,1,1)&&c.Verdict==CollapseCase.Unverified,"pool pago em token sem referencia: sem confirmacao");});
   var pull=new RugPool();pull.Launch(500,RugPool.Who(1),1000);pull.Remove(960,RugPool.Who(1),1000);OnChain(pull,()=>{var c=RugCase();c.Block=1000;c.BlockAt=pull.Chain.At(1000);c.Suspected=pull.Chain.At(980);CollapseCheck.Origin(c,StudyPriority.Emergency);Check(c.EventS.HasValue&&Math.Abs(c.EventS.Value-9)<.2,"da retirada ate a suspeita: "+c.EventS);});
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
     p.Remove(990,RugPool.Who(1),1000);lab.Quote(.05,15,Photo.Unsure,"Shadow");lab.Step();var c=lab.Study.Cases.Single();Check(c.Refused&&c.Held&&c.Real&&c.ConfirmS==1&&c.Exit=="não","confirmado por um operador em 1 s, e ja nao havia saida");lab.Step();Check(c.Confirmations==2&&c.Announced&&c.Closed==null&&!c.EventS.HasValue,"segundo operador, e o caso espera o motor");Check(Asked-calm<=2,"a confirmacao custa poucas perguntas: "+(Asked-calm));
     Check(ReadingBoard.Get(a,"liquidez_colapso").Text==CollapseCase.Confirmed&&ReadingBoard.Get(a,"saida_possivel").Text=="não"&&ReadingBoard.Get(a,"risco_rug").Text==RugRisk.Collapsed,"leituras publicadas");
     lab.Step(10);Check(c.EventS.HasValue,"a hora da retirada vem depois, do evento");lab.Time+=10;lab.Study.Hear(new Moment{Kind=MomentKind.Exit,Address=CA,Pair=PoolA,Dex="pancakeswap",Reason="Stop loss"});lab.Step();Check(c.EngineS==22&&c.Closed!=null,"tempo ate o motor sair: "+c.EngineS);string report=lab.Study.Report();Check(report.Contains("colapso confirmado: 1")&&report.Contains("cotação recusada pelo motor: 1, com colapso confirmado em 1")&&report.Contains("nada: 1"),"relatorio");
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
    p.Chain.Fail=AskIssue.None;p.Chain.Head=1100;int asked=p.Chain.Requests;using(var two=new RugLab(folder)){two.Utc=RugDay.AddMinutes(2);two.Step();var c=two.Study.Cases.Single();Check(c.Resumed&&c.Real&&!c.ConfirmS.HasValue&&!c.FirstReadS.HasValue,"o caso continua depois de reabrir, sem inventar tempos: "+c.Resumed+c.Verdict+c.Why+c.ConfirmS+"|"+c.FirstReadS+"|"+c.Attempts);two.Step(30);Check(p.Chain.Requests>asked,"a auditoria continua");}
    string text=File.ReadAllText(Path.Combine(folder,"estado.json"));Check(text.Contains("\"Owners\":{\""+RugPool.Who(1))&&!text.Contains("\"Asset\":{"),"historico da LP gravado, sem campos repetidos");
    // Closed for too long, with the clock of the computer wrong, or with the file cut in the middle.
    var late=new RugLab(NewFolder());calm(late);p.Chain.Fail=AskIssue.Transient;late.Quote(.05,15);late.Step();string from=Path.GetTempPath();late.Dispose();p.Chain.Fail=AskIssue.None;
    foreach(var bad in new[]{text.Substring(0,text.Length/2),"","null","{\"Version\":9}","{\"Version\":1,\"Cases\":[{}],\"Lp\":[],\"Sales\":[]}"}){string f=NewFolder();File.WriteAllText(Path.Combine(f,"estado.json"),bad);using(var lab=new RugLab(f)){Check(lab.Study.Cases.Length==0&&lab.Study.Trouble!=null&&File.Exists(Path.Combine(f,"estado.json.ilegivel")),"arquivo ilegivel fica guardado e o estudo recomeca");calm(lab);}Check(new RiskStudy(f)!=null&&File.ReadAllText(Path.Combine(f,"estado.json")).Contains("\"Version\":1"),"e volta a gravar");}
   });
   OnChain(p,()=>{RugUse(Studies.Emergency);string f=NewFolder();var a=new RugLab(f);for(int i=0;i<5;i++){a.Quote(.05,100000);a.Step(10);}p.Chain.Fail=AskIssue.Transient;a.Quote(.05,15);a.Step();a.Dispose();p.Chain.Fail=AskIssue.None;
    var study=new RiskStudy(f);study.Now=()=>RugDay.AddHours(5);study.Load();var c=study.Cases.Single();Check(c.Verdict==CollapseCase.Unverified&&c.Why.Contains("fechado"),"fechado por horas: sem confirmacao");
    var wrong=new RugLab(NewFolder());for(int i=0;i<5;i++){wrong.Quote(.05,100000);wrong.Step(10);}wrong.Utc=wrong.Utc.AddDays(-3);wrong.Quote(.05,15);wrong.Step();c=wrong.Study.Cases.Single();Check(c.ConfirmS==1,"relogio do computador que pula nao muda os tempos medidos");wrong.Dispose();});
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
