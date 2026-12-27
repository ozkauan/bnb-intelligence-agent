using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 // Reads the events of the J7 Tracker feed (docs.j7tracker.io, read on 2026-12-26). Unknown events are counted, never guessed.
 public static class J7Feed {
  public const string Source="J7";
  static Dictionary<string,object> D(object o){return o as Dictionary<string,object>;}
  static object V(object o,string k){var d=D(o);object v;return d!=null&&d.TryGetValue(k,out v)?v:null;}
  static string S(object o,string k){var v=V(o,k);return v==null||v is Dictionary<string,object>||v is System.Collections.IList?null:Convert.ToString(v,CultureInfo.InvariantCulture);}
  static bool T(object o,string k){var v=V(o,k);return v is bool&&(bool)v;}
  static double? N(object o,string k){var v=S(o,k);double x;return v!=null&&double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&x>=0&&x<1e15?(double?)x:null;}
  static IEnumerable<object> A(object o){var l=o as System.Collections.IList;return l==null?Enumerable.Empty<object>():l.Cast<object>();}
  static string Handle(object user){var h=S(user,"handle");return h==null?null:h.Trim().TrimStart('@').ToLowerInvariant();}
  // ISO text, epoch in milliseconds, or the older format of X. Anything else is unknown.
  public static DateTime? Time(object v){
   if(v==null)return null;string s=Convert.ToString(v,CultureInfo.InvariantCulture);double ms;DateTime d;var utc=DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal;
   if(double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out ms))return ms>=1.2e12&&ms<4e12?(DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(ms):null;
   if(DateTime.TryParseExact(s,"ddd MMM dd HH:mm:ss zzz yyyy",CultureInfo.InvariantCulture,utc,out d))return d;
   return DateTime.TryParse(s,CultureInfo.InvariantCulture,utc,out d)&&d.Year>=2006?(DateTime?)d:null;
  }

  public static List<SocialItem> Read(string name,object body,DateTime now,out bool known){
   var list=new List<SocialItem>();known=true;
   switch(name){
    case "initialTweets":foreach(var x in A(body)){var i=T(x,"isWebhook")?null:S(x,"source")=="external"?Social(x):Tweet(x);if(i!=null){i.Backlog=true;list.Add(i);}}break;
    case "tweet":case "tweet_update":list.Add(Tweet(body));break;
    case "tweet_deleted":list.Add(new SocialItem{Kind="delete",Id=S(body,"id")});break;
    case "external_message":if(!T(body,"isWebhook"))list.Add(Social(body));break;
    case "following_update":list.Add(Relation(body,"SEGUIU","following"," seguiu "));break;
    case "unfollowing_update":list.Add(Relation(body,"PERFIL","unfollowing"," deixou de seguir "));break;
    case "affiliated_update":list.Add(Relation(body,"PERFIL","affiliate"," passou a ter como afiliada a conta "));break;
    case "profile_update":list.Add(Profile(body));break;
    case "profile_pinned_update":{var pin=A(V(body,"pinned")).FirstOrDefault();var t=pin==null?null:Tweet(pin);var h=Handle(V(body,"user"));if(t!=null&&h!=null)list.Add(new SocialItem{Id="pin_"+h+"_"+t.Id,Platform="X",Type="PERFIL",Handle=h,Name=UserName(V(body,"user")),Followers=Followers(V(body,"user")),Verified=Flag(V(body,"user")),Text="@"+h+" fixou no perfil: "+t.Text,Quoted=t.Quoted});break;}
    // Known and of no use here: they repeat a post, or bring J7's own data.
    case "quoted_tweet":case "token_meta":case "follow_scan":case "charity_event":case "hidden_accounts_updated":case "pong":case "status":case "auth_error":
    case "unaffiliated_update":case "profile_affiliation_update":case "profile_unpinned_update":case "profile_suspended_update":case "profile_deactivated_update":break;
    default:known=false;break;
   }
   list.RemoveAll(x=>x==null||string.IsNullOrEmpty(x.Id));foreach(var x in list){x.Source=Source;x.Received=now;}return list;
  }
  static bool? Flag(object user){var v=V(user,"verified");return v is bool?(bool?)(bool)v:null;}
  static double? Followers(object user){return N(user,"followersCount")??N(V(user,"metrics"),"followers");}
  static string UserName(object user){return S(user,"name")??S(V(user,"profile"),"name");}
  static string Nested(object t){if(t==null)return null;var s=S(t,"text");var inner=V(t,"quotedTweet");return (s??"")+(inner==null?"":"\n"+S(inner,"text"));}
  static SocialItem Tweet(object t){
   if(D(t)==null)return null;var a=V(t,"author");var m=V(t,"metrics");var card=V(t,"card");string type=S(t,"type");
   var quoted=string.Join("\n",new[]{Nested(V(t,"quotedTweet")),T(t,"isReply")||type=="REPLY"?Nested(V(t,"replyTo")):null,card==null?null:S(card,"title"),S(V(t,"article"),"title")}.Where(x=>!string.IsNullOrWhiteSpace(x)));
   // Some faster paths send the contract in its own field, before the text is complete.
   string ca=S(t,"contractAddress"),text=S(t,"text")??"";if(PublicApi.IsAddress(ca)&&text.IndexOf(ca,StringComparison.OrdinalIgnoreCase)<0&&quoted.IndexOf(ca,StringComparison.OrdinalIgnoreCase)<0)quoted=(quoted+"\n"+ca).Trim();
   return new SocialItem{Id=S(t,"id"),Platform="X",Type=T(t,"isRetweet")?"RETWEET":type??"TWEET",Handle=Handle(a),Name=UserName(a),Text=text,Quoted=quoted,Published=Time(V(t,"createdAt")),Followers=Positive(Followers(a)),Verified=Flag(a),Likes=N(m,"likes"),Reposts=N(m,"retweets"),Replies=N(m,"replies"),Views=N(m,"views")};
  }
  // Zero followers in a partial copy means "not filled yet".
  static double? Positive(double? v){return v>0?v:null;}
  static SocialItem Social(object p){
   if(D(p)==null)return null;string type=S(p,"type");
   if(type=="YOUTUBE_DELETION")return new SocialItem{Kind="delete",Id=S(p,"id")};if(type=="TIKTOK_VIDEO_UPDATE"||type=="YOUTUBE_IMAGE_UPDATE")return null;
   var a=V(p,"author");return new SocialItem{Id=S(p,"id"),Platform=S(p,"platform")??"Outra",Type=T(p,"isRetweet")?"RETWEET":T(p,"isReply")?"REPLY":T(p,"isQuote")?"QUOTE":"TWEET",Handle=Handle(a),Name=UserName(a),Verified=Flag(a),Text=WebUtility.HtmlDecode(S(p,"text")??""),Quoted=WebUtility.HtmlDecode(Nested(V(p,"quotedTweet"))??""),Published=Time(V(p,"createdAt"))??Time(V(p,"timestamp"))};
  }
  static SocialItem Relation(object b,string type,string other,string verb){
   var u=V(b,"user");var o=V(b,other);string h=Handle(u),to=Handle(o);if(h==null||to==null)return null;string id=S(b,"id")??other+"_"+h+"_"+to;
   DateTime? when=null;int cut=id.LastIndexOf('_');if(S(b,"id")!=null&&cut>0)when=Time(id.Substring(cut+1));
   return new SocialItem{Id=id,Platform="X",Type=type,Handle=h,Name=UserName(u),Followers=Followers(u),Verified=Flag(u),Published=when,Text="@"+h+verb+"@"+to+(UserName(o)==null?"":" ("+UserName(o)+")")};
  }
  static string Bio(object user){var p=V(user,"profile");return S(p,"description")??S(V(p,"description"),"text")??"";}
  static SocialItem Profile(object b){
   var u=V(b,"user");var old=V(b,"before");string h=Handle(u);if(h==null)return null;var parts=new List<string>();
   if(UserName(u)!=UserName(old)&&UserName(u)!=null)parts.Add("nome: "+UserName(old)+" > "+UserName(u));if(old!=null&&Bio(u)!=Bio(old))parts.Add("descrição: "+Bio(u));
   if(T(b,"privated"))parts.Add("conta ficou privada");if(T(b,"unprivated"))parts.Add("conta voltou a ser pública");if(parts.Count==0)return null;string text="@"+h+" mudou o perfil. "+string.Join(". ",parts);
   return new SocialItem{Id="perfil_"+h+"_"+Hash(text),Platform="X",Type="PERFIL",Handle=h,Name=UserName(u),Followers=Followers(u),Verified=Flag(u),Text=text};
  }
  static string Hash(string s){using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s)),0,6).Replace("-","").ToLowerInvariant();}
 }

 public enum J7State {Off,Connecting,Waiting,On,SourceDown,Refused}
 // Minimal Socket.IO v4 client over WebSocket. It sends only the login, the answer to the server's ping, and nothing else:
 // there is no code here to deploy, buy, sell, change accounts or touch a wallet. The access code stays in memory and is never written anywhere.
 public sealed class J7Client:IDisposable {
  public static readonly string[] Servers={"wss://nyc.j7tracker.io","wss://dfw.j7tracker.io"};
  // Set only by tests/, which use a simulated server on this computer. Null in the published program.
  internal static string Local;internal static Action<string> Sent;internal static Func<int,TimeSpan> Wait=Delay;
  const int MaxMessage=8388608;
  readonly Action<string,object,DateTime> deliver;readonly Action<bool,DateTime> online;readonly object sync=new object();readonly Random random=new Random();
  System.Threading.CancellationTokenSource stop;string token;int run;
  public J7State State {get;private set;} public string Detail {get;private set;} public DateTime LastMessage {get;private set;} public DateTime Since {get;private set;} public DateTime? Expires {get;private set;}
  public int Attempts {get;private set;} public int Reconnections {get;private set;} public int Messages {get;private set;} public int Malformed {get;private set;} public Task Work {get;private set;}
  double patience=20; // seconds without any sign of life, the server's own call included, before the connection is dead
  // After the computer sleeps, the socket still looks open for a while. What was published in that time never arrived.
  public bool Silent(DateTime now){lock(sync)return (State==J7State.On||State==J7State.SourceDown)&&now-LastMessage>TimeSpan.FromSeconds(patience+5);}
  // "online" receives the time of the change. An end counts from the last sign of life, not from the moment it was noticed.
  public J7Client(Action<string,object,DateTime> deliver,Action<bool,DateTime> online){this.deliver=deliver;this.online=online;Detail="Conexão desligada";}

  // 2 s, 4 s, 8 s... up to 5 minutes, plus up to 25% so that many clients do not return together.
  public static TimeSpan Delay(int failures){return TimeSpan.FromSeconds(Math.Min(300,Math.Pow(2,Math.Min(10,Math.Max(1,failures)))));}
  public static DateTime? Expiry(string jwt){
   try{var parts=(jwt??"").Split('.');if(parts.Length!=3)return null;string b=parts[1].Replace('-','+').Replace('_','/');b=b.PadRight(b.Length+(4-b.Length%4)%4,'=');
    var d=new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(b))) as Dictionary<string,object>;object exp;double s;
    return d!=null&&d.TryGetValue("exp",out exp)&&double.TryParse(Convert.ToString(exp,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out s)&&s>0&&s<1e11?(DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(s):null;}catch(Exception){return null;}
  }
  public void Start(string access){
   Stop();access=(access??"").Trim();if(access.Length<20||access.Any(c=>char.IsWhiteSpace(c)||c=='"'||c=='\\'))throw new Exception("Código de acesso inválido.");
   var exp=Expiry(access);if(exp.HasValue&&exp.Value<=DateTime.UtcNow)throw new Exception("Este código de acesso já expirou.");
   lock(sync){token=access;Expires=exp;Attempts=Reconnections=0;stop=new System.Threading.CancellationTokenSource();int mine=++run;var cancel=stop.Token;Set(mine,J7State.Connecting,"Conectando");Work=Task.Run(()=>Loop(mine,cancel));}
  }
  public void Stop(){System.Threading.CancellationTokenSource old;DateTime last;lock(sync){last=LastMessage;run++;old=stop;stop=null;token=null;Expires=null;State=J7State.Off;Detail="Conexão desligada";Since=DateTime.UtcNow;}if(old!=null){old.Cancel();online(false,last);}}
  public void Dispose(){Stop();}
  void Set(int mine,J7State state,string detail){lock(sync){if(mine!=run)return;if(State!=state)Since=DateTime.UtcNow;State=state;Detail=detail;}}

  sealed class Refusal:Exception{public Refusal(string m):base(m){}}
  sealed class Crowded:Exception{public Crowded():base("Conexões demais nesta conta"){}}
  // The messages of the documentation that a new attempt with the same code cannot solve.
  static Exception Problem(string text){
   string t=(text??"").ToLowerInvariant();if(t.Contains("too many"))return new Crowded();
   if(t.Contains("invalid token")||t.Contains("invalid session"))return new Refusal("O J7 recusou o código de acesso. Ele vale 12 horas; entre de novo no J7 e cole um código novo.");
   if(t.Contains("disabled"))return new Refusal("O J7 informou que a conta está desativada.");if(t.Contains("unknown user"))return new Refusal("O J7 não reconheceu o usuário deste código.");
   return new IOException("O J7 recusou a conexão");
  }
  async Task Loop(int mine,System.Threading.CancellationToken cancel){
   int failures=0;
   while(!cancel.IsCancellationRequested){
    string why;TimeSpan pause;string access;lock(sync){if(mine!=run)return;access=token;Attempts++;}var began=DateTime.UtcNow;bool worked=false;
    try{
     if(Expires.HasValue&&Expires.Value<=DateTime.UtcNow)throw new Refusal("O código de acesso expirou. Entre de novo no J7 e cole um código novo.");
     string server=Local??Servers[(Attempts-1)%Servers.Length];await Session(mine,server,access,()=>worked=true,cancel).ConfigureAwait(false);why="O servidor encerrou a conexão";
    }catch(Refusal e){Set(mine,J7State.Refused,e.Message);Offline(mine);return;}
    catch(OperationCanceledException){if(cancel.IsCancellationRequested)return;why="Sem resposta do servidor";}
    catch(Crowded e){why=e.Message;failures=Math.Max(failures,8);}
    catch(PlatformNotSupportedException){Set(mine,J7State.Refused,"Este Windows não oferece a conexão necessária. É preciso o Windows 8 ou mais novo.");Offline(mine);return;}
    catch(Exception e){why=e is IOException?e.Message:"Falha de conexão ("+e.GetType().Name+")";}
    Offline(mine);if(cancel.IsCancellationRequested)return;if(worked){Reconnections++;if(DateTime.UtcNow-began>TimeSpan.FromMinutes(1))failures=0;}failures++;pause=Wait(failures);double extra;lock(random)extra=1+random.NextDouble()*.25;pause=TimeSpan.FromMilliseconds(pause.TotalMilliseconds*extra);
    Set(mine,J7State.Waiting,why+". Nova tentativa em "+Math.Ceiling(pause.TotalSeconds).ToString("0",CultureInfo.InvariantCulture)+" s");
    try{await Task.Delay(pause,cancel).ConfigureAwait(false);}catch(OperationCanceledException){return;}
    Set(mine,J7State.Connecting,"Conectando");
   }
  }
  void Offline(int mine){DateTime last;lock(sync){if(mine!=run)return;last=LastMessage;}online(false,last);}
  async Task Session(int mine,string server,string access,Action opened,System.Threading.CancellationToken cancel){
   var js=new JavaScriptSerializer{MaxJsonLength=MaxMessage,RecursionLimit=60};bool feeding=false,source=true;double quiet=20;
   using(var ws=new System.Net.WebSockets.ClientWebSocket()){
    using(var limit=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(cancel)){limit.CancelAfter(15000);await ws.ConnectAsync(new Uri(server+"/socket.io/?EIO=4&transport=websocket"),limit.Token).ConfigureAwait(false);}
    var buffer=new byte[16384];
    for(;;){
     string text=null;using(var all=new MemoryStream())using(var limit=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(cancel)){
      limit.CancelAfter(TimeSpan.FromSeconds(quiet));System.Net.WebSockets.WebSocketReceiveResult r;
      do{r=await ws.ReceiveAsync(new ArraySegment<byte>(buffer),limit.Token).ConfigureAwait(false);if(r.MessageType==System.Net.WebSockets.WebSocketMessageType.Close)return;all.Write(buffer,0,r.Count);if(all.Length>MaxMessage)throw new IOException("Mensagem grande demais");}while(!r.EndOfMessage);
      if(r.MessageType==System.Net.WebSockets.WebSocketMessageType.Text)text=Encoding.UTF8.GetString(all.ToArray());}
     var now=DateTime.UtcNow;lock(sync){if(mine!=run)return;LastMessage=now;}if(string.IsNullOrEmpty(text))continue;
     if(text[0]=='0'){ // open: how often the server calls, and how long it waits
      double every=25000,wait=20000;try{var o=js.DeserializeObject(text.Substring(1)) as Dictionary<string,object>;if(o!=null){every=Convert.ToDouble(o["pingInterval"],CultureInfo.InvariantCulture);wait=Convert.ToDouble(o["pingTimeout"],CultureInfo.InvariantCulture);}}catch(Exception){}
      quiet=Math.Max(1,Math.Min(180,(every+wait)/1000));lock(sync)patience=quiet;await Send(ws,"40"+js.Serialize(new Dictionary<string,string>{{"token",access}}),cancel).ConfigureAwait(false);continue;}
     if(text[0]=='1')return;if(text=="2"){await Send(ws,"3",cancel).ConfigureAwait(false);continue;}
     if(text.StartsWith("40",StringComparison.Ordinal)){opened();await Send(ws,"42"+js.Serialize(new object[]{"user_connected",access}),cancel).ConfigureAwait(false);Set(mine,J7State.Connecting,"Conectado, aguardando as publicações");continue;}
     if(text.StartsWith("41",StringComparison.Ordinal))return;
     if(text.StartsWith("44",StringComparison.Ordinal)){string m=text.Substring(2);try{var o=js.DeserializeObject(m) as Dictionary<string,object>;if(o!=null&&o.ContainsKey("message"))m=Convert.ToString(o["message"],CultureInfo.InvariantCulture);}catch(Exception){}throw Problem(m);}
     if(!text.StartsWith("42",StringComparison.Ordinal))continue;
     string name=null;object body=null;try{var a=js.DeserializeObject(text.Substring(2)) as object[];if(a==null||a.Length==0||!(a[0] is string))throw new FormatException();name=(string)a[0];body=a.Length>1?a[1]:null;}catch(Exception){lock(sync)Malformed++;continue;}
     var fields=body as Dictionary<string,object>;object value=null;
     if(name=="auth_error"){if(fields!=null)fields.TryGetValue("error",out value);throw Problem(Convert.ToString(value??body,CultureInfo.InvariantCulture));}
     lock(sync){if(mine!=run)return;Messages++;}
     // "status" talks about J7's own link with X, not about this socket.
     if(name=="status"){source=!(fields!=null&&fields.TryGetValue("connected",out value)&&value is bool&&!(bool)value);if(feeding){online(source,now);Set(mine,source?J7State.On:J7State.SourceDown,source?"Recebendo publicações":"Conectado, mas o J7 está sem receber do X");}continue;}
     if(!feeding){feeding=true;online(source,now);Set(mine,source?J7State.On:J7State.SourceDown,source?"Recebendo publicações":"Conectado, mas o J7 está sem receber do X");}
     try{deliver(name,body,now);}catch(Exception){lock(sync)Malformed++;}
    }
   }
  }
  static async Task Send(System.Net.WebSockets.ClientWebSocket ws,string text,System.Threading.CancellationToken cancel){
   if(Sent!=null)Sent(text);using(var limit=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(cancel)){limit.CancelAfter(10000);await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)),System.Net.WebSockets.WebSocketMessageType.Text,true,limit.Token).ConfigureAwait(false);}
  }
 }
}
