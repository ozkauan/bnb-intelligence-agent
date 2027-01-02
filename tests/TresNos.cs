using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The nodes of Solana and Ethereum: who is asked, for how long one rests, what the window is told, and a day of refusals with a clock of the test. Nothing here asks the internet.
 public partial class MainForm {
  const string SolOne="api.mainnet-beta.solana.com",SolTwo="solana-rpc.publicnode.com",SolThree="public.rpc.solanavibestation.com",EthOne="ethereum-rpc.publicnode.com",EthTwo="eth.drpc.org";
  static void NodeTests(Dictionary<string,Action> to,FakeNet net){to["p2 scanner nos escolha"]=NodeChoice;to["p2 scanner nos metodo"]=()=>NodeMethod(net);to["p2 scanner nos contas"]=()=>NodeFew(net);to["p2 scanner nos proprio"]=()=>NodeOwn(net);to["p2 scanner nos zip"]=()=>NodeZip(net);to["p2 scanner nos 24 horas"]=NodeDay;to["p2 scanner nos sem fonte"]=NodeDark;to["p2 scanner unidades"]=NodeUnits;to["p2 scanner migracoes"]=NodeMoves;to["p2 scanner contagem"]=()=>NodeCounts(net);}
  static WebAnswer Full(double? retry=null,bool only=false){return new WebAnswer{Issue=AskIssue.Limited,Why="HTTP 429",Status=429,RetryAfter=retry,OnlyMethod=only};}
  static bool At(WebAsk a,string host){return a.Url.Contains(host);}
  // The limits, the pauses and the reserves of the program, with the sources and the clock of the test.
  static SpareWeb Wired(TriWorld w,Func<double> noise=null){return new SpareWeb(()=>w.Seconds,k=>true,noise){Wire=w.Ask};}

  static void NodeChoice(){Tri(w=>{
   var c=Chains.Find(Chains.Solana);Func<NetAccess> open=()=>new NetAccess(c,StudiesP2.Operate(Chains.Solana),SolanaAdapter.Public(),()=>w.Seconds,()=>w.Now);var ask=new[]{new ChainAsk{Method="getSlot"}};var all=SolanaAdapter.Public();
   Check(all.Select(n=>n.Operator).Distinct().Count()==3&&all.All(n=>n.Operator!=null)&&EthereumAdapter.Public().Select(n=>n.Operator).Distinct().Count()==3&&all.All(n=>!n.Name.Contains(n.Host)),"tres operadores diferentes em cada rede");
   var a=open();Check(a.Ask(ask).Source==SolOne,"o primeiro da lista, quando todos estao bem");w.Rule=x=>At(x,SolOne)?Full():null;var r=a.Ask(ask);Check(r.Ok&&r.Source==SolTwo,"limite no primeiro: o segundo responde na mesma consulta");
   // What one access learned serves another one, like the audit and the cost.
   int mark=w.Count(x=>At(x,SolOne));var other=open();Check(other.Ask(ask).Source==SolTwo&&w.Count(x=>At(x,SolOne))==mark,"quem chega depois ja comeca pelo que responde");
   var v=NodeBoard.Now.View(Chains.Solana,all,w.Seconds);Check(!v.Degraded&&v.Cause==null&&v.Nodes[0].State=="em espera"&&v.Nodes[0].Next>0&&v.Nodes[0].Cause.Contains("429")&&v.Nodes[1].State=="respondendo"&&v.Nodes[2].State=="ainda não consultado","a tela sabe qual fonte parou, e por que");
   // It comes back little by little: one question at a time, and three good answers.
   w.Rule=null;w.W.Pass(NodeBoard.FirstRest+1);Check(a.Ask(ask).Source==SolOne&&a.Ask(ask).Source==SolTwo,"uma consulta de prova, e a seguinte volta ao que estava bem");for(int i=0;i<2;i++){w.W.Pass(NodeBoard.TrialSeconds+1);Check(a.Ask(ask).Source==SolOne,"prova "+i);}Check(a.Ask(ask).Source==SolOne&&NodeBoard.Now.View(Chains.Solana,all,w.Seconds).Nodes[0].State=="respondendo","tres respostas boas: volta a ser o primeiro");
   // The exits never pay for the proof.
   w.Rule=x=>At(x,SolOne)?Full():null;a.Ask(ask);w.W.Pass(200);var exit=open();exit.Exit=true;mark=w.Count(x=>At(x,SolOne));for(int i=0;i<10;i++){Check(exit.Ask(ask).Source==SolTwo,"a saida usa a fonte boa");w.W.Pass(2);}Check(w.Count(x=>At(x,SolOne))==mark,"e nao testa a que falhou");
   // Another network, a late one, and one that answers nothing.
   w.Rule=x=>At(x,SolOne)?new WebAnswer{Text=NetWorld.Json(((object[])SpareWeb.Json(x.Body)).Select(q=>NetWorld.Obj("id",((Dictionary<string,object>)q)["id"],"result","4uhcVJyU9pJkvQyS88uRDiswHXSCkY3zQawwpjk2NsNY")).ToArray()),Status=200}:null;w.W.Pass(4000);a=open();
   r=a.Ask(ask);Check(r.Ok&&r.Source==SolTwo,"fonte de outra rede nunca e usada: "+r.Source);v=NodeBoard.Now.View(Chains.Solana,all,w.Seconds);Check(v.Nodes[0].Cause.StartsWith("fonte de outra rede")&&v.Nodes[0].Next>3000,"e espera uma hora");w.Rule=null;w.W.Pass(4000);
   for(int i=0;i<4;i++){open().Ask(ask);w.W.Pass(11);}var pool=w.Add(Chains.Solana,1);var late=new HashSet<string>{SolOne};w.Rule=x=>{if(!late.Any(h=>At(x,h)))return null;var was=w.W.BlockLate;w.W.BlockLate=900;try{return w.Raw(x);}finally{w.W.BlockLate=was;}};
   var read=new NetChainReader(c,open());var got=read.Pool(new NetQuote{Key=TriWorld.Key(pool),QuoteToken=pool.Quote});Check(got.Ok&&got.Source==SolTwo&&got.Pool!=null,"no atrasado passa a vez: "+got.Source+" "+got.Why);late.Add(SolTwo);late.Add(SolThree);w.W.Pass(5);var x3=read.Read(new[]{got.Pool});Check(x3.Fault==NetFault.Stale&&x3.Rows.Count==0,"todos atrasados: nenhum preco antigo passa por novo");
   var eth=new EthereumAdapter(new NetAccess(Chains.Find(Chains.Ethereum),StudiesP1.Ethereum,EthereumAdapter.Public(),()=>w.Seconds,()=>w.Now));late.Clear();late.Add(EthOne);var clock=eth.Clock();Check(clock.Ok&&clock.Source==EthTwo,"o mesmo na Ethereum: "+clock.Source+" "+clock.Why);
   // Two nodes of now: one of them is far below the other.
   var b=new NodeBoard();var moment=w.Now;Func<long,string> by=h=>b.LateBy(c,all[h>5000?0:1],new NetStand{Height=h,At=moment},moment,10,120);Check(by(10000)==null&&by(4000)!=null&&b.LateBy(c,all[1],new NetStand{Height=9900,At=moment},moment,10,120)==null,"altura muito abaixo da outra fonte");Check(b.LateBy(c,all[0],new NetStand{Height=9000000,At=moment.AddMinutes(10)},moment,10,120)!=null,"bloco do futuro");
  });}

  // One kind of question is limited or not offered, and the node goes on serving for the others.
  static void NodeMethod(FakeNet net){
   Tri(w=>{
    var web=Wired(w);SpareWeb.Now=web;var c=Chains.Find(Chains.Solana);var a=new NetAccess(c,StudiesP2.Operate(Chains.Solana),SolanaAdapter.Public(),()=>w.Seconds,()=>w.Now);var slot=new[]{new ChainAsk{Method="getSlot"}};var heavy=new[]{new ChainAsk{Method="getSignaturesForAddress",Args=new object[]{SolPair}}};
    w.Rule=x=>At(x,SolOne)&&x.Methods=="getSignaturesForAddress"?Full(10,true):null;var r=a.Ask(heavy);Check(r.Ok&&r.Source==SolTwo,"a pergunta limitada vai para outra fonte: "+r.Source+" "+r.Why);int mark=w.Count(x=>At(x,SolOne));
    Check(a.Ask(slot).Source==SolOne&&web.Pause(SolOne,Chains.Solana)==0,"o endereco continua respondendo o resto");Check(a.Ask(heavy).Source==SolTwo&&w.Count(x=>At(x,SolOne))==mark+1,"e a pergunta limitada espera");Check(NodeBoard.Now.View(Chains.Solana,a.Nodes,w.Seconds).Nodes[0].State=="respondendo","a fonte nao parou");
    // The second one asks for an account to answer that question.
    w.Rule=x=>At(x,SolTwo)&&x.Methods=="getProgramAccounts"?new WebAnswer{Status=200,Text=NetWorld.Json(((object[])SpareWeb.Json(x.Body)).Select(q=>{var d=(Dictionary<string,object>)q;return (string)d["method"]=="getGenesisHash"?NetWorld.Obj("id",d["id"],"result",w.W.SolanaSays):NetWorld.Obj("id",d["id"],"error",NetWorld.Obj("code",-32000,"message","This method requires a personal token"));}).ToArray())}:At(x,SolOne)&&x.Methods=="getProgramAccounts"?Full(10,true):At(x,SolThree)?new WebAnswer{Status=200,Text=NetWorld.Json(((object[])SpareWeb.Json(x.Body)).Select(q=>{var d=(Dictionary<string,object>)q;return NetWorld.Obj("id",d["id"],"result",(string)d["method"]=="getGenesisHash"?(object)w.W.SolanaSays:new object[0]);}).ToArray())}:null;
    var all=new[]{new ChainAsk{Method="getProgramAccounts",Args=new object[]{NetChainReader.PumpSwap}}};r=a.Ask(all);Check(r.Ok&&r.Source==SolThree&&r.Errors[0]==null,"quem nao oferece passa a vez: "+r.Source+" "+r.Why);mark=w.Count(x=>At(x,SolTwo));a.Ask(all);Check(w.Count(x=>At(x,SolTwo))==mark,"e nao e perguntado de novo");Check(a.Ask(slot).Ok,"mas serve para o resto");
    // Nobody offers: the refusal comes back as a refusal, and never as an empty list.
    var none=new NetAccess(c,StudiesP2.Operate(Chains.Solana),SolanaAdapter.Public().Skip(1).Take(1).ToArray(),()=>w.Seconds,()=>w.Now);r=none.Ask(all);Check(r.Ok&&r.Values[0]==null&&r.Errors[0]!=null&&NodeBoard.Denies(r.Errors[0]),"sem quem responda, a recusa aparece");Check(!NodeBoard.Denies(new RpcException(3,"execution reverted"))&&!NodeBoard.Denies(new RpcException(-32602,"Invalid param: could not find mint token"))&&NodeBoard.Denies(new RpcException(-32601,"")),"erro da pergunta nao e falta de oferta");
   });
   // The real answer of the public node, over HTTP: what was left of this question, and of the address.
   double t=0;try{
    PublicApi.ResetLimits();SolanaAdapter.Public();var web=new SpareWeb(()=>t,k=>true);new NetAccess(Chains.Find(Chains.Solana),StudiesP1.Solana,SolanaAdapter.Public());Func<string,WebAsk> q=m=>new WebAsk{Study=StudiesP1.Solana,Chain=Chains.Solana,Url="https://"+SolOne,Body="[]",Methods=m};
    lock(net.Limited)net.Limited.Add(SolOne);net.RetryAfter="10";net.LimitHeaders=new Dictionary<string,string>{{"x-ratelimit-method-remaining","-1"},{"x-ratelimit-rps-remaining","234"}};var one=web.Ask(q("getTokenAccountsByOwner"));Check(one.Issue==AskIssue.Limited&&one.OnlyMethod&&web.Refusal(q("getTokenAccountsByOwner"))!=null&&web.Refusal(q("getSlot"))==null,"429 de um metodo so para o metodo");t+=59;Check(web.Refusal(q("getTokenAccountsByOwner"))!=null,"a espera e a maior entre a pedida e um minuto");t+=2;Check(web.Refusal(q("getTokenAccountsByOwner"))==null,"e acaba");
    net.LimitHeaders["x-ratelimit-rps-remaining"]="0";one=web.Ask(q("getSlot"));Check(one.Issue==AskIssue.Limited&&!one.OnlyMethod&&web.Refusal(q("getBalance"))!=null,"429 do endereco para tudo");
    // A node that says when to come back is not left for an hour (long run of 01/01/2027). The sources of the agent still are.
    var said=new SpareWeb(()=>t,k=>true,()=>1);net.RetryAfter="10";net.LimitHeaders=null;var waits=new List<double>();for(int i=0;i<8;i++){said.Ask(q("getSlot"));waits.Add(Math.Round(said.Pause(SolOne,Chains.Solana)));t+=waits.Last()+1;}Check(waits.SequenceEqual(new double[]{72,144,288,360,360,360,360,360}),"no que diz quando voltar: no maximo cinco minutos: "+string.Join(" ",waits));
    net.LimitHeaders=new Dictionary<string,string>{{"x-ratelimit-method-remaining","-1"},{"x-ratelimit-rps-remaining","234"}};t+=400;for(int i=0;i<8;i++){Check(said.Ask(q("getProgramAccounts")).OnlyMethod,"limite so da pergunta "+i);if(i<7)t+=361;}t+=355;Check(said.Refusal(q("getProgramAccounts"))!=null,"a pergunta limitada espera");t+=6;Check(said.Refusal(q("getProgramAccounts"))==null,"cinco minutos tambem para uma pergunta so");net.LimitHeaders=null;
    lock(net.Limited)net.Limited.Add("dexscreener");Func<WebAsk> dex=()=>new WebAsk{Study=StudiesP1.Solana,Chain=Chains.Solana,Url="https://"+NetAccess.DexHost+"/tokens/v1/solana/x"};double last=0;for(int i=0;i<8;i++){t+=last+1;said.Ask(dex());last=said.Pause(NetAccess.DexHost,Chains.Solana);}Check(last>=3600,"as fontes do agente continuam com a espera longa: "+last);lock(net.Limited)net.Limited.Remove("dexscreener");
    // Each pause is twice the last one, never shorter than what was said, and up to a fifth longer.
    var dice=new SpareWeb(()=>t,k=>true,()=>1);net.RetryAfter=null;net.LimitHeaders=null;waits.Clear();for(int i=0;i<8;i++){dice.Ask(q("getSlot"));waits.Add(Math.Round(dice.Pause(SolOne,Chains.Solana)));t+=waits.Last()+1;}Check(waits.SequenceEqual(new double[]{72,144,288,576,1152,2304,4320,4320}),"espera progressiva com variacao: "+string.Join(" ",waits));net.RetryAfter="5000";dice.Ask(q("getSlot"));Check(dice.Pause(SolOne,Chains.Solana)>=5000,"o prazo pedido e obedecido");
    // After the limit, the scans come back by parts.
    lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;net.Spare=(a,b,h)=>"[]";t+=6001;Func<int> room=()=>{int n=0;while(n<100&&dice.Refusal(q("getSlot"))==null){dice.Ask(q("getSlot"));n++;}return n;};int first=room();t+=300;int half=room();t+=400;room();t+=61;int full=room();Check(first>0&&first<half&&half<full&&full==45,"recuperacao gradual: "+first+" "+half+" "+full);
    // One operator with two addresses and the agent: the sum has a limit, and the places of the exits stay.
    var two=new SpareWeb(()=>t,k=>true);new NetAccess(Chains.Find(Chains.Ethereum),StudiesP1.Ethereum,EthereumAdapter.Public());for(int i=0;i<70;i++)two.Heard(new object[]{"bsc-rpc.publicnode.com","","","",0,0,false,false,"util"});two.Need(SolTwo,Chains.Solana,8);int used=0;foreach(var n in new[]{new{H=SolTwo,C=Chains.Solana,S=StudiesP1.Solana},new{H=EthOne,C=Chains.Ethereum,S=StudiesP1.Ethereum}})while(used<200){var x=new WebAsk{Study=n.S,Chain=n.C,Url="https://"+n.H,Body="[]",Methods="m",Priority=StudyPriority.Position};if(two.Refusal(x)!=null)break;two.Ask(x);used++;}Check(used==120-70-8,"o operador tem um limite so, com o agente dentro e as saidas guardadas: "+used);Check(two.Refusal(new WebAsk{Study=StudiesP2.Positions,Chain=Chains.Solana,Url="https://"+SolTwo,Body="[]",Exit=true,Priority=StudyPriority.Position})==null,"e a saida ainda pergunta");
   }finally{lock(net.Limited)net.Limited.Clear();net.RetryAfter=null;net.LimitHeaders=null;net.Spare=null;PublicApi.ResetLimits();P2Clean();}
  }

  // The second node takes ten accounts in one question, and the third one five (real network, 01/01/2027).
  static void NodeFew(FakeNet net){
   Tri(w=>{
    for(int i=0;i<12;i++)w.Add(Chains.Solana,i);var c=Chains.Find(Chains.Solana);Func<NetChainReader> open=()=>new NetChainReader(c,new NetAccess(c,StudiesP2.Operate(Chains.Solana),SolanaAdapter.Public(),()=>w.Seconds,()=>w.Now));var quotes=w.W.Pools.Select(p=>new NetQuote{Key=TriWorld.Key(p),QuoteToken=p.Quote}).ToArray();
    Func<WebAsk,bool> many=x=>x.Body!=null&&x.Body.Contains("getMultipleAccounts");Func<string,int> asked=h=>w.Count(x=>many(x)&&At(x,h));var by=open();var pools=by.Pool(quotes).Pools;var full=by.Read(pools);Check(pools.All(p=>p!=null)&&full.Rows.Count==12&&full.Rows.Values.All(x=>x.Native>0)&&asked(SolOne)==2&&asked(SolTwo)==0&&!by.Narrow,"com o primeiro no, tudo em uma pergunta");
    Func<NetReservesRead,bool> same=r=>r.Ok&&r.Rows.Count==12&&r.Rows.All(x=>Close(x.Value.Native,full.Rows[x.Key].Native.Value,1e-9)&&Close(x.Value.Base,full.Rows[x.Key].Base.Value,1e-9));
    // It stops in the middle of the work: the same turn already goes to the second one, in parts.
    w.Rule=x=>At(x,SolOne)?Full():null;var two=by.Read(pools);Check(same(two)&&two.Source==SolTwo&&asked(SolTwo)==4&&by.Narrow,"na mesma leitura, o segundo responde em 4 partes: "+two.Source+" "+two.Why+" "+asked(SolTwo));Check(by.Pool(quotes).Pools.All(p=>p!=null)&&asked(SolTwo)==8,"os dados do mercado tambem");
    Check(w.Count(x=>At(x,SolTwo)&&many(x)&&TriWorld.TooMany(x)!=null)==0&&TriWorld.TooMany(w.Asked.First(x=>At(x,SolOne)&&many(x)))==null&&NodeBoard.Now.View(Chains.Solana,by.Access.Nodes,w.Seconds).Nodes[1].Bad==0,"e nunca recebe mais do que aceita");
    // A part that is missing is not a market without balance.
    int n=0;w.Rule=x=>At(x,SolOne)?Full():At(x,SolTwo)&&many(x)&&++n==3?TriWorld.Fails(AskIssue.Transient,"tempo esgotado"):At(x,SolThree)?TriWorld.Fails(AskIssue.Transient,"tempo esgotado"):null;var hole=by.Read(pools);Check(!hole.Ok&&hole.Rows.Count==0&&hole.Why!=null,"uma parte sem resposta: nenhuma reserva inventada");
    w.Rule=x=>At(x,SolOne)||At(x,SolTwo)?Full():null;w.W.Pass(1);by.Read(pools);var three=by.Read(pools);Check(same(three)&&three.Source==SolThree&&asked(SolThree)>=12,"com o terceiro, um mercado por pergunta: "+three.Source+" "+three.Why);
    w.Rule=null;w.W.Pass(4000);for(int i=0;i<12;i++){by.Access.Ask(new[]{new ChainAsk{Method="getSlot"}});w.W.Pass(11);}int mark=asked(SolOne);var back=by.Read(pools);Check(same(back)&&back.Source==SolOne&&asked(SolOne)==mark+1&&!by.Narrow,"o primeiro volta, e com ele a pergunta unica");
   });
   // The refusal of one question, over HTTP. A page of error is another thing: there the address is what failed.
   double t=0;try{
    PublicApi.ResetLimits();var web=new SpareWeb(()=>t,k=>true);new NetAccess(Chains.Find(Chains.Solana),StudiesP1.Solana,SolanaAdapter.Public());Func<string,WebAsk> q=m=>new WebAsk{Study=StudiesP1.Solana,Chain=Chains.Solana,Url="https://"+SolOne,Body="[]",Methods=m};string say="{\"jsonrpc\":\"2.0\",\"error\":{\"code\":-32602,\"message\":\"A maximum of 10 accounts is allowed.\"},\"id\":1}";
    net.Spare=(a,b,h)=>{h.StatusCode=403;return say;};var one=web.Ask(q("getMultipleAccounts"));Check(one.Issue==AskIssue.BadRequest&&one.Status==403&&one.OnlyMethod&&web.Refusal(q("getMultipleAccounts"))!=null&&web.Refusal(q("getSlot"))==null,"a recusa e so da pergunta: "+one.Why);say="<html>proibido</html>";one=web.Ask(q("getSlot"));Check(one.Issue==AskIssue.BadRequest&&!one.OnlyMethod,"uma pagina de erro nao e recusa da pergunta");
   }finally{net.Spare=null;PublicApi.ResetLimits();P2Clean();}
  }

  // The node of the person: first in the list, and its address is nowhere.
  static void NodeOwn(FakeNet net){
   string dir=NewFolder(),secret="CHAVE-DE-TESTE-9f31",host="no-de-teste.exemplo.com",url="https://"+host+"/v2/"+secret;try{
    Check(OwnNode.Flaw("http://x.y/1")!=null&&OwnNode.Flaw("https://eu:senha@x.y/")!=null&&OwnNode.Flaw("nada")!=null&&OwnNode.Flaw("https://"+NetAccess.DexHost+"/")!=null&&OwnNode.Flaw(url)==null&&new[]{"http://x.y/"+secret,"https://eu:"+secret+"@x.y/"}.All(x=>!OwnNode.Flaw(x).Contains(secret)),"o que nao pode ser usado, sem repetir o endereco");
    Check(OwnNode.Save(dir,Chains.Bsc,url)!=null,"a BNB Chain nao usa");string no=OwnNode.Save(dir,Chains.Solana,url);Check(no==null,"guardado: "+no);var bytes=File.ReadAllBytes(Path.Combine(dir,OwnNode.FileName));Check(!Encoding.UTF8.GetString(bytes).Contains(secret)&&!Encoding.Unicode.GetString(bytes).Contains(secret)&&!Encoding.UTF8.GetString(bytes).Contains(host),"cifrado no disco");
    OwnNode.Forget();Check(OwnNode.Of(Chains.Solana)==null&&OwnNode.Load(dir)&&OwnNode.Of(Chains.Solana).Url==url,"volta ao abrir");
    var w=new TriWorld();SpareWeb.Now=Wired(w);string logs=NewFolder();DiagnosticsLog.Init(logs);var heard=new List<string>();foreach(var file in new[]{"api_health","redes_falhas"})LogTaps.Listen("teste nos",file,row=>{lock(heard)heard.Add(string.Join(" ",row.Select(x=>Convert.ToString(x))));});
    var a=new NetAccess(Chains.Find(Chains.Solana),StudiesP2.Operate(Chains.Solana),SolanaAdapter.Public(),()=>w.Seconds,()=>w.Now);var ask=new[]{new ChainAsk{Method="getSlot"}};var r=a.Ask(ask);Check(r.Ok&&r.Source==OwnNode.Label&&w.Asked.Last().Url==url,"o proprio vem primeiro: "+r.Source);w.Rule=x=>At(x,host)?Full():null;r=a.Ask(ask);Check(r.Ok&&r.Source==SolOne,"e os publicos ficam de reserva");
    w.Rule=x=>{if(At(x,host))throw new IOException("falha em "+url);return null;};w.W.Pass(4000);a.Ask(ask);var v=NodeBoard.Now.View(Chains.Solana,a.Nodes,w.Seconds);string shown=string.Join("\n",v.Nodes.Select(NodeBoard.Text))+"\n"+v.Cause+"\n"+string.Join("\n",a.View(s=>s.Select(x=>x.Host+x.LastFault).ToArray()));DiagnosticsLog.Flush();
    string written=string.Join("\n",Directory.GetFiles(logs,"*",SearchOption.AllDirectories).Select(f=>{using(var s=new StreamReader(new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)))return s.ReadToEnd();}));Check(heard.Count>0&&written.Length>0&&shown.Contains(OwnNode.Label)&&new[]{shown,written,string.Join("\n",heard)}.All(x=>!x.Contains(secret)&&!x.Contains(host)),"nem a chave nem o endereco saem na tela ou nos registros");
    Check(new NetAccess(Chains.Find(Chains.Bsc),StudiesP1.Bsc,new NetNode[0]).Nodes.Length==0,"quem nao usa nos continua sem");Check(OwnNode.Save(dir,Chains.Solana," ")==null&&!File.Exists(Path.Combine(dir,OwnNode.FileName))&&a.Nodes.Length==3,"retirado, o arquivo sai");
    File.WriteAllText(Path.Combine(dir,OwnNode.FileName),"estragado");Check(!OwnNode.Load(dir)&&OwnNode.Of(Chains.Solana)==null,"arquivo ilegivel: seguem as fontes publicas");
   }finally{OwnNode.Forget();LogTaps.Reset();P2Clean();try{Directory.Delete(dir,true);}catch(Exception){}}
  }

  // The markets that Pump.fun creates, read in the chain: announced or not.
  static void NodeMoves(){Tri(w=>{
   var old=w.Add(Chains.Solana,1);old.Born=w.Now.AddHours(-2);w.Migrate(old).At=w.Now.AddHours(-2);var s=w.Open(Chains.Solana);w.Run(70,s);Check(s.Counts["migracoes"]==0&&!w.Asked.Any(a=>a.Body!=null&&a.Body.Contains("getTransaction")),"ao abrir, o que e antigo nao e lido");
   // Created now, and DEX Screener shows it two minutes later.
   var p=w.Add(Chains.Solana,2);p.Hidden=true;p.Born=w.Now;w.Migrate(p);w.Migrate(p,false);w.Migrate(p).Failed=true;w.Run(40,s);int found;s.Counts.TryGetValue("migracoes",out found);Check(found==1&&s.Counts["migracoes_repetidas"]==1&&s.Awaiting==1&&s.Candidates().All(x=>x.Key.Pair!=p.Pair),"um mercado novo; a ordem repetida e a que falhou nao sao outro: "+found);
   w.Run(80,s);p.Hidden=false;w.Run(200,s);var c=s.Candidates().SingleOrDefault(x=>x.Key.Pair==p.Pair);Check(c!=null&&c.From.StartsWith(PumpMigrations.From)&&c.Why==null,"cotado quando a fonte passa a mostrar: "+(c==null?"ausente":c.From+" "+c.Why));string told=s.Delays.Single(x=>x.StartsWith(PumpMigrations.From));Check(told.Contains("1 mercados criados")&&told.Contains("da criação à descoberta")&&told.Contains("primeiro preço"),"os dois atrasos, separados: "+told);
   int asked=w.Count(a=>a.Body!=null&&a.Body.Contains("getTransaction"));w.Run(300,s);Check(w.Count(a=>a.Body!=null&&a.Body.Contains("getTransaction"))==asked,"cada assinatura e lida uma vez: "+asked);
   // A token of the curve, announced: it takes no place of a market, and the migration brings it back at once.
   var q=w.Add(Chains.Solana,3,"pumpfun",.002,0);w.Run(500,s);Check(s.Curved==1&&s.Counts["na_curva"]==1&&s.Candidates().All(x=>x.Key.Address!=q.Token),"na curva nao e mercado: "+s.Curved);
   q.Dex="pumpswap";q.Liquidity=40000;w.Virtual[q.Pair]=30;w.Migrate(q);w.Run(60,s);Check(s.Curved==0&&s.Counts["saiu_da_curva"]==1&&s.Candidates().Any(x=>x.Key.Address==q.Token&&x.Why==null),"migrou e ja tem preco");
   // The node does not answer for some minutes, or does not have the transaction yet: nothing is lost and nothing is counted twice.
   var r=w.Add(Chains.Solana,4);w.Migrate(r);w.Rule=a=>a.Chain==Chains.Solana&&!TriWorld.Dex(a)?Full(20):null;w.Run(240,s);int before=s.Counts["migracoes"];w.Rule=null;w.Run(200,s);Check(s.Counts["migracoes"]==before+1&&s.Candidates().Any(x=>x.Key.Address==r.Token),"depois da falha, retoma de onde parou: "+before+" "+s.Counts["migracoes"]);
   var late=w.Add(Chains.Solana,5);var move=w.Migrate(late);move.Hidden=true;w.Run(40,s);move.Hidden=false;w.Run(60,s);Check(s.Counts["migracoes"]==before+2&&!s.Counts.ContainsKey("migracoes_nao_lidas"),"ainda nao disponivel nao e sem mercado");
   // More than one page while the scanner was away: what is new is read, and the hole is said.
   for(int i=0;i<PumpMigrations.Limit+20;i++)w.Migrate(late,false);w.Run(1200,s);Check(s.Counts["migracoes_repetidas"]==1+PumpMigrations.Limit,"uma pagina cheia: "+s.Counts["migracoes_repetidas"]);
   Check(w.Asked.Where(a=>a.Body!=null&&a.Body.Contains("getTransaction")).All(a=>!a.Exit)&&DexCoverage.All.Count(d=>d.Chain==Chains.Solana)>=6&&DexCoverage.All.All(d=>d.Why!=""&&Chains.Find(d.Chain)!=null),"so com a cota do scanner");
   // A strange answer is no market.
   Check(PublicApi.SolanaMigration(null)==null&&PublicApi.SolanaMigration(SpareWeb.Json("{\"meta\":{\"err\":null,\"innerInstructions\":[{\"instructions\":[{\"programId\":\""+NetChainReader.PumpSwap+"\",\"data\":\"Qa1aXaeHmNn\",\"accounts\":[]}]}]}}"))==null,"outra instrucao do mesmo programa");
  });}

  // Real news, studies of two networks and the agent in the same minutes. Each one in its own line, and the lines add up to what was recorded.
  static void NodeCounts(FakeNet net){
   P2Clean();PublicApi.ResetLimits();string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(dir);var w=new TriWorld();SpareWeb.Now=Wired(w);Studies.Use(new Dictionary<string,bool>{{StudiesP1.Solana,true},{StudiesP2.Solana,true},{StudiesP2.Ethereum,true}});try{
    Func<Dictionary<string,int[]>> read=()=>HealthBySource().ToDictionary(x=>x.Name,x=>new[]{x.Sent,x.Usable,x.Limited,x.Failed});var was=read();Func<string,int,int> more=(name,i)=>{int[] a,b;read().TryGetValue(name,out b);return (b==null?0:b[i])-(was.TryGetValue(name,out a)?a[i]:0);};
    int lines=0;LogTaps.Listen("teste contagem","api_health",v=>{lines++;});
    net.Rss="<rss><channel><item><title>Primeira</title></item><item><title><![CDATA[Segunda]]></title></item></channel></rss>";var news=PublicApi.News();Check(news.Count==2,"noticias de verdade, pelo mesmo caminho do programa");DiagnosticsLog.Api("cointelegraph.com","/rss","","Timeout",9000,0,true);
    w.Rule=x=>At(x,SolOne)?Full():null;Func<string,string,string,WebAnswer> ask=(study,chain,url)=>SpareWeb.Now.Ask(new WebAsk{Study=study,Chain=chain,Url=url,Body=url.Contains(NetAccess.DexHost)?null:"[]",Priority=StudyPriority.Normal});
    w.Add(Chains.Solana,1);for(int i=0;i<3;i++)Check(ask(StudiesP1.Solana,Chains.Solana,"https://"+NetAccess.DexHost+"/token-profiles/latest/v1").Ok,"lista");Check(!ask(StudiesP1.Solana,Chains.Solana,"https://"+SolOne).Ok,"limite do no");ask(StudiesP2.Ethereum,Chains.Ethereum,"https://"+NetAccess.DexHost+"/token-boosts/latest/v1");
    Check(more("Notícias (Cointelegraph)",0)==2&&more("Notícias (Cointelegraph)",1)==1&&more("Notícias (Cointelegraph)",2)==0&&more("Notícias (Cointelegraph)",3)==1,"as noticias contam so as noticias");
    Check(more("Estudos, DEX Screener na Solana",0)==3&&more("Estudos, DEX Screener na Solana",1)==3&&more("Estudos, Nó Solana 1 (Solana Foundation)",2)==1&&more("Redes, DEX Screener na Ethereum",0)==1,"cada estudo, rede e operador na sua linha: "+string.Join("; ",read().Keys));
    Check(more("DEX Screener",0)==0&&more("RPC BNB",0)==0&&!read().ContainsKey("Notícias (RSS)"),"o agente nao recebe nada dos estudos");Check(read().Keys.Sum(k=>more(k,0))==lines&&lines==7,"a soma das linhas e o que foi gravado: "+lines);
    DiagnosticsLog.Api("estudo P1 Nó publicnode ethereum","/","","ConnectFailure",5,0,true);Check(more("RPC BNB",0)==0,"nem pelo nome do servidor");
    // The summary of the hours has the same lines. An hour of an old build keeps its sum, and says what it is.
    var log=new StabilityLog("teste");log.Sources(DateTime.UtcNow,HealthBySource());log.Add(DateTime.UtcNow,h=>h.Sources["Notícias (RSS)"]=new[]{30,30,20,10});string text=SourceLabel(log.Report(new Trade[0]));Check(text.Contains("Notícias (Cointelegraph)")&&text.Contains("Estudos, Nó Solana 1 (Solana Foundation)")&&text.Contains("Notícias (RSS) e estudos, contagem até a build 529"),"o resumo de estabilidade separa igual");
   }finally{net.Rss=null;LogTaps.Reset();P2Clean();PublicApi.ResetLimits();DiagnosticsLog.Close();try{Directory.Delete(dir,true);}catch(Exception){}}
  }

  // The whole package, with the address kept in the folder of the program.
  static void NodeZip(FakeNet net){
   P2Clean();string dir=NewFolder(),root=NewFolder();try{
    Check(OwnNode.Save(dir,Chains.Solana,"https://no-de-teste.exemplo.com/CHAVE-DE-TESTE-9f31")==null,"guardado");
    using(var f=Open(dir)){Check(OwnNode.Of(Chains.Solana)!=null,"lido ao abrir");string zip=Path.Combine(root,"d.zip"),open=Path.Combine(root,"aberto");var done=f.ExportTo(zip);while(!done.IsCompleted){Application.DoEvents();System.Threading.Thread.Sleep(5);}DiagnosticZip.Extract(zip,open);var inside=Directory.GetFiles(open,"*",SearchOption.AllDirectories);
     Check(inside.Length>10&&File.Exists(Path.Combine(dir,OwnNode.FileName))&&inside.All(x=>Path.GetFileName(x)!=OwnNode.FileName)&&inside.Select(x=>File.ReadAllText(x)).All(x=>!x.Contains("CHAVE-DE-TESTE")&&!x.Contains("no-de-teste.exemplo")),"o ZIP completo nao leva o endereco nem a chave");}
   }finally{OwnNode.Forget();P2Clean();try{Directory.Delete(dir,true);Directory.Delete(root,true);}catch(Exception){}}
  }

  sealed class DayCount {public int Asks,Minute,Most;public double From=double.NegativeInfinity;public void Add(double t){Asks++;if(t-From>=60){From=t;Minute=0;}Most=Math.Max(Most,++Minute);}}
  // A day with the first node of Solana refusing everything. A position is open in each network, the old observation is on, and the agent of BNB Chain works at the same time.
  static void NodeDay(){Tri(w=>{
   var dice=new Random(7);var web=Wired(w,()=>dice.NextDouble());SpareWeb.Now=web;for(int i=0;i<12;i++){w.Add(Chains.Solana,i);w.Add(Chains.Ethereum,i,i%2==0?"v2":"v3");}
   var hosts=new Dictionary<string,DayCount>();var refusedAt=new List<double>();int early=0;double until=0;
   w.Rule=x=>{string h=new Uri(x.Url).Host;DayCount n;if(!hosts.TryGetValue(h,out n))hosts[h]=n=new DayCount();n.Add(w.Seconds);if(h!=SolOne)return null;if(w.Seconds<until)early++;refusedAt.Add(w.Seconds);until=w.Seconds+30;return Full(30);};
   var sol=w.Open(Chains.Solana);var eth=w.Open(Chains.Ethereum);var old=w.W.Observe(Chains.Solana,NewFolder());var ps=w.W.Pools.First(p=>p.Chain==Chains.Solana);var pe=w.W.Pools.First(p=>p.Chain==Chains.Ethereum);w.Run(120,sol,eth);sol.Hold(new[]{TriWorld.Key(ps)});eth.Hold(new[]{TriWorld.Key(pe)});w.Run(60,sol,eth);
   int looks=0,bad=0,badEth=0,worst=0,fromChain=0,whole=0;string why=null;for(double end=w.Seconds+86400;w.Seconds<end;){
    for(int i=0;i<6;i++){web.Heard(new object[]{"bsc-rpc.publicnode.com","","","",0,0,false,false,"util"});web.Heard(new object[]{NetAccess.DexHost,"","","",0,0,false,false,"util"});for(int k=0;k<5;k++)old.Step();w.Run(10,sol,eth);}looks++;var x=sol.Price(TriWorld.Key(ps));var y=eth.Price(TriWorld.Key(pe));if(!x.Ok){bad++;why=x.Why;}else if(x.Origin=="cadeia")fromChain++;if(!y.Ok)badEth++;if(sol.Health().Degraded)worst++;if(looks<1380&&eth.Candidates().Count(z=>z.Quote!=null)>=11&&sol.Candidates().Count(z=>z.Quote!=null)>=11)whole++;
   }
   var h1=sol.Health();Console.WriteLine("  24 h: "+string.Join("; ",hosts.OrderBy(x=>x.Key).Select(x=>x.Key+" "+x.Value.Asks+" consultas, pico "+x.Value.Most+" por minuto")));
   Check(bad==0&&badEth==0&&fromChain>looks*.95,"as posicoes das duas redes nunca ficaram sem preco: "+bad+" "+badEth+" "+fromChain+" de "+looks+" "+why);Check(worst==0&&h1.Working&&h1.Nodes[0].State!="respondendo"&&h1.Nodes[1].State=="respondendo","a segunda fonte segurou o dia todo");
   Check(early==0&&refusedAt.Count>20&&refusedAt.Count<60,"a fonte que recusa e tentada pouco, e nunca antes do prazo: "+refusedAt.Count+" "+early);var gaps=refusedAt.Zip(refusedAt.Skip(1),(a,b)=>b-a).ToArray();Check(gaps.Skip(gaps.Length/2).All(g=>g>=3600)&&gaps.Max()<=3600*1.2+120,"no fim, uma tentativa por hora, com variacao: "+gaps.Max());
   Check(whole>=1379*.99,"as duas redes seguem com os mercados cotados, ate o prazo de um dia de cada um: "+whole+" de 1379");Check(old.Summary(true).Decimals==old.Summary(true).Open&&old.Summary(true).Open>0,"a observacao da P1 le as casas decimais: "+old.Summary(true).Decimals+" de "+old.Summary(true).Open+" "+old.Summary(true).LastFault);
   foreach(var n in SpareWeb.Sources){DayCount d;if(hosts.TryGetValue(n.Host,out d))Check(d.Most<=n.PerMinute*2,"nenhuma fonte passou da cota: "+n.Host+" "+d.Most);}Check(hosts[NetAccess.DexHost].Most<=2*36&&hosts[SolThree==null?SolTwo:SolTwo].Most<=40*2,"o agente ficou com a reserva dele");
   // It comes back: within the hour it is used again, little by little.
   w.Rule=null;double back=w.Seconds;while(sol.Health().Nodes[0].State!="respondendo"&&w.Seconds-back<5000)w.Run(30,sol,eth);Check(w.Seconds-back<=3600*1.2+120,"a fonte volta a ser usada: "+(w.Seconds-back)+" s");sol.Stop();eth.Stop();old.Stop();
  });}

  // No node of Solana answers, with a position open. The declared price goes on, nobody invents the one of the chain, and a purchase has no second source.
  static void NodeDark(){Tri(w=>{
   var web=Wired(w);SpareWeb.Now=web;for(int i=0;i<4;i++){w.Add(Chains.Solana,i);w.Add(Chains.Ethereum,i);}var sol=w.Open(Chains.Solana);var eth=w.Open(Chains.Ethereum);var p=w.W.Pools.First(x=>x.Chain==Chains.Solana);var q=w.W.Pools.Last(x=>x.Chain==Chains.Solana);w.Run(120,sol,eth);sol.Hold(new[]{TriWorld.Key(p)});w.Run(60,sol,eth);
   Check(sol.Price(TriWorld.Key(p)).Origin=="cadeia"&&!sol.Health().Degraded&&sol.Health().Nodes.Length==3,"antes, o preco vem da cadeia");Func<WebAsk,bool> node=a=>a.Chain==Chains.Solana&&!TriWorld.Dex(a);w.Rule=a=>node(a)?Full(20):null;var lost=w.Now;w.Run(600,sol,eth);
   var h=sol.Health();Check(h.Degraded&&h.ChainCause.Contains("limite")&&Math.Abs((h.ChainLastGood-lost).TotalSeconds)<15&&Math.Abs(h.ChainSilentSeconds.Value-600)<15&&h.ChainNextTry>=w.Now&&h.ChainNextTry<w.Now.AddHours(1.3)&&h.State.StartsWith("cadeia sem resposta"),"degradada, com causa, ultima resposta, tempo e proxima tentativa: "+h.State+" "+h.ChainSilentSeconds+" "+h.ChainNextTry);
   var px=sol.Price(TriWorld.Key(p));Check(px.Ok&&px.Origin=="DEX Screener"&&(w.Now-px.At).TotalSeconds<=NetScanner.PriceFresh,"a posicao segue vigiada pelo preco declarado: "+px.Origin+" "+px.Why);Check(!sol.Cross(TriWorld.Key(q)).Ok,"uma compra nao tem a segunda fonte");Check(!eth.Health().Degraded&&eth.Cross(TriWorld.Key(w.W.Pools.First(z=>z.Chain==Chains.Ethereum))).Ok,"a Ethereum nao sente");
   // And without DEX Screener there is no price at all. The last one is not sold as if it were of now.
   w.Rule=a=>a.Chain==Chains.Solana?Full(20):null;w.Run(120,sol,eth);px=sol.Price(TriWorld.Key(p));Check(!px.Ok&&!px.Price.HasValue&&px.Why!=null,"sem nenhuma fonte nao ha preco: "+px.Why);int tries=w.Count(a=>a.Chain==Chains.Solana&&a.Exit);w.Run(600,sol,eth);int more=w.Count(a=>a.Chain==Chains.Solana&&a.Exit)-tries;Check(more>10&&more<=4*31,"as saidas continuam tentando, sem insistir: "+more);
   w.Rule=null;double since=w.Seconds;while(!sol.Price(TriWorld.Key(p)).Ok&&w.Seconds-since<120)w.Run(2,sol,eth);Check(w.Seconds-since<=36,"a fonte volta e o preco tambem: "+(w.Seconds-since)+" s");w.Run(30,sol,eth);Check(!sol.Health().Degraded&&sol.Health().ChainCause==null,"deixa de estar degradada");
   // Garbage, a dead connection and a wrong network in every node are also no answer.
   foreach(var bad in new[]{new WebAnswer{Text="<html>",Status=200},TriWorld.Fails(AskIssue.Transient,"tempo esgotado"),new WebAnswer{Text="[{\"id\":1,\"result\":\"x\"}]",Status=200}}){w.Rule=a=>node(a)?new WebAnswer{Issue=bad.Issue,Why=bad.Why,Text=bad.Text,Status=bad.Status}:null;w.Run(200,sol,eth);Check(sol.Health().Degraded&&sol.Price(TriWorld.Key(p)).Ok,"fonte inutil: "+bad.Text+bad.Why+" "+sol.Health().State+" "+sol.Health().ChainSilentSeconds+" "+sol.Price(TriWorld.Key(p)).Why);w.Rule=null;w.Run(4500,sol,eth);Check(!sol.Health().Degraded,"volta: "+sol.Health().ChainCause);}sol.Stop();eth.Stop();
  });}

  // A small pool of PumpSwap pays more than its balances say, because of the virtual reserve. That is not an error of decimals.
  static void NodeUnits(){Tri(w=>{
   Func<double,double,string,NetQuote> q=(ratio,coins,dex)=>new NetQuote{Key=new AssetKey(SolToken,SolPair,dex,Chains.Solana),Labels=dex=="raydium"?new[]{"v2"}:new string[0],LiqBase=1e9,LiqQuote=coins,PriceNative=coins/1e9*ratio,Price=1,Liquidity=1};
   Check(!NetQuality.WrongUnits(q(10,2,"pumpswap"))&&!NetQuality.WrongUnits(q(100,.2,"pumpswap"))&&!NetQuality.WrongUnits(q(1,100,"pumpswap")),"a reserva virtual explica o preco acima dos saldos");Check(NetQuality.WrongUnits(q(.1,2,"pumpswap"))&&NetQuality.WrongUnits(q(.001,100,"pumpswap")),"abaixo deles, nao");Check(NetQuality.WrongUnits(q(10,2,"raydium"))&&NetQuality.WrongUnits(q(.01,2,"raydium")),"nos outros pools, as duas direcoes continuam suspeitas");
   // A real fall: the coins leave the pool and the distance passes by ten. The price of the position stays.
   var p=w.Add(Chains.Solana,1,null,.002,40000);var s=w.Open(Chains.Solana);w.Run(60,s);s.Hold(new[]{TriWorld.Key(p)});w.Run(30,s);double paid=17.3/9;p.LiqQuote=paid;p.LiqBase=(paid+17.3)/p.Native;p.Price*=.3;p.Native*=.3;p.Liquidity=1300;w.Rule=a=>TriWorld.Dex(a)?null:TriWorld.Fails(AskIssue.Transient,"HTTP 503",503);p.LiqBase=(paid+17.3)/p.Native;w.Run(60,s);var x=s.Price(TriWorld.Key(p));Check(x.Ok&&x.Origin=="DEX Screener"&&x.Price<.002*.35,"a queda chega a posicao mesmo sem a cadeia: "+x.Why);s.Stop();
  });}
 }
}
