using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // What the window and the report read: a picture that nobody changes anymore.
 public sealed class TwinView {
  public string Chain,Cohort,Block,Fault,State="aguardando o primeiro candidato";public bool Begun,Damaged;public NetRules Rules;public TwinState Sums;public double Cash,Start;public double? Equity;public NetHeld[] Held=new NetHeld[0];public NetSale[] Sales=new NetSale[0];public NetPosition[] Bought=new NetPosition[0];
  public TwinCase[] Cases=new TwinCase[0];public TwinOrder[] Orders=new TwinOrder[0];public int Open,Unreadable;public bool Full;public DateTime At;
 }

 // The control wallet of one network. It buys only what the cycle has just confirmed, with that same quote, audit and network cost, and sells by the same rules, reading the memory of the scanner.
 // One thread calls Step. Hear comes from the cycle and only keeps the message.
 public sealed class TwinDesk {
  public const string Side="controle",Other="operacional",CasesFile="casos.ndjson",OrdersFile="ordens.ndjson",CurveFile="curva.ndjson",StateFile="estado.json";
  public const int Most=5000,IdleSeconds=600,CaseSeconds=3600,SampleSeconds=15,SaveSeconds=60,CurveSeconds=900,FollowSeconds=600,LostHours=24;
  public readonly string Chain,Folder;public readonly NetBook Book;readonly Func<NetForce> force;readonly Func<NetDeskView> other;readonly Func<DateTime> utc;readonly Func<double> mono;readonly NetRules rules;readonly object door=new object();
  Queue<object> waiting=new Queue<object>();int lost;readonly Dictionary<string,TwinCase> open=new Dictionary<string,TwinCase>(StringComparer.Ordinal);readonly List<TwinCase> cases=new List<TwinCase>();readonly List<TwinOrder> orders=new List<TwinOrder>();readonly Dictionary<string,Mark> marks=new Dictionary<string,Mark>(StringComparer.Ordinal);readonly HashSet<string> theirs=new HashSet<string>(StringComparer.Ordinal);
  TwinState sums;string fault,cohort;bool loaded,damaged,closed,full;int unreadable;double high,savedHigh,sampleAt=double.NegativeInfinity,saveAt=double.NegativeInfinity,curveAt=double.NegativeInfinity;volatile TwinView view;
  sealed class Mark {public double Opened,PricedAt,Gap,Followed=double.NegativeInfinity,LastPeak;public DateTime PriceAt;public double? Price,Net;public string Origin,Why,Critical;public bool Stuck,Isolated;public NetQuote Quote;}
  // force = the rules and the cost of the network that the cycle uses now. other = the operational wallet, only to be compared.
  public TwinDesk(string chain,string folder,string build,NetRules rules,Func<NetForce> force,Func<NetDeskView> other,Func<DateTime> utc,Func<double> mono){Chain=chain;Folder=folder;this.rules=rules;this.force=force;this.other=other;this.utc=utc;this.mono=mono;Book=new NetBook(chain,folder,build);view=new TwinView{Chain=chain,Rules=rules.Copy(),Start=rules.Start,Cash=rules.Start};}
  public TwinView View{get{return view;}}
  string PathOf(string name){return Path.Combine(Folder,name);}

  // ---- What the cycle tells. It never waits for the disk nor for a calculation.
  void Keep(object fact){lock(door){if(closed)return;if(waiting.Count>=Most){lost++;return;}waiting.Enqueue(fact);}}
  public void Hear(DeskWeigh w){if(w!=null&&w.Chain==Chain&&w.Seen!=null&&w.Rules!=null)Keep(w);}
  // Only what the operational wallet paid, and the pool that it proved to be empty. Nothing of this side is ever told to anybody.
  public void Hear(object fact){var s=fact as TradeSale;if(s!=null&&s.Chain==Chain)Keep(s);}

  bool Ready(){
   if(loaded)return !damaged;
   try{Book.Load();}catch(Exception e){if(e is IOException&&!(e is FileNotFoundException)||e is UnauthorizedAccessException){fault="a carteira do controle não pôde ser lida agora: "+e.GetType().Name;return false;}damaged=loaded=true;fault=e is InvalidDataException?e.Message:"a carteira do controle não pôde ser lida: "+e.GetType().Name;return false;}
   int bad;try{
    cases.AddRange(TwinFile.Read<TwinCase>(PathOf(CasesFile),out bad));unreadable+=bad;orders.AddRange(TwinFile.Read<TwinOrder>(PathOf(OrdersFile),out bad));unreadable+=bad;
    if(File.Exists(PathOf(StateFile))){try{sums=TwinFile.Of<TwinState>(File.ReadAllText(PathOf(StateFile)));}catch(ArgumentException){}catch(InvalidOperationException){}if(sums==null||sums.Op==null||sums.Twin==null){sums=null;File.Copy(PathOf(StateFile),PathOf(StateFile)+"."+utc().ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+".ilegivel",true);}}
   }catch(IOException e){cases.Clear();orders.Clear();fault="os registros do controle não puderam ser lidos agora: "+e.GetType().Name;return false;}
   loaded=true;fault=null;foreach(var c in cases)if(c.Op==TwinAnswer.Bought)theirs.Add(c.Address);high=savedHigh=Book.High;double t=mono();var now=utc();foreach(var p in Book.Positions)marks[p.Id]=new Mark{Opened=t-Math.Max(0,(now-p.Opened).TotalSeconds),PricedAt=t,LastPeak=p.PeakPct};return true;
  }
  NetCharge Charge(NetForce f,DateTime now){var c=f==null?null:f.Charge;return c!=null&&(now-c.KnownAt).TotalHours<=1?c:NetCharge.Of(Chain,c==null?(double?)null:c.CoinUsd,c==null?(double?)null:c.SwapUsd,now);}

  // ---- One pass: what was told, the exits, and the measures.
  public void Step(){
   object[] facts;lock(door){if(closed)return;facts=waiting.ToArray();waiting.Clear();}if(!Ready()){if(facts.Length>0)lock(door)lost+=facts.Length;Show(null);return;}
   var f=force==null?null:force();cohort=CohortNow();foreach(var x in facts){var w=x as DeskWeigh;if(w!=null)Weigh(w);else Sold((TradeSale)x);}
   bool free;lock(door){free=release;release=false;}if(free&&Book.Blocked!=null&&!Book.Release("liberado pela pessoa"))fault=Book.Fault;
   if(Book.Opened){Exits(f);Idle(false);Measure();}Show(f);
  }
  // The rules of this wallet with the scanner and the audit of the cycle. It never looks like a cohort of the operation.
  string CohortNow(){var s=NetDesks.Scanner(Chain);var a=NetDesks.Safety;return "shadow-"+rules.Cohort(s==null?"":s.Rules,a==null?"":a.RulesOf(Chain));}
  void Weigh(DeskWeigh w){
   string id=w.Seen.Key.ToString();TwinCase c;bool had=open.TryGetValue(id,out c);
   if(!Book.Opened){if(!Book.Begin(rules.Start)){fault=Book.Fault;return;}fault=null;high=savedHigh=Book.High;}
   if(sums==null){var v=other==null?null:other();sums=new TwinState{Start=w.At,OpStart=w.Rules.Start,Before=v==null?0:v.Held.Length};if(cases.Count>0)sums.Renewed="as medidas de tempo, exposição e queda recomeçaram nesta data, porque o arquivo delas ficou ilegível";sums.Op.Begin(v!=null&&v.Equity.HasValue?v.Equity.Value:w.Rules.Start);sums.Twin.Begin(Value()??Book.Cash);}
   // After one of them bought it, this market is not an opportunity anymore.
   bool mineToo=Book.Already(w.Seen.Key.Address);if(!had&&(theirs.Contains(w.Seen.Key.Address)||w.Step!=DeskWeigh.Bought&&(mineToo||w.Step!=DeskWeigh.Judged)))return;
   if(!had){var q0=w.Quote??w.Seen.Quote;open[id]=c=new TwinCase{Id=Chain+"-"+w.At.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture)+"-"+History.Hash(id,6),Address=w.Seen.Key.Address,Pair=w.Seen.Key.Pair,Dex=w.Seen.Key.Dex,Symbol=q0==null?null:q0.Symbol,From=NetBook.Ms(w.At)};}
   var q=w.Quote??w.Seen.Quote;c.Heard=mono();c.To=NetBook.Ms(w.At);c.OpCohort=w.Cohort;c.TwinCohort=cohort;if(w.Safety!=null&&w.Safety.Asset!=null&&w.Safety.Asset.Equals(w.Seen.Key)){c.Verdict=w.Safety;c.Safety=w.Safety.Allows(w.Seen.Key,w.At)?"aprovado":w.Safety.State==SafetyState.Refused?"recusado":"incompleto ou vencido";}
   if(q!=null&&q.Usable){c.Price=q.Price;c.Liquidity=NetFilter.Liquidity(q);c.Route=TwinMath.Route(q);}if(w.Charge!=null){c.GasUsd=w.Charge.Measured?(double?)w.Charge.SwapUsd:null;c.CoinUsd=w.Charge.CoinUsd;}
   bool allowed=w.Safety!=null&&w.Safety.Allows(w.Seen.Key,w.At);double? buy=allowed?w.Safety.BuyTaxPct:null,sell=allowed?w.Safety.SellTaxPct:null;var mine=q==null?new TwinSide{Entry=rules.Entry,CostWhy="Sem cotação"}:TwinMath.Weigh(rules,q,buy,sell,w.Charge,w.ChargeAge);var its=q==null?new TwinSide{Entry=w.Rules.Entry,CostWhy="Sem cotação"}:TwinMath.Weigh(w.Rules,q,buy,sell,w.Charge,w.ChargeAge);
   if(w.Step==DeskWeigh.Judged){c.Times++;c.Weigh(its,mine);var limit=(w.Gates??new NetGate[0]).FirstOrDefault(g=>g.Kind==RefusalKind.Portfolio);c.Stop=w.Stop??(limit==null?null:limit.Text);c.OwnStop=Book.Blocked??Stop(w.At);if(mine.CostOk==true&&c.OwnStop==null)c.Armed=true;return;}
   if(w.Step==DeskWeigh.Queued){c.Confirmations++;c.Ready=c.Armed;return;}
   c.OpLast=its;c.TwinLast=mine;c.Gates=w.Gates??new NetGate[0];if(w.Stop!=null)c.Stop=w.Stop;
   if(w.Step==DeskWeigh.Bought){c.Op=TwinAnswer.Bought;theirs.Add(c.Address);var v=other==null?null:other();if(v!=null)c.OpPosition=v.Held.Where(h=>h.Position.Address==c.Address).Select(h=>h.Position.Id).Concat(v.Sales.Where(x=>x.Address==c.Address).Select(x=>x.PositionId)).FirstOrDefault();
    var paid=NetMath.Buy(w.Rules.Entry,q,buy,w.Charge,w.Rules.SlipPct);Order(TwinOrder.Of(Other,"compra",c.OpPosition,null,w.At,w.Rules.Entry,paid.Costs,null));Decide(w,c,q,mine);End(id,c);}
   else if(w.Step==DeskWeigh.Dropped){if(w.Confirmed){Decide(w,c,q,mine);if(c.Twin==TwinAnswer.Bought){End(id,c);return;}}c.Ready=false;}
  }
  // The last gates, in the order of the cycle. What did not change with the size was already approved there: the two quotes, the second source and the audit.
  void Decide(DeskWeigh w,TwinCase c,NetQuote q,TwinSide mine){
   Action<TwinAnswer,string> no=(answer,text)=>{c.LateAnswer=answer;c.Late=text;};if(Book.Already(c.Address)){no(TwinAnswer.Refused,"Ativo já operado nesta carteira");return;}if(c.Times==0){no(TwinAnswer.Unknown,"O controle não recebeu a avaliação deste mercado");return;}
   if(!c.Ready){no(TwinAnswer.Refused,c.OwnStop??(c.TwinLast.CostOk==false?c.TwinLast.CostWhy:null)??"Não passava no custo ou no limite quando a confirmação começou");return;}
   string stop=Book.Blocked??Stop(w.At);if(stop!=null){no(TwinAnswer.Refused,stop);return;}
   if(w.Safety==null||!w.Safety.Allows(w.Seen.Key,w.At)){no(TwinAnswer.Unknown,"Sem laudo válido na hora da compra");return;}if(w.Safety.BuyTaxPct>rules.MaxTaxPct||w.Safety.SellTaxPct>rules.MaxTaxPct){no(TwinAnswer.Refused,"Imposto acima de "+rules.MaxTaxPct+"%");return;}
   if(mine.CostOk!=true){no(mine.CostOk==false?TwinAnswer.Refused:TwinAnswer.Unknown,mine.CostWhy);return;}var f=NetMath.Buy(rules.Entry,q,w.Safety.BuyTaxPct,w.Charge,rules.SlipPct);if(!f.Ok){no(TwinAnswer.Unknown,f.Why);return;}
   var p=new NetPosition{Id=Side+"-"+Chain+"-"+w.At.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture)+"-"+History.Hash(q.Key.ToString(),6),Address=q.Key.Address,Pair=q.Key.Pair,Dex=q.Key.Dex,Symbol=string.IsNullOrWhiteSpace(q.Symbol)?c.Symbol??"?":q.Symbol,QuoteToken=q.QuoteToken,Strategy=w.Look==null?null:w.Look.Setup,Profile=w.Look==null||w.Look.Profile==null?null:w.Look.Profile.Name,Cohort=c.TwinCohort,Opened=NetBook.Ms(w.At),PairCreated=w.Seen.Created.HasValue?(DateTime?)NetBook.Ms(w.Seen.Created.Value):null,EntryPrice=q.Price.Value,Tokens=f.Tokens,Bought=f.Tokens,Cost=rules.Entry,Spent=rules.Entry,Deposit=f.Deposit,EntryLiquidity=NetFilter.Liquidity(q),SellTax=w.Safety.SellTaxPct,Rules=rules.Copy()};
   if(!Book.Buy(p)){fault=Book.Fault;no(TwinAnswer.Unknown,"O disco recusou a gravação do controle");return;}fault=null;c.Twin=TwinAnswer.Bought;c.TwinPosition=p.Id;double t=mono(),late=Math.Max(0,(utc()-w.At).TotalSeconds);
   marks[p.Id]=new Mark{Opened=t-late,PricedAt=t-late,Quote=q,PriceAt=q.Received,Price=q.Price,Origin=q.Origin,Net=NetMath.Sell(p.Tokens,q,p.SellTax,w.Charge,rules.SlipPct,true,p.Deposit).Usd};Order(TwinOrder.Of(Side,"compra",p.Id,null,w.At,rules.Entry,f.Costs,null));Log("compra",p,p.Strategy,p.EntryPrice,p.Tokens,p.Spent,null);
  }
  void Log(string what,NetPosition p,string why,double price,double tokens,double usd,double? pnl){DiagnosticsLog.Write("redes_controle","rede,coorte,lado,posicao,ativo,motivo,preco,quantidade,valor,resultado,caixa",Chain,p.Cohort,what,p.Id,p.Address,why,price,tokens,usd,pnl,Book.Cash);}
  void Sold(TradeSale s){
   var c=s.PositionId==null?null:cases.LastOrDefault(x=>x.OpPosition==s.PositionId);if(c==null)return; // another wallet, or a purchase from before the comparison
   Order(TwinOrder.Of(Other,s.Final?"venda":"venda parcial",s.PositionId,s.SaleId,s.At,s.Received,s.Costs,null));if(!s.Drained||!s.Final)return;
   // A pool that the cycle proved to be empty is empty for everybody.
   foreach(var p in Book.Positions.Where(x=>x.Address==c.Address&&x.Pair==c.Pair).ToArray())Leave(p,marks[p.Id],s.Reason??"Pool vazio, confirmado na rede",0,0,null,p.Tokens,true,true);
  }

  // ---- The exits, with the rules of the cycle and the prices that it already has in the memory.
  void Exits(NetForce f){
   if(Book.Positions.Count==0)return;var s=NetDesks.Scanner(Chain);var a=NetDesks.Safety;var charge=Charge(f,utc());var held=new HashSet<string>(StringComparer.Ordinal);if(other!=null)foreach(var h in other().Held)held.Add(h.Position.Address+"|"+h.Position.Pair);
   foreach(var p in Book.Positions.ToArray()){
    var m=marks[p.Id];var k=p.Key(Chain);double t=mono();bool shared=held.Contains(p.Address+"|"+p.Pair);
    // What only this side holds goes with what is left of the quota, like any rejected market. The scanner may refuse it.
    if(!shared&&s!=null&&t-m.Followed>=FollowSeconds){m.Followed=t;s.Follow(k,utc().AddHours(3));}
    var v=a==null?null:a.Last(k);if(v!=null&&v.Asset!=null&&v.Asset.Equals(k)&&v.KnownAt>=p.Opened.AddMinutes(-SafetyVerdict.Minutes)){if(v.SellTaxPct>=0&&v.SellTaxPct<=100)p.SellTax=v.SellTaxPct;var bad=v.Critical;if(bad.Length>0){m.Critical=string.Join(", ",bad);m.Stuck=v.Checks.Any(x=>x.Critical&&x.StopsSale&&x.State==SafetyMark.Failed);}}
    NetPrice price=null;try{if(s!=null)price=s.Price(k);}catch(Exception e){price=new NetPrice{Why="o scanner falhou: "+e.GetType().Name};}Judge(p,m,price,charge,shared);
   }Save();
  }
  void Judge(NetPosition p,Mark m,NetPrice price,NetCharge charge,bool shared){
   double t=mono();var now=utc();var r=p.Rules;string why=price==null?"sem resposta do scanner":price.Why??(price.Ok?null:"sem preço");if(why==null&&((now-price.At).TotalSeconds>r.ExitQuoteSeconds||(price.At-now).TotalSeconds>5))why="preço de "+Math.Round((now-price.At).TotalSeconds)+" s atrás";
   NetFill fill=null;if(why==null){fill=NetMath.Sell(p.Tokens,price.Quote,p.SellTax,charge,r.SlipPct,!p.Approved,p.Deposit,m.Stuck);if(!fill.Ok)why=fill.Why;}
   if(why!=null){
    m.Why=why;m.Net=null;if(m.Stuck&&m.Critical!=null){Leave(p,m,"Alerta de segurança: "+m.Critical,m.Quote==null?0:m.Quote.Price.Value,0,null,p.Tokens,true,false);return;}double quiet=t-m.PricedAt;if(quiet>NetTrader.IsolateMinutes*60)m.Isolated=true;
    // Nobody is going to ask the chain for this side. After a day without a price it counts as a total loss, and the reason says so.
    if(!shared&&quiet>LostHours*3600)Leave(p,m,"Sem cotação por "+LostHours+" h, contada como perda total",0,0,null,p.Tokens,true,false);return;
   }
   if(m.Quote==null||price.At!=m.PriceAt)m.Gap=m.PriceAt==DateTime.MinValue?0:(price.At-m.PriceAt).TotalSeconds;m.PricedAt=t;m.PriceAt=price.At;m.Price=price.Price;m.Quote=price.Quote;m.Origin=price.Origin;m.Why=null;m.Isolated=false;m.Net=fill.Usd;
   double net=(fill.Usd/p.Cost-1)*100,whole=(p.Proceeds+fill.Usd-p.Spent)/p.Spent*100;p.PeakPct=Math.Max(p.PeakPct,whole);if(!p.BestPct.HasValue||whole>p.BestPct){p.BestPct=whole;p.BestAt=NetBook.Ms(now);}if(!p.WorstPct.HasValue||whole<p.WorstPct){p.WorstPct=whole;p.WorstAt=NetBook.Ms(now);}
   string reason=NetMath.Exit(r,p.Partial,p.PeakPct,p.EntryLiquidity??0,net,whole,NetFilter.Liquidity(price.Quote),m.Critical,(t-m.Opened)/60);if(reason!=null){Leave(p,m,reason,price.Price.Value,fill.Usd,fill,p.Tokens,true,false);return;}
   if(!NetMath.TakePartial(r,p.Partial,net))return;double part=p.Tokens*r.PartialPct/100,had=p.Tokens;var f=NetMath.Sell(part,price.Quote,p.SellTax,charge,r.SlipPct,!p.Approved,0);if(f.Ok&&f.Usd>0)Leave(p,m,"Alvo de "+r.TakeProfit.ToString("0.#",CultureInfo.InvariantCulture)+"%",price.Price.Value,f.Usd,f,part,false,false);
   if(p.Tokens<had){var rest=NetMath.Sell(p.Tokens,price.Quote,p.SellTax,charge,r.SlipPct,!p.Approved,p.Deposit);m.Net=rest.Ok?(double?)rest.Usd:null;}
  }
  void Leave(NetPosition p,Mark m,string reason,double price,double received,NetFill fill,double tokens,bool last,bool drained){
   var s=Book.Sell(p,tokens,received,price,reason,utc(),(mono()-m.Opened)/60,last,drained);if(s==null){fault=Book.Fault;return;}fault=null;Order(TwinOrder.Of(Side,last?"venda":"venda parcial",p.Id,s.Id,s.At,received,fill==null?null:fill.Costs,m.Gap));Log(last?"venda":"venda parcial",p,reason,price,s.Tokens,received,last?s.TotalPnl:s.Pnl);if(last)marks.Remove(p.Id);
  }
  void Save(){double? now=Value();if(now.HasValue)high=Math.Max(high,now.Value);double t=mono();bool peak=Book.Positions.Any(p=>p.Partial&&p.PeakPct-marks[p.Id].LastPeak>=.5);if(!peak&&t-markAt<SaveSeconds)return;markAt=t;string text=string.Join("|",Book.Positions.Select(p=>p.Id+";"+p.PeakPct.ToString("R",CultureInfo.InvariantCulture)+";"+p.BestPct+";"+p.WorstPct+";"+p.SellTax));if(text==marked&&high-savedHigh<.01&&fault==null)return;if(Book.Mark(high)){fault=null;marked=text;savedHigh=high;foreach(var p in Book.Positions)marks[p.Id].LastPeak=p.PeakPct;}else fault=Book.Fault;}
  double markAt=double.NegativeInfinity;string marked;
  double? Value(){double v=Book.Cash;foreach(var p in Book.Positions){var m=marks[p.Id];if(m.Net.HasValue&&mono()-m.PricedAt<=60)v+=m.Net.Value;else if(!m.Isolated)return null;}return v;}
  // The limits of the cycle, on this wallet.
  string Stop(DateTime now){
   if(fault!=null)return "Falha: "+fault;double? value=Value();if(!value.HasValue)return "Risco desconhecido: posição sem preço recente";var today=Book.Sales.Where(s=>s.At.ToLocalTime().Date==now.ToLocalTime().Date).ToArray();double down=Book.Positions.Sum(p=>Math.Min(0,(marks[p.Id].Net??0)-p.Cost));int row=today.Reverse().Where(s=>s.Last).TakeWhile(s=>s.TotalPnl<0).Count();
   if(today.Sum(s=>s.Pnl)+down<=-rules.DayLoss)return "Limite de perda do dia";if(row>=rules.LossRow)return "Limite de perdas seguidas no dia";double top=Math.Max(high,Book.Cash+Book.Positions.Sum(p=>p.Cost));if(top>0&&(1-value.Value/top)*100>=rules.DrawdownPct)return "Drawdown máximo";
   if(Book.Positions.Count>=rules.MaxPositions)return "Todas as "+rules.MaxPositions+" posições em uso";if(Book.Positions.Sum(p=>Math.Max(p.Cost,marks[p.Id].Net??0))+rules.Entry>rules.Exposure+1e-9)return "Limite de exposição";return Book.Cash<rules.Entry?"Saldo menor que a entrada":null;
  }

  // ---- Records
  bool Write(string name,object x){string path=PathOf(name);try{if(TwinFile.Full(path)){full=true;return false;}TwinFile.Append(path,x);return true;}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;unreadable++;return false;}}
  void Order(TwinOrder o){if(orders.Any(x=>x.Side==o.Side&&x.Kind==o.Kind&&x.Position==o.Position&&x.Sale==o.Sale&&(o.Position!=null||x.At==o.At)))return;orders.Add(o);Write(OrdersFile,o);}
  void End(string id,TwinCase c){open.Remove(id);c.Finish();cases.Add(c);Write(CasesFile,c);}
  void Idle(bool all){double t=mono();var now=utc();foreach(var x in open.Where(x=>all||t-x.Value.Heard>=IdleSeconds||(now-x.Value.From).TotalSeconds>=CaseSeconds&&!x.Value.Ready).ToArray())End(x.Key,x.Value);}
  void Measure(){
   double t=mono();if(sums==null||t-sampleAt<SampleSeconds)return;double seconds=double.IsNegativeInfinity(sampleAt)?0:Math.Min(t-sampleAt,4*SampleSeconds);sampleAt=t;var v=other==null?null:other();var now=utc();
   if(v!=null)sums.Op.Add(v.Equity,v.Held.Sum(h=>h.Position.Cost),v.Block!=null,seconds);sums.Twin.Add(Value(),Book.Positions.Sum(p=>p.Cost),Book.Blocked!=null||Stop(now)!=null,seconds);lock(door){sums.Lost+=lost;lost=0;}
   if(t-saveAt>=SaveSeconds)SaveSums();if(t-curveAt>=CurveSeconds&&v!=null){curveAt=t;Write(CurveFile,new Dictionary<string,object>{{"em",History.Text(now)},{"operacional",v.Equity},{"controle",Value()}});}
  }
  void SaveSums(){saveAt=mono();if(sums==null)return;try{Directory.CreateDirectory(Folder);string path=PathOf(StateFile),tmp=path+".tmp";File.WriteAllText(tmp,TwinFile.Text(sums));if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;unreadable++;}}
  void Show(NetForce f){
   var v=new TwinView{Chain=Chain,Cohort=cohort,Rules=rules.Copy(),Damaged=damaged,Fault=fault,Unreadable=unreadable,Full=full,At=utc(),Start=rules.Start,Cash=rules.Start,Begun=loaded&&!damaged&&Book.Opened};
   if(v.Begun){v.Start=Book.Start;v.Cash=Book.Cash;v.Equity=Value();v.Block=Book.Blocked??Stop(v.At);v.Sales=Book.Sales.ToArray();v.Bought=Book.Bought.ToArray();v.Sums=sums==null?null:sums.Copy();v.Cases=cases.ToArray();v.Orders=orders.ToArray();v.Open=open.Count;v.State=v.Block!=null?"compras do controle paradas":"comparando";
    v.Held=Book.Positions.Select(p=>{var m=marks[p.Id];return new NetHeld{Position=p.Copy(),Price=m.Price,Net=m.Net,NetPct=m.Net.HasValue?(double?)((m.Net/p.Cost-1)*100):null,WholePct=m.Net.HasValue?(double?)((p.Proceeds+m.Net-p.Spent)/p.Spent*100):null,PriceAt=m.PriceAt,Origin=m.Origin,Why=m.Why,Isolated=m.Isolated};}).ToArray();}
   else if(damaged)v.State="carteira do controle ilegível";view=v;
  }
  // Asked by the person, done in the next pass: only one thread writes the book.
  public void Release(){lock(door)release=true;}bool release;
  // What was told and not read yet is lost with the program, and it is counted as such.
  public void Close(){object[] left;lock(door){if(closed)return;left=waiting.ToArray();waiting.Clear();}if(loaded&&!damaged){foreach(var x in left){var w=x as DeskWeigh;if(w!=null)Weigh(w);else Sold((TradeSale)x);}Idle(true);if(Book.Positions.Count>0)Book.Mark(Math.Max(high,Book.High));SaveSums();}lock(door)closed=true;}
 }
}
