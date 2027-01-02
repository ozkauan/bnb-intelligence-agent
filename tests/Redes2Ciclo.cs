using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // A scanner and an audit with fictitious markets, and a clock that the test moves. Nothing here asks the internet.
 sealed class FakeScan:INetScanner {
  public string Chain{get;set;}public string Rules{get{return "teste";}}public Func<DateTime> Now;public readonly List<NetSeen> Seen=new List<NetSeen>();public readonly Dictionary<string,NetQuote> Quotes=new Dictionary<string,NetQuote>();
  public string PriceWhy,CrossWhy;public double CrossGap;public bool Empty,Broken;public AssetKey[] Held=new AssetKey[0];public readonly List<string> Followed=new List<string>();public int Crossed,FreshAsked;public Func<AssetKey,NetQuote> Chain2;public Action OnCross;
  public NetSeen[] Candidates(){return Seen.ToArray();}public void Hold(AssetKey[] keys){Held=keys;}public void Follow(AssetKey k,DateTime until,bool sold=false){Followed.Add(k.Address);}
  public NetPrice Price(AssetKey k){if(Broken)throw new InvalidOperationException("teste");NetQuote q;if(Chain2!=null&&PriceWhy==null){var c=Chain2(k);return new NetPrice{Quote=c,Price=c.Price,At=c.Received,Origin=c.Origin};}if(PriceWhy!=null||!Quotes.TryGetValue(k.Address,out q))return new NetPrice{Why=PriceWhy??"nunca cotado"};return new NetPrice{Quote=q,Price=q.Price,At=q.Received,Origin=q.Origin};}
  public NetPrice Fresh(AssetKey k){FreshAsked++;return Price(k);}
  public NetPrice Cross(AssetKey k){Crossed++;if(OnCross!=null)OnCross();if(Empty)return new NetPrice{Why="pool vazio",Quote=new NetQuote{Key=k,Origin="cadeia",RealUsd=0,DepthAt=Now(),Received=Now()}};if(CrossWhy!=null)return new NetPrice{Why=CrossWhy};var q=Quotes[k.Address];if(Chain2!=null)return new NetPrice{Quote=q,Price=q.Price,At=q.Received,Origin=q.Origin};return new NetPrice{Quote=q,Price=q.Price*(1+CrossGap/100),At=Now(),Origin="cadeia"};}
  public bool Degraded;public NetHealth Health(){return new NetHealth{Working=true,State="procurando",Degraded=Degraded};}
 }
 sealed class FakeSafe:ISafetyDesk {public double? Most;
  public Func<DateTime> Now;public SafetyState State=SafetyState.Approved;public double? BuyTax=0,SellTax=0;public bool Danger,Stuck,Throw;public int Asked;public SafetyVerdict Kept;
  public string RulesOf(string chain){return "auditoria-teste";}public SafetyVerdict Last(AssetKey k){return Kept!=null&&Kept.Asset.Equals(k)?Kept:null;}
  public SafetyVerdict Audit(AssetKey k,NetQuote q,StudyPriority p){Asked++;if(Throw)throw new InvalidOperationException("teste");var t=Now();return Kept=new SafetyVerdict{Asset=k,State=State,KnownAt=t,ExpiresAt=t.AddMinutes(5),BuyTaxPct=BuyTax,SellTaxPct=SellTax,MostTokens=Most,Reasons=State==SafetyState.Approved?new string[0]:new[]{"Permissão perigosa"},Checks=new[]{new SafetyCheck{Key="x",Title=Stuck?"Venda bloqueada":"Congelamento ativado",Critical=true,StopsSale=Stuck,State=Danger||Stuck?SafetyMark.Failed:SafetyMark.Passed}}};}
 }
 // One network, from the discovery to the sale.
 sealed class DeskWorld {
  public DateTime T=new DateTime(2026,12,31,12,0,0,DateTimeKind.Utc);public double Mono=1000;public readonly string Chain,Folder;public readonly FakeScan Scan;public FakeSafe Safe;public NetTrader Desk;public double Price=.001,Liquidity=60000;public NetSeen Token;public double? Side=.004;int tick;
  public readonly List<object> Facts;
  public DeskWorld(string chain,string folder,List<object> facts=null,FakeSafe safe=null){Chain=chain;Folder=folder;Facts=facts;Scan=new FakeScan{Chain=chain,Now=()=>T};NetDesks.Register(Scan);Safe=safe??new FakeSafe{Now=()=>T};NetDesks.Safety=Safe;Open();Token=Add(1);}
  public void Open(){Desk=new NetTrader(Chain,Folder,"teste",NetRules.For(Chain),usd=>Side.HasValue?new NetCost{CoinUsd=usd,SideUsd=Side,Text="teste"}:new NetCost{Fault=NetFault.Timeout,Why="teste"},()=>T,()=>Mono);}
  public static AssetKey Key(string chain,int n){
   if(chain!=Chains.Solana)return new AssetKey("0x"+n.ToString("x40"),"0x"+(n+1000).ToString("x40"),"uniswap",chain);var s=new[]{"SysvarRent111111111111111111111111111111111","SysvarC1ock11111111111111111111111111111111","Vote111111111111111111111111111111111111111","Stake11111111111111111111111111111111111111","SysvarRecentB1ockHashes11111111111111111111","SysvarStakeHistory1111111111111111111111111","ComputeBudget111111111111111111111111111111"};return new AssetKey(s[n%7],"TokenkegQfeZyiNwAJbNbGKPFXCWuBvf9Ss623VQ5DA","pumpswap",chain);
  }
  public NetQuote Quote(AssetKey k,double price,DateTime at){tick++;double coin=Chain==Chains.Solana?100:2000;return new NetQuote{Key=k,Labels=Chain==Chains.Solana?new string[0]:new[]{"v2"},QuoteToken=Chains.Find(Chain).Wrapped,Symbol="TESTE",Origin="teste",Price=price,PriceNative=price/coin,Liquidity=Liquidity,DepthUsd=Liquidity/2,RealUsd=Liquidity/2,LiqBase=Liquidity/2/price,LiqQuote=Liquidity/2/coin,Volume5=12000+tick,Change5=25,Buys5=100,Sells5=20,Cap=200000,Received=at};}
  public NetSeen Add(int n){
   var k=Key(Chain,n);var series=new List<NetQuote>();double[] shape={1,1.03,1.01,1.05,1.02,1.08,1.05,1.12,1.07,1.16,1.1,1.2,1.15};for(int i=0;i<shape.Length;i++)for(int j=0;j<2;j++)series.Add(Quote(k,Price*shape[i]*(1+j*.004*(i%3)),T.AddMinutes(i-12).AddSeconds(j*20-20)));
   var s=new NetSeen{Key=k,Discovered=T.AddMinutes(-13),Created=T.AddMinutes(-45),From="teste",KnownMoney=true,Series=series.ToArray()};Scan.Seen.Add(s);Now(s);return s;
  }
  // A new reading of the market.
  public void Now(NetSeen s,double? price=null){var q=Quote(s.Key,price??Price*1.16,T);s.Quote=q;s.Series=s.Series.Concat(new[]{q}).ToArray();Scan.Quotes[s.Key.Address]=q;}
  public void Pass(double seconds){T=T.AddSeconds(seconds);Mono+=seconds;}
  // Two confirmations with new quotes: a purchase, if nothing refuses it.
  public NetDeskView Buy(bool on=true){for(int i=0;i<7;i++){foreach(var s in Scan.Seen)Now(s);Desk.EntryStep(on);Desk.ExitStep();News();Pass(10);}return Desk.View();}
  // The money of the wallet that operates in this network.
  public double Start{get{return NetRules.For(Chain).Start;}}public double Entry{get{return NetRules.For(Chain).Entry;}}
  void News(){foreach(var n in Desk.TakeNews())if(!Icons.Has(n.Icon))throw new Exception("icone desconhecido: "+n.Icon);} // a notice with an unknown icon would stop the window
  public NetDeskView At(double times,double seconds=10){Pass(seconds);foreach(var h in Desk.View().Held){var s=Scan.Seen.First(x=>x.Key.Address==h.Position.Address);Now(s,h.Position.EntryPrice*times);}Desk.ExitStep();News();return Desk.View();}
 }
 public partial class MainForm {
  static partial void DeskTests(Dictionary<string,Action> to,FakeNet net){
   to.Add("p2 ciclo livro",Desk2Book);to.Add("p2 ciclo compra",Desk2Buy);to.Add("p2 ciclo recusas",Desk2Refuse);to.Add("p2 ciclo confirmacao",Desk2Chain);to.Add("p2 ciclo saidas",Desk2Exit);to.Add("p2 ciclo falhas",Desk2Faults);to.Add("p2 ciclo limites",Desk2Limits);to.Add("p2 ciclo redes",Desk2Apart);to.Add("p2 ciclo janela",()=>Desk2Window(net));to.Add("p2 ciclo carteiras",Desk2Wallets);to.Add("p2 ciclo carteira anterior",Desk2Before);to.Add("p2 ciclo avisos",Desk2Told);
  }
  static string Desk2Folder(){string d=Path.Combine(Path.GetTempPath(),"desk2-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(d);return d;}
  static void Desk2(Action<string,List<object>> test){P2Clean();string d=Desk2Folder();var facts=new List<object>();TradeFeed.Listen("teste",facts.Add);try{test(d,facts);Check(TradeFeed.Refused==0,"nenhum fato malformado: "+TradeFeed.LastFlaw);}finally{NetBook.Broken=null;P2Clean();try{Directory.Delete(d,true);}catch(Exception){}}}
  static NetPosition Desk2Position(string id,int n,double spent=5){var k=DeskWorld.Key(Chains.Solana,n);return new NetPosition{Id=id,Address=k.Address,Pair=k.Pair,Dex=k.Dex,Symbol="T"+n,Strategy="Momentum",Profile="Seguro",Cohort="c",Opened=new DateTime(2026,12,31,12,0,0,DateTimeKind.Utc),EntryPrice=.001,Tokens=4000.123456789,Bought=4000.123456789,Cost=spent,Spent=spent,Deposit=.2,EntryLiquidity=10000,SellTax=0,Rules=NetRules.For(Chains.Solana)};}

  static void Desk2Book(){Desk2((d,facts)=>{
   Func<NetBook> open=()=>{var b=new NetBook(Chains.Solana,d,"t");b.Load();return b;};string one=Path.Combine(d,NetBook.Name),two=Path.Combine(d,NetBook.Twin);var at=new DateTime(2026,12,31,13,0,0,DateTimeKind.Utc);
   var x=open();Check(!x.Opened&&x.Begin(300)&&x.Cash==300,"livro novo");var p=Desk2Position("a",1);Check(x.Buy(p)&&x.Cash==295,"compra debita o caixa");var part=x.Sell(p,2000,4,.002,"Alvo",at,5,false,false);Near(x.Cash,299,"venda parcial credita");Check(part.Pnl>0&&p.Partial&&p.Approved,"parcial marcada");
   p.PeakPct=40;p.BestPct=41;Check(x.Mark(301),"marca");var s=x.Sell(p,0,3,.0015,"Trailing stop",at,9,true,false);Near(x.Cash,302,"venda final");Near(s.TotalPnl.Value,2,"resultado da posicao inteira");Check(x.Buy(Desk2Position("b",2)),"segunda compra");x.Positions[0].PeakPct=12;x.Mark(302);
   Action<string> same=what=>{var y=open();Check(Math.Abs(y.Cash-297)<1e-6&&y.Positions.Count==1&&y.Positions[0].PeakPct==12&&y.Positions[0].Tokens==4000.123456789&&y.Sales.Count==2&&y.High==302&&y.Already(p.Address)&&!y.Already("outro"),what+": "+y.Cash);};same("reabrir devolve a mesma carteira");
   var whole=File.ReadAllBytes(one);Check(whole.SequenceEqual(File.ReadAllBytes(two)),"os dois arquivos sao iguais");
   File.WriteAllBytes(one,whole.Concat(new byte[]{123,34}).ToArray());same("linha cortada");Check(open().Blocked==null&&File.ReadAllBytes(one).SequenceEqual(whole),"cortada nao bloqueia");File.Delete(two);same("copia perdida");File.Delete(one);same("original perdido");
   var bad=(byte[])whole.Clone();bad[200]^=1;File.WriteAllBytes(one,bad);same("original alterado");Check(open().Blocked==null&&Directory.GetFiles(Path.Combine(d,"evidencias")).Length==2,"recuperado pela copia, com a prova guardada");
   // Both damaged in the last line: what can be proved comes back, and the purchases stop.
   bad=(byte[])whole.Clone();bad[bad.Length-20]^=1;File.WriteAllBytes(one,bad);File.WriteAllBytes(two,bad);var z=open();Check(z.Blocked!=null&&z.Cash==297&&z.Positions.Count==1,"dano nos dois bloqueia");Check(open().Blocked!=null,"o bloqueio continua ao reabrir");Check(z.Release("teste")&&open().Blocked==null,"liberacao fica no livro");
   // The balance changed by hand, with the hashes made again.
   File.Delete(one);File.Delete(two);var f=open();f.Begin(300);f.Buy(Desk2Position("c",3));string text=File.ReadAllText(one).Replace("\"Cash\":295","\"Cash\":995");Check(text!=File.ReadAllText(one),"o texto mudou");string before="";var lines=text.Split('\n').Where(l=>l!="").Select(l=>{string body=l.Substring(l.IndexOf("\"linha\":")+8);body=body.Substring(0,body.Length-1);before=History.Hash(before+body,32);return "{\"hash\":\""+before+"\",\"linha\":"+body+"}";}).ToArray();File.WriteAllText(one,string.Join("\n",lines)+"\n");File.WriteAllText(two,string.Join("\n",lines)+"\n");var g=open();Check(g.Blocked!=null&&g.Cash==300&&g.Positions.Count==0,"saldo inventado nao entra, mesmo com a assinatura refeita");
   File.WriteAllText(one,"lixo\n");File.WriteAllText(two,"lixo\n");bool threw=false;try{open();}catch(InvalidDataException){threw=true;}Check(threw&&File.ReadAllText(one)=="lixo\n","livro todo ilegivel nao recomeca do saldo inicial");
   // The disk refuses.
   File.Delete(one);File.Delete(two);var h=open();h.Begin(300);NetBook.Broken=q=>new IOException("cheio");var c=Desk2Position("d",4);Check(!h.Buy(c)&&h.Cash==300&&h.Positions.Count==0&&h.Fault!=null,"disco recusou: a compra nao existiu");NetBook.Broken=q=>q.EndsWith("copia.ndjson")?new IOException("cheio"):null;Check(h.Buy(c)&&h.Fault==null,"a copia que falha nao impede");NetBook.Broken=null;Check(h.Mark(300)&&File.ReadAllBytes(one).SequenceEqual(File.ReadAllBytes(two)),"a copia se completa depois");
   var o=open();Check(o.Cash==295&&o.Positions.Count==1,"e o livro abre igual");
  });}

  static void Desk2Buy(){foreach(var chain in StudiesP2.Networks)Desk2((d,facts)=>{
   var w=new DeskWorld(chain,d,facts);var v=w.Buy(false);Check(v.Held.Length==0&&v.State=="desligada"&&w.Safe.Asked==0,"desligada nao compra nem audita: "+v.State);
   w.Desk.EntryStep(true);v=w.Desk.View();Check(v.Held.Length==0&&v.Watching.Length==1&&w.Safe.Asked==1,"a primeira cotacao nunca compra: "+string.Join("; ",v.Reasons.Select(r=>r.Key)));
   for(int i=0;i<4;i++){w.Pass(10);w.Desk.EntryStep(true);}Check(w.Desk.View().Held.Length==0,"cotacao repetida nao confirma");w.Pass(100);w.Desk.EntryStep(true);v=w.Buy();Check(v.Held.Length==0&&v.Reasons.Any(x=>x.Key.StartsWith("Observado há pouco")),"o que expirou descansa antes de outra tentativa");for(int i=0;i<3&&v.Held.Length==0;i++)v=w.Buy();Check(v.Held.Length==1,"compra depois de duas cotacoes novas: "+string.Join("; ",v.Reasons.Select(r=>r.Key))+" / "+v.State);
   var p=v.Held[0].Position;Near(v.Cash,w.Start-w.Entry,"caixa");Check(p.Cost==w.Entry&&p.Rules.Stop==20&&p.Cohort==v.Cohort&&p.Address==w.Token.Key.Address&&w.Scan.Held.Contains(w.Token.Key),"posicao com a regra e a coorte dela");Check(v.Held[0].Net<w.Entry&&v.Held[0].Net>w.Entry*.6,"comecou valendo menos que a entrada, pelos custos: "+v.Held[0].Net);
   var e=facts.OfType<TradeEntry>().Single();Check(e.DecidedAt<e.At&&e.DiscoveredAt<e.DecidedAt&&e.DiscoveryPrice>0&&e.Costs.Complete&&e.Pool!=null&&e.Traits[TradeTraits.RoundTrip]>0&&e.Labels["perfil"]!=null,"registro completo da compra");Near(e.Costs.Known+e.Costs.Deposit.Value+e.Quantity*e.Price,w.Entry,"custos do registro");
   w.Buy();Check(w.Desk.View().Held.Length==1&&facts.OfType<TradeEntry>().Count()==1,"o mesmo ativo nao e comprado de novo");
   // Restart with the position open, after 50 minutes.
   w.Desk.Stop();w.Pass(3000);w.Open();w.Now(w.Token);w.Desk.ExitStep();v=w.Desk.View();Check(v.Held.Length==1&&v.Cash==w.Start-w.Entry&&Math.Abs(v.Held[0].Position.Tokens/p.Tokens-1)<1e-12,"reabrir mantem a posicao: "+v.Held.Length+" "+v.Cash+" "+(v.Held.Length>0?(v.Held[0].Position.Tokens-p.Tokens)+"":v.State+v.LastFault+string.Join(";",v.Sales.Select(z=>z.Reason))));Check(facts.OfType<TradeEntry>().Last().PositionId==p.Id,"a posicao aberta e avisada de novo");
   for(int i=0;i<500&&w.Desk.View().Held.Length>0;i++)w.At(1,10);v=w.Desk.View();Check(v.Held.Length==0&&v.Sales.Last().Reason.StartsWith("Prazo")&&Math.Abs(v.Sales.Last().Minutes.Value-120)<1,"o prazo conta o tempo fechado: "+v.Sales.Last().Reason+" "+v.Sales.Last().Minutes);Check(w.Scan.Followed.Contains(p.Address),"segue o preco depois da venda");
   w.Buy();Check(w.Desk.View().Held.Length==0,"vendido nao volta a ser comprado");w.Desk.Stop();
  });}

  // What waits for the confirmation is quoted by the chain together with the positions: no question of its own, and the same rule about what is new.
  static void Desk2Chain(){Desk2((d,facts)=>{
   var w=new DeskWorld(Chains.Solana,d,facts);double price=w.Price*1.16;w.Scan.Chain2=k=>{var q=w.Quote(k,price,w.T);q.Origin="cadeia";q.Volume5=null;q.Buys5=q.Sells5=null;return q;};var still=w.Scan.Seen[0].Quote;
   Action<bool> step=move=>{if(move)w.Now(w.Token,price*1.001);w.Desk.EntryStep(true);w.Desk.ExitStep();w.Pass(5);};w.Now(w.Token,price);step(false);for(int i=0;i<8;i++)step(false);
   Check(w.Desk.View().Held.Length==0&&w.Desk.View().State=="confirmando compra"&&w.Scan.FreshAsked==0,"o mesmo preco lido de novo na cadeia nao confirma, e nada foi pedido so para isso: "+w.Scan.FreshAsked);
   price*=1.002;step(true);step(true);price*=1.002;step(true);step(true);var v=w.Desk.View();Check(v.Held.Length==1&&w.Scan.FreshAsked==0,"dois negocios na cadeia confirmam e compram: "+v.State+" "+string.Join("; ",v.Reasons.Select(x=>x.Key)));Near(v.Held[0].Position.EntryPrice,price/1.002,"ao preco da cadeia naquela hora");
  });}
  static void Desk2Refuse(){
   Action<string,Action<DeskWorld>,string> no=(name,change,reason)=>Desk2((d,facts)=>{var w=new DeskWorld(Chains.Ethereum,d,facts);change(w);var v=w.Buy();Check(v.Held.Length==0&&v.Cash==w.Start,name+": nao compra");string all=string.Join("; ",v.Reasons.Select(r=>r.Key).Concat(facts.OfType<TradeRefusal>().SelectMany(r=>r.Reasons).Select(r=>r.Text)));Check(all.Contains(reason),name+": motivo dito: "+all);w.Desk.Stop();});
   no("laudo aguardando",w=>w.Safe.State=SafetyState.Waiting,"Permissão perigosa");no("laudo recusado",w=>w.Safe.State=SafetyState.Refused,"Permissão perigosa");no("auditoria quebrada",w=>w.Safe.Throw=true,"Auditoria sem resposta");no("imposto desconhecido",w=>w.Safe.SellTax=null,"Laudo vencido");no("imposto alto",w=>w.Safe.SellTax=6,"Imposto acima");
   no("custo da rede nao lido",w=>w.Side=null,"Custo da rede ainda não lido");no("rede cara",w=>w.Side=7.5,"Custo de ida e volta maior");no("segundo preco ausente",w=>w.Scan.CrossWhy="nó fora","Segundo preço indisponível");no("segundo preco distante",w=>w.Scan.CrossGap=16,"divergem");no("paga em outro token",w=>w.Token.KnownMoney=false,"paga em outro token");
   no("sem liquidez",w=>w.Liquidity=900,"Liquidez abaixo");no("sem cotacao",w=>{w.Scan.Seen[0].Why="fonte fora";},"Sem cotação");
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Token.Series=w.Token.Series.Skip(20).ToArray();w.Desk.EntryStep(true);var v=w.Desk.View();Check(v.Reasons[0].Key.StartsWith("Observando o gráfico")&&facts.Count==0&&w.Safe.Asked==0,"sem grafico espera, e nao gasta auditoria nem vira recusa");});
   Desk2((d,facts)=>{NetDesks.Reset();var t=new NetTrader(Chains.Solana,d,"t",NetRules.For(Chains.Solana),null);t.EntryStep(true);t.ExitStep();Check(t.View().State=="scanner ausente","sem scanner nada opera");});
   // The price runs away between the order and the purchase.
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);for(int i=0;i<8;i++){w.Price*=1.02;w.Now(w.Token);w.Desk.EntryStep(true);w.Pass(10);}Check(w.Desk.View().Held.Length==0&&facts.OfType<TradeRefusal>().Any(r=>r.Reasons[0].Text.StartsWith("Preço fugiu")&&r.Audited==true),"preco que foge cancela");});
   // The same refusal is told once.
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Safe.State=SafetyState.Refused;for(int i=0;i<20;i++){w.Now(w.Token);w.Desk.EntryStep(true);w.Pass(5);}Check(facts.OfType<TradeRefusal>().Count()==1&&w.Safe.Asked<=2&&w.Scan.Followed.Count>0,"recusa igual e contada uma vez");});
  }

  static void Desk2Exit(){foreach(var chain in StudiesP2.Networks){
   Action<string,Action<DeskWorld>,string> leave=(name,go,reason)=>Desk2((d,facts)=>{var w=new DeskWorld(chain,d,facts);Check(w.Buy().Held.Length==1,name+": comprou");go(w);var v=w.Desk.View();Check(v.Held.Length==0&&v.Sales.Last().Reason.StartsWith(reason),name+": "+(v.Sales.Length==0?"nao vendeu":v.Sales.Last().Reason));Near(v.Cash,w.Start+v.Sales.Sum(s=>s.Pnl),name+": o caixa e a soma dos resultados");
    var sale=facts.OfType<TradeSale>().Last();Check(sale.Final&&sale.Received==v.Sales.Last().Received,name+": registro da venda");w.Desk.Stop();var b=new NetBook(chain,d,"t");b.Load();Near(b.Cash,v.Cash,name+": o disco tem o mesmo saldo");});
   leave("stop",w=>w.At(.75),"Stop loss");leave("liquidez",w=>{w.Liquidity=25000;w.At(1.05);},"Liquidez caiu");
   leave("parcial e trailing",w=>{var v=w.At(1.9);Check(v.Held.Length==1&&v.Held[0].Position.Partial&&v.Sales.Length==1&&v.Sales[0].Reason.StartsWith("Alvo"),"parcial no alvo");Check(w.At(1.88).Held.Length==1,"queda pequena segura");w.At(1.3);},"Trailing stop");
   leave("alerta do contrato",w=>{w.Safe.Danger=true;w.Pass(200);w.Now(w.Token);w.Desk.EntryStep(true);w.At(1.1);},"Alerta de segurança");
   leave("alerta com as compras desligadas",w=>{w.Safe.Danger=true;w.Pass(200);w.Now(w.Token);w.Desk.EntryStep(false);w.At(1.1);},"Alerta de segurança");
   leave("venda bloqueada perde tudo",w=>{w.Safe.Stuck=true;w.Pass(200);w.Now(w.Token);w.Desk.EntryStep(true);w.At(1.1);Check(w.Desk.View().Sales.Last().Received==0,"nada recebido");},"Alerta de segurança");
   leave("pool vazio",w=>{w.Scan.PriceWhy="sem par";w.Scan.Empty=true;for(int i=0;i<3;i++){w.Pass(130);w.Desk.ExitStep();w.Desk.EntryStep(true);}Check(w.Desk.View().Sales.Last().Drained,"marcado como esvaziado");},"Pool vazio");
   leave("custo sem leitura nova nao impede a saida",w=>{w.Side=null;w.Pass(4000);w.At(.5);},"Stop loss");
  }}

  static void Desk2Faults(){
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Buy();w.Scan.PriceWhy="fonte fora";w.Pass(60);w.Desk.ExitStep();w.Desk.EntryStep(true);var v=w.Desk.View();Check(v.Held.Length==1&&v.Held[0].Net==null&&v.Equity==null&&v.Block!=null&&v.Block.StartsWith("Risco desconhecido"),"sem preco nao vende, nao inventa e para as compras");
    w.Pass(1900);w.Desk.ExitStep();v=w.Desk.View();Check(v.Held[0].Isolated&&v.Equity==295,"depois de 30 min conta como perda total nos limites");w.Scan.PriceWhy=null;v=w.At(1);Check(!v.Held[0].Isolated&&v.Equity>299,"o preco voltou: "+v.Equity);
    w.Scan.Broken=true;w.Desk.ExitStep();Check(w.Desk.View().Held[0].Why.Contains("falhou"),"scanner que quebra nao derruba a saida");});
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Buy();NetBook.Broken=q=>new IOException("cheio");w.At(.7);var v=w.Desk.View();Check(v.Held.Length==1&&v.Cash==295&&v.LastFault!=null&&facts.OfType<TradeSale>().Count()==0,"disco cheio: a venda nao acontece pela metade");NetBook.Broken=null;w.At(.7);Check(w.Desk.View().Held.Length==0&&w.Desk.View().LastFault==null,"e acontece quando o disco volta");});
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Buy();w.Scan.PriceWhy="fonte fora";w.Desk.Stop();w.Desk.ExitStep();w.Desk.EntryStep(true);w.Open();File.WriteAllText(Path.Combine(d,NetBook.Name),"x\n");File.WriteAllText(Path.Combine(d,NetBook.Twin),"x\n");w.Desk.EntryStep(true);var v=w.Desk.View();Check(v.Damaged&&v.State=="carteira ilegível","carteira ilegivel nao opera nem recomeca");});
   // Emergency and the clock of Windows going back.
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Desk.EntryStep(true);w.Desk.EntryStep(true,"parada de emergência");Check(w.Desk.View().Watching.Length==0&&w.Desk.View().State=="parada de emergência","emergencia cancela as ordens");Check(w.Buy().Held.Length==1,"volta depois");w.T=w.T.AddHours(-3);double m=w.Mono;for(int i=0;i<800&&w.Desk.View().Held.Length>0;i++)w.At(1);Check(w.Desk.View().Held.Length==0&&w.Mono-m<7300,"relogio atrasado nao adia a saida");});
   // The audit changes between the watch and the order.
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Desk.EntryStep(true);w.Safe.State=SafetyState.Refused;Check(w.Buy().Held.Length==0,"laudo refeito na hora da compra");});
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);w.Scan.OnCross=()=>w.Desk.Stop();Check(w.Buy().Held.Length==0,"fechar no meio da compra nao compra");});
  }

  static void Desk2Limits(){
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);for(int i=2;i<=5;i++)w.Add(i);for(int i=0;i<4;i++)w.Buy();var v=w.Desk.View();Check(v.Held.Length==3&&v.Cash==285,"tres posicoes e US$ 15 no maximo: "+v.Held.Length);Check(v.Block.Contains("posições em uso")&&v.Reasons.Any(r=>r.Key==v.Block),"o limite aparece como motivo");});
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);for(int i=2;i<=6;i++)w.Add(i);int guard=0;while(w.Desk.View().Closed<3&&guard++<20){w.Buy();w.At(.7);}w.Buy();var v=w.Desk.View();Check(v.Closed>=3&&v.Block!=null&&v.Block.StartsWith("Limite de perda"),"tres perdas seguidas ou perda do dia param as compras: "+v.Block);
    w.Pass(86400);foreach(var s in w.Scan.Seen){s.Created=w.T.AddMinutes(-45);}w.Desk.EntryStep(true);Check(w.Desk.View().Block==null,"no dia seguinte volta: "+w.Desk.View().Block);});
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Solana,d,facts);string c=w.Desk.Cohort;w.Buy();var r=w.Desk.Rules;r.Stop=50;Check(w.Desk.Change(r)==null&&w.Desk.Cohort!=c,"mudar a regra abre outra coorte");w.At(.7);Check(w.Desk.View().Closed==1,"a posicao aberta sai pela regra da compra dela");r.Stop=0;Check(w.Desk.Change(r)!=null&&w.Desk.Rules.Stop==50,"regra invalida nao entra");});
  }

  // The wallet of each network, as the person decided in 2027-01-01. Only the money of Ethereum is different, and in the same proportion.
  static void Desk2Wallets(){
   var s=NetRules.For(Chains.Solana);var e=NetRules.For(Chains.Ethereum);var c=NetRules.Control(Chains.Ethereum);Check(s.Start==300&&s.Entry==5&&s.Exposure==15&&s.DayLoss==10,"Solana");Check(e.Start==1500&&e.Entry==25&&e.Exposure==75&&e.DayLoss==50,"Ethereum");Check(c.Start==300&&c.Entry==5&&c.Exposure==15&&c.DayLoss==10,"controle da Ethereum");
   var same=e.Copy();same.Start=c.Start;same.Entry=c.Entry;same.Exposure=c.Exposure;same.DayLoss=c.DayLoss;same.Scenario=c.Scenario;Check(same.Key()==c.Key(),"fora o dinheiro, as regras sao as mesmas: posicoes, queda, stop, custo e perfis");foreach(var r in new[]{s,e,c})Check(r.Flaw()==null&&r.MaxPositions==3&&r.DrawdownPct==15&&r.LossRow==3&&r.Exposure==r.Entry*r.MaxPositions,"limites de contagem e percentuais");
   Check(new[]{s,e,c}.Select(r=>r.Cohort("x","y")).Distinct().Count()==3&&e.Scenario!=c.Scenario,"cada carteira na sua coorte");
   foreach(var bad in new Action<NetRules>[]{r=>r.Exposure=15,r=>r.Exposure=double.PositiveInfinity,r=>r.DayLoss=double.NaN,r=>r.SlipPct=-1,r=>r.MaxGapPct=500,r=>r.MaxTaxPct=double.NaN,r=>r.ExitQuoteSeconds=0,r=>r.Entry=2000}){var r=e.Copy();bad(r);Check(r.Flaw()!=null,"valor recusado");}
   // Settings in a file: whole, or none.
   var js=new System.Web.Script.Serialization.JavaScriptSerializer();string text=js.Serialize(e);var back=NetRules.Read(text,Chains.Ethereum);Check(back!=null&&back.Key()==e.Key(),"o arquivo devolve as mesmas regras");Check(NetRules.Read(text,Chains.Solana)==null,"regras de outra rede");
   foreach(var k in new[]{"Exposure","Entry","Start","DayLoss","Stop","MaxTaxPct"}){var d=(Dictionary<string,object>)js.DeserializeObject(text);d.Remove(k);Check(NetRules.Read(js.Serialize(d),Chains.Ethereum)==null,"sem "+k+" o arquivo nao vale, e nada vem de outra rede");}
   // Limits with three positions of US$ 25, and the losses of the day.
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Ethereum,d,facts);for(int i=2;i<=5;i++)w.Add(i);for(int i=0;i<4;i++)w.Buy();var v=w.Desk.View();Check(v.Held.Length==3&&v.Cash==1425&&v.Held.Sum(h=>h.Position.Cost)==75,"tres posicoes e US$ 75 no maximo: "+v.Held.Length+" "+v.Cash);
    w.Desk.Stop();w.Open();foreach(var x in w.Scan.Seen)w.Now(x);w.Desk.ExitStep();v=w.Desk.View();Check(v.Start==1500&&v.Cash==1425&&v.Held.Length==3&&v.Realized==0,"reabrir nao devolve nem cria dinheiro");});
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Ethereum,d,facts);var r=w.Desk.Rules;r.LossRow=50;r.DrawdownPct=90;Check(w.Desk.Change(r)==null,"so a perda do dia decide");for(int i=2;i<=6;i++)w.Add(i);int guard=0;while(!(w.Desk.View().Realized<=-50)&&guard++<20){w.Buy();w.At(.3);}w.Buy();var v=w.Desk.View();Check(v.Realized<=-50&&v.Block=="Limite de perda do dia","a perda do dia para em US$ 50: "+v.Realized+" "+v.Block);});
  }
  // The wallet of US$ 300 that Ethereum had: it sells what it has by its own rules, never buys, and nothing goes to the new one.
  static void Desk2Before(){P2Clean();var was=DeskCost;string dir=NewFolder(),old=Path.Combine(dir,"redes-paper",Chains.Ethereum);var facts=new List<object>();DeskCost=chain=>usd=>new NetCost{CoinUsd=usd,SideUsd=.004,Text="teste"};try{
   var k=DeskWorld.Key(Chains.Ethereum,1);var at=DateTime.UtcNow.AddMinutes(-5);var b=new NetBook(Chains.Ethereum,old,"t");b.Load();b.Begin(300);Check(b.Buy(new NetPosition{Id="ethereum-antiga",Address=k.Address,Pair=k.Pair,Dex=k.Dex,Symbol="ANTIGA",Strategy="Momentum",Profile="Seguro",Cohort="ethereum-N1-antiga",Opened=NetBook.Ms(at),EntryPrice=.001,Tokens=4500,Bought=4500,Cost=5,Spent=5,EntryLiquidity=60000,SellTax=0,Rules=NetRules.Control(Chains.Ethereum)}),"posicao de antes");
   var world=new DeskWorld(Chains.Ethereum,Path.Combine(NewFolder(),"x"));world.T=DateTime.UtcNow;using(var f=Open(dir)){
    NetDesks.Reset();var scan=new FakeScan{Chain=Chains.Ethereum,Now=()=>DateTime.UtcNow};NetDesks.Register(scan);NetDesks.Safety=new FakeSafe{Now=()=>DateTime.UtcNow};TradeFeed.Listen("teste",facts.Add);scan.Quotes[k.Address]=world.Quote(k,.001,DateTime.UtcNow);
    Action turn=()=>{f.DeskTick(DateTime.UtcNow);foreach(var w in f.desks){w.Exits.Wait(10000);w.Entries.Wait(10000);w.NextExit=w.NextEntry=double.NegativeInfinity;}f.DeskTick(DateTime.UtcNow);foreach(var w in f.desks){w.Exits.Wait(10000);w.Entries.Wait(10000);w.NextExit=w.NextEntry=double.NegativeInfinity;}};
    Check(f.desks.Count==3&&f.desks[2].Old&&DeskForce(f,Chains.Ethereum).Rules.Entry==25,"a carteira de antes fica ao lado, e as regras em vigor sao as novas");f.DeskSwitch(true);turn();var now=f.desks[1].Trader.View();var before=f.desks[2].Trader.View();
    Check(now.Start==1500&&now.Cash==1500&&now.Realized==0&&now.Held.Length==0,"a nova comeca com o seu dinheiro: "+now.Cash);Check(before.Cash==295&&before.Held.Length==1&&before.Held[0].Position.Cost==5&&before.Held[0].Net.HasValue,"a de antes segue com a posicao e o saldo dela: "+before.Cash);Check(scan.Held.Contains(k),"a posicao de antes continua com cotacao, com as duas carteiras na mesma rede");
    f.Go("Redes");f.RenderDesk();Check(f.deskPick.Items.Count==3&&f.deskGrid.Rows.Count>=4,"as duas aparecem com o nome delas");var r=f.desks[2].Trader.Rules;Check(f.DeskSave(f.desks[2],r)!=null,"as regras de antes nao mudam");
    scan.Quotes[k.Address]=world.Quote(k,.0006,DateTime.UtcNow);turn();before=f.desks[2].Trader.View();Check(before.Held.Length==0&&before.Sales.Length==1&&before.Sales[0].Reason=="Stop loss","sai pela regra da compra dela");Check(f.desks[1].Trader.View().Cash==1500&&f.desks[1].Trader.View().Realized==0,"a perda nao passa para a nova");
    var sale=facts.OfType<TradeSale>().Single();Check(sale.Wallet==NetTrader.Single&&f.desks[1].Trader.Wallet!=sale.Wallet,"o registro diz de qual carteira foi");string stage=NewFolder();f.ExportChainStudies(stage);string to=Path.Combine(stage,"estudos-cadeia","redes-paper");Check(File.Exists(Path.Combine(to,Chains.Ethereum,NetBook.Name))&&File.Exists(Path.Combine(to,"ethereum-1500",NetBook.Name)),"os dois livros saem separados");
   }
   using(var f=Open(dir)){NetDesks.Reset();f.DeskTick(DateTime.UtcNow);foreach(var w in f.desks){w.Exits.Wait(10000);w.Entries.Wait(10000);}Check(Math.Abs(f.desks[2].Trader.View().Cash.Value-(295+f.desks[2].Trader.View().Sales[0].Received))<1e-6&&f.desks[1].Trader.View().Cash==1500,"reabrir mantem as duas");}
  }finally{DeskCost=was;P2Clean();}}
  // What the cycle tells to Shadow: the same instant, each step, and never an effect.
  static void Desk2Told(){
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Ethereum,d,facts);var told=new List<DeskWeigh>();DeskFeed.Listen("teste",told.Add);DeskFeed.Listen("quebrado",x=>{throw new InvalidOperationException();});w.Buy();Check(w.Desk.View().Held.Length==1,"quem falha escutando nao para a compra");
    Check(new[]{DeskWeigh.Judged,DeskWeigh.Queued,DeskWeigh.Bought}.All(k=>told.Any(x=>x.Step==k)),"os tres passos: "+string.Join(" ",told.Select(x=>x.Step)));var b=told.Single(x=>x.Step==DeskWeigh.Bought);Check(b.Quote.Price==w.Desk.View().Held[0].Position.EntryPrice&&b.Safety!=null&&b.Charge.Measured&&b.Quote.Received<=b.At&&b.Safety.KnownAt<=b.At&&b.Seen.Series.All(q=>q.Received<=b.At),"com a cotacao, o laudo e o custo daquela hora, e nada do futuro");
    told.Clear();w.Buy();Check(told.Count>0&&told.All(x=>x.Step==DeskWeigh.Judged&&x.Gates.Single().Text.StartsWith("Ativo já operado")),"o que a carteira ja operou continua sendo avisado");});
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Ethereum,d,facts);var told=new List<DeskWeigh>();DeskFeed.Listen("teste",told.Add);w.Side=7.5;w.Buy();Check(told.Count>0&&told.All(x=>x.Step==DeskWeigh.Judged&&x.Gates.Single().Kind==RefusalKind.Cost&&x.Safety==null),"recusado pelo custo, antes de qualquer laudo");});
   // The last check of the wallet refuses what everything else accepted.
   Desk2((d,facts)=>{var w=new DeskWorld(Chains.Ethereum,d,facts);var told=new List<DeskWeigh>();DeskFeed.Listen("teste",told.Add);var r=w.Desk.Rules;r.MaxPositions=1;w.Desk.Change(r);w.Add(2);w.Buy();var last=told.Where(x=>x.Confirmed).ToArray();Check(w.Desk.View().Held.Length==1&&last.Length==1&&last[0].Step==DeskWeigh.Dropped&&last[0].Gates[0].Text.StartsWith("Todas as 1")&&last[0].Safety!=null&&last[0].Quote!=null,"o que so a carteira impediu vem marcado: "+last.Length);Check(told.Where(x=>x.Step!=DeskWeigh.Dropped).All(x=>!x.Confirmed),"e nada mais vem marcado");});
   Desk2((d,facts)=>{NetDesks.Reset();var s=new FakeScan{Chain=Chains.Ethereum,Now=()=>DateTime.UtcNow};string a="a",b="b";var x=DeskWorld.Key(Chains.Ethereum,1);var y=DeskWorld.Key(Chains.Ethereum,2);NetDesks.Hold(s,a,new[]{x});NetDesks.Hold(s,b,new[]{y});Check(s.Held.Contains(x)&&s.Held.Contains(y),"duas carteiras na mesma rede nao tiram a cotacao uma da outra");NetDesks.Hold(s,b,new AssetKey[0]);Check(s.Held.Contains(x)&&!s.Held.Contains(y),"e cada uma larga so o que e dela");});
  }

  // Two networks at the same time: neither the money nor a fault goes from one to the other.
  static void Desk2Apart(){Desk2((d,facts)=>{
   var s=new DeskWorld(Chains.Solana,Path.Combine(d,"s"),facts);var e=new DeskWorld(Chains.Ethereum,Path.Combine(d,"e"),facts,s.Safe);s.Scan.Broken=true;var a=System.Threading.Tasks.Task.Run(()=>{for(int i=0;i<6;i++)try{s.Buy();}catch(InvalidOperationException){}});var b=System.Threading.Tasks.Task.Run(()=>e.Buy());System.Threading.Tasks.Task.WaitAll(a,b);
   Check(e.Desk.View().Held.Length==1&&e.Desk.View().Cash==1475,"a Ethereum compra com a Solana quebrada");Check(s.Desk.View().Held.Length==0&&s.Desk.View().Cash==300,"o caixa da Solana nao mudou");s.Scan.Broken=false;s.Buy();Check(s.Desk.View().Cash==295&&e.Desk.View().Cash==1475,"cada uma com o seu dinheiro");
   e.At(.6);Check(e.Desk.View().Cash<1495&&s.Desk.View().Cash==295&&s.Desk.View().Held.Length==1,"a perda fica na rede dela");Check(s.Desk.Cohort!=e.Desk.Cohort&&facts.OfType<TradeEntry>().Select(x=>x.Asset.Chain).Distinct().Count()==2,"registros separados por rede");
  });}

  // The real window, with fictitious markets behind the two networks.
  static void Desk2Window(FakeNet net){P2Clean();var was=DeskCost;string dir=NewFolder();DeskCost=chain=>usd=>new NetCost{CoinUsd=usd,SideUsd=.004,Text="teste"};try{
   var scans=StudiesP2.Networks.Select(c=>new FakeScan{Chain=c,Now=()=>DateTime.UtcNow}).ToArray();using(var f=Open(dir)){
    NetDesks.Reset();foreach(var s in scans)NetDesks.Register(s);NetDesks.Safety=new FakeSafe{Now=()=>DateTime.UtcNow};
    Action turn=()=>{f.DeskTick(DateTime.UtcNow);foreach(var w in f.desks){if(w.Exits!=null)w.Exits.Wait(10000);if(w.Entries!=null)w.Entries.Wait(10000);w.NextExit=w.NextEntry=double.NegativeInfinity;}};
    turn();turn();string cash=P0Book(f);Check(!Directory.Exists(Path.Combine(dir,"redes-paper"))&&f.desks.All(w=>w.Trader.View().State=="desligada"),"desligadas nao gravam nada");f.Go("Redes");Check(f.netPages.Any(p=>p.Title==DeskTitle)&&f.deskGrid.Rows.Count>=3,"as tres redes lado a lado: "+f.deskGrid.Rows.Count);
    f.DeskSwitch(true);turn();turn();Check(f.desks.All(w=>w.Trader.Started&&Studies.On(w.Switch))&&f.Prefs.Studies[StudiesP2.Solana],"ligar abre as duas carteiras");Check(P0Book(f)==cash,"a carteira da BNB Chain nao mudou");f.RenderDesk();Check(f.deskText.Text.Contains("Regras em vigor")&&f.ChainReports().Any(r=>r.Front=="P2-A"),"tela e relatorio");
    var sol=f.desks[0];var eth=f.desks[1];var solKey=sol.Trader.Rules.Key();string beforeRules=File.Exists(sol.RulesPath)?File.ReadAllText(sol.RulesPath):null;
    Check(f.DeskSave(sol,eth.Trader.Rules)!=null&&sol.Trader.Rules.Key()==solKey&&(File.Exists(sol.RulesPath)?File.ReadAllText(sol.RulesPath):null)==beforeRules,"regra de outra rede nao chega ao arquivo nem ao motor");
    var capital=sol.Trader.Rules;capital.Start+=100;Check(f.DeskSave(sol,capital)!=null&&sol.Trader.Rules.Key()==solKey,"saldo iniciado nao muda");
    Check(f.DeskSave(sol,sol.Trader.Rules)==null&&(File.Exists(sol.RulesPath)?File.ReadAllText(sol.RulesPath):null)==beforeRules,"salvar sem alteracao nao grava nem reconfigura");
    var r2=f.desks[1].Trader.Rules;r2.Entry=90;Check(f.DeskSave(f.desks[1],r2)!=null,"exposicao menor que a entrada e recusada");r2.Entry=30;r2.Exposure=90;Check(f.DeskSave(f.desks[1],r2)==null&&f.desks[1].Trader.Rules.Entry==30&&f.desks[0].Trader.Rules.Entry==5,"regras de uma rede nao mudam a outra");f.DeskEdit(f.desks[0]);
    f.emergency=true;turn();Check(f.desks.All(w=>!Studies.On(w.Switch)),"F12 desliga as compras das redes");f.DeskSwitch(true);turn();Check(f.desks.All(w=>Studies.On(w.Switch)),"e so a pessoa liga de novo");
    var broken=System.Threading.Tasks.Task.Factory.StartNew(()=>{throw new InvalidOperationException("defeito");});try{broken.Wait();}catch(AggregateException){}f.desks[0].Entries=broken;f.DeskTick(DateTime.UtcNow);Check(f.desks[0].Error!=null||f.desks[0].Faults==1,"defeito registrado");turn();turn();Check(f.desks[0].Error==null&&f.desks[1].Faults==0,"e o passo seguinte continua, sem tocar a outra rede");
    string stage=NewFolder();f.ExportChainStudies(stage);var files=Directory.GetFiles(Path.Combine(stage,"estudos-cadeia","redes-paper"),"*",SearchOption.AllDirectories);Check(files.Length>=4&&files.All(x=>File.ReadAllText(x).IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0),"exportacao sem caminho do computador");
   }
   File.WriteAllText(Path.Combine(dir,"redes-paper",Chains.Solana,"regras.json"),"{lixo");using(var f=Open(dir)){f.DeskSwitch(true);for(int i=0;i<2;i++){f.DeskTick(DateTime.UtcNow);foreach(var w in f.desks){w.Entries.Wait(10000);w.Exits.Wait(10000);w.NextExit=w.NextEntry=double.NegativeInfinity;}}Check(f.desks[0].Trader.View().State.StartsWith("regras ilegíveis")&&f.desks[1].Trader.Rules.Entry==30,"regras ilegiveis param as compras e nao viram outras");}
  }finally{DeskCost=was;P2Clean();}}
  // Fictitious operations for the pictures.
  internal void DemoDesk(){
   int n=0;foreach(var w in desks){var x=new DeskWorld(w.Trader.Chain,Path.Combine(NewFolder(),w.Trader.Chain));x.T=DateTime.UtcNow.AddMinutes(-40);x.Scan.Seen.Clear();foreach(int i in new[]{1,2,3}){x.Add(i).Quote.Symbol=new[]{"LUMA","PINHO","TANGO"}[i-1];}x.Token=x.Scan.Seen[0];for(int k=0;k<3;k++)x.Buy();x.At(n==0?1.7:1.1);x.At(n==0?1.2:.72);for(int i=4;i<=6;i++)x.Add(i);x.Buy();x.Buy();x.At(1.06);Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.Ethereum,true}});w.Trader=x.Desk;n++;}
  }
 }
}
