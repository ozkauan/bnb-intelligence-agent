using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One theme of the radar. Every number comes from the quotes that are still fresh; what no source informed stays null.
 public sealed class ThemeRow {
  public string Key,Name;public Token[] Tokens=new Token[0];public double Volume;public double? Share,Score;public int Up,Known;public Token Lead;public string[] News=new string[0];
  public static List<ThemeRow> Of(IEnumerable<Token> fresh,IEnumerable<string> headlines){
   var list=fresh.ToArray();double total=list.Sum(t=>t.Volume??0);var news=(headlines??new string[0]).GroupBy(h=>PublicApi.Classify(h)).ToDictionary(g=>g.Key,g=>g.ToArray());
   return list.GroupBy(t=>t.Narrative??"Nao classificado").Select(g=>{var by=g.OrderByDescending(t=>t.Volume??0).ToArray();double v=by.Sum(t=>t.Volume??0);string[] said;
    return new ThemeRow{Key=g.Key,Name=Names.Label(g.Key),Tokens=by,Volume=v,Share=total>0?100*v/total:(double?)null,Score=by.Where(t=>t.NarrativeScore.HasValue).Select(t=>t.NarrativeScore).DefaultIfEmpty(null).Average(),Up=by.Count(t=>t.Change>0),Known=by.Count(t=>t.Change.HasValue),Lead=by[0],News=news.TryGetValue(g.Key,out said)?said:new string[0]};
   }).OrderByDescending(r=>r.Volume).ToList();
  }
 }

 // Surface with a list that scrolls and answers to the arrows. The rows are drawn by whoever inherits.
 public abstract class RowBoard:Surface {
  protected readonly Scroller scroll;
  protected RowBoard(){Dock=DockStyle.Fill;scroll=new Scroller(this);SetStyle(ControlStyles.Selectable,true);TabStop=true;}
  protected abstract void Step(int by);
  protected override bool IsInputKey(Keys k){return k==Keys.Up||k==Keys.Down||k==Keys.Enter||base.IsInputKey(k);}
  protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){Step(e.KeyCode==Keys.Up?-1:1);e.Handled=true;}}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  protected override void OnMouseMove(MouseEventArgs e){if(!scroll.Move(e.Location))base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){if(CanFocus&&!Focused)Focus();if(scroll.Down(e.Location)){DownId=null;return;}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(!scroll.Up())base.OnMouseUp(e);}
  protected override void OnMouseWheel(MouseEventArgs e){if(scroll.Max==0){base.OnMouseWheel(e);return;}scroll.Wheel(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
  protected void Reveal(int top,int height){if(top<scroll.Offset)scroll.Jump(top);else if(top+height>scroll.Offset+scroll.View.Height)scroll.Jump(top+height-scroll.View.Height);}
  protected void Cover(Graphics g,int head){Hits.RemoveAll(h=>h.Box.Bottom<=head);foreach(var h in Hits)h.Box=Rectangle.Intersect(h.Box,scroll.View);Draw.Fill(g,new Rectangle(0,0,Width,head),Theme.Panel);}
  // Neutral bar: it measures a part of the whole, not something good or bad.
  internal static void Share(Graphics g,Rectangle r,double part){Draw.Box(g,r,Theme.BorderStrong,null,2);int w=(int)Math.Round(r.Width*Math.Max(0,Math.Min(1,part)));if(w>0)Draw.Box(g,new Rectangle(r.X,r.Y,Math.Max(w,r.Height),r.Height),Theme.Text2,null,2);}
 }

 public sealed class ThemeList:RowBoard {
  public List<ThemeRow> Rows=new List<ThemeRow>();public string Selected;public Action<string> Pick;const int H=83;
  public ThemeList(){AccessibleName="Temas por volume em 5 minutos";}
  protected override void Step(int by){int i=Rows.FindIndex(r=>r.Key==Selected);i=Math.Max(0,Math.Min(Rows.Count-1,i+by));if(Rows.Count==0)return;Pick(Rows[i].Key);Reveal(i*Theme.S(H),Theme.S(H));}
  protected override void Render(Graphics g){
   int head=Theme.S(41),h=Theme.S(H),x=Theme.S(Theme.Gutter),w=Width-x-Theme.S(18);scroll.View=new Rectangle(0,head,Width,Math.Max(1,Height-head));scroll.Content=Rows.Count*h+Theme.S(56);scroll.Clamp();double top=Rows.Count==0?0:Rows.Max(r=>r.Share??0);int y=head-scroll.Offset;
   foreach(var r in Rows){
    string key=r.Key;var box=new Rectangle(0,y,Width,h);y+=h;if(box.Bottom<head||box.Y>Height)continue;bool on=key==Selected;string id="t"+key;Draw.Fill(g,box,on?Theme.Selected:Hot(id)?Theme.BgAlt:Theme.Panel);if(on)Draw.Fill(g,new Rectangle(0,box.Y,Theme.S(3),h),Theme.Gold);Draw.LineH(g,0,box.Bottom-1,Width,Theme.Border);
    string v=Fmt.Usd(r.Volume),part=(r.Share.HasValue?Fmt.Pct(r.Share,0):Fmt.None)+" do volume";int vw=Draw.Width(v,Theme.Ui(14)),pw=Draw.Width(part,Theme.Ui(12));
    Draw.Text(g,r.Name,Theme.Ui(14,true),new Rectangle(x,box.Y+Theme.S(12),w-vw-Theme.S(8),Theme.S(22)),Theme.Text);Draw.Text(g,v,Theme.Ui(14),new Rectangle(x,box.Y+Theme.S(12),w,Theme.S(22)),Theme.Text,2);
    Share(g,new Rectangle(x,box.Y+Theme.S(41),w,Theme.S(4)),top>0?(r.Share??0)/top:0);
    string many=r.Tokens.Length+(r.Tokens.Length==1?" token":" tokens"),rise=many+", "+r.Up+" em alta";Draw.Text(g,Draw.Width(rise,Theme.Ui(12))<=w-pw-Theme.S(6)?rise:many,Theme.Ui(12),new Rectangle(x,box.Y+Theme.S(52),w-pw-Theme.S(6),Theme.S(18)),Theme.Text3);Draw.Text(g,part,Theme.Ui(12),new Rectangle(x,box.Y+Theme.S(52),w,Theme.S(18)),Theme.Text3,2);
    if(on&&Focused)g.DrawRectangle(Theme.Pen(Theme.Focus),0,box.Y,Width-1,h-1);Hit(box,id,()=>Pick(key),()=>new Tip(r.Name).Row("Tokens",r.Tokens.Length.ToString()).Row("Em alta 5 min",r.Up+" de "+r.Known+" com variação informada").Row("Volume 5 min",Fmt.Usd(r.Volume)).Row("Títulos do RSS",r.News.Length.ToString()));
   }
   Draw.Wrap(g,Rows.Count==0?"Sem cotações recentes para agrupar.":"Agrupamento local, pelo nome e ticker.",Theme.Ui(12.5),new Rectangle(x,y+Theme.S(12),w,Theme.S(40)),Theme.Text3);
   Cover(g,head);Draw.Text(g,"Temas por volume em 5 min",Theme.Ui(12.5),new Rectangle(x,Theme.S(4),w,head-Theme.S(4)),Theme.Text3);scroll.Paint(g);
  }
 }

 // The theme that is open: its numbers, the headlines with a word of the theme and the tokens that move it.
 public sealed class ThemeView:RowBoard {
  public ThemeRow Row;public string News,Source="";public bool All;public Action<Token> Open;public Action<string> PickNews;
  public ThemeView(){AccessibleName="Tema escolhido";}
  public void Set(ThemeRow r){if(Row==null||r==null||Row.Key!=r.Key)scroll.Jump(0);Row=r;if(r==null||News==null||!r.News.Contains(News))News=r==null?null:r.News.FirstOrDefault();Invalidate();}
  protected override void Step(int by){if(Row==null||Row.News.Length==0)return;int i=Math.Max(0,Math.Min(Row.News.Length-1,Array.IndexOf(Row.News,News)+by));News=Row.News[i];Invalidate();}
  protected override void Render(Graphics g){
   if(Row==null){scroll.View=ClientRectangle;scroll.Content=0;Draw.Text(g,"Nenhum tema com cotação recente.",Theme.Ui(13),ClientRectangle,Theme.Text3,1);return;}
   var r=Row;int x=Theme.S(24),w=Width-2*x,y=-scroll.Offset;scroll.View=ClientRectangle;
   Draw.Text(g,r.Name,Theme.Ui(18,true),new Rectangle(x,y+Theme.S(14),w,Theme.S(28)),Theme.Text);y+=Theme.S(54);
   var facts=new[]{new{K="Volume 5 min",V=Fmt.Usd(r.Volume),T="Soma do volume informado dos tokens do tema."},new{K="Participação",V=r.Share.HasValue?Fmt.Pct(r.Share,0):Fmt.None,T="Parte do volume de 5 minutos de todos os tokens com cotação recente."},new{K="Índice médio",V=Fmt.Score(r.Score),T=r.Score.HasValue?"Média da nota de narrativa dos tokens do tema. É heurística e não mede viralidade.":"Sem tema definido, não há índice."},new{K="Em alta 5 min",V=r.Up+" de "+r.Known,T="Só conta os tokens com variação informada."},new{K="Líder",V=r.Lead.Symbol??"Sem ticker",T="Maior volume em 5 minutos. Clique para abrir no Investigador."},new{K="MC do líder",V=Fmt.Usd(r.Lead.MC),T="Valor de mercado informado pela fonte."}};
   int fx=x,fh=Theme.S(46);foreach(var f in facts){bool link=f.K=="Líder";int fw=Math.Max(Draw.Width(f.K,Theme.Ui(12.5)),Math.Min(Theme.S(150),Draw.Width(f.V,Theme.Ui(16))))+Theme.S(4);if(fx+fw>x+w&&fx>x){fx=x;y+=fh;}var box=new Rectangle(fx,y,fw,Theme.S(42));Draw.Text(g,f.K,Theme.Ui(12.5),new Rectangle(fx,y,fw,Theme.S(18)),Theme.Text3);Draw.Text(g,f.V,Theme.Ui(16),new Rectangle(fx,y+Theme.S(18),fw,Theme.S(23)),link?(Hot("lead")?Theme.GoldHover:Theme.Focus):f.V==Fmt.None?Theme.Text3:Theme.Text);var lead=r.Lead;string help=f.T;Hit(box,link?"lead":"f"+f.K,link?()=>Open(lead):(Action)null,()=>new Tip(f.K+"  "+f.V,help));fx+=fw+Theme.S(28);}
   y+=fh+Theme.S(8);Draw.LineH(g,0,y,Width,Theme.Border);y+=Theme.S(1);
   Draw.Text(g,"Publicações e evidências",Theme.Ui(12.5),new Rectangle(x,y+Theme.S(8),w,Theme.S(24)),Theme.Text3);y+=Theme.S(36);
   if(r.News.Length==0){Icons.Paint(g,"newspaper",x,y+Theme.S(9),16,Theme.Text3);Draw.Wrap(g,"Nenhum título do RSS cita uma palavra deste tema.",Theme.Ui(13),new Rectangle(x+Theme.S(26),y+Theme.S(7),w-Theme.S(26),Theme.S(36)),Theme.Text3);y+=Theme.S(48);Draw.LineH(g,0,y-1,Width,Theme.Border);}
   foreach(var n in r.News){string title=n;bool on=n==News;int kind=Draw.Width("Notícia",Theme.Ui(12.5))+Theme.S(16),th=Math.Min(Theme.S(42),Draw.WrapHeight(n,Theme.Ui(14),Math.Max(10,w-kind))),rh=th+Theme.S(42);var box=new Rectangle(0,y,Width,rh);if(on||Hot("n"+n))Draw.Fill(g,box,on?Theme.Selected:Theme.BgAlt);if(on)Draw.Fill(g,new Rectangle(0,y,Theme.S(3),rh),Theme.Gold);Draw.Wrap(g,n,Theme.Ui(14),new Rectangle(x,y+Theme.S(12),w-kind,th+2),Theme.Text);Draw.Text(g,"Cointelegraph, RSS",Theme.Ui(12),new Rectangle(x,y+Theme.S(14)+th,w,Theme.S(18)),Theme.Text3);Draw.Text(g,"Notícia",Theme.Ui(12.5),new Rectangle(x,y+Theme.S(12),w,Theme.S(18)),Theme.Text3,2);Draw.LineH(g,0,box.Bottom-1,Width,Theme.Border);Hit(box,"n"+n,()=>{News=title;if(PickNews!=null)PickNews(title);Invalidate();},(Func<Tip>)null);y+=rh;}
   y+=Theme.S(16);bool wide=w>=Theme.S(620);int cw=wide?(w-Theme.S(40))/2:w,low=y,bx=wide?x+cw+Theme.S(40):x;low=Chosen(g,x,y,cw);if(!wide)y=low+Theme.S(18);
   int end=Bars(g,bx,y,cw);y=Math.Max(low,end)+Theme.S(18);scroll.Content=y+scroll.Offset;int was=scroll.Offset;scroll.Clamp();if(was!=scroll.Offset)Invalidate();scroll.Paint(g);
  }
  int Chosen(Graphics g,int x,int y,int w){
   Draw.Text(g,"Publicação escolhida",Theme.Ui(13,true),new Rectangle(x,y,w,Theme.S(22)),Theme.Text);y+=Theme.S(30);if(News==null){Draw.Wrap(g,"Nenhuma. O RSS é consultado durante a pesquisa automática, no máximo a cada 10 minutos.",Theme.Ui(13),new Rectangle(x,y,w,Theme.S(42)),Theme.Text3);return y+Theme.S(46);}
   int h=Draw.WrapHeight(News,Theme.Ui(15),w);Draw.Wrap(g,News,Theme.Ui(15),new Rectangle(x,y,w,h+2),Theme.Text);y+=h+Theme.S(10);
   // The feed does not tell the reach, and the program does not keep the hour of each title. Both are said, not filled in.
   foreach(var f in new[]{new{K="Fonte",V="Cointelegraph, RSS"},new{K="Consulta",V=Source},new{K="Horário da publicação",V=Fmt.None},new{K="Alcance informado",V=Fmt.None},new{K="Ligação com o tema",V="palavra no título"}}){int kw=Draw.Width(f.K,Theme.Ui(13))+Theme.S(10),fh=Math.Max(Theme.S(26),Draw.WrapHeight(f.V,Theme.Ui(13),Math.Max(10,w-kw))+Theme.S(8));Draw.Text(g,f.K,Theme.Ui(13),new Rectangle(x,y,kw,Theme.S(26)),Theme.Text3);if(fh>Theme.S(26))Draw.Wrap(g,f.V,Theme.Ui(13),new Rectangle(x+kw,y+Theme.S(4),w-kw,fh),Theme.Text);else Draw.Text(g,f.V,Theme.Ui(13),new Rectangle(x+kw,y,w-kw,fh),f.V==Fmt.None?Theme.Text3:Theme.Text,2);y+=fh;}
   string note="A relação entre publicação e token vem do nome. Coincidência não é causa.";int nh=Draw.WrapHeight(note,Theme.Ui(12.5),w);Draw.Wrap(g,note,Theme.Ui(12.5),new Rectangle(x,y+Theme.S(6),w,nh+2),Theme.Text3);return y+nh+Theme.S(10);
  }
  int Bars(Graphics g,int x,int y,int w){
   var top=Row.Tokens.Take(All?60:8).ToArray();Draw.Text(g,"Volume 5 min por token",Theme.Ui(13,true),new Rectangle(x,y,w,Theme.S(22)),Theme.Text);Draw.Text(g,top.Length<Row.Tokens.Length?top.Length+" maiores de "+Row.Tokens.Length:"",Theme.Ui(12),new Rectangle(x,y,w,Theme.S(22)),Theme.Text3,2);y+=Theme.S(28);double max=Math.Max(1e-9,top.Max(t=>t.Volume??0));int nw=Math.Min(Theme.S(116),w*3/10),vw=Theme.S(72);
   foreach(var t in top){var token=t;var box=new Rectangle(x,y,w,Theme.S(30));string id="b"+t.Address;Draw.Text(g,t.Symbol??"Sem ticker",Theme.Ui(13),new Rectangle(x,y,nw-Theme.S(8),box.Height),Hot(id)?Theme.Focus:Theme.Text);if(Fmt.Known(t.Volume))Share(g,new Rectangle(x+nw,y+Theme.S(13),Math.Max(10,w-nw-vw),Theme.S(4)),t.Volume.Value/max);Draw.Text(g,Fmt.Usd(t.Volume),Theme.Ui(13),new Rectangle(x,y,w,box.Height),Fmt.Known(t.Volume)?Theme.Text:Theme.Text3,2);Hit(box,id,()=>Open(token),()=>new Tip((token.Symbol??"Sem ticker")+"  "+Fmt.Short(token.Address)).Row("Volume 5 min",Fmt.Usd(token.Volume)));y+=box.Height;}
   return y;
  }
 }

 // Tokens of the theme. Each one is told by its contract, so two with the same name never look like one.
 public sealed class ThemeTokens:RowBoard {
  public Token[] Tokens=new Token[0];readonly ITokenHost host;readonly Func<Token,TokenView> look;const int H=56;int at=-1;
  public ThemeTokens(ITokenHost owner,Func<Token,TokenView> view){host=owner;look=view;AccessibleName="Tokens ligados ao tema";}
  public void Set(Token[] list,bool other){Tokens=list;if(other){at=-1;scroll.Jump(0);}Invalidate();}
  protected override void Step(int by){if(Tokens.Length==0)return;at=Math.Max(0,Math.Min(Tokens.Length-1,at+by));Reveal(at*Theme.S(H),Theme.S(H));Invalidate();}
  protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Enter&&at>=0&&at<Tokens.Length)Ui.Try(()=>host.OpenToken(look(Tokens[at])));}
  protected override void Render(Graphics g){
   int head=Theme.S(41),h=Theme.S(H),x=Theme.S(18),right=Width-Theme.S(18);scroll.View=new Rectangle(0,head,Width,Math.Max(1,Height-head));scroll.Content=Tokens.Length*h;scroll.Clamp();
   for(int i=scroll.Offset/h;i<Tokens.Length&&i*h<scroll.Offset+scroll.View.Height;i++){
    var t=Tokens[i];var v=look(t);int y=head+i*h-scroll.Offset;var box=new Rectangle(0,y,Width,h);string id="k"+v.Key;if(Hot(id)||Focused&&at==i)Draw.Fill(g,box,Theme.BgAlt);if(Focused&&at==i)Draw.Fill(g,new Rectangle(0,y,Theme.S(3),h),Theme.Focus);Draw.LineH(g,0,box.Bottom-1,Width,Theme.Border);
    int s=Theme.S(34);var pic=new Rectangle(x,y+(h-s)/2,s,s);TokenImages.Paint(g,host.Picture(t),t.Symbol,t.Address,pic);TokenImages.Mark(g,pic,t.Migrated==true,t.Migrated==false?t.CurveProgress:null,Theme.Panel);
    string mc=Fmt.Usd(t.MC),move=Fmt.Change(t.Change);int mw=Math.Max(Draw.Width(mc,Theme.Ui(13)),Draw.Width(move,Theme.Ui(12.5))+Theme.S(20))+Theme.S(6),tx=pic.Right+Theme.S(12),room=right-tx-mw;
    int sw=Math.Min(room,Draw.Width(v.Symbol,Theme.Ui(13,true))+2);Draw.Text(g,v.Symbol,Theme.Ui(13,true),new Rectangle(tx,y+Theme.S(9),sw,Theme.S(19)),Theme.Text);if(room-sw>Theme.S(60))Draw.Text(g,Fmt.Short(t.Address),Theme.Ui(12),new Rectangle(tx+sw+Theme.S(4),y+Theme.S(9),room-sw-Theme.S(4),Theme.S(19)),Theme.Text3);
    var tint=TokenView.Tint(v.State);Icons.Paint(g,TokenView.Icon(v.State),tx,y+Theme.S(31),13,tint);Draw.Text(g,TokenView.Label(v.State),Theme.Ui(12.5),new Rectangle(tx+Theme.S(18),y+Theme.S(28),room-Theme.S(18),Theme.S(19)),tint);
    Draw.Text(g,mc,Theme.Ui(13),new Rectangle(right-mw,y+Theme.S(9),mw,Theme.S(19)),Fmt.Known(t.MC)?Theme.Text:Theme.Text3,2);int five=Theme.S(18);Draw.Text(g,"5m",Theme.Ui(12),new Rectangle(right-five,y+Theme.S(28),five,Theme.S(19)),Theme.Text3,2);Draw.Text(g,move,Theme.Ui(12.5),new Rectangle(right-mw,y+Theme.S(28),mw-five-Theme.S(3),Theme.S(19)),!Fmt.Known(t.Change)?Theme.Text3:t.Change>0?Theme.Green:t.Change<0?Theme.Red:Theme.Text2,2);
    Hit(box,id,()=>host.OpenToken(v),()=>new Tip(v.Symbol+"  "+v.Name,v.Reason).Row("Contrato",t.Address).Row("Decisão",TokenView.Label(v.State)).Row("Volume 5 min",Fmt.Usd(t.Volume)).Row("Liquidez",Fmt.Usd(t.Liquidity)),()=>host.TokenMenu(v));
   }
   Cover(g,head);Draw.Text(g,"Tokens ligados, "+Tokens.Length,Theme.Ui(12.5),new Rectangle(x,Theme.S(4),right-x,head-Theme.S(4)),Theme.Text3);scroll.Paint(g);
  }
 }

 public partial class MainForm {
  ThemeList themeList;ThemeView themeView;ThemeTokens themeTokens;string themePick;Deck themeDeck;
  Control BuildThemes(){
   themeList=new ThemeList{Pick=k=>{themePick=k;RenderNarratives();}};themeView=new ThemeView{Open=t=>OpenToken(ViewOf(t))};themeTokens=new ThemeTokens(this,ViewOf);
   themeDeck=new Deck(false,1);themeDeck.Add(themeList,1,240).Add(themeView,3.1,360).Add(themeTokens,1.15,270);
   // With the side panel open there is no room for three columns. The list of tokens gives its place and the bars show every token instead of the eight largest.
   themeDeck.SizeChanged+=delegate{if(themeDeck.Width<=0)return;bool room=themeDeck.Width>=Theme.S(880);themeDeck.Show(themeTokens,room);themeView.All=!room;themeView.Invalidate();};return themeDeck;
  }
  void RenderThemes(Token[] fresh){
   var rows=ThemeRow.Of(fresh,newsHeadlines);if(!rows.Any(r=>r.Key==themePick))themePick=rows.Count==0?null:rows[0].Key;var row=rows.FirstOrDefault(r=>r.Key==themePick);bool other=themeList.Selected!=themePick;
   themeList.Rows=rows;themeList.Selected=themePick;themeList.Invalidate();themeView.Source=Names.Human(newsState);themeView.Set(row);themeTokens.Set(row==null?new Token[0]:row.Tokens,other);
  }
 }
}
