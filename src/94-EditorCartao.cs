using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Preview of the card. It is the same drawing that will be exported. Dragging moves the result; the PAPER MODE strip cannot be moved.
 public sealed class CardView:Surface {
  public CardData Data;public CardStyle Style;public Image Token;public Image Picture;public Bitmap[] Clip=new Bitmap[0];public int Frame;public Action Moved;
  Bitmap ready;bool stale=true;Rectangle at;Point grab;double startX,startY;bool dragging;
  public CardView(){Dock=DockStyle.Fill;BackColor=Theme.Over;AccessibleName="Pré-visualização do cartão";}
  public void Refresh(bool all){stale=true;Invalidate();}
  internal Rectangle Fit(){var c=Style.Canvas;int pad=Theme.S(4);double k=Math.Min((double)(Width-2*pad)/c.Width,(double)(Height-2*pad)/c.Height);int w=Math.Max(2,(int)(c.Width*k)),h=Math.Max(2,(int)(c.Height*k));return new Rectangle((Width-w)/2,(Height-h)/2,w,h);}
  protected override void Render(Graphics g){
   if(Data==null||Width<Theme.S(60)||Height<Theme.S(60))return;var box=Fit();if(box!=at)stale=true;at=box;
   if(stale){if(ready!=null)ready.Dispose();ready=CardArt.Draw(Data,Style,Clip.Length>0?Clip[Frame%Clip.Length]:Picture,Token,(double)at.Width/Style.Canvas.Width);stale=false;}
   // Round corners only on the screen. The file is a whole rectangle.
   var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;using(var b=new TextureBrush(ready,WrapMode.Clamp))using(var p=Draw.Round(at,Theme.S(10))){b.TranslateTransform(at.X,at.Y);g.FillPath(b,p);}g.SmoothingMode=old;
  }
  RectangleF Block(){var r=CardArt.Block(at.Size,Data,Style);r.Offset(at.X,at.Y);return r;}
  double PlaceX{get{return Style.IsClassic?Style.X:Style.Side;}set{if(Style.IsClassic)Style.X=value;else Style.Side=value;}}
  double PlaceY{get{return Style.IsClassic?Style.Y:Style.Height;}set{if(Style.IsClassic)Style.Y=value;else Style.Height=value;}}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&Data!=null&&Block().Contains(e.Location)){dragging=true;grab=e.Location;startX=PlaceX;startY=PlaceY;}}
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);if(Data==null)return;if(!dragging){Cursor=Block().Contains(e.Location)?Cursors.SizeAll:Cursors.Default;return;}
   // Space left for the block, measured from its two ends. In the model of ZIKAO the side is one of three alignments.
   var s=Style.Copy();s.X=s.Y=s.Height=0;var a=CardArt.Block(at.Size,Data,s);s.X=s.Y=s.Height=1;var b=CardArt.Block(at.Size,Data,s);float rx=b.X-a.X,ry=b.Y-a.Y;Func<double,double> In=v=>Math.Max(0,Math.Min(1,v));
   if(!Style.IsClassic)PlaceX=Math.Round(In(startX+(e.X-grab.X)/(at.Width*.5))*2)/2;else if(rx>1)PlaceX=In(startX+(e.X-grab.X)/rx);if(ry>1)PlaceY=In(startY+(e.Y-grab.Y)/ry);Refresh(true);if(Moved!=null)Moved();
  }
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;}
  protected override void Dispose(bool all){if(all&&ready!=null){ready.Dispose();ready=null;}base.Dispose(all);}
 }

 // Nine places for the result, drawn here because Windows has no such control.
 sealed class PlacePad:Surface {
  readonly CardStyle style;readonly Action changed;public PlacePad(CardStyle s,Action done){style=s;changed=done;BackColor=Theme.Over;Size=new Size(Theme.S(102),Theme.S(66));AccessibleName="Posição do resultado";}
  protected override void Render(Graphics g){for(int i=0;i<9;i++){double x=i%3/2.0,y=i/3/2.0;var box=new Rectangle(Theme.S(i%3*34),Theme.S(i/3*22),Theme.S(30),Theme.S(18));bool on=Math.Abs((style.IsClassic?style.X:style.Side)-x)<.05&&Math.Abs((style.IsClassic?style.Y:style.Height)-y)<.05;Draw.Box(g,box,on?Theme.Soft:Hot("p"+i)?Theme.Hover:Theme.BgAlt,on?Theme.Gold:Theme.Border,5);Hit(box,"p"+i,()=>{if(style.IsClassic){style.X=x;style.Y=y;}else{style.Side=x;style.Height=y;}changed();});}}
 }
 // The four palettes, each one with its own tones, and the one of the person when it exists.
 sealed class PaletteRow:Surface {
  readonly CardStyle style;readonly Action changed;public PaletteRow(CardStyle s,Action done){style=s;changed=done;Size=new Size(Theme.S(292),Theme.S(34));AccessibleName="Tema de cor";}
  protected override void Render(Graphics g){
   int n=CardStyle.Palettes.Length+(style.Tone0!=null&&style.Palette==CardStyle.Own?1:0);for(int i=0;i<n;i++){
    string key=i<4?CardStyle.Palettes[i]:CardStyle.Own;var tones=i<4?CardStyle.TonesOf(key):style.Tones;bool on=style.Palette==key;var box=new Rectangle(Theme.S(i*56),0,Theme.S(52),Theme.S(34));var inner=new Rectangle(box.X+1,box.Y+1,box.Width-3,box.Height-3);var old=g.SmoothingMode;
    using(var clip=Draw.Round(inner,Theme.S(8)))using(var b=new Bitmap(inner.Width+1,inner.Height+1)){using(var c=Graphics.FromImage(b))for(int k=0;k<4;k++)using(var fill=new SolidBrush(CardStyle.Read(tones[k])))c.FillRectangle(fill,b.Width*k/4,0,b.Width/4+1,b.Height);using(var fill=new TextureBrush(b)){fill.TranslateTransform(inner.X,inner.Y);g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(fill,clip);}g.DrawPath(Theme.Pen(on?Theme.Gold:Hot("t"+i)?Theme.Text2:Theme.BorderStrong,on?20:10),clip);}
    g.SmoothingMode=old;Hit(box,"t"+i,()=>{if(i<99&&key!=CardStyle.Own)style.Palette=key;changed();},i<4?CardStyle.PaletteNames[i]:CardStyle.Own);}
  }
 }
 // The colors of the model in use, one by one.
 sealed class ColorRow:Surface {
  static readonly string[] Old={"Lucro","Perda","Texto","Bloco","Fundo","Destaque"},Now={"Lucro","Perda","Texto","Topo","Onda 1","Onda 2","Onda 3"};readonly CardStyle style;readonly Action<int> pick;
  public ColorRow(CardStyle s,Action<int> choose){style=s;pick=choose;BackColor=Theme.Over;Size=new Size(Theme.S(296),Theme.S(44));AccessibleName="Cores";}
  static string[] Labels(CardStyle s){return s.IsClassic?Old:Now;}
  public static string Get(CardStyle s,int i){if(!s.IsClassic)return i==0?s.Win:i==1?s.Lose:i==2?s.Ink:s.Tones[i-3];return i==0?s.Gain:i==1?s.Loss:i==2?s.Text:i==3?s.Box:i==4?s.Back:s.Accent;}
  public static void Set(CardStyle s,int i,string v){if(!s.IsClassic){if(i==0)s.Win=v;else if(i==1)s.Lose=v;else if(i==2)s.Ink=v;else s.SetTone(i-3,v);return;}if(i==0)s.Gain=v;else if(i==1)s.Loss=v;else if(i==2)s.Text=v;else if(i==3)s.Box=v;else if(i==4)s.Back=v;else s.Accent=v;}
  protected override void Render(Graphics g){var names=Labels(style);int step=Theme.S(names.Length>6?42:49);for(int i=0;i<names.Length;i++){int n=i;var box=new Rectangle(i*step,0,step-Theme.S(5),Theme.S(24));Draw.Box(g,box,CardStyle.Read(Get(style,i)),Hot("c"+i)?Theme.Text:Theme.BorderStrong,6);Draw.Text(g,names[i],Theme.Ui(11),new Rectangle(box.X-Theme.S(3),Theme.S(27),box.Width+Theme.S(6),Theme.S(16)),Theme.Text2,1);Hit(new Rectangle(box.X,0,box.Width,Height),"c"+i,()=>pick(n),"Trocar a cor: "+names[i]);}}
 }
 // Title, close button and the place to drag the window, which has no bar of Windows.
 sealed class CardTitle:Surface {
  readonly Form window;Point grab;bool moving;public CardTitle(Form f){window=f;Dock=DockStyle.Top;Height=Theme.S(54);BackColor=Theme.Over;AccessibleName=f.Text;}
  protected override void Render(Graphics g){Draw.Text(g,window.Text,Theme.Ui(16,true),new Rectangle(Theme.S(22),0,Width-Theme.S(90),Height),Theme.Text);var box=new Rectangle(Width-Theme.S(46),(Height-Theme.S(30))/2,Theme.S(30),Theme.S(30));if(Hot("x"))Draw.Box(g,box,Theme.Pressed,null,8);Icons.Paint(g,"x",box.X+Theme.S(7),box.Y+Theme.S(7),16,Hot("x")?Theme.Text:Theme.Text2);Hit(box,"x",window.Close,"Fechar (Esc)");}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&DownId==null){moving=true;grab=e.Location;}}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(moving)window.Location=new Point(window.Left+e.X-grab.X,window.Top+e.Y-grab.Y);}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);moving=false;}
 }
 // The offer of the new look, for who already had one of their own.
 sealed class CardOffer:Surface {
  public CardOffer(Action apply){BackColor=Theme.Over;Size=new Size(Theme.S(296),Theme.S(104));AccessibleName="Aplicar o novo visual";var b=new ActionButton("Aplicar novo visual",apply,Tone.Primary);b.Location=new Point(Theme.S(14),Theme.S(58));Controls.Add(b);}
  protected override void Render(Graphics g){Draw.Box(g,ClientRectangle,Theme.Selected,Theme.Gold,10);Draw.Text(g,"Novo visual ZIKAO",Theme.Ui(13,true),new Rectangle(Theme.S(14),Theme.S(9),Width-Theme.S(28),Theme.S(20)),Theme.Text);Draw.Wrap(g,"Suas cores e opções ficam guardadas.",Theme.Ui(12),new Rectangle(Theme.S(14),Theme.S(31),Width-Theme.S(28),Theme.S(20)),Theme.Text2);foreach(Control c in Controls)c.BackColor=Theme.Selected;}
 }

 public sealed class CardEditor:Dialog {
  public readonly CardView View=new CardView();public readonly CardStyle Style;readonly CardBoard board;readonly Func<Bitmap> tokenPicture;readonly Action<CardStyle> keep;readonly Timer clock=new Timer{Interval=125};readonly FlowLayoutPanel options;readonly Panel side;CardData data;
  readonly ActionButton png,mp4,copy,more,change;readonly ActionButton[] formats,grounds,coins,models,lengths,spans;readonly Label state,file,length,coinText,formatName,step,same;readonly CheckBox mute=new CheckBox();readonly List<IDisposable> sources=new List<IDisposable>();readonly Toggle soundSwitch;readonly PlacePad places;readonly ColorRow colors;readonly PaletteRow palettes;
  readonly Control offer,themeHead,themeBox,framing,stepRow,advanced,stillBox,plate,classicTheme;string video;int waits,loading,asked;volatile bool running,cancel;bool closeAfter,open;
  const int SideWidth=340,Inner=296;
  public bool Busy{get{return running;}}
  public string Video{get{return video;}}
  public string Message{get{return state.Text;}}
  public string Length{get{return length.Text;}}
  public string CoinText{get{return coinText.Text;}}
  public bool Mute{get{return mute.Checked;}set{mute.Checked=value;}}
  internal CardBoard Totals{get{return board;}}
  public bool Advanced{get{return open;}set{open=value;Sync();}}
  public CardEditor(CardData d,CardStyle style,Func<Bitmap> token,Action<CardStyle> save):this(d,null,style,token,save){}
  internal CardEditor(CardBoard totals,CardStyle style,Action<CardStyle> save):this(totals.Card(),totals,style,null,save){}
  CardEditor(CardData d,CardBoard totals,CardStyle style,Func<Bitmap> token,Action<CardStyle> save):base("Cartão de PnL",1080,720){
   FormBorderStyle=FormBorderStyle.None;KeyPreview=true;Padding=new Padding(1);Round();board=totals;data=d.Copy();data.Rate=null;Style=style.Clean();tokenPicture=token;keep=save;View.Data=data;View.Style=Style;View.Moved=()=>places.Invalidate();
   options=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Theme.Over,Padding=Theme.Pad(8,0,12,12)};side=new Panel{Dock=DockStyle.Right,Width=Theme.S(SideWidth),AutoScroll=true,BackColor=Theme.Over};side.Controls.Add(options);Theme.DarkScroll(side);
   offer=new CardOffer(()=>{Style.Modernize();Changed();Tell("Novo visual aplicado. O anterior continua em Configurações avançadas.",Theme.Green);}){Margin=Theme.Pad(0,0,0,6)};options.Controls.Add(offer);
   if(board!=null){
    Head("Resultado de");var keys=board.Scopes;options.Controls.Add(Pick(keys.Select(board.Label).ToArray(),board.Label(board.Scope),null,Inner,v=>{board.Scope=keys.First(k=>board.Label(k)==v);if(board.Span=="Tela"&&board.Scope!=board.Home)board.Span="Geral";Reload();}));
    Head("Período");var names=CardBoard.Spans.Where(x=>x!="Tela"||board.Screen!=null).ToArray();spans=Segments(names,i=>{board.Span=names[i];if(board.OnScreen)board.Scope=board.Home;Reload();});
    var back=new ActionButton("",()=>{board.Step(-1);Reload();},Tone.Quiet,"chevron-left");var next=new ActionButton("",()=>{board.Step(1);Reload();},Tone.Quiet,"chevron-right");back.AccessibleName="Período anterior";next.AccessibleName="Próximo período";step=Text("");step.AutoSize=false;step.Size=new Size(Theme.S(Inner-80),Theme.S(34));step.TextAlign=ContentAlignment.MiddleCenter;step.Margin=new Padding(0);back.Margin=next.Margin=new Padding(0);var line=Row();line.Controls.AddRange(new Control[]{back,step,next});stepRow=line;same=Text("Mesmo período e filtros da página do Portfólio.");options.Controls.Add(same);
   }
   var title=Row();title.Margin=Theme.Pad(0,8,0,4);title.Controls.Add(Caption("Formato"));formatName=Caption("");formatName.ForeColor=Theme.Text3;title.Controls.Add(formatName);formats=Segments(new[]{"1080×1920","1080×1080","1920×1080"},i=>{Style.Format=CardStyle.Formats[i];Changed();});for(int i=0;i<3;i++)formats[i].AccessibleName=CardStyle.Formats[i]+", "+formats[i].Text;
   Head("Fundo");grounds=Segments(new[]{"Cor","Imagem","Vídeo"},Ground);var row=Row();row.Margin=Theme.Pad(0,6,0,0);file=Text("");file.AutoSize=false;file.AutoEllipsis=true;file.MaximumSize=Size.Empty;file.Size=new Size(Theme.S(Inner-92),Theme.S(34));file.TextAlign=ContentAlignment.MiddleLeft;file.Margin=new Padding(0);row.Controls.Add(file);change=new ActionButton("Trocar",()=>Choose(video!=null),Tone.Quiet);row.Controls.Add(change);
   var box=Group();framing=box;Put(box,Pick(CardStyle.Places,Style.Focus,"Parte visível",176,v=>Style.Focus=v),Number(Style.Dim,0,90,"% escuro",v=>Style.Dim=v));length=Text("");soundSwitch=new Toggle("Silenciar",mute);sources.Add(mute);options.Controls.Add(length);options.Controls.Add(soundSwitch);
   themeHead=Head("Tema de cor");palettes=new PaletteRow(Style,()=>Changed()){BackColor=Theme.Over};options.Controls.Add(palettes);themeBox=palettes;classicTheme=Pick(CardStyle.Looks,Style.Look,"Tema",Inner,v=>Style.Use(v));options.Controls.Add(classicTheme);
   Head("Privacidade");options.Controls.Add(Switch("Ocultar valores",Style.HideMoney,v=>Style.HideMoney=v));
   Head("Moeda");coins=Segments(CardRate.Codes,i=>{Style.Coin=CardRate.Codes[i];Currency();Changed();});coinText=Text("");coinText.Margin=Theme.Pad(0,6,0,2);options.Controls.Add(coinText);
   more=new ActionButton("Configurações avançadas",()=>Advanced=!open,Tone.Quiet,"sliders-horizontal"){Margin=Theme.Pad(0,12,0,0)};options.Controls.Add(more);
   // Everything that is not needed every time. Nothing that the card already did was left out.
   var deep=Group();advanced=deep;var main=deep;
   Head("Modelo",main);models=Segments(CardStyle.Models,i=>{if(i==0)Style.Modernize();else Style.Model=CardStyle.Classic;Changed();},main);
   Head("Posição do resultado",main);places=new PlacePad(Style,()=>Changed());var hint=Text("Ou arraste o resultado na prévia.");hint.MaximumSize=new Size(Theme.S(170),0);hint.Margin=Theme.Pad(10,16,0,0);Put(main,places,hint);
   Head("Conteúdo",main);bool one=board==null&&data.General==null;var all=new List<Control>();if(one){all.Add(Switch("Token",Style.ShowToken,v=>Style.ShowToken=v));all.Add(Switch("Contrato",Style.ShowAddress,v=>Style.ShowAddress=v));all.Add(Switch("Foto do token",Style.ShowPicture,v=>Style.ShowPicture=v));all.Add(Switch("Comprado",Style.ShowBought,v=>Style.ShowBought=v));all.Add(Switch("Vendido",Style.ShowSold,v=>Style.ShowSold=v));all.Add(Switch("Duração",Style.ShowDuration,v=>Style.ShowDuration=v));}
   all.Add(Switch(one?"Transações":"Operações",Style.ShowTrades,v=>Style.ShowTrades=v));all.Add(Switch(one?"Estratégia":"Filtros usados",Style.ShowStrategy,v=>Style.ShowStrategy=v));all.Add(Switch("Rede",Style.ShowNetwork,v=>Style.ShowNetwork=v));all.Add(Switch("Datas",Style.ShowDates,v=>Style.ShowDates=v));
   for(int i=0;i<all.Count;i+=2){foreach(var c in all.Skip(i).Take(2)){c.Width=Theme.S(Inner/2-2);c.Margin=new Padding(0);}Put(main,all.Skip(i).Take(2).ToArray());}
   Head("Cores",main);colors=new ColorRow(Style,PickColor){Margin=Theme.Pad(0,2,0,2)};main.Controls.Add(colors);
   var under=Group(main);plate=under;Head("Fundo atrás do resultado",under);Put(under,Number(Style.Plate,0,100,"%",v=>Style.Plate=v));
   var still=Group(main);stillBox=still;Head("Duração do MP4 sem vídeo",still);lengths=Segments(new[]{"5 s","10 s","15 s"},i=>{Style.Seconds=5*(i+1);Changed();},still);
   var bar=new Panel{Dock=DockStyle.Bottom,Height=Theme.S(60),BackColor=Theme.Over};state=Text("");state.AutoSize=false;state.AutoEllipsis=true;state.TextAlign=ContentAlignment.MiddleLeft;state.MaximumSize=Size.Empty;state.Margin=new Padding(0);
   copy=new ActionButton("Copiar",Copy,Tone.Quiet,"copy");png=new ActionButton("Salvar PNG",()=>Save(false),Tone.Primary,"download");mp4=new ActionButton("Exportar MP4",()=>{if(running){cancel=true;return;}Save(true);},Tone.Quiet,"play");bar.Controls.AddRange(new Control[]{state,copy,mp4,png});
   Action place=()=>{int x=bar.ClientSize.Width-Theme.S(20);foreach(var b in new[]{png,mp4,copy}){x-=b.Width;b.Location=new Point(x,Theme.S(12));x-=Theme.S(8);}state.SetBounds(Theme.S(22),0,Math.Max(0,x-Theme.S(30)),bar.Height-Theme.S(4));};bar.Resize+=delegate{place();};
   var left=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Over,Padding=Theme.Pad(18,0,10,0)};left.Controls.Add(View);Controls.Add(left);Controls.Add(side);Controls.Add(bar);Controls.Add(new CardTitle(this));place();clock.Tick+=delegate{Tick();};clock.Start();Tick();
   Currency();VideoFields(0,false,null);Sync();Notice();
  }
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.DrawRectangle(Theme.Pen(Theme.BorderStrong),0,0,Width-1,Height-1);}
  // Windows 11 rounds the window by itself. In the older ones the window gets a round shape.
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
  void Round(){
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return;bool own=false;Action shape=()=>{if(!own)return;using(var p=Draw.Round(new Rectangle(0,0,Width,Height),Theme.S(12))){var old=Region;Region=new Region(p);if(old!=null)old.Dispose();}};
   HandleCreated+=delegate{int round=2;try{own=DwmSetWindowAttribute(Handle,33,ref round,4)!=0;}catch(Exception){own=true;}shape();};SizeChanged+=delegate{shape();};
  }
  // As large as the window of the program lets it be, and never larger than the screen.
  protected override void OnLoad(EventArgs e){
   var area=Screen.FromControl(Owner??(Control)this).WorkingArea;int w=ClientSize.Width,h=ClientSize.Height;if(Owner!=null){h=Math.Max(h,Math.Min(Theme.S(900),(int)(Owner.ClientSize.Height*.88)));w=Math.Max(w,Math.Min(Theme.S(1240),(int)(h*1.42)));}ClientSize=new Size(Math.Min(w,area.Width-Theme.S(12)),Math.Min(h,area.Height-Theme.S(12)));
   base.OnLoad(e);if(Owner!=null){var o=Owner.Bounds;Location=new Point(Math.Max(area.X,Math.Min(o.X+(o.Width-Width)/2,area.Right-Width)),Math.Max(area.Y,Math.Min(o.Y+(o.Height-Height)/2,area.Bottom-Height)));}if(!string.IsNullOrEmpty(Style.Background))Open(Style.Background);
  }
  // Over a video the length is its own, with fractions, and the sound is its own unless silenced.
  void VideoFields(double seconds,bool sound,string fault){
   bool film=video!=null;length.Visible=film;soundSwitch.Visible=film&&(sound||fault!=null);if(!film)return;
   length.Text="Duração automática: "+Seconds(seconds)+". "+(fault!=null?fault:sound?"O MP4 sai com o áudio original.":"Este vídeo não tem áudio.");
  }
  public static string Seconds(double seconds){return seconds>0?seconds.ToString("0.0##",System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))+" s":"a do vídeo";}
  // What is on and what is visible, from the style. The one place that decides it.
  void Sync(){
   options.SuspendLayout();bool filled=Style.Background!=null&&(video!=null||View.Picture!=null);offer.Visible=Style.IsClassic;On(formats,Array.IndexOf(CardStyle.Formats,Style.Format));formatName.Text=Style.Format;On(grounds,!filled?0:video!=null?2:1);On(coins,Array.IndexOf(CardRate.Codes,Style.Coin));On(models,Style.IsClassic?1:0);On(lengths,Style.Seconds/5-1);
   file.Parent.Visible=framing.Visible=filled;themeBox.Visible=!Style.IsClassic;classicTheme.Visible=Style.IsClassic;plate.Visible=filled||Style.IsClassic;stillBox.Visible=video==null;advanced.Visible=open;more.Set(open?"Fechar avançadas":"Configurações avançadas",Tone.Quiet,open?"chevron-up":"sliders-horizontal");more.Fit();
   if(board!=null){var names=CardBoard.Spans.Where(x=>x!="Tela"||board.Screen!=null).ToArray();On(spans,Array.IndexOf(names,board.Span));stepRow.Visible=board.Steps;step.Text=board.Days;stepRow.Controls[2].Enabled=board.HasNext;same.Visible=board.OnScreen;if(scope!=null&&Convert.ToString(scope.SelectedItem)!=board.Label(board.Scope)){filling=true;scope.SelectedItem=board.Label(board.Scope);filling=false;}}
   options.ResumeLayout(true);foreach(Control c in new Control[]{palettes,places,colors})c.Invalidate();
  }
  static void On(ActionButton[] all,int n){for(int i=0;i<all.Length;i++){all[i].On=i==n;all[i].Invalidate();}}
  // Other totals, from the same reading made at the click.
  void Reload(){data=board.Card();View.Data=data;Currency();Changed();Notice();}
  // The rate of the moment of the result. Until it arrives, and when it cannot be proven, the card stays in dollars and says so here.
  void Currency(){
   int turn=++asked;data.Rate=null;string code=Style.Coin;var when=data.Moment;if(code=="USD"){Coin("US$ é a moeda do registro.",Theme.Text2);return;}Coin("Buscando a cotação…",Theme.Text2);
   System.Threading.ThreadPool.QueueUserWorkItem(delegate{CardRate r=null;string fault=null;try{r=CardRates.Get(code,when);}catch(Exception e){fault=e.Message;}Post(()=>{if(turn!=asked||IsDisposed)return;if(r==null){Coin("Sem cotação verificável: "+fault+" O cartão continua em US$.",Theme.Amber);return;}data.Rate=r;Coin(r.Words+". O registro continua em US$.",Theme.Text2);Changed();});});
  }
  void Coin(string text,Color c){coinText.Text=text;coinText.ForeColor=c;}
  void Ground(int i){
   if(i==0){if(Style.Background==null)return;Style.Background=null;SetBackground(null,null,new Bitmap[0]);Notice();return;}string last=i==2?Style.LastVideo:Style.LastPicture;if((video!=null)==(i==2)&&Style.Background!=null){Choose(i==2);return;}if(!string.IsNullOrEmpty(last)&&File.Exists(last))Open(last);else Choose(i==2);
  }
  string Ready(){return "Os números vêm do registro. O selo de simulação não sai.";}
  void Notice(){
   string bad=data.General!=null?(data.Net.HasValue?null:"Há valor sem confirmação: o total sai como ND."):data.Net.HasValue?null:data.Open?"Sem preço confirmado agora: o resultado sai como ND.":"O histórico não tem o resultado desta posição.";Tell(bad??Ready(),bad==null?Theme.Text2:Theme.Amber);
  }
  Label Caption(string text){return new Label{Text=text,AutoSize=true,UseMnemonic=false,Font=Theme.Ui(12),ForeColor=Theme.Text2,Margin=Theme.Pad(0,0,4,0)};}
  Control Head(string text,FlowLayoutPanel where=null){var l=Caption(text);l.Margin=Theme.Pad(0,10,0,5);(where??options).Controls.Add(l);return l;}
  FlowLayoutPanel Group(FlowLayoutPanel where=null){var p=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,Margin=new Padding(0),BackColor=Theme.Over};(where??options).Controls.Add(p);return p;}
  static void Put(FlowLayoutPanel where,params Control[] items){var p=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,Margin=new Padding(0),BackColor=Theme.Over};p.Controls.AddRange(items);where.Controls.Add(p);}
  FlowLayoutPanel Row(){var p=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,Margin=new Padding(0),BackColor=Theme.Over};options.Controls.Add(p);return p;}
  ActionButton[] Segments(string[] names,Action<int> pick,FlowLayoutPanel where=null){var all=new ActionButton[names.Length];for(int i=0;i<names.Length;i++){int n=i;all[i]=new ActionButton(names[i],()=>{pick(n);Sync();});}var bar=new SegmentBar(all){Margin=new Padding(0)};(where??options).Controls.Add(bar);return all;}
  static Label Text(string text){return new Label{Text=text,AutoSize=true,UseMnemonic=false,Font=Theme.Ui(12),ForeColor=Theme.Text2,Margin=Theme.Pad(0,3,0,3),MaximumSize=new Size(Theme.S(Inner),0)};}
  ComboBox scope;bool filling;
  Control Pick(string[] names,string now,string label,int width,Action<string> set){var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(names);c.SelectedItem=now;c.SelectedIndexChanged+=delegate{if(filling)return;set(Convert.ToString(c.SelectedItem));Changed();};sources.Add(c);if(label==null)scope=c;return new Picker(c,width,label){Margin=Theme.Pad(0,0,6,0)};}
  Control Number(double now,int min,int max,string unit,Action<double> set){var n=new NumericUpDown{Minimum=min,Maximum=max,Value=(decimal)Math.Round(now)};n.ValueChanged+=delegate{set((double)n.Value);Changed();};sources.Add(n);return new NumberField(n,112,unit);}
  Control Switch(string text,bool now,Action<bool> set){var c=new CheckBox{Checked=now};c.CheckedChanged+=delegate{set(c.Checked);Changed();};sources.Add(c);return new Toggle(text,c);}
  void Changed(){Sync();View.Refresh(true);}
  void Tell(string text,Color c){state.Text=text;state.ForeColor=c;}
  void Tick(){
   // The picture of the token may still be downloading. Copied, because the cache may drop the original.
   if(View.Token==null&&waits<80&&waits++%4==0){var t=tokenPicture==null?null:tokenPicture();if(t!=null){View.Token=new Bitmap(t);View.Refresh(true);}}if(View.Clip.Length>1&&!running){View.Frame++;View.Refresh(true);}
  }
  void PickColor(int i){using(var c=new ColorDialog{FullOpen=true,Color=CardStyle.Read(ColorRow.Get(Style,i))})if(c.ShowDialog(this)==DialogResult.OK){ColorRow.Set(Style,i,CardStyle.Write(c.Color));Changed();}}
  void Choose(bool film){var kinds=film?CardArt.Videos:CardArt.Pictures;using(var f=new OpenFileDialog{Title=film?"Vídeo de fundo":"Imagem de fundo",Filter=(film?"Vídeos|":"Imagens|")+string.Join(";",kinds.Select(x=>"*"+x))+"|Todos os arquivos|*.*"})if(f.ShowDialog(this)==DialogResult.OK)Open(f.FileName);}
  // Reading happens outside the interface thread. Only the last choice counts.
  public void Open(string path){
   int turn=++loading;Tell("Abrindo "+Path.GetFileName(path)+"…",Theme.Text2);
   System.Threading.ThreadPool.QueueUserWorkItem(delegate{
    Bitmap picture=null;var clip=new Bitmap[0];string fault=null,soundFault=null;double seconds=0;bool sound=false;try{if(!File.Exists(path))throw new FileNotFoundException("O arquivo de fundo não existe mais.");if(CardArt.IsVideo(path)){clip=CardArt.Sample(path,5,8,640,out seconds);try{sound=CardArt.HasSound(path);}catch(Exception e){soundFault=e.Message;}}else picture=CardArt.Load(path);}catch(Exception e){fault=e.Message;}
    Post(()=>{if(turn!=loading||IsDisposed){Drop(picture,clip);return;}if(fault!=null){Style.Background=null;SetBackground(null,null,clip);Tell(fault,Theme.Red);return;}Style.Background=path;if(clip.Length>0)Style.LastVideo=path;else Style.LastPicture=path;SetBackground(path,picture,clip);VideoFields(seconds,sound,soundFault);Notice();},()=>Drop(picture,clip));
   });
  }
  static void Drop(Bitmap picture,Bitmap[] clip){if(picture!=null)picture.Dispose();foreach(var b in clip)b.Dispose();}
  void SetBackground(string path,Bitmap picture,Bitmap[] clip){var oldPicture=View.Picture as Bitmap;var oldClip=View.Clip;View.Picture=picture;View.Clip=clip;View.Frame=0;video=clip.Length>0?path:null;if(video==null)VideoFields(0,false,null);Drop(oldPicture,oldClip);file.Text=path==null?"":Path.GetFileName(path);loading++;Changed();}
  void Post(Action act,Action lost=null){try{if(IsHandleCreated&&!IsDisposed){BeginInvoke(act);return;}}catch(InvalidOperationException){}if(lost!=null)lost();}
  void Copy(){using(var b=CardArt.Draw(data,Style,View.Clip.Length>0?View.Clip[0]:View.Picture,View.Token))Clipboard.SetImage(b);Tell("Imagem copiada.",Theme.Green);}
  void Save(bool film){
   using(var f=new SaveFileDialog{Filter=film?"Vídeo MP4|*.mp4":"Imagem PNG|*.png",FileName=data.FileName+(film?".mp4":".png"),DefaultExt=film?"mp4":"png",AddExtension=true}){if(f.ShowDialog(this)!=DialogResult.OK)return;if(film)Film(f.FileName,null);else Png(f.FileName);}
  }
  public void Png(string path){try{CardArt.SavePng(path,data,Style,Still(),View.Token);Tell("Salvo: "+Path.GetFileName(path),Theme.Green);}catch(Exception e){Tell("Não foi possível salvar: "+e.Message,Theme.Red);}}
  // For a PNG over a video, the frame on the screen, already reduced.
  Image Still(){return View.Clip.Length>0?View.Clip[View.Frame%View.Clip.Length]:View.Picture;}
  // The export works on copies, so the screen stays free. Cancel, failure and closing leave no partial file.
  public void Film(string path,Action done){
   if(running)return;running=true;cancel=false;side.Enabled=png.Enabled=copy.Enabled=false;mp4.Set("Cancelar",Tone.Danger,"x");Tell("Exportando 0%",Theme.Text2);var style=Style.Copy();var card=data.Copy();string source=video;bool silent=mute.Checked;Bitmap picture=View.Picture==null?null:new Bitmap(View.Picture),token=View.Token==null?null:new Bitmap(View.Token);int shown=0;
   System.Threading.ThreadPool.QueueUserWorkItem(delegate{
    string fault=null;bool stopped=false;try{CardArt.SaveVideo(path,card,style,source,picture,token,p=>{int now=(int)(p*100);if(now!=shown){shown=now;Post(()=>{if(running)Tell("Exportando "+now+"%",Theme.Text2);});}return !cancel;},silent);}catch(OperationCanceledException){stopped=true;}catch(Exception e){fault=e.Message;}
    if(picture!=null)picture.Dispose();if(token!=null)token.Dispose();
    Post(()=>{running=false;side.Enabled=png.Enabled=copy.Enabled=true;mp4.Set("Exportar MP4",Tone.Quiet,"play");if(stopped)Tell("Exportação cancelada. Nenhum arquivo foi gravado.",Theme.Amber);else if(fault!=null)Tell(fault,Theme.Red);else Tell("Salvo: "+Path.GetFileName(path),Theme.Green);if(done!=null)done();if(closeAfter)Close();},()=>running=false);
   });
  }
  protected override void OnFormClosing(FormClosingEventArgs e){if(running){cancel=closeAfter=true;e.Cancel=true;Tell("Cancelando…",Theme.Text2);}else if(keep!=null)try{keep(Style);}catch(Exception){}base.OnFormClosing(e);}
  protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,k);}
  protected override void Dispose(bool all){if(all){cancel=true;loading++;clock.Dispose();Drop(View.Picture as Bitmap,View.Clip);View.Picture=null;View.Clip=new Bitmap[0];if(View.Token!=null){View.Token.Dispose();View.Token=null;}foreach(var s in sources)s.Dispose();}base.Dispose(all);}
 }

 // It stays enabled: Windows refuses to show a window that is not. It never takes the focus, and the editor is modal, so a click on it does nothing.
 sealed class CardVeil:Form {
  public CardVeil(Form owner){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;BackColor=Theme.Bg;Opacity=.66;Bounds=owner.RectangleToScreen(owner.ClientRectangle);}
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x00000080;return p;}}
 }

 public partial class MainForm {
  // ---- Share a result. The style lives in its own file: a broken one only brings back the default look.
  string CardPath(){return Path.Combine(folder,"cartao-pnl-v1.json");}
  internal CardStyle LoadCard(){try{if(File.Exists(CardPath()))return (js.Deserialize<CardStyle>(File.ReadAllText(CardPath()))??CardStyle.First()).Clean();}catch(Exception e){Log("Estilo do cartão ilegível: "+e.Message+". O padrão foi usado.");}return CardStyle.First();}
  internal void KeepCard(CardStyle s){try{if(Directory.Exists(folder))Atomic(CardPath(),js.Serialize(s));}catch(Exception e){Log("Estilo do cartão não gravado: "+e.Message);}}
  void ShareKey(string key){Share(Positions().FirstOrDefault(p=>p.Key==key));}
  void ShareTrade(Trade t){if(t!=null)Share(Positions().FirstOrDefault(p=>p.Trades.Contains(t)));}
  void SharePosition(Position live){Share(live==null?null:Positions().FirstOrDefault(p=>p.Live==live));}
  internal CardData Card(LedgerPosition p){double? exit=null;if(p.Open){var t=PositionQuote(p.Live);if(Timely(t,15)&&Priced(t))exit=NetSell(p.Live,t,1);}var d=CardData.Of(p,exit,BookName(),DateTime.UtcNow);Token known;if(p.Address!=null&&tokens.TryGetValue(p.Address,out known))d.Name=known.Name;return d;}
  internal CardEditor Editor(LedgerPosition p){Token t;string image=p.Address!=null&&tokens.TryGetValue(p.Address,out t)?t.Image:null;return new CardEditor(Card(p),LoadCard(),()=>images==null||image==null?null:images.Get(image),KeepCard);}
  void Share(LedgerPosition p){if(p==null){Notify("Selecione uma posição que tenha registro no histórico.","info",Theme.Cyan,false);return;}using(var f=Editor(p))ShowCard(f);}
  // The program stays visible and dark behind the editor.
  void ShowCard(CardEditor f){using(var v=new CardVeil(this)){if(Visible)v.Show(this);f.ShowDialog(this);}}
 }
}
