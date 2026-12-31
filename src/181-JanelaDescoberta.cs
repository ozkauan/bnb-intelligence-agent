using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Where the study of the discovery meets the window. StudiesP1.Discovery only listens to what the program already receives. StudiesP1.Candidate adds the scanner
 // under test: the events of the two factories, by the access of the studies to the chain, and few requests to DEX Screener, by the access that keeps a reserve
 // for the engine. With both off, nothing is kept and nothing is asked.
 public sealed class ScoutState {public DiscoveryBook Book;public long Next;}
 public partial class MainForm {
  struct ScoutQuote {public Token T;public double? Price,Liquidity,Age;public DateTime Seen;public bool Scan;}
  internal DiscoveryBook scout;internal readonly Renewals renewals=new Renewals();readonly List<ScoutQuote> scoutHeard=new List<ScoutQuote>();QuoteLedger scoutLedger=new QuoteLedger{Strict=true};
  readonly object scoutPageGate=new object();int scoutPageMemory,scoutPageSent,scoutPageRefused; // what happened to each request of the scanner for the page
  internal long scoutNext;internal double scoutPace=.45;DateTime scoutStep,scoutPage,scoutChain,scoutAsked,scoutSaved;bool scoutReading,scoutAsking;internal string scoutChainWait="",scoutQuoteWait="";int scoutFailed;readonly List<string> scoutNotes=new List<string>();
  public const int ScoutChainSeconds=60,ScoutQuoteSeconds=20,ScoutOverlap=5,ScoutSpan=9000;
  static JavaScriptSerializer ScoutJson(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};} // the one of the wallets has a smaller limit
  string ScoutPath(){return Path.Combine(StudyFolder("descoberta"),"andamento.json");}
  void ScoutNote(string text){if(scoutNotes.Count<20)scoutNotes.Add(text);Log("Descoberta: "+text);}

  internal static bool ScoutLooks{get{return Studies.On(StudiesP1.Discovery)||Studies.On(StudiesP1.Candidate);}}
  partial void ScoutStart(){Moments.Listen("descoberta",ScoutHear);LogTaps.Listen("descoberta","api_health",ScoutPageAsked);if(ScoutLooks)ScoutOpen();}
  // The files are only opened, and the folder only made, when one of the two options is on.
  void ScoutOpen(){
   if(scout!=null)return;var now=DateTime.UtcNow;scoutSaved=now;
   try{var path=ScoutPath();if(File.Exists(path)){var s=ScoutJson().Deserialize<ScoutState>(File.ReadAllText(path));if(s!=null&&s.Book!=null&&s.Book.All!=null&&s.Book.Began<=now&&s.Book.All.All(c=>c!=null&&PublicApi.IsAddress(c.CA)&&c.Moves!=null&&c.Pools!=null)){scout=s.Book;scoutNext=s.Next;scout.Rebuild();}else ScoutNote("registro anterior ilegível, preservado à parte");}}catch(Exception e){ScoutNote("registro anterior não pôde ser lido: "+e.GetType().Name);}
   if(scout==null){try{if(File.Exists(ScoutPath()))File.Copy(ScoutPath(),ScoutPath()+".ilegivel",true);}catch(Exception){}scout=new DiscoveryBook(now);}
   scout.Finished=ScoutDone;
  }
  // Inside the flow of the program: it only takes notes. The quote is judged by the ledger of the engine right after this, so it is read in the next second.
  void ScoutHear(Moment m){
   if(scout==null||!ScoutLooks)return;
   if(m.Kind==MomentKind.Quote){if(m.Token!=null&&scoutHeard.Count<5000)scoutHeard.Add(new ScoutQuote{T=m.Token,Price=m.Token.Price,Liquidity=m.Token.Liquidity,Age=m.Token.Age,Seen=m.Token.Seen,Scan=m.Flow=="Scanner"});}
   else if(m.Kind==MomentKind.Refusal||m.Kind==MomentKind.Decision)scout.Decided(m.Address,m.Pair,m.Dex,m.Reason,m.Kind==MomentKind.Refusal,m.At);
  }
  // In the thread of who asked. "Cache" is an answer from the memory of the program, and "Orcamento" a request that the program itself did not send.
  void ScoutPageAsked(object[] v){
   if(scout==null||!ScoutLooks)return;var where=v[1] as string;if(where==null||!where.EndsWith("/new_pools",StringComparison.Ordinal))return;var what=v[3] as string??"";
   lock(scoutPageGate){if(what.StartsWith("Cache",StringComparison.Ordinal))scoutPageMemory++;else if(what.StartsWith("Orcamento",StringComparison.Ordinal))scoutPageRefused++;else scoutPageSent++;}
  }
  // The filters of the market of each profile, as they are. The contract, the chart and the chain are not asked for these tokens, so this is not an approval.
  internal bool ScoutPasses(Token t){return PaperProfile.All.Any(p=>ProfileGate(p,t)==null);}
  partial void ScoutTick(DateTime now){
   if(!ScoutLooks){scoutHeard.Clear();return;}ScoutOpen();var heard=scoutHeard.ToArray();scoutHeard.Clear();
   // The page first: a quote says which pool it is, and the page says that the pool is new when the quote does not have its age.
   if(heard.Length>0||now-scoutPage>=TimeSpan.FromSeconds(5)||now<scoutPage){scoutPage=now;var page=PublicApi.NewPoolsPage();var row=renewals.See(page,WorldClock.Shift);if(row!=null){DiagnosticsLog.Write("descoberta_renovacao",Renewals.Header,row);foreach(var r in page.Rows)scout.OnPage(r,page.Seen,WorldClock.Shift);}}
   foreach(var q in heard)if(!QuoteLedger.Refused(q.T))scout.Heard(q.T.Address,q.T.Pair,q.T.Dex,q.T.Symbol,q.Price,q.Liquidity,q.Age,q.Seen,q.Scan,ScoutPasses(q.T));
   if(now-scoutStep>=TimeSpan.FromSeconds(10)||now<scoutStep){scoutStep=now;scout.Step(now);}
   if(now-scoutSaved>=TimeSpan.FromMinutes(2)||now<scoutSaved)ScoutSave(now);
   if(!Studies.On(StudiesP1.Candidate)){scoutChainWait=scoutQuoteWait="desligado";return;}
   if(!scoutReading&&(now-scoutChain>=TimeSpan.FromSeconds(ScoutChainSeconds)||now<scoutChain))ScoutFactories(now);
   if(!scoutAsking&&(now-scoutAsked>=TimeSpan.FromSeconds(ScoutQuoteSeconds)||now<scoutAsked))ScoutQuotes(now);
  }

  // ---- The chain: the pools that the two factories created since the last reading
  sealed class FactoryRead {public ChainLogs V2,V3;public long From;public string Why;}
  internal async Task ScoutFactories(DateTime now){
   scoutChain=now;var chain=SpareChain.Now;string wait=chain.Refusal(StudiesP1.Candidate);scoutChainWait=wait??"";if(wait!=null)return;scoutReading=true;long next=scoutNext;
   try{var r=await Task.Run(()=>ReadFactories(chain,next));if(closing)return;ScoutChainRead(r,DateTime.UtcNow);}catch(Exception e){scoutChainWait="falha: "+e.GetType().Name;}finally{scoutReading=false;}
  }
  static FactoryRead ReadFactories(ISpareChain chain,long next){
   var r=new FactoryRead();var head=chain.Read(new ChainRequest{Study=StudiesP1.Candidate,Priority=StudyPriority.Background,Asks=new[]{ChainAsk.Call(FactoryLog.V2,"0x574f2ba3")}}); // allPairsLength, only to learn the newest block
   if(!head.Ok||!head.Block.HasValue){r.Why=head.Why??"bloco desconhecido";return r;}long to=head.Block.Value;
   // The first reading begins one minute back. After a long stop the old blocks are left out, and the hole is not counted as a period that was looked at.
   r.From=next>0&&next<=to+1&&to-next<ScoutSpan?Math.Max(1,Math.Min(to,next)-ScoutOverlap):Math.Max(1,to-133);
   Func<string,string,ChainLogs> ask=(factory,topic)=>chain.Logs(new LogRequest{Study=StudiesP1.Candidate,Address=factory,Priority=StudyPriority.Background,From=r.From,To=to,Topics=new object[]{topic}});
   r.V2=ask(FactoryLog.V2,FactoryLog.PairCreated);if(r.V2.Ok)r.V3=ask(FactoryLog.V3,FactoryLog.PoolCreated);if(!r.V2.Ok||!r.V3.Ok)r.Why=(r.V2.Ok?r.V3:r.V2).Why??"sem resposta";return r;
  }
  void ScoutChainRead(FactoryRead r,DateTime now){
   if(r.Why!=null){scoutChainWait=r.Why;scout.Count("leituras da cadeia sem resposta");return;}
   // Each factory may have been read up to a different block. Only what both reached is done; the rest is read again, and a repeated event changes nothing.
   var last=r.V2.To<=r.V3.To?r.V2:r.V3;if(last.Stamp==null||!last.Stamp.BlockAt.HasValue){scoutChainWait="bloco sem hora";return;}
   long done=last.To;var at=last.Stamp.BlockAt.Value-WorldClock.Shift;Func<long,DateTime> when=b=>at.AddSeconds(-(done-b)*scoutPace);if(scoutPaceBlock>0&&done-scoutPaceBlock>=20){double pace=(at-scoutPaceAt).TotalSeconds/(done-scoutPaceBlock);if(pace>=.2&&pace<=3.5)scoutPace=pace;}scoutPaceBlock=done;scoutPaceAt=at;
   scout.Count("leituras da cadeia");foreach(var l in r.V2.Rows.Concat(r.V3.Rows).Where(l=>l.Block<=done).OrderBy(l=>l.Block)){string why;var p=FactoryLog.Read(l,out why);scout.Count("eventos lidos");if(p==null){scout.Count(why);continue;}var born=when(l.Block);scout.OnChain(p,born>now?now:born,now);}
   scout.ChainOn.See(when(r.From),at,5);scoutNext=done+1;
  }
  long scoutPaceBlock;DateTime scoutPaceAt;

  // ---- The quotes: at most 30 tokens in a request, in the room that the engine and the positions leave
  internal string ScoutYields(DateTime now){
   if(monitoring)return "o monitor de posições está consultando";if(PublicApi.Pressed(now))return "a fonte limitou o programa há pouco";return monitorFailures>0&&books.Values.Any(b=>b.Positions.Count>0)?"o monitor de posições falhou na última leitura":null;
  }
  internal async Task ScoutQuotes(DateTime now){
   string wait=closing||storageFault?"o programa está parando":ScoutYields(now);scoutQuoteWait=wait??"";if(wait!=null)return;var asks=scout.Pick(now);if(asks.Count==0)return;
   var ids=asks.Select(a=>a.Case.CA).ToArray();var ask=new WebAsk{Study=StudiesP1.Candidate,Chain=Chains.Bsc,Priority=StudyPriority.Background,Url="https://api.dexscreener.com/tokens/v1/bsc/"+string.Join(",",ids)};var web=SpareWeb.Now;
   scoutAsked=now;wait=web.Refusal(ask);scoutQuoteWait=wait??"";if(wait!=null)return;
   scoutAsking=true;try{
    scout.Asking(asks,now);var got=await Task.Run(()=>web.Ask(ask));if(closing)return;var all=got.Ok?PublicApi.ScoutRows(got,ask.Url,ids):null;if(all==null){scoutQuoteWait=got.Why??"resposta ilegível";scout.Count(got.Issue==AskIssue.Limited?"a fonte limitou o candidato":"consultas do candidato sem resposta");}
    var usable=(all??new List<Token>()).Where(ScoutMeasures).ToArray();var held=asks.ToDictionary(a=>a.Case.CA,a=>a.Case,StringComparer.OrdinalIgnoreCase);
    // The result needs the same pool. The first quote takes the pool that the scanner would take.
    var rows=PublicApi.Pick(usable.Where(t=>held[t.Address].Takes(t.Pair))).ToDictionary(t=>t.Address,StringComparer.OrdinalIgnoreCase);
    scout.Answered(asks,all==null?ids:new string[0],rows,ScoutPasses,DateTime.UtcNow);
   }catch(Exception e){ScoutNote("consulta não concluída: "+e.GetType().Name);}finally{scoutAsking=false;}
  }
  // Judged against the quotes of the engine, which this never changes, and against the ones that this study received.
  bool ScoutMeasures(Token t){ledger.See(t,false);var engine=t.Photo;scoutLedger.See(t);if(engine==Photo.Older||engine==Photo.Unsure)t.Photo=engine;return !QuoteLedger.Refused(t);}

  // ---- Records
  void ScoutDone(FoundCase c){DiagnosticsLog.Write("descoberta_casos",DiscoveryBook.Header,scout.Cells(c));ScoutReady(c);}
  // Evidence for the page of readiness, once for each pool, when its case ends. Only pools whose beginning was looked at, and only the ones that had a price: a pool that no source quoted
  // is not a delay of the scanner. The coverage needs the reading of the chain, because without it nobody knows what the scanner did not see.
  public const int ScoutOnTime=120;
  void ScoutReady(FoundCase c){
   if(!FoundCase.Is(c.Created)||c.Created<scout.Began||!FoundCase.Is(c.Reference)||!scout.ScanOn.Covers(c.Created,c.Created.AddMinutes(10)))return;bool seen=FoundCase.Is(c.Scan);double late=seen?Math.Max(0,(c.Scan-c.Created).TotalSeconds):0;
   ReadyFeed.Tell(ReadyFeed.ScannerTime,seen&&late<=ScoutOnTime?1:0,1,!seen?"o scanner não viu o pool":late<=ScoutOnTime?null:"primeira cotação mais de "+ScoutOnTime+" s depois da criação");
   if(scout.Fair(c)&&FoundCase.Is(c.Chain))ReadyFeed.Tell(ReadyFeed.ScannerCoverage,seen?1:0,1,seen?null:"pool lido na cadeia e cotado, que o scanner não mostrou");
  }
  internal void ScoutSave(DateTime now){scoutSaved=now;if(storageFault)return;try{Atomic(ScoutPath(),ScoutJson().Serialize(new ScoutState{Book=scout,Next=scoutNext}));}catch(Exception e){if(scoutFailed++==0)ScoutNote("não pôde ser gravada, nova tentativa em dois minutos: "+e.GetType().Name);}}
  partial void ScoutClose(){Moments.Silence("descoberta");LogTaps.Silence("descoberta");if(scout!=null)ScoutSave(DateTime.UtcNow);}
  partial void ScoutExport(string stage){
   if(scout==null)return;Action<string,string,IEnumerable<object[]>> file=(name,header,rows)=>{using(var w=new StreamWriter(Path.Combine(stage,name),false,new UTF8Encoding(true))){w.WriteLine(header);foreach(var r in rows)w.WriteLine(string.Join(",",r.Select(DiagnosticsLog.Cell)));}};
   var s=DiscoverySummary.Of(scout);file("descoberta_casos.csv",DiscoveryBook.Header,scout.All.Select(scout.Cells));file("descoberta_comparacao.csv",DiscoveryGroup.Header,s.Groups.Select(g=>g.Cells()));
   file("descoberta_tempos.csv","medida,casos,mediana_s,p95_s,maior_s",s.Delays.Concat(new[]{new KeyValuePair<string,double[]>("intervalo real entre renovações da página",renewals.Gaps.ToArray()),new KeyValuePair<string,double[]>("antecedência do candidato",s.Lead.ToArray()),new KeyValuePair<string,double[]>("antecedência da fila sozinha, negativa quando chegou depois",s.Own.ToArray())}).Select(d=>new object[]{d.Key,d.Value.Length,DiscoverySummary.At(d.Value,.5),DiscoverySummary.At(d.Value,.95),DiscoverySummary.At(d.Value,1)}));
   file("descoberta_contagens.csv","item,quantidade",scout.Counts.OrderBy(c=>c.Key,StringComparer.Ordinal).Select(c=>new object[]{c.Key,c.Value}));
  }
  partial void ScoutReport(List<StudyReport> to){if(scout!=null)to.Add(new StudyReport{Front="P1-B",Title="Scanner e descoberta",Text=ScoutText()});}
  partial void ScoutPage(List<StudyPage> to){var box=R();to.Add(new StudyPage{Title="Scanner",Content=Frame(box,8),Render=()=>SetText(box,ScoutText())});}
  string ScoutText(){
   if(scout==null)return "Desligado. Em Configurações, \"Medição do scanner\" mede o scanner atual sem fazer consultas, e \"Scanner experimental\" compara com um scanner que também lê a cadeia. Nenhum dos dois entrega algo ao agente.";
   var pt=CultureInfo.GetCultureInfo("pt-BR");var s=DiscoverySummary.Of(scout);var b=new StringBuilder();Func<double?,string> sec=v=>v.HasValue?v.Value.ToString("0",pt)+" s":"sem dados";Func<double[],string> times=v=>v.Length==0?"sem dados":"mediana "+sec(DiscoverySummary.At(v,.5))+", 95% até "+sec(DiscoverySummary.At(v,.95))+", maior "+sec(DiscoverySummary.At(v,1))+" ("+v.Length+" casos)";
   bool on=Studies.On(StudiesP1.Candidate);int memory,sent,refused;lock(scoutPageGate){memory=scoutPageMemory;sent=scoutPageSent;refused=scoutPageRefused;}
   b.Append("O scanner em uso não muda. Este estudo mede quando ele vê um pool novo e o que um scanner com leitura da cadeia teria visto.\r\n\r\nScanner atual: "+(ScoutLooks?"sendo medido":"medição desligada")+". Leitura da cadeia: "+(!on?"desligada, nenhuma consulta":scoutChainWait==""?"ativa":"esperando: "+scoutChainWait)+". Cotações do candidato: "+(!on?"desligadas":scoutQuoteWait==""?"ativas":"esperando: "+scoutQuoteWait)+".\r\n");
   b.Append("\r\nPágina de pools novos do scanner atual, desde que o programa abriu:\r\n  Renovações: "+renewals.Count+". Intervalo real: "+times(renewals.Gaps.ToArray())+".\r\n  Pedidos do scanner: "+(memory+sent+refused)+", dos quais "+sent+" foram à fonte, "+memory+" foram respondidos pela memória do programa e "+refused+" ficaram sem orçamento.\r\n  Páginas sem nenhuma linha repetida: "+renewals.Full+". Nelas, pools podem ter passado sem aparecer.\r\n\r\nTempos:\r\n");foreach(var d in s.Delays)b.Append("  "+char.ToUpper(d.Key[0],pt)+d.Key.Substring(1)+": "+times(d.Value)+"\r\n");
   b.Append("\r\nComparação dos pools criados enquanto os dois lados olhavam: "+s.Fair+". Fora da comparação, porque um dos lados não olhava: "+s.Unfair+".\r\n");
   if(s.Fair>0){foreach(var g in s.Groups)b.Append("  "+char.ToUpper(g.Side[0],pt)+g.Side.Substring(1)+": "+g.All+(g.All==0?"":". Passaram nos filtros de mercado: "+g.Passed+". Encerrados: "+g.Closed+", dos quais "+g.Dry+" perderam a liquidez, "+g.Rose+" subiram 50% em algum momento e "+g.Unknown+" ficaram sem medida aos 60 minutos. Mediana aos 60 minutos, com a perda total incluída: "+(g.Move.HasValue?g.Move.Value.ToString("0.0",pt)+"%":"sem dados"))+".\r\n");
    b.Append("  Antecedência do candidato nos que o scanner atual cotou: "+times(s.Lead.ToArray())+". Ele cotou antes em "+s.Lead.Count(v=>v>0)+", e zero quer dizer que o scanner atual foi o primeiro.\r\n  A fila sozinha cotou antes em "+s.Own.Count(v=>v>0)+" e depois em "+s.Own.Count(v=>v<0)+". Em "+s.NoOwn+" ela não perguntou, porque o scanner atual já tinha a cotação.\r\n");}
   b.Append("\r\nRecusados por motivo que pode passar: "+s.Recheckable+". Reavaliados depois de sair do radar: "+s.Rechecked+". Passaram depois nos filtros de mercado: "+s.Returned+", e em "+s.ReturnedAlone+" o scanner atual não viu isso.\r\n");
   if(scout.Counts.Count>0){b.Append("\r\nContagens:\r\n");foreach(var c in scout.Counts.OrderByDescending(c=>c.Value))b.Append("  "+c.Value+": "+c.Key+"\r\n");}foreach(var n in scoutNotes)b.Append("  "+n+"\r\n");
   b.Append("\r\nPassar nos filtros de mercado não é aprovação: contrato, gráfico e cadeia não são consultados para estes tokens. Subir 50% não é lucro, porque nada diz que a venda seria possível. Nenhum filtro mudou.");return b.ToString();
  }
 }
 public static partial class PublicApi {
  // The same reading of a quote that the scanner uses. Null = the answer is not a list. It keeps the pools without liquidity, which are a result and never a quote.
  internal static List<Token> ScoutRows(WebAnswer a,string url,ICollection<string> ids){
   var rows=SpareWeb.Json(a.Text) as System.Collections.IList;if(rows==null)return null;var list=new List<Token>();
   foreach(var x in rows){var t=ParseRow(x,true);if(t==null||!ids.Contains(t.Address,StringComparer.OrdinalIgnoreCase))continue;t.Route=url;t.Asked=a.AskedAt;t.Seen=a.ReceivedAt;t.CacheAge=a.CacheAge;list.Add(t);}return list;
  }
 }
}
