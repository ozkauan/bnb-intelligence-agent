using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // One reading of an open position. Minutes since the purchase, price change and net result in percent.
 public sealed class PathPoint {public double M;public double? P,N,L,V,B,S;}
 // What was known when the position was opened. It never changes after the purchase.
 public sealed class EntryFacts {
  public string Rules,Config,Label,Structure,Variant;public double? Score,Risk,Narrative,MC,Age,Liquidity,Volume,Buys,Sells,Change,VolumeRatio,VolumeGrowth,Top,Dev,Holders,BuyTax,SellTax,WatchPrice,PlanPrice;public int Candles;
  public Viability Costs;public List<string> Refused=new List<string>(),Unknown=new List<string>();
  // At most 40 points: when full, every second one goes and the interval doubles. Peaks are kept apart, with every reading.
  public List<PathPoint> Path=new List<PathPoint>();public double Step=.5;
  public void Add(PathPoint p){if(Path.Count>0&&p.M-Path[Path.Count-1].M<Step)return;Path.Add(p);if(Path.Count<40)return;for(int i=Path.Count-2;i>0;i-=2)Path.RemoveAt(i);Step*=2;}
 }
 public sealed class AfterPoint {public string Quality;public double? Change,Held,Liquidity;public DateTime Seen;}
 // Record of a closed position. Fields without a reading stay null and are shown as unavailable.
 public sealed class TradeSheet {
  public string Id,Wallet,Address,Pair,Dex,Symbol,Engine,Build,Strategy,Profile,Narrative,BuyReason,SellReason;public DateTime Opened,Closed;public bool Drained,Rebuilt,Complete;
  public double Amount,Proceeds;public double? EntryPrice,ExitPrice,Net,NetPct;public CostSheet EntryCosts,ExitCosts;public EntryFacts Facts;public int Partials;
  public double? BestNet,WorstNet,BestGross,WorstGross,BestNetMin,BestGrossMin,WorstNetMin,EntryLiquidity,ExitLiquidity,LowLiquidity,HighLiquidity,EntryVolume,ExitVolume,ExitBuys,ExitSells,SuspectMinutes;public int? Readings;
  // To know the result of having kept the last part.
  public double LastQty,LastReceived,Gas,Fee,Slip;public double? SellTax;
  public Dictionary<string,AfterPoint> After=new Dictionary<string,AfterPoint>();
  public static readonly int[] Horizons={5,15,30,60};
  public static int Window(int h){return h<=15?2:5;}
  public double Minutes{get{return Math.Max(0,(Closed.ToUniversalTime()-Opened.ToUniversalTime()).TotalMinutes);}}
  public bool Due(DateTime now){return !Complete&&Horizons.Any(h=>!After.ContainsKey(h.ToString())&&now>=Closed.ToUniversalTime().AddMinutes(h)&&now<=Closed.ToUniversalTime().AddMinutes(h+Window(h)));}
  // One exact-pool quote inside the window of each horizon. empty = the source answered and the pool had no liquidity.
  public bool Advance(Token t,bool empty,DateTime now){
   if(Complete)return false;bool changed=false;var closed=Closed.ToUniversalTime();bool mine=t!=null&&string.Equals(t.Address,Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(Pair,Dex,t);
   foreach(int h in Horizons){
    string k=h.ToString();if(After.ContainsKey(k))continue;var from=closed.AddMinutes(h);var end=from.AddMinutes(Window(h));
    if(mine&&t.Seen>=from&&t.Seen<=end&&(empty||ObservationResearch.MarketQuote(t)&&!t.Frozen)){
     var p=new AfterPoint{Seen=t.Seen,Liquidity=t.Liquidity,Quality=empty?"Sem liquidez na fonte":"Cotação do mesmo pool"};
     if(!empty){if(ExitPrice>0)p.Change=(t.Price/ExitPrice-1)*100;if(Amount>0&&LastQty>0&&SellTax.HasValue)p.Held=((Proceeds-LastReceived+PaperMath.Sell(LastQty*t.Price.Value,Gas,Fee,Slip,SellTax,t.Liquidity,false))/Amount-1)*100;}
     After[k]=p;changed=true;
    }else if(now>end){After[k]=new AfterPoint{Quality="Sem cotação na janela"};changed=true;}
   }
   if(After.Count==Horizons.Length)Complete=changed=true;return changed;
  }
 }
 public enum Basis {Fact,Estimate,Hypothesis,NoSign,Missing}
 public sealed class Finding {
  public string Key,Name,Text;public Basis Nature;
  public static string Label(Basis n){switch(n){case Basis.Fact:return "Comprovado";case Basis.Estimate:return "Estimado";case Basis.Hypothesis:return "Hipótese";case Basis.NoSign:return "Sem indício";default:return "Indisponível";}}
 }
 // Possible causes of the result. A cause is only a fact when the numbers of the trade prove it; the rest is a hypothesis with the signs that support it.
 public static class TradeCauses {
  public const string Version="H1";
  static string C(double? v){return Fmt.Change(v);}
  public static List<Finding> Of(TradeSheet s){
   var list=new List<Finding>();Action<string,string,Basis,string> add=(k,n,x,t)=>list.Add(new Finding{Key=k,Name=n,Nature=x,Text=t});bool loss=s.NetPct<0;var f=s.Facts;
   // Costs: arithmetic, so it can be proven.
   if(s.EntryCosts==null||s.ExitCosts==null||!s.Net.HasValue)add("custo","Custo excessivo",Basis.Missing,"Os componentes do custo não foram registrados nesta operação.");
   else{double cost=s.EntryCosts.Total()+s.ExitCosts.Total(),gross=s.Net.Value+cost,pct=s.Amount>0?cost/s.Amount*100:0;
    if(loss&&gross>0)add("custo","Custo excessivo",Basis.Fact,"O preço deu ganho de "+Fmt.Money(gross)+" e os custos de "+Fmt.Money(cost)+" viraram prejuízo.");
    else if(pct>10)add("custo","Custo excessivo",Basis.Hypothesis,"Os custos levaram "+Fmt.Pct(pct)+" da entrada. Mesmo sem eles o resultado seria "+Fmt.Signed(gross)+".");
    else add("custo","Custo excessivo",Basis.NoSign,"Custos de "+Fmt.Pct(pct)+" da entrada.");}
   // Late entry: the price hardly rose after the purchase.
   if(!s.BestGross.HasValue||!(s.Readings>=3))add("atraso","Entrada atrasada",Basis.Missing,"Faltam leituras do preço enquanto a posição esteve aberta.");
   else if(loss&&s.BestGross<5){var signs=new List<string>{"a maior alta depois da compra foi "+C(s.BestGross)};if(f!=null&&f.Change>=20)signs.Add("o preço já tinha subido "+C(f.Change)+" em 5 min");if(f!=null&&f.WatchPrice>0&&s.EntryPrice<f.WatchPrice*.95)signs.Add("caiu "+C((s.EntryPrice/f.WatchPrice-1)*100)+" entre a observação e a compra");if(f!=null&&f.Refused.Contains("devolucao"))signs.Add("a alta anterior já tinha sido devolvida");add("atraso","Entrada atrasada",Basis.Hypothesis,Sentence(signs));}
   else add("atraso","Entrada atrasada",Basis.NoSign,"O preço chegou a "+C(s.BestGross)+" depois da compra.");
   // Momentum: buyers and volume at the entry and at the exit.
   double? before=f==null?null:Share(f.Buys,f.Sells),after=Share(s.ExitBuys,s.ExitSells);double? volume=f!=null&&f.Volume>0&&s.ExitVolume.HasValue?(s.ExitVolume/f.Volume-1)*100:null;
   if(!(before.HasValue&&after.HasValue)&&!volume.HasValue)add("momentum","Perda de momentum",Basis.Missing,"Sem compras, vendas e volume da entrada e da saída.");
   else{var signs=new List<string>();if(before-after>=15)signs.Add("as compras foram de "+Fmt.Pct(before,0)+" para "+Fmt.Pct(after,0)+" dos negócios");if(volume<=-50)signs.Add("o volume de 5 min mudou "+C(volume));
    if(signs.Count>0)add("momentum","Perda de momentum",Basis.Hypothesis,Sentence(signs));else add("momentum","Perda de momentum",Basis.NoSign,"Compras de "+Fmt.Pct(before,0)+" para "+Fmt.Pct(after,0)+", volume "+C(volume)+".");}
   // Early exit: only what happened later can tell.
   var held=s.After.Where(x=>x.Value.Held.HasValue).ToArray();
   if(held.Length==0||!s.NetPct.HasValue)add("saida","Saída antecipada",Basis.Missing,s.Complete||s.Rebuilt?"Não houve cotação do mesmo pool depois da venda.":"Aguardando as cotações de 5 a 60 min depois da venda.");
   else{var best=held.OrderByDescending(x=>x.Value.Held).First();double more=best.Value.Held.Value-s.NetPct.Value;string text="com a posição mantida, o resultado em "+best.Key+" min seria "+C(best.Value.Held)+" em vez de "+C(s.NetPct);
    if(more>=10)add("saida","Saída antecipada",Basis.Hypothesis,Sentence(new[]{text})+" Vender depois também poderia dar um preço pior.");else add("saida","Saída antecipada",Basis.NoSign,"Nas cotações disponíveis, manter a posição não daria 10 pontos a mais.");}
   // Liquidity: measured.
   var low=s.Drained?0:Least(s.LowLiquidity,s.ExitLiquidity);
   if(!(s.EntryLiquidity>0)||!low.HasValue)add("liquidez","Deterioração da liquidez",Basis.Missing,"Sem a liquidez da entrada ou da saída.");
   else{double change=(low.Value/s.EntryLiquidity.Value-1)*100;if(s.Drained)add("liquidez","Deterioração da liquidez",Basis.Fact,"A liquidez do pool acabou, com confirmação na BNB Chain.");else if(change<=-30)add("liquidez","Deterioração da liquidez",Basis.Fact,"A liquidez chegou a "+C(change)+" em relação à entrada, de "+Fmt.Usd(s.EntryLiquidity)+" para "+Fmt.Usd(low)+". A queda do preço também reduz esse valor.");else add("liquidez","Deterioração da liquidez",Basis.NoSign,"Menor liquidez vista: "+Fmt.Usd(low)+", "+C(change)+" em relação à entrada.");}
   return list;
  }
  static double? Least(double? a,double? b){return !a.HasValue?b:!b.HasValue?a:Math.Min(a.Value,b.Value);}
  static string Sentence(IEnumerable<string> parts){string s=string.Join(", ",parts);return s.Length==0?s:char.ToUpper(s[0],CultureInfo.InvariantCulture)+s.Substring(1)+".";}
  public static double? Share(double? buys,double? sells){return buys+sells>0?buys/(buys+sells)*100:null;}
 }

 public partial class MainForm {
  readonly List<TradeSheet> sheets=new List<TradeSheet>();bool sheetsFault;string sheetsIssue;const int SheetsShown=2000;
  // Closed records are appended to a file and never rewritten. Those still waiting for the later quotes are in a small one.
  string SheetsPath(){return Path.Combine(folder,"fichas-v522.ndjson");}
  string OpenSheetsPath(){return Path.Combine(folder,"fichas-abertas-v522.json");}
  static bool SheetValid(TradeSheet s){return s!=null&&!string.IsNullOrEmpty(s.Id)&&PublicApi.IsAddress(s.Address)&&s.After!=null&&(s.Facts==null||s.Facts.Refused!=null&&s.Facts.Unknown!=null&&s.Facts.Path!=null);}
  // A record that cannot be read never blocks the agent: the trade itself is in the wallet, and the screen rebuilds what it can from there.
  void LoadSheets(){
   try{
    int bad=0;var all=new Dictionary<string,TradeSheet>(StringComparer.Ordinal);
    if(File.Exists(SheetsPath()))foreach(var line in File.ReadLines(SheetsPath())){if(string.IsNullOrWhiteSpace(line))continue;TradeSheet s=null;try{s=js.Deserialize<TradeSheet>(line);}catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}if(SheetValid(s))all[s.Id]=s;else bad++;}
    var open=Recover(OpenSheetsPath(),"Fichas",text=>{var x=js.Deserialize<List<TradeSheet>>(text);if(x==null||x.Any(s=>!SheetValid(s)))throw new Exception("Fichas invalidas");return x;});
    if(open!=null)foreach(var s in open)if(!all.ContainsKey(s.Id))all[s.Id]=s;
    sheets.Clear();sheets.AddRange(all.Values.OrderBy(s=>s.Closed));TrimSheets();if(bad>0)Log("Fichas: "+bad+" linhas ilegiveis ignoradas");
   }catch(Exception e){SheetsFailed(e);}
  }
  void TrimSheets(){int extra=sheets.Count-SheetsShown;for(int i=0;i<sheets.Count&&extra>0;)if(sheets[i].Complete){sheets.RemoveAt(i);extra--;}else i++;}
  void SheetsFailed(Exception e){sheetsFault=true;sheetsIssue=e.Message;Log("Fichas das operacoes sem gravacao: "+e.Message);}
  void SaveOpenSheets(){if(sheetsFault)return;try{Atomic(OpenSheetsPath(),js.Serialize(sheets.Where(s=>!s.Complete).ToArray()));}catch(Exception e){SheetsFailed(e);}}
  void ArchiveSheet(TradeSheet s){if(sheetsFault)return;try{using(var f=new FileStream(SheetsPath(),FileMode.Append,FileAccess.Write,FileShare.Read)){var bytes=new UTF8Encoding(false).GetBytes("\n"+js.Serialize(s)+"\n");f.Write(bytes,0,bytes.Length);f.Flush(true);}}catch(Exception e){SheetsFailed(e);}}

  // ---- At the purchase
  void RecordFacts(Position p,Trade x,Token t){
   p.PositionId=x.PositionId=Guid.NewGuid().ToString("N");p.EntryNarrative=x.EntryNarrative=t.Narrative;var w=filling!=null&&filling.Address==t.Address?filling:null;var v=Viability.Of(t,p.InitialCost,(double)gas.Value,(double)fee.Value,(double)slip.Value,(double)autoTP.Value,(double)autoSL.Value);var c=new RuleCase{Token=t,V=v,WatchPrice=w==null?null:w.WatchPrice};
   p.Facts=new EntryFacts{Rules=ShadowRule.Version,Config=ReplayKey(),Label=t.Narrative,Structure=t.FreshChart?t.Structure:null,Variant=StudyRules.Explanation(t),Score=t.Opportunity,Risk=t.Risk,Narrative=t.NarrativeScore,MC=t.MC,Age=t.Age,Liquidity=t.Liquidity,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells,Change=t.Change,VolumeRatio=t.VolumeRatio,VolumeGrowth=t.VolumeGrowth,Top=t.EffectiveTop,Dev=t.KnownDev,Holders=t.Holders,BuyTax=t.EffectiveBuyTax,SellTax=t.EffectiveSellTax,WatchPrice=c.WatchPrice,PlanPrice=w==null?(double?)null:w.Price,Candles=t.CandleCount,Costs=v,Refused=c.Refused().ToList(),Unknown=c.Unknown().ToList()};
   LogViability(BookName(),t,"Compra",p.Strategy==null?"Compra manual":"Comprou",c.WatchPrice,v);
  }
  // ---- Every valid reading of the monitor
  static void Observe(Position p,double net,double? gross,Token t=null){
   var now=DateTime.UtcNow;p.Readings=(p.Readings??0)+1;if(!p.BestNet.HasValue||net>p.BestNet){p.BestNet=net;p.BestNetAt=now;}if(!p.WorstNet.HasValue||net<p.WorstNet){p.WorstNet=net;p.WorstNetAt=now;}
   if(gross.HasValue){if(!p.BestGross.HasValue||gross>p.BestGross){p.BestGross=gross;p.BestGrossAt=now;}if(!p.WorstGross.HasValue||gross<p.WorstGross)p.WorstGross=gross;}
   if(t==null)return;if(t.Liquidity.HasValue){p.LowLiquidity=Math.Min(p.LowLiquidity??double.MaxValue,t.Liquidity.Value);p.HighLiquidity=Math.Max(p.HighLiquidity??0,t.Liquidity.Value);}
   if(p.Facts!=null)p.Facts.Add(new PathPoint{M=Math.Round((now-p.Created.ToUniversalTime()).TotalMinutes,2),P=Round(gross),N=Round(net),L=Round(t.Liquidity),V=Round(t.Volume),B=t.Buys,S=t.Sells});
  }
  static double? Round(double? v){return v.HasValue?(double?)Math.Round(v.Value,2):null;}
  // ---- At the end
  void CloseSheet(Position p,Trade x,Token t,double qty,double received,bool drained){
   Func<DateTime?,double?> at=d=>d.HasValue?(double?)Math.Max(0,(d.Value.ToUniversalTime()-p.Created.ToUniversalTime()).TotalMinutes):null;bool live=!drained;
   var s=new TradeSheet{Id=p.PositionId??Guid.NewGuid().ToString("N"),Wallet=BookName(),Address=p.Address,Pair=string.IsNullOrEmpty(p.EntryPair)?t.Pair:p.EntryPair,Dex=string.IsNullOrEmpty(p.EntryDex)?t.Dex:p.EntryDex,Symbol=p.Symbol,Engine=p.Engine,Build=BuildNumber,Strategy=p.Strategy,Profile=p.EntryProfile,Narrative=p.EntryNarrative,BuyReason=p.Thesis,SellReason=x.Thesis,Opened=p.Created.ToUniversalTime(),Closed=DateTime.UtcNow,Drained=drained,
    Amount=p.InitialCost,Proceeds=p.Proceeds,EntryPrice=p.EntryPrice,ExitPrice=t.Price,Net=x.OutcomePnl,NetPct=p.InitialCost>0?x.OutcomePnl/p.InitialCost*100:null,EntryCosts=x.EntryCosts,ExitCosts=x.ExitCosts,Facts=p.Facts,Partials=p.Partial?book.History.AsEnumerable().Reverse().TakeWhile(h=>!(h.Side=="Compra virtual"&&h.Address==p.Address)).Count(h=>h.Address==p.Address)-1:0,
    BestNet=p.BestNet,WorstNet=p.WorstNet,BestGross=p.BestGross,WorstGross=p.WorstGross,BestNetMin=at(p.BestNetAt),BestGrossMin=at(p.BestGrossAt),WorstNetMin=at(p.WorstNetAt),EntryLiquidity=p.EntryLiquidity>0?(double?)p.EntryLiquidity:null,ExitLiquidity=drained?0:t.Liquidity,LowLiquidity=p.LowLiquidity,HighLiquidity=p.HighLiquidity,EntryVolume=p.EntryVolume,ExitVolume=live?t.Volume:null,ExitBuys=live?t.Buys:null,ExitSells=live?t.Sells:null,SuspectMinutes=p.SuspectMinutes,Readings=p.Readings,
    LastQty=qty,LastReceived=received,Gas=(double)gas.Value,Fee=(double)fee.Value,Slip=(double)slip.Value,SellTax=t.EffectiveSellTax};
   if(p.Suspicion!=null)s.SuspectMinutes=(s.SuspectMinutes??0)+(DateTime.UtcNow-p.Suspicion.Since.ToUniversalTime()).TotalMinutes;
   sheets.Add(s);TrimSheets();LogSheet(s,"Encerrada");SaveOpenSheets();
  }
  string[] SheetIds(DateTime now){return sheets.Where(s=>s.Due(now)).Select(s=>s.Address).Distinct(StringComparer.OrdinalIgnoreCase).Take(30).ToArray();}
  void AdvanceSheets(Dictionary<string,Token> exact,IEnumerable<Token> empty,DateTime now){
   var gone=empty.GroupBy(ObservationResearch.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);bool changed=false;
   foreach(var s in sheets.Where(s=>!s.Complete).ToArray()){string key=ObservationResearch.Key(s.Address,s.Pair,s.Dex);Token t;bool none=!exact.TryGetValue(key,out t)&&gone.TryGetValue(key,out t);if(!s.Advance(t,none,now))continue;changed=true;if(s.Complete){ArchiveSheet(s);LogSheet(s,"Concluida");}}
   if(changed){SaveOpenSheets();RenderSheets();}
  }
  const string SheetHeader="evento,id_posicao,carteira,motor,build,ca,par,token,estrategia,perfil,narrativa,abertura_utc,encerramento_utc,minutos,motivo_compra,motivo_venda,entrada_usd,recebido_usd,liquido_usd,liquido_pct,custo_total_usd,preco_entrada,preco_saida,maior_bruto_pct,maior_bruto_min,maior_liquido_pct,maior_liquido_min,pior_liquido_pct,pior_liquido_min,leituras,liq_entrada,liq_saida,liq_menor,liq_maior,vol_entrada,vol_saida,compras_entrada,vendas_entrada,compras_saida,vendas_saida,minutos_suspeita,depois_5_pct,depois_15_pct,depois_30_pct,depois_60_pct,mantida_5_pct,mantida_15_pct,mantida_30_pct,mantida_60_pct,qualidade_depois,regras_shadow,recusaria,hipoteses,versao_hipoteses,reconstruida";
  // The text of a manual purchase belongs to the person and stays out of the logs.
  static object[] SheetCells(TradeSheet s,string what){
   Func<int,AfterPoint> a=h=>{AfterPoint p;return s.After.TryGetValue(h.ToString(),out p)?p:new AfterPoint();};var f=s.Facts;
   return new object[]{what,s.Id,s.Wallet,s.Engine??"Legado",s.Build,s.Address,s.Pair,s.Symbol,s.Strategy??"Manual",s.Profile,s.Narrative,s.Opened,s.Closed,s.Minutes,s.Strategy==null?"":s.BuyReason,s.SellReason,s.Amount,s.Proceeds,s.Net,s.NetPct,s.EntryCosts==null||s.ExitCosts==null?(double?)null:s.EntryCosts.Total()+s.ExitCosts.Total(),s.EntryPrice,s.ExitPrice,s.BestGross,s.BestGrossMin,s.BestNet,s.BestNetMin,s.WorstNet,s.WorstNetMin,s.Readings,s.EntryLiquidity,s.ExitLiquidity,s.LowLiquidity,s.HighLiquidity,s.EntryVolume,s.ExitVolume,f==null?null:f.Buys,f==null?null:f.Sells,s.ExitBuys,s.ExitSells,s.SuspectMinutes,
    a(5).Change,a(15).Change,a(30).Change,a(60).Change,a(5).Held,a(15).Held,a(30).Held,a(60).Held,string.Join(" | ",TradeSheet.Horizons.Select(h=>h+": "+(a(h).Quality??"pendente"))),f==null?"":f.Rules,f==null?"":string.Join(" ",f.Refused),string.Join(" | ",TradeCauses.Of(s).Select(x=>x.Key+": "+Finding.Label(x.Nature))),TradeCauses.Version,s.Rebuilt};
  }
  void LogSheet(TradeSheet s,string what){DiagnosticsLog.Write("fichas",SheetHeader,SheetCells(s,what));}
  // Trades closed before build 522, or whose record was lost: only what the wallet kept. The rest is unavailable, never estimated.
  internal static TradeSheet Rebuild(string wallet,Trade sale,Trade buy){
   return new TradeSheet{Rebuilt=true,Id=sale.PositionId??wallet+"|"+sale.Address+"|"+sale.Time.Ticks,Wallet=wallet,Address=sale.Address,Pair=sale.Pair,Symbol=sale.Symbol,Engine=sale.Engine,Strategy=sale.Strategy,Profile=sale.EntryProfile,Narrative=sale.EntryNarrative,BuyReason=buy==null?null:buy.Thesis,SellReason=sale.Thesis,Closed=sale.Time.ToUniversalTime(),Opened=buy!=null?buy.Time.ToUniversalTime():sale.Time.ToUniversalTime().AddMinutes(-(sale.MinutesHeld??0)),
    Amount=buy==null?0:buy.Amount,Proceeds=buy==null?0:buy.Amount+(sale.OutcomePnl??0),EntryPrice=buy==null?null:buy.FillPrice,ExitPrice=sale.FillPrice,Net=sale.OutcomePnl,NetPct=buy!=null&&buy.Amount>0?sale.OutcomePnl/buy.Amount*100:null,EntryCosts=sale.EntryCosts,ExitCosts=sale.ExitCosts,BestNet=sale.BestNet,WorstNet=sale.WorstNet,BestGross=sale.BestGross,Complete=true};
  }
  internal List<TradeSheet> SheetsOf(string wallet){
   var known=sheets.Where(s=>s.Wallet==wallet).ToDictionary(s=>s.Id,StringComparer.Ordinal);var last=new Dictionary<string,Trade>(StringComparer.OrdinalIgnoreCase);var list=new List<TradeSheet>();
   foreach(var h in books[wallet].History){if(string.IsNullOrEmpty(h.Address))continue;if(h.Side=="Compra virtual"){last[h.Address]=h;continue;}if(!h.OutcomePnl.HasValue)continue;TradeSheet s;Trade buy;last.TryGetValue(h.Address,out buy);
    if(h.PositionId!=null&&known.TryGetValue(h.PositionId,out s))known.Remove(h.PositionId);else{s=h.PositionId!=null?null:known.Values.FirstOrDefault(x=>string.Equals(x.Address,h.Address,StringComparison.OrdinalIgnoreCase)&&Math.Abs((x.Closed.ToUniversalTime()-h.Time.ToUniversalTime()).TotalSeconds)<5);if(s!=null)known.Remove(s.Id);}
    list.Add(s??Rebuild(wallet,h,buy));}
   return list;
  }
 }
}
