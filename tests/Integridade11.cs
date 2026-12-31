// Rodada P1.1, frente A: integridade financeira das carteiras. So dados ficticios, em pastas temporarias.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 public partial class MainForm {
  static partial void VaultTests(Dictionary<string,Action> to,FakeNet net){foreach(var s in new Dictionary<string,Action>{
   {"p1.1 integridade queda no meio",LedgerCrashPoints},{"p1.1 integridade copia antiga",LedgerStale},{"p1.1 integridade fechar com falha",LedgerClosing},{"p1.1 integridade corrupcao",LedgerDamage},{"p1.1 integridade venda interrompida",LedgerBrokenSale},
   {"p1.1 integridade divergencias",LedgerDifferences},{"p1.1 integridade versao anterior",LedgerDowngrade},{"p1.1 integridade historico permanente",LedgerCross},{"p1.1 integridade sorteio",()=>LedgerRandom(140,11)},{"p1.1 integridade evidencias",LedgerFacts},{"p1.1 integridade custo",LedgerCost},
   {"p1.1 revisao primeira linha",ReviewFirstLine},{"p1.1 revisao bloqueio",ReviewBlock},{"p1.1 revisao copia de emergencia",ReviewRescue},{"p1.1 revisao arquivo ocupado",ReviewLocked},{"p1.1 revisao posicoes repetidas",ReviewTwins},{"p1.1 revisao filas",ReviewLanes},{"p1.1 integridade lab46 aviso",Lab46Notice},{"p1.1 integridade lab46 pico",()=>Lab46Peak(net)},{"p1.1 integridade lab46 fechar",Lab46Closing},{"p1.1 integridade lab46 temporario",Lab46Temporary},{"p1.1 integridade lab46 primeira abertura",Lab46FirstOpening},{"p1.1 integridade lab46 livro",Lab46Ledger},{"p1.1 integridade lab46 janelas",Lab46Windows}})to[s.Key]=s.Value;}

  // ---- Tools
  static Token Sound(string ca,string pool,double price){var t=Quote(pool,price);t.Address=ca;Safe(t);return t;}
  void Know(Token t){tokens[t.Address]=t;TrackQuotes(new[]{t});}
  bool Purchase(string ca,string pool,double price,double size){book=books[W];var t=Sound(ca,pool,price);Know(t);return BuyCore(t,size,"teste",null,"Momentum");}
  void Sale(int position,double price,double part=1){book=books[W];var p=book.Positions[position];var t=Sound(p.Address,p.EntryPair,price);Know(t);SellCore(p,t,part,"teste",true);}
  // Money, positions and operations of the wallet. Two equal texts = the same accounts.
  static string Accounts(Book b){return b.Cash.ToString("G10")+"|"+string.Join(";",b.Positions.OrderBy(p=>p.Address).Select(p=>p.Address+" "+p.PositionId+" "+p.Qty.ToString("G10")+" "+p.Cost.ToString("G10")+" "+p.Proceeds.ToString("G10")+" "+p.Partial))+"|"+string.Join(";",b.History.Select(t=>t.Side+" "+t.PositionId+" "+t.Amount.ToString("G10")+" "+(t.Pnl??0).ToString("G10")+" "+(t.OutcomePnl??0).ToString("G10")));}
  static string Reread(string data,string wallet=W){using(var f=Open(data)){Check(!f.storageFault,"abre sem parada: "+f.storageIssue);return Accounts(f.books[wallet]);}}
  string Stop(string wallet=W){string s=null;ViewBook(wallet,()=>s=RiskStop());return s;}
  static WalletIntegrity Verdict(MainForm f,string wallet=W){return f.WalletChecks().Single(x=>x.Wallet==wallet);}
  static string[] Cases(string data){string d=Path.Combine(data,"evidencias-integridade");return Directory.Exists(d)?Directory.GetDirectories(d):new string[0];}
  static void Remove(string data){LedgerFile.Broken=null;using(var f=Open(data)){}Directory.Delete(data,true);}
  static void Rescues(Action step){string old=RescueRoot;RescueRoot=NewFolder();try{step();}finally{LedgerFile.Broken=null;Directory.Delete(RescueRoot,true);RescueRoot=old;}}
  // Stands for the power going out: the write stops here and nothing after it runs.
  sealed class Outage:Exception{}

  // ---- 1. The program stops at each step of a purchase, of a partial sale and of a final sale.
  static void LedgerCrashPoints(){Rescues(()=>{
   foreach(var act in new[]{"compra","parcial","total"})foreach(var step in new[]{"diario","diario-meio","diario-fim","arquivo"}){
    string data=NewFolder(),before,after,tag=act+", queda em "+step;string ledger;
    using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);if(act=="total")f.Sale(0,1.4,.5);before=Accounts(f.books[W]);ledger=f.LedgerPath(W);long size=new FileInfo(ledger).Length;
     Action run=()=>{if(act=="compra")f.Purchase(Other,PoolB,2,7);else f.Sale(0,1.3,act=="parcial"?.5:1);};
     LedgerFile.Broken=(s,p)=>s==(step=="diario-meio"?"diario-fim":step)&&p.Contains("shared")?new Outage():null;bool stopped=false;try{run();}catch(Outage){stopped=true;}LedgerFile.Broken=null;after=Accounts(f.books[W]);
     Check(stopped||f.storageFault,tag+": interrompida");Check(before!=after,tag+": a operacao existia na memoria");
     if(step=="diario-meio"){byte[] all=File.ReadAllBytes(ledger);Check(all.Length==size,tag+": o trecho recusado foi desfeito");File.AppendAllText(ledger,"{\"hash\":\"0011\",\"anterior\":\"");} // what a power cut leaves: half a line
    }
    using(var f=Open(data)){string now=Accounts(f.books[W]);Check(!f.storageFault&&BookIssue(f.books[W],300)==null,tag+": conta fechada");Check(now==before||now==after,tag+": a operacao inteira ou nenhuma: "+now);
     Check(step!="arquivo"||now==after,tag+": o que chegou ao diario volta");Check(f.IntegrityHold(W)==null&&Verdict(f).Proven,tag+": integridade comprovada, sem bloqueio");
     f.Purchase("0x"+new string('8',40),"0x"+new string('c',40),1,3);string more=Accounts(f.books[W]);Check(Reread(data)==more,tag+": segue gravando depois da queda");}
    Check(Reread(data)==Reread(data),tag+": abrir de novo nao muda nada");Remove(data);
   }
   // The partial sale and the peak that the trailing stop uses reach the disk together.
   string d=NewFolder();using(var f=Open(d)){f.Purchase(CA,PoolA,1,5);f.exitSwitch.Checked=true;var t=Sound(CA,PoolA,1.7);f.Know(t);int saves=0;LedgerFile.Broken=(s,p)=>{if(s=="arquivo"&&p.Contains("shared"))saves++;return null;};f.ManageExits();LedgerFile.Broken=null;var p1=f.book.Positions[0];Check(p1.Partial&&p1.PeakPnl>0&&saves==1,"parcial e pico em uma so gravacao: "+saves);
    using(var g=Open(d))Check(Close(g.books[W].Positions[0].PeakPnl,p1.PeakPnl),"pico preservado");}Remove(d);
  });}

  // ---- 2. A copy older than what already happened
  static void LedgerStale(){
   string data=NewFolder(),path,old,now;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);path=f.BookPath(W);old=File.ReadAllText(path);f.Sale(0,1.2,.5);f.Sale(0,1.1);f.Purchase(Other,PoolB,2,7);now=Accounts(f.books[W]);}
   // The main file is damaged and only the copy of the morning can be read.
   File.WriteAllText(path,"x");File.Delete(path+".bak");foreach(var x in Directory.GetFiles(Path.Combine(data,"backups"),"paper-v59-shared-*"))File.WriteAllText(x,old);
   using(var f=Open(data)){Check(Accounts(f.books[W])==now&&f.recoveries.Count==1&&f.recoveries[0].Contains("3 operações que faltavam")&&!f.recoveries[0].Contains("podem faltar"),"copia de tres operacoes atras: tudo volta pelo diario: "+string.Join(" ",f.recoveries));
    Check(f.IntegrityHold(W)==null&&Verdict(f).Recovered==3&&BookIssue(f.books[W],300)==null,"provado: nao bloqueia");Check(PortfolioRules.Already(f.books[W],CA),"token ja operado continua conhecido, sem compra repetida");Check(Cases(data).Length==1&&File.ReadAllText(Directory.GetFiles(Cases(data)[0],"*corrompido*").Single())=="x","original danificado guardado como evidencia");}
   Check(Reread(data)==now,"a segunda abertura e normal");
   // A valid but old file put in the place of the current one, without any damage to notice.
   File.WriteAllText(path,old);using(var f=Open(data))Check(Accounts(f.books[W])==now&&f.recoveries.Count==0&&f.integrityNotes.Count==1,"arquivo antigo e valido: notado e completado");
   // The same, but without a journal: nothing proves what came later.
   File.Delete(path+".diario");File.WriteAllText(path,"x");File.Delete(path+".bak");
   using(var f=Open(data)){f.book=f.books[W];f.Know(Sound(CA,PoolA,1));Check(!f.storageFault&&f.IntegrityHold(W)!=null&&f.Stop().StartsWith("Integridade financeira"),"sem diario: novas entradas bloqueadas: "+f.Stop());Check(Verdict(f).State=="Bloqueada"&&f.Wallet(W).Issue!=null,"bloqueio visivel");
    int n=f.book.History.Count;f.Sale(0,1);Check(f.book.History.Count==n+1,"as saidas continuam");}
   using(var f=Open(data)){f.book=f.books[W];Check(f.IntegrityHold(W)!=null,"o bloqueio continua depois de reabrir");Check(Cases(data).Length==3,"um caso guardado por incidente: "+Cases(data).Length);
    Check(f.Release(W,"aceita no teste")==null&&f.IntegrityHold(W)==null,"so a decisao da pessoa libera: "+f.Stop());}
   using(var f=Open(data))Check(f.IntegrityHold(W)==null&&f.integrityNotes.Count==0&&Verdict(f).Proven,"a decisao fica gravada");Remove(data);
   // The manual wallet refuses the purchase too.
   data=NewFolder();using(var f=Open(data)){f.Hold(Manual_);path=f.BookPath(Manual_);}File.Delete(path+".diario");File.WriteAllText(path,"x");
   using(var f=Open(data)){f.portfolioView.SelectedItem=Manual_;f.book=f.books[Manual_];f.thesis.Text="tese";f.selected=Sound(Other,PoolB,1);string e=Fails(f.Buy);Check(e!=null&&e.Contains("integridade financeira")&&f.book.Positions.Count==1,"compra manual bloqueada: "+e);}Remove(data);
  }

  // ---- 3. The program closes while the disk refuses
  static void LedgerClosing(){
   foreach(Func<string,Exception> refuse in new Func<string,Exception>[]{s=>new IOException("Espaco insuficiente no disco"),s=>new UnauthorizedAccessException("Acesso negado")})Rescues(()=>{
    string data=NewFolder(),after;
    // Only the large file does not fit. The small line of the journal does.
    using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);LedgerFile.Broken=(s,p)=>s=="arquivo"?refuse(s):null;f.Sale(0,1.3);Check(f.storageFault&&!File.Exists(f.BookPath(W)+".tmp"),"falha notada, e a sobra nao ocupa o disco");after=Accounts(f.books[W]);int asked=0;f.FinalSave(x=>{asked++;return false;});Check(asked==0,"nada a perguntar: a venda ja esta no diario");}
    LedgerFile.Broken=null;Check(Reread(data)==after,"arquivo recusado, diario aceito: a venda volta");Remove(data);
    // The whole folder refuses: another folder keeps the lines.
    data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);LedgerFile.Broken=(s,p)=>s!="emergencia"?refuse(s):null;f.Sale(0,1.3,.5);Check(f.storageFault&&File.Exists(f.RescuePath(W)),"copia de emergencia gravada");after=Accounts(f.books[W]);int asked=0;f.FinalSave(x=>{asked++;return false;});Check(asked==0,"a copia de emergencia basta para fechar");}
    LedgerFile.Broken=null;Check(Reread(data)==after,"a copia de emergencia e juntada ao diario");using(var f=Open(data))Check(!File.Exists(f.RescuePath(W))&&Verdict(f).Proven,"e sai depois de juntada");Remove(data);
    // Nothing accepts a byte: the person is asked, and the disk comes back in time.
    data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);LedgerFile.Broken=(s,p)=>refuse(s);f.Sale(0,1.3);after=Accounts(f.books[W]);string text=null;f.FinalSave(x=>{text=x;LedgerFile.Broken=null;return true;});Check(text!=null&&text.Contains("existe só na memória")&&!f.storageFault,"avisa e tenta de novo");}Check(Reread(data)==after,"gravada na ultima tentativa");Remove(data);
    // Closed anyway: the last state on the disk is whole. The sale did not happen, and nothing is counted twice.
    data=NewFolder();string before;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);before=Accounts(f.books[W]);LedgerFile.Broken=(s,p)=>refuse(s);f.Sale(0,1.3);f.FinalSave(x=>false);}LedgerFile.Broken=null;Check(Reread(data)==before,"sem nenhum disco: volta ao ultimo estado inteiro");Remove(data);
    // The disk comes back while the program is open: the emergency copy is no longer needed.
    data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);LedgerFile.Broken=(s,p)=>s!="emergencia"?refuse(s):null;f.Sale(0,1.3);Check(File.Exists(f.RescuePath(W))&&f.IntegrityHold(W)!=null,"sem diario, sem novas entradas");LedgerFile.Broken=null;f.storageNext=DateTime.MinValue;f.RetryStorage();Check(!f.storageFault&&!File.Exists(f.RescuePath(W))&&f.IntegrityHold(W)==null,"disco voltou: grava, limpa e libera");after=Accounts(f.books[W]);}Check(Reread(data)==after,"estado igual depois da volta");Remove(data);
    // Only the journal is refused, the wallet file is written: entries wait, and the journal catches up alone.
    data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);LedgerFile.Broken=(s,p)=>s=="diario"?refuse(s):null;f.Sale(0,1.3);f.book=f.books[W];Check(!f.storageFault&&f.Stop().Contains("diário financeiro"),"so o diario falha: entradas esperam: "+f.Stop());LedgerFile.Broken=null;f.SaveBook();Check(f.Stop()==null&&Verdict(f).Proven,"diario em dia na gravacao seguinte");}Remove(data);
   });
   // A real refusal of the system, without a simulated answer: the file is held open by another program, or its place is taken by a folder.
   Rescues(()=>{string data=NewFolder(),after;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);string path=f.BookPath(W);File.Delete(path+".tmp");Directory.CreateDirectory(path+".tmp");f.Sale(0,1.3);Check(f.storageFault,"gravacao recusada pelo sistema");after=Accounts(f.books[W]);f.FinalSave();Directory.Delete(path+".tmp");}Check(Reread(data)==after,"recusa real: a venda volta pelo diario");Remove(data);});
  }

  // ---- 4. Damaged files
  static void LedgerDamage(){
   Func<Action<string,string>,string,string> run=(harm,name)=>{string data=NewFolder(),path;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);f.Sale(0,1.2,.5);f.Purchase(Other,PoolB,2,7);f.Sale(0,1.1);path=f.BookPath(W);}harm(path,path+".diario");return data;};string expected;{string d=run((a,b)=>{},"base");expected=Regex.Replace(Reread(d),"[0-9a-f]{32}","id");Remove(d);}Func<MainForm,string> plain=f=>Regex.Replace(Accounts(f.books[W]),"[0-9a-f]{32}","id");
   Action<string> cut=f=>{var b=File.ReadAllBytes(f);File.WriteAllBytes(f,b.Take(b.Length*2/3).ToArray());};Action<string> zero=f=>File.WriteAllBytes(f,new byte[new FileInfo(f).Length]);
   foreach(var harm in new Dictionary<string,Action<string>>{{"cortado",cut},{"zerado",zero}}){
    string data=run((a,b)=>harm.Value(a),harm.Key);using(var f=Open(data))Check(plain(f)==expected&&f.IntegrityHold(W)==null&&Verdict(f).Proven,"principal "+harm.Key+": carteira inteira de volta: "+plain(f));Remove(data);
    // The journal alone is damaged. The wallet is whole, but part of the proof is gone.
    data=run((a,b)=>harm.Value(b),harm.Key);using(var f=Open(data)){Check(plain(f)==expected&&!f.storageFault,"diario "+harm.Key+": a carteira nao muda");Check(BookIssue(f.books[W],300)==null,"diario "+harm.Key+": conta fechada");Check((f.IntegrityHold(W)!=null)==(harm.Key=="zerado"),"diario "+harm.Key+": sem nenhuma linha legivel, nada prova que a carteira e a atual; so com o fim cortado, a conta e adotada: "+f.IntegrityHold(W));}Remove(data);}
   // One line in the middle was changed. The last one still describes the wallet.
   {string data=run((a,b)=>{var x=File.ReadAllLines(b);x[2]=x[2].Replace("\"Cash\":","\"Cash\":1");File.WriteAllText(b,string.Join("\n",x)+"\n");},"");using(var f=Open(data))Check(plain(f)==expected&&f.IntegrityHold(W)==null&&f.integrityNotes.Count==1&&Verdict(f).Proven,"linha alterada no meio: notada, e o estado atual confere");Check(Directory.GetFiles(data,"*.diario-anterior-*").Length==1,"diario danificado guardado");using(var f=Open(data))Check(f.integrityNotes.Count==0&&Verdict(f).Proven,"diario novo em uso");Remove(data);}
   // Damaged journal and old wallet: nothing can be proven.
   {string old=null;string data=NewFolder(),path;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);path=f.BookPath(W);old=File.ReadAllText(path);f.Sale(0,1.2,.5);f.Sale(0,1.1);}var x=File.ReadAllLines(path+".diario");x[2]="{"+x[2];File.WriteAllText(path+".diario",string.Join("\n",x)+"\n");File.WriteAllText(path,old);using(var f=Open(data)){f.book=f.books[W];Check(!f.storageFault&&f.IntegrityHold(W)!=null&&f.Stop()!=null&&Cases(data).Length==1,"carteira antiga e diario danificado: bloqueia e guarda");}Remove(data);}
   // Damaged again within the same second: the name of the kept copy may not collide.
   {string data=run((a,b)=>{},""),path;using(var f=Open(data))path=f.BookPath(W);for(int i=0;i<4;i++){File.WriteAllText(path,"x"+i);using(var f=Open(data))Check(!f.storageFault&&plain(f)==expected,"dano repetido no mesmo segundo: "+f.storageIssue);}Check(Directory.GetFiles(data,"*.corrompido-*").Length==4,"cada arquivo danificado foi guardado");Remove(data);}
   // Every copy unreadable: nothing is recreated alone. The person may ask for it, and the journal gives all of it back.
   {string data=run((a,b)=>{File.WriteAllText(a,"x");File.WriteAllText(a+".bak","x");foreach(var y in Directory.GetFiles(Path.Combine(Path.GetDirectoryName(a),"backups")))File.WriteAllText(y,"x");},"");using(var f=Open(data)){Check(f.storageFault&&f.unreadable.Contains(W)&&Verdict(f).State=="Ilegível"&&File.ReadAllText(f.BookPath(W))=="x","tudo ilegivel: para e nao recria");Check(f.RebuildFile(W)==null,"recriacao pedida pela pessoa");}
    using(var f=Open(data))Check(plain(f)==expected&&!f.storageFault&&Verdict(f).Proven,"recriada pelo diario");Remove(data);}
  }

  // ---- 5. Something fails in the middle of a sale, inside the program
  static void LedgerBrokenSale(){
   string data=NewFolder();using(var f=Open(data)){var p=f.Hold(W);double cash=f.book.Cash;var t=f.tokens[CA];
    // The record of the costs cannot be written. The sale is whole anyway, and is not repeated.
    var gas=f.gas;p.EntryCosts=new CostSheet();SaleFault=()=>{throw new InvalidOperationException("teste");};try{f.SellCore(p,t,.5,"teste",true);}finally{SaleFault=null;}
    Check(f.book.History.Count==2&&p.Partial&&f.book.Cash>cash&&BookIssue(f.book,300)==null&&f.IntegrityHold(W)==null,"falha no registro dos custos: dinheiro, posicao e historico mudam juntos: "+BookIssue(f.book,300));string now=Accounts(f.book);Check(Reread(data)==now,"e chegam juntos ao disco");}Remove(data);
  }

  // ---- 6. Balance, positions, history and results that do not agree
  static void LedgerDifferences(){
   var harms=new Dictionary<string,Func<string,string>>{
    {"quantidade",x=>Regex.Replace(x,"\"Qty\":[0-9.E+-]+","\"Qty\":49.5")},{"caixa",x=>Regex.Replace(x,"\"Cash\":[0-9.E+-]+","\"Cash\":999")},{"custo",x=>Regex.Replace(x,"(\"Address\":\"0x1{40}\"[^{}]*?)\"Cost\":[0-9.E+-]+","$1\"Cost\":2")},
    {"resultado",x=>Regex.Replace(x,"\"OutcomePnl\":-?[0-9][0-9.E+-]*","\"OutcomePnl\":50")},{"valor da venda",x=>Regex.Replace(x,"(\"Side\":\"Venda virtual\"[^{}]*?)\"Amount\":[0-9.E+-]+","$1\"Amount\":80")}};
   foreach(var h in harms){string data=NewFolder(),path;using(var f=Open(data)){f.Purchase(Other,PoolB,2,7);f.Sale(0,2.2);f.Purchase(CA,PoolA,1,5);path=f.BookPath(W);}string text=File.ReadAllText(path),bad=h.Value(text);Check(bad!=text,h.Key+": arquivo alterado");File.WriteAllText(path,bad);
    using(var f=Open(data)){f.book=f.books[W];Check(!f.storageFault&&f.IntegrityHold(W)!=null&&f.Stop()!=null,h.Key+" alterado no arquivo: bloqueia");Check(Verdict(f).Blocked&&Cases(data).Length==1,h.Key+": evidencia guardada");string why=f.Release(W,"teste");Check(why==null||BookIssue(f.book,300)!=null,h.Key+": so libera com a conta fechada");}
    using(var f=Open(data)){}Check(Cases(data).Length<=2,h.Key+": reabrir nao multiplica os casos: "+Cases(data).Length);Remove(data);}
   // In the memory, while the program runs.
   var live=new Dictionary<string,Action<Book>>{{"caixa",b=>b.Cash+=3},{"quantidade",b=>b.Positions[0].Qty*=2},{"posicao apagada",b=>b.Positions.Clear()},{"historico apagado",b=>b.History.Clear()},{"posicao inventada",b=>b.Positions.Add(new Position{Address=PoolB,Symbol="X",Cost=1,InitialCost=1,Qty=1,Created=DateTime.UtcNow})}};
   foreach(var h in live){string data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);h.Value(f.book);f.SaveBook();Check(f.IntegrityHold(W)!=null&&f.Stop()!=null,h.Key+" mudou sem operacao: bloqueia na hora");int lines=File.ReadAllLines(f.LedgerPath(W)).Length;f.SaveBook();f.SaveBook();Check(File.ReadAllLines(f.LedgerPath(W)).Length==lines,h.Key+": um registro so");Check(f.IntegrityHold("Agressivo")==null,h.Key+": as outras carteiras seguem");}Remove(data);}
  }

  // ---- 7. Back to a build without the journal, and forward again
  static void LedgerDowngrade(){
   string data=NewFolder(),path,ledger,now;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);path=f.BookPath(W);ledger=f.LedgerPath(W);}byte[] kept=File.ReadAllBytes(ledger);
   using(var f=Open(data)){f.Sale(0,1.2,.5);f.Sale(0,1.3);f.Purchase(Other,PoolB,2,7);now=Accounts(f.books[W]);}File.WriteAllBytes(ledger,kept); // the earlier build changed only the wallet
   using(var f=Open(data)){Check(Accounts(f.books[W])==now&&f.IntegrityHold(W)==null&&Verdict(f).Proven&&f.integrityNotes.Count==1,"operacoes de uma versao sem diario sao conferidas e adotadas");}Check(Reread(data)==now,"depois disso, normal");
   // First opening after the update: a wallet with operations and no journal.
   File.Delete(ledger);using(var f=Open(data))Check(Accounts(f.books[W])==now&&f.IntegrityHold(W)==null&&f.integrityNotes.Count==0&&File.Exists(ledger)&&Verdict(f).Proven,"atualizacao: o diario comeca com a carteira inteira");
   File.WriteAllText(path,"x");using(var f=Open(data))Check(Accounts(f.books[W])==now,"e ja protege a carteira antiga");Remove(data);
   // Wallets of the real old builds, with the journal beside them.
   foreach(var old in OldBooks.All){data=NewFolder();File.WriteAllText(Path.Combine(data,old[2]),old[3]);string was;using(var f=Open(data)){was=Accounts(f.books[old[1]]);Check(f.IntegrityHold(old[1])==null&&Verdict(f,old[1]).Proven,"build "+old[0]+": diario iniciado");}Check(Reread(data,old[1])==was,"build "+old[0]+": igual ao reabrir");Remove(data);}
  }

  // ---- 8. The whole set of files is replaced by an old one, journal included
  static void LedgerCross(){
   string data=NewFolder(),old=NewFolder();using(var f=Open(data)){f.HistoryOpen(DateTime.UtcNow);f.Purchase(CA,PoolA,1,5);f.HistoryTrades();Check(f.journal.Store.Flush(15000),"historico gravado");
    foreach(var x in Directory.GetFiles(data,"paper*"))File.Copy(x,Path.Combine(old,Path.GetFileName(x)));f.Sale(0,1.2);f.HistoryTrades();Check(f.journal.Store.Flush(15000)&&f.journal.Store.Flush(15000),"historico gravado");Wait(f.CrossCheck());Check(f.IntegrityHold(W)==null,"tudo confere com o historico permanente: "+f.IntegrityHold(W));}
   foreach(var x in Directory.GetFiles(old))File.Copy(x,Path.Combine(data,Path.GetFileName(x)),true);
   using(var f=Open(data)){f.HistoryOpen(DateTime.UtcNow);Check(f.journal.Store.Flush(15000),"historico lido");Check(f.IntegrityHold(W)==null,"carteira e diario antigos combinam entre si");Wait(f.CrossCheck());Check((f.IntegrityHold(W)??"").Contains("histórico permanente tem 1"),"o historico permanente mostra a operacao que falta: "+f.IntegrityHold(W));f.book=f.books[W];Check(f.Stop()!=null,"e bloqueia novas entradas");Check(f.Release(W,"aceita")==null,"liberada pela pessoa");Wait(f.CrossCheck());Check(f.IntegrityHold(W)==null,"a mesma falta nao bloqueia de novo depois de aceita");}
   Directory.Delete(old,true);Remove(data);
  }

  // ---- 9. Random operations, with a refusal or a stop at a random step, and a copy of a random moment put back
  static void LedgerRandom(int rounds,int seed){Rescues(()=>{
   var r=new Random(seed);string data=NewFolder();var past=new List<string>();int stops=0,refusals=0,copies=0,trades=0;var f=Open(data);string path=f.BookPath(W);
   Action reopen=()=>{LedgerFile.Broken=null;string memory=Accounts(f.books[W]);f.Dispose();f=Open(data);f.book=f.books[W];Check(!f.storageFault&&BookIssue(f.book,300)==null&&f.IntegrityHold(W)==null&&Verdict(f).Proven==(f.book.History.Count>0),"sorteio: aberta e comprovada: "+f.IntegrityHold(W)+" "+f.storageIssue);};
   for(int i=0;i<rounds;i++){
    f.book=f.books[W];int kind=r.Next(6);string step=new[]{"diario","diario-fim","arquivo"}[r.Next(3)];string before=Accounts(f.book);
    if(kind==0)LedgerFile.Broken=(s,p)=>s==step?new Outage():null;else if(kind==1)LedgerFile.Broken=(s,p)=>s==step||step=="arquivo"&&s=="diario"?new IOException("teste"):null;
    bool cut=false;try{if(f.book.Positions.Count<3&&(f.book.Positions.Count==0||r.Next(2)==0)&&f.book.Cash>8){string ca="0x"+(i+16).ToString("x8")+new string('5',32);f.Purchase(ca,"0x"+(i+16).ToString("x8")+new string('6',32),1+r.NextDouble(),1+r.Next(6));}else if(f.book.Positions.Count>0)f.Sale(r.Next(f.book.Positions.Count),.6+r.NextDouble(),r.Next(2)==0?.5:1);}catch(Outage){cut=true;}
    trades++;string after=Accounts(f.book);LedgerFile.Broken=null;
    if(cut||kind==0){stops++;reopen();string now=Accounts(f.book);Check(now==before||now==after,"sorteio "+i+": operacao inteira ou nenhuma, queda em "+step);}
    else if(kind==1){refusals++;if(r.Next(2)==0){f.FinalSave();reopen();}else{f.storageNext=DateTime.MinValue;f.RetryStorage();Check(!f.storageFault,"sorteio: disco de volta");f.SaveBook();}Check(Accounts(f.books[W])==after,"sorteio "+i+": nada se perde quando o disco volta, falha em "+step);}
    else if(kind==2&&past.Count>0){copies++;string now=after;f.SaveBook();if(r.Next(2)==0){File.WriteAllText(path,"x");File.WriteAllText(path+".bak",past[r.Next(past.Count)]);foreach(var x in Directory.GetFiles(Path.Combine(data,"backups"),"paper-v59*"))File.Delete(x);}else File.WriteAllText(path,past[r.Next(past.Count)]);f.Dispose();f=Open(data);Check(Accounts(f.books[W])==now&&f.IntegrityHold(W)==null,"sorteio "+i+": copia antiga completada");}
    if(File.Exists(path))past.Add(File.ReadAllText(path));if(past.Count>12)past.RemoveAt(r.Next(past.Count));
    var ids=f.books[W].History.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.PositionId).ToArray();Check(ids.Distinct().Count()==ids.Length,"sorteio: nenhuma posicao encerrada duas vezes");
   }
   Console.WriteLine("  "+rounds+" rodadas, "+stops+" quedas, "+refusals+" recusas do disco, "+copies+" copias antigas, "+f.books[W].History.Count+" operacoes");Check(stops>10&&refusals>10&&copies>5&&f.books[W].History.Count>40,"sorteio exercitou os casos");f.Dispose();Remove(data);
  });}

  // ---- 10. What is told to the readiness page
  static void LedgerFacts(){Rescues(()=>{
   var heard=new List<ReadyFact>();ReadyFeed.Reset();ReadyFeed.Listen("teste",heard.Add);try{
    Func<string,ReadyFact[]> of=k=>heard.Where(x=>x.Key==k).ToArray();string data=NewFolder(),path;using(var f=Open(data)){Wait(f.CrossCheck());Check(heard.Count==0,"carteiras sem operacao nao sao evidencia");f.Purchase(CA,PoolA,1,5);path=f.BookPath(W);Check(of(ReadyFeed.WriteFailure).Length==0,"gravar bem nao e falha resolvida");
     f.VaultCheck(DateTime.UtcNow);var c=of(ReadyFeed.Reconciled);Check(c.Length==1&&c[0].Good==1&&c[0].Strategy==W,"uma conferencia, uma carteira");f.VaultTick(DateTime.UtcNow.AddMinutes(30));Check(of(ReadyFeed.Reconciled).Length==1,"menos de uma hora: nada novo");f.VaultTick(DateTime.UtcNow.AddMinutes(61));Check(of(ReadyFeed.Reconciled).Length==2,"uma por hora");
     LedgerFile.Broken=(s,p)=>s=="arquivo"?new IOException("teste"):null;f.Sale(0,1.2,.5);f.storageNext=DateTime.MinValue;f.RetryStorage();Check(of(ReadyFeed.WriteFailure).Length==0,"enquanto falha, nada a dizer");LedgerFile.Broken=null;f.storageNext=DateTime.MinValue;f.RetryStorage();f.SaveBook();var w=of(ReadyFeed.WriteFailure);Check(w.Length==1&&w[0].Good==1,"uma falha, resolvida uma vez");
     LedgerFile.Broken=(s,p)=>new IOException("teste");f.Sale(0,1.2);f.FinalSave(x=>false);w=of(ReadyFeed.WriteFailure);Check(w.Length==2&&w[1].Good==0&&w[1].Why!=null,"fechado com operacao so na memoria: perdida, e dito");}
    LedgerFile.Broken=null;heard.Clear();using(var f=Open(data)){Wait(f.CrossCheck());Wait(f.CrossCheck());var o=of(ReadyFeed.Reopened);Check(o.Length==1&&o[0].Good==1&&o[0].Strategy==null,"abertura integra, dita uma vez");}
    File.WriteAllText(path,File.ReadAllText(path).Replace("\"Cash\":","\"Cash\":1"));heard.Clear();using(var f=Open(data)){Wait(f.CrossCheck());var o=of(ReadyFeed.Reopened);Check(o.Length==1&&o[0].Good==0&&o[0].Why.Length>5&&of(ReadyFeed.Reconciled).All(x=>x.Good==0&&x.Why!=null),"abertura com divergencia: nao e boa, com motivo");}Remove(data);
   }finally{P11Clean();}
  });}

  // ---- 11. Size and time
  static void LedgerCost(){
   string data=NewFolder();using(var f=Open(data)){
    f.book=f.books[W];for(int i=0;i<150;i++){string ca="0x"+(i+16).ToString("x8")+new string('5',32);f.books[W].Cash=Math.Max(f.books[W].Cash,0);f.Purchase(ca,"0x"+(i+16).ToString("x8")+new string('6',32),1,2);f.Sale(0,1.02);}
    long size=new FileInfo(f.LedgerPath(W)).Length;int n=f.book.History.Count;var clock=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<200;i++)f.CommitLedger(W,f.book);double idle=clock.Elapsed.TotalMilliseconds/200;Check(new FileInfo(f.LedgerPath(W)).Length==size,"sem operacao nova, o diario nao cresce");
    clock.Restart();var j=new LedgerFile(f.LedgerPath(W),f.js,300);j.Load();var v=j.Judge(f.book,300,BookIssue);double read=clock.Elapsed.TotalMilliseconds;Check(v.Match==LedgerMatch.Equal,"diario confere");
    Console.WriteLine("  "+n+" operacoes, diario "+size/1024+" KB, "+size/n+" bytes por operacao, conferencia sem novidade "+idle.ToString("F3")+" ms, abertura "+read.ToString("F0")+" ms");Check(n>=300&&size/n<12000&&idle<5&&read<3000,"custo aceitavel");}Remove(data);
  }
 }
}
