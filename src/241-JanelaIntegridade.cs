using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- The financial journals of the wallets. A wallet whose money cannot be proven keeps its positions and its exits, and buys nothing until the person decides.
  readonly Dictionary<string,LedgerFile> ledgers=new Dictionary<string,LedgerFile>(StringComparer.Ordinal);
  readonly Dictionary<string,int> ledgerRecovered=new Dictionary<string,int>(StringComparer.Ordinal);readonly HashSet<string> unreadable=new HashSet<string>(StringComparer.Ordinal);
  readonly List<string> integrityNotes=new List<string>(); // what the opening found and solved without losing anything
  string LedgerPath(string name){return BookPath(name)+".diario";}
  // Another place of the same user. It is used only when neither the journal nor the wallet could be written.
  internal static string RescueRoot=null;
  string RescuePath(string name){return Path.Combine(RescueRoot??Path.GetTempPath(),"bnb-emergencia-"+History.Hash(Path.GetFullPath(folder).ToLowerInvariant()),Path.GetFileName(LedgerPath(name)));}
  static string WalletTitle(string name){string s=Names.Label(name);return s.StartsWith("Carteira",StringComparison.Ordinal)?s:"Carteira "+s;}
  void LogIntegrity(string name,string what,string detail,int count){DiagnosticsLog.Write("integridade","carteira,evento,detalhe,operacoes",name,what,detail,count);}
  void NoteIntegrity(string name,string what,string text,int count=0){integrityNotes.Add(WalletTitle(name)+": "+text);LogIntegrity(name,what,text,count);}

  // Called for each wallet when the program opens, after its file was read. restored = the file was damaged or absent, and a copy took its place.
  Book CheckLedger(string name,Book value,bool restored){
   var j=new LedgerFile(LedgerPath(name),js,InitialCash(name));j.Load();ledgers[name]=j;string rescue=RescuePath(name);var joined=LedgerMatch.None;
   try{joined=j.Join(rescue);}catch(IOException e){NoteIntegrity(name,"Emergencia","a cópia de emergência ainda não pode ser juntada: "+e.GetType().Name);}catch(UnauthorizedAccessException e){NoteIntegrity(name,"Emergencia","a cópia de emergência ainda não pode ser juntada: "+e.GetType().Name);}
   if(value==null&&j.N>0){
    // No trace of the wallet file or of any copy. Its first save never ended, or everything but the journal was taken away: whole, the journal is the wallet.
    var b=j.Rebuild();if(b!=null&&BookIssue(b,InitialCash(name))==null){b.Revision=DateTime.UtcNow.Ticks;Atomic(BookPath(name),js.Serialize(b));ledgerRecovered[name]=j.N;NoteIntegrity(name,"Recriada pelo diário","o arquivo não existia, e as "+j.N+" operações do diário financeiro foram devolvidas",j.N);value=b;}
   }
   if(value==null){if(j.N>0||j.Open.Count>0)throw new Exception("arquivo ausente, mas o diário financeiro dela tem "+j.N+" operações. Nada foi recriado."+(j.Rebuild()==null?" O diário também está danificado.":" O diário está inteiro, e o arquivo pode ser recriado por ele."));j.Forget();return null;}
   var v=j.Judge(value,InitialCash(name),BookIssue);
   if(joined==LedgerMatch.Conflict){Block(name,value,"a cópia de emergência não continua o diário financeiro");return Compared(name,j,value);}
   if(joined!=LedgerMatch.None)DropRescue(name);
   switch(v.Match){
    case LedgerMatch.Equal:
     if(restored){Reword("O diário financeiro confirma que nenhuma operação se perdeu.");LogIntegrity(name,"Cópia conferida","igual ao diário",j.N);}
     if(j.Damage!=null){NoteIntegrity(name,"Diário danificado",v.Why+". O arquivo antigo foi guardado e um novo começou");Renew(name,value,"diário anterior danificado: "+j.Damage);}
     break;
    case LedgerMatch.Behind:
     KeepEvidence(name,"arquivo da carteira "+v.Count+" operações atrás do diário financeiro",j);LedgerFile.Restore(value,v.Whole);ledgerRecovered[name]=v.Count;string back=v.Count+(v.Count==1?" operação que faltava foi reaplicada":" operações que faltavam foram reaplicadas")+" pelo diário financeiro";
     if(restored){Reword(back+". Nada se perdeu.");LogIntegrity(name,"Operações reaplicadas",back,v.Count);}else NoteIntegrity(name,"Operações reaplicadas","o arquivo gravado era mais antigo que o diário. "+back+". Nada se perdeu.",v.Count);
     value.Revision=Math.Max(value.Revision+1,DateTime.UtcNow.Ticks);try{Atomic(BookPath(name),js.Serialize(value));}catch(Exception e){if(!storageFault)storageRetry=true;storageFault=true;storageNext=DateTime.UtcNow.AddSeconds(20);storageIssue="Persistencia falhou: "+e.Message;}
     break;
    case LedgerMatch.Ahead:
     try{string wrong;j.Append(j.Pending(value,BuildNumber,"adotada: feita por uma versão que não grava o diário",out wrong));NoteIntegrity(name,"Operações adotadas",v.Count+" operações feitas sem o diário financeiro, provavelmente por uma versão anterior, foram conferidas pelo histórico e registradas",v.Count);}catch(IOException){}catch(UnauthorizedAccessException){}
     break;
    case LedgerMatch.Conflict:Block(name,value,v.Why);break;
    default:
     if(restored)Block(name,value,"o arquivo foi recuperado de uma cópia e não há diário financeiro que prove o que veio depois dela");
     else if(value.History.Count+value.Positions.Count>0){if(j.Begin(value,LedgerEntry.Start,BuildNumber,"primeira gravação do diário"))LogIntegrity(name,"Diário iniciado","",value.History.Count);}
     break;
   }
   return Compared(name,ledgers[name],value);
  }
  Book Compared(string name,LedgerFile j,Book value){
   // The first line holds the whole wallet, so a journal much larger than it can begin again. The old one is kept.
   try{var f=new FileInfo(j.Path);if(j.Hold==null&&f.Exists&&f.Length>8000000&&f.Length>4L*js.Serialize(LedgerBase.Of(value,value.History.Count)).Length)Renew(name,value,"diário anterior guardado pelo tamanho");}catch(IOException){}
   ledgers[name].Forget();string issue=BookIssue(value,InitialCash(name));if(issue!=null&&j.Hold==null)KeepEvidence(name,"conta da carteira não fecha: "+issue,j);return value;
  }
  // The recovery already told what it did. With the journal, what may be missing is known.
  void Reword(string end){int i=recoveries.Count-1;recoveries[i]=recoveries[i].Replace("Operacoes feitas depois disso podem faltar.",end);}
  void Renew(string name,Book b,string why){
   string path=LedgerPath(name),kept=path+"-anterior-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture);string hold=ledgers[name].Hold;bool accepted=ledgers[name].ReleasedAt!=null;
   try{File.Move(path,kept);}catch(IOException){return;}catch(UnauthorizedAccessException){return;}
   var j=ledgers[name]=new LedgerFile(path,js,InitialCash(name));if(!j.Begin(b,hold!=null?LedgerEntry.Block:accepted?LedgerEntry.Release:LedgerEntry.Start,BuildNumber,hold??why)&&hold!=null){heldInMemory[name]=hold;KeepBlock(name,b);}
  }
  // An emergency copy that was already judged. Left in its place it would block the wallet again at each opening, also after the person decided. True = the place is free.
  bool SetAside(string name){
   string f=RescuePath(name);try{if(File.Exists(f))File.Move(f,f+"-anterior-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture));return true;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  }
  void DropRescue(string name){try{string f=RescuePath(name);if(File.Exists(f))File.Delete(f);}catch(IOException){}catch(UnauthorizedAccessException){}}

  // ---- The block
  readonly Dictionary<string,string> heldInMemory=new Dictionary<string,string>(StringComparer.Ordinal); // a block that the disk refused still blocks
  void Block(string name,Book b,string why){
   LedgerFile j=ledgers[name];KeepEvidence(name,why,j);heldInMemory[name]=why;LogIntegrity(name,"Entradas bloqueadas",why,b.History.Count);integrityNotes.Add(WalletTitle(name)+": "+why+". As posições e as saídas continuam. Novas entradas ficam bloqueadas até você decidir.");
   if(j.Damage!=null){string path=j.Path;try{File.Move(path,path+"-anterior-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture));j=ledgers[name]=new LedgerFile(path,js,InitialCash(name));}catch(IOException){}catch(UnauthorizedAccessException){}}
   bool kept=j.Begin(b,LedgerEntry.Block,BuildNumber,why);if(SetAside(name)&&!kept)KeepBlock(name,b);
  }
  // The wallet may still be written while its journal is refused, and then nothing in the folder would tell the next opening about the block. It waits in the other place.
  void KeepBlock(string name,Book b){if(ledgers[name].OwedKind==LedgerEntry.Block)RescueLedger(name,b);}
  // Null = the wallet may buy, as far as the money is concerned.
  string IntegrityHold(string name){
   if(name==null)return null;string why;if(heldInMemory.TryGetValue(name,out why))return why;LedgerFile j;if(!ledgers.TryGetValue(name,out j))return null;return j.Hold??(j.Behind?"o diário financeiro não pode ser gravado agora":null);
  }
  // Only the person releases a wallet, and only when its own accounts close. Who, when and why stay in the journal.
  internal string Release(string name,string note){
   Book b=books[name];string issue=BookIssue(b,InitialCash(name));if(issue!=null)return "A conta da carteira não fecha: "+issue;var j=ledgers[name];var e=j.Whole(b,LedgerEntry.Release,BuildNumber,note);
   try{j.Append(new List<LedgerEntry>{e});}catch(Exception x){if(!(x is IOException||x is UnauthorizedAccessException))throw;return "A decisão não pode ser gravada: "+x.Message;}
   j.OwedKind=j.OwedNote=null;SetAside(name);heldInMemory.Remove(name);LogIntegrity(name,"Liberada pelo usuário",note,b.History.Count);Log(WalletTitle(name)+": liberada. "+note);return null;
  }

  // ---- Evidence. Everything that may explain the incident is copied once, before the next save writes over it. Nothing here is ever deleted by the program.
  string EvidenceRoot(){return Path.Combine(folder,"evidencias-integridade");}
  void KeepEvidence(string name,string why,LedgerFile j){
   try{
    string path=BookPath(name),stem=Path.GetFileNameWithoutExtension(path);var kept=Directory.Exists(folder)?Directory.GetFiles(folder,Path.GetFileName(path)+".corrompido-*").OrderByDescending(x=>x,StringComparer.Ordinal).Take(1):new string[0];
    var daily=Directory.Exists(BackupFolder())?Directory.GetFiles(BackupFolder(),stem+"-????????.json").OrderByDescending(x=>x,StringComparer.Ordinal).Take(1):new string[0];
    var files=new[]{path,path+".bak",path+".tmp",LedgerPath(name),RescuePath(name)}.Concat(kept).Concat(daily).Where(File.Exists).ToArray();var sums=files.ToDictionary(f=>f,Sum);
    string dir=Path.Combine(EvidenceRoot(),stem+"-"+History.Hash(why+"|"+string.Join("|",sums.Values)));if(Directory.Exists(dir))return;
    if(Directory.Exists(EvidenceRoot())&&Directory.GetDirectories(EvidenceRoot()).Length>=40){LogIntegrity(name,"Evidência não copiada","já existem 40 casos guardados",0);return;}
    Directory.CreateDirectory(dir);var text=new StringBuilder("Caso de integridade financeira, somente simulação\r\nCarteira: "+name+"\r\nMotivo: "+why+"\r\nInstante UTC: "+History.Text(DateTime.UtcNow)+"\r\nBuild: "+BuildNumber+"\r\nLinhas do diário: "+j.Lines+(j.Damage==null?"":", "+j.Damage)+(j.Torn?", última linha incompleta":"")+"\r\n\r\nArquivos copiados, com tamanho e SHA-256:\r\n");int n=0;
    foreach(var f in files){string to=(++n)+"-"+Path.GetFileName(f);File.Copy(f,Path.Combine(dir,to),false);text.Append(to+"  "+new FileInfo(f).Length+"  "+sums[f]+"\r\n");}
    File.WriteAllText(Path.Combine(dir,"LEIA-ME.txt"),text.ToString(),new UTF8Encoding(true));
   }catch(Exception e){LogIntegrity(name,"Evidência incompleta",e.GetType().Name,0);}
  }
  static string Sum(string f){using(var h=SHA256.Create())using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))return string.Concat(h.ComputeHash(s).Select(b=>b.ToString("x2",CultureInfo.InvariantCulture)));}

  // ---- Facts for the readiness page. A check of a wallet each hour, an opening after everything that can contradict it was read, and each failure of a save when it ends.
  internal static Action SaleFault; // tests: something fails while the costs of a sale are recorded
  DateTime reconciledAt;bool writeFailing,openingTold;readonly Dictionary<string,string> vaultStates=new Dictionary<string,string>(StringComparer.Ordinal);
  WalletIntegrity[] UsedWallets(){return WalletChecks().Where(w=>w.Operations>0||w.Blocked).ToArray();}
  partial void VaultStart(){VaultCheck(DateTime.UtcNow);}
  partial void VaultTick(DateTime now){if(now<reconciledAt||now-reconciledAt>=TimeSpan.FromHours(1))VaultCheck(now);}
  void VaultCheck(DateTime now){
   reconciledAt=now;foreach(var w in UsedWallets()){
    ReadyFeed.Tell(ReadyFeed.Reconciled,w.Proven?1:0,1,w.Proven?null:w.State+": "+w.Detail,Chains.Bsc,w.Wallet);string was,state=w.State+"|"+w.Detail;if(vaultStates.TryGetValue(w.Wallet,out was)&&was==state)continue;vaultStates[w.Wallet]=state;LogIntegrity(w.Wallet,"Conferência",state,w.Operations);}
  }
  void TellOpening(){
   if(openingTold)return;openingTold=true;var used=UsedWallets();if(used.Length==0)return;var bad=used.Where(w=>!w.Proven).Select(w=>Names.Label(w.Wallet)+" "+w.State.ToLowerInvariant()).ToArray();ReadyFeed.Tell(ReadyFeed.Reopened,bad.Length==0?1:0,1,bad.Length==0?null:string.Join(", ",bad));
  }
  void WriteWent(){if(!writeFailing||storageFault||ledgers.Values.Any(j=>j.Behind))return;writeFailing=false;ReadyFeed.Tell(ReadyFeed.WriteFailure,1,1);}

  // ---- Before the file of the wallet. True = the journal has everything that this wallet did.
  bool CommitLedger(string name,Book b){
   LedgerFile j;if(!ledgers.TryGetValue(name,out j)){ledgers[name]=j=new LedgerFile(LedgerPath(name),js,InitialCash(name));j.Load();j.Forget();}
   string wrong=null;var list=j.OwedKind!=null?new List<LedgerEntry>{j.Whole(b,j.OwedKind,BuildNumber,j.OwedNote)}:j.Pending(b,BuildNumber,null,out wrong);
   try{
    if(wrong!=null){if(heldInMemory.ContainsKey(name)&&j.Hold==null||j.Hold!=null&&heldInMemory.ContainsKey(name)&&heldInMemory[name]==wrong)return false;j.Append(list);Block(name,b,wrong);Log("INTEGRIDADE: "+integrityNotes.Last());Notify(integrityNotes.Last(),"triangle-alert",Theme.Red);return !j.Behind;}
    if(list.Count==0)return true;bool late=j.Behind;j.Append(list);j.OwedKind=j.OwedNote=null;if(late)DropRescue(name);return true;
   }catch(Exception e){
    if(!(e is IOException||e is UnauthorizedAccessException))throw;if(!ledgerWarned){ledgerWarned=true;Log("Diário financeiro de "+Names.Label(name)+" não gravado: "+e.Message+". Novas entradas esperam a gravação voltar.");}writeFailing=true;LogIntegrity(name,"Diário sem gravação",e.GetType().Name,list.Count);KeepBlock(name,b);return false;
   }
  }
  bool ledgerWarned;
  bool RescueLedger(string name,Book b){
   LedgerFile j;if(!ledgers.TryGetValue(name,out j))return false;string wrong;var list=j.OwedKind!=null?new List<LedgerEntry>{j.Whole(b,j.OwedKind,BuildNumber,j.OwedNote)}:j.Pending(b,BuildNumber,"gravada na pasta de emergência",out wrong);if(list.Count==0)return true;
   try{j.Rescue(list,RescuePath(name));LogIntegrity(name,"Cópia de emergência","",list.Count);return true;}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;return false;}
  }
  bool lossTold;
  // How many operations of a wallet are on the disk. The permanent history receives only these, so it never tells one that the wallet may still lose.
  int KeptTrades(string name,Book b){LedgerFile j;return !storageFault||!ledgers.TryGetValue(name,out j)?b.History.Count:Math.Min(j.N,b.History.Count);}
  // The last chance to write, when the program closes with the disk refusing. again = asks the person, and only when an operation exists nowhere but in the memory.
  internal bool FinalSave(Func<string,bool> again=null){
   while(true){
    if(storageFault&&!storageRetry)return true;storageFault=false;SaveAll();if(!storageFault){storageRetry=false;storageIssue=null;WriteWent();return true;}
    var lost=books.Where(x=>{LedgerFile j;return ledgers.TryGetValue(x.Key,out j)&&x.Value.History.Count>j.N&&!RescueLedger(x.Key,x.Value);}).Select(x=>Names.Label(x.Key)).ToArray();
    if(lost.Length==0){if(writeFailing)ReadyFeed.Tell(ReadyFeed.WriteFailure,1,1);writeFailing=false;return true;}
    if(again==null||!again("O disco ainda recusa a gravação. A última operação simulada de "+string.Join(", ",lost)+" existe só na memória e se perde se o programa fechar agora.\n\n"+storageIssue+"\n\nLibere espaço ou acesso à pasta e tente de novo.")){if(!lossTold)ReadyFeed.Tell(ReadyFeed.WriteFailure,0,1,"o programa fechou com operação que nenhum disco aceitou");lossTold=true;writeFailing=false;return false;}
   }
  }

  // ---- Compares the wallets with the permanent history, which is written apart. It finds a folder of wallets that was replaced by an old one, journal included.
  internal async Task CrossCheck(){try{await CrossRead();}finally{if(!closing){TellOpening();VaultCheck(DateTime.UtcNow);}}}
  async Task CrossRead(){
   if(journal==null||closing)return;var filter=new HistoryFilter{Types=new[]{History.Operation}};List<OperationFact> facts;
   try{facts=await Task.Run(()=>journal.Read(filter).Select(OperationFact.Of).Where(f=>f!=null&&(f.Origin==History.Live||f.Origin==History.FromWallet)).ToList());}catch(Exception e){LogIntegrity("todas","Conferência adiada",e.GetType().Name,0);return;}if(closing)return;
   foreach(var name in books.Keys.ToArray()){
    LedgerFile j;if(!ledgers.TryGetValue(name,out j)||j.FirstAt==null)continue;var b=books[name];if(b.History.Count==0)continue;
    // Since the first operation that the wallet has, so a loss from before the journal is seen too. What came before belongs to a wallet that was started again. What the person accepted is not asked again.
    var first=b.History.Min(t=>t.Time.ToUniversalTime());var since=j.ReleasedAt!=null?History.Time(j.ReleasedAt):first<History.Time(j.FirstAt)?first:History.Time(j.FirstAt);
    var mine=new HashSet<string>(b.History.Select(t=>Mark(t.Address,t.Side==Ledger.Purchase,t.Time.ToUniversalTime())));
    int missing=facts.Count(f=>f.Wallet==name&&f.At>=since&&!mine.Contains(Mark(f.Address,f.Buy,f.At)));crossMissing[name]=missing;if(missing==0||IntegrityHold(name)!=null)continue;
    Block(name,b,"o histórico permanente tem "+missing+(missing==1?" operação que a carteira não tem":" operações que a carteira não tem"));Log("INTEGRIDADE: "+integrityNotes.Last());Notify(integrityNotes.Last(),"triangle-alert",Theme.Red);
   }
  }
  readonly Dictionary<string,int> crossMissing=new Dictionary<string,int>(StringComparer.Ordinal);
  static string Mark(string ca,bool buy,DateTime utc){return (ca??"").ToLowerInvariant()+"|"+buy+"|"+(utc.Ticks/10000).ToString(CultureInfo.InvariantCulture);}

  // ---- What the screens and the readiness page read
  internal WalletIntegrity[] WalletChecks(){
   return books.Select(x=>{
    LedgerFile j;ledgers.TryGetValue(x.Key,out j);var b=x.Value;double start=InitialCash(x.Key);var w=new WalletIntegrity{Wallet=x.Key,Operations=b.History.Count,Journaled=j==null?0:j.N,JournalSince=j==null?null:j.FirstAt,Realized=Realized(b.History)};int n;if(ledgerRecovered.TryGetValue(x.Key,out n))w.Recovered=n;
    if(b.History.All(t=>t!=null&&t.Amount>=0))w.CashGap=b.Cash-(start+(b.Legacy==null?0:b.Legacy.Cash)+b.History.Sum(t=>t.Side==Ledger.Purchase?-t.Amount:t.Amount));
    string issue=BookIssue(b,start),hold=IntegrityHold(x.Key);bool lost=unreadable.Contains(x.Key);w.Blocked=lost||issue!=null||hold!=null;w.Since=j==null?null:j.HoldAt;
    w.State=lost?"Ilegível":issue!=null?"Divergente":hold!=null?"Bloqueada":b.History.Count==0?"Sem operações":j!=null&&j.N==b.History.Count?"Comprovada":"Sem diário";w.Proven=w.State=="Comprovada";
    w.Detail=lost?"O arquivo e as cópias não puderam ser lidos.":issue!=null?Names.Human(issue):hold!=null?Names.Human(hold):w.Proven?"Saldo, posições, histórico e diário financeiro conferem.":w.State=="Sem operações"?"Nada para conferir.":"O diário financeiro ainda não acompanha esta carteira.";return w;
   }).ToArray();
  }
  string IntegrityText(){
   var all=WalletChecks();var t=new StringBuilder();foreach(var w in all.Where(w=>w.Operations>0||w.Blocked))t.AppendLine(Names.Label(w.Wallet)+": "+w.State+". "+w.Detail+(w.Recovered>0?" Operações reaplicadas nesta abertura: "+w.Recovered+".":"")+(w.JournalSince==null?"":" Diário desde "+History.Time(w.JournalSince).ToLocalTime().ToString("dd/MM/yyyy HH:mm")+", "+w.Journaled+" operações."));
   if(t.Length==0)t.AppendLine("Nenhuma carteira tem operações.");if(Directory.Exists(EvidenceRoot()))t.AppendLine("\nEvidências guardadas em: "+EvidenceRoot());return t.ToString();
  }
  // A blocked wallet is released here, one at a time, by an explicit choice.
  void AskIntegrity(){
   foreach(var name in books.Keys.ToArray()){
    string why=IntegrityHold(name);if(why==null||heldInMemory.ContainsKey(name)==false&&ledgers[name].Hold==null)continue;string issue=BookIssue(books[name],InitialCash(name));
    if(issue!=null){Say("A carteira "+Names.Label(name)+" está bloqueada para compras: "+Names.Human(why)+".\n\nA conta dela não fecha: "+Names.Human(issue)+". Por isso não pode ser liberada. As evidências estão em "+EvidenceRoot(),"Integridade financeira");continue;}
    if(!Ask("A carteira "+Names.Label(name)+" está bloqueada para compras: "+Names.Human(why)+".\n\nO saldo atual fecha com o histórico que ela tem, mas não há prova de que nenhuma operação falta. As posições e as saídas continuam funcionando, e os arquivos originais estão guardados em "+EvidenceRoot()+".\n\nAceitar a carteira como está e liberar novas compras simuladas?","Integridade financeira","Aceitar e liberar","Manter bloqueada"))continue;
    string bad=Release(name,"aceita pelo usuário como esta: "+why);if(bad!=null)Say(Names.Human(bad),"Integridade financeira");
   }
  }
  // Every copy of a wallet is unreadable and its journal is whole: the person may have it written again. The program is opened again afterwards, so that the
  // wallet passes through the same checks as any other.
  void AskRebuild(){
   foreach(var name in unreadable.ToArray()){
    var j=new LedgerFile(LedgerPath(name),js,InitialCash(name));j.Load();var b=j.Rebuild();if(b==null||BookIssue(b,InitialCash(name))!=null)continue;
    if(Ask("Nenhuma cópia da carteira "+Names.Label(name)+" pode ser lida, mas o diário financeiro dela está inteiro, com "+j.N+" operações.\n\nRecriar o arquivo a partir do diário? Saldo, posições e histórico voltam. As observações de pesquisa e a curva de patrimônio dessa carteira não. O arquivo ilegível fica guardado.","Integridade financeira","Recriar pelo diário","Não")){
     string bad=RebuildFile(name);Say(bad??"Arquivo recriado. Feche e abra o programa para voltar a simular.","Integridade financeira");}
   }
  }
  internal string RebuildFile(string name){
   var j=new LedgerFile(LedgerPath(name),js,InitialCash(name));j.Load();var b=j.Rebuild();if(b==null)return "O diário financeiro não está inteiro.";string issue=BookIssue(b,InitialCash(name));if(issue!=null)return Names.Human(issue);
   try{KeepEvidence(name,"arquivo recriado pelo diário financeiro",j);string path=BookPath(name);if(File.Exists(path))File.Move(path,Aside(path));
    b.Revision=DateTime.UtcNow.Ticks;Atomic(path,js.Serialize(b));LogIntegrity(name,"Recriada pelo diário","",j.N);return null;}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;return e.Message;}
  }
 }
}
