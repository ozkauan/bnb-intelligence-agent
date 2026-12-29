using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // One market chosen to be read. What came from the program is a copy of what it already knew at At.
 public sealed class ChainCandidate {
  public AssetKey Asset;public string Symbol="",Creator="",Why="";public DateTime At,NotBefore;public double? PoolMinutes;public StudyPriority Priority=StudyPriority.Background;public string[] Holders=new string[0];public DateTime? EntryAt;public int Faults;public ChainDossier Progress;
 }
 public enum DossierState {Done,Partial,OutOfReach,Retry,Failed}
 public sealed class ChainDossier {
  public ChainCandidate Of;public ChainFacts Facts=new ChainFacts();public ChainReport Report;public DossierState State;public string Why="",CreatorSource,FundingWhy="a origem do BNB não foi consultada";
  public DateTime Began,At;public DateTime? HeadAt;public int Requests,Questions,Follows,Step;public DateTime NextFollow;public List<string> Watch=new List<string>();public ChainShares Listed; // Listed = concentration of the holders that the API gave, read on the chain
  public bool Quiet; // the last stop was only a lack of room, not a fault
  internal Dictionary<string,ChainCollector.Scan> Scans=new Dictionary<string,ChainCollector.Scan>();
 }

 // Reads what one dossier needs, only through the spare access, in steps that can stop and go on later: the free nodes give 15 to 35 questions a minute to all the
 // studies together, and one token needs from 40 to 110. What was read is kept, so a wait never asks the same thing twice.
 public static class ChainCollector {
  public const string Study="carteiras",Transfer="0xddf252ad1be2c89b69c2b068fc378daa952ba7f163c4a11628f55a4df523b3ef";
  // TokenCreate(address creator,address token,uint256 requestId,string,string,uint256,uint256,uint256): nothing indexed. The signature is public, not published by Four.meme.
  public const string FourCreate="0x396d5e902b675b032348d3d2e9517ee8f0c4a926603fbc075d3d282ff00cad20";
  // TokenCreated of OpenFourCore, integration guide 10.1: creator, token are the topics 2 and 3; the vault is the sixth value after the indexed ones.
  public const string OpenCreate="0x7dae4dcd1b20eb0445e7cc1d02b3e2e7f32fa63081a0e764732c269f2b8f228f";
  // Swap events of the pools V2, V3 and PancakeSwap V3. Only the transaction matters here: front A reads what each one says.
  public static readonly string[] Trades={"0xd78ad95fa46c994b6551d0da85fc275fe613ce37657fb8d5e3d130840159d822","0xc42079f94a6350d7e6235f29174924f928cc2ac818eb64fed8004e115fbcca67","0x19b47279256b2a23a1665c810c8d55a1758940ee09377d4f8d26497a3577dc83"};
  // Reach: free nodes without a key keep about 9,500 blocks of events, 70 minutes. EarlyBlocks: 60 s.
  public const long Reach=9000,EarlyBlocks=134;public const int MaxPages=12,MaxRows=12000,MaxTx=20,MaxHeldTx=60,MaxWatch=60,MaxFunded=12,Batch=8,Minutes=15; // Batch: a background request of ten questions or more never finds room in the access, because the newest block takes one
  public const double MinFunding=.001; // BNB. Less than this is the dust that anyone sends to anyone

  sealed class Stop:Exception {public readonly DossierState State;public readonly bool Quiet;public Stop(DossierState s,string why,bool quiet=false):base(why){State=s;Quiet=quiet;}}
  static bool Again(AskIssue i){return i==AskIssue.Off||i==AskIssue.Busy||i==AskIssue.Limited||i==AskIssue.NotYet||i==AskIssue.Transient;}
  static void Wait(ChainResult r,string what){if(Again(r.Issue))throw new Stop(DossierState.Retry,what+": "+(r.Why??r.Issue.ToString()),r.Issue==AskIssue.Busy);}
  static void Must(ChainResult r,string what){Wait(r,what);if(!r.Ok)throw new Stop(DossierState.Failed,what+": "+(r.Why??r.Issue.ToString()));}
  // One reading of events that may take several pages and several visits.
  internal sealed class Scan {public long From,Next,To;public int Pages;public bool Refused;public string Why;public List<ChainLog> Rows=new List<ChainLog>();public List<object> Got=new List<object>();public ChainAsk[] Asks;public bool Done{get{return Next>To;}}}

  sealed class Session {
   public ISpareChain Chain;public ChainDossier D;public StudyPriority Priority;
   public ChainAnswer Read(params ChainAsk[] asks){D.Requests++;D.Questions+=asks.Length;var a=Chain.Read(new ChainRequest{Study=Study,Priority=Priority,Asks=asks})??new ChainAnswer{Issue=AskIssue.Transient,Why="sem resposta"};if(a.Ok&&(a.Values==null||a.Values.Length!=asks.Length)){a.Issue=AskIssue.Transient;a.Why="resposta incompleta";}return a;}
   // Follows the pages until the end or the limits, from where the last visit stopped. The answer says how far it really went.
   public Scan Events(string name,string address,long from,long to,params object[] topics){
    Scan x;if(!D.Scans.TryGetValue(name,out x))D.Scans[name]=x=new Scan{From=from,Next=from,To=to};
    while(!x.Done&&!x.Refused&&x.Pages<MaxPages&&x.Rows.Count<MaxRows){D.Requests++;D.Questions+=2;var p=Chain.Logs(new LogRequest{Study=Study,Priority=Priority,Address=address,From=x.Next,To=x.To,Topics=topics})??new ChainLogs{Issue=AskIssue.Transient,Why="sem resposta"};Wait(p,name);if(!p.Ok){x.Refused=true;x.Why=name+": "+p.Why;break;}if(p.To<x.Next)throw new Stop(DossierState.Retry,name+": leitura sem avanço");x.Pages++;x.Rows.AddRange(p.Rows);x.Next=p.To+1;}
    return x;
   }
   // Questions that do not need to be about the same block, in small parts. An unanswered one is null.
   public Scan Many(string name,Func<ChainAsk[]> asks){
    Scan x;if(!D.Scans.TryGetValue(name,out x))D.Scans[name]=x=new Scan{Asks=asks()};while(x.Got.Count<x.Asks.Length){var part=x.Asks.Skip(x.Got.Count).Take(Batch).ToArray();var a=Read(part);Wait(a,name);x.Got.AddRange(a.Ok?a.Values:new object[part.Length]);}return x;
   }
  }
  static ChainAsk Balance(string token,string who){return ChainAsk.Call(token,"0x70a08231"+ChainPlaces.Topic(who).Substring(2));}
  static ChainAsk Count(string who){return new ChainAsk{Method="eth_getTransactionCount",Args=new object[]{who}};}
  internal static ChainMove Move(ChainLog l,Dictionary<string,string> names){
   if(l==null||l.Topics==null||l.Topics.Length!=3||!string.Equals(l.Topics[0],Transfer,StringComparison.OrdinalIgnoreCase))return null;string a=ChainPlaces.FromTopic(l.Topics[1]),b=ChainPlaces.FromTopic(l.Topics[2]);double? v=MultiEvidence.UInt256(l.Data);if(!PublicApi.IsAddress(a)||!PublicApi.IsAddress(b)||!v.HasValue)return null;
   Func<string,string> one=s=>{string x;if(!names.TryGetValue(s,out x))names[s]=x=s;return x;};return new ChainMove{Tx=one((l.Tx??"").ToLowerInvariant()),From=one(a),To=one(b),Block=l.Block,Index=l.Index,Amount=v.Value};
  }
  static List<ChainMove> Moves(IEnumerable<ChainLog> rows){var names=new Dictionary<string,string>(StringComparer.Ordinal);return rows.Select(l=>Move(l,names)).Where(m=>m!=null&&m.Tx!="").ToList();}
  static object Field(object o,string k){var d=o as Dictionary<string,object>;object v;return d!=null&&d.TryGetValue(k,out v)?v:null;}
  internal static ChainSigner Signer(string tx,object o){var from=Field(o,"from") as string;if(!PublicApi.IsAddress(from))return null;var paid=ChainPlaces.Quantity(Field(o,"value"));return new ChainSigner{Tx=tx,From=from.ToLowerInvariant(),Nonce=ChainPlaces.Whole(Field(o,"nonce")),Paid=paid.HasValue?paid/1e18:null};}

  static readonly Action<Session,ChainCandidate>[] Steps={Head,Start,Creator,History,Signers,Holding,Nature,Funding};
  // Retry = it stopped in the middle and goes on from there when it is called again. After Minutes it concludes with what it has.
  public static ChainDossier Collect(ISpareChain chain,ChainCandidate c,DateTime now){
   var d=c.Progress;if(d==null){c.Progress=d=new ChainDossier{Of=c,Began=now};d.Facts.Token=c.Asset.Address;d.Facts.Pair=PublicApi.IsAddress(c.Asset.Pair)?c.Asset.Pair:"";d.Facts.Creator=PublicApi.IsAddress(c.Creator)?c.Creator.ToLowerInvariant():"";d.CreatorSource=d.Facts.Creator==""?null:"GoPlus";}
   if(now<d.Began)d.Began=now;d.At=now;var f=d.Facts;var s=new Session{Chain=chain,D=d,Priority=c.Priority};bool late=now-d.Began>=TimeSpan.FromMinutes(Minutes);
   try{if(!late)for(;d.Step<Steps.Length;d.Step++)Steps[d.Step](s,c);}catch(Stop e){d.State=e.State;d.Why=e.Message;d.Quiet=e.Quiet;if(e.State==DossierState.Retry||f.Moves.Count==0)return d;late=true;}
   d.Scans.Clear();c.Progress=null;if(late&&f.Moves.Count==0){d.State=DossierState.Failed;d.Why="tempo esgotado. "+d.Why;return d;}
   d.Report=ChainAnalysis.Build(f);if(!late&&f.Start==ChainStart.Unknown){d.State=DossierState.OutOfReach;d.Why="criado há mais tempo do que o nó gratuito guarda eventos, cerca de 70 minutos";}else{d.State=f.Whole&&!late?DossierState.Done:DossierState.Partial;if(!late)d.Why="";}
   if(f.Start!=ChainStart.Unknown){var r=d.Report;var watch=new[]{f.Creator}.Concat(r.Insiders.Select(x=>x.Address)).Concat(r.Groups.SelectMany(g=>g.Members)).Concat(r.Wallets.Where(w=>w.EarlyBought>0).OrderByDescending(w=>w.Sniper).ThenByDescending(w=>w.EarlyBought).Select(w=>w.Address));d.Watch=watch.Where(a=>PublicApi.IsAddress(a)&&ChainPlaces.People(ChainPlaces.Of(a,f))).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxWatch).ToList();}
   return d;
  }

  static void Head(Session s,ChainCandidate c){
   var f=s.D.Facts;var ask=new List<ChainAsk>{ChainAsk.Call(f.Token,"0x18160ddd")};if(f.Pair!="")ask.Add(Balance(f.Token,f.Pair));var head=s.Read(ask.ToArray());Must(head,"bloco atual");if(!head.Block.HasValue)throw new Stop(DossierState.Retry,"bloco atual desconhecido");
   f.Head=head.Block.Value;s.D.HeadAt=head.Stamp==null?null:head.Stamp.BlockAt;f.Supply=MultiEvidence.UInt256(head.Values[0]);if(!(f.Supply>0))f.Supply=null;if(ask.Count>1)f.InPool=MultiEvidence.UInt256(head.Values[1]);
  }
  // Was the token created inside the blocks that the node still has? If not, was at least the pool opened in them?
  static void Start(Session s,ChainCandidate c){
   var f=s.D.Facts;Scan mint=null;
   // A node may keep less than expected. A refusal of an old range is not an empty range, so the question is repeated nearer.
   foreach(var back in new[]{Reach,Reach/2,Reach/6}){mint=s.Events("criação do token "+back,f.Token,Math.Max(1,f.Head-back),f.Head,Transfer,ChainPlaces.Topic(ChainPlaces.Zero));if(!mint.Refused)break;}
   if(!mint.Done)throw new Stop(DossierState.Failed,mint.Why??"criação do token: eventos demais para uma leitura");var made=Moves(mint.Rows);
   // Only a creation puts almost all of the supply in circulation. A token that mints little by little may have been created long before.
   if(made.Count>0&&f.Supply>0&&made.Sum(m=>m.Amount)>=.99*f.Supply){f.Start=ChainStart.Launch;f.From=made.Min(m=>m.Block);return;}
   double born=c.PoolMinutes.HasValue?(c.PoolMinutes.Value*60+Math.Max(0,(s.D.Began-c.At).TotalSeconds))/ChainAnalysis.BlockSeconds:double.PositiveInfinity;
   if(f.Pair==""||born>f.Head-mint.From-400)return;
   long guess=(long)(f.Head-born);var first=s.Events("abertura do pool",f.Token,mint.From,Math.Min(f.Head,guess+400),Transfer,null,ChainPlaces.Topic(f.Pair));
   // The first deposit must agree with the age that the market source gave: two sources that do not depend on each other.
   var rows=Moves(first.Rows);if(rows.Count==0)return;long at=rows.Min(m=>m.Block);if(Math.Abs(at-guess)<=400&&at>mint.From+200){f.Start=ChainStart.PoolOpening;f.From=at;}
  }
  static void Creator(Session s,ChainCandidate c){
   var f=s.D.Facts;if(f.Start!=ChainStart.Launch)return;var first=s.D.Scans.Values.Where(x=>!x.Refused&&x.Asks==null).SelectMany(x=>Moves(x.Rows)).OrderBy(m=>m.Block).ThenBy(m=>m.Index).First();
   var by=Signer(first.Tx,s.Many("assinatura da criação",()=>new[]{ChainAsk.Transaction(first.Tx)}).Got[0]);if(by!=null){f.Signers[first.Tx]=by;f.Creator=by.From;s.D.CreatorSource="assinatura da criação";}
   // A creation by OpenFour says its creator, which may use another wallet to sign, and the vault that holds the tokens of the curve.
   if(MultiEvidence.AddressEquals(first.To,ChainPlaces.FourManager))return;var open=s.Events("plataforma de criação",ChainPlaces.OpenFour,f.From,Math.Min(f.Head,f.From+2),OpenCreate,null,null,ChainPlaces.Topic(f.Token));
   var e=open.Rows.Select(Created).FirstOrDefault(x=>x!=null);if(e!=null){f.Creator=e.Creator;s.D.CreatorSource="evento de criação do OpenFour";if(PublicApi.IsAddress(e.Vault))f.Venues.Add(e.Vault);}
  }
  static void History(Session s,ChainCandidate c){
   var f=s.D.Facts;if(f.Start==ChainStart.Unknown)return;var all=s.Events("transferências",f.Token,f.From,f.Head,Transfer);if(all.Refused&&all.Rows.Count==0)throw new Stop(DossierState.Failed,all.Why);f.Moves=Moves(all.Rows);f.To=all.Next-1;f.Whole=f.To>=Math.Min(f.Head,f.From+EarlyBlocks)&&f.Moves.Count==all.Rows.Count;
   if(f.Pair==""||f.To<f.From)return;var swaps=s.Events("trocas do pool",f.Pair,f.From,f.To,new object[]{Trades});if(swaps.Done){f.SwapsRead=true;foreach(var x in swaps.Rows)f.Swaps.Add(x.Tx??"");}
  }
  // Who signed the first purchases, how much BNB each one took and how old the wallet was at that moment.
  static void Signers(Session s,ChainCandidate c){
   var f=s.D.Facts;if(f.Start==ChainStart.Unknown)return;var got=s.Many("assinantes",()=>{var r=ChainAnalysis.Build(f);if(!r.StartBlock.HasValue)return new ChainAsk[0];long end=r.StartBlock.Value+EarlyBlocks;var buyers=new HashSet<string>(r.Wallets.Where(w=>w.EarlyBought>0).Select(w=>w.Address),StringComparer.OrdinalIgnoreCase);
    // The transactions that delivered to several wallets first, then the oldest ones.
    return f.Moves.Where(m=>m.Block<=end&&buyers.Contains(m.To)).GroupBy(m=>m.Tx,StringComparer.OrdinalIgnoreCase).OrderByDescending(g=>g.Select(m=>m.To).Distinct().Count()>1).ThenBy(g=>g.Min(m=>m.Block)).ThenBy(g=>g.Min(m=>m.Index)).Select(g=>g.Key).Take(c.Priority==StudyPriority.Position?MaxHeldTx:MaxTx).Select(ChainAsk.Transaction).ToArray();});
   for(int i=0;i<got.Asks.Length;i++){string tx=(string)got.Asks[i].Args[0];var x=Signer(tx,got.Got[i]);if(x!=null)f.Signers[tx]=x;}
  }
  // The largest holders in the newest block: balance and nature. With every transfer known, the balances only confirm the ledger, which is then taken to that block.
  static void Holding(Session s,ChainCandidate c){
   var d=s.D;var f=d.Facts;var listed=Holders(c.Holders);var draft=ChainAnalysis.Build(f);var ledger=draft.Ledger;Func<string,bool> person=a=>PublicApi.IsAddress(a)&&ChainPlaces.People(ChainPlaces.Of(a,f));
   if(!d.Scans.ContainsKey("saldos")){
    var top=(ledger!=null?ledger.OrderByDescending(x=>x.Value).Select(x=>x.Key):listed.Select(h=>h.Address).Concat(draft.Wallets.Where(w=>w.EarlyBought>0).OrderByDescending(w=>w.EarlyBought).Select(w=>w.Address))).Where(person).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();var who=top.Take(Batch).ToArray();if(who.Length==0)return;
    Kinds(s,"natureza dos maiores",top.Take(ledger!=null?12:Batch),false);var r=s.Read(who.Select(a=>Balance(f.Token,a)).ToArray());Wait(r,"saldos");if(r.Ok&&r.Block.HasValue){f.BalancesAt=r.Block.Value;for(int i=0;i<who.Length;i++){var v=MultiEvidence.UInt256(r.Values[i]);if(v.HasValue)f.Balances[who[i]]=v.Value;}}d.Scans["saldos"]=new Scan{Got={r.Stamp==null?null:r.Stamp.BlockAt}};
   }
   if(f.BalancesAt<f.Head)return;var when=(DateTime?)d.Scans["saldos"].Got[0];
   if(ledger==null){f.Head=f.BalancesAt;d.HeadAt=when;if(f.Supply>0)d.Listed=ChainAnalysis.Shares(f,listed.Where(h=>!person(h.Address)||f.Balances.ContainsKey(h.Address)).Select(h=>new HolderShare{Address=h.Address,Pct=MultiEvidence.AddressEquals(h.Address,f.Pair)&&f.InPool.HasValue?100*f.InPool.Value/f.Supply.Value:f.Balances.ContainsKey(h.Address)?100*f.Balances[h.Address]/f.Supply.Value:h.Pct}).ToArray(),new ChainGroup[0],false);return;}
   if(f.To<f.Head){f.Balances.Clear();return;}var more=s.Events("transferências finais",f.Token,f.To+1,f.BalancesAt,Transfer);if(!more.Done){f.Balances.Clear();return;}
   f.Later=Moves(more.Rows);f.LaterAll=true;f.Head=f.BalancesAt;d.HeadAt=when;var end=ChainAnalysis.Build(f).Ledger;f.BadLedger=f.Balances.Count>0&&f.Balances.Count(x=>{double v;end.TryGetValue(x.Key,out v);return Math.Abs(x.Value-v)<=.05*Math.Max(x.Value,v);})<.7*f.Balances.Count;
  }
  // Only the addresses that a link depends on: a service in the middle would make a group of strangers.
  static void Nature(Session s,ChainCandidate c){
   var f=s.D.Facts;var r=ChainAnalysis.Build(f);var who=new[]{f.Creator}.Concat(r.Groups.SelectMany(g=>g.Links).GroupBy(l=>l.A,StringComparer.OrdinalIgnoreCase).OrderByDescending(g=>g.Count()).Select(g=>g.Key)).Concat(r.Insiders.Select(x=>x.Address)).Concat(r.Groups.SelectMany(g=>g.Members));Kinds(s,"natureza das carteiras",who.Where(a=>!f.Nonces.ContainsKey(a)&&PublicApi.IsAddress(a)&&ChainPlaces.People(ChainPlaces.Of(a,f))).Take(Batch),true);
  }
  // Is it a contract? With sent, also how many transactions it already sent.
  static void Kinds(Session s,string name,IEnumerable<string> from,bool sent){
   var f=s.D.Facts;var got=s.Many(name,()=>from.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(a=>sent?new[]{ChainAsk.Code(a),Count(a)}:new[]{ChainAsk.Code(a)}).ToArray());
   for(int i=0;i<got.Asks.Length;i++){var a=(string)got.Asks[i].Args[0];if(got.Asks[i].Method=="eth_getCode"){var code=ChainPlaces.IsContract(got.Got[i]);if(code.HasValue)f.Code[a]=code.Value;}else{var n=ChainPlaces.Whole(got.Got[i]);if(n.HasValue)f.Nonces[a]=n.Value;}}
  }
  // Without a key the access answers Unsupported and asks nothing. The rest is ready for the day in which there is one.
  static void Funding(Session s,ChainCandidate c){
   var d=s.D;var f=d.Facts;if(f.Start==ChainStart.Unknown)return;
   if(!d.Scans.ContainsKey("origem lida")){
    var draft=ChainAnalysis.Build(f);var who=new[]{f.Creator}.Concat(draft.Wallets.Where(w=>w.EarlyBought>0).OrderByDescending(w=>w.EarlyBought).Select(w=>w.Address)).Where(PublicApi.IsAddress).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxFunded).ToArray();int answered=0;long to=draft.StartBlock??f.From,from=Math.Max(1,to-99000);f.Funding.Clear();
    foreach(var a in who){
     var r=s.Read(new ChainAsk{Method="nr_getAssetTransfers",Args=new object[]{new Dictionary<string,object>{{"category",new[]{"external","internal"}},{"toAddress",a},{"order","desc"},{"excludeZeroValue",true},{"maxCount","0x14"},{"fromBlock","0x"+from.ToString("x")},{"toBlock","0x"+to.ToString("x")}}}});
     if(!r.Ok){d.FundingWhy=r.Issue==AskIssue.Unsupported?"exige chave gratuita da NodeReal, ainda não configurada":"origem do BNB: "+r.Why;break;}
     var rows=Field(r.Values[0],"transfers") as System.Collections.IEnumerable;if(rows==null||rows is string)continue;answered++;
     foreach(var x in rows){var by=Field(x,"from") as string;var v=ChainPlaces.Quantity(Field(x,"value"));var at=ChainPlaces.Whole(Field(x,"blockNum"));if(!PublicApi.IsAddress(by)||!(v/1e18>=MinFunding)||!at.HasValue||at>to||MultiEvidence.AddressEquals(by,a))continue;f.Funding.Add(new ChainFunding{Wallet=a,Funder=by.ToLowerInvariant(),Tx=Convert.ToString(Field(x,"hash"),CultureInfo.InvariantCulture)??"",Block=at.Value,Amount=v/1e18});}
    }
    f.FundingRead=answered==who.Length&&answered>0;if(f.FundingRead)d.FundingWhy=null;else if(answered>0)d.FundingWhy="origem lida em "+answered+" de "+who.Length+" carteiras. "+d.FundingWhy;d.Scans["origem lida"]=new Scan();
   }
   if(f.Funding.Count>0)Kinds(s,"natureza dos financiadores",f.Funding.GroupBy(x=>x.Funder,StringComparer.OrdinalIgnoreCase).OrderByDescending(g=>g.Count()).Select(g=>g.Key).Where(a=>ChainPlaces.People(ChainPlaces.Of(a,f))).Take(Batch),true);
  }

  // The same wallets, some minutes later: only what entered and left them, about eight questions.
  public static bool Follow(ISpareChain chain,ChainDossier d,StudyPriority priority,DateTime now){
   var f=d.Facts;if(d.Watch.Count==0)return false;var s=new Session{Chain=chain,D=d,Priority=priority};var who=d.Watch.Select(ChainPlaces.Topic).ToArray();
   try{
    long to;if(!d.Scans.ContainsKey("alvo")){var h=s.Read(f.Pair!=""?Balance(f.Token,f.Pair):ChainAsk.Call(f.Token,"0x18160ddd"));if(!h.Ok||!h.Block.HasValue||h.Block<=f.Head)return false;d.Scans["alvo"]=new Scan{To=h.Block.Value,Why=h.Values[0] as string,Got={h.Stamp==null?null:h.Stamp.BlockAt}};}var goal=d.Scans["alvo"];to=goal.To;
    long since=f.Watched==null&&!f.LaterAll?Math.Min(f.To,f.Head):f.Head;var rows=new List<ChainLog>();foreach(var topics in new[]{new object[]{Transfer,who},new object[]{Transfer,null,who}}){var x=s.Events("acompanhamento "+topics.Length,f.Token,since+1,to,topics);if(!x.Done){d.Why=x.Why??"movimento demais para acompanhar";d.Scans.Clear();return false;}rows.AddRange(x.Rows);}
    if(f.Watched==null)f.Watched=new HashSet<string>(d.Watch,StringComparer.OrdinalIgnoreCase);f.Later.AddRange(Moves(rows));f.Head=to;f.InPool=f.Pair==""?null:MultiEvidence.UInt256(goal.Why);d.HeadAt=(DateTime?)goal.Got[0];d.Scans.Clear();d.At=now;d.Report=ChainAnalysis.Build(f);d.Follows++;return true;
   }catch(Stop e){d.Quiet=e.Quiet;return false;}
  }
  // Rows of the API: "address   12.34%".
  internal static HolderShare[] Holders(IEnumerable<string> rows){var list=new List<HolderShare>();foreach(var r in rows??new string[0]){var x=(r??"").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);double v;if(x.Length==2&&PublicApi.IsAddress(x[0])&&double.TryParse(x[1].TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&v>=0&&v<=100)list.Add(new HolderShare{Address=x[0].ToLowerInvariant(),Pct=v});}return list.ToArray();}

  // ---- Creations seen on the launchpads, whether the program looked at the token or not.
  public sealed class Creation {public string Creator,Token,Vault,Place;public long Block;}
  internal static Creation Created(ChainLog l){
   if(l==null||l.Topics==null||l.Topics.Length==0)return null;Func<int,string> word=i=>l.Data!=null&&l.Data.Length>=2+64*(i+1)?MultiEvidence.WordAddress("0x"+l.Data.Substring(2+64*i,64)):null;Creation c=null;
   if(string.Equals(l.Topics[0],FourCreate,StringComparison.OrdinalIgnoreCase))c=new Creation{Creator=word(0),Token=word(1),Place="Four.meme"};
   // requestId, name, symbol, maxSupply, saleAmount, raiseAmount, initialPrice, quoteAsset, vault
   else if(string.Equals(l.Topics[0],OpenCreate,StringComparison.OrdinalIgnoreCase)&&l.Topics.Length==4)c=new Creation{Creator=ChainPlaces.FromTopic(l.Topics[2]),Token=ChainPlaces.FromTopic(l.Topics[3]),Vault=word(8),Place="OpenFour"};
   if(c==null||!PublicApi.IsAddress(c.Creator)||!PublicApi.IsAddress(c.Token)||c.Creator==ChainPlaces.Zero||c.Token==ChainPlaces.Zero)return null;c.Block=l.Block;return c;
  }
  // next = the first block not read yet, by launchpad. A gap is told, and the reading goes on from what the node still has.
  public static List<Creation> Launches(ISpareChain chain,Dictionary<string,long> next,out string gap,out int asked){
   var list=new List<Creation>();gap=null;asked=0;var head=chain.Read(new ChainRequest{Study=Study,Priority=StudyPriority.Background,Asks=new[]{ChainAsk.Code(ChainPlaces.FourManager)}});asked++;if(head==null||!head.Ok||!head.Block.HasValue){gap="bloco atual: "+(head==null?"sem resposta":head.Why);return list;}
   foreach(var p in new[]{new{At=ChainPlaces.FourManager,Topic=FourCreate},new{At=ChainPlaces.OpenFour,Topic=OpenCreate}}){
    long from;bool known=next.TryGetValue(p.At,out from);if(!known)from=head.Block.Value-1300;if(known&&head.Block.Value-from>Reach){gap="criações sem leitura entre os blocos "+from+" e "+(head.Block.Value-Reach);from=head.Block.Value-Reach;}if(from>head.Block.Value)continue;
    for(int i=0;i<6&&from<=head.Block.Value;i++){asked++;var r=chain.Logs(new LogRequest{Study=Study,Priority=StudyPriority.Background,Address=p.At,From=Math.Max(1,from),To=head.Block.Value,Topics=new object[]{p.Topic}});if(r==null||!r.Ok){gap="criações: "+(r==null?"sem resposta":r.Why);break;}list.AddRange(r.Rows.Select(Created).Where(x=>x!=null));from=r.To+1;next[p.At]=from;if(r.Complete)break;}
   }return list;
  }
 }
}
