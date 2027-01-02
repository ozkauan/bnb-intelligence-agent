using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The cycle of Solana and Ethereum in the window. Each network has its own two threads, so neither a slow audit nor another network delays an exit. The engine of BNB Chain is only read here.
 public partial class MainForm {
  internal sealed class DeskWork {public NetTrader Trader;public string Switch,RulesPath,RulesFault,Error;public Task Exits,Entries;public int Faults;public bool Old;public double NextExit=double.NegativeInfinity,NextEntry=double.NegativeInfinity;}
  internal List<DeskWork> desks;bool deskHalted;readonly System.Diagnostics.Stopwatch deskClock=System.Diagnostics.Stopwatch.StartNew();
  // Ethereum began with US$ 300 in the folder with its name. The wallet of US$ 1,500 is another one, with its own folder: no balance, position or result goes from one to the other.
  internal string DeskFolder(string chain){return Path.Combine(folder,"redes-paper",chain==Chains.Ethereum?"ethereum-1500":chain);}
  internal string DeskOldFolder{get{return Path.Combine(folder,"redes-paper",Chains.Ethereum);}}
  internal static Func<string,Func<double?,NetCost>> DeskCost=chain=>{var c=Chains.Find(chain);NetAdapter a=chain==Chains.Solana?(NetAdapter)new SolanaAdapter(new NetAccess(c,StudiesP2.Positions,SolanaAdapter.Public())):new EthereumAdapter(new NetAccess(c,StudiesP2.Positions,EthereumAdapter.Public()));return a.Cost;};
  partial void DeskStart(){
   desks=StudiesP2.Networks.Select(chain=>{var w=new DeskWork{Switch=StudiesP2.Operate(chain),RulesPath=Path.Combine(DeskFolder(chain),"regras.json")};w.Trader=new NetTrader(chain,DeskFolder(chain),BuildNumber,DeskRules(w,chain),DeskCost(chain),null,null,chain==Chains.Ethereum?"Ethereum US$ 1.500":null);return w;}).ToList();
   // The wallet from before, when it exists: its book and its history stay as they are, its positions leave by the rules of their purchase, and it never buys again.
   if(File.Exists(Path.Combine(DeskOldFolder,NetBook.Name))||File.Exists(Path.Combine(DeskOldFolder,NetBook.Twin)))desks.Add(new DeskWork{Old=true,Switch=StudiesP2.Ethereum,Trader=new NetTrader(Chains.Ethereum,DeskOldFolder,BuildNumber,NetRules.Control(Chains.Ethereum),DeskCost(Chains.Ethereum),null,null,null,"Ethereum, carteira anterior")});
   if(deskPick!=null&&desks.Count>deskPick.Items.Count)deskPick.Items.Add(desks[desks.Count-1].Trader.Name);
  }
  // Settings that cannot be read never become other settings: nothing is bought until the person saves them again.
  static NetRules DeskRules(DeskWork w,string chain){
   var plain=NetRules.For(chain);if(!File.Exists(w.RulesPath))return plain;try{var r=NetRules.Read(File.ReadAllText(w.RulesPath),chain);if(r!=null)return r;}catch(Exception){}w.RulesFault="regras ilegíveis, confira e salve de novo";return plain;
  }
  internal static NetForce DeskForce(MainForm f,string chain){var w=f.desks==null?null:f.desks.FirstOrDefault(x=>!x.Old&&x.Trader.Chain==chain);return w==null?null:w.Trader.InForce();}
  string DeskPause(DeskWork w){return w.RulesFault??AccessStopped();}
  partial void DeskTick(DateTime now){
   if(desks==null)return;if(emergency&&!deskHalted){deskHalted=true;foreach(var w in desks)w.Trader.Halt();DeskSwitch(false);}else if(!emergency)deskHalted=false;
   double t=deskClock.Elapsed.TotalSeconds;foreach(var w in desks){
    var x=w;bool on=!w.Old&&Studies.On(w.Switch);if(Free(ref w.Exits,w)&&t>=w.NextExit){w.NextExit=t+5;w.Exits=NetRun(()=>x.Trader.ExitStep());}
    if(Free(ref w.Entries,w)&&t>=w.NextEntry){w.NextEntry=t+(on?4:15);string pause=DeskPause(w);w.Entries=NetRun(()=>x.Trader.EntryStep(on,pause));}
    foreach(var n in w.Trader.TakeNews()){Event(null,null,n.Text,n.Icon,n.Bad?Theme.Amber:Theme.Text2,null,w.Trader.Chain);Notify(n.Text,n.Icon,n.Bad?Theme.Amber:Theme.Cyan);Log(n.Text);}
   }
   if(page=="Redes"&&netSections!=null&&netPages[netSections.Index].Title==DeskTitle)RenderDesk();
  }
  // True = the last step ended. A step that failed is told, and the next one is tried: a defect in the purchases never stops the exits.
  bool Free(ref Task t,DeskWork w){
   if(t==null)return true;if(!t.IsCompleted)return false;if(t.IsFaulted){var e=t.Exception.GetBaseException();w.Faults++;w.Error=e.GetType().Name;if(w.Faults<=5||w.Faults%100==0)Crash("Operação em "+Chains.Find(w.Trader.Chain).Name,e);}else w.Error=null;t=null;return true;
  }
  void DeskSwitch(bool on,string only=null){foreach(var w in desks)if(only==null||w.Switch==only)Prefs.Studies[w.Switch]=on;Studies.Use(Prefs.Studies);SavePrefs();foreach(var x in prefSync)x();}
  partial void DeskClose(){if(desks!=null)foreach(var w in desks){var x=w;CloseStudy("Operação em "+w.Trader.Chain,()=>x.Trader.Stop());}}

  // ---- Screen
  const string DeskTitle="Operação";Grid deskGrid,deskOpen,deskSales;RichTextBox deskText;ComboBox deskPick;ActionButton deskAll,deskRelease;
  partial void DeskPage(List<StudyPage> to){to.Add(new StudyPage{Title=DeskTitle,Content=BuildDesk(),Render=RenderDesk});}
  Control BuildDesk(){
   deskGrid=G("Rede","Situação","Saldo","Patrimônio","Realizado","Em aberto","Posições","Vendas","Ganhos","Custo da rede","Motivo agora").Widths(120,170,75,80,80,80,65,60,60,95,260).Right(2,3,4,5,6,7,8,9);deskGrid.Empty="Nenhuma rede.";
   deskOpen=G("Rede","Token","Investido","Vale agora","Resultado","Maior alta","Maior queda","Tempo","Setup","Preço de").Widths(80,100,75,80,75,80,85,70,90,150).Right(2,3,4,5,6,7);deskOpen.Empty="Nenhuma posição simulada aberta.";
   deskSales=G("Quando","Rede","Token","Motivo da saída","Recebido","Resultado","Resultado %").Widths(110,80,100,230,75,80,90).Right(4,5,6);deskSales.Empty="Nenhuma venda simulada ainda.";
   deskText=R();deskPick=Choice(StudiesP2.Networks.Select(c=>(object)Chains.Find(c).Name).ToArray());deskPick.SelectedIndex=0;deskPick.SelectedIndexChanged+=delegate{RenderDesk();};
   deskAll=B("Ligar as três redes",DeskAll,Tone.Primary,"play");deskRelease=B("Liberar compras",DeskFree,Tone.Quiet,"shield-check");deskRelease.Visible=false;
   Func<string,Control> toggle=chain=>PrefToggle(Chains.Find(chain).Name,()=>Studies.On(StudiesP2.Operate(chain)),on=>{Prefs.Studies[StudiesP2.Operate(chain)]=on;Studies.Use(Prefs.Studies);});
   var bar=Strip(new Control[]{deskAll}.Concat(StudiesP2.Networks.Select(toggle)).Concat(new Control[]{new Picker(deskPick,170,"Detalhes"),B("Regras",()=>DeskEdit(DeskPicked()),Tone.Quiet,"sliders-horizontal"),B("Limites",()=>DeskLimits(DeskPicked()),Tone.Quiet,"filter"),deskRelease}).ToArray());
   var low=new Deck(false,8).Add(Frame(deskSales),3,240).Add(Frame(deskText,8),2,220);return Stack(new Deck(true,8).AddFixed(Frame(deskGrid),150,110).Add(Frame(deskOpen),2,100).Add(low,3,140),bar);
  }
  DeskWork DeskPicked(){return desks==null?null:desks[Math.Max(0,deskPick.SelectedIndex)];}
  internal void DeskAll(){if(desks==null)return;if(storageFault){Say("As carteiras da BNB Chain não podem ser gravadas agora. Veja Diagnósticos.",DeskTitle);return;}autoScan.Checked=true;autoPaper.Checked=true;DeskSwitch(true);foreach(var w in desks)w.NextEntry=double.NegativeInfinity;RenderDesk();}
  void DeskFree(){var w=DeskPicked();if(w==null||!Confirm("O livro da carteira de "+w.Trader.Name+" foi recuperado depois de um dano. Confira o saldo e as posições antes. Liberar as compras simuladas?",DeskTitle,"Liberar"))return;string why=w.Trader.Release();if(why!=null)Say(why,DeskTitle);RenderDesk();}
  static string DeskState(DeskWork w,NetDeskView v){return w.Error!=null?"falha interna ("+w.Error+")":v.State;}
  void RenderDesk(){
   if(deskGrid==null||desks==null)return;var views=desks.Select(w=>w.Trader.View()).ToArray();var rows=new List<GridRow>();var a=Status();Func<string,string> cap=t=>string.IsNullOrEmpty(t)?Fmt.None:char.ToUpper(t[0])+t.Substring(1);
   foreach(var n in ActiveBookNames()){var w=Wallet(n);var sales=books[n].History.Where(x=>x.OutcomePnl.HasValue).ToArray();rows.Add(Money(new GridRow("bsc|"+n,"BNB Chain",a.Label,Fmt.Money(w.Cash),Fmt.Money(w.Equity),Fmt.Signed(w.Realized),Fmt.Signed(w.OpenPnl),w.Positions.ToString(),sales.Length.ToString(),sales.Count(x=>x.OutcomePnl>0).ToString(),NetUsd(2*(double)gas.Value),Names.Human(w.Halt??w.Issue??a.Detail)).Tint(1,a.Tint).Tip(9,"O valor configurado para o gás, na compra e na venda.").Tip(0,"Motor V7.4, "+Names.Label(n)+". Os detalhes ficam em Portfólio e Agente."),w.Realized,w.OpenPnl));}
   for(int i=0;i<views.Length;i++){
    var v=views[i];string why=v.LastFault??v.Block??(v.Reasons.Length>0?v.Reasons[0].Key+" ("+v.Reasons[0].Value+")":v.Watching.Length>0?string.Join(", ",v.Watching):"");double? open=v.Equity.HasValue?(double?)(v.Equity-v.Cash-v.Held.Sum(h=>h.Position.Cost)):null;
    rows.Add(Money(new GridRow(Path.GetFileName(desks[i].Old?DeskOldFolder:DeskFolder(v.Chain)),v.Name,cap(DeskState(desks[i],v)),Fmt.Money(v.Cash),Fmt.Money(v.Equity),Fmt.Signed(v.Realized),Fmt.Signed(open),(v.Unread?Fmt.None:v.Held.Length.ToString())+" de "+v.Rules.MaxPositions,v.Unread?Fmt.None:v.Closed.ToString(),v.Unread?Fmt.None:v.Wins.ToString(),v.CostUsd.HasValue?NetUsd(v.CostUsd):Fmt.None,cap(why)).Tint(1,v.Trouble||desks[i].Error!=null?Theme.Red:v.Working?Theme.Cyan:Theme.Text3).Tip(9,"O que a rede cobra para comprar e vender uma vez, com a parte esperada de falhas. "+(v.CostText??"Ainda não lido.")).Tip(10,cap(why)),v.Realized,open));
   }
   deskGrid.Sync(rows);var now=DateTime.UtcNow;
   var held=views.SelectMany(v=>v.Held.Select(h=>{var p=h.Position;return Money(new GridRow(p.Id,v.Name,p.Symbol,Fmt.Money(p.Spent),Fmt.Money(h.Net),Fmt.Change(h.WholePct),Fmt.Change(p.BestPct),Fmt.Change(p.WorstPct),Fmt.Span(now-p.Opened),p.Strategy,h.Isolated?"Isolada, conta como perda. "+h.Why:h.Why??(h.PriceAt==DateTime.MinValue?Fmt.None:Fmt.Ago(h.PriceAt)+", "+h.Origin)).Tip(1,p.Address).Tip(3,"O que uma venda de agora devolveria, com todos os custos."),h.WholePct,null,4);})).ToList();
   foreach(var n in ActiveBookNames())foreach(var p in books[n].Positions){double? net=MarkValue(p);double spent=p.InitialCost>0?p.InitialCost:p.Cost;double? pct=net.HasValue&&spent>0?(double?)((p.Proceeds+net-spent)/spent*100):null;held.Add(Money(new GridRow("bsc|"+n+"|"+p.Address,"BNB Chain",p.Symbol,Fmt.Money(spent),Fmt.Money(net),Fmt.Change(pct),Fmt.None,Fmt.None,Fmt.Span(now-p.Created.ToUniversalTime()),p.Strategy,net.HasValue?"Monitor de saídas":"Sem preço recente").Tip(1,p.Address),pct,null,4));}
   deskOpen.Sync(held);
   deskSales.Sync(views.SelectMany(v=>v.Sales.Select(s=>new{v.Name,S=s})).OrderByDescending(x=>x.S.At).Take(200).Select(x=>Money(new GridRow(x.S.Id,x.S.At.ToLocalTime().ToString("dd/MM HH:mm:ss"),x.Name,x.S.Symbol,x.S.Reason+(x.S.Last?"":" (parte)"),Fmt.Money(x.S.Received),Fmt.Signed(x.S.Last?x.S.TotalPnl:x.S.Pnl),Fmt.Change(x.S.Last?x.S.TotalPct:null)).Key(0,x.S.At.Ticks).Tip(2,x.S.Address),x.S.Last?x.S.TotalPnl:x.S.Pnl,null,5)).ToList());
   var pick=views[Math.Max(0,deskPick.SelectedIndex)];deskRelease.Visible=pick.Block!=null&&pick.Block.StartsWith("Livro danificado",StringComparison.Ordinal);SetText(deskText,DeskWords(pick,DeskState(desks[Math.Max(0,deskPick.SelectedIndex)],pick)));
  }
  GridRow Money(GridRow r,double? first,double? second,int column=4){if(first.HasValue)r.Tint(column,Sign(first));if(second.HasValue)r.Tint(column+1,Sign(second));return r;}
  internal static string DeskWords(NetDeskView v,string state){
   var b=new StringBuilder(v.Name+", operação simulada\r\n\r\nSituação: "+state+".\r\n");if(v.Block!=null)b.Append("Compras paradas: "+v.Block+".\r\n");if(v.LastFault!=null)b.Append("Falha: "+v.LastFault+".\r\n");if(v.Watching.Length>0)b.Append("Confirmando: "+string.Join(", ",v.Watching)+".\r\n");
   if(v.Funnel.Length>0){b.Append("\r\nÚltima avaliação\r\n");foreach(var x in v.Funnel)b.Append("  "+x.Key+": "+x.Value+"\r\n");}if(v.Reasons.Length>0){b.Append("\r\nPor que não comprou\r\n");foreach(var x in v.Reasons.Take(12))b.Append("  "+x.Value+"  "+x.Key+"\r\n");}
   var r=v.Rules;Func<double,string> n=x=>x.ToString("0.##",CultureInfo.InvariantCulture);b.Append("\r\nRegras em vigor\r\n  Entrada: "+Fmt.Money(r.Entry)+"\r\n  Alvo: vende "+n(r.PartialPct)+"% com +"+n(r.TakeProfit)+"%\r\n  Stop: "+n(r.Stop)+"%. Trailing: "+n(r.Trail)+" pontos\r\n  Prazo: "+r.MaxMinutes+" min\r\n  Posições: até "+r.MaxPositions+", com até "+Fmt.Money(r.Exposure)+"\r\n  Para as compras com: perda de "+Fmt.Money(r.DayLoss)+" no dia, "+r.LossRow+" perdas seguidas ou queda de "+n(r.DrawdownPct)+"%\r\n  Coorte: "+v.Cohort+"\r\n");
   b.Append("\r\nCusto da rede: "+(v.CostUsd.HasValue?NetUsd(v.CostUsd)+" por compra e venda, "+Fmt.Pct(v.CostUsd/r.Entry*100,1)+" da entrada. "+(v.CostText??""):v.CostText??"ainda não lido. Sem ele nada é comprado")+"\r\nSaldo inicial: "+Fmt.Money(v.Start)+". Nenhuma ordem real é enviada.\r\n");return b.ToString();
  }
  void DeskEdit(DeskWork w){
   if(w==null||w.Old)return;var r=w.Trader.Rules;bool begun=w.Trader.Started;using(var f=new Dialog("Regras em "+w.Trader.Name+", só simulação",560,430)){
    var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=7,Padding=Theme.Pad(14,10,14,4),BackColor=Theme.Panel};for(int i=0;i<4;i++)panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));for(int i=0;i<7;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));int at=0;
    Func<string,double,decimal,decimal,int,NumericUpDown> put=(name,value,min,max,digits)=>{var n=N((decimal)value,max,min,digits);panel.Controls.Add(L(name),at%2*2,at/2);panel.Controls.Add(new NumberField(n,104){Margin=Theme.Pad(0,3,8,5)},at%2*2+1,at/2);at++;return n;};
    var start=put("Saldo inicial US$",r.Start,10,1000000,2);var entry=put("Entrada US$",r.Entry,1,100000,2);var take=put("Alvo %",r.TakeProfit,1,1000,1);var stop=put("Stop %",r.Stop,1,95,1);var trail=put("Trailing, pontos",r.Trail,1,95,1);var time=put("Prazo, min",r.MaxMinutes,1,1440,0);var count=put("Posições máx.",r.MaxPositions,1,20,0);var room=put("Exposição máx. US$",r.Exposure,1,1000000,2);var day=put("Perda do dia US$",r.DayLoss,1,1000000,2);var row=put("Perdas seguidas",r.LossRow,1,50,0);var fall=put("Queda máxima %",r.DrawdownPct,1,100,1);
    var note=new Label{Dock=DockStyle.Fill,AutoSize=false,Height=Theme.S(74),ForeColor=Theme.Text2,Font=Theme.Ui(12.5),UseMnemonic=false,Text="Mudar uma regra começa outra amostra. As posições abertas saem pela regra da compra delas."+(begun?" O saldo inicial já foi usado e não muda mais.":"")};panel.Controls.Add(note,0,6);panel.SetColumnSpan(note,4);start.Enabled=!begun;
    var save=B("Salvar",delegate{f.ActiveControl=null;var next=r.Copy();if(!begun)next.Start=(double)start.Value;next.Entry=(double)entry.Value;next.TakeProfit=(double)take.Value;next.Stop=(double)stop.Value;next.Trail=(double)trail.Value;next.MaxMinutes=(int)time.Value;next.MaxPositions=(int)count.Value;next.Exposure=(double)room.Value;next.DayLoss=(double)day.Value;next.LossRow=(int)row.Value;next.DrawdownPct=(double)fall.Value;string why=DeskSave(w,next);if(why!=null){Say(why,"Regras não salvas");return;}f.DialogResult=DialogResult.OK;},Tone.Primary,"save");
    f.Controls.Add(panel);var foot=Strip(save,B("Cancelar",delegate{f.Close();}));foot.Dock=DockStyle.Bottom;foot.BackColor=Theme.BgAlt;foot.Padding=Theme.Pad(14,10,14,8);f.Controls.Add(foot);if(IsHandleCreated&&Visible)f.ShowDialog(this);
   }RenderDesk();
  }
  // What each profile asks of the market in this network. Another number is another sample, as with any other rule.
  static readonly string[] LimitNames={"Liquidez mínima, US$","Volume mínimo em 5 min, US$","Oportunidade mínima","Market cap mínimo, US$","Market cap máximo, US$","Idade mínima, min","Idade máxima, min"};
  void DeskLimits(DeskWork w){
   if(w==null||w.Old)return;var r=w.Trader.Rules;using(var f=new Dialog("Limites em "+w.Trader.Name+", só simulação",620,400)){int rows=LimitNames.Length;
    var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=rows+2,Padding=Theme.Pad(14,10,14,4),BackColor=Theme.Panel};panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,37));for(int i=0;i<3;i++)panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,21));for(int i=0;i<rows+2;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var all=new NumericUpDown[3,rows];decimal[] most={1000000000,1000000000,100,1000000000,1000000000000,525600,525600};for(int p=0;p<3;p++)panel.Controls.Add(L(r.Profiles[p].Name),p+1,0);
    for(int k=0;k<rows;k++){panel.Controls.Add(L(LimitNames[k]),0,k+1);for(int p=0;p<3;p++){var n=N((decimal)Limits(r.Profiles[p])[k],most[k],0,0);all[p,k]=n;panel.Controls.Add(new NumberField(n,112){Margin=Theme.Pad(0,3,8,5)},p+1,k+1);}}
    var note=new Label{Dock=DockStyle.Fill,AutoSize=false,Height=Theme.S(40),ForeColor=Theme.Text2,Font=Theme.Ui(12.5),UseMnemonic=false,Text="Vale o perfil mais cuidadoso que aceitar o token. Mudar um limite começa outra amostra."};panel.Controls.Add(note,0,rows+1);panel.SetColumnSpan(note,4);
    var save=B("Salvar",delegate{f.ActiveControl=null;var next=r.Copy();next.Profiles=Enumerable.Range(0,3).Select(p=>WithLimits(r.Profiles[p].Name,Enumerable.Range(0,rows).Select(k=>(double)all[p,k].Value).ToArray())).ToArray();string why=DeskSave(w,next);if(why!=null){Say(why,"Limites não salvos");return;}f.DialogResult=DialogResult.OK;},Tone.Primary,"save");
    f.Controls.Add(panel);var foot=Strip(save,B("Cancelar",delegate{f.Close();}));foot.Dock=DockStyle.Bottom;foot.BackColor=Theme.BgAlt;foot.Padding=Theme.Pad(14,10,14,8);f.Controls.Add(foot);if(IsHandleCreated&&Visible)f.ShowDialog(this);
   }RenderDesk();
  }
  internal static double[] Limits(NetProfile p){return new[]{p.MinLiq,p.MinVol,p.MinScore,p.MinCap,p.MaxCap,p.MinAge,p.MaxAge};}
  internal static NetProfile WithLimits(string name,double[] v){return new NetProfile{Name=name,MinLiq=v[0],MinVol=v[1],MinScore=v[2],MinCap=v[3],MaxCap=v[4],MinAge=v[5],MaxAge=v[6]};}
  internal string DeskSave(DeskWork w,NetRules next){
   if(w==null||w.Old)return "A carteira anterior não compra mais, e as regras dela não mudam.";
   if(next==null||next.Chain!=w.Trader.Chain)return "As regras pertencem a outra rede.";
   var current=w.Trader.Rules;if(w.Trader.Started&&next.Start!=current.Start)return "O saldo inicial já foi utilizado e não pode ser alterado.";
   next.Scenario=NetRules.ScenarioOf(next.Start);string why=next.Flaw();if(why!=null)return "Revise os valores: "+why+".";
   if(w.RulesFault==null&&next.Key()==current.Key())return null; // opening and saving unchanged must not clear the confirmations
   try{Directory.CreateDirectory(Path.GetDirectoryName(w.RulesPath));Atomic(w.RulesPath,js.Serialize(next));}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;return e.Message;}
   string before=w.Trader.Cohort;why=w.Trader.Change(next);if(why!=null)return why;w.RulesFault=null;if(w.Trader.Cohort!=before)DiagnosticsLog.Write("redes_regras","rede,antes,depois,regras",w.Trader.Chain,before,w.Trader.Cohort,next.Key());return null;
  }

  // ---- Report and files
  partial void DeskReport(List<StudyReport> to){if(desks==null)return;var used=desks.Where(w=>Studies.On(w.Switch)||w.Trader.Started).ToArray();if(used.Length>0)to.Add(new StudyReport{Front="P2-A",Title="Operação nas redes",Text=string.Join("\r\n----\r\n\r\n",used.Select(w=>{var v=w.Trader.View();return DeskWords(v,DeskState(w,v))+DeskMoney(v);}))});}
  static string DeskMoney(NetDeskView v){return v.Unread?"\r\nCarteira: não lida. Saldo, posições e operações desconhecidos.\r\n":"\r\nCarteira: saldo "+Fmt.Money(v.Cash)+", patrimônio "+Fmt.Money(v.Equity)+", realizado "+Fmt.Signed(v.Realized)+", "+v.Held.Length+" abertas, "+v.Closed+" encerradas, "+v.Wins+" com ganho.\r\n";}
  // The simulated operations, without any path of the computer.
  partial void DeskExport(string stage){
   if(desks==null)return;foreach(var w in desks.Where(x=>x.Trader.Started)){
    string home=w.Old?DeskOldFolder:DeskFolder(w.Trader.Chain),to=Path.Combine(stage,"redes-paper",Path.GetFileName(home));Directory.CreateDirectory(to);var v=w.Trader.View();File.WriteAllText(Path.Combine(to,"resumo.txt"),DeskWords(v,DeskState(w,v))+DeskMoney(v),new UTF8Encoding(true));
    foreach(string name in new[]{NetBook.Name,"regras.json"}){string from=Path.Combine(home,name);if(File.Exists(from))using(var a=new FileStream(from,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var b=File.Create(Path.Combine(to,name)))a.CopyTo(b);}
   }
  }
 }
}
