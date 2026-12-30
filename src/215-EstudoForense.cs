using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BNBIntelligence {
 // The forensic study inside the program. Hear only keeps the quote; Tick copies what matters and gives everything else to a background task, one at a time.
 // It has no reference to a wallet, an order or a quote of the engine. A warning is a line in a table: it buys, sells and blocks nothing.
 public sealed class ForensicStudy {
  public const int MostHeard=20000,Look=30,SaveEvery=60,TextEvery=60;public static readonly int[] Again={1,5,15,30,60}; // minutes after the opening of a case when its indicators are published again
  const string Proof="colapso_confirmado_utc"; // front A writes it only when two different operators agree
  sealed class Early {public AssetKey Asset;public string[] Who;}
  readonly object gate=new object(),work=new object();readonly List<Token> heard=new List<Token>();readonly List<PoolSight> sights=new List<PoolSight>();readonly List<Early> early=new List<Early>();
  public readonly CaseBook Book;public readonly FamilyReader Families=new FamilyReader();readonly Stopwatch counter=Stopwatch.StartNew();bool loaded;DateTime saved,texted,last;string text="O estudo está começando.";
  internal Action<AssetKey,StudyReading> Tell=ReadingBoard.Put;internal Func<AssetKey,string,StudyReading> Ask=ReadingBoard.Get;internal Func<List<KeyValuePair<AssetKey,StudyReading>>> Proofs=()=>ReadingBoard.Everywhere(Proof);
  public Task Job,Code;public int Lost,Faults,Judged,Told;public double Ms,Worst;public string Trouble;
  public ForensicStudy(string folder){Book=new CaseBook(folder);}
  static bool On{get{return Studies.On(StudiesP1.Forensic);}}
  static bool Busy(Task t){return t!=null&&!t.IsCompleted;}
  public bool Working{get{return Busy(Job)||Busy(Code);}}
  public string Text{get{return text;}}

  // ---- Inside the flow of the program
  public void Hear(Moment m){if(m.Kind!=MomentKind.Quote||m.Token==null||!On)return;lock(gate){if(heard.Count>=MostHeard)Lost++;else heard.Add(m.Token);}}
  public void Empties(IEnumerable<Token> pools,DateTime now){if(On)lock(gate)foreach(var t in pools)if(PublicApi.IsAddress(t.Address)&&!string.IsNullOrEmpty(t.Pair)&&sights.Count<MostHeard)sights.Add(new PoolSight{Asset=AssetKey.Of(t),At=now,Empty=true});}
  public void Buyers(AssetKey a,string[] who){if(On&&who.Length>0)lock(gate)if(early.Count<1000)early.Add(new Early{Asset=a,Who=who});}

  // ---- Once a second, in the thread of the window
  bool gap;
  public void Tick(DateTime now){
   // While it is off nothing is heard, so the open cases have a hole, like after a restart.
   if(!On){gap=true;lock(gate){heard.Clear();sights.Clear();early.Clear();}return;}Token[] some;lock(gate){some=heard.ToArray();heard.Clear();}
   // The judgement of the quote is only ready now. A refused one is not evidence of anything here.
   var fresh=new List<PoolSight>();foreach(var t in some){var s=Sight(t);if(s!=null)fresh.Add(s);}
   lock(gate){if(sights.Count+fresh.Count<=MostHeard)sights.AddRange(fresh);else Lost+=fresh.Count;}
   if(Studies.On(StudiesP1.Families)&&!Busy(Code)&&Families.Due(counter.Elapsed.TotalSeconds)){double at=counter.Elapsed.TotalSeconds;Code=Task.Run(()=>{try{Families.Next(at,(a,rows)=>{foreach(var r in rows)Tell(a,r);});}catch(Exception e){Fault("família de código",e);}});}
   if(Busy(Job))return;PoolSight[] go;Early[] who;lock(gate){go=sights.ToArray();sights.Clear();who=early.ToArray();early.Clear();}
   Job=Task.Run(()=>{var w=Stopwatch.StartNew();try{lock(work)Work(go,who,now);}catch(Exception e){Fault("casos",e);}double ms=w.Elapsed.TotalMilliseconds;Ms+=ms;Worst=Math.Max(Worst,ms);});
  }
  void Fault(string where,Exception e){Faults++;Trouble=where+": "+e.GetType().Name;DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Estudo forense",e.GetType().Name,where);}
  internal static PoolSight Sight(Token t){
   if(!PublicApi.IsAddress(t.Address)||string.IsNullOrEmpty(t.Pair))return null;bool empty=t.Liquidity==0&&t.Photo!=Photo.Older;if(!empty&&(t.Photo==Photo.Unjudged||t.Frozen||QuoteLedger.Refused(t)||!ObservationResearch.MarketQuote(t)||!PoolIdentity.Executable(t)))return null;
   return new PoolSight{Asset=AssetKey.Of(t),At=t.Seen.Kind==DateTimeKind.Utc?t.Seen:t.Seen.ToUniversalTime(),Symbol=t.Symbol,Creator=t.Creator,Price=t.Price,Liquidity=t.Liquidity,Cap=t.MC,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells,Age=t.Age,SellTax=t.EffectiveSellTax,Empty=empty};
  }

  // ---- In the background. now = the hour of the program, never before the hour of what is judged
  internal void Replay(PoolSight[] go,DateTime now){Work(go,new Early[0],now);}
  void First(AssetKey a,string[] who){var c=Book.Find(a.ToString());if(c!=null&&!c.Closed)c.Buyers=who;}
  void Work(PoolSight[] go,Early[] who,DateTime now){
   if(!loaded){Book.Load(now);loaded=true;saved=texted=now;last=now;}if(now<last){saved=texted=now;}last=now;if(gap){gap=false;foreach(var c in Book.Open)c.Resumed=true;}
   foreach(var q in go.OrderBy(x=>x.At)){
    bool known=Book.Find(q.Asset.ToString())!=null;var c=Book.See(q);if(c==null)continue;if(!known&&Studies.On(StudiesP1.Families))Families.Want(q.Asset,counter.Elapsed.TotalSeconds);if(c.Looked!=DateTime.MinValue&&(q.At-c.Looked).TotalSeconds<Look&&q.At>=c.Looked)continue;c.Looked=q.At;
    if(c.Funder==""){var f=Ask(q.Asset,"financiador");if(f!=null&&f.Has&&PublicApi.IsAddress(f.Text))c.Funder=f.Text.ToLowerInvariant();}if(c.Family==""){var f=Ask(q.Asset,"familia_codigo");if(f!=null&&f.Has)c.Family=f.Text??"";}
    Judge(c,q,now>q.At?now:q.At);
   }
   foreach(var x in who)First(x.Asset,x.Who);foreach(var x in Proofs())if(x.Value.State==ReadingState.Proven)Book.Prove(x.Key.ToString(),x.Value.KnownAt);Book.Tick(now);
   if((now-saved).TotalSeconds>=SaveEvery){saved=now;Save();}if((now-texted).TotalSeconds>=TextEvery||texted==now){texted=now;text=Write();}
  }
  void Judge(ForensicCase c,PoolSight q,DateTime now){
   Judged++;var v=ForensicSignals.Judge(c,q,Book,now,key=>Ask(q.Asset,key));bool news=false;
   foreach(var a in v.Alarms){if(!c.Judged.ContainsKey(a.Key))c.Judged[a.Key]=now;if(!a.Value||c.Fired.ContainsKey(a.Key))continue;c.Fired[a.Key]=now;news=true;}
   // The board and the records do not need the same number every half minute: at the opening, some times later, and when something new fires.
   if(!news&&c.Told>0&&(c.Told>Again.Length||c.Elapsed(q.At)<Again[c.Told-1]))return;while(c.Told<=Again.Length&&(c.Told==0||c.Elapsed(q.At)>=Again[c.Told-1]))c.Told++;
   foreach(var r in v.Readings){Tell(q.Asset,r);Told++;}
   if(c.Fired.Count>0)Tell(q.Asset,new StudyReading{Key="forense_avisos",Text=string.Join(", ",ForensicSignals.All.Where(s=>c.Fired.ContainsKey(s.Key)).Select(s=>s.Key)),State=ReadingState.Estimated,Source=ForensicSignals.Cases,Trust=Trust.Low,Limits="avisos em teste, desde o começo do caso; nenhum bloqueia uma compra nem prova um golpe",Rules=ForensicSignals.Rules});
  }
  void Save(){var d=Book.Take();if(!Book.Write(d)){Book.Return(d);Trouble="disco: casos não gravados";}}
  public void Close(){foreach(var t in new[]{Job,Code})if(Busy(t))try{t.Wait(2000);}catch(AggregateException){}if(!loaded||!System.Threading.Monitor.TryEnter(work,2000))return;try{Save();}finally{System.Threading.Monitor.Exit(work);}}

  // ---- What it says
  string Write(){
   var b=new StringBuilder();b.AppendLine("SINAIS FORENSES   /   regras "+ForensicSignals.Rules+", casos "+CaseBook.Rules+", medidor "+SignalMeter.Rules);
   b.AppendLine("Em teste. Nenhum aviso compra, vende ou bloqueia, e nenhum prova um golpe.\nUm caso é um pool, da primeira cotação com US$ "+CaseBook.Least.ToString("0",CultureInfo.InvariantCulture)+" ou mais de liquidez até duas horas depois.\n\"Esvaziou\" é o que a fonte de preços mostrou duas vezes. Só dois operadores da rede comprovam um colapso, e isso é contado à parte.\n");
   b.AppendLine("Em acompanhamento: "+Book.Open.Count+". Avaliações nesta sessão: "+Judged+", "+(Judged==0?0:Ms/Judged).ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+" ms cada, fora da tela.");
   if(Studies.On(StudiesP1.Families))b.AppendLine("Códigos de contrato lidos: "+Families.Read+", na fila "+Families.Waiting+", sem resposta "+Families.Failed+(Families.Gap!=null?". Última lacuna: "+Families.Gap:"")+".");
   if(Lost+Faults+Book.Damaged+Book.Lost>0||Trouble!=null)b.AppendLine("Cotações não ouvidas: "+Lost+". Casos sem vaga: "+Book.Lost+". Linhas danificadas: "+Book.Damaged+". Falhas: "+Faults+(Trouble!=null?". Última: "+Trouble:"")+".");
   b.AppendLine();b.Append(SignalMeter.Text(Book.Ended));b.AppendLine("\nLimites: só entram os pools que o programa viu, e quem ele deixou de ver fica sem fim conhecido. Muitos sinais são medidos ao mesmo tempo, então um deles pode parecer bom por acaso.");return b.ToString();
  }
  // Only totals. No contract, no wallet and no hour.
  public void Export(string folder){if(!loaded)return;File.WriteAllText(Path.Combine(folder,"forense-resumo.txt"),text,new UTF8Encoding(true));if(System.Threading.Monitor.TryEnter(work,2000))try{File.WriteAllLines(Path.Combine(folder,"forense-sinais.csv"),new[]{SignalMeter.Header}.Concat(SignalMeter.Csv("todos",Book.Ended)).ToArray(),new UTF8Encoding(true));}finally{System.Threading.Monitor.Exit(work);}}
 }

 public partial class MainForm {
  internal ForensicStudy forensic;bool forensicHearing;
  partial void ForensicTick(DateTime now){
   if(!Studies.On(StudiesP1.Forensic)){if(forensicHearing){Moments.Silence("forense");forensicHearing=false;}if(forensic!=null)forensic.Tick(now);return;}if(storageFault)return;
   if(forensic==null)forensic=new ForensicStudy(StudyFolder("forense"));if(!forensicHearing){forensicHearing=true;Moments.Listen("forense",forensic.Hear);}forensic.Tick(now);
  }
  partial void ForensicEmpties(Dictionary<string,Token> empties,DateTime now){if(forensic!=null&&empties!=null)forensic.Empties(empties.Values,now);}
  partial void ForensicWallets(ChainDossier d,List<StudyReading> rows){var study=forensic;if(study==null||!Studies.On(StudiesP1.Forensic))return;rows.AddRange(Participants.Of(d.Report,d.Facts.To,null));if(d.Follows==0)study.Buyers(d.Of.Asset,Participants.First(d.Report));}
  partial void ForensicClose(){if(forensicHearing)Moments.Silence("forense");forensicHearing=false;var f=forensic;forensic=null;if(f!=null)f.Close();}
  partial void ForensicExport(string stage){if(forensic!=null)forensic.Export(stage);}
  partial void ForensicReport(List<StudyReport> to){if(forensic!=null)to.Add(new StudyReport{Front="P1-F",Title="Sinais forenses",Text=(forensicHearing?"":"Desligado agora. Estes são os últimos números.\n\n")+forensic.Text});}
 }
}
