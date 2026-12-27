using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BNBIntelligence {
 // One operation already simulated, as the wallet sees it.
 public struct SizedTrade {public DateTime Entry,Exit;public double Net;}

 // How many of the operations a wallet could have made with one entry size, and what they would do to its balance.
 // Money and exposure stay taken until the last sale, and the balance only moves when an operation ends: a partial sale frees money earlier in the agent.
 public sealed class SizedWallet {
  public int Taken,Refused;public double Net,Drawdown,DrawdownPct,Exposure;public string Limit;
  public static double Start(string book){return book==PortfolioRules.Shared?300:100;}
  // scale multiplies the limits written in dollars. 1 keeps the settings in use.
  public static SizedWallet Of(IEnumerable<SizedTrade> trades,double amount,ReplaySettings s,double start,double scale){
   var w=new SizedWallet();var open=new List<SizedTrade>();var why=new Dictionary<string,int>();double cash=start,peak=start,dayPnl=0;int streak=0;bool stopped=false;DateTime day=DateTime.MinValue;
   Action<DateTime> roll=t=>{var d=t.ToLocalTime().Date;if(d!=day){day=d;dayPnl=0;streak=0;}};
   Action<DateTime> close=until=>{foreach(var t in open.Where(x=>x.Exit<=until).OrderBy(x=>x.Exit).ToArray()){
     roll(t.Exit);open.Remove(t);cash+=amount+t.Net;w.Net+=t.Net;dayPnl+=t.Net;streak=t.Net<0?streak+1:0;double equity=cash+open.Count*amount;peak=Math.Max(peak,equity);
     w.Drawdown=Math.Max(w.Drawdown,peak-equity);double pct=peak>0?(peak-equity)/peak*100:0;w.DrawdownPct=Math.Max(w.DrawdownPct,pct);if(pct>=s.MaxDrawdown)stopped=true;}};
   foreach(var t in trades.OrderBy(x=>x.Entry).ThenBy(x=>x.Exit)){
    close(t.Entry);roll(t.Entry);
    string no=(open.Count+1)*amount>s.Exposure*scale+1e-9?"exposição":cash<amount?"saldo":open.Count>=s.MaxPositions?"posições abertas":stopped?"drawdown máximo":dayPnl<=-s.DailyLoss*scale?"perda diária":streak>=s.LossStreak?"perdas seguidas":null;
    if(no!=null){int n;why.TryGetValue(no,out n);why[no]=n+1;w.Refused++;continue;}
    open.Add(t);cash-=amount;w.Taken++;w.Exposure=Math.Max(w.Exposure,open.Count*amount);
   }
   close(DateTime.MaxValue);w.Limit=why.Count==0?null:why.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).First().Key;return w;
  }
 }

 public sealed class SizeRow {
  public double Amount;public int Trades,Wins,Partials;public double Gross,Net,Gas,Variable,Impact,Blocked,Low;public double? BreakEven;
  // Net result when the network fee, the slippage or both double. First with the same orders, which is the effect of the cost alone. Then with the whole
  // simulation again: a higher cost brings the net stop closer, so the exit may change, for better or worse.
  public double GasTwice,SlipTwice,BothTwice,GasAgain,SlipAgain,BothAgain;public SizedWallet Now,Scaled;
  public double Cost{get{return Gas+Variable+Impact+Blocked;}}
  public double? Mean(double sum){return Trades==0?(double?)null:sum/Trades;}
  public double? Percent(double sum){return Trades==0?(double?)null:sum/Trades/Amount*100;}
 }

 // The same operations with other entry sizes. Each size runs the whole simulation again, because the stop and the target look at the net result, and
 // the network fee weighs less on a larger entry: the exit itself may change. Nothing is chosen here, and the amount in use is never changed.
 public sealed class LabSizes {
  public static readonly double[] Amounts={5,10,15,25,50};
  public readonly List<SizeRow> Rows=new List<SizeRow>();public int Trades,Unknown,NoEntry;public double Current,Start;public bool Moved;
  public string Issue{get{return Trades==0?"Sem dados":Trades<LabReport.MinDevelop?"Amostra insuficiente: "+Trades+" de "+LabReport.MinDevelop:Unknown>(Trades+NoEntry+Unknown)*LabReport.MaxMissing?"Amostra incompleta: "+Unknown+" sem desfecho":null;}}
  static ReplaySettings With(ReplaySettings s,double amount,double gas,double slip){var x=s.Copy();x.Amount=amount;x.Gas*=gas;x.Slip=Math.Min(99,x.Slip*slip);return x;}
  public static LabSizes Of(IEnumerable<LabCase> cases,ReplaySettings s,string book,StoryLog stories,Func<bool> stop=null){
   var r=new LabSizes{Current=s.Amount,Start=SizedWallet.Start(book)};var amounts=Amounts.Concat(new[]{s.Amount}).Where(a=>a>0).Distinct().OrderBy(a=>a).ToArray();var original=new LabVariant();
   var plans=amounts.Select(a=>new[]{With(s,a,1,1),With(s,a,2,1),With(s,a,1,2),With(s,a,2,2)}).ToArray();var kept=new List<LabOutcome[][]>();
   foreach(var c in cases){
    if(stop!=null&&stop())return null;if(!c.Ended){r.Unknown++;continue;}
    var all=plans.Select(p=>p.Select((x,i)=>LabRun.Of(c,original,x,stories,i==0)).ToArray()).ToArray();
    // An operation enters only when every size and every cost has a known result, so that all lines describe the same operations.
    if(all.Any(p=>p.Any(o=>!o.Known))){r.Unknown++;continue;}if(all.All(p=>p.All(o=>o.State==LabState.NoEntry))){r.NoEntry++;continue;}
    if(all.Any(p=>p.Any(o=>o.State==LabState.NoEntry))){r.Unknown++;continue;}
    kept.Add(all);if(all.Any(p=>p[0].Exit!=all[0][0].Exit||p[0].Partial!=all[0][0].Partial))r.Moved=true;
   }
   r.Trades=kept.Count;
   for(int i=0;i<amounts.Length;i++){
    var row=new SizeRow{Amount=amounts[i],Trades=kept.Count};var even=new List<double>();var trades=new List<SizedTrade>();
    foreach(var k in kept){
     var o=k[i][0];var a=o.In;var b=o.Out;row.Net+=o.Net;row.Gas+=a.Gas+b.Gas;row.Variable+=a.Fee+a.Tax+a.Slip+b.Fee+b.Tax+b.Slip;row.Impact+=a.Impact+b.Impact;row.Blocked+=b.Blocked;row.Gross+=o.Net+a.Total()+b.Total();
     if(o.Net>0)row.Wins++;if(o.Partial)row.Partials++;row.Low=Math.Min(row.Low,o.Low);if(o.BreakEven.HasValue)even.Add(o.BreakEven.Value);row.GasTwice+=LabFill.Net(o.Fills,plans[i][1]);row.SlipTwice+=LabFill.Net(o.Fills,plans[i][2]);row.BothTwice+=LabFill.Net(o.Fills,plans[i][3]);row.GasAgain+=k[i][1].Net;row.SlipAgain+=k[i][2].Net;row.BothAgain+=k[i][3].Net;
     trades.Add(new SizedTrade{Entry=o.Entry,Exit=o.Exit,Net=o.Net});}
    row.BreakEven=ReportMath.Median(even.Select(v=>(double?)v).ToArray());row.Now=SizedWallet.Of(trades,row.Amount,s,r.Start,1);row.Scaled=SizedWallet.Of(trades,row.Amount,s,r.Start,Math.Max(1,row.Amount/s.Amount));r.Rows.Add(row);
   }
   return r;
  }
 }

 public partial class MainForm {
  Grid sizeResults,sizeLimits;Label sizeState,sizeAdvice;
  const string SizeRules="Bruto é o efeito do preço sobre a quantidade comprada; líquido desconta todos os custos. Cada tamanho repete a simulação inteira, porque o stop e o alvo olham o resultado líquido. O impacto supõe pool comum, com metade da liquidez em cada lado. Nada aqui muda o valor de entrada.";
  Control BuildSizes(){
   sizeResults=G("Entrada","Operações","Acertos","Bruto médio","Líquido médio","Retorno líquido","Alta para empatar","Pior momento","Gás em dobro","Desvio em dobro","Os dois","Situação").Widths(100,78,64,84,92,98,112,92,92,104,72,200).Right(1,2,3,4,5,6,7,8,9,10);sizeResults.Empty="Execute a comparação para ver as mesmas operações com cada valor de entrada.";
   sizeLimits=G("Entrada","Custo fixo","Custo variável","Impacto","Custo total","% da entrada","Cabem nos limites","Exposição máxima","Drawdown","O que barrou","Cabem, proporcional","Exposição prop.","Drawdown prop.").Widths(108,78,98,72,82,88,112,112,110,122,122,100,124).Right(1,2,3,4,5,6,7,8,10,11,12);sizeLimits.Empty="Custos médios por operação e efeito dos limites da carteira.";
   sizeState=L("");sizeAdvice=L("");sizeState.MaximumSize=sizeAdvice.MaximumSize=new Size(Theme.S(1150),0);var body=new Deck(true,8);body.Add(Frame(sizeResults),1,170).Add(Frame(sizeLimits),1,170);
   return Stack(body,Strip(B("Comparar tamanhos",RunLab,Tone.Primary,"play"),B("Exportar CSV",()=>{if(lab==null||lab.Sizes==null)Notify("Execute a comparação antes de exportar.","info",Theme.Cyan,false);else SaveCsv("bnb-laboratorio-tamanhos.csv",WriteSizes);},Tone.Quiet,"download"),sizeAdvice),Strip(sizeState));
  }
  static string Dollars(double v){return "US$ "+v.ToString("0.##",CultureInfo.GetCultureInfo("pt-BR"));}
  static string Fell(SizedWallet w){return w.Taken==0?Fmt.None:Fmt.Money(w.Drawdown)+" ("+Fmt.Pct(w.DrawdownPct,0)+")";}
  void RenderSizes(){
   if(sizeResults==null||!Showing("Laboratório")||labPages.Index!=8)return;sizeAdvice.ForeColor=Theme.Text2;sizeState.ForeColor=Theme.Text3;sizeState.Text=SizeRules;
   if(labBusy){sizeAdvice.Text="Comparando em segundo plano…";return;}
   var r=lab==null?null:lab.Sizes;if(r==null){sizeResults.Sync(new GridRow[0]);sizeLimits.Sync(new GridRow[0]);sizeAdvice.Text=labIssue??(lab==null?"Usa a carteira e a origem escolhidas na aba Estratégias.":lab.Issue);if(labIssue!=null||lab!=null)sizeAdvice.ForeColor=Theme.Amber;return;}
   Func<double,string> name=a=>Dollars(a)+(a==r.Current?" (atual)":"");string issue=r.Issue;Func<SizeRow,double,string> again=(x,v)=>"Mesmas ordens, só com o custo maior. Refazendo a simulação, em que o custo também antecipa o stop: "+Cents(x.Mean(v))+".";
   sizeResults.Sync(r.Rows.Select(x=>{var row=new GridRow(x.Amount,name(x.Amount),x.Trades,x.Trades==0?Fmt.None:Fmt.Pct(100.0*x.Wins/x.Trades,0),Cents(x.Mean(x.Gross)),Cents(x.Mean(x.Net)),Fmt.Change(x.Percent(x.Net)),x.BreakEven.HasValue?Fmt.Pct(x.BreakEven,2):Fmt.None,x.Trades==0?Fmt.None:Cents(x.Low),Cents(x.Mean(x.GasTwice)),Cents(x.Mean(x.SlipTwice)),Cents(x.Mean(x.BothTwice)),issue??"Comparável").Key(0,x.Amount).Tip(7,"Maior perda de uma única operação enquanto estava aberta.").Tip(8,again(x,x.GasAgain)).Tip(9,again(x,x.SlipAgain)).Tip(10,again(x,x.BothAgain)).Tint(11,issue==null?Theme.Text2:Theme.Amber);
    if(x.Trades>0)row.Tint(3,Sign(x.Gross)).Tint(4,Sign(x.Net)).Tint(5,Sign(x.Net)).Tint(8,Sign(x.GasTwice)).Tint(9,Sign(x.SlipTwice)).Tint(10,Sign(x.BothTwice));return row;}).ToArray());
   Func<double?,string> cost=v=>v.HasValue?"$"+v.Value.ToString("0.0000",CultureInfo.InvariantCulture):Fmt.None;
   sizeLimits.Sync(r.Rows.Select(x=>new GridRow(x.Amount,name(x.Amount),cost(x.Mean(x.Gas)),cost(x.Mean(x.Variable)),cost(x.Mean(x.Impact)),cost(x.Mean(x.Cost)),x.Trades==0?Fmt.None:Fmt.Pct(x.Percent(x.Cost),2),x.Now.Taken+" de "+x.Trades,x.Now.Taken==0?Fmt.None:Fmt.Money(x.Now.Exposure),Fell(x.Now),x.Now.Limit??Fmt.None,x.Scaled.Taken+" de "+x.Trades,x.Scaled.Taken==0?Fmt.None:Fmt.Money(x.Scaled.Exposure),Fell(x.Scaled))
     .Key(0,x.Amount).Tip(1,"Custo de rede, cobrado em cada ordem. Uma venda parcial paga mais uma vez.").Tip(2,"Taxa da DEX, imposto do token e desvio de preço.").Tip(8,"Maior queda do saldo ao encerrar as operações, a partir de "+Dollars(r.Start)+".").Tip(10,"Limites em dólares multiplicados na mesma proporção da entrada. O número de posições e o saldo não mudam.")).ToArray());
   sizeAdvice.Text=(issue??"Comparação descritiva")+". "+r.Trades+" operações com resultado em todos os tamanhos, "+r.Unknown+" sem dados e "+r.NoEntry+" sem compra."+(r.Moved?" Em algumas, o tamanho mudou o momento da saída.":"");sizeAdvice.ForeColor=issue==null?Theme.Text2:Theme.Amber;
   sizeState.Text=Names.Label(lab.Book)+", "+lab.Source.ToLowerInvariant()+". "+SizeRules;
  }
  // Averages per operation. An empty field is a missing number, never zero.
  void WriteSizes(string path){
   var r=lab.Sizes;var s=new StringBuilder("origem,carteira,entrada_usd,operacoes,sem_dados,sem_compra,situacao,acertos,parciais,bruto_medio_usd,liquido_medio_usd,retorno_liquido_pct,empate_pct,pior_momento_usd,gas_usd,variavel_usd,impacto_usd,venda_bloqueada_usd,liquido_gas_2x_usd,liquido_desvio_2x_usd,liquido_ambos_2x_usd,simulado_gas_2x_usd,simulado_desvio_2x_usd,simulado_ambos_2x_usd,cabem_limites_atuais,exposicao_max_usd,drawdown_usd,drawdown_pct,limite_que_barrou,cabem_limites_proporcionais,exposicao_proporcional_usd,drawdown_proporcional_usd,drawdown_proporcional_pct").AppendLine();
   foreach(var x in r.Rows){bool any=x.Trades>0;Func<double,object> when=v=>any?(object)v:null;
    s.AppendLine(string.Join(",",new object[]{lab.Source,lab.Book,x.Amount,x.Trades,r.Unknown,r.NoEntry,r.Issue??"Comparavel",when(x.Wins),when(x.Partials),x.Mean(x.Gross),x.Mean(x.Net),x.Percent(x.Net),x.BreakEven,when(x.Low),x.Mean(x.Gas),x.Mean(x.Variable),x.Mean(x.Impact),x.Mean(x.Blocked),x.Mean(x.GasTwice),x.Mean(x.SlipTwice),x.Mean(x.BothTwice),x.Mean(x.GasAgain),x.Mean(x.SlipAgain),x.Mean(x.BothAgain),x.Now.Taken,when(x.Now.Exposure),when(x.Now.Drawdown),when(x.Now.DrawdownPct),x.Now.Limit,x.Scaled.Taken,when(x.Scaled.Exposure),when(x.Scaled.Drawdown),when(x.Scaled.DrawdownPct)}.Select(DiagnosticsLog.Cell)));}
   File.WriteAllText(path,s.ToString(),new UTF8Encoding(true));
  }
 }
}
