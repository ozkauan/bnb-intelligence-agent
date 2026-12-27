using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 static class Program{
  public static string FailureTests(){
   DateTime now=DateTime.UtcNow,queued=now.AddSeconds(-30);int passed=0;
   Action<bool,string> check=(v,n)=>{if(!v)throw new Exception("Falha: "+n);passed++;};
   check(PaperMath.FillFailure(queued,now,now,1,1.005,1,true,false)==null,"fill normal");
   check(PaperMath.FillFailure(queued,now,queued,1,1,1,true,false)!=null,"cotacao repetida");
   check(PaperMath.FillFailure(queued,now,now,1,null,1,true,false)!=null,"fonte indisponivel");
   check(PaperMath.FillFailure(queued,now,now,1,1.10,1,true,false)!=null,"desvio");
   check(PaperMath.FillFailure(queued,now,now,1,1,1,true,true)!=null,"duplicata");
   check(PaperMath.FillFailure(now.AddMinutes(-4),now,now,1,1,1,true,false)!=null,"latencia");
   check(PaperMath.FillFailure(queued,now,now,1,1,1,false,false)!=null,"setup invalidado");
   check(PaperMath.Buy(5,.06,.8,1,0,0)==0,"liquidez ausente");
   check(PaperMath.Sell(10,.06,.8,1,0,10000,true)==0,"bloqueio de venda");
   check(PaperMath.Buy(5,.06,.8,1,0,1000)<PaperMath.Buy(5,.06,.8,1,0,50000),"impacto LP");
   check(EvidenceResearch.Share(2,8)==25&&EvidenceResearch.Share(0,0)==null,"proporcao de indicios");
   var audit=new Token{ChainSeen=now,TransferEvents=20,RecentRecipients=10,CreatorRecipients=0,CreatorOverlap=0,PeakBlockRecipients=2,PeakBlockShare=20,RepeatedRecipientShare=10,MultiRecipientTx=0};
   check(EvidenceResearch.ChainGate(audit)==null,"BSC amostra suficiente");audit.CreatorOverlap=30;check(EvidenceResearch.ChainGate(audit)!=null,"BSC sobreposicao");audit.CreatorOverlap=0;audit.ChainSeen=DateTime.MinValue;check(EvidenceResearch.ChainGate(audit)!=null,"BSC dado antigo");
   check(!EvidenceResearch.CostsFit(.1,.06,.8,1,0,0,50000,20)&&EvidenceResearch.CostsFit(5,.06,.8,1,0,0,50000,20),"custo ida e volta");
   check(Math.Abs(PaperMath.Drawdown(new[]{100d,120d,90d,110d})-25)<.01,"drawdown");
   string ca="0x"+new string('1',40),pair="0x"+new string('2',40),other="0x"+new string('3',40);var o=new Observation{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Engine=ObservationResearch.CurrentEngine,Time=now.AddMinutes(-30),QuoteSeen=now.AddMinutes(-30),Price=1,Liquidity=10000};
   var quote=new Token{Address=ca,Pair=other,Dex="dex",Source=o.Source,Price=2,Liquidity=10000,Volume=200,Buys=4,Sells=2,Seen=now};
   o.Engine="V5.4";check(ObservationResearch.Due(o,30,now),"preserva proveniencia V5.4");o.Engine=ObservationResearch.CurrentEngine;check(ObservationResearch.Due(o,30,now),"janela 30min");ObservationResearch.Attempt(o,30,now,quote,"par mudou");check(!o.Return30.HasValue,"par alternativo rejeitado");
   quote.Pair=pair;quote.Seen=now.AddMinutes(-1);ObservationResearch.Attempt(o,30,now,quote,null);check(!o.Return30.HasValue,"cotacao anterior ao horizonte rejeitada");
   quote.Seen=now;ObservationResearch.Attempt(o,30,now,quote,null);check(o.Return30==100&&ObservationResearch.GoodState(o.State30),"retorno bruto com mesmo par");o.Kind="Observacao";check(ObservationResearch.MissedRunner(o),"rejeitada valorizou, sem chamar de lucro");o.Kind="Executada";check(!ObservationResearch.MissedRunner(o),"compra virtual nao conta como oportunidade perdida");check(ObservationResearch.Category("Falha de fonte RPC BSC")=="Falha de fonte"&&ObservationResearch.Category("Aguardando auditoria GoPlus")=="Dados pendentes"&&ObservationResearch.Category("Liquidez / volume insuficiente")=="Filtro estrategico","categorias distintas");
   var legacy=new Observation{Address=ca,Price=1,Time=now.AddMinutes(-30)};ObservationResearch.Attempt(legacy,30,now,quote,null);check(!legacy.Return30.HasValue,"nao inventa par legado");
   var profileToken=new Token{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Seen=DateTime.UtcNow,Price=1,Liquidity=8000,Volume=8000,Change=20,Buys=100,Sells=10,SecuritySeen=DateTime.UtcNow,Honey=0,CannotSell=0,Mint=0,Blacklist=0,BuyTax=1,SellTax=1,Top=20,Dev=1};
   check(PoolIdentity.Id32("0x"+new string('a',64),"uniswap")&&!PoolIdentity.Id32("0x"+new string('a',64),"unknown"),"pool 32 bytes exige dex conhecido");
   check(PoolIdentity.Kind(ca,ca+":4meme","fourmeme",null)=="Curva Four.meme","curva identificada");
   var wp=new PendingPaper{Pair=pair,Dex="dex",Time=now.AddSeconds(-10),QuoteSeen=now.AddSeconds(-11),Price=1,Volume=100,Buys=2,Sells=1};
   var wt=new Token{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Price=1.01,Liquidity=10000,Volume=100,Buys=2,Sells=1,Seen=now};
   check(WatchRules.Check(wp,wt,now)=="Confirmada","observacao confirmada nova atividade");
   wt.Price=1;check(WatchRules.Check(wp,wt,now)==null,"cache sem alteracao nao confirma");
   check(WatchRules.Check(wp,wt,now.AddMinutes(2))=="Observacao expirada","observacao expira");
   check(WatchRules.Cross(wt,new SecondaryQuote{Price=10,Liquidity=10000,Seen=now})=="Divergencia entre fontes","extremos divergentes");
   check(PaperProfile.All[0].MarketGate(profileToken)!=null&&PaperProfile.All[1].MarketGate(profileToken)==null&&PaperProfile.All[2].MarketGate(profileToken)==null,"perfis com limites independientes");
   var pauseTest=new ApiPause();pauseTest.Finish(now,false);pauseTest.Finish(now,false);
   check(!pauseTest.Reserve(now.AddSeconds(29))&&pauseTest.Reserve(now.AddSeconds(30))&&!pauseTest.Reserve(now.AddSeconds(31)),"uma sonda após falhas");
   pauseTest.Finish(now.AddSeconds(32),true);check(pauseTest.Ready(now.AddSeconds(33))&&pauseTest.Failures==0,"retomada");
   check(StudyRules.Duration(0)==120&&StudyRules.Duration(1441)==120&&StudyRules.Duration(45)==45,"prazo legado e personalizado");
   check(StudyRules.Current(new ShadowStudy{Config=ObservationResearch.CurrentEngine+"|teste"})&&!StudyRules.Current(new ShadowStudy{Config="V7.3|teste"})&&!StudyRules.Current(new ShadowStudy{Config="V5.9|teste"}),"coortes separadas");
   check(ReplayEngine.Run(new MarketFrame[0],PortfolioRules.Shared,"teste",new ReplaySettings()).Equity==300,"saldo de replay único");
   var budget=new GeckoRate();check(budget.Permit(now,false)&&budget.Permit(now,false)&&budget.Permit(now,false)&&budget.Permit(now,false)&&!budget.Permit(now,false)&&budget.Permit(now,true)&&budget.Permit(now,true)&&!budget.Permit(now,true),"reserva de cotacao independente");
   budget.Throttle(now,90);check(!budget.Permit(now.AddSeconds(89),true)&&budget.Permit(now.AddSeconds(91),true),"cooldown 429");
   var settings=ProfileSettings.Defaults();check(settings.Valid(),"limites defaults validos");
   profileToken.MC=100000;profileToken.Age=10;check(settings.Best(profileToken).Name=="Moderado","carteira unica escolhe primeiro perfil elegivel");
   profileToken.MC=106000000;check(settings.Best(profileToken)==null,"MC grande bloqueado");profileToken.MC=null;check(settings.Best(profileToken)==null,"MC ND bloqueado");
   profileToken.MC=100000;profileToken.Age=null;check(settings.Best(profileToken)==null,"idade ND bloqueada");
   check(PortfolioRules.Active(PortfolioRules.Shared).SequenceEqual(new[]{PortfolioRules.Shared}),"carteira unica uma fila");
   var ba=new Book{Cash=95};ba.Positions.Add(new Position{Address=ca});var bb=new Book{Cash=95};bb.Positions.Add(new Position{Address=ca.ToUpperInvariant()});check(PortfolioRules.Unique(new[]{ba,bb})==1&&PortfolioRules.Already(ba,ca.ToUpperInvariant()),"CA unico case insensitive");
   check(PortfolioRules.Band(null)=="ND"&&PortfolioRules.Band(100000)=="100k - 300k","faixas MC");
   profileToken.Mint=null;profileToken.Honey=null;profileToken.BuyTax=null;profileToken.SellTax=null;
   var altResponse=new JavaScriptSerializer().DeserializeObject("{\"token\":{\"address\":\""+ca+"\"},\"pairAddress\":\""+pair+"\",\"pair\":{\"chainId\":\"56\"},\"simulationSuccess\":true,\"honeypotResult\":{\"isHoneypot\":false},\"simulationResult\":{\"buyTax\":1,\"sellTax\":2}}");
   PublicApi.ParseAlternative(profileToken,altResponse);
   check(profileToken.RecentAlt&&profileToken.EffectiveHoney==0&&profileToken.EffectiveSellTax==2,"fonte alternativa com par e impostos");
   check(PaperProfile.SecurityGate(profileToken,45,10).Contains("mint"),"fonte alternativa nao libera mint desconhecido");
   profileToken.Mint=0;check(PaperProfile.SecurityGate(profileToken,45,10)==null,"complemento de campos sem inventar permissoes");
   profileToken.AltCritical=true;check(PaperProfile.SecurityGate(profileToken,45,10)=="Alerta critico contrato","alerta alternativo bloqueia");
   profileToken.Pair=other;check(!profileToken.RecentAlt&&!profileToken.EffectiveSellTax.HasValue,"nao reutiliza evidencia de outro par");
   bool badAlt=false;try{PublicApi.ParseAlternative(profileToken,altResponse);}catch{badAlt=true;}check(badAlt,"rejeita par alternativo diferente");
   var proofToken=new Token{Address=ca,Pair=pair,Dex="dex",Source="DEX Screener (publico)",Seen=now,Price=1,Liquidity=10000,SecuritySeen=now,Honey=0,Mint=0,Blacklist=0,CannotSell=0,BuyTax=1,SellTax=1,Dev=1};
   proofToken.HolderVerified=new HolderProof{Address=ca,Pair=pair,Dex="dex",Seen=now,State="Verificado",Top=30,CreatorBalance=1,OtherContracts=5};
   check(PaperProfile.SecurityGate(proofToken,45,10)==null&&proofToken.EffectiveTop==30,"holder confirmado no RPC");
   proofToken.HolderVerified.OtherContracts=55;check(PaperProfile.SecurityGate(proofToken,45,10)!=null,"contratos nao classificados concentrados");proofToken.HolderVerified.OtherContracts=5;
   proofToken.Mint=null;check(PaperProfile.SecurityGate(proofToken,45,10).Contains("mint"),"RPC nao presume permissao segura");proofToken.Mint=0;
   proofToken.HolderVerified.Pair=other;check(!proofToken.EffectiveTop.HasValue,"prova de outro par nao aprova");proofToken.HolderVerified.Pair=pair;
   proofToken.ConfirmedPrice=new PriceProof{Address=ca,Pair=pair,Dex="dex",Seen=now,State="Preco corroborado (bruto)",Primary=1,Secondary=1,PrimaryLiq=10000,SecondaryLiq=10000};
   check(MultiEvidence.QuoteGate(proofToken)==null,"cotacao dupla valida");proofToken.Price=1.3;check(MultiEvidence.QuoteGate(proofToken)!=null,"desvio apos verificacao bloqueado");proofToken.Price=1;
   check(WatchRules.Cross(proofToken,new SecondaryQuote{Price=1,Liquidity=1000,Seen=now})=="Divergencia de liquidez","divergencia liquidez");
   check(MultiEvidence.UInt256("0x"+new string('0',62)+"ff")==255&&MultiEvidence.UInt256("0x")==null,"uint ABI estrito");
   check(MultiEvidence.WordAddress("0x"+new string('0',24)+ca.Substring(2))==ca&&MultiEvidence.CodeResult("0x")&&!MultiEvidence.CodeResult("0x0"),"endereco e codigo ABI");
   check(!MultiEvidence.BalanceMatches(200,100,10000)&&MultiEvidence.BalanceMatches(101,100,10000),"saldo divergente detectado");
   var flat=new Observation{Address=ca,Pair=pair,Dex="dex",Source=o.Source,Engine=ObservationResearch.CurrentEngine,Time=o.Time,QuoteSeen=o.QuoteSeen,Price=2,Liquidity=10000};ObservationResearch.Attempt(flat,30,now,quote,null);check(flat.Return30==0&&!ObservationResearch.GoodState(flat.State30),"preco igual sinalizado");
   var extreme=new Observation{Address=ca,Pair=pair,Dex="dex",Source=o.Source,Engine=ObservationResearch.CurrentEngine,Time=o.Time,QuoteSeen=o.QuoteSeen,Price=1,Liquidity=10000};quote.Price=.001;ObservationResearch.Attempt(extreme,30,now,quote,null);check(extreme.Return30< -99&&!ObservationResearch.GoodState(extreme.State30),"extremo preservado e sinalizado");
   var later=new Observation{Address=ca,Pair=pair,Dex="dex",Source=o.Source,Engine=ObservationResearch.CurrentEngine,Time=now.AddMinutes(-120),QuoteSeen=now.AddMinutes(-120),Price=1,Liquidity=10000};quote.Price=1.2;ObservationResearch.Attempt(later,120,now,quote,null);check(later.Return120.HasValue&&Math.Abs(later.Return120.Value-20)<.0001,"retorno 120min");
   check(DiagnosticsLog.Cell("=cmd").StartsWith("\"'=")&&DiagnosticsLog.Cell(-10d)=="\"-10\"","CSV protege formulas e conserva numero negativo");
   check(DiagnosticsLog.Endpoint("https://api.dexscreener.com/tokens/v1/bsc/"+ca+"?key=private") == "/tokens/v1/bsc/{id}","endpoint sem query ou credencial");
   var st=ShadowStudy.Start("Moderado",wt,"Bloqueio teste","cfg",5,.06,.8,1,40,20,now);wt.BuyTax=wt.SellTax=1;wt.SecuritySeen=now;
   wt.Seen=now.AddMinutes(5);wt.Price=1.2;st.Apply(wt,wt.Seen);check(st.Raw.ContainsKey("5")&&st.Net["5"]==null&&st.Gap,"shadow bruto sem impostos e lacuna explicita");
   wt.Seen=now.AddMinutes(15);wt.Pair=other;st.Apply(wt,wt.Seen);check(!st.Raw.ContainsKey("15"),"shadow rejeita outro par");
   st.Apply(null,now.AddMinutes(126));check(st.Complete&&st.Quality["15"]=="Sem cotacao na janela"&&st.Barrier.StartsWith("Indeterminado"),"shadow expira sem inventar retorno");
   var shadowSer=new JavaScriptSerializer();var shadowCopy=shadowSer.Deserialize<ShadowStudy>(shadowSer.Serialize(st));check(shadowCopy.Quality["15"]=="Sem cotacao na janela"&&shadowCopy.Id==st.Id,"persistencia shadow");
   // ZIP round trip with .NET runtime used by updater.
   var zr=Path.Combine(Path.GetTempPath(),"bnb-diag-test-"+Guid.NewGuid().ToString("N"));try{Directory.CreateDirectory(Path.Combine(zr,"src"));File.WriteAllText(Path.Combine(zr,"src","test.csv"),"a,b\n1,2");DiagnosticZip.Create(Path.Combine(zr,"src"),Path.Combine(zr,"data.zip"));DiagnosticZip.Extract(Path.Combine(zr,"data.zip"),Path.Combine(zr,"out"));check(File.ReadAllText(Path.Combine(zr,"out","test.csv"))=="a,b\n1,2","ZIP roundtrip");}finally{if(Directory.Exists(zr))Directory.Delete(zr,true);}
   var archiveRoot=Path.Combine(Path.GetTempPath(),"bnb-v54-test-"+Guid.NewGuid().ToString("N"));
   try{var list=new List<Observation>();for(int i=0;i<1700;i++)list.Add(new Observation{Address=ca,Time=now.AddMinutes(-60).AddMilliseconds(i),Price=1});var expired=new Observation{Address=ca,Time=now.AddHours(-4),Price=1};list.Add(expired);
    check(ObservationArchive.MoveFinished(archiveRoot,list,now)==1&&list.Count==1700,"arquivo preserva mais de 1500 pendentes");list.Add(expired);check(ObservationArchive.MoveFinished(archiveRoot,list,now)==1&&ObservationArchive.All(archiveRoot,list).Count()==1701,"arquivo idempotente apos reinicio");
   }finally{if(Directory.Exists(archiveRoot))Directory.Delete(archiveRoot,true);}
   return passed+" testes deterministicos aprovados. Sem rede, sem transacoes, sem garantia de rentabilidade.";
  }

  static void SelfTest(){ResearchTests.Run();MainForm.RecoveryTest();MainForm.RegressionTest();MainForm.ReplayCaptureTest();ReplayTests.Run();FailureTests();MainForm.TestLayout();
   using(var a=new NumericUpDown{Value=5,DecimalPlaces=2})using(var mirrorTest=new NumericUpDown{DecimalPlaces=2}){
    int changes=0;MainForm.BindAmount(a,mirrorTest,delegate{changes++;});if(mirrorTest.Value!=5||changes!=0)throw new Exception("valor inicial");
    mirrorTest.Value=3.75m;if(a.Value!=3.75m||changes!=1)throw new Exception("entrada do painel");a.Value=10;if(mirrorTest.Value!=10||changes!=2)throw new Exception("entrada do paper");}
   if(!MainForm.MatchesSearch(new Token{Address="0xAbC"}," abc ")||MainForm.MatchesSearch(new Token{Symbol="BNB"},"xyz"))throw new Exception("busca local");
   using(var g=new DataGridView{AllowUserToAddRows=false,ReadOnly=true}){
    g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Token",SortMode=DataGridViewColumnSortMode.NotSortable});
    g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Opportunity",SortMode=DataGridViewColumnSortMode.Programmatic,ValueType=typeof(double)});
    g.Rows.Add("low",9d);g.Rows.Add("high",100d);g.Rows.Add("mid",55d);g.Rows[1].Tag="high-tag";
    MainForm.SortOpportunityGrid(g,false);if(Convert.ToDouble(g.Rows[0].Cells[1].Value)!=100||Convert.ToString(g.Rows[0].Tag)!="high-tag"||Convert.ToDouble(g.Rows[2].Cells[1].Value)!=9)throw new Exception("Falha na ordenacao decrescente.");
    MainForm.SortOpportunityGrid(g,true);if(Convert.ToDouble(g.Rows[0].Cells[1].Value)!=9||Convert.ToDouble(g.Rows[2].Cells[1].Value)!=100||Convert.ToString(g.Rows[2].Tag)!="high-tag")throw new Exception("Falha na ordenacao crescente.");
   }
   var t=new Token{Liquidity=50000,Volume=40000,Change=30,Top=0,Dev=0,BuyTax=0,SellTax=0,Honey=0,RecentRecipients=0,ChainSeen=DateTime.UtcNow};
   if(t.Score!=100||t.Coverage!=100)throw new Exception("Falha no score legado.");
   t.Seen=DateTime.UtcNow;t.SecuritySeen=DateTime.UtcNow;t.Price=1;t.Mint=0;t.Blacklist=0;t.CannotSell=0;t.Buys=10;t.Sells=0;t.VolumeGrowth=100;t.PeakBlockRecipients=0;
   if(t.Opportunity!=100||t.DataCoverage!=100||t.Risk!=0)throw new Exception("Falha nos indices V3.");
   var candles=new List<Candle>();for(int i=0;i<12;i++)candles.Add(new Candle{Time=i*60,Open=1+i,High=2+i,Low=.5+i,Close=1.5+i,Volume=10+i});ChartResearch.Analyze(t,candles);t.Bars=candles.GroupBy(x=>x.Time).Select(x=>x.First()).OrderBy(x=>x.Time).ToArray();if(t.Structure!="Alta HH/HL"||t.CandleCount!=12||t.VolumeRatio<=1)throw new Exception("Falha no teste grafico V4.");
   var words=Enumerable.Repeat(new string('0',64),12).ToArray();words[0]="2".PadLeft(64,'0');words[1]="5c952063c7fc8610ffdb798152d69f0b9550762b".PadLeft(64,'0');words[11]="1".PadLeft(64,'0');
   var sample=new Token();PublicApi.DecodeMigration(sample,"0x"+string.Concat(words));if(sample.Migrated!=true)throw new Exception("Falha ABI migration V4.");words[11]=new string('0',64);PublicApi.DecodeMigration(sample,"0x"+string.Concat(words));if(sample.Migrated!=false)throw new Exception("Falha ABI curve V4.");
   var cal=new Book();for(int i=0;i<20;i++)cal.History.Add(new Trade{CalibrationKey="a",OutcomeWin=i<15});
   var cs=MainForm.Stats(cal,"a");if(cs.N!=20||cs.Wins!=15||cs.Lower>=75||cs.Lower<=0||MainForm.Stats(cal,"b").N!=0)throw new Exception("Falha na calibracao.");

   t.Honey=1;if(t.Score!=0||t.Risk!=100||!t.Blocked)throw new Exception("Falha no bloqueio honeypot.");
   if(!PublicApi.IsAddress("0x0000000000000000000000000000000000000001")||PublicApi.IsAddress("0x123"))throw new Exception("Falha no CA.");
   if(!BraveReader.IsPulse("https://axiom.trade/pulse?chain=bnb")||BraveReader.IsPulse("https://axiom.trade.evil.example/pulse")||BraveReader.IsPulse("https://axiom.trade/account"))throw new Exception("Falha na verificacao Pulse.");
   var ser=new JavaScriptSerializer();var b=new Book();b.Positions.Add(new Position{Address="test",Cost=5,Qty=2});var round=ser.Deserialize<Book>(ser.Serialize(b));if(round.Cash!=100||round.Positions.Count!=1||round.Positions[0].Cost!=5)throw new Exception("Falha no armazenamento.");
  }
  [STAThread]static void Main(string[] args){if(args.Contains("--self-test-quiet")){try{SelfTest();Environment.ExitCode=0;}catch(Exception e){Console.Error.WriteLine(e.ToString());Environment.ExitCode=1;}return;}if(args.Contains("--self-test")){try{SelfTest();MessageBox.Show("Auto-teste OK: score, filtro critico, CA, URL e persistencia.","BNB Agent");}catch(Exception e){MessageBox.Show(e.Message,"Auto-teste falhou");Environment.ExitCode=1;}return;}ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;ServicePointManager.DefaultConnectionLimit=PublicApi.Connections;Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);Application.ThreadException+=delegate(object sender,System.Threading.ThreadExceptionEventArgs e){MainForm.Crash("Interface",e.Exception);};AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){var x=e.ExceptionObject as Exception;if(x!=null)MainForm.Crash("Encerramento",x);};TaskScheduler.UnobservedTaskException+=delegate(object sender,UnobservedTaskExceptionEventArgs e){MainForm.Crash("Tarefa",e.Exception);e.SetObserved();};Theme.Init();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);bool created;using(var instance=new System.Threading.Mutex(true,"BNBIntelligenceAgentSingleDesktop",out created)){if(!created){MessageBox.Show("Outra instância do agente está aberta. Use a janela existente.");return;}try{Application.Run(new MainForm());}finally{instance.ReleaseMutex();}}}}
}
