using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // One change made to the original strategy. Empty fields keep what the original does.
 public sealed class LabVariant {
  public string Id,Group,Name;public double? TakeProfit,Stop,Trail,Share;
  // Momentum = fall in 2 minutes, in percent. VolumeLeft = part of the 5 minute volume of the entry. Shift: -1 enters at the signal, above zero waits these seconds.
  public double Momentum,VolumeLeft,MaxCost,MinLiquidity;public int Shift,Story;
  public ReplaySettings Apply(ReplaySettings s){
   var x=s.Copy();if(TakeProfit.HasValue)x.TakeProfit=TakeProfit.Value;if(Stop.HasValue)x.Stop=Stop.Value;if(Trail.HasValue)x.Trail=Trail.Value;if(Share.HasValue||Trail.HasValue)x.Dynamic=true;return x;
  }
  static string N(double v){return v.ToString("0.#",CultureInfo.GetCultureInfo("pt-BR"));}
  // The list is fixed before looking at any result. The values follow the settings in use, so the comparison is always around the original.
  public static List<LabVariant> For(ReplaySettings s){
   var all=new List<LabVariant>{new LabVariant{Id="original",Group="Referência",Name="Estratégia original"}};
   foreach(double k in new[]{.5,.75,1.5}){double v=Math.Min(95,s.Stop*k);all.Add(new LabVariant{Id="stop-"+k.ToString(CultureInfo.InvariantCulture),Group="Stop loss",Name="Stop de "+N(v)+"%",Stop=v});}
   foreach(double k in new[]{.5,1.5,2})all.Add(new LabVariant{Id="alvo-"+k.ToString(CultureInfo.InvariantCulture),Group="Take profit",Name="Alvo de "+N(s.TakeProfit*k)+"%",TakeProfit=s.TakeProfit*k});
   foreach(double k in new[]{.5,1.5,2})all.Add(new LabVariant{Id="trailing-"+k.ToString(CultureInfo.InvariantCulture),Group="Trailing stop",Name="Trailing de "+N(s.Trail*k)+" pontos",Trail=s.Trail*k});
   all.Add(new LabVariant{Id="parcial-0",Group="Venda parcial",Name="Sem vender no alvo, só trailing",Share=0});all.Add(new LabVariant{Id="parcial-25",Group="Venda parcial",Name="Vender 25% no alvo",Share=.25});
   all.Add(new LabVariant{Id="parcial-75",Group="Venda parcial",Name="Vender 75% no alvo",Share=.75});all.Add(new LabVariant{Id="parcial-100",Group="Venda parcial",Name="Vender tudo no alvo",Share=1});
   foreach(double v in new[]{5.0,10})all.Add(new LabVariant{Id="momentum-"+v,Group="Perda de momentum",Name="Sair se cair "+v+"% em 2 min",Momentum=v});
   foreach(double v in new[]{.5,.25})all.Add(new LabVariant{Id="volume-"+v*100,Group="Queda de volume",Name="Sair com volume abaixo de "+v*100+"%",VolumeLeft=v});
   all.Add(new LabVariant{Id="entrada-sinal",Group="Entrada",Name="Antecipada, sem confirmação",Shift=-1});all.Add(new LabVariant{Id="entrada-30",Group="Entrada",Name="Atrasada em 30 s",Shift=30});all.Add(new LabVariant{Id="entrada-120",Group="Entrada",Name="Atrasada em 2 min",Shift=120});
   all.Add(new LabVariant{Id="custo-33",Group="Filtro econômico",Name="Custo até 1/3 do alvo ("+N(s.TakeProfit/3)+"%)",MaxCost=s.TakeProfit/3});all.Add(new LabVariant{Id="custo-25",Group="Filtro econômico",Name="Custo até 1/4 do alvo ("+N(s.TakeProfit/4)+"%)",MaxCost=s.TakeProfit/4});
   all.Add(new LabVariant{Id="liquidez-100",Group="Filtro econômico",Name="Liquidez a partir de US$ 100 mil",MinLiquidity=100000});
   all.Add(new LabVariant{Id="narrativa",Group="Narrativa",Name="Só com narrativa confirmada",Story=1});all.Add(new LabVariant{Id="narrativa-organica",Group="Narrativa",Name="Só com narrativa orgânica",Story=2});return all;
  }
 }

 // One order of an operation: part of the tokens bought, price and pool at that moment. The first one is the purchase.
 public struct LabFill {
  public double Share,Price,Liquidity;public double? Tax;public bool Blocked;
  // The same orders, at the same prices, with other costs. Unlike a new simulation, the exits stay where they were.
  public static double Net(List<LabFill> fills,ReplaySettings s){
   var a=fills[0];double tokens=PaperMath.Buy(s.Amount,s.Gas,s.Fee,s.Slip,a.Tax,a.Liquidity)/a.Price,back=0;foreach(var f in fills.Skip(1))back+=PaperMath.Sell(tokens*f.Share*f.Price,s.Gas,s.Fee,s.Slip,f.Tax,f.Liquidity,f.Blocked);return back-s.Amount;
  }
 }
 public enum LabState {Closed,NoEntry,Open,Gap,NoData}
 public sealed class LabOutcome {
  public LabState State;public double Net;public string Why;public DateTime Entry,Exit;public bool Partial;
  // Only filled when the costs were asked for. In and Out are the money of the purchase and of all the sales; Low is the worst value seen while open.
  public CostSheet In,Out;public List<LabFill> Fills;public double? BreakEven;public double Low;
  // Known at the moment of the purchase: score of the token and its place in the capture. They order purchases made at the same time.
  public double Score;public int Row;
  // Only with an execution delay: seconds between each decision and the quote used, and how many of them were the photograph of the decision again.
  public List<double> Lags;public int Repeats;
  // Known = it can be compared. Not entering is a known result of zero; an open position, a hole in the captures or missing data is not a result.
  public bool Known{get{return State==LabState.Closed||State==LabState.NoEntry;}}
  public string Text{get{return State==LabState.Closed?Names.Human(Why):State==LabState.NoEntry?"Não entrou: "+Names.Human(Why):State==LabState.Open?"Sem desfecho: capturas terminaram":State==LabState.Gap?"Lacuna nas capturas":"Sem dados: "+Why;}}
 }

 // The same operation for every variant: one token of one wallet, and all its quotes in the captures.
 public sealed class LabCase {
  public string Address,Symbol,Pair,Dex,Book;public DateTime Signal;public DateTime? Early;public bool Forced,Free;public double? Recorded;public LabOutcome[] Base,Worse;
  public readonly List<LabQuote> Path=new List<LabQuote>();public int Minutes;public DateTime Until;public bool Ended;public int Part;
 }
 // Held: another pool of the same token was under suspicion, which also stops a purchase in the live agent.
 public struct LabQuote {public DateTime Now;public bool Tick,Held;public int Row;public MarketSample Q;}

 // Follows one operation with one configuration, with the same calculations of the live agent. A decision only uses quotes already seen.
 public sealed class LabRun {
  // The limits of a purchase are the ones of the replay: a reading of up to 20 seconds confirms and one of up to 12 seconds fills.
  // A sale accepts up to 45 seconds, because the captures follow a token that the agent did not hold less often than an open position.
  public const int Fresh=45,Hole=120,Attempts=30,Confirms=20,Fills=12;
  readonly LabCase c;readonly LabVariant v;readonly ReplaySettings s;readonly double share;readonly StoryLog stories;
  PendingPaper watch,order;bool seen,blind,held;DateTime wait=DateTime.MinValue,now,priced;Position p;bool sheets;CostSheet bought,sold;List<LabFill> fills;double kept=1;double? even;double low;MarketSample last;readonly List<MarketSample> recent=new List<MarketSample>();int thin;string refused="sem confirmação";double entryVolume,score;int row,place;DateTime entry;
  // Execution delay. The decision stays where it was; the order only gets the first quote read after the delay. Without one, the result is unknown.
  // The monitor reads every 5 seconds. A quote 10 seconds after the asked moment would measure another delay.
  public const int Late=10;double delayIn,delayOut;bool going,goForced,leaving,half;DateTime ready,decided;MarketSample asked;string leave;List<double> lags;int repeats;
  LabRun(LabCase c,LabVariant v,ReplaySettings s,StoryLog stories){this.c=c;this.v=v;this.s=s;this.stories=stories;share=v.Share??.5;}
  public static LabOutcome Of(LabCase c,LabVariant v,ReplaySettings settings,StoryLog stories,bool sheets=false,double delayIn=0,double delayOut=0){
   var r=new LabRun(c,v,v.Apply(settings),stories){sheets=sheets,delayIn=delayIn,delayOut=delayOut};if(delayIn>0||delayOut>0)r.lags=new List<double>();foreach(var x in c.Path){var done=r.Step(x);if(done!=null)return done;}return r.End();
  }
  LabOutcome Say(LabState state,string why,double net=0){return new LabOutcome{State=state,Why=why,Net=net,Entry=entry,Exit=now,Partial=p!=null&&p.Partial,In=bought,Out=sold,Fills=fills,BreakEven=even,Low=low,Score=score,Row=place,Lags=lags,Repeats=repeats};}
  LabOutcome End(){
   if(p!=null)return Say(c.Ended?LabState.Gap:LabState.Open,"");if((watch!=null||order!=null)&&!seen||c.Forced)blind=true;if(blind)return Say(LabState.NoData,"sem captura na janela da compra");
   return c.Ended?Say(LabState.NoEntry,refused):Say(LabState.Open,"");
  }
  LabOutcome Step(LabQuote x){
   // A capture never brings back a reading older than the one already seen, as in the replay.
   var q=last!=null&&last.Seen>x.Q.Seen?last:x.Q;last=q;now=x.Now;row=x.Row;held=x.Held;bool usable=now-q.Seen<=TimeSpan.FromSeconds(Fresh)&&q.Seen<=now;
   if(p!=null)return usable?Hold(q):null;if(going)return Arrive(q,usable);
   if(now-c.Signal>TimeSpan.FromMinutes(Attempts))return blind?Say(LabState.NoData,"sem captura na janela da compra"):Say(LabState.NoEntry,refused);
   return c.Forced?Force(q,usable):Seek(q,usable,x.Tick);
  }
  bool Recent(MarketSample q,int seconds){return q.Seen<=now&&now-q.Seen<=TimeSpan.FromSeconds(seconds);}
  bool Eligible(MarketSample q){return c.Free||q.Eligible.Contains(c.Book);}

  // The trade already has its moment. Only the shift changes it.
  LabOutcome Force(MarketSample q,bool usable){
   if(v.Shift<0&&!c.Early.HasValue)return Say(LabState.NoData,c.Free?"token rejeitado não teve sinal":"sinal anterior fora das capturas");
   // The quote of a recorded purchase was read up to 12 seconds before it.
   var from=v.Shift<0?c.Early.Value.AddTicks(1):v.Shift>0?c.Signal.AddSeconds(v.Shift):c.Signal.AddSeconds(-12);if(!usable||q.Seen<from)return null;
   if(q.Seen>from.AddSeconds(90))return Say(LabState.NoData,"sem cotação no momento da compra");
   if(v.Shift>0&&!Eligible(q))return Say(LabState.NoEntry,"filtros deixaram de passar");
   return Go(q,true);
  }
  LabOutcome Seek(MarketSample q,bool usable,bool tick){
   if(order!=null){
    if(now-order.Time>TimeSpan.FromSeconds(45)){if(seen)refused="fila expirou em 45 s sem cotação nova";else blind=true;order=null;}
    else if(Recent(q,Fills)&&q.Seen>order.Time){
     // The same price with the same activity is the source repeating itself. The order waits for another reading, as in the live agent and in the replay.
     seen=true;if(!WatchRules.SamePhoto(order,q.Price,q.Volume,q.Buys,q.Sells)){var o=order;order=null;string why=Refuse(q,o)??PaperMath.FillFailure(o.Time,now,q.Seen,o.Price,q.Price,s.Tolerance,true,false);if(why==null)return Go(q,false);refused=why;}
    }
   }
   if(watch!=null){
    var t=new Token{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Source="Captura",Price=q.Price,Liquidity=q.Liquidity,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells,Seen=q.Seen};
    if(wait!=DateTime.MinValue){
     if(now>wait.AddSeconds(90)){blind=true;watch=null;wait=DateTime.MinValue;}
     else if(q.Seen>=wait&&Recent(q,Confirms)){string why=Refuse(q,watch);watch=null;wait=DateTime.MinValue;if(why!=null)refused=why;else Queue(q);return null;}
    }else{
     string state=WatchRules.Check(watch,t,now);
     if(state=="Observacao expirada"){if(seen)refused="observação expirou em 90 s";else blind=true;watch=null;}
     else{
      if(Recent(q,Confirms)&&q.Seen>watch.Time)seen=true;
      if(state=="Confirmada"){string why=Refuse(q,watch);if(why!=null){refused=why;watch=null;}else if(v.Shift>0)wait=now.AddSeconds(v.Shift);else{watch=null;Queue(q);}return null;}
     }
    }
   }
   if(!tick&&watch==null&&order==null&&usable&&q.Price>0&&!q.Suspect&&!held&&Eligible(q)){if(v.Shift<0)Queue(q);else{watch=Plan(q);seen=false;}}
   return null;
  }
  LabOutcome Go(MarketSample q,bool forced){if(delayIn<=0)return Enter(q,forced);going=true;goForced=forced;asked=q;decided=now;ready=now.AddSeconds(delayIn);return null;}
  LabOutcome Arrive(MarketSample q,bool usable){
   if(now>ready.AddSeconds(Late))return Say(LabState.NoData,"sem cotação logo depois do atraso");if(!usable||q.Seen<ready||q.Suspect||held||!(q.Price>0))return null;going=false;Note(q);
   // The order carries the price of the decision, so the tolerance of the agent still applies to the later quote.
   if(!goForced&&Math.Abs(q.Price/asked.Price-1)*100>s.Tolerance)return Say(LabState.NoEntry,"preço fugiu durante o atraso");return Enter(q,goForced);
  }
  void Note(MarketSample q){lags.Add((q.Seen-decided).TotalSeconds);if(q.Price==asked.Price&&q.Volume==asked.Volume&&q.Buys==asked.Buys&&q.Sells==asked.Sells)repeats++;}
  void Queue(MarketSample q){order=Plan(q);seen=false;}
  PendingPaper Plan(MarketSample q){return new PendingPaper{Address=q.Address,Pair=q.Pair,Dex=q.Dex,Strategy=q.Setup,EntryProfile=q.Profile,Time=now,QuoteSeen=q.Seen,Price=q.Price,Volume=q.Volume,Buys=q.Buys,Sells=q.Sells};}
  string Refuse(MarketSample q,PendingPaper w){return q.Suspect||held?"liquidez suspeita":!Eligible(q)?"filtros deixaram de passar":q.Setup!=w.Strategy?"setup mudou":c.Book==PortfolioRules.Shared&&q.Profile!=w.EntryProfile?"perfil mudou":null;}

  // Cost of buying and selling at once, at the same price: the move the token must make just to return to zero. Null when a tax is unknown.
  public static double? RoundTrip(ReplaySettings s,MarketSample q){
   if(!q.BuyTax.HasValue||!q.SellTax.HasValue||!(q.Price>0)||!(q.Liquidity>0))return null;double net=PaperMath.Buy(s.Amount,s.Gas,s.Fee,s.Slip,q.BuyTax,q.Liquidity);
   return (1-PaperMath.Sell(net,s.Gas,s.Fee,s.Slip,q.SellTax,q.Liquidity,q.Blocked)/s.Amount)*100;
  }
  LabOutcome Enter(MarketSample q,bool forced){
   // PaperMath reads a missing tax as zero. Here a missing tax means that the result is unknown; only a verified zero is zero.
   if(!q.BuyTax.HasValue||!q.SellTax.HasValue)return Say(LabState.NoData,q.BuyTax.HasValue?"imposto de venda desconhecido":q.SellTax.HasValue?"imposto de compra desconhecido":"impostos desconhecidos");
   if(v.MaxCost>0){var cost=RoundTrip(s,q);if(!cost.HasValue)return Say(LabState.NoData,"cotação sem preço ou liquidez");if(cost>v.MaxCost)return Say(LabState.NoEntry,"custo de "+cost.Value.ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+"% acima do limite");}
   if(v.MinLiquidity>0&&q.Liquidity<v.MinLiquidity)return Say(LabState.NoEntry,"liquidez abaixo do limite");
   if(v.Story>0){var story=stories==null?Story.Unknown:stories.At(q.Address,now);if(story==Story.Unknown)return Say(LabState.NoData,"narrativa não registrada");if(story==Story.None||v.Story==2&&story!=Story.Organic)return Say(LabState.NoEntry,v.Story==2?"sem narrativa orgânica":"sem narrativa confirmada");}
   double net=q.Price>0?PaperMath.Buy(s.Amount,s.Gas,s.Fee,s.Slip,q.BuyTax,q.Liquidity):0;if(net<=0)return forced?Say(LabState.NoData,"cotação sem preço ou liquidez"):Say(LabState.NoEntry,"simulação rejeitada");
   p=new Position{Address=q.Address,EntryPair=q.Pair,EntryDex=q.Dex,Strategy=q.Setup??"Laboratório",EntryProfile=q.Profile,MaxMinutes=c.Minutes,Qty=net/q.Price,Cost=s.Amount,InitialCost=s.Amount,EntryPrice=q.Price,EntryLiquidity=q.Liquidity,LastSellTax=q.SellTax,Created=now};
   if(sheets){bought=CostSheet.Buy(s.Amount,s.Gas,s.Fee,s.Slip,q.BuyTax,q.Liquidity);sold=new CostSheet();fills=new List<LabFill>{new LabFill{Share=1,Price=q.Price,Liquidity=q.Liquidity,Tax=q.BuyTax}};even=CostSheet.BreakEven(s.Amount,net,s.Gas,s.Fee,s.Slip,q.SellTax,q.Liquidity);}
   entry=priced=now;score=q.Opportunity;place=row;entryVolume=q.Volume??0;recent.Add(q);return null;
  }
  LabOutcome Hold(MarketSample q){
   double? tax=q.SellTax??p.LastSellTax;if(q.Suspect||!q.Blocked&&(!(q.Liquidity>0)||!tax.HasValue||!(q.Price>0)))return null;
   if(now-priced>TimeSpan.FromSeconds(Hole))return Say(LabState.Gap,"");priced=now;p.LastSellTax=tax;
   Func<double,double> sell=f=>PaperMath.Sell(p.Qty*f*q.Price,s.Gas,s.Fee,s.Slip,tax,q.Liquidity,q.Blocked);
   double all=sell(1),net=(all/p.Cost-1)*100,whole=ExitRules.Whole(p,all),minutes=(now-p.Created).TotalMinutes;
   string why=ExitRules.Close(p,net,whole,q.Liquidity,q.Alert,minutes,s.TakeProfit,s.Stop,s.Trail,s.Dynamic)??Weak(q,minutes);
   if(sheets)low=Math.Min(low,p.Proceeds+all-p.InitialCost);
   bool partial=why==null&&ExitRules.TakePartial(p,net,s.TakeProfit,s.Dynamic);if(partial&&share>=1){why="Take profit";partial=false;}
   if(delayOut>0){
    if(!leaving){if(why!=null||partial){leaving=true;leave=why;half=partial;asked=q;decided=now;ready=now.AddSeconds(delayOut);return null;}}
    else if(now>ready.AddSeconds(Late))return Say(LabState.NoData,"sem cotação logo depois do atraso");else if(q.Seen<ready)return null;else{leaving=false;why=leave;partial=half;Note(q);}
   }
   if(sheets&&(why!=null||partial&&share>0)){double part=why!=null?1:share;sold.Add(CostSheet.Sell(p.Qty*part*q.Price,s.Gas,s.Fee,s.Slip,tax,q.Liquidity,q.Blocked));fills.Add(new LabFill{Share=kept*part,Price=q.Price,Liquidity=q.Liquidity,Tax=tax,Blocked=q.Blocked});kept*=1-part;}
   if(why!=null)return Say(LabState.Closed,why,p.Proceeds+all-p.InitialCost);
   if(partial){if(share>0){double part=sell(share);p.Proceeds+=part;p.Qty*=1-share;p.Cost*=1-share;}p.Partial=true;p.PeakPnl=whole;}
   else if(s.Dynamic&&p.Partial&&whole>p.PeakPnl)p.PeakPnl=whole;return null;
  }
  // Extra exits of the laboratory. A missing number never counts as weakness.
  string Weak(MarketSample q,double minutes){
   if(q.Seen<=recent[recent.Count-1].Seen)return null;recent.Add(q);
   while(recent.Count>1&&q.Seen-recent[0].Seen>TimeSpan.FromSeconds(150))recent.RemoveAt(0);
   if(v.Momentum>0&&minutes>=2&&q.Seen-recent[0].Seen>=TimeSpan.FromSeconds(60)&&(1-q.Price/recent[0].Price)*100>=v.Momentum&&q.Sells>q.Buys)return "Perda de momentum";
   if(v.VolumeLeft>0&&entryVolume>0&&q.Volume.HasValue){thin=q.Volume<entryVolume*v.VolumeLeft?thin+1:0;if(minutes>=3&&thin>=2)return "Queda de volume";}return null;
  }
 }

 // What the social radar knew about a token at a time, from the files that the narratives build writes in each session:
 // social_tokens.csv has one line for each change of a token, and social_coverage.csv has one line for each evaluation (about 30 seconds).
 // An unchanged token has no new line, so only the coverage tells whether its last line is still true. Without coverage every answer is unknown.
 // data_utc is when the line was written, the first moment the agent could have used it. Nothing written later counts.
 public enum Story {Unknown,None,Weak,Organic}
 public sealed class StoryLog {
  public const int Alive=90;public const string Covered="Coberta";
  sealed class Line {public DateTime At;public Story Value;public bool On;}
  sealed class Session {public readonly List<Line> Beats=new List<Line>();public readonly Dictionary<string,List<Line>> Rows=new Dictionary<string,List<Line>>(StringComparer.OrdinalIgnoreCase);}
  readonly Dictionary<string,Session> sessions=new Dictionary<string,Session>(StringComparer.Ordinal);bool sorted;public int Count,Beats,Bad;
  public static Story Of(string stage,string quality){
   if(stage=="Sem vinculo"||stage=="Sem amostra")return Story.None;if(stage!="Emergente"&&stage!="Acelerando"&&stage!="Consolidada"&&stage!="Saturada"&&stage!="Decadente")return Story.Unknown;return quality=="Orgânica provável"?Story.Organic:Story.Weak;
  }
  // One file. The columns are found by name, and lines of different sessions never complete each other.
  public void Read(TextReader text,string place=""){
   var head=(text.ReadLine()??"").TrimStart('\uFEFF').Split(',');Func<string,int> col=n=>Array.IndexOf(head,n);int at=col("data_utc"),session=col("sessao"),ca=col("ca"),stage=col("estagio"),quality=col("qualidade"),gap=col("lacuna"),state=col("estado");
   bool beats=ca<0&&state>=0;if(at<0||session<0||!beats&&(ca<0||stage<0||quality<0)){Bad++;return;}sorted=false;
   string row;while((row=text.ReadLine())!=null){
    var x=Split(row);DateTime when;if(x.Count!=head.Length||!DateTime.TryParse(x[at],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out when)||!beats&&!PublicApi.IsAddress(x[ca])){Bad++;continue;}
    Session s;string key=place+"|"+x[session];if(!sessions.TryGetValue(key,out s))sessions[key]=s=new Session();
    if(beats){s.Beats.Add(new Line{At=when,On=x[state]==Covered});Beats++;continue;}
    List<Line> list;if(!s.Rows.TryGetValue(x[ca],out list))s.Rows[x[ca]]=list=new List<Line>();list.Add(new Line{At=when,Value=gap>=0&&x[gap].Equals("True",StringComparison.OrdinalIgnoreCase)?Story.Unknown:Of(x[stage],x[quality])});Count++;}
  }
  static List<string> Split(string line){
   var x=new List<string>();var s=new StringBuilder();bool quoted=false;for(int i=0;i<line.Length;i++){char ch=line[i];if(quoted){if(ch!='"')s.Append(ch);else if(i+1<line.Length&&line[i+1]=='"'){s.Append('"');i++;}else quoted=false;}else if(ch=='"')quoted=true;else if(ch==','){x.Add(s.ToString());s.Clear();}else s.Append(ch);}x.Add(s.ToString());return x;
  }
  static Line Last(List<Line> a,DateTime when){int lo=0,hi=a.Count;while(lo<hi){int m=(lo+hi)/2;if(a[m].At<=when)lo=m+1;else hi=m;}return lo==0?null:a[lo-1];}
  static void Sort(List<Line> a){var b=a.OrderBy(l=>l.At).ToArray();a.Clear();a.AddRange(b);}
  public Story At(string address,DateTime when){
   if(!sorted){foreach(var s in sessions.Values){Sort(s.Beats);foreach(var a in s.Rows.Values)Sort(a);}sorted=true;}
   Line beat=null;Session now=null;foreach(var s in sessions.Values){var b=Last(s.Beats,when);if(b!=null&&(beat==null||b.At>beat.At)){beat=b;now=s;}}
   if(beat==null||!beat.On||when-beat.At>TimeSpan.FromSeconds(Alive))return Story.Unknown;
   List<Line> rows;var x=now.Rows.TryGetValue(address,out rows)?Last(rows,when):null;return x==null?Story.Unknown:x.Value;
  }
  // Every part of a session is read together. A file that cannot be read is skipped and counted.
  public static StoryLog Load(string root){
   var log=new StoryLog();if(root==null||!Directory.Exists(root))return log;
   foreach(var dir in Directory.GetDirectories(root))foreach(var kind in new[]{"social_tokens","social_coverage"})foreach(var f in Directory.GetFiles(dir,kind+"*.csv*").Where(f=>f.EndsWith(".csv",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".csv.gz",StringComparison.OrdinalIgnoreCase)&&!File.Exists(f.Substring(0,f.Length-3))).OrderBy(f=>f.Length).ThenBy(f=>f,StringComparer.Ordinal)){
    try{using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var z=f.EndsWith(".gz",StringComparison.OrdinalIgnoreCase)?new GZipStream(s,CompressionMode.Decompress):(Stream)s)using(var r=new StreamReader(z,Encoding.UTF8))log.Read(r,dir);}catch(Exception){log.Bad++;}}
   return log;
  }
 }

 // The replay keeps about one day of captures, too little to separate two periods. This keeps more days, only with the tokens that a wallet accepted
 // or that the Shadow follows. What is kept depends on the past of the token, never on what its price did later.
 public static class LabArchive {
  public const int Days=14;public const long Limit=200L*1048576;const string Prefix="capturas-",Stamp="yyyyMMdd-HHmmss";static readonly TimeSpan Follow=TimeSpan.FromMinutes(165);
  static string Mark(string key){return Fnv(key).ToString("x8");}
  static uint Fnv(string s){uint h=2166136261;foreach(char c in s??"")h=(h^c)*16777619;return h;}
  static DateTime? End(string file){var x=Path.GetFileName(file).Split('-');DateTime d;return x.Length==6&&DateTime.TryParseExact(x[3]+"-"+x[4],Stamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out d)?d:(DateTime?)null;}
  static string[] Files(string dir){return Directory.Exists(dir)?Directory.GetFiles(dir,Prefix+"*.txt.gz").Where(f=>End(f).HasValue).OrderBy(f=>Path.GetFileName(f),StringComparer.Ordinal).ToArray():new string[0];}
  public static DateTime Last(string dir){return Files(dir).Select(f=>End(f).Value).DefaultIfEmpty(DateTime.MinValue).Max();}
  // List of the files written, so that one that disappears is noticed. A folder without the list says nothing about missing files.
  static string Index(string dir){return Path.Combine(dir,"indice.txt");}
  static List<string> Listed(string dir){try{return File.Exists(Index(dir))?File.ReadAllLines(Index(dir)).Where(n=>End(n).HasValue).ToList():null;}catch(IOException){return null;}}
  static void WriteIndex(string dir,IEnumerable<string> names){string part=Index(dir)+".tmp";File.WriteAllLines(part,names.Distinct().OrderBy(n=>n,StringComparer.Ordinal).ToArray());if(File.Exists(Index(dir)))File.Delete(Index(dir));File.Move(part,Index(dir));}
  public static int Absent(string dir,string key){var names=Listed(dir);string mark="-"+Mark(key)+".txt.gz";return names==null?0:names.Count(n=>n.EndsWith(mark,StringComparison.Ordinal)&&!File.Exists(Path.Combine(dir,n)));}
  public static int Save(string dir,MarketFrame[] frames,ShadowStudy[] rejected,DateTime after){
   // An operation starts at the first time a wallet accepts the token, so each wallet opens one window for each token.
   var first=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var seen=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);var side=rejected.GroupBy(a=>a.Address,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Select(a=>a.Started.ToUniversalTime()).ToArray(),StringComparer.OrdinalIgnoreCase);
   var kept=new List<MarketFrame>();foreach(var f in frames.OrderBy(f=>f.Time)){
    var rows=new List<MarketSample>();foreach(var q in f.Rows){foreach(var b in q.Eligible)if(first.Add(q.Address+"|"+b))seen[q.Address]=f.Time;DateTime at;DateTime[] starts;if(seen.TryGetValue(q.Address,out at)&&f.Time-at<=Follow||side.TryGetValue(q.Address,out starts)&&starts.Any(t=>f.Time>=t.AddMinutes(-1)&&f.Time-t<=Follow))rows.Add(q);}
    if(f.Time>after&&f.Schema==ReplayEngine.Schema&&(rows.Count>0||!f.Tick))kept.Add(new MarketFrame{Time=f.Time,Tick=f.Tick,Schema=f.Schema,Key=f.Key,Rows=rows});
   }
   Directory.CreateDirectory(dir);foreach(var old in Directory.GetFiles(dir,Prefix+"*.tmp"))File.Delete(old);
   foreach(var g in kept.GroupBy(f=>f.Key??"")){
    var a=g.ToArray();string path=Path.Combine(dir,Prefix+a[0].Time.ToString(Stamp,CultureInfo.InvariantCulture)+"-"+a[a.Length-1].Time.ToString(Stamp,CultureInfo.InvariantCulture)+"-"+Mark(g.Key)+".txt.gz"),part=path+".tmp";
    using(var s=new FileStream(part,FileMode.Create,FileAccess.Write,FileShare.None)){using(var z=new GZipStream(s,CompressionMode.Compress,true))using(var w=new StreamWriter(z,new UTF8Encoding(false))){Write(w,g.Key,a);}s.Flush(true);}
    if(File.Exists(path))File.Delete(path);File.Move(part,path);WriteIndex(dir,(Listed(dir)??Files(dir).Select(f=>Path.GetFileName(f)).ToList()).Concat(new[]{Path.GetFileName(path)}));
   }return kept.Count;
  }
  // Only the captures made with these exact settings, and only before the ones still in the replay. A damaged file is skipped and counted.
  public static List<MarketFrame> Load(string dir,string key,DateTime before,out int bad){
   var all=new List<MarketFrame>();bad=0;string mark="-"+Mark(key)+".txt.gz";foreach(var file in Files(dir).Where(f=>f.EndsWith(mark,StringComparison.Ordinal))){
    try{using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))using(var z=new GZipStream(s,CompressionMode.Decompress))using(var r=new StreamReader(z,Encoding.UTF8)){var part=Read(r,key,before.AddMilliseconds(-1));if(part!=null)all.AddRange(part);}}catch(Exception){bad++;}
   }
   // After a restart the last capture of a file may open the next one.
   return all.GroupBy(f=>f.Time.Ticks/TimeSpan.TicksPerMillisecond).Select(g=>g.First()).ToList();
  }
  // Plain lines, much smaller and faster to read than JSON: K settings, N token, F capture, and one line for each quote. The last line says how many captures there are, so a cut file is noticed.
  static string Text(string x){return x==null?"":x.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');} static string Num(double? x){return x.HasValue?x.Value.ToString("R",CultureInfo.InvariantCulture):"";}
  static double? Num(string x){return x.Length==0?(double?)null:double.Parse(x,NumberStyles.Float,CultureInfo.InvariantCulture);} static string None(string x){return x.Length==0?null:x;}
  static void Write(TextWriter w,string key,MarketFrame[] frames){
   var ids=new Dictionary<string,int>();w.WriteLine("K\t"+Text(key));
   foreach(var f in frames){
    foreach(var q in f.Rows){string id=q.Address+"|"+q.Pair+"|"+q.Dex;if(!ids.ContainsKey(id)){ids[id]=ids.Count;w.WriteLine("N\t"+Text(q.Address)+"\t"+Text(q.Symbol)+"\t"+Text(q.Pair)+"\t"+Text(q.Dex));}}
    w.WriteLine("F\t"+f.Time.Ticks.ToString(CultureInfo.InvariantCulture)+"\t"+(f.Tick?"1":"0"));
    foreach(var q in f.Rows)w.WriteLine(string.Join("\t",new[]{ids[q.Address+"|"+q.Pair+"|"+q.Dex].ToString(CultureInfo.InvariantCulture),((f.Time-q.Seen).Ticks).ToString(CultureInfo.InvariantCulture),Num(q.Price),Num(q.Liquidity),Num(q.Volume),Num(q.Buys),Num(q.Sells),Num(q.BuyTax),Num(q.SellTax),Num(q.Opportunity),(q.Blocked?"B":"")+(q.Alert?"A":"")+(q.Suspect?"S":""),q.MaxMinutes.ToString(CultureInfo.InvariantCulture),Text(q.Setup),Text(q.Profile),Text(string.Join(";",q.Eligible))}));
   }w.WriteLine("E\t"+frames.Length);
  }
  static List<MarketFrame> Read(TextReader r,string key,DateTime before){
   if(r.ReadLine()!="K\t"+Text(key))return null;var all=new List<MarketFrame>();var names=new List<string[]>();var lists=new Dictionary<string,List<string>>();var pool=new Dictionary<string,string>();MarketFrame f=null;int count=0,end=-1;string line;
   Func<string,string> one=x=>{if(x.Length==0)return null;string y;if(!pool.TryGetValue(x,out y))pool[x]=y=x;return y;};
   while((line=r.ReadLine())!=null){
    var x=line.Split('\t');if(x[0]=="N"){names.Add(x);continue;}if(x[0]=="E"){end=int.Parse(x[1],CultureInfo.InvariantCulture);continue;}
    if(x[0]=="F"){f=new MarketFrame{Time=new DateTime(long.Parse(x[1],CultureInfo.InvariantCulture),DateTimeKind.Utc),Tick=x[2]=="1",Schema=ReplayEngine.Schema,Key=key};count++;if(f.Time<before)all.Add(f);continue;}
    var n=names[int.Parse(x[0],CultureInfo.InvariantCulture)];List<string> accepted;if(!lists.TryGetValue(x[14],out accepted))lists[x[14]]=accepted=x[14].Length==0?new List<string>():x[14].Split(';').ToList();
    f.Rows.Add(new MarketSample{Address=n[1],Symbol=n[2],Pair=None(n[3]),Dex=None(n[4]),Seen=f.Time.AddTicks(-long.Parse(x[1],CultureInfo.InvariantCulture)),Price=Num(x[2]).Value,Liquidity=Num(x[3]).Value,Volume=Num(x[4]),Buys=Num(x[5]),Sells=Num(x[6]),BuyTax=Num(x[7]),SellTax=Num(x[8]),Opportunity=Num(x[9]).Value,Blocked=x[10].Contains("B"),Alert=x[10].Contains("A"),Suspect=x[10].Contains("S"),MaxMinutes=int.Parse(x[11],CultureInfo.InvariantCulture),Setup=one(x[12]),Profile=one(x[13]),Eligible=accepted});
   }if(end!=count)throw new InvalidDataException("arquivo cortado");return all;
  }
  public static int Trim(string dir,DateTime now,long limit=Limit){
   int n=0;long sum=0;var gone=new HashSet<string>();foreach(var f in Files(dir).Reverse()){sum+=new FileInfo(f).Length;if((now-End(f).Value).TotalDays>Days||sum>limit){File.Delete(f);gone.Add(Path.GetFileName(f));n++;}}
   var names=Listed(dir);if(names!=null&&names.RemoveAll(f=>gone.Contains(f)||(now-End(f).Value).TotalDays>Days)>0)WriteIndex(dir,names);return n;
  }
 }

 // Numbers of one variant in one period, always against the original in the same operations.
 public sealed class LabStats {
  public int Pairs,WorsePairs,Entered,Changed,Groups,Unknown,Wins;public double Net,Diff,Low,High,P=1,WorseNet,WorseDiff;public List<double> Results=new List<double>();
  public double WorseMean{get{return WorsePairs==0?0:WorseNet/WorsePairs;}} public double Mean{get{return Pairs==0?0:Net/Pairs;}} public double DiffMean{get{return Pairs==0?0:Diff/Pairs;}}
  public double Missing{get{return Pairs+Unknown==0?1:(double)Unknown/(Pairs+Unknown);}}
  // Operations of the same hour share the same market, so the resampling keeps them together.
  // lost = opportunities of the period without any usable quote. They have no result for any variant, so they count as unknown.
  public static LabStats Of(IEnumerable<LabCase> cases,int v,int lost=0){
   var r=new LabStats{Unknown=lost};var hours=new Dictionary<long,double[]>();
   foreach(var c in cases){
    var o=c.Base[0];var x=c.Base[v];if(!o.Known||!x.Known){r.Unknown++;continue;}if(o.State==LabState.NoEntry&&x.State==LabState.NoEntry)continue;
    r.Pairs++;double d=x.Net-o.Net;r.Net+=x.Net;r.Diff+=d;if(Math.Abs(d)>1e-9)r.Changed++;if(x.State==LabState.Closed){r.Entered++;r.Results.Add(x.Net);if(x.Net>0)r.Wins++;}
    if(c.Worse[0].Known&&c.Worse[v].Known){r.WorsePairs++;r.WorseNet+=c.Worse[v].Net;r.WorseDiff+=c.Worse[v].Net-c.Worse[0].Net;}
    double[] h;long key=c.Signal.Ticks/TimeSpan.TicksPerHour;if(!hours.TryGetValue(key,out h))hours[key]=h=new double[2];h[0]+=d;h[1]++;
   }
   r.Groups=hours.Count;if(r.Groups<2||r.Changed==0)return r;var g=hours.OrderBy(h=>h.Key).Select(h=>h.Value).ToArray();
   // Fixed seed: the same data always gives the same answer.
   var dice=new Random(524);const int Times=4000;int better=0;var means=new double[Times];double all=Math.Abs(r.Diff);
   for(int i=0;i<Times;i++){double flip=0,sum=0,n=0;for(int k=0;k<g.Length;k++){flip+=dice.Next(2)==0?g[k][0]:-g[k][0];var pick=g[dice.Next(g.Length)];sum+=pick[0];n+=pick[1];}if(Math.Abs(flip)>=all-1e-9)better++;means[i]=sum/n;}
   Array.Sort(means);r.Low=means[Times/40];r.High=means[Times-1-Times/40];r.P=(1.0+better)/(Times+1);return r;
  }
 }

 public sealed class LabLook {public DateTime When,From,Cut,To;public string Key,Chosen;public int Cases;public double Diff,P;public string Verdict;}

 public sealed class LabReport {
  public const int MinDevelop=60,MinValidate=30,MinGroups=10,MinChanged=10;public const double MaxMissing=.2;
  public string Book,Source,Key,Issue,Verdict,Advice;public List<LabVariant> Variants;public List<LabCase> Cases=new List<LabCase>();public LabStats[] Develop,Validate;public DateTime From,Cut,To;public int Chosen,Border,Looks,NoQuote,Stories,BadFiles;
  public double? RecordedGap;public int RecordedPairs;public LabSizes Sizes;public ReplaySettings Settings;
  // Every opportunity of the source, also the ones without a usable quote. An opportunity that cannot be compared stays in the count, by reason.
  public int Total,Absent,OtherEngine,Holes;public bool FramesLost;public TimeSpan HoleTime;public readonly Dictionary<string,int> Excluded=new Dictionary<string,int>();readonly int[] lost=new int[2];
  void Exclude(string why,DateTime signal){int n;Excluded.TryGetValue(why,out n);Excluded[why]=n+1;NoQuote++;lost[signal<Cut?0:1]++;}
  public static string Enough(LabStats s,int min){return s.Pairs+s.Unknown==0?"Sem dados":s.Pairs<min?"Amostra insuficiente: "+s.Pairs+" de "+min:s.Groups<MinGroups?"Amostra insuficiente: "+s.Groups+" de "+MinGroups+" horas distintas":s.Missing>MaxMissing?"Amostra incompleta: "+Math.Round(s.Missing*100)+"% sem desfecho":null;}
  // Reading of the development period. The limit is divided by the number of variants, because the best of many looks good by luck alone.
  public string State(int v){
   if(v==0)return "Referência";var s=Develop[v];string few=Enough(s,MinDevelop);if(few!=null)return few;if(s.Changed<MinChanged)return "Quase nada mudou: "+s.Changed+" operações";
   if(s.P*(Variants.Count-1)<.05)return s.Diff>0?"Melhor no desenvolvimento":"Pior que a original";return "Sem diferença clara";
  }

  // Everything that the computation needs, copied before leaving the screen thread.
  public sealed class Input {public string Book,Source,Key,Root;public MarketFrame[] Frames;public ReplaySettings Settings;public LedgerPosition[] Trades;public ShadowStudy[] Rejected;public LabLook[] Looks;public string Archive;public bool FramesLost;}
  public const string FromCaptures="Oportunidades das capturas",FromTrades="Operações encerradas",FromShadow="Rejeitadas do Shadow";
  static string Id(string address,string pair){return (address+"|"+pair).ToLowerInvariant();}
  // Last known suspicion of each pool of a token, as the replay keeps it.
  static void Keep(Dictionary<string,Dictionary<string,bool>> pools,MarketSample q){if(!q.Suspect&&!pools.ContainsKey(q.Address))return;Dictionary<string,bool> all;if(!pools.TryGetValue(q.Address,out all))pools[q.Address]=all=new Dictionary<string,bool>(1);all[(q.Pair+"|"+q.Dex).ToLowerInvariant()]=q.Suspect;}
  static bool Held(Dictionary<string,Dictionary<string,bool>> pools,MarketSample q){Dictionary<string,bool> all;return pools.TryGetValue(q.Address,out all)&&all.Values.Any(v=>v);}
  public static LabReport Run(Input x,Func<bool> stop=null){
   var r=new LabReport{Book=x.Book,Source=x.Source,Key=x.Key,Variants=LabVariant.For(x.Settings),Settings=x.Settings};var live=x.Frames.Where(f=>f.Schema==ReplayEngine.Schema&&f.Key==x.Key);
   if(x.Archive!=null)live=LabArchive.Load(x.Archive,x.Key,x.Frames.Select(f=>f.Time).DefaultIfEmpty(DateTime.MaxValue).Min(),out r.BadFiles).Concat(live);r.FramesLost=x.FramesLost;if(x.Archive!=null)r.Absent=LabArchive.Absent(x.Archive,x.Key);var frames=live.OrderBy(f=>f.Time).ToArray();int full=frames.Count(f=>!f.Tick);
   if(full<20){r.Issue="Faltam capturas: "+full+" de 20 ciclos com os parâmetros atuais.";return r;}
   r.From=frames[0].Time;r.To=frames[frames.Length-1].Time;r.Cut=frames[Math.Min(frames.Length-1,MainForm.SplitAt(frames,.7))].Time;
   for(int i=1;i<frames.Length;i++){var hole=frames[i].Time-frames[i-1].Time;if(hole>TimeSpan.FromSeconds(LabRun.Hole)){r.Holes++;r.HoleTime+=hole;}}
   var paths=new Dictionary<string,List<LabQuote>>();var pools=new Dictionary<string,Dictionary<string,bool>>(StringComparer.OrdinalIgnoreCase);foreach(var f in frames){foreach(var q in f.Rows)Keep(pools,q);for(int i=0;i<f.Rows.Count;i++){var q=f.Rows[i];if(string.IsNullOrEmpty(q.Pair))continue;List<LabQuote> list;string id=Id(q.Address,q.Pair);if(!paths.TryGetValue(id,out list))paths[id]=list=new List<LabQuote>();list.Add(new LabQuote{Now=f.Time,Tick=f.Tick,Row=i,Q=q,Held=Held(pools,q)});}}
   if(x.Source==FromCaptures)r.Signals(frames);
   else if(x.Source==FromTrades)foreach(var t in x.Trades.Where(t=>t.Done)){
    if(t.Engine!=ObservationResearch.CurrentEngine){r.OtherEngine++;continue;}string flaw=t.NoEntry?"operação sem registro da compra":!t.Registered.HasValue?"operação sem resultado registrado":string.IsNullOrEmpty(t.Pair)?"operação sem par registrado":null;if(flaw!=null){r.Exclude(flaw,t.Opened);continue;}
    r.Cases.Add(new LabCase{Address=t.Address,Symbol=t.Symbol,Pair=t.Pair,Signal=t.Opened,Forced=true,Recorded=t.Registered});}
   // The blocks by disagreement between GoPlus and the chain are another question, and have a study of their own. They do not enter here.
   else foreach(var g in x.Rejected.Where(a=>a.Experiment!=CreatorSplit.Experiment&&(x.Book==PortfolioRules.Shared||a.Profile==x.Book)).GroupBy(a=>a.Address,StringComparer.OrdinalIgnoreCase)){var a=g.OrderBy(y=>string.IsNullOrEmpty(y.Pair)).ThenBy(y=>y.Started).First();if(string.IsNullOrEmpty(a.Pair)){r.Exclude("rejeição sem par registrado",a.Started.ToUniversalTime());continue;}r.Cases.Add(new LabCase{Address=a.Address,Symbol=a.Symbol,Pair=a.Pair,Signal=a.Started.ToUniversalTime(),Forced=true,Free=true});}
   r.Total=r.Cases.Count+r.NoQuote;var stories=StoryLog.Load(x.Root);r.Stories=stories.Count;var worse=x.Settings.Stress();
   foreach(var c in r.Cases.ToArray()){
    if(stop!=null&&stop())return null;c.Book=x.Book;List<LabQuote> all;paths.TryGetValue(Id(c.Address,c.Pair),out all);var near=all==null?new LabQuote():all.FirstOrDefault(q=>q.Now>=c.Signal.AddSeconds(-12));
    if(near.Q==null||c.Forced&&near.Now>c.Signal.AddSeconds(90)){r.Cases.Remove(c);r.Exclude("sem cotação na captura do momento",c.Signal);continue;}
    c.Dex=near.Q.Dex;c.Minutes=near.Q.MaxMinutes;c.Until=c.Signal.AddMinutes((c.Forced?5:LabRun.Attempts+5)+StudyRules.Duration(c.Minutes));var begin=c.Forced?c.Signal.AddSeconds(-12):c.Signal;
    if(c.Forced&&!c.Free){var before=all.Where(q=>q.Now>=c.Signal.AddMinutes(-3)&&q.Now<c.Signal&&q.Q.Eligible.Contains(x.Book)).Select(q=>(DateTime?)q.Now).FirstOrDefault();c.Early=before;if(before.HasValue)begin=before.Value;}
    c.Path.AddRange(all.Where(q=>q.Now>=begin&&q.Now<=c.Until&&string.Equals(q.Q.Dex,c.Dex,StringComparison.OrdinalIgnoreCase)));c.Ended=r.To>c.Until;
    // An operation that crosses the cut, or that the captures did not follow to the end, enters no period. This depends on the clock, never on the result.
    c.Part=!c.Ended||c.Signal<r.Cut&&c.Until>=r.Cut?-1:c.Signal<r.Cut?0:1;if(c.Part<0)r.Border++;
    c.Base=r.Variants.Select(v=>LabRun.Of(c,v,x.Settings,stories)).ToArray();c.Worse=r.Variants.Select(v=>LabRun.Of(c,v,worse,stories)).ToArray();
   }
   var real=r.Cases.Where(c=>c.Recorded.HasValue&&c.Base[0].State==LabState.Closed).ToArray();r.RecordedPairs=real.Length;if(real.Length>0)r.RecordedGap=real.Average(c=>Math.Abs(c.Base[0].Net-c.Recorded.Value));
   var early=r.Cases.Where(c=>c.Part==0).ToArray();var late=r.Cases.Where(c=>c.Part==1).ToArray();r.Develop=Enumerable.Range(0,r.Variants.Count).Select(v=>LabStats.Of(early,v,r.lost[0])).ToArray();r.Validate=new LabStats[r.Variants.Count];r.Validate[0]=LabStats.Of(late,0,r.lost[1]);
   r.Sizes=LabSizes.Of(r.Cases,x.Settings,x.Book,stories,stop,r,x.Source==FromCaptures?frames:null);if(r.Sizes==null)return null;
   r.Judge(late,x.Looks??new LabLook[0]);return r;
  }
  // First time each token passed the filters of the wallet. Only full cycles start an observation, as in the agent.
  void Signals(MarketFrame[] frames){
   var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var refused=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
   foreach(var f in frames)if(!f.Tick)foreach(var q in f.Rows){if(!q.Eligible.Contains(Book)||known.Contains(q.Address))continue;
    if(q.Price>0&&!q.Suspect&&!string.IsNullOrEmpty(q.Pair)&&f.Time-q.Seen<=TimeSpan.FromSeconds(LabRun.Fresh)){known.Add(q.Address);Cases.Add(new LabCase{Address=q.Address,Symbol=q.Symbol,Pair=q.Pair,Signal=f.Time});}else if(!refused.ContainsKey(q.Address))refused[q.Address]=f.Time;}
   foreach(var x in refused)if(!known.Contains(x.Key))Exclude("aprovada só com cotação velha, suspeita ou sem par",x.Value);
  }
  // One variant is chosen with the first period and only that one is checked in the second. The others keep their validation hidden.
  void Judge(LabCase[] late,LabLook[] looks){
   for(int v=1;v<Variants.Count;v++)if(Enough(Develop[v],MinDevelop)==null&&Develop[v].Changed>=MinChanged&&Develop[v].Diff>0&&(Chosen==0||Develop[v].DiffMean>Develop[Chosen].DiffMean))Chosen=v;
   // The same validation days seen again with more data are another attempt, and the limit becomes stricter.
   Looks=looks.Count(l=>l.Key==Mark&&Math.Abs((l.To-To).TotalSeconds)>1&&l.Cut<To&&l.To>Cut);
   if(Chosen==0){bool few=Develop.Skip(1).All(s=>Enough(s,MinDevelop)!=null);Verdict=few?"Amostra insuficiente":"Nenhuma candidata";Advice=few?"Ainda não há operações comparáveis suficientes para escolher nada. Mantenha a estratégia original e continue coletando.":"Nenhuma configuração superou a original no período de desenvolvimento. A original continua como referência.";return;}
   var s2=Validate[Chosen]=LabStats.Of(late,Chosen,lost[1]);string name=Variants[Chosen].Name,few2=Enough(s2,MinValidate);double limit=.05/(1+Looks);
   if(few2!=null){Verdict="Validação insuficiente";Advice="“"+name+"” foi a melhor no desenvolvimento, mas a validação não basta. "+few2+". Não mude a estratégia com isto.";return;}
   if(s2.Diff>0&&s2.P<limit&&s2.WorseDiff>0){Verdict="Candidata a nova coleta";Advice="“"+name+"” também foi melhor na validação e com custos piores. Sugestão: testar em uma coleta nova antes de decidir."+(s2.Mean<=0?" Mesmo assim, ela ainda perde dinheiro depois dos custos.":"")+" Nada foi alterado.";return;}
   Verdict="Não confirmada";Advice="“"+name+"” foi a melhor no desenvolvimento, mas a vantagem não se confirmou "+(s2.Diff>0&&s2.P<limit?"com custos piores":"na validação")+". A original continua como referência.";
  }
  public string Mark{get{return Book+"|"+Source+"|"+Key;}}
  public LabLook Look(){return new LabLook{When=DateTime.UtcNow,From=From,Cut=Cut,To=To,Key=Mark,Chosen=Variants[Chosen].Id,Cases=Cases.Count,Diff=Validate[Chosen].DiffMean,P=Validate[Chosen].P,Verdict=Verdict};}
 }
}
