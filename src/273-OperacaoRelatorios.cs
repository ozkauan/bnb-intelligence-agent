using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BNBIntelligence {
 // ---- The reports of 1, 6, 12 and 24 hours and the accumulated one, for each network and, inside it, for each cohort. Results of two cohorts are never added together.
 public sealed class PostWindow {
  public string Name;public int Hours;public DateTime From,To; // UTC. The borders are the full hours of the clock of the computer
  public static readonly int[] Sizes={1,6,12,24};public const int BackHours=24,WaitSeconds=90;
  static DateTime Utc(DateTime local,TimeZoneInfo zone){local=DateTime.SpecifyKind(local,DateTimeKind.Unspecified);while(zone.IsInvalidTime(local))local=local.AddMinutes(30);return TimeZoneInfo.ConvertTimeToUtc(local,zone);}
  // The windows that ended after the last report of each size. The program that was closed makes the ones of the last day, and the older ones stay without a report.
  public static List<PostWindow> Ended(DateTime now,TimeZoneInfo zone,Func<string,DateTime?> last){
   var list=new List<PostWindow>();var local=TimeZoneInfo.ConvertTimeFromUtc(now.AddSeconds(-WaitSeconds),zone);
   foreach(int h in Sizes){string name=h+"h";var done=last(name);var end=local.Date.AddHours(local.Hour/h*h);for(int i=0;i<=BackHours/h;i++){var to=Utc(end.AddHours(-i*h),zone);if(done.HasValue&&to<=done||to<now.AddHours(-BackHours-1))break;var from=Utc(end.AddHours(-(i+1)*h),zone);if(to<=from||to>now.AddSeconds(-WaitSeconds))continue;list.Add(new PostWindow{Name=name,Hours=h,From=from,To=to});}} // The day the clock changes: the hour that does not exist has no window, and the repeated one waits until it really ends
   return list.OrderBy(w=>w.To).ThenBy(w=>w.Hours).ToList();
  }
  public PostWindow Previous{get{return new PostWindow{Name=Name,Hours=Hours,From=From-(To-From),To=From};}}
  public bool Has(DateTime? t){return t.HasValue&&t>=From&&t<To;}
 }

 // The numbers of one cohort in one period. What was judged in the period counts when the answer arrived, so nothing is changed after it was written.
 public sealed class PostNumbers {
  public PostCase[] Opened,Closed,Judged,Isolated,Waiting;public PostRefusal[] Refused,Answered,WaitingRefused; // Waiting = at the end of the period the hour after the sale, or after the refusal, had not ended
  public double Net{get{return Closed.Sum(c=>c.Net.Value);}}public int Wins{get{return Closed.Count(c=>c.Net>0);}}public double? Costs{get{return Closed.Length>0&&Closed.All(c=>c.Costs.HasValue)?(double?)Closed.Sum(c=>c.Costs.Value):null;}}
  static DateTime? Known(PostTrail t,DateTime from){var h=t==null?null:t.At(PostReview.Judged);return h==null?(DateTime?)null:h.At??from.AddMinutes(PostReview.Judged+PostTrail.Late(PostReview.Judged));}
  public static PostNumbers Of(PostCase[] cases,PostRefusal[] refusals,string cohort,PostWindow w){
   var mine=cases.Where(c=>c.Entry.Cohort==cohort).ToArray();var no=refusals.Where(r=>r.First.Cohort==cohort).ToArray();
   Func<PostTrail,DateTime,bool> waits=(t,from)=>{if(t==null||from>=w.To)return false;var k=Known(t,from);return k.HasValue?k>=w.To:!t.Done;};
   return new PostNumbers{Waiting=mine.Where(c=>c.Closed.HasValue&&waits(c.After,c.Closed.Value)).ToArray(),WaitingRefused=no.Where(r=>!r.Bought.HasValue&&waits(r.Trail,r.First.At)).ToArray(),Opened=mine.Where(c=>w.Has(c.Entry.At)).ToArray(),Closed=mine.Where(c=>w.Has(c.Closed)).ToArray(),Isolated=mine.Where(c=>c.IsolatedAt<w.To&&(!c.Closed.HasValue||c.Closed>=w.To)).ToArray(),Judged=mine.Where(c=>c.Closed.HasValue&&w.Has(Known(c.After,c.Closed.Value))).ToArray(),Refused=no.Where(r=>w.Has(r.First.At)).ToArray(),Answered=no.Where(r=>w.Has(Known(r.Trail,r.First.At))).ToArray()};
  }
  public bool Empty{get{return Opened.Length+Closed.Length+Judged.Length+Isolated.Length+Refused.Length+Answered.Length==0;}}
 }

 public static class PostWriter {
  public const int FewClosed=20,Shown=40;const string Line="\r\n";
  const string Key="Como ler: o resultado de uma operação fechada é conhecido. \"Ainda na janela\" quer dizer que o prazo não terminou. \"Sem cotação\" quer dizer que terminou e o dado não existe. O que teria acontecido mantendo a posição, ou comprando um rejeitado, é cenário alternativo: ninguém executou."+Line;
  static string C(double? v){return Fmt.Change(v);}
  static string When(DateTime utc,TimeZoneInfo zone,bool day=true){return TimeZoneInfo.ConvertTimeFromUtc(utc,zone).ToString(day?"dd/MM/yyyy HH:mm":"HH:mm",CultureInfo.InvariantCulture);}
  static string N(int n,string one,string many){return n+" "+(n==1?one:many);}
  static string Chain(string id){var c=Chains.Find(id);return c==null?id:c.Name;}
  // Seconds in which the network was seen, out of all the seconds of the period.
  public static double Seen(Dictionary<string,int> hours,DateTime from,DateTime to){double all=(to-from).TotalSeconds,sum=0;if(all<=0)return 0;for(var h=from.Date.AddHours(from.Hour);h<to;h=h.AddHours(1)){int s;hours.TryGetValue(h.ToString("yyyyMMddHH",CultureInfo.InvariantCulture),out s);double part=(Math.Min(h.AddHours(1).Ticks,to.Ticks)-Math.Max(h.Ticks,from.Ticks))/(double)TimeSpan.TicksPerSecond;sum+=Math.Min(s,part);}return Math.Min(100,sum/all*100);}

  public static string One(PostCase c,TimeZoneInfo zone){
   var b=new StringBuilder();var e=c.Entry;b.Append("- ").Append(string.IsNullOrEmpty(e.Symbol)?Fmt.Short(c.Address):e.Symbol).Append(" (").Append(Names.Label(e.Wallet)).Append("), ").Append(Fmt.Short(c.Address)).Append(Line);
   b.Append("  Compra ").Append(When(e.At,zone)).Append(" a ").Append(Fmt.Price(e.Price)).Append(", ").Append(Fmt.Money(e.Spent)).Append(". Motivo: ").Append(string.IsNullOrEmpty(e.Reason)?"não registrado":Names.Human(e.Reason)).Append(Line);
   foreach(var s in c.Sales)b.Append("  Venda ").Append(When(s.At,zone)).Append(" a ").Append(s.Price>0?Fmt.Price(s.Price):Fmt.None).Append(s.Final?"":" (parte)").Append(". Motivo: ").Append(string.IsNullOrEmpty(s.Reason)?"não registrado":Names.Human(s.Reason)).Append(Line);
   if(c.Closed.HasValue){
    b.Append("  Resultado líquido ").Append(Fmt.Signed(c.Net)).Append(" (").Append(C(c.NetPct)).Append("), em ").Append(Fmt.Age(c.Minutes)).Append(". Custos ").Append(Fmt.Money(c.Costs)).Append(Line);
    b.Append("  Durante a posição: maior alta ").Append(PostReview.Rise(c)).Append(", maior queda ").Append(PostReview.Fall(c)).Append(", ").Append(N(c.Readings,"cotação","cotações")).Append(Line).Append("  Depois da venda: ").Append(PostReview.After(c)).Append(Line);
    foreach(var f in PostReview.Of(c).Where(f=>f.Hit==true))b.Append("  > ").Append(f.Name).Append(" [").Append(Finding.Label(f.Nature).ToLowerInvariant()).Append("]. ").Append(f.Text).Append(Line);
   }else b.Append(c.IsolatedAt.HasValue?"  Ainda aberta, e isolada por falta de preço. Maior alta ":"  Ainda aberta. Maior alta ").Append(PostReview.Rise(c)).Append(", maior queda ").Append(PostReview.Fall(c)).Append(Line);
   if(e.Origin!=null)b.Append("  Refeita a partir do histórico: ").Append(e.Origin).Append(Line);return b.ToString();
  }
  // Beside the result, and never inside it: nobody sold.
  public static string Isolated(PostCase[] all){return all.Length==0?"":N(all.Length,"posição isolada","posições isoladas")+", sem preço utilizável. Perda presumida, se nada voltar: "+Fmt.Signed(-all.Sum(c=>c.Left))+". Ela já está descontada do patrimônio, e não está no resultado das operações fechadas."+Line;}
  static string Exits(PostCase[] judged){
   var all=judged.Select(c=>PostReview.Exit(c)).ToArray();if(all.Length==0)return "Nenhuma saída avaliada neste período.";Func<ExitResult,int> n=r=>all.Count(x=>x==r);
   return N(all.Length,"saída avaliada","saídas avaliadas")+" 1h depois da venda: "+n(ExitResult.AvoidedLoss)+" evitaram prejuízo, "+n(ExitResult.KeptGain)+" protegeram lucro, "+n(ExitResult.GaveUpGain)+" sacrificaram lucro, "+n(ExitResult.Missed)+" venderam antes de uma recuperação, "+n(ExitResult.Neutral)+" não fizeram diferença, "+n(ExitResult.Unknown)+" sem cotação.";
  }
  // The hour did not end: it is neither an answer nor a hole.
  static string Later(int exits,int refusals){return exits+refusals==0?"":"Ainda na janela de 1h: "+N(exits,"saída","saídas")+" e "+N(refusals,"recusa","recusas")+". A resposta entra no período em que chegar."+Line;}
  static string Refusals(PostRefusal[] answered){
   var free=answered.Where(r=>!r.Bought.HasValue&&PostPatterns.State(r)!=OutcomeState.Open).ToArray();if(free.Length==0)return "Nenhuma recusa avaliada neste período.";var clean=free.Where(r=>r.Clean).ToArray();Func<PostRefusal[],RefusedResult,int> n=(a,j)=>a.Count(r=>PostPatterns.Judge(r)==j);var rest=free.Where(r=>!r.Clean).ToArray();
   string Say=clean.Length==0?"Nenhuma recusa com contrato aprovado.":N(clean.Length,"recusa","recusas")+" por mercado ou custo, com contrato aprovado: "+n(clean,RefusedResult.Rose)+" subiram o bastante para pagar os custos e render "+PostPatterns.RoseNet+"%, "+n(clean,RefusedResult.Fell)+" caíram "+PostPatterns.FellPct+"% ou mais, "+n(clean,RefusedResult.Flat)+" não compensariam, "+n(clean,RefusedResult.Unknown)+" sem cotação ou sem custo conhecido.";
   return Say+(rest.Length==0?"":Line+N(rest.Length,"recusa","recusas")+" por segurança, por dado desconhecido ou sem auditoria: "+n(rest,RefusedResult.Rose)+" subiram, "+n(rest,RefusedResult.Fell)+" caíram, "+n(rest,RefusedResult.Unknown)+" sem cotação. Uma alta não torna seguro um contrato recusado, então estas não contam como oportunidade perdida.");
  }
  static string Rose(PostRefusal[] answered,TimeZoneInfo zone){
   var up=answered.Where(r=>PostPatterns.Missed(r)).OrderByDescending(r=>PostPatterns.RefusedNet(r,PostReview.Judged)).Take(10).ToArray();if(up.Length==0)return "";
   return "Rejeitadas que valorizaram (resultado hipotético, ninguém comprou):"+Line+string.Concat(up.Select(r=>"- "+(string.IsNullOrEmpty(r.First.Symbol)?Fmt.Short(r.Address):r.First.Symbol)+", recusada "+When(r.First.At,zone)+" por "+string.Join("; ",r.First.Reasons.Select(z=>Names.Human(z.Text)))+". Em 1h: preço "+C(r.Trail.At(PostReview.Judged).Change)+", líquido estimado "+C(PostPatterns.RefusedNet(r,PostReview.Judged))+Line));
  }
  static string Cohort(string name,int count){return count<2?"Coorte "+name:"COORTE "+name;}
  static string[] Cohorts(PostCase[] cases,PostRefusal[] refusals){return cases.Select(c=>new{K=c.Entry.Cohort,c.Entry.At}).Concat(refusals.Select(r=>new{K=r.First.Cohort,r.First.At})).GroupBy(x=>x.K).OrderByDescending(g=>g.Max(x=>x.At)).Select(g=>g.Key).ToArray();}
  static string Head(string title,string chain){return title+" · "+Chain(chain)+Line+"Operações simuladas. Nenhum dinheiro real foi usado."+Line;}
  static string Avoid(PostCase[] cases,PostCase[] all,PostRefusal[] refusals){
   int losses,warned;var rows=PostPatterns.Avoidable(cases,all,refusals,out losses,out warned);if(losses==0)return "";var b=new StringBuilder("Operações que poderiam ter sido evitadas: "+warned+" de "+N(losses,"prejuízo tinha","prejuízos tinham")+" pelo menos um aviso já conhecido na compra."+Line);
   foreach(var r in rows.Where(r=>r.Losses+r.Wins>0).OrderBy(r=>r.Blocked))b.Append("- ").Append(r.Name).Append(": ").Append(N(r.Losses,"prejuízo","prejuízos")).Append(" (").Append(Fmt.Signed(r.Lost)).Append(") e ").Append(N(r.Wins,"ganho","ganhos")).Append(" (").Append(Fmt.Signed(r.Won)).Append("). Não comprar teria mudado o resultado em ").Append(Fmt.Signed(-r.Blocked)).Append(r.Unknown>0?". Desconhecido em "+r.Unknown:"").Append(Line);
   return b.ToString();
  }

  // Null when the program saw nothing of that network in the period.
  public static string Period(string chain,PostWindow w,PostCase[] cases,PostRefusal[] refusals,Dictionary<string,int> hours,TimeZoneInfo zone,PostFunnel funnel=null){
   double seen=Seen(hours,w.From,w.To);var names=Cohorts(cases,refusals).Where(k=>!PostNumbers.Of(cases,refusals,k,w).Empty).ToArray();if(seen<=0&&names.Length==0)return null;
   var b=new StringBuilder(Head("RELATÓRIO DE "+w.Name.ToUpperInvariant(),chain));b.Append("De ").Append(When(w.From,zone)).Append(" a ").Append(When(w.To,zone)).Append(", no horário deste computador. Rede observada em ").Append(Fmt.Pct(seen,0)).Append(" do período.").Append(Line).Append("Regras da análise: ").Append(PostReview.Version).Append(Line);
   int open=cases.Count(c=>c.Entry.At<w.To&&(!c.Closed.HasValue||c.Closed>=w.To));b.Append("Posições abertas no fim do período: ").Append(open).Append(Line).Append(Key);if(funnel!=null)b.Append("Tokens encontrados pela primeira vez no dia, neste período: ").Append(funnel.Sum("",w.From,w.To)[PostFunnel.Found]).Append(Line);if(names.Length==0)b.Append(Line).Append("Nenhuma operação e nenhuma recusa avaliada no período.").Append(Line);
   foreach(string k in names){
    var x=PostNumbers.Of(cases,refusals,k,w);var old=PostNumbers.Of(cases,refusals,k,w.Previous);b.Append(Line).Append(Cohort(k,names.Length)).Append(Line);
    b.Append(N(x.Opened.Length,"compra","compras")).Append(", ").Append(N(x.Closed.Length,"operação fechada","operações fechadas")).Append(", ").Append(N(x.Refused.Length,"token recusado","tokens recusados")).Append('.').Append(Line);if(funnel!=null)b.Append(PostSections.Funnel(funnel.Sum(k,w.From,w.To)));
    if(x.Closed.Length>0)b.Append("Resultado líquido ").Append(Fmt.Signed(x.Net)).Append(", ").Append(x.Wins).Append(" de ").Append(x.Closed.Length).Append(" com ganho. Custos ").Append(Fmt.Money(x.Costs)).Append('.').Append(Line);b.Append(Isolated(x.Isolated));
    b.Append(Exits(x.Judged)).Append(Line).Append(Refusals(x.Answered)).Append(Line).Append(Later(x.Waiting.Length,x.WaitingRefused.Length));if(x.Closed.Length>0)b.Append(PostSections.Costs(x.Closed)).Append(PostSections.Drops(x.Closed,new PostRefusal[0]));
    if(old.Closed.Length+x.Closed.Length>0)b.Append("Período anterior de ").Append(w.Name).Append(": ").Append(N(old.Closed.Length,"operação fechada","operações fechadas")).Append(old.Closed.Length>0?", resultado "+Fmt.Signed(old.Net)+", "+old.Wins+" com ganho":"").Append(". ").Append(Math.Min(old.Closed.Length,x.Closed.Length)<FewClosed?"Poucas operações para dizer se melhorou ou piorou.":Evolution(x.Closed,old.Closed)).Append(Line);
    if(x.Closed.Length>0){b.Append(Line).Append(Avoid(x.Closed,cases,refusals));b.Append("Operações fechadas (o que aparece depois da venda é o que se sabia quando este relatório foi escrito):").Append(Line);foreach(var c in x.Closed.OrderBy(c=>c.Closed).Take(Shown))b.Append(One(c,zone));if(x.Closed.Length>Shown)b.Append("- e mais ").Append(x.Closed.Length-Shown).Append(Line);}
    string rose=Rose(x.Answered,zone);if(rose!="")b.Append(Line).Append(rose);
   }
   return b.ToString();
  }
  static string Evolution(PostCase[] now,PostCase[] before){Func<PostCase[],Estimate> mean=a=>Sampling.Mean(a.Select(c=>new KeyValuePair<string,double>(c.Independent,c.NetPct.Value)),95);var d=Sampling.Difference(mean(now),mean(before),95);return "Diferença do resultado médio: "+C(d.Value)+(d.Low.HasValue?" (intervalo de 95%: "+C(d.Low)+" a "+C(d.High)+"). "+(d.Low>0?"Melhorou.":d.High<0?"Piorou.":"Inconclusivo."):". Inconclusivo.");}

  // Everything of the network, one cohort after the other.
  public static string Total(string chain,PostCase[] cases,PostRefusal[] refusals,Dictionary<string,int> hours,Dictionary<string,int> counts,int damaged,DateTime now,TimeZoneInfo zone,PostFunnel funnel=null){
   var names=Cohorts(cases,refusals);var b=new StringBuilder(Head("RELATÓRIO ACUMULADO",chain));b.Append("Feito em ").Append(When(now,zone)).Append(". Rede observada por ").Append(Fmt.Span(TimeSpan.FromSeconds(hours.Values.Sum(v=>(double)v)))).Append(" desde o início do registro.").Append(Line).Append("Regras da análise: ").Append(PostReview.Version).Append(". Uma saída é julgada pelo preço de 1h depois da venda, e a diferença conta a partir de ").Append(PostReview.Points).Append(" pontos do valor investido.").Append(Line).Append(Key);
   if(funnel!=null)b.Append("Tokens encontrados, contados uma vez por dia: ").Append(funnel.Sum("")[PostFunnel.Found]).Append(Line);
   if(names.Length==0)b.Append(Line).Append("Nada registrado ainda.").Append(Line);if(names.Length>1)b.Append("Cada coorte tem as suas regras. Os números de duas coortes não se somam.").Append(Line);
   foreach(string k in names){
    var mine=cases.Where(c=>c.Entry.Cohort==k).ToArray();var closed=mine.Where(c=>c.Closed.HasValue).ToArray();var no=refusals.Where(r=>r.First.Cohort==k).ToArray();b.Append(Line).Append("COORTE ").Append(k).Append(Line);if(funnel!=null)b.Append(PostSections.Funnel(funnel.Sum(k))).Append(PostSections.Reasons(funnel,k));b.Append(N(closed.Length,"operação fechada","operações fechadas")).Append(" e ").Append(N(mine.Length-closed.Length,"aberta","abertas")).Append('.').Append(Line).Append(Isolated(mine.Where(c=>!c.Closed.HasValue&&c.IsolatedAt.HasValue).ToArray()));
    if(closed.Length>0){
     var mean=Sampling.Mean(closed.Select(c=>new KeyValuePair<string,double>(c.Independent,c.NetPct.Value)),95);double gain=closed.Where(c=>c.Net>0).Sum(c=>c.Net.Value),lost=-closed.Where(c=>c.Net<0).Sum(c=>c.Net.Value),net=gain-lost,top=closed.Max(c=>c.Net.Value);double? costs=closed.All(c=>c.Costs.HasValue)?(double?)closed.Sum(c=>c.Costs.Value):null;
     b.Append("Resultado líquido ").Append(Fmt.Signed(net)).Append(". ").Append(closed.Count(c=>c.Net>0)).Append(" com ganho, ").Append(closed.Count(c=>c.Net<=0)).Append(" sem ganho. Custos ").Append(Fmt.Money(costs)).Append('.').Append(Line);
     b.Append("Resultado médio por contrato independente: ").Append(C(mean.Value)).Append(mean.Low.HasValue?" (intervalo de 95%: "+C(mean.Low)+" a "+C(mean.High)+", "+mean.N+" contratos)":" (menos de 3 contratos, sem intervalo)").Append(". ").Append(mean.N<30?"Amostra pequena: não prova que a regra ganha nem que perde.":mean.Low>0?"Positivo nesta amostra.":mean.High<0?"Negativo nesta amostra.":"Ainda inconclusivo.").Append(Line);
     if(top>0)b.Append("Sem a melhor operação, o resultado seria ").Append(Fmt.Signed(net-top)).Append('.').Append(Line);
     foreach(var g in closed.GroupBy(c=>c.Entry.Wallet).Where(g=>g.Count()<closed.Length).OrderBy(g=>g.Key,StringComparer.Ordinal))b.Append("  Carteira ").Append(Names.Label(g.Key)).Append(": ").Append(N(g.Count(),"operação","operações")).Append(", ").Append(Fmt.Signed(g.Sum(c=>c.Net.Value))).Append(Line);
     b.Append(PostSections.By(closed,"Estratégia",c=>c.Entry.Strategy)).Append(PostSections.By(closed,"Build",c=>c.Build)).Append(PostSections.Costs(closed));
     b.Append(Line).Append("Acertos e erros (casos em que foi possível responder):").Append(Line);foreach(var t in PostReview.Tally(closed))b.Append("- ").Append(t.Name).Append(": ").Append(t.Hits).Append(" de ").Append(t.Of).Append(t.Hits>0?", resultado somado "+Fmt.Signed(t.Net):"").Append(t.Waiting>0?". Ainda na janela: "+t.Waiting:"").Append(t.Unknown>0?". Dado indisponível em "+t.Unknown:"").Append(Line);
     foreach(int m in new[]{240,1440}){var late=closed.Select(c=>PostReview.Exit(c,m)).Where(r=>r!=ExitResult.Unknown).ToArray();if(late.Length>0)b.Append("  Pelo preço de ").Append(m/60).Append("h depois, em ").Append(late.Length).Append(" saídas: ").Append(late.Count(r=>r==ExitResult.AvoidedLoss||r==ExitResult.KeptGain)).Append(" fizeram bem em vender e ").Append(late.Count(r=>r==ExitResult.GaveUpGain||r==ExitResult.Missed)).Append(" ganhariam mais mantendo.").Append(Line);}
     string avoid=Avoid(closed,cases,refusals);if(avoid!="")b.Append(Line).Append(avoid);
     var patterns=PostPatterns.Of(closed);if(patterns.Count>0){b.Append(Line).Append("Características das vencedoras e das perdedoras (um voto por contrato ou criador):").Append(Line);foreach(var p in patterns.Take(20))b.Append("- ").Append(p.Name).Append(": ").Append(p.Text).Append(Line);}
    }
    if(no.Length>0){
     b.Append(Line).Append(N(no.Length,"episódio de recusa","episódios de recusa")).Append(" acompanhados. ").Append(Refusals(no)).Append(Line).Append(Later(0,no.Count(r=>!r.Bought.HasValue&&PostPatterns.State(r)==OutcomeState.Open)));b.Append("Por regra, 1h depois, um voto por token:").Append(Line);
     foreach(var r in PostPatterns.Rules(no).Take(20))b.Append("- ").Append(r.Name).Append(r.Kind==RefusalKind.Safety?" [segurança]":r.Kind==RefusalKind.Data?" [dado desconhecido]":"").Append(": ").Append(N(r.Tokens,"token","tokens")).Append(", ").Append(r.Rose).Append(" subiram, ").Append(r.Fell).Append(" caíram, ").Append(r.Flat).Append(" não compensariam, ").Append(r.Unknown).Append(" sem cotação").Append(r.Waiting>0?", "+r.Waiting+" ainda na janela":"").Append(r.Bought>0?", "+r.Bought+" comprados depois":"").Append(Line);
     string rose=Rose(no,zone);if(rose!="")b.Append(Line).Append(rose);
    }
    if(closed.Length+no.Length>0)b.Append(Line).Append(PostSections.Horizons(closed,no)).Append(Line).Append(PostSections.Drops(closed,no)).Append(PostSections.Creators(mine,no)).Append(Line).Append(PostSections.Ready(closed));
   }
   if(counts.Count>0||damaged>0){b.Append(Line).Append("O que ficou fora do registro: ").Append(string.Join(", ",counts.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" "+x.Value).Concat(damaged>0?new[]{"linhas ilegíveis "+damaged}:new string[0]))).Append('.').Append(Line);}
   b.Append(Line).Append("Isto é uma análise depois do fato. Ela não muda regras, e uma sugestão só vale depois de testada em Shadow e aprovada por você.").Append(Line);return b.ToString();
  }

  // ---- The table with one line for each period and cohort, to follow the evolution in a spreadsheet
  public const string Columns="analise,relatorio,inicio_utc,fim_utc,coorte,observado_pct,compras,fechadas,com_ganho,resultado_usd,custos_usd,saidas_avaliadas,evitou_prejuizo,protegeu_lucro,sacrificou_lucro,antes_da_recuperacao,sem_diferenca,saidas_sem_resposta,entradas_atrasadas,custo_inviabilizou,recusados,recusas_avaliadas,recusas_subiram,recusas_cairam,recusas_sem_resposta,isoladas,perda_presumida_usd,saidas_na_janela,recusas_na_janela,encontrados,avaliados,elegiveis,pool_vazio_comprovado,retirada_suspeita";
  internal static string Cell(object v){string s=v==null?"":v is DateTime?History.Text((DateTime)v):v is double?((double)v).ToString("0.######",CultureInfo.InvariantCulture):Convert.ToString(v,CultureInfo.InvariantCulture);return s.IndexOfAny(new[]{',','"','\r','\n'})>=0?"\""+s.Replace("\"","\"\"")+"\"":s;}
  public static List<string> Rows(PostWindow w,PostCase[] cases,PostRefusal[] refusals,Dictionary<string,int> hours,PostFunnel funnel=null){
   var list=new List<string>();double seen=Seen(hours,w.From,w.To);foreach(string k in Cohorts(cases,refusals)){var x=PostNumbers.Of(cases,refusals,k,w);if(x.Empty)continue;var exits=x.Judged.Select(c=>PostReview.Exit(c)).ToArray();var found=x.Closed.SelectMany(c=>PostReview.Of(c)).Where(f=>f.Hit==true).ToArray();var clean=x.Answered.Where(r=>r.Clean&&!r.Bought.HasValue).Select(r=>PostPatterns.Judge(r)).ToArray();
    list.Add(string.Join(",",new object[]{PostReview.Version,w.Name,w.From,w.To,k,seen,x.Opened.Length,x.Closed.Length,x.Wins,x.Net,x.Costs,exits.Length,exits.Count(r=>r==ExitResult.AvoidedLoss),exits.Count(r=>r==ExitResult.KeptGain),exits.Count(r=>r==ExitResult.GaveUpGain),exits.Count(r=>r==ExitResult.Missed),exits.Count(r=>r==ExitResult.Neutral),exits.Count(r=>r==ExitResult.Unknown),found.Count(f=>f.Code=="entrada_atrasada"),found.Count(f=>f.Code=="custo_inviabilizou"),x.Refused.Length,clean.Length,clean.Count(r=>r==RefusedResult.Rose),clean.Count(r=>r==RefusedResult.Fell),clean.Count(r=>r==RefusedResult.Unknown),x.Isolated.Length,x.Isolated.Sum(c=>c.Left),x.Waiting.Length,x.WaitingRefused.Length,funnel==null?null:(object)funnel.Sum("",w.From,w.To)[PostFunnel.Found],funnel==null?null:(object)funnel.Sum(k,w.From,w.To)[PostFunnel.Evaluated],funnel==null?null:(object)funnel.Sum(k,w.From,w.To)[PostFunnel.Eligible],x.Closed.Count(c=>PostDrop.Of(c)==DropState.Proven),x.Closed.Count(c=>PostDrop.Of(c)==DropState.Suspected)}.Select(Cell)));}
   return list;
  }

  // A table with other columns is kept under another name, so that no line has the columns of another one.
  static void Apart(string table){if(!File.Exists(table)||File.ReadLines(table).FirstOrDefault()==Columns)return;int n=1;string to;do to=Path.ChangeExtension(table,null)+"-anterior"+n+++".csv";while(File.Exists(to));File.Move(table,to);}
  // Writes what ended since the last time. It runs in the background, and returns the names of the new files.
  public const int KeptHourly=24*7,KeptOthers=4*90;
  public static List<string> Write(PostStore store,DateTime now,TimeZoneInfo zone){
   var made=new List<string>();var due=PostWindow.Ended(now,zone,store.LastReport);if(due.Count==0)return made;var cases=store.Cases();var refusals=store.Refusals();var hours=store.HoursNow();var funnel=store.FunnelNow();string to=Path.Combine(store.Folder,"relatorios");Directory.CreateDirectory(to);
   foreach(var w in due){
    string text=Period(store.Chain,w,cases,refusals,hours,zone,funnel);
    if(text!=null){
     string name=w.Name+"-"+TimeZoneInfo.ConvertTimeFromUtc(w.To,zone).ToString("yyyyMMdd-HHmm",CultureInfo.InvariantCulture)+".txt",path=Path.Combine(to,name),table=Path.Combine(store.Folder,"evolucao.csv");
     if(!File.Exists(path)){var rows=Rows(w,cases,refusals,hours,funnel);if(rows.Count>0)Apart(table);if(rows.Count>0)File.AppendAllText(table,(File.Exists(table)?"":Columns+Line)+string.Concat(rows.Select(r=>r+Line)),new UTF8Encoding(!File.Exists(table)));PostStore.Put(path,text);made.Add(path);}
    }
    store.Reported(w.Name,w.To);
   }
   PostStore.Put(Path.Combine(store.Folder,"acumulado.txt"),Total(store.Chain,cases,refusals,hours,store.CountsNow(),store.Damaged,now,zone,funnel));
   foreach(int h in PostWindow.Sizes)foreach(var f in new DirectoryInfo(to).GetFiles(h+"h-*.txt").OrderByDescending(f=>f.Name,StringComparer.Ordinal).Skip(h==1?KeptHourly:KeptOthers))f.Delete();return made;
  }
 }
}
