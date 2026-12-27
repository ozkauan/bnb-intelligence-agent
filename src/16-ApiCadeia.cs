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
 public static partial class PublicApi {
  public static Token Migration(Token t){
   t.MigrationSeen=DateTime.UtcNow;t.Migrated=null;
   try{
    var raw=Convert.ToString(Rpc("eth_call",new object[]{new {to="0xF251F83e40a78868FcfA3FA4599Dad6494E46034",data="0x1f69565f"+Topic(t.Address).Substring(2)},"latest"}));
    DecodeMigration(t,raw);
   }catch(Exception e){t.MigrationEvidence="Four.meme ND: "+e.Message;}
   return t;
  }
  public static Token DecodeMigration(Token t,string raw){t.Migrated=null;
    if(raw==null||!Regex.IsMatch(raw,@"^0x[0-9a-fA-F]{768,}$")||raw.Length<770)throw new Exception("Resposta ABI incompleta");
    string version=raw.Substring(2,64).TrimStart('0'),manager="0x"+raw.Substring(2+64+24,40).ToLowerInvariant(),flag=raw.Substring(2+64*11,64).TrimStart('0');
    bool known=(version=="1"&&manager=="0xec4549cadce5da21df6e6422d448034b5233bfbc")||(version=="2"&&manager=="0x5c952063c7fc8610ffdb798152d69f0b9550762b");
    if(!known){t.MigrationEvidence="Nao identificado como Four.meme pelo Helper3; outras origens nao verificadas.";return t;}
    if(flag!=""&&flag!="1")throw new Exception("Flag ABI invalida");
    t.CurveProgress=CurveShare(raw);
    t.Migrated=flag=="1";t.MigrationEvidence=t.Migrated.Value?"Four.meme: liquidityAdded=true (migracao confirmada)":"Four.meme: liquidityAdded=false (na curva)";
   return t;
  }
  // Words 9 and 10 of the same answer: funds raised and funds needed to leave the curve. Display only.
  static double? CurveShare(string raw){
   double? funds=MultiEvidence.UInt256("0x"+raw.Substring(2+64*9,64)),goal=MultiEvidence.UInt256("0x"+raw.Substring(2+64*10,64));
   return funds>=0&&goal>0&&funds<=goal*1.01?(double?)Math.Min(100,funds.Value/goal.Value*100):null;
  }
  public static Token Chart(Token t,bool priority=false){
   t.Bars=null;t.ChartSeen=DateTime.UtcNow;t.ChartPair=t.Pair;t.Structure="ND";t.CandleCount=0;t.ChartEvidence="Sem candles";t.FibRetracement=t.VolumeRatio=t.Uniformity=t.Support=t.Resistance=null;
   if(!IsAddress(t.Pair))return t;
   try{
    DateTime chartStamp;var response=GetStamped("https://api.geckoterminal.com/api/v2/networks/bsc/pools/"+t.Pair+"/ohlcv/minute?aggregate=1&limit=40&currency=usd&token="+t.Address,out chartStamp,priority);t.ChartSeen=chartStamp;
    var rows=A(V(V(V(response,"data"),"attributes"),"ohlcv_list"));var candles=new List<Candle>();long now=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;
    foreach(var row in rows){var vals=A(row);if(vals.Count<6)continue;double[] v=new double[6];bool ok=true;for(int i=0;i<6;i++)if(!double.TryParse(Convert.ToString(vals[i],Inv),NumberStyles.Float,Inv,out v[i])||double.IsInfinity(v[i])||double.IsNaN(v[i]))ok=false;
      if(ok&&v[0]>now-5400&&v[0]+60<=now&&v[1]>0&&v[2]>0&&v[3]>0&&v[4]>0&&v[5]>=0)candles.Add(new Candle{Time=(long)v[0],Open=v[1],High=v[2],Low=v[3],Close=v[4],Volume=v[5]});}
    // Avoid comparing quote-token candles or a stale market with the base-token quote.
    if(candles.Count>0){var recent=candles.OrderByDescending(x=>x.Time).First();if(now-recent.Time>300||!t.Price.HasValue||recent.Close/t.Price.Value>3||recent.Close/t.Price.Value<0.333)throw new Exception("Candles desatualizados ou par divergente");}
    ChartResearch.Analyze(t,candles);t.Bars=candles.GroupBy(x=>x.Time).Select(x=>x.First()).OrderBy(x=>x.Time).ToArray();
   }catch(Exception e){t.ChartEvidence="GeckoTerminal OHLCV ND: "+e.Message;}
   return t;
  }
  // About 5 minutes at 0.45s per block (measured in December 2026). The former 150 blocks had shrunk to 67 seconds.
  const long ChainWindow=666;
  public static Token Investigate(Token t){
   t.ChainSeen=DateTime.MinValue;t.RecentRecipients=null;t.PeakBlockRecipients=null;t.CreatorRecipients=null;t.MultiRecipientTx=null;t.CreatorOverlap=null;t.TransferEvents=null;t.PeakBlockShare=null;t.RepeatedRecipientShare=null;
   if(!IsAddress(t.Pair)){t.ChainEvidence="Par sem endereco EVM verificavel.";return t;}
   try{
    var tip=Convert.ToInt64(Convert.ToString(Rpc("eth_blockNumber",new object[0])).Substring(2),16);
    var start="0x"+Math.Max(0,tip-ChainWindow).ToString("x");var end="0x"+tip.ToString("x");
    const string transfer="0xddf252ad1be2c89b69c2b068fc378daa952ba7f163c4a11628f55a4df523b3ef";
    var rows=A(Rpc("eth_getLogs",new object[]{new {address=t.Address,fromBlock=start,toBlock=end,topics=new[]{transfer,Topic(t.Pair)}}}));
    rows=rows.Where(x=>IsAddress(Recipient(x))).ToList();
    t.Links=ReadLinks(rows,"Pool");t.LinksAt=DateTime.UtcNow;t.TransferEvents=rows.Count;
    t.RecentRecipients=rows.Select(Recipient).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    t.PeakBlockRecipients=rows.GroupBy(x=>S(x,"blockNumber")).Select(g=>g.Select(Recipient).Where(IsAddress).Distinct().Count()).DefaultIfEmpty(0).Max();
    t.MultiRecipientTx=rows.Where(x=>!string.IsNullOrEmpty(S(x,"transactionHash"))).GroupBy(x=>S(x,"transactionHash")).Count(g=>g.Select(Recipient).Distinct(StringComparer.OrdinalIgnoreCase).Count()>=2);
    t.PeakBlockShare=EvidenceResearch.Share(t.PeakBlockRecipients??0,t.RecentRecipients??0);
    t.RepeatedRecipientShare=EvidenceResearch.Share(rows.GroupBy(Recipient,StringComparer.OrdinalIgnoreCase).Count(g=>g.Count()>1),t.RecentRecipients??0);
    t.ChainSeen=DateTime.UtcNow;
    t.ChainEvidence="PublicNode BSC: Transfer do par, blocos "+start+" a "+end+"; "+rows.Count+" eventos. Destinatarios distintos na janela: "+t.RecentRecipients+"; maximo no mesmo bloco: "+t.PeakBlockRecipients+". Transacoes com >=2 destinatarios: "+t.MultiRecipientTx+". Concentracao no bloco: "+(t.PeakBlockShare.HasValue?t.PeakBlockShare.Value.ToString("F1",Inv)+"%":"ND")+" dos destinos unicos; destinos com transferencias repetidas: "+(t.RepeatedRecipientShare.HasValue?t.RepeatedRecipientShare.Value.ToString("F1",Inv)+"%":"ND")+". Nao representa percentual de supply, compras coordenadas, bots, bundle ou identidade.";
    if(IsAddress(t.Creator))try{
      var cr=A(Rpc("eth_getLogs",new object[]{new {address=t.Address,fromBlock=start,toBlock=end,topics=new[]{transfer,Topic(t.Creator)}}}));
      t.Links.AddRange(ReadLinks(cr,"Criador"));t.CreatorRecipients=cr.Select(Recipient).Where(IsAddress).Distinct().Count();
      var a=new HashSet<string>(rows.Select(Recipient).Where(IsAddress),StringComparer.OrdinalIgnoreCase);if(a.Count>0)t.CreatorOverlap=100.0*cr.Select(Recipient).Where(IsAddress).Distinct().Count(a.Contains)/a.Count;
      t.ChainEvidence+=" Destinatarios diretos do creator: "+t.CreatorRecipients+". Coincidencia entre destinatarios do par e do creator: "+(t.CreatorOverlap.HasValue?t.CreatorOverlap.Value.ToString("F1",Inv)+"%":"ND")+". Nao prova insiders; janela limitada.";
    }catch{t.ChainEvidence+=" Transferencias do creator indisponiveis.";}
   }catch(Exception e){t.ChainEvidence="RPC sem dados: "+e.Message;}
   return t;}

 }
}
