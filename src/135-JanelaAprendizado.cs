using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // Where the collection of data meets the program. It listens to what already happened, and writes a second later. No request is made here.
 public partial class MainForm {
  sealed class Heard {public Token Token;public DateTime At;public bool Bought;public readonly List<LearnChoice> Choices=new List<LearnChoice>();}
  internal LearnKeeper learning;readonly Dictionary<string,Heard> learnJudged=new Dictionary<string,Heard>(StringComparer.OrdinalIgnoreCase);readonly List<Heard> learnBought=new List<Heard>();readonly List<Token> learnQuotes=new List<Token>();readonly Dictionary<string,Token> learnPrices=new Dictionary<string,Token>(StringComparer.OrdinalIgnoreCase);
  Action<Moment> learnEar;DateTime learnAlerts;double learnMs,learnWorst;long learnTicks;string learnText;DateTime learnTextAt;double learnCost;bool learnReading,learnExporting;
  partial void DataStart(){
   learning=new LearnKeeper(StudyFolder("dados"));learnEar=Learn;Moments.Listen("dados",learnEar);
  }
  // Runs inside the flow of the program: it only keeps what will be needed. The choices of all the wallets about one token come one after the other.
  void Learn(Moment m){
   if(closing||learning==null)return;
   if(m.Kind==MomentKind.Quote){if(learnQuotes.Count<20000)learnQuotes.Add(m.Token);return;}
   if(!Studies.On(Studies.Collection)||m.Kind==MomentKind.Order||m.Kind==MomentKind.Exit)return;
   if(m.Kind==MomentKind.Entry){
    var h=new Heard{At=m.At,Bought=true,Token=Traded(m)};if(h.Token==null)return;h.Choices.Add(new LearnChoice{Wallet=m.Wallet,Decision="comprada",Setup=m.Reason});learnBought.Add(h);return;
   }
   if(m.Token==null)return;string key=ObservationResearch.Key(m.Token);Heard x;if(!learnJudged.TryGetValue(key,out x)){if(learnJudged.Count>=5000)return;learnJudged[key]=x=new Heard{Token=m.Token.Copy(),At=m.At};}
   bool passed=m.Kind==MomentKind.Decision;x.Choices.Add(new LearnChoice{Wallet=m.Wallet,Decision=passed?"aprovada":"recusada",Reason=m.Reason,Setup=passed?Strategy(m.Token):null});
  }
  // The token of a purchase with the quote that priced it. The one on the screen may already have another quote, or an older one.
  Token Traded(Moment m){
   Token live=m.Token,quote=null;if(live==null||!ObservationResearch.SamePair(m.Pair,m.Dex,live))live=null;string key=ObservationResearch.Key(m.Address,m.Pair,m.Dex);
   quote=learnQuotes.LastOrDefault(q=>q.Price==m.Price&&ObservationResearch.Key(q)==key);if(quote==null)learnPrices.TryGetValue(key,out quote);if(quote!=null&&quote.Price!=m.Price)quote=null;
   if(live==null)return quote==null?null:quote.Copy();var t=live.Copy();if(quote==null){if(t.Price!=m.Price){learning.Miss("entrada sem a cotação que a formou");return null;}return t;}
   t.Price=quote.Price;t.MC=quote.MC;t.Liquidity=quote.Liquidity;t.Volume=quote.Volume;t.Buys=quote.Buys;t.Sells=quote.Sells;t.Change=quote.Change;t.Age=quote.Age;t.Seen=quote.Seen;t.FirstSeen=quote.FirstSeen;t.Source=quote.Source;t.Origin=quote.Origin;t.CacheAge=quote.CacheAge;t.Photo=quote.Photo;return t;
  }
  const string ProvenCollapse="colapso_confirmado_utc"; // written by the study of the collapse only when two different operators agree
  LearnCosts LearnCostsNow(){return new LearnCosts{Amount=(double)amount.Value,Gas=(double)gas.Value,Fee=(double)fee.Value,Slip=(double)slip.Value,TakeProfit=(double)autoTP.Value,Stop=(double)autoSL.Value};}
  // What the periodic reading of the followed pools found, already judged: the quotes themselves were heard before.
  partial void ForensicEmpties(Dictionary<string,Token> empties,DateTime now); // front F of round P1: a pool that lost everything never comes back as a quote
  void DataFollowed(Dictionary<string,Token> exact,HashSet<string> requested,DateTime now,HashSet<string> refused,Dictionary<string,Token> empties){
   Guard("P1: forense",()=>ForensicEmpties(empties,now));
   if(learning==null||learning.Active==0||learning.Jumped(now))return;Guard("Estudos: dados",()=>{if(empties!=null)foreach(var e in empties.Values)learning.See(e,true,now);learning.Answered(requested,pool=>exact.ContainsKey(pool)||refused!=null&&refused.Contains(pool)||empties!=null&&empties.ContainsKey(pool),now);});
  }
  partial void DataTick(DateTime now){
   if(learning==null)return;var w=Stopwatch.StartNew();var run=journal==null?null:journal.Now;
   // The version and the cohort come from the permanent history, which opens first. Samples before quotes: a quote that arrived after the decision belongs to its future.
   if(run==null||!learning.Ready(now)){if(learnQuotes.Count>5000)learnQuotes.Clear();if(learnJudged.Count>0)learning.Miss("o registro ainda estava abrindo",learnJudged.Count);learnJudged.Clear();learnBought.RemoveAll(h=>now-h.At>TimeSpan.FromMinutes(1));return;}
   if(learnJudged.Count>0||learnBought.Count>0){var costs=LearnCostsNow();
    foreach(var h in learnJudged.Values)Sampled(h,h.Choices.Any(c=>c.Decision=="aprovada")?LearnSample.Approved:LearnSample.Refused,costs,run);
    foreach(var h in learnBought){foreach(var c in h.Choices){Book b;if(c.Wallet!=null&&books.TryGetValue(c.Wallet,out b)){var p=b.Positions.LastOrDefault(x=>string.Equals(x.Address,h.Token.Address,StringComparison.OrdinalIgnoreCase));if(p!=null)c.Position=p.PositionId;}}Sampled(h,LearnSample.Bought,costs,run);}
    learnJudged.Clear();learnBought.Clear();}
   bool jumped=learning.Jumped(now);if(jumped)learnQuotes.Clear();foreach(var q in learnQuotes){
    string key=ObservationResearch.Key(q);bool empty=q.Liquidity==0&&!(q.Photo==Photo.Older);if(!empty&&!QuoteLedger.Refused(q)&&!q.Frozen&&q.Photo!=Photo.Unjudged&&ObservationResearch.MarketQuote(q)){learnPrices[key]=q;learning.See(q,false,now);}
    else if(empty)learning.See(q,true,now);else if(q.Photo!=Photo.Unjudged)learning.Refused(key,now);
   }learnQuotes.Clear();if(learnPrices.Count>500)foreach(var old in learnPrices.Where(x=>now-x.Value.Seen>TimeSpan.FromMinutes(2)).Select(x=>x.Key).ToArray())learnPrices.Remove(old);
   if(!jumped&&(now-learnAlerts>TimeSpan.FromSeconds(15)||now<learnAlerts)){learnAlerts=now;learning.Alerts(ca=>{Token t;return tokens.TryGetValue(ca,out t)?t:null;},now,a=>PublicApi.IsAddress(a.CA)?ReadingBoard.Get(new AssetKey(a.CA,a.Pair,a.Dex),ProvenCollapse):null);}
   learning.Tick(now,run);if(learnTicks>600&&!learnReading&&!learnExporting&&LearnOld(TimeSpan.FromHours(6)))LearnRead();double ms=w.Elapsed.TotalMilliseconds;learnMs+=ms;learnTicks++;learnWorst=Math.Max(learnWorst,ms);
  }
  void Sampled(Heard h,string kind,LearnCosts costs,RunContext run){learning.Take(h.Token,h.At,kind,h.Choices,costs,run,()=>PublicApi.IsAddress(h.Token.Address)?ReadingBoard.Before(AssetKey.Of(h.Token),h.At):new List<StudyReading>());}
  partial void DataClose(){
   if(learnEar!=null&&Moments.Listeners.Any(x=>x.Study=="dados"&&x.Hear==learnEar))Moments.Silence("dados");if(learning!=null&&journal!=null)learning.Close(DateTime.UtcNow,journal.Now);learning=null;
  }

  // ---- Report and files. The reading of the disk is slow with months of records, so it never happens in the thread of the window.
  string LearnState(){return "Coleta: "+(Studies.On(Studies.Collection)?learning.State:"desligada em Configurações. O que já começou termina")+". Em acompanhamento: "+learning.Active+". No disco: "+learning.UsedMb.ToString("0.#")+" de "+LearnKeeper.Quota/1048576+" MB. Tempo na tela por segundo: "+(learnTicks==0?0:learnMs/learnTicks).ToString("0.00")+" ms em média, "+learnWorst.ToString("0")+" ms no pior caso.";}
  // Months of records take minutes to read, so the pause grows with the time that the last reading took.
  bool LearnOld(TimeSpan age){return DateTime.UtcNow-learnTextAt>TimeSpan.FromMinutes(Math.Max(age.TotalMinutes,learnCost*60));}
  Task LearnRead(){
   learnReading=true;learnTextAt=DateTime.UtcNow;var store=learning.Store;var w=Stopwatch.StartNew();var job=Task.Factory.StartNew(()=>{System.Threading.Thread.CurrentThread.Priority=System.Threading.ThreadPriority.BelowNormal;var d=ModelData.Read(store);ModelRead(d);return LearnReport.Text(d.Set);},System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
   return job.ContinueWith(t=>{learnCost=w.Elapsed.TotalMinutes;if(t.Status==TaskStatus.RanToCompletion)learnText=t.Result;else learnText=learnText??"O relatório não pôde ser feito: "+t.Exception.GetBaseException().Message;learnReading=false;},TaskScheduler.Default);
  }
  partial void DataReport(List<StudyReport> to){
   if(learning==null)return;if(!learnReading&&learning.Store.Loaded&&LearnOld(TimeSpan.FromMinutes(30)))LearnRead();
   to.Add(new StudyReport{Front="D",Title="Dados para aprendizado",Text=LearnState()+"\n\n"+(learnText??"O relatório de prontidão está sendo preparado.")});
  }
  // Only the summary goes with the diagnostic, the last one that was made; its date is in the first line. The samples stay in the computer, and leave it only by the button.
  partial void DataExport(string stage){
   if(learning==null||!learning.Store.Loaded)return;if(learnText==null&&!learnReading)LearnRead().Wait(5000);
   File.WriteAllText(Path.Combine(stage,"dados-prontidao.txt"),LearnState()+"\r\n\r\n"+(learnText??"O relatório ainda estava sendo preparado."),new UTF8Encoding(true));
  }
  Control LearnButton(){return B("Exportar base",async delegate{
   if(learning==null||learnExporting)return;string to;using(var d=new FolderBrowserDialog{Description="Pasta da base de dados. Escolha sempre a mesma: só o que é novo será acrescentado."}){if(d.ShowDialog()!=DialogResult.OK)return;to=Path.Combine(d.SelectedPath,"bnb-base-aprendizado");}
   bool freeze=!File.Exists(Path.Combine(to,LearnSet.FrozenFile))&&MessageBox.Show(this,"Congelar agora os cortes de treino, validação e teste nesta pasta?\n\nEscolha Sim só ao começar um estudo. As próximas exportações para ela manterão os mesmos cortes.","Exportar base",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
   if(learning!=null)await LearnExport(to,freeze);},Tone.Quiet,"download");}
  internal async Task LearnExport(string to,bool freeze=false){
   learnExporting=true;var store=learning.Store;try{LearnSet set=null;string said=await Task.Run(()=>LearnSet.Export(store,to,out set,freeze));learnText=LearnReport.Text(set);learnTextAt=DateTime.UtcNow;Log("Base de dados exportada: "+said);if(!closing)Notify("Base exportada. "+said,"download",Theme.Cyan);}
   catch(Exception e){Log("Exportação da base: "+e.Message);if(!closing)Notify("A base não foi exportada: "+e.Message,"triangle-alert",Theme.Amber);}finally{learnExporting=false;}
  }
 }
}
