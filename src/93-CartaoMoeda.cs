using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // One price of the dollar in another currency, at one moment of the past or now. The record of every operation stays in dollars: this only changes what the card writes.
 public sealed class CardRate {
  public string Code,Source;public double PerUsd;public DateTime At;
  public static readonly string[] Codes={"USD","BRL","BNB","SOL","ETH"},Labels={"US$","R$","BNB","SOL","ETH"};
  public static string Clean(string code){return Codes.Contains(code)?code:"USD";}
  // Amounts use the same notation as the rest of the program. A coin keeps four significant digits, because most results are a small part of one coin.
  public string Money(double? usd,bool sign){
   if(!Fmt.Known(usd)||!(PerUsd>0))return Fmt.None;double v=usd.Value*PerUsd;string head=usd<0?"-":sign&&usd>0?"+":"";v=Math.Abs(v);if(Math.Abs(usd.Value)<.005){head="";v=0;}
   var inv=CultureInfo.InvariantCulture;if(Code=="BRL")return head+"R$"+v.ToString("#,0.00",inv);int digits=v==0?2:Math.Max(2,Math.Min(8,3-(int)Math.Floor(Math.Log10(v))));return head+v.ToString("#,0."+new string('0',Math.Min(2,digits))+new string('#',Math.Max(0,digits-2)),inv)+" "+Code;
  }
  // What was used, so that anyone can check it at the source.
  public string Words{get{var at=At.ToLocalTime();var inv=CultureInfo.InvariantCulture;return (Code=="BRL"?"US$1 = R$"+PerUsd.ToString("0.0000",inv):"1 "+Code+" = US$"+(1/PerUsd).ToString("#,0.00",inv))+", "+Source+", "+at.ToString("dd/MM/yyyy HH:mm");}}
 }

 // Two public sources, asked only when a person chooses another currency. Neither is used by the engine, so its limits of requests are never touched.
 // Coins: the candle of one minute of Binance (pair with USDT). Real: PTAX, the official rate of the Central Bank of Brazil. Nothing about the operation is sent but the minute.
 public static class CardRates {
  public const string MarketHost="data-api.binance.vision",BankHost="olinda.bcb.gov.br";const int MaxBytes=262144,TimeoutMs=8000,DeadlineMs=12000;
  static readonly Dictionary<string,CardRate> Known=new Dictionary<string,CardRate>();
  internal static Func<Uri,string> Read=Ask; // tests answer here
  internal static void Forget(){lock(Known)Known.Clear();}
  static DateTime Minute(DateTime t){t=t.ToUniversalTime();return new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerMinute,DateTimeKind.Utc);}
  // The price that was already known at that moment. Blocks: never call it from the interface. Throws with a reason when there is no price that can be proven.
  public static CardRate Get(string code,DateTime when){
   if(code=="USD"||!CardRate.Codes.Contains(code))throw new ArgumentException("moeda");when=Minute(when);if(when>DateTime.UtcNow.AddMinutes(2))throw new InvalidDataException("Não existe cotação de um momento futuro.");
   string key=code+when.Ticks;CardRate r;lock(Known)if(Known.TryGetValue(key,out r))return r;r=code=="BRL"?Bank(when):Market(code,when);lock(Known){if(Known.Count>500)Known.Clear();Known[key]=r;}return r;
  }
  // The opening of the minute: the last price before the operation, never one from after it. The minute may not exist yet, so the one before is accepted too.
  static CardRate Market(string code,DateTime when){
   long ms=(long)(when-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds;var inv=CultureInfo.InvariantCulture;
   var all=Json(Read(new Uri("https://"+MarketHost+"/api/v3/klines?symbol="+code+"USDT&interval=1m&startTime="+(ms-5*60000).ToString(inv)+"&endTime="+ms.ToString(inv)+"&limit=6"))) as IList;if(all==null)throw new InvalidDataException("A Binance respondeu algo que não é cotação.");
   CardRate best=null;foreach(var x in all){var c=x as IList;if(c==null||c.Count<5)continue;double open;long at;if(!long.TryParse(Convert.ToString(c[0],inv),NumberStyles.Integer,inv,out at)||!double.TryParse(Convert.ToString(c[1],inv),NumberStyles.Float,inv,out open)||!(open>0)||double.IsInfinity(open)||at>ms||at<ms-5*60000)continue;var time=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(at);if(best==null||time>best.At)best=new CardRate{Code=code,PerUsd=1/open,At=time,Source="Binance, par com USDT"};}
   if(best==null)throw new InvalidDataException("A Binance não tem a cotação daquele minuto.");return best;
  }
  // The Central Bank publishes on working days, in the time of Brasília. The last bulletin before the operation counts, at most ten days old.
  static CardRate Bank(DateTime when){
   var inv=CultureInfo.InvariantCulture;var here=when.AddHours(-3);Func<DateTime,string> day=d=>"'"+d.ToString("MM-dd-yyyy",inv)+"'";
   var root=Json(Read(new Uri("https://"+BankHost+"/olinda/servico/PTAX/versao/v1/odata/CotacaoDolarPeriodo(dataInicial=@dataInicial,dataFinalCotacao=@dataFinalCotacao)?@dataInicial="+day(here.AddDays(-10))+"&@dataFinalCotacao="+day(here.AddDays(1))+"&$top=100&$format=json&$select=cotacaoVenda,dataHoraCotacao"))) as IDictionary<string,object>;object list;var all=root==null||!root.TryGetValue("value",out list)?null:list as IList;if(all==null)throw new InvalidDataException("O Banco Central respondeu algo que não é cotação.");
   CardRate best=null;foreach(var x in all){var c=x as IDictionary<string,object>;object price,at;DateTime time;double v;if(c==null||!c.TryGetValue("cotacaoVenda",out price)||!c.TryGetValue("dataHoraCotacao",out at)||!DateTime.TryParse(Convert.ToString(at,inv),inv,DateTimeStyles.None,out time)||!double.TryParse(Convert.ToString(price,inv),NumberStyles.Float,inv,out v)||!(v>0)||double.IsInfinity(v)||time>here||time<here.AddDays(-10))continue;var utc=DateTime.SpecifyKind(time.AddHours(3),DateTimeKind.Utc);if(best==null||utc>best.At)best=new CardRate{Code="BRL",PerUsd=v,At=utc,Source="PTAX venda, Banco Central"};}
   if(best==null)throw new InvalidDataException("O Banco Central não tem cotação até aquele momento.");return best;
  }
  static object Json(string text){try{return new JavaScriptSerializer{MaxJsonLength=MaxBytes*2,RecursionLimit=20}.DeserializeObject(text);}catch(Exception){return null;}}
  static string Ask(Uri uri){
   var clock=Stopwatch.StartNew();var q=(HttpWebRequest)WebRequest.Create(PublicApi.Route==null?uri:PublicApi.Route(uri));q.ConnectionGroupName="cartao";q.Timeout=q.ReadWriteTimeout=TimeoutMs;q.AllowAutoRedirect=false;q.UserAgent="BNB-Intelligence-Research/1.0";q.Accept="application/json";
   try{using(var h=(HttpWebResponse)q.GetResponse()){
    if(h.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException("A fonte da cotação respondeu "+(int)h.StatusCode+".");
    using(var from=h.GetResponseStream())using(var to=new MemoryStream()){var part=new byte[8192];int n;while((n=from.Read(part,0,part.Length))>0){if(to.Length+n>MaxBytes)throw new InvalidDataException("A fonte da cotação respondeu demais.");if(clock.ElapsedMilliseconds>DeadlineMs)throw new TimeoutException("A fonte da cotação demorou demais.");to.Write(part,0,n);}return Encoding.UTF8.GetString(to.ToArray());}
   }}catch(WebException e){var h=e.Response as HttpWebResponse;string why=h==null?"A fonte da cotação não respondeu.":"A fonte da cotação recusou ("+(int)h.StatusCode+").";if(h!=null)h.Close();throw new InvalidDataException(why,e);}
  }
 }
}
