using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // Reading an answer without believing it: what does not have the expected form is null.
 static class SafeJson {
  static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
  public static Dictionary<string,object> D(object x){return x as Dictionary<string,object>??new Dictionary<string,object>();}
  public static bool Has(object o,string k){return D(o).ContainsKey(k);}
  public static object V(object o,params string[] path){foreach(var k in path){object x;o=D(o).TryGetValue(k,out x)?x:null;}return o;}
  public static string S(object o,params string[] path){return Convert.ToString(V(o,path),Inv);}
  public static double? N(object o,params string[] path){double x;return double.TryParse(S(o,path),NumberStyles.Float,Inv,out x)&&!double.IsInfinity(x)&&!double.IsNaN(x)?(double?)x:null;}
  public static bool IsList(object o){return o is System.Collections.IEnumerable&&!(o is string)&&!(o is Dictionary<string,object>);}
  public static object[] A(object o){return IsList(o)?((System.Collections.IEnumerable)o).Cast<object>().ToArray():new object[0];}
  // The flag of GoPlus: "0" or "1", and nothing else is an answer.
  public static bool? Flag(object o,params string[] path){string s=S(o,path);return s=="0"?(bool?)false:s=="1"?(bool?)true:null;}
 }

 // A PumpSwap pool, by the bytes of its account. Read against real pools in 12/2026: the two tokens must be in their places, or nothing here is believed.
 public sealed class PumpPool {
  public const string Program="pAMMBay6oceH9fJKBRHGP5D4bD4sWpmSwMn52FMfXEA";static readonly byte[] mark={241,154,109,4,17,177,109,188};public const int Least=243;
  public string Creator,Base,Quote,Lp,CoinCreator;public double LpMinted;public int Index;
  public static PumpPool Read(byte[] b){
   if(b==null||b.Length<Least||!b.Take(8).SequenceEqual(mark))return null;Func<int,string> key=at=>SolText.Encode(b.Skip(at).Take(32).ToArray());return new PumpPool{Creator=key(11),Base=key(43),Quote=key(75),Lp=key(107),LpMinted=BitConverter.ToUInt64(b,203),Index=BitConverter.ToUInt16(b,9),CoinCreator=key(211)};
  }
 }
 public static class SolText {
  const string Letters="123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
  public static string Encode(byte[] b){
   var digits=new List<int>();foreach(byte x in b){int carry=x;for(int i=0;i<digits.Count;i++){carry+=digits[i]<<8;digits[i]=carry%58;carry/=58;}while(carry>0){digits.Add(carry%58);carry/=58;}}
   int zeros=b.TakeWhile(x=>x==0).Count();digits.Reverse();return new string('1',zeros)+new string(digits.Select(d=>Letters[d]).ToArray());
  }
  // The addresses that a program can derive from these parts, one for each value of the last byte. Only the program itself can sign for one of them, so a match proves where
  // the account came from, without asking anybody.
  public static string[] Derived(string program,params byte[][] parts){
   var tail=Chains.Base58(program).Concat(Encoding.ASCII.GetBytes("ProgramDerivedAddress")).ToArray();var head=parts.SelectMany(p=>p).ToArray();
   using(var h=System.Security.Cryptography.SHA256.Create())return Enumerable.Range(0,256).Select(i=>Encode(h.ComputeHash(head.Concat(new[]{(byte)(255-i)}).Concat(tail).ToArray()))).ToArray();
  }
  public static byte[] Data(object account){var a=SafeJson.A(SafeJson.V(account,"data"));string s=a.Length==2&&(a[1] as string)=="base64"?a[0] as string:null;if(s==null)return null;try{return Convert.FromBase64String(s);}catch(FormatException){return null;}}
 }
 // Every account of one token, summed by owner. Whole = the sum is the supply, so nobody is missing.
 public sealed class SolHolders {
  public readonly Dictionary<string,double> Owners=new Dictionary<string,double>(StringComparer.Ordinal);public double Sum;public int Accounts;public long Slot;
  // null = the answer does not have the expected form. slice = 32 bytes of the owner and 8 of the balance.
  public static SolHolders Read(object answer){
   var h=new SolHolders();double? slot=SafeJson.N(answer,"context","slot");var list=SafeJson.V(answer,"value");if(!(slot>0)||!SafeJson.IsList(list))return null;h.Slot=(long)slot.Value;
   foreach(var x in SafeJson.A(list)){var b=SolText.Data(SafeJson.V(x,"account"));if(b==null||b.Length!=40)return null;h.Accounts++;double n=BitConverter.ToUInt64(b,32);if(n==0)continue;string k=Convert.ToBase64String(b,0,32);double was;h.Owners.TryGetValue(k,out was);h.Owners[k]=was+n;h.Sum+=n;}return h;
  }
  public static string Key(string address){return Convert.ToBase64String(Chains.Base58(address));}
 }

 // Solana. The chain answers almost everything here: who may create or freeze, the functions of the token, who can take the liquidity, and every holder.
 public sealed class SolanaSafety {
  public const string Rules="sol-2",Pump="6EF8rrecthR5Dkzon8Nwu78hRvfCKubJ14M5uBEwF6P",Classic="TokenkegQfeZyiNwAJbNbGKPFXCWuBvf9Ss623VQ5DA",Token22="TokenzQdBNbLqP5VEhdkAS6EPFLC1PHnBqCXEpPxuEb",System="11111111111111111111111111111111",Incinerator="1nc1nerator11111111111111111111111111111111";
  public const double EmptyLp=100;public const int Signatures=100;
  static readonly string[] plan={"formato=Formato do mercado","emissao=Poder de criar unidades","congelar=Poder de congelar contas","funcoes=Funções do token","imposto=Imposto do token","liquidez=Liquidez presa","vendas=Vendas recentes","carteiras=Dez maiores carteiras","criador=Saldo do criador","iguais=Carteiras com saldo igual","blocos=Transações no mesmo bloco","segunda=Confirmação da segunda fonte"};
  // Only description, or a power that ends when somebody holds the token.
  static readonly string[] harmless={"metadataPointer","tokenMetadata","groupPointer","tokenGroup","groupMemberPointer","tokenGroupMember","mintCloseAuthority","immutableOwner"};
  readonly SafetyAccess access;readonly Dictionary<string,DateTime> big;
  // big = tokens with more holders than one answer can bring. Asking again would only spend the quota.
  public SolanaSafety(SafetyAccess access,Dictionary<string,DateTime> big){this.access=access;this.big=big;}
  static Dictionary<string,object> Options(params object[] more){var d=new Dictionary<string,object>{{"commitment","confirmed"}};for(int i=0;i+1<more.Length;i+=2)d[(string)more[i]]=more[i+1];return d;}
  NetValues Accounts(params string[] keys){return access.Net.Ask(new[]{new ChainAsk{Method="getMultipleAccounts",Args=new object[]{keys,Options("encoding","jsonParsed")}}});}
  static object[] Rows(NetValues r,int count,out long slot){slot=(long)(r.Ok&&r.Errors[0]==null?SafeJson.N(r.Values[0],"context","slot")??0:0);var a=slot>0?SafeJson.A(SafeJson.V(r.Values[0],"value")):new object[0];return a.Length==count?a:null;}
  // One question that answers a list of accounts may be answered by the first node and not say everything. A null account does not exist at that moment.
  public SafetyVerdict Audit(AssetKey key,NetQuote q){
   var s=new SafetySheet(key,SafetyRules.Of(Chains.Solana),plan);
   if(key.Dex!="pumpswap"||key.Pair==""){s.Fail("formato","só o PumpSwap tem leitura completa aqui. Este mercado é "+key.Dex,new NetResult{Source="identidade do mercado",Received=DateTime.UtcNow});return s.Close();}
   Sales(s,q);long slot;var r=Accounts(key.Address,key.Pair);var a=Rows(r,2,out slot);if(a==null){s.Doubt("formato",SafetyAccess.Why(r,0),r);return s.Close();}
   var info=Token(s,key,a[0],r,slot);var pool=Pool(s,key,q,a[1],r,slot);if(pool!=null){access.Left.Block=slot;access.Left.Mint=key.Address;access.Left.Migrated=Migrated(key.Address,pool);if(pool.CoinCreator!=System)s.Creator=access.Left.CoinCreator=pool.CoinCreator;}if(info==null||pool==null||s.Bad&&!access.Holding)return s.Close();
   bool named=pool.CoinCreator!=System;long at2;var r2=named?Accounts(pool.Lp,pool.CoinCreator):Accounts(pool.Lp);var b=Rows(r2,named?2:1,out at2);if(b==null){s.Doubt("liquidez",SafetyAccess.Why(r2,0),r2);return s.Close();}
   Liquidity(s,pool,b[0],r2,at2);if(s.Bad||access.Holding)return s.Close();
   Second(s,key);if(s.Bad)return s.Close();
   Holders(s,key,pool,info,named,named?b[1]:null,r2);if(s.Bad)return s.Close();
   Blocks(s,key);return s.Close();
  }
  // The market that Pump.fun opens when its curve ends is the first one of the token, made by an address that only its program can use.
  internal static bool Migrated(string mint,PumpPool pool){return pool.Index==0&&SolText.Derived(Pump,Encoding.ASCII.GetBytes("pool-authority"),Chains.Base58(mint)).Contains(pool.Creator);}
  static void Sales(SafetySheet s,NetQuote q){
   if(q==null||!q.Sells5.HasValue){s.Doubt("vendas","a cotação não informou as vendas");return;}var from=new NetResult{Source=q.Origin,Received=q.Received};
   if(q.Sells5>0)s.Pass("vendas",q.Sells5+(q.Sells5==1?" venda":" vendas")+" nos últimos 5 minutos, pela cotação",from,0,q.Sells5);else s.Doubt("vendas","nenhuma venda nos últimos 5 minutos",from);
  }
  sealed class Mint {public string Program;public double Supply;}
  Mint Token(SafetySheet s,AssetKey key,object account,NetResult r,long slot){
   var parsed=SafeJson.V(account,"data","parsed");var info=SafeJson.V(parsed,"info");string program=SafeJson.S(account,"owner");double? supply=SafeJson.N(info,"supply");
   if(SafeJson.S(parsed,"type")!="mint"||program!=Classic&&program!=Token22||!(supply>0)){s.Doubt("funcoes","a conta não é um token reconhecido",r,slot);return null;}
   string grew=access.Past.Supply(key,supply.Value);if(grew!=null)s.Moved(grew,r,slot,true);Power(s,"emissao",info,"mintAuthority","ninguém pode criar unidades","uma conta pode criar unidades",r,slot,false);Power(s,"congelar",info,"freezeAuthority","ninguém pode congelar contas","uma conta pode congelar a carteira de quem comprou",r,slot,true);
   double tax=0;string unknown=null,bad=null;bool trap=false,stops=false;bool taxRead=true;Action<string,bool> no=(why,critical)=>{bad=bad??why;trap|=critical;};
   object list=SafeJson.V(info,"extensions");if(SafeJson.Has(info,"extensions")&&!SafeJson.IsList(list))unknown="lista ilegível";
   foreach(var x in SafeJson.A(list)){
    string name=SafeJson.S(x,"extension");var state=SafeJson.V(x,"state");Func<string,bool?> none=f=>!SafeJson.Has(state,f)?null:(bool?)(SafeJson.V(state,f)==null);
    if(harmless.Contains(name))continue;
    if(name=="transferFeeConfig"){double? older=SafeJson.N(state,"olderTransferFee","transferFeeBasisPoints"),newer=SafeJson.N(state,"newerTransferFee","transferFeeBasisPoints");var fixedFee=none("transferFeeConfigAuthority");if(!older.HasValue||!newer.HasValue||!fixedFee.HasValue)taxRead=false;else{tax=Math.Max(older.Value,newer.Value)/100;if(fixedFee==false)no("uma conta pode aumentar o imposto",false);}}
    else if(name=="permanentDelegate"){var free=none("delegate");if(!free.HasValue)unknown=unknown??name;else if(free==false)no("uma conta pode mover o saldo de qualquer carteira",true);}
    else if(name=="transferHook"){var a=none("programId");var b=none("authority");if(!a.HasValue||!b.HasValue)unknown=unknown??name;else if(a==false)no("um programa externo decide cada transferência",true);else if(b==false)no("uma conta pode pôr um programa que decide cada transferência",false);}
    else if(name=="nonTransferable"){no("o token não pode ser transferido",true);stops=true;}
    else if(name=="defaultAccountState"){string how=SafeJson.S(state,"accountState");if(how=="frozen")no("as contas novas nascem congeladas",true);else if(how!="initialized")unknown=unknown??name;}
    else if(name=="pausableConfig"){var free=none("authority");object p=SafeJson.V(state,"paused");if(!free.HasValue||!(p is bool))unknown=unknown??name;else if((bool)p){no("as transferências estão pausadas",true);stops=true;}else if(free==false)no("uma conta pode pausar as transferências",false);}
    else unknown=unknown??name;
   }
   if(bad!=null)s.Fail("funcoes",bad,r,slot,null,trap,stops);else if(unknown!=null)s.Doubt("funcoes","função sem regra definida: "+unknown,r,slot);else s.Pass("funcoes",program==Classic?"token clássico, sem funções extras":"nenhuma função que prenda ou mova o saldo",r,slot);
   if(taxRead&&tax>=0&&tax<=100){SafetyMath.TaxCheck(s,tax,tax,r,slot);string rose=access.Past.Tax(key,tax);if(rose!=null)s.Moved(rose,r,slot,false);}else s.Doubt("imposto","imposto de transferência ilegível",r,slot);return new Mint{Program=program,Supply=supply.Value};
  }
  static void Power(SafetySheet s,string k,object info,string field,string none,string some,NetResult r,long slot,bool critical){if(!SafeJson.Has(info,field))s.Doubt(k,"a fonte não informou",r,slot);else if(SafeJson.V(info,field)==null)s.Pass(k,none,r,slot);else s.Fail(k,some,r,slot,null,critical);}
  static PumpPool Pool(SafetySheet s,AssetKey key,NetQuote q,object account,NetResult r,long slot){
   var p=SafeJson.S(account,"owner")==PumpPool.Program?PumpPool.Read(SolText.Data(account)):null;if(p==null){s.Doubt("formato","a conta do mercado não tem o formato conhecido do PumpSwap",r,slot);return null;}
   if(p.Base!=key.Address||q!=null&&!string.IsNullOrEmpty(q.QuoteToken)&&p.Quote!=q.QuoteToken){s.Doubt("formato","os tokens do mercado não são os da cotação",r,slot);return null;}s.Pass("formato","PumpSwap confirmado na cadeia",r,slot);return p;
  }
  static void Liquidity(SafetySheet s,PumpPool p,object account,NetResult r,long slot){
   double? left=SafeJson.S(account,"data","parsed","type")=="mint"?SafeJson.N(account,"data","parsed","info","supply"):null;if(p.LpMinted<=EmptyLp){s.Fail("liquidez","o mercado está sem liquidez",r,slot,0,true);return;}
   if(!(left>=0)||left>p.LpMinted){s.Doubt("liquidez","não foi possível ler quem pode retirar a liquidez",r,slot);return;}double burned=100*(1-left.Value/p.LpMinted);if(burned>=SafetyRules.MinLockedPct)s.Pass("liquidez",SafetyMath.Pct(burned)+" dos recibos de liquidez foram destruídos",r,slot,burned);else s.Fail("liquidez","só "+SafetyMath.Pct(burned)+" da liquidez está presa. O resto pode ser retirado",r,slot,burned);
  }
  void Second(SafetySheet s,AssetKey key){
   var j=access.Web("https://"+SafetySources.GoPlus+"/api/v1/solana/token_security?contract_addresses="+key.Address);if(!j.Ok){s.Doubt("segunda",SafetyAccess.Why(j),j);return;}var v=SafeJson.V(j.Json,"result",key.Address);if(!(v is Dictionary<string,object>)){s.Doubt("segunda","a fonte ainda não analisou este token",j);return;}
   var said=new List<string>();var missing=new List<string>();Action<string,string,bool?> see=(name,text,bad)=>{if(!bad.HasValue)missing.Add(name);else if(bad.Value)said.Add(text);};
   see("mintable","pode criar unidades",SafeJson.Flag(v,"mintable","status"));see("freezable","pode congelar contas",SafeJson.Flag(v,"freezable","status"));see("balance_mutable_authority","pode mudar saldos",SafeJson.Flag(v,"balance_mutable_authority","status"));see("transfer_fee_upgradable","pode mudar o imposto",SafeJson.Flag(v,"transfer_fee_upgradable","status"));
   see("transfer_hook_upgradable","pode pôr um programa nas transferências",SafeJson.Flag(v,"transfer_hook_upgradable","status"));see("non_transferable","não pode ser transferido",SafeJson.Flag(v,"non_transferable"));string born=SafeJson.S(v,"default_account_state");see("default_account_state","contas nascem congeladas",born=="1"?(bool?)false:born=="2"?(bool?)true:null);
   see("transfer_hook","tem programa nas transferências",SafeJson.IsList(SafeJson.V(v,"transfer_hook"))?(bool?)(SafeJson.A(SafeJson.V(v,"transfer_hook")).Length>0):null);if(SafeJson.A(SafeJson.V(v,"creators")).Any(c=>SafeJson.Flag(c,"malicious_address")==true))said.Add("criador marcado como malicioso");
   if(said.Count>0)s.Fail("segunda","a GoPlus diz que o token "+string.Join(", ",said),j);else if(missing.Count>0)s.Doubt("segunda","faltam campos: "+string.Join(", ",missing),j);else s.Pass("segunda","a GoPlus não aponta nenhum poder sobre o token",j);
  }
  void Holders(SafetySheet s,AssetKey key,PumpPool pool,Mint mint,bool named,object creator,NetResult creatorRead){
   DateTime until;lock(big)if(big.TryGetValue(key.Address,out until)&&DateTime.UtcNow<until){foreach(var k in new[]{"carteiras","criador","iguais"})s.Doubt(k,"donos demais para uma só leitura desta fonte");return;}
   var filters=new List<object>{new Dictionary<string,object>{{"memcmp",new Dictionary<string,object>{{"offset",0},{"bytes",key.Address}}}}};if(mint.Program==Classic)filters.Add(new Dictionary<string,object>{{"dataSize",165}});
   var r=access.Net.Ask(new[]{new ChainAsk{Method="getProgramAccounts",Args=new object[]{mint.Program,Options("encoding","base64","withContext",true,"dataSlice",new Dictionary<string,object>{{"offset",32},{"length",40}},"filters",filters.ToArray())}}});
   if(!r.Ok&&r.Why!=null&&r.Why.IndexOf("grande demais",StringComparison.Ordinal)>=0)lock(big)big[key.Address]=DateTime.UtcNow.AddMinutes(60);
   var h=r.Ok&&r.Errors[0]==null?SolHolders.Read(r.Values[0]):null;if(h==null||h.Accounts==0||Math.Abs(h.Sum/mint.Supply-1)>SafetyRules.SupplyGap){string why=h==null||h.Accounts==0?SafetyAccess.Why(r,0):"a soma dos saldos não fecha com a oferta";foreach(var k in new[]{"carteiras","criador","iguais"})s.Doubt(k,why,r);return;}
   // The pool and the address where tokens are destroyed are not wallets. Everything else counts, also what may be a program: that only makes the check harder.
   string vault=SolHolders.Key(key.Pair),burn=SolHolders.Key(Incinerator);var shares=h.Owners.Where(x=>x.Key!=vault&&x.Key!=burn).Select(x=>100*x.Value/mint.Supply).OrderByDescending(x=>x).ToArray();double top=shares.Take(10).Sum();
   if(shares.Length<SafetyRules.MinWallets)s.Doubt("carteiras","só "+shares.Length+" carteiras com saldo",r,h.Slot);else if(top>SafetyRules.MaxTopPct)s.Fail("carteiras","as dez maiores têm "+SafetyMath.Pct(top)+" da oferta",r,h.Slot,top);else s.Pass("carteiras","as dez maiores têm "+SafetyMath.Pct(top)+" da oferta, de "+shares.Length+" com saldo",r,h.Slot,top);
   access.Left.Largest=h.Owners.Where(x=>x.Key!=vault&&x.Key!=burn).OrderByDescending(x=>x.Value).Take(10).Select(x=>SolText.Encode(Convert.FromBase64String(x.Key))).ToArray();SafetyMath.TwinCheck(s,shares,r,h.Slot);
   // A program in the place of the creator hides who receives, and then his balance cannot be known.
   string owner=SafeJson.S(creator,"owner");if(!named){s.Doubt("criador","o mercado não diz quem criou o token",creatorRead);return;}if(creator!=null&&owner!=System){s.Doubt("criador","o criador é um programa, e quem está atrás dele é desconhecido",creatorRead);return;}
   double held=new[]{pool.CoinCreator,pool.Creator}.Distinct().Sum(c=>{double x;return h.Owners.TryGetValue(SolHolders.Key(c),out x)?100*x/mint.Supply:0;});if(held>SafetyRules.MaxCreatorPct)s.Fail("criador","o criador tem "+SafetyMath.Pct(held)+" da oferta",r,h.Slot,held);else s.Pass("criador","o criador tem "+SafetyMath.Pct(held)+" da oferta",r,h.Slot,held);
  }
  void Blocks(SafetySheet s,AssetKey key){
   var r=access.Net.Ask(new[]{new ChainAsk{Method="getSignaturesForAddress",Args=new object[]{key.Pair,Options("limit",Signatures)}}});var rows=r.Ok&&r.Errors[0]==null?PublicApi.SolanaSignatures(r.Values[0]):null;if(rows==null){s.Doubt("blocos",SafetyAccess.Why(r,0),r);return;}
   var done=rows.Where(x=>!x.Failed).ToArray();if(done.Length<SafetyRules.MinTransfers){s.Doubt("blocos","só "+done.Length+" transações lidas",r);return;}int most=done.GroupBy(x=>x.Slot).Max(g=>g.Count());double pct=100.0*most/done.Length;long slot=done.Max(x=>x.Slot);
   if(most>=SafetyRules.BlockWallets&&pct>=SafetyRules.BlockSharePct)s.Fail("blocos",most+" de "+done.Length+" transações no mesmo bloco",r,slot,pct);else s.Pass("blocos","no máximo "+most+" de "+done.Length+" transações no mesmo bloco",r,slot,pct);
  }
 }
}
