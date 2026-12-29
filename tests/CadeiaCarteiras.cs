using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace BNBIntelligence {
 // One token from its creation on, in a chain that does not exist. Every address, value and time is invented. Balances always follow from the events.
 sealed class WalletWorld:ISpareChain {
  public readonly FakeChain Chain=new FakeChain{Head=100000,LogSpan=2000};public const long Supply=1000000000,Birth=99000;
  public readonly string Token="0x"+new string('1',40),Pair="0x"+new string('a',40),Creator=A(900);
  public bool Key,Deaf;public long Keep=long.MaxValue;public int FailAt=-1,Calls;public AskIssue FailWith=AskIssue.Transient;public int SleepMs; // FailAt = only this call fails
  public readonly Dictionary<string,object> Txs=new Dictionary<string,object>();public readonly HashSet<string> Contracts=new HashSet<string>(),Unread=new HashSet<string>();public readonly Dictionary<string,long> Nonces=new Dictionary<string,long>();public readonly Dictionary<string,string> Codes=new Dictionary<string,string>();
  public readonly List<string[]> Paid=new List<string[]>();public readonly HashSet<string> Trades=new HashSet<string>();readonly HashSet<string> traded=new HashSet<string>();public readonly Dictionary<string,long> Forced=new Dictionary<string,long>();int next;
  public static string A(int n){return "0x"+n.ToString("x").PadLeft(40,'c');}
  static string Hex(double v){return "0x"+((ulong)v).ToString("x");}static string Word(double v){return "0x"+Hex(v).Substring(2).PadLeft(64,'0');}
  // One transaction: who signed it, the BNB inside it, and the transfers "from, to, amount".
  public string Tx(long block,string signer,double bnb,long nonce,params object[] moves){
   string tx="0x"+(++next).ToString("x").PadLeft(64,'e');if(signer!=null)Txs[tx]=new Dictionary<string,object>{{"from",signer},{"nonce",Hex(nonce)},{"value",Hex(Math.Round(bnb*1e9)*1e9)}};
   for(int i=0;i<moves.Length;i+=3){string from=(string)moves[i],to=(string)moves[i+1];if(from==Pair||to==Pair)Trades.Add(tx);Chain.Events.Add(new ChainLog{Address=Token,Block=block,Index=next*10+i,Tx=tx,Topics=new[]{ChainCollector.Transfer,ChainPlaces.Topic(from),ChainPlaces.Topic(to)},Data=Word(Convert.ToDouble(moves[i+2]))});}return tx;
  }
  void Swap(ChainLog of){Chain.Events.Add(new ChainLog{Address=Pair,Block=of.Block,Index=of.Index+9,Tx=of.Tx,Topics=new[]{ChainCollector.Trades[0]},Data="0x"});}
  public string Buy(long block,string who,long amount,double bnb=.1,long nonce=50){return Tx(block,who,bnb,nonce,Pair,who,amount);}
  public string Sell(long block,string who,long amount){return Tx(block,who,0,60,who,Pair,amount);}
  public void Deposit(long block,string who,long amount){Trades.Remove(Tx(block,who,1,60,who,Pair,amount));}
  public void Fund(string from,string to,double bnb=1){Paid.Add(new[]{from,to,bnb.ToString(CultureInfo.InvariantCulture)});}
  public WalletWorld Launch(long pool=800000000){Tx(Birth,Creator,0,20,ChainPlaces.Zero,Creator,Supply);Deposit(Birth+10,Creator,pool);return this;}
  public long Balance(string a,long block){long v;if(Forced.TryGetValue(a,out v))return v;string t=ChainPlaces.Topic(a);foreach(var e in Chain.Events)if(e.Address==Token&&e.Block<=block&&e.Topics[0]==ChainCollector.Transfer){long n=(long)MultiEvidence.UInt256(e.Data).Value;if(e.Topics[2]==t)v+=n;if(e.Topics[1]==t)v-=n;}return v;}
  object Answer(ChainAsk q,long block){
   string first=q.Args[0] as string;object o;long n;
   switch(q.Method){
    case "eth_call":string data=(string)((Dictionary<string,object>)q.Args[0])["data"];return data=="0x18160ddd"?Word(Supply):Word(Balance("0x"+data.Substring(34),block));
    case "eth_getCode":string code;return Unread.Contains(first)?null:Codes.TryGetValue(first,out code)?code:Contracts.Contains(first)?"0x6001":"0x";
    case "eth_getTransactionCount":return Unread.Contains(first)?null:Hex(Nonces.TryGetValue(first,out n)?n:30);
    case "eth_getTransactionByHash":return Txs.TryGetValue(first,out o)?o:null;
    case "nr_getAssetTransfers":string to=(string)((Dictionary<string,object>)q.Args[0])["toAddress"];return new Dictionary<string,object>{{"transfers",Paid.Where(p=>p[1]==to).Select((p,i)=>(object)new Dictionary<string,object>{{"from",p[0]},{"to",p[1]},{"value",Hex(double.Parse(p[2],CultureInfo.InvariantCulture)*1e18)},{"blockNum",Hex(Birth-100-i)},{"hash","0xf"+i}}).ToArray()}};
   }return null;
  }
  // The room of the access of front C for a background study: 25 questions at most, 15 come back each minute, and 60% stays for who is more urgent. The newest block costs one question and is good for three seconds.
  public double Rate,Clock,Room=25,Filled,HeadAt=-9;public int Spent,StopAfter=int.MaxValue;
  bool Broken(ChainResult r,int cost,bool head){int at=Calls++;if(Rate>0){Room=Math.Min(25,Room+(Clock-Filled)*Rate/60);Filled=Clock;bool full=true;if(head&&Clock-HeadAt>3){full=Room>=16;if(full){Room--;Spent++;HeadAt=Clock;}}if(!full||Room<Math.Min(cost,10)+15){r.Issue=AskIssue.Busy;r.Why="sem cota agora";return true;}Room-=cost;Spent+=cost;}if(SleepMs>0)Thread.Sleep(SleepMs);if(Calls>StopAfter){r.Issue=AskIssue.Busy;r.Why="sem cota agora";return true;}if(at!=FailAt)return false;r.Issue=FailWith;r.Why="falha simulada";return true;}
  public string Refusal(string study){return Chain.Refusal(study);}
  public ChainAnswer Read(ChainRequest q){var r=new ChainAnswer();if(q.Asks.Length>20){r.Issue=AskIssue.BadRequest;r.Why="perguntas demais";return r;}bool nr=q.Asks[0].Method.StartsWith("nr_",StringComparison.Ordinal),state=q.Asks[0].Method!="eth_getTransactionByHash";if(!(nr&&Rate>0)&&Broken(r,q.Asks.Length+(state?1:0),state))return r;if(!Key&&nr){r.Issue=AskIssue.Unsupported;r.Why="sem chave";return r;}Chain.Answer=Answer;return Chain.Read(q);}
  public ChainLogs Logs(LogRequest q){var r=new ChainLogs();if(Broken(r,2,true))return r;if(Deaf&&q.Address==Pair){r.Issue=AskIssue.BadRequest;r.Why="sem as trocas";return r;}if(q.Address==Pair)foreach(var e in Chain.Events.Where(e=>e.Address==Token&&Trades.Contains(e.Tx)).GroupBy(e=>e.Tx).Select(g=>g.First()).ToArray())if(traded.Add(e.Tx))Swap(e);if(q.From<Chain.Head-Keep){r.Issue=AskIssue.BadRequest;r.Why="intervalo antigo recusado";return r;}return Chain.Logs(q);}
 }

 public partial class MainForm {
  static partial void WalletTests(Dictionary<string,Action> to,FakeNet net){
   to["p0 carteiras grupos"]=WalletGroups;to["p0 carteiras origem do BNB"]=WalletFunding;to["p0 carteiras insiders"]=WalletInsiders;to["p0 carteiras snipers e vendas"]=WalletSnipers;to["p0 carteiras concentracao"]=WalletShares;to["p0 carteiras alcance do no"]=WalletReach;
   to["p0 carteiras falhas"]=WalletFailures;to["p0 carteiras cota"]=WalletQuota;to["p0 carteiras memoria"]=WalletMemoryTest;to["p0 carteiras criacoes"]=WalletLaunches;to["p0 carteiras fila"]=WalletQueueTest;to["p0 carteiras janela"]=()=>WalletWindow(net);to["p0 carteiras colapso"]=()=>WalletCollapse(net);to["p0 carteiras reinicio"]=()=>WalletRestart(net);to["p0 carteiras custo"]=WalletCost;
  }
  static string Wa(int n){return WalletWorld.A(n);}
  static ChainDossier Read(WalletWorld w,Action<ChainCandidate> also=null){
   ChainPlaces.Register();var now=w.Chain.At(w.Chain.Head);var c=new ChainCandidate{Asset=new AssetKey(w.Token,w.Pair,Dex),At=now};if(also!=null)also(c);return ChainCollector.Collect(w,c,now);
  }
  // Every reading must be valid for the board, and every indicator appears exactly once, with a value or with a reason.
  static Dictionary<string,StudyReading> Told(ChainDossier d){var rows=ChainReadings.Of(d);foreach(var r in rows){string flaw=StudyReading.Flaw(r);Check(flaw==null,"leitura valida: "+r.Key+" "+flaw);Check(r.Has||r.Value==null,"ausencia sem numero: "+r.Key);}int want=d.Follows>0?20:24;Check(rows.Count==want&&rows.Select(r=>r.Key).Distinct().Count()==want,"cada indicador aparece uma vez: "+rows.Count);return rows.ToDictionary(r=>r.Key);}
  static void Is(Dictionary<string,StudyReading> t,string key,double? want,string name){var r=t[key];Check(want.HasValue?r.Has&&Math.Abs(r.Value.Value-want.Value)<1e-6:!r.Has,name+": "+key+" = "+(r.Has?r.Value.Value.ToString("R",CultureInfo.InvariantCulture):"desconhecido, "+r.Why)+", esperado "+(want.HasValue?want.Value.ToString("R",CultureInfo.InvariantCulture):"desconhecido"));}

  static void WalletGroups(){
   long b=WalletWorld.Birth+20;
   // One transaction, three wallets, signed by one of them: a bundle.
   var w=new WalletWorld().Launch();w.Tx(b,Wa(1),1,3,w.Pair,Wa(1),20000000,w.Pair,Wa(2),20000000,w.Pair,Wa(3),20000000);w.Buy(b+1,Wa(4),5000000);var d=Read(w);var t=Told(d);
   Check(d.State==DossierState.Done,"dossie completo: "+d.Why);Is(t,"bundle_grupos_n",1,"compra dividida");Is(t,"bundle_pct",6,"compra dividida");Is(t,"bundle_restante_pct",6,"compra dividida");Is(t,"bundle_mesma_tx_n",1,"compra dividida");Is(t,"compradores_iniciais_n",4,"compra dividida");Is(t,"compradores_iniciais_pct",6.5,"compra dividida");Is(t,"compradores_novos_n",1,"carteira nova");Is(t,"insider_carteiras_n",0,"grupo nao e insider");
   Check(d.Report.Groups[0].Confidence=="alta"&&!d.Report.Groups[0].WithCreator&&t["bundle_pct"].State==ReadingState.Estimated&&t["bundle_mesma_tx_n"].State==ReadingState.Proven&&t["bundle_pct"].Limits.Contains("não é prova"),"suspeita nunca aparece como prova");
   // False positives. Six strangers in one block are six strangers.
   w=new WalletWorld().Launch();for(int i=1;i<=6;i++)w.Buy(b,Wa(i),10000000,.1);d=Read(w);t=Told(d);Is(t,"bundle_grupos_n",0,"mesmo bloco");Is(t,"bundle_pct",0,"mesmo bloco");Is(t,"compradores_bloco_n",6,"mesmo bloco");Is(t,"insider_carteiras_n",0,"mesmo bloco");Is(t,"bundle_valores_repetidos_n",0,"0,1 BNB e botao de site");Check(d.Report.Weak.Any(l=>l.Kind==LinkKind.SameBlock)&&d.Report.Groups.Count==0,"o mesmo bloco fica anotado sem juntar");
   // A service that sends the orders of many people in one transaction.
   w=new WalletWorld().Launch();w.Tx(b,Wa(50),1,50000,w.Pair,Wa(1),20000000,w.Pair,Wa(2),20000000);t=Told(Read(w));Is(t,"bundle_grupos_n",0,"servico que junta ordens");Is(t,"bundle_mesma_tx_n",1,"servico que junta ordens");
   // The wallet that receives the tax of each purchase is not a second buyer.
   w=new WalletWorld().Launch();w.Tx(b,Wa(1),1,40,w.Pair,Wa(9),500000,w.Pair,Wa(1),20000000);w.Tx(b+1,Wa(2),1,40,w.Pair,Wa(9),500000,w.Pair,Wa(2),20000000);t=Told(Read(w));Is(t,"bundle_grupos_n",0,"carteira da taxa");Is(t,"compradores_iniciais_n",2,"carteira da taxa");
   // The signer was not read: nothing is concluded, and the coverage says so.
   w=new WalletWorld().Launch();w.Tx(b,null,1,0,w.Pair,Wa(1),20000000,w.Pair,Wa(2),20000000);t=Told(Read(w));Is(t,"bundle_grupos_n",null,"assinante desconhecido");Is(t,"vendas_coordenadas_n",null,"assinante desconhecido");Is(t,"bundle_mesma_tx_n",1,"a transacao continua provada");Is(t,"compradores_novos_n",null,"assinante desconhecido");
   // Repeated values that are not round are noted, and still join nobody.
   w=new WalletWorld().Launch();for(int i=1;i<=3;i++)w.Buy(b+i,Wa(i),10000000,.137421);t=Told(Read(w));Is(t,"bundle_valores_repetidos_n",3,"valor repetido");Is(t,"bundle_grupos_n",0,"valor repetido");Check(ChainAnalysis.Round(.25)&&ChainAnalysis.Round(1)&&!ChainAnalysis.Round(.137421)&&!ChainAnalysis.Round(.251),"valor redondo");
   // Tokens sent directly from one buyer to another join them. A speck sent by a stranger does not.
   w=new WalletWorld().Launch();w.Buy(b,Wa(1),20000000);w.Buy(b+2,Wa(2),10000000);w.Buy(b+3,Wa(3),10000000);w.Tx(b+30,Wa(1),0,50,Wa(1),Wa(2),5000000);w.Tx(b+31,Wa(1),0,51,Wa(1),Wa(3),90000);d=Read(w);t=Told(d);Is(t,"bundle_grupos_n",1,"transferencia direta");Is(t,"bundle_pct",3,"transferencia direta, sem contar o po");Check(d.Report.Groups[0].Members.Count==2,"o po nao junta");
   // A router in the middle is not a buyer.
   w=new WalletWorld().Launch();string router="0x10ed43c718714eb63d5aa57b78b54704e256024e";w.Tx(b,Wa(1),1,40,w.Pair,router,20000000,router,Wa(1),20000000);t=Told(Read(w));Is(t,"compradores_iniciais_n",1,"roteador no meio");Is(t,"compradores_iniciais_pct",2,"roteador no meio");
   // The same event answered twice counts once, and the same facts always give the same report.
   w=new WalletWorld().Launch();w.Buy(b,Wa(1),20000000);d=Read(w);d.Facts.Moves.AddRange(d.Facts.Moves.ToArray());var again=ChainAnalysis.Build(d.Facts);Check(again.EarlyPct==2&&again.Shares.TopWallets==d.Report.Shares.TopWallets,"evento repetido");
  }

  static void WalletFunding(){
   long b=WalletWorld.Birth+20;string exchange="0x8894e0a0c962cb723c1976a4421c95949be2d4e3";
   Func<Action<WalletWorld>,ChainDossier> with=set=>{var w=new WalletWorld{Key=true}.Launch();for(int i=1;i<=4;i++)w.Buy(b+i*3,Wa(i),10000000,.1+i*.013);set(w);return Read(w);};Action<WalletWorld,string> all=(w,from)=>{for(int i=1;i<=4;i++)w.Fund(from,Wa(i));};
   // Asked for in the round: wallets paid by one exchange are not one group, whether the exchange is known or only looks like one.
   var d=with(w=>{all(w,exchange);w.Fund(exchange,w.Creator);});var t=Told(d);Is(t,"bundle_grupos_n",0,"mesma corretora conhecida");Is(t,"insider_carteiras_n",0,"mesma corretora conhecida");Check(d.Facts.FundingRead&&d.Facts.Funding.Count==5&&d.Report.Weak.Any(l=>l.Kind==LinkKind.SameFunder)&&t["financiador"].Text==exchange&&t["financiador"].Limits.Contains("serviço"),"a origem comum fica anotada como fraca");
   d=with(w=>{all(w,Wa(70));w.Nonces[Wa(70)]=500000;});Is(Told(d),"bundle_grupos_n",0,"carteira quente desconhecida");
   d=with(w=>{all(w,Wa(71));w.Contracts.Add(Wa(71));});Is(Told(d),"bundle_grupos_n",0,"contrato que distribui");
   d=with(w=>{all(w,Wa(72));w.Unread.Add(Wa(72));});Is(Told(d),"bundle_grupos_n",0,"origem de natureza desconhecida");
   // A common wallet that paid the four, and sends little, does join them.
   d=with(w=>all(w,Wa(73)));t=Told(d);Is(t,"bundle_grupos_n",1,"mesma carteira comum");Is(t,"bundle_pct",4,"mesma carteira comum");Is(t,"insider_carteiras_n",0,"mesma carteira comum, sem o criador");Check(d.Report.Groups[0].Confidence=="baixa","uma so ligacao, confianca baixa");
   // Paid by the creator, or by the wallet that paid the creator.
   d=with(w=>w.Fund(w.Creator,Wa(2)));Is(Told(d),"insider_carteiras_n",1,"paga pelo criador");Check(d.Report.Insiders[0].Address==Wa(2)&&d.Report.Insiders[0].Hops==1&&!d.Report.Insiders[0].Reasons[0].Contains("indireta"),"ligacao direta");
   d=with(w=>{w.Fund(Wa(73),w.Creator);w.Fund(Wa(73),Wa(2));});Is(Told(d),"insider_carteiras_n",1,"paga por quem pagou o criador");
   // Dust and payments after the launch prove nothing.
   d=with(w=>w.Fund(w.Creator,Wa(2),.0001));Is(Told(d),"insider_carteiras_n",0,"po de BNB");
   // Without the key: unknown, with the reason, and never "no common source".
   var free=new WalletWorld().Launch();for(int i=1;i<=4;i++)free.Buy(b+i,Wa(i),10000000);d=Read(free);t=Told(d);Check(!d.Facts.FundingRead&&t["financiador"].State==ReadingState.NotAsked&&t["financiador"].Why.Contains("chave gratuita")&&t["bundle_grupos_n"].Limits.Contains("Sem a origem do BNB")&&t["bundle_grupos_n"].Trust==Trust.Low,"sem chave, a falta e dita");
  }

  static void WalletInsiders(){
   long b=WalletWorld.Birth+20;
   var w=new WalletWorld().Launch(700000000);w.Tx(b-8,w.Creator,0,60,w.Creator,Wa(1),50000000);w.Tx(b-7,Wa(1),0,5,Wa(1),Wa(2),20000000);w.Buy(b,Wa(3),10000000);w.Tx(b+40,w.Creator,0,61,w.Creator,Wa(4),1000000);var d=Read(w);var t=Told(d);
   Is(t,"insider_carteiras_n",3,"ligadas ao criador");Is(t,"insider_pre_lancamento_n",2,"antes da primeira compra");Is(t,"insider_pre_lancamento_pct",7,"antes da primeira compra");Is(t,"insider_pct",30,"criador e ligadas");Check(t["criador"].Text==w.Creator&&t["criador"].State==ReadingState.Proven,"criador pela assinatura");
   var direct=d.Report.Insiders.Single(x=>x.Address==Wa(1));var far=d.Report.Insiders.Single(x=>x.Address==Wa(2));Check(direct.Confidence=="alta"&&direct.Reasons.Count==2&&Close(direct.HeldPct.Value,3),"direta: "+string.Join(";",direct.Reasons));Check(far.Reasons.Any(r=>r.Contains("indireta"))&&!d.Report.Insiders.Any(x=>x.Address==Wa(3)),"quem so comprou cedo nao e insider");Check(d.Report.Groups.Any(g=>g.WithCreator),"grupo do criador");
   // The creator gave the token to many people: a distribution, not forty insiders.
   w=new WalletWorld().Launch(700000000);var gift=new List<object>();for(int i=100;i<140;i++)gift.AddRange(new object[]{w.Creator,Wa(i),1000000});w.Tx(b-5,w.Creator,0,60,gift.ToArray());w.Buy(b,Wa(3),10000000);d=Read(w);t=Told(d);Is(t,"insider_carteiras_n",0,"distribuicao");Is(t,"insider_pre_lancamento_n",40,"distribuicao continua contada");Check(d.Report.Airdrop&&t["insider_carteiras_n"].Limits.Contains("40 carteiras"),"distribuicao explicada");
   // OpenFour: the event says the creator and where the tokens of the curve are, even when another wallet signed.
   w=new WalletWorld();string vault=Wa(800);w.Tx(WalletWorld.Birth,Wa(801),0,7,ChainPlaces.Zero,vault,WalletWorld.Supply);Func<string,string> word=a=>a.Substring(2).PadLeft(64,'0');w.Chain.Events.Add(new ChainLog{Address=ChainPlaces.OpenFour,Block=WalletWorld.Birth,Index=9,Tx="0x"+new string('e',64),Topics=new[]{ChainCollector.OpenCreate,"0x"+new string('0',64),ChainPlaces.Topic(Wa(802)),ChainPlaces.Topic(w.Token)},Data="0x"+string.Concat(Enumerable.Repeat(new string('0',64),8))+word(vault)});
   w.Tx(b,Wa(5),.2,30,vault,Wa(5),30000000);d=Read(w);t=Told(d);Check(t["criador"].Text==Wa(802)&&d.Facts.Venues.Contains(vault),"criador e cofre da plataforma");Is(t,"compradores_iniciais_pct",3,"compra na curva");Is(t,"concentracao_real_pct",3,"o cofre da curva nao e carteira");
   // Nobody knows the creator: unknown, never zero.
   w=new WalletWorld();w.Tx(WalletWorld.Birth-3000,Wa(900),0,1,ChainPlaces.Zero,Wa(900),WalletWorld.Supply);w.Chain.Events.RemoveAll(e=>e.Block<WalletWorld.Birth);w.Forced[w.Pair]=900000000;w.Deposit(WalletWorld.Birth+10,Wa(900),800000000);w.Buy(b,Wa(3),10000000);d=Read(w,c=>c.PoolMinutes=(w.Chain.Head-WalletWorld.Birth-10)*.45/60);t=Told(d);Check(d.Facts.Start==ChainStart.PoolOpening,"abertura do pool: "+d.Facts.Start);Is(t,"insider_carteiras_n",null,"sem criador");Is(t,"insider_pre_lancamento_n",null,"criacao nao vista");Is(t,"compradores_iniciais_n",1,"abertura do pool");Check(t["compradores_iniciais_n"].Limits.Contains("abertura do pool"),"o limite aparece");
  }

  static void WalletSnipers(){
   long b=WalletWorld.Birth+20;
   var w=new WalletWorld().Launch();w.Buy(b,Wa(1),40000000);w.Buy(b+11,Wa(2),20000000);w.Buy(b+44,Wa(3),10000000);w.Buy(b+300,Wa(4),10000000);w.Sell(b+400,Wa(1),30000000);var d=Read(w);var t=Told(d);
   Is(t,"sniper_n",2,"dez segundos");Is(t,"sniper_inicial_pct",6,"dez segundos");Is(t,"sniper_restante_pct",3,"depois de uma venda");Is(t,"compradores_iniciais_n",3,"um minuto");Is(t,"sniper_pressao_x",30000000.0/w.Balance(w.Pair,w.Chain.Head),"pressao possivel");Check(d.Report.Of(Wa(2)).Seconds>4.9&&d.Report.Of(Wa(2)).Seconds<5,"segundos pela distancia em blocos");
   // A real token that nobody sold yet: nothing accuses it.
   w=new WalletWorld().Launch();for(int i=1;i<=8;i++)w.Buy(b+i*9,Wa(i),5000000,.05*i);t=Told(Read(w));Is(t,"vendas_coordenadas_n",0,"legitimo sem vendas");Is(t,"bundle_grupos_n",0,"legitimo sem vendas");Is(t,"insider_carteiras_n",0,"legitimo sem vendas");Check(t["sniper_restante_pct"].Value==t["sniper_inicial_pct"].Value,"ninguem vendeu");
   // Nobody bought: the first buyers are not known, which is different from none.
   t=Told(Read(new WalletWorld().Launch()));Is(t,"sniper_n",null,"sem compras");Check(t["sniper_n"].Why.Contains("nenhuma compra"),"motivo");
   // A group that leaves together, in two waves. Strangers in the same block do not count, and neither does one wallet alone.
   Func<WalletWorld> pack=()=>{var x=new WalletWorld().Launch();x.Tx(b,Wa(1),1,3,x.Pair,Wa(1),20000000,x.Pair,Wa(2),20000000);x.Buy(b+5,Wa(3),20000000);x.Buy(b+6,Wa(4),20000000);return x;};
   w=pack();w.Sell(b+200,Wa(1),5000000);w.Sell(b+204,Wa(2),5000000);w.Sell(b+500,Wa(1),5000000);w.Sell(b+509,Wa(2),5000000);w.Sell(b+600,Wa(3),1000000);w.Sell(b+600,Wa(4),1000000);w.Sell(b+700,Wa(1),100000);w.Sell(b+790,Wa(2),100000);t=Told(Read(w));Is(t,"vendas_coordenadas_n",2,"duas ondas");
   // A deposit of liquidity by two wallets of the group is not a sale once the trades of the pool are read. Without them the limit is written.
   w=pack();w.Deposit(b+200,Wa(1),5000000);w.Deposit(b+202,Wa(2),5000000);t=Told(Read(w));Is(t,"vendas_coordenadas_n",0,"deposito nao e venda");w.Deaf=true;t=Told(Read(w));Is(t,"vendas_coordenadas_n",1,"sem as trocas");Check(t["vendas_coordenadas_n"].Limits.Contains("depósito de liquidez")&&t["vendas_coordenadas_n"].Trust==Trust.Low,"a duvida e dita");
   // Followed later: only what is new is read, and the sales of the group after the first reading count.
   w=pack();d=Read(w);Is(Told(d),"vendas_coordenadas_n",0,"antes");var entry=w.Chain.At(w.Chain.Head);long head=w.Chain.Head;w.Chain.Head+=1000;w.Sell(head+500,Wa(1),10000000);w.Sell(head+503,Wa(2),20000000);int calls=w.Calls;Check(ChainCollector.Follow(w,d,StudyPriority.Position,w.Chain.At(w.Chain.Head)),"acompanhamento");t=Told(d);Is(t,"vendas_coordenadas_n",1,"depois");Is(t,"bundle_restante_pct",1,"depois");Check(w.Calls-calls<=4,"poucas consultas: "+(w.Calls-calls));
   var since=ChainReadings.SinceEntry(d,entry).ToDictionary(r=>r.Key);foreach(var r in since.Values)Check(StudyReading.Flaw(r)==null,"leitura valida");Check(Close(since["ligadas_saida_pct"].Value.Value,3)&&since["ligadas_vendas_n"].Value==2,"saida das ligadas desde a entrada");Check(ChainReadings.SinceEntry(d,w.Chain.At(w.Chain.Head)).All(r=>r.Value==0),"o que veio antes da entrada nao conta");Check(ChainReadings.SinceEntry(d,w.Chain.At(w.Chain.Head).AddHours(9)).All(r=>!r.Has&&r.Value==null&&r.Why.Contains("relógio")),"relogio antes da entrada: desconhecido, nem saida nem zero");
   // A new reading that fails keeps the last one as it was.
   var before=d.Facts.Balances.Count;w.Chain.Fail=AskIssue.Transient;Check(!ChainCollector.Follow(w,d,StudyPriority.Position,w.Chain.At(w.Chain.Head))&&d.Facts.Balances.Count==before&&d.Follows==1,"falha nao apaga o que se sabia");
   // An older node answers with a block from the past: it is not used.
   w.Chain.Fail=AskIssue.None;w.Chain.Lag=5000;Check(!ChainCollector.Follow(w,d,StudyPriority.Position,w.Chain.At(w.Chain.Head)),"no atrasado");
  }

  static void WalletShares(){
   long b=WalletWorld.Birth+20;string dead="0x000000000000000000000000000000000000dead",exchange="0x8894e0a0c962cb723c1976a4421c95949be2d4e3";
   var w=new WalletWorld().Launch(500000000);w.Tx(b-6,w.Creator,0,60,w.Creator,dead,100000000,w.Creator,exchange,50000000,w.Creator,Wa(60),200000000);w.Contracts.Add(Wa(60));w.Tx(b,Wa(1),1,3,w.Pair,Wa(1),40000000,w.Pair,Wa(2),40000000);for(int i=10;i<25;i++)w.Buy(b+i,Wa(i),1000000,.01*i);var d=Read(w);var t=Told(d);var s=d.Report.Shares;
   Check(s.Whole&&Math.Abs(s.Total-100)<1e-6&&Math.Abs(s.Pool-40.5)<1e-6&&s.Burn==10&&s.Exchange==5&&s.Contract==20,"cada tipo separado: pool "+s.Pool+" queima "+s.Burn+" corretora "+s.Exchange+" contrato "+s.Contract+" total "+s.Total);
   Is(t,"concentracao_real_pct",15+8+.7,"so carteiras, com o criador");Is(t,"concentracao_grupos_pct",15+8+.8,"grupo vale um dono");Is(t,"concentracao_contratos_pct",20,"contratos");Is(t,"concentracao_queima_pct",10,"queima");
   // A wallet that delegated its code is still a wallet.
   Check(ChainPlaces.IsContract("0xef0100"+new string('7',40))==false&&ChainPlaces.IsContract("0x6001")==true&&ChainPlaces.IsContract("0x")==false&&ChainPlaces.IsContract(null)==null&&ChainPlaces.IsContract("erro")==null,"natureza do endereco");
   // A contract whose balances change without a transfer: the rebuilt ledger is refused.
   w=new WalletWorld().Launch();for(int i=1;i<=12;i++){w.Buy(b+i,Wa(i),10000000);w.Forced[Wa(i)]=17000000;}t=Told(Read(w));Is(t,"concentracao_real_pct",null,"saldo que nao segue as transferencias");
   // An old token: only the holders of the source, with the balance read on the chain, and what is not in the list is told.
   w=new WalletWorld();w.Forced[w.Pair]=400000000;var rows=new List<string>{w.Pair+" 40.00%",dead+" 5.00%"};for(int i=1;i<=10;i++){w.Forced[Wa(i)]=10000000;rows.Add(Wa(i)+" 3.00%");}d=Read(w,c=>c.Holders=rows.ToArray());t=Told(d);Check(d.State==DossierState.OutOfReach,"antigo");Is(t,"concentracao_real_pct",8,"saldo da cadeia, nao o da fonte, das oito maiores");Is(t,"sniper_n",null,"antigo");Is(t,"concentracao_grupos_pct",null,"antigo");Check(t["concentracao_real_pct"].Limits.Contains("fora da lista")&&t["concentracao_real_pct"].Trust==Trust.Low&&t["concentracao_real_pct"].Limits.Contains("Valor mínimo, com 8")&&Math.Abs(t["concentracao_real_pct"].Coverage.Value-.53)<1e-6,"cobertura da lista");
   t=Told(Read(w,c=>c.Holders=rows.Take(6).ToArray()));Is(t,"concentracao_real_pct",null,"lista curta parece menos concentrada");t=Told(Read(w,c=>c.Holders=rows.Take(8).ToArray()));Is(t,"concentracao_real_pct",6,"lista com seis carteiras");Check(t["concentracao_real_pct"].Limits.Contains("Valor mínimo")&&t["concentracao_real_pct"].Limits.Contains("10"),"o maximo possivel e dito: "+t["concentracao_real_pct"].Limits);t=Told(Read(new WalletWorld()));Is(t,"concentracao_real_pct",null,"sem lista");Check(ChainCollector.Holders(new[]{"x 1%","0x1 2%",Wa(1)+" 200%",Wa(1)+" abc",null,Wa(2)+" 1.5%"}).Single().Pct==1.5,"lista malformada");
  }

  static void WalletReach(){
   long b=WalletWorld.Birth+20;Func<WalletWorld> one=()=>{var x=new WalletWorld().Launch();x.Buy(b,Wa(1),20000000);x.Buy(b+3,Wa(2),20000000);return x;};
   // Created before what the node keeps: unknown, and the oldest trade in view is not called the first.
   var w=one();w.Chain.Head=WalletWorld.Birth+20000;w.Buy(w.Chain.Head-50,Wa(8),1000000);var d=Read(w,c=>c.PoolMinutes=150);var t=Told(d);Check(d.State==DossierState.OutOfReach&&t["sniper_n"].Why.Contains("70 minutos"),"fora do alcance: "+d.State+" "+d.Why);foreach(var k in new[]{"sniper_n","bundle_grupos_n","insider_pct","compradores_iniciais_n","vendas_coordenadas_n"})Is(t,k,null,"fora do alcance");
   // The age that the source gave does not agree with the first deposit in view.
   w=one();w.Chain.Events.RemoveAll(e=>e.Block<=WalletWorld.Birth);w.Forced[w.Pair]=1;Check(Read(w,c=>c.PoolMinutes=2).Facts.Start==ChainStart.Unknown,"idade e deposito discordam");Check(Read(w).Facts.Start==ChainStart.Unknown,"idade desconhecida");
   // A token that mints little by little was not created now.
   w=new WalletWorld();w.Tx(b,Wa(5),0,1,ChainPlaces.Zero,Wa(5),1000);Check(Read(w).Facts.Start==ChainStart.Unknown,"emissao pequena nao e criacao");
   // The node refuses old ranges: it is asked again nearer. When it refuses all, it is a failure and not an empty range.
   w=one();w.Keep=5000;d=Read(w);Check(d.State==DossierState.Done&&d.Facts.Start==ChainStart.Launch,"no que guarda menos: "+d.Why);w=one();w.Keep=100;d=Read(w);t=Told(d);Check(d.State==DossierState.Failed&&t["sniper_n"].State==ReadingState.Failed&&t["sniper_n"].Why.Contains("recusado"),"recusa explicada: "+d.State+" "+t["sniper_n"].Why);
   // Small pages, and a node a little behind.
   w=one();w.Chain.LogSpan=1000;Check(Read(w).State==DossierState.Done,"paginas pequenas");w=one();w.Chain.LogSpan=100;d=Read(w);Told(d);Check(d.State==DossierState.Failed&&d.Why.Contains("eventos demais"),"paginas demais: "+d.State);w=one();w.Chain.Lag=40;d=Read(w);Check(d.State==DossierState.Done&&d.Facts.Head==w.Chain.Head-40,"o bloco do no e o que vale");
   // The creation in sight and the purchases still happening: only part of the first minute is covered.
   w=one();w.Chain.Head=b+30;d=Read(w);t=Told(d);Check(t["sniper_n"].Coverage<.5&&t["sniper_n"].Value==2,"primeiro minuto ainda em curso: "+t["sniper_n"].Coverage);
   // The clock of the computer is wrong by a day: the numbers come from the blocks and do not change.
   w=one();var good=Told(Read(w));foreach(double h in new[]{-24.0,24.0}){var at=w.Chain.At(w.Chain.Head).AddHours(h);t=Told(ChainCollector.Collect(w,new ChainCandidate{Asset=new AssetKey(w.Token,w.Pair,Dex),At=at},at));Check(good.All(g=>t[g.Key].Value==g.Value.Value&&t[g.Key].Text==g.Value.Text&&t[g.Key].Block==g.Value.Block),"relogio errado em "+h+" h");}
  }

  static void WalletFailures(){
   long b=WalletWorld.Birth+20;Func<WalletWorld> one=()=>{var x=new WalletWorld{Key=true}.Launch(700000000);x.Tx(b-8,x.Creator,0,60,x.Creator,Wa(9),50000000);x.Tx(b,Wa(1),1,3,x.Pair,Wa(1),20000000,x.Pair,Wa(2),20000000);for(int i=3;i<15;i++)x.Buy(b+i,Wa(i),3000000,.1*i);x.Fund(Wa(70),Wa(1));return x;};
   var w=one();var good=Told(Read(w));int calls=w.Calls;Check(calls>8&&calls<40,"consultas de um dossie: "+calls);int retry=0,kept=0;
   // Each request fails once, in every way. What was proven never changes: it is the same number, or it is not known, or it says that it covers less.
   foreach(var issue in new[]{AskIssue.Transient,AskIssue.NotYet,AskIssue.Limited,AskIssue.Busy,AskIssue.Off,AskIssue.BadRequest,AskIssue.Unsupported})for(int k=0;k<calls;k++){
    w=one();w.FailAt=k;w.FailWith=issue;var d=Read(w);var t=Told(d);if(d.State==DossierState.Retry)retry++;else kept++;
    foreach(var r in t.Values.Where(r=>r.State==ReadingState.Proven&&r.Value.HasValue))Check(r.Value==good[r.Key].Value||r.Coverage<1,"falha "+issue+" na consulta "+k+" mudou "+r.Key+" de "+good[r.Key].Value+" para "+r.Value);
    foreach(var key in new[]{"bundle_grupos_n","insider_carteiras_n","sniper_n"})Check(!t[key].Has||t[key].Value<=good[key].Value,"falha nao cria suspeita: "+key+" "+issue+" "+k);
    foreach(var key in new[]{"bundle_grupos_n","insider_carteiras_n"})if(t[key].Has&&t[key].Value<good[key].Value)Check(t[key].Coverage<1||t[key].Limits.Contains("Sem ")||t[key].Limits.Contains("Assinante lido"),"o que falta e dito: "+key+" "+issue+" "+k);
   }
   Check(retry>0&&kept>0,"algumas falhas pedem nova tentativa ("+retry+") e outras deixam o resto ("+kept+")");
   foreach(var issue in new[]{AskIssue.Transient,AskIssue.Off,AskIssue.Limited}){w=one();w.Chain.Fail=issue;var d=Read(w);Check(d.State==DossierState.Retry&&d.Requests==1&&Told(d).Values.All(r=>!r.Has),"API fora do ar: uma consulta e nenhum numero");}
   w=one();w.Chain.Lag=200000;var none=Read(w);Check(none.State!=DossierState.Done&&Told(none).Values.All(r=>!r.Has||r.Key=="criador"),"no sem bloco");
   w=one();var c=new ChainCandidate{Asset=new AssetKey(w.Token,"",Dex),At=DateTime.UtcNow};Told(ChainCollector.Collect(SpareChain.None,c,DateTime.UtcNow));
   // Garbage in the place of the answers.
   foreach(var junk in new object[]{"0x","abc",42,new object[0],new Dictionary<string,object>{{"from","x"},{"value","0xzz"}}}){var f=new FakeChain{Head=100000,Answer=(a,n)=>junk};f.Events.Add(new ChainLog{Address=new string('1',3),Block=99999});var d=ChainCollector.Collect(f,new ChainCandidate{Asset=new AssetKey(CA,PoolA,Dex),At=DateTime.UtcNow},DateTime.UtcNow);Check(Told(d).Values.All(r=>!r.Has),"resposta sem sentido nao vira numero");}
   Check(ChainPlaces.Quantity("0x")==null&&ChainPlaces.Quantity("0x1f")==31&&ChainPlaces.Quantity(null)==null&&ChainPlaces.Whole("0x"+new string('f',64))==null&&ChainPlaces.FromTopic("0x12")==null,"quantidades");
  }

  static void WalletQuota(){
   // The access gives little at a time. The dossier stops, waits and goes on, and ends with the same numbers of a chain without a limit.
   Func<WalletWorld> one=()=>{long b=WalletWorld.Birth+20;var x=new WalletWorld().Launch(700000000);x.Chain.LogSpan=5000;x.Tx(b-8,x.Creator,0,60,x.Creator,Wa(9),50000000);x.Tx(b,Wa(1),1,3,x.Pair,Wa(1),20000000,x.Pair,Wa(2),20000000);for(int i=3;i<15;i++)x.Buy(b+i,Wa(i),3000000,.1*i);return x;};
   Func<WalletWorld,int,KeyValuePair<ChainDossier,int>> run=(x,most)=>{var c=new ChainCandidate{Asset=new AssetKey(x.Token,x.Pair,Dex),At=x.Chain.At(x.Chain.Head)};for(int s=0;;s+=10){x.Clock=s;var d=ChainCollector.Collect(x,c,c.At.AddSeconds(s));if(d.State!=DossierState.Retry||s>most)return new KeyValuePair<ChainDossier,int>(d,s);Check(d.Quiet&&c.Progress==d,"falta de cota nao e falha: "+d.Why);}};
   var free=Told(Read(one()));foreach(double rate in new[]{35.0,15.0}){var w=one();w.Rate=rate;var r=run(w,3600);var t=Told(r.Key);Check(r.Key.State==DossierState.Done&&free.All(g=>t[g.Key].Value==g.Value.Value&&t[g.Key].Text==g.Value.Text&&t[g.Key].Coverage==g.Value.Coverage),"mesmo resultado com "+rate+" por minuto: "+r.Key.State+" "+r.Key.Why);Check(r.Key.Requests-r.Key.Questions<0&&w.Spent<=110,"sem perguntar de novo: "+w.Spent);Console.WriteLine("  token com 13 compras: "+w.Spent+" perguntas, "+r.Value+" s com "+rate+" por minuto");}
   // The access never has room again: after 15 minutes the study concludes with what it has, and says what is missing.
   foreach(int after in new[]{0,1,4,7}){var w=one();w.Rate=1e-9;w.Room=1e9;int calls=0;var c=new ChainCandidate{Asset=new AssetKey(w.Token,w.Pair,Dex),At=w.Chain.At(w.Chain.Head)};w.FailWith=AskIssue.Busy;ChainDossier d=null;for(int m=0;m<=15;m++){w.Room=1e9;w.StopAfter=after;d=ChainCollector.Collect(w,c,c.At.AddMinutes(m));calls=w.Calls;}
    var t=Told(d);Check(c.Progress==null&&(d.State==DossierState.Failed||d.State==DossierState.Partial)&&calls<=after+15,"concluiu sem cota depois de "+after+": "+d.State+" "+d.Why);Check(after<7?!t["sniper_n"].Has&&t["sniper_n"].Why.Contains("tempo esgotado"):t["sniper_n"].Value==free["sniper_n"].Value&&!t["bundle_grupos_n"].Has,"o que falta aparece: "+after);}
   // The clock goes back an hour in the middle: it goes on.
   {var w=one();w.StopAfter=2;var c=new ChainCandidate{Asset=new AssetKey(w.Token,w.Pair,Dex),At=w.Chain.At(w.Chain.Head)};Check(ChainCollector.Collect(w,c,c.At).State==DossierState.Retry,"parou");w.StopAfter=int.MaxValue;Check(ChainCollector.Collect(w,c,c.At.AddHours(-1)).State==DossierState.Done,"relogio para tras");}
  }

  static void WalletMemoryTest(){
   ChainPlaces.Register();string dir=NewFolder(),path=Path.Combine(dir,AddressMemory.FileName);var t0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);
   try{
    var m=new AddressMemory(dir,t0);Check(m.Add(Wa(1),AddressRole.Creator,Wa(101),10,"BNB Chain",t0)&&m.Add(Wa(1),AddressRole.Creator,Wa(102),20,"BNB Chain",t0.AddHours(1))&&!m.Add(Wa(1),AddressRole.Creator,Wa(102),20,"GoPlus",t0.AddHours(2)),"uma vez por token");
    Check(!m.Add("0x8894e0a0c962cb723c1976a4421c95949be2d4e3",AddressRole.Funder,Wa(101),1,"x",t0)&&!m.Add("abc",AddressRole.Creator,Wa(101),1,"x",t0),"servico conhecido nao vira pessoa");Check(!m.Fate(Wa(555),TokenFate.Drained,"x",t0)&&m.Fate(Wa(101),TokenFate.Active,"DEX Screener",t0.AddMinutes(5))&&m.Fate(Wa(101),TokenFate.Drained,"DEX Screener",t0.AddHours(3))&&m.Fate(Wa(101),TokenFate.Active,"DEX Screener",t0.AddHours(4)),"desfechos so de quem interessa");m.Save();
    // The question is about a moment: what came later does not exist for it.
    Func<DateTime,Dictionary<string,StudyReading>> ask=at=>{var rows=ChainReadings.Past(m,Wa(103),Wa(1),null,null,at);foreach(var r in rows)Check(StudyReading.Flaw(r)==null,"leitura valida: "+r.Key);return rows.ToDictionary(r=>r.Key);};
    var q=ask(t0.AddMinutes(30));Is(q,"criador_tokens_n",1,"aos 30 min");Is(q,"criador_colapsos_n",0,"aos 30 min");q=ask(t0.AddHours(5));Is(q,"criador_tokens_n",2,"as 5 h");Is(q,"criador_esvaziados_n",1,"encher de novo nao apaga o que a fonte disse");Is(q,"criador_colapsos_n",null,"a fonte sozinha nao prova colapso, e zero seria falso consolo");Check(q["criador_colapsos_n"].Why.Contains("sem confirmação de dois operadores")&&q["criador_esvaziados_n"].Coverage==.5&&q["criador_tokens_n"].State==ReadingState.Estimated&&q["criador_tokens_n"].Limits.Contains("Só conhece"),"cobertura dos desfechos");
    q=ChainReadings.Past(m,Wa(102),Wa(1),null,null,t0.AddMinutes(-1)).ToDictionary(r=>r.Key);Is(q,"criador_tokens_n",0,"antes de tudo");Is(ChainReadings.Past(m,Wa(101),Wa(1),null,null,t0.AddHours(2)).ToDictionary(r=>r.Key),"criador_colapsos_n",null,"token anterior com desfecho desconhecido");Is(ChainReadings.Past(m,Wa(103),"",null,null,t0).ToDictionary(r=>r.Key),"criador_tokens_n",null,"sem criador");
    // Restart: the same memory. A line cut by a crash and a strange line are ignored, and the rest stays.
    var back=new AddressMemory(dir,t0.AddDays(1));Check(back.Rows==2&&back.Damaged==0&&back.FateOf(Wa(101),t0.AddDays(1))==TokenFate.Drained&&back.Since==t0,"reabriu igual");File.AppendAllText(path,"lixo\n{\"v\":1,\"t\":\"e\",\"a\":\"0xab");back=new AddressMemory(dir,t0.AddDays(1));Check(back.Rows==2&&back.Damaged==2&&back.Fault==null,"linhas danificadas");Check(File.Exists(path+".bak"),"o arquivo anterior fica guardado");back.Add(Wa(2),AddressRole.Creator,Wa(104),1,"x",t0.AddDays(1));back.Save();Check(new AddressMemory(dir,t0.AddDays(1)).Rows==3,"grava depois da recuperacao");
    // The rewrite was interrupted after the file left its place.
    File.Copy(path,path+".bak",true);File.Delete(path);Check(new AddressMemory(dir,t0.AddDays(1)).Rows==3,"volta pela copia");
    // Nothing is written over a file that could not be read, and a newer format is not destroyed.
    using(new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){var shut=new AddressMemory(dir,t0);if(shut.Fault!=null){shut.Add(Wa(3),AddressRole.Creator,Wa(105),1,"x",t0);shut.Save();}}Check(new AddressMemory(dir,t0.AddDays(1)).Rows==3,"arquivo em uso preservado");
    // Forgetting: one appearance leaves after 30 days, who came back stays.
    back=new AddressMemory(dir,t0.AddDays(40));Check(back.Tokens(Wa(1),AddressRole.Creator,t0.AddDays(40),null).Length==2&&back.Tokens(Wa(2),AddressRole.Creator,t0.AddDays(40),null).Length==0,"quem reaparece fica");
    WalletProof(t0);
    // A factory is not one person.
    m=new AddressMemory(null,t0);for(int i=0;i<AddressMemory.ManyTokens+1;i++)m.Add(Wa(7),AddressRole.Creator,Wa(1000+i),1,"x",t0);q=ask(t0);Check(ChainReadings.Past(m,Wa(103),Wa(7),null,null,t0).Where(r=>r.Key.StartsWith("criador_",StringComparison.Ordinal)).All(r=>!r.Has&&r.Why.Contains("fábrica")),"fabrica de tokens");
    // Who is always among the first ones, and who paid for other creators.
    for(int i=0;i<3;i++){m.Add(Wa(20),AddressRole.Sniper,Wa(200+i),1,"x",t0);m.Add(Wa(30),AddressRole.Funder,Wa(300+i),1,"x",t0);}m.Add(Wa(21),AddressRole.Sniper,Wa(200),1,"x",t0);q=ChainReadings.Past(m,Wa(103),Wa(8),new[]{Wa(20),Wa(21),Wa(22)},Wa(30),t0).ToDictionary(r=>r.Key);Is(q,"sniper_recorrentes_n",1,"reincidente");Is(q,"financiador_tokens_n",3,"financiador reincidente");
    // Limits of size: the memory stays small and still opens fast.
    string big=NewFolder();var clock=Stopwatch.StartNew();m=new AddressMemory(big,t0);for(int i=0;i<AddressMemory.MaxRows+3000;i++)m.Add(Wa(10000+i),AddressRole.Creator,Wa(200000+i),i,"BNB Chain",t0.AddSeconds(i));Check(m.Rows<=AddressMemory.MaxRows&&m.Tokens(Wa(10000+AddressMemory.MaxRows+2999),AddressRole.Creator,t0.AddDays(9),null).Length==1,"sai o mais antigo: "+m.Rows);m.Save();long size=new FileInfo(Path.Combine(big,AddressMemory.FileName)).Length;Check(size<20000000&&new AddressMemory(big,t0.AddDays(1)).Rows<=AddressMemory.MaxRows,"tamanho no disco: "+size);Console.WriteLine("  memoria cheia: "+size/1024+" KB no disco, "+clock.ElapsedMilliseconds+" ms para encher, gravar e reabrir");Directory.Delete(big,true);
   }finally{Directory.Delete(dir,true);}
   // What a quote reveals about a token of the past.
   var watch=new FateWatch();var now=t0;Func<double?,double?,double?,bool,int,TokenFate> see=(liq,vol,n,frozen,sec)=>{now=now.AddSeconds(sec);return watch.See("a",liq,vol,n,frozen,now);};
   Check(see(20000,100,5,false,0)==TokenFate.Active&&see(100,100,5,false,30)==TokenFate.Unknown&&see(20000,100,5,false,30)==TokenFate.Unknown,"uma leitura vazia nao basta");Check(see(100,100,5,false,30)==TokenFate.Unknown&&see(null,null,null,false,30)==TokenFate.Unknown&&see(100,100,5,false,30)==TokenFate.Unknown&&see(100,100,5,false,40)==TokenFate.Drained&&see(100,100,5,false,40)==TokenFate.Unknown,"esvaziado em tres leituras, dito uma vez");
   watch=new FateWatch();now=t0;for(int i=0;i<4;i++)Check(see(5000,0,0,false,600)==TokenFate.Unknown,"quieto ainda");Check(see(5000,0,0,false,600)==TokenFate.Abandoned,"30 minutos sem negocios");Check(see(5000,50,2,false,60)==TokenFate.Active,"voltou");watch=new FateWatch();for(int i=0;i<9;i++)Check(see(5000,null,null,false,600)==TokenFate.Unknown&&see(5000,0,0,true,600)==TokenFate.Unknown,"dado ausente ou copia parada nao e abandono");Check(new FateWatch().See("b",3,1,1,false,t0)==TokenFate.Active,"pool que sempre foi pequeno nao foi esvaziado");
  }

  // What the study of the collapse writes when the second operator agreed.
  static StudyReading Proof2(DateTime known,DateTime? block,long number=77){return new StudyReading{Key="colapso_confirmado_utc",State=ReadingState.Proven,Trust=Trust.High,Text=History.Text(known),KnownAt=known,Block=number,BlockAt=block,Source="no 1 + no 2"};}
  static void WalletProof(DateTime t0){
   string dir=NewFolder(),path=Path.Combine(dir,AddressMemory.FileName),token=Wa(101);
   try{
    var known=t0.AddMinutes(9).AddTicks(1234567);var m=new AddressMemory(dir,t0);m.Add(Wa(1),AddressRole.Creator,token,10,"BNB Chain",t0);
    // Only the definitive indicator, whole, is a proof.
    Check(!m.Fate(token,TokenFate.Collapsed,"BNB Chain",known),"colapso nao entra sem prova");Check(!m.Collapse(token,null),"sem leitura");
    var bad=Proof2(known,null);bad.State=ReadingState.Estimated;Check(!m.Collapse(token,bad),"estimado nao prova");bad=Proof2(known,null);bad.Block=null;Check(!m.Collapse(token,bad),"sem bloco nao prova");bad=Proof2(known,null);bad.Key="liquidez_colapso";bad.Text="colapso confirmado";Check(!m.Collapse(token,bad),"o estado atual nao e a prova");
    var first=new StudyReading{Key="colapso_primeira_evidencia_utc",State=ReadingState.Estimated,Text=History.Text(known.AddSeconds(-7)),Limits="um operador",Source="no 1"};Check(m.Collapse(token,Proof2(known,known.AddSeconds(-3)),first)&&!m.Collapse(token,Proof2(known,known.AddSeconds(-3)),first)&&!m.Collapse(token,Proof2(known.AddHours(1),null)),"a mesma prova entra uma vez");m.Save();
    // The four times are kept apart and come back whole, to the tick: a line cut to the second would be known before it was.
    foreach(var x in new[]{m,new AddressMemory(dir,t0.AddDays(1))}){var e=x.Ends(token).Single();Check(e.Known==known&&e.First==known.AddSeconds(-7)&&e.Happened==known.AddSeconds(-3)&&e.Asked==null&&e.Block==77&&e.Operators==2,"instantes separados");Check(x.FateOf(token,known.AddTicks(-1))==TokenFate.Unknown&&x.FateOf(token,known)==TokenFate.Collapsed,"nada antes do instante em que ficou conhecido");}
    // The source goes on talking. The proof is never the line that leaves for lack of room.
    for(int i=0;i<30;i++)m.Fate(token,i%3==0?TokenFate.Active:i%3==1?TokenFate.Drained:TokenFate.Abandoned,"DEX Screener",known.AddMinutes(1+i),known.AddMinutes(i));Check(m.Ends(token).Length==6&&m.FateOf(token,known.AddDays(1))==TokenFate.Collapsed&&m.FateOf(token,known)==TokenFate.Collapsed&&m.Ends(token).Any(e=>e.Fate==TokenFate.Drained&&e.Known-e.Asked==TimeSpan.FromMinutes(1)),"a prova fica");
    // A line of the first version of this round, written after one operator: it does not become a proof, and it is not damage.
    File.WriteAllText(path,"{\"v\":1,\"t\":\"e\",\"a\":\""+Wa(1)+"\",\"c\":\""+token+"\",\"r\":\"Creator\",\"b\":10,\"k\":\"2026-01-05T12:00:00Z\",\"s\":\"x\"}\n{\"v\":1,\"t\":\"d\",\"c\":\""+token+"\",\"f\":\"Collapsed\",\"k\":\"2026-01-05T12:00:00Z\",\"s\":\"BNB Chain\"}\n");
    m=new AddressMemory(dir,t0.AddDays(1));Check(m.Unproven==1&&m.Damaged==0&&m.Rows==1&&m.FateOf(token,DateTime.MaxValue)==TokenFate.Unknown,"linha provisoria antiga volta a desconhecido");Check(m.Collapse(token,Proof2(known,null)),"e a prova ainda pode entrar depois");m.Save();m=new AddressMemory(dir,t0.AddDays(1));Check(m.FateOf(token,DateTime.MaxValue)==TokenFate.Collapsed&&m.Ends(token).Single().Happened==null,"hora do bloco desconhecida continua desconhecida");
   }finally{Directory.Delete(dir,true);}
   // The clock of the computer was moved between two quotes. The waits are of the counter: no time passed.
   var watch=new FateWatch();double sec=1;for(int i=0;i<9;i++)Check(watch.See("a",5000,0,0,false,t0.AddHours(i),sec+=5)==TokenFate.Unknown,"relogio adiantado nao cria abandono");Check(watch.See("a",5000,0,0,false,t0.AddHours(-3),sec+=1800)==TokenFate.Abandoned,"relogio atrasado nao trava a observacao");
   watch=new FateWatch();watch.See("a",5000,1,1,false,t0,1);for(int i=1;i<5;i++)Check(watch.See("a",1,1,1,false,t0.AddHours(i),1+i*10)==TokenFate.Unknown,"nem esvaziamento");
  }

  // The study of the collapse speaks, the memory of the creators listens. Only two operators that agree may teach it.
  static void WalletCollapse(FakeNet net){
   var w=Scene();var key=new AssetKey(CA,PoolA,Dex);string dir=NewFolder(),path=Path.Combine(dir,"estudos-cadeia","carteiras",AddressMemory.FileName);string other=Wa(900);WalletSetup(w);w.Chain.Off="sem rede";
   Action<string,ReadingState,string,Trust> say=(k,how,text,trust)=>{bool has=how!=ReadingState.Unknown&&how!=ReadingState.Failed;ReadingBoard.Put(key,new StudyReading{Key=k,State=how,Text=has?text:null,Why=has?null:text,Source="no 1",Limits="um operador",Trust=trust,Block=has?(long?)5:null});};
   Func<MainForm,double?> falls=f=>ChainReadings.Past(f.walletMemory,other,Wa(1),null,null,DateTime.UtcNow.AddSeconds(1)).Single(r=>r.Key=="criador_colapsos_n").Value;
   Action<MainForm,Token> quote=(f,t)=>{System.Threading.Thread.Sleep(20);t.Seen=t.Seen.AddSeconds(1);f.HearWallets(new Moment{Kind=MomentKind.Quote,Token=t,Address=CA,Pair=PoolA,Dex=Dex});Steps(f,DateTime.UtcNow,1);};
   try{
    using(var f=OpenWallets(dir)){
     Steps(f,DateTime.UtcNow,1);f.walletMemory.Add(Wa(1),AddressRole.Creator,CA,1,"BNB Chain",DateTime.UtcNow);var t=Safe(Quote(PoolA,1));var began=DateTime.UtcNow;t.Seen=began.AddHours(-1);
     // The quote is of one hour ago and the program learns now: a question about the hour of the quote finds nothing.
     quote(f,t);Check(f.walletMemory.FateOf(CA,DateTime.UtcNow)==TokenFate.Active&&f.walletMemory.FateOf(CA,began.AddTicks(-1))==TokenFate.Unknown,"o desfecho fica com a hora em que foi conhecido, nao com a da cotacao");
     Action<string> clean=what=>{quote(f,t);Check(f.walletMemory.FateOf(CA,DateTime.MaxValue)==TokenFate.Active&&falls(f)==0,what);f.walletMemory.Save();Check(!File.ReadAllText(path).Contains("Collapsed"),what+", nem no arquivo");};
     say("liquidez_colapso",ReadingState.Unknown,"suspeita em verificação",Trust.None);clean("suspeita");
     // As the reviewed version wrote it after the first answer, and as it is written now.
     say("liquidez_colapso",ReadingState.Proven,"colapso confirmado",Trust.Medium);clean("primeiro operador, forma antiga");
     say("liquidez_colapso",ReadingState.Estimated,"queda vista por um operador",Trust.Low);say("colapso_primeira_evidencia_utc",ReadingState.Estimated,History.Text(DateTime.UtcNow),Trust.Low);clean("primeiro operador errado");
     say("liquidez_colapso",ReadingState.Estimated,"operadores discordam",Trust.Low);clean("segundo operador discorda");
     say("liquidez_colapso",ReadingState.Estimated,"confirmação incompleta",Trust.Low);clean("segundo operador nao respondeu");
     say("liquidez_colapso",ReadingState.Failed,"sem resposta",Trust.None);clean("impossivel verificar");
     say("liquidez_colapso",ReadingState.Proven,"negado pela cadeia",Trust.High);clean("negado");
     say("liquidez_colapso",ReadingState.Proven,"queda forte confirmada",Trust.High);clean("queda forte pode ser uma venda grande");
     say("liquidez_colapso",ReadingState.Estimated,"queda vista por um operador",Trust.Low);clean("fechado entre as duas respostas");f.CloseChainStudies();
    }
    ReadingBoard.Reset();Moments.Reset();DateTime known;
    using(var f=OpenWallets(dir)){
     Steps(f,DateTime.UtcNow,1);Check(f.walletMemory.FateOf(CA,DateTime.MaxValue)==TokenFate.Active,"reaberto antes da segunda resposta: continua sem prova");
     // The second operator agrees. The pool is dead and no other quote arrives.
     ReadingBoard.Put(key,Proof2(DateTime.UtcNow,DateTime.UtcNow.AddSeconds(-4)));known=ReadingBoard.Get(key,"colapso_confirmado_utc").KnownAt;Steps(f,DateTime.UtcNow,2);
     Check(f.walletMemory.FateOf(CA,DateTime.MaxValue)==TokenFate.Collapsed&&falls(f)==1,"dois operadores concordam, sem cotacao nova");Check(f.walletMemory.FateOf(CA,known)==TokenFate.Collapsed&&f.walletMemory.FateOf(CA,known.AddTicks(-1))==TokenFate.Active,"conhecido no instante da confirmacao, nunca antes");
     // The liquidity comes back, and a later suspicion is denied: what was proved happened anyway.
     var t=Safe(Quote(PoolA,1));say("liquidez_colapso",ReadingState.Proven,"negado pela cadeia",Trust.High);quote(f,t);Check(f.walletMemory.FateOf(CA,DateTime.MaxValue)==TokenFate.Collapsed,"a recuperacao posterior nao apaga");f.CloseChainStudies();
    }
    // Opened again, the other study writes the same proof with the same hour: one fact, one line.
    ReadingBoard.Reset();Moments.Reset();ReadingBoard.Put(key,Proof2(known,null));using(var f=OpenWallets(dir)){Steps(f,DateTime.UtcNow,3);Check(f.walletMemory.FateOf(CA,known)==TokenFate.Collapsed&&f.walletMemory.FateOf(CA,known.AddTicks(-1))==TokenFate.Active,"a mesma hora depois de reabrir");f.CloseChainStudies();}
    Check(File.ReadAllLines(path).Count(l=>l.Contains("Collapsed"))==1,"um fato, uma linha");
   }finally{WalletReset();}
  }

  static void WalletLaunches(){
   var w=new WalletWorld();Func<string,string> word=a=>a.Substring(2).PadLeft(64,'0');Action<long,int,int> four=(block,who,token)=>w.Chain.Events.Add(new ChainLog{Address=ChainPlaces.FourManager,Block=block,Tx="0x1",Topics=new[]{ChainCollector.FourCreate},Data="0x"+word(Wa(who))+word(Wa(token))+string.Concat(Enumerable.Repeat(new string('0',64),6))});
   four(99500,1,501);four(99700,2,502);w.Chain.Events.Add(new ChainLog{Address=ChainPlaces.OpenFour,Block=99800,Tx="0x2",Topics=new[]{ChainCollector.OpenCreate,"0x"+new string('0',64),ChainPlaces.Topic(Wa(3)),ChainPlaces.Topic(Wa(503))},Data="0x"});w.Chain.Events.Add(new ChainLog{Address=ChainPlaces.FourManager,Block=99900,Tx="0x3",Topics=new[]{ChainCollector.FourCreate},Data="0x12"});
   var next=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);string gap;int asked;var rows=ChainCollector.Launches(w,next,out gap,out asked);Check(rows.Count==3&&gap==null&&asked==3&&rows.Single(r=>r.Token==Wa(503)).Creator==Wa(3),"criacoes das duas plataformas: "+rows.Count+" em "+asked);
   Check(ChainCollector.Launches(w,next,out gap,out asked).Count==0,"nada repetido");w.Chain.Head+=500;four(100200,1,504);rows=ChainCollector.Launches(w,next,out gap,out asked);Check(rows.Single().Token==Wa(504)&&gap==null,"so o que e novo");
   // The program stayed closed for longer than the node keeps: the gap is told, and the reading goes on.
   w.Chain.Head+=50000;four(w.Chain.Head-60,1,505);rows=ChainCollector.Launches(w,next,out gap,out asked);Check(rows.Count==1&&gap!=null&&gap.Contains("sem leitura"),"lacuna dita: "+gap);
   // A failure does not skip blocks.
   w.Chain.Head+=100;four(w.Chain.Head-50,1,506);w.FailAt=w.Calls+1;rows=ChainCollector.Launches(w,next,out gap,out asked);Check(rows.Count==0&&gap!=null,"falhou");Check(ChainCollector.Launches(w,next,out gap,out asked).Count==1,"e leu depois");w.Chain.Fail=AskIssue.Off;Check(ChainCollector.Launches(w,next,out gap,out asked).Count==0&&asked==1,"desligado");
  }

  static void WalletQueueTest(){
   var now=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);Func<int,string,double?,ChainCandidate> make=(n,why,age)=>new ChainCandidate{Asset=new AssetKey(Wa(n),Wa(5000+n),Dex),Why=why,At=now,PoolMinutes=age,Priority=why=="entrada"?StudyPriority.Position:StudyPriority.Background};
   var q=new WalletQueue();q.Offer(make(1,"rejeitado",500),now);q.Offer(make(2,"rejeitado",5),now);q.Offer(make(3,"aprovado",500),now);q.Offer(make(4,"entrada",500),now);Check(q.Next(now).Why=="entrada"&&q.Next(now).Why=="aprovado"&&q.Next(now)==null,"posicao primeiro, depois um por vez");now=now.AddSeconds(46);Check(q.Next(now).PoolMinutes==5,"o que ainda da para ler antes");
   now=now.AddMinutes(11);Check(q.Next(now)==null&&q.Expired==1&&!q.Offer(make(1,"rejeitado",500),now)&&q.Offer(make(1,"aprovado",500),now)&&q.Seen==4,"quem perdeu a vez conta uma vez e so volta por motivo melhor");
   // The same token judged a thousand times is one market. A purchase of a waiting token moves it to the front.
   q=new WalletQueue();for(int i=0;i<1000;i++)q.Offer(make(1,"rejeitado",5),now);Check(q.Seen==1&&q.Waiting==1,"um mercado");q.Offer(make(1,"entrada",5),now);Check(q.Next(now).Priority==StudyPriority.Position,"subiu de prioridade");
   // Without room: the count grows, the list does not, and the least useful one leaves.
   q=new WalletQueue();for(int i=0;i<WalletQueue.Limit+50;i++)q.Offer(make(i,"rejeitado",500),now);Check(q.Waiting==WalletQueue.Limit&&q.NoRoom==50&&q.Offer(make(900,"aprovado",5),now)&&q.Waiting==WalletQueue.Limit&&q.NoRoom==51&&q.Next(now).Why=="aprovado","sem vaga, contado");
   // One dossier that began ends before another begins. A position still goes ahead. Waiting for room is short; a fault waits more each time.
   var c=make(1,"rejeitado",5);q=new WalletQueue();q.Offer(c,now);q.Offer(make(2,"aprovado",5),now);q.Next(now);var x0=q.Next(now.AddSeconds(46));Check(x0==c,"um por vez");c.Progress=new ChainDossier();q.Offer(make(3,"aprovado",5),now);q.Again(c,true,now);Check(q.Next(now.AddSeconds(5))==null&&q.Next(now.AddSeconds(11))==c,"continua o que comecou");q.Again(c,false,now);q.Offer(make(4,"entrada",5),now);Check(q.Next(now.AddSeconds(11)).Why=="entrada"&&q.Next(now.AddSeconds(14))==null&&q.Next(now.AddSeconds(16))==c,"posicao passa na frente");
   q.Offer(make(1,"entrada",5),now);Check(c.Priority==StudyPriority.Position&&!q.Knows(Wa(99)),"comprado durante a leitura: a mesma leitura, com prioridade");
   // The share of an hour ended: only a position is read, and the next hour goes on.
   q=new WalletQueue();q.Spend(WalletQueue.HourQuestions,now);q.Offer(make(1,"aprovado",5),now);q.Offer(make(2,"entrada",5),now);Check(q.Next(now).Why=="entrada"&&q.Next(now)==null&&q.LastHour(now.AddMinutes(61))==0,"cota da hora");var late=make(3,"aprovado",5);late.At=now.AddMinutes(61);q.Offer(late,late.At);Check(q.Next(now.AddMinutes(61))!=null,"hora seguinte");
   q=new WalletQueue();q.Learned(c.Asset.ToString(),now);Check(!q.Offer(make(1,"rejeitado",5),now.AddHours(1))&&q.Offer(make(1,"entrada",5),now.AddHours(1)),"ja lido nao volta, a nao ser por uma posicao");
  }

  static void Steps(MainForm f,DateTime at,int n,int every=46){for(int i=0;i<n;i++){f.WalletTick(at.AddSeconds(i*every));if(f.walletTask!=null)Wait(f.walletTask);Check(!f.walletBusy,"passo terminou");}}
  static WalletWorld walletWorld;static void WalletSetup(WalletWorld w){walletWorld=w;Studies.Use(null);ReadingBoard.Reset();Moments.Reset();}
  static void WalletReset(){SpareChain.Now=SpareChain.None;Studies.Use(null);ReadingBoard.Reset();Moments.Reset();}
  // The window reads the switches when it opens, and its own timer would add steps to the ones of the test.
  static MainForm OpenWallets(string dir,bool on=true){var f=Open(dir);f.chainTimer.Stop();SpareChain.Now=walletWorld;Studies.Use(on?new Dictionary<string,bool>{{Studies.Access,true},{Studies.Buyers,true},{Studies.Creators,true}}:null);return f;}
  static WalletWorld Scene(){long b=WalletWorld.Birth+20;var w=new WalletWorld().Launch();w.Tx(b,Wa(1),1,3,w.Pair,Wa(1),20000000,w.Pair,Wa(2),20000000);w.Buy(b+4,Wa(3),10000000);return w;}

  static void WalletWindow(FakeNet net){
   var w=Scene();var key=new AssetKey(CA,PoolA,Dex);
   try{
    // Off, which is how it comes: nothing is heard, asked or written.
    WalletSetup(w);string dir=NewFolder();using(var f=OpenWallets(dir,false)){f.book=f.books[W];var t=Safe(Quote(PoolA,1));t.Age=8;f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");f.CaptureDecision(t,W,"teste");Steps(f,DateTime.UtcNow,3);Check(w.Calls==0&&ReadingBoard.Count==0&&!Directory.Exists(Path.Combine(dir,"estudos-cadeia","carteiras"))&&!Moments.Listeners.Any(x=>x.Study=="carteiras"),"desligado: zero consultas, zero arquivos");Check(f.WalletText().Contains("Desligado"),"relatorio desligado");}
    // On, with a purchase: the dossier appears, and the wallet of the program is the same as without the study.
    string first=null;foreach(bool on in new[]{false,true}){
     w=Scene();WalletSetup(w);dir=NewFolder();using(var f=OpenWallets(dir,on)){
      if(on)Steps(f,DateTime.UtcNow,1);f.book=f.books[W];var t=Safe(Quote(PoolA,1));t.Age=8;f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");Check(f.BuyCore(t,5,"teste",null,"Momentum"),"compra");var at=DateTime.UtcNow;Steps(f,at,2);string state=State(f);if(!on){first=state;Check(w.Calls==0,"nada consultado");continue;}
      Check(state==first,"o estudo nao muda carteira, posicao nem historico");Check(ReadingBoard.Get(key,"bundle_grupos_n")!=null,"publicou: "+f.WalletText()+" estados "+string.Join(",",f.walletStates.Keys)+" falhas "+f.walletFaults+" "+w.Calls);Check(ReadingBoard.Get(key,"bundle_grupos_n").Value==1&&ReadingBoard.Get(key,"ligadas_saida_pct").Value==0&&ReadingBoard.Get(key,"criador").Text==w.Creator&&ReadingBoard.Get(key,"criador_tokens_n").Value==0,"leituras publicadas");
      // The group sells while the position is open.
      long head=w.Chain.Head;w.Chain.Head+=200;w.Sell(head+100,Wa(1),20000000);w.Sell(head+103,Wa(2),20000000);Steps(f,at.AddSeconds(200),2);Check(ReadingBoard.Get(key,"vendas_coordenadas_n").Value==1&&ReadingBoard.Get(key,"bundle_restante_pct").Value==0&&ReadingBoard.Get(key,"ligadas_saida_pct").Value>0,"vendas durante a posicao");Check(State(f)==first,"e nada foi vendido por isso");
      string text=f.WalletText();Check(text.Contains("completos 1")&&text.Contains("Criadores 2")&&!text.Contains("Desligado"),"relatorio: "+text);string stage=NewFolder();f.WalletExport(stage);string sum=File.ReadAllText(Path.Combine(stage,"carteiras-resumo.txt"));Check(sum.Contains("completos 1")&&!sum.Contains(Wa(1)),"exporta o resumo");Directory.Delete(stage,true);
      // Turned off with the program open: it stops at once.
      Studies.Use(null);int calls=w.Calls;Steps(f,at.AddSeconds(900),2);f.TrackQuotes(new[]{t},"Monitor");Check(w.Calls==calls&&!Moments.Listeners.Any(x=>x.Study=="carteiras"),"desligou na hora");
     }
    }
    // A slow chain never holds the window, and a dead one leaves the reason.
    w=Scene();w.SleepMs=60;WalletSetup(w);using(var f=OpenWallets(NewFolder())){Steps(f,DateTime.UtcNow,1);f.book=f.books[W];var t=Safe(Quote(PoolA,1));t.Age=8;f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");f.CaptureDecision(t,W,"teste");var clock=Stopwatch.StartNew();f.WalletTick(DateTime.UtcNow.AddSeconds(50));long held=clock.ElapsedMilliseconds;for(int i=0;i<50;i++)f.WalletTick(DateTime.UtcNow.AddSeconds(51+i));Check(clock.ElapsedMilliseconds<1500&&f.walletBusy,"a janela nao espera a cadeia: "+held+" ms");Wait(f.walletTask);Check(ReadingBoard.Get(key,"sniper_n")!=null,"terminou depois");}
    w=Scene();w.Chain.Fail=AskIssue.Transient;WalletSetup(w);using(var f=OpenWallets(NewFolder())){Steps(f,DateTime.UtcNow,1);f.book=f.books[W];var t=Safe(Quote(PoolA,1));t.Age=8;f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");f.CaptureDecision(t,W,"teste");var at=DateTime.UtcNow;Steps(f,at,40,60);var r=ReadingBoard.Get(key,"sniper_n");Check(r!=null&&r.State==ReadingState.Failed&&r.Why.Contains("falha simulada"),"motivo da ausencia no quadro");Check(w.Calls<60,"sem insistir: "+w.Calls+" consultas em 40 minutos");}
    w=Scene();w.Chain.Off="cota esgotada";WalletSetup(w);using(var f=OpenWallets(NewFolder())){Steps(f,DateTime.UtcNow,5);Check(w.Calls==0&&f.WalletText().Contains("cota esgotada"),"acesso sem vaga: nenhuma consulta e o motivo na tela");}
   }finally{WalletReset();}
  }

  static void WalletRestart(FakeNet net){
   var w=Scene();var key=new AssetKey(CA,PoolA,Dex);string dir=NewFolder(),mine=Path.Combine(dir,"estudos-cadeia","carteiras");
   try{
    WalletSetup(w);var at=DateTime.UtcNow;using(var f=OpenWallets(dir)){Steps(f,at,1);f.book=f.books[W];var t=Safe(Quote(PoolA,1));t.Age=8;f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");f.CaptureDecision(t,W,"teste");Steps(f,at.AddSeconds(1),2);Check(ReadingBoard.Get(key,"sniper_n").Value==3,"lido");f.CloseChainStudies();}
    Check(File.Exists(Path.Combine(mine,AddressMemory.FileName)),"memoria gravada ao fechar");
    // A crash cut the last line. The program opens again without the network: the readings come back, with the moment in which they were known.
    string day=Directory.GetFiles(mine,"dossies-*.ndjson").Single();var js=new System.Web.Script.Serialization.JavaScriptSerializer();Func<string,string,StudyReading> line=(k,rules)=>new StudyReading{Key=k,Value=1,State=ReadingState.Estimated,Source="x",Limits="x",Rules=rules};File.AppendAllText(day,js.Serialize(new WalletRecord{At=History.Text(DateTime.UtcNow),Ca=key.Address,Pair=key.Pair,Dex=key.Dex,Rows=new List<StudyReading>{line("regra_antiga","B1"),line("regra_atual",ChainAnalysis.Version)}})+"\n{\"At\":\"2026");ReadingBoard.Reset();Moments.Reset();w.Chain.Off="sem rede";int calls=w.Calls;
    using(var f=OpenWallets(dir)){Steps(f,at.AddSeconds(200),1);var r=ReadingBoard.Get(key,"sniper_n");Check(r!=null&&r.Value==3&&r.KnownAt<=at.AddSeconds(60)&&ReadingBoard.At(key,at.AddMinutes(-5)).Count==0,"voltou com a hora original");Check(ReadingBoard.Get(key,"regra_antiga")==null&&ReadingBoard.Get(key,"regra_atual")!=null,"leitura de outra versao das regras nao volta");Check(w.Calls==calls&&f.walletMemory.Tokens(w.Creator,AddressRole.Creator,at.AddDays(1),null).Length==1,"sem consultar de novo, e com a memoria");
     var t=Safe(Quote(PoolA,1));t.Age=8;f.tokens[CA]=t;f.book=f.books[W];f.CaptureDecision(t,W,"teste");Check(f.walletQueue.Waiting==0,"o que ja foi lido nao volta para a fila");}
    // Interrupted in the middle of a dossier: nothing half written, and the next session reads it again.
    w=Scene();w.SleepMs=40;WalletSetup(w);string other=NewFolder();var g=OpenWallets(other);Steps(g,at,1);var q=Safe(Quote(PoolA,1));q.Age=8;g.book=g.books[W];g.tokens[CA]=q;g.TrackQuotes(new[]{q},"Monitor");g.CaptureDecision(q,W,"teste");g.WalletTick(at.AddSeconds(50));Check(g.walletBusy,"lendo");g.closing=true;var running=g.walletTask;g.CloseChainStudies();Wait(running);g.Dispose();Check(ReadingBoard.Get(key,"sniper_n")==null&&Directory.GetFiles(Path.Combine(other,"estudos-cadeia","carteiras"),"dossies-*").Length==0,"dossie interrompido nao e publicado nem gravado");
    w.SleepMs=0;Moments.Reset();using(var f=OpenWallets(other)){Steps(f,at.AddSeconds(300),1);f.book=f.books[W];f.tokens[CA]=q;f.CaptureDecision(q,W,"teste");Steps(f,at.AddSeconds(400),1);Check(ReadingBoard.Get(key,"sniper_n").Value==3,"lido na sessao seguinte");}
    // An open position when the program starts is read, even without a new purchase.
    w=Scene();WalletSetup(w);string held=NewFolder();using(var f=OpenWallets(held,false)){f.Hold(W);}WalletSetup(w);using(var f=OpenWallets(held)){Check(f.books[W].Positions.Count==1,"posicao guardada");Steps(f,DateTime.UtcNow,2);Check(ReadingBoard.Get(key,"bundle_grupos_n")!=null&&ReadingBoard.Get(key,"bundle_grupos_n").Value==1&&ReadingBoard.Get(key,"ligadas_saida_pct")!=null,"posicao que ja estava aberta");}
    // Disk limit: the oldest days leave, today never does.
    string old=NewFolder();for(int i=1;i<=5;i++)File.WriteAllText(Path.Combine(old,"dossies-2026010"+i+".ndjson"),new string('x',1000));PruneWallets(old,DateTime.UtcNow,2500);Check(Directory.GetFiles(old).Select(Path.GetFileName).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(new[]{"dossies-20260104.ndjson","dossies-20260105.ndjson"}),"limite de disco");PruneWallets(old,DateTime.UtcNow,10);Check(Directory.GetFiles(old).Length==1,"o dia de hoje fica");
   }finally{WalletReset();}
  }

  static void WalletCost(){
   // A busy token: 4,000 trades in the first 100 seconds, twelve times more than the first minute of an ordinary one.
   long b=WalletWorld.Birth+20;var w=new WalletWorld().Launch();w.Chain.Head=b+400;w.Chain.LogSpan=5000;var rnd=new Random(7);for(int i=0;i<4000;i++)w.Buy(b+i/18,Wa(100+rnd.Next(1500)),10000+rnd.Next(100000),.01+rnd.NextDouble());
   var clock=Stopwatch.StartNew();var d=Read(w);double all=clock.Elapsed.TotalMilliseconds;Told(d);clock.Restart();for(int i=0;i<5;i++)ChainAnalysis.Build(d.Facts);double build=clock.Elapsed.TotalMilliseconds/5;Check(d.State==DossierState.Done&&d.Requests<=40&&d.Watch.Count<=ChainCollector.MaxWatch&&d.Facts.Signers.Count<=ChainCollector.MaxTx+2,"limites de um token movimentado: "+d.Requests+" consultas");Check(build<3000,"analise em "+build+" ms");
   GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();var keep=new List<ChainDossier>();long was=GC.GetTotalMemory(true);keep.Add(Read(w));keep.Add(Read(w));long size=(GC.GetTotalMemory(true)-was)/2;GC.KeepAlive(keep);Check(size<12000000,"memoria de um dossie: "+size);
   string dir=NewFolder();var rows=ChainReadings.Of(d);var js=new System.Web.Script.Serialization.JavaScriptSerializer();long line=Encoding.UTF8.GetByteCount(js.Serialize(new WalletRecord{At=History.Text(DateTime.UtcNow),Ca=w.Token,Pair=w.Pair,Rows=rows}));Directory.Delete(dir,true);Check(line<20000,"linha no disco: "+line);
   var small=Scene();var one=Read(small);Console.WriteLine("  token comum: "+one.Requests+" consultas. Movimentado ("+d.Facts.Moves.Count+" transferencias): "+d.Requests+" consultas, "+all.ToString("0")+" ms com a cadeia falsa, "+build.ToString("0")+" ms por analise, "+size/1024+" KB na memoria. Cada dossie: "+line+" bytes no disco.");
   // A listener that is called for every quote must cost almost nothing.
   using(var f=OpenWallets(NewFolder())){try{WalletSetup(small);var t=Safe(Quote(PoolA,1));clock.Restart();for(int i=0;i<2000;i++)f.HearWallets(new Moment{Kind=MomentKind.Quote,Token=t,Address=CA,Pair=PoolA,Dex=Dex,At=DateTime.UtcNow});for(int i=0;i<2000;i++)f.HearWallets(new Moment{Kind=MomentKind.Refusal,Token=t,Address=CA,Pair=PoolA,Dex=Dex,At=DateTime.UtcNow});double us=clock.Elapsed.TotalMilliseconds*1000/4000;Console.WriteLine("  escuta: "+us.ToString("0.0")+" us por momento");Check(us<1000,"escuta leve: "+us);}finally{WalletReset();}}
  }
 }
}
