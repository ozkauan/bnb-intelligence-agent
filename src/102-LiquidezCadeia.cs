using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Who can take the liquidity away. V2: the owners of the LP token. V3: the owners of the positions. Everything is read from one block, and what could not be
 // read stays unknown. "Free" only means that a wallet can move it: it does not say that it will.

 // Seconds for each block, measured between the readings of this session. Only to estimate how long ago a block was, or where to begin.
 public static class BlockPace {
  public const double Usual=.45;static readonly object gate=new object();static long block;static DateTime at;static double? pace;
  internal static void Reset(){lock(gate){block=0;at=DateTime.MinValue;pace=null;}}
  public const double Early=5; // seconds that a block may be ahead of the clock of the network
  // The time of a block is only believed with a known age, and not when it comes from the future.
  public static bool Timely(ChainStamp s){return s!=null&&s.BlockAt.HasValue&&s.Age>=-Early;}
  public static void See(ChainResult r){if(r==null||!r.Ok||!r.Block.HasValue||!Timely(r.Stamp))return;lock(gate){long b=r.Block.Value;var t=r.Stamp.BlockAt.Value;if(block==0||b<block){block=b;at=t;return;}if(b-block<200)return;double s=(t-at).TotalSeconds/(b-block);if(s>=.1&&s<=5)pace=s;block=b;at=t;}}
  public static double Seconds{get{lock(gate)return pace??Usual;}}
  public static double MinutesBetween(long from,long to){return Math.Max(0,to-from)*Seconds/60;}
 }

 // The history of the LP of one pool, read once and continued from where it stopped, also after the program is closed.
 public sealed class LpMove {public long Block;public string Tx;public bool Out;public double Units;}
 public sealed class LpLedger {
  public const int MostOwners=400,MostMoves=400,MostPositions=16;
  public string Asset,Format;public long From,To,Late;public bool Origin,Cut;public Dictionary<string,double> Owners=new Dictionary<string,double>();public List<string> Mints=new List<string>(),Positions=new List<string>();public List<LpMove> Moves=new List<LpMove>();public int Adds,Removes;public DateTime Touched;
  [ScriptIgnore] public bool Started{get{return To>0;}}
 }

 public sealed class LpLock {public string Locker;public double Units;public DateTime? Until;public string Note;}
 public sealed class LiquidityAudit {
  public string Format,Reason,Owner,OwnerKind;public AskIssue Issue;public bool Ok;public long Block;public ChainStamp Stamp;public PoolShape Shape;
  public double Supply,Burned,Locked,LockedUnproven,Wallets,Contracts,Unknown;public double? Largest,Creator,Removed;public int Adds,Removes,Positions;public bool Whole,CreatorAsked;public List<LpLock> Locks=new List<LpLock>();public string Checked;
  public double Coverage{get{return Supply>0?Math.Max(0,Math.Min(1,1-Unknown/Supply)):0;}}
  public double? Pct(double units){return Supply>0?(double?)Math.Max(0,Math.Min(100,100*units/Supply)):null;}
  public DateTime? NextUnlock{get{var l=Locks.Where(x=>x.Until.HasValue).OrderBy(x=>x.Until).FirstOrDefault();return l==null?null:l.Until;}}
 }

 public static class LpReader {
  public const string Rules="lp-2",Zero="0x0000000000000000000000000000000000000000",Dead="0x000000000000000000000000000000000000dead";
  // Addresses published by the projects and used by DefiLlama to count what they hold (DefiLlama-Adapters: projects/pinksale and projects/unicrypt).
  public const string PinkV1="0x7ee058420e5937496f5a2096f04caa7721cf70cc",PinkV2="0x407993575c91ce7643a4d4ccacc9a98c36ee1bbe",Uncx="0xc765bddb93b0d1c1a88282ba0fa6b2d00e3e0c83";
  static readonly string[] Lockers={PinkV1,PinkV2,Uncx};
  // The contracts that hold the V3 positions: PancakeSwap and Uniswap (developers.uniswap.org, V3 on BNB).
  static readonly string[] Managers={"0x46a15b0b27311cedf172ab29e4f4766fbe7f4364","0x7b8a01b39d58278b5de7e48c8449c9f4f5170613"};
  // The free nodes answer about 9,500 blocks of events and 128 blocks of state, and count every question. So the balances come from the events of the LP,
  // and only the ones that decide the result are read again on the chain.
  public const int Pieces=6,Each=20,MostBlocks=9000,MostChecked=4,MostCode=3,MostMints=6,NearHead=40;public const double WorthCode=5;static readonly DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
  public static void Register(){string from="DefiLlama-Adapters";AddressBook.Add(AddressKind.Locker,PinkV1,"PinkLock v1",from+", projects/pinksale");AddressBook.Add(AddressKind.Locker,PinkV2,"PinkLock v2",from+", projects/pinksale");AddressBook.Add(AddressKind.Locker,Uncx,"UNCX (PancakeSwap V2)",from+", projects/unicrypt");foreach(var m in Managers)AddressBook.Add(AddressKind.Contract,m,"Posições V3",from+", projects/team-finance");}

  // Where the history of a pool should begin: a little before its creation when the age is known, and never more than a limit.
  public static long FirstBlock(long head,double? ageMinutes){double back=ageMinutes>=0?Math.Min(MostBlocks,ageMinutes.Value*60/BlockPace.Seconds*1.1+400):MostBlocks;return Math.Max(1,head-(long)back);}

  public static LiquidityAudit Read(AssetKey a,LpLedger ledger,IEnumerable<string> related,double? ageMinutes,StudyPriority priority){
   var x=new LiquidityAudit();var p=x.Shape=PoolReader.Of(a,Studies.Liquidity,priority);if(!p.Ok){x.Issue=p.Issue!=null?AskIssue.Unsupported:p.Fault;x.Reason=p.Reason;x.Format=p.Issue!=null?"sem leitura":null;return x;}
   x.Format=p.Format;ledger.Asset=a.ToString();ledger.Format=p.Format;var creators=(related??new string[0]).Where(PublicApi.IsAddress).Select(c=>c.ToLowerInvariant()).Distinct().Take(6).ToArray();x.CreatorAsked=creators.Length>0;
   var head=Ask(x,priority,null,ChainAsk.Call(p.Pair,p.Concentrated?"0x1a686502":"0x18160ddd"));if(head==null)return x;
   if(!History(x,p,ledger,priority,ageMinutes))return x;return p.Concentrated?ReadV3(x,p,ledger,creators,priority):ReadV2(x,p,ledger,creators,priority);
  }
  static LiquidityAudit Fail(LiquidityAudit x,AskIssue issue,string why){x.Issue=issue==AskIssue.None?AskIssue.Transient:issue;x.Reason=why??"falha na consulta";x.Ok=false;return x;}
  // Every reading after the first one is about the same block, so that the parts add up.
  static object[] Ask(LiquidityAudit x,StudyPriority priority,long? block,params ChainAsk[] asks){
   var all=new List<object>();for(int i=0;i<asks.Length;i+=Each){var some=asks.Skip(i).Take(Each).ToArray();var r=SpareChain.Now.Read(new ChainRequest{Study=Studies.Liquidity,Priority=priority,Block=block,Asks=some});if(!r.Ok||!block.HasValue&&!r.Block.HasValue){Fail(x,r.Issue,r.Why);return null;}BlockPace.See(r);if(!block.HasValue){block=x.Block=r.Block.Value;x.Stamp=r.Stamp;}for(int j=0;j<some.Length;j++)all.Add(PoolReader.At(r.Values,j));}
   return all.ToArray();
  }
  static bool History(LiquidityAudit x,PoolShape p,LpLedger l,StudyPriority priority,double? age){
   if(!l.Started){l.From=FirstBlock(x.Block,age);l.To=l.From-1;}else if(x.Block-l.To>MostBlocks+500){l.To=x.Block-MostBlocks;l.Cut=true;} // the events in the middle can no longer be read
   var topics=new object[]{p.Concentrated?new[]{SwapCodec.MintV3,SwapCodec.BurnV3,SwapCodec.StartV3}:new[]{SwapCodec.Transfer,SwapCodec.MintV2,SwapCodec.BurnV2}};
   for(int i=0;i<Pieces&&l.To<x.Block;i++){
    var r=SpareChain.Now.Logs(new LogRequest{Study=Studies.Liquidity,Address=p.Pair,Priority=priority,From=l.To+1,To=x.Block,Topics=topics});
    if(!r.Ok||r.To<=l.To){if(l.Started&&l.To>=l.From)break;Fail(x,r.Issue,r.Why);return false;}
    foreach(var e in r.Rows)Note(p,l,e);l.To=r.To;
   }
   return true;
  }
  // V2: a Transfer from the zero address creates LP, and one from the pair to the zero address destroys it (a removal). V3: only events with liquidity count,
  // because a Burn of zero is how the fees are collected.
  static void Note(PoolShape p,LpLedger l,ChainLog e){
   if(p.Concentrated){if(SwapCodec.Is(e,SwapCodec.StartV3)){l.Origin=true;return;}bool add=SwapCodec.Is(e,SwapCodec.MintV3);double? units=ChainWord.Number(e.Data,add?1:0);if(!(units>0))return;if(add){l.Adds++;Add(l.Mints,e.Tx,LpLedger.MostPositions,l);}else l.Removes++;Move(l,e,!add,units.Value);return;}
   if(SwapCodec.Is(e,SwapCodec.MintV2)){l.Adds++;return;}if(SwapCodec.Is(e,SwapCodec.BurnV2)){l.Removes++;return;}if(!SwapCodec.Is(e,SwapCodec.Transfer)||e.Topics.Length<3)return;
   string from=ChainWord.Address(e.Topics[1]),to=ChainWord.Address(e.Topics[2]);double? n=ChainWord.Number(e.Data);if(from==null||to==null||!(n>0))return;
   if(from==Zero&&to==Zero){l.Origin=true;return;} // the first LP ever, 1000 units that nobody can take
   if(from==Zero)Move(l,e,false,n.Value);else if(from!=p.Pair)Own(l,from,-n.Value);if(from==p.Pair&&to==Zero)Move(l,e,true,n.Value);else if(to!=p.Pair)Own(l,to,n.Value);
  }
  static void Own(LpLedger l,string who,double units){double had;if(!l.Owners.TryGetValue(who,out had)&&l.Owners.Count>=LpLedger.MostOwners){l.Cut=true;return;}had+=units;if(Math.Abs(had)<1)l.Owners.Remove(who);else l.Owners[who]=had;}
  static void Add(List<string> list,string v,int most,LpLedger l){if(list.Contains(v))return;if(list.Count>=most){l.Cut=true;return;}list.Add(v);}
  static void Move(LpLedger l,ChainLog e,bool outside,double units){l.Moves.Add(new LpMove{Block=e.Block,Tx=e.Tx,Out=outside,Units=units});if(l.Moves.Count>LpLedger.MostMoves)l.Moves.RemoveAt(0);}
  // How much of the LP was removed in the period read, walking back from what exists now. New liquidity that enters later does not hide an old removal.
  internal static double? RemovedPct(IEnumerable<LpMove> moves,double now){double after=now,stay=1;foreach(var m in moves.Reverse()){double before=m.Out?after+m.Units:after-m.Units;if(m.Out&&before>0)stay*=after/before;after=Math.Max(0,before);}return 100*(1-Math.Max(0,Math.Min(1,stay)));}

  static LiquidityAudit ReadV2(LiquidityAudit x,PoolShape p,LpLedger l,string[] creators,StudyPriority priority){
   // With the whole history, who never received LP has none, and does not need a question.
   // The events come from another node, which may be a few blocks behind. The sum of the balances tells below if something is missing.
   bool whole=Full(x,l);Func<string,double> told=w=>{double u;return l.Owners.TryGetValue(w,out u)?u:0;};
   var who=new[]{Zero,Dead}.Concat(Lockers.Where(k=>!whole||told(k)>0)).Concat(creators.Where(c=>!whole||told(c)>0)).Concat(l.Owners.Where(o=>o.Value>0).OrderByDescending(o=>o.Value).Select(o=>o.Key).Where(o=>o!=Zero&&o!=Dead&&!Lockers.Contains(o)).Take(MostChecked)).Distinct().ToArray();
   var v=Ask(x,priority,x.Block,new[]{ChainAsk.Call(p.Pair,"0x18160ddd")}.Concat(who.Select(w=>ChainAsk.Call(p.Pair,"0x70a08231"+ChainWord.Pad(w)))).ToArray());if(v==null)return x;
   double? supply=ChainWord.Number(v[0]);if(!supply.HasValue)return Fail(x,AskIssue.Transient,"total de LP desconhecido");
   // After everything is removed, only the first 1000 units stay, at the zero address. That is an empty pool, not a pool with all of its LP burned.
   if(!(supply>1000)){x.Ok=true;x.Supply=0;x.Whole=true;Moves(x,l,0);return x;}
   x.Supply=supply.Value;var held=whole?l.Owners.Where(o=>o.Value>0).ToDictionary(o=>o.Key,o=>o.Value):new Dictionary<string,double>();foreach(var k in new[]{Zero,Dead}.Concat(Lockers).Concat(creators))if(!held.ContainsKey(k)&&whole)held[k]=0;
   for(int i=0;i<who.Length;i++){double? b=ChainWord.Number(v[1+i]);if(!b.HasValue)return Fail(x,AskIssue.Transient,"saldo de LP sem resposta");held[who[i]]=b.Value;}
   // Balances that do not fit in the total mean that the events do not tell the whole story: only what was read on the chain stays.
   if(held.Values.Sum()>x.Supply*1.000001){l.Cut=true;held=who.ToDictionary(w=>w,w=>held[w]);foreach(var k in Lockers.Concat(creators))if(!held.ContainsKey(k))return Fail(x,AskIssue.Transient,"os saldos de LP não fecham com o total");}
   if(whole&&Math.Abs(held.Values.Sum()-x.Supply)>x.Supply*.001){l.Late=x.Block;foreach(var c in creators)if(!who.Contains(c))x.CreatorAsked=false;}
   x.Burned=held[Zero]+held[Dead];if(x.CreatorAsked)x.Creator=x.Pct(creators.Sum(c=>held[c]));if(!Locks(x,p,held,priority))return x;
   var owners=held.Where(h=>h.Value>0&&!Lockers.Contains(h.Key)&&h.Key!=Zero&&h.Key!=Dead).OrderByDescending(h=>h.Value).ToArray();
   if(!Owners(x,owners,priority))return x;x.Unknown=Math.Max(0,x.Supply-held.Values.Sum());if(x.Unknown<x.Supply*1e-9)x.Unknown=0;Moves(x,l,x.Supply);x.Ok=true;return x;
  }
  static bool Full(LiquidityAudit x,LpLedger l){return l.Origin&&!l.Cut&&l.To>=x.Block-NearHead;}
  // Full is enough to know whom to ask about the balances, which are read on the chain and must fit in the total. That nothing was removed is another thing: it needs every block.
  static void Moves(LiquidityAudit x,LpLedger l,double now){x.Adds=l.Adds;x.Removes=l.Removes;x.Whole=Full(x,l)&&l.To>=x.Block&&l.Late!=x.Block;x.Removed=l.Removes==0&&l.To<x.Block?null:RemovedPct(l.Moves,now);}
  // A wallet can take its LP. A contract that nobody identified may be another locker, a farm or a disguise, so it is neither free nor locked.
  static bool Owners(LiquidityAudit x,KeyValuePair<string,double>[] owners,StudyPriority priority){
   if(owners.Length==0)return true;var big=owners.Where(o=>x.Pct(o.Value)>=WorthCode).Take(MostCode).ToArray();var code=big.Length==0?new object[0]:Ask(x,priority,x.Block,big.Select(o=>ChainAsk.Code(o.Key)).ToArray());if(code==null)return false;
   for(int i=0;i<big.Length;i++){string c=code[i] as string;string kind=c==null?null:IsWallet(c)?"carteira":"contrato não identificado";if(kind=="carteira")x.Wallets+=big[i].Value;else x.Contracts+=big[i].Value;if(i==0){x.Largest=x.Pct(big[0].Value);x.Owner=big[0].Key;x.OwnerKind=kind??"tipo desconhecido";}}
   double small=owners.Skip(big.Length).Sum(o=>o.Value);x.Contracts+=small;if(!x.Largest.HasValue){x.Largest=x.Pct(owners[0].Value);x.Owner=owners[0].Key;x.OwnerKind="tipo não verificado";}return true;
  }
  // EIP-7702: a wallet that delegated has a code of 23 bytes that begins with ef0100, and its owner still signs.
  internal static bool IsWallet(string code){return code=="0x"||code.Length==48&&code.StartsWith("0xef0100",StringComparison.OrdinalIgnoreCase);}

  // The balance of a locker proves who holds the LP. Only the record of the lock proves until when, and a lock whose date passed is free again.
  static bool Locks(LiquidityAudit x,PoolShape p,Dictionary<string,double> held,StudyPriority priority){
   DateTime now=BlockPace.Timely(x.Stamp)?x.Stamp.BlockAt.Value:DateTime.MinValue;
   foreach(var locker in Lockers){
    double all=held[locker];if(!(all>0))continue;string name=AddressBook.Of(locker)==null?locker:AddressBook.Of(locker).Name;double proven=0,ended=0;double? count=null;
    if(locker!=PinkV1){var c=Ask(x,priority,x.Block,ChainAsk.Call(locker,(locker==Uncx?"0x1f2a1d2f":"0xe3676f88")+ChainWord.Pad(p.Pair)));if(c==null)return false;count=ChainWord.Number(c[0]);}
    if(count>=1&&count<=1000&&now!=DateTime.MinValue){
     int n=(int)Math.Min(count.Value,8);var asks=locker==Uncx?Enumerable.Range(0,n).Select(i=>ChainAsk.Call(Uncx,"0xccebfa3f"+ChainWord.Pad(p.Pair)+ChainWord.Pad(i))).ToArray():new[]{ChainAsk.Call(PinkV2,"0x332f26d7"+ChainWord.Pad(p.Pair)+ChainWord.Pad(0)+ChainWord.Pad(n-1))};
     var v=Ask(x,priority,x.Block,asks);if(v==null)return false;
     foreach(var k in locker==Uncx?v.Select(ReadUncx).Where(k=>k!=null).ToList():ReadPink(v[0],p.Pair)){k.Locker=name;double free=Released(k,now);if(k.Units-free>0){proven+=k.Units-free;x.Locks.Add(k);}ended+=free;}
     // The records must fit in what the locker really holds. If they do not, the format is another one and no date is believed.
     if(proven+ended>all*1.000001){x.Locks.RemoveAll(k=>k.Locker==name);proven=ended=0;}
    }
    x.Locked+=proven;x.Wallets+=ended;double rest=Math.Max(0,all-proven-ended);if(rest>x.Supply*1e-9){x.LockedUnproven+=rest;x.Locks.Add(new LpLock{Locker=name,Units=rest,Note="vencimento não verificado"});}
   }
   return true;
  }
  static DateTime? Date(double? s){return s>=1577836800&&s<=253402300799.0?(DateTime?)Epoch.AddSeconds(s.Value):null;}
  static readonly DateTime Never=new DateTime(9999,12,31,0,0,0,DateTimeKind.Utc);
  // UNCX tokenLocks: lockDate, amount, initialAmount, unlockDate, lockID, owner. A date in thousandths or another order of fields does not pass.
  internal static LpLock ReadUncx(object v){
   if(ChainWord.Count(v)!=6||ChainWord.Address(v,5)==null)return null;double? amount=ChainWord.Number(v,1),first=ChainWord.Number(v,2);var made=Date(ChainWord.Number(v,0));double? until=ChainWord.Number(v,3);var end=Date(until);
   return made.HasValue&&end.HasValue&&end>made&&amount>0&&amount<=first?new LpLock{Units=amount.Value,Until=end}:null;
  }
  // PinkLock v2 getLocksForToken: a list of (id, token, owner, amount, lockDate, tgeDate, tgeBps, cycle, cycleBps, unlockedAmount, description).
  internal static List<LpLock> ReadPink(object v,string pair){
   var list=new List<LpLock>();int words=ChainWord.Count(v);double? start=ChainWord.Number(v,0),count=ChainWord.Number(v,1);if(start!=32||!(count>=1&&count<=20))return list;
   for(int i=0;i<(int)count;i++){
    double? off=ChainWord.Number(v,2+i);if(!(off>=0)||off%32!=0||off/32+2+10>words)return new List<LpLock>();int at=2+(int)(off.Value/32);if(ChainWord.Address(v,at+1)!=pair)return new List<LpLock>();
    double? amount=ChainWord.Number(v,at+3),bps=ChainWord.Number(v,at+6),cycle=ChainWord.Number(v,at+7),step=ChainWord.Number(v,at+8),taken=ChainWord.Number(v,at+9);var end=Date(ChainWord.Number(v,at+5));
    if(!end.HasValue||!(bps<=10000)||!(step<=10000)||!(taken<=amount))return new List<LpLock>();if(amount-taken>0)list.Add(new LpLock{Units=amount.Value-taken.Value,Until=end,Note=cycle>0?"parcelas:"+string.Join("/",new[]{amount.Value,bps.Value,cycle.Value,step.Value,taken.Value}.Select(n=>n.ToString("R",CultureInfo.InvariantCulture))):null});
   }return list;
  }
  // What the owner of the lock can already take at that moment.
  internal static double Released(LpLock k,DateTime now){
   if(!k.Until.HasValue||now<k.Until)return 0;if(k.Note==null||!k.Note.StartsWith("parcelas:",StringComparison.Ordinal))return k.Units;
   var n=k.Note.Substring(9).Split('/').Select(s=>double.Parse(s,CultureInfo.InvariantCulture)).ToArray();double done=n[0]*n[1]/10000+Math.Floor((now-k.Until.Value).TotalSeconds/n[2])*n[0]*n[3]/10000;return Math.Max(0,Math.Min(k.Units,done-n[4]));
  }

  // V3. Each position belongs to whoever owns its NFT, and only the ones around the current price hold the market now.
  static LiquidityAudit ReadV3(LiquidityAudit x,PoolShape p,LpLedger l,string[] creators,StudyPriority priority){
   var fresh=l.Mints.Where(t=>!t.StartsWith("ok:",StringComparison.Ordinal)).Take(MostMints).ToArray();
   if(fresh.Length>0){
    var receipts=Ask(x,priority,x.Block,fresh.Select(ChainAsk.Receipt).ToArray());if(receipts==null)return x;
    for(int i=0;i<fresh.Length;i++){var ids=PositionIds(receipts[i]);if(ids==null)continue;foreach(var id in ids)Add(l.Positions,id,LpLedger.MostPositions,l);l.Mints[l.Mints.IndexOf(fresh[i])]="ok:"+fresh[i];}
   }
   var v=Ask(x,priority,x.Block,new[]{ChainAsk.Call(p.Pair,"0x1a686502"),ChainAsk.Call(p.Pair,"0x3850c7bd")}.Concat(l.Positions.SelectMany(id=>{var q=id.Split('|');return new[]{ChainAsk.Call(q[0],"0x99fbab88"+q[1].Substring(2)),ChainAsk.Call(q[0],"0x6352211e"+q[1].Substring(2))};})).ToArray());if(v==null)return x;
   double? active=ChainWord.Number(v[0]),tick=ChainWord.Signed(v[1],1);if(!active.HasValue||!tick.HasValue)return Fail(x,AskIssue.Transient,"liquidez ativa desconhecida");
   x.Supply=active.Value;var held=new Dictionary<string,double>();
   for(int i=0;i<l.Positions.Count;i++){
    object row=v[2+2*i];string owner=ChainWord.Address(v[3+2*i]);if(ChainWord.Count(row)<12)continue;string t0=ChainWord.Address(row,2),t1=ChainWord.Address(row,3);if(t0!=(p.First?p.Address:p.Quote)||t1!=(p.First?p.Quote:p.Address))continue;
    double low=ChainWord.Signed(row,5).Value,high=ChainWord.Signed(row,6).Value,units=ChainWord.Number(row,7).Value;if(!(units>0)||tick<low||tick>=high||owner==null)continue;x.Positions++;double had;held.TryGetValue(owner,out had);held[owner]=had+units;
   }
   double found=held.Values.Sum();if(found>x.Supply*1.0001)return Fail(x,AskIssue.Transient,"as posições não fecham com a liquidez do pool");if(!(x.Supply>0)){x.Ok=true;Moves(x,l,0);return x;}
   x.Burned=held.Where(h=>MultiEvidence.BurnAddress(h.Key)).Sum(h=>h.Value);
   foreach(var h in held.Where(h=>AddressBook.KindOf(h.Key)==AddressKind.Locker)){x.LockedUnproven+=h.Value;x.Locks.Add(new LpLock{Locker=AddressBook.Of(h.Key).Name,Units=h.Value,Note="vencimento não verificado"});}
   if(x.CreatorAsked)x.Creator=x.Pct(held.Where(h=>creators.Contains(h.Key)).Sum(h=>h.Value));
   if(!Owners(x,held.Where(h=>!MultiEvidence.BurnAddress(h.Key)&&AddressBook.KindOf(h.Key)!=AddressKind.Locker).OrderByDescending(h=>h.Value).ToArray(),priority))return x;
   x.Unknown=Math.Max(0,x.Supply-found);if(x.Unknown<x.Supply*1e-9)x.Unknown=0;Moves(x,l,x.Supply);x.Ok=true;return x;
  }
  // The positions that one transaction created or increased: "manager|0xid". Null = the receipt did not come, and it is asked again.
  internal static List<string> PositionIds(object receipt){
   var d=receipt as Dictionary<string,object>;object logs;if(d==null||!d.TryGetValue("logs",out logs)||!(logs is System.Collections.IEnumerable))return null;var list=new List<string>();
   foreach(var row in (System.Collections.IEnumerable)logs){string from=(ChainWord.Field(row,"address")??"").ToLowerInvariant();object t;var r=row as Dictionary<string,object>;if(r==null||!Managers.Contains(from)||!r.TryGetValue("topics",out t))continue;var topics=((System.Collections.IEnumerable)t).Cast<object>().Select(o=>o as string).ToArray();if(topics.Length>=2&&string.Equals(topics[0],SwapCodec.Increase,StringComparison.OrdinalIgnoreCase)&&ChainWord.Count(topics[1])==1)list.Add(from+"|"+topics[1].ToLowerInvariant());}
   return list.Distinct().ToList();
  }

  // ---- What the audit says, in the shared format
  public static readonly string[] Keys={"lp_bloqueada_pct","lp_queimada_pct","lp_livre_pct","lp_contrato_desconhecido_pct","lp_sem_dono_pct","lp_maior_dono_pct","lp_criador_pct","lp_bloqueador","lp_desbloqueio_utc","lp_removida_pct","lp_remocoes_n","lp_adicoes_n"};
  public static List<StudyReading> Readings(LiquidityAudit x){
   var list=new List<StudyReading>();const string source="BNB Chain";DateTime? at=x.Stamp==null?null:x.Stamp.BlockAt;
   if(x.Format!=null)list.Add(new StudyReading{Key="lp_formato",State=x.Issue==AskIssue.Unsupported?ReadingState.Estimated:ReadingState.Proven,Block=x.Block,Text=x.Format,Source=source,Trust=Trust.High,Limits=x.Issue==AskIssue.Unsupported?x.Reason:x.Shape.Note,Rules=Rules});
   if(!x.Ok){var state=x.Issue==AskIssue.Off?ReadingState.NotAsked:x.Issue==AskIssue.Unsupported?ReadingState.Unknown:ReadingState.Failed;if(x.Format==null)list.Add(StudyReading.Missing("lp_formato",x.Reason,state,source));list.AddRange(Keys.Select(k=>StudyReading.Missing(k,x.Reason,state,source)));foreach(var r in list)r.Rules=Rules;return list;}
   Action<string,double?,string,string,string> put=(key,value,text,limits,why)=>list.Add(value.HasValue||text!=null?new StudyReading{Key=key,State=ReadingState.Proven,Value=value,Text=text,Source=source,Block=x.Block,BlockAt=at,Coverage=x.Coverage,Trust=x.Coverage>=.99&&x.Shape.Factory!=null?Trust.High:x.Coverage>=.8?Trust.Medium:Trust.Low,Limits=limits,Rules=Rules}:new StudyReading{Key=key,State=ReadingState.Unknown,Why=why,Source=source,Rules=Rules});
   string range=x.Shape.Concentrated?"só a liquidez na faixa do preço atual":null,gone="o pool não tem LP neste bloco";bool none=!(x.Supply>0);
   if(none)foreach(var k in Keys.Take(9))put(k,null,null,null,gone);
   else{
    put("lp_bloqueada_pct",x.Pct(x.Locked),null,x.LockedUnproven>0?"mais "+x.Pct(x.LockedUnproven).Value.ToString("0.#",CultureInfo.InvariantCulture)+"% em bloqueador conhecido, com vencimento não verificado":x.Contracts>0?"um contrato não identificado pode ser outro bloqueador":range,null);
    put("lp_queimada_pct",x.Pct(x.Burned),null,range,null);put("lp_livre_pct",x.Pct(x.Wallets),null,x.Unknown>0?"no mínimo: parte dos donos não foi encontrada":range,null);
    put("lp_contrato_desconhecido_pct",x.Pct(x.Contracts),null,"contrato ou dono pequeno que ninguém identificou",null);put("lp_sem_dono_pct",x.Pct(x.Unknown),null,range,null);
    put("lp_maior_dono_pct",x.Largest??(x.Unknown>0?null:(double?)0),null,x.Owner==null?"nenhum dono fora de queima e bloqueio":x.OwnerKind,"dono não encontrado");put("lp_criador_pct",x.Creator,null,range,x.CreatorAsked?"saldo do criador sem resposta":"criador desconhecido");
    put("lp_bloqueador",null,x.Locks.Count==0?null:string.Join(", ",x.Locks.Select(k=>k.Locker).Distinct()),null,"nenhum bloqueador conhecido tem LP deste pool");var next=x.NextUnlock;
    put("lp_desbloqueio_utc",null,next.HasValue?next.Value.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture):null,"o primeiro vencimento",x.Locks.Count==0?"sem bloqueio conhecido":"vencimento não verificado");
   }
   string period=x.Whole?null:"só o período lido, que não chega à criação do pool ou ao bloco atual";
   Action<string,double?> move=(key,value)=>{put(key,value,null,x.Shape.Concentrated&&key=="lp_removida_pct"?"unidades de liquidez somadas entre faixas de preço":period,"histórico incompleto");var r=list[list.Count-1];if(!r.Has)return;r.Coverage=x.Whole?1:.5;if(r.Trust==Trust.Low||!x.Whole)r.Trust=Trust.Medium;if(x.Shape.Concentrated&&key=="lp_removida_pct")r.State=ReadingState.Estimated;};
   move("lp_removida_pct",x.Removed);move("lp_remocoes_n",x.Removes);move("lp_adicoes_n",x.Adds);return list;
  }
 }
}
