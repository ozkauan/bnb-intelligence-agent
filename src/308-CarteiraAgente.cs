using System;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

namespace BNBIntelligence {
 public partial class MainForm {
  // A paused book still belongs to the agent. Previous cohorts only finish their exits.
  internal static NetSum AgentTotal(IEnumerable<NetPurse> accounts){
   return NetSum.Of(accounts.Where(x=>!x.Old).GroupBy(x=>x.Key,StringComparer.Ordinal).Select(g=>g.First()));
  }
  void ShowAgentBalance(ShellState s){
   if(desks==null)return;
   var snapshot=Purse();
   var total=AgentTotal(snapshot);
   string scope=NetScope.Shown==NetScope.Everything?"Todas as redes":NetScope.Title(NetScope.Shown);
   if(NetScope.Shown!=Chains.Bsc){s.Wallet=scope;s.Differs=false;s.Following=true;s.AgentName="Agente · "+scope;}
   s.Balance=s.Equity=Fmt.Money(total.Equity);
   s.Role="Caixa "+Fmt.Money(total.Cash)+" · patrimônio simulado";
   s.AgentWallet="Agente · "+scope;
   s.DayPnl=s.AgentDay=Fmt.Signed(total.Today);s.AgentToday=s.Day=total.Today??0;
   s.Total=Fmt.Signed(total.Realized);s.Open=Fmt.Signed(total.Open);
   s.Positions=total.Held;s.Places=total.Count(total.Held)+" de "+total.Places;
   s.Exposed=Fmt.Money(total.Exposure)+" de "+Fmt.Money(total.Limit);
   if(!NetScope.Has(Chains.Bsc))s.Pending=null;
   if(NetScope.Shown!=Chains.Bsc){
    var live=snapshot.Where(x=>!x.Old).ToArray();
    var nodes=desks.Where(d=>!d.Old&&NetScope.Has(d.Trader.Chain)).ToArray();
    s.ScopeControls=true;
    bool issue=live.Any(x=>x.Trouble||x.Unread);
    s.Agent=new AgentStatus{Label=issue?"Verificar":live.All(x=>x.Working)?"Rodando":live.Any(x=>x.Working)?"Parcial":"Em espera",
     Detail=string.Join(" · ",live.Select(x=>x.Name+" "+x.State)),Working=live.Any(x=>x.Working),CanPause=true,Icon="activity",Tint=issue?Theme.Amber:live.Any(x=>x.Working)?Theme.Green:Theme.Text3};
    if(!NetScope.Has(Chains.Bsc))s.Sources.Clear();
    var updated=NetScope.Has(Chains.Bsc)?lastSuccessfulCycle:DateTime.MinValue;
    foreach(var node in nodes){
     var scan=NetDesks.Scanner(node.Trader.Chain);var h=scan==null?null:scan.Health();
     if(h==null)continue;
     if(h.LastGood>updated)updated=h.LastGood;
     s.Sources.Add(new SourceStatus{Name=NetScope.Title(node.Trader.Chain),Short=NetScope.Coin(node.Trader.Chain),Detail=h.State??"Sem leitura",Seen=h.LastGood,State=h.Degraded?SourceState.Down:h.Working?SourceState.Ok:SourceState.Waiting});
    }
    s.LastUpdate=updated==DateTime.MinValue?"Sem leitura":"Última leitura "+Fmt.Ago(updated);
    s.PaperOn=live.Any(x=>x.Auto);
    s.Paper="Auto Paper "+live.Count(x=>x.Auto)+"/"+live.Length;
    s.ScannerOn=live.Any(x=>x.Working);
    s.Scanner=live.Count(x=>x.Working)+" de "+live.Length+" em execução";
    s.Monitor=total.Count(total.Priced)+" de "+total.Count(total.Held)+" com preço";
   }
  }
  internal List<ToolStripItem> AgentWalletItems(){
   var items=new List<ToolStripItem>{Ui.Head("Carteira do agente  ·  patrimônio simulado")};
   var snapshot=desks==null?new NetPurse[0]:WalletSnapshot(true);
   foreach(string key in NetScope.Keys){
    var sums=AgentTotal(snapshot.Where(x=>key==NetScope.Everything||x.Chain==key));
    string caption=NetScope.Title(key)+"   "+Fmt.Money(sums.Equity)+"    ·    Hoje "+Fmt.Signed(sums.Today)+"    ·    "+sums.Count(sums.Held)+(sums.Held==1?" posição":" posições");
    items.Add(Ui.Item(caption,()=>ShowChain(key),NetScope.Shown==key));
   }
   var active=ActiveBookNames();
   int pending=books.Where(x=>!active.Contains(x.Key)).Sum(x=>x.Value.Positions.Count)+snapshot.Where(x=>x.Old).Sum(x=>x.Held);
   items.Add(Ui.Line());
   if(pending>0)items.Add(Ui.Head("Fora do total · "+pending+" posições anteriores"));
   if(!active.Contains(PortfolioRules.Shared))items.Add(Ui.Head("Modo em uso · "+AgentLabel()));
   items.Add(Ui.Item("Histórico legado",LegacyOverview));
   return items;
  }
  void LegacyOverview(){
   var active=ActiveBookNames();
   var summary=G("Carteira","Caixa","Posições","Movimentos").Widths(215,120,100,120);
   var rows=G("Carteira","Quando","Operação","Ativo","Valor","Resultado").Widths(155,150,130,110,95,90);
   var old=books.Where(x=>!active.Contains(x.Key)).ToList();
   var summaries=old.Select(x=>new GridRow(x.Key,Names.Label(x.Key),Fmt.Money(x.Value.Cash),x.Value.Positions.Count,x.Value.History.Count)).ToList();
   if(desks!=null)foreach(var d in desks.Where(x=>x.Old)){
    var v=d.Trader.View();
    summaries.Add(new GridRow(d.Trader.Book.Folder,v.Name+" · anterior",Fmt.Money(v.Cash),v.Held.Length,v.Sales.Length));
   }
   summary.Sync(summaries);
   var data=old.SelectMany(x=>x.Value.History.Select(h=>new{x.Key,H=h})).OrderByDescending(x=>x.H.Time).Take(1000);
   rows.Sync(data.Select((x,i)=>new GridRow(i.ToString(),Names.Label(x.Key),x.H.Time.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),x.H.Side,x.H.Symbol,Fmt.Money(x.H.Amount),Fmt.Signed(x.H.Pnl))).ToList());
   using(var f=new Form{Text="Histórico legado • somente leitura",StartPosition=FormStartPosition.CenterParent,Width=Theme.S(910),Height=Theme.S(600),BackColor=Theme.Bg,ShowInTaskbar=false}){
    f.Controls.Add(Stack(new Deck(true,8).Add(Frame(summary),1,110).Add(Frame(rows),2,150),Strip(Note("Livros anteriores fora do total do agente · últimos 1.000 movimentos das carteiras BNB"))));
    f.ShowDialog(this);
   }
  }
 }
}
