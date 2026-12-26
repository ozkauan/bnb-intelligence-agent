using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public class Candle {public long Time;public double Open,High,Low,Close,Volume;}
 public static class EvidenceResearch{
  public static double? Share(int numerator,int denominator){return denominator>0?(double?)(100.0*numerator/denominator):null;}
  public static string ChainGate(Token t){
   if(!t.RecentChain||!t.RecentRecipients.HasValue||!t.TransferEvents.HasValue)return "Aguardando evidencias BSC";
   if(t.TransferEvents<5||t.RecentRecipients<3)return "Amostra BSC pequena (<5 transferencias / 3 destinos)";
   if(!t.CreatorRecipients.HasValue||!t.CreatorOverlap.HasValue)return "Vinculos creator ainda nao verificados";
   if(t.CreatorOverlap>=25)return "Sobreposicao creator / destinatarios (indicio)";
   if(t.PeakBlockRecipients>=8&&t.PeakBlockShare>=50)return "Concentracao de destinatarios em bloco (indicio)";
   if(t.MultiRecipientTx>=3&&t.RepeatedRecipientShare>=50)return "Padrao repetido de destinatarios (indicio)";
   return null;
  }
  public static bool CostsFit(double amount,double gas,double fee,double slip,double? buyTax,double? sellTax,double? liquidity,double stop){
   if(amount<=0||!buyTax.HasValue||!sellTax.HasValue||!liquidity.HasValue||liquidity<=0)return false;
   double net=PaperMath.Buy(amount,gas,fee,slip,buyTax,liquidity);double back=PaperMath.Sell(net,gas,fee,slip,sellTax,liquidity,false);return net>0&&back>0&&(amount-back)/amount*100<stop;
  }
 }
 public static class ChartResearch{
  public static void Analyze(Token t,List<Candle> candles){
   var a=candles.OrderBy(x=>x.Time).GroupBy(x=>x.Time).Select(g=>g.First()).ToArray();t.CandleCount=a.Length;t.Structure="ND";t.ChartEvidence="Candles fechados de 1min: "+a.Length;
   if(a.Length<12)return;
   var prev=a.Skip(a.Length-12).Take(6).ToArray();var last=a.Skip(a.Length-6).ToArray();
   double ph=prev.Max(x=>x.High),pl=prev.Min(x=>x.Low),lh=last.Max(x=>x.High),ll=last.Min(x=>x.Low),close=last.Last().Close;
   t.Support=Math.Min(pl,ll);t.Resistance=Math.Max(ph,lh);
   t.Structure=lh>ph&&ll>pl?"Alta HH/HL":lh<ph&&ll<pl?"Baixa LH/LL":close>ph?"Rompimento alta":close<pl?"Rompimento baixa":"Lateral / indefinida";
   double pv=prev.Sum(x=>x.Volume);t.VolumeRatio=pv>0?(double?)(last.Sum(x=>x.Volume)/pv):null;
   if(lh>pl)t.FibRetracement=Math.Max(0,(lh-close)/(lh-pl)*100);else t.FibRetracement=null;
   var bodies=last.Select(x=>Math.Abs(x.Close-x.Open)/Math.Max(1e-30,x.Open)).Where(x=>x>0).ToArray();
   if(bodies.Length>=5){double avg=bodies.Average();t.Uniformity=avg>0?(double?)(Math.Sqrt(bodies.Average(x=>(x-avg)*(x-avg)))/avg):null;}
   t.ChartEvidence+=" | janelas de 6min; estrutura aproximada, nao pivots confirmados. Uniformidade de corpos e apenas indicio.";
  }
 }
}
