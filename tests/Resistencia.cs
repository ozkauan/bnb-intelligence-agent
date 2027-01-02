// Testes de resistencia. Compilados junto com o Agent.cs somente no GitHub Actions; nunca vao para o programa publicado.
// Um servidor HTTP local responde no lugar das APIs e falha de proposito. Nada sai para a internet.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Fake providers. Every field is what the provider would report; null = field missing from the answer.
 sealed class FakePool {public string CA,Pair;public double Price=1;public double? Liquidity=50000;public double Volume=20000;public int Buys=50,Sells=10;}
 sealed class FakeNet:IDisposable {
  readonly HttpListener listener=new HttpListener();readonly int port,closed;
  public readonly List<FakePool> Pools=new List<FakePool>();public readonly HashSet<string> Down=new HashSet<string>(),Garbage=new HashSet<string>(),Limited=new HashSet<string>(),Broken=new HashSet<string>();
  public readonly Dictionary<string,int> Hits=new Dictionary<string,int>();
  public int Block=16;public string Logs;public int Refusals,RefusalCode=-32602;public string RefusalText="block range extends beyond current head block"; // Logs = answer of eth_getLogs. Refusals = next requests that the node refuses
  public double WorldAhead;public int Slow;public string FailPath; // FailPath cuts only the requests whose address contains it
  public Func<string,string,string> Extra;public string SlowPath,RefuseHost;public int SlowMs; // Extra answers one call of a contract. SlowPath delays the requests whose address contains it
  public Func<string,string,HttpListenerResponse,string> Spare; // the nodes of the experimental access
  public string Rss,NewPools; // what GeckoTerminal answers in the page of new pools
  public Func<int,double> CandleTimes; // how many times each candle is multiplied, by its age in minutes
  public bool Refuse;public string RetryAfter;public Dictionary<string,string> LimitHeaders;public int SlowAudit; // SlowAudit = ms that GoPlus takes to answer
  public string BuyTax="0.01",SellTax="0.01",Owner="0",Honeypot="0",Mint="0",Blacklist="0",CannotSell="0";public bool OwnerFields=true;public double AltTax=2;public string Creator="0.01",HolderCount;public bool NoAnalysis;
  // BNB Chain: raw balance of the token the pool pays with. Null = no node answers. Other = what the nodes after the first one say.
  public double? Reserve,Other,Supply;public double CreatorHeld;public bool Proxy,NoCode;public int ChainLag,NoBlock;public double? Decimals=18;public const string Wbnb="0xbb4cdb9cbd36b01bd1cbaebf2de08d9173bc095c",Usdt="0x55d398326f99059ff775485246999027b3197955";public string Quote=Wbnb;
  public void ResetChain(){Reserve=Other=Supply=null;CreatorHeld=0;Proxy=NoCode=false;ChainLag=0;Block=16;Logs=null;Refusals=0;RefusalCode=-32602;Decimals=18;Quote=Wbnb;}
  static int FreePort(){var l=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);l.Start();int p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
  public FakeNet(){
   port=FreePort();do closed=FreePort();while(closed==port);listener.Prefixes.Add("http://localhost:"+port+"/");listener.Start();
   PublicApi.Route=u=>new Uri("http://localhost:"+(Refuse&&Has(Down,u.Host)?closed:port)+"/"+u.Host+u.PathAndQuery.Replace(",","/,")); // Windows refuses a part of an address over 260 characters, and 30 contracts in one request have more
   var t=new Thread(Loop);t.IsBackground=true;t.Start();
  }
  static bool Has(HashSet<string> set,string host){lock(set)return set.Contains("*")||set.Any(x=>host.Contains(x));}
  public int Count(string host){lock(Hits)return Hits.Where(x=>x.Key.Contains(host)).Sum(x=>x.Value);}
  void Loop(){while(listener.IsListening){HttpListenerContext c;try{c=listener.GetContext();}catch{return;}WaitCallback reply=delegate{try{Answer(c);}catch{}};if(SlowPath==null)ThreadPool.QueueUserWorkItem(reply);else{var own=new Thread(()=>reply(null));own.IsBackground=true;own.Start();}}} // a slow answer holds its own thread, not one of the common pool
  void Answer(HttpListenerContext c){
   string path=c.Request.Url.AbsolutePath.TrimStart('/').Replace("/,",","),host=path.Split('/')[0];
   // Windows takes seconds to give up on a closed port, so most outages just cut the connection. Refuse=true uses the closed port.
   if(Has(Down,host)||FailPath!=null&&path.Contains(FailPath)){c.Response.Abort();return;}if(SlowPath!=null&&path.Contains(SlowPath))Thread.Sleep(SlowMs);if(SlowAudit>0&&host.Contains("goplus"))Thread.Sleep(SlowAudit);
   string sent;using(var reader=new StreamReader(c.Request.InputStream,Encoding.UTF8))sent=reader.ReadToEnd();lock(Hits){int n;Hits.TryGetValue(host,out n);Hits[host]=n+1;}
   if(Spare!=null&&(host.Contains("48.club")||host.Contains("blockmachine")||host.Contains("pocket")||host.Contains("solana.com"))){var own=Encoding.UTF8.GetBytes(Spare(host,sent,c.Response));c.Response.OutputStream.Write(own,0,own.Length);c.Response.Close();return;}
   string body;if(Has(Limited,host)){c.Response.StatusCode=429;if(RetryAfter!=null)c.Response.AddHeader("Retry-After",RetryAfter);if(LimitHeaders!=null)foreach(var h in LimitHeaders)c.Response.AddHeader(h.Key,h.Value);body="{}";}
   else if(Has(Broken,host)){c.Response.StatusCode=503;body="indisponivel";}
   else if(Has(Garbage,host))body="[{\"chainId\":\"bsc\",\"baseTok";
   else body=host.Contains("publicnode")||host.Contains("bnbchain")||host.Contains("nodereal")?RefuseHost!=null&&host.Contains(RefuseHost)?"["+string.Join(",",System.Text.RegularExpressions.Regex.Matches(sent,"\"id\":(\\d+)").Cast<System.Text.RegularExpressions.Match>().Select(m=>"{\"id\":"+m.Groups[1].Value+",\"error\":{\"code\":"+RefusalCode+",\"message\":\""+RefusalText+"\"}}"))+"]":Chain(sent,!host.Contains("publicnode")):Body(host,path.Substring(host.Length),c.Request.Url.Query);
   if(Slow>0&&path.Contains("/token-profiles/"))Thread.Sleep(Slow);
   var b=Encoding.UTF8.GetBytes(body);c.Response.OutputStream.Write(b,0,b.Length);c.Response.Close();
  }
  static string Word(string hex){return "\"0x"+hex.PadLeft(64,'0')+"\"";}
  string Chain(string sent,bool other){
   double? held=other?Other??Reserve:Reserve;string no="\"error\":{\"code\":"+RefusalCode+",\"message\":\""+RefusalText+"\"}}";
   if(Logs!=null&&sent.StartsWith("{")){if(sent.Contains("eth_getLogs")&&Refusals>0){Refusals--;return "{\"id\":1,"+no;}return "{\"id\":1,\"result\":"+(sent.Contains("eth_getLogs")?Logs:"\"0x500\"")+"}";}
   if(Refusals>0&&sent.Contains("eth_getCode")){Refusals--;return "["+string.Join(",",System.Text.RegularExpressions.Regex.Matches(sent,"\"id\":(\\d+)").Cast<System.Text.RegularExpressions.Match>().Select(m=>"{\"id\":"+m.Groups[1].Value+","+no))+"]";}
   var calls=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(sent) as object[];if(!Reserve.HasValue||calls==null)return "{}";
   return "["+string.Join(",",calls.Cast<Dictionary<string,object>>().Select(q=>{string m=(string)q["method"],x="null";var a=(object[])q["params"];var call=a.Length>0?a[0] as Dictionary<string,object>:null;string data=call==null?"":(string)call["data"],to=call==null?"":(string)call["to"];
    string own=Extra==null?null:Extra(to,data);if(own!=null)x=own;else if(m=="eth_chainId")x="\"0x38\"";else if(m=="eth_blockNumber")x="\"0x"+Block.ToString("x")+"\"";else if(m=="eth_getCode")x=NoCode?"\"0x\"":"\"0x6001\"";
    else if(m=="eth_getBlockByNumber"&&NoBlock>0)NoBlock--;else if(m=="eth_getBlockByNumber")x="{\"timestamp\":\"0x"+((long)(DateTime.UtcNow.AddSeconds(WorldAhead-ChainLag)-new DateTime(1970,1,1)).TotalSeconds).ToString("x")+"\"}";
    else if(m=="eth_getStorageAt")x=Word(Proxy&&((string)a[1]).StartsWith("0x3608")?new string('7',40):"0");
    else if(data=="0x0dfe1681"){lock(Pools)x=Word(Pools.First(p=>p.Pair==to).CA.Substring(2));}
    else if(data=="0xd21220a7")x=Word(Quote.Substring(2));
    else if(data.StartsWith("0x70a08231")&&to==Quote)x=Word(((long)held.Value).ToString("x"));
    else if(data=="0x18160ddd"&&Supply.HasValue)x=Word(((long)Supply.Value).ToString("x"));else if(data.StartsWith("0x70a08231")&&data.EndsWith(new string('3',40))&&Supply.HasValue)x=Word(((long)CreatorHeld).ToString("x"));
    else if(data=="0x313ce567"&&Decimals.HasValue)x=Word(((int)Decimals.Value).ToString("x"));
    else if(data=="0x5c975abb")x=Word("0");
    return "{\"id\":"+q["id"]+",\"result\":"+x+"}";}))+"]";
  }
  static string N(double x){return x.ToString("R",CultureInfo.InvariantCulture);}
  string Row(FakePool p){return "{\"chainId\":\"bsc\",\"dexId\":\"pancakeswap\",\"pairAddress\":\""+p.Pair+"\",\"baseToken\":{\"address\":\""+p.CA+"\",\"symbol\":\"TST\",\"name\":\"Teste\"},\""+(double.IsNaN(p.Price)?"semPreco":"priceUsd")+"\":\""+(double.IsNaN(p.Price)?"":N(p.Price))+"\",\"marketCap\":200000,\"volume\":{\"m5\":"+N(p.Volume)+"},\"priceChange\":{\"m5\":12},\"txns\":{\"m5\":{\"buys\":"+p.Buys+",\"sells\":"+p.Sells+"}},"+(p.Liquidity.HasValue?"\"liquidity\":{\"usd\":"+N(p.Liquidity.Value)+"},":"")+"\"pairCreatedAt\":"+(long)(DateTime.UtcNow.AddMinutes(-500)-new DateTime(1970,1,1)).TotalMilliseconds+"}";}
  static string Flag(string name,string value){return value==null?"":",\""+name+"\":\""+value+"\"";}
  string Body(string host,string path,string query){
   lock(Pools){
    if(host=="api.dexscreener.com"){
     if(path.StartsWith("/tokens/v1/bsc/")){var ids=path.Substring(15).Split(',');return "["+string.Join(",",Pools.Where(p=>ids.Contains(p.CA,StringComparer.OrdinalIgnoreCase)).Select(Row))+"]";}
     if(path.StartsWith("/latest/dex/pairs/bsc/"))return "{\"pairs\":["+string.Join(",",Pools.Where(p=>path.EndsWith(p.Pair)).Select(Row))+"]}";
     return path.StartsWith("/latest")?"{\"pairs\":["+string.Join(",",Pools.Select(Row))+"]}":"[]";
    }
    if(host=="api.gopluslabs.io"){string ca=query.Substring(query.IndexOf("0x"));if(NoAnalysis)return "{\"code\":1,\"message\":\"OK\",\"result\":{\""+ca+"\":{}}}";return "{\"result\":{\""+ca+"\":{\"is_honeypot\":\""+Honeypot+"\",\"is_proxy\":\"0\""+Flag("is_mintable",Mint)+Flag("is_blacklisted",Blacklist)+Flag("cannot_sell_all",CannotSell)+(OwnerFields?",\"owner_change_balance\":\"0\",\"can_take_back_ownership\":\"0\",\"hidden_owner\":\""+Owner+"\",\"selfdestruct\":\"0\"":"")+(BuyTax==null?"":",\"buy_tax\":\""+BuyTax+"\"")+(SellTax==null?"":",\"sell_tax\":\""+SellTax+"\"")+""+Flag("creator_percent",Creator)+Flag("holder_count",HolderCount)+",\"creator_address\":\"0x"+new string('3',40)+"\"}}}";}
    // Forty candles of one minute, the newest one still open, as GeckoTerminal answers.
    if(host=="api.geckoterminal.com"&&path.Contains("/ohlcv/")){long open=(long)(DateTime.UtcNow.AddSeconds(WorldAhead)-new DateTime(1970,1,1)).TotalSeconds/60*60;return "{\"data\":{\"attributes\":{\"ohlcv_list\":["+string.Join(",",Enumerable.Range(0,40).Select(i=>{double k=CandleTimes==null?1:CandleTimes(i);return "["+(open-60*i)+","+N(k)+","+N(1.1*k)+","+N(.9*k)+","+N(k)+","+(100+i)+"]";}))+"]}}}";}
    if(host=="api.honeypot.is"&&path.Contains("IsHoneypot")){var q=query.TrimStart('?').Split('&').Select(x=>x.Split('=')).ToDictionary(x=>x[0],x=>x[1]);return "{\"token\":{\"address\":\""+q["address"]+"\"},\"pairAddress\":\""+q["pair"]+"\",\"pair\":{\"chainId\":\"56\"},\"simulationSuccess\":true,\"honeypotResult\":{\"isHoneypot\":false},\"simulationResult\":{\"buyTax\":1,\"sellTax\":"+N(AltTax)+"}}";}
    if(Rss!=null&&path=="/rss")return Rss;if(NewPools!=null&&path.EndsWith("/new_pools"))return NewPools;return "{}";
   }
  }
  public void Dispose(){PublicApi.Route=null;listener.Close();}
 }

 public partial class MainForm {
  static readonly string CA="0x"+new string('1',40),PoolA="0x"+new string('a',40),PoolB="0x"+new string('b',40);static readonly string Other="0x"+new string('9',40);const string Dex="pancakeswap",Manual_="Legado/manual";
  static int passed;
  static void Check(bool ok,string name){if(!ok)throw new Exception("FALHOU: "+name);passed++;}
  static bool Close(double a,double b){return Math.Abs(a-b)<=1e-12*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));} // JSON may change the last digit of a double
  static string State(MainForm f){return string.Join("|",f.books.Select(b=>b.Key+" "+b.Value.Cash.ToString("G12")+string.Join(",",b.Value.Positions.Select(p=>p.Address+" "+p.Qty.ToString("G12")+" "+p.Cost.ToString("G12")))+" "+b.Value.History.Count));}
  static string NewFolder(){string x=Path.Combine(Path.GetTempPath(),"bnb-resistencia-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(x);return x;}
  // Runs an async step to the end while the window keeps processing messages, like the real program.
  static void Wait(Task t){var clock=Stopwatch.StartNew();while(!t.IsCompleted){Application.DoEvents();Thread.Sleep(1);if(clock.Elapsed>TimeSpan.FromSeconds(60))throw new Exception("Etapa travou");}t.GetAwaiter().GetResult();}
  static string Fails(Func<Task> step){try{Wait(step());return null;}catch(Exception e){return e.Message;}}
  static Token Quote(string pair,double price,double? liquidity=50000,int age=0){return new Token{Address=CA,Symbol="TST",Name="Teste",Pair=pair,Dex=Dex,Source="DEX Screener (publico)",Price=price,Liquidity=liquidity,Volume=20000,Buys=50,Sells=10,Change=12,Age=500,MC=200000,Seen=DateTime.UtcNow.AddSeconds(-age)};}
  static Token Safe(Token t){t.Honey=t.CannotSell=t.Mint=t.Blacklist=0;t.BuyTax=t.SellTax=1;t.OwnerRisks=t.OwnerMissing="";t.Top=20;t.Dev=1;t.Creator="0x"+new string('3',40);t.SecuritySeen=DateTime.UtcNow;t.Permission=new PermissionProof{Address=t.Address,Seen=DateTime.UtcNow,HasCode=true};return t;}
  static MainForm Open(string data){PublicApi.ResetLimits();return new MainForm(true,data);}
  Position Hold(string wallet,double size=5){book=books[wallet];var t=Safe(Quote(PoolA,1));tokens[CA]=t;TrackQuotes(new[]{t});Check(BuyCore(t,size,"teste",null,wallet==Manual_?null:"Momentum"),"compra de preparo");return book.Positions[0];}
  void Pass(){Wait(Monitor());}
  IEnumerable<Observation> AllObservations(string name){return ObservationArchive.All(ArchivePath(name),books[name].Observations);}
  Trade LastSale(string wallet){return books[wallet].History.LastOrDefault(x=>x.Side=="Venda virtual");}
  const string W=PortfolioRules.Shared;
  bool InOther(Token t){bool bought=false;InBook("Agressivo",()=>{bought=BuyCore(Safe(t),5,"teste",null,"Momentum");});return bought;}

  static void ManualOrders(FakeNet net){
   net.Reserve=1e18;net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   Action<Action<MainForm>> manual=step=>{string data=NewFolder();using(var f=Open(data)){f.portfolioView.SelectedItem=Manual_;f.book=f.books[Manual_];f.thesis.Text="tese";f.tokens[CA]=f.selected=Quote(PoolA,1);step(f);}Directory.Delete(data,true);};
   manual(f=>{Check(Fails(f.Buy)==null&&f.book.Positions.Count==1&&f.book.Positions[0].EntryPair==PoolA,"compra manual limpa consulta o contrato e compra");});
   net.Owner="1";manual(f=>{var e=Fails(f.Buy);Check(e!=null&&e.Contains("hidden_owner")&&f.book.Positions.Count==0&&f.book.Cash==100,"poder critico do dono bloqueia compra manual");});net.Owner="0";
   Action<string> refused=why=>manual(f=>{var e=Fails(f.Buy);Check(e!=null&&e.Contains(why)&&f.book.Positions.Count==0&&f.book.Cash==100,"compra manual deve recusar ("+why+"): "+e);});
   net.OwnerFields=false;refused("hidden_owner");net.OwnerFields=true;net.Mint=null;refused("mint");net.Mint="0";net.Blacklist=null;refused("blacklist");net.Blacklist="0";net.CannotSell=null;refused("cannot_sell_all");net.CannotSell="0";
   net.SellTax="0.40";refused("Impostos acima de 5%");net.SellTax="0.01";net.Proxy=true;refused("proxy");net.Proxy=false;
   net.NoCode=true;refused("sem contrato na BNB Chain");net.NoCode=false;net.Reserve=null;refused("Aguardando confirmacao do contrato");net.Down.Add("publicnode");refused("Aguardando confirmacao do contrato");net.Down.Clear();net.Reserve=1e18;
   // Another token while a held position has no known value.
   net.Pools.Add(new FakePool{CA=Other,Pair=PoolB,Liquidity=0});
   Action<MainForm> holdOther=f=>{var q=Quote(PoolB,1);q.Address=Other;q.Symbol="OUT";Check(f.BuyCore(Safe(q),5,"outro"),"posicao de preparo");};
   manual(f=>{holdOther(f);var e=Fails(f.Buy);Check(e!=null&&e.Contains("OUT esta sem avaliacao, com liquidez suspeita")&&f.book.Positions.Count==1,"compra manual de outro token durante a investigacao: "+e);});
   net.Pools[1].Liquidity=null;manual(f=>{holdOther(f);var e=Fails(f.Buy);Check(e!=null&&e.Contains("sem avaliacao")&&f.book.Positions.Count==1,"posicao sem dado bloqueia a compra manual: "+e);});
   net.Pools[1].Liquidity=50000;manual(f=>{holdOther(f);var e=Fails(f.Buy);Check(e==null&&f.book.Positions.Count==2,"posicao sem cotacao recente e renovada antes da compra: "+e);});net.Pools.RemoveAt(1);
   net.Down.Add("goplus");refused("GoPlus");net.Down.Clear(); // Honeypot.is alone answers "safe" here
   // The renewal fails while a good quote from a moment ago is still stored.
   foreach(var broken in new[]{net.Down,net.Broken,net.Garbage,net.Limited})manual(f=>{PublicApi.AuditSecurity(f.selected);PublicApi.AuditPermissions(f.selected);broken.Add("dexscreener");var e=Fails(f.Buy);broken.Clear();Check(Timely(f.tokens[CA],12)&&e!=null&&e.Contains("nao foi renovada")&&f.book.Positions.Count==0,"renovacao falhou com cotacao recente: "+e);
    f.Hold(Manual_);f.RenderBook();f.positions.ClearSelection();f.positions.Rows[0].Selected=true;broken.Add("dexscreener");PublicApi.ResetLimits();e=Fails(()=>f.SellSelected(1));broken.Clear();Check(e!=null&&e.Contains("renovada")&&f.book.Positions.Count==1,"venda manual exige renovacao: "+e);});
   foreach(double? bad in new double?[]{0,-5,null}){net.Pools[0].Liquidity=bad;refused("nao foi renovada");}net.Pools[0].Liquidity=50000;
   manual(f=>{f.book.Cash=90;var e=Fails(f.Buy);Check(e!=null&&e.Contains("divergencia")&&f.book.Positions.Count==0,"carteira manual divergente nao compra: "+e);});
   net.Mint="1";manual(f=>{Check(Fails(f.Buy)!=null&&f.book.Positions.Count==0,"mint bloqueia compra manual");});net.Mint="0";
   net.SellTax=null;net.Down.Add("honeypot");manual(f=>{var e=Fails(f.Buy);Check(e!=null&&e.Contains("Impostos")&&f.book.Positions.Count==0,"imposto desconhecido bloqueia compra manual");});net.SellTax="0.01";net.Down.Clear();
   net.Down.Add("goplus");net.Down.Add("honeypot");manual(f=>{Check(Fails(f.Buy)!=null&&f.book.Positions.Count==0,"sem auditoria nao ha compra manual");});net.Down.Clear();
   // The scanner moves the token to another pool while the order waits for the network.
   manual(f=>{f.selected.Seen=f.selected.Seen.AddSeconds(-2);Task order;lock(net.Pools){order=f.Buy();f.Merge(Quote(PoolB,5));}var e=Fails(()=>order);Check(e!=null&&e.Contains("par escolhido")&&f.book.Positions.Count==0,"troca de pool durante a compra cancela a ordem: "+e);});
   // The server only answers after F12: on a busy computer the whole order could finish before it.
   manual(f=>{Task order;lock(net.Pools){order=f.Buy();f.Emergency();}var e=Fails(()=>order);Check(e!=null&&e.Contains("F12")&&f.book.Positions.Count==0&&f.book.Cash==100,"F12 cancela compra manual em andamento");});
   Action<MainForm> pick=f=>{f.RenderBook();f.positions.ClearSelection();f.positions.Rows[0].Selected=true;};
   manual(f=>{f.Hold(Manual_);pick(f);Task order;lock(net.Pools){order=f.SellSelected(1);f.Emergency();}var e=Fails(()=>order);Check(e!=null&&e.Contains("F12")&&f.book.Positions.Count==1,"F12 cancela venda manual em andamento: "+e+", posicoes "+f.book.Positions.Count);});
   net.SellTax=null;net.Down.Add("honeypot");
   manual(f=>{var p=f.Hold(Manual_);p.LastSellTax=null;f.tokens[CA].SellTax=null;double cash=f.book.Cash;pick(f);var e=Fails(()=>f.SellSelected(1));Check(e!=null&&e.Contains("Imposto")&&f.book.Cash==cash&&f.book.Positions.Count==1,"venda com imposto desconhecido e recusada");
    f.SellCore(p,f.tokens[CA],1,"direto",true);Check(f.book.Positions.Count==1,"venda interna tambem recusa imposto desconhecido");});
   net.SellTax="0.01";net.Down.Clear();
   manual(f=>{f.Hold(Manual_);pick(f);Check(Fails(()=>f.SellSelected(.5))==null&&f.book.Positions.Count==1&&f.book.Positions[0].Partial,"venda manual parcial");pick(f);Check(Fails(()=>f.SellSelected(1))==null&&f.book.Positions.Count==0&&BookIssue(f.book,100)==null,"venda manual total concilia");});
   net.ResetChain();net.Pools.Clear();
  }

  static void Volume(){
   // 5s readings with stable volume, then a collapse. The growth shown must be the current one on the very next reading.
   var start=DateTime.UtcNow.AddMinutes(-3);Token last=null;Func<int,double,Token> next=(second,volume)=>{var t=Quote(PoolA,1);t.Seen=start.AddSeconds(second);t.Volume=volume;if(last!=null)t.CarryVolume(last);return last=t;};
   for(int s=0;s<=60;s+=5)next(s,1000+s*10);Check(last.VolumeGrowth>0,"volume crescente");
   next(65,200);Check(last.VolumeGrowth<-50,"queda de volume aparece na leitura seguinte");
   var none=Quote(PoolA,1);none.Seen=last.Seen.AddSeconds(5);none.Volume=null;none.CarryVolume(last);Check(!none.VolumeGrowth.HasValue,"volume ausente nao herda crescimento");
   var moved=Quote(PoolB,1);moved.Seen=last.Seen.AddSeconds(5);moved.CarryVolume(last);Check(!moved.VolumeGrowth.HasValue,"outro par nao herda crescimento");
   next(65+400,900);Check(!last.VolumeGrowth.HasValue,"base com mais de 5 min nao vale");
  }

  static void Taxes(FakeNet net){
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   string data=NewFolder();using(var f=Open(data)){
    var p=f.Hold(W);p.LastSellTax=1;f.tokens[CA].SellTax=null;net.SellTax="0.03";
    Check(f.PositionQuote(p).FallbackSellTax==1,"usa ultimo imposto enquanto falta o atual");
    Wait(f.RenewExits());Check(net.Count("goplus")>0&&!f.PositionQuote(p).FallbackSellTax.HasValue&&f.PositionQuote(p).EffectiveSellTax==3,"imposto e renovado mesmo com o fallback ativo");
    f.exitProof.Clear();f.exitRetries.Clear();net.Down.Add("goplus");net.AltTax=4;Wait(f.RenewExits());Check(f.PositionQuote(p).EffectiveSellTax==4,"GoPlus fora: segunda fonte renova o imposto: "+f.PositionQuote(p).EffectiveSellTax+" "+PublicApi.HoneyReady(false)+" "+f.logs.Text);net.Down.Clear();
   }Directory.Delete(data,true);
   // Sell tax rising while the position is open.
   foreach(var c in new[]{new{Tax="0.30",Why="Stop loss"},new{Tax="0.60",Why="Alerta contrato"}}){
    data=NewFolder();using(var f=Open(data)){f.Hold(W);f.tokens[CA].SecuritySeen=DateTime.UtcNow.AddMinutes(-4.5);net.SellTax=c.Tax;f.Pass();Check(f.books[W].Positions.Count==1,"preco estavel mantem posicao");Wait(f.RenewExits());f.Pass();
     Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains(c.Why)&&f.LastSale(W).Pnl<0,"imposto de venda subiu para "+c.Tax+": "+c.Why);}Directory.Delete(data,true);}
   net.SellTax="0.01";net.Pools.Clear();
  }

  static void Outages(FakeNet net){
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   foreach(var mode in new[]{"offline","dex 503","dex resposta cortada","dex 429"}){
    string data=NewFolder();using(var f=Open(data)){
     f.Hold(W);double cash=f.books[W].Cash;var set=mode=="offline"?net.Down:mode=="dex 503"?net.Broken:mode=="dex 429"?net.Limited:net.Garbage;set.Add(mode=="offline"?"*":"dexscreener");net.Refuse=mode=="offline";
     pool.Price=.2;foreach(var t in f.tokens.Values.Concat(f.trackedQuotes.Values))t.Seen=DateTime.UtcNow.AddSeconds(-30);
     int before=net.Count("dexscreener");for(int i=0;i<4;i++)f.Pass();
     Check(f.books[W].Positions.Count==1&&f.books[W].Cash==cash&&!f.storageFault&&f.monitorFailures>=4,mode+": nenhuma venda inventada");
     f.InBook(W,()=>Check(f.RiskStop()!=null&&f.RiskStop().StartsWith("Risco desconhecido"),mode+": entradas bloqueadas sem preco"));Check(f.monitorState.Text.Contains("SEM PRECO"),mode+": posicao sem preco visivel");
     if(mode=="dex 429")Check(net.Count("dexscreener")-before==1,"429: nao insiste durante a pausa");
     string scan=Fails(f.Scan);Check(scan==null&&f.scanFailed&&!f.busy,mode+": ciclo falha sem travar");
     set.Clear();net.Refuse=false;PublicApi.ResetLimits();f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Stop loss"),mode+": ao voltar, o stop dispara com preco real");
     Check(BookIssue(f.books[W],300)==null,mode+": carteira concilia");
    }Directory.Delete(data,true);pool.Price=1;
   }
   // GoPlus and the alternative down: stop loss uses the last confirmed tax.
   string d2=NewFolder();using(var f=Open(d2)){f.Hold(W);f.Pass();f.tokens[CA].SecuritySeen=DateTime.UtcNow.AddMinutes(-20);net.Down.Add("goplus");net.Down.Add("honeypot");pool.Price=.3;Wait(f.RenewExits());f.Pass();
    Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("ultimo imposto conhecido"),"GoPlus fora: stop funciona e fica identificado");net.Down.Clear();pool.Price=1;}Directory.Delete(d2,true);
   // RPC down never becomes approval.
   net.Down.Add("publicnode");var x=Safe(Quote(PoolA,1));PublicApi.Investigate(x);PublicApi.Migration(x);PublicApi.AuditPermissions(x);Check(EvidenceResearch.ChainGate(x)!=null&&!x.Migrated.HasValue&&!x.Permission.Paused.HasValue&&!x.CreatorOverlap.HasValue,"RPC fora: dado fica ND e bloqueia entrada");net.Down.Clear();
   net.OwnerFields=false;var o=PublicApi.AuditSecurity(Quote(PoolA,1));o.Top=20;Check(o.OwnerMissing!=""&&PaperProfile.SecurityGate(o,45,10).Contains("hidden_owner"),"poder do dono ausente na resposta nao vira seguro");net.OwnerFields=true;
   // Pause rules.
   var now=DateTime.UtcNow;var pause=new LimitPause();pause.Hit(now,0);Check(!pause.Ready(now.AddSeconds(9))&&pause.Ready(now.AddSeconds(10)),"429 sem prazo: 10s");pause.Hit(now.AddSeconds(11),0);Check(!pause.Ready(now.AddSeconds(30))&&pause.Ready(now.AddSeconds(31)),"429 repetido dobra a espera");pause.Hit(now.AddSeconds(40),90);Check(!pause.Ready(now.AddSeconds(129))&&pause.Ready(now.AddSeconds(130)),"Retry-After respeitado");
   net.Pools.Clear();
  }

  void Zeros(){Pass();Pass();foreach(var e in emptyPools.Values)e.First=e.First.AddSeconds(-12);Pass();}
  void Ask(){foreach(var e in emptyPools.Values)e.Checked=DateTime.MinValue;Wait(ConfirmEmpty());}
  static void Liquidity(FakeNet net){
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();
   using(var f=Open(data)){var p=f.Hold(W);
    foreach(double? unknown in new double?[]{null,-1}){pool.Liquidity=unknown;for(int i=0;i<4;i++)f.Pass();Check(f.books[W].Positions.Count==1&&f.emptyPools.Count==0,"liquidez ausente ou negativa nao e prova de perda");}
    pool.Liquidity=0;f.Pass();Check(f.PositionQuote(p)==null&&!f.MarkValue(p).HasValue,"cotacao positiva anterior deixa de valer na primeira leitura zerada");
    Check(f.monitorState.Text.Contains("LIQUIDEZ SUSPEITA"),"posicao suspeita visivel");f.InBook(W,()=>Check(f.RiskStop().StartsWith("Risco desconhecido"),"suspeita bloqueia entradas da carteira"));
    Check(!f.InOther(Quote(PoolA,1)),"suspeita bloqueia o mesmo contrato em outra carteira");
    f.Zeros();Check(f.books[W].Positions.Count==1,"tres leituras zeradas da mesma fonte nao encerram");
    f.Ask();f.Pass();Check(f.books[W].Positions.Count==1&&f.monitorState.Text.Contains("sem confirmacao"),"RPC sem resposta: continua ND");
    net.Reserve=9e17;f.Ask();f.Pass();Check(f.books[W].Positions.Count==1&&f.monitorState.Text.Contains("divergem"),"zerada em uma fonte e com saldo na outra: continua ND");
    net.Reserve=0;net.ChainLag=90;f.Ask();f.Pass();Check(f.books[W].Positions.Count==1&&f.monitorState.Text.Contains("mais de 60s"),"bloco atrasado em 90s nao confirma");net.ChainLag=0;
    net.Other=9e17;f.Ask();f.Pass();Check(f.books[W].Positions.Count==1&&f.monitorState.Text.Contains("nos da BNB Chain divergem"),"nos divergentes: continua ND");net.Other=null;
    net.Down.Add("bnbchain");net.Down.Add("nodereal");f.Ask();f.Pass();Check(f.books[W].Positions.Count==1&&f.monitorState.Text.Contains("so um no"),"um no so nao confirma a perda");net.Down.Clear();
    Check(f.frames.Last().Rows.Any(r=>r.Pair==PoolA&&r.Suspect&&!r.Blocked),"replay registra a suspeita");
    // Zero, unknown, zero, unknown... never three in a row, even with the chain confirming.
    f.Ask();foreach(var e in f.emptyPools.Values){e.Count=0;}
    foreach(double? gap in new double?[]{null,-1})for(int i=0;i<4;i++){pool.Liquidity=0;f.Pass();foreach(var e in f.emptyPools.Values)e.First=e.First.AddSeconds(-12);pool.Liquidity=gap;f.Pass();}Check(f.books[W].Positions.Count==1,"zero intercalado com ND nao encerra");
    net.Pools.Clear();pool.Liquidity=0;for(int i=0;i<4;i++){net.Pools.Add(pool);f.Pass();net.Pools.Clear();f.Pass();}Check(f.books[W].Positions.Count==1,"zero intercalado com par ausente nao encerra");net.Pools.Add(pool);
    Action expire=()=>{foreach(var e in f.emptyPools.Values)e.Proof.Seen=DateTime.UtcNow.AddSeconds(-61);};expire();f.Zeros();Check(f.books[W].Positions.Count==1,"confirmacao antiga nao vale");
    f.Ask();f.Pass();
    var sale=f.LastSale(W);Check(f.books[W].Positions.Count==0&&sale.Amount==0&&Math.Abs(sale.Pnl.Value+5)<1e-9&&sale.Thesis.Contains("liquidez zerada"),"perda total so com leituras seguidas e saldo zerado na BNB Chain");Check(BookIssue(f.books[W],300)==null,"perda total concilia");
    Check(f.frames.Last().Rows.Any(r=>r.Pair==PoolA&&r.Blocked&&!r.Suspect),"replay recebe a mesma perda");
   }Directory.Delete(data,true);net.Reserve=null;
   // Third node replaces one that is down. Zero, residual and unknown balances are different answers.
   Func<PoolProof> ask=()=>{PublicApi.ResetLimits();return PublicApi.PoolReserve(Quote(PoolA,1));};
   net.Reserve=0;net.Down.Add("bnbchain");var proof=ask();Check(proof.Empty==true&&!proof.Residual,"terceiro no completa a confirmacao");net.Down.Clear();
   foreach(int places in new[]{6,8,18}){net.Quote=FakeNet.Usdt;net.Decimals=places;double one=Math.Pow(10,places);
    net.Reserve=.4*one;proof=ask();Check(proof.Empty==true&&proof.Residual,places+" casas: 0,40 e residual");net.Reserve=.6*one;proof=ask();Check(proof.Empty==false,places+" casas: 0,60 e saldo");
    net.Quote=Other;net.Reserve=900;proof=ask();Check(!proof.Empty.HasValue&&proof.Issue.Contains("sem referencia"),places+" casas: token desconhecido com saldo minimo fica ND");net.Reserve=0;Check(ask().Empty==true,places+" casas: zero exato vale para qualquer token");}
   net.Quote=FakeNet.Usdt;net.Decimals=null;net.Reserve=1000;Check(!ask().Empty.HasValue,"casas decimais desconhecidas: ND");net.NoCode=true;net.Reserve=0;Check(!ask().Empty.HasValue,"pool sem contrato: ND");net.ResetChain();
   // Price and liquidity both gone: starts the investigation, never becomes a quote.
   data=NewFolder();foreach(double gone in new[]{0d,double.NaN}){using(var f=Open(data)){f.Hold(W);var p=f.books[W].Positions[0];pool.Price=gone;pool.Liquidity=0;f.Pass();Check(f.SuspectPool(p)!=null&&f.PositionQuote(p)==null&&!f.trackedQuotes.Values.Any(q=>!(q.Price>0)),"preco e liquidez zerados abrem investigacao");
     f.Zeros();Check(f.books[W].Positions.Count==1,"sem preco e sem confirmacao: continua aberta");net.Reserve=0;f.Ask();f.Pass();var sale=f.LastSale(W);Check(f.books[W].Positions.Count==0&&sale.Amount==0&&sale.Thesis.Contains("saldo zero confirmado por dois nos")&&BookIssue(f.books[W],300)==null,"sem preco, com confirmacao: perda total");
     Check(f.frames.Last().Rows.Any(q=>q.Pair==PoolA&&q.Blocked),"replay recebe a perda sem preco");}net.ResetChain();pool.Price=1;pool.Liquidity=50000;Directory.Delete(data,true);data=NewFolder();}
   // Same rule in the replay: a suspect row hides the price, only the confirmed one closes.
   var start=DateTime.UtcNow.AddMinutes(-20);int second=0;var shots=new List<MarketFrame>();
   Func<double,MarketSample> shot=price=>{second+=5;var x=new MarketSample{Address=CA,Symbol="TST",Pair=PoolA,Dex=Dex,Price=price,Liquidity=50000,Volume=20000,Buys=50+second,Sells=10,Opportunity=80,BuyTax=1,SellTax=1,Setup="Momentum",Profile="Agressivo",MaxMinutes=120,Seen=start.AddSeconds(second)};x.Eligible.Add(W);shots.Add(new MarketFrame{Time=x.Seen,Tick=second>5,Schema=ReplayEngine.Schema,Rows={x}});return x;};
   for(int i=0;i<4;i++)shot(1);for(int i=0;i<3;i++){var x=shot(.1);x.Suspect=true;x.Liquidity=0;}
   var held=ReplayEngine.Run(shots,W,"teste",new ReplaySettings());Check(held.Filled==1&&held.Open==1&&held.Closed==0&&!held.Complete,"replay: suspeita nao vende nem avalia");
   {var x=shot(.1);x.Blocked=x.Alert=true;x.Liquidity=0;}var lost=ReplayEngine.Run(shots,W,"teste",new ReplaySettings());Check(lost.Closed==1&&Math.Abs(lost.Pnl+5)<1e-9,"replay: perda confirmada encerra a zero");
   data=NewFolder();using(var f=Open(data)){f.Hold(W);pool.Liquidity=0;f.Pass();f.Pass();pool.Liquidity=50000;f.Pass();Check(f.emptyPools.Count==0&&f.books[W].Positions.Count==1,"liquidez de volta reinicia a contagem");
    pool.Liquidity=1000;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Liquidez caiu"),"queda de 98% da liquidez encerra com impacto");}Directory.Delete(data,true);
   // Two pools of the same contract: the position only listens to its own.
   data=NewFolder();pool.Liquidity=50000;var other=new FakePool{CA=CA,Pair=PoolB,Price=.05,Liquidity=900000};net.Pools.Add(other);
   using(var f=Open(data)){f.Hold(W);f.Pass();Wait(f.Scan());f.Pass();Check(f.tokens[CA].Pair==PoolB,"scanner escolheu o pool maior");Check(f.books[W].Positions.Count==1,"preco do outro pool nao vende a posicao");pool.Price=.4;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Pair==PoolA,"saida usa o pool da entrada");}Directory.Delete(data,true);
   net.Pools.Clear();
  }

  static void Storage(FakeNet net){
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);
   foreach(var damage in new[]{"cortado","zerado","vazio","ausente"}){
    string data=NewFolder(),path;using(var f=Open(data)){f.Hold(W);f.SaveBook();path=f.BookPath(W);}
    var good=File.ReadAllBytes(path);if(damage=="ausente")File.Delete(path);else File.WriteAllBytes(path,damage=="cortado"?good.Take(good.Length/2).ToArray():damage=="zerado"?new byte[good.Length]:new byte[0]);
    using(var f=Open(data)){var b=f.books[W];Check(!f.storageFault&&b.Positions.Count==1&&BookIssue(b,300)==null&&f.recoveries.Count==1,"arquivo "+damage+": carteira recuperada da copia");Check(Directory.GetFiles(data,"*.corrompido-*").Length==(damage=="ausente"?0:1),"arquivo "+damage+": original guardado");}
    using(var f=Open(data))Check(f.recoveries.Count==0&&f.books[W].Positions.Count==1,"arquivo "+damage+": proxima abertura normal");Directory.Delete(data,true);
   }
   string d=NewFolder(),main;using(var f=Open(d)){f.Hold(W);f.SaveBook();main=f.BookPath(W);}
   File.WriteAllText(main,"x");File.WriteAllText(main+".bak","x");using(var f=Open(d))Check(!f.storageFault&&f.books[W].Positions.Count==1,"copia diaria recupera quando a recente tambem falha");
   foreach(var x in Directory.GetFiles(Path.Combine(d,"backups")))File.Delete(x);File.WriteAllText(main,"x");File.WriteAllText(main+".bak","x");
   using(var f=Open(d)){f.storageNext=DateTime.MinValue;f.RetryStorage();f.SaveAll();Check(f.storageFault&&File.ReadAllText(main)=="x","sem copia legivel: bloqueia e nao sobrescreve");}Directory.Delete(d,true);
   // Main file gone and every copy damaged: never a new wallet in place of the old one.
   foreach(var wallet in new[]{W,Manual_}){d=NewFolder();using(var f=Open(d)){f.Hold(wallet);f.SaveBook();main=f.BookPath(wallet);}
    File.Delete(main);File.WriteAllText(main+".bak","x");foreach(var x in Directory.GetFiles(Path.Combine(d,"backups"),Path.GetFileNameWithoutExtension(main)+"-????????.json"))File.WriteAllText(x,"x");
    using(var f=Open(d)){Check(f.storageFault&&f.storageIssue.Contains("nenhuma copia legivel"),"tudo ilegivel: bloqueia "+wallet);f.storageNext=DateTime.MinValue;f.RetryStorage();f.SaveAll();}Check(!File.Exists(main)&&File.ReadAllText(main+".bak")=="x","tudo ilegivel: nada e recriado nem sobrescrito");
    File.Delete(main+".bak");Directory.Delete(Path.Combine(d,"backups"),true);using(var f=Open(d))Check(!f.storageFault&&f.books[wallet].Positions.Count==1&&f.books[wallet].History.Count==1&&File.Exists(main),"so com o diario financeiro inteiro: a carteira volta por ele, nunca zerada: "+f.storageIssue);
    foreach(var x in Directory.GetFiles(d,Path.GetFileName(main)+"*"))File.Delete(x);if(Directory.Exists(Path.Combine(d,"backups")))Directory.Delete(Path.Combine(d,"backups"),true);using(var f=Open(d))Check(!f.storageFault&&f.books[wallet].History.Count==0,"sem vestigios: instalacao nova");Directory.Delete(d,true);}
   // The newest copy wins, whichever it is, even when file times say otherwise.
   foreach(bool daily in new[]{true,false}){d=NewFolder();string older,newer;using(var f=Open(d)){f.Hold(W);main=f.BookPath(W);older=File.ReadAllText(main);f.SellCore(f.book.Positions[0],f.tokens[CA],1,"teste",true);newer=File.ReadAllText(main);}
    string copy=Directory.GetFiles(Path.Combine(d,"backups"),Path.GetFileNameWithoutExtension(main)+"-????????.json").Single();File.WriteAllText(main,"x");File.WriteAllText(copy,daily?newer:older);File.WriteAllText(main+".bak",daily?older:newer);
    File.SetLastWriteTimeUtc(daily?copy:main+".bak",DateTime.UtcNow.AddDays(-1));using(var f=Open(d))Check(!f.storageFault&&f.books[W].History.Count==2&&f.books[W].Positions.Count==0,"recupera a copia mais nova ("+(daily?"diaria":"bak")+")");Directory.Delete(d,true);}
   // Copies saved by builds without a revision number are ordered by file time.
   d=NewFolder();using(var f=Open(d)){main=f.BookPath("Agressivo");Directory.CreateDirectory(f.BackupFolder());string copy=Path.Combine(f.BackupFolder(),Path.GetFileNameWithoutExtension(main)+"-20260101.json"),old=OldBooks.All.First(x=>x[0]=="515"&&x[1]=="Agressivo")[3];
    File.WriteAllText(main+".bak",f.js.Serialize(new Book()).Replace("\"Revision\":0,",""));File.SetLastWriteTimeUtc(main+".bak",DateTime.UtcNow.AddDays(-2));File.WriteAllText(copy,old);}using(var f=Open(d))Check(!f.storageFault&&f.books["Agressivo"].History.Count==7,"copias sem revisao: vale a data do arquivo");Directory.Delete(d,true);
   // The daily copy fails once and is tried again in the same session.
   d=NewFolder();using(var f=Open(d)){File.WriteAllText(f.BackupFolder(),"");f.Hold(W);Check(!f.storageFault&&f.dailyCopies.Count==0,"falha na copia diaria nao afeta a carteira nem conta como feita");File.Delete(f.BackupFolder());f.SaveBook();Check(!Directory.Exists(f.BackupFolder()),"espera 1 min antes de tentar de novo");
    f.dailyRetry.Clear();f.SaveBook();var made=Directory.GetFiles(f.BackupFolder());Check(made.Length==1&&File.ReadAllText(made[0])==File.ReadAllText(f.BookPath(W)),"copia diaria refeita na mesma sessao");}Directory.Delete(d,true);
   // Replay file.
   d=NewFolder();using(var f=Open(d)){f.Hold(W);f.Pass();f.Pass();main=f.FramesPath();}Check(File.ReadLines(main).Count()==2,"capturas gravadas");File.AppendAllText(main,"{\"Time\":\"cort");
   using(var f=Open(d)){Check(!f.storageFault&&f.frames.Count==2&&File.Exists(main+".corrompido"),"captura cortada e ignorada");File.Delete(main);Directory.CreateDirectory(main);pool.Price=.3;f.Pass();Check(!f.storageFault&&f.replayIssue!=null&&f.books[W].Positions.Count==0,"replay sem gravar nao impede o stop");pool.Price=1;}Directory.Delete(d,true);
   // Observation archive.
   d=NewFolder();using(var f=Open(d)){f.book=f.books[W];string root=f.ArchivePath(W);var old=DateTime.UtcNow.AddHours(-5);Directory.CreateDirectory(root);string file=Path.Combine(root,old.ToString("yyyyMMdd-HH",CultureInfo.InvariantCulture)+".ndjson");File.WriteAllText(file,"{\"Address\":\"0x\",}}cortado\n");
    f.book.Observations.Add(new Observation{Address=CA,Time=old,Price=1});f.SaveBook();Check(!f.storageFault&&f.book.Observations.Count==0&&f.AllObservations(W).Count()==1&&File.Exists(file+".corrompido"),"linha ruim no arquivo de observacoes nao bloqueia a carteira");}Directory.Delete(d,true);
   // Disk failure while running: the sale stays in memory and is written when the disk returns.
   d=NewFolder();using(var f=Open(d)){f.Hold(W);main=f.BookPath(W);string aside=d+"-fora";Directory.Move(d,aside);File.WriteAllText(d,"");pool.Price=.3;f.Pass();Check(f.storageFault&&f.storageRetry&&f.books[W].Positions.Count==0,"falha de disco detectada");f.RetryStorage();Check(f.storageFault,"espera antes de tentar de novo");
    f.storageNext=DateTime.MinValue;f.RetryStorage();Check(f.storageFault,"disco ainda fora");File.Delete(d);Directory.Move(aside,d);f.storageNext=DateTime.MinValue;f.RetryStorage();Check(!f.storageFault&&!f.autoPaper.Checked,"disco voltou: grava e mantem compras pausadas");pool.Price=1;}
   using(var f=Open(d))Check(f.books[W].Positions.Count==0&&f.books[W].History.Count==2&&BookIssue(f.books[W],300)==null,"venda feita durante a falha foi preservada");Directory.Delete(d,true);
   // Settings survive a cut file.
   d=NewFolder();using(var f=Open(d)){f.amount.Value=7;f.amount.Value=8;main=f.SettingsFile();}File.WriteAllText(main,"{\"Mode\"");using(var f=Open(d))Check(!f.storageFault&&f.amount.Value==7,"preferencias recuperadas da copia");Directory.Delete(d,true);
   net.Pools.Clear();
  }

  static void Consistency(){
   string data=NewFolder();using(var f=Open(data)){
    var p=f.Hold(W);var ser=f.js;Func<Book> copy=()=>ser.Deserialize<Book>(ser.Serialize(f.books[W]));Check(BookIssue(copy(),300)==null,"livro integro");
    f.SellCore(p,f.tokens[CA],.5,"parcial",true);Check(BookIssue(copy(),300)==null,"livro integro apos venda parcial");
    var b=copy();b.Cash+=1;Check(BookIssue(b,300).StartsWith("Caixa"),"caixa alterado");b=copy();b.Positions[0].Cost+=1;Check(BookIssue(b,300).Contains("difere"),"custo alterado");b=copy();b.Positions[0].Proceeds=0;Check(BookIssue(b,300).Contains("difere"),"recebido alterado");
    b=copy();b.Positions.Clear();Check(BookIssue(b,300).Contains("sem posicao"),"posicao perdida");b=copy();b.History[0].Address=PoolB;Check(BookIssue(b,300)!=null,"venda sem compra");
    f.SellCore(p,f.tokens[CA],1,"total",true);Check(BookIssue(copy(),300)==null,"livro integro apos fechar");b=copy();b.History.Last().OutcomePnl+=1;Check(BookIssue(b,300).StartsWith("Resultado"),"resultado alterado");b=copy();b.Positions.Add(p);Check(BookIssue(b,300).Contains("sem compra"),"posicao fantasma");
   }Directory.Delete(data,true);
   // Files written by the real old builds load clean, and a change in any of them is noticed.
   foreach(var old in OldBooks.All){data=NewFolder();File.WriteAllText(Path.Combine(data,old[2]),old[3]);
    using(var f=Open(data)){var b=f.books[old[1]];string tag="build "+old[0]+" "+old[1];Check(!f.storageFault&&f.recoveries.Count==0&&b.History.Count==7&&b.Positions.Count==1&&b.Legacy==null&&BookIssue(b,100)==null,tag+": arquivo integro aceito");
     f.book=b;f.SaveBook();b.Positions[0].Cost+=1;Check(BookIssue(b,100)!=null,tag+": custo alterado");b.Positions[0].Cost-=1;b.History[0].Amount+=1;Check(BookIssue(b,100)!=null,tag+": compra alterada");}
    using(var f=Open(data))Check(f.recoveries.Count==0&&f.books[old[1]].History.Count==7,"build "+old[0]+": regravado e reaberto");Directory.Delete(data,true);}
   // History from before build 501, incomplete, followed by current trades.
   Func<string,string,double,double?,double?,string,Trade> op=(side,symbol,value,pnl,total,address)=>new Trade{Side=side+" virtual",Symbol=symbol,Amount=value,Pnl=pnl,OutcomePnl=total,Address=address};
   Func<Book> mixed=()=>{var b=new Book{Cash=100};b.History.Add(op("Compra","OLD",10,null,null,null));b.History.Add(op("Venda","OLD",12,null,null,null));b.History.Add(op("Compra","TST",5,null,null,null));b.History.Add(op("Venda","TST",6,1,1,CA));
    b.History.Add(op("Compra","NEW",5,null,null,PoolB));b.History.Last().Engine="V7.3";b.Positions.Add(new Position{Address=PoolB,Symbol="NEW",Cost=5,InitialCost=5,Qty=5});b.Cash=100-10+12-5+6-5;return b;};
   var mix=mixed();Check(BookIssue(mix,100)==null,"historico antigo incompleto e aceito: "+BookIssue(mix,100));
   mix=mixed();mix.Positions[0].Cost=4;Check(BookIssue(mix,100).Contains("difere"),"operacao nova inconsistente aparece apesar do historico antigo");mix=mixed();mix.Positions.Clear();Check(BookIssue(mix,100).Contains("sem posicao"),"posicao nova perdida aparece");
   mix=mixed();mix.Positions[0].Address=PoolA;Check(BookIssue(mix,100).Contains("sem compra"),"posicao sem compra aparece");mix=mixed();mix.History.Last().Address=null;Check(BookIssue(mix,100).Contains("sem contrato"),"operacao atual incompleta nao passa por antiga");
   mix=mixed();var again=op("Venda","TST",6,1,1,CA);mix.History.Add(again);mix.Cash+=6;Check(BookIssue(mix,100).Contains("sem compra"),"venda repetida apos o trecho antigo aparece");
   // Same ticker, other contract: the old incomplete trades of TST must not hide problems of the current TST.
   Func<Book> twin=()=>{var b=mixed();b.History.Last().Symbol="TST";b.Positions[0].Symbol="TST";b.Positions[0].Engine="V7.3";return b;};
   mix=twin();Check(BookIssue(mix,100)==null,"ticker repetido, livro integro: "+BookIssue(mix,100));mix.Positions[0].Cost=4;Check(BookIssue(mix,100).Contains("difere"),"ticker repetido: custo alterado aparece");mix=twin();mix.Positions[0].Address=PoolA;Check(BookIssue(mix,100).Contains("sem compra"),"ticker repetido: posicao sem compra aparece");
   mix=twin();again=op("Venda","TST",6,1,1,PoolA);again.Engine="V7.3";mix.History.Add(again);mix.Cash+=6;Check(BookIssue(mix,100).Contains("sem compra"),"ticker repetido: venda atual sem compra aparece");
   // Cash gap with complete trades after the incomplete ones: may be recent, so nothing is accepted on its own.
   data=NewFolder();using(var f=Open(data)){mix=mixed();mix.Cash+=3;f.books[Manual_]=f.book=mix;f.SaveBook();}
   using(var f=Open(data)){var b=f.books[Manual_];Check(b.Legacy==null&&BookIssue(b,100).StartsWith("Caixa")&&f.legacyPending.Count==1&&f.recoveries.Count==1,"diferenca que pode ser recente nao e absorvida");
    f.AcceptLegacy(Manual_,b,f.legacyPending[Manual_],"aceito pelo usuario");Check(BookIssue(b,100)==null&&Close(b.Legacy.Cash,3)&&b.Legacy.Later==2&&b.Legacy.Incomplete==3,"aceite registrado");f.book=b;f.SaveBook();}
   using(var f=Open(data)){var b=f.books[Manual_];Check(f.recoveries.Count==0&&f.legacyPending.Count==0&&b.Legacy.Accepted=="aceito pelo usuario"&&BookIssue(b,100)==null,"registro do aceite sobrevive ao reinicio");f.book=b;b.Cash+=1;f.SaveBook();}
   using(var f=Open(data))Check(f.legacyPending.Count==0&&BookIssue(f.books[Manual_],100).StartsWith("Caixa"),"diferenca nova aparece apos o aceite");Directory.Delete(data,true);
   // Nothing after the incomplete stretch: the gap can only be old.
   data=NewFolder();using(var f=Open(data)){mix=new Book{Cash=107};mix.History.Add(op("Compra","OLD",10,null,null,null));mix.History.Add(op("Venda","OLD",12,null,null,null));f.books[Manual_]=f.book=mix;f.SaveBook();}
   using(var f=Open(data)){var b=f.books[Manual_];Check(Close(b.Legacy.Cash,5)&&b.Legacy.Accepted.StartsWith("automatico")&&BookIssue(b,100)==null&&f.recoveries.Count==1,"diferenca certamente antiga e registrada");}Directory.Delete(data,true);
   // Position crossing midnight: the loss belongs to the local day of the sale.
   data=NewFolder();using(var f=Open(data)){var p=f.Hold(W,15);p.Created=p.Created.AddDays(-1);f.book.History[0].Time=DateTime.Now.AddDays(-1);f.tokens[CA].Price=.1;f.SaveBook();}
   using(var f=Open(data)){f.book=f.books[W];var p=f.book.Positions.Single();Check(!f.DailyHalt()||f.OpenLoss()<0,"abre com posicao de ontem");var t=Safe(Quote(PoolA,.1));f.tokens[CA]=t;f.TrackQuotes(new[]{t});f.ManageExits();Check(f.book.Positions.Count==0&&f.DailyHalt(),"perda de hoje trava o dia");
    foreach(var h in f.book.History)h.Time=h.Time.AddDays(-1);Check(!f.DailyHalt(),"perda de ontem nao trava hoje");}Directory.Delete(data,true);
  }

  // Watch, independent queue, fill, partial take profit and trailing, all through the real 5s monitor.
  static void Automatic(FakeNet net){
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();
   using(var f=Open(data)){
    var t=Safe(Quote(PoolA,1));t.VolumeRatio=2;t.Uniformity=.5;t.Structure="Alta HH/HL";t.CandleCount=20;t.ChartPair=PoolA;t.ChartSeen=t.ChainSeen=DateTime.UtcNow;t.RecentRecipients=20;t.TransferEvents=30;t.CreatorRecipients=0;t.CreatorOverlap=0;t.PeakBlockRecipients=2;t.PeakBlockShare=10;t.MultiRecipientTx=0;t.RepeatedRecipientShare=0;
    t.ConfirmedPrice=new PriceProof{Address=CA,Pair=PoolA,Dex=Dex,State="Preco corroborado (bruto)",Seen=DateTime.UtcNow,PrimarySeen=t.Seen,Primary=1,Secondary=1,PrimaryLiq=50000,SecondaryLiq=50000};
    f.tokens[CA]=t;f.autoPaper.Checked=true;f.InBook(W,()=>{Check(f.Reject(t)==null,"candidato aprovado: "+f.Reject(t));
     var known=t.Permission;t.Permission=null;Check(f.Reject(t).StartsWith("Aguardando confirmacao do contrato")&&NeedsRpc(t),"RPC sem resposta: entrada automatica espera");
     t.Permission=new PermissionProof{Address=CA,Seen=DateTime.UtcNow,NoCode=true};Check(f.Reject(t).Contains("sem contrato"),"sem bytecode: entrada automatica bloqueada");t.Permission=known;f.RunEntries(W);});Check(f.watches.Count==1&&f.books[W].Positions.Count==0,"observa antes de comprar");
    Action age=()=>{foreach(var w in f.watches.Values.Concat(f.queues.Values)){w.Time=w.Time.AddSeconds(-10);w.QuoteSeen=w.QuoteSeen.AddSeconds(-10);}pool.Buys++;};
    f.Pass();Check(f.queues.Count==0,"nao confirma sem 8s e atividade nova");age();f.Pass();Check(f.queues.Count==1&&f.watches.Count==0,"entra na fila");
    using(var g=Open(data))Check(g.queues.Count==0&&g.watches.Count==0&&g.books[W].Positions.Count==0,"encerramento inesperado nao retoma ordem antiga");
    age();f.Pass();Check(f.books[W].Positions.Count==1&&f.queues.Count==0,"compra na cotacao seguinte");
    pool.Price=1.6;f.Pass();Check(f.books[W].Positions.Count==1&&f.books[W].Positions[0].Partial,"vende metade no alvo");
    using(var g=Open(data)){var a=f.books[W].Positions[0];var b=g.books[W].Positions[0];Check(b.Partial&&Close(b.Qty,a.Qty)&&Close(b.PeakPnl,a.PeakPnl)&&b.LastSellTax==a.LastSellTax&&!g.autoPaper.Checked,"reinicio preserva posicao parcial, com compras pausadas");}
    pool.Price=1.2;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Trailing")&&BookIssue(f.books[W],300)==null,"trailing fecha e concilia");
   }Directory.Delete(data,true);
   // The scanner itself asks the RPC about an approved contract, retries after a failure and keeps the good answer when a later one fails.
   data=NewFolder();pool.Price=1;using(var f=Open(data)){var t=Safe(Quote(PoolA,1));t.Permission=null;f.tokens[CA]=t;Wait(f.AuditCandidates());Check(f.tokens[CA].Permission!=null&&PaperProfile.RpcWait(f.tokens[CA])!=null,"RPC fora: tentativa feita, contrato continua sem confirmacao");
    net.Reserve=1e18;PublicApi.ResetLimits();Wait(f.AuditCandidates());Check(PaperProfile.RpcWait(f.tokens[CA])!=null,"nova tentativa espera 30s");foreach(var k in f.permissionAttempts.Keys.ToArray())f.permissionAttempts[k]=DateTime.UtcNow.AddSeconds(-31);Wait(f.AuditCandidates());Check(PaperProfile.RpcWait(f.tokens[CA])==null,"RPC voltou: contrato confirmado");
    var good=f.tokens[CA].Permission;Check(PermissionProof.Newest(good,new PermissionProof{Address=CA,Seen=DateTime.UtcNow})==good,"falha depois nao apaga a confirmacao valida");}Directory.Delete(data,true);net.ResetChain();net.Pools.Clear();
  }

  static void Isolation(FakeNet net){
   net.Pools.Add(new FakePool{CA=CA,Pair=PoolA,Price=.3});string data=NewFolder();
   using(var f=Open(data)){f.Hold(W);f.Hold(Manual_);f.books[Manual_].Equity=null;f.Pass();Check(f.books[W].Positions.Count==0,"erro em uma carteira nao impede o stop das outras");}Directory.Delete(data,true);net.Pools.Clear();
  }

  // Random failures and restarts. After every step no wallet may diverge, and the disk must match the memory.
  static void Soak(FakeNet net,int steps,int seed){
   var random=new Random(seed);string data=NewFolder();var pools=Enumerable.Range(0,4).Select(i=>new FakePool{CA="0x"+new string((char)('4'+i),40),Pair="0x"+new string((char)('c'+i),40)}).ToArray();net.Pools.AddRange(pools);
   var hosts=new[]{"*","dexscreener","goplus","honeypot","publicnode","geckoterminal"};var modes=new[]{net.Down,net.Garbage,net.Limited,net.Broken};int restarts=0,trades=0;var f=Open(data);
   for(int i=0;i<steps;i++){
    foreach(var m in modes)lock(m)m.Clear();if(random.Next(3)==0){var m=modes[random.Next(4)];lock(m)m.Add(hosts[random.Next(hosts.Length)]);}else PublicApi.ResetLimits();
    lock(net.Pools)foreach(var p in pools){p.Price=Math.Max(1e-6,p.Price*Math.Exp((random.NextDouble()-.5)*.5));p.Buys++;int x=random.Next(30);p.Liquidity=x==0?(double?)null:x==1?0:x==2?500:50000;if(p.Price<.05||p.Price>50)p.Price=1;}
    net.SellTax=random.Next(10)==0?null:random.Next(20)==0?"0.6":"0.01";
    // Buys through the real fill function, at the last price the monitor saw. "Already traded" is an entry rule, so it does not apply here.
    foreach(var name in new[]{W,"Agressivo",Manual_}){f.book=f.books[name];var p=pools[random.Next(4)];if(f.book.Positions.Count<3&&!f.books[name].Positions.Any(q=>q.Address==p.CA)){Token t;if(!f.tokens.TryGetValue(p.CA,out t)||!Timely(t,12)||PaperProfile.ContractGate(t)!=null&&i%2==0){t=Quote(p.Pair,p.Price);t.Address=p.CA;t.Symbol="T"+p.CA[2];Safe(t);}f.tokens[p.CA]=t;if(f.BuyCore(t,1+random.Next(5),"soak",null,name==Manual_?null:"Momentum"))trades++;}}
    net.Reserve=random.Next(3)==0?(double?)null:random.Next(2)==0?0:1e18;f.Pass();if(random.Next(2)==0)f.Ask();if(random.Next(3)==0){f.exitRetries.Clear();Wait(f.RenewExits());}foreach(var e in f.emptyPools.Values)e.First=e.First.AddSeconds(-5);
    foreach(var b in f.books){string issue=BookIssue(b.Value,InitialCash(b.Key));Check(issue==null,"passo "+i+" "+b.Key+": "+issue);Check(!f.storageFault,"passo "+i+" armazenamento: "+f.storageIssue);}
    if(random.Next(12)==0){string memory=State(f);
     f.Dispose();f=Open(data);restarts++;string disk=State(f);Check(memory==disk&&f.recoveries.Count==0,"passo "+i+": reinicio identico\n"+memory+"\n"+disk);}
   }
   int sales=f.books.Values.Sum(b=>b.History.Count(x=>x.Side=="Venda virtual"));Check(trades>20&&sales>20,"carga exercitou compras e vendas");Console.WriteLine("  "+steps+" passos, "+trades+" compras, "+sales+" vendas, "+restarts+" reinicios, semente "+seed);
   f.Dispose();foreach(var m in modes)m.Clear();net.SellTax="0.01";net.ResetChain();net.Pools.Clear();Directory.Delete(data,true);
  }

  // Child process that saves without pause until it is killed.
  internal static void Writer(string data){using(var f=new MainForm(true,data)){Console.WriteLine("pronto");Console.Out.Flush();for(;;){f.Hold(W);f.SellCore(f.book.Positions[0],f.tokens[CA],1,"fim",true);if(f.storageFault)return;}}}
  static void Kills(int times){
   string data=NewFolder(),me=System.Reflection.Assembly.GetExecutingAssembly().Location;bool mono=Type.GetType("Mono.Runtime")!=null;var random=new Random(7);int history=0;
   for(int i=0;i<times;i++){
    var start=new ProcessStartInfo(mono?"mono":me,(mono?"\""+me+"\" ":"")+"--gravar \""+data+"\""){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true};
    using(var p=Process.Start(start)){string line=p.StandardOutput.ReadLine();Check(line=="pronto","processo filho iniciou: "+line);Thread.Sleep(random.Next(50,600));p.Kill();p.WaitForExit();}
    using(var f=Open(data)){Check(!f.storageFault&&BookIssue(f.books[W],300)==null,"encerramento forcado "+(i+1)+": "+f.storageIssue);Check(f.books[W].History.Count>=history,"encerramento forcado nao perde historico");history=f.books[W].History.Count;f.book=f.books[W];foreach(var p in f.book.Positions.ToArray()){var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;f.TrackQuotes(new[]{t});f.SellCore(p,t,1,"limpeza",true);}}
   }Console.WriteLine("  "+times+" encerramentos forcados, "+history+" operacoes preservadas");Directory.Delete(data,true);
  }

  // The long run takes ten sequences. --sementes 5-7 runs a part of them, so that they can go in parallel.
  internal static int SeedFrom=1,SeedTo=10;
  // --parte 2/3 runs one third of the groups, so that three machines share the suite. The parts together are the whole suite, by construction.
  internal static int SharePart=1,ShareOf=1;
  internal static int Resistance(bool longRun,string only=null){
   WebRequest.DefaultWebProxy=null;ServicePointManager.DefaultConnectionLimit=32;/* every provider shares one local address here */var clock=Stopwatch.StartNew();
   using(var net=new FakeNet()){
    var steps=new Dictionary<string,Action>{{"ordens manuais",()=>ManualOrders(net)},{"volume",Volume},{"impostos",()=>Taxes(net)},{"fontes fora do ar",()=>Outages(net)},{"liquidez e pools",()=>Liquidity(net)},{"armazenamento",()=>Storage(net)},{"consistencia e virada do dia",Consistency},{"ciclo automatico",()=>Automatic(net)},{"isolamento",()=>Isolation(net)},{"interface",Interface},{"encerramento forcado",()=>Kills(longRun?30:8)},{"falhas aleatorias",()=>{for(int i=longRun?SeedFrom:1;i<=(longRun?SeedTo:2);i++)Soak(net,longRun?600:250,i);}}};
    foreach(var s in Build521(net))steps[s.Key]=s.Value;foreach(var s in Revisao524(net))steps[s.Key]=s.Value;foreach(var s in Operacoes521(net))steps[s.Key]=s.Value;foreach(var s in Exportacao524(net))steps[s.Key]=s.Value;foreach(var s in Build522(net))steps[s.Key]=s.Value;foreach(var s in Revisao522(net))steps[s.Key]=s.Value;foreach(var s in Build524(net))steps[s.Key]=s.Value;foreach(var s in Build524b())steps[s.Key]=s.Value;foreach(var s in Build530())steps[s.Key]=s.Value;foreach(var s in Build524c())steps[s.Key]=s.Value;foreach(var s in News524())steps[s.Key]=s.Value;foreach(var s in Contracts526())steps[s.Key]=s.Value;foreach(var s in History526())steps[s.Key]=s.Value;foreach(var s in Portfolio524())steps[s.Key]=s.Value;foreach(var s in Lab524(net))steps[s.Key]=s.Value;foreach(var s in Joint523524(net))steps[s.Key]=s.Value;foreach(var s in Integration(net))steps[s.Key]=s.Value;foreach(var s in Social523(net))steps[s.Key]=s.Value;foreach(var s in ProtecaoSaidas(net))steps[s.Key]=s.Value;foreach(var s in TestsRejeicoes(net))steps[s.Key]=s.Value;foreach(var s in TestsEvolucao())steps[s.Key]=s.Value;foreach(var s in TestsP0(net))steps[s.Key]=s.Value;foreach(var s in TestsP1(net))steps[s.Key]=s.Value;foreach(var s in TestsP11(net))steps[s.Key]=s.Value;foreach(var s in TestsAtualizador())steps[s.Key]=s.Value;
    int failed=0,turn=0;foreach(var s in steps){if(turn++%ShareOf!=SharePart-1)continue;if(only!=null&&!only.Split(',').Any(x=>s.Key.StartsWith(x,StringComparison.Ordinal)))continue;if(DiagnosticsLog.Stopped)DiagnosticsLog.Init(Path.Combine(NewFolder(),"registros"));int before=passed;double began=clock.Elapsed.TotalSeconds;try{s.Value();Console.WriteLine("OK     "+s.Key+" ("+(passed-before)+", "+(clock.Elapsed.TotalSeconds-began).ToString("F0")+"s)");}catch(Exception e){failed++;Console.WriteLine("FALHA  "+s.Key+": "+e);net.Pools.Clear();net.Down.Clear();net.Garbage.Clear();net.Limited.Clear();net.Broken.Clear();net.SellTax="0.01";net.Owner=net.Mint=net.Blacklist=net.CannotSell="0";net.OwnerFields=true;net.Creator="0.01";net.HolderCount=null;net.NoAnalysis=false;net.ResetChain();net.Refuse=false;net.RefuseHost=null;net.Extra=null;net.Logs=null;net.Spare=null;net.Refusals=0;net.RefusalCode=-32602;net.RefusalText="block range extends beyond current head block";}}
    Console.WriteLine(passed+" verificacoes, "+failed+" grupos com falha, "+clock.Elapsed.TotalSeconds.ToString("F0")+"s");return failed==0?0:1;
   }
  }
 }
 static class Resistencia {
  [STAThread]static int Main(string[] args){
   if(args.Length==2&&args[0]=="--gravar"){MainForm.Writer(args[1]);return 1;}
   if(args.Length>=3&&args[0]=="--rejeicoes")return MainForm.OldRejections(args[1],args[2],args.Length>3?args[3]:null);
   if(args.Length==2&&args[0]=="--trocar-atualizador"){string issue=Updater.Install(args[1]);Console.WriteLine(issue??"trocado");return issue==null?0:1;}
   if(args.Length>0&&args[0]=="--contrato")return MainForm.ContractTool(args.Length>1?args[1]:"src");
   if(args.Length>=4&&args[0]=="--forense")return MainForm.ForensicTool(args[1],args[2],args[3],args.Length>4&&args[4]=="antes");
   if(args.Length>2&&args[0]=="--historico")return MainForm.HistoryTool(args[1],args.Skip(2).ToArray());
   if((args.Length==3||args.Length==4&&args[3]=="congelar")&&args[0]=="--aprendizado")return MainForm.LearnTool(args[1],args[2],args.Length==4);
   if(args.Length>=2&&args[0]=="--descoberta")return MainForm.DiscoveryTool(args[1],args.Length>2?double.Parse(args[2],CultureInfo.InvariantCulture):0);
   if(args.Length>=2&&args[0]=="--scanner-comparacao")return MainForm.ScannerTool(args[1],args.Length>2?int.Parse(args[2]):3);
   if(args.Length==4&&args[0]=="--novidades")return MainForm.NewsTool(args[1],args[2],args[3]);
   if(args.Length>=2&&args[0]=="--prontidao")return MainForm.WorldTool(int.Parse(args[1]),args.Length>2?args[2]:null,args.Length>3?int.Parse(args[3]):1);
   if(args.Length==3&&args[0]=="--cotacoes"){QuoteLab.Report(args[1],int.Parse(args[2]));return 0;}
   if(args.Length>=3&&args[0]=="--quedas"){FallLab.Report(args[1],int.Parse(args[2]),args.Length>3);return 0;}
   if(args.Length==3&&args[0]=="--prova-ciclo"){MainForm.ProofCycle(args[1],double.Parse(args[2],CultureInfo.InvariantCulture));return 0;}
   // Inside a message loop, like the real program. Without one, DoEvents removes the window context on Windows and awaits resume on other threads.
   if(args.Contains("--janela"))Theme.Init();Application.EnableVisualStyles();int code=1;var start=new System.Windows.Forms.Timer{Interval=1};
   start.Tick+=delegate{start.Stop();try{if(args.Contains("--janela")){MainForm.RealWindow(args[1]);code=0;}else if(args.Contains("--capturas")){MainForm.Captures(args[1],args.Length>2?args[2]:null);code=0;}else if(args.Length==2&&args[0]=="--rede-real"){MainForm.RealNetworks(double.Parse(args[1],CultureInfo.InvariantCulture));code=0;}else if(args.Contains("--desempenho")){MainForm.Performance();code=0;}else {int seeds=Array.IndexOf(args,"--sementes");if(seeds>=0){var part=args[seeds+1].Split('-');MainForm.SeedFrom=int.Parse(part[0]);MainForm.SeedTo=int.Parse(part[1]);}int at=Array.IndexOf(args,"--so"),share=Array.IndexOf(args,"--parte");if(share>=0){var p=args[share+1].Split('/');MainForm.SharePart=int.Parse(p[0]);MainForm.ShareOf=int.Parse(p[1]);if(MainForm.SharePart<1||MainForm.SharePart>MainForm.ShareOf)throw new ArgumentException("--parte");}code=args.Contains("--consumo")?MainForm.StudyCost(args[args.Length-1]):args.Contains("--decisoes-estudos")?MainForm.DecisionsWithStudies(args[args.Length-1]):args.Contains("--decisoes-motor")?MainForm.DecisionsWithEngine(args[1],args.Length>2?args[2]:null):args.Contains("--decisoes")?MainForm.Decisions(args[args.Length-1]):MainForm.Resistance(args.Contains("--longo"),at>=0?args[at+1]:null);}}catch(Exception e){Console.WriteLine(e);}Application.ExitThread();};
   start.Start();Application.Run();return code;
  }
 }
}
