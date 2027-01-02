using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // ---- What each simulated operation got right and wrong. The rules were written before any operation of these networks was seen, and changing one changes the version.
 // Everything here is looked at after the fact. Nothing goes back to a decision, and no text here says that another sale would have been possible.

 // What the quotes after the sale say about it. Missed = the price came back, but keeping the position would still be a loss.
 public enum ExitResult {Unknown,Neutral,AvoidedLoss,KeptGain,GaveUpGain,Missed}
 // One conclusion about one operation. Code never changes. Hit null = it cannot be known, and then it is not counted as "no".
 public sealed class PostFinding {public string Code,Name,Text;public Basis Nature;public bool? Hit;public bool Waiting;} // Waiting = it is not known because the time to answer did not end
 // The same conclusion in many operations. Of = the ones where it could be judged. Unknown = the ones where the datum does not exist. Waiting = the ones whose time did not end. Net = the result of the hits, in dollars.
 public sealed class PostTally {public string Code,Name;public int Hits,Of,Unknown,Waiting,Contracts;public double Net;public double? Rate{get{return Of>0?(double?)Hits*100/Of:null;}}}

 public static class PostReview {
  public const string Version="PO1";
  public const int Judged=60;                 // minutes after the sale that decide the verdict of the exit. 240 and 1440 are shown beside it
  public const double Points=10,LatePoints=5; // in points of what was spent
  public const double DriftPct=5,RisePct=20,LiquidityPct=30,RoundTripMost=10,HighCost=10;
  static string C(double? v){return Fmt.Change(v);}
  static string Join(IEnumerable<string> parts){string s=string.Join(", ",parts);return s.Length==0?s:char.ToUpper(s[0],CultureInfo.InvariantCulture)+s.Substring(1)+".";}

  // The result of the whole position if the last part had been kept until that moment. A pool that was seen empty gives nothing back.
  public static double? HeldAt(PostCase c,int minutes){
   var h=c.After==null?null:c.After.At(minutes);if(h==null||c.Exit==null||c.Exit.Drained)return null;if(h.Price.HasValue)return c.Held(h);
   return c.After.EmptyAt.HasValue&&c.After.EmptyAt<=c.After.From.AddMinutes(minutes+PostTrail.Late(minutes))?(double?)(c.Sales.Where(s=>s!=c.Exit).Sum(s=>s.Received)-c.Entry.Spent):null;
  }
  public static ExitResult Exit(PostCase c,int minutes=Judged){
   double? held=HeldAt(c,minutes);if(!held.HasValue)return ExitResult.Unknown;double diff=(held.Value-c.Net.Value)/c.Entry.Spent*100;
   return diff<=-Points?held<0?ExitResult.AvoidedLoss:ExitResult.KeptGain:diff>=Points?held>0?ExitResult.GaveUpGain:ExitResult.Missed:ExitResult.Neutral;
  }
  // Why there is no verdict: the hour after the sale did not end, or it ended without a quote.
  public static OutcomeState State(PostCase c,int minutes=Judged){return Exit(c,minutes)!=ExitResult.Unknown?OutcomeState.Known:Waits(c.After,minutes)?OutcomeState.Open:OutcomeState.Missing;}
  public static bool Waits(PostTrail t,int minutes){return t!=null&&!t.Done&&t.Minutes.Contains(minutes)&&t.At(minutes)==null;}
  public static string Name(OutcomeState s){return s==OutcomeState.Known?"conhecido":s==OutcomeState.Open?"ainda na janela":"sem cotação";}
  public static string Name(ExitResult r){switch(r){case ExitResult.AvoidedLoss:return "evitou prejuízo";case ExitResult.KeptGain:return "protegeu lucro";case ExitResult.GaveUpGain:return "sacrificou lucro";case ExitResult.Missed:return "vendeu antes de uma recuperação";case ExitResult.Neutral:return "não fez diferença";default:return "sem cotação";}}
  public static string Code(ExitResult r){switch(r){case ExitResult.AvoidedLoss:return "saida_evitou_prejuizo";case ExitResult.KeptGain:return "saida_protegeu_lucro";case ExitResult.GaveUpGain:return "saida_sacrificou_lucro";case ExitResult.Missed:return "saida_antes_da_recuperacao";default:return "saida_sem_diferenca";}}
  static readonly ExitResult[] Exits={ExitResult.AvoidedLoss,ExitResult.KeptGain,ExitResult.GaveUpGain,ExitResult.Missed,ExitResult.Neutral};
  // The highest and the lowest price while the position was open, against the price of the purchase. A price that never went below it is not a fall.
  public static string Rise(PostCase c){return c.BestGross<=0?"nenhuma":C(c.BestGross);}
  public static string Fall(PostCase c){return c.WorstGross>=0?"nenhuma":C(c.WorstGross);}
  static string Span(int minutes){return minutes<60?minutes+" min":minutes/60+"h";}

  // How much of the result the price lost between two moments cost, in points of what was spent. The same dollars would buy more tokens at the older price. The cost of the network is the same in both.
  public static double? DriftPoints(PostCase c,double? before){return c.Closed.HasValue&&before>0?(double?)(c.Sales.Sum(s=>s.Received-PostCase.Refund(s))*(c.Entry.Price/before.Value-1)/c.Entry.Spent*100):null;}

  // Everything that can be said about a closed operation. A conclusion that does not apply is left out; one that applies and has no data has Hit null.
  public static List<PostFinding> Of(PostCase c){
   var list=new List<PostFinding>();if(!c.Closed.HasValue)return list;Action<string,string,Basis,bool?,string> add=(k,n,b,hit,t)=>list.Add(new PostFinding{Code=k,Name=n,Nature=b,Hit=hit,Text=t});var e=c.Entry;double net=c.Net.Value,pct=c.NetPct.Value;bool loss=net<0;
   // The exit
   var exit=Exit(c);double? held=HeldAt(c,Judged);bool waiting=State(c)==OutcomeState.Open;
   string after=waiting?"Aguardando as cotações depois da venda.":c.Exit.Drained?"O pool acabou, e não havia o que manter.":"Sem cotação do mesmo mercado 1 hora depois da venda. O mercado pode ter saído do ar.";
   foreach(var x in Exits){add(Code(x),"Saída: "+Name(x),exit==ExitResult.Unknown?Basis.Missing:exit==x?Basis.Estimate:Basis.NoSign,exit==ExitResult.Unknown?(bool?)null:exit==x,exit==ExitResult.Unknown?after:"Mantida por mais 1 hora, a posição daria "+C(held/e.Spent*100)+" em vez de "+C(pct)+(c.After.EmptyAt.HasValue&&!c.After.At(Judged).Price.HasValue?", porque a liquidez acabou":"")+".");list[list.Count-1].Waiting=waiting;}
   // Gain given back while it was open
   if(c.BestNet.HasValue){double best=c.BestNet.Value/e.Spent*100;add("lucro_devolvido","Lucro devolvido",Basis.Fact,best>=Points&&net<=0,"O melhor resultado líquido visto foi "+C(best)+" e o final foi "+C(pct)+".");}else add("lucro_devolvido","Lucro devolvido",Basis.Missing,null,"O resultado durante a posição não foi registrado.");
   // Late entry
   double? late=DriftPoints(c,e.DecisionPrice),first=e.DiscoveryPrice>0?(double?)(e.Price/e.DiscoveryPrice.Value-1)*100:null;string found=first.HasValue?" Desde a descoberta o preço tinha mudado "+C(first)+", mas ali ainda não havia auditoria, então aquele preço não era uma compra possível.":"";
   if(!late.HasValue)add("entrada_atrasada","Entrada atrasada",Basis.Missing,null,"O preço da decisão não foi registrado."+found);
   else{bool decisive=net<=0&&net+late.Value*e.Spent/100>0;add("entrada_atrasada","Entrada atrasada",late>=LatePoints?Basis.Estimate:Basis.NoSign,late>=LatePoints,"Entre a decisão e a compra o preço mudou "+C((e.Price/e.DecisionPrice.Value-1)*100)+", o que vale "+Fmt.Pct(Math.Abs(late.Value))+" do valor investido"+(late<0?" a favor":" contra")+(late>=LatePoints&&decisive?", e é a diferença entre ganhar e perder":"")+"."+found);}
   if(loss){double? rise;e.Traits.TryGetValue(TradeTraits.Change,out rise);if(c.Readings<3)add("entrada_no_topo","Compra perto do topo",Basis.Missing,null,"Faltam cotações enquanto a posição esteve aberta.");else add("entrada_no_topo","Compra perto do topo",c.BestGross<5?Basis.Hypothesis:Basis.NoSign,c.BestGross<5,"A maior alta depois da compra foi "+C(c.BestGross)+(rise.HasValue?", e nos 5 min antes o preço tinha mudado "+C(rise):"")+".");}
   // Costs: arithmetic
   double? costs=c.Costs;if(!costs.HasValue)add("custo_inviabilizou","Custos inviabilizaram",Basis.Missing,null,"Falta uma parte dos custos, e custo com buraco não é custo menor.");
   else{double gross=net+costs.Value;add("custo_inviabilizou","Custos inviabilizaram",Basis.Fact,gross>0&&net<=0,"Antes dos custos: "+Fmt.Signed(gross)+". Custos: "+Fmt.Money(costs)+", "+Fmt.Pct(costs/e.Spent*100)+" do valor investido. Depois deles: "+Fmt.Signed(net)+".");}
   // Liquidity and the contract
   double? low=c.Exit.Drained?0:c.LowLiquidity.HasValue&&c.Exit.Liquidity.HasValue?Math.Min(c.LowLiquidity.Value,c.Exit.Liquidity.Value):c.LowLiquidity??c.Exit.Liquidity;
   if(!(e.Liquidity>0)||!low.HasValue)add("liquidez_caiu","Liquidez caiu",Basis.Missing,null,"Sem a liquidez da compra ou da posição.");else{double fall=(low.Value/e.Liquidity.Value-1)*100;add("liquidez_caiu","Liquidez caiu",Basis.Fact,fall<=-LiquidityPct,"A menor liquidez vista foi "+Fmt.Usd(low)+", "+C(fall)+" em relação à compra. A queda do preço também reduz esse valor.");}
   var gone=PostDrop.Of(c);if(gone>DropState.None)add(gone==DropState.Proven?"pool_vazio_comprovado":gone==DropState.Suspected?"retirada_suspeita":"preco_desabou",gone==DropState.Proven?"Pool vazio, comprovado":gone==DropState.Suspected?"Suspeita de retirada de liquidez":"Preço desabou",gone==DropState.Proven?Basis.Fact:gone==DropState.Suspected?Basis.Hypothesis:Basis.Fact,true,
    gone==DropState.Proven?"A leitura da rede mostrou o pool sem nada. Isso prova que a liquidez acabou, e não prova quem tirou nem a intenção.":gone==DropState.Suspected?"Em duas cotações seguidas a liquidez ficou em 10% ou menos da inicial, bem abaixo do que a queda do preço explica. A rede não confirmou.":"Em duas cotações seguidas o preço ficou 90% ou mais abaixo, sem sinal de que a liquidez foi retirada.");
   if(c.Alerts.Count>0)add("alerta_durante","Alerta do contrato durante a posição",Basis.Fact,true,Join(c.Alerts.Select(a=>Names.Human(a))));
   return list;
  }

  // ---- Warnings that were already known at the purchase. True = present, null = unknown. earlier = the other operations of the same network.
  public static readonly string[] WarningCodes={"dado_desconhecido","ida_e_volta_cara","preco_correu","alta_recente","maioria_vendendo","token_ja_perdeu","criador_ja_perdeu","recusado_por_seguranca"};
  public static string Warning(string code){switch(code){case "dado_desconhecido":return "Havia dado desconhecido na compra";case "ida_e_volta_cara":return "Comprar e vender custaria "+RoundTripMost+"% ou mais";case "preco_correu":return "Preço subiu "+DriftPct+"% ou mais entre a decisão e a compra";case "alta_recente":return "Alta de "+RisePct+"% ou mais nos 5 min anteriores";
   case "maioria_vendendo":return "Mais vendas que compras nos 5 min anteriores";case "token_ja_perdeu":return "O mesmo token já tinha dado prejuízo";case "criador_ja_perdeu":return "Outro token do mesmo criador já tinha dado prejuízo";case "recusado_por_seguranca":return "Foi recusado por segurança nas 24h anteriores";default:return MainForm.Title(code);}}
  public static Dictionary<string,bool?> Warnings(PostCase c,IEnumerable<PostCase> earlier,IEnumerable<PostRefusal> refused){
   var e=c.Entry;Func<string,double?> t=k=>{double? v;return e.Traits.TryGetValue(k,out v)?v:null;};Func<double?,Func<double,bool>,bool?> when=(v,f)=>v.HasValue?(bool?)f(v.Value):null;var before=earlier.Where(x=>x.Id!=c.Id&&x.Chain==c.Chain&&x.Closed.HasValue&&x.Closed<=e.At&&x.Net<0).ToArray();
   var r=new Dictionary<string,bool?>(StringComparer.Ordinal);r["dado_desconhecido"]=when(t(TradeTraits.Unknowns),v=>v>0);r["ida_e_volta_cara"]=when(t(TradeTraits.RoundTrip),v=>v>=RoundTripMost);r["preco_correu"]=e.DecisionPrice>0?(bool?)(e.Price/e.DecisionPrice.Value-1>=DriftPct/100):null;r["alta_recente"]=when(t(TradeTraits.Change),v=>v>=RisePct);r["maioria_vendendo"]=when(t(TradeTraits.BuyShare),v=>v<50);
   r["token_ja_perdeu"]=before.Any(x=>x.Address==c.Address);r["criador_ja_perdeu"]=string.IsNullOrEmpty(e.Creator)?(bool?)null:before.Any(x=>x.Address!=c.Address&&x.Entry.Creator==e.Creator);
   r["recusado_por_seguranca"]=refused.Any(x=>x.Chain==c.Chain&&x.Address==c.Address&&x.First.At<e.At&&(e.At-x.LastAt).TotalHours<24&&x.First.Reasons.Any(z=>z.Kind==RefusalKind.Safety));return r;
  }

  // ---- Many operations
  public static List<PostTally> Tally(IEnumerable<PostCase> cases){
   var all=cases.Where(c=>c.Closed.HasValue).SelectMany(c=>Of(c).Select(f=>new{Case=c,F=f})).GroupBy(x=>x.F.Code);
   return all.Select(g=>new PostTally{Code=g.Key,Name=g.First().F.Name,Hits=g.Count(x=>x.F.Hit==true),Of=g.Count(x=>x.F.Hit.HasValue),Unknown=g.Count(x=>!x.F.Hit.HasValue&&!x.F.Waiting),Waiting=g.Count(x=>x.F.Waiting),Net=g.Where(x=>x.F.Hit==true).Sum(x=>x.Case.Net.Value),Contracts=g.Where(x=>x.F.Hit==true).Select(x=>x.Case.Independent).Distinct().Count()}).ToList();
  }
  // Behaviour after the sale, in one line. A hole says that it is a hole.
  public static string After(PostCase c){
   if(c.After==null)return "";if(!(c.After.Base>0))return "sem preço de referência";var parts=c.After.Minutes.Select(m=>{var h=c.After.At(m);return h==null?null:Span(m)+" "+(h.Change.HasValue?C(h.Change):"sem cotação");}).Where(x=>x!=null).ToList();if(parts.Count==0)return c.After.Done?"sem cotação":"aguardando";
   if(c.After.HighPct>0)parts.Add("maior preço confirmado "+C(c.After.HighPct));if(c.After.EmptyAt.HasValue)parts.Add("liquidez zerada em "+(int)(c.After.EmptyAt.Value-c.After.From).TotalMinutes+" min");return string.Join(", ",parts);
  }
 }

 // Of the losses that had a warning, how many there were, and how many gains had the same warning. Blocked = the result of all of them: negative means that not buying would have been better.
 public sealed class PostAvoidable {public string Code,Name;public int Losses,Wins,Unknown,Contracts;public double Lost,Won;public double Blocked{get{return Lost+Won;}}}
 // A characteristic seen in the winners and in the losers. One contract, or one creator, is one vote. Confirmed = passed the test with the correction for all the characteristics that were tried together.
 public sealed class PostPattern {
  public string Code,Name,Text;public int Winners,Losers,HitWinners,HitLosers,Unknown;public double? MedianWin,MedianLose,Cut,P,Adjusted;public bool Enough,Confirmed;
  public double? WinShare{get{return Winners>0?(double?)HitWinners*100/Winners:null;}}public double? LoseShare{get{return Losers>0?(double?)HitLosers*100/Losers:null;}}
 }
 // What happened to a refused token. The rise is hypothetical: nobody bought.
 public enum RefusedResult {Unknown,Fell,Flat,Rose}
 public sealed class PostRule {public string Code,Name;public RefusalKind Kind;public int Tokens,Rose,Fell,Flat,Unknown,Waiting,Bought;}

 public static class PostPatterns {
  public const int Least=10;public const double Alpha=.05,RoseNet=20,FellPct=20,KeptLiquidity=.5;
  public static List<PostAvoidable> Avoidable(PostCase[] cases,PostCase[] earlier,PostRefusal[] refused,out int losses,out int warned){
   var rows=PostReview.WarningCodes.Select(k=>new PostAvoidable{Code=k,Name=PostReview.Warning(k)}).ToList();losses=warned=0;var seen=rows.ToDictionary(r=>r.Code,r=>new HashSet<string>());
   foreach(var c in cases.Where(c=>c.Closed.HasValue)){var w=PostReview.Warnings(c,earlier,refused);bool loss=c.Net<0;if(loss){losses++;if(w.Values.Any(v=>v==true))warned++;}foreach(var r in rows){var hit=w[r.Code];if(!hit.HasValue){r.Unknown++;continue;}if(!hit.Value)continue;seen[r.Code].Add(c.Independent);if(loss){r.Losses++;r.Lost+=c.Net.Value;}else{r.Wins++;r.Won+=c.Net.Value;}}}
   foreach(var r in rows)r.Contracts=seen[r.Code].Count;return rows;
  }

  // Exact test of Fisher, both sides, for the table a b / c d.
  internal static double Fisher(int a,int b,int c,int d){
   int r1=a+b,r2=c+d,c1=a+c,n=r1+r2;if(n==0)return 1;var f=new double[n+1];for(int i=0;i<=n;i++)f[i]=i<2?0:f[i-1]+Math.Log(i);
   Func<int,double> p=x=>Math.Exp(f[r1]+f[r2]+f[c1]+f[n-c1]-f[n]-f[x]-f[r1-x]-f[c1-x]-f[r2-c1+x]);double seen=p(a),sum=0;for(int x=Math.Max(0,c1-r2);x<=Math.Min(r1,c1);x++){double q=p(x);if(q<=seen*(1+1e-9))sum+=q;}return Math.Min(1,sum);
  }
  internal static double? Median(IEnumerable<double> v){var a=v.OrderBy(x=>x).ToArray();return a.Length==0?(double?)null:a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2;}

  // One row for each characteristic with values. The groups are cut at the median of everything together, never at the point that gives the best result.
  public static List<PostPattern> Of(IEnumerable<PostCase> cases){
   var votes=cases.Where(c=>c.Closed.HasValue).GroupBy(c=>c.Independent).Select(g=>new{Win=g.Average(c=>c.NetPct.Value)>0,E=g.OrderBy(c=>c.Entry.At).First().Entry}).ToArray();int win=votes.Count(v=>v.Win),lose=votes.Length-win;var rows=new List<PostPattern>();if(votes.Length==0)return rows;bool enough=win>=Least&&lose>=Least;
   foreach(string k in votes.SelectMany(v=>v.E.Traits.Keys).Distinct().OrderBy(k=>k,StringComparer.Ordinal)){
    var with=votes.Select(v=>{double? x;v.E.Traits.TryGetValue(k,out x);return new{v.Win,X=x};}).Where(v=>v.X.HasValue).ToArray();if(with.Length==0)continue;double cut=Median(with.Select(v=>v.X.Value)).Value;var r=new PostPattern{Code="caracteristica_"+k,Name=TradeTraits.Name(k),Unknown=votes.Length-with.Length,Cut=cut,Winners=with.Count(v=>v.Win),Losers=with.Count(v=>!v.Win),MedianWin=Median(with.Where(v=>v.Win).Select(v=>v.X.Value)),MedianLose=Median(with.Where(v=>!v.Win).Select(v=>v.X.Value))};
    if(with.All(v=>v.X>=cut)&&with.All(v=>v.X<=cut))continue;r.HitWinners=with.Count(v=>v.Win&&v.X>cut);r.HitLosers=with.Count(v=>!v.Win&&v.X>cut);Test(r);rows.Add(r);
   }
   foreach(string k in votes.SelectMany(v=>v.E.Labels.Keys).Distinct().OrderBy(k=>k,StringComparer.Ordinal))foreach(var g in votes.Where(v=>{string x;return v.E.Labels.TryGetValue(k,out x)&&!string.IsNullOrEmpty(x);}).GroupBy(v=>v.E.Labels[k]).Where(g=>g.Count()>=5).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal).Take(6)){
    string key=k;var known=votes.Where(v=>{string x;return v.E.Labels.TryGetValue(key,out x)&&!string.IsNullOrEmpty(x);}).ToArray();if(known.Length==g.Count())continue;
    var r=new PostPattern{Code="grupo_"+k+"="+g.Key,Name=MainForm.Title(k)+": "+Names.Label(g.Key),Unknown=votes.Length-known.Length,Winners=known.Count(v=>v.Win),Losers=known.Count(v=>!v.Win),HitWinners=g.Count(v=>v.Win),HitLosers=g.Count(v=>!v.Win)};Test(r);rows.Add(r);
   }
   // Holm: the more characteristics are tried, the stronger the sign of each one has to be.
   var tried=rows.Where(r=>r.Enough).OrderBy(r=>r.P).ToArray();double most=0;for(int i=0;i<tried.Length;i++){most=Math.Max(most,Math.Min(1,tried[i].P.Value*(tried.Length-i)));tried[i].Adjusted=most;tried[i].Confirmed=most<Alpha;}
   foreach(var r in rows)r.Text=Say(r);return rows.OrderByDescending(r=>r.Confirmed).ThenBy(r=>r.Adjusted??2).ThenBy(r=>r.P).ThenBy(r=>r.Code,StringComparer.Ordinal).ToList();
  }
  static void Test(PostPattern r){r.Enough=r.Winners>=Least&&r.Losers>=Least;r.P=Fisher(r.HitWinners,r.Winners-r.HitWinners,r.HitLosers,r.Losers-r.HitLosers);}
  static string Say(PostPattern r){
   string what=r.Cut.HasValue?"mediana de "+Number(r.MedianWin)+" nas vencedoras e "+Number(r.MedianLose)+" nas perdedoras":r.HitWinners+" de "+r.Winners+" vencedoras e "+r.HitLosers+" de "+r.Losers+" perdedoras";
   return what+(r.Confirmed?". Diferença com sinal estatístico nesta amostra. Ainda precisa se repetir em operações novas":r.Enough?". Sem diferença que resista à correção":". Amostra insuficiente, falta: "+Math.Max(0,Least-r.Winners)+" para vencedoras e "+Math.Max(0,Least-r.Losers)+" para perdedoras, contando contratos independentes")+(r.Unknown>0?". Desconhecida em "+r.Unknown:"")+".";
  }
  internal static string Number(double? v){return !Fmt.Known(v)?Fmt.None:Math.Abs(v.Value)>=1000?Fmt.Count(v):v.Value.ToString(Math.Abs(v.Value)>=100?"0":"0.##",CultureInfo.InvariantCulture);}

  // ---- What was refused
  // Net = what buying at the refusal and selling at that quote would give, with the cost that was known then.
  public static double? RefusedNet(PostRefusal r,int minutes){var h=r.Trail.At(minutes);return h==null||!h.Change.HasValue||!r.First.RoundTripPct.HasValue?(double?)null:((1+h.Change.Value/100)*(1-Math.Min(100,r.First.RoundTripPct.Value)/100)-1)*100;}
  public static RefusedResult Judge(PostRefusal r,int minutes=PostReview.Judged){
   var h=r.Trail.At(minutes);if(h==null)return RefusedResult.Unknown;if(!h.Change.HasValue)return r.Trail.EmptyAt.HasValue&&r.Trail.EmptyAt<=r.Trail.From.AddMinutes(minutes+PostTrail.Late(minutes))?RefusedResult.Fell:RefusedResult.Unknown;
   if(h.Change<=-FellPct)return RefusedResult.Fell;double? net=RefusedNet(r,minutes);if(!net.HasValue)return h.Change<RoseNet?RefusedResult.Flat:RefusedResult.Unknown;if(net<RoseNet)return RefusedResult.Flat;
   // A price that nobody could sell at is not a rise.
   if(!h.Liquidity.HasValue||!(r.Trail.BaseLiquidity>0))return RefusedResult.Unknown;return h.Liquidity>=r.Trail.BaseLiquidity*KeptLiquidity?RefusedResult.Rose:RefusedResult.Flat;
  }
  public static string Name(RefusedResult r){return r==RefusedResult.Rose?"subiu":r==RefusedResult.Fell?"caiu":r==RefusedResult.Flat?"não compensaria":"sem cotação";}
  public static OutcomeState State(PostRefusal r,int minutes=PostReview.Judged){return Judge(r,minutes)!=RefusedResult.Unknown?OutcomeState.Known:PostReview.Waits(r.Trail,minutes)?OutcomeState.Open:OutcomeState.Missing;}
  // By rule, one vote for each token. A token refused by two rules counts in both, and taking away only one of them would still not buy it.
  public static List<PostRule> Rules(IEnumerable<PostRefusal> refusals,int minutes=PostReview.Judged){
   var rows=new Dictionary<string,PostRule>(StringComparer.Ordinal);foreach(var g in refusals.SelectMany(r=>r.First.Reasons.GroupBy(z=>z.Key).Select(z=>new{R=r,Z=z.First(),K=z.Key})).GroupBy(x=>x.K+"\n"+x.R.Address).Select(g=>g.OrderBy(x=>x.R.First.At).First())){
    PostRule p;if(!rows.TryGetValue(g.K,out p))rows[g.K]=p=new PostRule{Code=g.K,Name=Names.Human(g.Z.Code??g.K),Kind=g.Z.Kind};if(g.R.Bought.HasValue){p.Bought++;continue;}p.Tokens++;var j=Judge(g.R,minutes);if(j==RefusedResult.Rose)p.Rose++;else if(j==RefusedResult.Fell)p.Fell++;else if(j==RefusedResult.Flat)p.Flat++;else if(State(g.R,minutes)==OutcomeState.Open)p.Waiting++;else p.Unknown++;}
   return rows.Values.OrderByDescending(p=>p.Tokens).ThenBy(p=>p.Code,StringComparer.Ordinal).ToList();
  }
  // Could the rise be called an opportunity? Only when the contract was approved, and the token was never bought.
  public static bool Missed(PostRefusal r,int minutes=PostReview.Judged){return r.Clean&&!r.Bought.HasValue&&Judge(r,minutes)==RefusedResult.Rose;}
 }
}
