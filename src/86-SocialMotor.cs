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
 // Market side of a token, copied from the radar at the time of the evaluation.
 public sealed class SocialToken {
  public string Address,Symbol,Name,Pair,Dex;public DateTime? Created;public DateTime Seen;public double? MC,Liquidity,VolumeGrowth,Buys,Sells,Change;
  public static SocialToken Of(Token t,DateTime now){return new SocialToken{Address=t.Address,Symbol=t.Symbol,Name=t.Name,Pair=t.Pair,Dex=t.Dex,Created=t.Age.HasValue?(DateTime?)t.Seen.AddMinutes(-t.Age.Value):null,Seen=t.Seen,MC=t.MC,Liquidity=t.Liquidity,VolumeGrowth=t.VolumeGrowth,Buys=t.Buys,Sells=t.Sells,Change=t.Change};}
  List<string> terms;public List<string> Terms {get{return terms??(terms=SocialText.TokenTerms(Symbol,Name));}}
  // Does the chain follow the talk? Null = not enough data, which is not a "no".
  public bool? Follows(DateTime now){if(now-Seen>TimeSpan.FromMinutes(2)||!VolumeGrowth.HasValue||!Buys.HasValue||!Sells.HasValue)return null;return VolumeGrowth>0&&Buys>Sells;}
 }
 public sealed class TokenLink {
  public string Address,Evidence,Role,RoleReason;public bool Cited;public DateTime? CitedAt;public SocialToken Token;
 }
 public sealed class Narrative {
  public string Id,Name,Stage,StageReason,Quality,QualityReason,FirstHandle;public List<string> Terms=new List<string>();public List<SocialPost> Posts=new List<SocialPost>();
  public DateTime First,Last;public int Mentions,Amplifications,Authors,M5,M15,M60,P5,P15,P60,A15,B15,A60,Peak60,Suspects;public double Reach;public bool ReachPartial,Gap;
  public List<TokenLink> Tokens=new List<TokenLink>();
  // Null when the window before had nothing: a percentage over zero does not exist.
  public static double? Growth(int current,int before){return before>0?(double?)((double)current/before-1)*100:null;}
  public double SuspectShare {get{return Mentions==0?0:(double)Suspects/Mentions;}}
 }
 public sealed class SocialEvent {public DateTime When;public string Handle,Kind,Text,Why,Key;public List<string> Contracts=new List<string>();}
 public sealed class AccountRow {public string Author,Handle,Platform;public double? Followers;public bool? Verified;public int Posts,Firsts,Contracts,Suspects;public DateTime Last;}
 public sealed class SocialReport {
  public DateTime Time;public bool Gap;public int Posts,Background;public List<Narrative> Narratives=new List<Narrative>();public List<SocialEvent> Events=new List<SocialEvent>();public List<AccountRow> Accounts=new List<AccountRow>();
 }

 // The thresholds are a first guess, not fitted to any result. Any change needs a new Version, so that results are never mixed.
 public static class SocialEngine {
  public const string Version="S1";
  public const string Emerging="Emergente",Accelerating="Acelerando",Established="Consolidada",Saturated="Saturada",Fading="Decadente",Small="Sem amostra",Blind="Indeterminada";
  public const string Organic="Orgânica provável",Mixed="Mista",Artificial="Artificial provável",Unknown="Indeterminada";
  public const int MinAuthors=3;public const double BigAccount=100000;

  public static SocialReport Evaluate(SocialMemory m,IList<SocialToken> tokens,DateTime now,string source="J7"){
   var r=new SocialReport{Time=now,Gap=m.Gap(now.AddMinutes(-60),now,source)};var day=now.AddHours(-24);
   var posts=m.Posts.Values.Where(p=>p.Received<=now&&p.When>day).OrderBy(p=>p.When).ThenBy(p=>p.Key,StringComparer.Ordinal).ToList();r.Posts=posts.Count;
   // Names in Chinese have no spaces around them, so the ones on the radar are searched inside the text.
   var han=tokens.SelectMany(t=>t.Terms).Where(SocialText.HasHan).Distinct().ToArray();
   var terms=new Dictionary<SocialPost,List<string>>();var index=new Dictionary<string,List<SocialPost>>(StringComparer.Ordinal);var kinds=new Dictionary<string,TermKind>(StringComparer.Ordinal);
   foreach(var p in posts){
    var set=new HashSet<string>(p.Terms.Keys,StringComparer.Ordinal);foreach(var t in p.Terms){TermKind k;if(!kinds.TryGetValue(t.Key,out k)||t.Value>k)kinds[t.Key]=t.Value;}
    if(han.Length>0&&SocialText.HasHan(p.Text+p.Quoted)){string all=SocialText.Plain(p.Text+"\n"+p.Quoted);foreach(var h in han)if(all.Contains(h)){set.Add(h);if(!kinds.ContainsKey(h))kinds[h]=TermKind.Phrase;}}
    terms[p]=set.ToList();foreach(var t in set){List<SocialPost> l;if(!index.TryGetValue(t,out l))index[t]=l=new List<SocialPost>();l.Add(p);}}
   var suspects=Suspicious(posts);
   // A plain word in many posts since the beginning of the day is background, not a theme. A theme that took over later stays.
   var half=new HashSet<SocialPost>(posts.Take(posts.Count/2));
   Func<string,bool> background=t=>posts.Count>=80&&kinds[t]<TermKind.Hashtag&&index[t].Count>posts.Count*.15&&index[t].Count(half.Contains)>half.Count*.15;r.Background=index.Keys.Count(background);
   var strong=index.Where(x=>!background(x.Key)&&(kinds[x.Key]==TermKind.Contract||x.Value.Select(p=>p.Author).Distinct().Skip(1).Any())).OrderByDescending(x=>x.Value.Count).ThenBy(x=>x.Key,StringComparer.Ordinal).Take(600).Select(x=>x.Key).ToList();
   foreach(var group in Groups(strong,index,terms)){var n=Describe(group,index,kinds,suspects,now,r.Gap);n.Tokens=Related(n,tokens);r.Narratives.Add(n);}
   r.Narratives=r.Narratives.OrderByDescending(n=>n.Stage==Accelerating).ThenByDescending(n=>n.A60).ThenByDescending(n=>n.Mentions).ThenBy(n=>n.Id,StringComparer.Ordinal).Take(150).ToList();
   r.Events=Events(posts,r.Narratives,now);r.Accounts=Accounts(posts,r.Narratives,suspects);return r;
  }

  // Terms that appear in the same posts are the same subject. The identity is the term that arrived first, so it survives new terms.
  static List<List<string>> Groups(List<string> strong,Dictionary<string,List<SocialPost>> index,Dictionary<SocialPost,List<string>> terms){
   var position=new Dictionary<string,int>(StringComparer.Ordinal);for(int i=0;i<strong.Count;i++)position[strong[i]]=i;var parent=Enumerable.Range(0,strong.Count).ToArray();
   Func<int,int> root=null;root=i=>parent[i]==i?i:parent[i]=root(parent[i]);var together=new Dictionary<long,int>();
   foreach(var list in terms.Values){var ids=list.Where(position.ContainsKey).Select(t=>position[t]).OrderBy(i=>i).ToArray();for(int a=0;a<ids.Length;a++)for(int b=a+1;b<ids.Length;b++){long k=(long)ids[a]*100000+ids[b];int c;together.TryGetValue(k,out c);together[k]=c+1;}}
   foreach(var x in together){int a=(int)(x.Key/100000),b=(int)(x.Key%100000),na=index[strong[a]].Count,nb=index[strong[b]].Count;if(x.Value>=2&&x.Value>=.5*(na+nb-x.Value))parent[root(a)]=root(b);}
   var groups=Enumerable.Range(0,strong.Count).GroupBy(root).Select(g=>g.Select(i=>strong[i]).ToList()).ToList();
   // A contract is one token, not a theme: when most of its posts share a subject it belongs to it.
   foreach(var g in groups.Where(g=>g.All(t=>t.StartsWith("0x",StringComparison.Ordinal)&&t.Length==42)).ToArray()){
    var own=index[g[0]];var home=groups.Where(o=>o!=g&&!o.All(t=>t.StartsWith("0x",StringComparison.Ordinal)&&t.Length==42)).Select(o=>new{O=o,C=own.Count(p=>o.Any(t=>terms[p].Contains(t)))}).Where(o=>o.C*2>own.Count).OrderByDescending(o=>o.C).ThenBy(o=>o.O[0],StringComparer.Ordinal).FirstOrDefault();
    if(home!=null){home.O.AddRange(g);groups.Remove(g);}}
   return groups;
  }

  static Narrative Describe(List<string> group,Dictionary<string,List<SocialPost>> index,Dictionary<string,TermKind> kinds,Dictionary<string,string> suspects,DateTime now,bool gap){
   var n=new Narrative{Gap=gap};n.Posts=group.SelectMany(t=>index[t]).Distinct().OrderBy(p=>p.When).ThenBy(p=>p.Key,StringComparer.Ordinal).ToList();
   n.Id=group.OrderBy(t=>index[t].Min(p=>p.Received)).ThenBy(t=>t,StringComparer.Ordinal).First();
   n.Terms=group.OrderByDescending(t=>kinds[t]==TermKind.Contract?-1:(int)kinds[t]).ThenByDescending(t=>index[t].Count).ThenBy(t=>t,StringComparer.Ordinal).ToList();
   var top=n.Terms[0];n.Name=kinds[top]==TermKind.Cashtag?"$"+top.ToUpperInvariant():kinds[top]==TermKind.Hashtag?"#"+top:kinds[top]==TermKind.Contract?top.Substring(0,6)+"…"+top.Substring(38):top;
   n.First=n.Posts.Min(p=>p.When);n.Last=n.Posts.Max(p=>p.When);n.FirstHandle=n.Posts[0].Handle;
   var said=n.Posts.Where(p=>!p.Amplifies).ToList();n.Mentions=said.Count;n.Amplifications=n.Posts.Count-said.Count;n.Authors=said.Select(p=>p.Author).Distinct().Count();n.Suspects=said.Count(p=>suspects.ContainsKey(p.Key));
   Func<double,double,IEnumerable<SocialPost>> between=(from,to)=>said.Where(p=>p.When>now.AddMinutes(-from)&&p.When<=now.AddMinutes(-to));
   n.M5=between(5,0).Count();n.P5=between(10,5).Count();n.M15=between(15,0).Count();n.P15=between(30,15).Count();n.M60=between(60,0).Count();n.P60=between(120,60).Count();
   // The stage counts people, not posts, and leaves out what looks artificial.
   var clean=said.Where(p=>!suspects.ContainsKey(p.Key)).ToList();var at=clean.Select(p=>p.When).ToList();var who=clean.Select(p=>p.Author).ToArray();
   Func<DateTime,int> after=t=>{int lo=0,hi=at.Count;while(lo<hi){int mid=(lo+hi)/2;if(at[mid]<=t)lo=mid+1;else hi=mid;}return lo;};var seen=new HashSet<string>(StringComparer.Ordinal);
   Func<DateTime,double,int> people=(end,minutes)=>{seen.Clear();for(int i=after(end.AddMinutes(-minutes)),last=after(end);i<last;i++)seen.Add(who[i]);return seen.Count;};
   n.A15=people(now,15);n.B15=people(now.AddMinutes(-15),15);n.A60=people(now,60);for(var end=now;end>n.First&&end>now.AddHours(-24);end=end.AddMinutes(-15))n.Peak60=Math.Max(n.Peak60,people(end,60));
   var reach=n.Posts.GroupBy(p=>p.Author).Select(g=>g.Max(p=>p.Followers)).ToList();n.Reach=reach.Sum(x=>x??0);n.ReachPartial=reach.Any(x=>!x.HasValue);
   Judge(n,said,suspects);SetStage(n,now);return n;
  }

  static void Judge(Narrative n,List<SocialPost> said,Dictionary<string,string> suspects){
   if(n.Mentions<5){n.Quality=Unknown;n.QualityReason="Menos de 5 menções";return;}
   double s=n.SuspectShare,perAuthor=(double)n.Mentions/Math.Max(1,n.Authors);var why=said.Where(p=>suspects.ContainsKey(p.Key)).GroupBy(p=>suspects[p.Key]).OrderByDescending(g=>g.Count()).Select(g=>g.Key+" ("+g.Count()+")").ToList();
   if(perAuthor>=4)why.Add("poucos autores para muitas menções");n.Quality=s>=.5||perAuthor>=6?Artificial:s>=.2||perAuthor>=4?Mixed:Organic;
   n.QualityReason=why.Count==0?"Sem repetição suspeita nas publicações recebidas":string.Join("; ",why);
  }
  static void SetStage(Narrative n,DateTime now){
   Action<string,string> set=(stage,why)=>{n.Stage=stage;n.StageReason=why;};double age=(now-n.First).TotalMinutes;
   if(n.Gap){set(Blind,"A fonte ficou sem entregar em parte da última hora. O silêncio pode ser só falta de dados.");return;}
   if(n.Peak60<MinAuthors){set(Small,"Menos de "+MinAuthors+" autores sem suspeita em uma hora.");return;}
   string now15=n.A15+" autores em 15 min, "+n.B15+" nos 15 anteriores";
   if(n.A60<=.5*n.Peak60&&n.A15<=n.B15){set(Fading,n.A60+" autores na última hora, contra pico de "+n.Peak60+".");return;}
   if(n.A15>=MinAuthors&&n.A15>=1.5*Math.Max(1,n.B15)&&age>30){set(Accelerating,now15+".");return;}
   if(age<=60){set(Emerging,"Primeira publicação há "+Math.Max(0,age).ToString("0",CultureInfo.InvariantCulture)+" min; "+now15+".");return;}
   if(age>=180&&n.A15<=n.B15&&(n.SuspectShare>=.4||n.Peak60>=10&&n.A60<.8*n.Peak60)){set(Saturated,"Crescimento parado: "+now15+(n.SuspectShare>=.4?", com muita repetição":", abaixo do pico de "+n.Peak60)+".");return;}
   set(Established,n.A60+" autores na última hora, perto do pico de "+n.Peak60+".");
  }

  // Signs of artificial engagement, by post. The sources do not give the age of an account, so that sign is not available.
  public static Dictionary<string,string> Suspicious(IList<SocialPost> posts){
   var found=new Dictionary<string,string>(StringComparer.Ordinal);Action<SocialPost,string> mark=(p,why)=>{if(!found.ContainsKey(p.Key))found[p.Key]=why;};var said=posts.Where(p=>!p.Amplifies&&p.Type!="SEGUIU"&&p.Type!="PERFIL").ToList();
   // The same text from three or more accounts within an hour. The first one may be the source, so it is not marked.
   foreach(var g in said.Where(p=>p.Print.Length>=12).GroupBy(p=>p.Print)){var l=g.OrderBy(p=>p.When).ToList();if(l.Count<3)continue;for(int i=1;i<l.Count;i++){var near=l.Where(p=>Math.Abs((p.When-l[i].When).TotalMinutes)<=60).Select(p=>p.Author).Distinct().Count();if(near>=3)mark(l[i],"texto igual em várias contas");}}
   // The same account repeating itself: the first two count.
   foreach(var g in said.Where(p=>p.Print.Length>0).GroupBy(p=>p.Author+"|"+p.Print)){var l=g.OrderBy(p=>p.When).ToList();for(int i=2;i<l.Count;i++)if((l[i].When-l[i-2].When).TotalMinutes<=60)mark(l[i],"conta repetindo o texto");}
   foreach(var p in said){if(p.Terms.Count(t=>t.Value==TermKind.Cashtag)>=5||p.Contracts.Count>=3)mark(p,"lista de vários tokens");else if(p.Views>0&&p.Likes>p.Views)mark(p,"mais curtidas do que visualizações");}
   return found;
  }

  static List<TokenLink> Related(Narrative n,IList<SocialToken> tokens){
   var list=new List<TokenLink>();var cited=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);foreach(var p in n.Posts)foreach(var c in p.Contracts){DateTime d;if(!cited.TryGetValue(c.Key,out d)||c.Value<d)cited[c.Key]=c.Value;}
   var terms=new HashSet<string>(n.Terms,StringComparer.Ordinal);
   foreach(var t in tokens){DateTime at;if(cited.TryGetValue(t.Address,out at)){list.Add(new TokenLink{Address=t.Address,Token=t,Cited=true,CitedAt=at,Evidence="Contrato citado"});continue;}
    var same=t.Terms.FirstOrDefault(terms.Contains);if(same!=null)list.Add(new TokenLink{Address=t.Address,Token=t,Evidence="Nome igual: "+same});}
   foreach(var c in cited)if(!list.Any(l=>string.Equals(l.Address,c.Key,StringComparison.OrdinalIgnoreCase)))list.Add(new TokenLink{Address=c.Key,Cited=true,CitedAt=c.Value,Evidence="Contrato citado, fora do radar"});
   Roles(n,list);return list.OrderByDescending(l=>l.Role=="Possível original").ThenByDescending(l=>l.Cited).ThenByDescending(l=>l.Token==null?0:l.Token.Liquidity??0).ThenBy(l=>l.Address,StringComparer.Ordinal).ToList();
  }
  // Order of appearance is evidence, not proof: the pool may be newer than the contract, and a copy may be cited first.
  static void Roles(Narrative n,List<TokenLink> list){
   Action<TokenLink,string,string> set=(l,role,why)=>{l.Role=role;l.RoleReason=why;};var rivals=new List<TokenLink>();
   foreach(var l in list){if(l.Token==null)set(l,"Indeterminado","Sem dados de mercado; a rede do contrato não foi confirmada");else if(!l.Cited&&l.Token.Created.HasValue&&l.Token.Created<n.First.AddHours(-24))set(l,"Anterior ao assunto","O pool existia mais de 24 h antes da primeira publicação");else rivals.Add(l);}
   if(rivals.Count==0)return;if(rivals.Count==1){set(rivals[0],"Único encontrado",rivals[0].Cited?"Contrato citado; nenhum outro token relacionado no radar":"Só o nome coincide; pode ser coincidência");return;}
   var quoted=rivals.Where(l=>l.Cited).OrderBy(l=>l.CitedAt).ToList();TokenLink first=null;string reason=null;
   if(quoted.Count==1||quoted.Count>1&&quoted[1].CitedAt-quoted[0].CitedAt>=TimeSpan.FromMinutes(2)){first=quoted[0];reason="Contrato citado antes dos outros";}
   var born=rivals.All(l=>l.Token.Created.HasValue)?rivals.OrderBy(l=>l.Token.Created).ToList():null;bool clear=born!=null&&born[1].Token.Created-born[0].Token.Created>=TimeSpan.FromMinutes(5);
   if(first==null&&quoted.Count==0&&clear){first=born[0];reason="Pool mais antigo entre os de mesmo nome";}
   else if(first!=null&&clear&&born[0]!=first){first=null;reason="O contrato citado primeiro não é o do pool mais antigo";}
   foreach(var l in rivals){if(first==null)set(l,"Indeterminado",reason??"A ordem de aparecimento não separa os tokens");else if(l==first)set(l,"Possível original",reason);else set(l,"Possível cópia","Apareceu depois de "+(first.Token.Symbol??first.Address));}
  }

  static List<SocialEvent> Events(IList<SocialPost> posts,IList<Narrative> narratives,DateTime now){
   var list=new List<SocialEvent>();
   foreach(var p in posts.Where(p=>p.When>now.AddHours(-6)&&!p.Amplifies)){
    bool big=p.Followers>=BigAccount;string why=p.Contracts.Count>0&&big?"Conta grande citou um contrato":p.Type=="SEGUIU"?"Conta acompanhada seguiu outra":p.Type=="PERFIL"?"Conta acompanhada mudou o perfil":p.Deleted.HasValue&&(big||p.Contracts.Count>0)?"Publicação apagada":big&&narratives.Any(n=>n.Posts[0]==p&&n.Authors>=MinAuthors)?"Conta grande abriu um assunto que outros seguiram":null;
    if(why!=null)list.Add(new SocialEvent{When=p.When,Handle=p.Handle,Kind=p.Type,Text=p.Text,Why=why,Key=p.Key,Contracts=p.Contracts.Keys.ToList()});}
   foreach(var n in narratives.Where(n=>n.Stage==Accelerating))list.Add(new SocialEvent{When=n.Last,Handle=n.FirstHandle,Kind="ASSUNTO",Text=n.Name,Why="Assunto acelerando: "+n.StageReason,Key="assunto|"+n.Id});
   return list.OrderByDescending(e=>e.When).ThenBy(e=>e.Key,StringComparer.Ordinal).Take(100).ToList();
  }
  static List<AccountRow> Accounts(IList<SocialPost> posts,IList<Narrative> narratives,Dictionary<string,string> suspects){
   var firsts=narratives.Where(n=>n.Authors>=MinAuthors).GroupBy(n=>n.Posts[0].Author).ToDictionary(g=>g.Key,g=>g.Count());
   return posts.GroupBy(p=>p.Author).Select(g=>{int f;firsts.TryGetValue(g.Key,out f);var last=g.OrderBy(p=>p.Received).Last();return new AccountRow{Author=g.Key,Handle=last.Handle,Platform=last.Platform,Followers=g.Max(p=>p.Followers),Verified=last.Verified,Posts=g.Count(),Firsts=f,Contracts=g.SelectMany(p=>p.Contracts.Keys).Distinct().Count(),Suspects=g.Count(p=>suspects.ContainsKey(p.Key)),Last=g.Max(p=>p.When)};}).OrderByDescending(a=>a.Firsts).ThenByDescending(a=>a.Followers??0).ThenBy(a=>a.Author,StringComparer.Ordinal).Take(200).ToList();
  }
 }

 // What happened to the price after a token was related to a subject. Uses the same Shadow study of the agent, in a separate file.
 // Each study has a control: a token with no subject, of similar size, at the same moment.
 public sealed class SocialStudy {
  public string Narrative,Name,Stage,Quality,Evidence,Role,FirstHandle,Version,ControlOf;public int Unanswered,Authors,Mentions;public DateTime Started;public ShadowStudy Study;
  public bool Control {get{return ControlOf!=null;}}
 }
 public static class SocialResults {
  public const int Enough=30;
  public sealed class Row {public string Group;public int Started,Done,Priced,Net;public double? MedianRaw,MeanNet,Positive;public string Verdict;}
  static double? Median(List<double> v){if(v.Count==0)return null;v.Sort();return v.Count%2==1?v[v.Count/2]:(v[v.Count/2-1]+v[v.Count/2])/2;}
  // Only what could be known at the time: a result counts after its own window has closed.
  public static Row Of(string group,IEnumerable<SocialStudy> studies,int minutes,DateTime now){
   string k=minutes.ToString(CultureInfo.InvariantCulture);var all=studies.ToList();var done=all.Where(s=>s.Study.Quality.ContainsKey(k)&&s.Started.AddMinutes(minutes)<=now).ToList();
   Func<Dictionary<string,double?>,double?> value=d=>{double? v;return d.TryGetValue(k,out v)?v:null;};var good=done.Where(s=>s.Study.Quality[k]=="Bruto amostral").ToList();
   var raw=good.Select(s=>value(s.Study.Raw)).Where(v=>v.HasValue).Select(v=>v.Value).ToList();var net=good.Select(s=>value(s.Study.Net)).Where(v=>v.HasValue).Select(v=>v.Value).ToList();
   return new Row{Group=group,Started=all.Count,Done=done.Count,Priced=raw.Count,Net=net.Count,MedianRaw=Median(raw),MeanNet=net.Count==0?(double?)null:net.Average(),Positive=net.Count==0?(double?)null:100.0*net.Count(v=>v>0)/net.Count,Verdict=net.Count<Enough?"Amostra insuficiente ("+net.Count+" de "+Enough+")":"Descritivo, não prova vantagem"};
  }
 }
}
