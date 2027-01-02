using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // The nine defects that the independent review of round P2 found in commit 9b24506. Each group fails there. Nothing here asks the internet.
 public partial class MainForm {
  static partial void ReviewP2(Dictionary<string,Action> to){
   to.Add("p2 revisao drenado",ReviewDrain);to.Add("p2 revisao disco",ReviewDisk);to.Add("p2 revisao pico",ReviewPeak);to.Add("p2 revisao isolada",ReviewStuck);to.Add("p2 revisao reabrir",ReviewReopen);
   to.Add("p2 revisao vagas",ReviewRoom);to.Add("p2 revisao vendido com fila",ReviewBusyTrail);to.Add("p2 revisao fila",ReviewQueue);to.Add("p2 revisao relogio",ReviewClock);to.Add("p2 revisao vazio",ReviewEmpty);to.Add("p2 revisao bloqueio",ReviewHold);
   to.Add("p2 revisao carteira nao lida",ReviewUnread);to.Add("p2 revisao limite com imposto",ReviewLimitTax);to.Add("p2 revisao custo bloqueada",ReviewStuckCost);to.Add("p2 revisao caminho",ReviewPath);
  }
  // Third review (01/01/2027). A wallet that cannot be read shows nothing known: not the money of the beginning, and not zero.
  static void ReviewUnread(){
   Desk2((d,f)=>{var w=new DeskWorld(Chains.Ethereum,d,f);w.Buy();w.Desk.Stop();using(new FileStream(Path.Combine(d,NetBook.Name),FileMode.Open,FileAccess.ReadWrite,FileShare.None)){w.Open();w.Desk.ExitStep();var v=w.Desk.View();Check(v.Unread&&!v.Cash.HasValue&&!v.Equity.HasValue&&!v.Realized.HasValue&&!v.Paid.HasValue&&v.Start==1500,"livro ocupado: "+v.Cash);Check(!DeskMoney(v).Any(char.IsDigit),"nenhum numero no texto: "+DeskMoney(v));}
    for(int i=0;i<3;i++){w.Pass(60);w.Desk.ExitStep();}var ok=w.Desk.View();Check(!ok.Unread&&ok.Cash==1475&&ok.Held.Length==1,"livre de novo, le o saldo: "+ok.Cash);});
   Desk2((d,f)=>{File.WriteAllText(Path.Combine(d,NetBook.Name),"{lixo\n{mais lixo\n");var w=new DeskWorld(Chains.Solana,d,f);w.Desk.ExitStep();var v=w.Desk.View();Check(v.Unread&&!v.Cash.HasValue&&v.Trouble,"livro ilegivel nao tem saldo");});
   Desk2((d,f)=>{var w=new DeskWorld(Chains.Solana,d,f);w.Desk.ExitStep();var v=w.Desk.View();Check(!v.Unread&&v.Cash==300&&v.Equity==300&&v.Realized==0&&v.Paid==0,"carteira nova e lida tem o capital dela");});
   var bad=new NetPurse{Key="a",Name="A",Unread=true,Start=300};var good=new NetPurse{Key="b",Name="B",Start=300,Cash=300,Exposure=5,Equity=300,Realized=1,Open=0,Today=1,Costs=.1,Held=1,Closed=2,Wins=1};var sum=NetSum.Of(new[]{bad,good});Check(!sum.Exposure.HasValue&&!sum.Costs.HasValue&&!sum.Realized.HasValue&&!sum.WinRate.HasValue&&sum.Count(sum.Closed)==Fmt.None&&sum.Missing.SequenceEqual(new[]{"A"}),"o total espera a carteira que falta");sum=NetSum.Of(new[]{good});Check(sum.Exposure==5&&sum.Count(sum.Closed)=="2"&&sum.WinRate==50,"sem ela, tudo aparece");
  }
  // The limit of the contract is about what the pool sends, and the tax is taken after that.
  static void ReviewLimitTax(){foreach(double tax in new[]{0.0,5}){double got=0;Desk2((d,f)=>{var w=new DeskWorld(Chains.Ethereum,d,f);w.Safe.BuyTax=w.Safe.SellTax=tax;got=w.Buy().Held[0].Position.Tokens;});double sent=got/(1-tax/100);
   foreach(double k in new[]{.98,1.02})Desk2((d,f)=>{var w=new DeskWorld(Chains.Ethereum,d,f);w.Safe.BuyTax=w.Safe.SellTax=tax;w.Safe.Most=sent*k;var v=w.Buy();Check(v.Held.Length==(k>1?1:0),"imposto "+tax+"%, limite de "+k+" vez o que o pool envia");});}}
  // A token that nobody can sell is a loss, and not a cost.
  static void ReviewStuckCost(){Desk2((d,f)=>{var w=new DeskWorld(Chains.Ethereum,d,f);w.Buy();double? open=w.Desk.View().Paid;w.Safe.Stuck=true;w.Pass(1000);var v=w.Buy(false);for(int i=0;i<5&&v.Held.Length>0;i++)v=w.At(1,400);Check(v.Sales.Length==1&&v.Sales[0].Received==0&&v.Realized==-25,"perdeu tudo");Near(v.Paid,open,"os custos pagos continuam os da compra");});}
  // The path of a folder has the name of the person who uses the computer.
  static void ReviewPath(){Desk2((d,f)=>{File.WriteAllText(Path.Combine(d,NetBook.Name),"{lixo\n{mais lixo\n");var w=new DeskWorld(Chains.Solana,d,f);w.Desk.ExitStep();var v=w.Desk.View();string root=Path.GetDirectoryName(d);Check(v.LastFault!=null&&!v.LastFault.Contains(root)&&v.LastFault.Contains("redes-paper/"),"a falha diz so a pasta do programa: "+v.LastFault);Check(!w.Desk.TakeNews().Any(n=>n.Text.Contains(root)),"nem nos avisos");});}
  // 1. The node of the chain stops and the declared liquidity falls: the sale never receives what the market says that it does not have.
  static void ReviewDrain(){Tri(w=>{
   Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.Ethereum,true}});int n=20;foreach(double left in new[]{60000.0,100,1})foreach(var c in StudiesP2.Networks){
    w.Rule=null;var s=w.Open(c);var p=w.Add(c,++n,null,.002,60000);var k=TriWorld.Key(p);s.Hold(new[]{k});w.Run(60,s);var ch=NetCharge.Of(c,c==Chains.Solana?100:2000,.004,w.Now);Func<NetQuote,double> sale=q=>NetMath.Sell(2500,q,0,ch,1,false,0).Usd;var a=s.Price(k);Check(a.Ok&&a.Quote.DepthAt.HasValue,"antes da falha a profundidade e lida: "+a.Why);
    w.Rule=q=>TriWorld.Dex(q)?null:TriWorld.Fails(AskIssue.Transient,"no fora do ar");p.Liquidity=left;w.Run(60,s);var b=s.Price(k);string at=c+" com US$ "+left;Check(b.Ok&&b.Quote.DepthAt<b.Quote.Received,at+": o preco declarado e mais novo que a profundidade: "+b.Why);
    var plain=b.Quote.Copy();plain.DepthUsd=plain.RealUsd=null;double got=sale(b.Quote),most=sale(plain); // only the virtual reserve of PumpSwap, which the declared balance does not have, separates the two
    if(left<60000)Check(got<=left/2&&got<=most*1.15,at+": a venda usou a liquidez antiga: "+got+" contra "+most);else Check(got>4.5,at+": sem retirada, a conta e a mesma: "+got);
    var pool=OrderPool.Of(b.Quote);Check(pool.RealUsd<=left,at+": o registro tambem nao guarda a antiga: "+pool.RealUsd);s.Hold(new AssetKey[0]);
   }
   // A concentrated pool may have more depth than money. What was declared before the reading changes nothing.
   var z=new NetQuote{Key=new AssetKey("0x"+1.ToString("x40"),"0x"+2.ToString("x40"),"uniswap",Chains.Ethereum),Labels=new[]{"v3"},Price=.002,PriceNative=.000001,Liquidity=9000,LiqQuote=2,FeePct=.3,DepthUsd=50000,RealUsd=8000,Received=w.Now,DepthAt=w.Now.AddSeconds(1)};string why;
   Near(NetMath.Pool(z,true,out why).Usd,8000,"a leitura mais nova vale inteira");z.DepthAt=w.Now.AddSeconds(-30);var y=NetMath.Pool(z,true,out why);Near(y.Usd,4000,"o lado que paga e o declarado");Near(y.Usd+y.GhostUsd,25000,"e a profundidade cai na mesma parte");z.LiqQuote=0;Check(NetMath.Pool(z,true,out why)==null&&why=="pool vazio","sem nada declarado do lado que paga nao ha venda");
  });}

  // 2. The disk refuses one purchase, with no position open, and comes back.
  static void ReviewDisk(){Desk2((d,f)=>{
   var w=new DeskWorld(Chains.Solana,d,f);w.Desk.EntryStep(true);NetBook.Broken=q=>new IOException("ocupado");Action turn=()=>{foreach(var s in w.Scan.Seen)w.Now(s);w.Desk.EntryStep(true);w.Desk.ExitStep();w.Pass(10);};
   for(int i=0;i<4;i++)turn();var v=w.Desk.View();Check(v.LastFault!=null&&v.Cash==300&&v.Held.Length==0,"com o disco recusando nada e comprado: "+v.LastFault);for(int i=0;i<30;i++)turn();v=w.Desk.View();Check(v.LastFault!=null&&v.Block!=null&&v.Held.Length==0,"a falha que continua continua bloqueando");
   NetBook.Broken=null;for(int n=2;n<=4;n++)w.Add(n);for(int i=0;i<30;i++)turn();v=w.Desk.View();Check(v.LastFault==null&&v.Held.Length>0,"o disco voltou e a rede volta a comprar, sem reabrir: "+v.State+" "+v.LastFault);w.Desk.Stop();var b=new NetBook(Chains.Solana,d,"t");b.Load();Check(b.Blocked==null&&b.Cash==v.Cash,"o livro esta inteiro");
  });}

  // 3. After the sale of a part, the peak is the one that the wallet really had.
  static void ReviewPeak(){foreach(var c in StudiesP2.Networks)Desk2((d,f)=>{
   var w=new DeskWorld(c,d,f);w.Buy();var v=w.At(1.9);Check(v.Held.Length==1&&v.Held[0].Position.Partial,"vendeu uma parte");double top=v.High;Check(v.Equity.HasValue&&top<=Math.Max(300,v.Equity.Value)+1e-9,"o pico e um patrimonio que existiu: "+top+" contra "+v.Equity);
   double sold=v.Cash.Value-295;v=w.At(1.9,5);Near(v.Equity.Value,top,"a leitura seguinte, no mesmo preco, da o mesmo patrimonio");Check(sold>0&&v.High<=v.Equity+1e-9,"e o pico nao fica acima dele");w.Desk.Stop();var b=new NetBook(c,d,"t");b.Load();Near(b.High,top,"o disco guarda o mesmo pico");
  });}

  // 4. A position that nobody quotes appears beside the result, and its book does not grow while nothing changes.
  static void ReviewStuck(){Desk2((d,f)=>{
   var w=new DeskWorld(Chains.Ethereum,d,f);var k=new PostKeeper(Path.Combine(d,"r"),StudiesP2.Networks){Clock=()=>w.T,Zone=TimeZoneInfo.Utc};TradeFeed.Listen("r",k.Hear);w.Buy();Func<string> text=()=>{k.Turn(true);var s=k.Of(Chains.Ethereum);return PostWriter.Total(Chains.Ethereum,s.Cases(),s.Refusals(),s.HoursNow(),s.CountsNow(),0,w.T,TimeZoneInfo.Utc);};
   Check(!text().Contains("isolada"),"com preco nao ha posicao isolada");w.Scan.PriceWhy=w.Scan.CrossWhy="sem liquidez ativa neste preço";Action<int> wait=n=>{for(int i=0;i<n;i++){w.Pass(5);w.Desk.ExitStep();if(i%12==0)w.Desk.EntryStep(true);}};
   wait(480);var v=w.Desk.View();Check(v.Held[0].Isolated&&v.Equity==1475&&v.Realized==0,"isolada, e nada foi vendido");long lines=w.Desk.Book.Lines;wait(1440);Check(w.Desk.Book.Lines==lines,"em duas horas sem mudanca o livro nao cresce: "+(w.Desk.Book.Lines-lines));
   string t=text();Check(t.Contains("1 posição isolada")&&t.Contains("Perda presumida")&&t.Contains("25.00")&&t.Contains("0 operações fechadas e 1 aberta"),"o relatorio diz a perda presumida, sem inventar uma venda: "+t);
   string hour=File.ReadAllText(Directory.GetFiles(Path.Combine(d,"r",Chains.Ethereum,"relatorios"),"1h-*.txt").OrderBy(x=>x).Last());Check(hour.Contains("1 posição isolada"),"o relatorio da hora tambem: "+hour);Check(k.Of(Chains.Ethereum).Cases().Single().Net==null,"o resultado nao soma a perda");
   w.Scan.PriceWhy=w.Scan.CrossWhy=null;w.At(1);Check(!text().Contains("isolada"),"o preco voltou, e ela deixa de ser isolada");
  });}

  // 5. What was sold goes on being followed after the program opens again.
  static void ReviewReopen(){Joint(w=>{
   MarketFeed.Listen("registro",p=>w.Record.Hear(p));string S=Chains.Solana;w.Run(1800,()=>w.Desk[S].View().Held.Any());w.Price(S,.5);w.Run(120,()=>w.Sales(S).Length>0);w.Run(30);Check(w.Sales(S).Length==1,"vendeu: "+w.Said(S));
   w.Scan[S].Stop();w.Scan[S]=w.Tri.Open(S,null);NetDesks.Register(w.Scan[S]);w.Open(S);w.Tri.Rule=a=>a.Url.Contains("token-")?TriWorld.Fails(AskIssue.Transient,"lista sem o ativo"):null;for(int i=0;i<780;i++){w.Price(S,.5+.05*Math.Sin(i*.7));w.Run(5);}
   w.Record.Turn(true);var after=w.Record.Of(S).Cases().Single().After;foreach(int m in new[]{5,15,30,60})Check(after.At(m)!=null&&after.At(m).Price>0,"o preco de "+m+" min depois da venda chegou: "+(after.At(m)==null?"nada":after.At(m).Why));
  });}
  // And it has a place even when the refused ones took all of theirs.
  static void ReviewRoom(){Tri(w=>{
   Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.After,true}});var s=w.Open(Chains.Solana);w.Run(5,s);for(int i=1;i<=NetScanner.FollowMost+5;i++)s.Follow(new AssetKey(NetWorld.Sol(5000+i),NetWorld.Sol(7000+i),"pumpswap",Chains.Solana),w.Now.AddHours(24));int no;s.Counts.TryGetValue("acompanhamento_sem_vaga",out no);Check(no==5,"o limite dos recusados continua: "+no);
   var p=w.Add(Chains.Solana,3);var k=TriWorld.Key(p);s.Hold(new[]{k});w.Run(20,s);s.Follow(k,w.Now.AddHours(24));s.Hold(new AssetKey[0]);w.Asked.Clear();w.Run(400,s);int asked=w.Asked.Count(a=>a.Study==StudiesP2.After&&a.Url.Contains(p.Pair));Check(asked>=5,"o vendido e perguntado a cada minuto: "+asked);
   s.Counts.TryGetValue("acompanhamento_sem_vaga",out no);Check(no==5,"e nao foi recusado");
  });}
  // Found in the six-hour run: with the scan full, the quota of the network was always spent and the sold one was asked once in many minutes. Ten places a minute, as the real one divides them.
  static void ReviewBusyTrail(){Tri(w=>{
   Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.After,true}});var sent=new Queue<double>();int refused=0,got=0;string pair=null;w.Rule=a=>{if(!a.Url.Contains(NetAccess.DexHost)||a.Exit)return null;while(sent.Count>0&&w.Seconds-sent.Peek()>=60)sent.Dequeue();if(sent.Count>=(a.Priority==StudyPriority.Background?5:7)){refused++;return TriWorld.Fails(AskIssue.Busy,"a cota desta rede acabou neste minuto");}sent.Enqueue(w.Seconds);if(a.Study==StudiesP2.After&&pair!=null&&a.Url.Contains(pair))got++;return null;};
   for(int i=1;i<=150;i++)w.Add(Chains.Solana,i);var s=w.Open(Chains.Solana);w.Run(1200,s);var p=w.W.Pools.First(x=>x.Chain==Chains.Solana);var k=TriWorld.Key(p);s.Hold(new[]{k});w.Run(30,s);s.Follow(k,w.Now.AddHours(24),true);s.Hold(new AssetKey[0]);pair=p.Pair;refused=0;
   w.Run(3900,s);Check(refused>50,"a cota estava cheia: "+refused);int all;s.Counts.TryGetValue("mercados",out all);Check(all>=140,"o scanner estava cheio: "+all);Check(got>=55,"o vendido foi perguntado a cada minuto na primeira hora: "+got);
  });}

  // 6. The answer that comes from the memory does not take the place of the first audit of another contract.
  sealed class MemorySafe:ISafetyDesk {
   public Func<DateTime> Now;public readonly HashSet<string> Bad=new HashSet<string>();public int Real,Most;int step;readonly Dictionary<string,Tuple<SafetyVerdict,DateTime>> kept=new Dictionary<string,Tuple<SafetyVerdict,DateTime>>();public readonly Dictionary<string,DateTime> First=new Dictionary<string,DateTime>();
   public void Step(){Most=Math.Max(Most,step);step=0;}public string RulesOf(string c){return "memoria";}public SafetyVerdict Last(AssetKey k){Tuple<SafetyVerdict,DateTime> v;return kept.TryGetValue(k.ToString(),out v)?v.Item1:null;}
   public SafetyVerdict Audit(AssetKey k,NetQuote q,StudyPriority p){
    var t=Now();Tuple<SafetyVerdict,DateTime> o;bool bad=Bad.Contains(k.Address);if(kept.TryGetValue(k.ToString(),out o)&&(t-o.Item2).TotalSeconds<(bad?600:10))return o.Item1;Real++;step++;if(!First.ContainsKey(k.Address))First[k.Address]=t;
    var v=new SafetyVerdict{Asset=k,State=bad?SafetyState.Refused:SafetyState.Approved,KnownAt=t,ExpiresAt=t.AddMinutes(5),BuyTaxPct=0,SellTaxPct=0,Reasons=bad?new[]{"Permissão perigosa"}:new string[0],Checks=new[]{new SafetyCheck{Key="x",Title="x",State=bad?SafetyMark.Failed:SafetyMark.Passed}}};kept[k.ToString()]=Tuple.Create(v,t);return v;
   }
  }
  static void ReviewQueue(){Desk2((d,f)=>{
   var w=new DeskWorld(Chains.Ethereum,d,f);var q=new MemorySafe{Now=()=>w.T};NetDesks.Safety=q;w.Add(2);foreach(var s in w.Scan.Seen)q.Bad.Add(s.Key.Address);
   Action beat=()=>{foreach(var s in w.Scan.Seen){w.Now(s);if(!q.Bad.Contains(s.Key.Address))s.Quote.Volume5=6000+w.Mono%7;}w.Desk.EntryStep(true);q.Step();w.Desk.ExitStep();w.Pass(4);};for(int i=0;i<83;i++)beat();Check(q.Real==2,"dois recusados, cada um auditado uma vez: "+q.Real);
   var t0=w.T;var good=w.Add(3);foreach(var s in w.Scan.Seen)s.Created=w.T.AddMinutes(-45);for(int i=0;i<10;i++)beat();Check(q.First.ContainsKey(good.Key.Address)&&(q.First[good.Key.Address]-t0).TotalSeconds<=8,"o contrato novo nao espera os recusados");
   for(int n=4;n<=9;n++){q.Bad.Add(w.Add(n).Key.Address);}foreach(var s in w.Scan.Seen)s.Created=w.T.AddMinutes(-45);for(int i=0;i<6;i++)beat();Check(q.Most<=NetTrader.AuditsPerStep+1,"o numero de auditorias por passagem nao mudou: "+q.Most);
  });}

  // 7. The clock of Windows goes back ten minutes with a position open, with and without the node of the chain, and the price falls.
  static void ReviewClock(){foreach(var c in StudiesP2.Networks)foreach(bool node in new[]{true,false})Joint(w=>{
   w.Run(1800,()=>w.Desk[c].View().Held.Any());w.Run(20);if(!node)w.Tri.Rule=a=>TriWorld.Dex(a)?null:TriWorld.Fails(AskIssue.Transient,"no fora");w.Run(60);w.Tri.W.Now=w.Tri.W.Now.AddMinutes(-10);w.Price(c,.5);double t=w.Tri.Seconds;w.Run(700,()=>w.Sales(c).Length>0);
   Check(w.Sales(c).Length==1&&w.Tri.Seconds-t<=45,c+(node?"":" sem no")+": a saida nao espera o relogio: "+(w.Tri.Seconds-t)+" s");Check(w.Sales(c)[0].Price<w.Pool[c].Price*1.05,"e vende pelo preco novo, nunca pelo de antes");
  });}

  // 8. Only the creation that a power cut stopped may begin again.
  static void ReviewEmpty(){Desk2((d,f)=>{
   string one=Path.Combine(d,NetBook.Name),two=Path.Combine(d,NetBook.Twin);File.WriteAllBytes(one,new byte[0]);var b=new NetBook(Chains.Solana,d,"t");b.Load();Check(!b.Opened&&b.Begin(300)&&b.Cash==300,"arquivo de zero byte, sem copia: livro novo");b.Buy(Desk2Position("a",1));
   Func<string> open=()=>{var x=new NetBook(Chains.Solana,d,"t");try{x.Load();return x.Opened?x.Cash+(x.Blocked==null?"":" bloqueado"):"novo";}catch(InvalidDataException){return "ilegivel";}};Check(open()=="295","e ele abre depois");
   File.WriteAllBytes(one,new byte[0]);Check(open()=="295","zero byte com a copia inteira volta pela copia: "+open());File.WriteAllBytes(one,new byte[0]);File.WriteAllBytes(two,new byte[0]);Check(open()=="ilegivel","os dois vazios nao recomecam");File.Delete(two);File.WriteAllBytes(one,new byte[]{123});Check(open()=="ilegivel","um byte nao e vazio");
   Directory.CreateDirectory(Path.Combine(d,"evidencias"));File.WriteAllBytes(one,new byte[0]);Check(open()=="ilegivel","com prova de um livro anterior nao recomeca");
  });}

  // 9. The disk refuses exactly the line that stops the purchases, after a damage.
  static void ReviewHold(){Desk2((d,f)=>{
   string one=Path.Combine(d,NetBook.Name),two=Path.Combine(d,NetBook.Twin);var b=new NetBook(Chains.Solana,d,"t");b.Load();b.Begin(300);b.Buy(Desk2Position("a",1));b.Mark(301);var bad=File.ReadAllBytes(one);bad[bad.Length-20]^=1;File.WriteAllBytes(one,bad);File.WriteAllBytes(two,bad);
   NetBook.Broken=q=>new IOException("ocupado");var x=new NetBook(Chains.Solana,d,"t");for(int i=0;i<3;i++)try{x.Load();}catch(IOException){}NetBook.Broken=null;var y=new NetBook(Chains.Solana,d,"t");y.Load();Check(y.Blocked!=null&&y.Cash==295&&y.Positions.Count==1,"o bloqueio nao se perde com a recusa do disco");
   Check(x.Opened==false||x.Blocked!=null,"nem na memoria de quem recuperou");var z=new NetBook(Chains.Solana,d,"t");z.Load();Check(z.Blocked!=null&&File.ReadAllBytes(one).SequenceEqual(File.ReadAllBytes(two)),"e continua depois, nos dois arquivos");Check(Directory.GetFiles(Path.Combine(d,"evidencias")).Length<=4,"a prova nao se repete a cada tentativa");
  });}
 }
}
