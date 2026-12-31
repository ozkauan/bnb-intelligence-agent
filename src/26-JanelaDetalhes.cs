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
  static string Number(double? v){return v.HasValue?v.Value.ToString("F0"):"ND";}
  string NewsMatches(Token t){
   var words=new[]{t.Symbol,t.Name}.Where(x=>!string.IsNullOrWhiteSpace(x)&&x.Length>=4&&x.Length<=60).Distinct().ToArray();
   var matches=newsHeadlines.Where(h=>words.Any(w=>Regex.IsMatch(h,@"(?<![\p{L}\p{N}])"+Regex.Escape(w)+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase))).Take(3).ToArray();
   return matches.Length==0?"nenhuma nos titulos consultados":string.Join(" | ",matches);
  }
  void UpdateNarratives(){
   foreach(var t in tokens.Values)t.NarrativeScore=null;
   var groups=tokens.Values.Where(t=>Fresh(t)&&t.ManualSource==null&&!string.IsNullOrWhiteSpace(t.Narrative)&&t.Narrative!="Nao classificado"&&t.Volume.HasValue).GroupBy(t=>t.Narrative).ToArray();
   double total=groups.Sum(g=>g.Sum(t=>Math.Max(0,t.Volume.Value)));
   if(total<=0)return;
   foreach(var g in groups){double groupVol=g.Sum(t=>Math.Max(0,t.Volume.Value));foreach(var t in g){
    double share=groupVol/total,activity=Math.Min(1,Math.Max(0,t.Volume.Value)/10000);
    double growth=t.VolumeGrowth.HasValue?Math.Min(1,Math.Max(0,t.VolumeGrowth.Value)/100):0;
    t.NarrativeScore=Math.Round(40*Math.Min(1,share/.5)+35*activity+15*growth+10*Math.Min(1,g.Count()/5.0));
   }}
  }
  string ReplayKey(){return ObservationResearch.CurrentEngine+"|profiles-v2|"+string.Join(",",StrategyNames.Select(k=>DurationFor(k).ToString(CultureInfo.InvariantCulture)))+"|"+limits.Key()+"|"+string.Join("|",new[]{amount.Value,fee.Value,gas.Value,slip.Value,autoScore.Value,autoTP.Value,autoSL.Value,autoMax.Value,agentLiq.Value,agentVol.Value,agentTop.Value,agentDev.Value,exposure.Value,ddLimit.Value,dailyLoss.Value,lossStreak.Value,trailGap.Value,dynamicExit.Checked?1m:0m}.Select(v=>v.ToString(CultureInfo.InvariantCulture)))+EngineLab.Suffix;}
  string StrategyKey(){return ReplayKey()+"|perfil="+(overrideMode??(portfolioView==null?"ND":Convert.ToString(portfolioView.SelectedItem)));}
  string Cohort(Token t){if(!t.Risk.HasValue||!Fresh(t)||agentLiq==null)return null;return StrategyKey()+"|S"+Strategy(t)+"|O"+((int)t.Opportunity/20)+"|R"+((int)t.Risk.Value/20);}
  public static CalibrationStats Stats(Book b,string key){var trades=string.IsNullOrEmpty(key)?new Trade[0]:b.History.Where(x=>x.CalibrationKey==key&&x.OutcomeWin.HasValue).ToArray();return new CalibrationStats{N=trades.Length,Wins=trades.Count(x=>x.OutcomeWin==true)};}
  static string Confidence(Token t,CalibrationStats c){return !t.Risk.HasValue?"ND":c.Display;}
  string CalibrationDetail(Token t){var c=Stats(book,Cohort(t));return c.N<20?"Amostra insuficiente: "+c.N+" fechamentos comparaveis; minimo 20.":"Acertos observados "+c.Wins+"/"+c.N+" ("+c.Rate.ToString("F1")+"%); limite inferior Wilson 95%: "+c.Lower.ToString("F1")+"%. Historico simulado, nao probabilidade futura.";}
  static string Flag(int? x){return x==1?"Sinalizado":x==0?"Nao sinalizado":"Nao verificado";}
  double? ParsePercent(string value){if(string.IsNullOrWhiteSpace(value))return null;double x;if(!double.TryParse(value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out x)||double.IsNaN(x)||x<0||x>100)throw new Exception("Percentual invalido (0 a 100).");return x;}
  void Manual(){if(selected==null)return;var b=ParsePercent(bundle.Text);var i=ParsePercent(insider.Text);selected.Bundle=b;selected.Insider=i;selected.ManualSource="Usuario (nao verificado)";if(manualNarrative.Text.Trim().Length>0)selected.Narrative=manualNarrative.Text.Trim();RenderGrid();ShowDetail();Notify("Dados manuais salvos","check",Theme.Green,false);Log("Metadados manuais registrados para "+selected.Symbol);}
  double NetBuy(Token t,double a){return PaperMath.Buy(a,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveBuyTax,t.Liquidity);}
  double NetSell(Position p,Token t,double fraction){return PaperMath.Sell(p.Qty*fraction*t.Price.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveSellTax,t.Liquidity,t.EffectiveHoney==1||t.CannotSell==1);}
  void ShowQuote(){
   if(selection==null||quote==null||amount==null)return;if(selected==null||!selected.Price.HasValue){selection.Text="Escolha um token no Pulse ou com Ctrl+K";quote.Text="Sem cotação";return;}
   selection.Text=selected.Symbol+"   MC "+Fmt.Usd(selected.MC);double a=(double)amount.Value;if(selected.EffectiveBuyTax==null||selected.EffectiveSellTax==null){quote.Text="Imposto não verificado: sem estimativa. A ordem manual consulta o contrato antes de comprar."+(Fresh(selected)?"":" Cotação antiga.");return;}
   var net=NetBuy(selected,a);quote.Text="Valor depois da compra, com impacto estimado: "+Fmt.Money(net)+". Saída imediata estimada: "+Fmt.Money(NetSell(new Position{Qty=net/selected.Price.Value},selected,1))+"."+(Fresh(selected)?"":" Cotação antiga.");var c=CostsBefore(selected);if(c.Total.HasValue)quote.Text+="\nCusto de ida e volta: "+Fmt.Money(c.Total)+" ("+Fmt.Pct(c.Total/a*100,2)+"). Alta para empatar: "+(c.BreakEven.HasValue?Fmt.Pct(c.BreakEven,2):Fmt.None)+". Detalhes em Portfólio, Custos.";
  }
 }
}
