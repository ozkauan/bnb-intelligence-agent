using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // An invented token in each network, in the format of the public sources, that passes everything. Each test breaks one thing.
 public sealed class SafeWorld {
  static Dictionary<string,object> O(params object[] kv){var d=new Dictionary<string,object>();for(int i=0;i<kv.Length;i+=2)d[(string)kv[i]]=kv[i+1];return d;}
  public readonly FakeWeb Web=new FakeWeb();public Func<string,string,object,object> Change;public Func<string,object[],object> Extra;public bool Later;public readonly Dictionary<string,object> Reads=new Dictionary<string,object>();public int FailAt=-1,Asked;public string Down; // Change(method, target, answer) = another answer. FailAt = the request that does not arrive
  public SafeWorld(){Web.Reply=Reply;Web.LatencyMs=0;}
  // ---- Solana
  public string Mint=NetWorld.Sol(1),PoolKey=NetWorld.Sol(2),Lp=NetWorld.Sol(3),Creator=NetWorld.Sol(4),Quote=Chains.Find(Chains.Solana).Wrapped,Program=SolanaSafety.Classic,CreatorProgram=SolanaSafety.System;public bool CreatorExists=true;
  public Dictionary<string,object> MintInfo=O("decimals",6,"supply","1000000000000","mintAuthority",null,"freezeAuthority",null,"isInitialized",true);public List<object> Extensions;public double LpMinted=4000000,LpLeft=0;public Dictionary<string,double> Held=new Dictionary<string,double>();public List<long> Slots=Enumerable.Range(0,40).Select(i=>380000000L-i/2).ToList();
  public Dictionary<string,object> SolSays=O("mintable",O("status","0"),"freezable",O("status","0"),"balance_mutable_authority",O("status","0"),"transfer_fee_upgradable",O("status","0"),"transfer_hook_upgradable",O("status","0"),"non_transferable","0","default_account_state","1","transfer_hook",new object[0],"creators",new object[0]);
  public byte[] PoolBytes(){var b=new List<byte>{241,154,109,4,17,177,109,188,255,0,0};foreach(var k in new[]{NetWorld.Sol(9),Mint,Quote,Lp,NetWorld.Sol(10),NetWorld.Sol(11)})b.AddRange(Chains.Base58(k));b.AddRange(BitConverter.GetBytes((ulong)LpMinted));b.AddRange(Chains.Base58(Creator));b.AddRange(new byte[58]);return b.ToArray();}
  public AssetKey SolKey{get{return new AssetKey(Mint,PoolKey,"pumpswap",Chains.Solana);}}
  public void Fill(){Held.Clear();Held[PoolKey]=3e11;for(int i=0;i<40;i++)Held[NetWorld.Sol(100+i)]=3e9*Math.Pow(.95,i);Held[Creator]=1e10;double rest=1e12-Held.Values.Sum();for(int i=0;i<200;i++)Held[NetWorld.Sol(200+i)]=Held.Count>=0?rest/200*(.5+i/199.0):0;}
  static object Blob(string owner,byte[] b){return O("owner",owner,"data",new object[]{Convert.ToBase64String(b),"base64"},"lamports",1);}
  object Account(string key){
   if(key==Mint){var info=new Dictionary<string,object>(MintInfo);if(Extensions!=null)info["extensions"]=Extensions.ToArray();return O("owner",Program,"data",O("parsed",O("type","mint","info",info)));}if(key==PoolKey)return Blob(PumpPool.Program,PoolBytes());
   if(key==Lp)return O("owner",SolanaSafety.Token22,"data",O("parsed",O("type","mint","info",O("supply",LpLeft.ToString("0")))));if(key==Creator)return CreatorExists?O("owner",CreatorProgram,"data",new object[]{"","base64"}):null;return null;
  }
  public object SolNode(string method,object[] p){
   if(method=="getGenesisHash")return Chains.Find(Chains.Solana).Proof;var at=O("slot",380000000);if(method=="getMultipleAccounts")return O("context",at,"value",((object[])p[0]).Select(k=>Account((string)k)).ToArray());
   if(method=="getProgramAccounts"){if((string)p[0]!=Program)return new Exception("programa errado");if(Held.Count==0)Fill();return O("context",at,"value",Held.Select(x=>O("pubkey","c","account",Blob(Program,Chains.Base58(x.Key).Concat(BitConverter.GetBytes((ulong)x.Value)).ToArray()))).ToArray());}
   if(method=="getSignaturesForAddress")return Slots.Select((s,i)=>O("signature","s"+i,"slot",s,"err",null,"blockTime",1800000000-i)).ToArray();return new Exception("method not found");
  }

  // ---- Ethereum
  public string Coin=NetWorld.Evm(1),Pair=NetWorld.Evm(2),Maker=NetWorld.Evm(4),Weth=Chains.Find(Chains.Ethereum).Wrapped,Kind="V2",Owner=EvmLedger.Zero,Hook=EvmLedger.Zero,Implementation=EvmLedger.Zero;public string Code="0x6080604052";public double? Paused=null;public const double Whole=1e24;public double Fee=3000,Tick=100,Active=1e20,LpAll=1e20,LpBurned=1e20,HeadAge=5;public bool FactoryKnows=true;
  public sealed class Nft {public long Id;public string Owner;public double Units;public int Low=-1000,High=1000;}public List<Nft> Nfts=new List<Nft>{new Nft{Id=7,Owner=EvmLedger.Dead,Units=1e20}};public Dictionary<string,string> Codes=new Dictionary<string,string>();public Dictionary<string,double> Locked=new Dictionary<string,double>(),Lies=new Dictionary<string,double>();
  public sealed class Move {public string From,To,Tx;public double Units;public long Back;}public List<Move> Moves=new List<Move>();public const long Head=26000000;
  public Dictionary<string,object> EvmSays;public Dictionary<string,object> Trial; // Trial = Honeypot.is. Null = no answer
  public AssetKey EvmKey{get{return new AssetKey(Coin,Pair,"uniswap",Chains.Ethereum);}}string Market{get{return Kind=="V4"?EthereumSafety.PoolsV4:Pair;}}
  public SafeWorld As(string kind){Kind=kind;if(kind=="V4")Pair="0x"+new string('5',64);Start();return this;}
  public void Start(){
   Moves.Clear();Moves.Add(new Move{From=EvmLedger.Zero,To=Maker,Units=Whole,Back=5000,Tx=Tx(0)});Moves.Add(new Move{From=Maker,To=Market,Units=Whole,Back=4990,Tx=Tx(1)});for(int i=0;i<30;i++)Moves.Add(new Move{From=Market,To=NetWorld.Evm(50+i),Units=Whole*.02*Math.Pow(.93,i),Back=i<20?i*4:3000,Tx=Tx(10+i)});
   EvmSays=O("is_in_dex","1","is_open_source","1","is_proxy","0","buy_tax","0.01","sell_tax","0.02","is_honeypot","0","cannot_sell_all","0","is_mintable","0","is_blacklisted","0","owner_change_balance","0","can_take_back_ownership","0","cannot_buy","0","is_whitelisted","0","is_anti_whale","0","anti_whale_modifiable","0","trading_cooldown","0","honeypot_with_same_creator","0","hidden_owner","0","selfdestruct","0","transfer_pausable","0","slippage_modifiable","0","personal_slippage_modifiable","0","creator_address",Maker,"creator_percent","0.000000","dex",new object[]{O("name","Uniswap","pair",Pair)},"holders",new object[0]);
   Trial=O("simulationSuccess",true,"token",O("address",Coin),"pairAddress",Pair,"pair",O("chainId","1"),"honeypotResult",O("isHoneypot",false),"simulationResult",O("buyTax",1,"sellTax",2));
  }
  public static string Tx(int n){return "0x"+n.ToString("x64");}
  static string Num(double v){bool minus=v<0;if(minus)v=-v-1;var b=new StringBuilder();while(v>=1){int x=(int)(v%16);b.Insert(0,"0123456789abcdef"[minus?15-x:x]);v=Math.Floor(v/16);}return b.ToString().PadLeft(64,minus?'f':'0');}
  static string Ad(string a){return ChainWord.Pad(a);}
  public double Balance(string who){return Moves.Sum(m=>(m.To==who?m.Units:0)-(m.From==who?m.Units:0));}
  static object Log(string address,long back,int index,string tx,string data,params string[] topics){return O("address",address,"blockNumber","0x"+(Head-back).ToString("x"),"logIndex","0x"+index.ToString("x"),"transactionHash",tx,"blockHash","0x"+new string('1',64),"data","0x"+data,"topics",topics);}
  public object EvmNode(string method,object[] p){
   if(method=="eth_chainId")return "0x1";if(method=="eth_getBlockByNumber")return O("number","0x"+Head.ToString("x"),"timestamp","0x"+((long)(DateTime.UtcNow.AddSeconds(-HeadAge)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds).ToString("x"),"hash","0x"+new string('1',64),"parentHash","0x"+new string('2',64));
   if(method=="eth_getCode"){string who=(string)p[0],c;return who==Coin?Code:Codes.TryGetValue(who,out c)?c:"0x";}if(method=="eth_getStorageAt")return "0x"+Ad(Implementation);
   if(method=="eth_getLogs"){
    var f=(Dictionary<string,object>)p[0];string at=(string)f["address"];var t=(object[])f["topics"];long from=Convert.ToInt64(((string)f["fromBlock"]).Substring(2),16),to=Convert.ToInt64(((string)f["toBlock"]).Substring(2),16);int n=0;
    if(at==Coin)return Moves.Where(m=>Head-m.Back>=from&&Head-m.Back<=to).Select(m=>Log(Coin,m.Back,n++,m.Tx,Num(m.Units),EvmLedger.Transfer,"0x"+Ad(m.From),"0x"+Ad(m.To))).ToArray();
    if(at==EthereumSafety.PoolsV4)return Nfts.Select(x=>Log(at,4990,n++,Tx(1),Num(x.Low)+Num(x.High)+Num(x.Units)+Num(x.Id),EthereumSafety.ChangeV4,Pair,"0x"+Ad(EthereumSafety.ManagerV4))).ToArray();
    if(at==Pair)return Nfts.Select(x=>Log(at,4990,n++,Tx(1),Ad(EthereumSafety.ManagerV3)+Num(x.Units)+Num(1)+Num(1),EthereumSafety.MintV3,"0x"+Ad(EthereumSafety.ManagerV3),"0x"+Num(x.Low),"0x"+Num(x.High))).ToArray();
    if(at==EthereumSafety.ManagerV3)return Nfts.Select(x=>Log(at,4990,n++,Tx(1),Num(x.Units)+Num(1)+Num(1),EthereumSafety.MoreV3,"0x"+Num(x.Id))).ToArray();return new object[0];
   }
   if(method!="eth_call")return new Exception("method not found");var call=(Dictionary<string,object>)p[0];string target=(string)call["to"],data=(string)call["data"],s=data.Substring(0,10);var none=new Exception("execution reverted");Func<string> last=()=>"0x"+data.Substring(data.Length-40);
   if(target==Coin){object set;if(Reads.TryGetValue(s,out set))return set is double?"0x"+Num((double)set):set;if(s=="0x18160ddd")return "0x"+Num(Whole);if(s=="0x8da5cb5b")return Owner==null?(object)none:"0x"+Ad(Owner);if(s=="0x5c975abb")return Paused.HasValue?"0x"+Num(Paused.Value):(object)none;if(s=="0x70a08231"){double lie;return "0x"+Num(Lies.TryGetValue(last(),out lie)?lie:Math.Max(0,Balance(last())));}}
   if(target==Pair){if(s=="0x0dfe1681")return "0x"+Ad(Coin);if(s=="0xd21220a7")return "0x"+Ad(Weth);if(s=="0x18160ddd"&&Kind=="V2")return "0x"+Num(LpAll);if(s=="0x70a08231"){double l;return "0x"+Num(last()==EvmLedger.Dead?LpBurned:Locked.TryGetValue(last(),out l)?l:0);}if(Kind=="V3"){if(s=="0xddca3f43")return "0x"+Num(Fee);if(s=="0x3850c7bd")return "0x"+Num(1e28)+Num(Tick)+Num(0)+Num(0)+Num(0)+Num(0)+Num(1);if(s=="0x1a686502")return "0x"+Num(Active);}return none;}
   if(target==EthereumSafety.FactoryV2||target==EthereumSafety.FactoryV3)return "0x"+Ad(FactoryKnows&&(target==EthereumSafety.FactoryV2)==(Kind=="V2")?Pair:EvmLedger.Zero);
   if(target==EthereumSafety.ViewV4)return s=="0xfa6793d5"?"0x"+Num(Active):"0x"+Num(1e28)+Num(Tick)+Num(0)+Num(Fee);
   if(target==EthereumSafety.ManagerV4&&s=="0x86b6be7d")return "0x"+Ad(EvmLedger.Zero)+Ad(Coin)+Num(Fee)+Num(60)+Ad(Hook);
   var nft=Nfts.FirstOrDefault(x=>data.EndsWith(Num(x.Id),StringComparison.Ordinal));if(nft==null)return none;if(s=="0x6352211e")return "0x"+Ad(nft.Owner);if(s=="0x1efeed33")return "0x"+Num(nft.Units);
   if(s=="0x7ba03aad")return "0x"+Ad(EvmLedger.Zero)+Ad(Coin)+Num(Fee)+Num(60)+Ad(Hook)+Pair.Substring(2,50)+Num(nft.High).Substring(58)+Num(nft.Low).Substring(58)+"00";if(s=="0x99fbab88")return "0x"+Num(0)+Num(0)+Ad(Coin)+Ad(Weth)+Num(Fee)+Num(nft.Low)+Num(nft.High)+Num(nft.Units)+Num(0)+Num(0)+Num(0)+Num(0);return none;
  }
  // ---- The answers, as the sources send them
  public string Reply(WebAsk a){
   var u=new Uri(a.Url);if(u.Host!=SafetySources.GoPlus&&u.Host!=SafetySources.Honeypot&&(a.Body==null||StudiesP2.Networks.All(c=>c!=a.Chain)))return null;if(Asked++==FailAt||u.Host==Down)return null;
   if(u.Host==SafetySources.GoPlus){bool sol=a.Chain==Chains.Solana;var says=sol?SolSays:EvmSays;object v=says==null?O():O(sol?Mint:Coin,says);return NetWorld.Json(O("code",1,"result",Change==null?v:Change("goplus","",v)));}if(u.Host==SafetySources.Honeypot)return Trial==null?null:NetWorld.Json(Trial);
   var asks=SpareWeb.Json(a.Body) as object[];if(asks==null)return null;return NetWorld.Json(asks.Select(q=>{var d=(Dictionary<string,object>)q;string m=(string)d["method"];var args=(object[])d["params"];object r=(Extra==null?null:Extra(m,args))??(m=="eth_getCode"&&Code2!=null&&u.Host=="eth2.exemplo.org"?Code2:null)??(a.Chain==Chains.Solana?SolNode(m,args):EvmNode(m,args));if(Change!=null){var call=args.Length>0?args[0] as Dictionary<string,object>:null;r=Change(m,call!=null&&call.ContainsKey("data")?(string)call["data"]:"",r);}var e=r as Exception;return e!=null?O("jsonrpc","2.0","id",d["id"],"error",O("code",3,"message",e.Message)):O("jsonrpc","2.0","id",d["id"],"result",r);}).ToArray());
  }
  // Two nodes of Ethereum. The second one answers in another address, and Code2 is what it says of the contract.
  public static NetNode[] Pair2(string chain){return Nodes(chain).Concat(new[]{new NetNode("Nó de teste F","https://eth2.exemplo.org",20,300,60)}).ToArray();}
  public string Code2;
  public static NetNode[] Nodes(string chain){return new[]{chain==Chains.Solana?new NetNode("Nó de teste S","https://sol.exemplo.org",5,1,60):new NetNode("Nó de teste E","https://eth.exemplo.org",20,300,60)};}
  public NetQuote QuoteOf(AssetKey k){return new NetQuote{Key=k,Symbol="TESTE",Origin="teste",Price=.001,Liquidity=20000,Sells5=3,QuoteToken=k.Chain==Chains.Solana?Quote:Weth,Received=DateTime.UtcNow};}
  public SafetyVerdict Run(AssetKey k,StudyPriority p=StudyPriority.Normal,NetQuote q=null,Func<string,NetNode[]> nodes=null){SpareWeb.Now=Web;Asked=0;return new SafetyDesk(c=>Path.Combine(MainForm.SafeDisk,c),nodes??Nodes).Audit(k,q??QuoteOf(k),p);}
 }

 public partial class MainForm {
  internal static string SafeDisk;
  static partial void SafeTests(Dictionary<string,Action> to,FakeNet net){
   Action<string,Action> add=(name,run)=>to["p2 seguranca "+name]=()=>{P2Clean();SafeDisk=NewFolder();try{run();}finally{P2Clean();Studies.Use(null);Directory.Delete(SafeDisk,true);}};
   add("solana",SafeSolana);add("solana donos",SafeSolanaHolders);add("ethereum",SafeEthereum);add("ethereum liquidez",SafeEthereumPools);add("ethereum donos",SafeEthereumHolders);add("falta de dado",SafeMissing);add("posicao",SafeHolding);add("igual a bnb",SafeSameAsBnb);add("fontes que mentem",SafeHostile);add("memoria e arquivo",SafeMemory);add("janela",SafeWindow);add("limites e historico",SafeLimits);add("mudou depois",SafeMoved);add("natureza e filtros",SafeFilters);add("indicadores solana",SafeProbeSolana);add("indicadores ethereum",SafeProbeEthereum);add("indicadores ordem e pausa",SafeProbeRules);
  }
  static partial void SafeWeb(List<Func<WebAsk,string>> to){var w=new SafeWorld().As("V2");to.Add(w.Reply);}
  static SafetyMark MarkOf(SafetyVerdict v,string k){return v.Checks.Single(c=>c.Key==k).State;}
  static string Told(SafetyVerdict v){return v.State+": "+string.Join("; ",v.Reasons);}
  // One change, and the check that must notice it. A doubt never approves, and a failure always refuses.
  static void Broken(bool sol,string kind,string what,Action<SafeWorld> change,string check,SafetyMark mark,bool critical=false){
   var w=new SafeWorld().As(kind);change(w);var v=w.Run(sol?w.SolKey:w.EvmKey);Check(MarkOf(v,check)==mark&&v.State==(mark==SafetyMark.Failed?SafetyState.Refused:SafetyState.Waiting)&&!v.Allows(v.Asset,DateTime.UtcNow)&&v.Reasons.Length>0,what+": "+Told(v));Check(v.Critical.Length>0==critical,what+": alerta critico "+critical+", veio "+string.Join(", ",v.Critical));
  }
  static void Good(SafetyVerdict v,string what){Check(v.State==SafetyState.Approved&&v.Checks.All(c=>c.State==SafetyMark.Passed&&c.Text!=null&&c.Source!=null)&&v.Allows(v.Asset,DateTime.UtcNow)&&v.Reasons.Length==0&&v.ExpiresAt<=DateTime.UtcNow.AddMinutes(SafetyVerdict.Minutes),what+": "+Told(v));}
  static object Ext(string name,params object[] state){var d=new Dictionary<string,object>();for(int i=0;i<state.Length;i+=2)d[(string)state[i]]=state[i+1];return new Dictionary<string,object>{{"extension",name},{"state",d}};}
  static object FeeState(int older,int newer,string owner){Func<int,object> f=n=>new Dictionary<string,object>{{"transferFeeBasisPoints",n}};return Ext("transferFeeConfig","olderTransferFee",f(older),"newerTransferFee",f(newer),"transferFeeConfigAuthority",owner);}

  static void SafeSolana(){
   var w=new SafeWorld();Good(w.Run(w.SolKey),"token limpo");Check(w.Asked==5,"cinco consultas por auditoria: "+w.Asked);
   Action<string,Action<SafeWorld>,string,SafetyMark,bool> no=(a,b,c,d,e)=>Broken(true,"V2",a,b,c,d,e);var F=SafetyMark.Failed;var U=SafetyMark.Unknown;
   no("pode emitir",x=>x.MintInfo["mintAuthority"]=x.Creator,"emissao",F,false);no("pode congelar",x=>x.MintInfo["freezeAuthority"]=x.Creator,"congelar",F,true);no("sem o campo de emissao",x=>x.MintInfo.Remove("mintAuthority"),"emissao",U,false);no("sem o campo de congelar",x=>x.MintInfo.Remove("freezeAuthority"),"congelar",U,false);
   no("conta que nao e token",x=>x.Program=x.Creator,"funcoes",U,false);no("sem vendas",x=>x.MintInfo["supply"]="0","funcoes",U,false);
   Func<object,Action<SafeWorld>> ext=e=>x=>{x.Program=SolanaSafety.Token22;x.Extensions=new List<object>{e};};
   no("delegado permanente",ext(Ext("permanentDelegate","delegate","x")),"funcoes",F,true);no("programa na transferencia",ext(Ext("transferHook","programId","x","authority",null)),"funcoes",F,true);no("programa futuro",ext(Ext("transferHook","programId",null,"authority","x")),"funcoes",F,false);no("nao transferivel",ext(Ext("nonTransferable")),"funcoes",F,true);no("nasce congelada",ext(Ext("defaultAccountState","accountState","frozen")),"funcoes",F,true);
   no("pausado",ext(Ext("pausableConfig","authority",null,"paused",true)),"funcoes",F,true);no("pausavel",ext(Ext("pausableConfig","authority","x","paused",false)),"funcoes",F,false);no("funcao nova",ext(Ext("funcaoQueNinguemConhece","x",1)),"funcoes",U,false);no("delegado sem o campo",ext(Ext("permanentDelegate")),"funcoes",U,false);
   no("imposto de 6%",ext(FeeState(0,600,null)),"imposto",F,false);no("imposto antigo de 6%",ext(FeeState(600,0,null)),"imposto",F,false);no("imposto de 60%",ext(FeeState(0,6000,null)),"imposto",F,true);no("imposto que pode subir",ext(FeeState(0,100,"x")),"funcoes",F,false);no("imposto ilegivel",ext(Ext("transferFeeConfig")),"imposto",U,false);
   w=new SafeWorld{Program=SolanaSafety.Token22,Extensions=new List<object>{Ext("metadataPointer"),Ext("tokenMetadata"),FeeState(300,200,null),Ext("permanentDelegate","delegate",null)}};var v=w.Run(w.SolKey);Good(v,"Token-2022 com imposto fixo de 3%");Check(v.BuyTaxPct==3&&v.SellTaxPct==3,"vale o maior imposto dos dois");
   w=new SafeWorld{Program=SolanaSafety.Token22,Extensions=new List<object>{Ext("nonTransferable")}};Check(w.Run(w.SolKey).Checks.Single(c=>c.Key=="funcoes").StopsSale,"nao transferivel vale zero");w=new SafeWorld();w.MintInfo["freezeAuthority"]="x";Check(!w.Run(w.SolKey).Checks.Any(c=>c.StopsSale),"poder de congelar ainda deixa vender");
   no("10% da liquidez solta",x=>x.LpLeft=x.LpMinted*.1,"liquidez",F,false);no("mercado vazio",x=>x.LpMinted=100,"liquidez",F,true);no("mais recibos do que os criados",x=>x.LpLeft=x.LpMinted*2,"liquidez",U,false);
   var other=new SafeWorld();var k=new AssetKey(other.Mint,other.PoolKey,"raydium",Chains.Solana);v=other.Run(k);Check(v.State==SafetyState.Refused&&other.Asked==0,"formato sem leitura nem gasta consulta");
   no("mercado de outro token",x=>x.Change=(m,d,r)=>{if(m!="getMultipleAccounts")return r;var list=(object[])((Dictionary<string,object>)r)["value"];if(list.Length==2&&list[1]!=null&&((Dictionary<string,object>)list[1])["data"] is object[]){var y=new SafeWorld{Mint=NetWorld.Sol(77)};((Dictionary<string,object>)list[1])["data"]=new object[]{Convert.ToBase64String(y.PoolBytes()),"base64"};}return r;},"formato",U,false);
   no("nenhuma venda",x=>x.Slots=x.Slots.Take(4).ToList(),"blocos",U,false);no("tudo no mesmo bloco",x=>x.Slots=Enumerable.Repeat(1L,8).Concat(new long[]{2,3,4,5,6,7,8,9}).ToList(),"blocos",F,false);
   w=new SafeWorld();w.Slots=Enumerable.Repeat(1L,7).Concat(new long[]{2,3}).ToList();Good(w.Run(w.SolKey),"sete no mesmo bloco ainda passa");foreach(var n in new int?[]{0,null}){w=new SafeWorld();var q=w.QuoteOf(w.SolKey);q.Sells5=n;v=w.Run(w.SolKey,StudyPriority.Normal,q);Check(v.State==SafetyState.Waiting&&MarkOf(v,"vendas")==U,"sem venda vista, espera");}
   foreach(var field in new[]{"mintable","freezable","balance_mutable_authority","transfer_fee_upgradable","transfer_hook_upgradable"}){string f=field;no("GoPlus: "+f,x=>x.SolSays[f]=new Dictionary<string,object>{{"status","1"}},"segunda",F,false);no("GoPlus sem "+f,x=>x.SolSays.Remove(f),"segunda",U,false);}
   no("GoPlus sem programa",x=>x.SolSays.Remove("transfer_hook"),"segunda",U,false);no("GoPlus: criador malicioso",x=>x.SolSays["creators"]=new object[]{new Dictionary<string,object>{{"malicious_address",1}}},"segunda",F,false);no("GoPlus sem o token",x=>x.SolSays=null,"segunda",U,false);
  }
  static void SafeSolanaHolders(){
   var F=SafetyMark.Failed;var U=SafetyMark.Unknown;Action<string,Action<SafeWorld>,string,SafetyMark> no=(a,b,c,d)=>Broken(true,"V2",a,x=>{x.Fill();b(x);},c,d,false);
   no("dez com 47%",x=>{for(int i=0;i<200;i++)x.Held[NetWorld.Sol(200+i)]=5e8;for(int i=0;i<10;i++)x.Held[NetWorld.Sol(100+i)]=2.9e10+i*4e9;x.Held[x.PoolKey]+=1e12-x.Held.Values.Sum();},"carteiras",F);no("criador com 11%",x=>{x.Held[x.Creator]=1.1e11;x.Held[x.PoolKey]+=1e12-x.Held.Values.Sum();},"criador",F);
   no("oito carteiras iguais",x=>{for(int i=0;i<8;i++)x.Held[NetWorld.Sol(100+i)]=1.4e10+i*1e7;x.Held[x.PoolKey]+=1e12-x.Held.Values.Sum();},"iguais",F);no("poucas carteiras",x=>{x.Held=x.Held.Take(5).ToDictionary(y=>y.Key,y=>y.Value);x.Held[x.PoolKey]+=1e12-x.Held.Values.Sum();},"carteiras",U);
   no("lista incompleta",x=>x.Held.Remove(x.PoolKey),"carteiras",U);no("criador atras de um programa",x=>x.CreatorProgram=NetWorld.Sol(40),"criador",U);no("criador nao informado",x=>x.Creator=SolanaSafety.System,"criador",U);
   var w=new SafeWorld{CreatorExists=false};w.Fill();w.Held.Remove(w.Creator);w.Held[w.PoolKey]+=1e12-w.Held.Values.Sum();var v=w.Run(w.SolKey);Good(v,"criador sem conta nem saldo");Check(v.Checks.Single(c=>c.Key=="criador").Value==0,"fora da lista completa quer dizer zero");
   // What the pool holds and what was destroyed are not wallets. A second account of the same owner is.
   w=new SafeWorld();w.Fill();w.Held[SolanaSafety.Incinerator]=2e11;w.Held[w.PoolKey]=0;w.Held[w.PoolKey]=1e12-w.Held.Values.Sum();Good(w.Run(w.SolKey),"destruido nao e carteira");
   double pct;Check(SafetyMath.TwinGroup(new[]{1,1,1,1,1,1,1,.99},out pct)==8&&Math.Abs(pct-7.99)<1e-9&&SafetyMath.TwinGroup(new[]{1,1,1,1,1,1,1,.97},out pct)==0&&SafetyMath.TwinGroup(Enumerable.Repeat(.05,50),out pct)==0,"grupo de carteiras iguais");
   // Too many holders for one answer: it is not asked again for a while, and the other checks go on.
   w=new SafeWorld();SpareWeb.Now=w.Web;var desk=new SafetyDesk(c=>Path.Combine(SafeDisk,c),SafeWorld.Nodes,()=>DateTime.UtcNow);int lists=0;var big=new BigWeb{Inner=w.Web,Hit=()=>lists++};SpareWeb.Now=big;v=desk.Audit(w.SolKey,w.QuoteOf(w.SolKey),StudyPriority.Normal);Check(v.State==SafetyState.Waiting&&MarkOf(v,"carteiras")==U&&MarkOf(v,"blocos")==SafetyMark.Passed&&lists==1,"lista grande demais: "+Told(v));
   var again=new AssetKey(w.Mint,NetWorld.Sol(2),"pumpswap",Chains.Solana);var clock=DateTime.UtcNow.AddMinutes(2);desk=new SafetyDesk(c=>Path.Combine(SafeDisk,c),SafeWorld.Nodes,()=>clock);desk.Audit(again,w.QuoteOf(again),StudyPriority.Normal);clock=clock.AddMinutes(2);desk.Audit(again,w.QuoteOf(again),StudyPriority.Normal);Check(lists==2,"a lista grande nao e pedida de novo: "+lists);
  }
  sealed class BigWeb:ISpareWeb {public ISpareWeb Inner;public Action Hit;public string Refusal(WebAsk a){return null;}public WebAnswer Ask(WebAsk a){if(a.Body==null||!a.Body.Contains("getProgramAccounts"))return Inner.Ask(a);Hit();var now=DateTime.UtcNow;return new WebAnswer{Issue=AskIssue.Transient,Why="resposta grande demais",AskedAt=now,ReceivedAt=now};}}

  static void SafeEthereum(){
   foreach(var kind in new[]{"V2","V3","V4"}){var w=new SafeWorld().As(kind);var v=w.Run(w.EvmKey);Good(v,"token limpo no "+kind);Check(v.BuyTaxPct==1&&v.SellTaxPct==2&&w.Asked<=11,"imposto lido e "+w.Asked+" consultas");}
   var F=SafetyMark.Failed;var U=SafetyMark.Unknown;Action<string,Action<SafeWorld>,string,SafetyMark,bool> no=(a,b,c,d,e)=>Broken(false,"V2",a,b,c,d,e);
   no("sem contrato",x=>x.Code="0x","contrato",F,true);no("codigo fechado",x=>x.EvmSays["is_open_source"]="0","contrato",F,false);no("pausado",x=>x.Paused=1,"pausa",F,true);no("resposta estranha na pausa",x=>x.Paused=7,"pausa",U,false);no("codigo trocavel na cadeia",x=>x.Implementation=x.Maker,"troca",F,false);no("codigo trocavel na GoPlus",x=>x.EvmSays["is_proxy"]="1","troca",F,false);no("bloco velho",x=>x.HeadAge=500,"contrato",U,false);
   foreach(var field in new[]{"is_mintable","is_blacklisted","owner_change_balance","can_take_back_ownership","hidden_owner","selfdestruct"}){string f=field;no(f,x=>x.EvmSays[f]="1","poderes",F,false);no("sem "+f,x=>x.EvmSays.Remove(f),"poderes",U,false);}
   foreach(var field in new[]{"transfer_pausable","slippage_modifiable","personal_slippage_modifiable"}){string f=field;no(f+" com dono",x=>{x.EvmSays[f]="1";x.Owner=x.Maker;},"poderes",F,false);no(f+" sem saber o dono",x=>{x.EvmSays[f]="1";x.Owner=null;},"poderes",F,false);var w=new SafeWorld().As("V2");w.EvmSays[f]="1";Good(w.Run(w.EvmKey),f+" sem dono nenhum");no("sem "+f,x=>x.EvmSays.Remove(f),"poderes",U,false);}
   no("honeypot",x=>x.EvmSays["is_honeypot"]="1","venda",F,true);no("nao vende tudo",x=>x.EvmSays["cannot_sell_all"]="1","venda",F,true);no("sem dizer se vende",x=>x.EvmSays.Remove("cannot_sell_all"),"venda",U,false);no("imposto de 6%",x=>x.EvmSays["sell_tax"]="0.06","imposto",F,false);no("imposto de 50%",x=>x.EvmSays["sell_tax"]="0.5","imposto",F,true);
   // GoPlus answers zero before it knows the market. That zero proves nothing, and Honeypot.is may have measured it.
   Action<SafeWorld> early=x=>{x.EvmSays["is_in_dex"]="0";x.EvmSays["buy_tax"]="0";x.EvmSays["sell_tax"]="0";};no("zero de quem nao mediu",x=>{early(x);x.Trial=null;},"imposto",U,false);no("outro mercado na lista",x=>{x.EvmSays["dex"]=new object[]{new Dictionary<string,object>{{"pair",x.Maker}}};x.Trial=null;},"imposto",U,false);no("imposto vazio",x=>{x.EvmSays["sell_tax"]="";x.Trial=null;},"imposto",U,false);
   var y=new SafeWorld().As("V2");early(y);var got=y.Run(y.EvmKey);Good(got,"medido pela venda simulada");Check(got.SellTaxPct==2,"imposto da venda simulada");y=new SafeWorld().As("V2");y.Trial=null;Good(y.Run(y.EvmKey),"silencio da segunda fonte nao reprova");
   no("venda simulada falha",x=>x.Trial["honeypotResult"]=new Dictionary<string,object>{{"isHoneypot",true}},"venda",F,true);no("venda simulada cobra 9%",x=>x.Trial["simulationResult"]=new Dictionary<string,object>{{"buyTax",0},{"sellTax",9}},"imposto",F,false);
   y=new SafeWorld().As("V2");early(y);y.Trial["pairAddress"]=y.Maker;Check(y.Run(y.EvmKey).State==SafetyState.Waiting,"simulacao de outro mercado nao serve");y=new SafeWorld().As("V2");y.EvmSays=null;got=y.Run(y.EvmKey);Check(got.State==SafetyState.Waiting&&new[]{"contrato","troca","poderes","venda"}.All(k=>MarkOf(got,k)==U),"GoPlus sem o token: "+Told(got));
  }
  static void SafeEthereumPools(){
   var F=SafetyMark.Failed;var U=SafetyMark.Unknown;Func<string,string,Action<SafeWorld>> locker=(until,code)=>x=>{x.LpBurned=0;string l=NetWorld.Evm(900);x.Locked[l]=x.LpAll;x.Codes[l]=code;x.EvmSays["lp_holders"]=new object[]{new Dictionary<string,object>{{"address",l},{"is_locked",1},{"is_contract",1},{"locked_detail",until==null?new object[0]:new object[]{new Dictionary<string,object>{{"amount","1"},{"end_time",until}}}}}};};string far=DateTime.UtcNow.AddDays(90).ToString("yyyy-MM-ddTHH:mm:ss+00:00",CultureInfo.InvariantCulture),near=DateTime.UtcNow.AddHours(3).ToString("yyyy-MM-ddTHH:mm:ss+00:00",CultureInfo.InvariantCulture);
   Broken(false,"V2","liquidez solta",x=>x.LpBurned=x.LpAll*.94,"liquidez",F);Broken(false,"V2","mercado vazio",x=>x.LpAll=1000,"liquidez",F,true);var w=new SafeWorld().As("V2");locker(far,"0x60")(w);Good(w.Run(w.EvmKey),"trava longa confirmada na cadeia");Broken(false,"V2","trava que acaba logo",locker(near,"0x60"),"liquidez",F);Broken(false,"V2","trava sem prazo",locker(null,"0x60"),"liquidez",F);
   Broken(false,"V2","trava que a cadeia desmente",x=>{locker(far,"0x60")(x);x.Locked.Clear();},"liquidez",F);Broken(false,"V2","mercado que a Uniswap nao conhece",x=>x.FactoryKnows=false,"formato",U);Broken(false,"V2","mercado de outros tokens",x=>x.Change=(m,d,r)=>d=="0x0dfe1681"?"0x"+ChainWord.Pad(x.Maker):r,"formato",U);
   foreach(var kind in new[]{"V3","V4"}){string k=kind;string one=NetWorld.Evm(901);Action<string,Action<SafeWorld>,SafetyMark> no=(a,b,c)=>Broken(false,k,k+" "+a,b,"liquidez",c);
    no("posicao de uma carteira",x=>x.Nfts[0].Owner=one,F);no("carteira com delegacao",x=>{x.Nfts[0].Owner=one;x.Codes[one]="0xef0100"+new string('1',40);},F);no("posicao de um contrato qualquer",x=>{x.Nfts[0].Owner=one;x.Codes[one]="0x60";},U);no("posicao fora do preco",x=>x.Nfts[0].Low=200,U);no("sem liquidez no preco",x=>x.Active=0,U);no("posicao de outro mercado",x=>x.Change=(m,d,r)=>d.StartsWith("0x99fbab88")||d.StartsWith("0x7ba03aad")?((string)r).Replace(k=="V3"?ChainWord.Pad(x.Weth):x.Pair.Substring(2,50),k=="V3"?ChainWord.Pad(x.Maker):new string('6',50)):r,U);
    no("metade solta",x=>{x.Nfts[0].Units=5e19;x.Nfts.Add(new SafeWorld.Nft{Id=8,Owner=one,Units=5e19});},F);no("parte de dono desconhecido",x=>x.Active=1.2e20,U);no("eventos que nao vieram",x=>x.Change=(m,d,r)=>m=="eth_getLogs"?new Exception("block range too large"):r,U);
    Broken(false,k,k+" com taxa de 6%",x=>x.Fee=60000,"taxa",F);w=new SafeWorld().As(k);locker(far,"0x60")(w);w.Nfts[0].Owner=NetWorld.Evm(900);Good(w.Run(w.EvmKey),k+" em contrato de trava");w=new SafeWorld().As(k);w.Tick=-500;w.Nfts[0].Low=-600;w.Nfts[0].High=-400;Good(w.Run(w.EvmKey),k+" com limites negativos");
    // Without the events, the number that GoPlus gives is checked in the chain, and never believed.
    w=new SafeWorld().As(k);var inner=w;w.Change=(m,d,r)=>m=="eth_getLogs"&&!NetWorld.Json(r).Contains(inner.Coin)?new object[0]:r;w.EvmSays["lp_holders"]=new object[]{new Dictionary<string,object>{{"address",one},{"NFT_list",new object[]{new Dictionary<string,object>{{"NFT_id","7"}}}}}};Good(w.Run(w.EvmKey),k+" com o numero vindo da GoPlus");
   }
   Broken(false,"V4","V4 com programa proprio",x=>x.Hook=x.Maker,"formato",U);w=new SafeWorld().As("V4");var free=w.QuoteOf(w.EvmKey);free.QuoteToken=EvmLedger.Zero;Good(w.Run(w.EvmKey,StudyPriority.Normal,free),"V4 pago em ETH");Broken(false,"V4","V4 de outro token",x=>x.Change=(m,d,r)=>d.StartsWith("0x86b6be7d")?((string)r).Replace(ChainWord.Pad(x.Coin),ChainWord.Pad(x.Maker)):r,"formato",U);
  }
  static void SafeEthereumHolders(){
   var F=SafetyMark.Failed;var U=SafetyMark.Unknown;Action<string,Action<SafeWorld>,string,SafetyMark> no=(a,b,c,d)=>Broken(false,"V2",a,b,c,d);Action<SafeWorld,string,string,double> move=(x,from,to,part)=>x.Moves.Add(new SafeWorld.Move{From=from,To=to,Units=SafeWorld.Whole*part,Back=2000,Tx=SafeWorld.Tx(500+x.Moves.Count)});
   no("uma carteira com 40%",x=>move(x,x.Pair,NetWorld.Evm(700),.4),"carteiras",F);no("criador com 11%",x=>{move(x,x.Pair,x.Maker,.11);x.EvmSays["creator_percent"]="0.11";},"criador",F);no("GoPlus atrasada no criador",x=>x.EvmSays["creator_percent"]="1.0","criador",U);no("GoPlus sem criador",x=>x.EvmSays.Remove("creator_address"),"criador",U);
   no("quem recebeu a emissao com 11%",x=>{move(x,x.Pair,x.Maker,.11);x.EvmSays["creator_address"]=NetWorld.Evm(701);},"criador",F);no("GoPlus com outras carteiras",x=>x.EvmSays["holders"]=new object[]{new Dictionary<string,object>{{"address",NetWorld.Evm(702)},{"percent","0.3"}}},"carteiras",U);
   no("oito iguais",x=>{for(int i=0;i<8;i++)move(x,x.Pair,NetWorld.Evm(710+i),.013);},"iguais",F);no("token antigo",x=>x.Moves[0].Back=20000,"carteiras",U);no("contrato que mente no saldo",x=>x.Lies[NetWorld.Evm(50)]=SafeWorld.Whole*.2,"carteiras",U);no("poucas carteiras",x=>x.Moves=x.Moves.Take(8).ToList(),"carteiras",U);
   no("poucas compras",x=>{foreach(var m in x.Moves)m.Back=Math.Max(m.Back,2000);},"transferencias",U);no("dez no mesmo bloco",x=>{foreach(var m in x.Moves.Where(m=>m.Back<100))m.Back=9;},"transferencias",F);no("criador ligado aos compradores",x=>{for(int i=0;i<6;i++)x.Moves.Add(new SafeWorld.Move{From=x.Maker,To=NetWorld.Evm(50+i),Units=0.0+1,Back=10,Tx=SafeWorld.Tx(800+i)});},"transferencias",F);
   Check(EvmLedger.Read(new[]{new ChainLog{Topics=new[]{EvmLedger.Transfer},Data="0x"}})==null,"evento de outro formato");
  }
  // Whatever does not arrive, the answer is never an approval. One request at a time, in each network and format.
  static void SafeMissing(){
   foreach(var kind in new[]{"S","V2","V3","V4"}){bool sol=kind=="S";Func<SafeWorld> make=()=>new SafeWorld().As(sol?"V2":kind);var w=make();var k=sol?w.SolKey:w.EvmKey;w.Run(k);int all=w.Asked-(kind=="V2"||kind=="V3"?1:0);Check(all>=5,"consultas de "+kind+": "+all); // the last one is Honeypot.is, which may be silent
    for(int i=0;i<all;i++){w=make();w.FailAt=i;var v=w.Run(k);Check(v.State==SafetyState.Waiting&&v.Critical.Length==0,kind+" sem a consulta "+i+": "+Told(v));}
    foreach(var bad in new object[]{null,"","0x",new object[0],new Dictionary<string,object>(),12}){w=make();object b=bad;w.Change=(m,d,r)=>m=="eth_chainId"||m=="getGenesisHash"?r:b;var v=w.Run(k);Check(v.State!=SafetyState.Approved&&v.Critical.Length==0,kind+" com respostas vazias: "+Told(v));}
    w=make();SpareWeb.Now=w.Web;w.Web.Off="estudo desligado";var off=new SafetyDesk(c=>Path.Combine(SafeDisk,c),SafeWorld.Nodes).Audit(k,w.QuoteOf(k),StudyPriority.Normal);Check(off.State==SafetyState.Waiting&&off.Reasons.Any(x=>x.Contains("desligado")),"desligado diz o motivo");}
   var z=new SafeWorld().As("V2");Check(z.Run(new AssetKey(z.Coin,z.Pair,"pancakeswap",Chains.Bsc)).State==SafetyState.Waiting&&z.Asked==0,"a BNB Chain nao passa por aqui");Check(z.Run(z.EvmKey,StudyPriority.Normal,z.QuoteOf(z.SolKey)).State==SafetyState.Waiting,"cotacao de outro mercado");SpareWeb.Now=z.Web;Check(new SafetyDesk(c=>SafeDisk,SafeWorld.Nodes).Audit(z.EvmKey,null,StudyPriority.Normal).State==SafetyState.Waiting,"sem cotacao");
  }
  // What is already bought: fewer questions, no approval, and an alert only from what was read.
  static void SafeHolding(){
   var p=StudyPriority.Position;var w=new SafeWorld();var v=w.Run(w.SolKey,p);Check(v.State==SafetyState.Waiting&&v.Critical.Length==0&&w.Asked==2&&w.Web.Asked.All(a=>a.Study==StudiesP2.Positions),"posicao na Solana: "+w.Asked+" consultas");w=new SafeWorld().As("V3");v=w.Run(w.EvmKey,p);Check(v.State==SafetyState.Waiting&&v.Critical.Length==0&&v.SellTaxPct==2&&w.Asked<=5,"posicao na Ethereum: "+w.Asked+" consultas");
   w=new SafeWorld().As("V2");w.EvmSays["is_honeypot"]="1";v=w.Run(w.EvmKey,p);Check(v.Critical.Length==1&&!v.Checks.Any(c=>c.StopsSale),"apontado como honeypot, mas ha vendas: sai pelo preco");var q=w.QuoteOf(w.EvmKey);q.Sells5=0;v=w.Run(w.EvmKey,p,q);Check(v.Checks.Single(c=>c.StopsSale).Key=="venda","honeypot sem nenhuma venda vale zero");
   w=new SafeWorld().As("V2");w.Paused=1;v=w.Run(w.EvmKey,p);Check(v.Checks.Single(c=>c.StopsSale).Key=="pausa","pausado vale zero");w=new SafeWorld().As("V2");w.FactoryKnows=false;w.EvmSays["is_honeypot"]="1";Check(w.Run(w.EvmKey,p).Critical.Length==1,"o alerta de venda nao depende da leitura do mercado");
   // No contract at the address: the position only loses everything when a second node says the same.
   foreach(var said in new[]{null,"0x6000","0x"}){w=new SafeWorld{Code="0x",Code2=said}.As("V2");v=w.Run(w.EvmKey,p,null,said==null?(Func<string,NetNode[]>)null:SafeWorld.Pair2);bool gone=v.Checks.Any(c=>c.StopsSale&&c.State==SafetyMark.Failed);Check(gone==(said=="0x")&&(gone||v.Critical.Length==0),"sem contrato, segundo no "+(said??"ausente")+": "+Told(v));}
   for(int i=0;i<5;i++)foreach(bool sol in new[]{true,false}){w=new SafeWorld().As("V2");w.FailAt=i;v=w.Run(sol?w.SolKey:w.EvmKey,p);Check(v.Critical.Length==0,"fonte fora nunca vira alerta");}
  }
  // The transfers go through the same function of BNB Chain, and the limits are the ones of its profiles.
  static void SafeSameAsBnb(){
   var r=new Random(7);for(int n=0;n<300;n++){
    var buys=Enumerable.Range(0,r.Next(0,40)).Select(i=>new EvmLedger.Row{From="p",To="w"+r.Next(1+r.Next(30)),Tx="t"+r.Next(1+r.Next(25)),Block=r.Next(1+r.Next(12)),Units=1}).ToArray();var gifts=Enumerable.Range(0,r.Next(0,6)).Select(i=>new EvmLedger.Row{From="c",To="w"+r.Next(30),Tx="g"+i,Block=1,Units=1}).ToArray();var t=MainForm_Counted(buys,gifts);
    int to=buys.Select(x=>x.To).Distinct().Count(),peak=buys.GroupBy(x=>x.Block).Select(g=>g.Select(x=>x.To).Distinct().Count()).DefaultIfEmpty(0).Max(),multi=buys.GroupBy(x=>x.Tx).Count(g=>g.Select(x=>x.To).Distinct().Count()>1);double again=to==0?0:100.0*buys.GroupBy(x=>x.To).Count(g=>g.Count()>1)/to,link=to==0?0:100.0*gifts.Select(x=>x.To).Distinct().Count(x=>buys.Any(b=>b.To==x))/to;
    bool small=buys.Length<SafetyRules.MinTransfers||to<SafetyRules.MinRecipients,bad=link>=SafetyRules.OverlapPct||peak>=SafetyRules.BlockWallets&&100.0*peak/to>=SafetyRules.BlockSharePct||multi>=SafetyRules.MultiTx&&again>=SafetyRules.RepeatPct;Check((EvidenceResearch.ChainGate(t)==null)==(!small&&!bad),"padrao de compras igual ao da BNB, caso "+n);}
   Func<Token> good=()=>{var t=new Token{Address=CA};t.Honey=0;t.CannotSell=0;t.Mint=0;t.Blacklist=0;t.BuyTax=1;t.SellTax=1;return t;};Check(!good().Blocked,"token de referencia");foreach(var tax in new double[]{49.9,50}){var t=good();t.SellTax=tax;t.SecuritySeen=DateTime.UtcNow;Check(t.Blocked==(tax>=SafetyRules.TrapTaxPct),"imposto critico igual ao da BNB");}
   foreach(var c in StudiesP2.Networks)Check(SafetyRules.Of(c).StartsWith(SafetyRules.Version+"-")&&SafetyRules.Of(c)!=SafetyRules.Of(StudiesP2.Networks.First(x=>x!=c)),"regras de cada rede entram na coorte");Check(NetRules.For(Chains.Solana).MaxTaxPct>=SafetyRules.MaxTaxPct,"o ciclo nao aceita imposto que a auditoria recusa");
  }
  static Token MainForm_Counted(EvmLedger.Row[] buys,EvmLedger.Row[] gifts){return EthereumSafety.Counted(buys,gifts);}
  // Pieces of every answer are taken away or changed at random. It never throws, and what was not proved is not approved.
  static void SafeHostile(){
   var r=new Random(3);int approved=0;for(int n=0;n<240;n++){
    var w=new SafeWorld().As(n%4==1?"V3":n%4==2?"V4":"V2");bool sol=n%4==0;int hits=0;w.Change=(m,d,x)=>{if(m=="eth_chainId"||m=="getGenesisHash")return x;return Bitten(x,r,ref hits);};var v=w.Run(sol?w.SolKey:w.EvmKey);Check(v!=null&&v.Checks.Length>1&&v.Reasons.All(y=>!y.Contains("falha interna")),"resposta estragada "+n+": "+Told(v));if(v.State==SafetyState.Approved)approved++;Check(v.State!=SafetyState.Approved||v.Checks.All(c=>c.State==SafetyMark.Passed),"so aprova com tudo provado");}
   Console.WriteLine("  aprovados com respostas estragadas em partes que nao importam: "+approved+" de 240");var web=new HostileWeb(5);SpareWeb.Now=web;Studies.Use(new Dictionary<string,bool>{{StudiesP2.Solana,true},{StudiesP2.Ethereum,true}});var clock=DateTime.UtcNow;var desk=new SafetyDesk(c=>Path.Combine(SafeDisk,c),null,()=>clock);var s=new SafeWorld().As("V2");
   for(int i=0;i<400;i++){clock=clock.AddMinutes(11);var k=i%2==0?s.SolKey:s.EvmKey;var v=desk.Audit(k,s.QuoteOf(k),i%5==0?StudyPriority.Position:StudyPriority.Normal);Check(v!=null&&(v.State!=SafetyState.Approved||v.Checks.All(c=>c.State==SafetyMark.Passed)),"fontes que caem");}Check(StudiesP2.Networks.All(c=>desk.Totals(c).Errors==0),"nenhuma falha interna: "+string.Join(", ",StudiesP2.Networks.Select(c=>desk.Totals(c).LastError)));Check(web.Requests>=40,"as fontes foram mesmo consultadas: "+web.Requests); // the access rests after failures, so there are fewer questions than audits
  }
  static object Bitten(object x,Random r,ref int hits){
   var d=x as Dictionary<string,object>;if(d!=null){var to=new Dictionary<string,object>();foreach(var e in d){int k=r.Next(60);if(k==0){hits++;continue;}to[e.Key]=k==1?null:k==2?(object)"x":Bitten(e.Value,r,ref hits);}return to;}var a=x as Array;if(a!=null&&a.Length<=60){var to=new List<object>();foreach(var e in a)if(r.Next(80)==0)hits++;else to.Add(Bitten(e,r,ref hits));return to.ToArray();}
   var s=x as string;if(s!=null&&s.Length>10&&r.Next(40)==0){hits++;return s.Substring(0,r.Next(s.Length));}return x;
  }
  static void SafeMemory(){
   var w=new SafeWorld();SpareWeb.Now=w.Web;var now=DateTime.UtcNow;var desk=new SafetyDesk(c=>Path.Combine(SafeDisk,c),SafeWorld.Nodes,()=>now);var k=w.SolKey;Check(desk.Last(k)==null,"nunca auditado");var a=desk.Audit(k,w.QuoteOf(k),StudyPriority.Normal);int n=w.Asked;Check(ReferenceEquals(desk.Last(k),a)&&ReferenceEquals(desk.Audit(k,w.QuoteOf(k),StudyPriority.Normal),a)&&w.Asked==n,"segundos depois, a mesma resposta com a sua hora");
   now=now.AddSeconds(SafetyDesk.FreshSeconds+1);var b=desk.Audit(k,w.QuoteOf(k),StudyPriority.Normal);Check(!ReferenceEquals(a,b)&&w.Asked>n,"na hora da compra, le de novo");Check(!a.Allows(k,a.KnownAt.AddMinutes(5))&&a.ExpiresAt==a.KnownAt.AddMinutes(5),"aprovacao vence em cinco minutos");
   w.MintInfo["mintAuthority"]="x";now=now.AddMinutes(1);var c1=desk.Audit(k,w.QuoteOf(k),StudyPriority.Normal);n=w.Asked;now=now.AddMinutes(9);Check(c1.State==SafetyState.Refused&&ReferenceEquals(desk.Audit(k,w.QuoteOf(k),StudyPriority.Normal),c1)&&w.Asked==n,"recusa vale dez minutos");desk.Audit(k,w.QuoteOf(k),StudyPriority.Position);Check(w.Asked>n,"a posicao nao usa a memoria da compra");
   var t=desk.Totals(Chains.Solana);Check(t.Approved==2&&t.Refused==1&&t.Repeated==2&&t.Refusals["Poder de criar unidades"]==1&&desk.Totals(Chains.Ethereum).Approved==0,"contagem de cada rede");
   string file=Directory.GetFiles(Path.Combine(SafeDisk,Chains.Solana)).Single();var lines=File.ReadAllLines(file);Check(lines.Length==5&&lines[0].TrimStart('\uFEFF')==SafetyDesk.Header&&lines[1].Contains(",aprovado,")&&lines[3].Contains("recusado")&&lines[4].Contains("posicao")&&lines.Skip(1).All(l=>l.Contains(k.Address)),"um registro por auditoria");
   desk.Pause(Chains.Solana,"o agente precisa da rede");now=now.AddMinutes(20);n=w.Asked;var held=desk.Audit(k,w.QuoteOf(k),StudyPriority.Normal);Check(held.State==SafetyState.Waiting&&held.Reasons.Any(x=>x.Contains("o agente precisa"))&&w.Asked==n,"pausa de compras");desk.Audit(k,w.QuoteOf(k),StudyPriority.Position);Check(w.Asked>n,"pausa nao cala a posicao");
   desk=new SafetyDesk(c=>file,SafeWorld.Nodes);Check(desk.Audit(k,w.QuoteOf(k),StudyPriority.Normal).State==SafetyState.Refused&&desk.Fault!=null,"sem disco, a auditoria continua");
  }
  static void SafeWindow(){
   var w=new SafeWorld().As("V2");string dir=NewFolder();using(var f=OpenRound(dir,false,new HostileWeb())){
    Check(ReferenceEquals(NetDesks.Safety,f.safety)&&f.safety!=null,"a mesa se registra");SpareWeb.Now=w.Web;foreach(var c in StudiesP2.Networks)f.safety.Pause(c,null);Check(!f.ChainReports().Any(r=>r.Front=="P2-C"),"sem uso, sem relatorio");
    f.safety.Audit(w.SolKey,w.QuoteOf(w.SolKey),StudyPriority.Normal);w.EvmSays["is_honeypot"]="1";f.safety.Audit(w.EvmKey,w.QuoteOf(w.EvmKey),StudyPriority.Normal);var pages=new List<StudyPage>();f.SafePage(pages);pages[0].Render();var cells=f.safeGrid.Rows.Cast<System.Windows.Forms.DataGridViewRow>().Single();Check(Convert.ToString(cells.Cells[3].Value)=="Aprovado","tela da Solana");
    f.safePick.SelectedIndex=1;f.RenderSafety();cells=f.safeGrid.Rows.Cast<System.Windows.Forms.DataGridViewRow>().Single();Check(Convert.ToString(cells.Cells[3].Value)=="Recusado"&&Convert.ToString(cells.Cells[6].Value).Contains("honeypot"),"tela da Ethereum");f.safeGrid.Mark(cells.Tag);f.RenderSafeChecks();Check(f.safeChecks.Rows.Count==16&&Convert.ToString(f.safeChecks.Rows[0].Cells[2].Value)=="Comprovada","cada verificacao na tela: "+f.safeChecks.Rows.Count);
    Check(f.ChainReports().Single(r=>r.Front=="P2-C").Text.Contains("Não é")||f.ChainReports().Single(r=>r.Front=="P2-C").Text.Contains("não é garantia"),"relatorio");string stage=NewFolder();f.SafeExport(stage);var files=Directory.GetFiles(stage,"*",SearchOption.AllDirectories);Check(files.Length==4&&File.ReadAllLines(files.Single(x=>x.EndsWith("filtros.csv"))).Count(l=>l.Contains(",venda,1,0,1,0,"))==1&&files.All(x=>File.ReadAllText(x).IndexOf(dir,StringComparison.OrdinalIgnoreCase)<0),"exportacao sem caminho do computador");
    f.closing=true;f.CloseChainStudies();Check(NetDesks.Safety==null,"ao fechar, a mesa sai");Directory.Delete(stage,true);
   }
  }
 }
}
