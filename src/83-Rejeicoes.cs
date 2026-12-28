using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace BNBIntelligence {
 // What a study of the Shadow saw on the way, besides the price of each horizon. No gate, queue or purchase reads it.
 public sealed class StudyTrace {
  // Light = asked only inside the horizon windows, because there was no place for a complete study.
  // Cleared = the contract had passed every security rule at the refusal. Null = not known, only in the reading of old logs.
  public string Rules=Rejections.Version,Gate,Print,RunPrint,AlertWhy;public bool Light,Priced,ByAbsence;public bool? Cleared;
  public double? Score,Age,MC,LateBuy,LateSell,LateQty,EndLimit;public double LongestGap;public int Readings,Repeats,DrainReads;
  // SpikeAt = first rise over the limit, CrashAt = first fall over it. BrokenAt = the price was missing after the target and before its confirmation.
  // Null = did not happen. Every moment is the arrival time of the quote that showed it.
  public DateTime? Last,GapAt,UpAt,TargetAt,RunAt,ConfirmedAt,DownAt,StopAt,SpikeAt,CrashAt,FreshAt,BrokenAt,DrainFirst,Drained,AlertAt,LateAt;
  public Dictionary<string,double?> Liquidity=new Dictionary<string,double?>();
  // R3: what happened after the refusal. The peak is a fact about the price, never a profit that could have been taken.
  public double? StartVolume,PeakGross,LowGross,PeakNet,PeakLiquidity,LowLiquidity,TopVolume,ResultNet;public DateTime? PeakAt,LowAt,ResultAt;public string ResultBy;public bool ResultGap;
  // The same strategy with no token tax. Market filters refuse before the tax is known, so this best case is often all there is.
  // Who refused, under which conditions, known at the refusal and never filled in later. Empty = not known. By = wallet and the setup it saw in the token, null when that wallet refused the pool only under other conditions.
  public string Build,Config,Cohort;public Dictionary<string,string> By;
  public double? FreeNet;public DateTime? FreeRun;public string FreePrint;
 }
 public enum RejectionKind {Correct,Probable,Hypothetical,Executable,Inconclusive,Extreme,Security,Missing,Uncovered,Pending}
 public sealed class RejectionVerdict {
  public RejectionKind Kind;public string Why;public bool Partial; // Partial = the price was not followed all the way to the event
  public RejectionVerdict(RejectionKind kind,string why,bool partial=false){Kind=kind;Why=why;Partial=partial;}
 }
 // Version R3. The limits are the ones the program already had: take profit and stop of the study, 90 s for a gap, -99% and +900% for an extreme.
 // Two are new: a pool with 1% or less of the first liquidity is empty, and a target needs two different quotes 10 s apart. Changing one needs a new version.
 // R2 (audit of 2026-12-27): a hole restarts the confirmation, extreme rises and falls are separate, and partial coverage is a category of its own.
 // R3 (2026-12-27): the same decisions of R2 with the names asked by the owner, plus the measures of what came later and the result of a fixed strategy.
 public static class Rejections {
  public const string Version="R3";public const int GapSeconds=90,ConfirmSeconds=10,DrainSeconds=60,AbsentSeconds=300,DrainReadings=3;public const double Empty=.01,Alive=.1;
  public static string Name(RejectionKind k){switch(k){case RejectionKind.Correct:return "Rejeição correta";case RejectionKind.Probable:return "Rejeição provavelmente correta";case RejectionKind.Hypothetical:return "Oportunidade perdida";case RejectionKind.Executable:return "Oportunidade potencialmente executável";case RejectionKind.Inconclusive:return "Resultado inconclusivo";case RejectionKind.Extreme:return "Movimento extremo sem execução viável";case RejectionKind.Security:return "Risco de segurança";case RejectionKind.Missing:return "Dados insuficientes";case RejectionKind.Uncovered:return "Sem acompanhamento por falta de vaga";default:return "Em andamento";}}
  public static string About(RejectionKind k){switch(k){
   case RejectionKind.Correct:return "Preço acompanhado sem falhas até o desfecho: stop antes do alvo, pool esvaziado sem alvo, ou fim sem ganho.";
   case RejectionKind.Probable:return "Cobertura parcial: o pool foi esvaziado sem alvo observado, mas houve intervalo sem preço antes disso.";
   case RejectionKind.Hypothetical:return "O preço alcançou ganho líquido estimado, mas falta alguma condição para dizer que a compra e a venda eram possíveis. Não é lucro perdido.";
   case RejectionKind.Executable:return "Contrato aprovado em segurança, custos conhecidos, alvo confirmado por duas cotações e pool ativo até o fim. Ainda não é prova de execução.";
   case RejectionKind.Inconclusive:return "Houve um intervalo sem preço que pode esconder o alvo ou o stop.";
   case RejectionKind.Extreme:return "Variação de preço acima de 900% ou abaixo de -99%. Nenhuma venda nesse preço pode ser considerada possível.";
   case RejectionKind.Security:return "O contrato tinha alerta crítico, ou o alvo só existiu antes de o pool ser esvaziado.";
   case RejectionKind.Missing:return "Sem cotação ou sem imposto conhecido para calcular o resultado.";
   case RejectionKind.Uncovered:return "Nem o estudo completo nem o acompanhamento leve tinham lugar.";
   default:return "As duas horas de acompanhamento ainda não terminaram.";}}
  // The rule that refused, without the numbers of the moment, so that equal refusals are counted together.
  public static string Filter(string reason){
   if(string.IsNullOrWhiteSpace(reason))return "Sem motivo registrado";string r=reason.StartsWith("Nenhum perfil: ")?reason.Substring(15):reason;
   if(r.StartsWith("Permissoes nao verificadas"))return "Permissões do contrato não verificadas";if(r.StartsWith("Distribuicao insuficiente"))return "Distribuição dos holders não verificada";if(r.StartsWith("Falha de fonte"))return "Falha da fonte de segurança";if(r.StartsWith("Aguardando confirmacao do contrato"))return "Contrato sem confirmação na blockchain";
   if(r.StartsWith("Volume"))return r.Contains("nao verificado")?"Volume não verificado":"Volume abaixo do mínimo";if(r.StartsWith("Liquidez abaixo"))return "Liquidez abaixo do mínimo";if(r.StartsWith("Oportunidade abaixo"))return "Oportunidade abaixo do mínimo";if(r.StartsWith("Momentum: dados"))return "Momentum sem dados";if(r.StartsWith("Momentum"))return "Momentum não confirmado";
   r=System.Text.RegularExpressions.Regex.Replace(r,@"[\d]+([.,]\d+)*%?","#").Trim();int cut=r.IndexOf(" (",StringComparison.Ordinal);if(cut>8)r=r.Substring(0,cut);string human=Names.Human(r);return human.Length>70?human.Substring(0,70):human;
  }
  // Rules that protect from a trap, or that say a proof is missing. A later rise is never a reason to loosen one of them.
  public static bool Protects(string reason){
   string gate=ObservationResearch.Category(reason??"");if(gate=="Risco"||gate=="Dados pendentes"||gate=="Falha de fonte"||gate=="Cotacao / qualidade")return true;string r=(reason??"").ToLowerInvariant();return new[]{"liquidez","honeypot","permiss","distribuic","contrato","imposto","nao verificad"}.Any(r.Contains);
  }
  static bool Mine(ShadowStudy a,Token t){return t!=null&&string.Equals(a.Address,t.Address,StringComparison.OrdinalIgnoreCase)&&ObservationResearch.SamePair(a.Pair,a.Dex,t);}
  static int Window(int h){return h<=15?2:5;}
  static string K(int h){return h.ToString(CultureInfo.InvariantCulture);}
  public static bool Alerted(Token t){return t.Blocked||t.EffectiveHoney==1||t.CannotSell==1||t.Mint==1||t.Blacklist==1;}
  public static bool Sellable(Token t){return !Alerted(t)&&t.EffectiveHoney==0&&t.CannotSell==0&&t.EffectiveBuyTax>=0&&t.EffectiveBuyTax<100&&t.EffectiveSellTax>=0&&t.EffectiveSellTax<100;}

  // A pool seen empty does not need a quote every 30 seconds. It is asked again in each window, so a return of the liquidity is still seen.
  public static bool Due(ShadowStudy a,DateTime now){
   var x=a.Trace;if(x==null||!x.Light&&!x.Drained.HasValue)return true;
   return ShadowStudy.Horizons.Any(h=>now>=a.Started.AddMinutes(h)&&now<=a.Started.AddMinutes(h+Window(h))&&(!a.Quality.ContainsKey(K(h))||x.DrainReads>0&&!x.Drained.HasValue));
  }
  public static StudyTrace Begin(Token t,string reason,bool? cleared,bool light){
   var x=new StudyTrace{Gate=ObservationResearch.Category(reason),Cleared=cleared,Light=light,Score=t.Opportunity,Age=t.Age,MC=t.MC,StartVolume=t.Volume};if(Alerted(t)){x.AlertAt=DateTime.UtcNow;x.AlertWhy="na rejeição";}return x;
  }
  // The audit of a refused token may answer after the study began. It never changes what was known at the refusal: it is kept apart, with its time.
  public static bool Learn(ShadowStudy a,Token live,DateTime now){
   var x=a.Trace;if(x==null||!Mine(a,live))return false;
   if(Alerted(live)){if(x.AlertAt.HasValue)return false;x.AlertAt=now;x.AlertWhy="descoberto depois";return true;}
   if(a.Qty.HasValue||x.LateQty.HasValue||!Sellable(live)||!ObservationResearch.Positive(a.EntryLiq))return false;
   double net=PaperMath.Buy(a.Amount,a.Gas,a.Fee,a.Slip,live.EffectiveBuyTax,a.EntryLiq);if(!(net>0))return false;
   x.LateBuy=live.EffectiveBuyTax;x.LateSell=live.EffectiveSellTax;x.LateQty=net/a.Entry;x.LateAt=now;return true;
  }
  public static double? Net(ShadowStudy a,Token t){
   var x=a.Trace;double? qty=a.Qty??x.LateQty,tax=a.Qty.HasValue?a.SellTax:x.LateSell;if(!qty.HasValue||!tax.HasValue||!(t.Liquidity>0)||!(a.Amount>0))return null;
   return (PaperMath.Sell(qty.Value*t.Price.Value,a.Gas,a.Fee,a.Slip,tax,t.Liquidity,false)/a.Amount-1)*100;
  }
  // The result with no token tax at all. The real one can only be equal or lower, so it still tells something when the tax is unknown.
  static double Limit(ShadowStudy a,Token t,double gross){
   if(!(a.EntryLiq>0)||!(t.Liquidity>0)||!(a.Amount>0))return gross;double net=PaperMath.Buy(a.Amount,a.Gas,a.Fee,a.Slip,0,a.EntryLiq);if(!(net>0))return gross;
   return (PaperMath.Sell(net/a.Entry*t.Price.Value,a.Gas,a.Fee,a.Slip,0,t.Liquidity,false)/a.Amount-1)*100;
  }
  // When the pool was found empty, or null. At the end of a study two separate readings are enough, since no return was seen.
  public static DateTime? Gone(ShadowStudy a){var x=a.Trace;return x.Drained??(a.Complete&&x.DrainReads>=2&&x.Last.HasValue&&(x.Last.Value-x.DrainFirst.Value).TotalSeconds>=DrainSeconds?x.DrainFirst:null);}
  // Without the price for more than 90 s, or with the same answer repeated for as long, two readings above the target are not one sequence.
  static void Break(StudyTrace x,DateTime now){x.RunAt=x.FreeRun=null;if(x.TargetAt.HasValue&&!x.ConfirmedAt.HasValue&&!x.BrokenAt.HasValue)x.BrokenAt=now;}
  // One accepted answer about the same pair, in order of arrival. empty = the source answered and the pool has no liquidity. True = something was recorded.
  public static bool Note(ShadowStudy a,Token t,bool empty,DateTime now){
   var x=a.Trace;if(x==null||a.Complete||!Mine(a,t)||t.Seen<a.Started||x.Last.HasValue&&t.Seen<=x.Last||now-t.Seen>TimeSpan.FromSeconds(60)||t.Seen>a.Started.AddMinutes(125))return false;
   var seen=t.Seen;var before=x.Last??a.Started;double silence=(seen-before).TotalSeconds;x.LongestGap=Math.Max(x.LongestGap,silence);if(silence>GapSeconds){if(!x.GapAt.HasValue)x.GapAt=before;Break(x,seen);}x.Last=seen;x.Readings++;
   double? liq=empty?0:t.Liquidity;if(liq.HasValue)x.LowLiquidity=Math.Min(x.LowLiquidity??double.MaxValue,liq.Value);foreach(int h in ShadowStudy.Horizons)if(!x.Liquidity.ContainsKey(K(h))&&seen>=a.Started.AddMinutes(h)&&seen<=a.Started.AddMinutes(h+Window(h)))x.Liquidity[K(h)]=liq;
   if(a.EntryLiq>0&&liq<=a.EntryLiq*Empty){x.DrainReads++;if(!x.DrainFirst.HasValue)x.DrainFirst=seen;if(!x.Drained.HasValue&&x.DrainReads>=DrainReadings&&(seen-x.DrainFirst.Value).TotalSeconds>=DrainSeconds)x.Drained=x.DrainFirst;x.RunAt=null;return true;}
   // Between 1% and 10% an emptied pool stays emptied: only a real return of the liquidity undoes it.
   if(!x.Drained.HasValue||liq>=a.EntryLiq*Alive){x.DrainReads=0;x.DrainFirst=x.Drained=null;x.ByAbsence=false;}
   if(empty||!(t.Price>0)||!(a.Entry>0))return true;double gross=(t.Price.Value/a.Entry-1)*100;
   if(gross<=-99){if(!x.CrashAt.HasValue)x.CrashAt=seen;x.RunAt=null;return true;}if(gross>=900){if(!x.SpikeAt.HasValue)x.SpikeAt=seen;x.RunAt=null;return true;}
   string print=QuoteLedger.Print(t);bool same=print==x.Print;if(same)x.Repeats++;else{if(x.FreshAt.HasValue&&(seen-x.FreshAt.Value).TotalSeconds>GapSeconds)Break(x,seen);x.FreshAt=seen;}x.Print=print;
   if(!(t.Volume>0)||!(t.Buys+t.Sells>0)){x.RunAt=null;return true;}
   if(!x.PeakGross.HasValue||gross>x.PeakGross){x.PeakGross=gross;x.PeakAt=seen;x.PeakLiquidity=t.Liquidity;x.PeakNet=Net(a,t);}if(!x.LowGross.HasValue||gross<x.LowGross){x.LowGross=gross;x.LowAt=seen;}x.TopVolume=Math.Max(x.TopVolume??0,t.Volume.Value);
   double limit=Limit(a,t,gross);if(limit>=a.TP&&!x.UpAt.HasValue)x.UpAt=seen;if(limit<=-a.SL&&!x.DownAt.HasValue)x.DownAt=seen;if(!x.EndLimit.HasValue&&seen>=a.Started.AddMinutes(120))x.EndLimit=limit;
   if(!x.FreeNet.HasValue&&!x.Light&&a.EntryLiq>0){if(limit<=-a.SL||seen>=a.Started.AddMinutes(120))x.FreeNet=limit;else if(limit<a.TP)x.FreeRun=null;else if(!x.FreeRun.HasValue){x.FreeRun=seen;x.FreePrint=print;}else if(!same&&print!=x.FreePrint&&(seen-x.FreeRun.Value).TotalSeconds>=ConfirmSeconds)x.FreeNet=limit;}
   double? net=Net(a,t);if(net.HasValue)x.Priced=true;if(net<=-a.SL&&!x.StopAt.HasValue)x.StopAt=seen;
   if(net<=-a.SL)Settle(a,"stop",net.Value,seen);else if(seen>=a.Started.AddMinutes(120)&&net.HasValue&&!x.RunAt.HasValue)Settle(a,"prazo",net.Value,seen);
   if(!(net>=a.TP)){x.RunAt=null;return true;}
   if(!x.TargetAt.HasValue)x.TargetAt=seen;if(!x.RunAt.HasValue){x.RunAt=seen;x.RunPrint=print;}
   // The same answer again, or the first one back from another copy, is not a second quote.
   else if(!same&&print!=x.RunPrint&&!x.ConfirmedAt.HasValue&&(seen-x.RunAt.Value).TotalSeconds>=ConfirmSeconds){x.ConfirmedAt=seen;Settle(a,"alvo",net.Value,seen);}
   return true;
  }
  // One fixed strategy, the same for every refusal: everything is sold at the first stop, at the target once two quotes confirm it, or at the end of the two hours.
  // The result is the one of the quote that decided the exit, never the peak nor the limit itself. It needs the tax known at the refusal and a complete study.
  static void Settle(ShadowStudy a,string by,double net,DateTime at){var x=a.Trace;if(x.ResultBy!=null||x.Light||!a.Qty.HasValue)return;x.ResultBy=by;x.ResultNet=net;x.ResultAt=at;x.ResultGap=x.GapAt.HasValue;}
  // The source answered without this pair. Alone it says nothing; after an empty reading it goes on saying that the pool is gone.
  public static bool Absent(ShadowStudy a,DateTime now){
   var x=a.Trace;if(x==null||a.Complete||x.DrainReads==0||x.Drained.HasValue)return false;x.DrainReads++;
   if(x.DrainReads>=DrainReadings&&(now-x.DrainFirst.Value).TotalSeconds>=AbsentSeconds){x.Drained=x.DrainFirst;x.ByAbsence=true;}return true;
  }
  static string After(ShadowStudy a,DateTime? at){return Fmt.Age((at.Value-a.Started).TotalMinutes);}
  public static RejectionVerdict Judge(ShadowStudy a){
   var x=a.Trace;if(x==null)return new RejectionVerdict(RejectionKind.Inconclusive,"estudo de antes desta análise",true);
   if(x.AlertAt.HasValue)return new RejectionVerdict(RejectionKind.Security,"alerta crítico do contrato, "+x.AlertWhy);
   if(!a.Complete)return new RejectionVerdict(RejectionKind.Pending,"termina em até 125 min");
   bool priced=a.Qty.HasValue||x.LateQty.HasValue;Func<DateTime?,bool> hole=at=>x.GapAt.HasValue&&(!at.HasValue||x.GapAt<at);
   // While the tax is unknown, UpAt and DownAt come from the result without tax, which is a ceiling for the real one.
   DateTime? target=x.TargetAt;if((!priced||x.LateAt.HasValue&&x.UpAt<x.LateAt)&&x.UpAt.HasValue&&(!target.HasValue||x.UpAt<target))target=x.UpAt;
   var dry=Gone(a);if(dry.HasValue){
    string gone="pool esvaziado em "+After(a,dry)+(x.ByAbsence?", confirmado pela ausência do par":"");DateTime? high=target;if(x.SpikeAt.HasValue&&(!high.HasValue||x.SpikeAt<high))high=x.SpikeAt;
    if(high.HasValue&&high<dry)return new RejectionVerdict(RejectionKind.Security,"alta vista em "+After(a,high)+", "+gone,hole(high));
    return new RejectionVerdict(hole(dry)?RejectionKind.Probable:RejectionKind.Correct,gone+(hole(dry)?", com intervalo sem preço antes":""),hole(dry));
   }
   DateTime? wild=x.SpikeAt.HasValue&&!(x.CrashAt<x.SpikeAt)?x.SpikeAt:x.CrashAt;
   if(wild.HasValue)return new RejectionVerdict(RejectionKind.Extreme,(wild==x.SpikeAt?"alta":"queda")+" fora do limite em "+After(a,wild)+", sem pool vazio confirmado"+(target<wild?"; o alvo tinha aparecido em "+After(a,target):""));
   if(x.Readings==0)return new RejectionVerdict(RejectionKind.Missing,"nenhuma cotação do par depois da rejeição",true);
   var stop=priced?x.StopAt??x.DownAt:x.DownAt;
   if(target.HasValue&&!(stop<target)){
    if(target!=x.TargetAt)return new RejectionVerdict(RejectionKind.Missing,"a alta podia alcançar o alvo em "+After(a,target)+", sem imposto conhecido naquele momento",hole(target));
    var lacks=new List<string>();if(x.Cleared!=true)lacks.Add(x.Cleared.HasValue?"a segurança do contrato não estava aprovada":"a segurança na hora da rejeição é desconhecida");if(x.Gate!="Filtro estrategico")lacks.Add("a rejeição foi por "+(x.Gate??"motivo desconhecido").ToLowerInvariant());if(!a.Qty.HasValue)lacks.Add("imposto conhecido só depois");
    if(!x.ConfirmedAt.HasValue)lacks.Add("alvo sem confirmação por duas cotações seguidas");if(x.BrokenAt.HasValue)lacks.Add("faltou preço entre o alvo e a confirmação");if(stop.HasValue&&!(x.ConfirmedAt<=stop))lacks.Add("o stop veio antes da confirmação");if(x.DrainReads>0)lacks.Add("a última leitura mostrou o pool vazio");if(x.Light)lacks.Add("acompanhamento leve");else if(hole(target))lacks.Add("intervalo sem preço antes do alvo");
    return lacks.Count==0?new RejectionVerdict(RejectionKind.Executable,"alvo líquido em "+After(a,target)+", confirmado"):new RejectionVerdict(RejectionKind.Hypothetical,"alvo líquido em "+After(a,target)+"; "+string.Join(", ",lacks),hole(target)||x.BrokenAt.HasValue||x.Light);
   }
   if(hole(stop))return new RejectionVerdict(RejectionKind.Inconclusive,x.Light&&!stop.HasValue?"só os horizontes foram lidos, sem alvo nem stop":"intervalo de "+Fmt.Age(x.LongestGap/60)+" sem preço antes do desfecho",true);
   if(stop.HasValue)return new RejectionVerdict(RejectionKind.Correct,"stop em "+After(a,stop)+", antes de qualquer alvo");
   double? end,raw;a.Net.TryGetValue("120",out end);a.Raw.TryGetValue("120",out raw);
   if(raw<=0||end<=0||x.EndLimit<=0)return new RejectionVerdict(RejectionKind.Correct,"terminou as duas horas sem ganho");
   if(end>0)return new RejectionVerdict(RejectionKind.Hypothetical,"terminou com "+Fmt.Change(end)+" líquido, sem alcançar o alvo");
   return new RejectionVerdict(raw.HasValue?RejectionKind.Missing:RejectionKind.Inconclusive,raw.HasValue?"terminou em alta, sem imposto conhecido":"sem cotação útil no fim das duas horas",!raw.HasValue);
  }
 }
 // What stays of a finished study: one line in the file of rejections.
 public sealed class RejectionRecord {
  public string Id,CA,Pair,Dex,Symbol,Engine,Rules,Wallet,Reason,Gate,Experiment,Kind,Why;public bool Light,Partial,PricedAtStart;public bool? Cleared;public DateTime Started,Ended;
  public double? Score,Liquidity,Age,MC,Raw30,Raw120,Net30,Net120,Liquidity120,TargetMin,ConfirmedMin,StopMin,DrainedMin,AlertMin,SpikeMin,CrashMin,LongestGap;public int Readings;
  public string Config,Cohort;public Dictionary<string,string> By;
  public string Build,EntryViable,ExitViable,ResultBy;public double? Peak,PeakMin,Low,LowMin,PeakNet,PeakLiquidity,LowLiquidity,StartVolume,TopVolume,CostPct,ImpactPct,SlipPct,Result,ResultMin,Free;public bool ResultGap;
  public string Key{get{return ObservationResearch.Key(CA,Pair,Dex);}}
  public static RejectionRecord Of(ShadowStudy a,DateTime now){
   var x=a.Trace;var v=Rejections.Judge(a);Func<DateTime?,double?> min=d=>d.HasValue?(double?)Math.Round((d.Value-a.Started).TotalMinutes,2):null;Func<Dictionary<string,double?>,string,double?> at=(d,k)=>{double? n;return d.TryGetValue(k,out n)?n:null;};
   var r=new RejectionRecord{Id=a.Id,Build=x.Build,Config=x.Config,Cohort=x.Cohort,By=x.By,CA=a.Address,Pair=a.Pair,Dex=a.Dex,Symbol=a.Symbol,Engine=StudyRules.Version(a),Rules=x.Rules,Wallet=a.Profile,Reason=a.Reason,Gate=x.Gate,Experiment=a.Experiment??"",Kind=v.Kind.ToString(),Why=v.Why,Partial=v.Partial,Light=x.Light,Cleared=x.Cleared,PricedAtStart=a.Qty.HasValue,Started=a.Started,Ended=now,Score=x.Score,Liquidity=a.EntryLiq,Age=x.Age,MC=x.MC,
    Raw30=at(a.Raw,"30"),Raw120=at(a.Raw,"120"),Net30=at(a.Net,"30"),Net120=at(a.Net,"120"),Liquidity120=at(x.Liquidity,"120"),TargetMin=min(x.TargetAt),ConfirmedMin=min(x.ConfirmedAt),StopMin=min(x.StopAt),DrainedMin=min(Rejections.Gone(a)),AlertMin=min(x.AlertAt),SpikeMin=min(x.SpikeAt),CrashMin=min(x.CrashAt),LongestGap=x.LongestGap,Readings=x.Readings,
    Peak=x.PeakGross,PeakMin=min(x.PeakAt),Low=x.LowGross,LowMin=min(x.LowAt),PeakNet=x.PeakNet,PeakLiquidity=x.PeakLiquidity,LowLiquidity=x.LowLiquidity,StartVolume=x.StartVolume,TopVolume=x.TopVolume,Result=x.ResultNet,ResultMin=min(x.ResultAt),ResultBy=x.ResultBy,ResultGap=x.ResultGap};
   var dry=Rejections.Gone(a);if(x.ResultBy==null&&dry.HasValue&&a.Qty.HasValue&&!x.Light){r.Result=-100;r.ResultMin=min(dry);r.ResultBy="pool esvaziado";r.ResultGap=x.GapAt<dry;}r.Free=x.FreeNet??(dry.HasValue&&!x.Light?-100:(double?)null);
   // Costs of going in and out at the moment of the refusal, with the price still.
   if(a.Qty.HasValue&&a.EntryLiq>0&&a.Amount>0){var buy=CostSheet.Buy(a.Amount,a.Gas,a.Fee,a.Slip,a.BuyTax,a.EntryLiq);var sell=CostSheet.Sell(buy.Net,a.Gas,a.Fee,a.Slip,a.SellTax,a.EntryLiq,false);r.CostPct=(buy.Total()+sell.Total())/a.Amount*100;r.ImpactPct=(buy.Impact+sell.Impact)/a.Amount*100;r.SlipPct=(buy.Slip+sell.Slip)/a.Amount*100;}
   r.EntryViable=x.AlertAt.HasValue&&x.AlertWhy=="na rejeição"||x.Cleared==false&&x.Gate=="Risco"?"não":a.Qty.HasValue&&x.Cleared==true?"sim":"desconhecida";
   r.ExitViable=r.ResultBy=="pool esvaziado"||x.AlertAt.HasValue?"não":r.ResultBy!=null?"sim":"desconhecida";return r;
  }
  public const string Header="id,ca,par,dex,token,motor,regras,carteira,motivo,tipo_motivo,experimento,classificacao,explicacao,acompanhamento,parcial,seguranca_aprovada,imposto_na_rejeicao,inicio_utc,fim_utc,nota,liquidez_inicial,idade_min,mc,bruto_30m,liquido_30m,bruto_120m,liquido_120m,liquidez_120m,alvo_min,alvo_confirmado_min,stop_min,pool_esvaziado_min,alerta_min,maior_intervalo_s,leituras,alta_extrema_min,queda_extrema_min,build,filtro,filtro_de_seguranca,alta_maxima_pct,alta_maxima_min,queda_maxima_pct,queda_maxima_min,liquido_na_alta_maxima_pct,liquidez_na_alta_maxima,liquidez_minima,volume5m_inicial,volume5m_maior,entrada_viavel,saida_viavel,custo_ida_volta_pct,impacto_ida_volta_pct,desvio_ida_volta_pct,estrategia_fixa_pct,estrategia_fixa_saida,estrategia_fixa_min,estrategia_fixa_com_intervalo,estrategia_fixa_sem_imposto_pct,configuracao,coorte,carteiras_que_rejeitaram,estrategias_na_rejeicao";
  public RejectionKind Value{get{RejectionKind k;return Enum.TryParse(Kind,out k)?k:RejectionKind.Inconclusive;}}
  public object[] Cells(){return new object[]{Id,CA,Pair,Dex,Symbol,Engine,Rules,Wallet,Reason,Gate,Experiment,Rejections.Name(Value),Why,Light?"Leve":"Completo",Partial,Cleared.HasValue?(object)Cleared.Value:"desconhecida",PricedAtStart,Started,Ended,Score,Liquidity,Age,MC,Raw30,Net30,Raw120,Net120,Liquidity120,TargetMin,ConfirmedMin,StopMin,DrainedMin,AlertMin,LongestGap,Readings,SpikeMin,CrashMin,Build,Rejections.Filter(Reason),Rejections.Protects(Reason),Peak,PeakMin,Low,LowMin,PeakNet,PeakLiquidity,LowLiquidity,StartVolume,TopVolume,EntryViable,ExitViable,CostPct,ImpactPct,SlipPct,Result,ResultBy,ResultMin,ResultBy==null?(object)null:ResultGap,Free,Config,Cohort,By==null?null:string.Join(" | ",By.Keys),By==null?null:string.Join(" | ",By.Values.Select(v=>v==null?"outras condições":v==""?"nenhuma":v))};}
 }
 // The same pool may be studied many times. A summary counts each pool once, by its first complete study, or its first light one when there is no other.
 // Tokens with the same name are never joined: the key is the contract and the pool. A contract with two pools counts in both, so Contracts may be lower.
 public sealed class RejectionSummary {
  public RejectionRecord[] Pools=new RejectionRecord[0];public int Studies,Repeated,Uncovered,Running;
  public static RejectionSummary Of(IEnumerable<RejectionRecord> all,int uncovered,int running){
   var a=all.ToArray();var one=a.GroupBy(r=>r.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderBy(r=>r.Light).ThenBy(r=>r.Started).First()).ToArray();
   return new RejectionSummary{Pools=one,Studies=a.Length,Repeated=a.Length-one.Length,Uncovered=uncovered,Running=running};
  }
  public int Count(RejectionKind k,bool? light=null){return k==RejectionKind.Uncovered?light.HasValue?0:Uncovered:k==RejectionKind.Pending?light.HasValue?0:Running:Pools.Count(r=>r.Value==k&&(!light.HasValue||r.Light==light));}
  public int Contracts{get{return Pools.Select(r=>r.CA).Distinct(StringComparer.OrdinalIgnoreCase).Count();}}
  public int Total{get{return Pools.Length+Uncovered;}}
  public static readonly RejectionKind[] Order={RejectionKind.Correct,RejectionKind.Probable,RejectionKind.Security,RejectionKind.Executable,RejectionKind.Hypothetical,RejectionKind.Extreme,RejectionKind.Inconclusive,RejectionKind.Missing,RejectionKind.Uncovered};
 }
 // What each filter refused and what came later. A rise alone says nothing about a filter: the reading comes from the result of the fixed strategy, after costs.
 public sealed class FilterRow {
  public const int Enough=30;
  public string Name;public bool Protects;public int Pools,Settled,Lost,Executable,Security,Extreme,Measured,Wins;public double? Peak,PeakMin,Fall,Result;public Estimate Mean,Free;
  // Settled = pools with a known outcome. The frequency of missed opportunities is counted over them only.
  public double? LostPct{get{return Settled==0?(double?)null:100.0*Lost/Settled;}}
  public string Reading{get{
   if(Protects)return Lost>0?"Filtro de segurança: a alta posterior não é motivo para afrouxar":"Filtro de segurança";
   if(Measured<Enough&&Free.N>=Enough&&Free.High<0)return "Evitou perdas nesta amostra, mesmo sem contar o imposto do token";if(Measured<Enough&&Free.N>=Enough)return "Sem conclusão: o imposto era desconhecido na rejeição";
   if(Measured<Enough)return "Dados insuficientes: "+Measured+" de "+Enough+" resultados";
   if(Mean.Low>0)return "Merece investigação: os rejeitados deram resultado positivo na estratégia fixa";if(Mean.High<0)return "Evitou perdas nesta amostra";return "Sem diferença conclusiva";}}
  static Estimate Floor(Estimate e){if(e.Low<-100)e.Low=-100;return e;} // nobody loses more than was put in
  public static List<FilterRow> Of(IEnumerable<RejectionRecord> pools){
   return pools.GroupBy(r=>Rejections.Filter(r.Reason)).Select(g=>{var a=g.ToArray();Func<RejectionKind,int> n=k=>a.Count(r=>r.Value==k);var done=a.Where(r=>r.Result.HasValue).ToArray();
    var f=new FilterRow{Name=g.Key,Protects=a.Any(r=>Rejections.Protects(r.Reason)),Pools=a.Length,Lost=n(RejectionKind.Hypothetical)+n(RejectionKind.Executable),Executable=n(RejectionKind.Executable),Security=n(RejectionKind.Security),Extreme=n(RejectionKind.Extreme),Measured=done.Length,Wins=done.Count(r=>r.Result>0),Peak=ReportMath.Median(a.Where(r=>!r.Light).Select(r=>r.Peak)),PeakMin=ReportMath.Median(a.Where(r=>!r.Light).Select(r=>r.PeakMin)),Fall=ReportMath.Median(a.Where(r=>!r.Light).Select(r=>r.Low))};
    f.Settled=f.Lost+f.Security+n(RejectionKind.Correct)+n(RejectionKind.Probable);f.Mean=Sampling.Mean(done.Select(r=>new KeyValuePair<string,double>(r.CA,r.Result.Value)),95);f.Mean=Floor(f.Mean);f.Result=f.Mean.Value;f.Free=Floor(Sampling.Mean(a.Where(r=>r.Free.HasValue).Select(r=>new KeyValuePair<string,double>(r.CA,r.Free.Value)),95));return f;}).OrderByDescending(f=>f.Pools).ThenBy(f=>f.Name,StringComparer.Ordinal).ToList();
  }
 }
 public static class RejectionFile {
  public const int Keep=7;
  public static void Add(string path,RejectionRecord r){
   // A line cut by a power loss would swallow the next one.
   bool cut=false;if(File.Exists(path))using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))if(f.Length>0){f.Seek(-1,SeekOrigin.End);cut=f.ReadByte()!='\n';}
   File.AppendAllText(path,(cut?"\n":"")+new JavaScriptSerializer().Serialize(r)+"\n",new UTF8Encoding(false));
  }
  public static List<RejectionRecord> Read(string path,DateTime now,out int bad){
   var list=new List<RejectionRecord>();bad=0;if(!File.Exists(path))return list;var ser=new JavaScriptSerializer();int old=0;
   foreach(var line in File.ReadLines(path)){if(string.IsNullOrWhiteSpace(line))continue;RejectionRecord r=null;try{r=ser.Deserialize<RejectionRecord>(line);}catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}if(r==null||!PublicApi.IsAddress(r.CA)||r.Id==null)bad++;else if(now-r.Ended>TimeSpan.FromDays(Keep))old++;else list.Add(r);}
   // Every finished study is also in the diagnostic logs, so what leaves this file is not lost.
   if(old>0&&bad==0){string tmp=path+".tmp";File.WriteAllLines(tmp,list.Select(r=>ser.Serialize(r)),new UTF8Encoding(false));File.Replace(tmp,path,path+".bak");}
   return list;
  }
 }
}
