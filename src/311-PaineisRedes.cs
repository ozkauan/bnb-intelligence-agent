using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace BNBIntelligence {
 public partial class MainForm {
  // Same controls and typography as the single-network pages. The technical report stays in Details.
  Control Dashboard(NetSheet s,string name){
   var pages=new List<Control>();var names=new List<string>();
   Action<string,Control> tab=(label,control)=>{names.Add(label);pages.Add(control);};
   s.Text.Font=Theme.Ui(13);
   s.Plot=new LineChart();s.Bars=new BarChart{Counted=false};
   s.ByChain=Purses();
   s.Daily=new ResultCalendar{Small=true};
   if(name=="Portfólio"){
    var charts=new Deck(false,8).Add(Frame(s.Plot),2,280).Add(Frame(s.Daily),1,270).Add(Frame(s.Bars),1,190);
    s.Daily.Picked=d=>{s.Daily.Selected=d;s.Daily.Month=d;s.Daily.Invalidate();};
    tab("Visão geral",new Deck(true,8).Add(charts,1.35,175).Add(Frame(s.Main),1,110));
    tab("Histórico",Frame(s.Low));tab("Carteiras",Frame(s.ByChain));
   }else if(name=="Investigador"){
    tab("Gráfico",new Deck(true,8).Add(Frame(s.Plot),1.6,130).Add(Frame(s.Main),1,120));
    tab("Leituras",Frame(s.Low));
   }else if(name=="Agente"){
    s.Stage=G("Rede","Etapa","Quantidade","Atividade","Restrição atual").Widths(135,220,105,175,330);
    s.AgentState=new StatePanel{BackColor=Theme.Panel};s.AgentRisk=new GaugePanel("Uso dos limites"){BackColor=Theme.Panel};
    s.AgentFlow=new Pipeline{BackColor=Theme.Panel,Open=x=>s.Tabs.Index=1};s.AgentTimeline=new Timeline(()=>events.Where(e=>NetScope.Has(e.Chain)).ToList()){BackColor=Theme.Panel,Open=OpenAddress};
    var top=new Deck(false,1).Add(Frame(s.AgentState),1.25,320).Add(Frame(s.AgentRisk),1,320);top.Locked=true;
    var flow=new Deck(true,8).Add(Frame(s.AgentFlow),1.1,230).Add(Frame(s.AgentTimeline),1.1,170);
    var commands=Strip(new Command(B("Limites e custos",()=>s.Tabs.Index=2,Tone.Quiet,"sliders-horizontal"),"Editar somente a rede escolhida"),new Command(B("Etapas por perfil",()=>s.Tabs.Index=3,Tone.Quiet,"filter"),"Perfis e limites próprios"));
    commands.Padding=Theme.Pad(Theme.Gutter,10,12,0);((ToolStripRow)commands).Rule=false;
    var center=new Deck(true,1).AddFixed(top,172).Add(Stack(flow,commands),1,240);center.Locked=true;
    tab("Central",new ScrollPage(center,172+100+470));
    s.RulePage=new Panel{BackColor=Theme.Bg,Dock=DockStyle.Fill};s.ProfilePage=new Panel{BackColor=Theme.Bg,Dock=DockStyle.Fill};
    tab("Funil do ciclo",Frame(s.Stage));tab("Limites e custos",s.RulePage);tab("Etapas por perfil",s.ProfilePage);
    tab("Resumo por rede",new Deck(true,8).AddFixed(Frame(s.Main),160,100).Add(new Deck(false,8).Add(Frame(s.Bars),1,250).Add(Frame(s.Low),1.6,350),1,130));
    tab("Uso dos limites",Frame(s.ByChain));tab("Decisões",new Timeline(()=>events.Where(e=>NetScope.Has(e.Chain)).ToList()){Open=OpenAddress});
   }else if(name=="Laboratório"){
    s.Stage=G("Rede","Análise pós-operação","Shadow","Em teste","Encerradas","Último exame").Widths(120,165,100,90,95,520);
    tab("Resultados",new Deck(true,8).AddFixed(Frame(s.Main),165,100).Add(new Deck(false,8).Add(Frame(s.Bars),1,240).Add(Frame(s.Low),1.6,325),1,140));
    tab("Aprendizado",Stack(Frame(s.Stage),Strip(Note("Hipóteses em observação não alteram as compras. Cada rede precisa de amostra própria."))));
    tab("Comparar redes",new Deck(true,8).Add(Frame(s.ByChain),1,120).Add(Frame(s.Plot),1.7,140));
   }else if(name=="Narrativas"){
    tab("Temas",new Deck(false,8).Add(Frame(s.Main),2,450).Add(Frame(s.Bars),1,240));tab("Tokens",Frame(s.Low));
   }else{
    tab("Fontes",new Deck(true,8).AddFixed(Frame(s.Main),165,105).Add(new Deck(false,8).Add(Frame(s.Bars),1,240).Add(Frame(s.Text,12),1.6,325),1,145));
    tab("Movimentos",Frame(s.Low));
   }
   if(name!="Diagnósticos")tab("Detalhes",Frame(s.Text,14));
   s.Tabs=new Sections(names.ToArray(),pages.ToArray());
   return s.Tabs;
  }
  static void NetworkCurve(NetSheet s,NetPurse[] balances){
   s.Plot.Title="PnL realizado · US$";s.Plot.EmptyText="A curva aparece após duas realizações na mesma rede.";
   s.Plot.Series.Clear();
   foreach(var g in balances.Where(p=>!p.Unread).GroupBy(p=>p.Chain)){
    double running=0;
    var pts=g.SelectMany(p=>p.Results).GroupBy(r=>r.At).OrderBy(r=>r.Key)
     .Select(r=>new KeyValuePair<DateTime,double>(r.Key.ToLocalTime(),running+=r.Sum(z=>z.Usd))).ToArray();
    s.Plot.Series.Add(new LineSeries{Name=NetScope.Title(g.Key),Tint=NetMarks.Tint(g.Key),Points=pts});
   }
   s.Plot.Invalidate();
  }
  static string LiveState(NetDeskView v,DeskWork w){
   if(w.Old)return "Só saídas";
   if(w.Error!=null||v.Trouble||!v.Working||v.Block!=null)return Cap(DeskState(w,v));
   return Studies.On(w.Switch)?"Rodando · "+DeskState(w,v):"Entradas desligadas";
  }
  void RefreshDashboard(NetSheet s,NetPurse[] all){
   var balances=all.Where(p=>!p.Old).ToArray();
   var bars=s.Bars;bars.Items.Clear();
   if(page=="Portfólio"||page=="Laboratório"||page=="Agente"){
    var tmp=new NetSheet{Main=s.ByChain};SheetPurses(tmp,balances);
   }
   if(page=="Portfólio"||page=="Laboratório"){
    NetworkCurve(s,balances);
    bars.Title="Resultado por rede · US$";
    foreach(var p in balances)bars.Items.Add(new BarItem{Label=p.Name,Value=p.Total,Text=Fmt.Signed(p.Total),Tint=Pnl(p.Total)});
    if(page=="Laboratório"){
     s.Stage.Sync(balances.GroupBy(p=>p.Chain).Select(g=>{
      string c=g.Key;var mine=ideas==null?new Idea[0]:ideas.All.Where(i=>i.Chain==c).ToArray();
      string note=ideas==null?null:ideas.Note(c);
      return new GridRow(c,NetScope.Title(c),Studies.On(StudiesP2.Review)?"Ativada":"Desativada",Studies.On(StudiesP2.Ideas)?"Ativado":"Desativado",
       mine.Count(i=>!i.Done),mine.Count(i=>i.Done),note??"Aguardando exame").Tint(0,NetMarks.Tint(c)).Tip(5,note??"Sem registro");
     }).ToList());
    }else{
     var days=new Dictionary<DateTime,DayResult>();
     Action<DateTime,double,double?> add=(at,amount,outcome)=>{
      var day=at.ToLocalTime().Date;DayResult result;
      if(!days.TryGetValue(day,out result))days[day]=result=new DayResult();
      result.Pnl+=amount;result.Sales++;if(outcome.HasValue){result.Closed++;if(outcome>0)result.Wins++;}
     };
     if(NetScope.Has(Chains.Bsc))foreach(var n in ActiveBookNames())foreach(var t in books[n].History.Where(h=>h.Side==Ledger.Sale&&h.Pnl.HasValue))add(t.Time,t.Pnl.Value,t.OutcomePnl);
     foreach(var w in desks.Where(w=>!w.Old&&NetScope.Has(w.Trader.Chain)))foreach(var sale in w.Trader.View().Sales)add(sale.At,sale.Pnl,sale.Last?(double?)sale.TotalPnl:null);
     s.Daily.Days=days;s.Daily.Invalidate();
    }
   }else if(page=="Agente"){
    RefreshRulePages(s);RefreshAgentVisual(s,balances);
    if(s.Tabs.Page is Timeline)s.Tabs.Page.Invalidate();
    bars.Title="Mercados por etapa";var stages=new List<GridRow>();
    Action<string,string,int,string,string> stage=(chain,label,count,activity,why)=>{
     string title=NetScope.Title(chain);
     stages.Add(new GridRow(chain+"|"+label,title,label,count,activity,why).Tint(0,NetMarks.Tint(chain)));
     bars.Items.Add(new BarItem{Label=NetScope.Coin(chain)+" · "+label,Value=count,Text=count.ToString(),Tint=NetMarks.Tint(chain)});
    };
    if(NetScope.Has(Chains.Bsc)){
     var a=Status();stage(Chains.Bsc,"Radar",shownViews.Count,a.Label,a.Detail);stage(Chains.Bsc,"Em observação",shownViews.Count(v=>v.Tracked),a.Label,a.Detail);
    }
    foreach(var w in desks.Where(d=>!d.Old&&NetScope.Has(d.Trader.Chain))){
     var v=w.Trader.View();foreach(var e in v.Funnel)stage(v.Chain,e.Key,e.Value,DeskState(w,v),v.Block??v.LastFault??"—");
    }
    s.Stage.Sync(stages);
   }else if(page=="Diagnósticos"){
    bars.Title="Posições com preço";
    foreach(var p in balances)bars.Items.Add(new BarItem{Label=p.Name,Value=p.Unread?(double?)null:p.Priced,Text=p.Count(p.Priced)+" de "+p.Count(p.Held),Tint=NetMarks.Tint(p.Chain)});
   }else if(page=="Narrativas"){
    bars.Title="Tokens por tema";
    foreach(DataGridViewRow row in s.Main.Rows.Cast<DataGridViewRow>().Take(10)){
     int count;if(int.TryParse(Convert.ToString(row.Cells[2].Value),out count))bars.Items.Add(new BarItem{Label=row.Cells[0].Value+" · "+row.Cells[1].Value,Value=count,Text=count.ToString(),Tint=Theme.Focus});
    }
   }
   bars.Invalidate();
  }
  void ExportWallets(){
   using(var d=new SaveFileDialog{Filter="CSV|*.csv",FileName="ZIKAO-carteiras-paper.csv"}){
    if(d.ShowDialog()!=DialogResult.OK)return;
    var rows=WalletSnapshot(false).Where(x=>!x.Old).ToArray();
    Func<double?,string> value=x=>x.HasValue?x.Value.ToString("R",CultureInfo.InvariantCulture):"";
    var lines=new List<string>{"rede,capital_usd,caixa_usd,patrimonio_usd,hoje_realizado_usd,realizado_usd,aberto_usd,total_usd,posicoes"};
    Action<string,NetSum> add=(name,s)=>lines.Add(string.Join(",",name,value(s.Reference),value(s.Cash),value(s.Equity),value(s.Today),value(s.Realized),value(s.Open),value(s.Realized+s.Open),s.Count(s.Held)));
    foreach(var g in rows.GroupBy(x=>x.Chain))add(g.Key,AgentTotal(g));if(NetScope.Shown==NetScope.Everything)add("todas",AgentTotal(rows));
    File.WriteAllLines(d.FileName,lines,new UTF8Encoding(true));
   }
  }
 }
}
