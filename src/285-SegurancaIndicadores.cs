using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // One transaction of Solana, by what each owner gained or lost of one token. The names of the instructions change, and the balances do not.
 public sealed class SolDeal {
  public long Slot;public DateTime? At;public bool Failed;public string[] Signers;public readonly Dictionary<string,double> Moves=new Dictionary<string,double>(StringComparer.Ordinal);string[] keys;double[] before,after;
  // Null = the answer does not have the expected form.
  public static SolDeal Read(object tx,string mint){
   var meta=SafeJson.V(tx,"meta");double? slot=SafeJson.N(tx,"slot"),at=SafeJson.N(tx,"blockTime");var all=SafeJson.A(SafeJson.V(tx,"transaction","message","accountKeys"));if(!(slot>0)||all.Length==0||!SafeJson.IsList(SafeJson.V(meta,"postTokenBalances"))||!SafeJson.IsList(SafeJson.V(meta,"preTokenBalances")))return null;
   var d=new SolDeal{Slot=(long)slot.Value,At=at>0&&at<4e9?(DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(at.Value):null,Failed=SafeJson.V(meta,"err")!=null};
   d.keys=all.Select(k=>SafeJson.S(k,"pubkey")).ToArray();d.Signers=all.Where(k=>SafeJson.V(k,"signer") as bool?==true).Select(k=>SafeJson.S(k,"pubkey")).ToArray();
   Func<string,double[]> coins=f=>SafeJson.A(SafeJson.V(meta,f)).Select(x=>{double n;return double.TryParse(Convert.ToString(x,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:double.NaN;}).ToArray();d.before=coins("preBalances");d.after=coins("postBalances");
   foreach(var side in new[]{"preTokenBalances","postTokenBalances"})foreach(var b in SafeJson.A(SafeJson.V(meta,side))){if(SafeJson.S(b,"mint")!=mint)continue;string who=SafeJson.S(b,"owner");double? n=SafeJson.N(b,"uiTokenAmount","amount");if(who==""||!(n>=0))return null;double was;d.Moves.TryGetValue(who,out was);d.Moves[who]=was+(side[1]=='r'?-n.Value:n.Value);}
   return d;
  }
  // Who paid the first coins of a wallet: the one that signed and lost the most, when this wallet only received.
  public string Payer(string wallet){
   int i=Array.IndexOf(keys,wallet);if(Failed||i<0||before.Length!=keys.Length||after.Length!=keys.Length||Signers.Contains(wallet)||!(after[i]>before[i]))return null;
   return Enumerable.Range(0,keys.Length).Where(k=>Signers.Contains(keys[k])&&after[k]<before[k]).OrderBy(k=>after[k]-before[k]).Select(k=>keys[k]).FirstOrDefault();
  }
 }

 // Experimental indicators about the tokens that the audit already judged: who made them, who paid, who bought first and who makes the volume. Nothing here approves or refuses:
 // the limits were never tested against what happened later. It works apart, one request at a time, with what is left of the quota, and stops for half an hour when a source limits it.
 public sealed class SafetyProbe {
  public const string Rules="SX1";public const int PaceSeconds=10,SolanaSeconds=20,RestMinutes=30,RestsEach=3,BusyMinutes=2,PerDay=1500,Waiting=60,AgainHours=6,RefusedMinutes=20,Pages=5,First=20,Sample=20,Wallets=5,OnePage=1000,EarlySeconds=10;public const double ThinSol=10;
  public sealed class Totals {public int Done,Partial,Rests,Queue;public string Why;public DateTime Until;}
  sealed class Case {public AssetKey Key;public SafetyLeft Left;public int Rank;public DateTime At;public bool Cut;public int Rests;public IEnumerator<NetResult> Work;public readonly Dictionary<string,bool> Told=new Dictionary<string,bool>(StringComparer.Ordinal);}
  sealed class Seat {public string Chain;public NetNode[] Nodes;public SafetyAccess Access;public readonly List<Case> Queue=new List<Case>();public Case Now;public DateTime Next=DateTime.MinValue,Refused=DateTime.MinValue;public int Busy;public readonly Totals Sum=new Totals();}
  readonly Dictionary<string,Seat> seats=new Dictionary<string,Seat>(StringComparer.Ordinal);readonly Dictionary<string,DateTime> seen=new Dictionary<string,DateTime>(StringComparer.Ordinal);readonly object gate=new object();readonly Func<DateTime> utc;
  internal Action<AssetKey,StudyReading> Tell=ReadingBoard.Put;
  public SafetyProbe(Func<string,NetNode[]> nodes=null,Func<DateTime> utc=null){
   Func<double> mono=null;if(utc!=null)mono=()=>(utc()-new DateTime(2020,1,1)).TotalSeconds;this.utc=utc??(()=>DateTime.UtcNow);nodes=nodes??SafetyDesk.Nodes;foreach(var c in StudiesP2.Networks){var n=nodes(c);seats[c]=new Seat{Chain=c,Nodes=n,Access=new SafetyAccess{Net=new NetAccess(Chains.Find(c),StudiesP2.Operate(c),n,mono,utc){DayLimit=PerDay},Study=StudiesP2.Operate(c),Priority=StudyPriority.Background}};}
  }
  public void Pause(string chain,string why){Seat s;if(seats.TryGetValue(chain,out s))s.Access.Net.Stopped=why;}
  public void Stop(){foreach(var s in seats.Values)s.Access.Net.Stopped="o programa está fechando";}
  public Totals Of(string chain){lock(gate){var s=seats[chain];return new Totals{Done=s.Sum.Done,Partial=s.Sum.Partial,Rests=s.Sum.Rests,Why=s.Sum.Why,Until=s.Sum.Until,Queue=s.Queue.Count+(s.Now==null?0:1)};}}

  // What was bought goes first, then what was approved and what waits. Of the refused ones, only one from time to time, so the sample does not have only the good ones.
  public void Offer(AssetKey key,SafetyVerdict v,SafetyLeft left,bool held){
   Seat s;if(key==null||left==null||!seats.TryGetValue(key.Chain,out s)||key.Chain==Chains.Solana&&left.Mint==null)return;var now=utc();int rank=held?3:v.State==SafetyState.Approved?2:v.State==SafetyState.Waiting?1:0;
   lock(gate){
    DateTime last;var had=s.Queue.FirstOrDefault(c=>c.Key.Equals(key));if(had!=null){had.Rank=Math.Max(had.Rank,rank);if(left.Largest.Length>0||left.Ledger!=null)had.Left=left;return;}if(s.Now!=null&&s.Now.Key.Equals(key)||seen.TryGetValue(key.ToString(),out last)&&now-last<TimeSpan.FromHours(AgainHours))return;
    if(rank==0){if(now-s.Refused<TimeSpan.FromMinutes(RefusedMinutes)&&now>=s.Refused)return;s.Refused=now;}s.Queue.Add(new Case{Key=key,Left=left,Rank=rank,At=now});
    if(s.Queue.Count>Waiting)s.Queue.Remove(s.Queue.OrderBy(c=>c.Rank).ThenBy(c=>c.At).First());
   }
  }
  // Called by the window. It starts at most one request for each network and never waits for it.
  public void Tick(DateTime now){foreach(var s in seats.Values){var seat=s;if(!Ready(seat,now))continue;if(System.Threading.Interlocked.CompareExchange(ref seat.Busy,1,0)!=0)continue;Task.Run(()=>{try{Step(seat);}finally{System.Threading.Interlocked.Exchange(ref seat.Busy,0);}});}}
  // The public node of Solana refused transactions after some 10 to 20 in a row, even with 20 seconds between them (01/01/2027).
  internal static int Pace(string chain){return chain==Chains.Solana?SolanaSeconds:PaceSeconds;}
  internal bool One(string chain){var s=seats[chain];if(!Ready(s,utc()))return false;Step(s);return true;}
  bool Ready(Seat s,DateTime now){
   lock(gate){if(now<s.Next&&s.Next-now<TimeSpan.FromHours(1)||s.Now==null&&s.Queue.Count==0||s.Access.Net.Stopped!=null)return false;s.Next=now.AddSeconds(Pace(s.Chain));}
   // Only with what the normal work would leave: the priority of background has half of the places.
   return s.Nodes.Length>0&&SpareWeb.Now.Refusal(new WebAsk{Study=s.Access.Study,Chain=s.Chain,Url=s.Nodes[0].Url,Priority=StudyPriority.Background})==null;
  }
  static bool Later(NetResult r){return r.Fault==NetFault.Limited||r.Fault==NetFault.Busy;}
  void Step(Seat s){
   Case c;lock(gate){if(s.Now==null){s.Now=s.Queue.OrderByDescending(x=>x.Rank).ThenBy(x=>x.At).FirstOrDefault();if(s.Now==null)return;s.Queue.Remove(s.Now);s.Now.Work=(s.Chain==Chains.Solana?Solana(s.Access,s.Now):Ethereum(s.Access,s.Now)).GetEnumerator();}c=s.Now;}
   bool more=false;string error=null;try{more=c.Work.MoveNext();}catch(Exception e){error=e.GetType().Name;c.Cut=true;}var r=more?c.Work.Current:null;
   bool limited=r!=null&&Later(r);if(r!=null&&!r.Ok&&!limited)c.Cut=true;if(more&&!limited)return;
   // Limited by the source: nothing is asked for half an hour, or for two minutes when it is only our own quota, and then the same token goes on from where it was. The third time, it ends with what it has.
   var now=utc();if(limited)lock(gate){s.Sum.Rests++;s.Sum.Why=r.Why;s.Sum.Until=s.Next=now.AddMinutes(r.Fault==NetFault.Limited?RestMinutes:BusyMinutes);if(++c.Rests<RestsEach)return;c.Cut=true;}if(limited||error!=null)Blank(c,limited?"a fonte limitou as consultas":"falha interna: "+error,ReadingState.Failed);
   lock(gate){s.Now=null;if(c.Cut)s.Sum.Partial++;else s.Sum.Done++;seen[c.Key.ToString()]=now;if(seen.Count>3000)foreach(var old in seen.OrderBy(x=>x.Value).Take(1000).Select(x=>x.Key).ToArray())seen.Remove(old);if(error!=null)s.Sum.Why="falha interna: "+error;}
  }

  // ---- Writing. Each key is written once for each case, and the ones that the work did not reach say why.
  static readonly string[] sol={"migracao_curva","criador","criador_tokens_n","criador_migrados_n","criador_mercados_fracos_n","participantes_efetivos_n","participantes_maior_pct","volume_mesmas_carteiras_pct","criador_compra_inicial_pct","compradores_bloco_n","bundle_mesma_tx_n","bundle_pct","sniper_n","sniper_inicial_pct","insider_carteiras_n","financiador","financiador_comum_n"};
  static readonly string[] eth={"criador","criador_transacoes_n","criador_contratos_maliciosos_n","financiador","compradores_iniciais_n","compradores_iniciais_pct","compradores_novos_n","compradores_bloco_n","bundle_mesma_tx_n","bundle_grupos_n","bundle_pct","bundle_restante_pct","insider_carteiras_n","insider_pct","insider_pre_lancamento_n","insider_pre_lancamento_pct","sniper_n","sniper_inicial_pct","sniper_restante_pct","participantes_efetivos_n","participantes_maior_pct","volume_mesmas_carteiras_pct"};
  public static string[] Keys(string chain){return (string[])(chain==Chains.Solana?sol:eth).Clone();}
  void Say(Case c,StudyReading i){i.Rules=Rules;c.Told[i.Key]=true;Tell(c.Key,i);}
  void Blank(Case c,string why,ReadingState state,params string[] keys){foreach(var k in keys.Length>0?keys:Keys(c.Key.Chain))if(!c.Told.ContainsKey(k))Say(c,StudyReading.Missing(k,why,state,Name(c)));}
  static string Name(Case c){return Chains.Find(c.Key.Chain).Name;}
  void Put(Case c,string key,double? value,bool proven,long block,double? cover,string limits,string why=null,DateTime? at=null){
   if(!value.HasValue||double.IsNaN(value.Value)||double.IsInfinity(value.Value)||key.EndsWith("_pct",StringComparison.Ordinal)&&!(value>=0&&value<=100.000001)){Blank(c,why??"dado incompleto",ReadingState.Unknown,key);return;}
   Say(c,new StudyReading{Key=key,Value=value,State=proven&&block>0?ReadingState.Proven:ReadingState.Estimated,Trust=proven?Trust.Medium:Trust.Low,Source=Name(c),Block=block>0?(long?)block:null,BlockAt=at,Coverage=cover.HasValue?(double?)Math.Max(0,Math.Min(1,cover.Value)):null,Limits="Experimental: não aprova nem recusa. "+limits});
  }
  void Word(Case c,string key,string text,ReadingState state,long block,string source,string limits){Say(c,new StudyReading{Key=key,Text=text,State=state==ReadingState.Proven&&block<=0?ReadingState.Estimated:state,Trust=Trust.Medium,Source=source??Name(c),Block=block>0?(long?)block:null,Limits="Experimental: não aprova nem recusa. "+limits});}
  // Who made the volume of what was read: how many equal participants would give the same concentration, the biggest one, and what the same wallets bought and sold.
  void Volume(Case c,Dictionary<string,double[]> who,long block,double cover,string limits){
   string[] keys={"participantes_efetivos_n","participantes_maior_pct","volume_mesmas_carteiras_pct"};var all=who.Values.Where(x=>x[0]+x[1]>0).ToArray();if(all.Length<Participants.LeastPeople){Blank(c,"menos de "+Participants.LeastPeople+" participantes lidos",ReadingState.Unknown,keys);return;}double sum=all.Sum(x=>x[0]+x[1]);
   Put(c,keys[0],1/all.Sum(x=>Math.Pow((x[0]+x[1])/sum,2)),false,block,cover,limits+all.Length+" participantes lidos.");Put(c,keys[1],100*all.Max(x=>x[0]+x[1])/sum,false,block,cover,limits+"Parte do volume, em tokens, do maior participante.");
   Put(c,keys[2],100*all.Sum(x=>2*Math.Min(x[0],x[1]))/sum,false,block,cover,limits+"Volume que as mesmas carteiras compraram e venderam. Quem opera de verdade também faz isso, e várias carteiras de uma só pessoa não aparecem.");
  }

  // ---- Solana. Each yield is one request, and a transaction goes alone: the public node limits them by the piece, and five in one request were refused (01/2027).
  static Dictionary<string,object> D(params object[] kv){var d=new Dictionary<string,object>();for(int i=0;i+1<kv.Length;i+=2)d[(string)kv[i]]=kv[i+1];return d;}
  static ChainAsk Owned(string program,int at,string owner,int from,int length){return new ChainAsk{Method="getProgramAccounts",Args=new object[]{program,D("commitment","confirmed","encoding","base64","withContext",true,"dataSlice",D("offset",from,"length",length),"filters",new object[]{D("memcmp",D("offset",at,"bytes",owner))})}};}
  static ChainAsk Signed(string address,int limit,string before=null){var o=D("commitment","confirmed","limit",limit);if(before!=null)o["before"]=before;return new ChainAsk{Method="getSignaturesForAddress",Args=new object[]{address,o}};}
  static ChainAsk Trade(string signature){return new ChainAsk{Method="getTransaction",Args=new object[]{signature,D("commitment","confirmed","encoding","jsonParsed","maxSupportedTransactionVersion",1)}};}
  static bool Good(NetValues r){return r.Ok&&r.Errors.All(e=>e==null);}
  static object[] Signatures(NetValues r){if(!r.Ok||r.Errors[0]!=null||PublicApi.SolanaSignatures(r.Values[0])==null)return null;return SafeJson.A(r.Values[0]);}
  static string Sig(object row){return SafeJson.S(row,"signature");}static bool Done(object row){return SafeJson.V(row,"err")==null;}
  // Key and bytes of each account. Null = not readable.
  static List<KeyValuePair<string,byte[]>> Blobs(NetValues r,int length,out long slot){
   slot=0;if(!Good(r))return null;double? at=SafeJson.N(r.Values[0],"context","slot");var list=SafeJson.V(r.Values[0],"value");if(!(at>0)||!SafeJson.IsList(list))return null;slot=(long)at.Value;
   var all=SafeJson.A(list).Select(x=>new KeyValuePair<string,byte[]>(SafeJson.S(x,"pubkey"),SolText.Data(SafeJson.V(x,"account")))).ToList();return all.All(x=>x.Key!=""&&x.Value!=null&&x.Value.Length==length)?all:null;
  }
  IEnumerable<NetResult> Solana(SafetyAccess a,Case c){
   string mint=c.Key.Address,maker=c.Left.CoinCreator;var net=a.Net;long slot;NetValues r;
   Word(c,"migracao_curva",c.Left.Migrated==true?"mercado aberto pela migração do Pump.fun":"mercado criado fora da migração do Pump.fun",ReadingState.Proven,c.Left.Block,null,"Diz quem abriu este mercado, pelo endereço que só o programa do Pump.fun pode usar.");
   string curve=null;var derived=new HashSet<string>(SolText.Derived(SolanaSafety.Pump,Encoding.ASCII.GetBytes("bonding-curve"),Chains.Base58(mint)),StringComparer.Ordinal);
   if(maker==null)Blank(c,"o mercado não diz quem criou o token",ReadingState.Unknown,"criador","criador_tokens_n","criador_migrados_n","criador_mercados_fracos_n");
   else{
    Word(c,"criador",maker,ReadingState.Proven,c.Left.Block,null,"Carteira que recebe a parte do criador. Pode ser de um serviço que cria para outros.");
    r=net.Ask(new[]{Owned(SolanaSafety.Pump,49,maker,48,1)});yield return r;var curves=Blobs(r,1,out slot);if(curves==null)Blank(c,SafetyAccess.Why(r,0),ReadingState.Failed,"criador_tokens_n");
    else{curve=curves.Select(x=>x.Key).FirstOrDefault(derived.Contains);Put(c,"criador_tokens_n",curves.Count-(curve==null?0:1),true,slot,null,"Outros tokens criados pela mesma carteira no Pump.fun. Zero não prova que seja o primeiro: outra carteira não aparece.");}
    r=net.Ask(new[]{Owned(PumpPool.Program,211,maker,43,160)});yield return r;var pools=Blobs(r,160,out slot);
    if(pools==null)Blank(c,SafetyAccess.Why(r,0),ReadingState.Failed,"criador_migrados_n","criador_mercados_fracos_n");
    else{
     var mine=Chains.Base58(mint);var other=pools.Where(p=>!p.Value.Take(32).SequenceEqual(mine)).GroupBy(p=>Convert.ToBase64String(p.Value,0,32)).Select(g=>g.First()).ToArray();Put(c,"criador_migrados_n",other.Length,true,slot,null,"Outros tokens do mesmo criador que chegaram ao PumpSwap.");
     var wrapped=Chains.Base58(Chains.Find(Chains.Solana).Wrapped);var paid=other.Where(p=>p.Value.Skip(32).Take(32).SequenceEqual(wrapped)).Take(100).Select(p=>SolText.Encode(p.Value.Skip(128).ToArray())).ToArray();
     if(paid.Length==0)Blank(c,other.Length==0?"o criador não tem outro token migrado":"nenhum mercado anterior pago em SOL",ReadingState.Unknown,"criador_mercados_fracos_n");
     else{
      r=net.Ask(new[]{new ChainAsk{Method="getMultipleAccounts",Args=new object[]{paid,D("commitment","confirmed","encoding","jsonParsed")}}});yield return r;var rows=Good(r)?SafeJson.A(SafeJson.V(r.Values[0],"value")):new object[0];var left=rows.Select(x=>SafeJson.N(x,"data","parsed","info","tokenAmount","amount")/1e9).Where(x=>x>=0).ToArray();
      if(rows.Length!=paid.Length||left.Length==0)Blank(c,SafetyAccess.Why(r,0),ReadingState.Failed,"criador_mercados_fracos_n");else Put(c,"criador_mercados_fracos_n",left.Count(x=>x<ThinSol),false,(long)(SafeJson.N(r.Values[0],"context","slot")??0),(double)left.Length/other.Length,"Outros mercados do mesmo criador com menos de "+ThinSol+" SOL hoje. Um mercado antigo pode esvaziar sem golpe.");
     }
    }
   }

   // The newest trades of the market.
   r=net.Ask(new[]{Signed(c.Key.Pair,100)});yield return r;var list=Signatures(r);var deals=new List<SolDeal>();var take=list==null?new string[0]:list.Where(Done).Take(Sample).Select(Sig).ToArray();
   foreach(var t in take){for(int again=0;again<2;again++){r=net.Ask(new[]{Trade(t)});yield return r;if(!Later(r))break;}if(r.Ok)deals.AddRange(r.Values.Select(x=>SolDeal.Read(x,mint)).Where(x=>x!=null&&!x.Failed));}
   if(take.Length==0)Blank(c,list==null?SafetyAccess.Why(r,0):"nenhuma transação recente",list==null?ReadingState.Failed:ReadingState.Unknown,"participantes_efetivos_n","participantes_maior_pct","volume_mesmas_carteiras_pct");
   else{var who=new Dictionary<string,double[]>(StringComparer.Ordinal);foreach(var m in deals.Where(d=>d.Moves.ContainsKey(c.Key.Pair)).SelectMany(d=>d.Moves).Where(m=>m.Key!=c.Key.Pair&&m.Value!=0)){double[] x;if(!who.TryGetValue(m.Key,out x))who[m.Key]=x=new double[2];x[m.Value>0?0:1]+=Math.Abs(m.Value);}Volume(c,who,deals.Select(d=>d.Slot).DefaultIfEmpty(0).Max(),(double)deals.Count/take.Length,"Só as últimas "+take.Length+" transações do mercado. ");}

   // The first purchases, on the curve. A curve with too many transactions cannot be read back to its beginning with a free source.
   string[] early={"criador_compra_inicial_pct","compradores_bloco_n","bundle_mesma_tx_n","bundle_pct","sniper_n","sniper_inicial_pct","insider_carteiras_n"};
   if(curve==null)Blank(c,"a curva de lançamento não foi encontrada",ReadingState.Unknown,early);
   else{
    string before=null,why=null;var oldest=new List<object>();bool whole=false;for(int p=0;p<Pages&&!whole&&why==null;p++){r=net.Ask(new[]{Signed(curve,OnePage,before)});yield return r;var page=Signatures(r);if(page==null){why=SafetyAccess.Why(r,0);break;}whole=page.Length<OnePage;if(page.Length>0){before=Sig(page[page.Length-1]);oldest.AddRange(page);if(oldest.Count>First*3)oldest.RemoveRange(0,oldest.Count-First*3);}}
    if(why!=null||!whole)Blank(c,why??"a curva teve mais de "+Pages*OnePage+" transações, e o começo não foi lido",why!=null?ReadingState.Failed:ReadingState.Unknown,early);
    else{
     oldest.Reverse();take=oldest.Where(Done).Take(First).Select(Sig).ToArray();deals.Clear();int lost=0;foreach(var t in take){for(int again=0;again<2;again++){r=net.Ask(new[]{Trade(t)});yield return r;if(!Later(r))break;}if(!r.Ok){lost++;continue;}foreach(var x in r.Values){var d=SolDeal.Read(x,mint);if(d==null)lost++;else if(!d.Failed)deals.Add(d);}}
     if(lost>0||deals.Count==0)Blank(c,"parte das primeiras transações não foi lida",ReadingState.Failed,early);else Launch(c,deals,curve,maker,early);
    }
   }

   // Who sent the first coins to the creator and to the biggest wallets.
   var ask=new[]{maker}.Concat(c.Left.Largest.Take(Wallets)).Where(x=>x!=null).Distinct().ToArray();var payers=new Dictionary<string,string>(StringComparer.Ordinal);string no=null;
   foreach(var w in ask){
    r=net.Ask(new[]{Signed(w,OnePage)});yield return r;var page=Signatures(r);string bad=page==null?SafetyAccess.Why(r,0):page.Length==0?"a carteira não tem transações":page.Length>=OnePage?"a carteira tem transações demais para achar a primeira":null;
    if(bad==null){for(int again=0;again<2;again++){r=net.Ask(new[]{Trade(Sig(page[page.Length-1]))});yield return r;if(!Later(r))break;}var d=r.Ok&&r.Errors[0]==null?SolDeal.Read(r.Values[0],mint):null;string from=d==null?null:d.Payer(w);if(from==null)bad=d==null?SafetyAccess.Why(r,0):"a primeira transação não mostra quem enviou";else{payers[w]=from;if(w==maker)Word(c,"financiador",from,ReadingState.Proven,d.Slot,null,"Quem enviou os primeiros SOL ao criador. Uma corretora ou um serviço envia para muita gente.");}}
    if(w==maker)no=bad;
   }
   Blank(c,maker==null?"o mercado não diz quem criou o token":no??"não consultado",ReadingState.Unknown,"financiador");int most=payers.GroupBy(x=>x.Value).Select(g=>g.Count()).DefaultIfEmpty(0).Max();
   if(payers.Count<2)Blank(c,"menos de duas carteiras com a origem conhecida",ReadingState.Unknown,"financiador_comum_n");else Put(c,"financiador_comum_n",most<2?0:most,false,c.Left.Block,(double)payers.Count/ask.Length,"Carteiras, entre o criador e as "+Wallets+" maiores, que receberam os primeiros SOL da mesma origem. Uma corretora também liga estranhos.");
   Blank(c,"não consultado",ReadingState.NotAsked);
  }
  void Launch(Case c,List<SolDeal> deals,string curve,string maker,string[] keys){
   var born=deals[0];double supply=deals.Select(d=>{double x;return d.Moves.TryGetValue(curve,out x)?x:0;}).First();double given=born.Moves.Values.Sum();if(!(given>0)||!(supply>0)){Blank(c,"a criação do token não está entre as primeiras transações",ReadingState.Unknown,keys);return;} // at the creation, everything that exists appears in the balances
   Func<SolDeal,Dictionary<string,double>> buys=d=>d.Moves.ContainsKey(curve)&&(d==born||d.Moves[curve]<0)?d.Moves.Where(m=>m.Key!=curve&&m.Value>0).ToDictionary(m=>m.Key,m=>m.Value,StringComparer.Ordinal):new Dictionary<string,double>();double own=0,same=0,quick=0;var fast=new HashSet<string>(StringComparer.Ordinal);var joined=new HashSet<string>(StringComparer.Ordinal);var linked=new HashSet<string>(StringComparer.Ordinal);int multi=0;
   foreach(var d in deals){var b=buys(d);if(b.Count>1)multi++;foreach(var x in b){if(x.Key==maker){if(d.Slot==born.Slot)own+=x.Value;continue;}if(d.Slot==born.Slot){same+=x.Value;joined.Add(x.Key);}if(d.At.HasValue&&born.At.HasValue&&(d.At.Value-born.At.Value).TotalSeconds<=EarlySeconds){quick+=x.Value;fast.Add(x.Key);}}
    if(maker!=null&&!d.Moves.ContainsKey(curve)&&d.Moves.ContainsKey(maker)&&d.Moves[maker]<0)foreach(var x in d.Moves.Where(x=>x.Value>0))linked.Add(x.Key);}
   string seen="Só as primeiras "+deals.Count+" transações da curva. ";long at=born.Slot;int peak=deals.GroupBy(d=>d.Slot).Select(g=>g.SelectMany(d=>buys(d).Keys).Distinct().Count()).Max();
   Put(c,"criador_compra_inicial_pct",maker==null?(double?)null:100*own/given,true,at,1,"Parte da oferta que o criador comprou no bloco da criação.","o mercado não diz quem criou o token",born.At);Put(c,"compradores_bloco_n",peak,true,at,1,seen+"Máximo de compradores em um só bloco.",null,born.At);Put(c,"bundle_mesma_tx_n",multi,true,at,1,seen+"Transações que entregaram o token a duas ou mais carteiras.",null,born.At);
   Put(c,"bundle_pct",100*same/given,false,at,1,seen+"Comprado por "+joined.Count+" carteiras no bloco da criação, sem contar o criador. Comprar no mesmo bloco não prova que sejam a mesma pessoa.",null,born.At);Put(c,"sniper_n",fast.Count,false,at,1,seen+"Compraram em até "+EarlySeconds+" segundos da criação, sem contar o criador.",null,born.At);Put(c,"sniper_inicial_pct",100*quick/given,false,at,1,seen+"Parte da oferta comprada em até "+EarlySeconds+" segundos da criação.",null,born.At);
   Put(c,"insider_carteiras_n",maker==null?(double?)null:linked.Count,false,at,1,seen+"Carteiras que receberam o token direto do criador.","o mercado não diz quem criou o token",born.At);
  }

  // ---- Ethereum. The same study of wallets that BNB Chain has, with the events of the token since it was born.
  static string Hex(long n){return "0x"+n.ToString("x",CultureInfo.InvariantCulture);}
  IEnumerable<NetResult> Ethereum(SafetyAccess a,Case c){
   var net=a.Net;var left=c.Left;var l=left.Ledger;NetValues r;long block=left.Block;double? supply=left.Supply;string maker=left.Creator;
   if(maker==null)Blank(c,"a fonte não informou quem criou o token",ReadingState.Unknown,"criador","criador_transacoes_n","criador_contratos_maliciosos_n");
   else{
    Word(c,"criador",maker,ReadingState.Declared,0,SafetySources.GoPlus,"Carteira que criou o contrato. Pode ser de um serviço que cria para outros.");
    var j=a.Web("https://"+SafetySources.GoPlus+"/api/v1/address_security/"+maker+"?chain_id=1");yield return j;var made=j.Ok?SafeJson.N(j.Json,"result","number_of_malicious_contracts_created"):null;
    if(made>=0)Say(c,new StudyReading{Key="criador_contratos_maliciosos_n",Value=made,State=ReadingState.Declared,Trust=Trust.Low,Source=SafetySources.GoPlus,Limits="Experimental: não aprova nem recusa. Zero quer dizer que a fonte não conhece nenhum, e não que não exista."});else Blank(c,j.Ok?"a fonte não informou":SafetyAccess.Why(j),ReadingState.Failed,"criador_contratos_maliciosos_n");
   }
   Blank(c,"nenhuma fonte gratuita diz de onde veio o ETH do criador",ReadingState.NotAsked,"financiador");
   if(l==null){
    r=net.Ask(new[]{new ChainAsk{Method="eth_getBlockByNumber",Args=new object[]{"latest",false}}});yield return r;var h=r.Ok?PublicApi.SpareBlock(r.Values[0]):null;if(h==null){Blank(c,SafetyAccess.Why(r,0),ReadingState.Failed);yield break;}block=h.Number;long from=Math.Max(0,block-EthereumSafety.Window);
    r=net.Ask(new[]{new ChainAsk{Method="eth_call",Args=new object[]{D("to",c.Key.Address,"data","0x18160ddd"),Hex(block)}}});yield return r;supply=r.Ok&&r.Errors[0]==null?ChainWord.Number(r.Values[0]):null;
    r=net.Ask(new[]{new ChainAsk{Method="eth_getLogs",Args=new object[]{D("address",c.Key.Address,"fromBlock",Hex(from),"toBlock",Hex(block),"topics",new object[]{EvmLedger.Transfer})}}},true);yield return r;var rows=r.Ok&&r.Errors[0]==null?PublicApi.SpareLogs(r.Values[0],c.Key.Address,from,block):null;l=rows==null?null:EvmLedger.Read(rows);
    if(l==null||!(supply>0)||!l.Whole(supply.Value)){Blank(c,rows==null?SafetyAccess.Why(r,0):"o token é mais antigo que os eventos disponíveis, ou os saldos não seguem os eventos",rows==null?ReadingState.Failed:ReadingState.Unknown);yield break;}
   }
   var f=new ChainFacts{Token=c.Key.Address,Pair=left.Market??(PublicApi.IsAddress(c.Key.Pair)?c.Key.Pair:EthereumSafety.PoolsV4),Creator=maker??"",Pace=12,From=l.Rows.Min(x=>x.Block),To=block,Head=block,BalancesAt=block,Start=ChainStart.Launch,Whole=true,Supply=supply,Moves=l.Rows.Select(x=>new ChainMove{Tx=x.Tx,From=x.From,To=x.To,Block=x.Block,Index=x.Index,Amount=x.Units}).ToList()};
   var rough=ChainAnalysis.Build(f);if(rough.Missing!=null){Blank(c,rough.Missing,ReadingState.Unknown);yield break;}int size=Math.Max(1,Math.Min(20,net.Nodes[0].Batch));
   var txs=f.Moves.Where(m=>m.Block>=rough.StartBlock&&ChainAnalysis.Seconds(rough.StartBlock.Value,m.Block,f.Pace)<=ChainAnalysis.EarlySeconds&&MultiEvidence.AddressEquals(m.From,f.Pair)).Select(m=>m.Tx).Distinct().Take(40).ToArray();
   for(int i=0;i<txs.Length;i+=size){var part=txs.Skip(i).Take(size).ToArray();r=net.Ask(part.Select(ChainAsk.Transaction).ToArray());yield return r;if(r.Ok)for(int k=0;k<part.Length;k++){string from=Chains.Address(Chains.Ethereum,SafeJson.S(r.Values[k],"from"));if(r.Errors[k]==null&&from!=null)f.Signers[part[k]]=new ChainSigner{Tx=part[k],From=from,Nonce=ChainPlaces.Whole(SafeJson.V(r.Values[k],"nonce")),Paid=ChainPlaces.Quantity(SafeJson.V(r.Values[k],"value"))/1e18};}}
   var people=rough.Wallets.Where(w=>w.EarlyBought>0||w.Prelaunch>0).Select(w=>w.Address).Concat(f.Signers.Values.Select(x=>x.From)).Concat(maker==null?new string[0]:new[]{maker}).Distinct(StringComparer.OrdinalIgnoreCase).Take(size*2).ToArray();
   for(int i=0;i<people.Length;i+=size){var part=people.Skip(i).Take(size).ToArray();r=net.Ask(part.Select(x=>new ChainAsk{Method="eth_getCode",Args=new object[]{x,Hex(block)}}).ToArray());yield return r;if(r.Ok)for(int k=0;k<part.Length;k++){var wallet=r.Errors[k]!=null?null:EthereumSafety.Wallet(r.Values[k]);if(wallet.HasValue)f.Code[part[k]]=!wallet.Value;}}
   if(maker!=null){r=net.Ask(new[]{new ChainAsk{Method="eth_getTransactionCount",Args=new object[]{maker,Hex(block)}}});yield return r;var n=r.Ok&&r.Errors[0]==null?ChainPlaces.Whole(r.Values[0]):null;if(n.HasValue){f.Nonces[maker]=n.Value;Put(c,"criador_transacoes_n",n.Value,true,block,null,"Transações que o criador já enviou. Poucas não provam má-fé.");}else Blank(c,SafetyAccess.Why(r,0),ReadingState.Failed,"criador_transacoes_n");}
   Early(c,f,ChainAnalysis.Build(f),txs.Length);Blank(c,"não consultado",ReadingState.NotAsked);
  }
  void Early(Case c,ChainFacts f,ChainReport r,int asked){
   if(r.Missing!=null){Blank(c,r.Missing,ReadingState.Unknown);return;}long b=f.Head;double signed=r.EarlyTx==0?0:Math.Min(1,(double)r.SignersRead/r.EarlyTx);string clock="Segundos estimados por 12 s por bloco. ",who="Assinante lido em "+r.SignersRead+" de "+r.EarlyTx+" compras. Sem a origem do ETH, grupos ligados só por ela não aparecem. ",dark=signed==0?"assinantes não lidos":null;Func<double?,double?> look=v=>dark==null?v:null;
   Put(c,"compradores_iniciais_n",r.EarlyBuyers,true,b,1,clock+"Destinos distintos das compras do primeiro minuto.");Put(c,"compradores_iniciais_pct",r.EarlyPct,true,b,1,clock+"Parte da oferta comprada no primeiro minuto.");Put(c,"compradores_bloco_n",r.PeakBlockBuyers,true,b,1,"Máximo de compradores em um só bloco do primeiro minuto.");Put(c,"bundle_mesma_tx_n",r.MultiBuyerTx,true,b,1,"Transações que entregaram o token a duas ou mais carteiras.");
   Put(c,"compradores_novos_n",look(r.NewWallets),true,b,signed,who+"Compras de carteiras com até "+ChainAnalysis.NewNonce+" transações antes.",dark);var groups=r.Groups.Where(g=>g.EarlyBuyers>1).ToArray();Put(c,"bundle_grupos_n",look(groups.Length),false,b,signed,who+"Zero significa que nenhuma ligação foi encontrada, não que não exista.",dark);Put(c,"bundle_pct",look(r.BundlePct),false,b,signed,who+"Parte da oferta comprada pelos grupos no primeiro minuto.",dark);Put(c,"bundle_restante_pct",look(r.BundleHeldPct),false,b,signed,who+"Saldo dos grupos no bloco lido.",dark??"saldo de alguma carteira do grupo não foi lido");
   bool named=f.Creator!="";string nobody="criador não identificado",link="Só conta ligação demonstrada com o criador ou recebimento antes da primeira compra. ";Put(c,"insider_carteiras_n",named?(double?)r.Insiders.Count:null,false,b,1,link,nobody);Put(c,"insider_pct",r.InsiderHeldPct,false,b,1,link+"Saldo do criador somado ao das carteiras ligadas.",named?"saldo de alguma carteira ligada não foi lido":nobody);Put(c,"insider_pre_lancamento_n",named?(double?)r.PrelaunchWallets:null,false,b,1,"Carteiras que receberam o token antes da primeira compra, sem contar o criador.",nobody);Put(c,"insider_pre_lancamento_pct",named?r.PrelaunchPct:null,false,b,1,"Parte da oferta recebida antes da primeira compra, sem contar o criador.",nobody);
   string fast=clock+"Com blocos de 12 s, são os que compraram no bloco da primeira compra, sem contar o criador. ";Put(c,"sniper_n",r.Snipers,false,b,1,fast);Put(c,"sniper_inicial_pct",r.SniperPct,false,b,1,fast);Put(c,"sniper_restante_pct",r.SniperHeldPct,false,b,1,fast+"Do que compraram, o que ainda têm.","saldo de algum comprador não foi lido");
   foreach(var i in Participants.Of(r,b,1)){i.Source=Name(c);if(i.Limits!=null)i.Limits="Experimental: não aprova nem recusa. "+i.Limits;Say(c,i);}
  }
 }
}
