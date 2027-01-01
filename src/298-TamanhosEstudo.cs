using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // How much of an order the costs take, by size of entry. Only a study: nothing here changes the entry of an agent, and no size is recommended.

 // One market that passed the filters of market, weighed once, in the first instant in which the cost of the network was known. Sides = one for each size, with the same quote and the same gas.
 public sealed class SizeCase {public int V=1;public string Id,Chain,Cohort,Address,Symbol,Route;public DateTime At;public double? Price,Liquidity,RealUsd,GasUsd,CoinUsd;public bool Taxed;public TwinSide[] Sides=new TwinSide[0];}
 // What the finished operations of the agent would have given with each size, in percent of the entry. Only the ones that every size can answer are here.
 public sealed class SizeEnd {public string Case;public DateTime At;public double[] Percent,Cost;} // Cost = of buying and selling at once, in the instant of the purchase. Not a number = not known
 public sealed class SizeSum {public string Chain,Cohort;public double Entry;public int All,Blind;public SizeEnd[] Ends=new SizeEnd[0];} // Blind = finished operations without an answer in some size
 public sealed class SizeView {public SizeCase[] Cases=new SizeCase[0];public SizeSum[] Sums=new SizeSum[0];public int Lost,Unreadable;public bool Full;public DateTime At;}

 public sealed class SizeBook {
  // The sizes that the person asked for, in dollars.
  public static readonly double[] Sizes={5,10,25,50,100,250,500};
  public const string FileName="mercados.ndjson";public const int Most=2000,Newest=200;
  readonly string path;readonly object gate=new object();readonly HashSet<string> seen=new HashSet<string>(StringComparer.Ordinal);Queue<DeskWeigh> waiting=new Queue<DeskWeigh>();readonly List<SizeCase> cases=new List<SizeCase>();SizeSum[] sums=new SizeSum[0];int lost,unreadable;bool full,loaded;volatile SizeView view=new SizeView();
  // An operation that ended never changes, so its answer is calculated once.
  readonly Dictionary<string,SizeEnd> known=new Dictionary<string,SizeEnd>(StringComparer.Ordinal);
  public SizeBook(string folder){path=Path.Combine(folder,FileName);}
  public SizeView View{get{return view;}}internal Tuple<int,int> Waiting{get{lock(gate)return Tuple.Create(waiting.Count,lost);}} // tests: how many wait, and how many had no room
  static string Key(string chain,AssetKey k){return chain+"|"+k;}
  // Called by the cycle. The first instant with a measured cost counts, and the same market is never counted twice.
  public void Hear(DeskWeigh w){
   if(w==null||w.Step!=DeskWeigh.Judged||w.Seen==null||w.Quote==null||!w.Quote.Usable||w.Rules==null||w.Charge==null||!w.Charge.Measured||w.ChargeAge>NetTrader.CostMinutes*60)return;
   lock(gate){if(!loaded||full||!seen.Add(Key(w.Chain,w.Seen.Key)))return;if(waiting.Count>=Most){lost++;return;}waiting.Enqueue(w);}
  }
  public static SizeCase Weigh(DeskWeigh w){
   var q=w.Quote;bool allowed=w.Safety!=null&&w.Safety.Allows(w.Seen.Key,w.At);double? depth,real;NetMath.Depth(q,out depth,out real);
   return new SizeCase{Id=Key(w.Chain,w.Seen.Key),Chain=w.Chain,Cohort=w.Cohort,Address=w.Seen.Key.Address,Symbol=q.Symbol,Route=TwinMath.Route(q),At=NetBook.Ms(w.At),Price=q.Price,Liquidity=NetFilter.Liquidity(q),RealUsd=real,GasUsd=w.Charge.SwapUsd,CoinUsd=w.Charge.CoinUsd,Taxed=allowed,
    Sides=Sizes.Select(usd=>{var r=w.Rules.Copy();r.Entry=usd;return TwinMath.Weigh(r,q,allowed?w.Safety.BuyTaxPct:null,allowed?w.Safety.SellTaxPct:null,w.Charge,w.ChargeAge);}).ToArray()};
  }
  // In the background. sources = the finished operations of each network, or null when it is not their turn.
  public void Step(IEnumerable<IIdeaSource> sources,DateTime now){
   if(!loaded){int bad;List<SizeCase> old;try{old=TwinFile.Read<SizeCase>(path,out bad);}catch(IOException){return;}lock(gate){foreach(var c in old.Where(c=>c.Id!=null&&c.Sides!=null&&c.Sides.Length==Sizes.Length))if(seen.Add(c.Id))cases.Add(c);unreadable+=bad;loaded=true;}}
   DeskWeigh[] told;lock(gate){told=waiting.ToArray();waiting.Clear();}
   foreach(var w in told){var c=Weigh(w);cases.Add(c);try{if(TwinFile.Full(path))lock(gate)full=true;else TwinFile.Append(path,c);}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;unreadable++;}}
   if(sources!=null)sums=sources.Select(s=>Sum(s,now)).Where(s=>s!=null).ToArray();int gone;lock(gate)gone=lost;view=new SizeView{Cases=cases.ToArray(),Sums=sums,Lost=gone,Unreadable=unreadable,Full=full,At=now};
  }
  SizeSum Sum(IIdeaSource source,DateTime now){
   var s=source.Settings();var desk=source.Desk();if(s==null||desk==null)return null;var all=source.Cases(now.AddDays(-IdeaRules.Deadline)).Where(c=>c.Chain==source.Chain&&c.Cohort==s.Cohort&&c.Entered&&c.Ended).OrderBy(c=>c.At).ThenBy(c=>c.Id,StringComparer.Ordinal).ToArray();if(all.Length>Newest)all=all.Skip(all.Length-Newest).ToArray();
   var ends=new List<SizeEnd>();foreach(var c in all){SizeEnd e;string id=source.Chain+"|"+c.Id;if(!known.TryGetValue(id,out e)){known[id]=e=End(c,s,desk);c.Path=null;}if(e!=null)ends.Add(e);}return new SizeSum{Chain=source.Chain,Cohort=s.Cohort,Entry=s.Amount,All=all.Length,Blind=all.Length-ends.Count,Ends=ends.ToArray()};
  }
  // The same quotes, with the exits of the rules in use. The order of the study is not supposed to move the price that came later, and that favours the big ones.
  public static SizeEnd End(IdeaCase c,IdeaSettings s,IdeaDesk desk){
   var e=new SizeEnd{Case=c.Id,At=c.At,Percent=new double[Sizes.Length],Cost=new double[Sizes.Length]};var first=c.Path.FirstOrDefault(p=>p.Ok&&p.Known>=c.Executed);
   for(int i=0;i<Sizes.Length;i++){var o=IdeaRun.Of(c,new IdeaChange{Kind=IdeaKind.Amount,Value=Sizes[i]},s,desk);if(o.State!=IdeaState.Closed&&!(o.State==IdeaState.Skipped&&o.Why.StartsWith("a compra não cobre",StringComparison.Ordinal)))return null;e.Percent[i]=o.State==IdeaState.Closed?o.Percent:double.NaN;
    double? got=first==null?null:desk.Tokens(c,first,Sizes[i],false),back=got>0?desk.Money(c,first,got.Value,first.SellTax,true,true,false):null;e.Cost[i]=back.HasValue?100*(1-back.Value/Sizes[i]):double.NaN;}return e;
  }
 }

 public static class AmountText {
  static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");static string N(double v,int d=1){return v.ToString("N"+d,Pt);}static string Pct(double? v){return v.HasValue?N(v.Value)+"%":Fmt.None;}static string Sign(double? v,int d=1){return v.HasValue?(v>0?"+":"")+N(v.Value,d):Fmt.None;}
  public const string Warning="Este estudo só compara. Ele não muda o valor das entradas e não recomenda um tamanho.";public const int Least=30;
  public sealed class Row {public string Chain;public double Usd;public int Markets,Weighed,Accepted,Ends;public double? Cost,Network,Impact,Result,Money;public bool InUse;}
  static double? Middle(IEnumerable<double> all){var a=all.Where(x=>!double.IsNaN(x)).ToArray();return a.Length==0?(double?)null:TwinText.Middle(a);}
  // BNB Chain keeps its own engine, which does not tell each candidate. There the cost comes from what the agent bought.
  public static List<Row> Rows(SizeView v){
   var rows=new List<Row>();foreach(var chain in new[]{Chains.Bsc}.Concat(StudiesP2.Networks)){
    var of=v.Cases.Where(c=>c.Chain==chain).ToArray();var s=v.Sums.FirstOrDefault(x=>x.Chain==chain);for(int i=0;i<SizeBook.Sizes.Length;i++){
     double usd=SizeBook.Sizes[i];int k=i;var r=new Row{Chain=chain,Usd=usd,InUse=s!=null&&Math.Abs(s.Entry-usd)<1e-9};var side=of.Select(c=>c.Sides[k]).ToArray();r.Markets=side.Length;r.Weighed=side.Count(x=>x.CostOk.HasValue);r.Accepted=side.Count(x=>x.CostOk==true);
     var priced=side.Where(x=>x.RoundTrip.HasValue).ToArray();r.Cost=Middle(priced.Select(x=>x.RoundTrip.Value));r.Network=Middle(priced.Select(x=>x.Network.Value/usd*100));r.Impact=Middle(priced.Select(x=>x.Impact.Value/usd*100));
     if(s!=null){if(of.Length==0)r.Cost=Middle(s.Ends.Select(e=>e.Cost[k]));var got=s.Ends.Where(e=>!double.IsNaN(e.Percent[k])).ToArray();r.Ends=got.Length;if(got.Length>0){r.Result=got.Average(e=>e.Percent[k]);r.Money=r.Result/100*usd;}}rows.Add(r);
    }}return rows;
  }
  public static string Accepted(Row r){return r.Weighed==0?Fmt.None:r.Accepted+" de "+r.Weighed;}
  public static string Result(Row r){return r.Result.HasValue?Sign(r.Result)+"% em "+r.Ends:Fmt.None;}
  public static string Cells(Row r,int i){return i==0?Pct(r.Cost):i==1?Pct(r.Network):i==2?Pct(r.Impact):i==3?Accepted(r):i==4?Result(r):Sign(r.Money,2);}
  public static string All(SizeView v){
   var b=new StringBuilder("Viabilidade por tamanho de entrada\r\n\r\n"+Warning+"\r\n");foreach(var g in Rows(v).GroupBy(r=>r.Chain)){
    string name=Chains.Find(g.Key).Name;var s=v.Sums.FirstOrDefault(x=>x.Chain==g.Key);int n=g.First().Markets;b.Append("\r\n"+name+"\r\n");if(n==0&&(s==null||s.Ends.Length==0)){b.Append("  Ainda sem mercados avaliados nem operações encerradas.\r\n");continue;}
    b.Append(n>0?"  Custo medido em "+n+(n==1?" mercado":" mercados")+", na primeira avaliação de cada um, antes do filtro de custo.\r\n":"  Custo calculado nas operações que o agente fez. Os mercados que ele recusou não entram, e isso favorece os tamanhos parecidos com o que está em uso.\r\n");
    b.Append("  Entrada | Ida e volta | Rede | Impacto | Custo aceito | Resultado médio | Em dólares\r\n");foreach(var r in g)b.Append("  US$ "+N(r.Usd,0)+(r.InUse?" (em uso)":"")+" | "+string.Join(" | ",Enumerable.Range(0,6).Select(i=>Cells(r,i)))+"\r\n");
    var priced=g.Where(r=>r.Cost.HasValue).ToArray();if(priced.Length>0){var low=priced.OrderBy(r=>r.Cost.Value).First();b.Append("  Menor custo mediano: US$ "+N(low.Usd,0)+"."+(low==priced[0]?" Daí para cima só cresce o impacto no pool.":low==priced[priced.Length-1]?" Abaixo dele a taxa fixa da rede pesa mais.":" Abaixo dele a taxa fixa da rede pesa mais; acima, o impacto no pool.")+"\r\n");}
    var real=v.Cases.Where(c=>c.Chain==g.Key&&c.RealUsd>0).Select(c=>c.RealUsd.Value).ToArray();if(real.Length>0){double mid=TwinText.Middle(real);b.Append("  Dinheiro retirável do pool, na mediana: US$ "+N(mid,0)+". Uma entrada de US$ 500 seria "+N(500/mid*100)+"% dele.\r\n");}
    if(s!=null){b.Append("  Resultado: "+s.Ends.Length+" de "+s.All+" operações encerradas desta coorte puderam ser refeitas em todos os tamanhos."+(s.Blind>0?" Nas outras faltaram cotações, e elas não contam.":"")+(s.Ends.Length<Least?" São poucas demais para comparar resultados.":"")+"\r\n");}
   }
   if(v.Lost>0)b.Append("\r\nAvisos perdidos: "+v.Lost+".\r\n");if(v.Unreadable>0)b.Append("\r\nLinhas que não puderam ser lidas ou gravadas: "+v.Unreadable+".\r\n");if(v.Full)b.Append("\r\nO registro chegou ao limite de tamanho e não guarda mercados novos.\r\n");
   return b.Append("\r\nComo ler: ida e volta é o que se perde comprando e vendendo na mesma hora, na mediana. Antes do laudo de segurança o imposto é desconhecido e fica fora da conta. O resultado usa as mesmas cotações e as saídas em vigor, e supõe que a ordem não mexe no preço que veio depois. Essa suposição favorece os tamanhos grandes, então o resultado deles é um teto.\r\n").ToString();
  }
 }
}
