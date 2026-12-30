using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;

namespace BNBIntelligence {
 // ---- The family of a contract: what is left of its code when the parts that change in each copy are taken out. Two contracts of one family were made from the same text.
 // It does not say who made them: a launchpad creates thousands of equal contracts for strangers. That is why a big family is a platform and accuses nobody.
 public sealed class CodeFamily {
  public const string Rules="familia-1";
  public string Hash,Functions,Target;public int Bytes;public string[] Selectors=new string[0],Powers=new string[0];public bool Clone,Delegates,Destroys;
  // EIP-1167: 45 bytes that send everything to another contract. The target is the family, because it is the code that runs.
  const string CloneHead="363d3d373d3d3d363d73",CloneTail="5af43d82803e903d91602b57fd5bf3";
  // The first four bytes of keccak-256 of each signature, checked by a test. Presence in the code says that the function is there, not who may call it.
  internal static readonly Dictionary<string,string> Known=new Dictionary<string,string>(StringComparer.Ordinal){
   {"40c10f19","mint(address,uint256)"},{"a0712d68","mint(uint256)"},{"8456cb59","pause()"},{"f9f92be4","blacklist(address)"},{"404e5129","blacklist(address,bool)"},{"44337ea1","addToBlacklist(address)"},{"0ecb93c0","addBlackList(address)"},{"153b0d1e","setBlacklist(address,bool)"},
   {"437823ec","excludeFromFee(address)"},{"c0246668","excludeFromFees(address,bool)"},{"52f7c988","setFee(uint256,uint256)"},{"0b78f9c0","setFees(uint256,uint256)"},{"c647b20e","setTaxes(uint256,uint256)"},{"ec28438a","setMaxTxAmount(uint256)"},{"ea1644d5","setMaxWalletSize(uint256)"},
   {"8a8c523c","enableTrading()"},{"c9567bf9","openTrading()"},{"c2e5ec04","setTradingEnabled(bool)"},{"3659cfe6","upgradeTo(address)"},{"4f1ef286","upgradeToAndCall(address,bytes)"}};

  // Null when the answer is not the code of a contract: empty, malformed, or a wallet that delegated its code (EIP-7702).
  public static CodeFamily Of(object answer){
   if(ChainPlaces.IsContract(answer)!=true)return null;string hex=((string)answer).Substring(2).ToLowerInvariant();if(hex.Length%2!=0)return null;var f=new CodeFamily{Bytes=hex.Length/2};
   if(hex.Length==90&&hex.StartsWith(CloneHead,StringComparison.Ordinal)&&hex.EndsWith(CloneTail,StringComparison.Ordinal)){f.Clone=true;f.Target="0x"+hex.Substring(20,40);f.Hash=Digest("clone|"+f.Target);return f;}
   var code=new byte[hex.Length/2];for(int i=0;i<code.Length;i++)code[i]=Convert.ToByte(hex.Substring(2*i,2),16);int end=code.Length-Metadata(code);
   // The code is walked by instruction. The data of PUSH20 to PUSH32 are addresses, limits and other values fixed when the contract was created: they become zero.
   var mask=new byte[end];Array.Copy(code,mask,end);var found=new SortedSet<string>(StringComparer.Ordinal);
   for(int i=0;i<end;i++){
    byte op=code[i];if(op==0xf4)f.Delegates=true;else if(op==0xff)f.Destroys=true;if(op<0x60||op>0x7f)continue;int size=op-0x5f,stop=Math.Min(end,i+1+size);
    // PUSH4 followed, in the next instructions, by EQ: a function in the table of the contract.
    if(size==4&&stop<end&&(code[stop]==0x14||stop+1<end&&code[stop]>=0x80&&code[stop]<=0x9f&&code[stop+1]==0x14))found.Add(hex.Substring(2*(i+1),8));
    if(size>=20)for(int k=i+1;k<stop;k++)mask[k]=0;i=stop-1;
   }
   f.Hash=Digest("codigo|"+string.Concat(mask.Select(b=>b.ToString("x2",CultureInfo.InvariantCulture))));f.Selectors=found.ToArray();
   // The same functions with another text: a variant. With few functions it would join contracts that have nothing in common.
   if(f.Selectors.Length>=8)f.Functions=Digest("funcoes|"+string.Join(",",f.Selectors));f.Powers=f.Selectors.Where(Known.ContainsKey).Select(s=>Known[s]).ToArray();return f;
  }
  // The compiler ends the code with a CBOR map and its size in two bytes. It changes with a comment or with the name of a file, so it is not part of the text.
  static int Metadata(byte[] c){
   if(c.Length<4)return 0;int size=c[c.Length-2]*256+c[c.Length-1]+2;if(size<8||size>=c.Length||size>300)return 0;int at=c.Length-size;if(c[at]<0xa1||c[at]>0xa4)return 0;
   for(int i=at+1;i+4<c.Length;i++){string s=System.Text.Encoding.ASCII.GetString(c,i,4);if(s=="ipfs"||s=="solc"||s=="bzzr")return size;}return 0;
  }
  static string Digest(string s){using(var h=SHA256.Create())return string.Concat(h.ComputeHash(System.Text.Encoding.ASCII.GetBytes(s)).Take(12).Select(b=>b.ToString("x2",CultureInfo.InvariantCulture)));}

  public static List<StudyReading> Readings(CodeFamily f,ChainResult from){
   const string source="BNB Chain, código do contrato";var list=new List<StudyReading>();
   Action<string,double?,string,ReadingState,string> put=(key,value,text,state,limits)=>list.Add(new StudyReading{Key=key,Value=value,Text=text,State=state,Source=source,Block=from.Block,BlockAt=from.Stamp==null?null:from.Stamp.BlockAt,Trust=state==ReadingState.Proven?Trust.High:Trust.Low,Coverage=1,Limits=limits,Rules=Rules});
   put("familia_codigo",null,f.Hash,ReadingState.Proven,f.Clone?"clone de "+f.Target+": a família é o contrato que ele executa":"código sem os endereços, os valores fixados na criação e a assinatura do compilador; diz que o texto é igual, não quem o publicou");
   if(f.Functions!=null)put("familia_funcoes",null,f.Functions,ReadingState.Proven,f.Selectors.Length+" funções na tabela do contrato");else list.Add(new StudyReading{Key="familia_funcoes",State=ReadingState.Unknown,Why=f.Clone?"clone: a tabela está no outro contrato":"menos de oito funções reconhecidas",Source=source,Rules=Rules});
   if(!f.Clone&&f.Selectors.Length>0){put("codigo_poderes_n",f.Powers.Length,null,ReadingState.Estimated,"funções presentes no código"+(f.Powers.Length>0?": "+string.Join(", ",f.Powers):"")+". Não diz quem pode chamar, e nome diferente não aparece");put("codigo_delega",null,f.Delegates?"sim":"não",ReadingState.Estimated,"instrução DELEGATECALL presente; pode vir de uma biblioteca comum e não prova que o código troque");}
   return list;
  }
 }

 // Reads the code of the contracts that entered the study, a few at a time, only through the spare access. One question for each contract, once.
 public sealed class FamilyReader {
  public const int Batch=8,PerHour=120,MostWaiting=400,Tries=4;public const double Every=30,Expire=3600;
  sealed class Wish {public AssetKey Asset;public double At,Due;public int Tried;}
  readonly object gate=new object();readonly Dictionary<string,Wish> queue=new Dictionary<string,Wish>(StringComparer.Ordinal);readonly Queue<double> asked=new Queue<double>();double next;public int Read,Failed,Lost,Asked;public string Gap;
  public int Waiting{get{lock(gate)return queue.Count;}}
  public void Want(AssetKey a,double clock){lock(gate){string k=a.ToString();if(queue.ContainsKey(k))return;if(queue.Count>=MostWaiting){Lost++;queue.Remove(queue.OrderBy(x=>x.Value.At).First().Key);}queue[k]=new Wish{Asset=a,At=clock,Due=clock};}}
  public bool Due(double clock){lock(gate)return clock>=next&&queue.Values.Any(w=>w.Due<=clock);}
  // Waits for the network: never in the thread of the window. The newest contracts first, because a sample is only useful near its decision.
  public List<KeyValuePair<AssetKey,CodeFamily>> Next(double clock,Action<AssetKey,List<StudyReading>> tell){
   var done=new List<KeyValuePair<AssetKey,CodeFamily>>();Wish[] some;
   lock(gate){
    next=clock+Every;foreach(var old in queue.Where(x=>clock-x.Value.At>Expire).Select(x=>x.Key).ToArray()){queue.Remove(old);Lost++;}while(asked.Count>0&&clock-asked.Peek()>=3600)asked.Dequeue();
    int room=Math.Min(Batch,PerHour-asked.Count);if(room<=0){Gap="limite de "+PerHour+" contratos por hora";return done;}some=queue.Values.Where(w=>w.Due<=clock).OrderByDescending(w=>w.At).Take(room).ToArray();
   }
   if(some.Length==0)return done;string full=SpareChain.Now.Refusal(StudiesP1.Families);if(full!=null){Gap=full;return done;}
   ChainAnswer r;try{r=SpareChain.Now.Read(new ChainRequest{Study=StudiesP1.Families,Priority=StudyPriority.Background,Asks=some.Select(w=>ChainAsk.Code(w.Asset.Address)).ToArray()});}catch(Exception e){r=new ChainAnswer{Issue=AskIssue.Transient,Why=e.GetType().Name};}
   if(r.Issue!=AskIssue.Off&&r.Issue!=AskIssue.Busy)lock(gate){Asked+=some.Length;foreach(var w in some)asked.Enqueue(clock);}bool whole=r.Ok&&r.Block.HasValue&&r.Values!=null&&r.Values.Length==some.Length;if(!whole)Gap=r.Why??"resposta incompleta";
   for(int i=0;i<some.Length;i++){
    var w=some[i];var code=whole?r.Values[i] as string:null;var f=code==null?null:CodeFamily.Of(code);
    if(f!=null){Read++;lock(gate)queue.Remove(w.Asset.ToString());tell(w.Asset,CodeFamily.Readings(f,r));done.Add(new KeyValuePair<AssetKey,CodeFamily>(w.Asset,f));continue;}
    // No room is not an attempt. "0x" may be a node that does not have the new contract yet, so it is asked again, and never means "no code".
    if(r.Issue==AskIssue.Off||r.Issue==AskIssue.Busy)continue;w.Tried++;w.Due=clock+60*Math.Pow(2,w.Tried);if(w.Tried<Tries)continue;Failed++;lock(gate)queue.Remove(w.Asset.ToString());
    tell(w.Asset,new List<StudyReading>{new StudyReading{Key="familia_codigo",State=ReadingState.Failed,Why=whole?"o nó não devolveu o código do contrato":Gap,Source="BNB Chain, código do contrato",Rules=CodeFamily.Rules}});
   }
   return done;
  }
 }
}
