using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // The two operations of the 9 hour validation of build 521, kept as permanent cases. Only the public market fields that the engine used are here;
 // contracts, pools and names are fictitious. What build 521 did is written as text, because its engine is not in this program.
 public partial class MainForm {
  static Dictionary<string,Action> Operacoes521(FakeNet net){return new Dictionary<string,Action>{{"524 operacao GMC entrada",()=>GmcEntry(net)},{"524 operacao GMC saida",()=>GmcExit(net)},{"524 operacao quantico entrada",()=>DogEntry(net)},{"524 operacao quantico saida",()=>DogExit(net)},{"524 operacao POPCZ entrada",()=>PopEntry(net)},{"524 operacao POPCZ saida",()=>PopExit(net)}};}
  sealed class Entry521 {
   public readonly MainForm F;readonly DateTime zero;readonly double? score;readonly double growth,ratio,age;public string Lost;
   public Entry521(MainForm f,double seconds,double? narrative,double volumeGrowth,double volumeRatio,double minutes){F=f;zero=DateTime.UtcNow.AddSeconds(-seconds);score=narrative;growth=volumeGrowth;ratio=volumeRatio;age=minutes;f.strategyMode.SelectedItem=W;f.autoPaper.Checked=true;}
   Token Row(double at,string route,double price,double liquidity,double volume,int buys,int sells,double change){
    var t=Safe(Quote(PoolA,price));t.Liquidity=liquidity;t.Volume=volume;t.Buys=buys;t.Sells=sells;t.Change=change;t.MC=price*1e9;t.Age=age;t.Seen=t.FirstSeen=zero.AddSeconds(at);t.Asked=t.Seen.AddMilliseconds(-300);t.Route=route;t.Photo=Photo.Unjudged;t.Dev=0;return t;}
   void Proofs(Token t){var now=DateTime.UtcNow;t.NarrativeScore=score;t.VolumeGrowth=growth;t.VolumeRatio=ratio;t.Structure="Alta HH/HL";t.CandleCount=36;t.Uniformity=.5;t.ChartPair=t.Pair;t.ChartSeen=t.ChainSeen=now;t.RecentRecipients=35;t.TransferEvents=88;t.CreatorRecipients=0;t.CreatorOverlap=0;t.PeakBlockRecipients=3;t.PeakBlockShare=8.6;t.MultiRecipientTx=0;t.RepeatedRecipientShare=0;
    t.ConfirmedPrice=new PriceProof{Address=t.Address,Pair=t.Pair,Dex=t.Dex,State="Preco corroborado (bruto)",Seen=now,PrimarySeen=t.Seen,Primary=t.Price,Secondary=t.Price,PrimaryLiq=t.Liquidity,SecondaryLiq=t.Liquidity};}
   // The quote of the previous cycle. Without it nothing is known about the age of the next one.
   public void Before(double at,double price,double liquidity,double volume,int buys,int sells,double change){var t=Row(at,"scanner",price,liquidity,volume,buys,sells,change);F.TrackQuotes(new[]{t},"Scanner");F.Merge(t);}
   public void Scanner(double at,double price,double liquidity,double volume,int buys,int sells,double change){
    var t=Row(at,"scanner",price,liquidity,volume,buys,sells,change);Proofs(t);F.TrackQuotes(new[]{t},"Scanner");F.Merge(t);var held=F.tokens[CA];var seen=held.Seen;held.Seen=DateTime.UtcNow;Proofs(held);F.InBook(W,()=>F.RunEntries(W));held.Seen=seen;foreach(var w in F.watches.Values){w.Time=zero.AddSeconds(at+.8);w.QuoteSeen=t.Seen;}}
   // The same steps of the monitor, with the times of the case instead of the clock.
   public Photo Monitor(double at,double price,double liquidity,double volume,int buys,int sells,double change){
    var t=Row(at,"monitor",price,liquidity,volume,buys,sells,change);F.TrackQuotes(new[]{t},"Monitor");F.Merge(t);var exact=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);if(!QuoteLedger.Refused(t))exact[ObservationResearch.Key(t)]=t;
    // The case lasts longer than a quote is accepted for, so the quote is decided on with the age it had then.
    var seen=t.Seen;if((DateTime.UtcNow-seen).TotalSeconds>11)t.Seen=DateTime.UtcNow;
    F.InBook(W,()=>{PendingPaper w;if(F.pending!=null)F.ProcessPending(W,exact);else if(F.watches.TryGetValue(W,out w)){F.ProcessWatch(W,w,exact);if(F.pending!=null){F.pending.Time=seen;F.pending.QuoteSeen=seen;}}});t.Seen=seen;
    var lost=F.books[W].Observations.LastOrDefault(o=>o.Kind=="Ordem perdida");Lost=lost==null?null:lost.Reason;return t.Photo;}
   public bool Queued{get{return F.queues.ContainsKey(W);}}public int Bought{get{return F.books[W].History.Count;}}
  }
  // Build 521 queued at 9.9 s and bought at 14.9 s, with the same content in the watch, in the order and in the fill.
  static void GmcEntry(FakeNet net){using(var f=Open(NewFolder())){
   var x=new Entry521(f,26,null,14,1.2,1100);x.Before(-29.6,.001131,88816.85,5999.39,49,32,3.38);x.Scanner(0,.001098,87499.27,6967.63,55,33,.33);Check(f.watches.Count==1&&f.watches[W].Strategy=="Momentum"&&f.watches[W].EntryProfile=="Moderado","observada como Momentum, perfil Moderado");
   foreach(double at in new[]{5.0,9.9,14.9}){Check(x.Monitor(at,.001096,87456.24,6946.11,53,33,.23)==Photo.Unsure&&!x.Queued,"foto que pode ser mais antiga que a do scanner nao confirma, "+at+" s");}
   Check(x.Monitor(19.9,.001096,87456.24,6946.11,53,33,.23)==Photo.New&&x.Queued&&x.Bought==0,"depois de 15 s sem outra leitura ela passa a valer e a ordem entra na fila");
   Check(x.Monitor(25.1,.001121,88475.89,5731.64,51,31,-4.97)==Photo.New&&!x.Queued&&x.Bought==0&&x.Lost.Contains("Momentum nao confirmado"),"a cotacao seguinte mostra queda em 5 min: nao compra. "+x.Lost);f.closing=true;}}
  // Build 521 queued at 11.4 s and bought at 16.4 s with one content, 27 purchases and 19 sales, already seen by the Shadow before the watch began.
  static void DogEntry(FakeNet net){using(var f=Open(NewFolder())){
   var x=new Entry521(f,27.5,65,52,.417,217);x.Before(-30.6,.0005194,61473.73,2512.66,25,17,5.11);x.Scanner(0,.0005005,60344.77,3127.18,28,19,1.28);Check(f.watches.Count==1&&f.watches[W].Strategy=="Narrativa"&&f.watches[W].EntryProfile=="Agressivo","observada como Narrativa, perfil Agressivo");
   foreach(double at in new[]{1.6,6.4,11.4})Check(x.Monitor(at,.0005004,60340.84,3125.21,27,19,1.27)==Photo.Unsure&&!x.Queued,"foto com menos compras que a do scanner nao confirma, "+at+" s");
   Check(x.Monitor(16.4,.0005004,60340.84,3125.21,27,19,1.27)==Photo.New&&x.Queued,"entra na fila");Check(x.Monitor(21.4,.0005004,60340.84,3125.21,27,19,1.27)==Photo.Repeated&&x.Queued&&x.Bought==0,"a mesma foto da ordem nao executa");
   Check(x.Monitor(26.6,.000493,59890.08,2289.75,19,20,-4.75)==Photo.New&&!x.Queued&&x.Bought==0&&x.Lost.Contains("Momentum nao confirmado"),"a queda aparece antes da compra: nao compra. "+x.Lost);f.closing=true;}
   // The setup came from the narrative note, which is made of volume by theme of the name. One point less, or volume not growing, and there is no setup.
   using(var f=Open(NewFolder())){var x=new Entry521(f,5,64,52,.417,217);x.Scanner(0,.0005005,60344.77,3127.18,28,19,1.28);Check(f.watches.Count==0,"nota 64: sem setup, sem observacao");f.closing=true;}}
  // The purchase of the case, at its price, with the default costs. From here the exits are the ones of this program.
  static MainForm Bought521(FakePool pool,string strategy,double buyTax=1){var f=Open(NewFolder());f.book=f.books[W];var t=Safe(PublicApi.FetchQuoteBatch(new[]{CA}).Rows.Single());t.BuyTax=buyTax;f.tokens[CA]=t;f.TrackQuotes(new[]{t});Check(f.InBuy521(t,strategy),"compra forcada no preco historico");return f;}
  bool InBuy521(Token t,string strategy){bool ok=false;InBook(W,()=>ok=BuyCore(t,5,"caso historico",null,strategy));return ok;}
  static void Set521(FakePool p,double price,double liquidity,double volume,int buys,int sells){p.Price=price;p.Liquidity=liquidity;p.Volume=volume;p.Buys=buys;p.Sells=sells;Tick522();}
  static void GmcExit(FakeNet net){
   net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);Set521(pool,.001096,87456.24,6946.11,53,33);
   using(var f=Bought521(pool,"Momentum")){Func<double> total=()=>f.books[W].History.Sum(h=>h.Pnl??0);
    Set521(pool,.001321,96139.37,6089.64,63,38);f.Pass();Set521(pool,.001289,95003.84,6718.06,66,41);f.Pass();Check(f.books[W].Positions.Count==1&&f.books[W].History.Count==1,"nenhum limite atingido");
    Set521(pool,.001836,114977.39,23077.62,61,50);f.Pass();Check(f.books[W].Positions.Single().Partial&&Close(total(),1.34958996787237),"metade vendida no alvo, igual ao historico: "+total());f.Pass();
    Set521(pool,.001289,95003.84,6718.06,66,41);f.Pass();f.Pass();Check(f.books[W].Positions.Count==1&&Close(total(),1.34958996787237),"a foto de 29 s antes nao vende o resto");
    Set521(pool,.00146,101213.14,39033.6,113,126);f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Trailing")&&Close(total(),1.89854436092202),"o trailing vende na primeira cotacao nova: "+total());f.closing=true;}
   // With the old photo accepted, as in build 521, the arithmetic gives the recorded result.
   Set521(pool,.001096,87456.24,6946.11,53,33);using(var f=Bought521(pool,"Momentum")){Set521(pool,.001836,114977.39,23077.62,61,50);f.Pass();Set521(pool,.001289,95003.84,6718.06,66,41);f.Pass();Check(f.books[W].Positions.Count==0&&Close(f.LastSale(W).OutcomePnl.Value,1.53442379330771),"mesmas ordens da 521, mesmo resultado: "+f.LastSale(W).OutcomePnl);f.closing=true;}
   net.Pools.Clear();}
  static void DogExit(FakeNet net){
   net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);Set521(pool,.0005004,60340.84,3125.21,27,19);
   using(var f=Bought521(pool,"Narrativa")){foreach(var x in new[]{new[]{.000493,59890.08,2289.75,19,20},new[]{.0004584,57778.01,7114.78,65,28},new[]{.0004704,58592.7,14415.33,111,53},new[]{.0004416,56778.14,6524.92,63,49},new[]{.0004382,56566.45,8861.94,71,62}}){Set521(pool,x[0],x[1],x[2],(int)x[3],(int)x[4]);f.Pass();}
    Check(f.books[W].Positions.Count==1,"perda de 19,46% ainda nao e o stop de 20%");Set521(pool,.0004334,56254.73,7997.8,67,64);f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss")&&Close(f.LastSale(W).OutcomePnl.Value,-1.01782458350534),"a primeira cotacao abaixo do limite vende, com o resultado registrado: "+f.LastSale(W).OutcomePnl);f.closing=true;}
   // The price that stopped build 521 came from the scanner while the monitor repeated another one. Which is newer is not known, so it waits.
   var ledger=new QuoteLedger();var zero=DateTime.UtcNow.AddMinutes(-2);Func<double,string,double,double,Token> see=(at,route,price,volume)=>{var t=Quote(PoolA,price);t.Volume=volume;t.Seen=t.FirstSeen=zero.AddSeconds(at);t.Asked=t.Seen.AddMilliseconds(-300);t.Route=route;ledger.See(t);return t;};
   see(0,"scanner",.0004461,7766);see(2.3,"monitor",.0004416,6524.92);see(12.3,"monitor",.0004416,6524.92);Check(see(17.4,"monitor",.0004382,8861.94).Photo==Photo.New,"monitor");Check(see(22.3,"monitor",.0004382,8861.94).Photo==Photo.Repeated,"repete");
   Check(see(29.6,"scanner",.0004334,7997.8).Photo==Photo.Unsure,"ordem incerta: espera");Check(see(59.8,"scanner",.0004325,8070.63).Photo==Photo.New,"e a leitura seguinte decide, 30 s depois");net.Pools.Clear();}
  // Build 521 queued at 29.8 s and bought at 34.7 s with one content. Here the purchase waits for the next one, 30 s later, inside the 45 s of the queue.
  static void PopEntry(FakeNet net){using(var f=Open(NewFolder())){
   var x=new Entry521(f,61,null,33.8,1.3565,293);x.Before(-29.1,.0001176,28134.64,3356.64,24,17,22.13);x.Scanner(0,.00011,27208.67,3637.58,25,19,17.61);Check(f.watches.Count==1&&f.watches[W].Strategy=="Momentum"&&f.watches[W].EntryProfile=="Agressivo","observada como Momentum, perfil Agressivo");
   foreach(double at in new[]{4.8,9.7,14.7,19.7,24.7})Check(x.Monitor(at,.00011,27208.67,3637.58,25,19,17.61)==Photo.Repeated&&!x.Queued,"a foto do scanner nao confirma a si mesma, "+at+" s");
   Check(x.Monitor(29.8,.0001088,27062.35,3710.74,25,21,16.35)==Photo.New&&x.Queued,"foto nova: entra na fila");
   foreach(double at in new[]{34.7,39.7,44.7,49.7,54.7})Check(x.Monitor(at,.0001088,27062.35,3710.74,25,21,16.35)==Photo.Repeated&&x.Queued&&x.Bought==0,"a foto da fila nao executa a ordem, "+at+" s");
   Check(x.Monitor(60.3,.0001078,26934.33,3770.01,25,21,15.28)==Photo.New&&!x.Queued&&x.Bought==1&&Close(f.books[W].Positions.Single().EntryPrice.Value,.0001078),"a cotacao seguinte executa, no preco dela");f.closing=true;}}
  static void PopExit(FakeNet net){
   net.Pools.Clear();net.BuyTax="0";var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   var path=new[]{new[]{.0001043,26494.07,1965.89,28,17},new[]{.0001513,31995.24,10924.35,0,0},new[]{.0001694,33877.68,18700.82,0,0},new[]{.0001882,35751.14,15991.81,0,0},new[]{.0001619,33184.23,13219.61,0,0},new[]{.0001997,36885.13,10542.07,0,0},new[]{.0001745,34488.46,7951.06,0,0},new[]{.0001679,33848.89,8773.45,0,0}};
   // The historical purchase, and the one that this program would make. The better price reaches the 30% target one step earlier, and the total is lower.
   foreach(bool own in new[]{false,true}){
    if(own)Set521(pool,.0001078,26934.33,3770.01,25,21);else Set521(pool,.0001088,27062.35,3710.74,25,21);int buys=100;
    using(var f=Bought521(pool,"Momentum",0)){for(int i=0;i<path.Length;i++){var p=path[i];Set521(pool,p[0],p[1],p[2],buys++,60);f.Pass();int sales=f.books[W].History.Count(h=>h.Side=="Venda virtual"),expected=i==path.Length-1?2:i>=(own?1:2)?1:0;Check(sales==expected,(own?"entrada da 524":"entrada historica")+", passo "+i+": "+sales+" vendas");}
     Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Trailing")&&Close(f.LastSale(W).OutcomePnl.Value,own?1.85757324041955:2.18544729944254),"resultado: "+f.LastSale(W).OutcomePnl);f.closing=true;}}
   net.BuyTax="0.01";net.Pools.Clear();}
 }
}
