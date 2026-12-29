using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // One market chosen to be read. What came from the program is a copy of what it already knew at At.
 public sealed class ChainCandidate {
  public AssetKey Asset;public string Symbol="",Creator="",Why="";public DateTime At;public double? PoolMinutes;public StudyPriority Priority=StudyPriority.Background;public string[] Holders=new string[0];public DateTime? EntryAt;public int Tries;public DateTime NotBefore;
 }
 public enum DossierState {Done,Partial,OutOfReach,Retry,Failed}
 public sealed class ChainDossier {
  public ChainCandidate Of;public ChainFacts Facts=new ChainFacts();public ChainReport Report;public DossierState State;public string Why="",CreatorSource,FundingWhy="a origem do BNB não foi consultada";
  public DateTime At;public DateTime? HeadAt;public int Requests,Follows;public long RealTo;public DateTime NextFollow;public List<string> Watch=new List<string>();public ChainShares Listed; // Listed = concentration of the holders that the API gave, read on the chain
 }

 // Reads what one dossier needs, only through the spare access. It never decides when to ask: the window and the access do that.
 public static class ChainCollector {
  public const string Study="carteiras",Transfer="0xddf252ad1be2c89b69c2b068fc378daa952ba7f163c4a11628f55a4df523b3ef";
  // TokenCreate(address creator,address token,uint256 requestId,string,string,uint256,uint256,uint256): nothing indexed. The signature is public, not published by Four.meme.
  public const string FourCreate="0x396d5e902b675b032348d3d2e9517ee8f0c4a926603fbc075d3d282ff00cad20";
  // TokenCreated of OpenFourCore, integration guide 10.1: creator, token are the topics 2 and 3; the vault is the sixth value after the indexed ones.
  public const string OpenCreate="0x7dae4dcd1b20eb0445e7cc1d02b3e2e7f32fa63081a0e764732c269f2b8f228f";
  // Reach: free nodes without a key keep about 10,000 blocks of events, 75 minutes. EarlyBlocks: 60 s.
  public const long Reach=9500,EarlyBlocks=134;public const int MaxPages=12,MaxRows=12000,MaxTx=80,MaxWallets=60,MaxFunded=12,Batch=20;
  public const double MinFunding=.001; // BNB. Less than this is the dust that anyone sends to anyone

  sealed class Stop:Exception {public readonly DossierState State;public Stop(DossierState s,string why):base(why){State=s;}}
  static bool Again(AskIssue i){return i==AskIssue.Off||i==AskIssue.Busy||i==AskIssue.Limited||i==AskIssue.NotYet||i==AskIssue.Transient;}
  static void Must(ChainResult r,string what){if(!r.Ok)throw new Stop(Again(r.Issue)?DossierState.Retry:DossierState.Failed,what+": "+(r.Why??r.Issue.ToString()));}

  sealed class Session {
   public ISpareChain Chain;public ChainDossier D;public StudyPriority Priority;
   public ChainAnswer Read(long? block,params ChainAsk[] asks){D.Requests++;var a=Chain.Read(new ChainRequest{Study=Study,Priority=Priority,Asks=asks,Block=block})??new ChainAnswer{Issue=AskIssue.Transient,Why="sem resposta"};if(a.Ok&&(a.Values==null||a.Values.Length!=asks.Length)){a.Issue=AskIssue.Transient;a.Why="resposta incompleta";}return a;}
   public ChainLogs Logs(string address,long from,long to,params object[] topics){D.Requests++;return Chain.Logs(new LogRequest{Study=Study,Priority=Priority,Address=address,From=from,To=to,Topics=topics})??new ChainLogs{Issue=AskIssue.Transient,Why="sem resposta"};}
   // Follows the pages until the end, or until the limits. The answer says how far it really went.
   public ChainLogs All(string address,long from,long to,int pages,int rows,params object[] topics){
    ChainLogs whole=null;var list=new List<ChainLog>();
    for(int i=0;i<pages&&from<=to&&list.Count<rows;i++){var p=Logs(address,from,to,topics);if(!p.Ok){if(whole==null)return p;whole.Issue=AskIssue.None;whole.Why=p.Why;break;}if(whole==null)whole=p;list.AddRange(p.Rows);whole.To=p.To;whole.Stamp=p.Stamp;whole.Complete=p.To>=to;if(whole.Complete||p.To<from)break;from=p.To+1;}
    if(whole!=null)whole.Rows=list.ToArray();return whole??new ChainLogs{Issue=AskIssue.BadRequest,Why="intervalo vazio"};
   }
   // Questions in groups, in one block when it is given. An unanswered question is null, never zero.
   public object[] Many(ChainAsk[] asks,ref long? block,bool pinned,out DateTime? at){
    var all=new object[asks.Length];at=null;for(int i=0;i<asks.Length;i+=Batch){var part=asks.Skip(i).Take(Batch).ToArray();var a=Read(pinned?block:null,part);if(!a.Ok){if(Again(a.Issue)&&i==0)throw new Stop(DossierState.Retry,"leitura das carteiras: "+a.Why);continue;}if(!block.HasValue){block=a.Block;at=a.Stamp==null?null:a.Stamp.BlockAt;}for(int k=0;k<part.Length;k++)all[i+k]=a.Values[k];}return all;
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

  public static ChainDossier Collect(ISpareChain chain,ChainCandidate c,DateTime now){
   var d=new ChainDossier{Of=c,At=now};var f=d.Facts;f.Token=c.Asset.Address;f.Pair=PublicApi.IsAddress(c.Asset.Pair)?c.Asset.Pair:"";f.Creator=PublicApi.IsAddress(c.Creator)?c.Creator.ToLowerInvariant():"";d.CreatorSource=f.Creator==""?null:"GoPlus";
   var s=new Session{Chain=chain,D=d,Priority=c.Priority};
   try{
    var ask=new List<ChainAsk>{ChainAsk.Call(f.Token,"0x18160ddd")};if(f.Pair!="")ask.Add(Balance(f.Token,f.Pair));var head=s.Read(null,ask.ToArray());Must(head,"bloco atual");if(!head.Block.HasValue)throw new Stop(DossierState.Retry,"bloco atual desconhecido");
    f.Head=head.Block.Value;d.HeadAt=head.Stamp==null?null:head.Stamp.BlockAt;f.Supply=MultiEvidence.UInt256(head.Values[0]);if(!(f.Supply>0))f.Supply=null;if(ask.Count>1)f.InPool=MultiEvidence.UInt256(head.Values[1]);
    Start(s,c);
    if(f.Start!=ChainStart.Unknown)History(s,c);else d.Why="criado há mais tempo do que o nó gratuito guarda eventos, cerca de 75 minutos";
    People(s,c);d.Report=ChainAnalysis.Build(f);if(f.Start==ChainStart.Unknown)d.State=DossierState.OutOfReach;else d.State=f.Whole?DossierState.Done:DossierState.Partial;
   }catch(Stop e){d.State=e.State;d.Why=e.Message;}
   return d;
  }

  // Was the token created inside the blocks that the node still has? If not, was at least the pool opened in them?
  static void Start(Session s,ChainCandidate c){
   var f=s.D.Facts;ChainLogs mint=null;long from=0;
   // A node may keep less than expected. A refusal of an old range is not an empty range, so the question is repeated nearer.
   foreach(var back in new[]{Reach,Reach/2,Reach/6}){from=Math.Max(1,f.Head-back);mint=s.All(f.Token,from,f.Head,MaxPages,MaxRows,Transfer,ChainPlaces.Topic(ChainPlaces.Zero));if(mint.Ok||Again(mint.Issue))break;}
   Must(mint,"criação do token");if(!mint.Complete)throw new Stop(DossierState.Retry,"criação do token: leitura parcial");
   var made=Moves(mint.Rows);
   // Only a creation puts almost all of the supply in circulation. A token that mints little by little may have been created long before.
   if(made.Count>0&&f.Supply>0&&made.Sum(m=>m.Amount)>=.99*f.Supply){
    f.Start=ChainStart.Launch;f.From=made.Min(m=>m.Block);string tx=made.OrderBy(m=>m.Block).ThenBy(m=>m.Index).First().Tx;var made1=s.Read(null,ChainAsk.Transaction(tx));var by=made1.Ok?Signer(tx,made1.Values[0]):null;
    if(by!=null){f.Signers[tx]=by;f.Creator=by.From;s.D.CreatorSource="assinatura da criação";}
    // A creation by OpenFour says its creator, which may use another wallet to sign, and the vault that holds the tokens of the curve.
    if(!made.Any(m=>MultiEvidence.AddressEquals(m.To,ChainPlaces.FourManager))){var open=s.Logs(ChainPlaces.OpenFour,f.From,Math.Min(f.Head,f.From+2),OpenCreate,null,null,ChainPlaces.Topic(f.Token));if(open.Ok&&open.Rows.Length>0){var e=Created(open.Rows[0]);if(e!=null){f.Creator=e.Creator;s.D.CreatorSource="evento de criação do OpenFour";if(PublicApi.IsAddress(e.Vault))f.Venues.Add(e.Vault);}}}
    return;
   }
   double born=c.PoolMinutes.HasValue?(c.PoolMinutes.Value*60+Math.Max(0,(s.D.At-c.At).TotalSeconds))/ChainAnalysis.BlockSeconds:double.PositiveInfinity;
   if(f.Pair==""||born>f.Head-from-400)return;
   long guess=(long)(f.Head-born);var first=s.All(f.Token,from,Math.Min(f.Head,guess+1400),MaxPages,MaxRows,Transfer,null,ChainPlaces.Topic(f.Pair));if(!first.Ok){if(Again(first.Issue))Must(first,"abertura do pool");return;}
   // The first deposit must agree with the age that the market source gave: two sources that do not depend on each other.
   var rows=Moves(first.Rows);if(rows.Count==0)return;long at=rows.Min(m=>m.Block);if(Math.Abs(at-guess)<=1400&&at>from+200){f.Start=ChainStart.PoolOpening;f.From=at;}
  }

  static void History(Session s,ChainCandidate c){
   var f=s.D.Facts;var all=s.All(f.Token,f.From,f.Head,MaxPages,MaxRows,Transfer);Must(all,"transferências");f.Moves=Moves(all.Rows);f.To=all.To;f.Whole=all.To>=Math.Min(f.Head,f.From+EarlyBlocks)&&f.Moves.Count==all.Rows.Length;
   if(f.Pair!=""){var swaps=Swaps.Read(c.Asset,f.From,f.To,c.Priority);if(swaps!=null&&swaps.Issue==AskIssue.None&&swaps.Complete){f.SwapsRead=true;foreach(var x in swaps.Rows)if(x.Tx!=null){f.Swaps.Add(x.Tx);if(PublicApi.IsAddress(x.Wallet)&&!f.Signers.ContainsKey(x.Tx))f.Signers[x.Tx]=new ChainSigner{Tx=x.Tx,From=x.Wallet.ToLowerInvariant()};}}}
   // Who signed the first purchases, how much BNB each one took and how old the wallet was at that moment.
   var draft=ChainAnalysis.Build(f);if(!draft.StartBlock.HasValue)return;long end=draft.StartBlock.Value+EarlyBlocks;var buyers=new HashSet<string>(draft.Wallets.Where(w=>w.EarlyBought>0).Select(w=>w.Address),StringComparer.OrdinalIgnoreCase);
   var txs=f.Moves.Where(m=>m.Block<=end&&buyers.Contains(m.To)).OrderBy(m=>m.Block).ThenBy(m=>m.Index).Select(m=>m.Tx).Distinct(StringComparer.OrdinalIgnoreCase).Where(t=>{ChainSigner x;return !f.Signers.TryGetValue(t,out x)||!x.Nonce.HasValue;}).Take(MaxTx).ToArray();
   long? none=null;DateTime? at;var got=s.Many(txs.Select(ChainAsk.Transaction).ToArray(),ref none,false,out at);for(int i=0;i<txs.Length;i++){var x=Signer(txs[i],got[i]);if(x!=null)f.Signers[txs[i]]=x;}
  }

  // The nature, the age and the balance of the addresses that matter, the later movements of these wallets, and where their BNB came from.
  static void People(Session s,ChainCandidate c){
   var d=s.D;var f=d.Facts;var draft=ChainAnalysis.Build(f);var listed=Holders(c.Holders);
   var want=new List<string>();Action<IEnumerable<string>> add=v=>{foreach(var a in v)if(PublicApi.IsAddress(a)&&ChainPlaces.People(ChainPlaces.Of(a,f))&&!want.Contains(a,StringComparer.OrdinalIgnoreCase))want.Add(a.ToLowerInvariant());};
   add(new[]{f.Creator});if(draft.Ledger!=null)add(draft.Ledger.OrderByDescending(x=>x.Value).Take(15).Select(x=>x.Key));else add(listed.Select(h=>h.Address));
   add(draft.Insiders.Select(x=>x.Address).Take(15));add(draft.Groups.SelectMany(g=>g.Members).Take(20));add(draft.Wallets.Where(w=>w.EarlyBought>0).OrderByDescending(w=>w.EarlyBought).Select(w=>w.Address));
   var who=want.Take(MaxWallets).ToArray();if(who.Length==0)return;
   long? block=null;DateTime? at;var held=s.Many(who.Select(a=>Balance(f.Token,a)).ToArray(),ref block,true,out at);if(block.HasValue){f.Head=block.Value;d.HeadAt=at??d.HeadAt;}
   for(int i=0;i<who.Length;i++){var v=MultiEvidence.UInt256(held[i]);if(v.HasValue)f.Balances[who[i]]=v.Value;}
   Nature(s,who);
   if(draft.Ledger!=null){var sample=draft.Ledger.Where(x=>f.Balances.ContainsKey(x.Key)&&x.Value>0).OrderByDescending(x=>x.Value).Take(10).ToArray();f.BadLedger=sample.Length>0&&sample.Count(x=>Math.Abs(f.Balances[x.Key]-x.Value)<=.05*Math.Max(x.Value,f.Balances[x.Key]))<.7*sample.Length;}
   else if(f.Supply>0)d.Listed=ChainAnalysis.Shares(f,listed.Where(h=>!ChainPlaces.People(ChainPlaces.Of(h.Address,null))||MultiEvidence.AddressEquals(h.Address,f.Pair)||f.Balances.ContainsKey(h.Address)).Select(h=>new HolderShare{Address=h.Address,Pct=MultiEvidence.AddressEquals(h.Address,f.Pair)&&f.InPool.HasValue?100*f.InPool.Value/f.Supply.Value:f.Balances.ContainsKey(h.Address)?100*f.Balances[h.Address]/f.Supply.Value:h.Pct}).ToArray(),new ChainGroup[0],false);
   if(f.Start==ChainStart.Unknown)return;
   d.Watch=who.Where(a=>ChainPlaces.People(ChainPlaces.Of(a,f))).ToList();d.RealTo=f.To;Later(s,f.Head);Funding(s);
  }
  static void Nature(Session s,string[] who){
   var f=s.D.Facts;who=who.Where(a=>!f.Code.ContainsKey(a)).ToArray();if(who.Length==0)return;var asks=who.SelectMany(a=>new[]{ChainAsk.Code(a),Count(a)}).ToArray();long? block=null;DateTime? at;object[] got;try{got=s.Many(asks,ref block,false,out at);}catch(Stop){return;} // without this the addresses stay not classified
   for(int i=0;i<who.Length;i++){var code=ChainPlaces.IsContract(got[2*i]);if(code.HasValue)f.Code[who[i]]=code.Value;var n=ChainPlaces.Whole(got[2*i+1]);if(n.HasValue)f.Nonces[who[i]]=n.Value;}
  }
  // What left the watched wallets after the last block read. True = nothing is missing until the block asked.
  static bool Later(Session s,long to){
   var d=s.D;var f=d.Facts;if(d.RealTo>=to||d.Watch.Count==0)return true;var r=s.All(f.Token,d.RealTo+1,to,MaxPages,MaxRows,Transfer,d.Watch.Take(100).Select(ChainPlaces.Topic).ToArray());if(!r.Ok)return false;
   f.Later.AddRange(Moves(r.Rows));d.RealTo=r.To;return r.Complete;
  }
  static void Funding(Session s){
   var d=s.D;var f=d.Facts;var draft=ChainAnalysis.Build(f);var who=new List<string>();if(f.Creator!="")who.Add(f.Creator);foreach(var a in draft.Wallets.Where(w=>w.EarlyBought>0).OrderByDescending(w=>w.EarlyBought).Select(w=>w.Address))if(who.Count<MaxFunded&&!who.Contains(a,StringComparer.OrdinalIgnoreCase))who.Add(a);
   int answered=0;long to=draft.StartBlock??f.From,from=Math.Max(1,to-99000);
   foreach(var a in who){
    var r=s.Read(null,new ChainAsk{Method="nr_getAssetTransfers",Args=new object[]{new Dictionary<string,object>{{"category",new[]{"external","internal"}},{"toAddress",a},{"order","desc"},{"excludeZeroValue",true},{"maxCount","0x14"},{"fromBlock","0x"+from.ToString("x")},{"toBlock","0x"+to.ToString("x")}}}});
    if(!r.Ok){d.FundingWhy=r.Issue==AskIssue.Unsupported?"exige chave gratuita da NodeReal, ainda não configurada":"origem do BNB: "+r.Why;if(answered==0)return;break;}
    var rows=Field(r.Values[0],"transfers") as System.Collections.IEnumerable;if(rows==null||rows is string)continue;answered++;
    foreach(var x in rows){var by=Field(x,"from") as string;var v=ChainPlaces.Quantity(Field(x,"value"));var at=ChainPlaces.Whole(Field(x,"blockNum"));if(!PublicApi.IsAddress(by)||!(v/1e18>=MinFunding)||!at.HasValue||at>to||MultiEvidence.AddressEquals(by,a))continue;f.Funding.Add(new ChainFunding{Wallet=a,Funder=by.ToLowerInvariant(),Tx=Convert.ToString(Field(x,"hash"),CultureInfo.InvariantCulture)??"",Block=at.Value,Amount=v/1e18});}
   }
   if(answered==0)return;f.FundingRead=true;d.FundingWhy=answered<who.Count?"origem lida em "+answered+" de "+who.Count+" carteiras":null;Nature(s,f.Funding.Select(x=>x.Funder).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToArray());
  }

  // The same wallets, some minutes later: balances of one block and what left them until it.
  public static bool Follow(ISpareChain chain,ChainDossier d,StudyPriority priority,DateTime now){
   var f=d.Facts;if(d.Watch.Count==0)return false;var s=new Session{Chain=chain,D=d,Priority=priority};
   try{
    long? block=null;DateTime? at;var who=d.Watch.ToArray();var held=s.Many(who.Select(a=>Balance(f.Token,a)).ToArray(),ref block,true,out at);if(!block.HasValue||block<f.Head)return false;if(!Later(s,block.Value))return false;
    f.Balances.Clear();for(int i=0;i<who.Length;i++){var v=MultiEvidence.UInt256(held[i]);if(v.HasValue)f.Balances[who[i]]=v.Value;}if(f.Pair!=""){var p=s.Read(block,Balance(f.Token,f.Pair));f.InPool=p.Ok?MultiEvidence.UInt256(p.Values[0]):null;}
    f.Head=block.Value;d.HeadAt=at;d.At=now;d.Report=ChainAnalysis.Build(f);d.Follows++;return true;
   }catch(Stop){return false;}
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
    for(int i=0;i<4&&from<=head.Block.Value;i++){asked++;var r=chain.Logs(new LogRequest{Study=Study,Priority=StudyPriority.Background,Address=p.At,From=Math.Max(1,from),To=head.Block.Value,Topics=new object[]{p.Topic}});if(r==null||!r.Ok){gap="criações: "+(r==null?"sem resposta":r.Why);break;}list.AddRange(r.Rows.Select(Created).Where(x=>x!=null));from=r.To+1;next[p.At]=from;if(r.Complete)break;}
   }return list;
  }
 }
}
