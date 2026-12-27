// Regressao da build 522: cotacoes, confirmacao da compra, quarentena e regras de entrada. Respostas ficticias de um servidor local.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Build522(FakeNet net){return new Dictionary<string,Action>{{"522 cotacoes",Quotes522},{"522 fluxos de cotacao",()=>Flows522(net)},{"522 confirmacao da compra",()=>Fills522(net)},{"522 quarentena",()=>Quarantine522(net)},{"522 quarentena e risco",()=>Limits522(net)},{"522 quarentena no replay",Replay522},{"522 regras de entrada",Rules522},{"522 carteiras",()=>Wallets522(net)},{"522 viabilidade",Viable522},{"522 fichas",()=>Sheets522(net)},{"522 fichas e falhas",()=>SheetFaults522(net)}};}

  static Token Shot(double price,DateTime seen,string route,double volume=20000){var t=Quote(PoolA,price);t.Seen=seen;t.Route=route;t.Volume=volume;return t;}
  static void Quotes522(){
   var at=DateTime.UtcNow.AddMinutes(-10);Func<int,DateTime> s=x=>at.AddSeconds(x);
   // The case of the audit: the monitor sees a new price and the scanner brings the previous one 2 seconds later, from another address.
   var book=new QuoteLedger();Check(book.See(Shot(1,s(0),"scanner"))==Photo.New,"primeira cotacao");Check(book.See(Shot(1,s(1),"monitor"))==Photo.Repeated,"mesmo conteudo por outro fluxo e repeticao");
   var fresh=Shot(.8,s(6),"monitor");Check(book.See(fresh)==Photo.New&&fresh.NotBefore==s(1)&&fresh.FirstSeen==s(6),"conteudo novo no monitor, com o intervalo da origem");
   var late=Shot(1,s(8),"scanner");Check(book.See(late)==Photo.Older&&QuoteLedger.Refused(late),"fotografia anterior do scanner nao substitui a recente");
   Check(late.Seen==s(8)&&late.FirstSeen==s(0)&&!late.Origin.HasValue,"recebimento, primeira vez e origem desconhecida sao tres coisas");
   Check(book.See(Shot(.8,s(11),"monitor"))==Photo.Repeated,"o monitor segue confirmando");
   // Content never seen before, but the scanner only knows it is newer than its own last answer.
   Check(book.See(Shot(.9,s(12),"scanner"))==Photo.New||book.Counts[(int)Photo.Unsure]>0,"classificada");
   var doubt=new QuoteLedger();doubt.See(Shot(1,s(0),"scanner"));doubt.See(Shot(1,s(20),"monitor"));doubt.See(Shot(.8,s(25),"monitor"));Check(doubt.See(Shot(.95,s(28),"scanner"))==Photo.Unsure,"intervalo que comeca antes: ordem incerta, recusada");
   Check(doubt.See(Shot(.95,s(45),"scanner"))==Photo.New,"quando a outra para de ser confirmada, a incerta passa a valer");
   Check(doubt.See(Shot(.7,s(50),"monitor"))==Photo.New,"o monitor volta com conteudo novo");
   // A late answer: received first, processed last.
   var order=new QuoteLedger();order.See(Shot(1,s(0),"a"));order.See(Shot(2,s(10),"a"));Check(order.See(Shot(1.5,s(5),"b"))==Photo.Older,"resposta atrasada com recebimento anterior nao vence");
   // HTTP cache: the age sent by the server moves the possible moment of the price back.
   var cached=new QuoteLedger();cached.See(Shot(1,s(0),"a"));cached.See(Shot(2,s(5),"a"));var old=Shot(3,s(10),"b");old.CacheAge=60;Check(cached.See(old)==Photo.Older&&old.FirstSeen==s(-50),"resposta de cache com 60 s nao e nova");
   // Two requests to the same address at the same time: the one asked first may arrive last with the old content.
   var both=new QuoteLedger();var quick=Shot(2,s(10),"a");quick.Asked=s(9);both.See(quick);var tardy=Shot(1,s(12),"a");tardy.Asked=s(8);Check(both.See(tardy)==Photo.Unsure,"pedidos sobrepostos: a resposta que chega por ultimo nao prova ser a mais nova");var other=Shot(3,s(16),"a");other.Asked=s(15);Check(both.See(other)==Photo.New,"pedido feito depois prova");
   // Only two readings, from different addresses, and nothing else known: the one asked later wins and a stop does not wait. An overlapping one does not win.
   var pair=new QuoteLedger();pair.See(Shot(1,s(0),"scanner"));Check(pair.See(Shot(.5,s(2),"monitor"))==Photo.New,"sem nenhum sinal contrario, vale a consulta feita depois");
   var lap=new QuoteLedger();lap.See(Shot(1,s(5),"scanner"));var cross=Shot(.5,s(7),"monitor");cross.Asked=s(3);Check(lap.See(cross)==Photo.Unsure,"consulta feita antes da cotacao em uso nao a substitui");Check(lap.See(Shot(.5,s(10),"monitor"))==Photo.New,"a consulta seguinte decide");
   // With one flow nothing changes: every new content is accepted.
   var single=new QuoteLedger();for(int i=0;i<50;i++)Check(single.See(Shot(1+i*.01,s(i*5),"m"))==Photo.New,"um fluxo so: tudo novo e aceito");
   Check(single.See(Shot(1,s(800),"m"))==Photo.New,"depois de 3 min o mesmo numero pode voltar");
   // Peeking never changes the ledger.
   var peek=new QuoteLedger();peek.See(Shot(1,s(0),"a"));peek.See(Shot(5,s(5),"b"),false);Check(peek.See(Shot(1,s(6),"a"))==Photo.Repeated&&peek.Counts.Sum()==2,"o acompanhamento nao altera o motor");
   // Frozen source: the 5 minute window has trades, so the same content for 6 minutes cannot be real.
   var stuck=new QuoteLedger();Token t=null;for(int i=0;i<=360;i+=5){t=Shot(1,DateTime.UtcNow.AddSeconds(i-360),"m");stuck.See(t);if(i==300)Check(!t.Frozen,"5 min com o mesmo conteudo ainda e possivel");}
   Check(t.Frozen&&!Timely(t,15)&&PaperProfile.All[2].MarketGate(t)=="Cotacao desatualizada"&&DataTrace.Untradable(t)!=null,"cotacao congelada nao avalia nem compra");
   var quiet=new QuoteLedger();for(int i=0;i<=900;i+=5){t=Shot(1,DateTime.UtcNow.AddSeconds(i-900),"m",0);t.Buys=t.Sells=0;quiet.See(t);}Check(!t.Frozen&&Timely(t,15),"pool sem negocios pode ficar parado");
   // The same pool twice in one cycle: the later answer, not the larger liquidity.
   var a=Shot(1,s(0),"busca");a.Liquidity=90000;var b=Shot(.5,s(3),"lote");b.Liquidity=40000;Check(PublicApi.Pick(new[]{a,b}).Single().Price==.5&&PublicApi.Pick(new[]{b,a}).Single().Price==.5,"mesmo par no ciclo: vale a resposta mais recente");
   var c=Quote(PoolB,7);c.Liquidity=500000;Check(PublicApi.Pick(new[]{a,b,c}).Single().Pair==PoolB,"pares diferentes: segue valendo a maior liquidez");
   // Volume: the same photograph is not its own past.
   var one=Shot(1,s(0),"m",1000);one.FirstSeen=s(0);one.VolumeGrowth=40;var two=Shot(1,s(30),"m",1000);two.FirstSeen=s(0);two.CarryVolume(one);Check(two.VolumeGrowth==40,"repeticao mantem o crescimento medido");
   // Random interleaving: a content already replaced is never accepted again while it is remembered.
   var r=new Random(5);for(int n=0;n<300;n++){
    var l=new QuoteLedger();double truth=1;var changes=new List<KeyValuePair<double,double>>{new KeyValuePair<double,double>(-100,1)};for(int k=0;k<40;k++)changes.Add(new KeyValuePair<double,double>(k*r.Next(4,12),truth+=1));Func<double,double> price=x=>changes.Last(z=>z.Key<=x).Value;
    double[] photo={1,1},taken={-50,-50};double used=0,worst=0;for(int x=0;x<300;x++)foreach(int flow in new[]{0,1}){if(x%(flow==0?5:30)!=0)continue;if(x-taken[flow]>=25){taken[flow]=x;photo[flow]=price(x);}var q=Shot(photo[flow],s(x),flow==0?"monitor":"scanner");if(l.See(q)==Photo.New){if(q.Price<used)worst=Math.Max(worst,used-q.Price.Value);used=q.Price.Value;}}
    Check(worst==0,"sequencia "+n+": o preco usado nunca volta para um ja substituido, recuo "+worst);}
  }

  static void Flows522(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();DiagnosticsLog.Init(Path.Combine(data,"registros"));
   using(var f=Open(data)){
    var p=f.Hold(W);f.Pass();pool.Price=1.2;pool.Buys++;f.Pass();Check(f.tokens[CA].Price==1.2&&f.tokens[CA].Photo==Photo.New,"monitor com preco novo");
    // The scanner still has the first photograph: 45% below would sell, 1.0 was the price of before.
    var old=Quote(PoolA,1);old.Route="scanner";f.TrackQuotes(new[]{old},"Scanner");f.Merge(old);Check(f.tokens[CA].Price==1.2&&f.PositionQuote(p).Price==1.2,"scanner atrasado nao muda o preco da posicao");
    var direct=Quote(PoolA,1);direct.Route="consulta";f.Merge(direct);Check(direct.Photo==Photo.Older&&f.tokens[CA].Price==1.2,"consulta que entra sem passar pelo registro tambem e conferida");
    var crash=Quote(PoolA,.4);crash.Route="busca";f.TrackQuotes(new[]{crash},"Scanner");f.Merge(crash);f.InBook(W,()=>f.ManageExits());Check(crash.Photo==Photo.Unsure&&f.books[W].Positions.Count==1,"cotacao de ordem incerta nao dispara stop");
    pool.Price=.4;pool.Sells++;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss"),"a queda confirmada pelo monitor dispara o stop na leitura seguinte");
    DiagnosticsLog.Flush();var rows=CsvFile.Rows(new StringReader(string.Join("",Directory.GetFiles(data,"cotacao_integridade*.csv",SearchOption.AllDirectories).Select(ReadShared)))).ToArray();Check(rows.Any(x=>x.Contains("Antiga, recusada"))&&rows.Any(x=>x.Contains("Ordem incerta, recusada")),"divergencia entre fluxos registrada: "+rows.Length);
    f.closing=true;}
   // Scan: the rows carry the time of their own answer.
   pool.Price=1;using(var f=Open(NewFolder())){Wait(f.Scan());Check(f.tokens[CA].Route!=null&&f.tokens[CA].Route.Contains("api.dexscreener.com")&&f.tokens[CA].FirstSeen!=DateTime.MinValue,"linha do scanner com rota e primeira vez");f.closing=true;}
   DiagnosticsLog.Close();Directory.Delete(data,true);net.Pools.Clear();
  }
  static string ReadShared(string path){using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var r=new StreamReader(s))return r.ReadToEnd();}

  static Token Ready522(double price){var t=Safe(Quote(PoolA,price));t.CandleCount=40;t.Structure="Alta HH/HL";t.VolumeRatio=2;t.VolumeGrowth=10;t.Uniformity=.5;t.ChartSeen=t.ChainSeen=DateTime.UtcNow;t.ChartPair=PoolA;t.TransferEvents=60;t.RecentRecipients=30;t.CreatorRecipients=0;t.CreatorOverlap=0;t.PeakBlockRecipients=2;t.PeakBlockShare=5;t.RepeatedRecipientShare=5;t.MultiRecipientTx=0;
   t.HolderVerified=new HolderProof{Address=CA,Pair=PoolA,Dex=Dex,CreatorAddress=t.Creator,State="Verificado",Seen=DateTime.UtcNow,Top=20,CreatorBalance=1,Block="0x10"};t.ConfirmedPrice=new PriceProof{Address=CA,Pair=PoolA,Dex=Dex,Seen=DateTime.UtcNow,State="Preco corroborado (bruto)",Primary=price,Secondary=price,PrimaryLiq=50000,SecondaryLiq=50000};return t;}
  static void Fills522(FakeNet net){
   net.ResetChain();net.Reserve=1e18;net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   using(var f=Open(NewFolder())){
    f.strategyMode.SelectedItem=W;f.autoPaper.Checked=true;var ready=Ready522(1);f.TrackQuotes(new[]{ready});f.Merge(ready);f.InBook(W,()=>Check(f.Reject(ready)==null,"token pronto: "+f.Reject(ready)));f.InBook(W,()=>f.RunEntries(W));Check(f.watches.Count==1,"em observacao");
    Action<int> older=sec=>{foreach(var w in f.watches.Values.Concat(f.queues.Values))w.Time=w.Time.AddSeconds(-sec);};
    older(10);f.Pass();Check(f.watches.Count==1&&f.queues.Count==0,"mesma cotacao nao confirma a observacao");
    pool.Price=1.002;pool.Buys++;f.Pass();Check(f.queues.Count==1&&f.watches.Count==0&&f.books[W].Positions.Count==0,"cotacao nova confirma e abre a ordem");
    // The defect of the six historical purchases: the answer of the next reading was the same photograph that created the order.
    older(2);for(int i=0;i<4;i++)f.Pass();Check(f.queues.Count==1&&f.books[W].Positions.Count==0&&f.queues[W].Repeats==4,"a mesma cotacao da ordem nao executa a compra");
    pool.Price=1.004;pool.Buys++;f.Pass();var x=f.books[W].History.LastOrDefault();Check(f.books[W].Positions.Count==1&&f.queues.Count==0&&x.FillPrice==1.004&&x.PlannedPrice==1.002&&x.PhotoAgeMs<5000,"executa so com cotacao realmente nova");
    Check(f.books[W].Positions[0].Engine=="V7.4"&&x.Engine=="V7.4"&&f.ReplayKey().StartsWith("V7.4|"),"coorte nova");f.closing=true;}
   // It expires instead of buying at a price that nobody confirmed.
   net.Pools.Clear();pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);using(var f=Open(NewFolder())){f.strategyMode.SelectedItem=W;f.autoPaper.Checked=true;var ready=Ready522(1);f.TrackQuotes(new[]{ready});f.Merge(ready);f.InBook(W,()=>{f.pending=f.MakePending(ready,"Momentum");f.pending.Time=f.pending.Time.AddSeconds(-2);});f.Pass();Check(f.queues.Count==1,"aguarda");f.queues[W].Time=f.queues[W].Time.AddSeconds(-50);f.Pass();
    Check(f.queues.Count==0&&f.books[W].Positions.Count==0&&f.books[W].Observations.Last().Reason.Contains("sem cotacao nova"),"45 s sem cotacao nova cancela: "+f.books[W].Observations.Last().Reason);f.closing=true;}
   // Same rule in the replay.
   var t0=DateTime.UtcNow.AddMinutes(-30);var path=new List<MarketFrame>();for(int i=0;i<6;i++){var y=ReplayTests.Frame(t0.AddSeconds(5*i+(i>0?5:0)),i>0,1,100000,i<2?i:i<4?1:2);path.Add(y);}
   Func<int,ReplayResult> play=n=>ReplayEngine.Run(path.Take(n),"Moderado","teste",new ReplaySettings());Check(play(2).Queued==1&&play(4).Filled==0&&play(4).Lost==0&&play(5).Filled==1,"replay: a ordem espera outra fotografia");
   net.ResetChain();net.Pools.Clear();
  }

  // Moves the clock of every suspicion back, as if the time had passed with the program reading.
  void Elapse(double minutes){foreach(var p in PoolPositions())if(p.Suspicion!=null){p.Suspicion.Since=p.Suspicion.Since.AddMinutes(-minutes);if(p.Suspicion.Quarantined.HasValue)p.Suspicion.Quarantined=p.Suspicion.Quarantined.Value.AddMinutes(-minutes);}SaveAll();}
  static void Quarantine522(FakeNet net){
   PublicApi.ResetLimits();PublicApi.ResetGecko();net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();Position p;Func<MainForm,Position> held=f=>f.books[W].Positions.Single();
   using(var f=Open(data)){
    f.Hold(W);f.Pass();pool.Liquidity=0;f.Pass();p=held(f);Check(p.Suspicion!=null&&p.Suspicion.Reason==ZeroPool&&!p.Suspicion.Quarantined.HasValue,"suspeita gravada na posicao");f.InBook(W,()=>Check(f.RiskStop().StartsWith("Risco desconhecido"),"ate 5 min bloqueia"));
    f.Elapse(6);f.Pass();int asked=net.Count("geckoterminal");Wait(f.SearchOthers());Check(net.Count("geckoterminal")==asked+1&&p.Suspicion.OtherSeen.HasValue&&!p.Suspicion.OtherLiquidity.HasValue,"depois de 5 min consulta outra fonte, e sem resposta continua desconhecido");f.InBook(W,()=>Check(f.RiskStop()!=null,"de 5 a 30 min continua bloqueado"));
    f.Elapse(10);f.Pass();f.closing=true;}
   // Restart during the investigation: the time goes on.
   using(var f=Open(data)){p=held(f);double minutes=(DateTime.UtcNow-p.Suspicion.Since.ToUniversalTime()).TotalMinutes;Check(minutes>15.9&&minutes<17&&f.SuspectPool(p)!=null&&f.PositionQuote(p)==null&&f.Suspect(CA),"reinicio na investigacao preserva estado e tempo: "+minutes);
    f.Pass();f.Elapse(15);Check(!Isolated(p),"o tempo sozinho nao isola");f.Pass();Check(p.Suspicion.Quarantined.HasValue&&Isolated(p),"depois de 30 min entra em quarentena");f.InBook(W,()=>Check(f.RiskStop()==null,"outras compras voltam dentro dos limites: "+f.RiskStop()));Check(!f.InOther(Quote(PoolA,1)),"o contrato segue bloqueado em todas as carteiras");
    Check(f.books[W].History.Count==1&&f.books[W].Positions.Count==1&&Today(f.books[W])==0,"quarentena nao e venda nem resultado");var b=f.books[W];double value=0;f.InBook(W,()=>{b.Equity.Clear();f.RecordEquity();value=b.Equity.Last().Value;});Check(Close(value,b.Cash)&&b.Equity.Last().Pending==5,"patrimonio conservador conta a perda integral e marca a pendencia");var view=f.Wallet(W);Check(Close(view.Equity.Value,b.Cash)&&view.OpenPnl==0&&view.Pending==5&&view.PendingCount==1&&view.Halt==null,"tela: patrimonio conservador, pendencia separada e nenhum prejuizo inventado");f.closing=true;}
   using(var f=Open(data)){p=held(f);Check(p.Suspicion.Quarantined.HasValue&&f.SuspectPool(p)!=null,"reinicio na quarentena");p.Suspicion.LastReading=DateTime.UtcNow.AddMinutes(-6);f.InBook(W,()=>Check(!Isolated(p)&&f.RiskStop()!=null,"sem leitura atual volta a bloquear"));f.Pass();f.InBook(W,()=>Check(f.RiskStop()==null,"com leitura atual libera"));
    f.Elapse(1440);f.Pass();Check(p.Suspicion.Flagged&&f.notices.Any(n=>n.Text.Contains("24 h"))&&f.books[W].Positions.Count==1,"24 h sinalizada, sem inventar resultado");
    // Liquidity comes back: three readings and the balance on chain, never a single positive answer.
    pool.Liquidity=50000;pool.Buys++;f.Pass();Check(p.Suspicion!=null&&!f.MarkValue(p).HasValue,"uma leitura positiva nao libera a quarentena");
    pool.Buys++;f.Pass();foreach(var x in f.emptyPools.Values)x.Back=x.Back.AddSeconds(-12);pool.Buys++;f.Pass();Check(p.Suspicion!=null,"tres leituras sem a BNB Chain nao liberam");
    net.Reserve=9e17;f.Ask();f.Pass();Check(p.Suspicion==null&&f.MarkValue(p).HasValue&&f.books[W].Positions.Count==1&&f.books[W].History.Count==1&&p.SuspectMinutes>1400,"liquidez confirmada libera sem registrar perda");f.closing=true;}
   using(var f=Open(data)){Check(held(f).Suspicion==null&&f.emptyPools.Count==0&&BookIssue(f.books[W],300)==null,"liberacao tambem fica salva");f.closing=true;}
   Directory.Delete(data,true);
   // The source answers, but without the pool: after a minute it is a suspicion, and the chain can prove the loss.
   net.ResetChain();data=NewFolder();using(var f=Open(data)){f.Hold(W);f.Pass();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolB});f.Pass();p=held(f);Check(p.Suspicion==null,"uma ausencia nao abre suspeita");
    foreach(var k in f.absentPools.Keys.ToArray())f.absentPools[k]=f.absentPools[k].AddSeconds(-61);foreach(var t in f.trackedQuotes.Values.Concat(f.tokens.Values))t.Seen=t.Seen.AddSeconds(-61);f.Pass();Check(p.Suspicion!=null&&p.Suspicion.Absent&&p.Suspicion.Reason==AbsentPool,"par ausente por 1 min abre suspeita");
    net.Down.Add("dexscreener");var reading=p.Suspicion.LastReading;PublicApi.ResetLimits();f.Pass();Check(p.Suspicion.LastReading==reading,"queda da fonte nao conta como leitura");net.Down.Clear();
    net.Pools.Add(new FakePool{CA=CA,Pair=PoolA,Price=2});f.Pass();Check(p.Suspicion==null,"par de volta antes de 30 min encerra a suspeita");f.closing=true;}Directory.Delete(data,true);
   // An old positive copy from the scanner does not restart the clock.
   net.ResetChain();net.Pools.Clear();net.Pools.Add(pool);pool.Liquidity=50000;data=NewFolder();using(var f=Open(data)){f.Hold(W);f.Pass();pool.Liquidity=0;f.Pass();p=held(f);var since=p.Suspicion.Since;pool.Liquidity=50000;var copy=Quote(PoolA,1);copy.Buys=pool.Buys;copy.Route="scanner";f.TrackQuotes(new[]{copy},"Scanner");Check(f.SuspectPool(p)!=null&&p.Suspicion.Since==since,"copia antiga nao encerra a suspeita");f.closing=true;}Directory.Delete(data,true);
   // Books of the previous builds have none of the new fields.
   var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};var old=json.Deserialize<Book>("{\"Cash\":295,\"Positions\":[{\"Address\":\""+CA+"\",\"Symbol\":\"OLD\",\"Qty\":4,\"Cost\":5,\"InitialCost\":5,\"EntryPair\":\""+PoolA+"\",\"EntryDex\":\"pancakeswap\",\"Engine\":\"V7.3\"}],\"History\":[{\"Side\":\"Compra virtual\",\"Address\":\""+CA+"\",\"Symbol\":\"OLD\",\"Amount\":5,\"Engine\":\"V7.3\"}]}");
   Check(old.Positions[0].Suspicion==null&&old.Positions[0].PositionId==null&&!old.Positions[0].SuspectMinutes.HasValue&&BookIssue(old,300)==null,"carteira antiga abre com os campos novos vazios");
   net.ResetChain();net.Pools.Clear();
  }

  static void Limits522(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   Action<Action<MainForm,Position>> with=step=>{pool.Liquidity=50000;string data=NewFolder();using(var f=Open(data)){f.Hold(W);f.Pass();pool.Liquidity=0;f.Pass();f.Elapse(31);f.Pass();var p=f.books[W].Positions[0];Check(Isolated(p),"em quarentena");f.InBook(W,()=>step(f,p));f.closing=true;}Directory.Delete(data,true);};
   with((f,p)=>{Check(f.RiskStop()==null,"dentro dos limites");f.dailyLoss.Value=5;Check(f.RiskStop()=="Limite diário ou sequência de perdas","perda integral conta na perda diaria");});
   with((f,p)=>{f.exposure.Value=9.99m;Check(f.RiskStop()=="Limite de exposição por carteira","custo da pendencia conta na exposicao");});
   with((f,p)=>{f.ddLimit.Value=1;Check(f.RiskStop()=="Drawdown máximo","perda integral conta no drawdown");});
   with((f,p)=>{var other=Safe(Quote(PoolB,1));other.Address=other.Permission.Address=Other;f.tokens[Other]=other;f.TrackQuotes(new[]{other});Check(f.BuyCore(other,5,"outra",null,"Momentum"),"outra compra e possivel");Check(f.Reject(Safe(Quote(PoolA,1)))!=null,"o mesmo contrato nao");
    var engine=f.Reject(other);var known=f.KnownBlockers(other);Check((engine==null)==(known.Count==0)&&(engine==null||known[0].Text==engine),"funil igual ao motor durante a quarentena");});
   // Manual wallet: same times, and every limit is checked while something is pending.
   net.Reserve=1e18;pool.Liquidity=50000;string dir=NewFolder();using(var f=Open(dir)){
    f.portfolioView.SelectedItem=Manual_;f.book=f.books[Manual_];f.thesis.Text="tese";f.Hold(Manual_);f.Pass();pool.Liquidity=0;f.Pass();var other=new FakePool{CA=Other,Pair=PoolB};net.Pools.Add(other);Action pick=()=>{var t=Quote(PoolB,1);t.Address=Other;f.tokens[Other]=f.selected=t;};
    pick();var e=Fails(f.Buy);Check(e!=null&&e.Contains("liquidez suspeita")&&f.book.Positions.Count==1,"manual bloqueada antes de 30 min: "+e);f.Elapse(31);f.Pass();f.dailyLoss.Value=5;pick();e=Fails(f.Buy);Check(e!=null&&e.Contains("Limite diário")&&f.book.Positions.Count==1,"manual respeita o limite no pior caso: "+e);
    f.dailyLoss.Value=10;pick();e=Fails(f.Buy);Check(e==null&&f.book.Positions.Count==2,"manual volta depois de 30 min dentro dos limites: "+e);f.closing=true;}Directory.Delete(dir,true);
   net.ResetChain();net.Pools.Clear();
  }

  static void Replay522(){
   // One sequence, two readers: the replay and the live limits must agree minute by minute.
   var t0=DateTime.UtcNow.AddHours(-3);string second="0x"+new string('8',40);Func<double,bool,MarketFrame> frame=(m,suspect)=>{var f=ReplayTests.Frame(t0.AddMinutes(m),m%1!=0,1,100000,(int)(m*12));if(suspect){f.Rows[0].Suspect=true;f.Rows[0].Liquidity=0;f.Rows[0].Eligible.Clear();}return f;};
   var list=new List<MarketFrame>();for(double s=0;s<40;s+=5)list.Add(frame(s/60,false));double from=list.Last().Time.Subtract(t0).TotalMinutes+.1;
   for(double m=from;m<60;m+=.5){var f=frame(m,true);var o=ReplayTests.Frame(f.Time,false,1,100000,(int)(m*10)).Rows[0];o.Address=second;o.Pair=PoolB;f.Tick=false;f.Rows.Add(o);list.Add(f);}
   var set=new ReplaySettings{MaxPositions=3};Func<double,ReplayResult> until=m=>ReplayEngine.Run(list.Where(f=>f.Time<=t0.AddMinutes(m)),"Moderado","teste",set);
   Check(until(1).Filled==1&&until(29).Watched==1,"replay: bloqueado antes de 30 min");Check(until(40).Filled==2&&until(40).Open==2&&until(40).Closed==0&&!until(40).Complete,"replay: outras compras voltam depois de 30 min, sem resultado inventado");
   Check(ReplayEngine.Run(list,"Moderado","teste",new ReplaySettings{MaxPositions=3,DailyLoss=5}).Filled==1&&ReplayEngine.Run(list,"Moderado","teste",new ReplaySettings{MaxPositions=3,MaxDrawdown=4}).Filled==1&&ReplayEngine.Run(list,"Moderado","teste",new ReplaySettings{MaxPositions=3,Exposure=9}).Filled==1,"replay: limites no pior caso");
   // A gap in the captures is not a reading.
   var gap=list.Where(f=>f.Time<t0.AddMinutes(5)||f.Time>t0.AddMinutes(32)).ToList();foreach(var f in gap)if(f.Time>t0.AddMinutes(32))f.Rows.RemoveAll(x=>x.Suspect);Check(ReplayEngine.Run(gap,"Moderado","teste",set).Filled==1,"replay: sem leitura da posicao continua bloqueado");
   // Live and replay use the same function for the times.
   var now=DateTime.UtcNow;for(int m=0;m<1500;m+=7)foreach(int age in new[]{0,4,6}){var p=new Position{Suspicion=new LiquidityCase{Since=now.AddMinutes(-m),LastReading=now.AddMinutes(-age),Quarantined=now}};Check(Isolated(p)==(m>=30&&age<=5),"minuto "+m+", leitura ha "+age);}
   Check(QuarantineRules.Stage(now.AddMinutes(-4.9),now)==CaseStage.Blocked&&QuarantineRules.Stage(now.AddMinutes(-5),now)==CaseStage.Searching&&QuarantineRules.Stage(now.AddMinutes(-1440),now)==CaseStage.Prolonged,"etapas");
  }

  static void Rules522(){
   Func<double?,int?,string> gate=(dev,holders)=>{var t=Safe(Quote(PoolA,1));t.Dev=dev;t.Holders=holders;string a=PaperProfile.SecurityGate(t,45,10);var b=Blockers.Contract(t,45,10);Check((a==null)==(b.Count==0)&&(a==null||b[0].Text==a),"funil igual ao motor: "+a);return a;};
   Check(gate(-3,500)=="Distribuicao insuficiente: creator"&&gate(130,500)=="Distribuicao insuficiente: creator"&&gate(double.NaN,500)=="Distribuicao insuficiente: creator","criador fora de 0 a 100% e desconhecido");
   Check(gate(0,0)!=null&&gate(0,1)!=null,"criador em 0% com 0 ou 1 holder e desconhecido");Check(gate(0,2)==null&&gate(0,null)==null&&gate(1,1)==null&&gate(100,500)=="Concentracao acima do limite","as demais respostas seguem iguais");
   var proved=Safe(Quote(PoolA,1));proved.Dev=0;proved.Holders=1;proved.HolderVerified=new HolderProof{Address=CA,Pair=PoolA,Dex=Dex,CreatorAddress=proved.Creator,State="Verificado",Seen=DateTime.UtcNow,Top=20,CreatorBalance=0,Block="0x10"};Check(PaperProfile.SecurityGate(proved,45,10)==null,"zero comprovado na BNB Chain vale");
   // Not changed on purpose: a proof on chain still does not override GoPlus saying 100%.
   proved.Dev=100;Check(PaperProfile.SecurityGate(proved,45,10)!=null,"a leitura do RPC nao desfaz a contradicao da GoPlus");
   // Studies inherited from the previous session leave room for new ones.
   using(var f=Open(NewFolder())){f.strategyMode.SelectedItem=W;Func<int,Token> t=i=>{var x=Safe(Quote(PoolA,1));x.Address="0x"+i.ToString("x").PadLeft(40,'0');x.Pair="0x"+(i+5000).ToString("x").PadLeft(40,'0');return x;};
    for(int i=1;i<=60;i++){var s=ShadowStudy.Start(W,t(i),"teste",f.ReplayKey(),5,.06,.8,1,30,20,DateTime.UtcNow);f.shadows.Add(s);f.shadowOld.Add(s.Id);}f.TryShadow(W,t(100),"Momentum nao confirmado");Check(f.shadows.Count==61,"herdados ocupam no maximo metade das vagas");for(int i=101;i<200;i++)f.TryShadow(W,t(i),"Momentum nao confirmado");Check(f.shadows.Count<=90&&f.shadowRefused.Count>0,"o limite continua existindo: "+f.shadows.Count);f.closing=true;}
  }

  static void Wallets522(FakeNet net){
   net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});string data=NewFolder();Action<MainForm> tick=f=>{f.lastBar=DateTime.MinValue;f.UpdateLiveUi();};
   using(var f=Open(data)){
    Check(f.followWallet.Checked&&f.ShownWallet()==W&&!f.WalletDiffers(),"acompanhamento ligado por padrao");
    foreach(var mode in ProfileNames.Concat(new[]{W})){f.strategyMode.SelectedItem=mode;tick(f);Check(f.ShownWallet()==mode&&object.ReferenceEquals(f.book,f.books[mode])&&f.shell.Wallet==Names.Label(mode)&&!f.shell.Differs,"o cabecalho acompanha o modo "+mode);}
    f.strategyMode.SelectedItem=PortfolioRules.Lab;tick(f);Check(ProfileNames.Contains(f.ShownWallet())&&!f.shell.Differs,"modo com varias carteiras mostra uma delas");f.portfolioView.SelectedItem="Agressivo";Check(f.followWallet.Checked&&!f.WalletDiffers(),"escolher outra carteira do agente mantem o acompanhamento");f.strategyMode.SelectedItem=W;
    // Looking at another wallet changes nothing that the agent uses.
    f.autoPaper.Checked=true;f.Hold(W);f.Pass();f.queues[W]=new PendingPaper{Address=Other,Strategy="Momentum",Time=DateTime.UtcNow,Config=f.ReplayKey(),Price=1};f.watches[W]=new PendingPaper{Address=Other,Strategy="Momentum",Time=DateTime.UtcNow,Config=f.ReplayKey(),Price=1};
    Func<string> engine=()=>string.Join("|",new[]{f.ReplayKey(),Convert.ToString(f.strategyMode.SelectedItem),string.Join(",",f.ActiveBookNames()),f.autoPaper.Checked.ToString(),f.queues.Count+"/"+f.watches.Count,f.js.Serialize(f.books.ToDictionary(b=>b.Key,b=>b.Value.Cash+"/"+b.Value.Positions.Count+"/"+b.Value.History.Count)),f.js.Serialize(f.Inputs().Select(x=>x.Value)),File.ReadAllText(f.SettingsFile())});string before=engine();
    foreach(var o in f.portfolioView.Items.Cast<object>().ToArray()){f.portfolioView.SelectedItem=o;tick(f);Check(engine()==before,"exibir "+o+" nao muda o agente");}
    Check(!f.followWallet.Checked&&f.WalletDiffers()&&f.shell.Differs&&f.shell.AgentName==Names.Label(W),"diferenca visivel no cabecalho e na barra");
    // The monitor goes on in the agent's wallet while another one is on the screen.
    f.queues.Clear();f.watches.Clear();var pool=net.Pools[0];pool.Price=.3;pool.Sells++;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W)!=null&&f.books[f.ShownWallet()].History.Count==0,"a saida acontece na carteira do agente");
    f.strategyMode.SelectedItem="Moderado";Check(f.ShownWallet()==Manual_,"com o acompanhamento desligado a exibicao nao muda sozinha");f.closing=true;f.Prefs.FollowWallet=f.followWallet.Checked;f.SavePrefsNow();}
   using(var f=Open(data)){Check(!f.followWallet.Checked&&f.ShownWallet()==Manual_&&Convert.ToString(f.strategyMode.SelectedItem)=="Moderado","reinicio mantem a carteira escolhida e o modo");f.followWallet.Checked=true;tick(f);Check(f.ShownWallet()=="Moderado"&&!f.shell.Differs,"ligar o acompanhamento volta para a carteira do agente");
    // The order screen is a visit, not a choice.
    f.tokens[CA]=f.selected=Safe(Quote(PoolA,1));f.OpenTicket();Check(f.followWallet.Checked&&f.ShownWallet()==Manual_,"ordem manual nao desliga o acompanhamento");f.strategyMode.SelectedItem=W;f.Go("Pulse");Check(f.ShownWallet()==W,"ao sair volta para a carteira do agente atual");
    f.OpenTicket();f.TrackQuotes(new[]{f.selected});Check(f.BuyCore(f.selected,5,"tese"),"compra manual");f.portfolioPages.Index=0;Check(f.ShownWallet()==Manual_,"depois da compra a posicao manual fica visivel");f.Go("Pulse");Check(f.ShownWallet()==W&&f.followWallet.Checked,"e a carteira do agente volta ao sair do portfolio");
    // Same numbers everywhere.
    f.Hold(W);foreach(var name in f.books.Keys){var w=f.Wallet(name);var b=f.books[name];Check(Close(w.Cash,b.Cash)&&w.Positions==b.Positions.Count&&Close(w.Realized,b.History.Sum(x=>x.Pnl??0))&&(!w.Equity.HasValue||Close(w.Equity.Value,f.Equity(b).Value)),"mesmos numeros em "+name);}
    f.closing=true;}
   // Preferences saved by 521 have no such field.
   Check(new JavaScriptSerializer().Deserialize<UiPrefs>("{\"Version\":1,\"Density\":\"Normal\"}").Clean().FollowWallet,"preferencia antiga abre com o acompanhamento ligado");Directory.Delete(data,true);net.Pools.Clear();
  }

  static void Viable522(){
   Func<double,double,double,Viability> make=(tax,liq,amount)=>{var t=Safe(Quote(PoolA,1));t.BuyTax=t.SellTax=tax;t.Liquidity=liq;return Viability.Of(t,amount,.06,.8,1,30,20);};
   var r=new Random(3);for(int i=0;i<400;i++){double tax=r.NextDouble()*5,liq=3000+r.NextDouble()*200000,amount=1+r.NextDouble()*40;var v=make(tax,liq,amount);
    double bought=PaperMath.Buy(amount,.06,.8,1,tax,liq);Func<double,double> net=rise=>(PaperMath.Sell(bought*(1+rise/100),.06,.8,1,tax,liq,false)/amount-1)*100;
    Check(Math.Abs(net(v.BreakEven.Value))<1e-6&&Math.Abs(net(v.RiseToTarget.Value)-30)<1e-6&&(v.FallToStop==0?net(0)<=-20:Math.Abs(net(v.FallToStop.Value)+20)<1e-6),"as altas dao o resultado prometido pelo motor");
    for(int k=0;k<4;k++)Check(Math.Abs(net(v.Rises[k].Value)-Viability.Targets[k])<1e-6&&(k==0||v.Rises[k]>v.Rises[k-1])&&v.Rises[k]>v.BreakEven,"alta para "+Viability.Targets[k]+"%");Check(Close(v.RoundTripPct.Value,net(0))&&v.PathRatio<1.5,"custo encurta o caminho");}
   // The case of the audit: US$ 5 with 2% of tax on each side.
   var ave=make(2,1e9,5);Check(Math.Abs(ave.BreakEven.Value-10.68)<.1,"entrada de US$ 5 com 2% de imposto por lado: "+ave.BreakEven);
   var missing=Quote(PoolA,1);var none=Viability.Of(missing,5,.06,.8,1,30,20);Check(none.Exit==null&&!none.BreakEven.HasValue&&none.Issue=="imposto não verificado"&&new RuleCase{Token=missing,V=none}.Refused().Length==0&&new RuleCase{Token=missing,V=none}.Unknown().Length==ShadowRule.All.Length,"dado ausente fica desconhecido, nao aprova nem recusa");
   var blocked=Safe(Quote(PoolA,1));blocked.CannotSell=1;Check(!Viability.Of(blocked,5,.06,.8,1,30,20).BreakEven.HasValue,"venda bloqueada nao tem alta que compense");Check(!make(0,20000,.05).BreakEven.HasValue,"gas maior que a entrada");Check(ViableRows(none).Count==1&&ViableRows(make(1,50000,5)).Count==10,"linhas da tela");
   // Rules.
   Func<Token,double?,string[]> cut=(t,watch)=>new RuleCase{Token=t,V=Viability.Of(t,5,.06,.8,1,30,20),WatchPrice=watch}.Refused();var good=Ready522(1);good.Bars=Enumerable.Range(0,30).Select(i=>new Candle{Time=i*60,Open=1,High=1.02,Low=.98,Close=1,Volume=10}).ToArray();
   Check(!cut(good,1).Contains("queda")&&cut(good,1.06).Contains("queda"),"confirmacao em queda");Check(!cut(good,1).Contains("candles")&&!cut(good,1).Contains("devolucao"),"grafico cheio");good.Bars[20].Time+=0;foreach(var b in good.Bars.Skip(20))b.Time+=1800;Check(cut(good,1).Contains("candles"),"grafico espacado");foreach(var b in good.Bars.Skip(20))b.Time-=1800;good.Bars[15].High=2;Check(cut(good,1).Contains("devolucao"),"alta devolvida");
   // Comparison: another engine, another version of the rules or a manual purchase never enters the sample.
   Func<string,string,string,double,bool,TradeSheet> sheet=(engine,rules,strategy,pct,refused)=>new TradeSheet{Engine=engine,Strategy=strategy,NetPct=pct,Facts=new EntryFacts{Rules=rules,Refused=refused?new List<string>{"empate"}:new List<string>()}};string now=ObservationResearch.CurrentEngine;
   var all=new List<TradeSheet>();for(int i=0;i<30;i++){all.Add(sheet(now,"E1","Momentum",5,false));all.Add(sheet(now,"E1","Momentum",-15,true));}all.Add(sheet("V7.3","E1","Momentum",900,true));all.Add(sheet(now,"E0","Momentum",900,true));all.Add(sheet(now,"E1",null,900,true));
   var x=RuleResult.Of(all).First(q=>q.Rule.Key=="empate");Check(x.Enough&&x.Kept.Length==30&&x.Cut.Length==30&&RuleResult.Mean(x.Kept)==5&&RuleResult.Mean(x.Cut)==-15,"comparacao so com a mesma versao");Check(RuleReading(RuleResult.Of(all.Take(20)).First()).StartsWith("Amostra insuficiente")&&RuleRows(all).Count==7,"amostra pequena nao conclui");
   // Shadow only: a purchase that every rule would refuse is made exactly as before.
   using(var f=Open(NewFolder())){f.strategyMode.SelectedItem=W;var t=Ready522(1);t.BuyTax=t.SellTax=4.9;t.Liquidity=11000;t.HolderVerified.Seen=DateTime.UtcNow;t.ConfirmedPrice.PrimaryLiq=t.ConfirmedPrice.SecondaryLiq=11000;f.TrackQuotes(new[]{t});f.Merge(t);string why="?";f.InBook(W,()=>why=f.Reject(t));f.InBook(W,()=>f.BuyCore(t,5,"teste",null,"Momentum"));var p=f.books[W].Positions.Single();Check(p.Facts.Refused.Contains("empate")&&p.Facts.Costs.BreakEven>12&&(why==null||!ShadowRule.All.Any(q=>why.Contains(q.Name))),"criterio recusaria, e a compra aconteceu: "+why);f.closing=true;}
  }

  static void Sheets522(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();string id;
   using(var f=Open(data)){
    var p=f.Hold(W);id=p.PositionId;var buy=f.books[W].History.Last();Check(id!=null&&buy.PositionId==id&&p.Facts!=null&&p.Facts.Costs.BreakEven>0&&p.Facts.Rules==ShadowRule.Version,"ficha comeca na compra");
    foreach(double price in new[]{1.1,1.25,.95}){pool.Price=price;pool.Buys++;f.Pass();}Check(p.Readings>=3&&Math.Abs(p.BestGross.Value-25)<1e-6&&p.WorstNet<p.BestNet&&p.BestGrossAt.HasValue&&p.Facts.Path.Count>0,"picos e leituras");f.SaveAll();f.closing=true;}
   using(var f=Open(data)){
    var p=f.books[W].Positions.Single();Check(p.PositionId==id&&Math.Abs(p.BestGross.Value-25)<1e-6&&p.Facts.Path.Count>0,"reinicio com a posicao aberta preserva a ficha");
    pool.Price=.5;pool.Liquidity=30000;pool.Volume=2000;pool.Buys=2;pool.Sells=40;f.Pass();Check(f.books[W].Positions.Count==0&&f.sheets.Count==1,"encerrada");var s=f.sheets[0];
    Check(s.Id==id&&s.Net==f.LastSale(W).OutcomePnl&&Close(s.Proceeds-s.Amount,s.Net.Value)&&Math.Abs(s.BestGross.Value-25)<1e-6&&s.ExitLiquidity==30000&&s.LowLiquidity==30000&&s.SellReason.Contains("Stop loss")&&!s.Complete&&s.Wallet==W,"dados da ficha");
    Check(Math.Abs(s.Net.Value+s.ExitCosts.Total()-(s.LastQty*.5-s.Amount))<1e-6&&Math.Abs(s.EntryCosts.Total()+s.EntryCosts.Net-s.Amount)<1e-6,"custos da ficha fecham com o resultado");
    var causes=TradeCauses.Of(s).ToDictionary(x=>x.Key,x=>x.Nature);Check(causes["liquidez"]==Basis.Fact&&causes["momentum"]==Basis.Hypothesis&&causes["saida"]==Basis.Missing&&causes["atraso"]==Basis.NoSign,"fatos, hipoteses e indisponiveis separados");
    Check(f.SheetsOf(W).Count==1&&!f.SheetsOf(W)[0].Rebuilt,"uma ficha por posicao");f.closing=true;}
   // The program stays closed for the first horizon and comes back for the second.
   using(var f=Open(data)){
    var s=f.sheets.Single();Check(!s.Complete&&s.Id==id,"reinicio aguardando cotacoes posteriores");s.Closed=s.Closed.AddMinutes(-16);pool.Price=1.5;pool.Liquidity=50000;pool.Buys=30;pool.Sells=5;Check(f.SheetIds(DateTime.UtcNow).Contains(CA),"pede a cotacao do contrato");Wait(f.FollowObservations());
    Check(s.After["5"].Quality=="Sem cotação na janela"&&!s.After["5"].Change.HasValue,"janela perdida fica sem dado");Check(Math.Abs(s.After["15"].Change.Value-200)<1e-6&&s.After["15"].Held>0,"15 min depois");Check(TradeCauses.Of(s).Single(x=>x.Key=="saida").Nature==Basis.Hypothesis,"alta posterior e hipotese, nao prova");
    double kept=(PaperMath.Sell(s.LastQty*1.5,s.Gas,s.Fee,s.Slip,s.SellTax,50000,false)/s.Amount-1)*100;Check(Close(kept,s.After["15"].Held.Value),"resultado se mantida usa os custos do motor");
    net.Down.Add("dexscreener");PublicApi.ResetLimits();s.Closed=s.Closed.AddMinutes(-15);Wait(f.FollowObservations());Check(!s.After.ContainsKey("30")&&!s.Complete,"fonte fora: continua tentando dentro da janela");net.Down.Clear();PublicApi.ResetLimits();
    pool.Liquidity=0;Wait(f.FollowObservations());Check(s.After["30"].Quality=="Sem liquidez na fonte"&&!s.After["30"].Change.HasValue,"pool sem liquidez nao vira preco");s.Closed=s.Closed.AddMinutes(-60);Wait(f.FollowObservations());Check(s.Complete&&s.After.Count==4,"concluida");f.closing=true;}
   using(var f=Open(data)){Check(f.sheets.Count==1&&f.sheets[0].Complete&&f.sheets[0].After.Count==4&&f.js.Deserialize<List<TradeSheet>>(File.ReadAllText(f.OpenSheetsPath())).Count==0,"ficha concluida lida do arquivo");
    f.portfolioView.SelectedItem=W;f.Go("Portfólio",5);Check(f.sheetList.RowCount==1&&f.sheetDetail.RowCount>20,"tela das fichas");string csv=Path.Combine(data,"f.csv");f.WriteSheets(csv);Check(CsvFile.Rows(new StringReader(File.ReadAllText(csv))).Select(r=>r.Length).Distinct().Count()==1,"csv alinhado");f.WriteRules(csv);f.closing=true;}
   Directory.Delete(data,true);net.Pools.Clear();
  }

  static void SheetFaults522(FakeNet net){
   net.ResetChain();net.Pools.Clear();string data=NewFolder();var t=Safe(Quote(PoolA,.5));
   Action<MainForm> trade=f=>{var p=f.Hold(W);t=Safe(Quote(PoolA,.5));f.TrackQuotes(new[]{t});f.InBook(W,()=>f.SellCore(p,t,1,"stop",true));f.books[W].History.Clear();f.books[W].Cash=300;f.books[W].Positions.Clear();};
   using(var f=Open(data)){for(int i=0;i<3;i++){trade(f);f.sheets.Last().Complete=true;f.ArchiveSheet(f.sheets.Last());}f.SaveOpenSheets();f.closing=true;}
   string file=Directory.GetFiles(data,"fichas-v522.ndjson").Single();File.AppendAllText(file,"\n{\"Id\":\"meia lin");
   using(var f=Open(data)){Check(f.sheets.Count==3&&!f.sheetsFault&&!f.storageFault,"linha cortada por queda de energia e ignorada");trade(f);f.sheets.Last().Complete=true;f.ArchiveSheet(f.sheets.Last());f.closing=true;}
   using(var f=Open(data)){Check(f.sheets.Count==4,"a ficha gravada depois da linha cortada e lida");f.closing=true;}
   foreach(var x in Directory.GetFiles(data,"fichas-abertas*"))File.WriteAllText(x,"{ruim");using(var f=Open(data)){Check(f.sheetsFault&&!f.storageFault,"arquivo de fichas ilegivel nao para o agente");var p=f.Hold(W);t=Safe(Quote(PoolA,.5));f.TrackQuotes(new[]{t});f.InBook(W,()=>f.SellCore(p,t,1,"stop",true));Check(f.books[W].Positions.Count==0&&f.LastSale(W).OutcomePnl<0,"venda normal sem as fichas");
    Check(!f.SheetsOf(W).Last().Rebuilt,"a ficha existe em memoria");f.sheets.Clear();var old=f.SheetsOf(W).Last();Check(old.Rebuilt&&old.Net==f.LastSale(W).OutcomePnl&&!old.ExitLiquidity.HasValue&&TradeCauses.Of(old).Single(x=>x.Key=="liquidez").Nature==Basis.Missing,"ficha perdida e refeita so com o historico");f.closing=true;}
   // History of a build before 521: no costs, no ids.
   var buy=new Trade{Side="Compra virtual",Address=CA,Symbol="OLD",Amount=5,Time=DateTime.Now.AddHours(-1),Engine="V6.0"};var sale=new Trade{Side="Venda virtual",Address=CA,Symbol="OLD",Amount=4,Pnl=-1,OutcomePnl=-1,Time=DateTime.Now,Engine="V6.0"};var past=Rebuild(W,sale,buy);Check(past.NetPct==-20&&TradeCauses.Of(past).All(x=>x.Nature==Basis.Missing)&&SheetRows(past).Count>10&&SheetCells(past,"x").Length==SheetHeader.Split(',').Length,"operacao antiga: tudo indisponivel, nada estimado");
   // The path never grows without limit and keeps the first and the last part.
   var facts=new EntryFacts();for(int i=0;i<20000;i++)facts.Add(new PathPoint{M=i*.0833,P=i});Check(facts.Path.Count<=40&&facts.Path[0].M==0&&facts.Path.Last().M>1500,"trajetoria limitada: "+facts.Path.Count);
   // A person's own text does not go to the logs.
   var manual=new TradeSheet{Id="1",Address=CA,BuyReason="texto pessoal"};Check(!SheetCells(manual,"x").Any(x=>Convert.ToString(x).Contains("texto pessoal")),"tese manual fora do diagnostico");Directory.Delete(data,true);
  }
 }
}
