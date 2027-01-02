using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 // Shared contracts of the studies of on-chain safety and learning data. docs/memoria/CONTRACTS.md explains who owns each part.
 // Nothing here is read by the engine: these types only carry what was already seen, and what a study asked with its own budget.

 // ---- Which market a reading belongs to. The chain is part of the key, so another chain can never share a sample with BNB Chain.
 // An address of Solana keeps its letters as they are: there, upper and lower case are two different assets. BNB Chain keeps the same text that every file already has.
 public sealed class AssetKey {
  public const string Bsc=Chains.Bsc;public readonly string Chain,Address,Pair,Dex;
  public AssetKey(string address,string pair,string dex,string chain=Bsc){
   if(chain==Bsc){if(!PublicApi.IsAddress(address))throw new ArgumentException("contrato invalido");Address=address.ToLowerInvariant();Pair=(pair??"").ToLowerInvariant();}
   else{if(Chains.Find(chain)==null)throw new ArgumentException("rede desconhecida");Address=Chains.Address(chain,address);if(Address==null)throw new ArgumentException("contrato invalido em "+chain);Pair=string.IsNullOrEmpty(pair)?"":Chains.Market(chain,pair);if(Pair==null)throw new ArgumentException("par invalido em "+chain);}
   Chain=chain;Dex=(dex??"").ToLowerInvariant();
  }
  public static AssetKey Of(Token t){return new AssetKey(t.Address,t.Pair,t.Dex);}
  // The asset alone, in any market of its network. It adds exposure and keeps the same asset out of two parts of a sample. The symbol is never an identity.
  public string AssetId{get{return Chain+"|"+Address;}}
  public override string ToString(){return AssetId+"|"+Pair+"|"+Dex;}
  public override bool Equals(object o){var k=o as AssetKey;return k!=null&&k.ToString()==ToString();}
  public override int GetHashCode(){return ToString().GetHashCode();}
 }

 // ---- One indicator. Proven = read on the chain, with its block. Declared = what an API says. Estimated = a heuristic. The other three have no value, and say why.
 public enum ReadingState {Proven,Declared,Estimated,Unknown,Failed,NotAsked}
 public enum Trust {None,Low,Medium,High}
 public sealed class StudyReading {
  public string Key,Text,Source,Limits,Why,Rules;public double? Value,Coverage;public ReadingState State;public Trust Trust;
  public long? Block;public DateTime? BlockAt; // when the thing happened, by the chain
  public int? Operators; // how many different operators of nodes said the same. Null = this indicator is not confirmed by a second one. A provisional reading has 1
  public DateTime KnownAt; // when the PROGRAM knew it, UTC, by the clock of the computer. A sample may only use what was known before it
  public bool Has{get{return State==ReadingState.Proven||State==ReadingState.Declared||State==ReadingState.Estimated;}}
  public StudyReading Copy(){return (StudyReading)MemberwiseClone();}
  public static StudyReading Missing(string key,string why,ReadingState state=ReadingState.Unknown,string source=null){return new StudyReading{Key=key,State=state,Why=why,Source=source};}
  // Null when the indicator is well formed. A value that is not known can never be written as a number, and nothing is called proven without a block.
  public static string Flaw(StudyReading i){
   if(i==null||i.Key==null||!Regex.IsMatch(i.Key,"^[a-z][a-z0-9_]{2,47}$"))return "nome invalido";
   if(!i.Has)return i.Value.HasValue||i.Text!=null?"dado desconhecido com valor":string.IsNullOrEmpty(i.Why)?"dado desconhecido sem motivo":Times(i);
   if(!i.Value.HasValue&&string.IsNullOrEmpty(i.Text))return "sem valor";if(i.Value.HasValue&&(double.IsNaN(i.Value.Value)||double.IsInfinity(i.Value.Value)))return "valor invalido";
   if(i.Value.HasValue&&i.Key.EndsWith("_pct",StringComparison.Ordinal)&&!(i.Value>=0&&i.Value<=100.000001))return "percentual fora de 0 a 100";
   if(i.Coverage.HasValue&&!(i.Coverage>=0&&i.Coverage<=1))return "cobertura fora de 0 a 1";if(string.IsNullOrEmpty(i.Source))return "sem fonte";if(i.Operators<1)return "operadores invalidos";
   if(i.State==ReadingState.Proven&&!i.Block.HasValue)return "comprovado sem bloco";if(i.State==ReadingState.Estimated&&string.IsNullOrEmpty(i.Limits))return "estimativa sem limitacao";return Times(i);
  }
  static string Times(StudyReading i){return i.KnownAt!=DateTime.MinValue&&i.KnownAt.Kind!=DateTimeKind.Utc||i.BlockAt.HasValue&&i.BlockAt.Value.Kind!=DateTimeKind.Utc?"hora sem fuso UTC":null;}
  public string StateName{get{switch(State){case ReadingState.Proven:return "comprovado na cadeia";case ReadingState.Declared:return "declarado pela fonte";case ReadingState.Estimated:return "estimado";case ReadingState.Failed:return "falha na consulta";case ReadingState.NotAsked:return "não consultado";default:return "desconhecido";}}}
  public string TrustName{get{return Trust==Trust.High?"alta":Trust==Trust.Medium?"média":Trust==Trust.Low?"baixa":"nenhuma";}}
 }

 // The indicators known now, by market. Everything is in memory and has a limit. Reading never asks anything and never waits for a request.
 public static class ReadingBoard {
  public const int Assets=3000,Versions=8;
  sealed class Shelf {public AssetKey Asset;public DateTime Touched;public long Order;public readonly Dictionary<string,List<StudyReading>> Rows=new Dictionary<string,List<StudyReading>>(StringComparer.Ordinal);}
  static readonly object gate=new object();static readonly Dictionary<string,Shelf> shelves=new Dictionary<string,Shelf>(StringComparer.Ordinal);static long order;
  internal static Func<DateTime> Now=()=>DateTime.UtcNow; // tests only
  internal static void Reset(){lock(gate){shelves.Clear();order=0;}}
  public static int Count{get{lock(gate)return shelves.Count;}}
  // Throws when the indicator is malformed: a defect of a study must appear in its tests, not in the data.
  public static void Put(AssetKey asset,StudyReading i){
   string flaw=StudyReading.Flaw(i);if(flaw!=null)throw new ArgumentException("Indicador "+(i==null?"nulo":i.Key)+": "+flaw);var now=Now();var x=i.Copy();
   // Nobody may say that it knew something later than now, and what arrives late is known now, not when it happened.
   if(x.KnownAt==DateTime.MinValue||x.KnownAt>now)x.KnownAt=now;bool changed;
   lock(gate){
    Shelf s;string key=asset.ToString();if(!shelves.TryGetValue(key,out s)){if(shelves.Count>=Assets){string old=shelves.OrderBy(v=>v.Value.Order).First().Key;shelves.Remove(old);}shelves[key]=s=new Shelf{Asset=asset};}
    s.Touched=now;s.Order=++order;List<StudyReading> rows;if(!s.Rows.TryGetValue(x.Key,out rows))s.Rows[x.Key]=rows=new List<StudyReading>();var last=rows.LastOrDefault();
    changed=last==null||last.Operators!=x.Operators||last.State!=x.State||last.Value!=x.Value||last.Text!=x.Text||last.Why!=x.Why||last.Rules!=x.Rules||x.KnownAt-last.KnownAt>TimeSpan.FromMinutes(10);
    rows.Add(x);while(rows.Count>Versions)rows.RemoveAt(0);
   }
   if(changed)DiagnosticsLog.Write("indicadores","rede,ca,par,dex,indicador,estado,valor,texto,fonte,bloco,bloco_utc,conhecido_utc,cobertura,confianca,limitacao,motivo_ausencia,regras,operadores",asset.Chain,asset.Address,asset.Pair,asset.Dex,x.Key,x.StateName,x.Value,x.Text,x.Source,x.Block,x.BlockAt,x.KnownAt,x.Coverage,x.TrustName,x.Limits,x.Why,x.Rules,x.Operators);
  }
  // What was already known at that moment, one reading for each indicator. A reading known later is never returned, not even as unknown.
  public static List<StudyReading> At(AssetKey asset,DateTime moment){return Known(asset,moment,moment);}
  // The same, for a record of a decision. The clock of Windows walks in steps of up to 16 ms: with equal times nobody can say which came first, and the doubt is left out.
  public static List<StudyReading> Before(AssetKey asset,DateTime moment){return Known(asset,moment,moment.AddTicks(-1));}
  static List<StudyReading> Known(AssetKey asset,DateTime moment,DateTime last){
   if(moment.Kind!=DateTimeKind.Utc)throw new ArgumentException("momento sem fuso UTC");
   lock(gate){Shelf s;if(!shelves.TryGetValue(asset.ToString(),out s))return new List<StudyReading>();return s.Rows.OrderBy(r=>r.Key,StringComparer.Ordinal).Select(r=>r.Value.LastOrDefault(i=>i.KnownAt<=last)).Where(i=>i!=null).Select(i=>i.Copy()).ToList();}
  }
  public static StudyReading Get(AssetKey asset,string key){lock(gate){Shelf s;List<StudyReading> rows;return shelves.TryGetValue(asset.ToString(),out s)&&s.Rows.TryGetValue(key,out rows)?rows[rows.Count-1].Copy():null;}}
  // One indicator in every market that has it. It serves who must learn a fact even when no other quote arrives.
  public static List<KeyValuePair<AssetKey,StudyReading>> Everywhere(string key){lock(gate)return shelves.Values.Where(s=>s.Rows.ContainsKey(key)).Select(s=>new KeyValuePair<AssetKey,StudyReading>(s.Asset,s.Rows[key].Last().Copy())).ToList();}
 }

 // ---- What the engine just did, told to the studies after it happened. The engine does not wait for an answer and does not know who listens.
 // Quote = a quote arrived, by any flow. Decision = the token passed every rule. Refusal = a rule refused it. Order = a virtual order changed. Entry and Exit = virtual trades.
 public enum MomentKind {Quote,Decision,Refusal,Order,Entry,Exit}
 public sealed class Moment {
  public MomentKind Kind;public DateTime At; // UTC, clock of the computer
  public string Address,Pair,Dex,Wallet,Reason,Flow;public double? Price,Amount;
  public Token Token; // the live object of the program: read what is needed now, or Copy() it. Null when the program no longer has it
 }
 public static class Moments {
  public const int MaxFaults=3;
  public sealed class Listener {public string Study;public Action<Moment> Hear;public int Faults,Total;public double Ms,Longest;public bool Out;}
  static readonly object gate=new object();static Listener[] list=new Listener[0];internal static Func<string,Token> Find=ca=>null;
  public static Listener[] Listeners{get{return list;}}
  public static void Listen(string study,Action<Moment> hear){lock(gate)list=list.Where(x=>x.Study!=study).Concat(new[]{new Listener{Study=study,Hear=hear}}).ToArray();}
  public static void Silence(string study){lock(gate)list=list.Where(x=>x.Study!=study).ToArray();}
  internal static void Reset(){lock(gate)list=new Listener[0];Find=ca=>null;}
  // A study that fails three times stops listening. It can never stop a purchase, a sale or a record.
  internal static void Raise(Func<Moment> what){
   var all=list;if(all.Length==0)return;Moment m;try{m=what();}catch{return;}if(m==null)return;if(m.At==DateTime.MinValue)m.At=DateTime.UtcNow;
   foreach(var x in all){if(x.Out)continue;var w=Stopwatch.StartNew();try{x.Hear(m);x.Total++;}catch(Exception e){if(++x.Faults>=MaxFaults)x.Out=true;try{DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Estudo "+x.Study,e.GetType().Name,x.Out?"parou de escutar":"falha "+x.Faults);}catch{}}double ms=w.Elapsed.TotalMilliseconds;x.Ms+=ms;x.Longest=Math.Max(x.Longest,ms);}
  }
  internal static void Quote(Token t,string flow){if(list.Length>0&&t!=null)Raise(()=>new Moment{Kind=MomentKind.Quote,Token=t,Address=t.Address,Pair=t.Pair,Dex=t.Dex,Price=t.Price,Flow=flow});}
  internal static void Judged(Token t,string wallet,string reason,bool refused){Raise(()=>new Moment{Kind=refused?MomentKind.Refusal:MomentKind.Decision,Token=t,Address=t.Address,Pair=t.Pair,Dex=t.Dex,Price=t.Price,Wallet=wallet,Reason=reason});}
  // Trades and orders are heard from their own records, so no code of the orders has to know the studies.
  internal static void Logged(string file,object[] v){
   LogTaps.Raise(file,v);
   if(list.Length==0||file!="position_events"&&file!="execution")return;
   Raise(()=>{Func<int,string> s=i=>Convert.ToString(v[i],CultureInfo.InvariantCulture);
    if(file=="execution")return new Moment{Kind=MomentKind.Order,Wallet=s(0),Flow=s(3),Reason=s(4),Address=s(5),Pair=s(6),Dex=s(7),Price=v[13] as double?,Token=Find(s(5))};
    bool buy=s(1)=="Compra virtual";return new Moment{Kind=buy?MomentKind.Entry:MomentKind.Exit,Wallet=s(0),Flow=s(1),Address=s(2),Pair=s(3),Dex=s(4),Price=v[5] as double?,Amount=(buy?v[7]:v[8]) as double?,Reason=s(11),Token=Find(s(2))};});
  }
 }

 // ---- Reading BNB Chain for a study. The access belongs to front C: budget, cache, one request for equal questions, pause on overload, slow recovery.
 // Positions, exits and orders go first. A study that is refused records the gap and goes on.
 public enum StudyPriority {Emergency,Position,Normal,Background}
 // Off = the access is not on. Busy = no room now. Limited = a source refused. NotYet = the block is still not there. BadRequest = asking again cannot solve it. Unsupported = needs a key or a method that no free node offers.
 public enum AskIssue {None,Off,Busy,Limited,NotYet,BadRequest,Transient,Unsupported}
 public sealed class ChainStamp {public DateTime? BlockAt;public DateTime AskedAt,ReceivedAt,AdjustedAt;public double LatencyMs;public double? Age;} // times in UTC; AdjustedAt = ReceivedAt by the clock of the network; Age = seconds of the block when it arrived
 public sealed class ChainAsk {
  public string Method;public object[] Args; // without the block, which the access adds: every question of one request is about the same block
  public static ChainAsk Call(string to,string data){return new ChainAsk{Method="eth_call",Args=new object[]{new Dictionary<string,object>{{"to",to},{"data",data}}}};}
  public static ChainAsk Code(string address){return new ChainAsk{Method="eth_getCode",Args=new object[]{address}};}
  public static ChainAsk Receipt(string tx){return new ChainAsk{Method="eth_getTransactionReceipt",Args=new object[]{tx}};}
  public static ChainAsk Transaction(string tx){return new ChainAsk{Method="eth_getTransactionByHash",Args=new object[]{tx}};}
 }
 // Other = answered by another operator than the first one, for an independent confirmation. Block null = the newest one that the node has.
 public sealed class ChainRequest {public string Study;public StudyPriority Priority=StudyPriority.Normal;public ChainAsk[] Asks;public long? Block;public bool Other;}
 public class ChainResult {public AskIssue Issue;public string Why,Node;public long? Block;public ChainStamp Stamp;public bool Cached;public bool Ok{get{return Issue==AskIssue.None;}}}
 public sealed class ChainAnswer:ChainResult {public object[] Values=new object[0];} // in the order of the questions; null = this one had no answer
 public sealed class ChainLog {public string Address,Data,Tx,Hash;public string[] Topics;public long Block;public int Index;}
 public sealed class LogRequest {public string Study,Address;public StudyPriority Priority=StudyPriority.Normal;public object[] Topics;public long From,To;}
 public sealed class ChainLogs:ChainResult {public ChainLog[] Rows=new ChainLog[0];public long From,To;public bool Complete;} // From and To = what was really read. Complete = all that was asked
 public interface ISpareChain {
  string Refusal(string study); // null = it may ask now
  ChainAnswer Read(ChainRequest r); // both wait for the network: never call them in the thread of the window
  ChainLogs Logs(LogRequest r);
 }
 public static class SpareChain {
  sealed class Closed:ISpareChain {const string Text="acesso experimental à cadeia desligado";public string Refusal(string s){return Text;}public ChainAnswer Read(ChainRequest r){return new ChainAnswer{Issue=AskIssue.Off,Why=Text};}public ChainLogs Logs(LogRequest r){return new ChainLogs{Issue=AskIssue.Off,Why=Text};}}
  public static readonly ISpareChain None=new Closed();public static ISpareChain Now=None; // front C puts its access here
 }

 // ---- A real trade in the pool, read from its Swap event, never from a Transfer. Front A decodes; front B only uses the result.
 public sealed class SwapFact {public bool Buy;public string Tx,Wallet;public double Tokens;public double? Paid,Usd;public long Block;public int Index;public DateTime? BlockAt;} // Wallet = who sent the transaction; null = not read, and never the router in its place
 public sealed class SwapBatch {public SwapFact[] Rows=new SwapFact[0];public long From,To;public bool Complete;public AskIssue Issue;public string Why;public int Illegible;} // Illegible = trades that happened and could not be read
 public static class Swaps {public static Func<AssetKey,long,long,StudyPriority,SwapBatch> Read=(a,from,to,p)=>new SwapBatch{Issue=AskIssue.Off,Why="leitura de trocas desligada"};} // front A puts its reader here

 // ---- Known addresses, with who says so. Front A registers lockers; front B registers routers, exchanges and launchpads. Unknown is an answer: it is not "a person".
 public enum AddressKind {Unknown,Burn,Pool,Router,Factory,Locker,Exchange,Launchpad,Token,Contract}
 public sealed class KnownAddress {public string Address,Name,Source;public AddressKind Kind;}
 public static class AddressBook {
  static readonly object gate=new object();static readonly Dictionary<string,KnownAddress> all=new Dictionary<string,KnownAddress>(StringComparer.OrdinalIgnoreCase);
  static AddressBook(){Add(AddressKind.Burn,"0x0000000000000000000000000000000000000000","Endereço zero","convenção");Add(AddressKind.Burn,"0x000000000000000000000000000000000000dead","Endereço morto","convenção");}
  public static void Add(AddressKind kind,string address,string name,string source){if(!PublicApi.IsAddress(address)||string.IsNullOrEmpty(source))throw new ArgumentException("endereco conhecido sem prova");lock(gate)all[address]=new KnownAddress{Address=address.ToLowerInvariant(),Kind=kind,Name=name,Source=source};}
  public static KnownAddress Of(string address){lock(gate){KnownAddress k;return address!=null&&all.TryGetValue(address,out k)?k:null;}}
  public static AddressKind KindOf(string address){var k=Of(address);return k==null?AddressKind.Unknown:k.Kind;}
 }

 // ---- The switches of the studies. Everything that asks the network begins off, and only a person turns it on.
 public sealed class StudySwitch {public string Key,Front,Title,Note;public bool Asks,Default;}
 public static class Studies {
  public const string Access="acesso_cadeia",Liquidity="liquidez",Sales="vendas",Emergency="emergencia",Buyers="compradores",Creators="criadores",Coverage="cobertura_shadow",Collection="coleta";
  public static readonly StudySwitch[] All=new[]{
   new StudySwitch{Key=Access,Front="C",Title="Acesso experimental à BNB Chain",Note="Os estudos abaixo só consultam a cadeia com esta opção ligada.",Asks=true},
   new StudySwitch{Key=Liquidity,Front="A",Title="Auditoria da liquidez",Note="Quem controla a liquidez, o que está bloqueado e o que foi retirado.",Asks=true},
   new StudySwitch{Key=Sales,Front="A",Title="Vendas efetivas",Note="Compras e vendas reais no pool, lidas dos eventos.",Asks=true},
   new StudySwitch{Key=Emergency,Front="A",Title="Alerta de colapso de liquidez",Note="Confirma na cadeia uma suspeita. Só registra, não vende.",Asks=true},
   new StudySwitch{Key=Buyers,Front="B",Title="Bundles, insiders e snipers",Note="Compradores do início e carteiras possivelmente ligadas.",Asks=true},
   new StudySwitch{Key=Creators,Front="B",Title="Criadores e financiadores",Note="Memória por endereço, com o destino dos tokens anteriores.",Asks=true},
   new StudySwitch{Key=Coverage,Front="C",Title="Cobertura ampliada do Shadow",Note="Usa só a sobra da cota para acompanhar mais rejeitados.",Asks=true},
   new StudySwitch{Key=Collection,Front="D",Title="Base de dados para aprendizado",Note="Guarda o que o programa já recebe. Não faz consultas.",Default=true}}.Concat(StudiesP1.All).Concat(StudiesP2.All).ToArray();
  // round = "" for the first studies, "P1" or "P2".
  internal static IEnumerable<StudySwitch> Round(string round){return All.Where(s=>(s.Front.StartsWith("P1",StringComparison.Ordinal)?"P1":s.Front.StartsWith("P2",StringComparison.Ordinal)?"P2":"")==round);}
  static Dictionary<string,bool> chosen=new Dictionary<string,bool>();
  public static StudySwitch Find(string key){var s=All.FirstOrDefault(x=>x.Key==key)??StudiesP2.Hidden.FirstOrDefault(x=>x.Key==key);if(s==null)throw new ArgumentException("estudo desconhecido: "+key);return s;}
  public static bool On(string key){var s=Find(key);bool on;return chosen.TryGetValue(key,out on)?on:s.Default;}
  internal static void Use(Dictionary<string,bool> saved){chosen=(saved??new Dictionary<string,bool>()).Where(x=>All.Any(s=>s.Key==x.Key)).ToDictionary(x=>x.Key,x=>x.Value);}
 }
 public sealed class StudyReport {public string Front,Title,Text;}
}
