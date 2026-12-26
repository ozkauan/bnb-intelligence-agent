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
 public class LinkRow {public string Wallet,Block,Tx,Origin;}
 public class NetworkRow {public string Chain,Address,Pair,Symbol,Dex;public double Price;public double? Liquidity,Volume,Change;public DateTime Seen;}
 public static partial class PublicApi{
  static List<LinkRow> ReadLinks(IEnumerable<object> rows,string origin){
   return rows.Where(o=>IsAddress(Recipient(o))).Take(500).Select(o=>new LinkRow{Wallet=Recipient(o),Block=S(o,"blockNumber"),Tx=S(o,"transactionHash"),Origin=origin}).ToList();
  }
  public static List<NetworkRow> Explore(string query){
   var data=Get("https://api.dexscreener.com/latest/dex/search?q="+Uri.EscapeDataString(query));
   var markets=new[]{"bsc","base","ethereum","solana"};
   return A(V(data,"pairs")).Where(o=>markets.Contains(S(o,"chainId"))&&N(o,"priceUsd")>0).Select(o=>new NetworkRow{Chain=S(o,"chainId"),Pair=S(o,"pairAddress"),Address=S(V(o,"baseToken"),"address"),Symbol=S(V(o,"baseToken"),"symbol"),Dex=S(o,"dexId"),Price=N(o,"priceUsd").Value,Liquidity=N(V(o,"liquidity"),"usd"),Change=N(V(o,"priceChange"),"m5"),Volume=N(V(o,"volume"),"m5"),Seen=DateTime.UtcNow}).Where(q=>q.Address.Length>0&&q.Pair.Length>0).Take(30).ToList();
  }
  public static string Social(string query){
   var bearer=Environment.GetEnvironmentVariable("BNB_X_BEARER");
   if(string.IsNullOrWhiteSpace(bearer))return "X desligado. Defina BNB_X_BEARER no Windows e reinicie para usar sua própria API. Alternativa gratuita: cole textos públicos no campo local.";
   var req=(HttpWebRequest)WebRequest.Create("https://api.x.com/2/tweets/search/recent?max_results=25&tweet.fields=created_at,author_id&query="+Uri.EscapeDataString(query));
   req.AllowAutoRedirect=false;req.Timeout=9000;req.ReadWriteTimeout=9000;req.Headers[HttpRequestHeader.Authorization]="Bearer "+bearer;
   using(var resp=req.GetResponse())using(var reader=new StreamReader(resp.GetResponseStream())){
    var rows=A(V(Serializer().DeserializeObject(reader.ReadToEnd()),"data"));
    if(rows.Count==0)return "Sem publicações retornadas.";
    var sample=rows.Select(o=>S(o,"text")).ToArray();var now=DateTime.UtcNow;
    var times=rows.Select(o=>{DateTime dt;return DateTime.TryParse(S(o,"created_at"),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out dt)?dt:DateTime.MinValue;}).ToArray();
    return "X • amostra de até 25 resultados. Autores distintos "+rows.Select(o=>S(o,"author_id")).Distinct().Count()+". Últimos 5 min "+times.Count(x=>x>now.AddMinutes(-5))+" / 5 min anteriores "+times.Count(x=>x>now.AddMinutes(-10)&&x<=now.AddMinutes(-5))+". Amostra truncada.\n"+ResearchTests.TextStats(sample);
   }
  }
 }
}
