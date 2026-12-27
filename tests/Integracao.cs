using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Checks of builds 522, 523 and 524 working together. Every market value and post here is fictitious.
 public partial class MainForm {
  static Dictionary<string,Action> Integration(FakeNet net){return new Dictionary<string,Action>{{"integracao telas e recursos",()=>EveryScreen(8)},{"integracao mesmo resultado",()=>OneResult(net)},{"integracao cobertura social",()=>SocialToLab(net)}};}
  [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetGuiResources")]static extern int GuiCount(IntPtr process,int kind);
  static int[] WindowsObjects(){
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return null;
   using(var p=Process.GetCurrentProcess())return new[]{GuiCount(p.Handle,0),GuiCount(p.Handle,1)};
  }
  static long Settled(){for(int i=0;i<3;i++){GC.Collect();GC.WaitForPendingFinalizers();}return GC.GetTotalMemory(true);}
  // Opens every page and every tab of the three builds, plus the PNL card, and compares the first rounds with the last ones.
  static void EveryScreen(int rounds){
   using(var f=Window(1600,900,1,120)){
    f.Show();f.DemoCase();f.DemoSheet();f.DemoSocial();f.closing=false;var seen=new HashSet<string>();int[] start=null;long memory=0;var clock=new Stopwatch();double slowest=0;string slow="";
    for(int round=0;round<rounds;round++){
     foreach(string name in HeaderBar.Pages){
      var s=f.pages[name] as Sections??f.pages[name].Controls.OfType<Sections>().FirstOrDefault();
      for(int i=0;i<(s==null?1:s.Count);i++){
       clock.Restart();f.Go(name,s==null?-1:i);f.Refresh();Application.DoEvents();
       if(round>0&&clock.Elapsed.TotalMilliseconds>slowest){slowest=clock.Elapsed.TotalMilliseconds;slow=name+(s==null?"":" > "+s.Current);}
       seen.Add(name+"/"+i);
      }
     }
     var closed=Ledger.Build(f.book).FirstOrDefault(p=>p.Done);Check(closed!=null,"existe operacao encerrada para o cartao");using(var card=f.Editor(closed)){card.Show();card.Refresh();Application.DoEvents();card.Close();}
     if(round==1){memory=Settled();start=WindowsObjects();}
    }
    long grown=(Settled()-memory)/1024;var end=WindowsObjects();
    Console.WriteLine("       "+seen.Count+" telas, "+(rounds-2)+" voltas depois da segunda: memoria "+grown.ToString("+0;-0;0")+" KB, mais lenta "+slow+" em "+slowest.ToString("F0")+" ms"+(end==null?"":", GDI "+start[0]+" -> "+end[0]+", USER "+start[1]+" -> "+end[1]));
    Check(seen.Count>=40,"todas as telas das tres builds abriram: "+seen.Count);Check(grown<4096,"a memoria nao cresce a cada volta: "+grown+" KB");
    if(end!=null){Check(end[0]-start[0]<120,"objetos GDI "+start[0]+" -> "+end[0]);Check(end[1]-start[1]<120,"objetos USER "+start[1]+" -> "+end[1]);}
    f.closing=true;
   }
  }
  // The files written by the real producer (523) read by the real reader of the laboratory (524). See Radar523 for the script of the two sessions.
  static void SocialToLab(FakeNet net){
   string dir=NewFolder(),a=Addr('a'),b=Addr('b'),c=Addr('c');var said=new Dictionary<double,string>();
   Radar523(net,dir,(f,m)=>{var r=f.socialNow;foreach(var ca in new[]{a,b,c})said[m*10+(ca==a?1:ca==b?2:3)]=r.Gap?null:(r.Narratives.Where(n=>n.Tokens.Any(t=>t.Address==ca)).Select(n=>n.Stage).FirstOrDefault()??"Sem vinculo");});
   string root=Path.Combine(dir,"registros");var log=StoryLog.Load(root);Func<string,double,Story> at=(ca,m)=>log.At(ca,S0.AddMinutes(m));
   Check(log.Bad==0&&log.Count>0&&log.Beats>300,"todas as linhas lidas: "+log.Count+" + "+log.Beats+", ruins "+log.Bad);
   foreach(double m in new[]{0,30,59,241,245,305,331,335,345,422,500.0})foreach(var ca in new[]{a,b,c})Check(at(ca,m)==Story.Unknown,"sem cobertura nao ha resposta: "+m);
   foreach(double m in new[]{70,120,180,239,315,329,410.0}){Check(at(a,m)==Story.Organic||at(a,m)==Story.Weak,"token com assunto em "+m+": "+at(a,m));Check(at(c,m)==Story.None,"token sem assunto em "+m+": "+at(c,m));}
   Check(at(b,120)==Story.None&&at(b,149)==Story.None&&(at(b,225)==Story.Organic||at(b,225)==Story.Weak),"o assunto novo aparece so depois de existir");Check(at(Addr('d'),120)==Story.Unknown,"token nunca avaliado");
   // Minute by minute, the laboratory answers what the program knew then. Minute 200 took 40 s: until it ends, the answer is still the one before.
   int same=0;for(double m=0;m<420;m++)if(said.ContainsKey(m*10+1)&&m!=200&&m!=240)foreach(var x in new[]{new{CA=a,N=1},new{CA=b,N=2},new{CA=c,N=3}}){string stage=said[m*10+x.N];var got=at(x.CA,m);if(got!=Story.Unknown){Check(stage!=null&&(StoryLog.Of(stage,"")==Story.None)==(got==Story.None),"minuto "+m+": programa "+stage+", laboratorio "+got);same++;}}
   Check(same>600,"minutos comparados: "+same);
   // Nothing written later changes an answer about the past.
   foreach(double m in new[]{90,151,200.3,225,260,329,400.0}){
    var past=new StoryLog();foreach(var folder in Directory.GetDirectories(root))foreach(var file in Directory.GetFiles(folder,"social_*.csv").Where(x=>Path.GetFileName(x).StartsWith("social_tokens")||Path.GetFileName(x).StartsWith("social_coverage"))){var rows=File.ReadAllLines(file);past.Read(new StringReader(string.Join("\n",rows.Take(1).Concat(rows.Skip(1).Where(r=>Minute523(r.Split(',')[0].Trim('"'))<=m)))),folder);}
    foreach(var ca in new[]{a,b,c})Check(past.At(ca,S0.AddMinutes(m))==at(ca,m),"so com o passado, minuto "+m);
   }
  }
  // One operation, four places: the engine's history, the sheet (522), the portfolio and the PNL card (524) must tell the same result.
  static void OneResult(FakeNet net){
   net.Pools.Clear();net.Down.Clear();string data=NewFolder();net.Reserve=1e18;net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   using(var f=Open(data)){
    double before=f.books[W].Cash;f.Pass();var p=f.Hold(W);f.InBook(W,()=>f.SellCore(p,Safe(Quote(PoolA,1.4)),.5,"Saida virtual: take profit parcial",true));f.InBook(W,()=>f.SellCore(p,Safe(Quote(PoolA,.9)),1,"Saida virtual: teste",true));
    var book=f.books[W];double cash=book.Cash-before;var closed=Ledger.Build(book).Single();var sheet=f.SheetsOf(W).Single();var trade=book.History.Last(h=>h.OutcomePnl.HasValue);var card=f.Card(closed);
    Func<double?,double,bool> same=(a,b)=>a.HasValue&&Math.Abs(a.Value-b)<1e-9;
    Check(closed.Sells==2&&closed.Net.HasValue,"venda parcial e final na mesma operacao: "+closed.Sells);double net1=closed.Net.Value;
    Check(same(trade.OutcomePnl,net1),"historico "+trade.OutcomePnl+" e portfolio "+net1);Check(same(sheet.Net,net1),"ficha "+sheet.Net+" e portfolio "+net1);Check(same(card.Net,net1),"cartao "+card.Net+" e portfolio "+net1);
    Check(Math.Abs(cash-net1)<1e-9,"caixa "+cash+" e portfolio "+net1);Check(card.Wallet==W&&sheet.Wallet==W,"mesma carteira nos dois: "+card.Wallet+" / "+sheet.Wallet);Check(sheet.Build==BuildNumber,"ficha com a build "+sheet.Build);
    f.closing=true;
   }
  }
 }
}
