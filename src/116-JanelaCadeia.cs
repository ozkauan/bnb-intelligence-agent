using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Which markets are read, and in what order. It only keeps lists: no network, no disk, no window. Every candidate that is not read leaves a count and a reason.
 public sealed class WalletQueue {
  public const int Limit=200,NewEverySeconds=45,WaitMinutes=10,Active=8,PositionSeconds=120,HourQuestions=400,KeepHours=24;public static readonly int[] FollowMinutes={15,60};
  readonly object gate=new object();readonly List<ChainCandidate> waiting=new List<ChainCandidate>();readonly Dictionary<string,DateTime> known=new Dictionary<string,DateTime>(StringComparer.Ordinal);readonly HashSet<string> skipped=new HashSet<string>(StringComparer.Ordinal);DateTime lastNew;ChainCandidate reading;
  readonly Queue<KeyValuePair<DateTime,int>> spent=new Queue<KeyValuePair<DateTime,int>>();public int Seen,NoRoom,Expired;
  // The access has 20,000 questions a day for every study. This one begins nothing new after 400 in an hour, except for an open position.
  public void Spend(int n,DateTime now){if(n>0)lock(gate)spent.Enqueue(new KeyValuePair<DateTime,int>(now,n));}
  public int LastHour(DateTime now){lock(gate){while(spent.Count>0&&(now-spent.Peek().Key>TimeSpan.FromHours(1)||spent.Peek().Key>now))spent.Dequeue();return spent.Sum(x=>x.Value);}}
  public int Waiting{get{lock(gate)return waiting.Count;}}
  static int Rank(ChainCandidate c){return c.Priority==StudyPriority.Position?3:c.Why=="aprovado"?2:Near(c)?1:0;}
  // A pool older than what the free nodes keep can only have its concentration read.
  static bool Near(ChainCandidate c){return c.PoolMinutes<ChainCollector.Reach*ChainAnalysis.BlockSeconds/60-5;}
  public bool Offer(ChainCandidate c,DateTime now){
   string key=c.Asset.ToString();
   lock(gate){
    var old=reading!=null&&reading.Asset.ToString()==key?reading:waiting.FirstOrDefault(x=>x.Asset.ToString()==key);if(old!=null){if(Rank(c)>Rank(old)){old.Priority=c.Priority;old.Why=c.Why;old.EntryAt=c.EntryAt??old.EntryAt;old.NotBefore=DateTime.MinValue;}return false;}
    DateTime at;if(known.TryGetValue(key,out at)&&(now-at<TimeSpan.FromHours(KeepHours)&&c.Priority!=StudyPriority.Position||now-at<TimeSpan.FromMinutes(10)))return false;
    // The engine judges the same token many times. One that lost its turn is counted once and comes back only with a better reason.
    if(skipped.Contains(key)){if(Rank(c)<2)return false;skipped.Remove(key);}else Seen++;
    if(waiting.Count>=Limit){var worst=waiting.OrderBy(Rank).ThenBy(x=>x.At).First();NoRoom++;if(Rank(worst)>=Rank(c)){Skip(c);return false;}waiting.Remove(worst);Skip(worst);}waiting.Add(c);return true;
   }
  }
  void Skip(ChainCandidate c){if(skipped.Count>20000)skipped.Clear();skipped.Add(c.Asset.ToString());}
  public bool Knows(string key){lock(gate)return known.ContainsKey(key)||reading!=null&&reading.Asset.ToString()==key||waiting.Any(x=>x.Asset.ToString()==key);}
  public void Learned(string key,DateTime at){lock(gate){reading=null;known[key]=at;if(known.Count>5000)foreach(var k in known.OrderBy(x=>x.Value).Select(x=>x.Key).Take(500).ToArray())known.Remove(k);}}
  public ChainCandidate Next(DateTime now){
   lock(gate){
    foreach(var x in waiting.Where(x=>x.Priority!=StudyPriority.Position&&x.Progress==null&&now-x.At>TimeSpan.FromMinutes(WaitMinutes)).ToArray()){waiting.Remove(x);Skip(x);Expired++;}
    // One dossier that began ends before another begins, unless a position needs one.
    bool begun=waiting.Any(x=>x.Progress!=null&&x.Priority!=StudyPriority.Position);var c=waiting.Where(x=>x.NotBefore<=now&&(x.Priority==StudyPriority.Position||x.Progress!=null||!begun&&now-lastNew>=TimeSpan.FromSeconds(NewEverySeconds)&&LastHour(now)<HourQuestions)).OrderByDescending(x=>x.Priority==StudyPriority.Position).ThenByDescending(x=>x.Progress!=null).ThenByDescending(Rank).ThenByDescending(x=>x.At).FirstOrDefault();
    if(c==null)return null;waiting.Remove(c);reading=c;if(c.Priority!=StudyPriority.Position&&c.Progress==null)lastNew=now;return c;
   }
  }
  // It goes on from where it stopped. A lack of room is asked again soon; a fault waits more each time. The collector itself gives up after some minutes.
  public void Again(ChainCandidate c,bool quiet,DateTime now){lock(gate){reading=null;c.NotBefore=now.AddSeconds(quiet?10:Math.Min(120,15*Math.Pow(2,c.Faults++)));waiting.Add(c);}}
 }

 public sealed class WalletRecord {public string At="",Ca="",Pair="",Dex="",Symbol="",State="",Why="",Reason="";public int Requests,Moves,Follows;public List<StudyReading> Rows=new List<StudyReading>();}

 // The study inside the program, off until Kauan turns it on. It listens to what the program did, reads the chain through the spare access and writes in the board.
 public partial class MainForm {
  readonly WalletQueue walletQueue=new WalletQueue();readonly Dictionary<string,ChainDossier> walletActive=new Dictionary<string,ChainDossier>(StringComparer.Ordinal);readonly Dictionary<string,int> walletStates=new Dictionary<string,int>();readonly FateWatch fateWatch=new FateWatch();
  struct QuoteNote {public string Address,Key;public AssetKey Asset;public double? Liquidity,Volume,Trades;public bool Frozen;public DateTime At;public double Clock;}struct CreatorNote {public AssetKey Asset;public string Creator;}
  readonly List<QuoteNote> walletQuotes=new List<QuoteNote>();readonly List<CreatorNote> walletCreators=new List<CreatorNote>();readonly Dictionary<string,DateTime> walletPast=new Dictionary<string,DateTime>(StringComparer.Ordinal);readonly Dictionary<string,long> walletNext=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
  static readonly Stopwatch walletClock=Stopwatch.StartNew();AddressMemory walletMemory;bool walletBusy,walletReady,walletHearing;DateTime walletSaved,walletLaunch;internal Task walletTask;int walletRequests,walletFaults,walletLaunches,walletLost;string walletGap,walletFolder;double walletMs;
  bool WalletOn{get{return Studies.On(Studies.Buyers)||Studies.On(Studies.Creators);}}
  internal const long WalletBytes=80L*1024*1024;const string WalletFiles="dossies-*.ndjson";

  partial void WalletStart(){ChainPlaces.Register();}
  partial void WalletTick(DateTime now){
   if(!WalletOn){if(walletHearing){Moments.Silence("carteiras");walletHearing=false;lock(walletQuotes)walletQuotes.Clear();lock(walletCreators)walletCreators.Clear();}return;}
   if(!walletHearing){walletHearing=true;Moments.Listen("carteiras",HearWallets);}if(walletBusy||storageFault)return;walletBusy=true;walletTask=WalletWork(now);
  }
  partial void WalletClose(){if(walletHearing)Moments.Silence("carteiras");walletHearing=false;var m=walletMemory;if(m!=null)m.Save();}

  // Runs inside the program: it only takes notes.
  void HearWallets(Moment m){
   if(!PublicApi.IsAddress(m.Address))return;var t=m.Token;
   if(m.Kind==MomentKind.Quote){if(t==null||!Studies.On(Studies.Creators))return;lock(walletQuotes)if(walletQuotes.Count<3000)walletQuotes.Add(new QuoteNote{Address=m.Address,Asset=AssetKey.Of(t),Liquidity=t.Liquidity,Volume=t.Volume,Trades=t.Buys+t.Sells,Frozen=t.Frozen,At=t.Seen,Clock=walletClock.Elapsed.TotalSeconds});else walletLost++;return;}
   if(m.Kind==MomentKind.Order||m.Kind==MomentKind.Exit||t==null||!string.Equals(t.Pair,m.Pair,StringComparison.OrdinalIgnoreCase))return;var asset=AssetKey.Of(t);string creator=t.RecentSecurity&&PublicApi.IsAddress(t.Creator)?t.Creator:"";
   if(Studies.On(Studies.Creators)&&creator!="")lock(walletCreators)if(walletCreators.Count<1000)walletCreators.Add(new CreatorNote{Asset=asset,Creator=creator});
   if(!Studies.On(Studies.Buyers)||!PoolIdentity.Executable(t))return;bool entry=m.Kind==MomentKind.Entry;if(!entry&&walletQueue.Knows(asset.ToString()))return;
   walletQueue.Offer(new ChainCandidate{Asset=asset,Symbol=t.Symbol??"",Creator=creator,Why=entry?"entrada":m.Kind==MomentKind.Decision?"aprovado":"rejeitado",At=m.At,PoolMinutes=t.Age.HasValue?t.Age+Math.Max(0,(m.At-t.Seen).TotalMinutes):null,Priority=entry?StudyPriority.Position:StudyPriority.Background,Holders=t.RecentSecurity?t.HolderRows.ToArray():new string[0],EntryAt=entry?(DateTime?)m.At:null},m.At);
  }

  async Task WalletWork(DateTime now){
   var clock=Stopwatch.StartNew();
   try{
    if(!walletReady){walletFolder=StudyFolder("carteiras");string folderNow=walletFolder;var opened=await Task.Run(()=>{var m=new AddressMemory(folderNow,now);var past=WalletRecords(folderNow,now.AddHours(-WalletQueue.KeepHours));PruneWallets(folderNow,now);return new{Memory=m,Past=past,Next=ReadNext(folderNow)};});if(closing)return;walletMemory=opened.Memory;foreach(var r in opened.Past)RestoreWallet(r,now);foreach(var x in opened.Next)walletNext[x.Key]=x.Value;if(walletMemory.Damaged>0)Log("Memória de endereços: "+walletMemory.Damaged+" linhas danificadas foram ignoradas.");if(walletMemory.Unproven>0)Log("Memória de endereços: "+walletMemory.Unproven+" colapsos antigos sem dois operadores voltaram a desconhecido.");if(walletMemory.Fault!=null)Log("Memória de endereços sem gravação: "+walletMemory.Fault+". O arquivo foi preservado.");HeldWallets(now);walletReady=true;}
    QuoteNote[] quotes;CreatorNote[] creators;lock(walletQuotes){quotes=walletQuotes.ToArray();walletQuotes.Clear();}lock(walletCreators){creators=walletCreators.ToArray();walletCreators.Clear();}
    var memory=walletMemory;await Task.Run(()=>{Fates(memory,quotes,now);foreach(var c in creators){memory.Add(c.Creator,AddressRole.Creator,c.Asset.Address,0,"GoPlus",now);WalletPast(c.Asset,c.Creator,null,null,now);}});
    if(closing)return;var chain=SpareChain.Now;string refusal=chain.Refusal(ChainCollector.Study);
    if(refusal==null){
     if(Studies.On(Studies.Creators)&&now-walletLaunch>=TimeSpan.FromMinutes(5)){walletLaunch=now;await ReadLaunches(chain,now);if(closing)return;}
     if(Studies.On(Studies.Buyers))await NextWallet(chain,now);
    }
    if(closing)return;if(now-walletSaved>TimeSpan.FromMinutes(1)){walletSaved=now;await Task.Run(()=>memory.Save());}
   }catch(Exception e){walletFaults++;DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Estudo de carteiras",e.GetType().Name,DiagnosticsLog.ErrorCode(e));}finally{walletMs+=clock.Elapsed.TotalMilliseconds;walletBusy=false;}
  }
  Dictionary<string,DateTime> WalletPositions(){return books.Values.SelectMany(b=>b.Positions).Where(p=>PublicApi.IsAddress(p.Address)).GroupBy(p=>new AssetKey(p.Address,p.EntryPair,p.EntryDex).ToString()).ToDictionary(g=>g.Key,g=>g.Min(p=>p.Created.Kind==DateTimeKind.Local?p.Created.ToUniversalTime():DateTime.SpecifyKind(p.Created,DateTimeKind.Utc)));}
  // A position that was already open when the study began, or when the program was opened again.
  void HeldWallets(DateTime now){foreach(var p in books.Values.SelectMany(b=>b.Positions).Where(p=>PublicApi.IsAddress(p.Address)&&PublicApi.IsAddress(p.EntryPair)).ToArray()){Token t;tokens.TryGetValue(p.Address,out t);bool same=t!=null&&string.Equals(t.Pair,p.EntryPair,StringComparison.OrdinalIgnoreCase);var asset=new AssetKey(p.Address,p.EntryPair,p.EntryDex);walletQueue.Offer(new ChainCandidate{Asset=asset,Symbol=p.Symbol??"",Creator=same&&t.RecentSecurity?t.Creator??"":"",Why="posição já aberta",At=now,PoolMinutes=same&&t.Age.HasValue?t.Age+Math.Max(0,(now-t.Seen).TotalMinutes):null,Priority=StudyPriority.Position,EntryAt=WalletPositions()[asset.ToString()]},now);}}

  void Spent(int n,DateTime now){walletRequests+=n;walletQueue.Spend(n,now);}
  async Task NextWallet(ISpareChain chain,DateTime now){
   var held=WalletPositions();foreach(var k in walletActive.Keys.Where(k=>!held.ContainsKey(k)&&walletActive[k].Follows>=WalletQueue.FollowMinutes.Length).ToArray())walletActive.Remove(k);
   var due=walletActive.Where(x=>x.Value.NextFollow<=now).OrderByDescending(x=>held.ContainsKey(x.Key)).ThenBy(x=>x.Value.NextFollow).Select(x=>x.Value).FirstOrDefault();
   if(due!=null){
    string key=due.Of.Asset.ToString();DateTime entry;bool position=held.TryGetValue(key,out entry);int before=due.Questions;bool ok=await Task.Run(()=>ChainCollector.Follow(chain,due,position?StudyPriority.Position:StudyPriority.Background,now));Spent(due.Questions-before,now);if(closing)return;
    due.NextFollow=!ok?now.AddSeconds(due.Quiet?15:120):position?now.AddSeconds(WalletQueue.PositionSeconds):due.Follows<WalletQueue.FollowMinutes.Length?due.Of.At.AddMinutes(WalletQueue.FollowMinutes[due.Follows]):DateTime.MaxValue;
    if(ok)await Task.Run(()=>Publish(due,position?(DateTime?)entry:null,now,due.Follows%10==1));return;
   }
   var c=walletQueue.Next(now);if(c==null)return;int asked=c.Progress==null?0:c.Progress.Questions;var d=await Task.Run(()=>ChainCollector.Collect(chain,c,now));Spent(d.Questions-asked,now);if(closing)return;
   if(d.State==DossierState.Retry){if(!d.Quiet)DiagnosticsLog.Write("estudo_carteiras",WalletHeader,WalletCells(d,"espera"));walletQueue.Again(c,d.Quiet,now);return;}
   string asset=c.Asset.ToString();walletQueue.Learned(asset,now);int n;walletStates.TryGetValue(d.State.ToString(),out n);walletStates[d.State.ToString()]=n+1;DateTime opened;bool open=held.TryGetValue(asset,out opened);
   if(d.State==DossierState.Done||d.State==DossierState.Partial){
    if(walletActive.Count>=WalletQueue.Active){var old=walletActive.Where(x=>!held.ContainsKey(x.Key)).OrderBy(x=>x.Value.Of.At).Select(x=>x.Key).FirstOrDefault();if(old!=null)walletActive.Remove(old);}
    if(walletActive.Count<WalletQueue.Active){d.NextFollow=open?now.AddSeconds(WalletQueue.PositionSeconds):c.At.AddMinutes(WalletQueue.FollowMinutes[0]);walletActive[asset]=d;}
   }
   await Task.Run(()=>Publish(d,open?(DateTime?)opened:null,now,true));
  }
  const string WalletHeader="evento,ca,par,token,origem,estado,motivo,consultas,transferencias,inicio,bloco_de,bloco_ate,bloco_saldos,grupos,insiders,snipers,assinantes_lidos,trocas_lidas,origem_bnb_lida,acompanhamentos";
  static object[] WalletCells(ChainDossier d,string what){var f=d.Facts;var r=d.Report;return new object[]{what,f.Token,f.Pair,d.Of.Symbol,d.Of.Why,StateName(d.State),d.Why,d.Questions,f.Moves.Count+f.Later.Count,f.Start==ChainStart.Launch?"criação":f.Start==ChainStart.PoolOpening?"abertura do pool":"não vista",f.From,f.To,f.Head,r==null?null:(int?)r.Groups.Count,r==null?null:(int?)r.Insiders.Count,r==null||r.Missing!=null?null:(int?)r.Snipers,r==null?null:(int?)r.SignersRead,f.SwapsRead,f.FundingRead,d.Follows};}
  internal static string StateName(DossierState s){switch(s){case DossierState.Done:return "completo";case DossierState.Partial:return "parcial";case DossierState.OutOfReach:return "fora do alcance do nó";case DossierState.Retry:return "sem resposta";default:return "falhou";}}

  // In a background task. The memory is asked before it learns from this dossier, so a token never counts itself.
  void Publish(ChainDossier d,DateTime? entry,DateTime now,bool record){
   now=Later(now); // the reading took seconds, and nothing of it was known when it began
   var f=d.Facts;var rows=ChainReadings.Of(d);var memory=walletMemory;bool first=d.Follows==0;
   if(Studies.On(Studies.Creators)){
    var mine=f.Funding.Where(x=>MultiEvidence.AddressEquals(x.Wallet,f.Creator)&&ChainPlaces.People(ChainPlaces.Of(x.Funder,f))&&!Busy(f,x.Funder)).OrderByDescending(x=>x.Block).FirstOrDefault();var snipers=d.Report==null||d.Report.Missing!=null?null:d.Report.Wallets.Where(w=>w.Sniper).Select(w=>w.Address).ToArray();
    rows.AddRange(ChainReadings.Past(memory,f.Token,f.Creator,snipers,mine==null?null:mine.Funder,now));
    if(first){memory.Add(f.Creator,AddressRole.Creator,f.Token,f.From,d.CreatorSource,now);if(mine!=null)memory.Add(mine.Funder,AddressRole.Funder,f.Token,mine.Block,"NodeReal",now);foreach(var a in (snipers??new string[0]).Where(a=>!Busy(f,a)).Take(40))memory.Add(a,AddressRole.Sniper,f.Token,d.Report.StartBlock??0,"BNB Chain",now);if(d.Report!=null)foreach(var x in d.Report.Insiders.Take(20))memory.Add(x.Address,AddressRole.Linked,f.Token,f.From,"BNB Chain",now);}
   }
   if(entry.HasValue)rows.AddRange(ChainReadings.SinceEntry(d,entry.Value));ForensicWallets(d,rows);foreach(var r in rows)ReadingBoard.Put(d.Of.Asset,r);
   if(first||record)DiagnosticsLog.Write("estudo_carteiras",WalletHeader,WalletCells(d,first?"leitura":"acompanhamento"));if(first)GroupsLog(d);
   now=Later(now);if(record)SaveWallet(new WalletRecord{At=History.Text(now),Ca=f.Token,Pair=f.Pair,Dex=d.Of.Asset.Dex,Symbol=d.Of.Symbol,State=StateName(d.State),Why=d.Why,Reason=d.Of.Why,Requests=d.Questions,Moves=f.Moves.Count+f.Later.Count,Follows=d.Follows,Rows=rows.Select(r=>{var x=r.Copy();x.KnownAt=now;return x;}).ToList()});
  }
  partial void ForensicWallets(ChainDossier d,List<StudyReading> rows); // front F of round P1, in the same background task
  static bool Busy(ChainFacts f,string a){long n;return f.Nonces.TryGetValue(a,out n)&&n>=ChainAnalysis.ServiceNonce;}
  static void GroupsLog(ChainDossier d){
   if(d.Report==null)return;int i=0;foreach(var g in d.Report.Groups.Take(20)){i++;DiagnosticsLog.Write("estudo_carteiras_grupos","ca,par,grupo,carteiras,compradoras_iniciais,ligacoes,confianca,com_criador,comprado_pct,restante_pct,vendas_juntas,enderecos",d.Facts.Token,d.Facts.Pair,i,g.Members.Count,g.EarlyBuyers,g.Why,g.Confidence,g.WithCreator,g.BoughtPct,g.HeldPct,g.JointSales,new FullText(string.Join(" ",g.Members.Take(30))));}
   foreach(var x in d.Report.Insiders.Take(20))DiagnosticsLog.Write("estudo_carteiras_insiders","ca,par,endereco,distancia,confianca,motivos,antes_da_compra_pct,saldo_pct,vendido_pct",d.Facts.Token,d.Facts.Pair,x.Address,x.Hops,x.Confidence,string.Join(" | ",x.Reasons),x.PrelaunchPct,x.HeldPct,x.SoldPct);
  }
  void WalletPast(AssetKey asset,string creator,string[] snipers,string funder,DateTime now){
   string key=asset.ToString();lock(walletPast){DateTime at;if(walletPast.TryGetValue(key,out at)&&now-at<TimeSpan.FromMinutes(10))return;if(walletPast.Count>3000)walletPast.Clear();walletPast[key]=now;}
   if(ReadingBoard.Get(asset,"criador")!=null)return; // the dossier knows more than the source
   foreach(var r in ChainReadings.Past(walletMemory,asset.Address,creator,snipers,funder,now))ReadingBoard.Put(asset,r);
  }
  // The program learned something at the end of a reading, never at the beginning of the step that asked for it.
  static DateTime Later(DateTime now){var t=DateTime.UtcNow;return t>now?t:now;}
  // What the source declares is known now, and the hour of the quote is kept apart. The proof of a collapse has its own hour, and it is looked for without a quote: a dead pool may never have another.
  void Fates(AddressMemory memory,QuoteNote[] quotes,DateTime now){
   foreach(var q in quotes)if(memory.Follows(q.Address)){var fate=fateWatch.See(q.Asset.ToString(),q.Liquidity,q.Volume,q.Trades,q.Frozen,q.At,q.Clock);if(fate!=TokenFate.Unknown)memory.Fate(q.Address,fate,"DEX Screener",Later(now),q.At);}
   if(Studies.On(Studies.Creators))foreach(var x in ReadingBoard.Everywhere(AddressMemory.Proof))if(memory.Follows(x.Key.Address))memory.Collapse(x.Key.Address,x.Value,ReadingBoard.Get(x.Key,AddressMemory.FirstSign));
  }
  async Task ReadLaunches(ISpareChain chain,DateTime now){
   var next=new Dictionary<string,long>(walletNext,StringComparer.OrdinalIgnoreCase);string gap=null;int asked=0;string to=walletFolder;var memory=walletMemory;
   var made=await Task.Run(()=>{var rows=ChainCollector.Launches(chain,next,out gap,out asked);var known=Later(now);foreach(var x in rows)memory.Add(x.Creator,AddressRole.Creator,x.Token,x.Block,x.Place,known);try{File.WriteAllLines(Path.Combine(to,"criacoes.txt"),next.Select(x=>x.Key+" "+x.Value.ToString(CultureInfo.InvariantCulture)).ToArray());}catch(IOException){}return rows.Count;});
   foreach(var x in next)walletNext[x.Key]=x.Value;Spent(2*asked,now);walletLaunches+=made;if(gap!=null)walletGap=gap;DiagnosticsLog.Write("estudo_criacoes","criacoes,consultas,lacuna",made,asked,gap);
  }
  static Dictionary<string,long> ReadNext(string at){var d=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);string path=Path.Combine(at,"criacoes.txt");try{if(File.Exists(path))foreach(var l in File.ReadAllLines(path)){var x=l.Split(' ');long v;if(x.Length==2&&PublicApi.IsAddress(x[0])&&long.TryParse(x[1],NumberStyles.None,CultureInfo.InvariantCulture,out v))d[x[0]]=v;}}catch(IOException){}return d;}

  // ---- Files: one line for each dossier, one file for each day.
  readonly object walletFile=new object();
  void SaveWallet(WalletRecord r){lock(walletFile)try{string line=new JavaScriptSerializer{MaxJsonLength=4000000}.Serialize(r)+"\n";File.AppendAllText(Path.Combine(walletFolder,"dossies-"+DateTime.UtcNow.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".ndjson"),line,new UTF8Encoding(false));}catch(IOException e){walletGap="dossiê não gravado: "+e.GetType().Name;}}
  internal static List<WalletRecord> WalletRecords(string at,DateTime since){
   var list=new List<WalletRecord>();var js=new JavaScriptSerializer{MaxJsonLength=4000000};if(!Directory.Exists(at))return list;
   foreach(var path in Directory.GetFiles(at,WalletFiles).Where(p=>File.GetLastWriteTimeUtc(p)>=since).OrderBy(p=>p,StringComparer.Ordinal))using(var r=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite),Encoding.UTF8)){string l;while((l=r.ReadLine())!=null)try{var x=js.Deserialize<WalletRecord>(l);if(x!=null&&PublicApi.IsAddress(x.Ca)&&x.Rows!=null&&History.Time(x.At)>=since)list.Add(x);}catch{}} // a line cut by a crash is ignored
   return list;
  }
  // Oldest days leave first. The file of today never leaves.
  internal static void PruneWallets(string at,DateTime now,long limit=WalletBytes){var all=new DirectoryInfo(at).GetFiles(WalletFiles).OrderByDescending(f=>f.Name,StringComparer.Ordinal).ToArray();long sum=0;for(int i=0;i<all.Length;i++){sum+=all[i].Length;if(i>0&&(sum>limit||now-all[i].LastWriteTimeUtc>TimeSpan.FromDays(30)))all[i].Delete();}}
  // After a restart the finished readings of the same rules come back with the moment in which they were known. Nothing is asked again for them.
  void RestoreWallet(WalletRecord r,DateTime now){
   var asset=new AssetKey(r.Ca,r.Pair,r.Dex);var at=History.Time(r.At);walletQueue.Learned(asset.ToString(),at);if(now-at>TimeSpan.FromHours(2))return;
   foreach(var x in r.Rows){x.KnownAt=at;if(x.BlockAt.HasValue)x.BlockAt=DateTime.SpecifyKind(x.BlockAt.Value,DateTimeKind.Utc);var newer=ReadingBoard.Get(asset,x.Key);if(StudyReading.Flaw(x)==null&&x.Rules==ChainAnalysis.Version&&(newer==null||newer.KnownAt<at))ReadingBoard.Put(asset,x);}
  }

  partial void WalletReport(List<StudyReport> to){to.Add(new StudyReport{Front="B",Title="Carteiras, criadores e grupos",Text=WalletText()});}
  string WalletText(){
   var b=new StringBuilder();b.AppendLine("CARTEIRAS, CRIADORES E GRUPOS   /   regras "+ChainAnalysis.Version);b.AppendLine("Estudo em observação. Nenhum número daqui compra, vende ou bloqueia.\n");
   if(!WalletOn){b.AppendLine("Desligado. Ligue em Configurações: \"Bundles, insiders e snipers\" e \"Criadores e financiadores\".\nA leitura da cadeia também precisa de \"Acesso experimental à BNB Chain\".");return b.ToString();}
   string wait=SpareChain.Now.Refusal(ChainCollector.Study);b.AppendLine("Acesso à cadeia: "+(wait??"disponível"));Func<DossierState,int> n=s=>{int v;walletStates.TryGetValue(s.ToString(),out v);return v;};int read=walletStates.Values.Sum();
   b.AppendLine("Mercados vistos nesta sessão: "+walletQueue.Seen+"   lidos "+read+"   na fila "+walletQueue.Waiting);b.AppendLine("  completos "+n(DossierState.Done)+"   parciais "+n(DossierState.Partial)+"   fora do alcance do nó "+n(DossierState.OutOfReach)+"   falharam "+(n(DossierState.Failed)+n(DossierState.Retry)));
   b.AppendLine("  sem leitura por falta de vaga "+walletQueue.NoRoom+"   por espera acima de "+WalletQueue.WaitMinutes+" min "+walletQueue.Expired);b.AppendLine("Perguntas feitas ao acesso: "+walletRequests+", na última hora "+walletQueue.LastHour(DateTime.UtcNow)+" de "+WalletQueue.HourQuestions+"   carteiras em acompanhamento: "+walletActive.Values.Sum(d=>d.Watch.Count)+" de "+walletActive.Count+" tokens");
   if(walletGap!=null)b.AppendLine("Última lacuna: "+walletGap);if(walletLost+walletFaults>0)b.AppendLine("Cotações não anotadas: "+walletLost+"   falhas do estudo: "+walletFaults);
   var m=walletMemory;if(m!=null){b.AppendLine("\nMEMÓRIA DE ENDEREÇOS   desde "+m.Since.ToLocalTime().ToString("dd/MM/yyyy")+(m.Fault!=null?"   gravação com falha: "+m.Fault:""));b.AppendLine("Criadores "+m.Count(AddressRole.Creator)+"   financiadores "+m.Count(AddressRole.Funder)+"   compradores dos primeiros segundos "+m.Count(AddressRole.Sniper)+"   criações vistas nas plataformas nesta sessão "+walletLaunches);
    var again=m.Repeated(AddressRole.Creator,2,15);b.AppendLine("\nCriadores com mais de um token"+(again.Length==0?": nenhum ainda.":""));foreach(var x in again){var fates=x.Value.Select(c=>m.FateOf(c,DateTime.UtcNow)).ToArray();b.AppendLine("  "+x.Key+"   "+x.Value.Length+" tokens   perderam a liquidez "+fates.Count(f=>f==TokenFate.Collapsed)+" (dois operadores)   esvaziados segundo a fonte "+fates.Count(f=>f==TokenFate.Drained)+"   abandonados "+fates.Count(f=>f==TokenFate.Abandoned)+"   desfecho desconhecido "+fates.Count(f=>f==TokenFate.Unknown));}}
   b.AppendLine("\nLimites: o nó gratuito guarda cerca de 70 minutos de eventos, então só tokens novos têm os primeiros compradores.\nA origem do BNB de cada carteira exige uma chave gratuita da NodeReal. Sem ela, fica desconhecida.\nGrupo, insider e sniper são hipóteses. Comprar no mesmo bloco ou receber da mesma corretora não liga duas carteiras.");
   return b.ToString();
  }
  // Only the summary. The indicators of each token are already in the logs of the session.
  partial void WalletExport(string stage){if(walletFolder!=null)File.WriteAllText(Path.Combine(stage,"carteiras-resumo.txt"),WalletText(),new UTF8Encoding(true));}
 }
}
