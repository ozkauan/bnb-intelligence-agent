using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // List of cards. Only the cards on the screen are drawn, whatever the number of tokens.
 public sealed class TokenList:Surface {
  readonly Scroller scroll;readonly ITokenHost host;readonly Func<UiPrefs> prefs;readonly Timer fade=new Timer{Interval=300};
  public List<TokenView> Rows=new List<TokenView>();public string Selected;public bool Loading;public string EmptyText="";public Action MouseState;
  public TokenList(ITokenHost owner,Func<UiPrefs> settings){
   host=owner;prefs=settings;scroll=new Scroller(this);scroll.Changed=Rehot;SetStyle(ControlStyles.Selectable,true);TabStop=true;AccessibleName="Lista de tokens";
   fade.Tick+=delegate{if(!Rows.Any(v=>v.FlashUntil>DateTime.UtcNow))fade.Stop();Invalidate();};Disposed+=delegate{fade.Dispose();};
  }
  int CardHeight{get{return TokenCard.Height(prefs().Density);}}
  public int Offset{get{return scroll.Offset;}}
  public int PaintedCards{get;private set;}
  public void Top(){scroll.Jump(0);}
  // Keeps the token at the top of the view in the same place when the order changes.
  public void Set(List<TokenView> rows){
   int h=CardHeight,first=scroll.Offset/h,rest=scroll.Offset%h;string anchor=scroll.Offset>0&&first<Rows.Count?Rows[first].Key:null;
   Rows=rows;Measure();
   if(anchor!=null){int at=rows.FindIndex(v=>v.Key==anchor);if(at>=0)scroll.Jump(at*h+rest);}
   if(rows.Any(v=>v.FlashUntil>DateTime.UtcNow))fade.Start();Invalidate();
  }
  void Measure(){scroll.View=ClientRectangle;scroll.Content=Rows.Count*CardHeight;scroll.Clamp();}
  public void Reveal(string key){int i=Rows.FindIndex(v=>v.Key==key);if(i<0)return;Measure();int h=CardHeight,y=i*h;if(y<scroll.Offset)scroll.Jump(y);else if(y+h>scroll.Offset+Height)scroll.Jump(y+h-Height);}
  Rectangle CardBox(int i){return new Rectangle(0,i*CardHeight-scroll.Offset,Width,CardHeight);}
  protected override void OnPaint(PaintEventArgs e){
   Measure();var g=e.Graphics;g.Clear(BackColor);PaintedCards=0;var p=prefs();
   if(Rows.Count==0){if(Loading)Skeleton(g);else Empty(g);return;}
   int h=CardHeight;for(int i=scroll.Offset/h;i<Rows.Count&&i*h<scroll.Offset+Height;i++){var box=CardBox(i);if(!e.ClipRectangle.IntersectsWith(box))continue;var v=Rows[i];
    TokenCard.Render(g,v,box,p.Density,p.Metrics,(v.Market==null?v.Address:v.Key)==Selected,HotId!=null&&HotId.StartsWith(v.Key,StringComparison.Ordinal),HotId,null,host);PaintedCards++;}
   scroll.Paint(g);if(Focused&&ShowFocusCues)Draw.Ring(g,ClientRectangle,4);
  }
  void Empty(Graphics g){int w=Math.Min(Width-Theme.S(32),Theme.S(280)),x=(Width-w)/2,y=Math.Max(Theme.S(24),Height/4);Icons.Paint(g,"radar",(Width-Theme.S(22))/2,y,22,Theme.BorderStrong);int th=Draw.WrapHeight(EmptyText,Theme.Ui(12.5),w);
   TextRenderer.DrawText(g,EmptyText,Theme.Ui(12.5),new Rectangle(x,y+Theme.S(32),w,th+4),Theme.Text3,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);}
  void Skeleton(Graphics g){int h=CardHeight;for(int y=0;y<Height;y+=h){Draw.Dot(g,Theme.S(17),y+Theme.S(13),Theme.S(44),Theme.Hover);Draw.Box(g,new Rectangle(Theme.S(74),y+Theme.S(17),Width/3,Theme.S(12)),Theme.Hover,null,6);Draw.Box(g,new Rectangle(Theme.S(74),y+Theme.S(40),Width/2,Theme.S(10)),Theme.Card,null,5);Draw.Box(g,new Rectangle(Math.Max(0,Width-Theme.S(86)),y+Theme.S(17),Theme.S(70),Theme.S(12)),Theme.Hover,null,6);Draw.LineH(g,0,y+h-1,Width,Theme.Border);}}
  protected override HitArea Find(Point p){
   if(Rows.Count==0||scroll.Dragging)return null;int i=(p.Y+scroll.Offset)/CardHeight;if(i<0||i>=Rows.Count||p.Y<0)return null;var v=Rows[i];var areas=new List<HitArea>();var o=prefs();
   TokenCard.Render(null,v,CardBox(i),o.Density,o.Metrics,false,true,HotId,areas,host);
   for(int n=areas.Count-1;n>=0;n--)if(areas[n].Box.Contains(p)){var a=areas[n];if(a.Click==null)a.Click=()=>host.Pick(v);a.Menu=()=>host.TokenMenu(v);return a;}
   return new HitArea{Box=CardBox(i),Id=v.Key+"|",Click=()=>host.Pick(v),Menu=()=>host.TokenMenu(v)};
  }
  string last;protected override void HotChanged(){foreach(var id in new[]{last,HotId})if(id!=null)for(int i=0;i<Rows.Count;i++)if(id.StartsWith(Rows[i].Key,StringComparison.Ordinal)){Invalidate(CardBox(i));break;}last=HotId;}
  void Rehot(){if(IsHandleCreated&&ClientRectangle.Contains(PointToClient(Cursor.Position))){var p=PointToClient(Cursor.Position);OnMouseMove(new MouseEventArgs(MouseButtons.None,0,p.X,p.Y,0));}}
  protected override void OnMouseMove(MouseEventArgs e){if(!scroll.Move(e.Location))base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){Focus();if(e.Button==MouseButtons.Left&&scroll.Down(e.Location)){DownId=null;return;}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(!scroll.Up())base.OnMouseUp(e);}
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);if(MouseState!=null)MouseState();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(MouseState!=null)MouseState();}
  protected override void OnMouseWheel(MouseEventArgs e){TipWindow.Dismiss();scroll.Wheel(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
  protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);if(e.Button!=MouseButtons.Left)return;int i=(e.Y+scroll.Offset)/CardHeight;var h=Find(e.Location);if(h!=null&&i<Rows.Count&&!h.Id.EndsWith("|ca",StringComparison.Ordinal)&&!h.Id.EndsWith("|star",StringComparison.Ordinal)&&!h.Id.EndsWith("|menu",StringComparison.Ordinal)&&!h.Id.EndsWith("|open",StringComparison.Ordinal))host.OpenToken(Rows[i]);}
  protected override bool IsInputKey(Keys k){return k==Keys.Up||k==Keys.Down||k==Keys.Home||k==Keys.End||base.IsInputKey(k);}
  protected override void OnKeyDown(KeyEventArgs e){
   base.OnKeyDown(e);if(Rows.Count==0)return;int i=Rows.FindIndex(v=>(v.Market==null?v.Address:v.Key)==Selected);
   if(e.KeyCode==Keys.Enter){if(i>=0)host.OpenToken(Rows[i]);return;}
   if(e.KeyCode==Keys.Down)i++;else if(e.KeyCode==Keys.Up)i=Math.Max(0,i-1);else if(e.KeyCode==Keys.Home)i=0;else if(e.KeyCode==Keys.End)i=Rows.Count-1;else return;
   i=Math.Max(0,Math.Min(Rows.Count-1,i));host.Pick(Rows[i]);Reveal(Rows[i].Key);e.Handled=true;
  }
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 }

 // Order of a list that can be frozen: values keep updating, but no token changes place under the mouse.
 public static class FrozenOrder {
  public static List<TokenView> Apply(List<TokenView> shown,List<TokenView> target,bool frozen,out int waiting){
   waiting=0;if(!frozen||shown.Count==0||shown.Any(v=>v.Market==null?NetScope.Shown!=Chains.Bsc:NetScope.Shown==Chains.Bsc||!NetScope.Has(v.Market.Chain)))return target;var fresh=target.ToDictionary(v=>v.Key);
   var result=new List<TokenView>(shown.Count);foreach(var old in shown){TokenView v;if(fresh.TryGetValue(old.Key,out v)){result.Add(v);fresh.Remove(old.Key);}else{old.Gone=true;result.Add(old);}}
   waiting=fresh.Count;return result;
  }
 }

 // One column of the Pulse: title, count, own search, presets, sort, filters, freeze and menu.
 public sealed class TokenColumn:Panel {
  sealed class Head:Surface {
   readonly TokenColumn c;public Head(TokenColumn owner){c=owner;BackColor=Theme.Bg;}
   protected override void Render(Graphics g){
    int h=Theme.S(Line),x=Theme.S(17);var title=Theme.Ui(14,true);string name=c.prefs.View;int right=Width-Theme.S(9);
    right=IconAt(g,right,h,"more-vertical","menu",false,c.OpenMenu,"Opções da coluna");
    bool tight=Width<Theme.S(392),tighter=Width<Theme.S(362);if(!tighter||c.frozen)right=IconAt(g,right,h,"snowflake","freeze",c.frozen,()=>c.Freeze(!c.frozen),c.frozen?"Ordem congelada. Os valores continuam atualizando. Clique para soltar.":"Congelar a ordem desta coluna. O agente continua trabalhando.");
    int active=c.prefs.Filter.Active;right=IconAt(g,right,h,"filter","filter",active>0,c.OpenFilter,active>0?active+(active==1?" filtro ativo":" filtros ativos")+(c.prefs.Preset.Length>0?" • "+c.prefs.Preset:""):"Filtros desta coluna");
    if(active>0){string n=active.ToString();int w=Math.Max(Theme.S(14),Draw.Width(n,Theme.Ui(10,true))+Theme.S(6));var dot=new Rectangle(right+Theme.S(16),Theme.S(6),w,Theme.S(14));Draw.Box(g,dot,Theme.Gold,null,7);Draw.Text(g,n,Theme.Ui(10,true),dot,Theme.OnGold,1);}
    if(!tight)right=IconAt(g,right,h,"arrow-up-down","sort",false,c.OpenSort,"Ordem: "+TokenOrder.Label(c.prefs.Sort)+(c.prefs.Ascending?" (invertida)":""));
    // The three filters saved by the person, in one pill. Always at hand while the column has room for them.
    var presets=c.host.Prefs.Presets.Take(3).ToArray();if(Width>=Theme.S(310)&&presets.Length>0){int pw=Theme.S(30),all=pw*presets.Length+Theme.S(4);right-=all+Theme.S(5);var pill=new Rectangle(right,(h-Theme.S(28))/2,all,Theme.S(28));Draw.Box(g,pill,Theme.BgAlt,null,14);for(int i=0;i<presets.Length;i++){var p=presets[i];bool on=c.prefs.Preset==p.Name;var box=new Rectangle(pill.X+Theme.S(2)+i*pw,pill.Y+Theme.S(2),pw,Theme.S(24));if(on||Hot("p"+i))Draw.Box(g,box,on?Theme.Selected:Theme.Hover,null,12);Draw.Text(g,"P"+(i+1),Theme.Ui(12,true),box,on?Theme.Focus:Hot("p"+i)?Theme.Text:Theme.Text2,1);Hit(box,"p"+i,()=>c.UsePreset(p),"Preset "+(i+1)+": "+p.Name);}right-=Theme.S(4);}
    right=IconAt(g,right,h,"search","search",c.searching||c.Search.Text.Length>0,c.ToggleSearch,"Buscar nesta coluna");
    int limit=right-Theme.S(4),w1=Math.Min(Draw.Width(name,title)+2,limit-x);if(Hot("title"))Draw.Text(g,name,title,new Rectangle(x,0,w1,h),Theme.Focus);else Draw.Text(g,name,title,new Rectangle(x,0,w1,h),Theme.Text);Hit(new Rectangle(x,0,w1,h),"title",c.OpenViews,()=>new Tip(name,TokenViews.About(name)).Row("Trocar","Clique para escolher outra lista"));
    int cx=x+w1+Theme.S(9);string count=c.List.Rows.Count.ToString()+(c.waiting>0?" +"+c.waiting:"");if(cx+Draw.Width(count,Theme.Ui(13))<=limit){Draw.Text(g,count,Theme.Ui(13),new Rectangle(cx,0,limit-cx,h),c.waiting>0?Theme.Focus:Theme.Text3);if(c.waiting>0)Hit(new Rectangle(cx,0,Draw.Width(count,Theme.Ui(13)),h),"wait",()=>c.Refresh(true),c.waiting+(c.waiting==1?" token novo espera":" tokens novos esperam")+" enquanto a ordem está parada. Clique para mostrar.");}
    if(c.host.Refreshing)Draw.Fill(g,new Rectangle(0,h-Theme.S(2),Width,Theme.S(1)),Theme.Mix(Theme.Gold,Theme.Bg,.6));Draw.LineH(g,0,Height-1,Width,Theme.Border);
   }
   int IconAt(Graphics g,int right,int h,string icon,string id,bool on,Action click,string tip){right-=Theme.S(29);var box=new Rectangle(right,(h-Theme.S(28))/2,Theme.S(28),Theme.S(28));if(Hot(id))Draw.Box(g,box,Theme.Hover,null,8);Icons.Paint(g,icon,box.X+Theme.S(6),box.Y+Theme.S(6),16,on?Theme.Focus:Hot(id)?Theme.Text:Theme.Text2);Hit(box,id,click,tip);return right;}
  }
  const int Line=44;
  readonly Head head;public readonly TokenList List;public readonly TextField Search;readonly MainForm host;readonly ColumnPrefs prefs;bool frozen,searching;int waiting;List<TokenView> all=new List<TokenView>();
  public TokenColumn(MainForm owner,ColumnPrefs settings){
   host=owner;prefs=settings;BackColor=Theme.Bg;Margin=new Padding(0);DoubleBuffered=true;
   List=new TokenList(owner,()=>owner.Prefs);Search=new TextField(130,"Ticker, nome ou CA","search");head=new Head(this);List.MouseState=delegate{BeginSettle();};
   Search.Box.TextChanged+=delegate{Refresh(true);};Search.Box.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape){Search.Text="";searching=false;PerformLayout();e.SuppressKeyPress=true;}};
   Controls.Add(Search);Controls.Add(head);Controls.Add(List);Search.BringToFront();
  }
  public ColumnPrefs Settings{get{return prefs;}}
  public bool Frozen{get{return frozen||host.Prefs.HoverFreeze&&List.IsHandleCreated&&List.Visible&&List.ClientRectangle.Contains(List.PointToClient(Cursor.Position))&&Form.ActiveForm!=null;}}
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);if(List==null||Width<20)return;bool row=searching||Search.Text.Length>0;int h=Theme.S(row?Line+42:Line);head.SetBounds(0,0,Width,h);
   Search.Visible=row;Search.SetBounds(Theme.S(12),Theme.S(Line),Width-Theme.S(24),Theme.S(34));
   List.SetBounds(0,h,Width,Math.Max(0,Height-h));head.Invalidate();
  }
  // Called with the views of every token. force = the person asked for a new order.
  public void Load(List<TokenView> views){all=views;Refresh(false);}
  internal void Refresh(bool force){
   string q=Search.Text.Trim();var target=TokenOrder.Sort(all.Where(v=>TokenViews.Match(prefs.View,v)&&MainForm.Searched(v,q)&&prefs.Filter.Pass(v)),prefs.Sort,prefs.Ascending).ToList();
   List.Loading=host.FirstLoad;List.EmptyText=host.Offline!=null?host.Offline:q.Length>0||prefs.Filter.Active>0?"Nenhum token passa na busca e nos filtros desta coluna.":TokenViews.Empty(prefs.View);
   List.Selected=host.SelectedAddress;List.Set(FrozenOrder.Apply(List.Rows,target,!force&&Frozen,out waiting));head.Invalidate();
  }
  void BeginSettle(){if(!Frozen&&waiting>0)Refresh(false);}
  internal void Freeze(bool on){frozen=on;if(!on)Refresh(true);else head.Invalidate();}
  internal void ToggleSearch(){searching=!searching;if(!searching)Search.Text="";PerformLayout();if(searching)Search.Box.Focus();}
  public void FocusSearch(){searching=true;PerformLayout();Search.Box.Focus();}
  internal void UsePreset(FilterPreset p){prefs.Preset=p.Name;prefs.Filter=p.Filter.Copy();host.SavePrefs();Refresh(true);}
  void Apply(){host.SavePrefs();Refresh(true);}
  void OpenFilter(){FilterPanel.Open(host,prefs,this,Apply);}
  void OpenSort(){
   var items=TokenOrder.All.Select(x=>(ToolStripItem)Ui.Item(x[1],()=>{if(prefs.Sort==x[0])prefs.Ascending=!prefs.Ascending;else{prefs.Sort=x[0];prefs.Ascending=false;}Apply();},prefs.Sort==x[0])).ToList();
   items.Add(Ui.Line());items.Add(Ui.Item("Inverter a ordem",()=>{prefs.Ascending=!prefs.Ascending;Apply();},prefs.Ascending));Drop(items);
  }
  void OpenViews(){Drop(TokenViews.All.Select(x=>(ToolStripItem)Ui.Item(x,()=>{prefs.View=x;List.Top();Apply();},prefs.View==x)).ToList());}
  void OpenMenu(){
   var items=new List<ToolStripItem>{Ui.Head("Lista exibida")};items.AddRange(TokenViews.All.Select(x=>(ToolStripItem)Ui.Item(x,()=>{prefs.View=x;List.Top();Apply();},prefs.View==x)));
   items.Add(Ui.Line());items.Add(Ui.Item("Ordem: "+TokenOrder.Label(prefs.Sort)+"…",OpenSort));items.Add(Ui.Item("Congelar a ordem",()=>Freeze(!frozen),frozen));items.Add(Ui.Line());items.Add(Ui.Item("Limpar filtros e busca",()=>{Search.Text="";UsePreset(host.Prefs.Presets.First(p=>p.Name=="Todos"));}));items.Add(Ui.Item("Métricas dos cards…",()=>host.EditMetrics()));
   items.Add(Ui.Item("Ocultar esta coluna",()=>host.HideColumn(prefs),false,host.Prefs.Columns.Count(c=>!c.Hidden)>1));Drop(items);
  }
  void Drop(List<ToolStripItem> items){Ui.Menu(items.ToArray()).Show(head,new Point(Math.Max(0,head.PointToClient(Cursor.Position).X-Theme.S(20)),Theme.S(Line-2)));}
 }
}
