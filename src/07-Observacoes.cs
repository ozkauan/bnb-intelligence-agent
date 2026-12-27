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
 public static class ObservationResearch {
  public const string CurrentEngine="V7.4";
  public static bool ProvenanceEngine(string engine){return engine==CurrentEngine||engine=="V7.3"||engine=="V7.2"||engine=="V7.0"||engine=="V6.0"||engine=="V5.9"||engine=="V5.8"||engine=="V5.7"||engine=="V5.6"||engine=="V5.5"||engine=="V5.4";}
  public static bool Positive(double? n){return n.HasValue&&n.Value>0&&!double.IsNaN(n.Value)&&!double.IsInfinity(n.Value);}
  public static string Key(string ca,string pair,string dex){return (ca??"").ToLowerInvariant()+"|"+(pair??"").ToLowerInvariant()+"|"+(dex??"").ToLowerInvariant();}
  public static string Key(Token t){return Key(t.Address,t.Pair,t.Dex);}
  public static bool SamePair(string pair,string dex,Token t){return t!=null&&PoolIdentity.Research(pair,dex)&&string.Equals(pair,t.Pair,StringComparison.OrdinalIgnoreCase)&&string.Equals(dex,t.Dex,StringComparison.OrdinalIgnoreCase);}
  public static bool MarketQuote(Token t){return t!=null&&PublicApi.IsAddress(t.Address)&&PoolIdentity.Research(t.Pair,t.Dex)&&!string.Equals(t.Address,t.Pair,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(t.Source)&&Positive(t.Price)&&Positive(t.Liquidity);}
  public static bool Comparable(Observation o){return ProvenanceEngine(o.Engine)&&PublicApi.IsAddress(o.Address)&&(PublicApi.IsAddress(o.Pair)||(o.Engine==CurrentEngine||o.Engine=="V7.3"||o.Engine=="V7.2"||o.Engine=="V7.0"||o.Engine=="V6.0"||o.Engine=="V5.9"||o.Engine=="V5.8"||o.Engine=="V5.7"||o.Engine=="V5.6")&&PoolIdentity.Id32(o.Pair,o.Dex))&&!string.IsNullOrWhiteSpace(o.Dex)&&!string.IsNullOrWhiteSpace(o.Source)&&Positive(o.Price)&&Positive(o.Liquidity)&&o.QuoteSeen!=DateTime.MinValue&&o.QuoteSeen<=o.Time&&o.Time-o.QuoteSeen<=TimeSpan.FromMinutes(2);}
  public static string Id(Observation o){return (o.Address??"").ToLowerInvariant()+"|"+o.Time.ToUniversalTime().Ticks+"|"+(o.Kind??"legado")+"|"+(o.Reason??"");}
  public static string Category(string reason){
   if(string.IsNullOrEmpty(reason))return "Elegivel";
   if(reason.StartsWith("Falha de fonte"))return "Falha de fonte";
   if(reason.StartsWith("COMPRA VIRTUAL"))return "Compra virtual";
   if(reason.StartsWith("Observando"))return "Observacao previa";
   if(reason.StartsWith("Ordem virtual"))return "Ordem em fila";
   if(reason.Contains("GoPlus")||reason.Contains("nao verificado")||reason.Contains("nao verificadas")||reason.Contains("dados ausentes")||reason.StartsWith("Aguardando evidencias")||reason.StartsWith("Aguardando candles")||reason.Contains("nao verificados")||reason.Contains("nao verificadas")||reason.Contains("insuficiente")&&reason.Contains("Distribuicao"))return reason.StartsWith("Falha")?"Falha de fonte":"Dados pendentes";
   if(reason.Contains("Cotacao")||reason.Contains("cotacao")||reason.Contains("Par original")||reason.Contains("Par de origem"))return "Cotacao / qualidade";
   if(reason.Contains("cancelada")||reason.Contains("latencia")||reason.Contains("desvio")||reason.Contains("Desvio")||reason.Contains("fill")||reason.Contains("Ordem duplicada")||reason.Contains("Simulacao rejeitada"))return "Execucao simulada";
   if(reason.Contains("contrato")||reason.Contains("Concentracao")||reason.Contains("Impostos")||reason.Contains("creator")||reason.Contains("indicio"))return "Risco";
   if(reason.Contains("Limite")||reason.Contains("Saldo")||reason.Contains("Ja operado"))return "Limite / carteira";
   return "Filtro estrategico";
  }
  public static bool Due(Observation o,int mins,DateTime now){return Comparable(o)&&!(mins==30?o.Return30.HasValue||o.Miss30:o.Return120.HasValue||o.Miss120)&&now>=o.Time.AddMinutes(mins)&&now<=o.Time.AddMinutes(mins+5);}
  public static DateTime Deadline(Observation o,DateTime now){return Due(o,30,now)?o.Time.AddMinutes(35):o.Time.AddMinutes(125);}
  public static string State(Observation o,int mins){
   var state=mins==30?o.State30:o.State120;if(!string.IsNullOrEmpty(state))return state;
   if(!ProvenanceEngine(o.Engine))return (mins==30?o.Return30.HasValue:o.Return120.HasValue)?"Legado: sem proveniencia":"Legado: sem par registrado";
   return mins==30?o.Miss30?"Sem cotacao":o.Return30.HasValue?"Bruto":"Pendente":o.Miss120?"Sem cotacao":o.Return120.HasValue?"Bruto":"Pendente";
  }
  public static bool GoodState(string state){return state=="Comparavel (bruto)";}
  public static bool MissedRunner(Observation o){return (o.Kind=="Observacao"||o.Kind=="Ordem perdida")&&o.Return30>=30&&GoodState(State(o,30));}
  public static void Attempt(Observation o,int mins,DateTime now,Token t,string issue){
   bool done=mins==30?o.Return30.HasValue||o.Miss30:o.Return120.HasValue||o.Miss120;if(done)return;
   DateTime from=o.Time.AddMinutes(mins),to=from.AddMinutes(5);
   if(!Comparable(o)){if(now>to){if(mins==30){o.Miss30=true;o.State30="Sem proveniencia / par / liquidez inicial";}else{o.Miss120=true;o.State120="Sem proveniencia / par / liquidez inicial";}}return;}
   if(t!=null&&SamePair(o.Pair,o.Dex,t)&&string.Equals(t.Address,o.Address,StringComparison.OrdinalIgnoreCase)&&string.Equals(t.Source,o.Source,StringComparison.Ordinal)&&MarketQuote(t)&&t.Seen>=from&&t.Seen<=to&&t.Seen>o.QuoteSeen){
    double ratio=t.Price.Value/o.Price,ret=(ratio-1)*100;
    if(!double.IsNaN(ret)&&!double.IsInfinity(ret)){
     string quality=ratio<=.01||ratio>=10?"Movimento extremo: verificar":t.Price.Value==o.Price?"Preco igual: negocio nao confirmado":!(t.Volume>0)||!(t.Buys+t.Sells>0)?"Atividade nao confirmada":"Comparavel (bruto)";
     if(mins==30){o.Return30=ret;o.State30=quality;o.Evaluated30=t.Seen;}else{o.Return120=ret;o.State120=quality;o.Evaluated120=t.Seen;}return;
    }
   }
   if(now>=from&&!string.IsNullOrWhiteSpace(issue)){if(mins==30)o.Last30Issue=issue;else o.Last120Issue=issue;}
   if(now>to){if(mins==30){o.Miss30=true;o.State30="Sem cotacao: "+(o.Last30Issue??"janela expirada");}else{o.Miss120=true;o.State120="Sem cotacao: "+(o.Last120Issue??"janela expirada");}}
  }
  public static void Expire(Observation o,DateTime now){Attempt(o,30,now,null,null);Attempt(o,120,now,null,null);}
 }
 // Immutable-by-hour archive; idempotent atomic replacements, not a rotating row-count limit.
 public static class ObservationArchive {
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=16000000};}
  // An unreadable line (power loss during a write) is skipped, never invented. bad = how many were skipped.
  static List<Observation> Lines(string file,out int bad){
   var rows=new List<Observation>();bad=0;var ser=Serializer();
   foreach(var line in File.ReadLines(file)){if(string.IsNullOrWhiteSpace(line))continue;Observation o=null;try{o=ser.Deserialize<Observation>(line);}catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}if(o==null||string.IsNullOrWhiteSpace(o.Address))bad++;else rows.Add(o);}
   return rows;
  }
  public static IEnumerable<Observation> Read(string root){
   if(!Directory.Exists(root))yield break;int bad;
   foreach(var file in Directory.GetFiles(root,"*.ndjson").OrderBy(x=>x,StringComparer.Ordinal))foreach(var o in Lines(file,out bad))yield return o;
  }
  public static int MoveFinished(string root,List<Observation> live,DateTime now){
   var old=live.Where(o=>o.Time<now.AddMinutes(-130)).ToArray();if(old.Length==0)return 0;
   // A row is only moved after both deadlines are past; never discard pending results to free space.
   Directory.CreateDirectory(root);var ser=Serializer();
   foreach(var bucket in old.GroupBy(o=>o.Time.ToUniversalTime().ToString("yyyyMMdd-HH",CultureInfo.InvariantCulture))){
    string path=Path.Combine(root,bucket.Key+".ndjson"),tmp=path+".tmp";var all=new Dictionary<string,Observation>(StringComparer.Ordinal);
    if(File.Exists(path)){int bad;foreach(var o in Lines(path,out bad))all[ObservationResearch.Id(o)]=o;if(bad>0)File.Copy(path,path+".corrompido",true);}
    foreach(var o in bucket){ObservationResearch.Expire(o,now);all[ObservationResearch.Id(o)]=o;}
    using(var w=new StreamWriter(tmp,false,new UTF8Encoding(false)))foreach(var o in all.Values.OrderBy(o=>o.Time))w.WriteLine(ser.Serialize(o));
    if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   }
   var ids=new HashSet<string>(old.Select(ObservationResearch.Id),StringComparer.Ordinal);
   return live.RemoveAll(o=>ids.Contains(ObservationResearch.Id(o)));
  }
  public static IEnumerable<Observation> All(string root,IEnumerable<Observation> live){
   // Live takes preference if a crash occurred after archive write but before book replacement.
   var active=live.GroupBy(ObservationResearch.Id,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Last(),StringComparer.Ordinal);var seen=new HashSet<string>(StringComparer.Ordinal);
   foreach(var o in Read(root)){string key=ObservationResearch.Id(o);if(!active.ContainsKey(key)&&seen.Add(key))yield return o;}
   foreach(var o in active.Values.OrderBy(o=>o.Time))if(seen.Add(ObservationResearch.Id(o)))yield return o;
  }
 }
}
