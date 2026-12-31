using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // The execution study on the operations of the program. It reads what the wallets already wrote and adds what was measured after each order. It never writes in a wallet, in a quote or in a queue.

 // What was measured after one virtual order. Null = not measured, and Why says the reason.
 public sealed class ExecFill {
  public string Key,Wallet,Ca,Pair,Dex,Why,PoolWhy,Source;public bool Buy;public string At;public double Price;
  public double? Fill,After;            // first price known after the order would have entered in a block, and how many seconds later it arrived
  public ExecPool Pool;public long? Block;public double? PoolAfter;public double? CoinUsd,SwapUsd; // what the study of the networks knew at the time
  [ScriptIgnore] public DateTime Moment;[ScriptIgnore] public bool Asking,Asked;
  // The clock of a trade loses its fraction of a millisecond when the wallet is saved, so the key does not use it.
  public static string KeyOf(Trade t){return (string.IsNullOrEmpty(t.PositionId)?t.Address:t.PositionId)+"|"+(t.Side==Ledger.Purchase?"C":"V")+"|"+t.Time.ToUniversalTime().Ticks/TimeSpan.TicksPerMillisecond;}
 }

 // Reserves of a pool of BNB Chain in dollars, all from one block, through the spare access.
 public static class ExecReader {
  public const int Asks=7;const double Q96=79228162514264337593543950336d;
  public static ExecPool Read(AssetKey a,StudyPriority priority,out long? block,out DateTime? at,out string why){
   block=null;at=null;why=null;var p=PoolReader.Of(a,StudiesP1.FillsChain,priority);if(!p.Ok){why=p.Reason;return null;}
   var asks=new List<ChainAsk>{PoolReader.UnitAsk};if(p.Concentrated)asks.AddRange(new[]{ChainAsk.Call(p.Pair,"0x3850c7bd"),ChainAsk.Call(p.Pair,"0x1a686502"),ChainAsk.Call(p.Pair,"0xd0c93a7c"),ChainAsk.Call(p.Pair,"0xddca3f43"),ChainAsk.Call(p.Address,"0x70a08231"+ChainWord.Pad(p.Pair)),ChainAsk.Call(p.Quote,"0x70a08231"+ChainWord.Pad(p.Pair))});else asks.Add(ChainAsk.Call(p.Pair,"0x0902f1ac"));
   var r=SpareChain.Now.Read(new ChainRequest{Study=StudiesP1.FillsChain,Priority=priority,Asks=asks.ToArray()});if(!r.Ok){why=r.Why??"falha na consulta";return null;}
   block=r.Block;if(BlockPace.Timely(r.Stamp))at=r.Stamp.BlockAt;double? unit=PoolReader.Unit(p,PoolReader.At(r.Values,0));if(!(unit>0)){why="moeda do pool sem valor em dólar conhecido";return null;}
   var x=p.Concentrated?V3(p,r.Values,unit.Value):V2(p,r.Values,unit.Value,a);if(x==null)why="o pool não respondeu tudo o que o cálculo precisa";return x;
  }
  static ExecPool V2(PoolShape p,object[] v,double unit,AssetKey a){
   double? r0=ChainWord.Number(PoolReader.At(v,1),0),r1=ChainWord.Number(PoolReader.At(v,1),1);if(!r0.HasValue||!r1.HasValue)return null;double token=p.First?r0.Value:r1.Value,quote=p.First?r1.Value:r0.Value;
   return new ExecPool{Kind=AmmKind.ConstantProduct,Trust=PoolTrust.Read,Source="BNB Chain",Fee=(ExecRules.FeeOf(a.Chain,a.Dex,a.Pair)??.25)/100,Tokens=token/p.TokenUnit,Usd=quote/p.QuoteUnit*unit};
  }
  // Only the liquidity of the current step of the V3 is known. A trade that goes beyond it is marked, because the next steps were not read.
  static ExecPool V3(PoolShape p,object[] v,double unit){
   double? root=ChainWord.Number(PoolReader.At(v,1),0),depth=ChainWord.Number(PoolReader.At(v,2)),step=ChainWord.Signed(PoolReader.At(v,3)),fee=ChainWord.Number(PoolReader.At(v,4)),token=ChainWord.Number(PoolReader.At(v,5)),quote=ChainWord.Number(PoolReader.At(v,6));
   if(!(root>0)||!depth.HasValue||!(step>0)||!(fee<1000000)||!token.HasValue||!quote.HasValue)return null;
   double scale=Math.Sqrt(p.TokenUnit/p.QuoteUnit*unit),raw=root.Value/Q96,low=Math.Floor(2*Math.Log(raw)/Math.Log(1.0001)/step.Value)*step.Value;Func<double,double> at=t=>Math.Pow(1.0001,t/2);Func<double,double> mine=s=>(p.First?s:1/s)*scale;double a=mine(at(low)),b=mine(at(low+step.Value));
   return new ExecPool{Kind=AmmKind.Concentrated,Trust=PoolTrust.Read,Source="BNB Chain",Fee=fee.Value/1e6,Root=mine(raw),Depth=depth.Value*Math.Sqrt(unit/(p.TokenUnit*p.QuoteUnit)),Low=Math.Min(a,b),High=Math.Max(a,b),Tokens=token.Value/p.TokenUnit,Usd=quote.Value/p.QuoteUnit*unit};
  }
 }

 // One operation of a wallet with the two calculations. Hard = the same one with an expensive network and one lost attempt in each order.
 public sealed class ExecOp {
  public string Wallet,Position,Ca,Pair,Symbol;public DateTime Opened,Closed;public ExecResult Result,Hard;
  public bool Slipped; // the price rose more than the slippage that the agent admits, before the purchase entered. With that limit in the transaction, it would have been reverted
 }
 public sealed class ExecSummary {
  public int All,Known,Apart,Orders,Measured,Pools,Slipped,Beyond,OverBuy,OverSell;public double Spent,Engine,Net,Stays,Hard;public double[] Parts=new double[ExecAccount.Names.Length];public Dictionary<string,int> Why=new Dictionary<string,int>();
  public static ExecSummary Of(IEnumerable<ExecOp> ops){
   var s=new ExecSummary();foreach(var o in ops){s.All++;var r=o.Result;if(!r.Known){int n;s.Why.TryGetValue(r.Why,out n);s.Why[r.Why]=n+1;continue;}if(!r.Reconciled){s.Apart++;continue;}
    s.Known++;s.Orders+=r.Legs;s.Measured+=r.Measured;if(r.Trust==PoolTrust.Read)s.Pools++;if(o.Slipped)s.Slipped++;if(r.Beyond)s.Beyond++;s.OverBuy+=r.OverBuy;s.OverSell+=r.OverSell;s.Spent+=r.Spent;s.Engine+=r.Engine;s.Net+=r.Net;s.Stays+=r.Stays;s.Hard+=o.Hard.Net;for(int i=0;i<s.Parts.Length;i++)s.Parts[i]+=r.Parts[i].Usd;}
   return s;
  }
 }

 // Orders that waited in the queue and ended without a trade. The engine lets them go for free. Sent to the network, a purchase whose price rose beyond the slippage is reverted and pays its gas,
 // and one whose price fell would have been made. The wallet keeps only the recent ones, so this is never added to the result.
 public sealed class ExecLost {
  public int All,Rose,Fell;public double GasUsd;
  public static ExecLost Of(IEnumerable<Book> books){
   var r=new ExecLost();foreach(var b in books)foreach(var o in b.Observations){if(o.Kind!="Ordem perdida")continue;r.All++;if((o.Reason??"").IndexOf("Desvio acima da tolerancia",StringComparison.Ordinal)<0||!(o.Price>0)||!(o.DecisionPrice>0))continue;if(o.DecisionPrice>o.Price)r.Rose++;else r.Fell++;}
   r.GasUsd=r.Rose*ExecRules.For(Chains.Bsc).GasUsd;return r;
  }
 }

 public sealed class ExecStudy {
  // The first price that arrives later than this is no longer the price of that order.
  public const int Window=15,PoolWindow=30,Together=5,Kept=5000,Waiting=200;public const long Bytes=50L*1024*1024;public const string Files="medidas-*.ndjson";
  readonly object gate=new object();readonly List<ExecFill> waiting=new List<ExecFill>();readonly Dictionary<string,ExecFill> fills=new Dictionary<string,ExecFill>(StringComparer.Ordinal);readonly Queue<string> order=new Queue<string>();
  readonly string folder;public int Lost,Damaged,Orphans,Reads,Refused;public string Fault;
  public ExecStudy(string folder){this.folder=folder;}
  static double Delay{get{return ChainCosts.Find(Chains.Bsc).Delay.Base;}}
  public int Count{get{lock(gate)return fills.Count;}}public int Open{get{lock(gate)return waiting.Count;}}
  public ExecFill Of(string key){lock(gate){ExecFill f;return fills.TryGetValue(key,out f)?f:null;}}

  // A quote as it arrived. The object belongs to the program, which may change it later: only its judgement is read then.
  sealed class Heard {public Token T;public string Ca,Pair,Source;public double Price;public DateTime Seen;}const int MostHeard=2000;readonly List<Heard> heard=new List<Heard>();
  static bool Fits(ExecFill w,string ca,string pair,DateTime seen){double s=(seen-w.Moment).TotalSeconds;return !w.Fill.HasValue&&s>=Delay&&s<=Delay+Window&&string.Equals(w.Ca,ca,StringComparison.OrdinalIgnoreCase)&&string.Equals(w.Pair,pair,StringComparison.OrdinalIgnoreCase);}
  void Settle(){lock(gate){foreach(var h in heard)if(h.T.Photo==Photo.New)foreach(var w in waiting)if(Fits(w,h.Ca,h.Pair,h.Seen)){w.Fill=h.Price;w.After=(h.Seen-w.Moment).TotalSeconds;w.Source=h.Source;}heard.Clear();}}

  // Runs inside the engine: it only takes notes.
  public void Hear(Moment m){
   if(m.Kind==MomentKind.Quote){
    // The program tells the studies first and says only after it whether the quote is new. So the note is kept, and the quote is judged in Settle.
    var t=m.Token;if(t==null||!(t.Price>0))return;lock(gate)if(heard.Count<MostHeard&&waiting.Any(w=>Fits(w,t.Address,t.Pair,t.Seen)))heard.Add(new Heard{T=t,Ca=t.Address,Pair=t.Pair,Source=t.Source,Price=t.Price.Value,Seen=t.Seen});
    return;
   }
   if(m.Kind!=MomentKind.Entry&&m.Kind!=MomentKind.Exit||!PublicApi.IsAddress(m.Address)||!(m.Price>0))return;
   var f=new ExecFill{Wallet=m.Wallet,Ca=m.Address,Pair=m.Pair,Dex=m.Dex,Buy=m.Kind==MomentKind.Entry,Moment=m.At,At=History.Text(m.At),Price=m.Price.Value};var cost=MarketFeed.CostOf(Chains.Bsc);if(cost!=null&&m.At-cost.KnownAt<TimeSpan.FromDays(1)&&cost.KnownAt<=m.At){f.CoinUsd=cost.NativeUsd;f.SwapUsd=cost.SwapUsd;}
   lock(gate){if(waiting.Count>=Waiting){Lost++;return;}waiting.Add(f);}
  }
  // The next order whose pool can be read, after the time in which it would have entered in a block.
  public ExecFill NextPool(DateTime now){Settle();lock(gate){var f=waiting.FirstOrDefault(w=>!w.Asked&&(now-w.Moment).TotalSeconds>=Delay);if(f!=null)f.Asked=f.Asking=true;return f;}}
  // In a background task.
  public void ReadPool(ExecFill f){
   long? block=null;DateTime? at=null;string why;ExecPool p=null;
   try{var a=new AssetKey(f.Ca,f.Pair,f.Dex);p=ExecReader.Read(a,StudyPriority.Normal,out block,out at,out why);}catch(Exception e){why=e.GetType().Name;}
   lock(gate){
    f.Asking=false;f.Block=block;if(p==null){Refused++;f.PoolWhy=why;return;}if(!at.HasValue){Refused++;f.PoolWhy="bloco sem hora confiável";return;}
    double after=(at.Value-f.Moment).TotalSeconds;if(after<0||after>PoolWindow){Refused++;f.PoolWhy="reservas de outro momento";return;}Reads++;f.Pool=p;f.PoolAfter=after;
    if(p.Ok&&after>=Delay){f.Fill=p.Price;f.After=after;f.Source=p.Source;}
   }
  }
  public void Skip(ExecFill f,string why){lock(gate){f.Asking=false;f.PoolWhy=why;}}
  // Orders whose time is over. find = the trade that the wallet wrote for this order, or null.
  public List<KeyValuePair<ExecFill,Trade>> Close(DateTime now,Func<ExecFill,Trade> find,bool all=false){
   Settle();ExecFill[] done;lock(gate){done=waiting.Where(w=>all||!w.Asking&&(now-w.Moment).TotalSeconds>Delay+(w.Asked&&w.Pool==null&&w.PoolWhy==null?PoolWindow:Window)||now<w.Moment.AddMinutes(-1)).ToArray();foreach(var w in done)waiting.Remove(w);}
   var made=new List<KeyValuePair<ExecFill,Trade>>();if(done.Length==0)return made;var lines=new StringBuilder();var js=new JavaScriptSerializer();
   foreach(var f in done){var t=find(f);if(t==null){Orphans++;continue;}f.Key=ExecFill.KeyOf(t);if(!f.Fill.HasValue)f.Why=all?"o programa fechou antes da medida":"nenhum preço novo em "+(Delay+Window)+" s";Keep(f);lines.Append(js.Serialize(f)).Append('\n');made.Add(new KeyValuePair<ExecFill,Trade>(f,t));}
   if(lines.Length>0)try{Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"medidas-"+now.ToString("yyyyMM",CultureInfo.InvariantCulture)+".ndjson"),lines.ToString(),new UTF8Encoding(false));Fault=null;}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;Fault="medida não gravada: "+e.GetType().Name;}
   return made;
  }
  void Keep(ExecFill f){lock(gate){if(!fills.ContainsKey(f.Key))order.Enqueue(f.Key);fills[f.Key]=f;while(order.Count>Kept)fills.Remove(order.Dequeue());}}
  // Reads the newest files first and stops when it has enough. A line cut by a crash is ignored and counted.
  public void Load(){
   if(!Directory.Exists(folder))return;var js=new JavaScriptSerializer{MaxJsonLength=1000000};var read=new List<ExecFill>();var all=new DirectoryInfo(folder).GetFiles(Files).OrderByDescending(x=>x.Name,StringComparer.Ordinal).ToArray();long sum=0;
   for(int i=0;i<all.Length;i++){
    sum+=all[i].Length;if(i>0&&sum>Bytes){all[i].Delete();continue;}if(read.Count>=Kept)continue;var some=new List<ExecFill>();
    foreach(var l in File.ReadLines(all[i].FullName)){if(l.Length==0)continue;try{var f=js.Deserialize<ExecFill>(l);if(f==null||string.IsNullOrEmpty(f.Key)||!(f.Price>0))throw new FormatException();f.Moment=History.Time(f.At);some.Add(f);}catch(Exception){Damaged++;}}
    read.InsertRange(0,some);
   }
   foreach(var f in read)Keep(f);
  }

  // ---- The comparison. It is only a function of the wallets and of the measures, so it gives the same answer today and after a restart.
  static string Flow(Trade t){return (t.Address??"").ToLowerInvariant()+"|"+(t.Pair??"").ToLowerInvariant()+"|"+t.Side;}
  public List<ExecOp> Operations(IEnumerable<KeyValuePair<string,Book>> books){
   var all=books.ToArray();var beside=new Dictionary<string,List<KeyValuePair<string,Trade>>>(StringComparer.Ordinal);
   if(all.Length>1)foreach(var b in all)foreach(var t in b.Value.History){if(t.Costs==null)continue;string k=Flow(t);List<KeyValuePair<string,Trade>> l;if(!beside.TryGetValue(k,out l))beside[k]=l=new List<KeyValuePair<string,Trade>>();l.Add(new KeyValuePair<string,Trade>(b.Key,t));}
   var made=new List<ExecOp>();foreach(var b in all)foreach(var p in Ledger.Build(b.Value))if(p.Done)made.Add(One(b.Key,p,beside));return made;
  }
  ExecOp One(string wallet,LedgerPosition p,Dictionary<string,List<KeyValuePair<string,Trade>>> beside){
   var o=new ExecOp{Wallet=wallet,Position=p.Trades.Select(t=>t.PositionId).FirstOrDefault(x=>x!=null)??"",Ca=p.Address,Pair=p.Pair,Symbol=p.Symbol,Opened=p.Opened,Closed=p.Closed};string why=null;var legs=new List<ExecLeg>();double held=0;ExecFill first=null;string dex=null;
   if(p.NoEntry)why="a compra não está no histórico";else if(p.Trades.Any(t=>t.Costs==null))why="custos não registrados nesta operação";
   if(why==null)foreach(var t in p.Trades){
    bool buy=t.Side==Ledger.Purchase;var e=EngineOrder.Of(t.Costs,t.FillPrice,buy,t.Time.ToUniversalTime());if(e==null){why="ordem sem preço registrado";break;}var f=Of(ExecFill.KeyOf(t));if(f!=null)dex=dex??f.Dex;
    var l=new ExecLeg{Order=e};if(buy){held+=e.Recorded/e.Price;first=f;}else if(t.OutcomePnl.HasValue)l.Fraction=1;else{if(!(held>0)||!(e.Gross>0)){why="parte vendida desconhecida";break;}double q=e.Gross/e.Price;l.Fraction=Math.Min(1,q/held);held-=q;}
    if(f!=null){l.FillPrice=f.Fill;l.Pool=f.Pool;if(buy&&f.Fill>e.Price*(1+e.SlipPct/100))o.Slipped=true;}
    List<KeyValuePair<string,Trade>> same;if(beside.TryGetValue(Flow(t),out same))foreach(var x in same){double s=(t.Time.ToUniversalTime()-x.Value.Time.ToUniversalTime()).TotalSeconds;if(x.Key==wallet||s<0||s>Together||s==0&&string.CompareOrdinal(x.Key,wallet)>0)continue;if(buy){l.AheadUsd+=x.Value.Amount;l.AheadOrders++;}else if(x.Value.FillPrice>0){l.AheadTokens+=x.Value.Costs.Gross/x.Value.FillPrice.Value;l.AheadOrders++;}}
    legs.Add(l);
   }
   string id=o.Position!=""?o.Position:p.Key;if(why!=null){o.Result=o.Hard=new ExecResult{Id=id,Why=why,Recorded=p.Registered,Legs=p.Trades.Count};return o;}
   Func<int,ExecRules> rules=level=>{var r=ExecRules.For(Chains.Bsc,ExecRules.FeeOf(Chains.Bsc,dex,p.Pair));r.Curve=ExecRules.IsCurve(dex,p.Pair);r.GasLevel=level;if(first!=null){r.CoinUsd=first.CoinUsd;r.SwapUsd=first.SwapUsd;}return r;};
   o.Result=ExecAccount.Compare(legs,rules(0),p.Registered,id);foreach(var l in legs)l.Failed=1;o.Hard=ExecAccount.Compare(legs,rules(1),p.Registered,id);return o;
  }

  // The columns that end in _usd are the two results and the parts of the difference, and the parts add up to it. The bounds have other endings, because they are not parts.
  public static readonly string Header="id_posicao,carteira,ca,par,cenario,resultado_motor_usd,resultado_simulado_usd,gas_autorizacao_deposito_usd,taxas_usd,preco_na_execucao_usd,base_do_imposto_usd,impacto_usd,ordens_juntas_usd,falhas_usd,entrada_em_dolar,limite_se_o_impacto_ficar,limite_com_rede_cheia,abertura_utc,encerramento_utc,ordens,ordens_com_preco_medido,reservas,fora_da_faixa_v3,passou_do_desvio,confere_com_a_carteira,motivo_ausencia,regras,ordens_alem_do_desvio";
  public static object[] Cells(ExecOp o){
   var r=o.Result;bool k=r.Known;Func<double,object> n=v=>k?(object)Math.Round(v,6):null;
   return new object[]{o.Position,o.Wallet,o.Ca,o.Pair,"base",n(r.Engine),n(r.Net)}.Concat(Enumerable.Range(0,ExecAccount.Names.Length).Select(i=>k?n(r.Parts[i].Usd):null)).Concat(new object[]{n(r.Spent),n(r.Stays),n(o.Hard.Net),o.Opened,o.Closed,r.Legs,k?(object)r.Measured:null,k?TrustName(r.Trust):null,k?(object)r.Beyond:null,k?(object)o.Slipped:null,k?(object)r.Reconciled:null,r.Why,ExecRules.Version,k?(object)(r.OverBuy+r.OverSell):null}).ToArray();
  }
  public static string TrustName(PoolTrust t){return t==PoolTrust.Read?"lidas na cadeia":t==PoolTrust.Derived?"fórmula V2 sobre a liquidez da fonte":t==PoolTrust.Assumed?"formato suposto, liquidez da fonte":"desconhecidas";}
 }
 // For the other studies. Null = no operation with this number, or the study is off. The result only exists after the end of the position: it is an outcome, never something known at the entry.
 public static class ExecBook {public static Func<string,ExecOp> Of=position=>null;}
}
