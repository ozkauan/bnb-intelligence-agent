using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Preview of the card. Dragging moves the block of the result; the PAPER MODE strip cannot be moved.
 public sealed class CardView:Surface {
  public CardData Data;public CardStyle Style;public Image Token;public Image Picture;public Bitmap[] Clip=new Bitmap[0];public int Frame;public Action Moved;
  Bitmap ready;bool stale=true;Rectangle at;Point grab;double startX,startY;bool dragging;
  public CardView(){Dock=DockStyle.Fill;BackColor=Theme.Bg;AccessibleName="Pré-visualização do cartão";}
  public void Refresh(bool all){stale=true;Invalidate();}
  Rectangle Fit(){var c=Style.Canvas;int pad=Theme.S(16);double k=Math.Min((double)(Width-2*pad)/c.Width,(double)(Height-2*pad)/c.Height);int w=Math.Max(2,(int)(c.Width*k)),h=Math.Max(2,(int)(c.Height*k));return new Rectangle((Width-w)/2,(Height-h)/2,w,h);}
  protected override void Render(Graphics g){
   if(Data==null||Width<Theme.S(60)||Height<Theme.S(60))return;var box=Fit();if(box!=at)stale=true;at=box;
   if(stale){if(ready!=null)ready.Dispose();ready=CardArt.Draw(Data,Style,Clip.Length>0?Clip[Frame%Clip.Length]:Picture,Token,(double)at.Width/Style.Canvas.Width);stale=false;}
   g.DrawImageUnscaled(ready,at.X,at.Y);g.DrawRectangle(Theme.Pen(Theme.BorderStrong),at.X-1,at.Y-1,at.Width+1,at.Height+1);
  }
  RectangleF Block(){var r=CardArt.Block(at.Size,Data,Style);r.Offset(at.X,at.Y);return r;}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&Data!=null&&Block().Contains(e.Location)){dragging=true;grab=e.Location;startX=Style.X;startY=Style.Y;}}
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);if(Data==null)return;if(!dragging){Cursor=Block().Contains(e.Location)?Cursors.SizeAll:Cursors.Default;return;}
   // Space left for the block, measured from its two ends.
   var s=Style.Copy();s.X=s.Y=0;var a=CardArt.Block(at.Size,Data,s);s.X=s.Y=1;var b=CardArt.Block(at.Size,Data,s);float rx=b.X-a.X,ry=b.Y-a.Y;
   if(rx>1)Style.X=Math.Max(0,Math.Min(1,startX+(e.X-grab.X)/rx));if(ry>1)Style.Y=Math.Max(0,Math.Min(1,startY+(e.Y-grab.Y)/ry));Refresh(true);if(Moved!=null)Moved();
  }
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;}
  protected override void Dispose(bool all){if(all&&ready!=null){ready.Dispose();ready=null;}base.Dispose(all);}
 }

 // Nine places for the block and six colors, both drawn here because Windows has no such control.
 sealed class PlacePad:Surface {
  readonly CardStyle style;readonly Action changed;public PlacePad(CardStyle s,Action done){style=s;changed=done;Size=new Size(Theme.S(102),Theme.S(66));AccessibleName="Posição do bloco";}
  protected override void Render(Graphics g){for(int i=0;i<9;i++){double x=i%3/2.0,y=i/3/2.0;var box=new Rectangle(Theme.S(i%3*34),Theme.S(i/3*22),Theme.S(30),Theme.S(18));bool on=Math.Abs(style.X-x)<.05&&Math.Abs(style.Y-y)<.05;Draw.Box(g,box,on?Theme.Mix(Theme.Gold,Theme.Panel,.3):Hot("p"+i)?Theme.Hover:Theme.BgAlt,on?Theme.Gold:Theme.Border,3);Hit(box,"p"+i,()=>{style.X=x;style.Y=y;changed();});}}
 }
 sealed class ColorRow:Surface {
  static readonly string[] Labels={"Lucro","Perda","Texto","Bloco","Fundo","Destaque"};readonly CardStyle style;readonly Action<int> pick;
  public ColorRow(CardStyle s,Action<int> choose){style=s;pick=choose;Size=new Size(Theme.S(312),Theme.S(46));AccessibleName="Cores";}
  public static string Get(CardStyle s,int i){return i==0?s.Gain:i==1?s.Loss:i==2?s.Text:i==3?s.Box:i==4?s.Back:s.Accent;}
  public static void Set(CardStyle s,int i,string v){if(i==0)s.Gain=v;else if(i==1)s.Loss=v;else if(i==2)s.Text=v;else if(i==3)s.Box=v;else if(i==4)s.Back=v;else s.Accent=v;}
  protected override void Render(Graphics g){for(int i=0;i<6;i++){int n=i;var box=new Rectangle(Theme.S(i*52),0,Theme.S(46),Theme.S(24));Draw.Box(g,box,CardStyle.Read(Get(style,i)),Hot("c"+i)?Theme.Text:Theme.BorderStrong,4);Draw.Text(g,Labels[i],Theme.Ui(11),new Rectangle(box.X-Theme.S(3),Theme.S(27),box.Width+Theme.S(6),Theme.S(16)),Theme.Text2,1);Hit(new Rectangle(box.X,0,box.Width,Height),"c"+i,()=>pick(n),"Trocar a cor: "+Labels[i]);}}
 }

 public sealed class CardEditor:Dialog {
  public readonly CardView View=new CardView();public readonly CardStyle Style;readonly CardData data;readonly Func<Bitmap> tokenPicture;readonly Action<CardStyle> keep;readonly Timer clock=new Timer{Interval=125};readonly FlowLayoutPanel options;readonly Panel side;
  readonly ActionButton[] formats=new ActionButton[3];readonly ActionButton png,mp4,copy,choose,clear;readonly Label state,file,length;readonly Control stillLength,soundSwitch;readonly CheckBox mute=new CheckBox();readonly List<IDisposable> sources=new List<IDisposable>();PlacePad places;ColorRow colors;string video;int waits,loading;volatile bool running,cancel;bool closeAfter;
  public bool Busy{get{return running;}}
  public string Video{get{return video;}}
  public string Message{get{return state.Text;}}
  public string Length{get{return length.Text;}}
  public bool Mute{get{return mute.Checked;}set{mute.Checked=value;}}
  public CardEditor(CardData d,CardStyle style,Func<Bitmap> token,Action<CardStyle> save):base(d.General!=null?"Compartilhar PnL geral":"Compartilhar resultado",1080,650){
   data=d;Style=style.Clean();tokenPicture=token;keep=save;View.Data=d;View.Style=Style;View.Moved=()=>places.Invalidate();
   options=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Theme.Panel,Padding=Theme.Pad(16,8,16,12)};side=new Panel{Dock=DockStyle.Right,Width=Theme.S(394),AutoScroll=true,BackColor=Theme.Panel};side.Controls.Add(options);Theme.DarkScroll(side);
   Head("Formato");var row=Row();for(int i=0;i<3;i++){int n=i;formats[i]=new ActionButton(CardStyle.Formats[i],()=>{Style.Format=CardStyle.Formats[n];Marks();Changed();});row.Controls.Add(formats[i]);}
   Head("Fundo");row=Row();choose=new ActionButton("Imagem ou vídeo",Choose,Tone.Quiet,"plus");clear=new ActionButton("Remover",()=>{Style.Background=null;SetBackground(null,null,new Bitmap[0]);Notice();});row.Controls.Add(choose);row.Controls.Add(clear);file=Text("");options.Controls.Add(file);
   row=Row();row.Controls.Add(Pick(CardStyle.Places,Style.Focus,"Parte visível",190,v=>Style.Focus=v));row.Controls.Add(Number(Style.Dim,0,90,"% escuro",v=>Style.Dim=v));
   Head("Aparência");row=Row();row.Controls.Add(Pick(CardStyle.Looks,Style.Look,"Tema",190,v=>{Style.Use(v);colors.Invalidate();}));row.Controls.Add(Number(Style.Panel,0,100,"% bloco",v=>Style.Panel=v));colors=new ColorRow(Style,PickColor){Margin=Theme.Pad(0,4,0,4)};options.Controls.Add(colors);
   Head("Posição do bloco");row=Row();places=new PlacePad(Style,()=>{places.Invalidate();Changed();});row.Controls.Add(places);var hint=Text("Ou arraste o bloco na imagem.");hint.Margin=Theme.Pad(8,22,0,0);row.Controls.Add(hint);
   Head("Conteúdo");options.Controls.Add(Switch("Ocultar valores em dinheiro",Style.HideMoney,v=>Style.HideMoney=v));bool one=d.General==null;if(one){row=Row();row.Controls.Add(Switch("Token",Style.ShowToken,v=>Style.ShowToken=v));row.Controls.Add(Switch("Comprado",Style.ShowBought,v=>Style.ShowBought=v));row.Controls.Add(Switch("Vendido",Style.ShowSold,v=>Style.ShowSold=v));}
   row=Row();row.Controls.Add(Switch(one?"Transações":"Operações",Style.ShowTrades,v=>Style.ShowTrades=v));if(one)row.Controls.Add(Switch("Duração",Style.ShowDuration,v=>Style.ShowDuration=v));row=Row();row.Controls.Add(Switch(one?"Estratégia":"Motor e estratégia",Style.ShowStrategy,v=>Style.ShowStrategy=v));row.Controls.Add(Switch("Datas",Style.ShowDates,v=>Style.ShowDates=v));
   Head("Vídeo");stillLength=Pick(new[]{"5 segundos","10 segundos","15 segundos"},Style.Seconds+" segundos","Duração",210,v=>Style.Seconds=int.Parse(v.Split(' ')[0]));options.Controls.Add(stillLength);length=Text("");options.Controls.Add(length);soundSwitch=new Toggle("Silenciar",mute);sources.Add(mute);options.Controls.Add(soundSwitch);VideoFields(0,false,null);
  options.Controls.Add(Text("Os números vêm do registro da operação e não podem ser editados. A marca PAPER MODE é permanente."));
   var bar=new Panel{Dock=DockStyle.Bottom,Height=Theme.S(54),BackColor=Theme.BgAlt};state=Text("");state.AutoSize=false;state.AutoEllipsis=true;state.TextAlign=ContentAlignment.MiddleLeft;state.MaximumSize=Size.Empty;state.Margin=new Padding(0);
   copy=new ActionButton("Copiar imagem",Copy,Tone.Quiet,"copy");png=new ActionButton("Salvar PNG",()=>Save(false),Tone.Primary,"download");mp4=new ActionButton("Exportar MP4",()=>{if(running){cancel=true;return;}Save(true);},Tone.Quiet,"play");bar.Controls.AddRange(new Control[]{state,copy,mp4,png});
   Action place=()=>{int x=bar.ClientSize.Width-Theme.S(16);foreach(var b in new[]{png,mp4,copy}){x-=b.Width;b.Location=new Point(x,Theme.S(12));x-=Theme.S(8);}state.SetBounds(Theme.S(16),0,Math.Max(0,x-Theme.S(16)),bar.Height);};bar.Resize+=delegate{place();};
   Controls.Add(View);Controls.Add(side);Controls.Add(bar);place();Marks();clock.Tick+=delegate{Tick();};clock.Start();Tick();
   Notice();
  }
  // Over a video the length is its own, with fractions, and the sound is its own unless silenced.
  void VideoFields(double seconds,bool sound,string fault){
   bool film=video!=null;stillLength.Visible=!film;length.Visible=film;soundSwitch.Visible=film&&(sound||fault!=null);if(!film)return;
   length.Text="Duração automática: "+Seconds(seconds)+". "+(fault!=null?fault:sound?"O MP4 sai com o áudio original.":"Este vídeo não tem áudio.");
  }
  public static string Seconds(double seconds){return seconds>0?seconds.ToString("0.0##",System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))+" s":"a do vídeo";}
  void Notice(){if(data.General!=null){Tell(data.Net.HasValue?"Dados congelados no momento do clique.":"Há valor sem confirmação: o total sai como ND.",data.Net.HasValue?Theme.Text2:Theme.Amber);return;}if(data.Net.HasValue)Tell("",Theme.Text2);else Tell(data.Open?"Sem preço confirmado agora: o resultado sai como ND.":"O histórico não tem o resultado desta posição.",Theme.Amber);}
  protected override void OnLoad(EventArgs e){base.OnLoad(e);if(!string.IsNullOrEmpty(Style.Background))Open(Style.Background);}
  void Head(string text){options.Controls.Add(new Label{Text=text,AutoSize=true,Font=Theme.Ui(12,true),ForeColor=Theme.Text3,Margin=Theme.Pad(0,8,0,3)});}
  FlowLayoutPanel Row(){var p=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,Margin=new Padding(0),BackColor=Theme.Panel};options.Controls.Add(p);return p;}
  static Label Text(string text){return new Label{Text=text,AutoSize=true,UseMnemonic=false,Font=Theme.Ui(12),ForeColor=Theme.Text2,Margin=Theme.Pad(0,3,0,3),MaximumSize=new Size(Theme.S(316),0)};}
  Control Pick(string[] names,string now,string label,int width,Action<string> set){var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(names);c.SelectedItem=now;c.SelectedIndexChanged+=delegate{set(Convert.ToString(c.SelectedItem));Changed();};sources.Add(c);return new Picker(c,width,label);}
  Control Number(double now,int min,int max,string unit,Action<double> set){var n=new NumericUpDown{Minimum=min,Maximum=max,Value=(decimal)Math.Round(now)};n.ValueChanged+=delegate{set((double)n.Value);Changed();};sources.Add(n);return new NumberField(n,116,unit);}
  Control Switch(string text,bool now,Action<bool> set){var c=new CheckBox{Checked=now};c.CheckedChanged+=delegate{set(c.Checked);Changed();};sources.Add(c);return new Toggle(text,c);}
  void Marks(){for(int i=0;i<3;i++){formats[i].On=Style.Format==CardStyle.Formats[i];formats[i].Invalidate();}}
  void Changed(){View.Refresh(true);}
  void Tell(string text,Color c){state.Text=text;state.ForeColor=c;}
  void Tick(){
   // The picture of the token may still be downloading. Copied, because the cache may drop the original.
   if(View.Token==null&&waits<80&&waits++%4==0){var t=tokenPicture==null?null:tokenPicture();if(t!=null){View.Token=new Bitmap(t);Changed();}}if(View.Clip.Length>1&&!running){View.Frame++;Changed();}
  }
  void PickColor(int i){using(var c=new ColorDialog{FullOpen=true,Color=CardStyle.Read(ColorRow.Get(Style,i))})if(c.ShowDialog(this)==DialogResult.OK){ColorRow.Set(Style,i,CardStyle.Write(c.Color));colors.Invalidate();Changed();}}
  void Choose(){using(var f=new OpenFileDialog{Title="Fundo do cartão",Filter="Imagens e vídeos|"+string.Join(";",CardArt.Pictures.Concat(CardArt.Videos).Select(x=>"*"+x))+"|Todos os arquivos|*.*"})if(f.ShowDialog(this)==DialogResult.OK)Open(f.FileName);}
  // Reading happens outside the interface thread. Only the last choice counts.
  public void Open(string path){
   int turn=++loading;Tell("Abrindo "+Path.GetFileName(path)+"…",Theme.Text2);
   System.Threading.ThreadPool.QueueUserWorkItem(delegate{
    Bitmap picture=null;var clip=new Bitmap[0];string fault=null,soundFault=null;double seconds=0;bool sound=false;try{if(!File.Exists(path))throw new FileNotFoundException("O arquivo de fundo não existe mais.");if(CardArt.IsVideo(path)){clip=CardArt.Sample(path,5,8,640,out seconds);try{sound=CardArt.HasSound(path);}catch(Exception e){soundFault=e.Message;}}else picture=CardArt.Load(path);}catch(Exception e){fault=e.Message;}
    Post(()=>{if(turn!=loading||IsDisposed){Drop(picture,clip);return;}if(fault!=null){Style.Background=null;SetBackground(null,null,clip);Tell(fault,Theme.Red);return;}Style.Background=path;SetBackground(path,picture,clip);VideoFields(seconds,sound,soundFault);Notice();},()=>Drop(picture,clip));
   });
  }
  static void Drop(Bitmap picture,Bitmap[] clip){if(picture!=null)picture.Dispose();foreach(var b in clip)b.Dispose();}
  void SetBackground(string path,Bitmap picture,Bitmap[] clip){var oldPicture=View.Picture as Bitmap;var oldClip=View.Clip;View.Picture=picture;View.Clip=clip;View.Frame=0;video=clip.Length>0?path:null;if(video==null)VideoFields(0,false,null);Drop(oldPicture,oldClip);file.Text=path==null?"Sem arquivo: cores do tema.":Path.GetFileName(path);loading++;Changed();}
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
   if(running)return;running=true;cancel=false;side.Enabled=png.Enabled=copy.Enabled=false;mp4.Set("Cancelar",Tone.Danger,"x");Tell("Exportando 0%",Theme.Text2);var style=Style.Copy();string source=video;bool silent=mute.Checked;Bitmap picture=View.Picture==null?null:new Bitmap(View.Picture),token=View.Token==null?null:new Bitmap(View.Token);int shown=0;
   System.Threading.ThreadPool.QueueUserWorkItem(delegate{
    string fault=null;bool stopped=false;try{CardArt.SaveVideo(path,data,style,source,picture,token,p=>{int now=(int)(p*100);if(now!=shown){shown=now;Post(()=>{if(running)Tell("Exportando "+now+"%",Theme.Text2);});}return !cancel;},silent);}catch(OperationCanceledException){stopped=true;}catch(Exception e){fault=e.Message;}
    if(picture!=null)picture.Dispose();if(token!=null)token.Dispose();
    Post(()=>{running=false;side.Enabled=png.Enabled=copy.Enabled=true;mp4.Set("Exportar MP4",Tone.Quiet,"play");if(stopped)Tell("Exportação cancelada. Nenhum arquivo foi gravado.",Theme.Amber);else if(fault!=null)Tell(fault,Theme.Red);else Tell("Salvo: "+Path.GetFileName(path),Theme.Green);if(done!=null)done();if(closeAfter)Close();},()=>running=false);
   });
  }
  protected override void OnFormClosing(FormClosingEventArgs e){if(running){cancel=closeAfter=true;e.Cancel=true;Tell("Cancelando…",Theme.Text2);}else if(keep!=null)try{keep(Style);}catch(Exception){}base.OnFormClosing(e);}
  protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,k);}
  protected override void Dispose(bool all){if(all){cancel=true;loading++;clock.Dispose();Drop(View.Picture as Bitmap,View.Clip);View.Picture=null;View.Clip=new Bitmap[0];if(View.Token!=null){View.Token.Dispose();View.Token=null;}foreach(var s in sources)s.Dispose();}base.Dispose(all);}
 }

 public partial class MainForm {
  // ---- Share a result. The style lives in its own file: a broken one only brings back the default look.
  string CardPath(){return Path.Combine(folder,"cartao-pnl-v1.json");}
  internal CardStyle LoadCard(){try{if(File.Exists(CardPath()))return (js.Deserialize<CardStyle>(File.ReadAllText(CardPath()))??CardStyle.First()).Clean();}catch(Exception e){Log("Estilo do cartão ilegível: "+e.Message+". O padrão foi usado.");}return CardStyle.First();}
  internal void KeepCard(CardStyle s){try{if(Directory.Exists(folder))Atomic(CardPath(),js.Serialize(s));}catch(Exception e){Log("Estilo do cartão não gravado: "+e.Message);}}
  void ShareKey(string key){Share(Positions().FirstOrDefault(p=>p.Key==key));}
  void ShareTrade(Trade t){if(t!=null)Share(Positions().FirstOrDefault(p=>p.Trades.Contains(t)));}
  void SharePosition(Position live){Share(live==null?null:Positions().FirstOrDefault(p=>p.Live==live));}
  internal CardData Card(LedgerPosition p){double? exit=null;if(p.Open){var t=PositionQuote(p.Live);if(Timely(t,15)&&Priced(t))exit=NetSell(p.Live,t,1);}return CardData.Of(p,exit,BookName(),DateTime.UtcNow);}
  internal CardEditor Editor(LedgerPosition p){Token t;string image=p.Address!=null&&tokens.TryGetValue(p.Address,out t)?t.Image:null;return new CardEditor(Card(p),LoadCard(),()=>images==null||image==null?null:images.Get(image),KeepCard);}
  void Share(LedgerPosition p){if(p==null){Notify("Selecione uma posição que tenha registro no histórico.","info",Theme.Cyan,false);return;}using(var f=Editor(p))f.ShowDialog(this);}
 }
}
