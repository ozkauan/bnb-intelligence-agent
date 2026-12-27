// Testes do laboratorio de custos e tamanho de entrada. Enderecos e nomes ficticios; os numeros de mercado das duas operacoes vem do diagnostico da 521.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Sizes(){return new Dictionary<string,Action>{{"tamanho custos das duas operacoes",SizeAudit},{"tamanho simulacao",SizeRuns},{"tamanho limites da carteira",SizeWallets},{"tamanho tela",SizeScreen}};}

  // The two trades of the validated period of 521. The expected values are the ones written in custos.csv and position_events.csv at that time.
  static CostSheet Paid(double amount,double price,double liquidity,out double quantity){var c=CostSheet.Buy(amount,.06,.8,1,1,liquidity);quantity=c.Net/price;return c;}
  static CostSheet Sold(double quantity,double price,double liquidity){return CostSheet.Sell(quantity*price,.06,.8,1,1,liquidity,false);}
  static void SizeAudit(){
   Action<CostSheet,double[],string> same=(c,v,name)=>{var got=new[]{c.Gross,c.Gas,c.Fee,c.Tax,c.Slip,c.Impact,c.Net};for(int i=0;i<v.Length;i++)Check(Math.Abs(got[i]-v[i])<1e-9,name+", campo "+i+": "+got[i].ToString("R",CultureInfo.InvariantCulture));Check(Math.Abs(c.Gross-c.Total()-c.Net)<1e-12,name+": bruto menos custos e o liquido, sem contar nada duas vezes");};
   double q,z;var a=Paid(5,.001096,87456.24,out q);same(a,new[]{5,.06,.04,.04851,.049,.00052738094979529,4.8019626190502},"A, compra");
   var part=Sold(q*.5,.001836,114977.39);same(part,new[]{4.02208182873001,.06,.0321766546298401,.0398158244697193,.040218004514868,.000281377243207611,3.84958996787237},"A, parcial");
   var end=Sold(q*.5,.001289,95003.84);same(end,new[]{2.82378185034476,.06,.0225902548027581,.0279537785882636,.028236139988145,.000167851530258814,2.68483382543533},"A, final");
   var b=Paid(5,.0005004,60340.84,out z);same(b,new[]{5,.06,.04,.04851,.049,.000764332730528941,4.80172566726947},"B, compra");
   var stop=Sold(z,.0004334,56254.73);same(stop,new[]{4.15880876138007,.06,.0332704700910406,.0411661200665222,.0415819394611335,.000614815266720284,3.98217541649466},"B, venda");
   var all=new[]{a,part,end,b,stop};Check(Near(part.Net+end.Net-5,1.53442379330771)&&Near(stop.Net-5,-1.01782458350534)&&Math.Abs(part.Net+end.Net+stop.Net-10-.516599)<1e-6,"resultado das duas: +0,516599");
   Check(Near(all.Sum(c=>c.Gas),.3)&&Math.Abs(all.Sum(c=>c.Fee)-.1680)<5e-5&&Math.Abs(all.Sum(c=>c.Tax)-.2060)<5e-5&&Math.Abs(all.Sum(c=>c.Slip)-.2080)<5e-5&&Math.Abs(all.Sum(c=>c.Impact)-.0024)<5e-5&&Math.Abs(all.Sum(c=>c.Total())-.8844)<5e-5,"componentes do diagnostico");
   // The same formula as a constant product pool: half of the liquidity on each side, the order pays the price that it moves itself.
   double usd=87456.24/2,tokens=usd/.001096,pay=100;Check(Math.Abs(pay/.001096*(1-PaperMath.Impact(pay,87456.24))-tokens*pay/(usd+pay))<1e-6,"impacto igual ao do pool de produto constante");
   // Only the fee, the tax and the slippage follow the amount. The network fee does not, and the impact grows faster.
   var big=CostSheet.Buy(50,.06,.8,1,1,87456.24);Check(big.Gas==a.Gas&&big.Fee==a.Fee*10&&big.Tax>a.Tax*10&&big.Impact>a.Impact*90,"custos recalculados para o tamanho, nao multiplicados");
   double? five=CostSheet.BreakEven(5,a.Net,.06,.8,1,1,87456.24),fifty=CostSheet.BreakEven(50,big.Net,.06,.8,1,1,87456.24);Check(Math.Abs(five.Value-8.41)<.005&&Math.Abs(fifty.Value-6.30)<.005,"alta para empatar com 1% de imposto: "+five+" e "+fifty);
  }

  static LabSizes SizesOf(IEnumerable<LabCase> cases,ReplaySettings s=null){return LabSizes.Of(cases,s??new ReplaySettings(),"Moderado",null);}
  static LabCase Ended(params double[] prices){return CaseOf(Track(prices),true);}
  static void SizeRuns(){
   var s=new ReplaySettings();var up=Ended(1.1,1.6,1.8,1.3,1.0);var r=SizesOf(new[]{up});Check(r.Rows.Select(x=>x.Amount).SequenceEqual(LabSizes.Amounts)&&r.Trades==1&&r.Issue.StartsWith("Amostra insuficiente",StringComparison.Ordinal),"cinco tamanhos, com a amostra avisada: "+r.Issue);
   foreach(var x in r.Rows){
    // The result is the one of the strategy itself with that amount, and the parts of the cost explain all of it.
    var own=s.Copy();own.Amount=x.Amount;var o=LabRun.Of(up,Same524,own,null);Check(o.State==LabState.Closed&&x.Net==o.Net&&x.Partials==1,"mesmo motor do laboratorio, US$ "+x.Amount);Check(Math.Abs(x.Gross-x.Cost-x.Net)<1e-9&&Near(x.Gas,.18),"bruto menos custos e o liquido; tres ordens pagam gas tres vezes, US$ "+x.Amount);
    own.Gas*=2;Check(x.GasAgain==LabRun.Of(up,Same524,own,null).Net&&x.GasTwice<x.Net&&x.SlipTwice<x.Net&&x.BothTwice<Math.Min(x.GasTwice,x.SlipTwice),"custos em dobro pioram, US$ "+x.Amount);}
   for(int i=1;i<r.Rows.Count;i++)Check(r.Rows[i].BreakEven<r.Rows[i-1].BreakEven&&r.Rows[i].Impact/r.Rows[i].Amount>r.Rows[i-1].Impact/r.Rows[i-1].Amount,"entrada maior empata antes e move mais o preco");
   // A thin pool: the impact passes the gain of the diluted network fee, and a larger entry is worse.
   var thin=Track(1.1,1.6,1.8,1.3,1.0);foreach(var f in thin)f.Rows[0].Liquidity=1500;var t=SizesOf(new[]{CaseOf(thin,true)});Check(t.Rows.Last().BreakEven>t.Rows[1].BreakEven,"pool raso: US$ 50 precisa de alta maior que US$ 10");
   // The network fee weighs less on a larger entry, so the net stop needs a deeper fall and the exit itself changes.
   var edge=SizesOf(new[]{Ended(1,.845,.845,.845,.7)});Check(edge.Moved&&edge.Trades==1,"o tamanho muda o momento da saida, e isso e avisado");
   // Unknown is never counted, in any size.
   var tax=Track(1.1,1.6,1.8,1.3,1.0);foreach(var f in tax)f.Rows[0].BuyTax=null;var gap=SizesOf(new[]{up,CaseOf(tax,true),CaseOf(Track(1.1),false),CaseOf(Track(1.1),true)});Check(gap.Trades==1&&gap.Unknown==3&&gap.Rows[0].Net==r.Rows[0].Net,"imposto ausente, captura curta e lacuna ficam fora: "+gap.Trades+" e "+gap.Unknown);
   // Doubling a cost with the same orders is always worse. In a new simulation the stop comes sooner, and here that avoids a deeper fall: both are shown.
   var dive=SizesOf(new[]{Ended(1,.862,.862,.6)});var first=dive.Rows[0];Check(first.SlipTwice<first.Net&&first.SlipAgain>first.Net,"custo maior com as mesmas ordens piora; refazendo a simulacao pode sair antes: "+first.Net+" "+first.SlipTwice+" "+first.SlipAgain);
   var trip=LabRun.Of(up,Same524,s,null,true);Check(trip.Fills.Count==3&&Near(trip.Fills.Skip(1).Sum(x=>x.Share),1)&&Near(LabFill.Net(trip.Fills,s),trip.Net),"as ordens guardadas refazem o mesmo resultado");
   var none=SizesOf(new LabCase[0]);Check(none.Issue=="Sem dados"&&none.Rows.All(x=>!x.Mean(x.Net).HasValue&&!x.BreakEven.HasValue&&x.Now.Taken==0),"sem operacoes nao ha media");
   Check(SizesOf(new[]{up},new ReplaySettings{Amount=7}).Rows.Select(x=>x.Amount).SequenceEqual(new[]{5.0,7,10,15,25,50})&&s.Amount==5,"valor em uso entra na lista e nao e alterado");
   // The costs asked for do not change the result of the simulation.
   var plain=LabRun.Of(up,Same524,s,null);var full=LabRun.Of(up,Same524,s,null,true);Check(plain.In==null&&full.In!=null&&plain.Net==full.Net&&plain.Exit==full.Exit,"registrar custos nao muda a simulacao");
  }

  static void SizeWallets(){
   var s=new ReplaySettings{MaxPositions=3};Func<double,double,double,SizedTrade> t=(from,to,net)=>new SizedTrade{Entry=Lab0.AddMinutes(from),Exit=Lab0.AddMinutes(to),Net=net};
   var three=new[]{t(0,60,1),t(1,60,1),t(2,60,1),t(3,60,1)};var w=SizedWallet.Of(three,5,s,100,1);Check(w.Taken==3&&w.Refused==1&&w.Exposure==15&&w.Limit=="exposição"&&Near(w.Net,3),"US$ 5: tres juntas no limite de US$ 15");
   Check(SizedWallet.Of(three,10,s,100,1).Taken==1&&SizedWallet.Of(three,15,s,100,1).Taken==1,"US$ 10 e US$ 15: uma por vez");foreach(double big in new[]{25.0,50})Check(SizedWallet.Of(three,big,s,100,1).Taken==0&&SizedWallet.Of(three,big,s,100,1).Limit=="exposição","US$ "+big+" nao cabe no limite atual");
   var scaled=SizedWallet.Of(three,50,s,100,10);Check(scaled.Taken==2&&scaled.Limit=="saldo","com limites proporcionais, o saldo de US$ 100 so paga duas de US$ 50: "+scaled.Taken);
   Check(SizedWallet.Of(new[]{t(0,1,1),t(2,3,1),t(4,5,1)},15,s,100,1).Taken==3,"uma depois da outra cabem todas");
   var falls=new[]{t(0,1,4),t(2,3,-2),t(4,5,-1),t(6,7,-1),t(8,9,5)};var d=SizedWallet.Of(falls,5,s,100,1);Check(d.Taken==4&&d.Limit=="perdas seguidas"&&Near(d.Drawdown,4)&&Near(d.DrawdownPct,400.0/104),"queda desde o ponto mais alto e parada depois de tres perdas: "+d.Drawdown);
   Check(SizedWallet.Of(falls.Concat(new[]{t(1500,1501,5)}),5,s,100,1).Taken==5,"o dia seguinte libera de novo");Check(SizedWallet.Of(new[]{t(0,1,-10),t(2,3,1)},15,s,100,1).Limit=="perda diária","perda diaria");Check(SizedWallet.Of(new[]{t(0,1,-15),t(1500,1501,1)},15,s,100,1).Limit=="drawdown máximo","drawdown maximo para de vez");
   Check(SizedWallet.Start(PortfolioRules.Shared)==300&&SizedWallet.Start("Moderado")==100,"saldo inicial igual ao do Replay");
  }

  static void SizeScreen(){
   string data=NewFolder();
   using(var f=Open(data)){
    f.Show();f.Go("Laboratório",8);Check(f.sizeAdvice.Text.Contains("aba Estratégias")&&f.sizeResults.RowCount==0,"antes de comparar");FillLab(f);f.labBook.SelectedItem="Moderado";string key=f.ReplayKey(),state=State(f);int orders=f.queues.Count;var clock=Stopwatch.StartNew();f.RunLab();WaitLab(f);var r=f.lab;
    Console.WriteLine("  comparacao completa em "+clock.ElapsedMilliseconds+" ms, "+r.Cases.Count+" operacoes, fora da tela");Check(f.labIssue==null&&r.Sizes!=null&&r.Sizes.Trades>0&&f.sizeResults.RowCount==5&&f.sizeLimits.RowCount==5,"duas listas com os cinco valores: "+f.labIssue);
    var known=r.Cases.Where(c=>c.Ended&&c.Base[0].State==LabState.Closed).ToArray();var own=r.Sizes.Rows.Single(x=>x.Amount==r.Sizes.Current);if(known.Length==r.Sizes.Trades)Check(Math.Abs(own.Net-known.Sum(c=>c.Base[0].Net))<1e-9,"o valor atual repete a estrategia original");else Check(known.Length>r.Sizes.Trades,"nenhuma operacao a mais");
    Check(f.sizeResults.Rows.Cast<DataGridViewRow>().Count(x=>Convert.ToString(x.Cells[0].Value).Contains("atual"))==1&&f.sizeState.Text.Contains("Nada aqui muda o valor"),"valor atual marcado e aviso permanente");Check(f.ReplayKey()==key&&State(f)==state&&f.queues.Count==orders&&f.amount.Value==5,"nao muda parametros, carteiras, ordens nem o valor de entrada");
    string csv=Path.Combine(data,"t.csv");f.WriteSizes(csv);var lines=File.ReadAllLines(csv);int columns=lines[0].Split(',').Length;Check(lines.Length==6&&lines.All(l=>l.Split(new[]{"\",\""},StringSplitOptions.None).Length<=columns),"CSV com uma linha por valor");
    f.lab=LabReport.Run(new LabReport.Input{Book="Moderado",Source=LabReport.FromCaptures,Key="x",Frames=new MarketFrame[0],Settings=new ReplaySettings(),Trades=new LedgerPosition[0],Rejected=new ShadowStudy[0]});f.RenderSizes();Check(f.sizeResults.RowCount==0&&f.sizeAdvice.Text.Contains("Faltam capturas"),"sem capturas a lista fica vazia, com o motivo");f.closing=true;
   }
  }
  static void CapturesSizes(Action<string,int,int,double,Action<MainForm>> one){
   Action<MainForm> open=f=>{FillLab(f);f.Go("Laboratório",8);f.labBook.SelectedItem="Moderado";f.lab=LabReport.Run(f.LabInput());f.RenderSizes();};one("52-laboratorio-tamanhos",1920,1080,1,open);one("52-laboratorio-tamanhos-1366",1366,768,1,open);
  }
 }
}
