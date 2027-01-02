using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

namespace BNBIntelligence {
 public partial class MainForm {
  List<TokenView> marketRows=new List<TokenView>();
  static bool Remote(TokenView v){return v.Market!=null&&v.Market.Chain!=Chains.Bsc;}
  // Read-only projection. These tokens must never enter the BSC book, token dictionary or audit queue.
  List<TokenView> ScopeTokens(){
   if(NetScope.Shown==Chains.Bsc||desks==null)return shownViews;
   var rows=new List<TokenView>();
   if(NetScope.Has(Chains.Bsc))foreach(var v in shownViews){
    if(PublicApi.IsAddress(v.T.Address))rows.Add(v.InScope(AssetKey.Of(v.T)));
   }
   var now=DateTime.UtcNow;
   var held=new HashSet<string>(desks.SelectMany(d=>d.Trader.View().Held.Select(h=>h.Position.Key(d.Trader.Chain).ToString())));
   var rules=desks.Where(d=>!d.Old).ToDictionary(d=>d.Trader.Chain,d=>d.Trader.Rules);
   foreach(var x in Seen()){
    var k=x.Key;var id=k.ToString();var q=x.Quote;
    if(q==null||!rules.ContainsKey(k.Chain)||!Prefs.ShowIgnored&&Prefs.Ignored.Contains(id))continue;
    var look=NetFilter.Look(x,rules[k.Chain],now);
    var token=new Token{Address=k.Address,Pair=k.Pair,Dex=k.Dex,Symbol=q.Symbol,Name=q.Name,Price=q.Price,MC=q.Cap,Liquidity=look.Liquidity??q.Liquidity,
     Volume=q.Volume5,VolumeGrowth=look.Growth,Change=q.Change5,Buys=q.Buys5,Sells=q.Sells5,Seen=q.Received,Source=q.Origin,Age=x.Created.HasValue?(double?)(now-x.Created.Value).TotalMinutes:null};
    bool bought=held.Contains(id),follow=Prefs.Follow.Contains(id),market=look.Gates.Count==0;
    var audit=NetDesks.Safety==null?null:NetDesks.Safety.Last(k);
    bool rejected=audit!=null&&audit.Checks.Any(c=>c.State==SafetyMark.Failed);
    var v=new TokenView{T=token,Market=k,Key=id,Address=k.Address,Strategy=look.Setup,Favorite=Prefs.Favorites.Contains(id),Followed=follow,Tracked=follow||bought||market,
     State=bought?AgentState.Bought:rejected?AgentState.Rejected:!market?AgentState.MissingData:audit==null?AgentState.WaitingAudit:AgentState.Watching,
     Reason=bought?"Posição simulada aberta":rejected?"Recusado na auditoria":market?"Passou pelo filtro de mercado":look.Gates.First().Text};
    rows.Add(v);
   }
   marketRows=rows.GroupBy(t=>t.Key,StringComparer.Ordinal).Select(g=>g.First()).ToList();return marketRows;
  }
  TokenReport MarketReport(){
   if(netToken==null||!NetScope.Has(netToken.Chain))return null;
   var v=marketRows.FirstOrDefault(item=>item.Market.Equals(netToken));if(v==null)return null;
   if(!Remote(v)){var b=Report(v.T);b.View=v;return b;}
   var report=new TokenReport{View=v,Profile=NetScope.Title(netToken.Chain),Confidence=Fmt.None,ConfidenceNote="",Trend=""};
   report.Decision.Add(new CheckLine("Mercado",null,"Última cotação",Fmt.Ago(v.T.Seen)+" · "+v.T.Source));
   var audit=NetDesks.Safety==null?null:NetDesks.Safety.Last(netToken);
   if(audit!=null)foreach(var c in audit.Checks)report.Decision.Add(new CheckLine("Segurança",c.State==SafetyMark.Passed?(bool?)true:c.State==SafetyMark.Failed?(bool?)false:null,c.Title,c.Text??c.Why??Fmt.None));
   return report;
  }
  void FlipMarket(TokenView v,List<string> list){
   string key=v.Market.ToString();if(!list.Remove(key))list.Add(key);
   SavePrefs();PulseMode();RenderTokens();RenderInspector();
  }
  void MarketMenu(TokenView v){
   var k=v.Market;
   Ui.Menu(Ui.Head(v.Symbol+" · "+NetScope.Title(k.Chain)),Ui.Item("Investigar",()=>OpenToken(v)),
    Ui.Item("Copiar endereço",()=>CopyText(k.Address,"Endereço copiado")),Ui.Item("Copiar pool",()=>CopyText(k.Pair,"Pool copiado")),
    Ui.Item(v.Favorite?"Remover dos favoritos":"Favoritar",()=>FlipMarket(v,Prefs.Favorites)),
    Ui.Item(v.Followed?"Parar de acompanhar":"Acompanhar",()=>FlipMarket(v,Prefs.Follow)),
    Ui.Item(Prefs.Ignored.Contains(k.ToString())?"Voltar a mostrar":"Ocultar",()=>FlipMarket(v,Prefs.Ignored))).Show(Cursor.Position);
  }
 }
}
