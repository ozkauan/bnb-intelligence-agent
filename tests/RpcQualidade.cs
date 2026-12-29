// Quality of the quotes and coverage of the refusals. Every token, pool and price is fictitious and nothing leaves the computer.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 public partial class MainForm {
  static void QualityTests(Dictionary<string,Action> to,FakeNet net){
   to["rpc qualidade medidas"]=QualityRules;to["rpc qualidade no programa"]=()=>QualityLive(net);to["rpc rejeitados casos"]=FunnelRules;to["rpc rejeitados no programa"]=()=>FunnelLive(net);to["rpc rejeitados lacunas"]=()=>FunnelGaps(net);to["rpc rejeitados reinicio"]=()=>FunnelRestart(net);to["rpc rejeitados sorteio"]=()=>FunnelDrawn(net);to["rpc rejeitados ritmo"]=()=>FunnelPace(net);
  }
  static readonly DateTime Q0=new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc);
  static HeardQuote QuoteHeard(double? price,double? liquidity,double second,Photo photo=Photo.New,Action<Token> more=null){
   var t=Quote(PoolA,1);t.Price=price;t.Liquidity=liquidity;t.Seen=t.FirstSeen=Q0.AddSeconds(second);t.Photo=photo;t.Route="https://api.dexscreener.com/tokens/v1/bsc/"+CA;if(more!=null)more(t);
   return new HeardQuote{T=t,At=t.Seen,Price=t.Price,Liquidity=t.Liquidity,Volume=t.Volume,Buys=t.Buys,Sells=t.Sells};
  }
  static StudyReading Reading(QuoteTrack k,string name,double second){return FeedQuality.Readings(k,Q0.AddSeconds(second)).Single(r=>r.Key==name);}
  static void QualityRules(){
   // Asked every 5 s, renewed by the source every 30 s: two different rhythms.
   var q=new FeedQuality();QuoteTrack k=null;for(int i=0;i<=60;i++){int copy=i/6;k=q.Take(QuoteHeard(1+copy*.01,50000+copy,i*5,i%6==0?Photo.New:Photo.Repeated,t=>{t.FirstSeen=Q0.AddSeconds(copy*30);t.Asked=t.Seen.AddMilliseconds(-200);}),Q0.AddSeconds(i*5));}
   var s=q.Sources.Values.Single();Check(s.Quotes==61&&s.New==11&&s.Repeated==50&&SourceQuality.At(s.Asked,.5)==5&&SourceQuality.At(s.Renewed,.5)==30&&SourceQuality.At(s.Renewed,.95)==30&&SourceQuality.At(s.Latency,.5)==200,"consultada a cada 5 s, renovada a cada 30 s: "+SourceQuality.At(s.Asked,.5)+" "+SourceQuality.At(s.Renewed,.5));
   Check(!s.Source.Contains(CA)&&s.Source.Contains("/tokens/v1/bsc/")&&q.Count==1&&s.Pools.Count==1,"a fonte aparece sem os contratos: "+s.Source);
   Check(Reading(k,"cotacao_idade_s",300).Value==0&&Reading(k,"cotacao_idade_s",320).Value==20&&Reading(k,"cotacao_idade_s",320).State==ReadingState.Estimated,"idade minima desde a primeira chegada");
   // Frozen: told once, and it ends when the content changes.
   q=new FeedQuality();for(int i=0;i<=80;i++)k=q.Take(QuoteHeard(1,50000,i*5,i==0?Photo.New:Photo.Repeated,t=>t.FirstSeen=Q0),Q0.AddSeconds(i*5));s=q.Sources.Values.Single();Check(s.Frozen==1&&k.Frozen&&Reading(k,"cotacao_congelada",400).Value==1&&Reading(k,"cotacao_idade_s",400).Value==400,"congelada: um caso, com a idade inteira: "+s.Frozen);
   k=q.Take(QuoteHeard(1.1,50010,405),Q0.AddSeconds(405));Check(!k.Frozen&&Reading(k,"cotacao_congelada",405).Value==0&&Reading(k,"cotacao_idade_s",405).Value==0,"conteudo novo encerra");
   // The price moves and the liquidity does not.
   q=new FeedQuality();for(int i=0;i<=20;i++){k=q.Take(QuoteHeard(1+i*.01,50000,i*5),Q0.AddSeconds(i*5));Check(k.Stuck==(i*5>=90),"liquidez parada so depois de 90 s: "+i*5);}Check(q.Sources.Values.Single().Stuck==1&&Reading(k,"liquidez_idade_s",100).Value==100&&Reading(k,"liquidez_idade_s",100).Limits.Contains("mudou"),"um caso, com a idade da liquidez");
   k=q.Take(QuoteHeard(1.3,51000,105),Q0.AddSeconds(105));Check(!k.Stuck&&Reading(k,"liquidez_idade_s",105).Value==0,"liquidez nova encerra");
   q=new FeedQuality();for(int i=0;i<=60;i++)k=q.Take(QuoteHeard(1,50000,i*5,Photo.Repeated),Q0.AddSeconds(i*5));Check(!k.Stuck,"pool parado por inteiro nao e liquidez velha");
   k=q.Take(QuoteHeard(1.1,null,310),Q0.AddSeconds(310));Check(!Reading(k,"liquidez_idade_s",310).Has&&!Reading(k,"liquidez_idade_s",310).Value.HasValue&&q.Sources.Values.Single().Incomplete==1,"liquidez ausente e desconhecida, nunca zero");
   // Cache: only what the server declares. Silence is not an age of zero.
   q=new FeedQuality();q.Take(QuoteHeard(1,50000,0),Q0);var cells=FeedQuality.Cells(q.Sources.Values.Single(),300);var names=FeedQuality.Header.Split(',');Func<string,object> cell=n=>cells[Array.IndexOf(names,n)];Check(cells.Length==names.Length&&cell("idade_cache_media_s")==null&&(int)cell("cache_nao_informado")==1&&cell("divergencia_mediana_pct")==null,"cache nao informado fica desconhecido");
   q.Take(QuoteHeard(2,50000,10,Photo.New,t=>t.CacheAge=30),Q0.AddSeconds(10));q.Take(QuoteHeard(3,50000,20,Photo.New,t=>t.CacheAge=0),Q0.AddSeconds(20));cells=FeedQuality.Cells(q.Sources.Values.Single(),300);Check((double)cell("idade_cache_media_s")==15&&(int)cell("cache_declarado")==2,"idade declarada: "+cell("idade_cache_media_s"));
   // Out of order: said by the ledger, or an arrival older than the last one. The pool keeps what it had.
   q=new FeedQuality();q.Take(QuoteHeard(1,50000,10),Q0.AddSeconds(10));foreach(var late in new[]{QuoteHeard(9,1,12,Photo.Older),QuoteHeard(9,1,13,Photo.Unsure),QuoteHeard(9,1,5)}){k=q.Take(late,Q0.AddSeconds(14));Check(k.Late&&k.Price==1&&k.Liquidity==50000&&k.Seen==Q0.AddSeconds(10)&&Reading(k,"cotacao_fora_de_ordem",14).Value==1,"fora de ordem nao muda o que se sabia");}
   k=q.Take(QuoteHeard(2,50000,20),Q0.AddSeconds(20));s=q.Sources.Values.Single();Check(!k.Late&&s.Older==1&&s.Unsure==1,"a proxima em ordem encerra");
   foreach(var bad in new Action<Token>[]{t=>t.Volume=null,t=>t.Buys=null,t=>t.Sells=null,t=>t.Price=null}){q=new FeedQuality();q.Take(QuoteHeard(1,50000,0,Photo.New,bad),Q0);Check(q.Sources.Values.Single().Incomplete==1,"campo ausente conta como incompleta");}
   Check(new FeedQuality().Take(QuoteHeard(1,1,0,Photo.New,t=>t.Address="x"),Q0)==null&&new FeedQuality().Take(QuoteHeard(1,1,0,Photo.New,t=>t.Pair=""),Q0)==null,"sem pool nao ha medida");
   // Two sources: only prices taken close to each other.
   q=new FeedQuality();k=q.Take(QuoteHeard(1,50000,0),Q0);Func<double?,double?,double,PriceProof> two=(a,b,gap)=>new PriceProof{Address=CA,Pair=PoolA,Dex=Dex,Primary=a,Secondary=b,PrimarySeen=Q0,Seen=Q0.AddSeconds(gap)};
   Check(q.Compare(two(1,1.05,10))==5&&k.Gap==5&&Reading(k,"cotacao_divergencia_pct",60).Value==5&&!q.Compare(two(1,3,61)).HasValue&&!q.Compare(two(0,3,1)).HasValue&&!q.Compare(two(1,null,1)).HasValue&&!q.Compare(null).HasValue&&k.Gap==5,"divergencia so entre leituras proximas e validas");
   Check(FeedQuality.Readings(k,Q0.AddMinutes(11)).All(r=>r.Key!="cotacao_divergencia_pct"),"comparacao antiga deixa de ser mostrada");Check(q.Compare(two(1,9,5))==800&&Reading(k,"cotacao_divergencia_pct",60).Value==100&&Reading(k,"cotacao_divergencia_pct",60).Limits.Contains("passa de 100"),"acima do limite do contrato, avisa");
   // Memory has a limit, whatever arrives.
   q=new FeedQuality();for(int i=0;i<FeedQuality.Pools*2;i++){int n=i;q.Take(QuoteHeard(1,50000,i*.01,Photo.New,t=>{t.Address="0x"+n.ToString("x").PadLeft(40,'0');t.Source="fonte "+n%100;}),Q0.AddSeconds(i*.01));}Check(q.Count<=FeedQuality.Pools&&q.Sources.Count<=41,"memoria limitada: "+q.Count+" pools, "+q.Sources.Count+" fontes");
   q.Take(QuoteHeard(1,50000,3600),Q0.AddHours(1));Check(q.Count==1,"o que deixou de aparecer e esquecido: "+q.Count);
  }
  static string[] LogLines(string dir,string name){return Directory.GetFiles(dir,name+".csv",SearchOption.AllDirectories).SelectMany(File.ReadAllLines).ToArray();}
  static MainForm Quiet(string data){var f=Open(data);foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer,f.chainTimer})t.Stop();return f;}
  static void QualityLive(FakeNet net){
   net.ResetChain();net.Pools.Clear();string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));ReadingBoard.Reset();
   using(var f=Quiet(NewFolder())){
    string before=State(f);int calls=net.Count("");for(int i=0;i<4;i++){var t=Quote(PoolA,1+i*.1);t.Route="monitor";f.TrackQuotes(new[]{t},"Monitor");System.Threading.Thread.Sleep(40);}f.ChainStudiesTick(DateTime.UtcNow);
    var asset=new AssetKey(CA,PoolA,Dex);Check(ReadingBoard.Get(asset,"cotacao_idade_s")!=null&&ReadingBoard.Get(asset,"cotacao_congelada").Value==0&&ReadingBoard.Get(asset,"cotacao_divergencia_pct")==null,"indicadores no quadro, e o que nao foi medido nao aparece");
    Check(net.Count("")==calls&&State(f)==before&&f.queues.Count==0&&f.watches.Count==0,"nenhuma consulta e nenhuma mudanca no motor");
    var ear=Moments.Listeners.Single(x=>x.Study==AccessListener);Check(ear.Total==4&&ear.Ms/ear.Total<1&&ear.Faults==0,"ouvir custa menos de 1 ms: "+ear.Ms/ear.Total);
    f.TrackQuotes(Enumerable.Range(0,10).Select(i=>Quote(PoolA,2+i*.01)).ToArray(),"Monitor");lock(f.heardQuotes){while(f.heardQuotes.Count<HeardLimit)f.heardQuotes.Add(QuoteHeard(1,1,0));}var more=Quote(PoolA,5);f.HearQuote(new Moment{Kind=MomentKind.Quote,Token=more,At=DateTime.UtcNow});Check(f.heardLost==1&&f.heardQuotes.Count==HeardLimit,"fila com limite, e a perda e contada");
    f.QualityTick(DateTime.UtcNow);f.QualityWrite(DateTime.UtcNow);Check(f.heardLost==0&&f.quality.Sources.Count==0&&f.qualityDay.Count>0,"cada periodo comeca do zero");
    string stage=NewFolder();Directory.CreateDirectory(stage);f.ExportChainStudies(stage);var lines=File.ReadAllLines(Path.Combine(stage,"estudos-cadeia","qualidade_fontes.csv"));Check(lines.Length==1+f.qualityDay.Count&&lines[0]=="fim_utc,"+FeedQuality.Header,"arquivo do diagnostico");Check(f.ChainReports().Any(r=>r.Title=="Qualidade das cotações"&&r.Text.Contains("cotações de")),"relatorio na tela");Directory.Delete(stage,true);
    f.CloseChainStudies();Check(Moments.Listeners.All(x=>x.Study!=AccessListener),"quem fecha para de ouvir");f.closing=true;
   }
   DiagnosticsLog.Close();Check(LogLines(dir,"qualidade_fontes").Length>1&&LogLines(dir,"falhas").Any(l=>l.Contains("não medidas")),"registros");Directory.Delete(dir,true);ReadingBoard.Reset();
  }

  // ---- Coverage of the refusals
  static RefusalCase OneCase(string id="a",DateTime? first=null){return new RefusalCase{Id=id,CA=CA,Pair=PoolA,Dex=Dex,First=first??Q0,Last=first??Q0,Outcome=RefusalFunnel.Running,Stage=RefusalFunnel.StageNone,Price=1,Liquidity=1000,Refusals=1};}
  static ShadowStudy Studied(params int[] ok){var a=new ShadowStudy{Address=CA,Pair=PoolA,Dex=Dex,Started=Q0,Samples=ok.Length,Complete=true,Trace=new StudyTrace{Readings=ok.Length}};foreach(int h in ShadowStudy.Horizons){string k=h.ToString();a.Raw[k]=ok.Contains(h)?1:(double?)null;a.Quality[k]="x";}return a;}
  static void FunnelRules(){
   var c=OneCase();Check(RefusalFunnel.Finish(c,Studied(5,15,30,60,120),Q0)&&c.Outcome==RefusalFunnel.Full&&c.Why==null&&c.Gaps.Count==0,"completo");
   c=OneCase();c.Gaps["30"]="a fonte falhou";Check(RefusalFunnel.Finish(c,Studied(5,15),Q0)&&c.Outcome==RefusalFunnel.Partial&&c.Gaps.Count==3&&c.Gaps["30"]=="a fonte falhou"&&c.Why.Contains("60, 120 min: o programa estava fechado ou parado"),"em parte, com o motivo de cada janela: "+c.Why);
   c=OneCase();Check(RefusalFunnel.Finish(c,Studied(),Q0)&&c.Outcome==RefusalFunnel.NoQuote&&c.Gaps.Count==5,"sem cotacao");
   c=OneCase();var dry=Studied(5);dry.Trace.Drained=Q0.AddMinutes(9);Check(RefusalFunnel.Finish(c,dry,Q0)&&c.Outcome==RefusalFunnel.Dry&&c.Gaps.Count==0,"perdeu a liquidez nao e falta de cotacao");
   Check(!RefusalFunnel.Finish(c,Studied(5,15),Q0)&&c.Outcome==RefusalFunnel.Dry&&RefusalFunnel.Finish(c,Studied(5,15,30,60,120),Q0)&&c.Outcome==RefusalFunnel.Full,"dois estudos do mesmo pool: vale o que mediu mais");
   // The draw: the same in any order and on any computer, about ten in each hundred, and a new one each day.
   int drawn=0,again=0;for(int i=0;i<20000;i++){string key="0x"+i.ToString("x").PadLeft(40,'0')+"|par|dex";bool a=RefusalFunnel.Draw(key,Q0),b=RefusalFunnel.Draw(key.ToUpperInvariant(),Q0.AddHours(23));Check(a==b,"o mesmo sorteio no mesmo dia");if(a)drawn++;if(a&&RefusalFunnel.Draw(key,Q0.AddDays(1)))again++;}Check(drawn>1800&&drawn<2200&&again>100&&again<320,"sorteio de 10%, e outro a cada dia: "+drawn+" "+again);
   // What passes by: only inside the two hours, and an unknown price never becomes a number.
   c=OneCase();RefusalFunnel.Pass(c,2,1000,Q0);RefusalFunnel.Pass(c,9,1000,Q0.AddMinutes(121));RefusalFunnel.Pass(c,null,null,Q0.AddMinutes(1));RefusalFunnel.Pass(c,double.NaN,900,Q0.AddMinutes(1));Check(c.Seen==0&&!c.SeenHigh.HasValue&&!c.SeenLow.HasValue&&!c.SeenDry,"fora das duas horas ou sem preco nada muda");
   RefusalFunnel.Pass(c,1.6,1000,Q0.AddMinutes(10));RefusalFunnel.Pass(c,.5,1000,Q0.AddMinutes(20));Check(c.Seen==2&&c.SeenHigh==60&&c.SeenLow==-50&&c.SeenLast==-50&&c.SeenMinutes==20,"maior, menor e ultimo: "+c.SeenHigh+" "+c.SeenLow);RefusalFunnel.Pass(c,.5,5,Q0.AddMinutes(30));Check(c.SeenDry,"liquidez a menos de 1% da inicial");
   // Every case is in one line only, and nothing is left out of the total.
   var r=new Random(7);var many=Enumerable.Range(0,3000).Select(i=>{var x=OneCase("c"+i);x.Outcome=RefusalFunnel.Outcomes[r.Next(RefusalFunnel.Outcomes.Length)];if(x.Outcome==RefusalFunnel.Never)x.Why=r.Next(2)==0?"sem vaga nos estudos":null;x.NoPlace=r.Next(3)==0;return x;}).ToArray();var sum=FunnelSummary.Of(many);
   Check(sum.All==3000&&sum.By.Values.Sum()==3000&&sum.Never.Values.Sum()==sum.By[RefusalFunnel.Never]&&sum.Never.ContainsKey("motivo não registrado")&&sum.Cells().Length==FunnelSummary.Header.Split(',').Length&&RefusalFunnel.Cells(many[0]).Length==RefusalFunnel.CaseHeader.Split(',').Length,"a soma fecha");Check(!FunnelSummary.Of(new RefusalCase[0]).Covered.HasValue,"sem casos encerrados a cobertura e desconhecida, nao zero");
  }
  static void FunnelLive(FakeNet net){
   net.ResetChain();net.Pools.Clear();string dir=NewFolder();DiagnosticsLog.Close();DiagnosticsLog.Init(Path.Combine(dir,"registros"));Studies.Use(null);const string why="Nenhum perfil: Momentum nao confirmado";
   using(var f=Quiet(NewFolder())){
    Studies.Use(null);string before=State(f);int calls=net.Count("");
    f.ViewBook(W,()=>{for(int round=0;round<3;round++)for(int i=1;i<=60;i++)f.TryShadow(W,f.Refusal(i),why);var curve=f.Refusal(200);curve.Dex="fourmeme";curve.Pair=curve.Address+":4meme";f.TryShadow(W,curve,"Cotacao: Curva Four.meme (somente pesquisa)");f.TryShadow(W,f.Refusal(201),"Nenhum perfil: Market cap acima do maximo");});
    var s=f.FunnelNow(DateTime.UtcNow);Check(s.All==62&&s.By[RefusalFunnel.Running]==62&&s.NoPlace==12&&s.Outside==2&&s.Drawn==0&&s.Eligible==1&&f.caseIds.Values.Count(c=>c.Refusals==3)==60,"cada pool uma vez, com as repeticoes contadas: "+s.All+" "+s.NoPlace+" "+s.Outside+" "+s.Eligible);
    Check(f.shadows.Count==48&&f.census.Count==0&&net.Count("")==calls&&State(f)==before,"desligado: os mesmos 48 estudos, nenhuma consulta e nenhuma mudanca nas carteiras");
    // Quotes that arrive for other reasons are noted, also for who has no place.
    var lost=f.caseIds.Values.First(c=>c.NoPlace);lost.First=lost.First.AddMinutes(-20);var seen=f.Refusal(1);seen.Address=lost.CA;seen.Pair=lost.Pair;seen.Price=1.7;f.PassingQuote(new HeardQuote{T=seen,At=DateTime.UtcNow,Price=seen.Price,Liquidity=seen.Liquidity},DateTime.UtcNow);Check(lost.Seen==1&&lost.SeenHigh==70,"alta de quem ficou sem vaga: "+lost.SeenHigh);
    var refused=f.Refusal(1);refused.Address=lost.CA;refused.Pair=lost.Pair;refused.Photo=Photo.Older;f.PassingQuote(new HeardQuote{T=refused,At=DateTime.UtcNow,Price=99,Liquidity=1},DateTime.UtcNow);Check(lost.Seen==1&&!lost.SeenDry,"cotacao recusada nao conta");
    // Two hours and ten minutes later. The studies still running are waited for.
    foreach(var c in f.caseIds.Values)c.First=c.First.AddMinutes(-131);f.casesStep=DateTime.MinValue;f.FunnelTick(DateTime.UtcNow);s=f.FunnelNow(DateTime.UtcNow);
    Check(s.By[RefusalFunnel.Never]==14&&s.By[RefusalFunnel.Running]==48&&s.Never["sem vaga nos estudos"]==12&&s.Never.Count==3&&s.Seen==1&&s.SeenRise==1,"sem acompanhamento, com o motivo de cada um: "+string.Join("; ",s.Never.Select(x=>x.Key+"="+x.Value)));
    // One study ends complete, one loses the liquidity, one has no quote, and one disappears.
    var all=f.shadows.ToArray();Action<ShadowStudy,int[]> end=(a,ok)=>{a.Started=a.Started.AddMinutes(-126);foreach(int h in ShadowStudy.Horizons){a.Raw[h.ToString()]=ok.Contains(h)?1:(double?)null;a.Quality[h.ToString()]="x";}a.Samples=a.Trace.Readings=ok.Length;a.Complete=true;f.FinishRejection(a,DateTime.UtcNow);f.shadows.Remove(a);};
    end(all[0],ShadowStudy.Horizons);all[1].Trace.Drained=DateTime.UtcNow;end(all[1],new[]{5});end(all[2],new int[0]);f.shadows.Remove(all[3]);f.casesStep=DateTime.MinValue;f.FunnelTick(DateTime.UtcNow);s=f.FunnelNow(DateTime.UtcNow);
    Check(s.By[RefusalFunnel.Full]==1&&s.By[RefusalFunnel.Dry]==1&&s.By[RefusalFunnel.NoQuote]==1&&s.By[RefusalFunnel.Cut]==1&&s.By[RefusalFunnel.Running]==44&&s.By.Values.Sum()==62,"cada desfecho no seu lugar");Check(Math.Abs(s.Covered.Value-100.0*2/18)<.01,"a cobertura conta tambem quem nao foi acompanhado: "+s.Covered);
    string stage=NewFolder();Directory.CreateDirectory(stage);f.ExportChainStudies(stage);Check(File.ReadAllLines(Path.Combine(stage,"estudos-cadeia","rejeitados_casos.csv")).Length==63&&File.ReadAllLines(Path.Combine(stage,"estudos-cadeia","rejeitados_cobertura.csv")).Length==2,"arquivos do diagnostico");Directory.Delete(stage,true);
    var text=f.ChainReports().Single(r=>r.Title=="Cobertura dos rejeitados").Text;Check(text.Contains("últimas 24 horas: 62")&&text.Contains("12: sem vaga nos estudos")&&text.Contains("nenhuma consulta a mais"),"relatorio: "+text);f.closing=true;
   }
   DiagnosticsLog.Close();Check(LogLines(dir,"shadow_casos").Length==19,"um registro por caso encerrado: "+LogLines(dir,"shadow_casos").Length);Directory.Delete(dir,true);
  }
  // Why each window has no measure, through the real steps of the study.
  static void FunnelGaps(FakeNet net){
   net.ResetChain();net.Pools.Clear();net.Pools.Add(new FakePool{CA=Other,Pair=PoolB});
   using(var f=Quiet(NewFolder())){
    f.SpareOn();f.ViewBook(W,()=>{for(int i=1;i<=49;i++)f.TryShadow(W,f.Refusal(i),"Nenhum perfil: Momentum nao confirmado");});var a=f.census.Single();var c=f.CaseOf(a);Check(c!=null&&c.Stage==RefusalFunnel.StageLight&&c.NoPlace,"o acompanhamento leve tambem e um acompanhamento");
    c.First=a.Started=a.LastQuote=DateTime.UtcNow.AddMinutes(-5.2);Action again=()=>{a.LastAttempt=DateTime.MinValue;PublicApi.ResetLimits();f.SpareOn();};Func<string> gap=()=>{string x;return c.Gaps.TryGetValue("5",out x)?x:"";};
    f.monitoring=true;again();Wait(f.FollowCensus());f.monitoring=false;Check(gap().StartsWith("cedeu a vez: o monitor"),"cedeu: "+gap());
    net.Down.Add("dexscreener");again();Wait(f.FollowCensus());net.Down.Clear();Check(gap()=="a fonte falhou","fonte fora do ar: "+gap());again();Wait(f.FollowCensus());Check(gap()=="a fonte respondeu sem este par","resposta sem o par: "+gap());
    again();f.Prefs.LightFollow=false;Wait(f.FollowCensus());Check(gap()=="a opção foi desligada","desligada: "+gap());
    // The source comes back in time: the window is measured and the gap does not stay.
    net.Pools.Add(new FakePool{CA=a.Address,Pair=a.Pair,Price=1.2});again();Wait(f.FollowCensus());Check(a.Raw.ContainsKey("5")&&a.Raw["5"].HasValue,"a fonte voltou dentro da janela");a.Started=c.First=DateTime.UtcNow.AddMinutes(-126);again();Wait(f.FollowCensus());Check(!c.Open&&c.Outcome==RefusalFunnel.Partial&&!c.Gaps.ContainsKey("5")&&c.Gaps["60"]=="o programa estava fechado ou parado","o que foi medido nao e lacuna: "+c.Outcome+" "+c.Why);f.closing=true;
   }net.Pools.Clear();
  }
  static void FunnelRestart(FakeNet net){
   net.ResetChain();net.Pools.Clear();string home=NewFolder();const string why="Nenhum perfil: Momentum nao confirmado";string id;
   using(var f=Quiet(home)){f.ViewBook(W,()=>{for(int i=1;i<=50;i++)f.TryShadow(W,f.Refusal(i),why);});f.SaveCases(DateTime.UtcNow);var c=f.caseIds.Values.First();id=c.Id;c.Refusals=9;f.casesDirty.Add(id);f.SaveShadows();f.CloseChainStudies();f.closing=true;}
   string file=Directory.GetFiles(Path.Combine(home,"estudos-cadeia","acesso"),"rejeitados-*.ndjson").Single();Check(File.ReadAllLines(file).Length==51,"uma linha por mudanca");
   // A line cut by a sudden stop, and garbage, never take the rest.
   File.AppendAllText(file,"{\"Id\":\"cortad\n[]\n{\"Id\":\"x\",\"CA\":\"y\"}\n{\"Id\":\"meio");
   using(var f=Quiet(home)){Check(f.caseIds.Count==50&&f.caseIds[id].Refusals==9&&f.caseIds.Values.All(c=>c.Open&&c.First.Kind==DateTimeKind.Utc)&&f.accessNotes.Any(x=>x.Contains("4 linhas")),"volta com a ultima linha de cada caso, e as danificadas sao contadas: "+f.caseIds.Count+" "+string.Join(";",f.accessNotes));
    f.ViewBook(W,()=>f.TryShadow(W,f.Refusal(1),why));Check(f.caseIds.Count==50,"a mesma rejeicao nao vira outro caso depois de reabrir");
    // Closed for hours: who was being followed was interrupted, and the program says so.
    f.shadows.Clear();foreach(var c in f.caseIds.Values)c.First=c.First.AddHours(-3);f.casesStep=DateTime.MinValue;f.FunnelTick(DateTime.UtcNow);var s=f.FunnelNow(DateTime.UtcNow);Check(s.By[RefusalFunnel.Cut]==48&&s.By[RefusalFunnel.Never]==2,"interrompidos: "+s.By[RefusalFunnel.Cut]);
    foreach(var c in f.caseIds.Values)c.First=c.First.AddHours(-50);f.casesStep=DateTime.MinValue;f.FunnelTick(DateTime.UtcNow);Check(f.caseIds.Count==0&&f.cases.Count==0,"casos antigos saem da memoria");
    // The disk refuses: nothing is lost in the memory and the next minute tries again.
    f.ViewBook(W,()=>f.TryShadow(W,f.Refusal(900),why));int n=f.casesDirty.Count;using(new FileStream(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None))f.SaveCases(DateTime.UtcNow);bool kept=f.casesDirty.Count==n;f.SaveCases(DateTime.UtcNow);Check(n>0&&f.casesDirty.Count==0&&(kept||Environment.OSVersion.Platform==PlatformID.Unix),"disco recusa e depois aceita");
    // The same tokens refused again every minute do not fill the disk. The counts are written every half hour and at the end.
    long size=new FileInfo(file).Length;f.ViewBook(W,()=>{for(int round=0;round<200;round++){f.TryShadow(W,f.Refusal(900),why);f.SaveCases(DateTime.UtcNow);}});var again=f.caseIds.Values.Single();Check(new FileInfo(file).Length==size&&again.Refusals==201,"200 repeticoes, nenhum byte a mais");again.Saved=again.Saved.AddMinutes(-31);f.ViewBook(W,()=>f.TryShadow(W,f.Refusal(900),why));f.SaveCases(DateTime.UtcNow);Check(new FileInfo(file).Length>size,"depois de meia hora, uma linha");
    // A file that reached its limit is written again with one line for each case.
    using(var s2=new FileStream(file,FileMode.Append,FileAccess.Write))s2.SetLength(RefusalFunnel.FileBytes);f.casesDirty.Add(again.Id);f.SaveCases(DateTime.UtcNow);Check(new FileInfo(file).Length<5000&&File.ReadAllLines(file).Length==1,"arquivo no limite e refeito com o que vale: "+new FileInfo(file).Length);
    // Old files leave by themselves.
    string folder=Path.GetDirectoryName(file);for(int i=1;i<=30;i++)File.WriteAllText(f.CaseFile(DateTime.UtcNow.Date.AddDays(-i)),"{}\n");f.TrimCases();Check(Directory.GetFiles(folder,"rejeitados-*.ndjson").Length==RefusalFunnel.KeepDays&&File.Exists(file),"no maximo 14 dias em disco");f.closing=true;}
   Directory.Delete(home,true);
  }
  static void FunnelDrawn(FakeNet net){
   net.ResetChain();net.Pools.Clear();const string why="Nenhum perfil: Market cap acima do maximo";HashSet<string> first=null;
   foreach(bool backwards in new[]{false,true})using(var f=Quiet(NewFolder())){
    Studies.Use(new Dictionary<string,bool>{{Studies.Coverage,true}});try{
     string before=State(f);int calls=net.Count("");var order=Enumerable.Range(1,300);if(backwards)order=order.Reverse();f.ViewBook(W,()=>{foreach(int i in order)f.TryShadow(W,f.Refusal(i),why);});var s=f.FunnelNow(DateTime.UtcNow);
     var got=new HashSet<string>(f.census.Select(a=>a.Address));Check(s.Eligible==300&&s.Drawn==got.Count&&got.Count>10&&got.Count<60&&f.census.All(a=>a.Experiment==RefusalFunnel.DrawExperiment&&a.Trace.Light)&&f.shadows.Count==0,"sorteados sem ocupar as vagas do estudo: "+got.Count);if(first==null)first=got;Check(first.SetEquals(got),"a ordem de chegada nao muda o sorteio");
     Check(net.Count("")==calls&&State(f)==before&&f.RejectionNow().Running==0,"o sorteio nao consulta nada na hora e fica fora do resumo das rejeicoes");
     // Refused again later: who was not drawn at the first refusal never enters, because by then the choice would know the price.
     f.ViewBook(W,()=>{foreach(int i in order)f.TryShadow(W,f.Refusal(i),why);});Check(f.census.Count==got.Count,"uma chance so");
     var a0=f.census[0];a0.Started=a0.LastQuote=DateTime.UtcNow.AddMinutes(-126);f.CaseOf(new Token{Address=a0.Address,Pair=a0.Pair,Dex=a0.Dex},why).First=a0.Started;f.SpareOn();f.Prefs.LightFollow=false;Wait(f.FollowCensus());Check(!f.census.Contains(a0)&&f.rejections.Count==0,"terminado: registro proprio, fora do resumo");
     // Many days in one: the places of the draw have a limit, and the rest is counted as eligible and not followed.
     f.ViewBook(W,()=>{for(int i=1000;i<2500;i++)f.TryShadow(W,f.Refusal(i),why);});Check(f.census.Count<=RefusalFunnel.DrawPlaces,"vagas do sorteio com limite: "+f.census.Count);
    }finally{Studies.Use(null);}f.closing=true;
   }
  }
  // The studies stop at once when there is trouble, and come back little by little.
  static void FunnelPace(FakeNet net){
   net.ResetChain();net.Pools.Clear();using(var f=Quiet(NewFolder())){
    f.ViewBook(W,()=>{for(int i=1;i<=48;i++)f.TryShadow(W,f.Refusal(i),"Nenhum perfil: Momentum nao confirmado");});foreach(var a in f.shadows)a.LastAttempt=DateTime.MinValue;var now=DateTime.UtcNow;Func<DateTime,int> ids=t=>f.ShadowIds(t).Length;Check(ids(now)==30,"sem problema, 30 por vez como na 526");
    net.Limited.Add("dexscreener");PublicApi.FetchQuoteBatch(new[]{CA});net.Limited.Clear();now=DateTime.UtcNow;Check(PublicApi.DexPaused(now)&&ids(now)==0,"a fonte limitou: o Shadow para");PublicApi.ResetLimits();
    var steps=new[]{.1,1.9,2.1,4.1}.Select(m=>ids(now.AddMinutes(m))).ToArray();Check(steps.SequenceEqual(new[]{10,10,20,30}),"volta com 10, 20 e 30: "+string.Join(" ",steps));
    f.monitorFailures=1;Check(ids(now.AddMinutes(5))==30,"falha do monitor sem posicao aberta nao muda nada");f.books[W].Positions.Add(new Position{Address=Other,Symbol="X",Cost=5,Qty=1,EntryPair=PoolB,EntryDex=Dex});Check(ids(now.AddMinutes(5.6))==0,"com posicao aberta, o monitor vem primeiro");
    var c=f.CaseOf(f.shadows[0]);var a0=f.shadows[0];a0.Started=c.First=now.AddMinutes(-.1);f.AdvanceShadows(new Dictionary<string,Token>(),new HashSet<string>(),now.AddMinutes(5.6));string gap;Check(c.Gaps.TryGetValue("5",out gap)&&gap.StartsWith("cedeu a vez: o monitor"),"a pausa fica escrita como motivo da lacuna: "+gap);
    f.monitorFailures=0;Check(ids(now.AddMinutes(5.7))==10&&ids(now.AddMinutes(12))==30,"volta de novo aos poucos");f.books[W].Positions.Clear();f.closing=true;
   }
  }
 }
}
