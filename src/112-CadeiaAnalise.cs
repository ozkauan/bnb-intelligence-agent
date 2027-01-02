using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // ---- Facts read on BNB Chain about one token. Nothing here is a conclusion, and nothing here is read by a rule of purchase or sale.
 public sealed class ChainMove {public string Tx="",From="",To="";public long Block;public int Index;public double Amount;} // one Transfer event of the token
 public sealed class ChainSigner {public string Tx="",From="";public long? Nonce;public double? Paid;}                      // who signed the transaction, and the BNB inside it
 public sealed class ChainFunding {public string Wallet="",Funder="",Tx="";public long Block;public double? Amount;}         // BNB received by a wallet
 public sealed class HolderShare {public string Address="";public double Pct;}

 // Where the reading began. Without one of the first two, the first buyers are not known: the oldest trade in view is not the first trade.
 public enum ChainStart {Unknown,Launch,PoolOpening}

 public sealed class ChainFacts {
  public double Pace=ChainAnalysis.BlockSeconds; // seconds of one block. Another network has its own
  public string Token="",Pair="",Creator="";public long From,To;public ChainStart Start;
  public bool Whole;          // every transfer between From and To was read
  public bool SwapsRead;      // the trades of the pool in the same blocks were read. False = a deposit of liquidity may look like a sale
  public bool FundingRead;    // the source of the BNB was asked. False = unknown, never "no common source"
  public long Head;           // the last block known. Later = after To: every transfer (LaterAll), and then only those of the Watched wallets
  public long BalancesAt;     // block of Balances
  public bool LaterAll;public HashSet<string> Watched; // Watched is null until the first visit after the dossier
  public bool BadLedger;      // the balances of the contract do not follow its transfers
  public double? Supply;      // raw units, read on the contract
  public double? InPool;public HashSet<string> Venues=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public List<ChainMove> Moves=new List<ChainMove>(),Later=new List<ChainMove>();public HashSet<string> Swaps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public Dictionary<string,ChainSigner> Signers=new Dictionary<string,ChainSigner>(StringComparer.OrdinalIgnoreCase);public List<ChainFunding> Funding=new List<ChainFunding>();
  public Dictionary<string,bool> Code=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);        // true = contract
  public Dictionary<string,long> Nonces=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);      // transactions already sent by the address
  public Dictionary<string,double> Balances=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);// raw units, read on the contract at BalancesAt
 }

 public enum LinkKind {SameTx,SameSigner,Transfer,SameFunder,Funding,SameBlock,SameValue}
 public sealed class ChainLink {
  public LinkKind Kind;public string A="",B="",Proof="";public bool Weak;
  public static string Name(LinkKind k){switch(k){case LinkKind.SameTx:return "compra na mesma transação";case LinkKind.SameSigner:return "mesmo assinante";case LinkKind.Transfer:return "transferência direta do token";case LinkKind.SameFunder:return "mesma origem de BNB";case LinkKind.Funding:return "BNB enviado de uma para a outra";case LinkKind.SameBlock:return "compra no mesmo bloco";default:return "valor repetido";}}
 }
 public sealed class ChainWallet {
  public string Address="";public Party Kind;public long? FirstBuy;public double? Seconds;public double Bought,EarlyBought,Sold,Received,Sent,Prelaunch;public double? Held;public int Buys,Sells;public List<long> SellBlocks=new List<long>();
  public bool Sniper;
 }
 public sealed class ChainGroup {
  public List<string> Members=new List<string>();public List<ChainLink> Links=new List<ChainLink>();public double? BoughtPct,HeldPct;public Dictionary<string,double> Ledger;public int EarlyBuyers,NewWallets,SignersRead,EarlyTx,JointSales;public string Confidence="baixa";public bool WithCreator;
  public string Why{get{return string.Join(", ",Links.Select(l=>ChainLink.Name(l.Kind)).Distinct());}}
 }
 public sealed class ChainInsider {public string Address="";public List<string> Reasons=new List<string>();public int Hops;public double? PrelaunchPct,HeldPct,SoldPct;public string Confidence="baixa";}
 public sealed class ChainShares {
  public double Pool,Burn,Locker,Launchpad,Exchange,Router,Contract,Unclassified,Wallets;public double Total;public double? TopWallets,Most,TopEntities,LargestGroup;public int Listed,Entities,People;public bool Whole;
  public double Unknown{get{return Math.Max(0,100-Total);}}
 }

 public sealed class ChainReport {
  public ChainFacts Facts;public long? StartBlock;public string Missing; // Missing = why the first buyers are not known
  public List<ChainWallet> Wallets=new List<ChainWallet>();public List<ChainGroup> Groups=new List<ChainGroup>();public List<ChainInsider> Insiders=new List<ChainInsider>();public List<ChainLink> Weak=new List<ChainLink>();
  public Dictionary<string,double> Ledger;public int EarlyBuyers,NewWallets,SignersRead,EarlyTx,PeakBlockBuyers,MultiBuyerTx,RepeatedValues,PrelaunchWallets,JointSales,CreatorRecipients;public bool Airdrop;
  public double? EarlyPct,SniperPct,SniperHeldPct,BundlePct,BundleHeldPct,InsiderHeldPct,PrelaunchPct;public int Snipers;public ChainShares Shares;
  public ChainWallet Of(string a){return Wallets.FirstOrDefault(w=>MultiEvidence.AddressEquals(w.Address,a));}
 }

 // ---- Conclusions. Pure functions of the facts: the same facts always give the same report.
 public static class ChainAnalysis {
  public const string Version="B2";
  public const double BlockSeconds=.45;          // docs.bnbchain.org, since January 2026. The logs do not bring the time of the block, so seconds are estimated
  public const int SniperSeconds=10,EarlySeconds=60,JointBlocks=10;
  public const long ServiceNonce=10000;          // an address with this many transactions serves many people: exchange, relayer, shared wallet
  public const long NewNonce=5;                  // sent this many transactions or fewer before the purchase
  public const int AirdropRecipients=30;         // a creator that sent the token to this many wallets distributed it. The recipients are not one group
  public const double PeerShare=.1;              // in one transaction, a recipient of less than this part of the largest one is a fee or a tax

  public const double DustShare=1e-4;            // anyone can send a little of the token to anyone. Less than 0.01% of the supply links nobody
  public static double Seconds(long from,long to,double pace=BlockSeconds){return (to-from)*pace;}
  static double? Pct(double raw,double? supply){return supply>0?(double?)(100*raw/supply.Value):null;}
  static double? Sum(IEnumerable<double?> v){double s=0;foreach(var x in v){if(!x.HasValue)return null;s+=x.Value;}return s;}

  public static ChainReport Build(ChainFacts f){
   var r=new ChainReport{Facts=f};var kinds=new Dictionary<string,Party>(StringComparer.OrdinalIgnoreCase);
   Func<string,Party> kind=a=>{Party k;if(!kinds.TryGetValue(a,out k))kinds[a]=k=ChainPlaces.Of(a,f);return k;};
   Func<string,bool> person=a=>ChainPlaces.People(kind(a));
   Func<string,bool> venue=a=>{var k=kind(a);return k==Party.Pool||k==Party.Launchpad;};
   var wallets=new Dictionary<string,ChainWallet>(StringComparer.OrdinalIgnoreCase);
   Func<string,ChainWallet> of=a=>{ChainWallet w;if(!wallets.TryGetValue(a,out w))wallets[a]=w=new ChainWallet{Address=a,Kind=kind(a)};return w;};
   var ledger=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
   // The same event may come twice, in two overlapping questions.
   var moves=f.Moves.Concat(f.Later).Where(m=>m.Amount>0).GroupBy(m=>m.Tx+"|"+m.Index,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderBy(m=>m.Block).ThenBy(m=>m.Index).ToArray();
   long full=f.LaterAll?Math.Max(f.To,f.BalancesAt):f.To;foreach(var m in moves.Where(m=>m.Block<=full)){double v;ledger.TryGetValue(m.From,out v);ledger[m.From]=v-m.Amount;ledger.TryGetValue(m.To,out v);ledger[m.To]=v+m.Amount;}
   var txs=moves.GroupBy(m=>m.Tx,StringComparer.OrdinalIgnoreCase).Select(g=>new Deal(g.ToArray(),person,venue,f)).ToArray();
   var firstBuy=txs.Where(t=>t.Buyers.Count>0).Select(t=>(long?)t.Block).DefaultIfEmpty(null).Min();
   if(f.Start==ChainStart.Unknown)r.Missing="a criação do token e a abertura do pool ficaram fora dos blocos lidos";else if(!f.Whole)r.Missing="faltam blocos no intervalo lido";else if(!firstBuy.HasValue)r.Missing="nenhuma compra no intervalo lido";
   if(r.Missing==null)r.StartBlock=firstBuy;

   foreach(var t in txs){
    foreach(var b in t.Buyers){var w=of(b.Key);w.Buys++;w.Bought+=b.Value;if(!w.FirstBuy.HasValue)w.FirstBuy=t.Block;if(Early(f,r,t.Block))w.EarlyBought+=b.Value;}
    foreach(var s in t.Sellers){var w=of(s.Key);w.Sells++;w.Sold+=s.Value;w.SellBlocks.Add(t.Block);}
    foreach(var m in t.Plain){if(person(m.To)){var w=of(m.To);w.Received+=m.Amount;if(r.StartBlock.HasValue&&f.Start==ChainStart.Launch&&(m.Block<r.StartBlock||m.Block==r.StartBlock&&!t.Traded&&m.Index<FirstIndex(txs,r.StartBlock.Value)))w.Prelaunch+=m.Amount;}if(person(m.From))of(m.From).Sent+=m.Amount;}
   }
   // Every transfer since the creation gives every balance, unless the contract changes balances without a transfer.
   bool rebuilt=f.Start==ChainStart.Launch&&f.Whole&&!f.BadLedger&&f.Supply>0,now=rebuilt&&full>=f.Head;var after=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
   foreach(var m in moves.Where(m=>m.Block>(rebuilt?full:f.BalancesAt))){double v;after.TryGetValue(m.From,out v);after[m.From]=v-m.Amount;after.TryGetValue(m.To,out v);after[m.To]=v+m.Amount;}
   foreach(var w in wallets.Values){
    double v,more;after.TryGetValue(w.Address,out more);bool same=f.BalancesAt>=f.Head,seen=now||f.Watched!=null&&f.Watched.Contains(w.Address);
    // Its own ledger when it is whole, or else the balance of the contract with what the wallet moved since. A contract that breaks its ledger is only believed when asked.
    if(rebuilt&&seen&&ledger.TryGetValue(w.Address,out v)&&v+more>-1e-9*f.Supply)w.Held=Math.Max(0,v+more);else if(!rebuilt&&f.Balances.TryGetValue(w.Address,out v)&&(same||seen&&!f.BadLedger))w.Held=Math.Max(0,v+more);
    if(w.FirstBuy.HasValue&&r.StartBlock.HasValue){w.Seconds=Seconds(r.StartBlock.Value,w.FirstBuy.Value,f.Pace);w.Sniper=w.Seconds<=SniperSeconds&&!MultiEvidence.AddressEquals(w.Address,f.Creator);}
   }
   r.Wallets=wallets.Values.OrderBy(w=>w.FirstBuy??long.MaxValue).ThenBy(w=>w.Address,StringComparer.OrdinalIgnoreCase).ToList();
   if(r.StartBlock.HasValue)First(r,f,txs);
   Relate(r,f,txs,person,wallets);Insiders(r,f,moves,person,wallets);
   r.Ledger=rebuilt?ledger:null;r.Shares=Shares(f,rebuilt?ledger.Where(x=>x.Value>0&&!Zero(x.Key)).Select(x=>new HolderShare{Address=x.Key,Pct=Pct(x.Value,f.Supply)??double.NaN}).Where(x=>!double.IsNaN(x.Pct)).ToArray():new HolderShare[0],r.Groups,rebuilt);
   return r;
  }
  static bool Zero(string a){return MultiEvidence.AddressEquals(a,ChainPlaces.Zero);}
  static long FirstIndex(Deal[] txs,long block){return txs.Where(t=>t.Block==block&&t.Buyers.Count>0).Select(t=>(long)t.Index).DefaultIfEmpty(long.MaxValue).Min();}
  static bool Early(ChainFacts f,ChainReport r,long block){return r.StartBlock.HasValue&&Seconds(r.StartBlock.Value,block,f.Pace)<=EarlySeconds;}

  // What one transaction did. Only the net change of each address counts, so a router in the middle is neither buyer nor seller.
  sealed class Deal {
   public string Tx;public long Block;public int Index;public bool Traded;public Dictionary<string,double> Buyers=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase),Sellers=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);public List<ChainMove> Plain=new List<ChainMove>();
   public Deal(ChainMove[] rows,Func<string,bool> person,Func<string,bool> venue,ChainFacts f){
    Tx=rows[0].Tx;Block=rows[0].Block;Index=rows.Min(m=>m.Index);bool curve=rows.Any(m=>ChainPlaces.Of(m.From,f)==Party.Launchpad||ChainPlaces.Of(m.To,f)==Party.Launchpad),touched=rows.Any(m=>venue(m.From)||venue(m.To));
    // A deposit or a withdrawal of liquidity also moves the token between a wallet and the pool. With the Swap events read, only a transaction with one is a trade. After To they were not read.
    Traded=touched&&(curve||!f.SwapsRead||Block>f.To||f.Swaps.Contains(Tx));if(!Traded){Plain.AddRange(rows);if(touched)Plain.RemoveAll(m=>venue(m.From)||venue(m.To));return;}
    var net=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);foreach(var m in rows){double v;net.TryGetValue(m.From,out v);net[m.From]=v-m.Amount;net.TryGetValue(m.To,out v);net[m.To]=v+m.Amount;}
    double size=rows.Max(m=>m.Amount);bool gives=rows.Any(m=>venue(m.From)),takes=rows.Any(m=>venue(m.To)&&!Zero(m.From));
    foreach(var n in net){if(!person(n.Key)||Math.Abs(n.Value)<=1e-9*size)continue;if(n.Value>0&&gives)Buyers[n.Key]=n.Value;else if(n.Value<0&&takes)Sellers[n.Key]=-n.Value;}
    if(Buyers.Count>1){double top=Buyers.Values.Max();foreach(var small in Buyers.Where(b=>b.Value<PeerShare*top).Select(b=>b.Key).ToArray())Buyers.Remove(small);}
   }
  }

  static void First(ChainReport r,ChainFacts f,Deal[] txs){
   var early=txs.Where(t=>t.Buyers.Count>0&&Early(f,r,t.Block)).ToArray();var buyers=r.Wallets.Where(w=>w.EarlyBought>0).ToArray();
   r.EarlyBuyers=buyers.Length;r.EarlyPct=Pct(buyers.Sum(w=>w.EarlyBought),f.Supply);r.PeakBlockBuyers=early.GroupBy(t=>t.Block).Select(g=>g.SelectMany(t=>t.Buyers.Keys).Distinct(StringComparer.OrdinalIgnoreCase).Count()).DefaultIfEmpty(0).Max();r.MultiBuyerTx=early.Count(t=>t.Buyers.Count>1);r.EarlyTx=early.Length;
   foreach(var t in early){ChainSigner s;if(!f.Signers.TryGetValue(t.Tx,out s))continue;r.SignersRead++;if(s.Nonce<=NewNonce)r.NewWallets++;}
   var snipers=r.Wallets.Where(w=>w.Sniper).ToArray();r.Snipers=snipers.Length;r.SniperPct=Pct(snipers.Sum(w=>w.EarlyBought),f.Supply);r.SniperHeldPct=Sum(snipers.Select(w=>w.Held.HasValue?Pct(Math.Min(w.Held.Value,w.EarlyBought),f.Supply):null));
   foreach(var g in early.GroupBy(t=>t.Block)){var names=g.SelectMany(t=>t.Buyers.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();for(int i=1;i<names.Length;i++)r.Weak.Add(new ChainLink{Kind=LinkKind.SameBlock,A=names[0],B=names[i],Proof="bloco "+g.Key,Weak=true});}
   // The same amount paid by different wallets. Round amounts are the buttons of the trading sites, so they are counted apart from the rest and never join wallets.
   foreach(var g in early.Where(t=>t.Buyers.Count==1).Select(t=>{ChainSigner s;f.Signers.TryGetValue(t.Tx,out s);return new{Who=t.Buyers.Keys.First(),Paid=s==null?null:s.Paid};}).Where(x=>x.Paid>0).GroupBy(x=>Math.Round(x.Paid.Value,6))){
    var names=g.Select(x=>x.Who).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();if(names.Length<3||Round(g.Key))continue;r.RepeatedValues+=names.Length;for(int i=1;i<names.Length;i++)r.Weak.Add(new ChainLink{Kind=LinkKind.SameValue,A=names[0],B=names[i],Proof=g.Key.ToString("0.######",System.Globalization.CultureInfo.InvariantCulture)+" BNB",Weak=true});}
  }
  // One or two significant digits: 0.1, 0.05, 0.25.
  internal static bool Round(double v){if(!(v>0))return true;double unit=Math.Pow(10,Math.Floor(Math.Log10(v)+1e-9)-1),n=v/unit;return Math.Abs(n-Math.Round(n))<1e-6;}

  // An address that serves many people joins nobody: an exchange, a relayer, a contract that distributes, or one whose nature was not read.
  static bool Serves(ChainFacts f,string a,Func<string,bool> person){long n;ChainSigner s=f.Signers.Values.Where(x=>x.Nonce.HasValue&&MultiEvidence.AddressEquals(x.From,a)).OrderByDescending(x=>x.Nonce).FirstOrDefault();return !person(a)||f.Nonces.TryGetValue(a,out n)&&n>=ServiceNonce||s!=null&&s.Nonce>=ServiceNonce;}
  static bool Known(ChainFacts f,string a){return f.Code.ContainsKey(a)&&f.Nonces.ContainsKey(a);}

  static void Relate(ChainReport r,ChainFacts f,Deal[] txs,Func<string,bool> person,Dictionary<string,ChainWallet> wallets){
   var links=new List<ChainLink>();
   foreach(var t in txs.Where(t=>t.Buyers.Count>0)){
    ChainSigner s;f.Signers.TryGetValue(t.Tx,out s);bool relayed=s!=null&&Serves(f,s.From,person);var names=t.Buyers.Keys.ToArray();
    // Without the signer the transaction may be a batch of a relayer that serves strangers.
    for(int i=1;i<names.Length;i++)links.Add(new ChainLink{Kind=LinkKind.SameTx,A=names[0],B=names[i],Proof=t.Tx,Weak=s==null||relayed});
    if(s!=null&&!relayed)foreach(var n in names)if(!MultiEvidence.AddressEquals(n,s.From))links.Add(new ChainLink{Kind=LinkKind.SameSigner,A=s.From,B=n,Proof=t.Tx});
   }
   bool airdrop=Recipients(f,txs,person)>=AirdropRecipients;
   foreach(var m in txs.SelectMany(t=>t.Plain).Where(m=>person(m.From)&&person(m.To)&&!Zero(m.From)))links.Add(new ChainLink{Kind=LinkKind.Transfer,A=m.From,B=m.To,Proof=m.Tx,Weak=m.Amount<DustShare*f.Supply||Serves(f,m.From,person)||Serves(f,m.To,person)||airdrop&&MultiEvidence.AddressEquals(m.From,f.Creator)});
   var paid=f.Funding.Where(x=>wallets.ContainsKey(x.Wallet)||MultiEvidence.AddressEquals(x.Wallet,f.Creator)).ToArray();
   foreach(var x in paid.Where(x=>wallets.ContainsKey(x.Funder)||MultiEvidence.AddressEquals(x.Funder,f.Creator)))links.Add(new ChainLink{Kind=LinkKind.Funding,A=x.Funder,B=x.Wallet,Proof=x.Tx,Weak=Serves(f,x.Funder,person)});
   foreach(var g in paid.GroupBy(x=>x.Funder,StringComparer.OrdinalIgnoreCase)){var names=g.Select(x=>x.Wallet).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();bool weak=Serves(f,g.Key,person)||!Known(f,g.Key);for(int i=1;i<names.Length;i++)links.Add(new ChainLink{Kind=LinkKind.SameFunder,A=names[0],B=names[i],Proof=g.Key,Weak=weak});}
   links=links.Where(l=>!MultiEvidence.AddressEquals(l.A,l.B)).GroupBy(l=>l.Kind+"|"+l.A.ToLowerInvariant()+"|"+l.B.ToLowerInvariant()).Select(g=>g.OrderBy(l=>l.Weak).First()).ToList();r.Weak.AddRange(links.Where(l=>l.Weak));

   var parent=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);Func<string,string> root=null;root=a=>{string p;if(!parent.TryGetValue(a,out p)){parent[a]=a;return a;}while(!MultiEvidence.AddressEquals(p,parent[p]))p=parent[p]=parent[parent[p]];return p;};
   var strong=links.Where(l=>!l.Weak).ToArray();foreach(var l in strong){string a=root(l.A),b=root(l.B);if(!MultiEvidence.AddressEquals(a,b))parent[b]=a;}
   foreach(var g in parent.Keys.ToArray().GroupBy(a=>root(a),StringComparer.OrdinalIgnoreCase)){
    var group=new ChainGroup{Members=g.OrderBy(a=>a,StringComparer.OrdinalIgnoreCase).ToList()};if(group.Members.Count<2)continue;var set=new HashSet<string>(group.Members,StringComparer.OrdinalIgnoreCase);group.Links=strong.Where(l=>set.Contains(l.A)).ToList();group.WithCreator=set.Contains(f.Creator??"");
    var mine=group.Members.Where(wallets.ContainsKey).Select(a=>wallets[a]).ToArray();group.EarlyBuyers=mine.Count(w=>w.EarlyBought>0);group.BoughtPct=Pct(mine.Sum(w=>w.EarlyBought),f.Supply);group.HeldPct=Sum(mine.Select(w=>w.Held.HasValue?Pct(w.Held.Value,f.Supply):null));group.JointSales=Joint(mine);
    int ways=group.Links.Select(l=>l.Kind).Distinct().Count();bool sameTx=group.Links.Any(l=>l.Kind==LinkKind.SameTx);group.Confidence=sameTx&&ways>1?"alta":sameTx||ways>1?"média":"baixa";r.Groups.Add(group);
   }
   r.Groups=r.Groups.OrderByDescending(g=>g.BoughtPct??0).ThenByDescending(g=>g.Members.Count).ThenBy(g=>g.Members[0],StringComparer.OrdinalIgnoreCase).ToList();r.JointSales=r.Groups.Sum(g=>g.JointSales);r.Airdrop=airdrop;r.CreatorRecipients=Recipients(f,txs,person);
   if(r.StartBlock.HasValue){var bundles=r.Groups.Where(g=>g.EarlyBuyers>1).ToArray();r.BundlePct=Sum(bundles.Select(g=>g.BoughtPct));r.BundleHeldPct=Sum(bundles.Select(g=>g.HeldPct));}
  }
  static int Recipients(ChainFacts f,Deal[] txs,Func<string,bool> person){return !PublicApi.IsAddress(f.Creator)?0:txs.SelectMany(t=>t.Plain).Where(m=>MultiEvidence.AddressEquals(m.From,f.Creator)&&person(m.To)).Select(m=>m.To).Distinct(StringComparer.OrdinalIgnoreCase).Count();}
  // Times that two or more wallets of a group sold within a few blocks. Each sale is counted once.
  static int Joint(ChainWallet[] mine){
   var all=mine.SelectMany(w=>w.SellBlocks.Select(b=>new{w.Address,Block=b})).OrderBy(x=>x.Block).ToArray();int events=0;for(int i=0;i<all.Length;){int j=i;while(j+1<all.Length&&all[j+1].Block-all[i].Block<=JointBlocks)j++;if(all.Skip(i).Take(j-i+1).Select(x=>x.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count()>1)events++;i=j+1;}return events;
  }

  // Wallets with a link to the creator that can be shown, never because they bought early or took their money from an exchange.
  static void Insiders(ChainReport r,ChainFacts f,ChainMove[] moves,Func<string,bool> person,Dictionary<string,ChainWallet> wallets){
   var found=new Dictionary<string,ChainInsider>(StringComparer.OrdinalIgnoreCase);bool creator=PublicApi.IsAddress(f.Creator);
   Action<string,string,int> add=(a,why,hops)=>{if(creator&&MultiEvidence.AddressEquals(a,f.Creator)||!person(a))return;ChainInsider x;if(!found.TryGetValue(a,out x))found[a]=x=new ChainInsider{Address=a,Hops=hops};x.Hops=Math.Min(x.Hops,hops);if(!x.Reasons.Contains(why))x.Reasons.Add(why);};
   if(creator){
    var all=r.Groups.SelectMany(g=>g.Links).ToArray();Func<string,ChainLink[]> near=a=>all.Where(l=>MultiEvidence.AddressEquals(l.A,a)||MultiEvidence.AddressEquals(l.B,a)).ToArray();Func<ChainLink,string,string> other=(l,a)=>MultiEvidence.AddressEquals(l.A,a)?l.B:l.A;
    foreach(var l in near(f.Creator))add(other(l,f.Creator),"ligação direta com o criador: "+ChainLink.Name(l.Kind),1);
    foreach(var first in found.Keys.ToArray())foreach(var l in near(first).Where(l=>l.Kind==LinkKind.Transfer||l.Kind==LinkKind.Funding)){var o=other(l,first);if(!found.ContainsKey(o))add(o,"ligação indireta, por "+first+": "+ChainLink.Name(l.Kind),2);}
   }
   foreach(var w in wallets.Values.Where(w=>w.Prelaunch>0))add(w.Address,"recebeu o token antes da primeira compra",1);
   if(r.Airdrop)foreach(var x in found.Values.Where(x=>x.Reasons.All(y=>y.StartsWith("recebeu",StringComparison.Ordinal))).ToArray())found.Remove(x.Address);
   foreach(var x in found.Values){ChainWallet w;if(wallets.TryGetValue(x.Address,out w)){x.PrelaunchPct=Pct(w.Prelaunch,f.Supply);x.HeldPct=w.Held.HasValue?Pct(w.Held.Value,f.Supply):null;x.SoldPct=Pct(w.Sold,f.Supply);}x.Confidence=x.Hops>1?"baixa":x.Reasons.Count>1?"alta":"média";}
   r.Insiders=found.Values.OrderBy(x=>x.Hops).ThenByDescending(x=>x.HeldPct??0).ThenBy(x=>x.Address,StringComparer.OrdinalIgnoreCase).ToList();
   if(f.Start==ChainStart.Launch&&f.Whole&&r.StartBlock.HasValue){var before=wallets.Values.Where(w=>w.Prelaunch>0&&!MultiEvidence.AddressEquals(w.Address,f.Creator)).ToArray();r.PrelaunchWallets=before.Length;r.PrelaunchPct=Pct(before.Sum(w=>w.Prelaunch),f.Supply);}
   if(creator){ChainWallet c;double? own=wallets.TryGetValue(f.Creator,out c)&&c.Held.HasValue?Pct(c.Held.Value,f.Supply):f.Start==ChainStart.Launch&&f.Whole?(double?)0:null;r.InsiderHeldPct=own.HasValue?own+Sum(r.Insiders.Select(x=>x.HeldPct)):null;}
  }

  // Concentration with every kind of holder apart. The list may be the whole ledger or only the largest holders of a source; what is not in it stays unknown.
  public static ChainShares Shares(ChainFacts f,HolderShare[] holders,IEnumerable<ChainGroup> groups,bool whole){
   var s=new ChainShares{Whole=whole,Listed=holders.Length};if(holders.Length==0)return s;var people=new List<HolderShare>();
   foreach(var h in holders){s.Total+=h.Pct;switch(ChainPlaces.Of(h.Address,f)){case Party.Pool:s.Pool+=h.Pct;break;case Party.Burn:s.Burn+=h.Pct;break;case Party.Launchpad:s.Launchpad+=h.Pct;break;case Party.Exchange:s.Exchange+=h.Pct;break;case Party.Router:s.Router+=h.Pct;break;case Party.Contract:s.Contract+=h.Pct;break;case Party.Locker:s.Locker+=h.Pct;break;case Party.Unclassified:s.Unclassified+=h.Pct;people.Add(h);break;default:s.Wallets+=h.Pct;people.Add(h);break;}}
   var owner=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);int n=0;foreach(var g in groups){n++;foreach(var m in g.Members)owner[m]=n;}
   var entities=people.GroupBy(h=>{int g;return owner.TryGetValue(h.Address,out g)?"grupo "+g:h.Address.ToLowerInvariant();}).Select(g=>new{Group=g.Key.StartsWith("grupo ",StringComparison.Ordinal),Pct=g.Sum(h=>h.Pct)}).OrderByDescending(x=>x.Pct).ToArray();
   // Less than ten wallets in the list: the sum is only the least that it can be, and Most is the most.
   if(whole||people.Count>=5){s.TopWallets=people.OrderByDescending(h=>h.Pct).Take(10).Sum(h=>h.Pct);s.TopEntities=entities.Take(10).Sum(x=>x.Pct);if(!whole&&people.Count<10)s.Most=Math.Min(100,s.TopWallets.Value+(10-people.Count)*people.Min(h=>h.Pct));}s.Entities=entities.Length;s.People=people.Count;s.LargestGroup=entities.Where(x=>x.Group).Select(x=>(double?)x.Pct).DefaultIfEmpty(null).Max();return s;
  }
 }
}
