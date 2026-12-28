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
 public class ShadowStudy {
  public string Experiment;public string Id,Profile,Address,Pair,Dex,Source,Symbol,Reason,Config,Barrier="Nao observado";public Dictionary<string,string> RelatedProfiles=new Dictionary<string,string>();
  public DateTime Started,LastQuote,LastAttempt,RetryAt;public DateTime LastDirect;public int MissingStreak;public double Entry,Amount,Gas,Fee,Slip,TP,SL,MaxRaw,MinRaw;public double? BuyTax,SellTax,EntryLiq,Qty,LastRaw,LastNet;public bool Gap,Complete,Extreme;
  public StudyTrace Trace; // null in studies from before the quality of the refusals existed
  public int Samples,Misses;public Dictionary<string,double?> Raw=new Dictionary<string,double?>(),Net=new Dictionary<string,double?>();public Dictionary<string,string> Quality=new Dictionary<string,string>();public Dictionary<string,DateTime> HorizonQuote=new Dictionary<string,DateTime>();
  public static readonly int[] Horizons={5,15,30,60,120};
  public string Key {get{return Profile+"|"+ObservationResearch.Key(Address,Pair,Dex);}}
  public static ShadowStudy Start(string profile,Token t,string reason,string config,double amount,double gas,double fee,double slip,double tp,double sl,DateTime now){
   var a=new ShadowStudy{Id=Guid.NewGuid().ToString("N"),Profile=profile,Address=t.Address,Pair=t.Pair,Dex=t.Dex,Source=t.Source,Symbol=t.Symbol,Reason=reason,Config=config,Started=now,LastQuote=t.Seen,Entry=t.Price.Value,Amount=amount,Gas=gas,Fee=fee,Slip=slip,TP=tp,SL=sl,BuyTax=t.EffectiveBuyTax,SellTax=t.EffectiveSellTax,EntryLiq=t.Liquidity};
   if(a.BuyTax>=0&&a.BuyTax<100&&a.SellTax>=0&&a.SellTax<100&&amount>0&&gas>=0&&fee>=0&&fee<100&&slip>=0&&slip<100&&ObservationResearch.Positive(t.Liquidity)){double net=PaperMath.Buy(amount,gas,fee,slip,a.BuyTax,t.Liquidity);if(net>0)a.Qty=net/a.Entry;}
   return a;
  }
  public bool Apply(Token t,DateTime now){
   if(Complete)return false;bool changed=false;double? raw=null,net=null;string quality=null;
   if(t!=null&&ObservationResearch.SamePair(Pair,Dex,t)&&string.Equals(Address,t.Address,StringComparison.OrdinalIgnoreCase)&&t.Source==Source&&ObservationResearch.MarketQuote(t)&&t.Seen>LastQuote&&t.Seen>=Started&&now-t.Seen<=TimeSpan.FromSeconds(60)&&t.Seen<=Started.AddMinutes(125)){
    raw=(t.Price.Value/Entry-1)*100;if(!double.IsInfinity(raw.Value)&&!double.IsNaN(raw.Value)){
     if(t.Seen-LastQuote>TimeSpan.FromSeconds(90))Gap=true;LastQuote=t.Seen;Samples++;LastRaw=raw;LastNet=null;changed=true;
     if(raw<=-99||raw>=900){quality="Extremo bruto nao validado";Extreme=true;Gap=true;}
     else if(!(t.Volume>0)||!(t.Buys+t.Sells>0)){quality="Atividade nao confirmada";Gap=true;}
     else{quality="Bruto amostral";MaxRaw=Math.Max(MaxRaw,raw.Value);MinRaw=Math.Min(MinRaw,raw.Value);
      if(Qty.HasValue&&SellTax.HasValue&&t.Liquidity>0){net=(PaperMath.Sell(Qty.Value*t.Price.Value,Gas,Fee,Slip,SellTax,t.Liquidity,false)/Amount-1)*100;LastNet=net;}
      if(Barrier=="Nao observado"&&net.HasValue&&(net.Value>=TP||net.Value<=-SL))Barrier=Gap?"Indeterminado: lacunas":net.Value>=TP?"TP primeiro observado":"SL primeiro observado";
     }
    }
   }
   foreach(int h in Horizons){string k=h.ToString(CultureInfo.InvariantCulture);if(Quality.ContainsKey(k))continue;var target=Started.AddMinutes(h);var end=target.AddMinutes(h<=15?2:5);
    if(raw.HasValue&&quality!=null&&t.Seen>=target&&t.Seen<=end){Raw[k]=raw;Net[k]=net;Quality[k]=quality;HorizonQuote[k]=t.Seen;changed=true;}
    else if(now>end){Raw[k]=null;Net[k]=null;Quality[k]="Sem cotacao na janela";Misses++;changed=true;}
   }
   if(Quality.Count==Horizons.Length){Complete=true;if(Barrier=="Nao observado"&&(!Qty.HasValue||Gap||Samples==0))Barrier="Indeterminado: custos/cotacoes";changed=true;}
   return changed;
  }
 }
}
