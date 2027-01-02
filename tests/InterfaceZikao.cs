// Testes da interface ZIKAO: marca, navegacao, paradas, pausas, alcance das telas e dados ausentes. Todos os dados sao ficticios.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static string Sha(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
  static bool Press(MainForm f,Keys k){var m=new Message();return f.ProcessCmdKey(ref m,k);}
  static void Mouse_(Control c,string act,Point at){typeof(Control).GetMethod(act,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(c,new object[]{new MouseEventArgs(MouseButtons.Left,1,at.X,at.Y,0)});}
  // The files of the brand are the delivered ones, byte by byte, and are never stretched.
  static void BrandTest(){
   Check(Sha(Brand.LogoFile())==Brand.LogoHash&&Brand.LogoHash=="0feae92fae7710ba9e42ed729f38fb44285000796141d85d2e06030818272da6","logo identica ao arquivo entregue");
   Check(Sha(Brand.IconFile())==Brand.IconHash&&Brand.IconHash=="81be27721d1fdb2d776e9b8fd4aba4c4c24f81d23e042b8bb2530347621e5eb7","icone identico ao arquivo entregue");
   using(var b=Brand.LogoCopy())foreach(int h in new[]{16,20,24,28,35,48,56})Check(Math.Abs(Brand.LogoWidth(h)-(double)h*b.Width/b.Height)<=.5,"proporcao da logo em "+h);
   Check(Brand.WindowIcon()!=null&&ReferenceEquals(AppIcon(),Brand.WindowIcon()),"icone da janela");
  }
  static void NavigationTest(MainForm f){
   foreach(int w in new[]{1920,1366,1080}){Resize(f,w,768);foreach(var page in HeaderBar.Pages){f.Go(page);f.Refresh();Check(f.header.Shown.Concat(f.header.Rest).OrderBy(x=>x).SequenceEqual(HeaderBar.Pages.OrderBy(x=>x)),"toda tela esta no cabecalho ou no menu Mais, em "+w+" "+page);Check(f.pages[page].Visible&&f.pages.Count(p=>p.Value.Visible)==1,"uma tela por vez: "+page);}}
   var tabs=new Dictionary<string,int>{{"Portfólio",9},{"Laboratório",13},{"Diagnósticos",8}};
   foreach(var t in tabs){var s=f.pages[t.Key] as Sections??All(f.pages[t.Key]).OfType<Sections>().First();Check(s.Count==t.Value,"abas de "+t.Key+": "+s.Count);}
   Check(Press(f,Keys.Control|Keys.D1)&&f.page=="Pulse"&&Press(f,Keys.Control|Keys.D2)&&f.page=="Portfólio"&&Press(f,Keys.Control|Keys.D3)&&f.page=="Agente"&&Press(f,Keys.Control|Keys.D4)&&f.page=="Laboratório","atalhos de tela");
  }
  static IEnumerable<Control> All(Control c){foreach(Control x in c.Controls){yield return x;foreach(var y in All(x))yield return y;}}
  // F12 acts at once, from any page and with the cursor in a field. No window asks anything.
  static void StopTest(MainForm f){
   string books=State(f);int open=f.books.Values.Sum(b=>b.Positions.Count);Check(open>0,"cenario com posicao aberta");
   foreach(var page in HeaderBar.Pages){
    f.exitSwitch.Checked=f.autoScan.Checked=f.autoPaper.Checked=true;f.UpdateAgent();Check(!f.alert.Showing,"sem aviso com as saidas ligadas");f.Go(page);
    var field=All(f.pages[page]).OfType<TextBoxBase>().FirstOrDefault(x=>x.Visible&&x.Enabled);if(field!=null)field.Focus();
    int stops=f.stops,windows=Application.OpenForms.Cast<Form>().Count(x=>x.Modal);
    Check(Press(f,Keys.F12)&&f.stops==stops+1,"F12 em "+page);Check(!f.autoScan.Checked&&!f.autoPaper.Checked&&!f.exitSwitch.Checked,"F12 desliga scanner, compras e saidas em "+page);
    Check(Application.OpenForms.Cast<Form>().Count(x=>x.Modal)==windows,"F12 sem confirmacao em "+page);Check(f.Status().Label.StartsWith("Emerg"),"estado de emergencia em "+page+": "+f.Status().Label);
    Check(f.alert.Showing&&f.alert.Message.Contains(open+(open==1?" posição":" posições"))&&f.alert.Message.Contains("sem monitoramento"),"aviso de posicoes sem monitoramento em "+page);
   }
   Check(State(f)==books,"F12 nao fecha posicao nem muda saldo");
   f.RestoreExits();Check(f.exitSwitch.Checked&&!f.autoScan.Checked&&!f.autoPaper.Checked&&!f.alert.Showing,"religar saidas liga so as saidas");
  }
  // The two pauses are different commands and stay different.
  static void PauseTest(MainForm f){
   foreach(bool exits in new[]{true,false}){f.exitSwitch.Checked=true;f.autoScan.Checked=true;f.autoPaper.Checked=exits;f.exitSwitch.Checked=exits;f.PauseAgent();Check(!f.autoScan.Checked&&!f.autoPaper.Checked&&f.exitSwitch.Checked==exits,"pausar agente mantem as saidas como estavam: "+exits);Check(f.alert.Showing==!exits,"aviso depois da pausa");}
   foreach(bool scan in new[]{true,false}){f.exitSwitch.Checked=false;f.autoScan.Checked=scan;f.PauseEntries();Check(f.autoScan.Checked==scan&&!f.autoPaper.Checked&&f.exitSwitch.Checked,"pausar entradas liga as saidas e nao mexe no scanner: "+scan);}
   f.autoScan.Checked=true;f.autoPaper.Checked=true;f.StartOrPause();Check(!f.autoScan.Checked&&!f.autoPaper.Checked&&f.exitSwitch.Checked,"botao Pausar do cabecalho");
  }
  // Inspecting is a click. It chooses a token by its contract, also when another one has the same name, and never sends an order.
  static void ClickTest(MainForm f){
   f.Go("Pulse");f.TableMode(false);f.Refresh();string books=State(f);int orders=f.stops;var list=f.pulseColumns.Select(c=>c.List).First(l=>l.Rows.Count>2);
   var twin=list.Rows[1];foreach(var r in list.Rows.Take(3)){var t=f.tokens[r.Address].Copy();t.Symbol="IGUAL";t.Name="Mesmo nome";t.Seen=DateTime.UtcNow;f.tokens[t.Address]=t;}f.RenderTokens();f.Refresh();
   f.Pick(list.Rows.First(r=>r.Address==twin.Address));Check(f.SelectedAddress==twin.Address,"homonimo escolhido pelo contrato");
   for(int i=0;i<3;i++){foreach(var t in f.tokens.Values.ToArray()){var n=t.Copy();n.Seen=DateTime.UtcNow;n.MC=n.MC*1.02;f.tokens[n.Address]=n;}f.RenderGrid();f.Refresh();Check(f.SelectedAddress==twin.Address,"homonimo continua escolhido na atualizacao");}
   for(int y=Theme.S(20);y<list.Height;y+=Theme.S(60)){var at=new Point(list.Width/3,y);foreach(var act in new[]{"OnMouseMove","OnMouseDown","OnMouseUp"})Mouse_(list,act,at);}
   Check(State(f)==books&&f.stops==orders,"clicar em tokens nao envia ordem");
  }
  // A text that does not fit in its cell is still readable: the tip has all of it, and the tip written for a cell wins.
  static void TipTest(){
   using(var g=new Grid("Curta","Longa"){Width=Theme.S(200),Height=Theme.S(120)})using(var f=new Form{ClientSize=new Size(Theme.S(200),Theme.S(120))}){f.Controls.Add(g);f.Show();string text=new string('m',80);g.Sync(new[]{new GridRow(1,"a",text),new GridRow(2,"b",text).Tip(1,"explicado")});Application.DoEvents();
    Check(!g.ShowCellToolTips&&g.TipOf(0,0)==""&&g.TipOf(0,1)==text&&g.TipOf(1,1)=="explicado"&&g.TipOf(9,1)==""&&g.TipOf(0,-1)=="","texto cortado da tabela aparece inteiro na dica");}
  }
  // Painting shows what already exists. It never evaluates again.
  static void PaintTest(MainForm f){
   int events=f.events.Count,cycles=f.completedCycles;string key=f.ReplayKey(),books=State(f);var groups=f.groups.ToDictionary(g=>g.Key,g=>g.Value);
   foreach(var page in HeaderBar.Pages){f.Go(page);for(int i=0;i<3;i++)f.Refresh();}
   Check(f.events.Count==events&&f.completedCycles==cycles&&f.ReplayKey()==key&&State(f)==books,"pintar nao gera evento, ciclo nem ordem");
   Check(f.groups.Count==groups.Count&&f.groups.All(g=>ReferenceEquals(groups[g.Key],g.Value)),"pintar nao avalia de novo");
  }
  // Windows cuts a window that is larger than the screen, and ClientSize keeps answering the size that was asked for. MoveWindow is not cut.
  static void Resize(MainForm f,int w,int h){
   f.ClientSize=new Size(w,h);if(Environment.OSVersion.Platform==PlatformID.Win32NT)MoveWindow(f.Handle,0,0,w,h,true);Application.DoEvents();Check(f.ClientSize==new Size(w,h)&&f.work.Width==w,"janela no tamanho pedido "+w+"x"+h+", ficou "+f.ClientSize+", area "+f.work.Width);
  }
  static void ResizeTest(MainForm f){
   foreach(var s in new[]{new Size(1920,1080),new Size(1366,768),new Size(1080,640),new Size(1366,768),new Size(1920,1080)}){Resize(f,s.Width,s.Height);foreach(var page in HeaderBar.Pages){f.Go(page);f.Refresh();Fits(f,"redimensionada "+s.Width+"x"+s.Height+" "+page);}Check(At(f,f.bar).Bottom==f.ClientSize.Height&&f.bar.Height>0&&f.work.Bottom<=At(f,f.bar).Top,"rodape sem sobrepor a tela em "+s);}
  }
  // First day: no token, no history, no source answered. Every page opens and shows it as missing.
  static void EmptyTest(){
   foreach(double scale in new[]{1,1.25}){Theme.Scale=(float)scale;using(var f=Open(NewFolder())){
    f.FormBorderStyle=FormBorderStyle.None;f.ClientSize=new Size(1366,768);Check(!f.autoPaper.Checked,"compra automatica desligada ao abrir");f.Show();string books=State(f);
    foreach(var page in HeaderBar.Pages){f.Go(page);var s=f.pages[page] as Sections??All(f.pages[page]).OfType<Sections>().FirstOrDefault();for(int i=0;i<(s==null?1:s.Count);i++){if(s!=null)s.Index=i;Application.DoEvents();f.Refresh();Fits(f,"vazia "+page+" "+i);}}
    f.ShowReplay();f.ShowReplayRow();Check(f.replayGrid.Rows.Count==0,"replay sem historico fica vazio");Check(State(f)==books,"abrir telas vazias nao muda dados");f.closing=true;}}
   Theme.Scale=1;
  }
  // A source that fails is always in the bar at the bottom, whatever the width, the scale and the other texts.
  // A page that starts to scroll one way does not get the bar of the other way.
  static void OneBarTest(){
   using(var f=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Size=new Size(900,700)}){
    var tall=new ScrollPage(new Panel(),500){Dock=DockStyle.None,Bounds=new Rectangle(0,0,400,600)};var wide=new WidePage(new Panel(),500){Dock=DockStyle.None,Bounds=new Rectangle(410,0,480,600)};f.Controls.Add(tall);f.Controls.Add(wide);f.Show();Application.DoEvents();
    for(int turn=0;turn<2;turn++){
     tall.Height=300;wide.Width=300;Application.DoEvents();Check(tall.VerticalScroll.Visible&&!tall.HorizontalScroll.Visible&&tall.Controls[0].Width==400-SystemInformation.VerticalScrollBarWidth,"pagina alta so com a barra vertical, volta "+turn);Check(wide.HorizontalScroll.Visible&&!wide.VerticalScroll.Visible&&wide.Controls[0].Height==600-SystemInformation.HorizontalScrollBarHeight,"tabela larga so com a barra horizontal, volta "+turn);
     tall.Height=600;wide.Width=510;Application.DoEvents();Check(!tall.VerticalScroll.Visible&&!tall.HorizontalScroll.Visible&&tall.Controls[0].Width==400,"pagina que cabe nao tem barra, volta "+turn);Check(!wide.VerticalScroll.Visible&&!wide.HorizontalScroll.Visible&&wide.Controls[0].Height==600,"tabela que cabe nao tem barra, volta "+turn);}}
  }
  static void SourcesBarTest(){
   var names=new[]{new[]{"DEX Screener","DEX"},new[]{"GoPlus","GoPlus"},new[]{"Honeypot.is","Honeypot"},new[]{"GeckoTerminal","Gecko"},new[]{"RPC BNB","RPC"}};var states=new[]{SourceState.Limited,SourceState.Down,SourceState.Stale};
   foreach(double scale in new[]{1,1.25}){Theme.Scale=(float)scale;foreach(int w in new[]{1080,1366,1536,1920})using(var bar=new StatusBar{Dock=DockStyle.None,Width=w})using(var b=new Bitmap(w,bar.Height))for(int mask=0;mask<32;mask++){
    var s=new ShellState{Scanner="Scanner pausado",Paper="Auto Paper desligado",Monitor="Saídas desligadas",Preset="Personalizado",Wallet="Carteira única",AgentName="3 carteiras",Differs=mask%2==1,Unwatched=2,Decisions=600,Positions=12,Alerts=11,Build="V7.4 · Build 528",LastUpdate="Atualizado há 12s"};
    for(int i=0;i<5;i++)s.Sources.Add(new SourceStatus{Name=names[i][0],Short=names[i][1],Latency=8000,State=(mask>>i&1)==1?states[(i+mask)%3]:SourceState.Ok});
    bar.Set(s);bar.DrawToBitmap(b,new Rectangle(0,0,w,bar.Height));var gone=s.Sources.Where(q=>q.Failing&&!bar.ShownSources.Contains(q.Name)).Select(q=>q.Name).ToArray();Check(gone.Length==0,"fonte com falha fora do rodape em "+w+" a "+scale+", caso "+mask+": "+string.Join(", ",gone));}}
   Theme.Scale=1;
  }
  // Old prices are said on every page, only when the program is asking for them, and under the warning about positions.
  static Rectangle At(MainForm f,Control c){return f.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));}
  static void LateTest(MainForm f){
   Action<bool,bool> set=(scan,exits)=>{f.autoPaper.Checked=false;f.exitSwitch.Checked=exits;f.autoScan.Checked=scan;f.UpdateAgent();};DiagnosticsLog.Api("api.dexscreener.com","/latest/dex/tokens","","HTTP OK / JSON",182,900,false);var now=DateTime.UtcNow;var read=LastPrice();Check(now-read<TimeSpan.FromSeconds(5),"hora do ultimo preco valido");
   set(true,true);f.askingSince=now.AddMinutes(-10);Check(f.LateText(now)==null&&!f.late.Showing,"sem aviso com preco recente");Check(f.LateText(now.AddSeconds(110))==null,"sem aviso antes de dois minutos");
   string text=f.LateText(read.AddSeconds(214));Check(text!=null&&text.Contains("DEX Screener")&&text.Contains("há "+Fmt.Span(TimeSpan.FromSeconds(214)))&&text.Contains(read.ToLocalTime().ToString("HH:mm:ss")),"aviso de preco atrasado: "+text);
   DiagnosticsLog.Api("api.dexscreener.com","/latest/dex/tokens","","HTTP 429",90,0,true);Check(LastPrice()==read,"resposta com erro nao conta como preco");DiagnosticsLog.Api("api.dexscreener.com","/token-profiles","","HTTP OK / JSON",90,900,false);Check(LastPrice()==read,"rota sem preco nao conta como preco");
   set(false,true);f.askingSince=now.AddMinutes(-10);Check(f.LateText(read.AddMinutes(5))!=null,"vigiar posicao tambem pede preco");set(false,false);Check(f.LateText(read.AddMinutes(5))==null,"pausa escolhida pela pessoa nao e falha da fonte");
   set(true,true);f.askingSince=DateTime.MaxValue;Check(f.LateText(read.AddHours(1))==null,"ao religar, espera a primeira resposta");
   f.exitSwitch.Checked=false;f.autoScan.Checked=true;f.UpdateAgent();f.late.Set("DEX Screener atrasada","Ver fontes");Application.DoEvents();Check(f.alert.Showing&&f.late.Showing&&At(f,f.header).Bottom==At(f,f.alert).Top&&At(f,f.alert).Bottom==At(f,f.late).Top&&At(f,f.late).Bottom==f.work.Top,"posicoes sem monitoramento vem antes do atraso: "+f.alert.Showing+" "+At(f,f.alert)+" "+f.late.Showing+" "+At(f,f.late)+" "+f.work.Bounds);
   f.alert.Set(null,"Religar saídas");Application.DoEvents();Check(!f.alert.Visible&&At(f,f.late).Top==At(f,f.header).Bottom&&At(f,f.late).Bottom==f.work.Top,"so a faixa de atraso");f.alert.Set("Posições sem monitoramento","Religar saídas");f.late.Set(null,"Ver fontes");Application.DoEvents();Check(!f.late.Visible&&At(f,f.alert).Top==At(f,f.header).Bottom&&At(f,f.alert).Bottom==f.work.Top,"so a faixa das posicoes");f.alert.Set(null,"Religar saídas");Application.DoEvents();Check(f.work.Top==f.header.Bottom,"sem faixa a tela comeca no cabecalho");
   DiagnosticsLog.Api("api.dexscreener.com","/latest/dex/tokens","","HTTP OK / JSON",182,900,false);set(true,true);
  }
  // Decisions and positions at the foot of every page: closed at first, only reading, with every active agent book.
  static void DockTest(MainForm f){
   Check(!f.DockOpen&&!f.dock.Visible,"painel inferior comeca recolhido");string books=State(f);int all=f.ActiveBookNames().Sum(key=>f.books[key].Positions.Count),events=f.events.Count;f.autoScan.Checked=true;
   foreach(var page in HeaderBar.Pages){
    f.Go(page);f.dockPages.Index=0;Check(Press(f,Keys.Control|Keys.J)&&f.DockOpen&&f.dock.Visible&&f.dockEvents.Visible,"Ctrl+J abre as decisoes em "+page);Application.DoEvents();Check(f.work.Bottom==At(f,f.dock).Top&&At(f,f.dock).Bottom==At(f,f.bar).Top&&At(f,f.bar).Bottom==f.ClientSize.Height,"painel inferior entre a tela e o rodape em "+page);Fits(f,"painel inferior "+page);
    f.ToggleDock(1);Check(f.DockOpen&&f.dockGrid.Rows.Count==all&&all>0,"posicoes de todas as carteiras ativas em "+page+": "+f.dockGrid.Rows.Count);foreach(DataGridViewRow r in f.dockGrid.Rows){var p=(Position)r.Tag;Check(f.ActiveBookNames().Any(key=>f.books[key].Positions.Contains(p)),"somente livros ativos");Check(Convert.ToString(r.Cells[1].Value)==Names.Label(f.books.First(b=>b.Value.Positions.Contains(p)).Key),"carteira da posicao no painel");}
    f.ToggleDock(1);Check(!f.DockOpen&&!f.dock.Visible&&f.work.Bottom==At(f,f.bar).Top,"o mesmo comando recolhe em "+page);}
   Check(State(f)==books&&f.events.Count==events,"painel inferior so le");f.ToggleDock(1);int stops=f.stops;Check(Press(f,Keys.F12)&&f.stops==stops+1,"F12 com o painel inferior aberto");f.RestoreExits();Check(!f.Status().Label.StartsWith("Emerg"),"religar saidas apaga a marca de emergencia");f.ToggleDock(1);
  }
  // Narrow window: the panel of the token goes over the lists and never takes their width.
  static void PanelTest(MainForm f){
   Resize(f,1920,768);f.Prefs.InspectorOpen=true;f.Go("Pulse");f.TableMode(false);Application.DoEvents();Check(f.work.Shown(f.inspector)&&f.host.Right<=f.inspector.Left,"painel ao lado em 1920");
   foreach(double wide in new[]{1366,1080,1499}){
    Resize(f,(int)wide,768);foreach(var page in new[]{"Pulse","Descobrir"}){
     f.Go(page);if(f.PanelOn)f.ToggleInspector(false);Application.DoEvents();var widths=f.pulseColumns.Select(c=>c.Width).ToArray();Check(!f.inspector.Visible&&f.host.Width==f.work.Width,"painel fechado deixa a tela inteira em "+wide+" "+page);
     f.Pick(f.shownViews[0]);Application.DoEvents();Check(f.inspector.Visible&&f.inspector.Right==f.work.Width&&f.host.Width==f.work.Width&&f.pulseColumns.Select(c=>c.Width).SequenceEqual(widths),"painel por cima sem estreitar as listas em "+wide+" "+page);Check(f.inspector.Top==All(f.pages[page]).OfType<PageBar>().First().Bottom&&f.inspector.Bottom==f.work.Height,"painel abaixo da barra da tela em "+wide+" "+page);Check(f.work.Controls.GetChildIndex(f.inspector)<f.work.Controls.GetChildIndex(f.host),"painel na frente");
     Check(Press(f,Keys.Escape)&&!f.inspector.Visible&&f.Prefs.InspectorOpen,"Esc recolhe sem mudar a preferencia em "+wide+" "+page);}
    f.Go("Investigador");Application.DoEvents();Check(f.inspector.Visible&&f.host.Right<=f.inspector.Left,"no Investigador o painel fica ao lado em "+wide);}
   Resize(f,1920,768);f.Go("Pulse");f.PanelPreference(false);Resize(f,1366,768);f.Pick(f.shownViews[0]);Check(!f.PanelOn,"preferencia desligada: escolher um token nao abre o painel");f.PanelPreference(true);
  }
  // The five sources are all in sight, and the one that fails comes first.
  static void SourcesPageTest(){
   DiagnosticsLog.Api("api.geckoterminal.com","/ohlcv","","HTTP 429",95,0,true);foreach(var s in new[]{new{H=768,D=1.0},new{H=690,D=1.0},new{H=677,D=1.25}})using(var f=Window(1366,s.H,s.D,20)){f.Show();f.Go("Diagnósticos",0);Application.DoEvents();f.Refresh();var g=f.sourceGrid;Check(g.RowCount>=5&&g.DisplayedRowCount(false)>=5,"cinco fontes a vista em "+s.H+" a "+s.D+": "+g.DisplayedRowCount(false));
     var last=g.GetRowDisplayRectangle(4,false);Check(g.PointToScreen(new Point(0,last.Bottom)).Y<=f.bar.PointToScreen(Point.Empty).Y,"quinta fonte acima do rodape em "+s.H+" a "+s.D);var bad=f.Sources().Where(x=>x.Failing).Select(x=>x.Name).ToArray();Check(bad.Length>0&&bad.Contains(Convert.ToString(g.Rows[0].Cells[0].Value)),"fonte com falha vem primeiro: "+g.Rows[0].Cells[0].Value);f.closing=true;}
   Theme.Scale=1;
  }
  // A total that is unknown, or that counts a pending position as zero, says so beside the number.
  static void EquityNoteTest(){
   using(var f=Window(1366,768,1,20)){f.Show();f.Go("Portfólio",0);Func<string> note=()=>f.bookFigures.NoteOf("Patrimônio");Check(note()==null,"patrimonio conhecido nao tem aviso: "+note());var p=f.book.Positions[0];var t=f.tokens[p.Address].Copy();t.Seen=DateTime.UtcNow.AddHours(-1);f.tokens[p.Address]=t;f.trackedQuotes.Clear();f.RenderBook();Check(!f.Wallet(f.BookName()).Equity.HasValue&&note()=="posição sem preço","aviso de posicao sem preco: "+note());
    f.DemoCase();f.RenderBook();var w=f.Wallet(f.BookName());Check(w.PendingCount>0&&note()==(w.Equity.HasValue?"pendência em zero":"posição sem preço"),"aviso de pendencia: "+note());f.closing=true;}
  }
  // The window as Windows shows it: frame, title, icon and taskbar, on the whole screen, at the scale read from Windows. Same fictitious data.
  public static void RealWindow(string folder){
   System.IO.Directory.CreateDirectory(folder);var screen=Screen.PrimaryScreen;string size=screen.Bounds.Width+"x"+screen.Bounds.Height+"-"+Math.Round(Theme.Scale*100);Console.WriteLine("tela "+size+", escala lida do Windows "+Theme.Scale);
   using(var f=Window(1000,600,Theme.Scale,90)){
    f.MaximumSize=Size.Empty;f.FormBorderStyle=FormBorderStyle.Sizable;f.Text=Brand.Name+"  "+BuildLabel+"  DEMONSTRAÇÃO, dados fictícios";f.Icon=AppIcon();f.Show();f.Location=new Point(0,0);f.WindowState=FormWindowState.Maximized;f.TopMost=true;f.Activate();
    foreach(var page in HeaderBar.Pages){f.Go(page);f.Refresh();for(int i=0;i<30;i++){Application.DoEvents();System.Threading.Thread.Sleep(20);}
     using(var b=new Bitmap(screen.Bounds.Width,screen.Bounds.Height)){using(var g=Graphics.FromImage(b))g.CopyFromScreen(screen.Bounds.Location,Point.Empty,screen.Bounds.Size);b.Save(System.IO.Path.Combine(folder,"janela-"+Names.Plain(page).ToLowerInvariant()+"-"+size+".png"),System.Drawing.Imaging.ImageFormat.Png);}}
    f.closing=true;}
  }
  public static void Zikao(){
   BrandTest();TipTest();EmptyTest();using(var f=Window(1366,768,1,60)){f.Show();NavigationTest(f);PaintTest(f);ClickTest(f);StopTest(f);PauseTest(f);LateTest(f);DockTest(f);PanelTest(f);ResizeTest(f);f.closing=true;}OneBarTest();SourcesBarTest();SourcesPageTest();EquityNoteTest();
  }
 }
}
