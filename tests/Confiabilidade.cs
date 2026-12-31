using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace BNBIntelligence {
 // Reliability of the prices of open positions. Every address, price and time is invented.
 public partial class MainForm {
  static partial void QuoteTests(Dictionary<string,Action> to,FakeNet net){
   to["p1 cotacoes periodos sem preco"]=QuoteSpells;to["p1 cotacoes preco em duvida"]=QuoteDoubts;to["p1 cotacoes candles"]=()=>QuoteCandles(net);to["p1 cotacoes candles alarmes"]=QuoteCandleRates;to["p1 cotacoes filas"]=QuoteLanes;
   to["p1 cotacoes pausa compartilhada"]=()=>QuotePause(net);to["p1 cotacoes troca de pool"]=()=>QuoteMove(net);to["p1 cotacoes outra fonte"]=()=>QuoteChain(net);to["p1 cotacoes acesso web"]=()=>QuoteWebLimits(net);to["p1 cotacoes mesma carteira"]=()=>QuoteSameWallet(net);to["p1 cotacoes arquivo e telas"]=()=>QuoteFiles(net);to["p1 cotacoes simulacao"]=QuoteSimulation;
  }
  static readonly DateTime PriceStart=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);static PricePool QPool(){return new PricePool{Address=CA,Pair=PoolA,Dex=Dex,Symbol="TST",Wallets=new[]{W}};}
  static HeardQuote QHeard(double at,double? price,double? liquidity=30000,string pair=null,Photo photo=Photo.New,double first=double.NaN){var t=new Token{Address=CA,Pair=pair??PoolA,Dex=Dex,Price=price,Liquidity=liquidity,Buys=5,Sells=5,Volume=10,Seen=PriceStart.AddSeconds(at),FirstSeen=PriceStart.AddSeconds(double.IsNaN(first)?at:first),Photo=photo};return new HeardQuote{T=t,Flow="Monitor",At=t.Seen,Price=price,Liquidity=liquidity,Volume=10,Buys=5,Sells=5};}
  // One look a second. feed says what arrives at that second.
  static PriceWatch QRun(int seconds,Func<int,HeardQuote> feed,Func<int,FeedState> state=null,Func<int,bool> look=null){
   var w=new PriceWatch();w.Hold(new[]{QPool()},PriceStart);for(int s=0;s<=seconds;s++){var q=feed(s);if(q!=null)w.Hear(q);if(look==null||look(s))w.Step(state==null?new FeedState{LastPass=PriceStart.AddSeconds(s)}:state(s),PriceStart.AddSeconds(s));}return w;
  }
  static void QuoteSpells(){
   var calm=QRun(600,s=>s%5==0?QHeard(s,1+s*.0001):null);Check(calm.Ended.Count==0&&calm.Open(QPool().Key)==null&&calm.Held==600,"cotacao a cada 5 s: nenhum periodo, "+calm.Held+" s de posicao");
   var gaps=calm.Times.Read("intervalo entre preços da posição (s)");Check(gaps.P50==5&&gaps.P99==5&&gaps.Total==120,"intervalos medidos: "+gaps.P50);
   // Every cause, with the same silence from 100 to 200.
   Func<int,bool> quiet=s=>s>100&&s<200;var now=new Dictionary<string,Func<int,FeedState>>();Func<int,FeedState> good=s=>new FeedState{LastPass=PriceStart.AddSeconds(s)};
   Action<BlindCause,Func<int,HeardQuote>,Func<int,FeedState>> cause=(want,during,state)=>{
    var w=QRun(260,s=>s%5!=0?null:quiet(s)?during(s):QHeard(s,s<150?1:.8),state);var x=w.Ended.Single();Check(x.Cause==want&&x.From==PriceStart.AddSeconds(115)&&x.To==PriceStart.AddSeconds(200)&&x.Seconds(PriceStart)==85&&x.Before==1&&x.After==.8&&!x.Closed,"causa "+want+": "+x.Cause+" "+x.Seconds(PriceStart));Check(Math.Abs(x.By.Values.Sum()-85)<=1,"os segundos somam o periodo: "+x.By.Values.Sum());Check(PriceWatch.Name(want).Length>5,"nome");};
   cause(BlindCause.Paused,s=>null,s=>new FeedState{Paused=quiet(s),LastPass=PriceStart.AddSeconds(s)});cause(BlindCause.NoAnswer,s=>null,s=>new FeedState{Failures=quiet(s)?2:0,LastPass=PriceStart.AddSeconds(s)});cause(BlindCause.Monitor,s=>null,s=>new FeedState{LastPass=PriceStart.AddSeconds(quiet(s)?90:s)});
   cause(BlindCause.Empty,s=>QHeard(s,1,0),good);cause(BlindCause.Order,s=>QHeard(s,1,30000,null,Photo.Unsure),good);cause(BlindCause.OtherPool,s=>QHeard(s,.4,90000,PoolB),good);cause(BlindCause.Absent,s=>null,good);
   cause(BlindCause.Frozen,s=>QHeard(s,1,30000,null,Photo.Repeated,-400),good);
   // The computer slept: 100 seconds without one look.
   var slept=QRun(260,s=>s%5==0&&!quiet(s)?QHeard(s,1):null,null,s=>!quiet(s));Check(slept.Ended.Single().Cause==BlindCause.Stopped&&slept.Held<180,"programa parado tem causa propria e nao conta como posicao acompanhada: "+slept.Held);
   // The position leaves in the middle, another never had a price, and a shorter wait is not a period.
   var left=QRun(150,s=>s%5==0&&s<=100?QHeard(s,1):null);Check(left.Open(QPool().Key)!=null,"periodo aberto");left.Hold(new PricePool[0],PriceStart.AddSeconds(150));Check(left.Ended.Single().Closed&&!left.Ended[0].After.HasValue&&left.Count==0,"a posicao saiu no meio");
   var never=QRun(30,s=>null);Check(never.Open(QPool().Key).LastPrice==DateTime.MinValue&&!never.Open(QPool().Key).Before.HasValue,"sem nenhum preco nada e inventado");Check(QRun(60,s=>s%15==0?QHeard(s,1):null).Ended.Count==0,"15 s ainda e o limite das saidas");
   var other=new PriceWatch();other.Hold(new[]{QPool()},PriceStart);var stranger=QHeard(1,1);stranger.T.Address=Other;other.Hear(stranger);other.Step(new FeedState(),PriceStart.AddSeconds(2));Check(other.Open(QPool().Key)==null&&other.Times.Rows().Length==0,"outro token nao entra");
   // Another origin answered during the silence. It does not end it: the engine had nothing.
   var w2=new PriceWatch();w2.Hold(new[]{QPool()},PriceStart);w2.Hear(QHeard(0,1));w2.Step(new FeedState{Paused=true},PriceStart.AddSeconds(20));w2.Chain(QPool().Key,.5,PriceStart.AddSeconds(25));w2.Hear(QHeard(60,.5));Check(w2.Ended.Single().ChainReadings==1&&w2.Ended[0].ChainPrice==.5&&w2.Ended[0].Seconds(PriceStart)==45,"a leitura da cadeia fica anotada no periodo");
   var book=new LatencyBook();for(int i=1;i<=100;i++)book.Add("a",i);var row=book.Read("a");Check(Math.Abs(row.P50.Value-50.5)<.01&&Math.Abs(row.P95.Value-95.05)<.01&&Math.Abs(row.P99.Value-99.01)<.01&&row.Max==100&&book.Read("b")==null,"p50, p95 e p99: "+row.P50+" "+row.P95+" "+row.P99);for(int i=0;i<5000;i++)book.Add("a",7);Check(book.Read("a").P99==7&&book.Read("a").Total==5100,"so as ultimas amostras");book.Add("a",double.NaN);book.Add("a",-1);Check(book.Read("a").Total==5100,"numero invalido nao entra");
  }
  static void QuoteDoubts(){
   Func<double,double,double,double,PriceJump> judge=(p0,l0,p1,l1)=>JumpRule.Judge(p0,l0,p1,l1);
   Check(judge(1,30000,1.2,30000)==PriceJump.Normal&&judge(1,30000,.1,30000*Math.Sqrt(.1))==PriceJump.Supported&&judge(1,30000,9,90000)==PriceJump.Supported,"queda ou alta forte com a liquidez acompanhando e real");
   Check(judge(1,30000,.1,30000)==PriceJump.Decimals&&judge(1,30000,1000,30000)==PriceJump.Decimals&&judge(1,30000,.2,30000)==PriceJump.Unsupported,"preco que salta com a liquidez parada");Check(judge(1,30000,1.8,20)==PriceJump.Withdrawn&&judge(1,30000,.01,30)==PriceJump.Withdrawn,"liquidez retirada nao e preco errado");
   Check(judge(1,500,9,500)==PriceJump.Unknown&&JumpRule.Judge(null,1,1,1)==PriceJump.Unknown&&JumpRule.Judge(1,30000,1,null)==PriceJump.Unknown,"sem dado, desconhecido");
   var bad=QRun(120,s=>s%5==0?QHeard(s,s>=60&&s<90?.1:1):null);Check(bad.Doubts.Count==1&&bad.Doubts[0].Kind==PriceWatch.DoubtDecimals&&bad.Ended.Count==0,"casas decimais: em duvida, e nunca somado ao tempo sem preco: "+string.Join(",",bad.Doubts.Select(d=>d.Kind)));
   var old=QRun(200,s=>s%5==0?QHeard(s,1,30000,null,Photo.Repeated,0):null);Check(old.Doubt(QPool().Key).SequenceEqual(new[]{PriceWatch.DoubtOld}),"mesmo conteudo por mais de 90 s com negociacoes");
   // The source runs behind the chain: a difference that a renewal ends is not one.
   Func<double,double,PriceWatch> chain=(from,to)=>{var w=new PriceWatch();w.Hold(new[]{QPool()},PriceStart);for(int s=0;s<=300;s+=5){w.Hear(QHeard(s,1));w.Chain(QPool().Key,s>=from&&s<to?.8:1.01,PriceStart.AddSeconds(s));w.Step(new FeedState{LastPass=PriceStart.AddSeconds(s)},PriceStart.AddSeconds(s));}return w;};
   Check(chain(100,130).Doubts.Count==0,"30 s de diferenca e o atraso normal da fonte");var apart=chain(100,200);Check(apart.Doubts.Count==1&&apart.Doubts[0].Kind==PriceWatch.DoubtChain&&apart.Doubts[0].Other==.8&&(apart.Doubts[0].To.Value-apart.Doubts[0].From).TotalSeconds==55,"divergencia que persiste");
   // The market goes to another pool.
   Func<int,HeardQuote> migrate=s=>s%5==0?QHeard(s,1,s<60?30000:4000):s%5==1&&s>60?QHeard(s,.4,60000,PoolB):null;var moved=QRun(200,migrate);Check(moved.Moves.Count==1&&moved.Moves[0].Kind.Contains("outro pool")&&moved.Moves[0].OtherPair==PoolB&&moved.Moves[0].Price==1&&moved.Moves[0].OtherPrice==.4,"liquidez em outro pool, uma vez so");
   var gone=QRun(200,s=>s%5==0&&s<60?QHeard(s,1):s%5==1?QHeard(s,.4,60000,PoolB):null);Check(gone.Moves.Count==1&&gone.Moves[0].Kind.Contains("sumiu")&&gone.Open(QPool().Key).Before==1,"o pool da entrada sumiu, e o preco do outro nunca vira o da posicao");Check(QRun(200,s=>s%5==0?QHeard(s,1):s%5==1?QHeard(s,.99,60000,PoolB):null).Moves.Count==0,"um segundo pool maior nao e uma mudanca");
  }

  // ---- Candles
  static List<Candle> QCandles(Random r,int n,double start,int mood){
   var list=new List<Candle>();double p=start;long t=1767600000;for(int i=0;i<n;i++,t+=60){
    if(r.NextDouble()<.12)t+=60*r.Next(1,6); // GeckoTerminal leaves out the minutes without trades
    double drift=mood==1&&i==n/2?Math.Log(4):mood==1&&i==n/2+2?-Math.Log(3.8):mood==2&&i>=n-6&&i<n-3?-Math.Log(3):mood==3?.12:0;double open=p*Math.Exp((r.NextDouble()-.5)*.04),close=open*Math.Exp(drift+(r.NextDouble()-.5)*.16);
    list.Add(new Candle{Time=t,Open=open,Close=close,High=Math.Max(open,close)*(1+r.NextDouble()*.15),Low=Math.Min(open,close)*(1-r.NextDouble()*.13),Volume=r.NextDouble()*5000});p=close;}
   return list;
  }
  static void QuoteCandles(FakeNet net){
   var r=new Random(5);var good=QCandles(r,30,1e-7,0);double last=good.Last().Close;var report=CandleAudit.Check(good,last);Check(report.Notes.Count==0&&!report.Changes&&report.Clean.Length==30&&report.Span>=12,"serie boa passa inteira");
   Action<string,Action<Candle[]>,CandleFlaw,int> planted=(name,change,flaw,outs)=>{var c=good.Select(x=>new Candle{Time=x.Time,Open=x.Open,High=x.High,Low=x.Low,Close=x.Close,Volume=x.Volume}).ToArray();change(c);string before=string.Join(",",c.Select(x=>x.High));var x2=CandleAudit.Check(c,last);
    Check(x2.Notes.Any(n=>n.Flaw==flaw)&&x2.Original.Length-x2.Clean.Length==outs,name+": "+string.Join(",",x2.Notes.Select(n=>n.Flaw+" "+n.Factor))+" fora "+(x2.Original.Length-x2.Clean.Length));Check(string.Join(",",x2.Original.Select(x=>x.High))==before,"o original fica como veio");};
   Action<Candle,double> scale=(c,k)=>{c.Open*=k;c.High*=k;c.Low*=k;c.Close*=k;};
   planted("um candle mil vezes maior",c=>scale(c[25],1000),CandleFlaw.Decimals,1);planted("dois candles dez vezes menores",c=>{scale(c[20],.1);scale(c[21],.1);},CandleFlaw.Decimals,2);planted("o primeiro candle em outra escala",c=>scale(c[0],1e9),CandleFlaw.Decimals,1);planted("o ultimo candle em outra escala",c=>scale(c[29],100),CandleFlaw.Decimals,1);planted("preco invertido em um minuto",c=>scale(c[24],37),CandleFlaw.Jump,1);
   planted("maxima abaixo do corpo",c=>c[26].High=c[26].Low*.5,CandleFlaw.Shape,1);planted("so a maxima com casas decimais erradas",c=>c[26].High=Math.Max(c[26].Open,c[26].Close)*1000,CandleFlaw.Decimals,1);planted("pavio de cinco vezes",c=>c[26].High=Math.Max(c[26].Open,c[26].Close)*5,CandleFlaw.Wick,0);planted("a escala mudou e ficou",c=>{for(int i=0;i<22;i++)scale(c[i],1e6);},CandleFlaw.Level,22);planted("horario que nao e um minuto",c=>c[10].Time+=17,CandleFlaw.Clock,0);
   Check(CandleAudit.Check(good,last*2).Notes.Single().Flaw==CandleFlaw.Scale&&CandleAudit.Check(good,null).Notes.Count==0&&CandleAudit.Check(null,1).Clean.Length==0,"distante da cotacao so fica anotado, e sem cotacao nada e inventado");
   // The real chart of the program: one minute with the wrong decimals passes all its checks and becomes the resistance.
   try{
    PublicApi.ResetLimits();PublicApi.ResetGecko();net.CandleTimes=i=>1.04-i*.001;var clean=PublicApi.Chart(Quote(PoolA,1));Check(clean.Bars!=null&&clean.Resistance<1.2&&clean.Structure=="Alta HH/HL","grafico normal em alta: "+clean.Structure+" "+clean.ChartEvidence);
    net.CandleTimes=i=>i==9?1000:1.04-i*.001;PublicApi.ResetGecko();var wrong=PublicApi.Chart(Quote(PoolA,1));Check(wrong.Bars!=null&&wrong.Resistance>1000&&wrong.Structure!=clean.Structure,"CONFIRMADO no agente atual: o candle errado entra na estrutura: "+wrong.Structure+" "+wrong.Resistance);
    var audit=CandleAudit.Check(wrong.Bars,wrong.Price);Check(audit.Changes&&audit.Notes.Single().Flaw==CandleFlaw.Decimals&&audit.After==clean.Structure&&Math.Abs(audit.HighAfter.Value-clean.Resistance.Value)<1e-9,"a auditoria mostra a leitura sem ele: "+audit.After);Check(wrong.Resistance>1000,"e nao muda o que o agente leu");
    net.CandleTimes=i=>1000;PublicApi.ResetGecko();Check(PublicApi.Chart(Quote(PoolA,1)).Bars==null,"a serie inteira em outra escala ja era recusada");
   }finally{net.CandleTimes=null;PublicApi.ResetGecko();}
  }
  // Study 34 asked for at most 1% of alarms in good series. Here the good ones also pump, fall, and miss minutes.
  static void QuoteCandleRates(){
   var r=new Random(2026);int series=0,alarmed=0,noted=0,found=0,planted=0;
   for(int i=0;i<4000;i++){var c=QCandles(r,14+r.Next(26),Math.Pow(10,-r.Next(3,12)),i%4);double quote=c.Last().Close*Math.Exp((r.NextDouble()-.5)*.2);var x=CandleAudit.Check(c,quote);series++;if(x.Clean.Length<x.Original.Length)alarmed++;if(x.Notes.Count>0)noted++;
    int at=r.Next(1,c.Count-1),k=r.Next(1,7)*(r.Next(2)*2-1);double f=Math.Pow(10,k);c[at].Open*=f;c[at].High*=f;c[at].Low*=f;c[at].Close*=f;planted++;long when=c[at].Time;if(CandleAudit.Check(c,quote).Notes.Any(n=>n.Out&&n.Time==when))found++;}
   Console.WriteLine("  candles: "+series+" series boas, "+(100.0*alarmed/series).ToString("0.00")+"% com candle retirado, "+(100.0*noted/series).ToString("0.00")+"% com alguma anotacao; "+(100.0*found/planted).ToString("0.0")+"% dos erros de casas decimais achados");
   Check(alarmed<=series*.01,"alarmes em series boas: "+alarmed+" de "+series);Check(found>=planted*.99,"erros plantados encontrados: "+found+" de "+planted);
  }

  static void QuoteLanes(){
   var now=PriceStart;Func<ProviderLanes> dex=()=>{var x=new ProviderLanes(60,4,20,4);x.Need(1);return x;};Func<ProviderLanes,LaneUse,int> spend=(l,u)=>{int n=0;while(n<200&&l.Take(u,now)==null){l.Done(u,now,false);n++;}return n;};
   // Everybody asks as much as possible, the last one first. Each use still reaches its reserve.
   var lanes=dex();var got=new[]{LaneUse.Network,LaneUse.Study,LaneUse.Scanner,LaneUse.Order}.Select(u=>spend(lanes,u)).ToArray();Check(got.SequenceEqual(new[]{8,4,20,4}),"cada uso para no que os outros precisam: "+string.Join(",",got));int exits=0;for(int i=0;i<12;i++){if(lanes.Take(LaneUse.Exit,now)==null){lanes.Done(LaneUse.Exit,now,false);exits++;}now=now.AddSeconds(5);}Check(exits==12,"as saidas perguntam a cada 5 s mesmo com a cota disputada");
   // Never more than the limit in any minute, whoever asks, and the exits are never refused for lack of place at their own rhythm.
   lanes=dex();now=PriceStart;var r=new Random(3);var sent=new List<double>();double next=0;int late=0;for(int i=0;i<20000;i++){now=now.AddMilliseconds(r.Next(200));double at=(now-PriceStart).TotalSeconds;if(at>=next){next=at+3;if(lanes.Take(LaneUse.Exit,now)==null){sent.Add(at);lanes.Done(LaneUse.Exit,now,false);}else late++;}var u=(LaneUse)r.Next(1,5);if(lanes.Take(u,now)==null){sent.Add(at);lanes.Done(u,now,false);}}int most=0;for(int i=0,j=0;i<sent.Count;i++){while(sent[i]-sent[j]>=60)j++;most=Math.Max(most,i-j+1);}Check(most<=60&&most>50&&late==0,"o limite da fonte nunca passa, e as saidas nunca ficam sem lugar: "+most+" "+late);
   // A slow use holds only itself.
   lanes=dex();int air=0;while(lanes.Take(LaneUse.Scanner,now)==null)air++;Check(air==4&&lanes.Take(LaneUse.Exit,now)==null,"a consulta lenta do scanner nao segura a saida: "+air);lanes.Done(LaneUse.Exit,now,false);for(int i=1;i<4;i++)lanes.Done(LaneUse.Scanner,now,false);
   lanes.Done(LaneUse.Scanner,now,true,300);Check(lanes.Take(LaneUse.Exit,now)==null&&lanes.Take(LaneUse.Order,now)==null&&lanes.Take(LaneUse.Scanner,now.AddSeconds(299))==ProviderLanes.Paused&&lanes.Take(LaneUse.Network,now.AddSeconds(299))==ProviderLanes.Paused,"429 do scanner para o scanner e quem vem depois");lanes.Done(LaneUse.Exit,now,false);lanes.Done(LaneUse.Order,now,false);Check(lanes.Take(LaneUse.Scanner,now.AddSeconds(301))==null,"e acaba no prazo");
   // The limit given to the exits is obeyed, and they are the first to come back, with one request.
   lanes=dex();lanes.Take(LaneUse.Exit,now);lanes.Done(LaneUse.Exit,now,true,120);Check(lanes.Take(LaneUse.Exit,now.AddSeconds(119))!=null&&lanes.Take(LaneUse.Scanner,now.AddSeconds(121))==ProviderLanes.ExitsFirst&&lanes.Take(LaneUse.Exit,now.AddSeconds(121))==null&&lanes.Take(LaneUse.Exit,now.AddSeconds(121))==ProviderLanes.Busy,"Retry-After vale para as saidas tambem");lanes.Done(LaneUse.Exit,now.AddSeconds(121),false);Check(lanes.Take(LaneUse.Scanner,now.AddSeconds(122))==null,"depois da primeira resposta os outros voltam");
   // The provider said a time to the scanner. The exits ask once, and when they are refused too that time is theirs.
   lanes=dex();lanes.Take(LaneUse.Scanner,now);lanes.Done(LaneUse.Scanner,now,true,300);lanes.Take(LaneUse.Exit,now);lanes.Done(LaneUse.Exit,now,true);Check(lanes.Until(LaneUse.Exit)==now.AddSeconds(300)&&lanes.Until(LaneUse.Order)==now.AddSeconds(300),"o prazo dito a um vale para quem tambem foi recusado");
   lanes=dex();var last=now;for(int i=0;i<8;i++){lanes.Take(LaneUse.Exit,last);lanes.Done(LaneUse.Exit,last,true);last=lanes.Until(LaneUse.Exit);}Check((last-now).TotalSeconds<=5+10+20+30*5&&lanes.Until(LaneUse.Study)>last,"sem prazo, as saidas voltam a tentar em no maximo 30 s");lanes=dex();lanes.Take(LaneUse.Exit,now);lanes.Done(LaneUse.Exit,now,true,86400);Check(lanes.Until(LaneUse.Exit)==now.AddSeconds(900),"o teto da pausa e o de hoje, 15 min");
   lanes=dex();lanes.Need(3);Check(lanes.Reserve(LaneUse.Exit)==54,"mais posicoes, mais reserva");lanes.Need(9);Check(lanes.Reserve(LaneUse.Exit)==56,"nunca mais que o total");
   // A provider without a number: only the pauses are apart.
   lanes=new ProviderLanes(0);int free=0;for(int i=0;i<200;i++)if(lanes.Take(LaneUse.Network,now)==null)free++;Check(free==200,"sem numero conhecido nada e contado");Check(Throws(()=>new ProviderLanes(-1))&&Throws(()=>new ProviderLanes(10,5,5,5)),"limite invalido");
  }

  // ---- With the program itself
  static MainForm QOpen(string dir,bool sources=false){Studies.Use(new Dictionary<string,bool>{{StudiesP1.Prices,true},{StudiesP1.OtherSources,sources}});var f=Open(dir);Studies.Use(new Dictionary<string,bool>{{StudiesP1.Prices,true},{StudiesP1.OtherSources,sources}});f.monitorTimer.Stop();f.QuoteTick(DateTime.UtcNow);return f;}
  static string QLog(string file){DiagnosticsLog.Flush();return string.Join("\n",Directory.GetFiles(DiagnosticsLog.Root,file+"*.csv",SearchOption.AllDirectories).Select(p=>{using(var s=new StreamReader(new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)))return s.ReadToEnd();}));}
  // The scanner receives one 429 and the source is already well again. The position has no price until the end of the pause that it did not cause.
  static void QuotePause(FakeNet net){
   string dir=P0Folder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});try{using(var f=QOpen(dir)){
    f.exitSwitch.Checked=true;f.Hold(W);f.QuoteTick(DateTime.UtcNow);f.Pass();f.QuoteTick(DateTime.UtcNow);string key=ObservationResearch.Key(CA,PoolA,Dex);Check(f.priceWatch.Count==1&&f.priceWatch.Open(key)==null,"posicao com preco");
    lock(net.Limited)net.Limited.Add("dexscreener");net.RetryAfter="300";Check(PublicApi.ExactRow(CA,PoolA,Dex)==null,"429 fora do monitor");lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;
    int hits=net.Count("dexscreener");net.Pools[0].Price=.5;f.Pass();Check(net.Count("dexscreener")==hits&&f.book.Positions.Count==1,"CONFIRMADO no agente atual: a pausa do scanner cala o monitor, e a queda de 50% nao e vista");
    var now=DateTime.UtcNow;f.QuoteTick(now.AddSeconds(14));f.QuoteTick(now.AddSeconds(30));f.QuoteTick(now.AddSeconds(45));var open=f.priceWatch.Open(key);Check(open!=null&&open.Cause==BlindCause.Paused,"periodo aberto com a causa: "+(open==null?"nenhum":PriceWatch.Name(open.Cause)));Check(ReadingBoard.At(new AssetKey(CA,PoolA,Dex),DateTime.UtcNow).Single(i=>i.Key=="cotacao_situacao").Text.StartsWith("sem preço"),"o investigador ve a situacao");
    PublicApi.ResetLimits();f.Pass();Check(f.book.Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss"),"sem a pausa o mesmo monitor vende na primeira passada");f.QuoteTick(now.AddSeconds(46));Check(f.priceWatch.Count==0,"posicao encerrada");
    string log=QLog("posicao_sem_preco");Check(log.Contains(PriceWatch.Name(BlindCause.Paused))&&log.Contains(W)&&log.Split('\n').Count(x=>x.Contains(CA))==1,"um registro por periodo e carteira: "+log);var day=f.priceDays.Single();Check(day.Spells==1&&day.Causes.ContainsKey(PriceWatch.Name(BlindCause.Paused)),"resumo do dia");f.closing=true;
   }}finally{lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;net.Pools.Clear();PublicApi.ResetLimits();P1Clean();}
  }
  // Study 34 saw false stops after a change of pool. Here the position is tied to the pool of its entry.
  static void QuoteMove(FakeNet net){
   string dir=P0Folder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});try{using(var f=QOpen(dir)){
    f.exitSwitch.Checked=true;f.Hold(W);f.QuoteTick(DateTime.UtcNow);f.Pass();net.Pools.Add(new FakePool{CA=CA,Pair=PoolB,Price=.3,Liquidity=900000});for(int i=0;i<3;i++)f.Pass();Check(f.book.Positions.Count==1&&f.LastSale(W)==null&&f.MarkValue(f.book.Positions[0]).HasValue,"REFUTADO na BNB: um pool novo, maior e 70% mais barato nao vende a posicao");
    net.Pools.RemoveAt(0);for(int i=0;i<3;i++)f.Pass();Check(f.book.Positions.Count==1&&f.LastSale(W)==null,"o pool da entrada some: nenhuma venda pelo preco do outro");
    var now=DateTime.UtcNow;f.QuoteTick(now);foreach(var q in f.trackedQuotes.Values.ToArray())if(q.Pair==PoolA){q.Seen=now.AddMinutes(-3);}f.Pass();f.QuoteTick(now.AddSeconds(20));f.Pass();Check(f.LastSale(W)==null,"sem preco do pool da entrada a posicao espera");
    var w=f.priceWatch;w.Hear(new HeardQuote{T=new Token{Address=CA,Pair=PoolB,Dex=Dex,Seen=now.AddSeconds(69),Price=.3,Liquidity=900000},Flow="Monitor",Price=.3,Liquidity=900000});f.QuoteTick(now.AddSeconds(70));string log=QLog("pool_mudou");Check(log.Contains("sumiu da fonte")&&log.Contains(PoolB),"a mudanca de pool fica registrada: "+log);Check(f.book.Positions.Count==1,"e o registro nao vende");f.closing=true;
   }}finally{net.Pools.Clear();P1Clean();}
  }
  static void QuoteChain(FakeNet net){
   var pool=new RugPool();pool.Launch(500,RugPool.Who(1),1000);var asset=new AssetKey(CA,PoolA,Dex);
   try{
    P0Clean();SpareChain.Now=pool.Chain;pool.Chain.Head=1000;var a=PoolPriceReader.Read(asset,false);double want=pool.Paid/pool.Tokens;Check(a.Ok&&Math.Abs(a.Price.Value/want-1)<1e-9&&Math.Abs(a.Liquidity.Value/(2*pool.Paid)-1)<1e-9&&a.Block>0,"preco e liquidez pelas reservas: "+a.Price+" "+a.Why);
    var b=PoolPriceReader.Read(asset,true);Check(b.Ok&&b.Node!=a.Node,"o segundo operador e outro");Check(MarketPoint.Flaw(PoolPriceReader.Point(a,QPool()))==null&&PoolPriceReader.Point(a,QPool()).SourceAt==a.BlockAt,"ponto de mercado com a hora do bloco");
    pool.Tokens*=2;Check(Math.Abs(PoolPriceReader.Read(asset,false).Price.Value/want-.5)<1e-9,"a queda aparece na leitura seguinte");pool.Paid=0;var none=PoolPriceReader.Read(asset,false);Check(!none.Ok&&none.Why.Contains("zerada")&&MarketPoint.Flaw(PoolPriceReader.Point(none,QPool()))==null,"reserva zerada nao vira preco: "+none.Why);pool.Paid=50000;pool.Tokens/=2;
    pool.Chain.Lag=60;Check(PoolPriceReader.Read(asset,false).Why.Contains("atrasado"),"no atrasado nao diz o preco de agora");pool.Chain.Lag=0;pool.Chain.Fail=AskIssue.Limited;Check(PoolPriceReader.Read(asset,false).Issue==AskIssue.Limited,"limite da fonte vira falha");pool.Chain.Fail=AskIssue.None;PoolReader.Reset();var v3=new RugPool{V3=true};v3.Launch(500,RugPool.Who(1),1000);SpareChain.Now=v3.Chain;var c=PoolPriceReader.Read(asset,false);Check(c.Ok&&Math.Abs(c.Price.Value/want-1)<1e-6&&!c.Liquidity.HasValue,"pool concentrado: preco pela raiz, sem liquidez inventada: "+c.Price+" "+c.Why);
    // In the program: only with the switch and the access, one question at a time, and never to the sources of the engine.
    PoolReader.Reset();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA,Price=want});
    foreach(bool on in new[]{false,true}){var chain=new RugPool();chain.Launch(500,RugPool.Who(1),1000);SpareChain.Now=chain.Chain;var points=new List<MarketPoint>();MarketFeed.Listen("teste",p=>{lock(points)points.Add(p);});
     using(var f=QOpen(P0Folder(),on)){SpareChain.Now=chain.Chain;f.Hold(W);int hits;lock(net.Hits)hits=net.Hits.Values.Sum();var now=DateTime.UtcNow;for(int i=0;i<4;i++){f.QuoteTick(now.AddSeconds(i));if(f.chainTask!=null)f.chainTask.Wait(5000);}f.QuoteTick(now.AddSeconds(5));lock(net.Hits)Check(net.Hits.Values.Sum()==hits,"nenhum pedido as fontes do motor");
      Check(on?points.Count==1&&points[0].PriceUsd>0&&f.priceDays[0].ChainOk==1:points.Count==0&&chain.Chain.Requests==0,"uma leitura por minuto, so com a opcao ligada: "+on+" "+points.Count);
      if(on){chain.Chain.Off="acesso desligado";int asked=chain.Chain.Requests;f.QuoteTick(now.AddSeconds(200));Check(f.chainTask.Wait(5000)&&chain.Chain.Requests==asked,"sem o acesso experimental nada e perguntado");}f.closing=true;}
     PoolReader.Reset();MarketFeed.Silence("teste");}
   }finally{net.Pools.Clear();P1Clean();}
  }
  static void QuoteWebLimits(FakeNet net){
   double t=0;var w=new SpareWeb(()=>t,s=>true);string dex="https://api.dexscreener.com/tokens/v1/bsc/"+CA,gecko="https://api.geckoterminal.com/api/v2/networks/bsc/pools/"+PoolA;var chains=new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum};
   try{
    PublicApi.ResetLimits();PublicApi.ResetGecko();Func<string,string,WebAsk> ask=(c,u)=>new WebAsk{Study=StudiesP1.Solana,Chain=c,Url=u,Priority=StudyPriority.Emergency};
    // One place left, three networks: only one of them asks.
    int sent=chains.Count(c=>w.Refusal(ask(c,gecko))==null&&w.Ask(ask(c,gecko)).Issue!=AskIssue.Busy);Check(sent==1,"a soma das redes nao passa da sobra: "+sent);for(int i=0;i<58;i++)w.Heard(new object[]{"api.dexscreener.com","","","",0,0,false,false,"util"});sent=0;foreach(var c in chains)for(int i=0;i<5;i++)if(w.Refusal(ask(c,dex))==null){w.Ask(ask(c,dex));sent++;}Check(sent==2,"58 do agente deixam duas para todos: "+sent);
    t+=61;for(int i=0;i<5;i++)w.Heard(new object[]{"api.geckoterminal.com","","","",0,0,false,false,"util"});Check(chains.All(c=>w.Refusal(ask(c,gecko))!=null),"GeckoTerminal: o agente usou o limite documentado, ninguem mais pergunta");
    Check(SpareWeb.Wait("120",PriceStart)==120&&SpareWeb.Wait(PriceStart.AddSeconds(90).ToString("R"),PriceStart)==90&&SpareWeb.Wait(null,PriceStart)==null&&SpareWeb.Wait("depois",PriceStart)==null&&SpareWeb.Wait("-5",PriceStart)==null&&SpareWeb.Wait("999999",PriceStart)==86400,"Retry-After em segundos ou em data");
   }finally{PublicApi.ResetGecko();P1Clean();}
  }
  static void QuoteSameWallet(FakeNet net){
   string off=null;foreach(bool on in new[]{false,true})try{P1Clean();SpareChain.Now=on?(ISpareChain)new HostileChain():SpareChain.None;using(var f=Open(P0Folder())){Studies.Use(new Dictionary<string,bool>{{StudiesP1.Prices,on},{StudiesP1.OtherSources,on}});string got=P0Session(f,150);if(!on){off=got;Check(got.Split('|')[2].Split(';').Length>5&&f.priceWatch==null&&f.priceDays.Count==0,"desligado, nada e medido");}else{Check(got==off,"com a medicao ligada a carteira e a mesma");Check(f.priceWatch!=null&&f.priceDays.Count>0&&!Moments.Listeners.Concat<object>(LogTaps.Listeners).Any(x=>x is FanListener&&((FanListener)x).Out||x is Moments.Listener&&((Moments.Listener)x).Out),"e ela mediu sem falhar");}f.closing=true;}}finally{P1Clean();}
  }
  static void QuoteFiles(FakeNet net){
   string dir=P0Folder();try{
    using(var f=QOpen(dir)){f.Hold(W);var now=DateTime.UtcNow;f.QuoteTick(now);f.QuoteTick(now.AddSeconds(40));f.tokens[CA].Bars=QCandles(new Random(1),20,1,0).ToArray();f.tokens[CA].Bars[10].High=f.tokens[CA].Bars[10].Low*.1;f.tokens[CA].ChartSeen=now;f.tokens[CA].ChartPair=PoolA;f.QuoteTick(now.AddSeconds(41));f.QuoteTick(now.AddSeconds(42));Check(f.priceDays[0].Charts==1&&f.priceDays[0].Suspect==1,"cada grafico uma vez");
     var report=f.ChainReports().Single(x=>x.Title=="Preço das posições");Check(report.Text.Contains("Sem preço por")&&report.Text.Contains("formato impossível")&&!report.Text.Contains(CA),"relatorio");var pages=new List<StudyPage>();f.QuotePage(pages);Check(pages.Count==1,"tela");pages[0].Render();pages[0].Content.Dispose();
     string stage=NewFolder();f.ExportChainStudies(stage);var files=Directory.GetFiles(stage,"*.csv",SearchOption.AllDirectories).Where(x=>x.Contains("cotacoes")).ToArray();Check(files.Length==2&&files.All(x=>{string s=File.ReadAllText(x);return !s.Contains(CA)&&!s.Contains(PoolA)&&!s.Contains(dir);}),"exportacao so com resumos");Directory.Delete(stage,true);
     f.CloseChainStudies();f.closing=true;}
    string path=Path.Combine(dir,"estudos-cadeia","cotacoes","resumo.json");Check(File.Exists(path)&&!File.ReadAllText(path).Contains(CA),"resumo gravado sem endereco");P1Clean();using(var f=QOpen(dir)){Check(f.priceDays.Count==1&&f.priceDays[0].Charts==1&&f.priceDays[0].Blind>0,"o dia continua depois de reabrir");f.CloseChainStudies();f.closing=true;}
    File.WriteAllText(path,"{quebrado");P1Clean();using(var f=QOpen(dir)){Check(f.priceDays.All(d=>d.Charts==0)&&Directory.GetFiles(Path.GetDirectoryName(path),"*.ilegivel-*").Length==1,"arquivo danificado fica separado");f.closing=true;}
   }finally{P1Clean();}
  }

  static void QuoteSimulation(){
   const int n=40;Func<string,FeedPolicy,FeedResult[]> run=(name,p)=>QuoteLab.Many(QuoteLab.Cases.Concat(QuoteLab.Shared).Single(c=>c.Name==name),p,n);Func<FeedResult[],double> p95=x=>QuoteLab.Late(x,.95),blind=x=>x.Average(r=>r.Blind);
   foreach(var c in QuoteLab.Cases)foreach(var p in new[]{FeedPolicy.Atual,FeedPolicy.Filas,FeedPolicy.FilasCadeia}){var x=QuoteLab.Many(c,p,n);Check(x.All(r=>r.Cross.HasValue&&r.Sold.HasValue&&!r.False),"toda queda e vista, e nenhuma venda e falsa: "+c.Name+", "+p);}
   var calm=run("Sem falhas",FeedPolicy.Atual);Check(p95(calm)<60&&blind(calm)==0,"sem falhas: "+p95(calm));Check(p95(run("30% das consultas sem resposta",FeedPolicy.Atual))<120,"REFUTADO na BNB: a falha parcial nao chega perto de 539 s: "+p95(run("30% das consultas sem resposta",FeedPolicy.Atual)));
   Check(Math.Abs(p95(run("Conteúdo congelado por 120 s",FeedPolicy.Filas))-p95(run("Conteúdo congelado por 120 s",FeedPolicy.Atual)))<1,"fila nenhuma descobre um preco que a fonte repete");Check(p95(run("429 ao scanner por 300 s e 30% sem resposta",FeedPolicy.Filas))<60&&p95(run("429 ao scanner por 300 s e 30% sem resposta",FeedPolicy.Atual))>200,"falhas juntas");
   Check(p95(run("Uma rede, 30% sem resposta",FeedPolicy.FilaUnica))>300,"uma fila unica, com a posicao na vez dela, produz atrasos dessa ordem: "+p95(run("Uma rede, 30% sem resposta",FeedPolicy.FilaUnica)));
   var shared=run("429 ao scanner, espere 300 s",FeedPolicy.Atual);Check(p95(shared)>200&&blind(run("429 ao scanner, espere 300 s",FeedPolicy.Filas))==0,"a pausa que o scanner causa: "+p95(shared));
   Check(p95(run("429 a todos, espere 300 s",FeedPolicy.Filas))>200&&p95(run("429 a todos, espere 300 s",FeedPolicy.FilasCadeia))<20,"quando a fonte recusa todos, a fila nao resolve: so outra origem");Check(p95(run("Fonte e BNB Chain fora do ar por 120 s",FeedPolicy.FilasCadeia))>90,"sem nenhuma origem nao ha preco");
   Check(run("Sem falhas",FeedPolicy.FilasCadeia).Sum(r=>r.Chain)==0,"com a fonte bem, a cadeia nao e consultada");
  }
 }
}
