using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Why something is not bought now. Wait = nothing is wrong, there is only not enough time or data yet.
 public sealed class NetGate {public RefusalKind Kind;public string Text;public bool Wait;public NetGate(RefusalKind kind,string text,bool wait=false){Kind=kind;Text=text;Wait=wait;}}
 // What the market says of one candidate, from the readings of this same market. Null = not known.
 public sealed class NetLook {public PaperProfile Profile;public string Setup,Structure;public double Score;public double? Age,VolumeRatio,Growth,Liquidity;public int Minutes;public List<NetGate> Gates=new List<NetGate>();}

 // The filters of purchase of the new networks. They ask the same questions as BNB Chain, with the limits of the rules of each network. Pure.
 public static class NetFilter {
  public const int Bars=12,MaxSpan=15,QuoteSeconds=120;
  static double Part(double? v,double full,double points){return v>0?Math.Min(1,v.Value/full)*points:0;}
  // One candle for each minute that was really observed. A minute without a reading is not filled.
  public static List<Candle> Candles(NetQuote[] series,DateTime utc){
   var list=new List<Candle>();foreach(var g in (series??new NetQuote[0]).Where(q=>q.Usable&&q.Received<=utc&&utc-q.Received<TimeSpan.FromHours(2)).GroupBy(q=>q.Received.Ticks/TimeSpan.TicksPerMinute).OrderBy(g=>g.Key)){
    var a=g.OrderBy(q=>q.Received).Select(q=>q.Price.Value).ToArray();double open=list.Count>0&&g.Key-list[list.Count-1].Time<=3?list[list.Count-1].Close:a[0];list.Add(new Candle{Time=g.Key,Open=open,High=Math.Max(open,a.Max()),Low=Math.Min(open,a.Min()),Close=a[a.Length-1]});}return list;
  }
  // The money that a sale could really take, both sides together. The declared one may count tokens that nobody would buy.
  public static double? Liquidity(NetQuote q){return !q.Liquidity.HasValue?null:q.RealUsd.HasValue?Math.Min(q.Liquidity.Value,2*q.RealUsd.Value):q.Liquidity;}
  public static NetLook Look(NetSeen s,NetRules r,DateTime utc){
   var x=new NetLook();var q=s.Quote;Action<RefusalKind,string> no=(k,t)=>x.Gates.Add(new NetGate(k,t));
   if(s.Why!=null||q==null||!q.Usable){x.Gates.Add(new NetGate(RefusalKind.Data,"Sem cotação utilizável: "+(s.Why??(q==null?"aguardando":q.Flag??"preço ou liquidez não informados")),true));return x;}
   if((utc-q.Received).TotalSeconds>QuoteSeconds||q.Received>utc.AddSeconds(5)){x.Gates.Add(new NetGate(RefusalKind.Data,"Cotação desatualizada",true));return x;}
   if(!s.KnownMoney)no(RefusalKind.Market,"O pool paga em outro token, e não na moeda da rede ou em dólar");
   x.Liquidity=Liquidity(q);x.Age=s.Created.HasValue?(double?)(utc-s.Created.Value).TotalMinutes:null;
   var old=s.Series.Where(y=>y.Volume5.HasValue&&(q.Received-y.Received).TotalMinutes>=4.5&&(q.Received-y.Received).TotalMinutes<=8).OrderBy(y=>(q.Received-y.Received).TotalMinutes).FirstOrDefault();
   if(old!=null&&old.Volume5>0&&q.Volume5.HasValue){x.VolumeRatio=q.Volume5/old.Volume5;x.Growth=(x.VolumeRatio-1)*100;}
   x.Score=Math.Round(Part(x.Liquidity,50000,25)+Part(q.Volume5,10000,25)+Part(q.Change5,30,20)+(q.Buys5+q.Sells5>0?Math.Max(0,(q.Buys5.Value/(double)(q.Buys5.Value+q.Sells5.Value)-.5)*2)*20:0)+Part(x.Growth,100,10));
   // The most careful profile that accepts it. When none does, the reasons are the ones of the least careful, which are the last word.
   var limits=r.Profiles??NetProfile.For(r.Chain);foreach(var p in limits){var g=Profile(p,q,x);if(g.Count==0){x.Profile=PaperProfile.Find(p.Name);break;}if(p==limits[limits.Length-1])x.Gates.AddRange(g);}
   if(!q.Change5.HasValue||!q.Buys5.HasValue||!q.Sells5.HasValue)no(RefusalKind.Data,"Variação ou negócios de 5 min não informados");else if(q.Change5<=0||q.Buys5<=q.Sells5)no(RefusalKind.Market,"Sem alta com mais compras que vendas");
   var all=Candles(s.Series,utc);var c=all.Skip(Math.Max(0,all.Count-Bars)).ToList();x.Minutes=c.Count;
   if(c.Count<Bars)x.Gates.Add(new NetGate(RefusalKind.Data,"Observando o gráfico: "+c.Count+" de "+Bars+" minutos",true));
   else if(c[c.Count-1].Time-c[0].Time>=MaxSpan||utc.Ticks/TimeSpan.TicksPerMinute-c[c.Count-1].Time>2)x.Gates.Add(new NetGate(RefusalKind.Data,"Gráfico com falhas de leitura",true));
   else{
    var t=new Token();ChartResearch.Analyze(t,c);x.Structure=t.Structure;if(t.Structure=="Baixa LH/LL"||t.Structure=="Rompimento baixa")no(RefusalKind.Market,"Gráfico em baixa");if(t.Uniformity<.08)no(RefusalKind.Market,"Preço sobe em passos uniformes demais (indício)");
    bool up=t.Structure=="Alta HH/HL"||t.Structure=="Rompimento alta";x.Setup=up&&x.VolumeRatio>=1?"Momentum":x.Age>=0&&x.Age<=60?"New Pool":null;if(x.Setup==null)no(RefusalKind.Market,"Nenhum setup: sem alta com volume e pool acima de 60 min");
   }return x;
  }
  static List<NetGate> Profile(NetProfile p,NetQuote q,NetLook x){
   var g=new List<NetGate>();Action<RefusalKind,string> no=(k,t)=>g.Add(new NetGate(k,t));Func<double,string> usd=v=>v.ToString("#,0",CultureInfo.InvariantCulture).Replace(',','.');
   if(!x.Liquidity.HasValue)no(RefusalKind.Data,"Liquidez não verificada");else if(x.Liquidity<p.MinLiq)no(RefusalKind.Market,"Liquidez abaixo de US$ "+usd(p.MinLiq));
   if(!q.Volume5.HasValue)no(RefusalKind.Data,"Volume de 5 min não informado");else if(q.Volume5<p.MinVol)no(RefusalKind.Market,"Volume de 5 min abaixo de US$ "+usd(p.MinVol));
   if(x.Score<p.MinScore)no(RefusalKind.Market,"Oportunidade abaixo de "+p.MinScore);
   if(!ObservationResearch.Positive(q.Cap))no(RefusalKind.Data,"Market cap não informado");else if(q.Cap<p.MinCap)no(RefusalKind.Market,"Market cap abaixo de US$ "+usd(p.MinCap));else if(q.Cap>p.MaxCap)no(RefusalKind.Market,"Market cap acima de US$ "+usd(p.MaxCap));
   if(!(x.Age>=0))no(RefusalKind.Data,"Idade do pool não informada");else if(x.Age<p.MinAge)no(RefusalKind.Market,"Pool jovem demais");else if(x.Age>p.MaxAge)no(RefusalKind.Market,"Pool acima da idade máxima");return g;
  }
  // Two prices of different sources, close in time.
  public static NetGate Second(NetPrice a,NetPrice b,double maxPct){
   if(b==null||!b.Ok)return new NetGate(RefusalKind.Data,"Segundo preço indisponível"+(b==null||b.Why==null?"":": "+b.Why),true);if(a.Origin==b.Origin)return new NetGate(RefusalKind.Data,"O segundo preço veio da mesma fonte",true);
   if(Math.Abs((a.At-b.At).TotalSeconds)>90)return new NetGate(RefusalKind.Data,"Os dois preços são de momentos diferentes",true);return Math.Abs(b.Price.Value/a.Price.Value-1)*100>maxPct?new NetGate(RefusalKind.Data,"Os dois preços divergem mais de "+maxPct.ToString("0.#",CultureInfo.InvariantCulture)+"%"):null;
  }
 }

 // What the window shows of one network, copied at once.
 public sealed class NetHeld {public NetPosition Position;public double? Price,Net,NetPct,WholePct;public DateTime PriceAt;public string Origin,Why;public bool Isolated;}
 public sealed class NetDeskView {
  public string Chain,Name,State,Cohort,Block,CostText;public bool Working,Trouble,Damaged,Unread;public double Start,High;public double? Cash,Equity,Realized,CostUsd,RoundTrip,Coin,Paid;public DateTime CostAt,LastExit,LastEntry;public int Known,Wins,Losses,Closed;public NetHeld[] Held=new NetHeld[0];public NetSale[] Sales=new NetSale[0];
  public KeyValuePair<string,int>[] Funnel=new KeyValuePair<string,int>[0],Reasons=new KeyValuePair<string,int>[0];public string[] Watching=new string[0],Notes=new string[0];public NetRules Rules;public string LastFault;
 }
 public sealed class NetForce {public NetRules Rules;public NetCharge Charge;public string Cohort;}
 public sealed class NetNews {public string Text,Icon;public bool Bad;}

 // The cycle of one network in Paper Mode. Exits and Entries run in two threads: a slow audit never delays a stop. Nothing here can send an order: a purchase is a line in the book.
 public sealed class NetTrader {
  public const string Single="Carteira única";public const int AuditSeconds=180,CostSeconds=300,AskSeconds=15,RestSeconds=120,CostMinutes=15,IsolateMinutes=30,DoubtSeconds=120,MostWatches=3,AuditsPerStep=2,MarkSeconds=60,RepeatMinutes=30;
  public readonly string Chain,Wallet,Name;public readonly NetBook Book;readonly Func<DateTime> utc;readonly Func<double> mono;readonly Func<double?,NetCost> cost;readonly object gate=new object();NetRules rules;
  readonly Dictionary<string,Mark> marks=new Dictionary<string,Mark>(StringComparer.Ordinal);readonly List<Watch> watches=new List<Watch>();readonly Dictionary<string,double> rests=new Dictionary<string,double>(StringComparer.Ordinal);readonly Queue<NetNews> news=new Queue<NetNews>();readonly Dictionary<string,Told> told=new Dictionary<string,Told>(StringComparer.Ordinal);
  NetCharge charge;double chargeAt=double.NegativeInfinity,nextCost=double.NegativeInfinity,markAt=double.NegativeInfinity,high,savedHigh;double? coin;DateTime coinAt;string state="começando",block,fault,costText,nodes;bool working,loaded,damaged,closed;KeyValuePair<string,int>[] funnel=new KeyValuePair<string,int>[0],reasons=new KeyValuePair<string,int>[0];int known;DateTime lastExit,lastEntry;
  static readonly System.Diagnostics.Stopwatch since=System.Diagnostics.Stopwatch.StartNew();
  sealed class Mark {public double Opened,Audited=double.NegativeInfinity,PricedAt,WholeBefore,Doubt=double.NegativeInfinity,LastPeak;public DateTime PriceAt,Before,Moved;public double? Price,Net,Whole;public string Origin,Why,Critical,WhyTold;public bool Stuck,Isolated;public int Empty;public NetQuote Quote;public NetFill Fill;}
  sealed class Watch {public NetSeen Seen;public NetLook Look;public NetQuote Last;public double Since,Planned,Asked=double.NegativeInfinity;public double? Base;public NetQuote Dex;public NetQuote Newest;public bool Queue,Done;public DateTime Decided;public SafetyVerdict Safety;}
  sealed class Told {public double At;public string What;public bool Safety;}
  // cost = asks the network what a trade costs; it waits for the internet.
  public NetTrader(string chain,string folder,string build,NetRules rules,Func<double?,NetCost> cost,Func<DateTime> utc=null,Func<double> mono=null,string wallet=null,string name=null){Chain=chain;Wallet=wallet??Single;Name=name??Chains.Find(chain).Name;this.rules=rules;this.cost=cost;this.utc=utc??(()=>DateTime.UtcNow);this.mono=mono??(()=>since.Elapsed.TotalSeconds);Book=new NetBook(chain,folder,build);}
  public NetRules Rules{get{lock(gate)return rules.Copy();}}
  public string Cohort{get{var s=NetDesks.Scanner(Chain);var a=NetDesks.Safety;return Rules.Cohort(s==null?"":s.Rules,a==null?"":a.RulesOf(Chain));}}
  // For who only studies: copies, taken together. Charge null = the network was not read yet.
  public NetForce InForce(){string cohort=Cohort;lock(gate)return new NetForce{Rules=rules.Copy(),Charge=charge==null?null:charge.Copy(),Cohort=cohort};}
  // Null = done. The open positions keep the rules of their purchase.
  public string Change(NetRules next){string flaw=next.Flaw();if(flaw!=null)return flaw;lock(gate){if(next.Chain!=Chain)return "regras de outra rede";rules=next.Copy();watches.Clear();}return null;}
  public bool Started{get{lock(gate)return loaded&&Book.Opened;}}
  public NetNews[] TakeNews(){lock(gate){var a=news.ToArray();news.Clear();return a;}}
  void Tell(string text,string icon,bool bad=false){news.Enqueue(new NetNews{Text=Name+": "+text,Icon=icon,Bad=bad});while(news.Count>50)news.Dequeue();}

  // ---- The wallet. False = it cannot be read, and then nothing operates.
  bool Ready(){
   if(closed||damaged)return false;if(loaded)return true;
   try{Book.Load();}catch(Exception e){if(e is System.IO.IOException&&!(e is System.IO.FileNotFoundException)||e is UnauthorizedAccessException){fault="a carteira não pôde ser lida agora: "+e.GetType().Name;return false;}damaged=true;fault=e is System.IO.InvalidDataException?e.Message:"a carteira não pôde ser lida: "+e.GetType().Name;Tell(fault,"triangle-alert",true);return false;}
   loaded=true;fault=null;high=savedHigh=Book.High;foreach(var n in Book.Notes)Tell(n,"activity");if(Book.Blocked!=null)Tell(Book.Blocked,"triangle-alert",true);double t=mono();var now=utc();
   // The age of a position goes on with a counter that the clock of Windows does not move.
   foreach(var p in Book.Positions){marks[p.Id]=new Mark{Opened=t-Math.Max(0,(now-p.Opened).TotalSeconds),PricedAt=t,LastPeak=p.PeakPct};TradeFeed.Publish(Entry(p,"reabertura do programa",null,null));}return true;
  }
  internal bool Holding{get{lock(gate)return Ready()&&Book.Positions.Count>0;}}
  // The price after the sale. It is asked again when the program opens, and to a scanner that is new: only the book remembers what was sold.
  INetScanner followedBy;readonly HashSet<string> followed=new HashSet<string>(StringComparer.Ordinal);
  void FollowSold(INetScanner s){
   var ask=new List<KeyValuePair<AssetKey,DateTime>>();lock(gate){if(!ReferenceEquals(s,followedBy)){followedBy=s;followed.Clear();}var now=utc();for(int i=Book.Sales.Count-1;i>=0;i--){var x=Book.Sales[i];if((now-x.At).TotalHours>=24)break;if(!x.Last||!(x.Price>0)||!followed.Add(x.Id))continue;var p=Book.Bought.FirstOrDefault(y=>y.Id==x.PositionId);if(p!=null)ask.Add(new KeyValuePair<AssetKey,DateTime>(p.Key(Chain),x.At.AddHours(24)));}}
   foreach(var k in ask)s.Follow(k.Key,k.Value,true);
  }
  void HoldAll(INetScanner s){AssetKey[] keys;lock(gate)keys=Book.Positions.Select(p=>p.Key(Chain)).Concat(watches.Select(w=>w.Seen.Key)).Distinct().ToArray();NetDesks.Hold(s,Book.Folder,keys);}
  NetCharge Charge(){return charge!=null&&mono()-chargeAt<=3600?charge:NetCharge.Of(Chain,charge==null?(double?)null:charge.CoinUsd,charge==null?(double?)null:charge.SwapUsd,utc());}

  // ---- Exits, about each 5 seconds. It only reads the memory of the scanner.
  public void ExitStep(){
   var s=NetDesks.Scanner(Chain);NetPosition[] open;lock(gate){if(!Ready())return;open=Book.Positions.ToArray();if(open.Length==0)lastExit=utc();}if(s!=null)FollowSold(s);if(open.Length==0)return;if(s!=null)HoldAll(s);bool sold=false;
   foreach(var p in open){NetPrice price=null;try{if(s!=null)price=s.Price(p.Key(Chain));}catch(Exception e){price=new NetPrice{Why="o scanner falhou: "+e.GetType().Name};}lock(gate){if(!closed&&Book.Positions.Contains(p)&&Judge(p,price))sold=true;}}
   lock(gate){lastExit=utc();SaveMarks(false);}if(s==null||!sold)return;FollowSold(s);HoldAll(s);
  }
  // True = nothing is left of the position.
  bool Judge(NetPosition p,NetPrice price){
   var m=marks[p.Id];double t=mono();var now=utc();var r=p.Rules;string why=price==null?"sem resposta do scanner":price.Why??(price.Ok?null:"sem preço");
   if(why==null&&((now-price.At).TotalSeconds>r.ExitQuoteSeconds||(price.At-now).TotalSeconds>5))why="preço de "+Math.Round((now-price.At).TotalSeconds)+" s atrás";NetFill fill=null;
   if(why==null){fill=NetMath.Sell(p.Tokens,price.Quote,p.SellTax,Charge(),r.SlipPct,!p.Approved,p.Deposit,m.Stuck);if(!fill.Ok)why=fill.Why;}
   if(why!=null){
    m.Why=why;m.Net=null;bool lost=!m.Isolated&&t-m.PricedAt>IsolateMinutes*60;if(lost||why!=m.WhyTold){m.WhyTold=why;TradeFeed.Publish(new TradeMark{Asset=p.Key(Chain),PositionId=p.Id,Source=price==null?null:price.Origin,KnownAt=now,Why=why,Alert=m.Critical,Isolated=lost||m.Isolated});}
    // A known danger does not wait for a price when nobody can sell: the tokens are worth nothing.
    if(m.Stuck&&m.Critical!=null)return Leave(p,m,"Alerta de segurança: "+m.Critical,m.Quote==null?0:m.Quote.Price.Value,0,null,p.Tokens,true,false);
    if(lost){m.Isolated=true;Tell(p.Symbol+" sem preço há "+IsolateMinutes+" min. Conta como perda total nos limites até o preço voltar.","triangle-alert",true);}return false;
   }
   bool fresh=m.Quote==null||price.At!=m.PriceAt;if(fresh){m.Before=m.PriceAt;m.WholeBefore=m.Whole??0;if(m.Price!=price.Price)m.Moved=price.At;}m.PricedAt=t;m.PriceAt=price.At;m.Price=price.Price;m.Quote=price.Quote;m.Origin=price.Origin;m.Why=m.WhyTold=null;m.Isolated=false;m.Empty=0;m.Fill=fill;m.Net=fill.Usd;
   double net=(fill.Usd/p.Cost-1)*100,whole=(p.Proceeds+fill.Usd-p.Spent)/p.Spent*100;m.Whole=whole;p.PeakPct=Math.Max(p.PeakPct,whole);if(!p.BestPct.HasValue||whole>p.BestPct){p.BestPct=whole;p.BestAt=NetBook.Ms(now);}if(!p.WorstPct.HasValue||whole<p.WorstPct){p.WorstPct=whole;p.WorstAt=NetBook.Ms(now);}
   if(fresh)TradeFeed.Publish(new TradeMark{Asset=p.Key(Chain),PositionId=p.Id,Source=price.Origin,KnownAt=price.At,Price=price.Price,Liquidity=price.Quote.Liquidity,Pool=OrderPool.Of(price.Quote),Alert=m.Critical,Net=p.Proceeds+fill.Usd-p.Spent});
   string reason=NetMath.Exit(r,p.Partial,p.PeakPct,p.EntryLiquidity??0,net,whole,NetFilter.Liquidity(price.Quote),m.Critical,(t-m.Opened)/60);
   if(reason!=null)return Leave(p,m,reason,price.Price.Value,fill.Usd,fill,p.Tokens,true,false);
   if(NetMath.TakePartial(r,p.Partial,net)){double part=p.Tokens*r.PartialPct/100;var f=NetMath.Sell(part,price.Quote,p.SellTax,Charge(),r.SlipPct,!p.Approved,0);double had=p.Tokens;if(f.Ok&&f.Usd>0)Leave(p,m,"Alvo de "+r.TakeProfit.ToString("0.#",CultureInfo.InvariantCulture)+"%",price.Price.Value,f.Usd,f,part,false,false);
    // The cash already has this part. What is left is counted again, or the wallet would have the same tokens twice and a peak that never existed.
    if(p.Tokens<had){m.Fill=NetMath.Sell(p.Tokens,price.Quote,p.SellTax,Charge(),r.SlipPct,!p.Approved,p.Deposit);m.Net=m.Fill.Ok?(double?)m.Fill.Usd:null;}}
   return false;
  }
  bool Leave(NetPosition p,Mark m,string reason,double price,double received,NetFill fill,double tokens,bool last,bool drained){
   var now=utc();double before=p.Tokens;var s=Book.Sell(p,tokens,received,price,reason,now,(mono()-m.Opened)/60,last,drained);if(s==null){fault=Book.Fault;return false;}fault=null; // a sale that the disk refused is tried again in the next step
   TradeFeed.Publish(new TradeSale{Chain=Chain,Wallet=Wallet,PositionId=p.Id,SaleId=s.Id,Reason=reason,TriggeredAt=now,At=now,TriggerPrice=price>0?(double?)price:null,Price=price,Quantity=s.Tokens,Received=received,Pnl=s.Pnl,Liquidity=m.Quote==null?null:m.Quote.Liquidity,Costs=fill==null?null:fill.Costs,Final=last,Drained=drained||!(price>0)});
   DiagnosticsLog.Write("redes_operacoes","rede,coorte,lado,posicao,ativo,simbolo,motivo,preco,quantidade,valor,resultado,resultado_posicao,caixa",Chain,p.Cohort,last?"venda":"venda parcial",p.Id,p.Address,p.Symbol,reason,price,s.Tokens,received,s.Pnl,s.TotalPnl,Book.Cash);
   Times(p,m,reason,s,now);
   Tell((last?"vendeu ":"vendeu parte de ")+p.Symbol+" (simulado). "+reason+". Resultado "+(s.Pnl>=0?"+":"-")+"US$ "+Math.Abs(last?s.TotalPnl.Value:s.Pnl).ToString("0.00",CultureInfo.InvariantCulture),(last?s.TotalPnl:s.Pnl)<0?"trending-down":"trending-up");if(last)marks.Remove(p.Id);return last;
  }
  // The moments of one exit, apart: when the information was taken, when the one before it was, when the price last changed, the decision and the sale. Between the last
  // reading that still allowed to stay and the first one that asked to leave nobody saw the price, and that wait belongs to the source, not to the decision.
  void Times(NetPosition p,Mark m,string reason,NetSale s,DateTime decided){
   if(m.Quote==null)return;var ready=utc();DiagnosticsLog.Write("redes_saidas_tempos","rede,posicao,simbolo,motivo,origem,leitura_anterior_utc,resultado_anterior_pct,preco_mudou_utc,primeira_violacao_utc,resultado_violacao_pct,decidido_utc,vendido_utc,sem_ver_o_preco_s,idade_da_informacao_s,decisao_ate_venda_s",
    Chain,p.Id,p.Symbol,reason,m.Origin,m.Before==DateTime.MinValue?null:(DateTime?)m.Before,m.Before==DateTime.MinValue?null:(double?)m.WholeBefore,m.Moved==DateTime.MinValue?null:(DateTime?)m.Moved,m.PriceAt,m.Whole,decided,s.At,m.Before==DateTime.MinValue?null:(double?)(m.PriceAt-m.Before).TotalSeconds,(decided-m.PriceAt).TotalSeconds,(ready-decided).TotalSeconds);
  }
  // The peak of the trailing and the extremes survive a power cut: at once when the peak that decides grew, and each minute for the rest.
  void SaveMarks(bool force){
   double? now=Value();if(now.HasValue)high=Math.Max(high,now.Value);double t=mono();bool peak=Book.Positions.Any(p=>p.Partial&&p.PeakPct-marks[p.Id].LastPeak>=.5);if(!force&&!peak&&(t-markAt<MarkSeconds||Book.Positions.Count==0&&high-savedHigh<.01)||!Book.Opened)return;
   markAt=t;string text=Marked();if(text==marked&&high-savedHigh<.01&&fault==null)return;if(Book.Mark(high)){fault=null;marked=text;savedHigh=high;foreach(var p in Book.Positions)marks[p.Id].LastPeak=p.PeakPct;}else fault=Book.Fault;
  }
  // The same line again would only make the book bigger: a position without a price stays open for days.
  string marked;string Marked(){return string.Join("|",Book.Positions.Select(p=>string.Join(";",new object[]{p.Id,p.PeakPct,p.BestPct,p.WorstPct,p.SellTax}.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)))));}
  // The disk that refused is tried again in each step, also without a position: a refusal of a moment never stops the network until the program is opened again. While it refuses, nothing is bought.
  void Again(){lock(gate){if(fault==null||!Book.Opened)return;if(Book.Mark(high)){fault=null;savedHigh=high;marked=Marked();}else fault=Book.Fault;}}
  // The money and what the positions would give now. Null = one of them has no recent price. After the isolation it counts as zero.
  double? Value(){double v=Book.Cash;foreach(var p in Book.Positions){var m=marks[p.Id];if(m.Net.HasValue&&mono()-m.PricedAt<=60)v+=m.Net.Value;else if(!m.Isolated)return null;}return v;}

  // ---- Limits of the wallet. Null = it may buy.
  string Stop(DateTime now){
   if(Book.Blocked!=null)return Book.Blocked;if(fault!=null)return "Falha: "+fault;if(nodes!=null)return nodes;double? value=Value();if(!value.HasValue)return "Risco desconhecido: posição sem preço recente";
   var today=Book.Sales.Where(s=>s.At.ToLocalTime().Date==now.ToLocalTime().Date).ToArray();double open=Book.Positions.Sum(p=>Math.Min(0,(marks[p.Id].Net??0)-p.Cost));int row=today.Reverse().Where(s=>s.Last).TakeWhile(s=>s.TotalPnl<0).Count();
   if(today.Sum(s=>s.Pnl)+open<=-rules.DayLoss)return "Limite de perda do dia";if(row>=rules.LossRow)return "Limite de perdas seguidas no dia";double top=Math.Max(high,Book.Cash+Book.Positions.Sum(p=>p.Cost));if(top>0&&(1-value.Value/top)*100>=rules.DrawdownPct)return "Drawdown máximo";
   if(Book.Positions.Count>=rules.MaxPositions)return "Todas as "+rules.MaxPositions+" posições em uso";if(Book.Positions.Sum(p=>Math.Max(p.Cost,marks[p.Id].Net??0))+rules.Entry>rules.Exposure+1e-9)return "Limite de exposição";return Book.Cash<rules.Entry?"Saldo menor que a entrada":null;
  }

  // ---- Entries. on = the person lets this network buy. It waits for the internet.
  public void EntryStep(bool on,string pause=null){
   var s=NetDesks.Scanner(Chain);var a=NetDesks.Safety;lock(gate){if(!Ready()||on&&!Book.Begin(rules.Start)){if(Book.Fault!=null&&!damaged)fault=Book.Fault;state=damaged?"carteira ilegível":fault??"começando";working=false;block=fault;return;}}
   Again();if(s!=null)Coin(s);if(on||Holding)Costs();if(a!=null)Watchful(s,a);
   if(!on||pause!=null||s==null||a==null){lock(gate){watches.Clear();working=false;state=!on?Book.Positions.Count>0?"compras desligadas, posições em acompanhamento":"desligada":pause??(s==null?"scanner ausente":"auditoria ausente");block=null;funnel=reasons=new KeyValuePair<string,int>[0];}return;}
   var seen=s.Candidates();var health=s.Health();
   // What is judged needs the chain. While no node answers nothing is bought, and the exits go on with the market price.
   lock(gate)nodes=health!=null&&health.Degraded?"Os nós da rede não respondem":null;foreach(var w in Waiting())Follow(w,s,a);HoldAll(s);
   var now=utc();string stop;NetRules r;lock(gate){stop=Stop(now);r=rules.Copy();known=seen.Length;block=stop;}
   int[] n=new int[6];var why=new Dictionary<string,int>(StringComparer.Ordinal);var next=new List<KeyValuePair<NetSeen,NetLook>>();Action<string> add=t=>{int k;why.TryGetValue(t,out k);why[t]=k+1;};
   foreach(var x in seen){n[0]++;bool old;lock(gate)old=Book.Already(x.Key.Address);var look=NetFilter.Look(x,r,now);if(old){if(look.Gates.Count==0)Weigh(DeskWeigh.Judged,x,x.Quote,look,a.Last(x.Key),r,stop,new List<NetGate>{new NetGate(RefusalKind.Portfolio,"Ativo já operado nesta carteira")});look.Gates.Insert(0,new NetGate(RefusalKind.Portfolio,"Ativo já operado nesta carteira"));}
    if(look.Gates.Count>0){add(Kind(look.Gates[0].Text));Refuse(x,look,null,look.Gates);continue;}n[1]++;next.Add(new KeyValuePair<NetSeen,NetLook>(x,look));}
   int asked=0;foreach(var x in next.OrderByDescending(x=>x.Value.Score)){
    if(closed)return;Action<List<NetGate>,SafetyVerdict> weigh=(g1,v1)=>Weigh(DeskWeigh.Judged,x.Key,x.Key.Quote,x.Value,v1,r,stop,g1);var k=x.Key.Key;double rest;bool resting;lock(gate)resting=rests.TryGetValue(k.ToString(),out rest)&&mono()<rest;if(resting){add("Observado há pouco, espera nova tentativa");weigh(new List<NetGate>{new NetGate(RefusalKind.Data,"Observado há pouco, espera nova tentativa",true)},a.Last(k));continue;}var c=Spend(x.Key.Quote,0,0,r);if(c!=null){add(Kind(c.Text));Refuse(x.Key,x.Value,null,new List<NetGate>{c});weigh(new List<NetGate>{c},a.Last(k));continue;}n[2]++;
    var v=a.Last(k);if(v==null||utc()>=v.ExpiresAt||utc()<v.KnownAt.AddMinutes(-1)){if(asked>=AuditsPerStep){add("Na fila da auditoria");weigh(new List<NetGate>{new NetGate(RefusalKind.Data,"Na fila da auditoria",true)},null);continue;}var before=v;v=Audit(a,k,x.Key.Quote,StudyPriority.Normal);if(v==null||!ReferenceEquals(v,before))asked++;} // the same answer again came from the memory, and does not take the place of who was never audited
    var g=Allowed(v,k);if(g.Count>0){add(Kind(g[0].Text));Refuse(x.Key,x.Value,v,g);weigh(g,v);if(!g.All(y=>y.Wait))s.Follow(k,utc().AddHours(24));continue;}n[3]++;
    c=Spend(x.Key.Quote,v.BuyTaxPct,v.SellTaxPct,r,v.MostTokens);if(c==null&&stop!=null)c=new NetGate(RefusalKind.Portfolio,stop);if(c!=null){add(Kind(c.Text));Refuse(x.Key,x.Value,v,new List<NetGate>{c});weigh(new List<NetGate>{c},v);s.Follow(k,utc().AddHours(24));continue;}n[4]++;weigh(new List<NetGate>(),v);
    lock(gate){if(watches.Count>=MostWatches||watches.Any(w=>w.Seen.Key.Address==k.Address))continue;watches.Add(new Watch{Seen=x.Key,Look=x.Value,Last=x.Key.Quote,Since=mono(),Planned=x.Key.Quote.Price.Value,Decided=now,Safety=v});}
   }HoldAll(s);
   lock(gate){lastEntry=utc();working=health==null||health.Working;state=health!=null&&!health.Working?health.State??"scanner parado":stop!=null?"compras bloqueadas":watches.Count>0?"confirmando compra":"procurando";
    funnel=new[]{"Encontrados","Passaram no mercado","Custo aceitável","Aprovados na segurança","Elegíveis"}.Select((t,i)=>new KeyValuePair<string,int>(t,n[i])).ToArray();reasons=why.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).ToArray();}
  }
  // The counts join the same reason with different numbers.
  static string Kind(string t){int i=t.IndexOf(": ",StringComparison.Ordinal);return i>0?t.Substring(0,i):t;}
  Watch[] Waiting(){lock(gate)return watches.ToArray();}
  SafetyVerdict Audit(ISafetyDesk a,AssetKey k,NetQuote q,StudyPriority p){try{return a.Audit(k,q,p);}catch(Exception e){lock(gate)Tell("a auditoria falhou ("+e.GetType().Name+"). Nada foi aprovado.","triangle-alert",true);return null;}}
  List<NetGate> Allowed(SafetyVerdict v,AssetKey k){
   if(v!=null&&v.Allows(k,utc())){var g=new List<NetGate>();if(v.BuyTaxPct>rules.MaxTaxPct||v.SellTaxPct>rules.MaxTaxPct||v.BuyTaxPct<0||v.SellTaxPct<0)g.Add(new NetGate(RefusalKind.Safety,"Imposto acima de "+rules.MaxTaxPct+"%"));return g;}
   if(v==null)return new List<NetGate>{new NetGate(RefusalKind.Data,"Auditoria sem resposta",true)};bool refused=v.State==SafetyState.Refused;var all=(v.Reasons??new string[0]).Select(t=>new NetGate(refused?RefusalKind.Safety:RefusalKind.Data,t,!refused)).ToList();if(all.Count==0)all.Add(new NetGate(RefusalKind.Data,refused?"Recusado na segurança":"Laudo vencido ou incompleto",!refused));return all;
  }
  // The cost of the network has to be read, and recent, to buy.
  NetGate Spend(NetQuote q,double? buyTax,double? sellTax,NetRules r,double? most=null){
   if(charge==null||!charge.Measured||mono()-chargeAt>CostMinutes*60)return new NetGate(RefusalKind.Data,"Custo da rede ainda não lido",true);var buy=NetMath.Buy(r.Entry,q,buyTax,charge,r.SlipPct);bool dear=!buy.Ok&&buy.Why.Contains("cobra mais");if(!buy.Ok)return new NetGate(dear?RefusalKind.Cost:RefusalKind.Data,"Compra sem conta possível: "+buy.Why,!dear); // what is missing may still arrive, and a wait is not a refusal
   if(most.HasValue&&!(buy.Moved<=most))return new NetGate(RefusalKind.Safety,"Compra acima do limite do contrato");double? round=NetMath.RoundTripPct(r.Entry,q,buyTax,sellTax,charge,r.SlipPct);return !round.HasValue?new NetGate(RefusalKind.Data,"Custo de ida e volta desconhecido"):round>=r.Stop?new NetGate(RefusalKind.Cost,"Custo de ida e volta maior que o stop: "+round.Value.ToString("0.#",CultureInfo.InvariantCulture)+"%"):null;
  }
  // An order needs two more quotes that are really new: one to confirm it and another one to fill it. Everything is checked again each time.
  void Follow(Watch w,INetScanner s,ISafetyDesk a){
   double age=mono()-w.Since;NetRules r;lock(gate)r=rules.Copy();var k=w.Seen.Key;if(age>(w.Queue?r.QueueMost:r.WatchMost)){Drop(w,new NetGate(RefusalKind.Data,w.Queue?"Ordem expirou sem cotação nova":"Observação expirou sem cotação nova"));return;}if(!w.Queue&&age<r.WatchLeast)return;
   // What waits here is already quoted with the positions, from the reserves of the chain and together with them. Asking for each one would spend the quota that finds the other markets.
   var price=s.Price(k);NetPrice other=null;bool chain=price!=null&&price.Ok&&price.Quote!=null&&price.Origin=="cadeia"&&price.At>w.Last.Received;
   if(chain){other=s.Cross(k);bool moved=w.Base.HasValue&&price.Price!=w.Base,dex=other!=null&&other.Ok&&other.Quote!=null;if(!w.Base.HasValue)w.Base=price.Price;if(!moved&&(!dex||Same(other.Quote,w.Dex??w.Last)))return;}
   else{if(mono()-w.Asked<AskSeconds)return;w.Asked=mono();price=s.Fresh(k);}
  if(price==null||!price.Ok||price.Quote==null||price.At<=w.Last.Received||(utc()-price.At).TotalSeconds>r.QuoteSeconds)return;var q=Complete(price.Quote,chain&&other!=null&&other.Ok&&other.Quote!=null?other.Quote:w.Last);if(!chain&&Same(q,w.Last))return;w.Newest=q;
   var seen=new NetSeen{Key=k,Quote=q,Discovered=w.Seen.Discovered,Created=w.Seen.Created,From=w.Seen.From,KnownMoney=w.Seen.KnownMoney,Series=w.Seen.Series.Concat(new[]{q}).ToArray()};var look=NetFilter.Look(seen,r,utc());if(look.Gates.Count>0){Drop(w,look.Gates.ToArray());return;}
   if(!w.Queue){lock(gate){w.Queue=true;w.Since=mono();if(chain){w.Base=price.Price;if(other!=null&&other.Ok)w.Dex=other.Quote;}w.Planned=q.Price.Value;w.Last=q;w.Seen=seen;w.Look=look;w.Decided=utc();}Weigh(DeskWeigh.Queued,seen,q,look,w.Safety,r,null,new List<NetGate>());return;}
   if(Math.Abs(q.Price.Value/w.Planned-1)*100>r.FillTolerancePct){Drop(w,new NetGate(RefusalKind.Market,"Preço fugiu mais de "+r.FillTolerancePct+"% antes da compra"));return;}
   var v=Audit(a,k,q,StudyPriority.Normal);var g=Allowed(v,k);if(g.Count>0){w.Safety=v;Drop(w,g.ToArray());return;}
   // What is being confirmed is already held by the scanner, so its price may already be the one of the chain. It is the second voice then, and Cross would answer with the first one.
   if(other==null){other=s.Price(k);if(other==null||!other.Ok||other.Origin==price.Origin)other=s.Cross(k);}var second=NetFilter.Second(price,other,r.MaxGapPct);if(second!=null){if(second.Wait&&age+15<r.QueueMost)return;Drop(w,second);return;}
   lock(gate){
    // The audit and the second price took time, and the quote may have grown old meanwhile.
    if(closed||!watches.Contains(w)||(utc()-price.At).TotalSeconds>r.QuoteSeconds)return;w.Seen=seen;w.Look=look;w.Safety=v;w.Done=true;string stop=Stop(utc());var c=stop!=null?new NetGate(RefusalKind.Portfolio,stop):Book.Already(k.Address)?new NetGate(RefusalKind.Portfolio,"Ativo já operado nesta carteira"):Spend(q,v.BuyTaxPct,v.SellTaxPct,r,v.MostTokens);if(c!=null){Drop(w,c);return;}w.Done=false;
    Fill(w,q,look,v,r);
   }
  }
  // A price of the chain has no volume nor trades. They are the ones of the last answer of the market, while it is recent.
  // The same market data again: nobody traded and the window of five minutes did not move, or the source repeated its answer.
  static bool Same(NetQuote a,NetQuote b){return a.Price==b.Price&&a.Volume5==b.Volume5&&a.Buys5==b.Buys5&&a.Sells5==b.Sells5;}
  static NetQuote Complete(NetQuote q,NetQuote o){
   if(q.Volume5.HasValue&&q.Change5.HasValue&&q.Cap.HasValue||(q.Received-o.Received).TotalSeconds>NetFilter.QuoteSeconds)return q;var c=q.Copy();c.Volume5=q.Volume5??o.Volume5;c.Buys5=q.Buys5??o.Buys5;c.Sells5=q.Sells5??o.Sells5;c.Change5=q.Change5??o.Change5;c.Cap=q.Cap??(o.Cap.HasValue&&o.Price>0?o.Cap*q.Price/o.Price:null);c.Liquidity=q.Liquidity??o.Liquidity;return c;
  }
  void Fill(Watch w,NetQuote q,NetLook look,SafetyVerdict v,NetRules r){
   var f=NetMath.Buy(r.Entry,q,v.BuyTaxPct,charge,r.SlipPct);if(!f.Ok)return;var now=utc();
   var p=new NetPosition{Id=Chain+"-"+now.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture)+"-"+History.Hash(q.Key.ToString(),6),Address=q.Key.Address,Pair=q.Key.Pair,Dex=q.Key.Dex,Symbol=string.IsNullOrWhiteSpace(q.Symbol)?w.Seen.Quote.Symbol??"?":q.Symbol,QuoteToken=q.QuoteToken,Strategy=look.Setup,Profile=look.Profile.Name,Cohort=Cohort,Opened=NetBook.Ms(now),PairCreated=w.Seen.Created.HasValue?(DateTime?)NetBook.Ms(w.Seen.Created.Value):null,EntryPrice=q.Price.Value,Tokens=f.Tokens,Bought=f.Tokens,Cost=r.Entry,Spent=r.Entry,Deposit=f.Deposit,EntryLiquidity=NetFilter.Liquidity(q),SellTax=v.SellTaxPct,Rules=r};
   if(!Book.Buy(p)){fault=Book.Fault;return;}watches.Remove(w);marks[p.Id]=new Mark{Opened=mono(),PricedAt=mono(),Audited=mono(),Quote=q,PriceAt=q.Received,Price=q.Price,Origin=q.Origin,Net=NetMath.Sell(p.Tokens,q,p.SellTax,charge,r.SlipPct,true,p.Deposit).Usd};
   Weigh(DeskWeigh.Bought,w.Seen,q,look,v,r,null,new List<NetGate>());TradeFeed.Publish(Entry(p,look.Setup+", perfil "+look.Profile.Name+", oportunidade "+look.Score,w,f,q,look,v));
   DiagnosticsLog.Write("redes_operacoes","rede,coorte,lado,posicao,ativo,simbolo,motivo,preco,quantidade,valor,resultado,resultado_posicao,caixa",Chain,p.Cohort,"compra",p.Id,p.Address,p.Symbol,look.Setup,p.EntryPrice,p.Tokens,p.Spent,null,null,Book.Cash);Tell("comprou "+p.Symbol+" por US$ "+r.Entry.ToString("0.##",CultureInfo.InvariantCulture)+" (simulado). "+look.Setup,"wallet");
  }
  TradeEntry Entry(NetPosition p,string reason,Watch w,NetFill f,NetQuote q=null,NetLook look=null,SafetyVerdict v=null){
   var e=new TradeEntry{Asset=p.Key(Chain),Cohort=p.Cohort,Wallet=Wallet,Strategy=p.Strategy,PositionId=p.Id,Symbol=p.Symbol,Reason=reason,PairCreatedAt=p.PairCreated,At=p.Opened,Price=p.EntryPrice,Spent=p.Spent,Quantity=p.Bought,Liquidity=p.EntryLiquidity,MaxMinutes=p.Rules.MaxMinutes,Costs=f==null?null:f.Costs,Pool=OrderPool.Of(q)};if(w==null)return e;
   e.DiscoveredAt=w.Seen.Discovered;e.DecidedAt=w.Decided;e.DecisionPrice=w.Planned;var first=w.Seen.Series.FirstOrDefault(x=>x.Usable);if(first!=null)e.DiscoveryPrice=first.Price;e.Traits=Traits(q,look,v);e.Labels=Labels(p.Key(Chain),look);return e;
  }
  Dictionary<string,double?> Traits(NetQuote q,NetLook x,SafetyVerdict v){
   var d=new Dictionary<string,double?>();if(q==null)return d;d[TradeTraits.Liquidity]=x.Liquidity;d[TradeTraits.Volume]=q.Volume5;d[TradeTraits.Change]=q.Change5;d[TradeTraits.Age]=x.Age;d[TradeTraits.Cap]=q.Cap;d[TradeTraits.Buys]=q.Buys5;d[TradeTraits.Sells]=q.Sells5;d[TradeTraits.Score]=x.Score;d["razao_volume_x"]=x.VolumeRatio;
   if(v!=null){d[TradeTraits.BuyTax]=v.BuyTaxPct;d[TradeTraits.SellTax]=v.SellTaxPct;d[TradeTraits.Unknowns]=v.Checks.Count(c=>c.State==SafetyMark.Unknown);}if(charge!=null)d[TradeTraits.RoundTrip]=NetMath.RoundTripPct(rules.Entry,q,v==null?0:v.BuyTaxPct,v==null?0:v.SellTaxPct,charge,rules.SlipPct);TradeTraits.Derive(d);return d;
  }
  static Dictionary<string,string> Labels(AssetKey k,NetLook x){var d=new Dictionary<string,string>{{"dex",k.Dex}};if(x!=null&&x.Profile!=null)d["perfil"]=x.Profile.Name;if(x!=null&&x.Setup!=null)d["setup"]=x.Setup;if(x!=null&&x.Structure!=null)d["grafico"]=x.Structure;return d;}
  // Without the pause, a market that nobody trades would be watched, audited and dropped for ever.
  void Drop(Watch w,params NetGate[] why){lock(gate){if(!watches.Remove(w))return;if(rests.Count>2000)rests.Clear();rests[w.Seen.Key.ToString()]=mono()+RestSeconds;}Weigh(DeskWeigh.Dropped,w.Seen,w.Newest??w.Seen.Quote,w.Look,w.Safety,Rules,null,why.ToList(),w.Done);Refuse(w.Seen,w.Look,w.Safety,why.ToList(),true);}
  // A refusal is told once for each reason. What only waits for time is not a refusal. The audit is always told: a reason of the market from before never hides it.
  void Refuse(NetSeen s,NetLook look,SafetyVerdict v,List<NetGate> gates,bool order=false){
   if(!order&&gates.All(g=>g.Wait))return;bool safety=gates.Any(g=>g.Kind==RefusalKind.Safety);string id=s.Key.ToString(),what=string.Join("|",gates.Select(g=>Kind(g.Text)));lock(gate){Told t;if(told.TryGetValue(id,out t)&&(t.What==what||!order&&!(safety&&!t.Safety)&&mono()-t.At<RepeatMinutes*60))return;if(told.Count>5000)told.Clear();told[id]=new Told{At=mono(),What=what,Safety=safety};}
   var q=s.Quote;var f=new TradeRefusal{Asset=s.Key,Cohort=Cohort,Wallet=Wallet,Strategy=look.Setup,Symbol=q==null?null:q.Symbol,At=utc(),PairCreatedAt=s.Created,Price=q!=null&&q.Usable?q.Price:null,Liquidity=look.Liquidity,Reasons=gates.Select(g=>new RefusalReason{Kind=g.Kind,Text=g.Text,Code=Rejections.Filter(Kind(g.Text))}).ToList(),Pool=OrderPool.Of(q),Audited=v==null?(bool?)null:v.Allows(s.Key,utc()),Labels=Labels(s.Key,look)};if(q!=null){f.Traits=Traits(q,look,v);double? round;if(f.Traits.TryGetValue(TradeTraits.RoundTrip,out round)&&round>=0)f.RoundTripPct=round;}TradeFeed.Publish(f);
  }

  // What was known of a candidate in the instant in which it was weighed. It is only told: who listens cannot change the decision nor delay it.
  void Weigh(string step,NetSeen s,NetQuote q,NetLook look,SafetyVerdict v,NetRules r,string stop,List<NetGate> gates,bool done=false){
   if(!DeskFeed.Heard)return;NetCharge c;double age;lock(gate){c=charge==null?null:charge.Copy();age=charge==null?double.PositiveInfinity:mono()-chargeAt;}
   DeskFeed.Publish(new DeskWeigh{Chain=Chain,Wallet=Wallet,Cohort=Cohort,Step=step,At=utc(),Seen=s,Quote=q,Look=look,Charge=c,ChargeAge=age,Rules=r.Copy(),Safety=v,Stop=stop,Gates=gates.ToArray(),Confirmed=done});
  }

  // ---- What the network charges and the price of its coin.
  void Coin(INetScanner s){
   var c=Chains.Find(Chain);var all=s.Candidates().Select(x=>x.Quote).Where(q=>q!=null&&q.Usable&&q.PriceNative>0&&q.Liquidity>=10000&&(utc()-q.Received).TotalMinutes<10&&(string.Equals(q.QuoteToken,c.Wrapped,c.Form==AddressForm.Evm?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal)||c.Form==AddressForm.Evm&&q.QuoteToken=="0x"+new string('0',40))).Select(q=>q.Price.Value/q.PriceNative.Value).OrderBy(x=>x).ToArray();
   // The middle of several markets, so one wrong quote does not change the coin.
   if(all.Length>0)lock(gate){coin=all[all.Length/2];coinAt=utc();}
  }
  void Costs(){
   double? usd;lock(gate){if(mono()<nextCost)return;usd=coin.HasValue&&(utc()-coinAt).TotalMinutes<10?coin:null;nextCost=mono()+(usd.HasValue?CostSeconds:30);}if(!usd.HasValue||cost==null)return;NetCost c;try{c=cost(usd);}catch(Exception e){c=new NetCost{Fault=NetFault.Unreachable,Why=e.GetType().Name};}
   lock(gate){if(c==null||!c.Ok||!c.SideUsd.HasValue){costText="Leitura do custo falhou"+(c==null||c.Why==null?"":": "+c.Why);nextCost=mono()+60;return;}charge=NetCharge.Of(Chain,usd,c.SideUsd,utc());chargeAt=mono();costText=c.Text;}
  }
  // ---- What is held: the contract again, and the pool that stopped having a price.
  void Watchful(INetScanner s,ISafetyDesk a){
   NetPosition[] open;lock(gate)open=Book.Positions.ToArray();foreach(var p in open){
    Mark m;lock(gate)if(closed||!marks.TryGetValue(p.Id,out m))continue;double t=mono();var k=p.Key(Chain);
    if(t-m.Audited>=AuditSeconds){m.Audited=t;var v=Audit(a,k,m.Quote,StudyPriority.Position);if(v!=null&&v.Asset!=null&&v.Asset.Equals(k))lock(gate){var bad=v.Critical;if(v.SellTaxPct>=0&&v.SellTaxPct<=100)p.SellTax=v.SellTaxPct;if(bad.Length>0){m.Critical=string.Join(", ",bad);m.Stuck=v.Checks.Any(c=>c.Critical&&c.StopsSale&&c.State==SafetyMark.Failed);}}}
    if(s==null||t-m.PricedAt<DoubtSeconds||t-m.Doubt<60)continue;m.Doubt=t;var x=s.Cross(k);
    // The pool was read in the chain and has nothing. Twice, a minute apart, and then the position is lost.
    bool empty=x!=null&&x.Quote!=null&&x.Quote.RealUsd.HasValue&&x.Quote.DepthAt.HasValue&&x.Quote.RealUsd<1;lock(gate){m.Empty=empty?m.Empty+1:0;if(m.Empty>=2&&!closed&&Book.Positions.Contains(p))Leave(p,m,"Pool vazio, confirmado na rede",0,0,null,p.Tokens,true,true);}
   }
  }

  // ---- The window
  public string Release(){lock(gate){if(!Ready())return fault;if(Book.Blocked==null)return null;return Book.Release("liberado pela pessoa")?null:Book.Fault;}}
  public NetDeskView View(){
   lock(gate){
    var v=new NetDeskView{Chain=Chain,Name=Name,State=state,Working=working,Trouble=damaged||fault!=null||Book.Blocked!=null,Damaged=damaged,Block=block,LastFault=fault,Rules=rules.Copy(),Cohort=Cohort,Known=known,Funnel=funnel,Reasons=reasons,Coin=coin,CostText=costText,LastExit=lastExit,LastEntry=lastEntry,Watching=watches.Select(w=>(w.Look==null||w.Seen.Quote.Symbol==null?"?":w.Seen.Quote.Symbol)+(w.Queue?" na fila":" em observação")).ToArray()};// A book that was not read yet, or that cannot be read, says nothing about the money: unknown, and never the one of the beginning.
    if(!loaded||!Book.Opened){v.Start=rules.Start;v.Unread=!loaded||damaged;if(!v.Unread){v.Cash=v.Equity=rules.Start;v.Realized=v.Paid=0;}return v;}
    v.Start=Book.Start;v.Cash=Book.Cash;v.High=high;v.Equity=Value();v.Sales=Book.Sales.ToArray();v.Realized=v.Sales.Sum(x=>x.Pnl);v.Closed=v.Sales.Count(x=>x.Last);v.Paid=NetSum.Paid(Book.Bought,v.Sales,Book.Positions);v.Wins=v.Sales.Count(x=>x.Last&&x.TotalPnl>0);v.Losses=v.Closed-v.Wins;if(charge!=null&&charge.Measured){v.CostUsd=2*(charge.SwapUsd+charge.FailureUsd)+charge.ApprovalUsd;v.CostAt=charge.KnownAt;}
    v.Held=Book.Positions.Select(p=>{var m=marks[p.Id];return new NetHeld{Position=p.Copy(),Price=m.Price,Net=m.Net,NetPct=m.Net.HasValue?(double?)((m.Net/p.Cost-1)*100):null,WholePct=m.Net.HasValue?(double?)((p.Proceeds+m.Net-p.Spent)/p.Spent*100):null,PriceAt=m.PriceAt,Origin=m.Origin,Why=m.Why,Isolated=m.Isolated};}).ToArray();return v;
   }
  }
  // Every purchase, as it was when it happened.
  public NetPosition[] Deals(){lock(gate)return loaded?Book.Bought.Select(p=>p.Copy()).ToArray():new NetPosition[0];}
  // F12: what was going to be bought is not bought anymore.
  public void Halt(){lock(gate)watches.Clear();}
  public void Stop(){lock(gate){if(closed)return;if(loaded&&Book.Positions.Count>0)SaveMarks(true);closed=true;watches.Clear();}var s=NetDesks.Scanner(Chain);if(s!=null)NetDesks.Hold(s,Book.Folder,null);}
 }
}
