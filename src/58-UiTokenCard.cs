using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace BNBIntelligence {
 // Commands of a token that the lists, the table and the side panel share.
 public interface ITokenHost {
  void Pick(TokenView v);void OpenToken(TokenView v);void TokenMenu(TokenView v);void ToggleFavorite(TokenView v);void CopyText(string text,string what);void OpenLink(string url);Bitmap Picture(Token t);
 }

 // Draws one token. With g = null nothing is painted and only the areas that answer to the mouse are collected.
 public static class TokenCard {
  public static int Height(string density){return Theme.S(density=="Compacto"?76:density=="Expandido"?134:98);}
  public static void Render(Graphics g,TokenView v,Rectangle r,string density,IList<string> metrics,bool selected,bool hot,string hotId,List<HitArea> hits,ITokenHost host){
   var t=v.T;bool compact=density=="Compacto",wide=r.Width>=Theme.S(400);string id=v.Key+"|";
   var back=selected?Theme.Mix(Theme.Blue,Theme.Panel,.13):hot?Theme.Hover:Theme.Panel;
   if(g!=null){Draw.Fill(g,r,back);if(selected)Draw.Fill(g,new Rectangle(r.X,r.Y,Theme.S(2),r.Height),Theme.Blue);Draw.LineH(g,r.X,r.Bottom-1,r.Width,Theme.Border);}
   int pad=Theme.S(10),side=Theme.S(compact?44:54),x=r.X+pad,y=r.Y+Theme.S(compact?9:10);
   // Left: picture and contract.
   var pic=new Rectangle(x,y,side,side);TokenImages.Paint(g,g==null?null:host.Picture(t),t.Symbol,t.Address,pic);
   if(t.Migrated==true&&g!=null){var dot=new Rectangle(pic.Right-Theme.S(11),pic.Bottom-Theme.S(11),Theme.S(14),Theme.S(14));Draw.Box(g,dot,back,null,7);Icons.Paint(g,"check",dot.X+Theme.S(2),dot.Y+Theme.S(2),10,Theme.Gold);}
   if(t.Migrated==false&&t.CurveProgress.HasValue)Draw.Bar(g,new Rectangle(pic.X,pic.Bottom+Theme.S(3),side,Theme.S(3)),t.CurveProgress,Theme.Purple);
   Add(hits,pic,id+"pic",null,()=>new Tip(v.Symbol+"  "+v.Name,t.Migrated==true?"Migração do Four.meme confirmada no contrato.":t.Migrated==false?"Na curva do Four.meme"+(t.CurveProgress.HasValue?", "+Fmt.Pct(t.CurveProgress)+" da arrecadação (lido no contrato).":"."):"Migração não verificada.").Row("Pool",Fmt.Short(t.Pair)).Row("DEX",t.Dex??Fmt.None).Row("Tipo",PoolIdentity.Kind(t)).Row("Cotação",Fmt.Ago(t.Seen)));
   if(!compact){
    var ca=new Rectangle(r.X+Theme.S(4),pic.Bottom+Theme.S(6),side+Theme.S(14),Theme.S(15));Draw.Text(g,t.Address.Substring(0,4)+"…"+t.Address.Substring(t.Address.Length-4),Theme.Ui(10.5),ca,hotId==id+"ca"?Theme.Text:Theme.Text3,1);
    Add(hits,ca,id+"ca",()=>host.CopyText(t.Address,"Contrato copiado"),()=>new Tip("Copiar contrato "+t.Address));
   }
   // Right: market numbers. The width is fixed so that a new price does not move the card.
   int right=Theme.S(wide?118:96),rx=r.Right-pad-right,row=Theme.S(compact?17:18),ry=r.Y+Theme.S(compact?8:9);
   bool stale=DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2)||v.Gone,flash=DateTime.UtcNow<v.FlashUntil;
   var mc=flash?(v.FlashUp?Theme.Green:Theme.Red):stale?Theme.Text3:Theme.Text;
   Pair(g,"MC",Fmt.Usd(t.MC),rx,ry,right,row,Theme.Ui(15,true),mc);Add(hits,new Rectangle(rx,ry,right,row),id+"mc",null,()=>Money("Market cap",t.MC,"Preço vezes oferta informada pela fonte.",t).Row("Preço",Fmt.Price(t.Price)));
   Pair(g,"V 5m",Fmt.Usd(t.Volume),rx,ry+row,right,row,Theme.Ui(12.5,true),stale?Theme.Text3:Theme.Text2);Add(hits,new Rectangle(rx,ry+row,right,row),id+"vol",null,()=>Money("Volume de 5 minutos",t.Volume,"Valor negociado no par nos últimos 5 minutos.",t));
   Pair(g,"LIQ",Fmt.Usd(t.Liquidity),rx,ry+2*row,right,row,Theme.Ui(12.5,true),stale?Theme.Text3:v.State==AgentState.Suspect?Theme.Red:Theme.Text2);Add(hits,new Rectangle(rx,ry+2*row,right,row),id+"liq",null,()=>Money("Liquidez",t.Liquidity,"Valor total no pool, segundo a fonte.",t).Row("Estado",PoolIdentity.Kind(t)));
   int left=pic.Right+Theme.S(10),room=rx-left-Theme.S(8);
   // Line 1: ticker, name, star and declared links.
   int line=r.Y+Theme.S(compact?7:8),h=Theme.S(18),cx=left;int icons=Theme.S(18);var symbol=Theme.Ui(14.5,true);
   int sw=Math.Min(Draw.Width(v.Symbol,symbol)+2,Math.Max(Theme.S(30),room-icons));Draw.Text(g,v.Symbol,symbol,new Rectangle(cx,line,sw,h),Theme.Text);cx+=sw+Theme.S(5);
   int nw=Math.Min(Draw.Width(v.Name,Theme.Ui(12.5))+2,left+room-icons-cx);if(nw>Theme.S(34)&&v.Name!=v.Symbol){Draw.Text(g,v.Name,Theme.Ui(12.5),new Rectangle(cx,line+1,nw,h),Theme.Text3);cx+=nw+Theme.S(4);}
   var star=new Rectangle(cx,line,Theme.S(18),h);if(v.Favorite||hot)Icons.Paint(g,"star",cx+Theme.S(2),line+Theme.S(2),13,v.Favorite?Theme.Gold:hotId==id+"star"?Theme.Text:Theme.Text3,v.Favorite);Add(hits,star,id+"star",()=>host.ToggleFavorite(v),()=>new Tip(v.Favorite?"Remover dos favoritos":"Favoritar"));
   // Line 2: age, change and activity.
   line+=h+Theme.S(compact?2:4);cx=left;h=Theme.S(17);
   string age=Fmt.Age(t.Age);var ink=!t.Age.HasValue?Theme.Text3:t.Age<=60?Theme.Green:t.Age<=1440?Theme.Text:Theme.Text2;cx=Word(g,age,Theme.Ui(12.5,true),cx,line,h,ink)+Theme.S(8);Add(hits,new Rectangle(left,line,cx-left,h),id+"age",null,()=>new Tip("Idade do pool  "+age,"Tempo desde a criação do par informada pela fonte.").Row("Fonte",t.Source??Fmt.None).Row("Consulta",Fmt.Ago(t.Seen)));
   int from=cx;cx=Word(g,Fmt.Change(t.Change),Theme.Ui(12.5,true),cx,line,h,!t.Change.HasValue||stale?Theme.Text3:t.Change>0?Theme.Green:t.Change<0?Theme.Red:Theme.Text2)+Theme.S(9);Add(hits,new Rectangle(from,line,cx-from,h),id+"chg",null,()=>new Tip("Variação em 5 minutos  "+Fmt.Change(t.Change),"Mudança do preço no par.").Row("Fonte",t.Source??Fmt.None).Row("Consulta",Fmt.Ago(t.Seen)));
   foreach(var key in TokenMetrics.Activity)if(metrics.Contains(key)){
    var m=TokenMetrics.Get(key);var read=m.Read(t);if(read.Nature==Nature.Missing)continue;int w=Theme.S(16)+Draw.Width(read.Text,Theme.Ui(12))+Theme.S(9);if(cx+w>left+room)continue;
    Icons.Paint(g,m.Icon,cx,line+Theme.S(3),12,Theme.Text3);Draw.Text(g,read.Text,Theme.Ui(12),new Rectangle(cx+Theme.S(16),line,w,h),read.Tint);var token=t;Add(hits,new Rectangle(cx,line,w,h),id+key,null,()=>m.Explain(token));cx+=w;}
   foreach(var link in new[]{new[]{"globe",t.Site,"Site declarado pelo projeto"},new[]{"x",t.Twitter,"Perfil no X declarado pelo projeto"},new[]{"send",t.Telegram,"Telegram declarado pelo projeto"}})if(link[1]!=null&&cx+Theme.S(16)<=left+room){
    string url=link[1],what=link[2];string hid=id+link[0];Icons.Paint(g,link[0],cx,line+Theme.S(3),12,hotId==hid?Theme.Text:Theme.BlueText);Add(hits,new Rectangle(cx,line,Theme.S(16),h),hid,()=>host.OpenLink(url),()=>new Tip(what,"Link não verificado. Abre no navegador.").Row("Endereço",url));cx+=Theme.S(17);}
   // Line 3: security badges, as many as fit. The scores keep their place on the right.
   line+=h+Theme.S(compact?3:5);h=Theme.S(compact?17:20);int foot=compact?line:density=="Expandido"?line+h+Theme.S(5):r.Bottom-Theme.S(23),scoreH=Theme.S(17);
   int scores=r.Right-pad-(compact?right+Theme.S(6):0);scores=Score(g,hits,id+"risk","R",Fmt.Score(t.Risk),TokenMetrics.RiskTint(t.Risk),scores,foot,scoreH,()=>TokenMetrics.Risk(t),back);scores=Score(g,hits,id+"opp","O",Fmt.Score(t.Opportunity),TokenMetrics.ScoreTint(t.Opportunity),scores-Theme.S(4),foot,scoreH,()=>TokenMetrics.Opportunity(t),back);
   cx=left;int end=(compact?scores:rx)-Theme.S(6);
   // What is unknown goes to one chip, which lists it. The badges with a value keep the space.
   var absent=metrics.Where(k=>TokenMetrics.Get(k).Read(t).Nature==Nature.Missing).ToArray();int room2=absent.Length==0?end:end-MissingWidth(absent.Length)-Theme.S(4);
   foreach(var key in metrics){if(TokenMetrics.Activity.Contains(key)||absent.Contains(key))continue;int next=Badge(g,hits,id+key,TokenMetrics.Get(key),t,cx,line,h,room2,back);if(next<0)continue;cx=next;}
   if(absent.Length>0)Missing(g,hits,id+"nd",absent,t,cx,line,h,end);
   if(density!="Expandido"){if(!compact)Reason(g,v,left,r.Bottom-Theme.S(19),scores-Theme.S(6)-left,hits,id);return;}
   // Expanded: decision, its reason and the real closes of the last candles.
   line+=h+Theme.S(8);Reason(g,v,left,line,scores-Theme.S(6)-left,hits,id);
   Spark(g,t,new Rectangle(r.Right-pad-Theme.S(120),line+Theme.S(17),Theme.S(120),r.Bottom-line-Theme.S(22)));
   Draw.Text(g,"Pool "+(t.Dex??Fmt.None)+"  "+Fmt.Short(t.Pair)+"  ·  cotação "+Fmt.Ago(t.Seen),Theme.Ui(11),new Rectangle(left,line+Theme.S(19),r.Right-pad-left-Theme.S(130),Theme.S(16)),Theme.Text3);
  }
  static void Reason(Graphics g,TokenView v,int x,int y,int width,List<HitArea> hits,string id){
   var tint=v.Gone?Theme.Text3:TokenView.Tint(v.State);string label=v.Gone?"Fora do radar":TokenView.Label(v.State);Icons.Paint(g,v.Gone?"clock":TokenView.Icon(v.State),x,y,11,tint);int w=Math.Min(Math.Max(0,width-Theme.S(15)),Draw.Width(label,Theme.Ui(11,true))+2);
   Draw.Text(g,label,Theme.Ui(11,true),new Rectangle(x+Theme.S(15),y-Theme.S(2),w,Theme.S(15)),tint);
   Draw.Text(g,v.Reason,Theme.Ui(11),new Rectangle(x+Theme.S(22)+w,y-Theme.S(2),Math.Max(0,width-w-Theme.S(24)),Theme.S(15)),Theme.Text3);
   Add(hits,new Rectangle(x,y-Theme.S(2),width,Theme.S(15)),id+"why",null,()=>new Tip("Agente: "+label,v.Reason.Length==0?"Sem motivo registrado neste ciclo.":v.Reason));
  }
  static Tip Money(string name,double? value,string text,Token t){return new Tip(name+"  "+Fmt.Full(value),text).Row("Fonte",t.Source??Fmt.None).Row("Consulta",Fmt.Ago(t.Seen)).Row("Confiança",Reading.Label(!value.HasValue?Nature.Missing:DateTime.UtcNow-t.Seen<TimeSpan.FromMinutes(2)?Nature.Reported:Nature.Stale));}
  static void Add(List<HitArea> hits,Rectangle box,string id,Action click,Func<Tip> tip){if(hits!=null)hits.Add(new HitArea{Box=box,Id=id,Click=click,Tip=tip});}
  static int Word(Graphics g,string text,Font f,int x,int y,int h,Color c){int w=Draw.Width(text,f);Draw.Text(g,text,f,new Rectangle(x,y,w+2,h),c);return x+w;}
  static void Pair(Graphics g,string label,string value,int x,int y,int width,int h,Font f,Color c){
   if(g==null)return;int w=Math.Min(width,Draw.Width(value,f)+2);Draw.Text(g,value,f,new Rectangle(x+width-w,y,w,h),c,2);int lw=Draw.Width(label,Theme.Ui(10.5));if(width-w-lw>Theme.S(4))Draw.Text(g,label,Theme.Ui(10.5),new Rectangle(x+width-w-lw-Theme.S(5),y+Theme.S(1),lw+2,h),Theme.Text3);
  }
  static int Score(Graphics g,List<HitArea> hits,string id,string label,string value,Color tint,int right,int y,int h,Func<Tip> tip,Color back){
   int w=Theme.S(42);var box=new Rectangle(right-w,y,w,h);Draw.Box(g,box,Theme.Mix(tint,back,.12),null,4);Draw.Text(g,label,Theme.Ui(10.5),new Rectangle(box.X+Theme.S(6),y,Theme.S(10),h-1),Theme.Text3);Draw.Text(g,value,Theme.Ui(12,true),new Rectangle(box.X,y,w-Theme.S(5),h-1),tint,2);Add(hits,box,id,null,tip);return box.X;
  }
  // Solid border: value from a source. Dashed: indication or estimate. Faded with a clock: old. ND: no data.
  static string MissingText(int n){return n+" sem dado";}
  static int MissingWidth(int n){return Draw.Width(MissingText(n),Theme.Ui(11))+Theme.S(26);}
  public static int Missing(Graphics g,List<HitArea> hits,string id,string[] keys,Token t,int x,int y,int h,int end){
   int w=MissingWidth(keys.Length);if(x+w>end)return -1;if(g!=null){Icons.Paint(g,"circle-help",x+Theme.S(3),y+(h-Theme.S(11))/2,11,Theme.Text3);Draw.Text(g,MissingText(keys.Length),Theme.Ui(11),new Rectangle(x+Theme.S(18),y,w,h-1),Theme.Text3);}
   Add(hits,new Rectangle(x,y,w,h),id,null,()=>{var tip=new Tip("Ainda não recebido: "+keys.Length+(keys.Length==1?" dado":" dados"),t.SecuritySeen==DateTime.MinValue?"A auditoria deste token ainda não foi consultada. Dado ausente não é zero nem sinal de segurança.":"A fonte respondeu sem estes dados. Dado ausente não é zero nem sinal de segurança.");foreach(var k in keys)tip.Row(TokenMetrics.Get(k).Label,"Não recebido",Theme.Text3);return tip;});return x+w+Theme.S(4);
  }
  public static int Badge(Graphics g,List<HitArea> hits,string id,TokenMetric m,Token t,int x,int y,int h,int end,Color back){
   var r=m.Read(t);var font=Theme.Ui(11.5,r.Nature!=Nature.Missing);int w=Theme.S(20)+Draw.Width(r.Text,font)+Theme.S(6);if(r.Nature==Nature.Stale)w+=Theme.S(12);if(x+w>end)return -1;
   bool soft=r.Nature==Nature.Indication||r.Nature==Nature.Estimate;string icon=m.Key=="contrato"?(r.Tint==Theme.Red?"shield-alert":r.Nature==Nature.Missing||r.Tint==Theme.Amber?"shield-question":"shield-check"):m.Icon;
   if(g!=null){Draw.Box(g,new Rectangle(x,y,w,h),r.Tint==Theme.Red?Theme.Mix(Theme.Red,back,.12):Color.Transparent,r.Tint==Theme.Red?Theme.Mix(Theme.Red,back,.4):Theme.Border,4,soft);
    Icons.Paint(g,icon,x+Theme.S(5),y+(h-Theme.S(11))/2,11,r.Tint);Draw.Text(g,r.Text,font,new Rectangle(x+Theme.S(20),y,w,h-1),r.Tint);if(r.Nature==Nature.Stale)Icons.Paint(g,"clock",x+w-Theme.S(14),y+(h-Theme.S(9))/2,9,Theme.Text3);}
   Add(hits,new Rectangle(x,y,w,h),id,null,()=>m.Explain(t));return x+w+Theme.S(4);
  }
  // Real one minute closes. Without fresh candles nothing is drawn.
  public static bool Spark(Graphics g,Token t,Rectangle box){
   if(!t.FreshChart||t.Bars==null||t.Bars.Length<8||box.Width<20||box.Height<8)return false;if(g==null)return true;
   double lo=t.Bars.Min(b=>b.Close),hi=t.Bars.Max(b=>b.Close);long a=t.Bars[0].Time,z=t.Bars[t.Bars.Length-1].Time;if(z<=a)return false;
   var points=t.Bars.Select(b=>new PointF(box.X+(float)((b.Time-a)*(double)(box.Width-2)/(z-a)),hi<=lo?box.Y+box.Height/2f:box.Bottom-2-(float)((b.Close-lo)/(hi-lo)*(box.Height-4)))).ToArray();
   var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawLines(Theme.Pen(t.Bars.Last().Close>=t.Bars[0].Close?Theme.Green:Theme.Red,14),points);g.SmoothingMode=old;return true;
  }
 }
}
