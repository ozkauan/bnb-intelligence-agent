using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // One simulated position of a network. Everything is in dollars, but Tokens. The rules are the ones of the purchase, so a change of settings never changes how it leaves.
 public sealed class NetPosition {
  public string Id,Address,Pair,Dex,Symbol,QuoteToken,Strategy,Profile,Cohort;public DateTime Opened;public DateTime? PairCreated;public double EntryPrice,Tokens,Bought,Cost,Spent,Proceeds,Deposit;public double? EntryLiquidity,SellTax;
  public bool Partial,Approved;public double PeakPct;public double? BestPct,WorstPct;public DateTime? BestAt,WorstAt;public NetRules Rules;
  internal AssetKey Key(string chain){return new AssetKey(Address,Pair,Dex,chain);}internal NetPosition Copy(){return (NetPosition)MemberwiseClone();}
 }
 public sealed class NetSale {public string Id,PositionId,Address,Symbol,Reason,Cohort;public DateTime At;public double Price,Tokens,Received,Pnl,Cost;public double? TotalPnl,TotalPct,Minutes;public bool Last,Drained;}
 // One line of the book. Cash = the money after it.
 public sealed class NetLine {
  public const string Open="abertura",Buy="compra",Sell="venda",Mark="marca",Hold="bloqueio",Release="liberacao";
  public int V=1;public long Seq;public string Kind,Note,Build;public DateTime At;public double Cash,High;public NetPosition Position;public NetSale Sale;public List<NetPosition> Marks;
 }

 // The virtual wallet of one network. The book is the wallet: there is no other file with a balance that could disagree with it. Each line has the hash of the one before, it is on the
 // disk before the operation exists in the memory, and the same line goes to a second file. Opening reads both and keeps the longest one that is whole.
 // It does not lock: who uses it does. A folder restored whole from an old backup cannot be noticed.
 public sealed class NetBook {
  public const string Name="livro.ndjson",Twin="livro-copia.ndjson";
  public readonly string Chain,Folder;public double Start{get;private set;}public double Cash{get;private set;}public double High{get;private set;}public readonly List<NetPosition> Positions=new List<NetPosition>();public readonly List<NetSale> Sales=new List<NetSale>();
  public readonly List<NetPosition> Bought=new List<NetPosition>(); // every purchase, as it was when it happened
  public string Blocked{get;private set;} // purchases stop until the person releases them. The exits go on
  public string Fault{get;private set;}   // the disk refused the last line, and the operation did not happen
  public bool Opened{get{return seq>0;}}public long Lines{get{return seq;}}public List<string> Notes=new List<string>();
  string last="";long seq;long[] sizes={0,0};bool twinOwed;readonly string build;internal static Func<string,Exception> Broken; // tests: what the disk answers to each file
  public NetBook(string chain,string folder,string build){Chain=chain;Folder=folder;this.build=build;}
  static JavaScriptSerializer Js(){return new JavaScriptSerializer{MaxJsonLength=16777216,RecursionLimit=30};}
  string PathOf(int i){return Path.Combine(Folder,i==0?Name:Twin);}
  // The file keeps milliseconds, so the memory does too.
  public static DateTime Ms(DateTime t){return new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerMillisecond,DateTimeKind.Utc);}

  // ---- Reading
  const string A="{\"hash\":\"",B="\",\"linha\":";
  static string Text(string before,string body,out string hash){hash=History.Hash(before+body,32);return A+hash+B+body+"}\n";}
  sealed class Read {public List<NetLine> Lines=new List<NetLine>();public List<string> Hashes=new List<string>();public long Size;public string Flaw;public bool Torn;public byte[] Bytes;}
  static Read ReadFile(string path){
   var r=new Read();if(!File.Exists(path))return r;using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var m=new MemoryStream()){f.CopyTo(m);r.Bytes=m.ToArray();}
   int from=0;string before="";for(int i=0;i<r.Bytes.Length;i++){
    if(r.Bytes[i]!=(byte)'\n')continue;string line=Encoding.UTF8.GetString(r.Bytes,from,i-from);int cut=line.StartsWith(A,StringComparison.Ordinal)&&line.EndsWith("}",StringComparison.Ordinal)?line.IndexOf(B,StringComparison.Ordinal):-1;NetLine e=null;string hash=null;
    if(cut>0){hash=line.Substring(A.Length,cut-A.Length);string body=line.Substring(cut+B.Length,line.Length-1-cut-B.Length);if(History.Hash(before+body,32)==hash)try{e=Js().Deserialize<NetLine>(body);}catch(Exception){}}
    if(e==null||e.Kind==null){r.Flaw="linha "+(r.Lines.Count+1)+" ilegível ou alterada";return r;}r.Lines.Add(e);r.Hashes.Add(hash);before=hash;from=i+1;r.Size=from;
   }r.Torn=from<r.Bytes.Length;return r;
  }
  // Every line has to be possible after the one before it. The money is counted again here, and never copied from the file.
  string Apply(NetLine e){
   const double near=1e-6;double cash=Cash;if(e.Seq!=seq+1)return "falta uma linha";
   if(e.Kind==NetLine.Open){if(seq!=0)return "abertura repetida";if(!(e.Cash>0))return "saldo inicial inválido";Start=cash=High=e.Cash;}else if(seq==0)return "livro sem abertura";
   if(e.Kind==NetLine.Buy){var p=e.Position;if(p==null||p.Rules==null||string.IsNullOrEmpty(p.Id)||!(p.Tokens>0)||!(p.Spent>0)||Math.Abs(p.Cost-p.Spent)>near||p.Proceeds!=0||Bought.Any(x=>x.Id==p.Id))return "compra inválida";try{p.Key(Chain);}catch(ArgumentException){return "compra de um ativo inválido";}if(p.Spent>cash+near)return "compra maior que o caixa";cash-=p.Spent;if(Math.Abs(cash-e.Cash)>near)return "o caixa não confere";Bought.Add(p.Copy());Positions.Add(p);}
   else if(e.Kind==NetLine.Sell){
    var s=e.Sale;var p=s==null?null:Positions.FirstOrDefault(x=>x.Id==s.PositionId);if(p==null)return "venda sem posição";if(!(s.Tokens>0)||s.Tokens>p.Tokens*(1+1e-9)||s.Received<0||double.IsNaN(s.Received)||double.IsInfinity(s.Received)||Sales.Any(x=>x.Id==s.Id))return "venda inválida";
    double part=s.Last?1:s.Tokens/p.Tokens,cost=p.Cost*part;if(!s.Last&&part>=1-1e-9)return "venda parcial de tudo";if(Math.Abs(s.Cost-cost)>near||Math.Abs(s.Pnl-(s.Received-cost))>near)return "resultado da venda não confere";double all=p.Proceeds+s.Received-p.Spent;if(s.Last&&!(Math.Abs((s.TotalPnl??double.NaN)-all)<=near))return "resultado da posição não confere";
    cash+=s.Received;if(Math.Abs(cash-e.Cash)>near)return "o caixa não confere";p.Proceeds+=s.Received;p.Approved=true;if(s.Last)Positions.Remove(p);else{p.Tokens-=s.Tokens;p.Cost-=cost;p.Partial=true;}Sales.Add(s);}
   else if(e.Kind==NetLine.Mark){High=Math.Max(High,e.High);foreach(var m in e.Marks??new List<NetPosition>()){var p=Positions.FirstOrDefault(x=>x.Id==m.Id);if(p!=null)Look(p,m);}}
   else if(e.Kind==NetLine.Hold)Blocked=e.Note;else if(e.Kind==NetLine.Release)Blocked=null;else if(e.Kind!=NetLine.Open)return "tipo de linha desconhecido";
   if(Math.Abs(cash-e.Cash)>near)return "o caixa não confere";Cash=cash;seq=e.Seq;return null;
  }
  static void Look(NetPosition p,NetPosition m){p.PeakPct=Math.Max(p.PeakPct,m.PeakPct);p.BestPct=m.BestPct;p.WorstPct=m.WorstPct;p.BestAt=m.BestAt;p.WorstAt=m.WorstAt;p.SellTax=m.SellTax??p.SellTax;}
  void Clear(){Positions.Clear();Sales.Clear();Bought.Clear();Cash=High=Start=0;seq=0;last="";Blocked=null;}
  // How many lines from the beginning are good, by the hashes and by the accounts.
  int Good(Read r,out string why){Clear();why=r.Flaw;for(int i=0;i<r.Lines.Count;i++){string x=Apply(r.Lines[i]);if(x!=null){why="linha "+(i+1)+": "+x;return i;}}return r.Lines.Count;}
  // Throws when the files exist and the disk does not let them be read: a wallet that was not read never begins again from the initial balance.
  // The purchases stop in the same writing that makes the files good again: if the disk refuses, nothing changed, and the next opening finds the damage again.
  // A file of zero bytes, without a copy and without evidence of before, is a creation that a power cut stopped: there was never an operation. Everything else that cannot be read stops the wallet.
  bool kept;
  public void Load(){
   Notes.Clear();var first=new FileInfo(PathOf(0));if(first.Exists&&first.Length==0&&!File.Exists(PathOf(1))&&!Directory.Exists(Path.Combine(Folder,"evidencias"))){Clear();sizes[0]=sizes[1]=0;return;}
   var both=new[]{ReadFile(PathOf(0)),ReadFile(PathOf(1))};var good=new int[2];var why=new string[2];for(int i=0;i<2;i++)good[i]=Good(both[i],out why[i]);if(both.All(r=>r.Bytes==null)){Clear();return;}
   int use=good[1]>good[0]?1:0;var best=both[use];var other=both[1-use];int n=good[use];string w;
   // Two different stories are not a longer and a shorter one. The first line that differs is where the doubt begins.
   int same=Math.Min(good[0],good[1]);bool split=same>0&&both[0].Hashes[same-1]!=both[1].Hashes[same-1];
   Good(new Read{Lines=ReadAgain(PathOf(use)).Take(n).ToList()},out w);last=n==0?"":best.Hashes[n-1];string flaw=split?"o livro e a cópia contam histórias diferentes":why[use]!=null?why[use]:n==0?"nenhuma linha legível":null;
   if(n==0&&flaw!=null)throw new InvalidDataException("O livro da carteira está ilegível: "+flaw+". Nada foi apagado: os arquivos continuam na pasta redes-paper/"+Path.GetFileName(Folder)+" dos dados do programa.");
   bool lost=other.Bytes!=null&&good[1-use]<n&&why[1-use]!=null;
   if(flaw!=null||lost||best.Torn||other.Torn||other.Bytes==null||good[1-use]!=n){
    // What was found stays as it is, in another folder, and both files are written again with the good part.
    if((flaw!=null||lost)&&!kept){Keep(both);kept=true;}if(best.Torn||other.Torn)Notes.Add("A última linha tinha sido cortada no meio da gravação. Ela nunca valeu.");if(lost&&flaw==null)Notes.Add("Um dos dois arquivos estava danificado e foi refeito com o outro. Nada se perdeu.");
    long size=0;if(n>0){int seen=0;while(seen<n)if(best.Bytes[size++]==(byte)'\n')seen++;}var part=best.Bytes==null?new byte[0]:best.Bytes.Take((int)size).ToArray();
    if(flaw!=null){string hash;var e=Stamp(new NetLine{Kind=NetLine.Hold,Note="Livro danificado: "+flaw+". O que podia ser provado foi recuperado, e os originais foram guardados.",Cash=Cash});part=part.Concat(new UTF8Encoding(false).GetBytes(Text(last,Js().Serialize(e),out hash))).ToArray();w=Apply(e);if(w!=null)throw new InvalidDataException("Livro da rede: "+w);last=hash;}
    for(int i=0;i<2;i++)Replace(PathOf(i),part);
   }
   for(int i=0;i<2;i++)sizes[i]=File.Exists(PathOf(i))?new FileInfo(PathOf(i)).Length:0;
  }
  static List<NetLine> ReadAgain(string path){return ReadFile(path).Lines;} // objects of their own: Apply changes the positions of the lines
  void Keep(Read[] both){string to=Path.Combine(Folder,"evidencias");Directory.CreateDirectory(to);string stamp=DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture);for(int i=0;i<2;i++)if(both[i].Bytes!=null)File.WriteAllBytes(Path.Combine(to,stamp+"-"+(i==0?Name:Twin)),both[i].Bytes);}
  static void Replace(string path,byte[] all){if(Broken!=null){var x=Broken(path);if(x!=null)throw x;}string tmp=path+".tmp";using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){f.Write(all,0,all.Length);f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}

  // ---- Writing. False = the disk refused, the operation did not happen and Fault says why.
  void Write(int i,byte[] b){
   string path=PathOf(i);if(Broken!=null){var x=Broken(path);if(x!=null)throw x;}
   using(var f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read)){if(f.Length<sizes[i])throw new IOException("o arquivo encolheu fora do programa");if(f.Length>sizes[i])f.SetLength(sizes[i]);f.Position=sizes[i];try{f.Write(b,0,b.Length);f.Flush(true);}catch{try{f.SetLength(sizes[i]);}catch(Exception){}throw;}}sizes[i]+=b.Length;
  }
  NetLine Stamp(NetLine e){e.Seq=seq+1;e.At=Ms(DateTime.UtcNow);e.Build=build;return e;}
  bool Append(NetLine e){
   Stamp(e);string hash,text=Text(last,Js().Serialize(e),out hash);var bytes=new UTF8Encoding(false).GetBytes(text);
   try{Directory.CreateDirectory(Folder);for(int i=0;;i++)try{Write(0,bytes);break;}catch(Exception x){if(i==2||!(x is IOException||x is UnauthorizedAccessException))throw;System.Threading.Thread.Sleep(40);}}
   catch(Exception x){if(!(x is IOException||x is UnauthorizedAccessException))throw;Fault="gravação recusada: "+x.GetType().Name;return false;}
   // From here the operation exists. The second file that refuses is written again whole at the next line, and at the next opening.
   string flaw=Apply(e);if(flaw!=null){Undo(bytes.Length);throw new InvalidOperationException("Livro da rede: "+flaw);}last=hash;Fault=null;
   try{if(twinOwed){Replace(PathOf(1),File.ReadAllBytes(PathOf(0)));sizes[1]=sizes[0];twinOwed=false;}else Write(1,bytes);}catch(Exception x){if(!(x is IOException||x is UnauthorizedAccessException))throw;twinOwed=true;}return true;
  }
  void Undo(int n){sizes[0]-=n;using(var f=new FileStream(PathOf(0),FileMode.Open,FileAccess.Write,FileShare.Read)){f.SetLength(sizes[0]);f.Flush(true);}}
  public bool Begin(double start){return Opened||Append(new NetLine{Kind=NetLine.Open,Cash=start});}
  public bool Buy(NetPosition p){return Append(new NetLine{Kind=NetLine.Buy,Position=p,Cash=Cash-p.Spent});}
  // Received comes from the account of the sale. The rest is calculated here.
  public NetSale Sell(NetPosition p,double tokens,double received,double price,string reason,DateTime at,double minutes,bool last,bool drained){
   var s=new NetSale{Id=p.Id+"-"+(Sales.Count(x=>x.PositionId==p.Id)+1),PositionId=p.Id,Address=p.Address,Symbol=p.Symbol,Cohort=p.Cohort,Reason=reason,At=Ms(at),Price=price,Tokens=last?p.Tokens:tokens,Received=received,Minutes=minutes,Last=last,Drained=drained};
   s.Cost=last?p.Cost:p.Cost*(tokens/p.Tokens);s.Pnl=received-s.Cost;if(last){s.TotalPnl=p.Proceeds+received-p.Spent;s.TotalPct=s.TotalPnl/p.Spent*100;}return Append(new NetLine{Kind=NetLine.Sell,Sale=s,Cash=Cash+received})?s:null;
  }
  public bool Mark(double high){return Append(new NetLine{Kind=NetLine.Mark,Cash=Cash,High=high,Marks=Positions.Select(p=>new NetPosition{Id=p.Id,PeakPct=p.PeakPct,BestPct=p.BestPct,WorstPct=p.WorstPct,BestAt=p.BestAt,WorstAt=p.WorstAt,SellTax=p.SellTax}).ToList()});}
  public bool Release(string who){return Append(new NetLine{Kind=NetLine.Release,Note=who,Cash=Cash});}
  public bool Already(string address){return Bought.Any(p=>p.Address==address);}
 }
}
