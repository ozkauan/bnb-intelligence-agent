using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // Second independent review of round P0. One group for each point, with the case that the review described and the ones around it. Everything here is invented.
 public partial class MainForm {
  static void ReviewTests(Dictionary<string,Action> to){
   to["aprendizado recuperacao"]=LearnBackTest;to["aprendizado limite"]=LearnLimitTest;to["aprendizado limite coleta"]=LearnLimitKeeperTest;to["aprendizado limite janela"]=LearnLimitWindowTest;to["aprendizado corte adulterado"]=LearnSealTest;
   to["p0 rug vendas ponta"]=RugSalesTip;to["p0 rug lp ponta"]=RugLpTip;to["p0 rug saida bloco"]=RugExitBlock;
  }
  // The same readings go through a file in the middle when again is a minute: the program was closed there, and nothing else changes.
  static LearnTrack Path2(Func<double,double[]> shape,double again,Func<double,bool> empty=null){
   string dir=Path.Combine(NewFolder(),"d");var k=Keeper(dir);LTick(k,L0);LTake(k,LToken(L0),L0,LearnSample.Refused,Refusal(),LCosts,LRun);
   for(int s=30;s<=124*60;s+=30){double m=s/60.0;var now=L0.AddSeconds(s);if(m==again){k.Close(now.AddSeconds(-20),LRun);k=Keeper(dir);LReady(k,now.AddSeconds(-10));}var x=shape(m);if(x[0]>=0)k.See(LToken(now,x[0],x[1]),empty==null?x[1]==0:empty(m),now);LTick(k,now);}
   LTick(k,L0.AddMinutes(126));k.Store.Flush();var e=k.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Outcome}}).Single();return Reborn(e);
  }
  // What the stored record says, as horizons again.
  static LearnTrack Reborn(HistoryEvent e){
   var t=new LearnTrack{Id=e.Text("amostra")};foreach(var x in D(e["horizontes"])){var d=D(x.Value);Func<string,double?> n=k=>d.ContainsKey(k)?(double?)Convert.ToDouble(d[k]):null;Func<string,string> s=k=>d.ContainsKey(k)?(string)d[k]:null;
    t.Horizons[x.Key]=new LearnHorizon{State=s("estado"),Why=s("motivo"),Exit=s("saida"),Collapse=s("colapso"),Gross=n("bruto"),Net=n("liquido"),Ceiling=n("liquido_teto"),Max=n("max"),Min=n("min"),MinMin=n("min_min"),CollapseMin=n("colapso_min"),CollapseKnown=n("colapso_confirmado_min"),Suspect=n("suspeita_bruto"),SuspectMin=n("suspeita_min"),ConfirmMin=n("confirmado_min"),AtMin=n("lido_min")};}
   return t;
  }

  // ---- 1. An extreme price after the liquidity came back
  static void LearnBackTest(){
   var js=new JavaScriptSerializer();
   // The case of the review: two readings of 20 dollars of liquidity, everything back, and one isolated price at the time of the horizon.
   Func<double,double[]> back=m=>new[]{m==15?.0001:1,m==3||m==3.5?20.0:50000};
   foreach(double again in new[]{0,10,15.5}){
    var a=again==0?Walk(back):Path2(back,again);var x=a.Horizons["15"];string where=(again==0?"sem parar":"reiniciado em "+again+" min")+": "+js.Serialize(x);
    Check(x.Gross==0&&!x.ConfirmMin.HasValue&&Math.Abs(x.Suspect.Value+99.99)<.01&&x.SuspectMin==15&&x.AtMin==15.5,"o preco isolado depois da recuperacao nao e resultado, "+where);
    Check((x.Net>-20||again>0&&!x.Net.HasValue)&&x.Ceiling>-20&&x.Min==0&&x.Max==0,"nem liquido, teto, minima ou maxima, "+where);
    Check(a.Horizons.Values.All(h=>!(h.Min<-1)&&!(h.Gross<-1)),"e nenhum horizonte seguinte herda a queda, "+where);
    Check(x.Collapse==LearnTrack.Inferred&&x.CollapseMin==3&&x.CollapseKnown==3.5&&a.Horizons["120"].CollapseMin==3,"o colapso antigo continua registrado como fato, "+where);
    Check(!x.Exit.StartsWith("improvável")&&a.Horizons["120"].Exit==x.Exit,"e a saida volta a ser a do pool que existe agora, "+where);
   }
   // Nobody quotes the pool again after the isolated price.
   var mute=Walk(m=>new[]{m==15?.0001:m>15?-1:1,m==3||m==3.5?20.0:50000}).Horizons["15"];Check(mute.State==LearnHorizon.Unknown&&!mute.Gross.HasValue&&!mute.Net.HasValue&&!(mute.Min<-1)&&mute.Suspect<-99&&mute.Why.Contains("sem confirmação"),"sem segunda leitura fica desconhecido, e nao perda: "+js.Serialize(mute));
   var gone=Walk(m=>new[]{m>15?-1:1,m==3||m==3.5?20.0:50000}).Horizons["60"];Check(gone.State==LearnHorizon.Unknown&&gone.Why!="pool sem liquidez"&&gone.Exit=="desconhecida"&&gone.Collapse==LearnTrack.Inferred,"pool recuperado que some das cotacoes nao e pool sem liquidez: "+js.Serialize(gone));
   // The fall is real: a second price agrees. The recovery of before does not hide it, and the exit does not say that the pool is empty.
   var real=Walk(m=>new[]{m>=15?.0001:1,m==3||m==3.5?20.0:50000});var r=real.Horizons["15"];Check(r.Gross<-99&&r.ConfirmMin==15.5&&r.Min<-99&&r.MinMin==15&&r.Exit=="estimada possível"&&r.Collapse==LearnTrack.Inferred&&real.Horizons["5"].Min==0,"queda real com o pool cheio, confirmada pelo segundo preco: "+js.Serialize(r));
   // The pool really disappears, for the first time or for the second.
   foreach(bool before in new[]{false,true})foreach(double again in new[]{0,15.5}){
    Func<double,double[]> dies=m=>m>=15?new[]{m==15?.0001:1,m==15?20.0:0}:new[]{1,before&&(m==3||m==3.5)?20.0:50000};var a=again==0?Walk(dies):Path2(dies,again);var x=a.Horizons["15"];
    Check(x.Gross<-99&&x.ConfirmMin==15.5&&x.Min<-99&&x.Exit.StartsWith("improvável: pool")&&x.Collapse==LearnTrack.Inferred&&x.CollapseMin==(before?3:15)&&a.Horizons["30"].Exit.StartsWith("improvável: pool")&&a.Horizons["30"].Min<-99,"pool vazio na mesma hora e depois confirma a perda, com colapso anterior "+before+", reinicio "+again+": "+js.Serialize(x));
   }
   // The price falls, and the source shows the empty pool only in the next readings. Up to 5 minutes later it is about the same fall; much later it is another fact.
   Func<double,LearnHorizon> after=wait=>Walk(m=>m==15?new[]{.0001,50000.0}:m>15&&m<15+wait?new[]{-1,0.0}:new[]{1,m<15?50000.0:0}).Horizons["15"];
   var soon=after(1);Check(soon.Gross<-99&&soon.ConfirmMin==16.5&&soon.State==LearnHorizon.Observed&&soon.Exit=="estimada possível","o pool que esvazia logo depois confirma a queda: "+js.Serialize(soon));
   var late=after(20);Check(late.State==LearnHorizon.Unknown&&!late.Gross.HasValue&&late.Suspect<-99,"o pool que esvazia 20 min depois nao confirma um preco antigo: "+js.Serialize(late));
   // One low reading, or the liquidity that nobody told, is not a pool without liquidity.
   var one=Walk(m=>new[]{m==15?.0001:1,m==3||m==3.5||m==15?20.0:50000}).Horizons["15"];Check(one.Gross==0&&one.Suspect<-99&&one.Exit=="estimada possível","uma leitura baixa sozinha nao completa a de 12 minutos antes: "+js.Serialize(one));
   var blind=LearnTrack.Start("id",LToken(L0),L0,LCosts);for(int s=30;s<=930;s+=30){var now=L0.AddSeconds(s);blind.See(LToken(now,s==900?.0001:1,s==180||s==210?20:s==900?(double?)null:50000),false,now);}Check(blind.Horizons["15"].Gross==0&&blind.Horizons["15"].Suspect<-99,"liquidez desconhecida nao confirma nada");
   // The report counts as a total loss only the pool that has no liquidity at that horizon.
   Func<Func<double,double[]>,string> report=shape=>{var all=new List<HistoryEvent>();for(int i=0;i<100;i++)all.AddRange(LearnPair(i,L0.AddHours(i),LCa(1000+i)));Func<Func<double,double[]>,object> way=f=>Reread(new HistoryEvent{Type=LearnSchema.Outcome,At=History.Text(L0),Run=LRun,Id="r",Data=Walk(f).Data()})["horizontes"];object some=way(shape),calm=way(m=>new[]{1,50000.0});foreach(var e in all.Where(e=>e.Type==LearnSchema.Outcome))e.Data["horizontes"]=e.Seq<=20?some:calm;return LearnReport.Text(LearnSet.Of(all));};
   Func<double,double[]> unknown=m=>new[]{m>14?-1:1,m==3||m==3.5?20.0:50000},empty=m=>m<14?new[]{1,50000.0}:new[]{1,0.0};Check(!report(unknown).Contains("perda total"),"pool recuperado sem cotacao depois nao entra como perda de 100%");Check(report(empty).Contains("contado como perda total"),"pool vazio continua entrando");
  }

  // ---- 2. Nothing that became known after the 125 minutes
  static LearnTrack Until(double minutes,Func<double,double> price){var t=LearnTrack.Start("id",LToken(L0),L0,LCosts);for(int s=30;s<=minutes*60;s+=30){var now=L0.AddSeconds(s);double p=price(s/60.0);if(p>=0)t.See(LToken(now,p),false,now);t.Tick(now);}return t;}
  static void LearnLimitTest(){
   var js=new JavaScriptSerializer();var end=L0.AddMinutes(LearnTrack.EndMinutes);
   // A fall seen at 120 minutes waits for a second price. It comes just before the end, exactly at the end, and just after it.
   foreach(int ms in new[]{-1,0,1,30000}){
    var t=Until(120,m=>m==120?.0001:1);Check(t.Waiting.Count==1,"a queda espera");var at=end.AddMilliseconds(ms);bool took=t.See(LToken(at,.0001),false,at);t.Tick(at.AddSeconds(1));if(ms>=0&&!t.Complete)t.Tick(at.AddMinutes(1));if(!t.Complete)t.Tick(end.AddSeconds(1));var x=t.Horizons["120"];string where=ms+" ms do limite: "+js.Serialize(x);
    Check(took==(ms<=0)&&x.ConfirmMin.HasValue==(ms<=0)&&(x.Gross<-99)==(ms<=0),"confirmacao, "+where);if(ms>0)Check(x.State==LearnHorizon.Unknown&&!x.Gross.HasValue&&!(x.Min<-1)&&x.Why.Contains("sem confirmação")&&t.Last<=end&&t.Readings==240,"depois do limite nada entra, "+where);
   }
   // The empty pool is evidence too.
   foreach(int ms in new[]{0,1}){var t=Until(120,m=>m==120?.0001:1);foreach(double b in new[]{-20.0,0}){var at=end.AddMilliseconds(ms).AddSeconds(b);t.See(LToken(at,1,0),true,at);}t.Tick(end.AddMinutes(1));Check((t.Horizons["120"].Gross<-99)==(ms==0)&&t.CollapsedAt.HasValue==(ms==0),"pool vazio, "+ms+" ms do limite: "+js.Serialize(t.Horizons["120"]));}
   // Each horizon has its own end. A quote that comes before the program closed the window does not enter there, not even in the highest, the lowest or the collapse.
   foreach(int h in ShadowStudy.Horizons)foreach(int ms in new[]{-1,0,1}){
    var t=LearnTrack.Start("id",LToken(L0),L0,LCosts);for(int s=30;s<h*60;s+=30){var now=L0.AddSeconds(s);t.See(LToken(now),false,now);t.Tick(now);}
    var at=L0.AddMinutes(h+LearnTrack.Window(h)).AddMilliseconds(ms);t.See(LToken(at,1.5),false,at);t.Tick(at);t.Tick(at.AddMinutes(10));var x=t.Horizons[h.ToString()];Check(ms<=0?Math.Abs(x.Gross.Value-50)<.01&&x.Max>49:!x.Gross.HasValue&&x.Max==0&&x.State==LearnHorizon.Unknown,"janela de "+h+" min, "+ms+" ms do fim: "+js.Serialize(x));
   }
   // The program stopped for a while, with the counter running too: the windows that ended do not learn from the first quote that arrives.
   var stop=Until(10,m=>1);var wake=L0.AddMinutes(40);stop.See(LToken(wake,.2,900),false,wake);stop.See(LToken(wake.AddSeconds(30),.2,900),false,wake.AddSeconds(30));stop.Tick(wake.AddSeconds(31));
   foreach(string k in new[]{"15","30"})Check(stop.Horizons[k].State==LearnHorizon.Unknown&&stop.Horizons[k].Min==0&&stop.Horizons[k].Collapse!=LearnTrack.Inferred&&!stop.Horizons[k].CollapseMin.HasValue,"pausa de 30 minutos, horizonte de "+k+": "+js.Serialize(stop.Horizons[k]));
   // The three parts of a study: a sample whose result may use something at or after the cut stays out. So a late confirmation never takes the training to the validation.
   var all=new List<HistoryEvent>();for(int i=0;i<30;i++)all.AddRange(LearnPair(i,L0.AddHours(i*3),LCa(1000+i)));DateTime c1=L0.AddHours(60),c2=L0.AddHours(75);
   foreach(var cut in new[]{c1,c2})foreach(int ms in new[]{-1,0,1}){
    var at=cut.AddMinutes(-LearnTrack.EndMinutes).AddMilliseconds(ms);var with=all.Concat(LearnPair(500,at,LCa(9000))).OrderBy(e=>e.At,StringComparer.Ordinal).ToArray();var row=LearnSet.Of(with,c1,c2).Rows.Single(r=>r.Id=="a500");
    Check(ms<0?row.Part==(cut==c1?LearnSet.Train:LearnSet.Validation):row.Part==LearnSet.Out&&row.PartWhy=="o resultado atravessa o corte","amostra que termina "+ms+" ms do corte: "+row.Part+", "+row.PartWhy);}
   // A record that carries something later than its limit is refused by the reading of the files, whoever wrote it.
   Func<string,string,object,string> flaw=(h,key,v)=>{var pair=LearnPair(1,L0,LCa(1)).ToArray();var d=pair[1].Data;(h==null?d:D(D(d["horizontes"])[h]))[key]=v;return LearnSet.Of(pair).Rows[0].Flaw;};
   Check(flaw("120","confirmado_min",125.0)==null&&flaw("120","lido_min",125.0)==null&&flaw(null,"colapso_cadeia_min",125.0)==null&&flaw("5","max_min",7.0)==null,"no limite vale");
   foreach(var x in new[]{new[]{"120","confirmado_min"},new[]{"30","colapso_confirmado_min"},new[]{"120","lido_min"},new[]{"60","min_min"},new[]{null,"alerta_min"},new[]{null,"colapso_cadeia_min"}})Check((flaw(x[0],x[1],125.02)??"").Contains("depois do limite"),"informacao tardia em "+x[1]);
   Check((flaw("5","max_min",7.02)??"").Contains("depois do limite"),"maxima de depois da janela");
  }
  // The same limit in the collection: every door by which something arrives.
  static void LearnLimitKeeperTest(){
   var end=L0.AddMinutes(LearnTrack.EndMinutes);Func<LearnKeeper,HistoryEvent> done=k=>{k.Store.Flush();return k.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Outcome}}).Single();};var js=new JavaScriptSerializer();
   Func<string,LearnKeeper> begin=dir=>{var k=Keeper(dir);LTick(k,L0);LTake(k,LToken(L0),L0,LearnSample.Refused,Refusal(),LCosts,LRun);for(int s=30;s<=7200;s+=30){var now=L0.AddSeconds(s);k.See(LToken(now,s==7200?.0001:1),false,now);LTick(k,now);}return k;};
   string pool=ObservationResearch.Key(LToken(L0));var risky=LToken(L0);risky.Honey=1;Check(Rejections.Alerted(risky),"alerta");
   foreach(bool again in new[]{false,true})foreach(int ms in new[]{-1,0,1}){
    // Everything arrives before the pass that closes the sample, as it happens in the window.
    string dir=Path.Combine(NewFolder(),"d");var k=begin(dir);var at=end.AddMilliseconds(ms);if(again){k.Close(L0.AddMinutes(121),LRun);k=Keeper(dir);LReady(k,L0.AddMinutes(122));}bool may=ms<=0;LNow=at;
    k.Refused(pool,at);k.Answered(new[]{CA},p=>false,at);k.Alerts(ca=>risky,at,t=>new StudyReading{Key=ProvenCollapse,State=ReadingState.Proven,Text="x",Source="BNB Chain",Block=9,KnownAt=at});k.See(LToken(at,.0001),false,at);LTick(k,end.AddSeconds(1));
    var e=done(k);var x=D(D(e["horizontes"])["120"]);string where=ms+" ms do limite, reinicio "+again+": "+js.Serialize(e.Data);Check(x.ContainsKey("confirmado_min")==may&&x.ContainsKey("bruto")==may,"cotacao, "+where);
    Check(Convert.ToInt32(e["cotacoes_recusadas"])==(may?1:0)&&Convert.ToInt32(e["respostas_sem_o_par"])==(may?1:0),"recusas e ausencias, "+where);Check((e["alerta_min"]!=null)==may&&(e["colapso_cadeia"]!=null)==may,"alerta do contrato e prova da cadeia, "+where);
   }
   // The proof was known in time, and the program only looked a second after the end: it is a fact of inside the limit.
   var late=begin(Path.Combine(NewFolder(),"d"));LNow=end.AddMilliseconds(500);late.Alerts(ca=>null,LNow,t=>new StudyReading{Key=ProvenCollapse,State=ReadingState.Proven,Text="x",Source="BNB Chain",Block=9,KnownAt=end});LTick(late,end.AddSeconds(1));Check(Convert.ToDouble(done(late)["colapso_cadeia_min"])==125,"prova do ultimo instante, lida depois");
   // The program was closed during the end.
   string shut=Path.Combine(NewFolder(),"d");var s1=begin(shut);s1.Close(L0.AddMinutes(121),LRun);var s2=Keeper(shut);LReady(s2,end.AddMinutes(3));var after=end.AddMinutes(3).AddSeconds(5);s2.See(LToken(after,.0001),false,after);LTick(s2,after);var closed=D(D(done(s2)["horizontes"])["120"]);Check(!closed.ContainsKey("bruto")&&!closed.ContainsKey("confirmado_min")&&(string)closed["estado"]==LearnHorizon.Unknown,"fechado no fim: desconhecido, "+js.Serialize(closed));
   // The clock jumped, or the computer slept. The quotes that arrive with the new time are not placed after the old sample, before or after the pass that finds the jump.
   var j=Keeper(Path.Combine(NewFolder(),"d"));LTick(j,L0);LTake(j,LToken(L0),L0,LearnSample.Refused,Refusal(),LCosts,LRun);Check(!j.Jumped(L0),"sem salto");var counter=TimeSpan.Zero;j.Elapsed=()=>counter;counter=TimeSpan.FromSeconds(1);Check(j.Jumped(L0.AddMinutes(5))&&j.Jumped(L0.AddMinutes(-5))&&!j.Jumped(L0.AddSeconds(20)),"salto para a frente, para tras e atraso normal");
   Check(j.Active==1&&j.Jumped(L0.AddMinutes(5)),"perguntar nao encerra nada");j.Tick(L0.AddMinutes(5),LRun);Check(!j.Jumped(L0.AddMinutes(5))&&j.Active==0&&((string)D(D(done(j)["horizontes"])["5"])["motivo"]).Contains("relógio"),"a passagem seguinte encerra, com o motivo");
  }

  // In the real window the quotes of a second are heard first and applied together. The clock changes in the middle of the following.
  static void LearnLimitWindowTest(){
   Moments.Reset();ReadingBoard.Reset();Studies.Use(null);try{
    foreach(int door in new[]{0,1,2})using(var f=Open(NewFolder())){
     Check(f.learning.Store.Flush(),"registro aberto");f.HealthHeartbeat("Inicio");f.book=f.books[W];var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");System.Threading.Thread.Sleep(40);f.CaptureDecision(t,W,"motivo de teste");f.ChainStudiesTick(DateTime.UtcNow);Check(f.learning.Active==1,"em acompanhamento");
     var stopped=f.learning.Elapsed();f.learning.Tick(DateTime.UtcNow,f.journal.Now);f.learning.Elapsed=()=>stopped;var later=DateTime.UtcNow.AddMinutes(6); // the clock jumped, or the computer slept: the counter did not walk
     var q=LToken(later,.2,door==1?0:900);q.Photo=Photo.New;if(door==1)q.Price=null;if(door==0)f.learnQuotes.Add(q);else if(door==1){q.Photo=Photo.Unjudged;f.DataFollowed(new Dictionary<string,Token>(),new HashSet<string>(StringComparer.OrdinalIgnoreCase){CA},later,null,ByPool(new[]{q}));}else{q.Photo=Photo.Older;f.learnQuotes.Add(q);}
     f.ChainStudiesTick(later);f.learning.Store.Flush();var e=f.learning.Store.Read(new HistoryFilter{Types=new[]{LearnSchema.Outcome}}).Single();var x=D(D(e["horizontes"])["5"]);string where="porta "+door+": "+new JavaScriptSerializer().Serialize(x);
     Check(Convert.ToInt32(x["leituras"])==0&&!x.ContainsKey("min")&&!x.ContainsKey("bruto")&&((string)x["motivo"]).Contains("relógio"),"o que chega com a hora nova nao entra na amostra antiga, "+where);Check(Convert.ToInt32(e["cotacoes_recusadas"])==0&&Convert.ToInt32(e["respostas_sem_o_par"])==0,"nem como recusa ou ausencia, "+where);f.CloseChainStudies();
    }
   }finally{Moments.Reset();ReadingBoard.Reset();Studies.Use(null);}
  }

  // ---- 4. Frozen cuts that were changed
  static void LearnSealTest(){
   string root=NewFolder(),to=Path.Combine(root,"x"),cuts=Path.Combine(to,LearnSet.FrozenFile),manifest=Path.Combine(to,"manifesto.json");var s=new HistoryStore(Path.Combine(root,"d"),2);Action<int,int> add=(from,until)=>{for(int i=from;i<until;i++)foreach(var e in LearnPair(i,L0.AddHours(i),LCa(1000+i)))s.Add(e);s.Flush();};
   LearnSet set=null;add(0,40);LearnSet.Export(s,to,out set,true);DateTime one=set.Cut1.Value,two=set.Cut2.Value;add(40,60);string good=File.ReadAllText(cuts),book=File.ReadAllText(manifest);var js=new JavaScriptSerializer();
   Func<string> photo=()=>string.Join("\n",Directory.GetFiles(to).OrderBy(f=>f,StringComparer.Ordinal).Select(f=>Path.GetFileName(f)+" "+History.Hash(Convert.ToBase64String(File.ReadAllBytes(f)))+" "+File.GetLastWriteTimeUtc(f).Ticks));
   Func<Action<Dictionary<string,object>>,string> edit=change=>{var d=js.Deserialize<Dictionary<string,object>>(good);change(d);return js.Serialize(d);};
   // The seal made again too, as somebody who knows the program would do.
   Func<Action<Dictionary<string,object>>,string> forge=change=>{var f=js.Deserialize<LearnSet.Frozen>(edit(change));var seal=typeof(LearnSet.Frozen).GetMethod("Seal");if(seal==null)return edit(change);var d=js.Deserialize<Dictionary<string,object>>(edit(change));d["Selo"]=(string)seal.Invoke(f,null);return js.Serialize(d);};
   Action<string,string,string,string> refuses=(what,file,saved,reason)=>{
    if(file==null)File.Delete(cuts);else File.WriteAllText(cuts,file);if(saved==null)File.Delete(manifest);else File.WriteAllText(manifest,saved);string before=photo(),said="aceito";LearnSet x;try{LearnSet.Export(s,to,out x);}catch(IOException e){said=e.Message;}
    Check(said.Contains(reason)&&said.Contains("Nada foi escrito"),what+": "+said);Check(photo()==before,what+": nenhum arquivo da pasta mudou");File.WriteAllText(cuts,good);File.WriteAllText(manifest,book);};
   Action<string,string,string> bad=(what,file,reason)=>refuses(what,file,book,reason);string c1=History.Text(one),c2=History.Text(two);
   foreach(var wrong in new[]{"2026-13-45T00:00:00.0000000Z","amanhã","2026-01-06","2026-01-06T13:00:00Z"}){bad("primeiro corte invalido "+wrong,forge(d=>d["Corte1"]=wrong),"data inválida");bad("segundo corte invalido "+wrong,forge(d=>d["Corte2"]=wrong),"data inválida");}
   bad("congelamento sem data",forge(d=>d["CongeladoUtc"]=""),"data inválida");bad("sem corte",forge(d=>d.Remove("Corte1")),"não podem ser lidos");bad("ordem trocada",forge(d=>{d["Corte1"]=c2;d["Corte2"]=c1;}),"não vem antes");bad("iguais",forge(d=>d["Corte2"]=c1),"não vem antes");
   // Valid dates, in order, with the same ids and the same sequence.
   string moved=History.Text(one.AddHours(1)),between=History.Text(one.AddMinutes(17));
   bad("data valida trocada, manifesto intacto",edit(d=>d["Corte1"]=moved),"manifesto guardou");bad("com o selo refeito",forge(d=>d["Corte1"]=moved),"manifesto guardou");
   refuses("data valida trocada, sem manifesto",edit(d=>d["Corte1"]=moved),null,"mudou depois do congelamento");refuses("manifesto ilegivel",edit(d=>d["Corte2"]=History.Text(two.AddHours(1))),"{","mudou depois do congelamento");refuses("sem selo",edit(d=>d.Remove("Selo")),null,"mudou depois do congelamento");
   refuses("fora do periodo, antes",forge(d=>d["Corte1"]=History.Text(L0.AddDays(-9))),null,"fora do período");refuses("fora do periodo, depois",forge(d=>d["Corte2"]=History.Text(L0.AddHours(50))),null,"fora do período");refuses("hora sem amostra",forge(d=>d["Corte1"]=between),null,"não há amostra");
   Func<string,string,string> swap=(a,b)=>book.Replace(a,b);refuses("so o manifesto mudou",good,swap("\"Corte1\":\""+c1,"\"Corte1\":\""+moved),"manifesto guardou");
   refuses("cortes apagados",null,book,"sumiu");refuses("cortes apagados e manifesto cortado",null,book.Substring(0,book.Length-5),"sumiu");
   // What is right goes on, with the manifest or without it, and gives the same division.
   Func<string,string> parts=file=>{File.WriteAllText(cuts,good);if(file==null)File.Delete(manifest);else File.WriteAllText(manifest,file);LearnSet x;string said=LearnSet.Export(s,to,out x);Check(said.Contains("mantidos")&&x.Cut1==one&&x.Cut2==two&&x.CutsFrozen&&File.ReadAllText(cuts)==good,"cortes certos continuam valendo: "+said);return File.ReadAllText(Path.Combine(to,"divisao.csv"));};
   string normal=parts(book);Check(parts(null)==normal&&parts("{")==normal,"o manifesto perdido e refeito, com os mesmos cortes");string rows=File.ReadAllText(Path.Combine(to,"amostras.csv"));add(60,70);LearnSet y;Check(LearnSet.Export(s,to,out y).Contains("continua valendo")&&File.ReadAllText(Path.Combine(to,"amostras.csv")).StartsWith(rows)&&y.Rows.Count==70,"a exportacao seguinte acrescenta");
   string clean=Path.Combine(root,"y");LearnSet z;LearnSet.Export(s,clean,out z);File.Copy(cuts,Path.Combine(clean,LearnSet.FrozenFile));Check(LearnSet.Export(s,clean,out z).Contains("mantidos")&&File.ReadAllText(Path.Combine(clean,"divisao.csv"))==File.ReadAllText(Path.Combine(to,"divisao.csv")),"os cortes de um estudo podem ir para outra pasta dos mesmos registros");
  }

  // ---- 3. A sale in the last blocks, which the node of the events does not have yet
  static void RugSalesTip(){
   var old=Swaps.Read;Swaps.Read=SwapReader.Read;try{
    foreach(int behind in new[]{0,1,20,40,41})foreach(bool sale in new[]{true,false}){
     var p=new RugPool();for(int i=0;i<12;i++)p.Swap(510+i*10,true,20,RugPool.Who(i));if(sale)p.Swap(1000,false,5,RugPool.Who(3));string where=behind+" blocos de atraso, "+(sale?"com":"sem")+" venda no ultimo";
     OnChain(p,()=>{
      var l=new SalesLedger();var whole=SpareChain.Now;SpareChain.Now=new RugShort{Inner=whole,Last=1000-behind};var head=SalesReader.Update(p.Key,l,1,StudyPriority.Normal);int asked=p.Chain.Requests;var r=RugSound(SalesReader.Readings(l,head));var n=RugRow(r,"vendas_reais_n");var v=RugRisk.Judge(r,DateTime.UtcNow);bool hint=v.Suspicions.Any(s=>s.Contains("nenhuma venda"));
      Check(head.Ok==(behind<=SalesReader.NearHead),"ate 40 blocos a leitura espera a proxima rodada, sem repetir: "+where);
      if(behind==0){Check(n.Value==(sale?1:0)&&n.State==ReadingState.Proven&&n.Coverage==1&&hint==!sale,"tudo lido: "+where);return;}
      Check(!n.Has&&n.State==ReadingState.Unknown&&n.Why.Contains(behind==1?"falta 1 bloco":"faltam "+behind+" blocos")&&!hint,"venda nao verificada nao e ausencia comprovada: "+where+", "+n.State+" "+n.Value+" "+n.Why);
      Check(RugRow(r,"vendas_situacao").Text==SalesReader.NonePart&&RugRow(r,"vendas_cobertura_pct").Value<100&&new[]{"vendas_reais_usd","vendas_por_hora","vendedores_distintos_n","ultima_venda_min"}.All(k=>!RugRow(r,k).Value.HasValue)&&v.Missing.Any(m=>m.Contains("vendas reais"))&&v.Class!=RugRisk.Quiet,"nem nos outros indicadores: "+where);
      var buys=RugRow(r,"compras_reais_n");Check(buys.Value==12&&buys.State==ReadingState.Estimated&&buys.Limits.Contains("no mínimo"),"o que foi lido e um minimo: "+where);
      // The next round reads only what was missing.
      SpareChain.Now=whole;head=SalesReader.Update(p.Key,l,1,StudyPriority.Normal);r=RugSound(SalesReader.Readings(l,head));n=RugRow(r,"vendas_reais_n");Check(n.Value==(sale?1:0)&&n.State==ReadingState.Proven&&n.Coverage==1&&RugRow(r,"compras_reais_n").Value==12&&p.Chain.Requests-asked<=asked,"a rodada seguinte completa: "+where);
     });
    }
    // Sales that were read are facts, also when the end is missing: a minimum, never less.
    var some=new RugPool();some.Swap(700,false,5,RugPool.Who(3));some.Swap(1000,false,5,RugPool.Who(4));OnChain(some,()=>{SpareChain.Now=new RugShort{Inner=SpareChain.Now,Last=990};var l=new SalesLedger();var r=RugSound(SalesReader.Readings(l,SalesReader.Update(some.Key,l,1,StudyPriority.Normal)));var n=RugRow(r,"vendas_reais_n");Check(n.Value==1&&n.State==ReadingState.Estimated&&n.Limits.Contains("no mínimo")&&RugRow(r,"vendas_situacao").Text==SalesReader.Sold,"venda lida continua valendo");});
   }finally{Swaps.Read=old;}
  }
  // The same tolerance existed for the withdrawals of liquidity.
  static void RugLpTip(){
   foreach(int behind in new[]{0,1,20,40,41}){
    var p=new RugPool{V3=false};string who=RugPool.Who(1);p.Launch(500,who,1000);OnChain(p,()=>{
     var whole=SpareChain.Now;SpareChain.Now=new RugShort{Inner=whole,Last=1000-behind};var l=new LpLedger();var x=RugAudit(p,l);var r=RugSound(LpReader.Readings(x));var gone=RugRow(r,"lp_removida_pct");
     Check(x.Ok&&x.Whole==(behind==0)&&gone.Has==(behind==0)&&RugNear(x.Pct(x.Wallets),100),"nenhuma retirada so e comprovado com todos os blocos, e os donos continuam lidos, "+behind+" blocos: "+gone.State+" "+gone.Value);if(behind>0)Check(RugRow(r,"lp_remocoes_n").Limits.Contains("só o período lido")&&RugRow(r,"lp_remocoes_n").Coverage<1,"o periodo e declarado");
    });}
  }

  // ---- 5. Which operator and which block gave the estimate of the exit
  static void RugExitBlock(){
   var js=new JavaScriptSerializer();Func<double,double,string,long,PoolState> at=(paid,tokens,node,block)=>{var s=RugAt(paid,tokens,node,block);s.Stamp=new ChainStamp{BlockAt=RugDay.AddSeconds(block),Age=1};return s;};
   PoolState bad=at(0,0,"a",9),fair=at(20000,4e5,"a",9);
   foreach(bool first in new[]{true,false})foreach(bool again in new[]{false,true}){
    var c=RugCase();var one=first?at(4,80,"operador um",100):at(20000,4e5,"operador um",100);var two=first?at(20000,4e5,"operador dois",107):at(4,80,"operador dois",107);CollapseCheck.Apply(c,one,1,100,RugDay);if(again)c=js.Deserialize<CollapseCase>(js.Serialize(c));CollapseCheck.Apply(c,two,2,100,RugDay.AddSeconds(2));if(again)c=js.Deserialize<CollapseCase>(js.Serialize(c));
    var r=CollapseCheck.Readings(c).Single(i=>i.Key=="saida_possivel");Check(StudyReading.Flaw(r)==null,StudyReading.Flaw(r));string where=(first?"a primeira":"a segunda")+" pior, por arquivo "+again+": "+r.Text+" "+r.Source+" "+r.Block+" "+r.BlockAt;
    Check(c.Real&&c.Exit=="só em parte"&&c.ExitValue<3&&c.ExitBefore==5,"fica a pior, "+where);Check(r.Block==(first?100:107),"com o bloco dela, "+where);Check(r.BlockAt.HasValue&&r.BlockAt.Value.ToUniversalTime()==RugDay.AddSeconds(first?100:107),"com a hora dela, "+where);Check(r.Source==(first?"operador um":"operador dois")&&r.Operators==1,"e com o operador dela, "+where);
    var all=CollapseCheck.Readings(c);Check(all.Single(i=>i.Key=="colapso_primeira_evidencia_utc").Block==100&&all.Single(i=>i.Key=="colapso_confirmado_utc"||i.Key=="liquidez_colapso"&&c.Verdict!=CollapseCase.Confirmed).Block==107,"as outras leituras ficam nos blocos delas");
   }
   // Equal estimates keep the first one. A reading that gives no estimate does not take the place of the other.
   var same=RugCase();CollapseCheck.Apply(same,at(4,80,"um",100),1,100);CollapseCheck.Apply(same,at(4,80,"dois",107),2,100);Check(CollapseCheck.Readings(same).Single(i=>i.Key=="saida_possivel").Block==100,"iguais: a primeira");
   var half=RugCase();CollapseCheck.Apply(half,at(4,80,"um",100),1,100);CollapseCheck.Apply(half,at(4,80,"dois",107),2,0);var h=CollapseCheck.Readings(half).Single(i=>i.Key=="saida_possivel");Check(h.Block==100&&h.Source=="um"&&h.Limits.Contains("reservas"),"sem quantidade na segunda: "+h.Limits);
   var v3=RugCase();var blind=at(4,80,"um",100);blind.Root=null;CollapseCheck.Apply(v3,blind,1,100);CollapseCheck.Apply(v3,at(0,0,"dois",107),2,100);h=CollapseCheck.Readings(v3).Single(i=>i.Key=="saida_possivel");Check(h.Text=="não"&&h.Block==107&&h.Source=="dois","a primeira sem estimativa: "+h.Block);
   // Undone with the rest when the second operator does not agree.
   var split=RugCase();CollapseCheck.Apply(split,at(4,80,"um",100),1,100);CollapseCheck.Apply(split,at(49000,1e6,"dois",107),2,100);h=CollapseCheck.Readings(split).Single(i=>i.Key=="saida_possivel");Check(!h.Has&&!h.Block.HasValue&&!js.Serialize(split).Contains("\"ExitBlock\":100"),"operadores que discordam nao deixam bloco");
   // The real file of the study, closed between the two operators and after them, and the line of the log.
   string folder=NewFolder();var p=new RugPool();p.Launch(500,RugPool.Who(1),1000);ReadingBoard.Reset();try{OnChain(p,()=>{RugUse(Studies.Emergency);p.Chain.Fail=AskIssue.Transient;
    using(var lab=new RugLab(folder)){for(int i=0;i<5;i++){lab.Quote(.05,100000);lab.Time+=10;}lab.Quote(.05,15);lab.Step();var c=lab.Study.Cases.Single();c.NextTry=1e9;CollapseCheck.Apply(c,at(20000,4e5,"operador um",100),lab.Time+1,100,lab.Study.Now());lab.Study.Save(true);}
    using(var lab=new RugLab(folder)){var c=lab.Study.Cases.Single();c.NextTry=1e9;CollapseCheck.Apply(c,at(4,80,"operador dois",107),lab.Time+2,100,lab.Study.Now());lab.Study.Save(true);}
    ReadingBoard.Reset();using(var lab=new RugLab(folder)){var c=lab.Study.Cases.Single();var r=ReadingBoard.Get(c.Asset,"saida_possivel")??CollapseCheck.Readings(c).Single(i=>i.Key=="saida_possivel");Check(r.Block==107&&r.Source=="operador dois"&&r.BlockAt==RugDay.AddSeconds(107)&&r.BlockAt.Value.Kind==DateTimeKind.Utc,"depois de fechar entre as leituras e no fim: "+r.Block+" "+r.Source+" "+r.BlockAt);}
   });}finally{ReadingBoard.Reset();}
  }
 }
}
