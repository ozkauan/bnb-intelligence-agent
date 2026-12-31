using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 public sealed class CaseLine {public string Item,Value,Ref;public Basis Nature;}
 public sealed class OperationBook {public string Verdict,Why;public Basis Nature;public double? Net,Costs,PriceEffect;public List<CaseLine> Lines=new List<CaseLine>();}
 // How long the exit took, in seconds. First = when a flow of the engine received the content that ended the position. Before = the last valid reading that did not end it.
 // Returned = the same content had already been received, and the rules had evaluated another one after it: a copy that came back, or a price that repeated in every number.
 public sealed class CaseReaction {public double? Returned,FromContent,FromReading,Elsewhere,Beyond,Limit,LongestGap,GapTotal,LongestSame;public DateTime? First,Trigger;public string Rule;public int Gaps;}
 // Result that the same operation would have had with one thing changed. It is only a look at the past: it was calculated with prices that the agent did not have.
 public sealed class CaseWhatIf {public string Name,Exit,Note;public double? Usd,Percent,Minutes;public Basis Nature;}

 // Everything here is a pure function of a case. Given a case that was cut, the answer can only use what the cut left.
 public static class CaseAnalysis {
  const double Cent=.005;public const double Hole=15; // seconds without a valid price that count as a hole
  static CaseLine L(string item,string value,Basis nature,string at=null){bool none=string.IsNullOrEmpty(value)||value==Fmt.None;return new CaseLine{Item=item,Value=none?"indisponível":value,Nature=none?Basis.Missing:nature,Ref=at};}
  static string Exact(double? v){return !v.HasValue?Fmt.None:(v<=-.00005?"-":"")+"$"+Math.Abs(v.Value).ToString("#,0.0000",CultureInfo.InvariantCulture);}
  static string Points(double? v){return !v.HasValue?Fmt.None:v.Value.ToString("0.0",CultureInfo.GetCultureInfo("pt-BR"))+" pontos";}
  public static string Hour(DateTime t){return t==DateTime.MinValue?Fmt.None:t.ToLocalTime().ToString("dd/MM HH:mm:ss");}
  static string Rule(string thesis){return MainForm.ExitGroup(thesis);}

  // ---- Money: what left and came back, checked in more than one way
  public static OperationBook Reconcile(OperationCase c){
   var r=new OperationBook();var wrong=new List<string>();var unknown=new List<string>();Action<string,string,bool?,string,string> check=(item,text,ok,problem,at)=>{r.Lines.Add(L(item,text,ok.HasValue?Basis.Fact:Basis.Missing,at));if(ok==false)wrong.Add(problem);if(ok==null)unknown.Add(problem);};
   if(c.Cash.Count==0){r.Verdict="Sem movimento";r.Why="Nenhuma compra ou venda até este momento.";r.Nature=Basis.Missing;return r;}
   int n=0;double qty=0;foreach(var m in c.Cash){
    n++;string who=m.Buy?"Compra":m.Final?"Venda final":"Venda parcial";r.Lines.Add(L(n+". "+who,Hour(m.At)+": "+(m.Buy?"saíram ":"entraram ")+Exact(m.Amount)+(m.Before.HasValue?". Caixa de "+Exact(m.Before)+" para "+Exact(m.Before+m.Signed):""),Basis.Fact,m.Ref));
    if(m.Costs==null)check("    Custos",null,null,"custos da "+who.ToLowerInvariant()+" não registrados",m.Ref);
    else{var s=m.Costs;double paid=m.Buy?s.Gross:s.Net;bool ok=Math.Abs(paid-m.Amount)<=Cent&&Math.Abs(s.Gross-s.Total()-s.Net)<=Cent;
     check("    Custos",Exact(s.Total())+": gas "+Exact(s.Gas)+", DEX "+Exact(s.Fee)+", imposto "+Exact(s.Tax)+", desvio "+Exact(s.Slip)+", impacto "+Exact(s.Impact)+(s.Blocked>0?", venda bloqueada "+Exact(s.Blocked):"")+". "+(m.Buy?Exact(s.Gross)+" viraram "+Exact(s.Net)+" em tokens":Exact(s.Gross)+" em tokens viraram "+Exact(s.Net)),ok,"custos da "+who.ToLowerInvariant()+" não fecham com o valor",m.Ref);
     if(m.Price>0)qty+=(m.Buy?s.Net:-s.Gross)/m.Price.Value;}
    if(m.LogAmount.HasValue)check("    Registro da operação","valor gravado no registro: "+Exact(m.LogAmount),Math.Abs(m.LogAmount.Value-m.Amount)<=Cent,"registro e carteira têm valores diferentes na "+who.ToLowerInvariant(),m.Ref);
   }
   if(c.NoEntry)unknown.Add("a compra não está no histórico");double bought=c.Amount,sold=c.Cash.Where(m=>!m.Buy).Sum(m=>m.Amount);
   if(!c.Done){r.Verdict=wrong.Count>0?"Divergente":"Em aberto";r.Nature=wrong.Count>0?Basis.Fact:Basis.Missing;r.Why=wrong.Count>0?string.Join("; ",wrong)+".":"A operação não terminou até este momento. Saíram "+Exact(bought)+" e voltaram "+Exact(sold)+".";return r;}
   var end=c.Cash.LastOrDefault(m=>m.Final);double? net=c.NoEntry?(double?)null:sold-bought;r.Net=net;
   if(net.HasValue&&end!=null)check("Resultado",Exact(net)+" pelo caixa, "+Exact(end.Outcome)+" registrado",Math.Abs(net.Value-end.Outcome.Value)<=Cent,"o resultado registrado difere do caixa em "+Exact(end.Outcome-net),end.Ref);
   if(net.HasValue&&c.Cash.All(m=>m.Costs!=null)){r.Costs=c.Cash.Sum(m=>m.Costs.Total());r.PriceEffect=net+r.Costs;r.Lines.Add(L("Separação","variação do preço "+Exact(r.PriceEffect)+", custos "+Exact(-r.Costs)+", resultado "+Exact(net),Basis.Fact));
    var first=c.Cash.First(m=>m.Buy);if(c.Cash.All(m=>m.Price>0)&&c.Cash.Count(m=>m.Buy)==1&&!c.Drained){double whole=first.Costs.Net/first.Price.Value,rest=qty/whole*100;check("Quantidade","sobraram "+Fmt.Pct(Math.Abs(rest)<1e-6?0:rest,4)+" dos tokens comprados",Math.Abs(rest)<.01,"a quantidade vendida difere da comprada",end==null?null:end.Ref);}}
   r.Lines.Add(L("Carteira inteira",c.BookIssue==null?"saldo, posições e histórico conferem":Names.Human(c.BookIssue),Basis.Fact));if(c.BookIssue!=null)wrong.Add("a carteira tem uma divergência, que pode ser de outra operação");
   if(wrong.Count>0){r.Verdict="Divergente";r.Nature=Basis.Fact;r.Why=string.Join("; ",wrong)+".";}else if(net==null||end==null){r.Verdict="Inconclusivo";r.Nature=Basis.Missing;r.Why=string.Join("; ",unknown)+".";}
   else{r.Verdict="Reconciliado";r.Nature=Basis.Fact;r.Why="O resultado é igual ao que saiu e voltou ao caixa, com tolerância de meio centavo."+(unknown.Count>0?" Falta: "+string.Join("; ",unknown.Distinct())+".":"");}
   r.Lines.Add(L("Limite desta prova","carteira e registros são escritos pelo mesmo programa. A igualdade mostra que a conta está certa, não que o mercado pagaria esse valor",Basis.Fact));return r;
  }

  // ---- Observation of the position
  public static CaseReaction React(OperationCase c){
   var r=new CaseReaction();var a=c.Readings.Where(x=>!x.Sparse&&x.Known>=c.Opened).ToArray();if(c.Opened==DateTime.MinValue||a.Length==0)return r;var stop=c.Done?c.Closed:c.To;
   var marks=new List<DateTime>{c.Opened};marks.AddRange(a.Select(x=>x.Known).Where(t=>t<=stop.AddSeconds(2)));if(c.Done||c.Cut.HasValue)marks.Add(stop);double total=0;for(int i=1;i<marks.Count;i++){double s=(marks[i]-marks[i-1]).TotalSeconds;if(!(r.LongestGap>=s))r.LongestGap=Math.Max(0,s);if(s>Hole){r.Gaps++;total+=s;}}r.GapTotal=total;
   int from=0;for(int i=1;i<=a.Length;i++)if(i==a.Length||a[i].Price!=a[from].Price||a[i].Liquidity!=a[from].Liquidity){double s=(a[i-1].Known-a[from].Known).TotalSeconds;if(!(r.LongestSame>=s))r.LongestSame=s;from=i;}
   if(!c.Done)return r;r.Rule=Rule(c.ExitReason);int hit=Array.FindLastIndex(a,x=>x.Why!=null&&Math.Abs((x.Known-c.Closed).TotalSeconds)<3);if(hit<0)return r;var t2=a[hit];r.Trigger=t2.Known;var calm=a.Take(hit).LastOrDefault(x=>x.Why==null);if(calm!=null)r.FromReading=(c.Closed-calm.Known).TotalSeconds;
   if(t2.Why.StartsWith("Stop",StringComparison.Ordinal)&&c.Config!=null&&t2.Rest.HasValue){r.Limit=-c.Config.Stop;r.Beyond=Math.Max(0,-c.Config.Stop-t2.Rest.Value);}
   if(t2.Why.StartsWith("Prazo",StringComparison.Ordinal)||t2.Why.StartsWith("Alerta",StringComparison.Ordinal))return r; // the price did not decide
   var used=c.Quotes.LastOrDefault(q=>q.Engine&&!q.Refused&&q.Known<=t2.Known.AddMilliseconds(500)&&q.Price==t2.Price&&q.Liquidity==t2.Liquidity);if(used==null)return r;
   var first=c.Quotes.First(q=>q.Engine&&q.Print==used.Print&&q.Price==used.Price);var since=a.Take(hit).LastOrDefault(x=>x.Known>first.Known&&(x.Price!=t2.Price||x.Liquidity!=t2.Liquidity));
   if(since!=null){r.Returned=(c.Closed-first.Known).TotalSeconds;first=c.Quotes.FirstOrDefault(q=>q.Engine&&q.Known>since.Known&&q.Print==used.Print&&q.Price==used.Price)??used;}r.First=first.Known;r.FromContent=Math.Max(0,(c.Closed-first.Known).TotalSeconds);
   var other=c.Quotes.FirstOrDefault(q=>!q.Engine&&q.Valid&&q.Known>=c.Opened&&q.Known<first.Known&&q.Print==used.Print&&q.Price==used.Price);if(other!=null)r.Elsewhere=(first.Known-other.Known).TotalSeconds;return r;
  }
  static string When(OperationCase c,CaseReading x){return x==null?"":", "+CaseReader.Sec((x.Known-c.Opened).TotalSeconds)+" depois da compra";}
  public static List<CaseLine> Position(OperationCase c){
   var l=new List<CaseLine>();var a=c.Readings.Where(x=>x.Known>=c.Opened).ToArray();if(c.Opened==DateTime.MinValue){l.Add(L("Posição","ainda não comprada neste momento",Basis.Missing));return l;}
   var s=c.Sheet;Func<Func<CaseReading,double?>,bool,CaseReading> peak=(f,top)=>{var v=a.Where(x=>f(x).HasValue);return top?v.OrderByDescending(f).FirstOrDefault():v.OrderBy(f).FirstOrDefault();};
   var best=peak(x=>x.Whole,true);var worst=peak(x=>x.Whole,false);var high=peak(x=>x.Gross,true);bool full=a.Any(x=>!x.Sparse);
   Action<string,double?,double?,CaseReading,Func<CaseReading,double?>,Basis> put=(name,kept,min,x,f,nature)=>{if(kept.HasValue)l.Add(L(name,Fmt.Change(kept)+(min.HasValue?", "+CaseReader.Sec(min*60)+" depois da compra":""),nature,"ficha da operação"));else l.Add(L(name,x==null?null:Fmt.Change(f(x))+When(c,x)+(full?"":", só com os pontos guardados na ficha"),nature,x==null?null:x.Ref));};
   put("Maior lucro líquido observado",s==null?null:s.BestNet,s==null?null:s.BestNetMin,best,x=>x.Whole,Basis.Estimate);put("Maior perda líquida observada",s==null?null:s.WorstNet,s==null?null:s.WorstNetMin,worst,x=>x.Whole,Basis.Estimate);put("Maior alta bruta do preço",s==null?null:s.BestGross,s==null?null:s.BestGrossMin,high,x=>x.Gross,Basis.Fact);
   l.Add(L("O que o pico não é","é o preço de uma leitura, sem garantia de venda. Entre duas leituras o preço pode ter ido além",Basis.Fact));var last=a.LastOrDefault();if(!c.Done&&last!=null)l.Add(L("Última avaliação",Hour(last.Known)+", preço "+Fmt.Price(last.Price)+", líquido "+Fmt.Change(last.Whole),Basis.Estimate,last.Ref));
   l.Add(L("Avaliações válidas",full?a.Count(x=>!x.Sparse)+" registradas":s!=null&&s.Readings.HasValue?s.Readings+" contadas na ficha":null,Basis.Fact));var r=React(c);
   l.Add(L("Tempo sem preço válido",!r.LongestGap.HasValue?null:r.Gaps==0?"nenhum intervalo maior que "+Hole+" s. O maior foi de "+CaseReader.Sec(r.LongestGap):r.Gaps+(r.Gaps==1?" intervalo":" intervalos")+", "+CaseReader.Sec(r.GapTotal)+" no total, o maior de "+CaseReader.Sec(r.LongestGap),Basis.Fact));
   l.Add(L("Maior tempo com o mesmo preço",r.LongestSame.HasValue?CaseReader.Sec(r.LongestSame)+(r.LongestSame>60?". A fonte repetiu o conteúdo, e o preço real pode ter mudado":""):null,Basis.Fact));
   foreach(var x in c.Silences.Where(x=>x.To>c.Opened&&(!c.Done||x.From<c.Closed)))l.Add(L("Sem observação",Hour(x.From)+" a "+Hour(x.To)+": "+x.Why,Basis.Fact,x.Ref));return l;
  }
  public static List<CaseLine> Exit(OperationCase c){
   var l=new List<CaseLine>();if(!c.Done){l.Add(L("Saída","ainda não aconteceu neste momento",Basis.Missing));return l;}
   var r=React(c);var end=c.Cash.LastOrDefault(m=>!m.Buy);l.Add(L("Motivo registrado",Names.Human(c.ExitReason),Basis.Fact,end==null?null:end.Ref));
   if(r.Limit.HasValue)l.Add(L("Regra e valor","limite "+Fmt.Pct(r.Limit)+" líquido, leitura "+Fmt.Pct(r.Limit-r.Beyond,2)+", "+Points(r.Beyond)+" além do limite",Basis.Fact));
   l.Add(L("Do conteúdo novo até a venda",r.FromContent.HasValue?CaseReader.Sec(r.FromContent)+", desde "+Hour(r.First.Value):null,Basis.Fact));
   l.Add(L("Desde a última leitura sem gatilho",r.FromReading.HasValue?CaseReader.Sec(r.FromReading)+". A mudança do mercado foi vista neste intervalo ou antes dele: a fonte não informa a hora":null,Basis.Fact));
   if(r.Returned.HasValue)l.Add(L("Conteúdo que voltou","os mesmos números já tinham chegado "+CaseReader.Sec(r.Returned)+" antes da venda, e a regra avaliou outros depois deles",Basis.Fact));
   if(r.Elsewhere.HasValue)l.Add(L("Outro fluxo viu antes","o acompanhamento dos estudos recebeu o mesmo conteúdo "+CaseReader.Sec(r.Elsewhere)+" antes. Ele nunca alimenta o motor",Basis.Fact));
   if(end!=null){l.Add(L("Cotação usada na venda",end.QuoteMs.HasValue?"recebida "+CaseReader.Sec(end.QuoteMs/1000)+" antes"+(end.PhotoMs.HasValue?", conteúdo visto pela primeira vez "+CaseReader.Sec(end.PhotoMs/1000)+" antes":"")+", fonte "+(end.Source??Fmt.None):null,Basis.Fact,end.Ref));}
   if(c.Sheet!=null)foreach(int h in TradeSheet.Horizons){AfterPoint p;if(c.Sheet.After.TryGetValue(h.ToString(),out p))l.Add(L(h+" min depois",p.Change.HasValue?"preço "+Fmt.Change(p.Change)+", liquidez "+Fmt.Usd(p.Liquidity):p.Quality=="Sem cotação na janela"?null:p.Quality,Basis.Fact,"ficha da operação"));}
   return l;
  }

  // ---- What was available at the purchase
  public static List<CaseLine> Entry(OperationCase c){
   var l=new List<CaseLine>();if(c.Opened==DateTime.MinValue){l.Add(L("Compra",c.NoEntry?null:"ainda não aconteceu neste momento",Basis.Missing));return l;}
   var b=c.Cash.FirstOrDefault(m=>m.Buy);var f=c.Facts;string sheet="ficha da operação";l.Add(L("Motivo da aprovação",c.Manual?"compra manual, decidida por você":Names.Human(c.BuyReason),Basis.Fact,b==null?null:b.Ref));l.Add(L("Estratégia e perfil",(c.Manual?"Manual":Names.Label(c.Strategy))+(c.Profile==null?"":", "+c.Profile)+", motor "+c.Engine,Basis.Fact));
   var k=c.Config;l.Add(L("Configuração",k==null?null:"entrada "+Fmt.Money(k.Amount)+", stop "+Fmt.Pct(k.Stop)+", alvo "+Fmt.Pct(k.Target)+(k.Dynamic?" com venda parcial e trailing "+Fmt.Pct(k.Trail):"")+", prazo "+(c.MaxMinutes>0?StudyRules.Duration(c.MaxMinutes)+" min":"não registrado")+", taxa "+Fmt.Pct(k.Fee)+", gas "+Exact(k.Gas)+", desvio "+Fmt.Pct(k.Slip),Basis.Fact));
   if(b!=null){l.Add(L("Preço de referência, na observação",Fmt.Price(c.WatchPrice),Basis.Fact,sheet));l.Add(L("Preço na ordem",Fmt.Price(b.Planned??c.PlanPrice),Basis.Fact,sheet));double? paid=b.Costs!=null&&b.Costs.Net>0&&b.Price>0?b.Amount/(b.Costs.Net/b.Price):null;
    l.Add(L("Preço usado na simulação",Fmt.Price(b.Price)+(b.Planned>0&&b.Price>0?", "+Fmt.Change((b.Price/b.Planned-1)*100)+" sobre a ordem":""),Basis.Fact,b.Ref));l.Add(L("Preço pago, com os custos",paid.HasValue?Fmt.Price(paid)+", "+Fmt.Change((paid/b.Price-1)*100)+" sobre o preço usado":null,Basis.Estimate,b.Ref));
    l.Add(L("Espera e idade","ordem "+CaseReader.Sec(b.DelayMs/1000)+", cotação "+CaseReader.Sec(b.QuoteMs/1000)+", conteúdo "+CaseReader.Sec(b.PhotoMs/1000),b.QuoteMs.HasValue?Basis.Fact:Basis.Missing,b.Ref));
    if(b.Costs!=null)l.Add(L("Impacto estimado",Exact(b.Costs.Impact)+", "+Fmt.Pct(b.Costs.Impact/b.Amount*100,2)+" da entrada",Basis.Estimate,b.Ref));}
   l.Add(L("Liquidez",Fmt.Usd(c.EntryLiquidity),Basis.Fact,sheet));
   if(f!=null){l.Add(L("Mercado","MC "+Fmt.Usd(f.MC)+", volume 5 min "+Fmt.Usd(f.Volume)+", "+Fmt.Count(f.Buys)+" compras e "+Fmt.Count(f.Sells)+" vendas, "+Fmt.Change(f.Change)+" em 5 min, idade "+Fmt.Age(f.Age),Basis.Fact,sheet));l.Add(L("Notas","oportunidade "+Fmt.Score(f.Score)+", risco "+Fmt.Score(f.Risk)+", narrativa "+Fmt.Score(f.Narrative),Basis.Estimate,sheet));
    l.Add(L("Gráfico",(f.Structure??"sem gráfico recente")+", "+f.Candles+" candles",Basis.Fact,sheet));l.Add(L("Distribuição e impostos","top "+Fmt.Pct(f.Top)+", criador "+Fmt.Pct(f.Dev)+", "+Fmt.Count(f.Holders)+" holders, impostos "+Fmt.Pct(f.BuyTax)+" e "+Fmt.Pct(f.SellTax),Basis.Fact,sheet));
    if(f.Costs!=null)l.Add(L("Alta para empatar",f.Costs.BreakEven.HasValue?Fmt.Pct(f.Costs.BreakEven,2)+", com a liquidez parada":null,Basis.Estimate,sheet));l.Add(L("Critérios em teste",f.Refused.Count==0?"nenhum recusaria"+(f.Unknown.Count>0?", "+f.Unknown.Count+" sem dado":""):"recusariam: "+string.Join(", ",ShadowRule.All.Where(x=>f.Refused.Contains(x.Key)).Select(x=>x.Name)),Basis.Estimate,sheet));}
   var fresh=c.Quotes.LastOrDefault(q=>q.Engine&&q.Known<=c.Opened&&!q.Refused);if(fresh!=null){var first=c.Quotes.First(q=>q.Engine&&q.Print==fresh.Print&&q.Price==fresh.Price);l.Add(L("Última cotação antes da compra",Fmt.Price(fresh.Price)+", "+fresh.Flow+", recebida "+CaseReader.Sec((c.Opened-fresh.Known).TotalSeconds)+" antes. O mesmo conteúdo já tinha "+CaseReader.Sec((c.Opened-first.Known).TotalSeconds),Basis.Fact,fresh.Ref));}
   return l;
  }

  // ---- Why: proven, hypothesis, and what cannot be known
  public static List<Finding> Causes(OperationCase c){
   var l=new List<Finding>();Action<string,string,Basis,string> add=(k,n,b,t)=>l.Add(new Finding{Key=k,Name=n,Nature=b,Text=t});if(!c.Done){add("aberta","Resultado",Basis.Missing,"A operação ainda não tinha terminado neste momento.");return l;}
   var r=React(c);var book=Reconcile(c);if(c.ExitReason!=null)add("gatilho","Regra que encerrou",Basis.Fact,Names.Human(c.ExitReason)+(r.Limit.HasValue?". O líquido lido foi "+Fmt.Pct(r.Limit-r.Beyond,2)+", e o limite "+Fmt.Pct(r.Limit)+".":"."));
   if(book.PriceEffect.HasValue)add("preco","Variação do preço",Basis.Fact,"O preço respondeu por "+Exact(book.PriceEffect)+" e os custos por "+Exact(-book.Costs)+".");
   if(r.Beyond>=2)add("alem","Queda maior que o stop",Basis.Fact,"Quando a regra viu o preço, a perda já estava "+Points(r.Beyond)+" além do limite.");
   if(r.FromContent.HasValue)add("reacao","Demora do programa",r.FromContent>Hole?Basis.Fact:Basis.NoSign,"Entre receber o conteúdo que encerrou a posição e vender passaram "+CaseReader.Sec(r.FromContent)+".");else add("reacao","Demora do programa",Basis.Missing,"Sem a cotação que encerrou a posição nos registros, ou a regra não dependeu do preço.");
   if(r.Returned.HasValue)add("copia","Venda por uma cópia antiga",Basis.Hypothesis,"Preço, liquidez, volume, compras e vendas eram iguais aos recebidos "+CaseReader.Sec(r.Returned)+" antes, e no meio houve outro preço. Parece uma cópia antiga da fonte. Só a fonte poderia provar.");
   if(!r.LongestGap.HasValue)add("cego","Período sem preço",Basis.Missing,"Sem as leituras da posição nos registros.");else if(r.Gaps==0)add("cego","Período sem preço",Basis.NoSign,"Nenhum intervalo maior que "+Hole+" s entre duas avaliações.");else{add("cego","Período sem preço",Basis.Fact,r.Gaps+(r.Gaps==1?" intervalo":" intervalos")+" sem avaliação válida, o maior de "+CaseReader.Sec(r.LongestGap)+".");if(r.Beyond>=2&&r.FromReading>Hole)add("cego-perda","Perda maior por falta de preço",Basis.Hypothesis,"A última avaliação sem gatilho foi "+CaseReader.Sec(r.FromReading)+" antes da venda. Não se sabe que preço existia no intervalo.");}
   if(r.LongestSame>60)add("parado","Fonte com conteúdo repetido",Basis.Hypothesis,"O mesmo preço ficou "+CaseReader.Sec(r.LongestSame)+". Pode ser falta de negócios ou atraso da fonte.");
   if(c.Sheet!=null)l.AddRange(TradeCauses.Of(c.Sheet));add("mercado","Por que o mercado se moveu",Basis.Missing,"Os registros mostram preço, liquidez e volume, e não a intenção de quem negociou.");return l;
  }
  // The three groups that the person asked for. An estimate is shown as one, and is never counted as proven.
  public static string Group(Basis n){return n==Basis.Fact?"Comprovado":n==Basis.Hypothesis||n==Basis.Estimate?"Hipótese":n==Basis.NoSign?"Sem indício":"Indisponível";}
  public static int Rank(Basis n){return n==Basis.Fact?0:n==Basis.Hypothesis||n==Basis.Estimate?1:n==Basis.NoSign?2:3;}

  // ---- Other endings. Only after the end, only on the screen and in the file of this operation: never a record that a decision, a study or a training reads.
  public const string Warning="Calculado depois do fim, com preços que o agente não tinha. Uma operação não mostra qual parâmetro é melhor, e nada aqui muda uma regra.";
  static GuardTwin Twin(OperationCase c,double price){var b=c.Cash.First(m=>m.Buy);return new GuardTwin(new Position{Address=c.Address,Symbol=c.Symbol,Strategy=c.Strategy,MaxMinutes=c.MaxMinutes,Created=c.Opened,Qty=b.Costs.Net/price,Cost=b.Amount,InitialCost=b.Amount,EntryPrice=price,EntryLiquidity=c.EntryLiquidity??0});}
  static GuardRules Rules(CaseConfig k){return new GuardRules{Gas=k.Gas,Fee=k.Fee,Slip=k.Slip,TakeProfit=k.Target,Stop=k.Stop,Trail=k.Trail,Dynamic=k.Dynamic};}
  sealed class Tick {public DateTime At;public double Price;public double? Liquidity;public bool After;}
  static List<Tick> Path(OperationCase c){
   var l=c.Readings.Where(x=>!x.Sparse&&x.Price>0&&x.Liquidity>0&&x.Known<=c.Closed.AddSeconds(2)).Select(x=>new Tick{At=x.Known,Price=x.Price.Value,Liquidity=x.Liquidity}).ToList();
   l.AddRange(c.Quotes.Where(q=>q.Known>c.Closed.AddSeconds(2)&&q.Valid&&!q.Refused&&q.Price>0&&q.Liquidity>0).Select(q=>new Tick{At=q.Known,Price=q.Price.Value,Liquidity=q.Liquidity,After=true}));return l;
  }
  static CaseWhatIf Run(OperationCase c,string name,List<Tick> path,GuardRules rules,int? minutes,double price,bool next=false){
   var w=Twin(c,price);if(minutes.HasValue)w.P.MaxMinutes=minutes.Value;double tax=c.Tax.Value;DateTime last=c.Opened;double hole=0;bool after=false;
   for(int i=0;i<path.Count;i++){var t=path[i];hole=Math.Max(hole,(t.At-last).TotalSeconds);last=t.At;after|=t.After;if(w.Take(rules,t.Price,t.Liquidity,tax,t.At)==null)continue;
    if(next){if(i+1==path.Count)break;var n=path[i+1];w.P.Proceeds+=w.Sell(rules,n.Price,n.Liquidity,tax)-w.Sell(rules,t.Price,t.Liquidity,tax);t=n;after|=t.After;} // the rule fires here, and the sale happens at the price of the next reading
    return new CaseWhatIf{Name=name,Usd=w.Total,Percent=w.Total/w.P.InitialCost*100,Exit=w.Why,Minutes=(t.At-c.Opened).TotalMinutes,Nature=Basis.Estimate,Note=(after?"Usa cotações de depois da venda real":"Usa só as leituras da posição")+(hole>60?", com um intervalo de "+CaseReader.Sec(hole)+" sem preço":"")};}
   return new CaseWhatIf{Name=name,Nature=Basis.Missing,Note="Os preços registrados acabam antes de esta regra encerrar"};
  }
  public static List<CaseWhatIf> WhatIf(OperationCase c,out string calibration){
   var l=new List<CaseWhatIf>();calibration=null;if(c.Cut.HasValue||!c.Done){calibration="As comparações só existem depois do fim da operação e com o futuro à mostra.";return l;}
   var book=Reconcile(c);var b=c.Cash.FirstOrDefault(m=>m.Buy);if(b==null||!book.Net.HasValue){calibration="Sem a compra no histórico, nenhuma comparação é possível.";return l;}
   double real=book.Net.Value,amount=c.Amount;l.Add(new CaseWhatIf{Name="Como foi",Usd=real,Percent=real/amount*100,Minutes=(c.Closed-c.Opened).TotalMinutes,Exit=Rule(c.ExitReason),Nature=Basis.Fact,Note="Registrado"});
   if(book.PriceEffect.HasValue)l.Add(new CaseWhatIf{Name="Sem nenhum custo",Usd=book.PriceEffect,Percent=book.PriceEffect/amount*100,Minutes=l[0].Minutes,Exit=l[0].Exit,Nature=Basis.Estimate,Note="Mesmos preços e horários. Mostra o peso dos custos, e não um resultado possível"});
   if(c.Sheet!=null&&c.Sheet.BestNet.HasValue)l.Add(new CaseWhatIf{Name="No melhor momento lido",Usd=c.Sheet.BestNet/100*amount,Percent=c.Sheet.BestNet,Minutes=c.Sheet.BestNetMin,Exit="Nenhuma regra",Nature=Basis.Estimate,Note="Só conhecido depois. Ninguém sabe na hora que é o topo"});
   if(c.Sheet!=null)foreach(int h in TradeSheet.Horizons){AfterPoint p;bool has=c.Sheet.After.TryGetValue(h.ToString(),out p)&&p.Held.HasValue;l.Add(new CaseWhatIf{Name="Mantida mais "+h+" min",Usd=has?p.Held/100*amount:null,Percent=has?p.Held:null,Minutes=has?(double?)(c.Closed-c.Opened).TotalMinutes+h:null,Exit="Venda no horário",Nature=has?Basis.Estimate:Basis.Missing,Note=has?"Cotação do mesmo pool depois da venda":"Sem cotação do mesmo pool nesse horário"});}
   var path=Path(c);string lack=c.Config==null?"os parâmetros usados":b.Costs==null||!(b.Price>0)?"o custo ou o preço da compra":c.Cash.Count(m=>m.Buy)>1?"uma compra só":!c.Tax.HasValue?"o imposto de venda":c.MaxMinutes<=0?"o prazo":!path.Any(t=>!t.After)?"as leituras da posição nos registros":c.Drained?"liquidez no pool":null;
   if(lack!=null){calibration="As regras não foram refeitas. Falta "+lack+".";return l;}
   var rules=Rules(c.Config);var same=Run(c,"As mesmas regras, refeitas",path,rules,null,b.Price.Value);l.Insert(1,same);bool good=same.Usd.HasValue&&Math.Abs(same.Usd.Value-real)<=Math.Max(.02,amount*.005)&&Math.Abs(same.Minutes.Value-l[0].Minutes.Value)<.2;
   calibration=good?"Refazer as mesmas regras com os preços registrados chega à mesma saída, com diferença de "+Exact(same.Usd-real)+". As comparações abaixo usam essa conta.":"Refazer as mesmas regras com os preços registrados não chega à saída real"+(same.Usd.HasValue?": daria "+Exact(same.Usd)+" em "+Fmt.Age(same.Minutes):"")+". Venda manual, alerta do contrato ou registro incompleto explicam isso. As comparações com outras regras não foram feitas.";
   if(!good){same.Nature=Basis.Missing;return l;}
   Action<string,Action<GuardRules>> vary=(name,change)=>{var x=Rules(c.Config);change(x);l.Add(Run(c,name,path,x,null,b.Price.Value));};var k=c.Config;int hold=StudyRules.Duration(c.MaxMinutes);
   foreach(double s in new[]{k.Stop/2,k.Stop*1.5}){double v=Math.Round(s,1);vary("Stop de "+Fmt.Pct(v),x=>x.Stop=v);}foreach(double s in new[]{k.Target/2,k.Target*1.5}){double v=Math.Round(s,1);vary("Alvo de "+Fmt.Pct(v),x=>x.TakeProfit=v);}
   foreach(int m in new[]{hold/2,hold*2})if(m>=5&&StudyRules.Duration(m)==m)l.Add(Run(c,"Prazo de "+m+" min",path,rules,m,b.Price.Value));
   l.Add(Run(c,"Vendendo uma leitura depois",path,rules,null,b.Price.Value,true));
   if(c.WatchPrice>0)l.Add(Run(c,"Comprando no preço da observação",path,rules,null,c.WatchPrice.Value));return l;
  }
 }
}
