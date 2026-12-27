// Correcoes da revisao independente dos PRs 9 a 14 que pertencem a build 522.
// Cada grupo reproduz um cenario do relatorio e falha no commit 0f2576a. So dados ficticios.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Revisao522(FakeNet net){return new Dictionary<string,Action>{{"522 revisao acompanhamento",()=>FollowRefused522(net)},{"522 revisao coleta do scanner",()=>Usable522(net)},{"522 revisao volta da quarentena",()=>Return522(net)},{"522 revisao divergencia do criador",()=>Split522(net)},{"522 revisao imposto no replay",Taxes522}};}

  // The Windows clock moves in steps of about 15 ms. Two answers of the local server inside one step have no provable order, which never happens with real requests.
  static void Tick522(){System.Threading.Thread.Sleep(40);}
  ShadowStudy Study522(){var t=Safe(Quote(PoolA,1));TryShadow(W,t,"Momentum nao confirmado");return shadows.Last();}
  void Follow522(){foreach(var a in shadows)a.LastAttempt=a.RetryAt=DateTime.MinValue;followAttempts.Clear();Wait(FollowObservations());}
  // Point 1: A, then B, then A again. The second A was already replaced, so it measures nothing.
  static void FollowRefused522(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();DiagnosticsLog.Init(Path.Combine(data,"registros"));var main=PublicApi.Route;
   // The answer of the batch and the direct question for the same pair, which is the fallback.
   var empty=new FakeNet();var none=PublicApi.Route;PublicApi.Route=main;try{foreach(bool direct in new[]{false,true})using(var f=Open(NewFolder())){
    PublicApi.Route=u=>direct&&u.AbsolutePath.StartsWith("/tokens/v1")?none(u):main(u);string how=direct?"par exato: ":"lote: ";
    try{
     pool.Price=1;pool.Buys=50;pool.Liquidity=50000;var a=f.Study522();a.Started=a.Started.AddMinutes(-3);a.LastQuote=a.Started;
     var o=new Observation{Address=CA,Symbol="TST",Pair=PoolA,Dex=Dex,Source="DEX Screener (publico)",Engine=ObservationResearch.CurrentEngine,Kind="Observacao",Reason="teste",Price=1,Liquidity=50000,Volume=1,Time=DateTime.UtcNow.AddMinutes(-28),QuoteSeen=DateTime.UtcNow.AddMinutes(-31)};f.books[W].Observations.Add(o);
     var s=new TradeSheet{Id="ficha",Wallet=W,Address=CA,Pair=PoolA,Dex=Dex,Symbol="TST",Engine=ObservationResearch.CurrentEngine,Amount=5,ExitPrice=1,Opened=DateTime.UtcNow.AddMinutes(-13),Closed=DateTime.UtcNow.AddMinutes(-3)};f.sheets.Add(s);
     f.Follow522();pool.Price=1.5;pool.Buys++;f.Follow522();int samples=a.Samples;Check(samples==2&&Close(a.LastRaw.Value,50),how+"duas cotacoes novas medidas: "+samples);
     a.Started=a.Started.AddMinutes(-2.2);o.Time=o.Time.AddMinutes(-2.2);s.Closed=s.Closed.AddMinutes(-2.2);string before=State(f);
     pool.Price=1;pool.Buys=50;f.Follow522();
     Check(a.Samples==samples&&!a.Quality.ContainsKey("5")&&Close(a.LastRaw.Value,50),how+"cotacao ja substituida nao vira resultado do Shadow: "+a.Samples);Check(!o.Return30.HasValue&&!o.Miss30,how+"nem retorno de 30 min");Check(!s.After.ContainsKey("5"),how+"nem ficha depois da venda");Check(a.MissingStreak==0&&a.RetryAt<=DateTime.UtcNow.AddSeconds(30),how+"a recusa nao conta como par ausente nem alonga a espera");
     pool.Price=1.2;pool.Buys=60;f.Follow522();Check(a.Quality.ContainsKey("5")&&Math.Abs(a.Raw["5"].Value-20)<1e-6&&Math.Abs(o.Return30.Value-20)<1e-6&&Math.Abs(s.After["5"].Change.Value-20)<1e-6,how+"a leitura util seguinte preenche a mesma janela");
     Check(State(f)==before&&!f.trackedQuotes.ContainsKey(ObservationResearch.Key(CA,PoolA,Dex))&&!f.tokens.ContainsKey(CA),how+"nenhum efeito sobre carteira nem cotacoes do motor");f.closing=true;
    }finally{PublicApi.Route=main;}
   }}finally{empty.Dispose();PublicApi.Route=main;}
   // The engine already has a newer quote: the follow-up may not go back to the older one.
   pool.Price=1;pool.Buys=50;using(var f=Open(NewFolder())){var a=f.Study522();/* before the purchase: a token already bought gets no study */f.Hold(W);f.Pass();Tick522();pool.Price=1.5;pool.Buys++;f.Pass();Tick522();a.LastQuote=a.Started=a.Started.AddMinutes(-5.2);pool.Price=1;pool.Buys--;f.Follow522();Check(a.Samples==0&&f.PositionQuote(f.books[W].Positions.Single()).Price==1.5,"a cotacao nova conhecida pelo monitor vale tambem para o estudo: "+a.Samples+" "+f.PositionQuote(f.books[W].Positions.Single()).Price);f.closing=true;}
   DiagnosticsLog.Flush();string log=string.Join("",Directory.GetFiles(data,"cotacao_integridade*.csv",SearchOption.AllDirectories).Select(ReadShared));Check(log.Contains("Acompanhamento")&&log.Contains("recusada"),"leitura bruta recusada fica registrada com o motivo");
   DiagnosticsLog.Close();Directory.Delete(data,true);net.Pools.Clear();
  }

  // Point 2: an answer is not a collection when the engine can use none of its quotes.
  static void Usable522(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();DiagnosticsLog.Init(Path.Combine(data,"registros"));
   Action<Action<MainForm>> with=step=>{PublicApi.ResetLimits();using(var f=Open(NewFolder())){foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.droppedSeen=DiagnosticsLog.Dropped;f.services.Collection=f.services.MonitorPass=DateTime.UtcNow;f.HealthHeartbeat("teste");Check(f.stability.Current!=null,"validacao em andamento");step(f);f.closing=true;}};
   with(f=>{
    Wait(f.Scan());Tick522();Wait(f.Scan());Tick522();pool.Price=1.1;pool.Buys++;Wait(f.Scan());Tick522();var last=f.services.Collection;Check((DateTime.UtcNow-last).TotalSeconds<30,"coleta util");
    pool.Price=1;pool.Buys--;f.services.Collection=last=DateTime.UtcNow.AddSeconds(-290);Wait(f.Scan());Check(f.tokens[CA].Price==1.1&&f.services.Collection==last&&f.stability.Current!=null,"so cotacoes ja substituidas: a resposta chega, mas nao renova a coleta");
    f.services.Collection=last=DateTime.UtcNow.AddSeconds(-301);f.services.MonitorPass=DateTime.UtcNow;Wait(f.Scan());f.services.MonitorPass=DateTime.UtcNow;f.watched=DateTime.MinValue;f.WatchServices();Check(f.stability.Current==null&&f.stability.Data.Stops.Last().Reason.StartsWith("scanner sem resposta",StringComparison.Ordinal),"depois de 300 s a validacao para: "+f.stability.Verdict);
    net.Pools.Add(new FakePool{CA=Other,Pair=PoolB});Wait(f.Scan());Check((DateTime.UtcNow-f.services.Collection).TotalSeconds<30,"lote misto com uma cotacao aceita renova");net.Pools.RemoveAt(1);});
   // The same content for more than five minutes, with trades reported, is frozen. A stable price whose activity moves is not.
   pool.Price=1;with(f=>{
    Wait(f.Scan());var same=f.tokens[CA].Copy();same.Seen=same.Asked=DateTime.UtcNow.AddSeconds(-340);same.Photo=Photo.Unjudged;f.ledger.See(same);var last=f.services.Collection=DateTime.UtcNow.AddSeconds(-200);Wait(f.Scan());Check(f.services.Collection==last,"cotacao congelada nao renova a coleta");
    pool.Buys++;Wait(f.Scan());Check(f.services.Collection>last,"preco igual com atividade nova continua valendo");});
   // The time is the one of the answer. Refused quotes in between do not hide the interval.
   foreach(int gap in new[]{299,300,301})with(f=>{var t0=DateTime.UtcNow.AddSeconds(-gap);f.services.Collection=t0;var old=Quote(PoolA,1);old.Seen=t0.AddSeconds(150);old.Photo=Photo.Older;f.QuotesCollected(new List<Token>{old});Check(f.services.Collection==t0,"recusada nao conta");
    var good=Quote(PoolB,1);good.Seen=t0.AddSeconds(gap);good.Photo=Photo.New;old.Seen=good.Seen.AddSeconds(5);f.QuotesCollected(new List<Token>{old,good});Check(f.services.Collection==good.Seen&&f.stability.Data.Stops.Count==(gap>300?1:0),gap+" s: "+f.stability.Verdict);});
   // Slow audit after a useful collection: the time of the answer stays.
   net.SlowAudit=2000;pool.Buys++;with(f=>{f.autoPaper.Checked=true;f.services.Collection=DateTime.UtcNow.AddSeconds(-298);Wait(f.Scan());Check(f.stability.Data.Stops.Count==0&&(f.services.CycleEnd-f.services.Collection).TotalSeconds>1.9,"auditoria lenta nao muda a hora da coleta");});net.SlowAudit=0;
   DiagnosticsLog.Close();Directory.Delete(data,true);net.Pools.Clear();
  }

  // Extra check: copies of one answer are one observation, and the chain proof has to be current.
  static void Return522(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   Action<Action<MainForm,Position>> with=step=>{PublicApi.ResetLimits();net.Reserve=null;pool.Liquidity=50000;pool.Buys=50;using(var f=Open(NewFolder())){f.Hold(W);f.Pass();pool.Liquidity=0;f.Pass();f.Elapse(31);f.Pass();var p=f.books[W].Positions.Single();Check(p.Suspicion.Quarantined.HasValue,"em quarentena");net.Reserve=9e17;pool.Liquidity=50000;pool.Buys=60;step(f,p);f.closing=true;}};
   Action<MainForm> later=f=>{foreach(var x in f.emptyPools.Values)x.Back=x.Back.AddSeconds(-12);};
   with((f,p)=>{f.Pass();later(f);f.Pass();f.Ask();f.Pass();f.Pass();Check(p.Suspicion!=null,"copias da mesma resposta sao uma observacao so");pool.Buys++;f.Pass();Check(p.Suspicion!=null,"duas observacoes ainda nao bastam");pool.Buys++;f.Pass();Check(p.Suspicion==null&&f.books[W].History.Count==1,"tres observacoes diferentes e a BNB Chain liberam");});
   with((f,p)=>{f.Pass();later(f);pool.Buys++;f.Pass();f.Ask();pool.Liquidity=null;f.Pass();pool.Liquidity=50000;pool.Buys++;f.Pass();Check(p.Suspicion!=null,"resposta sem liquidez no meio recomeca a contagem");});
   with((f,p)=>{f.Pass();later(f);pool.Buys++;f.Pass();f.Ask();net.Down.Add("dexscreener");f.Pass();net.Down.Clear();PublicApi.ResetLimits();pool.Buys++;f.Pass();Check(p.Suspicion!=null,"queda da conexao no meio recomeca a contagem");});
   with((f,p)=>{f.Pass();later(f);pool.Buys++;f.Pass();f.Ask();foreach(var x in f.emptyPools.Values){x.Back=x.Back.AddSeconds(-100);x.Proof.Seen=x.Proof.Seen.AddSeconds(-70);}pool.Buys++;f.Pass();Check(p.Suspicion!=null,"prova da BNB Chain com mais de 60 s nao libera");f.Ask();pool.Buys++;f.Pass();Check(p.Suspicion==null,"prova renovada libera");});
   // A quiet pool never changes its content. Each copy only counts with another reading of BNB Chain, made in another block after the last observation.
   with((f,p)=>{pool.Volume=0;pool.Buys=pool.Sells=0;f.Pass();for(int i=0;i<2;i++){foreach(var x in f.emptyPools.Values){x.Back=x.Back.AddSeconds(-31);x.BackKept=x.BackKept.AddSeconds(-31);x.BackLast=x.BackLast.AddSeconds(-31);}net.Block++;f.Ask();Check(p.Suspicion!=null,"pool parado: ainda faltam observacoes");f.Pass();}Check(p.Suspicion==null,"pool parado tambem sai da quarentena, mais devagar");pool.Volume=20000;pool.Sells=10;});
   net.ResetChain();net.Pools.Clear();
  }

  // Kauan's decision: the block stays when GoPlus and BNB Chain disagree. The case is measured in the Shadow.
  static void Split522(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();DiagnosticsLog.Init(Path.Combine(data,"registros"));
   Func<double,double,Token> token=(go,chain)=>{var t=Ready522(1);t.Dev=go;t.HolderVerified=null;t.CreatorRead=new CreatorRead{Address=CA,Creator=t.Creator,Block="0x10",Share=chain,Seen=DateTime.UtcNow.AddSeconds(-7)};return t;};
   foreach(var c in new[]{new[]{100.0,0},new[]{0.0,40},new[]{5.0,8},new[]{130.0,0}}){var s=CreatorSplit.Of(token(c[0],c[1]));Check(s!=null&&s.GoPlus==c[0]&&s.Chain==c[1]&&s.Block=="0x10"&&s.Creator!=null,"divergencia "+c[0]+" x "+c[1]);}
   Check(CreatorSplit.Of(token(1,2.5))==null,"ate 2 pontos nao e divergencia");var x=token(100,0);x.CreatorRead.Seen=DateTime.UtcNow.AddMinutes(-6);Check(CreatorSplit.Of(x)==null,"leitura vencida nao compara");x=token(100,0);x.CreatorRead.Creator=Other;Check(CreatorSplit.Of(x)==null,"outro endereco consultado nao compara");x=token(100,0);x.CreatorRead.Share=null;Check(CreatorSplit.Of(x)==null,"falha do RPC nao vira zero");
   using(var f=Open(NewFolder())){
    f.strategyMode.SelectedItem=W;f.autoPaper.Checked=true;x=token(100,0);string gate=PaperProfile.SecurityGate(x,45,10);var bare=token(100,0);bare.CreatorRead=null;Check(gate!=null&&gate==PaperProfile.SecurityGate(bare,45,10),"a prova na BNB Chain nao muda o bloqueio: "+gate);
    f.TrackQuotes(new[]{x});f.Merge(x);string before=State(f);f.InBook(W,()=>f.RunEntries(W));f.InBook(W,()=>f.RunEntries(W));Check(State(f)==before&&f.watches.Count==0&&f.queues.Count==0,"nenhuma ordem nem compra");
    var study=f.shadows.Single(a=>a.Experiment==CreatorSplit.Experiment);Check(study.Address==CA&&f.shadows.Count==2&&f.shadows.Any(a=>string.IsNullOrEmpty(a.Experiment)),"estudo proprio, separado do estudo comum");Check(DataTrace.Contradictions(x).Any(c=>c.Direct&&c.Text.Contains("BNB Chain")),"a tela mostra as duas leituras");
    f.closing=true;}
   // The one read of the cycle, and a source that is down.
   net.Reserve=1e18;net.Supply=1e15;net.CreatorHeld=0;foreach(bool down in new[]{false,true})using(var f=Open(NewFolder())){f.strategyMode.SelectedItem=W;f.autoPaper.Checked=true;x=token(100,0);x.CreatorRead=null;f.TrackQuotes(new[]{x});f.Merge(x);if(down)net.Down.Add("publicnode");Wait(f.AuditCandidates());net.Down.Clear();var r=f.tokens[CA].CreatorRead;Check(down?r==null:r!=null&&r.Share==0&&r.Block=="0x10",down?"RPC fora: sem leitura e sem caso":"saldo do criador lido na BNB Chain");Check(f.creatorAttempts.Count==1,"uma consulta por ciclo");f.closing=true;}
   // The exits of an open position do not depend on this reading.
   net.ResetChain();using(var f=Open(NewFolder())){f.Hold(W);var t=f.tokens[CA];t.Dev=100;t.CreatorRead=new CreatorRead{Address=CA,Creator=t.Creator,Block="0x10",Share=0,Seen=DateTime.UtcNow};Check(CreatorSplit.Of(t)!=null,"posicao aberta com divergencia");pool.Price=.5;pool.Sells++;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss"),"o monitor continua e o stop dispara");f.closing=true;}
   DiagnosticsLog.Flush();var rows=CsvFile.Rows(new StringReader(string.Join("",Directory.GetFiles(data,"divergencia_criador*.csv",SearchOption.AllDirectories).Select(ReadShared)))).ToArray();
   Check(rows.Length==2&&rows.Select(r=>r.Length).Distinct().Count()==1&&rows[1].Contains("0x10")&&rows[1].Contains(token(1,1).Creator),"um registro por leitura, com bloco, idades e endereco: "+rows.Length);
   DiagnosticsLog.Close();Directory.Delete(data,true);net.ResetChain();net.Pools.Clear();
  }

  // The live order refuses an unknown tax. The replay of an incomplete capture used zero.
  static void Taxes522(){
   var t0=DateTime.UtcNow.AddMinutes(-30);Func<Action<MarketSample>,ReplayResult> play=change=>{var path=new List<MarketFrame>();for(int i=0;i<4;i++){var y=ReplayTests.Frame(t0.AddSeconds(5*i+(i>0?5:0)),i>0,1,100000,i<2?i:i);foreach(var q in y.Rows)change(q);path.Add(y);}return ReplayEngine.Run(path,"Moderado","teste",new ReplaySettings());};
   Check(play(q=>{}).Filled==1&&play(q=>q.BuyTax=0).Filled==1,"imposto conhecido, inclusive zero, compra");foreach(var hide in new Action<MarketSample>[]{q=>q.BuyTax=null,q=>q.SellTax=null}){var r=play(hide);Check(r.Filled==0&&r.Lost==1&&r.Losses.Keys.Single().Contains("Impostos nao verificados"),"imposto ausente nao vira zero: "+string.Join(" ",r.Losses.Keys));}
  }
 }
}
