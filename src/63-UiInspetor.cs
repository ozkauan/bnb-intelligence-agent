using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class CheckLine {public bool? Ok;public string Label,Detail,Group;public CheckLine(string group,bool? ok,string label,string detail){Group=group;Ok=ok;Label=label;Detail=detail;}}
 // Everything the side panel shows, built from the engine's own rules.
 public sealed class TokenReport {public TokenView View;public string Profile,Confidence,ConfidenceNote,Trend;public List<CheckLine> Decision=new List<CheckLine>(),Security=new List<CheckLine>();public Indicator[] Indicators=new Indicator[0];public Position Position;public string Wallet;public double? PositionPnl;public List<GridRow> Costs=new List<GridRow>();}

 public sealed class Inspector:Surface {
  readonly Scroller scroll;readonly ITokenHost host;TokenReport report;public Action Close,Evidence,Buy,Audit;public Func<bool> Auditing;bool all,deep;string shown;
  // Beside the chart, whose page already shows who the token is and its market, the panel starts at the decision.
  public bool Deep{get{return deep;}set{if(deep==value)return;deep=value;scroll.Jump(0);Invalidate();}}
  // Over the lists, when the window has no room for it beside them. A line marks where it begins.
  bool over;public bool Over{get{return over;}set{if(over==value)return;over=value;Invalidate();}}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(over)Draw.LineV(e.Graphics,0,0,Height,Theme.BorderStrong);}
  public Inspector(ITokenHost owner){host=owner;scroll=new Scroller(this);BackColor=Theme.BgAlt;AccessibleName="Painel do token";SetStyle(ControlStyles.Selectable,true);}
  public TokenReport Report{get{return report;}}
  public void Set(TokenReport r){string key=r==null?null:r.View.Key;if(key!=shown){shown=key;all=false;scroll.Jump(0);}report=r;Invalidate();}
  int X{get{return Theme.S(20);}} int W{get{return Width-Theme.S(40);}} const int Foot=60;
  protected override void Render(Graphics g){
   int head=deep&&report!=null?Theme.S(6):Theme.S(44);scroll.View=new Rectangle(0,head,Width,Math.Max(1,Height-head-Theme.S(report==null?0:Foot)));
   if(report==null){Bar(g,head);Icons.Paint(g,"crosshair",Width/2-Theme.S(11),head+Theme.S(60),22,Theme.Track);TextRenderer.DrawText(g,"Clique em um token para ver preço, segurança e a decisão do agente.",Theme.Ui(13),new Rectangle(Theme.S(30),head+Theme.S(94),Math.Max(10,Width-Theme.S(60)),Theme.S(60)),Theme.Text3,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak);return;}
   scroll.Clamp();var save=g.Save();g.SetClip(scroll.View);int y=head-scroll.Offset;int from=y;
   if(deep)y=Decision(g,y+Theme.S(8));else{y=Header(g,y+Theme.S(4));y=Decision(g,Cut(g,y));y=Metrics(g,Cut(g,y));}if(report.View.Market==null)y=Scores(g,Cut(g,y));if(report.Costs.Count>0)y=Costs(g,Cut(g,y));if(deep)y=Security(g,Cut(g,y));if(report.Indicators.Length>0)y=Information(g,Cut(g,y));if(!deep)y=Security(g,Cut(g,y));y+=Theme.S(16);scroll.Content=y-from;g.Restore(save);
   Hits.RemoveAll(h=>h.Box.Bottom<=head||h.Box.Y>=scroll.View.Bottom);foreach(var h in Hits)h.Box=Rectangle.Intersect(h.Box,scroll.View);scroll.Paint(g);if(deep)Draw.Fill(g,new Rectangle(0,0,Width,head),Theme.BgAlt);else Bar(g,head);Commands(g);
  }
  // Thin line between two subjects of the panel.
  int Cut(Graphics g,int y){y+=Theme.S(14);Draw.LineH(g,X,y,W,Theme.BorderStrong);return y+Theme.S(13);}
  void Bar(Graphics g,int h){Draw.Fill(g,new Rectangle(0,0,Width,h),Theme.BgAlt);Draw.Text(g,"Token selecionado",Theme.Ui(13,true),new Rectangle(X,0,W-Theme.S(40),h),Theme.Text2);var x=new Rectangle(Width-Theme.S(42),(h-Theme.S(32))/2,Theme.S(32),Theme.S(32));if(Hot("close"))Draw.Box(g,x,Theme.Hover,null,8);Icons.Paint(g,"x",x.X+Theme.S(8),x.Y+Theme.S(8),16,Hot("close")?Theme.Text:Theme.Text2);Hit(x,"close",Close,"Recolher painel (Esc)");}
  void Commands(Graphics g){
   int h=Theme.S(Foot),y=Height-h,gap=Theme.S(8);Draw.Fill(g,new Rectangle(0,y,Width,h),Theme.BgAlt);Draw.LineH(g,0,y,Width,Theme.BorderStrong);bool busy=Auditing!=null&&Auditing();var v=report.View;
   if(v.Market!=null){Push(g,new Rectangle(X,y+Theme.S(13),W,Theme.S(34)),"Investigar · "+NetScope.Title(v.Market.Chain),"chart-candlestick",()=>host.OpenToken(v),true);return;}
   if(deep){int half=(W-3*gap-Theme.S(60))/2,x=X;Push(g,new Rectangle(x,y+Theme.S(13),half,Theme.S(34)),busy?"Consultando":"Auditar","refresh-cw",busy?null:Audit,false);x+=half+gap;Push(g,new Rectangle(x,y+Theme.S(13),half,Theme.S(34)),"Simular…","wallet",Buy,false);x+=half+gap;x=Small(g,x,y+Theme.S(14),"star","star",()=>host.ToggleFavorite(v),v.Favorite?"Remover dos favoritos":"Favoritar",v.Favorite);Small(g,x,y+Theme.S(14),"more-vertical","menu",()=>host.TokenMenu(v),"Mais ações",false);return;}
   int w=(W-2*gap)/3;
   Push(g,new Rectangle(X,y+Theme.S(13),w,Theme.S(34)),"Investigar","chart-candlestick",()=>host.OpenToken(report.View),true);Push(g,new Rectangle(X+w+gap,y+Theme.S(13),w,Theme.S(34)),busy?"Consultando":"Auditar","refresh-cw",busy?null:Audit,false);Push(g,new Rectangle(X+2*(w+gap),y+Theme.S(13),w,Theme.S(34)),"Simular…","wallet",Buy,false);
  }
  void Push(Graphics g,Rectangle r,string text,string icon,Action click,bool main){bool hot=click!=null&&Hot(text);var ink=main?Theme.OnGold:click==null?Theme.Off:Theme.Text;var f=Theme.Ui(13,true);Draw.Box(g,r,main?hot?Theme.GoldHover:Theme.Gold:hot?Theme.Pressed:Theme.Hover,null,9);int tw=Draw.Width(text,f),icons=tw+Theme.S(29)<=r.Width?Theme.S(22):0,x=r.X+Math.Max(Theme.S(4),(r.Width-tw-icons)/2);if(icons>0)Icons.Paint(g,icon,x,r.Y+(r.Height-Theme.S(16))/2,16,ink);Draw.Text(g,text,f,new Rectangle(x+icons,r.Y,r.Right-x-icons,r.Height-1),ink);Hit(r,text,click,text=="Simular…"?"Abre a ordem manual. Nada é comprado neste clique.":text=="Auditar"?"Consulta as fontes agora para este token":null);}
  int Small(Graphics g,int x,int y,string icon,string id,Action click,string tip,bool on){int s=Theme.S(32);var b=new Rectangle(x,y,s,s);if(Hot(id))Draw.Box(g,b,Theme.Hover,null,8);Icons.Paint(g,icon,b.X+Theme.S(8),b.Y+Theme.S(8),16,on?Theme.Focus:Theme.Text2,on);Hit(b,id,click,tip);return b.Right;}
  // What the simulator would charge now for the entry that is set. The same numbers of Portfólio, Viabilidade.
  int Costs(Graphics g,int y){
   y=Caption(g,"Custos da entrada",y,"simulados, ida e volta");foreach(var r in report.Costs){var row=r;string k=Convert.ToString(r.Cells[0]),v=Convert.ToString(r.Cells[1]),more=Convert.ToString(r.Cells[2]);bool none=v==Fmt.None;int h=Theme.S(26);Draw.Text(g,k,Theme.Ui(13),new Rectangle(X,y,W,h),Theme.Text2);int kw=Draw.Width(k,Theme.Ui(13))+Theme.S(8);Draw.Text(g,none&&more.Length>0?more:v,Theme.Ui(13),new Rectangle(X+kw,y,W-kw,h),none?Theme.Amber:Theme.Text,2);
    Hit(new Rectangle(X,y,W,h),"c"+k,null,()=>new Tip(k+"  "+v,row.Tips!=null&&row.Tips.ContainsKey(0)?row.Tips[0]:null).Row("Conta",more));y+=h;}return y;
  }
  int Header(Graphics g,int y){
   var v=report.View;var t=v.T;int side=Theme.S(48);var pic=new Rectangle(X,y,side,side);TokenImages.Paint(g,host.Picture(t),t.Symbol,t.Address,pic);TokenImages.Mark(g,pic,t.Migrated==true,t.Migrated==false?t.CurveProgress:null,Theme.BgAlt,v.Market==null?Chains.Bsc:v.Market.Chain);Hit(pic,"pic",null,()=>new Tip(v.Symbol+"  "+v.Name,t.Migrated==true?"Migração do Four.meme confirmada no contrato.":t.Migrated==false?"Na curva do Four.meme"+(t.CurveProgress.HasValue?", "+Fmt.Pct(t.CurveProgress)+" da arrecadação (lido no contrato).":"."):"Migração não verificada."));
   int x=X+side+Theme.S(13),room=X+W-x;var big=Theme.Ui(18,true);int sw=Math.Min(Draw.Width(v.Symbol,big)+2,room-Theme.S(62));Draw.Text(g,v.Symbol,big,new Rectangle(x,y+Theme.S(1),sw,Theme.S(26)),Theme.Text);
   var star=new Rectangle(x+sw+Theme.S(4),y+Theme.S(1),Theme.S(26),Theme.S(26));if(Hot("star"))Draw.Box(g,star,Theme.Hover,null,7);Icons.Paint(g,"star",star.X+Theme.S(5),star.Y+Theme.S(5),16,v.Favorite?Theme.Focus:Theme.Text2,v.Favorite);Hit(star,"star",()=>host.ToggleFavorite(v),v.Favorite?"Remover dos favoritos":"Favoritar");
   var dots=new Rectangle(star.Right+Theme.S(2),star.Y,star.Width,star.Height);if(Hot("menu"))Draw.Box(g,dots,Theme.Hover,null,7);Icons.Paint(g,"more-vertical",dots.X+Theme.S(5),dots.Y+Theme.S(5),16,Theme.Text2);Hit(dots,"menu",()=>host.TokenMenu(v),"Mais ações");
   Draw.Text(g,v.Name,Theme.Ui(13),new Rectangle(x,y+Theme.S(26),room,Theme.S(20)),Theme.Text3);y+=side+Theme.S(12);
   string ca=Fmt.Short(t.Address);y=Fact(g,"Contrato",ca,y,"ca",()=>host.CopyText(t.Address,"Contrato copiado"),"Copiar contrato "+t.Address);
   y=Fact(g,"Pool",Fmt.Short(t.Pair)+(t.Dex==null?"":" · "+t.Dex),y,"pair",string.IsNullOrEmpty(t.Pair)?(Action)null:()=>host.CopyText(t.Pair,"Pool copiado"),"Copiar pool "+t.Pair);y=Fact(g,"Idade do pool",Fmt.Age(t.Age),y);
   if(v.Market!=null)return Fact(g,"Rede",NetScope.Title(v.Market.Chain),y);
   string audit=t.SecuritySeen==DateTime.MinValue?"Pendente":t.RecentSecurity?Fmt.Ago(t.SecuritySeen):"Vencida";y=Fact(g,"Auditoria",audit,y,null,null,null,t.RecentSecurity?Theme.Text:Theme.Amber);
   // Links that leave the program, always in the same place.
   Draw.Text(g,"Abrir fora",Theme.Ui(12.5),new Rectangle(X,y,W,Theme.S(24)),Theme.Text3);int lx=X+W;foreach(var l in new[]{new{I="chart-candlestick",U="https://dexscreener.com/bsc/"+(PublicApi.IsAddress(t.Pair)?t.Pair:t.Address),T="Abrir no DexScreener"},new{I="search",U="https://bscscan.com/token/"+t.Address,T="Abrir no BscScan"},new{I="globe",U=t.Site,T="Site declarado pelo projeto, não verificado"},new{I="x",U=t.Twitter,T="Perfil no X declarado pelo projeto, não verificado"},new{I="send",U=t.Telegram,T="Telegram declarado pelo projeto, não verificado"}}.Reverse()){if(string.IsNullOrEmpty(l.U))continue;string url=l.U;lx-=Theme.S(26);var b=new Rectangle(lx,y-Theme.S(1),Theme.S(26),Theme.S(26));if(Hot(l.T))Draw.Box(g,b,Theme.Hover,null,7);if(l.I=="x")Draw.Text(g,"X",Theme.Ui(13,true),b,Hot(l.T)?Theme.Text:Theme.Text2,1);else Icons.Paint(g,l.I,b.X+Theme.S(6),b.Y+Theme.S(6),14,Hot(l.T)?Theme.Text:Theme.Text2);Hit(b,l.T,()=>host.OpenLink(url),l.T);}
   return y+Theme.S(24);
  }
  int Fact(Graphics g,string k,string v,int y,string id=null,Action copy=null,string tip=null,Color? tint=null){
   int h=Theme.S(26),right=X+W;Draw.Text(g,k,Theme.Ui(12.5),new Rectangle(X,y,Theme.S(120),h),Theme.Text3);if(copy!=null){right-=Theme.S(20);Icons.Paint(g,"copy",right+Theme.S(6),y+Theme.S(6),13,Hot(id)?Theme.Text:Theme.Text2);}
   Draw.Text(g,v,Theme.Ui(13),new Rectangle(X+Theme.S(100),y,right-X-Theme.S(100),h),tint??Theme.Text,2);if(copy!=null)Hit(new Rectangle(X+Theme.S(100),y,W-Theme.S(100),h),id,copy,tip);return y+h;
  }
  int Caption(Graphics g,string text,int y,string right=null){Draw.Text(g,text,Theme.Ui(13,true),new Rectangle(X,y,W,Theme.S(20)),Theme.Text);if(right!=null){int w=Draw.Width(text,Theme.Ui(13,true))+Theme.S(10);Draw.Text(g,right,Theme.Ui(12),new Rectangle(X+w,y,W-w,Theme.S(20)),Theme.Text3,2);}return y+Theme.S(27);}
  int Decision(Graphics g,int y){
   var v=report.View;var tint=TokenView.Tint(v.State);var lines=report.Decision;var hidden=all?0:lines.Count(l=>l.Ok==true)>3&&lines.Count>7?lines.Count(l=>l.Ok==true)-3:0;var show=new List<CheckLine>();int kept=0;foreach(var l in lines.Where(l=>l.Ok==false).Concat(lines.Where(l=>!l.Ok.HasValue)).Concat(lines.Where(l=>l.Ok==true))){if(l.Ok==true&&hidden>0&&++kept>3)continue;show.Add(l);}
   string why=v.Reason.Length==0?"O agente ainda não avaliou este token.":v.Reason;int wh=Draw.WrapHeight(why,Theme.Ui(13),W),row=Theme.S(26);
   Icons.Paint(g,TokenView.Icon(v.State),X,y+Theme.S(4),16,tint);Draw.Text(g,TokenView.Label(v.State),Theme.Ui(15,true),new Rectangle(X+Theme.S(22),y,W-Theme.S(120),Theme.S(24)),tint);Draw.Text(g,report.Profile??"",Theme.Ui(12),new Rectangle(X+W-Theme.S(110),y+Theme.S(2),Theme.S(110),Theme.S(22)),Theme.Text3,2);y+=Theme.S(27);
   Draw.Wrap(g,why,Theme.Ui(13),new Rectangle(X,y,W,wh+2),Theme.Text);y+=wh+Theme.S(9);
   if(report.Position!=null){string p=report.Wallet+"  "+Fmt.Money(report.Position.Cost)+"  "+(report.PositionPnl.HasValue?Fmt.Signed(report.PositionPnl):"sem valor confirmado");Icons.Paint(g,"wallet",X,y+Theme.S(4),14,Theme.Green);Draw.Text(g,p,Theme.Ui(13,true),new Rectangle(X+Theme.S(22),y,W-Theme.S(22),Theme.S(22)),Theme.Text);y+=row;}
   foreach(var l in show)y+=Line(g,l,X,y,W);
   string more=all?"Mostrar menos":hidden>0?"+"+hidden+(hidden==1?" regra atendida":" regras atendidas"):"";if(more.Length>0){int mw=Draw.Width(more,Theme.Ui(13))+4;var mb=new Rectangle(X,y,mw,row);Draw.Text(g,more,Theme.Ui(13),mb,Hot("more")?Theme.Text:Theme.Text2);Hit(mb,"more",()=>{all=!all;Invalidate();});}
   string ev="Ver evidências";int ew=Draw.Width(ev,Theme.Ui(13))+4;var eb=new Rectangle(X+W-ew,y,ew,row);Draw.Text(g,ev,Theme.Ui(13),eb,Hot("ev")?Theme.GoldHover:Theme.Focus,2);Hit(eb,"ev",v.Market==null?Evidence:(Action)(()=>host.OpenToken(v)),"Abre as evidências técnicas no Investigador");return y+Theme.S(22);
  }
  static int Line(Graphics g,CheckLine l,int x,int y,int w){
   var f=Theme.Ui(13);var small=Theme.Ui(12.5);int label=Draw.Width(l.Label,f),indent=Theme.S(23),detail=l.Detail==null?0:Draw.Width(l.Detail,small),row=Theme.S(26);bool one=label+detail+Theme.S(10)<=w-indent;int dh=one||detail==0?0:Draw.WrapHeight(l.Detail,small,w-indent),h=row+(dh>0?dh+Theme.S(3):0);if(g==null)return h;
   // The sign tells the result without the color: a check, a cross or a question mark.
   var tint=l.Ok==true?Theme.Green:l.Ok==false?Theme.Purple:Theme.Amber;Icons.Paint(g,l.Ok==true?"check":l.Ok==false?"x":"circle-help",x,y+Theme.S(6),14,tint);Draw.Text(g,l.Label,f,new Rectangle(x+indent,y,w-indent,row),l.Ok==true?Theme.Text2:Theme.Text);
   if(detail>0){if(one)Draw.Text(g,l.Detail,small,new Rectangle(x+indent+label+Theme.S(8),y,w-indent-label-Theme.S(8),row),l.Ok==true?Theme.Text3:tint,2);else Draw.Wrap(g,l.Detail,small,new Rectangle(x+indent,y+Theme.S(22),w-indent,dh+2),l.Ok==true?Theme.Text3:Theme.Text2);}return h;
  }
  int Metrics(Graphics g,int y){
   var t=report.View.T;bool old=DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2);y=Caption(g,"Mercado",y,"cotação "+Fmt.Ago(t.Seen));int cw=W/3,h=Theme.S(51);
   var cells=new[]{new{K="Preço",V=Fmt.Price(t.Price),C=Theme.Text,F=(string)null},new{K="Market cap",V=Fmt.Usd(t.MC),C=Theme.Text,F=Fmt.Full(t.MC)},new{K="Liquidez",V=Fmt.Usd(t.Liquidity),C=report.View.State==AgentState.Suspect?Theme.Red:Theme.Text,F=Fmt.Full(t.Liquidity)},new{K="Volume 5 min",V=Fmt.Usd(t.Volume),C=Theme.Text,F=Fmt.Full(t.Volume)},new{K="Variação 5 min",V=Fmt.Change(t.Change),C=!t.Change.HasValue?Theme.Text3:t.Change>0?Theme.Green:t.Change<0?Theme.Red:Theme.Text2,F=(string)null},new{K="Negócios 5 min",V=Fmt.Count(t.Buys)+" / "+Fmt.Count(t.Sells),C=Theme.Text,F="Compras / vendas do par nos últimos 5 minutos. São transações, não pessoas."}};
   for(int i=0;i<cells.Length;i++){int x=X+i%3*cw,cy=y+i/3*h;Draw.Text(g,cells[i].K,Theme.Ui(12),new Rectangle(x,cy,cw-4,Theme.S(17)),Theme.Text3);Draw.Text(g,cells[i].V,Theme.Ui(15,true),new Rectangle(x,cy+Theme.S(18),cw-4,Theme.S(22)),old||cells[i].V==Fmt.None?Theme.Text3:cells[i].C);if(cells[i].F!=null){string f=cells[i].F;Hit(new Rectangle(x,cy,cw,h),"m"+i,null,f);}}return y+2*h-Theme.S(8);
  }
  int Scores(Graphics g,int y){
   var t=report.View.T;y=Caption(g,"Motor de inteligência",y,"calculado neste PC");
   y=Score(g,"Oportunidade",t.Opportunity,Fmt.Score(t.Opportunity),Theme.Ivory,y,TokenMetrics.Opportunity(t));y=Score(g,"Risco",t.Risk,Fmt.Score(t.Risk),Theme.Purple,y,TokenMetrics.Risk(t));y=Score(g,"Narrativa",t.NarrativeScore,Fmt.Score(t.NarrativeScore),Theme.Text2,y,TokenMetrics.Get("narrativa").Explain(t));
   return Score(g,"Confiança histórica",null,report.Confidence??Fmt.None,Theme.Text2,y,new Tip("Confiança histórica",report.ConfidenceNote??"Precisa de 20 operações comparáveis."));
  }
  // Seven different questions. They are never added into one score.
  int Information(Graphics g,int y){
   if(report.Indicators.Length==0)return y;y=Caption(g,"Qualidade da informação",y,"o mouse mostra a conta");int lw=Theme.S(136),row=Theme.S(27);
   foreach(var i in report.Indicators){var item=i;var tint=i.Mood==Mood.Bad?Theme.Purple:i.Mood==Mood.Warn?Theme.Amber:Theme.Text2;int vw=Draw.Width(i.Text,Theme.Ui(13))+2;Draw.Text(g,i.Name,Theme.Ui(13),new Rectangle(X,y,lw,row),Theme.Text2);Draw.Text(g,i.Text,Theme.Ui(13),new Rectangle(X+W-vw,y,vw,row),i.Mood==Mood.Unknown?Theme.Text3:tint==Theme.Text2?Theme.Text:tint,2);int bw=W-lw-Math.Max(vw,Theme.S(66))-Theme.S(10);if(i.Percent.HasValue&&bw>Theme.S(20))Draw.Bar(g,new Rectangle(X+lw,y+Theme.S(12),bw,Theme.S(4)),i.Percent,tint);
    Hit(new Rectangle(X,y,W,row),"i"+i.Name,null,()=>new Tip(item.Name+"  "+item.Text+(item.Percent.HasValue?" ("+Fmt.Pct(item.Percent,0)+")":""),item.Formula).Row("Agora",item.Detail,item.Mood==Mood.Bad?Theme.Purple:item.Mood==Mood.Warn?Theme.Amber:(Color?)null));y+=row;}return y;
  }
  int Score(Graphics g,string label,double? value,string text,Color tint,int y,Tip tip){int lw=Theme.S(136),row=Theme.S(27),vw=Theme.S(value.HasValue||text.Length<4?38:92);Draw.Text(g,label,Theme.Ui(13),new Rectangle(X,y,lw,row),Theme.Text2);Draw.Text(g,text,Theme.Ui(13),new Rectangle(X+W-vw,y,vw,row),text.StartsWith(Fmt.None,StringComparison.Ordinal)?Theme.Text3:Theme.Text,2);int bw=W-lw-vw-Theme.S(10);if(bw>Theme.S(20))Draw.Bar(g,new Rectangle(X+lw,y+Theme.S(12),bw,Theme.S(4)),value,tint);Hit(new Rectangle(X,y,W,row),"s"+label,null,()=>tip);return y+row;}
  int Security(Graphics g,int y){
   y=Caption(g,"Segurança do contrato",y,"ausência de alerta não é garantia");foreach(var l in report.Security)y+=Line(g,l,X,y,W);return y;
  }
  protected override void OnMouseMove(MouseEventArgs e){if(!scroll.Move(e.Location))base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){Focus();if(e.Button==MouseButtons.Left&&scroll.Down(e.Location)){DownId=null;return;}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(!scroll.Up())base.OnMouseUp(e);}
  protected override void OnMouseWheel(MouseEventArgs e){TipWindow.Dismiss();scroll.Wheel(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
 }

 // Who the token is and its market, over the chart of the Investigador. When there is no room, the figures leave from the least to the most important.
 public sealed class TokenHead:Surface {
  readonly ITokenHost host;TokenView view;
  public TokenHead(ITokenHost owner){host=owner;Dock=DockStyle.Top;Height=Theme.S(66);AccessibleName="Token investigado";}
  public void Set(TokenView v){view=v;Invalidate();}
  protected override void Render(Graphics g){
   int x=Theme.S(Theme.Gutter),side=Theme.S(44);if(view==null){Draw.Text(g,"Nenhum token",Theme.Ui(18,true),new Rectangle(x,0,Width,Height),Theme.Text3);return;}
   var v=view;var t=v.T;var pic=new Rectangle(x,(Height-side)/2,side,side);TokenImages.Paint(g,host.Picture(t),t.Symbol,t.Address,pic);TokenImages.Mark(g,pic,t.Migrated==true,t.Migrated==false?t.CurveProgress:null,Theme.Panel);x=pic.Right+Theme.S(13);
   bool old=DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2);var ink=old?Theme.Text3:Theme.Text;var small=Theme.Ui(12);
   var list=new[]{new{K="Leitura",V=Fmt.Ago(t.Seen),C=old?Theme.Amber:Theme.Text,F="Hora da última cotação recebida, não do último negócio"},new{K="Volume 5 min",V=Fmt.Usd(t.Volume),C=ink,F=Fmt.Full(t.Volume)},new{K="Liquidez",V=Fmt.Usd(t.Liquidity),C=v.State==AgentState.Suspect?Theme.Red:ink,F=Fmt.Full(t.Liquidity)},new{K="Market cap",V=Fmt.Usd(t.MC),C=ink,F=Fmt.Full(t.MC)},new{K="5 min",V=Fmt.Change(t.Change),C=old||!t.Change.HasValue?Theme.Text3:t.Change>0?Theme.Green:t.Change<0?Theme.Red:Theme.Text2,F="Variação do preço em 5 minutos"},new{K="Preço",V=Fmt.Price(t.Price),C=ink,F="Preço do par em dólares"}};
   int right=Width-Theme.S(Theme.Gutter),keep=x+Theme.S(300);bool[] show=new bool[list.Length];int room=right-keep;for(int i=list.Length-1;i>=0;i--){var f=Theme.Ui(i==list.Length-1?18:15,true);int w=Math.Max(Draw.Width(list[i].K,small),Draw.Width(list[i].V,f))+Theme.S(26);if(room<w)break;room-=w;show[i]=true;}
   for(int i=0;i<list.Length;i++){if(!show[i])continue;var f=Theme.Ui(i==list.Length-1?18:15,true);int w=Math.Max(Draw.Width(list[i].K,small),Draw.Width(list[i].V,f))+2;right-=w;Draw.Text(g,list[i].K,small,new Rectangle(right,Theme.S(13),w,Theme.S(18)),Theme.Text3,2);Draw.Text(g,list[i].V,f,new Rectangle(right,Theme.S(31),w,Theme.S(23)),list[i].C,2);string tip=list[i].F;Hit(new Rectangle(right,Theme.S(10),w,Height-Theme.S(20)),"f"+i,null,tip);right-=Theme.S(24);}
   int end=right,sw=Math.Min(Draw.Width(v.Symbol,Theme.Ui(18,true))+2,end-x);Draw.Text(g,v.Symbol,Theme.Ui(18,true),new Rectangle(x,Theme.S(10),sw,Theme.S(25)),Theme.Text);int nx=x+sw+Theme.S(8);if(end-nx>Theme.S(30))Draw.Text(g,v.Name,Theme.Ui(13),new Rectangle(nx,Theme.S(12),end-nx,Theme.S(22)),Theme.Text3);
   int y=Theme.S(35),h=Theme.S(20);string ca="Contrato "+Fmt.Short(t.Address),po="Pool "+Fmt.Short(t.Pair)+(t.Dex==null?"":", "+t.Dex);int cw=Draw.Width(ca,small)+Theme.S(20);x=Copy(g,x,y,cw,h,ca,"ca",()=>host.CopyText(t.Address,"Contrato copiado"),"Copiar contrato "+t.Address)+Theme.S(14);int pw=Draw.Width(po,small)+Theme.S(20);if(x+pw<=end&&!string.IsNullOrEmpty(t.Pair))Copy(g,x,y,pw,h,po,"pool",()=>host.CopyText(t.Pair,"Pool copiado"),"Copiar pool "+t.Pair);
  }
  int Copy(Graphics g,int x,int y,int w,int h,string text,string id,Action click,string tip){var b=new Rectangle(x,y,w,h);var ink=Hot(id)?Theme.Text:Theme.Text2;Draw.Text(g,text,Theme.Ui(12),b,ink);Icons.Paint(g,"copy",b.Right-Theme.S(15),y+Theme.S(3),13,ink);Hit(b,id,click,tip);return b.Right;}
 }
}
