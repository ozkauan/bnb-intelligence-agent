using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Round P2, front G: the same pages for each network and for the three together. The markets, the wallets and the prices are invented.
 public partial class MainForm {
  static void ScopeP2(Dictionary<string,Action> to){to.Add("p2 telas contas",ScopeMath);to.Add("p2 telas redes",ScopePages);}
  static NetPurse Purse3(string name,string chain,double start,double? open,params double[] results){var at=new DateTime(2027,1,1,10,0,0,DateTimeKind.Utc);return new NetPurse{Key=name,Name=name,Chain=chain,Start=start,Cash=start+results.Sum(),Realized=results.Sum(),Open=open,Today=0,Costs=1,Exposure=5,Limit=15,Held=1,Places=3,Priced=open.HasValue?1:0,Closed=results.Length,Wins=results.Count(x=>x>0),Coin=100,Results=results.Select((x,i)=>new NetPoint(at.AddMinutes(10*i+name.Length),x)).ToArray()};}
  static void ScopeMath(){
   Check(StudyBand(null,5,60)==Fmt.None&&StudyBand(-1,5,60)==Fmt.None&&StudyBand(5,5,60)!=StudyBand(4,5,60),"intervalos exploratórios preservam ausência e limites");
   var store=new PostStore(Chains.Solana,NewFolder());store.Work(PosDay);
   store.Take(PosEntry());store.Take(PosSale(0,PosDay.AddMinutes(1),.9,2,false,"a",null,2));
   store.Take(PosSale(0,PosDay.AddMinutes(4),.9,2,true,"b",null,2.9));
   var groups=StudyComparison(new[]{store},PosDay,PosDay.AddDays(1));
   var bySetup=groups.Single(r=>Equals(r.Cells[2],"Estratégia"));
   Check(Equals(bySetup.Cells[4],1)&&Equals(bySetup.Cells[7],1)&&Equals(bySetup.Cells[8],Fmt.Signed(-1)),"comparar estudos conta uma venda parcial e final como uma única operação");
   Check(!StudyComparison(new[]{store},PosDay,PosDay.AddMinutes(2)).Any(r=>Equals(r.Cells[2],"Estratégia")),"resultado posterior ao período não entra na comparação");
   store.Close();
   var example=new[]{new NetPurse{Key="a",Cash=289,Equity=289,Realized=-11,Open=0,Today=0,Start=300},
    new NetPurse{Key="b",Cash=291,Equity=295,Realized=-4,Open=-1,Today=-4,Start=300,Held=1},
    new NetPurse{Key="c",Cash=1500,Equity=1500,Realized=0,Open=0,Today=0,Start=1500},
    new NetPurse{Key="legacy",Old=true,Equity=1000,Cash=1000,Held=1}};
   var wallet=AgentTotal(example.Concat(example));Near(wallet.Cash,2080,"caixa sem legados");Near(wallet.Equity,2084,"patrimônio sem duplas");
   Near(wallet.Today,-4,"realizado hoje");Near(wallet.ResultPct,-1600.0/2100,"retorno ponderado");Check(wallet.Held==1,"uma posição atual");
   example[1].Equity=null;Check(!AgentTotal(example).Equity.HasValue,"preço ausente não vira zero");
   var a=Purse3("a",Chains.Bsc,300,1,4,-2,-3);var b=Purse3("bb",Chains.Solana,300,-2,-1,5);var c=Purse3("ccc",Chains.Ethereum,1500,0,10,-6);var s=NetSum.Of(new[]{a,b,c});
   Near(s.Realized.Value,-1+4+4,"realizado soma as redes");Near(s.Open.Value,-1,"aberto soma as redes");Near(s.Reference,2100,"a base e a soma dos capitais, so para a porcentagem");Near(s.ResultPct.Value,6/2100.0*100,"resultado sobre o capital de referencia");Check(s.Closed==7&&s.Wins==3&&s.Exposure==15&&s.Limit==45,"contagens");
   // In the order of the clock: 4, -1, 10, -2, 5, -6, -3. The top is 16 and the end is 7.
   Near(s.WorstUsd.Value,9,"maior queda na ordem em que aconteceu");Near(s.WorstPct.Value,9/2116.0*100,"sobre o capital mais o topo");Near(s.FallUsd.Value,10,"queda de agora conta o que esta aberto");
   b.Open=null;s=NetSum.Of(new[]{a,b,c});Check(!s.Open.HasValue&&!s.ResultPct.HasValue&&!s.FallPct.HasValue&&s.Unknown==1&&s.Missing[0]=="bb","uma rede sem preco deixa o total desconhecido, e nao menor");Near(s.Realized.Value,7,"o realizado continua conhecido");
   Check(NetSum.Of(new NetPurse[0]).Wallets==0&&!NetSum.Of(new NetPurse[0]).Realized.HasValue,"sem carteira nao ha resultado");Near(a.InCoin(50).Value,.5,"na moeda da rede");a.Coin=null;Check(!a.InCoin(50).HasValue,"sem cotacao da moeda nao ha valor nela");
   var p=new NetPosition{EntryPrice=2,Bought=2,Spent=5,Deposit=.4};Near(NetSum.Paid(new[]{p},new NetSale[0],new[]{p}).Value,.6,"aberta: custo da compra, sem o deposito que volta");Near(NetSum.Paid(new[]{p},new[]{new NetSale{Tokens=2,Price=3,Received=6.1}},new NetPosition[0]).Value,.9,"encerrada: compra e venda, com o deposito devolvido");Check(!NetSum.Paid(new[]{new NetPosition{Spent=5}},new NetSale[0],new NetPosition[0]).HasValue,"sem preco de entrada o custo e desconhecido");
   NetScope.Set("outra");Check(NetScope.Shown==Chains.Bsc,"escolha que nao existe volta para a BNB Chain");NetScope.Set(NetScope.Everything);Check(NetScope.Keys.Skip(1).All(NetScope.Has),"todas mostram as tres");NetScope.Set(Chains.Solana);Check(NetScope.Has(Chains.Solana)&&!NetScope.Has(Chains.Bsc)&&!NetScope.Has(Chains.Ethereum),"uma por vez");NetScope.Set(null);
  }
  static IEnumerable<string> Cells(Grid g){return g.Rows.Cast<DataGridViewRow>().SelectMany(r=>r.Cells.Cast<DataGridViewCell>()).Select(c=>Convert.ToString(c.Value));}
  static void ScopePages(){
   P2Clean();string dir=NewFolder();
   try{using(var f=Open(dir)){
    f.CreateControl();f.Show();Application.DoEvents();string key=f.ReplayKey();Check(NetScope.Shown==Chains.Bsc&&!f.NetworkPage,"abre na BNB Chain");foreach(var p in NetScope.Pages){f.Go(p);Check(!f.NetworkPage&&f.pages[p].Visible,p+": a tela da BNB Chain e a de sempre");}
    f.FillDemo(24);f.DemoDesk();f.RenderGrid();
    foreach(var net in new[]{NetScope.Everything,Chains.Solana,Chains.Ethereum})foreach(var p in NetScope.Pages){
     f.ShowChain(net);f.Go(p);f.RenderNetwork();Application.DoEvents();if(p=="Pulse"||p=="Descobrir"){
      Check(!f.NetworkPage&&f.pages[p].Visible,"layout compartilhado "+p);
      var list=f.marketRows;Check(list.Count>0&&list.All(v=>NetScope.Has(v.Market.Chain)),net+": só ativos desta seleção");
      Check(list.All(v=>!v.Symbol.Contains("NaN")&&!v.Name.Contains("∞")),p+": dados válidos");
      if(net==NetScope.Everything)Check(list.Select(v=>v.Market.Chain).Distinct().Count()==3,"as três redes na mesma lista");
      var chosen=list.First(v=>Remote(v));f.Pick(chosen);Check(f.MarketReport().View.Key==chosen.Key,"seleção preserva o mercado");continue;
     }
     if(p=="Configurações"){Check(!f.NetworkPage&&f.pages[p].Visible&&f.settingsScopes.Current==(net==NetScope.Everything?"Geral":NetScope.Title(net)),net+": configurações no escopo correto");f.settingsScopes.Index=5;Application.DoEvents();Check(f.settingsComparison.Main.Rows.Count>8&&f.settingsComparison.Low.Rows.Count>=3,"comparação preservada");continue;}var s=f.sheetOn;Check(f.NetworkPage&&!f.pages[p].Visible&&s.Root.Visible,net+", "+p+": a tela da rede");if(p!="Investigador")Check(s.Main.Rows.Count>0||p=="Portfólio"&&s.Low.Rows.Count>0,net+", "+p+": tem linhas");
     if(p=="Agente"){
      Check(s.RuleScope==net&&s.AgentState!=null&&s.AgentRisk!=null&&s.AgentFlow!=null&&s.Tabs.Tabs.Items.Contains("Limites e custos")&&s.Tabs.Tabs.Items.Contains("Etapas por perfil"),"central visual, limites e perfis no agente do filtro "+net);
      var keys=f.desks.Where(w=>!w.Old).Select(w=>w.Trader.Rules.Key()).ToArray();
      s.Tabs.Index=s.Tabs.Tabs.Items.IndexOf("Limites e custos");Application.DoEvents();Check(s.RulePage.Visible&&s.RulePage.Controls.Count==1,"pagina de limites acessivel");
      s.Tabs.Index=s.Tabs.Tabs.Items.IndexOf("Etapas por perfil");Application.DoEvents();Check(s.ProfilePage.Visible&&s.ProfilePage.Controls.Count==1,"pagina de perfis acessivel");
      Check(keys.SequenceEqual(f.desks.Where(w=>!w.Old).Select(w=>w.Trader.Rules.Key())),"abrir limites e perfis nao muda regras nem coortes");s.Tabs.Index=0;
     }
     var cells=Cells(s.Main).Concat(Cells(s.Low)).ToArray();Check(!cells.Any(x=>x.Contains("NaN")||x.Contains("∞")),net+", "+p+": nenhum numero impossivel");
     if(net!=NetScope.Everything&&p!="Configurações"){string other=Chains.Find(net==Chains.Solana?Chains.Ethereum:Chains.Solana).Name;Check(!cells.Any(x=>x==other||x=="BNB Chain"),net+", "+p+": nada de outra rede");}
     if(net==NetScope.Everything&&(p=="Pulse"||p=="Agente"||p=="Laboratório"||p=="Diagnósticos"))Check(Cells(s.Main).Count(x=>x=="BNB Chain")==1&&cells.Contains("Solana")&&cells.Any(x=>x.StartsWith("Ethereum",StringComparison.Ordinal)),p+": as tres juntas");
    }
    f.Go("Pulse");f.ToggleDock(1);
    foreach(var chain in new[]{Chains.Bsc,Chains.Solana,Chains.Ethereum,NetScope.Everything,Chains.Bsc}){
     f.ShowChain(chain);f.RenderDock();
     var totals=AgentTotal(f.Purse());
     Check(f.dockGrid.Rows.Count==totals.Held,"painel inferior soma posições do agente por filtro "+chain);
     f.lastBar=DateTime.MinValue;f.UpdateLiveUi();
     Check(f.shell.Positions==totals.Held&&f.shell.AgentDay==Fmt.Signed(totals.Today),"cabeçalho e rodapé usam os livros ativos do filtro "+chain);
     if(chain!=Chains.Bsc||!f.shell.Differs)Check(f.shell.Balance==Fmt.Money(totals.Equity)&&f.shell.DayPnl==Fmt.Signed(totals.Today),"patrimônio e realizado consolidam a mesma seleção "+chain);
     if(chain==Chains.Bsc)continue;
     var row=f.marketRows.First(v=>Remote(v));
     Check(f.Find(row.Market.Address).Any(i=>i.Token!=null&&i.Token.Address==row.Market.Address),"busca global encontra o mercado na rede correta");
     if(chain==Chains.Solana){
      var mint=row.Market.Address;var wrong=mint==mint.ToLowerInvariant()?mint.ToUpperInvariant():mint.ToLowerInvariant();
      Check(mint==wrong||!Searched(row,wrong),"mint Solana diferencia maiúsculas");
      Check(f.Find("").Where(i=>i.Token!=null).All(i=>i.Detail.StartsWith("Solana")),"atalho não mostra BNB no filtro da Solana");
     }
    }
    f.ToggleDock(1);
    // One token of each network, from the list to its investigation.
    foreach(var c in StudiesP2.Networks){f.ShowChain(c);f.Go("Descobrir");f.RenderNetwork();var k=f.marketRows.First().Market;f.OpenNetToken(k);Check(f.page=="Investigador"&&f.sheetOn.Text.Text.Contains(k.Address)&&f.sheetOn.Text.Text.Contains(k.Pair),c+": investigacao com contrato e pool");}
    f.ShowChain(NetScope.Everything);f.Go("Descobrir");f.RenderNetwork();var bnb=f.marketRows.Select(r=>r.Market).First(x=>x.Chain==Chains.Bsc);f.OpenNetToken(bnb);Check(!f.NetworkPage&&NetScope.Shown==NetScope.Everything&&f.page=="Investigador"&&f.selected.Address==bnb.Address,"token da BNB Chain abre a investigacao dela");
    // The wallets that the pages show are the ones of the books, and the consolidated result is the sum of the results.
    f.ShowChain(NetScope.Everything);f.Go("Portfólio");f.RenderNetwork();var all=f.Purse();Check(all.Length==3&&all.Select(x=>x.Key).Distinct().Count()==3,"uma linha por carteira");foreach(var w in f.desks){var v=w.Trader.View();var x=all.Single(y=>y.Key==w.Trader.Book.Folder);Near(x.Cash,v.Cash,"saldo");Near(x.Realized.Value,v.Sales.Sum(y=>y.Pnl),"realizado");if(x.Equity.HasValue)Near(x.Total.Value,x.Equity.Value-x.Start,"resultado = patrimonio menos o capital");Check(x.Costs>0,"custo pago: "+x.Costs);}
    var bsc=all.Single(x=>x.Chain==Chains.Bsc);Near(bsc.Cash,f.books[W].Cash,"a carteira da BNB Chain e lida, nunca copiada");string words=f.sheetOn.Said.Text;Check(words.Contains("não é saldo nem crescimento"),"os capitais nao viram patrimonio: "+words);
    f.Prefs.NativeCoin=true;PublicApi.ForgetBnb();f.ShowChain(Chains.Solana);f.RenderNetwork();Check(Cells(f.sheetOn.Main).Any(x=>x.EndsWith(" SOL",StringComparison.Ordinal)),"valores em SOL");f.ShowChain(Chains.Ethereum);f.RenderNetwork();Check(Cells(f.sheetOn.Low).Any(x=>x.EndsWith(" ETH",StringComparison.Ordinal)),"valores em ETH");f.Prefs.NativeCoin=false;
    // The switch of one network does not move the others, and the choice of what is seen changes nothing of the engine.
    Studies.Use(f.Prefs.Studies);f.DeskSwitch(true,StudiesP2.Operate(Chains.Solana));f.Go("Agente");f.RenderNetwork();Check(!Studies.On(StudiesP2.After),"ativar uma rede não muda a opção geral");Check(Studies.On(StudiesP2.Solana)&&!Studies.On(StudiesP2.Ethereum)&&!f.autoPaper.Checked,"liga so uma rede");f.DeskSwitch(false,StudiesP2.Solana);Check(f.ReplayKey()==key,"a chave do motor e a mesma");
    foreach(var b in Bars(f.host))if(NetScope.Pages.Contains(b.AccessibleName)||b.AccessibleName=="Scanner")Check(!b.NetBox.IsEmpty,b.AccessibleName+": a escolha da rede esta na tela");
    f.ShowChain(Chains.Ethereum);f.SavePrefsNow();f.closing=true;}
    using(var f=Open(dir)){f.CreateControl();f.Show();Application.DoEvents();Check(NetScope.Shown==Chains.Ethereum&&f.pages[f.page].Visible&&!f.NetworkPage&&(f.page=="Pulse"||f.page=="Descobrir"),"a escolha continua depois de reabrir");f.ShowChain(Chains.Bsc);Check(!f.NetworkPage&&f.pages[f.page].Visible,"e volta para a BNB Chain");f.closing=true;}
   }finally{NetScope.Set(null);PublicApi.ForgetBnb();P2Clean();Directory.Delete(dir,true);}
  }
  // The price of BNB comes only from a pool that pays in BNB and has depth.
  internal void DemoScope(string net,string page){
   DemoDesk();ShowChain(net);Go(page,0);
   if(page=="Investigador"&&net!=Chains.Bsc){string chain=net==NetScope.Everything?Chains.Solana:net;var w=desks.FirstOrDefault(x=>!x.Old&&x.Trader.Chain==chain);var k=w==null?null:w.Trader.View().Held.Select(h=>h.Position).FirstOrDefault();if(k!=null)OpenNetToken(k.Key(chain));}
   if(sheetOn!=null&&sheetOn.Tabs!=null)sheetOn.Tabs.Index=0;RenderPage();UpdateAgent();
  }
 }
}
