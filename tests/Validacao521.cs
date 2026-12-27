// Segunda revisao independente do PR 8: prazos da validacao operacional e avaliacao de cada posicao pelo monitor de saidas.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 public partial class MainForm {
  static readonly DateTime T0=new DateTime(2026,1,5,10,0,0,DateTimeKind.Utc);
  static PositionCheck Slot521(string symbol,string pool){return new PositionCheck{Wallet=W,Symbol=symbol,Address=CA,Pair=pool,Dex=Dex};}
  // The program working for ten minutes: beats every 30 s, scanner every 30 s, monitor every 5 s. It returns with everything fresh at T0+600 and the last beat at that time.
  static StabilityLog Healthy521(out ServiceState s,params string[] pools){
   var log=new StabilityLog("X");s=new ServiceState{Scanner=true,Exits=true,Records=true};log.Services=s;
   for(int i=0;i<=600;i+=5){var now=T0.AddSeconds(i);if(i%30==0)log.Note(now,s.Collected(now));foreach(var p in pools)log.Note(now,s.Assessed(Slot521(p,p),now,now));log.Note(now,s.Sync(pools.Select(p=>Slot521(p,p)),now));log.Note(now,s.Passed(now));if(i%30==0)log.Beat(now,s);}
   Check(log.Current!=null&&log.Current.Length.TotalSeconds==600&&log.Data.Stops.Count==0,"dez minutos saudaveis validam: "+log.Verdict);return log;
  }
  static void Limits521(){
   var end=T0.AddSeconds(600);ServiceState s;
   // Scanner: useful answers 299, 300 and 301 s apart. The last beat before the recovery saw nothing wrong.
   foreach(int gap in new[]{299,300,301}){
    var log=Healthy521(out s);for(int i=5;i<=290;i+=5){var now=end.AddSeconds(i);log.Note(now,s.Passed(now));if(i%30==20)log.Beat(now,s);}Check(log.Data.Stops.Count==0,"ate 290 s o scanner esta no prazo");
    var back=end.AddSeconds(gap);log.Note(back,s.Passed(back));log.Note(back,s.Collected(back));bool broke=gap>300;Check((log.Current==null)==broke&&log.Data.Stops.Count==(broke?1:0),"scanner de volta apos "+gap+" s");
    var next=end.AddSeconds(320);log.Note(next,s.Passed(next));log.Beat(next,s);Check(log.Current!=null&&(log.Current.Start==next)==broke,"depois de "+gap+" s o trecho "+(broke?"recomeca":"continua"));
    if(broke)Check(log.Data.Stops[0].Reason=="scanner sem resposta útil por mais de 300 s"&&log.Data.Stops[0].Detail=="301 s"&&log.Data.Stops[0].When==back,"interrupcao guarda motivo, duracao e hora: "+log.Data.Stops[0].Text);
    // Without a recovery the check made between beats stops at the same limit.
    log=Healthy521(out s);s.MonitorPass=end.AddSeconds(gap);var p=s.Problem(end.AddSeconds(gap));Check((p!=null)==broke,"sem resposta por "+gap+" s");}
   // Monitor: 59, 60 and 61 s, with nothing to watch and with an open position.
   foreach(int gap in new[]{59,60,61}){
    bool broke=gap>60;var back=end.AddSeconds(gap);var log=Healthy521(out s);log.Beat(end.AddSeconds(30),s);log.Note(back,s.Passed(back));Check((log.Current==null)==broke&&log.Data.Stops.Count==(broke?1:0),"monitor sem posicoes parado por "+gap+" s");if(broke)Check(log.Data.Stops[0].Reason.StartsWith("monitor de saídas sem funcionar",StringComparison.Ordinal),"motivo do monitor");
    log=Healthy521(out s);Check((s.Problem(back)!=null)==broke,"monitor parado visto entre registros, "+gap+" s");
    // The monitor keeps passing and pool A keeps its price. Only pool B is silent.
    log=Healthy521(out s,PoolA,PoolB);for(int i=5;i<gap;i+=5){var now=end.AddSeconds(i);log.Note(now,s.Assessed(Slot521(PoolA,PoolA),now,now));var b=Slot521(PoolB,PoolB);b.State=CheckState.NoQuote;log.Note(now,s.Sync(new[]{Slot521(PoolA,PoolA),b},now));log.Note(now,s.Passed(now));if(i==30)log.Beat(now,s);}
    Check(log.Data.Stops.Count==0&&s.Text(end.AddSeconds(gap)).Contains("Posições avaliadas: 1 de 2"),"posicao saudavel nao esconde a outra: "+s.Text(end.AddSeconds(gap)));var kept=s.Positions.Values.Single(x=>x.Pair==PoolB);Check(kept.Valued==end,"ultima avaliacao valida guardada por pool");
    var seen=s.Problem(back);Check((seen!=null)==broke,"posicao sem avaliacao por "+gap+" s");log.Note(back,s.Assessed(Slot521(PoolB,PoolB),back,back));Check((log.Current==null)==broke&&log.Data.Stops.Count==(broke?1:0),"avaliacao de volta apos "+gap+" s");
    if(broke)Check(log.Data.Stops[0].Reason.EndsWith("sem cotação do par original",StringComparison.Ordinal)&&log.Data.Stops[0].Detail.Contains(PoolB)&&log.Data.Stops[0].Detail.EndsWith("61 s",StringComparison.Ordinal),"interrupcao diz a posicao: "+log.Data.Stops[0].Text);
    log=Healthy521(out s,PoolA);log.Note(back,s.Assessed(Slot521(PoolA,PoolA),end,back));Check(s.Positions.Values.Single().Valued==end&&(s.Problem(back)!=null)==broke,"reler a mesma cotacao nao renova o prazo");
    log=Healthy521(out s,PoolA);log.Note(back,s.Sync(new PositionCheck[0],back));Check((log.Current==null)==broke&&s.Positions.Count==0,"posicao encerrada depois de "+gap+" s sem avaliacao");
   }
   foreach(int gap in new[]{89,90,91}){var log=Healthy521(out s);var next=end.AddSeconds(gap);s.MonitorPass=next;log.Beat(next,s);Check(log.Data.Stops.Count==(gap>90?1:0),"programa sem registro por "+gap+" s");}
   // Off and on again between two beats, and a lost record.
   foreach(var off in new[]{ServiceState.ScannerOff,ServiceState.ExitsOff,ServiceState.Omitted}){var log=Healthy521(out s);var at=end.AddSeconds(7);log.Note(at,new Breach(off));log.Note(end.AddSeconds(29),s.Passed(end.AddSeconds(29)));log.Note(end.AddSeconds(29),s.Collected(end.AddSeconds(29)));log.Beat(end.AddSeconds(30),s);Check(log.Data.Stops.Single().Reason==off&&log.Data.Stops[0].When==at&&log.Current.Length==TimeSpan.Zero&&log.Official.Length.TotalSeconds==600,"interrupcao curta fica registrada: "+off);}
   // Each state has its own reason. A confirmed loss is a conclusion, so it is not in the list.
   foreach(var x in new[]{new{S=CheckState.NoQuote,T="sem cotação do par original"},new{S=CheckState.NoTax,T="sem imposto de venda conhecido"},new{S=CheckState.Suspect,T="liquidez suspeita"},new{S=CheckState.Investigating,T="liquidez em investigação"},new{S=CheckState.Valued,T="regras de saída não concluídas"}}){Healthy521(out s,PoolA);var p=Slot521(PoolA,PoolA);p.State=x.S;var at=end.AddSeconds(61);s.Sync(new[]{p},at);s.Passed(at);Check(s.Problem(at).Reason=="posição sem avaliação válida por mais de 60 s: "+x.T,"motivo proprio: "+x.T);}
  }

  // The scanner collects first and audits later. Only the interval between two collections counts, whatever the audits last.
  static void Collection521(FakeNet net){
   foreach(int gap in new[]{299,300,301})foreach(int before in new[]{0,2,25,90,240})foreach(int after in new[]{0,2,25,90,240}){
    var log=new StabilityLog("X");var s=new ServiceState{Scanner=true,Exits=true,Records=true};DateTime first=T0,second=T0.AddSeconds(gap);bool broke=gap>300;string name="coletas a "+gap+" s, auditorias de "+before+" e "+after+" s";
    for(int i=0;i<=gap+after+30;i++){var now=T0.AddSeconds(i);if(now==first||now==second)log.Note(now,s.Collected(now));if(now==first.AddSeconds(before)||now==second.AddSeconds(after))s.CycleEnd=now;log.Note(now,s.Passed(now));if(i%30==0)log.Beat(now,s);
     if(now==second){Check((log.Data.Stops.Count==1)==broke&&(log.Current==null)==broke,name);Check(s.Collection==second&&s.CycleEnd==(after==0?second:first.AddSeconds(before)),"coleta e fim do ciclo sao horarios separados");}}
    Check(log.Data.Stops.Count==(broke?1:0)&&s.CycleEnd==second.AddSeconds(after),name+", ate o fim do ciclo");if(broke)Check(log.Data.Stops[0].Detail=="301 s","a duracao registrada e a da coleta");
    // What the end of the cycle would have measured: different from the truth whenever the audits differ.
    Check(((second.AddSeconds(after)-first.AddSeconds(before)).TotalSeconds==gap)==(before==after),"o fim do ciclo so acerta com auditorias iguais");
   }
   // The program with a slow audit.
   net.ResetChain();net.Reserve=1e18;net.Pools.Clear();net.Down.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});
   Action<Action<MainForm>> with=step=>{string dir=NewFolder();PublicApi.ResetLimits();DiagnosticsLog.Init(Path.Combine(dir,"registros"));using(var f=Open(dir)){foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.droppedSeen=DiagnosticsLog.Dropped;f.services.Collection=f.services.MonitorPass=DateTime.UtcNow;f.HealthHeartbeat("teste");Check(f.stability.Current!=null,"validacao em andamento");step(f);f.closing=true;}DiagnosticsLog.Close();Directory.Delete(dir,true);};
   try{
    net.SlowAudit=3000;
    with(f=>{f.services.Collection=DateTime.UtcNow.AddSeconds(-298);Wait(f.Scan());Check((f.services.CycleEnd-f.services.Collection).TotalSeconds>=2.9&&(f.services.Collection-f.cycleStarted).TotalSeconds<2,"a coleta fica com o horario dela: "+(f.services.CycleEnd-f.services.Collection).TotalSeconds);Check(f.stability.Data.Stops.Count==0&&f.stability.Current!=null,"auditoria lenta nao cria interrupcao: "+f.stability.Verdict);
     // The next cycle is fast. Between the two collections there are 302 s; from the end of the slow cycle there would be only 299 s.
     net.SlowAudit=0;f.services.CycleEnd=DateTime.UtcNow.AddSeconds(-299);f.services.Collection=f.services.CycleEnd.AddSeconds(-3);f.services.MonitorPass=DateTime.UtcNow;Wait(f.Scan());Check(f.stability.Data.Stops.Count==1&&f.stability.Data.Stops[0].Reason.StartsWith("scanner sem resposta",StringComparison.Ordinal),"auditoria lenta anterior nao esconde a interrupcao: "+f.stability.Verdict);});
    // The answer arrived and the audits failed: the collection is valid.
    with(f=>{net.Down.Add("goplus");net.Down.Add("honeypot");net.Down.Add("publicnode");f.services.Collection=DateTime.UtcNow.AddSeconds(-200);Wait(f.Scan());Check((DateTime.UtcNow-f.services.Collection).TotalSeconds<60&&f.stability.Data.Stops.Count==0,"auditoria fora do ar nao anula a coleta");net.Down.Clear();});
    // No answer: neither time moves.
    with(f=>{var kept=f.services.Collection;net.Down.Add("*");Wait(f.Scan());Check(f.scanFailed&&f.services.Collection==kept&&f.services.CycleEnd==DateTime.MinValue,"ciclo falho nao muda os horarios");});
   }finally{net.SlowAudit=0;net.Down.Clear();net.Pools.Clear();net.ResetChain();PublicApi.ResetLimits();}
  }

  static void Monitor521(FakeNet net){
   net.ResetChain();net.Reserve=1e18;net.Pools.Clear();net.Down.Clear();string data=NewFolder();DiagnosticsLog.Init(Path.Combine(data,"registros"));
   Action<MainForm,int> age=(f,sec)=>{foreach(var t in f.tokens.Values.Concat(f.trackedQuotes.Values).Distinct())t.Seen=t.Seen.AddSeconds(-sec);foreach(var c in f.services.Positions.Values){c.Since=c.Since.AddSeconds(-sec);c.Valued=c.Valued==DateTime.MinValue?c.Valued:c.Valued.AddSeconds(-sec);}};
   Action<Action<MainForm>> with=step=>{string dir=NewFolder();PublicApi.ResetLimits();using(var f=Open(dir)){
    foreach(var t in new[]{f.timer,f.monitorTimer,f.followTimer,f.pulseTimer,f.healthTimer})t.Stop();f.Hold(W);net.Pools.Clear();net.Pools.Add(new FakePool{CA=CA,Pair=PoolA});f.Pass();
    f.droppedSeen=DiagnosticsLog.Dropped;f.services.Collection=DateTime.UtcNow;f.HealthHeartbeat("teste");Check(f.stability.Current!=null&&f.services.Positions.Count==1&&f.services.Positions.Values.Single().State==CheckState.Valued,"validacao em andamento: "+f.stability.Verdict);step(f);f.closing=true;}net.Down.Clear();net.Reserve=1e18;Directory.Delete(dir,true);};
   Func<MainForm,string,PositionCheck> at=(f,pool)=>f.services.Positions.Values.Single(x=>x.Pair==pool);
   Action<MainForm,string> stopped=(f,why)=>{f.services.Collection=f.services.MonitorPass=DateTime.UtcNow;f.watched=DateTime.MinValue;f.WatchServices();var stop=f.stability.Data.Stops.LastOrDefault();Check(f.stability.Current==null&&stop!=null&&stop.Reason.EndsWith(why,StringComparison.Ordinal),why+": "+(stop==null?"nada":stop.Text));};
   // HTTP 200 without a row, without the original pool, and with another pool of the same contract. The transport is fine in all of them.
   foreach(var pools in new[]{new FakePool[0],new[]{new FakePool{CA=Other,Pair=PoolA}},new[]{new FakePool{CA=CA,Pair=PoolB}}})with(f=>{
    var valued=at(f,PoolA).Valued;age(f,20);valued=valued.AddSeconds(-20);net.Pools.Clear();net.Pools.AddRange(pools);var before=f.services.MonitorAnswer;f.Pass();
    Check(f.monitorFailures==0&&f.services.MonitorAnswer>=before&&f.services.MonitorPass>=before,"servico e transporte funcionaram");Check(at(f,PoolA).State==CheckState.NoQuote&&at(f,PoolA).Valued==valued&&f.services.Positions.Count==1,"resposta sem o par original nao avalia a posicao");Check(f.stability.Current!=null,"ainda no prazo");
    age(f,45);stopped(f,"sem cotação do par original");Check(f.books[W].Positions.Count==1,"nada foi vendido");});
   // Two positions, one valid quote.
   with(f=>{var q=Quote(PoolB,1);q.Address=Other;q.Symbol="OUT";Safe(q);f.tokens[Other]=q;f.TrackQuotes(new[]{q});bool bought=false;f.InBook("Agressivo",()=>bought=f.BuyCore(q,5,"teste",null,"Momentum"));Check(bought,"segunda posicao");net.Pools.Add(new FakePool{CA=Other,Pair=PoolB});f.Pass();Check(f.services.Positions.Values.All(x=>x.State==CheckState.Valued)&&f.services.Positions.Count==2,"as duas avaliadas");
    age(f,20);var old=at(f,PoolB).Valued;net.Pools.RemoveAt(1);f.Pass();Check(at(f,PoolA).State==CheckState.Valued&&at(f,PoolA).Valued>old&&at(f,PoolB).State==CheckState.NoQuote&&at(f,PoolB).Valued==old,"cada posicao com a sua avaliacao");
    age(f,45);f.Pass();Check(f.stability.Current!=null&&(DateTime.UtcNow-at(f,PoolA).Valued).TotalSeconds<20,"a primeira segue em dia");stopped(f,"sem cotação do par original");Check(f.stability.Data.Stops.Last().Detail.StartsWith("OUT",StringComparison.Ordinal),"a interrupcao diz qual posicao");
    var rows=CsvFile.Rows(new StringReader(f.services.Csv(DateTime.UtcNow))).ToArray();Check(rows.Length==3&&rows.All(x=>x.Length==rows[0].Length)&&rows.Any(x=>x[3]==PoolB&&x[5]=="sem cotação do par original")&&rows.Any(x=>x[3]==PoolA&&x[5]=="avaliada"),"CSV das posicoes");});
   // Suspect liquidity, investigation and confirmed loss.
   with(f=>{net.Pools[0].Liquidity=0;f.Pass();Check(at(f,PoolA).State==CheckState.Suspect,"primeira leitura zerada e suspeita");var valued=at(f,PoolA).Valued;
    var x=f.emptyPools.Values.Single();x.First=x.First.AddSeconds(-20);x.Count=3;f.Pass();Check(at(f,PoolA).State==CheckState.Investigating&&at(f,PoolA).Valued==valued,"leituras repetidas abrem investigacao, sem renovar a avaliacao");net.Reserve=5e18;x.Checked=DateTime.MinValue;Wait(f.ConfirmEmpty());f.Pass();Check(at(f,PoolA).State==CheckState.Investigating&&f.books[W].Positions.Count==1,"fontes divergentes seguem em investigacao");
    age(f,61);stopped(f,"liquidez em investigação");});
   with(f=>{net.Pools[0].Liquidity=0;f.Pass();var x=f.emptyPools.Values.Single();x.First=x.First.AddSeconds(-20);x.Count=3;net.Reserve=0;Wait(f.ConfirmEmpty());Check(f.Judge(f.books[W].Positions[0])==CheckState.Lost,"perda confirmada na rede");int stops=f.stability.Data.Stops.Count;f.Pass();Check(f.books[W].Positions.Count==0&&f.services.Positions.Count==0&&f.stability.Current!=null&&f.stability.Data.Stops.Count==stops,"perda confirmada encerra a posicao sem interromper a validacao");
    f.Pass();Check(f.services.MonitorPass>DateTime.UtcNow.AddSeconds(-5)&&f.stability.Current!=null,"sem posicoes o monitor continua validando");});
   with(f=>{var p=f.books[W].Positions[0];p.LastSellTax=null;foreach(var t in f.tokens.Values.Concat(f.trackedQuotes.Values)){t.SellTax=t.AltSellTax=null;}f.exitProof.Clear();f.Pass();Check(at(f,PoolA).State==CheckState.NoTax,"preco sem imposto nao avalia: "+at(f,PoolA).State);});
   // The connection falls and comes back, before and after the limit.
   foreach(int gap in new[]{40,70})with(f=>{var answer=f.services.MonitorAnswer;net.Down.Add("*");f.Pass();Check(f.monitorFailures==1&&f.services.MonitorAnswer==answer&&f.services.MonitorPass>answer&&f.stability.Current!=null,"queda de rede: o servico roda, o transporte falha");
    age(f,gap);net.Down.Clear();PublicApi.ResetLimits();f.Pass();Check(f.monitorFailures==0&&at(f,PoolA).State==CheckState.Valued&&f.services.MonitorAnswer>answer,"conexao de volta");Check((f.stability.Current==null)==(gap>60)&&f.stability.Data.Stops.Count==(gap>60?1:0),"queda de "+gap+" s: "+f.stability.Verdict);f.HealthHeartbeat("teste");Check(f.stability.Current!=null,"depois da volta a validacao segue");});
   with(f=>{f.services.Collection=DateTime.UtcNow.AddSeconds(-310);f.services.MonitorPass=DateTime.UtcNow;Wait(f.Scan());Check(!f.scanFailed&&f.stability.Data.Stops.Count==1&&f.stability.Data.Stops[0].Reason.StartsWith("scanner sem resposta",StringComparison.Ordinal)&&f.services.Collection>DateTime.UtcNow.AddSeconds(-30),"scanner que volta depois do prazo deixa a marca");
    var kept=f.services.Collection;foreach(var p in net.Pools)p.Liquidity=0;Wait(f.Scan());Check(f.services.Collection==kept,"ciclo sem cotacao utilizavel nao conta como resposta");});
   // The real switches, off and on between two beats. The same interruption is on the screen, in the files and in the report.
   foreach(bool scanner in new[]{true,false})with(f=>{var box=scanner?f.autoScan:f.exitSwitch;string why=scanner?ServiceState.ScannerOff:ServiceState.ExitsOff;box.Checked=false;Check(f.stability.Current==null&&f.stability.Data.Stops.Single().Reason==why,"desligar registra na hora");box.Checked=true;f.HealthHeartbeat("teste");Check(f.stability.Current!=null&&f.stability.Current.Length==TimeSpan.Zero&&f.stability.Data.Stops.Count==1,"religar comeca outro trecho");
     f.Go("Diagnósticos",4);f.RenderStability();var stop=f.stability.Data.Stops[0];string text=why+" ("+stop.Detail+")";var file=CsvFile.Rows(new StringReader(f.stability.StopsCsv())).ToArray();var runs=CsvFile.Rows(new StringReader(f.stability.RunsCsv(new Trade[0]))).ToArray();var hours=CsvFile.Rows(new StringReader(f.stability.Csv(new Trade[0]))).ToArray();
     Check(f.stabilityNote.Text.Contains(text)&&f.stability.Report(new Trade[0]).Contains(text)&&file.Length==2&&file[1][2]+" ("+file[1][3]+")"==text&&runs[1][18]==text&&hours.Any(x=>x[37]==why+": 1"),"tela, CSV e relatorio iguais: "+f.stabilityNote.Text);
     Check(f.stabilityNote.Text.Contains("Posições avaliadas: 1 de 1")&&f.stability.Report(new Trade[0]).Contains("Posições avaliadas: 1 de 1"),"situacao das posicoes na tela e no relatorio");
     var saved=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<StabilityData>(File.ReadAllText(f.StabilityPath()));Check(saved.Stops.Single().Reason==why&&saved.Stops[0].Detail==stop.Detail,"interrupcao salva na hora");});
   // Lost records and blocked storage stop between beats too.
   with(f=>{f.droppedSeen--;f.watched=DateTime.MinValue;f.WatchServices();Check(f.stability.Current==null&&f.stability.Data.Stops.Single().Reason==ServiceState.Omitted,"registro omitido interrompe na hora");});
   with(f=>{f.storageFault=true;f.watched=DateTime.MinValue;f.WatchServices();Check(f.stability.Current==null&&f.stability.Waiting.Contains("armazenamento bloqueado"),"armazenamento bloqueado interrompe");f.storageFault=false;});
   net.Pools.Clear();net.ResetChain();DiagnosticsLog.Close();Directory.Delete(data,true);
  }
 }
}
