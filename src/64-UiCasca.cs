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
  public bool ScopeControls;public AgentStatus Agent=new AgentStatus();public string Page,Wallet,Balance,DayPnl,Role,AgentWallet,AgentDay,AgentName,Total,Open,Places,Exposed,Pending,Equity,Preset,LastUpdate,Build;public bool Differs,Following;public double Day,AgentToday;public int Unseen,Decisions,Positions,Unwatched;
  public List<SourceStatus> Sources=new List<SourceStatus>();public string Scanner,Monitor,Paper;public bool ScannerOn,MonitorOn,PaperOn;public int Alerts,Dock=-1;
  public string HeaderKey{get{return Agent.Signature+"|"+Page+"|"+Wallet+"|"+Balance+"|"+DayPnl+"|"+AgentWallet+"|"+AgentDay+"|"+Role+"|"+Equity+"|"+AgentName+Differs+Following+"|"+Total+"|"+Open+"|"+Places+"|"+Exposed+"|"+Pending+"|"+Unseen+MonitorOn;}}
  public string BarKey{get{return Preset+"|"+Wallet+"|"+Differs+AgentName+"|"+Scanner+"|"+Monitor+"|"+Paper+"|"+ScannerOn+MonitorOn+PaperOn+"|"+LastUpdate+"|"+Alerts+"|"+Decisions+"|"+Positions+"|"+Dock+"|"+Unwatched+"|"+string.Join("|",Sources.Select(s=>s.Name+s.State+s.Latency));}}
 }
 public enum SourceState {Ok,Waiting,Stale,Limited,Down,Unknown}
 public sealed class SourceStatus {
  public string Name,Short,Detail;public SourceState State=SourceState.Unknown;public double? Latency;public DateTime Seen;
  // What a person needs to know about. Waiting is a pause of the program itself, and no request yet is not a failure.
  public bool Failing{get{return State==SourceState.Stale||State==SourceState.Limited||State==SourceState.Down;}}
  public static string Label(SourceState s){switch(s){case SourceState.Ok:return "Operacional";case SourceState.Waiting:return "Aguardando";case SourceState.Stale:return "Desatualizada";case SourceState.Limited:return "Rate limit";case SourceState.Down:return "Indisponível";default:return "Desconhecida";}}
  public static Color Tint(SourceState s){switch(s){case SourceState.Ok:return Theme.Green;case SourceState.Waiting:return Theme.Cyan;case SourceState.Stale:case SourceState.Limited:return Theme.Amber;case SourceState.Down:return Theme.Red;default:return Theme.Text3;}}
  public static string Icon(SourceState s){switch(s){case SourceState.Ok:return "check";case SourceState.Waiting:return "clock";case SourceState.Stale:return "history";case SourceState.Limited:return "triangle-alert";case SourceState.Down:return "x";default:return "circle-help";}}
  public Tip Explain(){return new Tip(Name,Detail).Row("Estado",Label(State),Tint(State)).Row("Consulta",Seen==DateTime.MinValue?"Nenhuma nesta sessão":Fmt.Ago(Seen)).Row("Latência",Latency.HasValue?Latency.Value.ToString("0")+" ms na última resposta":"Não medida");}
 }

 // Global header: brand, navigation, search, wallet and agent state. What does not fit goes to "Mais", never to a scroll bar.
 public sealed class HeaderBar:Surface {
  // Keys of the pages. The first ones are in the bar; the others are always one click away, in "Mais". The keys are also used in the saved files and never change.
  public static readonly string[] Pages={"Pulse","Descobrir","Investigador","Portfólio","Agente","Redes","Narrativas","Laboratório","Replay","Diagnósticos","Configurações"};public const int Main=5;
  public static string Title(string page){return page=="Descobrir"?"Scanner":page;}
  ShellState s=new ShellState();public Action<string> Go;public Action Search,Bell,StartPause,AgentMenu,WalletMenu;
  public HeaderBar(){ToolStripManager.Renderer=new MenuPainter();Dock=DockStyle.Top;Height=Theme.S(56);BackColor=Theme.Bg;AccessibleName="Navegação principal";}
  public void Set(ShellState next){bool same=s.HeaderKey==next.HeaderKey;s=next;if(!same)Invalidate();}
  // Pages with their own place in the bar, and the ones that open from "Mais". Together they are always all of them.
  public int ShownPages{get{return Shown.Length;}} public string[] Shown{get;private set;} public string[] Rest{get;private set;}
  static int NavWidth(string p,int pad){return Draw.Width(Title(p),Theme.Ui(14,true))+Theme.S(2*pad);}
  protected override void Render(Graphics g){
   int h=Height-1,lh=Theme.S(42);Draw.LineH(g,0,h,Width,Theme.Border);int x=Theme.S(16);Brand.Logo(g,x,(h-lh)/2,lh);var brand=new Rectangle(x,0,Brand.LogoWidth(lh),h);Hit(brand,"brand",()=>Go("Pulse"),"ZIKAO, simulação de operações na BNB Chain");x=brand.Right+Theme.S(18);
   // Room for each part, from the least important to the most: the search shrinks first, then the name of the wallet, then the space of the navigation.
   var a=s.Agent;string play=s.ScopeControls?"Agente":a.CanPause?"Pausar":"Iniciar";int pw=Draw.Width(play,Theme.Ui(13,true))+Theme.S(49),aw=Draw.Width(a.Label,Theme.Ui(13,true))+Theme.S(38),mw=Draw.Width("PAPER MODE",Theme.Ui(12,true))+Theme.S(24);
   bool other=s.Differs;string first=other?"Agente em "+s.AgentName+" · vendo "+s.Wallet:(s.ScopeControls?s.Wallet:"BNB Chain")+" · realizado hoje "+s.DayPnl;int bal=Draw.Width(s.Balance??"",Theme.Ui(14,true)),full=Math.Max(bal,Math.Min(Theme.S(250),Draw.Width(first,Theme.Ui(12))))+Theme.S(20),name=Math.Max(bal,Math.Min(Theme.S(110),Draw.Width(s.Wallet??"",Theme.Ui(12))))+Theme.S(20),slim=bal+Theme.S(20);
   int pad=13,more=Draw.Width("Mais",Theme.Ui(14,true))+Theme.S(2*pad+20),nav=Pages.Take(Main).Sum(p=>NavWidth(p,pad))+more,fixedRight=Theme.S(20)+pw+Theme.S(6)+aw+Theme.S(6)+mw+Theme.S(8)+Theme.S(72);int room=Width-x-nav-fixedRight-Theme.S(12),ww=slim,sw=Theme.S(36);
   if(room>=Theme.S(210)+full){ww=full;sw=Math.Min(Theme.S(260),room-full);}else if(room>=Theme.S(140)+name){ww=name;sw=Math.Min(Theme.S(210),room-name);}else if(room>=Theme.S(130)+slim)sw=Theme.S(130);
   if(room<sw+ww){pad=9;more=Draw.Width("Mais",Theme.Ui(14,true))+Theme.S(2*pad+20);nav=Pages.Take(Main).Sum(p=>NavWidth(p,pad))+more;}
   int right=Width-Theme.S(20);
   right-=pw;var pb=new Rectangle(right,(h-Theme.S(34))/2,pw,Theme.S(34));bool hot=Hot("play");var ink=a.CanPause?Theme.Text:Theme.OnGold;Draw.Box(g,pb,a.CanPause?(hot?Theme.Hover:Theme.Card):hot?Theme.GoldHover:Theme.Gold,null,9);Icons.Paint(g,a.CanPause?"pause":"play",pb.X+Theme.S(13),pb.Y+Theme.S(9),16,ink);Draw.Text(g,play,Theme.Ui(13,true),new Rectangle(pb.X+Theme.S(36),pb.Y,pw,pb.Height-1),ink);
   Hit(pb,"play",StartPause,s.ScopeControls?"Abrir controles da rede selecionada":a.CanPause?"Pausa o scanner e as novas compras simuladas. "+(s.MonitorOn?"As saídas continuam monitoradas.":"O monitor de saídas já está desligado e continua assim."):"Inicia pesquisa, compras e vendas simuladas. Nunca envia ordens reais.");
   right-=aw+Theme.S(6);var ab=new Rectangle(right,(h-Theme.S(34))/2,aw,Theme.S(34));if(Hot("agent"))Draw.Box(g,ab,Theme.Hover,null,9);Icons.Paint(g,a.Icon,ab.X+Theme.S(9),ab.Y+Theme.S(9),16,a.Tint);Draw.Text(g,a.Label,Theme.Ui(13,true),new Rectangle(ab.X+Theme.S(30),ab.Y,aw,ab.Height-1),a.Tint);Hit(ab,"agent",AgentMenu,()=>new Tip("Agente: "+a.Label,a.Detail));
   // The simulation badge never leaves the header.
   right-=mw+Theme.S(6);var mb=new Rectangle(right,(h-Theme.S(24))/2,mw,Theme.S(24));Draw.Box(g,mb,Theme.Paper,null,6);Draw.Text(g,"PAPER MODE",Theme.Ui(12,true),mb,Theme.OnPaper,1);Hit(mb,"paper",null,()=>new Tip("Tudo aqui é simulado","O programa não tem carteira, chave privada nem código para enviar ordens."));
   right-=Theme.S(4);right=Tool(g,right,"settings","gear",()=>Go("Configurações"),"Configurações",s.Page=="Configurações");int bell=right;right=Tool(g,right,"bell","bell",Bell,s.Unseen>0?s.Unseen+(s.Unseen==1?" aviso novo":" avisos novos"):"Avisos",false);
   if(s.Unseen>0){string n=s.Unseen>99?"99+":s.Unseen.ToString();int bw=Math.Max(Theme.S(15),Draw.Width(n,Theme.Ui(11,true))+Theme.S(7));var bb=new Rectangle(bell-Theme.S(17),(h-Theme.S(32))/2+Theme.S(1),bw,Theme.S(15));Draw.Box(g,bb,Theme.Gold,null,8);Draw.Text(g,n,Theme.Ui(11,true),bb,Theme.OnGold,1);}
   if(Width-x-nav-(Width-right)<ww+sw+Theme.S(12))ww=slim;
   right-=ww+Theme.S(4);var wb=new Rectangle(right,(h-Theme.S(44))/2,ww,Theme.S(44));if(Hot("wallet"))Draw.Box(g,wb,Theme.Hover,null,9);int wi=ww-Theme.S(20);
   if(ww>slim||other){string top=ww==full?first:s.Wallet;if(Draw.Width(top,Theme.Ui(12))>wi)top=other?"agente em "+s.AgentName:s.Wallet;if(Draw.Width(top,Theme.Ui(12))>wi)top=other?"outra carteira":s.Wallet;Draw.Text(g,top,Theme.Ui(12),new Rectangle(wb.X+Theme.S(10),wb.Y+Theme.S(5),wi,Theme.S(16)),other?Theme.Amber:Theme.Text3,2);Draw.Text(g,s.Balance,Theme.Ui(14,true),new Rectangle(wb.X+Theme.S(10)-2,wb.Y+Theme.S(21),wi+2,Theme.S(18)),Theme.Text,2);}else Draw.Text(g,s.Balance,Theme.Ui(14,true),new Rectangle(wb.X+Theme.S(10)-2,wb.Y,wi+2,wb.Height),Theme.Text,2);
   Hit(wb,"wallet",WalletMenu,()=>new Tip((other?"Caixa virtual  ":"Patrimônio simulado  ")+s.Balance,other?"Você está só olhando outra carteira; as operações do agente continuam nos livros ativos. Os resultados exibidos são desta carteira.":s.Following?"A exibição acompanha a carteira do agente.":"Acompanhamento automático desligado. A carteira exibida é a do agente.").Row("Carteira exibida",s.Wallet).Row("Uso",s.Role).Row("Patrimônio",s.Equity).Row(other?"Hoje nesta carteira":"Realizado hoje",s.DayPnl+" realizado",s.Day>0?Theme.Green:s.Day<0?Theme.Red:(Color?)null).Row("PnL acumulado",s.Total+" realizado").Row("PnL aberto",s.Open).Row("Posições",s.Places).Row("Exposição",s.Exposed).Row("Liquidez pendente",s.Pending??"nenhuma",s.Pending==null?(Color?)null:Theme.Amber).Row("Carteira do agente",s.AgentName??Fmt.None,other?Theme.Amber:(Color?)null).Row("Hoje do agente",s.AgentDay==null?"veja Portfólio, Comparar carteiras":s.AgentDay+" realizado"));
   sw=Math.Max(Theme.S(36),Math.Min(sw,right-Theme.S(4)-x-nav));right-=sw+Theme.S(4);var sb=new Rectangle(right,(h-Theme.S(34))/2,sw,Theme.S(34));bool open=sw>=Theme.S(100);
   if(open){Draw.Box(g,sb,Hot("search")?Theme.Hover:Theme.BgAlt,null,17);Icons.Paint(g,"search",sb.X+Theme.S(12),sb.Y+Theme.S(9),16,Theme.Text2);Draw.Text(g,"Buscar",Theme.Ui(13),new Rectangle(sb.X+Theme.S(36),sb.Y,sw,sb.Height-1),Theme.Text3);if(sw>=Theme.S(160)){int kw=Draw.Width("Ctrl K",Theme.Ui(12))+Theme.S(12);var kb=new Rectangle(sb.Right-kw-Theme.S(12),sb.Y+Theme.S(7),kw,Theme.S(20));Draw.Box(g,kb,Theme.Card,null,5);Draw.Text(g,"Ctrl K",Theme.Ui(12),kb,Theme.Text2,1);}}
   else{if(Hot("search"))Draw.Box(g,sb,Theme.Hover,null,8);Icons.Paint(g,"search",sb.X+(sw-Theme.S(16))/2,sb.Y+Theme.S(9),16,Theme.Text2);}
   Hit(sb,"search",Search,"Buscar por nome, ticker, contrato ou pool (Ctrl+K)");
   // Navigation in what is left. The page that is open always shows its name.
   int limit=right-Theme.S(6);var shown=new List<string>();int nx=x;foreach(var p in Pages.Take(Main)){int w=NavWidth(p,pad);if(nx+w+more>limit)break;nx+=w;shown.Add(p);}
   Shown=shown.ToArray();Rest=Pages.Where(p=>!shown.Contains(p)).ToArray();bool inside=Rest.Contains(s.Page);
   if(inside&&nx+NavWidth(s.Page,pad)+Theme.S(20)>limit&&shown.Count>0){nx-=NavWidth(shown.Last(),pad);shown.RemoveAt(shown.Count-1);Shown=shown.ToArray();Rest=Pages.Where(p=>!shown.Contains(p)).ToArray();}
   nx=x;foreach(var p in shown){string name1=p;nx=Item(g,Title(p),nx,pad,s.Page==p,()=>Go(name1));}
   int at=nx;Item(g,inside?Title(s.Page):"Mais",nx,pad,inside,()=>Ui.Drop(this,Ui.Menu(Rest.Select(p=>(ToolStripItem)Ui.Item(Title(p),()=>Go(p),s.Page==p)).ToArray()),new Rectangle(at,Theme.S(8),10,Theme.S(38))),true);
  }
  int Item(Graphics g,string text,int x,int pad,bool on,Action click,bool more=false){int t=Draw.Width(text,Theme.Ui(14,true)),w=t+Theme.S(2*pad+(more?20:0));var box=new Rectangle(x,0,w,Height-1);string id=more?"mais":"n"+text;var ink=on||Hot(id)?Theme.Text:Theme.Text2;Draw.Text(g,text,Theme.Ui(14,true),new Rectangle(x+Theme.S(pad),0,t+2,Height-1),ink);if(more)Icons.Paint(g,"chevron-down",x+Theme.S(pad)+t+Theme.S(6),Height/2-Theme.S(7),14,ink);if(on)Draw.Fill(g,new Rectangle(x+Theme.S(pad-1),Height-Theme.S(2),w-Theme.S(2*pad-2),Theme.S(2)),Theme.Gold);Hit(box,id,click);return x+w;}
  int Tool(Graphics g,int right,string icon,string id,Action click,string tip,bool on){right-=Theme.S(34);var b=new Rectangle(right,(Height-1-Theme.S(32))/2,Theme.S(32),Theme.S(32));if(Hot(id))Draw.Box(g,b,Theme.Hover,null,8);Icons.Paint(g,icon,b.X+Theme.S(8),b.Y+Theme.S(8),16,on?Theme.Focus:Theme.Text2);Hit(b,id,click,tip);return right;}
 }

 // First line of a page: its name, what it chooses on the left and its commands on the right. When they do not fit, they go on to another line. Nothing is hidden.
 public sealed class PageBar:Panel {
  readonly string title;readonly Control[] left,right;readonly bool chain;readonly HashSet<Control> hidden=new HashSet<Control>();public const int Line=48;
  public PageBar(string name,Control[] first,Control[] last,bool network){
   title=name;left=first??new Control[0];right=last??new Control[0];chain=network||NetScope.Pages.Contains(name)||name=="Scanner";DoubleBuffered=true;ResizeRedraw=true;Dock=DockStyle.Top;BackColor=Theme.Bg;Margin=new Padding(0);Height=Theme.S(Line);AccessibleName=name;AutoSize=true;foreach(var c in left.Concat(right)){Controls.Add(c);c.SizeChanged+=delegate{PerformLayout();};}
  }
  // Control.Visible is false while the page is not on the screen, so what is hidden on purpose is kept here.
  public void Show(Control c,bool on){c.Visible=on;if(on?hidden.Remove(c):hidden.Add(c))PerformLayout();}
  // The network that the screens show. One click opens the choice, in the same place of every page that follows it.
  public static Action<Control,Rectangle> PickNetwork;bool netHot;static string NetName{get{return NetScope.Title(NetScope.Shown);}}bool tight; // tight = only the mark of the network, when its name would push the controls to one more row
  int NetWide{get{return !chain?0:Theme.S(44)+(tight?-Theme.S(8):Draw.Width(NetName,Theme.Ui(13)));}}
  internal Rectangle NetBox{get{int x=Theme.S(Theme.Gutter)+Draw.Width(title,Theme.Ui(17,true))+Theme.S(6);return !chain?Rectangle.Empty:new Rectangle(x,(Theme.S(Line)-Theme.S(30))/2,NetWide,Theme.S(30));}}
  void NetOver(bool on){if(netHot==on)return;netHot=on;Cursor=on?Cursors.Hand:Cursors.Default;Invalidate();}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);NetOver(NetBox.Contains(e.Location));}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);NetOver(false);}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&PickNetwork!=null&&NetBox.Contains(e.Location))PickNetwork(this,NetBox);}
  int Lead{get{return Theme.S(Theme.Gutter)+Draw.Width(title,Theme.Ui(17,true))+Theme.S(12)+NetWide;}}
  // The bar asks for one more row when its controls do not fit side by side, so nothing is ever cut.
  public override Size GetPreferredSize(Size proposed){int w=proposed.Width>1&&proposed.Width<30000?proposed.Width:Width;return new Size(w,Arrange(w,false));}
  protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);if(Width>0){int h=Arrange(Width,true);if(h!=Height)Height=h;}}
  int Arrange(int width,bool move){
   if(!chain)return Rows(width,move);tight=false;int whole=Rows(width,false);tight=true;int small=Rows(width,false);if(small>=whole){tight=false;small=whole;}return move?Rows(width,true):small;
  }
  int Rows(int width,bool move){
   int gap=Theme.S(10),line=Theme.S(Line),step=Theme.S(40),edge=width-Theme.S(Theme.Gutter),x=Lead,row=0,start=x;Func<Control,bool> on=c=>!hidden.Contains(c);Action<Control,int> put=(c,at)=>{var p=new Point(at,row*step+(line-c.Height)/2);if(move&&c.Location!=p)c.Location=p;};
   foreach(var c in left.Where(on)){if(x>start&&x+c.Width>edge||x+c.Width>edge&&row==0&&x==start&&start>Theme.S(Theme.Gutter)){row++;x=start=Theme.S(Theme.Gutter);}put(c,x);if(c.Width>0)x+=c.Width+gap;}
   var last=right.Where(on).ToArray();if(last.Length>0){int all=last.Sum(c=>c.Width)+gap*(last.Length-1);if(x+Theme.S(10)+all<=edge){x=edge-all;foreach(var c in last){put(c,x);x+=c.Width+gap;}}else{if(x>start||row==0){row++;}x=start=Theme.S(Theme.Gutter);foreach(var c in last){if(x>start&&x+c.Width>edge){row++;x=start;}put(c,x);x+=c.Width+gap;}}}
   return line+row*step;
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;int line=Theme.S(Line),x=Theme.S(Theme.Gutter),w=Draw.Width(title,Theme.Ui(17,true));Draw.Text(g,title,Theme.Ui(17,true),new Rectangle(x,0,w+2,line-1),Theme.Text);
   if(chain){var at=NetBox;if(netHot)Draw.Box(g,at,Theme.Hover,null,8);NetMarks.Paint(g,NetScope.Shown,new Rectangle(at.X+Theme.S(6),(line-Theme.S(11))/2,Theme.S(11),Theme.S(11)));if(!tight)Draw.Text(g,NetName,Theme.Ui(13),new Rectangle(at.X+Theme.S(22),0,at.Width,line-1),netHot?Theme.Text:Theme.Text2);Icons.Paint(g,"chevron-down",at.Right-Theme.S(18),line/2-Theme.S(7),14,Theme.Text2);}
   Draw.LineH(g,0,Height-1,Width,Theme.Border);
  }
 }

 // Warning under the header that stays until the situation ends. Used when open positions are left without the monitor of exits.
 // Bands one under the other, always in the order given. Docking follows the order of the controls, and Windows changes that order when one of them
 // first appears after the window is open: the amber strip went above the red one. Here only the stack is docked, and it is always there.
 public sealed class Stack:Panel {
  readonly Control[] parts;readonly Func<int>[] heights;
  public Stack(DockStyle side,Control[] bands,params Func<int>[] sizes){parts=bands;heights=sizes;Dock=side;Margin=new Padding(0);BackColor=Theme.Bg;foreach(var c in bands){c.Dock=DockStyle.None;c.Visible=sizes[Array.IndexOf(bands,c)]()>0;Controls.Add(c);}Fit();}
  // Zero hides the band.
  public void Fit(){int h=heights.Sum(x=>x());if(Height!=h)Height=h;PerformLayout();}
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);if(heights==null)return;int y=0;
   for(int i=0;i<parts.Length;i++){int h=heights[i]();var at=new Rectangle(0,y,ClientSize.Width,h);if(h>0&&parts[i].Bounds!=at)parts[i].Bounds=at;y+=h;}
  }
  public void Show(Control band,bool on){band.Visible=on;Fit();}
 }

 public sealed class AlertStrip:Panel {
  string text="";public readonly ActionButton Act;
  // soft = something to know, in amber. The other is about money, in red, and always comes first.
  readonly bool soft;Color Ink{get{return soft?Theme.Amber:Color.White;}}
  public AlertStrip(string button,Action click,bool mild=false){soft=mild;DoubleBuffered=true;ResizeRedraw=true;Dock=DockStyle.Top;Height=Theme.S(38);Visible=false;BackColor=mild?Theme.Caution:Theme.Danger;AccessibleRole=AccessibleRole.Alert;Act=new ActionButton(button,click){Height=Theme.S(28)};Controls.Add(Act);}
  public string Message{get{return text;}}
  public void Set(string message,string button){if(Act.Text!=button){Act.Set(button,Act.Tone,Act.Icon);Act.Fit();PerformLayout();}if(text!=(message??"")){text=message??"";AccessibleName=text;Invalidate();}bool on=text.Length>0;if(on!=Showing){Showing=on;var stack=Parent as Stack;if(stack==null)Visible=on;else stack.Show(this,on);}}
  public bool Showing{get;private set;}
  protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);if(Act!=null)Act.Location=new Point(Width-Act.Width-Theme.S(Theme.Gutter),(Height-Act.Height)/2);}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Icons.Paint(e.Graphics,soft?"clock":"triangle-alert",Theme.S(Theme.Gutter),(Height-Theme.S(16))/2,16,Ink);Draw.Text(e.Graphics,text,Theme.Ui(13,true),new Rectangle(Theme.S(Theme.Gutter+26),0,Act.Left-Theme.S(Theme.Gutter+36),Height-1),Ink);}
 }

 public sealed class StatusBar:Surface {
  ShellState s=new ShellState();public Action<string> Open;public Action WalletMenu,PresetMenu;
  public const int High=30;public StatusBar(){Dock=DockStyle.Bottom;Height=Theme.S(High);BackColor=Theme.Bg;AccessibleName="Barra de estado";}
  public void Set(ShellState next){bool same=s.BarKey==next.BarKey;s=next;if(!same)Invalidate();}
  // What there is no room for leaves in this order: latency, time, full names, build (it is in the title of the window), sources that answer, filter, wallet.
  // A source that fails is never left out. Without room even for the short names, one chip says how many they are.
  sealed class Plan {public bool Latency=true,Update=true,Full=true,Build=true,Good=true,Preset=true,Wallet=true,Each=true,Alerts=true;}
  static readonly Action<Plan>[] Less={p=>p.Latency=false,p=>p.Update=false,p=>p.Full=false,p=>p.Build=false,p=>p.Good=false,p=>p.Preset=false,p=>p.Wallet=false,p=>p.Each=false,p=>p.Alerts=false};
  public Action<int> OpenList;public string[] ShownSources=new string[0];
  static int ChipWidth(string text,string extra=null){return string.IsNullOrEmpty(text)?0:Draw.Width(text,Theme.Ui(12))+(extra==null?0:Draw.Width(extra,Theme.Ui(12))+Theme.S(4))+Theme.S(35);}
  static string Ms(SourceStatus q){return q.Latency.HasValue?q.Latency.Value.ToString("0")+" ms":null;}
  string WalletText{get{return s.Differs?"Exibindo "+s.Wallet+", agente em "+s.AgentName:s.Wallet;}} string AlertText{get{return s.Alerts+(s.Alerts==1?" alerta":" alertas");}}
  string FailText{get{int n=s.Sources.Count(q=>q.Failing);return n+(n==1?" fonte com falha":" fontes com falha");}}
  IEnumerable<SourceStatus> Listed(Plan p){return s.Sources.Where(q=>p.Good||p.Each&&q.Failing);}
  int CountWidth(string name,int n){return Draw.Width(name,Theme.Ui(12))+Theme.S(5)+Draw.Width(n.ToString(),Theme.Ui(12,true))+Theme.S(16);}
  int Need(Plan p){
   int w=ChipWidth(s.Scanner)+ChipWidth(s.Paper)+ChipWidth(s.Monitor)+Theme.S(22)+Theme.S(14)+CountWidth("Posições",s.Positions)+CountWidth("Decisões",s.Decisions);if(p.Preset)w+=ChipWidth(s.Preset);if(p.Wallet)w+=ChipWidth(WalletText);
   w+=Listed(p).Sum(q=>ChipWidth(p.Full?q.Name:q.Short,p.Latency?Ms(q):null));if(!p.Each&&s.Sources.Any(q=>q.Failing))w+=ChipWidth(FailText);if(p.Build)w+=Draw.Width(s.Build,Theme.Ui(12))+Theme.S(14);if(p.Update)w+=Draw.Width(s.LastUpdate??"",Theme.Ui(12))+Theme.S(14);if(p.Alerts&&s.Alerts>0)w+=Draw.Width(AlertText,Theme.Ui(12,true))+Theme.S(34);return w;
  }
  protected override void Render(Graphics g){
   Draw.LineH(g,0,0,Width,Theme.Border);int x=Theme.S(Theme.Gutter-8),right=Width-Theme.S(Theme.Gutter);var small=Theme.Ui(12);var p=new Plan();for(int i=0;i<Less.Length&&Need(p)>right-x;i++)Less[i](p);
   if(p.Build){string build=s.Build;int bw=Draw.Width(build,small);right-=bw;Draw.Text(g,build,small,new Rectangle(right,0,bw+2,Height),Hot("build")?Theme.Text:Theme.Text3);Hit(new Rectangle(right,0,bw,Height),"build",()=>Open("Configurações"),"Versão instalada e atualizações");right-=Theme.S(14);}
   if(p.Alerts&&s.Alerts>0){string al=AlertText;int aw=Draw.Width(al,Theme.Ui(12,true))+Theme.S(20);right-=aw;Icons.Paint(g,"triangle-alert",right,Theme.S(8),14,Theme.Amber);Draw.Text(g,al,Theme.Ui(12,true),new Rectangle(right+Theme.S(19),0,aw,Height),Theme.Amber);Hit(new Rectangle(right,0,aw,Height),"alerts",()=>Open("Diagnósticos"),"Ver diagnósticos");right-=Theme.S(14);}
   if(p.Update){string up=s.LastUpdate??"";int uw=Draw.Width(up,small);right-=uw;Draw.Text(g,up,small,new Rectangle(right,0,uw+2,Height),Theme.Text2);right-=Theme.S(14);}
   right=Count(g,right,"Posições",s.Positions,"pos",1,"Posições do agente no filtro atual. Abre a lista aqui embaixo (Ctrl+J)");right=Count(g,right,"Decisões",s.Decisions,"dec",0,"Decisões e eventos desta sessão. Abre a lista aqui embaixo (Ctrl+J)");
   x=Chip(g,x,s.Scanner,s.ScannerOn?"radar":"pause",s.ScannerOn?Theme.Text2:Theme.Text3,"scan",()=>Open("Agente"),()=>new Tip("Scanner","Busca tokens a cada 30 segundos."),right);x=Chip(g,x,s.Paper,s.PaperOn?"bot":"pause",s.PaperOn?Theme.Text2:Theme.Text3,"auto",()=>Open("Agente"),()=>new Tip("Auto Paper","Compras e vendas simuladas feitas pelo agente."),right);x=Chip(g,x,s.Monitor,s.MonitorOn?"activity":"triangle-alert",s.MonitorOn?Theme.Text2:s.Unwatched>0?Theme.Red:Theme.Amber,"mon",()=>Open("Agente"),()=>new Tip("Monitor de posições",s.Unwatched>0?s.Unwatched+(s.Unwatched==1?" posição aberta está":" posições abertas estão")+" sem monitoramento: nenhuma saída acontece enquanto ele estiver desligado.":"Verifica preço e saídas a cada 5 segundos."),right);x=Split(g,x);
   if(p.Preset)x=Chip(g,x,s.Preset,"filter",Theme.Text2,"preset",PresetMenu,()=>new Tip("Filtro da primeira coluna do Pulse","Só muda a lista, não o agente."),right);if(p.Wallet)x=Chip(g,x,WalletText,s.Differs?"eye":"wallet",s.Differs?Theme.Amber:Theme.Text2,"wallet",WalletMenu,()=>new Tip("Carteira exibida","Clique para trocar. Não altera a carteira usada pelo agente."),right);if(p.Preset||p.Wallet)x=Split(g,x);
   var drawn=new List<string>();foreach(var q in Listed(p)){var source=q;int was=x;x=Chip(g,x,p.Full?q.Name:q.Short,SourceStatus.Icon(q.State),SourceStatus.Tint(q.State),"q"+q.Name,()=>Open("Diagnósticos"),()=>source.Explain(),right,p.Latency?Ms(q):null);if(x>was)drawn.Add(q.Name);}
   if(!p.Each&&s.Sources.Any(q=>q.Failing)){int was=x;x=Chip(g,x,FailText,"triangle-alert",s.Sources.Any(q=>q.State==SourceState.Down)?Theme.Red:Theme.Amber,"fail",()=>Open("Diagnósticos"),()=>{var tip=new Tip("Fontes com falha","Clique para ver os detalhes.");foreach(var q in s.Sources.Where(z=>z.Failing))tip.Row(q.Name,SourceStatus.Label(q.State),SourceStatus.Tint(q.State));return tip;},right);if(x>was)drawn.AddRange(s.Sources.Where(q=>q.Failing).Select(q=>q.Name));}
   ShownSources=drawn.ToArray();
  }
  int Count(Graphics g,int right,string name,int n,string id,int tab,string tip){string v=n.ToString();bool on=s.Dock==tab;int vw=Draw.Width(v,Theme.Ui(12,true)),nw=Draw.Width(name,Theme.Ui(12)),w=nw+Theme.S(5)+vw;right-=w;Draw.Text(g,name,Theme.Ui(12),new Rectangle(right,0,nw+2,Height),on?Theme.Focus:Hot(id)?Theme.Text:Theme.Text2);Draw.Text(g,v,Theme.Ui(12,true),new Rectangle(right+nw+Theme.S(5),0,vw+2,Height),on?Theme.Focus:Theme.Text);Hit(new Rectangle(right-Theme.S(6),0,w+Theme.S(12),Height),id,()=>{if(OpenList!=null)OpenList(tab);},tip);return right-Theme.S(16);}
  int Split(Graphics g,int x){Draw.LineV(g,x+Theme.S(5),Theme.S(8),Theme.S(14),Theme.BorderStrong);return x+Theme.S(11);}
  int Chip(Graphics g,int x,string text,string icon,Color tint,string id,Action click,Func<Tip> tip,int right,string extra=null){if(string.IsNullOrEmpty(text))return x;int t=Draw.Width(text,Theme.Ui(12)),e=extra==null?0:Draw.Width(extra,Theme.Ui(12))+Theme.S(4),w=t+e+Theme.S(35);if(x+w>right)return x;var b=new Rectangle(x,Theme.S(4),w,Height-Theme.S(7));if(Hot(id))Draw.Box(g,b,Theme.Hover,null,6);Icons.Paint(g,icon,x+Theme.S(8),Theme.S(8),14,tint);Draw.Text(g,text,Theme.Ui(12),new Rectangle(x+Theme.S(27),0,t+2,Height),tint==Theme.Amber||tint==Theme.Red?tint:Hot(id)?Theme.Text:Theme.Text2);if(extra!=null)Draw.Text(g,extra,Theme.Ui(12),new Rectangle(x+Theme.S(31)+t,0,e,Height),Theme.Text3);Hit(b,id,click,tip);return x+w;}
 }

 public sealed class PaletteItem {public string Title,Detail,Right,Icon;public Token Token;public Action Run;}
 // Global search. It only navigates, copies nothing and never places an order.
 public sealed class Palette:Popover {
  sealed class ListView:Surface {public Palette P;public ListView(){Dock=DockStyle.Fill;BackColor=Theme.Over;}
   protected override void Render(Graphics g){int h=Theme.S(44);if(P.items.Count==0)Draw.Text(g,"Nada encontrado no radar. Cole um contrato completo para consultar a BNB Chain.",Theme.Ui(12.5),new Rectangle(Theme.S(16),0,Width-Theme.S(20),Theme.S(50)),Theme.Text3);
    for(int i=0;i<P.items.Count&&(i+1)*h<=Height;i++){var it=P.items[i];int n=i;var r=new Rectangle(Theme.S(6),i*h+Theme.S(2),Width-Theme.S(12),h-Theme.S(2));if(i==P.index)Draw.Box(g,r,Theme.Pressed,null,8);if(it.Token!=null)TokenImages.Paint(g,P.host.Picture(it.Token),it.Token.Symbol,it.Token.Address,new Rectangle(r.X+Theme.S(8),r.Y+Theme.S(7),Theme.S(28),Theme.S(28)));else Icons.Paint(g,it.Icon,r.X+Theme.S(14),r.Y+Theme.S(13),16,Theme.Text2);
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
  public NoticeList(IEnumerable<Notice> rows):base(380,440){Controls.Add(new View(rows.ToArray()));Controls.Add(new Label{Text="Avisos desta sessão",Dock=DockStyle.Top,Height=Theme.S(42),TextAlign=ContentAlignment.MiddleLeft,Padding=Theme.Pad(14,0,0,0),Font=Theme.Ui(14,true),ForeColor=Theme.Text,BackColor=Theme.Over});}
 }

 // Choice of what is shown: metrics of the cards, columns of the table.
 public sealed class ChoiceList:Popover {
  sealed class View:Surface {public ChoiceList P;readonly Scroller scroll;public View(){Dock=DockStyle.Fill;scroll=new Scroller(this);}
   protected override void Render(Graphics g){scroll.View=ClientRectangle;int h=Theme.S(32);scroll.Content=P.keys.Length*h;scroll.Clamp();for(int i=0;i<P.keys.Length;i++){int y=i*h-scroll.Offset;if(y+h<0||y>Height)continue;string k=P.keys[i];bool on=P.chosen.Contains(k);var r=new Rectangle(0,y,Width,h);if(Hot(k))Draw.Fill(g,r,Theme.Hover);var c=new Rectangle(Theme.S(12),y+Theme.S(8),Theme.S(16),Theme.S(16));Draw.Box(g,c,on?Theme.GoldDown:Theme.BgAlt,on?Theme.GoldDown:Theme.Track,4);if(on)Icons.Paint(g,"check",c.X+Theme.S(2),c.Y+Theme.S(2),12,Color.White);Draw.Text(g,P.label(k),Theme.Ui(12.5),new Rectangle(Theme.S(38),y,Width-Theme.S(44),h),Theme.Text);Hit(r,k,()=>P.Flip(k));}scroll.Paint(g);}
   protected override void OnMouseWheel(MouseEventArgs e){scroll.Wheel(e.Delta);}}
  readonly string[] keys;readonly List<string> chosen;readonly Func<string,string> label;readonly Action changed;readonly View view;readonly int min;
  public ChoiceList(string title,string[] all,List<string> on,int least,Func<string,string> name,string[] defaults,Action done):base(280,Math.Min(520,92+all.Length*32)){
   keys=all;chosen=on;label=name;changed=done;min=least;view=new View{P=this};Controls.Add(view);Controls.Add(new Label{Text=title,Dock=DockStyle.Top,Height=Theme.S(40),TextAlign=ContentAlignment.MiddleLeft,Padding=Theme.Pad(12,0,0,0),Font=Theme.Ui(14,true),ForeColor=Theme.Text,BackColor=Theme.Over});
   var foot=new Panel{Dock=DockStyle.Bottom,Height=Theme.S(46),BackColor=Theme.Over};var b=new ActionButton("Restaurar padrão",delegate{chosen.Clear();chosen.AddRange(defaults);view.Invalidate();changed();},Tone.Quiet,"rotate-ccw");b.Location=new Point(Theme.S(12),Theme.S(8));foot.Controls.Add(b);Controls.Add(foot);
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
