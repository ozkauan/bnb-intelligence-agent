using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // Round P2, item 2.3: the exits of BNB with everything as build 529 brings it, and the protection of the clock, which is off. Every number, address and price is invented.
 public partial class MainForm {
  static partial void ExitsP2(Dictionary<string,Action> to,FakeNet net){
   to.Add("p2 saidas bnb relogio",()=>LaneProgram(net,ExitClock));to.Add("p2 saidas bnb memoria",ExitLedger);to.Add("p2 saidas bnb fonte",()=>LaneProgram(net,ExitSource));to.Add("p2 saidas bnb parcial",()=>LaneProgram(net,ExitPartial));to.Add("p2 saidas redes tempos",ExitTimes);to.Add("p2 ciclo limite do contrato",ContractMost);to.Add("p2 ciclo nos degradados",NodesDown);
  }
  // A quote that arrived when the clock of the computer was ten minutes ahead of the one of now.
  static void Ahead(MainForm f,double price,TimeSpan jump){
   var t=Safe(Quote(PoolA,price));var was=f.trackedQuotes[ObservationResearch.Key(t)];t.Route=was.Route;t.Seen=DateTime.UtcNow+jump;t.Asked=t.Seen.AddSeconds(-1);t.SecuritySeen=t.Seen;f.TrackQuotes(new[]{t});f.Merge(t);f.clockMark=DateTime.UtcNow+jump;f.clockRun.Restart();
  }
  static void ExitClock(FakeNet net,MainForm f,FakePool pool){
   var jump=TimeSpan.FromMinutes(10);f.Pass();f.Pass();Check(f.ClockBacks==0,"com o relogio certo nada e notado");
   Ahead(f,1.01,jump);pool.Price=.5;pool.Sells++;f.Pass();f.Pass();Check(f.ClockBacks==1&&!Sold(f),"CONFIRMADO na configuracao da 529: a cotacao nova espera a hora antiga");Check(QLog("relogio_motor").Contains("as saídas podem esperar"),"o recuo fica registrado mesmo com a protecao desligada");Check(QLog("motor_experimental")=="","e nada do motor muda");
   string key=f.ReplayKey();EngineLab.Use(new[]{EngineLab.Clock});Check(f.ReplayKey()!=key,"ligada, as amostras sao de outra coorte");f.clockMark=DateTime.UtcNow+jump;f.clockRun.Restart();
   f.Pass();Check(f.ClockBacks==2&&Sold(f),"ligada, a mesma queda e vendida na primeira passada");var s=f.LastSale(W);Check(s.Amount<3&&s.Amount>2,"pelo preco novo, nunca pelo guardado: "+s.Amount);Check(BookIssue(f.books[W],300)==null,"a carteira concilia");Check(f.Fresh(f.tokens[CA]),"a cotacao guardada volta a ter idade");
   // The pause of a provider lasts the seconds that it asked.
   var now=DateTime.UtcNow;Limited429(net,"300",()=>NoAnswer(()=>PublicApi.Lookup(CA)));Check(PublicApi.DexPaused(now.AddSeconds(290)),"pausa de 300 s");PublicApi.LimitsBack(TimeSpan.FromSeconds(200));Check(PublicApi.DexPaused(now.AddSeconds(90))&&!PublicApi.DexPaused(now.AddSeconds(110)),"com o relogio 200 s atras, faltam os mesmos 300 s");
   // Going forward, or back by less than one pass, is not a jump.
   f.clockMark=DateTime.UtcNow.AddHours(-3);f.clockRun.Restart();f.ClockTick();f.clockMark=DateTime.UtcNow.AddSeconds(4);f.clockRun.Restart();f.ClockTick();Check(f.ClockBacks==2,"adiantar ou corrigir poucos segundos nao mexe em nada");
  }
  // The same answers judged by a clock that never changes and by one that goes back in the middle: every judgement has to be the same.
  static void ExitLedger(){
   var r=new Random(27);int differ=0,plain=0,all=0;var zero=new DateTime(2027,1,1,12,0,0,DateTimeKind.Utc);
   for(int n=0;n<300;n++){
    var right=new QuoteLedger();var moved=new QuoteLedger();var bare=new QuoteLedger();var back=TimeSpan.FromSeconds(20+r.Next(7200));int at=5+r.Next(30);double t=0;var prices=new double[4];for(int i=0;i<4;i++)prices[i]=1;TimeSpan less=TimeSpan.Zero;
    for(int i=0;i<60;i++){
     t+=r.Next(4)==0?r.Next(60):5;if(i==at){less=back;moved.Back(back);}int route=r.Next(3);if(r.Next(3)==0)prices[route]=1+r.Next(6)*.1;
     Func<TimeSpan,Token> quote=d=>new Token{Address=CA,Pair=PoolA,Dex=Dex,Price=prices[route],Liquidity=50000,Volume=100,Buys=5,Sells=5,Route="r"+route,Seen=zero.AddSeconds(t)-d,Asked=zero.AddSeconds(t-.4)-d};
     var a=right.See(quote(TimeSpan.Zero));if(moved.See(quote(less))!=a)differ++;if(bare.See(quote(less))!=a)plain++;all++;
    }
   }
   Check(differ==0,"300 sequencias com o relogio voltando: "+differ+" julgamentos diferentes em "+all);Check(plain>0,"sem a correcao ha diferencas: "+plain);
  }
  // The source repeats the same content for about 30 s. What is decided is the first content that shows the violation, in the pass in which it arrives.
  static void ExitSource(FakeNet net,MainForm f,FakePool pool){
   Action<double,int> fall=(price,passes)=>{pool.Price=price;pool.Sells++;for(int i=0;i<passes;i++)f.Pass();};
   fall(.99,3);Check(!Sold(f)&&f.books[W].Positions.Count==1,"repetir o mesmo preco nao vende");var key=ObservationResearch.Key(CA,PoolA,Dex);var q=f.trackedQuotes[key];Check(q.Photo==Photo.Repeated&&!q.Frozen&&f.Fresh(q),"repetida pela fonte, mas confirmada agora");
   fall(.97,3);Check(!Sold(f),"a queda que ainda nao chega ao stop nao vende");int hits=DexHits(net);var at=DateTime.UtcNow;fall(.6,1);Check(Sold(f)&&DexHits(net)-hits<=2,"a primeira passada que ve a violacao vende");
   var s=f.LastSale(W);Check(s.Time.ToUniversalTime()>=at.AddMilliseconds(-20)&&(s.Time.ToUniversalTime()-at).TotalSeconds<5,"a venda e da mesma passada");Check(s.Pnl<-1,"o prejuizo maior que o stop vem do preco que a fonte mostrou, sem ser suavizado: "+s.Pnl);
   // A source that stopped answers the same thing for more than 330 s although there are trades: that is not a confirmation.
   pool.Price=1;pool.Sells++;f.Hold(W);f.Pass();var p=f.books[W].Positions.Single();var t=f.PositionQuote(p);Check(Timely(t,15),"preco atual");var stuck=t.Copy();stuck.Seen=DateTime.UtcNow;stuck.FirstSeen=stuck.Seen.AddSeconds(-331);Check(stuck.Frozen&&!f.Fresh(stuck),"fonte parada nao e preco atual");
   stuck.Price=.1;stuck.Volume=0;stuck.Buys=stuck.Sells=0;Check(!stuck.Frozen,"sem negocios, o mesmo preco pode durar");lock(net.Down)net.Down.Add("dexscreener");pool.Price=.1;f.Pass();Check(f.books[W].Positions.Count==1,"fonte fora: nenhuma venda e nenhum preco inventado");lock(net.Down)net.Down.Clear();f.Pass();Check(Sold(f)&&f.books[W].Positions.Count==0,"ela volta e a passada seguinte vende");
  }
  // Half sold at the target and the rest at the deadline: one operation, each dollar once.
  static void ExitPartial(FakeNet net,MainForm f,FakePool pool){
   var b=f.books[W];var p=b.Positions.Single();double start=b.Cash+p.Cost;f.dynamicExit.Checked=true;pool.Price=1.9;pool.Buys++;f.Pass();Check(b.Positions.Count==1&&p.Partial&&p.Proceeds>0,"alvo: metade vendida");var part=f.LastSale(W);Check(!part.OutcomePnl.HasValue&&part.Pnl.HasValue,"a parcial nao encerra a operacao");double one=part.Amount;
   Check(Near(b.Cash,start-p.InitialCost+one),"o caixa recebe a parcial uma vez");f.Pass();Check(b.History.Count(x=>x.Side==Ledger.Sale)==1,"a parcial nao se repete");p.Created=DateTime.UtcNow.AddMinutes(-p.MaxMinutes-1);f.Pass();
   var end=f.LastSale(W);Check(b.Positions.Count==0&&end.OutcomePnl.HasValue&&!ReferenceEquals(end,part),"prazo: o resto vendido: "+end.Thesis);Check(end.Thesis.ToLowerInvariant().Contains("prazo")||end.Thesis.ToLowerInvariant().Contains("tempo"),"pelo prazo: "+end.Thesis);
   Check(Near(end.OutcomePnl.Value,one+end.Amount-p.InitialCost),"resultado = parcial + final - custo: "+end.OutcomePnl);Check(Near(part.Pnl.Value+end.Pnl.Value,end.OutcomePnl.Value),"os dois pedacos somam o resultado, sem contar a parcial duas vezes");Check(Near(b.Cash,start+end.OutcomePnl.Value)&&BookIssue(b,300)==null,"o caixa concilia");
   var stats=BookStats.Of(Ledger.Build(b),Period.All);Check(stats.Closed==1&&Near(stats.NetClosed,end.OutcomePnl.Value)&&Near(stats.Realized,end.OutcomePnl.Value),"os relatorios contam uma operacao e o mesmo resultado");
  }
  // The new networks keep the moments of each exit apart, and a fall that the source showed late is not called a slow decision.
  static void ExitTimes(){foreach(var c in StudiesP2.Networks)Desk2((d,facts)=>{
   DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(d,"registros"));var w=new DeskWorld(c,d,facts);var h=w.Buy().Held.Single();w.At(.99);w.At(.985,5);
   // The same reading again for 20 s: nobody saw the price, and nothing is decided with it.
   for(int i=0;i<4;i++){w.Pass(5);w.Desk.ExitStep();}Check(w.Desk.View().Held.Length==1,"leitura repetida nao decide");w.At(.55,10);Check(w.Desk.View().Held.Length==0,"a primeira leitura da violacao vende");
   var rows=CsvFile.Rows(new StringReader(QLog("redes_saidas_tempos").TrimStart('\uFEFF'))).ToArray();Check(rows.Length==2,c+": uma linha por venda: "+rows.Length);Func<string,string> of=k=>{int i=Array.FindIndex(rows[0],x=>x.TrimStart('\uFEFF')==k);Check(i>=0,"coluna "+k);return rows[1][i];};Func<string,double> num=k=>double.Parse(of(k),CultureInfo.InvariantCulture);
   Check(of("rede")==c&&of("posicao")==h.Position.Id&&of("motivo").Contains("Stop"),"quem e por que");Near(num("sem_ver_o_preco_s"),30,"30 s sem preco novo ficam com a fonte");Near(num("idade_da_informacao_s"),0,"a informacao era do momento");Near(num("decisao_ate_venda_s"),0,"e a venda saiu na mesma passada");
   Check(num("resultado_anterior_pct")>-15&&num("resultado_violacao_pct")<-40,"antes ainda nao era o stop, e depois ja era: "+of("resultado_anterior_pct")+" e "+of("resultado_violacao_pct"));DiagnosticsLog.Close();
  });}
  // The nodes of one network stop: nothing is bought there, also what was already being confirmed, and what is held goes on being sold.
  static void NodesDown(){foreach(var c in StudiesP2.Networks)Desk2((d,facts)=>{
   var w=new DeskWorld(c,Path.Combine(d,"a"),facts);w.Scan.Degraded=true;var v=w.Buy();Check(v.Held.Length==0&&v.Block!=null&&v.Block.Contains("nós"),c+": degradada nao compra, e diz por que: "+v.Block);w.Scan.Degraded=false;Check(w.Buy().Held.Length==1,"os nos voltam e a rede compra");
   w.Scan.Degraded=true;w.Buy();Check(w.At(.5).Held.Length==0&&w.Desk.View().Sales.Length==1,"a posicao sai mesmo com os nos parados");
   var x=new DeskWorld(c,Path.Combine(d,"b"),facts);int i=0;for(;i<7&&x.Desk.View().Watching.Length==0;i++){x.Now(x.Token);x.Desk.EntryStep(true);x.Pass(10);}Check(x.Desk.View().Watching.Length==1,"em confirmacao");x.Scan.Degraded=true;for(i=0;i<7;i++){x.Now(x.Token);x.Desk.EntryStep(true);x.Pass(10);}Check(x.Desk.View().Held.Length==0,"a confirmacao nao passa por cima do bloqueio");
  });}
  // A limit of one transaction or of one wallet, read in the contract, smaller than what the entry buys.
  static void ContractMost(){foreach(var c in StudiesP2.Networks)Desk2((d,facts)=>{
   Func<string,double?,int> held=(name,most)=>{var w=new DeskWorld(c,Path.Combine(d,name),facts);w.Safe.Most=most;return w.Buy().Held.Length;};
   Check(held("menor",10)==0,c+": acima do limite nao compra");var r=facts.OfType<TradeRefusal>().Last(x=>x.Reasons.Any(y=>y.Text.Contains("limite do contrato")));Check(r.Reasons.Any(y=>y.Kind==RefusalKind.Safety),"e a recusa e de seguranca");
   Check(held("ilegivel",double.NaN)==0,"limite ilegivel nao e folga");Check(held("maior",1e12)==1,"limite maior que a compra nao impede");Check(held("nenhum",null)==1,"sem limite, compra");
  });}
 }
}
