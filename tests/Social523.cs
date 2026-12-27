// Testes da inteligencia social (build 523). Publicacoes, contas, tokens e o servidor do J7 daqui sao simulados.
// Nada aqui se conecta ao J7 Tracker: o formato segue a documentacao publica, ainda nao conferida com o servico real.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Socket.IO server on this computer that speaks only what the documentation describes, and can fail on purpose.
 sealed class FakeJ7:IDisposable {
  readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);readonly List<TcpClient> clients=new List<TcpClient>();volatile bool closed;
  public readonly List<string> Got=new List<string>();public string Refuse,AuthError;public bool Silent,Drop,Reject;public int Connections;public string Backlog="[]";public int PingEvery=25000,PingWait=20000;
  public string Url {get{return "ws://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port;}}
  public FakeJ7(){listener.Start();new Thread(()=>{while(!closed)try{var c=listener.AcceptTcpClient();lock(clients)clients.Add(c);new Thread(()=>Serve(c)){IsBackground=true}.Start();}catch{return;}}){IsBackground=true}.Start();}
  public void Dispose(){closed=true;listener.Stop();Cut();}
  public void Cut(){lock(clients){foreach(var c in clients)try{c.Close();}catch{}clients.Clear();}}
  public void Send(string text,int piece=0){lock(clients)foreach(var c in clients)try{Frame(c.GetStream(),text,piece);}catch{}}
  static void Frame(Stream s,string text,int piece){
   var all=Encoding.UTF8.GetBytes(text);if(piece<=0)piece=Math.Max(1,all.Length);lock(s)for(int at=0;at<all.Length;at+=piece){int n=Math.Min(piece,all.Length-at);bool last=at+n>=all.Length;var h=new List<byte>{(byte)((at==0?1:0)|(last?0x80:0))};
    if(n<126)h.Add((byte)n);else if(n<65536){h.Add(126);h.Add((byte)(n>>8));h.Add((byte)n);}else{h.Add(127);for(int i=7;i>=0;i--)h.Add((byte)((long)n>>(8*i)));}s.Write(h.ToArray(),0,h.Count);s.Write(all,at,n);}s.Flush();
  }
  static byte[] Take(Stream s,int n){var b=new byte[n];int at=0;while(at<n){int r=s.Read(b,at,n-at);if(r<=0)throw new IOException();at+=r;}return b;}
  void Serve(TcpClient c){
   try{var s=c.GetStream();var head=new StringBuilder();while(!head.ToString().EndsWith("\r\n\r\n",StringComparison.Ordinal))head.Append((char)Take(s,1)[0]);Interlocked.Increment(ref Connections);lock(Got)Got.Add("GET "+head.ToString().Split(' ')[1]);
    if(Reject){var no=Encoding.ASCII.GetBytes("HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\n\r\n");s.Write(no,0,no.Length);c.Close();return;}
    string key=head.ToString().Split('\n').First(l=>l.StartsWith("Sec-WebSocket-Key",StringComparison.OrdinalIgnoreCase)).Split(new[]{':'},2)[1].Trim();string accept;using(var h=SHA1.Create())accept=Convert.ToBase64String(h.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
    var ok=Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "+accept+"\r\n\r\n");s.Write(ok,0,ok.Length);if(Silent)return;
    Frame(s,"0{\"sid\":\"simulado\",\"upgrades\":[],\"pingInterval\":"+PingEvery+",\"pingTimeout\":"+PingWait+"}",0);
    for(;;){var h=Take(s,2);int code=h[0]&15,n=h[1]&127;if(n==126){var x=Take(s,2);n=x[0]<<8|x[1];}var mask=Take(s,4);var body=Take(s,n);for(int i=0;i<n;i++)body[i]^=mask[i%4];if(code==8)return;if(code!=1)continue;string text=Encoding.UTF8.GetString(body);lock(Got)Got.Add(text);
     if(text.StartsWith("40",StringComparison.Ordinal)){if(Refuse!=null)Frame(s,"44{\"message\":\""+Refuse+"\"}",0);else Frame(s,"40{\"sid\":\"x\"}",0);}
     else if(text.StartsWith("42[\"user_connected\"",StringComparison.Ordinal)){if(AuthError!=null)Frame(s,"42[\"auth_error\",{\"error\":\""+AuthError+"\"}]",0);else if(Drop)c.Close();else Frame(s,"42[\"initialTweets\","+Backlog+"]",0);}}
   }catch{}
  }
 }

 public partial class MainForm {
  static Dictionary<string,Action> Social523(FakeNet net){return new Dictionary<string,Action>{{"523 leitura dos eventos",Events523},{"523 memoria e repeticoes",Memory523},{"523 sem uso do futuro",AsOf523},{"523 termos",Terms523},{"523 estagios",Stages523},{"523 engajamento artificial",Spam523},{"523 originais e copias",Copies523},{"523 registro local",Journal523},{"523 conexao simulada",Client523},{"523 cobertura",()=>Coverage523(net)},{"523 cotacao recusada",()=>Refused523(net)},{"523 programa",()=>Program523(net)},{"523 volume",Load523}};}
  static readonly DateTime S0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);
  static readonly JavaScriptSerializer Js=new JavaScriptSerializer{MaxJsonLength=50000000};
  static object Json(string s){return ((object[])Js.DeserializeObject("["+s.Replace('\'','"')+"]"))[0];}
  static SocialItem One(string name,string json){bool known;var l=J7Feed.Read(name,Json(json),S0,out known);Check(known,"evento conhecido: "+name);return l.SingleOrDefault();}
  static int serial523;
  static SocialItem Post(string who,string text,double minute,double? followers=1000,string type="TWEET",double delay=0){return new SocialItem{Source="J7",Id="p"+(++serial523),Platform="X",Type=type,Handle=who,Name=who,Text=text,Published=S0.AddMinutes(minute),Received=S0.AddMinutes(minute).AddSeconds(delay),Followers=followers};}
  static SocialItem Link523(double minute,bool on){return new SocialItem{Kind="link",Source="J7",Online=on,Received=S0.AddMinutes(minute)};}
  static SocialMemory Fed(IEnumerable<SocialItem> items){var m=new SocialMemory();m.Apply(Link523(-600,true));foreach(var x in items.OrderBy(x=>x.Received))m.Apply(x);return m;}
  static readonly SocialToken[] NoTokens=new SocialToken[0];
  static string Addr(char c){return "0x"+new string(c,40);}
  static SocialToken Coin(char c,string symbol,double? minute,double liquidity=20000){return new SocialToken{Address=Addr(c),Symbol=symbol,Name=symbol,Pair=Addr('9'),Dex="pancakeswap",Created=minute.HasValue?(DateTime?)S0.AddMinutes(minute.Value):null,Seen=S0,Liquidity=liquidity};}

  static void Events523(){
   var x=One("tweet","{'id':'10','createdAt':'2026-01-05T11:59:58.500Z','type':'TWEET','author':{'handle':'@Alguem','name':'Alguém','verified':true,'followersCount':120000},'text':'Olha $LUA "+Addr('A')+"','metrics':{'likes':5,'quotes':0,'replies':1,'retweets':2,'views':90}}");
   Check(x.Handle=="alguem"&&x.Followers==120000&&x.Likes==5&&x.Verified==true&&x.Published==new DateTime(2026,1,5,11,59,58,500,DateTimeKind.Utc)&&x.Received==S0&&x.Source=="J7","publicacao completa");
   Check(One("tweet","{'id':'11','createdAt':1767614398500,'author':{'handle':'a','followersCount':0},'text':'x','contractAddress':'"+Addr('b')+"'}").Published==x.Published,"hora em milissegundos");x=One("tweet_update","{'id':'11','author':{'handle':'a','followersCount':0},'text':'x','contractAddress':'"+Addr('b')+"'}");Check(x.Followers==null&&!x.Published.HasValue&&x.Quoted.Contains(Addr('b')),"zero seguidores parcial nao e valor, contrato em campo proprio e lido");
   Check(J7Feed.Time("Mon Jan 05 11:59:58 +0000 2026")==new DateTime(2026,1,5,11,59,58,DateTimeKind.Utc)&&J7Feed.Time("ontem")==null&&J7Feed.Time(12)==null&&J7Feed.Time(null)==null,"formatos de hora");
   x=One("tweet","{'id':'12','type':'QUOTE','author':{'handle':'a'},'text':'isto','quotedTweet':{'handle':'b','text':'texto citado','quotedTweet':{'text':'mais fundo'}}}");Check(x.Type=="QUOTE"&&x.Quoted.Contains("texto citado")&&x.Quoted.Contains("mais fundo"),"citacao");Check(One("tweet","{'id':'13','isRetweet':true,'type':'RETWEET','author':{'handle':'a'},'text':'t'}").Type=="RETWEET","repostagem");
   x=One("external_message","{'id':'t1','createdAt':'2026-01-05T11:00:00Z','type':'EXTERNAL','source':'external','platform':'TRUTH SOCIAL','isTruthSocial':true,'author':{'handle':'conta','name':'C','verified':true},'text':'A &amp; B &#39;c&#39;'}");Check(x.Platform=="TRUTH SOCIAL"&&x.Text=="A & B 'c'"&&!x.Followers.HasValue,"outra rede, texto decodificado, seguidores desconhecidos");
   Check(One("external_message","{'id':'w','isWebhook':true,'type':'WEBHOOK','text':'aviso do J7'}")==null,"aviso do proprio J7 fica fora");Check(One("external_message","{'id':'y1','type':'YOUTUBE_DELETION','videoId':'v'}").Kind=="delete","video apagado");Check(One("external_message","{'id':'y1','type':'TIKTOK_VIDEO_UPDATE'}")==null,"midia ignorada");
   Check(One("tweet_deleted","{'id':'10','deletedTweet':null,'tweet':{'id':'10'}}").Kind=="delete","publicacao apagada");
   x=One("following_update","{'id':'follow_1_2_1767614398500','user':{'handle':'Grande','metrics':{'followers':5000000}},'following':{'handle':'Nova','profile':{'name':'Conta Nova'}},'others':[]}");Check(x.Type=="SEGUIU"&&x.Text.Contains("@nova (Conta Nova)")&&x.Published.HasValue&&x.Followers==5000000,"conta seguiu outra");
   x=One("profile_update","{'user':{'handle':'g','profile':{'name':'Novo','description':'agora capivara'}},'before':{'handle':'g','profile':{'name':'Velho','description':{'text':'antes'}}}}");Check(x.Type=="PERFIL"&&x.Text.Contains("Velho > Novo")&&x.Text.Contains("agora capivara"),"mudanca de perfil");
   Check(One("profile_update","{'user':{'handle':'g','profile':{'name':'N'}},'before':{'handle':'g','profile':{'name':'N'}}}")==null,"perfil sem mudanca de texto");
   bool known;var list=J7Feed.Read("initialTweets",Json("[{'id':'1','author':{'handle':'a'},'text':'x'},{'id':'2','source':'external','platform':'INSTAGRAM','author':{'handle':'b'},'text':'y'},{'id':'3','isWebhook':true,'source':'webhook'},null,7]"),S0,out known);Check(list.Count==2&&list.All(i=>i.Backlog),"historico misto");
   J7Feed.Read("evento_novo",Json("{}"),S0,out known);Check(!known,"evento desconhecido e contado");
   foreach(var bad in new[]{"null","7","[]","{}","['x']","{'id':{},'author':[],'text':[1],'metrics':'x','quotedTweet':3}"})foreach(var name in new[]{"tweet","tweet_update","tweet_deleted","external_message","following_update","profile_update","profile_pinned_update","affiliated_update","initialTweets","unfollowing_update"})Check(J7Feed.Read(name,Json(bad),S0,out known).Count==0,"conteudo invalido nao vira publicacao: "+name+" "+bad);
  }

  static void Memory523(){
   var m=new SocialMemory();bool k;Action<string,string,double> feed=(name,json,sec)=>{foreach(var i in J7Feed.Read(name,Json(json),S0.AddSeconds(sec),out k))m.Apply(i);};
   feed("tweet","{'id':'1','author':{'handle':'a','followersCount':50},'text':'primeiro','createdAt':'2026-01-05T11:59:00Z'}",0);var p=m.Posts["J7|1"];Check(p.Contracts.Count==0,"sem contrato ainda");
   feed("tweet_update","{'id':'1','author':{'handle':'a'},'text':'','metrics':{'likes':3}}",1);Check(p.Text=="primeiro"&&p.Followers==50&&p.Likes==3,"campo vazio nao apaga valor");
   feed("tweet_update","{'id':'1','author':{'handle':'a'},'text':'primeiro "+Addr('C')+"'}",90);Check(p.Contracts[Addr('c')]==S0.AddSeconds(90)&&p.Received==S0&&p.Updates==2,"o contrato vale da hora em que chegou, nao da hora da publicacao");
   feed("tweet","{'id':'1','author':{'handle':'a'},'text':'primeiro "+Addr('C')+"'}",95);Check(m.Duplicates==1&&m.Posts.Count==1,"repeticao nao cria publicacao");
   feed("tweet_update","{'id':'2','author':{'handle':'b'},'text':'chegou antes da original'}",96);Check(m.Posts.Count==2,"atualizacao antes da original e aceita");
   feed("tweet_deleted","{'id':'1'}",100);feed("tweet_deleted","{'id':'1'}",101);feed("tweet_deleted","{'id':'zz'}",102);Check(p.Deleted==S0.AddSeconds(100)&&m.Deletions==1&&m.Orphans==1&&m.Posts.Count==2,"apagada continua registrada");
   var future=Post("c","x",0);future.Published=S0.AddHours(5);m.Apply(future);Check(m.Posts[future.Key].When==S0,"hora de publicacao no futuro nao e usada");
   Check(!new SocialMemory().Apply(Link523(0,false)),"desligado no inicio nao e novidade");m=new SocialMemory();Check(m.Gap(S0,S0.AddHours(1),"J7"),"sem conexao nenhuma e lacuna");m.Apply(Link523(0,true));Check(!m.Gap(S0.AddMinutes(5),S0.AddMinutes(65),"J7")&&m.Gap(S0.AddMinutes(-5),S0.AddMinutes(55),"J7"),"lacuna antes de conectar");
   m.Apply(Link523(70,false));m.Apply(Link523(71,true));Check(m.Gap(S0.AddMinutes(30),S0.AddMinutes(90),"J7")&&!m.Gap(S0.AddMinutes(72),S0.AddMinutes(132),"J7")&&!m.Gap(S0.AddMinutes(5),S0.AddMinutes(65),"J7"),"queda curta e lacuna so na janela dela");
   m=new SocialMemory();for(int i=0;i<SocialMemory.Cap+50;i++)m.Apply(Post("a","t"+i,i*.01));Check(m.Posts.Count<=SocialMemory.Cap&&m.Dropped>0,"limite de memoria, com contagem do descarte");m.Trim(S0.AddHours(60));Check(m.Posts.Count==0,"publicacoes antigas saem da memoria");
  }

  static string Shape(SocialReport r){return Js.Serialize(new object[]{r.Gap,r.Posts,r.Background,r.Narratives.Select(n=>new object[]{n.Id,n.Name,n.Terms,n.Stage,n.StageReason,n.Quality,n.QualityReason,n.A15,n.B15,n.A60,n.Peak60,n.M5,n.M15,n.M60,n.Mentions,n.Amplifications,n.Suspects,n.Reach,n.Tokens.Select(t=>t.Address+t.Evidence+t.Role+t.RoleReason+t.CitedAt).ToArray()}).ToArray(),r.Events.Select(e=>e.Key+e.Why).ToArray(),r.Accounts.Select(a=>a.Author+a.Posts+a.Firsts+a.Suspects).ToArray()});}
  static List<SocialItem> Stream523(int seed,int count){
   var r=new Random(seed);var list=new List<SocialItem>{Link523(0,true)};string[] themes={"capivara","foguete lunar","币安人生","gato laranja","robo dancarino"};double at=0;
   for(int i=0;i<count;i++){at+=r.NextDouble()*2;int t=r.Next(themes.Length);double old=r.Next(5)==0?r.NextDouble()*90:r.NextDouble()*.2;var x=Post("conta"+r.Next(40),(r.Next(3)==0?"$TEMA"+t+" ":"")+themes[t]+" "+(r.Next(4)==0?Addr((char)('a'+t)):"numero"+r.Next(30))+(r.Next(6)==0?" #tema"+t:""),at-old,r.Next(20)==0?250000:r.Next(50,9000),r.Next(6)==0?"RETWEET":"TWEET");x.Received=S0.AddMinutes(at);list.Add(x);
    if(r.Next(4)==0){var u=list[r.Next(1,list.Count)];if(u.Kind=="post")list.Add(new SocialItem{Source="J7",Id=u.Id,Platform="X",Type=u.Type,Handle=u.Handle,Text=u.Text+" "+Addr((char)('a'+r.Next(6))),Likes=r.Next(100),Received=S0.AddMinutes(at)});}
    if(r.Next(25)==0)list.Add(new SocialItem{Kind="delete",Source="J7",Id=list.Last(z=>z.Kind=="post").Id,Received=S0.AddMinutes(at)});if(r.Next(90)==0){list.Add(Link523(at,false));list.Add(Link523(at+.5,true));at+=.5;}}
   return list;
  }
  // What the live program saw at T must be what the journal gives for T, and nothing that came later may change it.
  static void AsOf523(){
   for(int seed=1;seed<=4;seed++){
    var all=Stream523(seed,350);var coins=Enumerable.Range(0,6).Select(i=>Coin((char)('a'+i),"TEMA"+i%5,i*20)).ToArray();var live=new SocialMemory();var journal=new List<SocialItem>();int i0=0,stages=0;
    foreach(double minute in new[]{20,60,61.5,120,185,240,300,340}){var t=S0.AddMinutes(minute);for(;i0<all.Count&&all[i0].Received<=t;i0++)if(live.Apply(all[i0]))journal.Add(all[i0]);var snap=live.Snapshot();snap.Trim(t);string seen=Shape(SocialEngine.Evaluate(snap,coins,t));
     string later=Shape(SocialEngine.Evaluate(SocialMemory.AsOf(all,t),coins,t));Check(seen==later,"reconstrucao em "+minute+" min, semente "+seed);
     string text=string.Join("\n",journal.Select(x=>Js.Serialize(x)));var back=text.Split('\n').Select(x=>Js.Deserialize<SocialItem>(x)).ToList();foreach(var b in back)b.Received=b.Received.ToUniversalTime();Check(back.Count==journal.Count,"registro relido");
     var full=new SocialMemory();foreach(var x in all)full.Apply(x);if(minute<340)Check(Shape(SocialEngine.Evaluate(full,coins,t))!=null&&full.Posts.Count>=live.Posts.Count,"memoria completa e outra coisa");stages+=SocialEngine.Evaluate(snap,coins,t).Narratives.Count(n=>n.Stage!=SocialEngine.Small);}
    Check(stages>0,"o sorteio exercitou estagios");
   }
   // A post published earlier and delivered later is invisible until it is delivered.
   var late=Post("a","capivara astronauta",0,delay:1800);Check(SocialEngine.Evaluate(SocialMemory.AsOf(new[]{late},S0.AddMinutes(10)),NoTokens,S0.AddMinutes(10)).Posts==0&&SocialEngine.Evaluate(SocialMemory.AsOf(new[]{late},S0.AddMinutes(31)),NoTokens,S0.AddMinutes(31)).Posts==1,"publicacao atrasada so existe depois de recebida");
  }

  static void Terms523(){
   var t=SocialText.Terms("Comprei $PEPE e #Capivara2026 em "+Addr('a')+" https://site.com/$NADA @fulano $100 Presidência “币安人生” the best token");
   Check(t["pepe"]==TermKind.Cashtag&&t["capivara2026"]==TermKind.Hashtag&&t[Addr('a')]==TermKind.Contract&&t["币安人生"]==TermKind.Phrase&&t["presidencia"]==TermKind.Word,"tipos de termo");Check(!t.ContainsKey("nada")&&!t.ContainsKey("fulano")&&!t.ContainsKey("100")&&!t.ContainsKey("token")&&!t.ContainsKey("best"),"link, mencao, valor e palavra comum ficam fora");
   Check(SocialText.Contracts("0x"+new string('a',64)).Count==0,"hash de transacao nao e contrato");Check(SocialText.Terms("$BNB $ETH #bitcoin binance").Count==0,"moedas gerais nao sao assunto");Check(SocialText.Terms(string.Join(" ",Enumerable.Range(0,200).Select(i=>"palavra"+(char)('a'+i%26)+(char)('a'+i/26)))).Count==SocialText.MaxTerms,"limite de termos");
   Check(SocialText.Print("GM! $LUA 🚀 https://a.b 123 @x")==SocialText.Print("gm $lua https://c.d 999 @y"),"copia com pequenas mudancas tem a mesma marca");Check(SocialText.TokenTerms("BNB","AI").Count==0&&SocialText.TokenTerms("$Lua","Lua").Single()=="lua","nomes curtos ou gerais nao ligam tokens");
  }

  static IEnumerable<SocialItem> Talk(string text,double from,double to,int people,string prefix="p"){for(int i=0;i<people;i++)yield return Post(prefix+i,text+" "+(char)('a'+i%26)+(char)('a'+i/26)+"zz",from+(to-from)*(i+.5)/people);}
  static Narrative At(IEnumerable<SocialItem> items,double minute,string id="capivara",SocialToken[] coins=null){var r=SocialEngine.Evaluate(SocialMemory.AsOf(new[]{Link523(-600,true)}.Concat(items.OrderBy(x=>x.Received)),S0.AddMinutes(minute)),coins??NoTokens,S0.AddMinutes(minute));return r.Narratives.FirstOrDefault(n=>n.Terms.Contains(id));}
  static void Stages523(){
   var story=Talk("capivara",0,12,4).Concat(Talk("capivara",31,44,9,"q")).Concat(Talk("capivara",46,240,75,"r")).Concat(Talk("capivara",241,300,14,"s")).Concat(Talk("capivara",310,350,3,"t")).ToList();
   // The rest of the feed, about other things, so that the subject starts as something new.
   Func<int,string> odd=i=>"ruido"+(char)('a'+i%26)+(char)('a'+i/26%26)+(char)('a'+i/676);var noise=Enumerable.Range(0,300).Select(i=>Post("outro"+i%90,odd(i)+(i%2==0?" governo":""),-590+i*3.2)).ToList();story.AddRange(noise);
   Check(At(story,13).Stage==SocialEngine.Emerging,"emergente: "+At(story,13).StageReason);Check(At(story,45).Stage==SocialEngine.Accelerating,"acelerando: "+At(story,45).StageReason);Check(At(story,150).Stage==SocialEngine.Established,"consolidada: "+At(story,150).Stage+" "+At(story,150).StageReason);
   Check(At(story,301).Stage==SocialEngine.Saturated,"saturada: "+At(story,301).Stage+" "+At(story,301).StageReason);Check(At(story,365).Stage==SocialEngine.Fading,"decadente: "+At(story,365).Stage+" "+At(story,365).StageReason);
   var n=At(Talk("capivara",0,5,2),6);Check(n.Stage==SocialEngine.Small&&n.Quality==SocialEngine.Unknown,"dois autores nao sao amostra");Check(At(new[]{Post("a","capivara",0),Post("a","capivara de novo",1),Post("a","capivara outra vez",2)},3)==null,"um autor so nao vira assunto");
   n=At(story.Concat(new[]{Link523(280,false),Link523(281,true)}),300);Check(n.Stage==SocialEngine.Blind,"queda da fonte na ultima hora deixa o estagio indeterminado");Check(At(story.Concat(new[]{Link523(290,false)}),365).Stage==SocialEngine.Blind,"silencio com a fonte fora nao e decadencia");
   var m=new SocialMemory();foreach(var x in story.Where(x=>x.Received<=S0.AddMinutes(45)))m.Apply(x);Check(SocialEngine.Evaluate(m,NoTokens,S0.AddMinutes(45)).Narratives[0].Stage==SocialEngine.Blind,"sem registro de conexao nao ha estagio");
   n=At(story,45);Check(n.M15==9&&n.P15==0&&Narrative.Growth(n.M15,n.P15)==null&&Narrative.Growth(6,4)==50,"crescimento sobre zero nao tem percentual");
   var feed=SocialEngine.Evaluate(Fed(story.Where(x=>x.Received<=S0.AddMinutes(301))),NoTokens,S0.AddMinutes(301));Check(feed.Background==1&&feed.Narratives.All(x=>!x.Terms.Contains("governo"))&&feed.Narratives.Any(x=>x.Terms.Contains("capivara")),"palavra constante e fundo, assunto novo que domina nao e");
   // Reposts amplify but are not new voices.
   n=At(Talk("capivara",0,10,3).Concat(Enumerable.Range(0,30).Select(i=>Post("rt"+i,"capivara",11,type:"RETWEET"))),12);Check(n.Authors==3&&n.Amplifications==30&&n.Mentions==3,"repostagem nao conta como autor");
   // Terms used together are one subject, and its identity is the first term.
   var r=SocialEngine.Evaluate(Fed(Enumerable.Range(0,6).Select(i=>Post("a"+i,"capivara astronauta"+(i>2?" $CAPI":""),i)).Concat(Enumerable.Range(0,4).Select(i=>Post("b"+i,"tempestade solar",i)))),NoTokens,S0.AddMinutes(10));Check(r.Narratives.Count==2&&r.Narratives.Any(x=>x.Terms.Contains("capivara")&&x.Terms.Contains("astronauta")&&x.Terms.Contains("capi")&&x.Name=="$CAPI"&&x.Id!="capi"),"termos juntos formam um assunto: "+string.Join(" / ",r.Narratives.Select(x=>string.Join(",",x.Terms))));
   // Events.
   var big=Post("grande","capivara "+Addr('a'),0,2000000);r=SocialEngine.Evaluate(Fed(new[]{big}.Concat(Talk("capivara",1,6,4))),NoTokens,S0.AddMinutes(8));Check(r.Events.Any(e=>e.Why=="Conta grande citou um contrato"&&e.Contracts.Single()==Addr('a')),"conta grande citou contrato");Check(r.Accounts[0].Handle=="grande"&&r.Accounts[0].Firsts==1&&r.Accounts[0].Contracts==1,"conta que abriu o assunto");
   var unknown=Post("semdado","capivara "+Addr('a'),0,null);r=SocialEngine.Evaluate(Fed(new[]{unknown}.Concat(Talk("capivara",1,6,4))),NoTokens,S0.AddMinutes(8));Check(r.Events.All(e=>e.Handle!="semdado")&&r.Narratives[0].ReachPartial,"seguidores desconhecidos nao viram conta grande");
  }

  static void Spam523(){
   var clean=Talk("capivara",0,30,10).ToList();var n=At(clean,31);Check(n.Quality==SocialEngine.Organic&&n.Suspects==0,"textos diferentes: "+n.QualityReason);
   var bots=Enumerable.Range(0,20).Select(i=>Post("bot"+i,"Compre capivara agora! "+i+" @alvo"+i+" https://x.y/"+i,10+i*.2)).ToList();n=At(clean.Take(3).Concat(bots),31);Check(n.Quality==SocialEngine.Artificial&&n.Suspects==19&&n.A60==4,"copias em varias contas: "+n.Quality+" "+n.Suspects+" "+n.A60+" "+n.QualityReason);
   n=At(bots,31);Check(n.Stage==SocialEngine.Small,"so robos nao criam estagio: "+n.Stage);
   n=At(clean.Take(3).Concat(Enumerable.Range(0,8).Select(i=>Post("eco","capivara sempre",5+i))),31);Check(n.Suspects==6&&n.Quality==SocialEngine.Artificial,"conta que se repete: "+n.Suspects);
   n=At(clean.Concat(new[]{Post("lista","capivara $AAA $BBB $CCC $DDD $EEE",20)}),31);Check(n.Suspects==1&&n.Quality==SocialEngine.Organic,"lista de tokens");
   var odd=Post("z","capivara unica",3);odd.Views=10;odd.Likes=500;Check(At(clean.Concat(new[]{odd}),31).Suspects==1,"curtidas acima das visualizacoes");odd=Post("z","capivara unica",3);odd.Likes=500;Check(At(clean.Concat(new[]{odd}),31).Suspects==0,"visualizacao desconhecida nao acusa ninguem");
   var slow=new[]{Post("a","bom dia capivara feliz",0),Post("b","bom dia capivara feliz",200),Post("c","bom dia capivara feliz",400)};Check(SocialEngine.Suspicious(Fed(slow).Posts.Values.ToList()).Count==0,"mesma frase em horas diferentes nao e campanha");
  }

  static void Copies523(){
   Func<IEnumerable<SocialItem>,SocialToken[],Dictionary<string,TokenLink>> links=(posts,coins)=>At(posts,40,"capivara",coins).Tokens.ToDictionary(l=>l.Address);
   var talk=Talk("capivara",0,20,5).ToList();var cite=Post("dono","capivara "+Addr('a'),2);
   var r=links(talk.Concat(new[]{cite}),new[]{Coin('a',"CAPIVARA",1),Coin('b',"CAPIVARA",15),Coin('c',"OUTRO",3)});Check(r.Count==2&&r[Addr('a')].Role=="Possível original"&&r[Addr('a')].Cited&&r[Addr('b')].Role=="Possível cópia"&&!r[Addr('b')].Cited,"contrato citado e o mais antigo");
   r=links(talk.Concat(new[]{cite}),new[]{Coin('a',"CAPIVARA",15),Coin('b',"CAPIVARA",1)});Check(r.Values.All(x=>x.Role=="Indeterminado"),"sinais contrarios nao escolhem um original");
   r=links(talk,new[]{Coin('a',"CAPIVARA",15),Coin('b',"CAPIVARA",1)});Check(r[Addr('b')].Role=="Possível original"&&r[Addr('a')].Role=="Possível cópia","sem contrato, vale o pool mais antigo");
   r=links(talk,new[]{Coin('a',"CAPIVARA",3),Coin('b',"CAPIVARA",1)});Check(r.Values.All(x=>x.Role=="Indeterminado"),"diferenca pequena nao decide");r=links(talk,new[]{Coin('a',"CAPIVARA",null),Coin('b',"CAPIVARA",1)});Check(r.Values.All(x=>x.Role=="Indeterminado"),"idade desconhecida nao decide");
   r=links(talk,new[]{Coin('a',"CAPIVARA",-3000),Coin('b',"CAPIVARA",10)});Check(r[Addr('a')].Role=="Anterior ao assunto"&&r[Addr('b')].Role=="Único encontrado","token antigo de mesmo nome");
   r=links(talk.Concat(new[]{cite}),NoTokens);Check(r[Addr('a')].Token==null&&r[Addr('a')].Role=="Indeterminado"&&r[Addr('a')].RoleReason.Contains("rede"),"contrato fora do radar nao tem rede confirmada");
   var han=Enumerable.Range(0,4).Select(i=>Post("c"+i,"今天大家都在讨论币安人生这个话题真的很有意思"+(char)('一'+i),i)).ToList();Check(At(han,10,"币安人生",new[]{Coin('d',"币安人生",1)}).Tokens.Single().Address==Addr('d'),"nome em chines dentro de uma frase");
   var t=Coin('a',"X",1);Check(t.Follows(S0)==null,"sem volume nao ha resposta");t.VolumeGrowth=20;t.Buys=9;t.Sells=2;Check(t.Follows(S0)==true&&t.Follows(S0.AddMinutes(5))==null,"cotacao velha nao confirma nada");t.Sells=20;Check(t.Follows(S0)==false,"venda maior que compra");
  }

  static void Journal523(){
   string dir=NewFolder(),path=Path.Combine(dir,"social");var j=new SocialJournal(path);var items=new List<SocialItem>{Link523(0,true),Post("á","linha 1\n\"aspas\" 币安",1),Post("b","outro dia",60*24)};Check(j.Add(items)&&j.Written==3&&Directory.GetFiles(path).Length==2,"um arquivo por dia");
   var back=j.Read(S0.AddHours(-1),S0.AddDays(2));Check(back.Count==3&&back[1].Text==items[1].Text&&back[1].Received==items[1].Received&&back[1].Published==items[1].Published&&back[0].Online,"ida e volta");Check(j.Read(S0,S0.AddMinutes(1)).Count==2,"leitura por periodo");
   string file=Directory.GetFiles(path).OrderBy(x=>x).First();File.AppendAllText(file,"{\"Kind\":\"post\",\"Sou");Check(j.Add(new[]{Post("c","depois do corte",2)}),"grava depois de linha cortada");back=j.Read(S0,S0.AddHours(1));Check(back.Count==3&&j.Damaged==1&&back[2].Text=="depois do corte","linha cortada e contada e nao engole a seguinte");
   long quota=SocialJournal.Quota;try{SocialJournal.Quota=10;Check(!j.Add(new[]{Post("d","x",3)})&&j.Lost==1&&j.Issue.Contains("200 MB"),"limite de espaco avisa");}finally{SocialJournal.Quota=quota;}Check(j.Add(new[]{Post("d","x",3)})&&j.Issue==null,"volta a gravar");
   string blocked=Path.Combine(dir,"ocupado");File.WriteAllText(blocked,"");var bad=new SocialJournal(blocked);Check(!bad.Add(new[]{Post("e","x",1)})&&bad.Lost==1&&bad.Issue!=null,"falha de disco nao derruba o programa");Check(new SocialJournal(Path.Combine(dir,"nada")).Read(S0,S0).Count==0,"pasta ausente");Directory.Delete(dir,true);
  }

  const string Access523="codigo-simulado-de-teste-0123456789";
  static void Until(Func<bool> done,string what,int seconds=10){var clock=Stopwatch.StartNew();while(!done()){Application.DoEvents();Thread.Sleep(5);if(clock.Elapsed.TotalSeconds>seconds)throw new Exception("FALHOU: tempo esgotado: "+what);}passed++;}
  static string Jwt(DateTime exp){Func<string,string> b=s=>Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+','-').Replace('/','_');return b("{\"alg\":\"none\"}")+"."+b("{\"sub\":\"teste\",\"exp\":"+(long)(exp-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds+"}")+".simulado";}
  static void Client523(){
   Check(J7Client.Delay(1).TotalSeconds==2&&J7Client.Delay(4).TotalSeconds==16&&J7Client.Delay(50).TotalSeconds==300,"espera cresce ate 5 minutos");var when=new DateTime(2027,1,2,3,4,5,DateTimeKind.Utc);Check(J7Client.Expiry(Jwt(when))==when&&J7Client.Expiry("abc")==null&&J7Client.Expiry("a.%%.c")==null,"validade do codigo");
   var got=new List<string>();var link=new List<bool>();var sent=new List<string>();var wait=J7Client.Wait;
   try{using(var s=new FakeJ7{Backlog="[{\"id\":\"1\",\"author\":{\"handle\":\"a\"},\"text\":\"antiga\"}]"})using(var c=new J7Client((n,b,t)=>{lock(got)got.Add(n);if(n=="quebra")throw new Exception("teste");},(on,t)=>{lock(link)link.Add(on);})){
     J7Client.Local=s.Url;J7Client.Wait=n=>TimeSpan.FromMilliseconds(40);J7Client.Sent=x=>{lock(sent)sent.Add(x);};
     Check(s.Connections==0&&c.State==J7State.Off,"nada conecta sozinho");foreach(var bad in new[]{"","curto",Access523+" com espaco",Jwt(DateTime.UtcNow.AddMinutes(-1))}){bool threw=false;try{c.Start(bad);}catch(Exception){threw=true;}Check(threw&&s.Connections==0,"codigo invalido nem tenta: "+bad.Length);}
     c.Start(Access523);Until(()=>c.State==J7State.On,"conectar");Until(()=>{lock(got)return got.Count>0;},"primeira entrega");Check(got.SequenceEqual(new[]{"initialTweets"})&&link.Last(),"historico chega primeiro");
     s.Send("2");Until(()=>{lock(s.Got)return s.Got.Contains("3");},"resposta ao ping");s.Send("42[\"tweet\",{\"id\":\"2\",\"text\":\""+new string('x',70000)+"\"}]",9000);Until(()=>got.Count==2,"mensagem grande em pedacos");
     s.Send("42[quebrado");s.Send("42{}");s.Send("99");s.Send("42[\"quebra\",1]");s.Send("42[\"tweet\",{}]");Until(()=>got.Count==4,"continua depois de mensagem ilegivel");Check(c.Malformed==3&&c.State==J7State.On,"ilegiveis contadas: "+c.Malformed);
     s.Send("42[\"status\",{\"connected\":false}]");Until(()=>c.State==J7State.SourceDown,"J7 sem o X");Check(!link.Last(),"fonte fora vira lacuna");s.Send("42[\"status\",{\"connected\":true}]");Until(()=>c.State==J7State.On&&link.Last(),"J7 voltou");
     int before=s.Connections;s.Cut();Until(()=>s.Connections>before&&c.State==J7State.On,"reconexao");Check(c.Reconnections==1&&link.Skip(link.Count-2).SequenceEqual(new[]{false,true}),"queda registrada e fechada");
     s.Drop=true;s.Cut();before=s.Connections;Until(()=>s.Connections>=before+3,"insiste quando o servidor derruba");s.Drop=false;Until(()=>c.State==J7State.On,"recupera");s.Reject=true;s.Cut();before=s.Connections;Until(()=>s.Connections>=before+2&&c.State!=J7State.On,"servidor recusando");s.Reject=false;Until(()=>c.State==J7State.On,"recupera do 503");
     // No sign of life: the server stopped calling.
     s.PingEvery=600;s.PingWait=500;s.Cut();before=s.Connections;Until(()=>s.Connections>=before+2,"silencio derruba a conexao morta");s.PingEvery=25000;s.PingWait=20000;Until(()=>c.State==J7State.On,"volta do silencio");
     c.Stop();Check(c.State==J7State.Off&&!link.Last(),"desligar");before=s.Connections;Thread.Sleep(250);Check(s.Connections==before,"desligado nao tenta de novo");
     // Refusals that a new attempt cannot solve.
     foreach(var x in new[]{"Invalid token","Account disabled","Unknown user"}){s.Refuse=x;before=s.Connections;c.Start(Access523);Until(()=>c.State==J7State.Refused,x);Thread.Sleep(150);Check(s.Connections==before+1,"nao insiste: "+x);}s.Refuse=null;
     s.AuthError="Invalid session";before=s.Connections;c.Start(Access523);Until(()=>c.State==J7State.Refused,"sessao invalida");Thread.Sleep(150);Check(s.Connections==before+1,"nao insiste com sessao invalida");
     int asked=0;J7Client.Wait=n=>{asked=Math.Max(asked,n);return TimeSpan.FromMilliseconds(40);};s.AuthError="Too many connections";c.Start(Access523);Until(()=>asked>=9,"conexoes demais");Check(J7Client.Delay(9).TotalSeconds==300,"conexoes demais espera 5 minutos");s.AuthError=null;Until(()=>c.State==J7State.On,"recupera do excesso");
     // The access ends while connected: at the next drop it is not used again.
     J7Client.Wait=n=>TimeSpan.FromMilliseconds(1300);c.Start(Jwt(DateTime.UtcNow.AddSeconds(2)));Until(()=>c.State==J7State.On,"codigo curto conecta");Thread.Sleep(900);s.Cut();Until(()=>c.State==J7State.Refused,"codigo expirado");Check(c.Detail.Contains("expirou"),"motivo: "+c.Detail);
     // Everything this program ever says to the server.
     Check(sent.Count>10&&sent.All(x=>x=="3"||x.StartsWith("40{\"token\":",StringComparison.Ordinal)||x.StartsWith("42[\"user_connected\",",StringComparison.Ordinal)),"so envia login e resposta ao ping");lock(s.Got)Check(s.Got.Where(x=>x.StartsWith("GET",StringComparison.Ordinal)).All(x=>x=="GET /socket.io/?EIO=4&transport=websocket"),"codigo nunca vai no endereco");
    }}finally{J7Client.Local=null;J7Client.Sent=null;J7Client.Wait=wait;}
   Check(J7Client.Servers.All(x=>x.StartsWith("wss://",StringComparison.Ordinal)&&x.EndsWith(".j7tracker.io",StringComparison.Ordinal)),"so servidores do J7, com criptografia");
  }

  void FeedSocial(IEnumerable<SocialItem> items){Receive(items.OrderBy(x=>x.Received));}
  static IEnumerable<SocialItem> Recent523(string text,int people,double span,string prefix="v"){var now=DateTime.UtcNow;for(int i=0;i<people;i++){var x=Post(prefix+i,text+" "+(char)('a'+i%26)+"qq",0);x.Published=x.Received=now.AddMinutes(-span*(people-i)/people);yield return x;}}
  void TickSocial(){socialEvaluated=DateTime.MinValue;Wait(SocialTick());}
  // Two sessions of the real producer with a simulated clock, in minutes after S0. Token a has a subject from the start, b only after minute 150, c never.
  // 0 source on; 200 the evaluation takes 40 s; 240 source off, noticed 45 s later; 250 on again; 330 the program closes. Second session: 340 on, killed at 420.
  static string Word523(double m,string end){int i=(int)m;return ""+(char)('a'+i/26)+(char)('a'+i%26)+end+end+end;}
  static void Radar523(FakeNet net,string dir,Action<MainForm,double> each=null){
   string a=Addr('a'),b=Addr('b'),c=Addr('c');var clock=DiagnosticsLog.Now;
   try{
    for(int session=0;session<2;session++){DiagnosticsLog.Init(Path.Combine(dir,"registros"));using(var f=Open(NewFolder())){
     f.StartSocial();f.socialTimer.Stop();Until(()=>f.socialReady,"historico lido");f.socialStudiesFault=true;
     foreach(var x in new[]{new[]{a,"CAPIVARA"},new[]{b,"FOGUETE"},new[]{c,"NADA"}}){var t=Safe(Quote(PoolA,1));t.Address=x[0];t.Symbol=x[1];t.Name=x[1];f.tokens[x[0]]=t;}
     double from=session==0?0:340,to=session==0?330:420;Func<double,DateTime> at=m=>S0.AddMinutes(m);
     for(double m=from;m<to;m++){
      DiagnosticsLog.Now=()=>at(m);if(m==from||m==250)f.SocialOnline(true,at(m));if(m==241)f.SocialOnline(false,at(240));
      if(m<240||m>=250){if(m%3==0)f.FeedSocial(new[]{Post("p"+m,"capivara "+Word523(m,"q"),m)});if(m%3==1&&m>=150)f.FeedSocial(new[]{Post("q"+m,"foguete "+Word523(m,"w"),m)});f.FeedSocial(new[]{Post("r"+m,Word523(m,"x")+" "+Word523(m,"y"),m),Post("s"+m,Word523(m,"z")+" "+Word523(m,"k"),m)});}
      if(m==200)DiagnosticsLog.Now=()=>at(m).AddSeconds(40);Wait(f.EvaluateSocial(at(m)));if(each!=null)each(f,m);
     }
     DiagnosticsLog.Now=()=>at(to);f.closing=true;f.j7.Dispose();if(session==0)f.EndCoverage();
    }DiagnosticsLog.Close();}
   }finally{DiagnosticsLog.Now=clock;DiagnosticsLog.Broken=null;DiagnosticsLog.Close();}
  }
  // The program may still have the file open: Windows only lets it be read with these rights.
  static string[] Shared523(string path){using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var r=new StreamReader(s,Encoding.UTF8))return r.ReadToEnd().Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries);}
  static List<string[]> Rows523(string dir,string file){return Directory.GetFiles(dir,file+"*.csv",SearchOption.AllDirectories).OrderBy(x=>Path.GetDirectoryName(x),StringComparer.Ordinal).ThenBy(x=>x.Length).ThenBy(x=>x,StringComparer.Ordinal).SelectMany(x=>Shared523(x).Skip(1)).Select(x=>System.Text.RegularExpressions.Regex.Matches(x,"(?:^|,)(?:\"((?:[^\"]|\"\")*)\")?").Cast<System.Text.RegularExpressions.Match>().Select(v=>v.Groups[1].Value).ToArray()).ToList();}
  static double Minute523(string utc){return (DateTime.Parse(utc,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal)-S0).TotalMinutes;}
  static void Coverage523(FakeNet net){
   string dir=NewFolder(),a=Addr('a'),b=Addr('b'),c=Addr('c');Radar523(net,dir);var cover=Rows523(dir,"social_coverage").OrderBy(x=>x[0],StringComparer.Ordinal).ToList();var token=Rows523(dir,"social_tokens").OrderBy(x=>x[0],StringComparer.Ordinal).ToList();
   Func<double,string[]> state=m=>cover.Last(x=>Minute523(x[0])<=m+.001);Func<string,double,double,int> lines=(ca,x,y)=>token.Count(r=>r[3]==ca&&Minute523(r[0])>x&&Minute523(r[0])<=y);
   foreach(double m in new[]{0,30,59})Check(state(m)[4]==Uncovered,"fonte recente ainda nao cobre: "+m);foreach(double m in new[]{61,120,180,239,315,329})Check(state(m)[4]==Covered&&m-Minute523(state(m)[0])<=1.2,"coberto e recente: "+m);
   // A stable link writes no token line for two hours, and the coverage goes on.
   double quiet=0,last=0;foreach(var r in token.Where(r=>r[3]==a&&Minute523(r[0])<240)){quiet=Math.Max(quiet,Minute523(r[0])-last);last=Minute523(r[0]);}quiet=Math.Max(quiet,240-last);Check(quiet>=120,"vinculo sem mudancas por duas horas: "+quiet);
   Check(lines(b,149,240)>0&&lines(a,149,151)==0,"cada token muda na sua hora");Check(token.Where(r=>r[3]==c&&r[1]==token[0][1]).Select(r=>r[6]).SequenceEqual(new[]{"Sem vinculo"})&&Minute523(token.First(r=>r[3]==c)[0])>=60,"ausencia so e registrada com cobertura, e uma vez por sessao");
   // The result of a slow evaluation exists only when it ends.
   var slow=cover.Single(x=>x[2]!=""&&Math.Abs(Minute523(x[2])-200)<.001);Check(Math.Abs(Minute523(slow[0])-200-40/60.0)<.001,"disponivel so depois da avaliacao");
   Check(state(241)[4]==Uncovered&&state(241)[7]=="Fonte fora"&&Math.Abs(Minute523(cover.Single(x=>x[2]==""&&x[7]=="Fonte fora")[6])-240)<.001,"queda registrada na hora, com o ultimo sinal da fonte");foreach(double m in new[]{245,251,305})Check(state(m)[4]==Uncovered,"sem cobertura depois da queda: "+m);Check(Math.Abs(Minute523(state(315)[5])-250)<.001,"inicio do novo periodo");
   Check(state(330)[7]=="Programa fechado"&&state(335)[4]==Uncovered,"fechamento encerra a cobertura");Check(state(345)[4]==Uncovered&&state(345)[1]!=state(329)[1]&&state(410)[4]==Covered,"reinicio comeca sem cobertura");Check(cover.Last()[4]==Covered&&Minute523(cover.Last()[0])<420,"programa morto nao escreve o fim: a cobertura vale ate a ultima linha");

   // The source drops while an evaluation is running, the disk refuses lines, and an evaluation fails.
   string other=NewFolder();var clock=DiagnosticsLog.Now;var retry=DiagnosticsLog.Retry;try{DiagnosticsLog.Init(Path.Combine(other,"registros"));DiagnosticsLog.Retry=TimeSpan.Zero;using(var f=Open(other)){
     f.StartSocial();f.socialTimer.Stop();Until(()=>f.socialReady,"historico lido");var t=Safe(Quote(PoolA,1));t.Address=a;t.Symbol=t.Name="NADA";f.tokens[a]=t;DateTime now=S0.AddMinutes(100);DiagnosticsLog.Now=()=>now;Func<string[]> end=()=>{DiagnosticsLog.Flush();return Rows523(other,"social_coverage").Last();};
     f.SocialOnline(true,S0);var report=SocialEngine.Evaluate(f.socialMemory.Snapshot(),NoTokens,now);f.SocialOnline(false,now);Check(!report.Gap&&!f.RecordCoverage(report,true)&&end()[4]==Uncovered,"queda durante a avaliacao");
     f.socialMemory=new SocialMemory();f.SocialOnline(true,S0);DiagnosticsLog.Flush();DiagnosticsLog.Broken=x=>x=="social_tokens";Wait(f.EvaluateSocial(now));DiagnosticsLog.Flush();DiagnosticsLog.Broken=null;DiagnosticsLog.Resume();
     Wait(f.EvaluateSocial(now));Check(end()[4]==Covered&&Rows523(other,"social_tokens").Last()[6]=="Sem vinculo","linha perdida no disco e escrita de novo");
     Check(!f.RecordCoverage(report,false)&&end()[7]=="Registro de tokens incompleto","sem a linha do token nao ha cobertura");
     f.tokens.Remove(a);Wait(f.EvaluateSocial(now));DiagnosticsLog.Flush();Check(Rows523(other,"social_tokens").Last()[6]=="Fora da avaliacao"&&f.socialTokens.Count==0,"token que saiu do mercado");
     f.newsHeadlines=null;f.TickSocial();Check(end()[7]=="Avaliacao falhou"&&end()[4]==Uncovered,"avaliacao que falha: "+f.socialIssue);f.closing=true;f.j7.Dispose();
   }}finally{DiagnosticsLog.Now=clock;DiagnosticsLog.Retry=retry;DiagnosticsLog.Broken=null;DiagnosticsLog.Close();}
   // The end of the delivery is the last sign of life. After a sleep the socket still looks open.
   var ends=new List<DateTime>();var wait=J7Client.Wait;try{using(var s=new FakeJ7{PingEvery=1500,PingWait=1000})using(var j=new J7Client((n,x,w)=>{},(on,w)=>{lock(ends)if(!on)ends.Add(w);})){J7Client.Local=s.Url;J7Client.Wait=n=>TimeSpan.FromSeconds(30);j.Start(Access523);Until(()=>j.State==J7State.On,"conectar");var sign=j.LastMessage;Check(!j.Silent(sign.AddSeconds(2))&&j.Silent(sign.AddSeconds(8)),"fonte sem sinal de vida");Until(()=>j.State==J7State.Waiting,"silencio");lock(ends)Check(ends.Single()==sign,"a queda vale desde o ultimo sinal");Check(!j.Silent(sign.AddHours(1)),"desligada nao e silencio");}}finally{J7Client.Local=null;J7Client.Wait=wait;}
  }
  // The follow-up of prices receives A, B and A again. The second A is an old copy: it is not a result, and the window waits for another quote.
  static void Refused523(FakeNet net){
   string dir=NewFolder();net.Pools.Clear();net.Down.Clear();DiagnosticsLog.Init(Path.Combine(dir,"registros"));
   try{using(var f=Open(dir)){
     f.StartSocial();f.socialTimer.Stop();Until(()=>f.socialReady,"historico lido");var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);double start=pool.Price;Func<Token> read=()=>{Thread.Sleep(40);/* the clock of Windows moves in steps of up to 16 ms, and real quotes are seconds apart */return PublicApi.FetchQuoteBatch(new[]{CA}).Rows.Single(x=>x.Pair==PoolA);};
     var a=read();Check(f.Accept(a,"teste"),"cotacao A");pool.Price=start*2;Check(f.Accept(read(),"teste"),"cotacao B");Func<SocialStudy> due=()=>{var s=new SocialStudy{Narrative="x",Name="x",Stage=SocialEngine.Emerging,Version=SocialEngine.Version,Started=DateTime.UtcNow.AddMinutes(-31),Study=f.NewSocialStudy(a,"teste")};s.Study.Started=s.Study.LastQuote=s.Started;s.Study.LastAttempt=DateTime.MinValue;f.socialStudies.Clear();f.socialStudies.Add(s);return s;};
     var study=due();pool.Price=start;string engine=State(f);Thread.Sleep(40);Wait(f.AdvanceSocial());Check(!study.Study.Raw.ContainsKey("30")||study.Study.Raw["30"]==null,"cotacao antiga nao vira resultado");Check(study.Study.Samples==0,"nem amostra: "+study.Study.Samples);
     study.Study.LastAttempt=DateTime.MinValue;pool.Price=start*3;Wait(f.AdvanceSocial());Check(study.Study.Quality["30"]=="Bruto amostral"&&Math.Abs(study.Study.Raw["30"].Value-200)<1,"a janela esperou a cotacao util: "+study.Study.Raw["30"]);Check(State(f)==engine,"carteiras iguais");
     // A frozen source does not start a study.
     var t=Safe(Quote(PoolA,1));Check(f.SocialQuote(t),"cotacao util");t.FirstSeen=t.Seen.AddSeconds(-331);Check(!f.SocialQuote(t),"fonte congelada nao inicia estudo");f.closing=true;f.j7.Dispose();
   }}finally{DiagnosticsLog.Close();net.Pools.Clear();}Directory.Delete(dir,true);
  }
  static void Program523(FakeNet net){
   string dir=NewFolder();net.Pools.Clear();net.Down.Clear();DiagnosticsLog.Init(Path.Combine(dir,"registros"));var wait=J7Client.Wait;
   try{
    using(var server=new FakeJ7())using(var f=Open(dir)){
     J7Client.Local=server.Url;f.StartSocial();f.socialTimer.Stop();Until(()=>f.socialReady,"historico lido");string books=State(f),key=f.ReplayKey();
     f.newsHeadlines=new List<string>{"Noticia simulada sobre capivara"};f.TickSocial();f.TickSocial();Check(f.socialMemory.Posts.Count==1&&f.socialNow.Gap&&f.socialNow.Narratives.All(x=>x.Stage==SocialEngine.Blind)&&server.Connections==0,"sem J7: so noticias, sem estagio e sem conexao");Check(f.socialStudies.Count==0,"sem fonte nao ha estudo");
     // The whole path: server, reader, memory, journal.
     f.j7.Start(Access523);Until(()=>f.j7.State==J7State.On,"conectar pelo programa");server.Send("42[\"tweet\",{\"id\":\"900\",\"author\":{\"handle\":\"viva\"},\"text\":\"capivara chegou\"}]");server.Send("42[\"novidade\",{}]");Until(()=>{lock(f.socialLock)return f.socialMemory.Posts.ContainsKey("J7|900")&&f.socialUnknown.ContainsKey("novidade");},"publicacao recebida pelo programa");
     Check(f.SocialStatusText().Contains("J7 conectado")&&!f.SocialStatusText().Contains(Access523),"estado sem o codigo");f.j7.Stop();
     // As if the source had been connected for hours.
     lock(f.socialLock){f.socialMemory=new SocialMemory();}var old=Link523(0,true);old.Received=DateTime.UtcNow.AddHours(-5);f.FeedSocial(new[]{old});f.FeedSocial(Recent523("capivara",8,20));
     net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});var t=Safe(Quote(PoolA,1));t.Symbol="CAPIVARA";t.Name="Capivara";f.tokens[CA]=t;var other=Safe(Quote("0x"+new string('8',40),1));other.Address="0x"+new string('7',40);other.Symbol="NADA";other.MC=250000;f.tokens[other.Address]=other;net.Pools.Add(new FakePool{CA=other.Address,Pair=other.Pair});
     f.TickSocial();var n=f.socialNow.Narratives.First(x=>x.Id=="capivara");Check(n.Stage==SocialEngine.Emerging&&n.Tokens.Single().Address==CA,"assunto ligado ao token: "+n.Stage);Check(f.socialStudies.Count==2&&f.socialStudies[1].ControlOf==f.socialStudies[0].Study.Id&&f.socialStudies[1].Study.Address==other.Address,"estudo e controle iniciados");
     f.TickSocial();Check(f.socialStudies.Count==2,"nao repete o estudo");Check(f.socialStudies.All(s=>s.Study.Samples==1),"preco acompanhado: "+string.Join(",",f.socialStudies.Select(s=>s.Study.Samples)));
     foreach(var s in f.socialStudies){s.Started=s.Started.AddMinutes(-31);s.Study.Started=s.Study.Started.AddMinutes(-31);s.Study.LastQuote=s.Study.LastQuote.AddMinutes(-31);s.Study.LastAttempt=DateTime.MinValue;}net.Pools[0].Price*=1.5;f.TickSocial();var a=f.socialStudies[0].Study;Check(a.Quality["30"]=="Bruto amostral"&&a.Raw["30"]>0&&a.Net["30"]<a.Raw["30"]&&a.Quality["5"]=="Sem cotacao na janela","janela perdida fica sem preco e a de 30 min tem custos: "+a.Quality["30"]);
     var row=SocialResults.Of("x",f.socialStudies.Where(s=>!s.Control),30,DateTime.UtcNow);Check(row.Net==1&&row.Verdict.StartsWith("Amostra insuficiente",StringComparison.Ordinal)&&SocialResults.Of("x",f.socialStudies,30,DateTime.UtcNow.AddMinutes(-10)).Done==0,"amostra pequena e resultado so depois da janela");
     Check(State(f)==books&&f.ReplayKey()==key&&f.queues.Count==0&&f.watches.Count==0&&f.shadows.Count==0,"o motor, as carteiras e o Shadow do agente nao mudam");
     f.tokens.Remove(CA);f.TickSocial();f.SaveSocialStudies();f.closing=true;f.j7.Dispose();
    }
    DiagnosticsLog.Flush();DiagnosticsLog.Close();var files=Directory.GetFiles(dir,"*",SearchOption.AllDirectories);foreach(var file in files){string text=File.ReadAllText(file);Check(!text.Contains(Access523),"codigo fora do disco: "+Path.GetFileName(file));if(file.EndsWith(".csv",StringComparison.Ordinal))Check(!text.Contains("chegou")&&!text.Contains("viva"),"texto e conta fora do diagnostico");}
    var log=File.ReadAllLines(files.Single(x=>Path.GetFileName(x)=="social_tokens.csv"));Check(log.Length>=3&&log[0].StartsWith("data_utc,sessao,avaliado_utc,ca,versao,narrativa,estagio",StringComparison.Ordinal)&&log.Last().Contains("Fora da avaliacao")&&log.Any(x=>x.Contains("0x"+new string('7',40))&&x.Contains("Sem vinculo"))&&log.Any(x=>x.Contains(CA)&&x.Contains(SocialEngine.Emerging)),"cada mudanca do token e uma linha nova");
    // Killed while connected: the journal ends with the source on, and the time without the program is a gap.
    using(var f=Open(dir)){f.StartSocial();f.socialTimer.Stop();Until(()=>f.socialReady,"releitura");Check(f.socialStudies.Count==2&&f.socialStudies[0].Study.Raw["30"]>0&&!f.socialStudiesFault,"estudos preservados");Check(f.socialMemory.Posts.Values.Count(p=>p.Source=="J7")==9&&!f.socialMemory.Links.Last().Online&&f.socialMemory.Gap(DateTime.UtcNow.AddHours(-1),DateTime.UtcNow,"J7"),"publicacoes relidas e reinicio e lacuna");f.closing=true;f.j7.Dispose();}
    foreach(var file in Directory.GetFiles(dir,"social-estudos*"))File.WriteAllText(file,"{quebrado");using(var f=Open(dir)){f.StartSocial();f.socialTimer.Stop();Until(()=>f.socialReady,"arquivo ruim");Check(f.socialStudiesFault&&!f.storageFault,"estudo ilegivel nao bloqueia o agente");f.SaveSocialStudies();Check(File.ReadAllText(f.SocialStudyFile())=="{quebrado","arquivo ilegivel preservado");f.closing=true;f.j7.Dispose();}
   }finally{J7Client.Local=null;J7Client.Wait=wait;DiagnosticsLog.Close();net.Pools.Clear();}
   Directory.Delete(dir,true);
  }

  static void Load523(){
   var r=new Random(5);var m=new SocialMemory();m.Apply(Link523(-600,true));for(int i=0;i<SocialMemory.Cap;i++)m.Apply(Post("u"+r.Next(900),string.Join(" ",Enumerable.Range(0,14).Select(k=>"tema"+(char)('a'+r.Next(26))+(char)('a'+(int)(Math.Pow(r.NextDouble(),3)*26))))+(r.Next(9)==0?" $T"+(char)('A'+r.Next(26)):""),i*1430.0/SocialMemory.Cap));
   var coins=Enumerable.Range(0,1000).Select(i=>new SocialToken{Address="0x"+i.ToString("x40"),Symbol="T"+i,Name="Token "+i,Seen=S0}).ToArray();var clock=Stopwatch.StartNew();var copy=m.Snapshot();double snap=clock.Elapsed.TotalMilliseconds;var report=SocialEngine.Evaluate(copy,coins,S0.AddMinutes(1431));
   Console.WriteLine("  "+m.Posts.Count+" publicacoes e "+coins.Length+" tokens: copia "+snap.ToString("0")+" ms, avaliacao "+(clock.Elapsed.TotalMilliseconds-snap).ToString("0")+" ms, "+report.Narratives.Count+" assuntos");Check(clock.Elapsed.TotalSeconds<15,"avaliacao fora da tela cabe no intervalo");
  }

  // Screens with invented posts and accounts, always with the demonstration strip.
  static readonly Dictionary<string,int[]> SocialShots=new Dictionary<string,int[]>{{"41-social",new[]{1920,1080,3}},{"42-social-1366",new[]{1366,768,3}},{"43-social-contas",new[]{1920,1080,4}},{"44-social-desempenho",new[]{1920,1080,5}},{"45-social-conexao",new[]{1366,768,6}}};
  void DemoSocial(){
   StartSocial();socialTimer.Stop();Until(()=>socialReady,"demonstracao");var old=Link523(0,true);old.Received=DateTime.UtcNow.AddHours(-8);FeedSocial(new[]{old});var picks=tokens.Values.OrderBy(t=>t.Address,StringComparer.Ordinal).Take(4).ToArray();picks[0].Symbol=picks[1].Symbol="CAPIVARA";picks[2].Symbol="FOGUETE";
   var big=Post("conta_ficticia_grande","Uma capivara apareceu no escritorio hoje",0,1800000);big.Published=big.Received=DateTime.UtcNow.AddMinutes(-42);var cite=Post("conta_ficticia_2","capivara "+picks[0].Address,0,5400);cite.Published=cite.Received=DateTime.UtcNow.AddMinutes(-38);
   FeedSocial(new[]{big,cite}.Concat(Recent523("capivara no escritorio",14,16,"demo_")).Concat(Recent523("foguete demonstrativo",9,300,"exemplo_")).Concat(Recent523("tempestade ficticia",5,30,"teste_")).Concat(Enumerable.Range(0,12).Select(i=>{var x=Post("robo_ficticio"+i,"Compre gatolaranja agora "+i,0,20);x.Published=x.Received=DateTime.UtcNow.AddMinutes(-20+i);return x;})));
   var r=new Random(3);for(int i=0;i<46;i++){var t=tokens.Values.ElementAt(i%tokens.Count);var s=new SocialStudy{Narrative="capivara",Name=i%3==0?"$FOGUETE":"capivara",Stage=i%2==0?SocialEngine.Emerging:SocialEngine.Accelerating,Quality=SocialEngine.Organic,Evidence=i%4==0?"Contrato citado":"Nome igual",Role=i%4==0?"Possível original":"Indeterminado",FirstHandle="conta_ficticia_grande",Version=SocialEngine.Version,Started=DateTime.UtcNow.AddHours(-3),ControlOf=i%2==1?"x":null,Study=NewSocialStudy(t,"demo")};s.Study.Complete=true;foreach(int h in ShadowStudy.Horizons){string k=h.ToString();double v=r.NextDouble()*40-22;s.Study.Raw[k]=v;s.Study.Net[k]=v-9;s.Study.Quality[k]="Bruto amostral";}socialStudies.Add(s);}
   tokens.Values.ToList().ForEach(t=>t.Seen=DateTime.UtcNow.AddMinutes(-1.5));socialEvaluated=DateTime.MinValue;Wait(SocialTick());
  }
 }
}
