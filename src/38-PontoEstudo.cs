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
 public class StudyPoint{
  public string CA,Pair,Dex,Source,Symbol,Config,Tags,Creator,Profile,Blocker;
  public string[] Wallets;public DateTime Time,End;public double Px,Size,Gas,Fee,Slip;public double? Liq,MC,Age,Top,Qty,Tax,Raw,Net,Stress;
  public bool Done;public string State;
  public void Observe(Token t,DateTime now){
   if(Done||now<Time.AddMinutes(30))return;
   if(now>Time.AddMinutes(32)){Done=true;State="Sem preço confirmado na janela";return;}
   if(t==null||t.Address!=CA||t.Source!=Source||!ObservationResearch.SamePair(Pair,Dex,t)||!ObservationResearch.MarketQuote(t)||t.Seen<Time.AddMinutes(30)||now-t.Seen>TimeSpan.FromSeconds(30)||t.Seen>now||!(t.Volume>0)||!(t.Buys+t.Sells>0))return;
   double ratio=t.Price.Value/Px;if(ratio>=10||ratio<=.01){State="Extremo aguardando validação";return;}
   Done=true;End=t.Seen;Raw=(ratio-1)*100;State="Somente bruto";
   if(!(Qty>0)||!(t.Liquidity>0)||!Tax.HasValue)return;
   double gross=t.Price.Value*Qty.Value;
   Net=PaperMath.Sell(gross,Gas,Fee,Slip,Tax,t.Liquidity,false)-Size;
   Stress=PaperMath.Sell(gross*.97,Gas*3,Fee,Math.Min(99,Slip+2),Tax,t.Liquidity*.5,false)-Size;
   State="Estimativa com taxas de entrada congeladas";
  }
 }
}
