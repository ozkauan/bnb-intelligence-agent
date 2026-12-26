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
 // One rule set for the live paper book and the replay, so the two cannot drift apart.
 public static class ExitRules {
  public static double Whole(Position p,double sell){double initial=Math.Max(p.InitialCost,p.Cost);return (p.Proceeds+sell-initial)/initial*100;}
  public static string Close(Position p,double net,double whole,double? liquidity,bool alert,double minutes,double takeProfit,double stop,double trail,bool dynamicExit){
   if(alert)return "Alerta contrato";
   if(net<=-stop)return "Stop loss";
   if(minutes>=StudyRules.Duration(p.MaxMinutes))return "Prazo "+StudyRules.Duration(p.MaxMinutes)+"min";
   bool active=dynamicExit&&p.Strategy!=null;
   if(active&&p.EntryLiquidity>0&&liquidity.HasValue&&liquidity<p.EntryLiquidity*.5)return "Liquidez caiu mais de 50%";
   if(dynamicExit&&p.Partial&&whole<p.PeakPnl-trail)return "Trailing stop";
   if(!active&&net>=takeProfit)return "Take profit";
   return null;
  }
  public static bool TakePartial(Position p,double net,double takeProfit,bool dynamicExit){return dynamicExit&&p.Strategy!=null&&net>=takeProfit&&!p.Partial;}
 }
 public static class PaperMath{
  public static double Impact(double a,double? liq){return liq.HasValue&&liq>0?a/(liq.Value/2+a):1;}
  public static double Buy(double a,double gas,double fee,double slip,double? tax,double? liq){double net=Math.Max(0,a-gas-a*fee/100)*(1-slip/100)*(1-Math.Max(0,Math.Min(100,tax??0))/100);return net*(1-Impact(net,liq));}
  public static double Sell(double gross,double gas,double fee,double slip,double? tax,double? liq,bool blocked){if(blocked)return 0;return Math.Max(0,gross*(1-Impact(gross,liq))*(1-slip/100)*(1-Math.Max(0,Math.Min(100,tax??0))/100)-gross*fee/100-gas);}
  public static string FillFailure(DateTime queued,DateTime now,DateTime observed,double before,double? after,double tolerance,bool eligible,bool duplicate){
   if(duplicate)return "Ordem duplicada";
   if(now-queued>TimeSpan.FromMinutes(3))return "Expirou: latencia";
   if(!after.HasValue||after<=0||before<=0||observed<=queued||now-observed>TimeSpan.FromMinutes(2))return "Sem cotacao nova / desatualizada";
   if(!eligible)return "Setup mudou antes do fill";
   if(Math.Abs(after.Value/before-1)*100>tolerance)return "Desvio acima da tolerancia";
   return null;
  }
  public static double Drawdown(IEnumerable<double> series){double peak=0,dd=0;foreach(double value in series){peak=Math.Max(peak,value);if(peak>0)dd=Math.Max(dd,(peak-value)/peak*100);}return dd;}
  public static string Factor(IEnumerable<double> values){double win=values.Where(x=>x>0).Sum(),loss=-values.Where(x=>x<0).Sum();return loss>0?(win/loss).ToString("F2",CultureInfo.InvariantCulture):win>0?"Sem perdas":"ND";}
 }
}
