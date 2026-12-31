using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Totals of the period and how the closed positions are spread by return.
 public sealed class PerformancePanel:Surface {
  BookStats data;double? open;string note="";double?[] returns=new double?[0];
  public static readonly string[] Ranges={"Acima de +100%","+30% a +100%","0% a +30%","-20% a 0%","Abaixo de -20%"};static readonly Color[] Tints={Theme.Green,Theme.Mix(Theme.Green,Theme.Panel,.82),Theme.Mix(Theme.Green,Theme.Panel,.5),Theme.Mix(Theme.Red,Theme.Panel,.55),Theme.Red};
  public static int Range(double percent){return percent>100?0:percent>=30?1:percent>0?2:percent>=-20?3:4;}
  public readonly ActionButton Share=new ActionButton("Compartilhar PnL geral",null,Tone.Ghost){OnColor=Theme.Focus,On=true};
  public PerformancePanel(){Dock=DockStyle.Fill;AccessibleName="Desempenho do período";Controls.Add(Share);}
  protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);const string full="Compartilhar PnL geral";int title=Theme.S(Theme.Gutter+8)+Draw.Width("Desempenho",Theme.Ui(13,true));
   Share.Text=full;Share.Fit();if(Width-Share.Width-Theme.S(10)<title){Share.Text="PnL geral";Share.Fit();}Share.AccessibleName=full;Share.Invalidate();Share.Location=new Point(Math.Max(0,Width-Share.Width-Theme.S(10)),Theme.S(6));}
  public void Set(BookStats p,double? unrealized,IEnumerable<double?> percents,string text){data=p;open=unrealized;returns=percents.ToArray();note=text??"";Invalidate();}
  protected override void Render(Graphics g){
   int pad=Theme.S(Theme.Gutter),w=Width-2*pad,y=0,row=Theme.S(Height>=Theme.S(330)?25:19);Draw.Text(g,"Desempenho",Theme.Ui(13,true),new Rectangle(pad,Theme.S(6),Math.Max(0,Share.Left-pad),Theme.S(34)),Theme.Text);if(data==null)return;Draw.Text(g,note,Theme.Ui(12),new Rectangle(pad,Theme.S(38),w,Theme.S(17)),data.Few?Theme.Amber:Theme.Text3);y=Theme.S(58);
   Action<string,string,Color> line=(label,value,tint)=>{Draw.Text(g,label,Theme.Ui(12.5),new Rectangle(pad,y,w,row),Theme.Text2);Draw.Text(g,value,Theme.Ui(12.5,true),new Rectangle(pad+w/4,y,w-w/4,row),tint,2);y+=row;};
   Func<double?,Color> sign=v=>!v.HasValue?Theme.Text3:v>0?Theme.Green:v<0?Theme.Red:Theme.Text2;
   line("PnL realizado",data.Trades==0?Fmt.None:Fmt.Signed(data.Realized),data.Trades==0?Theme.Text3:sign(data.Realized));line("PnL não realizado",Fmt.Signed(open),sign(open));string trades=data.Buys+" compras, "+data.Sells+" vendas",all=data.Trades+"  ("+trades+")";line("Operações",Draw.Width(all,Theme.Ui(12.5,true))+Draw.Width("Operações",Theme.Ui(12.5))+Theme.S(10)<w?all:Draw.Width(trades,Theme.Ui(12.5,true))+Draw.Width("Operações",Theme.Ui(12.5))+Theme.S(10)<w?trades:data.Trades.ToString(),Theme.Text);string wins=data.Closed==0?Fmt.None:Fmt.Pct(data.WinRate,0)+"  ("+data.Wins+" de "+data.Closed+")";line(Draw.Width(wins,Theme.Ui(12.5,true))+Draw.Width("Taxa de acerto",Theme.Ui(12.5))+Theme.S(10)<w?"Taxa de acerto":"Acerto",wins,data.Closed==0?Theme.Text3:Theme.Text);
   y+=Theme.S(8);var known=returns.Where(x=>x.HasValue).Select(x=>x.Value).ToArray();if(known.Length==0){Draw.Text(g,"Nenhuma posição encerrada no período",Theme.Ui(12),new Rectangle(pad,y,w,row),Theme.Text3);return;}
   var count=new int[5];foreach(double r in known)count[Range(r)]++;int x0=pad,left=known.Length,room=w;for(int i=0;i<5;i++){if(count[i]==0)continue;int bw=(int)Math.Round((double)room*count[i]/left);Draw.Fill(g,new Rectangle(x0,y,Math.Max(1,bw-1),Theme.S(6)),Tints[i]);x0+=bw;room-=bw;left-=count[i];}y+=Theme.S(12);
   for(int i=0;i<5&&y+row<=Height;i++){Draw.Fill(g,new Rectangle(pad,y+(row-Theme.S(7))/2+1,Theme.S(7),Theme.S(7)),Tints[i]);Draw.Text(g,Ranges[i],Theme.Ui(12),new Rectangle(pad+Theme.S(14),y,w/2+Theme.S(30),row),Theme.Text2);Draw.Text(g,count[i].ToString(),Theme.Ui(12,true),new Rectangle(pad+w/2,y,w-w/2,row),count[i]>0?Theme.Text:Theme.Text3,2);y+=row;}
  }
 }

 public sealed class DayResult {public double Pnl;public int Sales,Closed,Wins;}
 // One month of realized results, by the local day of each sale.
 public sealed class ResultCalendar:Surface {
  static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");public Dictionary<DateTime,DayResult> Days=new Dictionary<DateTime,DayResult>();public DateTime Month=DateTime.Now.Date;public DateTime? Selected;public Action<DateTime> Picked;public bool Small;
  public ResultCalendar(){Dock=DockStyle.Fill;AccessibleName="Calendário de resultados";}
  public static Dictionary<DateTime,DayResult> Group(IEnumerable<LedgerPosition> positions){
   var days=new Dictionary<DateTime,DayResult>();foreach(var p in positions)foreach(var t in p.Trades)if(t.Side==Ledger.Sale&&t.Pnl.HasValue){DayResult d;var key=t.Time.ToLocalTime().Date;if(!days.TryGetValue(key,out d))days[key]=d=new DayResult();d.Pnl+=t.Pnl.Value;d.Sales++;if(t.OutcomePnl.HasValue){d.Closed++;if(t.OutcomePnl>0)d.Wins++;}}return days;
  }
  // The amount of a day in a narrow cell. A cut number would read as another one, so the whole month gets smaller, then loses a digit, and at last only the sign stays. The tip has the exact value.
  static string Short(double pnl,string digits){string sign=pnl>0?"+":pnl<0?"-":"";return digits==null?sign:sign+Math.Abs(pnl).ToString(digits,CultureInfo.InvariantCulture);}
  static string Digits(DayResult[] days,int room,out double size){foreach(var digits in new[]{"0.00","0.0"})foreach(double s in new[]{12,11,10})if(days.All(d=>Draw.Width(Short(d.Pnl,digits),Theme.Ui(s))<=room)){size=s;return digits;}size=12;return null;}
  public void Move(int months){Month=Month.AddMonths(months);Invalidate();}
  protected override void Render(Graphics g){
   int pad=Theme.S(Theme.Gutter),head=Theme.S(Small?41:44),names=Theme.S(Small?17:20);var first=new DateTime(Month.Year,Month.Month,1);string title=first.ToString("MMMM 'de' yyyy",Br);title=char.ToUpper(title[0],Br)+title.Substring(1);
   int nx=Width-pad-Theme.S(28),px=nx-Theme.S(32),by=Theme.S(9),side=Theme.S(28),end=px-Theme.S(8);foreach(var b in new[]{new{X=px,Id="prev",Icon="chevron-left",Step=-1,Tip="Mês anterior"},new{X=nx,Id="next",Icon="chevron-right",Step=1,Tip="Próximo mês"}}){var r=new Rectangle(b.X,by,side,side);int step=b.Step;if(Hot(b.Id))Draw.Box(g,r,Theme.Hover,null,8);Icons.Paint(g,b.Icon,b.X+Theme.S(7),by+Theme.S(7),14,Hot(b.Id)?Theme.Text:Theme.Text2);Hit(r,b.Id,()=>Move(step),b.Tip);}
   int tw=Draw.Width(title,Theme.Ui(Small?13:14,true))+Theme.S(10);Draw.Text(g,title,Theme.Ui(Small?13:14,true),new Rectangle(pad,0,tw,head),Theme.Text);var month=Days.Where(d=>d.Key>=first&&d.Key<first.AddMonths(1)).Select(d=>d.Value).ToArray();int x0=pad+tw;
   if(month.Length>0){double total=month.Sum(d=>d.Pnl);string sum=Fmt.Signed(total);int sw=Draw.Width(sum,Theme.Ui(13,true))+Theme.S(12);if(x0+sw<=end+Theme.S(12))Draw.Text(g,sum,Theme.Ui(13,true),new Rectangle(x0,0,sw,head),total>0?Theme.Green:total<0?Theme.Red:Theme.Text2);if(!Small)Draw.Text(g,month.Count(d=>d.Pnl>0)+" dias positivos, "+month.Count(d=>d.Pnl<0)+" negativos",Theme.Ui(12.5),new Rectangle(x0+sw,0,Math.Max(0,end-x0-sw),head),Theme.Text3);}else Draw.Text(g,Small?"sem vendas":"Nenhuma venda neste mês",Theme.Ui(12),new Rectangle(x0,0,Math.Max(0,end-x0),head),Theme.Text3);
   int lead=((int)first.DayOfWeek+6)%7,count=DateTime.DaysInMonth(first.Year,first.Month),weeks=(lead+count+6)/7,gap=Theme.S(4),cw=(Width-2*pad-6*gap)/7,ch=(Height-head-names-pad-(weeks-1)*gap)/weeks;string[] week={"seg","ter","qua","qui","sex","sáb","dom"};if(cw<Theme.S(20)||ch<Theme.S(8))return;
   for(int i=0;i<7;i++)Draw.Text(g,week[i],Theme.Ui(11),new Rectangle(pad+i*(cw+gap),head-Theme.S(4),cw,names),Theme.Text3,1);double size;string digits=Digits(month,ch>=Theme.S(33)?cw-Theme.S(5):cw-Theme.S(26),out size);double top=month.Length==0?1:Math.Max(.01,month.Max(d=>Math.Abs(d.Pnl)));
   for(int n=1;n<=count;n++){
    var day=first.AddDays(n-1);int at=lead+n-1;var box=new Rectangle(pad+at%7*(cw+gap),head+names+at/7*(ch+gap),cw,ch);DayResult d;bool has=Days.TryGetValue(day,out d);var tint=!has?Theme.Card:d.Pnl>0?Theme.Green:d.Pnl<0?Theme.Red:Theme.Text3;string id="d"+n;
    Draw.Box(g,box,has?Theme.Mix(tint,Theme.Panel,.14+.30*Math.Abs(d.Pnl)/top):day>DateTime.Now.Date?Theme.Bg:Theme.BgAlt,Selected==day&&!Small?Theme.Focus:Hot(id)&&has?Theme.Text2:day>DateTime.Now.Date?Theme.Border:(Color?)null,6);bool today=day==DateTime.Now.Date;
    if(ch>=Theme.S(15))Draw.Text(g,n.ToString(),Theme.Ui(12,today),new Rectangle(box.X+Theme.S(6),box.Y+Theme.S(ch<Theme.S(30)?0:3),cw,Math.Min(ch,Theme.S(16))),today?Theme.Focus:has?Theme.Text:Theme.Text3);if(!has)continue;
    if(Small){bool low=ch>=Theme.S(33);Draw.Text(g,Short(d.Pnl,digits),Theme.Ui(size),new Rectangle(box.X+Theme.S(2),low?box.Bottom-Theme.S(19):box.Y,cw-Theme.S(5),low?Theme.S(17):ch),Theme.Text,2);}
    else{bool tall=ch>=Theme.S(52);Draw.Text(g,Fmt.Signed(d.Pnl),Theme.Ui(tall?14:12,true),new Rectangle(box.X+Theme.S(4),tall?box.Bottom-Theme.S(41):box.Y,cw-Theme.S(12),tall?Theme.S(20):ch),Theme.Text,2);if(tall)Draw.Text(g,d.Sales+(d.Sales==1?" venda":" vendas"),Theme.Ui(12),new Rectangle(box.X+Theme.S(4),box.Bottom-Theme.S(22),cw-Theme.S(12),Theme.S(16)),Theme.Text2,2);}
    Hit(box,id,()=>{Selected=day;Invalidate();if(Picked!=null)Picked(day);},()=>new Tip(day.ToString("dddd, d 'de' MMMM",Br)).Row("PnL realizado",Fmt.Signed(d.Pnl),tint).Row("Vendas",d.Sales.ToString()).Row("Encerradas",d.Closed.ToString()).Row("Com lucro",d.Closed==0?Fmt.None:d.Wins+" de "+d.Closed));
   }
  }
 }

 public partial class MainForm {
  // ---- Positions of the wallet on the screen, rebuilt once per change of the history.
  Book ledgerBook;int ledgerTrades,ledgerOpen;List<LedgerPosition> ledgerRows=new List<LedgerPosition>();
  internal List<LedgerPosition> Positions(){if(ledgerBook!=book||ledgerTrades!=book.History.Count||ledgerOpen!=book.Positions.Count){ledgerRows=Ledger.Build(book);ledgerBook=book;ledgerTrades=book.History.Count;ledgerOpen=book.Positions.Count;}return ledgerRows;}
  Period? customPeriod;TextField periodFrom,periodTo;ActionButton periodApply;
  Period ShownPeriod(){return period==4&&customPeriod.HasValue?customPeriod.Value:period<3?new Period(DateTime.UtcNow.AddDays(-PeriodDays[period]),DateTime.MaxValue):Period.All;}
  void PickPeriod(int n){
   period=n;foreach(var b in periodButtons){b.On=b==periodButtons[n];b.Invalidate();}bool custom=n==4;foreach(var c in new Control[]{periodFrom,periodTo,periodApply})bookBar.Show(c,custom);
   if(custom&&!customPeriod.HasValue){periodFrom.Text=DateTime.Now.AddDays(-7).ToString("dd/MM/yyyy");periodTo.Text=DateTime.Now.ToString("dd/MM/yyyy");ApplyPeriod();return;}RenderBook();
  }
  void ApplyPeriod(){var p=Period.Parse(periodFrom.Text,periodTo.Text);if(!p.HasValue){Notify("Use datas como 25/12/2026, com o início antes do fim.","info",Theme.Amber,false);return;}customPeriod=p;RenderBook();}
  void PickDay(DateTime day){customPeriod=Period.Days(day,day);periodFrom.Text=periodTo.Text=day.ToString("dd/MM/yyyy");PickPeriod(4);}

  // Results of different engine versions are different experiments, so the choice is always visible.
  const string AllEngines="Todas",AllSetups="Todas";ComboBox engineView,setupView;bool viewFilling;
  void FillViews(){
   viewFilling=true;Action<ComboBox,string,IEnumerable<string>> fill=(box,all,items)=>{var list=new[]{all}.Concat(items).ToArray();if(!list.SequenceEqual(box.Items.Cast<string>())){string old=Convert.ToString(box.SelectedItem);box.Items.Clear();box.Items.AddRange(list);box.SelectedItem=list.Contains(old)?old:all;}};
   fill(engineView,AllEngines,Positions().Select(p=>p.Engine??"Legado").Distinct().OrderByDescending(x=>x,StringComparer.Ordinal));fill(setupView,AllSetups,Positions().Select(p=>p.Strategy??"Manual").Distinct().OrderBy(x=>x,StringComparer.Ordinal));viewFilling=false;
  }
  IEnumerable<LedgerPosition> Chosen(){string engine=Convert.ToString(engineView.SelectedItem),setup=Convert.ToString(setupView.SelectedItem);return Positions().Where(p=>(engineView.SelectedIndex<=0||(p.Engine??"Legado")==engine)&&(setupView.SelectedIndex<=0||(p.Strategy??"Manual")==setup));}
  bool Narrowed{get{return engineView.SelectedIndex>0||setupView.SelectedIndex>0;}}

  // ---- Closed positions, with every trade of the selected one.
  Grid closedGrid,legGrid;TextField closedSearch;Label closedCount,legNote;string closedPick;bool closedFilling;
  Control BuildClosed(){
   closedGrid=G("Encerrada em","Token","Estratégia","Perfil","Comprado","Vendido","PnL líquido","Retorno","Operações","Duração","Custos","Motivo da saída","Cartão").Widths(82,75,100,80,65,65,75,62,65,58,60,170,100).Right(4,5,6,7,8,9,10).Link(12,x=>ShareKey(x as string));closedGrid.Empty="Nenhuma posição encerrada neste período.";
   legGrid=G("Data","Operação","Valor","PnL desta venda","Preço usado","Custos","Fonte do preço","Motivo").Widths(85,95,65,85,75,60,100,230).Right(2,3,4,5);legGrid.Fixed=true;legGrid.Empty="Escolha uma posição para ver cada compra e venda.";closedSearch=new TextField(210,"Token, contrato ou motivo","search");closedSearch.Box.TextChanged+=delegate{RenderClosed();};closedCount=L("");legNote=L("");
   closedGrid.SelectionChanged+=delegate{if(closedFilling||closedGrid.SelectedRows.Count==0)return;if(!closedGrid.Focused){closedFilling=true;closedGrid.Mark(closedPick);closedFilling=false;return;}closedPick=closedGrid.SelectedRows[0].Tag as string;ShowLegs();};
   closedGrid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;var p=Positions().FirstOrDefault(x=>x.Key==closedGrid.Rows[e.RowIndex].Tag as string);if(p!=null&&!string.IsNullOrEmpty(p.Address))OpenAddress(p.Address);};
   legGrid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0)TradeDetail(legGrid.Rows[e.RowIndex].Tag as Trade);};
   var body=new Deck(true,8);body.Add(Frame(closedGrid),2,150).Add(Stack(Frame(legGrid),Strip(legNote)),1,120);return Stack(body,Strip(closedSearch,B("Investigar operação",()=>OpenCase(BookName(),Positions().FirstOrDefault(x=>x.Key==closedPick)),Tone.Quiet,"search"),B("Compartilhar",()=>ShareKey(closedPick),Tone.Quiet,"share"),B("Exportar posições (CSV)",()=>SaveCsv("bnb-posicoes-"+Names.Plain(BookName()).Replace('/','-').Replace(' ','-').ToLowerInvariant()+".csv",WritePositions),Tone.Quiet,"download"),closedCount));
  }
  void RenderClosed(){
   if(closedGrid==null||!Showing("Portfólio"))return;string q=closedSearch.Text.Trim();Func<string,bool> has=x=>x!=null&&x.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;var when=ShownPeriod();
   var found=Chosen().Where(p=>!p.Open&&p.Closed!=DateTime.MinValue&&when.Has(p.Closed)&&(q.Length==0||has(p.Symbol)||has(p.Address)||has(p.ExitReason))).OrderByDescending(p=>p.Closed).ToArray();
   closedFilling=true;closedGrid.Sync(found.Take(1000).Select(p=>new GridRow(p.Key,p.Closed.ToLocalTime().ToString("dd/MM HH:mm"),p.Symbol,Names.Label(p.Strategy??"Manual"),p.Profile??"",p.NoEntry?Fmt.None:Fmt.Money(p.Bought),Fmt.Money(p.Sold),Fmt.Signed(p.Net),Fmt.Change(p.Percent),p.Buys+" / "+p.Sells,Fmt.Age(p.Minutes),Fmt.Money(p.Costs),Names.Human(p.ExitReason),"Compartilhar").Tint(12,Theme.Focus).Key(0,p.Closed.Ticks).Key(8,p.Buys+p.Sells).Tint(6,Sign(p.Net)).Tint(7,Sign(p.Percent)).Tint(10,Theme.Text2).Tip(8,p.Buys+" compras e "+p.Sells+" vendas").Tip(10,p.Costs.HasValue?"Gas, taxa, imposto, desvio e impacto de todas as operações. Já descontado do PnL.":"Há operações sem o registro dos custos.").Tip(11,Names.Human(p.ExitReason)).Tint(1,p.Issue==null?Theme.Text:Theme.Amber).Tip(1,p.Issue)).ToArray());
   if(closedPick==null||!found.Any(p=>p.Key==closedPick))closedPick=found.Length==0?null:found[0].Key;closedGrid.Mark(closedPick);closedFilling=false;int issues=found.Count(p=>p.Issue!=null);
   closedCount.Text=found.Length==0?"":found.Length+(found.Length==1?" posição":" posições")+(found.Length>1000?", mostrando as 1000 mais recentes":"")+(issues>0?". "+issues+" com registro incompleto, em amarelo":"")+". Duplo clique abre o token.";ShowLegs();
  }
  void ShowLegs(){
   var p=Positions().FirstOrDefault(x=>x.Key==closedPick);if(p==null){legGrid.Sync(new GridRow[0]);legNote.Text="";return;}
   legGrid.Sync(p.Trades.Select((t,i)=>new GridRow(t,t.Time.ToLocalTime().ToString("dd/MM HH:mm:ss"),t.Side==Ledger.Purchase?"Compra":t.OutcomePnl.HasValue?"Venda final":"Venda parcial",Fmt.Money(t.Amount),t.Side==Ledger.Purchase?"":Fmt.Signed(t.Pnl),Fmt.Price(t.FillPrice),Fmt.Money(t.Costs==null?(double?)null:t.Costs.Total()),t.QuoteSource??Fmt.None,Names.Human(t.Thesis)).Tint(1,t.Side==Ledger.Purchase?Theme.Text:Theme.Text2).Tint(3,Sign(t.Pnl)).Tint(5,Theme.Text2).Tint(6,Theme.Text2).Tip(7,Names.Human(t.Thesis))).ToArray());
   legNote.Text=p.Symbol+": comprado "+(p.NoEntry?Fmt.None:Fmt.Money(p.Bought))+", vendido "+Fmt.Money(p.Sold)+", líquido "+Fmt.Signed(p.Net)+". "+(p.Issue??"");legNote.ForeColor=p.Issue==null?Theme.Text2:Theme.Amber;
  }
  void WritePositions(string path){
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){w.WriteLine("carteira,versao,token,ca,par,setup,perfil,abertura_utc,encerramento_utc,situacao,compras,vendas,comprado_usd,vendido_usd,pnl_liquido_usd,retorno_pct,duracao_min,custos_usd,mc_entrada_usd,motivo_saida,observacao");
    foreach(var p in Positions())w.WriteLine(string.Join(",",new[]{Csv(BookName()),Csv(p.Engine??"Legado"),Csv(p.Symbol),Csv(p.Address),Csv(p.Pair),Csv(p.Strategy??"Manual"),Csv(p.Profile),Csv(p.NoEntry?"":D(p.Opened)),Csv(p.Open?"":D(p.Closed)),Csv(p.Open?"Aberta":p.Unfinished?"Encerramento sem registro":"Encerrada"),p.Buys.ToString(),p.Sells.ToString(),p.NoEntry?"":Raw(p.Bought),Raw(p.Sold),Raw(p.Net),Raw(p.Percent),Raw(p.Minutes),Raw(p.Costs),Raw(p.EntryMC),Csv(p.ExitReason),Csv(p.Issue)}));}
  }

  // ---- BookStats of the period, by group, with the best and the worst positions.
  FigureStrip performanceFigures;Grid groupGrid,bestGrid,worstGrid;ComboBox groupBy;Label performanceNote;
  static readonly string[] Groups={"Estratégia","Perfil","Narrativa","Versão do motor","Faixa de market cap","Motivo da saída","Dia da semana","Hora da saída","Carteira"};
  Control BuildPerformance(){
   performanceFigures=new FigureStrip(126);groupGrid=G("Grupo","Encerradas","Acertos","PnL líquido","Retorno","Profit factor","Expectativa","Ganho médio","Perda média","Melhor","Pior","Amostra").Widths(150,65,58,75,62,75,75,75,75,65,65,90).Right(1,2,3,4,5,6,7,8,9,10);groupGrid.Empty="Nenhuma posição encerrada neste período.";
   Func<Grid> rank=()=>{var g=G("Token","Encerrada em","PnL líquido","Retorno","Motivo").Widths(75,80,75,62,150).Right(2,3);g.Fixed=true;g.Empty="Nenhuma posição neste período.";g.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;closedPick=g.Rows[e.RowIndex].Tag as string;portfolioPages.Index=6;};return g;};bestGrid=rank();worstGrid=rank();
   groupBy=Choice(Groups);groupBy.SelectedIndex=0;groupBy.SelectedIndexChanged+=delegate{RenderPerformance();};performanceNote=L("");performanceNote.MaximumSize=new Size(Theme.S(1100),0);
   var ranks=new Deck(false,8);ranks.Add(Stack(Frame(bestGrid),Strip(Heading("Melhores operações"))),1,280).Add(Stack(Frame(worstGrid),Strip(Heading("Piores operações"))),1,280);var body=new Deck(true,8);body.Add(Stack(Frame(groupGrid),Strip(new Picker(groupBy,250,"Agrupar por"))),1.2,150).Add(ranks,1,130);return Stack(body,performanceFigures,Strip(performanceNote));
  }
  static string GroupOf(LedgerPosition p,int by){
   var end=p.Closed.ToLocalTime();switch(by){case 0:return Names.Label(p.Strategy??"Manual");case 1:return p.Profile??"Sem perfil";case 2:return string.IsNullOrEmpty(p.Narrative)?"Sem registro":Names.Label(p.Narrative);case 3:return p.Engine??"Legado";case 4:return PortfolioRules.Band(p.EntryMC);case 5:return ExitGroup(p.ExitReason);case 6:return CultureInfo.GetCultureInfo("pt-BR").DateTimeFormat.GetDayName(end.DayOfWeek);default:return (end.Hour/4*4).ToString("00")+"h a "+(end.Hour/4*4+4).ToString("00")+"h";}
  }
  // The engine writes "Saida virtual: reason (detail)". The detail changes with each sale and would split the group.
  internal static string ExitGroup(string thesis){string s=thesis??"";int at=s.IndexOf(':');if(at>=0&&s.StartsWith("Saida virtual",StringComparison.Ordinal))s=s.Substring(at+1);int cut=s.IndexOfAny(new[]{'(',','});if(cut>0)s=s.Substring(0,cut);s=s.Trim();if(s.Length==0)return "Sem registro";s=Names.Human(s);return char.ToUpper(s[0])+s.Substring(1);}
  static GridRow GroupLine(string name,BookStats r){return new GridRow(name,name,r.Closed,Fmt.Pct(r.WinRate,0),r.Closed==0?Fmt.None:Fmt.Signed(r.NetClosed),Fmt.Change(r.ReturnPct),r.FactorText,Fmt.Signed(r.Expectancy),Fmt.Signed(r.AverageGain),Fmt.Signed(r.AverageLoss),Fmt.Signed(r.Best),Fmt.Signed(r.Worst),r.Few?"insuficiente":"20 ou mais").Tint(3,Sign(r.Closed==0?(double?)null:r.NetClosed)).Tint(4,Sign(r.ReturnPct)).Tint(6,Sign(r.Expectancy)).Tint(7,Theme.Text2).Tint(8,Theme.Text2).Tint(11,r.Few?Theme.Amber:Theme.Text2);}
  void RenderPerformance(){
   if(groupGrid==null||!Showing("Portfólio")||portfolioPages.Index!=7)return;var when=ShownPeriod();var set=Chosen().ToArray();var r=BookStats.Of(set,when);double? fall=Narrowed?null:EquityHistory.Drawdown(EquityIn(BookName(),when));string sample=r.Few?r.Closed+" de 20, insuficiente":r.Closed+" encerradas";
   performanceFigures.Set(new Figure("PnL realizado",r.Trades==0?Fmt.None:Fmt.Signed(r.Realized),r.Trades==0?(Color?)null:Sign(r.Realized),r.Sells+" vendas","Soma das vendas do período, parciais incluídas, depois de todos os custos."),new Figure("Total comprado",Fmt.Money(r.Bought),null,r.Buys+" compras"),new Figure("Total vendido",Fmt.Money(r.Sold),null,r.Sells+" vendas","Valor recebido depois de taxa, gas, imposto, desvio e impacto."),new Figure("Retorno",Fmt.Change(r.ReturnPct),r.ReturnPct.HasValue?Sign(r.ReturnPct):(Color?)null,"sobre o investido","Resultado líquido das posições encerradas ÷ valor investido nelas."),
    new Figure("Taxa de acerto",Fmt.Pct(r.WinRate,0),null,sample),new Figure("Profit factor",r.FactorText,null,"ganhos ÷ perdas","Sem nenhuma perda na amostra, a divisão não existe."),new Figure("Expectativa",Fmt.Signed(r.Expectancy),r.Expectancy.HasValue?Sign(r.Expectancy):(Color?)null,"por operação","Resultado médio por posição encerrada: taxa de acerto × ganho médio − taxa de perda × perda média."),
    new Figure("Drawdown máximo",Fmt.Pct(fall),null,Narrowed?"só da carteira toda":"do patrimônio","Maior queda desde um pico anterior, com os valores registrados no período. "+(Narrowed?"Com filtro de estratégia ou versão, use a queda do PnL ao lado.":EquitySince(BookName()))),new Figure("Queda do PnL",r.FallUsd.HasValue?Fmt.Money(r.FallUsd):Fmt.None,null,"no acumulado","Maior queda do resultado acumulado, contando só posições encerradas."),new Figure("Custos",Fmt.Money(r.Costs),null,r.Costs.HasValue?"já descontados":r.Trades==0?null:"registro parcial","Soma dos custos de todas as operações do período. Fica ND quando alguma operação não tem o registro."));
   int by=groupBy.SelectedIndex;IEnumerable<GridRow> rows;
   if(by==8){string old=Convert.ToString(engineView.SelectedItem);rows=books.Select(b=>GroupLine(Names.Label(b.Key),BookStats.Of(Ledger.Build(b.Value).Where(p=>(engineView.SelectedIndex<=0||(p.Engine??"Legado")==old)&&(setupView.SelectedIndex<=0||(p.Strategy??"Manual")==Convert.ToString(setupView.SelectedItem))),when)));}
   else rows=set.Where(p=>!p.Open&&p.Net.HasValue&&when.Has(p.Closed)).GroupBy(p=>GroupOf(p,by)).OrderByDescending(g=>g.Count()).Select(g=>GroupLine(g.Key,BookStats.Of(g,when)));groupGrid.Sync(rows.ToArray());
   var ended=set.Where(p=>!p.Open&&p.Net.HasValue&&when.Has(p.Closed)).ToArray();Action<Grid,IEnumerable<LedgerPosition>> show=(g,list)=>g.Sync(list.Take(10).Select(p=>new GridRow(p.Key,p.Symbol,p.Closed.ToLocalTime().ToString("dd/MM HH:mm"),Fmt.Signed(p.Net),Fmt.Change(p.Percent),ExitGroup(p.ExitReason)).Tint(2,Sign(p.Net)).Tint(3,Sign(p.Percent)).Tip(4,Names.Human(p.ExitReason))).ToArray());
   show(bestGrid,ended.Where(p=>p.Net>0).OrderByDescending(p=>p.Net));show(worstGrid,ended.Where(p=>p.Net<0).OrderBy(p=>p.Net));
   performanceNote.Text=(r.Engines>1?"O período mistura "+r.Engines+" versões do motor, que são experimentos diferentes. Escolha uma versão para comparar. ":"")+(r.Few?"Amostra insuficiente: "+r.Closed+" de 20 posições encerradas. Os números descrevem o que aconteceu e não indicam desempenho futuro. ":"")+(r.Unknown>0?r.Unknown+" posições sem resultado conhecido ficaram fora. ":"")+(by==2?"A narrativa da entrada ainda não é gravada nas operações desta versão. ":"")+(by==8?"Carteiras são experimentos separados e nunca são somadas.":"");performanceNote.Visible=performanceNote.Text.Length>0;performanceNote.ForeColor=r.Engines>1||r.Few?Theme.Amber:Theme.Text3;
  }

  // ---- Calendar
  ResultCalendar calendar;Grid dayGrid;Label dayNote;
  Control BuildCalendar(){
   calendar=new ResultCalendar{Picked=day=>RenderDay()};dayGrid=G("Hora","Token","Operação","Valor","PnL","Motivo").Widths(50,75,80,65,65,150).Right(3,4);dayGrid.Empty="Clique em um dia com resultado.";dayNote=L("");dayGrid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0)TradeDetail(dayGrid.Rows[e.RowIndex].Tag as Trade);};
   var body=new Deck(false,8);body.Add(Frame(calendar),1.5,420).Add(Stack(Frame(dayGrid),Strip(B("Ver este dia no desempenho",()=>{if(!calendar.Selected.HasValue){Notify("Escolha um dia no calendário.","info",Theme.Cyan,false);return;}PickDay(calendar.Selected.Value);portfolioPages.Index=7;},Tone.Quiet,"chart-line"),dayNote)),1,300);return body;
  }
  void RenderCalendar(){if(calendar==null)return;calendar.Days=ResultCalendar.Group(Chosen());calendar.Invalidate();RenderDay();}
  void RenderDay(){
   var day=calendar.Selected;if(!day.HasValue){dayGrid.Sync(new GridRow[0]);dayNote.Text="PnL das vendas de cada dia, no horário deste computador.";return;}
   var list=Chosen().SelectMany(p=>p.Trades).Where(t=>t.Time.ToLocalTime().Date==day.Value).OrderByDescending(t=>t.Time).ToArray();dayGrid.Sync(list.Select(t=>new GridRow(t,t.Time.ToLocalTime().ToString("HH:mm"),t.Symbol,t.Side==Ledger.Purchase?"Compra":t.OutcomePnl.HasValue?"Venda final":"Venda parcial",Fmt.Money(t.Amount),t.Side==Ledger.Purchase?"":Fmt.Signed(t.Pnl),Names.Human(t.Thesis)).Key(0,t.Time.Ticks).Tint(2,t.Side==Ledger.Purchase?Theme.Text:Theme.Text2).Tint(4,Sign(t.Pnl)).Tip(5,Names.Human(t.Thesis))).ToArray());dayNote.Text=day.Value.ToString("dd/MM/yyyy")+": "+Fmt.Signed(list.Sum(t=>t.Pnl??0))+" em "+list.Count(t=>t.Side==Ledger.Sale)+" vendas";
  }

  // ---- Wealth of each wallet, kept by the hour in its own file. A fault here never touches the wallets nor the engine.
  EquityHistory equityHistory;bool equityFault;
  string EquityPath(){return Path.Combine(folder,"patrimonio-v1.json");}
  void KeepEquity(){
   if(equityHistory==null){try{equityHistory=File.Exists(EquityPath())?EquityHistory.Check(Recover(EquityPath(),"Histórico de patrimônio",x=>EquityHistory.Check(js.Deserialize<EquityHistory>(x)))):new EquityHistory();}catch(Exception e){equityFault=true;equityHistory=new EquityHistory();Log("Histórico de patrimônio ilegível: "+e.Message+". O arquivo original foi preservado, e a curva usa só os pontos recentes.");}}
   bool closed=false;foreach(var b in books)closed|=equityHistory.Take(b.Key,b.Value.Equity,DateTime.UtcNow);if(!closed||equityFault||!Directory.Exists(folder))return;
   try{Atomic(EquityPath(),js.Serialize(equityHistory));}catch(Exception e){Log("Histórico de patrimônio não gravado: "+e.Message+". Nova tentativa na próxima hora.");}
  }
  EquityBucket[] EquityIn(string wallet,Period when){KeepEquity();return equityHistory.In(wallet,when);}
  string EquitySince(string wallet){List<EquityBucket> list;return equityHistory!=null&&equityHistory.Wallets.TryGetValue(wallet,out list)&&list.Count>0?"Valores registrados desde "+EquityBucket.Epoch.AddSeconds(list[0].Start).ToLocalTime().ToString("dd/MM/yyyy")+".":"Nenhum valor registrado ainda.";}
  // Hours from the summary, then the detailed points that the wallet still keeps.
  KeyValuePair<DateTime,double>[] EquityLine(Book b,string wallet,Period when){
   var recent=b.Equity.Where(p=>when.Has(p.Time.ToUniversalTime())).ToList();var first=recent.Count==0?DateTime.MaxValue:recent[0].Time.ToUniversalTime();var line=EquityIn(wallet,when).Where(x=>x.At<first).Select(x=>new KeyValuePair<DateTime,double>(x.At,x.Close)).ToList();line.AddRange(Thin(recent,DateTime.MinValue,v=>v));return line.ToArray();
  }
 }
}
