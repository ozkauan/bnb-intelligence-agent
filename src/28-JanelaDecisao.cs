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
  string Strategy(Token t){
   if(strategyMode==null)return null;
   string mode=overrideMode??Convert.ToString(strategyMode.SelectedItem);
   bool migrated=t.FreshMigration&&t.Migrated==true;
   bool newpool=t.Age.HasValue&&t.Age<=60;
   bool momentum=StudyRules.Up(t)&&t.VolumeRatio>=1;
   bool narrative=t.ManualSource==null&&t.NarrativeScore>=65&&t.VolumeGrowth>0;
   if(mode=="Migrated Four.meme")return migrated?"Migrated Four.meme":null;
   if(mode=="New Pool")return newpool?"New Pool":null;
   if(mode=="Momentum")return momentum?"Momentum":null;
   if(mode=="Narrativa")return narrative?"Narrativa":null;
   if(migrated&&momentum)return "Migrated Four.meme";if(narrative)return "Narrativa";if(momentum)return "Momentum";if(newpool)return "New Pool";return null;
  }
  bool DailyHalt(){
   double pnl=book.History.Where(h=>h.Time.ToLocalTime().Date==DateTime.Now.Date&&h.Pnl.HasValue).Sum(h=>h.Pnl.Value);
   int streak=0;foreach(var x in book.History.AsEnumerable().Reverse().Where(h=>h.OutcomePnl.HasValue&&h.Time.ToLocalTime().Date==DateTime.Now.Date)){if(x.OutcomePnl.Value>=0)break;streak++;}
   return pnl+OpenLoss()<=-(double)dailyLoss.Value||streak>=(int)lossStreak.Value;
  }
  PaperProfile ActiveProfile(Token t=null){string n=overrideMode??ChosenMode();return n==PortfolioRules.Shared&&t!=null?(limits.Best(t)??PaperProfile.All[2]):PaperProfile.Find(n)??PaperProfile.All[2];}
  string ProfileGate(PaperProfile p,Token t){return p.MarketGate(t)??limits.Profiles[p.Name].Gate(t);}
  string EntryProfile(Token t){return ActiveProfile(t).Name;}
  string MarketPrefilter(Token t){return (overrideMode??ChosenMode())==PortfolioRules.Shared?(limits.Best(t)!=null?null:"Nenhum perfil: "+(ProfileGate(ActiveProfile(t),t)??"limites")):ProfileGate(ActiveProfile(t),t);}
  bool AnyProfileMarket(Token t){return PaperProfile.All.Any(p=>(ChosenMode()==PortfolioRules.Shared||ChosenMode()==PortfolioRules.Lab||ChosenMode()==p.Name)&&ProfileGate(p,t)==null);}
  // Every contract that passed the other sources is checked on chain, again before the 5 min proof expires; a failed attempt retries in 30s.
  static bool NeedsRpc(Token t){var p=t.Permission;return p==null||!p.Fresh(t)||!p.HasCode&&!p.NoCode||DateTime.UtcNow-p.Seen>TimeSpan.FromMinutes(3);}
  string SecurityGate(Token t){return PaperProfile.SecurityGate(t,(double)agentTop.Value,(double)agentDev.Value);}
  string MarketReject(Token t){
   string reason=MarketPrefilter(t)??SecurityGate(t)??PaperProfile.RpcWait(t)??ChartGate(t)??BscGate(t)??SetupGate(t)??MultiEvidence.QuoteGate(t);return reason;
  }
  string ChartGate(Token t){
   if(!t.FreshChart||t.CandleCount<12)return (t.ChartEvidence??"").Contains("limite local")?"Candles adiados pelo limite local":!string.IsNullOrEmpty(t.ChartEvidence)&&t.ChartEvidence.StartsWith("GeckoTerminal OHLCV ND")?"Falha de fonte GeckoTerminal / candles":"Aguardando candles suficientes";
   if(t.Structure=="Baixa LH/LL"||t.Structure=="Rompimento baixa")return "Estrutura grafica baixista";
   if(t.Uniformity.HasValue&&t.Uniformity.Value<.08)return "Corpos muito uniformes (indicio)";
   return null;
  }
  string BscGate(Token t){
   string chainGate=EvidenceResearch.ChainGate(t);if(chainGate!=null)return (t.ChainEvidence??"").StartsWith("RPC sem dados")?"Falha de fonte RPC BSC":chainGate;
   return null;
  }
  string SetupGate(Token t){
   if(string.IsNullOrEmpty(Strategy(t)))return "Sem setup da estrategia selecionada";
   if(!EvidenceResearch.CostsFit((double)amount.Value,(double)gas.Value,(double)fee.Value,(double)slip.Value,t.EffectiveBuyTax,t.EffectiveSellTax,t.Liquidity,(double)autoSL.Value))return "Custo ida/volta >= stop ou cotacao incompleta";
   return null;
  }
  string Reject(Token t){
   if(storageFault)return "Armazenamento bloqueado";
   string market=MarketReject(t);if(market!=null)return market;
   if(!Timely(t,45))return "Preço antigo para entrada";string halt=RiskStop();if(halt!=null)return halt;
   if(Suspect(t.Address))return "Liquidez suspeita";if(PortfolioRules.Already(book,t.Address))return "Ja operado neste livro";
   if(book.Positions.Count>=MaxPositions(BookName()))return "Limite de posicoes";
   if(book.Cash<(double)amount.Value)return "Saldo virtual insuficiente";

   return null;
  }
 }
}
