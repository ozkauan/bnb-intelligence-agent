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
 // Social intelligence, observation only: no rule of the agent reads anything from the files 85 to 89.
 // One line of the journal. Received = when this program got it. Published = what the source says, never used to decide what was known.
 public sealed class SocialItem {
  public string Kind="post",Source,Id,Platform,Type,Handle,Name,Text,Quoted;
  public DateTime? Published;public DateTime Received;public bool Backlog,Online;
  public double? Followers,Likes,Reposts,Replies,Views;public bool? Verified;
  public string Key {get{return Source+"|"+Id;}}
 }
 // A post as known so far. Every field came from an item already received.
 public sealed class SocialPost {
  public string Key,Source,Platform,Type,Handle="",Name,Text="",Quoted="",Print="";
  public DateTime? Published;public DateTime Received;public DateTime? Deleted;public bool Backlog;public int Updates;
  public double? Followers,Likes,Reposts,Replies,Views;public bool? Verified;
  public Dictionary<string,TermKind> Terms=new Dictionary<string,TermKind>();public Dictionary<string,DateTime> Contracts=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  // A publication time in the future is wrong, so the time of arrival is used.
  public DateTime When {get{return Published.HasValue&&Published.Value<=Received?Published.Value:Received;}}
  public bool Amplifies {get{return Type=="RETWEET";}}
  public string Author {get{return Platform+"|"+Handle;}}
  public SocialPost Copy(){var p=(SocialPost)MemberwiseClone();p.Terms=new Dictionary<string,TermKind>(Terms);p.Contracts=new Dictionary<string,DateTime>(Contracts,StringComparer.OrdinalIgnoreCase);return p;}
 }
 public enum TermKind {Word,Phrase,Hashtag,Cashtag,Contract}

 // Text rules. Everything here is a heuristic over what was written; pictures and videos are not read.
 public static class SocialText {
  public const int MaxTerms=24;
  static readonly Regex ContractRule=new Regex(@"(?<![0-9a-zA-Z])0x[0-9a-fA-F]{40}(?![0-9a-zA-Z])",RegexOptions.Compiled);
  static readonly Regex Link=new Regex(@"https?://\S+",RegexOptions.Compiled|RegexOptions.IgnoreCase),Mention=new Regex(@"@\w+",RegexOptions.Compiled);
  static readonly Regex Cash=new Regex(@"(?<![\w$])\$(?=[\p{L}\p{N}_]*\p{L})([\p{L}\p{N}_]{1,20})",RegexOptions.Compiled),Hash=new Regex(@"(?<![\w#])#(?=[\p{L}\p{N}_]*\p{L})([\p{L}\p{N}_]{2,40})",RegexOptions.Compiled);
  static readonly Regex Quote=new Regex("[\u201c\u300c\u300a\u3010]([\u3400-\u9fff]{2,10})[\u201d\u300d\u300b\u3011]",RegexOptions.Compiled),Han=new Regex("[\u3400-\u9fff]+",RegexOptions.Compiled),Latin=new Regex(@"[\p{L}][\p{L}\p{N}]{3,23}",RegexOptions.Compiled);
  // Words that say nothing about a theme: common speech, and the vocabulary shared by the whole market.
  static readonly HashSet<string> Common=new HashSet<string>((
   "about above after again against also always another because been before being below between both cannot come could does doing down during each even ever every from further getting give goes going good great have having here hers himself however into itself just keep know last least less like little live long look made make many maybe more most much must myself need never next nothing only other ours over people really right same shall should since some still such take than thank thanks that their them then there these they thing things think this those through time today tomorrow tonight under until very want wants week well were what when where which while whom will with within without would year years yesterday your yours yourself first back best days check follow join link post soon show says said tell look looks everyone everything something someone please now new news video photo live breaking update official announcement welcome morning night happy love world "+
   "para pela pelo como mais muito muita quando onde porque isso essa esse esta este aquele aquela tudo todos toda cada entre sobre depois antes ainda agora hoje amanha ontem voce voces nossa nosso seus suas eles elas quem qual quais sem com mesmo mesma fazer feito esta estao temos temos vamos aqui assim entao tambem nunca sempre apenas outro outra novo nova dia dias anos pessoas noticia noticias "+
   "crypto cryptocurrency cripto criptomoeda criptomoedas bitcoin ethereum solana binance token tokens coin coins memecoin memecoins meme memes chain blockchain market markets mercado trading trader traders trade buy buying sell selling price preco pump dump moon mooning bullish bearish holder holders hold hodl wallet wallets airdrop gem gems alpha launch launched launching listed listing volume mcap marketcap liquidity contract contrato address degen community comunidade project projeto million billion dollar dollars usdt usdc https http").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries));
  static readonly HashSet<string> Generic=new HashSet<string>("btc eth bnb sol usdt usdc busd usd crypto bitcoin ethereum binance bsc bnbchain memecoin memecoins meme memes web3 defi nft altcoin altcoins token trading".Split(' '));

  public static string Plain(string s){return Names.Plain(s).ToLowerInvariant();}
  public static List<string> Contracts(string text){return ContractRule.Matches(text??"").Cast<Match>().Select(m=>m.Value.ToLowerInvariant()).Distinct().ToList();}
  public static bool HasHan(string s){return s!=null&&Han.IsMatch(s);}
  // Same text after removing what a copy usually changes: links, mentions, contracts, digits, punctuation and emoji.
  public static string Print(string text){
   var s=Mention.Replace(Link.Replace(ContractRule.Replace(text??""," ")," ")," ");var b=new StringBuilder();
   foreach(char c in Plain(s))if(char.IsLetter(c))b.Append(c);else if(b.Length>0&&b[b.Length-1]!=' ')b.Append(' ');return b.ToString().Trim();
  }
  public static Dictionary<string,TermKind> Terms(string text){
   var found=new Dictionary<string,TermKind>();if(string.IsNullOrEmpty(text))return found;string clean=ContractRule.Replace(Link.Replace(text," ")," ");
   Action<string,TermKind> add=(term,kind)=>{TermKind old;if(term.Length<2||found.Count>=MaxTerms&&!found.ContainsKey(term))return;if(!found.TryGetValue(term,out old)||kind>old)found[term]=kind;};
   foreach(var ca in Contracts(text))add(ca,TermKind.Contract);
   foreach(Match m in Cash.Matches(clean)){var t=Plain(m.Groups[1].Value);if(!Generic.Contains(t))add(t,TermKind.Cashtag);}
   foreach(Match m in Hash.Matches(clean)){var t=Plain(m.Groups[1].Value);if(!Generic.Contains(t))add(t,TermKind.Hashtag);}
   string rest=Mention.Replace(Cash.Replace(Hash.Replace(clean," ")," ")," ");
   foreach(Match m in Quote.Matches(rest))add(m.Groups[1].Value,TermKind.Phrase);
   foreach(Match m in Han.Matches(rest))if(m.Length>=2&&m.Length<=6)add(m.Value,TermKind.Phrase);
   foreach(Match m in Latin.Matches(Plain(rest)))if(!Common.Contains(m.Value)&&!Generic.Contains(m.Value)&&!HasHan(m.Value))add(m.Value,TermKind.Word);
   return found;
  }
  // Names of a token that can be compared with a term. Too short or too generic names would match by accident.
  public static List<string> TokenTerms(string symbol,string name){
   var list=new List<string>();foreach(var raw in new[]{symbol,name}){var t=Plain((raw??"").Trim().TrimStart('$','#')).Trim();if(t.Length==0||Generic.Contains(t)||Common.Contains(t))continue;if(HasHan(t)?t.Length>=2:t.Length>=3)if(!list.Contains(t))list.Add(t);}return list;
  }
 }

 // State of the posts, built only by applying items in the order they arrived. Applying the items received until T gives exactly what was known at T.
 public sealed class SocialMemory {
  public const int Cap=8000;public static readonly TimeSpan Keep=TimeSpan.FromHours(26);
  public readonly Dictionary<string,SocialPost> Posts=new Dictionary<string,SocialPost>(StringComparer.Ordinal);
  // Is the source delivering? One line per change. Between "off" and "on" a silence means nothing.
  public readonly List<SocialItem> Links=new List<SocialItem>();
  public int Received,Duplicates,Updates,Deletions,Orphans,Dropped;

  static string Better(string old,string value){return string.IsNullOrEmpty(value)?old:value;}
  static double? Better(double? old,double? value){return value??old;}
  // True when the item brought something new. Only those go to the journal.
  public bool Apply(SocialItem x){
   if(x==null||string.IsNullOrEmpty(x.Source))return false;
   if(x.Kind=="link"){var last=Links.LastOrDefault(l=>l.Source==x.Source);if(last==null?!x.Online:last.Online==x.Online)return false;Links.Add(x);if(Links.Count>2000)Links.RemoveRange(0,500);return true;}
   if(string.IsNullOrEmpty(x.Id))return false;Received++;SocialPost p;bool known=Posts.TryGetValue(x.Key,out p);
   if(x.Kind=="delete"){if(!known){Orphans++;return false;}if(p.Deleted.HasValue){Duplicates++;return false;}p.Deleted=x.Received;Deletions++;return true;}
   if(!known){
    if(string.IsNullOrEmpty(x.Handle))return false;
    p=Posts[x.Key]=new SocialPost{Key=x.Key,Source=x.Source,Platform=x.Platform,Type=x.Type,Handle=x.Handle,Received=x.Received,Published=x.Published,Backlog=x.Backlog};Fill(p,x);if(Posts.Count>Cap)Trim(x.Received);return true;
   }
   if(!Fill(p,x)){Duplicates++;return false;}p.Updates++;Updates++;return true;
  }
  // Never replaces a filled field with an empty one, as the documentation of the feed asks.
  static bool Fill(SocialPost p,SocialItem x){
   string text=Better(p.Text,Cut(x.Text)),quoted=Better(p.Quoted,Cut(x.Quoted)),name=Better(p.Name,x.Name),type=Better(p.Type,x.Type);bool words=text!=p.Text||quoted!=p.Quoted;
   bool changed=words||name!=p.Name||type!=p.Type||!p.Published.HasValue&&x.Published.HasValue||(x.Followers??p.Followers)!=p.Followers||(x.Likes??p.Likes)!=p.Likes||(x.Reposts??p.Reposts)!=p.Reposts||(x.Replies??p.Replies)!=p.Replies||(x.Views??p.Views)!=p.Views||(x.Verified??p.Verified)!=p.Verified;
   if(!changed)return false;p.Name=name;p.Type=type;p.Published=p.Published??x.Published;p.Followers=Better(p.Followers,x.Followers);p.Likes=Better(p.Likes,x.Likes);p.Reposts=Better(p.Reposts,x.Reposts);p.Replies=Better(p.Replies,x.Replies);p.Views=Better(p.Views,x.Views);p.Verified=x.Verified??p.Verified;
   if(words){p.Text=text;p.Quoted=quoted;p.Print=SocialText.Print(text);p.Terms=SocialText.Terms(text+"\n"+quoted);foreach(var ca in SocialText.Contracts(text+"\n"+quoted))if(!p.Contracts.ContainsKey(ca))p.Contracts[ca]=x.Received;}
   return true;
  }
  static string Cut(string s){return s!=null&&s.Length>4000?s.Substring(0,4000):s;}
  public void Trim(DateTime now){
   foreach(var k in Posts.Where(p=>now-p.Value.Received>Keep).Select(p=>p.Key).ToArray())Posts.Remove(k);
   if(Posts.Count>Cap){var old=Posts.Values.OrderBy(p=>p.Received).Take(Posts.Count-Cap+Cap/10).Select(p=>p.Key).ToArray();foreach(var k in old)Posts.Remove(k);Dropped+=old.Length;}
  }
  // Was some source of posts silent for a known reason inside the window? Before the first connection counts too.
  public bool Gap(DateTime from,DateTime to,string source){
   bool on=false;DateTime since=DateTime.MinValue;foreach(var l in Links.Where(l=>l.Source==source&&l.Received<=to)){if(l.Online){if(!on&&l.Received>from)return true;on=true;since=l.Received;}else{if(l.Received>from)return true;on=false;}}
   return !on||since>from;
  }
  // When the source began the delivery that is still going on. Null while it is off.
  public DateTime? Since(string source){var last=Links.LastOrDefault(l=>l.Source==source);return last!=null&&last.Online?(DateTime?)last.Received:null;}
  public SocialMemory Snapshot(){var m=new SocialMemory{Received=Received,Duplicates=Duplicates,Updates=Updates,Deletions=Deletions,Orphans=Orphans,Dropped=Dropped};foreach(var p in Posts)m.Posts[p.Key]=p.Value.Copy();m.Links.AddRange(Links);return m;}
  public static SocialMemory AsOf(IEnumerable<SocialItem> journal,DateTime when){var m=new SocialMemory();foreach(var x in journal)if(x.Received<=when)m.Apply(x);m.Trim(when);return m;}
 }

 // Append only, one file per day, on this computer. A damaged line is counted and skipped, never guessed.
 public sealed class SocialJournal {
  public static long Quota=209715200L; // 200 MB
  readonly string folder;readonly JavaScriptSerializer js=new JavaScriptSerializer{MaxJsonLength=16000000};long size=-1;
  public string Issue;public int Written,Lost,Damaged;
  public SocialJournal(string path){folder=path;}
  string Name(DateTime when){return Path.Combine(folder,"social-"+when.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".jsonl");}
  public bool Add(IList<SocialItem> items){
   if(items.Count==0)return true;
   try{
    Directory.CreateDirectory(folder);if(size<0)size=Directory.GetFiles(folder,"social-*.jsonl").Sum(f=>new FileInfo(f).Length);
    if(size>=Quota){Lost+=items.Count;Issue="Limite de 200 MB atingido. Novas publicações não estão sendo gravadas.";return false;}
    foreach(var day in items.GroupBy(x=>Name(x.Received))){
     var b=new StringBuilder();foreach(var x in day)b.Append(js.Serialize(x)).Append('\n');var bytes=new UTF8Encoding(false).GetBytes(b.ToString());
     using(var f=new FileStream(day.Key,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){
      // A line cut by a power failure must not swallow the next one.
      if(f.Length>0){f.Seek(-1,SeekOrigin.End);if(f.ReadByte()!='\n')f.WriteByte((byte)'\n');}
      f.Seek(0,SeekOrigin.End);f.Write(bytes,0,bytes.Length);}size+=bytes.Length;}
    Written+=items.Count;Issue=null;return true;
   }catch(Exception e){Lost+=items.Count;Issue="Registro social não gravado: "+e.GetType().Name;return false;}
  }
  public List<SocialItem> Read(DateTime from,DateTime to){
   var list=new List<SocialItem>();if(!Directory.Exists(folder))return list;
   for(var day=from.Date;day<=to.Date;day=day.AddDays(1)){string path=Name(day);if(!File.Exists(path))continue;
    foreach(var line in File.ReadLines(path)){if(line.Length==0)continue;try{var x=js.Deserialize<SocialItem>(line);if(x==null||string.IsNullOrEmpty(x.Source)||x.Received==DateTime.MinValue)throw new FormatException();x.Received=x.Received.ToUniversalTime();if(x.Published.HasValue)x.Published=x.Published.Value.ToUniversalTime();if(x.Received>=from&&x.Received<=to)list.Add(x);}catch(Exception){Damaged++;}}}
   return list;
  }
 }
}
