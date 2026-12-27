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
 // Tokens that share a name are rivals for the same subject. Shadow only: no rule of the engine reads anything of this file.
 // Every contract is followed by its own address and pool. The name only says who is compared with whom, and never adds up results.
 // What the program knew about one contract and pool, taken from the quotes that the engine accepted, in order of arrival.
 public sealed class RivalPoint {public DateTime At;public double? MC,Liquidity;}
 public sealed class RivalTrack {
  public string Address,Pair,Dex,Symbol,Name,Creator;public DateTime? Created;public DateTime FirstSeen,LastQuote;public DateTime? CollapsedAt,LowAt;
  public double? Price,MC,Liquidity,FirstLiquidity,FirstMC,Volume,VolumeGrowth,Buys,Sells;public double PeakLiquidity;public bool Returned;
  public int? Holders,FirstHolders,Recipients,PeakBlock;public double? Top,Dev;public DateTime HoldersAt,FirstHoldersAt,SecurityAt,ChainAt;public bool Blocked;
  List<RivalPoint> points=new List<RivalPoint>();internal List<RivalPoint> Points {get{return points;}}
  List<string> terms;internal List<string> Terms {get{return terms??(terms=SocialText.TokenTerms(Symbol,Name));}}
  public string Key {get{return ObservationResearch.Key(Address,Pair,Dex);}}
  internal bool Collapsed {get{return CollapsedAt.HasValue;}}
  internal bool Fresh(DateTime now){return LastQuote!=DateTime.MinValue&&now-LastQuote<=RivalEngine.Recent&&LastQuote<=now;}
  public static RivalTrack Of(Token t){return new RivalTrack{Address=t.Address,Pair=t.Pair,Dex=t.Dex,FirstSeen=t.Seen};}
  // Liquidity below a tenth of its peak in two readings apart. It says what the source showed; it is not a proof on the chain.
  public void Read(Token t){
   Symbol=t.Symbol;Name=t.Name;terms=null;
   if(t.Seen>LastQuote&&t.Seen!=DateTime.MinValue&&!QuoteLedger.Refused(t)&&!t.Frozen){
    LastQuote=t.Seen;Price=t.Price;MC=t.MC;Volume=t.Volume;VolumeGrowth=t.VolumeGrowth;Buys=t.Buys;Sells=t.Sells;Blocked=t.Blocked;if(!Created.HasValue&&t.Age>=0)Created=t.Seen.AddMinutes(-t.Age.Value);
    if(!FirstMC.HasValue)FirstMC=t.MC;
    if(t.Liquidity>=0){Liquidity=t.Liquidity;if(!FirstLiquidity.HasValue)FirstLiquidity=t.Liquidity;PeakLiquidity=Math.Max(PeakLiquidity,t.Liquidity.Value);
     if(RivalEngine.Low(t.Liquidity.Value,PeakLiquidity)){if(!LowAt.HasValue)LowAt=t.Seen;else if(!Collapsed&&t.Seen-LowAt.Value>=RivalEngine.Apart)CollapsedAt=t.Seen;}
     else{LowAt=null;if(Collapsed&&t.Liquidity>=PeakLiquidity/2){CollapsedAt=null;Returned=true;}}}
    if(points.Count==0||t.Seen-points[points.Count-1].At>=TimeSpan.FromMinutes(5))points.Add(new RivalPoint{At=t.Seen,MC=t.MC,Liquidity=t.Liquidity});if(points.Count>14)points.RemoveAt(0);
   }
   if(PublicApi.IsAddress(t.Creator))Creator=t.Creator.ToLowerInvariant();
   if(t.SecuritySeen>SecurityAt){SecurityAt=t.SecuritySeen;Top=t.EffectiveTop;Dev=t.KnownDev;if(t.Holders.HasValue){Holders=t.Holders;HoldersAt=t.SecuritySeen;if(!FirstHolders.HasValue){FirstHolders=t.Holders;FirstHoldersAt=t.SecuritySeen;}}}
   if(t.ChainSeen>ChainAt){ChainAt=t.ChainSeen;Recipients=t.RecentRecipients;PeakBlock=t.PeakBlockRecipients;}
  }
  // The reading that was current so many minutes ago. Null when the program was not looking then.
  internal RivalPoint Before(DateTime now,double minutes){var want=now.AddMinutes(-minutes);return points.Where(p=>p.At<=want&&want-p.At<=TimeSpan.FromMinutes(10)).LastOrDefault();}
 }

 public sealed class RivalRow {
  public RivalTrack Track;public string Order,Role,Why;public bool? Cited;public double? Share,ShareBefore,Kept;public int Known;public List<string> Signs=new List<string>(),Coordination=new List<string>(),Missing=new List<string>();
  public bool Leader;public string State {get{return Track.Collapsed?"Liquidez caiu mais de 90%":Track.LowAt.HasValue?"Queda a confirmar":Track.Returned?"Voltou depois de cair":"";}}
 }
 public sealed class RivalGroup {
  public string Term,Name,Narrative;public DateTime Time;public List<RivalRow> Rows=new List<RivalRow>();
  public int Live {get{return Rows.Count(r=>!r.Track.Collapsed&&r.Track.Fresh(Time));}} public int Fallen {get{return Rows.Count(r=>r.Track.Collapsed);}}
 }
 // What the social radar knew at the same time. Null = the source was not delivering, so not being cited means nothing.
 public sealed class RivalTalk {
  public readonly HashSet<string> Cited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);public readonly Dictionary<string,string> Subject=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public static RivalTalk Of(SocialReport r){if(r==null||r.Gap)return null;var x=new RivalTalk();foreach(var n in r.Narratives)foreach(var l in n.Tokens){if(l.Cited)x.Cited.Add(l.Address);if(!x.Subject.ContainsKey(l.Address))x.Subject[l.Address]=n.Name+" ("+n.Stage+")";}return x;}
 }

 // The limits are a first guess, not fitted to any result. Any change needs a new Version, so that samples are never mixed.
 public static class RivalEngine {
  public const string Version="R1";public const string First="Primeiro conhecido",Later="Posterior",Copy="Imitação provável",Unclear="Ordem indefinida";
  public static readonly TimeSpan Recent=TimeSpan.FromMinutes(5),Apart=TimeSpan.FromSeconds(25),Margin=TimeSpan.FromMinutes(5),Memory=TimeSpan.FromHours(48);
  public const double MinPeak=1000;public const int Cap=6000,Evidence=10;
  public static bool Low(double liquidity,double peak){return peak>=MinPeak&&liquidity<peak*.1;}

  // Two contracts are compared only when a whole name or ticker is the same. No chain of likeness: A like B and B like C does not join A and C.
  public static List<RivalGroup> Groups(IEnumerable<RivalTrack> tracks,RivalTalk talk,DateTime now){
   var known=tracks.Where(t=>t.FirstSeen<=now&&now-t.LastQuote<=Memory).OrderBy(t=>t.Address,StringComparer.Ordinal).ThenBy(t=>t.Pair,StringComparer.Ordinal).ToList();
   var by=new Dictionary<string,List<RivalTrack>>(StringComparer.Ordinal);foreach(var t in known)foreach(var term in t.Terms){List<RivalTrack> l;if(!by.TryGetValue(term,out l))by[term]=l=new List<RivalTrack>();l.Add(t);}
   var makers=known.Where(t=>t.Creator!=null).GroupBy(t=>t.Creator).ToDictionary(g=>g.Key,g=>g.Select(t=>t.Address.ToLowerInvariant()).Distinct().Count());
   var done=new HashSet<string>(StringComparer.Ordinal);var list=new List<RivalGroup>();
   foreach(var g in by.OrderByDescending(g=>g.Value.Count).ThenBy(g=>g.Key,StringComparer.Ordinal)){
    if(g.Value.Select(t=>t.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count()<2||!done.Add(string.Join("|",g.Value.Select(t=>t.Key))))continue;list.Add(Describe(g.Key,g.Value,makers,talk,now));}
   return list.OrderByDescending(g=>g.Live>1).ThenByDescending(g=>g.Rows.Max(r=>r.Track.LastQuote)).ThenBy(g=>g.Term,StringComparer.Ordinal).ToList();
  }
  // Oldest, most liquid and newest first. The others go by address, which has nothing to do with their price. One pool for each contract.
  public static List<RivalRow> Choose(IEnumerable<RivalRow> ready,int most){
   var all=ready.GroupBy(r=>r.Track.Address,StringComparer.OrdinalIgnoreCase).Select(x=>x.OrderByDescending(r=>r.Track.Liquidity).First()).OrderBy(r=>r.Track.Address,StringComparer.OrdinalIgnoreCase).ToList();var pick=new List<RivalRow>();if(all.Count<2)return pick;
   var dated=all.Where(r=>r.Track.Created.HasValue).OrderBy(r=>r.Track.Created).ToList();foreach(var r in new[]{dated.FirstOrDefault(),all.OrderByDescending(r=>r.Track.Liquidity).First(),dated.LastOrDefault()}.Concat(all))if(r!=null&&pick.Count<most&&!pick.Contains(r))pick.Add(r);return pick;
  }
  static RivalGroup Describe(string term,List<RivalTrack> all,Dictionary<string,int> makers,RivalTalk talk,DateTime now){
   var g=new RivalGroup{Term=term,Time=now,Name=all.Select(t=>t.Symbol).FirstOrDefault(s=>SocialText.TokenTerms(s,null).Contains(term))??term};
   // One contract may have several pools. Its age is the one of its oldest pool; the order is between contracts.
   var born=all.GroupBy(t=>t.Address,StringComparer.OrdinalIgnoreCase).ToDictionary(x=>x.Key,x=>x.All(t=>t.Created.HasValue)?x.Min(t=>t.Created):null,StringComparer.OrdinalIgnoreCase);
   var dated=born.Where(b=>b.Value.HasValue).OrderBy(b=>b.Value.Value).ThenBy(b=>b.Key,StringComparer.Ordinal).ToList();int undated=born.Count-dated.Count;
   var live=all.Where(t=>t.Fresh(now)&&!t.Collapsed).ToList();double total=live.Sum(t=>t.MC??0);bool whole=live.Count>1&&live.All(t=>t.MC>0);
   var past=live.Select(t=>t.Before(now,30)).ToList();bool wasWhole=whole&&past.All(p=>p!=null&&p.MC>0);double before=wasWhole?past.Sum(p=>p.MC.Value):0;
   var top=live.Where(t=>t.Liquidity>0).OrderByDescending(t=>t.Liquidity).ThenBy(t=>t.Address,StringComparer.Ordinal).FirstOrDefault();
   if(talk!=null)g.Narrative=all.Select(t=>{string s;return talk.Subject.TryGetValue(t.Address,out s)?s:null;}).FirstOrDefault(s=>s!=null);
   foreach(var t in all){
    var r=new RivalRow{Track=t,Leader=t==top};var mine=born[t.Address];
    r.Order=!mine.HasValue?Unclear:mine.Value-dated[0].Value.Value>=Margin?Later:dated.Count(b=>b.Value.Value-dated[0].Value.Value<Margin)==1?First:Unclear;
    if(talk!=null)r.Cited=talk.Cited.Contains(t.Address);if(t.PeakLiquidity>0&&t.Liquidity.HasValue)r.Kept=100*t.Liquidity.Value/t.PeakLiquidity;
    if(whole&&t.Fresh(now)&&!t.Collapsed){r.Share=100*t.MC.Value/total;if(wasWhole)r.ShareBefore=100*t.Before(now,30).MC.Value/before;}
    // Signs that something came from the same hand. Alone, none of them proves it.
    int others=t.Creator==null?0:all.Where(x=>x.Creator==t.Creator).Select(x=>x.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count()-1;
    if(others>0)r.Coordination.Add("Mesmo criador de "+others+(others==1?" outro contrato":" outros contratos")+" deste nome");else if(t.Creator!=null&&makers[t.Creator]>1)r.Coordination.Add("Mesmo criador de contratos com outros nomes");
    int burst=mine.HasValue?dated.Count(b=>Math.Abs((b.Value.Value-mine.Value).TotalMinutes)<=7.5):0;if(burst>=3)r.Coordination.Add(burst+" contratos deste nome em 15 min");
    if(t.PeakBlock>=5)r.Coordination.Add(t.PeakBlock+" carteiras receberam no mesmo bloco");
    // Coming later is not copying. It needs another sign, from another kind of evidence.
    if(r.Order==Later){r.Signs.Add("Pool criado "+Fmt.Count(Math.Round((mine.Value-dated[0].Value.Value).TotalMinutes))+" min depois do primeiro conhecido");
     if(others>0)r.Signs.Add("Mesmo criador de outro contrato deste nome");if(r.Cited==false&&all.Any(x=>talk.Cited.Contains(x.Address)))r.Signs.Add("As fontes sociais citaram outro contrato");}
    r.Role=r.Order==Later&&r.Signs.Count>1?Copy:r.Order;
    r.Why=r.Role==First?"Tem o pool mais antigo entre os vistos pelo radar. Pode haver outro mais antigo que não foi visto."+(undated==0?"":" "+undated+(undated==1?" contrato do grupo não informa":" contratos do grupo não informam")+" a idade."):r.Role==Unclear?!mine.HasValue?"A idade deste pool não foi informada.":"Outro pool nasceu com menos de 5 min de diferença, e os dois são os mais antigos.":r.Role==Later?"Veio depois. Só isso não prova imitação.":"Mais de um indício: "+string.Join("; ",r.Signs)+".";
    Action<bool,string> need=(ok,name)=>{if(ok)r.Known++;else r.Missing.Add(name);};
    need(mine.HasValue,"idade do pool");need(t.Fresh(now),"cotação recente");need(t.Liquidity.HasValue,"liquidez");need(t.MC>0,"market cap");need(t.Volume.HasValue&&t.Buys.HasValue&&t.Sells.HasValue,"volume e negócios");
    need(t.Holders.HasValue,"holders");need(t.Top.HasValue,"concentração");need(t.Creator!=null,"criador");need(t.Recipients.HasValue,"transferências");need(talk!=null,"fontes sociais");g.Rows.Add(r);
   }
   g.Rows=g.Rows.OrderBy(r=>r.Track.Collapsed).ThenByDescending(r=>r.Track.Fresh(now)).ThenByDescending(r=>r.Track.Liquidity??0).ThenBy(r=>r.Track.Address,StringComparer.Ordinal).ToList();return g;
  }
 }

 // One contract inside a case. The facts are copied at the start and never change: they are what could be known then.
 public sealed class RivalEntry {
  public ShadowStudy Study;public string Role;public DateTime? Created;public bool Leader,Blocked;public bool? Cited;public double? MC,Liquidity,Top,Volume,Buys,Sells,Share;public int? Holders,Recipients;public int Known;public string Signs,Coordination;
  public Dictionary<string,string> Fate=new Dictionary<string,string>();public DateTime? LowAt,FallenAt;public DateTime Read;public double? LastLiquidity;
  public const string Alive="Com liquidez",Fallen="Queda de liquidez",Blind="Sem dados";public static readonly int[] Horizons={30,60,120};
  public static RivalEntry Of(RivalRow r,ShadowStudy s){var t=r.Track;return new RivalEntry{Study=s,Role=r.Role,Created=t.Created,Leader=r.Leader,Blocked=t.Blocked,Cited=r.Cited,MC=t.MC,Liquidity=s.EntryLiq,Top=t.Top,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells,Share=r.Share,Holders=t.Holders,Recipients=t.Recipients,Known=r.Known,Signs=string.Join("; ",r.Signs),Coordination=string.Join("; ",r.Coordination)};}
  // Only for a contract that was really asked. A null answer never closes a window as if it were a price.
  public void Take(Token quote,double? liquidity,DateTime seen,DateTime now){
   if(liquidity.HasValue&&seen>Read&&seen>=Study.Started){Read=seen;LastLiquidity=liquidity;
    if(liquidity<Liquidity*.1){if(!LowAt.HasValue)LowAt=seen;else if(!FallenAt.HasValue&&seen-LowAt.Value>=RivalEngine.Apart)FallenAt=seen;}else LowAt=FallenAt=null;}
   Study.Apply(quote,now);Close(now);
  }
  // At the end of each window: with liquidity, without it, or not known. Lack of an answer is never a fall.
  public void Close(DateTime now){
   foreach(int h in Horizons){string k=h.ToString(CultureInfo.InvariantCulture);if(Fate.ContainsKey(k))continue;var target=Study.Started.AddMinutes(h);if(now<=target)continue;
    // A fall seen only after the window, when the program was closed, says nothing about this horizon.
    if(FallenAt.HasValue&&FallenAt.Value<=target.AddMinutes(5))Fate[k]=Fallen;else if(Read>=target&&Read<=target.AddMinutes(5)&&!LowAt.HasValue)Fate[k]=Alive;else if(now>target.AddMinutes(5))Fate[k]=Blind;}
  }
  public bool Complete {get{return Study.Complete&&Fate.Count==Horizons.Length;}}
  // The end of the race at a horizon. A pool without liquidity is a full loss. An extreme rise that nothing confirmed is not a number to compare.
  public double? Result(string k){string f;if(!Fate.TryGetValue(k,out f)||f==Blind)return null;if(f==Fallen)return -100;string q;double? v;return Study.Quality.TryGetValue(k,out q)&&q=="Bruto amostral"&&Study.Raw.TryGetValue(k,out v)?v:null;}
 }
 public sealed class RivalCase {public string Id,Term,Version,Config;public DateTime Started;public int Members,Live,LeftOut;public List<RivalEntry> Entries=new List<RivalEntry>();public bool Complete {get{return Entries.All(e=>e.Complete);}}}
 public sealed class RivalSave {public List<RivalTrack> Tracks=new List<RivalTrack>();public List<RivalCase> Cases=new List<RivalCase>();}

 // Did what was visible at the start point to the contract that lasted? Each case counts once, inside itself: contracts of different cases are never compared.
 public static class RivalResults {
  public const int Enough=30;
  public sealed class Row {public string Evidence;public int Cases,Missing,Inconclusive,Raced;public double? Lasted,OthersLasted,Ahead,Chance;public string Verdict;}
  static readonly KeyValuePair<string,Func<RivalEntry,double?>>[] Signals={
   S("Pool mais antigo",e=>e.Created.HasValue?(double?)-(e.Created.Value-new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc)).TotalMinutes:null),S("Maior liquidez",e=>e.Liquidity),S("Maior market cap",e=>e.MC),S("Citado por fonte social",e=>e.Cited.HasValue?(double?)(e.Cited.Value?1:0):null),
   S("Mais holders",e=>e.Holders),S("Menor concentração",e=>-e.Top),S("Maior volume sobre liquidez",e=>e.Liquidity>0?e.Volume/e.Liquidity:null),S("Mais compras que vendas",e=>e.Buys+e.Sells>0?e.Buys/(e.Buys+e.Sells):null)};
  static KeyValuePair<string,Func<RivalEntry,double?>> S(string name,Func<RivalEntry,double?> f){return new KeyValuePair<string,Func<RivalEntry,double?>>(name,f);}
  public static List<Row> Of(IEnumerable<RivalCase> cases,int minutes,DateTime now){
   string k=minutes.ToString(CultureInfo.InvariantCulture);var done=cases.Where(c=>c.Version==RivalEngine.Version&&c.Entries.Count>1&&c.Started.AddMinutes(minutes)<=now&&c.Entries.All(e=>e.Fate.ContainsKey(k))).ToList();var list=new List<Row>();
   foreach(var s in Signals){
    var r=new Row{Evidence=s.Key};double kept=0,other=0,ahead=0,chance=0;
    foreach(var c in done){
     var v=c.Entries.Select(s.Value).ToList();if(v.Any(x=>!x.HasValue)){r.Missing++;continue;}double best=v.Max().Value;if(v.Count(x=>x==best)!=1){r.Missing++;continue;}
     var pick=c.Entries[v.IndexOf(best)];if(c.Entries.Any(e=>e.Fate[k]==RivalEntry.Blind)){r.Inconclusive++;continue;}
     var rest=c.Entries.Where(e=>e!=pick).ToList();r.Cases++;kept+=pick.Fate[k]==RivalEntry.Alive?1:0;other+=rest.Average(e=>e.Fate[k]==RivalEntry.Alive?1.0:0);
     // A tie of falls has no winner, and an unconfirmed extreme has no known place.
     var end=c.Entries.Select(e=>e.Result(k)).ToList();if(end.Any(x=>!x.HasValue)||end.All(x=>x==-100))continue;r.Raced++;double first=end.Max().Value;if(pick.Result(k)==first)ahead+=1.0/end.Count(x=>x==first);chance+=1.0/end.Count;
    }
    if(r.Cases>0){r.Lasted=100*kept/r.Cases;r.OthersLasted=100*other/r.Cases;}if(r.Raced>0){r.Ahead=100*ahead/r.Raced;r.Chance=100*chance/r.Raced;}
    r.Verdict=r.Cases<Enough?"Poucos casos ("+r.Cases+" de "+Enough+")":"Só descritivo";list.Add(r);
   }return list;
  }
 }
}
