using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Every transfer of a young token, from the block in which it was created. Whole = what was created is the supply of now, so no holder is missing.
 public sealed class EvmLedger {
  public const string Transfer="0xddf252ad1be2c89b69c2b068fc378daa952ba7f163c4a11628f55a4df523b3ef",Zero="0x0000000000000000000000000000000000000000",Dead="0x000000000000000000000000000000000000dead";
  public sealed class Row {public string From,To,Tx;public long Block;public int Index;public double Units;}
  public readonly List<Row> Rows=new List<Row>();public readonly Dictionary<string,double> Owners=new Dictionary<string,double>(StringComparer.Ordinal);public string FirstOwner;
  // null = one event does not have the form of a transfer of this kind of token.
  public static EvmLedger Read(IEnumerable<ChainLog> logs){
   var l=new EvmLedger();foreach(var e in logs){
    if(e.Topics.Length!=3||e.Topics[0]!=Transfer)return null;string from=ChainWord.Address(e.Topics[1]),to=ChainWord.Address(e.Topics[2]);double? n=ChainWord.Number(e.Data);if(from==null||to==null||!n.HasValue)return null;
    l.Rows.Add(new Row{From=from,To=to,Units=n.Value,Tx=e.Tx,Block=e.Block,Index=e.Index});l.Add(from,-n.Value);l.Add(to,n.Value);if(l.FirstOwner==null&&from==Zero&&n>0)l.FirstOwner=to;}return l;
  }
  void Add(string who,double n){double was;Owners.TryGetValue(who,out was);Owners[who]=was+n;}
  public double Of(string who){double n;return who!=null&&Owners.TryGetValue(who,out n)?Math.Max(0,n):0;}
  public bool Whole(double supply){double made=-(Owners.ContainsKey(Zero)?Owners[Zero]:0);return supply>0&&Math.Abs(made/supply-1)<=SafetyRules.SupplyGap&&Owners.Where(x=>x.Key!=Zero).All(x=>x.Value>=-supply*SafetyRules.SupplyGap);}
 }

 // Ethereum. The chain says who holds and who can take the liquidity. GoPlus and Honeypot.is say what the code of the contract allows, which the public nodes do not tell.
 public sealed class EthereumSafety {
  public const string Rules="eth-2",FactoryV2="0x5c69bee701ef814a2b6a3edd4b1652cb9cc5aa6f",FactoryV3="0x1f98431c8ad98523631ae4a59f267346ea31f984",ManagerV3="0xc36442b4a4522e871399cd717abdd847ab11fe88";
  public const string PoolsV4="0x000000000004444c5dc75cb358380d2e3de08a90",ManagerV4="0xbd216513d74c8cf14cf4747e6aaa6420ff64ee9e",ViewV4="0x7ffe42c4a5deea5b0fec41c94c136cf115597227"; // developers.uniswap.org, deployments, 12/2026
  public const string MintV3="0x7a53080ba414158be7ec69b987b5fb7d07dee101fe85488f0853ae16239d0bde",MoreV3="0x3067048beee31b25b2f1681f88dac838c8bba36af25bfb2b7cf7473a5847e35f",ChangeV4="0xf208f4912782fd25c7f114ca3723a2d5dd6f3bcc3ac8db5af63baa85f711d5ec";
  const string ImplementationSlot="0x360894a13ba1a3210667c828492db98dca3e2076cc3735a920a3ca505d382bbc",AdminSlot="0xb53127684a568b3173ae13b9f8a6016e243e63b6e8ee1178d6a717850b5d6103";
  // Window = blocks of events that the first public node answers without a key, about 33 hours. A token older than that cannot be proved here, and waits.
  public const int Window=9900,RecentBlocks=100,StaleSeconds=120,MostPositions=12;public const double EmptyLp=10000;
  static readonly string[] plan={"formato=Formato do mercado","contrato=Contrato do token","troca=Contrato substituível","pausa=Transferências pausadas","poderes=Poderes do dono","venda=Venda permitida","limites=Limites por carteira e por transação","historico=Histórico do criador","imposto=Imposto do token","taxa=Taxa do mercado","liquidez=Liquidez presa","vendas=Vendas recentes","carteiras=Dez maiores carteiras","criador=Saldo do criador","iguais=Carteiras com saldo igual","transferencias=Padrão das compras"};
  readonly SafetyAccess access;readonly Dictionary<string,DateTime> big;SafetySheet s;AssetKey key;NetQuote quote;long block;NetValues read;
  string kind,market,token0,token1;double supply;double? tick,active,poolFee; // market = the contract that holds the tokens of the pool
  public EthereumSafety(SafetyAccess access,Dictionary<string,DateTime> big){this.access=access;this.big=big;}

  static string Hex(long n){return "0x"+n.ToString("x",CultureInfo.InvariantCulture);}
  static string Word(string address){return ChainWord.Pad(address);}
  static bool Gone(string a){return a==EvmLedger.Zero||a==EvmLedger.Dead;}
  // The questions about one block. A revert is an answer; any other error is a reading that failed.
  NetValues At(params ChainAsk[] asks){return access.Net.Ask(asks.Select(a=>new ChainAsk{Method=a.Method,Args=a.Args.Concat(new object[]{Hex(block)}).ToArray()}).ToArray());}
  static ChainAsk Call(string to,string data){return ChainAsk.Call(to,data);}
  static bool Late(NetValues r,int i){return r.Errors[i]!=null&&r.Errors[i].Cause!=RpcCause.Reverted;}
  List<ChainLog> Logs(string address,long from,long to,out NetValues r,params object[] topics){
   r=access.Net.Ask(new[]{new ChainAsk{Method="eth_getLogs",Args=new object[]{new Dictionary<string,object>{{"address",address},{"fromBlock",Hex(from)},{"toBlock",Hex(to)},{"topics",topics}}}}},true);return r.Ok&&r.Errors[0]==null?PublicApi.SpareLogs(r.Values[0],address,from,to):null;
  }
  // Code that belongs to a wallet: none, or only the delegation that a common wallet may have since EIP-7702.
  internal static bool? Wallet(object code){string c=code as string;return !MultiEvidence.CodeResult(code)?null:(bool?)(c.Length<=2||c.StartsWith("0xef0100",StringComparison.OrdinalIgnoreCase));}

  public SafetyVerdict Audit(AssetKey k,NetQuote q){
   key=k;quote=q;s=new SafetySheet(k,SafetyRules.Of(Chains.Ethereum),plan);Sales();
   var head=access.Net.Ask(new[]{new ChainAsk{Method="eth_getBlockByNumber",Args=new object[]{"latest",false}}});var h=head.Ok?PublicApi.SpareBlock(head.Values[0]):null;
   if(h==null){s.Doubt("contrato",SafetyAccess.Why(head,0),head);return s.Close();}if(Math.Abs((head.Received+WorldClock.Shift-h.At).TotalSeconds)>StaleSeconds){s.Doubt("contrato","a fonte está atrasada",head);return s.Close();}block=h.Number;
   if(!Contract()||s.Bad&&!access.Holding)return s.Close();if((!Market()||s.Bad)&&!access.Holding)return s.Close(); // what is already bought still needs to know if it can be sold
   var said=Said();if(access.Holding||s.Bad)return s.Close();
   Liquidity(said);if(s.Bad)return s.Close();Ledger(said);if(s.Bad)return s.Close();Simulated();return s.Close();
  }
  void Sales(){
   if(quote==null||!quote.Sells5.HasValue){s.Doubt("vendas","a cotação não informou as vendas");return;}var from=new NetResult{Source=quote.Origin,Received=quote.Received};if(quote.Sells5>0)s.Pass("vendas",quote.Sells5+(quote.Sells5==1?" venda":" vendas")+" nos últimos 5 minutos, pela cotação",from,0,quote.Sells5);else s.Doubt("vendas","nenhuma venda nos últimos 5 minutos",from);
  }

  // ---- What the contract is, at one block.
  string owner;
  // An empty answer takes the whole value of a position, so one node alone does not decide it: another one must say the same.
  bool Gone2(NetValues first){var other=access.Net.Nodes.FirstOrDefault(n=>n.Label!=first.Source);if(other==null)return false;var r=access.Net.Ask(new[]{new ChainAsk{Method="eth_getCode",Args=new object[]{key.Address,Hex(block)}}},false,other.Label);return r.Ok&&r.Source!=first.Source&&r.Errors[0]==null&&Wallet(r.Values[0])==true;}
  bool Contract(){
   var r=At(ChainAsk.Code(key.Address),Call(key.Address,"0x18160ddd"),Call(key.Address,"0x8da5cb5b"),Call(key.Address,"0x5c975abb"),new ChainAsk{Method="eth_getStorageAt",Args=new object[]{key.Address,ImplementationSlot}},new ChainAsk{Method="eth_getStorageAt",Args=new object[]{key.Address,AdminSlot}});read=r;
   var wallet=r.Ok?Wallet(r.Values[0]):null;if(!wallet.HasValue){s.Doubt("contrato",SafetyAccess.Why(r,0),r,block);return false;}if(wallet.Value){if(access.Holding&&!Gone2(r)){s.Doubt("contrato","um nó diz que não há contrato neste endereço, e nenhum outro confirmou",r,block);return false;}s.Fail("contrato","não há contrato neste endereço",r,block,null,true,true);return true;}
   double? n=ChainWord.Number(r.Values[1]);if(!(n>0)){s.Doubt("contrato","o contrato não informa a oferta",r,block);return false;}supply=n.Value;owner=ChainWord.Address(r.Values[2]);access.Left.Block=block;access.Left.Supply=supply;
   foreach(var w in new[]{access.Past.Code(key,(string)r.Values[0]),access.Past.Supply(key,supply),owner==null?null:access.Past.Owner(key,Gone(owner))})if(w!=null)s.Moved(w,r,block,true);
   if(Late(r,3))s.Doubt("pausa",SafetyAccess.Why(r,3),r,block);else{double? p=ChainWord.Number(r.Values[3]);if(p==1)s.Fail("pausa","as transferências estão pausadas",r,block,null,true,true);else if(p==0)s.Pass("pausa","não estão pausadas",r,block);else if(ChainWord.Count(r.Values[3])==0)s.Pass("pausa","o contrato não tem essa função com o nome comum",r,block);else s.Doubt("pausa","resposta inesperada",r,block);}
   string a=ChainWord.Address(r.Values[4]),b=ChainWord.Address(r.Values[5]);if(a==null||b==null)s.Doubt("troca","os endereços de substituição não foram lidos",r,block);else if(!Gone(a)||!Gone(b))s.Fail("troca","o código do token pode ser trocado",r,block);
   else proxyRead=r;return true;
  }
  NetResult proxyRead;

  // ---- What the pool is. Its own contract may lie, so who confirms it is the contract of Uniswap that made it.
  bool Market(){
   string pays=quote==null||quote.QuoteToken==null?null:quote.QuoteToken.ToLowerInvariant();if(PublicApi.IsAddress(key.Pair)){
    var r=At(Call(key.Pair,"0x0dfe1681"),Call(key.Pair,"0xd21220a7"),Call(key.Pair,"0xddca3f43"),Call(key.Pair,"0x3850c7bd"),Call(key.Pair,"0x1a686502"));string a=r.Ok?ChainWord.Address(r.Values[0]):null,b=r.Ok?ChainWord.Address(r.Values[1]):null;
    if(a==null||b==null){s.Doubt("formato",SafetyAccess.Why(r,0),r,block);return false;}if((a==key.Address)==(b==key.Address)||pays!=null&&pays!=a&&pays!=b){s.Doubt("formato","os tokens do mercado não são os da cotação",r,block);return false;}
    double? fee=ChainWord.Number(r.Values[2]);if(!fee.HasValue&&Late(r,2)){s.Doubt("formato",SafetyAccess.Why(r,2),r,block);return false;}kind=fee.HasValue?"V3":"V2";market=key.Pair;
    var f=At(fee.HasValue?Call(FactoryV3,"0x1698ee82"+Word(a)+Word(b)+ChainWord.Pad((long)fee.Value)):Call(FactoryV2,"0xe6a43905"+Word(a)+Word(b)));string made=f.Ok?ChainWord.Address(f.Values[0]):null;if(made==null){s.Doubt("formato",SafetyAccess.Why(f,0),f,block);return false;}if(made!=key.Pair){s.Doubt("formato","a Uniswap não reconhece este mercado, e só a dela tem leitura aqui",f,block);return false;}
    s.Pass("formato","Uniswap "+kind+" confirmado pelo contrato que cria os mercados",f,block);token0=a;token1=b;poolFee=fee;if(fee.HasValue){tick=ChainWord.Signed(r.Values[3],1);active=ChainWord.Number(r.Values[4]);}Fee(fee.HasValue?fee.Value/10000:.3,r);return true;
   }
   kind="V4";market=PoolsV4;var v=At(Call(ManagerV4,"0x86b6be7d"+key.Pair.Substring(2,50)+new string('0',14)),Call(ViewV4,"0xc815641c"+key.Pair.Substring(2)),Call(ViewV4,"0xfa6793d5"+key.Pair.Substring(2)));if(!v.Ok||ChainWord.Count(v.Values[0])<5||ChainWord.Count(v.Values[1])<4||ChainWord.Count(v.Values[2])<1){s.Doubt("formato",v.Ok?"o mercado V4 não pôde ser lido":SafetyAccess.Why(v),v,block);return false;}
   string c0=ChainWord.Address(v.Values[0],0),c1=ChainWord.Address(v.Values[0],1),hook=ChainWord.Address(v.Values[0],4);bool native=pays==EvmLedger.Zero||pays==Chains.Find(Chains.Ethereum).Wrapped;
   if(c1==EvmLedger.Zero){s.Doubt("formato","o mercado V4 não nasceu no contrato de posições da Uniswap, e a regra dele não foi lida",v,block);return false;}if((c0==key.Address)==(c1==key.Address)||pays!=null&&pays!=c0&&pays!=c1&&!(native&&c0==EvmLedger.Zero)){s.Doubt("formato","os tokens do mercado V4 não foram confirmados",v,block);return false;}
   // A hook is a program that runs in every trade: it may refuse a sale or charge for it. None is known here, so none passes.
   if(hook!=EvmLedger.Zero){s.Doubt("formato","o mercado V4 tem um programa próprio (hook), sem leitura do que ele pode fazer",v,block);return false;}s.Pass("formato","Uniswap V4 sem programa próprio",v,block);
   tick=ChainWord.Signed(v.Values[1],1);active=ChainWord.Number(v.Values[2]);double? own=ChainWord.Number(v.Values[1],3),protocol=ChainWord.Number(v.Values[1],2);if(!own.HasValue||!protocol.HasValue)s.Doubt("taxa","a taxa não foi lida",v,block);else Fee(own.Value/10000,v);return true;
  }
  void Fee(double pct,NetResult r){if(pct>SafetyRules.MaxTaxPct)s.Fail("taxa","cada troca paga "+SafetyMath.Pct(pct)+" ao mercado",r,block,pct);else s.Pass("taxa","cada troca paga "+SafetyMath.Pct(pct)+" ao mercado",r,block,pct);}

  // ---- What GoPlus says about the code. A field that did not come is a doubt.
  static readonly string[] live={"transfer_pausable","slippage_modifiable","personal_slippage_modifiable"},never={"owner_change_balance","can_take_back_ownership","hidden_owner","selfdestruct","is_mintable","is_blacklisted"};
  static readonly Dictionary<string,string> words=new Dictionary<string,string>{{"transfer_pausable","pausar as transferências"},{"slippage_modifiable","mudar o imposto"},{"personal_slippage_modifiable","mudar o imposto de uma carteira"},{"owner_change_balance","mudar saldos"},{"can_take_back_ownership","voltar a ser dono"},{"hidden_owner","agir como dono oculto"},{"selfdestruct","destruir o contrato"},{"is_mintable","criar unidades"},{"is_blacklisted","bloquear carteiras"}};
  static string Said(IEnumerable<string> names){return string.Join(", ",names.Select(x=>words[x]));}
  object Said(){
   var j=access.Web("https://"+SafetySources.GoPlus+"/api/v1/token_security/1?contract_addresses="+key.Address);var v=j.Ok?SafeJson.V(j.Json,"result",key.Address) as Dictionary<string,object>:null;if(v==null){string why=j.Ok?"a GoPlus ainda não analisou este token":SafetyAccess.Why(j);foreach(var k in new[]{"poderes","venda","limites","historico","imposto"})s.Doubt(k,why,j);if(proxyRead!=null)s.Doubt("troca",why,j);if(!s.Known("contrato"))s.Doubt("contrato",why,j);return null;}
   web=j;string maker=Chains.Address(Chains.Ethereum,SafeJson.S(v,"creator_address"));if(maker!=null&&!Gone(maker))s.Creator=access.Left.Creator=maker;access.Left.Market=market;var open=SafeJson.Flag(v,"is_open_source");if(SafeJson.Flag(v,"is_airdrop_scam")==true||SafeJson.S(v,"fake_token","value")=="1")s.Fail("contrato","a GoPlus marca este token como golpe ou imitação de outro",j);else if(open==true)s.Pass("contrato","código publicado",j);else if(open==false)s.Fail("contrato","o código não foi publicado, e ninguém pode conferir o que ele faz",j);else s.Doubt("contrato","a fonte não informou se o código foi publicado",j);
   var proxy=SafeJson.Flag(v,"is_proxy");if(proxy==true)s.Fail("troca","o código do token pode ser trocado",j);else if(proxy==false&&proxyRead!=null)s.Pass("troca","nenhum indício de que o código possa ser trocado",j,block);else if(proxyRead!=null)s.Doubt("troca","a fonte não informou",j);
   // Without an owner, the powers that only the owner has are over. The others are refused always, as in BNB Chain.
   bool nobody=owner!=null&&Gone(owner);var bad=never.Where(x=>SafeJson.Flag(v,x)==true).Concat(nobody?new string[0]:live.Where(x=>SafeJson.Flag(v,x)==true)).ToArray();var missing=never.Concat(live).Where(x=>!SafeJson.Flag(v,x).HasValue).ToArray();
   if(bad.Length>0)s.Fail("poderes","alguém pode "+Said(bad),j);else if(missing.Length>0)s.Doubt("poderes","a fonte não informou se alguém pode "+Said(missing),j);else s.Pass("poderes",nobody?"sem dono na cadeia, e a fonte não aponta dono oculto nem retomada do contrato":"nenhum poder perigoso apontado",j);Limits(v,nobody,j);
   var same=SafeJson.N(v,"honeypot_with_same_creator");if(same>0)s.Fail("historico","quem criou este token já criou um honeypot, pela GoPlus",j);else if(same==0)s.Pass("historico","a GoPlus não aponta honeypot do mesmo criador",j);else s.Doubt("historico","a fonte não informou se o criador já fez um honeypot",j);
   // A sale that the quote shows in the last minutes contradicts the claim that nobody sells: then the position leaves by the price, and is not written off.
   var honey=SafeJson.Flag(v,"is_honeypot");var stuck=SafeJson.Flag(v,"cannot_sell_all");if(honey==true||stuck==true)s.Fail("venda",honey==true?"a venda falha (honeypot)":"não é possível vender tudo",j,0,null,true,honey==true&&!(quote!=null&&quote.Sells5>0));else if(honey==false&&stuck==false)s.Pass("venda","a GoPlus não aponta bloqueio de venda",j);else s.Doubt("venda","a fonte não informou se a venda funciona",j);
   // Before it finds the market, GoPlus answers zero to the taxes. That zero was not measured, so it only counts when this exact market is in its list.
   bool mine=SafeJson.Flag(v,"is_in_dex")==true&&SafeJson.A(SafeJson.V(v,"dex")).Any(d=>string.Equals(SafeJson.S(d,"pair"),key.Pair,StringComparison.OrdinalIgnoreCase));double? buy=SafeJson.N(v,"buy_tax")*100,sell=SafeJson.N(v,"sell_tax")*100;
   if(mine){SafetyMath.TaxCheck(s,buy,sell,j);string rose=buy>=0&&sell>=0?access.Past.Tax(key,Math.Max(buy.Value,sell.Value)):null;if(rose!=null)s.Moved(rose,j,0,false);}else s.Doubt("imposto","a GoPlus ainda não mediu este mercado",j);return v;
  }
  NetResult web;

  // ---- Who may operate, and how much. A list, a wait or a limit that the owner can change serves to keep the buyer inside.
  static readonly string[] limits={"0x7d1db4a5","0xc8c8ebe4","0xc3f70b52","0x8c0b5e22","0xf8b45b05","0x8f9a55c0","0xaa4bde28","0x6c0a24eb","0x82247ec0","0x8f3fa860"}; // _maxTxAmount, maxTransactionAmount, maxTransaction, maxTxAmount, maxWallet, _maxWalletSize, maxWalletAmount, _maxWalletAmount, _maxWallet, maxWalletSize
  void Limits(object v,bool nobody,NetResult j){
   Func<string,bool?> f=k=>SafeJson.Flag(v,k);var missing=new[]{"cannot_buy","is_whitelisted","is_anti_whale","anti_whale_modifiable","trading_cooldown"}.Where(k=>!f(k).HasValue).ToArray();
   string no=f("cannot_buy")==true?"a compra está bloqueada":f("trading_cooldown")==true?"o contrato obriga a esperar entre operações, e a saída pode ser barrada":!nobody&&f("is_whitelisted")==true?"o dono escolhe carteiras com tratamento especial":!nobody&&f("anti_whale_modifiable")==true?"o dono pode mudar o limite por transação ou por carteira":null;
   if(no!=null){s.Fail("limites",no,j);return;}if(missing.Length>0){s.Doubt("limites","a fonte não informou: "+string.Join(", ",missing),j);return;}if(f("is_anti_whale")==false){s.Pass("limites","a GoPlus não aponta lista, espera nem limite por operação",j);return;}if(access.Holding){s.Doubt("limites","há limite por operação, não lido de novo na posição",j);return;}
   // There is a limit that nobody can change. The number is in the contract, and the cycle compares it with what it would buy: each scenario has its own entry.
   var r=At(new[]{Call(key.Address,"0x313ce567")}.Concat(limits.Select(x=>Call(key.Address,x))).ToArray());double? dec=r.Ok?ChainWord.Number(r.Values[0]):null;if(!r.Ok||!(dec>=0&&dec<=36)){s.Doubt("limites",r.Ok?"há um limite por operação, e as casas decimais não foram lidas":SafetyAccess.Why(r),r,block);return;}
   var late=Enumerable.Range(1,limits.Length).Where(i=>Late(r,i)).ToArray();var said=r.Values.Skip(1).Where(x=>ChainWord.Count(x)==1).Select(x=>ChainWord.Number(x)).Where(x=>x.HasValue).Select(x=>x.Value).ToArray();if(late.Length>0){s.Doubt("limites",SafetyAccess.Why(r,late[0]),r,block);return;}if(said.Length==0){s.Doubt("limites","há um limite por operação com nome desconhecido, e o valor não foi lido",r,block);return;}
   double least=said.Min(),share=Math.Min(100,100*least/supply);if(!(least>0)){s.Doubt("limites","o limite por operação lido é zero, que pode ser um bloqueio ou um limite desligado",r,block);return;}s.Most=least/Math.Pow(10,dec.Value);s.Pass("limites","limite fixo de "+SafetyMath.Pct(share)+" da oferta por operação ou carteira. O ciclo confere se a entrada cabe",r,block,share);
  }

  // ---- Who can take the liquidity away.
  static DateTime? End(object detail){
   string t=SafeJson.S(detail,"end_time");DateTime at;double n;if(double.TryParse(t,NumberStyles.Float,CultureInfo.InvariantCulture,out n))return n>1e9&&n<4e9?(DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(n):null;
   return DateTime.TryParse(t,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out at)?(DateTime?)at:null;
  }
  // Lockers that GoPlus names, with every lock ending after the limit. The chain still has to confirm how much each one holds.
  static Dictionary<string,object> Lockers(object said){
   var d=new Dictionary<string,object>(StringComparer.Ordinal);foreach(var h in SafeJson.A(SafeJson.V(said,"lp_holders"))){string a=Chains.Address(Chains.Ethereum,SafeJson.S(h,"address"));var locks=SafeJson.A(SafeJson.V(h,"locked_detail"));if(a==null||Gone(a)||SafeJson.Flag(h,"is_locked")!=true||SafeJson.Flag(h,"is_contract")!=true||locks.Length==0||!locks.All(l=>End(l)>DateTime.UtcNow.AddHours(SafetyRules.LockHours)))continue;d[a]=h;}return d;
  }
  void Liquidity(object said){
   if(kind!="V2"){Positions(said);return;}var lockers=Lockers(said).Keys.Take(4).ToArray();var asks=new List<ChainAsk>{Call(key.Pair,"0x18160ddd"),Call(key.Pair,"0x70a08231"+Word(EvmLedger.Zero)),Call(key.Pair,"0x70a08231"+Word(EvmLedger.Dead))};asks.AddRange(lockers.Select(l=>Call(key.Pair,"0x70a08231"+Word(l))));
   var r=At(asks.ToArray());var n=r.Ok?r.Values.Select(x=>ChainWord.Number(x)).ToArray():null;if(n==null||n.Any(x=>!x.HasValue)){s.Doubt("liquidez",SafetyAccess.Why(r,0),r,block);return;}if(n[0]<=EmptyLp){s.Fail("liquidez","o mercado está sem liquidez",r,block,0,true);return;}
   double burned=100*(n[1].Value+n[2].Value)/n[0].Value,locked=100*n.Skip(3).Sum(x=>x.Value)/n[0].Value,sum=burned+locked;string text=SafetyMath.Pct(burned)+" destruída e "+SafetyMath.Pct(locked)+" em contrato de trava";if(sum>=SafetyRules.MinLockedPct&&sum<=100.01)s.Pass("liquidez",text,r,block,sum);else s.Fail("liquidez",text+". O resto pode ser retirado",r,block,sum);
  }
  sealed class Spot {public string Id;public double Units;}
  // V3 and V4: the liquidity is made of positions, each one with an owner. What counts is the part that works at the price of now.
  void Positions(object said){
   if(!tick.HasValue||!active.HasValue){s.Doubt("liquidez","a liquidez ativa não foi lida",read,block);return;}if(!(active>0)){s.Doubt("liquidez","não há liquidez no preço atual",read,block);return;}
   string manager=kind=="V3"?ManagerV3:ManagerV4;NetValues r;var ids=kind=="V3"?FoundV3(out r):FoundV4(out r);if(ids==null){s.Doubt("liquidez","os donos da liquidez não foram lidos: "+SafetyAccess.Why(r,0),r,block);return;}
   foreach(var n in SafeJson.A(SafeJson.V(said,"lp_holders")).SelectMany(h=>SafeJson.A(SafeJson.V(h,"NFT_list"))).Select(x=>Number(SafeJson.S(x,"NFT_id"))).Where(x=>x!=null&&!ids.Contains(x)))ids.Add(n);ids=ids.Take(MostPositions).ToList();
   if(ids.Count==0){s.Doubt("liquidez","nenhuma posição de liquidez encontrada nos eventos lidos",r,block);return;}
   var p=At(ids.SelectMany(i=>kind=="V3"?new[]{Call(manager,"0x6352211e"+i),Call(manager,"0x99fbab88"+i)}:new[]{Call(manager,"0x6352211e"+i),Call(manager,"0x7ba03aad"+i),Call(manager,"0x1efeed33"+i)}).ToArray());if(!p.Ok){s.Doubt("liquidez",SafetyAccess.Why(p),p,block);return;}
   int step=kind=="V3"?2:3;var by=new Dictionary<string,double>(StringComparer.Ordinal);var held=new Dictionary<string,string>(StringComparer.Ordinal);
   for(int i=0;i<ids.Count;i++){string who=ChainWord.Address(p.Values[i*step]);double? units=kind=="V3"?UnitsV3(p.Values[i*step+1]):UnitsV4(p.Values[i*step+1],p.Values[i*step+2]);if(who==null||!(units>0))continue;double was;by.TryGetValue(who,out was);by[who]=was+units.Value;held[ids[i]]=who;}
   var owners=by.OrderByDescending(x=>x.Value).Select(x=>x.Key).Where(x=>!Gone(x)).Take(8).ToArray();var codes=new Dictionary<string,bool?>();if(owners.Length>0){var c=At(owners.Select(ChainAsk.Code).ToArray());if(!c.Ok){s.Doubt("liquidez",SafetyAccess.Why(c),c,block);return;}for(int i=0;i<owners.Length;i++)codes[owners[i]]=Wallet(c.Values[i]);}
   var lockers=Lockers(said);double locked=0,free=0;foreach(var x in by){bool? wallet;if(Gone(x.Key)||lockers.ContainsKey(x.Key)&&codes.TryGetValue(x.Key,out wallet)&&wallet==false)locked+=x.Value;else if(codes.TryGetValue(x.Key,out wallet)&&wallet==true)free+=x.Value;}
   double pctLocked=100*locked/active.Value,pctFree=100*free/active.Value;if(pctFree>100-SafetyRules.MinLockedPct)s.Fail("liquidez","uma carteira comum pode retirar "+SafetyMath.Pct(Math.Min(100,pctFree))+" da liquidez ativa",p,block,pctLocked);
   else if(pctLocked>=SafetyRules.MinLockedPct&&pctLocked<=100.01)s.Pass("liquidez",SafetyMath.Pct(pctLocked)+" da liquidez ativa está presa",p,block,pctLocked);else s.Doubt("liquidez","só "+SafetyMath.Pct(pctLocked)+" da liquidez ativa foi provada como presa. O resto está em contratos sem identificação ou em posições não encontradas",p,block);
  }
  static string Number(string text){ulong n;return ulong.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n<long.MaxValue?ChainWord.Pad((long)n):null;}
  bool Working(double? low,double? high){return low.HasValue&&high.HasValue&&low<=tick&&tick<high;}
  // The position belongs to this pool when the two tokens and the fee are the ones of the pool, because Uniswap has only one pool for the three.
  double? UnitsV3(object v){if(ChainWord.Count(v)<8)return null;string a=ChainWord.Address(v,2),b=ChainWord.Address(v,3);if(a!=token0||b!=token1||ChainWord.Number(v,4)!=poolFee)return null;return Working(ChainWord.Signed(v,5),ChainWord.Signed(v,6))?ChainWord.Number(v,7):0;}
  // One word: 25 bytes of the pool, three of the upper limit, three of the lower one and one of notices.
  double? UnitsV4(object v,object units){string w=ChainWord.Raw(v,5);if(w==null||w.Substring(0,50)!=key.Pair.Substring(2,50))return null;return Working(Short(w.Substring(56,6)),Short(w.Substring(50,6)))?ChainWord.Number(units):0;}
  static double? Short(string hex){int n=Convert.ToInt32(hex,16);return n>=0x800000?n-0x1000000:n;}
  long First{get{return Math.Max(0,block-Window);}}
  List<string> FoundV4(out NetValues r){
   var rows=Logs(PoolsV4,First,block,out r,ChangeV4,key.Pair);if(rows==null)return null;var sum=new Dictionary<string,double>(StringComparer.Ordinal);foreach(var e in rows.Where(e=>e.Topics.Length==3&&ChainWord.Address(e.Topics[2])==ManagerV4)){string id=ChainWord.Raw(e.Data,3);double? n=ChainWord.Signed(e.Data,2);if(id==null||!n.HasValue)return null;double was;sum.TryGetValue(id,out was);sum[id]=was+n.Value;}
   return sum.Where(x=>x.Value>0).OrderByDescending(x=>x.Value).Select(x=>x.Key).Take(MostPositions).ToList();
  }
  List<string> FoundV3(out NetValues r){
   var made=Logs(key.Pair,First,block,out r,MintV3);if(made==null)return null;var ids=new List<string>();
   // The pool does not say the number of the position. It is in the event of the manager, in the same transaction.
   foreach(var g in made.Where(e=>e.Topics.Length==4&&ChainWord.Address(e.Topics[1])==ManagerV3).GroupBy(e=>e.Block).OrderByDescending(g=>g.Max(e=>ChainWord.Number(e.Data,1)??0)).Take(3)){NetValues m;var more=Logs(ManagerV3,g.Key,g.Key,out m,MoreV3);if(more==null){r=m;return null;}foreach(var e in more.Where(e=>e.Topics.Length==2&&g.Any(x=>x.Tx==e.Tx))){string id=e.Topics[1].Substring(2);if(!ids.Contains(id))ids.Add(id);}}
   return ids;
  }

  // ---- Every holder, from the events of the token since it was born.
  static readonly string[] fromLedger={"carteiras","criador","iguais","transferencias"};
  void Doubts(string why,NetResult r){foreach(var k in fromLedger)s.Doubt(k,why,r,block);}
  void Ledger(object said){
   DateTime until;lock(big)if(big.TryGetValue(key.Address,out until)&&DateTime.UtcNow<until){Doubts("transferências demais para uma só leitura desta fonte",null);return;}
   NetValues r;var rows=Logs(key.Address,First,block,out r,EvmLedger.Transfer);if(rows==null){if(r.Why!=null&&r.Why.IndexOf("grande demais",StringComparison.Ordinal)>=0)lock(big)big[key.Address]=DateTime.UtcNow.AddMinutes(60);Doubts(SafetyAccess.Why(r,0),r);return;}
   var l=EvmLedger.Read(rows);if(l==null||!l.Whole(supply)){Doubts("o token é mais antigo que os eventos disponíveis, ou os saldos não seguem os eventos",r);return;}
   access.Left.Ledger=l;string creator=Chains.Address(Chains.Ethereum,SafeJson.S(said,"creator_address"));var skip=new HashSet<string>(StringComparer.Ordinal){market,EvmLedger.Zero,EvmLedger.Dead};
   var shares=l.Owners.Where(x=>!skip.Contains(x.Key)&&x.Value>0).OrderByDescending(x=>x.Value).ToArray();var ten=shares.Take(10).Select(x=>x.Key).ToArray();var makers=new[]{creator,l.FirstOwner}.Where(x=>x!=null&&!skip.Contains(x)).Distinct().ToArray();
   // The balance that the contract says must be the one of the events. A contract that lies in one of them is caught here.
   var ask=ten.Concat(makers).Concat(new[]{market}).Distinct().ToArray();var b=At(ask.Select(a=>Call(key.Address,"0x70a08231"+Word(a))).ToArray());if(!b.Ok){Doubts(SafetyAccess.Why(b),b);return;}double gap=0;var now=new Dictionary<string,double>(StringComparer.Ordinal);for(int i=0;i<ask.Length;i++){double? n=ChainWord.Number(b.Values[i]);if(!n.HasValue){Doubts(SafetyAccess.Why(b,i),b);return;}now[ask[i]]=100*n.Value/supply;gap+=Math.Abs(now[ask[i]]-100*l.Of(ask[i])/supply);}
   if(gap>SafetyRules.MaxTopGap){Doubts("os saldos do contrato não são os que os eventos dizem",b);return;}double top=ten.Sum(a=>now[a]);
   string late=Differs(said,l);if(shares.Length<SafetyRules.MinWallets)s.Doubt("carteiras","só "+shares.Length+" carteiras com saldo",b,block);else if(top>SafetyRules.MaxTopPct)s.Fail("carteiras","as dez maiores têm "+SafetyMath.Pct(top)+" da oferta",b,block,top);else if(late!=null)s.Doubt("carteiras",late,web);else s.Pass("carteiras","as dez maiores têm "+SafetyMath.Pct(top)+" da oferta, de "+shares.Length+" com saldo",b,block,top);
   SafetyMath.TwinCheck(s,shares.Select(x=>100*x.Value/supply),r,block);
   double made=makers.Sum(a=>now[a]);double? told=SafeJson.N(said,"creator_percent")*100;if(made>SafetyRules.MaxCreatorPct)s.Fail("criador","quem criou tem "+SafetyMath.Pct(made)+" da oferta",b,block,made);else if(creator==null||!told.HasValue)s.Doubt("criador","a fonte não informou quem criou o token",web);else if(Math.Abs(told.Value-(now.ContainsKey(creator)?now[creator]:0))>SafetyRules.MaxCreatorGap)s.Doubt("criador","a GoPlus e a cadeia discordam sobre o saldo do criador",b,block);else s.Pass("criador","quem criou tem "+SafetyMath.Pct(made)+" da oferta",b,block,made);
   Pattern(l,creator,r);
  }
  // GoPlus may be late with a new token. While its list differs from the chain, the purchase waits.
  string Differs(object said,EvmLedger l){double told=0,real=0;foreach(var h in SafeJson.A(SafeJson.V(said,"holders"))){string a=Chains.Address(Chains.Ethereum,SafeJson.S(h,"address"));double? p=SafeJson.N(h,"percent");if(a==null||!p.HasValue)return "a lista da GoPlus não pôde ser lida";if(a==market||Gone(a))continue;told+=100*p.Value;real+=100*l.Of(a)/supply;}return Math.Abs(told-real)>SafetyRules.MaxTopGap?"a GoPlus e a cadeia discordam sobre as maiores carteiras":null;}
  // The same function that BNB Chain uses, with the purchases of the last blocks.
  void Pattern(EvmLedger l,string creator,NetResult r){
   if(creator==null){s.Doubt("transferencias","sem o criador, a ligação dele com os compradores é desconhecida",web);return;}var recent=l.Rows.Where(x=>x.Block>block-RecentBlocks&&x.Units>0).ToArray();var t=Counted(recent.Where(x=>x.From==market).ToArray(),recent.Where(x=>x.From==creator).ToArray());
   string why=EvidenceResearch.ChainGate(t);if(why==null)s.Pass("transferencias",t.TransferEvents+" compras para "+t.RecentRecipients+" carteiras, sem concentração",r,block);else if(t.TransferEvents<SafetyRules.MinTransfers||t.RecentRecipients<SafetyRules.MinRecipients)s.Doubt("transferencias","só "+t.TransferEvents+" compras nos últimos "+RecentBlocks+" blocos",r,block);
   else s.Fail("transferencias",t.CreatorOverlap>=SafetyRules.OverlapPct?"o criador enviou tokens a "+SafetyMath.Pct(t.CreatorOverlap.Value)+" dos compradores":t.PeakBlockRecipients>=SafetyRules.BlockWallets&&t.PeakBlockShare>=SafetyRules.BlockSharePct?t.PeakBlockRecipients+" carteiras compraram no mesmo bloco":"as mesmas carteiras recebem em transações com vários destinos",r,block);
  }
  internal static Token Counted(EvmLedger.Row[] buys,EvmLedger.Row[] gifts){
   var t=new Token{ChainSeen=DateTime.UtcNow,TransferEvents=buys.Length};var to=new HashSet<string>(buys.Select(x=>x.To),StringComparer.Ordinal);t.RecentRecipients=to.Count;t.PeakBlockRecipients=buys.GroupBy(x=>x.Block).Select(g=>g.Select(x=>x.To).Distinct().Count()).DefaultIfEmpty(0).Max();t.MultiRecipientTx=buys.GroupBy(x=>x.Tx).Count(g=>g.Select(x=>x.To).Distinct().Count()>=2);
   t.PeakBlockShare=EvidenceResearch.Share(t.PeakBlockRecipients??0,to.Count);t.RepeatedRecipientShare=EvidenceResearch.Share(buys.GroupBy(x=>x.To).Count(g=>g.Count()>1),to.Count);var given=gifts.Select(x=>x.To).Distinct().ToArray();t.CreatorRecipients=given.Length;t.CreatorOverlap=to.Count==0?(double?)null:100.0*given.Count(to.Contains)/to.Count;return t;
  }

  // ---- A purchase and a sale simulated by Honeypot.is, the same second voice of BNB Chain. Its silence is not a failure when GoPlus measured this market.
  void Simulated(){
   if(!PublicApi.IsAddress(key.Pair))return;var j=access.Web("https://"+SafetySources.Honeypot+"/v2/IsHoneypot?address="+key.Address+"&chainID=1&pair="+key.Pair);var v=j.Json;
   if(!j.Ok||SafeJson.V(v,"simulationSuccess") as bool?!=true||SafeJson.S(v,"pair","chainId")!="1"||!string.Equals(SafeJson.S(v,"token","address"),key.Address,StringComparison.OrdinalIgnoreCase)||!string.Equals(SafeJson.S(v,"pairAddress"),key.Pair,StringComparison.OrdinalIgnoreCase))return;
   var honey=SafeJson.V(v,"honeypotResult","isHoneypot") as bool?;if(honey==true){s.Fail("venda","a venda simulada falhou (honeypot)",j,0,null,true,true);return;}double? buy=SafeJson.N(v,"simulationResult","buyTax"),sell=SafeJson.N(v,"simulationResult","sellTax");if(honey!=false||!(buy>=0)||!(sell>=0))return;SafetyMath.TaxCheck(s,Math.Max(buy.Value,s.BuyTax??0),Math.Max(sell.Value,s.SellTax??0),j);
  }
 }
}
