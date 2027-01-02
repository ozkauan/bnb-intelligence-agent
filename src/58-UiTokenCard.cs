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
  public static int Height(string density){return Theme.S(density=="Compacto"?70:density=="Expandido"?152:116);}
  // Four lines: who the token is, what it does, what is known about its contract and what the agent decided. The numbers of the market end on the right.
  public static void Render(Graphics g,TokenView v,Rectangle r,string density,IList<string> metrics,bool selected,bool hot,string hotId,List<HitArea> hits,ITokenHost host){
   var t=v.T;bool compact=density=="Compacto";string id=v.Key+"|";var back=selected?Theme.Selected:hot?Theme.Hover:Theme.Panel;var small=Theme.Ui(12);
   if(g!=null){Draw.Fill(g,r,back);Draw.LineH(g,r.X,r.Bottom-1,r.Width,Theme.Border);if(selected)Draw.Fill(g,new Rectangle(r.X,r.Y,Theme.S(3),r.Height-1),Theme.Gold);}
   int side=Theme.S(compact?36:44);var pic=new Rectangle(r.X+Theme.S(17),compact?r.Y+(r.Height-side)/2-1:r.Y+Theme.S(17),side,side);
   if(g!=null){TokenImages.Paint(g,host.Picture(t),t.Symbol,t.Address,pic);TokenImages.Mark(g,pic,t.Migrated==true,t.Migrated==false?t.CurveProgress:null,back,v.Market==null?Chains.Bsc:v.Market.Chain);}
   Add(hits,pic,id+"pic",null,()=>new Tip(v.Symbol+"  "+v.Name,t.Migrated==true?"Migração do Four.meme confirmada no contrato.":t.Migrated==false?"Na curva do Four.meme"+(t.CurveProgress.HasValue?", "+Fmt.Pct(t.CurveProgress)+" da arrecadação (lido no contrato).":"."):"Migração não verificada.").Row("Pool",Fmt.Short(t.Pair)).Row("DEX",t.Dex??Fmt.None).Row("Tipo",PoolIdentity.Kind(t)).Row("Cotação",Fmt.Ago(t.Seen)));
   int left=pic.Right+Theme.S(13),end=r.Right-Theme.S(16),h=Theme.S(18),line=r.Y+Theme.S(compact?4:14);
   bool stale=DateTime.UtcNow-t.Seen>=TimeSpan.FromMinutes(2)||v.Gone,flash=DateTime.UtcNow<v.FlashUntil;
   // Line 1: ticker and name, then the market cap. The commands of the token appear beside it, under the mouse.
   var big=Theme.Ui(15,true);int stop=Value(g,"MC",Fmt.Usd(t.MC),big,flash?(v.FlashUp?Theme.Green:Theme.Red):stale?Theme.Text3:Theme.Text,end,line,Theme.S(20));Add(hits,new Rectangle(stop,line,end-stop,Theme.S(20)),id+"mc",null,()=>Money("Market cap",t.MC,"Preço vezes oferta informada pela fonte.",t).Row("Preço",Fmt.Price(t.Price)));
   // In a narrow list the ticker comes first: only the menu, which has every command, stays beside it.
   bool roomy=stop-Theme.S(12+3*24)-left>=Math.Min(Draw.Width(v.Symbol,big),Theme.S(90));
   if(hot&&!roomy)stop=Tool(g,hits,hotId,id+"menu","more-vertical",stop-Theme.S(4),line,()=>host.TokenMenu(v),"Mais ações");
   if(hot&&roomy){stop=Tool(g,hits,hotId,id+"open","chart-candlestick",stop-Theme.S(4),line,()=>host.OpenToken(v),"Investigar");stop=Tool(g,hits,hotId,id+"menu","more-vertical",stop,line,()=>host.TokenMenu(v),"Mais ações");stop=Tool(g,hits,hotId,id+"star","star",stop,line,()=>host.ToggleFavorite(v),v.Favorite?"Remover dos favoritos":"Favoritar",v.Favorite);}
   int cx=left,room=stop-Theme.S(8);bool mark=v.Favorite&&!hot;if(mark)room-=Theme.S(18);
   int sw=Math.Min(Draw.Width(v.Symbol,big)+2,Math.Max(Theme.S(24),room-cx));Draw.Text(g,v.Symbol,big,new Rectangle(cx,line,sw,Theme.S(20)),v.Gone?Theme.Text2:Theme.Text);cx+=sw+Theme.S(6);if(mark){Icons.Paint(g,"star",cx,line+Theme.S(4),12,Theme.Focus,true);cx+=Theme.S(18);room+=Theme.S(18);}
   int nw=Math.Min(Draw.Width(v.Name,Theme.Ui(12.5))+2,room-cx);if(nw>Theme.S(34)&&v.Name!=v.Symbol)Draw.Text(g,v.Name,Theme.Ui(12.5),new Rectangle(cx,line+1,nw,Theme.S(20)),Theme.Text3);
   // Line 2: age, contract and activity, then the change of the price. The compact card has the volume and the liquidity here.
   line=r.Y+Theme.S(compact?25:38);stop=compact?Trade(g,hits,id,v,stale,end,line,h):Change(g,hits,id,t,stale,end,line,h);room=stop-Theme.S(10);cx=left;
   string age=Fmt.Age(t.Age);int from=cx;cx=Word(g,age,small,cx,line,h,t.Age.HasValue?Theme.Text2:Theme.Text3);Add(hits,new Rectangle(from,line,cx-from,h),id+"age",null,()=>new Tip("Idade do pool  "+age,"Tempo desde a criação do par informada pela fonte.").Row("Fonte",t.Source??Fmt.None).Row("Consulta",Fmt.Ago(t.Seen)));cx+=Theme.S(11);
   if(compact)cx=Word(g,Fmt.Change(t.Change),small,cx,line,h,ChangeTint(t,stale))+Theme.S(11);
   else{string ca=Fmt.Short(t.Address);int cw=Draw.Width(ca,small)+Theme.S(17);if(cx+cw<=room){var box=new Rectangle(cx,line,cw,h);bool on=hotId==id+"ca";Draw.Text(g,ca,small,box,on?Theme.Text:Theme.Text3);Icons.Paint(g,"copy",box.Right-Theme.S(13),line+Theme.S(3),12,on?Theme.Text:Theme.Text3);Add(hits,box,id+"ca",()=>host.CopyText(t.Address,"Contrato copiado"),()=>new Tip("Copiar contrato "+t.Address));cx+=cw+Theme.S(10);}}
   if(stale){string old=Fmt.Ago(t.Seen);int ow=Draw.Width(old,small)+Theme.S(17);if(cx+ow<=room){Icons.Paint(g,"clock",cx,line+Theme.S(3),13,Theme.Amber);Draw.Text(g,old,small,new Rectangle(cx+Theme.S(17),line,ow,h),Theme.Amber);Add(hits,new Rectangle(cx,line,ow,h),id+"old",null,()=>new Tip("Cotação antiga",v.Gone?"O token saiu do radar. Estes são os últimos valores recebidos.":"Mais de 2 minutos sem uma nova cotação. O agente não compra com preço antigo.").Row("Consulta",Fmt.Ago(t.Seen)));cx+=ow+Theme.S(11);}}
   foreach(var key in TokenMetrics.Activity)if(metrics.Contains(key)){var m=TokenMetrics.Get(key);if(m.Read(t).Nature==Nature.Missing)continue;int next=Badge(g,hits,id+key,m,t,cx,line,h,room+Theme.S(11),back);if(next>0)cx=next;}
   foreach(var link in new[]{new[]{"globe",t.Site,"Site declarado pelo projeto"},new[]{"x",t.Twitter,"Perfil no X declarado pelo projeto"},new[]{"send",t.Telegram,"Telegram declarado pelo projeto"}})if(link[1]!=null&&cx+Theme.S(15)<=room){
    string url=link[1],what=link[2];string hid=id+link[0];Icons.Paint(g,link[0],cx,line+Theme.S(3),12,hotId==hid?Theme.Text:Theme.Text3);Add(hits,new Rectangle(cx,line,Theme.S(16),h),hid,()=>host.OpenLink(url),()=>new Tip(what,"Link não verificado. Abre no navegador.").Row("Endereço",url));cx+=Theme.S(19);}
   // Line 3: contract and distribution, as many as fit. What is unknown goes to one mark, which lists it.
   if(!compact){line=r.Y+Theme.S(61);Metrics(g,hits,id,t,metrics,left,line,h,Trade(g,hits,id,v,stale,end,line,h)-Theme.S(10),back);}
   // Line 4: the decision and its reason, then the two scores.
   // The state is never cut to make room for a score. A score that does not fit is in the tip of the state and in the panel.
   line=r.Y+Theme.S(compact?46:84);int need=left+ReasonWidth(v)+Theme.S(6);stop=end;bool risk=end-ScoreWidth(Fmt.Score(t.Risk))>=need;if(risk)stop=Score(g,hits,id+"risk","shield-alert",Fmt.Score(t.Risk),TokenMetrics.RiskTint(t.Risk),end,line,h,()=>TokenMetrics.Risk(t));
   if(risk&&stop-Theme.S(11)-ScoreWidth(Fmt.Score(t.Opportunity))>=need)stop=Score(g,hits,id+"opp","target",Fmt.Score(t.Opportunity),TokenMetrics.ScoreTint(t.Opportunity),stop-Theme.S(11),line,h,()=>TokenMetrics.Opportunity(t));if(risk)stop-=Theme.S(10);
   cx=Reason(g,v,left,line,stop-left,hits,id,!compact);if(compact)Metrics(g,hits,id,t,metrics,cx+Theme.S(12),line,h,stop,back);
   if(density!="Expandido")return;
   // Expanded: the pool, the age of the quote and the real closes of the last candles.
   line=r.Y+Theme.S(112);Spark(g,t,new Rectangle(end-Theme.S(130),line-Theme.S(4),Theme.S(130),Theme.S(32)));Draw.Text(g,"Pool "+(t.Dex??Fmt.None)+"  "+Fmt.Short(t.Pair),small,new Rectangle(left,line,end-left-Theme.S(140),h),Theme.Text3);Draw.Text(g,"Cotação "+Fmt.Ago(t.Seen),small,new Rectangle(left,line+Theme.S(16),end-left-Theme.S(140),h),Theme.Text3);
  }
  static void Metrics(Graphics g,List<HitArea> hits,string id,Token t,IList<string> metrics,int x,int line,int h,int end,Color back){
   var absent=metrics.Where(k=>TokenMetrics.Get(k).Read(t).Nature==Nature.Missing).ToArray();int asked=metrics.Count(k=>!TokenMetrics.Activity.Contains(k)),lost=absent.Count(k=>!TokenMetrics.Activity.Contains(k));bool all=asked>0&&lost==asked;
   int gap=Theme.S(11);bool brief=end-x<Theme.S(230);int room=absent.Length==0?end:end-MissingWidth(absent.Length,false,brief)-gap;foreach(var key in metrics){if(TokenMetrics.Activity.Contains(key)||absent.Contains(key))continue;int next=Badge(g,hits,id+key,TokenMetrics.Get(key),t,x,line,h,room+gap,back);if(next>0)x=next;}
   if(absent.Length>0)Missing(g,hits,id+"nd",absent,t,x,line,h,end,all&&x+MissingWidth(absent.Length,true,false)<=end,brief);
  }
  static Color ChangeTint(Token t,bool stale){return !t.Change.HasValue||stale?Theme.Text3:t.Change>0?Theme.Green:t.Change<0?Theme.Red:Theme.Text2;}
  static int Change(Graphics g,List<HitArea> hits,string id,Token t,bool stale,int end,int y,int h){
   var f=Theme.Ui(12);int w=Draw.Width("5m",f),x=end-w;Draw.Text(g,"5m",f,new Rectangle(x,y,w+2,h),Theme.Text3);string text=Fmt.Change(t.Change);int tw=Draw.Width(text,f);x-=tw+Theme.S(4);Draw.Text(g,text,f,new Rectangle(x,y,tw+2,h),ChangeTint(t,stale));
   Add(hits,new Rectangle(x,y,end-x,h),id+"chg",null,()=>new Tip("Variação em 5 minutos  "+Fmt.Change(t.Change),"Mudança do preço no par.").Row("Fonte",t.Source??Fmt.None).Row("Consulta",Fmt.Ago(t.Seen)));return x;
  }
  static int Trade(Graphics g,List<HitArea> hits,string id,TokenView v,bool stale,int end,int y,int h){
   var t=v.T;var f=Theme.Ui(12,true);int x=Value(g,"Liq",Fmt.Usd(t.Liquidity),f,v.State==AgentState.Suspect?Theme.Red:stale?Theme.Text3:Theme.Text,end,y,h);Add(hits,new Rectangle(x,y,end-x,h),id+"liq",null,()=>Money("Liquidez",t.Liquidity,"Valor total no pool, segundo a fonte.",t).Row("Estado",PoolIdentity.Kind(t)));
   int right=x-Theme.S(7);x=Value(g,"Vol",Fmt.Usd(t.Volume),f,stale?Theme.Text3:Theme.Text,right,y,h);Add(hits,new Rectangle(x,y,right-x,h),id+"vol",null,()=>Money("Volume de 5 minutos",t.Volume,"Valor negociado no par nos últimos 5 minutos.",t));return x;
  }
  // Label in gray and value, both ending at the given edge. Returns where the label starts.
  static int Value(Graphics g,string label,string value,Font f,Color c,int right,int y,int h){int w=Draw.Width(value,f),lw=Draw.Width(label,Theme.Ui(12)),x=right-w;Draw.Text(g,value,f,new Rectangle(x-1,y,w+2,h),c);x-=lw+Theme.S(4);Draw.Text(g,label,Theme.Ui(12),new Rectangle(x,y,lw+2,h),Theme.Text3);return x;}
  static int Tool(Graphics g,List<HitArea> hits,string hotId,string id,string icon,int right,int y,Action click,string tip,bool on=false){int s=Theme.S(24);var box=new Rectangle(right-s,y-Theme.S(2),s,s);if(hotId==id)Draw.Box(g,box,Theme.Pressed,null,6);Icons.Paint(g,icon,box.X+Theme.S(4),box.Y+Theme.S(4),16,on?Theme.Focus:hotId==id?Theme.Text:Theme.Text2,on);Add(hits,box,id,click,()=>new Tip(tip));return box.X;}
  static int ReasonWidth(TokenView v){return Theme.S(19)+Draw.Width(v.Gone?"Fora do radar":TokenView.Label(v.State),Theme.Ui(12.5,true))+2;}
  static int ScoreWidth(string value){return Draw.Width(value,Theme.Ui(12.5,true))+Theme.S(18);}
  static int Reason(Graphics g,TokenView v,int x,int y,int width,List<HitArea> hits,string id,bool full){
   var tint=v.Gone?Theme.Text3:TokenView.Tint(v.State);string label=v.Gone?"Fora do radar":TokenView.Label(v.State);var bold=Theme.Ui(12.5,true);int h=Theme.S(18),lead=Theme.S(19),w=Math.Min(Math.Max(0,width-lead),Draw.Width(label,bold)+2);
   Icons.Paint(g,v.Gone?"clock":TokenView.Icon(v.State),x,y+Theme.S(2),14,tint);Draw.Text(g,label,bold,new Rectangle(x+lead,y,w,h),tint);int end=x+lead+w;
   if(full){int rx=end+Theme.S(8);if(x+width-rx>Theme.S(24))Draw.Text(g,v.Reason,Theme.Ui(12.5),new Rectangle(rx,y,x+width-rx,h),Theme.Text3);end=x+width;}
   Add(hits,new Rectangle(x,y,end-x,h),id+"why",null,()=>new Tip("Agente: "+label,v.Reason.Length==0?"Sem motivo registrado neste ciclo.":v.Reason).Row("Oportunidade",Fmt.Score(v.T.Opportunity)).Row("Risco",Fmt.Score(v.T.Risk)));return end;
  }
  static Tip Money(string name,double? value,string text,Token t){return new Tip(name+"  "+Fmt.Full(value),text).Row("Fonte",t.Source??Fmt.None).Row("Consulta",Fmt.Ago(t.Seen)).Row("Confiança",Reading.Label(!value.HasValue?Nature.Missing:DateTime.UtcNow-t.Seen<TimeSpan.FromMinutes(2)?Nature.Reported:Nature.Stale));}
  static void Add(List<HitArea> hits,Rectangle box,string id,Action click,Func<Tip> tip){if(hits!=null)hits.Add(new HitArea{Box=box,Id=id,Click=click,Tip=tip});}
  static int Word(Graphics g,string text,Font f,int x,int y,int h,Color c){int w=Draw.Width(text,f);Draw.Text(g,text,f,new Rectangle(x,y,w+2,h),c);return x+w;}
  static int Score(Graphics g,List<HitArea> hits,string id,string icon,string value,Color tint,int right,int y,int h,Func<Tip> tip){
   var f=Theme.Ui(12.5,true);int w=Draw.Width(value,f),x=right-w;Draw.Text(g,value,f,new Rectangle(x-1,y,w+2,h),tint);x-=Theme.S(18);Icons.Paint(g,icon,x,y+Theme.S(2),13,tint==Theme.Purple?tint:Theme.Text3);Add(hits,new Rectangle(x,y,right-x,h),id,null,tip);return x;
  }
  // "~" before the value: indication or estimate, not a fact. Gray with a clock: old. A question mark: no data.
  static string MissingText(int n,bool all,bool brief){return all?"Sem dados do contrato":brief?n.ToString():n+" sem dado";}
  static int MissingWidth(int n,bool all,bool brief){return Draw.Width(MissingText(n,all,brief),Theme.Ui(12))+Theme.S(18);}
  static int Missing(Graphics g,List<HitArea> hits,string id,string[] keys,Token t,int x,int y,int h,int end,bool all,bool brief){
   int w=MissingWidth(keys.Length,all,brief);if(x+w>end)return -1;Icons.Paint(g,"circle-help",x,y+Theme.S(3),13,Theme.Text3);Draw.Text(g,MissingText(keys.Length,all,brief),Theme.Ui(12),new Rectangle(x+Theme.S(18),y,w,h),Theme.Text3);
   Add(hits,new Rectangle(x,y,w,h),id,null,()=>{var tip=new Tip("Ainda não recebido: "+keys.Length+(keys.Length==1?" dado":" dados"),t.SecuritySeen==DateTime.MinValue?"A auditoria deste token ainda não foi consultada. Dado ausente não é zero nem sinal de segurança.":"A fonte respondeu sem estes dados. Dado ausente não é zero nem sinal de segurança.");foreach(var k in keys)tip.Row(TokenMetrics.Get(k).Label,"Não recebido",Theme.Text3);return tip;});return x+w+Theme.S(11);
  }
  public static int Badge(Graphics g,List<HitArea> hits,string id,TokenMetric m,Token t,int x,int y,int h,int end,Color back){
   var r=m.Read(t);var font=Theme.Ui(12);string text=(r.Nature==Nature.Indication?"~":"")+r.Text;int gap=Theme.S(11),w=Theme.S(17)+Draw.Width(text,font);if(r.Nature==Nature.Stale)w+=Theme.S(13);if(x+w+gap>end)return -1;
   bool alert=r.Tint==Theme.Purple;string icon=m.Key=="contrato"?(alert?"shield-alert":r.Nature==Nature.Missing||r.Tint==Theme.Amber?"shield-question":"shield-check"):m.Icon;
   if(g!=null){Icons.Paint(g,icon,x,y+(h-Theme.S(13))/2,13,r.Tint==Theme.Text2?Theme.Text3:r.Tint);Draw.Text(g,text,font,new Rectangle(x+Theme.S(17),y,w,h),r.Tint);if(r.Nature==Nature.Stale)Icons.Paint(g,"clock",x+w-Theme.S(10),y+(h-Theme.S(10))/2,10,Theme.Text3);}
   Add(hits,new Rectangle(x,y,w,h),id,null,()=>m.Explain(t));return x+w+gap;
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
