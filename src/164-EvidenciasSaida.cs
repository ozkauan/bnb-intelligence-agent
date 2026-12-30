using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // What the program can prove about its own exits, for the page of readiness and for the report. It only looks at what the monitor already did: no request, no change of a rule.
 // The time of a fall is the longest that the program can state: from the moment in which the last content still above the stop arrived until the sale. The source does not say how
 // old its price is, so the age inside the source is not in the number, and no text may call it the time of the market.
 public sealed class ExitFacts {
  public const string Version="S1";public const int Gap=30,Every=60,Deadline=60,Again=120,Sample=5;public const string AgeHeard="Desde a última resposta da fonte",AgeContent="Desde a chegada do preço em uso",Fall="Da última cotação acima do stop até a venda";
  sealed class Line {public string Print;public DateTime Above,Told;}
  readonly Dictionary<string,Line> lines=new Dictionary<string,Line>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<string,double> why=new Dictionary<string,double>(StringComparer.Ordinal);readonly Action<string,double,double,string> tell;DateTime last,since,sampled;double good,total;
  public readonly LatencyBook Times=new LatencyBook();public double Good{get;private set;}public double Total{get;private set;}public int Falls{get;private set;}public int InTime{get;private set;}
  public ExitFacts(Action<string,double,double,string> tell){this.tell=tell;}
  // open = each pool with an open position, and why its quote cannot be used now. Null = it can. True = the moment of measuring the ages.
  public bool Look(IDictionary<string,string> open,DateTime now){
   double dt=last==DateTime.MinValue||now<last?0:(now-last).TotalSeconds;last=now;foreach(var k in lines.Keys.Where(k=>!open.ContainsKey(k)&&(now-lines[k].Told).TotalSeconds>Again).ToArray())lines.Remove(k);
   if(open.Count>0&&dt>0){if(since==DateTime.MinValue)since=now.AddSeconds(-dt);foreach(var p in open){total+=dt;string no=dt>Gap?"programa parado":p.Value;if(no==null)good+=dt;else{double v;why.TryGetValue(no,out v);why[no]=v+dt;}}}
   if(total>0&&(open.Count==0||(now-since).TotalSeconds>=Every))Flush();if(open.Count==0||now>=sampled&&(now-sampled).TotalSeconds<Sample)return false;sampled=now;return true;
  }
  public void Flush(){if(total<=0)return;double g=Math.Min(good,total),t=total;string no=why.Count==0?null:string.Join("; ",why.OrderByDescending(x=>x.Value).Take(3).Select(x=>x.Key));if(why.Count==0)g=t;Good+=g;Total+=t;good=total=0;why.Clear();since=DateTime.MinValue;tell(ReadyFeed.ExitPrice,g,t,no);}
  // One evaluation of the exits. content = what the source said, so a copy of the same answer does not count as a new one.
  public void Assessed(string pool,string content,DateTime now){Line l;if(!lines.TryGetValue(pool,out l))lines[pool]=l=new Line();if(l.Print==content)return;l.Print=content;l.Above=now;}
  // The rules sold because of a fall. One fall of a pool is one fact, whatever the number of wallets that hold it.
  public double? Sold(string pool,DateTime opened,DateTime now){
   Line l;if(!lines.TryGetValue(pool,out l))lines[pool]=l=new Line();if(l.Told!=DateTime.MinValue&&(now-l.Told).TotalSeconds<Again)return null;var from=l.Above==DateTime.MinValue?opened:l.Above;double s=(now-from).TotalSeconds;if(from==DateTime.MinValue||s<0)return null;
   l.Told=now;l.Print=null;Times.Add(Fall,s);Falls++;bool ok=s<=Deadline;if(ok)InTime++;tell(ReadyFeed.FallSeen,ok?1:0,1,ok?null:"sem prova de até "+Deadline+" s: a cotação anterior chegou "+Math.Round(s)+" s antes");return s;
  }
 }

 public partial class MainForm {
  const string LaneListener="saidas";internal ExitFacts exitFacts;
  static bool FallExit(string why){return why!=null&&(why.StartsWith("Stop loss",StringComparison.Ordinal)||why.StartsWith("Liquidez caiu",StringComparison.Ordinal));}
  partial void LaneStart(){exitFacts=new ExitFacts((k,g,t,why)=>ReadyFeed.Tell(k,g,t,why));LogTaps.Listen(LaneListener,"position_monitor",HearAssessed);Moments.Listen(LaneListener,HearDrained);}
  // The columns of position_monitor: contract, pair, symbol, opened ... price (8), liquidity (10), volume (12) ... reason (21).
  void HearAssessed(object[] v){
   string ca=v[0] as string,pair=v[1] as string,why=v[21] as string;if(ca==null||exitFacts==null)return;string pool=ca+"|"+pair;var now=DateTime.UtcNow;
   if(FallExit(why))FallSold(pool,ca,pair,why,(DateTime)v[3],now);else exitFacts.Assessed(pool,v[8]+"|"+v[10]+"|"+v[12],now);
  }
  // A pool without liquidity has no price, so the exits do not evaluate it: the sale itself is the evidence.
  void HearDrained(Moment m){if(m.Kind==MomentKind.Exit&&m.Reason!=null&&m.Reason.Contains("liquidez zerada"))FallSold(m.Address+"|"+m.Pair,m.Address,m.Pair,"Liquidez zerada",DateTime.MinValue,DateTime.UtcNow);}
  void FallSold(string pool,string ca,string pair,string why,DateTime opened,DateTime now){double? s=exitFacts.Sold(pool,opened==DateTime.MinValue?opened:opened.ToUniversalTime(),now);if(s.HasValue)DiagnosticsLog.Write("saida_quedas","ca,par,motivo,ate_a_venda_s,limite_s,regras",ca,pair,why,Math.Round(s.Value,1),ExitFacts.Deadline,ExitFacts.Version);}
  partial void LaneTick(DateTime now){
   var open=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var used=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);
   foreach(var p in books.Values.SelectMany(b=>b.Positions)){string pool=p.Address+"|"+p.EntryPair;if(open.ContainsKey(pool))continue;var t=PositionQuote(p);open[pool]=SuspectPool(p)!=null?"liquidez em investigação":!Timely(t,15)?"sem cotação do par em 15 s":!Priced(t)?"sem imposto de venda conhecido":null;if(t!=null)used[pool]=t;}
   if(exitFacts.Look(open,now))foreach(var t in used.Values){exitFacts.Times.Add(ExitFacts.AgeHeard,(now-t.Seen).TotalSeconds);if(t.FirstSeen!=DateTime.MinValue)exitFacts.Times.Add(ExitFacts.AgeContent,(now-t.FirstSeen).TotalSeconds);}
  }
  partial void LaneClose(){LogTaps.Silence(LaneListener);Moments.Silence(LaneListener);if(exitFacts!=null)exitFacts.Flush();}
  partial void LaneExport(string stage){
   string dir=Path.Combine(stage,"saidas");Directory.CreateDirectory(dir);using(var w=new StreamWriter(Path.Combine(dir,"tempos.csv"),false,new UTF8Encoding(true))){w.WriteLine("medida,unidade,amostras,p50,p95,p99,maior,filas_separadas,regras");foreach(var r in exitFacts.Times.Rows())w.WriteLine(string.Join(",",new object[]{r.Kind,"s",r.Total,r.P50,r.P95,r.P99,r.Max,EngineLab.On(EngineLab.ExitQueues)?"sim":"não",ExitFacts.Version}.Select(DiagnosticsLog.Cell)));}
  }
  string LaneText(){
   var pt=CultureInfo.GetCultureInfo("pt-BR");Func<double?,string> n=v=>v.HasValue?v.Value.ToString("0.0",pt)+" s":"desconhecido";var b=new StringBuilder();var l=PublicApi.LanesOf("api.dexscreener.com");var now=DateTime.UtcNow;
   b.Append("Filas separadas para as saídas: "+(l==null?"desligadas. Um limite recebido por qualquer parte do programa cala todas.":"ligadas. Um limite recebido pelo scanner não cala as saídas.")+"\r\n");
   if(l!=null){b.Append("\r\nDEX Screener, no último minuto (no máximo "+l.PerMinute+")\r\n");foreach(LaneUse u in Enum.GetValues(typeof(LaneUse)))b.Append("  "+PublicApi.LaneName(u)+": "+l.InMinute(u,now)+" consultas, "+l.Reserve(u)+" reservadas, "+l.Refused[(int)u]+" adiadas e "+l.Limits[(int)u]+" limites desde a abertura"+(now<l.Until(u)?". Em pausa por mais "+Math.Ceiling((l.Until(u)-now).TotalSeconds)+" s":"")+"\r\n");}
   b.Append("\r\nDesde que o programa abriu\r\n  Tempo com posição aberta e cotação utilizável: "+(exitFacts.Total>0?(100*exitFacts.Good/exitFacts.Total).ToString("0.0",pt)+"% de "+Fmt.Span(TimeSpan.FromSeconds(exitFacts.Total)):"nenhuma posição")+"\r\n  Quedas vendidas em até "+ExitFacts.Deadline+" s: "+exitFacts.InTime+" de "+exitFacts.Falls+"\r\n");
   foreach(var r in exitFacts.Times.Rows())b.Append("  "+r.Kind+": metade em até "+n(r.P50)+", 95% em até "+n(r.P95)+", 99% em até "+n(r.P99)+" ("+r.Total+" amostras)\r\n");
   return b.Append("\r\nA fonte não informa a idade do preço. Estes tempos começam quando a resposta chega ao programa e não incluem o atraso dela.").ToString();
  }
  partial void LaneReport(List<StudyReport> to){if(exitFacts==null||exitFacts.Total<=0&&!EngineLab.On(EngineLab.ExitQueues))return;to.Add(new StudyReport{Front="P1.1-B",Title="Saídas",Text=LaneText()});}
 }
}
