using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // ---- The parts of the reports that speak of one cohort of one network. Nothing here adds two networks or two cohorts.
 public static class PostSections {
  const string Line="\r\n";static string C(double? v){return Fmt.Change(v);}static string N(int n,string one,string many){return n+" "+(n==1?one:many);}
  public static string Funnel(int[] n){
   if(n[PostFunnel.Evaluated]==0)return "";return "Caminho dos tokens, um por dia em cada etapa: "+n[PostFunnel.Evaluated]+" avaliados, "+n[PostFunnel.Refused]+" recusados ao menos uma vez, "+n[PostFunnel.Eligible]+" elegíveis, "+N(n[PostFunnel.Bought],"compra","compras")+" e "+N(n[PostFunnel.Sales],"venda","vendas")+" (partes incluídas)."+Line+
    "Recusas por tipo, e um token pode ter mais de um: "+n[PostFunnel.Safety]+" por segurança, "+n[PostFunnel.Data]+" por dado desconhecido, "+n[PostFunnel.Market]+" por mercado, "+n[PostFunnel.Cost]+" por custo, "+n[PostFunnel.Portfolio]+" por limite da carteira."+Line;
  }
  public static string Reasons(PostFunnel f,string cohort){var r=f.Reasons(cohort,10);return r.Length==0?"":"Motivos mais comuns, em tokens por dia: "+string.Join("; ",r.Select(x=>Names.Human(x.Key)+" "+x.Value))+"."+Line;}
  // Strategy and version of the program. One group only is not a comparison.
  public static string By(PostCase[] closed,string title,Func<PostCase,string> of){
   var all=closed.GroupBy(c=>string.IsNullOrEmpty(of(c))?"não registrado":of(c)).OrderBy(g=>g.Key,StringComparer.Ordinal).ToArray();if(all.Length==0||all.Length==1&&all[0].Key=="não registrado")return "";
   return string.Concat(all.Select(g=>"  "+title+" "+Names.Label(g.Key)+": "+N(g.Count(),"operação","operações")+", "+Fmt.Signed(g.Sum(c=>c.Net.Value))+", "+g.Count(c=>c.Net>0)+" com ganho"+Line));
  }
  // Estimated = what the decision supposed for buying and selling at the same price. Simulated = what the two ends really took.
  public static string Costs(PostCase[] closed){
   var both=closed.Select(c=>{double? v;c.Entry.Traits.TryGetValue(TradeTraits.RoundTrip,out v);return new{E=v,S=c.Costs/c.Entry.Spent*100};}).Where(x=>x.E.HasValue&&x.S.HasValue).ToArray();if(closed.Length==0)return "";if(both.Length==0)return "Custo estimado e custo simulado: falta um dos dois em todas as operações."+Line;
   return "Custo de ida e volta, em "+both.Length+" de "+N(closed.Length,"operação","operações")+" com os dois números: estimado na decisão "+Fmt.Pct(PostPatterns.Median(both.Select(x=>x.E.Value)))+", simulado "+Fmt.Pct(PostPatterns.Median(both.Select(x=>x.S.Value)))+" do valor investido (medianas). O simulado muda com o preço da venda."+Line;
  }
  static string Span(int m){return m<60?m+" min":m/60+"h";}
  // The price after the sale and after the refusal, before any cost, with how many answers each row has.
  public static string Horizons(PostCase[] closed,PostRefusal[] no){
   var b=new StringBuilder("Preço depois, sem custos. Não é um resultado, e a amostra é só do que passou por aqui:").Append(Line);
   Action<string,PostTrail[],int[]> rows=(name,all,minutes)=>{if(all.Length==0)return;b.Append(name).Append(Line);foreach(int m in minutes){var known=all.Where(t=>t.At(m)!=null&&t.At(m).Change.HasValue).Select(t=>t.At(m).Change.Value).ToArray();int open=all.Count(t=>PostReview.Waits(t,m));
    b.Append("  ").Append(Span(m)).Append(": ").Append(N(known.Length,"conhecido","conhecidos")).Append(", ").Append(open).Append(" ainda na janela, ").Append(all.Length-known.Length-open).Append(" sem cotação").Append(known.Length==0?"":". Mediana "+C(PostPatterns.Median(known))+", "+known.Count(v=>v<-50)+" caíram mais de 50%").Append(Line);}};
   rows("Depois da venda:",closed.Where(c=>c.After!=null).Select(c=>c.After).ToArray(),PostCase.AfterMinutes);rows("Recusados com contrato aprovado:",no.Where(r=>r.Clean&&!r.Bought.HasValue).Select(r=>r.Trail).ToArray(),PostRefusal.AfterMinutes);rows("Recusados por segurança, dado desconhecido ou sem auditoria:",no.Where(r=>!r.Clean&&!r.Bought.HasValue).Select(r=>r.Trail).ToArray(),PostRefusal.AfterMinutes);return b.ToString();
  }
  public static string Drops(PostCase[] closed,PostRefusal[] no){
   var b=new StringBuilder();Action<string,DropState[]> row=(name,all)=>{if(all.Length==0)return;Func<DropState,int> n=s=>all.Count(x=>x==s);b.Append("Liquidez, ").Append(name).Append(": ").Append(n(DropState.Proven)).Append(" com pool vazio comprovado na rede, ").Append(n(DropState.Suspected)).Append(" com suspeita de retirada só pelas cotações, ").Append(n(DropState.Crash)).Append(" com queda de 90% do preço sem sinal de retirada, ").Append(n(DropState.None)).Append(" sem nada disso, ").Append(n(DropState.Unseen)).Append(" sem leitura.").Append(Line);};
   row("operações fechadas",closed.Select(c=>PostDrop.Of(c)).ToArray());row("recusados",no.Where(r=>!r.Bought.HasValue).Select(r=>PostDrop.Of(r)).ToArray());return b.ToString();
  }
  public static string Creators(PostCase[] cases,PostRefusal[] no){
   var all=cases.Select(c=>new{T=c.Address,E=c.Chain==Chains.Ethereum,K=c.Entry.Creator,D=PostDrop.Of(c)}).Concat(no.Select(r=>new{T=r.Address,E=r.Chain==Chains.Ethereum,K=r.First.Creator,D=PostDrop.Of(r)})).GroupBy(x=>x.T).Select(g=>new{K=g.Select(x=>x.K).FirstOrDefault(k=>!string.IsNullOrEmpty(k)),D=g.Max(x=>x.D),E=g.First().E}).ToArray();if(all.Length==0)return "";
   var many=all.Where(x=>x.K!=null).GroupBy(x=>x.K).Where(g=>g.Count()>1).ToArray();var tops=cases.Select(c=>c.Entry.Traits).Concat(no.Select(r=>r.First.Traits)).ToArray();Func<string,int> has=k=>tops.Count(t=>{double? v;return t.TryGetValue(k,out v)&&v.HasValue;});
   return "Criadores: conhecidos em "+all.Count(x=>x.K!=null)+" de "+N(all.Length,"token","tokens")+". "+(many.Length==0?"Nenhum criador com mais de um token.":N(many.Length,"criador tem","criadores têm")+" mais de um token, e "+many.Count(g=>g.Any(x=>x.D>=DropState.Suspected))+" deles com pool vazio ou suspeita de retirada. Tokens do mesmo criador valem uma prova só.")+(all.Any(x=>x.K!=null&&x.E)?" Na Ethereum o criador é o que a GoPlus declara, sem confirmação na rede.":"")+" Parte do criador conhecida em "+has(TradeTraits.Dev)+" e a das maiores carteiras em "+has(TradeTraits.Top)+" de "+N(tops.Length,"registro","registros")+"."+Line;
  }
  // The same minimums of the models of BNB Chain. Nothing is trained here.
  public static string Ready(PostCase[] closed){
   var live=closed.Where(c=>c.Entry.Origin==null).ToArray();var votes=live.GroupBy(c=>c.Independent).Select(g=>g.Average(c=>c.NetPct.Value)>0).ToArray();int win=votes.Count(v=>v),lose=votes.Length-win,days=live.Select(c=>c.Entry.At.Date).Distinct().Count();var miss=new List<string>();
   if(votes.Length<ModelTrainer.Wanted)miss.Add((ModelTrainer.Wanted-votes.Length)+" contratos independentes");if(days<ModelTrainer.WantedDays)miss.Add((ModelTrainer.WantedDays-days)+" dias diferentes");if(win<ModelTrainer.LeastToFit)miss.Add((ModelTrainer.LeastToFit-win)+" contratos com ganho");if(lose<ModelTrainer.LeastToFit)miss.Add((ModelTrainer.LeastToFit-lose)+" contratos sem ganho");
   return "Aprendizado desta rede e coorte: nenhum modelo foi treinado com estas operações. "+(miss.Count==0?"Os mínimos para estudar um modelo em Shadow foram alcançados. Treinar e aprovar continua sendo uma decisão sua.":"Amostra insuficiente para estudar um modelo. Faltam "+string.Join(", ",miss)+".")+Line;
  }
 }

 // ---- One table for each network, with one line for each opportunity, for future studies. What was known at the decision is apart from what was known later.
 public static class PostTable {
  public const string Version="AP1";static readonly int[] After={15,60,240,1440};
  static readonly string[] Traits={TradeTraits.Liquidity,TradeTraits.Volume,TradeTraits.Change,TradeTraits.Age,TradeTraits.Cap,TradeTraits.Buys,TradeTraits.Sells,TradeTraits.BuyShare,TradeTraits.Turnover,TradeTraits.Score,TradeTraits.Risk,TradeTraits.Narrative,TradeTraits.Top,TradeTraits.Dev,TradeTraits.Holders,TradeTraits.BuyTax,TradeTraits.SellTax,TradeTraits.RoundTrip,TradeTraits.Unknowns};
  // "depois_" = it did not exist at the decision, and no model may receive it as an entry. depois_sabido_utc = when the last of the answers was known.
  public static readonly string Columns="versao,rede,origem,tipo,coorte,build,estrategia,carteira,token,grupo_independente,decidido_utc,dex,contrato_aprovado,tipos_de_recusa,"+string.Join(",",Traits)+",depois_resultado_estado,depois_resultado_pct,depois_custos_pct,depois_maior_alta_pct,depois_maior_queda_pct,"+string.Join(",",After.SelectMany(m=>new[]{"depois_"+m+"min_estado","depois_"+m+"min_pct"}))+",depois_liquidez,depois_sabido_utc";
  static string State(PostTrail t,int m){if(t==null)return "aberto";var h=t.At(m);return h==null?t.Done?"indisponivel":"aberto":h.Change.HasValue?"conhecido":"indisponivel";}
  static string Drop(DropState d){return d==DropState.Proven?"pool_vazio_comprovado":d==DropState.Suspected?"retirada_suspeita":d==DropState.Crash?"preco_desabou":d==DropState.None?"sem_sinal":"sem_leitura";}
  static IEnumerable<object> Known(Dictionary<string,double?> t){return Traits.Select(k=>{double? v;t.TryGetValue(k,out v);return (object)v;});}
  static IEnumerable<object> Later(PostTrail t){return After.SelectMany(m=>new object[]{State(t,m),t==null||t.At(m)==null?null:(object)t.At(m).Change});}
  static DateTime? Last(PostTrail t){return t==null?null:t.Horizons.Where(h=>h.At.HasValue).Select(h=>h.At).DefaultIfEmpty(null).Max();}
  static string Group(string independent){return History.Hash(independent,16);}
  static string Dex(Dictionary<string,string> l,string dex){string v;return l!=null&&l.TryGetValue("dex",out v)?v:dex;}
  public static string Row(PostCase c){
   var e=c.Entry;var row=new List<object>{Version,c.Chain,e.Origin==null?"ao_vivo":"historico","comprado",e.Cohort,c.Build,e.Strategy,e.Wallet,c.Address,Group(c.Independent),e.DecidedAt??e.At,Dex(e.Labels,c.Dex),null,null};row.AddRange(Known(e.Traits));
   row.AddRange(new object[]{c.Closed.HasValue?"conhecido":"aberto",c.NetPct,c.Costs.HasValue&&c.Closed.HasValue?c.Costs/e.Spent*100:null,c.BestGross,c.WorstGross});row.AddRange(Later(c.After));row.Add(Drop(PostDrop.Of(c)));row.Add(Last(c.After)??c.Closed);return string.Join(",",row.Select(PostWriter.Cell));
  }
  public static string Row(PostRefusal r){
   var f=r.First;var row=new List<object>{Version,r.Chain,"ao_vivo",r.Bought.HasValue?"recusado_e_comprado_depois":"recusado",f.Cohort,r.Build,f.Strategy,f.Wallet,r.Address,Group(string.IsNullOrEmpty(f.Creator)?r.Chain+"|"+r.Address:r.Chain+"|criador|"+f.Creator),f.At,Dex(f.Labels,r.Dex),f.Audited.HasValue?f.Audited.Value?"sim":"nao":null,string.Join(" ",f.Reasons.Select(z=>z.Kind).Distinct().OrderBy(k=>k).Select(Kind))};row.AddRange(Known(f.Traits));
   row.AddRange(new object[]{"nao_se_aplica",null,null,r.Trail.HighPct,r.Trail.LowPct});row.AddRange(Later(r.Trail));row.Add(Drop(PostDrop.Of(r)));row.Add(Last(r.Trail));return string.Join(",",row.Select(PostWriter.Cell));
  }
  static string Kind(RefusalKind k){return k==RefusalKind.Safety?"seguranca":k==RefusalKind.Data?"dado_desconhecido":k==RefusalKind.Market?"mercado":k==RefusalKind.Cost?"custo":"carteira";}
  // Refuses a mixture: a file has the name of one network, and only it.
  public static void Write(string path,string chain,PostCase[] cases,PostRefusal[] refusals){
   if(cases.Any(c=>c.Chain!=chain)||refusals.Any(r=>r.Chain!=chain))throw new InvalidDataException("a tabela de uma rede não recebe outra");
   using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){w.NewLine="\r\n";w.WriteLine(Columns);foreach(var x in cases.Select(c=>new{T=c.Entry.At,R=Row(c)}).Concat(refusals.Select(r=>new{T=r.First.At,R=Row(r)})).OrderBy(x=>x.T))w.WriteLine(x.R);}
  }
 }

 // ---- The networks side by side, each with its newest cohort. There is no total: what is added here would mix wallets, rules and sizes.
 public static class PostCompare {
  public sealed class Side {public string Chain,Cohort;public int Found,Evaluated,Eligible,Bought,Closed,Contracts,Days,Wins,Known,Judged,Proven,Suspected;public double Hours;public double? Entry,NetPct,CostPct,HourPct;}
  public static Side Of(PostStore s){
   var cases=s.Cases(c=>c.Entry.Origin==null);var no=s.Refusals();var f=s.FunnelNow();var x=new Side{Chain=s.Chain,Hours=s.HoursNow().Values.Sum(v=>(double)v)/3600,Found=f.Sum("")[PostFunnel.Found]};
   x.Cohort=cases.Where(c=>c.Entry.Cohort!=PostBnb.Manual).Select(c=>new{K=c.Entry.Cohort,c.Entry.At}).Concat(no.Select(r=>new{K=r.First.Cohort,r.First.At})).OrderByDescending(y=>y.At).Select(y=>y.K).FirstOrDefault();if(x.Cohort==null)return x;
   var n=f.Sum(x.Cohort);x.Evaluated=n[PostFunnel.Evaluated];x.Eligible=n[PostFunnel.Eligible];var mine=cases.Where(c=>c.Entry.Cohort==x.Cohort).ToArray();x.Bought=mine.Length;var closed=mine.Where(c=>c.Closed.HasValue).ToArray();x.Closed=closed.Length;x.Contracts=closed.Select(c=>c.Independent).Distinct().Count();x.Days=closed.Select(c=>c.Entry.At.Date).Distinct().Count();x.Wins=closed.Count(c=>c.Net>0);
   x.Entry=PostPatterns.Median(mine.Select(c=>c.Entry.Spent));x.NetPct=PostPatterns.Median(closed.Select(c=>c.NetPct.Value));x.CostPct=PostPatterns.Median(closed.Where(c=>c.Costs.HasValue).Select(c=>c.Costs.Value/c.Entry.Spent*100));x.Judged=closed.Count(c=>PostReview.State(c)!=OutcomeState.Open);x.Known=closed.Count(c=>PostReview.State(c)==OutcomeState.Known);x.HourPct=PostPatterns.Median(closed.Where(c=>c.After!=null&&c.After.At(60)!=null&&c.After.At(60).Change.HasValue).Select(c=>c.After.At(60).Change.Value));
   x.Proven=closed.Count(c=>PostDrop.Of(c)==DropState.Proven);x.Suspected=closed.Count(c=>PostDrop.Of(c)==DropState.Suspected);return x;
  }
  static string C(double? v){return v.HasValue?Fmt.Change(v):"sem dado";}
  public static string Text(IEnumerable<PostStore> stores){
   var all=stores.Select(Of).ToArray();var b=new StringBuilder("COMPARAÇÃO ENTRE REDES\r\nOperações simuladas. Cada rede aparece com a sua coorte mais recente. Não existe soma das redes: carteiras, valores de entrada, regras e custos são diferentes.\r\n");
   foreach(var x in all){
    b.Append("\r\n").Append(Chains.Find(x.Chain).Name.ToUpperInvariant()).Append("\r\n").Append("  Coorte: ").Append(x.Cohort??"nada registrado ainda").Append("\r\n  Tempo observado: ").Append(Fmt.Span(TimeSpan.FromHours(x.Hours))).Append("\r\n  Tokens por dia, somados: ").Append(x.Found).Append(" encontrados, ").Append(x.Evaluated).Append(" avaliados, ").Append(x.Eligible).Append(" elegíveis\r\n");if(x.Cohort==null)continue;
    b.Append("  Compras: ").Append(x.Bought).Append(x.Entry.HasValue?", entrada mediana "+Fmt.Money(x.Entry):"").Append(". Fechadas: ").Append(x.Closed).Append(", ").Append(x.Contracts).Append(" contratos independentes em ").Append(x.Days).Append(x.Days==1?" dia":" dias").Append("\r\n");if(x.Closed==0)continue;
    b.Append("  Resultado líquido mediano: ").Append(C(x.NetPct)).Append(" da entrada, ").Append(x.Wins).Append(" com ganho. Custo mediano: ").Append(x.CostPct.HasValue?Fmt.Pct(x.CostPct):"sem dado").Append("\r\n  Preço 1h depois da venda: ").Append(C(x.HourPct)).Append(" de mediana, com resposta em ").Append(x.Known).Append(" de ").Append(x.Judged).Append(" saídas\r\n  Pool vazio comprovado: ").Append(x.Proven).Append(". Suspeita de retirada: ").Append(x.Suspected).Append("\r\n");
   }
   var few=all.Where(x=>x.Contracts<ModelTrainer.Wanted||x.Days<ModelTrainer.WantedDays).Select(x=>Chains.Find(x.Chain).Name).ToArray();b.Append("\r\n").Append(few.Length>0?"Ainda não dá para dizer qual rede é melhor. Falta amostra em: "+string.Join(", ",few)+". O mínimo é "+ModelTrainer.Wanted+" contratos independentes em "+ModelTrainer.WantedDays+" dias diferentes.":"As três redes têm a amostra mínima. Uma diferença só vale com intervalo de confiança e operações novas.").Append("\r\n");return b.ToString();
  }
 }
}
