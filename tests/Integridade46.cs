// Rodada P1.1, frente A: o laboratorio 46 do Claude Duet (recuperacao apos queda) contra o aplicativo de verdade. So dados ficticios.
// As quatro regressoes do laboratorio estao aqui com a mesma condicao, e cada uma ganhou os casos que ele deixou de fora.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BNBEnsaio46;

namespace BNBIntelligence {
 public partial class MainForm {
  int SoldIn(string wallet){return books[wallet].History.Count(x=>x.Side==Ledger.Sale);}
  static string BareWallet(string data,string path){foreach(var x in Directory.GetFiles(Path.Combine(data,"backups")))File.Delete(x);File.Delete(path);File.Delete(path+".bak");return path;}

  // ---- A1. The studies hear about an operation after it is in the wallet and on the disk.
  static void Lab46Notice(){
   string d=NewFolder();var heard=new List<string>();try{using(var f=Open(d)){
     Func<int> disk=()=>{var b=f.js.Deserialize<Book>(File.ReadAllText(f.BookPath(W)));return b.History.Count;};
     Moments.Listen("lab46",m=>{if(m.Kind==MomentKind.Exit||m.Kind==MomentKind.Entry)heard.Add(m.Kind+" "+f.books[W].History.Count+" "+disk());});
     f.Purchase(CA,PoolA,1,5);f.Sale(0,1.3,.5);f.Sale(0,1.2);Check(string.Join("|",heard)=="Entry 1 1|Exit 2 2|Exit 3 3","operacao, memoria e disco na mesma conta: "+string.Join("|",heard));
     // Two operations of one step are saved together. Both are told after that save, in the order in which they happened.
     heard.Clear();f.Together(()=>{f.Purchase(Other,PoolB,2,7);f.Sale(0,2.2);Check(heard.Count==0,"nada e contado antes da gravacao");});Check(string.Join("|",heard)=="Entry 5 5|Exit 5 5","as duas depois da gravacao unica: "+string.Join("|",heard));
     // A step that fails in the middle still tells what was done, once.
     heard.Clear();string wrong=null;try{f.Together(()=>{f.Purchase(CA,PoolA,1,5);throw new InvalidOperationException("teste");});}catch(InvalidOperationException e){wrong=e.Message;}Check(wrong=="teste"&&heard.Count==1&&heard[0]=="Entry 6 6","passo interrompido: "+string.Join("|",heard));heard.Clear();f.Together(()=>{});Check(heard.Count==0,"e nao repete depois");}
    // At each write of the save nobody has heard about the operation yet, so a stop there leaves no study with an operation that the wallet does not have.
    heard.Clear();var early=new List<string>();using(var f=Open(d)){LedgerFile.Broken=(s,p)=>{if(p.Contains("shared"))early.Add(s+" "+heard.Count);return null;};f.Sale(0,1.1);LedgerFile.Broken=null;Check(early.Contains("diario 0")&&early.Contains("arquivo 0")&&early.All(x=>x.EndsWith(" 0"))&&heard.Count==1,"nenhum aviso antes de cada gravacao: "+string.Join("|",early));}
    using(var f=Open(d))Check(f.SoldIn(W)==4&&f.IntegrityHold(W)==null,"e a venda esta na carteira: "+f.SoldIn(W));
   }finally{LedgerFile.Broken=null;Moments.Silence("lab46");}Remove(d);
  }

  // ---- A3. The peak that the trailing stop uses reaches the disk with the partial sale.
  static void Lab46Peak(FakeNet net){
   var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string d=NewFolder(),main;double peak;try{
    using(var f=Open(d)){f.Hold(W);main=f.BookPath(W);pool.Price=1.5;f.Pass();var p=f.books[W].Positions.Single();peak=p.PeakPnl;Check(p.Partial&&peak>12,"parcial feita, pico "+peak);}
    File.Copy(main+".bak",main,true);File.Delete(main+".bak");using(var f=Open(d)){var p=f.books[W].Positions.Single();Check(p.Partial&&Close(p.PeakPnl,peak),"pico depois da queda: "+p.PeakPnl+" em vez de "+peak);}
   }finally{net.Pools.Clear();}Remove(d);
  }

  // ---- A4. The program closes while the wallet cannot be saved.
  static int KeptSales(MainForm f){Check(f.journal.Store.Flush(),"historico lido");return f.journal.Read(new HistoryFilter{Types=new[]{History.Operation}}).Count(e=>e.Text("lado")==Ledger.Sale);}
  static void Lab46Closing(){Rescues(()=>{
   // The place of the wallet file is taken, and the rest of the disk works.
   string d=NewFolder(),main;byte[] saved;
   using(var f=Open(d)){f.HealthHeartbeat("Inicio");f.Hold(W);f.book=f.books[W];main=f.BookPath(W);saved=File.ReadAllBytes(main);File.Delete(main);Directory.CreateDirectory(main);
    f.SellCore(f.book.Positions[0],f.tokens[CA],1,"teste",true);Check(f.storageFault,"gravacao recusada");f.closing=true;Check(f.FinalSave(),"a venda esta no diario: o fechamento e normal");f.HealthHeartbeat("Encerramento");Check(f.journal.Store.Flush(),"historico gravado");}
   Directory.Delete(main);File.WriteAllBytes(main,saved);using(var f=Open(d)){f.HealthHeartbeat("Inicio");int kept=KeptSales(f);Check(f.SoldIn(W)==1&&kept==1,"vendas na carteira "+f.SoldIn(W)+", no historico permanente "+kept);f.closing=true;}Remove(d);
   // Nothing accepts the operation, except the permanent history, which is in another folder. It may not tell a sale that the wallet will lose.
   d=NewFolder();
   using(var f=Open(d)){f.HealthHeartbeat("Inicio");f.Hold(W);f.book=f.books[W];LedgerFile.Broken=(s,p)=>new IOException("Espaco insuficiente no disco");f.SellCore(f.book.Positions[0],f.tokens[CA],1,"teste",true);f.HealthHeartbeat("Heartbeat");
    Check(KeptSales(f)==0,"venda so na memoria: o historico permanente espera");f.closing=true;int asked=0;Check(!f.FinalSave(x=>{asked++;return false;})&&asked==1,"a perda e perguntada uma vez");f.HealthHeartbeat("Fechamento sem gravacao");Check(KeptSales(f)==0,"e nao entra no historico ao fechar");}
   LedgerFile.Broken=null;using(var f=Open(d)){f.HealthHeartbeat("Inicio");Check(f.SoldIn(W)==0&&KeptSales(f)==0&&f.books[W].Positions.Count==1,"a posicao segue aberta, e ninguem conta a venda");Check(f.IntegrityHold(W)==null&&BookIssue(f.books[W],300)==null,"conta fechada");
    var ends=f.journal.Read(new HistoryFilter{Types=new[]{History.SessionEnd}}).ToArray();Check(ends.All(e=>e.Text("fechou_bem")!="True"&&e.Text("fechou_bem")!="true"),"a sessao que perdeu uma operacao nao conta como bem encerrada");f.closing=true;}Remove(d);
   // The disk comes back while the program is open: the history receives what was waiting, once.
   d=NewFolder();using(var f=Open(d)){f.HealthHeartbeat("Inicio");f.Hold(W);f.book=f.books[W];LedgerFile.Broken=(s,p)=>new IOException("Espaco insuficiente no disco");f.SellCore(f.book.Positions[0],f.tokens[CA],1,"teste",true);f.HealthHeartbeat("Heartbeat");
    LedgerFile.Broken=null;f.storageNext=DateTime.MinValue;f.RetryStorage();f.HealthHeartbeat("Heartbeat");f.HealthHeartbeat("Heartbeat");Check(!f.storageFault&&KeptSales(f)==1,"depois da gravacao, a venda entra no historico uma vez: "+KeptSales(f));f.closing=true;}Remove(d);
  });}

  // ---- A5. The exchange of the files stopped half way: the old version is the copy, and the new one is whole in the .tmp.
  static void Lab46Temporary(){
   foreach(bool ledger in new[]{true,false})foreach(bool copy in new[]{true,false}){
    string d=NewFolder(),main,tag=(ledger?"com":"sem")+" diario, "+(copy?"com":"sem")+" copia";byte[] before,after;using(var f=Open(d)){f.Hold(W);f.book=f.books[W];main=f.BookPath(W);before=File.ReadAllBytes(main);f.SellCore(f.book.Positions[0],f.tokens[CA],1,"teste",true);after=File.ReadAllBytes(main);}
    BareWallet(d,main);if(copy)File.WriteAllBytes(main+".bak",before);File.WriteAllBytes(main+".tmp",after);if(!ledger)File.Delete(main+".diario");
    using(var f=Open(d)){Check(!f.storageFault&&f.books[W].Positions.Count==0&&f.SoldIn(W)==1,tag+": a venda completa em .tmp foi usada: "+f.storageIssue);Check(f.IntegrityHold(W)==null&&f.recoveries.Count==0&&f.integrityNotes.Count==1&&!File.Exists(main+".tmp"),tag+": anotado, sem bloqueio: "+string.Join(" ",f.integrityNotes.Concat(f.recoveries)));}
    using(var f=Open(d))Check(f.SoldIn(W)==1&&f.integrityNotes.Count==0,tag+": a segunda abertura e normal");
    // The .tmp was cut: it proves nothing, and the copy is used as before.
    if(copy){File.Delete(main);File.WriteAllBytes(main+".bak",before);File.WriteAllBytes(main+".tmp",after.Take(after.Length/2).ToArray());using(var f=Open(d))Check(!f.storageFault&&f.SoldIn(W)==(ledger||File.Exists(main+".diario")?1:0),tag+": .tmp cortado nao e usado: "+f.SoldIn(W));}Remove(d);
   }
   // The .tmp is older than the copy: the copy wins. And with the main file whole, the .tmp is never read.
   {string d=NewFolder(),main;byte[] before,after;using(var f=Open(d)){f.Hold(W);f.book=f.books[W];main=f.BookPath(W);before=File.ReadAllBytes(main);f.SellCore(f.book.Positions[0],f.tokens[CA],1,"teste",true);after=File.ReadAllBytes(main);}
    BareWallet(d,main);File.Delete(main+".diario");File.WriteAllBytes(main+".bak",after);File.WriteAllBytes(main+".tmp",before);using(var f=Open(d))Check(f.SoldIn(W)==1&&f.IntegrityHold(W)!=null,"copia mais nova que o .tmp: ela vence, e sem diario a carteira espera a pessoa");
    File.WriteAllBytes(main,after);File.WriteAllBytes(main+".tmp",before);using(var f=Open(d))Check(f.SoldIn(W)==1,"arquivo principal inteiro: o .tmp nao importa");Remove(d);}
  }

  // ---- The first opening and the first purchase, when there is still no journal, no copy or no wallet file.
  static void Lab46FirstOpening(){Rescues(()=>{
   foreach(var step in new[]{"diario","diario-fim","arquivo"}){
    string d=NewFolder(),after;using(var f=Open(d)){bool stopped=false;LedgerFile.Broken=(s,p)=>s==step&&p.Contains("shared")?new Outage():null;try{f.Purchase(CA,PoolA,1,5);}catch(Outage){stopped=true;}LedgerFile.Broken=null;after=Accounts(f.books[W]);Check(stopped||f.storageFault,step+": interrompida");}
    using(var f=Open(d)){bool whole=Accounts(f.books[W])==after;Check(!f.storageFault&&f.IntegrityHold(W)==null&&BookIssue(f.books[W],300)==null,"primeira compra, queda em "+step+": abre: "+f.storageIssue);Check(step=="arquivo"?whole&&File.Exists(f.BookPath(W)):whole||f.books[W].History.Count==0,step+": a compra inteira ou nenhuma: "+Accounts(f.books[W]));
     f.Purchase(Other,PoolB,2,7);string more=Accounts(f.books[W]);Check(Reread(d)==more,step+": segue gravando");}Remove(d);
   }
   // The first line of the journal was cut by the power: nothing was in the wallet yet.
   {string d=NewFolder(),path;using(var f=Open(d))path=f.BookPath(W);File.WriteAllText(path+".diario","{\"hash\":\"00");using(var f=Open(d))Check(!f.storageFault&&f.books[W].History.Count==0&&f.IntegrityHold(W)==null,"primeira linha cortada: carteira nova: "+f.storageIssue+f.IntegrityHold(W));Remove(d);}
   // Without the wallet and with a damaged journal, nothing is invented.
   {string d=NewFolder(),path;using(var f=Open(d)){f.Purchase(CA,PoolA,1,5);f.Sale(0,1.2,.5);path=f.BookPath(W);}BareWallet(d,path);var x=File.ReadAllLines(path+".diario");x[1]="{"+x[1];File.WriteAllText(path+".diario",string.Join("\n",x)+"\n");using(var f=Open(d))Check(f.storageFault&&!File.Exists(path),"diario danificado e sem carteira: para e nao recria");Remove(d);}
   // A6. An old and valid file was already in place when the journal began. The permanent history knows what came after it.
   foreach(bool old in new[]{true,false}){string d=NewFolder(),path,early;using(var f=Open(d)){f.HealthHeartbeat("Inicio");f.Purchase(CA,PoolA,1,5);path=f.BookPath(W);early=File.ReadAllText(path);System.Threading.Thread.Sleep(20);f.Sale(0,1.3);f.HealthHeartbeat("Heartbeat");Check(f.journal.Store.Flush(),"historico gravado");f.closing=true;}
    File.Delete(path+".diario");if(old)File.WriteAllText(path,early);using(var f=Open(d)){f.HealthHeartbeat("Inicio");Check(f.IntegrityHold(W)==null,"o arquivo, sozinho, parece certo");Check(f.journal.Store.Flush(),"historico lido");Check(f.journal.Store.Flush(),"historico lido");Wait(f.CrossCheck());
     Check((f.IntegrityHold(W)!=null)==old,old?"primeira abertura com arquivo antigo: o historico permanente mostra a venda que falta, e as entradas esperam":"primeira abertura com o arquivo certo: nada muda: "+f.IntegrityHold(W));
     if(old)Check(f.Release(W,"aceita no teste")==null&&f.IntegrityHold(W)==null,"a pessoa decide");f.closing=true;}
    if(old)using(var f=Open(d)){f.HealthHeartbeat("Inicio");Check(f.journal.Store.Flush(),"historico lido");Check(f.journal.Store.Flush(),"historico lido");Wait(f.CrossCheck());Check(f.IntegrityHold(W)==null,"o que foi aceito nao e perguntado de novo: "+f.IntegrityHold(W));f.closing=true;}Remove(d);}
  });}

  // ---- The independent ledger of the laboratory: cents in whole numbers and quantity in decimal, without any account of the app.
  static void Lab46Ledger(){
   var inv=CultureInfo.InvariantCulture;var own=VetoresLivro.Rodar();Check(own.Count==0,"o livro independente confere com os proprios vetores: "+string.Join("; ",own));Check(VetoresLivro.Contas.Length==12&&VetoresLivro.Sequencias.Length==16&&VetoresLivro.Janelas.Length==48,"12 contas, 16 sequencias e 48 janelas");
   foreach(var c in VetoresLivro.Contas){double x=double.Parse(c[1],inv),p=double.Parse(c[2],inv),want=double.Parse(c[3],inv);double got=c[0]=="compra"?PaperMath.Buy(x/100,.06,.8,1,1,50000)/p:PaperMath.Sell(x*p,.06,.8,1,1,50000,false)*100;
    Check(c[0]=="compra"?Math.Abs(got-want)<=1e-9*Math.Max(1,want):Math.Abs(got-want)<=.5+1e-6,"conta "+string.Join(" ",c)+": o aplicativo da "+got.ToString("R",inv));}
   // Each sequence is written in a wallet of the app as another program would do it, without any protection. Then the app says if the account closes.
   foreach(var s in VetoresLivro.Sequencias){
    string d=NewFolder();bool conflict=s[1]=="CONFLITO",repeated=s[0].EndsWith("repetida, igual")||s[0].EndsWith("repetido, igual"),unseen=s[0]=="venda maior que a posição";
    using(var f=Open(d)){var b=f.books[W];int step=0;foreach(var line in s.Skip(2)){var c=line.Split('|');if(c[0]=="abertura"){Check(b.Cash*100==double.Parse(c[4],inv),"mesma abertura");continue;}Write46(b,c,DateTime.Now.AddSeconds(++step-60));f.SaveBook();}
     string hold=f.IntegrityHold(W),issue=BookIssue(b,300);
     if(unseen)Check(hold==null&&issue==null,"limite conhecido: o historico do aplicativo nao guarda a quantidade vendida: "+hold+issue);
     else if(conflict||repeated)Check((hold??issue)!=null&&f.Stop()!=null,s[0]+": notada, e as entradas esperam: "+hold+" "+issue);
     else{Check(hold==null&&issue==null,s[0]+": conta fechada: "+hold+" "+issue);var e=s[1].Split('|').Select(v=>double.Parse(v,inv)).ToArray();Func<double,double> cents=v=>Math.Round(v*100,6);
      Check(cents(b.Cash)==e[0]&&b.Positions.Count==e[1]&&cents(b.Positions.Sum(p=>p.Cost))==e[2]&&cents(b.History.Sum(t=>t.Pnl??0))==e[3]&&Math.Abs(b.Positions.Sum(p=>p.Qty)-e[4])<1e-9&&b.History.Count==e[5],s[0]+": caixa, posicoes, custo, resultado, quantidade e operacoes do livro independente");
      string now=Accounts(b);using(var g=Open(d))Check(Accounts(g.books[W])==now&&Verdict(g).Proven,s[0]+": igual depois de abrir de novo");}}
    Remove(d);}
   // What the known limit needs cannot be done by the app: a sale takes a share of the position, and the two shares in use are the half and the whole.
   {string d=NewFolder();using(var f=Open(d)){f.Purchase(CA,PoolA,1,5);double q=f.book.Positions[0].Qty,cost=f.book.Positions[0].Cost;f.Sale(0,1.2,.5);var p=f.book.Positions[0];Check(Close(p.Qty,q/2)&&Close(p.Cost,cost/2)&&f.IntegrityHold(W)==null,"meia venda real: metade da quantidade e do custo");f.Sale(0,1.2);Check(f.book.Positions.Count==0&&f.IntegrityHold(W)==null,"e o resto");}Remove(d);}
  }
  static void Write46(Book b,string[] c,DateTime at){
   var inv=CultureInfo.InvariantCulture;Func<int,double> n=i=>double.Parse(c[i],NumberStyles.Float,inv);double value=n(4)/100,qty=n(5);
   if(c[0]=="compra"){b.Cash=Math.Round(b.Cash-value,9);b.Positions.Add(new Position{PositionId=c[2],Address=c[3],Symbol="L46",Engine="lab46",Qty=qty,Cost=value,InitialCost=value,Created=at.ToUniversalTime()});b.History.Add(new Trade{Side=Ledger.Purchase,Symbol="L46",Engine="lab46",Address=c[3],PositionId=c[2],Amount=value,Time=at});return;}
   bool all=c[6]=="1";double cost=n(7)/100;var p=b.Positions.FirstOrDefault(x=>x.PositionId==c[2]);double before=p==null?0:p.Proceeds,first=p==null?cost:p.InitialCost;b.Cash=Math.Round(b.Cash+value,9);
   b.History.Add(new Trade{Side=Ledger.Sale,Symbol="L46",Engine="lab46",Address=c[3],PositionId=c[2],Amount=value,Pnl=Math.Round(value-cost,9),OutcomePnl=all?Math.Round(before+value-first,9):(double?)null,Time=at});
   if(p==null)return;if(all)b.Positions.Remove(p);else{p.Qty-=qty;p.Cost=Math.Round(p.Cost-cost,9);p.Proceeds=Math.Round(p.Proceeds+value,9);p.Partial=true;}
  }

  // ---- The 48 openings of the laboratory: how the session ended, how long it was away and what changed, against the counting that the app uses.
  static void Lab46Windows(){
   var kinds=new Dictionary<string,Compatibility.Verdict>{{"mesma",Same526},{"compativel",Compatible526},{"nova_coorte",New526},{"recontagem",new Compatibility.Verdict{Change=Change.Recount,Why="teste"}}};
   var a=new StabilityLog("1");var t=T526;a.Enter(Run526("1","k"),New526,false,t);a.Beat(t,Working(t));for(int i=0;i<1200;i++){t=t.AddSeconds(30);a.Beat(t,Working(t),30);}t=t.AddSeconds(300);a.Beat(t,Working(t),300);for(int i=0;i<1201;i++){t=t.AddSeconds(30);a.Beat(t,Working(t),30);}
   Check(a.Current.Length.TotalSeconds==36030&&a.Time.ValidSeconds==72030,"o mesmo ponto de partida do laboratorio: "+a.Current.Length.TotalSeconds+" e "+a.Time.ValidSeconds);
   foreach(var j in VetoresLivro.Janelas){string kind=j[2];var b=Reopen(a,kind=="mesma"?"1":"2",kind=="nova_coorte"?"k2":"k",kinds[kind],j[0]=="sim",t.AddSeconds(int.Parse(j[1])));double run=b.Current==null?0:b.Current.Length.TotalSeconds,sum=b.Time.ValidSeconds;
    Check(run==double.Parse(j[3])&&sum==double.Parse(j[4]),"janela "+string.Join(" ",j)+": seguida "+run+", acumulada "+sum);}
  }
 }
}
