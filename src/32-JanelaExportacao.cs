using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public partial class MainForm {
  void RunDiagnostics(){try{string report=Program.FailureTests();MessageBox.Show(report,"Diagnosticos V5");}catch(Exception e){MessageBox.Show(e.Message,"Falha de diagnostico");}}
  static string D(DateTime t){return t==DateTime.MinValue?"":t.ToUniversalTime().ToString("o",CultureInfo.InvariantCulture);}
  static string Raw(double? n){return n.HasValue?n.Value.ToString("R",CultureInfo.InvariantCulture):"";}
  IEnumerable<Observation> AllObservations(string name){return ObservationArchive.All(ArchivePath(name),books[name].Observations);}
  void ExportObservations(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-observacoes-todas-v60.csv"})if(d.ShowDialog()==DialogResult.OK){WriteObservations(d.FileName);Log("CSV exportado: todas as carteiras e arquivo local.");}}
  void WriteObservations(string path){
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){
    w.WriteLine("carteira,versao,data_utc,decisao_utc,token,ca,par,dex,fonte,cotacao_utc,setup,tipo,categoria,motivo,preco,liquidez,volume_5m,oportunidade,risco,narrativa,retorno_30m,qualidade_30m,cotacao_30m_utc,retorno_120m,qualidade_120m,cotacao_120m_utc,tipo_pool,auditoria_detalhe,preco_decisao,cotacao_decisao_utc,checagem_30m,preco_secundario_30m,secundaria_30m_utc,checagem_120m,preco_secundario_120m,secundaria_120m_utc,market_cap_usd,idade_pool_min");
    foreach(var item in books)foreach(var o in AllObservations(item.Key))w.WriteLine(string.Join(",",new[]{Csv(item.Key),Csv(o.Engine??"Legado"),Csv(D(o.Time)),Csv(D(o.DecisionTime)),Csv(o.Symbol),Csv(o.Address),Csv(o.Pair),Csv(o.Dex),Csv(o.Source),Csv(D(o.QuoteSeen)),Csv(o.Strategy),Csv(o.Kind??"Legado"),Csv(o.Category??ObservationResearch.Category(o.Reason)),Csv(o.Reason),Raw(o.Price),Raw(o.Liquidity),Raw(o.Volume),Raw(o.Opportunity),Raw(o.Risk),Raw(o.Narrative),Raw(o.Return30),Csv(ObservationResearch.State(o,30)),Csv(D(o.Evaluated30)),Raw(o.Return120),Csv(ObservationResearch.State(o,120)),Csv(D(o.Evaluated120)),Csv(o.PoolKind??PoolIdentity.Kind(o.Address,o.Pair,o.Dex,o.Liquidity)),Csv(o.SecurityDetail),Raw(o.DecisionPrice),Csv(D(o.DecisionQuoteSeen)),Csv(o.Cross30??((o.State30??"").StartsWith("Movimento extremo")?"Nao checado":"")),Raw(o.CrossPrice30),Csv(D(o.CrossSeen30)),Csv(o.Cross120??((o.State120??"").StartsWith("Movimento extremo")?"Nao checado":"")),Raw(o.CrossPrice120),Csv(D(o.CrossSeen120)),Raw(o.MarketCap),Raw(o.PoolAge)}));
   }
  }
  void ExportAllTrades(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-paper-todas-v60.csv"})if(d.ShowDialog()==DialogResult.OK)WriteAllTrades(d.FileName,false);}
  void WriteAllTrades(string path,bool redact){
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){w.WriteLine("carteira,versao,data_utc,token,ca,par,fonte,lado,valor_usd,pnl_usd,pnl_posicao_fechada,setup,tese,mc_entrada_usd,perfil_entrada");foreach(var item in books)foreach(var x in item.Value.History)w.WriteLine(string.Join(",",new[]{Csv(item.Key),Csv(x.Engine??"Legado"),Csv(D(x.Time)),Csv(x.Symbol),Csv(x.Address),Csv(x.Pair),Csv(x.QuoteSource),Csv(x.Side),Raw(x.Amount),Raw(x.Pnl),Raw(x.OutcomePnl),Csv(x.Strategy),Csv(redact?"":x.Thesis),Raw(x.EntryMC),Csv(x.EntryProfile)}));}
  }
  string[] McapRows(){
   var rows=new List<string[]>();foreach(var item in books){var trades=item.Value.History;foreach(var g in trades.GroupBy(t=>(t.Engine??"Legado")+"|"+PortfolioRules.Band(t.EntryMC))){
    var a=g.ToArray();var closed=a.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.OutcomePnl.Value).ToArray();var k=g.Key.Split('|');rows.Add(new[]{item.Key,k[0],k[1],a.Count(t=>t.Side=="Compra virtual").ToString(),closed.Length.ToString(),closed.Length==0?"":Raw(100.0*closed.Count(x=>x>0)/closed.Length),Raw(a.Sum(t=>t.Pnl??0)),closed.Length==0?"":Raw(closed.Average()),PaperMath.Factor(closed)});
   }}
   return rows.Select(r=>string.Join(",",r.Select(Csv))).ToArray();
  }
  void WriteMcap(string path){File.WriteAllLines(path,new[]{"carteira,versao,faixa_mc_entrada,compras,fechadas,win_pct,pnl_realizado_usd,expectativa_usd,profit_factor"}.Concat(McapRows()),new UTF8Encoding(true));}
  void ShowMcap(){using(var f=new Form{Text="Desempenho por faixa de market cap",Width=1000,Height=480,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=TextColor,Font=Font}){
    var report=G("Carteira","Versão","Faixa MC","Compras","Fechadas","Win %","PnL USD","Expect. USD","PF");
    foreach(var item in books)foreach(var g in item.Value.History.GroupBy(t=>(t.Engine??"Legado")+"|"+PortfolioRules.Band(t.EntryMC))){var a=g.ToArray();var closed=a.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.OutcomePnl.Value).ToArray();var k=g.Key.Split('|');report.Rows.Add(item.Key,k[0],k[1],a.Count(t=>t.Side=="Compra virtual"),closed.Length,closed.Length==0?"ND":P(100.0*closed.Count(x=>x>0)/closed.Length),USD(a.Sum(t=>t.Pnl??0)),closed.Length==0?"ND":USD(closed.Average()),PaperMath.Factor(closed));}
    f.Controls.Add(report);f.Controls.Add(Flow(L("MC na entrada; histórico antigo = ND. Sem operações fechadas não há estimativa válida.",9),B("Exportar CSV",delegate{using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-faixas-mc-v60.csv"})if(d.ShowDialog(f)==DialogResult.OK)WriteMcap(d.FileName);})));f.ShowDialog(this);
   }}
  void ExportSummary(){using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="bnb-resumo-todas-v60.csv"})if(d.ShowDialog()==DialogResult.OK)WriteSummary(d.FileName);}
  void WriteSummary(string path){
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){
    w.WriteLine("carteira,epoca,caixa_total_usd,abertas_total,compras,fechadas,acertos,pnl_realizado_usd,expectativa_usd,profit_factor,observacoes,total_30m_bruto,comparaveis_30m,extremos_30m,ordens_perdidas,comparaveis_120m,rejeitadas_30m_mais30pct");
    foreach(var item in books){var counts=new int[14];foreach(var o in AllObservations(item.Key)){for(int i=0;i<2;i++){if(i==0&&o.Engine!=ObservationResearch.CurrentEngine)continue;int j=i*7;counts[j]++;if(o.Return30.HasValue)counts[j+1]++;if(ObservationResearch.GoodState(ObservationResearch.State(o,30)))counts[j+2]++;if(ObservationResearch.State(o,30).StartsWith("Movimento extremo"))counts[j+3]++;if(o.Kind=="Ordem perdida")counts[j+4]++;if(ObservationResearch.GoodState(ObservationResearch.State(o,120)))counts[j+5]++;if(ObservationResearch.MissedRunner(o))counts[j+6]++;}}
     for(int i=0;i<2;i++){var ts=DashboardTrades(item.Value,i==0).ToArray();var outcomes=ts.Where(t=>t.OutcomePnl.HasValue).Select(t=>t.OutcomePnl.Value).ToArray();w.WriteLine(string.Join(",",new[]{Csv(item.Key),Csv(i==0?"V7.2":"Total"),Raw(item.Value.Cash),item.Value.Positions.Count.ToString(),ts.Count(t=>t.Side=="Compra virtual").ToString(),outcomes.Length.ToString(),outcomes.Count(x=>x>0).ToString(),Raw(ts.Sum(t=>t.Pnl??0)),outcomes.Length==0?"":Raw(outcomes.Average()),Csv(PaperMath.Factor(outcomes))}.Concat(counts.Skip(i*7).Take(7).Select(v=>v.ToString(CultureInfo.InvariantCulture)))));}
    }
   }
  }
 }
}
