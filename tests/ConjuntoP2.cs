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
  public readonly Dictionary<string,NetTrader> Desk=new Dictionary<string,NetTrader>();public readonly Dictionary<string,double> Start=new Dictionary<string,double>();public readonly HashSet<string> Down=new HashSet<string>(),Bought=new HashSet<string>();public readonly List<object> Facts=new List<object>();public readonly PostKeeper Record;public string AuditDown;public bool Cheap=true;readonly string folder;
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
   // 0.1 gwei instead of the 2 of the invented node: at 2 gwei no purchase of US$ 5 is possible in Ethereum.
   var r=Tri.Ask(a);if(Cheap&&r.Text!=null&&host=="custo.exemplo.org")r.Text=r.Text.Replace("0x77359400","0x5f5e100").Replace("0x3b9aca00","0x5f5e100");if(r.Text!=null&&host==NetAccess.DexHost)r.Text=Busy(r.Text);return r;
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
 public partial class MainForm {
  static partial void JointP2(Dictionary<string,Action> to,FakeNet net){to.Add("p2 conjunto ciclo",JointCycle);to.Add("p2 conjunto recusa",JointRefuse);to.Add("p2 conjunto isolamento",JointApart);to.Add("p2 conjunto custo",JointCost);}
  static void Joint(Action<JointWorld> test){P2Clean();string d=Desk2Folder();try{test(new JointWorld(d));Check(TradeFeed.Refused==0,"nenhum fato malformado: "+TradeFeed.LastFlaw);}finally{NetBook.Broken=null;Studies.Use(null);P2Clean();try{Directory.Delete(d,true);}catch(Exception){}}}

  // Found, audited, bought, sold in part, sold at the end and recorded, in the two networks at the same time.
  static void JointCycle(){Joint(w=>{
   string S=Chains.Solana,E=Chains.Ethereum;var both=StudiesP2.Networks;w.Run(1800,()=>both.All(c=>w.Desk[c].View().Held.Any()));
   foreach(var c in both){
    Check(w.Desk[c].View().Held.Length==1,"comprou: "+w.Said(c));var e=w.Entries(c).Single();int yes=((SafetyDesk)NetDesks.Safety).Totals(c).Approved;Check(e.Asset.Equals(TriWorld.Key(w.Pool[c]))&&e.Spent==5&&yes>0,"a compra e do mercado achado e auditado: "+c+" "+e.Spent+" "+yes);
    Check(e.Price>w.Pool[c].Price*.97&&e.Price<w.Pool[c].Price*1.03,"ao preco do mercado: "+e.Price+" "+w.Pool[c].Price);Check(Math.Abs(w.Desk[c].Book.Cash-295)<1e-9,"o caixa e o da propria rede");
   }
   foreach(var c in both)w.Price(c,2.4);w.Run(120,()=>both.All(c=>w.Sales(c).Length>0));foreach(var c in both)Check(w.Sales(c).Length==1&&!w.Sales(c)[0].Final,"alvo vende uma parte: "+w.Said(c));
   // Closed and opened in the middle of the position.
   foreach(var c in both){double cash=w.Desk[c].Book.Cash;w.Open(c);w.Desk[c].ExitStep();Check(w.Desk[c].Book.Cash==cash&&w.Desk[c].View().Held.Length==1,"a posicao volta depois de reabrir: "+c);}
   foreach(var c in both)w.Price(c,1.5);w.Run(180,()=>both.All(c=>!w.Desk[c].View().Held.Any()));
   foreach(var c in both){
    var s=w.Sales(c);Check(s.Length==2&&s[1].Final&&w.Entries(c).Select(x=>x.PositionId).Distinct().Count()==1,"o trailing vende o resto, e nao ha outra compra: "+w.Said(c)+" "+w.Entries(c).Length+" "+string.Join("; ",s.Select(x=>x.Reason+" "+x.Final+" "+x.Pnl)));double cash=w.Desk[c].Book.Cash;Near(300-5+s.Sum(x=>x.Received),cash,"o caixa e a soma das operacoes: "+c);
   }
   w.Run(600);w.Record.Turn(true);foreach(var c in both){var one=w.Record.Of(c).Cases().Single();Near(one.Net.Value,w.Desk[c].Book.Cash-300,"o registro tem o resultado da carteira: "+c);Check(one.Closed.HasValue&&one.Readings>=2&&one.BestGross>50&&one.Pair==w.Pool[c].Pair,"trilha do registro: "+one.Readings+" "+one.BestGross);}
   Check(w.Tri.Count(a=>a.Study==StudiesP2.After)>=5,"o preco depois da venda foi seguido");Check(w.Entries(S)[0].Cohort!=w.Entries(E)[0].Cohort,"cada rede na sua coorte");
  });}

  // The contract that the audit refuses, and the one that it could not read, are never bought.
  static void JointRefuse(){Joint(w=>{
   w.Safe[Chains.Solana].MintInfo["freezeAuthority"]=NetWorld.Sol(77);w.AuditDown=Chains.Ethereum;w.Run(1500);
   foreach(var c in StudiesP2.Networks){Check(w.Entries(c).Length==0&&!w.Desk[c].View().Held.Any()&&w.Desk[c].Book.Cash==300,"nada comprado: "+c);var v=NetDesks.Safety.Last(TriWorld.Key(w.Pool[c]));Check(v!=null&&v.State==(c==Chains.Solana?SafetyState.Refused:SafetyState.Waiting),"o motivo e da auditoria: "+(v==null?w.Said(c):v.State.ToString()));}
   var no=w.Of<TradeRefusal>(Chains.Solana,x=>x.Asset.Chain);Check(no.Any(x=>x.Reasons.Any(y=>y.Kind==RefusalKind.Safety))&&no.All(x=>x.Audited!=true),"a recusa foi registrada: "+w.Said(Chains.Solana)+" "+string.Join("; ",no.Select(x=>string.Join(",",x.Reasons.Select(y=>y.Text))+" "+x.Audited)));w.Record.Turn(true);Check(w.Record.Of(Chains.Solana).Refusals().Length>0,"e esta no registro");
  });}

  // When the gas makes the purchase useless, the approved contract is not bought, and the other network goes on.
  static void JointCost(){Joint(w=>{w.Cheap=false;w.Run(1500);string E=Chains.Ethereum;Check(w.Entries(E).Length==0&&w.Desk[E].Book.Cash==300&&w.Desk[E].View().Reasons.Any(x=>x.Key.StartsWith("Custo de ida e volta")),"gas alto: "+w.Said(E));Check(w.Entries(Chains.Solana).Length==1,"a Solana nao depende do gas da Ethereum: "+w.Said(Chains.Solana));});}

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
 }
}
