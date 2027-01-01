using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Second external review of the integration. Every case was first reproduced against the code that was reviewed.
 public partial class MainForm {
  // The return of a pool on a controlled timeline: what the source answers, second by second, and what BNB Chain proves.
  sealed class Return524 {
   readonly MainForm f;readonly DateTime zero;public readonly Position P;
   public Return524(MainForm form,bool quarantined){f=form;P=f.Hold(W);f.emptyPools.Clear();zero=DateTime.UtcNow.AddMinutes(-4);f.TrackEmpty(new[]{Row(0,"",0,0,0)});P.Suspicion=new LiquidityCase{Since=zero.AddMinutes(quarantined?-40:-5),LastReading=zero,Quarantined=quarantined?(DateTime?)zero:null};}
   public EmptyPool Pool{get{EmptyPool x;return f.emptyPools.TryGetValue(PoolKey(P),out x)?x:null;}}
   public bool Suspect{get{return Pool!=null;}}
   Token Row(double at,string content,double? liquidity,double volume,int buys){var t=Safe(Quote(PoolA,1));t.Liquidity=liquidity;t.Volume=volume;t.Buys=buys;t.Sells=0;t.Change=content.Length==0?0:content[0];t.Seen=t.FirstSeen=t.Asked=zero.AddSeconds(at);t.Route="monitor";return t;}
   // since = seconds before which this content was already known. cache = age said by the answer.
   public bool Answer(double at,string content,bool active=true,double? since=null,string route="monitor",double? cache=null,double? liquidity=50000){var t=Row(at,content,liquidity,active?900:0,active?5:0);if(since.HasValue)t.FirstSeen=zero.AddSeconds(since.Value);t.Route=route;t.CacheAge=cache;f.TrackEmpty(new[]{t});return Suspect;}
   public void Proof(double at,string block,bool? empty=false,bool funded=false){if(Pool!=null)Pool.Proof=new PoolProof{Empty=empty,Funded=funded,Block=block,Seen=zero.AddSeconds(at)};}
   public void Lost(){f.MissedPools(new Token[0]);}
  }
  static Dictionary<string,Action> Revisao524(FakeNet net){return new Dictionary<string,Action>{{"524 revisao quarentena",()=>Quarantine524(net)},{"524 revisao estudos sociais",()=>SocialTurns524(net)},{"524 revisao respostas das fontes",()=>Answers524(net)},{"524 revisao atraso da tela",Delay524}};}
  static void Quarantine524(FakeNet net){
   net.ResetChain();net.Pools.Clear();
   Action<bool,Action<Return524>> with=(quarantined,step)=>{using(var f=Open(NewFolder())){step(new Return524(f,quarantined));f.closing=true;}};
   // Before 30 minutes. One current reading is enough, a stopped source is not a reading.
   with(false,r=>{Check(r.Answer(5,"a",since:-400),"cotacao positiva congelada nao encerra a suspeita recente");Check(r.Answer(70,"a",since:-400)&&r.Answer(130,"a",since:125),"o mesmo conteudo congelado nao encerra depois, nem com a memoria de cotacoes vazia");Check(!r.Answer(135,"b"),"conteudo novo encerra");});
   with(false,r=>Check(!r.Answer(5,"a"),"uma leitura atual encerra a suspeita recente"));
   with(false,r=>{Check(r.Answer(5,"a",since:-20,route:"scanner"),"copia anterior ao alarme, de outro endereco, nao encerra");Check(r.Answer(8,"a",cache:12),"resposta guardada em cache desde antes do alarme nao encerra");Check(!r.Answer(8.5,"a",cache:3),"resposta de cache gerada depois do alarme encerra");});
   with(false,r=>{Check(r.Answer(5,"a",liquidity:null),"liquidez desconhecida nao encerra");});
   with(false,r=>{r.Proof(4,"0x1",true);r.Pool.Proof.Seen=DateTime.UtcNow;Check(r.Answer(5,"a"),"BNB Chain confirma o pool vazio: a fonte sozinha nao encerra");});
   // The same answer at 0, 31, 62 and 93 seconds. With trades reported it is a source that stopped or a cache, whatever BNB Chain says.
   with(true,r=>{for(int i=0;i<4;i++){r.Answer(5+31*i,"a",since:5);r.Proof(6+31*i,"0x"+i);}Check(r.Suspect&&r.Pool.BackCount==1,"respostas identicas em 0, 31, 62 e 93 s sao uma observacao so");});
   with(true,r=>{for(int i=0;i<4;i++){r.Answer(5+31*i,"a",false,5);if(i==0)r.Proof(6,"0x1");}Check(r.Suspect&&r.Pool.BackCount==2,"pool sem negocios: uma prova vale uma observacao, nao todas");});
   with(true,r=>{r.Proof(4,"0x1");r.Answer(5,"a",false,5);r.Answer(36,"a",false,5);Check(r.Pool.BackCount==1,"prova anterior a observacao nao conta como nova");r.Proof(37,"0x2");r.Answer(38,"a",false,5);Check(r.Pool.BackCount==2,"prova posterior conta");r.Proof(60,"0x2");r.Answer(75,"a",false,5);Check(r.Pool.BackCount==2,"o mesmo bloco nao e outra prova");r.Proof(76,"0x3");Check(!r.Answer(77,"a",false,5),"pool realmente parado sai com tres observacoes provadas em blocos diferentes");});
   // The same content coming from another address is still the same content. A, B, A is two observations.
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(10,"b");r.Answer(16,"a",route:"scanner");Check(r.Suspect&&r.Pool.BackCount==2,"conteudo ja visto, por outro endereco, nao e nova observacao");Check(!r.Answer(20,"c"),"terceiro conteudo libera");});
   // Frozen, expired proof, renewed proof, broken connection and unknown liquidity.
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(10,"b",since:-400);r.Answer(16,"c",since:-400);Check(r.Suspect&&r.Pool.BackCount==1,"fonte congelada nao soma observacoes");});
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(40,"b");Check(r.Answer(70,"c"),"prova vencida nao libera");r.Proof(71,"0x9");Check(!r.Answer(72,"c"),"prova renovada libera");});
   with(true,r=>{r.Answer(5,"a");r.Answer(10,"b");Check(r.Answer(16,"c"),"sem prova nao libera");r.Proof(17,"0x1",null);Check(r.Answer(18,"d"),"prova sem resposta nao libera");r.Proof(19,"0x2",null,true);Check(!r.Answer(20,"e"),"saldo em token sem referencia de valor prova que o pool nao esta vazio");});
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(10,"b");r.Lost();Check(r.Answer(16,"c")&&r.Pool.BackCount==1,"queda da conexao recomeca a contagem");});
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(10,"b");r.Answer(12,"x",liquidity:null);Check(r.Answer(16,"c")&&r.Pool.BackCount==1,"liquidez desconhecida recomeca a contagem");});
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(10,"b");r.Answer(80,"c");Check(r.Pool.BackCount==1,"mais de 60 s sem resposta recomeca a contagem");});
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(10,"b");r.Answer(12,"z",liquidity:0);Check(r.Answer(16,"c")&&r.Pool.BackCount==1,"novo zero recomeca a contagem");});
   // Three observations in 8 seconds and a copy after 10. The copy does not complete the time.
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(9,"b");r.Answer(13,"c");Check(r.Suspect&&r.Pool.BackCount==3,"tres observacoes em 8 s ainda nao bastam");Check(r.Answer(16,"c"),"a copia recebida depois de 10 s nao completa o tempo");Check(!r.Answer(18,"d"),"outra observacao completa");});
   with(true,r=>{r.Answer(5,"a");r.Proof(6,"0x1");r.Answer(10,"b");Check(!r.Answer(16,"c"),"volta legitima: tres conteudos em mais de 10 s e prova atual");});
   // The content of a stopped source is remembered across a restart, when the memory of quotes starts empty.
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string dir=NewFolder();
   using(var f=Open(dir)){f.Hold(W);f.Pass();pool.Liquidity=0;f.Pass();pool.Liquidity=50000;var q=PublicApi.FetchQuoteBatch(new[]{CA}).Rows.Single();q.Route="x";q.FirstSeen=q.Seen.AddSeconds(-400);f.TrackEmpty(new[]{q});f.UpdateCases(new[]{CA},new[]{q});Check(f.books[W].Positions.Single().Suspicion.Stuck!=null,"conteudo parado gravado com a carteira");f.closing=true;}
   using(var f=Open(dir)){f.Pass();var p=f.books[W].Positions.Single();Check(p.Suspicion!=null&&f.MarkValue(p)==null,"reinicio: a fonte parada continua sem provar nada");pool.Buys++;f.Pass();Check(p.Suspicion==null,"reinicio: conteudo novo encerra");f.closing=true;}
   net.ResetChain();net.Pools.Clear();
  }

  static void SocialTurns524(FakeNet net){
   string dir=NewFolder(),caB="0x"+new string('b',40),caC="0x"+new string('c',40),pairB="0x"+new string('5',40),pairC="0x"+new string('6',40);net.Pools.Clear();net.Down.Clear();
   var a=new FakePool{CA=CA,Pair=PoolA};var b=new FakePool{CA=caB,Pair=pairB};var c=new FakePool{CA=caC,Pair=pairC};net.Pools.AddRange(new[]{a,b,c});
   try{using(var f=Open(dir)){
    Func<FakePool,double,double,SocialStudy> study=(p,minutes,wait)=>{var t=Safe(Quote(p.Pair,1));t.Address=p.CA;var s=new SocialStudy{Narrative="x",Name="x",Stage=SocialEngine.Emerging,Version=SocialEngine.Version,Started=DateTime.UtcNow.AddMinutes(-minutes),Study=f.NewSocialStudy(t,"teste")};s.Study.Started=s.Study.LastQuote=s.Started;s.Study.LastAttempt=DateTime.UtcNow.AddSeconds(-wait);f.socialStudies.Add(s);return s;};
    // Started at different times: only the one whose turn came is asked and touched.
    var due=study(a,3,40);var early=study(b,3,12);var over=study(c,8,5);var kept=early.Study.LastAttempt;var keptC=over.Study.LastAttempt;int hits=net.Count("dexscreener");Wait(f.AdvanceSocial());
    Check(net.Count("dexscreener")==hits+1&&due.Study.Samples==1,"estudo na sua vez recebe a cotacao");Check(early.Study.LastAttempt==kept&&early.Study.Samples==0,"estudo fora da vez nao perde a sua vez");Check(over.Study.LastAttempt==keptC&&over.Study.Quality.Count==0,"janela de um contrato nao consultado nao e fechada");
    Wait(f.AdvanceSocial());Check(net.Count("dexscreener")==hits+1,"ninguem na vez: nenhuma consulta");
    early.Study.LastAttempt=early.Study.LastAttempt.AddSeconds(-20);Wait(f.AdvanceSocial());Check(early.Study.Samples==1&&due.Study.Samples==1,"o segundo e consultado aos 30 s dele");
    // Two studies of one contract share one request and one answer.
    f.socialStudies.Clear();var one=study(a,3,40);var two=study(a,20,5);hits=net.Count("dexscreener");a.Buys++;Wait(f.AdvanceSocial());Check(net.Count("dexscreener")==hits+1&&one.Study.Samples==1&&two.Study.Samples==1&&one.Study.LastQuote==two.Study.LastQuote&&one.Study.LastAttempt==two.Study.LastAttempt,"contrato compartilhado: uma consulta para os dois estudos");
    // A study created while the answer is on the way.
    f.socialStudies.Clear();one=study(a,3,40);a.Buys++;System.Threading.Tasks.Task turn;SocialStudy fresh;lock(net.Pools){turn=f.AdvanceSocial();fresh=study(b,0,3600);kept=fresh.Study.LastAttempt;}Wait(turn);Check(one.Study.Samples==1&&fresh.Study.LastAttempt==kept&&fresh.Study.Samples==0,"estudo criado durante a coleta fica fora dela");Tick522();b.Buys++;Wait(f.AdvanceSocial());Check(fresh.Study.Samples==1,"e tem a sua vez na seguinte");
    // Two rounds that finish out of order: the older answer does not go over the newer one, and a finished study is written once.
    f.socialStudies.Clear();one=study(a,3,40);a.Buys++;System.Threading.Tasks.Task first,second;lock(net.Pools){first=f.AdvanceSocial();one.Study.LastAttempt=DateTime.MinValue;second=f.AdvanceSocial();}Wait(second);var last=one.Study.LastQuote;int samples=one.Study.Samples;Wait(first);Check(one.Study.LastQuote>=last&&samples>=1&&one.Study.Samples<=2,"respostas fora de ordem nao voltam no tempo");
    // Incomplete answer: the pool of one study is missing, the other is served.
    // Another address of the source: its first answer about a known pool waits for the order to be certain, so these cases use pools not seen before.
    Func<char,FakePool> other=x=>{var p=new FakePool{CA="0x"+new string(x,40),Pair="0x9"+new string(x,39)};net.Pools.Add(p);return p;};
    f.socialStudies.Clear();one=study(other('a'),3,40);two=study(b,3,40);net.Pools.Remove(b);Wait(f.AdvanceSocial());Check(one.Study.Samples==1&&two.Study.Samples==0&&two.Unanswered==0&&two.Study.Quality.Count==0,"resposta incompleta: o contrato ausente espera e nao conta como falha da fonte");net.Pools.Add(b);
    // Partial failure: 31 contracts go in two requests and one of them fails.
    f.socialStudies.Clear();one=study(other('f'),3,40);for(int i=0;i<30;i++)study(new FakePool{CA="0x"+i.ToString("x").PadLeft(40,'d'),Pair="0x"+i.ToString("x").PadLeft(40,'e')},3,40);net.FailPath="0x"+"1d".PadLeft(40,'d');Wait(f.AdvanceSocial());net.FailPath=null;Check(one.Study.Samples==1&&one.Unanswered==0,"a parte respondida e usada");Check(f.socialStudies.Count(s=>s.Unanswered==1)==1&&f.socialStudies.All(s=>s.Study.Quality.Count==0),"a parte que falhou fica marcada como sem resposta e nenhuma janela fecha");
    // The source is down past the end of a window: the window ends because its time ended, and the failure is on record.
    PublicApi.ResetLimits();f.socialStudies.Clear();one=study(a,8,40);net.Down.Add("dexscreener");Wait(f.AdvanceSocial());net.Down.Clear();PublicApi.ResetLimits();Check(one.Unanswered==1&&one.Study.Quality["5"]=="Sem cotacao na janela"&&one.Study.Raw["5"]==null&&!one.Study.Quality.ContainsKey("15"),"janela vencida sem resposta: vazia, com a falha registrada");
    Check(f.j7==null||f.j7.State==J7State.Off,"J7 desligado por padrao");f.closing=true;
   }}finally{net.Pools.Clear();net.Down.Clear();net.FailPath=null;PublicApi.ResetLimits();}Directory.Delete(dir,true);
  }

  // The public node refused 22 log searches in the diagnostic of build 521, always right after giving a block number, and the same search worked in other moments.
  static void Answers524(FakeNet net){
   net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});PublicApi.ResetLimits();int wait=PublicApi.BehindWait;PublicApi.BehindWait=1;string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));
   Func<SourceHealth> rpc=()=>HealthBySource().Single(x=>x.Name=="RPC BNB");Func<Token> token=()=>{var t=Safe(Quote(PoolA,1));t.ChainSeen=DateTime.MinValue;return t;};
   try{
    net.Logs="[]";var a=rpc();var one=PublicApi.Investigate(token());var b=rpc();Check(one.RecentChain&&one.TransferEvents==0&&one.CreatorRecipients==0&&b.NoEvents-a.NoEvents==2&&b.Usable-a.Usable==3&&b.Failed==a.Failed&&b.Empty==a.Empty,"busca sem eventos e resposta valida, nao falha nem vazio");
    net.Refusals=2;a=b;one=PublicApi.Investigate(token());b=rpc();Check(one.RecentChain&&one.CreatorRecipients.HasValue&&b.NotYet-a.NotYet==2&&b.BadRequests==a.BadRequests&&b.Failed-a.Failed==2&&b.Insufficient==a.Insufficient,"no atrasado: a mesma consulta e repetida e a leitura se completa");
    net.Refusals=99;a=b;one=PublicApi.Investigate(token());b=rpc();Check(!one.RecentChain&&!one.TransferEvents.HasValue&&b.NotYet-a.NotYet==3&&b.BadRequests==a.BadRequests&&net.Refusals==96,"recusa seguida: tres tentativas, e a leitura fica desconhecida");
    net.Refusals=99;net.RefusalCode=-32005;net.RefusalText="limit exceeded";a=b;PublicApi.Investigate(token());b=rpc();Check(net.Refusals==98&&b.Limited-a.Limited==1&&b.BadRequests==a.BadRequests,"limite de consultas nao e repetido na hora");
    net.Refusals=0;net.RefusalCode=-32602;net.RefusalText="header not found 0x"+new string('a',40);net.Reserve=1e18;net.Refusals=1;var t2=token();t2.Permission=null;a=b;PublicApi.AuditPermissions(t2);b=rpc();Check(t2.Permission.HasCode&&b.NotYet-a.NotYet==1&&b.BadRequests==a.BadRequests&&b.Partial==a.Partial,"lote recusado inteiro por no atrasado tambem e repetido");
    Func<string,ApiOutcome> bad=x=>DiagnosticsLog.Outcome(x,true,false);
    Check(bad("RPC erro -32602")==ApiOutcome.BadRequest&&bad("RPC erro -32000")==ApiOutcome.ProviderError&&bad("RPC sem resultado")==ApiOutcome.ProviderError&&bad("RPC erro -32005")==ApiOutcome.RateLimit&&bad("HTTP 429")==ApiOutcome.RateLimit&&bad("HTTP 503")==ApiOutcome.HttpError&&bad("NameResolutionFailure")==ApiOutcome.Dns&&bad("ConnectFailure")==ApiOutcome.NoAnswer&&bad("Timeout")==ApiOutcome.Timeout&&DiagnosticsLog.Outcome("HTTP OK / conteudo insuficiente: codigo 4029",false,false)==ApiOutcome.RateLimit,"cada falha no seu tipo");
    var names=Enum.GetValues(typeof(ApiOutcome)).Cast<ApiOutcome>().Select(DiagnosticsLog.OutcomeName).ToArray();Check(names.Distinct().Count()==names.Length,"nenhum tipo divide o nome com outro");
    // The files and the summary are two views of the same counters.
    DiagnosticsLog.Api("api.dexscreener.com","x","","NameResolutionFailure",3,0,true);var kinds=HealthBySource().ToDictionary(x=>x.Name,x=>x.Kinds().ToArray());foreach(var s in HealthBySource())Check(kinds[s.Name].Sum(k=>k.Value)==s.Sent+s.Cached+s.Avoided&&kinds[s.Name].All(k=>k.Value>=0),"os tipos somam as consultas: "+s.Name);
    DiagnosticsLog.Flush();var folder=Directory.GetDirectories(Path.Combine(dir,"registros")).Single();Func<string,string[]> read=n=>{using(var r=new StreamReader(new FileStream(Path.Combine(folder,n),FileMode.Open,FileAccess.Read,FileShare.ReadWrite)))return r.ReadToEnd().Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries);};
    Check(read("api_health.csv").Count(x=>x.Contains("bloco ainda indisponivel"))==6&&!read("api_health.csv").Any(x=>x.Contains("erro de parametros")),"arquivo: seis recusas por bloco que ainda nao existia, e nenhuma por parametros");var issues=read("rpc_issues.csv");Check(issues.Length==8&&issues[1].Contains("block range extends beyond current head block")&&issues.Last().Contains("{id}")&&!issues.Last().Contains("aaaa"),"a mensagem do no fica registrada, sem enderecos");
    var log=new StabilityLog("524");var now=DateTime.UtcNow;log.Sources(now,HealthBySource());log.Sources(now,HealthBySource());log.Quotes(now,new long[]{0,5,7,2,1});log.Quotes(now,new long[]{0,6,7,2,1});string text=log.Report(new Trade[0]);
    var h=StabilityHour.Merge(log.Data.Hours);Check(h.Kinds["RPC BNB: bloco ainda indisponivel"]==rpc().NotYet&&h.Sources["RPC BNB"][3]==rpc().Failed&&h.Kinds["Cotacoes: nova"]==6&&h.Kinds["Cotacoes: repetida pela fonte"]==7,"o resumo conta igual ao arquivo e nao repete");Check(text.Contains("Consultas por tipo de resposta")&&text.Contains("RPC BNB: bloco ainda indisponivel")&&text.Contains("Cotacoes: descartada por ser antiga"),"e mostra os tipos");
   }finally{PublicApi.BehindWait=wait;net.ResetChain();net.Pools.Clear();PublicApi.ResetLimits();DiagnosticsLog.Close();}Directory.Delete(dir,true);
  }

  // The window stopped for 5.4 s in the validation of build 521, during an export of the diagnostics.
  static void Delay524(){
   string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));
   using(var f=Open(dir)){
    f.pulseTimer.Stop();f.MeasureLag();using(f.ui.Step("Etapa lenta"))Thread.Sleep(1400);f.MeasureLag();Check(f.LastDelay>=1000&&f.LastDelaySteps.StartsWith("Etapa lenta 1"),"o atraso diz a etapa: "+f.LastDelaySteps);double seen=f.LastDelay;f.MeasureLag();Check(f.LastDelay==seen&&f.ui.Steps()=="","a etapa nao passa para a batida seguinte");
    Wait(System.Threading.Tasks.Task.Run(()=>{using(f.ui.Step("Outra linha"))Thread.Sleep(60);}));Check(!f.ui.Steps().Contains("Outra linha"),"trabalho fora da tela nao entra na conta");f.Guard("Tarefa",()=>Thread.Sleep(60));Check(f.ui.Steps().StartsWith("Tarefa"),"as tarefas isoladas tem nome");
    // The history of 9 hours of the real diagnostic had 50 thousand observations. The window only copies what is in memory.
    var js=new System.Web.Script.Serialization.JavaScriptSerializer();Func<int,DateTime,Observation> row=(i,t)=>new Observation{Address="0x"+i.ToString("x").PadLeft(40,'0'),Symbol="T"+i,Reason="Fora do filtro",Strategy="Momentum",Pair=PoolA,Dex=Dex,Source="DEX Screener (publico)",Engine=ObservationResearch.CurrentEngine,Kind="Rejeicao",Time=t,QuoteSeen=t,Price=1+i,Return30=i%7,State30="Bruto amostral"};
    int n=0;var start=DateTime.UtcNow.AddHours(-9);foreach(var name in f.books.Keys.ToArray()){string root=f.ArchivePath(name);Directory.CreateDirectory(root);for(int h=0;h<6;h++)File.WriteAllLines(Path.Combine(root,start.AddHours(h).ToString("yyyyMMdd-HH")+".ndjson"),Enumerable.Range(0,900).Select(k=>js.Serialize(row(++n,start.AddHours(h).AddSeconds(k)))));for(int k=0;k<200;k++)f.books[name].Observations.Add(row(++n,DateTime.UtcNow.AddSeconds(-k)));}
    var clock=System.Diagnostics.Stopwatch.StartNew();var copy=f.CopyWallets();double onScreen=clock.Elapsed.TotalMilliseconds;string rows=Path.Combine(dir,"o.csv"),sum=Path.Combine(dir,"r.csv");f.exporting=true;var live=f.books[W].Observations.Last();var writing=System.Threading.Tasks.Task.Run(()=>WriteHistory(copy,rows,sum));live.Reason="mudou depois da copia";
    // Meanwhile the wallets keep being saved, and the files that the export reads do not move.
    f.books[W].Observations.Add(row(++n,DateTime.UtcNow.AddMinutes(-200)));int kept=f.books[W].Observations.Count;f.archiveAttempts.Clear();f.InBook(W,f.SaveBook);Check(f.books[W].Observations.Count==kept&&!f.storageFault,"carteira gravada durante a exportacao, sem mover o arquivo");
    int beats=0;double worst=0;var beat=System.Diagnostics.Stopwatch.StartNew();while(!writing.IsCompleted){Application.DoEvents();worst=Math.Max(worst,beat.Elapsed.TotalMilliseconds);beat.Restart();Thread.Sleep(5);beats++;}writing.Wait();clock.Stop();f.exporting=false;
    Console.WriteLine("  exportacao de "+(n-1)+" observacoes: "+Math.Round(onScreen)+" ms na tela, "+Math.Round(clock.Elapsed.TotalMilliseconds)+" ms fora dela");Check(onScreen<1000&&beats>5&&worst<1000,"a tela continua respondendo: "+Math.Round(onScreen)+" ms, pior volta "+Math.Round(worst)+" ms");
    var lines=File.ReadAllLines(rows);Check(lines.Length==n&&lines.All(x=>!x.Contains("mudou depois")),"todas as linhas, como estavam no momento da copia: "+lines.Length+" de "+n);var total=File.ReadAllLines(sum);Check(total.Length==1+2*f.books.Count&&total[1].Contains(",5600,"),"resumo da mesma leitura: "+total[1]);
    f.archiveAttempts.Clear();f.InBook(W,f.SaveBook);Check(f.books[W].Observations.Count==kept-1,"depois da exportacao o arquivo volta a receber as linhas antigas");
    // The whole package, as the button makes it.
    string zip=Path.Combine(dir,"d.zip"),open=Path.Combine(dir,"aberto");var done=f.ExportTo(zip);while(!done.IsCompleted){Application.DoEvents();Thread.Sleep(5);}done.Wait();DiagnosticZip.Extract(zip,open);Check(new[]{"observacoes.csv","resumo.csv","operacoes.csv","estudos.json","estabilidade.txt","estabilidade.json","shadow_state.csv","fichas.csv","configuration.json","integridade.txt","LEIA-ME.txt"}.All(x=>File.Exists(Path.Combine(open,x))),"pacote completo");Check(File.ReadAllLines(Path.Combine(open,"observacoes.csv")).Length==n+1&&!f.exporting&&f.exportDiagnosticButton.Enabled,"com todas as observacoes");f.closing=true;}
   DiagnosticsLog.Flush();var file=Directory.GetFiles(Path.Combine(dir,"registros"),"atrasos_tela.csv",SearchOption.AllDirectories).Single();DiagnosticsLog.Close();var text=File.ReadAllLines(file);Check(text.Length>=2&&text[1].Contains("Etapa lenta"),"atraso gravado no diagnostico");Directory.Delete(dir,true);
  }
 }
}
