using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The four fronts together. Everything is fictitious: no address, value or time comes from a real operation.
 public partial class MainForm {
  // A chain that answers, lies, stops and refuses, always in the same order. The studies must survive it, and the engine must not notice.
  sealed class HostileChain:ISpareChain {
   public readonly RugPool Pool=new RugPool();readonly Random r=new Random(526);public int Requests,Faults;readonly object gate=new object();
   public HostileChain(){Pool.Launch(500,RugPool.Who(1),1000);}
   public string Refusal(string study){return null;}
   int Next(int n){lock(gate){Requests++;return r.Next(n);}}
   public ChainAnswer Read(ChainRequest q){int k=Next(10);if(k==0){Faults++;throw new IOException("defeito simulado");}if(k<4)return new ChainAnswer{Issue=k==1?AskIssue.Limited:k==2?AskIssue.NotYet:AskIssue.Transient,Why="falha simulada"};var x=Pool.Chain.Read(q);if(k==4&&x.Ok)x.Values=q.Asks.Select(a=>(object)"0xzz").ToArray();if(k==5&&x.Ok)x.Values=new object[q.Asks.Length];return x;}
   public ChainLogs Logs(LogRequest q){int k=Next(8);if(k==0){Faults++;throw new IOException("defeito simulado");}if(k<3)return new ChainLogs{Issue=AskIssue.Busy,Why="sem cota simulada"};return Pool.Chain.Logs(q);}
  }
  // round = the experiments of round P1 too. Without it, the tests of round P0 keep measuring the same eight studies.
  static Dictionary<string,bool> AllStudies(bool on,bool round=false){return Studies.All.ToDictionary(s=>s.Key,s=>on&&(round||s.Front.Length==1));}
  // The preferences are in a file, because the window reads them when it opens.
  static MainForm OpenStudies(string data,bool on,ISpareChain chain,bool round=false){
   File.WriteAllText(Path.Combine(data,"interface-v1.json"),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new UiPrefs{Studies=AllStudies(on,round)}));var f=Open(data);
   var want=AllStudies(on,round);Check(Studies.All.All(s=>Studies.On(s.Key)==want[s.Key]),"opcoes lidas do arquivo: "+on);if(chain!=null)SpareChain.Now=chain;P0Ready(f);return f;
  }
  // The samples wait for the permanent history, which gives the version and the cohort of each one.
  static void P0Ready(MainForm f){
   f.HealthHeartbeat("Inicio");var w=Stopwatch.StartNew();while((f.journal==null||!f.journal.Store.Loaded||f.journal.Now==null||!f.learning.Ready(DateTime.UtcNow))&&w.ElapsedMilliseconds<15000){Thread.Sleep(10);Application.DoEvents();}
   Check(f.learning.Ready(DateTime.UtcNow),"historico e base de dados prontos");
  }
  static List<HistoryEvent> P0Samples(MainForm f){f.ChainStudiesTick(DateTime.UtcNow);f.learning.Store.Flush();return f.learning.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Sample}}).ToList();}
  static void P0Clean(){SpareChain.Now=SpareChain.None;Studies.Use(null);Moments.Reset();ReadingBoard.Reset();PoolReader.Reset();SwapReader.Reset();}
  // The same purchases, falls, refusals and sales. The result is everything that the wallet keeps.
  static string P0Session(MainForm f,int steps){
   var r=new Random(29);f.exitSwitch.Checked=true;var pools=Enumerable.Range(0,4).Select(i=>{var t=Safe(Quote("0x"+new string((char)('a'+i),40),1+i));t.Address=t.Permission.Address="0x"+new string((char)('1'+i),40);t.Symbol="J"+i;t.Age=20;return t;}).ToArray();f.book=f.books[W];
   for(int s=0;s<steps;s++){
    for(int k=0;k<pools.Length;k++){var t=pools[k]=pools[k].Copy();t.Price=Math.Max(.05,t.Price.Value*Math.Exp((r.NextDouble()-.5)*.3));t.Liquidity=r.Next(12)==0?20:40000;t.Seen=t.SecuritySeen=DateTime.UtcNow;t.Permission.Seen=DateTime.UtcNow;f.tokens[t.Address]=t;}
    f.TrackQuotes(pools,s%3==0?"Shadow":"Monitor");var x=pools[r.Next(pools.Length)];f.CaptureDecision(x,W,f.Reject(x)??"aprovado");if(f.book.Positions.Count<3)f.BuyCore(x,5,"conjunto",null,"Momentum");f.ManageExits();f.ChainStudiesTick(DateTime.UtcNow);if(s%5==0){Thread.Sleep(5);Application.DoEvents();}
   }
   return P0Book(f);
  }
  static string P0Book(MainForm f){var inv=System.Globalization.CultureInfo.InvariantCulture;return f.books[W].Cash.ToString("R",inv)+"|"+string.Join(";",f.books[W].Positions.Select(p=>p.Symbol+p.Qty.ToString("R",inv)+p.Cost.ToString("R",inv)+p.PeakPnl.ToString("R",inv)))+"|"+string.Join(";",f.books[W].History.Select(h=>h.Symbol+(h.Pnl??0).ToString("R",inv)+h.Thesis));}

  // Invented readings of the four natures, for the pictures of the screens.
  static void P0Screen(MainForm f){
   f.Go("Investigador");f.evidencePages.Index=5;var t=f.tokens.Values.First(x=>PublicApi.IsAddress(x.Address));var a=AssetKey.Of(t);
   foreach(var i in new[]{
    new StudyReading{Key="risco_rug",State=ReadingState.Estimated,Text="liquidez pode ser retirada",Source="BNB Chain",Block=1,Coverage=.8,Trust=Trust.Medium,Limits="É uma classificação em teste. Nenhuma classe diz que um token é seguro."},
    new StudyReading{Key="lp_livre_pct",State=ReadingState.Proven,Value=62,Source="BNB Chain",Block=1,Coverage=1,Trust=Trust.High},new StudyReading{Key="lp_bloqueada_declarada_pct",State=ReadingState.Declared,Value=30,Source="GoPlus",Limits="Declarado pela fonte, sem conferência na cadeia."},
    StudyReading.Missing("financiador","Exige um índice com chave, que não foi configurado."),new StudyReading{Key="bundle_pct",State=ReadingState.Estimated,Value=18.4,Source="BNB Chain",Block=1,Coverage=.6,Trust=Trust.Low,Limits="Estimativa por ligação demonstrada entre carteiras."}})ReadingBoard.Put(a,i);
   f.RenderIndicators(t);
  }
  static Dictionary<string,Action> JointP0(FakeNet net){return new Dictionary<string,Action>{{"p0 conjunto motor igual",()=>P0SameEngine(net)},{"p0 conjunto sem futuro",()=>P0NoFuture(net)},{"p0 conjunto acesso proprio",()=>P0OwnAccess(net)},{"p0 conjunto rug pelo acesso",()=>P0RugThroughAccess(net)},{"p0 conjunto reinicio",()=>P0Restart(net)},{"p0 conjunto confirmacao",()=>P0TwoOperators(net)}};}

  static void P0SameEngine(FakeNet net){
   string off=null;
   foreach(bool on in new[]{false,true})try{
    string dir=NewFolder();var chain=new HostileChain();
    using(var f=OpenStudies(dir,on,chain)){
     int hits;lock(net.Hits)hits=net.Hits.Values.Sum();string got=P0Session(f,150);lock(net.Hits)Check(net.Hits.Values.Sum()==hits,"nenhum pedido novo as fontes do motor");if(!on){off=got;Check(got.Split('|')[2].Split(';').Length>5,"a sessao tem operacoes");Check(chain.Requests==0,"desligado, nada e consultado");}
     else{Check(got==off,"com os oito estudos ligados e uma cadeia que mente e cai, a carteira e a mesma");Check(chain.Requests>10&&chain.Faults>0,"a cadeia foi usada e falhou: "+chain.Requests+", "+chain.Faults);Check(Moments.Listeners.Length>=3&&!Moments.Listeners.Any(x=>x.Out),"nenhum estudo caiu: "+string.Join(",",Moments.Listeners.Select(x=>x.Study+x.Faults)));
      string stage=NewFolder();f.ExportChainStudies(stage);string user=Environment.UserName;foreach(var file in Directory.GetFiles(stage,"*",SearchOption.AllDirectories).Where(x=>!x.EndsWith(".gz",StringComparison.Ordinal)&&!x.EndsWith(".zip",StringComparison.Ordinal))){string text=File.ReadAllText(file);Check(text.IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0,"a exportacao nao leva o caminho do computador: "+Path.GetFileName(file));}Directory.Delete(stage,true);
      Check(P0Samples(f).Count>=4,"as amostras foram gravadas");Check(f.ChainReports().Select(x=>x.Front).Distinct().Count()==4,"as quatro frentes tem relatorio");}
     f.closing=true;
    }
   }finally{P0Clean();}
  }
  // Front A finds the collapse after the decision. The sample of the decision must not have it, and the next one must.
  static void P0NoFuture(FakeNet net){
   try{
    string dir=NewFolder();using(var f=OpenStudies(dir,true,new HostileChain())){
     Studies.Use(new Dictionary<string,bool>{{Studies.Collection,true}});f.book=f.books[W];var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");
     Func<HistoryEvent,string> all=e=>f.js.Serialize(e.Data);f.CaptureDecision(t,W,"antes");Thread.Sleep(40);
     ReadingBoard.Put(AssetKey.Of(t),new StudyReading{Key="liquidez_colapso",State=ReadingState.Proven,Text="confirmado",Source="BNB Chain",Block=9,Coverage=1,Trust=Trust.High});
     var first=P0Samples(f).Single();Check(!all(first).Contains("liquidez_colapso"),"o que a cadeia mostrou depois da decisao nao entra na amostra dela");
     Thread.Sleep(40);t=t.Copy();t.Seen=t.SecuritySeen=DateTime.UtcNow;f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");Check(f.BuyCore(t,5,"teste",null,"Momentum"),"o colapso do estudo nao impede a compra do motor");
     var bought=P0Samples(f).Single(e=>e.Text("momento")==LearnSample.Bought);Check(all(bought).Contains("liquidez_colapso")&&all(bought).Contains("confirmado"),"e entra na seguinte, com a hora em que foi conhecido");f.closing=true;
    }
   }finally{P0Clean();}
  }
  // With the real access turned on, the studies only reach their own nodes. The sources of the engine see the same number of requests.
  static void P0OwnAccess(FakeNet net){
   var nodes=new FakeNodes();var counts=new List<Dictionary<string,int>>();var old=PublicApi.Route;
   foreach(bool on in new[]{false,true})try{
    net.Spare=nodes.Reply;lock(net.Hits)net.Hits.Clear();string dir=NewFolder();
    using(var f=OpenStudies(dir,on,null)){Check(object.ReferenceEquals(SpareChain.Now,f.chainAccess),"o acesso e o da frente C");P0Session(f,60);var until=DateTime.UtcNow.AddSeconds(4);while(DateTime.UtcNow<until){f.ChainStudiesTick(DateTime.UtcNow);Thread.Sleep(20);Application.DoEvents();}
     lock(net.Hits)counts.Add(new Dictionary<string,int>(net.Hits));Check((nodes.Calls>0)==on,"consultas dos estudos "+on+": "+nodes.Calls);f.closing=true;}
   }finally{net.Spare=null;P0Clean();}
   Func<string,bool> own=h=>h.Contains("48.club")||h.Contains("blockmachine")||h.Contains("pocket");foreach(var h in counts[1].Keys)Check(own(h)||counts[0].ContainsKey(h),"nenhuma fonte nova para o motor: "+h);Check(!counts[1].Keys.Any(h=>h.Contains("j7")),"J7 desconectado");
   Check(nodes.Calls<=25*4+10,"dentro da reserva inicial dos nos: "+nodes.Calls);
  }
  // Nodes that speak like the real ones, in front of the pool of the tests of front A.
  sealed class RugNode{public RugPool P;public long Head=100000,Lag;public int Items;public string Refuse;readonly JavaScriptSerializer js=new JavaScriptSerializer();
  static string H(long n){return "0x"+n.ToString("x");}static string Hash(long n){return "0x"+n.ToString("x").PadLeft(64,'0');}DateTime At(long n){return DateTime.UtcNow.AddSeconds(-(Head-n)*.45);}
  public string Reply(string host,string sent,HttpListenerResponse r){var calls=((object[])js.DeserializeObject(sent)).Cast<Dictionary<string,object>>().ToArray();lock(this)Items+=calls.Length;long head=Head-(host.Contains("blockmachine")?Lag:0);
   return "["+string.Join(",",calls.Select(c=>{string m=(string)c["method"];var a=(object[])c["params"];Func<object,long> num=x=>(string)x=="latest"?head:Convert.ToInt64(((string)x).Substring(2),16);Func<object,string> ok=vv=>"{\"id\":"+c["id"]+",\"result\":"+js.Serialize(vv)+"}";
    if(m=="eth_chainId")return ok("0x38");
    if(m=="eth_getBlockByNumber"){long n=num(a[0]);return ok(n>head?null:new Dictionary<string,object>{{"number",H(n)},{"hash",Hash(n)},{"parentHash",Hash(n-1)},{"timestamp",H((long)(At(n)-new DateTime(1970,1,1)).TotalSeconds)}});}
    if(m=="eth_getLogs"){var f=(Dictionary<string,object>)a[0];long from=num(f["fromBlock"]),to=num(f["toBlock"]);object tp;f.TryGetValue("topics",out tp);var tops=tp==null?null:((System.Collections.IEnumerable)tp).Cast<object>().Select(o=>o is string||o==null?o:(object)((System.Collections.IEnumerable)o).Cast<string>().ToArray()).ToArray();P.Chain.Head=Head;P.Chain.LogSpan=99999;
     return ok(P.Chain.Logs(new LogRequest{Study="x",Address=(string)f["address"],From=from,To=to,Topics=tops}).Rows.Select(e=>new Dictionary<string,object>{{"address",e.Address},{"data",e.Data},{"topics",e.Topics},{"blockNumber",H(e.Block)},{"blockHash",Hash(e.Block)},{"logIndex",H(e.Index)},{"transactionHash",e.Tx}}).ToArray());}
    long at=m=="eth_getTransactionReceipt"||m=="eth_getTransactionByHash"?head:num(a[a.Length-1]);if(at>head)return "{\"id\":"+c["id"]+",\"error\":{\"code\":-32001,\"message\":\"block not found\"}}";
    var v=P.Chain.Answer(new ChainAsk{Method=m,Args=a},at);return v==null&&m=="eth_call"?"{\"id\":"+c["id"]+",\"error\":{\"code\":3,\"message\":\"execution reverted\"}}":ok(v);}))+"]";}}
  // The studies of front A through the access of front C: the audit of a position, and then the liquidity that leaves while the price of the source stays.
  static void P0RugThroughAccess(FakeNet net){
   int wait=SpareAccess.Wait;
   foreach(bool v3 in new[]{false,true})try{
    var p=new RugPool{V3=v3,Quote=RugPool.Wbnb,Paid=100};string dev=RugPool.Who(1);
    if(v3){p.Start(98999);p.Position(99000,1,dev,700,-1000,1000);p.Position(99010,2,LpReader.Dead,300,-1000,1000);}else{p.Launch(99000,dev,1000);p.Send(99010,dev,LpReader.Uncx,400);p.Uncx(400,DateTime.UtcNow.AddDays(-1),DateTime.UtcNow.AddDays(9),dev);}
    for(int i=0;i<30;i++)p.Swap(99100+i*20,i%3!=0,1,RugPool.Who(i));
    var node=new RugNode{P=p,Lag=5};SpareAccess.Wait=1;net.Spare=node.Reply;double t=0;ReadingBoard.Reset();PoolReader.Reset();SwapReader.Reset();SpareChain.Now=new SpareAccess(()=>true,null,()=>t);RugUse(Studies.Liquidity,Studies.Sales,Studies.Emergency);
    using(var lab=new RugLab(NewFolder())){
     lab.Held.Add(new HeldPool{Asset=p.Key,Qty=100});Action step=()=>{t+=1;node.Head+=2;lab.Quote(.06,120000);lab.Step();};
     lab.Study.Hear(new Moment{Kind=MomentKind.Entry,Address=p.Ca,Pair=p.Pair,Dex="pancakeswap",Token=new Token{Address=p.Ca,Pair=p.Pair,Dex="pancakeswap",Age=9,Creator=dev,LP=null}});
     int first=0;while(first<400&&!(ReadingBoard.Get(p.Key,"lp_livre_pct")!=null&&ReadingBoard.Get(p.Key,"vendas_reais_n")!=null)){step();first++;}
     var free=ReadingBoard.Get(p.Key,"lp_livre_pct");Check(first<120&&free!=null&&free.Has,"auditoria completa dentro da cota: "+first+" s");Check(Math.Abs(free.Value.Value-(v3?70:60))<1,"LP livre: "+free.Value);Check(ReadingBoard.Get(p.Key,v3?"lp_queimada_pct":"lp_bloqueada_pct").Value>(v3?29:39),"LP presa");
     Check(ReadingBoard.Get(p.Key,"vendas_reais_n").Value==10,"vendas reais: "+ReadingBoard.Get(p.Key,"vendas_reais_n").Value);
     for(int i=0;i<60;i++)step();int before=node.Items;
     if(v3)p.Leave(node.Head-3,1,dev,700,700,-1000,1000);else p.Remove(node.Head-3,dev,600);p.Paid*=.0001;t+=1;lab.Quote(.06,15,Photo.Unsure,"Shadow");lab.Step();
     int late=0;for(;late<15&&!lab.Study.Cases.Any(c=>c.Confirmations==2);late++){t+=1;node.Head+=2;lab.Step();}
     var x=lab.Study.Cases.Single();Check(x.Verdict==CollapseCase.Confirmed&&x.Confirmations==2&&late<10,"colapso confirmado por dois operadores em "+late+" s");Check(node.Items-before<60,"custo da confirmacao: "+(node.Items-before)+" perguntas");
    }
   }finally{net.Spare=null;SpareAccess.Wait=wait;P0Clean();}
  }
  static void P0Restart(FakeNet net){
   string dir=NewFolder();string was=null;int rows=0;
   try{
    for(int turn=0;turn<3;turn++){
     var chain=new HostileChain();using(var f=OpenStudies(dir,true,chain)){
      if(turn>0)Check(P0Book(f)==was,"a carteira volta igual depois de fechar no meio da coleta");Check(!f.storageFault,"armazenamento em ordem");
      string got=P0Session(f,30);was=got;Check(got!=null,"sessao "+turn);rows+=chain.Requests;f.SaveBook();
      if(turn==1)foreach(var file in Directory.GetFiles(Path.Combine(dir,"estudos-cadeia"),"*.json",SearchOption.AllDirectories))try{File.WriteAllText(file,"{\"quebrado\":");}catch(IOException){} // a study file cut by a power failure
      if(turn==2)Check(!Moments.Listeners.Any(x=>x.Out),"arquivo de estudo quebrado nao derruba os estudos");f.closing=true;}
     P0Clean();
    }
    Check(rows>0,"houve coleta");
   }finally{P0Clean();}
  }

  // Two operators that may see different chains. "sumiu" = the pool is empty, "sumiu, do primeiro" = the first operator answers in the place of the second, "inteiro" = nothing happened, "fora" = it does not answer.
  sealed class TwoOperators:ISpareChain {
   public readonly RugPool Whole=new RugPool(),Gone=new RugPool();public string First="inteiro",Second="inteiro";
   public TwoOperators(){Whole.Launch(500,RugPool.Who(1),1000);Gone.Launch(500,RugPool.Who(1),1000);Gone.Remove(990,RugPool.Who(1),1000);}
   public string Refusal(string s){return null;}
   public ChainAnswer Read(ChainRequest q){string sees=q.Other?Second:First;if(sees=="fora")return new ChainAnswer{Node=q.Other?"no-b":"no-a",Issue=AskIssue.Transient,Why="nó sem resposta"};var x=(sees.StartsWith("sumiu",StringComparison.Ordinal)?Gone:Whole).Chain.Read(q);if(sees=="sumiu, do primeiro")x.Node="no-a";return x;}
   public ChainLogs Logs(LogRequest q){return (First=="sumiu"?Gone:Whole).Chain.Logs(q);}
  }
  // One suspicion crosses the four fronts: front A asks two operators, front B keeps the end of the token, and front D writes what was known. Nothing that only one
  // operator said, or that the two said differently, may be kept as a fact by any of them.
  static void P0TwoOperators(FakeNet net){
   foreach(var c in new[]{
    new{Name="um operador errado, o outro discorda",First="sumiu",Second="inteiro",Restart=false,Later=(string)null,Fact=false},new{Name="o segundo operador vê o colapso que o primeiro não viu",First="inteiro",Second="sumiu",Restart=false,Later=(string)null,Fact=false},
    new{Name="o segundo operador não responde",First="sumiu",Second="fora",Restart=false,Later=(string)null,Fact=false},new{Name="ninguém responde",First="fora",Second="fora",Restart=false,Later=(string)null,Fact=false},
    new{Name="o mesmo operador responde duas vezes",First="sumiu",Second="sumiu, do primeiro",Restart=false,Later=(string)null,Fact=false},
    new{Name="os dois concordam",First="sumiu",Second="sumiu",Restart=false,Later=(string)null,Fact=true},new{Name="reinício entre as respostas, e o segundo concorda",First="sumiu",Second="fora",Restart=true,Later="sumiu",Fact=true},
    new{Name="reinício entre as respostas, e o segundo discorda",First="sumiu",Second="fora",Restart=true,Later="inteiro",Fact=false}})try{
     string dir=NewFolder();var chain=new TwoOperators();double t=1000;var f=OpenStudies(dir,true,chain);var asset=chain.Whole.Key;string note=c.Name+": ";
     Action step=()=>{t+=1;f.ChainStudiesTick(DateTime.UtcNow);foreach(var w in new[]{f.risk.Alarm,f.risk.Audit,f.walletTask})if(w!=null)Wait(w);};
     Action<double,Photo> quote=(liquidity,photo)=>Moments.Quote(new Token{Address=asset.Address,Pair=asset.Pair,Dex=asset.Dex,Symbol="TST",Source="DEX Screener (publico)",Price=.05,Liquidity=liquidity,Volume=1000,Buys=5,Sells=5,Photo=photo,Seen=DateTime.UtcNow},"Monitor");
     // What each front would tell anybody at this moment.
     Action<bool,string> look=(fact,when)=>{
      var now=DateTime.UtcNow.AddMilliseconds(40);var fall=ReadingBoard.Get(asset,"liquidez_colapso");var risk=ReadingBoard.Get(asset,"risco_rug");var fate=f.walletMemory.FateOf(asset.Address,now);string seen=note+when+" | "+(fall==null?"sem leitura":fall.StateName+" "+fall.TrustName+" "+(fall.Text??fall.Why))+" | "+(risk==null?"sem classe":risk.Text??risk.Why)+" | "+fate;
      Check((fall!=null&&fall.State==ReadingState.Proven&&fall.Text==CollapseCase.Confirmed)==fact,"quadro: "+seen);Check((risk!=null&&risk.Text==RugRisk.Collapsed)==fact,"classe de risco: "+seen);Check((fate==TokenFate.Collapsed)==fact,"memória de criadores: "+seen);
      if(!fact)Check(fall==null||fall.Trust!=Trust.High,"confiança alta sem dois operadores: "+seen);var way=ReadingBoard.Get(asset,"saida_possivel");Check(fact||way==null||!way.Has||way.Trust==Trust.Low,"saída possível sem prova: "+seen);
     };
     try{
      f.risk.Clock=()=>t;var token=Safe(Quote(asset.Pair,1));token.Address=token.Permission.Address=asset.Address;token.Creator=RugPool.Who(1);f.tokens[asset.Address]=token;f.book=f.books[W];step();f.CaptureDecision(token,W,"antes");step();step();Check(f.walletMemory!=null&&f.walletMemory.Follows(asset.Address),note+"a memória acompanha o token");
      for(int i=0;i<5;i++){quote(100000,Photo.New);t+=9;step();}look(false,"em paz");
      chain.First=c.First;chain.Second="fora";Thread.Sleep(20);quote(15,Photo.Unsure);step();Thread.Sleep(20);quote(15,Photo.Unsure);step();look(false,"só o primeiro operador respondeu");
      if(c.Restart){Check(f.risk.Cases.Single().Confirmations<2,note+"o segundo ainda não respondeu");f.closing=true;f.CloseChainStudies();f.Dispose();P0Clean();f=OpenStudies(dir,true,chain);t=f.risk.Clock();f.risk.Clock=()=>t;chain.Second=c.Later;step();}else chain.Second=c.Second;
      for(int i=0;i<120&&!f.risk.Cases.Last().Announced;i++)step();step();Check(f.risk.Cases.Last().Announced,note+"o caso terminou");
      Thread.Sleep(20);step();step();look(c.Fact,"no fim");
      var proof=ReadingBoard.Get(asset,AddressMemory.Proof);var sign=ReadingBoard.Get(asset,AddressMemory.FirstSign);Check((proof!=null)==c.Fact,note+"a prova só existe com dois operadores");Check((sign!=null)==(c.First=="sumiu"),note+"primeira evidência");
      // Each hour is its own: the first evidence, the confirmation, and the memory never knows it before the confirmation.
      if(c.Fact){
       var end=f.walletMemory.Ends(asset.Address).Single(x=>x.Fate==TokenFate.Collapsed);Check(sign!=null&&History.Time(sign.Text)<proof.KnownAt&&end.Known==proof.KnownAt&&end.First<end.Known&&end.Operators==2,note+"horas da evidência e da confirmação: "+(sign==null?"sem evidência":History.Text(sign.KnownAt))+" | "+History.Text(proof.KnownAt)+" | "+History.Text(end.Known)+" | "+(end.First.HasValue?History.Text(end.First.Value):"sem a primeira")+" | "+end.Operators);
       Check(f.walletMemory.FateOf(asset.Address,proof.KnownAt.AddMilliseconds(-1))!=TokenFate.Collapsed,note+"antes da confirmação ninguém sabia");var then=ReadingBoard.At(asset,proof.KnownAt.AddMilliseconds(-1)).FirstOrDefault(x=>x.Key=="liquidez_colapso");Check((then==null?c.Restart:then.State!=ReadingState.Proven&&then.Operators==1),note+"o quadro de antes da confirmação não a mostra");
      }
      // The liquidity comes back in the source. What two operators proved stays in the memory, and the class says how the pool is now.
      quote(90000,Photo.New);step();step();if(!c.Fact)look(false,"depois da volta");
      else{var risk=ReadingBoard.Get(asset,"risco_rug");Check(ReadingBoard.Get(asset,"colapso_recuperado_utc")!=null&&risk.Text!=RugRisk.Collapsed&&f.walletMemory.FateOf(asset.Address,DateTime.UtcNow.AddMilliseconds(40))==TokenFate.Collapsed&&ReadingBoard.Get(asset,AddressMemory.Proof).KnownAt==proof.KnownAt,note+"recuperação posterior: "+risk.Text);}
      Thread.Sleep(40);token=token.Copy();token.Seen=token.SecuritySeen=DateTime.UtcNow;f.tokens[asset.Address]=token;f.TrackQuotes(new[]{token},"Monitor");f.book=f.books[W];Check(f.BuyCore(token,5,"teste",null,"Momentum"),note+"nenhum estudo impede o motor");
      var sample=P0Samples(f).Last(e=>e.Text("momento")==LearnSample.Bought);var kept=((System.Collections.IEnumerable)sample["estudos"]).Cast<Dictionary<string,object>>().ToDictionary(x=>(string)x["nome"]);Dictionary<string,object> row;object text=null;bool told=kept.TryGetValue("liquidez_colapso",out row)&&row.TryGetValue("texto",out text)&&(string)text==CollapseCase.Confirmed;Check(told==c.Fact,note+"amostra de aprendizado: "+text);
      // Front D: the collapse on the chain is a result of the sample taken before it, never of the one taken after it, and only with two operators.
      typeof(MainForm).GetField("learnAlerts",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(f,DateTime.MinValue);f.ChainStudiesTick(DateTime.UtcNow);var order=P0Samples(f);f.learning.Tick(DateTime.UtcNow.AddMinutes(130),f.journal.Now);f.learning.Store.Flush();
      var ends=f.learning.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Outcome}}).ToDictionary(e=>e.Text("amostra"),e=>e.Text("colapso_cadeia"));Check(ends.Count==order.Count&&order.Count>=2,note+"resultados "+ends.Count+" de "+order.Count);
      Check((ends[order.First().Id]=="comprovado")==c.Fact&&string.IsNullOrEmpty(ends[order.Last(e=>e.Text("momento")==LearnSample.Bought).Id]),note+"resultado do aprendizado: "+string.Join(", ",order.Select(e=>e.Text("momento")+" "+ends[e.Id])));
      // And the memory says the same after it is read again from the disk.
      f.closing=true;f.CloseChainStudies();var again=new AddressMemory(Path.Combine(dir,"estudos-cadeia","carteiras"),DateTime.UtcNow.AddSeconds(1));Check((again.FateOf(asset.Address,DateTime.UtcNow.AddSeconds(1))==TokenFate.Collapsed)==c.Fact,note+"memória lida do disco");
     }finally{f.closing=true;f.Dispose();}
    }finally{P0Clean();}
  }

  // Testes.exe --decisoes-estudos saida.txt: the comparison with the previous build, with every study on and a chain that fails.
  internal static int DecisionsWithStudies(string file){
   var chain=new HostileChain();SpareWeb.Now=new HostileWeb();MainForm seen=null;int n=0;string heard="",problem=null;
   Beside=(f,t)=>{if(seen!=f){seen=f;Studies.Use(AllStudies(true,true));SpareChain.Now=chain;P0Ready(f);}n++;if(n%7==0)f.CaptureDecision(t,W,"comparacao");if(n%50==0)f.ChainStudiesTick(DateTime.UtcNow);if(n%1000==0){Thread.Sleep(30);heard=string.Join(", ",Moments.Listeners.Select(x=>x.Study+" "+x.Total));if(Moments.Listeners.Length<4||Moments.Listeners.Any(x=>x.Out))problem="um estudo parou de escutar";if(P1Out()!="")problem="parou: "+P1Out();}};
   try{int code=Decisions(file);Console.WriteLine("estudos ligados: "+chain.Requests+" consultas, "+chain.Faults+" defeitos da cadeia, momentos ouvidos: "+heard+(problem==null?"":". FALHA: "+problem));return code==0&&chain.Requests>0&&problem==null?0:1;}finally{Beside=null;P1Clean();}
  }

  // Testes.exe --consumo minutos: the rhythm of the program (a scan of 60 tokens every 30 s, quotes every 5 s) in a time that runs faster. Off, as delivered and all on.
  internal static int StudyCost(string text){
   int minutes=int.Parse(text);Console.WriteLine("modo | ciclos | tela media (ms) | tela pior (ms) | CPU (s) | memoria (MB) | disco dos estudos (KB) | consultas");
   foreach(string mode in new[]{"tudo desligado","como entregue","tudo ligado"})try{
    string dir=NewFolder();var chain=new HostileChain();var on=mode=="tudo ligado";var prefs=on?AllStudies(true,true):mode=="como entregue"?new Dictionary<string,bool>():AllStudies(false);
    File.WriteAllText(Path.Combine(dir,"interface-v1.json"),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new UiPrefs{Studies=prefs}));
    using(var f=Open(dir)){
     SpareChain.Now=chain;SpareWeb.Now=new HostileWeb();var r=new Random(1);P0Ready(f);var cycle=new List<double>();var w=new Stopwatch();var cpu=Process.GetCurrentProcess().TotalProcessorTime;long before=GC.GetTotalMemory(true);var now=DateTime.UtcNow;
     var rows=Enumerable.Range(0,60).Select(i=>{var t=Random521(r,i);t.Pair="0x"+i.ToString("x").PadLeft(40,'b');t.Dex="pancakeswap";return t;}).ToArray();
     for(int s=0;s<minutes*12;s++){
      now=now.AddSeconds(5);bool scan=s%6==0;var quotes=(scan?rows:rows.Take(5)).Select(t=>{var x=t.Copy();if(x.Price.HasValue)x.Price*=1+(r.NextDouble()-.5)*.02;x.Seen=DateTime.UtcNow;f.tokens[x.Address]=x;return x;}).ToArray();
      w.Restart();f.TrackQuotes(quotes,scan?"Scanner":"Monitor");if(scan)foreach(var t in quotes)f.CaptureDecision(t,W,"consumo");for(int k=0;k<5;k++)f.ChainStudiesTick(now.AddSeconds(k-4));cycle.Add(w.Elapsed.TotalMilliseconds);if(s%20==0){Thread.Sleep(5);Application.DoEvents();}
     }
     Thread.Sleep(1500);Application.DoEvents();f.ChainStudiesTick(now.AddMinutes(1));Thread.Sleep(1500);Application.DoEvents();double spent=(Process.GetCurrentProcess().TotalProcessorTime-cpu).TotalSeconds;long after=GC.GetTotalMemory(true);string studies=Path.Combine(dir,"estudos-cadeia");
     long disk=Directory.Exists(studies)?Directory.GetFiles(studies,"*",SearchOption.AllDirectories).Sum(x=>{try{return new FileInfo(x).Length;}catch(FileNotFoundException){return 0;}}):0; // a temporary file may leave between the two questions
     Console.WriteLine(mode+" | "+cycle.Count+" | "+cycle.Average().ToString("0.00")+" | "+cycle.Max().ToString("0.0")+" | "+spent.ToString("0.0")+" | "+((after-before)/1048576.0).ToString("0.0")+" | "+disk/1024+" | "+chain.Requests);
     foreach(var l in Moments.Listeners)Console.WriteLine("  "+l.Study+": "+l.Total+" momentos, "+l.Ms.ToString("0")+" ms no total, pior "+l.Longest.ToString("0.0")+" ms");foreach(var l in LogTaps.Listeners.Concat(MarketFeed.Listeners))Console.WriteLine("  "+l.Study+": "+l.Total+" registros, "+l.Ms.ToString("0")+" ms no total, pior "+l.Longest.ToString("0.0")+" ms");Console.WriteLine("  consultas web simuladas: "+((HostileWeb)SpareWeb.Now).Requests);f.closing=true;
    }
   }finally{P1Clean();}
   return 0;
  }
 }
}
