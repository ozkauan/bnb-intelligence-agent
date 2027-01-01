using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // Round P2, front B. The scanner of one network: finds markets, keeps their prices, and gives the prices of the open positions first. It opens no order and has no filter of
 // purchase. Two turns, in two threads: Step looks for markets, Exits asks the price of what is held. A failure, a slow answer or a limit in the first one never holds the second.
 public sealed class NetScanner:INetScanner {
  public const string Version="S2";
  public const int Most=150,Batch=30,Readings=120,FollowMost=120,YoungMinutes=60,FastSeconds=40,OldSeconds=60,SlowSeconds=70,PoorSeconds=180,WaitMinutes=60,KeepHours=24,PoolsSeconds=60,GatherSeconds=10;
  public const int HeldSeconds=15,ChainSeconds=10,ChainFresh=30,PriceFresh=45,SeenFresh=90,CoinMinutes=10,ProofMinutes=10,AheadSeconds=5;public const double Proof=.05,Apart=.15,PoorUsd=500;public const long Quota=62914560;
  // One market. State = what the observation of src/153 needs to judge a quote. Last = the newest usable quote of DEX Screener; Chain = the newest one from the reserves.
  sealed class Market {
   public NetMarket State;public AssetKey Key;public string From;public DateTime Found,FollowUntil;public NetQuote Last,Chain,Empty;public string Why="aguardando a primeira cotação",ChainWhy;public readonly List<NetQuote> Series=new List<NetQuote>();
   public double Due,Opened,Wanted,PoorSince=double.NaN,ProofAt=double.NegativeInfinity,PoolDue=double.NegativeInfinity,ApartSince=double.NaN,Jump;public bool Held,Proven,NoPool,Sold;public NetPool Pool;
  }
  // Curve = it is still sold by the curve of its launcher, and has no market. Born = its market was created at this time, and DEX Screener does not show it yet.
  sealed class Waiting {public string From;public DateTime Found;public DateTime? Born;public double Since,Due;public int Tries;public bool Curve;}
  public const int CurveSeconds=600;static readonly string[] Curves={"pumpfun","meteoradbc","launchlab"};
  static bool OnCurve(NetQuote q){return q!=null&&q.Key.Chain==Chains.Solana&&!(q.Liquidity>0)&&Curves.Contains(q.Key.Dex);}
  readonly PumpMigrations pumps;DateTime begun;
  // How long each step took, in seconds, apart for who found the market. Only what was created with the scanner on: an old project that was announced today is not a late discovery.
  sealed class Steps {public readonly Queue<float> Found=new Queue<float>(),Quoted=new Queue<float>();public int Older;}
  readonly Dictionary<string,Steps> steps=new Dictionary<string,Steps>(StringComparer.Ordinal);static void Keep(Queue<float> q,double v){q.Enqueue((float)Math.Max(0,v));if(q.Count>1000)q.Dequeue();}

  public readonly ChainInfo Net;public readonly NetAccess Scan,Exit,After;readonly NetChainReader reader,exitReader;readonly NetRadar radar;readonly Func<DateTime> utc;readonly Func<double> mono;readonly string folder;readonly object gate=new object();
  readonly Dictionary<string,Market> markets=new Dictionary<string,Market>(StringComparer.Ordinal);readonly Dictionary<string,Waiting> waiting=new Dictionary<string,Waiting>(StringComparer.Ordinal);readonly Dictionary<string,double> past=new Dictionary<string,double>(StringComparer.Ordinal);readonly Dictionary<string,string> hooks=new Dictionary<string,string>(StringComparer.Ordinal);
  readonly List<MarketPoint> points=new List<MarketPoint>();readonly List<string> lines=new List<string>();readonly Dictionary<string,int> counts=new Dictionary<string,int>();
  double nextPools=double.NegativeInfinity,nextDex=double.NegativeInfinity,nextChain=double.NegativeInfinity,nextNote=double.NegativeInfinity,exitCoinDue=double.NegativeInfinity,lastTurn=double.NegativeInfinity;long nextBlock;double? coin;DateTime coinAt,lastGood;string lastFault;bool closed;
  public NetScanner(string chain,NetRadar radar,string folder,Func<DateTime> utc=null,Func<double> mono=null){
   Net=Chains.Find(chain);this.radar=radar;this.folder=folder;this.utc=utc??(()=>DateTime.UtcNow);this.mono=mono??NetAccess.Mono;Func<string,bool,int,NetAccess> access=(study,exit,day)=>new NetAccess(Net,study,NetChainReader.Nodes(chain),this.mono,this.utc){Exit=exit,DayLimit=day,Rest=exit?20:NetAccess.RestSeconds};
   Scan=access(StudiesP2.Operate(chain),false,chain==Chains.Solana?21600:14400);Exit=access(StudiesP2.Positions,true,int.MaxValue);After=access(StudiesP2.After,false,NetAccess.PerDay);reader=new NetChainReader(Net,Scan);exitReader=new NetChainReader(Net,Exit);begun=this.utc();if(chain==Chains.Solana)pumps=new PumpMigrations(Scan,this.utc);
  }
  public string Chain{get{return Net.Id;}}
  // What changes the prices, the markets or the readings that the cycle receives. Changing one of them opens another cohort of this network.
  public string Rules{get{return Version+"-"+History.Hash(string.Join("|",new object[]{Net.Id,Most,Batch,Readings,YoungMinutes,FastSeconds,OldSeconds,SlowSeconds,PoorSeconds,WaitMinutes,KeepHours,HeldSeconds,ChainSeconds,ChainFresh,PriceFresh,SeenFresh,Proof,Apart,PoorUsd,NetQuality.FrozenSeconds,pumps==null?"":PumpMigrations.From+PumpMigrations.Every,string.Join(",",radar.Feeds.Select(f=>f.Path+f.Every))}.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture))),8);}}
  // Always inside the lock. When the clock of Windows goes back, the times that were kept go back with it. Otherwise every new quote would look older than the last one, and a position would have no price until the clock came again to where it was.
  DateTime clockAt;double clockMono=double.NaN;
  DateTime Clock(){
   var now=utc();double t=mono(),back=double.IsNaN(clockMono)?0:t-clockMono-(now-clockAt).TotalSeconds;clockAt=now;clockMono=t;if(!(back>2))return now;
   var by=TimeSpan.FromSeconds(-back);Func<DateTime,DateTime> at=x=>x==DateTime.MinValue?x:x+by;var done=new Dictionary<NetQuote,NetQuote>();Func<NetQuote,NetQuote> move=q=>{if(q==null)return null;NetQuote c;if(done.TryGetValue(q,out c))return c;c=q.Copy();c.Received=at(q.Received);if(q.DepthAt.HasValue)c.DepthAt=at(q.DepthAt.Value);return done[q]=c;};
   foreach(var m in markets.Values){m.Last=move(m.Last);m.Chain=move(m.Chain);m.Empty=move(m.Empty);for(int i=0;i<m.Series.Count;i++)m.Series[i]=move(m.Series[i]);m.Found=at(m.Found);m.FollowUntil=at(m.FollowUntil);var s=m.State;s.Discovered=at(s.Discovered);s.LastSeen=at(s.LastSeen);s.LastGood=at(s.LastGood);s.ContentSince=at(s.ContentSince);}
   coinAt=at(coinAt);lastGood=at(lastGood);Count("relogio_voltou");Note("o relógio do computador voltou","",Math.Round(back)+" s");return now;
  }
  void Count(string what,int n=1){int x;counts.TryGetValue(what,out x);counts[what]=x+n;}
  public Dictionary<string,int> Counts{get{lock(gate)return new Dictionary<string,int>(counts);}}
  void Failed(NetResult r,string what){if(r==null||r.Waits||r.Ok)return;lock(gate){lastFault=what+": "+NetResult.Name(r.Fault)+(string.IsNullOrEmpty(r.Why)?"":" ("+r.Why+")");Count("falhas");}}

  // ---- The turn that looks for markets. on = the network operates. Following what was sold goes on without it.
  public void Step(bool on){
   try{
    Trail(true);if(on){lock(gate)lastTurn=mono();Failed(radar.Poll(Scan),"lista de projetos");Hear(radar.Take(Net.Id));Pools();Prices();Depths();}
    Trail(false);lock(gate)if(!closed)Sweep();
   }finally{Tell();}
  }
  void Hear(IEnumerable<NetFind> all){
   lock(gate)foreach(var f in all){
    double t=mono(),was;var known=markets.Values.FirstOrDefault(m=>m.Key.Address==f.Token);if(known!=null){if(known.From==null)known.From=f.From;else if(!known.From.Contains(f.From))known.From+=", "+f.From;continue;}
    Waiting w;if(waiting.TryGetValue(f.Token,out w)){if(!w.From.Contains(f.From))w.From+=", "+f.From;if(f.Born.HasValue){if(w.Curve)Count("saiu_da_curva");w.Born=f.Born;w.Curve=false;w.Tries=0;w.Since=w.Due=t;w.Found=f.At;}continue;}if(!f.Born.HasValue&&past.TryGetValue(f.Token,out was)&&t-was<3600||NetMoney.Known(Net,f.Token))continue;
    if(waiting.Count>=Most*2){var old=waiting.Where(x=>x.Value.Curve).OrderBy(x=>x.Value.Since).Select(x=>x.Key).FirstOrDefault();if(old==null){Count("sem_vaga");continue;}waiting.Remove(old);Count("curva_sem_vaga");}waiting[f.Token]=new Waiting{From=f.From,Found=f.At,Born=f.Born,Since=t,Due=t};Count("descobertos");
   }
  }
  void Pools(){
   if(pumps!=null){lock(gate){if(mono()<nextPools)return;nextPools=mono()+PumpMigrations.Every;}var p=pumps.Step();lock(gate){Count("migracoes",p.Pools);Count("migracoes_repetidas",p.Repeated);if(p.Missed>0)Count("migracoes_nao_lidas",(int)p.Missed);if(p.Hole)Note("período não lido","","assinaturas da Pump.fun sem leitura, em número desconhecido");}Failed(p,"migrações");Hear(p.Rows);return;}
   if(Net.Id!=Chains.Ethereum)return;long from;lock(gate){if(mono()<nextPools)return;nextPools=mono()+PoolsSeconds;from=nextBlock;}
   var r=reader.NewPools(from);lock(gate){if(r.To>0)nextBlock=r.To+1;if(r.Waits)nextPools=mono()+20;Count("pools_novos",r.Pools);if(r.Missed>0){Count("blocos_nao_lidos",(int)Math.Min(1000000,r.Missed));Note("período não lido","",r.Missed+" blocos sem leitura de mercados novos");}foreach(var h in r.Hooks)hooks[h.Key]=h.Value;if(hooks.Count>5000)hooks.Clear();}Failed(r,"mercados novos");Hear(r.Rows);
  }
  static double Every(Market m,double t){bool young=t-m.Opened<YoungMinutes*60;return !double.IsNaN(m.PoorSince)?PoorSeconds:NetChainReader.FormatOf(m.Last)!=null?young?FastSeconds:OldSeconds:SlowSeconds;}
  // One question carries thirty tokens. It waits a few seconds to go full, so that the same quota follows more markets.
  void Prices(){
   string[] ask;lock(gate){
    double t=mono();var due=waiting.Where(w=>w.Value.Due<=t).Select(w=>new{Token=w.Key,Due=w.Value.Due-1000}).Concat(markets.Values.Where(m=>!m.Held&&m.FollowUntil==DateTime.MinValue&&m.Due<=t).Select(m=>new{Token=m.Key.Address,Due=m.Due})).OrderBy(x=>x.Due).ToArray();
    if(due.Length==0||due.Length<Batch&&waiting.All(w=>w.Value.Due>t)&&t-due[0].Due<GatherSeconds)return;ask=due.Select(x=>x.Token).Distinct().Take(Batch).ToArray();
   }
   var r=PublicApi.NetPairs(Net,Scan.Dex("/tokens/v1/"+Net.Id+"/"+string.Join(",",ask)));Failed(r,"cotação");
   lock(gate){
    double t=mono();if(closed)return;var mine=new HashSet<string>(ask,StringComparer.Ordinal);
    if(!r.Ok){foreach(var m in markets.Values.Where(m=>mine.Contains(m.Key.Address)&&m.Due<=t)){m.Due=t+(r.Waits?2:20);if(!r.Waits)Miss(m,NetResult.Name(r.Fault));}foreach(var token in ask){Waiting w;if(waiting.TryGetValue(token,out w))w.Due=t+(r.Waits?2:20);}return;}
    lastGood=r.Received;foreach(string token in ask){
     var rows=r.Rows.Where(q=>q.Key.Address==token).ToArray();var best=rows.OrderByDescending(q=>ObservationResearch.Positive(q.Liquidity)?q.Liquidity:0).ThenBy(q=>q.Key.ToString(),StringComparer.Ordinal).FirstOrDefault();var have=markets.Values.Where(m=>m.Key.Address==token).ToArray();Waiting w;
     if(have.Length==0){if(!waiting.TryGetValue(token,out w))continue;if(OnCurve(best)&&!w.Born.HasValue){if(!w.Curve)Count("na_curva");w.Curve=true;if(t-w.Since>KeepHours*3600){waiting.Remove(token);past[token]=t;Count("curva_sem_migrar");}else w.Due=t+CurveSeconds;continue;}w.Curve=false;if(best==null||OnCurve(best)){w.Tries++;if(t-w.Since>WaitMinutes*60){waiting.Remove(token);past[token]=t;Count("sem_mercado");}else w.Due=t+Math.Min(w.Born.HasValue?120:600,30*Math.Pow(2,Math.Min(5,w.Tries-1)));continue;}waiting.Remove(token);Measure(w,best);Take(Open(best,w.From,w.Found),best);continue;}
     foreach(var m in have){
      if(m.Held||m.FollowUntil!=DateTime.MinValue)continue;var row=rows.FirstOrDefault(q=>q.Key.Equals(m.Key));
      // The list brings the main market of the token. When it is another one, the series ends and a new one begins: two pools never make one chart.
      if(best!=null&&(row==null||best.Liquidity>5*Math.Max(1000,row.Liquidity??0))){markets.Remove(m.Key.ToString());Count("mercado_mudou");Note("mercado mudou",m.Key.ToString(),best.Key.Pair);if(!markets.ContainsKey(best.Key.ToString()))Take(Open(best,m.From,m.Found),best);continue;}
      if(row!=null)Take(m,row);else{Miss(m,"mercado ausente na resposta");m.Due=t+Every(m,t);}
     }
    }
   }
  }
  void Measure(Waiting w,NetQuote q){
   string who=w.From.Split(',')[0];if(w.Born.HasValue)who=PumpMigrations.From;Steps s;if(!steps.TryGetValue(who,out s))steps[who]=s=new Steps();DateTime? made=w.Born??q.PairCreated;if(!made.HasValue)return;if(made.Value<begun){s.Older++;return;}
   Keep(s.Found,(w.Found-made.Value).TotalSeconds);Keep(s.Quoted,(q.Received-w.Found).TotalSeconds);
  }
  // One line for each way of finding: how many, and the median of the two delays. The instant of an announcement is not told by its source, so it is not measured.
  public string[] Delays{get{lock(gate)return steps.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+": "+x.Value.Found.Count+" mercados criados com o scanner ligado"+(x.Value.Found.Count==0?"":", da criação à descoberta "+Span(x.Value.Found)+", da descoberta ao primeiro preço "+Span(x.Value.Quoted)+" (medianas)")+". Mais antigos: "+x.Value.Older).ToArray();}}
  static string Span(IEnumerable<float> v){return Fmt.Span(TimeSpan.FromSeconds(SourceHealth.Percentile(v,.5).Value));}
  public int Curved{get{lock(gate)return waiting.Values.Count(w=>w.Curve);}}public int Awaiting{get{lock(gate)return waiting.Values.Count(w=>!w.Curve);}}
  Market Open(NetQuote q,string from,DateTime found){
   double t=mono();var m=new Market{Key=q.Key,From=from,Found=found,Opened=t,Due=t,Last=q,State=new NetMarket{Address=q.Key.Address,Pair=q.Key.Pair,Dex=q.Key.Dex,Discovered=found,PairCreated=q.PairCreated??DateTime.MinValue}};markets[q.Key.ToString()]=m;Count("mercados");if(!NetMoney.Known(Net,q.QuoteToken))Count("outro_token_paga");Note("mercado",q.Key.ToString(),from+(q.PairCreated.HasValue?", criado "+q.PairCreated.Value.ToString("o",CultureInfo.InvariantCulture):""));
   // Without room, the one that leaves is the poorest among those that were already followed for a while. Nobody that is held or followed leaves.
   if(markets.Count>Most+FollowMost||markets.Values.Count(Free)>Most){var old=markets.Values.Where(x=>x!=m&&Free(x)&&(t-x.Opened>900||!double.IsNaN(x.PoorSince))).OrderBy(x=>double.IsNaN(x.PoorSince)?1:0).ThenBy(x=>x.Last==null?0:x.Last.Volume5??0).FirstOrDefault();if(old!=null)Leave(old,"sem vaga");}return m;
  }
  static bool Free(Market m){return !m.Held&&m.FollowUntil==DateTime.MinValue;}
  void Leave(Market m,string why){markets.Remove(m.Key.ToString());past[m.Key.Address]=mono();Count("saiu: "+why);Note("saiu",m.Key.ToString(),why);}
  void Sweep(){
   Clock();double t=mono();foreach(var m in markets.Values.ToArray()){
    if(m.FollowUntil!=DateTime.MinValue&&utc()>=m.FollowUntil&&!m.Held)Leave(m,"acompanhamento concluído");else if(Free(m)&&m.From==null&&t-m.Wanted>300||Free(m)&&t-m.Opened>KeepHours*3600)Leave(m,m.From==null?"pedido avulso":"24 horas");else if(Free(m)&&t-m.PoorSince>1800)Leave(m,"30 min sem preço utilizável");}
   if(past.Count>5000)foreach(var k in past.OrderBy(x=>x.Value).Take(2500).Select(x=>x.Key).ToArray())past.Remove(k);
   if(t>=nextNote){nextNote=t+300;var all=markets.Values.ToArray();Note("situação","",all.Length+" mercados, "+all.Count(m=>Current(m).Ok)+" com preço atual, "+waiting.Count+" aguardando, "+all.Count(m=>m.Held)+" em posição, "+string.Join(", ",counts.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value)));}
  }

  // ---- One quote. Always inside the lock
  void Miss(Market m,string why){m.Why=why;Point(m,null,why);}
  void Point(Market m,NetQuote q,string why){
   if(points.Count>=1000)return;var p=new MarketPoint{Asset=m.Key,Source=q==null?"DEX Screener":q.Origin,Symbol=q==null?m.State.Symbol:q.Symbol,QuoteAsset=q==null?m.State.QuoteToken:q.QuoteToken,Why=why,KnownAt=q==null?utc():q.Received,Block=q==null?null:q.Block};
   if(m.Pool!=null){p.BaseDecimals=m.Pool.BaseDecimals;p.QuoteDecimals=m.Pool.QuoteDecimals;}if(m.State.PairCreated!=DateTime.MinValue)p.CreatedAt=m.State.PairCreated;if(q!=null){p.Amm=NetQuality.Format(q);p.LiquidityUsd=q.Liquidity;p.Volume5mUsd=q.Volume5;p.BaseReserve=q.LiqBase;p.QuoteReserve=q.LiqQuote;if(why==null)p.PriceUsd=q.Price;}points.Add(p);
  }
  void Take(Market m,NetQuote q){
   var now=Clock();double t=mono();var s=m.State;if(q.Received<=s.LastSeen&&s.LastSeen!=DateTime.MinValue||(q.Received-now).TotalSeconds>AheadSeconds)return;s.LastSeen=q.Received;string content=q.Content;if(content!=s.Content){s.Content=content;s.ContentSince=q.Received;}
   if(q.Flag==null)q.Flag=NetObserver.Judge(s,q);
   bool poor=!q.Usable||q.Liquidity<PoorUsd;if(!poor)m.PoorSince=double.NaN;else if(double.IsNaN(m.PoorSince))m.PoorSince=t;
   if(!q.Usable){m.Due=t+(q.Flag==null?PoorSeconds:FastSeconds);m.State.Symbol=q.Symbol;m.State.QuoteToken=q.QuoteToken;Miss(m,q.Flag??(ObservationResearch.Positive(q.Price)?q.Liquidity==0?"liquidez zero":"liquidez não informada":"preço não informado"));return;}
   s.Price=q.Price;s.PriceNative=q.PriceNative;s.Liquidity=q.Liquidity;s.Symbol=q.Symbol;s.QuoteToken=q.QuoteToken;s.LastGood=q.Received;s.Suspect=null;s.SuspectReads=0;
   if(NetMoney.IsCoin(Net,q.QuoteToken)&&q.PriceNative>0&&q.Liquidity>=10000){double c=q.Price.Value/q.PriceNative.Value;bool near=coin.HasValue&&utc()-coinAt<TimeSpan.FromMinutes(CoinMinutes);if(!near||Math.Abs(c/coin.Value-1)<.1){coin=near?coin+(c-coin)*.5:c;coinAt=utc();}}
   // The depth that was read before goes with the new price for a few minutes. The time of that reading is beside it.
   if(m.Last!=null&&m.Last.DepthAt.HasValue&&q.Received-m.Last.DepthAt.Value<TimeSpan.FromMinutes(ProofMinutes)){q.DepthUsd=m.Last.DepthUsd;q.RealUsd=m.Last.RealUsd;q.FeePct=m.Last.FeePct;q.DepthAt=m.Last.DepthAt;}
   m.Last=q;m.Why=null;m.Due=t+Every(m,t);if(m.Series.Count==0||q.Received>m.Series[m.Series.Count-1].Received){m.Series.Add(q);if(m.Series.Count>Readings)m.Series.RemoveAt(0);}Point(m,q,null);
  }

  // ---- The reserves
  double? Coin(DateTime now){return coin.HasValue&&now-coinAt<TimeSpan.FromMinutes(CoinMinutes)?coin:null;}
  // The quote that the reserves make. Null = they do not make a price, and why says it.
  NetQuote FromChain(Market m,NetReserves x,out string why){
   why=x.Why;if(Emptied(x)){why="pool vazio";return null;}if(!ObservationResearch.Positive(x.Native)){why=why??"as reservas não formam um preço";return null;}double? pays=NetMoney.IsDollar(Net,m.Pool.Quote)?1:NetMoney.IsCoin(Net,m.Pool.Quote)?Coin(utc()):null;if(!pays.HasValue){why=NetMoney.Known(Net,m.Pool.Quote)?"sem preço recente da moeda "+Net.Coin:"a cotação é outro token, sem preço próprio";return null;}
   var q=m.Last==null?new NetQuote{Key=m.Key,QuoteToken=m.Pool.Quote}:m.Last.Copy();q.Flag=null;q.CacheAge=null;q.Origin="cadeia";q.Received=x.At;q.Block=x.Block;q.PriceNative=x.Native;q.Price=x.Native*pays;Depth(m,x,q,pays.Value);
   if(x.Base.HasValue&&x.Paid.HasValue){q.LiqBase=x.Base;q.LiqQuote=x.Paid;q.Liquidity=(x.Base*x.Native+x.Paid)*pays;}
   // Uniswap V4 keeps every pool in one contract. The liquidity is the last one that was declared, and what is active now is in the depth.
   else if(m.Last==null||utc()-m.Last.Received>TimeSpan.FromMinutes(ProofMinutes)&&m.Last.Origin!="cadeia"){why="liquidez do mercado sem leitura recente";return null;}
   if(!ObservationResearch.Positive(q.Liquidity)){why="pool vazio";return null;}return q;
  }
  // The source answered, and there is nothing of what pays in the pool. A reading that failed has no balance at all, and never comes here.
  static bool Emptied(NetReserves x){return x.Paid==0;}
  static NetQuote EmptyQuote(Market m,NetReserves x){var q=m.Last==null?new NetQuote{Key=m.Key,QuoteToken=m.Pool.Quote}:m.Last.Copy();q.Flag=null;q.CacheAge=null;q.Origin="cadeia";q.Received=x.At;q.Block=x.Block;q.Price=null;q.PriceNative=null;q.LiqBase=x.Base;q.LiqQuote=0;q.Liquidity=0;q.DepthUsd=0;q.RealUsd=0;q.FeePct=null;q.DepthAt=x.At;return q;}
  void Depth(Market m,NetReserves x,NetQuote q,double pays){
   q.DepthUsd=x.Depth*pays;double? real=x.Paid??(m.Last==null?null:m.Last.LiqQuote);q.RealUsd=real.HasValue&&x.Depth.HasValue?Math.Min(real.Value,x.Depth.Value)*pays:(double?)null;q.DepthAt=x.At;
   // A market of V4 with a hook, or whose hook is not known, may charge more than the fee that it declares.
   string hook=m.Pool.Hook;if(hook==null)hooks.TryGetValue(m.Key.Pair,out hook);q.FeePct=m.Pool.Format!="v4"||hook==NetMoney.Native?x.Fee:null;
  }
  // The declared quote with the depth that was just read. The quote that somebody already has does not change under them.
  static void Deepen(Market m,double? depth,double? real,double? fee,DateTime? at){var with=m.Last.Copy();with.DepthUsd=depth;with.RealUsd=real;with.FeePct=fee;with.DepthAt=at;if(m.Series.Count>0&&ReferenceEquals(m.Series[m.Series.Count-1],m.Last))m.Series[m.Series.Count-1]=with;m.Last=with;}
  bool NeedsPool(Market m,double t){return m.Pool==null&&!m.NoPool&&m.PoolDue<=t&&m.Last!=null;}
  // Learns the pool of some markets, in one question. False = the source did not answer.
  bool Learn(NetChainReader by,params Market[] all){
   var r=by.Pool(all.Select(m=>m.Last).ToArray());Failed(r,"dados do mercado");lock(gate)for(int i=0;i<all.Length;i++){var m=all[i];if(!r.Ok){m.PoolDue=mono()+(r.Waits?10:30);m.ChainWhy=r.Why;}else{m.Pool=r.Pools[i];m.NoPool=m.Pool==null;m.ChainWhy=r.Whys[i];}}return r.Ok;
  }
  // Before a purchase the cycle needs to know how deep a pool is. The best candidates of the moment are read here, some in each turn.
  double nextDepth=double.NegativeInfinity;
  void Depths(){
   bool few=reader.Narrow;int most=Net.Id==Chains.Solana?few?9:30:4;Market[] all,learn;lock(gate){double t=mono();if(t<nextDepth)return;nextDepth=t+15;var now=utc();var good=markets.Values.Where(m=>Free(m)&&!m.NoPool&&m.Why==null&&m.Last!=null&&NetChainReader.FormatOf(m.Last)!=null&&NetMoney.Known(Net,m.Last.QuoteToken)&&m.Last.Volume5>0&&m.Last.Liquidity>=3000).OrderByDescending(m=>m.Last.Volume5).ToArray();
    if(good.Length==0)return;learn=good.Where(m=>NeedsPool(m,t)).Take(Net.Id==Chains.Solana&&!few?10:3).ToArray();all=good.Where(m=>m.Pool!=null&&(!m.Last.DepthAt.HasValue||now-m.Last.DepthAt.Value>TimeSpan.FromMinutes(2))).Take(most).ToArray();}
   if(learn.Length>0&&!Learn(reader,learn))return;all=learn.Where(m=>m.Pool!=null).Concat(all).Take(most).ToArray();if(all.Length==0)return;
   var r=reader.Read(all.Select(m=>m.Pool).ToArray());Failed(r,"reservas");if(!r.Ok)return;
   lock(gate)foreach(var m in all){NetReserves x;string why;if(!r.Rows.TryGetValue(m.Key.ToString(),out x))continue;var q=FromChain(m,x,out why);m.ChainWhy=why;if(q==null)continue;if(Math.Abs(q.PriceNative.Value/(m.Last.PriceNative??0)-1)>Apart)Count("cadeia_diverge");Deepen(m,q.DepthUsd,q.RealUsd,q.FeePct,q.DepthAt);}
  }

  // ---- What was sold or refused, with what is left
  // What was sold is never refused, and is asked first. The refused ones share the places.
  public void Follow(AssetKey key,DateTime untilUtc,bool sold=false){
   if(key==null||key.Chain!=Net.Id||key.Pair=="")return;lock(gate){Clock();var m=Find(key);sold=sold||m.Held;var limit=utc().AddHours(KeepHours);if(untilUtc>limit)untilUtc=limit;if(untilUtc<=utc())return;if(sold)m.Sold=true;else if(m.FollowUntil==DateTime.MinValue&&markets.Values.Count(x=>x.FollowUntil!=DateTime.MinValue&&!x.Sold)>=FollowMost){if(m.Last==null&&!m.Held)markets.Remove(key.ToString());Count("acompanhamento_sem_vaga");return;}if(untilUtc>m.FollowUntil)m.FollowUntil=untilUtc;m.Due=Math.Min(m.Due,mono()+60);}
  }
  // A market that this program did not find in this session: a position of before, or one that left the list.
  Market Find(AssetKey key){Market m;double t=mono();if(markets.TryGetValue(key.ToString(),out m)){m.Wanted=t;return m;}m=new Market{Wanted=t,Key=key,Found=utc(),Opened=t,Due=t,State=new NetMarket{Address=key.Address,Pair=key.Pair,Dex=key.Dex,Discovered=utc()}};markets[key.ToString()]=m;return m;}
  // What was sold goes first, at the pace of the scan: with many markets the scan takes the whole quota of the network, and the price after a sale was almost never asked. The refused ones go with what is left.
  void Trail(bool sold){
   Market[] due;lock(gate){double t=mono();if(!Studies.On(StudiesP2.After))return;var all=markets.Values.Where(m=>!m.Held&&m.FollowUntil!=DateTime.MinValue).ToArray();if(!all.Any(m=>sold?m.Sold&&m.Due<=t:m.Due<=t-GatherSeconds))return;due=all.Where(m=>m.Due<=t+15).OrderBy(m=>m.Sold?0:1).ThenBy(m=>m.Due).Take(Batch).ToArray();}
   var r=PublicApi.NetPairs(Net,After.Dex("/latest/dex/pairs/"+Net.Id+"/"+string.Join(",",due.Select(m=>m.Key.Pair)),sold?StudyPriority.Normal:StudyPriority.Background));Failed(r,"acompanhamento");
   lock(gate){double t=mono();foreach(var m in due){double every=t-m.Opened<7200||m.Sold&&(m.FollowUntil-utc()).TotalHours>KeepHours-1.25?60:300;var row=r.Ok?r.Rows.FirstOrDefault(q=>q.Key.Equals(m.Key)):null;if(row!=null)Take(m,row);else if(!r.Waits)Miss(m,r.Ok?"mercado ausente na resposta":NetResult.Name(r.Fault));m.Due=t+(r.Waits?sold?2:10:every);}}
  }

  // ---- The positions
  public void Hold(AssetKey[] keys){
   lock(gate){
    var want=new HashSet<string>((keys??new AssetKey[0]).Where(k=>k!=null&&k.Chain==Net.Id&&k.Pair!="").Select(k=>k.ToString()),StringComparer.Ordinal);foreach(var k in (keys??new AssetKey[0]).Where(k=>k!=null&&want.Contains(k.ToString())))if(!markets.ContainsKey(k.ToString()))Find(k);
    foreach(var m in markets.Values){bool now=want.Contains(m.Key.ToString());if(now&&!m.Held){m.Held=true;nextDex=Math.Min(nextDex,mono());}else if(!now&&m.Held){m.Held=false;m.Proven=false;m.Chain=m.Empty=null;m.Due=m.Wanted=mono();}}
   }var h=Woken;if(h!=null)h();
  }
  public Action Woken; // somebody is held now: whoever runs the turns starts the one of the exits
  public bool Holding{get{lock(gate)return markets.Values.Any(m=>m.Held);}}
  public AssetKey[] Held(){lock(gate)return markets.Values.Where(m=>m.Held).Select(m=>m.Key).ToArray();}
  public int HeldCount{get{lock(gate)return markets.Values.Count(m=>m.Held);}}public bool Following{get{lock(gate)return markets.Values.Any(m=>m.FollowUntil!=DateTime.MinValue);}}
  // One turn of the exits. The exact pool is asked, never the token. The two sources take turns, so one of them silent does not hold the other one.
  public void Exits(){
   try{
    Market[] held;bool dex,chain;lock(gate){held=markets.Values.Where(m=>m.Held).ToArray();double t=mono();dex=held.Length>0&&t>=nextDex;chain=held.Length>0&&t>=nextChain;if(dex)nextDex=t+HeldSeconds;if(chain)nextChain=t+ChainSeconds;}
    var web=SpareWeb.Now as SpareWeb;if(web!=null){web.Need(NetAccess.DexHost,Net.Id,held.Length>0?60/HeldSeconds:0);// Every node keeps the places, because nobody knows which one will be answering when a position needs it.
     foreach(var n in Exit.Nodes)web.Need(n.Host,Net.Id,held.Length>0?Math.Min(60/ChainSeconds+2,Math.Max(1,n.PerMinute/2)):0);}
    if(dex)Declared(held);if(chain)Reserves(held);
   }finally{Tell();}
  }
  void Declared(Market[] held){
   for(int i=0;i<held.Length;i+=Batch){
    var part=held.Skip(i).Take(Batch).ToArray();var r=PublicApi.NetPairs(Net,Exit.Dex("/latest/dex/pairs/"+Net.Id+"/"+string.Join(",",part.Select(m=>m.Key.Pair))));Failed(r,"preço das posições");
    lock(gate){if(r.Ok)lastGood=r.Received;else if(!r.Waits)nextDex=Math.Min(nextDex,mono()+5);foreach(var m in part){var row=r.Ok?r.Rows.FirstOrDefault(q=>q.Key.Equals(m.Key)):null;if(row!=null)Take(m,row);else Miss(m,r.Ok?"mercado ausente na resposta":NetResult.Name(r.Fault));}}
   }
  }
  void Reserves(Market[] held){
   Market[] learn;lock(gate)learn=held.Where(m=>NeedsPool(m,mono())).Take(10).ToArray();if(learn.Length>0)Learn(exitReader,learn);
   bool late;lock(gate){late=!Coin(utc()).HasValue&&mono()>=exitCoinDue&&held.Any(m=>m.Pool!=null&&NetMoney.IsCoin(Net,m.Pool.Quote));if(late)exitCoinDue=mono()+60;}
   if(late){var c=exitReader.Coin();Failed(c,"moeda da rede");if(c.Ok)lock(gate){coin=c.Usd;coinAt=utc();Count("moeda_pela_cadeia");}}
   var ask=held.Where(m=>m.Pool!=null).ToArray();for(int i=0;i<ask.Length;i+=10){
    var part=ask.Skip(i).Take(10).ToArray();var r=exitReader.Read(part.Select(m=>m.Pool).ToArray());Failed(r,"reservas das posições");
    lock(gate)foreach(var m in part){NetReserves x;string why;if(!r.Ok||!r.Rows.TryGetValue(m.Key.ToString(),out x)){m.ChainWhy=r.Why??NetResult.Name(r.Fault);continue;}var q=FromChain(m,x,out why);m.ChainWhy=why;m.Empty=Emptied(x)?EmptyQuote(m,x):null;
     // Nothing active at this price: a sale has no known result, even if the declared price goes on. The old depth would invent one.
     if(m.Last!=null&&(q!=null||x.Depth==0))Deepen(m,q==null?0:q.DepthUsd,q==null?null:q.RealUsd,q==null?null:q.FeePct,x.At);if(q==null){if(x.Why!=null||m.Empty!=null)m.Chain=null;continue;}Agree(m,q);}
   }
  }
  // The reading of the chain is only a price after it agreed once with the declared one, in this same market: that proves the format, the decimals and the side of the pool.
  // Later it may go ahead of it, because it is newer. If the two stay apart while the other one goes on being renewed, this one stops being used.
  void Agree(Market m,NetQuote q){
   double t=mono();double? declared=m.Last!=null&&m.Last.Origin!="cadeia"&&(utc()-m.Last.Received).TotalSeconds<=PriceFresh?m.Last.PriceNative:null;
   if(declared>0){double gap=Math.Abs(q.PriceNative.Value/declared.Value-1);if(gap<=Proof){m.Proven=true;m.ProofAt=t;}if(gap<=Apart)m.ApartSince=double.NaN;else if(double.IsNaN(m.ApartSince))m.ApartSince=t;else if(t-m.ApartSince>120&&m.Proven){m.Proven=false;Count("cadeia_recusada");Note("leitura da cadeia recusada",m.Key.ToString(),"diferente do preço declarado por mais de 2 min");}}
   if(!m.Proven){m.ChainWhy="ainda não conferida com o preço declarado";return;}
   // A rise of three times needs a second reading. A fall does not: waiting would cost the exit.
   if(m.Chain!=null&&q.Price>=3*m.Chain.Price&&!(m.Jump>0&&q.Price<2*m.Jump&&q.Price>m.Jump/2)){m.Jump=q.Price.Value;m.ChainWhy=NetQuality.Jump;return;}m.Jump=0;m.Chain=q;Point(m,q,null);
  }

  // ---- What the cycle reads. Inside the lock, from the memory
  static NetPrice None(string why,string origin=null){return new NetPrice{Why=why,Origin=origin};}
  static NetPrice Nothing(NetQuote empty){return new NetPrice{Quote=empty,At=empty.Received,Origin="cadeia",Why="pool vazio, lido na cadeia"};}
  static NetPrice Of(NetQuote q){return new NetPrice{Quote=q,Price=q.Price,At=q.Received,Origin=q.Origin};}
  static bool Fresh(NetQuote q,DateTime now,int seconds){if(q==null)return false;double s=(now-q.Received).TotalSeconds;return s<=seconds&&s>=-AheadSeconds;}
  NetPrice Current(Market m){
   // DEX Screener goes on showing the last trade of a pool that was emptied. Nobody would be paid that.
   var now=Clock();if(m.Held&&Fresh(m.Empty,now,2*ChainFresh))return Nothing(m.Empty);if(m.Held&&m.Proven&&Fresh(m.Chain,now,ChainFresh))return Of(m.Chain);
   if(m.Last!=null&&m.Last.Usable&&m.Why==null&&Fresh(m.Last,now,m.Held?PriceFresh:SeenFresh))return Of(m.Last);
   // One lost answer does not erase a price that is still of now.
   if(m.Held&&m.Last!=null&&m.Last.Usable&&m.State.LastSeen==m.Last.Received&&Fresh(m.Last,now,PriceFresh))return Of(m.Last);
   return None((m.Why??"a última cotação ficou antiga")+(m.Held&&m.ChainWhy!=null?". Cadeia: "+m.ChainWhy:""));
  }
  public NetPrice Price(AssetKey key){lock(gate){Market m;return key!=null&&markets.TryGetValue(key.ToString(),out m)?Current(m):None("mercado sem acompanhamento");}}
  public NetSeen[] Candidates(){
   lock(gate)return markets.Values.Where(m=>m.From!=null&&m.Last!=null).Select(m=>{var p=Current(m);return new NetSeen{Key=m.Key,Quote=p.Ok?p.Quote:null,Discovered=m.Found,Created=m.State.PairCreated==DateTime.MinValue?(DateTime?)null:m.State.PairCreated,From=m.From,Why=p.Why,KnownMoney=NetMoney.Known(Net,m.Last.QuoteToken),Series=m.Series.ToArray()};}).ToArray();
  }
  // The exact pool, asked now to DEX Screener, with the reserves read just after it. Used before confirming a purchase.
  public NetPrice Fresh(AssetKey key){
   if(key==null||key.Chain!=Net.Id||key.Pair=="")return None("mercado inválido");var r=PublicApi.NetPairs(Net,Scan.Dex("/latest/dex/pairs/"+Net.Id+"/"+key.Pair,StudyPriority.Position));Failed(r,"cotação antes da compra");if(!r.Ok)return None(NetResult.Name(r.Fault)+(r.Why==null?"":": "+r.Why),"DEX Screener");var row=r.Rows.FirstOrDefault(q=>q.Key.Equals(key));
   Market m;lock(gate){m=Find(key);if(row==null){Miss(m,"mercado ausente na resposta");return None(m.Why,"DEX Screener");}Take(m,row);if(m.Why!=null||m.Last!=row)return None(m.Why??"resposta fora de ordem","DEX Screener");}
   string why;NetQuote empty;var q2=Chained(m,out why,out empty);if(empty!=null)return Nothing(empty);lock(gate){if(q2!=null&&m.Last==row){Deepen(m,q2.DepthUsd,q2.RealUsd,q2.FeePct,q2.DepthAt);row=m.Last;}}Tell();return Of(row);
  }
  NetQuote Chained(Market m,out string why,out NetQuote empty){
   empty=null;why=null;bool need;lock(gate){if(m.NoPool){why=m.ChainWhy;return null;}need=m.Pool==null;}if(m.Last==null){why="mercado sem cotação";return null;}if(need&&!Learn(reader,m)||m.Pool==null){why=m.ChainWhy??"mercado sem leitura";return null;}
   lock(gate)need=!Coin(utc()).HasValue&&NetMoney.IsCoin(Net,m.Pool.Quote);if(need){var c=reader.Coin();Failed(c,"moeda da rede");if(c.Ok)lock(gate){coin=c.Usd;coinAt=utc();}}
   var r=reader.Read(new[]{m.Pool});Failed(r,"reservas antes da compra");if(!r.Ok){why=NetResult.Name(r.Fault)+(r.Why==null?"":": "+r.Why);return null;}lock(gate){NetReserves x;if(!r.Rows.TryGetValue(m.Key.ToString(),out x)){why="mercado sem leitura";return null;}if(Emptied(x))empty=EmptyQuote(m,x);return FromChain(m,x,out why);}
  }
  // The second source is never the one of Price: the reserves when the price is the declared one, and the declared one when the price came from the chain.
  public NetPrice Cross(AssetKey key){
   if(key==null||key.Chain!=Net.Id||key.Pair=="")return None("mercado inválido");Market m;bool chain;lock(gate){if(!markets.TryGetValue(key.ToString(),out m))return None("mercado sem acompanhamento");var p=Current(m);chain=p.Ok&&p.Origin=="cadeia";}
   if(chain){lock(gate)if(m.Last!=null&&m.Last.Origin!="cadeia"&&m.Why==null&&(utc()-m.Last.Received).TotalSeconds<=PriceFresh)return Of(m.Last);var f=Fresh(key);return f;}
   string why;NetQuote none;var q=Chained(m,out why,out none);return none!=null?Nothing(none):q==null?None(why??"sem leitura","cadeia"):Of(q);
  }
  public NetHealth Health(){
   lock(gate){
    var now=utc();var h=new NetHealth{LastFault=lastFault,LastGood=lastGood,Known=markets.Count};var web=SpareWeb.Now as SpareWeb;if(web!=null)h.PerMinute=web.InMinute(NetAccess.DexHost,Net.Id);bool recent=lastGood!=DateTime.MinValue&&(now-lastGood).TotalMinutes<=3;h.Working=recent;
    bool on=mono()-lastTurn<60;h.State=closed?"fechado":!on&&!markets.Values.Any(m=>m.Held)?"desligado":Fault!=null?Fault:recent?"observando":lastGood==DateTime.MinValue&&lastFault==null?"começando":"sem resposta: "+(lastFault??"aguardando a fonte");double rest=Scan.View(all=>all.Where(s=>s.Host==NetAccess.DexHost).Select(s=>s.Until).DefaultIfEmpty(double.NegativeInfinity).Max())-mono();if(rest>0)h.PausedUntil=now.AddSeconds(Math.Min(86400,rest));
    var c=NodeBoard.Now.View(Net.Id,Scan.Nodes,mono(),markets.Values.Any(m=>m.Held));h.Degraded=c.Degraded;h.ChainCause=c.Cause;h.ChainLastGood=c.LastGood;h.ChainSilentSeconds=c.Silent;h.ChainNextTry=c.Next.HasValue?now.AddSeconds(c.Next.Value):DateTime.MinValue;h.Nodes=c.Nodes;if(c.Degraded&&recent&&!closed&&Fault==null)h.State="cadeia sem resposta: "+c.Cause;return h;
   }
  }
  // Told outside the lock, in the thread of this turn. The file only has the life of the markets: the quotes are in the bus, for whoever wants to keep them.
  public string Fault{get;private set;}const string Head="hora_utc,rede,regras,evento,mercado,detalhe";readonly object disk=new object();
  void Note(string what,string key,string text){if(lines.Count<5000)lines.Add(string.Join(",",new object[]{utc(),Net.Id,Version,what,key,text}.Select(DiagnosticsLog.Cell)));}
  void Tell(){
   MarketPoint[] all;string[] text;lock(gate){all=points.ToArray();points.Clear();text=lines.ToArray();lines.Clear();}foreach(var p in all)MarketFeed.Publish(p);if(text.Length==0||folder==null)return;
   lock(disk)try{
    Directory.CreateDirectory(folder);string path=Path.Combine(folder,"scanner-"+utc().ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".csv");using(var f=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite)){var b=new UTF8Encoding(false).GetBytes((f.Length==0?"\uFEFF"+Head+"\r\n":"")+string.Join("\r\n",text)+"\r\n");f.Write(b,0,b.Length);}Fault=null;
    var files=new DirectoryInfo(folder).GetFiles("scanner-*.csv").OrderBy(f=>f.Name,StringComparer.Ordinal).ToArray();long sum=files.Sum(f=>f.Length);foreach(var f in files.Take(Math.Max(0,files.Length-1))){if(sum<=Quota)break;sum-=f.Length;f.Delete();}
   }catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="gravação falhou: "+e.GetType().Name;lock(gate)if(lines.Count<5000)lines.InsertRange(0,text);}
  }
  public void Stop(){lock(gate){if(closed)return;closed=true;}Scan.Stopped=Exit.Stopped=After.Stopped="o programa está fechando";var web=SpareWeb.Now as SpareWeb;if(web!=null){web.Need(NetAccess.DexHost,Net.Id,0);foreach(var n in Exit.Nodes)web.Need(n.Host,Net.Id,0);}Tell();}
 }
}
