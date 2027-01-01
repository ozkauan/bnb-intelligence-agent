using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Why a quote is kept in the file but is not used as a price.
 public static class NetQuality {
  public const string Frozen="cotação parada",Jump="salto ainda não confirmado",Decimals="possível erro de casas decimais";public const int FrozenSeconds=330;
  // Close to 10, 100, 1000…: the mark of a number written with other decimals.
  public static bool PowerOfTen(double ratio,int least){if(!(ratio>0))return false;double x=Math.Abs(Math.Log10(ratio));return x>least-.02&&Math.Abs(x-Math.Round(x))<.01;}
  // In a pool of constant product the declared price is the division of the declared balances. In the others it is not, and nothing is concluded.
  public static bool Constant(NetQuote q){return q.Key.Dex=="pumpswap"||q.Labels.Contains("v2");}
  static readonly string[] Formats={"v2","v3","v4","clmm","dlmm","cpmm","dyn"};public static string Format(NetQuote q){return q.Key.Dex=="pumpswap"?"cpmm":q.Labels.FirstOrDefault(x=>Formats.Contains(x));}
  // PumpSwap adds a virtual reserve to what it pays with, and no source declares it. So there the price is above the division of the balances, and in a small pool the distance passes near ten by itself: good
  // quotes were refused like this for hours. Only a price far below the balances, which that reserve never makes, still says something about the decimals.
  public static bool WrongUnits(NetQuote q){if(q.Key.Dex=="pumpswap"&&q.LiqQuote/q.LiqBase<q.PriceNative)return false;return Constant(q)&&q.LiqBase>0&&q.LiqQuote>0&&q.PriceNative>0&&PowerOfTen(q.LiqQuote.Value/q.LiqBase.Value/q.PriceNative.Value,1);}
 }
 // The price after the first usable quote. Miss = why there is none, and then there is no number. Raw price, without any cost.
 public sealed class NetOutcome {public int Minutes;public double? Return,Liquidity;public DateTime At;public string Miss;}
 // One market that is being observed. The fields are simple because this is also the file.
 public sealed class NetMarket {
  public string Address,Pair,Dex,Symbol,Name,QuoteToken,From,LastMiss,Closed,Content;public DateTime Discovered,PairCreated,FirstQuote,LastGood,LastSeen,ContentSince,ClosedAt;
  public double? BasePrice,BaseLiquidity,Price,PriceNative,Liquidity,Suspect;public int Slots,Good,Flagged,Absent,FactTries,EventReads,Same,SuspectReads;public int? Decimals,QuoteDecimals;public double MaxGap;public bool BiggerTold;
  public List<NetOutcome> Outcomes=new List<NetOutcome>();
  public bool CanFreeze;[ScriptIgnore] public List<StudyReading> Facts=new List<StudyReading>(); // the readings are in ativos.csv; here only while the program is open
  [ScriptIgnore] public double Due=double.NegativeInfinity,FactDue=double.NegativeInfinity,Waiting=double.NaN;
  internal AssetKey Key(string chain){return new AssetKey(Address,Pair,Dex,chain);}
 }
 public sealed class NetEvent {public DateTime At;public string What,Asset,Text;}
 public sealed class NetState {public int V;public string Chain,Cohort;public DateTime Saved,Since;public List<NetMarket> Markets=new List<NetMarket>();public List<string> Past=new List<string>();public Dictionary<string,int> Counts=new Dictionary<string,int>();public Dictionary<string,int> Misses=new Dictionary<string,int>();public string Day;public int Today;}
 // What the window, the report and the diagnostic show of one network. Null = not known.
 public sealed class NetSummary {
  public string Chain,Name,Cohort,State,LastFault;public int Open,Closed,Fresh,Slots,Good,Flagged,Decimals,Homonyms,NoPlace,NoMarket,Moved,Today;public long Bytes;public double? Coverage,DiscoveryP50,DiscoveryP95,FirstQuoteP50,GapP50,GapP95,GapMax,LatencyP50,LatencyP95,LatencyP99,BlockAge,CoinUsd,SideUsd,DepositUsd,RoundTrip5;public string CostText,CostLimits,CostWhy;public DateTime LastGood;public Dictionary<string,int> Misses=new Dictionary<string,int>(),Counts=new Dictionary<string,int>();
  public Dictionary<int,int[]> Horizons=new Dictionary<int,int[]>(); // minutes: measured, missing
 }

 // Observes one network. It opens no order, has no filter of purchase and gives no opinion: it follows, for 24 hours, every asset that it has room for, in the order in
 // which they appear, so that the sample does not choose who looks good. Step waits for the internet and runs outside the window; everything else is quick.
 public sealed class NetObserver {
  public const string Rules="O2";public const int Schema=1,Most=120,PerFind=10,Batch=30,YoungMinutes=60,YoungSeconds=60,OldSeconds=300,DiscoverSeconds=120,ClockSeconds=120,CostSeconds=300,SaveSeconds=300,KeepMinutes=1440,FactTries=3,Known=4000,ExactPerStep=2,AbsentReads=3;
  public const double Early=.25;public const long Quota=62914560;public static readonly int[] Horizons={5,15,30,60,240,1440},EventMinutes={30,240};
  public readonly NetAdapter Adapter;public readonly ChainInfo Chain;public readonly string Cohort;readonly string folder;readonly Func<DateTime> utc;readonly Func<double> mono;readonly object gate=new object();
  NetState state;readonly HashSet<string> past=new HashSet<string>(StringComparer.Ordinal);readonly Queue<string> pastOrder=new Queue<string>();readonly HashSet<string> noPlace=new HashSet<string>(StringComparer.Ordinal),noMarket=new HashSet<string>(StringComparer.Ordinal),moved=new HashSet<string>(StringComparer.Ordinal);
  readonly Queue<float> gaps=new Queue<float>(),delays=new Queue<float>(),firsts=new Queue<float>();readonly List<KeyValuePair<string,string>> lines=new List<KeyValuePair<string,string>>();readonly Queue<NetEvent> events=new Queue<NetEvent>();readonly List<MarketPoint> points=new List<MarketPoint>();NetworkCost toPublish;
  bool settled;double nextFind=double.NegativeInfinity,nextClock=double.NegativeInfinity,nextCost=double.NegativeInfinity,nextSave=double.NegativeInfinity,lastMono=double.NaN;DateTime lastUtc,sessionAt;int turn;long bytes;bool closed,loaded;public string Fault{get;private set;}
  NetTime clock;NetCost cost;double? coin;DateTime coinAt;string lastFault;
  static readonly System.Diagnostics.Stopwatch since=System.Diagnostics.Stopwatch.StartNew();
  // The rules of the observation are part of the name, so changing one of them never mixes two samples. It has nothing to do with the cohort of the engine.
  public static string CohortOf(string chain){return chain+"-"+Rules+"-"+History.Hash(string.Join("|",new object[]{chain,Rules,Most,PerFind,YoungMinutes,YoungSeconds,OldSeconds,DiscoverSeconds,KeepMinutes,string.Join(",",Horizons),NetQuality.FrozenSeconds}),8);}
  public NetObserver(NetAdapter adapter,string folder,Func<DateTime> utc=null,Func<double> mono=null){Adapter=adapter;Chain=adapter.Chain;Cohort=CohortOf(Chain.Id);this.folder=folder;this.utc=utc??(()=>DateTime.UtcNow);this.mono=mono??(()=>since.Elapsed.TotalSeconds);state=Fresh();}
  NetState Fresh(){return new NetState{V=Schema,Chain=Chain.Id,Cohort=Cohort,Since=utc()};}
  public NetMarket[] Markets{get{lock(gate)return state.Markets.ToArray();}}public NetEvent[] Events{get{lock(gate)return events.ToArray();}}
  void Count(string what,int n=1){int x;state.Counts.TryGetValue(what,out x);state.Counts[what]=x+n;}

  // ---- Files, all of this network and in its own folder
  const string QuoteHead="rede,coorte,regras,origem,ativo,mercado,dex,simbolo,recebida_utc,preco_usd,preco_moeda,liquidez_usd,saldo_ativo,saldo_moeda,volume_5m_usd,compras_5m,vendas_5m,idade_cache_s,ressalva";
  const string OutcomeHead="rede,coorte,regras,ativo,mercado,dex,simbolo,descoberto_utc,par_criado_utc,base_utc,preco_base_usd,liquidez_base_usd,minutos,medido_utc,retorno_bruto_pct,liquidez_usd,motivo_ausencia,casas_decimais";
  const string EventHead="rede,coorte,regras,hora_utc,evento,ativo,detalhe",FactHead="rede,coorte,regras,ativo,mercado,dex,indicador,estado,valor,texto,fonte,bloco,bloco_utc,conhecido_utc,operadores,limitacao,motivo_ausencia";
  void Line(string file,string head,params object[] v){if(lines.Count<20000)lines.Add(new KeyValuePair<string,string>(file+"\n"+head,Chain.Id+","+Cohort+","+Rules+","+string.Join(",",v.Select(DiagnosticsLog.Cell))));}
  static object T(DateTime t){return t==DateTime.MinValue?null:(object)t;}
  void Note(string what,string asset,string text){var now=utc();events.Enqueue(new NetEvent{At=now,What=what,Asset=asset,Text=text});while(events.Count>200)events.Dequeue();Line("eventos.csv",EventHead,now,what,asset,text);}
  void Quoted(NetQuote q){Line("cotacoes-"+q.Received.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".csv",QuoteHead,q.Origin,q.Key.Address,q.Key.Pair,q.Key.Dex,q.Symbol,q.Received,q.Price,q.PriceNative,q.Liquidity,q.LiqBase,q.LiqQuote,q.Volume5,q.Buys5,q.Sells5,q.CacheAge,q.Flag);}
  // What was read goes to the other studies outside the lock, in the thread of this network. A quote with a doubt goes without a price, with the reason.
  void Point(NetMarket m,NetQuote q,string why){
   if(points.Count>=500)return;var p=new MarketPoint{Asset=m.Key(Chain.Id),Source="DEX Screener",Symbol=m.Symbol,QuoteAsset=m.QuoteToken,Why=why,KnownAt=q==null?utc():q.Received,BaseDecimals=m.Decimals,QuoteDecimals=m.QuoteDecimals};if(m.PairCreated!=DateTime.MinValue)p.CreatedAt=m.PairCreated;
   if(q!=null){p.Amm=NetQuality.Format(q);p.LiquidityUsd=q.Liquidity;p.Volume5mUsd=q.Volume5;p.BaseReserve=q.LiqBase;p.QuoteReserve=q.LiqQuote;if(why==null)p.PriceUsd=q.Price;}points.Add(p);
  }
  void Tell(){MarketPoint[] all;NetworkCost c;lock(gate){all=points.ToArray();points.Clear();c=toPublish;toPublish=null;}foreach(var p in all)MarketFeed.Publish(p);if(c!=null)MarketFeed.Cost(c);}
  // What could not be written stays for the next time. A full disk never stops the observation, and it is told.
  void Flush(){
   KeyValuePair<string,string>[] all;lock(gate){if(lines.Count==0)return;all=lines.ToArray();lines.Clear();}
   try{Directory.CreateDirectory(folder);foreach(var g in all.GroupBy(x=>x.Key).ToArray()){int cut=g.Key.IndexOf('\n');string path=Path.Combine(folder,g.Key.Substring(0,cut));using(var f=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read)){string text=(f.Length==0?"\uFEFF"+g.Key.Substring(cut+1)+"\r\n":"")+string.Join("\r\n",g.Select(x=>x.Value))+"\r\n";var b=new UTF8Encoding(false).GetBytes(text);f.Write(b,0,b.Length);}string written=g.Key;all=all.Where(x=>x.Key!=written).ToArray();}Fault=null;Trim();}
   catch(Exception e){Fault="gravação falhou: "+e.GetType().Name;lock(gate){lines.InsertRange(0,all);if(lines.Count>20000)lines.RemoveRange(0,lines.Count-20000);}}
  }
  // Over the limit, the oldest day of quotes leaves. The results, the events and the state never do.
  void Trim(){
   var all=new DirectoryInfo(folder).GetFiles();long sum=all.Sum(f=>f.Length);foreach(var f in all.Where(f=>f.Name.StartsWith("cotacoes-",StringComparison.Ordinal)).OrderBy(f=>f.Name,StringComparer.Ordinal).ToArray()){if(sum<=Quota)break;if(f.Name=="cotacoes-"+utc().ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".csv")break;sum-=f.Length;f.Delete();lock(gate)Note("limite de espaço","",f.Name+" saiu");}bytes=sum;
  }
  string StatePath{get{return Path.Combine(folder,"mercados.json");}}
  static JavaScriptSerializer Js(){return new JavaScriptSerializer{MaxJsonLength=33554432,RecursionLimit=50};}
  public void Save(){
   string text;lock(gate){if(!loaded||Fault=="estado ilegível")return;state.Saved=utc();state.Past=pastOrder.ToList();{state.Day=Adapter.Access.Day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);state.Today=Adapter.Access.Today;}text=Js().Serialize(state);}
   try{Directory.CreateDirectory(folder);string tmp=StatePath+".tmp";using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){var b=new UTF8Encoding(false).GetBytes(text);f.Write(b,0,b.Length);f.Flush(true);}if(File.Exists(StatePath))File.Replace(tmp,StatePath,StatePath+".bak");else File.Move(tmp,StatePath);}catch(Exception e){Fault="gravação falhou: "+e.GetType().Name;}
  }
  static NetState Read(string path){if(!File.Exists(path))return null;var s=Js().Deserialize<NetState>(File.ReadAllText(path));if(s==null||s.V<1||string.IsNullOrEmpty(s.Cohort)||s.Markets==null||s.Past==null||s.Counts==null||s.Misses==null||s.V>Schema)throw new FormatException();return s;}
  // A state of other rules or of another network is set aside, never mixed. One that cannot be read is kept as it is, and nothing is written over it.
  void Load(){
   loaded=true;NetState s=null;bool damaged=false;foreach(var path in new[]{StatePath,StatePath+".bak"})if(s==null)try{s=Read(path);}catch(Exception){damaged=true;}
   var now=utc();sessionAt=now;
   if(s==null){if(damaged)try{File.Move(StatePath,StatePath+".ilegivel-"+now.Ticks);damaged=false;}catch(Exception){Fault="estado ilegível";}if(damaged)return;Note("início","","observação nova");return;}
   if(s.Cohort!=Cohort||s.Chain!=Chain.Id){try{File.Copy(StatePath,StatePath+"."+History.Hash(s.Cohort??"?",8)+".anterior",true);}catch(Exception){}Note("coorte nova","","a anterior era "+s.Cohort);return;}
   s.Markets.RemoveAll(m=>{try{return m==null||m.Key(Chain.Id)==null;}catch(ArgumentException){return true;}});state=s;foreach(var id in s.Past)Remember(id);foreach(var m in s.Markets){m.Outcomes=m.Outcomes??new List<NetOutcome>();m.LastMiss="programa fechado";}
   DateTime day;if(DateTime.TryParseExact(s.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out day)&&day<=now&&s.Today>=0){Adapter.Access.Day=day;Adapter.Access.Today=s.Today;}
   Note("reabertura","",(now-s.Saved).TotalMinutes>=0?"parado por "+(now-s.Saved).TotalMinutes.ToString("0.#",CultureInfo.InvariantCulture)+" min":"o relógio voltou enquanto estava fechado");
  }
  void Remember(string id){if(!past.Add(id))return;pastOrder.Enqueue(id);while(pastOrder.Count>Known)past.Remove(pastOrder.Dequeue());}

  // ---- One turn. Returns false when it is over.
  public bool Step(){
   lock(gate){if(closed)return false;if(!loaded)Load();if(Fault=="estado ilegível")return false;Drift();}
   try{Find();Prices();Look();Pulse();lock(gate)if(!closed)Settle();}finally{Tell();Flush();}
   // A result that was written is remembered at once, or the program would write it again after a power cut. The rest waits five minutes.
   bool save;lock(gate){save=!closed&&(settled||mono()>=nextSave);settled=false;if(save)nextSave=mono()+SaveSeconds;}if(save)Save();return !closed;
  }
  // The clock of the computer was moved while the program was open: the counter knows how much, and the times already kept are corrected, so no horizon is invented.
  void Drift(){
   var now=utc();double m=mono();if(!double.IsNaN(lastMono)){double jump=(now-lastUtc).TotalSeconds-(m-lastMono);
    if(Math.Abs(jump)>30){var by=TimeSpan.FromSeconds(jump);Func<DateTime,DateTime> move=t=>t==DateTime.MinValue?t:t+by;foreach(var x in state.Markets){x.Discovered=move(x.Discovered);x.FirstQuote=move(x.FirstQuote);x.LastGood=move(x.LastGood);x.LastSeen=move(x.LastSeen);x.ContentSince=move(x.ContentSince);}Note("relógio mudou","",jump.ToString("0",CultureInfo.InvariantCulture)+" s, horários corrigidos");}}
   lastUtc=now;lastMono=m;
  }
  void Fail(NetResult r,string what){lock(gate){if(r.Waits)return;lastFault=what+": "+NetResult.Name(r.Fault)+(string.IsNullOrEmpty(r.Why)?"":" ("+r.Why+")");}}

  void Find(){
   lock(gate){if(mono()<nextFind)return;nextFind=mono()+DiscoverSeconds;}
   var found=Adapter.Discover(turn++);if(!found.Ok){Fail(found,"descoberta");lock(gate){if(found.Waits)nextFind=mono()+20;else Count("descobertas_falhas");}return;}string[] fresh;
   lock(gate){Count("descobertas_ok");if(found.Bad>0)Count("enderecos_invalidos",found.Bad);var open=new HashSet<string>(state.Markets.Select(m=>m.Address),StringComparer.Ordinal);var all=found.Tokens.Where(t=>!open.Contains(t)&&!past.Contains(t)).ToArray();int room=Math.Min(PerFind,Most-open.Count);
    foreach(var t in all.Skip(Math.Max(0,room)))if(room<PerFind&&noPlace.Count<Known)noPlace.Add(t);fresh=all.Take(Math.Max(0,room)).ToArray();}
   if(fresh.Length==0)return;var r=Adapter.Quotes(fresh);if(!r.Ok){Fail(r,"primeira cotação");lock(gate)nextFind=mono()+30;return;}
   lock(gate){if(closed)return;foreach(var t in fresh){var best=Best(r.Rows,t,null);if(best==null){if(noMarket.Add(t)&&noMarket.Count>Known)noMarket.Clear();continue;}noMarket.Remove(t);noPlace.Remove(t);Open(best,null);}}
  }
  static NetQuote Best(IEnumerable<NetQuote> rows,string token,AssetKey not){return rows.Where(q=>q.Key.Address==token&&!q.Key.Equals(not)&&ObservationResearch.Positive(q.Price)&&ObservationResearch.Positive(q.Liquidity)).OrderByDescending(q=>q.Liquidity).ThenBy(q=>q.Key.ToString(),StringComparer.Ordinal).FirstOrDefault();}
  void Open(NetQuote q,NetMarket from){
   var now=utc();var m=new NetMarket{Address=q.Key.Address,Pair=q.Key.Pair,Dex=q.Key.Dex,Symbol=q.Symbol,Name=q.Name,QuoteToken=q.QuoteToken,Discovered=now,Due=mono()+YoungSeconds,PairCreated=q.PairCreated??DateTime.MinValue,From=from==null?null:from.Pair};
   m.Same=state.Markets.Where(x=>x.Address!=m.Address&&SameName(x.Symbol,m.Symbol)).Select(x=>x.Address).Distinct().Count();state.Markets.Add(m);Count("mercados_abertos");
   // The hour of creation comes from outside, so it is compared with the clock of the network.
   if(q.PairCreated.HasValue){double minutes=(now+WorldClock.Shift-q.PairCreated.Value).TotalMinutes;if(minutes>=0)Push(delays,minutes,1000);}
   Note(from==null?"descoberta":"mercado novo do mesmo ativo",q.Key.ToString(),(m.Same>0?m.Same+" com o mesmo símbolo nesta rede. ":"")+(from==null?"":"antes em "+from.Pair));Take(m,q);
  }
  internal static bool SameName(string a,string b){return !string.IsNullOrWhiteSpace(a)&&b!=null&&string.Equals(a.Trim(),b.Trim(),StringComparison.OrdinalIgnoreCase);}
  static void Push(Queue<float> q,double v,int most){q.Enqueue((float)v);while(q.Count>most)q.Dequeue();}
  static double Every(NetMarket m,DateTime now){return (now-m.Discovered).TotalMinutes<YoungMinutes?YoungSeconds:OldSeconds;}

  // One question carries up to 30 assets, so the ones that are almost due go together with the ones that are.
  void Prices(){
   NetMarket[] due;var now=utc();lock(gate){double t=mono();var open=state.Markets.Where(m=>m.Closed==null).ToArray();if(!open.Any(m=>m.Due<=t))return;
    var tokens=open.Where(m=>m.Due<=t+Every(m,now)*Early).OrderBy(m=>m.Due).Select(m=>m.Address).Distinct().Take(Batch).ToArray();due=open.Where(m=>tokens.Contains(m.Address)&&m.Due<=t+Every(m,now)*Early).ToArray();}
   var r=Adapter.Quotes(due.Select(m=>m.Address).Distinct().ToArray());
   if(!r.Ok){Fail(r,"cotação");lock(gate)foreach(var m in due){
     // Waiting for the own budget loses nothing until the next quote would be due. After that, the hole is counted with its reason, like the ones of a failure.
     double t=mono(),every=Every(m,now);if(r.Waits){if(double.IsNaN(m.Waiting))m.Waiting=t;m.Due=t+10;m.LastMiss=NetResult.Name(r.Fault);if(t-m.Waiting>=every){m.Waiting=t;Miss(m,NetResult.Name(r.Fault));}continue;}m.Waiting=double.NaN;m.Due=t+Math.Min(YoungSeconds,every);Miss(m,NetResult.Name(r.Fault));}return;}
   int exact=0;foreach(var m in due){
    var key=m.Key(Chain.Id);var row=r.Rows.FirstOrDefault(q=>q.Key.Equals(key));var other=Best(r.Rows,m.Address,key);NetQuotes own=null;
    if(row==null&&m.Pair!=""&&exact++<ExactPerStep){own=Adapter.Exact(key);if(own.Ok)row=own.Rows.FirstOrDefault(q=>q.Key.Equals(key));else Fail(own,"cotação do mercado exato");}
    lock(gate){if(closed)return;m.Waiting=double.NaN;m.Due=mono()+Every(m,utc());if(row!=null){m.Absent=0;Take(m,row);if(other!=null&&!m.BiggerTold&&row.Liquidity>=0&&other.Liquidity>5*Math.Max(1000,row.Liquidity.Value)){m.BiggerTold=true;Note("liquidez maior em outro mercado",key.ToString(),"em "+other.Key.Pair);}continue;}
     Miss(m,own!=null&&!own.Ok?NetResult.Name(own.Fault):"mercado ausente na resposta");if(own==null||!own.Ok)continue;
     // The price of another pool never continues the series of this one: the asset is the same, the market is not.
     if(++m.Absent>=AbsentReads&&other!=null){moved.Add(m.Address);Count("mudancas_de_mercado");Close(m,"mercado saiu da fonte");Note("mercado mudou",key.ToString(),"agora em "+other.Key.Pair+" ("+other.Key.Dex+")");if(state.Markets.All(x=>!x.Key(Chain.Id).Equals(other.Key)))Open(other,m);}}
   }
  }
  void Miss(NetMarket m,string why){Point(m,null,why);m.Slots++;m.LastMiss=why;int n;state.Misses.TryGetValue(why,out n);state.Misses[why]=n+1;}
  // A quote of this exact market arrived.
  void Take(NetMarket m,NetQuote q){
   if(q.Received<=m.LastSeen&&m.LastSeen!=DateTime.MinValue){Miss(m,"resposta fora de ordem");return;}
   m.Slots++;m.LastSeen=q.Received;string content=q.Content;if(content!=m.Content){m.Content=content;m.ContentSince=q.Received;}
   if(q.Flag==null)q.Flag=Judge(m,q);Quoted(q);if(!q.Usable){m.Flagged+=q.Flag==null?0:1;string why=q.Flag??(ObservationResearch.Positive(q.Price)?q.Liquidity==0?"liquidez zero":"liquidez não informada":"preço não informado");m.LastMiss=why;Point(m,q,why);int n;state.Misses.TryGetValue(why,out n);state.Misses[why]=n+1;return;}
   m.Good++;if(m.LastGood!=DateTime.MinValue){double gap=(q.Received-m.LastGood).TotalSeconds;Push(gaps,gap,2000);m.MaxGap=Math.Max(m.MaxGap,gap);if(q.Liquidity<=.1*m.Liquidity)Note("liquidez caiu 90% ou mais",q.Key.ToString(),"declarado por uma só fonte");}
   if(m.FirstQuote==DateTime.MinValue){m.FirstQuote=q.Received;m.BasePrice=q.Price;m.BaseLiquidity=q.Liquidity;if(m.PairCreated!=DateTime.MinValue){double x=(q.Received+WorldClock.Shift-m.PairCreated).TotalMinutes;if(x>=0)Push(firsts,x,1000);}}
   m.LastGood=q.Received;m.Price=q.Price;m.PriceNative=q.PriceNative;m.Liquidity=q.Liquidity;m.Symbol=q.Symbol;m.QuoteToken=q.QuoteToken;m.Suspect=null;m.SuspectReads=0;Point(m,q,null);
   if(q.QuoteToken!=null&&Chains.Address(Chain.Id,q.QuoteToken)==Chain.Wrapped&&q.PriceNative>0&&q.Liquidity>=10000){double c=q.Price.Value/q.PriceNative.Value;coin=coin.HasValue&&utc()-coinAt<TimeSpan.FromMinutes(10)?coin+(c-coin)*.2:c;coinAt=utc();}
   foreach(int h in Horizons)if(m.Outcomes.All(o=>o.Minutes!=h)){double late=(q.Received-m.FirstQuote).TotalMinutes-h;if(late>=0&&late<=Late(h))Done(m,new NetOutcome{Minutes=h,At=q.Received,Return=(q.Price/m.BasePrice-1)*100,Liquidity=q.Liquidity});}
  }
  internal static string Judge(NetMarket m,NetQuote q){
   if((q.Received-m.ContentSince).TotalSeconds>NetQuality.FrozenSeconds&&(q.Volume5>0||q.Buys5+q.Sells5>0))return NetQuality.Frozen;if(NetQuality.WrongUnits(q))return NetQuality.Decimals;
   if(!ObservationResearch.Positive(q.Price)||!m.Price.HasValue)return null;double x=q.Price.Value/m.Price.Value;if(x<10&&x>.1)return null;if(x<=.1&&q.Liquidity<=.5*m.Liquidity)return null; // price and liquidity fell together: one explains the other
   bool units=NetQuality.PowerOfTen(x,2);bool again=m.Suspect.HasValue&&q.Price<2*m.Suspect&&q.Price>m.Suspect/2&&m.ContentSince==q.Received;m.SuspectReads=again?m.SuspectReads+1:m.Suspect.HasValue&&q.Price<2*m.Suspect&&q.Price>m.Suspect/2?m.SuspectReads:0;m.Suspect=q.Price;
   return m.SuspectReads>=(units?3:1)?null:units?NetQuality.Decimals:NetQuality.Jump;
  }
  public static double Late(int minutes){return Math.Min(10,Math.Max(2,.1*minutes));}
  void Done(NetMarket m,NetOutcome o){m.Outcomes.Add(o);settled=true;Line("desfechos.csv",OutcomeHead,m.Address,m.Pair,m.Dex,m.Symbol,T(m.Discovered),T(m.PairCreated),T(m.FirstQuote),m.BasePrice,m.BaseLiquidity,o.Minutes,T(o.At),o.Return,o.Liquidity,o.Miss,m.Decimals);}
  void Close(NetMarket m,string why){m.Closed=why;m.ClosedAt=utc();Remember(m.Address);foreach(int h in Horizons)if(m.Outcomes.All(o=>o.Minutes!=h))Done(m,new NetOutcome{Minutes=h,Miss=m.FirstQuote==DateTime.MinValue?"sem primeira cotação válida":why});}
  void Settle(){
   var now=utc();foreach(var m in state.Markets.Where(m=>m.Closed==null).ToArray()){
    if(m.FirstQuote!=DateTime.MinValue)foreach(int h in Horizons)if(m.Outcomes.All(o=>o.Minutes!=h)&&(now-m.FirstQuote).TotalMinutes>h+Late(h))Done(m,new NetOutcome{Minutes=h,Miss=m.LastMiss??"sem cotação na janela"});
    if((now-m.Discovered).TotalMinutes>KeepMinutes+30)Close(m,"período concluído");else if(m.Discovered>now.AddMinutes(5))Close(m,"o relógio voltou");
   }
   // What ended leaves the memory after an hour. Its lines are in the files.
   state.Markets.RemoveAll(m=>m.Closed!=null&&(now-m.ClosedAt).TotalMinutes>60);
  }
  void Write(AssetKey k,IEnumerable<StudyReading> all){foreach(var i in all)Line("ativos.csv",FactHead,k.Address,k.Pair,k.Dex,i.Key,i.StateName,i.Value,i.Text,i.Source,i.Block,i.BlockAt,i.KnownAt,i.Operators,i.Limits,i.Why);}
  static void Put(NetMarket m,List<StudyReading> rows){foreach(var i in rows){string flaw=StudyReading.Flaw(i);if(flaw!=null)throw new InvalidOperationException(i.Key+": "+flaw);m.Facts.RemoveAll(x=>x.Key==i.Key);m.Facts.Add(i);if(i.Key=="poder_de_congelar")m.CanFreeze=i.Has&&i.Text!=null&&i.Text!="ninguém";}}
  // What the chain says about the asset, once, and its events at two ages. One market in each turn.
  void Look(){
   NetMarket m;NetQuote q;lock(gate){double t=mono();m=state.Markets.Where(x=>x.Closed==null&&x.Decimals==null&&x.FactTries<FactTries&&x.FactDue<=t).OrderBy(x=>x.Discovered).FirstOrDefault();q=m==null?null:new NetQuote{Key=m.Key(Chain.Id),QuoteToken=m.QuoteToken,PriceNative=m.PriceNative};}
   if(m!=null){
    var f=Adapter.Facts(q.Key,q);lock(gate){if(closed)return;m.FactDue=mono()+(f.Waits?20:300);if(!f.Ok){Fail(f,"dados do ativo");if(!f.Waits)m.FactTries++;return;}
     m.FactTries++;m.Decimals=f.Decimals;m.QuoteDecimals=f.QuoteDecimals;Put(m,f.Rows);Write(q.Key,f.Rows);var x=f.Rows.FirstOrDefault(i=>i.Key=="reserva_cadeia_x"&&i.Has);if(x!=null&&NetQuality.PowerOfTen(x.Value.Value,1)){Count("unidades_divergentes");Note("casas decimais divergentes",q.Key.ToString(),"a cadeia e a fonte diferem por uma potência de dez");}else if(x!=null&&(x.Value>1.5||x.Value<.67)){Count("precos_divergentes");Note("preço diverge da cadeia",q.Key.ToString(),"razão "+x.Value.Value.ToString("0.###",CultureInfo.InvariantCulture));}}
    return;
   }
   var now=utc();lock(gate){double t=mono();m=state.Markets.FirstOrDefault(x=>x.Closed==null&&x.EventReads<EventMinutes.Length&&x.FactDue<=t&&(now-x.Discovered).TotalMinutes>=EventMinutes[x.EventReads]);}if(m==null)return;var key=m.Key(Chain.Id);
   var e=Adapter.Events(key);lock(gate){if(closed)return;m.FactDue=mono()+(e.Waits?20:120);if(e.Waits)return;m.EventReads++;if(!e.Ok){Fail(e,"eventos");return;}Put(m,e.Rows);Write(key,e.Rows);}
  }
  void Pulse(){
   double t=mono();if(t>=nextClock){nextClock=t+ClockSeconds;var c=Adapter.Clock();if(!c.Ok)Fail(c,"relógio da rede");lock(gate)if(!c.Waits||clock==null)clock=c;return;}
   if(t>=nextCost){double? usd;lock(gate)usd=coin.HasValue&&utc()-coinAt<TimeSpan.FromMinutes(10)?coin:null;nextCost=t+(usd.HasValue?CostSeconds:60);var c=Adapter.Cost(usd);if(!c.Ok)Fail(c,"custo");lock(gate){if(!c.Waits||cost==null)cost=c;string why=c.Why??(c.Ok?"sem valor":NetResult.Name(c.Fault));toPublish=new NetworkCost{Chain=Chain.Id,Source=c.Source,Why=c.SideUsd.HasValue?null:why,SwapUsd=c.SideUsd,NativeUsd=usd,KnownAt=utc()};if(c.Ok)Line("custos.csv","rede,coorte,regras,hora_utc,moeda_usd,custo_por_lado_usd,deposito_usd,detalhe,limitacao",c.Received,c.CoinUsd,c.SideUsd,c.DepositUsd,c.Text,c.Limits);}}
  }
  // The window closes: what is on its way is thrown away, and what is known is saved. It does not wait for the network.
  public void Stop(){lock(gate){if(closed)return;if(loaded&&Fault!="estado ilegível")Note("fechamento","","");closed=true;}Adapter.Access.Stopped="o programa está fechando";Flush();Save();}
  // Turned off by the person: the holes that follow have a reason.
  public void Pause(){lock(gate){if(!loaded)return;foreach(var m in state.Markets)m.LastMiss="observação desligada";Note("desligada","","pela pessoa");}Flush();Save();}

  public NetSummary Summary(bool on){
   lock(gate){
    var now=utc();var open=state.Markets.Where(m=>m.Closed==null).ToArray();var s=new NetSummary{Chain=Chain.Id,Name=Chain.Name,Cohort=Cohort,Open=open.Length,Closed=Total("mercados_abertos")-open.Length,Slots=state.Markets.Sum(m=>m.Slots),Good=state.Markets.Sum(m=>m.Good),Flagged=state.Markets.Sum(m=>m.Flagged),Decimals=open.Count(m=>m.Decimals.HasValue),Homonyms=open.Count(m=>open.Any(x=>x.Address!=m.Address&&SameName(x.Symbol,m.Symbol))),NoPlace=noPlace.Count,NoMarket=noMarket.Count,Moved=Total("mudancas_de_mercado"),Bytes=bytes,LastFault=lastFault,Misses=new Dictionary<string,int>(state.Misses),Counts=new Dictionary<string,int>(state.Counts)};
    s.Fresh=open.Count(m=>m.LastGood!=DateTime.MinValue&&(now-m.LastGood).TotalSeconds<=2*Every(m,now)+30);s.LastGood=open.Select(m=>m.LastGood).DefaultIfEmpty(DateTime.MinValue).Max();if(s.Slots>0)s.Coverage=100.0*s.Good/s.Slots;
    s.DiscoveryP50=SourceHealth.Percentile(delays,.5);s.DiscoveryP95=SourceHealth.Percentile(delays,.95);s.FirstQuoteP50=SourceHealth.Percentile(firsts,.5);s.GapP50=SourceHealth.Percentile(gaps,.5);s.GapP95=SourceHealth.Percentile(gaps,.95);s.GapMax=gaps.Count==0?(double?)null:gaps.Max();
    foreach(int h in Horizons)s.Horizons[h]=new[]{state.Markets.Count(m=>m.Outcomes.Any(o=>o.Minutes==h&&o.Miss==null)),state.Markets.Count(m=>m.Outcomes.Any(o=>o.Minutes==h&&o.Miss!=null))};
    {s.Today=Adapter.Access.Today;var ms=Adapter.Access.View(all=>all.SelectMany(x=>x.Latency).ToArray());s.LatencyP50=SourceHealth.Percentile(ms,.5);s.LatencyP95=SourceHealth.Percentile(ms,.95);s.LatencyP99=SourceHealth.Percentile(ms,.99);}
    if(clock!=null&&clock.Ok)s.BlockAge=clock.AgeSeconds;if(coin.HasValue&&now-coinAt<TimeSpan.FromMinutes(10))s.CoinUsd=coin;if(cost!=null){s.CostText=cost.Text;s.CostLimits=cost.Limits;s.CostWhy=cost.Why;if(cost.Ok&&now-cost.Received<TimeSpan.FromMinutes(15)){s.SideUsd=cost.SideUsd;s.DepositUsd=cost.DepositUsd;s.RoundTrip5=cost.RoundTripPct(5);}else if(cost.Ok)s.CostWhy="leitura antiga";}
    s.State=!on?"desligada":Fault!=null?Fault:!loaded?"começando":s.Open==0?lastFault??"aguardando ativos":s.Fresh==0?"sem cotação recente":"observando";return s;
   }
  }
  int Total(string what){int n;return state.Counts.TryGetValue(what,out n)?n:0;}
 }
}
