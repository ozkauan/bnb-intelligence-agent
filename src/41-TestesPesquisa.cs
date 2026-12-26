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
  public static void Run(){
   var sample=new NetworkRow{Chain="base",Address="id",Pair="p",Dex="x",Price=1,Liquidity=5000,Seen=DateTime.UtcNow};var demo=new NetworkExperiment{Initial=sample,Qty=5,Budget=5};var later=new NetworkRow{Chain="ethereum",Address="id",Pair="p",Dex="x",Price=2,Liquidity=5000,Seen=sample.Seen.AddSeconds(20)};if(demo.Exit(later).HasValue||demo.Exit(sample).HasValue)throw new Exception("Separação de redes");later.Chain="base";if(!(demo.Exit(later)>0))throw new Exception("Saída da simulação de rede");
   var now=DateTime.UtcNow;string ca="0x"+new string('1',40),pool="0x"+new string('2',40);
   var t=new Token{Address=ca,Pair=pool,Dex="dex",Source="test",ChartPair=pool,ChartSeen=now,Price=1.1,Liquidity=20000,Volume=300,Buys=2,Sells=3,Seen=now};
   t.Bars=Enumerable.Range(0,12).Select(i=>new Candle{Time=i*60,Low=.9,High=i==11?1.2:1,Open=.95,Close=i==11?1.1:1,Volume=i==11?20:5}).ToArray();
   var s=Analyze(t,10000,true);
   if(!s.Names.Contains("Breakout")||!s.Names.Contains("Liquidez crescente")||!s.Names.Contains("Carteiras observadas")||!(s.Vwap>0))throw new Exception("Indicadores");
   t.Bars[4].Time++;if(Analyze(t,null,false).Vwap.HasValue)throw new Exception("Lacunas no gráfico");
   var p=new StudyPoint{CA=ca,Pair=pool,Dex=t.Dex,Source=t.Source,Time=now.AddMinutes(-31),Px=1,Qty=5,Tax=0,Size=5,Gas=.01};
   t.Pair=ca;p.Observe(t,now);if(p.Done)throw new Exception("Troca de pool");t.Pair=pool;p.Observe(t,now);
   if(!p.Done||!(p.Net>0)||!(p.Stress<p.Net))throw new Exception("Pesquisa líquida");
   var missing=new StudyPoint{Time=now.AddMinutes(-33)};missing.Observe(null,now);if(!missing.Done||missing.Net.HasValue||missing.Raw.HasValue)throw new Exception("Sem dados");
   if(Shocks(5,.06,.8,1,t).Count()!=7||!TextStats(new[]{"BNB 币安","BNB 币安"}).Contains("BNB".ToLowerInvariant()))throw new Exception("Cenários");
  }
 }
}
