using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 public sealed class HeldPool {public AssetKey Asset;public double Qty;}
 public sealed class RiskState {public int Version=1;public DateTime SavedUtc;public List<CollapseCase> Cases=new List<CollapseCase>();public List<LpLedger> Lp=new List<LpLedger>();public List<SalesLedger> Sales=new List<SalesLedger>();}

 // The study of rug pulls inside the program. Hear only copies and leaves; Tick begins at most one alarm and one audit at a time, both away from the window.
 // It has no reference to a wallet, an order or a quote of the engine, so it cannot buy, sell or change a price.
 public sealed class RiskStudy {
  public const int MostSights=3000,MostQueue=60,MostLedgers=300,MostCases=300,OthersPerHour=12,Tries=4;public const double AuditGap=20,IdleGap=120,Refresh=600,ExitWait=600,SaveEvery=30,ResumeMinutes=10,Entry=5;public const long MostBytes=20L*1048576;
  sealed class Wish {public AssetKey Asset;public bool Sales;public int Rank,Tried;public double At,Due;public string Key{get{return Asset+(Sales?"|vendas":"|lp");}}public DateTime Born;public bool Dated;public string Creator;public double? Declared;}
  readonly string path;readonly object gate=new object();readonly List<QuoteSight> sights=new List<QuoteSight>();readonly Dictionary<string,Wish> queue=new Dictionary<string,Wish>(StringComparer.Ordinal);readonly Dictionary<string,double> audited=new Dictionary<string,double>(StringComparer.Ordinal);
  readonly LiquidityWatch watch=new LiquidityWatch();RiskState state=new RiskState();Dictionary<string,HeldPool> held=new Dictionary<string,HeldPool>(StringComparer.Ordinal);readonly Stopwatch counter=Stopwatch.StartNew();
  internal Func<double> Clock;internal Func<DateTime> Now=()=>DateTime.UtcNow;public Task Alarm,Audit;double nextAudit,saved,nextShape;readonly Queue<double> others=new Queue<double>();bool dirty;public int Lost,Audits,AuditFaults,Alarms;public double AuditMs;public string Trouble;
  public RiskStudy(string folder){path=Path.Combine(folder,"estado.json");Clock=()=>counter.Elapsed.TotalSeconds;}
  public CollapseCase[] Cases{get{lock(gate)return state.Cases.ToArray();}}
  static bool Reads{get{return Studies.On(Studies.Liquidity)||Studies.On(Studies.Sales);}}
  static bool Busy(Task t){return t!=null&&!t.IsCompleted;}
  public bool Working{get{return Busy(Alarm)||Busy(Audit);}}

  // ---- Runs inside the flow of the program: copy and leave
  public void Hear(Moment m){
   if(m.Kind==MomentKind.Quote){
    var t=m.Token;if(t==null||!Studies.On(Studies.Emergency)||!t.Liquidity.HasValue||!PublicApi.IsAddress(t.Address)||string.IsNullOrEmpty(t.Pair))return;
    var q=new QuoteSight{Asset=AssetKey.Of(t),Flow=m.Flow,Source=t.Source,At=m.At,Clock=Clock(),Price=t.Price,Liquidity=t.Liquidity,Live=t};lock(gate){if(sights.Count>=MostSights){Lost++;return;}sights.Add(q);}return;
   }
   if(!PublicApi.IsAddress(m.Address)||string.IsNullOrEmpty(m.Pair))return;
   if(m.Kind==MomentKind.Exit){lock(gate)foreach(var c in state.Cases)if(c.Closed==null&&!c.EngineS.HasValue&&c.EngineReason==null&&c.Address==m.Address.ToLowerInvariant()&&c.Pair==m.Pair.ToLowerInvariant()){double s=Clock()-c.Clock;if(!c.Resumed&&s>=0)c.EngineS=s;c.EngineReason=m.Reason??m.Flow??"saída";dirty=true;}return;}
   if(Reads&&(m.Kind==MomentKind.Entry||m.Kind==MomentKind.Decision||m.Kind==MomentKind.Refusal))Want(new AssetKey(m.Address,m.Pair,m.Dex),m.Token,m.Kind==MomentKind.Entry?0:m.Kind==MomentKind.Decision?1:2);
  }
  // Positions first, then what passed the rules, then the refused ones, which are the sample without which nobody can tell the difference.
  void Want(AssetKey a,Token t,int rank){if(Studies.On(Studies.Liquidity))Want(a,t,rank,false);if(Studies.On(Studies.Sales))Want(a,t,rank,true);}
  void Want(AssetKey a,Token t,int rank,bool sales){
   double now=Clock();var x=new Wish{Asset=a,Sales=sales,Rank=rank,At=now,Due=now};string key=x.Key;
   lock(gate){double was;if(rank>0&&audited.TryGetValue(key,out was)&&now-was<(rank==1?900:3600))return;Wish w;if(queue.TryGetValue(key,out w))w.Rank=Math.Min(w.Rank,rank);else{if(!Room(rank))return;queue[key]=w=x;}
    if(t!=null){if(t.Age.HasValue){w.Born=Now().AddMinutes(-Math.Min(t.Age.Value,1e7));w.Dated=true;}w.Creator=t.Creator??w.Creator;w.Declared=t.LP;}}
  }
  bool Room(int rank){if(queue.Count<MostQueue)return true;var worst=queue.OrderByDescending(x=>x.Value.Rank).ThenBy(x=>x.Value.At).First();if(worst.Value.Rank<rank)return false;queue.Remove(worst.Key);return true;}

  // ---- Once a second
  public void Tick(IEnumerable<HeldPool> positions){
   if(!Reads&&!Studies.On(Studies.Emergency)){lock(gate){sights.Clear();queue.Clear();}return;}
   double now=Clock();var mine=new Dictionary<string,HeldPool>(StringComparer.Ordinal);foreach(var p in positions){string k=p.Asset.ToString();HeldPool h;if(mine.TryGetValue(k,out h))h.Qty+=p.Qty;else mine[k]=new HeldPool{Asset=p.Asset,Qty=p.Qty};}held=mine;
   if(Studies.On(Studies.Emergency)){Look(now);if(!Busy(Alarm))Alarm=NextAlarm(now);}
   if(Reads)foreach(var h in mine)foreach(bool sales in new[]{false,true}){double was;bool due;lock(gate)due=Studies.On(sales?Studies.Sales:Studies.Liquidity)&&(!audited.TryGetValue(h.Key+(sales?"|vendas":"|lp"),out was)||now-was>=Refresh);if(due)Want(h.Value.Asset,null,0,sales);}
   if(!Busy(Audit)){Task next=Reads?NextAudit(now):null;Audit=next??(dirty&&now-saved>=SaveEvery?Task.Run(()=>Save(true)):null);}
  }
  void Look(double now){
   QuoteSight[] all;lock(gate){all=sights.ToArray();sights.Clear();}
   lock(gate){
    foreach(var q in all){
     q.Photo=q.Live.Photo;q.Live=null;q.Held=held.ContainsKey(q.Asset.ToString());foreach(var c in state.Cases)if(c.Real&&!c.Recovered&&now-c.Clock<=ExitWait&&watch.Back(c,q)){c.Recovered=true;c.RecoveredUtc=Now();dirty=true;Tell("Liquidez voltou",c);Back(c);Classify(c.Asset);}
     if(!Running(q.Asset))Begin(watch.See(q));
    }
    foreach(var c in watch.Missing(held.Values.Select(h=>h.Asset),Now(),now))if(!Running(c.Asset))Begin(c);
    // A position is followed until the engine leaves it, to measure how long that took. The others end with the verdict.
    foreach(var c in state.Cases.Where(c=>c.Closed==null&&c.Announced&&!c.Waits&&(!CollapseCheck.WantsOrigin(c)||now-c.Clock>ExitWait)&&(!c.Held||!c.Real||c.EngineReason!=null||now-c.Clock>ExitWait)).ToArray()){c.Closed=Now();dirty=true;watch.Rest(c.Asset,now);Tell("Encerrado",c);}
   }
  }
  bool Running(AssetKey a){return state.Cases.Any(c=>c.Closed==null&&c.Asset.Equals(a));}
  void Begin(CollapseCase c){if(c==null)return;c.KnownUtc=Now();state.Cases.Add(c);while(state.Cases.Count>MostCases){int i=state.Cases.FindIndex(x=>x.Closed!=null);state.Cases.RemoveAt(i<0?0:i);}dirty=true;Tell("Suspeita",c);Put(c.Asset,CollapseCheck.Reading(c));}

  // One reading of one suspicion. Open positions go first.
  Task NextAlarm(double now){
   CollapseCase c;lock(gate)c=state.Cases.Where(x=>x.Closed==null&&(!x.Announced||x.Waits)&&x.NextTry<=now).OrderBy(x=>x.Announced).ThenBy(x=>!x.Held).ThenBy(x=>x.NextTry).FirstOrDefault();
   if(c==null){
    CollapseCase late;lock(gate)late=state.Cases.FirstOrDefault(x=>x.Closed==null&&CollapseCheck.WantsOrigin(x)&&x.NextTry<=now);if(late!=null)return Task.Run(()=>{try{CollapseCheck.Origin(late,StudyPriority.Normal,Now());}catch(Exception){}lock(gate){late.NextTry=Clock()+CollapseCheck.OriginWait*3;dirty=true;if(!CollapseCheck.WantsOrigin(late)){Tell("Causa",late);Say(late);}}});
    // What never changes in the pool of a position is read before it is needed, so that a suspicion costs one question and not ten.
    var cold=held.Values.Select(x=>x.Asset).FirstOrDefault(x=>!PoolReader.Knows(x));if(cold==null||now<nextShape||SpareChain.Now.Refusal(Studies.Emergency)!=null)return null;nextShape=now+60;return Task.Run(()=>{try{PoolReader.Of(cold,Studies.Emergency,StudyPriority.Position);}catch(Exception){}});
   }
   // The room of the studies is small. Pools without a position share a few checks an hour, and the ones that did not fit say so.
   if(!c.Held&&c.Attempts==0){while(others.Count>0&&now-others.Peek()>=3600)others.Dequeue();if(others.Count>=OthersPerHour){lock(gate){c.Verdict=CollapseCase.Unverified;c.KnownUtc=Now();c.Why="limite de confirmações por hora para pools sem posição";c.Announced=true;dirty=true;Tell("Conclusão",c);Put(c.Asset,CollapseCheck.Reading(c));}return null;}others.Enqueue(now);}
   HeldPool h;double qty=held.TryGetValue(c.Asset.ToString(),out h)&&h.Qty>0?h.Qty:c.RefPrice>0?Entry/c.RefPrice.Value:0;var priority=c.Held?StudyPriority.Emergency:StudyPriority.Normal;bool other=c.Confirmations>0;Alarms++;
   return Task.Run(()=>{
    PoolState s;string full=SpareChain.Now.Refusal(Studies.Emergency);try{s=full!=null?new PoolState{Issue=AskIssue.Busy,Why="sem vaga: "+full}:CollapseCheck.Read(c.Asset,priority,other);}catch(Exception e){s=new PoolState{Issue=AskIssue.Transient,Why=e.GetType().Name};}
    lock(gate){string was=c.Verdict;bool end=CollapseCheck.Apply(c,s,Clock(),qty,Now()),news=c.Verdict!=was;dirty=true;Tell(end?"Conclusão":news?"Primeiro operador":"Sem resposta",c);if(news)Say(c);if(end){c.Announced=true;if(!c.Waits)c.NextTry=Clock()+CollapseCheck.OriginWait;}}
   });
  }
  static void Say(CollapseCase c){foreach(var i in CollapseCheck.Readings(c))Put(c.Asset,i);Classify(c.Asset);}
  static void Back(CollapseCase c){Put(c.Asset,new StudyReading{Key="colapso_recuperado_utc",State=ReadingState.Estimated,Text=c.RecoveredUtc.Value.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture),Source=c.Source??"fonte de preço",Trust=Trust.Low,Limits="a fonte voltou a mostrar a liquidez; não foi lido na cadeia",Rules=LiquidityWatch.Rules,KnownAt=c.RecoveredUtc.Value});}
  static void Put(AssetKey a,StudyReading i){ReadingBoard.Put(a,i);}
  static void Classify(AssetKey a){var now=DateTime.UtcNow;var all=ReadingBoard.At(a,now);foreach(var i in RugRisk.Readings(RugRisk.Judge(all,WorldClock.Behind().HasValue?now+WorldClock.Shift:now),null))Put(a,i);}

  // ---- The audits, one pool at a time
  Task NextAudit(double now){
   if(now<nextAudit)return null;Wish w;lock(gate){w=queue.Values.Where(x=>x.Due<=now).OrderBy(x=>x.Rank).ThenByDescending(x=>x.At).FirstOrDefault();if(w==null)return null;queue.Remove(w.Key);audited[w.Key]=now;if(audited.Count>5000)foreach(var k in audited.OrderBy(x=>x.Value).Take(1000).Select(x=>x.Key).ToArray())audited.Remove(k);}
   nextAudit=now+(w.Rank==2?IdleGap:AuditGap);var priority=w.Rank==0?StudyPriority.Position:w.Rank==1?StudyPriority.Normal:StudyPriority.Background;double? age=w.Dated?(double?)Math.Max(0,(Now()-w.Born).TotalMinutes):null;
   return Task.Run(()=>{
    var sw=Stopwatch.StartNew();bool again=false;try{again=w.Sales?Trades(w,age,priority):Liquidity(w,age,priority);}catch(Exception e){AuditFaults++;Trouble=e.GetType().Name;DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Estudo de risco",e.GetType().Name,"auditoria não concluída");}
    // No room, a limit or a late node: what was already read is kept, and the rest is asked later, a few times and further apart.
    if(again)lock(gate){w.Due=Clock()+60*Math.Pow(2,w.Tried++);if(!queue.ContainsKey(w.Key)&&Room(w.Rank))queue[w.Key]=w;}
    Audits++;AuditMs+=sw.Elapsed.TotalMilliseconds;if(dirty&&Clock()-saved>=SaveEvery)Save(true);
   });
  }
  // A gap does not erase what was known: it is only published when there was nothing before, or when what there was is old.
  static bool Later(AskIssue i){return i==AskIssue.Busy||i==AskIssue.Limited||i==AskIssue.Transient||i==AskIssue.NotYet;}
  bool Publish(AssetKey a,List<StudyReading> rows,string main,AskIssue issue,Wish w){
   if(issue!=AskIssue.None){if(Later(issue)&&w.Tried<Tries)return true;var had=ReadingBoard.Get(a,main);if(had!=null&&had.Has&&DateTime.UtcNow-had.KnownAt<TimeSpan.FromMinutes(30))return false;}
   foreach(var i in rows)Put(a,i);Classify(a);return false;
  }
  bool Liquidity(Wish w,double? age,StudyPriority priority){
   var a=w.Asset;string key=a.ToString();var funder=ReadingBoard.Get(a,"financiador");
   if(w.Tried==0)Put(a,w.Declared.HasValue&&w.Declared>=0&&w.Declared<=100.000001?new StudyReading{Key="lp_bloqueada_declarada_pct",State=ReadingState.Declared,Value=w.Declared,Source="GoPlus",Trust=Trust.Low,Limits="só os 10 maiores donos, com a data da GoPlus",Rules=LpReader.Rules}:StudyReading.Missing("lp_bloqueada_declarada_pct","a GoPlus não informou os donos da LP",ReadingState.Unknown,"GoPlus"));
   var l=Of(state.Lp,key,x=>x.Asset,x=>x.Touched,()=>new LpLedger{Asset=key});l.Touched=Now();var x1=LpReader.Read(a,l,new[]{w.Creator,funder!=null&&funder.Has?funder.Text:null},age,priority);dirty=true;
   DiagnosticsLog.Write("risco_liquidez","ca,par,dex,formato,resultado,bloco,cobertura,queimada_pct,bloqueada_pct,bloqueador_sem_data_pct,carteiras_pct,contratos_pct,sem_dono_pct,maior_dono_pct,tipo_do_maior,criador_pct,removida_pct,remocoes,adicoes,historico_completo,proximo_vencimento_utc,declarada_pct,tentativa",a.Address,a.Pair,a.Dex,x1.Format,x1.Ok?"OK":x1.Reason,x1.Block,x1.Ok?(double?)x1.Coverage:null,x1.Ok?x1.Pct(x1.Burned):null,x1.Ok?x1.Pct(x1.Locked):null,x1.Ok?x1.Pct(x1.LockedUnproven):null,x1.Ok?x1.Pct(x1.Wallets):null,x1.Ok?x1.Pct(x1.Contracts):null,x1.Ok?x1.Pct(x1.Unknown):null,x1.Largest,x1.OwnerKind,x1.Creator,x1.Removed,x1.Ok?(int?)x1.Removes:null,x1.Ok?(int?)x1.Adds:null,x1.Ok?(x1.Whole?"Sim":"Nao"):"",x1.NextUnlock,w.Declared,w.Tried+1);
   return Publish(a,LpReader.Readings(x1),"lp_livre_pct",x1.Ok?AskIssue.None:x1.Issue,w);
  }
  bool Trades(Wish w,double? age,StudyPriority priority){
   string key=w.Asset.ToString();var l=Of(state.Sales,key,x=>x.Asset,x=>x.Touched,()=>new SalesLedger{Asset=key});l.Touched=Now();var head=SalesReader.Update(w.Asset,l,age,priority);dirty=true;return Publish(w.Asset,SalesReader.Readings(l,head),"vendas_reais_n",head.Issue,w);
  }
  T Of<T>(List<T> list,string key,Func<T,string> name,Func<T,DateTime> used,Func<T> make) where T:class{var x=list.FirstOrDefault(v=>name(v)==key);if(x!=null)return x;while(list.Count>=MostLedgers)list.Remove(list.OrderBy(v=>held.ContainsKey(name(v))).ThenBy(used).First());list.Add(x=make());return x;}

  // ---- The disk. A file that cannot be read is kept aside, and the study begins again: it holds nothing that belongs to the person
  public void Load(){
   lock(gate){
    if(!File.Exists(path))return;
    try{var s=Json().Deserialize<RiskState>(File.ReadAllText(path,Encoding.UTF8));if(s==null||s.Version!=1||s.Cases==null||s.Lp==null||s.Sales==null)throw new InvalidDataException("formato");if(s.Cases.Any(c=>!PublicApi.IsAddress(c.Address))||s.Lp.Any(l=>l.Owners==null||l.Moves==null||l.Mints==null||l.Positions==null)||s.Sales.Any(l=>l.Wallets==null))throw new InvalidDataException("conteudo");state=s;}
    catch(Exception e){Trouble="estado anterior ilegível: "+e.GetType().Name;state=new RiskState();dirty=true;try{File.Copy(path,path+".ilegivel",true);}catch(IOException){}DiagnosticsLog.Write("falhas","origem,tipo,detalhe","Estudo de risco",e.GetType().Name,"estado anterior guardado a parte; o estudo recomeca");return;}
    // What was being checked goes on, but its times are lost: the counter of the other session ended with it.
    foreach(var c in state.Cases){
     c.Suspected=Utc(c.Suspected);c.BlockAt=Utc(c.BlockAt);c.SecondBlockAt=Utc(c.SecondBlockAt);c.FirstUtc=Utc(c.FirstUtc);c.ConfirmedUtc=Utc(c.ConfirmedUtc);c.RecoveredUtc=Utc(c.RecoveredUtc);c.KnownUtc=Utc(c.KnownUtc);c.CauseUtc=Utc(c.CauseUtc);c.ExitBlockAt=Utc(c.ExitBlockAt);
     // A conclusion without two different operators is not one, whoever wrote the file.
     if((c.Verdict==CollapseCase.Confirmed||c.Verdict==CollapseCase.Strong||c.Verdict==CollapseCase.Denied)&&(c.Confirmations!=2||!c.ConfirmedUtc.HasValue&&c.Verdict!=CollapseCase.Denied||!c.SecondBlock.HasValue||string.IsNullOrEmpty(c.FirstNode)||string.Equals(c.FirstNode,c.SecondNode,StringComparison.OrdinalIgnoreCase))){c.Verdict=CollapseCase.Unverified;c.Why="registro anterior sem os dois operadores";CollapseCheck.Forget(c,c.Why);}
    }
    foreach(var c in state.Cases.Where(c=>c.Closed==null)){double old=(Now()-Utc(c.Suspected)).TotalMinutes;c.Resumed=true;c.Clock=Clock();c.NextTry=c.Clock;
     if(!c.Announced&&old>ResumeMinutes){c.KnownUtc=Now();c.Verdict=c.Confirmations==0?CollapseCase.Unverified:CollapseCase.Falls(c.First)?CollapseCase.Partial:c.Verdict;CollapseCheck.Forget(c,"o programa ficou fechado");c.Why="o programa ficou fechado";c.Announced=true;}Tell("Retomado",c);}
    // The board is only in memory. What was known comes back with the time when it became known, and not as something new.
    if(Studies.On(Studies.Emergency))foreach(var c in state.Cases.Where(c=>c.KnownUtc.HasValue&&(Now()-c.KnownUtc.Value).TotalHours<=24).OrderBy(c=>c.KnownUtc)){Say(c);if(c.RecoveredUtc.HasValue){Back(c);Classify(c.Asset);}}
   }
  }
  static DateTime Utc(DateTime d){return d.Kind==DateTimeKind.Utc?d:d.Kind==DateTimeKind.Local?d.ToUniversalTime():DateTime.SpecifyKind(d,DateTimeKind.Utc);}
  static DateTime? Utc(DateTime? d){return d.HasValue?(DateTime?)Utc(d.Value):null;}
  static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
  // ledgers=false when an audit is still running: they are left out rather than written half way, and are read again.
  public void Save(bool ledgers){
   try{
    string text;lock(gate){var s=new RiskState{SavedUtc=Now(),Cases=state.Cases,Lp=ledgers?state.Lp:new List<LpLedger>(),Sales=ledgers?state.Sales:new List<SalesLedger>()};text=Json().Serialize(s);while(text.Length>MostBytes&&(s.Sales.Count>0||s.Lp.Count>0)){s.Sales=s.Sales.OrderByDescending(x=>x.Touched).Take(s.Sales.Count/2).ToList();s.Lp=s.Lp.OrderByDescending(x=>x.Touched).Take(s.Lp.Count/2).ToList();text=Json().Serialize(s);}dirty=false;saved=Clock();}
    string tmp=path+".tmp";File.WriteAllText(tmp,text,new UTF8Encoding(false));if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   }catch(Exception e){dirty=true;Trouble="estado não gravado: "+e.GetType().Name;}
  }
  public void Close(){foreach(var t in new[]{Alarm,Audit})if(Busy(t))try{t.Wait(1500);}catch(AggregateException){}bool any;lock(gate)any=dirty||state.Cases.Count>0;if(any)Save(!Busy(Audit));}

  // ---- What it says
  static void Tell(string what,CollapseCase c){
   DiagnosticsLog.Write("risco_alertas","evento,caso,ca,par,dex,sinal,fluxo,cotacao_recusada,preco_parado,posicao_aberta,suspeita_utc,liquidez_referencia,liquidez_recebida,preco_referencia,preco_recebido,veredito,causa,nos,bloco,bloco_utc,liquidez_na_cadeia,da_retirada_ate_a_suspeita_s,ate_a_primeira_leitura_s,ate_confirmar_s,ate_o_motor_sair_s,saida_do_motor,saida_possivel,valor_antes_usd,valor_estimado_usd,tentativas,retomado,liquidez_voltou,motivo,primeiro_operador,segundo_operador,primeira_evidencia_utc,confirmado_utc,bloco_2,bloco_2_utc,prova_da_causa,bloco_do_evento,operador_da_saida,bloco_da_saida,bloco_da_saida_utc",what,c.Id,c.Address,c.Pair,c.Dex,c.Kind,c.Flow,c.Refused?"Sim":"Nao",c.PriceStopped?"Sim":"Nao",c.Held?"Sim":"Nao",c.Suspected,c.RefLiquidity,c.Liquidity,c.RefPrice,c.Price,c.Verdict,c.Cause,c.Nodes,c.Block,c.BlockAt,c.ChainLiquidity,c.EventS,c.FirstReadS,c.ConfirmS,c.EngineS,c.EngineReason,c.Exit,c.ExitBefore,c.ExitValue,c.Attempts,c.Resumed?"Sim":"Nao",c.Recovered?"Sim":"Nao",c.Why??c.ExitWhy,c.First,c.Second,c.FirstUtc,c.ConfirmedUtc,c.SecondBlock,c.SecondBlockAt,c.CauseProof,c.EventBlock,c.ExitNode,c.ExitBlock,c.ExitBlockAt);
  }
  static string Mid(IEnumerable<double?> v){var a=v.Where(x=>x.HasValue).Select(x=>x.Value).OrderBy(x=>x).ToArray();return a.Length==0?"ainda sem medida":a[(a.Length-1)/2].ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+" s (mediana de "+a.Length+")";}
  public string Report(){
   var all=Cases;var real=all.Where(c=>c.Real).ToArray();var b=new StringBuilder();Action<string> w=s=>b.AppendLine(s);
   w("Nada aqui compra, vende ou muda um preço. Uma detecção antecipada não prova que a venda seria possível.");w("");
   w("Auditoria da liquidez: "+(Studies.On(Studies.Liquidity)?"ligada":"desligada")+". Vendas efetivas: "+(Studies.On(Studies.Sales)?"ligadas":"desligadas")+". Alerta de colapso: "+(Studies.On(Studies.Emergency)?"ligado":"desligado")+".");string no=SpareChain.Now.Refusal(Studies.Emergency);if(no!=null)w("Acesso à cadeia: "+no+".");w("");
   w("Alertas guardados: "+all.Length);foreach(var g in all.GroupBy(c=>c.Verdict).OrderByDescending(g=>g.Count()))w("  "+g.Key+": "+g.Count());w("Queda vista por um operador e não confirmada pelo segundo: "+all.Count(c=>c.Verdict==CollapseCase.Split||c.Verdict==CollapseCase.Partial));w("Falsos alertas (dois operadores negaram): "+all.Count(c=>c.Verdict==CollapseCase.Denied)+" de "+all.Count(c=>c.Real||c.Verdict==CollapseCase.Denied)+" verificados");w("Sinais que vieram de cotação recusada pelo motor: "+all.Count(c=>c.Refused)+", com colapso confirmado em "+real.Count(c=>c.Refused));w("");
   w("Da retirada até a primeira suspeita: "+Mid(real.Select(c=>c.EventS)));w("Da suspeita até a primeira evidência: "+Mid(real.Select(c=>c.FirstReadS)));w("Da suspeita até a confirmação por dois operadores: "+Mid(real.Select(c=>c.ConfirmS)));w("Retirada de liquidez comprovada por evento: "+real.Count(c=>c.CauseProof==CollapseCase.ByEvent)+"; só inferida pelas reservas: "+real.Count(c=>c.Cause==CollapseCase.Withdrawn&&c.CauseProof!=CollapseCase.ByEvent));w("Da suspeita até o motor sair: "+Mid(real.Select(c=>c.EngineS)));w("Colapsos em que uma venda ainda receberia metade ou mais no bloco lido: "+real.Count(c=>c.Exit=="possível no bloco lido")+"; só em parte: "+real.Count(c=>c.Exit=="só em parte")+"; nada: "+real.Count(c=>c.Exit=="não")+"; desconhecido: "+real.Count(c=>c.Exit=="desconhecida"));w("");
   w("Auditorias nesta sessão: "+Audits+(Audits>0?", "+(AuditMs/Audits).ToString("0",CultureInfo.InvariantCulture)+" ms em média":"")+". Falhas: "+AuditFaults+". Cotações não ouvidas por excesso: "+Lost+".");if(Trouble!=null)w("Último problema: "+Trouble);return b.ToString();
  }
  // Only totals: no wallet, no amount and no time of a position.
  public void Export(string folder){File.WriteAllText(Path.Combine(folder,"risco-resumo.txt"),Report(),new UTF8Encoding(true));}
 }

 public partial class MainForm {
  RiskStudy risk;
  partial void RiskStart(){LpReader.Register();Swaps.Read=SwapReader.Read;risk=new RiskStudy(StudyFolder("risco"));risk.Load();var mine=risk;Moments.Listen("risco",mine.Hear);}
  partial void RiskTick(DateTime now){if(risk!=null)risk.Tick(books.Values.SelectMany(b=>b.Positions).Where(p=>PublicApi.IsAddress(p.Address)&&!string.IsNullOrEmpty(p.EntryPair)).Select(p=>new HeldPool{Asset=new AssetKey(p.Address,p.EntryPair,p.EntryDex),Qty=p.Qty}));}
  partial void RiskClose(){if(risk==null)return;Moments.Silence("risco");risk.Close();risk=null;}
  partial void RiskExport(string stage){if(risk!=null&&risk.Cases.Length+risk.Audits>0)risk.Export(stage);}
  partial void RiskReport(List<StudyReport> to){if(risk!=null)to.Add(new StudyReport{Front="A",Title="Risco de rug pull",Text=risk.Report()});}
 }
}
