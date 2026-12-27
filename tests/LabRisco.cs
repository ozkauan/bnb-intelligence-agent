// Testes do estudo experimental de risco: atraso de execucao, sorteio de dias e carteira. Tudo com dados ficticios.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static Dictionary<string,Action> Risks(){return new Dictionary<string,Action>{{"risco atraso de execucao",RiskDelay},{"risco sorteio de dias",RiskDraws},{"risco amostra insuficiente",RiskFew},{"risco tela",RiskScreen}};}

  static void RiskDelay(){
   var s=new ReplaySettings();Func<double,double,double[],LabOutcome> play=(i,o,p)=>LabRun.Of(CaseOf(Track(p),true),Same524,s,null,true,i,o);
   // Captures every 10 seconds: any delay up to 10 seconds gets the next one. The price is always one of the captures.
   var fall=new[]{1,.7,.6,.5};var now=play(0,0,fall);foreach(double d in LabRisk.Delays){
    var o=play(0,d,fall);Check(o.State==LabState.Closed&&o.Why==now.Why&&o.Fills[1].Price==.6&&now.Fills[1].Price==.7&&o.Net<now.Net&&o.Exit==now.Exit.AddSeconds(10)&&o.Lags.Single()==10,"saida atrasada "+d+" s vende na captura seguinte: "+o.Fills[1].Price);
    var i=play(d,0,new[]{1.005,.7,.6});Check(i.Fills[0].Price==1.005&&i.Entry==now.Entry.AddSeconds(10)&&i.Lags.Single()==10,"entrada atrasada "+d+" s compra na captura seguinte");}
   var far=play(5,0,new[]{1.02,1.5,1.6});Check(far.State==LabState.NoEntry&&far.Why.Contains("fugiu")&&far.Known&&far.Net==0,"preco acima da tolerancia durante o atraso: a ordem nao executa");
   Check(play(5,0,new double[0]).State!=LabState.Closed&&play(0,5,new[]{1,.7}).State==LabState.Gap,"sem cotacao depois do atraso nao ha resultado");
   var hole=Track(1,.7,.6);hole.Last().Time=hole.Last().Rows[0].Seen=hole[hole.Count-2].Time.AddSeconds(60);Check(LabRun.Of(CaseOf(hole,true),Same524,s,null,false,0,5).State==LabState.NoData,"cotacao 60 s depois nao serve para um atraso de 5 s");
   var stale=Track(1,.7,.6,.5);stale[5].Rows[0].Seen=stale[5].Time.AddSeconds(-2);var old=LabRun.Of(CaseOf(stale,true),Same524,s,null,true,0,10);Check(old.Fills[1].Price==.5,"cotacao lida antes do fim do atraso e ignorada, mesmo que chegue depois: "+old.Fills[1].Price);
   // Partial sale: the amount and the reason stay, the price is the later one.
   var part=play(0,3,new[]{1.6,1.5,1.4,1.0,.9,.9});Check(part.Partial&&part.Fills.Count==3&&part.Fills[1].Price==1.5&&part.Fills[1].Share==.5,"venda parcial atrasada");
   var again=Track(1,.7,.7,.5);var twin=again[5].Rows[0];var first=again[4].Rows[0];twin.Volume=first.Volume;twin.Buys=first.Buys;twin.Sells=first.Sells;Check(LabRun.Of(CaseOf(again,true),Same524,s,null,false,0,5).Repeats==1,"fotografia repetida e contada");
   // Zero delay is the same simulation, and nothing after the used quote changes the past.
   var dice=new Random(9);int closed=0;for(int n=0;n<300;n++){double p=1;var path=Enumerable.Range(0,60).Select(k=>p*=1+(dice.NextDouble()-.5)*.12).ToArray();var a=LabRun.Of(CaseOf(Track(path),true),Same524,s,null);var b=play(0,0,path);Check(a.State==b.State&&a.Net==b.Net&&a.Exit==b.Exit,"atraso zero, caminho "+n);
    foreach(double d in new double[]{1,10}){var o=play(d,d,path);if(o.State!=LabState.Closed)continue;closed++;int used=(int)Math.Round((o.Exit-Lab0).TotalSeconds/10)-3;var cut=path.Take(used+1).Concat(path.Skip(used+1).Select(x=>x*3)).ToArray();var again2=play(d,d,cut);Check(again2.State==LabState.Closed&&again2.Net==o.Net&&again2.Exit==o.Exit,"o futuro nao muda a operacao, caminho "+n);Check(o.Fills.All(x=>path.Contains(x.Price)||x.Price==1),"so precos capturados");}}
   Check(closed>40,"caminhos encerrados: "+closed);
  }

  // A report with the given operations, one list for each day. Times are local, because the daily limits are.
  static LabReport Season(int days,Func<int,IEnumerable<SizedTrade>> day,ReplaySettings s=null){
   s=s??new ReplaySettings{MaxPositions=3};var zero=new DateTime(2026,11,2,0,0,0,DateTimeKind.Local);var all=Enumerable.Range(0,days).SelectMany(d=>day(d).Select(t=>{t.Entry=zero.AddDays(d).Add(t.Entry-DateTime.MinValue).ToUniversalTime();t.Exit=zero.AddDays(d).Add(t.Exit-DateTime.MinValue).ToUniversalTime();t.Signal=t.Entry;return t;})).ToArray();
   var z=new LabSizes{Trades=100,Total=100,Groups=50,Start=100,Current=5};z.Rows.Add(new SizeRow{Amount=5,Trades=Math.Max(1,all.Length),Net=all.Sum(t=>t.Net),Operations=all});return new LabReport{From=zero.ToUniversalTime(),To=zero.AddDays(days).ToUniversalTime(),Sizes=z,Settings=s,Book="Moderado",Source=LabReport.FromCaptures};
  }
  static SizedTrade Lot53(double hour,double minutes,double net,int id=1){return new SizedTrade{Entry=DateTime.MinValue.AddHours(hour),Exit=DateTime.MinValue.AddHours(hour).AddMinutes(minutes),Net=net,Address=Hash(id)};}
  static void RiskDraws(){
   var x=new[]{1.0,2,3,4,5};Check(LabRisk.Point(x,50)==3&&LabRisk.Point(x,25)==2&&Near(LabRisk.Point(x,5),1.2)&&LabRisk.Point(x,100)==5,"percentis");
   var flat=LabRisk.Of(Season(10,d=>new[]{Lot53(3,5,1),Lot53(15,5,1)})).Rows[0];Check(flat.Net.All(v=>Near(v,20))&&flat.Fall.All(v=>v==0)&&flat.Daily==0&&flat.Stop==0&&flat.Unrecovered==0&&Near(flat.MeanLow,1)&&Near(flat.MeanHigh,1),"dias iguais: nenhum sorteio muda o resultado");
   // One bad afternoon in ten days: a period of ten days misses it with chance 0.9^10. Losing trades spread one by one would almost never make three in a row.
   Func<int,IEnumerable<SizedTrade>> bad=d=>d==4?new[]{Lot53(13,5,-1,1),Lot53(14,5,-1,2),Lot53(15,5,-1,3)}:new[]{Lot53(13,5,.5,1),Lot53(14,5,.5,2),Lot53(15,5,.5,3)};
   var r=LabRisk.Of(Season(10,bad)).Rows[0];double hope=100*(1-Math.Pow(.9,10));Check(Math.Abs(r.Streak-hope)<5,"as perdas do mesmo bloco ficam juntas: "+r.Streak+" perto de "+hope);Check(r.StreakHalves[0]>50&&r.StreakHalves[1]==0,"as duas metades discordam, e isso aparece: "+string.Join(" ",r.StreakHalves));
   var twice=LabRisk.Of(Season(10,bad)).Rows[0];Check(twice.Net.SequenceEqual(r.Net)&&twice.Streak==r.Streak&&twice.Fall.SequenceEqual(r.Fall),"mesma semente, mesma resposta");Check(r.Net.SequenceEqual(r.Net.OrderBy(v=>v))&&r.MeanLow<=r.Mean&&r.Mean<=r.MeanHigh&&r.MeanLow<r.MeanHigh,"percentis em ordem e media dentro do intervalo");
   // Simultaneous operations stay simultaneous, and exposure refuses the same ones.
   var crowd=LabRisk.Of(Season(8,d=>Enumerable.Range(1,5).Select(i=>Lot53(9,30,.1,i)))).Rows[0];Check(crowd.Committed==15&&crowd.CommittedMax==15&&Near(crowd.NoRoom,40)&&Near(crowd.Net[2],8*3*.1),"cinco juntas, tres cabem em US$ 15: "+crowd.Committed+" "+crowd.NoRoom);
   var hard=LabRisk.Of(Season(8,d=>new[]{Lot53(9,5,-6,1),Lot53(10,5,-6,2)},new ReplaySettings{MaxPositions=3,MaxDrawdown=30})).Rows[0];Check(hard.Daily==100&&hard.Stop==100&&hard.Unrecovered==100&&hard.Losses[2]==5&&hard.UnderHours[2]>24,"perdas todos os dias: limite diario e drawdown sempre: "+hard.Losses[2]);
   // The night never becomes afternoon: three losses across midnight are in different local days, in every draw.
   var night=LabRisk.Of(Season(10,d=>new[]{Lot53(22,5,-1,1),Lot53(23,5,-1,2),Lot53(1,5,-1,3)},new ReplaySettings{MaxPositions=3,MaxDrawdown=99})).Rows[0];Check(night.Streak==100&&night.Losses[0]==30,"tres por dia local, sempre na mesma parte do dia: "+night.Streak+" "+night.Losses[0]);
   var back=LabRisk.Of(Season(10,d=>new[]{Lot53(9,5,3,1),Lot53(10,5,-1,2)})).Rows[0];Check(back.Unrecovered==0||back.Unrecovered==100,"queda sempre igual");var rise=SizedWallet.Of(new[]{Lot53(1,5,-2,1),Lot53(2,5,3,2),Lot53(3,5,-1,3)}.Select(t=>{t.Entry=Lab0.Add(t.Entry-DateTime.MinValue);t.Exit=Lab0.Add(t.Exit-DateTime.MinValue);return t;}),5,new ReplaySettings(),100,1);Check(rise.Recovered&&rise.Drawdown==2,"a maior queda foi recuperada, mesmo terminando com uma perda menor");
   var calm=LabRisk.Of(Season(10,d=>new[]{Lot53(22,5,-1,1),Lot53(1,5,-1,3)},new ReplaySettings{MaxPositions=3,MaxDrawdown=99})).Rows[0];Check(calm.Streak==0,"duas por dia nunca chegam a tres no mesmo dia: "+calm.Streak);
   Check(LabRisk.Of(Season(10,bad),()=>true)==null,"cancelamento");
  }
  static void RiskFew(){
   Func<int,IEnumerable<SizedTrade>> one=d=>new[]{Lot53(3,5,1)};var short_=LabRisk.Of(Season(6,one));Check(short_.Rows.Count==0&&short_.Issue.Contains("6 de 7 dias"),"seis dias nao bastam: "+short_.Issue);
   var few=Season(10,one);few.Sizes.Trades=59;Check(LabRisk.Of(few).Rows.Count==0,"59 operacoes nao bastam");var cover=Season(10,one);cover.Sizes.NoQuote=35;var c=LabRisk.Of(cover);Check(c.Rows.Count==0&&c.Issue.Contains("Cobertura"),"cobertura baixa bloqueia: "+c.Issue);
   var files=Season(10,one);files.Sizes.Absent=1;Check(LabRisk.Of(files).Rows.Count==0,"arquivo ausente bloqueia");
   // The two trades of the diagnostic: nothing is concluded from them.
   var two=Season(1,d=>new[]{Lot53(3,20,1.5344,1),Lot53(9,60,-1.0178,2)});two.Sizes.Trades=two.Sizes.Total=2;var t=LabRisk.Of(two);Check(t.Rows.Count==0&&t.Issue.StartsWith("Amostra insuficiente: 2 de 60",StringComparison.Ordinal)&&t.Late.All(x=>x.Issue!=null),"duas operacoes nao geram estatistica: "+t.Issue);
   Check(new DelayRow{Pairs=70,Unknown=30}.Issue.StartsWith("Dados insuficientes",StringComparison.Ordinal)&&new DelayRow{Pairs=80,Unknown=20}.Issue==null&&new DelayRow{Pairs=30}.Issue!=null,"atraso sem cotacao suficiente e marcado");
  }

  static double[] Mixed(int c,Random d){return d.NextDouble()<.5?new[]{.95,.88+d.NextDouble()*.03,.7+d.NextDouble()*.1,.68,.6,.5}:new[]{1.1,1.4,1.55+d.NextDouble()*.3,1.5,1.3,1.1};}
  // One operation every 30 minutes, with a quote every "every" seconds.
  static MarketFrame[] Pace(int count,int every){
   var dice=new Random(3);var by=new SortedDictionary<DateTime,List<MarketSample>>();for(int c=0;c<count;c++){var t=Lab0.AddMinutes(30*c);double p=1;var prices=Flat(1,8).Concat(Mixed(c,dice).SelectMany(x=>new[]{x,x*(1+(dice.NextDouble()-.5)*.04)})).ToArray();
    for(int i=0;i<60;i++){p=prices[Math.Min(i,prices.Length-1)];var q=Shot(Hash(c+1),t.AddSeconds(every*i),p,i);if(i>20)q.Eligible.Clear();List<MarketSample> l;if(!by.TryGetValue(q.Seen,out l))by[q.Seen]=l=new List<MarketSample>();l.Add(q);}}
   return by.Select(x=>Cycle(x.Key,false,x.Value.ToArray())).ToArray();
  }
  static void FillRisk(MainForm f,int count,int every=5){var frames=Pace(count,every);var shift=TimeSpan.FromSeconds(Math.Floor((DateTime.UtcNow-frames.Last().Time).TotalSeconds));string key=f.ReplayKey();foreach(var x in frames){x.Key=key;x.Time+=shift;foreach(var q in x.Rows)q.Seen+=shift;}f.frames.Clear();f.frames.AddRange(frames);}
  static void RiskScreen(){
   string data=NewFolder();
   using(var f=Open(data)){
    f.Show();f.Go("Laboratório",9);Check(f.riskNet.RowCount==0&&f.riskAdvice.Text.Contains("aba Estratégias"),"antes do estudo");FillRisk(f,440);f.labBook.SelectedItem="Moderado";string key=f.ReplayKey(),state=State(f);var clock=Stopwatch.StartNew();f.RunLab(true);Check(f.labBusy,"em segundo plano");WaitLab(f);var r=f.labRisk;Console.WriteLine("  estudo completo em "+clock.ElapsedMilliseconds+" ms, "+(f.lab==null?0:f.lab.Cases.Count)+" operacoes");
    Check(f.labIssue==null&&r!=null&&r.Issue==null&&r.Days>=LabRisk.MinDays,"estudo: "+f.labIssue+(r==null?"":r.Issue));Check(f.riskNet.RowCount==5&&f.riskHits.RowCount==5&&f.riskUse.RowCount==5&&f.riskLate.RowCount==12,"quatro listas");Check(f.riskState.Text.Contains("não indicam um tamanho")&&f.ReplayKey()==key&&State(f)==state&&f.amount.Value==5,"aviso permanente, sem mudar o agente");
    Check(r.Late.All(x=>x.Pairs+x.Unknown==r.From.Cases.Count(c=>c.Ended&&c.Base[0].State==LabState.Closed)),"o atraso compara as mesmas operacoes");Check(r.Rows.All(x=>r.From.Sizes.Rows.Any(y=>y.Amount==x.Amount&&Near(x.Mean,y.Net/y.Trades))),"mesma expectativa da aba de tamanhos");Check(r.Late.All(x=>x.Issue==null&&x.Lag>=Math.Max(x.In,x.Out)&&x.Lag<=Math.Max(x.In,x.Out)+LabRun.Late),"leituras a cada 5 s medem os quatro atrasos: "+string.Join("; ",r.Late.Select(x=>x.Issue+" "+x.Lag)));Check(r.Rows.Where(x=>x.Amount>15).All(x=>!x.Fits)&&Convert.ToString(f.riskNet.Rows[4].Cells[3].Value)==Fmt.None&&Convert.ToString(f.riskHits.Rows[4].Cells[1].Value)==Fmt.None,"valor que nao cabe no limite aparece como ND, nunca como risco zero: "+string.Join("|",r.Rows.Select(x=>x.Amount+" "+x.Fits+" "+x.CommittedMax))+Convert.ToString(f.riskNet.Rows[4].Cells[3].Value)+Convert.ToString(f.riskHits.Rows[4].Cells[1].Value));FillRisk(f,440,30);var slow=LabRisk.Of(LabReport.Run(f.LabInput()));Check(slow.Late.All(x=>x.Issue!=null),"leituras a cada 30 s nao medem atrasos de segundos: "+slow.Late[0].Issue);
    string csv=Path.Combine(data,"r.csv");f.WriteRisk(csv);var lines=File.ReadAllLines(csv);Check(lines.Length>200&&lines.All(l=>l.Split(',').Length>=9)&&lines.Any(l=>l.Contains("monte_carlo"))&&lines.Any(l=>l.Contains("semente")),"CSV: "+lines.Length);
    f.RunLab();WaitLab(f);Check(f.labRisk==null&&f.riskNet.RowCount==0,"outra comparacao apaga o estudo antigo");FillLab(f);f.RunLab(true);WaitLab(f);Check(f.labRisk!=null&&f.labRisk.Rows.Count==0&&f.riskNet.RowCount==0&&f.riskAdvice.Text.Contains("não são mostradas"),"poucos dias: sem distribuicao: "+f.riskAdvice.Text);f.closing=true;
   }
  }
  static void CapturesRisk(Action<string,int,int,double,Action<MainForm>> one){
   Action<MainForm> open=f=>{FillRisk(f,440);f.Go("Laboratório",9);f.labBook.SelectedItem="Moderado";f.lab=LabReport.Run(f.LabInput());f.labRisk=LabRisk.Of(f.lab);f.RenderStrategies();};one("53-laboratorio-risco",1920,1080,1,open);one("53-laboratorio-risco-1366",1366,768,1,open);
  }
 }
}
