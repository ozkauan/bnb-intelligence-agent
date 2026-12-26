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
 public static partial class ResearchTests{
  public static IEnumerable<string> Shocks(double a,double g,double f,double d,Token t){
   var labels=new[]{"Preço estável","Gas triplo","Atraso e queda de 10%","MEV hipotético +3 pp de desvio","Retirada de 95% da liquidez","Sem saída • perda potencial","Falha antes da compra • gas"};
   for(int i=0;i<labels.Length;i++){double gas=i==1?3*g:g,slip=Math.Min(99,d+(i==3?3:0));
    double net=PaperMath.Buy(a,gas,f,slip,t.EffectiveBuyTax,t.Liquidity);
    double gross=net*(i==2?.9:1);
    double exit=PaperMath.Sell(gross,gas,f,slip,t.EffectiveSellTax,t.Liquidity*(i==4?.05:1),i==5);
    yield return labels[i]+"    "+(i==6?-gas:exit-a).ToString("+0.000;-0.000;0.000",CultureInfo.InvariantCulture)+" USD";
   }
  }
 }
}
