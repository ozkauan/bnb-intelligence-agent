using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // The whole way with the real engine: it buys and sells, writes its own records, and the investigation reads them.
  static void CaseEngine(FakeNet net){
   net.ResetChain();net.Pools.Clear();var pool=new FakePool{CA=CA,Pair=PoolA};net.Pools.Add(pool);string data=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(data,"registros"));Studies.Use(null);
   try{
    using(var f=Open(data)){
     f.HealthHeartbeat("Inicio");var p=f.Hold(W);Studies.Use(new Dictionary<string,bool>{{StudiesP1.Cases,true}});foreach(double price in new[]{1.1,1.05,.5}){pool.Price=price;pool.Buys++;f.Pass();System.Threading.Thread.Sleep(20);}Check(f.books[W].Positions.Count==0&&f.sheets.Count==1,"comprou e vendeu");DiagnosticsLog.Flush();
     string before=js_(f);var closed=Ledger.Build(f.books[W]).Single();var w=Stopwatch.StartNew();var x=f.CaseOf(W,closed);var c=f.ReadCase(x);Check(c.Logs&&c.Id==p.PositionId&&c.Readings.Count==3&&c.Readings.Last().Why=="Stop loss"&&c.Config!=null&&c.MaxMinutes>0,"registros do proprio motor: "+c.Readings.Count+" "+c.ConfigKey);
     var b=CaseAnalysis.Reconcile(c);Check(b.Verdict=="Reconciliado"&&b.Net==f.LastSale(W).OutcomePnl&&!b.Why.Contains("Falta"),"PnL e caixa do motor: "+b.Verdict+" "+b.Why);string proof;var all=CaseAnalysis.WhatIf(c,out proof);Check(all.Any(o=>o.Name=="As mesmas regras, refeitas"&&Math.Abs(o.Usd.Value-b.Net.Value)<1e-6),"as regras refeitas dao o resultado do motor: "+proof);
     Check(CaseAnalysis.React(c).FromContent<5&&c.Events.Any(e=>e.Kind=="compra")&&c.Events.Any(e=>e.Kind=="venda"),"tempo de reacao medido");
     // The archive writes once, an hour later, and nothing of the agent changes.
     Check(f.NextCase(DateTime.UtcNow)==null,"espera as cotacoes de depois da venda");var later=DateTime.UtcNow.AddMinutes(70);Check(f.NextCase(later)!=null,"uma operacao na vez");f.CaseTick(later);Check(f.caseWork!=null&&f.caseWork.Wait(20000)&&f.caseFault==null&&f.caseStore.Rows.Length==1,"investigada em segundo plano: "+f.caseFault);Check(f.NextCase(later)==null,"uma vez so");f.caseLook=DateTime.MinValue;f.CaseTick(later);
     DiagnosticsLog.Flush();var row=LogFileRef.In(DiagnosticsLog.Root).Single(l=>l.Kind=="investigacoes");using(var r=new StreamReader(row.Open()))Check(CsvFile.Rows(r).Count()==2,"uma linha no diagnostico continuo");Check(js_(f)==before,"carteiras, ordens e fichas iguais antes e depois");
     string stage=NewFolder();Directory.CreateDirectory(stage);f.CaseExport(stage);Check(File.Exists(Path.Combine(stage,"operacoes","investigacoes.csv")),"diagnostico completo");Check(f.ChainReports().Any(r=>r.Front=="P1-C"&&r.Text.Contains("reconciliado 1")),"relatorio do laboratorio");
     // Full: it stops, says so and erases nothing.
     Check(f.CaseTrouble()==null,"sem aviso antes do limite");var kept=f.caseStore;var part=new CaseArchive(NewFolder());part.Cap=0;f.caseStore=part;Check(f.NextCase(later)==null&&part.Keep(c)==null&&f.CaseTrouble().Contains("100 MB")&&f.ChainReports().Single(r=>r.Front=="P1-C").Text.Contains("100 MB"),"no limite, para e avisa");f.caseStore=kept;
     // Off: it opens, and nothing is written.
     Studies.Use(null);f.caseStore=new CaseArchive(NewFolder());f.caseLook=DateTime.MinValue;f.caseWork=null;f.CaseTick(later);Check(f.caseWork==null&&f.caseStore.Rows.Length==0,"desligado nao grava");Check(!f.ChainReports().Any(r=>r.Front=="P1-C"),"desligado e sem uso, nao ha relatorio");f.closing=true;}
   }finally{Studies.Use(null);Moments.Reset();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(NewFolder(),"registros"));}
  }
  static string js_(MainForm f){return f.js.Serialize(f.books)+f.js.Serialize(f.queues)+f.js.Serialize(f.sheets);}

  static CaseWindow CaseShown(MainForm f,OperationCase c){var w=new CaseWindow(f,c.Symbol){StartPosition=FormStartPosition.Manual,Location=new Point(0,0)};w.Show();w.Load(c);Application.DoEvents();return w;}
  static void CaseScreen(){
   using(var f=Window(1366,768,1,20)){
    f.Show();Application.DoEvents();var c=Lab_().Read();
    foreach(var size in new[]{new Size(1180,660),new Size(1300,700),new Size(884,482)})using(var w=CaseShown(f,c)){w.ClientSize=size;for(int i=0;i<w.Pages.Count;i++){w.Pages.Index=i;Application.DoEvents();Fits(w,"investigacao "+size.Width+" "+w.Pages.Current);}w.Close();}
    using(var w=CaseShown(f,c)){
     w.Pages.Index=2;w.Render();int whole=w.TimeRows;w.Replay.Hide=true;w.Render();Check(w.TimeRows<whole&&!w.Text.Contains("$"),"linha do tempo menor com o futuro oculto");w.Pages.Index=6;w.Render();Check(w.OtherRows==0,"sem comparacoes com o futuro oculto");
     using(var b=new Bitmap(w.Bar.Width,w.Bar.Height))w.Bar.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));foreach(var id in new[]{"start","back","next","s10","m1","play"})Check(w.Bar.Has(id),"botao "+id);w.Replay.Hide=false;w.Render();Check(w.OtherRows>5,"comparacoes com o futuro a mostra");w.Close();}
    // From the history, the closed positions and the records.
    f.Go("Portfólio",0);f.portfolioLists.Index=0;Application.DoEvents();var sale=f.book.History.Last(h=>h.OutcomePnl.HasValue);f.OpenCase(sale);Check(f.caseWindow!=null,"abre pelo historico");var until=Stopwatch.StartNew();while(f.caseWindow.Replay==null&&until.ElapsedMilliseconds<20000){Application.DoEvents();System.Threading.Thread.Sleep(10);}Check(f.caseWindow.Replay!=null&&f.caseWindow.Replay.Full.Symbol==sale.Symbol,"leu a operacao escolhida");f.caseWindow.Close();Check(f.caseWindow==null,"fechada");
    f.OpenCase(f.book.Positions[0]);Check(f.caseWindow!=null,"abre pela posicao");until.Restart();while(f.caseWindow.Replay==null&&until.ElapsedMilliseconds<20000){Application.DoEvents();System.Threading.Thread.Sleep(10);}Check(!f.caseWindow.Replay.Full.Done,"posicao aberta");f.caseWindow.Close();f.OpenCase(f.BookName(),null);Check(f.caseWindow==null,"sem escolha nada abre");
    f.caseStore=new CaseArchive(NewFolder());f.caseStore.Keep(c);f.Go("Laboratório",12);f.roundSections.Index=f.roundPages.FindIndex(p=>p.Title=="Operações");f.RenderCases();Check(f.caseGrid.RowCount==1,"tela Experimentos, Operações");f.closing=true;}
   Theme.Scale=1;
  }
  internal static void CapturesCase(string folder,string only){
   if(only!=null&&!only.Split(',').Any(x=>"80-operacao".StartsWith(x,StringComparison.Ordinal)))return;
   using(var f=Window(1366,768,1,20)){f.Show();Application.DoEvents();var c=Lab_().Read();for(int i=0;i<8;i++)using(var w=CaseShown(f,c)){w.Pages.Index=i%7;if(i==7){w.Pages.Index=3;w.Replay.Hide=true;w.Replay.To(CaseLab.T0.AddSeconds(46));}w.Render();using(var b=Snap(w))b.Save(Path.Combine(folder,"80-operacao-"+i+".png"),System.Drawing.Imaging.ImageFormat.Png);w.Close();}Console.WriteLine("captura 80-operacao");f.closing=true;}
  }
 }
}
