using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // The text of the evolution: what changed, what got better or worse, what goes on wrong and what still has no answer.
 // It points hypotheses to a person. Nothing here is read by the engine and no parameter is written.
 public static class EvolutionReport {
  // The last fields of the engine key, in the order the program writes them.
  static readonly string[] Names={"valor por entrada","taxa da DEX","gas","desvio","nota mínima","take profit","stop","posições por carteira","liquidez mínima","volume mínimo","concentração máxima","criador máximo","limite de exposição","limite de drawdown","perda diária","sequência de perdas","trailing","saídas dinâmicas"};
  public static List<string> Changes(string before,string now){
   var list=new List<string>();if(string.IsNullOrEmpty(before)||string.IsNullOrEmpty(now)){list.Add("Os parâmetros de um dos lados não foram registrados, então não dá para dizer se mudaram.");return list;}if(before==now)return list;
   var a=before.Split('|');var b=now.Split('|');if(a[0]!=b[0])list.Add("Motor: "+a[0]+" para "+b[0]+".");if(a.Length!=b.Length||a.Length<Names.Length+2){list.Add("O formato dos parâmetros mudou. A diferença não pode ser detalhada.");return list;}int first=a.Length-Names.Length;
   for(int i=1;i<a.Length;i++)if(a[i]!=b[i])list.Add(i<first?"Mudaram prazos ou limites por perfil.":char.ToUpper(Names[i-first][0])+Names[i-first].Substring(1)+": "+a[i]+" para "+b[i]+".");return list.Distinct().ToList();
  }
  static string When(DateTime t){return t.ToLocalTime().ToString("dd/MM/yyyy HH:mm");}
  static string Span(EvoGroup g){return g.Closed.Length==0?"sem posições encerradas":When(g.From)+" a "+When(g.To);}
  public static ReportSection Table(EvoComparison c){
   var s=new ReportSection("Comparação: "+Evolution.Label(c.Now.Kind).ToLowerInvariant()+" "+(c.Before==null?"anterior não disponível":c.Before.Name)+" e "+c.Now.Name,"Indicador","Antes","Agora","Diferença","Leitura");
   foreach(var r in Ordered(c))s.Row(r.Name,r.Before,r.Now,r.Difference,Evolution.Label(r.Verdict));return s;
  }
  public static IEnumerable<EvoRow> Ordered(EvoComparison c){return c.Rows.OrderBy(r=>r.Verdict==EvoVerdict.Descriptive?1:0);}
  // causes = name of a proven cause and its share of the closed positions, for each side.
  public static List<string> Persistent(EvoComparison c,Dictionary<string,double> now,Dictionary<string,double> before){
   var list=new List<string>();if(c.Before==null||c.Now.Closed.Length==0||c.Before.Closed.Length==0)return list;
   if(c.Now.Net<0&&c.Before.Net<0)list.Add("O resultado líquido realizado é negativo nas duas versões.");Func<EvoGroup,double?> cost=g=>{var a=g.Closed.Where(i=>i.Costs.HasValue).ToArray();return a.Length==0?null:a.Sum(i=>i.Costs)/a.Sum(i=>i.Bought)*100;};
   if(cost(c.Now)>5&&cost(c.Before)>5)list.Add("Os custos passam de 5% do valor investido nas duas versões: "+Fmt.Pct(cost(c.Before))+" antes e "+Fmt.Pct(cost(c.Now))+" agora.");
   if(c.Now.Coverage<90&&c.Before.Coverage<90)list.Add("Faltam resultados em mais de 10% das posições nas duas versões.");
   foreach(var x in now.Where(x=>x.Value>=20).OrderByDescending(x=>x.Value)){double y;if(before.TryGetValue(x.Key,out y)&&y>=20)list.Add("Causa comprovada que se repete: "+x.Key.ToLowerInvariant()+", em "+Fmt.Pct(y,0)+" das posições antes e "+Fmt.Pct(x.Value,0)+" agora.");}
   list.Add("O tempo de reação nas saídas não é registrado em nenhuma das versões.");return list;
  }
  public static List<ReportSection> Sections(EvoComparison c,List<string> changes,List<string> persistent,List<FilterRow> filters,List<RuleResult> rules,SizeReadiness size){
   var list=new List<ReportSection>();var top=new ReportSection("Evolução: "+BNBIntelligence.Names.Label(c.Now.Wallet));top.Note("Conclusão: "+Evolution.Label(c.Verdict)+". "+c.Why);
   if(c.Before!=null)top.Note("Antes: "+Evolution.Label(c.Before.Kind).ToLowerInvariant()+" "+c.Before.Name+", "+Span(c.Before)+". Agora: "+c.Now.Name+", "+Span(c.Now)+".");list.Add(top);
   var what=new ReportSection("O que mudou desde a versão anterior");if(c.Before==null)what.Note("Não há versão anterior com operações para comparar.");else if(changes.Count==0)what.Note("Motor e parâmetros iguais. A diferença está no restante do programa.");else foreach(var x in changes)what.Note(x);list.Add(what);
   Action<string,EvoVerdict,string> pick=(title,v,none)=>{var s=new ReportSection(title);foreach(var r in c.Of(v))s.Note(r.Name+": "+r.Before+" antes, "+r.Now+" agora.");if(s.Notes.Count==0)s.Note(none);list.Add(s);};
   pick("Métricas que melhoraram",EvoVerdict.Better,"Nenhuma com diferença conclusiva.");pick("Métricas que pioraram",EvoVerdict.Worse,"Nenhuma com diferença conclusiva.");
   var same=new ReportSection("Problemas que persistem");foreach(var x in persistent)same.Note(x);if(persistent.Count==0)same.Note("Sem duas versões com operações, não dá para dizer o que persiste.");list.Add(same);
   var f=new ReportSection("Filtros que merecem investigação");foreach(var x in filters.Where(x=>x.Reading.StartsWith("Merece",StringComparison.Ordinal)))f.Note(x.Name+": "+x.Measured+" resultados hipotéticos, média de "+Fmt.Change(x.Result)+", intervalo de "+Fmt.Change(x.Mean.Low)+" a "+Fmt.Change(x.Mean.High)+". É uma hipótese para revisão humana.");
   if(f.Notes.Count==0)f.Note("Nenhum filtro de mercado com resultado positivo comprovado entre os rejeitados.");f.Note("Esta lista soma todas as carteiras, coortes e estratégias do motor atual. Ela não é resultado de nenhuma das versões comparadas.");f.Note("Filtros de segurança não entram nesta lista, mesmo quando um token rejeitado sobe depois.");list.Add(f);
   var h=new ReportSection("Hipóteses que precisam de mais dados");foreach(var x in filters.Where(x=>!x.Protects&&x.Measured<FilterRow.Enough&&x.Lost>0&&!(x.Free.High<0)).Take(5))h.Note(x.Name+": "+x.Lost+" de "+x.Settled+" pools com ganho hipotético, "+x.Measured+" de "+FilterRow.Enough+" resultados.");
   foreach(var x in rules.Where(x=>!x.Enough&&x.Kept.Length+x.Cut.Length>0).Take(7))h.Note("Critério em teste \""+x.Rule.Name+"\": "+x.Kept.Length+" compras mantidas e "+x.Cut.Length+" recusadas, de "+ShadowRule.Sample+" em cada grupo.");if(size!=null)h.Note("Tamanho da entrada: "+size.Verdict);list.Add(h);
   var n=new ReportSection("Tamanho e qualidade das amostras","Versão","Encerradas","Contratos","Dias com operações","Tempo observado","Parte do período","Interrupções","Abertas","Atravessaram","Sem desfecho","Cobertura");foreach(var g in new[]{c.Before,c.Now}.Where(g=>g!=null))n.Row(g.Name,g.Closed.Length,g.Contracts,g.Days,Watched.Text(g.Watch),g.Watch==null?Fmt.None:Fmt.Pct(g.Watch.Coverage,0),g.Watch==null?Fmt.None:g.Watch.Interruptions.ToString(),g.Open,g.Crossed,g.Lost+g.NoEntry,Fmt.Pct(g.Coverage,0));list.Add(n);
   var l=new ReportSection("Limitações desta comparação");foreach(var x in c.Confounders)l.Note("Impede a conclusão: "+x+".");foreach(var x in c.Notes)l.Note(x);
   l.Note("Os intervalos supõem que contratos diferentes são independentes. Com poucas dezenas de posições e ganhos muito desiguais, eles são aproximados.");l.Note("Realizado, não realizado e hipotético ficam separados. Todas as operações são simuladas (PAPER MODE).");l.Note("O programa só aponta hipóteses. Nenhum parâmetro ou estratégia muda sozinho.");list.Add(l);return list;
  }
 }
}
