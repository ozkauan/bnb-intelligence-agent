using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // ---- The financial journal of one wallet. A line is written and flushed to the disk before the file of the wallet is replaced, so an operation that is in
 // one of the two is never lost, and an old copy of the wallet can be told from a current one. Each line holds the hash of the one before it.
 // The wallet file stays the format of every earlier build. The journal is a file of its own, which those builds ignore.
 public sealed class OpenLine {
  public string Id,Address;public double Qty,Cost,Proceeds;
  public static string Key(string id,string address){return string.IsNullOrEmpty(id)?"ca|"+(address??"").ToLowerInvariant():id;}
  public static string Key(Position p){return Key(p.PositionId,p.Address);}
  public static OpenLine Of(Position p){return new OpenLine{Id=Key(p),Address=p.Address,Qty=p.Qty,Cost=p.Cost,Proceeds=p.Proceeds};}
 }
 // Everything that is money in a wallet. Observations and the curve of the equity are not here: they are research, and losing them changes no result.
 public sealed class LedgerBase {
  public double Cash,HighWater;public LegacyGap Legacy;public List<Position> Positions=new List<Position>();public List<Trade> History=new List<Trade>();
  public static LedgerBase Of(Book b,int trades){return new LedgerBase{Cash=b.Cash,HighWater=b.HighWater,Legacy=b.Legacy,Positions=b.Positions,History=b.History.Take(trades).ToList()};}
 }
 public sealed class LedgerEntry {
  public const string Start="inicio",Buy="compra",Sell="venda",Accept="aceite",Block="bloqueio",Release="liberacao";
  public int V=1;public long Seq;public string Kind,At,Build,Note;
  public int N;public double Cash;          // operations and cash of the wallet after this line
  public List<OpenLine> Open;               // open positions after this line. Null = more operations were written together, and only the last line has them
  public Trade Trade;public Position After; // After = the position after the operation. Null = it was closed
  public LedgerBase Base;public LegacyGap Legacy; // Base = the whole wallet, in the first line and in every block
 }

 public enum LedgerMatch {None,Equal,Behind,Ahead,Conflict} // Behind = the wallet file is older than the journal
 public sealed class LedgerVerdict {public LedgerMatch Match;public string Why;public int Count;public Book Whole;}

 public sealed class LedgerFile {
  readonly string path;readonly JavaScriptSerializer js;string last="";long seq;
  public string Path{get{return path;}}
  // The state after the last good line.
  public int N{get;private set;}public double Cash{get;private set;}public List<OpenLine> Open{get;private set;}public double LegacyCash{get;private set;}public bool HasLegacy{get;private set;}
  public string Hold{get;private set;}public string HoldAt{get;private set;}public string FirstAt{get;private set;}public string ReleasedAt{get;private set;}
  public int Lines{get;private set;}
  // Torn = the last line was being written when the program stopped. It never counted. Damage = a line in the middle is unreadable or missing.
  public bool Torn{get;private set;}public string Damage{get;private set;}
  public bool Behind; // the last write was refused by the disk
  public string OwedKind,OwedNote; // a line with the whole wallet that the disk refused: it is the next one to be written, before any operation
  public List<LedgerEntry> Entries=new List<LedgerEntry>(); // only until the wallet is compared, then empty
  internal static Func<string,string,Exception> Broken; // tests: (step, path) -> what the disk answers

  public LedgerFile(string file,JavaScriptSerializer serializer,double initial){path=file;js=serializer;Cash=initial;Open=new List<OpenLine>();}
  static bool Near(double a,double b){return Math.Abs(a-b)<=1e-9*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));}
  static bool Near(double? a,double? b){return a.HasValue==b.HasValue&&(!a.HasValue||Near(a.Value,b.Value));}

  // ---- Reading
  const string A="{\"hash\":\"",B="\",\"anterior\":\"",C="\",\"evento\":";
  static string Line(string before,string body,out string hash){hash=History.Hash(before+body,32);return A+hash+B+before+C+body+"}\n";}
  LedgerEntry Parse(string text,out string hash,out string before){
   hash=before=null;if(!text.StartsWith(A,StringComparison.Ordinal)||!text.EndsWith("}",StringComparison.Ordinal))return null;int i=text.IndexOf(B,StringComparison.Ordinal),j=i<0?-1:text.IndexOf(C,i,StringComparison.Ordinal);if(j<0)return null;
   string h=text.Substring(A.Length,i-A.Length),b=text.Substring(i+B.Length,j-i-B.Length),body=text.Substring(j+C.Length,text.Length-1-j-C.Length);if(History.Hash(b+body,32)!=h)return null;
   LedgerEntry e;try{e=js.Deserialize<LedgerEntry>(body);}catch(Exception){return null;}if(e==null||e.Kind==null)return null;
   if(e.Trade!=null)e.Trade.Time=e.Trade.Time.ToLocalTime();if(e.Base!=null)foreach(var t in e.Base.History)t.Time=t.Time.ToLocalTime();hash=h;before=b;return e;
  }
  // Another program, like an antivirus, may hold the file for a moment. Without these attempts the whole simulation would stop until the next opening.
  static byte[] Bytes(string file){for(int i=0;;i++)try{using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var m=new MemoryStream()){f.CopyTo(m);return m.ToArray();}}catch(IOException){if(i==4)throw;System.Threading.Thread.Sleep(100);}}
  public void Load(){
   if(!File.Exists(path))return;byte[] data=Bytes(path);
   int from=0,number=0;for(int i=0;i<data.Length;i++){if(data[i]!=(byte)'\n')continue;Take(Encoding.UTF8.GetString(data,from,i-from).TrimEnd('\r'),++number);from=i+1;}
   if(from<data.Length){Torn=true;tail=from;if(Lines==0&&Damage==null&&!Encoding.UTF8.GetString(data,from,Math.Min(A.Length,data.Length-from)).Equals(A.Substring(0,Math.Min(A.Length,data.Length-from)),StringComparison.Ordinal))Damage="nenhuma linha legível";} // a first line that was cut is not damage: nothing was in the journal yet
  }
  long tail=-1; // where an incomplete last line begins
  // The same operations, and not only as many: a copy that could not be read in one session may have a sale that this file never had.
  bool Has(List<LedgerEntry> other){
   var mine=new Dictionary<int,Trade>();foreach(var e in Entries){if(e.Base!=null)for(int i=0;i<e.Base.History.Count;i++)mine[i+1]=e.Base.History[i];if(e.Trade!=null)mine[e.N]=e.Trade;}
   return other.All(e=>{Trade t;return e.Trade==null||mine.TryGetValue(e.N,out t)&&t.Side==e.Trade.Side&&t.Time==e.Trade.Time&&t.Address==e.Trade.Address&&Near(t.Amount,e.Trade.Amount);});
  }
  // Lines that a refused disk left in another folder. They count only when they continue this file.
  public LedgerMatch Join(string rescued){
   if(!File.Exists(rescued))return LedgerMatch.None;var other=new List<LedgerEntry>();string h,b,first=null;var text=new StringBuilder();bool whole=true;
   foreach(var line in Encoding.UTF8.GetString(Bytes(rescued)).Split('\n')){if(line=="")continue;var e=Parse(line,out h,out b);if(e==null){whole=false;break;}if(first==null)first=b;other.Add(e);text.Append(line).Append('\n');}
   if(other.Count==0)return whole?LedgerMatch.None:LedgerMatch.Conflict;
   if(first!=last)return other[other.Count-1].N<=N&&Has(other)?LedgerMatch.Behind:LedgerMatch.Conflict; // Behind = this file already has them, written later
   Write(text.ToString());foreach(var line in text.ToString().Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries))Take(line,Lines+1);return LedgerMatch.Equal;
  }
  void Take(string line,int number){
   string h,b;var e=Parse(line,out h,out b);if(e==null){if(Damage==null)Damage="linha "+number+" ilegível";return;}
   if(b!=last&&Damage==null)Damage="falta um trecho antes da linha "+number;last=h;Keep(e);Entries.Add(e);
  }
  void Keep(LedgerEntry e){
   seq=Math.Max(seq,e.Seq);Lines++;N=e.N;Cash=e.Cash;if(e.Open!=null)Open=e.Open;if(FirstAt==null)FirstAt=e.At;var legacy=e.Base!=null?e.Base.Legacy:e.Kind==LedgerEntry.Accept?e.Legacy:null;if(e.Base!=null||e.Kind==LedgerEntry.Accept){HasLegacy=legacy!=null;LegacyCash=legacy==null?0:legacy.Cash;}
   if(e.Kind==LedgerEntry.Block){Hold=e.Note;HoldAt=e.At;}else if(e.Kind==LedgerEntry.Release){Hold=HoldAt=null;ReleasedAt=e.At;}
  }

  // ---- Writing. All the lines or none: what a refused write left behind is cut off.
  void Write(string text){
   var bytes=new UTF8Encoding(false).GetBytes(text);
   for(int i=0;;i++)try{
    if(Broken!=null){var x=Broken("diario",path);if(x!=null)throw x;}
    using(var f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){
     if(tail>=0&&f.Length>tail){f.Position=tail;using(var keep=new FileStream(path+".sobra",FileMode.Create,FileAccess.Write))f.CopyTo(keep);f.SetLength(tail);}tail=-1;
     long size=f.Length;f.Position=size;try{f.Write(bytes,0,bytes.Length);if(Broken!=null){var x=Broken("diario-fim",path);if(x!=null)throw x;}f.Flush(true);}catch{try{f.SetLength(size);f.Flush(true);}catch(Exception){tail=size;}throw;}}
    return;
   }catch(Exception e){if(i==4||!(e is IOException||e is UnauthorizedAccessException))throw;System.Threading.Thread.Sleep(40*(i+1));}
  }
  string Text(List<LedgerEntry> list,out string end){
   var text=new StringBuilder();string before=last,h;long number=seq;foreach(var e in list){e.Seq=++number;e.At=History.Text(DateTime.UtcNow);text.Append(Line(before,js.Serialize(e),out h));before=h;}end=before;return text.ToString();
  }
  public void Append(List<LedgerEntry> list){
   if(list.Count==0)return;string end,text=Text(list,out end);try{Write(text);}catch{Behind=true;throw;}
   Behind=false;last=end;foreach(var e in list)Keep(e);
  }
  // The same lines, in a folder that still accepts them. This file goes on without them until the next opening.
  public void Rescue(List<LedgerEntry> list,string file){
   string end,text=Text(list,out end);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));if(Broken!=null){var x=Broken("emergencia",file);if(x!=null)throw x;}
   using(var f=new FileStream(file,FileMode.Create,FileAccess.Write,FileShare.None)){var b=new UTF8Encoding(false).GetBytes(text);f.Write(b,0,b.Length);f.Flush(true);}
  }

  // ---- What the wallet did since the last line. wrong = something in it changed that no operation explains.
  public List<LedgerEntry> Pending(Book b,string build,string note,out string wrong){
   var list=new List<LedgerEntry>();wrong=null;int n=b.History.Count;Func<string,LedgerEntry> make=kind=>new LedgerEntry{Kind=kind,Build=build,Note=note};
   if(Lines==0&&n+b.Positions.Count==0&&b.Legacy==null)return list; // a wallet that was never used needs no file
   if(n<N){wrong="a carteira tem "+n+" operações e o diário financeiro tem "+N;return list;}
   if(Lines==0){var first=make(LedgerEntry.Start);first.Cash=Cash;first.Open=new List<OpenLine>();first.Base=new LedgerBase{Cash=Cash,HighWater=Cash};list.Add(first);}
   double cash=Cash;var open=new Dictionary<string,OpenLine>(StringComparer.Ordinal);foreach(var x in Open)if(!open.ContainsKey(x.Id))open[x.Id]=x; // a damaged wallet may have two of the same, and that must never stop a save
   var now=new Dictionary<string,Position>(StringComparer.Ordinal);foreach(var p in b.Positions){if(now.ContainsKey(OpenLine.Key(p)))wrong="posição repetida";now[OpenLine.Key(p)]=p;}HashSet<string> moved=new HashSet<string>(StringComparer.Ordinal),bought=new HashSet<string>(StringComparer.Ordinal);
   for(int i=N;i<n;i++){
    var t=b.History[i];bool buy=t.Side==Ledger.Purchase;string id=OpenLine.Key(t.PositionId,t.Address);cash+=buy?-t.Amount:t.Amount;Position p;now.TryGetValue(id,out p);moved.Add(id);
    if(buy){bought.Add(id);if(open.ContainsKey(id)&&wrong==null)wrong="compra repetida de "+t.Symbol;open[id]=new OpenLine{Id=id,Address=t.Address,Cost=t.Amount};}
    else{OpenLine x;if(!open.TryGetValue(id,out x)){if(wrong==null)wrong="venda de "+t.Symbol+" sem posição aberta";}else if(t.OutcomePnl.HasValue)open.Remove(id);else open[id]=new OpenLine{Id=id,Address=t.Address,Cost=x.Cost-(t.Amount-(t.Pnl??0)),Proceeds=x.Proceeds+t.Amount};}
    var e=make(buy?LedgerEntry.Buy:LedgerEntry.Sell);e.N=i+1;e.Cash=cash;e.Trade=t;e.After=p;list.Add(e);
   }
   // Every position is the one of the last line, or the one that the new operations give.
   if(wrong==null)foreach(var x in open.Values){Position p;if(!now.TryGetValue(x.Id,out p)){wrong="uma posição sumiu sem venda";break;}if(Math.Abs(p.Cost-x.Cost)>.005||Math.Abs(p.Proceeds-x.Proceeds)>.005||!moved.Contains(x.Id)&&!Near(p.Qty,x.Qty)){wrong="a posição "+p.Symbol+" mudou sem operação";break;}}
   // A partial sale takes the same share of the quantity and of the cost. The history has no quantity, so only here a wrong cost would be seen.
   if(wrong==null)foreach(var x in Open){Position p;if(moved.Contains(x.Id)&&open.ContainsKey(x.Id)&&now.TryGetValue(x.Id,out p)&&x.Qty>0&&!bought.Contains(x.Id)&&Math.Abs(p.Cost-x.Cost*p.Qty/x.Qty)>.005+1e-9){wrong="a venda parcial de "+p.Symbol+" baixou um custo que não corresponde à quantidade";break;}}
   if(wrong==null)foreach(var p in b.Positions)if(!open.ContainsKey(OpenLine.Key(p))){wrong="a posição "+p.Symbol+" apareceu sem compra";break;}
   if(!(Math.Abs(cash-b.Cash)<.005)&&wrong==null)wrong="o caixa difere das operações em "+(b.Cash-cash).ToString("0.00",CultureInfo.InvariantCulture)+" US$";
   if(b.Legacy!=null&&(!HasLegacy||!Near(LegacyCash,b.Legacy.Cash))&&(list.Count>0||Lines>0)){var e=make(LedgerEntry.Accept);e.N=n;e.Cash=cash;e.Legacy=b.Legacy;list.Add(e);}
   if(list.Count>0){var end=list[list.Count-1];end.Open=b.Positions.Select(OpenLine.Of).ToList();if(wrong==null)end.Cash=b.Cash;}return list;
  }
  // The whole wallet in one line. Refused, it is owed: a block or a beginning can't be forgotten because the disk was full.
  public bool Begin(Book b,string kind,string build,string note){
   try{Append(new List<LedgerEntry>{Whole(b,kind,build,note)});OwedKind=OwedNote=null;return true;}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;OwedKind=kind;OwedNote=note;return false;}
  }
  public LedgerEntry Whole(Book b,string kind,string build,string note){return new LedgerEntry{Kind=kind,Build=build,Note=note,N=b.History.Count,Cash=b.Cash,Open=b.Positions.Select(OpenLine.Of).ToList(),Base=LedgerBase.Of(b,b.History.Count)};}

  // ---- Comparing a wallet file with the journal
  static bool Same(Trade a,Trade b){return a!=null&&b!=null&&a.Side==b.Side&&string.Equals(a.Address??"",b.Address??"",StringComparison.OrdinalIgnoreCase)&&(a.PositionId??"")==(b.PositionId??"")&&a.Time.ToUniversalTime().Ticks/10000==b.Time.ToUniversalTime().Ticks/10000&&Near(a.Amount,b.Amount)&&Near(a.Pnl,b.Pnl)&&Near(a.OutcomePnl,b.OutcomePnl);}
  static string Differs(Book b,double cash,List<OpenLine> open,ICollection<string> skip=null){
   if(skip==null&&!Near(b.Cash,cash))return "o caixa difere do diário em "+(b.Cash-cash).ToString("0.00",CultureInfo.InvariantCulture)+" US$";var mine=b.Positions.GroupBy(OpenLine.Key,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);
   foreach(var x in open){if(skip!=null&&skip.Contains(x.Id))continue;Position p;if(!mine.TryGetValue(x.Id,out p))return "uma posição do diário não está na carteira";if(!Near(p.Qty,x.Qty))return "a quantidade de "+p.Symbol+" difere do diário";if(!Near(p.Cost,x.Cost)||!Near(p.Proceeds,x.Proceeds))return "o custo de "+p.Symbol+" difere do diário";}
   return skip==null&&(mine.Count!=open.Count||mine.Count!=b.Positions.Count)?"a carteira tem posição que o diário não tem":null;
  }
  // The wallet that the journal describes, rebuilt from its lines. Null when they do not reach back to the beginning.
  public Book Rebuild(){
   if(Damage!=null||Entries.Count==0||Entries[0].Base==null)return null;Book b=null;
   foreach(var e in Entries){
    if(e.Base!=null){b=new Book{Cash=e.Base.Cash,HighWater=e.Base.HighWater,Legacy=e.Base.Legacy,Positions=e.Base.Positions.ToList(),History=e.Base.History.ToList()};continue;}
    if(e.Kind==LedgerEntry.Accept){b.Legacy=e.Legacy;b.Cash=e.Cash;continue;}if(e.Trade==null)continue;
    b.History.Add(e.Trade);b.Cash=e.Cash;string id=OpenLine.Key(e.Trade.PositionId,e.Trade.Address);int at=b.Positions.FindIndex(p=>OpenLine.Key(p)==id);if(e.After==null){if(at>=0)b.Positions.RemoveAt(at);}else if(at<0)b.Positions.Add(e.After);else b.Positions[at]=e.After;
   }
   return b.History.Count==N&&Differs(b,Cash,Open)==null?b:null;
  }
  public LedgerVerdict Judge(Book b,double initial,Func<Book,double,string> issue){
   if(Lines==0)return new LedgerVerdict{Match=Damage==null?LedgerMatch.None:LedgerMatch.Conflict,Why=Damage==null?null:"o diário financeiro está ilegível"};
   int mine=b.History.Count;var whole=Rebuild();
   if(whole==null){
    if(mine==N&&Differs(b,Cash,Open)==null&&issue(b,initial)==null)return new LedgerVerdict{Match=LedgerMatch.Equal,Why="trecho danificado no meio do diário, sem efeito no estado atual"};
    return new LedgerVerdict{Match=LedgerMatch.Conflict,Why="o diário financeiro está danificado ("+(Damage??"não fecha a conta")+") e a carteira não confere com a última linha dele"};
   }
   int both=Math.Min(mine,N);for(int i=0;i<both;i++)if(!Same(b.History[i],whole.History[i]))return new LedgerVerdict{Match=LedgerMatch.Conflict,Why="a operação "+(i+1)+" da carteira não é a do diário financeiro"};
   if(mine==N){string d=Differs(b,Cash,Open);return new LedgerVerdict{Match=d==null?LedgerMatch.Equal:LedgerMatch.Conflict,Why=d};}
   if(mine<N)return new LedgerVerdict{Match=LedgerMatch.Behind,Count=N-mine,Whole=whole};
   // Operations that the journal does not have: an earlier build, which does not write it, was in use.
   double cash=Cash;var moved=new HashSet<string>(StringComparer.Ordinal);for(int i=N;i<mine;i++){var t=b.History[i];cash+=t.Side==Ledger.Purchase?-t.Amount:t.Amount;moved.Add(OpenLine.Key(t.PositionId,t.Address));}
   string wrong=Math.Abs(cash-b.Cash)<.005?Differs(b,cash,Open,moved)??issue(b,initial):"o caixa difere das operações";return new LedgerVerdict{Match=wrong==null?LedgerMatch.Ahead:LedgerMatch.Conflict,Count=mine-N,Why=wrong};
  }
  // Puts in the wallet the operations that it lost. Positions that did not change keep what the file knows about them, like the peak of the trailing stop.
  public static void Restore(Book b,Book whole){
   var old=b.Positions.GroupBy(OpenLine.Key,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);b.Positions=whole.Positions.Select(p=>{Position q;return old.TryGetValue(OpenLine.Key(p),out q)&&Near(q.Qty,p.Qty)&&Near(q.Cost,p.Cost)?q:p;}).ToList();
   b.History=whole.History;b.Cash=whole.Cash;b.Legacy=whole.Legacy;b.HighWater=Math.Max(b.HighWater,whole.HighWater);
  }
  public void Forget(){Entries=new List<LedgerEntry>();}
 }

 // One wallet in the check of the money, for the screens and for the readiness page. Text only from facts: what is not known says so.
 public sealed class WalletIntegrity {
  public string Wallet,State,Detail,Since,JournalSince;public bool Proven,Blocked;public int Operations,Journaled,Recovered;public double? CashGap;public double Realized;
 }
}
