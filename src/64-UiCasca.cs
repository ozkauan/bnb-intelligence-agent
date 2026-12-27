using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class AgentStatus {public string Label="Pausado",Detail="";public Color Tint=Theme.Text3;public string Icon="pause";public bool Working,CanPause;
  public string Signature{get{return Label+"|"+Detail+"|"+CanPause+"|"+Working;}}}
 public sealed class ShellState {
  public AgentStatus Agent=new AgentStatus();public string Page,Wallet,Balance,DayPnl,Role,AgentWallet,AgentDay,AgentName,Total,Open,Places,Exposed,Pending,Equity,Preset,LastUpdate,Build;public bool Differs,Following;public double Day,AgentToday;public int Unseen;
  public List<SourceStatus> Sources=new List<SourceStatus>();public string Scanner,Monitor,Paper;public bool ScannerOn,MonitorOn,PaperOn;public int Alerts;
  public string HeaderKey{get{return Agent.Signature+"|"+Page+"|"+Wallet+"|"+Balance+"|"+DayPnl+"|"+AgentWallet+"|"+AgentDay+"|"+Role+"|"+Equity+"|"+AgentName+Differs+Following+"|"+Total+"|"+Open+"|"+Places+"|"+Exposed+"|"+Pending+"|"+Unseen;}}
  public string BarKey{get{return Preset+"|"+Wallet+"|"+Differs+AgentName+"|"+Scanner+"|"+Monitor+"|"+Paper+"|"+ScannerOn+MonitorOn+PaperOn+"|"+LastUpdate+"|"+Alerts+"|"+string.Join("|",Sources.Select(s=>s.Name+s.State+s.Latency));}}
 }
 public enum SourceState {Ok,Waiting,Stale,Limited,Down,Unknown}
 public sealed class SourceStatus {
  public string Name,Short,Detail;public SourceState State=SourceState.Unknown;public double? Latency;public DateTime Seen;
  public static string Label(SourceState s){switch(s){case SourceState.Ok:return "Operacional";case SourceState.Waiting:return "Aguardando";case SourceState.Stale:return "Desatualizada";case SourceState.Limited:return "Rate limit";case SourceState.Down:return "Indisponível";default:return "Desconhecida";}}
  public static Color Tint(SourceState s){switch(s){case SourceState.Ok:return Theme.Green;case SourceState.Waiting:return Theme.Cyan;case SourceState.Stale:case SourceState.Limited:return Theme.Amber;case SourceState.Down:return Theme.Red;default:return Theme.Text3;}}
  public static string Icon(SourceState s){switch(s){case SourceState.Ok:return "check";case SourceState.Waiting:return "clock";case SourceState.Stale:return "history";case SourceState.Limited:return "triangle-alert";case SourceState.Down:return "x";default:return "circle-help";}}
  public Tip Explain(){return new Tip(Name,Detail).Row("Estado",Label(State),Tint(State)).Row("Consulta",Seen==DateTime.MinValue?"Nenhuma nesta sessão":Fmt.Ago(Seen)).Row("Latência",Latency.HasValue?Latency.Value.ToString("0")+" ms na última resposta":"Não medida");}
 }

 // Global header: brand, navigation, search, wallet and agent state. What does not fit goes to "Mais", never to a scroll bar.
 public sealed class HeaderBar:Surface {
  public static readonly string[] Pages={"Pulse","Descobrir","Investigador","Narrativas","Portfólio","Agente","Laboratório","Replay","Diagnósticos","Configurações"};
  ShellState s=new ShellState();public Action<string> Go;public Action Search,Bell,StartPause,AgentMenu,WalletMenu;
  public HeaderBar(){Dock=DockStyle.Top;Height=Theme.S(52);BackColor=Theme.BgAlt;AccessibleName="Navegação principal";}
  public void Set(ShellState next){bool same=s.HeaderKey==next.HeaderKey;s=next;if(!same)Invalidate();}
  public int ShownPages{get;private set;}
  protected override void Render(Graphics g){
   int h=Height-1,m=Theme.S(16);Draw.LineH(g,0,h,Width,Theme.Border);
   Mark(g,new Rectangle(m,(h-Theme.S(24))/2,Theme.S(24),Theme.S(24)));int x=m+Theme.S(32);bool wide=Width>=Theme.S(1240);
   if(wide){Draw.Text(g,"BNB",Theme.Ui(15,true),new Rectangle(x,0,Theme.S(40),h),Theme.Gold);int bw=Draw.Width("BNB",Theme.Ui(15,true));Draw.Text(g,"Intelligence",Theme.Ui(15,true),new Rectangle(x+bw+Theme.S(5),0,Theme.S(100),h),Theme.Text);x+=bw+Theme.S(5)+Draw.Width("Intelligence",Theme.Ui(15,true))+Theme.S(18);}else x+=Theme.S(2);
   // Right side first, from the edge. The simulation badge never leaves the header.
   int right=Width-Theme.S(12);var a=s.Agent;
   string play=a.CanPause?"Pausar":"Iniciar";int pw=Draw.Width(play,Theme.Ui(12.5,true))+Theme.S(34);right-=pw;var pb=new Rectangle(right,Theme.S(10),pw,Theme.S(32));bool hot=Hot("play");var back=a.CanPause?(hot?Theme.Hover:Theme.Card):hot?Theme.Mix(Color.White,Theme.Gold,.12):Theme.Gold;Draw.Box(g,pb,back,a.CanPause?Theme.Border:back);Icons.Paint(g,a.CanPause?"pause":"play",pb.X+Theme.S(10),pb.Y+Theme.S(9),13,a.CanPause?Theme.Text:Theme.Bg);Draw.Text(g,play,Theme.Ui(12.5,true),new Rectangle(pb.X+Theme.S(27),pb.Y,pw,pb.Height-1),a.CanPause?Theme.Text:Theme.Bg);
   Hit(pb,"play",StartPause,a.CanPause?"Pausa novas compras simuladas e o scanner. As saídas continuam monitoradas.":"Inicia pesquisa, compras e vendas simuladas. Nunca envia ordens reais.");
   int aw=Math.Max(Theme.S(86),Draw.Width(a.Label,Theme.Ui(12.5,true))+Theme.S(28));right-=aw+Theme.S(4);var ab=new Rectangle(right,Theme.S(10),aw,Theme.S(32));if(Hot("agent"))Draw.Box(g,ab,Theme.Hover,null);Icons.Paint(g,a.Icon,ab.X+Theme.S(7),ab.Y+Theme.S(10),12,a.Tint);Draw.Text(g,a.Label,Theme.Ui(12.5,true),new Rectangle(ab.X+Theme.S(24),ab.Y,aw,ab.Height-1),a.Tint);Hit(ab,"agent",AgentMenu,()=>new Tip("Agente: "+a.Label,a.Detail));
   int mw=Draw.Width("PAPER MODE",Theme.Ui(11,true))+Theme.S(18);right-=mw+Theme.S(8);var mb=new Rectangle(right,Theme.S(14),mw,Theme.S(24));Draw.Box(g,mb,Theme.Mix(Theme.Gold,Theme.BgAlt,.12),Theme.Gold,4);Draw.Text(g,"PAPER MODE",Theme.Ui(11,true),mb,Theme.Gold,1);Hit(mb,"paper",null,()=>new Tip("Tudo aqui é simulado","O programa não tem carteira, chave privada nem código para enviar ordens."));
   right-=Theme.S(8);right=Tool(g,right,"settings","gear",()=>Go("Configurações"),"Configurações",false);int before=right;right=Tool(g,right,"bell","bell",Bell,s.Unseen>0?s.Unseen+" avisos novos":"Avisos",false);if(s.Unseen>0)Draw.Dot(g,before-Theme.S(12),Theme.S(14),Theme.S(7),Theme.Red);
   int[] full={x};foreach(var p in Pages.Take(9))full[0]+=Draw.Width(p,Theme.Ui(13,true))+Theme.S(20);int spare=right-full[0];
   bool other=s.Differs;string second=other?"Agente: "+s.AgentName:"Hoje "+s.DayPnl;double tone=other?0:s.Day;int ww=Theme.S(158);if(spare>Theme.S(-114)){right-=ww+Theme.S(4);var wb=new Rectangle(right,Theme.S(8),ww,Theme.S(36));if(other||Hot("wallet"))Draw.Box(g,wb,Hot("wallet")?Theme.Hover:Theme.Mix(Theme.Amber,Theme.BgAlt,.12),other?Theme.Amber:(Color?)null,4);if(other)Icons.Paint(g,"eye",wb.X+Theme.S(6),wb.Y+Theme.S(4),12,Theme.Amber);int lead=other?Theme.S(16):0,bal=Draw.Width(s.Balance??"",Theme.Ui(13,true))+2;Draw.Text(g,s.Balance,Theme.Ui(13,true),new Rectangle(wb.Right-Theme.S(4)-bal,wb.Y+Theme.S(2),bal,Theme.S(16)),Theme.Text,2);Draw.Text(g,s.Wallet,Theme.Ui(11.5),new Rectangle(wb.X+Theme.S(6)+lead,wb.Y+Theme.S(2),Math.Max(0,ww-bal-lead-Theme.S(16)),Theme.S(16)),other?Theme.Amber:Theme.Text2);Draw.Text(g,second,Theme.Ui(11.5),new Rectangle(wb.X+Theme.S(6),wb.Y+Theme.S(18),ww-Theme.S(10),Theme.S(15)),other?Theme.Amber:tone>0?Theme.Green:tone<0?Theme.Red:Theme.Text2,2);
    Hit(wb,"wallet",WalletMenu,()=>new Tip("Caixa virtual  "+s.Balance,other?"Você está só olhando esta carteira. As compras simuladas acontecem na carteira do agente.":s.Following?"A exibição acompanha a carteira do agente.":"Acompanhamento automático desligado. A carteira exibida é a do agente.").Row("Carteira exibida",s.Wallet).Row("Uso",s.Role).Row("Patrimônio",s.Equity).Row("Hoje nesta carteira",s.DayPnl+" realizado").Row("PnL acumulado",s.Total+" realizado").Row("PnL aberto",s.Open).Row("Posições",s.Places).Row("Exposição",s.Exposed).Row("Liquidez pendente",s.Pending??"nenhuma",s.Pending==null?(Color?)null:Theme.Amber).Row("Carteira do agente",s.AgentName??Fmt.None,other?Theme.Amber:(Color?)null).Row("Hoje do agente",s.AgentDay==null?"veja Portfólio, Comparar carteiras":s.AgentDay+" realizado"));}
   if(spare>Theme.S(170)){int cw=Theme.S(88);right-=cw+Theme.S(6);var cb=new Rectangle(right,Theme.S(12),cw,Theme.S(28));Draw.Box(g,cb,Theme.Panel,Theme.Border,6);Diamond(g,new Rectangle(cb.X+Theme.S(8),cb.Y+Theme.S(8),Theme.S(12),Theme.S(12)));Draw.Text(g,"BNB Chain",Theme.Ui(12),new Rectangle(cb.X+Theme.S(25),cb.Y,cw,cb.Height-1),Theme.Text);Hit(cb,"chain",null,"O agente só avalia tokens da BNB Chain");}
   int sw=spare>Theme.S(420)?Theme.S(210):spare>Theme.S(290)?Theme.S(120):Theme.S(32);right-=sw+Theme.S(6);var sb=new Rectangle(right,Theme.S(10),sw,Theme.S(32));Draw.Box(g,sb,Hot("search")?Theme.Hover:Theme.Panel,Theme.Border,6);Icons.Paint(g,"search",sb.X+Theme.S(9),sb.Y+Theme.S(9),14,Theme.Text2);if(sw>Theme.S(60)){Draw.Text(g,sw>Theme.S(150)?"Token, CA ou pool":"Buscar",Theme.Ui(12.5),new Rectangle(sb.X+Theme.S(30),sb.Y,sw,sb.Height-1),Theme.Text3);if(sw>Theme.S(110))Draw.Text(g,"Ctrl K",Theme.Ui(10.5),new Rectangle(sb.X,sb.Y,sw-Theme.S(9),sb.Height-1),Theme.Text3,2);}Hit(sb,"search",Search,"Buscar por nome, ticker, contrato ou pool (Ctrl+K)");
   // Navigation in what is left.
   int limit=right-Theme.S(10);var shown=new List<string>();int nx=x;Action<int> fill=more=>{shown.Clear();nx=x;foreach(var p in Pages.Take(9)){int w=Draw.Width(p,Theme.Ui(13,true))+Theme.S(20);if(nx+w>limit-(p==Pages[8]?0:more))break;nx+=w;shown.Add(p);}};
   fill(Theme.S(58));if(shown.Count<9&&Array.IndexOf(Pages,s.Page)>=shown.Count&&Array.IndexOf(Pages,s.Page)<9)fill(Math.Max(Theme.S(58),Draw.Width(s.Page,Theme.Ui(13,true))+Theme.S(34)));
   ShownPages=shown.Count;nx=x;foreach(var p in shown){nx=Item(g,p,nx,s.Page==p,()=>Go(p));}
   var rest=Pages.Take(9).Where(p=>!shown.Contains(p)).ToArray();if(rest.Length>0){bool inside=rest.Contains(s.Page);string text=inside?s.Page:"Mais";int at=nx;Item(g,text,nx,inside,()=>Ui.Drop(this,Ui.Menu(rest.Select(p=>(ToolStripItem)Ui.Item(p,()=>Go(p),s.Page==p)).ToArray()),new Rectangle(at,Theme.S(8),10,Theme.S(34))),true);}
  }
  int Item(Graphics g,string text,int x,bool on,Action click,bool more=false){int w=Draw.Width(text,Theme.Ui(13,true))+Theme.S(more?32:20);var box=new Rectangle(x,0,w,Height-1);Draw.Text(g,text,Theme.Ui(13,true),new Rectangle(x+Theme.S(10),0,w,Height-1),on?Theme.Gold:Hot("n"+text)?Theme.Text:Theme.Text2);if(more)Icons.Paint(g,"chevron-down",box.Right-Theme.S(18),Height/2-Theme.S(5),11,Theme.Text2);if(on)Draw.Fill(g,new Rectangle(x+Theme.S(10),Height-Theme.S(3),w-Theme.S(20),Theme.S(2)),Theme.Gold);Hit(box,"n"+text,click);return x+w;}
  int Tool(Graphics g,int right,string icon,string id,Action click,string tip,bool on){right-=Theme.S(32);var b=new Rectangle(right,Theme.S(10),Theme.S(30),Theme.S(32));if(Hot(id))Draw.Box(g,b,Theme.Hover,null);Icons.Paint(g,icon,b.X+Theme.S(7),b.Y+Theme.S(8),16,on?Theme.Gold:Theme.Text2);Hit(b,id,click,tip);return right;}
  static void Diamond(Graphics g,Rectangle r){if(g==null)return;g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPolygon(Theme.Brush(Theme.Gold),new[]{new Point(r.X+r.Width/2,r.Y),new Point(r.Right,r.Y+r.Height/2),new Point(r.X+r.Width/2,r.Bottom),new Point(r.X,r.Y+r.Height/2)});g.SmoothingMode=SmoothingMode.None;}
  // Own mark: a hexagon with a rising signal. Not the logo of BNB Chain.
  public static void Mark(Graphics g,Rectangle r){
   if(g==null)return;g.SmoothingMode=SmoothingMode.AntiAlias;float cx=r.X+r.Width/2f,cy=r.Y+r.Height/2f,k=r.Width/2f;var hex=Enumerable.Range(0,6).Select(i=>new PointF(cx+k*(float)Math.Sin(i*Math.PI/3),cy-k*(float)Math.Cos(i*Math.PI/3))).ToArray();g.FillPolygon(Theme.Brush(Theme.Gold),hex);
   using(var pen=new Pen(Theme.Bg,Math.Max(1.6f,r.Width*.1f))){pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLines(pen,new[]{new PointF(cx-k*.52f,cy+k*.3f),new PointF(cx-k*.14f,cy-k*.08f),new PointF(cx+k*.12f,cy+k*.18f),new PointF(cx+k*.52f,cy-k*.34f)});}g.SmoothingMode=SmoothingMode.None;
  }
 }

 public sealed class StatusBar:Surface {
  ShellState s=new ShellState();public Action<string> Open;public Action WalletMenu,PresetMenu;
  public StatusBar(){Dock=DockStyle.Bottom;Height=Theme.S(28);BackColor=Theme.BgAlt;AccessibleName="Barra de estado";}
  public void Set(ShellState next){bool same=s.BarKey==next.BarKey;s=next;if(!same)Invalidate();}
  protected override void Render(Graphics g){
   Draw.LineH(g,0,0,Width,Theme.Border);int x=Theme.S(8),right=Width-Theme.S(10);
   string build=s.Build;int bw=Draw.Width(build,Theme.Ui(11.5));right-=bw;Draw.Text(g,build,Theme.Ui(11.5),new Rectangle(right,0,bw+2,Height),Theme.Text3);Hit(new Rectangle(right,0,bw,Height),"build",()=>Open("Configurações"),"Versão instalada e atualizações");right-=Theme.S(14);
   if(s.Alerts>0){string al=s.Alerts+(s.Alerts==1?" alerta":" alertas");int aw=Draw.Width(al,Theme.Ui(11.5,true))+Theme.S(18);right-=aw;Icons.Paint(g,"triangle-alert",right,Theme.S(8),12,Theme.Amber);Draw.Text(g,al,Theme.Ui(11.5,true),new Rectangle(right+Theme.S(16),0,aw,Height),Theme.Amber);Hit(new Rectangle(right,0,aw,Height),"alerts",()=>Open("Diagnósticos"),"Ver diagnósticos");right-=Theme.S(14);}
   string up=s.LastUpdate??"";int uw=Draw.Width(up,Theme.Ui(11.5));if(right-uw>Theme.S(900)){right-=uw;Draw.Text(g,up,Theme.Ui(11.5),new Rectangle(right,0,uw+2,Height),Theme.Text2);right-=Theme.S(14);}
   x=Chip(g,x,s.Preset,"filter",Theme.Text2,"preset",PresetMenu,()=>new Tip("Filtro da primeira coluna do Pulse","Só muda a lista, não o agente."),right);x=Chip(g,x,s.Differs?"Exibindo "+s.Wallet+" • agente em "+s.AgentName:s.Wallet,s.Differs?"eye":"wallet",s.Differs?Theme.Amber:Theme.Text2,"wallet",WalletMenu,()=>new Tip("Carteira exibida","Clique para trocar. Não altera a carteira usada pelo agente."),right);x=Split(g,x);
   x=Chip(g,x,s.Scanner,s.ScannerOn?"radar":"pause",s.ScannerOn?Theme.Green:Theme.Text3,"scan",()=>Open("Agente"),()=>new Tip("Scanner","Busca tokens a cada 30 segundos."),right);x=Chip(g,x,s.Monitor,s.MonitorOn?"activity":"pause",s.MonitorOn?Theme.Green:Theme.Amber,"mon",()=>Open("Agente"),()=>new Tip("Monitor de posições","Verifica preço e saídas a cada 5 segundos."),right);x=Chip(g,x,s.Paper,s.PaperOn?"bot":"pause",s.PaperOn?Theme.Green:Theme.Text3,"auto",()=>Open("Agente"),()=>new Tip("Auto Paper","Compras e vendas simuladas feitas pelo agente."),right);x=Split(g,x);
   int full=s.Sources.Sum(q=>Draw.Width(q.Name+(q.Latency.HasValue?" "+q.Latency.Value.ToString("0")+" ms":""),Theme.Ui(11.5))+Theme.S(30));bool brief=x+full>right;
   foreach(var q in s.Sources){var source=q;string text=(brief?q.Short:q.Name)+(q.Latency.HasValue&&!brief?" "+q.Latency.Value.ToString("0")+" ms":"");x=Chip(g,x,text,SourceStatus.Icon(q.State),SourceStatus.Tint(q.State),"q"+q.Name,()=>Open("Diagnósticos"),()=>source.Explain(),right);}
  }
  int Split(Graphics g,int x){Draw.LineV(g,x,Theme.S(8),Theme.S(12),Theme.Border);return x+Theme.S(6);}
  int Chip(Graphics g,int x,string text,string icon,Color tint,string id,Action click,Func<Tip> tip,int right){if(string.IsNullOrEmpty(text))return x;int w=Draw.Width(text,Theme.Ui(11.5))+Theme.S(28);if(x+w>right)return x;var b=new Rectangle(x,Theme.S(3),w,Height-Theme.S(5));if(Hot(id))Draw.Box(g,b,Theme.Hover,null,4);Icons.Paint(g,icon,x+Theme.S(6),Theme.S(8),12,tint);Draw.Text(g,text,Theme.Ui(11.5),new Rectangle(x+Theme.S(22),0,w,Height),Theme.Text2);Hit(b,id,click,tip);return x+w;}
 }

 public sealed class PaletteItem {public string Title,Detail,Right,Icon;public Token Token;public Action Run;}
 // Global search. It only navigates, copies nothing and never places an order.
 public sealed class Palette:Popover {
  sealed class ListView:Surface {public Palette P;public ListView(){Dock=DockStyle.Fill;BackColor=Theme.Panel;}
   protected override void Render(Graphics g){int h=Theme.S(44);if(P.items.Count==0)Draw.Text(g,"Nada encontrado no radar. Cole um contrato completo para consultar a BNB Chain.",Theme.Ui(12.5),new Rectangle(Theme.S(16),0,Width-Theme.S(20),Theme.S(50)),Theme.Text3);
    for(int i=0;i<P.items.Count&&(i+1)*h<=Height;i++){var it=P.items[i];int n=i;var r=new Rectangle(Theme.S(6),i*h+Theme.S(2),Width-Theme.S(12),h-Theme.S(2));if(i==P.index)Draw.Box(g,r,Theme.Hover,null);if(it.Token!=null)TokenImages.Paint(g,P.host.Picture(it.Token),it.Token.Symbol,it.Token.Address,new Rectangle(r.X+Theme.S(8),r.Y+Theme.S(7),Theme.S(28),Theme.S(28)));else Icons.Paint(g,it.Icon,r.X+Theme.S(14),r.Y+Theme.S(13),16,Theme.Text2);
     int rw=it.Right==null?0:Draw.Width(it.Right,Theme.Ui(12))+Theme.S(8);Draw.Text(g,it.Title,Theme.Ui(13,true),new Rectangle(r.X+Theme.S(46),r.Y+Theme.S(4),r.Width-Theme.S(60)-rw,Theme.S(18)),Theme.Text);Draw.Text(g,it.Detail,Theme.Ui(11.5),new Rectangle(r.X+Theme.S(46),r.Y+Theme.S(22),r.Width-Theme.S(60)-rw,Theme.S(16)),Theme.Text3);if(rw>0)Draw.Text(g,it.Right,Theme.Ui(12),new Rectangle(r.X,r.Y,r.Width-Theme.S(10),r.Height),Theme.Text2,2);Hit(r,"i"+i,()=>P.Choose(n));}}
   protected override void HotChanged(){if(HotId!=null&&HotId[0]=='i'){P.index=int.Parse(HotId.Substring(1));Invalidate();}}
  }
  readonly TextField box;readonly ListView list;readonly Func<string,List<PaletteItem>> find;readonly ITokenHost host;List<PaletteItem> items=new List<PaletteItem>();int index;
  public Palette(ITokenHost owner,Func<string,List<PaletteItem>> search):base(560,448){
   host=owner;find=search;box=new TextField(540,"Nome, ticker, contrato ou pool","search"){Dock=DockStyle.Top};box.Height=Theme.S(44);list=new ListView{P=this};var frame=new Panel{Dock=DockStyle.Top,Height=Theme.S(60),Padding=Theme.Pad(8,8,8,8)};box.Dock=DockStyle.Fill;frame.Controls.Add(box);Controls.Add(list);Controls.Add(frame);
   box.Box.Font=Theme.Ui(15);box.Place();box.Box.TextChanged+=delegate{Load();};Shown+=delegate{box.Box.Focus();};Load();
  }
  void Load(){items=find(box.Text.Trim());index=0;list.Invalidate();}
  void Choose(int i){if(i<0||i>=items.Count)return;var run=items[i].Run;Close();Ui.Try(run);}
  protected override bool ProcessCmdKey(ref Message m,Keys k){int max=Math.Min(items.Count,list.Height/Theme.S(44));if(k==Keys.Down||k==Keys.Up){if(max>0)index=(index+(k==Keys.Down?1:max-1))%max;list.Invalidate();return true;}if(k==Keys.Enter){Choose(index);return true;}return base.ProcessCmdKey(ref m,k);}
 }

 public sealed class Notice {public DateTime Time;public string Text,Icon;public Color Tint;}
 public sealed class NoticeList:Popover {
  sealed class View:Surface {readonly Scroller scroll;readonly Notice[] rows;public View(Notice[] list){rows=list;Dock=DockStyle.Fill;scroll=new Scroller(this);}
   protected override void Render(Graphics g){if(rows.Length==0){Draw.Text(g,"Nenhum aviso nesta sessão.",Theme.Ui(12.5),new Rectangle(Theme.S(14),0,Width,Theme.S(50)),Theme.Text3);return;}scroll.View=ClientRectangle;int w=Width-Theme.S(56),y=-scroll.Offset,top=y;foreach(var n in rows){int h=Draw.WrapHeight(n.Text,Theme.Ui(12.5),w)+Theme.S(32);if(y+h>0&&y<Height){Icons.Paint(g,n.Icon,Theme.S(14),y+Theme.S(11),14,n.Tint);Draw.Wrap(g,n.Text,Theme.Ui(12.5),new Rectangle(Theme.S(38),y+Theme.S(8),w,h),Theme.Text);Draw.Text(g,n.Time.ToLocalTime().ToString("HH:mm:ss")+"  "+Fmt.Ago(n.Time),Theme.Ui(11),new Rectangle(Theme.S(38),y+h-Theme.S(22),w,Theme.S(15)),Theme.Text3);Draw.LineH(g,0,y+h-1,Width,Theme.Border);}y+=h;}scroll.Content=y-top;scroll.Clamp();scroll.Paint(g);}
   protected override void OnMouseWheel(MouseEventArgs e){scroll.Wheel(e.Delta);}
   protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Focus();}}
  public NoticeList(IEnumerable<Notice> rows):base(380,440){Controls.Add(new View(rows.ToArray()));Controls.Add(new Label{Text="Avisos desta sessão",Dock=DockStyle.Top,Height=Theme.S(38),TextAlign=ContentAlignment.MiddleLeft,Padding=Theme.Pad(12,0,0,0),Font=Theme.Ui(13,true),ForeColor=Theme.Text,BackColor=Theme.BgAlt});}
 }

 // Choice of what is shown: metrics of the cards, columns of the table.
 public sealed class ChoiceList:Popover {
  sealed class View:Surface {public ChoiceList P;readonly Scroller scroll;public View(){Dock=DockStyle.Fill;scroll=new Scroller(this);}
   protected override void Render(Graphics g){scroll.View=ClientRectangle;int h=Theme.S(32);scroll.Content=P.keys.Length*h;scroll.Clamp();for(int i=0;i<P.keys.Length;i++){int y=i*h-scroll.Offset;if(y+h<0||y>Height)continue;string k=P.keys[i];bool on=P.chosen.Contains(k);var r=new Rectangle(0,y,Width,h);if(Hot(k))Draw.Fill(g,r,Theme.Hover);var c=new Rectangle(Theme.S(12),y+Theme.S(8),Theme.S(16),Theme.S(16));Draw.Box(g,c,on?Theme.Blue:Theme.BgAlt,on?Theme.Blue:Theme.BorderStrong,4);if(on)Icons.Paint(g,"check",c.X+Theme.S(2),c.Y+Theme.S(2),12,Color.White);Draw.Text(g,P.label(k),Theme.Ui(12.5),new Rectangle(Theme.S(38),y,Width-Theme.S(44),h),Theme.Text);Hit(r,k,()=>P.Flip(k));}scroll.Paint(g);}
   protected override void OnMouseWheel(MouseEventArgs e){scroll.Wheel(e.Delta);}}
  readonly string[] keys;readonly List<string> chosen;readonly Func<string,string> label;readonly Action changed;readonly View view;readonly int min;
  public ChoiceList(string title,string[] all,List<string> on,int least,Func<string,string> name,string[] defaults,Action done):base(280,Math.Min(520,92+all.Length*32)){
   keys=all;chosen=on;label=name;changed=done;min=least;view=new View{P=this};Controls.Add(view);Controls.Add(new Label{Text=title,Dock=DockStyle.Top,Height=Theme.S(40),TextAlign=ContentAlignment.MiddleLeft,Padding=Theme.Pad(8,0,0,0),Font=Theme.Ui(13,true),ForeColor=Theme.Text,BackColor=Theme.BgAlt});
   var foot=new Panel{Dock=DockStyle.Bottom,Height=Theme.S(46),BackColor=Theme.BgAlt};var b=new ActionButton("Restaurar padrão",delegate{chosen.Clear();chosen.AddRange(defaults);view.Invalidate();changed();},Tone.Quiet,"rotate-ccw");b.Location=new Point(Theme.S(12),Theme.S(8));foot.Controls.Add(b);Controls.Add(foot);
  }
  void Flip(string k){if(chosen.Contains(k)){if(chosen.Count<=min)return;chosen.Remove(k);}else chosen.Insert(Math.Min(chosen.Count,chosen.Count(c=>Array.IndexOf(keys,c)<Array.IndexOf(keys,k))),k);view.Invalidate();changed();}
 }

 // A page with sections under one set of tabs.
 public sealed class Sections:Panel {
  readonly SectionTabs tabs;readonly Control[] pages;public Action<int> Changed;
  public Sections(string[] names,params Control[] content){Dock=DockStyle.Fill;BackColor=Theme.Bg;Margin=new Padding(0);pages=content;tabs=new SectionTabs(names);foreach(var c in content){c.Dock=DockStyle.Fill;c.Visible=c==content[0];Controls.Add(c);}Controls.Add(tabs);tabs.Picked=i=>{SuspendLayout();for(int n=0;n<pages.Length;n++)pages[n].Visible=n==i;ResumeLayout();if(Changed!=null)Changed(i);};}
  public SectionTabs Tabs{get{return tabs;}} public int Index{get{return tabs.Index;}set{tabs.Index=value;}} public string Current{get{return tabs.Items[tabs.Index];}} public Control Page{get{return pages[tabs.Index];}} public int Count{get{return pages.Length;}}
 }
}
