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
 public static partial class PublicApi {
  public static string Classify(string text){text=(text??"").ToLowerInvariant();if(Regex.IsMatch(text,@"\b(ai|agent|gpt|artificial)\b"))return "IA / tecnologia";if(Regex.IsMatch(text,"dog|cat|panda|frog|pepe|inu|shiba|monkey"))return "Animais / cultura";if(Regex.IsMatch(text,@"binance|\bcz\b|\bbnb\b"))return "Ecossistema BNB";if(Regex.IsMatch(text,"politic|trump|election|president"))return "Politica / noticias";if(Regex.IsMatch(text,"meme|community"))return "Comunidade / memes";return "Nao classificado";}
  static Token Parse(object p){return ParseRow(p,false);}
  // drained: also returns a pool with zero liquidity and no price. It opens an investigation and is never a quote.
  static Token ParseRow(object p,bool drained){var b=V(p,"baseToken");var address=S(b,"address");if(S(p,"chainId")!="bsc"||!IsAddress(address))return null;var px=N(p,"priceUsd");if(!(px>0)){if(!drained||N(V(p,"liquidity"),"usd")!=0)return null;px=null;}BnbSeen(p,px);var t=new Token{Address=address.ToLowerInvariant(),Pair=S(p,"pairAddress"),Symbol=S(b,"symbol"),Name=S(b,"name"),Dex=S(p,"dexId"),Price=px,MC=N(p,"marketCap"),Liquidity=N(V(p,"liquidity"),"usd"),Volume=N(V(p,"volume"),"m5"),Change=N(V(p,"priceChange"),"m5"),Buys=N(V(V(p,"txns"),"m5"),"buys"),Sells=N(V(V(p,"txns"),"m5"),"sells"),Source="DEX Screener (publico)",Seen=DateTime.UtcNow,Route=answerRoute,Asked=answerAsked,CacheAge=answerAge};if(t.Liquidity<0)t.Liquidity=null;var created=N(p,"pairCreatedAt");if(created.HasValue&&created.Value>0&&created.Value<253402300799000d)t.Age=Math.Max(0,(WorldClock.Now-new DateTime(1970,1,1).AddMilliseconds(created.Value)).TotalMinutes);t.Narrative=Classify(t.Name+" "+t.Symbol);ReadProfile(t,V(p,"info"));return t;}
  // Picture and links declared by the project itself in DEX Screener. Not verified by anyone.
  static void ReadProfile(Token t,object info){
   t.Image=S(info,"imageUrl");if(!TokenImages.Trusted(t.Image))t.Image=null;
   foreach(var site in A(V(info,"websites"))){t.Site=WebLink(S(site,"url"));if(t.Site!=null)break;}
   foreach(var x in A(V(info,"socials"))){string kind=S(x,"type"),url=WebLink(S(x,"url"));if(kind=="twitter")t.Twitter=t.Twitter??url;else if(kind=="telegram")t.Telegram=t.Telegram??url;}
  }
  public static string WebLink(string url){Uri u;return url!=null&&url.Length<300&&Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo==""?u.AbsoluteUri:null;}
  // One row per contract. The same pool twice in a cycle: the answer that arrived last stays, whatever its liquidity.
  static List<Token> Merge(IEnumerable<object> pairs){return Pick(pairs.Select(Parse));}
  internal static List<Token> Pick(IEnumerable<Token> rows){var by=new Dictionary<string,Token>();foreach(var t in rows){if(t==null)continue;Token old;if(by.TryGetValue(t.Address,out old)&&ObservationResearch.SamePair(old.Pair,old.Dex,t)){if(t.Seen>=old.Seen)by[t.Address]=t;continue;}if(old==null||PoolRank(t)>PoolRank(old)||(PoolRank(t)==PoolRank(old)&&(t.Liquidity??0)>(old.Liquidity??0)))by[t.Address]=t;}return by.Values.ToList();}
  // exits = how many of the first contracts are open positions. The parts of the request that have one go ahead of the others when the lanes are on.
  public static QuoteBatch FetchQuoteBatch(IEnumerable<string> watch,int exits=0){
   var batch=new QuoteBatch();var ids=watch.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   foreach(var ca in ids)batch.Requested.Add(ca);
   for(int i=0;i<ids.Length;i+=30){var chunk=ids.Skip(i).Take(30).ToArray();var expected=new HashSet<string>(chunk,StringComparer.OrdinalIgnoreCase);
    string url="https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",chunk);
    try{var raw=i<exits?As(LaneUse.Exit,()=>Get(url)):Get(url);if(!(raw is System.Collections.IList))throw new Exception("Resposta DEX inesperada");
     foreach(var p in A(raw)){var t=Parse(p);if(t!=null){if(expected.Contains(t.Address))batch.Rows.Add(t);continue;}t=ParseRow(p,true);if(t!=null&&expected.Contains(t.Address))batch.Empty.Add(t);}
    }catch(Exception e){foreach(var ca in chunk)batch.Failed.Add(ca);batch.Errors.Add(e.Message);}
   }
   var returned=new HashSet<string>(batch.Rows.Select(t=>t.Address),StringComparer.OrdinalIgnoreCase);
   foreach(var ca in ids.Where(ca=>!returned.Contains(ca)))DiagnosticsLog.Write("api_semantic","fonte,ca,par,motivo","DEX Screener",ca,"",batch.Failed.Contains(ca)?"Falha de lote":"CA sem pares de base validos");
   return batch;
  }
  public static Token ExactPool(string ca,string pair,string dex){var t=ExactRow(ca,pair,dex);return ObservationResearch.MarketQuote(t)?t:null;}
  // Same pair, but also returned when its liquidity is reported as zero. Null = no answer, which is not evidence of anything.
  public static Token ExactRow(string ca,string pair,string dex){
   if(!IsAddress(ca)||!IsAddress(pair)||string.IsNullOrEmpty(dex))return null;
   try{var rows=A(V(Get("https://api.dexscreener.com/latest/dex/pairs/bsc/"+pair),"pairs"));
    return rows.Select(x=>ParseRow(x,true)).Where(t=>t!=null&&string.Equals(ca,t.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(pair,dex,t)).OrderByDescending(t=>t.Seen).FirstOrDefault();
   }catch{return null;}
  }
  public static List<Token> RefreshPositions(IEnumerable<string> watch){
   var ids=watch.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();var pairs=new List<object>();for(int i=0;i<ids.Length;i+=30)pairs.AddRange(A(Get("https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",ids.Skip(i).Take(30)))));return Merge(pairs);
  }
  static int PoolRank(Token t){return PoolIdentity.Executable(t)?2:ObservationResearch.MarketQuote(t)?1:0;}
  static DateTime discoverySeen;static List<string> discoveryIds=new List<string>();
  public static List<Token> Scan(IEnumerable<string> watch){
   if(PlanOn)return PlannedScan(watch); // experimental, off by default, with its own cohort: src/182
   var tracked=watch.Where(IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   var pairs=new List<Token>();var descriptions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   if(DateTime.UtcNow-discoverySeen>TimeSpan.FromSeconds(90)){
    var ids=new List<string>();foreach(var endpoint in new[]{"new_pools","trending_pools"})try{
     foreach(var row in A(V(Get("https://api.geckoterminal.com/api/v2/networks/bsc/"+endpoint),"data")).OrderByDescending(x=>N(V(x,"attributes"),"reserve_in_usd")??0).Take(20)){
      var id=S(V(V(V(row,"relationships"),"base_token"),"data"),"id");if(id.StartsWith("bsc_")&&IsAddress(id.Substring(4)))ids.Add(id.Substring(4));}
    }catch{}
    if(ids.Count>0)discoveryIds=ids;discoverySeen=DateTime.UtcNow;
   }
   var candidates=new List<string>(discoveryIds);
   foreach(var endpoint in new[]{"token-profiles/latest/v1","token-boosts/latest/v1"})try{
    foreach(var x in A(Get("https://api.dexscreener.com/"+endpoint)).Where(x=>S(x,"chainId")=="bsc"&&IsAddress(S(x,"tokenAddress"))).Take(20)){candidates.Add(S(x,"tokenAddress"));if(endpoint=="token-profiles/latest/v1")descriptions[S(x,"tokenAddress")]=S(x,"description");}
   }catch{}
   try{pairs.AddRange(A(V(Get("https://api.dexscreener.com/latest/dex/search?q=BNB%20meme"),"pairs")).Select(Parse).ToArray());}catch{}
   var set=tracked.Concat(candidates.Distinct(StringComparer.OrdinalIgnoreCase).Take(90)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
   for(int i=0;i<set.Count;i+=30)try{var requested=new HashSet<string>(set.Skip(i).Take(30),StringComparer.OrdinalIgnoreCase);pairs.AddRange(A(Get("https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",requested))).Where(p=>requested.Contains(S(V(p,"baseToken"),"address"))).Select(Parse).ToArray());}catch{}
   var merged=Pick(pairs);var result=merged.Where(t=>tracked.Contains(t.Address,StringComparer.OrdinalIgnoreCase)).Concat(merged.Where(PoolIdentity.Executable).OrderByDescending(t=>t.Opportunity).Take(75)).Concat(merged.Where(t=>!PoolIdentity.Executable(t)).OrderByDescending(t=>PoolRank(t)).ThenByDescending(t=>t.Opportunity).Take(30)).GroupBy(t=>t.Address,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
   foreach(var t in result){string desc;if(descriptions.TryGetValue(t.Address,out desc)&&!string.IsNullOrWhiteSpace(desc)){t.Narrative=Classify(t.Name+" "+t.Symbol+" "+desc);t.NarrativeEvidence="Descricao publica do perfil (autodeclarada): "+desc.Substring(0,Math.Min(300,desc.Length));}else t.NarrativeEvidence="Classificacao pelo nome e ticker; nao verifica viralidade.";}
   if(result.Count==0)throw new Exception("Nenhum par BNB retornado pelas APIs. Verifique internet e limites do provedor.");return result;
  }
  public static Token Lookup(string address){if(!IsAddress(address)&&!Regex.IsMatch(address??"",@"^0x[0-9a-fA-F]{64}$"))throw new Exception("Use CA/endereco de pool de 40 hex ou ID de pool de 64 hex.");Token t=null;
   if(IsAddress(address)){var result=Merge(A(Get("https://api.dexscreener.com/token-pairs/v1/bsc/"+address)));t=result.FirstOrDefault(x=>x.Address.Equals(address,StringComparison.OrdinalIgnoreCase));if(t!=null)return t;}
   t=A(V(Get("https://api.dexscreener.com/latest/dex/pairs/bsc/"+address),"pairs")).Select(Parse).FirstOrDefault(x=>x!=null&&PoolIdentity.Research(x.Pair,x.Dex)&&address.Equals(x.Pair,StringComparison.OrdinalIgnoreCase));if(t==null)throw new Exception("Nenhum token/par BNB encontrado para este endereco.");return t;
  }
  public static SecondaryQuote GeckoQuote(Token t,bool priority=true){return ObservationResearch.MarketQuote(t)?GeckoPool(t.Address,t.Pair,priority):new SecondaryQuote{Issue="identidade insuficiente"};}
  public static SecondaryQuote GeckoPool(string ca,string pair,bool priority){var q=new SecondaryQuote();try{
   DateTime stamp;var d=V(GetStamped("https://api.geckoterminal.com/api/v2/networks/bsc/pools/"+pair,out stamp,priority),"data");var a=V(d,"attributes");var rel=V(d,"relationships");
   if(!string.Equals(S(d,"id"),"bsc_"+pair,StringComparison.OrdinalIgnoreCase)||!string.Equals(S(a,"address"),pair,StringComparison.OrdinalIgnoreCase))throw new Exception("par secundario nao confirmado");
   var baseId=S(V(V(rel,"base_token"),"data"),"id");var quoteId=S(V(V(rel,"quote_token"),"data"),"id");string id="bsc_"+ca;
   if(string.Equals(baseId,id,StringComparison.OrdinalIgnoreCase))q.Price=N(a,"base_token_price_usd");else if(string.Equals(quoteId,id,StringComparison.OrdinalIgnoreCase))q.Price=N(a,"quote_token_price_usd");else throw new Exception("CA secundario nao confirmado");
   q.Liquidity=N(a,"reserve_in_usd");q.Seen=stamp;
  }catch(Exception e){q.Issue=e.Message;}return q;}
  // Residual balance, in whole units, of the tokens a pool usually pays with: 0.0005 BNB or 0.50 dollar. Below it nothing worth recording
  // can be taken out. For any other token the value is unknown, so only an exact zero proves an empty pool.
  static double? ResidualUnits(string quote){switch(quote.ToLowerInvariant()){
   case "0xbb4cdb9cbd36b01bd1cbaebf2de08d9173bc095c":return .0005;
   case "0x55d398326f99059ff775485246999027b3197955":case "0x8ac76a51cc950d9822d68b83fe1ad97b32cd580d":case "0xe9e7cea3dedca5984780bafc599bd69add087d56":
   case "0xc5f0f7b66764f6ec8c8dff7ba683102295e16409":case "0x8d0d000ee44948fc98c9b98a4fa4921476f08b0d":return .5;}return null;}
  // What the exact pool holds of the token it pays with, read from BNB Chain by two operators.
  public static PoolProof PoolReserve(Token t){
   bool funded=false;var answers=new List<PoolProof>();var issues=new List<string>();
   foreach(var node in Nodes){var p=NodeReserve(t,node);funded|=p.Funded;if(p.Empty.HasValue)answers.Add(p);else issues.Add(new Uri(node).Host+": "+p.Issue);if(answers.Count==2)break;}
   if(answers.Count==0)return new PoolProof{Seen=DateTime.UtcNow,Issue=issues[0],Funded=funded};
   var first=answers.OrderBy(p=>p.Seen).First();
   if(answers.Any(p=>p.Empty!=first.Empty))return new PoolProof{Seen=first.Seen,Quote=first.Quote,Issue="nos da BNB Chain divergem"};
   if(first.Empty==true&&answers.Count<2)return new PoolProof{Seen=first.Seen,Quote=first.Quote,Reserve=first.Reserve,Issue="so um no da BNB Chain respondeu"};
   first.Residual=answers.Any(p=>p.Residual);return first;
  }
  static PoolProof NodeReserve(Token t,string node){
   var p=new PoolProof{Seen=DateTime.UtcNow};DateTime? original=null,received=null;double? late=null,took=null,old=null;
   try{
    if(!IsAddress(t.Pair))throw new Exception("pool sem contrato proprio");
    p.Block=BscBlock(node);var wait=Stopwatch.StartNew();var v=ReadBatch(new List<ReadRequest>{Req("eth_getCode",t.Pair,p.Block),Call(t.Pair,"0x0dfe1681",p.Block),Call(t.Pair,"0xd21220a7",p.Block),Req("eth_getBlockByNumber",p.Block,false)},node);
    received=DateTime.UtcNow;took=wait.Elapsed.TotalMilliseconds;late=WorldClock.Shift.TotalSeconds;var stamp=S(v[3],"timestamp");if(stamp==null||!Regex.IsMatch(stamp,@"^0x[0-9a-fA-F]{1,9}$"))throw new Exception("bloco sem hora");
    var mined=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToInt64(stamp.Substring(2),16));var shift=WorldClock.Shift;double age=(DateTime.UtcNow+shift-mined).TotalSeconds;original=mined;old=age;
    if(Math.Abs(age)>60)throw new Exception(age>0?"bloco com mais de 60s":"hora do bloco a frente do relogio do computador");if(age>0)p.Seen=mined-shift; // like every other time of the program, in the clock of the computer
    if(!MultiEvidence.CodeResult(v[0])||((string)v[0]).Length<=2)throw new Exception("contrato do pool ausente");
    string a=MultiEvidence.WordAddress(v[1]),b=MultiEvidence.WordAddress(v[2]);bool first=string.Equals(a,t.Address,StringComparison.OrdinalIgnoreCase),second=string.Equals(b,t.Address,StringComparison.OrdinalIgnoreCase);
    if(first==second||a==null||b==null)throw new Exception("tokens do pool nao conferem");p.Quote=first?b:a;
    var w=ReadBatch(new List<ReadRequest>{Call(p.Quote,"0x70a08231"+t.Pair.Substring(2).ToLowerInvariant().PadLeft(64,'0'),p.Block),Call(p.Quote,"0x313ce567",p.Block)},node);
    p.Reserve=MultiEvidence.UInt256(w[0]);p.Decimals=MultiEvidence.UInt256(w[1]);if(!p.Reserve.HasValue)throw new Exception("saldo ND");
    if(p.Reserve==0)p.Empty=true;
    else{var units=ResidualUnits(p.Quote);if(!units.HasValue){p.Funded=true;throw new Exception("pool ainda tem saldo em token sem referencia de valor");}
     if(!(p.Decimals<=36))throw new Exception("casas decimais ND");p.Empty=p.Residual=p.Reserve<=units.Value*Math.Pow(10,p.Decimals.Value);}
   }catch(Exception e){p.Issue=e.Message;}
   DiagnosticsLog.Write("pool_reserve","no,ca,par,bloco,bloco_utc,token_pago,casas,saldo_bruto,vazio,residual,motivo,bloco_original_utc,recebido_utc,recebido_ajustado_utc,ajuste_relogio_s,latencia_ms,idade_efetiva_s",new Uri(node).Host,t.Address,t.Pair,p.Block,p.Seen,p.Quote,p.Decimals,p.Reserve,p.Empty,p.Residual,p.Issue,original,received,received.HasValue?(DateTime?)received.Value.AddSeconds(late.Value):null,late,took,old);return p;
  }
 }
}
