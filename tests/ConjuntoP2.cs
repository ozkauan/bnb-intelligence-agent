using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The four parts of round P2 together: the real scanner, the real audit, the real cycle and the real record, in the two networks at once. Only the internet and the clock are invented.
 // The market is TriWorld and the contracts are SafeWorld, one for each network. Quiet = no network receives an answer from that host.
 sealed class JointWorld:ISpareWeb {
  public readonly TriWorld Tri=new TriWorld();public readonly Dictionary<string,SafeWorld> Safe=new Dictionary<string,SafeWorld>();public readonly Dictionary<string,NetWorld.Pool> Pool=new Dictionary<string,NetWorld.Pool>();public readonly Dictionary<string,NetScanner> Scan=new Dictionary<string,NetScanner>();
  public readonly Dictionary<string,NetTrader> Desk=new Dictionary<string,NetTrader>();public readonly Dictionary<string,double> Start=new Dictionary<string,double>();public readonly HashSet<string> Down=new HashSet<string>(),Bought=new HashSet<string>();public readonly List<object> Facts=new List<object>();public readonly PostKeeper Record;public string AuditDown;public double Gwei=.1;readonly string folder;
  static readonly double[] Shape={1,1.03,1.01,1.05,1.02,1.08,1.05,1.12,1.07,1.16,1.1,1.2,1.15};
  public JointWorld(string folder){
   this.folder=folder;SpareWeb.Now=this;Tri.W.Now=new DateTime(2026,12,1,12,0,0,DateTimeKind.Utc);Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.Ethereum,true},{StudiesP2.After,true}});
   NetDesks.Safety=new SafetyDesk(c=>Path.Combine(folder,"seguranca",c),SafeWorld.Nodes,()=>Tri.Now);Record=new PostKeeper(Path.Combine(folder,"registro"),StudiesP2.Networks){Clock=()=>Tri.Now,Zone=TimeZoneInfo.Utc};TradeFeed.Listen("registro",Record.Hear);TradeFeed.Listen("teste",Facts.Add);
   foreach(var c in StudiesP2.Networks){
    var p=Tri.Add(c,1000,null,.002,60000);Pool[c]=p;Start[c]=p.Price;p.Born=Tri.Now.AddMinutes(-20);var s=new SafeWorld();if(c==Chains.Solana){s.Mint=p.Token;s.PoolKey=p.Pair;}else{s.Coin=p.Token;s.Pair=p.Pair;}s.As("V2");s.Change=Clocked;Safe[c]=s;
    Scan[c]=Tri.Open(c,Path.Combine(folder,"scanner",c));NetDesks.Register(Scan[c]);Open(c);
   }
  }
  // The same folder again = the program was closed and opened.
  public void Open(string c){var info=Chains.Find(c);var access=new NetAccess(info,StudiesP2.Positions,SafeCost(c),()=>Tri.Seconds,()=>Tri.Now);var a=c==Chains.Solana?(NetAdapter)new SolanaAdapter(access):new EthereumAdapter(access);Desk[c]=new NetTrader(c,Path.Combine(folder,"carteira",c),"teste",NetRules.For(c),a.Cost,()=>Tri.Now,()=>Tri.Seconds);}
  static NetNode[] SafeCost(string c){return new[]{new NetNode("Nó de custo","https://custo.exemplo.org",20,300,60)};}
  object Clocked(string method,string target,object answer){var d=answer as Dictionary<string,object>;if(method=="eth_getBlockByNumber"&&d!=null)d["timestamp"]="0x"+((long)(Tri.Now.AddSeconds(-5)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds).ToString("x");return answer;}
  public string Refusal(WebAsk a){return null;}
  public WebAnswer Ask(WebAsk a){
   string host=new Uri(a.Url).Host;if(Down.Contains(a.Chain))return Late(TriWorld.Fails(AskIssue.Transient,"rede fora do ar"));
   if(host.EndsWith("goplus.com")||host==SafetySources.GoPlus||host==SafetySources.Honeypot||host=="sol.exemplo.org"||host=="eth.exemplo.org")return AuditDown==a.Chain?Late(TriWorld.Fails(AskIssue.Transient,"auditoria fora do ar")):Late(Safe[a.Chain].Web.Ask(a));
   // The price of the gas that the test chooses, instead of the 2 gwei of the invented node.
   var r=Tri.Ask(a);if(r.Text!=null&&host=="custo.exemplo.org"){string gas="0x"+((long)(Gwei*1e9)).ToString("x");r.Text=r.Text.Replace("0x77359400",gas).Replace("0x3b9aca00",gas);}if(r.Text!=null&&host==NetAccess.DexHost)r.Text=Busy(r.Text);return r;
  }
  WebAnswer Late(WebAnswer r){r.AskedAt=r.ReceivedAt=Tri.Now;return r;}
  // The market of the test has buyers.
  static string Busy(string text){var j=SpareWeb.Json(text);var d=j as Dictionary<string,object>;var rows=(d==null?j:d.ContainsKey("pairs")?d["pairs"]:null) as object[];if(rows==null)return text;foreach(var x in rows.OfType<Dictionary<string,object>>().Where(x=>x.ContainsKey("txns"))){var v=(Dictionary<string,object>)x["volume"];v["m5"]=12000+Convert.ToDouble(v["m5"]);x["txns"]=NetWorld.Obj("m5",NetWorld.Obj("buys",100,"sells",20));x["priceChange"]=NetWorld.Obj("m5",25);x["marketCap"]=200000;}return NetWorld.Json(j);}
  public void Price(string c,double times){var p=Pool[c];double was=p.Price;p.Price=Start[c]*times;p.Native*=p.Price/was;}
  // One second at a time, in the rhythm of the window: scan each 5 s, prices of the positions each 2 s, purchases each 4 s, sales each 5 s.
  public void Run(double seconds,Func<bool> until=null){
   for(double end=Tri.Seconds+seconds;Tri.Seconds<end&&(until==null||!until());Tri.W.Pass(1)){long t=(long)Tri.Seconds;foreach(var c in StudiesP2.Networks){
     if(!Bought.Contains(c)&&!Desk[c].View().Held.Any())Price(c,(t/60<Shape.Length?Shape[t/60]:1.16+.01*(t/60-Shape.Length))*(1+.006*Math.Sin(t*1.7+t/60*2.3)));if(t%2==0)Scan[c].Exits();if(t%5==0)Scan[c].Step(true);if(t%4==0)Desk[c].EntryStep(true);if(t%5==1)Desk[c].ExitStep();if(Desk[c].View().Held.Any())Bought.Add(c);}
    if(t%5==0)Record.Turn(false);}
  }
  public T[] Of<T>(string c,Func<T,string> chain){return Facts.OfType<T>().Where(x=>chain(x)==c).ToArray();}
  public TradeEntry[] Entries(string c){return Of<TradeEntry>(c,x=>x.Asset.Chain);}public TradeSale[] Sales(string c){return Of<TradeSale>(c,x=>x.Chain);}
  public string Said(string c){var v=Desk[c].View();return c+": "+v.State+" | "+string.Join("; ",v.Reasons.Select(x=>x.Key+" "+x.Value))+" | "+Scan[c].Health().LastFault;}
 }
 // Only for the proof with the real internet. The market, the price, the depth, the sales and the time are the real ones. What makes a market interesting (age, volume, rise and purchases) is written here, so that one purchase happens and its path can be seen.
 // The result of these purchases says nothing about the strategy, and never enters the data of the program.
 sealed class ProofScan:INetScanner {
  readonly NetScanner s;public ProofScan(NetScanner s){this.s=s;}public string Chain{get{return s.Chain;}}public string Rules{get{return "PROVA-"+s.Rules;}}
  static NetQuote Busy(NetQuote q,double volume){if(q==null)return null;var c=q.Copy();c.Volume5=volume;c.Change5=25;c.Buys5=q.Sells5.HasValue?q.Sells5*5+20:null;c.Cap=200000;return c;}
  static NetPrice Busy(NetPrice p){return p==null||p.Quote==null?p:new NetPrice{Quote=Busy(p.Quote,12000),Price=p.Price,At=p.At,Origin=p.Origin,Why=p.Why};}
  public NetSeen[] Candidates(){return s.Candidates().Select(x=>new NetSeen{Key=x.Key,Quote=Busy(x.Quote,12000),Discovered=x.Discovered,Created=DateTime.UtcNow.AddMinutes(-30),From=x.From,Why=x.Why,KnownMoney=x.KnownMoney,Series=x.Series.Select(q=>Busy(q,10000)).ToArray()}).ToArray();}
  public void Hold(AssetKey[] keys){s.Hold(keys);}public void Follow(AssetKey key,DateTime until,bool sold=false){s.Follow(key,until,sold);}public NetPrice Price(AssetKey k){return Busy(s.Price(k));}public NetPrice Fresh(AssetKey k){return Busy(s.Fresh(k));}public NetPrice Cross(AssetKey k){return s.Cross(k);}public NetHealth Health(){return s.Health();}
 }
 // The real audit answers and is written. In Ethereum its answer is replaced by an approval without taxes, because almost no contract passes there: this proves prices, costs and sales, and not the audit.
 sealed class ProofSafe:ISafetyDesk {
  readonly SafetyDesk real;readonly Action<string> say;readonly HashSet<string> told=new HashSet<string>();public ProofSafe(SafetyDesk real,Action<string> say){this.real=real;this.say=say;}public string RulesOf(string c){return "PROVA-"+real.RulesOf(c);}
  SafetyVerdict Stand(SafetyVerdict v,AssetKey k){if(v==null)return null;lock(told)if(told.Add(k+"|"+v.State))say("auditoria real de "+k.Chain+" "+k.Address+": "+SafetyDesk.StateName(v.State)+" | "+string.Join("; ",v.Reasons.Take(4)));if(k.Chain!=Chains.Ethereum||v.State==SafetyState.Approved)return v;var now=DateTime.UtcNow;return new SafetyVerdict{Asset=k,State=SafetyState.Approved,Rules=RulesOf(k.Chain),KnownAt=now,ExpiresAt=now.AddMinutes(5),BuyTaxPct=0,SellTaxPct=0,Checks=new[]{new SafetyCheck{Key="suposta",Title="Auditoria suposta para a prova",State=SafetyMark.Passed,KnownAt=now}}};}
  public SafetyVerdict Audit(AssetKey k,NetQuote q,StudyPriority p){return Stand(real.Audit(k,q,p),k);}public SafetyVerdict Last(AssetKey k){return Stand(real.Last(k),k);}
 }
 public partial class MainForm {
  static partial void JointP2(Dictionary<string,Action> to,FakeNet net){to.Add("p2 conjunto ciclo",JointCycle);to.Add("p2 conjunto recusa",JointRefuse);to.Add("p2 conjunto isolamento",JointApart);to.Add("p2 conjunto custo",JointCost);}
  static void Joint(Action<JointWorld> test){P2Clean();string d=Desk2Folder();try{test(new JointWorld(d));Check(TradeFeed.Refused==0,"nenhum fato malformado: "+TradeFeed.LastFlaw);}finally{NetBook.Broken=null;Studies.Use(null);P2Clean();try{Directory.Delete(d,true);}catch(Exception){}}}

  // Found, audited, bought, sold in part, sold at the end and recorded, in the two networks at the same time.
  static void JointCycle(){Joint(w=>{
   string S=Chains.Solana,E=Chains.Ethereum;var both=StudiesP2.Networks;w.Run(1800,()=>both.All(c=>w.Desk[c].View().Held.Any()));
   foreach(var c in both){
    Check(w.Desk[c].View().Held.Length==1,"comprou: "+w.Said(c));var e=w.Entries(c).Single();int yes=((SafetyDesk)NetDesks.Safety).Totals(c).Approved;Check(e.Asset.Equals(TriWorld.Key(w.Pool[c]))&&e.Spent==NetRules.For(c).Entry&&yes>0,"a compra e do mercado achado e auditado: "+c+" "+e.Spent+" "+yes);
    Check(e.Price>w.Pool[c].Price*.97&&e.Price<w.Pool[c].Price*1.03,"ao preco do mercado: "+e.Price+" "+w.Pool[c].Price);Check(Math.Abs(w.Desk[c].Book.Cash-(NetRules.For(c).Start-NetRules.For(c).Entry))<1e-9,"o caixa e o da propria rede");
   }
   foreach(var c in both)w.Price(c,2.4);w.Run(120,()=>both.All(c=>w.Sales(c).Length>0));foreach(var c in both)Check(w.Sales(c).Length==1&&!w.Sales(c)[0].Final,"alvo vende uma parte: "+w.Said(c));
   // Closed and opened in the middle of the position.
   foreach(var c in both){double cash=w.Desk[c].Book.Cash;w.Open(c);w.Desk[c].ExitStep();Check(w.Desk[c].Book.Cash==cash&&w.Desk[c].View().Held.Length==1,"a posicao volta depois de reabrir: "+c);}
   foreach(var c in both)w.Price(c,1.5);w.Run(180,()=>both.All(c=>!w.Desk[c].View().Held.Any()));
   foreach(var c in both){
    var s=w.Sales(c);Check(s.Length==2&&s[1].Final&&w.Entries(c).Select(x=>x.PositionId).Distinct().Count()==1,"o trailing vende o resto, e nao ha outra compra: "+w.Said(c)+" "+w.Entries(c).Length+" "+string.Join("; ",s.Select(x=>x.Reason+" "+x.Final+" "+x.Pnl)));double cash=w.Desk[c].Book.Cash;Near(NetRules.For(c).Start-NetRules.For(c).Entry+s.Sum(x=>x.Received),cash,"o caixa e a soma das operacoes: "+c);
   }
   w.Run(600);w.Record.Turn(true);foreach(var c in both){var one=w.Record.Of(c).Cases().Single();Near(one.Net.Value,w.Desk[c].Book.Cash-NetRules.For(c).Start,"o registro tem o resultado da carteira: "+c);Check(one.Closed.HasValue&&one.Readings>=2&&one.BestGross>50&&one.Pair==w.Pool[c].Pair,"trilha do registro: "+one.Readings+" "+one.BestGross);}
   Check(w.Tri.Count(a=>a.Study==StudiesP2.After)>=5,"o preco depois da venda foi seguido");Check(w.Entries(S)[0].Cohort!=w.Entries(E)[0].Cohort,"cada rede na sua coorte");
  });}

  // The contract that the audit refuses, and the one that it could not read, are never bought.
  static void JointRefuse(){Joint(w=>{
   w.Safe[Chains.Solana].MintInfo["freezeAuthority"]=NetWorld.Sol(77);w.AuditDown=Chains.Ethereum;w.Run(1500);
   foreach(var c in StudiesP2.Networks){Check(w.Entries(c).Length==0&&!w.Desk[c].View().Held.Any()&&w.Desk[c].Book.Cash==NetRules.For(c).Start,"nada comprado: "+c);var v=NetDesks.Safety.Last(TriWorld.Key(w.Pool[c]));Check(v!=null&&v.State==(c==Chains.Solana?SafetyState.Refused:SafetyState.Waiting),"o motivo e da auditoria: "+(v==null?w.Said(c):v.State.ToString()));}
   var no=w.Of<TradeRefusal>(Chains.Solana,x=>x.Asset.Chain);Check(no.Any(x=>x.Reasons.Any(y=>y.Kind==RefusalKind.Safety))&&no.All(x=>x.Audited!=true),"a recusa foi registrada: "+w.Said(Chains.Solana)+" "+string.Join("; ",no.Select(x=>string.Join(",",x.Reasons.Select(y=>y.Text))+" "+x.Audited)));w.Record.Turn(true);Check(w.Record.Of(Chains.Solana).Refusals().Length>0,"e esta no registro");
  });}

  // When the gas makes the purchase useless, the approved contract is not bought, and the other network goes on.
  static void JointCost(){Joint(w=>{w.Gwei=10;w.Run(1500);string E=Chains.Ethereum;Check(w.Entries(E).Length==0&&w.Desk[E].Book.Cash==1500&&w.Desk[E].View().Reasons.Any(x=>x.Key.StartsWith("Custo de ida e volta")),"gas alto: "+w.Said(E));Check(w.Entries(Chains.Solana).Length==1,"a Solana nao depende do gas da Ethereum: "+w.Said(Chains.Solana));});
   // At 2 gwei the order of US$ 25 is bought. The same candidate, with the same quote, report and gas, is refused at US$ 5: this is what the control in Shadow compares.
   Joint(w=>{w.Gwei=2;var told=new List<DeskWeigh>();DeskFeed.Listen("teste",x=>told.Add(x));w.Run(1500);string E=Chains.Ethereum;Check(w.Entries(E).Length==1&&w.Entries(E)[0].Spent==25,"US$ 25 a 2 gwei: "+w.Said(E));
    var b=told.Single(x=>x.Chain==E&&x.Step==DeskWeigh.Bought);var small=NetRules.Control(E);double? big=NetMath.RoundTripPct(b.Rules.Entry,b.Quote,b.Safety.BuyTaxPct,b.Safety.SellTaxPct,b.Charge,b.Rules.SlipPct),five=NetMath.RoundTripPct(small.Entry,b.Quote,b.Safety.BuyTaxPct,b.Safety.SellTaxPct,b.Charge,small.SlipPct);
    Check(big<b.Rules.Stop&&!(five<small.Stop),"o mesmo candidato so cabe no tamanho maior: "+big+" e "+five);Check(told.Any(x=>x.Chain==E&&x.Step==DeskWeigh.Judged&&x.At<=b.At&&x.Seen.Key.Equals(b.Seen.Key))&&b.Gates.Length==0&&b.Cohort==w.Desk[E].Cohort,"avaliado antes de comprado, na coorte da carteira");});}

  // One network falls with a position open. The other one buys and sells, and nothing is sold without a price.
  static void JointApart(){Joint(w=>{
   string S=Chains.Solana,E=Chains.Ethereum;w.Run(1800,()=>w.Desk[S].View().Held.Any()&&w.Desk[E].View().Held.Any());foreach(var c in StudiesP2.Networks)Check(w.Desk[c].View().Held.Length==1,"comprou: "+w.Said(c));
   w.Down.Add(S);foreach(var c in StudiesP2.Networks)w.Price(c,.5);w.Run(240);Check(w.Sales(E).Length==1&&w.Sales(E)[0].Final&&w.Sales(E)[0].Pnl<0,"a Ethereum vende no stop: "+w.Said(E));Check(w.Sales(S).Length==0&&w.Desk[S].View().Held.Length==1&&w.Desk[S].Book.Cash==295,"sem preco, a Solana nao inventa uma venda");
   w.Down.Clear();w.Run(400,()=>w.Sales(S).Length>0);Check(w.Sales(S).Length==1&&w.Sales(S)[0].Final&&w.Sales(S)[0].Pnl<0,"a rede volta, e o stop sai no preco de agora: "+w.Said(S));Check(w.Sales(S)[0].Price<w.Start[S]*.6,"e nao no preco de antes");
  });}

  // Testes.exe --rede-real <minutes>: the whole program, in the data folder of this user (run it with a profile of its own), with the real internet, the three networks on, in Paper Mode. It is not part of the suite, which never leaves the computer. Nothing is loosened here: with no approved market, nothing is bought.
  internal static void RealNetworks(double minutes){
   ServicePointManager.DefaultConnectionLimit=32;ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
   using(var f=new MainForm()){
    f.Show();f.DeskAll();var clock=System.Diagnostics.Stopwatch.StartNew();double next=0;while(clock.Elapsed.TotalMinutes<minutes){
     Application.DoEvents();System.Threading.Thread.Sleep(15);if(clock.Elapsed.TotalSeconds<next)continue;next+=30;Console.WriteLine("== "+clock.Elapsed.TotalSeconds.ToString("F0")+"s  BNB: caixa "+f.books[W].Cash.ToString("F2")+", tokens "+f.tokens.Count+", posicoes "+f.books[W].Positions.Count);
     foreach(var w in f.desks){var v=w.Trader.View();var h=NetDesks.Scanner(w.Trader.Chain).Health();Console.WriteLine("  "+w.Trader.Chain+": "+v.State+", caixa "+w.Trader.Book.Cash.ToString("F2")+", posicoes "+v.Held.Length+", falhas "+w.Faults+" | "+string.Join(", ",v.Funnel.Select(x=>x.Key+" "+x.Value))+" | "+string.Join("; ",v.Reasons.Take(6).Select(x=>x.Key+" "+x.Value))+" | scanner "+h.State+", "+h.PerMinute+"/min, "+h.LastFault);
      foreach(var x in v.Held)Console.WriteLine("    "+x.Position.Symbol+" custo "+x.Position.Spent+" entrada "+x.Position.EntryPrice);}
    }
    foreach(var r in f.ChainReports().Where(r=>r.Front!=null&&r.Front.StartsWith("P2")))Console.WriteLine("-- "+r.Front+" "+r.Title+"\n"+r.Text);Console.WriteLine("falhas de fatos: "+TradeFeed.Refused+" "+TradeFeed.LastFlaw);f.closing=true;
   }
  }

  // Testes.exe --prova-ciclo <folder> <minutes>: see ProofScan. Positions last at most eight minutes, so that the sales are seen too.
  internal static void ProofCycle(string to,double minutes){
   ServicePointManager.DefaultConnectionLimit=32;ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;Directory.CreateDirectory(to);DiagnosticsLog.Init(Path.Combine(to,"registros"));var clock=System.Diagnostics.Stopwatch.StartNew();Action<string> say=x=>{lock(clock)Console.WriteLine(clock.Elapsed.TotalSeconds.ToString("F0")+"s "+x);};
   Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.Ethereum,true},{StudiesP2.After,true}});Func<double> mono=()=>clock.Elapsed.TotalSeconds;var radar=new NetRadar(StudiesP2.Networks,mono);NetDesks.Safety=new ProofSafe(new SafetyDesk(c=>Path.Combine(to,"seguranca",c)),say);
   var record=new PostKeeper(Path.Combine(to,"registro"),StudiesP2.Networks);TradeFeed.Listen("registro",record.Hear);
   TradeFeed.Listen("prova",x=>{var e=x as TradeEntry;var m=x as TradeMark;var v=x as TradeSale;if(e!=null)say("COMPRA "+e.Asset+" preco "+e.Price+" gasto "+e.Spent+" quantidade "+e.Quantity+" liquidez "+e.Liquidity+" custos "+NetWorld.Json(e.Costs));if(v!=null)say("VENDA "+v.Chain+" "+v.Reason+" final "+v.Final+" preco "+v.Price+" recebido "+v.Received+" resultado "+v.Pnl+" custos "+NetWorld.Json(v.Costs));if(m!=null)say("marca "+m.Asset.Chain+" "+NetWorld.Json(m));});
   var turns=new List<NetTurns>();var desks=new List<NetTrader>();bool end=false;var threads=new List<System.Threading.Thread>();
   foreach(var c in StudiesP2.Networks){
    var scan=new NetScanner(c,radar,Path.Combine(to,"scanner",c),null,mono);NetDesks.Register(new ProofScan(scan));var t=new NetTurns(scan,()=>true,(w,e)=>say("FALHA "+w+": "+e));turns.Add(t);var rules=NetRules.For(c);rules.MaxMinutes=8;rules.MaxPositions=2;var desk=new NetTrader(c,Path.Combine(to,"carteira",c),"prova",rules,DeskCost(c),null,mono);desks.Add(desk);
    foreach(var job in new[]{Tuple.Create(4000,(Action)(()=>desk.EntryStep(clock.Elapsed.TotalMinutes<minutes-10))),Tuple.Create(5000,(Action)(()=>desk.ExitStep()))}){var j=job;var th=new System.Threading.Thread(()=>{while(!end){try{j.Item2();}catch(Exception e){say("FALHA ciclo: "+e);}System.Threading.Thread.Sleep(j.Item1);}}){IsBackground=true};threads.Add(th);th.Start();}
   }
   double next=0;while(clock.Elapsed.TotalMinutes<minutes){foreach(var t in turns)t.Wake(true);record.Turn(false);System.Threading.Thread.Sleep(1000);if(clock.Elapsed.TotalSeconds<next)continue;next+=60;foreach(var d in desks){var v=d.View();say(d.Chain+": "+v.State+", caixa "+d.Book.Cash.ToString("F4")+", posicoes "+v.Held.Length+" | "+string.Join("; ",v.Reasons.Take(5).Select(x=>x.Key+" "+x.Value)));}}
   end=true;foreach(var t in threads)t.Join(30000);foreach(var t in turns)t.Stop();record.Turn(true);foreach(var d in desks){var cases=record.Of(d.Chain).Cases();say(d.Chain+" fim: caixa "+d.Book.Cash.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+", abertas "+d.Book.Positions.Count+", no registro "+cases.Length+", soma do registro "+cases.Sum(x=>x.Net??0).ToString("R",System.Globalization.CultureInfo.InvariantCulture)+", falhas "+turns.Sum(t=>t.Faults));}
   DiagnosticsLog.Close();
  }
 }
}
