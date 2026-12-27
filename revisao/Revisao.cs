using System;using System.Collections.Generic;using System.Drawing;using System.Drawing.Imaging;using System.IO;using System.Linq;using System.Windows.Forms;
// Provas da revisao do PR 25. Dados ficticios. Nunca entra na main.
namespace BNBIntelligence {
 static class Revisao {
  [STAThread]static int Main(string[] a){Application.EnableVisualStyles();var s=new System.Windows.Forms.Timer{Interval=1};s.Tick+=delegate{s.Stop();try{MainForm.Provas(a[0]);}catch(Exception e){Console.WriteLine(e);}Application.ExitThread();};s.Start();Application.Run();return 0;}
 }
 public partial class MainForm {
  static void Emit(string name,byte[] data){string s=Convert.ToBase64String(data);for(int i=0;i<s.Length;i+=12000)Console.WriteLine("@@"+name+"|"+(i/12000)+"|"+s.Substring(i,Math.Min(12000,s.Length-i)));}
  static void Shot(string name,Bitmap b){var codec=ImageCodecInfo.GetImageEncoders().First(c=>c.MimeType=="image/jpeg");var p=new EncoderParameters(1);p.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,80L);using(var m=new MemoryStream()){b.Save(m,codec,p);Emit(name+".jpg",m.ToArray());}}
  static void Try(string name,Action act){try{act();}catch(Exception e){Console.WriteLine("ERRO "+name+": "+e.GetType().Name+" "+e.Message);}}
  internal static void Provas(string media){
   string dir=NewFolder();Directory.CreateDirectory(dir);
   Try("aba inicial",()=>{using(var f=Window(1366,768,1,40)){f.Show();Application.DoEvents();int open=f.books[W].Positions.Count;f.OpenTicket();Application.DoEvents();f.Go("Pulse");Application.DoEvents();f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();Console.WriteLine("ABA depois da ordem manual: carteira="+f.BookName()+" abertas="+f.book.Positions.Count+"/"+open+" aba="+f.portfolioLists.Current);f.closing=true;}});
   Try("quarentena",()=>{using(var f=Window(1920,1080,1,90)){f.Show();Application.DoEvents();f.DemoCase();f.Go("Portfólio",0);f.RenderBook();Application.DoEvents();var d=f.generalCard;foreach(bool hide in new[]{false,true}){var s=new CardStyle{HideMoney=hide};Console.WriteLine("QUARENTENA n="+d.General.Quarantined+" oculto="+hide+": "+CardArt.Headline(d,s)+" / "+CardArt.State(d)+" / "+CardArt.Dates(d)+" / "+string.Join("; ",CardArt.Lines(d,s).Select(l=>l.Label+"="+l.Value)));}using(var b=CardArt.Draw(d,new CardStyle{Format="Quadrado",HideMoney=true},null,null,.5))Shot("quarentena-oculto",b);f.closing=true;}});
   foreach(var x in new[]{new{W=1366,H=768,S=1.0},new{W=1366,H=768,S=1.25},new{W=1920,H=1080,S=1.5},new{W=1920,H=1080,S=1.0}})Try("tela",()=>{using(var f=Window(x.W,x.H,x.S,90)){f.Show();Application.DoEvents();Split524(f.books[W]);f.ledgerBook=null;f.Go("Portfólio",0);f.RenderBook();var sh=f.performance.Share;Console.WriteLine("TELA "+x.W+"x"+x.H+" a "+x.S+": painel="+f.performance.Size+" botao="+sh.Bounds+" titulo termina em "+(Theme.S(12)+TextRenderer.MeasureText("Desempenho",Theme.Ui(13,true)).Width)+" lista="+f.positions.Height+" linhas visiveis="+f.positions.DisplayedRowCount(false));
     using(var b=Snap(f))Shot("tela-"+x.W+"-"+x.S.ToString(System.Globalization.CultureInfo.InvariantCulture)+"-abertas",b);f.portfolioLists.Index=0;Application.DoEvents();if(x.S==1)using(var b=Snap(f))Shot("tela-"+x.W+"-historico",b);
     if(x.W==1366&&x.S==1)using(var e=f.GeneralEditor()){e.Show();e.Open(Path.Combine(media,"f60.mp4"));Pump(()=>e.View.Clip.Length>0,30000,"clip");Application.DoEvents();using(var b=Snap(e))Shot("editor-video",b);e.Close();}
     if(x.W==1366&&x.S==1)foreach(var fmt in CardStyle.Formats)using(var b=CardArt.Draw(f.generalCard,new CardStyle{Format=fmt},null,null,.4))Shot("cartao-"+fmt,b);f.closing=true;}});
   Theme.Scale=1;var card=Card524();var st=new CardStyle{Format="Quadrado",Dim=0,Panel=0,Y=.5,ShowToken=false,ShowBought=false,ShowSold=false,ShowTrades=false,ShowDates=false,ShowDuration=false,ShowStrategy=false};
   foreach(var path in Directory.GetFiles(media).OrderBy(p=>p)){string n=Path.GetFileName(path),to=Path.Combine(dir,n+".mp4");Try("som "+n,()=>Console.WriteLine("SOM "+n+": "+CardArt.HasSound(path)));Try("video "+n,()=>{var c=System.Diagnostics.Stopwatch.StartNew();CardArt.SaveVideo(to,card,st,path,null,null,null);Console.WriteLine("VIDEO "+n+": "+new FileInfo(to).Length+" bytes em "+c.ElapsedMilliseconds+" ms");Emit(n+".mp4",File.ReadAllBytes(to));});}
   Console.WriteLine("FIM");
  }
 }
}
