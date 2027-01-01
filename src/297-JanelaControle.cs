using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The two wallets side by side. They are never added: one of them is a study.
 public static class TwinText {
  static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");static string N(double v,int d=2){return v.ToString("N"+d,Pt);}internal static string Pct(double? v,int d=2){return v.HasValue?N(v.Value,d)+"%":Fmt.None;}static string Signed(double? v){return v.HasValue?(v>0?"+":"")+N(v.Value)+"%":Fmt.None;}
  public const string Warning="O controle é um estudo em Shadow. Ele não envia ordens, não muda a carteira operacional e não entra em nenhum total.",Few="Poucas operações não provam vantagem de nenhum dos dois valores.";
  public const int Least=30; // closed pairs before the text stops saying that they are few. It is not a proof
  public sealed class Row {public string Name,Op,Twin,Note;}
  public sealed class Pair {public TwinCase Case;public double Op,Twin;}
  static NetSale[] Ended(NetSale[] all,HashSet<string> of){return all.Where(s=>s.Last&&s.TotalPct.HasValue&&of.Contains(s.Address)).ToArray();}
  static HashSet<string> Set(IEnumerable<string> a){return new HashSet<string>(a,StringComparer.Ordinal);}
  // The markets that both bought and both already sold.
  public static Pair[] Both(TwinView v,NetDeskView op){
   var mine=v.Sales.Where(s=>s.Last&&s.TotalPct.HasValue).GroupBy(s=>s.PositionId).ToDictionary(g=>g.Key,g=>g.First().TotalPct.Value);var its=op==null?new Dictionary<string,double>():op.Sales.Where(s=>s.Last&&s.TotalPct.HasValue).GroupBy(s=>s.Address).ToDictionary(g=>g.Key,g=>g.First().TotalPct.Value);
   return v.Cases.Where(c=>c.Op==TwinAnswer.Bought&&c.Twin==TwinAnswer.Bought&&c.TwinPosition!=null&&mine.ContainsKey(c.TwinPosition)&&its.ContainsKey(c.Address)).Select(c=>new Pair{Case=c,Op=its[c.Address],Twin=mine[c.TwinPosition]}).ToArray();
  }
  static double? Return(TwinCurve c,double start){return start>0?(double?)((c.Last-c.Base)/start*100):null;}
  // The cost of what was really paid, on the money that entered. A part that is not known makes the sum unknown.
  static string Paid(TwinOrder[] all,string side){var o=all.Where(x=>x.Side==side).ToArray();if(o.Length==0)return Fmt.None;var known=o.Where(x=>x.Costs.HasValue).ToArray();double sum=known.Sum(x=>x.Costs.Value),spent=o.Where(x=>x.Kind=="compra").Sum(x=>x.Usd);return "US$ "+N(sum)+(spent>0?", "+N(sum/spent*100,1)+"% do investido":"")+(known.Length<o.Length?" ("+(o.Length-known.Length)+" sem custo conhecido)":"");}
  static string Rate(int n,double days){return n+(days>=.5?", "+N(n/days,1)+" por dia":"");}
  public static List<Row> Rows(TwinView v,NetDeskView op){
   var rows=new List<Row>();if(v.Sums==null)return rows;Action<string,string,string,string> add=(n,a,b,t)=>rows.Add(new Row{Name=n,Op=a,Twin=b,Note=t});var s=v.Sums;double days=s.Twin.Seconds/86400,start=op==null?s.OpStart:op.Start;
   var opIds=Set(v.Cases.Where(c=>c.Op==TwinAnswer.Bought).Select(c=>c.Address));var its=op==null?new NetSale[0]:Ended(op.Sales,opIds);var mine=v.Sales.Where(x=>x.Last&&x.TotalPct.HasValue).ToArray();
   add("Retorno líquido sobre o capital inicial",Signed(Return(s.Op,start)),Signed(Return(s.Twin,v.Start)),"Patrimônio de agora menos o do começo da comparação, com todos os custos.");
   add("Queda máxima do patrimônio",Pct(s.Op.DownPct),Pct(s.Twin.DownPct),"Do ponto mais alto até o mais baixo depois dele, medida a cada "+TwinDesk.SampleSeconds+" segundos.");
   add("Exposição média",Pct(start>0?(double?)(s.Op.Average/start*100):null),Pct(v.Start>0?(double?)(s.Twin.Average/v.Start*100):null),"Dinheiro em posições, sobre o capital inicial, na média do tempo.");
   add("Maior exposição",Pct(start>0?(double?)(s.Op.MostExposed/start*100):null),Pct(v.Start>0?(double?)(s.Twin.MostExposed/v.Start*100):null),"Dinheiro em posições no momento mais exposto.");
   add("Custos pagos",Paid(v.Orders,TwinDesk.Other),Paid(v.Orders,TwinDesk.Side),"Rede, taxa do pool, imposto, impacto e slippage das ordens simuladas.");
   var seen=v.Cases.Where(c=>c.OpFirst!=null&&c.OpFirst.RoundTrip.HasValue&&c.TwinFirst.RoundTrip.HasValue).ToArray();add("Ida e volta na primeira avaliação",seen.Length==0?Fmt.None:Pct(Middle(seen.Select(c=>c.OpFirst.RoundTrip.Value))),seen.Length==0?Fmt.None:Pct(Middle(seen.Select(c=>c.TwinFirst.RoundTrip.Value))),"Mediana dos mesmos "+seen.Length+" mercados, no mesmo instante.");
   add("Custo aceito",Rate(v.Cases.Count(c=>c.OpCost==true),days),Rate(v.Cases.Count(c=>c.TwinCost==true),days),"De "+v.Cases.Length+" oportunidades avaliadas.");
   add("Compras",Rate(v.Cases.Count(c=>c.Op==TwinAnswer.Bought),days),Rate(v.Cases.Count(c=>c.Twin==TwinAnswer.Bought),days),"Oportunidades que viraram compra simulada.");
   add("Operações encerradas",Closed(its),Closed(mine),"Ganhos são as que terminaram acima de zero depois dos custos.");
   add("Média por operação",its.Length==0?Fmt.None:Signed(its.Average(x=>x.TotalPct.Value)),mine.Length==0?Fmt.None:Signed(mine.Average(x=>x.TotalPct.Value)),"Resultado líquido de cada operação, em porcentagem da entrada.");
   add("Tempo parada por limite",Pct(s.Op.Seconds>0?(double?)(s.Op.StoppedSeconds/s.Op.Seconds*100):null,1),Pct(s.Twin.Seconds>0?(double?)(s.Twin.StoppedSeconds/s.Twin.Seconds*100):null,1),"Parte do tempo em que os limites da própria carteira impediam compras.");return rows;
  }
  static string Closed(NetSale[] x){return x.Length+(x.Length>0?", "+x.Count(s=>s.TotalPnl>0)+" com ganho":"");}
  internal static double Middle(IEnumerable<double> all){var a=all.OrderBy(x=>x).ToArray();return a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2;}
  static string Kind(string t){int i=t.IndexOf(": ",StringComparison.Ordinal);if(i>0)t=t.Substring(0,i);return System.Text.RegularExpressions.Regex.Replace(t," de [0-9,.]+%, maior que o stop.*"," maior que o stop");}
  static void Reasons(StringBuilder b,string title,IEnumerable<string[]> all){var g=all.SelectMany(w=>w.Select(Kind).Distinct()).GroupBy(t=>t).OrderByDescending(x=>x.Count()).ThenBy(x=>x.Key,StringComparer.Ordinal).Take(8).ToArray();if(g.Length==0)return;b.Append("\r\n"+title+"\r\n");foreach(var x in g)b.Append("  "+x.Count()+"  "+x.Key+"\r\n");}
  public static string All(TwinView v,NetDeskView op){
   string name=Chains.Find(v.Chain).Name;var r=v.Rules;var b=new StringBuilder(name+", controle de US$ "+N(r.Entry)+" sobre US$ "+N(r.Start)+"\r\n\r\n"+Warning+"\r\nSituação: "+v.State+".\r\n");if(v.Fault!=null)b.Append("Falha: "+v.Fault+".\r\n");if(v.Block!=null)b.Append("Compras do controle paradas: "+v.Block+".\r\n");
   b.Append("Regras do controle: até "+r.MaxPositions+" posições, exposição de US$ "+N(r.Exposure)+", perda diária de US$ "+N(r.DayLoss)+". Stop, alvo, trailing, prazo e filtros são os padrões da rede.\r\n");
   if(v.Sums==null)return b.Append("\r\nA comparação começa no primeiro candidato da "+name+".\r\n").ToString();
   if(op!=null){var o=op.Rules;var d=new List<string>();Action<string,bool> diff=(what,x)=>{if(x)d.Add(what);};diff("alvo",o.TakeProfit!=r.TakeProfit);diff("stop",o.Stop!=r.Stop);diff("trailing",o.Trail!=r.Trail);diff("prazo",o.MaxMinutes!=r.MaxMinutes);diff("parte vendida no alvo",o.PartialPct!=r.PartialPct);diff("posições",o.MaxPositions!=r.MaxPositions);diff("perdas seguidas",o.LossRow!=r.LossRow);diff("queda máxima",o.DrawdownPct!=r.DrawdownPct);if(d.Count>0)b.Append("Atenção: a carteira operacional usa outro valor em "+string.Join(", ",d)+". A diferença já não mede só o tamanho da entrada.\r\n");}
   b.Append("Começo: "+v.Sums.Start.ToLocalTime().ToString("dd/MM/yyyy HH:mm")+". Tempo medido: "+N(v.Sums.Twin.Seconds/3600,1)+" h.\r\n");if(v.Sums.Before>0)b.Append("A carteira operacional já tinha "+v.Sums.Before+" posições no começo. O retorno dela inclui o que elas mudaram depois disso.\r\n");if(v.Sums.Renewed!=null)b.Append("Atenção: "+v.Sums.Renewed+".\r\n");
   b.Append("\r\nMedida | Operacional | Controle\r\n");foreach(var x in Rows(v,op))b.Append("  "+x.Name+" | "+x.Op+" | "+x.Twin+"\r\n");
   b.Append("\r\nOs mesmos candidatos\r\n");foreach(var t in new[]{"ambos","só a operacional","só o controle","nenhum","sem resposta"})b.Append("  Compraram, "+t+": "+v.Cases.Count(c=>c.Pairing==t)+"\r\n");
   b.Append("  Custo aceito só na operacional: "+v.Cases.Count(c=>c.OpCost==true&&c.TwinCost==false)+". Só no controle: "+v.Cases.Count(c=>c.TwinCost==true&&c.OpCost==false)+".\r\n  \"Sem resposta\" é dado que faltou. Não conta como recusa nem como aprovação.\r\n");
   var both=Both(v,op);if(both.Length>0)b.Append("\r\nComprados e vendidos pelos dois: "+both.Length+". Média da operacional "+Signed(both.Average(p=>p.Op))+", do controle "+Signed(both.Average(p=>p.Twin))+", diferença de "+(both.Average(p=>p.Op-p.Twin)>0?"+":"")+N(both.Average(p=>p.Op-p.Twin))+" pontos. "+(both.Length<Least?"A amostra é pequena demais para comparar.":"")+"\r\n");
   Reasons(b,"Por que a operacional não comprou",v.Cases.Where(c=>c.Op==TwinAnswer.Refused).Select(c=>c.OpWhy));Reasons(b,"Por que o controle não comprou",v.Cases.Where(c=>c.Twin==TwinAnswer.Refused).Select(c=>c.TwinWhy));Reasons(b,"O que faltou para o controle responder",v.Cases.Where(c=>c.Twin==TwinAnswer.Unknown).Select(c=>c.TwinWhy));
   var cohorts=v.Cases.Select(c=>c.OpCohort+" com "+c.TwinCohort).Distinct().ToArray();b.Append("\r\nCoortes comparadas: "+(cohorts.Length==0?"nenhuma ainda":string.Join("; ",cohorts))+".\r\n");if(cohorts.Length>1)b.Append("As regras mudaram no meio. Os números acima juntam mais de uma coorte e não servem como uma amostra só.\r\n");
   int late=v.Orders.Count(x=>x.Side==TwinDesk.Side&&x.Gap>45);if(late>0)b.Append("Vendas do controle com mais de 45 s entre os dois últimos preços: "+late+". Nelas o stop pode ter saído pior do que sairia com a cotação das posições.\r\n");int gone=v.Sales.Count(x=>x.Last&&x.Reason!=null&&x.Reason.StartsWith("Sem cotação por",StringComparison.Ordinal));if(gone>0)b.Append("Posições do controle sem preço, contadas como perda total: "+gone+".\r\n");
   if(v.Sums.Lost>0)b.Append("Avisos perdidos: "+v.Sums.Lost+".\r\n");if(v.Unreadable>0)b.Append("Linhas que não puderam ser lidas ou gravadas: "+v.Unreadable+".\r\n");if(v.Full)b.Append("O registro chegou ao limite de tamanho. Os casos novos só ficam na memória.\r\n");
   return b.Append("\r\nLimites: o controle não faz consultas. Quando a operacional para antes da confirmação, ele fica sem resposta, e não compra. Depois que a operacional compra, ele não tem outra chance no mesmo ativo. Os dois valores usam o mesmo pool, com a conta de impacto refeita para cada um.\r\n"+Few+"\r\n").ToString();
  }
 }

 public partial class MainForm {
  internal TwinDesk twin;Task twinTask;double twinNext=double.NegativeInfinity,twinRest;string twinFault;Grid twinGrid,twinCases;RichTextBox twinText;ActionButton twinRelease;const string TwinTitle="Controle";
  DeskWork TwinPeer(){return desks==null?null:desks.FirstOrDefault(w=>!w.Old&&w.Trader.Chain==Chains.Ethereum);}
  void TwinStart(){
   Func<NetForce> force=()=>{var w=TwinPeer();return w==null?null:w.Trader.InForce();};Func<NetDeskView> other=()=>{var w=TwinPeer();return w==null?null:w.Trader.View();};
   twin=new TwinDesk(Chains.Ethereum,StudyFolder("controle-ethereum"),BuildNumber,NetRules.Control(Chains.Ethereum),force,other,()=>DateTime.UtcNow,()=>deskClock.Elapsed.TotalSeconds);DeskFeed.Listen("controle",twin.Hear);TradeFeed.Listen("controle",twin.Hear);
  }
  // It goes on without the purchases of the network, because its positions still have to leave.
  void TwinTick(){
   if(twin==null||closing)return;if(twinTask!=null){if(!twinTask.IsCompleted)return;if(twinTask.IsFaulted){var e=twinTask.Exception.GetBaseException();twinFault=e.GetType().Name;twinRest=Math.Min(600,twinRest*2+30);Crash("Controle da Ethereum",e);}else{twinFault=null;twinRest=0;}twinTask=null;}
   double t=deskClock.Elapsed.TotalSeconds;if(t<twinNext)return;twinNext=t+5+twinRest;var x=twin;twinTask=NetRun(()=>x.Step());
  }
  void TwinClose(){if(twin==null)return;DeskFeed.Silence("controle");TradeFeed.Silence("controle");if(twinTask!=null)try{twinTask.Wait(5000);}catch(AggregateException){}if(twinTask==null||twinTask.IsCompleted)twin.Close();twin=null;}
  NetDeskView TwinOther(){var w=TwinPeer();return w==null?null:w.Trader.View();}
  string TwinWords(){return TwinText.All(twin.View,TwinOther())+(twinFault==null?"":"Falha interna do controle: "+twinFault+".\r\n");}
  void TwinReport(List<StudyReport> to){if(twin!=null&&(twin.View.Begun||Studies.On(StudiesP2.Ethereum)))to.Add(new StudyReport{Front="P2-E",Title="Ethereum, controle de US$ 5 em Shadow",Text=TwinWords()});}
  void TwinExport(string stage){
   if(twin==null||!twin.View.Begun)return;string to=Path.Combine(stage,"controle-ethereum");Directory.CreateDirectory(to);File.WriteAllText(Path.Combine(to,"controle.txt"),TwinWords(),new UTF8Encoding(true));
   foreach(var n in new[]{TwinDesk.CasesFile,TwinDesk.OrdersFile,TwinDesk.CurveFile,NetBook.Name}){string from=Path.Combine(twin.Folder,n);if(!File.Exists(from))continue;using(var a=new FileStream(from,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var b=File.Create(Path.Combine(to,n)))a.CopyTo(b);}
  }
  void TwinPage(List<StudyPage> to){
   twinGrid=G("Medida","Operacional","Controle","O que é").Widths(260,190,190,420);twinGrid.Empty="A comparação começa no primeiro candidato da Ethereum.";
   twinCases=G("Quando","Token","Compraram","Operacional, ida e volta","Controle, ida e volta","Segurança","Motivo da operacional","Motivo do controle").Widths(125,80,120,150,140,90,250,280).Right(3,4);twinCases.Empty="Nenhum candidato comparado ainda.";
   twinText=R();twinRelease=B("Liberar controle",()=>{if(Confirm("O livro do controle foi recuperado depois de um dano. A comparação fica com essa falha registrada. Liberar as compras do estudo?",TwinTitle,"Liberar"))twin.Release();},Tone.Quiet,"shield-check");twinRelease.Visible=false;
   to.Add(new StudyPage{Title=TwinTitle,Content=Stack(new Deck(true,8).Add(Frame(twinGrid),3,150).Add(Frame(twinCases),3,120).Add(Frame(twinText,8),2,110),Strip(L("Ethereum em Shadow. Não envia ordens e não entra em nenhum total."),twinRelease)),Render=TwinRender});
  }
  void TwinRender(){
   if(twinGrid==null||twin==null)return;var v=twin.View;var op=TwinOther();twinGrid.Sync(TwinText.Rows(v,op).Select(x=>new GridRow(x.Name,x.Name,x.Op,x.Twin,x.Note)).ToList());Func<string[],string> why=a=>a==null||a.Length==0?Fmt.None:string.Join(", ",a);
   twinCases.Sync(v.Cases.OrderByDescending(c=>c.To).Take(200).Select(c=>new GridRow(c.Id,c.From.ToLocalTime().ToString("dd/MM HH:mm:ss"),c.Symbol??"?",char.ToUpper(c.Pairing[0])+c.Pairing.Substring(1),TwinText.Pct(c.OpLast==null?null:c.OpLast.RoundTrip,1),TwinText.Pct(c.TwinLast==null?null:c.TwinLast.RoundTrip,1),c.Safety,c.Op==TwinAnswer.Bought?"Comprou":why(c.OpWhy),c.Twin==TwinAnswer.Bought?"Comprou":why(c.TwinWhy)).Key(0,c.From.Ticks).Tip(1,c.Address).Tip(3,c.Route)).ToList());
   twinRelease.Visible=v.Block!=null&&v.Block.StartsWith("Livro danificado",StringComparison.Ordinal);SetText(twinText,TwinWords());
  }
 }
}
