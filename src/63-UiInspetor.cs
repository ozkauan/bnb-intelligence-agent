using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class CheckLine {public bool? Ok;public string Label,Detail,Group;public CheckLine(string group,bool? ok,string label,string detail){Group=group;Ok=ok;Label=label;Detail=detail;}}
 // Everything the side panel shows, built from the engine's own rules.
 public sealed class TokenReport {public TokenView View;public string Profile,Confidence,ConfidenceNote,Trend;public List<CheckLine> Decision=new List<CheckLine>(),Security=new List<CheckLine>();public Indicator[] Indicators=new Indicator[0];public Position Position;public string Wallet;public double? PositionPnl;}

 public sealed class Inspector:Surface {
  readonly Scroller scroll;readonly ITokenHost host;TokenReport report;public Action Close,Evidence,Buy,Audit;public Func<bool> Auditing;bool all;string shown;
  public Inspector(ITokenHost owner){host=owner;scroll=new Scroller(this);BackColor=Theme.Panel;AccessibleName="Painel do token";SetStyle(ControlStyles.Selectable,true);}
  public TokenReport Report{get{return report;}}
  public void Set(TokenReport r){string key=r==null?null:r.View.Address;if(key!=shown){shown=key;all=false;scroll.Jump(0);}report=r;Invalidate();}
  int X{get{return Theme.S(14);}} int W{get{return Width-Theme.S(30);}}
  protected override void Render(Graphics g){
   int head=Theme.S(38);scroll.View=new Rectangle(0,head,Width,Math.Max(1,Height-head-Theme.S(report==null?0:52)));
   if(report==null){Bar(g,head);Icons.Paint(g,"crosshair",Width/2-Theme.S(11),head+Theme.S(60),22,Theme.BorderStrong);TextRenderer.DrawText(g,"Clique em um token para ver preço, segurança e a decisão do agente.",Theme.Ui(12.5),new Rectangle(Theme.S(30),head+Theme.S(94),Math.Max(10,Width-Theme.S(60)),Theme.S(60)),Theme.Text3,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak);return;}
   scroll.Clamp();var save=g.Save();g.SetClip(scroll.View);int y=head-scroll.Offset;int from=y;
   y=Header(g,y+Theme.S(10));y=Decision(g,y+Theme.S(12));y=Metrics(g,y+Theme.S(14));y=Information(g,y+Theme.S(16));y=Scores(g,y+Theme.S(16));y=Security(g,y+Theme.S(16));y+=Theme.S(12);scroll.Content=y-from;g.Restore(save);
   Hits.RemoveAll(h=>h.Box.Bottom<=head||h.Box.Y>=scroll.View.Bottom);foreach(var h in Hits)h.Box=Rectangle.Intersect(h.Box,scroll.View);scroll.Paint(g);Bar(g,head);Foot(g);
  }
  void Bar(Graphics g,int h){Draw.Fill(g,new Rectangle(0,0,Width,h),Theme.BgAlt);Draw.Text(g,"Token selecionado",Theme.Ui(13,true),new Rectangle(X,0,W-Theme.S(40),h),Theme.Text);var x=new Rectangle(Width-Theme.S(34),(h-Theme.S(24))/2,Theme.S(24),Theme.S(24));if(Hot("close"))Draw.Box(g,x,Theme.Hover,null,4);Icons.Paint(g,"x",x.X+Theme.S(5),x.Y+Theme.S(5),14,Theme.Text2);Hit(x,"close",Close,"Recolher painel (Esc)");Draw.LineH(g,0,h-1,Width,Theme.Border);}
  void Foot(Graphics g){
   int h=Theme.S(52),y=Height-h,gap=Theme.S(8);Draw.Fill(g,new Rectangle(0,y,Width,h),Theme.BgAlt);Draw.LineH(g,0,y,Width,Theme.Border);int w=(Width-2*X-2*gap)/3;bool busy=Auditing!=null&&Auditing();
   Push(g,new Rectangle(X,y+Theme.S(11),w,Theme.S(30)),"Investigar","crosshair",()=>host.OpenToken(report.View),Theme.Blue,Color.White);Push(g,new Rectangle(X+w+gap,y+Theme.S(11),w,Theme.S(30)),busy?"Consultando":"Auditar","refresh-cw",busy?null:Audit,Theme.Card,busy?Theme.Text3:Theme.Text);Push(g,new Rectangle(X+2*(w+gap),y+Theme.S(11),w,Theme.S(30)),"Simular…","wallet",Buy,Theme.Card,Theme.Text);
  }
  void Push(Graphics g,Rectangle r,string text,string icon,Action click,Color back,Color ink){bool hot=click!=null&&Hot(text);Draw.Box(g,r,hot?Theme.Mix(Color.White,back,.08):back,back==Theme.Card?Theme.Border:back);int tw=Draw.Width(text,Theme.Ui(12.5,true)),x=r.X+Math.Max(Theme.S(4),(r.Width-tw-Theme.S(19))/2);Icons.Paint(g,icon,x,r.Y+Theme.S(8),13,ink);Draw.Text(g,text,Theme.Ui(12.5,true),new Rectangle(x+Theme.S(19),r.Y,r.Right-x-Theme.S(20),r.Height-1),ink);Hit(r,text,click,text=="Simular…"?"Abre a ordem manual. Nada é comprado neste clique.":text=="Auditar"?"Consulta as fontes agora para este token":null);}
  int Header(Graphics g,int y){
   var v=report.View;var t=v.T;int side=Theme.S(46);TokenImages.Paint(g,host.Picture(t),t.Symbol,t.Address,new Rectangle(X,y,side,side));int x=X+side+Theme.S(10),room=X+W-x;
   int sw=Math.Min(Draw.Width(v.Symbol,Theme.Ui(16,true))+2,room-Theme.S(24));Draw.Text(g,v.Symbol,Theme.Ui(16,true),new Rectangle(x,y,sw,Theme.S(22)),Theme.Text);var star=new Rectangle(x+sw+Theme.S(4),y+Theme.S(2),Theme.S(18),Theme.S(18));Icons.Paint(g,"star",star.X+2,star.Y+2,14,v.Favorite?Theme.Gold:Theme.Text3,v.Favorite);Hit(star,"star",()=>host.ToggleFavorite(v),v.Favorite?"Remover dos favoritos":"Favoritar");
   int nx=star.Right+Theme.S(4);Draw.Text(g,v.Name,Theme.Ui(12.5),new Rectangle(nx,y,Math.Max(0,X+W-nx),Theme.S(22)),Theme.Text3);y+=Theme.S(24);
   string ca=Fmt.Short(t.Address);int cw=Draw.Width(ca,Theme.Ui(12))+Theme.S(18);var cb=new Rectangle(x,y,cw,Theme.S(18));Draw.Text(g,ca,Theme.Ui(12),cb,Hot("ca")?Theme.Text:Theme.Text2);Icons.Paint(g,"copy",cb.Right-Theme.S(12),y+Theme.S(3),11,Theme.Text3);Hit(cb,"ca",()=>host.CopyText(t.Address,"Contrato copiado"),"Copiar contrato "+t.Address);
   int lx=cb.Right+Theme.S(10);foreach(var l in new[]{new{I="chart-candlestick",U="https://dexscreener.com/bsc/"+(PublicApi.IsAddress(t.Pair)?t.Pair:t.Address),T="Abrir no DexScreener"},new{I="search",U="https://bscscan.com/token/"+t.Address,T="Abrir no BscScan"},new{I="globe",U=t.Site,T="Site declarado pelo projeto"},new{I="x",U=t.Twitter,T="Rede X declarada pelo projeto"},new{I="send",U=t.Telegram,T="Telegram declarado pelo projeto"}}){if(string.IsNullOrEmpty(l.U)||lx+Theme.S(18)>X+W)continue;string url=l.U;var b=new Rectangle(lx,y,Theme.S(18),Theme.S(18));if(l.I=="x")Draw.Text(g,"X",Theme.Ui(12,true),b,Hot(l.T)?Theme.Text:Theme.Text2,1);else Icons.Paint(g,l.I,lx+Theme.S(2),y+Theme.S(2),13,Hot(l.T)?Theme.Text:Theme.Text2);Hit(b,l.T,()=>host.OpenLink(url),l.T);lx+=Theme.S(22);}
   y+=Theme.S(28);int half=W/2;Pair(g,"Idade do pool",Fmt.Age(t.Age),X,y,half-Theme.S(8));Pair(g,"DEX",t.Dex??Fmt.None,X+half+Theme.S(8),y,half-Theme.S(8));y+=Theme.S(20);
   Pair(g,"Pool",Fmt.Short(t.Pair),X,y,half-Theme.S(8));if(!string.IsNullOrEmpty(t.Pair))Hit(new Rectangle(X,y,half,Theme.S(18)),"pair",()=>host.CopyText(t.Pair,"Pool copiado"),"Copiar pool "+t.Pair);string audit=t.SecuritySeen==DateTime.MinValue?"Pendente":t.RecentSecurity?Fmt.Ago(t.SecuritySeen):"Vencida";Pair(g,"Auditoria",audit,X+half+Theme.S(8),y,half-Theme.S(8),t.RecentSecurity?Theme.Text:Theme.Amber);return y+Theme.S(20);
  }
  void Pair(Graphics g,string k,string v,int x,int y,int w,Color? tint=null){Draw.Text(g,k,Theme.Ui(12),new Rectangle(x,y,w,Theme.S(18)),Theme.Text3);int kw=Draw.Width(k,Theme.Ui(12))+Theme.S(8);Draw.Text(g,v,Theme.Ui(12.5,true),new Rectangle(x+kw,y,Math.Max(0,w-kw),Theme.S(18)),tint??Theme.Text,2);}
  int Caption(Graphics g,string text,int y,string right=null){Draw.Text(g,text,Theme.Ui(12,true),new Rectangle(X,y,W,Theme.S(18)),Theme.Text2);if(right!=null)Draw.Text(g,right,Theme.Ui(11.5),new Rectangle(X+Theme.S(120),y,W-Theme.S(120),Theme.S(18)),Theme.Text3,2);return y+Theme.S(24);}
  int Decision(Graphics g,int y){
   var v=report.View;var tint=TokenView.Tint(v.State);var lines=report.Decision;var hidden=all?0:lines.Count(l=>l.Ok==true)>3&&lines.Count>7?lines.Count(l=>l.Ok==true)-3:0;var show=new List<CheckLine>();int kept=0;foreach(var l in lines.Where(l=>l.Ok==false).Concat(lines.Where(l=>!l.Ok.HasValue)).Concat(lines.Where(l=>l.Ok==true))){if(l.Ok==true&&hidden>0&&++kept>3)continue;show.Add(l);}
   int pad=Theme.S(12),inner=W-2*pad;string why=v.Reason.Length==0?"O agente ainda não avaliou este token.":v.Reason;int wh=Draw.WrapHeight(why,Theme.Ui(12.5),inner),row=Theme.S(20);var heights=show.Select(l=>Line(null,l,X+pad,0,inner)).ToArray();int foot=Theme.S(26),pos=report.Position==null?0:Theme.S(24);
   int h=pad+Theme.S(24)+wh+Theme.S(10)+pos+heights.Sum()+foot;var box=new Rectangle(X,y,W,h);Draw.Box(g,box,Theme.Mix(tint,Theme.Panel,.06),Theme.Mix(tint,Theme.Panel,.45));int cy=y+pad-Theme.S(2);
   Icons.Paint(g,TokenView.Icon(v.State),X+pad,cy+Theme.S(3),15,tint);Draw.Text(g,TokenView.Label(v.State),Theme.Ui(15,true),new Rectangle(X+pad+Theme.S(22),cy,inner-Theme.S(110),Theme.S(20)),tint);Draw.Text(g,report.Profile??"",Theme.Ui(11.5),new Rectangle(X+pad+inner-Theme.S(110),cy,Theme.S(110),Theme.S(20)),Theme.Text3,2);cy+=Theme.S(25);
   Draw.Wrap(g,why,Theme.Ui(12.5),new Rectangle(X+pad,cy,inner,wh+2),Theme.Text);cy+=wh+Theme.S(9);
   if(pos>0){string p=report.Wallet+"  "+Fmt.Money(report.Position.Cost)+"  "+(report.PositionPnl.HasValue?Fmt.Signed(report.PositionPnl):"sem valor confirmado");Icons.Paint(g,"wallet",X+pad,cy+Theme.S(3),13,Theme.Gold);Draw.Text(g,p,Theme.Ui(12,true),new Rectangle(X+pad+Theme.S(20),cy,inner,Theme.S(18)),Theme.Text);cy+=pos;}
   for(int i=0;i<show.Count;i++){Line(g,show[i],X+pad,cy,inner);cy+=heights[i];}
   string more=all?"Mostrar menos":hidden>0?"+"+hidden+" regras atendidas":"";if(more.Length>0){int mw=Draw.Width(more,Theme.Ui(12))+4;var mb=new Rectangle(X+pad,cy,mw,row);Draw.Text(g,more,Theme.Ui(12),mb,Hot("more")?Theme.Text:Theme.Text2);Hit(mb,"more",()=>{all=!all;Invalidate();});}
   string ev="Ver evidências técnicas";int ew=Draw.Width(ev,Theme.Ui(12))+4;var eb=new Rectangle(X+pad+inner-ew,cy,ew,row);Draw.Text(g,ev,Theme.Ui(12),eb,Hot("ev")?Theme.Text:Theme.BlueText,2);Hit(eb,"ev",Evidence);return y+h;
  }
  static int Line(Graphics g,CheckLine l,int x,int y,int w){
   var f=Theme.Ui(12.5);int label=Draw.Width(l.Label,f),indent=Theme.S(20),detail=l.Detail==null?0:Draw.Width(l.Detail,Theme.Ui(12));bool one=label+detail+Theme.S(10)<=w-indent;int dh=one||detail==0?0:Draw.WrapHeight(l.Detail,Theme.Ui(12),w-indent),h=Theme.S(20)+(dh>0?dh+Theme.S(1):0);if(g==null)return h;
   Icons.Paint(g,l.Ok==true?"check":l.Ok==false?"x":"circle-help",x,y+Theme.S(3),13,l.Ok==true?Theme.Green:l.Ok==false?Theme.Red:Theme.Amber);Draw.Text(g,l.Label,f,new Rectangle(x+indent,y,w-indent,Theme.S(19)),l.Ok==true?Theme.Text2:Theme.Text);
   if(detail>0){if(one)Draw.Text(g,l.Detail,Theme.Ui(12),new Rectangle(x+indent+label+Theme.S(8),y,w-indent-label-Theme.S(8),Theme.S(19)),l.Ok==false?Theme.Red:l.Ok==null?Theme.Amber:Theme.Text3,2);else Draw.Wrap(g,l.Detail,Theme.Ui(12),new Rectangle(x+indent,y+Theme.S(19),w-indent,dh+2),Theme.Text3);}return h;
  }
  int Metrics(Graphics g,int y){
   var t=report.View.T;bool old=DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2);y=Caption(g,"Mercado",y,"cotação "+Fmt.Ago(t.Seen));int cw=W/3,h=Theme.S(40);
   var cells=new[]{new{K="Preço",V=Fmt.Price(t.Price),C=Theme.Text,F=(string)null},new{K="Market cap",V=Fmt.Usd(t.MC),C=Theme.Text,F=Fmt.Full(t.MC)},new{K="Liquidez",V=Fmt.Usd(t.Liquidity),C=report.View.State==AgentState.Suspect?Theme.Red:Theme.Text,F=Fmt.Full(t.Liquidity)},new{K="Volume 5 min",V=Fmt.Usd(t.Volume),C=Theme.Text,F=Fmt.Full(t.Volume)},new{K="Variação 5 min",V=Fmt.Change(t.Change),C=!t.Change.HasValue?Theme.Text3:t.Change>0?Theme.Green:t.Change<0?Theme.Red:Theme.Text2,F=(string)null},new{K="Compras / vendas",V=Fmt.Count(t.Buys)+" / "+Fmt.Count(t.Sells),C=Theme.Text,F="Transações do par nos últimos 5 minutos"}};
   for(int i=0;i<cells.Length;i++){int x=X+i%3*cw,cy=y+i/3*h;Draw.Text(g,cells[i].K,Theme.Ui(11.5),new Rectangle(x,cy,cw-4,Theme.S(15)),Theme.Text3);Draw.Text(g,cells[i].V,Theme.Ui(14.5,true),new Rectangle(x,cy+Theme.S(15),cw-4,Theme.S(19)),old||cells[i].V==Fmt.None?Theme.Text3:cells[i].C);if(cells[i].F!=null){string f=cells[i].F;Hit(new Rectangle(x,cy,cw,h),"m"+i,null,f);}}return y+2*h;
  }
  int Scores(Graphics g,int y){
   var t=report.View.T;y=Caption(g,"Motor de inteligência",y,"calculado neste PC");
   y=Score(g,"Oportunidade",t.Opportunity,Fmt.Score(t.Opportunity),Theme.Green,y,TokenMetrics.Opportunity(t));y=Score(g,"Risco",t.Risk,Fmt.Score(t.Risk),TokenMetrics.RiskTint(t.Risk),y,TokenMetrics.Risk(t));y=Score(g,"Narrativa",t.NarrativeScore,Fmt.Score(t.NarrativeScore),Theme.Purple,y,TokenMetrics.Get("narrativa").Explain(t));
   return Score(g,"Confiança histórica",null,report.Confidence??Fmt.None,Theme.Text2,y,new Tip("Confiança histórica",report.ConfidenceNote??"Precisa de 20 operações comparáveis."));
  }
  // Seven different questions. They are never added into one score.
  int Information(Graphics g,int y){
   if(report.Indicators.Length==0)return y;y=Caption(g,"Qualidade da informação",y,"passe o mouse para ver a conta");int lw=Theme.S(136);
   foreach(var i in report.Indicators){var item=i;var tint=MainForm.MoodTint(i.Mood);int vw=Draw.Width(i.Text,Theme.Ui(12.5,true))+2;Draw.Text(g,i.Name,Theme.Ui(12.5),new Rectangle(X,y,lw,Theme.S(20)),Theme.Text2);Draw.Text(g,i.Text,Theme.Ui(12.5,true),new Rectangle(X+W-vw,y,vw,Theme.S(20)),i.Mood==Mood.Unknown?Theme.Text3:tint,2);int bw=W-lw-Math.Max(vw,Theme.S(66))-Theme.S(10);if(i.Percent.HasValue&&bw>Theme.S(20))Draw.Bar(g,new Rectangle(X+lw,y+Theme.S(8),bw,Theme.S(5)),i.Percent,tint);
    Hit(new Rectangle(X,y,W,Theme.S(22)),"i"+i.Name,null,()=>new Tip(item.Name+"  "+item.Text+(item.Percent.HasValue?" ("+Fmt.Pct(item.Percent,0)+")":""),item.Formula).Row("Agora",item.Detail,item.Mood==Mood.Bad?Theme.Red:item.Mood==Mood.Warn?Theme.Amber:(Color?)null));y+=Theme.S(23);}return y;
  }
  int Score(Graphics g,string label,double? value,string text,Color tint,int y,Tip tip){int lw=Theme.S(136),vw=Theme.S(value.HasValue||text.Length<4?38:92);Draw.Text(g,label,Theme.Ui(12.5),new Rectangle(X,y,lw,Theme.S(20)),Theme.Text2);Draw.Text(g,text,Theme.Ui(13,true),new Rectangle(X+W-vw,y,vw,Theme.S(20)),text.StartsWith(Fmt.None,StringComparison.Ordinal)?Theme.Text3:Theme.Text,2);int bw=W-lw-vw-Theme.S(10);if(bw>Theme.S(20))Draw.Bar(g,new Rectangle(X+lw,y+Theme.S(8),bw,Theme.S(5)),value,tint);Hit(new Rectangle(X,y,W,Theme.S(22)),"s"+label,null,()=>tip);return y+Theme.S(23);}
  int Security(Graphics g,int y){
   y=Caption(g,"Segurança do contrato",y,"ausência de alerta não é garantia");foreach(var l in report.Security)y+=Line(g,l,X,y,W);return y;
  }
  protected override void OnMouseMove(MouseEventArgs e){if(!scroll.Move(e.Location))base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){Focus();if(e.Button==MouseButtons.Left&&scroll.Down(e.Location)){DownId=null;return;}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(!scroll.Up())base.OnMouseUp(e);}
  protected override void OnMouseWheel(MouseEventArgs e){TipWindow.Dismiss();scroll.Wheel(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
 }
}
