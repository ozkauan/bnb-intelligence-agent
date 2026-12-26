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
  public bool Refuse;public string RetryAfter;public string BuyTax="0.01",SellTax="0.01",Owner="0",Honeypot="0",Mint="0";public bool OwnerFields=true;public double AltTax=2;
  static int FreePort(){var l=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);l.Start();int p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
  public FakeNet(){
   port=FreePort();do closed=FreePort();while(closed==port);listener.Prefixes.Add("http://localhost:"+port+"/");listener.Start();
   PublicApi.Route=u=>new Uri("http://localhost:"+(Refuse&&Has(Down,u.Host)?closed:port)+"/"+u.Host+u.PathAndQuery);
   var t=new Thread(Loop);t.IsBackground=true;t.Start();
  }
  static bool Has(HashSet<string> set,string host){lock(set)return set.Contains("*")||set.Any(x=>host.Contains(x));}
  public int Count(string host){lock(Hits)return Hits.Where(x=>x.Key.Contains(host)).Sum(x=>x.Value);}
  void Loop(){while(listener.IsListening){HttpListenerContext c;try{c=listener.GetContext();}catch{return;}ThreadPool.QueueUserWorkItem(delegate{try{Answer(c);}catch{}});}}
  void Answer(HttpListenerContext c){
   string path=c.Request.Url.AbsolutePath.TrimStart('/'),host=path.Split('/')[0];
   // Windows takes seconds to give up on a closed port, so most outages just cut the connection. Refuse=true uses the closed port.
   if(Has(Down,host)){c.Response.Abort();return;}
   c.Request.InputStream.CopyTo(Stream.Null);lock(Hits){int n;Hits.TryGetValue(host,out n);Hits[host]=n+1;}
   string body;if(Has(Limited,host)){c.Response.StatusCode=429;if(RetryAfter!=null)c.Response.AddHeader("Retry-After",RetryAfter);body="{}";}
   else if(Has(Broken,host)){c.Response.StatusCode=503;body="indisponivel";}
   else if(Has(Garbage,host))body="[{\"chainId\":\"bsc\",\"baseTok";
   else body=Body(host,path.Substring(host.Length),c.Request.Url.Query);
   var b=Encoding.UTF8.GetBytes(body);c.Response.OutputStream.Write(b,0,b.Length);c.Response.Close();
  }
  static string N(double x){return x.ToString("R",CultureInfo.InvariantCulture);}
  string Row(FakePool p){return "{\"chainId\":\"bsc\",\"dexId\":\"pancakeswap\",\"pairAddress\":\""+p.Pair+"\",\"baseToken\":{\"address\":\""+p.CA+"\",\"symbol\":\"TST\",\"name\":\"Teste\"},\"priceUsd\":\""+N(p.Price)+"\",\"marketCap\":200000,\"volume\":{\"m5\":"+N(p.Volume)+"},\"priceChange\":{\"m5\":12},\"txns\":{\"m5\":{\"buys\":"+p.Buys+",\"sells\":"+p.Sells+"}},"+(p.Liquidity.HasValue?"\"liquidity\":{\"usd\":"+N(p.Liquidity.Value)+"},":"")+"\"pairCreatedAt\":"+(long)(DateTime.UtcNow.AddMinutes(-500)-new DateTime(1970,1,1)).TotalMilliseconds+"}";}
  string Body(string host,string path,string query){
   lock(Pools){
    if(host=="api.dexscreener.com"){
     if(path.StartsWith("/tokens/v1/bsc/")){var ids=path.Substring(15).Split(',');return "["+string.Join(",",Pools.Where(p=>ids.Contains(p.CA,StringComparer.OrdinalIgnoreCase)).Select(Row))+"]";}
     if(path.StartsWith("/latest/dex/pairs/bsc/"))return "{\"pairs\":["+string.Join(",",Pools.Where(p=>path.EndsWith(p.Pair)).Select(Row))+"]}";
     return path.StartsWith("/latest")?"{\"pairs\":["+string.Join(",",Pools.Select(Row))+"]}":"[]";
    }
    if(host=="api.gopluslabs.io"){string ca=query.Substring(query.IndexOf("0x"));return "{\"result\":{\""+ca+"\":{\"is_honeypot\":\""+Honeypot+"\",\"is_mintable\":\""+Mint+"\",\"is_blacklisted\":\"0\",\"cannot_sell_all\":\"0\""+(OwnerFields?",\"owner_change_balance\":\"0\",\"can_take_back_ownership\":\"0\",\"hidden_owner\":\""+Owner+"\",\"selfdestruct\":\"0\"":"")+(BuyTax==null?"":",\"buy_tax\":\""+BuyTax+"\"")+(SellTax==null?"":",\"sell_tax\":\""+SellTax+"\"")+",\"creator_percent\":\"0.01\",\"creator_address\":\"0x"+new string('3',40)+"\"}}}";}
    if(host=="api.honeypot.is"&&path.Contains("IsHoneypot")){var q=query.TrimStart('?').Split('&').Select(x=>x.Split('=')).ToDictionary(x=>x[0],x=>x[1]);return "{\"token\":{\"address\":\""+q["address"]+"\"},\"pairAddress\":\""+q["pair"]+"\",\"pair\":{\"chainId\":\"56\"},\"simulationSuccess\":true,\"honeypotResult\":{\"isHoneypot\":false},\"simulationResult\":{\"buyTax\":1,\"sellTax\":"+N(AltTax)+"}}";}
    return "{}";
   }
  }
  public void Dispose(){PublicApi.Route=null;listener.Close();}
 }

 public partial class MainForm {
  static readonly string CA="0x"+new string('1',40),PoolA="0x"+new string('a',40),PoolB="0x"+new string('b',40);const string Dex="pancakeswap",Manual_="Legado/manual";
  static int passed;
  static void Check(bool ok,string name){if(!ok)throw new Exception("FALHOU: "+name);passed++;}
  static bool Close(double a,double b){return Math.Abs(a-b)<=1e-12*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));} // JSON may change the last digit of a double
  static string State(MainForm f){return string.Join("|",f.books.Select(b=>b.Key+" "+b.Value.Cash.ToString("G12")+string.Join(",",b.Value.Positions.Select(p=>p.Address+" "+p.Qty.ToString("G12")+" "+p.Cost.ToString("G12")))+" "+b.Value.History.Count));}
  static string NewFolder(){string x=Path.Combine(Path.GetTempPath(),"bnb-resistencia-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(x);return x;}
  // Runs an async step to the end while the window keeps processing messages, like the real program.
  static void Wait(Task t){var clock=Stopwatch.StartNew();while(!t.IsCompleted){Application.DoEvents();Thread.Sleep(1);if(clock.Elapsed>TimeSpan.FromSeconds(60))throw new Exception("Etapa travou");}t.GetAwaiter().GetResult();}
  static string Fails(Func<Task> step){try{Wait(step());return null;}catch(Exception e){return e.Message;}}
  static Token Quote(string pair,double price,double? liquidity=50000,int age=0){return new Token{Address=CA,Symbol="TST",Name="Teste",Pair=pair,Dex=Dex,Source="DEX Screener (publico)",Price=price,Liquidity=liquidity,Volume=20000,Buys=50,Sells=10,Change=12,Age=500,MC=200000,Seen=DateTime.UtcNow.AddSeconds(-age)};}
  static Token Safe(Token t){t.Honey=t.CannotSell=t.Mint=t.Blacklist=0;t.BuyTax=t.SellTax=1;t.OwnerRisks=t.OwnerMissing="";t.Top=20;t.Dev=1;t.Creator="0x"+new string('3',40);t.SecuritySeen=DateTime.UtcNow;return t;}
  static MainForm Open(string data){PublicApi.ResetLimits();return new MainForm(true,data);}
  Position Hold(string wallet,double size=5){book=books[wallet];var t=Safe(Quote(PoolA,1));tokens[CA]=t;TrackQuotes(new[]{t});Check(BuyCore(t,size,"teste",null,wallet==Manual_?null:"Momentum"),"compra de preparo");return book.Positions[0];}
  void Pass(){Wait(Monitor());}
  Trade LastSale(string wallet){return books[wallet].History.LastOrDefault(x=>x.Side=="Venda virtual");}
  const string W=PortfolioRules.Shared;

  static void ManualOrders(FakeNet net){
   net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   Action<Action<MainForm>> manual=step=>{string data=NewFolder();using(var f=Open(data)){f.portfolioView.SelectedItem=Manual_;f.book=f.books[Manual_];f.thesis.Text="tese";f.tokens[CA]=f.selected=Quote(PoolA,1);step(f);}Directory.Delete(data,true);};
   manual(f=>{Check(Fails(f.Buy)==null&&f.book.Positions.Count==1&&f.book.Positions[0].EntryPair==PoolA,"compra manual limpa consulta o contrato e compra");});
   net.Owner="1";manual(f=>{var e=Fails(f.Buy);Check(e!=null&&e.Contains("hidden_owner")&&f.book.Positions.Count==0&&f.book.Cash==100,"poder critico do dono bloqueia compra manual");});net.Owner="0";
   net.Mint="1";manual(f=>{Check(Fails(f.Buy)!=null&&f.book.Positions.Count==0,"mint bloqueia compra manual");});net.Mint="0";
   net.SellTax=null;net.Down.Add("honeypot");manual(f=>{var e=Fails(f.Buy);Check(e!=null&&e.Contains("Impostos")&&f.book.Positions.Count==0,"imposto desconhecido bloqueia compra manual");});net.SellTax="0.01";net.Down.Clear();
   net.Down.Add("goplus");net.Down.Add("honeypot");manual(f=>{Check(Fails(f.Buy)!=null&&f.book.Positions.Count==0,"sem auditoria nao ha compra manual");});net.Down.Clear();
   // The scanner moves the token to another pool while the order waits for the network.
   manual(f=>{f.selected.Seen=f.selected.Seen.AddSeconds(-2);var order=f.Buy();f.Merge(Quote(PoolB,5));var e=Fails(()=>order);Check(e!=null&&e.Contains("par escolhido")&&f.book.Positions.Count==0,"troca de pool durante a compra cancela a ordem: "+e);});
   manual(f=>{var order=f.Buy();f.Emergency();var e=Fails(()=>order);Check(e!=null&&e.Contains("F12")&&f.book.Positions.Count==0&&f.book.Cash==100,"F12 cancela compra manual em andamento");});
   Action<MainForm> pick=f=>{f.RenderBook();f.positions.ClearSelection();f.positions.Rows[0].Selected=true;};
   manual(f=>{f.Hold(Manual_);pick(f);var order=f.SellSelected(1);f.Emergency();var e=Fails(()=>order);Check(e!=null&&e.Contains("F12")&&f.book.Positions.Count==1,"F12 cancela venda manual em andamento");});
   net.SellTax=null;net.Down.Add("honeypot");
   manual(f=>{var p=f.Hold(Manual_);p.LastSellTax=null;f.tokens[CA].SellTax=null;double cash=f.book.Cash;pick(f);var e=Fails(()=>f.SellSelected(1));Check(e!=null&&e.Contains("Imposto")&&f.book.Cash==cash&&f.book.Positions.Count==1,"venda com imposto desconhecido e recusada");
    f.SellCore(p,f.tokens[CA],1,"direto",true);Check(f.book.Positions.Count==1,"venda interna tambem recusa imposto desconhecido");});
   net.SellTax="0.01";net.Down.Clear();
   manual(f=>{f.Hold(Manual_);pick(f);Check(Fails(()=>f.SellSelected(.5))==null&&f.book.Positions.Count==1&&f.book.Positions[0].Partial,"venda manual parcial");pick(f);Check(Fails(()=>f.SellSelected(1))==null&&f.book.Positions.Count==0&&BookIssue(f.book,100)==null,"venda manual total concilia");});
   net.Pools.Clear();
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
    f.exitProof.Clear();f.exitRetries.Clear();net.Down.Add("goplus");net.AltTax=4;Wait(f.RenewExits());Check(f.PositionQuote(p).EffectiveSellTax==4,"GoPlus fora: segunda fonte renova o imposto");net.Down.Clear();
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

  static void Liquidity(FakeNet net){
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();
   using(var f=Open(data)){var p=f.Hold(W);
    pool.Liquidity=null;for(int i=0;i<4;i++)f.Pass();Check(f.books[W].Positions.Count==1&&f.emptyPools.Count==0,"liquidez ausente nao e prova de perda");
    pool.Liquidity=0;f.Pass();f.Pass();Check(f.books[W].Positions.Count==1,"uma leitura zerada nao encerra");foreach(var e in f.emptyPools.Values)e.First=e.First.AddSeconds(-12);f.Pass();
    var sale=f.LastSale(W);Check(f.books[W].Positions.Count==0&&sale.Amount==0&&Math.Abs(sale.Pnl.Value+5)<1e-9&&sale.Thesis.Contains("liquidez zerada"),"liquidez zerada confirmada registra a perda total");Check(BookIssue(f.books[W],300)==null,"perda total concilia");
    Check(f.frames.Last().Rows.Any(r=>r.Pair==PoolA&&r.Blocked),"replay recebe a mesma perda");
   }Directory.Delete(data,true);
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
    f.tokens[CA]=t;f.autoPaper.Checked=true;f.InBook(W,()=>{Check(f.Reject(t)==null,"candidato aprovado: "+f.Reject(t));f.RunEntries(W);});Check(f.watches.Count==1&&f.books[W].Positions.Count==0,"observa antes de comprar");
    Action age=()=>{foreach(var w in f.watches.Values.Concat(f.queues.Values)){w.Time=w.Time.AddSeconds(-10);w.QuoteSeen=w.QuoteSeen.AddSeconds(-10);}pool.Buys++;};
    f.Pass();Check(f.queues.Count==0,"nao confirma sem 8s e atividade nova");age();f.Pass();Check(f.queues.Count==1&&f.watches.Count==0,"entra na fila");
    using(var g=Open(data))Check(g.queues.Count==0&&g.watches.Count==0&&g.books[W].Positions.Count==0,"encerramento inesperado nao retoma ordem antiga");
    age();f.Pass();Check(f.books[W].Positions.Count==1&&f.queues.Count==0,"compra na cotacao seguinte");
    pool.Price=1.6;f.Pass();Check(f.books[W].Positions.Count==1&&f.books[W].Positions[0].Partial,"vende metade no alvo");
    using(var g=Open(data)){var a=f.books[W].Positions[0];var b=g.books[W].Positions[0];Check(b.Partial&&Close(b.Qty,a.Qty)&&Close(b.PeakPnl,a.PeakPnl)&&b.LastSellTax==a.LastSellTax&&!g.autoPaper.Checked,"reinicio preserva posicao parcial, com compras pausadas");}
    pool.Price=1.2;f.Pass();Check(f.books[W].Positions.Count==0&&f.LastSale(W).Thesis.Contains("Trailing")&&BookIssue(f.books[W],300)==null,"trailing fecha e concilia");
   }Directory.Delete(data,true);net.Pools.Clear();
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
    foreach(var name in new[]{W,"Agressivo",Manual_}){f.book=f.books[name];var p=pools[random.Next(4)];if(f.book.Positions.Count<3&&!f.books[name].Positions.Any(q=>q.Address==p.CA)){Token t;if(!f.tokens.TryGetValue(p.CA,out t)||!Timely(t,12)){t=Safe(Quote(p.Pair,p.Price));t.Address=p.CA;t.Symbol="T"+p.CA[2];}f.tokens[p.CA]=t;if(f.BuyCore(t,1+random.Next(5),"soak",null,name==Manual_?null:"Momentum"))trades++;}}
    f.Pass();if(random.Next(3)==0){f.exitRetries.Clear();Wait(f.RenewExits());}foreach(var e in f.emptyPools.Values)e.First=e.First.AddSeconds(-5);
    foreach(var b in f.books){string issue=BookIssue(b.Value,InitialCash(b.Key));Check(issue==null,"passo "+i+" "+b.Key+": "+issue);Check(!f.storageFault,"passo "+i+" armazenamento: "+f.storageIssue);}
    if(random.Next(12)==0){string memory=State(f);
     f.Dispose();f=Open(data);restarts++;string disk=State(f);Check(memory==disk&&f.recoveries.Count==0,"passo "+i+": reinicio identico\n"+memory+"\n"+disk);}
   }
   int sales=f.books.Values.Sum(b=>b.History.Count(x=>x.Side=="Venda virtual"));Check(trades>20&&sales>20,"carga exercitou compras e vendas");Console.WriteLine("  "+steps+" passos, "+trades+" compras, "+sales+" vendas, "+restarts+" reinicios, semente "+seed);
   f.Dispose();foreach(var m in modes)m.Clear();net.SellTax="0.01";net.Pools.Clear();Directory.Delete(data,true);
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

  internal static int Resistance(bool longRun){
   WebRequest.DefaultWebProxy=null;ServicePointManager.DefaultConnectionLimit=32;/* every provider shares one local address here */var clock=Stopwatch.StartNew();
   using(var net=new FakeNet()){
    var steps=new Dictionary<string,Action>{{"ordens manuais",()=>ManualOrders(net)},{"volume",Volume},{"impostos",()=>Taxes(net)},{"fontes fora do ar",()=>Outages(net)},{"liquidez e pools",()=>Liquidity(net)},{"armazenamento",()=>Storage(net)},{"consistencia e virada do dia",Consistency},{"ciclo automatico",()=>Automatic(net)},{"isolamento",()=>Isolation(net)},{"encerramento forcado",()=>Kills(longRun?30:8)},{"falhas aleatorias",()=>{for(int i=1;i<=(longRun?10:2);i++)Soak(net,longRun?600:250,i);}}};
    int failed=0;foreach(var s in steps){int before=passed;double began=clock.Elapsed.TotalSeconds;try{s.Value();Console.WriteLine("OK     "+s.Key+" ("+(passed-before)+", "+(clock.Elapsed.TotalSeconds-began).ToString("F0")+"s)");}catch(Exception e){failed++;Console.WriteLine("FALHA  "+s.Key+": "+e);net.Pools.Clear();net.Down.Clear();net.Garbage.Clear();net.Limited.Clear();net.Broken.Clear();net.SellTax="0.01";net.Owner=net.Mint="0";net.OwnerFields=true;net.Refuse=false;}}
    Console.WriteLine(passed+" verificacoes, "+failed+" grupos com falha, "+clock.Elapsed.TotalSeconds.ToString("F0")+"s");return failed==0?0:1;
   }
  }
 }
 static class Resistencia {
  [STAThread]static int Main(string[] args){
   if(args.Length==2&&args[0]=="--gravar"){MainForm.Writer(args[1]);return 1;}
   // Inside a message loop, like the real program. Without one, DoEvents removes the window context on Windows and awaits resume on other threads.
   int code=1;var start=new System.Windows.Forms.Timer{Interval=1};
   start.Tick+=delegate{start.Stop();try{code=MainForm.Resistance(args.Contains("--longo"));}catch(Exception e){Console.WriteLine(e);}Application.ExitThread();};
   start.Start();Application.Run();return code;
  }
 }
}
