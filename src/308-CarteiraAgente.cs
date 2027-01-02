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
   // The BNB manual/legacy detail is still a separate display context. Its cash,
   // PnL and label must never be overwritten with the agent's numbers.
   s.Positions=total.Held;s.AgentDay=Fmt.Signed(total.Today);s.AgentToday=total.Today??0;
   if(NetScope.Shown==Chains.Bsc){
    if(total.Wallets>1)s.AgentWallet="Agente: "+total.Wallets+" carteiras";
    if(s.Differs)return;
    if(total.Wallets>1)s.Wallet=scope;
   }else{s.Wallet=scope;s.Differs=false;s.Following=true;s.AgentName="Agente · "+scope;s.AgentWallet=s.AgentName;}
   s.Balance=s.Equity=Fmt.Money(total.Equity);
   s.Role="Caixa "+Fmt.Money(total.Cash)+" · patrimônio simulado";
   s.DayPnl=s.AgentDay;s.Day=total.Today??0;
   s.Total=Fmt.Signed(total.Realized);s.Open=Fmt.Signed(total.Open);
   s.Places=total.Count(total.Held)+" de "+total.Places;
   s.Exposed=Fmt.Money(total.Exposure)+" de "+Fmt.Money(total.Limit);
   if(!NetScope.Has(Chains.Bsc))s.Pending=null;
   if(NetScope.Shown!=Chains.Bsc){
    var live=snapshot.Where(x=>!x.Old).ToArray();
    var nodes=desks.Where(d=>!d.Old&&NetScope.Has(d.Trader.Chain)).ToArray();
    s.ScopeControls=true;
    bool issue=live.Any(x=>x.Trouble||x.Unread);
    s.Agent=new AgentStatus{Label=issue?"Verificar":live.Length>0&&live.All(x=>x.Working)?"Rodando":live.Any(x=>x.Working)?"Parcial":"Em espera",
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
  // Read-only rows for every old book, independent of the current visual scope.
  // Use incremental sale PnL, never the full position PnL after partial sales.
  internal GridRow[] LegacyMovements(){
   var active=ActiveBookNames();var data=new List<Tuple<DateTime,GridRow>>();
   foreach(var b in books.Where(x=>!active.Contains(x.Key))){
    int n=0;foreach(var h in b.Value.History){
     data.Add(Tuple.Create(h.Time.ToUniversalTime(),new GridRow("bsc|"+b.Key+"|"+n++,"BNB Chain",Names.Label(b.Key),h.Time.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),h.Side,h.Symbol,Fmt.Money(h.Amount),Fmt.Signed(h.Pnl))));
    }
   }
   if(desks!=null)foreach(var d in desks.Where(x=>x.Old)){
    var v=d.Trader.View();if(v.Unread)continue;string chain=NetScope.Title(v.Chain),name=v.Name+" · anterior",key=d.Trader.Book.Folder;
    foreach(var b in d.Trader.Deals())data.Add(Tuple.Create(b.Opened,new GridRow(key+"|c|"+b.Id,chain,name,b.Opened.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),"Compra",b.Symbol,Fmt.Money(b.Spent),Fmt.None)));
    foreach(var x in v.Sales)data.Add(Tuple.Create(x.At,new GridRow(key+"|v|"+x.Id,chain,name,x.At.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),x.Last?"Venda":"Venda parcial",x.Symbol,Fmt.Money(x.Received),Fmt.Signed(x.Pnl))));
   }
   return data.OrderByDescending(x=>x.Item1).Select(x=>x.Item2).ToArray();
  }
  void LegacyOverview(){
   var active=ActiveBookNames();
   var summary=G("Rede","Carteira","Caixa","Posições","Movimentos").Widths(100,215,120,100,120);
   var rows=G("Rede","Carteira","Quando","Operação","Ativo","Valor","Resultado").Widths(100,155,160,130,110,95,90);
   var positions=G("Rede","Carteira","Ativo","Entrada","Investido","Valor líquido").Widths(100,210,120,160,110,110);
   var old=books.Where(x=>!active.Contains(x.Key)).ToList();
   var summaries=old.Select(x=>new GridRow(x.Key,"BNB Chain",Names.Label(x.Key),Fmt.Money(x.Value.Cash),x.Value.Positions.Count,x.Value.History.Count)).ToList();
   var open=old.SelectMany(b=>b.Value.Positions.Select((p,i)=>new GridRow("bsc|"+b.Key+"|"+i,"BNB Chain",Names.Label(b.Key),p.Symbol,p.Created.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),Fmt.Money(p.Cost),Fmt.Money(MarkValue(p))))).ToList();
   if(desks!=null)foreach(var d in desks.Where(x=>x.Old)){
    var v=d.Trader.View();string chain=NetScope.Title(v.Chain),name=v.Name+" · anterior",key=d.Trader.Book.Folder;
    summaries.Add(new GridRow(key,chain,name,Fmt.Money(v.Cash),v.Unread?Fmt.None:v.Held.Length.ToString(),v.Unread?Fmt.None:(d.Trader.Deals().Length+v.Sales.Length).ToString()));
    if(v.Unread)continue;
    foreach(var h in v.Held){var p=h.Position;open.Add(new GridRow(key+"|"+p.Id,chain,name,p.Symbol,p.Opened.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),Fmt.Money(p.Cost),Fmt.Money(h.WholePct.HasValue?h.Net:null)));}
   }
   summary.Sync(summaries);positions.Sync(open);
   var data=LegacyMovements();rows.Sync(data.Take(1000).ToList());
   using(var f=new Form{Text="Histórico legado • somente leitura",StartPosition=FormStartPosition.CenterParent,Width=Theme.S(1050),Height=Theme.S(650),BackColor=Theme.Bg,ShowInTaskbar=false}){
    var sheets=new Sections(new[]{"Movimentos","Posições anteriores"},Frame(rows),Frame(positions));
    var export=B("Exportar movimentos (CSV)",()=>SaveCsv("zikao-historico-legado-paper.csv",path=>System.IO.File.WriteAllLines(path,new[]{"rede,carteira,quando_local,operacao,ativo,valor_usd,pnl_usd"}.Concat(data.Select(row=>string.Join(",",row.Cells.Select(c=>Csv(Convert.ToString(c)))))),new System.Text.UTF8Encoding(true))),Tone.Quiet,"download");
    f.Controls.Add(Stack(new Deck(true,8).Add(Frame(summary),1,110).Add(sheets,2,150),Strip(Note("Fora do total do agente · últimos 1.000 movimentos exibidos de "+data.Length+" lidos. CSV exporta todos os movimentos lidos."),export)));
    f.ShowDialog(this);
   }
  }
 }
}
