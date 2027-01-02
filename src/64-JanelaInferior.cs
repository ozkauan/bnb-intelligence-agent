using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Panel at the foot of the window, on every page. It starts closed and is opened from the bar under it.
 public sealed class DockPanel:Panel {
  readonly Sections pages;readonly ActionButton close;
  public DockPanel(Sections body,ActionButton shut){pages=body;close=shut;DoubleBuffered=true;ResizeRedraw=true;Dock=DockStyle.Bottom;Visible=false;BackColor=Theme.BorderStrong;Padding=new Padding(0,1,0,0);Margin=new Padding(0);AccessibleName="Decisões e posições";Controls.Add(body);Controls.Add(shut);shut.BringToFront();}
  protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);if(close!=null)close.Location=new Point(Width-close.Width-Theme.S(10),1+(Theme.S(SectionTabs.Line)-1-close.Height)/2);}
 }

 public partial class MainForm {
  AlertStrip late;Stack strips,foot;DockPanel dock;Sections dockPages;Timeline dockEvents;Grid dockGrid;bool DockOpen;
  void BuildDock(){
   late=new AlertStrip("Ver fontes",()=>Go("Diagnósticos",0),true);dockEvents=new Timeline(()=>events.Where(e=>NetScope.Has(e.Chain)).ToList()){BackColor=Theme.Panel,Open=OpenAddress,Bare=true};
   dockGrid=G("Token","Carteira","Entrada","Preço entrada","Preço atual","Investido","Saída est.","PnL","PnL %","Tempo","Estratégia","Stop","Liquidez").Widths(110,110,90,90,85,72,72,65,62,72,95,95,85).Right(3,4,5,6,7,8,9,12);dockGrid.Empty="Nenhuma posição aberta em nenhuma carteira.";dockGrid.Pictures(x=>{var o=x as Position;return o==null?null:PictureOf(o.Symbol,o.Address);});
   dockGrid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex<0)return;object tag=dockGrid.Rows[e.RowIndex].Tag;if(tag is AssetKey)OpenNetToken(tag);else OpenPosition(tag as Position);};dockGrid.CellMouseClick+=delegate(object s,DataGridViewCellMouseEventArgs e){if(e.Button!=MouseButtons.Right||e.RowIndex<0)return;dockGrid.ClearSelection();dockGrid.Rows[e.RowIndex].Selected=true;DockMenu(dockGrid.Rows[e.RowIndex].Tag as Position);};
   dockPages=new Sections(new[]{"Decisões","Posições"},dockEvents,new WidePage(dockGrid,1290));dockPages.Tabs.Badge=i=>(i==0?shell.Decisions:shell.Positions).ToString();dockPages.Changed=i=>{UpdateAgent();};
   var close=B("",()=>ToggleDock(dockPages.Index),Tone.Quiet,"chevron-down");close.AccessibleName="Recolher";close.BackColor=Theme.Bg;tips.SetToolTip(close,"Recolher (Ctrl+J)");dock=new DockPanel(dockPages,close);
  }
  // The same command opens, changes the list and closes.
  void ToggleDock(int tab){if(DockOpen&&dockPages.Index==tab)DockOpen=false;else{DockOpen=true;dockPages.Index=tab;}PlaceDock();UpdateAgent();}
  int DockHeight(){return Theme.S(ClientSize.Height<Theme.S(700)?160:196);}
  void PlaceDock(){if(dock.Visible!=DockOpen)foot.Show(dock,DockOpen);else if(DockOpen&&dock.Height!=DockHeight())foot.Fit();}
  // Only reads what the engine already recorded. It never offers a sale: that needs the wallet chosen in Portfólio.
  void RenderDock(){
   if(dock==null||!DockOpen)return;PlaceDock();dockPages.Tabs.Invalidate();
   if(dockPages.Index==0){dockEvents.Invalidate();return;}
   var rows=new System.Collections.Generic.List<GridRow>();
   if(NetScope.Has(Chains.Bsc))foreach(string key in ActiveBookNames())foreach(var p in books[key].Positions){
    var row=PositionRow(p).Insert(1,(NetScope.Shown==Chains.Bsc?"":"BNB · ")+Names.Label(key),Theme.Text2);row.Cells=row.Cells.Take(13).ToArray();row.Tints.Remove(13);rows.Add(row);
   }
   if(desks!=null)foreach(var w in desks.Where(d=>!d.Old&&NetScope.Has(d.Trader.Chain))){
    var v=w.Trader.View();
    foreach(var h in v.Held){
     var p=h.Position;double? pnl=h.WholePct.HasValue?h.Net+p.Proceeds-p.Spent:null;
     rows.Add(new GridRow(p.Key(v.Chain),p.Symbol,v.Name,p.Opened.ToLocalTime().ToString("HH:mm:ss"),Fmt.Price(p.EntryPrice),
      Fmt.Price(h.WholePct.HasValue?h.Price:null),Fmt.Money(p.Spent),Fmt.Money(h.WholePct.HasValue?h.Net:null),Fmt.Signed(pnl),Fmt.Change(h.WholePct),
      Fmt.Span(DateTime.UtcNow-p.Opened),p.Strategy,Fmt.Pct(v.Rules.Stop),Fmt.None).Tint(1,NetMarks.Tint(v.Chain)).Tint(7,Pnl(pnl)).Tint(8,Pnl(pnl)));
    }
   }
   dockGrid.Sync(rows);
  }
  void DockMenu(Position p){
   if(p==null)return;string wallet=books.Where(b=>b.Value.Positions.Contains(p)).Select(b=>b.Key).FirstOrDefault();
   Ui.Menu(Ui.Head(p.Symbol),Ui.Item("Investigar",()=>OpenPosition(p)),Ui.Item("Copiar contrato",()=>CopyText(p.Address,"Contrato copiado")),Ui.Item("Abrir a carteira no Portfólio",()=>{Go("Portfólio",0);portfolioView.SelectedItem=wallet;portfolioLists.Index=1;},false,wallet!=null)).Show(Cursor.Position);
  }

  // ---- Prices that stopped arriving. The time counts from the last valid reading of a price, and only while the program is asking for one:
  // with the scanner paused and no position to watch, old prices are a choice of the person and not a failure.
  DateTime askingSince=DateTime.MaxValue;static readonly TimeSpan LateAfter=TimeSpan.FromMinutes(2);
  static readonly string[] PriceRoutes={"/latest/dex","/tokens/","/token-pairs"};
  internal static DateTime LastPrice(){return DiagnosticsLog.ApiRows().Where(r=>FromHost(r,Hosts[0])&&PriceRoutes.Any(x=>(r.Endpoint??"").IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0)).Select(r=>r.LastValid).DefaultIfEmpty(DateTime.MinValue).Max();}
  string LateText(DateTime now){
   bool asking=autoScan.Checked||exitSwitch.Checked&&!storageFault&&books.Values.Any(b=>b.Positions.Count>0);if(!asking){askingSince=DateTime.MaxValue;return null;}if(askingSince==DateTime.MaxValue)askingSince=now;
   var last=LastPrice();if(now-(last>askingSince?last:askingSince)<LateAfter)return null;
   return last==DateTime.MinValue?"DEX Screener sem resposta válida desde que o programa começou a consultar, há "+Fmt.Span(now-askingSince)+". Nenhum preço foi lido nesta sessão.":"DEX Screener sem resposta válida há "+Fmt.Span(now-last)+". Os preços na tela são os da última leitura, às "+last.ToLocalTime().ToString("HH:mm:ss")+".";
  }
 }
}
