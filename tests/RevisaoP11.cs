// Revisao independente da rodada P1.1: ataques que as frentes nao tinham feito. So dados ficticios, em pastas temporarias.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 public partial class MainForm {
  static void Refuse(string step,string part){LedgerFile.Broken=(s,p)=>s==step&&p.Contains(part)?new IOException("disco ocupado"):null;}

  // ---- 1. The disk refuses the first line of the journal, on the first opening after the update. A sound wallet, old ones included, must not be blocked for that.
  static void ReviewFirstLine(){Rescues(()=>{
   foreach(var old in OldBooks.All){string data=NewFolder(),was;File.WriteAllText(Path.Combine(data,old[2]),old[3]);using(var f=Open(data))was=Accounts(f.books[old[1]]);foreach(var x in Directory.GetFiles(data,"*.diario*"))File.Delete(x);
    Refuse("diario",Path.GetFileName(old[2]));using(var f=Open(data)){LedgerFile.Broken=null;Check(f.IntegrityHold(old[1])!=null,"build "+old[0]+": sem diario, as entradas esperam");f.SaveAll();Check(f.IntegrityHold(old[1])==null&&Verdict(f,old[1]).Proven,"build "+old[0]+": o disco voltou e a carteira segue: "+f.IntegrityHold(old[1]));Check(Accounts(f.books[old[1]])==was,"build "+old[0]+": mesma conta");}
    using(var f=Open(data))Check(f.IntegrityHold(old[1])==null&&Accounts(f.books[old[1]])==was,"build "+old[0]+": igual ao reabrir");Remove(data);}
  });}

  // ---- 2. The disk refuses the line of a block. The block can't disappear without the person's answer.
  static void ReviewBlock(){Rescues(()=>{
   string data=NewFolder(),path;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);f.Sale(0,1.2);path=f.BookPath(W);f.SaveBook();File.Delete(f.LedgerPath(W));}File.WriteAllText(path,"x");
   Refuse("diario","shared");using(var f=Open(data)){LedgerFile.Broken=null;Check(f.IntegrityHold(W)!=null,"copia sem diario: bloqueia, mesmo com o disco recusando");f.SaveAll();Check(f.IntegrityHold(W)!=null,"o disco voltou: continua bloqueada");}
   using(var f=Open(data)){Check(f.IntegrityHold(W)!=null,"ao reabrir, continua bloqueada ate a pessoa decidir");Check(f.Release(W,"teste")==null&&f.IntegrityHold(W)==null,"a pessoa libera");}using(var f=Open(data))Check(f.IntegrityHold(W)==null,"e fica liberada");Remove(data);
   // The journal of a blocked wallet is damaged and begins again, and the disk refuses the new one.
   data=NewFolder();string ledger;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);f.Purchase(Other,PoolB,2,7);f.book.Cash+=0;f.Block(W,f.book,"motivo de teste");ledger=f.LedgerPath(W);}
   var lines=File.ReadAllLines(ledger);lines[1]="x"+lines[1];File.WriteAllText(ledger,string.Join("\n",lines)+"\n");
   Refuse("diario","shared");using(var f=Open(data)){LedgerFile.Broken=null;Check(f.IntegrityHold(W)!=null,"diario danificado de carteira bloqueada");f.SaveAll();Check(f.IntegrityHold(W)!=null,"gravar de novo nao libera: "+f.IntegrityHold(W));}
   using(var f=Open(data))Check(f.IntegrityHold(W)!=null,"nem reabrir");Remove(data);
   // The journal is refused during the whole session, while the wallet itself is written: the program closes without one line of the block in the folder.
   foreach(bool sold in new[]{true,false}){string tag=sold?"com operacoes fechadas":"so com posicao aberta";data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);if(sold)f.Sale(0,1.2);path=f.BookPath(W);f.SaveBook();File.Delete(f.LedgerPath(W));}File.WriteAllText(path,"x");
    Refuse("diario","shared");using(var f=Open(data)){Check(f.IntegrityHold(W)!=null,tag+": bloqueia");f.SaveAll();f.FinalSave();}LedgerFile.Broken=null;
    using(var f=Open(data)){Check(f.IntegrityHold(W)!=null,tag+": o diario recusado ate fechar nao faz o bloqueio sumir");Check(f.Release(W,"teste")==null,tag+": a pessoa libera");f.SaveAll();}using(var f=Open(data))Check(f.IntegrityHold(W)==null&&Verdict(f,W).Proven,tag+": e fica liberada: "+f.IntegrityHold(W));Remove(data);}
  });}

  // ---- 2b. An emergency copy that contradicts the wallet blocks it once. After the person decided, it does not block again at each opening, and no copy is lost.
  static void ReviewRescue(){Rescues(()=>{
   foreach(bool refused in new[]{false,true}){string tag=refused?"disco recusando: ":"",data=NewFolder(),path,ledger,rescue,copy;byte[] wallet,lines;
    using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);path=f.BookPath(W);ledger=f.LedgerPath(W);rescue=f.RescuePath(W);f.SaveBook();}wallet=File.ReadAllBytes(path);lines=File.ReadAllBytes(ledger);
    using(var f=Open(data)){f.Purchase(Other,PoolB,2,7);f.Sale(0,1.2);f.SaveBook();}var last=File.ReadAllLines(ledger);copy=last[last.Length-1]+"\n";
    File.WriteAllBytes(path,wallet);File.WriteAllBytes(ledger,lines);foreach(var x in Directory.GetFiles(data,Path.GetFileName(path)+".*"))if(x!=ledger)File.Delete(x);Directory.CreateDirectory(Path.GetDirectoryName(rescue));File.WriteAllText(rescue,copy);
    if(refused)Refuse("diario","shared");using(var f=Open(data)){Check(f.IntegrityHold(W)!=null,tag+"copia que nao continua o diario bloqueia");f.SaveAll();f.FinalSave();}LedgerFile.Broken=null;
    using(var f=Open(data)){Check(f.IntegrityHold(W)!=null,tag+"continua bloqueada antes da decisao");Check(f.Release(W,"teste")==null&&f.IntegrityHold(W)==null,tag+"a pessoa libera");f.SaveAll();}
    for(int i=1;i<=3;i++)using(var f=Open(data)){Check(f.IntegrityHold(W)==null&&Verdict(f,W).Proven,tag+"abertura "+i+" depois de liberada: "+f.IntegrityHold(W));f.SaveAll();}
    Check(Directory.GetFiles(Path.GetDirectoryName(rescue)).Any(x=>File.ReadAllText(x)==copy),tag+"a copia de emergencia continua guardada");Directory.Delete(Path.GetDirectoryName(rescue),true);Remove(data);}
  });}

  // ---- 3. Another program holds the journal for a moment while this one opens, as an antivirus does. That is not a lost wallet.
  static void ReviewLocked(){
   string data=NewFolder(),ledger,was;using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);ledger=f.LedgerPath(W);was=Accounts(f.books[W]);}
   var held=new FileStream(ledger,FileMode.Open,FileAccess.ReadWrite,FileShare.None);var free=new System.Threading.Thread(()=>{System.Threading.Thread.Sleep(150);held.Dispose();});free.Start();
   using(var f=Open(data)){free.Join();Check(!f.storageFault,"um arquivo ocupado por um instante nao para a simulacao: "+f.storageIssue);Check(f.IntegrityHold(W)==null&&Accounts(f.books[W])==was,"carteira aberta e comprovada");}Remove(data);
   // The same with the emergency copy, which is the only place that has the last sale.
   Rescues(()=>{string rescue;data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);rescue=f.RescuePath(W);LedgerFile.Broken=(s,p)=>s!="emergencia"?new IOException("disco cheio"):null;f.Sale(0,1.3);was=Accounts(f.books[W]);f.FinalSave(x=>false);LedgerFile.Broken=null;Check(File.Exists(rescue),"a venda esta so na copia de emergencia");}
    held=new FileStream(rescue,FileMode.Open,FileAccess.ReadWrite,FileShare.None);free=new System.Threading.Thread(()=>{System.Threading.Thread.Sleep(150);held.Dispose();});free.Start();
    using(var f=Open(data)){free.Join();Check(Accounts(f.books[W])==was&&f.IntegrityHold(W)==null,"copia de emergencia ocupada por um instante: a venda volta");}Remove(data);
    // Held during the whole session, in which another sale is made: the two can't be joined any more, and the person has to know it.
    data=NewFolder();using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);rescue=f.RescuePath(W);LedgerFile.Broken=(s,p)=>s!="emergencia"?new IOException("disco cheio"):null;f.Sale(0,1.3);f.FinalSave(x=>false);LedgerFile.Broken=null;}
    using(new FileStream(rescue,FileMode.Open,FileAccess.ReadWrite,FileShare.None))using(var f=Open(data)){f.Sale(0,.7);f.SaveAll();}
    using(var f=Open(data))Check(f.IntegrityHold(W)!=null,"venda que so a copia tinha nao some em silencio");Remove(data);});
  }

  // ---- 4. Two positions of one contract, both without an identity, as only a very old or a damaged file has. The wallet stays blocked, and the exits of every wallet go on.
  static void ReviewTwins(){Rescues(()=>{
   foreach(bool journal in new[]{true,false}){string data=NewFolder(),path,tag=journal?"com diario":"primeira abertura";using(var f=Open(data)){f.Purchase(CA,PoolA,1,5);f.Purchase(Other,PoolB,2,7);path=f.BookPath(W);if(!journal){}
     var b=f.books[W];foreach(var t in b.History)t.PositionId=null;foreach(var p in b.Positions)p.PositionId=null;b.Positions[1].Address=CA;b.History[1].Address=CA;File.WriteAllText(path,f.js.Serialize(b));f.storageFault=true;if(!journal)File.Delete(f.LedgerPath(W));}
    using(var f=Open(data)){Check(!f.storageFault,tag+": abre: "+f.storageIssue);f.SaveAll();f.SaveAll();Check(!f.storageFault,tag+": gravar nao para a simulacao inteira: "+f.storageIssue);f.Sale(1,1.5);f.SaveAll();Check(!f.storageFault&&f.books[W].Positions.Count==1,tag+": a saida continua: "+f.storageIssue);}Remove(data);}
  });}

  // ---- 5. The lanes of the exits. The sum of every minute, the reserve of the exits, and a clock that is put back.
  static void ReviewLanes(){
   var r=new Random(47);int worst=0,refused=0;for(int round=0;round<60;round++){
    var l=new ProviderLanes(60,4,20,4);var now=new DateTime(2026,12,31,3,0,0,DateTimeKind.Utc);var sent=new List<DateTime>();var fly=new List<KeyValuePair<DateTime,LaneUse>>();int positions=r.Next(0,4);l.Need(positions);double nextExit=0;
    for(double s=0;s<600;s+=.25){var t=now.AddSeconds(s);foreach(var x in fly.Where(x=>x.Key<=t).ToArray()){l.Done(x.Value,t,false);fly.Remove(x);}
     var asks=new List<LaneUse>();if(s>=nextExit&&positions>0){for(int i=0;i<positions;i++)asks.Add(LaneUse.Exit);nextExit=s+5;}for(int i=r.Next(0,4);i>0;i--)asks.Add((LaneUse)r.Next(1,5));
     foreach(var use in asks){string no=l.Take(use,t);if(no==null){sent.Add(t);fly.Add(new KeyValuePair<DateTime,LaneUse>(t.AddSeconds(r.NextDouble()*1.5),use));}else if(use==LaneUse.Exit)refused++;}
     sent.RemoveAll(x=>(t-x).TotalSeconds>=60);worst=Math.Max(worst,sent.Count);}
   }
   Check(worst<=60,"nenhum minuto passa de 60: "+worst);Check(refused==0,"nenhuma saida ficou sem vaga: "+refused);
   var c=new ProviderLanes(60,4,20,4);c.Need(1);var at=new DateTime(2026,12,31,12,0,0,DateTimeKind.Utc);for(int i=0;i<30;i++){var t=at.AddSeconds(i);if(c.Take(LaneUse.Scanner,t)==null)c.Done(LaneUse.Scanner,t,i==29,i==29?(double?)600:null);}for(int i=0;i<12;i++)if(c.Take(LaneUse.Exit,at.AddSeconds(30+i*2))==null)c.Done(LaneUse.Exit,at.AddSeconds(30+i*2),false);
   var back=at.AddHours(-3);int silent=0;for(int i=0;i<720;i++){var t=back.AddSeconds(60+i*5);if(c.Take(LaneUse.Exit,t)==null)c.Done(LaneUse.Exit,t,false);else silent++;}
   Check(silent==0,"relogio atrasado em 3 h: as saidas ficaram sem perguntar em "+silent+" de 720 passadas");
   Check(c.Take(LaneUse.Scanner,back.AddSeconds(3700))==null,"e o scanner nao fica preso a uma pausa do futuro");
  }
 }
}
