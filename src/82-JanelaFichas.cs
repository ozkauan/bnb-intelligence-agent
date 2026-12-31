using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // ---- Records of the closed positions of the wallet on the screen.
  Grid sheetList,sheetDetail;Label sheetNote;string sheetPick;bool sheetFilling;
  Control BuildSheets(){
   sheetList=G("Encerrada","Token","Líquido","Maior bruto","Pico em","Principal indício").Widths(85,75,65,75,60,130).Right(2,3,4);sheetList.Empty="Nenhuma posição encerrada nesta carteira.";sheetDetail=G("Dado","Valor","Natureza").Widths(150,300,80);sheetDetail.Fixed=true;sheetDetail.Empty="Escolha uma posição encerrada.";
   sheetList.SelectionChanged+=delegate{if(sheetFilling||sheetList.SelectedRows.Count==0||!sheetList.Focused)return;sheetPick=Convert.ToString(sheetList.SelectedRows[0].Tag);ShowSheet();};sheetNote=L("");sheetNote.MaximumSize=new Size(Theme.S(1000),0);
   var body=new Deck(false,8);body.Add(Frame(sheetList),1,320).Add(Frame(sheetDetail),1.5,420);return Stack(body,Strip(B("Investigar operação",OpenCaseSheet,Tone.Quiet,"search"),sheetNote));
  }
  List<TradeSheet> sheetRows=new List<TradeSheet>();
  void RenderSheets(){
   if(sheetList==null||!Showing("Portfólio")||portfolioPages==null||portfolioPages.Index!=5)return;sheetRows=SheetsOf(BookName()).OrderByDescending(s=>s.Closed.ToUniversalTime()).Take(500).ToList();
   sheetFilling=true;sheetList.Sync(sheetRows.Select(s=>{var c=MainCause(s);return new GridRow(s.Id,s.Closed.ToLocalTime().ToString("dd/MM HH:mm"),s.Symbol,Fmt.Change(s.NetPct),Fmt.Change(s.BestGross),s.BestGrossMin.HasValue?Fmt.Age(s.BestGrossMin):Fmt.None,c==null?"Nenhum":c.Name).Key(0,s.Closed.Ticks).Tint(2,Sign(s.NetPct)).Tint(3,Sign(s.BestGross)).Tint(5,c==null?Theme.Text3:c.Nature==Basis.Fact?Theme.Red:Theme.Amber).Tip(5,c==null?null:c.Text);}).ToArray());
   if(sheetRows.Count==0)sheetPick=null;else if(!sheetRows.Any(s=>s.Id==sheetPick))sheetPick=sheetRows[0].Id;sheetList.Mark(sheetPick);sheetFilling=false;ShowSheet();
   int waiting=sheetRows.Count(s=>!s.Complete),old=sheetRows.Count(s=>s.Rebuilt);
   sheetNote.Text=sheetsFault?"As fichas não estão sendo gravadas: "+sheetsIssue+". O histórico da carteira continua normal.":"Comprovado: registrado ou calculado com dados da operação. Hipótese: sinais que combinam com a causa, sem prova. Os picos vêm de leituras a cada 5 s, então um pico entre duas leituras não aparece."+(waiting>0?" "+waiting+(waiting==1?" ficha espera":" fichas esperam")+" as cotações depois da venda.":"")+(old>0?" "+old+(old==1?" operação é":" operações são")+" de antes da build 522 e têm só o que a carteira guardou.":"");
  }
  internal static Finding MainCause(TradeSheet s){var a=TradeCauses.Of(s);if(s.NetPct>0)a=a.Where(x=>x.Key=="saida").ToList();return a.FirstOrDefault(x=>x.Nature==Basis.Fact)??a.FirstOrDefault(x=>x.Nature==Basis.Hypothesis);}
  void ShowSheet(){sheetDetail.Sync(SheetRows(sheetRows.FirstOrDefault(s=>s.Id==sheetPick)));}
  internal static List<GridRow> SheetRows(TradeSheet s){
   var rows=new List<GridRow>();if(s==null)return rows;int n=0;
   Action<string,string,Basis> put=(label,value,nature)=>{bool none=string.IsNullOrEmpty(value)||value==Fmt.None;if(none)nature=Basis.Missing;var tint=nature==Basis.Hypothesis?Theme.Amber:nature==Basis.Fact?Theme.Text2:Theme.Text3;rows.Add(new GridRow(n++ +label,label,none?"não registrado":value,Finding.Label(nature)).Tint(0,Theme.Text2).Tint(2,tint).Tint(1,none?Theme.Text3:Theme.Text).Tip(1,none||value.Length<45?null:value));};
   Action<string,string> fact=(l,v)=>put(l,v,Basis.Fact);Func<string,double?,string> when=(v,m)=>v==Fmt.None?null:v+(m.HasValue?", "+Fmt.Age(m)+" depois da compra":"");Func<double?,Func<double?,string>,double?,string> pair=(a,show,b)=>!a.HasValue&&!b.HasValue?null:show(a)+" para "+show(b);
   fact("Resultado",s.NetPct.HasValue?Fmt.Signed(s.Net)+", "+Fmt.Change(s.NetPct)+" de "+Fmt.Money(s.Amount):s.Net.HasValue?Fmt.Signed(s.Net):null);fact("Período",s.Opened.ToLocalTime().ToString("dd/MM HH:mm:ss")+" a "+s.Closed.ToLocalTime().ToString("HH:mm:ss")+", "+Fmt.Age(s.Minutes)+(s.Partials>0?", "+s.Partials+(s.Partials==1?" venda parcial":" vendas parciais"):""));
   fact("Versão",(s.Engine??"Legado")+(s.Build==null?"":", encerrada na build "+s.Build)+(s.Profile==null?"":", perfil "+s.Profile));fact("Motivo da compra",s.BuyReason==null?null:(s.Strategy==null?"":Names.Label(s.Strategy)+". ")+Names.Human(s.BuyReason));fact("Motivo da venda",s.SellReason==null?null:Names.Human(s.SellReason));
   fact("Preço",pair(s.EntryPrice,Fmt.Price,s.ExitPrice));var f=s.Facts;
   if(f!=null){fact("Na entrada",("MC "+Fmt.Usd(f.MC)+", idade "+Fmt.Age(f.Age)+", oportunidade "+Fmt.Score(f.Score)+", risco "+Fmt.Score(f.Risk)));fact("Gráfico na entrada",(f.Structure??"sem gráfico recente")+", "+Fmt.Change(f.Change)+" em 5 min, volume 6 min sobre 6 min "+(f.VolumeRatio.HasValue?f.VolumeRatio.Value.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture):Fmt.None));fact("Distribuição na entrada","Top "+Fmt.Pct(f.Top)+", criador "+Fmt.Pct(f.Dev)+", "+Fmt.Count(f.Holders)+" holders");
    if(f.WatchPrice.HasValue)fact("Da observação à compra",Fmt.Price(f.WatchPrice)+" para "+Fmt.Price(s.EntryPrice)+", "+Fmt.Change((s.EntryPrice/f.WatchPrice-1)*100));if(f.Costs!=null&&f.Costs.BreakEven.HasValue)put("Alta para empatar","+"+Fmt.Pct(f.Costs.BreakEven,2)+", com a liquidez da entrada",Basis.Estimate);
    if(f.Rules!=null)put("Critérios em teste",f.Refused.Count==0?"Nenhum recusaria"+(f.Unknown.Count>0?", "+f.Unknown.Count+" sem dado":""):"Recusariam: "+string.Join(", ",ShadowRule.All.Where(r=>f.Refused.Contains(r.Key)).Select(r=>r.Name)),Basis.Estimate);}
   else put("Indicadores na entrada",null,Basis.Missing);
   fact("Maior valorização bruta",when(Fmt.Change(s.BestGross),s.BestGrossMin));put("Maior lucro líquido possível",when(Fmt.Change(s.BestNet),s.BestNetMin),Basis.Estimate);put("Maior prejuízo observado",when(Fmt.Change(s.WorstNet),s.WorstNetMin),Basis.Estimate);
   fact("Liquidez",s.EntryLiquidity.HasValue||s.ExitLiquidity.HasValue?Fmt.Usd(s.EntryLiquidity)+" para "+Fmt.Usd(s.ExitLiquidity)+(s.LowLiquidity.HasValue?", entre "+Fmt.Usd(s.LowLiquidity)+" e "+Fmt.Usd(s.HighLiquidity):""):null);fact("Volume 5 min",pair(s.EntryVolume,Fmt.Usd,s.ExitVolume));
   fact("Pressão compradora",f==null&&!s.ExitBuys.HasValue?null:(f==null?Fmt.None:Fmt.Count(f.Buys)+"/"+Fmt.Count(f.Sells))+" para "+Fmt.Count(s.ExitBuys)+"/"+Fmt.Count(s.ExitSells)+" compras e vendas em 5 min");if(s.SuspectMinutes>0)fact("Liquidez suspeita","por "+Fmt.Age(s.SuspectMinutes));
   if(f!=null&&f.Path.Count>1)fact("Trajetória",string.Join("   ",Pick(f.Path,6).Select(p=>Fmt.Age(p.M)+": "+Fmt.Change(p.P)+", liq "+Fmt.Usd(p.L)+", "+Fmt.Count(p.B)+"/"+Fmt.Count(p.S))));
   if(s.EntryCosts!=null&&s.ExitCosts!=null){var a=s.EntryCosts;var b=s.ExitCosts;fact("Custos",Exact(a.Total()+b.Total())+": gas "+Exact(a.Gas+b.Gas)+", DEX "+Exact(a.Fee+b.Fee)+", imposto "+Exact(a.Tax+b.Tax)+", desvio "+Exact(a.Slip+b.Slip)+", impacto "+Exact(a.Impact+b.Impact));}else fact("Custos",null);
   foreach(int h in TradeSheet.Horizons){AfterPoint p;bool has=s.After.TryGetValue(h.ToString(),out p);string label=h+" min depois da venda";if(!has)put(label,s.Rebuilt?null:"aguardando",Basis.Missing);else if(p.Change.HasValue)fact(label,"preço "+Fmt.Change(p.Change)+", liquidez "+Fmt.Usd(p.Liquidity)+(p.Held.HasValue?", mantida daria "+Fmt.Change(p.Held)+" líquido estimado":""));else if(p.Quality=="Sem cotação na janela")put(label,"sem cotação na janela",Basis.Missing);else fact(label,p.Quality);}
   foreach(var c in TradeCauses.Of(s))put(c.Name,c.Text,c.Nature);return rows;
  }
  static IEnumerable<PathPoint> Pick(List<PathPoint> a,int n){return a.Count<=n?a:Enumerable.Range(0,n).Select(i=>a[i*(a.Count-1)/(n-1)]);}
  void WriteSheets(string path){using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){w.WriteLine(SheetHeader);foreach(var name in books.Keys)foreach(var s in SheetsOf(name))w.WriteLine(string.Join(",",SheetCells(s,s.Complete?"Concluida":"Aguardando").Select(DiagnosticsLog.Cell)));}}

  // ---- Laboratory: what the rules under test would have changed.
  Grid ruleGrid;Label ruleNote;
  Control BuildRules(){ruleGrid=G("Critério em teste","Regra","Compras mantidas","Média mantidas","Compras recusadas","Média recusadas","Sem dado","Leitura").Widths(130,300,75,80,80,80,60,170).Right(2,3,4,5,6);ruleGrid.Fixed=true;ruleNote=L("");ruleNote.MaximumSize=new Size(Theme.S(1050),0);return Stack(Frame(ruleGrid),Strip(ruleNote));}
  static string RuleReading(RuleResult r){if(!r.Enough)return "Amostra insuficiente: "+ShadowRule.Sample+" por grupo";double gap=RuleResult.Mean(r.Kept).Value-RuleResult.Mean(r.Cut).Value;return gap>0?"Recusadas foram piores em "+Fmt.Pct(gap)+". Ainda não é prova":"Recusadas não foram piores. Não promover";}
  internal static List<GridRow> RuleRows(IEnumerable<TradeSheet> all){return RuleResult.Of(all).Select(r=>new GridRow(r.Rule.Key,r.Rule.Name,r.Rule.About,r.Kept.Length,Fmt.Change(RuleResult.Mean(r.Kept)),r.Cut.Length,Fmt.Change(RuleResult.Mean(r.Cut)),r.Unknown,RuleReading(r)).Tint(1,Theme.Text2).Tint(3,Sign(RuleResult.Mean(r.Kept))).Tint(5,Sign(RuleResult.Mean(r.Cut))).Tint(7,r.Enough?Theme.Text:Theme.Text3).Tip(1,r.Rule.About).Tip(7,RuleReading(r))).ToList();}
  void RenderRules(){ruleGrid.Sync(RuleRows(sheets));ruleNote.Text="Estes critérios só observam: o agente compra e vende igual com ou sem eles. Contam as compras automáticas encerradas do motor "+ObservationResearch.CurrentEngine+", de todas as carteiras, com as regras "+ShadowRule.Version+". O mesmo token pode aparecer em mais de uma carteira, então as amostras não são independentes. Nenhum critério vira filtro sem a sua decisão e uma nova versão do motor.";}
  void WriteRules(string path){using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){w.WriteLine("motor,regras,criterio,regra,mantidas,media_mantidas_pct,recusadas,media_recusadas_pct,sem_dado,amostra_minima");foreach(var r in RuleResult.Of(sheets))w.WriteLine(string.Join(",",new object[]{ObservationResearch.CurrentEngine,ShadowRule.Version,r.Rule.Key,r.Rule.About,r.Kept.Length,RuleResult.Mean(r.Kept),r.Cut.Length,RuleResult.Mean(r.Cut),r.Unknown,ShadowRule.Sample}.Select(DiagnosticsLog.Cell)));}}
 }
}
