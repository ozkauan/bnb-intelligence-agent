using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class TableField {public string Key,Label,Sort;public int Width,Align=2;public Func<TokenView,string> Text;public Func<TokenView,Color> Tint;public Func<TokenView,Tip> Tip;}

 // Table of tokens with chosen columns. Also draws only the visible rows.
 public sealed class TokenTable:Surface {
  static TableField F(string key,string label,int width,string sort,Func<TokenView,string> text,Func<TokenView,Color> tint=null,Func<TokenView,Tip> tip=null,int align=2){return new TableField{Key=key,Label=label,Width=width,Sort=sort,Text=text,Tint=tint,Tip=tip,Align=align};}
  static TableField M(string metric,int width,string sort=null,string label=null){var m=TokenMetrics.Get(metric);return F(metric,label??m.Label,width,sort,v=>Mark(m.Read(v.T)),v=>m.Read(v.T).Tint,v=>m.Explain(v.T));}
  static string Mark(Reading r){return (r.Nature==Nature.Indication?"~":"")+r.Text;}
  static Color Sign(double? n){return !Fmt.Known(n)?Theme.Text3:n>0?Theme.Green:n<0?Theme.Red:Theme.Text2;}
  public static readonly TableField[] All={
   F("idade","Idade",58,"recente",v=>Fmt.Age(v.T.Age),v=>Theme.Text2),F("preco","Preço",92,null,v=>Fmt.Price(v.T.Price)),F("mc","Market cap",88,"mc",v=>Fmt.Usd(v.T.MC),v=>DateTime.UtcNow<v.FlashUntil?(v.FlashUp?Theme.Green:Theme.Red):Theme.Text),
   F("liquidez","Liquidez",80,"liquidez",v=>Fmt.Usd(v.T.Liquidity),v=>v.State==AgentState.Suspect?Theme.Red:Theme.Text2),F("volume","Vol. 5m",78,"volume",v=>Fmt.Usd(v.T.Volume)),F("variacao","5m %",70,"variacao",v=>Fmt.Change(v.T.Change),v=>Sign(v.T.Change)),
   F("txs","Txs 5m",62,"txs",v=>Fmt.Count(v.T.Buys+v.T.Sells)),M("trades",124),M("holders",70,"holders"),M("top",84),M("dev",96),M("bundle",112),M("insider",116),M("imposto",92),M("contrato",92),M("lp",92),
   F("oportunidade","Oport.",62,"oportunidade",v=>Fmt.Score(v.T.Opportunity),v=>TokenMetrics.ScoreTint(v.T.Opportunity),v=>TokenMetrics.Opportunity(v.T)),F("risco","Risco",58,"risco",v=>Fmt.Score(v.T.Risk),v=>TokenMetrics.RiskTint(v.T.Risk),v=>TokenMetrics.Risk(v.T)),
   M("narrativa",76),M("cobertura",82,null,"Cobertura"),M("crescimento",96),F("tema","Tema",130,null,v=>Names.Label(v.T.Narrative),v=>Theme.Text2,null,0),F("migracao","Migração",92,null,v=>v.T.Migrated==true?"Confirmada":v.T.Migrated==false?"Na curva":Fmt.None,v=>v.T.Migrated==true?Theme.Text:v.T.Migrated==false?Theme.Purple:Theme.Text3),
   F("pool","Tipo de pool",130,null,v=>PoolIdentity.Kind(v.T),v=>PoolIdentity.Executable(v.T)?Theme.Text2:Theme.Amber,null,0),F("dex","DEX",92,null,v=>v.T.Dex??Fmt.None,null,null,0),F("estado","Decisão do agente",300,"estado",v=>TokenView.Label(v.State)+(v.Reason.Length>0?"  ·  "+v.Reason:""),v=>TokenView.Tint(v.State),v=>new Tip(TokenView.Label(v.State),v.Reason),0)};
  static readonly Dictionary<string,TableField> Index=All.ToDictionary(f=>f.Key);
  public static readonly string[] Defaults={"idade","mc","liquidez","volume","variacao","trades","holders","top","imposto","contrato","oportunidade","risco","cobertura","estado"};
  public static bool Known(string key){return key!=null&&Index.ContainsKey(key);}

  readonly Scroller scroll;readonly ITokenHost host;readonly Func<UiPrefs> prefs;public ColumnPrefs Order;public Action Sorted,Columns;public List<TokenView> Rows=new List<TokenView>();public string Selected,EmptyText="Nenhum token passa nos filtros.";public bool Loading;
  const int TokenWidth=236;
  public TokenTable(ITokenHost owner,Func<UiPrefs> settings,ColumnPrefs order){host=owner;prefs=settings;Order=order;Dock=DockStyle.Fill;scroll=new Scroller(this);SetStyle(ControlStyles.Selectable,true);TabStop=true;AccessibleName="Tabela de tokens";}
  int Head{get{return Theme.S(36);}} int RowHeight{get{return Theme.S(prefs().Density=="Compacto"?32:prefs().Density=="Expandido"?50:42);}}
  public void Set(List<TokenView> rows){
   int h=RowHeight,first=scroll.Offset/h;string anchor=scroll.Offset>0&&first<Rows.Count?Rows[first].Key:null;int rest=scroll.Offset%h;Rows=rows;Measure();
   if(anchor!=null){int at=rows.FindIndex(v=>v.Key==anchor);if(at>=0)scroll.Jump(at*h+rest);}Invalidate();
  }
  void Measure(){scroll.View=new Rectangle(0,Head,Width,Math.Max(1,Height-Head));scroll.Content=Rows.Count*RowHeight;scroll.Clamp();}
  // Columns that do not fit are left out from the least to the most important; the agent's decision always stays.
  internal List<KeyValuePair<TableField,Rectangle>> Shown(){
   var fields=prefs().TableColumns.Where(Known).Select(k=>Index[k]).ToList();int room=Width-Theme.S(TokenWidth+10);
   while(fields.Count>1&&fields.Sum(f=>Theme.S(f.Key=="estado"?150:f.Width))>room){int at=fields.Count-1;while(at>0&&(fields[at].Key=="estado"||fields[at].Key=="risco"||fields[at].Key=="contrato"))at--;fields.RemoveAt(at);}
   int used=fields.Sum(f=>Theme.S(f.Width)),x=Theme.S(TokenWidth);double grow=1;var state=fields.FirstOrDefault(f=>f.Key=="estado");int wide=0;
   if(state!=null)wide=Math.Max(Theme.S(150),Math.Min(room-(used-Theme.S(state.Width)),Theme.S(520)));int others=used-(state==null?0:Theme.S(state.Width)),left=room-wide;if(others>0&&left>others)grow=Math.Min(1.6,(double)left/others);
   var list=new List<KeyValuePair<TableField,Rectangle>>();foreach(var f in fields){int w=f==state?wide:(int)(Theme.S(f.Width)*grow);list.Add(new KeyValuePair<TableField,Rectangle>(f,new Rectangle(x,0,w,Head)));x+=w;}return list;
  }
  protected override void OnPaint(PaintEventArgs e){
   Measure();var g=e.Graphics;g.Clear(BackColor);Hits.Clear();var cols=Shown();int h=RowHeight;
   for(int i=scroll.Offset/h;i<Rows.Count&&i*h<scroll.Offset+scroll.View.Height;i++){
    var v=Rows[i];var t=v.T;int y=Head+i*h-scroll.Offset;var row=new Rectangle(0,y,Width,h);bool hot=HotId!=null&&HotId.StartsWith(v.Key,StringComparison.Ordinal);if(!e.ClipRectangle.IntersectsWith(row))continue;
    Draw.Fill(g,row,(v.Market==null?v.Address:v.Key)==Selected?Theme.Selected:hot?Theme.Hover:Theme.Panel);Draw.LineH(g,0,y+h-1,Width,Theme.Border);if((v.Market==null?v.Address:v.Key)==Selected)Draw.Fill(g,new Rectangle(0,y,Theme.S(3),h-1),Theme.Gold);
    int side=Math.Min(h-Theme.S(8),Theme.S(prefs().Density=="Expandido"?34:26));var imageBox=new Rectangle(Theme.S(17),y+(h-side)/2,side,side);TokenImages.Paint(g,host.Picture(t),t.Symbol,t.Address,imageBox);if(v.Market!=null)TokenImages.Mark(g,imageBox,false,null,Theme.Panel,v.Market.Chain);int x=Theme.S(27)+side;if(v.Favorite){Icons.Paint(g,"star",x,y+(h-Theme.S(12))/2,12,Theme.Focus,true);x+=Theme.S(17);}
    int sw=Math.Min(Draw.Width(v.Symbol,Theme.Ui(13,true))+2,Theme.S(TokenWidth-6)-x);Draw.Text(g,v.Symbol,Theme.Ui(13,true),new Rectangle(x,y,sw,h),v.Gone?Theme.Text3:Theme.Text);x+=sw+Theme.S(6);if(x<Theme.S(TokenWidth-30))Draw.Text(g,v.Name,Theme.Ui(12),new Rectangle(x,y,Theme.S(TokenWidth-6)-x,h),Theme.Text3);
    foreach(var c in cols)if(c.Key.Key=="estado"){var tint=v.Gone?Theme.Text3:TokenView.Tint(v.State);int cx=c.Value.X+Theme.S(8),end=c.Value.Right-Theme.S(12);string label=TokenView.Label(v.State);Icons.Paint(g,TokenView.Icon(v.State),cx,y+(h-Theme.S(14))/2,14,tint);cx+=Theme.S(20);int lw=Math.Min(Draw.Width(label,Theme.Ui(13))+2,end-cx);Draw.Text(g,label,Theme.Ui(13),new Rectangle(cx,y,lw,h),tint);cx+=lw+Theme.S(8);if(end-cx>Theme.S(30))Draw.Text(g,v.Reason,Theme.Ui(13),new Rectangle(cx,y,end-cx,h),Theme.Text3);}
    else Draw.Text(g,c.Key.Text(v),Theme.Ui(13),new Rectangle(c.Value.X+Theme.S(6),y,c.Value.Width-Theme.S(12),h),v.Gone?Theme.Text3:c.Key.Tint==null?Theme.Text2:c.Key.Tint(v),c.Key.Align);
   }
   Draw.Fill(g,new Rectangle(0,0,Width,Head),Theme.Panel);Draw.Text(g,"Token",Theme.Ui(12),new Rectangle(Theme.S(17),0,Theme.S(100),Head),Theme.Text3);
   foreach(var c in cols){var f=c.Key;bool on=f.Sort!=null&&f.Sort==Order.Sort;var box=c.Value;Draw.Text(g,(on?(Order.Ascending?"↑ ":"↓ "):"")+f.Label,Theme.Ui(12,on),new Rectangle(box.X+Theme.S(6),0,box.Width-Theme.S(12),Head),on?Theme.Text:HotId=="h"+f.Key&&f.Sort!=null?Theme.Text:Theme.Text3,f.Align);
    Hits.Add(new HitArea{Box=box,Id="h"+f.Key,Click=f.Sort==null?(Action)null:()=>{if(Order.Sort==f.Sort)Order.Ascending=!Order.Ascending;else{Order.Sort=f.Sort;Order.Ascending=false;}if(Sorted!=null)Sorted();},Menu=Columns,Tip=()=>new Tip(f.Label+(f.Sort==null?"":" • clique para ordenar"))});}
   Draw.LineH(g,0,Head-1,Width,Theme.Border);if(Rows.Count==0)Draw.Wrap(g,Loading?"Carregando o radar…":EmptyText,Theme.Ui(13),new Rectangle(Theme.S(Theme.Gutter),Head+Theme.S(16),Width-Theme.S(40),Theme.S(60)),Theme.Text3);scroll.Paint(g);
  }
  protected override HitArea Find(Point p){
   if(scroll.Dragging)return null;if(p.Y<Head)return base.Find(p);int i=(p.Y-Head+scroll.Offset)/RowHeight;if(i<0||i>=Rows.Count)return null;var v=Rows[i];int y=Head+i*RowHeight-scroll.Offset;
   foreach(var c in Shown())if(p.X>=c.Value.X&&p.X<c.Value.Right){var f=c.Key;return new HitArea{Box=new Rectangle(c.Value.X,y,c.Value.Width,RowHeight),Id=v.Key+"|"+f.Key,Click=()=>host.Pick(v),Menu=()=>host.TokenMenu(v),Tip=f.Tip==null?(Func<Tip>)null:()=>f.Tip(v)};}
   return new HitArea{Box=new Rectangle(0,y,Theme.S(TokenWidth),RowHeight),Id=v.Key+"|",Click=()=>host.Pick(v),Menu=()=>host.TokenMenu(v)};
  }
  protected override void OnMouseMove(MouseEventArgs e){if(!scroll.Move(e.Location))base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){Focus();if(e.Button==MouseButtons.Left&&scroll.Down(e.Location)){DownId=null;return;}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(!scroll.Up())base.OnMouseUp(e);}
  protected override void OnMouseWheel(MouseEventArgs e){TipWindow.Dismiss();scroll.Wheel(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
  protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);int i=(e.Y-Head+scroll.Offset)/RowHeight;if(e.Button==MouseButtons.Left&&e.Y>=Head&&i<Rows.Count)host.OpenToken(Rows[i]);}
  protected override bool IsInputKey(Keys k){return k==Keys.Up||k==Keys.Down||base.IsInputKey(k);}
  protected override void OnKeyDown(KeyEventArgs e){
   base.OnKeyDown(e);if(Rows.Count==0)return;int i=Rows.FindIndex(v=>(v.Market==null?v.Address:v.Key)==Selected);if(e.KeyCode==Keys.Enter){if(i>=0)host.OpenToken(Rows[i]);return;}if(e.KeyCode!=Keys.Up&&e.KeyCode!=Keys.Down)return;
   i=Math.Max(0,Math.Min(Rows.Count-1,i+(e.KeyCode==Keys.Down?1:-1)));host.Pick(Rows[i]);int y=i*RowHeight;if(y<scroll.Offset)scroll.Jump(y);else if(y+RowHeight>scroll.Offset+scroll.View.Height)scroll.Jump(y+RowHeight-scroll.View.Height);e.Handled=true;
  }
 }
}
