using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 public sealed class RiskRow {
  public double Amount;
  // Percentiles 5, 25, 50, 75 and 95 over the resampled periods.
  public double[] Net,Fall,Losses,UnderHours;
  // Share of the resampled periods, in percent. The pair is the same number with only the first and only the second half of the days.
  public double Daily,Streak,Stop,Unrecovered;public double[] DailyHalves,StreakHalves,StopHalves;
  // Mean net result of one operation, with an interval of 95%, and in each third of the time.
  public double Mean,MeanLow,MeanHigh;public double?[] Thirds;public double Committed,CommittedMax,NoRoom,Start;
  // Without any purchase there is no risk to measure, and zero would look like safety.
  public bool Fits{get{return CommittedMax>0;}}
 }
 public sealed class DelayRow {
  public double In,Out;public int Pairs,Unknown,Lost,Repeats,Orders;public double Net,Base;public double? Lag;
  public string Issue{get{int all=Pairs+Unknown;return all==0?"Sem dados":Pairs<LabReport.MinDevelop?"Amostra insuficiente: "+Pairs+" de "+LabReport.MinDevelop:Unknown>all*LabReport.MaxMissing?"Dados insuficientes: "+Math.Round(100.0*Unknown/all)+"% sem cotação":null;}}
 }

 // Experimental. What the operations already measured could have done in another order of days, and with slower orders. It describes the
 // past captures: it does not forecast, does not rank the sizes and does not change any setting.
 public sealed class LabRisk {
  public const int Paths=1000,HalfPaths=400,MinDays=7,Seed=16,Slot=6;public static readonly double[] Delays={1,3,5,10},Points={5,25,50,75,95};
  public LabReport From;public int Days;public string Issue;public readonly List<RiskRow> Rows=new List<RiskRow>();public readonly List<DelayRow> Late=new List<DelayRow>();
  public static double Point(double[] sorted,double p){if(sorted.Length==1)return sorted[0];double x=(sorted.Length-1)*p/100;int i=(int)Math.Floor(x);return i+1>=sorted.Length?sorted[i]:sorted[i]+(sorted[i+1]-sorted[i])*(x-i);}
  static double[] Spread(double[] all){var a=all.OrderBy(x=>x).ToArray();return Points.Select(p=>Point(a,p)).ToArray();}

  // Blocks of 6 hours of the local day. A block is drawn whole, with its idle time and its simultaneous operations, and always for the same part of the
  // day. The days of the drawn period run in order, so the daily limits and the sequences follow the same rules as in the wallet.
  sealed class Blocks {
   public DateTime First;public int Days;public int[][] Pick;public SizedTrade[,][] Cells;
   public static int Whole(DateTime from,DateTime to,out DateTime first){first=from.ToLocalTime().Date;if(from.ToLocalTime()>first)first=first.AddDays(1);return Math.Max(0,(int)(to.ToLocalTime()-first).TotalDays);}
   public static SizedTrade[,][] Cut(IEnumerable<SizedTrade> trades,DateTime first,int days){
    var lists=new List<SizedTrade>[days,24/Slot];foreach(var t in SizedWallet.Order(trades)){var at=t.Entry.ToLocalTime();int d=(int)Math.Floor((at-first).TotalDays);if(d<0||d>=days)continue;int k=at.Hour/Slot;(lists[d,k]??(lists[d,k]=new List<SizedTrade>())).Add(t);}
    var r=new SizedTrade[days,24/Slot][];for(int d=0;d<days;d++)for(int k=0;k<24/Slot;k++)r[d,k]=lists[d,k]==null?new SizedTrade[0]:lists[d,k].ToArray();return r;
   }
   // The same draws for every size, so that the difference between two sizes is not luck.
   public static int[][] Draw(int paths,int length,int from,int to,int seed){var dice=new Random(seed);return Enumerable.Range(0,paths).Select(i=>Enumerable.Range(0,length*(24/Slot)).Select(j=>dice.Next(from,to)).ToArray()).ToArray();}
   public static List<SizedTrade> Join(SizedTrade[,][] cells,int[] pick,List<SizedTrade> into){
    into.Clear();int slots=24/Slot;for(int j=0;j<pick.Length;j++)foreach(var t in cells[pick[j],j%slots]){var x=t;int move=j/slots-pick[j];x.Entry=t.Entry.AddDays(move);x.Exit=t.Exit.AddDays(move);x.Signal=t.Signal.AddDays(move);into.Add(x);}return into;
   }
  }
  static SizedWallet[] Play(SizedTrade[,][] cells,int[][] picks,double amount,ReplaySettings s,double start,double[] means,Func<bool> stop){
   var all=new SizedWallet[picks.Length];var list=new List<SizedTrade>();for(int i=0;i<picks.Length;i++){if(stop!=null&&i%50==0&&stop())return null;Blocks.Join(cells,picks[i],list);if(means!=null){double sum=0;foreach(var t in list)sum+=t.Net;means[i]=list.Count==0?double.NaN:sum/list.Count;}all[i]=SizedWallet.Walk(list,amount,s,start,1,false);}return all;
  }
  static double Share(SizedWallet[] a,Func<SizedWallet,bool> f){return 100.0*a.Count(f)/a.Length;}

  public static LabRisk Of(LabReport from,Func<bool> stop=null,int paths=Paths){
   var r=new LabRisk{From=from};var z=from.Sizes;var s=from.Settings;DateTime first;r.Days=Blocks.Whole(from.From,from.To,out first);
   r.Issue=z.Issue??(r.Days<MinDays?"Amostra insuficiente: "+r.Days+" de "+MinDays+" dias inteiros":null);
   // Without enough data there is no distribution at all: a percentile of a small sample would look like knowledge.
   if(r.Issue==null){
    int half=r.Days/2;var picks=Blocks.Draw(paths,r.Days,0,r.Days,Seed);var early=Blocks.Draw(Math.Min(paths,HalfPaths),r.Days,0,half,Seed+1);var late=Blocks.Draw(Math.Min(paths,HalfPaths),r.Days,half,r.Days,Seed+2);
    foreach(var x in z.Rows){
     var cells=Blocks.Cut(x.Operations,first,r.Days);var means=new double[paths];var a=Play(cells,picks,x.Amount,s,z.Start,means,stop);if(a==null)return null;var b=Play(cells,early,x.Amount,s,z.Start,null,stop);if(b==null)return null;var c=Play(cells,late,x.Amount,s,z.Start,null,stop);if(c==null)return null;
     var known=means.Where(m=>!double.IsNaN(m)).OrderBy(m=>m).ToArray();double span=(from.To-from.From).TotalSeconds/3;
     r.Rows.Add(new RiskRow{Amount=x.Amount,Start=z.Start,Net=Spread(a.Select(w=>w.Net).ToArray()),Fall=Spread(a.Select(w=>w.Drawdown).ToArray()),Losses=Spread(a.Select(w=>(double)w.Losses).ToArray()),UnderHours=Spread(a.Select(w=>w.Under.TotalHours).ToArray()),
      Daily=Share(a,w=>w.HitDaily),Streak=Share(a,w=>w.HitStreak),Stop=Share(a,w=>w.HitFall),Unrecovered=Share(a,w=>!w.Recovered),DailyHalves=new[]{Share(b,w=>w.HitDaily),Share(c,w=>w.HitDaily)},StreakHalves=new[]{Share(b,w=>w.HitStreak),Share(c,w=>w.HitStreak)},StopHalves=new[]{Share(b,w=>w.HitFall),Share(c,w=>w.HitFall)},
      Mean=x.Net/x.Trades,MeanLow=known.Length==0?0:Point(known,2.5),MeanHigh=known.Length==0?0:Point(known,97.5),Committed=Point(a.Select(w=>w.Exposure).OrderBy(v=>v).ToArray(),50),CommittedMax=a.Max(w=>w.Exposure),NoRoom=100.0*a.Sum(w=>(long)w.NoRoom)/Math.Max(1,a.Sum(w=>(long)w.Taken+w.Refused)),
      Thirds=Enumerable.Range(0,3).Select(i=>{var part=x.Operations.Where(t=>Math.Min(2,(int)((t.Entry-from.From).TotalSeconds/span))==i).ToArray();return part.Length==0?(double?)null:part.Average(t=>t.Net);}).ToArray()});
    }
   }
   var same=new LabVariant();var plain=from.Cases.Where(c=>c.Ended&&c.Base[0].State==LabState.Closed).ToArray();
   foreach(int way in new[]{1,2,3})foreach(double d in Delays){
    var row=new DelayRow{In=(way&1)>0?d:0,Out=(way&2)>0?d:0};var lags=new List<double>();
    foreach(var c in plain){if(stop!=null&&stop())return null;var o=LabRun.Of(c,same,s,null,false,row.In,row.Out);if(!o.Known){row.Unknown++;continue;}row.Pairs++;row.Net+=o.Net;row.Base+=c.Base[0].Net;if(o.State==LabState.NoEntry)row.Lost++;lags.AddRange(o.Lags);row.Repeats+=o.Repeats;row.Orders+=o.Lags.Count;}
    row.Lag=ReportMath.Median(lags.Select(v=>(double?)v).ToArray());r.Late.Add(row);
   }
   return r;
  }
 }

 public partial class MainForm {
  LabRisk labRisk;Grid riskNet,riskHits,riskLate,riskUse;Label riskState,riskAdvice;
  const string RiskRules="Experimental. Dias já medidos, sorteados de novo em blocos de 6 horas, com semente fixa e a carteira simplificada, que não vê perda aberta: os riscos reais podem ser maiores. Os sorteios não criam informação nova, não preveem o futuro e não indicam um tamanho. Nada aqui muda o agente.";
  Control BuildRisk(){
   riskNet=G("Entrada","5%","25%","Mediana","75%","95%","Queda med.","Queda 95%","Perdas seg.","95%").Widths(74,76,76,76,76,76,80,80,80,56).Right(1,2,3,4,5,6,7,8,9);riskNet.Empty="Resultado e queda da carteira nos períodos sorteados.";
   riskHits=G("Entrada","Perda diária","Sequência","Drawdown","Abaixo do pico","Não recuperou","Capital","Sem exposição").Widths(76,84,80,78,100,100,76,100).Right(1,2,3,4,5,6,7);riskHits.Empty="Frequência com que cada limite interrompeu as compras.";
   riskLate=G("Atraso","Onde","Ops","Sem dado","Não entrou","Líquido","Diferença","Real","Repetida","Situação").Widths(56,72,46,72,80,80,80,52,70,90).Right(2,3,4,5,6,7,8);riskLate.Empty="As mesmas decisões, executadas na primeira cotação lida depois do atraso.";
   riskUse=G("Entrada","Média (95%)","Retorno","Sobre capital","Res./queda","Custo","Terços do tempo","Leitura").Widths(74,150,70,90,78,58,150,82).Right(1,2,3,4,5,6);riskUse.Empty="Resultado de cada valor ao lado do risco que ele traz.";
   riskState=L("");riskAdvice=L("");riskState.MaximumSize=riskAdvice.MaximumSize=new Size(Theme.S(1150),0);var top=new Deck(false,8);top.Add(Frame(riskNet),1.1,500).Add(Frame(riskHits),1,460);var low=new Deck(false,8);low.Add(Frame(riskUse),1.1,500).Add(Frame(riskLate),1,460);var body=new Deck(true,8);body.Add(top,1,180).Add(low,1.1,190);
   return Stack(body,Strip(B("Estudar risco",()=>RunLab(true),Tone.Primary,"play"),B("Exportar CSV",()=>{if(labRisk==null)Notify("Execute o estudo antes de exportar.","info",Theme.Cyan,false);else SaveCsv("bnb-laboratorio-risco.csv",WriteRisk);},Tone.Quiet,"download"),riskAdvice),Strip(riskState));
  }
  static GridRow NoFit(RiskRow x,int columns){return new GridRow(x.Amount,new object[]{Dollars(x.Amount)}.Concat(Enumerable.Repeat((object)Fmt.None,columns-1)).ToArray()).Key(0,x.Amount).Tip(1,"Não cabe nos limites atuais: nenhuma compra, nenhum risco para medir.");}
  static string Plain(double v){return v.ToString("0.00",CultureInfo.InvariantCulture);}
  static string Times(double[] v){return Fmt.Pct(v[0],0)+" e "+Fmt.Pct(v[1],0);}
  // Only a description of the three thirds of the time. There is no score and no order of preference.
  static string Steady(RiskRow x){int bad=x.Thirds.Count(t=>t<0),none=x.Thirds.Count(t=>!t.HasValue);return x.MeanLow<=0&&x.MeanHigh>=0?"Incerta":none>0?"Com vazio":bad==0?"Positiva":bad==3?"Negativa":"Instável";}
  void RenderRisk_(){
   if(riskNet==null||!Showing("Laboratório")||labPages.Index!=9)return;riskAdvice.ForeColor=Theme.Text2;riskState.ForeColor=Theme.Text3;riskState.Text=RiskRules;var r=labRisk;
   if(labBusy){riskAdvice.Text="Estudando em segundo plano…";return;}
   if(r==null){foreach(var g in new[]{riskNet,riskHits,riskLate,riskUse})g.Sync(new GridRow[0]);riskAdvice.Text=labIssue??(lab!=null&&lab.Issue!=null?lab.Issue:"Usa a carteira e a origem escolhidas na aba Estratégias.");if(labIssue!=null||lab!=null&&lab.Issue!=null)riskAdvice.ForeColor=Theme.Amber;return;}
   Func<RiskRow,string> name=x=>Dollars(x.Amount);Func<RiskRow,Color> tint=x=>x.Amount==r.From.Sizes.Current?Theme.Cyan:Theme.Text;
   riskNet.Sync(r.Rows.Select(x=>{if(!x.Fits)return NoFit(x,10);var g=new GridRow(x.Amount,name(x),Cents(x.Net[0]),Cents(x.Net[1]),Cents(x.Net[2]),Cents(x.Net[3]),Cents(x.Net[4]),Fmt.Money(x.Fall[2]),Fmt.Money(x.Fall[4]),x.Losses[2].ToString("0"),x.Losses[4].ToString("0")).Key(0,x.Amount).Tint(0,tint(x)).Tip(6,"Percentis 5, 25, 50, 75 e 95: "+string.Join(", ",x.Fall.Select(v=>Fmt.Money(v)))).Tip(8,"Maior sequência de perdas. Percentis 5, 25, 50, 75 e 95: "+string.Join(", ",x.Losses.Select(v=>v.ToString("0"))));for(int i=0;i<5;i++)g.Tint(i+1,Sign(x.Net[i]));return g;}).ToArray());
   riskHits.Sync(r.Rows.Select(x=>!x.Fits?NoFit(x,8):new GridRow(x.Amount,name(x),Fmt.Pct(x.Daily,0),Fmt.Pct(x.Streak,0),Fmt.Pct(x.Stop,0),x.UnderHours[2].ToString("0")+" h",Fmt.Pct(x.Unrecovered,0),Fmt.Money(x.Committed),Fmt.Pct(x.NoRoom,0)).Key(0,x.Amount).Tint(0,tint(x)).Tip(1,"Períodos em que a perda diária foi atingida ao menos uma vez. Só com a primeira e só com a segunda metade dos dias: "+Times(x.DailyHalves)+".").Tip(2,"Períodos com a sequência de perdas do limite. Metades: "+Times(x.StreakHalves)+".").Tip(3,"Períodos em que o drawdown máximo parou as compras. Metades: "+Times(x.StopHalves)+".").Tip(4,"Maior tempo abaixo do pico, mediana. Em 95% dos períodos, até "+x.UnderHours[4].ToString("0")+" h.").Tip(5,"Períodos em que a maior queda não foi recuperada até o fim.").Tip(6,"Maior capital em posições ao mesmo tempo, mediana. Máximo: "+Fmt.Money(x.CommittedMax)+".").Tip(7,"Parte das entradas recusadas porque passariam do limite de exposição.")).ToArray());
   riskUse.Sync(r.Rows.Select(x=>{var z=r.From.Sizes.Rows.First(y=>y.Amount==x.Amount);string steady=Steady(x);return new GridRow(x.Amount,name(x),Plain(x.Mean)+" ("+Plain(x.MeanLow)+" a "+Plain(x.MeanHigh)+")",Fmt.Change(x.Mean/x.Amount*100),x.Committed>0?Fmt.Change(x.Net[2]/x.Committed*100):Fmt.None,x.Fall[2]>0?(x.Net[2]/x.Fall[2]).ToString("0.00",CultureInfo.InvariantCulture):Fmt.None,Fmt.Pct(z.Percent(z.Cost),1),string.Join(" / ",x.Thirds.Select(t=>t.HasValue?Plain(t.Value):Fmt.None)),steady).Key(0,x.Amount).Tint(0,tint(x)).Tint(1,steady=="Incerta"?Theme.Text2:Sign(x.Mean)).Tip(1,"Líquido médio por operação, em dólares, e intervalo de 95% nos períodos sorteados.").Tip(2,"Líquido médio sobre o valor da entrada.").Tip(3,"Resultado mediano da carteira sobre o maior capital comprometido.").Tip(4,"Resultado mediano dividido pela queda mediana.").Tip(6,"Líquido médio em cada terço do tempo, em dólares.").Tip(7,"Incerta: o intervalo de 95% contém zero. Instável: negativa em um ou dois terços do tempo. Com vazio: um terço sem operações. Não é uma recomendação.");}).ToArray());
   riskLate.Sync(r.Late.Select(x=>{string flaw=x.Issue;bool any=x.Pairs>0;double diff=any?(x.Net-x.Base)/x.Pairs:0;string where=x.In>0&&x.Out>0?"Ambas":x.In>0?"Entrada":"Saída";return new GridRow(where+x.In+x.Out,Math.Max(x.In,x.Out)+" s",where,x.Pairs,x.Unknown,x.Lost,flaw!=null?Fmt.None:Cents(x.Net/x.Pairs),flaw!=null?Fmt.None:Cents(diff),x.Lag.HasValue?x.Lag.Value.ToString("0.#",CultureInfo.GetCultureInfo("pt-BR"))+" s":Fmt.None,x.Orders==0?Fmt.None:Fmt.Pct(100.0*x.Repeats/x.Orders,0),flaw??"Medido").Key(0,Math.Max(x.In,x.Out)).Tint(6,flaw!=null?Theme.Text3:Sign(diff)).Tip(4,"O preço passou da tolerância durante o atraso e a ordem não executaria.").Tip(7,"Tempo mediano até a cotação usada. As capturas têm intervalo, e nenhum preço é inventado entre duas leituras.").Tip(8,"Ordens em que a fonte ainda repetia a mesma fotografia da decisão.").Tint(9,flaw==null?Theme.Text2:Theme.Amber).Tip(9,flaw??"");}).ToArray());
   riskAdvice.Text=r.Issue!=null?r.Issue+". As distribuições não são mostradas com esta amostra.":r.From.Sizes.Trades+" operações em "+r.Days+" dias inteiros, "+LabRisk.Paths+" períodos sorteados de "+r.Days+" dias. Cobertura de "+Fmt.Pct(r.From.Sizes.Coverage,1)+".";if(r.Issue!=null)riskAdvice.ForeColor=Theme.Amber;
   riskState.Text=Names.Label(r.From.Book)+", "+r.From.Source.ToLowerInvariant()+". "+RiskRules;
  }
  // One number for each line, so that new measures do not change the columns.
  void WriteRisk(string path){
   var r=labRisk;var s=new StringBuilder("origem,carteira,secao,entrada_usd,atraso_entrada_s,atraso_saida_s,medida,valor,situacao").AppendLine();
   Action<string,object,object,object,string,object,string> put=(part,amount,i,o,what,v,state)=>s.AppendLine(string.Join(",",new[]{r.From.Source,r.From.Book,part,amount,i,o,what,v,state}.Select(DiagnosticsLog.Cell)));
   put("resumo",null,null,null,"dias_inteiros",r.Days,r.Issue??"Suficiente");put("resumo",null,null,null,"operacoes",r.From.Sizes.Trades,r.Issue??"Suficiente");put("resumo",null,null,null,"cobertura_pct",r.From.Sizes.Coverage,r.Issue??"Suficiente");put("resumo",null,null,null,"sorteios",r.Issue==null?LabRisk.Paths:0,"semente "+LabRisk.Seed);
   foreach(var x in r.Rows){
    Action<string,string,object> one=(part,what,v)=>put(part,x.Amount,null,null,what,x.Fits||part=="eficiencia"?v:null,x.Fits||part=="eficiencia"?"Experimental":"Nao cabe nos limites");Action<string,double[]> five=(what,v)=>{for(int i=0;i<5;i++)one("monte_carlo",what+"_p"+LabRisk.Points[i],v[i]);};five("resultado_usd",x.Net);five("drawdown_usd",x.Fall);five("perdas_seguidas",x.Losses);five("horas_abaixo_do_pico",x.UnderHours);
    one("risco","perda_diaria_pct",x.Daily);one("risco","perda_diaria_metade1_pct",x.DailyHalves[0]);one("risco","perda_diaria_metade2_pct",x.DailyHalves[1]);one("risco","perdas_seguidas_pct",x.Streak);one("risco","perdas_seguidas_metade1_pct",x.StreakHalves[0]);one("risco","perdas_seguidas_metade2_pct",x.StreakHalves[1]);one("risco","drawdown_maximo_pct",x.Stop);one("risco","drawdown_maximo_metade1_pct",x.StopHalves[0]);one("risco","drawdown_maximo_metade2_pct",x.StopHalves[1]);one("risco","nao_recuperou_pct",x.Unrecovered);one("risco","capital_junto_mediano_usd",x.Committed);one("risco","capital_junto_maximo_usd",x.CommittedMax);one("risco","recusadas_por_exposicao_pct",x.NoRoom);
    one("eficiencia","expectativa_usd",x.Mean);one("eficiencia","expectativa_min_usd",x.MeanLow);one("eficiencia","expectativa_max_usd",x.MeanHigh);for(int i=0;i<3;i++)one("eficiencia","expectativa_terco"+(i+1)+"_usd",x.Thirds[i]);
   }
   foreach(var x in r.Late){string state=x.Issue??"Comparavel";Action<string,object> one=(what,v)=>put("atraso",r.From.Settings.Amount,x.In,x.Out,what,v,state);one("operacoes",x.Pairs);one("sem_cotacao",x.Unknown);one("nao_entrou",x.Lost);one("liquido_medio_usd",x.Issue!=null?null:(object)(x.Net/x.Pairs));one("liquido_sem_atraso_usd",x.Issue!=null?null:(object)(x.Base/x.Pairs));one("atraso_real_mediano_s",x.Lag);one("fotografia_repetida_pct",x.Orders==0?null:(object)(100.0*x.Repeats/x.Orders));}
   File.WriteAllText(path,s.ToString(),new UTF8Encoding(true));
  }
 }
}
